namespace HextechRunes;

public sealed class VampireCrawlerRune : HextechRelicBase
{
	public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay cardPlay)
	{
		if (!ShouldCopyPlayedPowerToDiscard(cardPlay)
			|| Owner.Creature.CombatState is not HextechCombatState combatState)
		{
			return;
		}

		CardModel copy = combatState.CloneCard(cardPlay.Card);
		CardPileAddResult result = await CardPileCmd.Add(copy, PileType.Discard, CardPilePosition.Bottom, this);
		NotifyClonedPileAdd(result);
		Flash();
	}

	private bool ShouldCopyPlayedPowerToDiscard(CardPlay cardPlay)
	{
		CardModel card = cardPlay.Card;
		return !CombatManager.Instance.IsOverOrEnding
			&& card.Owner == Owner
			&& !card.IsDupe
			&& card.Type == CardType.Power
			&& card.Pile?.Type == PileType.Play
			&& cardPlay.ResultPile == PileType.None
			&& cardPlay.IsLastInSeries;
	}
}
