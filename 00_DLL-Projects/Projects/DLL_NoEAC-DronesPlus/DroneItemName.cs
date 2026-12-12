// Drones Plus drone names: reads and writes a custom drone name on the drone item.
namespace DronesPlus
{
	public static class DroneItemName
	{
		public const string MetaKey = "agfDroneName";
		public const int NameLimit = 24;

		public static string GetCustomName(ItemStack stack)
		{
			if (stack == null || stack.IsEmpty())
			{
				return null;
			}

			return GetCustomName(stack.itemValue);
		}

		public static string GetCustomName(ItemValue iv)
		{
			if (iv == null || iv.Metadata == null || iv.IsEmpty() || !IsDroneItem(iv))
			{
				return null;
			}

			if (!iv.TryGetMetadata(MetaKey, out string name))
			{
				return null;
			}

			name = Clean(name);
			return string.IsNullOrEmpty(name) ? null : name;
		}

		public static bool IsDroneItem(ItemValue iv)
		{
			ItemClass itemClass = iv?.ItemClass;
			if (itemClass == null)
			{
				return false;
			}

			if (itemClass.Name == EntityDrone.ItemName)
			{
				return true;
			}

			if (itemClass.Actions == null)
			{
				return false;
			}

			for (int i = 0; i < itemClass.Actions.Length; i++)
			{
				if (itemClass.Actions[i] is ItemActionSpawnTurret spawn
					&& spawn.entityClassId != -1
					&& spawn.entityClassId == EntityClass.junkDroneClass)
				{
					return true;
				}
			}

			return false;
		}

		public static string Clean(string raw)
		{
			string name = (raw ?? string.Empty).Trim();
			if (name.Length > NameLimit)
			{
				name = name.Substring(0, NameLimit).Trim();
			}

			return name;
		}

		public static bool HasCustomName(EntityDrone drone)
		{
			if (drone == null || string.IsNullOrEmpty(drone.EntityName))
			{
				return false;
			}

			string className = GetClassName(drone);
			return !drone.EntityName.EqualsCaseInsensitive(className)
				&& !drone.EntityName.EqualsCaseInsensitive("EntityDrone")
				&& !drone.EntityName.EqualsCaseInsensitive(EntityDrone.ClassName);
		}

		public static string GetClassName(Entity drone)
		{
			if (EntityClass.list.TryGetValue(drone.entityClass, out EntityClass entityClass)
				&& !string.IsNullOrEmpty(entityClass.entityClassName))
			{
				return entityClass.entityClassName;
			}

			return EntityDrone.ClassName;
		}

		// Copies the drone's current custom name onto its item value, or clears it when it has none.
		public static void WriteToItem(EntityDrone drone)
		{
			ItemValue iv = drone?.OriginalItemValue;
			if (iv == null || iv.IsEmpty())
			{
				return;
			}

			if (HasCustomName(drone))
			{
				SetName(iv, drone.EntityName);
			}
			else
			{
				iv.RemoveMetaData(MetaKey);
			}
		}

		public static void SetName(ItemValue iv, string name)
		{
			if (iv == null || iv.IsEmpty())
			{
				return;
			}

			name = Clean(name);
			if (string.IsNullOrEmpty(name))
			{
				iv.RemoveMetaData(MetaKey);
				return;
			}

			if (iv.TryGetMetadata(MetaKey, out string current) && current == name)
			{
				return;
			}

			iv.RemoveMetaData(MetaKey);
			iv.SetMetadata(MetaKey, name);
		}

		// Restores the name saved on the item when the drone is placed again.
		public static void ApplyFromItem(EntityDrone drone)
		{
			if (drone == null || HasCustomName(drone))
			{
				return;
			}

			string name = GetCustomName(drone.OriginalItemValue);
			if (name == null)
			{
				return;
			}

			drone.SetEntityName(name);
			if (drone.NavObject != null)
			{
				drone.NavObject.name = name;
			}
		}
	}
}
