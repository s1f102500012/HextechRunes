namespace HextechRunes;

/// <summary>
/// 质变提示：仿英雄联盟海克斯大乱斗，质变海克斯转变时在屏幕中央逐行显示"X 已转变为 Y。"，数秒后淡出。
/// 纯本地表现，不进存档和联机状态；我方只提示本机玩家自己的质变，敌方质变各端都提示。
/// </summary>
internal static class HextechTransmuteNotice
{
	private const string PlayerKey = "HEXTECH_TRANSMUTE_NOTICE";
	private const string EnemyKey = "HEXTECH_ENEMY_TRANSMUTE_NOTICE";
	private const string FallbackTemplate = "{From} -> {To}";

	internal static void ShowPlayer(RelicModel transmute, IReadOnlyList<ModelId> obtainedIds)
	{
		ShowLines(PlayerKey, transmute.Title.GetFormattedText(), obtainedIds.Select(static id => ModelDb.GetById<RelicModel>(id).Title.GetFormattedText()));
	}

	internal static void ShowEnemy(MonsterHexKind transmute, MonsterHexKind gained)
	{
		ShowLines(EnemyKey, GetEnemyHexTitle(transmute), [ GetEnemyHexTitle(gained) ]);
	}

	internal static string Format(string template, string from, string to)
	{
		return template.Replace("{From}", from).Replace("{To}", to);
	}

	private static string GetEnemyHexTitle(MonsterHexKind hex)
	{
		return MonsterHexCatalog.GetIconRelicForMonsterHex(hex).Title.GetFormattedText();
	}

	private static void ShowLines(string templateKey, string from, IEnumerable<string> toTitles)
	{
		try
		{
			string template = HextechRuneLabels.TryGetText(templateKey) ?? FallbackTemplate;
			HextechScreenNotice.Show(toTitles.Select(to => Format(template, from, to)));
		}
		catch (Exception ex)
		{
			HextechLog.Warn("TransmuteNotice", $"Show failed: key={templateKey} from={from} error={ex.Message}");
		}
	}
}
