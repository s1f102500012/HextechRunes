namespace HextechRunes.Tests;

internal static partial class Program
{
	// issue #75：多次打出之间的过渡动画被取消（卡牌节点离树）时继续结算，其他异常原样抛出。
	[HextechTest]
	private static void MultiCardPlayAnimCancellationContinuesPlay()
	{
		// 原版 Log 在非 Godot 进程里会崩溃：先耗尽这条警告的日志预算。
		while (HextechRunLogBudget.TryConsume("ui.multi-card-play-anim-canceled", 10))
		{
		}

		Task canceled = Task.FromCanceled(new CancellationToken(canceled: true));
		Task continued = HextechUiSafetyHooks.ContinueWhenMultiCardPlayAnimCanceled(null, canceled);
		continued.GetAwaiter().GetResult();
		Expect(continued.IsCompletedSuccessfully, "a canceled multi-play animation lets the play continue");

		Task faulted = Task.FromException(new InvalidOperationException("other failure"));
		try
		{
			HextechUiSafetyHooks.ContinueWhenMultiCardPlayAnimCanceled(null, faulted).GetAwaiter().GetResult();
			throw new Exception("expected the non-cancellation exception to propagate");
		}
		catch (InvalidOperationException)
		{
		}
		finally
		{
			HextechRunLogBudget.Reset();
		}
	}
}
