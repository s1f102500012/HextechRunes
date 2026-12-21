using System.Reflection;
using HarmonyLib;
using HextechRunesSponsorPack;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace HextechRunes.Tests;

internal static partial class Program
{
	/// <summary>具体奖励必须提供行为断言，防止类型恢复正确但内容或操作权限丢失。</summary>
	private sealed record RewardWireCase(Type[] Models, Func<Player, Reward> Create, Action<Reward, string> Verify);

	/// <summary>
	/// 本模组每个具体 <see cref="Reward"/> 子类都要在这里登记往返用例。原版存档走 JSON、联机走封包，
	/// 两条路径对 ModelId 类别的处理不同（见 <see cref="VanillaWire"/>），新增奖励若只在单机验证过，
	/// 联机读回时很容易退化成原版奖励。守卫测试反射找出全部子类，未登记直接失败。
	/// </summary>
	private static readonly Dictionary<Type, RewardWireCase> RewardWireCases = new()
	{
		[typeof(HextechForgeChoiceReward)] = new(
			[typeof(RandomForgeShopRelic), typeof(GoldLifeForge), typeof(EnergyForge)],
			static player => new HextechForgeChoiceReward(
				[ModelDb.GetById<RelicModel>(ModelDb.GetId<GoldLifeForge>()), ModelDb.GetById<RelicModel>(ModelDb.GetId<EnergyForge>())],
				player),
			static (reward, label) =>
			{
				SerializableReward saved = reward.ToSerializable();
				ModelId[] expected = [ModelDb.GetId<GoldLifeForge>(), ModelDb.GetId<EnergyForge>()];
				Equal(expected.Length, saved.OptionCount, $"{label} option count");
				SequenceEqual(expected, saved.CardPoolIds, $"{label} forge IDs and order");
			}),
		[typeof(HextechWaxRelicReward)] = new(
			[typeof(Anchor), typeof(TezcatarasMercyRune)],
			static player => new HextechWaxRelicReward(ModelDb.GetById<RelicModel>(ModelDb.GetId<Anchor>()).ToMutable(), player),
			static (reward, label) =>
			{
				RelicModel? relic = ((HextechWaxRelicReward)reward).Relic;
				Expect(relic?.IsWax == true, $"{label} offered relic stays wax");
				Equal(ModelDb.GetId<Anchor>(), relic!.Id, $"{label} offered relic ID");
			}),
		// 存档形态是 SpecialCard：完整卡牌走 SerializableCard，色彩发现符文的完整 ID 放在 PredeterminedModelId。
		[typeof(ColorDiscoveryCardReward)] = new(
			[typeof(IronWave), typeof(IroncladCardPool), typeof(ColorDiscoveryRune)],
			// 两项都避开构造器默认值，恢复时漏传参数也会暴露。
			static player => new ColorDiscoveryCardReward(ModelDb.GetId<IronWave>(), player, CardCreationSource.Shop, CardRarityOddsType.Shop),
			static (reward, label) =>
			{
				ColorDiscoveryCardReward color = (ColorDiscoveryCardReward)reward;
				Equal(ModelDb.GetId<IronWave>(), color.Cards.Single().Id, $"{label} offered card ID");
				Expect(!color.CanReroll, $"{label} cannot reroll");
				SerializableReward saved = color.ToSerializable();
				Equal(CardCreationSource.Shop, saved.Source, $"{label} card source");
				Equal(CardRarityOddsType.Shop, saved.RarityOdds, $"{label} rarity odds");
			}),
	};

	/// <summary>
	/// 确实无法在测试进程构造的奖励类型写在这里并说明原因，测试会逐条打印，不静默跳过。目前没有。
	/// </summary>
	private static readonly Dictionary<Type, string> RewardWireExemptions = new();

	[HextechTest]
	private static void ModRewardTypesRoundTripThroughVanillaWire()
	{
		Assembly[] packages = [typeof(CollectorRune).Assembly, typeof(DesperateFinaleRune).Assembly];
		Type[] rewardTypes = packages
			.SelectMany(static assembly => assembly.GetTypes())
			.Where(static type => !type.IsAbstract && !type.ContainsGenericParameters && type.IsSubclassOf(typeof(Reward)))
			.OrderBy(static type => type.FullName, StringComparer.Ordinal)
			.ToArray();
		Expect(rewardTypes.Length > 0, "reward subclass scan found nothing");

		string[] unregistered = rewardTypes
			.Where(type => !RewardWireCases.ContainsKey(type) && !RewardWireExemptions.ContainsKey(type))
			.Select(static type => type.FullName!)
			.ToArray();
		Expect(unregistered.Length == 0,
			$"新增奖励类型必须补往返用例（RewardWireCases），确实无法构造的写进 RewardWireExemptions 并说明原因: [{string.Join(", ", unregistered)}]");
		string[] stale = RewardWireCases.Keys.Concat(RewardWireExemptions.Keys)
			.Where(type => !rewardTypes.Contains(type))
			.Select(static type => type.FullName!)
			.ToArray();
		Expect(stale.Length == 0, $"登记表里有已不存在或已变抽象的奖励类型: [{string.Join(", ", stale)}]");
		foreach ((Type type, string reason) in RewardWireExemptions)
		{
			Console.WriteLine($"  known exemption {type.Name}: {reason}");
		}

		MethodInfo postfix = AccessTools.Method(AccessTools.Inner(typeof(HextechRewardSafetyHooks), "RewardFromSerializablePatch"), "Postfix")
			?? throw new MissingMethodException(nameof(HextechRewardSafetyHooks), "RewardFromSerializablePatch.Postfix");
		foreach (Type type in rewardTypes.Where(RewardWireCases.ContainsKey))
		{
			RunRewardWireCase(type, RewardWireCases[type], postfix);
		}
	}

	private static void RunRewardWireCase(Type type, RewardWireCase testCase, MethodInfo postfix)
	{
		using IDisposable models = InjectMissingModels(testCase.Models);
		using IDisposable fixture = CreateRewardWireFixture(out Player player);
		Reward Restore(SerializableReward data)
		{
			object[] args = [data, player, Reward.FromSerializable(data, player)];
			postfix.Invoke(null, args);
			return (Reward)args[2];
		}

		Reward reward = testCase.Create(player);
		Equal(type, reward.GetType(), $"{type.Name} fixture constructs the registered type");
		testCase.Verify(reward, $"{type.Name} initial");
		for (int round = 1; round <= 2; round++)
		{
			SerializableReward saved = VanillaWire.JsonRoundTrip(reward.ToSerializable());
			Reward fromJson = Restore(saved);
			Equal(type, fromJson.GetType(), $"{type.Name} JSON round {round} restores the same reward type");
			testCase.Verify(fromJson, $"{type.Name} JSON round {round}");

			SerializableReward packet = VanillaWire.PacketRoundTrip(saved);
			reward = Restore(packet);
			Equal(type, reward.GetType(), $"{type.Name} packet round {round} restores the same reward type");
			testCase.Verify(reward, $"{type.Name} packet round {round}");
		}
	}

	// 只给奖励构造和原版 FromSerializable 需要的最小 RunState：卡牌奖励要把卡登记进 _allCards。
	// 色彩发现的重掷选项要读卡牌所属卡池；测试进程没有全库卡池，临时把 IronWave 的卡池指到铁甲战士卡池，释放时还原。
	private static IDisposable CreateRewardWireFixture(out Player player)
	{
		RunState run = (RunState)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(RunState));
		AccessTools.Field(typeof(RunState), "_allCards").SetValue(run, new List<CardModel>());
		player = CreateOrdinalTestPlayer(1);
		AccessTools.Field(typeof(Player), "_runState").SetValue(player, run);

		FieldInfo pool = AccessTools.Field(typeof(CardModel), "_pool");
		CardModel? canonical = ModelDb.Contains(typeof(IronWave)) ? ModelDb.GetById<CardModel>(ModelDb.GetId<IronWave>()) : null;
		object? previous = canonical == null ? null : pool.GetValue(canonical);
		if (canonical != null && ModelDb.Contains(typeof(IroncladCardPool)))
		{
			pool.SetValue(canonical, ModelDb.GetById<CardPoolModel>(ModelDb.GetId<IroncladCardPool>()));
		}

		return new RestoreOnDispose(() =>
		{
			if (canonical != null)
			{
				pool.SetValue(canonical, previous);
			}
		});
	}

	private sealed class RestoreOnDispose(Action restore) : IDisposable
	{
		public void Dispose() => restore();
	}
}
