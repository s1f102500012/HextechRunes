#if STS2_113_OR_NEWER && !STS2_115_OR_NEWER
namespace HextechRunes;

// 0.114.0：照原版 ViolentChordPower.AfterCardPlayed，对此刻可被攻击的所有敌人造成伤害。0.115.0 见 ViolentChordUpgradeRune.Damage.V115.cs。
public sealed partial class ViolentChordUpgradeRune
{
	private Task DealViolentChordDamage(PlayerChoiceContext context, HextechCombatState combatState, decimal amount)
	{
		return CreatureCmd.Damage(context, combatState.HittableEnemies, amount, ValueProp.Unpowered, Owner.Creature);
	}
}
#endif
