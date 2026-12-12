# Inventory Combination Test List

Written November 22, 2026. Follow this list in order. Do one step at a time. Check the box when that step passes.

This file sits next to the EnhancedAGF progress note. It does not change any mod files.

<h2 style="color:#6186B8;font-weight:bold;font-size:1.6em">How to use this list</h2>

- One action per step. Open the bag, look, then check the box.
- Result words: **Yes** (passed), **No** (failed), **Partial** (partly right).
- Steps marked **Needs the new EnhancedAGF file** cannot be judged until that file is installed. It is built, but it is not in Progress yet.
- Leave Dishong Tower / DTC for later. This list is only the inventory bag.

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-left:0;border-top:0">Mark</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center">What it means</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-right:0;border-top:0">When to use it</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0"><b>Needs the new EnhancedAGF file</b></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">The cog, Fit and Wide, the missing Video Options Width row, and “follow the server” all live in the new file.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">Groups A, B, C, D, and G, plus any step that uses the cog.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0"><b>Full restart</b></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Close Progress all the way, change the Mods folder, then start the game again.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">Add or remove a mod. Install the new EnhancedAGF file. Turn EAC on or off.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0;border-bottom:0"><b>xui reload</b></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-bottom:0">Press F1 and type <code>xui reload</code>. Menus close and the UI files reload. You do not need to restart the game.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0;border-bottom:0">Only after an XML-only change, with the same mods still loaded. Do not use this after adding or removing a mod, or after installing the new EnhancedAGF file.</td>
</tr>
</table>
</div>

---

<h2 style="color:#6186B8;font-weight:bold;font-size:1.6em">0) Setup</h2>

<h3 style="color:#E09438">0.1 Close the game first</h3>

- [ ] Before you add, remove, or swap any mod, or install the new EnhancedAGF file, close Progress completely. Not just back to the menu. Wait until it is really closed.

<h3 style="color:#E09438">0.2 Where the mods live</h3>

Progress Mods folder:

`C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\Mods`

Park unused mods here (make this folder if it is missing). Move the folder. Do not delete it.

`C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\ModsOff`

<h3 style="color:#E09438">0.3 What is in Progress right now</h3>

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-left:0;border-top:0">Keep these on for every group unless a step says to move them</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-right:0;border-top:0">Swap these as the groups say</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0;vertical-align:top">Harmony<br>Xui Reload Plus (for <code>xui reload</code>)<br>Console Plus<br>Quick Admin<br>HUDPlus Color Plum (color only, safe to leave)<br>Five Craft Slots (safe to leave)</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0;vertical-align:top">HUDPlus<br>EnhancedAGF<br>No Scroll Backpack<br>Backpack 120 (in Progress now)<br>Backpack 192 (not in Progress yet)<br>Backpack Min 60 (not in Progress yet)</td>
</tr>
</table>
</div>

Current starting mix (Group A): HUDPlus + Backpack 120 + No Scroll + EnhancedAGF, plus the “keep on” list above.

<h3 style="color:#E09438">0.4 The new EnhancedAGF file is not installed yet</h3>

It is waiting here:

`C:\Users\rft30\AppData\Local\Temp\EAGF-ComboFixes-Build\AGF-V3-CLIENT-EnhancedAGF-v5.1.1`

Install means: Progress is closed, then this whole folder replaces the EnhancedAGF folder already in Progress Mods. Do not install it until you are ready. Groups A, B, C, D, and G need it.

<h3 style="color:#E09438">0.5 Mods that are not in Progress yet</h3>

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-left:0;border-top:0">Mod</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center">Copy from here when that group starts</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-right:0;border-top:0">Used in</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">Backpack 192</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px"><code>C:\GitHub\7D2D-Mods\01_Draft\AGF-V3-SERVER-2Backpack192-v0.0.1</code></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">Group D, and later E / F / G as listed</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0;border-bottom:0">Backpack Min 60</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-bottom:0"><code>C:\GitHub\7D2D-Mods\02_ActiveBuild\AGF-V3-SERVER-BackpackMin60-v1.0.0</code></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0;border-bottom:0">Group C2, and later E / F as listed</td>
</tr>
</table>
</div>

Use only one bag-size mod at a time. If 120 and 192 are both on, 192 wins. Do not combine Min 60 with 120 or 192 (120 already starts at 60; 192 already starts at 96).

<h3 style="color:#E09438">0.6 How to unlock more bag slots</h3>

The number that matters is how many slots are open (not locked).

- A plain 96 bag starts at **48** open slots.
- Backpack 120 starts at **60** open slots, and can go to 120.
- Backpack 192 starts at **96** open slots, and can go to 192.
- Min 60 starts at **60** open slots, and can still go to 96.

To open more slots:

1. Use a test world. Creative mode helps.
2. Wear a better backpack from the Creative menu.
3. Buy ranks of the Pack Mule perk (under Fortitude). You will need skill points, so level up or use a command you already trust to give XP, such as `giveselfxp`.
4. Some books can jump the bag straight to its max. Use those only when you want the full bag at once. For the “shrink as slots unlock” steps, add slots a little at a time so you can watch each range.

I could not confirm a console command that sets an exact slot count (for example “set to 73”). If you already have one, use it. Otherwise use backpacks and Pack Mule, and watch the open-slot count.

HUDPlus with EnhancedAGF can show bag slots on the HUD. Locked cells also show a lock. Count the open ones.

<h3 style="color:#E09438">0.7 What to look at in the bag</h3>

- Count the columns.
- Is there a scroll bar? Can you scroll?
- Did the window get narrower, stay the same, or grow? The bag area height should never grow.
- Small width changes (a few pixels) are hard to see. Trust the column count and “it never grew.” After you open the bag, press F1 and look for lines that start with `[EnhancedAGF]`. Those lines list the bag size and the view.

<h3 style="color:#E09438">0.8 When to restart vs when to use xui reload</h3>

- **Full restart:** any time the Mods folder changes, the new EnhancedAGF file is installed, or EAC is turned on or off.
- **xui reload:** only after someone changes HUDPlus XML (the inventory layouts) and you want to see that XML change without restarting. Same mods must still be loaded. Press F1, type `xui reload`, then open the bag again.
- Changing Fit / Scroll / Default / Wide on the cog does not need a reload or a restart.

---

<h2 style="color:#6186B8;font-weight:bold;font-size:1.6em">Expected layouts (the full matrix)</h2>

Read this table first. The groups below walk through the same combinations in an order that swaps as few mods as possible.

<h3 style="color:#E09438">HUDPlus, no EnhancedAGF (what the HUDPlus file itself builds)</h3>

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-left:0;border-top:0">Bag</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center">No Scroll?</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center">Layout</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center">Scroll bar?</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-right:0;border-top:0">Window width</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">96 (no bag mod)</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">No</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">6 columns, 64px cells</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Yes, the game's own bar</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">854</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">96 (no bag mod)</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Yes</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">8 columns by 12 rows, 50px cells</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">No</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">854</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">120</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">No</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">8 columns by 15 rows, 64px cells</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Yes, the game's own bar</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">979</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">120</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Yes</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">10 columns by 12 rows, 50px cells</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">No</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">954</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">192</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">No</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">8 columns by 24 rows, 64px cells</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Yes, the game's own bar</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">979</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">192</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Yes</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">16 columns by 12 rows, 50px cells</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">No</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">1254</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0;border-bottom:0">Min 60</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-bottom:0">Same as the 96 rows above</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-bottom:0">HUDPlus has no special Min 60 layout. It uses the 96 layout. The bag just starts with 60 open slots.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-bottom:0">Same as 96</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0;border-bottom:0">Same as 96</td>
</tr>
</table>
</div>

No cog on any of these. Width is not a choice until EnhancedAGF is on.

<h3 style="color:#E09438">HUDPlus plus EnhancedAGF (the cog)</h3>

The cog is on the inventory. It has View (Fit or Scroll) and Width (Default or Wide). The old Width row must not be in Video Options.

Scroll is the same on every bag size:

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-left:0;border-top:0">Width</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center">Columns and cell size</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center">Scroll bar?</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-right:0;border-top:0">Window width</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">Default</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">8 columns, 64px cells</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Yes, the game's own bar</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">979</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0;border-bottom:0">Wide</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-bottom:0">12 columns, 64px cells</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-bottom:0">Yes, the game's own bar</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0;border-bottom:0">1235</td>
</tr>
</table>
</div>

The bag area height stays 601. It never grows.

Fit has no scroll bar and no scrolling. At max slots the grid is complete (no leftover empty cell in the grid). As more slots unlock, cells and window width may only shrink. They never grow back.

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-left:0;border-top:0">Bag</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center">Width</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center">Open slots</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center">Columns and cell size</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-right:0;border-top:0">Window width</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">96</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Default</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">48 to 72</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">8 columns, 64px</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">966</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">96</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Default</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">73 to 80</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">8 columns, 60px</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">934</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">96</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Default</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">81 to 88</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">8 columns, 54px</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">886</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">96</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Default</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">89 to 96</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">8 columns, 50px</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">854</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">96</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Wide</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Any count, 48 to 96</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">12 columns, 64px</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">1222 (does not shrink)</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">120</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Default</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">60 to 72</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">8 columns, 64px</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">966</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">120</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Default</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">73 to 90</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">9 columns, 56px</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">958</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">120</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Default</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">91 to 120</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">10 columns, 50px</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">954</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">120</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Wide</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">60 to 108</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">12 columns, 64px</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">1222</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">120</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Wide</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">109 to 120</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">12 columns, 60px</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">1174</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">192</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Default or Wide</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Any count, up to 192</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">16 columns, 50px</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">1254 (does not shrink or grow)</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0;border-bottom:0">Min 60</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-bottom:0">Same as 96</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-bottom:0">Starts at 60, then follows the 96 rows from that point</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-bottom:0">Same as 96</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0;border-bottom:0">Same as 96</td>
</tr>
</table>
</div>

Starting view when you first open a bag (unless a saved choice is already there):

- If HUDPlus built a No Scroll layout, the cog starts on **Fit + Default**.
- If HUDPlus built a scrolling layout, the cog starts on **Scroll + Default**.
- No Scroll layouts and scrolling layouts each remember their own Fit/Scroll and Default/Wide choice.

<h3 style="color:#E09438">Vanilla HUD (HUDPlus is off)</h3>

EnhancedAGF must change nothing here. There is no cog. The bag is whatever the remaining mods (or the game itself) already show.

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-left:0;border-top:0">Bag</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center">No Scroll?</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center">Layout (with or without EnhancedAGF)</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-right:0;border-top:0">Window width</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">96</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">No</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">The game's normal inventory. It scrolls. No cog.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">The game's normal width (not measured here)</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">96</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Yes</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">12 columns by 8 rows, 53px cells. No scroll bar.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">646</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">120</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">No</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">The game's normal scrolling bag, with 120 as the max. Starts at 60 open slots. No cog.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">The game's normal width</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">120</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Yes</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">15 columns by 8 rows, 50px cells. No scroll bar.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">760</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">192</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">No</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">12 columns by 16 rows, 73px cells. Scroll bar.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">895</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">192</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">Yes</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">24 columns by 8 rows, 50px cells. No scroll bar.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">1210</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0;border-bottom:0">Min 60</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-bottom:0">Same as the 96 rows above</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-bottom:0">Same layout as 96, but it starts with 60 open slots. Max is still 96. No cog.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0;border-bottom:0">Same as 96</td>
</tr>
</table>
</div>

<h3 style="color:#E09438">Server vs player (the splits)</h3>

EnhancedAGF must follow what the server's HUDPlus actually built, not what is in the player's own Mods folder.

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-left:0;border-top:0">Server has</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center">Player's PC has</th>
<th style="background:#5C3D86;color:#F7F4FC;border:2px solid #000;padding:6px 8px;text-align:center;border-right:0;border-top:0">What you should see</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">HUDPlus</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">EnhancedAGF, no HUDPlus</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">The cog works. The bag follows the server's HUDPlus layout, then Fit / Wide from the cog.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">HUDPlus + No Scroll or a bag mod (120 or 192)</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px">EnhancedAGF only</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">The bag matches the server's bag (120 or 192, No Scroll or Scroll), not a 96 guess.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0">HUDPlus, no No Scroll</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px">EnhancedAGF + No Scroll</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0">The bag follows the server (scrolling HUDPlus layout). It does not use the player's local No Scroll layout.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-left:0;border-bottom:0">No HUDPlus</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-bottom:0">EnhancedAGF (with or without other local bag mods)</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;border-right:0;border-bottom:0">Vanilla HUD path. EnhancedAGF changes nothing. No cog.</td>
</tr>
</table>
</div>

You need two different game folders for these splits. Starting a dedicated server from the same Progress folder uses the same Mods list, so it cannot show a split. You already have other installs, including `7 Days to Die - AGF Test Server`. Put only the server mods in the server folder, and only the player mods in Progress, then join that server from Progress.

---

<h2 style="color:#6186B8;font-weight:bold;font-size:1.6em">A) Current Progress setup</h2>

**Mods:** HUDPlus + 120 + No Scroll + EnhancedAGF, plus the keep-on list.

**Needs the new EnhancedAGF file. Full restart after it is installed.**

- [ ] **A1.** Confirm the new EnhancedAGF file is installed, then start Progress and load a test world.
- [ ] **A2.** Open the inventory. A cog is on the bag. The menu is not covering the bag.
- [ ] **A3.** Click the cog. You see View (Fit, Scroll) and Width (Default, Wide) only here.
- [ ] **A4.** Open Options, then Video, then the UI tab. There is no Width row for the bag. The other AGF rows can still be there.
- [ ] **A5.** This bag starts as a No Scroll layout, so the first view should be Fit + Default (unless you already saved a different choice). At 60 open slots: 8 columns, 64px cells, no scroll bar, window 966. You cannot scroll.
- [ ] **A6.** Set View to Scroll and Width to Default. 8 columns, 64px cells, the game's own scroll bar, window 979. The bar works with the wheel and by dragging.
- [ ] **A7.** Set Width to Wide, stay on Scroll. 12 columns, 64px cells, the game's own scroll bar, window 1235. Bag height did not grow.
- [ ] **A8.** Set View to Fit and Width to Default. Unlock slots into 73 to 90. You should see 9 columns at 56px, window 958. The window got a little narrower. It did not grow. Still no scroll bar.
- [ ] **A9.** Keep Fit + Default. Unlock slots into 91 to 120. You should see 10 columns at 50px, window 954, a complete grid, no scroll bar. The window only got narrower or stayed, never grew.
- [ ] **A10.** Set Fit + Wide while you still have 108 or fewer open slots. 12 columns, 64px cells, window 1222, no scroll bar.
- [ ] **A11.** Keep Fit + Wide and unlock 109 to 120. 12 columns, 60px cells, window 1174. It shrank. It did not grow back.
- [ ] **A12.** Pick a cog setting that is not the default (for example Scroll + Wide). Close the game fully. Start it again, load the same world, open the bag. The same setting is still selected, and the bag still looks like that setting.
- [ ] **A13.** Through all of the steps above, the bag area height never grew.

---

<h2 style="color:#6186B8;font-weight:bold;font-size:1.6em">B) 120, scrolling layout</h2>

**Change:** Close Progress. Move No Scroll Backpack into ModsOff. Full restart.

**Mods:** HUDPlus + 120 + EnhancedAGF. No No Scroll.

**Needs the new EnhancedAGF file.**

- [ ] **B1.** Open the inventory. The cog is still there.
- [ ] **B2.** This is a scrolling layout, so the first view should be Scroll + Default (unless a scrolling-layout choice was already saved). 8 columns, 64px cells, the game's own scroll bar, window 979.
- [ ] **B3.** Set Scroll + Wide. 12 columns, 64px, game's own bar, window 1235. Height did not grow.
- [ ] **B4.** Set Fit + Default and walk the same slot ranges as A8 and A9 (60–72, 73–90, 91–120). Same sizes as the Fit Default 120 rows in the table. The window only shrinks. No scroll bar.
- [ ] **B5.** Set Fit + Wide and walk 60–108, then 109–120. Same sizes as the Fit Wide 120 rows. The window only shrinks. No scroll bar.

---

<h2 style="color:#6186B8;font-weight:bold;font-size:1.6em">C) 96 bag (remove 120)</h2>

**Change:** Close Progress. Move Backpack 120 into ModsOff. Full restart.

**Mods to start this group:** HUDPlus + EnhancedAGF. No bag mod. No No Scroll. This is the plain 96 bag.

**Needs the new EnhancedAGF file.**

- [ ] **C1.** Open the inventory. The cog is there. This is a scrolling layout, so it should start on Scroll + Default (unless a choice was already saved).
- [ ] **C2.** Scroll + Default: 8 columns, 64px, game's own bar, window 979. (Without the cog, HUDPlus alone would still be 6 columns at 854. With the cog, Default is 8 columns at 979.)
- [ ] **C3.** Scroll + Wide: 12 columns, 64px, game's own bar, window 1235.
- [ ] **C4.** Fit + Default at 48 to 72 open slots: 8 columns, 64px, no bar, window 966.
- [ ] **C5.** Unlock into 73 to 80: 8 columns, 60px, window 934. It shrank. It did not grow.
- [ ] **C6.** Unlock into 81 to 88: 8 columns, 54px, window 886. It shrank. It did not grow.
- [ ] **C7.** Unlock into 89 to 96: 8 columns, 50px, window 854, complete grid, no bar. It shrank. It did not grow.
- [ ] **C8.** Fit + Wide at any slot count from 48 to 96: 12 columns, 64px, window 1222. It does not shrink or grow.

**Then add No Scroll:** Close Progress. Move No Scroll Backpack back into Mods. Full restart.

- [ ] **C9.** The cog is there. This is a No Scroll layout, so it should start on Fit + Default (unless a No Scroll choice was already saved).
- [ ] **C10.** At max (96), Fit + Default matches the HUDPlus No Scroll layout: 8 columns, 50px, window 854, no bar.
- [ ] **C11.** You can still switch to Scroll + Default or Wide, and to Fit + Wide. Those match the Scroll and Fit tables above. The game's own bar is used whenever Scroll is on.

<h3 style="color:#E09438">C2) Min 60 (optional now, or after Group D)</h3>

Min 60 is not in Progress yet. Close Progress. Move No Scroll out if you want the scrolling 96 first, or leave it if you want No Scroll. Move 120 and 192 out. Copy Min 60 from the path in Setup. Full restart.

**Mods:** HUDPlus + Min 60 + EnhancedAGF, with or without No Scroll as you choose. Max is still 96. Starts at 60 open slots.

**Needs the new EnhancedAGF file.**

- [ ] **C12.** The bag starts with 60 open slots, not 48.
- [ ] **C13.** Fit + Default at 60 is the same as the 96 table (still 8 columns, 64px, window 966). Then keep going through 73, 81, and 89 the same way as C5 to C7. It only shrinks.
- [ ] **C14.** Fit + Wide stays 12 columns, 64px, window 1222.
- [ ] **C15.** When finished, close Progress and move Min 60 back to ModsOff.

---

<h2 style="color:#6186B8;font-weight:bold;font-size:1.6em">D) 192 bag (install when you are ready)</h2>

192 is not in Progress yet.

**Change:** Close Progress. Move 120 and Min 60 into ModsOff if they are in Mods. Copy Backpack 192 from the path in Setup. For D1 to D5, also move No Scroll into ModsOff. Full restart.

**Mods:** HUDPlus + 192 + EnhancedAGF. No No Scroll.

**Needs the new EnhancedAGF file.**

- [ ] **D1.** The cog is there. This is a scrolling layout, so it should start on Scroll + Default (unless a choice was already saved).
- [ ] **D2.** Scroll + Default: 8 columns, 64px, game's own bar, window 979. This must match the 120 scrolling window, not a 982 window.
- [ ] **D3.** Scroll + Wide: 12 columns, 64px, game's own bar, window 1235.
- [ ] **D4.** Fit + Default: 16 columns, 50px, window 1254, no bar. Do this at the starting slot count (192 starts at 96 open) and again after you unlock more, including at 192. It stays the same. It does not shrink or grow.
- [ ] **D5.** Fit + Wide is the same as Fit + Default on this bag: 16 columns, 50px, window 1254, at every slot count.

**Then add No Scroll:** Close Progress. Move No Scroll Backpack into Mods. Full restart.

- [ ] **D6.** The cog is there. This is a No Scroll layout, so it should start on Fit + Default.
- [ ] **D7.** At max, Fit + Default matches the HUDPlus 192 No Scroll layout: 16 columns, 50px, window 1254, no bar.
- [ ] **D8.** Scroll + Default and Scroll + Wide still match the Scroll table (979 and 1235), with the game's own bar.

---

<h2 style="color:#6186B8;font-weight:bold;font-size:1.6em">E) HUDPlus only (remove EnhancedAGF)</h2>

This group checks the layouts HUDPlus builds by itself. The cog must be gone. The new EnhancedAGF file is not needed for these steps.

**Change:** Close Progress. Move EnhancedAGF into ModsOff. Swap only the bag mod and No Scroll as each row says. Full restart after every swap. Do not use `xui reload` for these swaps.

If you later change only HUDPlus XML and want to re-check one of these without a restart, then use `xui reload`.

Walk the HUDPlus-only table from the top of this file:

- [ ] **E1.** 96, no No Scroll, no bag mod. 6 columns, 64px cells, game's own scroll bar, window 854. No cog.
- [ ] **E2.** 96 + No Scroll. 8 columns by 12 rows, 50px cells, no scroll bar, window 854. No cog.
- [ ] **E3.** 120, no No Scroll. 8 columns by 15 rows, 64px cells, game's own scroll bar, window 979. No cog. Starts at 60 open slots.
- [ ] **E4.** 120 + No Scroll. 10 columns by 12 rows, 50px cells, no scroll bar, window 954. No cog.
- [ ] **E5.** 192, no No Scroll (install 192, 120 off). 8 columns by 24 rows, 64px cells, game's own scroll bar, window 979. No cog.
- [ ] **E6.** 192 + No Scroll. 16 columns by 12 rows, 50px cells, no scroll bar, window 1254. No cog.
- [ ] **E7.** Min 60 only (no 120, no 192). Same layout as E1 or E2, depending on No Scroll, but it starts with 60 open slots. No cog.

---

<h2 style="color:#6186B8;font-weight:bold;font-size:1.6em">F) Vanilla HUD (no HUDPlus)</h2>

**Change:** Close Progress. Move HUDPlus into ModsOff. Put EnhancedAGF back for the “with EnhancedAGF” checks, then move it out for the matching “without” checks, or do each pair back to back. Full restart after every swap.

EnhancedAGF must not change the bag. There is no cog either way.

- [x] **F1.** No bag mod, no No Scroll, no EnhancedAGF. The game's normal inventory. It scrolls. No cog. No HUDPlus look.
- [x] **F2.** Same as F1, but EnhancedAGF is on. The bag looks the same as F1. Still no cog.
- [x] **F3.** No Scroll only, no EnhancedAGF. 12 columns by 8 rows, 53px cells, no scroll bar, window 646. No cog.
- [x] **F4.** No Scroll + EnhancedAGF. Same as F3. No cog.
- [x] **F5.** 120 only, no No Scroll, no EnhancedAGF. The game's normal scrolling bag, max 120, starts at 60 open slots. No cog.
- [x] **F6.** 120 + EnhancedAGF, no No Scroll. Same as F5. No cog.
- [x] **F7.** 120 + No Scroll, no EnhancedAGF. 15 columns by 8 rows, 50px cells, no scroll bar, window 760. No cog.
- [x] **F8.** 120 + No Scroll + EnhancedAGF. Same as F7. No cog.
- [x] **F9.** 192 only, no No Scroll, no EnhancedAGF. 12 columns by 16 rows, 73px cells, scroll bar, window 895. No cog.
- [x] **F10.** 192 + EnhancedAGF, no No Scroll. Same as F9. No cog.
- [x] **F11.** 192 + No Scroll, no EnhancedAGF. 24 columns by 8 rows, 50px cells, no scroll bar, window 1210. No cog.
- [x] **F12.** 192 + No Scroll + EnhancedAGF. Same as F11. No cog.
- [x] **F13.** Min 60, no HUDPlus, no bag-size mod. Same as F1 or F3 depending on No Scroll, but it starts with 60 open slots. Adding EnhancedAGF still changes nothing.

---

<h2 style="color:#6186B8;font-weight:bold;font-size:1.6em">G) Server and player splits</h2>

**Deferred (22 Nov 2026, America/New_York):** Assumed OK for now. Real server results will come later.

**Needs the new EnhancedAGF file. Full restart of both the server and Progress after every Mods change.**

Do not start the dedicated server from the same Progress folder you are playing in. That folder would give the server and the player the same mods.

Use two folders. One idea: run the server from `7 Days to Die - AGF Test Server` (or another copy), and join from Progress. Clear that server's Mods list down to only what the row needs, plus Harmony. Keep Xui Reload Plus on Progress if you want it, but it is not required for these checks.

For each row: close both, set the two Mods folders, start the server, start Progress, join the server, then open the bag.

- [ ] **G1.** Server: HUDPlus only (plus Harmony). Progress: EnhancedAGF only (plus the keep-on client tools if you want). No HUDPlus in Progress. The cog works. The bag is the HUDPlus bag, and Fit / Wide work.
- [ ] **G2.** Server: HUDPlus + 120, no No Scroll. Progress: EnhancedAGF only. The bag is the 120 scrolling HUDPlus bag (8 columns, 64px, window 979 on Scroll Default). It is not treated as a 96 bag.
- [ ] **G3.** Server: HUDPlus + 120 + No Scroll. Progress: EnhancedAGF only. The bag is the 120 No Scroll HUDPlus bag (at max: 10 columns, 50px, window 954 on Fit Default). The cog works.
- [ ] **G4.** Server: HUDPlus + 192, no No Scroll (when 192 is available). Progress: EnhancedAGF only. The bag is the 192 scrolling HUDPlus bag (Scroll Default window 979), not a 96 bag.
- [ ] **G5.** Server: HUDPlus, no No Scroll, no bag mod. Progress: EnhancedAGF + No Scroll. The bag follows the server, so it should start on Scroll + Default: 8 columns, 64px cells, the game's own scroll bar, window 979. It must not start as the player's local No Scroll layout (8 columns by 12 rows at 50px, no bar, window 854). You can still choose Fit later on the cog; that is not a fail.
- [ ] **G6.** Server: no HUDPlus. Progress: EnhancedAGF. No cog. The bag is unchanged vanilla (or whatever else the server actually has). EnhancedAGF does not add its own bag layout.

---

<h2 style="color:#6186B8;font-weight:bold;font-size:1.6em">H) EAC on</h2>

EnhancedAGF is a no-EAC client file. This group only checks that turning EAC on does not break the game, and that the cog does not run.

**Change:** Close Progress. Put the Mods mix you want (a simple one is enough: HUDPlus + EnhancedAGF, or even EnhancedAGF alone). Turn EAC on in the launcher. Full restart.

- [ ] **H1.** The game starts.
- [ ] **H2.** You can open the inventory. The cog does not appear. The bag looks like HUDPlus alone, or like vanilla if HUDPlus is off.
- [ ] **H3.** When finished, close the game and turn EAC back off before you return to normal Progress testing.

If the game will not start at all with EnhancedAGF still in the folder and EAC on, write that down as the result and turn EAC back off. Do not force it.

---

<h2 style="color:#6186B8;font-weight:bold;font-size:1.6em">Quick return to the starting mix</h2>

When you want Progress back the way Group A started:

1. Close Progress.
2. In the Progress Mods folder, have: Harmony, Xui Reload Plus, Console Plus, Quick Admin, HUDPlus, HUDPlus Color Plum, Five Craft Slots, Backpack 120, No Scroll Backpack, and EnhancedAGF (the new file, once you have installed it).
3. Park 192 and Min 60 in ModsOff.
4. Start Progress.
