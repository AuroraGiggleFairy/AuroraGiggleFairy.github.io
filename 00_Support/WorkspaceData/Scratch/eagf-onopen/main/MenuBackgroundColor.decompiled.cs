using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

public static class MenuBackgroundColor
{
	public const string PrefKey = "AGF.EnhancedAGF.MenuBackgroundColor";

	public const string OpacityPrefKey = "AGF.EnhancedAGF.MenuBackgroundOpacity";

	public const int None = 0;

	public const int Count = 10;

	public const int DefaultIndex = 2;

	public const int OpacityCount = 4;

	private static readonly Color EdgeBlack = new Color(0f, 0f, 0f, 1f);

	private static readonly Color32[] Palette = (Color32[])(object)new Color32[10]
	{
		new Color32((byte)0, (byte)0, (byte)0, (byte)0),
		new Color32((byte)97, (byte)63, (byte)63, byte.MaxValue),
		new Color32((byte)62, (byte)76, (byte)50, byte.MaxValue),
		new Color32((byte)50, (byte)77, (byte)71, byte.MaxValue),
		new Color32((byte)60, (byte)72, (byte)91, byte.MaxValue),
		new Color32((byte)82, (byte)64, (byte)98, byte.MaxValue),
		new Color32((byte)36, (byte)36, (byte)36, byte.MaxValue),
		new Color32((byte)98, (byte)60, (byte)80, byte.MaxValue),
		new Color32((byte)94, (byte)66, (byte)50, byte.MaxValue),
		new Color32((byte)50, (byte)76, (byte)84, byte.MaxValue)
	};

	public static int Current
	{
		get
		{
			int num = PlayerPrefs.GetInt("AGF.EnhancedAGF.MenuBackgroundColor", 2);
			if (num < 0 || num >= 10)
			{
				return 2;
			}
			return num;
		}
	}

	public static int Opacity
	{
		get
		{
			int num = PlayerPrefs.GetInt("AGF.EnhancedAGF.MenuBackgroundOpacity", 0);
			if (num < 0 || num >= 4)
			{
				return 0;
			}
			return num;
		}
	}

	public static void SetOpacity(int index)
	{
		if (index >= 0 && index < 4)
		{
			PlayerPrefs.SetInt("AGF.EnhancedAGF.MenuBackgroundOpacity", index);
			PlayerPrefs.Save();
			ApplyToLoadedUi();
		}
	}

	public static void Set(int index)
	{
		if (index >= 0 && index < 10)
		{
			PlayerPrefs.SetInt("AGF.EnhancedAGF.MenuBackgroundColor", index);
			PlayerPrefs.Save();
			ApplyToLoadedUi();
		}
	}

	public static void Install(Harmony harmony)
	{
		//IL_0046: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Expected O, but got Unknown
		try
		{
			MethodInfo method = typeof(XUiController).GetMethod("OnOpen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			if (method == null)
			{
				Logging.Error("Menu background color could not hook window open.");
			}
			else
			{
				harmony.Patch((MethodBase)method, (HarmonyMethod)null, new HarmonyMethod(typeof(MenuBackgroundColor), "OnWindowOpen", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
		}
		catch (Exception ex)
		{
			Logging.Error("Menu background color hook failed: " + ex.Message);
		}
	}

	public static void OnWindowOpen(XUiController __instance)
	{
		PaintIfCard(__instance);
	}

	public static void ApplyToLoadedUi()
	{
		//IL_0081: Unknown result type (might be due to invalid IL or missing references)
		//IL_0086: Unknown result type (might be due to invalid IL or missing references)
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		//IL_008b: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ac: Unknown result type (might be due to invalid IL or missing references)
		EntityPlayerLocal val = (((Object)(object)GameManager.Instance != (Object)null && GameManager.Instance.World != null) ? ((WorldBase)GameManager.Instance.World).GetPrimaryPlayer() : null);
		XUi val2 = (((Object)(object)val != (Object)null && (Object)(object)val.playerUI != (Object)null) ? val.playerUI.xui : null);
		if ((Object)(object)val2 == (Object)null || val2.WindowGroups == null)
		{
			return;
		}
		bool flag = Current != 0;
		Color color = (flag ? Color32.op_Implicit(Palette[Current]) : Color.clear);
		for (int i = 0; i < val2.WindowGroups.Count; i++)
		{
			XUiWindowGroup val3 = val2.WindowGroups[i];
			if (val3 != null)
			{
				PaintTree(val3.Controller, flag, color);
			}
		}
	}

	private static void PaintIfCard(XUiController controller)
	{
		//IL_0041: Unknown result type (might be due to invalid IL or missing references)
		//IL_0071: Unknown result type (might be due to invalid IL or missing references)
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		object obj;
		if (controller == null)
		{
			obj = null;
		}
		else
		{
			XUiView viewComponent = controller.ViewComponent;
			obj = ((viewComponent is XUiV_Sprite) ? viewComponent : null);
		}
		XUiV_Sprite val = (XUiV_Sprite)obj;
		if (val == null)
		{
			return;
		}
		bool num = IsColorCard(((XUiView)val).ID);
		bool flag = IsEdge(((XUiView)val).ID);
		if (!num && !flag)
		{
			return;
		}
		bool flag2 = Current != 0;
		if (flag)
		{
			PaintPlate(val, flag2, EdgeBlack, GameOpacity(controller));
		}
		else if (!flag2)
		{
			if (((XUiView)val).IsVisible)
			{
				((XUiView)val).IsVisible = false;
			}
		}
		else
		{
			PaintPlate(val, show: true, Color32.op_Implicit(Palette[Current]), GameOpacity(controller));
		}
	}

	private static void PaintTree(XUiController node, bool show, Color color)
	{
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_007f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0059: Unknown result type (might be due to invalid IL or missing references)
		if (node == null)
		{
			return;
		}
		XUiView viewComponent = node.ViewComponent;
		XUiV_Sprite val = (XUiV_Sprite)(object)((viewComponent is XUiV_Sprite) ? viewComponent : null);
		if (val != null)
		{
			bool flag = IsColorCard(((XUiView)val).ID);
			if (IsEdge(((XUiView)val).ID))
			{
				PaintPlate(val, show, EdgeBlack, GameOpacity(node));
			}
			else if (flag)
			{
				if (!show)
				{
					if (((XUiView)val).IsVisible)
					{
						((XUiView)val).IsVisible = false;
					}
				}
				else
				{
					PaintPlate(val, show: true, color, GameOpacity(node));
				}
			}
		}
		if (node.Children != null)
		{
			for (int i = 0; i < node.Children.Count; i++)
			{
				PaintTree(node.Children[i], show, color);
			}
		}
	}

	private static float GameOpacity(XUiController node)
	{
		XUi val = node?.xui;
		if ((Object)(object)val == (Object)null)
		{
			return 1f;
		}
		return Mathf.Clamp01(val.BackgroundGlobalOpacity);
	}

	private static void PaintPlate(XUiV_Sprite sprite, bool show, Color rgb, float gameOpacity)
	{
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_006a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0073: Unknown result type (might be due to invalid IL or missing references)
		if (((XUiView)sprite).IsVisible != show)
		{
			((XUiView)sprite).IsVisible = show;
		}
		if (show)
		{
			Color val = rgb;
			float num = 1f;
			int opacity = Opacity;
			if (opacity >= 3)
			{
				val.a = 1f;
				num = 0f;
			}
			else if (opacity > 0)
			{
				float num2 = (float)opacity / 3f;
				val.a = Mathf.Lerp(gameOpacity, 1f, num2);
				num = 0f;
			}
			bool flag = false;
			if (sprite.Color != val)
			{
				sprite.Color = val;
				flag = true;
			}
			if (((XUiV_ImageBased)sprite).GlobalOpacityModifier != num)
			{
				((XUiV_ImageBased)sprite).GlobalOpacityModifier = num;
				flag = true;
			}
			if (flag)
			{
				((XUiView)sprite).SetDirty();
			}
		}
	}

	private static bool IsColorCard(string id)
	{
		if (!string.Equals(id, "columnCard", StringComparison.Ordinal))
		{
			return string.Equals(id, "columnCardAuto", StringComparison.Ordinal);
		}
		return true;
	}

	private static bool IsEdge(string id)
	{
		return string.Equals(id, "columnCardEdge", StringComparison.Ordinal);
	}
}
