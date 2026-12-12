# DLC Data Workflow (Human + AI Handoff)

## Purpose
This document defines the current, repeatable process for merging DLC wiki-enriched data into the working ItemTable.

Primary working output:
- _WorkingData/Working_Export-ItemTable.csv

Primary source artifacts:
- _EnhancedData/DLC/DLC Basic Item ID and Names List.txt
- _EnhancedData/DLC/DLC Basic Item ID and Names List.csv
- _EnhancedData/DLC/DLC_Only_WikiEnriched.csv
- _EnhancedData/Workflows/Extract_DLC_WikiEnriched.ps1

---

## Human-Readable Summary

### What we do (action summary)
1. Build/refresh _EnhancedData/DLC/DLC_Only_WikiEnriched.csv from the DLC list via wiki extraction.
2. Detect duplicate DLC IDs and generate a conflict report when non-provenance values disagree.
3. Confirm anomaly handling with the user before any unresolved-conflict merge step.
4. Merge DLC enrichment into _WorkingData/Working_Export-ItemTable.csv using current merge rules.
5. Validate key mapped columns and report counts of appended rows.

### Why some fields are blank
Not all items expose all fields on wiki pages:
- Container size exists only for certain storage/container-like items.
- No-thrall combat stats are mostly present on weapon/armor-like pages, not all decorative or utility items.

---

## Canonical Files and Roles

- _WorkingData/Working_Export-ItemTable.csv
Role: authoritative working ItemTable receiving DLC merge/appends.

- _EnhancedData/DLC/DLC Basic Item ID and Names List.csv
Role: DLC item index (ID, page name, DLC label).

- _EnhancedData/DLC/DLC_Only_WikiEnriched.csv
Role: wiki enrichment dataset with mapped merge fields (Map_* columns).

- _EnhancedData/Workflows/Extract_DLC_WikiEnriched.ps1
Role: canonical extractor for rebuilding DLC_Only_WikiEnriched.

- _EnhancedData/DLC/DLC_DuplicateConflicts_Report.csv
Role: duplicate-ID conflict report requiring user decision when non-provenance values conflict.

---

## Merge Rules (Current)

### ID authority rule (Mandatory)
- Item-table merges must use Physical Asset / Inventory IDs only.
- Knowledge/Feat IDs are not valid ItemTable row IDs and must not be appended/merged into item tables.
- If both IDs are present on wiki for the same display name, keep only the Inventory ID in item-table outputs.

### Name-collision rule (Mandatory)
- If the same display name resolves to multiple IDs, classify each ID as Inventory vs Knowledge before merge.
- If classification cannot be proven from API/page evidence, stop and ask the user before writing.

### Existing rows (same ID already in vanilla export table)
- Skip merge for that ID.
- Vanilla IDs are identified from _EnhancedData/Export-ItemTable.csv.

### Existing rows (same ID already in working table, but not vanilla)
- Allowed to merge for DLC/non-vanilla IDs.
- Default behavior is additive: fill blanks first unless explicit overwrite instruction is provided.

### Missing rows (ID not in working table)
- Append as new rows.
- Populate mapped columns from DLC_Only_WikiEnriched where values exist.

### Category behavior
- Map_GUICategory -> GUICategory.

### ArmorPen format
- Wiki percent values are normalized to decimal fraction format.
- Example: 20.25% -> 0.2025.

### Effects behavior
- Wiki no-thrall Effects are split into FirstModifier..SixthModifier.
- Delimiters: comma, semicolon, slash, plus, and.
- Alias normalization is applied (for example, C -> Cripple, B -> Bleed, S -> Shieldsmash, R -> Sunder).

### Armor-specific rules
- If GUICategory is Armor and Rank is blank, set Rank to Common.
- ArmorType is sourced from wiki Armor Type label and mapped as:
- Light -> 10
- Medium -> 75
- Heavy -> 1000
- EquipLocation mapping for Armor:
- 3 = Head Slot
- 4 = Chest Slot
- 5 = Hands Slot
- 6 = Legs Slot
- 7 = Feet Slot
- Auto-assign EquipLocation only for obvious name matches.
- For non-obvious armor names, stop and confirm with user before assigning slot.

---

## Wiki Extraction Method (Current)

### API
MediaWiki Parse API (Fandom):
- action=parse
- page=<DisplayName with spaces replaced by underscore>
- prop=wikitext|text
- formatversion=2
- format=json

Example slug:
- Arcane Curio Cabinet -> Arcane_Curio_Cabinet

### Fields pulled from wikitext
- name
- uniqueName
- id
- type
- stack
- weight
- dlcPackage
- desc
- building health

### ID classification and precedence
- The parsed `id` value must be classified as Inventory vs Knowledge when duplicate-name ambiguity exists.
- Preferred evidence sources:
- item page sections that explicitly label item/inventory ID and knowledge ID
- Cargo/Special:ViewData table output when available
- merge-time duplicate-name audit report
- Precedence for ItemTable merges: Inventory ID only.

### Fields pulled from rendered HTML (prop=text)
- Container Size (where present)
- No-thrall stats (where present):
- Damage (light/heavy)
- Armor Penetration
- Durability
- Weight
- Effects
- Armor/no-thrall stats (where present):
- Bonus
- Armor
- Heat Resist
- Cold Resist
- Consumable values (where present):
- Thirst quenched
- Hunger/Food
- Expiration/Expires in
- Weapon Class label
- Grade label
- Armor Type label

### Normalization and derivation notes
- Weapon Class is normalized to vanilla style:
- OneHanded Axe / One Handed Axe -> WeaponArcheType OneHanded, WeaponType Axe
- TwoHanded X / Two Handed X -> WeaponArcheType TwoHanded, WeaponType by family (Sword, Mace2H, Spear2H, etc.)
- Armor penetration is normalized to decimal fraction format.
- Effects are split and mapped to FirstModifier..SixthModifier.
- Map_Rank is derived, not directly scraped as a wiki column:
- Primary source: normalized Grade label from wiki page (WikiGrade).
- Fallback: Epic inferred from DisplayName text when appropriate.

---

## Column Mapping Reference

From DLC_Only_WikiEnriched -> Working_Export-ItemTable:

- Map_GUICategory -> GUICategory
- Map_Rank -> Rank
- Map_MaxStackSize -> MaxStackSize
- Map_EncumbranceWeight -> EncumbranceWeight
- Map_BuildingMaxHealth -> BuildingMaxHealth
- Map_ItemContainerSize -> ItemContainerSize
- Map_WeaponType -> WeaponType
- Map_WeaponArcheType -> WeaponArcheType
- Map_DamageHealthLight_OnHit -> DamageHealthLight_OnHit
- Map_DamageHealthHeavy_OnHit -> DamageHealthHeavy_OnHit
- Map_ArmorPen -> ArmorPen
- Map_MaxDurability -> MaxDurability
- Map_ArmourValue -> ArmourValue
- Map_ArmorType -> ArmorType
- Map_DrinkAmount -> DrinkAmount
- Map_FoodAmount -> FoodAmount
- Map_PerishRate -> PerishRate (validate format before commit)
- Map_FirstModifier..Map_SixthModifier -> FirstModifier..SixthModifier
- WikiDlcPackage -> DLCPackage

Optional (apply only if explicitly requested):
- WikiDesc -> ShortDesc
- WikiName -> Name

---

## Duplicate Merge Logic (After Wiki Pull)

Goal:
- Keep one row per item ID in DLC enrichment output.
- Preserve all known source-DLC provenance.

Standard behavior:
1. Group rows by ID.
2. Keep one merged row per ID.
3. Concatenate DLC provenance as unique values joined by ` | `.
4. If conflicting non-provenance values exist, stop and produce a conflict report.

Mandatory alert behavior:
- If duplicate IDs have non-identical non-provenance fields, stop before final merge.
- Emit report and wait for user decision.
- Report path: _EnhancedData/DLC/DLC_DuplicateConflicts_Report.csv.

Additional mandatory alert behavior:
- If duplicate names map to multiple IDs, produce an ID-type report before merge.
- Report must include: Name, Candidate IDs, ID Type (Inventory/Knowledge), Keep/Drop recommendation.
- Do not auto-merge unresolved name-to-ID-type collisions.

---

## AI Handoff Rules (Mandatory)

1. Conflict policy
- If behavior is not already specified by this workflow, stop and ask user.
- Provide counts before writing:
- appendable IDs
- skipped existing IDs
- duplicate conflict count

2. Safe defaults when unspecified
- Additive-only preferred.
- Do not overwrite populated working-table rows without explicit approval.

3. Before writing
- Confirm source and target paths.
- Confirm skip-existing-ID behavior.
- Confirm formatting expectations (for example, ArmorPen normalization).

4. After writing
- Report:
- rows appended
- rows skipped due to existing ID
- key mapped-column coverage summary

---

## Re-run Checklist

1. Verify source files:
- _EnhancedData/DLC/DLC Basic Item ID and Names List.csv
- _WorkingData/Working_Export-ItemTable.csv

2. Rebuild wiki enrichment:
- script: _EnhancedData/Workflows/Extract_DLC_WikiEnriched.ps1
- output: _EnhancedData/DLC/DLC_Only_WikiEnriched.csv

3. Detect and report duplicate ID conflicts in DLC_Only_WikiEnriched.

3b. Detect and report duplicate names that map to multiple IDs, and classify ID type (Inventory vs Knowledge).

4. Confirm anomaly handling with user when conflicts exist.

4b. Confirm Keep/Drop decisions for name-collision ID sets before merge.

5. Merge into working output:
- target: _WorkingData/Working_Export-ItemTable.csv
- IDs found in _EnhancedData/Export-ItemTable.csv (vanilla): skip
- non-vanilla IDs already in working table: fill mapped blanks
- non-vanilla IDs missing in working table: append

6. Validate key coverage fields:
- GUICategory
- DLCPackage
- Rank
- MaxStackSize
- EncumbranceWeight
- BuildingMaxHealth
- ItemContainerSize
- WeaponType
- WeaponArcheType
- DamageHealthLight_OnHit / DamageHealthHeavy_OnHit
- ArmorPen
- MaxDurability
- ArmourValue
- DrinkAmount
- FoodAmount
- PerishRate (after format validation)
- FirstModifier..SixthModifier

7. Keep a backup copy of the working output before each major rerun.

---

## Notes
- Wiki pages can exist while certain fields are absent; this is normal.
- Not all DLC items are weapons/armor, so no-thrall stat fields are not universally available.
- Container Size is sparse by design and appears mainly on container-like items.

---

## Pause/Resume Contract (Low-Cognitive Mode)

When work must pause, record a short checkpoint before any further edits:
- Current truth rule: Inventory IDs only for item tables.
- Last completed step (for example: workflow update, audit, merge, validation).
- Next single action to run on resume.

On resume:
1. Reconfirm source/target files.
2. Reconfirm Inventory-ID-only rule.
3. Execute one approved step only, then report and stop for confirmation.
