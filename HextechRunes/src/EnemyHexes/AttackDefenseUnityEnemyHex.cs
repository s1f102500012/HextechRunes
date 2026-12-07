using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;

namespace HextechRunes;

/// <summary>
/// 攻防一体（敌方，棱彩）：敌人的下一次行动含攻击时，补一个“获得等量格挡”的意图，行动结束后执行。
/// 补意图与执行沿用怪物升级的公共流程（HextechCombatHooks.MonsterUpgrades）；格挡量的口径见
/// <see cref="HextechCombatHooks.ResolveAttackDefenseUnityBlock"/>。
/// </summary>
internal sealed class AttackDefenseUnityEnemyHex : HextechEnemyHexEffect
{
	internal override MonsterHexKind Kind => MonsterHexKind.AttackDefenseUnity;
}

/// <summary>
/// 攻防一体补的格挡意图。继承原版 DefendIntent：意图类型、图标、标题与原版格挡意图一致，
/// 其他按“含格挡”判断的意图（升级：拳击构装体）会把它算进去。
/// 记住同一行动里的原版攻击意图，显示与执行都从它们现算，不缓存数值。
/// </summary>
internal sealed class AttackDefenseUnityBlockIntent(Creature source, AttackIntent[] attacks) : DefendIntent
{
	internal Creature Source => source;

	internal IReadOnlyList<AttackIntent> Attacks => attacks;

	internal int ResolveBlock()
	{
		return HextechCombatHooks.ResolveAttackDefenseUnityBlock(source, attacks);
	}

	public override LocString GetIntentLabel(IEnumerable<Creature> targets, Creature owner)
	{
		LocString label = new("intents", "HEXTECH_BLOCK.label");
		label.Add("Amount", ResolveBlock());
		return label;
	}

	protected override LocString GetIntentDescription(IEnumerable<Creature> targets, Creature owner)
	{
		LocString description = new("intents", "HEXTECH_BLOCK.description");
		description.Add("Amount", ResolveBlock());
		return description;
	}
}
