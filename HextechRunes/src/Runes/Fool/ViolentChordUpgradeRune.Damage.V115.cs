#if STS2_115_OR_NEWER
namespace HextechRunes;

// 0.115.0：照原版 ViolentChordPower.AfterCardPlayed，从此刻可被攻击的敌人里用 RunState.Rng.CombatTargets 随机挑一个，挑不到（没有可攻击的敌人）就不打。
// 每次结算各抽一次，抽之前重新取可攻击的敌人（上一次可能已经打死目标）。CombatTargets 是联机共享的随机流，
// 抽取次数只取决于各端一致的出牌历史与战场，钩子顺序也一致，所以两端抽到同一个目标；空列表不推进随机流，与原版相同。
public sealed partial class ViolentChordUpgradeRune
{
	private async Task DealViolentChordDamage(PlayerChoiceContext context, HextechCombatState combatState, decimal amount)
	{
		Creature? target = Owner.RunState.Rng.CombatTargets.NextItem(combatState.HittableEnemies);
		if (target != null)
		{
			await CreatureCmd.Damage(context, target, amount, ValueProp.Unpowered, Owner.Creature);
		}
	}
}
#endif
