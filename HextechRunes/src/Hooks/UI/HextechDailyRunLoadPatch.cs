#if STS2_115_OR_NEWER
using System.Reflection.Emit;
using MegaCrit.Sts2.Core.Nodes.Screens.DailyRun;
using MegaCrit.Sts2.Core.Saves;

namespace HextechRunes;

[HextechPatch("ui.daily-run-load", "多人每日挑战读档词条显示")]
[HarmonyPatch(typeof(NDailyRunLoadScreen), "InitializeDisplay")]
internal static class HextechDailyRunLoadPatch
{
	// 原版用存档词条数索引场景槽位。海克斯状态追加在每日词条之后，
	// 只限制这个循环的上界，避免临时改写大厅和联机恢复共用的 Run。
	[HarmonyTranspiler]
	internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		MethodInfo modifiers = AccessTools.PropertyGetter(typeof(SerializableRun), nameof(SerializableRun.Modifiers));
		MethodInfo count = AccessTools.PropertyGetter(typeof(List<SerializableModifier>), "Count");
		FieldInfo slots = AccessTools.Field(typeof(NDailyRunLoadScreen), "_modifierContainers");
		return new CodeMatcher(instructions)
			.MatchEndForward(CodeMatch.Calls(modifiers), CodeMatch.Calls(count),
				new CodeMatch(i => i.opcode == OpCodes.Blt_S || i.opcode == OpCodes.Blt))
			.ThrowIfInvalid("Daily run modifier display loop not found")
			.Insert(
				new CodeInstruction(OpCodes.Ldarg_0),
				new CodeInstruction(OpCodes.Ldfld, slots),
				new CodeInstruction(OpCodes.Callvirt, AccessTools.PropertyGetter(slots.FieldType, "Count")),
				CodeInstruction.Call(typeof(Math), nameof(Math.Min), [typeof(int), typeof(int)]))
			.InstructionEnumeration();
	}
}
#endif
