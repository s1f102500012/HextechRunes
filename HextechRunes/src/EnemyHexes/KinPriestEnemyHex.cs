namespace HextechRunes;

/// <summary>升级：同族神官：战斗开始时，所有玩家获得虚弱和脆弱。</summary>
internal sealed class KinPriestEnemyHex : HextechEnemyHexEffect
{
	internal override MonsterHexKind Kind => MonsterHexKind.KinPriest;

	internal override async Task ApplyCombatStartPlayerDebuffs(HextechEnemyHexContext context, CombatRoom room, IReadOnlyList<Creature> players)
	{
		// 只给玩家本人，不给奥斯提等随从。
		Creature[] targets = players.Where(static creature => creature.IsPlayer).ToArray();
		if (targets.Length == 0)
		{
			return;
		}

		int stacks = context.TierValue(Kind, 2, 3, 4);
		await PowerCmd.Apply<WeakPower>(targets, stacks, null, null);
		await PowerCmd.Apply<FrailPower>(targets, stacks, null, null);
	}
}
