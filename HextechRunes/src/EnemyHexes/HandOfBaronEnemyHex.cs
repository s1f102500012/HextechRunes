namespace HextechRunes;

internal sealed class HandOfBaronEnemyHex : HextechEnemyHexEffect
{
	private const decimal DamageTakenMultiplier = 0.7m;

	internal override MonsterHexKind Kind => MonsterHexKind.HandOfBaron;

	internal override decimal ModifyDamageMultiplicative(HextechEnemyHexContext context, Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
	{
		return 1m + context.TierValue(Kind, 0.10m, 0.20m, 0.30m);
	}

	internal override decimal ModifyDamageReceivedMultiplicative(HextechEnemyHexContext context, Creature target, decimal amount, ValueProp props, Creature dealer, CardModel? cardSource)
	{
		return DamageTakenMultiplier;
	}

	internal override Task ApplyCombatStartToEnemy(HextechEnemyHexContext context, Creature enemy, CombatRoom room)
	{
		// 体型小幅变大（纯视觉），和立绘上的紫色纹路一起标出受男爵强化的敌人。
		context.UpdateEnemyScale(enemy);
		return Task.CompletedTask;
	}
}
