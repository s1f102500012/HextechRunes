using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace HextechRunes.Tests;

internal static partial class Program
{
	private sealed class TestSelectionPresenter(Action<HextechSelectionSession> show) : IHextechSelectionPresenter
	{
		public bool KeepsMapOpen => true;
		public bool ShouldPresent(HextechSelectionSession session) => true;
		public void Present(HextechSelectionSession session) => show(session);
	}

	// 不创建 Godot 节点。失败会话在关闭后不得再读写底层界面，误转发操作会直接触发空引用。
	private static HextechSelectionSession DetachedPresenterSession() =>
		(HextechSelectionSession)RuntimeHelpers.GetUninitializedObject(typeof(HextechSelectionSession));

	[HextechTest]
	private static void SelectionPresenterFailureClosesOnceAndRestoresControls()
	{
		Action restore = SuppressCompatibilityWarnings("selection.presenter.failure");
		try
		{
			HextechSelectionSession session = DetachedPresenterSession();
			List<string> order = [];
			TestSelectionPresenter broken = new(active =>
			{
				order.Add("present");
				active.Closed += () => throw new InvalidOperationException("external cleanup failed");
				active.Closed += () => order.Add("closed");
				active.EnemyHexesChangedRemotely += () => order.Add("stale refresh");
				throw new InvalidOperationException("external UI failed");
			});
			session.PresentOrFallback(broken, () => order.Add("built-in"));
			session.PresentOrFallback(broken, () => order.Add("duplicate"));
			session.NotifyEnemyHexesChanged();
			session.Close();
			SequenceEqual(["present", "closed", "built-in"], order, "cleanup before a single fallback");
			Expect(session.IsLocked && !session.CanRerollOption(0) && session.RerollOption(0) == null, "old player controls disabled");
			Expect(!session.CanRerollEnemyHex(0) && session.RerollEnemyHex(0) == null && !session.ToggleEnemyHexRemoved(0), "old enemy controls disabled");
			session.Choose(0);
			session.ConfirmEnemyHexes();
			session.SetControllerFocus(null, null);

			var fallback = AccessTools.Method(typeof(HextechRuneSelectionScreen), "RestoreBuiltInPresentation");
			var calls = PatchProcessor.GetOriginalInstructions(fallback).Select(static ins => ins.operand).OfType<MethodInfo>().ToArray();
			foreach (string name in new[] { "BuildUi", "ConfigureControllerNavigation" })
			{
				Equal(1, calls.Count(m => m.DeclaringType == typeof(HextechRuneSelectionScreen) && m.Name == name), name);
			}
			Expect(!calls.Any(m => m.Name is "Push" or "TrySetResult" or "TrySetCanceled"), "fallback must reuse the pending selection");
		}
		finally
		{
			restore();
		}
	}

	[HextechTest]
	private static void SelectionPresenterKeepsSuccessfulAndClosedSessionsSeparate()
	{
		Action restore = SuppressCompatibilityWarnings("selection.presenter.failure");
		try
		{
			int shown = 0, closed = 0, fallback = 0;
			var session = DetachedPresenterSession();
			session.Closed += () => closed++;
			TestSelectionPresenter success = new(_ => shown++);
			session.PresentOrFallback(success, () => fallback++);
			session.PresentOrFallback(success, () => fallback++);
			Equal(0, closed, "successful presenter stays active");
			session.Close();
			session.Close();
			Equal(1, closed, "tree exit closes exactly once");
			session.PresentOrFallback(success, () => fallback++);
			Equal(1, shown, "ready and exit cannot re-open a presenter");
			var exiting = DetachedPresenterSession();
			exiting.PresentOrFallback(new TestSelectionPresenter(s =>
			{
				s.Close();
				throw new InvalidOperationException("scene already exited");
			}), () => fallback++);
			Equal(0, fallback, "never rebuild a successful or exited screen");
		}
		finally
		{
			restore();
		}
	}
}
