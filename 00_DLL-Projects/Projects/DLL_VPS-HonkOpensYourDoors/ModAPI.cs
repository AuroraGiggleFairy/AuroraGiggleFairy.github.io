using System;
using HarmonyLib;
using UnityEngine;

// Honk Opens Your Doors entry point: applies the Harmony patches when the game starts.
namespace HonkOpensYourDoors
{
	public class ModAPI : IModApi
	{
		public void InitMod(Mod _modInstance)
		{
			try
			{
				new Harmony("com.agfprojects.honkopensyourdoors").PatchAll();
				Debug.Log("[HonkOpensYourDoors] Harmony patches registered.");
			}
			catch (Exception ex)
			{
				Debug.LogError("[HonkOpensYourDoors] Patch registration failed: " + ex);
			}
		}
	}
}
