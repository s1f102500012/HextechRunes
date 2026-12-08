using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;

namespace HextechRunes;

/// <summary>
/// 升级：拳击构装体：敌人的下一次行动含格挡时，补一个“获得人工制品”的意图，行动结束后执行。
/// 补意图与执行沿用怪物升级的公共流程（HextechCombatHooks.MonsterUpgrades）。
/// </summary>
internal sealed class PunchConstructEnemyHex : HextechEnemyHexEffect
{
	/// <summary>每次补的人工制品层数，不分档。</summary>
	internal const int ArtifactStacks = 1;

	internal override MonsterHexKind Kind => MonsterHexKind.PunchConstruct;
}

internal sealed class PunchConstructArtifactIntent(Creature source, int stacks) : BuffIntent
{
	internal Creature Source => source;
	internal int Stacks => stacks;

	public override LocString GetIntentLabel(IEnumerable<Creature> targets, Creature owner)
	{
		LocString label = new("intents", "HEXTECH_ARTIFACT.label");
		label.Add("Amount", stacks);
		return label;
	}

	protected override LocString GetIntentDescription(IEnumerable<Creature> targets, Creature owner)
	{
		LocString description = new("intents", "HEXTECH_ARTIFACT.description");
		description.Add("Amount", stacks);
		return description;
	}
}
