using MegaCrit.Sts2.Core.Models.Relics;

namespace HextechRunes;

/// <summary>
/// 原版遗物 <see cref="PaelsTooth"/> 拿走牌时的卡牌实例状态衔接。
/// </summary>
/// <remarks>
/// 它对每张选中的牌先 <c>MutableClone()</c> 再 <c>ToSerializable()</c>，不经过 <c>RunState.CloneCard</c>：
/// 裸克隆不在任何附加状态的登记里，写出的存档没有标记，战后还回来的牌会丢掉永久成长和运行期附加关键词。
/// 原版紧接着同步调用 <c>CardPileCmd.RemoveFromDeck(源牌)</c>，此时源牌和刚写入的存档都在手上，就在这里按源牌补写。
/// 不改 <c>AbstractModel.MutableClone</c>：那是所有模型克隆（含升级预览）的共用入口。
/// </remarks>
internal static class HextechPaelsToothCardStateHooks
{
	private static readonly AsyncLocal<StorageScope?> CurrentStorage = new();

	private sealed class StorageScope(PaelsTooth relic)
	{
		private int _handled = relic.SerializableCards.Count;

		/// <summary>只在遗物新存入一张同名牌之后的第一次移除时补写；移除钩子里连带移除的其他牌不会误写。</summary>
		internal void OnRemoving(CardModel source)
		{
			List<SerializableCard> stored = relic.SerializableCards;
			if (stored.Count <= _handled)
			{
				return;
			}

			_handled = stored.Count;
			SerializableCard save = stored[^1];
			if (save.Id == source.Id)
			{
				HextechCardInstanceState.AfterSave(source, save);
			}
		}
	}

	[HarmonyPatch(typeof(PaelsTooth), nameof(PaelsTooth.AfterObtained), new Type[0])]
	[HextechPatch("card.instance-state.paels-tooth-scope", "卡牌实例状态")]
	private static class StorageScopePatch
	{
		[HarmonyPrefix]
		private static void Prefix(PaelsTooth __instance, out StorageScope? __state)
		{
			__state = CurrentStorage.Value;
			CurrentStorage.Value = new StorageScope(__instance);
		}

		// 选牌后的续体沿用启动时捕获的作用域；这里只还原调用方自己的上下文。
		[HarmonyFinalizer]
		private static void Finalizer(StorageScope? __state)
		{
			CurrentStorage.Value = __state;
		}
	}

	[HarmonyPatch(typeof(CardPileCmd), nameof(CardPileCmd.RemoveFromDeck), typeof(CardModel), typeof(bool))]
	[HextechPatch("card.instance-state.paels-tooth-store", "卡牌实例状态")]
	private static class StoredCardRemovalPatch
	{
		[HarmonyPrefix]
		private static void Prefix(CardModel card)
		{
			CurrentStorage.Value?.OnRemoving(card);
		}
	}
}
