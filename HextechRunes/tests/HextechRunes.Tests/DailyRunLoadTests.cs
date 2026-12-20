#if STS2_115_OR_NEWER
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.DailyRun;

namespace HextechRunes.Tests;

internal static partial class Program
{
	[HextechTest]
	private static void DailyRunLoadBoundsModifierDisplayBySceneSlots()
	{
		var target = AccessTools.Method(typeof(NDailyRunLoadScreen), "InitializeDisplay");
		var original = PatchProcessor.GetOriginalInstructions(target);
		var patched = HextechDailyRunLoadPatch.Transpiler(original).ToList();
		var slots = AccessTools.Field(typeof(NDailyRunLoadScreen), "_modifierContainers");
		var min = AccessTools.Method(typeof(Math), nameof(Math.Min), [typeof(int), typeof(int)]);
		int index = patched.FindIndex(i => i.Calls(min));
		Expect(patched.Count == original.Count + 4 && index >= 3
			&& patched[index - 3].opcode == OpCodes.Ldarg_0
			&& patched[index - 2].LoadsField(slots)
			&& patched[index - 1].Calls(AccessTools.PropertyGetter(slots.FieldType, "Count"))
			&& (patched[index + 1].opcode == OpCodes.Blt_S || patched[index + 1].opcode == OpCodes.Blt),
			"Daily load must cap the modifier loop by scene slots before indexing a fourth modifier");
	}
}
#endif
