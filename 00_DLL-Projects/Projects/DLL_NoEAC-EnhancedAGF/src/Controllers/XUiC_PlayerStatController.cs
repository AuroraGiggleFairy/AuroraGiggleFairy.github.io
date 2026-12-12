/*Copyright 2021 Christopher Beda

Licensed under the Apache License, Version 2.0 (the "License");
you may not use this file except in compliance with the License.
You may obtain a copy of the License at

   http://www.apache.org/licenses/LICENSE-2.0

Unless required by applicable law or agreed to in writing, software
distributed under the License is distributed on an "AS IS" BASIS,
WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
See the License for the specific language governing permissions and
limitations under the License.*/

using StatControllers;
using System.Collections.Generic;
using System;
using UnityEngine;

public class XUiC_PlayerStats : XUiController
{
    // ...existing code...

    public XUiC_PlayerStats()
    {
    }

    private string TAG = typeof(XUiC_PlayerStats).ToString();
    private const float ChangePollIntervalSeconds = 0.15f;
    private static readonly HashSet<string> FalseWhenNoPlayerBindings = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "PlayerIsDay",
        "PlayerIsNight",
        "PlayerCurrentAmmoVisible",
        "HeldItemClusterVisible",
        "HeldItemSpareVisible",
        "HeldItemAltAmmoVisible",
        "HeldItemAltAmmo1Visible",
        "HeldItemAltAmmo2Visible",
        "HeldItemAltAmmo3Visible",
        "HeldItemAltAmmo4Visible",
        "HeldItemAltAmmo5Visible",
        "HeldItemLoadedVisible",
        "HeldItemDamageVisible",
        "HeldItemAltAmmo1Selected",
        "HeldItemAltAmmo2Selected",
        "HeldItemAltAmmo3Selected",
        "HeldItemAltAmmo4Selected",
        "HeldItemAltAmmo5Selected"
    };
    public bool isDirty;
    private float nextChangePollTime;
    private EntityPlayer localPlayer;
    private List<Binding> activeBindings = new List<Binding>();
    private Dictionary<string, Binding> activeBindingLookup = new Dictionary<string, Binding>(StringComparer.OrdinalIgnoreCase);
    private Dictionary<Binding, string> bindingsLastValue = new Dictionary<Binding, string>();
// ...existing code...
    public override void Init()
	{
		base.Init();
		this.isDirty = true;
	}

    /// <summary>
    /// Determines if the values have changed related to the bindings for this controller. If the values<br/>
    /// have changed or if the UI is dirty, it will give a call to get the new values for each binding.
    /// </summary>
	public override void Update(float _dt)
	{
		base.Update(_dt);
		if (localPlayer == null && XUi.IsGameRunning())
		{
			localPlayer = base.xui.playerUI.entityPlayer;
		}

        float now = Time.realtimeSinceStartup;
        bool shouldRefresh = isDirty;
        if (!shouldRefresh && now >= nextChangePollTime)
        {
            shouldRefresh = HasChanged();
            nextChangePollTime = now + ChangePollIntervalSeconds;
        }

        if (shouldRefresh)
		{
            if (localPlayer == null)
			{
				return;
			}
            base.RefreshBindings();
            isDirty = false;

            if (nextChangePollTime < now)
            {
                nextChangePollTime = now + ChangePollIntervalSeconds;
            }
		}
	}

    public override void OnOpen()
    {
        base.OnOpen();
        isDirty = true;
        nextChangePollTime = 0f;
    }

    public override void OnClose()
    {
        base.OnClose();
        localPlayer = null;
        AmmoBindingUtil.ResetCache();
    }

    /// <summary>
    /// Gets the value related to the BindingName.
    /// </summary>
    /// <param name="value">The returned string that contains the value to be used in the xml for the binding</param>
    /// <param name="bindingName">The bindingName in the xml</param>
    /// <returns><see langword="true"/> if the value has been found or has a <see cref="BindingType">, otherwise <see langword="false"/></returns>
    public override bool GetBindingValueInternal(ref string value, string bindingName)
    {
        if (bindingName != null)
        {
            if (localPlayer != null)
            {
                value = GetBindingValue(bindingName);
            }
            else
            {
                if (FalseWhenNoPlayerBindings.Contains(bindingName))
                {
                    value = "false";
                }
                else if (string.Equals(bindingName, "HeldItemIconColor", StringComparison.OrdinalIgnoreCase) || string.Equals(bindingName, "HeldItemDurabilityColor", StringComparison.OrdinalIgnoreCase))
                {
                    value = "255,255,255,255";
                }
                else if (HeldItemClusterUtil.IsSpriteBinding(bindingName))
                {
                    value = "ui_game_symbol_hammer";
                }
                else
                {
                    value = "0";
                }
            }

            //Checks to see if value is empty or null. If it is, it will check to see if there is a supported Binding
            //for the bindingName, it will return false if no BindingType is found.
            if (string.IsNullOrEmpty(value))
            {
                return StatControllers.Bindings.SupportsBinding(bindingName);
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// Determines if any of the active <see cref="BindingType"> has their binding value updated.
    /// </summary>
    /// <returns><see langword="true"/> if any binding value has been updated</returns>
    private bool HasChanged()
    {
        foreach(Binding stat in activeBindings)
        {
            if (!bindingsLastValue.TryGetValue(stat, out string lastValue))
            {
                lastValue = string.Empty;
            }

            if (stat.HasValueChanged(localPlayer, ref lastValue)) 
            {
                bindingsLastValue[stat] = lastValue;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Searches the activeBindings for the corresponding <see cref="BindingType"/>. If the <see cref="BindingType"/> is not found <br/>
    /// in the activeBindings, searches the Supported <see cref="BindingType">BindingTypes</see> by looking up the bindingName.
    /// <para>
    /// If a <see cref="BindingType"/> has been found, it will fetch the current binding value
    /// </para>
    /// </summary>
    /// <param name="bindingName">the bindingName in the xml and the name of the <see cref="BindingType"/></param>
    /// <returns>The value for the binding</returns>
    private string GetBindingValue(string bindingName)
    {
        if (string.IsNullOrEmpty(bindingName))
        {
            return "";
        }

        if (activeBindingLookup.TryGetValue(bindingName, out Binding stat))
        {
            return stat.GetCurrentValue(localPlayer);
        }

        if (stat == null)
        {
            stat = StatControllers.Bindings.GetBinding(bindingName);
            if (stat == null)
            {
                return "";
            }

            activeBindings.Add(stat);
            activeBindingLookup[bindingName] = stat;
            if (!activeBindingLookup.ContainsKey(stat.Name))
            {
                activeBindingLookup[stat.Name] = stat;
            }

            if (!bindingsLastValue.ContainsKey(stat))
            {
                bindingsLastValue.Add(stat, "");
            }

            Logging.Inform(TAG, "Adding binding with bindingName = " + bindingName);
        }

        return stat.GetCurrentValue(localPlayer);
    }
}

