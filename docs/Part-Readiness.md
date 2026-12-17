# Part readiness and direct activation — frontend API guide

**Readiness describes the saved Part now. Activation changes its setup status and version.** A ready Part is not necessarily eligible for activation, and a successful activation can return `validation.isReady: false` for the new version.

## Requests and responses

Use `Authorization: Bearer <token>` with the authenticated tenant, company and user scope. `{id}` is the Part GUID. Send `Content-Type: application/json` and the JSON object `{}` for both POSTs. Use the paths as written, without a trailing slash: the read-only POST exemption matches the `/validate` suffix.

| Method and path | Case-sensitive permission | Request headers beyond auth/content type | Success |
|---|---|---|---|
| `GET /api/v1/inventory/parts/{id}` | `Inventory.Items.Read` | None; no body | 200 `PartDto` and Part `ETag` |
| `POST /api/v1/inventory/parts/{id}/validate` | `Inventory.Items.Read` | Neither `If-Match` nor `Idempotency-Key` required | 200 `PartDto` even with issues; no Part `ETag` set |
| `POST /api/v1/inventory/parts/{id}/activate` | `Inventory.Items.Activate` | `If-Match` and `Idempotency-Key` required | 200 `PartDto` and new Part `ETag` |

- **Validate:** the handler uses only the route ID. The shared `ListRequest` defaults to `page: 1`, `pageSize: 25`, `includeInactive: false` and null `search`, `ids`, `date`, `partId`, `kind`. None changes the check. This is not `/validate-draft`; it cannot save or check unsaved form edits.
- **Activate:** the shared `ActionSave` fields `reason`, `code`, `lifecycleStatus` and `effectiveDate` all default to null and are unused for this action. No reason, confirmation field, site, quantity or date override is needed. This does not schedule a lifecycle change.
- **Both** evaluate the current UTC date. For manufactured stock, method selection uses positive `minimumOrderQuantity` or 1, for each active manufacturable site, preferring matching site-specific defaults over company-wide defaults.

These routes return the same [full Part detail](../src/Modules/Inventory.Items/Shared/Contracts/PartDto.cs), not a bare validation result. Example **excerpt** from a 200 validation response:

```json
{
  "id": "8bb63a99-f8bf-4644-a2fa-672596c1f672",
  "partNumber": "P-100",
  "version": 7,
  "setupStatus": "Draft",
  "validation": {
    "isReady": false,
    "issues": [
      {"field":"sites","code":"Required","message":"Stock activation requires an active stocked site.","severity":"Error"}
    ]
  }
}
```

## Reading issues

Use `validation.isReady` and render **all** `validation.issues` (`[]` when ready). Preserve repeated fields and codes. Use `field` for navigation, including paths such as `barcodes[<id>].quantity`; show unmapped issues in the summary. `evidence` contains selected observed references, not every dependency. Neither a positive reference flag nor `capabilities` replaces validation.

| Check | What to inspect |
|---|---|
| Operational lifecycle and identity | `OnHold` or `Discontinued` yields `PartNotEligible`. Check company and its authoritative currency, group, optional family, UOMs and direct positive conversions to base, shelf life, active barcodes and alternatives. |
| Accounting | Finance must certify the exact Part version, classification, company, currency and applicable date. Non-stock/service needs `PurchaseExpense` and `SalesRevenue` except `Runout`, which needs only `SalesRevenue`. |
| Stock | Check active stocked [sites](Part-Sites.md) and [warehouses](Part-Warehouses.md), active policies and one applicable ready company-wide cost policy for this version. Multiple matches yield `AmbiguousCostPolicy`. Stock `RevisionRequired` is unsupported. |
| Manufactured stock | Check the effective released default [revision](Part-Revisions.md) when revision control is enabled, a manufacturable site and an unambiguous released default method with canonical base output and current method/BOM/routing evidence. |
| Non-stock/service | Do not add inventory costing or stocking policies to clear readiness. Tracking, shelf life and active warehouse assignments are blocked. `RevisionRequired` needs an effective released default specification. |

`ReferenceNotReady` can mean missing, stale **or** unsuitable evidence. Check the owning setup before retrying. Re-reading the Part does not publish missing certificates. Correct inactive references, incompatible values and ambiguous selections rather than polling indefinitely.

## Recommended confirmation and refresh

1. Save edits first. GET the Part and retain its strong quoted ETag unchanged. Recheck with `/validate` before confirmation. If its `id` or `version` differs from the loaded detail, reload and review again. Dependencies can change even at the same Part version.
2. Offer Activate only with the activation grant, `setupStatus` of `Draft` or `Inactive`, and a ready result. Show company, Part number/name, version and the change to `Active`. Require explicit user confirmation; cancel sends nothing. This is a client safeguard, not a server-issued approval token.
3. Disable duplicate submission. Send one request using the reviewed **Part** ETag (never a child tag, weak tag, wildcard, list or bare number) and one fresh nonblank key of at most 200 characters. Example after version 7 becomes ready:

```http
POST /api/v1/inventory/parts/8bb63a99-f8bf-4644-a2fa-672596c1f672/activate HTTP/1.1
Authorization: Bearer <token>
Content-Type: application/json
If-Match: "7"
Idempotency-Key: 4d65b593-2957-40cf-aeb2-0d575de983d5

{}
```

4. The server checks the transition and reruns readiness. On success it sets `setupStatus: "Active"`, advances the version (here to 8), publishes the change and recomputes validation. Keep the returned detail and ETag, refresh detail and affected lists, and show readiness separately from status. Evidence for version 7 may no longer qualify. Let owners observe version 8 and revalidate or recapture relevant evidence, then recheck with bounded backoff or a manual refresh. **Do not activate again to clear issues.**

On an uncertain network outcome, retrieve current detail. If resending the same intent, preserve the same actor/scope, method, exact path, key, query string, content type, `If-Match` and body bytes. A stored success can return `Idempotent-Replay: true` with the original response and tag, not necessarily today's state. GET again. Changed intent or a newly reviewed version needs a new key and confirmation.

## Errors

Setup API exceptions return `application/problem+json` with `type`, `title`, `status`, `detail`, `code`, nullable `field` and `correlationId`. Use `detail` for the message and retain the correlation ID for support.

| HTTP | Handling |
|---|---|
| 401 / 403 / 404 | Check authentication, scope and grants (`permission_denied`); `PartNotFound` means no visible Part for the ID. |
| 428 / 400 | Missing `if_match_required` or `IdempotencyKeyRequired`; malformed `invalid_if_match` or oversized `InvalidIdempotencyKey`. Fix the request. |
| 412 | `version_conflict` or `ConcurrencyConflict`: reload, revalidate and reconfirm. Never silently replace the tag. |
| 409 | `Archived` or `InvalidTransition` blocks the action regardless of readiness. `IdempotencyKeyConflict` means different request content for a stored key; reconcile before starting a new intent. |
| 422 | Direct activation returns only the **first** readiness issue as `code`, `field` and `detail`, not `validation.issues`. Re-run `/validate` for the current full list. No pending activation was created. |

**Out of scope:** `POST /api/v1/inventory/parts/{partId}/activation-operations` starts a separate tracked workflow (202 and an operation `Location`). Direct `/activate` does not return an operation ID or require polling, retrying or canceling an operation. Do not automatically switch workflows on failure.
