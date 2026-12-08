using Godot;

namespace HextechRunes;

/// <summary>
/// 米凯尔的祝福净化单个目标的一次性演出。原版海克斯大乱斗里升级后的米凯尔的祝福借用米利欧大招（生命暖流）的粒子，
/// 这里按其基础皮肤的四个系统重建落在单个受益者身上的部分：<c>Milio_Base_R_AoE</c> 的地面符文与辉光（缩到目标脚下）、
/// <c>Milio_Base_R_Tar</c> 的光柱、收拢金环、上升光斑与落地彩环、<c>Milio_Base_R_Tar_Chest</c> 的胸口净化光环与碎片、
/// <c>Milio_Base_R_Tenacity</c> 的脚下余晖与上飘闪粉。主色暖金橙，尾端转青绿。只依赖 Godot，整个演出是时间的纯函数。
/// </summary>
/// <remarks>
/// 与原版的出入：原版地面符文是以施法者为圆心、覆盖整个技能范围的一个大圆，这里每个目标脚下各一个；
/// 三道收拢的螺旋环在原版是绕着角色的螺旋网格，这里用三个压扁的光环代替，远半圈画在身后、近半圈画在身前；原版给角色模型整体染色的两个发射器未重建；
/// 余晖在原版随 3 秒的韧性增益持续，这里固定播 <see cref="AfterglowSeconds"/> 秒。
/// </remarks>
internal sealed class HextechMikaelsBlessingRig
{
	private const float AfterglowSeconds = 2f;
	private const int EmberCount = 20;
	private const int SparkleCount = 12;
	private const int LingerShardCount = 7;
	// 聚光贴图本身很暗（峰值约 0.15），原版靠多层叠加与泛光提亮；这里直接乘上去。
	private const float SpotlightBoost = 2.5f;

	private static readonly (float, float)[] SigilReveal = [(0f, 1f), (0.2f, 0f), (1f, 0f)];
	private static readonly (float, float)[] SigilUnderlayReveal = [(0f, 1f), (0.2f, 0f), (0.9f, 0f), (1f, 1f)];
	private static readonly Color SigilUnderlayColor = new(0.1686f, 0.1098f, 0.0549f);
	private static readonly (float, Color)[] SigilFade =
	[
		(0f, new Color(1f, 0.9216f, 0.5216f)),
		(0.3f, new Color(1f, 0.7608f, 0.3765f)),
		(0.6f, new Color(1f, 0.6431f, 0.3333f, 0.502f)),
		(1f, new Color(1f, 0.4902f, 0.2353f, 0f))
	];
	private static readonly (float, float)[] SigilGlowFade = [(0f, 0f), (0.2f, 1f), (0.5f, 0.3f), (1f, 0f)];
	private static readonly (float, Color)[] FloorGlowFade =
	[
		(0f, new Color(1f, 0.9373f, 0.4353f, 0f)),
		(0.15f, new Color(1f, 0.8353f, 0.3294f)),
		(0.6f, new Color(0.6196f, 0.302f, 0.2f, 0.1098f)),
		(1f, new Color(0.1176f, 0.0588f, 0.0588f, 0f))
	];
	private static readonly (float, float)[] ShockwaveGrow = [(0f, 0f), (0.25f, 1.6036f), (1f, 2.2f)];
	private static readonly (float, Color)[] ShockwaveFade =
	[
		(0f, new Color(1f, 1f, 1f, 0.5f)),
		(0.2f, new Color(1f, 0.7765f, 0.3843f)),
		(0.5f, new Color(1f, 0.6392f, 0.2745f, 0.502f)),
		(1f, new Color(1f, 0.4392f, 0.1608f, 0f))
	];
	private static readonly Color EndRingColor = new(1f, 0.98f, 0.76f);
	private static readonly (float, float)[] EndRingFade = [(0f, 0f), (0.2f, 1f), (1f, 0f)];
	private static readonly (float, float)[] PulseFade = [(0f, 0f), (0.5f, 1f), (1f, 0f)];
	private static readonly (float, float)[] AfterglowRingGrow = [(0f, 0.5f), (0.2f, 0.8f), (1f, 1.2f)];
	private static readonly (float, Color)[] AfterglowRingLargeFade =
	[
		(0f, new Color(1f, 0.949f, 0.3882f, 0f)),
		(0.2f, new Color(0.4039f, 1f, 0.6745f)),
		(1f, new Color(0.4f, 0.8706f, 1f, 0f))
	];
	private static readonly (float, Color)[] AfterglowRingSmallFade =
	[
		(0f, new Color(1f, 0.949f, 0.3882f, 0f)),
		(0.2f, new Color(1f, 0.7412f, 0.4196f)),
		(1f, new Color(0.4039f, 1f, 0.6745f, 0f))
	];

	private static readonly (float, float)[] SpotlightImpactWidth = [(0.1f, 1.3f), (0.18f, 0.5f), (1f, 0.2f)];
	private static readonly (float, Color)[] SpotlightImpactFade =
	[
		(0f, new Color(1f, 0.4902f, 0.149f, 0f)),
		(0.1f, new Color(1f, 0.4902f, 0.149f)),
		(0.5f, new Color(0.9176f, 1f, 0.149f)),
		(1f, new Color(0.3804f, 1f, 0.6588f, 0f))
	];
	private static readonly (float, float)[] SpotlightSubtleWidth = [(0f, 0f), (0.15f, 0.5f), (1f, 1.4f)];
	private static readonly (float, Color)[] SpotlightSubtleFade =
	[
		(0f, new Color(0.9922f, 1f, 0.4039f, 0f)),
		(0.1f, new Color(1f, 0.851f, 0.3961f)),
		(1f, new Color(1f, 0f, 0f, 0f))
	];
	private static readonly (float, float)[] ConvergeWidth = [(0f, 4f), (0.3f, 1f), (0.5f, 0.5f), (1f, 0.2f)];
	private static readonly (float, Color)[] ConvergeFade =
	[
		(0.2f, new Color(1f, 0.9529f, 0.4235f)),
		(0.6f, new Color(1f, 0.702f, 0.2196f, 0.298f)),
		(1f, new Color(1f, 0.42f, 0.08f, 0f))
	];
	private static readonly (float, Vector2)[] EmberStretch =
	[
		(0f, new Vector2(0.5f, 0.1f)),
		(0.075f, new Vector2(1f, 0.3f)),
		(0.2f, new Vector2(1.2f, 2f)),
		(1f, new Vector2(0.1f, 0.1f))
	];
	private static readonly (float, Color)[] EmberFade =
	[
		(0.1f, new Color(1f, 0.9176f, 0.6078f)),
		(0.3f, new Color(1f, 0.8118f, 0.549f)),
		(1f, new Color(1f, 0f, 0f, 0f))
	];
	private static readonly (float, Vector2)[] CleanseStretch =
	[
		(0f, new Vector2(0.5f, 0.75f)),
		(0.2f, new Vector2(1f, 1.1f)),
		(1f, new Vector2(1.2f, 3f))
	];
	private static readonly (float, Color)[] CleanseSmallFade =
	[
		(0f, new Color(1f, 0.949f, 0.549f)),
		(0.5f, new Color(1f, 0.6902f, 0.3804f)),
		(1f, new Color(1f, 0.5098f, 0.3882f))
	];
	private static readonly (float, Color)[] CleanseLargeFade =
	[
		(0f, new Color(1f, 0.6902f, 0.3804f)),
		(0.1f, new Color(0.4353f, 1f, 0.2627f)),
		(0.5f, new Color(1f, 0.9529f, 0.4f))
	];
	private static readonly (float, Color)[] CleanseRainbowFade =
	[
		(0.2f, Colors.White),
		(0.5f, new Color(1f, 0.8275f, 0.3098f, 0.8f)),
		(1f, new Color(0.2549f, 1f, 0.6039f, 0f))
	];
	private static readonly Color CleanseBackingColor = new(0.1176f, 0.1176f, 0.1176f, 0.5f);
	private static readonly (float, float)[] CleanseBackingFade = [(0f, 1f), (0.2f, 0.73f), (1f, 0f)];
	private static readonly (float, float)[] ShardGrow = [(0f, 0.8f), (0.3417f, 1.2f), (1f, 0f)];
	private static readonly (float, Color)[] ShardLingerFade =
	[
		(0.2f, new Color(0.5412f, 1f, 0.8627f)),
		(0.5f, new Color(1f, 0.7608f, 0.3451f)),
		(1f, new Color(1f, 0.2235f, 0.2235f, 0f))
	];
	private static readonly Color ShardBurstColor = new(1f, 0.8588f, 0.2941f);
	private static readonly (float, float)[] SparkleGrow = [(0f, 0.5f), (0.2f, 1f), (0.6f, 0.8f), (1f, 0f)];
	private static readonly Color SparkleColor = new(1f, 0.7529f, 0.4471f);

	private readonly HextechVfxTimeline _timeline = new();
	private readonly Random _random = new();
	private readonly Node2D _ground;
	private readonly Node2D _behind;
	private readonly Node2D _body;
	private readonly float _unit;
	private readonly float _footprint;
	private readonly float _bodyHeight;

	private HextechMikaelsBlessingRig(Node2D behindRoot, Node2D frontRoot, float unit, float bodyHeight)
	{
		_ground = new Node2D
		{
			Name = "Ground",
			Scale = new Vector2(1f, HextechVfxUnits.GroundSquash)
		};
		behindRoot.AddChild(_ground);
		_behind = behindRoot;
		_body = frontRoot;
		_unit = unit;
		_footprint = HextechVfxUnits.ChampionWidth * unit;
		_bodyHeight = bodyHeight;
		// 轨道按原版各发射器的绘制次序（pass）从下到上建立；地面与身体分属两个根节点。
		AddSigil();
		AddAfterglow();
		AddFloorShockwaves();
		AddEndRing();
		AddSpotlights();
		AddConvergingRings();
		AddChestCleanse();
		AddEmbers();
		AddShards();
		AddSparkles();
	}

	/// <summary>全部轨道播完的秒数。</summary>
	internal float Duration => _timeline.Duration;

	/// <summary>
	/// <paramref name="behindRoot"/> 画在目标身后，<paramref name="frontRoot"/> 画在目标身前，两者原点都在目标脚下。
	/// <paramref name="unit"/> 是每原版单位的像素数，<paramref name="bodyHeight"/> 是目标身高（像素）。贴图全部缺失时返回 null。
	/// </summary>
	internal static HextechMikaelsBlessingRig? TryCreate(Node2D behindRoot, Node2D frontRoot, float unit, float bodyHeight)
	{
		HextechMikaelsBlessingRig rig = new(behindRoot, frontRoot, unit, bodyHeight);
		return rig.Duration > 0f ? rig : null;
	}

	internal void Apply(float time)
	{
		_timeline.Apply(time);
	}

	private static string Tex(string name)
	{
		return HextechAssets.MikaelsBlessingEffectImages + name + ".png";
	}

	private HextechVfxLayer? GroundLayer(string name, string texturePath, bool additive, string? mult = null, string? erosion = null)
	{
		return HextechVfxLayer.TryCreate(_ground, name, texturePath, additive, mult == null ? null : Tex(mult), erosion == null ? null : Tex(erosion));
	}

	private HextechVfxLayer? BodyLayer(string name, string texture, bool additive, string? erosion = null, int atlas = 1)
	{
		return HextechVfxLayer.TryCreate(_body, name, Tex(texture), additive, erosionPath: erosion == null ? null : Tex(erosion), columns: atlas, rows: atlas);
	}

	private float Rand(float min, float max)
	{
		return min + (float)_random.NextDouble() * (max - min);
	}

	private Vector2 Chest => new(0f, -_bodyHeight * 0.55f);

	private static void PlaceRound(HextechVfxLayer layer, float radius, float rotation = 0f)
	{
		layer.Place(Vector2.Zero, radius * 2f, radius * 2f, rotation);
	}

	// ---- 地面：Milio_Base_R_AoE 的符文与辉光 ----

	private void AddSigil()
	{
		// 原版符文半径 800 单位、地面辉光半径 350 单位，覆盖整个技能范围；这里缩到目标脚下，两者比例不变。
		// 符文图案只画到贴图半径的七成左右，取脚下宽度作半径，图案才露在身体两侧。
		float sigilRadius = _footprint;
		string rune = HextechAssets.MikaelsBlessingAoeRunePath;
		_timeline.Add(
			GroundLayer("FloorSigil2", rune, additive: false, mult: "milio_base_particles_1_51", erosion: "global_item_elixirofiron_darkglow"),
			0f,
			0.8f,
			(layer, life, age) =>
			{
				PlaceRound(layer, sigilRadius);
				layer.SetMult(new Vector2(0.1f, -0.1f) * age);
				layer.SetErosion(HextechVfxCurve.At(SigilUnderlayReveal, life), 0.1f);
				layer.Sprite.Modulate = SigilUnderlayColor with { A = 1f - Mathf.Clamp((life - 0.6f) / 0.4f, 0f, 1f) };
			});
		_timeline.Add(
			GroundLayer("FloorSigil3", rune, additive: true, erosion: "global_item_elixirofiron_darkglow"),
			0f,
			0.6f,
			(layer, life, _) =>
			{
				PlaceRound(layer, sigilRadius);
				layer.SetErosion(HextechVfxCurve.At(SigilReveal, life), 0.1f);
				layer.Sprite.Modulate = HextechVfxCurve.At(SigilFade, life);
			});
		_timeline.Add(
			GroundLayer("FloorSigilGlow1", rune, additive: true, mult: "global_item_elixirofiron_darkglow"),
			0f,
			0.2f,
			(layer, life, _) =>
			{
				PlaceRound(layer, sigilRadius);
				layer.Sprite.Modulate = new Color(1f, 0.88f, 0.4f, HextechVfxCurve.At(SigilGlowFade, life));
			});
		_timeline.Add(
			GroundLayer("FloorGlow", Tex("milio_base_bigglow02_02"), additive: true),
			0f,
			2f,
			(layer, life, _) =>
			{
				PlaceRound(layer, sigilRadius * 350f / 800f);
				Color color = HextechVfxCurve.At(FloorGlowFade, life);
				layer.Sprite.Modulate = color with { A = color.A * 0.52f };
			});
	}

	// ---- 地面：Milio_Base_R_Tenacity 的余晖 ----

	private void AddAfterglow()
	{
		AddAfterglowPulses("GroundGlowLarge", "aura_self", perSecond: 3f, delay: 0f, life: 0.6f, (layer, progress, radius) =>
		{
			PlaceRound(layer, radius * _unit);
			layer.Sprite.Modulate = new Color(1f, 0.44f, 0.16f, HextechVfxCurve.At(PulseFade, progress));
		}, minRadius: 110f, maxRadius: 150f);
		AddAfterglowPulses("GroundGlowCore", "aura_self", perSecond: 2f, delay: 0f, life: 0.7f, (layer, progress, radius) =>
		{
			PlaceRound(layer, radius * _unit);
			layer.Sprite.Modulate = new Color(0.9882f, 1f, 0.2863f, HextechVfxCurve.At(PulseFade, progress));
		}, minRadius: 70f, maxRadius: 90f);
		AddAfterglowPulses("RingLarge", "milio_base_q_orbedge", perSecond: 3f, delay: 0.1f, life: 0.5f, (layer, progress, radius) =>
		{
			PlaceRound(layer, radius * _unit * HextechVfxCurve.At(AfterglowRingGrow, progress), layer.Sprite.Rotation);
			Color color = HextechVfxCurve.At(AfterglowRingLargeFade, progress);
			layer.Sprite.Modulate = color with { A = color.A * 0.5f };
		}, minRadius: 90f, maxRadius: 90f);
		AddAfterglowPulses("RingSmall", "milio_base_q_orbedge", perSecond: 3f, delay: 0.1f, life: 0.45f, (layer, progress, radius) =>
		{
			PlaceRound(layer, radius * _unit * HextechVfxCurve.At(AfterglowRingGrow, progress), layer.Sprite.Rotation);
			Color color = HextechVfxCurve.At(AfterglowRingSmallFade, progress);
			layer.Sprite.Modulate = color with { A = color.A * 0.6f };
		}, minRadius: 60f, maxRadius: 60f);
	}

	private void AddAfterglowPulses(
		string name,
		string texture,
		float perSecond,
		float delay,
		float life,
		Action<HextechVfxLayer, float, float> place,
		float minRadius,
		float maxRadius)
	{
		int count = Mathf.CeilToInt(AfterglowSeconds * perSecond);
		for (int i = 0; i < count; i++)
		{
			float radius = Rand(minRadius, maxRadius);
			HextechVfxLayer? layer = GroundLayer($"{name}{i + 1}", Tex(texture), additive: true);
			if (layer != null)
			{
				layer.Sprite.Rotation = Rand(0f, Mathf.Tau);
			}

			_timeline.Add(layer, delay + i / perSecond, life, (l, progress, _) => place(l, progress, radius));
		}
	}

	// ---- 地面：Milio_Base_R_Tar 的冲击波与落地彩环 ----

	private void AddFloorShockwaves()
	{
		// 原版每秒 1 个、发射 2 秒。
		for (int i = 0; i < 2; i++)
		{
			_timeline.Add(
				GroundLayer($"FloorShockwave{i + 1}", Tex("zeri_base_r_rainbowglow"), additive: true),
				i,
				0.35f,
				(layer, life, _) =>
				{
					PlaceRound(layer, 90f * _unit * HextechVfxCurve.At(ShockwaveGrow, life));
					layer.Sprite.Modulate = HextechVfxCurve.At(ShockwaveFade, life);
				});
		}
	}

	private void AddEndRing()
	{
		_timeline.Add(
			GroundLayer("EndImpactRing1", Tex("milio_base_r_flarerainbow"), additive: true),
			0f,
			1f,
			(layer, life, _) =>
			{
				PlaceRound(layer, 110f * _unit * Mathf.Lerp(1f, 1.3f, life));
				layer.Sprite.Modulate = EndRingColor with { A = HextechVfxCurve.At(EndRingFade, life) };
			});
	}

	// ---- 身体：Milio_Base_R_Tar 的光柱、收拢金环与上升光斑 ----

	private void PlaceShaft(HextechVfxLayer layer, float halfWidthUnits, float height)
	{
		layer.Place(new Vector2(0f, -height * 0.5f), halfWidthUnits * 2f * _unit, height);
	}

	private void AddSpotlights()
	{
		// 原版光柱半高 1200 / 800 单位，直通画面之外；这里取目标身高的若干倍。
		float impactHeight = _bodyHeight * 4f;
		float subtleHeight = _bodyHeight * 2.7f;
		for (int i = 0; i < 2; i++)
		{
			_timeline.Add(
				BodyLayer($"SpotlightImpact{i + 1}", "milio_spotlight", additive: true),
				i * 0.5f,
				0.7f,
				(layer, life, _) =>
				{
					PlaceShaft(layer, 100f * HextechVfxCurve.At(SpotlightImpactWidth, life), impactHeight);
					Color color = HextechVfxCurve.At(SpotlightImpactFade, life);
					layer.Sprite.Modulate = new Color(color.R * SpotlightBoost, color.G * SpotlightBoost, color.B * SpotlightBoost, color.A);
				});
		}

		for (int i = 0; i < 3; i++)
		{
			_timeline.Add(
				BodyLayer($"SpotlightSubtle{i + 1}", "milio_spotlight", additive: true),
				i / 3f,
				1f,
				(layer, life, _) =>
				{
					PlaceShaft(layer, 100f * HextechVfxCurve.At(SpotlightSubtleWidth, life), subtleHeight);
					Color color = HextechVfxCurve.At(SpotlightSubtleFade, life);
					layer.Sprite.Modulate = new Color(color.R * SpotlightBoost, color.G * SpotlightBoost, color.B * SpotlightBoost, color.A);
				});
		}
	}

	private void AddConvergingRings()
	{
		// 原版三道螺旋环（网格缩放 3、4、5）依次晚 0.05 秒出现，从 4 倍收到 0.2 倍。
		// 网格本身的半径无从得知；这里让最外一道起手时约为脚下宽度的 1.4 倍，不扫到旁边的角色。
		for (int i = 0; i < 3; i++)
		{
			float radius = _footprint * 0.07f * (3f + i);
			float height = _bodyHeight * (0.3f + 0.2f * i);
			float delay = i * 0.05f;
			// 光环绕着身体：贴图上半（远半圈）画在身后，下半（近半圈）画在身前。
			AddConvergingHalf(_behind, $"TopRing{i + 1}Far", radius, height, delay, near: false);
			AddConvergingHalf(_body, $"TopRing{i + 1}Near", radius, height, delay, near: true);
		}
	}

	private void AddConvergingHalf(Node2D parent, string name, float radius, float height, float delay, bool near)
	{
		HextechVfxLayer? layer = HextechVfxLayer.TryCreate(parent, name, Tex("milio_base_r_ring_glow"), additive: true);
		layer?.SetTiling(new Vector2(1f, 0.5f));
		layer?.SetScroll(new Vector2(0f, near ? 0.5f : 0f));
		_timeline.Add(
			layer,
			delay,
			1f,
			(l, life, _) =>
			{
				float width = radius * 2f * HextechVfxCurve.At(ConvergeWidth, life);
				float halfHeight = width * HextechVfxUnits.GroundSquash * 0.5f;
				l.Place(new Vector2(0f, -height + (near ? halfHeight : -halfHeight) * 0.5f), width, halfHeight);
				l.Sprite.Modulate = HextechVfxCurve.At(ConvergeFade, life);
			});
	}

	private void AddEmbers()
	{
		for (int i = 0; i < EmberCount; i++)
		{
			// 原版每秒 30 颗、发射 1 秒：以 800 的初速向上喷，带 200 的下坠与少量横向漂移。
			float life = 0.6f * Rand(0.6f, 1f);
			float size = 20f * Rand(0.5f, 1f);
			Vector2 origin = new(Rand(-0.35f, 0.35f) * _footprint, -Rand(0f, 0.35f) * _bodyHeight);
			float drift = Rand(-60f, 60f);
			HextechVfxLayer? layer = BodyLayer($"EmberUpwards{i + 1}", "milio_base_bokeh_hex_20", additive: true, atlas: 2);
			layer?.SetFrame(_random.Next(4), 2, 2);
			_timeline.Add(
				layer,
				i / (float)EmberCount,
				life,
				(l, progress, age) =>
				{
					Vector2 stretch = HextechVfxCurve.At(EmberStretch, progress);
					l.Place(
						origin + new Vector2(drift * age, -(800f * age - 100f * age * age)) * _unit,
						size * 2f * _unit * stretch.X,
						size * 2f * _unit * stretch.Y);
					l.Sprite.Modulate = HextechVfxCurve.At(EmberFade, progress);
				});
		}
	}

	// ---- 身体：Milio_Base_R_Tar_Chest 的胸口净化 ----

	private void PlaceCleanse(HextechVfxLayer layer, float radiusUnits, float life, float rotation)
	{
		Vector2 stretch = HextechVfxCurve.At(CleanseStretch, life);
		layer.Place(Chest, radiusUnits * 2f * _unit * stretch.X, radiusUnits * 2f * _unit * stretch.Y, rotation);
	}

	private void AddChestCleanse()
	{
		_timeline.Add(
			BodyLayer("GlowDark", "aura_self", additive: false),
			0f,
			1f,
			(layer, life, _) =>
			{
				PlaceCleanse(layer, 130f, life, 0f);
				layer.Sprite.Modulate = CleanseBackingColor with { A = CleanseBackingColor.A * HextechVfxCurve.At(CleanseBackingFade, life) };
			});
		_timeline.Add(
			BodyLayer("CleanseSmall", "milio_base_r_ring_glow", additive: true, erosion: "milio_base_r_ring_erode"),
			0f,
			0.45f,
			(layer, life, _) =>
			{
				PlaceCleanse(layer, 70f, life, 0f);
				layer.SetErosion(life);
				layer.Sprite.Modulate = HextechVfxCurve.At(CleanseSmallFade, life);
			});
		_timeline.Add(
			BodyLayer("CleanseLarge", "milio_base_r_ring_glow", additive: true, erosion: "milio_base_r_ring_erode"),
			0f,
			0.55f,
			(layer, life, _) =>
			{
				PlaceCleanse(layer, 110f, life, 0f);
				layer.SetErosion(life);
				layer.Sprite.Modulate = HextechVfxCurve.At(CleanseLargeFade, life);
			});
		for (int i = 0; i < 2; i++)
		{
			float rotation = Rand(0f, Mathf.Tau);
			_timeline.Add(
				BodyLayer($"CleanseRainbow{i + 1}", "milio_base_r_flarerainbow", additive: true),
				i * 0.5f,
				0.55f,
				(layer, life, _) =>
				{
					PlaceCleanse(layer, 130f, life, rotation);
					layer.Sprite.Modulate = HextechVfxCurve.At(CleanseRainbowFade, life);
				});
		}
	}

	private void AddShards()
	{
		// 原版两个发射器：先迸出 3 片亮金碎片，随后 0.5 秒内再飘出几片，由青转金再转红淡出。
		for (int i = 0; i < 3 + LingerShardCount; i++)
		{
			bool burst = i < 3;
			float life = Rand(0.6f, 1f);
			float size = 15f * Rand(0.6f, 1f);
			Vector2 heading = Vector2.FromAngle(Rand(0f, Mathf.Tau));
			float speed = Rand(120f, burst ? 400f : 300f);
			float spin = Rand(-3f, 3f);
			HextechVfxLayer? layer = BodyLayer(burst ? $"ShardBurst{i + 1}" : $"ShardLinger{i - 2}", "milio_base_r_bokeh_2x2", additive: true, atlas: 2);
			layer?.SetFrame(_random.Next(4), 2, 2);
			_timeline.Add(
				layer,
				burst ? i * 0.2f : (i - 3) * 0.5f / LingerShardCount,
				life,
				(l, progress, age) =>
				{
					// 迸出后很快减速，同时缓慢上飘。
					float travel = speed / 4f * (1f - MathF.Exp(-4f * age));
					float diameter = size * 2f * _unit * HextechVfxCurve.At(ShardGrow, progress);
					l.Place(Chest + (heading * travel + new Vector2(0f, -(50f * age + 10f * age * age))) * _unit, diameter, diameter, spin * age);
					l.Sprite.Modulate = burst
						? ShardBurstColor with { A = HextechVfxCurve.At(PulseFade, progress) }
						: HextechVfxCurve.At(ShardLingerFade, progress);
				});
		}
	}

	// ---- 身体：Milio_Base_R_Tenacity 的上飘闪粉 ----

	private void AddSparkles()
	{
		for (int i = 0; i < SparkleCount; i++)
		{
			// 原版延迟 0.4 秒后每秒 10 颗，以 125 的加速度上飘。
			float life = 0.8f * Rand(0.6f, 1f);
			float size = 8f * Rand(0.7f, 1.3f);
			Vector2 origin = new(Rand(-0.5f, 0.5f) * _footprint, -Rand(0.05f, 0.9f) * _bodyHeight);
			float drift = Rand(-10f, 10f);
			HextechVfxLayer? layer = BodyLayer($"SparkleLinger{i + 1}", "global_ss_cleanse_sparkle_2x2", additive: true, atlas: 2);
			layer?.SetFrame(_random.Next(4), 2, 2);
			_timeline.Add(
				layer,
				0.4f + i * (AfterglowSeconds - 0.4f) / SparkleCount,
				life,
				(l, progress, age) =>
				{
					float diameter = size * 2f * _unit * HextechVfxCurve.At(SparkleGrow, progress);
					l.Place(origin + new Vector2(drift * age, -(2f * age + 62.5f * age * age)) * _unit, diameter, diameter);
					l.Sprite.Modulate = SparkleColor;
				});
		}
	}
}
