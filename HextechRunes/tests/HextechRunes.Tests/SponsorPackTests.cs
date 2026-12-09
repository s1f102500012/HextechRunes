using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HextechRunesSponsorPack;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Relics;

namespace HextechRunes.Tests;

internal static partial class Program
{
	// 功能组注册的依赖表必须与清单表自洽:可获得内容都在锻造器/符文表里,依赖都在载体/图标/事件遗物表里;
	// 并且运行期硬引用选择遗物的锻造器/符文都声明了依赖(漏声明 = 依赖注册失败时它照样入池,结算时 ModelDb.Relic<T>() 报错)。
	[HextechTest]
	private static void SponsorCatalogDependencyTableIsConsistent()
	{
		HashSet<Type> obtainables = [.. SponsorCatalog.ObtainableTypes];
		HashSet<Type> dependencies = [.. SponsorCatalog.DependencyTypes];
		foreach ((Type obtainable, Type[] required) in SponsorCatalog.RequiredDependencies)
		{
			Expect(obtainables.Contains(obtainable), $"{obtainable.Name} in Requires must be a registered forge or rune");
			Expect(required.Length > 0, $"{obtainable.Name} must list at least one dependency");
			foreach (Type dependency in required)
			{
				Expect(dependencies.Contains(dependency), $"{obtainable.Name} depends on {dependency.Name}, which is not in any dependency table");
			}
		}

		foreach (Type expected in new[] { typeof(EntropyForge), typeof(ArcaneForge), typeof(DollysMirrorForge), typeof(EvolutionForge), typeof(StarlightSparkleRune), typeof(AbyssalContractRune) })
		{
			Expect(SponsorCatalog.RequiredDependencies.ContainsKey(expected), $"{expected.Name} hard-references choice relics or carriers and must declare them");
		}
	}

	// 拓展包自己登记界面文字:本体不再按模组 ID 特判它。标签与分组标题的键在本体的 relic_collection 表里要有文字。
	[HextechTest]
	private static void SponsorCatalogRegistersItsOwnDisplayLabels()
	{
		Action[] restore =
		[
			CaptureStaticCollectionRestore(typeof(HextechExternalContentRegistry), "PlayerRuneRegistrations"),
			CaptureStaticCollectionRestore(typeof(HextechExternalContentRegistry), "AssetModIdsByType"),
			CaptureStaticCollectionRestore(typeof(HextechExternalContentRegistry), "PlayerRunePoolLabelKeysByType"),
			CaptureStaticCollectionRestore(typeof(HextechExternalContentRegistry), "ConfigSectionTitleKeysByAssetModId"),
			CaptureExternalRegistryVersionRestore()
		];
		try
		{
			HextechExternalContentRegistry.RegisterPlayerRune(
				new PlayerRuneRegistration(typeof(RegretRune), HextechRarityTier.Prismatic),
				HextechRunesSponsorPack.ModInfo.Id);
			RegretRune rune = new();
			Equal("GENERIC", HextechCatalog.GetPlayerRunePoolKey(rune), "no label before the pack registers one");

			SponsorCatalog.RegisterDisplayLabels();
			Equal(SponsorCatalog.PoolLabelKey, HextechCatalog.GetPlayerRunePoolKey(rune), "pack runes carry the expansion-pack label");
			Equal(
				SponsorCatalog.ConfigSectionTitleKey,
				HextechExternalContentRegistry.GetConfigSectionTitleKey(HextechRunesSponsorPack.ModInfo.Id),
				"pack content is grouped under the expansion-pack title");

			string repoRoot = Path.GetFullPath(Path.Combine(FindTestsSourceDirectory(), "..", "..", ".."));
			foreach (string language in new[] { "zhs", "eng", "jpn", "kor", "esp", "spa", "ptb", "rus", "tha", "fra", "ara" })
			{
				string table = File.ReadAllText(Path.Combine(repoRoot, "HextechRunes", "assets", "localization", language, "relic_collection.json"));
				Expect(table.Contains($"\"HEXTECH_POOL.{SponsorCatalog.PoolLabelKey}\"", StringComparison.Ordinal), $"{language}: pool label text exists in the main mod");
				Expect(table.Contains($"\"{SponsorCatalog.ConfigSectionTitleKey}\"", StringComparison.Ordinal), $"{language}: section title text exists in the main mod");
			}
		}
		finally
		{
			foreach (Action action in restore.Reverse())
			{
				action();
			}
		}
	}

	// 排除规则的类型部分(纯函数,不触碰 Godot 资源层)。
	[HextechTest]
	private static void RandomEnchantmentPoolExcludesDeprecatedNegativeAndMarkerTypes()
	{
		Expect(RandomEnchantmentPool.IsExcludedType(typeof(DeprecatedEnchantment)), "DeprecatedEnchantment must be excluded");
		Expect(RandomEnchantmentPool.IsExcludedType(typeof(Corrupted)), "Corrupted must be excluded");
		Expect(RandomEnchantmentPool.IsExcludedType(typeof(Clone)), "Clone must be excluded");
		Expect(RandomEnchantmentPool.IsExcludedType(typeof(SponsorCompositeEnchantment)), "the composite migration shell must be excluded");
		Expect(!RandomEnchantmentPool.IsExcludedType(typeof(Sharp)), "a plain vanilla enchantment must stay eligible");
		Expect(!RandomEnchantmentPool.IsExcludedType(typeof(Sown)), "a plain vanilla enchantment must stay eligible");

		// 候选池包含本包自己的附魔;熵减是负面(打出后战斗结束把牌移出牌组),与 Corrupted 同类排除。
		Expect(!RandomEnchantmentPool.IsExcludedType(typeof(Evolution)), "the sponsor pack's own Evolution must stay eligible");
		Expect(!RandomEnchantmentPool.IsExcludedType(typeof(EntropyIncrease)), "the sponsor pack's own EntropyIncrease must stay eligible");
		Expect(RandomEnchantmentPool.IsExcludedType(typeof(EntropyDecrease)), "EntropyDecrease is a negative enchantment and must be excluded");

		// MultiEnchantmentMod 的标记基类按 FullName 字符串比对,不引用该程序集。
		ModuleBuilder module = AssemblyBuilder
			.DefineDynamicAssembly(new AssemblyName("SponsorPackFakeMultiEnchantmentMod"), AssemblyBuilderAccess.Run)
			.DefineDynamicModule("SponsorPackFakeMultiEnchantmentMod");
		Type marker = module
			.DefineType("MultiEnchantmentMod.Api.MarkerEnchantmentModel", TypeAttributes.Public | TypeAttributes.Abstract)
			.CreateType();
		Type markerSubclass = module.DefineType("MultiEnchantmentMod.SomeMarker", TypeAttributes.Public, marker).CreateType();
		Type subEnchantment = module.DefineType("PengoTarot.PlanetSubEnchantment", TypeAttributes.Public).CreateType();
		Type unrelated = module.DefineType("SomeMod.SomeEnchantment", TypeAttributes.Public).CreateType();

		Expect(RandomEnchantmentPool.IsExcludedType(marker), "the MultiEnchantmentMod marker base type must be excluded");
		Expect(RandomEnchantmentPool.IsExcludedType(markerSubclass), "types deriving from the MultiEnchantmentMod marker must be excluded");
		Expect(RandomEnchantmentPool.IsExcludedType(subEnchantment), "types named *SubEnchantment must be excluded");
		Expect(!RandomEnchantmentPool.IsExcludedType(unrelated), "unrelated third-party enchantments must stay eligible");

		// 没有图标的第三方附魔按「模组内部伴随附魔」排除。预置 EnchantmentModel._iconPath 避开 Godot ResourceLoader。
		FieldInfo iconPath = typeof(EnchantmentModel).GetField("_iconPath", BindingFlags.Instance | BindingFlags.NonPublic)!;
		EnchantmentModel sharp = (Sharp)RuntimeHelpers.GetUninitializedObject(typeof(Sharp));
		iconPath.SetValue(sharp, EnchantmentModel.MissingIconPath);
		Expect(RandomEnchantmentPool.IsExcluded(sharp), "an enchantment falling back to the missing icon must be excluded");
		iconPath.SetValue(sharp, "res://images/enchantments/sharp.png");
		Expect(!RandomEnchantmentPool.IsExcluded(sharp), "an enchantment with a real icon must stay eligible");

		// 本包附魔的图标经 HextechRunesApi.RegisterEnchantmentIcon 登记(只改 Icon 不改 IconPath),IconPath 恒为
		// MissingIconPath,所以图标规则只能对非本包程序集生效,否则进化 / 熵增会被误排除。
		// (真实 canonical 实例要 ModelDb + Godot 资源层,测试进程里造不出来;这里用未初始化实例复现同样的 IconPath 状态。)
		EnchantmentModel evolution = (Evolution)RuntimeHelpers.GetUninitializedObject(typeof(Evolution));
		iconPath.SetValue(evolution, EnchantmentModel.MissingIconPath);
		Expect(!RandomEnchantmentPool.IsExcluded(evolution), "the sponsor pack's own enchantments must not be excluded by the icon rule");
	}

	// GetLegalEnchantments 只做「过 CanEnchant 的保序过滤」;池本身按 Id.Entry 的 Ordinal 顺序在 BuildPool 里排好。
	// 真实池要 ModelDb 造 canonical 实例(需要 Godot 资源层),测试进程里跑不了,所以走纯函数重载。
	[HextechTest]
	private static void RandomEnchantmentPoolLegalEnchantmentsPreserveOrderAndCanEnchant()
	{
		CardModel skill = (Bash)RuntimeHelpers.GetUninitializedObject(typeof(Bash));
		SetAutoProperty(skill, nameof(CardModel.Type), CardType.Skill);

		EnchantmentModel vigorous = (Vigorous)RuntimeHelpers.GetUninitializedObject(typeof(Vigorous));
		EnchantmentModel steady = (Steady)RuntimeHelpers.GetUninitializedObject(typeof(Steady));
		EnchantmentModel sharp = (Sharp)RuntimeHelpers.GetUninitializedObject(typeof(Sharp));
		EnchantmentModel adroit = (Adroit)RuntimeHelpers.GetUninitializedObject(typeof(Adroit));
		EnchantmentModel[] pool = [ vigorous, steady, sharp, adroit ];

		IReadOnlyList<EnchantmentModel> legal = RandomEnchantmentPool.GetLegalEnchantments(skill, pool);
		Equal(2, legal.Count, "legal enchantment count for a Skill card");
		Equal(steady, legal[0], "first legal enchantment keeps pool order");
		Equal(adroit, legal[1], "second legal enchantment keeps pool order");
		foreach (EnchantmentModel enchantment in legal)
		{
			Expect(enchantment.CanEnchant(skill), $"{enchantment.GetType().Name} must actually satisfy CanEnchant");
		}

	}

	// 墨影打出时对出牌目标施加虚弱,只能随机附在选敌人目标或群体攻击的牌上,否则打出时目标为空、悬牌卡死。
	[HextechTest]
	private static void RandomEnchantmentPoolOnlyGivesInkyToEnemyTargetedCards()
	{
		EnchantmentModel inky = (Inky)RuntimeHelpers.GetUninitializedObject(typeof(Inky));
		EnchantmentModel steady = (Steady)RuntimeHelpers.GetUninitializedObject(typeof(Steady));
		EnchantmentModel[] pool = [ inky, steady ];
		foreach ((TargetType target, bool allowed) in new[]
		{
			(TargetType.AnyEnemy, true),
			(TargetType.AllEnemies, true),
			(TargetType.Self, false),
			(TargetType.None, false),
			(TargetType.RandomEnemy, false),
			(TargetType.AnyAlly, false)
		})
		{
			CardModel card = (Bash)RuntimeHelpers.GetUninitializedObject(typeof(Bash));
			SetAutoProperty(card, nameof(CardModel.Type), CardType.Skill);
			SetAutoProperty(card, nameof(CardModel.TargetType), target);
			Expect(inky.CanEnchant(card), $"vanilla Inky.CanEnchant ignores the {target} target");
			Equal(allowed, RandomEnchantmentPool.GetLegalEnchantments(card, pool).Contains(inky), $"Inky legality for a {target} card");
			Expect(RandomEnchantmentPool.GetLegalEnchantments(card, pool).Contains(steady), $"other enchantments stay legal for a {target} card");
		}
	}

	// 复合附魔只剩一个只读迁移壳:恒不可附、只保留 SavedEnchantmentsJson 这一个 [SavedProperty](net-id 布局不变)、
	// 保留 OnEnchant 作为读档迁移入口。真正的迁移路径要 ModelDb + SaveUtil 造内层附魔,测试进程里无法执行。
	[HextechTest]
	private static void SponsorCompositeEnchantmentIsReadOnlyMigrationShell()
	{
		SponsorCompositeEnchantment shell = (SponsorCompositeEnchantment)RuntimeHelpers.GetUninitializedObject(typeof(SponsorCompositeEnchantment));
		Expect(!shell.CanEnchant((Bash)RuntimeHelpers.GetUninitializedObject(typeof(Bash))), "the migration shell must never be enchantable");
		Expect(!shell.HasExtraCardText, "the migration shell must not contribute card text");

		PropertyInfo[] savedProperties = typeof(SponsorCompositeEnchantment)
			.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
			.Where(static property => property.GetCustomAttributes()
				.Any(static attribute => attribute.GetType().Name == "SavedPropertyAttribute"))
			.ToArray();
		Equal(1, savedProperties.Length, "the migration shell must keep exactly one SavedProperty");
		Equal("SavedEnchantmentsJson", savedProperties[0].Name, "the SavedProperty name must not change (it decides the net-id layout)");
		Equal(typeof(string), savedProperties[0].PropertyType, "SavedEnchantmentsJson must stay a string");

		Expect(
			typeof(SponsorCompositeEnchantment).GetMethod(
				"OnEnchant",
				BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) != null,
			"the migration shell must keep OnEnchant as the save-load migration entry point");
		// 有意的 API 面守护:0.9.2 起多重附魔 API 已移除,迁移壳上重新出现任何公开方法都意味着有人把旧 API 加回来了。
		Expect(
			typeof(SponsorCompositeEnchantment).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
				.All(static method => method.Name is nameof(EnchantmentModel.CanEnchant) or "get_HasExtraCardText"),
			"the migration shell must not expose any multi-enchantment API any more");
	}

	// 熵减的「战后一次预览批量删除」不再靠 Hook.AfterCombatEnd 的补丁收集,改由第一个被回调的实例
	// 扫一遍牌组。选牌是纯函数,在这里守住:只挑本场打出过(PendingRemoval)的熵减牌,且保持牌组顺序。
	[HextechTest]
	private static void EntropyDecreaseCollectsOnlyCardsMarkedForRemoval()
	{
		CardModel plain = (Bash)RuntimeHelpers.GetUninitializedObject(typeof(Bash));

		CardModel unplayed = (Bash)RuntimeHelpers.GetUninitializedObject(typeof(Bash));
		SetAutoProperty(unplayed, nameof(CardModel.Enchantment), RuntimeHelpers.GetUninitializedObject(typeof(EntropyDecrease)));

		CardModel played = (Bash)RuntimeHelpers.GetUninitializedObject(typeof(Bash));
		EntropyDecrease playedEnchantment = (EntropyDecrease)RuntimeHelpers.GetUninitializedObject(typeof(EntropyDecrease));
		playedEnchantment.PendingRemoval = true;
		SetAutoProperty(played, nameof(CardModel.Enchantment), playedEnchantment);

		CardModel otherEnchantment = (Bash)RuntimeHelpers.GetUninitializedObject(typeof(Bash));
		SetAutoProperty(otherEnchantment, nameof(CardModel.Enchantment), RuntimeHelpers.GetUninitializedObject(typeof(EntropyIncrease)));

		CardModel alsoPlayed = (Bash)RuntimeHelpers.GetUninitializedObject(typeof(Bash));
		EntropyDecrease alsoPlayedEnchantment = (EntropyDecrease)RuntimeHelpers.GetUninitializedObject(typeof(EntropyDecrease));
		alsoPlayedEnchantment.PendingRemoval = true;
		SetAutoProperty(alsoPlayed, nameof(CardModel.Enchantment), alsoPlayedEnchantment);

		IReadOnlyList<CardModel> collected = EntropyDecrease.CollectPendingRemovalCards(
			[plain, unplayed, played, otherEnchantment, alsoPlayed]);
		Equal(2, collected.Count, "only the played entropy-decrease cards should be collected");
		Equal(played, collected[0], "collection keeps deck order");
		Equal(alsoPlayed, collected[1], "collection keeps deck order");
	}

	[HextechTest]
	private static void DollysMirrorRelicPagesStayWithinVanillaViewport()
	{
		DollyRelicPageLayout first = DollysMirrorForge.GetRelicPageLayout(13, 0);
		Equal(6, first.RelicCount, "first Dolly relic page count");
		Expect(!first.HasPreviousPage, "first Dolly relic page should not have previous-page navigation");
		Expect(first.HasNextPage, "first Dolly relic page should have next-page navigation");

		DollyRelicPageLayout middle = DollysMirrorForge.GetRelicPageLayout(13, 1);
		Equal(6, middle.RelicCount, "middle Dolly relic page count");
		Expect(middle.HasPreviousPage, "middle Dolly relic page should have previous-page navigation");
		Expect(middle.HasNextPage, "middle Dolly relic page should have next-page navigation");

		DollyRelicPageLayout last = DollysMirrorForge.GetRelicPageLayout(13, 99);
		Equal(1, last.RelicCount, "last Dolly relic page count");
		Expect(last.HasPreviousPage, "last Dolly relic page should have previous-page navigation");
		Expect(!last.HasNextPage, "last Dolly relic page should not have next-page navigation");
		Equal(2, last.PageIndex, "Dolly relic page index clamp");
	}

	// 契约表是选择界面、提示、识别与事件遗物注册的唯一来源:每种契约恰好一条,选项遗物能反查回自己的契约。
	[HextechTest]
	private static void AbyssalContractChoiceModelsMapToExpectedContracts()
	{
		(AbyssalContractKind Kind, Type ChoiceRelic)[] expected =
		[
			(AbyssalContractKind.Warrior, typeof(WarriorContractChoiceRelic)),
			(AbyssalContractKind.Hunter, typeof(HunterContractChoiceRelic)),
			(AbyssalContractKind.Regent, typeof(RegentContractChoiceRelic)),
			(AbyssalContractKind.Necrobinder, typeof(NecrobinderContractChoiceRelic)),
			(AbyssalContractKind.Automaton, typeof(AutomatonContractChoiceRelic))
		];
		SequenceEqual(
			expected.Select(static entry => entry.ChoiceRelic),
			AbyssalContractCatalog.ChoiceRelicTypes,
			"contract choice relics keep their registration/selection order");
		foreach ((AbyssalContractKind kind, Type choiceRelic) in expected)
		{
			RelicModel relic = (RelicModel)RuntimeHelpers.GetUninitializedObject(choiceRelic);
			Equal(kind, AbyssalContractCatalog.GetKindForChoice(relic), $"{choiceRelic.Name} maps to its contract");
		}

		Equal(AbyssalContractKind.None, AbyssalContractCatalog.GetKindForChoice(null), "no selection");
		Equal(
			AbyssalContractKind.None,
			AbyssalContractCatalog.GetKindForChoice((RelicModel)RuntimeHelpers.GetUninitializedObject(typeof(BlackBlood))),
			"unrelated relic");
		SequenceEqual(
			Enum.GetValues<AbyssalContractKind>().Where(static kind => kind != AbyssalContractKind.None),
			AbyssalContractCatalog.Choices.Select(static choice => choice.Kind),
			"every contract kind has exactly one choice entry, in enum order");
	}

	[HextechTest]
	private static void AbyssalContractWarriorEliteThresholdGrows()
	{
		int eliteKills = 0;
		int strengthBonuses = 0;
		Expect(
			AbyssalContractRune.AdvanceWarriorEliteProgress(ref eliteKills, ref strengthBonuses),
			"first elite should immediately grant the first strength bonus");
		Equal(0, eliteKills, "elite progress after first bonus");
		Equal(1, strengthBonuses, "first strength bonus count");

		Expect(
			!AbyssalContractRune.AdvanceWarriorEliteProgress(ref eliteKills, ref strengthBonuses),
			"one more elite should not yet grant the second strength bonus");
		Equal(1, eliteKills, "elite progress toward second bonus");
		Expect(
			AbyssalContractRune.AdvanceWarriorEliteProgress(ref eliteKills, ref strengthBonuses),
			"two more elites should grant the second strength bonus");
		Equal(0, eliteKills, "elite progress after second bonus");
		Equal(2, strengthBonuses, "second strength bonus count");
	}

	// 战士/自动机契约升级起始遗物、摄政契约替换起始遗物都读这张表(AbyssalContractBase.UpgradeCurrentStartingRelic、RegentContract)。
	[HextechTest]
	private static void AbyssalContractStarterUpgradeMappingsCoverVanillaCharacters()
	{
		(Type Character, Type Starter, Type Upgraded)[] expected =
		[
			// 测试工程里有同名夹具类 Program.BurningBlood,这里必须写全名。
			(typeof(Ironclad), typeof(MegaCrit.Sts2.Core.Models.Relics.BurningBlood), typeof(BlackBlood)),
			(typeof(Silent), typeof(RingOfTheSnake), typeof(RingOfTheDrake)),
			(typeof(Regent), typeof(DivineRight), typeof(DivineDestiny)),
			(typeof(Necrobinder), typeof(BoundPhylactery), typeof(PhylacteryUnbound)),
			(typeof(Defect), typeof(CrackedCore), typeof(InfusedCore))
		];
		foreach ((Type character, Type starter, Type upgraded) in expected)
		{
			CharacterModel model = (CharacterModel)RuntimeHelpers.GetUninitializedObject(character);
			Expect(AbyssalContractCatalog.TryGetStarterRelics(model, out AbyssalContractCatalog.StarterRelicUpgrade relics), $"{character.Name} has a starter mapping");
			Equal(starter, relics.Starter, $"{character.Name} starter relic");
			Equal(upgraded, relics.Upgraded, $"{character.Name} upgraded starter relic");
		}

		Equal(expected.Length, AbyssalContractCatalog.StarterRelics.Count, "one starter mapping per vanilla character");
	}

	[HextechTest]
	private static void AbyssalContractWarriorCardFilterRejectsSkillsAndPowers()
	{
		Expect(!AbyssalContractRune.IsWarriorForbiddenCardType(CardType.Attack), "attacks should remain legal");
		Expect(AbyssalContractRune.IsWarriorForbiddenCardType(CardType.Skill), "skills should be forbidden");
		Expect(AbyssalContractRune.IsWarriorForbiddenCardType(CardType.Power), "powers should be forbidden");
		Expect(!AbyssalContractRune.IsWarriorForbiddenCardType(CardType.Status), "statuses should remain legal");
		Expect(!AbyssalContractRune.IsWarriorForbiddenCardType(CardType.Curse), "curses should remain legal");
	}

	// 拓展包补丁的注入参数与目标签名，规则与本体的 PatchMethodSignaturesMatchTargets 共用。
	// 声明合法、目标也能解析，但 __result 等参数与新版本目标对不上时，Harmony 在游戏里拒绝整个补丁类。
	[HextechTest]
	private static void SponsorPatchMethodSignaturesMatchTargets()
	{
		List<string> problems = [];
		int checkedParameters = CollectPatchSignatureProblems(
			typeof(SponsorCatalog).Assembly,
			static type => type.GetCustomAttribute<SponsorPatchAttribute>()?.Id,
			problems);

		// 拓展包 5 个补丁类共 11 个注入参数；明显少于这个数说明目标解析失效、测试在空转。
		Expect(checkedParameters >= 10, $"only {checkedParameters} sponsor patch parameters were checked; target resolution is probably broken");
		Expect(problems.Count == 0, "sponsor patch signature problems:\n  " + string.Join("\n  ", problems));
	}

	// 拓展包补丁目标都能在当前目标版本的原版里解析（Optional 的补丁允许解析失败，与本体同规则）。
	[HextechTest]
	private static void SponsorPatchDeclarationsResolveToRealTargets()
	{
		List<string> problems = [];
		int resolved = 0;
		foreach (Type type in typeof(SponsorCatalog).Assembly.GetTypes())
		{
			List<HarmonyMethod> harmonyAttributes = HarmonyMethodExtensions.GetFromType(type);
			if (harmonyAttributes.Count == 0)
			{
				continue;
			}

			SponsorPatchAttribute? meta = type.GetCustomAttribute<SponsorPatchAttribute>();
			string? failure = DescribeUnresolvedTarget(HarmonyMethod.Merge(harmonyAttributes), type, type.GetMethods(PatchMemberFlags));
			if (failure == null)
			{
				resolved++;
			}
			else if (meta?.Optional != true)
			{
				problems.Add($"{type.FullName} ({meta?.Id}): {failure}");
			}
		}

		Expect(resolved > 0, "sponsor pack declares resolvable patches");
		Expect(problems.Count == 0, "sponsor patch target problems:\n  " + string.Join("\n  ", problems));
	}
}
