using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace HextechRunes.Tests;

internal static partial class Program
{
	[HextechTest]
	private static void WaxRelicRewardSurvivesVanillaPackets()
	{
		using IDisposable models = InjectMissingModels(typeof(Anchor), typeof(TezcatarasMercyRune));
		var player = CreateOrdinalTestPlayer(1);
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
			var saved = VanillaWire.JsonRoundTrip(reward.ToSerializable());
			Expect(Restore(saved).Relic!.IsWax, "JSON keeps wax");
			SerializableReward received = VanillaWire.PacketRoundTrip(saved);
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
}
