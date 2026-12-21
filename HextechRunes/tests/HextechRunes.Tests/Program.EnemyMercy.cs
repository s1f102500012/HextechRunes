using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;

namespace HextechRunes.Tests;

internal static partial class Program
{
	private sealed class CustomMercyReward(RelicModel relic, MegaCrit.Sts2.Core.Entities.Players.Player player) : RelicReward(relic, player);

	[HextechTest]
	private static void EnemyMercyConvertsOfferedRelicBeforeClaim()
	{
		using IDisposable models = InjectMissingModels(typeof(Anchor), typeof(GoldLifeForge), typeof(RandomForgeShopRelic), typeof(TezcatarasMercyRune));
		var (context, player, _) = CreatePrismaticEnemyFixture();
		SetAutoProperty(context.RunState, nameof(RunState.Modifiers), new List<ModifierModel> { context.Modifier });
		PrepareEnemyHexActivationForTest(context);
		TezcatarasMercyEnemyHex effect = new();
		RelicModel offered = ModelDb.GetById<RelicModel>(ModelDb.GetId<Anchor>()).ToMutable();
		RelicReward normal = new(offered, player);
		List<Reward> excluded =
		[
			new RelicReward(player),
			new CustomMercyReward(ModelDb.GetById<RelicModel>(offered.Id).ToMutable(), player),
			new RelicReward(ModelDb.GetById<RelicModel>(ModelDb.GetId<GoldLifeForge>()).ToMutable(), player),
			new RelicReward(ModelDb.GetById<RelicModel>(ModelDb.GetId<RandomForgeShopRelic>()).ToMutable(), player),
			new RelicReward(ModelDb.GetById<RelicModel>(ModelDb.GetId<TezcatarasMercyRune>()).ToMutable(), player),
			new HextechWaxRelicReward(ModelDb.GetById<RelicModel>(ModelDb.GetId<Anchor>()).ToMutable(), player),
			new GoldReward(12, player)
		];
		List<Reward> rewards = [normal, .. excluded];
		Expect(!effect.TryModifyRewards(context, player, rewards, null), "inactive mercy leaves the offer alone");
		Expect(normal.IsPopulated && normal.ClaimedRelic == null && !offered.IsWax, "populated and not yet claimed");

		ActivateEnemyHexForTest(context, MonsterHexKind.TezcatarasMercy);
		Expect(context.Modifier.TryModifyRewards(player, rewards, null), "convert during the vanilla reward modification phase");
		Expect(rewards[0] is HextechWaxRelicReward wax && ReferenceEquals(wax.Relic, offered)
			&& wax.ClaimedRelic == null && offered.IsWax, "same offered relic is wax before claim");
		SequenceEqual(excluded, rewards.Skip(1), "unpopulated, forge, shop, rune, wax and gold rewards untouched");
		Expect(!context.Modifier.TryModifyRewards(player, rewards, null), "second pass does not wrap again");
		Expect(!TezcatarasMercyEnemyHex.ShouldConvertRelic(player, offered), "obtain hook has nothing left to convert");
		Expect(!ModelDb.GetById<RelicModel>(offered.Id).IsWax, "canonical relic unchanged");
	}
}
