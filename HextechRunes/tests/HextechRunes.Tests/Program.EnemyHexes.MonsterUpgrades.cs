using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Rooms;

namespace HextechRunes.Tests;

internal static partial class Program
{
	[HextechTest]
	private static void MonsterUpgradeIntentsPreserveAttacksAndDoNotAccumulate()
	{
		Creature owner = (Creature)RuntimeHelpers.GetUninitializedObject(typeof(Creature));
		MultiAttackIntent attack = new(7, 3);
		BuffIntent existingBuff = new();
		AbstractIntent[] original = [attack, existingBuff];
		AbstractIntent[] upgraded = HextechCombatHooks.ComposeMonsterUpgradeIntents(original, owner, 2, true);
		Equal(4, upgraded.Length, "append one strength and one theft intent");
		Expect(!HextechCombatHooks.AreJeweledGauntletIntentsRepeatable(upgraded), "theft action transitions to escape and must not advertise a repeated action");
		Expect(ReferenceEquals(attack, upgraded[0]) && ReferenceEquals(existingBuff, upgraded[1]), "native intents preserve identity and order");
		Equal(2, upgraded.OfType<CeremonialBeastStrengthIntent>().Single().Strength, "strength amount preview");
		AbstractIntent[] rerolled = HextechCombatHooks.ComposeMonsterUpgradeIntents(upgraded, owner, 3, false);
		Equal(3, rerolled.Length, "reroll replaces own intents rather than accumulating them");
		Expect(!rerolled.OfType<ThievingHopperTheftIntent>().Any(), "failed next roll clears stale theft intent");
		AbstractIntent[] nonAttack = HextechCombatHooks.ComposeMonsterUpgradeIntents([existingBuff], owner, 3, true);
		Expect(!nonAttack.OfType<CeremonialBeastStrengthIntent>().Any(), "non-attack does not grant strength");
		Expect(nonAttack.OfType<ThievingHopperTheftIntent>().Any(), "non-attack may still steal");
		Equal(2, original.Length, "composition does not mutate other consumers' original list");
	}

	/// <summary>升级：拳击构装体：只在原版意图含格挡时补“获得人工制品”，重掷不累加，逃跑行动不补，和其他升级海克斯的意图互不干扰。</summary>
	[HextechTest]
	private static void PunchConstructAddsArtifactIntentOnlyToDefendingMoves()
	{
		Creature owner = (Creature)RuntimeHelpers.GetUninitializedObject(typeof(Creature));
		DefendIntent defend = new();
		AbstractIntent[] defending = HextechCombatHooks.ComposeMonsterUpgradeIntents([defend], owner, 0, false, artifact: 1);
		Equal(2, defending.Length, "a defending move gains one artifact intent");
		Expect(ReferenceEquals(defend, defending[0]), "the native defend intent keeps its place");
		Equal(1, defending.OfType<PunchConstructArtifactIntent>().Single().Stacks, "artifact amount preview");
		Equal(2, HextechCombatHooks.ComposeMonsterUpgradeIntents(defending, owner, 0, false, artifact: 1).Length, "reroll does not stack artifact intents");
		Equal(1, HextechCombatHooks.ComposeMonsterUpgradeIntents(defending, owner, 0, false).Length, "the intent is dropped once the hex is gone");
		Expect(!HextechCombatHooks.ComposeMonsterUpgradeIntents([new SingleAttackIntent(7)], owner, 0, false, artifact: 1).OfType<PunchConstructArtifactIntent>().Any(), "an attack without block gains nothing");
		Expect(!HextechCombatHooks.ComposeMonsterUpgradeIntents([new BuffIntent()], owner, 0, false, artifact: 1).OfType<PunchConstructArtifactIntent>().Any(), "a buff without block gains nothing");
		Expect(!HextechCombatHooks.ComposeMonsterUpgradeIntents([new DefendIntent(), new EscapeIntent()], owner, 0, false, artifact: 1).OfType<PunchConstructArtifactIntent>().Any(), "an escaping move gains nothing");

		AbstractIntent[] mixed = HextechCombatHooks.ComposeMonsterUpgradeIntents([new SingleAttackIntent(7), new DefendIntent()], owner, 2, false, dazed: 1, artifact: 1);
		Expect(mixed.OfType<CeremonialBeastStrengthIntent>().Any() && mixed.OfType<PunchConstructArtifactIntent>().Any(), "attack plus block gets both strength and artifact");
		Expect(!mixed.OfType<ChomperDazedIntent>().Any(), "Chomper still skips moves that attack");
		AbstractIntent[] pureDefend = HextechCombatHooks.ComposeMonsterUpgradeIntents([new DefendIntent()], owner, 2, false, dazed: 1, artifact: 1);
		Expect(pureDefend.OfType<ChomperDazedIntent>().Any() && pureDefend.OfType<PunchConstructArtifactIntent>().Any(), "a pure defend move gets both dazed and artifact");
	}

	/// <summary>升级：机甲骑士：只在原版意图含攻击时补“加入灼伤”，重掷不累加，逃跑行动不补，和啃咬机的晕眩互斥。</summary>
	[HextechTest]
	private static void MechaKnightAddsBurnIntentOnlyToAttackingMoves()
	{
		Creature owner = (Creature)RuntimeHelpers.GetUninitializedObject(typeof(Creature));
		SingleAttackIntent attack = new(7);
		AbstractIntent[] attacking = HextechCombatHooks.ComposeMonsterUpgradeIntents([attack], owner, 0, false, burn: 1);
		Equal(2, attacking.Length, "an attacking move gains one burn intent");
		Expect(ReferenceEquals(attack, attacking[0]), "the native attack intent keeps its place");
		Equal(1, attacking.OfType<MechaKnightBurnIntent>().Single().CardCount, "burn count preview");
		Equal(2, HextechCombatHooks.ComposeMonsterUpgradeIntents(attacking, owner, 0, false, burn: 1).Length, "reroll does not stack burn intents");
		Equal(1, HextechCombatHooks.ComposeMonsterUpgradeIntents(attacking, owner, 0, false).Length, "the intent is dropped once the hex is gone");
		Expect(!HextechCombatHooks.ComposeMonsterUpgradeIntents([new DefendIntent()], owner, 0, false, burn: 1).OfType<MechaKnightBurnIntent>().Any(), "a move without attack gains nothing");
		Expect(!HextechCombatHooks.ComposeMonsterUpgradeIntents([new SingleAttackIntent(7), new EscapeIntent()], owner, 0, false, burn: 1).OfType<MechaKnightBurnIntent>().Any(), "an escaping move gains nothing");

		AbstractIntent[] mixed = HextechCombatHooks.ComposeMonsterUpgradeIntents([new SingleAttackIntent(7), new DefendIntent()], owner, 2, false, dazed: 1, artifact: 1, burn: 1);
		Expect(mixed.OfType<CeremonialBeastStrengthIntent>().Any() && mixed.OfType<PunchConstructArtifactIntent>().Any() && mixed.OfType<MechaKnightBurnIntent>().Any(), "attack plus block gets strength, artifact and burn");
		Expect(!mixed.OfType<ChomperDazedIntent>().Any(), "dazed and burn never land on the same move");
		AbstractIntent[] pureDefend = HextechCombatHooks.ComposeMonsterUpgradeIntents([new DefendIntent()], owner, 2, false, dazed: 1, artifact: 1, burn: 1);
		Expect(pureDefend.OfType<ChomperDazedIntent>().Any() && !pureDefend.OfType<MechaKnightBurnIntent>().Any(), "a pure defend move gets dazed, not burn");
	}

	/// <summary>攻防一体：只在含攻击的行动上补格挡意图，数值 = 各攻击意图显示的总伤害（单段 × 段数）之和；重掷不累加，逃跑行动不补。</summary>
	[HextechTest]
	private static void AttackDefenseUnityAddsBlockEqualToTotalAttackDamage()
	{
		Equal(HextechRarityTier.Prismatic, MonsterHexCatalog.GetMonsterHexRarity(MonsterHexKind.AttackDefenseUnity), "enemy Attack-Defense Unity rarity");
		Equal(typeof(AttackDefenseUnityHex), HextechContentRegistry.MonsterHexMetadata.IconRelicTypes[MonsterHexKind.AttackDefenseUnity], "uses its own enemy display relic");

		// 未初始化的生物没有战斗状态：单段伤害按白值计（有战斗时对每名存活玩家走 Hook.ModifyDamage 取最大值）。
		Creature owner = (Creature)RuntimeHelpers.GetUninitializedObject(typeof(Creature));
		SingleAttackIntent single = new(7);
		AbstractIntent[] attacking = HextechCombatHooks.ComposeMonsterUpgradeIntents([single], owner, 0, false, block: true);
		Equal(2, attacking.Length, "an attacking move gains one block intent");
		Expect(ReferenceEquals(single, attacking[0]), "the native attack intent keeps its place");
		AttackDefenseUnityBlockIntent block = attacking.OfType<AttackDefenseUnityBlockIntent>().Single();
		Expect(block is DefendIntent && block.IntentType == IntentType.Defend, "the added intent counts as a block intent");
		Equal(7, block.ResolveBlock(), "single attack: block equals the shown damage");

		AbstractIntent[] multi = HextechCombatHooks.ComposeMonsterUpgradeIntents([new MultiAttackIntent(5, 3)], owner, 0, false, block: true);
		Equal(15, multi.OfType<AttackDefenseUnityBlockIntent>().Single().ResolveBlock(), "multi attack: damage times hit count");
		AbstractIntent[] two = HextechCombatHooks.ComposeMonsterUpgradeIntents([new SingleAttackIntent(7), new MultiAttackIntent(5, 3), new BuffIntent()], owner, 0, false, block: true);
		Equal(22, two.OfType<AttackDefenseUnityBlockIntent>().Single().ResolveBlock(), "several attack intents add up");
		Equal(1, HextechCombatHooks.ComposeMonsterUpgradeIntents([new MultiAttackIntent(0, 2)], owner, 0, false, block: true).OfType<AttackDefenseUnityBlockIntent>().Count(), "a zero-damage attack still adds the intent");

		Equal(2, HextechCombatHooks.ComposeMonsterUpgradeIntents(attacking, owner, 0, false, block: true).Length, "reroll does not stack block intents");
		Equal(1, HextechCombatHooks.ComposeMonsterUpgradeIntents(attacking, owner, 0, false).Length, "the intent is dropped once the hex is gone");
		Expect(!HextechCombatHooks.ComposeMonsterUpgradeIntents([new DefendIntent()], owner, 0, false, block: true).OfType<AttackDefenseUnityBlockIntent>().Any(), "a move without attack gains nothing");
		Expect(!HextechCombatHooks.ComposeMonsterUpgradeIntents([new SingleAttackIntent(7), new EscapeIntent()], owner, 0, false, block: true).OfType<AttackDefenseUnityBlockIntent>().Any(), "an escaping move gains nothing");
	}

	/// <summary>
	/// 补出来的意图参与其他判定（用户裁决）：攻防一体补的格挡让拳击构装体在纯攻击行动上也补人工制品；
	/// 单次组合、每种至多一次，反复组合不累加；其他补意图都不是攻击或格挡，判定不变。
	/// </summary>
	[HextechTest]
	private static void AttackDefenseUnityBlockTriggersPunchConstructWithoutRecursion()
	{
		Creature owner = (Creature)RuntimeHelpers.GetUninitializedObject(typeof(Creature));
		AbstractIntent[] composed = HextechCombatHooks.ComposeMonsterUpgradeIntents([new SingleAttackIntent(7)], owner, 2, false, dazed: 1, artifact: 1, burn: 1, block: true);
		Equal(1, composed.OfType<AttackDefenseUnityBlockIntent>().Count(), "one block intent");
		Equal(1, composed.OfType<PunchConstructArtifactIntent>().Count(), "the added block makes Punch Construct add artifact");
		Expect(composed.OfType<CeremonialBeastStrengthIntent>().Any() && composed.OfType<MechaKnightBurnIntent>().Any(), "attack-based upgrades still apply");
		Expect(!composed.OfType<ChomperDazedIntent>().Any(), "the move still attacks, so Chomper skips it");
		Expect(Array.IndexOf(composed, composed.OfType<AttackDefenseUnityBlockIntent>().Single()) < Array.IndexOf(composed, composed.OfType<PunchConstructArtifactIntent>().Single()), "block is composed before artifact");

		AbstractIntent[] again = composed;
		for (int i = 0; i < 3; i++)
		{
			again = HextechCombatHooks.ComposeMonsterUpgradeIntents(again, owner, 2, false, dazed: 1, artifact: 1, burn: 1, block: true);
		}

		Equal(composed.Length, again.Length, "repeated composition does not accumulate");
		Equal(1, again.OfType<AttackDefenseUnityBlockIntent>().Count(), "still one block intent");
		Equal(1, again.OfType<PunchConstructArtifactIntent>().Count(), "still one artifact intent");

		AbstractIntent[] withoutUnity = HextechCombatHooks.ComposeMonsterUpgradeIntents(composed, owner, 2, false, dazed: 1, artifact: 1, burn: 1);
		Expect(!withoutUnity.OfType<AttackDefenseUnityBlockIntent>().Any() && !withoutUnity.OfType<PunchConstructArtifactIntent>().Any(), "without Attack-Defense Unity a pure attack gets no artifact");

		AbstractIntent[] otherAdded =
		[
			new CeremonialBeastStrengthIntent(owner, 1),
			new ThievingHopperTheftIntent(owner),
			new ChomperDazedIntent(owner, 1),
			new PunchConstructArtifactIntent(owner, 1),
			new MechaKnightBurnIntent(owner, 1)
		];
		Expect(otherAdded.All(static intent => intent is not AttackIntent and not DefendIntent), "no added intent other than Attack-Defense Unity is an attack or block intent");
		AbstractIntent[] nonAttack = HextechCombatHooks.ComposeMonsterUpgradeIntents([new BuffIntent()], owner, 2, true, dazed: 1, artifact: 1, burn: 1, block: true);
		Expect(nonAttack.OfType<ChomperDazedIntent>().Any() && !nonAttack.OfType<PunchConstructArtifactIntent>().Any(), "theft and dazed do not count as block");
	}

	[HextechTest]
	private static void HopperEscapeSurvivesTheNextNativeMoveRoll()
	{
		int escaped = 0;
		MoveState old = new("OLD", _ => Task.CompletedTask, new SingleAttackIntent(7));
		old.FollowUpState = old;
		MonsterMoveStateMachine machine = new([old], old);
		old.PerformMove(Array.Empty<Creature>()).GetAwaiter().GetResult();
		machine.OnMovePerformed(old);
		MoveState escape = ThievingHopperEnemyHex.CreateEscapeMove(() => { escaped++; return Task.CompletedTask; });
		machine.States[escape.Id] = escape;
		machine.ForceCurrentState(escape);
		Expect(escape.CanTransitionAway, "native death, revival and stun moves must be allowed to interrupt escape");
		Expect(ReferenceEquals(escape, machine.RollMove(Array.Empty<Creature>(), null!, null!)), "native roll retains escape instead of advancing or throwing for unregistered state");
		Equal(0, escaped, "intent preparation cannot perform the escape early");
		escape.PerformMove(Array.Empty<Creature>()).GetAwaiter().GetResult();
		Equal(1, escaped, "escape executes once when its turn arrives");
		Expect(escape.Intents.Single() is EscapeIntent, "escape replaces the attack and theft intents");

		DecimillipedeSegmentFront segment = CreateMutableTestModel<DecimillipedeSegmentFront>();
		segment.Creature = (Creature)RuntimeHelpers.GetUninitializedObject(typeof(Creature));
		typeof(MonsterModel).GetField("_moveStateMachine", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
			.SetValue(segment, machine);
		MoveState pendingEscape = ThievingHopperEnemyHex.CreateEscapeMove(() => Task.CompletedTask);
		MoveState dead = new("DEAD", _ => Task.CompletedTask, new StunIntent());
		System.Reflection.PropertyInfo testMode = typeof(MegaCrit.Sts2.Core.TestSupport.TestMode).GetProperty("IsOn")!;
		bool wasTestMode = (bool)testMode.GetValue(null)!;
		try
		{
			// 原版测试模式跳过 GetCreatureNode，CLI 只验证状态切换，不访问 Godot 原生节点。
			testMode.SetValue(null, true);
			segment.SetMoveImmediate(pendingEscape, forceTransition: true);
			segment.SetMoveImmediate(dead);
			Expect(ReferenceEquals(dead, segment.NextMove), "Reattach's ordinary SetMoveImmediate can replace an unperformed escape");
		}
		finally
		{
			testMode.SetValue(null, wasTestMode);
		}
	}

	[HextechTest]
	private static void EnemyBadTasteHealsOnePercentOfMaxHp()
	{
		Equal(1, BadTasteEnemyHex.HealAmountFor(40), "one percent never rounds a small enemy down to zero");
		Equal(10, BadTasteEnemyHex.HealAmountFor(1000), "one percent of max HP");
		Equal(0, BadTasteEnemyHex.HealAmountFor(0), "no max HP, no heal");
	}

	[HextechTest]
	private static void EnemyBadTasteIgnoresDeferredDamageButStillHealsFromWeak()
	{
		var (context, player, _) = CreatePrismaticEnemyFixture();
		Creature enemy = CreatePrismaticTestCreature(CombatSide.Enemy, (CombatState)player.Creature.CombatState!);
		HextechNextTurnDamagePower deferredDamage = CreateTestPower<HextechNextTurnDamagePower>(owner: enemy);
		WeakPower weak = CreateTestPower<WeakPower>(owner: enemy);

		Expect(HextechEnemyPowerTriggerHelper.IsEnemyDebuffReceived(deferredDamage, 3, player.Creature, null), "deferred damage still counts as a debuff for other enemy hexes");
		Expect(!BadTasteEnemyHex.ShouldHealFrom(context, deferredDamage, 3, player.Creature, null), "recording deferred damage must not heal");
		Expect(BadTasteEnemyHex.ShouldHealFrom(context, weak, 1, player.Creature, null), "Weak still heals after the deferred damage was recorded");
		Expect(!BadTasteEnemyHex.ShouldHealFrom(context, weak, -1, player.Creature, null), "removing Weak does not heal");
	}

	[HextechTest]
	private static void HopperSkipsSleepingEnemiesAndMinions()
	{
		Expect(ThievingHopperEnemyHex.HasTheftBlockingPower([new AsleepPower()]), "sleeping matriarch cannot steal");
		Expect(ThievingHopperEnemyHex.HasTheftBlockingPower([new SlumberPower()]), "slumbering enemies cannot steal");
		Expect(ThievingHopperEnemyHex.HasTheftBlockingPower([new MinionPower()]), "queen's minion cannot escape its encounter script");
		Expect(!ThievingHopperEnemyHex.HasTheftBlockingPower([]), "awake independent enemies can steal");
		Expect(!ThievingHopperEnemyHex.HasTheftBlockingPower([new ReattachPower()]), "reviving segments remain eligible without locking their state machine");
	}

	[HextechTest]
	private static void HopperSkipsTrainingDummyEventTargets()
	{
		foreach (Type dummy in new[] { typeof(BattleFriendV1), typeof(BattleFriendV2), typeof(BattleFriendV3) })
		{
			Expect(ThievingHopperEnemyHex.IsTrainingDummy((MonsterModel)RuntimeHelpers.GetUninitializedObject(dummy)), $"{dummy.Name} is a training dummy and cannot steal");
		}

		Expect(!ThievingHopperEnemyHex.IsTrainingDummy((MonsterModel)RuntimeHelpers.GetUninitializedObject(typeof(ThievingHopper))), "ordinary enemies can still steal");
		Expect(!ThievingHopperEnemyHex.IsTrainingDummy(null), "creatures without a monster model are not dummies");
	}

	[HextechTest]
	private static void BloodIdolNonCombatLossLeavesOneHp()
	{
		Equal(1, BloodIdolEnemyHex.NonCombatHpAfterGold(1), "collecting gold at one HP cannot kill a player outside combat");
		Equal(1, BloodIdolEnemyHex.NonCombatHpAfterGold(2), "two HP still pays one HP");
		Equal(39, BloodIdolEnemyHex.NonCombatHpAfterGold(40), "ordinary gold collections still cost one HP");
	}

	[HextechTest]
	private static void EnemyUpgradeCountersRoundTripAndStayIndependent()
	{
		MegaCrit.Sts2.Core.Entities.Players.Player first = CreateOrdinalTestPlayer(1);
		MegaCrit.Sts2.Core.Entities.Players.Player second = CreateOrdinalTestPlayer(2);
		HextechMayhemCombatTrackingState state = new();
		for (int i = 0; i < LivingFogEnemyHex.SkillLimit; i++)
		{
			Expect(HextechCombatProcTracker.TryConsumePlayerRuneProcThisTurn(state, first, LivingFogEnemyHex.ProcKey, LivingFogEnemyHex.SkillLimit), "first three skills allowed");
		}
		Expect(!HextechCombatProcTracker.TryConsumePlayerRuneProcThisTurn(state, first, LivingFogEnemyHex.ProcKey, LivingFogEnemyHex.SkillLimit), "fourth skill blocked");
		Expect(HextechCombatProcTracker.TryConsumePlayerRuneProcThisTurn(state, second, LivingFogEnemyHex.ProcKey, LivingFogEnemyHex.SkillLimit), "players have independent skill budgets");
		state.GlobalProcsThisCombat[ThievingHopperEnemyHex.TheftKey(7)] = 1;
		HextechMayhemCombatTrackingState restored = new();
		restored.Restore(state.Serialize());
		Equal(3, HextechCombatProcTracker.GetPlayerRuneProcsThisTurn(restored, first, LivingFogEnemyHex.ProcKey), "skill usage survives tracking serialization");
		Equal(1, restored.GlobalProcsThisCombat[ThievingHopperEnemyHex.TheftKey(7)], "thief quota survives serialization");
		Equal(0, restored.GlobalProcsThisCombat.GetValueOrDefault(ThievingHopperEnemyHex.TheftKey(8)), "another enemy can still steal");
		restored.PreparePlayerSideTurnStart();
		restored.BeginPlayerTurnStart([first.NetId]);
		Equal(0, HextechCombatProcTracker.GetPlayerRuneProcsThisTurn(restored, first, LivingFogEnemyHex.ProcKey), "next turn resets skill budget");
		Equal(1, HextechCombatProcTracker.GetPlayerRuneProcsThisTurn(restored, second, LivingFogEnemyHex.ProcKey), "a player not starting this turn keeps their budget");
		Equal(1, restored.GlobalProcsThisCombat[ThievingHopperEnemyHex.TheftKey(7)], "next turn does not reset thief quota");
	}

	[HextechTest]
	private static void HopperProtectsBossesAndUsesNativeTheftPriorities()
	{
		Expect(ThievingHopperEnemyHex.IsProtectedBoss(RoomType.Boss, true), "boss body must never flee");
		Expect(!ThievingHopperEnemyHex.IsProtectedBoss(RoomType.Boss, false), "boss minions are not boss bodies");
		Expect(!ThievingHopperEnemyHex.IsProtectedBoss(RoomType.Elite, true), "elite enemies remain eligible");
		Equal(2, ThievingHopperEnemyHex.StealPriority(CreateMutableTestModel<StrikeIronclad>()), "basic card priority matches native");
	}
}
