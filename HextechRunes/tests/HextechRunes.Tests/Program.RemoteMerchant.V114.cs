#if STS2_114_OR_NEWER
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace HextechRunes.Tests;

internal static partial class Program
{
	// 两端都调用生产候选生成和购买计数。用可控任务替代界面、网络、扣款和发放命令。
	private sealed class MerchantLedger
	{
		private readonly Player _player;
		private readonly List<RelicModel> _relics;
		private readonly RandomForgeShopRelic _shop = CreateMutableTestModel<RandomForgeShopRelic>();
		internal readonly List<string> History = [];
		internal int Gold = 300;
		internal int Ordinal => _shop.PurchaseCount;
		internal int Relics => _relics.Count;

		internal MerchantLedger()
		{
			(RunState run, _player) = CreateGuaranteedPickFixture(ModelDb.GetById<CharacterModel>(ModelDb.GetId<Ironclad>()));
			HextechMayhemModifier modifier = CreateMutableTestModel<HextechMayhemModifier>();
			AccessTools.Field(typeof(ModifierModel), "_runState").SetValue(modifier, run);
			modifier.SetRunConfigurationSnapshot(HextechRuneConfiguration.GetDefaultSnapshot(), "merchant test");
			SetAutoProperty(run, nameof(RunState.Modifiers), new List<ModifierModel> { modifier });
			SetAutoProperty(_player, nameof(Player.Deck), new CardPile(PileType.Deck));
			_relics = (List<RelicModel>)AccessTools.Field(typeof(Player), "_relics").GetValue(_player)!;
		}

		internal async Task<bool> Buy(string barrier = "", Task? release = null)
		{
			Task Pause(string stage) => stage == barrier ? release! : Task.CompletedTask;
			History.Add($"check {Ordinal}/{Relics}/{Gold}");
			if (Gold < 100)
			{
				return false;
			}

			if (barrier == "ordinary")
			{
				Gold -= 100;
				await Pause("ordinary");
				_relics.Add(CreateMutableTestModel<MegaCrit.Sts2.Core.Models.Relics.Anchor>());
				return true;
			}

			Expect(HextechForgeGrantHelper.TryCreateStableShopForgeChoice(_player, Ordinal, out List<RelicModel> options), "forge candidates");
			History.Add(string.Join(",", options.Select(static option => option.CanonicalId().Entry)));
			await Pause("choice");
			if (barrier == "cancel")
			{
				await Pause("cancel");
				return false;
			}

			Gold -= 100;
			await Pause("paid");
			_relics.Add(options[0]);
			await Pause("copy");
			_relics.Add(options[0]);
			_shop.IncrementPurchaseCount();
			await Pause("callback");
			History.Add("completed");
			return true;
		}
	}

	[HextechTest]
	private static void RemoteMerchantOrdersPurchasesAtEveryBarrier()
	{
		using ModEnabledOverride loadedConfig = new();
		using IDisposable models = InjectMissingModels([typeof(Ironclad), .. HextechCatalog.GetAllForgeTypes()]);
		foreach (string barrier in new[] { "choice", "paid", "copy", "callback", "ordinary", "cancel" })
		{
			MerchantLedger local = new();
			MerchantLedger remote = new();
			bool bought = local.Buy(barrier, Task.CompletedTask).GetAwaiter().GetResult();
			Expect(local.Buy().GetAwaiter().GetResult(), "local second purchase");
			List<string> warnings = [];
			RemoteMerchantPurchases queue = new() { Warn = warnings.Add };
			TaskCompletionSource leaving = new();
			Task drain = queue.DrainAfter(leaving.Task);
			TaskCompletionSource reply = new(TaskCreationOptions.RunContinuationsAsynchronously);
			Task<bool> first = queue.Enqueue(1, () => remote.Buy(barrier, reply.Task));
			int events = remote.History.Count;
			Expect(events > 0 && !first.IsCompleted, $"first paused at {barrier}");
			Task<bool> second = queue.Enqueue(1, () => remote.Buy());
			Equal(events, remote.History.Count, $"next checks deferred at {barrier}");
			Expect(queue.Enqueue(2, () => Task.FromResult(true)).IsCompletedSuccessfully, "another buyer is independent");
			leaving.SetResult();
			Expect(!second.IsCompleted && !drain.IsCompleted, "exit waits for accepted purchases");
			// 模拟剪刀等嵌套选择独立回包，不经过购买队列。
			reply.SetResult();
			drain.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
			Equal(bought, first.GetAwaiter().GetResult(), $"purchase result at {barrier}");
			Expect(second.GetAwaiter().GetResult(), "remote second purchase");
			SequenceEqual(local.History, remote.History, $"checks, candidate order and callbacks at {barrier}");
			Equal(local.Gold, remote.Gold, $"gold at {barrier}");
			Equal(local.Ordinal, remote.Ordinal, $"ordinal at {barrier}");
			Equal(local.Relics, remote.Relics, $"relic count at {barrier}");
			Equal(0, warnings.Count, $"accepted purchases and user cancel stay quiet at {barrier}");
			Expect(!queue.Enqueue(1, () => remote.Buy()).GetAwaiter().GetResult(), "no purchase after exit");
			Equal(1, warnings.Count(w => w.Contains("dropped", StringComparison.Ordinal)), $"late purchase is reported at {barrier}");
		}
	}

	private sealed class DeferredEntry(Player player) : MerchantEntry(player)
	{
		internal bool Stocked = true;
		public override bool IsStocked => Stocked;
		public override int Cost => 100;
		public override void CalcCost() { }
		protected override Task<(bool, int)> OnTryPurchaseInternal(MerchantInventory? inventory, bool ignoreCost)
			=> throw new InvalidOperationException("entry must fail the deferred check");
		protected override void ClearAfterPurchase() => throw new NotSupportedException();
		protected override void RestockAfterPurchase(MerchantInventory? inventory) => throw new NotSupportedException();
	}

	[HextechTest]
	private static void RemoteMerchantDefersVanillaStockAndGoldChecks()
	{
		bool original = TestMode.IsOn;
		try
		{
			TestMode.IsOn = true;
			foreach (bool loseGold in new[] { true, false })
			{
				Player player = CreateMerchantTestPlayer();
				player.Gold = 100;
				MerchantInventory inventory = new(player, [], [], [], [], cardRemovalEntry: null, blitzEntries: []);
				DeferredEntry entry = new(player) { Id = 7 };
				inventory.testEntries.Add(entry);
				PurchaseStatus? failure = null;
				entry.PurchaseFailed += status => failure = status;
				RemoteMerchantPurchases queue = new();
				TaskCompletionSource reply = new(TaskCreationOptions.RunContinuationsAsynchronously);
				Task<bool> first = queue.Enqueue(1, async () =>
				{
					await reply.Task;
					if (loseGold)
					{
						player.Gold = 0;
					}
					else
					{
						entry.Stocked = false;
					}

					return true;
				});
				Task<bool> second = queue.Enqueue(1, () => inventory.TryPurchaseEntryWithIdUnsynchronized(7));
				reply.SetResult();
				Expect(first.GetAwaiter().GetResult() && !second.GetAwaiter().GetResult(), "second fails after first completes");
				Equal<PurchaseStatus?>(loseGold ? PurchaseStatus.FailureGold : PurchaseStatus.FailureOutOfStock, failure, "vanilla rejection");
			}
		}
		finally
		{
			TestMode.IsOn = original;
		}
	}

	[HextechTest]
	private static void RemoteMerchantInvalidatesOldInventory()
	{
		Type hooks = typeof(HextechShopForgeHooks);
		var sessions = (ConditionalWeakTable<MerchantSynchronizer, RemoteMerchantPurchases>)AccessTools.Field(hooks, "RemotePurchases").GetValue(null)!;
		foreach (string patch in new[]
		{
			"ReplaceInventoryPatch",
#if STS2_115_OR_NEWER
			"BuyerDisconnectedPatch",
#endif
			"EnterMerchantPatch", "ExitMerchantPatch", "DisposeMerchantPatch"
		})
		{
			MerchantSynchronizer sync = (MerchantSynchronizer)RuntimeHelpers.GetUninitializedObject(typeof(MerchantSynchronizer));
			List<string> warnings = [];
			RemoteMerchantPurchases queue = sessions.GetOrCreateValue(sync);
			queue.Warn = warnings.Add;
			TaskCompletionSource reply = new(TaskCreationOptions.RunContinuationsAsynchronously);
			int writes = 0;
			Task<bool> active = queue.Enqueue(1, async () =>
			{
				await reply.Task;
				RemoteMerchantPurchases.CurrentToken.ThrowIfCancellationRequested();
				writes++;
				return true;
			});
			Expect(!RemoteMerchantPurchases.CurrentToken.CanBeCanceled, "purchase lifetime does not leak into message handler");
			Task<bool> pending = queue.Enqueue(1, () => Task.FromResult(++writes > 0));
			object[] args = patch switch
			{
				"ReplaceInventoryPatch" => [sync, CreateMerchantTestPlayer()],
				"BuyerDisconnectedPatch" => [sync, 1UL],
				_ => [sync]
			};
			AccessTools.Method(AccessTools.Inner(hooks, patch), "Prefix").Invoke(null, args);
			RemoteMerchantPurchases next = sessions.GetOrCreateValue(sync);
			next.Warn = warnings.Add;
			Equal(patch is "ReplaceInventoryPatch" or "BuyerDisconnectedPatch", ReferenceEquals(next, queue), $"session scope of {patch}");
			Expect(next.Enqueue(1, () => Task.FromResult(true)).GetAwaiter().GetResult(), "new inventory accepts purchases");
			reply.SetResult();
			Expect(!active.GetAwaiter().GetResult() && !pending.GetAwaiter().GetResult(), "old work canceled");
			Equal(0, writes, "no writes from stale tasks");
			Equal(2, warnings.Count(w => w.Contains("dropped", StringComparison.Ordinal)), $"stale purchases are reported after {patch}");
		}
	}

	/// <summary>0.114.0 没有离店握手：换房前等已收到的购买结算完，但等不到回复时必须放行，不能永久卡住换房。</summary>
	[HextechTest]
	private static void RemoteMerchantSettlesBeforeLeavingWithoutBlockingForever()
	{
		static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
		TimeSpan patience = TimeSpan.FromSeconds(5);
		List<string> warnings = [];
		RemoteMerchantPurchases queue = new() { Warn = warnings.Add };
		Expect(queue.SettleAfter(Task.CompletedTask, patience).IsCompletedSuccessfully, "an idle shop leaves immediately");

		TaskCompletionSource fade = Signal(), reply = Signal();
		List<string> order = [];
		Task<bool> first = queue.Enqueue(1, async () => { await reply.Task; order.Add("first"); return true; });
		Task<bool> second = queue.Enqueue(1, () => { order.Add("second"); return Task.FromResult(true); });
		Task leave = queue.SettleAfter(fade.Task, patience).ContinueWith(_ => order.Add("leave"), TaskScheduler.Default);
		fade.SetResult();
		Expect(!leave.IsCompleted && order.Count == 0, "leaving waits for accepted purchases");
		reply.SetResult();
		leave.WaitAsync(patience).GetAwaiter().GetResult();
		SequenceEqual(new[] { "first", "second", "leave" }, order, "queued purchases settle in order before leaving");
		Expect(first.GetAwaiter().GetResult() && second.GetAwaiter().GetResult(), "both purchases succeed");
		Equal(0, warnings.Count, "a normal exit stays quiet");

		// 选择回复不再到达：放行并告警，随后的离店关闭队列取消这一笔。
		Task<bool> stuck = queue.Enqueue(1, async () =>
		{
			await Task.Delay(Timeout.Infinite, RemoteMerchantPurchases.CurrentToken);
			return true;
		});
		queue.SettleAfter(Task.CompletedTask, TimeSpan.FromMilliseconds(50)).WaitAsync(patience).GetAwaiter().GetResult();
		Expect(!stuck.IsCompleted && warnings.Count(w => w.Contains("unsettled", StringComparison.Ordinal)) == 1, "a stalled purchase is reported once");
		queue.Close();
		Expect(!stuck.WaitAsync(patience).GetAwaiter().GetResult(), "closing the shop cancels the stalled purchase");
	}

	[HextechTest]
	private static void RemoteMerchantStopsAfterPurchaseFault()
	{
		List<string> warnings = [];
		RemoteMerchantPurchases queue = new() { Warn = warnings.Add };
		int charges = 0;
		Task<bool> failed = queue.Enqueue(1, () =>
		{
			charges++;
			throw new InvalidOperationException("after payment");
		});
		ExpectThrows<InvalidOperationException>(() => failed.GetAwaiter().GetResult(), "original purchase error");
		Expect(!queue.Enqueue(1, () => Task.FromResult(++charges > 0)).GetAwaiter().GetResult(), "failed queue stopped");
		Equal(1, charges, "no repeated charge");
		Expect(warnings.Any(w => w.Contains("failed", StringComparison.Ordinal))
			&& warnings.Any(w => w.Contains("dropped", StringComparison.Ordinal)), "fault and later drop are reported");
		queue.DrainAfter(Task.CompletedTask).GetAwaiter().GetResult();
	}
}
#endif
