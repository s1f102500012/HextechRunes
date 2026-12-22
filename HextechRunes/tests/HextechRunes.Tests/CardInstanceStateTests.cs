using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using HarmonyLib;
using HextechRunesSponsorPack;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace HextechRunes.Tests;

internal static partial class Program
{
	// 从实现反查登记表，避免只遍历已登记项时漏掉整个新状态。保留重复项，防止同一实现执行两次。
	[HextechTest]
	private static void CardInstanceStateImplementationsAreRegisteredOnce()
	{
		Assembly[] packages = [typeof(ModEntry).Assembly, typeof(DesperateFinaleRune).Assembly];
		Type[] implementations = packages.SelectMany(static package => package.GetTypes())
			.Where(static type => !type.IsAbstract && !type.ContainsGenericParameters
				&& typeof(IHextechCardInstanceState).IsAssignableFrom(type))
			.OrderBy(static type => type.FullName, StringComparer.Ordinal)
			.ToArray();
		Type[] registered = HextechCardInstanceState.States.Select(static state => state.GetType())
			.OrderBy(static type => type.FullName, StringComparer.Ordinal)
			.ToArray();
		SequenceEqual(implementations, registered, "each concrete card state must be registered exactly once");
	}

	/// <summary>
	/// 卡牌实例附加状态的生命周期护栏：登记表里的每个状态都必须有探针，并完整走一遍
	/// 设置状态 → 牌库克隆 → 战斗克隆 → ToSerializable → JSON → FromSerializable，再走升级定稿与降级。
	/// 战斗克隆的约定各状态不同（自升级计数只记在牌库本体上，关键词跟随副本），由各自的探针断言。
	/// 最后把全部状态叠在一张卡上，核对 Props 条目按登记顺序追加（存档/联机契约）。
	/// </summary>
	[HextechTest]
	private static void CardInstanceStatesSurviveCloneSaveAndReload()
	{
		using IDisposable models = InjectMissingModels(typeof(IronWave));
		Harmony harmony = new("HextechRunes.Tests.CardInstanceState");
		try
		{
			PatchCardInstanceStateLifecycle(harmony);
			IronWave canonical = ModelDb.Card<IronWave>();
			decimal baseDamage = canonical.DynamicVars.Damage.BaseValue;
			decimal baseBlock = canonical.DynamicVars.Block.BaseValue;
			CardKeyword[] persistentKeywords = [CardKeyword.Ethereal, CardKeyword.Retain, CardKeyword.Innate];
			KeywordPersistenceTracker[] trackers =
			[
				KeywordPersistenceTrackers.ThoughtOverwrite,
				KeywordPersistenceTrackers.CurtainCall,
				KeywordPersistenceTrackers.CosplayInnate,
				KeywordPersistenceTrackers.CorruptedBranchInnate,
				KeywordPersistenceTrackers.UndyingEthereal
			];

			void ExpectGrowth(CardModel card, decimal damage, decimal block, string label)
			{
				Equal(damage, card.DynamicVars.Damage.BaseValue, $"{label}: damage");
				Equal(block, card.DynamicVars.Block.BaseValue, $"{label}: block");
			}

			void ExpectKeywords(CardModel card, string label)
			{
				foreach (KeywordPersistenceTracker tracker in trackers)
				{
					Expect(tracker.IsTracked(card), $"{label}: {tracker.MarkerSavedPropertyName} tracked on this instance");
				}

				foreach (CardKeyword keyword in persistentKeywords)
				{
					Expect(card.Keywords.Contains(keyword), $"{label}: keyword {keyword}");
				}
			}

			Dictionary<IHextechCardInstanceState, CardInstanceStateProbe> probes = new(ReferenceEqualityComparer.Instance)
			{
				[HextechSelfUpgradeCardStore.InstanceState] = new(
					"self-upgrade",
					Seed: static card =>
					{
						HextechSelfUpgradeCardStore.AddDamageOnPlay(card, 2);
						HextechSelfUpgradeCardStore.AddBlockOnPlay(card, 3);
					},
					ExpectPersistent: (card, label) => ExpectGrowth(card, baseDamage + 2, baseBlock + 3, label),
					// 白值随克隆继承，计数不跟随：打出时经 DeckVersion 记在牌库本体上。
					ExpectCombatCopy: (card, label) => ExpectGrowth(card, baseDamage + 2, baseBlock + 3, label),
					CombatCopySavedProps: [],
					ExpectReloadedCombatCopy: (card, label) => ExpectGrowth(card, baseDamage, baseBlock, label),
					ExpectUpgraded: (card, plain, label) => ExpectGrowth(card, plain.DynamicVars.Damage.BaseValue + 2, plain.DynamicVars.Block.BaseValue + 3, label),
					PersistentSavedProps:
					[
						(HextechSelfUpgradeCardStore.DamageBonusSavedPropertyName, 2),
						(HextechSelfUpgradeCardStore.BlockBonusSavedPropertyName, 3)
					]),
				[KeywordPersistenceCardState.Instance] = new(
					"keyword-persistence",
					Seed: card =>
					{
						foreach (KeywordPersistenceTracker tracker in trackers)
						{
							tracker.Restore(card);
						}
					},
					ExpectPersistent: ExpectKeywords,
					// 战斗副本在克隆时就从源牌快照恢复关键词与追踪，存档同样写出全部标记。
					ExpectCombatCopy: ExpectKeywords,
					CombatCopySavedProps: trackers.Select(static tracker => (tracker.MarkerSavedPropertyName, 1)).ToArray(),
					ExpectReloadedCombatCopy: ExpectKeywords,
					ExpectUpgraded: (card, _, label) => ExpectKeywords(card, label),
					PersistentSavedProps: trackers.Select(static tracker => (tracker.MarkerSavedPropertyName, 1)).ToArray())
			};

			SequenceEqual(
				HextechCardInstanceState.States.Select(static state => state.GetType().FullName),
				HextechCardInstanceState.States.Where(probes.ContainsKey).Select(static state => state.GetType().FullName),
				"every registered card instance state has a lifecycle probe");
			Equal(probes.Count, HextechCardInstanceState.States.Count, "every probe targets a registered state");

			foreach (IHextechCardInstanceState state in HextechCardInstanceState.States)
			{
				RunCardInstanceStateProbe(probes[state]);
			}

			// 全部状态叠在一张卡上：Props 条目按登记顺序追加，各状态内部顺序不变。
			CardInstanceStateFixture all = CreateCardInstanceStateFixture();
			CardModel combined = all.Run.CreateCard<IronWave>(all.Owner);
			foreach (IHextechCardInstanceState state in HextechCardInstanceState.States)
			{
				probes[state].Seed(combined);
			}

			(string Name, int Value)[] expectedProps =
			[
				(HextechSelfUpgradeCardStore.DamageBonusSavedPropertyName, 2),
				(HextechSelfUpgradeCardStore.BlockBonusSavedPropertyName, 3),
				(ThoughtOverwriteRune.EtherealMarkerSavedPropertyName, 1),
				(CurtainCallRune.RetainMarkerSavedPropertyName, 1),
				(HextechRunesApi.PersistentInnateMarkerSavedPropertyName, 1),
				(CorruptedBranchRune.InnateMarkerSavedPropertyName, 1),
				(UndyingUpgradeRune.EtherealMarkerSavedPropertyName, 1)
			];
			SequenceEqual(
				HextechCardInstanceState.States.SelectMany(state => probes[state].PersistentSavedProps),
				expectedProps,
				"probe contract matches the frozen save layout");
			SequenceEqual(expectedProps, SavedInts(combined.ToSerializable()), "combined save appends state entries in registration order");
			CardModel combinedReloaded = all.Run.LoadCard(RoundTripCardJson(combined.ToSerializable()), all.Owner);
			foreach (IHextechCardInstanceState state in HextechCardInstanceState.States)
			{
				probes[state].ExpectPersistent(combinedReloaded, $"combined reload ({probes[state].Name})");
			}
		}
		finally
		{
			harmony.UnpatchAll(harmony.Id);
		}
	}

	private static void RunCardInstanceStateProbe(CardInstanceStateProbe probe)
	{
		string name = probe.Name;
		CardInstanceStateFixture fixture = CreateCardInstanceStateFixture();
		CardModel original = fixture.Run.CreateCard<IronWave>(fixture.Owner);
		probe.Seed(original);
		probe.ExpectPersistent(original, $"{name}: seeded deck card");

		CardModel deckCopy = fixture.Run.CloneCard(original);
		probe.ExpectPersistent(deckCopy, $"{name}: deck clone");

		CardModel combatCopy = fixture.Combat.CloneCard(deckCopy);
		combatCopy.DeckVersion = deckCopy;
		probe.ExpectCombatCopy(combatCopy, $"{name}: combat clone");

		SerializableCard deckSave = deckCopy.ToSerializable();
		SequenceEqual(probe.PersistentSavedProps, SavedInts(deckSave), $"{name}: deck clone save entries");
		CardModel reloaded = fixture.Run.LoadCard(RoundTripCardJson(deckSave), fixture.Owner);
		probe.ExpectPersistent(reloaded, $"{name}: deck clone reloaded");
		SequenceEqual(probe.PersistentSavedProps, SavedInts(reloaded.ToSerializable()), $"{name}: reloaded card saves the same entries");

		SerializableCard combatSave = combatCopy.ToSerializable();
		SequenceEqual(probe.CombatCopySavedProps, SavedInts(combatSave), $"{name}: combat clone save entries");
		probe.ExpectReloadedCombatCopy(fixture.Run.LoadCard(RoundTripCardJson(combatSave), fixture.Owner), $"{name}: combat clone reloaded");

		CardModel plain = fixture.Run.CreateCard<IronWave>(fixture.Owner);
		plain.UpgradeInternal();
		plain.FinalizeUpgradeInternal();
		reloaded.UpgradeInternal();
		reloaded.FinalizeUpgradeInternal();
		probe.ExpectUpgraded(reloaded, plain, $"{name}: after finalize upgrade");
#if STS2_114_OR_NEWER
		reloaded.DowngradeInternal(1);
#else
		reloaded.DowngradeInternal();
#endif
		probe.ExpectPersistent(reloaded, $"{name}: after downgrade");
	}

	/// <summary>只打卡牌实例状态的生命周期补丁（不经 HextechPatcher，避免其他补丁类的 Prepare 触碰 Godot）。</summary>
	internal static void PatchCardInstanceStateLifecycle(Harmony harmony)
	{
		Type[] patches = typeof(HextechCardInstanceState).GetNestedTypes(BindingFlags.NonPublic)
			.Where(static type => type.IsDefined(typeof(HarmonyPatch)))
			.ToArray();
		Equal(6, patches.Length, "card instance state lifecycle patch classes");
		foreach (Type patch in patches)
		{
			harmony.CreateClassProcessor(patch).Patch();
		}
	}

	private static CardInstanceStateFixture CreateCardInstanceStateFixture()
	{
		RunState run = (RunState)RuntimeHelpers.GetUninitializedObject(typeof(RunState));
		AccessTools.Field(typeof(RunState), "_allCards").SetValue(run, new List<CardModel>());
		Player owner = CreateOrdinalTestPlayer(1);
		AccessTools.Field(typeof(Player), "_runState").SetValue(owner, run);
		SetAutoProperty(owner, nameof(Player.Deck), new CardPile(PileType.Deck));
		return new CardInstanceStateFixture(run, owner, new CombatState(runState: run));
	}

	private static SerializableCard RoundTripCardJson(SerializableCard save)
	{
		var jsonType = JsonSerializationUtility.GetTypeInfo<SerializableCard>();
		return JsonSerializer.Deserialize(JsonSerializer.Serialize(save, jsonType), jsonType)!;
	}

	private static (string Name, int Value)[] SavedInts(SerializableCard save)
	{
		return save.Props?.ints?.Select(static property => (property.name, property.value)).ToArray() ?? [];
	}

	private sealed record CardInstanceStateFixture(RunState Run, Player Owner, CombatState Combat);

	/// <param name="ExpectPersistent">牌库本体、牌库克隆、读档结果、降级之后应有的完整状态。</param>
	/// <param name="ExpectCombatCopy">战斗克隆（已设 DeckVersion）的约定。</param>
	/// <param name="CombatCopySavedProps">战斗克隆存档写出的 Props 整数项。</param>
	/// <param name="ExpectReloadedCombatCopy">战斗克隆存档经 JSON 读回后的约定。</param>
	/// <param name="ExpectUpgraded">升级定稿后（与同样升级的无状态卡对照）。</param>
	/// <param name="PersistentSavedProps">牌库卡存档写出的 Props 整数项（顺序是契约）。</param>
	private sealed record CardInstanceStateProbe(
		string Name,
		Action<CardModel> Seed,
		Action<CardModel, string> ExpectPersistent,
		Action<CardModel, string> ExpectCombatCopy,
		(string Name, int Value)[] CombatCopySavedProps,
		Action<CardModel, string> ExpectReloadedCombatCopy,
		Action<CardModel, CardModel, string> ExpectUpgraded,
		(string Name, int Value)[] PersistentSavedProps);
}
