# Setup API client guide

## Contract and deployment

The API is authenticated and company/tenant scoped. Scope comes from trusted JWT claims (`tenant_id`, `company_id`, `user_id`), never caller scope headers. Development/Testing may use server-configured API-key identities; production ignores them. Configure JWT issuer, audience and a trusted authority/signing key before production use.

Schema/backfill review is mandatory before deployment. Startup does not seed or migrate the ERP database. Existing masters require owning-module reference exports and replay; unknown references remain pending, not silently eligible. Review the approved [implementation plan](Part-Product-Revision-Implementation-Plan.md) and [messaging guide](Module-Messaging.md).

ModuleMessenger 1.0.1 contracts/core remain mandatory. Its original relational binaries reference an EF type removed in EF10. The host therefore registers the EF10-native storage implementations after package registration, preserving its entities, transactional outbox, sequence head, immutable event log, offsets and lease/retry semantics.

A standalone [C# setup client SDK](Setup-Client-SDK.md) supplies typed generic owner responses, stable prepared command replay, strict ETag helpers, bounded errors/results and cancellable condition polling. It is not a frontend or a generated complete module DTO library.

See [messaging operations](Setup-Messaging-Operations.md) for scoped status/deadletter polling and audited authorized requeue, and [deployment review](Setup-Deployment-Review.md) for table ownership, FK-action and backfill safeguards.

## Requests and concurrency

- Every mutating POST requires a stable `Idempotency-Key`; missing key returns 428. Retry with identical path, query, content type, body bytes and If-Match. Changed content/precondition with the same key returns 409. Replay retains status/body/ETag/Location and rechecks original command permissions.
- Read-only POST commands (hydrate, validate, preview, resolve, estimate, explosion, where-used and impact) do not require a key unless they deliberately capture/publish evidence.
- Update/archive/transition commands require the exact strong ETag from the owning resource: `If-Match: "7"`. Missing is 428, malformed/weak is 400, stale is 412. Never infer versions from another owner.
- Child mutations can advance the parent aggregate. Reload parent detail before the next child command or release; do not reuse its old ETag.
- Error responses use Problem Details with `code`, `field` and `correlationId`. Successful writes do not imply downstream consumers have completed. Outbox `Published` authenticates durable log handoff, not downstream application; consumers retain their real offsets and defer under maintenance fences. Do not interpret a published flag as hydrated/ready evidence.
- Foreign source changes may genuinely invalidate a previously approved costing policy, including an unused fallback rate. Observe current owner reference/validation evidence, run the authorized policy revalidation action when needed and poll exact part version/date/readiness before activation. Never ignore newer false readiness or reuse a stale approval clock. Global ordinary-delivery health requires messaging read plus system-admin permissions; it is an operator diagnostic, not a costing-user permission or canonical rebuild proof.
- Bodies and buffered write results are bounded at 1 MiB. Lookups/hydration are bounded; consult each owner's metadata for lengths, precision, permissions and limits.

## Owner routes and documentation

| Owner | API roots | Detailed contract |
|---|---|---|
| Finance.Common | `/api/v1/tenants`, `currencies`, `companies`, `sites` | [Scope catalogs](../src/Modules/Finance.Common/Setup/README.md) |
| Inventory.Common | `/api/v1/uoms`, `uom-conversions`, `warehouses`, `storage-locations`, `bins` | [Inventory catalogs](../src/Modules/Inventory.Common/Setup/README.md) |
| Inventory.Items | `/api/v1/inventory/parts`, groups, families and part-owned children | [Part/revision setup](../src/Modules/Inventory.Items/README.Setup.md) |
| Finance.ChartOfAccounts | `/api/v1/finance/gl-accounts`, account types/groups | [Accounting setup](../src/Modules/Finance.ItemAccounting/README.md) |
| Finance.Controlling | `/api/v1/finance/cost-centers`, `profit-centers`, `internal-orders` | [Dimensions](../src/Modules/Finance.Controlling/README.md) |
| Finance.ItemAccounting | `/api/v1/finance/posting-profiles`, posting groups, assignments and resolution | [Inheritance and permissions](../src/Modules/Finance.ItemAccounting/README.md) |
| Inventory.Costing | `/api/v1/part-costing-policies`, `standard-cost-versions`, `cost-adjustment-types` | [Policy/cost/estimate API](../src/Modules/Inventory.Costing/README.md) |
| Manufacturing.Common | Work centers, resources/groups, capabilities, operation masters, calendars and `/api/v1/manufacturing-cost-rates` | [Catalogs](../src/Modules/Manufacturing.Common/Setup/README.md), [explicit rates](../src/Modules/Manufacturing.Common/Setup/CostRates.md) |
| Manufacturing.BillOfMaterials | `/api/v1/manufacturing/boms` | [BOM versions/components/explosion](../src/Modules/Manufacturing.BillOfMaterials/README.Setup.md) |
| Manufacturing.Routing | Routing families, operations/requirements and immutable releases | [Routing](../src/Modules/Manufacturing.Routing/IMPLEMENTATION.md) |
| Manufacturing.Engineering | Methods, allocations, release operations and engineering changes | [Method workflow](../src/Modules/Manufacturing.Engineering/IntegrationNotes.md) |
| Purchasing.Common | `/api/v1/suppliers`, `supplier-services` | [Supplier and dated service offerings](Purchasing-Supplier-Service-Setup.md) |

Use the owning HTTP options API for selectors, bounded hydration for saved IDs, and metadata for dependent filters/permissions. Backend owners exchange contracts/projections, not implementation calls. Costing writes wrap data as `{ "values": { ... } }`; use exact DTOs from OpenAPI/owner notes rather than inventing a universal resource body.

## Purchased-stock journey

1. Create the authorized tenant, tenant currency, authorized company, then site.
2. Create canonical UOM and warehouse; configure groups/families and draft part.
3. Create part site/warehouse settings, refreshing parent ETag after each child change.
4. Create eligible GL accounts and a posting profile, release it, then assign it to an item group/company/part. Preview shows the actual selected source, profile version and trace; an unconfigured child tier inherits without needing an explicit assignment. Invalid explicit overrides never silently fall back.
5. Create/approve an exact-source costing policy and standard cost. Standard costing also needs purchase-price variance accounts.
6. Poll owner validation/readiness until the matching source evidence has arrived, then activate using current part ETag.
7. Activation advances part source version. Revalidate the approved policy and recapture finance readiness; compatible lifecycle-only changes do not rewrite immutable cost economics. Wait for the new exact-source evidence before treating the part as selectable.

An executable HTTP-only journey is supplied in [purchased-part tests](../tests/OberstoneERP.Setup.IntegrationTests/PurchasedPartJourneyTests.cs). It uses real publisher/handlers and a disposable memory database, not direct seeding.

## Manufactured revision journey

1. Author the draft manufactured identity and revision specification; submit and approve the revision.
2. Author BOM and routing against the exact Approved revision. Definition release accepts Draft eligible master identity; it does not require operational activation.
3. Release BOM/routing, inspect their durable operation/status and source versions, then bind the method and stable component-operation allocations.
4. Submit/approve/release the method. Output must use the current canonical part UOM with explicit quantity/factor evidence; output conversions are not inferred.
5. Release the Items revision after the actual method release/readiness evidence arrives. Method selection becomes operational only with the Released revision.
6. Keep historical release JSON immutable. A changed/archived eligibility fact has its own source clock; late executable snapshots can hydrate history but cannot resurrect tombstones.

See [manufactured-revision HTTP tests](../tests/OberstoneERP.Setup.IntegrationTests/ManufacturedPartJourneyTests.cs) for actual producer-envelope shapes, ETag refreshes, rejection gates and polling.

## Service/nonstock and durable activation

Purchased/NonStock, Purchased/Service and Service/Service use capability-specific prerequisites. They require known compatible UOM, authoritative active company/base currency and exact Finance expense/revenue readiness, not fabricated warehouses, inventory costing or manufacturing methods. Inventory tracking and stocked policies are rejected. Consult publisher-computed capabilities and Finance's lifecycle-dependent required roles.

`POST /api/v1/inventory/parts/{partId}/activation-operations` captures the part ETag, stable operation identity, date/quantity/site and actor authorization. Missing downstream observations remain visible as `WaitingForReferences`; they do not imply activation. Poll the returned operation location and explicitly retry with the **operation** ETag after references arrive. No scheduler is registered. Successful completion performs the actual part transition/outbox commit; cancellation, timeout and superseded source versions remain terminal/audited.

## Engineering changes and transaction previews

ECO authoring uses closed typed commands with stable line IDs, target owner/kind/ID/version, action and reason. Permissions, approved payload/authority digests, actors and deadline are server-captured, not author-writable. Implementation is asynchronous: owner-local real release/archive/obsolete transitions and durable correlated acknowledgements determine success. Retry cannot change the approved delegation or extend its deadline, and approval is not implementation confirmation.

Adjustment previews resolve an authorized transaction override first, then the released adjustment-type/site/company policy; they never silently use a generic part adjustment offset. Transfer previews resolve source and destination warehouses independently and optionally a released company transit role. Invalid explicit overrides block rather than fall back. These are balanced illustrative lines with source/version traces, not stock or journal execution.

Supplier/service authoring and immutable dated UnitService quotations are described in the [Purchasing guide](Purchasing-Supplier-Service-Setup.md). Subcontract definitions freeze explicit quote identity, source versions, canonical UOM/base currency, price, quantity and dates. Nominal estimation uses those frozen economics, not a later offering or the legacy hourly fields.

## Readiness, estimates and limits

Readiness is observed evidence, not a claim that all owners are currently reachable. Compare part/revision/source versions, effective date, site/warehouse and method/policy identity. A draft alternate cannot overwrite another method version's released readiness. Pending, rejected and timed-out statuses must remain visible to clients.

Rates are separately approved, dated, currency-scoped authorities, not the legacy text/hourly fields. Nominal routing estimates use observed Labor/Machine/Overhead rates with explicit resource → resource group → work-center precedence and return rate/version evidence. Missing, ambiguous or incompatible rates block totals instead of assuming zero. These are not finite scheduling estimates or actual postings.

Revision-required stock remains explicitly unavailable until revision-aware balance/movement tests pass. Stock movements, production execution, actual GL posting, finite scheduling, unsupported subcontract price evidence and unsupported output conversions are not silently enabled. Consult metadata for operation-specific limits. No setup preview changes stock, account balances or approved cost economics.

## Verification commands

The standard testhost cannot inspect its parent process in this Windows environment. The same xUnit Facts/Theories also have an in-process runner:

```powershell
dotnet run --project tests/OberstoneERP.Setup.IntegrationTests/OberstoneERP.Setup.IntegrationTests.csproj
dotnet run --project tests/OberstoneERP.Setup.IntegrationTests/OberstoneERP.Setup.IntegrationTests.csproj -- --filter PurchasedPartJourneyTests
dotnet run --project tests/OberstoneERP.Setup.IntegrationTests/OberstoneERP.Setup.IntegrationTests.csproj -- --filter ManufacturedPartJourneyTests
```

Production-provider tests are opt-in and reject any database name except `OberstoneSetupTests_<nonempty GUID>`. Set only the dedicated test connection environment variables; never reuse the application's default connection. Missing test servers are reported as skipped, not certified. Schema generation alone does not prove physical DDL, transactions or concurrent locking. See [provider tests](../tests/OberstoneERP.Setup.IntegrationTests/ProviderDatabaseTests.cs).
