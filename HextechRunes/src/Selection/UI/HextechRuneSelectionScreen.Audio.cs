using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Saves;

namespace HextechRunes;

internal sealed partial class HextechRuneSelectionScreen
{
	private static AudioStreamPlayer? RerollSfxPlayer;
	private static AudioStreamPlayer? SelectSfxPlayer;
	private static readonly Dictionary<string, AudioStream> SfxStreamCache = new();
	private const string AppearSfxPlayerName = "HextechRuneAppearSfx";
	private const string SfxFadeTweenMeta = "hextech_sfx_fade";

	/// <summary>
	/// 卡片弹出时的音效（原版挂在三档 FlashInVFX 上的同一个事件，界面每次打开播一次）。
	/// 原版里它和选中音效互相打断：一方响起，另一方 0.5 秒淡出。
	/// </summary>
	private void PlayAppearSfx()
	{
		FadeOutSfx(SelectSfxPlayer);
		// 播放器挂在游戏根节点下按名字找回，界面关闭后淡出仍能走完。
		AudioStreamPlayer? player = GetSfxHost()?.GetNodeOrNull<AudioStreamPlayer>(AppearSfxPlayerName);
		PlaySfx(AppearSfxPath, ref player, AppearSfxPlayerName, AppearSfxGainDb);
	}

	private void PlayRerollSfx()
	{
		PlaySfx(RerollButtonSfxPath, ref RerollSfxPlayer, "HextechRerollSfx", RerollSfxGainDb);
	}

	private static void PlayButtonClickSfx()
	{
		SfxCmd.Play("event:/sfx/ui/clicks/ui_click");
	}

	private void PlayRuneSelectSfx(RelicModel relic)
	{
		if (!HextechCatalog.TryGetPlayerRuneRarity(relic, out HextechRarityTier rarity))
		{
			return;
		}

		FadeOutSfx(GetSfxHost()?.GetNodeOrNull<AudioStreamPlayer>(AppearSfxPlayerName));
		PlaySfx(GetSelectSfxPath(rarity), ref SelectSfxPlayer, "HextechRuneSelectSfx", SelectSfxGainDb);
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

	private void PlaySfx(string path, ref AudioStreamPlayer? playerSlot, string playerName, float gainDb)
	{
		AudioStream? stream = GetSfxStream(path);
		if (stream == null)
		{
			return;
		}

		AudioStreamPlayer? player = GetSfxPlayer(ref playerSlot, playerName);
		if (player == null)
		{
			return;
		}

		CancelSfxFade(player);
		player.Stop();
		player.Stream = stream;
		player.VolumeLinear = Math.Clamp(GetSfxVolume() * SfxVolumeScale * Mathf.DbToLinear(gainDb), 0f, 1f);
		player.Play();
	}

	private static AudioStream? GetSfxStream(string path)
	{
		if (SfxStreamCache.TryGetValue(path, out AudioStream? cachedStream))
		{
			return cachedStream;
		}

		AudioStream? stream = ResourceLoader.Load<AudioStream>(path);
		if (stream == null)
		{
			HextechLog.Warn("Mayhem", $"SelectionScreen.PlaySfx: failed to load sfx path={path}");
			return null;
		}

		SfxStreamCache[path] = stream;
		return stream;
	}

	private AudioStreamPlayer? GetSfxPlayer(ref AudioStreamPlayer? playerSlot, string playerName)
	{
		if (GodotObject.IsInstanceValid(playerSlot))
		{
			return playerSlot;
		}

		AudioStreamPlayer player = new()
		{
			Name = playerName,
			Bus = "Master",
			ProcessMode = ProcessModeEnum.Always
		};

		Node? host = GetSfxHost();
		if (host == null)
		{
			HextechLog.Warn("Mayhem", $"SelectionScreen.PlaySfx: failed to attach audio player name={playerName}.");
			player.QueueFree();
			return null;
		}

		host.AddChild(player);
		playerSlot = player;
		return playerSlot;
	}

	private Node? GetSfxHost()
	{
		Node? host = NGame.Instance;
		host ??= GetTree()?.Root;
		return GodotObject.IsInstanceValid(host) ? host : null;
	}

	private static void FadeOutSfx(AudioStreamPlayer? player)
	{
		if (!GodotObject.IsInstanceValid(player) || !player.Playing)
		{
			return;
		}

		CancelSfxFade(player);
		Tween fade = player.CreateTween();
		fade.TweenProperty(player, AudioStreamPlayer.PropertyName.VolumeLinear.ToString(), 0f, SfxCrossFadeSeconds);
		fade.TweenCallback(Callable.From(player.Stop));
		player.SetMeta(SfxFadeTweenMeta, fade);
	}

	// 同一个播放器再次播放前掐掉未走完的淡出，否则新音效会被继续拉低音量。
	private static void CancelSfxFade(AudioStreamPlayer player)
	{
		if (!player.HasMeta(SfxFadeTweenMeta))
		{
			return;
		}

		if (player.GetMeta(SfxFadeTweenMeta).As<Tween>() is { } fade && fade.IsValid())
		{
			fade.Kill();
		}

		player.RemoveMeta(SfxFadeTweenMeta);
	}

	private static float GetSfxVolume()
	{
		return Math.Clamp(SaveManager.Instance?.SettingsSave?.VolumeSfx ?? 1f, 0f, 1f);
	}
}
