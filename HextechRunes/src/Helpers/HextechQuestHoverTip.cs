using MegaCrit.Sts2.Core.Localization;

namespace HextechRunes;

/// <summary>任务类海克斯共用的进度提示：进行中显示“当前/目标”，完成后显示已完成。只给持有中的实例用，候选卡牌上不出现。</summary>
internal static class HextechQuestHoverTip
{
	internal static IHoverTip Create(bool completed, int progress, int goal)
	{
		string key = completed ? "hextechQuest.completed" : "hextechQuest.progress";
		LocString description = new("relics", key + ".description");
		if (!completed)
		{
			description.Add("Progress", progress);
			description.Add("Goal", goal);
		}

		return new HoverTip(new LocString("relics", key + ".title"), description);
	}

	/// <summary>三种牌各自计数的进度提示；完成后与普通任务相同。</summary>
	internal static IHoverTip CreateCardTypes(bool completed, int attacks, int skills, int powers, int goal)
	{
		if (completed)
		{
			return Create(completed: true, goal, goal);
		}

		LocString description = new("relics", "hextechQuest.cardTypes.description");
		description.Add("Attacks", attacks);
		description.Add("Skills", skills);
		description.Add("Powers", powers);
		description.Add("Goal", goal);
		return new HoverTip(new LocString("relics", "hextechQuest.progress.title"), description);
	}
}
