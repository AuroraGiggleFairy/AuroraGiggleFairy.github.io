using System;
using UnityEngine;

// Repair Tools Plus settings: reads the upgrade cap and other options.
namespace RepairToolsPlus
{
    public enum UpgradeCapTier
    {
        Wood = 1,
        Cobblestone = 2,
        Concrete = 3,
        Steel = 4
    }

    public static class RepairToolsSettings
    {
        const string PrefDamageVision = "AGF.RepairToolsPlus.DamageVision";

        static bool _isDamageVisionActive = true;

        public static bool IsDamageVisionActive
        {
            get { return _isDamageVisionActive; }
            set
            {
                _isDamageVisionActive = value;
                PlayerPrefs.SetInt(PrefDamageVision, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static UpgradeCapTier CurrentCap = UpgradeCapTier.Steel;

        public static void Load()
        {
            _isDamageVisionActive = PlayerPrefs.GetInt(PrefDamageVision, 1) != 0;
        }

        public static UpgradeCapTier GetUpgradeTargetTier(Block block)
        {
            if (block == null) return UpgradeCapTier.Steel;

            string toBlock = block.Properties.GetString(Block.PropUpgradeBlockClass, Block.PropUpgradeBlockToBlock);
            if (string.IsNullOrEmpty(toBlock)) return UpgradeCapTier.Steel;

            if (toBlock.IndexOf("wood", StringComparison.OrdinalIgnoreCase) >= 0)
                return UpgradeCapTier.Wood;
            if (toBlock.IndexOf("cobble", StringComparison.OrdinalIgnoreCase) >= 0)
                return UpgradeCapTier.Cobblestone;
            if (toBlock.IndexOf("concrete", StringComparison.OrdinalIgnoreCase) >= 0)
                return UpgradeCapTier.Concrete;
            if (toBlock.IndexOf("steel", StringComparison.OrdinalIgnoreCase) >= 0)
                return UpgradeCapTier.Steel;

            return UpgradeCapTier.Steel;
        }

        public static bool CanUpgradeToCap(Block block)
        {
            if (block == null) return true;
            string toBlock = block.Properties.GetString(Block.PropUpgradeBlockClass, Block.PropUpgradeBlockToBlock);
            if (string.IsNullOrEmpty(toBlock)) return true;

            return GetUpgradeTargetTier(block) <= CurrentCap;
        }
    }
}
