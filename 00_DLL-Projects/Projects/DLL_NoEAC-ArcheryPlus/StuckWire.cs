using UnityEngine;

// Copies stuck arrow data for network messages and saves.
namespace AGFProjects.ArcheryPlus
{
	internal sealed class StuckWire
	{
		public int Id;
		public int Token;
		public string ItemName = string.Empty;
		public Vector3 Position;
		public Quaternion Rotation = Quaternion.identity;
		public int EntityId = -1;
		public Vector3 LocalPosition;
		public Quaternion LocalRotation = Quaternion.identity;
		public bool Falling;
		public string Bone = string.Empty;

		public StuckWire Copy()
		{
			return new StuckWire
			{
				Id = Id,
				Token = Token,
				ItemName = ItemName ?? string.Empty,
				Position = Position,
				Rotation = Rotation,
				EntityId = EntityId,
				LocalPosition = LocalPosition,
				LocalRotation = LocalRotation,
				Falling = Falling,
				Bone = Bone ?? string.Empty
			};
		}
	}
}
