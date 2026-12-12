using System.Collections.Generic;

// Server side paying for crafts from nearby storage, with refunds if a craft is not finished.
namespace QuartermasterCrafting
{
	internal sealed class PendingTake
	{
		public int Token;
		public List<Undo> Undos;
	}

	internal static class ServerPay
	{
		private static readonly object Gate = new object();
		private static readonly Dictionary<int, PendingTake> Pending = new Dictionary<int, PendingTake>();
		private static readonly Dictionary<int, Watch> Watches = new Dictionary<int, Watch>();
		private static int nextToken = 1;

		private struct Watch
		{
			public Vector3i Origin;
			public bool Station;
			public int RequestId;
		}

		public static void Remember(EntityPlayer player, Vector3i origin, bool station, int requestId)
		{
			if (player == null)
			{
				return;
			}

			if (!station)
			{
				origin = Storage.PlayerOrigin(player);
			}

			lock (Gate)
			{
				Watches[player.entityId] = new Watch
				{
					Origin = origin,
					Station = station,
					RequestId = requestId
				};
			}
		}

		public static Recipe Find(string name, string area, Dictionary<int, int> shownPer = null)
		{
			if (string.IsNullOrEmpty(name))
			{
				return null;
			}

			List<Recipe> all = CraftingManager.GetAllRecipes();
			if (all == null)
			{
				return null;
			}

			Recipe nameFallback = null;
			Recipe areaFallback = null;
			Recipe shownMatch = null;
			int areaMatches = 0;
			string wanted = area ?? "";
			for (int i = 0; i < all.Count; i++)
			{
				Recipe recipe = all[i];
				if (recipe == null || recipe.GetName() != name)
				{
					continue;
				}

				if (nameFallback == null)
				{
					nameFallback = recipe;
				}

				string craftArea = recipe.craftingArea ?? "";
				if (craftArea != wanted)
				{
					continue;
				}

				areaMatches++;
				if (areaFallback == null)
				{
					areaFallback = recipe;
				}

				if (shownMatch == null && ShownMatches(recipe, shownPer))
				{
					shownMatch = recipe;
				}
			}

			if (shownMatch != null)
			{
				return shownMatch;
			}

			if (areaMatches > 1)
			{
				return null;
			}

			return areaFallback ?? nameFallback;
		}

		private static bool ShownMatches(Recipe recipe, Dictionary<int, int> shownPer)
		{
			if (shownPer == null || shownPer.Count == 0 || recipe?.ingredients == null || recipe.ingredients.Count == 0)
			{
				return false;
			}

			int real = 0;
			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				ItemValue item = StackAccess.Value(recipe.ingredients[i]);
				int type = StackAccess.TypeId(item);
				if (type == 0)
				{
					continue;
				}

				if (!shownPer.ContainsKey(type))
				{
					return false;
				}

				real++;
			}

			return real > 0 && real == shownPer.Count;
		}

		public static void Query(EntityPlayer player, string name, string area, int count, Vector3i origin, bool station, List<Line> lines, int tier, Dictionary<int, int> shownPer = null)
		{
			lines.Clear();
			Recipe recipe = Find(name, area, shownPer);
			if (player == null || recipe == null || RecipeLines.LeaveVanilla(recipe))
			{
				return;
			}

			if (!Storage.OriginAllowed(player, origin, station))
			{
				return;
			}

			if (!station)
			{
				origin = Storage.PlayerOrigin(player);
			}

			if (station)
			{
				TileEntityWorkstation bench = GameManager.Instance?.World?.GetTileEntity(origin) as TileEntityWorkstation;
				if (RecipeLines.IsMaterialStation(bench))
				{
					return;
				}
			}

			Storage.Fill(player, origin, station, recipe, Clamp(count), lines, false, tier, null, shownPer);
		}

		public static void Pool(EntityPlayer player, Vector3i origin, bool station, List<Line> lines)
		{
			lines.Clear();
			if (player == null || !Storage.OriginAllowed(player, origin, station))
			{
				return;
			}

			if (!station)
			{
				origin = Storage.PlayerOrigin(player);
			}

			var counts = new Dictionary<int, int>();
			Storage.CollectClosed(player, origin, counts);
			foreach (KeyValuePair<int, int> pair in counts)
			{
				lines.Add(new Line
				{
					Type = pair.Key,
					Nearby = pair.Value
				});
			}
		}

		public static byte Pay(EntityPlayer player, string name, string area, int count, Vector3i origin, bool station, List<Line> lines, out int token, int tier, Dictionary<int, int> heldOverride = null, Dictionary<int, int> shownPer = null)
		{
			token = 0;
			lines.Clear();
			if (player == null)
			{
				return PayCode.Bad;
			}

			lock (Gate)
			{
				if (Pending.TryGetValue(player.entityId, out PendingTake leftover))
				{
					Pending.Remove(player.entityId);
					Storage.Refund(GameManager.Instance?.World, leftover.Undos);
				}

				Recipe recipe = Find(name, area, shownPer);
				if (recipe == null || RecipeLines.LeaveVanilla(recipe))
				{
					return PayCode.Bad;
				}

				if (!Storage.OriginAllowed(player, origin, station))
				{
					return PayCode.Bad;
				}

				if (!station)
				{
					origin = Storage.PlayerOrigin(player);
				}

				count = Clamp(count);
				if (station)
				{
					TileEntityWorkstation bench = GameManager.Instance?.World?.GetTileEntity(origin) as TileEntityWorkstation;
					if (RecipeLines.IsMaterialStation(bench))
					{
						return PayCode.Bad;
					}
				}

				List<Storage.Chest> closed = Storage.Fresh(player, origin, false);
				Storage.FillFrom(player, origin, station, recipe, count, lines, closed, tier, heldOverride, shownPer);
				if (lines.Count == 0)
				{
					return PayCode.Bad;
				}

				if (!RecipeLines.Covers(lines))
				{
					Storage.NoteOpen(player, origin, lines);
					return Storage.ShortReason(lines);
				}

				if (!NeedsBoxes(lines))
				{
					return PayCode.NoNeed;
				}

				var undos = new List<Undo>();
				if (!Storage.TakeFrom(Storage.WithoutOpenStation(closed, origin, station), lines, undos))
				{
					Storage.NoteOpen(player, origin, lines);
					byte reason = Storage.ShortReason(lines);
					return reason == PayCode.Paid ? PayCode.Missing : reason;
				}

				token = nextToken++;
				if (token == 0)
				{
					token = nextToken++;
				}

				Pending[player.entityId] = new PendingTake
				{
					Token = token,
					Undos = undos
				};
				return PayCode.Paid;
			}
		}

		public static void Ack(int entityId, int token)
		{
			lock (Gate)
			{
				PendingTake pending;
				if (Pending.TryGetValue(entityId, out pending) && pending.Token == token)
				{
					Pending.Remove(entityId);
				}
			}
		}

		public static void RefundAny(int entityId)
		{
			PendingTake pending = null;
			lock (Gate)
			{
				if (Pending.TryGetValue(entityId, out pending))
				{
					Pending.Remove(entityId);
				}
			}

			if (pending != null)
			{
				Storage.Refund(GameManager.Instance?.World, pending.Undos);
			}
		}

		public static void Refund(int entityId, int token)
		{
			PendingTake pending = null;
			lock (Gate)
			{
				if (Pending.TryGetValue(entityId, out pending) && pending.Token == token)
				{
					Pending.Remove(entityId);
				}
				else
				{
					pending = null;
				}
			}

			if (pending != null)
			{
				Storage.Refund(GameManager.Instance?.World, pending.Undos);
			}
		}

		private static bool NeedsBoxes(List<Line> lines)
		{
			for (int i = 0; i < lines.Count; i++)
			{
				if (lines[i].Need > lines[i].Inv + lines[i].Grid)
				{
					return true;
				}
			}

			return false;
		}

		private static int Clamp(int count)
		{
			if (count < 1)
			{
				return 1;
			}

			return count > 10000 ? 10000 : count;
		}
	}
}
