namespace HextechRunes;

/// <summary>
/// 运行期附加关键词（思维覆写/谢幕/扮演/腐化枝/不死）的卡牌实例状态，在 <see cref="HextechCardInstanceState"/> 登记（登记顺序第二位）。
/// </summary>
/// <remarks>
/// 原版克隆(DeepCloneFields)只按"有来源"的关键词重建 _keywords,这类运行期附加的关键词与追踪标记都会丢;
/// 镜中倒影、复视等复制整副牌组的路径拿到的副本因此没有虚无词条。两种克隆都把源牌的持久化快照原样恢复到副本上,
/// 副本自己成为被追踪的版本；降级与升级定稿重建关键词前后同样做一次快照与恢复。
/// </remarks>
internal sealed class KeywordPersistenceCardState : IHextechCardInstanceState
{
	// 顺序即存档里标记项的追加顺序与读档恢复顺序，不能重排。
	private static readonly KeywordPersistenceTracker[] Trackers =
	[
		KeywordPersistenceTrackers.ThoughtOverwrite,
		KeywordPersistenceTrackers.CurtainCall,
		KeywordPersistenceTrackers.CosplayInnate,
		KeywordPersistenceTrackers.CorruptedBranchInnate,
		KeywordPersistenceTrackers.UndyingEthereal
	];

	internal static readonly KeywordPersistenceCardState Instance = new();

	private KeywordPersistenceCardState()
	{
	}

	/// <summary>按 <see cref="Trackers"/> 下标记录的"需要保留"位图。</summary>
	private readonly struct KeywordPersistenceSnapshot
	{
		private readonly int _persistMask;

		private KeywordPersistenceSnapshot(int persistMask)
		{
			_persistMask = persistMask;
		}

		internal bool IsEmpty => _persistMask == 0;

		internal static KeywordPersistenceSnapshot Capture(CardModel? card)
		{
			if (card == null)
			{
				return default;
			}

			int mask = 0;
			for (int i = 0; i < Trackers.Length; i++)
			{
				if (Trackers[i].ShouldPersist(card))
				{
					mask |= 1 << i;
				}
			}

			return new KeywordPersistenceSnapshot(mask);
		}

		internal void Restore(CardModel? card)
		{
			if (card == null)
			{
				return;
			}

			for (int i = 0; i < Trackers.Length; i++)
			{
				if ((_persistMask & (1 << i)) != 0)
				{
					Trackers[i].Restore(card);
				}
			}
		}
	}

	/// <summary>存档：按固定顺序为需要保留的关键词追加值为 1 的标记（已有同名项不重复写）。</summary>
	private static void WriteMarkers(CardModel card, SerializableCard save)
	{
		foreach (KeywordPersistenceTracker tracker in Trackers)
		{
			if (tracker.ShouldPersist(card))
			{
				HextechCardSavedProps.AddIntIfMissing(save, tracker.MarkerSavedPropertyName, 1);
			}
		}
	}

	/// <summary>读档：带非 0 标记的关键词恢复到卡上并重新追踪。</summary>
	private static void RestoreFromMarkers(SerializableCard save, CardModel card)
	{
		foreach (KeywordPersistenceTracker tracker in Trackers)
		{
			if (HextechCardSavedProps.HasNonZeroInt(save.Props, tracker.MarkerSavedPropertyName))
			{
				tracker.Restore(card);
			}
		}
	}

	public void AfterDeckClone(CardModel source, CardModel clone)
	{
		KeywordPersistenceSnapshot.Capture(source).Restore(clone);
	}

	// 战斗副本此时还没有 DeckVersion，只能从源牌快照恢复；之后它同时经 DeckVersion 继承牌库本体的追踪。
	public void AfterCombatClone(CardModel source, CardModel clone)
	{
		KeywordPersistenceSnapshot.Capture(source).Restore(clone);
	}

	public void AfterSave(CardModel card, SerializableCard save)
	{
		WriteMarkers(card, save);
	}

	public void AfterLoad(SerializableCard save, CardModel card)
	{
		RestoreFromMarkers(save, card);
	}

	// 空快照的恢复什么都不做，返回 null 免去装箱。
	public object? BeforeRebuild(CardModel card, HextechCardRebuild rebuild)
	{
		KeywordPersistenceSnapshot snapshot = KeywordPersistenceSnapshot.Capture(card);
		return snapshot.IsEmpty ? null : snapshot;
	}

	public void AfterRebuild(CardModel card, HextechCardRebuild rebuild, object? snapshot)
	{
		if (snapshot is KeywordPersistenceSnapshot captured)
		{
			captured.Restore(card);
		}
	}
}
