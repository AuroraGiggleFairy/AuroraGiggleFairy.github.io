AGF_SmallVault - Dev Kit GUI steps (written 2026-11-19)

Placed in UE4\Content\Mods\AGF_SmallVault: modinfo.json (from Workshop pak, devkit 1002), Preview.png,
Local\BP_PL_Chest_Vault_small.uasset (May 2026 old-Dev-Kit editor backup, 08:18),
Local\ModControllerSmallVault.uasset (May 2026 old-Dev-Kit editor backup, 09:56), Local\CookInfo.ini.

1. Restart the Dev Kit, select AGF_SmallVault as the active mod.
2. Open BP_PL_Chest_Vault_small. If it fails to load/compile (it is an old UE4-format file),
   instead right-click /Game/Systems/Building/Placeables/BP_PL_Chest_Vault > Duplicate into the mod folder,
   name it BP_PL_Chest_Vault_Small, scale the vault mesh to fit 2x2, compile, save.
3. Import the CSVs from C:\GitHub\Conan\AGF_SmallVault (Content Browser > Import, choose DataTable):
   AGF_FeatTable_SmallVault.csv      -> row struct FeatTableRow       -> name AGF_FeatTable_SmallVault
   AGF_FeatTreeTable_SmallVault.csv  -> row struct FeatTreeStructure  -> name AGF_FeatTreeTable_SmallVault2 (name the old controller expects)
   AGF_ItemTable_SmallVault.csv      -> row struct ItemTableRow       -> name AGF_ItemTable_SmallVault
   AGF_RecipesTable_SmallVault.csv   -> row struct RecipeTableRow     -> name AGF_RecipesTable_SmallVault
   Check import warnings for missing/renamed columns (Enhanced schema).
4. Open ModControllerSmallVault. Confirm its merges point at the four tables above into
   FeatTable, FeatTreeTable, ItemTable, RecipesTable. If it fails to load, make a new ModController
   blueprint (or copy the BP_AGFMerge pattern from AGF_BraggingRightsLevels) with those four merges.
5. Save all. Bump version (currently 1.0.1 = same as Workshop) before any upload.