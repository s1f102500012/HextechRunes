namespace HextechRunes;

public sealed class BorrowedTimeUpgradeRune : CardUpgradeRuneBase<BorrowedTime>
{
	// 按牌记录打出前的层数，不用“当前这一张”的单个标记：这张牌结算到一半、或排在本符文之前的监听者在
	// AfterCardPlayed 里自动打出别的牌时，那张牌的 BeforeCardPlayed 会先到，单个标记会被它清掉，外层就漏清。
	// 战斗内状态，不存档；没等到 AfterCardPlayed 的残留记录在战斗开始和结束时清空。
	private Dictionary<CardModel, decimal>? _borrowedTimeBeforePlay;

	protected override bool IsAvailableForCharacter(Player player)
	{
		return IsNecrobinderPlayer(player);
	}

	protected override void AfterCloned()
	{
		base.AfterCloned();
		_borrowedTimeBeforePlay = _borrowedTimeBeforePlay == null
			? null
			: new Dictionary<CardModel, decimal>(_borrowedTimeBeforePlay, ReferenceEqualityComparer.Instance);
	}

	public override Task BeforeCombatStart()
	{
		_borrowedTimeBeforePlay = null;
		return Task.CompletedTask;
	}

	public override Task AfterCombatEnd(CombatRoom room) => BeforeCombatStart();

	public override Task BeforeCardPlayed(CardPlay cardPlay)
	{
		if (cardPlay.Card.Owner == Owner && cardPlay.Card is BorrowedTime)
		{
			_borrowedTimeBeforePlay ??= new Dictionary<CardModel, decimal>(ReferenceEqualityComparer.Instance);
			_borrowedTimeBeforePlay[cardPlay.Card] = Owner.Creature.GetPowerAmount<BorrowedTimePower>();
		}

		return Task.CompletedTask;
	}

	public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay cardPlay)
	{
		if (cardPlay.Card.Owner != Owner
			|| cardPlay.Card is not BorrowedTime
			|| _borrowedTimeBeforePlay == null
			|| !_borrowedTimeBeforePlay.Remove(cardPlay.Card, out decimal beforePlay))
		{
			return;
		}

		BorrowedTimePower? borrowedTime = Owner.Creature.GetPower<BorrowedTimePower>();
		decimal excess = (borrowedTime?.Amount ?? 0m) - beforePlay;
		if (excess <= 0m)
		{
			return;
		}

		Flash();
		await PowerCmd.Apply<BorrowedTimePower>(Owner.Creature, -excess, Owner.Creature, cardPlay.Card, silent: true);
	}
}
