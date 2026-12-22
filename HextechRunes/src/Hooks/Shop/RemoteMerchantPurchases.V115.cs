#if STS2_115_OR_NEWER
namespace HextechRunes;

// 一次开店一个实例，不存档。只串行同一买家的购买，选择回复不入队。
// 原版购买链没有传递取消令牌的参数，用异步调用上下文把本次库存的寿命传给锻造选择和发放步骤。
internal sealed class RemoteMerchantPurchases
{
	private sealed class Buyer
	{
		internal readonly CancellationTokenSource Lifetime = new();
		internal Task Tail = Task.CompletedTask;
	}

	private static readonly AsyncLocal<CancellationToken> CurrentLifetime = new();
	internal static CancellationToken CurrentToken => CurrentLifetime.Value;

	private readonly Dictionary<ulong, Buyer> _buyers = [];
	private bool _sealed;

	// 测试进程里没有 Godot，原版 Log 会在静态构造时崩溃，所以告警出口可替换。
	internal Action<string> Warn { get; set; } = static message => HextechLog.Warn("Mayhem", message);

	// 原版收到购买消息后不看返回值。这里返回 false 等于本端少结算一笔，买家那端却已买到，必须留下日志。
	internal Task<bool> Enqueue(ulong buyerId, Func<Task<bool>> purchase, uint? entryId = null)
	{
		Task previous;
		Buyer buyer;
		TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);
		lock (_buyers)
		{
			if (_sealed)
			{
				WarnDropped(buyerId, entryId, "purchase arrived after the shop queue was closed");
				return Task.FromResult(false);
			}

			if (!_buyers.TryGetValue(buyerId, out buyer!))
			{
				buyer = new Buyer();
				_buyers.Add(buyerId, buyer);
			}

			previous = buyer.Tail;
			buyer.Tail = done.Task;
		}

		// 先占位再启动，购买同步回调里重入也排在本笔之后。锁外执行原版任务，保留游戏线程上下文。
		return RunPurchase(buyerId, entryId, buyer, previous, done, purchase);
	}

	internal void WarnDropped(ulong buyerId, uint? entryId, string reason)
	{
		Warn($"Remote merchant purchase dropped: buyer={buyerId} entry={entryId?.ToString() ?? "?"} reason={reason}. The buyer may already own it; expect a state divergence.");
	}

	private async Task<bool> RunPurchase(ulong buyerId, uint? entryId, Buyer buyer, Task previous, TaskCompletionSource done, Func<Task<bool>> purchase)
	{
		CancellationToken token = buyer.Lifetime.Token;
		CancellationToken outer = CurrentToken;
		try
		{
			await previous.WaitAsync(token);
			token.ThrowIfCancellationRequested();
			CurrentLifetime.Value = token;
			bool bought = await purchase();
			if (bought && token.IsCancellationRequested)
			{
				WarnDropped(buyerId, entryId, "shop queue was closed while the purchase was settling");
				return false;
			}

			return bought;
		}
		catch (OperationCanceledException) when (token.IsCancellationRequested)
		{
			WarnDropped(buyerId, entryId, "shop queue was closed (exit, inventory change, disconnect or an earlier failed purchase)");
			return false;
		}
		catch (Exception ex)
		{
			// 抛错时可能已扣款，后续购买不能再使用不确定的状态。正常取消返回 false，仍可继续购买。
			Warn($"Remote merchant purchase failed: buyer={buyerId} entry={entryId?.ToString() ?? "?"}: {ex.GetType().Name}: {ex.Message}. Later purchases from this buyer in this shop will be dropped.");
			buyer.Lifetime.Cancel();
			throw;
		}
		finally
		{
			CurrentLifetime.Value = outer;
			done.TrySetResult();
		}
	}

	internal async Task DrainAfter(Task allPlayersLeaving)
	{
		// 离店消息排在购买消息后。等原版收齐才封口，以免漏掉等待期间到达的最后几笔。
		await allPlayersLeaving;
		Task[] tails;
		lock (_buyers)
		{
			_sealed = true;
			tails = _buyers.Values.Select(static buyer => buyer.Tail).ToArray();
		}

		await Task.WhenAll(tails);
	}

	internal void CloseBuyer(ulong buyerId)
	{
		Buyer? buyer;
		lock (_buyers)
		{
			_buyers.Remove(buyerId, out buyer);
		}

		buyer?.Lifetime.Cancel();
	}

	internal void Close()
	{
		Buyer[] buyers;
		lock (_buyers)
		{
			_sealed = true;
			buyers = _buyers.Values.ToArray();
			_buyers.Clear();
		}

		foreach (Buyer buyer in buyers)
		{
			buyer.Lifetime.Cancel();
		}
	}
}
#endif
