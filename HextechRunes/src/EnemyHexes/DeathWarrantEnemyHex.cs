namespace HextechRunes;

/// <summary>催命符（敌方，黄金）：敌人身上每有 1 种负面效果，就获得 10% 的伤害加成。不设上限。</summary>
internal sealed class DeathWarrantEnemyHex : HextechEnemyHexEffect
{
	internal const decimal DamageBonusPerDebuffType = 0.10m;

	internal override MonsterHexKind Kind => MonsterHexKind.DeathWarrant;

	// 走敌方伤害倍率管线（同大力、重量级打击手）：意图预览与实际伤害都经 Hook.ModifyDamage，按出手者当时身上的能力实时计算。
	internal override decimal ModifyDamageMultiplicative(HextechEnemyHexContext context, Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
	{
		return dealer == null ? 1m : ResolveMultiplier(CountDebuffTypes(dealer));
	}

	internal static decimal ResolveMultiplier(int debuffTypes)
	{
		return 1m + DamageBonusPerDebuffType * Math.Max(0, debuffTypes);
	}

	/// <summary>
	/// 生物身上“按当前层数判定为负面效果”的能力种类数：同种多层只算 1 种；负数力量这类双向能力在为负时算负面效果。
	/// 不按可见性过滤（可见性对玩家相关的能力取本机视角，联机两端可能不同），原版怪物自带的负面机制能力同样计入。
	/// </summary>
	internal static int CountDebuffTypes(Creature creature)
	{
		return creature.Powers
			.Where(static power => power.Amount != 0 && power.GetTypeForAmount(power.Amount) == PowerType.Debuff)
			.Select(static power => power.GetType())
			.Distinct()
			.Count();
	}
}
