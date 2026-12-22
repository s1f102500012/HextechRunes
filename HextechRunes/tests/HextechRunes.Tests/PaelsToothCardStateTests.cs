using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace HextechRunes.Tests;

internal static partial class Program
{
	private static IReadOnlyList<CardModel> _paelsToothSelection = [];
	private static Action<CardModel>? _paelsToothRemoving;

	/// <summary>
	/// 走真实的 PaelsTooth.AfterObtained 状态机（只替换选牌界面、牌堆移除和标题文本）：
	/// 拿走的牌带着永久成长与附加关键词写进遗物，经 JSON 读回后仍在；没有附加状态的牌不多写条目。
	/// </summary>
	[HextechTest]
	private static void PaelsToothKeepsStoredCardInstanceState()
	{
		using IDisposable models = InjectMissingModels(typeof(IronWave), typeof(PaelsTooth));
		Harmony harmony = new("HextechRunes.Tests.PaelsTooth");
		try
		{
			PatchCardInstanceStateLifecycle(harmony);
			foreach (Type patch in typeof(HextechPaelsToothCardStateHooks).GetNestedTypes(BindingFlags.NonPublic)
				.Where(static type => type.IsDefined(typeof(HarmonyPatch))))
			{
				harmony.CreateClassProcessor(patch).Patch();
			}

			harmony.Patch(
				AccessTools.Method(typeof(CardSelectCmd), nameof(CardSelectCmd.FromDeckForRemoval)),
				prefix: new HarmonyMethod(typeof(Program), nameof(PaelsToothSelectionPrefix)));
			harmony.Patch(
				AccessTools.Method(typeof(CardPileCmd), nameof(CardPileCmd.RemoveFromDeck), [typeof(IReadOnlyList<CardModel>), typeof(bool)]),
				prefix: new HarmonyMethod(typeof(Program), nameof(PaelsToothRemovalPrefix)));
			harmony.Patch(
				AccessTools.Method(typeof(PaelsTooth), "UpdateCardList"),
				prefix: new HarmonyMethod(typeof(Program), nameof(PaelsToothUpdateCardListPrefix)));

			CardInstanceStateFixture fixture = CreateCardInstanceStateFixture();
			decimal baseDamage = ModelDb.Card<IronWave>().DynamicVars.Damage.BaseValue;
			CardModel grown = fixture.Run.CreateCard<IronWave>(fixture.Owner);
			HextechSelfUpgradeCardStore.AddDamageOnPlay(grown, 4);
			KeywordPersistenceTrackers.ThoughtOverwrite.Restore(grown);
			CardModel plain = fixture.Run.CreateCard<IronWave>(fixture.Owner);
			CardModel bystander = fixture.Run.CreateCard<IronWave>(fixture.Owner);
			HextechSelfUpgradeCardStore.AddDamageOnPlay(bystander, 9);

			PaelsTooth relic = (PaelsTooth)ModelDb.Relic<PaelsTooth>().ToMutable();
			relic.Owner = fixture.Owner;
			_paelsToothSelection = [grown, plain];
			// 移除 plain 时连带移除另一张同名成长牌：不能把它的成长写到 plain 的存档上。
			_paelsToothRemoving = card =>
			{
				if (ReferenceEquals(card, plain))
				{
					CardPileCmd.RemoveFromDeck(bystander, showPreview: false).GetAwaiter().GetResult();
				}
			};
			relic.AfterObtained().GetAwaiter().GetResult();

			Equal(2, relic.SerializableCards.Count, "stored cards");
			SequenceEqual(
				[(HextechSelfUpgradeCardStore.DamageBonusSavedPropertyName, 4), (ThoughtOverwriteRune.EtherealMarkerSavedPropertyName, 1)],
				SavedInts(relic.SerializableCards[0]),
				"stored grown card keeps its state entries");
			SequenceEqual([], SavedInts(relic.SerializableCards[1]), "stored plain card has no state entries");

			CardModel returned = fixture.Run.LoadCard(RoundTripCardJson(relic.SerializableCards[0]), fixture.Owner);
			Equal(baseDamage + 4, returned.DynamicVars.Damage.BaseValue, "returned card damage");
			Expect(returned.Keywords.Contains(CardKeyword.Ethereal), "returned card keeps Ethereal");

			// 作用域不泄漏：事后普通删牌不改动遗物里的存档。
			CardPileCmd.RemoveFromDeck(bystander, showPreview: false).GetAwaiter().GetResult();
			SequenceEqual([], SavedInts(relic.SerializableCards[1]), "later removals leave stored cards alone");
		}
		finally
		{
			_paelsToothSelection = [];
			_paelsToothRemoving = null;
			harmony.UnpatchAll(harmony.Id);
		}
	}

	private static bool PaelsToothSelectionPrefix(ref Task<IEnumerable<CardModel>> __result)
	{
		__result = SelectAsync();
		return false;

		// 真正异步返回，核对作用域能跟到选牌之后的续体。
		static async Task<IEnumerable<CardModel>> SelectAsync()
		{
			await Task.Delay(1).ConfigureAwait(false);
			return _paelsToothSelection;
		}
	}

	private static bool PaelsToothRemovalPrefix(IReadOnlyList<CardModel> cards, ref Task __result)
	{
		foreach (CardModel card in cards)
		{
			_paelsToothRemoving?.Invoke(card);
		}

		__result = Task.CompletedTask;
		return false;
	}

	private static bool PaelsToothUpdateCardListPrefix() => false;
}
