namespace HextechRunes;

/// <summary>
/// 任务：艾卡西亚的陷落。累计用格挡挡下足够的敌人伤害即完成任务；完成后格挡敌人的攻击时，对攻击者造成数倍于格挡量的伤害。
/// 奖励的触发条件同原版倒映（只认攻击，反击伤害本身不算攻击），不会与敌人的反伤互相触发。任务进度与完成状态随本局保存。
/// </summary>
public sealed class IcathiasFallQuestRune : HextechRelicBase
{
	private int _damageBlocked;
	private bool _questCompleted;

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new DynamicVar("BlockNeeded", 120m),
		new DynamicVar("DamageMultiplier", 3m)
	];

	protected override IEnumerable<IHoverTip> ExtraHoverTips => IsCanonical || Owner == null
		? []
		: [HextechQuestHoverTip.Create(_questCompleted, _damageBlocked, DynamicVars["BlockNeeded"].IntValue)];

	[SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
	public int SavedQuestProgress
	{
		get => _damageBlocked;
		set
		{
			_damageBlocked = Math.Max(0, value);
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

	public override int DisplayAmount => _damageBlocked;

	public override Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
	{
		if (target != Owner.Creature
			|| target.IsDead
			|| dealer?.Side != CombatSide.Enemy
			|| result.BlockedDamage <= 0)
		{
			return Task.CompletedTask;
		}

		if (_questCompleted)
		{
			return props.IsPoweredAttack() && dealer.IsAlive
				? ReflectDamage(choiceContext, dealer, result.BlockedDamage)
				: Task.CompletedTask;
		}

		int goal = DynamicVars["BlockNeeded"].IntValue;
		SavedQuestProgress = Math.Min(goal, _damageBlocked + result.BlockedDamage);
		if (_damageBlocked >= goal)
		{
			SavedQuestCompleted = true;
			Flash();
			HextechQuestNotice.ShowCompleted(this, "hextechQuestIcathiasFall.wav", -10.5f);
		}

		return Task.CompletedTask;
	}

	private Task ReflectDamage(PlayerChoiceContext choiceContext, Creature attacker, int blocked)
	{
		Flash([attacker]);
		return HextechGameApiCompat.Damage(
			choiceContext,
			attacker,
			blocked * DynamicVars["DamageMultiplier"].BaseValue,
			ValueProp.Unpowered,
			Owner.Creature,
			null);
	}
}
