namespace HextechRunes;

public sealed class PlateletRune : HextechRelicBase
{
	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new BlockVar(4m, ValueProp.Unpowered)
	];

	public override bool IsAvailableForPlayer(Player player)
	{
		return IsIroncladPlayer(player);
	}

	public override Task AfterCurrentHpChanged(Creature creature, decimal delta)
	{
		if (creature != Owner.Creature
			|| delta >= 0m
			|| Owner.Creature.IsDead
			|| !CombatManager.Instance.IsPartOfPlayerTurn(Owner))
		{
			return Task.CompletedTask;
		}

		decimal block = Math.Floor(-delta) * DynamicVars.Block.BaseValue;
		if (block <= 0m)
		{
			return Task.CompletedTask;
		}

		Flash();
		return CreatureCmd.GainBlock(Owner.Creature, block, ValueProp.Unpowered, null);
	}
}
