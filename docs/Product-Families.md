# Product families

The seven Inventory.Items handlers under `/api/v1/inventory/product-families` use tenant and company scope. Families are flat: create and edit reject a non-null `parentId` with `422 NotSupported`. List, options, hydration and detail require `Inventory.Items.Read`. Hydration includes inactive families; inactive options are not selectable.

Create and edit require `Inventory.Items.Families.Create` and `.Edit` respectively. Inactive creation and reactivation remain supported. With a current `If-Match`, PUT cannot deactivate an active family (`422 ArchiveRequired` on `isActive`). Instead, POST `/{id}/archive` with `Inventory.Items.Families.Archive`, an idempotency key, `If-Match` and a nonblank reason (up to 500 trimmed characters). The reason is validated, not stored as archive history.

Replaying the original archive returns its result without another change event. A new archive with a stale version returns `412`; a current version on an inactive family returns `409 AlreadyArchived`. Each successful write publishes `ProductFamilyChangedV1` in the same transaction. No schema change is required.
