using System.Reflection;
using MegaCrit.Sts2.Core.Models;

namespace HextechRunes.Tests;

internal static partial class Program
{
	// 溢流的 +1 视同加在基础费用上（常规阶段），规则型免费都在 Late 阶段定为 0，所以"免费"一定晚于溢流生效。
	[HextechTest]
	private static void RuleBasedFreeRunesZeroCostsInLatePhase()
	{
		const BindingFlags declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly;
		Type[] freeRunes =
		[
			typeof(CerberusRune),
			typeof(TrickLicenseRune),
			typeof(TriPrismRune),
			typeof(LubricantRune),
			typeof(SwordIntentRune),
			typeof(BlankCheckRune),
			typeof(BigKnifeRune)
		];
		foreach (Type rune in freeRunes)
		{
			Expect(rune.GetMethod(nameof(RelicModel.TryModifyEnergyCostInCombatLate), declared) != null
				&& rune.GetMethod(nameof(RelicModel.TryModifyEnergyCostInCombat), declared) == null,
				$"{rune.Name} makes cards free in the Late phase so Overflow cannot add a cost back");
		}

		Expect(typeof(OverflowRune).GetMethod(nameof(RelicModel.TryModifyEnergyCostInCombatLate), declared) == null,
			"Overflow's increase stays in the regular phase");
	}
}
