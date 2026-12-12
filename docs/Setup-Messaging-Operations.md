# Setup messaging operations

Implemented ROOT infrastructure API in [MessagingOperationsEndpoints.cs](../OberstoneERP/Setup/MessagingOperationsEndpoints.cs), using the actual Anoi.ModuleMessenger **1.0.1** entities and scoped `IOutboxAdminStorage`. No SDK, frontend, migration, or production-database update is implemented here.

## Composition requirement

The parent composition root must call `modelBuilder.AddMessagingOperationsModel()` in the existing shared context's model construction. This registers the ROOT-owned `__Setup_MessagingRequeueAudit` table. Generate/review/deploy its migration through the approved deployment process, before exposing requeue against an existing database. Without registration/schema, requeue fails and the outer transaction rolls back; do not claim durable audit before this wiring/deployment.

Retain existing authentication, exception mapping, `SetupWriteMiddleware`, and `AddEf10MessagingStorage<OberstoneDbContext>()`. The endpoint and `IOutboxAdminStorage` must resolve within the **same request DI scope and exact shared context**. The current EF10 adapter joins its context's outer transaction. Requeue refuses to operate without that transaction. No independent transaction, business entity mutation, owner-navigation traversal, event-history mutation, watermark advancement, or message deletion is added.

## Routes and permissions

All routes require authentication and `setup.messaging.read`. Additional permissions are exact strings, enforced through `IRequestScope.HasPermission` so ROOT receipts capture permissions for replay. Endpoint metadata carries required command permissions; response `capabilities` gives permission names, current `canRequeue`, scan/page limits, and idempotency requirement.

| Method | Route beneath `/api/v1/setup/messaging` | Contract |
|---|---|---|
| GET | `/status` | Actor-scoped **scan-window** counts of published/pending/dead-letter/leased/retry-scheduled rows. No global head or consumers by default. |
| GET | `/status?SystemWide=true` | Requires **also** `setup.messaging.system-admin`; explicitly system-scoped scan-window counts plus global event-log head and independent consumer watermarks/lag. |
| GET | `/deadletters?PageSize=25` | Actor-scoped typed message metadata, page size capped at 100. |
| GET | `/events/{EventId}` | Scoped pollable outbox state and immutable event-log presence/sequence. |
| POST | `/events/{EventId}/requeue` | Requires **also** `setup.messaging.requeue`, and ROOT's `Idempotency-Key` header. No body is required. |

A system administrator does **not** bypass scope on dead-letter listing, event polling, or requeue. There is no raw-payload/error-detail API. Message DTOs intentionally omit compressed payload, CLR type identity, `LastError`, and lease-worker identity; `hasError`/`hasLease` report only scoped state.

## Encoded scope validation

The package stores **GZip JSON**. ROOT reads decoded top-level `TenantId` and `CompanyId` property names case-insensitively; duplicate case-insensitive scope keys, malformed JSON/GZip, missing/invalid GUIDs, or empty TenantId are unknown scope. Compressed and decompressed payloads are each limited to 1 MiB, JSON depth to 64. This is inspection only: no CLR type activation or upcasting occurs.

Tenant must match authenticated actor TenantId. Company must match actor CompanyId, except the implemented tenant-global catalog contracts: Finance bootstrap `Tenant`/`Currency`, Inventory `Uom`, and Inventory `Conversion` without an item reference may have `CompanyId=Guid.Empty`, still only in the matching tenant. Unknown empty-company contracts are not treated as global. Caller headers/body cannot override authenticated scope.

Proven foreign tenant/company returns **404**, not existence metadata; unknown encoded scope returns **422** for targeted operations. Unknown/foreign rows are omitted from scoped lists/counts. System counts are intentionally broader only after explicit authorization; they are never presented as actor counts.

## Bounded pagination and count semantics

Each outbox scan materializes at most **1000** rows, ordered by Id; payload decoding is client-side and bounded, with no provider-specific JSON SQL. `/deadletters` scans only committed unpublished dead letters and stops once its scoped page is full or the scan limit is reached. Even an empty page can have `hasMore=true` when the actor's rows occur later. Follow `continuation` until exhausted: do not infer there are no owned rows from an empty first page.

Tokens are ASP.NET Data Protection protected, bound to tenant/company and operation. Return them as the `Continuation` query parameter. Tampering, cross-scope or cross-operation use gives 400. Persist/shared Data Protection keys according to deployment topology. Numeric offsets are not exposed.

`/status` counts describe **only the current scan window**, labelled `ActorScanWindow` or `SystemScanWindow`; they are not global totals or a guaranteed complete actor total. Follow continuation for more windows. Pending includes leased and retry-scheduled unpublished/non-dead-letter rows, so those categories overlap. Lease count includes stale recorded lease owners; retry-scheduled means ownerless with a future retry instant.

System consumers are separately bounded to 1000 ordered rows; `consumersTruncated` conservatively indicates possible additional consumers. Head/watermark lag is systemwide, not tenant lag or a per-event completion guarantee. No consumer processed-ID arrays are exposed. An exactly-full scan can provide a continuation whose next page is empty. Pagination is a live view, not a snapshot: concurrent relay writes can change membership/offsets, so refresh for current operations rather than using it as a consistent accounting total.

## Requeue, atomicity and audit

Only a committed **unpublished dead letter with no lease owner or recorded lease expiry** can be requeued. Published, non-dead-letter and leased states give meaningful **409** Problem Details; expired worker leases are not stolen. Authorization precedes state validation. The storage bool is checked for concurrent state changes. Storage resets retry/dead-letter/error scheduling, preserving EventId, creation instant, payload bytes, event name/version and type name; the event log is never rewritten.

Successful storage requeue, one durable `MessagingRequeueAudit` row (actor scope/user, EventId, previous retry count, trace ID, SHA-256 key digest), and the existing ROOT request receipt commit in **one outer transaction**. Request receipt replay returns the original correlation/audit ID without requeueing or inserting another audit row, and rechecks both original command permissions. The key itself is not logged or stored in plaintext by this feature. Structured ILogger records `TraceId`, `EventId`, actor key and audit ID as a **staged** operation, not proof of commit; the durable audit/receipt establish committed success. The API does not promise exactly-once delivery or that downstream business effects have completed.

Missing idempotency header: 428; conflicting replay content/state: 409; outsiders/absent event: 404; unknown encoded scope: 422. ROOT middleware supplies standard `application/problem+json` with correlation ID. Polling is read-only and requires no idempotency key.

## Verification boundary

[MessagingOperationsTests.cs](../tests/OberstoneERP.Setup.IntegrationTests/MessagingOperationsTests.cs) exercises real HTTP bootstrap, actual storage registration, scoped/unauthenticated/permission denial, tenant/company hiding, metadata without payload/error leakage, case-insensitive scope, global catalog isolation, unknown payload rejection, lease/state denial, immutable requeue identity, durable audit/ROOT replay, replay permission revocation, explicit system authorization, and continuation past 1000 foreign rows.

Tests use the existing `TestApplication` uniquely named SQLite **memory** database; only test-specific infrastructure outbox poison rows are inserted directly. No actual application database, business seeding, containers, provider provisioning or deletion is involved. Authoring does not imply tests have run; the parent controls build/test execution after model registration. SQLite tests do not prove SQL Server/PostgreSQL/MySQL locking, provider serialization retries, or production migrations; those remain the parent/provider-test responsibility.
