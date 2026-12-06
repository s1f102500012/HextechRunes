namespace HextechRunes;

public sealed class NeutralizeUpgradeRune : CardUpgradeRuneBase<Neutralize>
{
	internal override bool GrantsCardOnPickup => false;

	protected override IEnumerable<IHoverTip> ExtraHoverTips =>
	[
		.. base.ExtraHoverTips,
		HoverTipFactory.FromCard<Suppress>(),
		HoverTipFactory.FromPower<WeakPower>(),
		HoverTipFactory.FromPower<StrengthPower>()
	];

	internal override bool MeetsCardAvailabilityRequirement(IEnumerable<CardModel> deckCards)
	{
		return deckCards.Any(IsSupportedCard);
	}

	protected override bool IsAvailableForCharacter(Player player)
	{
		return IsSilentPlayer(player);
	}

	// 按这张牌实际给上的虚弱层数扣力量：被人工制品挡掉的虚弱不触发，被其他效果放大的虚弱按放大后的层数算。
	// 扣的是非临时力量，本身也是负面效果，照常会被人工制品抵消。
	public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
	{
		if (power is not WeakPower
			|| amount <= 0m
			|| cardSource == null
			|| !IsOwnedCard(cardSource)
			|| !IsSupportedCard(cardSource)
			|| Owner.Creature.IsDead
			|| power.Owner.IsDead
			|| power.Owner.Side == Owner.Creature.Side)
		{
			return;
		}

		Creature enemy = power.Owner;
		Flash([enemy]);
		await PowerCmd.Apply<StrengthPower>(enemy, -Math.Floor(amount), Owner.Creature, cardSource);
	}

	private static bool IsSupportedCard(CardModel card)
	{
		return card is Neutralize or Suppress;
	}
}
