using System.Reflection;
using HarmonyLib;

namespace HextechRunesSponsorPack;

/// <summary>
/// 属性式补丁的统一应用入口。约定与本体 <c>HextechPatcher</c> 对齐(元数据自描述、逐类应用、逐条汇报、Optional 降级、
/// 失败按功能归因),但实现独立:本体那份是 internal,还带符文可用性登记与冲突自报,公开它会把大量内部类型拖进 API 面。
/// 先后关系须显式声明 Harmony 顺序约束,不依赖类型枚举顺序;声明约束由测试 SponsorPatchDeclarationsAreCompleteAndSkipPrefixesYield 守护。
/// </summary>
internal static class SponsorPatcher
{
	private const string LogTag = "Patch";

	internal enum PatchOutcome
	{
		Applied,
		Skipped,
		Failed
	}

	private sealed record PatchResult(string Id, string Feature, bool Optional, PatchOutcome Outcome, string? Error);

	internal static PatchOutcome ClassifyClassProcessorResult(int count, bool optional)
	{
		if (count > 0)
		{
			return PatchOutcome.Applied;
		}

		return optional ? PatchOutcome.Skipped : PatchOutcome.Failed;
	}

	private static readonly List<PatchResult> Results = [];

	/// <summary>非 Optional 且未能应用的补丁类数量;入口据此判断初始化是否真正成功。</summary>
	internal static int RequiredFailureCount => Results.Count(static result => result.Outcome == PatchOutcome.Failed && !result.Optional);

	/// <summary>应用 <paramref name="assembly"/> 里带 <c>[HarmonyPatch]</c> 的补丁类，逐类经 Harmony 类处理器安装。</summary>
	internal static void ApplyAll(Harmony harmony, Assembly assembly)
	{
		foreach (Type type in AccessTools.GetTypesFromAssembly(assembly))
		{
			SponsorPatchAttribute? meta = type.GetCustomAttribute<SponsorPatchAttribute>();
			if (!HarmonyMethodExtensions.GetFromType(type).Any())
			{
				if (meta != null)
				{
					// 声明了元数据却没有任何目标:属性挂错了类。静默跳过等于补丁凭空消失,必须显形。
					Results.Add(new PatchResult(meta.Id, meta.Feature, meta.Optional, PatchOutcome.Failed, Error: "no [HarmonyPatch] target"));
					SponsorLog.Warn(LogTag, $"Patch declared but has no target: {meta.Id} ({meta.Feature}) on {type.FullName}");
				}

				continue;
			}

			string id = meta?.Id ?? type.FullName ?? type.Name;
			string feature = meta?.Feature ?? "unspecified";
			bool optional = meta?.Optional == true;
			try
			{
				List<MethodInfo>? patched = harmony.CreateClassProcessor(type).Patch();
				PatchOutcome outcome = ClassifyClassProcessorResult(patched?.Count ?? 0, optional);
				if (outcome == PatchOutcome.Failed)
				{
					throw new InvalidOperationException("class processor patched no methods");
				}

				Results.Add(new PatchResult(id, feature, optional, outcome, Error: null));
			}
			catch (Exception ex)
			{
				Exception root = ex switch
				{
					HarmonyException { InnerException: { } inner } => inner,
					TargetInvocationException { InnerException: { } inner } => inner,
					_ => ex
				};
				Results.Add(new PatchResult(id, feature, optional, PatchOutcome.Failed, Error: $"{root.GetType().Name}: {root.Message}"));
				if (optional)
				{
					SponsorLog.Info(LogTag, $"Optional patch failed: {id} ({feature}): {root.GetType().Name}: {root.Message}");
				}
				else
				{
					SponsorLog.Warn(LogTag, $"Patch failed: {id} ({feature}): {root.GetType().Name}: {root.Message}");
				}
			}
		}
	}

	/// <summary>启动汇总:区分已应用、主动跳过与安装失败。</summary>
	internal static void LogSummary()
	{
		int applied = Results.Count(static result => result.Outcome == PatchOutcome.Applied);
		int skipped = Results.Count(static result => result.Outcome == PatchOutcome.Skipped);
		SponsorLog.Info(LogTag, $"Applied {applied}/{Results.Count} patch classes, skipped {skipped}, failed {Results.Count - applied - skipped}.");
		foreach (PatchResult result in Results.Where(static result => result.Outcome != PatchOutcome.Applied))
		{
			SponsorLog.Info(LogTag, $"  {result.Outcome} {result.Id} ({result.Feature}{(result.Optional ? ", optional" : string.Empty)}): {result.Error}");
		}
	}
}
