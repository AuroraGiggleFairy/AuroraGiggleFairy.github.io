using System;
using System.Collections.Generic;
using Audio;
using UnityEngine;

public class VPMower : VehiclePart
{
	public bool IsOn;

	private float LastBlade;

	private float LastPlant;

	private float BladeInterval = 1f / 30f;

	private float PlantInterval = 0.125f;

	private float FuelUsePerSecond = 0.01f;

	private Vector2i Area = Vector2i.one;

	private Vector2i Reach = new Vector2i(-1, 2);

	private Handle loop;

	private float LoopFadeIn;

	private float LoopFaded;

	private int ClickCount = -1;

	public float DamageModifier = 1f;

	private float LastLightState;

	private Color ColorBrakeLight = new Color(0.89f, 0.09f, 0.03f, 1f);

	private Color ColorMowerOn = new Color(0.09f, 0.89f, 0.03f, 1f);

	private float LastBrakes;

	private static Vector3 particleOffset;

	private bool DoReseed;

	private bool ProtectGrowingPlants;

	private readonly List<Material> Materials = new List<Material>();

	private readonly HashSet<string> HarvestTags = new HashSet<string>();

	private readonly HashSet<string> HarvestTools = new HashSet<string>();

	private HashSet<string> OldShownModPhysics = new HashSet<string>();

	private HashSet<string> NewShownModPhysics = new HashSet<string>();

	private HashSet<string> OldShownModTransforms = new HashSet<string>();

	private HashSet<string> NewShownModTransforms = new HashSet<string>();

	private static readonly HarmonyFieldProxy<float> WheelBrakes;

	public override void InitPrefabConnections()
	{
		((VehiclePart)this).InitPrefabConnections();
	}

	public override void SetProperties(DynamicProperties properties)
	{
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Unknown result type (might be due to invalid IL or missing references)
		((VehiclePart)this).SetProperties(properties);
		if (properties.Contains("area"))
		{
			Area = StringParsers.ParseVector2i(properties.GetString("area"), ',');
		}
		if (properties.Contains("reach"))
		{
			Reach = StringParsers.ParseVector2i(properties.GetString("reach"), ',');
		}
		properties.ParseFloat("blade_interval", ref BladeInterval);
		properties.ParseFloat("plant_interval", ref PlantInterval);
		properties.ParseFloat("fuel_per_second", ref FuelUsePerSecond);
	}

	private static string[] SplitAndTrim(string str, char delim)
	{
		string[] array = str.Split(new char[1] { delim }, StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = array[i].Trim();
		}
		return array;
	}

	public void UpdateModifications(ItemValue[] modifications)
	{
		//IL_00bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0290: Unknown result type (might be due to invalid IL or missing references)
		//IL_029b: Expected O, but got Unknown
		//IL_02b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bf: Expected O, but got Unknown
		Materials.Clear();
		HarvestTags.Clear();
		HarvestTools.Clear();
		NewShownModPhysics.Clear();
		NewShownModTransforms.Clear();
		if (base.vehicle == null)
		{
			return;
		}
		Transform meshTransform = base.vehicle.GetMeshTransform();
		Renderer[] array = (((Object)(object)meshTransform != (Object)null) ? ((Component)meshTransform).GetComponentsInChildren<Renderer>(true) : null);
		foreach (Renderer val in array)
		{
			if (!Materials.Contains(val.material))
			{
				Materials.Add(val.material);
			}
		}
		foreach (Material material in Materials)
		{
			material.SetVector("_BrakeColor", Color.op_Implicit(Color.black));
		}
		string value = null;
		string value2 = null;
		string value3 = null;
		string value4 = null;
		foreach (ItemValue val2 in modifications)
		{
			DynamicProperties val3 = ((val2 != null) ? val2.ItemClass : null)?.Properties;
			Dictionary<string, string> dictionary = val3?.Values;
			if (dictionary == null)
			{
				continue;
			}
			val3.ParseFloat("DamageModifier", ref DamageModifier);
			if (dictionary.TryGetValue("MowerHarvestTags", out value))
			{
				string[] array2 = SplitAndTrim(value, ',');
				foreach (string item in array2)
				{
					HarvestTags.Add(item);
				}
			}
			if (dictionary.TryGetValue("MowerHarvestTools", out value2))
			{
				string[] array2 = SplitAndTrim(value2, ',');
				foreach (string item2 in array2)
				{
					HarvestTools.Add(item2);
				}
			}
			if (dictionary.TryGetValue("EnablePhysics", out value3))
			{
				string[] array2 = SplitAndTrim(value3, ',');
				foreach (string item3 in array2)
				{
					NewShownModPhysics.Add(item3);
				}
			}
			if (dictionary.TryGetValue("ShowTransforms", out value4))
			{
				string[] array2 = SplitAndTrim(value4, ',');
				foreach (string item4 in array2)
				{
					NewShownModTransforms.Add(item4);
				}
			}
		}
		if (OldShownModPhysics.Count > 0 || NewShownModPhysics.Count > 0)
		{
			Transform val4 = ((base.vehicle != null && (Object)base.vehicle.entity != (Object)null) ? ((Entity)base.vehicle.entity).PhysicsTransform : null);
			if ((Object)val4 == (Object)null)
			{
				return;
			}
			foreach (string oldShownModPhysic in OldShownModPhysics)
			{
				if (!NewShownModPhysics.Contains(oldShownModPhysic))
				{
					Transform val5 = val4.Find(oldShownModPhysic);
					if ((Object)(object)val5 != (Object)null)
					{
						((Component)val5).gameObject.SetActive(false);
					}
				}
			}
			foreach (string newShownModPhysic in NewShownModPhysics)
			{
				Transform val6 = val4.Find(newShownModPhysic);
				if ((Object)(object)val6 != (Object)null)
				{
					((Component)val6).gameObject.SetActive(true);
				}
			}
			HashSet<string> oldShownModPhysics = OldShownModPhysics;
			HashSet<string> newShownModPhysics = NewShownModPhysics;
			NewShownModPhysics = oldShownModPhysics;
			OldShownModPhysics = newShownModPhysics;
		}
		if (OldShownModTransforms.Count > 0 || NewShownModTransforms.Count > 0)
		{
			Transform meshTransform2 = base.vehicle.GetMeshTransform();
			foreach (string oldShownModTransform in OldShownModTransforms)
			{
				if (!NewShownModTransforms.Contains(oldShownModTransform))
				{
					Transform val7 = meshTransform2.Find(oldShownModTransform);
					if ((Object)(object)val7 != (Object)null)
					{
						((Component)val7).gameObject.SetActive(false);
					}
				}
			}
			foreach (string newShownModTransform in NewShownModTransforms)
			{
				Transform val8 = meshTransform2.Find(newShownModTransform);
				if ((Object)(object)val8 != (Object)null)
				{
					((Component)val8).gameObject.SetActive(true);
				}
			}
			HashSet<string> oldShownModTransforms = OldShownModTransforms;
			HashSet<string> newShownModTransforms = NewShownModTransforms;
			NewShownModTransforms = oldShownModTransforms;
			OldShownModTransforms = newShownModTransforms;
		}
		ProtectGrowingPlants = HarvestTags.Contains("growProtector");
		DoReseed = HarvestTags.Contains("growReseed");
	}

	private void StopMower()
	{
		if (base.vehicle != null)
		{
			if (loop != null && base.vehicle != null)
			{
				loop.Stop(((Entity)base.vehicle.entity).entityId);
				loop = null;
			}
			PlaySound(base.properties.Values["sound_shut_off"]);
		}
	}

	private void StartMower()
	{
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_0087: Expected O, but got Unknown
		if (loop == null && base.vehicle != null && base.vehicle.GetHealth() > 0 && !((double)base.vehicle.GetFuelLevel() <= 0.0))
		{
			PlaySound(base.properties.Values["sound_start"]);
			string text = base.properties.GetString("sound_loop");
			loop = Manager.Play((Entity)base.vehicle.entity, text, 1f, true);
			if (loop != null)
			{
				loop.SetVolume(0f);
				LoopFadeIn = 2f;
				LoopFaded = 0f;
			}
		}
	}

	private void EnableMower(bool enable)
	{
		//IL_0057: Unknown result type (might be due to invalid IL or missing references)
		//IL_0062: Expected O, but got Unknown
		if (base.vehicle == null)
		{
			return;
		}
		if (base.vehicle.GetHealth() <= 0)
		{
			enable = false;
		}
		if ((double)base.vehicle.GetFuelLevel() <= 0.0)
		{
			enable = false;
		}
		if (IsOn == enable)
		{
			return;
		}
		IsOn = enable;
		if (!((Object)(base.vehicle?.entity) == (Object)null) && !((Entity)base.vehicle.entity).isEntityRemote)
		{
			if (enable)
			{
				StartMower();
			}
			else
			{
				StopMower();
			}
		}
	}

	private void PlaySound(string _sound)
	{
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Expected O, but got Unknown
		if (base.vehicle != null && !((Object)base.vehicle.entity == (Object)null) && !((Entity)base.vehicle.entity).isEntityRemote)
		{
			((Entity)base.vehicle.entity).PlayOneShot(_sound, false, false, false, (AnimationEvent)null, 1f);
		}
	}

	public override void HandleEvent(Event evt, VehiclePart part, float arg)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0002: Invalid comparison between Unknown and I4
		if ((int)evt != 1)
		{
			return;
		}
		if (LastLightState != arg)
		{
			LastLightState = arg;
			if (ClickCount == 3)
			{
				ClickCount = 0;
			}
			else
			{
				ClickCount++;
			}
			EnableMower(ClickCount == 1 || ClickCount == 2);
		}
		ToggleEmission((double)arg != 0.0);
	}

	public override void HandleEvent(Event _event, float _arg)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0002: Invalid comparison between Unknown and I4
		//IL_0004: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Invalid comparison between Unknown and I4
		if ((int)_event != 1)
		{
			if ((int)_event == 3 && IsOn)
			{
				StopMower();
			}
		}
		else if (IsOn)
		{
			StartMower();
		}
	}

	private void ToggleEmission(bool state)
	{
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_002c: Expected O, but got Unknown
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		//IL_009e: Expected O, but got Unknown
		//IL_00cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00db: Unknown result type (might be due to invalid IL or missing references)
		if (base.vehicle == null)
		{
			return;
		}
		if (((VehiclePart)this).IsBroken())
		{
			state = false;
		}
		Transform meshTransform = base.vehicle.GetMeshTransform();
		if ((Object)meshTransform == (Object)null)
		{
			return;
		}
		Renderer[] array = (((Object)(object)meshTransform != (Object)null) ? ((Component)meshTransform).GetComponentsInChildren<Renderer>(true) : null);
		foreach (Renderer val in array)
		{
			if (!Materials.Contains(val.material))
			{
				Materials.Add(val.material);
			}
		}
		foreach (Material material in Materials)
		{
			if (!((Object)material == (Object)null))
			{
				if (state)
				{
					material.EnableKeyword("EMISSION_ON");
				}
				else
				{
					material.DisableKeyword("EMISSION_ON");
				}
				Color val2 = (IsOn ? ColorMowerOn : Color.black);
				material.SetColor("_MowerOnColor", val2);
			}
		}
	}

	public override void Update(float dt)
	{
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0065: Expected O, but got Unknown
		//IL_006e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		//IL_0176: Unknown result type (might be due to invalid IL or missing references)
		//IL_017c: Expected O, but got Unknown
		//IL_01bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_019d: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b4: Expected O, but got Unknown
		//IL_0495: Unknown result type (might be due to invalid IL or missing references)
		//IL_0472: Unknown result type (might be due to invalid IL or missing references)
		//IL_044f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0247: Unknown result type (might be due to invalid IL or missing references)
		//IL_0248: Unknown result type (might be due to invalid IL or missing references)
		//IL_024a: Unknown result type (might be due to invalid IL or missing references)
		//IL_024f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0254: Unknown result type (might be due to invalid IL or missing references)
		//IL_0257: Unknown result type (might be due to invalid IL or missing references)
		//IL_0263: Unknown result type (might be due to invalid IL or missing references)
		//IL_0268: Unknown result type (might be due to invalid IL or missing references)
		//IL_0344: Unknown result type (might be due to invalid IL or missing references)
		//IL_0345: Unknown result type (might be due to invalid IL or missing references)
		//IL_0347: Unknown result type (might be due to invalid IL or missing references)
		//IL_034c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0351: Unknown result type (might be due to invalid IL or missing references)
		//IL_0353: Unknown result type (might be due to invalid IL or missing references)
		//IL_035d: Expected O, but got Unknown
		//IL_0364: Unknown result type (might be due to invalid IL or missing references)
		//IL_032d: Unknown result type (might be due to invalid IL or missing references)
		//IL_029f: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_033b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0340: Unknown result type (might be due to invalid IL or missing references)
		//IL_02be: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ca: Unknown result type (might be due to invalid IL or missing references)
		//IL_03cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_03d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_03de: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_03f4: Expected O, but got Unknown
		if (base.vehicle == null)
		{
			return;
		}
		float num = WheelBrakes.Get(base.vehicle.entity);
		if (num != LastBrakes)
		{
			Color val = ColorBrakeLight * num * 0.5f;
			foreach (Material material in Materials)
			{
				if (!((Object)material == (Object)null))
				{
					material.SetVector("_BrakeColor", Color.op_Implicit(val));
				}
			}
			LastBrakes = num;
		}
		if (((VehiclePart)this).IsBroken() && IsOn)
		{
			ToggleEmission(IsOn = false);
		}
		if (!IsOn)
		{
			return;
		}
		if (loop != null && LoopFaded < LoopFadeIn)
		{
			LoopFaded += dt;
			if (LoopFaded > LoopFadeIn)
			{
				LoopFaded = LoopFadeIn;
			}
			loop.SetVolume(LoopFaded / LoopFadeIn);
		}
		LastBlade += dt;
		LastPlant += dt;
		if (LastBlade < BladeInterval)
		{
			return;
		}
		LastBlade %= BladeInterval;
		VehiclePart val2 = base.vehicle.FindPart("engine");
		VPEngine val3 = (VPEngine)((val2 is VPEngine) ? val2 : null);
		if (val3 != null && !val3.isRunning)
		{
			return;
		}
		if (FuelUsePerSecond > 0f)
		{
			base.vehicle.FireEvent((Event)3, (VehiclePart)this, FuelUsePerSecond * BladeInterval);
		}
		Vector3i blockPosition = ((Entity)base.vehicle.entity).GetBlockPosition();
		List<BlockChangeInfo> list = new List<BlockChangeInfo>();
		World world = ((Entity)base.vehicle.entity).world;
		GameRandom gameRandom = ((WorldBase)world).GetGameRandom();
		bool flag = base.vehicle.HasStorage();
		bool flag2 = false;
		Vector3i zero = Vector3i.zero;
		zero.x = -Area.x;
		while (zero.x <= Area.x)
		{
			zero.z = -Area.y;
			while (zero.z <= Area.y)
			{
				zero.y = Reach.x;
				for (; zero.y <= Reach.y; zero.y++)
				{
					BlockValue block = ((WorldBase)world).GetBlock(blockPosition + zero);
					if (!ShouldMowDown(block))
					{
						continue;
					}
					BlockValue val4 = BlockValue.Air;
					bool flag3 = ((BlockValue)(ref BlockValue.Air)).type != ((BlockValue)(ref ((BlockValue)(ref block)).Block.DowngradeBlock)).type;
					if (DoReseed)
					{
						if (flag3)
						{
							val4 = ((BlockValue)(ref block)).Block.DowngradeBlock;
						}
						else
						{
							string cropReplacement = GetCropReplacement(((BlockValue)(ref block)).Block);
							if (cropReplacement != null)
							{
								val4 = Block.GetBlockValue(cropReplacement, false);
							}
						}
						if (((BlockValue)(ref val4)).type != ((BlockValue)(ref BlockValue.Air)).type)
						{
							if (LastPlant < PlantInterval)
							{
								continue;
							}
							LastPlant = 0f;
						}
					}
					if (flag)
					{
						flag2 |= HarvestBlockToBag(((BlockValue)(ref block)).Block, ((Entity)base.vehicle.entity).bag, gameRandom);
						if (DecrementBagItem(((Entity)base.vehicle.entity).bag, val4))
						{
							flag2 = true;
						}
						else
						{
							val4 = BlockValue.Air;
						}
					}
					list.Add(new BlockChangeInfo(new BlockValueRef(blockPosition + zero), val4));
					string destroyParticle = ((BlockValue)(ref block)).Block.GetDestroyParticle(block);
					string text = ((BlockValue)(ref block)).Block.blockMaterial.SurfaceCategory + "destroy";
					if (text == "plantdestroy")
					{
						text = "lawnmower_plant";
					}
					else if (text == "stonedestroy")
					{
						text = "lawnmower_stone";
					}
					ParticleEffect val5 = new ParticleEffect("blockdestroy_" + destroyParticle, World.blockToTransformPos(blockPosition + zero) + particleOffset, 15f, Color.white, text, (Transform)null, true, 1f, (string)null);
					((WorldBase)world).GetGameManager().SpawnParticleEffectServer(val5, ((Entity)base.vehicle.entity).entityId, true, true);
					int num2 = ((BlockValue)(ref block)).Block.Properties.GetInt("LawnMowerDamage");
					if (num2 > 0)
					{
						base.vehicle.entity.ApplyDamage(num2);
					}
				}
				zero.z++;
			}
			zero.x++;
		}
		if (list.Count != 0)
		{
			((WorldBase)((Entity)base.vehicle.entity).world).SetBlocksRPC(list);
			if (flag2)
			{
				base.vehicle.entity.StopUIInteraction();
			}
		}
	}

	private string GetCropReplacement(Block block)
	{
		string blockName = block.GetBlockName();
		if (blockName.EndsWith("3HarvestPlayer"))
		{
			return blockName.Substring(0, blockName.Length - 14) + "1";
		}
		if (blockName.EndsWith("HarvestPlayer"))
		{
			return blockName.Substring(0, blockName.Length - 13);
		}
		string value = null;
		if (block.Properties.Values.TryGetValue("CropReplacement", out value))
		{
			return value;
		}
		return null;
	}

	private bool ShouldMowDown(BlockValue block)
	{
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
		if (((BlockValue)(ref block)).ischild)
		{
			return false;
		}
		if (((BlockValue)(ref block)).isair)
		{
			return false;
		}
		string value = null;
		if (((BlockValue)(ref block)).Block.Properties.Values.TryGetValue("EnableMowing", out value))
		{
			return bool.Parse(value);
		}
		if (((BlockValue)(ref block)).Block.blockMaterial.StabilitySupport)
		{
			return false;
		}
		if (ProtectGrowingPlants && IsGrowingPlant(block))
		{
			return false;
		}
		return ((BlockValue)(ref block)).Block.blockMaterial.SurfaceCategory == "plant";
	}

	private bool IsGrowingPlant(BlockValue block)
	{
		return ((object)((BlockValue)(ref block)).Block).GetType().Name.StartsWith("BlockPlantGrowing");
	}

	private bool IsPlayerPlant(BlockValue block)
	{
		string blockName = ((BlockValue)(ref block)).Block.GetBlockName();
		if (blockName.EndsWith("3HarvestPlayer"))
		{
			return true;
		}
		if (blockName.EndsWith("PlantPlayer"))
		{
			return true;
		}
		return false;
	}

	private bool DecrementBagItem(Bag bag, BlockValue bv)
	{
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		//IL_0063: Expected O, but got Unknown
		if (((BlockValue)(ref bv)).isair)
		{
			return false;
		}
		ItemValue val = ((BlockValue)(ref bv)).ToItemValue();
		bool flag = bag.DecItem(val, 1, true, (IList<ItemStack>)null) != 0;
		OcbLawnMowing.UseBagForItemCount = bag;
		LocalPlayerUI uIForPrimaryPlayer = LocalPlayerUI.GetUIForPrimaryPlayer();
		XUiC_CollectedItemList val2 = (((Object)(object)uIForPrimaryPlayer == (Object)null) ? null : uIForPrimaryPlayer.xui?.CollectedItemList);
		if (val2 != null)
		{
			val2.AddItemStack(new ItemStack(val, flag ? (-1) : 0), false);
		}
		OcbLawnMowing.UseBagForItemCount = null;
		return flag;
	}

	private bool HarvestBlockToBag(Block block, Bag bag, GameRandom random)
	{
		bool flag = false;
		if (bag == null)
		{
			return flag;
		}
		if (block.itemsToDrop.TryGetValue((EnumDropEvent)2, out var value))
		{
			flag |= AddDropToBag(value, bag, random);
		}
		if (block.itemsToDrop.TryGetValue((EnumDropEvent)0, out var value2))
		{
			flag |= AddDropToBag(value2, bag, random);
		}
		return flag;
	}

	private bool AddDropToBag(List<SItemDropProb> drops, Bag bag, GameRandom random)
	{
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Expected O, but got Unknown
		//IL_0057: Unknown result type (might be due to invalid IL or missing references)
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a0: Unknown result type (might be due to invalid IL or missing references)
		//IL_0089: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ad: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00be: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_0107: Expected O, but got Unknown
		//IL_0120: Unknown result type (might be due to invalid IL or missing references)
		bool flag = false;
		if (bag == null)
		{
			return flag;
		}
		if (drops == null)
		{
			return flag;
		}
		if (drops.Count == 0)
		{
			return flag;
		}
		Vehicle vehicle = base.vehicle;
		object obj;
		if (vehicle == null)
		{
			obj = null;
		}
		else
		{
			EntityVehicle entity = vehicle.entity;
			obj = (((Object)(object)entity != (Object)null) ? ((Entity)entity).GetAttachedPlayerLocal() : null);
		}
		EntityPlayerLocal val = (EntityPlayerLocal)obj;
		foreach (SItemDropProb drop in drops)
		{
			if (HarvestTags.Contains(drop.tag) && (string.IsNullOrEmpty(drop.toolCategory) || HarvestTools.Contains(drop.toolCategory)) && !(random.RandomDouble > (double)drop.prob))
			{
				int num = ((drop.minCount == drop.maxCount) ? drop.maxCount : random.RandomRange(drop.minCount, drop.maxCount + 1));
				float value = EffectManager.GetValue((PassiveEffects)141, (ItemValue)null, (float)num, (EntityAlive)val, (Recipe)null, FastTags<Global>.Parse(drop.tag), true, true, true, true, true, 1, true, false);
				num = (int)Math.Round((float)num * value);
				if (num > 0)
				{
					flag |= AddItemsToBag(bag, ItemClass.GetItem(drop.name, false), num);
				}
			}
		}
		return flag;
	}

	private bool AddItemsToBag(Bag bag, ItemValue iv, int count)
	{
		//IL_0045: Unknown result type (might be due to invalid IL or missing references)
		//IL_004f: Expected O, but got Unknown
		//IL_00da: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e5: Expected O, but got Unknown
		//IL_014d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0158: Expected O, but got Unknown
		if (iv == null)
		{
			return false;
		}
		if (bag == null)
		{
			return false;
		}
		if (count <= 0)
		{
			return false;
		}
		bool flag = false;
		ItemStack[] slots = bag.GetSlots();
		Vehicle vehicle = base.vehicle;
		object obj;
		if (vehicle == null)
		{
			obj = null;
		}
		else
		{
			EntityVehicle entity = vehicle.entity;
			obj = (((Object)(object)entity != (Object)null) ? ((Entity)entity).GetAttachedPlayerLocal() : null);
		}
		LocalPlayerUI uIForPlayer = LocalPlayerUI.GetUIForPlayer((EntityPlayerLocal)obj);
		XUiC_CollectedItemList val = (((Object)(object)uIForPlayer == (Object)null) ? null : uIForPlayer.xui?.CollectedItemList);
		OcbLawnMowing.UseBagForItemCount = bag;
		int num = 0;
		while (count > 0 && num < slots.Length)
		{
			if (slots[num].itemValue.type == iv.type)
			{
				int num2 = iv.ItemClass.Stacknumber.Value - slots[num].count;
				if (num2 > 0)
				{
					num2 = Utils.FastMin(num2, count);
					ItemStack obj2 = slots[num];
					obj2.count += num2;
					if (val != null)
					{
						val.AddItemStack(new ItemStack(iv, num2), false);
					}
					flag = true;
					count -= num2;
				}
			}
			num++;
		}
		int num3 = 0;
		while (count > 0 && num3 < slots.Length)
		{
			if (slots[num3].IsEmpty())
			{
				int value = iv.ItemClass.Stacknumber.Value;
				if (value > 0)
				{
					value = Utils.FastMin(value, count);
					slots[num3].itemValue = iv;
					slots[num3].count = value;
					if (val != null)
					{
						val.AddItemStack(new ItemStack(iv, value), false);
					}
					flag = true;
					count -= value;
				}
			}
			num3++;
		}
		OcbLawnMowing.UseBagForItemCount = null;
		if (!flag)
		{
			return false;
		}
		bag.SetSlots(slots);
		return true;
	}

	static VPMower()
	{
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		particleOffset = new Vector3(0f, 0.15f, 0f);
		WheelBrakes = new HarmonyFieldProxy<float>(typeof(EntityVehicle), "wheelBrakes");
	}
}
