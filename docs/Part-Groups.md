# Part groups

The ten `/api/v1/inventory/item-groups` operations use individual Inventory.Items query and command handlers. Group writes check tenant and company scope and publish `ItemGroupChangedV1` within the write transaction.

- **Move:** Only leaves can change parent. After ancestor and cycle checks, any nondeleted child in scope (even inactive) blocks the move with `422 GroupHasChildren` on `parentId`. Move children first. Other edits can keep the same parent. The API recalculates only the edited group's level; it does not repair historical descendant levels. The maximum level remains 255 (root = 0). Impact previews are limited to 1,000 groups including the selected root.
- **Deactivate:** PUT with a current version cannot change active to inactive (`422 ArchiveRequired` on `isActive`). Use POST `/{id}/archive` with `Inventory.Items.Groups.Archive`, an idempotency key, `If-Match`, and a nonblank reason (maximum 500 trimmed characters). The reason is validated, not recorded as archive history. Archiving does not cascade to children or parts.
- **Retry:** Replaying the original archive request with its key returns the original result. A new request with a stale version returns `412`; a current version on an inactive group returns `409 AlreadyArchived`. Inactive creation, hydration, and reactivation via PUT remain supported.
