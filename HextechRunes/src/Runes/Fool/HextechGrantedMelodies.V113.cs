#if STS2_113_OR_NEWER
using System.Numerics;

namespace HextechRunes;

/// <summary>
/// 开嗓"直接拥有旋律"的查询，以及让原版旋律判定认得这些旋律的补丁。
/// 原版旋律从战斗历史里找本回合带该音节的出牌（0.114.0 起看已开始打出的）。
/// 0.114.0 的入口是 <c>MelodyCmd.PlayedThisTurn</c>（<c>PlayedWah/Cho/KiThisTurn</c>、<c>MelodiesThisTurn</c> 与愚者战斗界面都经它）；
/// 0.115.0 起改为“持有、可整体失去”的口径，<c>HasMelody</c>、<c>MelodyCount</c>、<c>AllMelodiesCompletion(Player)</c>
/// 都经私有的 <c>Walk(player, null)</c>，失去全部旋律（<c>MelodyCmd.LoseAll</c>）后开嗓给的旋律也随之失去。补丁见分部文件。
/// 直接拥有的旋律没有出牌记录，按出牌历史计数的"获得旋律时"（曲中意、失落鲁特琴、暴力和弦、歌之道）不会触发，开嗓也不补结算；
/// "完成全部旋律"（指挥棒、摇篮曲）则在开嗓回合视为已完成一次（0.115.0 另补 <c>AllMelodiesCompletion(CardPlay)</c>）。
/// 状态全部记在持有者的遗物实例上，本类只汇总查询，没有静态可变字段。
/// </summary>
internal static partial class HextechGrantedMelodies
{
	internal static readonly CardTag[] MelodyTags = [CardTag.Wah, CardTag.Cho, CardTag.Ki];

	// 界面刷新也会走到这里：只读遗物字段与回合号，不推进随机、不改状态。
	// 开嗓一次拥有全部三种旋律，不分音节。
	internal static bool IsGrantedThisTurn(Player player)
	{
		foreach (RelicModel relic in player.Relics)
		{
			if (relic is OpeningNoteRune openingNote && openingNote.GrantsMelodyThisTurn())
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// 持有者此刻拥有的旋律音节，按 <see cref="MelodyTags"/> 的下标编成位掩码（含开嗓直接拥有的）。
	/// 符文按音节记“本回合已奖励 / 上次看到”时用整数掩码，值类型随模型浅拷贝即可，不必深拷贝集合。
	/// </summary>
	internal static int HeldMelodyMask(Player player)
	{
		int mask = 0;
		for (int i = 0; i < MelodyTags.Length; i++)
		{
			if (HextechMelodyCompat.HasMelody(player, MelodyTags[i]))
			{
				mask |= 1 << i;
			}
		}

		return mask;
	}

	/// <summary>位掩码里的音节种类数。</summary>
	internal static int MelodyMaskCount(int mask)
	{
		return BitOperations.PopCount((uint)mask);
	}

	// 只在持有者自己阵营的回合里算"本回合"，与原版历史条目按回合与阵营比对一致（敌方回合不拥有旋律）。
	internal static bool IsOwnersSideTurn(Player owner)
	{
		Creature? creature = owner.Creature;
		return creature?.CombatState != null
			&& creature.CombatState.CurrentSide == creature.Side
			&& owner.PlayerCombatState != null;
	}
}
#endif
