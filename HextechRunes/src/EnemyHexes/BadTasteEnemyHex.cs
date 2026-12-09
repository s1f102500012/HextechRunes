namespace HextechRunes;

internal sealed class BadTasteEnemyHex : HextechEnemyHexEffect
{
	internal const decimal HealPercent = 1m;

	internal override MonsterHexKind Kind => MonsterHexKind.BadTaste;

	internal override async Task AfterPowerAmountChanged(HextechEnemyHexContext context, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
	{
		if (!ShouldHealFrom(context, power, amount, applier, cardSource))
		{
			return;
		}

		Creature target = power.Owner;
		int heal = HealAmountFor(target.MaxHp);
		if (heal > 0)
		{
			await CreatureCmd.Heal(target, heal);
		}
	}

	internal static bool ShouldHealFrom(HextechEnemyHexContext context, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
	{
		return power is not HextechNextTurnDamagePower
			&& power.Owner?.CombatState?.RunState == context.RunState
			&& HextechEnemyPowerTriggerHelper.IsEnemyDebuffReceived(power, amount, applier, cardSource);
	}

	// 至少回复 1 点，小怪的 1% 不会被取整成 0。
	internal static int HealAmountFor(int maxHp)
	{
		return maxHp <= 0 ? 0 : Math.Max(1, (int)Math.Floor(maxHp * HealPercent / 100m));
	}
}
