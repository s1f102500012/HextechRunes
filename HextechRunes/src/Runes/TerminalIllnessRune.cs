using MegaCrit.Sts2.Core.Hooks;

namespace HextechRunes;

public sealed class TerminalIllnessRune : HextechRelicBase
{
	protected override IEnumerable<IHoverTip> ExtraHoverTips =>
	[
		HoverTipFactory.FromPower<PoisonPower>()
	];

	public override bool IsAvailableForPlayer(Player player) => IsSilentPlayer(player);

	public override bool TryModifyPowerAmountReceived(PowerModel canonicalPower, Creature target, decimal amount, Creature? applier, out decimal modifiedAmount)
	{
		modifiedAmount = amount;
		if (Owner.Creature.IsDead
			|| target.Side != CombatSide.Enemy
			|| canonicalPower is not PoisonPower
			|| amount != -1m
			|| applier != null)
		{
			return false;
		}

		modifiedAmount = 0m;
		return true;
	}

	public override Task AfterModifyingPowerAmountReceived(PowerModel power)
	{
		Flash();
		return Task.CompletedTask;
	}

	// 血条上的中毒预测：持有时中毒不降层，每跳都按当前层数算，所以照原版循环（次数、伤害属性、ModifyDamage）整体重算。
	// 0.115.0 起原版每跳在 ModifyDamage 之后再走一次 DamagePreviewTiming.Poison 的失血试算，这里经兼容层跟着补上；
	// 只改预测返回值，不碰实际结算。照抄了原版方法体，所以纳入原版拷贝守卫。
	[HarmonyPatch(typeof(PoisonPower), nameof(PoisonPower.CalculateTotalDamageNextTurn), new Type[0])]
	[HextechPatch("rune.terminal-illness", "绝症", Rune = typeof(TerminalIllnessRune), CopiesVanillaLogic = true)]
	private static class TerminalIllnessPatch
	{
		[HarmonyPostfix]
		private static void Postfix(PoisonPower __instance, ref int __result)
		{
			HextechCombatState? combatState = __instance.Owner.CombatState;
			if (combatState == null
				|| __instance.Owner.Side != CombatSide.Enemy
				|| !combatState.Players.Any(static player =>
					player.Creature.IsAlive && player.GetRelic<TerminalIllnessRune>() != null))
			{
				return;
			}

			int triggerCount = Math.Min(
				__instance.Amount,
				1 + combatState
					.GetOpponentsOf(__instance.Owner)
					.Where(static creature => creature.IsAlive)
					.Sum(static creature => creature.GetPowerAmount<AccelerantPower>()));
			decimal totalDamage = 0m;
			for (int i = 0; i < triggerCount; i++)
			{
				decimal damage = HextechRuneApiCompat.ModifyDamage(
					combatState.RunState,
					combatState,
					__instance.Owner,
					null,
					__instance.Amount,
					ValueProp.Unblockable | ValueProp.Unpowered,
					null,
					ModifyDamageHookType.All,
					CardPreviewMode.None);
				totalDamage += HextechV115ApiCompat.PreviewPoisonTickDamage(
					combatState.RunState,
					combatState,
					__instance.Owner,
					damage,
					ValueProp.Unblockable | ValueProp.Unpowered);
			}

			__result = (int)totalDamage;
		}
	}
}
