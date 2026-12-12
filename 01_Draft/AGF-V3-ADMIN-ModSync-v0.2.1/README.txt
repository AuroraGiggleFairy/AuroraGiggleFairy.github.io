========================================================================
                              AGF-MODSYNC                               
========================================================================

NOTE: AGF Mod Guide and Changelog are further below.


------------------------------------------------------------------------
MOD SCOPE
------------------------------------------------------------------------

  - Mod Version: 0.2.1
  - 7d2d Version: 3.4
  - Website: https://auroragigglefairy.github.io/
  - Languages Supported: All 13 game-supported languages.
  - Mod Type: Server/Client-Side (EAC Off)
    - EAC off required.
    - Host and all joining players must install it.
    - Also works in singleplayer.
  - Safe to install on existing game: Yes (Safe)
  - Safe to remove from existing game: No (Dangerous)
  - Dependencies:
    - MOD 1: 0_TFP_Harmony (built-in game mod)
      - To check, explore Installed Files and confirm Mods/0_TFP_Harmony
        exists.
      - To restore, use Steam Verify: Right click 7 Days to Die ->
        Properties -> Installed Files -> Verify integrity of game files.


------------------------------------------------------------------------
FEATURES
------------------------------------------------------------------------

  - Add feature descriptions here.


------------------------------------------------------------------------
OTHER DETAILS
------------------------------------------------------------------------

- Add other details here.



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

v0.2.1
    - An admin can list files or folders for ModSync to ignore. Each
      path starts with Mods/. A change to a listed path does not stop a
      player from joining.

------------------------------------------------------------------------

v0.2.0
    - Added support for Linux, SteamOS, and macOS. A copy made for the
      server updates from Steam when Steam is already the server
      version. Windows keeps the same result.

------------------------------------------------------------------------

v0.1.10
    - A join where the game version does not match updates ModSync
      first, then starts again. A copy made for the server is updated
      from Steam when Steam is already that version. Otherwise the
      player is told which version to set and to join again.

------------------------------------------------------------------------

v0.1.9
    - An older ModSync folder is replaced on join. Folders the server
      does not run are removed after that.

------------------------------------------------------------------------

v0.1.8
    - A join that only needed small files no longer stops at 0 B
      downloaded. Those files are sent in smaller batches so the game
      can accept them before login.

------------------------------------------------------------------------

v0.1.7
    - The restart helper after a download is written in the game folder,
      not ProgramData.

------------------------------------------------------------------------

v0.1.6
    - Apply files are written under ProgramData, not next to the game
      exe.

------------------------------------------------------------------------

v0.1.5
    - A failed join no longer locks the next one. The leftover files are
      named, and the shortcut can try again.

------------------------------------------------------------------------

v0.1.4
    - Mod name overhaul.

------------------------------------------------------------------------

v0.1.3
    - TFP_CommandExtensions and Xample_MarkersMod are left out of the
      client sync.
    - A client keeps its own copies of those two mods.

------------------------------------------------------------------------

v0.1.2
    - A newer ModSync on the server updates this copy, then the game
      logs in again and checks the rest of the mods.
    - A ModSync that cannot update itself is stopped. The player sees
      Mod sync failed and is not joined.

------------------------------------------------------------------------

v0.1.1
    - A downloaded file is kept only when its contents match the server.
      The right size is not enough.
    - A file that changed after the server started is not sent. Restart
      the server, then log in again.

------------------------------------------------------------------------

v0.1.0
    - The server shortcut is the only way the game joins that server.
      Starting the exe itself is a normal load.
    - Each join saves removed and replaced files in ModSync-Removed, in
      a folder named with the date and time, on the same path they had.
    - A join matches the server without ModSync-Managed.txt. Harmony and
      this mod are left in place.
    - A join no longer copies mods back out of Mods - Backup.
    - If a file is open in another program, the update stops, names the
      file, and changes nothing. Close it and log in again. That login
      starts over.
    - A setup with a download link compares the pack before copying it.
      Files it would replace, and anything not in the pack, are saved in
      ModSync-Removed first.
    - Setup no longer moves mods into Mods - Backup in the game folder.
    - ModSync-Managed.txt is only used by the setup file, so a later
      setup does not ask again.
    - Mods in the AppData Mods folder are moved into Mods - Backup
      beside that folder, with their contents kept. That folder is
      shared by installs that use the default user data path.

------------------------------------------------------------------------

v0.0.1
    - Initial creation of this mod.