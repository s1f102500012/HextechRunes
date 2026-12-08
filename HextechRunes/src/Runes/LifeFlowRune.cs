namespace HextechRunes;

public sealed class LifeFlowRune : HextechRelicBase
{
	// 文案写的是字面值（5%），改数值要同步九语言。
	private const decimal HealPercentValue = 0.05m;

	[SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
	public int SavedProcsThisTurn
	{
		get => 0;
		set { } // 旧存档仍可能包含该字段；新版不再限制每回合触发次数。
	}

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new DynamicVar("HealPercent", HealPercentValue)
	];

	public override bool IsAvailableForPlayer(Player player)
	{
		return IsIroncladPlayer(player);
	}

	public override Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
	{
		if (!IsOwnedCard(card) || Owner.Creature.IsDead)
		{
			return Task.CompletedTask;
		}

		int healAmount = Math.Max(1, FloorToInt(Owner.Creature.MaxHp * DynamicVars["HealPercent"].BaseValue));
		Flash();
		return CreatureCmd.Heal(Owner.Creature, healAmount);
	}
}
