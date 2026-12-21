namespace HextechRunes;

internal sealed class TezcatarasMercyEnemyHex : HextechEnemyHexEffect
{
	private const int CombatInterval = 4;

	internal override MonsterHexKind Kind => MonsterHexKind.TezcatarasMercy;

	internal override async Task AfterCombatVictory(HextechEnemyHexContext context, CombatRoom room)
	{
		if (!context.Modifier.IncrementEnemyTezcatarasMercyCombatCounter(CombatInterval))
		{
			return;
		}

		foreach (Player player in context.RunState.Players.OrderBy(static player => player.NetId))
		{
			RelicModel? relic = player.Relics.FirstOrDefault(static relic => relic.IsWax && !relic.IsMelted);
			if (relic != null)
			{
				await RelicCmd.Melt(relic);
			}
		}
	}

	internal override bool TryModifyRewards(HextechEnemyHexContext context, Player player, List<Reward> rewards, AbstractRoom? room)
	{
		bool modified = false;
		for (int i = 0; i < rewards.Count; i++)
		{
			// ModifyRewards 在 Populate 之后、领取之前运行，ClaimedRelic 要到 Obtain 完成才赋值。
			// 自定义奖励保留自己的领取和存读逻辑，仍由原有 Obtain 补丁处理。
			if (rewards[i] is not RelicReward { IsPopulated: true, ClaimedRelic: null, Relic: { } relic } relicReward
				|| relicReward.GetType() != typeof(RelicReward))
			{
				continue;
			}

			if (ShouldConvertRelic(player, relic))
			{
				rewards[i] = new HextechWaxRelicReward(relic, player);
				modified = true;
			}
		}

		return modified;
	}

	internal static bool ShouldConvertRelic(Player player, RelicModel? relic)
	{
		return relic != null
			&& !relic.IsWax
			&& !HextechCatalog.IsHextechRelic(relic)
			&& !HextechCatalog.IsHextechForgeRelic(relic)
			&& !HextechCatalog.IsHextechShopRelic(relic)
			&& IsActiveFor(player);
	}

	private static bool IsActiveFor(Player player)
	{
		return player.RunState is RunState runState
			&& HextechMayhemModifier.FindIn(runState) is HextechMayhemModifier modifier
			&& modifier.HasActiveMonsterHex(MonsterHexKind.TezcatarasMercy);
	}
}
