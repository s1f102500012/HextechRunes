namespace HextechRunes;

public sealed class VampireCrawlerRune : HextechRelicBase
{
	// 复制要晚于其他符文在 AfterCardPlayed 里对原牌的修改（无本万利减费），否则复制品是否减费取决于符文的获得顺序。
	// 原版两轮派发之间不移动打出的牌，此时能力牌仍在打出区。
	public override async Task AfterCardPlayedLate(PlayerChoiceContext context, CardPlay cardPlay)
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
