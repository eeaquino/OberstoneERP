# Part revisions: client reference

At `abb5666`, Inventory.Items exposes 17 revision operations (seven reads and ten writes) under `/api/v1/inventory/parts/{partId}/revisions`. Append the suffixes below to that path; `—` means the collection itself. `partId` and `id` are GUIDs, not part numbers or revision codes. Use the authenticated tenant, company and user context described in the [setup client guide](Setup-Client-Guide.md). A revision must belong to the specified part in that scope.

**Keep two ETags.** Create against the **part**; edit, transition, clone and delete against the **revision**. Each successful write advances the part, but its response describes only the resulting revision. Reload the part before using its version again.

## Reads

All seven GETs require `Inventory.Items.Read`. Success is HTTP 200. Only revision detail sets a revision `ETag` on read.

| Method | Suffix | Query | Result |
|---|---|---|---|
| GET | — | `page`, `pageSize`, `search`, `ids` | Revision page, all nondeleted statuses |
| GET | `/hydrate` | Same, `ids` required | Revision page, not a positional array |
| GET | `/options` | Same as list | Option page, including unselectable rows |
| GET | `/{id}` | None | Revision + `ETag` |
| GET | `/effective` | `date` (defaults to UTC today) | One revision or **empty response body** |
| GET | `/{id}/history` | `page`, `pageSize` | Transition page, oldest first, then by transition ID |
| GET | `/differences` | `leftId`, `rightId` (revision GUIDs) | Bare array of changed fields |

Pages look like `{"items":[],"page":1,"pageSize":25,"hasMore":false}`. Follow `hasMore`; there is no total. Page numbers below 1 become 1. Nonpositive or omitted sizes mean 25, maximum 100. An offset beyond signed 32-bit range returns `400 page_out_of_range`.

- List, hydrate and options sort by `revisionCode`, then `id`. `search` is a substring of the code only; case sensitivity depends on the store. `ids` is one comma-separated string of up to 100 GUIDs. Empty segments are removed; duplicates count toward the limit. Missing hydration IDs (`Required`), invalid IDs (`InvalidId`) and excess IDs (`TooManyIds`) give 422. Filters intersect. Missing or deleted matches are omitted. Map by ID and page through results even for hydration.
- `includeInactive` does not change these results. Neither `date` nor `kind` filters the list, hydration or options. An option has `id`, `code` (revision code), `name` (specification, falling back to code only for null, not `""`), `version`, `isSelectable` and nullable `reason`. `isSelectable` means **Released with a start date**, even for future, expired or nondefault revisions. Otherwise `reason` is `Revision is not released.` or `Revision effectivity has not been established.`
- For the default on a particular day, use `/effective?date=2030-01-01`. Only currently `Released` defaults with a start and `effectiveFrom <= date < effectiveTo` qualify; a null end is open. Multiple matches give `409 AmbiguousRevision`. For no match, check for zero body bytes **before parsing JSON**: the handler passes null to `Send.OkAsync`, and the [FastEndpoints 8.1.0 serializer](https://github.com/FastEndpoints/FastEndpoints/blob/5fa8204a962734182aa7317fd4cd72ba88586ebd/Src/Library/Config/SerializerOptions.cs) writes nothing. This is not a 404, 204 or JSON `null`. This query does not reconstruct past status: obsoleting a revision removes it even from lookups for earlier dates.
- History entries have `id` (transition), `revisionId`, `fromStatus`, `toStatus`, nullable `reason`, `actorId` and `at` (offset timestamp). Only the six status transitions below add rows, not create, edit, clone or delete. This is not a snapshot or edit log.
- Differences compare two visible revisions of the same part. Only unequal values appear, in this order: `specification`, `notes`, `effectiveFrom`, `effectiveTo`, `isDefault`. `left` and `right` are **strings or null**, including date strings and capitalized Boolean text: `[{"field":"isDefault","left":"True","right":"False"}]`. `[]` means these fields match, not necessarily the code, status, approval or lineage. Missing GUID parameters default to empty GUIDs and normally fail revision lookup.

## Revision JSON and full saves

Example create or PUT body (`Content-Type: application/json`):

```json
{
  "revisionCode": "b",
  "specification": "Use the revised inspection limits",
  "effectiveFrom": "2030-01-01",
  "effectiveTo": null,
  "isDefault": true,
  "notes": ""
}
```

Example created revision (also the shape of detail, list items and write results):

```json
{
  "id": "018ecb51-35c3-7f5e-88ad-79edf7097a9a",
  "partId": "018ecb50-f854-7d78-ac67-ab2cb98ccda0",
  "version": 1,
  "revisionCode": "B",
  "specification": "Use the revised inspection limits",
  "status": "Draft",
  "effectiveFrom": "2030-01-01",
  "effectiveTo": null,
  "isDefault": true,
  "clonedFromRevisionId": null,
  "approvedBy": null,
  "approvedAt": null,
  "releasedAt": null,
  "notes": ""
}
```

- **PUT replaces all six save fields**, not a patch. `revisionCode` is required, trimmed, 1–50 characters and uppercased invariantly. Codes must be unique per part (`422 DuplicateRevisionCode`). Do not reuse deleted codes: the unique index remains even if the soft-delete filter hides the duplicate from validation (`409 DatabaseConstraintConflict`).
- `specification` (max 1,000) and `notes` (max 2,000) are trimmed; omitted or null values become `""` on save. Readers should accept null too. Invalid lengths or required blank text give `422 InvalidLength`.
- Dates are nullable `YYYY-MM-DD` strings, omitted means null. If both exist, end must be strictly later (`422 InvalidInterval` on `effectiveTo`). `isDefault` is a JSON Boolean, default **true** if omitted. Overlap is checked at release, not on draft save.
- Other fields are server-owned. GUIDs are strings; `version` is a positive Int64 JSON number, **not** the business code. Preserve the quoted ETag rather than rounding large versions. `status` is a case-sensitive string, not an enum number. `clonedFromRevisionId` and `approvedBy` are nullable GUIDs. `approvedAt` is a nullable ISO date-time (UTC when set; a reloaded `DateTime` may lack a zone suffix); `releasedAt` is a nullable ISO offset timestamp. No `releasedBy`, `transitionReason`, `isDeleted` or parent version is returned.

## Write matrix

Each permission below is exact. All writes require `If-Match`; all POSTs also require `Idempotency-Key`. Send a JSON object, including a body on DELETE. Every success returns a revision and its `ETag`; both 201 responses also return `Location` for the new detail.

| Method | Suffix | Permission | Allowed status → result | Body | HTTP |
|---|---|---|---|---|---|
| POST | — | `Inventory.Items.Revision.Create` | New → Draft | Full save | 201 |
| PUT | `/{id}` | `Inventory.Items.Revision.Edit` | Draft → Draft | Full save | 200 |
| POST | `/{id}/submit` | `Inventory.Items.Revision.Submit` | Draft → InReview | `{}` | 200 |
| POST | `/{id}/approve` | `Inventory.Items.Revision.Approve` | InReview → Approved | `{}` | 200 |
| POST | `/{id}/reject` | `Inventory.Items.Revision.Reject` | InReview → Rejected | `reason` | 200 |
| POST | `/{id}/return-to-draft` | `Inventory.Items.Revision.ReturnToDraft` | InReview, Approved or Rejected → Draft | `reason` | 200 |
| POST | `/{id}/release` | `Inventory.Items.Revision.Release` | Approved → Released | `{}` | 200 |
| POST | `/{id}/obsolete` | `Inventory.Items.Revision.Obsolete` | Released → Obsolete | `reason` | 200 |
| POST | `/{id}/clone` | `Inventory.Items.Revision.Clone` | Any visible status → **new** Draft | `code` | 201 |
| DELETE | `/{id}` | `Inventory.Items.Revision.Delete` | Draft → soft-deleted Draft | `reason` | 200 |

**Reasons.** Send e.g. `{"reason":"Correct inspection limits"}` where indicated. Required reasons must contain 1–500 characters after trimming. History records the submitted reason, not the trimmed value, even if supplied on submit, approve or release. Approval sets actor and time; rejection and return to draft clear them. Release stamps release time. The shared action fields `lifecycleStatus` and `effectiveDate` do not control revisions. There is no direct resubmit from Rejected or return to draft from Released or Obsolete.

**Clone.** Use `{"code":"C"}`, not `revisionCode`, with the **source** revision ETag. The same code validation applies (errors name `revisionCode`). The new draft gets a new ID, version 1 and `clonedFromRevisionId` pointing to the source. It copies specification, dates, default flag and notes through save validation, not approval, release, history or manufacturing evidence. The source and its tag do not change. PUT the copy before submission to adjust any inherited default interval that would conflict.

**Delete.** The returned revision still says `Draft`. Remove it from the UI after success; subsequent reads, including history, cannot find it. There is no restore route. Create, PUT and all action POSTs reject an archived parent (`409 Archived`); DELETE has no equivalent parent-status check. Non-draft PUT returns `422 ImmutableRevision`; non-draft DELETE returns `409 ImmutableRevision`. Invalid status transitions return `409 InvalidTransition`.

## Release checks and limits

- Supported parent item types are `Purchased`, `Manufactured` and `Service` (despite the narrower `409 FeatureNotAvailable` message). Company and base UOM references must be observed with positive source versions and active; the part group must be active. Missing or inactive evidence can return `422 ReferenceNotReady` or `InactiveReference`. `effectiveFrom` is mandatory (`422 Required`), even for nondefaults.
- For `Manufactured`, the service checks the revision at its start date and the part's positive minimum order quantity or 1. For each active manufacturable part-site, exactly one applicable released, nonretired default manufactured method is needed. Site-specific matches take precedence over global ones; with no such sites, a global method is checked. Date and quantity upper bounds are exclusive. Readiness must cover current part/revision versions, UOM, BOM and routing. Output must use the part base UOM with factor 1 and positive quantity (integral for serial tracking). See `GET /api/v1/inventory/parts/{partId}/manufacturing-evidence` for diagnostics. Errors include `422 AmbiguousMethod`, `ReferenceNotReady`, `IncompatibleOutputUom`, `PositiveRequired` and `IntegralRequired`.
- A default must not overlap another released default for that part (`422 OverlappingDefaultRevision` on `effectiveFrom`). Adjacent intervals are valid. Release does not close, demote or obsolete a predecessor. Plan end dates before release: an open-ended released default cannot be shortened by PUT. Obsoleting it immediately removes it from effective selection; there is no scheduled cutover action. Gaps and released nondefaults are possible. Revision release is not part activation or proof of downstream readiness.

## Versions, failures and retry

1. For collection POST, GET `/api/v1/inventory/parts/{partId}` and use its `ETag`. For every other write use detail `GET /api/v1/inventory/parts/{partId}/revisions/{id}` or the last successful result for that revision. Send exactly one strong quoted positive decimal version, e.g. `If-Match: "7"`. Missing → `428 if_match_required`; weak, wildcard, unquoted, leading zero or multiple → `400 invalid_if_match`; stale → `412 version_conflict`.
2. Prepare one nonblank `Idempotency-Key` (at most 200 characters) per logical command. Required for POST (`428 IdempotencyKeyRequired`), optional but recommended for PUT and DELETE. Overlong keys give `400 InvalidIdempotencyKey`. Keyed request and buffered result are each limited to 1 MiB (`413`). New revisions start at 1; existing-row mutations increment the revision and all successful commands increment the parent. Invalidate cached lists, options, history, effective results and part detail.
3. After a timeout or lost response, replay the **identical** keyed request as the same tenant/company/user: same method, exact path, query string, content type, `If-Match` and body bytes. Do not reserialize, refresh the tag or change the key on that retry. A committed receipt rechecks recorded permissions and returns the original status, body, ETag and any Location with `Idempotent-Replay: true`. This can be older than current state. Changing content or the precondition under the same scoped route/key gives `409 IdempotencyKeyConflict`. An unkeyed write has no receipt; reload and reconcile before deciding to submit again.
4. For a confirmed `412` (including `ConcurrencyConflict` from a concurrent save), reload revision and parent, review changes and current permissions/status, then issue a **new** command with a fresh key and correct tag if still appropriate. For `422`, fix the named field or wait for the required owner evidence and recheck; do not loop blindly. Failed responses are not saved as successful receipts. Successful writes publish through the transactional outbox, not synchronously to every consumer.

Service errors use `application/problem+json` with `type`, `title`, `status`, `detail`, `code`, nullable `field` and `correlationId`. Branch on status and `code`, not English message text. Expect `403 permission_denied` for missing permissions and `404 PartNotFound` or `RevisionNotFound` for absent or out-of-scope records. Authentication and binding errors can have different bodies.

Source: [commands](../src/Modules/Inventory.Items/Commands/), [queries](../src/Modules/Inventory.Items/Queries/), [DTOs](../src/Modules/Inventory.Items/SetupModels.cs), [workflow](../src/Modules/Inventory.Items/Rules/PartRevisionLifecycle.cs), [save rules](../src/Modules/Inventory.Items/Rules/PartRevisionSaveRules.cs), [mapping](../src/Modules/Inventory.Items/Mappers/PartRevisionMapper.cs), [delete](../src/Modules/Inventory.Items/Commands/DeletePartRevisionHandler.cs), [manufacturing checks](../src/Modules/Inventory.Items/ManufacturingSetupService.cs), [ETag rules](../src/BuildingBlocks/OberstoneERP.Setup/Api.cs) and [write middleware](../OberstoneERP/Setup/SetupMiddleware.cs).
