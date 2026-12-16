# Part Sites — frontend API guide

A Part Site is an assignment of an existing company site to one part. **Use the catalog site ID for `referenceId`; use the assignment ID for editing, hydration and the `itemSiteId` of a Part Warehouse.** They are different GUIDs. The default warehouse and bins are catalog IDs, not assignments.

## Routes and grants

Use the authenticated tenant, company and user context. Permission names are case-sensitive. All path IDs are GUIDs. Load `GET /api/v1/inventory/parts/{partId}` (`Inventory.Items.Read`) for the parent ETag, `setupStatus`, `productType`, `itemType`, `serialTracking`, `procurementLeadTimeDays`, `capabilities` and overall `validation`.

| Method and path | Required grant | Success |
|---|---|---|
| `GET /api/v1/inventory/parts/{partId}/sites` | `Inventory.Items.Read` | 200 page of policies |
| `GET /api/v1/inventory/parts/{partId}/sites/{id}` | `Inventory.Items.Read` | 200 policy, including inactive, with policy ETag |
| `GET /api/v1/inventory/parts/{partId}/sites/hydrate?ids={id1},{id2}` | `Inventory.Items.Read` | 200 page of policies, forces inactive inclusion |
| `GET /api/v1/inventory/parts/{partId}/sites/options` | `Inventory.Items.Read` | 200 page of assignment options, **not** available catalog sites |
| `POST /api/v1/inventory/parts/{partId}/sites` | `Inventory.Items.Policies.Assign` | 201 policy, policy ETag and `Location` ending in `/{id}`; send **parent** `If-Match` and `Idempotency-Key` |
| `PUT /api/v1/inventory/parts/{partId}/sites/{id}` | `Inventory.Items.Policies.Edit` | 200 policy with new policy ETag; send **policy** `If-Match` |

List, hydrate and options return `items`, `page`, `pageSize`, `hasMore`, without a total. `page` starts at 1 (lower values become 1); `pageSize` defaults to 25, resets to 25 if nonpositive and caps at 100. Order is catalog site ID then assignment ID. Only active assignments appear by default; use `includeInactive=true` to find disabled rows. `search`, `kind` and `date` do not filter these pages.

`ids` is one comma-separated string of **assignment** IDs, optional except on hydrate. Empty segments are discarded; up to 100 nonempty entries before deduplication. Missing hydrate IDs, malformed IDs or too many yield 422 (`Required`, `InvalidId`, `TooManyIds`). Missing rows are omitted, not represented by placeholders. Map by ID, not request order. Set `pageSize=100` or follow `hasMore` even on hydrate.

Example assignment options page:

```json
{
  "items": [{"id":"11111111-1111-4111-8111-111111111111","code":"NORTH","name":"North Works","version":1,"isSelectable":true,"reason":null}],
  "page":1,"pageSize":25,"hasMore":false
}
```

`id` and `version` belong to the assignment. Labels come from the projected site; unresolved labels fall back to the site GUID and `Unresolved reference`. `isSelectable` requires an active assignment and ready site validation, not a ready parent. Invalid rows have `reason: "ReferenceNotReady"` regardless of issue; inactive but otherwise valid rows have `reason: null` and are still disabled.

## Assign or replace

Send `Content-Type: application/json`. This flat POST/PUT body is for a stock part at North Works:

```json
{
  "referenceId":"22222222-2222-4222-8222-222222222222",
  "isActive":true,"isStocked":true,"isPurchasable":true,"isSellable":true,"isManufacturable":false,
  "safetyStockQty":2.5,"minStockQty":5,"reorderPointQty":10,"maxStockQty":40,
  "leadTimeDays":null,"defaultWarehouseId":"33333333-3333-4333-8333-333333333333",
  "defaultPutawayBinId":null,"defaultPickBinId":"44444444-4444-4444-8444-444444444444"
}
```

- PUT replaces the fields. Start from `stored`, not `effective` or the response wrapper. Omitted `isActive`, `isPurchasable` and `isSellable` default to true; `isManufacturable` defaults to false. Null/omitted `isStocked` copies the part stock capability **at save time**. Optional quantities, days and default IDs default to null. Do not send a partial disable: retain the other fields and set `isActive:false`.
- There is no delete route. An inactive row still reserves the site for the part (`422 DuplicateAssignment` on `referenceId`); reactivate by PUT. PUT can also change `referenceId` to an unassigned site. Review linked warehouse assignments first.
- Send one strong quoted positive Int64 tag, e.g. `If-Match: "7"`. Keep the header string to avoid JavaScript precision loss. Missing: `428 if_match_required`; malformed, weak, multiple, wildcard or leading-zero: `400 invalid_if_match`; stale: `412 version_conflict`. On 412 reload and reconcile before retrying; concurrent changes can also give `412 ConcurrencyConflict`.
- Use one nonblank `Idempotency-Key` (up to 200 characters) per create; optional for PUT. Missing on create: `428 IdempotencyKeyRequired`. For an uncertain outcome retry the same method/path, scope, key, query, content type, If-Match and exact body bytes. Replay returns the original response (`Idempotent-Replay: true`), not a fresh read. Changed content under a recorded key gives `409 IdempotencyKeyConflict`.

### Policy response

Example POST result (`ETag: "1"`), also the shape of detail, PUT and each list/hydrate item:

```json
{
  "id":"11111111-1111-4111-8111-111111111111","version":1,
  "partId":"55555555-5555-4555-8555-555555555555","kind":"Site",
  "stored":{
    "referenceId":"22222222-2222-4222-8222-222222222222","itemSiteId":null,
    "isActive":true,"isStocked":true,"isPurchasable":true,"isSellable":true,"isManufacturable":false,
    "safetyStockQty":2.5,"minStockQty":5,"reorderPointQty":10,"maxStockQty":40,
    "leadTimeDays":null,"defaultWarehouseId":"33333333-3333-4333-8333-333333333333",
    "defaultPutawayBinId":null,"defaultPickBinId":"44444444-4444-4444-8444-444444444444",
    "defaultReceivingBinId":null,"defaultShippingBinId":null,"fixedBinId":null,"pickStrategy":null,"putawayStrategy":null
  },
  "effective":{
    "referenceId":"22222222-2222-4222-8222-222222222222","itemSiteId":null,
    "isActive":true,"isStocked":true,"isPurchasable":true,"isSellable":true,"isManufacturable":false,
    "safetyStockQty":2.5,"minStockQty":5,"reorderPointQty":10,"maxStockQty":40,
    "leadTimeDays":7,"defaultWarehouseId":"33333333-3333-4333-8333-333333333333",
    "defaultPutawayBinId":null,"defaultPickBinId":"44444444-4444-4444-8444-444444444444",
    "defaultReceivingBinId":null,"defaultShippingBinId":null,"fixedBinId":null,"pickStrategy":null,"putawayStrategy":null
  },
  "sources":{"leadTimeDays":"Part"},"validation":{"isReady":true,"issues":[]},
  "evidence":[
    {
      "id":"22222222-2222-4222-8222-222222222222","kind":"Site","code":"NORTH","name":"North Works","isActive":true,
      "state":{"status":"Observed","sourceVersion":3,"observedAt":"2026-06-10T12:00:00+00:00"},
      "parentId":"66666666-6666-4666-8666-666666666666","siteId":null,
      "partSourceVersion":null,"isReady":null,"revisionId":null,"revisionSourceVersion":null
    },
    {
      "id":"33333333-3333-4333-8333-333333333333","kind":"Warehouse","code":"WH1","name":"Main","isActive":true,
      "state":{"status":"Observed","sourceVersion":2,"observedAt":"2026-06-10T12:05:00+00:00"},
      "parentId":"22222222-2222-4222-8222-222222222222","siteId":"22222222-2222-4222-8222-222222222222",
      "partSourceVersion":null,"isReady":null,"revisionId":null,"revisionSourceVersion":null
    }
  ]
}
```

Only `leadTimeDays` is inherited. Null uses `part.procurementLeadTimeDays` (possibly null) and source `Part`; an explicit value, including zero, uses `Site`. No other source keys are emitted. Saving the displayed 7 instead of null would freeze the override. Parent changes or refreshed references can change the response without changing the policy version.

`evidence` contains the site and optional default warehouse, **not the bins**. Its projected `state.status` is `Observed`, `Inactive` or `Unknown` (missing: version 0, null timestamp, empty code, `Unresolved reference`). Do not use evidence `isReady` or `sourceVersion` as the assignment's readiness or version.

## Dependent catalog pickers

These are separate, company-scoped reads. The grants below apply to options, list, detail and hydration; the policy grants do not confer catalog access. Treat 403 as missing access, not an empty list.

| Selection | GET options | Required grant | Bind |
|---|---|---|---|
| Site | `/api/v1/sites/options` | `scope.sites.read` | `id` → `referenceId`; active, nondeleted sites, including already assigned ones |
| Default warehouse | `/api/v1/warehouses/options?siteId={referenceId}` | `inventory.warehouses.read` | `id` → `defaultWarehouseId`; eligible warehouses at that site |
| Putaway / pick | `/api/v1/bins/options?warehouseId={defaultWarehouseId}` | `inventory.bins.read` | `id` → `defaultPutawayBinId` or `defaultPickBinId`; restrict by use below |

All three accept `search` (trimmed substring of code or name), `page`, `pageSize`; same page envelope/limits as above, sorted by code then ID. Options ignore `includeInactive=true`. They return **catalog DTOs**, not assignment options. Example `items[0]` for each, in table order:

```json
{
  "id":"22222222-2222-4222-8222-222222222222","code":"NORTH","name":"North Works",
  "companyId":"66666666-6666-4666-8666-666666666666","isActive":true,"isDeleted":false,"version":3,
  "timeZoneId":"UTC","kind":"Site","defaultCurrencyId":null,"siteType":0,"description":null,
  "locale":null,"symbol":null,"decimalPlaces":null
}
```

```json
{
  "id":"33333333-3333-4333-8333-333333333333","kind":"Warehouse","code":"WH1","name":"Main",
  "companyId":"66666666-6666-4666-8666-666666666666","isActive":true,"isDeleted":false,"isEligible":true,"version":2,
  "siteId":"22222222-2222-4222-8222-222222222222","warehouseId":null,"storageLocationId":null,
  "baseUomId":null,"targetUomId":null,"itemId":null,"conversionFactor":null,"uomClass":null,"decimalPlaces":null,"symbol":null,
  "warehouseType":0,"binType":null,"maxWeightCapacity":null,"maxVolumeCapacity":null,"maxItemQuantity":null,"maxSkuCount":null,
  "scopeSourceVersion":3,"scopeObservedAt":"2026-06-10T12:00:00+00:00","eligibilityReason":"Eligible"
}
```

```json
{
  "id":"44444444-4444-4444-8444-444444444444","kind":"Bin","code":"P1","name":"Pick 1",
  "companyId":"66666666-6666-4666-8666-666666666666","isActive":true,"isDeleted":false,"isEligible":true,"version":1,
  "siteId":"22222222-2222-4222-8222-222222222222","warehouseId":"33333333-3333-4333-8333-333333333333",
  "storageLocationId":"77777777-7777-4777-8777-777777777777",
  "baseUomId":null,"targetUomId":null,"itemId":null,"conversionFactor":null,"uomClass":null,"decimalPlaces":null,"symbol":null,
  "warehouseType":null,"binType":1,"maxWeightCapacity":null,"maxVolumeCapacity":null,"maxItemQuantity":null,"maxSkuCount":null,
  "scopeSourceVersion":null,"scopeObservedAt":null,"eligibilityReason":"Eligible"
}
```

1. Disable already assigned sites using **all pages** of policies with `includeInactive=true`, keyed by `stored.referenceId`. When site changes, clear warehouse and both bins. When warehouse changes, clear both bins. Discard late responses for the previous parent. Omitting parent filters does not constrain the results to the current selection.
2. A warehouse must be active and nondeleted with active, nondeleted projected company and site. A bin must also be active and nondeleted in an eligible warehouse and an active, nondeleted matching storage location. Bins additionally support `siteId`, `storageLocationId` and a single exact `binType` filter. No storage location ID goes into a site save.
3. Catalog eligibility does **not** check intended use. Allow putaway types **0 Standard, 2 Overstock, 9 Kanban**; pick types **0 Standard, 1 PickFace, 9 Kanban**. Filter numeric `binType` across pages or query one type at a time (e.g. `&binType=PickFace`). An empty filtered page is not the end if `hasMore` is true.
4. For saved labels use `POST /api/v1/sites/hydrate`, `POST /api/v1/warehouses/hydrate` or `POST /api/v1/bins/hydrate` with e.g. `{"ids":["44444444-4444-4444-8444-444444444444"]}` for bins. These read-only POSTs need no idempotency key. Each returns a **bare array** of the corresponding DTO, ordered by code then ID, including inactive/deleted matches; over 100 IDs gives `422 BatchTooLarge`. Missing IDs are omitted. Keep unavailable selections visible but disabled.
5. Alternatively use `GET /api/v1/{catalog}/{id}` for one DTO and catalog ETag, or `GET /api/v1/{catalog}?includeInactive=true` for a page (`catalog` = `sites`, `warehouses`, `bins`). Plain lists default to active, nondeleted, not necessarily eligible. Ineligible warehouse/bin rows have `eligibilityReason: "InactiveOrReferenceNotReady"`.

## Validation and downstream effects

**Always enforced on writes**, even when disabling or saving a draft:

- Non-stock/service parts may have a non-stock site. Leave `isStocked` false/null, `isManufacturable` false and all quantities and warehouse/bin defaults null (even zero quantities count as supplied). Otherwise `422 StockPolicyNotApplicable`. Lead time and purchase/sale flags are allowed.
- Quantities are nullable JSON decimals, nonnegative, less than 100000000000000, with at most four fractional places. Serial tracking other than `None` requires whole quantities. Compare every supplied pair in `minStockQty ≤ reorderPointQty ≤ maxStockQty`; safety stock is independent. Days are nullable nonnegative integers. Errors include `InvalidPrecision`, `NonnegativeRequired`, `IntegralRequired`, `InvalidStockRange` (on `reorderPointQty`).
- Omit or leave null the warehouse-only `itemSiteId`, `defaultReceivingBinId`, `defaultShippingBinId`, `fixedBinId`, `pickStrategy`, `putawayStrategy` (`422 WarehousePolicyOnly` on `itemSiteId`). Do not expose ABC or cycle count fields as site API inputs.

**Readiness is separate from save success.** The Items projection needs active, observed references with positive source versions and the right parents: site → company, warehouse → site, bin → warehouse. Map validation `siteId` to the request's `referenceId`. Both bins require a default warehouse. Unknown bin use blocks readiness; incompatible types give `IncompatibleBin`. `isManufacturable:true` requires a `Manufactured` part (`IncompatibleClassification`). Catalog changes may not yet be observed; reload the policy rather than assuming a valid picker choice guarantees readiness.

If the parent is `Active` and the submitted assignment is active, the first readiness issue rejects the save with 422. Otherwise a save can return 201/200 **with issues**. Example `validation` fragment:

```json
{"isReady":false,"issues":[{"field":"siteId","code":"ReferenceNotReady","message":"Reference has not been observed in this scope.","severity":"Error"}]}
```

Other reference issues include `InactiveReference`, `IncompatibleReference` and `Required`. Missing scoped part or assignment gives `404 PartNotFound` or `404 PolicyNotFound`; an archived parent rejects writes (`409 Archived`). Service errors use `application/problem+json`, for example:

```json
{"type":"urn:oberstone:error:DuplicateAssignment","title":"DuplicateAssignment","status":422,"detail":"Site already assigned.","code":"DuplicateAssignment","field":"referenceId","correlationId":"example-trace"}
```

**After every successful new write**, including disable, the server creates policy version 1 or increments the edited policy version, increments the part version, sets the part's `setupStatus` to `Draft` and publishes `PartChangedV1`. This is not a lifecycle-status change. The response ETag is **not** the updated parent tag. Reload the part before another assignment, parent edit or activation; refresh version-dependent readiness and any linked warehouse policies.

A default warehouse does not create a Part Warehouse. Stock activation needs at least one active stocked site and one active stocked warehouse assignment, plus validation of all active policies and other part prerequisites. Warehouse policies require an active owned site for readiness. They inherit site purchase/sale/manufacturing flags, missing quantities and effective lead time, not site bin defaults or `isStocked`. Changing site, ranges or activity can invalidate linked warehouses without rewriting them or surfacing their issues in the site response. Recheck the parent's `validation` before reactivation.
