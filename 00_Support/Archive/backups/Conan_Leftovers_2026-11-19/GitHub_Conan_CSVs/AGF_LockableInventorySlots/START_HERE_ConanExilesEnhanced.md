# Start Here - Conan Exiles Enhanced

If you are used to table edits in Enhanced, this project is different.

## Important Reality

Lockable inventory slots are behavior logic, not just data balance.
You cannot complete this with only CSV files.
You need Conan Exiles DevKit scripting and UI integration.

## What To Do First

1. Create a throwaway prototype mod in DevKit.
2. Add persistent player data for locked slot indices.
3. Add a temporary keybind to toggle lock on hovered slot.
4. Enforce one rule first: empty locked slots do not auto-fill on pickup.

## Why This First Slice

- It proves the core lock model works.
- It verifies server authority and replication.
- It gives a visible result quickly.

## Milestone Plan

### Milestone 1 - Data and Toggle

- Per-player lock index set saved with character.
- Lock/unlock API callable from UI.
- Basic lock icon overlay in inventory.

Exit criteria:
- Relog keeps lock states.
- Client and server show same lock state.

### Milestone 2 - Pickup Rule

- Auto-item placement skips empty locked slots.
- Matching item can merge into occupied locked slot if stack not full.

Exit criteria:
- Empty locked slot never auto-fills.
- Occupied locked slot can top-up on matching pickups.

### Milestone 3 - Automation Guards

- Quick stack ignores locked slots.
- Crafting ingredient pull ignores locked slots.
- Auto-sort preserves locked slot positions.

Exit criteria:
- Locked slots unaffected by quick stack, craft pull, and sort.

### Milestone 4 - Polish and Compatibility

- Error feedback for blocked auto actions.
- Clean handling for inventory size changes.
- Multiplayer soak test and edge-case pass.

Exit criteria:
- No dupes, no desync, no slot drift.

## Test Checklist (Minimum)

- Lock empty slot, pick up item.
- Lock occupied slot, pick up matching item.
- Manual drag in and out of locked slot.
- Run quick stack with mixed locked and unlocked slots.
- Start crafting with ingredients in locked slots only.
- Run sort with locked slots in multiple positions.
- Relog and verify lock persistence.
- Test in multiplayer with client authority boundaries.

## Recommended Decision Before Coding

Choose one UX rule and keep it stable:

- Toggle lock by Alt+Left Click, or
- Toggle lock with a dedicated button on slot hover.

Do not implement both in MVP.

## What To Ignore For Now

- Item-type locking.
- Container/chest slot locking.
- Preset layouts.
- Complex profile systems.

Ship the slot-index MVP first.
