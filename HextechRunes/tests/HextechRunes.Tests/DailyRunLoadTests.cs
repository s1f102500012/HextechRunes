#if STS2_115_OR_NEWER
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.DailyRun;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace HextechRunes.Tests;

internal static partial class Program
{
	[HextechTest]
	private static void DailyRunLoadBoundsModifierDisplayBySceneSlots()
	{
		var target = AccessTools.Method(typeof(NDailyRunLoadScreen), "InitializeDisplay");
		var original = PatchProcessor.GetOriginalInstructions(target, out ILGenerator generator);
		var patched = HextechDailyRunLoadPatch.Transpiler(original, generator).ToList();
		var getter = AccessTools.PropertyGetter(typeof(SerializableRun), nameof(SerializableRun.Modifiers));
		var filter = AccessTools.Method(typeof(HextechDailyRunLoadPatch), nameof(HextechDailyRunLoadPatch.DisplayModifiers));
		var reads = Enumerable.Range(0, patched.Count).Where(i => patched[i].Calls(getter)).ToArray();
		Expect(reads.Length == 2 && reads.All(i => patched[i + 1].opcode == OpCodes.Ldloca && patched[i + 2].Calls(filter))
			&& patched[reads[0] + 1].operand == patched[reads[1] + 1].operand,
			"Both modifier reads must share one display list");
		var slots = AccessTools.Field(typeof(NDailyRunLoadScreen), "_modifierContainers");
		var min = AccessTools.Method(typeof(Math), nameof(Math.Min), [typeof(int), typeof(int)]);
		int index = patched.FindIndex(i => i.Calls(min));
		Expect(index >= 3
			&& patched[index - 3].opcode == OpCodes.Ldarg_0
			&& patched[index - 2].LoadsField(slots)
			&& patched[index - 1].Calls(AccessTools.PropertyGetter(slots.FieldType, "Count"))
			&& (patched[index + 1].opcode == OpCodes.Blt_S || patched[index + 1].opcode == OpCodes.Blt),
			"Daily load must cap the modifier loop by scene slots before indexing a fourth modifier");
	}

	[HextechTest]
	private static void DailyRunLoadFiltersOnlyMayhemWithoutChangingSave()
	{
		SerializableModifier[] visible =
		[
			new() { Id = new ModelId("MODIFIER", "VINTAGE") },
			new() { Id = ModelDb.GetId(typeof(HextechGoldRunModifier)) },
			new() { Id = new ModelId("MODIFIER", "OTHER_MOD") }
		];
		for (int position = -1; position <= visible.Length; position++)
		{
			var saved = visible.ToList();
			if (position >= 0)
			{
				saved.Insert(position, new SerializableModifier { Id = new ModelId("MODIFIER", "HEXTECH_MAYHEM_MODIFIER") });
			}

			var before = saved.ToArray();
			List<SerializableModifier>? cache = null;
			var display = HextechDailyRunLoadPatch.DisplayModifiers(saved, ref cache);
			Expect(display.SequenceEqual(visible), $"Keep all visible modifiers in order at position {position}");
			Expect(saved.SequenceEqual(before), "Lobby modifiers must remain intact");
			Expect(ReferenceEquals(display, HextechDailyRunLoadPatch.DisplayModifiers(saved, ref cache)),
				"Reuse the display list for the entire loop");
		}
	}
}
#endif
