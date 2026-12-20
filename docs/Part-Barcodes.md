# Part barcodes

A barcode identifies a Part and optionally a package quantity and unit. It does not authorize a transaction, convert units or classify hazards. [Cloning a Part](Part-Clone.md) does not copy its barcodes.

## Manage a saved Part

Under `/api/v1/inventory/parts/{partId}/barcodes`:

- `GET` lists active codes by default. Use `includeInactive=true` for maintenance, `search` for substring filtering and `page`/`pageSize` for pagination. `GET /options` is a setup picker, not an operational eligibility check. `GET /hydrate?ids=…` includes inactive selections.
- `GET /{id}` returns the barcode's strong ETag. Reads require `Inventory.Items.Read`.
- `POST` requires `Inventory.Items.Barcodes.Create` and the **Part** ETag from a fresh Part GET. Expect 201, Location and the **barcode** ETag.
- `PUT /{id}` requires `Inventory.Items.Barcodes.Edit` and the **barcode** ETag. Send the complete value, including `isActive: false` to deactivate. Expect 200 and the new barcode ETag. Archived parents are read-only.

Example value (not the response envelope):

```json
{"barcode":"00123-A","barcodeType":"Code128","quantity":1,"uomId":null,"isPrimary":true,"isActive":true,"description":"Single unit"}
```

Use the `barcodeTypes` metadata and the UOM options lookup. Keep leading zeros and case. Trim outer whitespace; barcode length is 1–100, description at most 200. Inactive codes still reserve their value in the company. Only one active primary is allowed per Part; clear the current primary before assigning another. Optional quantity must be positive with at most four decimal places and integral for serial tracking. Review UOM validation issues; an active barcode on an Active Part must have valid evidence for any specified UOM.

Use `If-Match` and a fresh `Idempotency-Key` for each confirmed write. After an uncertain response retry only with the same identity, route, method, key, content type, tag and exact request bytes. A denied retry does not establish whether the original committed. Reload the Part and barcode after success, including replay. On 412 reload and review before confirming again; on 422 correct the reported field. Never use the child ETag as the next parent version.

## Scan

`GET /api/v1/inventory/parts/by-barcode?barcode=00123-A` requires `Inventory.Items.Read`. Encode the entire query value, including literal `+`, `&`, `#` and `/`. Match an active code exactly after trimming, not by prefix, numeric conversion or primary flag. Out-of-scope, archived, inactive-code and missing matches return 404. Inspect `part`, `barcode` and `isSelectable`; finding a record for setup does not permit posting.

Ruling: Keep valid edits on Active Parts Active, advance the parent version and publish the change atomically — this preserves concurrent edit detection and exact-version [readiness](Part-Readiness.md) checks — operational selection may pause until current evidence arrives. Never re-stamp prior evidence.

## Critical follow-up: OSHA Hazard Communication

A scan is not a substitute for physical labels or access to safety data sheets (SDS). Do not infer safety from a missing classification, barcode, transport code, or Part activation. Part-level HazCom review and label information are a separate requirement, **not implemented by this barcode feature**. Review [29 CFR 1910.1200(f) and (g)](https://www.osha.gov/laws-regs/regulations/standardnumber/1910/1910.1200) and [Appendix C](https://www.osha.gov/laws-regs/regulations/standardnumber/1910/1910.1200AppC) with a qualified safety reviewer before label release.
