namespace HextechRunes;

internal sealed class PhantasmalGardenerEnemyHex : HextechEnemyHexEffect
{
	internal override MonsterHexKind Kind => MonsterHexKind.PhantasmalGardener;

	internal override Task ApplyCombatStartToEnemy(HextechEnemyHexContext context, Creature enemy, CombatRoom room)
	{
		// 百分比先换成 decimal 再乘：最大生命 × 百分比按 int 相乘在约 1.8 亿生命以上会回绕。
		int skittish = HextechEnemyHexContext.FractionOfMaxHp(enemy, context.TierValue(Kind, 8, 10, 12) / 100m);
		return HextechEnemyPowerScalingHooks.Apply<SkittishPower>(enemy, skittish, enemy, null);
	}
}
