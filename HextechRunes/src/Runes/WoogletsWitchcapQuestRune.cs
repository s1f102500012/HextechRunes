using MegaCrit.Sts2.Core.Entities.Relics;

namespace HextechRunes;

/// <summary>
/// 任务：沃格勒特的巫师帽。单个回合内打出足够多的牌即完成任务，完成状态随本局保存；完成后每回合多获得能量、多抽牌。
/// 能量走最大能量、抽牌走回合开始的抽牌数，所以奖励从完成后的下一个回合开始生效。
/// </summary>
public sealed class WoogletsWitchcapQuestRune : TurnScopedRelicBase
{
	private int _cardsPlayedThisTurn;
	private bool _questCompleted;

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new DynamicVar("CardsNeeded", 12m),
		new EnergyVar(3),
		new CardsVar(3)
	];

	protected override IEnumerable<IHoverTip> ExtraHoverTips => IsCanonical || Owner == null
		? []
		: [HextechQuestHoverTip.Create(_questCompleted, _cardsPlayedThisTurn, DynamicVars["CardsNeeded"].IntValue)];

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

	public override int DisplayAmount => _cardsPlayedThisTurn;

	public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		// 计数口径同“点亮他们！”：持有者每打出一次计 1，含重放与自动打出。
		if (_questCompleted || !IsOwnedCard(cardPlay.Card))
		{
			return Task.CompletedTask;
		}

		EnsureTurnScopedStateCurrent();
		_cardsPlayedThisTurn++;
		int cardsLeft = DynamicVars["CardsNeeded"].IntValue - _cardsPlayedThisTurn;
		// 只差一张时发光，同原版计数类遗物。
		Status = cardsLeft == 1 ? RelicStatus.Active : RelicStatus.Normal;
		if (cardsLeft > 0)
		{
			InvokeDisplayAmountChanged();
			return Task.CompletedTask;
		}

		SavedQuestCompleted = true;
		Flash();
		HextechQuestNotice.ShowCompleted(this, "hextechQuestWoogletsWitchcap.wav", 1.5f);
		return Task.CompletedTask;
	}

	public override decimal ModifyMaxEnergy(Player player, decimal amount)
	{
		return _questCompleted && player == Owner ? amount + DynamicVars.Energy.BaseValue : amount;
	}

	public override decimal ModifyHandDraw(Player player, decimal count)
	{
		return _questCompleted && player == Owner ? count + DynamicVars.Cards.BaseValue : count;
	}

	protected override void ResetTurnScopedState()
	{
		_cardsPlayedThisTurn = 0;
		Status = RelicStatus.Normal;
		InvokeDisplayAmountChanged();
	}
}
