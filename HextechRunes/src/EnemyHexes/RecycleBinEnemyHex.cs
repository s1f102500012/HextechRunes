namespace HextechRunes;

/// <summary>
/// 回收站（敌方，黄金）：玩家抽牌堆打乱洗牌时，所有状态牌放到抽牌堆顶部。
/// 技术规则（不写进描述）：该玩家同时持有我方回收站（RecycleBinRune）时，敌方回收站对他不生效；
/// 开战时的初始洗牌不处理（与我方回收站一致）。联机时每名玩家的洗牌各自判断。
/// </summary>
internal sealed class RecycleBinEnemyHex : HextechEnemyHexEffect
{
	internal override MonsterHexKind Kind => MonsterHexKind.RecycleBin;

	// 与我方回收站走同一个原版洗牌顺序钩子（Hook.ModifyShuffleOrder）。原版 CardPileCmd.Shuffle 把弃牌堆与原抽牌堆的牌
	// 合成一个列表、稳定洗乱后调用本钩子，再按列表顺序以 CardPilePosition.Bottom 逐张放回抽牌堆，所以下标 0 是牌堆顶
	//（原版完美契合附魔与调试“下一次洗牌置顶”都是 Insert(0, …)）。这里把状态牌整体挪到列表最前，状态牌之间、
	// 其余牌之间都保持洗乱后的相对顺序，不再消耗随机数。
	internal override bool ModifyShuffleOrder(HextechEnemyHexContext context, Player player, List<CardModel> cards, bool isInitialShuffle)
	{
		if (isInitialShuffle || player.GetRelic<RecycleBinRune>() != null)
		{
			return false;
		}

		return MoveStatusCardsToTop(cards);
	}

	/// <summary>把状态牌稳定地挪到列表开头（牌堆顶）；顺序有变化时返回 true。</summary>
	internal static bool MoveStatusCardsToTop(List<CardModel> cards)
	{
		List<CardModel> statuses = cards.Where(static card => card.Type == CardType.Status).ToList();
		if (statuses.Count == 0 || statuses.Count == cards.Count)
		{
			return false;
		}

		List<CardModel> others = cards.Where(static card => card.Type != CardType.Status).ToList();
		bool alreadyOnTop = true;
		for (int i = 0; i < statuses.Count; i++)
		{
			if (!ReferenceEquals(cards[i], statuses[i]))
			{
				alreadyOnTop = false;
				break;
			}
		}

		if (alreadyOnTop)
		{
			return false;
		}

		cards.Clear();
		cards.AddRange(statuses);
		cards.AddRange(others);
		return true;
	}
}
