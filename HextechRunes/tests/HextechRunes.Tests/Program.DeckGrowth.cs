using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Runs;

namespace HextechRunes.Tests;

internal static partial class Program
{
	[HextechTest]
	private static void DeckGrowthSurvivesCloneAndReload()
	{
		using IDisposable models = InjectMissingModels(typeof(IronWave));
		Harmony harmony = new("HextechRunes.Tests.DeckGrowth");
		try
		{
			foreach (Type patch in typeof(HextechSelfUpgradeCardStore).GetNestedTypes(BindingFlags.NonPublic)
				.Where(type => type.IsDefined(typeof(HarmonyPatch))))
			{
				harmony.CreateClassProcessor(patch).Patch();
			}

			RunState run = (RunState)RuntimeHelpers.GetUninitializedObject(typeof(RunState));
			AccessTools.Field(typeof(RunState), "_allCards").SetValue(run, new List<CardModel>());
			Player owner = CreateOrdinalTestPlayer(1);
			AccessTools.Field(typeof(Player), "_runState").SetValue(owner, run);
			CardModel original = run.CreateCard<IronWave>(owner);
			decimal damage = original.DynamicVars.Damage.BaseValue;
			decimal block = original.DynamicVars.Block.BaseValue;
			Grow(original);
			Grow(original);
			CardModel copy = run.CloneCard(original);
			Check(copy, 2);
			Grow(copy);
			for (int i = 0; i < 2; i++)
			{
				original = run.LoadCard(original.ToSerializable(), owner);
				copy = run.LoadCard(copy.ToSerializable(), owner);
				Check(original, 2);
				Check(copy, 3);
			}

			copy.UpgradeInternal();
			copy.FinalizeUpgradeInternal();
#if STS2_114_OR_NEWER
			copy.DowngradeInternal(1);
#else
			copy.DowngradeInternal();
#endif
			Check(copy, 3);
			Check(run.LoadCard(copy.ToSerializable(), owner), 3);

			static void Grow(CardModel card)
			{
				HextechSelfUpgradeCardStore.AddDamageOnPlay(card, 1);
				HextechSelfUpgradeCardStore.AddBlockOnPlay(card, 1);
			}

			void Check(CardModel card, int amount)
			{
				Equal(damage + amount, card.DynamicVars.Damage.BaseValue, "independent damage bonus");
				Equal(block + amount, card.DynamicVars.Block.BaseValue, "independent block bonus");
			}
		}
		finally
		{
			harmony.UnpatchAll(harmony.Id);
		}
	}
}
