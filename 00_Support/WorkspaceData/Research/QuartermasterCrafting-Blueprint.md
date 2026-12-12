# Quartermaster Crafting blueprint

Target rules for the local Steam install. Player experience first. The last section lists where the current code does not match, so those stay visible before any restore work.

Scope: `AGF-V3-BOTH-QuartermasterCrafting` and `DLL_NoEAC-QuartermasterCrafting`. Singleplayer, player-hosted, and dedicated server use the same rules. The machine that owns the world is the only one that removes items from a closed container, a closed station output, or a vehicle or drone. The client shows the crafting window and the recipe tracker, and it spends the backpack, the toolbelt, and the output of the station that player already has open. Station input stays on the vanilla craft path.

Vanilla, checked in this install, does not do this by itself. The ingredient line shows the backpack or the open station input, not both, and not nearby chests. The craft button is enabled when the backpack has every ingredient or, at a station, when that station’s input has every ingredient. Nearby storage and station output are invisible to it. This mod is what makes the combined pool look and craft the way that button looks when vanilla’s own pool is enough.

Forge material recipes stay on that vanilla path. Iron, clay, and the other forge wells are not pulled as items.

## What the player sees

The crafting list, the selected recipe, the craft-count maximum, and the recipe tracker all use one set of numbers.

| Line | What it means |
|---|---|
| Have | The larger of the station input (vanilla) and the quartermaster pool. The pool is backpack + toolbelt + station output + closed containers + vehicle and drone storage in range |
| Need | That player’s vanilla requirement for one craft, times the craft count |
| Craftable row | Every ingredient’s have is at least its need, the recipe is unlocked for this player, and the selected tier is one they are allowed to craft |
| Craft button | Same test, and the queue has a free slot. It queues the craft only after the items are actually reserved |

A row that is only short because the covering stack is in a container or station someone else has open stays uncraftable. The button does not queue it. The player gets a denied tooltip that those materials are in storage someone has open.

A row that was craftable and the items are gone by the time they press Craft stays uncraftable. The tooltip says those materials are no longer in storage. Nothing is queued.

Locked slots in a container or station are not part of have, and they are not taken. Locked slots in the backpack and the toolbelt are part of have, and they are taken. That matches vanilla: `Bag.DecItem` does not look at slot locks. Container slot locks do.

Modded tools and weapons are not ingredients. Vanilla already ignores them.

## 1. Where ingredients may sit

A craft may be split across all of these. Empty locations contribute nothing.

| Source | Counts | May be taken |
|---|---|---|
| Backpack | Yes, including locked slots | Yes. Vanilla when that alone is enough. This mod when a station input would otherwise be the thing vanilla spends |
| Toolbelt | Yes, including locked slots | Same as the backpack. Vanilla spends the backpack first, then the toolbelt |
| Input of a station | Vanilla only. This mod does not read it into its pool and does not write it | Vanilla, and only when that input alone covers the recipe |
| Output of a player station in range | Yes | Yes, except locked slots. The station they are crafting at is spent from the window they have open |
| A player container in range they can open, and nobody else has it open | Yes, except locked slots | Yes |
| Vehicle storage and drone storage in range, when they can open it | Yes, except locked slots | Yes |
| A chest, vehicle, or drone they themselves have open | No. That window stays vanilla | No |
| Forge material wells | No. Vanilla handles those recipes | No |
| Fuel and tool slots | No | No |
| World loot, a drop, a container they cannot open | No | No |
| A container, vehicle, drone, or station output somebody else has open | No | No |

A chest they have open is not an error. The craft keeps going with the backpack, the toolbelt, and the other sources. Vanilla still owns the open window.

“Open” means the vanilla container lock. Writing the closed copy is thrown away when that player closes the window.

A player can open a locked container, vehicle, or drone when they are the owner or an allowed user. An unlocked one is openable. A locked one with no matching access is not a source.

## 2. Range

Horizontal only. Height is the whole column. The radius is the game’s current land-claim size.

| Where the player or the station is | Where it may craft from |
|---|---|
| Inside one or more land claims they may use | The union of those claim squares. A container must sit inside one of those claims. |
| Not inside any land claim | A square of land-claim radius centered on the player, or on the station when they are crafting there |

They may use a claim when they are the claim owner, an ally of that owner, or in a party with that owner. A container in someone else’s claim does not count just because it is nearby.

The station must be one they are close enough to use. The current check is 8 blocks, largest of X, Y, or Z.

## 3. What gets pulled, and in what order

Need is computed the same way vanilla computes it for that player: the recipe amount, `CraftingIngredientCount` for that player and the selected tier, then the crafting input modifier. A modifier of zero means the recipe does not require those items. The craft tier cannot be higher than the tier vanilla allows that player. Output count, craft time, and craft XP stay the vanilla values for that player. The mod does not write skills, level, or other player stats.

Ordinary items, no quality:

1. Backpack
2. Toolbelt
3. Nearest storage after that: player containers, station output, vehicle storage, drone storage. The station they are using is the nearest output. Its input is not in this list

If the station input alone covers the recipe, vanilla crafts and this mod does not take anything. A split between that input and a chest does not combine. The line shows the larger of the two sides, so it does not claim the split is craftable.

Quality ingredients are the exception. Across the backpack, the toolbelt, and those same containers, take the lowest quality first. Same quality: take the lowest durability first (the smaller percent of uses left).

One craft takes each ingredient once. The stack that leaves a container is the stack that enters the queue. The queue does not remove those ingredients again. A failed queue puts every removed stack back. A craft that cannot be paid does not remove a partial set and leave it gone.

Items with mods are skipped. They stay where they are.

## 4. Who runs it

| Session | Who removes container and closed-station items | What the other side does |
|---|---|---|
| Singleplayer | The local game, on Craft | The same game spends the backpack, toolbelt, and open station, then queues |
| Player host | The host, when that player or a client presses Craft | The client spends only the bag, belt, and station it has open, after the host has reserved the rest |
| Dedicated | The server | Same as the host. The server does not draw the window |

The host or server is the only author of a closed container’s stacks. The client is the author of the backpack, the toolbelt, and the station window that client has open. Those two writes do not overlap.

A reservation that is not confirmed, or that the client rejects, is returned to the same slots. If the slot cannot take it back, the remainder drops at that container. It is not deleted. A player disconnect, or a restart, also returns an unconfirmed reservation. It does not sit only in memory.

## 5. Live counts, without a scan per row

One count map per player. The crafting list, the ingredient lines, the craft-count maximum, and the recipe tracker read that map. They do not each walk the claim.

The map is rebuilt when:

- The backpack or toolbelt changes
- A container or station in range is opened or closed
- A craft is paid or refunded
- A short interval passes, so a stack that changed inside a closed container shows up without a click

The interval is short enough that the button and the tracker are not lying for several seconds. The work of one rebuild is a walk of the containers already known to be in range, not a walk of every recipe. Finding those containers is spread across frames. It is not a full claim scan inside one crafting click or one UI binding.

Until the first map exists, the window shows vanilla’s own have. It does not show nearby items it has not counted, and it does not enable Craft on a guess.

## 6. Ownership and the block wipe

The craft may change item stacks. It may not replace a block, clear an owner, clear a pin, clear a land claim, or write a player stat.

Vanilla `ItemStackGrid.Reset` is the wipe. If the grid is not marked player-owned, Reset clears the items, the slot locks, and the preferences. If it is player-owned, Reset does nothing. `Touch` only stamps the touched time. It does not clear the owner.

Allowed ownership touch, and only on a container whose items were just taken or just put back, and only when that grid is already player-owned:

- Leave `PlayerOwned` as it is
- Stamp touched so a later save does not treat a player chest as untouched world loot

Not allowed:

- Treating “the block has any Owner” as “this is player storage.” A lock owner is not the same thing as a player-owned grid
- Setting `PlayerOwned` on a grid that was not already player-owned
- Calling Reset, Clear, or a full-grid replace from a stale copy
- Clearing `Owner`, the password, or land protection
- Swapping the placed block

The open station is updated through the window the player has open, as vanilla already does. The closed copy of a station someone else has open is not written.

A failed visual, a failed scan, or a failed net message does not become a block write. If the take throws after a slot was changed, the reservation is still returned.

## 7. Scenarios

| Situation | Player sees |
|---|---|
| Wood in the backpack, enough for the recipe | Craftable, same as vanilla. Wood leaves the backpack. |
| Wood split between the backpack and a chest in the claim | The line shows the sum. Craft works. Backpack is used first, then the chest. |
| Wood only in a chest, recipe list still on another row | That row is craftable. They do not have to select it before the list knows. |
| Same wood, recipe tracker on the HUD | The tracker shows the same have and the same per-player need. |
| Half the iron in one chest, half in another | Craft works. Nearest chest is used first. |
| The covering chest is open by someone else | Not craftable. Tooltip: storage someone has open. Other closed chests still count. |
| The covering chest is one they themselves have open | That chest is not a source. Closing it first makes it a source. |
| They are crafting at a workbench and the ingredients are in that bench’s output | Those count, and Craft can take them. The input is left alone. |
| The ingredients are only in that bench’s input | Vanilla crafts. This mod does not take them. |
| Half the ingredients are in the input and half are in a chest | Not craftable. The line shows the larger side, not the sum. |
| A nearby forge has finished iron in its output | That iron counts for a workbench recipe. The forge’s material wells do not. |
| Campfire recipe, meat in the campfire output and the backpack | Both count. Backpack is used first. Meat sitting only in the campfire input is vanilla’s. |
| Iron is in a vehicle or a drone they can open, inside the claim | That iron counts and Craft can take it. Locked slots in that bag stay. |
| They have that vehicle storage open themselves | That bag is not a source. The craft continues with everything else. No extra error. |
| Locked slot in a chest holds the only iron | That iron does not count and is not taken. |
| Locked slot in the backpack holds the iron | It counts and is taken. |
| A quality tool in the chest is worse than the one in the backpack | The worse one is taken, even though it is not in the backpack. |
| Two of the same quality | The more worn one is taken. |
| A modded tool of that type | Skipped. |
| They lack the recipe, or the tier is above theirs | The button stays off, the same as vanilla. Nearby items do not bypass that. |
| Their perk lowers the ingredient count | Have is compared to that lowered need, for the list, the button, and the tracker. |
| Queue is full | Nothing is taken. Vanilla queue-full tooltip. |
| They press Craft and the chest changes first | Nothing is queued. Tooltip: materials are no longer in storage. The chest is unchanged, or fully restored. |
| Dedicated client presses Craft | The server reserves the chest. The client spends the bag and the open station. One craft is queued. The chest loses only what the craft needed. |
| That client disconnects before the craft is confirmed | The server puts the reserved stacks back. |
| Craft outside every claim, chest inside land-claim radius | That chest can be a source. |
| Craft in their claim, chest in a claim they are not allowed to use | That chest is ignored. |
| Forge recipe | Unchanged vanilla forge crafting. |

## 8. Current code versus this blueprint

Checked after the source pass that locked the three source rules. This is what is still short, not a second change list.

| Rule | Current code |
|---|---|
| Station input is vanilla only | This mod does not write it. Vanilla still crafts when that input alone covers the recipe. A split with a chest is not combined. |
| Station output, vehicles, and drones count | They are sources when the player can open them. The station they are using spends its output from the open window. |
| Their own open chest, vehicle, or drone | Left out of the pool. The craft continues. It is not the “someone has this open” error. |
| Someone else has it open | Left out of the pool. If it was the covering stack and it opens before the take, the denied tooltip still fires. A station window counts as open, including another player’s. |
| One cheap scan | The container list walks one loaded chunk per frame. A craft reads that list. It does not walk the claim again. Item counts are read from the list on the one-second pool. A container placed after the list was built waits for the next walk. |
| Do not mark a non-player grid as player-owned | A chest counts only when its grid is already player-owned. A take no longer sets `PlayerOwned`. `Touch` runs only on a grid that is already player-owned. |
| A failed craft restores every stack | The undo is returned on refund, on the next craft, and when that player disconnects. A restart still drops an undo that was only in memory. |
| Station window is open | That output is left out, except the station this crafter is using. Their output is still spent from the open window. |
| Lockable Stations is also loaded | A locked station this player cannot open is left out. Quartermaster still runs when that mod is absent, and then station locks are not consulted. |
