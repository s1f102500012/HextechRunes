#if STS2_113_OR_NEWER
namespace HextechRunes;

// 获得时补 1 张暴力和弦由基类提供。
public sealed partial class ViolentChordUpgradeRune : CardUpgradeRuneBase<ViolentChord>
{
	protected override IEnumerable<IHoverTip> ExtraHoverTips =>
	[
		.. base.ExtraHoverTips,
		HoverTipFactory.FromPower<ViolentChordPower>(),
		HoverTipFactory.Static(StaticHoverTip.WahMelody),
		HoverTipFactory.Static(StaticHoverTip.ChoMelody),
		HoverTipFactory.Static(StaticHoverTip.KiMelody)
	];

	protected override bool IsAvailableForCharacter(Player player) => IsFoolPlayer(player);

	// 原版 ViolentChordPower 只在打出的牌带哇、且是本回合第一张开始结算的带哇牌（0.114.0 为 MelodyCmd.IsFirstPlayThisTurn，0.115.0 为 IsFirstPlayOfMelody，见 HextechMelodyCompat）时结算：
	// 0.114.0 对此刻可被攻击的所有敌人造成伤害，0.115.0 改为从中用 CombatTargets 随机流挑一个（没有可攻击的敌人就不打）。
	// 这里用同一判定补上啾、叽：每回合每种旋律各一次，一张牌带来几种就结算几次；哇仍由原版自己结算，不重复。
	// 数值读能力层数、命令与目标照本版本原版（无力伤害，来源是持有者，目标见 DealViolentChordDamage 的两个版本分部）。持有者没有暴力和弦能力时什么都不做。
	// 开嗓直接拥有的旋律没有出牌，不结算。
	public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay cardPlay)
	{
		int melodies = CountUpgradedMelodiesGained(cardPlay);
		for (int i = 0; i < melodies; i++)
		{
			if (Owner.Creature.IsDead
				|| Owner.Creature.CombatState is not HextechCombatState combatState
				|| Owner.Creature.GetPower<ViolentChordPower>() is not { } power)
			{
				return;
			}

			Flash();
			await DealViolentChordDamage(context, combatState, power.Amount);
		}
	}

	internal int CountUpgradedMelodiesGained(CardPlay cardPlay)
	{
		if (cardPlay.Card.Owner != Owner
			|| Owner.Creature.IsDead
			|| !IsFoolPlayer(Owner)
			|| Owner.Creature.GetPower<ViolentChordPower>() == null)
		{
			return 0;
		}

		return HextechGrantedMelodies.MelodyTags.Count(tag => tag != CardTag.Wah
			&& cardPlay.Card.Tags.Contains(tag)
			&& HextechMelodyCompat.IsFirstPlayOfMelody(cardPlay, tag));
	}
}
#endif
