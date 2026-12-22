using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HextechRunes.Tests;

internal static partial class Program
{
	private static EternalArmorUpgradeRune? _eternalArmorListener;

	/// <summary>
	/// 固态时间开战触发存入的永恒铠甲时不派发出牌钩子，升级：永恒铠甲仍要让覆甲不再减少。
	/// 走固态时间真实的回放方法与原版 OnPlay，只把底层 PowerCmd.Apply 换成按原版参数派发能力变化钩子。
	/// </summary>
	[HextechTest]
	private static void EternalArmorUpgradeActivatesFromSolidTimePlayback()
	{
		using IDisposable models = InjectMissingModels(typeof(EternalArmor), typeof(PlatingPower), typeof(StrengthPower));
		Harmony harmony = new("HextechRunes.Tests.EternalArmorSolidTime");
		try
		{
			harmony.Patch(
				typeof(PowerCmd).GetMethods().Single(static method => method.Name == "Apply" && !method.IsGenericMethodDefinition),
				prefix: new HarmonyMethod(typeof(Program), nameof(DispatchEternalArmorPowerPrefix)));
			(HextechEnemyHexContext _, Player owner, Player teammate) = CreatePrismaticEnemyFixture();
			foreach (Player player in new[] { owner, teammate })
			{
				SetAutoProperty(player.Creature, nameof(Creature.Player), player);
				AccessTools.Field(typeof(Creature), "_powers").SetValue(player.Creature, new List<PowerModel>());
			}

			EternalArmorUpgradeRune rune = CreateMutableTestModel<EternalArmorUpgradeRune>();
			rune.Owner = owner;
			_eternalArmorListener = rune;

			EternalArmor CreateArmor(Player player)
			{
				EternalArmor card = (EternalArmor)ModelDb.Card<EternalArmor>().ToMutable();
				card.Owner = player;
				CardPile hand = player.PlayerCombatState!.Hand;
				((List<CardModel>)AccessTools.Field(typeof(CardPile), "_cards").GetValue(hand)!).Add(card);
				return card;
			}

			bool KeepsPlating(PowerModel power, Creature target) =>
				rune.TryModifyPowerAmountReceived(power, target, -1m, null, out decimal modified) && modified == 0m;

			void Playback(CardModel card) =>
				((Task)AccessTools.Method(typeof(SolidTimeRune), "ApplyStoredPowerDirectly")
					.Invoke(null, [new ThrowingPlayerChoiceContext(), card, null])!).GetAwaiter().GetResult();

			PlatingPower plating = ModelDb.Power<PlatingPower>();
			rune.BeforeCombatStart().GetAwaiter().GetResult();
			Expect(!KeepsPlating(plating, owner.Creature), "plating decays before Eternal Armor resolves");
			rune.AfterPowerAmountChanged(null!, plating, 3m, owner.Creature, null).GetAwaiter().GetResult();
			Expect(!KeepsPlating(plating, owner.Creature), "plating from other sources does not activate the upgrade");
			Playback(CreateArmor(teammate));
			Expect(!KeepsPlating(plating, owner.Creature), "a teammate's Eternal Armor does not activate the upgrade");

			Playback(CreateArmor(owner));
			Expect(KeepsPlating(plating, owner.Creature), "Solid Time playback activates the upgrade");
			Expect(!KeepsPlating(ModelDb.Power<StrengthPower>(), owner.Creature), "other powers still decrease");
			Expect(!KeepsPlating(plating, teammate.Creature), "teammate plating still decreases");

			// 下一场战斗重新计：固态时间会在新战斗里再触发一次。
			rune.BeforeCombatStart().GetAwaiter().GetResult();
			Expect(!KeepsPlating(plating, owner.Creature), "activation resets between combats");
			rune.AfterCardPlayed(null!, CreateCardPlay(CreateArmor(owner))).GetAwaiter().GetResult();
			Expect(KeepsPlating(plating, owner.Creature), "playing Eternal Armor still activates the upgrade");
		}
		finally
		{
			_eternalArmorListener = null;
			harmony.UnpatchAll(harmony.Id);
		}
	}

	private static bool DispatchEternalArmorPowerPrefix(PowerModel power, decimal amount, Creature? applier, CardModel? cardSource, ref Task __result)
	{
		__result = _eternalArmorListener!.AfterPowerAmountChanged(null!, power, amount, applier, cardSource);
		return false;
	}
}
