using MegaCrit.Sts2.Core.Entities.Relics;

namespace HextechRunes;

/// <summary>
/// 任务：三圣宝。单个回合内攻击牌、技能牌、能力牌各打出足够张数即完成；完成后每回合三种牌各自的首张会被重放。
/// 完成那一刻三种牌本回合都已打过，所以奖励从下一个回合开始；进度只在本回合内有效，只保存完成状态。
/// </summary>
public sealed class ThreeSacredTreasuresQuestRune : TurnScopedRelicBase
{
	private static readonly CardType[] TreasureTypes = [CardType.Attack, CardType.Skill, CardType.Power];

	private int[] _playedThisTurn = new int[TreasureTypes.Length];
	private bool[] _replayedThisTurn = new bool[TreasureTypes.Length];
	private bool _questCompleted;

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new DynamicVar("CardsNeeded", 2m),
		new DynamicVar("Replays", 1m)
	];

	protected override IEnumerable<IHoverTip> ExtraHoverTips => IsCanonical || Owner == null
		? []
		: [HextechQuestHoverTip.CreateCardTypes(_questCompleted, CountedPlays(0), CountedPlays(1), CountedPlays(2), CardsNeeded)];

	[SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
	public bool SavedQuestCompleted
	{
		get => _questCompleted;
		set
		{
			_questCompleted = value;
			InvokeDisplayAmountChanged();
		}
	}

	public override bool ShowCounter => !_questCompleted && IsInLiveCombat;

	public override int DisplayAmount => CountedPlays(0) + CountedPlays(1) + CountedPlays(2);

	private int CardsNeeded => DynamicVars["CardsNeeded"].IntValue;

	public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		// 计数口径同巫师帽：持有者每打出一次计 1，含重放与自动打出。
		if (_questCompleted || GetTreasureIndex(cardPlay.Card) is not int index)
		{
			return Task.CompletedTask;
		}

		EnsureTurnScopedStateCurrent();
		_playedThisTurn[index]++;
		int cardsLeft = CardsNeeded * TreasureTypes.Length - DisplayAmount;
		Status = cardsLeft == 1 ? RelicStatus.Active : RelicStatus.Normal;
		if (cardsLeft > 0)
		{
			InvokeDisplayAmountChanged();
			return Task.CompletedTask;
		}

		Array.Fill(_replayedThisTurn, true);
		SavedQuestCompleted = true;
		Flash();
		HextechQuestNotice.ShowCompleted(this);
		return Task.CompletedTask;
	}

	public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
	{
		if (!_questCompleted || GetTreasureIndex(card) is not int index)
		{
			return playCount;
		}

		EnsureTurnScopedStateCurrent();
		return HasTurnProcTriggered(_replayedThisTurn[index]) ? playCount : playCount + DynamicVars["Replays"].IntValue;
	}

	public override Task AfterModifyingCardPlayCount(CardModel card)
	{
		if (_questCompleted && GetTreasureIndex(card) is int index)
		{
			EnsureTurnScopedStateCurrent();
			if (TryConsumeTurnProc(ref _replayedThisTurn[index]))
			{
				Flash();
			}
		}

		return Task.CompletedTask;
	}

	// 模型克隆是浅拷贝，数组要各自一份，否则各玩家的实例会共用计数。
	protected override void AfterCloned()
	{
		base.AfterCloned();
		_playedThisTurn = [.. _playedThisTurn];
		_replayedThisTurn = [.. _replayedThisTurn];
	}

	protected override void ResetTurnScopedState()
	{
		Array.Clear(_playedThisTurn);
		Array.Clear(_replayedThisTurn);
		Status = RelicStatus.Normal;
		InvokeDisplayAmountChanged();
	}

	private int CountedPlays(int index) => Math.Min(CardsNeeded, _playedThisTurn[index]);

	private int? GetTreasureIndex(CardModel? card)
	{
		int index = card?.Owner == Owner ? Array.IndexOf(TreasureTypes, card.Type) : -1;
		return index >= 0 ? index : null;
	}
}
