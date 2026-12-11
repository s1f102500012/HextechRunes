#if STS2_113_OR_NEWER
namespace HextechRunes;

/// <summary>
/// 愚者旋律查询在 0.113.0 / 0.114.0 与 0.115.0 之间的改名集中在这里，符文代码不写行内 #if。
/// 0.115.0 把旋律改成“持有、可整体失去”的口径：<c>MelodyCmd.MelodiesThisTurn</c> → <c>MelodyCount</c>，
/// <c>IsFirstPlayThisTurn</c> → <c>IsFirstPlayOfMelody</c>；新增 <c>LoseAll</c>（原版稳定节奏打出后失去全部旋律），
/// 失去后旋律数会回落，再次打出该音节的牌又算“第一次”。
/// </summary>
internal static class HextechMelodyCompat
{
	/// <summary>持有者当前拥有的旋律种类数（含开嗓直接拥有的，见 <see cref="HextechGrantedMelodies"/>）。</summary>
	internal static int MelodyCount(Player player)
	{
#if STS2_115_OR_NEWER
		return MelodyCmd.MelodyCount(player);
#else
		return MelodyCmd.MelodiesThisTurn(player);
#endif
	}

	/// <summary>持有者此刻是否拥有该音节的旋律（含开嗓直接拥有的）。0.115.0 起失去全部旋律后为假，旧版本本回合打出过即为真。</summary>
	internal static bool HasMelody(Player player, CardTag tag)
	{
#if STS2_115_OR_NEWER
		return MelodyCmd.HasMelody(player, tag);
#else
		return MelodyCmd.PlayedThisTurn(player, tag);
#endif
	}

	/// <summary>这次出牌是否让持有者获得了该音节的旋律（原版暴力和弦、歌之道等能力用的同一判定）。</summary>
	internal static bool IsFirstPlayOfMelody(CardPlay cardPlay, CardTag tag)
	{
#if STS2_115_OR_NEWER
		return MelodyCmd.IsFirstPlayOfMelody(cardPlay, tag);
#else
		return MelodyCmd.IsFirstPlayThisTurn(cardPlay, tag);
#endif
	}
}
#endif
