<h1 style="text-align:center;color:#E09438;font-weight:bold;font-size:2.5em">Archery Plus</h1>

<h2 style="color:#6186B8;font-weight:bold;font-size:2em"><font color="#6186B8">Function Goals</font></h2>

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-left:0;border-top:0">Goal</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-right:0;border-top:0">Checks</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">1. Good standing in the Completed Mod Checklist.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0"><ul><li>Viewed in Current State</li></ul></td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">2. A loaded bolt or arrow shows on the weapon.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0"><ul><li>Bolts and arrows appear in the correct locations through all animations and carrying states</li><li>Appropriately shows ammo upon entering world</li></ul></td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">3. Ammunition not broken, should remain in the world</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0"><ul><li>They do not disappear</li><li>Survive chunk loads and game restarts</li><li>They load in their previous position after a chunk load or a game restart</li><li>Performance friendly</li></ul></td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">4. Ammunition in the world is easier to see and easier to grab.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0"><ul><li>Slow pulsing magenta of the mesh that can be seen best when it is dark.</li><li>Does not pulse on the ammo in hand.</li><li>Can a player pick it up by just looking close to the arrow instead of just looking directly at it. That close look stays on when Hold Pickup is loaded.</li><li>Holding interact picks up the first arrow or bolt, then picks up more arrows and bolts as the look moves across them. When Hold Pickup is loaded, Hold Pickup wins that pickup.</li></ul></td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">5. Ammunition in the world has appropriate physics.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0"><ul><li>After a player shoots, it sticks from that shot and keeps that angle</li><li>When it is not stuck, it falls from its position under the game's gravity, the same way a thrown rock or a dropped loot bag does</li><li>Physics always apply to loose arrows in the world.</li><li>That fall works when it leaves a block, a vehicle, a player, or an entity</li><li>Ammo is always able to be picked up</li></ul></td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">6. The new function of the bows and the new function of the crossbows.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0"><ul><li>Holding the attack on a bow starts the next draw when the new arrow is nocked</li><li>A crossbow does not reload a bolt after a shot. The player reloads it.</li><li>The compound reload stays on the compound crossbow</li><li>The iron crossbow reloads without the compound animation</li></ul></td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">7. Game error prevention</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;border-bottom:0"><ul><li>Appropriately identifies when an arrow has fallen through the world and removes it</li><li>Vanilla function (except what our goals modify) remain vanilla.</li></ul></td>
</tr>
</table>
</div>

<br>
<br>
<h2 style="color:#6186B8;font-weight:bold;font-size:2em"><font color="#6186B8">Current State</font></h2>

<p style="color:#E8E8EE">The result is <font color="#E6B84A">Partial</font>.</p>

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-left:0;border-top:0">Goal</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-top:0">Results</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-right:0;border-top:0">Why</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">1. Good standing in the Completed Mod Checklist.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">See checklist.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">2. A loaded bolt or arrow shows on the weapon.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0"></td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">3. Ammunition not broken, should remain in the world</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">A reload dropped arrows out of a tree. A saved stuck arrow now stays. The full arrow list is no longer walked every tick. Not confirmed.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">4. Ammunition in the world is easier to see and easier to grab.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Close look stays on with Hold Pickup. In the mod. Not confirmed in game.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">5. Ammunition in the world has appropriate physics.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">A reload dropped arrows out of a tree. A saved stuck arrow now stays. Not confirmed.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">6. The new function of the bows and the new function of the crossbows.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">A crossbow waits for the player to reload. In the mod. Not confirmed in game.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">7. Game error prevention</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center;border-bottom:0"><font color="#3FA266">Yes</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;border-bottom:0"></td>
</tr>
</table>
</div>

<br>
<br>
<p style="color:#6186B8;font-weight:bold;font-size:1.4em">Play</p>

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-left:0;border-top:0">Check</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-top:0">Results</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-right:0;border-top:0">Why</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Function Goals</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Goals 3, 4, 5, and 6 are not Yes.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Current Game Version</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Set for v3.4.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Standalone</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0"></td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">EnhancedAGF</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">No EnhancedAGF function.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">UI</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">No UI work.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Purple Book</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">No new items.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">4 Game Mods</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Code is prepared for all four modes. Need to test in P2P client, P2P host, and dedicated.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Optimized Performance</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">The full arrow list is no longer walked every tick. Not confirmed on a server.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">Issues</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center;border-bottom:0"><font color="#E6B84A">Partial</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;border-bottom:0">A reload dropped arrows out of a tree. Not confirmed.</td>
</tr>
</table>
</div>

<br>
<p style="color:#6186B8;font-weight:bold;font-size:1.4em">Files</p>

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-left:0;border-top:0">Check</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-top:0">Results</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-right:0;border-top:0">Why</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Blank Files</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">No blank files or empty folders.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">XML</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">XML is not present.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Conditionals</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">None are used.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Settings</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">No settings.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Localization</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Localization is not present.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">DLLs</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Need to test a dedicated restart.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">Readable Code</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center;border-bottom:0"><font color="#E6B84A">Partial</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;border-bottom:0">Need to review comments and clarity.</td>
</tr>
</table>
</div>

<br>
<p style="color:#6186B8;font-weight:bold;font-size:1.4em">Writeup</p>

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-left:0;border-top:0">Check</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-top:0">Results</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-right:0;border-top:0">Why</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Description</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Need to review features and details.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Mod Scope</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Need to review.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Admin Support</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Admin support is not needed.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Chat Command Guide</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">No chat commands.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Versioning</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Need to review the changelog.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">Screenshot</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center;border-bottom:0"><font color="#E06A6A">No</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;border-bottom:0">Need a real screenshot.</td>
</tr>
</table>
</div>

<br>
<br>
<h2 style="color:#6186B8;font-weight:bold;font-size:2em"><font color="#6186B8">Wishlist</font></h2>

<ul>
<li>None</li>
</ul>

<br>
<br>
<h2 style="color:#6186B8;font-weight:bold;font-size:2em"><font color="#6186B8">Tasks</font></h2>

<ul>
<li>None</li>
</ul>

<br>
<br>
<h2 style="color:#6186B8;font-weight:bold;font-size:2em"><font color="#6186B8">Completed Tasks</font></h2>

<ul>
<li>Loaded ammo is parented to the weapon joint</li>
<li>Animator driving was removed</li>
<li>Chunk unload keeps the stuck mesh</li>
<li>Magenta pulse is on the stuck mesh</li>
<li>The later fall edits were removed</li>
<li>A stuck arrow drops under the game's gravity when the target is gone</li>
<li>Crossbow auto-reload was removed</li>
<li>Stuck arrows are no longer scanned every tick</li>
</ul>

<br>
<br>
<h2 style="color:#6186B8;font-weight:bold;font-size:2em"><font color="#6186B8">Current Task</font></h2>

<ul>
<li>None</li>
</ul>

<br>
<br>
<h2 style="color:#6186B8;font-weight:bold;font-size:2em"><font color="#6186B8">Notes</font></h2>

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-left:0;border-top:0">Item</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-right:0;border-top:0">Detail</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Version</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">0.0.1</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">ShowAmmoFix</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Loaded ammo on the weapon. This part can be removed later.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">ArcheryPlus</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Stuck ammo and the pulse. This part stays.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">Hold Pickup</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;border-bottom:0">When Hold Pickup is loaded, the hold pickup stays off. The close look stays on.</td>
</tr>
</table>
</div>
