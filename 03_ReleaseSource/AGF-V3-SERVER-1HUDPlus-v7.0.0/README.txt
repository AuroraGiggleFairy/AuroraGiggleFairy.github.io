========================================================================
                              AGF-1HUDPLUS                              
========================================================================

Full HUD and menu overhaul with cleaner stats, compass, and windows.


NOTE: AGF Mod Guide and Changelog are further below.


------------------------------------------------------------------------
MOD SCOPE
------------------------------------------------------------------------

  - Mod Version: 7.0.0
  - 7d2d Version: 3.5
  - Website: https://auroragigglefairy.github.io/
  - Languages Supported: All 13 game-supported languages.
  - Mod Type: Server-Side (EAC-Friendly)
    - Server install works for all joining players.
    - EAC can be on or off.
    - Also works in singleplayer.
  - Safe to install on existing game: Yes (Safe)
  - Safe to remove from existing game: Yes (Safe)
  - Dependencies: None, works standalone.


------------------------------------------------------------------------
FEATURES
------------------------------------------------------------------------

  - Unified HUD and menu look with solid borders, outlined text, and
    opacity-friendly panels.
  - Rebuilt player stats, compass, toolbelt, held item, vehicle, and
    recipe/quest trackers.
  - Rebuilt loot, trader, map, chat, and menu windows for clarity.
  - ESC menu button showing chat commands for other installed AGF mods.
  - Includes 8 optional server-side color add-ons, and pairs with
    EnhancedAGF for extra stats and per-player customizations.


------------------------------------------------------------------------
OTHER DETAILS
------------------------------------------------------------------------

  - Overall look:
    - Rebuilds the HUD and menus with one consistent look: solid black
      borders, outlined text, and panels that follow the UI opacity
      slider.

  - Left HUD:
    - Rebuilt player stat plates for health, stamina, food, water,
      level, XP, and stealth.
    - Lower, darker enemy health bar with a centered name.
    - Shows elevation beside the stat bars.

  - Right HUD:
    - Rebuilt held-item display and vehicle stats cluster.
    - Rebuilt recipe tracker and quest/challenge tracker cards.
    - Updated ammo pickup popups with outlined counts and solid borders.

  - Toolbelt and radial:
    - Lowered toolbelt with numbered slots.
    - Rebuilt hold radial menu with clearer option circles and a larger
      selection label.
    - Outlined subtitle text.

  - Compass and headers:
    - Wider compass with a visible center mark, location line, and day,
      time, and outside temperature beside it.
    - Date, time, outdoor temperature, and location stay visible across
      menu headers.

  - Map:
    - Widened map with a side panel for stats and buttons, replacing the
      old top toolbar.

  - Inventory, stations, and menus:
    - Rebuilt backpack, loot, dropped bag, trader, character, and
      inspect panels, with column cards across menus.
    - Clearly marked lockable inventory slots and green icons on read
      books, schematics, and magazines.
    - Centered crafting slots and white burn-time timers.
    - Rebuilt workstation, dew collector, electrical, vehicle, drone,
      and quest reply windows.

  - Chat, prompts, and pause menu:
    - Rebuilt chat output and input on one matching panel.
    - Outlined, color-coded interaction prompts and clearer block
      repair/upgrade popups.
    - Adds a Chat Commands button on the pause (ESC) menu when any AGF
      mod with chat commands is installed.

  - Works with other AGF mods:
    - Optional HUDPlus Color sub-mods change the server-wide menu panel
      color.
    - Pairs with EnhancedAGF for extra stats, per-player menu colors and
      opacity, backpack Inventory View, and more.
    - Built-in layout support for 12-Slot Toolbelt, AGF backpack mods,
      Five Craft Slots, Smelt Timer, Smelting Plus, Weekday, and Gyro
      Flight Modes.



========================================================================
                             AGF MOD GUIDE                              
========================================================================

------------------------------------------------------------------------
A. Install Mods
------------------------------------------------------------------------

  1. Close the game.
  2. In Steam, right-click 7 Days to Die -> Manage -> Browse local
     files, then open Mods.
  3. Extract the zip into the Mods folder. Make sure it ends up as
     Mods/<ModName>/ModInfo.xml.
  4. Restart the game.


------------------------------------------------------------------------
B. Ask AuroraGiggleFairy for Help
------------------------------------------------------------------------

  1. Join AGF's Discord: https://discord.gg/Vm5eyW6N4r.
    - AGF checks website messages often, but Discord is the fastest and
      best way to get help.
  2. Find #ask-for-help-here under the NEED HELP? section.
    - All questions are welcome, whether you are new or experienced.
    - This includes mod conflicts, features not working as expected,
      server or admin issues, translation errors, and other mod-related
      problems.
  3. Post your help request in #ask-for-help-here:
    - Share a brief message about what is happening.
    - Attach your latest log file.
      - Enter the game, then press F1 to open the console.
      - Click Open logs folder in the top-right.
      - The correct log file should already be selected. Drag and drop
        it into #ask-for-help-here.
    - A screenshot can also help.
      - Use PrtSc (Print Screen) or your system screenshot tool, then
        paste the image into Discord chat.
    - If preferred, DMs are open and you are welcome to message AGF
      directly.


------------------------------------------------------------------------
C. Backups
------------------------------------------------------------------------

  - To Create:
    - Open %appdata% -> Roaming -> 7DaysToDie -> Saves, then open your
      World Name folder (for example, Navezgane).
    - Copy your Game Name folder (for example, MyGame) to a safe place.
  - To Restore:
    - Copy that saved Game Name folder back into the same World Name
      folder in Saves.
    - Replace the current folder if asked.


------------------------------------------------------------------------
D. Update Mods
------------------------------------------------------------------------

  1. Close the game.
  2. Make a backup first (see section C).
  3. Install the new version in Mods.
    - If asked, allow overwrite or replace.
  4. If both old and new folders are there, keep the newer one and
     delete the older one.
  5. Start the game and confirm your save loads.


------------------------------------------------------------------------
E. Remove Mods
------------------------------------------------------------------------

  - Warning: Removing a mod from an active save can destroy your saved
    game. Back up first.
  - Never delete 0_TFP_Harmony; it comes with the game.
  1. Close the game.
  2. In Mods, delete each mod folder you are removing, except
     0_TFP_Harmony.


------------------------------------------------------------------------
F. The 0_TFP_Harmony Mod (Do Not Remove)
------------------------------------------------------------------------

  - Never delete 0_TFP_Harmony; it comes with the game.
  - If it is missing, restore it by verifying game files in Steam:
    1. In Steam, right-click 7 Days to Die.
    2. Select Properties.
    3. Select Installed Files.
    4. Click Verify integrity of game files and wait for completion.


------------------------------------------------------------------------
G. EAC
------------------------------------------------------------------------

  - EAC stands for Easy Anti-Cheat and helps protect multiplayer
    sessions from cheating.
  - Some mods require EAC to be turned off so they can work.

  - How to launch 7 Days to Die with EAC off:
    1. In Steam Library, select 7 Days to Die.
    2. Click Play.
    3. In the launch popup, select Launch game without EAC.
    4. Click Play.

  - If the launch popup does not appear:
    1. In Steam Library, select 7 Days to Die.
    2. Click the gear icon on the right, then click Properties.
    3. Under Launch Options, open the Selected Launch Option dropdown.
    4. Choose Ask when starting game or Launch game without EAC.
    
  - If you run multiplayer with EAC off, use these safety practices:
    - Simplest method: keep your server password private and have people
      ask for it.
    - If you want tighter security on who joins, use the whitelist
      system.
    - Admin tools such as Server Tools have security options.
    - Talk to other server hosts, for example AGF in Discord:
      https://discord.gg/Vm5eyW6N4r


------------------------------------------------------------------------
H. Support AuroraGiggleFairy
------------------------------------------------------------------------

  - I have been actively creating and supporting 7 Days to Die mods
    since Alpha 18 (2019), and I genuinely love doing this work.
  - I spend a lot of time fixing complex issues, keeping everything up
    to date, and helping players, modders, and server communities.
  - If my work helps you, here are ways to support me:
    - Help spread my mods by sharing them with others, creating content,
      or sharing my GitHub link: https://auroragigglefairy.github.io/
    - Join my Discord to share feedback, keep up with updates, or
      volunteer as a tester: https://discord.gg/Vm5eyW6N4r
    - Support me on Twitch: https://www.twitch.tv/auroragigglefairy
    - Need hosting? Use my PingPerfect Referral Link:
      https://pingperfect.com/aff.php?aff=1834
    - Support me directly by donating to my PayPal:
      https://www.paypal.com/donate/?hosted_button_id=3B7BCQAZ6KHXC
  - From the bottom of my heart, thank you. <3


------------------------------------------------------------------------
I. AGF Modding Focus
------------------------------------------------------------------------

  - I have been modding 7 Days to Die for 7 years.
  - I do my best to prioritize accessibility, user-friendliness, and
    localization where possible.
  - I provide kind, comprehensive support to players, modders, and
    server communities, and I rely on community feedback to keep
    improving my mods.



========================================================================
                               CHANGELOG                                
========================================================================

v7.0.0
    - Updated for 7d2d version 3.5.
    - Major overhaul of the HUD, stats display, and menu windows with a
      unified look.
    - Added 8 optional server-side color add-ons for menu panels.
    - Added UI support for other AGF mods where appropriate.

------------------------------------------------------------------------

v6.6.2
    - Mod name overhaul.

------------------------------------------------------------------------

v6.6.1
    - Fixed links in AGF Esc Menu tabs.

------------------------------------------------------------------------

v6.6.0
    - Updated for 7d2d version 3.3.
    - Added ESC menu button for mod details and when paired with
      EnhancedAGF, buttons for options.
    - Radial Menus were given small visual update for readability.

------------------------------------------------------------------------

v6.5.5
    - Updated how EnhancedAGF adds additional features with less pull on
      performance.

------------------------------------------------------------------------

v6.5.4
    - Settled on Book read or not color method.

------------------------------------------------------------------------

v6.5.3
    - Fix for Screamer Alert to be server-side.
    - Fixes to automation and readme generations.

------------------------------------------------------------------------

v6.5.0
    - Overhauled all README files and their management workflow.
    - Updated mod descriptions and details.
    - Images no longer within mod folders due to constraints.
    - Removed stale code that caused yellow error.

------------------------------------------------------------------------

v6.4.0
    - Updated to work with new features in EnhancedAGF and compatibility
      patch for DishongTowerChallenge.

------------------------------------------------------------------------

v6.3.1
    - Visual fix on in menu day/time.

------------------------------------------------------------------------

v6.3.0
    - MAJOR ERROR fix, 5th crafting slot no longer xml capable, causes
      many errors.
    - Localization correction.
    - Removed weird files.

------------------------------------------------------------------------

v6.2.0
    - Now supports ScreamerAlert mod!

------------------------------------------------------------------------

v6.1.0
    - Added support between AGF HUDPlus and AutoRun.
    - Brought the conditional of HUDPlus with toolbelt 12 slots to this
      windows.xml.

------------------------------------------------------------------------

v6.0.4
    - Updated image file.

------------------------------------------------------------------------

v6.0.3
    - Healthbar style now part of 1Main.

------------------------------------------------------------------------

v6.0.2
    - Updated health/stamina bar appearance for now.
    - Updated a few EnhancedAGF updates for hud for 7d2d v3.0
    - A few other corrections to incorporate a few options.

------------------------------------------------------------------------

v6.0.1
    - Updated Localization columns.

------------------------------------------------------------------------

v6.0.0
    - Updated for 7d2d v3.0.
    - Removed previous 7d2d version support.

------------------------------------------------------------------------

v5.4.7
    - Further References updates.

------------------------------------------------------------------------

v5.4.6
    - ReadMe Format Update.

------------------------------------------------------------------------

v5.4.5
    - Edits due to a rename of EnhancedPatch to EnhancedAGF.
    - Update 1 of 2, that includes extra Vehicle stats in it's own form.

------------------------------------------------------------------------

v5.4.4
    - Updated backpack references due to name change.

------------------------------------------------------------------------

v5.4.3
    - Updated conditional for my ItemTypeIconColor mod.

------------------------------------------------------------------------

v5.4.2
    - Updated the references to new naming scheme CORRECTLY.

------------------------------------------------------------------------

v5.4.1
    - Updated references to new naming scheme for enhanced patch.

------------------------------------------------------------------------

v5.4.0
    - Updates for automating the publishing of this mod.
    - Updated storm alerts location.
    - Updated to integrate new NoEAC AGF mods.

------------------------------------------------------------------------

v5.3.2
    - Updating some names for sections in the code for better
      compatibility and modding.

------------------------------------------------------------------------

v5.3.1
    - Enhanced Patch and Death Screen no longer show after death.

------------------------------------------------------------------------

v5.3.0
    - Enhanced Patch xml code is within the HUDPlus, allowing for a
      unique situation:
    - If server has my HUD, anyone joining will enjoy the HUD.
    - If server has EAC turned off and a player joining has enhanced
      patch locally installed, they will enjoy the enhanced HUD.
    - Clarification: Enhanced Patch does NOT have to be installed on
      server, just the HUD and EAC off.
    - No one will be required to download anything, only optional if
      they want the extra features.
    - Enhanced patch offers cold resist, heat resist, core temp,
    - elevation, loot stage, used inventory slots, armor, explosion
    - resist, crit resist, entity / block damage with current equipped
      item, and mobility.

------------------------------------------------------------------------

v5.2.2
    - Added simple color interactions for Apiary.

------------------------------------------------------------------------

v5.2.1
    - Expanded trader response box to account for extra quest options.

------------------------------------------------------------------------

v5.2.0
    - Updated to allow working with 7d2d version 2.5. (Still works with
      versions 2.0 through 2.4)

------------------------------------------------------------------------

v5.1.0
    - Updated method of checking if someone has the "enhanced patch"
      installed or not.
    - The coding changes of the enhanced patch at now within this file's
      code.
    - When showing the amounts of food or water, also shows the max
      amount to be considered full.
    - Removed the excess files in early attempt at utilizing the new
      conditional system.
    - Finally removed the stats that display while on the death screen.
    - The location/skulls in the menus, its background was light grey
      instead of dark.

------------------------------------------------------------------------

v5.0.2
    - Added conditional for my new backpack option.

------------------------------------------------------------------------

v5.0.1
    - Left out a conditional format associated with storages and my
      backpacks conflicting. Now fixed.

------------------------------------------------------------------------

v5.0.0
    - Localization fixes
    - Updated to utilize conditional formatting (big deal!).
    - Updated to account for version 2.2 regardless if you are using 2.2
      or 2.1.
    - Significant simplification and re-orginization of Main Hud, addons
      and options.
    - Purple Book is now standalone along with several other features in
      their own modlets.
    - Default keeps the POI Entered popup. (There is now an optional
      remove modlet)
    - Default keeps the written weather alert. (There is now an optional
      remove modlet)

------------------------------------------------------------------------

v4.1.2
    - Added the new/missing stage loot cap icon under the location
      markers.
    - Fixed that chat input section when your message is more than one
      line to maintain the background.
    - Lots of visual errors and missplaced backgrounds/borders in purple
      book, even some things that were 1 pixel off.....
    - Updated the text about what to click to zoom in, for the magazines
      and armors.
    - When zoomed into magazines, the ones that are finished now
      maintain the green background when completed.
    - Under Armors, updated the sneak effectiveness numbers as they were
      buffed in v2.0.
    - Updated the descriptions of some of the armors.
    - Added more details in zoomed armors that are needed, like what are
    - "fitness" items.
    - Quest selection window, wasn't tall enough.... fixed.

------------------------------------------------------------------------

v4.1.1
    - Renamed a bit hopefully for better understanding the difference
      between one with or without purple book.

------------------------------------------------------------------------

v4.1.0
    - Updated for V2!
    - Had to rework aspects of purple book due to more stable "button"
      system.
    - Fixed an error since the inception of Purple Book, lol.
    - Purple book's "zoom in feature" are now buttons in a header to
      easily swap between them.

------------------------------------------------------------------------

v4.0.0
    - Found missing translations
    - Completed the Zooming in features For crafting list and armors.
    - (along with adapting my mods that effect these.)
    - Lots of corrections and cleaning up of both UI of the purple book
    - AND in the xml code.
    - Edited parts of code to be display changes to checklist made by
      any updated AGF mods.

------------------------------------------------------------------------

v3.5.0
    - centered a few things that I can't believe weren't centered long
      ago!!!
    - Added under the purple book's tab, a row showing the completed
      books series for easier finding the cursor's spot for tooltip
    - Updated information in the purple book's header to encourgae using
      cursor hover OR clicking to zoom where apprioriate

------------------------------------------------------------------------

v3.4.0
    - Made some minor adjustments to a few things
    - Made some of the hard edges of my sections with a squared
      background have curved corners
    - Changed the Elevation Icon
    - Other changes are related to compatibility with additional HUD
      options
    - A zoom in feature of the Armor's Tab!!!

------------------------------------------------------------------------

v3.3.4
    - Fixed the buff pop up section, where other languages it would go
      over
    - the icon. (Just Vanilla Code, now updated to changes fun pimps
      made)

------------------------------------------------------------------------

v3.3.3
    - Under the crafting checklist, workstation section background goes
      green when maxed out, appropriately.
    - (Thanks Snakie)

------------------------------------------------------------------------

v3.3.2
    - Organized the code for the checklist (purple book)
    - On the Armors Tab, I rearranged armor types of light, medium, and
      heavy in alphabetical order
    - Added specific names to specific entries of checklists so that
    - Master Tool will be compatible

------------------------------------------------------------------------

v3.3.1
    - Added some naming scheme for crafting list, to make compatible
      with other VP mods of mine.

------------------------------------------------------------------------

V3.3.0
    - Updated for V1.1.
    - Stealth is updated
    - Rogue and Assassin outfit's sneak effectiveness updated on Armor
    - Tab
    - Electrical magazine crafting unlocks updated on Crafting Tab

------------------------------------------------------------------------

v3.2.2
    - Correct Localization issues where a few were placed in a different
      mod of mine... facepalm LOL!

------------------------------------------------------------------------

v3.2.1
    - Fixed an error that would occur when you have more than 3 shared
      waypoints in your shared list.

------------------------------------------------------------------------

v3.2.0
    - Crafting Checklist now visually indicates where you are with
      crafting levels.

------------------------------------------------------------------------

v3.1.1
    - Finished the armor page
    - corrected some checklist checking, thought it wasn't running up
      performance. I had put the wrong value in, now fixed!

------------------------------------------------------------------------

v3.1.0
    - Modified the altIconType color for read books to be green with
      slight transparency.

------------------------------------------------------------------------

v3.0.0
    - Added a "purple book" icon to show magazines on one page books on
      one page unlocks on one page and armor details

------------------------------------------------------------------------

v2.1.0
    - updated for V1.0(b325)
    - Lockable slots system updated with easier visuals
    - Added another dew collector interaction prompt I missed.

------------------------------------------------------------------------

v2.0.3
    - fixed the remaining interaction prompts for dew collectors added
      one I missed

------------------------------------------------------------------------

v2.0.2
    - fixed the show time twitch integration thingy.

------------------------------------------------------------------------

v2.0.1
    - Added the missing interaction prompts for dew collectors... But in
      beta, not all languages are present.

------------------------------------------------------------------------

V2.0.0
    - Updated for 7d2d Version 1.0
    - Instead of making a separate addon, placing the skulls/location as
      part of the compass area.
    - Added the "sprinting" notification
    - Keeping the vanilla location/skulls box in place

------------------------------------------------------------------------

V1.9.3
    - Added the date and time while speaking with a trader.

------------------------------------------------------------------------

v1.9.2
    - The word "level" no longer disappears permanently when using the
      F7 key.
    - In the menu display of skulls, if it was only biome skulls, they
      were tiny. Now they are the right size.
    - Started tracking changes