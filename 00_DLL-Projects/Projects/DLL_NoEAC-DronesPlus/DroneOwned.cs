// Drones Plus owned drone lookups: finds the player's own deployed drone for the map and dialogs.
namespace DronesPlus
{
	public static partial class DroneDock
	{
		public static EntityDrone FindOwnedDrone(EntityAlive player)
		{
			OwnedEntityData data = FindSingleDeployed(player);
			if (data == null || GameManager.Instance?.World == null)
			{
				return null;
			}

			return GameManager.Instance.World.GetEntity(data.Id) as EntityDrone;
		}

		public static bool HasOwnedDrone(EntityAlive player)
		{
			return FindSingleDeployed(player) != null;
		}

		public static bool ShowsMapLocation(EntityPlayer player)
		{
			OwnedEntityData deployed = FindSingleDeployed(player);
			if (deployed == null || GameManager.Instance?.World == null)
			{
				return false;
			}

			EntityDrone drone = GameManager.Instance.World.GetEntity(deployed.Id) as EntityDrone;
			if (drone == null)
			{
				return deployed.hasLastKnownPosition;
			}

			return drone.OrderState == EntityDrone.Orders.Stay && !IsDocked(player);
		}

		static OwnedEntityData FindSingleDeployed(EntityAlive player)
		{
			if (player?.ownedEntities == null)
			{
				return null;
			}

			OwnedEntityData found = null;
			for (int i = 0; i < player.ownedEntities.Count; i++)
			{
				OwnedEntityData data = player.ownedEntities[i];
				if (!IsDeployedDrone(data))
				{
					continue;
				}

				if (found != null)
				{
					return null;
				}

				found = data;
			}

			return found;
		}

		static bool IsDeployedDrone(OwnedEntityData data)
		{
			if (data == null || data.ClassId != EntityClass.junkDroneClass || data.Id <= 0)
			{
				return false;
			}

			Entity entity = GameManager.Instance?.World?.GetEntity(data.Id);
			if (entity == null)
			{
				return true;
			}

			return entity is EntityDrone drone && !drone.IsDead();
		}
	}
}
