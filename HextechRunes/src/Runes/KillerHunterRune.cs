namespace HextechRunes;

public sealed class KillerHunterRune : HextechRelicBase
{
	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new DynamicVar("TemporaryStat", 1m)
	];

	protected override IEnumerable<IHoverTip> ExtraHoverTips =>
	[
		HoverTipFactory.FromPower<StrengthPower>(),
		HoverTipFactory.FromPower<DexterityPower>()
	];

	public override bool IsAvailableForPlayer(Player player)
	{
		return IsSilentPlayer(player);
	}

	public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay cardPlay)
	{
		if (!IsOwnedCard(cardPlay.Card) || Owner.Creature.IsDead || Owner.Creature.CombatState == null)
		{
			return;
		}

		Flash();
		await PowerCmd.Apply<HextechKillerHunterTemporaryStrengthPower>(Owner.Creature, DynamicVars["TemporaryStat"].BaseValue, Owner.Creature, cardPlay.Card);
		await PowerCmd.Apply<HextechKillerHunterTemporaryDexterityPower>(Owner.Creature, DynamicVars["TemporaryStat"].BaseValue, Owner.Creature, cardPlay.Card);
	}
}
