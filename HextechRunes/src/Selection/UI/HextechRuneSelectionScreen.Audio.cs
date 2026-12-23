namespace HextechRunes;

internal sealed partial class HextechRuneSelectionScreen
{
	private const string AppearSfxPlayerName = "HextechRuneAppearSfx";
	private const string SelectSfxPlayerName = "HextechRuneSelectSfx";

	/// <summary>
	/// 卡片弹出时的音效（原版挂在三档 FlashInVFX 上的同一个事件，界面每次打开播一次）。
	/// 原版里它和选中音效互相打断：一方响起，另一方 0.5 秒淡出。
	/// </summary>
	private static void PlayAppearSfx()
	{
		HextechSfx.FadeOut(SelectSfxPlayerName, SfxCrossFadeSeconds);
		HextechSfx.Play(AppearSfxPath, AppearSfxPlayerName, AppearSfxGainDb);
	}

	private static void PlayRerollSfx()
	{
		HextechSfx.Play(RerollButtonSfxPath, "HextechRerollSfx", RerollSfxGainDb);
	}

	private static void PlayButtonClickSfx()
	{
		SfxCmd.Play("event:/sfx/ui/clicks/ui_click");
	}

	private static void PlayRuneSelectSfx(RelicModel relic)
	{
		if (!HextechCatalog.TryGetPlayerRuneRarity(relic, out HextechRarityTier rarity))
		{
			return;
		}

		HextechSfx.FadeOut(AppearSfxPlayerName, SfxCrossFadeSeconds);
		HextechSfx.Play(GetSelectSfxPath(rarity), SelectSfxPlayerName, SelectSfxGainDb);
	}

	private static string GetSelectSfxPath(HextechRarityTier rarity)
	{
		return rarity switch
		{
			HextechRarityTier.Silver => SelectSilverSfxPath,
			HextechRarityTier.Gold => SelectGoldSfxPath,
			HextechRarityTier.Prismatic => SelectPrismaticSfxPath,
			_ => SelectSilverSfxPath
		};
	}
}
