# Part setup: deactivate, archive and reactivate

Use **Deactivate** for a reversible stop. **Archive is terminal**: it preserves the Part and reserves its number. Reactivate with **Activate**, not `/reactivate` or `/lifecycle`.

## Setup actions

Use `Authorization: Bearer <token>` in the selected tenant, company and user scope. POST JSON (`Content-Type: application/json`) to `/api/v1/inventory/parts/{id}` plus the suffix below. `{id}` is the Part GUID. Grants are case-sensitive.

| Suffix | Required grant | `setupStatus` change | JSON body | Readiness gate |
|---|---|---|---|---|
| [`/deactivate`](../src/Modules/Inventory.Items/Commands/DeactivatePartHandler.cs) | `Inventory.Items.Deactivate` | `Active` → `Inactive` | `{"reason":"Temporarily withdrawn"}` | None |
| [`/archive`](../src/Modules/Inventory.Items/Commands/ArchivePartHandler.cs) | `Inventory.Items.Archive` | `Draft`, `Active` or `Inactive` → `Archived` | `{"reason":"Retired permanently"}` | None; no prior deactivation required |
| `/return-to-draft` | `Inventory.Items.Edit` | `Inactive` → `Draft` | `{}` (no reason) | None |
| [`/activate`](../src/Modules/Inventory.Items/Commands/ActivatePartHandler.cs) | `Inventory.Items.Activate` | `Inactive` or `Draft` → `Active` | `{}` | Server rechecks saved Part now |

**Reason is validated, not recorded.** Deactivate and archive apply .NET `Trim()` then require 1–500 UTF-16 code units. Missing, null, blank or over-limit after trimming returns 422 `InvalidLength` on `reason`. The handlers discard the trimmed value. Neither the Part nor its change event gets a setup reason. Deactivate and archive use only `reason`. Activate ignores all `ActionSave` fields.

**Setup is not operational lifecycle.** None of these actions changes `lifecycleStatus`, `lifecycleChangeReason` or lifecycle dates. A returned reason may belong to an earlier `POST /lifecycle` (separate `Inventory.Items.Lifecycle` grant), which does store its trimmed reason. `OnHold` and `Discontinued` block activation (`PartNotEligible`); `Discontinued` cannot transition back. Use `setupStatus`, not `PartChangedV1.IsActive`: the event flag is true even for a non-deleted `Inactive` Part.

## Reactivating after deactivation

`/activate` accepts `Inactive` only if readiness passes. Deactivation advances the version, so earlier accounting evidence no longer qualifies. [Finance](../src/Modules/Finance.ItemAccounting/ReferenceHandlers.cs) treats only `Draft` and `Active` as active Part references. Its [resolver](../src/Modules/Finance.ItemAccounting/Resolver.cs) rejects `Inactive`, so waiting or retrying alone cannot produce fresh Finance readiness.

1. Explicitly confirm `POST /api/v1/inventory/parts/{id}/return-to-draft` with `{}`, the current Part `If-Match` and a fresh `Idempotency-Key`. Only `Inactive` can return: `Archived` gives 409 `Archived`; `Active` or `Draft` gives 409 `InvalidTransition`.
2. The 200 `PartDto` and new `ETag` identify a **Draft**, not an activation request. Obtain fresh Finance and applicable costing evidence for that exact version and revalidate. Nothing activates automatically.
3. Once ready, separately confirm `/activate` with the reviewed Draft ETag and a new key. For example, if return-to-draft took `If-Match: "8"` and returned `ETag: "9"`, activate with `If-Match: "9"` if that is still the reviewed version.

## Confirm, submit and refresh

1. `GET /api/v1/inventory/parts/{id}` with `Inventory.Items.Read`. Review the company, Part number, status and version. For reactivation, `POST /api/v1/inventory/parts/{id}/validate` with `{}` and the same read grant returns 200 `PartDto` with `validation.issues`, even when not ready. It needs neither write header and sets no Part ETag. Reload if versions differ. Readiness alone does not authorize a transition.
2. Confirm the action, especially permanent archive. Send the **Part** ETag from GET as `If-Match: "7"` (one strong quoted positive Int64, no leading zeros, wildcard, weak tag or list). Send one fresh nonblank `Idempotency-Key` of at most 200 characters per confirmed intent. Prevent duplicate submits.
3. A new success returns **200 `PartDto`**, advances the Part version once (7 → 8), sets the new `ETag` (`"8"`) and publishes `PartChangedV1`. Refresh detail and affected lists. Validation is recomputed for the **new** version: exact-version finance and applicable costing evidence can lag, so even a successful activation can return `validation.isReady: false`. [Recheck readiness](Part-Readiness.md); do not activate again.

## Retries and errors

After an uncertain outcome, GET current detail. For an exact retry preserve actor, tenant, company, method, exact path, key, query string, content type, `If-Match` and body bytes (even whitespace). A stored success rechecks grants and returns `Idempotent-Replay: true` with the original body and ETag, not necessarily current state. Refresh again. Changed intent or reviewed version requires new confirmation and a new key.

For setup `application/problem+json`, display `detail`, use `code` and nullable `field`, and retain `correlationId`.

| HTTP | Meaning and next step |
|---|---|
| 401 / 403 / 404 | Check authentication, scope and grant (`permission_denied`). `PartNotFound` includes deleted or out-of-scope Parts. |
| 428 / 400 | Missing `if_match_required` or missing, blank or repeated key (`IdempotencyKeyRequired`); malformed tag (`invalid_if_match`) or oversized key (`InvalidIdempotencyKey`). Correct headers. |
| 412 | `version_conflict` or `ConcurrencyConflict`: reload and review before retrying. Version is checked before transition and reason; never silently replace the tag. |
| 409 | `Archived` or `InvalidTransition`: stop and refresh. `IdempotencyKeyConflict`: different request for a stored key; reconcile first. `InvalidVersion`: version cannot advance. |
| 422 | Correct `reason` or address the **first** activation readiness issue. Use `/validate` for all current issues. Direct activation does not queue a retry. |
