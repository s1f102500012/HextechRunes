namespace HextechRunes;

/// <summary>
/// 0.114.0↔0.115.0 直接调用类 API 与私有成员名差异的集中适配（愚者旋律查询见只在 0.114.0 及以上编译的 HextechMelodyCompat）。
/// 共享代码不写行内 #if，版本差异都收在这里。
/// </summary>
internal static class HextechV115ApiCompat
{
	// AttackCommand 的单体目标：0.114.0 及更早是私有字段 Creature? _singleTarget；
	// 0.115.0 改成自动属性 public Creature? SingleTarget { get; private set; }，按编译器生成的后备字段读写，语义不变。
	internal const string AttackCommandSingleTargetFieldName =
#if STS2_115_OR_NEWER
		"<SingleTarget>k__BackingField";
#else
		"_singleTarget";
#endif

	/// <summary>
	/// 中毒每跳的血条预测：0.115.0 起原版 <c>PoisonPower.CalculateTotalDamageNextTurn</c> 在 <c>Hook.ModifyDamage</c> 之后
	/// 再走一次 <c>CreatureCmd.GetDamageResultsPreview(..., DamagePreviewTiming.Poison)</c>（硬化外壳、无实体、缓冲等按失血修正），
	/// 取各结果的 <c>TotalDamage + OverkillDamage</c> 之和；更早的版本没有这一步，原样返回。只读试算，不改实际结算。
	/// </summary>
	internal static decimal PreviewPoisonTickDamage(IRunState runState, HextechCombatState combatState, Creature target, decimal damage, ValueProp props)
	{
#if STS2_115_OR_NEWER
		return CreatureCmd.GetDamageResultsPreview(runState, combatState, target, damage, props, null, null, DamagePreviewTiming.Poison)
			.Sum(static result => result.TotalDamage + result.OverkillDamage);
#else
		return damage;
#endif
	}
}
