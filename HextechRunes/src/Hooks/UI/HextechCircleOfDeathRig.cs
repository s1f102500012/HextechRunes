using Godot;

namespace HextechRunes;

/// <summary>
/// 死亡之环的一次性演出，按原版两个粒子系统逐个发射器重建：<c>Kiwi_CircleofDeath_DamageBeam</c>
/// （出手端的火焰状喷射、沿连线窜向目标的多层拖尾、方向光点）和 <c>Kiwi_CircleofDeath_Target</c>
/// （目标身上的星芒白闪、冲击波、暗红底衬、迸射光点与柔光）。配色取原版调色板：黄绿起手，转暗绿、猩红，以暗酒红收尾。
/// 只依赖 Godot；整个演出是时间的纯函数，调用方每帧给出已播放秒数。
/// </summary>
/// <remarks>
/// 尺寸用原版单位：方片的缩放值是半边长，光束的缩放值是半宽，出手端射线片的缩放值是半宽与半长（从底边向目标伸出）。光束贴图顶端在出手端、底端在目标端，
/// 滚动与溶解都从出手端推向目标端。原版出手端还有一个锥体模型发射器（launch_cone_dir），Godot 里没有对应网格，未重建。
/// </remarks>
internal sealed class HextechCircleOfDeathRig
{
	// 原版光束从施法者前方 55 单位处起，方向光点从前方 35 单位处起。
	private const float BeamStartUnits = 55f;
	private const float MoteStartUnits = 35f;
	// 原版目标系统由命中触发；这里在主拖尾出现前一点起播。
	private const float TargetDelay = 0.06f;
	private const int DirectionMoteCount = 7;
	private const int TargetMoteCount = 3;

	private static readonly (float, float)[] PaletteRowBurst = [(0.0062f, 1.02f), (0.1433f, 0.8867f), (0.2975f, 0.44f), (0.5125f, 0.0733f), (1f, -0.0067f)];
	private static readonly (float, float)[] PaletteRowFlash = [(0.0062f, 1.02f), (0.1433f, 0.8867f), (0.3594f, 0.262f), (1f, -0.0067f)];
	private static readonly (float, float)[] PaletteRowLaunch = [(0.0061f, 1.005f), (0.1821f, 0.8856f), (0.3404f, 0.5666f), (0.486f, 0.2435f), (0.7089f, 0.0794f), (1f, 0f)];
	private static readonly (float, float)[] PaletteRowTrail = [(0.0061f, 1.005f), (0.0675f, 0.6156f), (0.1594f, 0.2966f), (0.302f, 0.1785f), (0.6878f, 0.0644f), (1f, 0f)];

	private static readonly (float, float)[] BurstGrow = [(0f, 0f), (0.1056f, 0.681f), (0.3656f, 1.0631f), (0.9969f, 1.3267f)];
	private static readonly (float, float)[] FlashGrow = [(0f, 0.7533f), (0.2196f, 1.24f), (0.9969f, 1.3267f)];
	private static readonly (float, float)[] ShockwaveGrow = [(0f, 0.2138f), (0.0963f, 0.8933f), (0.2196f, 1.1516f), (0.9969f, 1.3267f)];
	private static readonly (float, float)[] TargetMoteGrow = [(0f, 0f), (0.1056f, 0.681f), (0.3656f, 1.0631f), (0.9969f, 0.283f)];
	private static readonly (float, float)[] BurstErosion = [(0.0841f, 0.06f), (1f, 1f)];
	private static readonly (float, float)[] DarkShockwaveErosion = [(0.0841f, 0f), (0.659f, 0.372f), (1f, 1f)];
	private static readonly Color BackerColor = new(0.5569f, 0.0353f, 0.2196f);
	private static readonly (float, float)[] BackerDarken = [(0.084f, 1f), (0.2387f, 0.5412f), (0.9813f, 0.1255f)];
	private static readonly (float, Color)[] ShockwaveFade = [(0.1413f, Colors.White), (0.988f, new Color(0.8196f, 0.4f, 0.5098f, 0f))];
	private static readonly (float, Color)[] GlowFade =
	[
		(0f, new Color(0.7451f, 1f, 0.1529f)),
		(0.136f, new Color(0.3059f, 0.8078f, 0.1216f)),
		(0.444f, new Color(0.8196f, 0.0706f, 0.0863f)),
		(0.9627f, new Color(0.2667f, 0.0078f, 0.0471f, 0f))
	];
	private static readonly (float, Color)[] TargetMoteFade = [(0.084f, Colors.White), (0.9813f, new Color(0.1255f, 0.1255f, 0.1255f, 0.1961f))];

	private static readonly (float, float)[] LaunchErosion = [(0.1081f, -0.01f), (0.4884f, 0.2637f), (0.8209f, 0.592f), (1f, 1f)];
	private static readonly (float, float)[] LaunchSpeed = [(0.0106f, 490.05f), (0.1153f, 398.57f), (0.2003f, 199.29f), (0.3719f, 68.61f), (0.9985f, 0f)];
	private static readonly (float, Vector2)[] LaunchBeamGrow =
	[
		(0.0091f, new Vector2(0.6368f, 1f)),
		(0.1093f, new Vector2(0.8806f, 1f)),
		(0.2336f, new Vector2(0.9851f, 1.0838f)),
		(0.3968f, new Vector2(1.0299f, 1.1786f)),
		(1f, new Vector2(1.1634f, 1.2563f))
	];
	private static readonly (float, Vector2)[] LaunchBackdropGrow =
	[
		(0.0091f, new Vector2(0.6368f, 1f)),
		(0.1093f, new Vector2(0.8806f, 1f)),
		(0.2336f, new Vector2(0.9851f, 1.0838f)),
		(0.3968f, new Vector2(1.0299f, 1.1786f)),
		(1f, new Vector2(1.275f, 1.3959f))
	];
	private static readonly (float, Color)[] LaunchBackdropFade =
	[
		(0.0187f, new Color(0.8431f, 1f, 0.3137f)),
		(0.1267f, new Color(0.4588f, 0.8039f, 0.1961f)),
		(0.232f, new Color(0.1529f, 1f, 0.1529f)),
		(0.3547f, new Color(0.5961f, 0.0667f, 0.0784f)),
		(0.9765f, new Color(0.5451f, 0.1098f, 0.1098f, 0f))
	];
	private static readonly Color LaunchBackdropColor = new(0.84f, 0.84f, 0.84f, 0.67f);
	private static readonly Color LaunchBeamColor = new(0.5922f, 1f, 0.3412f);
	private static readonly Color LaunchGlowColor = new(0.2f, 1f, 0.1451f, 0.71f);

	private static readonly (float, float)[] BackdropWidth = [(0.0015f, 1.7624f), (0.1366f, 1.4994f), (0.2698f, 1.3874f), (0.415f, 0.8744f), (0.9939f, 0.6554f)];
	private static readonly Color BackdropColor = new(0.0392f, 0f, 0.0196f, 0.45f);
	private static readonly (float, float)[] TrailMainWidth = [(0.0015f, 0.25f), (0.0778f, 1.1414f), (0.1945f, 0.8587f), (0.412f, 0.7477f), (0.6276f, 0.6363f), (0.997f, 0.351f)];
	private static readonly (float, float)[] TrailMainScroll = [(0f, -2.5f), (0.091f, -2.0522f), (0.1639f, -1.107f), (0.4962f, -0.2985f), (1f, -0.0746f)];
	private static readonly (float, float)[] TrailMainErosion = [(0.0061f, -0.0299f), (0.3748f, 0.1294f), (0.5632f, 0.6096f), (1f, 1.01f)];
	private static readonly (float, float)[] TrailSecondWidth = [(0.0015f, 0.25f), (0.1337f, 1.0641f), (0.997f, 0.8859f)];
	private static readonly (float, float)[] TrailSecondErosion = [(0.2025f, 0.02f), (0.905f, 0.7533f)];
	private static readonly (float, float)[] TrailFlashWidth = [(0.0015f, 0.25f), (0.0778f, 1.1414f), (0.1945f, 0.8587f), (0.4195f, 0.5614f), (0.9939f, 0.25f)];
	private static readonly (float, float)[] ZipScroll = [(0f, -1.9502f), (0.1f, -1.6f), (0.2f, -0.9f), (0.5f, -0.25f), (1f, -0.0697f)];
	// 原版是 11 个关键帧的闪烁曲线，这里取其起落与两次回闪。
	private static readonly (float, float)[] ZipFlicker = [(0f, 0f), (0.0691f, 1f), (0.3f, 0.45f), (0.45f, 1f), (0.7f, 0.4f), (0.9896f, 0f)];
	private static readonly (float, float)[] MoteSpeed = [(0.0091f, 401.99f), (0.1113f, 351.07f), (0.2706f, 176.88f), (0.4418f, 75.04f), (0.6646f, 32.16f), (0.997f, 16.08f)];
	private static readonly (float, float)[] MoteShrink = [(0.0744f, 1.0149f), (0.2134f, 0.7019f), (0.4227f, 0.414f), (1f, 0.2123f)];
	private static readonly (float, Color)[] MoteFade =
	[
		(0.0443f, new Color(0.8824f, 1f, 0.2863f)),
		(0.3103f, new Color(1f, 0.2627f, 0.2745f, 0.7255f)),
		(0.9791f, new Color(1f, 0.098f, 0.1098f, 0f))
	];

	private readonly HextechVfxTimeline _timeline = new();
	private readonly Random _random = new();
	private readonly Node2D _root;
	private readonly Vector2 _from;
	private readonly Vector2 _to;
	private readonly Vector2 _direction;
	private readonly float _unit;
	private readonly float _targetUnit;

	private HextechCircleOfDeathRig(Node2D root, Vector2 from, Vector2 to, float unit, float targetUnit)
	{
		_root = root;
		_from = from;
		_to = to;
		_direction = from.DirectionTo(to);
		_unit = unit;
		_targetUnit = targetUnit;
		// 轨道按原版各发射器的绘制次序（pass）从下到上建立。
		AddBacker();
		AddBeamBackdrop();
		AddDarkShockwave();
		AddTargetGlow();
		AddDirectionMotes();
		AddLaunchBackdrop();
		AddTargetMotes();
		AddLaunchBeam();
		AddShockwave();
		AddTrailMain();
		AddTrailSecond(additive: false);
		AddTrailSecond(additive: true);
		AddLaunchFlash();
		AddLaunchGlow();
		AddTargetFlash();
		AddZipFlash(delay: 0.1f, halfWidthUnits: 32f);
		AddZipFlash(delay: 0.2f, halfWidthUnits: 24f);
		AddTrailFlash();
	}

	/// <summary>全部轨道播完的秒数。</summary>
	internal float Duration => _timeline.Duration;

	/// <summary>
	/// 在 <paramref name="root"/> 里建演出，<paramref name="from"/>、<paramref name="to"/> 是施法者与目标在 <paramref name="root"/> 坐标系里的位置。
	/// <paramref name="unit"/> 是光束与出手端每原版单位的像素数，<paramref name="targetUnit"/> 是目标身上爆发的每单位像素数。
	/// 两点重合或贴图全部缺失时返回 null。
	/// </summary>
	internal static HextechCircleOfDeathRig? TryCreate(Node2D root, Vector2 from, Vector2 to, float unit, float targetUnit)
	{
		if (from.DistanceSquaredTo(to) < 1f)
		{
			return null;
		}

		HextechCircleOfDeathRig rig = new(root, from, to, unit, targetUnit);
		return rig.Duration > 0f ? rig : null;
	}

	internal void Apply(float time)
	{
		_timeline.Apply(time);
	}

	private static string Tex(string name)
	{
		return HextechAssets.CircleOfDeathEffectImages + name + ".png";
	}

	private HextechVfxLayer? Layer(string name, string texture, bool additive, string? mult = null, string? erosion = null, string? palette = null)
	{
		return HextechVfxLayer.TryCreate(
			_root,
			name,
			Tex(texture),
			additive,
			mult == null ? null : Tex(mult),
			erosion == null ? null : Tex(erosion),
			palette == null ? null : Tex(palette));
	}

	private float RandomAngle()
	{
		return (float)(_random.NextDouble() * Mathf.Tau);
	}

	// ---- 目标身上：Kiwi_CircleofDeath_Target ----

	private void PlaceBurst(HextechVfxLayer layer, float radiusUnits, float scale, float rotation)
	{
		float diameter = radiusUnits * 2f * _targetUnit * scale;
		layer.Place(_to, diameter, diameter, rotation);
	}

	private void AddBacker()
	{
		float rotation = RandomAngle();
		_timeline.Add(
			Layer("Backer", "common_ball32_02", additive: false, erosion: "augment_bladewaltz_shape7b", palette: "augment_circleofdeath_color1"),
			TargetDelay,
			0.5f,
			(layer, life, _) =>
			{
				PlaceBurst(layer, 52f, HextechVfxCurve.At(BurstGrow, life), rotation);
				layer.SetPaletteRow(HextechVfxCurve.At(PaletteRowBurst, life));
				layer.SetErosion(HextechVfxCurve.At(BurstErosion, life), 0.35f);
				float darken = HextechVfxCurve.At(BackerDarken, life);
				layer.Sprite.Modulate = new Color(BackerColor.R * darken, BackerColor.G * darken, BackerColor.B * darken);
			});
	}

	private void AddDarkShockwave()
	{
		float rotation = RandomAngle();
		_timeline.Add(
			Layer("DarkShockwave", "augment_circleofdeath2_alpha1", additive: false, erosion: "augment_circleofdeath2_alpha1b", palette: "augment_circleofdeath_color1"),
			TargetDelay,
			0.55f,
			(layer, life, _) =>
			{
				PlaceBurst(layer, 52f, HextechVfxCurve.At(BurstGrow, life), rotation);
				layer.SetPaletteRow(HextechVfxCurve.At(PaletteRowBurst, life));
				layer.SetErosion(HextechVfxCurve.At(DarkShockwaveErosion, life));
				float darken = HextechVfxCurve.At(BackerDarken, life);
				layer.Sprite.Modulate = new Color(BackerColor.R * darken, BackerColor.G * darken, BackerColor.B * darken);
			});
	}

	private void AddTargetGlow()
	{
		_timeline.Add(
			Layer("GlowSubtle", "common_ball32_02", additive: true, erosion: "augment_bladewaltz_shape7b"),
			TargetDelay,
			0.45f,
			(layer, life, _) =>
			{
				PlaceBurst(layer, 60f, HextechVfxCurve.At(FlashGrow, life), 0f);
				layer.SetErosion(HextechVfxCurve.At(BurstErosion, life), 0.35f);
				layer.Sprite.Modulate = HextechVfxCurve.At(GlowFade, life);
			});
	}

	private void AddTargetMotes()
	{
		for (int i = 0; i < TargetMoteCount; i++)
		{
			// 原版每秒约 4 颗（带随机）、发射 0.5 秒：从半径 32 的球面沿径向以 350 的初速、8 的阻尼迸出。
			float angle = RandomAngle();
			Vector2 outward = Vector2.FromAngle(angle);
			_timeline.Add(
				Layer($"Mote{i + 1}", "augment_circleofdeath2_alpha2", additive: false, palette: "augment_circleofdeath_color1"),
				TargetDelay + i * 0.17f,
				0.25f,
				(layer, life, age) =>
				{
					float travel = 32f + 350f / 8f * (1f - MathF.Exp(-8f * age));
					float size = 15f * 2f * _targetUnit * HextechVfxCurve.At(TargetMoteGrow, life);
					layer.Place(_to + outward * travel * _targetUnit, size, size, angle + Mathf.Pi * 0.5f);
					layer.SetPaletteRow(HextechVfxCurve.At(PaletteRowBurst, life));
					layer.Sprite.Modulate = HextechVfxCurve.At(TargetMoteFade, life);
				});
		}
	}

	private void AddShockwave()
	{
		float rotation = RandomAngle();
		_timeline.Add(
			Layer("Shockwave", "annie_base_shockwave", additive: false, palette: "augment_circleofdeath_color1"),
			TargetDelay,
			0.325f,
			(layer, life, _) =>
			{
				PlaceBurst(layer, 40f, HextechVfxCurve.At(ShockwaveGrow, life), rotation);
				layer.SetPaletteRow(HextechVfxCurve.At(PaletteRowBurst, life));
				layer.Sprite.Modulate = HextechVfxCurve.At(ShockwaveFade, life);
			});
	}

	private void AddTargetFlash()
	{
		float rotation = RandomAngle();
		_timeline.Add(
			Layer("Flash", "augment_circleofdeath_alpha", additive: true, palette: "augment_circleofdeath_color2"),
			TargetDelay,
			0.075f,
			(layer, life, _) =>
			{
				PlaceBurst(layer, 60f, HextechVfxCurve.At(FlashGrow, life), rotation);
				layer.SetPaletteRow(HextechVfxCurve.At(PaletteRowFlash, life));
				layer.Sprite.Modulate = Colors.White;
			});
	}

	// ---- 出手端：Kiwi_CircleofDeath_DamageBeam 的 launch_* 与 dir_motes ----

	/// <summary>
	/// 出手端的射线片：底边在施法者前方 <paramref name="forwardUnits"/> 单位处，贴图顶端朝目标伸出去。
	/// </summary>
	private void PlaceLaunch(HextechVfxLayer layer, float forwardUnits, float halfWidthUnits, float halfLengthUnits)
	{
		layer.Place(
			_from + _direction * (forwardUnits + halfLengthUnits) * _unit,
			halfWidthUnits * 2f * _unit,
			halfLengthUnits * 2f * _unit,
			_direction.Angle() + Mathf.Pi * 0.5f);
	}

	private void AddLaunchBackdrop()
	{
		_timeline.Add(
			Layer("LaunchBackdrop", "augment_circleofdeath_alpha2", additive: false, mult: "augment_chauffeur_shape5", erosion: "augment_circleofdeath_alpha1b"),
			0f,
			0.3f,
			(layer, life, _) =>
			{
				Vector2 grow = HextechVfxCurve.At(LaunchBackdropGrow, life);
				PlaceLaunch(layer, 0f, 40f * grow.X, 125f * grow.Y);
				layer.SetErosion(HextechVfxCurve.At(LaunchErosion, life));
				layer.Sprite.Modulate = LaunchBackdropColor * HextechVfxCurve.At(LaunchBackdropFade, life);
			});
	}

	private void AddLaunchBeam()
	{
		const float Life = 0.2f;
		_timeline.Add(
			Layer("LaunchBeam", "augment_circleofdeath_trail_alpha5", additive: true, erosion: "augment_circleofdeath_alpha1b", palette: "augment_circleofdeath_color"),
			0f,
			Life,
			(layer, life, _) =>
			{
				Vector2 grow = HextechVfxCurve.At(LaunchBeamGrow, life);
				PlaceLaunch(layer, HextechVfxCurve.Integral(LaunchSpeed, life) * Life, 28f * grow.X, 100f * grow.Y);
				layer.SetPaletteRow(HextechVfxCurve.At(PaletteRowLaunch, life));
				layer.SetErosion(HextechVfxCurve.At(LaunchErosion, life));
				layer.Sprite.Modulate = LaunchBeamColor with { A = Mathf.Clamp(life / 0.1013f, 0f, 1f) };
			});
	}

	private void AddLaunchFlash()
	{
		// 原版寿命 0.012 秒（不足一帧）；这里取 0.02 秒，60 帧下正好闪一帧。
		_timeline.Add(
			Layer("LaunchFlash", "augment_circleofdeath_alpha4", additive: true, palette: "augment_circleofdeath_color"),
			0f,
			0.02f,
			(layer, life, _) =>
			{
				// 一闪而过的长条从施法者身后 55 单位处起，最长 640 单位；不越过目标。
				PlaceLaunch(layer, -55f, 100f, Math.Min(320f, (_from.DistanceTo(_to) / _unit + 55f) * 0.5f));
				layer.SetPaletteRow(1f);
				layer.Sprite.Modulate = Colors.White with { A = 1f - Mathf.Clamp((life - 0.2269f) / 0.75f, 0f, 1f) };
			});
	}

	private void AddLaunchGlow()
	{
		_timeline.Add(
			Layer("LaunchGlowLinger", "augment_circleofdeath_alpha5", additive: true, palette: "augment_circleofdeath_color"),
			0f,
			0.15f,
			(layer, life, age) =>
			{
				PlaceLaunch(layer, 600f * age, 15f * Mathf.Lerp(0.8756f, 1.4f, life), 105f * Mathf.Lerp(1f, 1.65f, life));
				layer.SetPaletteRow(1f - life);
				layer.Sprite.Modulate = LaunchGlowColor with { A = LaunchGlowColor.A * (1f - Mathf.Clamp((life - 0.3924f) / 0.584f, 0f, 1f)) };
			});
	}

	private void AddDirectionMotes()
	{
		Vector2 side = _direction.Orthogonal();
		for (int i = 0; i < DirectionMoteCount; i++)
		{
			// 原版每秒 15 颗、发射 0.5 秒，出生在前方 35 单位处半径 42 的球内，沿连线减速飞出。
			float life = 0.3f * (0.7f + 0.3f * (float)_random.NextDouble());
			float along = ((float)_random.NextDouble() * 2f - 1f) * 42f;
			float across = ((float)_random.NextDouble() * 2f - 1f) * 42f;
			Vector2 origin = _from + (_direction * (MoteStartUnits + along) + side * across) * _unit;
			_timeline.Add(
				Layer($"DirMote{i + 1}", "augment_ultimatebackup_shape", additive: true),
				0.05f + i / 15f,
				life,
				(layer, progress, _) =>
				{
					float shrink = HextechVfxCurve.At(MoteShrink, progress);
					layer.Place(
						origin + _direction * HextechVfxCurve.Integral(MoteSpeed, progress) * life * _unit,
						10f * 2f * _unit * shrink,
						18f * 2f * _unit * shrink,
						_direction.Angle() + Mathf.Pi * 0.5f);
					layer.Sprite.Modulate = HextechVfxCurve.At(MoteFade, progress);
				});
		}
	}

	// ---- 连线：Kiwi_CircleofDeath_DamageBeam 的 trail_* ----

	private Vector2 BeamStart => _from + _direction * BeamStartUnits * _unit;

	private float BeamLengthUnits => BeamStart.DistanceTo(_to) / _unit;

	/// <summary>把光束图层拉在出手端与目标之间：贴图顶端在出手端，宽度按半宽与曲线给出。</summary>
	private void PlaceBeam(HextechVfxLayer layer, float halfWidthUnits)
	{
		Vector2 start = BeamStart;
		layer.Place(
			start.Lerp(_to, 0.5f),
			halfWidthUnits * 2f * _unit,
			start.DistanceTo(_to),
			_direction.Angle() - Mathf.Pi * 0.5f);
	}

	private void AddBeamBackdrop()
	{
		// 原版每 1800 单位铺一遍烟雾贴图，以每秒 0.85 的速度推向目标。
		float offset = (float)_random.NextDouble();
		_timeline.Add(
			Layer("TrailWispyBackdrop", "fiddlesticks_base_w_smokey_beam", additive: false, mult: "augment_circleofdeath_trail_alpha"),
			0.08f,
			0.32f,
			(layer, life, age) =>
			{
				PlaceBeam(layer, 24f * HextechVfxCurve.At(BackdropWidth, life));
				layer.SetTiling(new Vector2(1f, BeamLengthUnits / 1800f));
				layer.SetScroll(new Vector2(0f, offset - 0.85f * age));
				layer.Sprite.Modulate = BackdropColor with { A = BackdropColor.A * (1f - Mathf.Clamp((life - 0.5228f) / 0.4707f, 0f, 1f)) };
			});
	}

	private void AddTrailMain()
	{
		const float Life = 0.3f;
		float offset = (float)_random.NextDouble();
		_timeline.Add(
			Layer(
				"TrailMain",
				"augment_circleofdeath_trail_alpha1",
				additive: false,
				mult: "augment_circleofdeath_trail_alpha",
				erosion: "augment_circleofdeath_trail_alpha1c",
				palette: "augment_circleofdeath_color"),
			0.08f,
			Life,
			(layer, life, _) =>
			{
				PlaceBeam(layer, 24f * HextechVfxCurve.At(TrailMainWidth, life));
				layer.SetTiling(new Vector2(1f, BeamLengthUnits / 500f));
				layer.SetScroll(new Vector2(0f, offset + HextechVfxCurve.Integral(TrailMainScroll, life) * Life));
				layer.SetPaletteRow(HextechVfxCurve.At(PaletteRowTrail, life));
				layer.SetErosion(HextechVfxCurve.At(TrailMainErosion, life));
				layer.Sprite.Modulate = Colors.White;
			});
	}

	private void AddTrailSecond(bool additive)
	{
		_timeline.Add(
			Layer(
				additive ? "TrailMainAdd" : "TrailMain2",
				"augment_circleofdeath_trail_alpha8",
				additive,
				mult: "augment_circleofdeath_trail_alpha1d",
				erosion: "augment_circleofdeath_trail_alpha9"),
			0.025f,
			0.3f,
			(layer, life, age) =>
			{
				PlaceBeam(layer, 32f * HextechVfxCurve.At(TrailSecondWidth, life));
				layer.SetMult(new Vector2(0f, -0.5f * age));
				layer.SetErosion(HextechVfxCurve.At(TrailSecondErosion, life));
				float alpha = (additive ? 0.5f : 1f) * (1f - Mathf.Clamp((life - 0.3307f) / 0.6453f, 0f, 1f));
				layer.Sprite.Modulate = Colors.White with { A = alpha };
			});
	}

	private void AddTrailFlash()
	{
		_timeline.Add(
			Layer("TrailFlash", "augment_circleofdeath_trail_alpha2", additive: true, palette: "augment_circleofdeath_color1"),
			0.045f,
			0.08f,
			(layer, life, _) =>
			{
				PlaceBeam(layer, 40f * HextechVfxCurve.At(TrailFlashWidth, life));
				layer.SetPaletteRow(HextechVfxCurve.At(PaletteRowFlash, life));
				layer.Sprite.Modulate = Colors.White with { A = 1f - Mathf.Clamp((life - 0.0691f) / 0.9205f, 0f, 1f) };
			});
	}

	private void AddZipFlash(float delay, float halfWidthUnits)
	{
		const float Life = 0.23f;
		float offset = (float)_random.NextDouble();
		_timeline.Add(
			Layer(
				"TrailZipFlash",
				"augment_circleofdeath_trail_alpha3",
				additive: true,
				mult: "augment_circleofdeath_trail_alpha4",
				palette: "augment_circleofdeath_color1"),
			delay,
			Life,
			(layer, life, _) =>
			{
				PlaceBeam(layer, halfWidthUnits);
				layer.SetScroll(new Vector2(0f, offset + HextechVfxCurve.Integral(ZipScroll, life) * Life));
				layer.SetPaletteRow(HextechVfxCurve.At(PaletteRowBurst, life));
				layer.Sprite.Modulate = Colors.White with { A = HextechVfxCurve.At(ZipFlicker, life) };
			});
	}
}
