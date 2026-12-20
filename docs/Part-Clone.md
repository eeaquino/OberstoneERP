# Clone a Part under a new number

[Clone](../src/Modules/Inventory.Items/Commands/ClonePartHandler.cs) creates a separate **Draft** from a saved Part in the same tenant and company. It does not rename, reactivate or advance the version of the source. To copy a revision within one Part, use [revision cloning](Part-Revisions.md) instead.

## Review and submit

1. `GET /api/v1/inventory/parts/{id}` with `Inventory.Items.Read`. Review the source GUID, company, Part number and version. Keep the **source** `ETag`. Draft, Active, Inactive and **Archived** Parts can all serve as templates. Neither operational lifecycle nor activation readiness gates cloning. Deleted or out-of-scope Parts cannot be used.
2. Confirm the new number and submit once. The POST requires `Inventory.Items.Clone`, not `Inventory.Items.Create`, `Inventory.Items.Edit` or `Inventory.Items.Revision.Clone`. Read is a separate grant for GET. Grants are case-sensitive. Use an authenticated tenant, company and user and one fresh, nonblank `Idempotency-Key` (at most 200 characters) per confirmed intent.

```http
POST /api/v1/inventory/parts/01932402-8c24-7816-90fe-023de039643b/clone HTTP/1.1
Authorization: Bearer <token>
Content-Type: application/json
If-Match: "7"
Idempotency-Key: 3f80a0b2-8193-435c-abe4-d98575dd94de

{"code":"  pump-204  "}
```

Send only `code` in the `ActionSave` body. It supplies the new `partNumber` (`PUMP-204` here); `partNumber` is not the input key. `reason`, `lifecycleStatus` and `effectiveDate` do not override the template or set the clone's lifecycle. `If-Match` must be one strong quoted positive Int64 version, without leading zeros, weak prefix, wildcard or list.

## What the server saves

The server trims `code` with .NET `Trim()`, checks for 1–50 UTF-16 code units, then applies `ToUpperInvariant()`. Internal spaces remain. The number must be unused in the current tenant and company, including the source's number and numbers reserved by archived or deleted Parts. **Map errors on `partNumber` back to the `code` input.**

The server applies the [Part save rules](../src/Modules/Inventory.Items/Rules/PartSaveRules.cs) to a new record, not a raw copy. The source group must still exist in scope. Copied values must pass classification, tracking, shelf-life, quantity, lead-time, precision, weight, volume and text checks. Text is trimmed, null optional text becomes empty, and nonblank country of origin is uppercased and must be two ASCII letters. An inactive group or unresolved external reference can leave the Draft unready without preventing creation.

| Area | Result on the clone |
|---|---|
| Descriptive and classification fields | Copies name, description, search keywords, item group and product family IDs, item type and product type. |
| Units and controls | Copies base, purchase, sales and production UOM IDs, serial and lot tracking, revision control, shelf-life flag and days. |
| Ordering and trade | Copies minimum and multiple order quantities, procurement lead time, net and gross weights, volume, commodity code, country of origin and dangerous goods code. |
| Identity and status | New GUID, normalized number, version 1 and fresh creation audit. Setup-managed, never activated, `setupStatus: Draft`, `lifecycleStatus: Active`; no lifecycle dates or reason. **Active lifecycle does not mean activated setup.** |
| Other master data | No current revision, manufacturing lead time or GL account assignments. Costing method defaults to `AverageCosting`, unit cost to zero; standard cost, last purchase price and default price are unset. |
| Related records | No revisions, sites, warehouses, barcodes, alternatives, policy assignments or activation requests are cloned. Validation, evidence and capabilities are computed for the new Part, not inherited from the source. |

## Success and safe retries

A fresh success publishes `PartChangedV1` for the clone and returns **201 Created** with a `PartDto`, `Location: /api/v1/inventory/parts/{newId}` and `ETag: "1"`. Store the response under the **new** ID; never replace the source ETag with the clone's. Refresh the list and GET the clone. A 201 with `validation.isReady: false` is still a successful creation. Configure missing records and [review readiness](Part-Readiness.md) before separately activating.

After a timeout, retry the **exact original request**. Keep tenant, company, user, method, exact path and key unchanged; changing any of these can miss the receipt and execute a new command. Preserve query string, content type, source `If-Match` and body bytes, including whitespace and casing. Equivalent normalized numbers do not make different payloads identical.

[Setup write middleware](../OberstoneERP/Setup/SetupMiddleware.cs) rechecks recorded permissions. A matching stored success returns `Idempotent-Replay: true` and the original **201, body, ETag and Location** without rechecking the current source version or creating another clone. The receipt is not live detail: GET the returned ID before editing. Reconcile uncertain outcomes before changing the number or reviewed source version; confirm changed intent with a new key.

## Errors

For setup Problem Details, show `detail`, use `code` and nullable `field`, and retain `correlationId`.

| HTTP | Client action |
|---|---|
| 401 / 403 / 404 | Check authentication, scope and grant (`permission_denied`). `PartNotFound` includes deleted and out-of-scope sources. |
| 428 / 400 | Supply missing `If-Match` (`if_match_required`) or correct a malformed tag (`invalid_if_match`). Missing, blank or repeated keys give `IdempotencyKeyRequired` (428); oversized keys give `InvalidIdempotencyKey` (400). |
| 412 | `version_conflict` or `ConcurrencyConflict`: reload and review the source; do not silently substitute the latest tag. |
| 409 | `IdempotencyKeyConflict`: different request content for a stored key. Reconcile the original result. For `DatabaseConstraintConflict`, refresh and check for competing writes. |
| 422 | Missing, null, blank or overlong `code` gives `InvalidLength`; a reserved number gives `DuplicatePartNumber`. Both target `partNumber`. For other fields such as `itemGroupId` (`ReferenceNotReady`), address the source data or choose a different template; the clone request cannot override those fields. |
