# AGF Lockable Inventory Slots

AGF Lockable Inventory Slots reserves specific player inventory positions so automation ignores them.

## Conan Exiles Enhanced Context

This feature is intended for Conan Exiles Enhanced workflows, but it cannot be delivered as a CSV-only table mod.
It requires DevKit-level scripting and UI work to intercept inventory behavior.

## Scope

- Slot-position locking only (not item-type locking).
- Player inventory only.
- Multiplayer-safe behavior (server-authoritative decisions).

## Intended Behavior

- Locked slots are ignored by:
  - quick stack
  - crafting ingredient pull
  - inventory auto-sort
- Manual actions are always allowed:
  - remove from a locked slot
  - place into a locked slot
  - replace/swap within a locked slot
- Item acquisition rules:
  - empty locked slots are never auto-filled
  - occupied locked slots can still receive matching-item stack merges

## Why This Exists

Players can keep stable, predictable inventory layouts for tools, food, potions, and build kits without fighting sorting or automation.

## Starter Files

- Design spec: DesignSpec.md
- Config template: AGF_LockableInventorySlots_Config.csv
- Test matrix template: AGF_LockableInventorySlots_TestMatrix.csv

## Quick Start

1. Read DesignSpec.md and confirm the MVP rules.
2. Build a tiny prototype in DevKit: lock map + one blocked automation path.
3. Validate multiplayer authority on a listen server.
4. Expand to quick stack, crafting pull, sort, and pickup rules.
