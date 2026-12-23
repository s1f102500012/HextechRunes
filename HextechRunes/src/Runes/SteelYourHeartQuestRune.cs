namespace HextechRunes;

/// <summary>
/// 任务：钢化你心。获得后最大生命值的实际增加量累计达到目标即完成（减少不倒扣），完成后提供最大生命值乘法系数。
/// 增加量在 <see cref="CreatureCmd.SetMaxHp"/> 的补丁里记账；完成时要再改一次最大生命值，
/// 所以只在一次生命变化整个结束之后结算（见 <see cref="TryComplete"/> 的调用点），不在变化途中重入。
/// </summary>
public sealed class SteelYourHeartQuestRune : HextechRelicBase, IHextechMaxHpScalingRune
{
	private int _baseMaxHp;
	private int _maxHpGained;
	private bool _questCompleted;

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new DynamicVar("MaxHpNeeded", 20m),
		new DynamicVar("Scale", 2m)
	];

	protected override IEnumerable<IHoverTip> ExtraHoverTips => IsCanonical || Owner == null
		? []
		: [HextechQuestHoverTip.Create(_questCompleted, _maxHpGained, DynamicVars["MaxHpNeeded"].IntValue)];

	[SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
	public int SavedBaseMaxHp
	{
		get => _baseMaxHp;
		set => _baseMaxHp = Math.Max(0, value);
	}

	public int BaseMaxHp
	{
		get => _baseMaxHp;
		set => _baseMaxHp = Math.Max(1, value);
	}

	[SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
	public int SavedQuestProgress
	{
		get => _maxHpGained;
		set
		{
			_maxHpGained = Math.Max(0, value);
			InvokeDisplayAmountChanged();
		}
	}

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

	public override bool ShowCounter => !IsCanonical && !_questCompleted;

	public override int DisplayAmount => _maxHpGained;

	public decimal MaxHpScale => _questCompleted ? DynamicVars["Scale"].BaseValue : 1m;

	public override Task AfterRoomEntered(AbstractRoom room)
	{
		HextechMaxHpScaling.EnsureScaledBaseInitialized(Owner);
		// 兜底：直接调用 SetMaxHp 的效果没有自己的结算点，进下一个房间时补上。
		return TryComplete(Owner);
	}

	/// <summary>给 SetMaxHp 的结果挂上记账：只累计实际增加量，不在这里完成任务。</summary>
	internal static Task<decimal> TrackGain(Creature creature, Task<decimal> setMaxHp)
	{
		return creature.Player?.GetRelic<SteelYourHeartQuestRune>() is { _questCompleted: false } rune
			? rune.TrackGainAfter(setMaxHp)
			: setMaxHp;
	}

	internal static Task TryCompleteAfter(Creature creature, Task maxHpChange)
	{
		return creature.Player?.GetRelic<SteelYourHeartQuestRune>() is { _questCompleted: false } rune
			? rune.TryCompleteAfter(maxHpChange)
			: maxHpChange;
	}

	/// <summary>一次最大生命值变化（含随后的回复）整个结束后调用；进度已满就完成任务并重算最大生命值。</summary>
	internal static async Task TryComplete(Player player)
	{
		if (player.GetRelic<SteelYourHeartQuestRune>() is not { _questCompleted: false } rune
			|| rune._maxHpGained < rune.DynamicVars["MaxHpNeeded"].IntValue
			|| player.Creature.IsDead)
		{
			return;
		}

		// 先按完成前的系数补齐基础值，再切到完成状态重算。
		HextechMaxHpScaling.EnsureScaledBaseInitialized(player, rune);
		rune.SavedQuestCompleted = true;
		rune.Flash();
		HextechQuestNotice.ShowCompleted(rune, "hextechQuestSteelYourHeart.wav", 1.5f);
		await HextechMaxHpScaling.ReapplyScale(player);
	}

	private async Task<decimal> TrackGainAfter(Task<decimal> setMaxHp)
	{
		decimal change = await setMaxHp;
		if (change > 0m && !_questCompleted)
		{
			SavedQuestProgress = Math.Min(DynamicVars["MaxHpNeeded"].IntValue, _maxHpGained + (int)change);
		}

		return change;
	}

	private async Task TryCompleteAfter(Task maxHpChange)
	{
		await maxHpChange;
		await TryComplete(Owner);
	}
}
