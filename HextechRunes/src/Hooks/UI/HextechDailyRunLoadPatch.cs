#if STS2_115_OR_NEWER
using System.Reflection.Emit;
using MegaCrit.Sts2.Core.Nodes.Screens.DailyRun;
using MegaCrit.Sts2.Core.Saves;

namespace HextechRunes;

[HextechPatch("ui.daily-run-load", "多人每日挑战读档词条显示")]
[HarmonyPatch(typeof(NDailyRunLoadScreen), "InitializeDisplay")]
internal static class HextechDailyRunLoadPatch
{
	// 缓存只属于本次 InitializeDisplay。循环取元素和取 Count 必须使用同一份显示列表。
	internal static List<SerializableModifier> DisplayModifiers(
		List<SerializableModifier> saved, ref List<SerializableModifier>? display)
	{
		if (display == null)
		{
			ModelId mayhem = ModelDb.GetId(typeof(HextechMayhemModifier));
			display = saved.FindAll(modifier => modifier.Id != mayhem);
		}

		return display;
	}

	[HarmonyTranspiler]
	internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
	{
		MethodInfo modifiers = AccessTools.PropertyGetter(typeof(SerializableRun), nameof(SerializableRun.Modifiers));
		MethodInfo count = AccessTools.PropertyGetter(typeof(List<SerializableModifier>), "Count");
		FieldInfo slots = AccessTools.Field(typeof(NDailyRunLoadScreen), "_modifierContainers");
		List<CodeInstruction> code = instructions.ToList();
		if (code.Count(i => i.Calls(modifiers)) != 2)
		{
			throw new InvalidOperationException("Unexpected daily run modifier reads");
		}

		var bounded = new CodeMatcher(code)
			.MatchEndForward(CodeMatch.Calls(modifiers), CodeMatch.Calls(count),
				new CodeMatch(i => i.opcode == OpCodes.Blt_S || i.opcode == OpCodes.Blt))
			.ThrowIfInvalid("Daily run modifier display loop not found")
			.Insert(
				new CodeInstruction(OpCodes.Ldarg_0),
				new CodeInstruction(OpCodes.Ldfld, slots),
				new CodeInstruction(OpCodes.Callvirt, AccessTools.PropertyGetter(slots.FieldType, "Count")),
				CodeInstruction.Call(typeof(Math), nameof(Math.Min), [typeof(int), typeof(int)]))
			.InstructionEnumeration();

		// 只替换界面看到的列表，不修改大厅持有的存档或其他模组的词条。
		LocalBuilder display = generator.DeclareLocal(typeof(List<SerializableModifier>));
		foreach (CodeInstruction instruction in bounded)
		{
			yield return instruction;
			if (instruction.Calls(modifiers))
			{
				yield return new CodeInstruction(OpCodes.Ldloca, display);
				yield return CodeInstruction.Call(typeof(HextechDailyRunLoadPatch), nameof(DisplayModifiers));
			}
		}
	}
}
#endif
