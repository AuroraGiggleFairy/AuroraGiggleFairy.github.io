# Design Spec - AGF Lockable Inventory Slots

## 1. Goal

Allow players to lock specific inventory slot indices so automated systems do not move or consume those positions.

## 2. Non-Goals

- No item-type-level locking.
- No container/chest slot locking (MVP).
- No feat/attribute/level system changes.

## 3. Core Rules

1. Lock state is per player inventory slot index.
2. Locked slots are ignored by quick stack, crafting ingredient pull, and auto-sort.
3. Manual drag/drop to and from locked slots is always allowed.
4. Auto-acquisition never places items into empty locked slots.
5. Auto-acquisition may merge into occupied locked slots only when item type matches and stack has room.

## 4. Data Model

- Lock map: `Set<int32> LockedSlots` (or equivalent index map).
- Persist with character save data.

## 5. Authority Model

- Server validates all inventory transactions.
- Client UI shows lock state and sends lock/unlock requests.
- Server rejects invalid auto-transactions touching locked slots.

## 6. UI Requirements

- Slot lock toggle action (for example Alt+Click).
- Locked slot overlay icon.
- Tooltip text: "Locked slot: ignored by quick stack, crafting pull, and sorting."

## 7. Integration Points (Conceptual)

- Quick stack target slot selection: skip locked slots.
- Crafting ingredient search: skip locked slots.
- Auto-sort routine: keep locked indices fixed; sort unlocked subset only.
- Item acquisition placement: skip empty locked slots, allow matching stack merge into occupied locked slots.

## 8. Edge Cases

1. Locked slot with full stack cannot receive merge; fallback to normal unlocked-slot placement.
2. Inventory size changes: remove out-of-range lock indices safely.
3. Death/loot bag transitions: lock state only applies while in player inventory context.
4. If all candidate slots are blocked, return standard "inventory full" behavior.

## 9. MVP Acceptance Criteria

1. Player can lock/unlock any slot index.
2. Locked slot does not move during auto-sort.
3. Empty locked slot is never auto-filled on pickup.
4. Occupied locked slot can receive matching-item auto-merge.
5. Crafting pull does not consume from locked slots.
6. Quick stack does not move items from/to locked slots unless manual action is used.
