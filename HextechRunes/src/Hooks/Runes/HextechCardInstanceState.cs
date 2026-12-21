namespace HextechRunes;

/// <summary>卡牌重建时机：原版这两处会整体替换关键词或 <c>DynamicVars</c>，附加状态需要在前后自行保留或补回。</summary>
internal enum HextechCardRebuild
{
	/// <summary><c>CardModel.DowngradeInternal</c>：用 canonical 克隆整体替换 <c>DynamicVars</c> 并重建关键词。</summary>
	Downgrade,

	/// <summary><c>CardModel.FinalizeUpgradeInternal</c>：升级定稿时重建关键词。</summary>
	FinalizeUpgrade
}

/// <summary>
/// 一种挂在卡牌实例上的模组附加状态（原版卡不能加 <c>[SavedProperty]</c>，只能按实例旁挂）。
/// 每个生命周期点都必须显式实现，哪怕什么都不做也要写明原因：新增状态时不可能漏掉某个时机。
/// 实现不写日志（测试进程里原版 Logger 会触碰 Godot）。
/// </summary>
internal interface IHextechCardInstanceState
{
	/// <summary>牌库级克隆（<c>RunState.CloneCard</c>：镜中倒影、复视等复制牌组的路径）之后。</summary>
	void AfterDeckClone(CardModel source, CardModel clone);

	/// <summary>战斗级克隆（<c>CombatState.CloneCard</c>：开战时从牌库复制战斗副本，随后原版才设置 <c>DeckVersion</c>）之后。</summary>
	void AfterCombatClone(CardModel source, CardModel clone);

	/// <summary>存档写入（<c>CardModel.ToSerializable</c>）之后：把状态写进 <see cref="SerializableCard.Props"/>，键名与写入顺序是存档/联机契约。</summary>
	void AfterSave(CardModel card, SerializableCard save);

	/// <summary>读档恢复（<c>CardModel.FromSerializable</c>）之后。</summary>
	void AfterLoad(SerializableCard save, CardModel card);

	/// <summary>重建之前：返回要在重建后恢复的快照；不需要时返回 null（不分配）。</summary>
	object? BeforeRebuild(CardModel card, HextechCardRebuild rebuild);

	/// <summary>重建之后：<paramref name="snapshot"/> 是同一状态 <see cref="BeforeRebuild"/> 的返回值。</summary>
	void AfterRebuild(CardModel card, HextechCardRebuild rebuild, object? snapshot);
}

/// <summary>
/// 卡牌实例附加状态的唯一登记表与唯一一组生命周期补丁：每个原版目标只挂一个补丁类，按登记顺序分发给全部状态。
/// </summary>
/// <remarks>
/// 登记顺序即同一目标上各状态的执行顺序，也是 <see cref="SerializableCard.Props"/> 里各状态条目的追加顺序（存档/联机契约），
/// 不能重排；新状态只能追加在末尾。这个顺序沿用合并前两套补丁在 Harmony 里的实际顺序（同优先级按安装序，
/// 自升级卡牌存储的补丁类先于关键词持久化安装）。
/// </remarks>
internal static class HextechCardInstanceState
{
	private static readonly IHextechCardInstanceState[] OrderedStates =
	[
		HextechSelfUpgradeCardStore.InstanceState,
		KeywordPersistenceCardState.Instance
	];

	/// <summary>按登记顺序的全部状态。</summary>
	internal static IReadOnlyList<IHextechCardInstanceState> States => OrderedStates;

	internal static void AfterDeckClone(CardModel source, CardModel clone)
	{
		foreach (IHextechCardInstanceState state in OrderedStates)
		{
			state.AfterDeckClone(source, clone);
		}
	}

	internal static void AfterCombatClone(CardModel source, CardModel clone)
	{
		foreach (IHextechCardInstanceState state in OrderedStates)
		{
			state.AfterCombatClone(source, clone);
		}
	}

	internal static void AfterSave(CardModel card, SerializableCard save)
	{
		foreach (IHextechCardInstanceState state in OrderedStates)
		{
			state.AfterSave(card, save);
		}
	}

	internal static void AfterLoad(SerializableCard save, CardModel card)
	{
		foreach (IHextechCardInstanceState state in OrderedStates)
		{
			state.AfterLoad(save, card);
		}
	}

	/// <summary>按登记下标收集快照；全部为 null 时不分配数组。</summary>
	internal static object?[]? BeforeRebuild(CardModel card, HextechCardRebuild rebuild)
	{
		object?[]? snapshots = null;
		for (int i = 0; i < OrderedStates.Length; i++)
		{
			object? snapshot = OrderedStates[i].BeforeRebuild(card, rebuild);
			if (snapshot != null)
			{
				snapshots ??= new object?[OrderedStates.Length];
				snapshots[i] = snapshot;
			}
		}

		return snapshots;
	}

	internal static void AfterRebuild(CardModel card, HextechCardRebuild rebuild, object?[]? snapshots)
	{
		for (int i = 0; i < OrderedStates.Length; i++)
		{
			OrderedStates[i].AfterRebuild(card, rebuild, snapshots?[i]);
		}
	}

	[HarmonyPatch(typeof(RunState), nameof(RunState.CloneCard), typeof(CardModel))]
	[HextechPatch("card.instance-state.clone-deck", "卡牌实例状态")]
	private static class DeckClonePatch
	{
		[HarmonyPostfix]
		private static void Postfix(CardModel mutableCard, CardModel __result)
		{
			AfterDeckClone(mutableCard, __result);
		}
	}

	[HarmonyPatch(typeof(CombatState), nameof(CombatState.CloneCard), typeof(CardModel))]
	[HextechPatch("card.instance-state.clone-combat", "卡牌实例状态")]
	private static class CombatClonePatch
	{
		[HarmonyPostfix]
		private static void Postfix(CardModel mutableCard, CardModel __result)
		{
			AfterCombatClone(mutableCard, __result);
		}
	}

	[HarmonyPatch(typeof(CardModel), nameof(CardModel.ToSerializable), new Type[0])]
	[HextechPatch("card.instance-state.save", "卡牌实例状态")]
	private static class SavePatch
	{
		[HarmonyPostfix]
		private static void Postfix(CardModel __instance, SerializableCard __result)
		{
			AfterSave(__instance, __result);
		}
	}

	[HarmonyPatch(typeof(CardModel), nameof(CardModel.FromSerializable), typeof(SerializableCard))]
	[HextechPatch("card.instance-state.load", "卡牌实例状态")]
	private static class LoadPatch
	{
		[HarmonyPostfix]
		private static void Postfix(SerializableCard save, CardModel __result)
		{
			AfterLoad(save, __result);
		}
	}

	// 0.114.0 起 DowngradeInternal 带降级级数参数，没有无参重载。
#if STS2_114_OR_NEWER
	[HarmonyPatch(typeof(CardModel), nameof(CardModel.DowngradeInternal), typeof(int))]
#else
	[HarmonyPatch(typeof(CardModel), nameof(CardModel.DowngradeInternal), new Type[0])]
#endif
	[HextechPatch("card.instance-state.downgrade", "卡牌实例状态")]
	private static class DowngradePatch
	{
		[HarmonyPrefix]
		private static void Prefix(CardModel __instance, out object?[]? __state)
		{
			__state = BeforeRebuild(__instance, HextechCardRebuild.Downgrade);
		}

		[HarmonyPostfix]
		private static void Postfix(CardModel __instance, object?[]? __state)
		{
			AfterRebuild(__instance, HextechCardRebuild.Downgrade, __state);
		}
	}

	[HarmonyPatch(typeof(CardModel), nameof(CardModel.FinalizeUpgradeInternal), new Type[0])]
	[HextechPatch("card.instance-state.finalize-upgrade", "卡牌实例状态")]
	private static class FinalizeUpgradePatch
	{
		[HarmonyPrefix]
		private static void Prefix(CardModel __instance, out object?[]? __state)
		{
			__state = BeforeRebuild(__instance, HextechCardRebuild.FinalizeUpgrade);
		}

		[HarmonyPostfix]
		private static void Postfix(CardModel __instance, object?[]? __state)
		{
			AfterRebuild(__instance, HextechCardRebuild.FinalizeUpgrade, __state);
		}
	}
}
