using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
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
		foreach (Type[] group in groups)
		{
			ModelId[] expected = group.Select(ModelDb.GetId).ToArray();
			Reward reward = new HextechForgeChoiceReward(expected.Select(ModelDb.GetById<RelicModel>).ToList(), player);
			for (int round = 1; round <= 2; round++)
			{
				SerializableReward saved = VanillaWire.JsonRoundTrip(reward.ToSerializable());
				Reward local = Reward.FromSerializable(saved, player);
				Expect(HextechRewardSafetyHooks.TryRestoreForgeChoiceReward(saved, player, ref local), "JSON reward restores");
				SequenceEqual(expected, local.ToSerializable().CardPoolIds, "JSON option order");

				SerializableReward packet = VanillaWire.PacketRoundTrip(saved);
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
		SerializableReward packet = VanillaWire.PacketRoundTrip(CreateSavedForgeReward([forge], 1));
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
}
