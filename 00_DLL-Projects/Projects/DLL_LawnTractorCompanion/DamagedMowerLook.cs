using System;
using HarmonyLib;
using UnityEngine;

// The body mesh has no collider, so the crosshair reads the road through the paint.
// One solid box on the root matches the paint and stays on the look ray. Walking keeps the old colliders.
[HarmonyPatch(typeof(Block), "OnBlockEntityTransformAfterActivated")]
internal static class DamagedMowerLook
{
	[HarmonyPostfix]
	private static void Postfix(BlockEntityData _ebcd)
	{
		if (_ebcd == null || _ebcd.transform == null)
			return;
		GameObject obj = _ebcd.transform.gameObject;
		if (!TryGetLookBox(obj.name, out Vector3 center, out Vector3 size))
			return;
		BoxCollider look = obj.GetComponent<BoxCollider>();
		if (look == null)
			look = obj.AddComponent<BoxCollider>();
		look.center = center;
		look.size = size;
		look.isTrigger = false;
		look.enabled = true;
		obj.tag = "T_Block";
		obj.layer = 0;
	}

	private static bool TryGetLookBox(string name, out Vector3 center, out Vector3 size)
	{
		center = Vector3.zero;
		size = Vector3.zero;
		if (name.IndexOf("LawnMowerDamaged0", StringComparison.Ordinal) >= 0)
		{
			center = new Vector3(0f, 0.635f, -0.288f);
			size = new Vector3(1.19f, 1.16f, 2.81f);
			return true;
		}
		if (name.IndexOf("LawnMowerDamaged1", StringComparison.Ordinal) >= 0)
		{
			center = new Vector3(0f, 0.635f, 0.085f);
			size = new Vector3(1.19f, 1.16f, 2.06f);
			return true;
		}
		if (name.IndexOf("LawnMowerDamaged2", StringComparison.Ordinal) >= 0)
		{
			center = new Vector3(0f, 0.603f, -0.025f);
			size = new Vector3(1.19f, 1.16f, 1.85f);
			return true;
		}
		return false;
	}
}
