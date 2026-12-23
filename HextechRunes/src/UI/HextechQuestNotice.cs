using MegaCrit.Sts2.Core.Context;

namespace HextechRunes;

/// <summary>
/// 任务海克斯完成时的提示：仿英雄联盟，播任务完成音效并在屏幕中央显示"任务：X 已完成！"。
/// 纯本地表现，不进存档和联机状态；只提示本机玩家自己的任务。
/// </summary>
internal static class HextechQuestNotice
{
	private const string CompleteKey = "HEXTECH_QUEST_COMPLETE_NOTICE";
	private const string FallbackTemplate = "{Quest}";
	private const string SfxFolder = "res://HextechRunes/audio/";

	/// <summary>
	/// 在写入完成状态之后调用；表现失败不影响任务结算。原版有专属音效的任务传自己的文件，其余用任务栏通用的完成音效；
	/// 增益是相对选择界面“弹出”音效的分贝数，来源见 images/effects/kiwi_selection/SOURCE.md。
	/// </summary>
	internal static void ShowCompleted(RelicModel quest, string sfxFile = "hextechQuestComplete.wav", float sfxGainDb = -10f)
	{
		if (!LocalContext.IsMe(quest.Owner))
		{
			return;
		}

		HextechPresentation.TryRun("QuestNotice", $"Show failed: quest={quest.Id}", () =>
		{
			HextechSfx.Play(SfxFolder + sfxFile, "HextechQuestCompleteSfx", sfxGainDb);
			HextechScreenNotice.Show([ Format(HextechRuneLabels.TryGetText(CompleteKey) ?? FallbackTemplate, quest.Title.GetFormattedText()) ]);
		});
	}

	internal static string Format(string template, string quest) => template.Replace("{Quest}", quest);
}
