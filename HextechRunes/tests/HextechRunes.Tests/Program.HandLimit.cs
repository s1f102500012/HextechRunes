using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace HextechRunes.Tests;

internal static partial class Program
{
	// 潦草急就的手牌上限 getter 补丁必须到达别的模组先转译过的读取方（BaseLib 转译了抽牌与加牌状态机）。
	// 对照组复现问题：读取方先被转译、getter 后打补丁，读取方仍看到内联的 10。
	[HextechTest]
	private static void HandLimitGetterPatchReachesReadersPatchedEarlier()
	{
		Harmony otherMod = new("hextech.tests.hand-limit.other-mod");
		Harmony hextech = new("hextech.tests.hand-limit.hextech");
		HarmonyMethod passThrough = new(typeof(Program), nameof(HandLimitPassThroughTranspiler));
		HarmonyMethod subtractTwo = new(typeof(Program), nameof(HandLimitSubtractTwoPostfix));
		try
		{
			otherMod.Patch(AccessTools.Method(typeof(HandLimitControlReader), nameof(HandLimitControlReader.Read)), transpiler: passThrough);
			hextech.Patch(AccessTools.PropertyGetter(typeof(HandLimitControlPile), nameof(HandLimitControlPile.MaxCardsInHand)), postfix: subtractTwo);
			Equal(10, HandLimitControlReader.Read(), "control: a reader compiled before the getter patch keeps the inlined limit");

			MethodInfo getter = AccessTools.PropertyGetter(typeof(HandLimitStandInPile), nameof(HandLimitStandInPile.MaxCardsInHand));
			otherMod.Patch(AccessTools.Method(typeof(HandLimitStandInReader), nameof(HandLimitStandInReader.Read)), transpiler: passThrough);
			HextechCombatHooks.PatchGetterAndRecompileReaders(hextech, getter, subtractTwo);
			Equal(8, HandLimitStandInReader.Read(), "a reader patched before the getter sees the reduced limit");
			SequenceEqual(
				[ AccessTools.Method(typeof(HandLimitStandInReader), nameof(HandLimitStandInReader.Read)) ],
				HextechCombatHooks.FindMethodsCalling(getter),
				"reader scan finds the only method that calls the getter");

			IReadOnlyList<MethodInfo> vanillaReaders = HextechCombatHooks.FindMethodsCalling(
				AccessTools.PropertyGetter(typeof(CardPile), nameof(CardPile.MaxCardsInHand)));
			Expect(vanillaReaders.Any(static method => method.DeclaringType?.DeclaringType == typeof(CardPileCmd)),
				"reader scan finds the vanilla draw and add state machines");
		}
		finally
		{
			otherMod.UnpatchAll(otherMod.Id);
			hextech.UnpatchAll(hextech.Id);
		}
	}

	private static IEnumerable<CodeInstruction> HandLimitPassThroughTranspiler(IEnumerable<CodeInstruction> instructions)
	{
		return instructions;
	}

	private static void HandLimitSubtractTwoPostfix(ref int __result)
	{
		__result -= 2;
	}

	private static class HandLimitControlPile
	{
		public static int MaxCardsInHand => 10;
	}

	private static class HandLimitControlReader
	{
		public static int Read()
		{
			return HandLimitControlPile.MaxCardsInHand;
		}
	}

	private static class HandLimitStandInPile
	{
		public static int MaxCardsInHand => 10;
	}

	private static class HandLimitStandInReader
	{
		public static int Read()
		{
			return HandLimitStandInPile.MaxCardsInHand;
		}
	}
}
