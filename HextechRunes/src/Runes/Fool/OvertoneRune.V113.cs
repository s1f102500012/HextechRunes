#if STS2_113_OR_NEWER
namespace HextechRunes;

public sealed partial class OvertoneRune
{
	// 本回合已经给过能量的旋律音节（位掩码，下标同 HextechGrantedMelodies.MelodyTags）。按持有者回合号懒清零（基类按战斗状态与持有者 TurnNumber 判断，
	// 持有者自己的额外回合重置、队友的不重置）。只在钩子里推进，各端一致；战斗内状态，不存档。
	private int _rewardedMelodyMaskThisTurn;

	protected override IEnumerable<IHoverTip> ExtraHoverTips =>
	[
		HoverTipFactory.Static(StaticHoverTip.WahMelody),
		HoverTipFactory.Static(StaticHoverTip.ChoMelody),
		HoverTipFactory.Static(StaticHoverTip.KiMelody)
	];

	private void ResetRewardedMelodiesThisTurn()
	{
		_rewardedMelodyMaskThisTurn = 0;
	}

	// 文案“每回合首次获得每种旋律时”按音节记账：此刻持有、本回合还没奖励过的音节各给一次能量，一张牌带来几种就一次给几份。
	// 持有只会在出牌结算完（历史先记 CardPlayFinished 再调 AfterCardPlayed）或开嗓直接给予（抽起手牌之前已生效）时增加，所以在这两处检查；
	// 开嗓回合开始检查时三种都已持有，一次奖励三份，之后本回合不再给。
	// 0.115.0 起失去全部旋律（MelodyCmd.LoseAll）后持有会清空，已奖励的音节不回退：失去后再获得同一种不再给，每种每回合至多一次。
	public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
	{
		return player == Owner ? TryGainEnergyForNewMelodies() : Task.CompletedTask;
	}

	public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		return cardPlay.Player == Owner ? TryGainEnergyForNewMelodies() : Task.CompletedTask;
	}

	private async Task TryGainEnergyForNewMelodies()
	{
		EnsureTurnScopedStateCurrent(ResetRewardedMelodiesThisTurn);
		if (Owner.Creature.IsDead
			|| !HextechGrantedMelodies.IsOwnersSideTurn(Owner)
			|| !IsFoolPlayer(Owner))
		{
			return;
		}

		int newMelodies = HextechGrantedMelodies.HeldMelodyMask(Owner) & ~_rewardedMelodyMaskThisTurn;
		if (newMelodies == 0)
		{
			return;
		}

		// 先记账再结算：获得能量的钩子链里即使再次进入本方法，也不会重复奖励同一种旋律。
		_rewardedMelodyMaskThisTurn |= newMelodies;
		Flash();
		await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue * HextechGrantedMelodies.MelodyMaskCount(newMelodies), Owner);
	}
}
#endif
