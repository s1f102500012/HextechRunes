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

	internal Task<bool> Enqueue(ulong buyerId, Func<Task<bool>> purchase)
	{
		Task previous;
		Buyer buyer;
		TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);
		lock (_buyers)
		{
			if (_sealed)
			{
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
		return RunPurchase(buyer, previous, done, purchase);
	}

	private static async Task<bool> RunPurchase(Buyer buyer, Task previous, TaskCompletionSource done, Func<Task<bool>> purchase)
	{
		CancellationToken token = buyer.Lifetime.Token;
		CancellationToken outer = CurrentToken;
		try
		{
			await previous.WaitAsync(token);
			token.ThrowIfCancellationRequested();
			CurrentLifetime.Value = token;
			bool bought = await purchase();
			return bought && !token.IsCancellationRequested;
		}
		catch (OperationCanceledException) when (token.IsCancellationRequested)
		{
			return false;
		}
		catch
		{
			// 抛错时可能已扣款，后续购买不能再使用不确定的状态。正常取消返回 false，仍可继续购买。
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
