<h1 style="text-align:center;color:#E09438;font-weight:bold;font-size:2.5em">Medication No Insect Slow</h1>

<h2 style="color:#6186B8;font-weight:bold;font-size:2em"><font color="#6186B8">Description</font></h2>
<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-left:0;border-top:0">One-line Summary (72 character limit)</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-right:0;border-top:0">Status</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">Adds Bee Gone Cream to clear and prevent insect slow effects; steroids</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;text-align:center;border-bottom:0"><font color="#3FA266">Fits, 70 characters.</font> <font color="#B08BD9">Todo</font></td>
</tr>
</table>
</div>

<br>

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-left:0;border-top:0">Features</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-right:0;border-top:0">Status</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Bee Gone Cream unlocks at Medical Crafting level 10 and is crafted at a campfire with a cooking pot.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;text-align:center"><font color="#B08BD9">Todo</font></td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Bee Gone Cream removes and prevents Bee/Insect swarm slows, can be used on yourself or other players, and is also findable in the world.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;text-align:center"><font color="#B08BD9">Todo</font></td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">Steroids also include this anti-slow benefit with matching stat/description display.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;text-align:center;border-bottom:0"><font color="#B08BD9">Todo</font></td>
</tr>
</table>
</div>

<p style="color:#E8E8EE;margin:10px 4px 0 4px">Features list complete: <font color="#B08BD9">Todo</font></p>
<p style="color:#E8E8EE;margin:10px 4px 0 4px">Generated image fit: <font color="#3FA266">Yes</font></p>

<br>

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-left:0;border-top:0">Other details</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-right:0;border-top:0">Status</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Implementation edits used to make this work: / Adds a new item: medicalInsectCream (Bee Gone Cream) with primary self-use and secondary use-on-other actions. / Adds campfire recipe (toolCookingPot required): 4 Aloe, 4 Blueberries, 4 Potatoes, 1 Boiled Water. / Adds progression unlock in craftingMedical at level 10. / Adds custom buff buffInsectCream with timed duration handling (about 3 minutes per use, capped at 543 seconds total). / Buff logic removes current buffInjurySlow and keeps clearing it while active. / Adds noSlowAGF CVar protection while Bee Gone Cream or Steroids are active. / Adds insect attack requirements so Bee/Insect swarm slow effects only apply when noSlowAGF is not active. / Extends buffDrugSteroids to also remove/prevent slow and to share the same noSlowAGF protection logic. / Adds loot/trader integration (medical loot groups plus trader medicine group), modeled similar to Aloe Cream availability. / Adds UI display wiring for dStopsSlows and duration on Bee Gone Cream, plus dStopsSlows display on Steroids. / Adds God-mode cleanup for Bee Gone Cream timer CVar to prevent stale state. / Feature set: / Craft or loot Bee Gone Cream as a dedicated anti-slow medication. / Use it on yourself or teammates. / Active effect clears current insect slow and prevents new Bee/Insect swarm slows while duration remains. / Steroids now provide the same anti-slow protection for consistency.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;text-align:center"><font color="#B08BD9">Todo</font></td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Implementation edits used to make this work: / Adds a new item: medicalInsectCream (Bee Gone Cream) with primary self-use and secondary use-on-other actions. / Adds campfire recipe (toolCookingPot required): 4 Aloe, 4 Blueberries, 4 Potatoes, 1 Boiled Water. / Adds progression unlock in craftingMedical at level 10. / Adds custom buff buffInsectCream with timed duration handling (about 3 minutes per use, capped at 543 seconds total). / Buff logic removes current buffInjurySlow and keeps clearing it while active. / Adds noSlowAGF CVar protection while Bee Gone Cream or Steroids are active. / Adds insect attack requirements so Bee/Insect swarm slow effects only apply when noSlowAGF is not active. / Extends buffDrugSteroids to also remove/prevent slow and to share the same noSlowAGF protection logic. / Adds loot/trader integration (medical loot groups plus trader medicine group), modeled similar to Aloe Cream availability. / Adds UI display wiring for dStopsSlows and duration on Bee Gone Cream, plus dStopsSlows display on Steroids. / Adds God-mode cleanup for Bee Gone Cream timer CVar to prevent stale state. / Feature set: / Craft or loot Bee Gone Cream as a dedicated anti-slow medication. / Use it on yourself or teammates. / Active effect clears current insect slow and prevents new Bee/Insect swarm slows while duration remains. / Steroids now provide the same anti-slow protection for consistency.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;text-align:center"><font color="#B08BD9">Todo</font></td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">Implementation edits used to make this work: / Adds a new item: medicalInsectCream (Bee Gone Cream) with primary self-use and secondary use-on-other actions. / Adds campfire recipe (toolCookingPot required): 4 Aloe, 4 Blueberries, 4 Potatoes, 1 Boiled Water. / Adds progression unlock in craftingMedical at level 10. / Adds custom buff buffInsectCream with timed duration handling (about 3 minutes per use, capped at 543 seconds total). / Buff logic removes current buffInjurySlow and keeps clearing it while active. / Adds noSlowAGF CVar protection while Bee Gone Cream or Steroids are active. / Adds insect attack requirements so Bee/Insect swarm slow effects only apply when noSlowAGF is not active. / Extends buffDrugSteroids to also remove/prevent slow and to share the same noSlowAGF protection logic. / Adds loot/trader integration (medical loot groups plus trader medicine group), modeled similar to Aloe Cream availability. / Adds UI display wiring for dStopsSlows and duration on Bee Gone Cream, plus dStopsSlows display on Steroids. / Adds God-mode cleanup for Bee Gone Cream timer CVar to prevent stale state. / Feature set: / Craft or loot Bee Gone Cream as a dedicated anti-slow medication. / Use it on yourself or teammates. / Active effect clears current insect slow and prevents new Bee/Insect swarm slows while duration remains. / Steroids now provide the same anti-slow protection for consistency. / Implementation edits used to make this work: / Adds a new item: medicalInsectCream (Bee Gone Cream) with primary self-use and secondary use-on-other actions. / Adds campfire recipe (toolCookingPot required): 4 Aloe, 4 Blueberries, 4 Potatoes, 1 Boiled Water. / Adds progression unlock in craftingMedical at level 10. / Adds custom buff buffInsectCream with timed duration handling (about 3 minutes per use, capped at 543 seconds total). / Buff logic removes current buffInjurySlow and keeps clearing it while active. / Adds noSlowAGF CVar protection while Bee Gone Cream or Steroids are active. / Adds insect attack requirements so Bee/Insect swarm slow effects only apply when noSlowAGF is not active. / Extends buffDrugSteroids to also remove/prevent slow and to share the same noSlowAGF protection logic. / Adds loot/trader integration (medical loot groups plus trader medicine group), modeled similar to Aloe Cream availability. / Adds UI display wiring for dStopsSlows and duration on Bee Gone Cream, plus dStopsSlows display on Steroids. / Adds God-mode cleanup for Bee Gone Cream timer CVar to prevent stale state. / Feature set: / Craft or loot Bee Gone Cream as a dedicated anti-slow medication. / Use it on yourself or teammates. / Active effect clears current insect slow and prevents new Bee/Insect swarm slows while duration remains. / Steroids now provide the same anti-slow protection for consistency.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;text-align:center;border-bottom:0"><font color="#B08BD9">Todo</font></td>
</tr>
</table>
</div>

<p style="color:#E8E8EE;margin:10px 4px 0 4px">Other details complete: <font color="#B08BD9">Todo</font></p>

<br>
<br>

<h2 style="color:#6186B8;font-weight:bold;font-size:2em"><font color="#6186B8">Function Goals</font></h2>
<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-left:0;border-right:0;border-top:0">Mod Purpose</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-right:0;border-bottom:0">Stop insect swarm slows <font color="#B08BD9">(Draft)</font></td>
</tr>
</table>
</div>

<br>

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-left:0;border-top:0">Goal</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-right:0;border-top:0">Status</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">G1. Gets 100% on the Completed Mod Checklist.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;text-align:center"><font color="#3FA266">Approved</font></td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">G2. Bee Gone Cream unlocks at Medical Crafting level 10 and is crafted at a campfire with a cooking pot.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;text-align:center"><font color="#B08BD9">Draft</font></td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">G3. Bee Gone Cream removes and prevents Bee/Insect swarm slows, can be used on yourself or other players, and is also findable in the world.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;text-align:center"><font color="#B08BD9">Draft</font></td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">G4. Steroids also include this anti-slow benefit with matching stat/description display.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;text-align:center;border-bottom:0"><font color="#B08BD9">Draft</font></td>
</tr>
</table>
</div>

<br>
<br>

<h2 style="color:#6186B8;font-weight:bold;font-size:2em"><font color="#6186B8">Current State</font></h2>
<p style="color:#E8E8EE">The result is <font color="#E6B84A">Partial</font>. 15 Yes, 3 Partial, 2 No, 5 Test, and 2 Todo. Graded on 01_Draft only, Nov 17, 2026.</p>

<div style="border:9px solid #000;padding:0">
<table style="border-collapse:collapse;border:0;margin:0;width:100%">
<tr>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-left:0;border-top:0">Goal</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-top:0">Results</th>
<th style="background:#5C3D86;color:#F7F4FC;font-size:larger;border-left:2px solid #000;border-right:2px solid #000;border-top:0;border-bottom:4px solid #000;text-align:center;padding:6px 8px;vertical-align:middle;border-right:0;border-top:0">Why</th>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">G1. Gets 100% on the Completed Mod Checklist.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">See checklist.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">G2. Bee Gone Cream unlocks at Medical Crafting level 10 and is crafted at a campfire with a cooking pot.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#B08BD9">Todo</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Draft. Not checked yet.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">G3. Bee Gone Cream removes and prevents Bee/Insect swarm slows, can be used on yourself or other players, and is also findable in the world.</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#B08BD9">Todo</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Draft. Not checked yet.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">G4. Steroids also include this anti-slow benefit with matching stat/description display.</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center;border-bottom:0"><font color="#B08BD9">Todo</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;border-bottom:0">Draft. Not checked yet.</td>
</tr>
</table>
</div>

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
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E06A6A">No</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">G2 to G4 are drafts.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Current Game Version</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">README says 3. Current game is 3.4.0.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Standalone</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#5FB3D9">Test</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">README says standalone. Need a game test with only this mod.</td>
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
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Opacity</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">No UI work.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Purple Book</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#5FB3D9">Test</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Has 7 new items or blocks. Need to check they show in Purple Book.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">4 Game Modes</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">XML only.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Optimized Performance</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#5FB3D9">Test</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Has buffs that run on update. Need a frame-rate check.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">Issues</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center;border-bottom:0"><font color="#5FB3D9">Test</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;border-bottom:0">No Known Issues section. Need a game log check.</td>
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
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0"></td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">XML</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#5FB3D9">Test</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Need to check the game log for XPath warnings.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Commented Code</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">No leftover comments.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Conditionals</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">None are used.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Paired Conditionals</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">No shared UI pair.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Settings</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">There are no settings.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Localization</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">1 rows have blank language cells.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">DLLs</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">DLLs are not present.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">Readable Code</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center;border-bottom:0"><font color="#3FA266">Yes</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;border-bottom:0">No code.</td>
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
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#B08BD9">Todo</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Summary matches ModInfo. Features not checked against the files yet.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Description Matches</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#E6B84A">Partial</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">One-line summary is 70 characters. Goals are drafts, so features are not backed yet.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Recent Writeup</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#B08BD9">Todo</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Changelog not compared to recent file changes yet.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Mod Scope</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0"></td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Admin Support</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">Admin support is not needed.</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Chat Command Guide</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">There are no chat commands.</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Versioning</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center"><font color="#3FA266">Yes</font></td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0"></td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">Screenshot</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;text-align:center;border-bottom:0"><font color="#E06A6A">No</font></td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;border-bottom:0">No pictures found.</td>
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
<p style="color:#6186B8;font-weight:bold;font-size:1.4em">Fix in files</p>
<ul>
<li>Set the game version to 3.4.0, or say why it still says 3.</li>
<li>Localization: 1 rows have blank language cells.</li>
</ul>
<p style="color:#6186B8;font-weight:bold;font-size:1.4em">Needs your decision</p>
<ul>
<li>Finish or confirm draft Mod Purpose and goals G2 to G4.</li>
<li>Add a real in-game screenshot.</li>
</ul>
<p style="color:#6186B8;font-weight:bold;font-size:1.4em">Needs in-game test</p>
<ul>
<li>New items show in Purple Book.</li>
<li>Frame rate with the update buffs.</li>
<li>The game log.</li>
</ul>

<br>
<br>

<h2 style="color:#6186B8;font-weight:bold;font-size:2em"><font color="#6186B8">Completed Tasks</font></h2>
<ul>
<li>Progress note created from the 01_Draft files, Nov 17, 2026.</li>
<li>Completed Mod Checklist run, Nov 17, 2026. Result: Partial.</li>
</ul>

<br>
<br>

<h2 style="color:#6186B8;font-weight:bold;font-size:2em"><font color="#6186B8">Current Task</font></h2>
<ul>
<li>Needs your decision (see Tasks).</li>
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
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Folder</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0"><code>01_Draft/AGF-VP-MedicationNoInsectSlow-v1.1.1</code></td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">ModInfo Name</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0"><code>AGF-VP-MedicationNoInsectSlow</code></td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Version</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">1.1.1, matches ModInfo</td>
</tr>
<tr>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0">Side</td>
<td style="background:#3A3A46;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0">TBD (XML only)</td>
</tr>
<tr>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-left:0;border-bottom:0">Updated</td>
<td style="background:#2C2C36;color:#E8E8EE;border:2px solid #000;padding:6px 8px;vertical-align:middle;border-right:0;border-bottom:0">Nov 17, 2026</td>
</tr>
</table>
</div>
