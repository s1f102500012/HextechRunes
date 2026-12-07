using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace HextechRunes.Tests;

// 与我方同名的四个敌方黄金海克斯：蓄能、回收站、催命符、金牌顾客。
internal static partial class Program
{
	/// <summary>敌方蓄能：品级黄金、共用我方符文作展示遗物，每次 1 点活力，悬浮提示带活力。</summary>
	[HextechTest]
	private static void EnemyChargeUpRegistersVigorHoverTip()
	{
		Equal(HextechRarityTier.Gold, MonsterHexCatalog.GetMonsterHexRarity(MonsterHexKind.ChargeUp), "enemy Charge Up rarity");
		Equal(typeof(ChargeUpRune), HextechContentRegistry.MonsterHexMetadata.IconRelicTypes[MonsterHexKind.ChargeUp], "shares the player rune as display relic");
		Equal(1, ChargeUpEnemyHex.VigorPerDebuff, "one vigor per debuff received");
		Expect(MonsterHexCatalog.GetEnemyHexPowerHoverTipTypes(MonsterHexKind.ChargeUp).Contains(typeof(VigorPower)), "hover tips include Vigor");
	}

	/// <summary>
	/// 敌方催命符：按出手者身上负面效果的种类数计，每种 +10%，同种多层只算 1 种，负数力量算负面效果，正数力量不算；
	/// 经 Mayhem 生效后只放大敌人出手的伤害，玩家打敌人不受影响。
	/// </summary>
	[HextechTest]
	private static void EnemyDeathWarrantScalesWithDebuffTypeCount()
	{
		Equal(HextechRarityTier.Gold, MonsterHexCatalog.GetMonsterHexRarity(MonsterHexKind.DeathWarrant), "enemy Death Warrant rarity");
		Equal(typeof(DeathWarrantRune), HextechContentRegistry.MonsterHexMetadata.IconRelicTypes[MonsterHexKind.DeathWarrant], "shares the player rune as display relic");

		(HextechEnemyHexContext context, Player first, _) = CreatePrismaticEnemyFixture();
		ActivateEnemyHexForTest(context, MonsterHexKind.DeathWarrant);
		Creature enemy = CreatePrismaticTestCreature(CombatSide.Enemy, (CombatState)first.Creature.CombatState!);
		List<PowerModel> enemyPowers = [];
		AccessTools.Field(typeof(Creature), "_powers").SetValue(enemy, enemyPowers);
		AccessTools.Field(typeof(Creature), "_powers").SetValue(first.Creature, new List<PowerModel>());
		DeathWarrantEnemyHex effect = new();

		Equal(0, DeathWarrantEnemyHex.CountDebuffTypes(enemy), "no powers, no debuff types");
		Equal(1m, effect.ModifyDamageMultiplicative(context, first.Creature, 10m, ValueProp.Move, enemy, null), "no debuffs, no bonus");

		enemyPowers.Add(CreateTestPower<WeakPower>(2, enemy));
		enemyPowers.Add(CreateTestPower<VulnerablePower>(3, enemy));
		enemyPowers.Add(CreateTestPower<PoisonPower>(7, enemy));
		Equal(3, DeathWarrantEnemyHex.CountDebuffTypes(enemy), "three distinct debuffs");
		enemyPowers.Add(CreateTestPower<StrengthPower>(-2, enemy));
		Equal(4, DeathWarrantEnemyHex.CountDebuffTypes(enemy), "negative Strength counts as a debuff");
		enemyPowers.Add(CreateTestPower<WeakPower>(1, enemy));
		Equal(4, DeathWarrantEnemyHex.CountDebuffTypes(enemy), "two Weak instances still count as one type");
		Equal(1.4m, effect.ModifyDamageMultiplicative(context, first.Creature, 10m, ValueProp.Move, enemy, null), "four debuff types: +40%");
		Equal(1.4m, effect.ModifyDamageMultiplicative(context, null, 10m, ValueProp.Move, enemy, null), "untargeted intent preview shows the same bonus");
		Equal(1m, effect.ModifyDamageMultiplicative(context, first.Creature, 10m, ValueProp.Move, null, null), "damage without a dealer is untouched");

		AccessTools.Field(typeof(PowerModel), "_amount").SetValue(enemyPowers[3], 3);
		Equal(3, DeathWarrantEnemyHex.CountDebuffTypes(enemy), "positive Strength is not a debuff");
		Equal(2.0m, DeathWarrantEnemyHex.ResolveMultiplier(10), "no cap: ten types double the damage");

		HextechMayhemModifier modifier = context.Modifier;
		Expect(modifier.HasActiveMonsterHex(MonsterHexKind.DeathWarrant), "Death Warrant is active");
		Equal(1.3m, modifier.ModifyDamageMultiplicativeCompat(first.Creature, 10m, ValueProp.Move, enemy, null), "enemy damage into a player is boosted");
		List<PowerModel> playerPowers = (List<PowerModel>)AccessTools.Field(typeof(Creature), "_powers").GetValue(first.Creature)!;
		playerPowers.Add(CreateTestPower<WeakPower>(2, first.Creature));
		Equal(1m, modifier.ModifyDamageMultiplicativeCompat(enemy, 10m, ValueProp.Move, first.Creature, null), "a debuffed player's damage into an enemy is untouched");
	}

	/// <summary>
	/// 敌方回收站：非初始洗牌时把状态牌稳定挪到列表开头（原版洗牌按列表顺序放到抽牌堆底部，下标 0 是牌堆顶）；
	/// 初始洗牌、持有我方回收站的玩家不处理；经 Mayhem 派发时每名玩家各自判断。
	/// </summary>
	[HextechTest]
	private static void EnemyRecycleBinMovesStatusCardsToTopOfDrawPile()
	{
		Equal(HextechRarityTier.Gold, MonsterHexCatalog.GetMonsterHexRarity(MonsterHexKind.RecycleBin), "enemy Recycle Bin rarity");
		Equal(typeof(RecycleBinHex), HextechContentRegistry.MonsterHexMetadata.IconRelicTypes[MonsterHexKind.RecycleBin], "uses its own enemy display relic");

		CardModel strike = CreateMutableTestModel<StrikeIronclad>();
		CardModel dazed = CreateMutableTestModel<Dazed>();
		CardModel defend = CreateMutableTestModel<DefendIronclad>();
		CardModel wound = CreateMutableTestModel<Wound>();
		List<CardModel> cards = [strike, dazed, defend, wound];
		Expect(RecycleBinEnemyHex.MoveStatusCardsToTop(cards), "status cards are moved");
		SequenceEqual(new[] { dazed, wound, strike, defend }, cards, "status cards first, both groups keep their shuffled order");
		Expect(!RecycleBinEnemyHex.MoveStatusCardsToTop(cards), "already on top: no change");
		List<CardModel> noStatus = [strike, defend];
		Expect(!RecycleBinEnemyHex.MoveStatusCardsToTop(noStatus), "no status cards: no change");
		List<CardModel> allStatus = [dazed, wound];
		Expect(!RecycleBinEnemyHex.MoveStatusCardsToTop(allStatus), "only status cards: no change");

		(HextechEnemyHexContext context, Player first, Player second) = CreatePrismaticEnemyFixture();
		RecycleBinRune playerRune = CreateMutableTestModel<RecycleBinRune>();
		playerRune.Owner = second;
		AccessTools.Field(typeof(Player), "_relics").SetValue(first, new List<RelicModel>());
		AccessTools.Field(typeof(Player), "_relics").SetValue(second, new List<RelicModel> { playerRune });
		RecycleBinEnemyHex effect = new();

		cards = [strike, dazed, defend, wound];
		Expect(!effect.ModifyShuffleOrder(context, first, cards, isInitialShuffle: true), "the opening shuffle is left alone");
		SequenceEqual(new[] { strike, dazed, defend, wound }, cards, "opening shuffle order unchanged");
		Expect(!effect.ModifyShuffleOrder(context, second, cards, isInitialShuffle: false), "a player holding the player Recycle Bin is left alone");
		SequenceEqual(new[] { strike, dazed, defend, wound }, cards, "holder's order unchanged");
		Expect(effect.ModifyShuffleOrder(context, first, cards, isInitialShuffle: false), "a reshuffle puts status cards on top");
		SequenceEqual(new[] { dazed, wound, strike, defend }, cards, "reshuffle order");

		HextechMayhemModifier modifier = context.Modifier;
		PrepareEnemyHexActivationForTest(context);
		cards = [strike, dazed, defend, wound];
		modifier.ModifyShuffleOrder(first, cards, false);
		SequenceEqual(new[] { strike, dazed, defend, wound }, cards, "inactive hex: Mayhem leaves the order alone");
		ActivateEnemyHexForTest(context, MonsterHexKind.RecycleBin);
		modifier.ModifyShuffleOrder(first, cards, false);
		SequenceEqual(new[] { dazed, wound, strike, defend }, cards, "active hex: Mayhem dispatches the reorder");
		cards = [strike, dazed, defend, wound];
		modifier.ModifyShuffleOrder(second, cards, false);
		SequenceEqual(new[] { strike, dazed, defend, wound }, cards, "each player is judged separately");
	}

	/// <summary>
	/// 敌方金牌顾客：商店条目（含删牌服务）基准价按幕 +50/75/100，别的对局的玩家不受影响；
	/// 加价在分发前缀里进行，会员卡等折扣作用于加价后的价格；联机时每名玩家各自先加价、再按各自的遗物打折。
	/// </summary>
	[HextechTest]
	private static void EnemyGoldCardCustomerRaisesBasePriceBeforeDiscounts()
	{
		Equal(HextechRarityTier.Gold, MonsterHexCatalog.GetMonsterHexRarity(MonsterHexKind.GoldCardCustomer), "enemy Gold Card Customer rarity");
		Equal(typeof(GoldCardCustomerRune), HextechContentRegistry.MonsterHexMetadata.IconRelicTypes[MonsterHexKind.GoldCardCustomer], "shares the player rune as display relic");

		(HextechEnemyHexContext context, Player first, Player second) = CreatePrismaticEnemyFixture();
		MerchantEntry removal = (MerchantEntry)RuntimeHelpers.GetUninitializedObject(typeof(MerchantCardRemovalEntry));
		MerchantEntry card = (MerchantEntry)RuntimeHelpers.GetUninitializedObject(typeof(MerchantCardEntry));
		GoldCardCustomerEnemyHex effect = new();
		FieldInfo actIndex = AccessTools.Field(typeof(RunState), "_currentActIndex");

		actIndex.SetValue(context.RunState, 0);
		Equal(150m, effect.ModifyMerchantBasePrice(context, first, card, 100m), "act 1: +50");
		Equal(125m, effect.ModifyMerchantBasePrice(context, first, removal, 75m), "card removal is raised too");
		actIndex.SetValue(context.RunState, 1);
		Equal(175m, effect.ModifyMerchantBasePrice(context, first, card, 100m), "act 2: +75");
		actIndex.SetValue(context.RunState, 2);
		Equal(200m, effect.ModifyMerchantBasePrice(context, first, card, 100m), "act 3: +100");
		Equal(100m, effect.ModifyMerchantBasePrice(context, CreateOrdinalTestPlayer(9), card, 100m), "players outside this run are untouched");

		actIndex.SetValue(context.RunState, 0);
		AccessTools.Property(typeof(RunState), nameof(RunState.Modifiers)).SetValue(context.RunState, new List<ModifierModel> { context.Modifier });
		PrepareEnemyHexActivationForTest(context);
		Equal(100m, HextechShopForgeHooks.ApplyEnemyHexMerchantBasePrice(context.RunState, first, card, 100m), "inactive hex: base price unchanged");
		ActivateEnemyHexForTest(context, MonsterHexKind.GoldCardCustomer);
		Equal(150m, HextechShopForgeHooks.ApplyEnemyHexMerchantBasePrice(context.RunState, first, card, 100m), "active hex raises the base price");

		MethodInfo prefix = AccessTools.Method(AccessTools.Inner(typeof(HextechShopForgeHooks), "PricePatch"), "Prefix");
		decimal PriceFor(Player player, MerchantEntry entry, decimal basePrice)
		{
			object?[] args = [context.RunState, player, entry, basePrice];
			prefix.Invoke(null, args);
			return (decimal)args[3]!;
		}

		MembershipCard membership = CreateMutableTestModel<MembershipCard>();
		membership.Owner = first;
		// 0.111.0 的会员卡另有 LocalContext.IsMe(Owner) 判定（只给本机打折），这里把本机设为持有者。
		ulong? localId = LocalContext.NetId;
		try
		{
			LocalContext.NetId = first.NetId;
			decimal firstRaised = PriceFor(first, removal, 100m);
			Equal(150m, firstRaised, "the dispatch prefix raises the removal base price before listeners run");
			Equal(75m, membership.ModifyMerchantPrice(first, removal, firstRaised), "Membership Card halves the raised price: (100 + 50) * 0.5");
			decimal secondRaised = PriceFor(second, removal, 100m);
			Equal(150m, membership.ModifyMerchantPrice(second, removal, secondRaised), "a teammate without the card pays the full raised price");
		}
		finally
		{
			LocalContext.NetId = localId;
		}
	}

	/// <summary>测试用：补上判断敌方海克斯是否生效所需的房间与幕列表（同男爵之手测试）；派发前必须先调用。</summary>
	private static void PrepareEnemyHexActivationForTest(HextechEnemyHexContext context)
	{
		RunState run = context.RunState;
		AccessTools.Field(typeof(RunState), "_currentRooms").SetValue(run, new List<AbstractRoom>());
		AccessTools.Property(typeof(RunState), "Acts").SetValue(run, new ActModel[3]);
	}

	/// <summary>测试用：在第 1 幕激活一个敌方海克斯。</summary>
	private static void ActivateEnemyHexForTest(HextechEnemyHexContext context, MonsterHexKind kind)
	{
		PrepareEnemyHexActivationForTest(context);
		context.Modifier.SetMonsterHexesForAct(0, [ kind ]);
		context.Modifier.SetStageResolved(0, true);
	}
}
