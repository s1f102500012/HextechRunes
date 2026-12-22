using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace HextechRunes.Tests;

internal static partial class Program
{
	[HextechTest]
	private static void GrowthAndKeywordsSurviveVanillaCardPackets()
	{
		using IDisposable models = InjectMissingModels(typeof(IronWave));
		Harmony harmony = new("HextechRunes.Tests.CardStatePackets");
		try
		{
			// 与本体按相同顺序安装卡牌存读后缀。按原版目标筛选，不依赖附加状态是否共用一个补丁类。
			foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(ModEntry).Assembly))
			{
				if (!type.IsDefined(typeof(HarmonyPatch)) ||
					!type.GetMethods(PatchMemberFlags).Any(static method => method.IsDefined(typeof(HarmonyPostfix))))
				{
					continue;
				}

				HarmonyMethod target = HarmonyMethod.Merge(HarmonyMethodExtensions.GetFromType(type));
				if (target.declaringType == typeof(CardModel)
					&& target.methodName is nameof(CardModel.ToSerializable) or nameof(CardModel.FromSerializable))
				{
					harmony.CreateClassProcessor(type).Patch();
				}
			}

			RunState run = (RunState)RuntimeHelpers.GetUninitializedObject(typeof(RunState));
			AccessTools.Field(typeof(RunState), "_allCards").SetValue(run, new List<CardModel>());
			Player owner = CreateOrdinalTestPlayer(1);
			AccessTools.Field(typeof(Player), "_runState").SetValue(owner, run);
			SetAutoProperty(owner, nameof(Player.Deck), new CardPile(PileType.Deck));
			CardModel card = run.CreateCard<IronWave>(owner);
			decimal damage = card.DynamicVars.Damage.BaseValue;
			decimal block = card.DynamicVars.Block.BaseValue;
			HextechSelfUpgradeCardStore.AddDamageOnPlay(card, 2);
			HextechSelfUpgradeCardStore.AddBlockOnPlay(card, 3);
			KeywordPersistenceTracker[] trackers =
			[
				KeywordPersistenceTrackers.ThoughtOverwrite,
				KeywordPersistenceTrackers.CurtainCall,
				KeywordPersistenceTrackers.CosplayInnate,
				KeywordPersistenceTrackers.CorruptedBranchInnate,
				KeywordPersistenceTrackers.UndyingEthereal
			];
			foreach (KeywordPersistenceTracker tracker in trackers)
			{
				tracker.Restore(card);
			}

			(string Name, int Value)[] expected =
			[
				(HextechSelfUpgradeCardStore.DamageBonusSavedPropertyName, 2),
				(HextechSelfUpgradeCardStore.BlockBonusSavedPropertyName, 3),
				.. trackers.Select(static tracker => (tracker.MarkerSavedPropertyName, 1))
			];
			for (int round = 1; round <= 2; round++)
			{
				SerializableCard packet = VanillaWire.PacketRoundTrip(card.ToSerializable());
				SequenceEqual(expected, packet.Props?.ints?.Select(static p => (p.name, p.value)) ?? [],
					$"round {round} preserves growth and keyword marker order");
				card = run.LoadCard(packet, owner);
				Equal(damage + 2, card.DynamicVars.Damage.BaseValue, $"round {round} damage");
				Equal(block + 3, card.DynamicVars.Block.BaseValue, $"round {round} block");
				foreach (KeywordPersistenceTracker tracker in trackers)
				{
					// 多个来源可能赋予相同关键词，必须逐个确认追踪标记。
					Expect(tracker.IsTracked(card) && card.Keywords.Contains(tracker.Keyword),
						$"round {round} restores {tracker.MarkerSavedPropertyName} and {tracker.Keyword}");
				}
			}
		}
		finally
		{
			harmony.UnpatchAll(harmony.Id);
		}
	}
}
