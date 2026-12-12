========================================================================
                            AGF-ENHANCEDAGF                             
========================================================================

Client-side enhancement add-on for AGF mods when EAC is off.


NOTE: AGF Mod Guide and Changelog are further below.


------------------------------------------------------------------------
MOD SCOPE
------------------------------------------------------------------------

  - Mod Version: 6.0.0
  - 7d2d Version: 3.5
  - Website: https://auroragigglefairy.github.io/
  - Languages Supported: All 13 game-supported languages.
  - Mod Type: Client-Side (EAC Off)
    - EAC off required.
    - Each player installs it on their own game.
    - Also works in singleplayer.
  - Safe to install on existing game: Yes (Safe)
  - Safe to remove from existing game: Yes (Safe)
  - Dependencies:
    - MOD 1: 0_TFP_Harmony (built-in game mod)
      - To check, explore Installed Files and confirm Mods/0_TFP_Harmony
        exists.
      - To restore, use Steam Verify: Right click 7 Days to Die ->
        Properties -> Installed Files -> Verify integrity of game files.


------------------------------------------------------------------------
FEATURES
------------------------------------------------------------------------

  - One client-side add-on for AGF enhancements plus extra features that
    players can toggle.
  - Currently enhances HUDPlus, PurpleBook, ScreamerAlert, Visual Entity
    Tracker, Lockable Stations, and Sorting Cart.
  - Backpack view customizations: Fit or Scroll view, and Default or
    Wide width.
  - Per-player UI customizations: menu colors, interaction prompts, kill
    counters, and more.


------------------------------------------------------------------------
OTHER DETAILS
------------------------------------------------------------------------

  - Client-side behavior:
    - This is a client-side enhancement DLL.
    - Server-only install has no effect and does not require clients to
      install it.
    - In multiplayer, only players who install it get these
      enhancements.

  - HUDPlus enhancements:
    - Adds an expanded stats display, including cold and heat resist,
      core temperature, loot stage, inventory slots used, and current
      block/entity damage.
    - Adds player kill, zombie kill, and death counters beside the stat
      bars, each turned on or off per player.
    - Expands the held-item display to show ammo loaded in the current
      clip, total ammo carried, how many full reloads are left, and how
      much of each usable ammo type the player has.
    - Shows the paintbrush's current mode while the player holds it.
    - Adds Inventory View settings, opened from the wrench icon on the
      backpack: choose Fit or Scroll view and Default or Wide width.
    - Each player can pick a menu background color and opacity in
      Options > Video > UI.

  - PurpleBook enhancements:
    - Keeps the top menu tabs showing in the PurpleBook schematics
      window, with Schematics selected, so players can switch to other
      menus from there.

  - ScreamerAlert enhancements:
    - Shows screamer alerts in their own spot on screen instead of in
      chat.
    - Each player can choose Off, On, or Count. Count adds how many
      screamers or screamer-horde zombies are nearby, updated live.
    - Set it in Options > Video > UI or with chat /agfsa.

  - Visual Entity Tracker enhancements:
    - Each player can turn the tracker On or Off in Options > Video >
      UI.
    - Needs HUDPlus, Visual Entity Tracker, and the VET addon.

  - Lockable Stations enhancements:
    - Station prompts show whether it is Locked, Unlocked, or Secured.
    - Holding the use key on a station shows Lock, Unlock, and Keypad,
      the same as on storage boxes.

  - Sorting Cart enhancements:
    - Adds a "Sort into nearby containers" button to the backpack and
      container windows.
    - The button only shows when a Sorting Cart is inside the land claim
      the player is standing in.

  - Interaction prompt enhancements:
    - Adds a background behind the look-at prompt, plus a details card
      with extra info.
    - Each player picks Vanilla, Background, or Details in Options >
      Video > UI, or with chat /agfep.
    - Extra info includes workstation smelting and fuel, storage slots
      and owner, vehicle seats, turret and drone status, trap targets,
      power draw, loot refresh day, and crop growth stage.

  - Ongoing updates:
    - As AGF updates existing mods or releases more mods, this mod will
      likely receive additional updates.

  - Non-AGF support:
    - Doom Survival: when Dan's Doom HUD is installed, adds the Doom
      face icon and keeps the Doom HUD health, armor, food, water, and
      belt window up in vehicles and after death.
    - Dishong Tower Challenge: shows the player's floor level, day or
      night, and similar HUDPlus-style info.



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

v6.0.0
    - Set up for 7d2d version 3.5.
    - Added per-player UI options in Options > Video > UI.
    - Added Inventory View settings for the HUDPlus backpack.
    - Expanded enhancements for HUDPlus, ScreamerAlert, Visual Entity
      Tracker, Lockable Stations, and Sorting Cart.
    - Significant amount of fixes and upgrades.

------------------------------------------------------------------------

v5.1.1
    - Sorting Cart button takes like-items off the backpack immediately
      on a dedicated client so the bag matches the sort.

------------------------------------------------------------------------

v5.1.0
    - Updated Growth Stage detection

------------------------------------------------------------------------

v5.0.1
    - Mod name overhaul.
    - 7d2d version 3.3 blocks should no longer throw errors.

------------------------------------------------------------------------

v5.0.0
    - Added Enhanced Interaction Prompts and toggles.
    - Now enhances new HUDPlus AGF Mods tab that offers buttons for
      toggles.
    - Significant amount of fixes.

------------------------------------------------------------------------

v4.3.4
    - No longer tries to connect to ScreamerAlert mod when it is not
      installed.

------------------------------------------------------------------------

v4.3.3
    - Made a fix for working with screamer alert mod.

------------------------------------------------------------------------

v4.3.2
    - Removed the use of heavy "bindings"
    - Fixed problem that was causing issues with fuel slot 1.

------------------------------------------------------------------------

v4.3.1
    - Fixes to automation and readme generations.

------------------------------------------------------------------------

v4.3.0
    - Overhauled all README files and their management workflow.
    - Updated mod descriptions and details.
    - Images no longer within mod folders due to constraints.
    - Updated a "handshake" for screamer alert admin commands.

------------------------------------------------------------------------

v4.2.0
    - Now allows the use of ItemTypeIconColor in xml.
    - Added further support for compatibilities patch.

------------------------------------------------------------------------

v4.1.1
    - Added enhanced paging header for purple book.

------------------------------------------------------------------------

v4.1.0
    - Added enhanced Screamer Alert features.

------------------------------------------------------------------------

v4.0.1
    - Updated image file.

------------------------------------------------------------------------

v4.0.0
    - Updated for 7d2d version 3.0.

------------------------------------------------------------------------

v3.2.1
    - ReadMe Format Update.

------------------------------------------------------------------------

v3.2.0
    - Name change, plus new features for the HUD like vehicle stats.

------------------------------------------------------------------------

v3.1.1
    - Minor update for use in Doom Survival mod.

------------------------------------------------------------------------

v3.1.0
    - Major performance improvements across the board.

------------------------------------------------------------------------

v3.0.0
    - This ONLY provides a .dll that will enhance other AGF mods if they
      are installed.

------------------------------------------------------------------------

v2.1.0
    - New bindings for Dishong Tower Challenge
    - New bindings.

------------------------------------------------------------------------

v2.0.0
    - Updated for 7d2d version 2.5+.
    - Actual xml changes are within AGF HUDPlus-1Main.
    - This allows a server using my HUD with EAC turned off, can have
      enhanced patch installed locally and WORK.

------------------------------------------------------------------------

v1.0.0
    - Pulled from old Alpha 21 version and updated with newest systems
      for 7d2d version 2+