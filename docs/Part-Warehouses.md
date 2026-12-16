# Part Warehouses — frontend API guide

A Part Warehouse assigns a catalog warehouse to a stock part through an existing [Part Site](Part-Sites.md). **Save the Part Site assignment ID as `itemSiteId`, the catalog warehouse ID as `referenceId`, and use the Part Warehouse assignment ID as `{id}` for edits.** A site's default warehouse does not create this assignment.

## Routes and grants

Use the authenticated tenant, company and user context. IDs are GUIDs; grants are case-sensitive. Load `GET /api/v1/inventory/parts/{partId}` (`Inventory.Items.Read`) for the parent ETag, `setupStatus`, `productType`, `capabilities`, `serialTracking`, `procurementLeadTimeDays` and overall `validation`.

| Method and path | Required grant | Success |
|---|---|---|
| `GET /api/v1/inventory/parts/{partId}/warehouses` | `Inventory.Items.Read` | 200 page of policies |
| `GET /api/v1/inventory/parts/{partId}/warehouses/{id}` | `Inventory.Items.Read` | 200 policy, including inactive, with policy ETag |
| `GET /api/v1/inventory/parts/{partId}/warehouses/hydrate?ids={id1},{id2}` | `Inventory.Items.Read` | 200 page of policies; forces inactive inclusion |
| `GET /api/v1/inventory/parts/{partId}/warehouses/options` | `Inventory.Items.Read` | 200 page of existing assignment options, not available warehouses |
| `POST /api/v1/inventory/parts/{partId}/warehouses` | `Inventory.Items.Policies.Assign` | 201 policy, policy ETag and `Location` ending in `/{id}`; send **part** `If-Match` and `Idempotency-Key` |
| `PUT /api/v1/inventory/parts/{partId}/warehouses/{id}` | `Inventory.Items.Policies.Edit` | 200 policy and new policy ETag; send **Part Warehouse** `If-Match` |

List, hydrate and options return `items`, `page`, `pageSize`, `hasMore`, without a total. `page` starts at 1 (lower values become 1); `pageSize` defaults or resets to 25 if omitted or nonpositive, capped at 100. Order is catalog warehouse ID then assignment ID. List and options default to active assignments; add `includeInactive=true` to include disabled ones. There is no search or site filter here: `search`, `kind`, `date`, `siteId` and `itemSiteId` do not narrow these results. For a site-specific grid filter policy rows by `stored.itemSiteId` across pages.

`ids` is one comma-separated string of **assignment** IDs, optional except on hydrate. Empty segments are discarded; limit 100 nonempty entries before deduplication. Missing hydrate IDs, malformed GUIDs or too many entries give 422 (`Required`, `InvalidId`, `TooManyIds`). Missing matches are omitted. Map by ID, not input order; use `pageSize=100` or follow `hasMore` even on hydrate.

Example warehouse assignment options page:

```json
{
  "items":[{"id":"88888888-8888-4888-8888-888888888888","code":"WH1","name":"Main","version":1,"isSelectable":true,"reason":null}],
  "page":1,"pageSize":25,"hasMore":false
}
```

Both warehouse and site assignment options use `OptionDto`. `id` and `version` are the assignment's; `code` and `name` come from the projected catalog reference (fallback: catalog GUID and `Unresolved reference`). `isSelectable` requires active and locally ready, not stocked or parent-ready. Invalid rows have `reason: "ReferenceNotReady"` regardless of issue. Inactive but valid rows have `reason: null` and remain disabled.

## Dependent pickers and hydration

| Selection | GET options | Required grant | Bind |
|---|---|---|---|
| Part Site | `/api/v1/inventory/parts/{partId}/sites/options` | `Inventory.Items.Read` | Assignment `id` → `itemSiteId` |
| Warehouse | `/api/v1/warehouses/options?siteId={catalogSiteId}` | `inventory.warehouses.read` | Catalog `id` → `referenceId` |
| Bin (all five uses) | `/api/v1/bins/options?warehouseId={referenceId}` | `inventory.bins.read` | Catalog `id` → corresponding bin field |

1. Pick a selectable **assignment**, not a row from `/api/v1/sites/options`. Example site option: `{"id":"11111111-1111-4111-8111-111111111111","code":"NORTH","name":"North Works","version":1,"isSelectable":true,"reason":null}`. It lacks the catalog site ID. Fetch `GET /api/v1/inventory/parts/{partId}/sites/{itemSiteId}` and take **`stored.referenceId`** as `catalogSiteId` (here `22222222-2222-4222-8222-222222222222`). Keep the site's `effective` for inherited previews.
2. For multiple sites join by assignment `id` to `GET /api/v1/inventory/parts/{partId}/sites` or `GET /api/v1/inventory/parts/{partId}/sites/hydrate?ids={id1},{id2}`. These require `Inventory.Items.Read` and return pages of `PolicyDto` with `kind: "Site"`. Same assignment paging, `ids` and activity rules as above, ordered by catalog site ID then assignment ID; no text search. If none are assigned, assign a site first and refresh the parent ETag.
3. Filter warehouses by the resolved catalog site. Exclude already assigned warehouses using **all pages** with `includeInactive=true`, keyed by `stored.referenceId` (except the row being edited). On site change clear warehouse and bins; on warehouse change clear all five bins. Don't issue unfiltered queries while waiting for a parent; discard stale responses.
4. Catalog options support `search` (trimmed substring of code or name), `page` and `pageSize`, same envelope and limits, sorted by code then ID. Bins also accept `siteId`, `storageLocationId` and one exact `binType` (e.g. `&binType=PickFace`). No `warehouseType` filter. Options ignore `includeInactive=true` and return eligible rows only. A 403 means missing access, not an empty catalog.

Catalog options return `InventoryDto`, **not** `OptionDto`. Example warehouse and bin rows, respectively:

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

For saved labels, `POST /api/v1/warehouses/hydrate` or `POST /api/v1/bins/hydrate` with catalog IDs, e.g. `{"ids":["44444444-4444-4444-8444-444444444444"]}` for bins. Same respective catalog read grants, no idempotency key. Each returns a **bare array** sorted by code then ID, including inactive/deleted matches, omitting missing ones. Over 100 IDs gives `422 BatchTooLarge`. Alternatively use `GET /api/v1/{catalog}/{id}` for one DTO and catalog ETag or `GET /api/v1/{catalog}?includeInactive=true` for a page (`catalog` = `warehouses` or `bins`). Plain lists default to active, nondeleted, not necessarily eligible. Keep ineligible (`eligibilityReason: "InactiveOrReferenceNotReady"`) and unresolved selections visible but disabled.

### Bin uses and strategies

Eligible warehouses are active and nondeleted with active, nondeleted projected company and site. Eligible bins are active and nondeleted in an eligible warehouse with an active, nondeleted matching storage location. **Eligibility does not check bin use.** Filter numeric `binType` across pages or query each allowed type separately; an empty filtered page is not the end if `hasMore` is true.

| Nullable catalog bin ID | Allowed `binType` |
|---|---|
| `defaultPutawayBinId` | 0 Standard, 2 Overstock, 9 Kanban |
| `defaultPickBinId` | 0 Standard, 1 PickFace, 9 Kanban |
| `defaultReceivingBinId` | 0 Standard, 3 Receiving |
| `defaultShippingBinId` | 0 Standard, 4 Shipping |
| `fixedBinId` (storage) | 0 Standard, 2 Overstock, 9 Kanban |

`GET /api/v1/inventory/parts/metadata` (`Inventory.Items.Read`) supplies `pickStrategies` and `putawayStrategies`. Send exact case-sensitive **strings** or null, not ordinals, numeric strings or empty strings (`422 InvalidEnum` for unknown names).

- `pickStrategy`: `FIFO`, `LIFO`, `FEFO`, `BOMBased`, `ZoneBased`, `PickByLine`.
- `putawayStrategy`: `None`, `FixedBin`, `NearestBin`, `RandomWithConfirmation`, `BulkThenPick`, `ZoneBased`.

`"None"` is an explicit putaway value, distinct from null. The API does not require `fixedBinId` for `FixedBin` or vice versa. No strategy or bin defaults are inherited.

## Assign or replace

Send `Content-Type: application/json`. Example flat POST/PUT body (`PolicySave`):

```json
{
  "referenceId":"33333333-3333-4333-8333-333333333333","itemSiteId":"11111111-1111-4111-8111-111111111111",
  "isActive":true,"isStocked":true,
  "safetyStockQty":0,"minStockQty":null,"reorderPointQty":12,"maxStockQty":null,
  "defaultPutawayBinId":null,"defaultPickBinId":"44444444-4444-4444-8444-444444444444",
  "defaultReceivingBinId":null,"defaultShippingBinId":null,"fixedBinId":null,
  "pickStrategy":"FIFO","putawayStrategy":"NearestBin"
}
```

- Supply both IDs on every write. PUT replaces, not merges. Start from `stored`, **never `effective`**. Omitted `isActive` defaults to true. Null/omitted `isStocked` becomes **true** regardless of site. Quantities, bin IDs and strategies default to null. To disable, retain the other fields and set `isActive:false`.
- Omit the five site-only fields or keep their exact `stored` sentinels: `isPurchasable:true`, `isSellable:true`, `isManufacturable:false`, `leadTimeDays:null`, `defaultWarehouseId:null`. Other flags give `422 OwnedBySite` on `isPurchasable`; supplied days or default warehouse give `OwnedBySite` on `leadTimeDays` (negative days give `NonnegativeRequired` first).
- No DELETE. Inactive rows still reserve the catalog warehouse for this part **across sites** (`422 DuplicateAssignment` on `referenceId`). Reactivate by PUT. PUT can change either ID; recheck the warehouse/site relationship and bins.
- Send one strong quoted positive Int64 tag, e.g. `If-Match: "7"`. Preserve the header string to avoid JavaScript precision loss. Missing: `428 if_match_required`; malformed, weak, multiple, wildcard or leading-zero: `400 invalid_if_match`; stale: `412 version_conflict`. Concurrent changes can also give `412 ConcurrencyConflict`. Reload and reconcile on 412.
- Use one nonblank `Idempotency-Key` (maximum 200 characters) per create, optional for PUT. Missing on create: `428 IdempotencyKeyRequired`. For uncertain outcomes retry with identical scope, method, path, key, query, content type, If-Match and body bytes. Replay (`Idempotent-Replay: true`) returns the original response, not current state. Changed content under a recorded key gives `409 IdempotencyKeyConflict`.

### Policy response

Example POST result (`ETag: "1"`), also the shape of detail, PUT and each list/hydrate item. Here the site supplies minimum 5 and maximum 40; part lead time is 7 days.

```json
{
  "id":"88888888-8888-4888-8888-888888888888","version":1,
  "partId":"55555555-5555-4555-8555-555555555555","kind":"Warehouse",
  "stored":{
    "referenceId":"33333333-3333-4333-8333-333333333333","itemSiteId":"11111111-1111-4111-8111-111111111111",
    "isActive":true,"isStocked":true,"isPurchasable":true,"isSellable":true,"isManufacturable":false,
    "safetyStockQty":0,"minStockQty":null,"reorderPointQty":12,"maxStockQty":null,
    "leadTimeDays":null,"defaultWarehouseId":null,
    "defaultPutawayBinId":null,"defaultPickBinId":"44444444-4444-4444-8444-444444444444",
    "defaultReceivingBinId":null,"defaultShippingBinId":null,"fixedBinId":null,
    "pickStrategy":"FIFO","putawayStrategy":"NearestBin"
  },
  "effective":{
    "referenceId":"33333333-3333-4333-8333-333333333333","itemSiteId":"11111111-1111-4111-8111-111111111111",
    "isActive":true,"isStocked":true,"isPurchasable":true,"isSellable":true,"isManufacturable":false,
    "safetyStockQty":0,"minStockQty":5,"reorderPointQty":12,"maxStockQty":40,
    "leadTimeDays":7,"defaultWarehouseId":null,
    "defaultPutawayBinId":null,"defaultPickBinId":"44444444-4444-4444-8444-444444444444",
    "defaultReceivingBinId":null,"defaultShippingBinId":null,"fixedBinId":null,
    "pickStrategy":"FIFO","putawayStrategy":"NearestBin"
  },
  "sources":{
    "isStocked":"Warehouse (explicit override)","isPurchasable":"Site (not stored at Warehouse)",
    "isSellable":"Site (not stored at Warehouse)","isManufacturable":"Site (not stored at Warehouse)",
    "safetyStockQty":"Warehouse","minStockQty":"Site","reorderPointQty":"Warehouse","maxStockQty":"Site","leadTimeDays":"Part"
  },
  "validation":{"isReady":true,"issues":[]},
  "evidence":[
    {
      "id":"33333333-3333-4333-8333-333333333333","kind":"Warehouse","code":"WH1","name":"Main","isActive":true,
      "state":{"status":"Observed","sourceVersion":2,"observedAt":"2026-06-10T12:05:00+00:00"},
      "parentId":"22222222-2222-4222-8222-222222222222","siteId":"22222222-2222-4222-8222-222222222222",
      "partSourceVersion":null,"isReady":null,"revisionId":null,"revisionSourceVersion":null
    },
    {
      "id":"44444444-4444-4444-8444-444444444444","kind":"Bin","code":"P1","name":"Pick 1","isActive":true,
      "state":{"status":"Observed","sourceVersion":1,"observedAt":"2026-06-10T12:10:00+00:00"},
      "parentId":"33333333-3333-4333-8333-333333333333","siteId":"22222222-2222-4222-8222-222222222222",
      "partSourceVersion":null,"isReady":null,"revisionId":null,"revisionSourceVersion":null
    }
  ]
}
```

Each null quantity follows the site independently (`Site`, even when still null); zero is an explicit `Warehouse` override. Lead time uses explicit site days (`Site`), otherwise `part.procurementLeadTimeDays` (`Part`, possibly null). The three business flags come from the site, or false if absent. An inactive site can still supply values while failing validation. `isStocked` stays local. No other source keys are emitted. Saving displayed quantities would freeze inherited values.

`evidence` contains the projected warehouse followed by each non-null bin in table order, including repeats, **not the site or `binType`**. `state.status` is `Observed`, `Inactive` or `Unknown` (missing: version 0, null timestamp, empty code, `Unresolved reference`). Neither evidence `isReady` nor `sourceVersion` is the policy's readiness or version. Changes to site, part or projections can change `effective`, `sources` and `validation` without changing the warehouse policy ETag.

## Validation and downstream effects

**Write checks apply even to drafts and disables.** Only `productType: "Stock"` permits warehouse writes (`422 StockPolicyNotApplicable` on `isStocked` even when false). A missing `itemSiteId` gives `Required`; an assignment not owned by this part in scope gives `ReferenceNotReady`. Missing scoped part or edit target: `404 PartNotFound` or `404 PolicyNotFound`; archived parent: `409 Archived`.

Quantities are nullable JSON decimals, nonnegative, less than 100000000000000, at most four fractional places. With `serialTracking` other than `None`, entered quantities must be whole. Check every supplied pair in `minStockQty ≤ reorderPointQty ≤ maxStockQty` **both before and after inheritance**. Safety stock is independent. Errors include `InvalidPrecision`, `NonnegativeRequired`, `IntegralRequired` and `InvalidStockRange` (on `reorderPointQty`). For example, a warehouse reorder point of 12 fails against an inherited minimum of 15 even on a draft.

**Readiness is separate from save success.** The linked Part Site must be active and owned (`itemSiteId`). Items needs observed, active references with positive source versions and correct parents: catalog site → company (`itemSiteId`), warehouse → catalog site (`warehouseId`, map to `referenceId`), each bin → warehouse (its bin field). Reference issues include `ReferenceNotReady`, `InactiveReference` and `IncompatibleReference`. Missing bin type adds `ReferenceNotReady`; disallowed type adds `IncompatibleBin`. Catalog and Items projections can differ temporarily. Reload before replacing an apparently missing selection.

If the parent setup is `Active` and the submitted row is active, the first readiness issue rejects the write with 422. Otherwise it can return 201/200 **with issues**. Example `validation` fragment:

```json
{"isReady":false,"issues":[{"field":"itemSiteId","code":"ReferenceNotReady","message":"Active part site required.","severity":"Error"}]}
```

Example service error (`application/problem+json`):

```json
{"type":"urn:oberstone:error:DuplicateAssignment","title":"DuplicateAssignment","status":422,"detail":"Warehouse already assigned.","code":"DuplicateAssignment","field":"referenceId","correlationId":"example-trace"}
```

**After each new successful write**, including disable, the server creates policy version 1 or increments the edited policy version, increments the part version, sets parent `setupStatus` to `Draft` and publishes `PartChangedV1`. It does not change lifecycle status or advance the site version. The returned ETag belongs to the policy, **not** the changed part. Reload the part before the next assignment, parent edit or activation. Refresh any pending activation plan: active assignments and referenced warehouse/bin versions are pinned.

Recheck parent `validation` via part detail or `POST /api/v1/inventory/parts/{partId}/validate` with `{}` (`Inventory.Items.Read`, no idempotency key). Stock activation needs at least one active stocked site and one active stocked warehouse (`Required` on `sites` or `warehouses`). These are separate existence checks. All active policies must validate, even unstocked ones; local warehouse readiness does not include full site validation. Finance, costing and applicable manufacturing method evidence must match the new part version. Other parent prerequisites still apply.

There is no warehouse release action. Part activation (`POST /api/v1/inventory/parts/{partId}/activate`, `Inventory.Items.Activate`, part ETag) and revision release (`POST /api/v1/inventory/parts/{partId}/revisions/{id}/release`, `Inventory.Items.Revision.Release`, revision ETag) are separate mutating POSTs requiring `If-Match` and `Idempotency-Key`. Revision release does not directly require a warehouse; manufactured revisions still need current method evidence. A released revision does not establish stock readiness, and `RevisionRequired` on stock currently blocks activation (`FeatureNotAvailable`).
