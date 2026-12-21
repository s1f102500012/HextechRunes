using System.Text.Json;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace HextechRunes.Tests;

internal static partial class Program
{
	[HextechTest]
	private static void ForgeChoiceRewardRoundTripsThroughVanillaPackets()
	{
		Type[][] groups =
		[
			[typeof(GoldLifeForge), typeof(GoldAttackForge), typeof(GoldFocusForge)],
			[typeof(EnergyForge), typeof(RitualForge), typeof(BufferForge)]
		];
		using IDisposable models = InjectMissingModels([typeof(RandomForgeShopRelic), .. groups.SelectMany(static group => group)]);
		var player = CreateOrdinalTestPlayer(1);
		var jsonType = JsonSerializationUtility.GetTypeInfo<SerializableReward>();
		foreach (Type[] group in groups)
		{
			ModelId[] expected = group.Select(ModelDb.GetId).ToArray();
			Reward reward = new HextechForgeChoiceReward(expected.Select(ModelDb.GetById<RelicModel>).ToList(), player);
			for (int round = 1; round <= 2; round++)
			{
				string json = JsonSerializer.Serialize(reward.ToSerializable(), jsonType);
				SerializableReward saved = JsonSerializer.Deserialize(json, jsonType)!;
				Reward local = Reward.FromSerializable(saved, player);
				Expect(HextechRewardSafetyHooks.TryRestoreForgeChoiceReward(saved, player, ref local), "JSON reward restores");
				SequenceEqual(expected, local.ToSerializable().CardPoolIds, "JSON option order");

				SerializableReward packet = RoundTripForgeRewardPacket(saved);
				ModelId marker = packet.CustomDescriptionEncounterSourceId;
				ModelId[] received = packet.CardPoolIds.ToArray();
				Equal("ENCOUNTER", marker.Category, "vanilla packet assumes encounter source");
				Expect(received.All(static id => id.Category == "CARD_POOL"), "vanilla packet assumes card pools");
				reward = Reward.FromSerializable(packet, player);
				Expect(reward is GoldReward { Amount: 0 }, "vanilla constructs the zero gold placeholder");
				Expect(HextechRewardSafetyHooks.TryRestoreForgeChoiceReward(packet, player, ref reward),
					$"packet round {round} must restore {expected[0]} instead of zero gold");
				Expect(reward is HextechForgeChoiceReward, "restored reward offers a forge choice");
				SequenceEqual(expected, reward.ToSerializable().CardPoolIds, "packet preserves exact candidates and order");
				Equal(marker, packet.CustomDescriptionEncounterSourceId, "source data is not rewritten");
				SequenceEqual(received, packet.CardPoolIds, "packet options are not rewritten");
			}
		}
	}

	[HextechTest]
	private static void ForgeChoiceRewardRejectsUnrelatedGoldAndInvalidPackets()
	{
		using IDisposable models = InjectMissingModels(typeof(RandomForgeShopRelic), typeof(GoldLifeForge));
		var player = CreateOrdinalTestPlayer(1);
		ModelId forge = ModelDb.GetId<GoldLifeForge>();
		SerializableReward packet = RoundTripForgeRewardPacket(CreateSavedForgeReward([forge], 1));
		ModelId marker = packet.CustomDescriptionEncounterSourceId;
		Action restoreLog = SuppressCompatibilityWarnings("rewards.forge-choice-restore-skip");
		try
		{
			void CheckFallback(string label)
			{
				Reward original = Reward.FromSerializable(packet, player);
				Reward result = original;
				Expect(!HextechRewardSafetyHooks.TryRestoreForgeChoiceReward(packet, player, ref result), label);
				Expect(ReferenceEquals(original, result), $"preserve original gold reward for {label}");
			}

			packet.GoldAmount = 20;
			CheckFallback("nonzero gold");
			packet.GoldAmount = 0;
			packet.WasGoldStolenBack = true;
			CheckFallback("recovered gold");
			packet.WasGoldStolenBack = false;
			packet.CustomDescriptionEncounterSourceId = ModelId.none;
			CheckFallback("ordinary zero gold");
			packet.CustomDescriptionEncounterSourceId = new ModelId("ENCOUNTER", "OTHER_SOURCE");
			CheckFallback("foreign source");
			packet.CustomDescriptionEncounterSourceId = new ModelId("CARD", marker.Entry);
			CheckFallback("wrong source category");
			packet.CustomDescriptionEncounterSourceId = ModelDb.GetId<RandomForgeShopRelic>();
			CheckFallback("JSON source does not reclassify arbitrary card pools");
			packet.CustomDescriptionEncounterSourceId = marker;
			packet.CardPoolIds = [new ModelId("CARD", forge.Entry)];
			CheckFallback("wrong candidate category");
			packet.CardPoolIds = [new ModelId("CARD_POOL", marker.Entry)];
			CheckFallback("registered relic that is not a forge");
			packet.CardPoolIds = [new ModelId("CARD_POOL", "MISSING_FORGE")];
			CheckFallback("removed forge");
			packet.CardPoolIds.Add(new ModelId("CARD_POOL", forge.Entry));
			Reward result = Reward.FromSerializable(packet, player);
			Expect(HextechRewardSafetyHooks.TryRestoreForgeChoiceReward(packet, player, ref result), "keep surviving forge");
			SequenceEqual([forge], result.ToSerializable().CardPoolIds, "missing options are not rerolled");
		}
		finally
		{
			restoreLog();
		}
	}

	// 测试进程不初始化游戏全库。给原版 ModelIdSerializationCache 临时补本次用到的 Entry，
	// PredeterminedModelId 保持初始表已有的 none。实际写包、读包和推断类别全部交给原版。
	private static SerializableReward RoundTripForgeRewardPacket(SerializableReward save)
	{
		Type cache = typeof(ModelIdSerializationCache);
		const string forward = "_entryNameToNetIdMap";
		const string reverse = "_netIdToEntryNameMap";
		Action restoreForward = CaptureStaticCollectionRestore(cache, forward);
		Action restoreReverse = CaptureStaticCollectionRestore(cache, reverse);
		int entryBits = ModelIdSerializationCache.EntryIdBitSize;
		int categoryBits = ModelIdSerializationCache.CategoryIdBitSize;
		try
		{
			var ids = (Dictionary<string, int>)AccessTools.Field(cache, forward).GetValue(null)!;
			var names = (List<string>)AccessTools.Field(cache, reverse).GetValue(null)!;
			foreach (ModelId id in save.CardPoolIds.Append(save.CustomDescriptionEncounterSourceId))
			{
				if (ids.TryAdd(id.Entry, names.Count))
				{
					names.Add(id.Entry);
				}
			}

			AccessTools.Property(cache, nameof(ModelIdSerializationCache.EntryIdBitSize)).SetValue(null, int.Log2(names.Count) + 1);
			AccessTools.Property(cache, nameof(ModelIdSerializationCache.CategoryIdBitSize)).SetValue(null, Math.Max(1, categoryBits));
			PacketWriter writer = new();
			writer.Write(save);
			PacketReader reader = new();
			reader.Reset(writer.Buffer);
			SerializableReward received = reader.Read<SerializableReward>();
			Equal(writer.BitPosition, reader.BitPosition, "entire reward packet consumed");
			return received;
		}
		finally
		{
			AccessTools.Property(cache, nameof(ModelIdSerializationCache.EntryIdBitSize)).SetValue(null, entryBits);
			AccessTools.Property(cache, nameof(ModelIdSerializationCache.CategoryIdBitSize)).SetValue(null, categoryBits);
			restoreReverse();
			restoreForward();
		}
	}
}
