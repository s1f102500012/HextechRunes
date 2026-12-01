using Godot;

namespace HextechRunes;

/// <summary>
/// 神圣干预落在单个玩家身上的一次性演出，按原版海克斯大乱斗 <c>Augment_ARAM_DivineIntervention_*</c> 的六个粒子系统重建：
/// <c>_Delay</c> 的天降光柱与坠落星辰（连同挂在星辰上的 <c>_Child_Delay</c> 彗尾、火花和 <c>_Child_Star</c> 两颗伴星）、
/// <c>_Indicator</c> 的地面星空圈与收拢光环、<c>_AoE</c> 的落地闪光、火花、星云烟与地面冲击、<c>_Buff</c> 的身体辉光、聚拢光点、
/// 环身光圈与结束闪光。配色金白起手、落地转青蓝紫。只依赖 Godot；整个演出是时间的纯函数，调用方每帧给出已播放秒数。
/// </summary>
/// <remarks>
/// 时间映射：原版是“延迟 2.3 秒后星辰落地，范围内友军无敌约 2.5 秒”，本模组是回合开始瞬间给全体玩家 1 层无实体，
/// 所以落下段（<c>_Delay</c>、<c>_Indicator</c> 及其子粒子）整体压到 <see cref="LandTime"/> 秒，落地之后的事件按原速播放，
/// 无敌增益段（<c>_Buff</c>）的 2.5 秒压到 <see cref="BuffSeconds"/> 秒，全程约 2.7 秒。
/// 原版圣域以落点为圆心覆盖整片范围，这里每个玩家脚下各落一颗：地面圈与光柱宽度按原版 450 单位半径缩到脚下宽度，
/// 其余发射器按英雄碰撞直径换算；坠落高度原版 800 单位，这里取 <see cref="FallTopRatio"/> 倍身高。
/// 网格发射器（宝石本体、彗核、锥形冲击、星座、护盾穹顶、地面环网格、扭曲）与给模型描边的两个发射器未重建，见贴图目录的 SOURCE.md。
/// </remarks>
internal sealed class HextechDivineInterventionRig
{
	/// <summary>原版星辰落地（落地事件触发）的时刻。</summary>
	private const float OriginalLandTime = 2.3f;
	/// <summary>本模组里星辰落地的时刻。</summary>
	private const float LandTime = 0.55f;
	private const float DelayCompression = LandTime / OriginalLandTime;
	private const float OriginalBuffSeconds = 2.5f;
	private const float BuffSeconds = 2.1f;
	private const float BuffCompression = BuffSeconds / OriginalBuffSeconds;
	/// <summary>原版指示圈的半径（地面光环与星空圈的缩放值）。</summary>
	private const float OriginalAreaRadius = 450f;
	/// <summary>原版坠落起点高度。</summary>
	private const float OriginalFallHeight = 800f;
	private const float FallTopRatio = 2.4f;
	/// <summary>光柱只取贴图上段（原版光柱中心在地下 230 单位，地面以上只露出上半）。</summary>
	private const float RayTextureSpan = 0.6f;
	private const float RayHeightRatio = 3f;
	/// <summary>
	/// 半径上百单位的大块辉光（落地暗底与闪光、增益段的底衬、环身光圈、结束闪光）原版罩住整片圣域；
	/// 本模组玩家并排站得很近，这些发射器统一缩到原版的这个比例，免得几个人的光团连成一片。
	/// </summary>
	private const float CrowdScale = 0.55f;
	private const int FillerCount = 3;
	private const int DustCount = 5;
	private const int SnowCount = 3;
	private const int NebulaCount = 2;
	private const int GatherCount = 8;
	private const int HaloCount = 4;

	private static readonly (float, float)[] RayFade = [(0f, 0f), (0.1155f, 0.9147f), (0.2004f, 1f), (0.3472f, 1f), (0.498f, 0.7625f), (0.6151f, 0.39f), (1f, 0f)];
	// 原版光柱用颜色查找图 Cherry_ColorGradient_02 按寿命取色（粉 → 橙 → 青蓝 → 淡紫）；这里把那张 128×4 的图按 16 像素一档抄成曲线，不打包它。
	private static readonly (float, Color)[] RayGradient =
	[
		(0f, new Color(1f, 0.549f, 0.8275f)),
		(0.125f, new Color(1f, 0.4745f, 0.5804f)),
		(0.25f, new Color(1f, 0.3961f, 0.3098f)),
		(0.375f, new Color(0.9255f, 0.4196f, 0.298f)),
		(0.5f, new Color(0.6784f, 0.5569f, 0.5176f)),
		(0.625f, new Color(0.4196f, 0.7137f, 0.8392f)),
		(0.75f, new Color(0.3216f, 0.7961f, 1f)),
		(0.875f, new Color(0.6471f, 0.6824f, 0.9373f))
	];
	private static readonly (float, float)[] RayMultScroll = [(0f, 0.0074f), (0.0552f, 0.0085f), (0.2998f, 0.0172f), (0.4832f, 0.0416f), (0.5779f, 0.0782f), (0.6154f, 0.1f), (1f, 0.1f)];
	private static readonly Color RayBackingColor = new(0.1608f, 0f, 0.4824f, 0.5f);
	private static readonly Color RayHaloColor = new(0f, 0f, 0.6784f, 0.6f);

	private static readonly (float, float)[] GroundFlareGrow = [(0f, 0f), (0.05f, 1.2f), (0.1f, 1f), (0.8f, 0.2f), (1f, 0f)];
	private static readonly (float, Color)[] GroundFlareFade =
	[
		(0f, new Color(1f, 1f, 0.498f, 0f)),
		(0.6f, new Color(1f, 1f, 0.498f, 0.851f)),
		(0.9f, new Color(0.69f, 0.3f, 0.69f, 0.31f)),
		(1f, new Color(0.3294f, 0.2157f, 0.5294f, 0f))
	];
	private static readonly (float, float)[] SpaceBaseGrow = [(0f, 0f), (0.05f, 1f), (0.95f, 1f), (1f, 0f)];
	private static readonly (float, float)[] SpaceBaseFade = [(0f, 0f), (0.15f, 1f), (0.6f, 0.8f), (1f, 0f)];

	private static readonly Color StarDarkColor = new(0.2549f, 0.2549f, 0.3843f);
	private static readonly (float, Color)[] StarDarkFade =
	[
		(0f, new Color(0.3098f, 0.2863f, 0.3373f, 0.3569f)),
		(0.1f, new Color(0.7922f, 0.7216f, 1f, 0.4745f)),
		(0.75f, Colors.White),
		(1f, Colors.White with { A = 0f })
	];
	private static readonly Color StarColor = new(0.749f, 0.5451f, 1f);
	private static readonly (float, Color)[] StarFade =
	[
		(0f, new Color(0.3098f, 0.2863f, 0.3373f, 0f)),
		(0.5f, Colors.White with { A = 0.5f }),
		(0.8f, Colors.White),
		(1f, Colors.White with { A = 0f })
	];
	private static readonly (float, Color)[] TailFade =
	[
		(0f, new Color(0.97f, 0.71f, 0.44f, 0f)),
		(0.15f, new Color(0.9686f, 0.7059f, 0.4353f)),
		(0.6f, new Color(0.17f, 0.3f, 0.81f, 0.6f)),
		(1f, new Color(0.67f, 0f, 1f, 0f))
	];
	private static readonly Color CompanionCoreColor = new(1f, 0.7608f, 0.0431f);
	private static readonly Color CompanionGlowColor = new(0.58f, 0.43f, 0.09f, 0.52f);
	private static readonly (float, float)[] CompanionFadeLeft = [(0f, 0f), (0.5f, 1f), (1f, 0f)];
	private static readonly (float, float)[] CompanionFadeRight = [(0f, 0f), (0.7f, 1f), (1f, 0f)];
	private static readonly (float, Vector2)[] FillerGrow = [(0f, new Vector2(0.5f, 0.5f)), (0.5f, Vector2.One), (1f, new Vector2(0.5f, 1f))];
	private static readonly (float, Color)[] FillerFade =
	[
		(0f, new Color(1f, 1f, 0.5f, 0f)),
		(0.1f, new Color(1f, 0.8157f, 0.0824f)),
		(0.35f, new Color(0.85f, 0.5f, 0.8f)),
		(1f, new Color(0.5f, 0.5f, 1f, 0f))
	];

	private static readonly Color SmallBallColor = new(0.2627f, 0.0706f, 0.5255f);
	private static readonly (float, float)[] FlashFade = [(0f, 0f), (0.1f, 1f), (1f, 0f)];
	private static readonly (float, float)[] FlashGrowPeak = [(0f, 0f), (0.5f, 3f), (1f, 0f)];
	private static readonly Color FlashColor = new(1f, 0.6863f, 0.3255f);
	private static readonly (float, Vector2)[] DustGrow = [(0f, new Vector2(3f, 5f)), (0.1f, new Vector2(1f, 1.2f)), (1f, Vector2.Zero)];
	private static readonly (float, Color)[] DustBlueFade =
	[
		(0f, new Color(1f, 1f, 0.5f, 0f)),
		(0.15f, new Color(0f, 0.67f, 1f, 0.5f)),
		(0.6f, new Color(0.6667f, 0.3333f, 1f)),
		(1f, new Color(0.3333f, 0f, 0.498f, 0f))
	];
	private static readonly (float, Color)[] DustGoldFade =
	[
		(0f, new Color(1f, 1f, 0.5f, 0f)),
		(0.3f, new Color(1f, 0.89f, 0.02f, 0.5f)),
		(0.6f, new Color(1f, 0.6667f, 0f)),
		(1f, new Color(0.702f, 0.4667f, 0f, 0f))
	];
	private static readonly (float, float)[] SnowGrow = [(0f, 0.8f), (0.2f, 0.7f), (1f, 0f)];
	private static readonly (float, Color)[] SnowFade =
	[
		(0f, new Color(1f, 1f, 0.498f, 0f)),
		(0.1f, Colors.White),
		(0.7f, new Color(0.149f, 0.7451f, 1f)),
		(1f, new Color(0.6902f, 0.6902f, 0.6902f, 0f))
	];
	private static readonly (float, float)[] NebulaGrow = [(0f, 1f), (0.2f, 2f), (1f, 3f)];
	private static readonly (float, float)[] NebulaFade = [(0f, 0f), (0.15f, 1f), (1f, 0f)];
	private static readonly (float, float)[] ShockwaveGrow = [(0f, 0f), (0.1f, 1f), (1f, 2f)];
	private static readonly Color ShockwaveColor = new(1f, 0.7882f, 0.4471f, 0.9804f);
	private static readonly (float, Color)[] ShockwaveFade =
	[
		(0f, new Color(0.9176f, 0.9059f, 1f, 0f)),
		(0.2f, new Color(0.9176f, 0.8384f, 0.7765f, 0.9882f)),
		(0.5f, new Color(0.9176f, 0.6885f, 0.47f, 0.7906f)),
		(1f, new Color(0.9176f, 0.6004f, 0.4667f, 0f))
	];
	private static readonly (float, float)[] ShockwaveSpin = [(0f, 10f), (0.35f, 1f), (1f, 0f)];
	private static readonly (float, float)[] ImpactGlowShrink = [(0f, 3f), (0.2804f, 1.252f), (0.6402f, 0.4488f), (1f, 0f)];
	private static readonly (float, Color)[] ImpactGlowFade =
	[
		(0f, new Color(0.0227f, 0.0408f, 0.2f, 0f)),
		(0.1f, new Color(0.1137f, 0.2039f, 1f, 0.7608f)),
		(0.5f, new Color(0.1137f, 0.2039f, 1f, 0.7608f)),
		(1f, new Color(0f, 0.0041f, 0.15f, 0f))
	];
	private static readonly (float, Color)[] GlowGrowFade =
	[
		(0f, new Color(0.038f, 0.032f, 0.124f, 0f)),
		(0.1f, new Color(0.19f, 0.16f, 0.62f)),
		(0.5f, new Color(0.19f, 0.16f, 0.62f)),
		(1f, new Color(0f, 0.0032f, 0.093f, 0f))
	];

	// 出生色 (0.2196, 0.0902, 0.2157) 乘寿命色 (1, 0.8275, 0.6275)。
	private static readonly Color BuffDarkColor = new(0.2196f, 0.0746f, 0.1354f);
	private static readonly (float, float)[] BuffDarkFade = [(0f, 1f), (0.9f, 1f), (1f, 0f)];
	private static readonly (float, float)[] BuffDarkGrow = [(0f, 0.7f), (1f, 1f)];
	private static readonly (float, float)[] PeakFade = [(0f, 0f), (0.5f, 1f), (1f, 0f)];
	private static readonly (float, Color)[] CenterGlowFade =
	[
		(0f, new Color(0.4196f, 0.749f, 1f, 0f)),
		(0.2f, Colors.White),
		(0.95f, new Color(0.5961f, 0.9294f, 1f)),
		(1f, new Color(0.149f, 0.0392f, 0.2941f))
	];
	private static readonly (float, float)[] BodyGlowGrow = [(0f, 0.2f), (0.1f, 1f), (0.6f, 1f), (1f, 0.1f)];
	private static readonly (float, float)[] GatherFade = [(0f, 1f), (0.1f, 1f), (1f, 0f)];
	// 原版聚拢光点的发射率随增益寿命由 0 涨到 400/秒，绝大部分在后段喷出。
	private static readonly (float, float)[] GatherRate = [(0f, 0f), (0.5f, 20f), (0.8f, 200f), (1f, 400f)];
	private static readonly (float, Color)[] HaloFade =
	[
		(0f, Colors.White with { A = 0f }),
		(0.2f, Colors.White),
		(0.7f, new Color(1f, 0.9412f, 0.7882f)),
		(1f, Colors.Black)
	];
	private static readonly (float, float)[] EndCircleShrink = [(0f, 1f), (0.5f, 0.8f), (1f, 0f)];
	private static readonly (float, Color)[] EndCircleFade =
	[
		(0f, new Color(0.4196f, 0.749f, 1f, 0f)),
		(0.2f, new Color(0.3686f, 0.4f, 1f)),
		(0.7f, new Color(0.2392f, 0.1373f, 0.8078f, 0.4627f)),
		(1f, new Color(0.1529f, 0.0392f, 0.2941f, 0f))
	];
	private static readonly (float, float)[] EndGrow = [(0f, 0f), (0.35f, 1f), (1f, 1.3f)];
	// 原版结尾的白闪盖住近三个身位、只亮 0.15 秒，侧视近景里几个人同时闪会晃眼：
	// 缩到身体大小、压低亮度，并把时长拉到 0.3 秒，读起来是辉光散去而不是一下爆闪。
	private const float EndFlashSeconds = 0.3f;
	private const float EndFlashScale = 0.45f;
	private const float EndFlashAlpha = 0.4f;
	private const float EndBeamAlpha = 0.5f;
	private static readonly Color EndFlashColor = new(0.698f, 0.7765f, 0.8745f);
	private static readonly (float, Color)[] EndFlashFade = [(0f, Colors.White with { A = 0f }), (0.5f, Colors.White), (1f, new Color(0.3333f, 0.3333f, 0.498f, 0f))];
	private static readonly (float, Color)[] EndBeamFade =
	[
		(0f, Colors.White with { A = 0f }),
		(0.05f, Colors.White),
		(0.15f, new Color(0.7608f, 0.8196f, 1f)),
		(1f, new Color(0.3333f, 0f, 0.498f, 0f))
	];

	private readonly HextechVfxTimeline _timeline = new();
	private readonly Random _random = new();
	private readonly Node2D _ground;
	private readonly Node2D _behind;
	private readonly Node2D _front;
	private readonly float _unit;
	private readonly float _areaUnit;
	private readonly float _bodyHeight;
	private readonly float _fallTop;

	private HextechDivineInterventionRig(Node2D behindRoot, Node2D frontRoot, float unit, float bodyHeight)
	{
		_ground = new Node2D
		{
			Name = "Ground",
			Scale = new Vector2(1f, HextechVfxUnits.GroundSquash)
		};
		behindRoot.AddChild(_ground);
		_behind = behindRoot;
		_front = frontRoot;
		_unit = unit;
		// 圣域半径取脚下宽度的 0.9 倍，原版 450 单位的指示圈按这个比例缩小。
		_areaUnit = HextechVfxUnits.ChampionWidth * unit * 0.9f / OriginalAreaRadius;
		_bodyHeight = bodyHeight;
		_fallTop = bodyHeight * FallTopRatio;
		// 轨道按原版各发射器的绘制次序（pass）从下到上建立；地面、身后与身前分属三个父节点。
		AddIndicator();
		AddImpactGround();
		AddRayBacking();
		AddBuffBacking();
		AddImpactBacking();
		AddRay();
		AddFallingStar();
		AddImpact();
		AddBuff();
	}

	/// <summary>全部轨道播完的秒数。</summary>
	internal float Duration => _timeline.Duration;

	/// <summary>
	/// <paramref name="behindRoot"/> 画在玩家身后，<paramref name="frontRoot"/> 画在玩家身前，两者原点都在脚下。
	/// <paramref name="unit"/> 是每原版单位的像素数，<paramref name="bodyHeight"/> 是身高（像素）。贴图全部缺失时返回 null。
	/// </summary>
	internal static HextechDivineInterventionRig? TryCreate(Node2D behindRoot, Node2D frontRoot, float unit, float bodyHeight)
	{
		HextechDivineInterventionRig rig = new(behindRoot, frontRoot, unit, bodyHeight);
		return rig.Duration > 0f ? rig : null;
	}

	internal void Apply(float time)
	{
		_timeline.Apply(time);
	}

	private static string Tex(string name)
	{
		return HextechAssets.DivineInterventionEffectImages + name + ".png";
	}

	private static HextechVfxLayer? Layer(Node2D parent, string name, string texture, bool additive, string? mult = null, string? erosion = null)
	{
		return HextechVfxLayer.TryCreate(parent, name, Tex(texture), additive, mult == null ? null : Tex(mult), erosion == null ? null : Tex(erosion));
	}

	/// <summary>原版落下段的秒数换成本模组的秒数：落地前整体压缩，落地后按原速。</summary>
	private static float FromOriginalDelay(float seconds)
	{
		return seconds < OriginalLandTime ? seconds * DelayCompression : LandTime + seconds - OriginalLandTime;
	}

	private static float ToOriginalDelay(float seconds)
	{
		return seconds < LandTime ? seconds / DelayCompression : OriginalLandTime + seconds - LandTime;
	}

	/// <summary>原版增益段（从落地起算）的秒数换成本模组的秒数。</summary>
	private static float FromOriginalBuff(float seconds)
	{
		return LandTime + seconds * BuffCompression;
	}

	private float Rand(float min, float max)
	{
		return min + (float)_random.NextDouble() * (max - min);
	}

	/// <summary>原版坠落高度（单位）换成离脚下的像素高度：800 单位对应 <see cref="FallTopRatio"/> 倍身高。</summary>
	private float FallHeight(float units)
	{
		return units / OriginalFallHeight * _fallTop;
	}

	/// <summary>原版离地高度（单位）对应的身前坐标，按英雄碰撞直径换算。</summary>
	private Vector2 BodyPoint(float heightUnits)
	{
		return new Vector2(0f, -heightUnits * _unit);
	}

	private void PlaceRound(HextechVfxLayer layer, Vector2 position, float radiusPixels, float rotation = 0f)
	{
		layer.Place(position, radiusPixels * 2f, radiusPixels * 2f, rotation);
	}

	// ---- 地面：_Indicator 的星空圈与收拢光环 ----

	private void AddIndicator()
	{
		// 指示圈原版与落下段同寿命（2.5 秒），曲线按原版秒数取值。
		float life = FromOriginalDelay(2.5f);
		_timeline.Add(
			Layer(_ground, "GroundFlare", "cherry_goh_taric_base_ring_glow", additive: true),
			0f,
			life,
			(layer, _, age) =>
			{
				float progress = ToOriginalDelay(age) / 2.5f;
				PlaceRound(layer, Vector2.Zero, OriginalAreaRadius * _areaUnit * HextechVfxCurve.At(GroundFlareGrow, progress));
				Color color = HextechVfxCurve.At(GroundFlareFade, progress);
				layer.Sprite.Modulate = color with { A = color.A * 0.7f };
			});
		_timeline.Add(
			Layer(_ground, "SpaceBase", "cherry_cosmic_starrybackdrop", additive: false, mult: "cherry_glow_ring"),
			0f,
			life,
			(layer, _, age) =>
			{
				float progress = ToOriginalDelay(age) / 2.5f;
				float grow = HextechVfxCurve.At(SpaceBaseGrow, progress);
				layer.Place(Vector2.Zero, 900f * _areaUnit * grow, 540f * _areaUnit * grow);
				layer.Sprite.Modulate = Colors.White with { A = 0.74f * HextechVfxCurve.At(SpaceBaseFade, progress) };
			});
	}

	// ---- 地面：落地时的冲击烟、暗蓝扩散与日冕收束 ----

	private void AddImpactGround()
	{
		// _Delay 的 glow_grow：落地瞬间地面一圈暗蓝。
		_timeline.Add(
			Layer(_ground, "GlowGrow", "aurelionsol_base_darkglow", additive: false),
			LandTime,
			0.2f,
			(layer, life, _) =>
			{
				PlaceRound(layer, Vector2.Zero, 200f * _unit);
				Color color = HextechVfxCurve.At(GlowGrowFade, life);
				layer.Sprite.Modulate = color with { A = color.A * 0.5f };
			});
		// _Delay 的 iner_fast_circle：原版在落地后 0.05 秒内，日冕环由 1.2 倍收到 0 同时显现。
		_timeline.Add(
			Layer(_ground, "InnerFastCircle", "cherry_solar-corona", additive: true),
			FromOriginalDelay(2.35f),
			0.125f,
			(layer, life, _) =>
			{
				PlaceRound(layer, Vector2.Zero, 300f * _areaUnit * 1.2f * (1f - life));
				layer.Sprite.Modulate = Colors.White with { A = 0.45f * Mathf.Sin(life * Mathf.Pi) };
			});
		// _AoE 的 shockwave_opaque：原版是贴地的冲击波网格，每秒 4 个；这里两圈压扁的烟环，网格半径按 130 单位估计。
		for (int i = 0; i < 2; i++)
		{
			float rotation = Rand(0f, Mathf.Tau);
			float life = 0.8f * Rand(0.8f, 1f);
			_timeline.Add(
				Layer(_ground, $"ShockwaveOpaque{i + 1}", "cherry_explosion_smoke", additive: true, mult: "diana_skin75_q_cloud_star01", erosion: "akshan_base_e_erode"),
				LandTime + i * 0.25f,
				life,
				(layer, progress, age) =>
				{
					PlaceRound(layer, Vector2.Zero, 130f * _unit * HextechVfxCurve.At(ShockwaveGrow, progress), rotation + HextechVfxCurve.Integral(ShockwaveSpin, progress) * life);
					layer.SetErosion(progress * 0.8f, 0.2f);
					layer.SetMult(new Vector2(0.2f, 0.1f) * age);
					Color color = HextechVfxCurve.At(ShockwaveFade, progress) * ShockwaveColor;
					layer.Sprite.Modulate = color;
				});
		}
	}

	// ---- 身后：光柱底衬（_Delay 的 Ray Timer1、Ray Timer2） ----

	private void PlaceRay(HextechVfxLayer layer, float halfWidthUnits)
	{
		float height = _bodyHeight * RayHeightRatio;
		layer.Place(new Vector2(0f, -height * 0.5f), halfWidthUnits * 2f * _areaUnit, height);
	}

	private void AddRayBacking()
	{
		float life = FromOriginalDelay(2.5f);
		HextechVfxLayer? backing = Layer(_behind, "RayTimerBacking", "cherry_base_lineglow01", additive: false);
		backing?.SetTiling(new Vector2(1f, RayTextureSpan));
		_timeline.Add(
			backing,
			0f,
			life,
			(layer, _, age) =>
			{
				PlaceRay(layer, 500f);
				layer.Sprite.Modulate = RayBackingColor with { A = RayBackingColor.A * HextechVfxCurve.At(RayFade, ToOriginalDelay(age) / 2.5f) };
			});
		HextechVfxLayer? halo = Layer(_behind, "RayTimerHalo", "cherry_base_lineglow01", additive: true);
		halo?.SetTiling(new Vector2(1f, RayTextureSpan));
		_timeline.Add(
			halo,
			0f,
			life,
			(layer, _, age) =>
			{
				PlaceRay(layer, 600f);
				layer.Sprite.Modulate = RayHaloColor with { A = RayHaloColor.A * HextechVfxCurve.At(RayFade, ToOriginalDelay(age) / 2.5f) };
			});
	}

	// ---- 身后：增益段的暗紫底衬（_Buff 的 DarkGlow） ----

	private void AddBuffBacking()
	{
		_timeline.Add(
			Layer(_behind, "BuffDarkGlow", "fiora_skin80_3026_items_glow_03", additive: false),
			LandTime,
			OriginalBuffSeconds * BuffCompression,
			(layer, life, _) =>
			{
				PlaceRound(layer, BodyPoint(100f), 200f * _unit * CrowdScale * HextechVfxCurve.At(BuffDarkGrow, life));
				layer.Sprite.Modulate = BuffDarkColor with { A = HextechVfxCurve.At(BuffDarkFade, life) };
			});
	}

	// ---- 身后：落地瞬间的暗色底与星云烟（_AoE 的 smallball、Nebula_Smoke，_Delay 的 Glow） ----

	private void AddImpactBacking()
	{
		_timeline.Add(
			Layer(_behind, "SmallBall", "fiora_skin80_3026_items_glow_03", additive: false),
			LandTime,
			0.12f,
			(layer, life, _) =>
			{
				layer.Place(BodyPoint(80f), 500f * _unit * CrowdScale * (1f - life), 600f * _unit * CrowdScale * (1f - life));
				layer.Sprite.Modulate = SmallBallColor with { A = HextechVfxCurve.At(FlashFade, life) };
			});
		float glowRotation = Rand(0f, Mathf.Tau);
		_timeline.Add(
			Layer(_behind, "ImpactGlow", "aurelionsol_base_darkglow", additive: false),
			LandTime,
			0.25f,
			(layer, life, _) =>
			{
				float shrink = HextechVfxCurve.At(ImpactGlowShrink, life);
				layer.Place(BodyPoint(100f), 200f * _unit * shrink, 100f * _unit * shrink, glowRotation);
				Color color = HextechVfxCurve.At(ImpactGlowFade, life);
				layer.Sprite.Modulate = color with { A = color.A * 0.72f };
			});
		for (int i = 0; i < NebulaCount; i++)
		{
			float life = 0.5f * Rand(0.6f, 1f);
			float rotation = Rand(0f, Mathf.Tau);
			Vector2 velocity = HextechVfxUnits.Project(new Vector2(Rand(-1000f, 1000f), Rand(-1000f, 1000f)), Rand(-50f, 50f));
			Vector2 size = new(65f * Rand(0.6f, 1f), 50f * Rand(0.6f, 1f));
			_timeline.Add(
				Layer(_behind, $"NebulaSmoke{i + 1}", "rakan_skin76_spirit_explosion", additive: false, mult: "cherry_cosmic_starrybackdrop", erosion: "olaf_skin25_particles_1_558"),
				LandTime + i * 0.1f,
				life,
				(layer, progress, age) =>
				{
					float grow = HextechVfxCurve.At(NebulaGrow, progress);
					layer.Place(BodyPoint(80f) + velocity * age * _unit, size.X * 2f * _unit * grow, size.Y * 2f * _unit * grow, rotation);
					layer.SetErosion(progress, 0.25f);
					layer.Sprite.Modulate = Colors.White with { A = 0.3f * HextechVfxCurve.At(NebulaFade, progress) };
				});
		}
	}

	// ---- 身前：天降光柱（_Delay 的 Ray Timer） ----

	private void AddRay()
	{
		HextechVfxLayer? ray = Layer(_front, "RayTimer", "cherry_base_lineglow01", additive: true, mult: "cherry_twirlfill_02");
		ray?.SetTiling(new Vector2(1f, RayTextureSpan));
		_timeline.Add(
			ray,
			0f,
			FromOriginalDelay(2.5f),
			(layer, _, age) =>
			{
				float progress = ToOriginalDelay(age) / 2.5f;
				PlaceRay(layer, 400f);
				// 乘法贴图的竖向滚动速度随寿命加快（原版每秒 0.0074 → 0.1 个贴图高度）。
				layer.SetMult(new Vector2(0f, HextechVfxCurve.Integral(RayMultScroll, progress) * 2.5f));
				Color color = HextechVfxCurve.At(RayGradient, progress);
				layer.Sprite.Modulate = color with { A = HextechVfxCurve.At(RayFade, progress) };
			});
	}

	// ---- 身前：坠落的星辰、彗尾、伴星与火花（_Delay 的 star_fall、_Child_Delay、_Child_Star） ----

	/// <summary>原版坠落物离地高度：从 <paramref name="startUnits"/> 起以 240 单位/秒² 加速下落。</summary>
	private static float FallUnits(float startUnits, float originalAge)
	{
		return startUnits - 120f * originalAge * originalAge;
	}

	private void AddFallingStar()
	{
		float life = FromOriginalDelay(2.5f);
		float spin = Mathf.DegToRad(Rand(15f, 200f));
		// 彗尾（Center_Trail1）挂在星辰上，长度是星辰过去 1.3 秒（原版）划过的路程；贴图沿长度方向排布，转成竖直，用光柱贴图的锥形透明度收尾。
		HextechVfxLayer? tail = Layer(_front, "CenterTrail", "cherry_trail01", additive: true, mult: "cherry_base_lineglow01");
		_timeline.Add(
			tail,
			FromOriginalDelay(0.1f),
			life - FromOriginalDelay(0.1f),
			(layer, _, age) =>
			{
				float original = ToOriginalDelay(age + FromOriginalDelay(0.1f));
				float head = FallHeight(Mathf.Max(FallUnits(OriginalFallHeight, original), 0f));
				float end = FallHeight(Mathf.Min(FallUnits(OriginalFallHeight, Mathf.Max(original - 1.3f, 0f)), OriginalFallHeight));
				float length = Mathf.Max(end - head, 1f);
				layer.Place(new Vector2(0f, -(head + end) * 0.5f), length, 60f * _unit, -Mathf.Pi * 0.5f);
				layer.SetMult(Vector2.Zero, Mathf.Pi * 0.5f);
				// 拖尾粒子的颜色随各自寿命由橙转蓝紫，这里整条取头部偏暖的一段，随星辰寿命往后推。
				layer.Sprite.Modulate = HextechVfxCurve.At(TailFade, 0.18f + 0.4f * original / 2.5f);
			});
		AddCompanion("ChildStarLeft", -40f, 0.2f, 2.1f, CompanionFadeLeft);
		AddCompanion("ChildStarRight", 40f, 0.4f, 1.9f, CompanionFadeRight);
		_timeline.Add(
			Layer(_front, "StarFallDark", "fiora_skin80_3026_items_glow_03", additive: false),
			0f,
			life,
			(layer, _, age) =>
			{
				float original = ToOriginalDelay(age);
				float progress = original / 2.5f;
				PlaceRound(layer, new Vector2(0f, -FallHeight(FallUnits(OriginalFallHeight, original))), 150f * _unit * progress);
				Color color = HextechVfxCurve.At(StarDarkFade, progress);
				layer.Sprite.Modulate = new Color(StarDarkColor.R * color.R, StarDarkColor.G * color.G, StarDarkColor.B * color.B, color.A);
			});
		_timeline.Add(
			Layer(_front, "StarFall", "cherry_flare", additive: true),
			0f,
			life,
			(layer, _, age) =>
			{
				float original = ToOriginalDelay(age);
				float progress = original / 2.5f;
				PlaceRound(layer, new Vector2(0f, -FallHeight(FallUnits(780f, original))), 150f * _unit * progress, spin * original);
				Color color = HextechVfxCurve.At(StarFade, progress);
				layer.Sprite.Modulate = new Color(StarColor.R * color.R, StarColor.G * color.G, StarColor.B * color.B, color.A);
			});
		// Starry_Filler：星辰下落途中向上甩出的火花；寿命按原速，免得压缩后一闪而过。
		for (int i = 0; i < FillerCount; i++)
		{
			float birth = 0.2f + (i + 0.5f) * 2.1f / FillerCount;
			Vector2 origin = new(Rand(-20f, 20f) * _unit, -FallHeight(FallUnits(OriginalFallHeight, birth)));
			float rise = Rand(150f, 300f);
			float sparkLife = Rand(0.5f, 1f) * 0.6f;
			_timeline.Add(
				Layer(_front, $"StarryFiller{i + 1}", "cherry_shopkeeper_skin02_sparker01", additive: true),
				FromOriginalDelay(birth),
				sparkLife,
				(layer, progress, age) =>
				{
					Vector2 grow = HextechVfxCurve.At(FillerGrow, progress);
					layer.Place(origin + new Vector2(0f, -rise * age * _unit), 60f * _unit * grow.X, 100f * _unit * grow.Y);
					layer.Sprite.Modulate = HextechVfxCurve.At(FillerFade, progress);
				});
		}
	}

	private void AddCompanion(string name, float offsetUnits, float birth, float originalLife, (float, float)[] fade)
	{
		// 伴星由 _Delay 的 Basic / Basic1 发射，自身是一颗 _Child_Star：旋转的金色星芯（Core_White1）叠一道竖长的金色柔光（LensFlare_Pink1）。
		float spin = Mathf.DegToRad(100f);
		float delay = FromOriginalDelay(birth);
		float life = FromOriginalDelay(birth + originalLife) - delay;
		Vector2 Position(float age)
		{
			float original = ToOriginalDelay(age + delay) - birth;
			return new Vector2(offsetUnits * _unit, -FallHeight(FallUnits(750f, original)));
		}

		float Fade(float age)
		{
			return HextechVfxCurve.At(fade, (ToOriginalDelay(age + delay) - birth) / originalLife);
		}

		_timeline.Add(
			Layer(_front, name + "Glow", "fiora_skin80_3026_items_glow_03", additive: false),
			delay,
			life,
			(layer, _, age) =>
			{
				layer.Place(Position(age), 60f * _unit, 160f * _unit);
				layer.Sprite.Modulate = CompanionGlowColor with { A = CompanionGlowColor.A * Fade(age) };
			});
		_timeline.Add(
			Layer(_front, name + "Core", "cherry_trait_scrap_flarebuilding", additive: true),
			delay,
			life,
			(layer, _, age) =>
			{
				float original = ToOriginalDelay(age + delay) - birth;
				layer.Place(Position(age), 100f * _unit, 60f * _unit, spin * original);
				layer.Sprite.Modulate = CompanionCoreColor with { A = 0.6f * Fade(age) };
			});
	}

	// ---- 身前：落地闪光与火花（_AoE 的 flashBlend、dust、Snow_Small） ----

	private void AddImpact()
	{
		for (int i = 0; i < 2; i++)
		{
			// 两片闪光一横一竖（原版绕视线方向分别转 20° 与 110°）。
			float rotation = Mathf.DegToRad(20f + 90f * i);
			_timeline.Add(
				Layer(_front, $"FlashBlend{i + 1}", "syndra_base_p_flash", additive: true),
				LandTime,
				0.12f,
				(layer, life, _) =>
				{
					float grow = HextechVfxCurve.At(FlashGrowPeak, life);
					layer.Place(BodyPoint(80f), 100f * _unit * CrowdScale * grow, 240f * _unit * CrowdScale * grow, rotation);
					layer.Sprite.Modulate = FlashColor with { A = HextechVfxCurve.At(FlashFade, life) };
				});
		}

		for (int i = 0; i < DustCount; i++)
		{
			// dust（青紫）与 dust1（金）原版每秒 20 与 5 颗、初速各轴 ±3000；这里取几颗，初速减半免得一帧就飞出画面。
			bool gold = i % 3 == 2;
			Vector2 direction = HextechVfxUnits.Project(new Vector2(Rand(-1f, 1f), Rand(-1f, 1f)), Rand(-1f, 1f)).Normalized();
			float speed = Rand(600f, 1500f);
			float life = Rand(0.35f, 0.6f);
			Vector2 size = gold ? new Vector2(40f, 20f) : new Vector2(35f, 20f);
			_timeline.Add(
				Layer(_front, $"Dust{i + 1}", "olaf_skin25_sparks", additive: true),
				LandTime + i * 0.03f,
				life,
				(layer, progress, age) =>
				{
					Vector2 grow = HextechVfxCurve.At(DustGrow, progress);
					layer.Place(BodyPoint(50f) + direction * speed * age * _unit, size.X * 2f * _unit * grow.X, size.Y * 2f * _unit * grow.Y, direction.Angle());
					layer.Sprite.Modulate = HextechVfxCurve.At(gold ? DustGoldFade : DustBlueFade, progress);
				});
		}

		for (int i = 0; i < SnowCount; i++)
		{
			float heading = Rand(-500f, 500f);
			float life = 0.6f * Rand(0.6f, 1f);
			float size = 70f * Rand(0.5f, 1f);
			_timeline.Add(
				Layer(_front, $"SnowSmall{i + 1}", "cherry_shopkeeper_skin02_sparker01", additive: true),
				LandTime + 0.05f + i * 0.08f,
				life,
				(layer, progress, age) =>
				{
					float diameter = size * 2f * _unit * HextechVfxCurve.At(SnowGrow, progress);
					layer.Place(BodyPoint(50f + 2.5f * age * age) + new Vector2(heading * age * _unit, 0f), diameter, diameter);
					layer.Sprite.Modulate = HextechVfxCurve.At(SnowFade, progress);
				});
		}
	}

	// ---- 增益段：_Buff 的身体辉光、聚拢光点、环身光圈与结束闪光 ----

	private void AddBuff()
	{
		float buffLife = OriginalBuffSeconds * BuffCompression;
		_timeline.Add(
			Layer(_front, "FlashGlow", "taric_base_z_star", additive: true),
			LandTime,
			0.1f,
			(layer, life, _) =>
			{
				PlaceRound(layer, BodyPoint(100f), 50f * _unit * CrowdScale * Mathf.Lerp(0.5f, 5f, life));
				layer.Sprite.Modulate = Colors.White with { A = HextechVfxCurve.At(PeakFade, life) };
			});
		_timeline.Add(
			Layer(_front, "BodyCenterGlow", "taric_base_r_buff_body_glow", additive: true),
			LandTime,
			buffLife,
			(layer, life, _) =>
			{
				// 原版 150 × 70 的方片绕视线转 90°，成为竖长的身体辉光。
				layer.Place(BodyPoint(100f), 140f * _unit, 300f * _unit);
				layer.Sprite.Modulate = HextechVfxCurve.At(CenterGlowFade, life);
			});
		AddBuffBurst();
		AddGather();
		AddHalos();
		_timeline.Add(
			Layer(_front, "EndTimingCircle", "fiora_skin80_3026_items_glow_03", additive: true),
			FromOriginalBuff(2.1f),
			0.6f * BuffCompression,
			(layer, life, _) =>
			{
				PlaceRound(layer, BodyPoint(100f), 200f * _unit * CrowdScale * HextechVfxCurve.At(EndCircleShrink, life));
				layer.Sprite.Modulate = HextechVfxCurve.At(EndCircleFade, life);
			});
		_timeline.Add(
			Layer(_front, "EndFlash", "taric_base_r_buff_body_glow", additive: false),
			FromOriginalBuff(2.45f),
			EndFlashSeconds,
			(layer, life, _) =>
			{
				float grow = HextechVfxCurve.At(EndGrow, life) * EndFlashScale;
				layer.Place(BodyPoint(125f), 400f * _unit * CrowdScale * grow, 600f * _unit * CrowdScale * grow);
				Color color = HextechVfxCurve.At(EndFlashFade, life);
				layer.Sprite.Modulate = new Color(EndFlashColor.R * color.R, EndFlashColor.G * color.G, EndFlashColor.B * color.B, color.A * EndFlashAlpha);
			});
		_timeline.Add(
			Layer(_front, "EndBeam", "taric_base_q_star", additive: true),
			FromOriginalBuff(2.45f),
			EndFlashSeconds,
			(layer, life, _) =>
			{
				float grow = HextechVfxCurve.At(EndGrow, life) * EndFlashScale;
				layer.Place(BodyPoint(125f), 700f * _unit * CrowdScale * grow, 600f * _unit * CrowdScale * grow);
				layer.Sprite.Modulate = HextechVfxCurve.At(EndBeamFade, life) * new Color(1f, 1f, 1f, EndBeamAlpha);
			});
	}

	private void AddBuffBurst()
	{
		// 原版 burst 是单颗光点：从胸口以随机水平 ±550、向上 510 的初速飘出，阻力 6，很快停住。
		Vector2 velocity = HextechVfxUnits.Project(new Vector2(Rand(-550f, 550f), Rand(-550f, 550f)), 510f);
		float life = 2.5f * Rand(0.5f, 1f) * BuffCompression;
		_timeline.Add(
			Layer(_front, "Burst", "taric_base_r_buff_body_glow", additive: true),
			LandTime,
			life,
			(layer, progress, age) =>
			{
				float travel = (1f - MathF.Exp(-6f * age)) / 6f;
				PlaceRound(layer, BodyPoint(110f) + velocity * travel * _unit, 40f * _unit * HextechVfxCurve.At(BodyGlowGrow, progress));
				layer.Sprite.Modulate = Colors.White with { A = 1f - progress * progress };
			});
	}

	private void AddGather()
	{
		// gather_in：胸口半径 100 的球面上生出的光点被吸向胸口（吸引 1500、阻力 2）；按原版发射率曲线的累积量分配出生时刻。
		float total = HextechVfxCurve.Integral(GatherRate, 1f);
		for (int i = 0; i < GatherCount; i++)
		{
			float quantile = (i + 0.5f) / GatherCount;
			float progress = 0f;
			while (progress < 1f && HextechVfxCurve.Integral(GatherRate, progress) < quantile * total)
			{
				progress += 0.01f;
			}

			// 原版末段喷出的光点会拖过增益结束；这里让每颗在增益段结束前落定。
			float life = Rand(0.5f, 0.8f) * BuffCompression;
			float birth = Mathf.Min(FromOriginalBuff(0.2f + 2.2f * progress) - LandTime, BuffSeconds - life);
			Vector2 start = Vector2.FromAngle(Rand(0f, Mathf.Tau)) * 100f * Rand(0.6f, 1f);
			float shade = Rand(0f, 1f);
			Color tint = new(shade, shade, 0.5f + 0.5f * shade);
			_timeline.Add(
				Layer(_front, $"GatherIn{i + 1}", "taric_base_r_buff_body_glow", additive: true),
				LandTime + birth,
				life,
				(layer, lifeProgress, _) =>
				{
					float pull = lifeProgress * lifeProgress;
					PlaceRound(layer, BodyPoint(110f) + start * (1f - pull) * _unit, 40f * _unit * HextechVfxCurve.At(BodyGlowGrow, lifeProgress));
					layer.Sprite.Modulate = tint with { A = HextechVfxCurve.At(GatherFade, lifeProgress) };
				});
		}
	}

	private void AddHalos()
	{
		// FocusCone：原版每秒 4 个、发射 2 秒的环（半径 150，0.9 → 1 倍），这里取一半。光环绕着身体：远半圈画在身后、近半圈画在身前。
		for (int i = 0; i < HaloCount; i++)
		{
			float delay = FromOriginalBuff(i * 2f / HaloCount);
			AddHaloHalf(_behind, $"FocusCone{i + 1}Far", delay, near: false);
			AddHaloHalf(_front, $"FocusCone{i + 1}Near", delay, near: true);
		}
	}

	private void AddHaloHalf(Node2D parent, string name, float delay, bool near)
	{
		HextechVfxLayer? layer = Layer(parent, name, "taric_base_r_outerring", additive: true);
		layer?.SetTiling(new Vector2(1f, 0.5f));
		layer?.SetScroll(new Vector2(0f, near ? 0.5f : 0f));
		_timeline.Add(
			layer,
			delay,
			0.7f * BuffCompression,
			(l, life, _) =>
			{
				float width = 300f * _unit * CrowdScale * Mathf.Lerp(0.9f, 1f, life);
				float halfHeight = width * HextechVfxUnits.GroundSquash * 0.5f;
				l.Place(BodyPoint(100f) + new Vector2(0f, (near ? halfHeight : -halfHeight) * 0.5f), width, halfHeight);
				l.Sprite.Modulate = HextechVfxCurve.At(HaloFade, life);
			});
	}
}
