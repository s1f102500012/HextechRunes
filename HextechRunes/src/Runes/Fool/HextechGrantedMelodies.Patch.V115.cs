#if STS2_115_OR_NEWER
namespace HextechRunes;

// 0.115.0：HasMelody、MelodyCount、AllMelodiesCompletion(Player) 都经私有的 MelodyCmd.Walk(player, stopAt: null)，
// 它按本回合的出牌开始记录累计持有的音节、遇到 MelodiesLostEntry（MelodyCmd.LoseAll）清空并计一次重置。
// 开嗓直接拥有的旋律视为回合开始时就持有：只在本回合还没有重置过时并入；失去全部旋律后不再并入。
// stopAt 不为空的 IsFirstPlayOfMelody 判断“这张牌是否让持有者获得旋律”，不并入直接拥有的旋律，
// 与旧版本 IsFirstPlayThisTurn（本就不经 PlayedThisTurn）一致。
// AllMelodiesCompletion(CardPlay)（指挥棒、摇篮曲判“完成全部旋律”）也走 stopAt 不为空的 Walk，单独补一个后缀，见下。
internal static partial class HextechGrantedMelodies
{
	// MelodyWalk 是原版私有的 readonly record struct(Held, Resets, ReachedPlay)；Held 是 Walk 新建的 HashSet，
	// 后缀拿到的是装箱副本，但 Held 引用同一个集合，直接并入即可改到原版返回值。
	private static readonly Type? MelodyWalkType = AccessTools.Inner(typeof(MelodyCmd), "MelodyWalk");
	private static readonly PropertyInfo? MelodyWalkHeldProperty = MelodyWalkType == null ? null : AccessTools.Property(MelodyWalkType, "Held");
	private static readonly PropertyInfo? MelodyWalkResetsProperty = MelodyWalkType == null ? null : AccessTools.Property(MelodyWalkType, "Resets");
	private static readonly MethodInfo? MelodyWalkMethod = AccessTools.Method(typeof(MelodyCmd), "Walk", [typeof(Player), typeof(CardPlay)]);

	// Walk 带 foreach（异常处理块）和闭包，JIT 不会把它内联进 HasMelody / MelodyCount 而绕过补丁。
	[HarmonyPatch(typeof(MelodyCmd), "Walk", typeof(Player), typeof(CardPlay))]
	[HextechPatch("fool.granted-melodies", "直接拥有旋律", Rune = typeof(OpeningNoteRune))]
	private static class MelodyWalkPatch
	{
		[HarmonyPostfix]
		private static void Postfix(Player player, CardPlay? stopAt, object __result)
		{
			if (stopAt != null
				|| MelodyWalkHeldProperty?.GetValue(__result) is not HashSet<CardTag> held
				|| MelodyWalkResetsProperty?.GetValue(__result) is not int resets
				|| resets != 0
				|| held.Count == MelodyTags.Length
				|| !IsGrantedThisTurn(player))
			{
				return;
			}

			held.UnionWith(MelodyTags);
		}
	}

	// 0.114.0 的指挥棒（MelodiesThisTurn >= 3）、摇篮曲（PlayedWah/Cho/KiThisTurn）都经 PlayedThisTurn，开嗓回合被上面的补丁并入，
	// 于是第一张出牌结算完就算“完成全部旋律”，每回合一次。0.115.0 两者改用 AllMelodiesCompletion(CardPlay) 返回的完成序号
	// （= 这张牌开始时本回合已重置的次数）去重，走的是 stopAt 不为空的 Walk，不经并入。
	// 这里恢复旧口径：开嗓生效、且到这张牌开始时本回合还没有失去过全部旋律时，没凑齐的也视为第 0 次完成。
	// 真打满三种时原版本来就返回 0，同一个序号，指挥棒与摇篮曲按原版集合去重，不会再给一次；失去全部后重新凑齐是第 1 次，照原版另算。
	// 摇篮曲 AfterApplied 经 AllMelodiesCompletion(Player)（stopAt 为空，被上面并入）预记第 0 次为已付，
	// 与 0.114.0 开嗓回合 AfterApplied 直接置 ProccdThisTurn 一致：开嗓回合才施加的摇篮曲当回合不给格挡。
	// 方法体 124 字节 IL（超过 JIT 默认内联上限），调用方不会把它内联掉而绕过补丁。
	[HarmonyPatch(typeof(MelodyCmd), nameof(MelodyCmd.AllMelodiesCompletion), typeof(CardPlay))]
	[HextechPatch("fool.granted-melodies.completion", "直接拥有旋律：完成全部旋律", Rune = typeof(OpeningNoteRune))]
	private static class AllMelodiesCompletionPatch
	{
		[HarmonyPostfix]
		private static void Postfix(CardPlay cardPlay, ref int? __result)
		{
			if (__result != null
				|| !IsGrantedThisTurn(cardPlay.Player)
				|| MelodyWalkMethod?.Invoke(null, [cardPlay.Player, cardPlay]) is not { } walk
				|| MelodyWalkResetsProperty?.GetValue(walk) is not int resets
				|| resets != 0)
			{
				return;
			}

			__result = 0;
		}
	}
}
#endif
