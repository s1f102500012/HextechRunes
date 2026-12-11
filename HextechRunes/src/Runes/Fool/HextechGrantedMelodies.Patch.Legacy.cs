#if STS2_113_OR_NEWER && !STS2_115_OR_NEWER
namespace HextechRunes;

// 0.114.0：原版旋律判定都经 MelodyCmd.PlayedThisTurn。0.115.0 改名并改口径，见 HextechGrantedMelodies.Patch.V115.cs。
internal static partial class HextechGrantedMelodies
{
	// 目标方法体（闭包 + LINQ + 带插值的抛出）远超 JIT 内联阈值，调用方不会把它内联掉而绕过补丁。
	// 原版对非旋律标签先抛异常，后缀不会对非法标签执行。
	[HarmonyPatch(typeof(MelodyCmd), nameof(MelodyCmd.PlayedThisTurn))]
	[HextechPatch("fool.granted-melodies", "直接拥有旋律", Rune = typeof(OpeningNoteRune))]
	private static class PlayedThisTurnPatch
	{
		[HarmonyPostfix]
		private static void Postfix(Player player, ref bool __result)
		{
			if (!__result && IsGrantedThisTurn(player))
			{
				__result = true;
			}
		}
	}
}
#endif
