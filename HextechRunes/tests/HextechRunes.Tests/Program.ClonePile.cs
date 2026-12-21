using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Cards;

namespace HextechRunes.Tests;

internal static partial class Program
{
	[HextechTest]
	private static void ClonedPileAddFinishesOnceWithoutGeneratingCards()
	{
		ulong? previous = LocalContext.NetId;
		try
		{
			Player owner = CreateOrdinalTestPlayer(1);
			LocalContext.NetId = owner.NetId;
			PlayerCombatState state = (PlayerCombatState)RuntimeHelpers.GetUninitializedObject(typeof(PlayerCombatState));
			SetAutoProperty(owner, nameof(Player.PlayerCombatState), state);
			CardPile[] piles = [new(PileType.Discard), new(PileType.Draw), new(PileType.Hand)];
			AccessTools.Field(typeof(PlayerCombatState), "_piles").SetValue(state, piles);
			int history = CombatManager.Instance.History.Entries.Count();
			foreach (CardPile pile in piles)
			{
				int notifications = 0;
				pile.CardAddFinished += () => notifications++;
				DemonForm copy = CreateMutableTestModel<DemonForm>();
				copy.Owner = owner;
				pile.AddInternal(copy);
				CardPileAddResult result = new() { success = true, cardAdded = copy, targetPile = pile.Type };
				HextechRelicBase.NotifyClonedPileAdd(result);
				int expected = pile.Type == PileType.Hand ? 0 : 1;
				Equal(expected, notifications, "one completion only for a new draw/discard clone");
				HextechRelicBase.NotifyClonedPileAdd(result with { success = false });
				HextechRelicBase.NotifyClonedPileAdd(result with { oldPile = piles[2] });
				HextechRelicBase.NotifyClonedPileAdd(result with { targetPile = PileType.Hand });
				HextechRelicBase.NotifyClonedPileAdd(result with { targetPile = pile.Type == PileType.Draw ? PileType.Discard : PileType.Draw });
				LocalContext.NetId = 2;
				HextechRelicBase.NotifyClonedPileAdd(result);
				LocalContext.NetId = owner.NetId;
				Equal(expected, notifications, "failed, animated, redirected and remote adds stay silent");
				Equal(1, pile.Cards.Count, "notification does not add another copy");
			}
			Equal(history, CombatManager.Instance.History.Entries.Count(), "no generation history");
		}
		finally
		{
			LocalContext.NetId = previous;
		}
	}

	[HextechTest]
	private static void CloneHooksKeepDirectPileAdds()
	{
		foreach (MethodInfo hook in new[]
		{
			AccessTools.Method(typeof(VampireCrawlerRune), nameof(VampireCrawlerRune.AfterCardPlayed)),
			AccessTools.Method(typeof(EchoRune), nameof(EchoRune.AfterCardGeneratedForCombat))
		})
		{
			MethodInfo[] calls = PatchProcessor.GetOriginalInstructions(GetAsyncStateMachineMoveNext(hook))
				.Select(instruction => instruction.operand).OfType<MethodInfo>().ToArray();
			Equal(1, calls.Count(m => m.DeclaringType == typeof(CardPileCmd) && m.Name == nameof(CardPileCmd.Add)), hook.Name);
			Equal(1, calls.Count(m => m.Name == nameof(HextechRelicBase.NotifyClonedPileAdd)), hook.Name);
			Expect(!calls.Any(m => m.DeclaringType == typeof(HextechCardGeneration)
				|| m.Name.StartsWith("AddGenerated", StringComparison.Ordinal)
				|| m.Name == nameof(CardCmd.PreviewCardPileAdd)), "no generation or second animation");
		}
	}
}
