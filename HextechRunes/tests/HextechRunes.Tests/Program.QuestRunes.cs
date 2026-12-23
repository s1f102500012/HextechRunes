using HarmonyLib;
using HextechRunes;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.ValueProps;

namespace HextechRunes.Tests;

internal static partial class Program
{
	/// <summary>
	/// 任务：沃格勒特的巫师帽：只数持有者本回合的打出（含重放），跨回合不累计；满 12 张完成，
	/// 完成前没有奖励，完成后只给持有者加能量和抽牌；完成状态能随存档还原。
	/// </summary>
	[HextechTest]
	private static void WoogletsWitchcapQuestCompletesWithinOneTurnAndRewardsOnlyItsOwner()
	{
		(HextechEnemyHexContext _, Player owner, Player teammate) = CreatePrismaticEnemyFixture();
		SetTurnNumber(owner, 1);
		WoogletsWitchcapQuestRune rune = CreateMutableTestModel<WoogletsWitchcapQuestRune>();
		rune.Owner = owner;
		CardModel card = OwnedTestCard(owner);
		CardModel teammateCard = OwnedTestCard(teammate);
		void Play(CardModel played, int times)
		{
			for (int i = 0; i < times; i++)
			{
				rune.AfterCardPlayed(null!, CreateCardPlay(played, playIndex: i % 2, playCount: 2)).GetAwaiter().GetResult();
			}
		}

		Play(card, 11);
		Play(teammateCard, 5);
		Equal(11, rune.DisplayAmount, "only the owner's plays count, replays included");
		Equal(RelicStatus.Active, rune.Status, "glows one card short");
		Expect(!rune.SavedQuestCompleted, "eleven cards are not enough");
		Equal(3m, rune.ModifyMaxEnergy(owner, 3m), "no energy before completion");
		Equal(5m, rune.ModifyHandDraw(owner, 5m), "no draw before completion");

		SetTurnNumber(owner, 2);
		Play(card, 1);
		Equal(1, rune.DisplayAmount, "progress does not carry over to the next turn");
		Equal(RelicStatus.Normal, rune.Status, "glow resets with the turn");
		Play(card, 11);
		Expect(rune.SavedQuestCompleted, "twelve cards in one turn complete the quest");
		Equal(RelicStatus.Normal, rune.Status, "no glow once completed");
		Equal(6m, rune.ModifyMaxEnergy(owner, 3m), "three extra energy");
		Equal(8m, rune.ModifyHandDraw(owner, 5m), "three extra cards");
		Equal(3m, rune.ModifyMaxEnergy(teammate, 3m), "teammates get no energy");
		Equal(5m, rune.ModifyHandDraw(teammate, 5m), "teammates get no cards");

		SetTurnNumber(owner, 3);
		Equal(6m, rune.ModifyMaxEnergy(owner, 3m), "the reward is permanent");

		WoogletsWitchcapQuestRune loaded = CreateMutableTestModel<WoogletsWitchcapQuestRune>();
		loaded.Owner = owner;
		loaded.SavedQuestCompleted = true;
		Equal(6m, loaded.ModifyMaxEnergy(owner, 3m), "a loaded completed quest keeps its reward");
	}

	/// <summary>
	/// 任务：艾卡西亚的陷落：只累计持有者真正挡下的敌人伤害，满 200 完成且完成那次不触发奖励；
	/// 完成后格挡敌人的攻击时只对攻击者造成 3 倍格挡量的非攻击伤害，非攻击伤害不触发；进度与完成状态能随存档还原。
	/// </summary>
	[HextechTest]
	private static void IcathiasFallQuestReflectsTripleBlockedDamageToTheAttacker()
	{
		(HextechEnemyHexContext _, Player owner, Player teammate) = CreatePrismaticEnemyFixture();
		CombatState combat = (CombatState)owner.Creature.CombatState!;
		Creature[] enemies = Enumerable.Range(0, 2).Select(_ => CreatePrismaticTestCreature(CombatSide.Enemy, combat)).ToArray();
		IcathiasFallQuestRune rune = CreateMutableTestModel<IcathiasFallQuestRune>();
		rune.Owner = owner;
		void Hit(Creature target, Creature? dealer, int blocked, int unblocked = 0, ValueProp props = ValueProp.Move)
		{
			DamageResult result = new(target, props) { BlockedDamage = blocked, UnblockedDamage = unblocked };
			rune.AfterDamageReceived(null!, target, result, props, dealer, null).GetAwaiter().GetResult();
		}

		Harmony harmony = new("Natsuki.HextechRunes.Tests.IcathiasFall");
		QuestReflections.Clear();
		try
		{
			harmony.Patch(
				AccessTools.Method(typeof(HextechGameApiCompat), nameof(HextechGameApiCompat.Damage),
					[typeof(PlayerChoiceContext), typeof(Creature), typeof(decimal), typeof(ValueProp), typeof(Creature), typeof(CardModel), typeof(CardPlay)]),
				prefix: new HarmonyMethod(typeof(Program), nameof(CaptureQuestReflection)));

			Hit(owner.Creature, enemies[0], blocked: 50, unblocked: 40);
			Hit(teammate.Creature, enemies[0], blocked: 50);
			Hit(owner.Creature, owner.Creature, blocked: 50);
			Hit(owner.Creature, null, blocked: 50);
			Equal(50, rune.DisplayAmount, "only enemy damage the owner really blocked counts");
			Hit(owner.Creature, enemies[1], blocked: 149, props: ValueProp.Unpowered);
			Expect(!rune.SavedQuestCompleted, "199 is not enough");
			Hit(owner.Creature, enemies[1], blocked: 30);
			Expect(rune.SavedQuestCompleted, "200 blocked damage completes the quest");
			Equal(200, rune.SavedQuestProgress, "progress is capped at the goal");
			Equal(0, QuestReflections.Count, "the completing hit does not reflect");

			Hit(owner.Creature, enemies[1], blocked: 21, unblocked: 10);
			Equal((enemies[1], 63m, ValueProp.Unpowered, owner.Creature), QuestReflections.Single(), "only the attacker takes three times the blocked damage, as a non-attack");
			Hit(owner.Creature, enemies[0], blocked: 10, props: ValueProp.Unpowered);
			Hit(owner.Creature, enemies[0], blocked: 0, unblocked: 10);
			Hit(teammate.Creature, enemies[0], blocked: 10);
			Hit(owner.Creature, owner.Creature, blocked: 10);
			AccessTools.Field(typeof(Creature), "_currentHp").SetValue(enemies[1], 0);
			Hit(owner.Creature, enemies[1], blocked: 10);
			Equal(1, QuestReflections.Count, "non-attacks, unblocked hits, teammates, self damage and dead attackers do not reflect");

			IcathiasFallQuestRune loaded = CreateMutableTestModel<IcathiasFallQuestRune>();
			loaded.Owner = owner;
			loaded.SavedQuestProgress = rune.SavedQuestProgress;
			loaded.SavedQuestCompleted = rune.SavedQuestCompleted;
			rune = loaded;
			Hit(owner.Creature, enemies[0], blocked: 4);
			Equal(12m, QuestReflections[^1].Amount, "a loaded completed quest keeps its reward");
		}
		finally
		{
			harmony.UnpatchAll(harmony.Id);
			QuestReflections.Clear();
		}
	}

	private static readonly List<(Creature Target, decimal Amount, ValueProp Props, Creature? Dealer)> QuestReflections = [];

	private static bool CaptureQuestReflection(Creature target, decimal amount, ValueProp props, Creature? dealer, ref Task<IEnumerable<DamageResult>> __result)
	{
		QuestReflections.Add((target, amount, props, dealer));
		__result = Task.FromResult(Enumerable.Empty<DamageResult>());
		return false;
	}

	/// <summary>
	/// 任务：钢化你心：只累计获得后的实际增加量，减少不倒扣；满 20 点后最大生命值乘 2 并只补一次差值；
	/// 其他系数海克斯带来的增加也计入，直接 SetMaxHp 的增加在进房时结算，读档后不会再翻倍。
	/// </summary>
	[HextechTest]
	private static void SteelYourHeartQuestDoublesMaxHpAfterTwentyGained()
	{
		(HextechEnemyHexContext _, Player owner, Player other) = CreatePrismaticEnemyFixture();
		SteelYourHeartQuestRune Give(Player player, params RelicModel[] before)
		{
			SteelYourHeartQuestRune rune = CreateMutableTestModel<SteelYourHeartQuestRune>();
			foreach (RelicModel relic in before.Append(rune))
			{
				relic.Owner = player;
			}

			AccessTools.Field(typeof(Player), "_relics").SetValue(player, before.Append(rune).ToList());
			AccessTools.Field(typeof(Creature), "_maxHp").SetValue(player.Creature, 100);
			SetAutoProperty(player.Creature, nameof(Creature.Player), player);
			return rune;
		}

		Harmony harmony = new("Natsuki.HextechRunes.Tests.SteelYourHeart");
		QuestHeals.Clear();
		try
		{
			harmony.Patch(
				AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.Heal), [typeof(Creature), typeof(decimal), typeof(bool)]),
				prefix: new HarmonyMethod(typeof(Program), nameof(CaptureQuestHeal)));
			foreach (string patch in new[] { "GainMaxHpPatch", "SetMaxHpPatch" })
			{
				harmony.CreateClassProcessor(AccessTools.Inner(typeof(HextechCombatHooks), patch)).Patch();
			}

			SteelYourHeartQuestRune rune = Give(owner);
			CreatureCmd.GainMaxHp(owner.Creature, 12m).GetAwaiter().GetResult();
			Equal(12, rune.DisplayAmount, "gains count once even though GainMaxHp nests SetMaxHp");
			CreatureCmd.SetMaxHp(owner.Creature, 105m).GetAwaiter().GetResult();
			Equal(12, rune.DisplayAmount, "losses are not deducted");
			Equal(1m, rune.MaxHpScale, "no reward before completion");
			CreatureCmd.GainMaxHp(owner.Creature, 7m).GetAwaiter().GetResult();
			Expect(!rune.SavedQuestCompleted, "19 is not enough");
			CreatureCmd.GainMaxHp(owner.Creature, 3m).GetAwaiter().GetResult();
			Expect(rune.SavedQuestCompleted, "20 gained max HP completes the quest");
			Equal(230, owner.Creature.MaxHp, "115 max HP is doubled");
			Expect(QuestHeals.SequenceEqual([12m, 7m, 3m, 115m]), "each gain and the doubling are healed exactly once");
			CreatureCmd.GainMaxHp(owner.Creature, 5m).GetAwaiter().GetResult();
			Equal(240, owner.Creature.MaxHp, "later gains are doubled too");

			SteelYourHeartQuestRune loaded = CreateMutableTestModel<SteelYourHeartQuestRune>();
			loaded.Owner = owner;
			loaded.SavedBaseMaxHp = rune.SavedBaseMaxHp;
			loaded.SavedQuestProgress = rune.SavedQuestProgress;
			loaded.SavedQuestCompleted = rune.SavedQuestCompleted;
			AccessTools.Field(typeof(Player), "_relics").SetValue(owner, new List<RelicModel> { loaded });
			loaded.AfterRoomEntered(null!).GetAwaiter().GetResult();
			HextechMaxHpScaling.ReapplyScale(owner).GetAwaiter().GetResult();
			Equal(240, owner.Creature.MaxHp, "a loaded completed quest does not double again");

			QuestHeals.Clear();
			TankEngineRune tank = CreateMutableTestModel<TankEngineRune>();
			SteelYourHeartQuestRune scaled = Give(other, tank);
			tank.SavedStacks = 5;
			HextechMaxHpScaling.ReapplyScale(other).GetAwaiter().GetResult();
			Expect(scaled.SavedQuestCompleted, "max HP from another coefficient rune counts");
			Equal(260, other.Creature.MaxHp, "coefficients multiply: 100 x 1.3 x 2");
			Expect(QuestHeals.SequenceEqual([30m, 130m]), "the nested recalculation does not heal twice");

			SteelYourHeartQuestRune direct = Give(other);
			CreatureCmd.SetMaxHp(other.Creature, 125m).GetAwaiter().GetResult();
			Expect(!direct.SavedQuestCompleted, "a bare SetMaxHp only records progress");
			direct.AfterRoomEntered(null!).GetAwaiter().GetResult();
			Equal(250, other.Creature.MaxHp, "entering the next room settles it");
		}
		finally
		{
			harmony.UnpatchAll(harmony.Id);
			QuestHeals.Clear();
		}
	}

	/// <summary>
	/// 任务：三圣宝：三种牌都要在同一回合打够两张，多打一种不能顶替；完成的回合不再重放，之后每回合三种牌的首张各重放一次。
	/// </summary>
	[HextechTest]
	private static void ThreeSacredTreasuresQuestReplaysTheFirstCardOfEachType()
	{
		(HextechEnemyHexContext _, Player owner, Player teammate) = CreatePrismaticEnemyFixture();
		SetTurnNumber(owner, 1);
		Equal("任务：三圣宝[color=#F0C850]已完成！[/color]", HextechQuestNotice.Format("{Quest}[color=#F0C850]已完成！[/color]", "任务：三圣宝"), "completion notice names the quest");
		ThreeSacredTreasuresQuestRune rune = CreateMutableTestModel<ThreeSacredTreasuresQuestRune>();
		rune.Owner = owner;
		CardModel attack = OwnedTestCard<StrikeIronclad>(owner), skill = OwnedTestCard<DefendIronclad>(owner), power = OwnedTestCard<Inflame>(owner);
		CardModel teammateAttack = OwnedTestCard<StrikeIronclad>(teammate);
		void Play(params CardModel[] cards)
		{
			foreach (CardModel card in cards)
			{
				rune.AfterCardPlayed(null!, CreateCardPlay(card, playIndex: 0, playCount: 1)).GetAwaiter().GetResult();
			}
		}

		int Count(CardModel card)
		{
			int count = rune.ModifyCardPlayCount(card, null, 1);
			Equal(count, rune.ModifyCardPlayCount(card, null, 1), "asking for the count does not consume the replay");
			if (count > 1)
			{
				rune.AfterModifyingCardPlayCount(card).GetAwaiter().GetResult();
			}

			return count;
		}

		Play(attack, attack, attack, attack, skill, skill, power, teammateAttack);
		Equal(5, rune.DisplayAmount, "extra attacks do not stand in for a missing power");
		Equal(RelicStatus.Active, rune.Status, "glows one card short");
		Equal(1, Count(attack), "no replay before completion");
		SetTurnNumber(owner, 2);
		Play(power);
		Equal(1, rune.DisplayAmount, "progress does not carry over");
		Play(power, attack, attack, skill, skill);
		Expect(rune.SavedQuestCompleted, "two of each in one turn complete the quest");
		Equal(1, Count(attack), "the completing turn has already played its first cards");

		SetTurnNumber(owner, 3);
		foreach (CardModel card in new[] { attack, skill, power })
		{
			Equal(2, Count(card), $"the first {card.Type} each turn is replayed once");
			Equal(1, Count(card), $"the second {card.Type} is not");
		}

		Equal(1, Count(teammateAttack), "teammates get nothing");
		SetTurnNumber(owner, 4);
		Equal(2, Count(power), "the reward returns every turn");

		using IDisposable models = InjectMissingModels(typeof(ThreeSacredTreasuresQuestRune));
		RelicModel canonical = ModelDb.Relic<ThreeSacredTreasuresQuestRune>();
		ThreeSacredTreasuresQuestRune first = (ThreeSacredTreasuresQuestRune)canonical.MutableClone();
		ThreeSacredTreasuresQuestRune second = (ThreeSacredTreasuresQuestRune)canonical.MutableClone();
		System.Reflection.FieldInfo played = AccessTools.Field(typeof(ThreeSacredTreasuresQuestRune), "_playedThisTurn");
		Expect(!ReferenceEquals(played.GetValue(first), played.GetValue(second)), "clones do not share their counters");
	}

	private static readonly List<decimal> QuestHeals = [];

	private static bool CaptureQuestHeal(decimal amount, ref Task __result)
	{
		QuestHeals.Add(amount);
		__result = Task.CompletedTask;
		return false;
	}

	private static CardModel OwnedTestCard<TCard>(Player player) where TCard : CardModel, new()
	{
		TCard card = CreateMutableTestModel<TCard>();
		card.Owner = player;
		return card;
	}

	private static CardModel OwnedTestCard(Player player)
	{
		StrikeIronclad card = CreateMutableTestModel<StrikeIronclad>();
		card.Owner = player;
		return card;
	}
}
