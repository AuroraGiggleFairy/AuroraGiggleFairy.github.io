# ModSync tool — change log

This file is for the **generator and player `.bat`**, not the in-game mod README.

Course we are following: keep the player file simple. Running that `.bat` is how a player repairs the install when they cannot join. Do not add a GitHub auto-update until a server’s packed ModSync and that server’s DLL are guaranteed to match.

---

## 2026-10-16

### Done (game DLL, Version 0.1.5)

- A fail deletes `ModSync-Attempts.txt`. The next shortcut can try again.
- Three joins with the same leftover bytes clear `ModSync-Staging` and try again, instead of locking the player out.
- The fail box lists leftover files and extra mods.

### Done — tool

- Running the player `.bat` again reinstalls the packed ModSync, and clears `ModSync-Attempts.txt` and `ModSync-Staging` when those leftovers are present.
- After the new ModSync folder is in place, other `Mods` folders that are ModSync (name has ModSync, or they have `ModSync.dll`) are deleted.
- `SEND_LOG=on` in `ADMIN-CONFIG.txt` packs Send Log to Admin into the player `.bat` and installs it next to ModSync.
- Running the player `.bat` also deletes leftover join helpers (`ModSync-Apply.bat`, lock/remove/replace files). It does not delete `ModSync-Removed` or `ModSync-Managed.txt`.
- A tool-made copy’s shortcut uses `-UserDataFolder` in that copy’s `UserData` folder. Shared AppData Mods is not used and is not emptied.
- After a download, the restart helper is written in the game folder, not ProgramData. Each attempt uses a new file name so a leftover cannot block the join.
- Double-clicking the `.bat` asks Windows for administrator through cmd. The old PowerShell relaunch failed on this file name and closed.
- Re-running the player `.bat` closes leftover ModSync apply windows and deletes the apply helper folder. The player is not asked to find that folder.
- A tool-made copy is checked against Steam (not deleted). Missing or different game files are copied from Steam. Mods and ModSync leftovers are left alone. If Steam itself is missing Mono/Unity, the player is told to verify 7 Days to Die in Steam, then run the `.bat` again.
- Re-running the player `.bat` copies `0_TFP_Harmony` from Steam when it is missing. Engine verify does not touch Mods, so an old copy can lose Harmony and then ModSync / Send Log fail to start.
- `-UserDataFolder=` is quoted as one token when the path has spaces.

### Planned — tool (do these, keep it simple)
- **Host game version.** `GAME_VERSION=` in `ADMIN-CONFIG.txt`. Do not copy Steam if it is the wrong version. Tell them which beta to set.
- **Update or delete a copy the tool made.** Same `.bat`. Update game files from Steam only when Steam is the required version. Delete only a `ModSync-Managed.txt` folder, with YES and a size warning.

### Later — only if the simple path is not enough

- Host a generated `.bat` (or a small repair stub) on GitHub Releases so players can re-download **this server’s** file. Not one global “latest ModSync” for every server. Client and server ModSync must stay a pair.

### Not doing

- SteamCMD / depot downloads of 7D2D.
- A second player app besides the one `.bat`.
- Asking players to delete `ModSync-Attempts.txt` by hand.
