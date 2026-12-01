using MegaCrit.Sts2.Core.Models.Monsters;

namespace HextechRunes;

public sealed class HandOfBaronRune : HextechRelicBase
{
	private const decimal DamageMultiplierValue = 1.3m;
	private const decimal DamageBonusPercentValue = (DamageMultiplierValue - 1m) * 100m;
	private const decimal DamageTakenMultiplierValue = 0.7m;
	private const decimal DamageReductionPercentValue = (1m - DamageTakenMultiplierValue) * 100m;

	/// <summary>持有者体型增量（纯视觉），由 <see cref="HextechPlayerBodyScaleHelper"/> 汇总；敌方同名海克斯共用。</summary>
	internal const float BodyScaleDelta = 0.15f;

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new DynamicVar("DamageMultiplier", DamageMultiplierValue),
		new DynamicVar("DamageTakenMultiplier", DamageTakenMultiplierValue),
		new DynamicVar("DamageBonusPercent", DamageBonusPercentValue),
		new DynamicVar("DamageReductionPercent", DamageReductionPercentValue)
	];

	public override Task AfterObtained()
	{
		HextechPlayerBodyScaleHelper.Update(Owner);
		return Task.CompletedTask;
	}

	public override Task AfterRoomEntered(AbstractRoom room)
	{
		HextechPlayerBodyScaleHelper.Update(Owner);
		return Task.CompletedTask;
	}

	public override decimal ModifyDamageMultiplicativeCompat(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
	{
		if (IsDamageFromOwnerToEnemyOrPreview(target, dealer, cardSource))
		{
			return DynamicVars["DamageMultiplier"].BaseValue;
		}

		return IsEnemyDamageToOwnerOrOsty(target, dealer) ? DynamicVars["DamageTakenMultiplier"].BaseValue : 1m;
	}

	/// <summary>
	/// 敌人打向持有者或其奥斯提的伤害。原版先按被攻击者算倍率，未被格挡的部分再转给奥斯提，
	/// 所以打向持有者的伤害只在这里减一次；直接以奥斯提为目标的伤害单独覆盖。
	/// </summary>
	private bool IsEnemyDamageToOwnerOrOsty(Creature? target, Creature? dealer)
	{
		return target != null
			&& dealer?.Side == CombatSide.Enemy
			&& (target == Owner.Creature || IsOstyOf(Owner, target));
	}

	/// <summary>该生物是否是这名玩家的奥斯提（减伤与立绘纹路共用）。</summary>
	internal static bool IsOstyOf(Player? owner, Creature? creature)
	{
		return owner != null && creature?.Monster is Osty && creature.PetOwner == owner;
	}
}
