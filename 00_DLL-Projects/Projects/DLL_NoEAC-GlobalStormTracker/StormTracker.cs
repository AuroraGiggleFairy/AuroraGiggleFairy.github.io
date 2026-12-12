using System;
using HarmonyLib;
using UnityEngine;

// Global Storm Tracker component that lives on the game object to track storms.
namespace StormTracker
{
    public class StormTracker : MonoBehaviour
    {
        void Start()
        {
            Debug.Log("[StormTracker] Mod loaded.");
        }
    }
}
