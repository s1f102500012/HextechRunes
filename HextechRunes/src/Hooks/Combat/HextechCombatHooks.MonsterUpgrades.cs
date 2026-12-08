using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace HextechRunes;

internal static partial class HextechCombatHooks
{
	private static bool TryGetLivingEnemyHexModifier(
		Creature creature,
		MonsterHexKind kind,
		[NotNullWhen(true)] out HextechMayhemModifier? modifier)
	{
		modifier = null;
		return !creature.IsDead && TryGetActiveEnemyHexModifier(creature, kind, out modifier);
	}

	private static void AddMonsterUpgradeIntents(MonsterModel monster, MoveState move, bool rollTheft)
	{
		Creature creature = monster.Creature;
		if (creature.Side != CombatSide.Enemy
			|| creature.IsDead
			|| MoveStateIntentsField == null
			|| HextechMayhemModifier.FindIn(creature.CombatState?.RunState) is not HextechMayhemModifier modifier)
		{
			return;
		}

		HextechEnemyHexContext context = new(modifier);
		bool strength = context.IsActive(MonsterHexKind.CeremonialBeast);
		bool theft = context.IsActive(MonsterHexKind.ThievingHopper);
		int dazed = context.IsActive(MonsterHexKind.Chomper) ? ChomperEnemyHex.GetDazedCount(context) : 0;
		int artifact = context.IsActive(MonsterHexKind.PunchConstruct) ? PunchConstructEnemyHex.ArtifactStacks : 0;
		int burn = context.IsActive(MonsterHexKind.MechaKnight) ? MechaKnightEnemyHex.BurnCount : 0;
		bool block = context.IsActive(MonsterHexKind.AttackDefenseUnity);
		if (!strength && !theft && dazed <= 0 && artifact <= 0 && burn <= 0 && !block)
		{
			return;
		}

		// 原版没有改写意图的 Hook；保留行动对象及原委托，避免破坏怪物状态机的引用判定。
		bool planTheft = rollTheft
			&& theft
			&& ThievingHopperEnemyHex.CanPlanTheft(creature, context)
			&& ThievingHopperEnemyHex.IsBelowTheftThreshold(creature);
		int strengthAmount = strength ? context.TierValue(MonsterHexKind.CeremonialBeast, 1, 2, 3) : 0;
		MoveStateIntentsField.SetValue(move, ComposeMonsterUpgradeIntents(move.Intents, creature, strengthAmount, planTheft, dazed, artifact, burn, block));
	}

	/// <summary>偷窃草蜢：把偷牌意图补进当前已显示的下一次行动并刷新意图显示。</summary>
	internal static async Task PlanThievingHopperTheftNow(MonsterModel monster)
	{
		MoveState move = monster.NextMove;
		if (move.Intents.Any(static intent => intent is ThievingHopperTheftIntent))
		{
			return;
		}

		AddMonsterUpgradeIntents(monster, move, rollTheft: true);
		if (!move.Intents.Any(static intent => intent is ThievingHopperTheftIntent)
			|| monster.Creature.CombatState is not { } combatState
			|| NCombatRoom.Instance?.GetCreatureNode(monster.Creature) is not { } node)
		{
			return;
		}

		try
		{
			await node.UpdateIntent(combatState.Allies);
		}
		catch (ObjectDisposedException ex)
		{
			HextechLog.Warn("ThievingHopper", $"Intent refresh skipped: {ex.Message}");
		}
	}

	/// <summary>
	/// 单次组合、固定顺序：先剔除本模组补过的全部意图（重新组合不累加），再按下面的顺序各补至多一次。
	/// 补出来的意图也参与后续“含攻击 / 含格挡 / 不含攻击”的判定（用户裁决），但每种只补一次、只看排在它前面的结果，
	/// 不会递归。目前只有攻防一体补的是格挡意图（DefendIntent），会让后面的拳击构装体判定为“含格挡”；
	/// 力量、偷窃、晕眩、人工制品、灼伤都不是攻击或格挡意图，不改变其他判定。
	/// </summary>
	internal static AbstractIntent[] ComposeMonsterUpgradeIntents(
		IReadOnlyList<AbstractIntent> original,
		Creature source,
		int strength,
		bool theft,
		int dazed = 0,
		int artifact = 0,
		int burn = 0,
		bool block = false)
	{
		List<AbstractIntent> intents = original
			.Where(static intent => intent is not CeremonialBeastStrengthIntent
				and not ThievingHopperTheftIntent
				and not ChomperDazedIntent
				and not PunchConstructArtifactIntent
				and not MechaKnightBurnIntent
				and not AttackDefenseUnityBlockIntent)
			.ToList();

		// 逃跑行动执行完敌人已离场、失去战斗归属，附加的效果结算不了；下面除偷窃外都不补在逃跑行动上，免得显示了却不生效。
		bool escapes = intents.Any(static intent => intent is EscapeIntent);

		// 攻防一体：排在最前，补在含攻击的行动上，格挡量由同一行动的攻击意图现算。
		if (block && !escapes)
		{
			AttackIntent[] attackIntents = intents.OfType<AttackIntent>().ToArray();
			if (attackIntents.Length > 0)
			{
				intents.Add(new AttackDefenseUnityBlockIntent(source, attackIntents));
			}
		}

		// 以下判定按当前已组合的意图（含上面补的）计算。
		bool attacks = intents.Any(static intent => intent is AttackIntent);
		if (strength > 0 && attacks)
		{
			intents.Add(new CeremonialBeastStrengthIntent(source, strength));
		}

		if (theft)
		{
			intents.Add(new ThievingHopperTheftIntent(source));
		}

		// 升级：啃咬机：只补在不含攻击的行动上。
		if (dazed > 0 && !attacks && !escapes)
		{
			intents.Add(new ChomperDazedIntent(source, dazed));
		}

		// 升级：拳击构装体：只补在含格挡的行动上；攻防一体补的格挡意图也算。
		if (artifact > 0 && !escapes && intents.Any(static intent => intent is DefendIntent))
		{
			intents.Add(new PunchConstructArtifactIntent(source, artifact));
		}

		// 升级：机甲骑士：只补在含攻击的行动上。
		if (burn > 0 && attacks && !escapes)
		{
			intents.Add(new MechaKnightBurnIntent(source, burn));
		}

		return intents.ToArray();
	}

	/// <summary>
	/// 攻防一体的格挡量：同一行动里各攻击意图“显示的总伤害”（单段伤害 × 段数）之和。
	/// 单段伤害照原版 AttackIntent.GetSingleDamage 的算法（DamageCalc 白值经 Hook.ModifyDamage，ValueProp.Move，无预览模式），
	/// 但不取本机玩家：原版只按 LocalContext 的玩家算，联机时各端显示可能不同，而格挡是共享结算，必须各端一致。
	/// 这里对每名存活玩家各算一次取最大值（单人时就是原版显示的数）；没有存活玩家时用白值。
	/// 敌方双刀流生效时按它显示与实战共用的换算（白值减半向上取整、段数翻倍）计算，和头顶显示的总伤害一致。
	/// 只计算、不改状态，意图显示与 PerformMove 前缀快照都调用它。
	/// </summary>
	internal static int ResolveAttackDefenseUnityBlock(Creature source, IReadOnlyList<AttackIntent> attacks)
	{
		int total = 0;
		foreach (AttackIntent attack in attacks)
		{
			AttackIntent shown = DualWieldFieldsAvailable && TryCreateDualWieldIntent(attack, source, out DualWieldAttackIntent? transformed)
				? transformed
				: attack;
			if (shown.DamageCalc is not { } damageCalc)
			{
				continue;
			}

			total += ResolveSingleAttackDamageForAllPlayers(source, damageCalc()) * Math.Max(1, shown.Repeats);
		}

		return total;
	}

	private static int ResolveSingleAttackDamageForAllPlayers(Creature source, decimal white)
	{
		if (source.CombatState is not HextechCombatState combatState)
		{
			return Math.Max(0, (int)white);
		}

		decimal? best = null;
		foreach (Creature target in combatState.PlayerCreatures)
		{
			if (!target.IsPlayer || !target.IsAlive)
			{
				continue;
			}

			decimal damage = HextechRuneApiCompat.ModifyDamage(
				combatState.RunState,
				combatState,
				target,
				source,
				white,
				ValueProp.Move,
				null,
				ModifyDamageHookType.All,
				CardPreviewMode.None);
			best = best is { } current ? Math.Max(current, damage) : damage;
		}

		return Math.Max(0, (int)(best ?? white));
	}

	internal static async Task CompleteMonsterUpgradeMove(
		Task original,
		CeremonialBeastStrengthIntent? strength,
		ThievingHopperTheftIntent? theft,
		ChomperDazedIntent? dazed = null,
		PunchConstructArtifactIntent? artifact = null,
		MechaKnightBurnIntent? burn = null,
		AttackDefenseUnityBlockIntent? block = null,
		int blockAmount = 0)
	{
		await original;
		if (dazed != null)
		{
			await AddMonsterUpgradeStatusCards<Dazed>(dazed.Source, MonsterHexKind.Chomper, dazed.CardCount);
		}

		if (burn != null)
		{
			await AddMonsterUpgradeStatusCards<Burn>(burn.Source, MonsterHexKind.MechaKnight, burn.CardCount);
		}

		if (strength != null && TryGetLivingEnemyHexModifier(strength.Source, MonsterHexKind.CeremonialBeast, out _))
		{
			await PowerCmd.Apply<StrengthPower>(strength.Source, strength.Strength, strength.Source, null);
		}

		// 攻防一体：数值是行动开始前的快照（见 PerformMove 前缀），走原版获得格挡命令，格挡加成、蛋白粉奶昔等照常作用。
		if (block != null
			&& blockAmount > 0
			&& TryGetLivingEnemyHexModifier(block.Source, MonsterHexKind.AttackDefenseUnity, out _)
			&& !CombatManager.Instance.IsOverOrEnding)
		{
			await CreatureCmd.GainBlock(block.Source, blockAmount, ValueProp.Move, null);
		}

		if (artifact != null && TryGetLivingEnemyHexModifier(artifact.Source, MonsterHexKind.PunchConstruct, out _))
		{
			await PowerCmd.Apply<ArtifactPower>(artifact.Source, artifact.Stacks, artifact.Source, null);
		}

		if (theft != null && TryGetLivingEnemyHexModifier(theft.Source, MonsterHexKind.ThievingHopper, out HextechMayhemModifier? theftModifier))
		{
			await ThievingHopperEnemyHex.StealAndPlanEscape(new HextechEnemyHexContext(theftModifier), theft.Source);
		}
	}

	/// <summary>行动结束后把状态牌加入每名存活玩家的弃牌堆；敌人已死、已离场或战斗正在结束时不加。</summary>
	private static async Task AddMonsterUpgradeStatusCards<TCard>(Creature source, MonsterHexKind kind, int count)
		where TCard : CardModel
	{
		if (!TryGetLivingEnemyHexModifier(source, kind, out _)
			|| source.CombatState is not { } combatState
			|| CombatManager.Instance.IsOverOrEnding)
		{
			return;
		}

		Creature[] targets = combatState.PlayerCreatures.Where(static creature => creature.IsAlive).ToArray();
		if (targets.Length > 0)
		{
			await CardPileCmd.AddToCombatAndPreview<TCard>(targets, PileType.Discard, count, null);
		}
	}

	[HarmonyPatch(typeof(MonsterModel), nameof(MonsterModel.RollMove), typeof(IEnumerable<Creature>))]
	[HextechPatch("combat.monster-upgrades.roll-intents", "升级：仪式兽、升级：偷窃草蜢、升级：啃咬机、升级：拳击构装体、升级：机甲骑士、攻防一体")]
	private static class MonsterUpgradeRollIntentsPatch
	{
		[HarmonyPostfix]
		private static void Postfix(MonsterModel __instance) => AddMonsterUpgradeIntents(__instance, __instance.NextMove, rollTheft: true);
	}

	[HarmonyPatch(typeof(MonsterModel), nameof(MonsterModel.SetMoveImmediate), typeof(MoveState), typeof(bool))]
	[HextechPatch("combat.monster-upgrades.immediate-intents", "升级：仪式兽、升级：啃咬机、升级：拳击构装体、升级：机甲骑士、攻防一体")]
	private static class MonsterUpgradeImmediateIntentsPatch
	{
		[HarmonyPrefix]
		private static void Prefix(MonsterModel __instance, MoveState state) => AddMonsterUpgradeIntents(__instance, state, rollTheft: false);
	}

	[HarmonyPatch(typeof(MoveState), nameof(MoveState.PerformMove), typeof(IEnumerable<Creature>))]
	[HextechPatch("combat.monster-upgrades.perform-move", "升级：仪式兽、升级：偷窃草蜢、升级：啃咬机、升级：拳击构装体、升级：机甲骑士、攻防一体")]
	private static class MonsterUpgradePerformMovePatch
	{
		// 攻防一体的格挡量在原版行动开始执行之前快照：后缀运行时行动已经同步跑到第一个等待点，攻击或行动内的增减益可能已经结算。
		// 快照与此刻意图上显示的数是同一公式、同一时刻的状态。
		[HarmonyPrefix]
		private static void Prefix(MoveState __instance, out int __state)
		{
			__state = __instance.Intents.OfType<AttackDefenseUnityBlockIntent>().FirstOrDefault()?.ResolveBlock() ?? 0;
		}

		[HarmonyPostfix]
		private static void Postfix(MoveState __instance, ref Task __result, int __state)
		{
			CeremonialBeastStrengthIntent? strength = __instance.Intents.OfType<CeremonialBeastStrengthIntent>().FirstOrDefault();
			ThievingHopperTheftIntent? theft = __instance.Intents.OfType<ThievingHopperTheftIntent>().FirstOrDefault();
			ChomperDazedIntent? dazed = __instance.Intents.OfType<ChomperDazedIntent>().FirstOrDefault();
			PunchConstructArtifactIntent? artifact = __instance.Intents.OfType<PunchConstructArtifactIntent>().FirstOrDefault();
			MechaKnightBurnIntent? burn = __instance.Intents.OfType<MechaKnightBurnIntent>().FirstOrDefault();
			AttackDefenseUnityBlockIntent? block = __instance.Intents.OfType<AttackDefenseUnityBlockIntent>().FirstOrDefault();
			if (strength != null || theft != null || dazed != null || artifact != null || burn != null || block != null)
			{
				__result = CompleteMonsterUpgradeMove(__result, strength, theft, dazed, artifact, burn, block, __state);
			}
		}
	}
}
