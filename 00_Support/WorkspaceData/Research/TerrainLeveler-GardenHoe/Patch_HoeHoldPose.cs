using System;
using HarmonyLib;
using UnityEngine;

namespace TerrainLeveler
{
    /// <summary>
    /// Align the hoe to vanilla pickaxe_steelPrefab in RightWeapon space, then apply
    /// XML HoldPos / HoldRot (FP) or HoldRotTP (TP) as extra offsets.
    /// </summary>
    [HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.SetHoldingItemTransform))]
    public static class Patch_HoeHoldPose
    {
        static bool dumpedFpv;
        static bool dumpedTpv;
        static bool pickaxeTried;
        static Quaternion pickaxeMatch = Quaternion.identity;
        static Vector3 pickaxePos = Vector3.zero;

        static void Postfix(EntityAlive __instance)
        {
            if (__instance?.inventory == null)
                return;
            ItemClass item = __instance.inventory.holdingItem;
            if (item == null || !item.HasAnyTags(FastTags<TagGroup.Global>.Parse("terrainLeveler")))
                return;

            Transform root = __instance.inventory.GetHoldingItemTransform();
            if (root == null)
                return;

            EnsurePickaxeMatch();

            bool fpv = __instance.emodel != null && __instance.emodel.IsFPV;
            Vector3 pos = ParseVec3(item.Properties.GetString("HoldPos"), Vector3.zero);
            Vector3 rot = fpv
                ? ParseVec3(item.Properties.GetString("HoldRot"), Vector3.zero)
                : ParseVec3(
                    item.Properties.Contains("HoldRotTP")
                        ? item.Properties.GetString("HoldRotTP")
                        : item.Properties.GetString("HoldRot"),
                    Vector3.zero);
            Vector3 scale = ParseScale(item.Properties.GetString("HoldScale"));

            Transform pivot = root.Find("Pivot");
            if (pivot == null)
                pivot = root;

            Quaternion baked = pivot.Find("Axis") != null
                ? Quaternion.identity
                : Quaternion.Euler(0f, 0f, -90f);

            pivot.localPosition = pickaxePos + pos;
            pivot.localRotation = pickaxeMatch * baked * Quaternion.Euler(rot);
            pivot.localScale = scale;

            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                r.allowOcclusionWhenDynamic = false;

            bool dumped = fpv ? dumpedFpv : dumpedTpv;
            if (!dumped)
            {
                if (fpv) dumpedFpv = true;
                else dumpedTpv = true;
                Debug.Log($"[TerrainLeveler] hoe hold fpv={fpv} parent={root.parent?.name} localEuler={root.localEulerAngles} worldEuler={root.eulerAngles} pivotEuler={pivot.localEulerAngles} pickaxeMatch={pickaxeMatch.eulerAngles} pickaxePos={pickaxePos}");
            }
        }

        static void EnsurePickaxeMatch()
        {
            if (pickaxeTried)
                return;
            pickaxeTried = true;
            try
            {
                GameObject pickaxe = DataLoader.LoadAsset<GameObject>("@:Other/Items/Tools/pickaxe_steelPrefab.prefab");
                if (pickaxe == null)
                {
                    Debug.LogWarning("[TerrainLeveler] pickaxe_steelPrefab failed to load");
                    return;
                }

                MeshFilter mf = pickaxe.GetComponentInChildren<MeshFilter>(true);
                if (mf != null && mf.sharedMesh != null)
                {
                    Bounds b = mf.sharedMesh.bounds;
                    Debug.Log($"[TerrainLeveler] vanilla steel pickaxe '{mf.name}' pos={mf.transform.localPosition} euler={mf.transform.localEulerAngles} meshC={b.center} meshE={b.extents}");
                }

                // Original hoe meshes are already +Y, same as TFP tool shafts.
                pickaxeMatch = Quaternion.identity;
                pickaxePos = Vector3.zero;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TerrainLeveler] pickaxe match: " + ex);
            }
        }

        static Vector3 ParseScale(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return Vector3.one;
            if (raw.IndexOf(',') < 0)
            {
                float f = StringParsers.ParseFloat(raw);
                if (f <= 0f)
                    f = 1f;
                return new Vector3(f, f, f);
            }
            Vector3 v = StringParsers.ParseVector3(raw);
            if (v == Vector3.zero)
                return Vector3.one;
            return v;
        }

        static Vector3 ParseVec3(string raw, Vector3 fallback)
        {
            if (string.IsNullOrEmpty(raw))
                return fallback;
            return StringParsers.ParseVector3(raw);
        }
    }
}
