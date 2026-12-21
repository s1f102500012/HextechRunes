using System.Text.Json;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace HextechRunes.Tests;

internal static partial class Program
{
	[HextechTest]
	private static void WaxRelicRewardSurvivesVanillaPackets()
	{
		using IDisposable models = InjectMissingModels(typeof(Anchor), typeof(TezcatarasMercyRune));
		var player = CreateOrdinalTestPlayer(1);
		var json = JsonSerializationUtility.GetTypeInfo<SerializableReward>();
		var postfix = AccessTools.Method(AccessTools.Inner(typeof(HextechRewardSafetyHooks), "RewardFromSerializablePatch"), "Postfix");
		ModelId anchor = ModelDb.GetId<Anchor>();
		RelicReward reward = new HextechWaxRelicReward(ModelDb.GetById<RelicModel>(anchor).ToMutable(), player);
		RelicReward Restore(SerializableReward data)
		{
			object[] args = [data, player, Reward.FromSerializable(data, player)];
			postfix.Invoke(null, args);
			return (RelicReward)args[2];
		}

		for (int round = 1; round <= 2; round++)
		{
			var saved = JsonSerializer.Deserialize(JsonSerializer.Serialize(reward.ToSerializable(), json), json)!;
			Expect(Restore(saved).Relic!.IsWax, "JSON keeps wax");
			SerializableReward received = RoundTripWaxPacket(saved);
			Equal("ENCOUNTER", received.CustomDescriptionEncounterSourceId.Category, "vanilla infers encounter source");
			Equal(anchor, received.PredeterminedModelId, "full relic ID survives");
			reward = Restore(received);
			Expect(reward is HextechWaxRelicReward && reward.Relic!.IsWax, $"round {round} keeps wax on the offered relic");
			Equal(anchor, reward.Relic!.Id, "same offered relic");
			received.CustomDescriptionEncounterSourceId = new ModelId("CARD", saved.CustomDescriptionEncounterSourceId.Entry);
			Expect(!Restore(received).Relic!.IsWax, "same entry in unrelated category is not ours");
			received.CustomDescriptionEncounterSourceId = new ModelId("ENCOUNTER", "FOREIGN_SOURCE");
			Expect(!Restore(received).Relic!.IsWax, "foreign source overrides legacy flag");
			ModelId color = ModelDb.GetId<ColorDiscoveryRune>();
			received.CustomDescriptionEncounterSourceId = new ModelId("ENCOUNTER", color.Entry);
			Expect(HextechRewardSource.Matches(received, color), "legacy color discovery packet source");
			Expect(!Restore(received).Relic!.IsWax, "another mod reward is not wax");
		}
	}

	// 单测不初始化游戏全库。仅在写读期间向原版双向映射补齐来源和预定遗物，退出时还原映射与位宽。
	private static SerializableReward RoundTripWaxPacket(SerializableReward saved)
	{
		Type cache = typeof(ModelIdSerializationCache);
		Stack<Action> cleanup = new();
		try
		{
			void AddNames(string kind, params string[] values)
			{
				string forward = $"_{kind.ToLowerInvariant()}NameToNetIdMap";
				string reverse = $"_netIdTo{kind}NameMap";
				cleanup.Push(CaptureStaticCollectionRestore(cache, forward));
				cleanup.Push(CaptureStaticCollectionRestore(cache, reverse));
				var ids = (Dictionary<string, int>)AccessTools.Field(cache, forward).GetValue(null)!;
				var names = (List<string>)AccessTools.Field(cache, reverse).GetValue(null)!;
				foreach (string value in values)
				{
					if (ids.TryAdd(value, names.Count))
					{
						names.Add(value);
					}
				}

				var bits = AccessTools.Property(cache, kind + "IdBitSize");
				object? previous = bits.GetValue(null);
				cleanup.Push(() => bits.SetValue(null, previous));
				bits.SetValue(null, int.Log2(names.Count) + 1);
			}

			AddNames("Entry", saved.PredeterminedModelId.Entry, saved.CustomDescriptionEncounterSourceId.Entry);
			AddNames("Category", saved.PredeterminedModelId.Category);
			PacketWriter writer = new();
			writer.Write(saved);
			PacketReader reader = new();
			reader.Reset(writer.Buffer);
			var received = reader.Read<SerializableReward>();
			Equal(writer.BitPosition, reader.BitPosition, "complete packet read");
			return received;
		}
		finally
		{
			foreach (Action restore in cleanup)
			{
				restore();
			}
		}
	}
}
