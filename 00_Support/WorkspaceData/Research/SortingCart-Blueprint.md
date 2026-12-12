# Sorting Cart blueprint

Target rules for the local Steam install. Player experience first. The last section lists where the current code does not match, so those stay visible before any restore work.

Scope: `AGF-V3-SERVER-SortingCart` plus the inventory button in EnhancedAGF. Singleplayer, player-hosted, and dedicated server use the same rules. The server decides item movement. Clients only show the button, the cart mesh, and the bag the server sends back.

## What the player does

Two ways to sort. Both move **like items only** into nearby player chests. A like item is the same item type already sitting in that chest. An empty chest receives nothing. A chest of wood does not receive stone.

| Action | When it runs | Where items come from |
|---|---|---|
| Close the Sorting Cart | The moment the cart window closes | The cart |
| Press the cart button | Only when the player presses it | Backpack, or the open vehicle / drone storage |

Nothing sorts while the cart window is still open. Nothing sorts from a backpack, vehicle, or drone unless that button is pressed.

Feedback after either action:

- **Nothing sorted** — no item moved
- **Some sorted** — at least one item moved, and something is still in the source
- **All sorted** — source has no movable items left
- A short storage-close sound plays only when something moved

Locked backpack or chest slots are skipped. They stay where they are.

## 1. The cart block

Place a cart. Put items in. Close it. Like items move into nearby player chests, nearest chest first. Whatever does not fit, or has no matching chest, stays in the cart.

The block that was placed stays that block. Empty and full are two meshes of the same block. The tile entity, owner, and lock are never rebuilt to change the look.

| Cart contents after the sort | What the player sees |
|---|---|
| Empty | Empty mesh for that model (tilt truck, utility cart, shopping cart, laundry cart, and each color) |
| Anything left | Matching full mesh |

The look updates when the cart closes, when its contents change, and when the mesh loads (walk up, join, chunk in). Dedicated server has no mesh. Each client updates its own.

Pickup is the normal break. The cart drops its placeable item. Safe remove is still dangerous for a save that already has these blocks.

## 2. Range

Decided. Horizontal only. Height is the whole column. The radius is **that game’s** land-claim size, the same radius a land-claim block uses in that save. A size 41 game and a size 71 game do not share a range. The mod does not keep its own radius. `SortConfiguration.json` is not read. If the world setting changes, the next sort uses the new size.

| Where the cart is | Where it may sort |
|---|---|
| Inside one or more land claims | Those claim squares, each one using this game’s land-claim size. A chest must sit inside one of those claims, not merely inside the outer bounding box. |
| Not inside any land claim | A square of that same land-claim radius, centered on the cart |

Overlapping claims combine. A chest in a neighboring claim counts only when the cart itself is inside that claim too.

The backpack / vehicle / drone button uses the **player’s** position (or the vehicle / drone position), not a free-roam radius. The button exists only when that position is inside a claim the player may use, and that claim contains a cart they can open. Outside every claim, the button stays hidden. The cart block itself still sorts from its own radius when it is not in a claim.

A player may use a claim when they are the claim owner, an ally of that owner, or in a party with that owner.

## 3. Which chests receive items

A destination must pass every row.

| Check | Cart close | Button press |
|---|---|---|
| It is a player chest: player-owned storage, or a player-placed container that already has an owner | Required | Required |
| It is not another Sorting Cart | Required | Required |
| It is not open by anyone, including the player who started the sort | Required | Required |
| The player can open it (unlocked, owner, or allowed user) | Yes, that is enough | Yes, that is enough |
| The cart and the chest are both locked and share the same pin | Enough on its own. The closing player does not need to be allowed on that chest | No. The button uses the player’s own access only |
| Locked, no matching access and no matching pin | Skip | Skip |
| Unlocked | Allowed | Allowed |

“Open” means the vanilla container lock: the game is holding that container for a player. Writing into that copy is thrown away when they close it. The sort skips it. Multi-Look does not change this. An open crate is not a destination.

Order is nearest first (largest of X, Y, or Z steps). One chest is filled as far as like-items allow, then the next. Stack size is the item’s normal max. Locked slots in the chest are not written.

## 4. The button

Shown on:

- The player’s own backpack, and only when backpack is the screen they have open (not loot, trader, workbench, character, vehicle window, and the other full screens)
- Vehicle storage
- Drone storage

Decided. The button shows only when this player can open a Sorting Cart in that claim. Open means the cart is unlocked, or it is locked and this player is the owner or an allowed user. A locked cart they cannot open does not count, even if it sits in the claim.

Hidden when:

- No cart they can open in a claim they can use, measured from the player, vehicle, or drone
- Sorting Cart is not installed on the side that actually moves items

The button moves items out of that bag into chests around that bag’s position, using the same like-item rule and the same claim area. It does not pull from the cart. It does not run by itself.

Vehicle and drone extras:

- The player must be close enough to use that storage (normal interact distance, with a small margin because a vehicle’s origin is not at the door)
- A locked vehicle or drone accepts the sort only from its owner or an allowed user
- If someone else has that storage open, the sort does not run

While a workstation, forge, or a non-cart loot window is open, a backpack sort does not run. Vehicle and drone storage are the exception: their button still runs.

## 5. Who runs it

| Session | Who moves items | What the other side does |
|---|---|---|
| Singleplayer | The local game, on close or on button | Mesh updates locally. Bag updates locally. |
| Player host | The host, on cart close or when the client asks | The client shows the button and mesh. After a bag sort, the host sends that bag back to the owner. |
| Dedicated | The server | Same as the host. The server does not draw a mesh. |

Cart close is detected when the server releases the cart’s container lock. One close schedules one sort. A second close of the same cart inside a quarter second is ignored.

A remote backpack press sends the bag once. The server applies that snapshot, sorts, then sends the resulting bag back. Pressing again with the same bag contents inside two seconds does not sort a second time. A bag sort is refused while that player still has a workstation, forge, or container open (vehicle and drone storage do not count as blocking).

Items leave the source only after the destination count actually went up, and never by more than what left the source. The two sides are not both authors of the same stack.

## 6. Ownership and the block wipe

The sort may change item stacks. It may not replace a block, clear an owner, clear a pin, or rewrite a land-claim block.

Allowed ownership touch, and only on the container whose items just changed or just opened:

- If that container is already player-placed or already has an owner, its storage grid stays marked player-owned so a later save does not treat it as world loot.
- Opening a cart, a writable storage, or a safe whose loot list is already a player list may set that same flag when the block is already player-placed.

Not allowed:

- Swapping the placed block id to a `Full` block. That destroys the tile entity and is the known way a cart “forgets” its owner and lock.
- Calling that swap on any other position.
- Setting player-owned on a container that is not already a player container.
- Clearing `Owner`, password, or land protection while sorting, opening, or refreshing the mesh.

The full look is a mesh swap on the existing block entity. If the mesh cannot be built, the block stays as it is. A failed visual never becomes a block write.

## 7. Scenarios

| Situation | Player sees |
|---|---|
| Cart in a claim, chest of iron in that claim, cart has iron and stone | Iron leaves. Stone stays. Cart shows full. Tooltip: Some sorted. |
| Same, but the iron chest has room for all of the iron and the cart has nothing else | Cart shows empty. Tooltip: All sorted. |
| Cart in a claim, only empty chests nearby | Nothing moves. Cart stays full. Tooltip: Nothing sorted. |
| Cart not in any claim, chest within land-claim radius | That chest is a valid destination. |
| Cart not in any claim, chest outside that radius | Chest is ignored. |
| Cart in claim A, chest in claim B, cart is not inside B | Chest is ignored. |
| Cart in the overlap of A and B | Chests in A and chests in B both count. |
| Chest is open by you or by someone else | That chest is skipped. Other closed chests still receive items. |
| Chest locked by you, you close the cart | Your locked chest can receive like items. |
| Chest locked by someone else, cart locked with the same pin, you cannot open that chest | Cart close still fills that chest. The button does not. |
| Chest locked by someone else, pins differ, you are not allowed | Skipped. |
| You are inside your claim and you can open a cart there | Backpack, vehicle storage, and drone storage show the cart button. |
| The only cart in the claim is locked and you cannot open it | Button stays hidden. |
| You walk outside the claim | Button hides. |
| You are in a stranger’s claim and you are not an ally or party member | Button hides. Their cart does not become your button. |
| You press the button in a vehicle | Like items leave the vehicle into chests around the vehicle. The vehicle window updates. The cart’s own items stay put. |
| Someone else has the vehicle storage open | Button sort does not take those items. |
| You close the cart while standing at a workbench with the bench open | The cart still sorts. A backpack button press does not. |
| Host, friend, or dedicated player closes a cart | The machine that owns the world moves the items. Everyone’s client shows the new stacks when the container updates, and the new mesh when that client applies it. |
| Sort finds nothing, or the mesh prefab is missing | Items stay. Block id, owner, and pin stay. |

## 8. Current code versus this blueprint

Checked against `DLL_VPS-SortingCart` and EnhancedAGF’s cart button. This is the gap list, not a change.

| Rule | Current code |
|---|---|
| Range uses that game’s land-claim size | Matches. Inside a claim the player can use, that claim’s square. Otherwise the older bounds: claim squares when the cart sits in a claim, and that game’s land-claim radius from the cart when it sits in none. |
| Full mesh when items remain | The refresh swaps the mesh on the placed block. Empty mesh when the cart is empty, full mesh when anything remains. The block id stays the placed block. |
| Do not write into an open container | Open containers are skipped. This matches the blueprint. |
| Same pin fills someone else’s locked chest on cart close | Cart close does this, including when the closing player cannot open that chest. The button does not. This matches the blueprint. |
| Button only if this player can open a cart in that claim | Matches. A locked cart counts only for its owner or an allowed user. |
| Server sends the bag back after a remote sort | Matches for backpack, vehicle, and drone. Repeat backpack snapshots inside two seconds are ignored. |
| No block replacement | No `SetBlock` in this project. Ownership risk is the older full-block swap, not a land-claim write. `PlayerOwned` is set true on grids that are already player storage, on every container the sort marks modified. |
| `SortConfiguration.json` | Shipped. Not read. Range comes from that game’s land-claim size. |
| Multi-Look “open crates stay sortable” (changelog 2.1.2) | The link is logged. Open crates are still skipped. The blueprint keeps the skip. |

## Decided

1. The button shows only when this player can open a Sorting Cart in that land claim.
2. A matching pin lets the cart fill a locked chest owned by someone else, even when the player who closed the cart cannot open that chest.
3. Range uses that game’s land-claim size. Inside a claim, that claim’s square. Outside every claim, the same radius measured from the cart. The button stays hidden outside a claim.
