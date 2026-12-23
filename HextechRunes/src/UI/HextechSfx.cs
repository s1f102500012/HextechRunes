using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Saves;

namespace HextechRunes;

/// <summary>
/// 播放模组自带的音效。播放器挂在游戏根节点下、按名字找回，所以界面关闭后声音和淡出仍能走完；
/// 同名播放器再次播放会从头开始。
/// </summary>
internal static class HextechSfx
{
	// 各音效之间的相对响度照原版音频库里各自的增益（分贝）还原；这是 0 分贝对应的音量比例。
	private const float VolumeScale = 0.565f;
	private const string FadeTweenMeta = "hextech_sfx_fade";
	private static readonly Dictionary<string, AudioStream> StreamCache = new();

	internal static void Play(string path, string playerName, float gainDb)
	{
		// 测试进程和启动早期没有游戏节点，直接不播。
		if (NGame.Instance is not Node host || !GodotObject.IsInstanceValid(host) || GetStream(path) is not { } stream)
		{
			return;
		}

		AudioStreamPlayer? player = host.GetNodeOrNull<AudioStreamPlayer>(playerName);
		if (player == null)
		{
			player = new AudioStreamPlayer
			{
				Name = playerName,
				Bus = "Master",
				ProcessMode = Node.ProcessModeEnum.Always
			};
			host.AddChild(player);
		}

		CancelFade(player);
		player.Stop();
		player.Stream = stream;
		player.VolumeLinear = Math.Clamp(GetSettingsVolume() * VolumeScale * Mathf.DbToLinear(gainDb), 0f, 1f);
		player.Play();
	}

	internal static void FadeOut(string playerName, double seconds)
	{
		if (NGame.Instance is not Node host
			|| !GodotObject.IsInstanceValid(host)
			|| host.GetNodeOrNull<AudioStreamPlayer>(playerName) is not { Playing: true } player)
		{
			return;
		}

		CancelFade(player);
		Tween fade = player.CreateTween();
		fade.TweenProperty(player, AudioStreamPlayer.PropertyName.VolumeLinear.ToString(), 0f, seconds);
		fade.TweenCallback(Callable.From(player.Stop));
		player.SetMeta(FadeTweenMeta, fade);
	}

	private static AudioStream? GetStream(string path)
	{
		if (StreamCache.TryGetValue(path, out AudioStream? cachedStream))
		{
			return cachedStream;
		}

		AudioStream? stream = ResourceLoader.Load<AudioStream>(path);
		if (stream == null)
		{
			HextechLog.Warn("Sfx", $"failed to load sfx path={path}");
			return null;
		}

		StreamCache[path] = stream;
		return stream;
	}

	// 同一个播放器再次播放前掐掉未走完的淡出，否则新音效会被继续拉低音量。
	private static void CancelFade(AudioStreamPlayer player)
	{
		if (!player.HasMeta(FadeTweenMeta))
		{
			return;
		}

		if (player.GetMeta(FadeTweenMeta).As<Tween>() is { } fade && fade.IsValid())
		{
			fade.Kill();
		}

		player.RemoveMeta(FadeTweenMeta);
	}

	private static float GetSettingsVolume()
	{
		return Math.Clamp(SaveManager.Instance?.SettingsSave?.VolumeSfx ?? 1f, 0f, 1f);
	}
}
