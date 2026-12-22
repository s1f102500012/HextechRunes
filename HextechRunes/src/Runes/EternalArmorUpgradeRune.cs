namespace HextechRunes;

/// <summary>
/// 升级：永恒铠甲——打出永恒铠甲后,本场战斗内覆甲在回合开始时不再减少。
/// 以"本场永恒铠甲生效过"为开关，将覆甲的负向变化归零。
/// 固态时间在开战时直接结算存入的能力牌，不派发出牌钩子，所以除了出牌，持有者的永恒铠甲给出覆甲时也打开开关。
/// </summary>
public sealed class EternalArmorUpgradeRune : CardUpgradeRuneBase<EternalArmor>
{
	private bool _activeThisCombat;

	protected override IEnumerable<IHoverTip> ExtraHoverTips =>
	[
		.. base.ExtraHoverTips,
		HoverTipFactory.FromPower<PlatingPower>()
	];

	protected override bool IsAvailableForCharacter(Player player)
	{
		return true;
	}

	public override Task BeforeCombatStart()
	{
		_activeThisCombat = false;
		return Task.CompletedTask;
	}

	public override Task AfterCombatEnd(CombatRoom room)
	{
		_activeThisCombat = false;
		return Task.CompletedTask;
	}

	public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay cardPlay)
	{
		ActivateFrom(cardPlay.Card);
		return Task.CompletedTask;
	}

	public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
	{
		if (power is PlatingPower && amount > 0m)
		{
			ActivateFrom(cardSource);
		}

		return Task.CompletedTask;
	}

	private void ActivateFrom(CardModel? card)
	{
		if (!_activeThisCombat && card is EternalArmor && IsOwnedCard(card))
		{
			_activeThisCombat = true;
			Flash();
		}
	}

	public override bool TryModifyPowerAmountReceived(PowerModel canonicalPower, Creature target, decimal amount, Creature? applier, out decimal modifiedAmount)
	{
		modifiedAmount = amount;
		if (!_activeThisCombat
			|| target != Owner.Creature
			|| canonicalPower is not PlatingPower
			|| amount >= 0m)
		{
			return false;
		}

		modifiedAmount = 0m;
		Flash();
		return true;
	}
}
