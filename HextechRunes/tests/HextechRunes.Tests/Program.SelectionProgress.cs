using HarmonyLib;

namespace HextechRunes.Tests;

internal static partial class Program
{
	[HextechTest]
	private static void SelectionProgressIsolatesFailedObservers()
	{
		const string budget = "selection.progress.observer";
		Action restoreBudget = SuppressCompatibilityWarnings(budget);
		Action restoreCompleted = CaptureStaticCollectionRestoreForProgress();
		List<bool> notifications = [];
		int failures = 0;
		void Broken()
		{
			failures++;
			throw new InvalidOperationException("test observer");
		}
		void Healthy() => notifications.Add(HextechSelectionProgress.HasCompleted(1));

		HextechSelectionProgress.Changed += Broken;
		HextechSelectionProgress.Changed += Healthy;
		try
		{
			HextechSelectionProgress.Reset([]);
			HextechSelectionProgress.MarkCompleted(1);
			HextechSelectionProgress.MarkCompleted(1);
			HextechSelectionProgress.Reset([2]);
			Equal(3, failures, "each change invokes the first observer exactly once");
			SequenceEqual([false, true, false], notifications, "later observers see committed progress after a failure");
			Expect(HextechSelectionProgress.HasCompleted(2), "reset still publishes the new batch");
		}
		finally
		{
			HextechSelectionProgress.Changed -= Broken;
			HextechSelectionProgress.Changed -= Healthy;
			restoreCompleted();
			restoreBudget();
		}
	}

	private static Action CaptureStaticCollectionRestoreForProgress()
	{
		var completed = (HashSet<ulong>)AccessTools.Field(typeof(HextechSelectionProgress), "Completed").GetValue(null)!;
		ulong[] original = completed.ToArray();
		return () => HextechSelectionProgress.Reset(original);
	}
}
