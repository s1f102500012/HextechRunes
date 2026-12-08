using MegaCrit.Sts2.Core.MonsterMoves.Intents;

namespace HextechRunes;

/// <summary>
/// 升级：机甲骑士：敌人的下一次行动含攻击时，补一个“把灼伤加入玩家弃牌堆”的意图，行动结束后执行。
/// 补意图与执行沿用怪物升级的公共流程（HextechCombatHooks.MonsterUpgrades）。
/// </summary>
internal sealed class MechaKnightEnemyHex : HextechEnemyHexEffect
{
	/// <summary>每次补的灼伤张数，不分档。</summary>
	internal const int BurnCount = 1;

	internal override MonsterHexKind Kind => MonsterHexKind.MechaKnight;
}

internal sealed class MechaKnightBurnIntent(Creature source, int count) : StatusIntent(count)
{
	internal Creature Source => source;
}
