#if STS2_113_OR_NEWER
namespace HextechRunes;

public sealed partial class UnbrokenSongRune
{
	// 上次检查时持有的旋律音节（位掩码，下标同 HextechGrantedMelodies.MelodyTags）。按持有者回合号懒清零（同弦外之音：持有者自己的额外回合重置、队友的不重置）。
	// 只在钩子里推进，各端一致；战斗内状态，不存档。
	private int _seenMelodyMaskThisTurn;

	protected override IEnumerable<IHoverTip> ExtraHoverTips =>
	[
		HoverTipFactory.FromPower<StretchPower>(),
		HoverTipFactory.Static(StaticHoverTip.WahMelody),
		HoverTipFactory.Static(StaticHoverTip.ChoMelody),
		HoverTipFactory.Static(StaticHoverTip.KiMelody)
	];

	private void ResetSeenMelodiesThisTurn()
	{
		_seenMelodyMaskThisTurn = 0;
	}

	// 文案“每当你获得旋律时”按音节检测新出现：这次检查时持有、上次检查时不持有的音节各算一次获得，一张牌带来几种就一次给几份。
	// 持有只会在出牌结算完或回合开始前直接给予时增加，所以在这两处检查（嵌套出牌各自在自己的 AfterCardPlayed 里先记掉，外层不重复算）；
	// 开嗓回合开始检查时三种都已持有，一次给三份。失去全部旋律后再获得是否重新计，只由 NextSeenMelodyMask 决定。
	// 出牌后获得的拉伸不会被这张牌扣掉：原版拉伸按出牌开始时的层数整笔扣除。
	public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
	{
		return player == Owner ? TryGainStretchForNewMelodies(choiceContext) : Task.CompletedTask;
	}

	public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		return cardPlay.Player == Owner ? TryGainStretchForNewMelodies(choiceContext) : Task.CompletedTask;
	}

	private async Task TryGainStretchForNewMelodies(PlayerChoiceContext choiceContext)
	{
		EnsureTurnScopedStateCurrent(ResetSeenMelodiesThisTurn);
		if (Owner.Creature.IsDead
			|| !HextechGrantedMelodies.IsOwnersSideTurn(Owner)
			|| !IsFoolPlayer(Owner))
		{
			return;
		}

		int held = HextechGrantedMelodies.HeldMelodyMask(Owner);
		int newMelodies = held & ~_seenMelodyMaskThisTurn;
		// 先记账再结算：施加拉伸的钩子链里即使再次进入本方法，也不会重复奖励同一种旋律。
		_seenMelodyMaskThisTurn = NextSeenMelodyMask(_seenMelodyMaskThisTurn, held);
		int stretch = DynamicVars["StretchPower"].IntValue;
		if (newMelodies == 0 || stretch <= 0)
		{
			return;
		}

		Flash();
		await PowerCmd.Apply<StretchPower>(choiceContext, Owner.Creature, stretch * HextechGrantedMelodies.MelodyMaskCount(newMelodies), Owner.Creature, null);
	}

	// 失去全部旋律后再获得算不算新获得，只在这里决定。当前口径（用户裁决）：跟随原版 0.115.0“失去后再打出算第一次”，
	// 只记住此刻仍持有的音节，失去的音节再获得会再给拉伸。改成返回 seen | held 即为“每种每回合至多一次”（同弦外之音）。
	// 0.114.0 没有失去旋律（0.111.0 没有愚者，不编译本文件），持有只增不减，两种写法结果相同。
	private static int NextSeenMelodyMask(int seen, int held)
	{
		return held;
	}
}
#endif
