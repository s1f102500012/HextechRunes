using Godot;

namespace HextechRunes;

/// <summary>原版爆竹飞弹里换贴图就能区分的几类发射器；每种飞弹自己的数据类给每一类指定贴图。</summary>
internal enum HextechFirecrackerEmitter
{
	/// <summary>弹体模型（离线渲染的侧视图），也用作黑色描边。</summary>
	Rocket,
	/// <summary>包住弹体的火焰外壳（原版网格 <c>Base_Head.scb</c> 的贴图）。</summary>
	FlameShell,
	/// <summary>弹体前部的蓝色锥形辉光。</summary>
	Jet,
	/// <summary>弹体背后的暗色大光晕。</summary>
	Backdrop,
	/// <summary>弹体与命中处的柔和圆形光晕。</summary>
	SoftBall,
	/// <summary>尾部火星（2×2 图集）。</summary>
	Spark,
	/// <summary>拉长成光条的小光点（火星光条、命中迸射）。</summary>
	Mote,
	/// <summary>烟雾拖尾（带溶解）。</summary>
	SmokeTrail,
	/// <summary>光带拖尾。</summary>
	Ribbon,
	/// <summary>命中处的大片柔光。</summary>
	ImpactGlow,
	/// <summary>命中处向外伸出的爆裂尖刺（2×2 图集）。</summary>
	BlastShapes,
	/// <summary>命中处飞散的青色碎光（2×2 图集，带溶解）。</summary>
	FlyingShapes,
	/// <summary>命中处的十字星芒闪光。</summary>
	Flare,
	/// <summary>命中处的烟团（2×2 图集，带溶解）。</summary>
	ImpactSmoke,
	/// <summary>命中处的冲击星爆（带溶解）。</summary>
	Burst
}

/// <summary>一类发射器用的贴图文件名（不含扩展名）与可选的溶解贴图。</summary>
internal sealed class HextechMissileTexture(string texture, string? erosion = null)
{
	internal string Texture { get; } = texture;

	internal string? Erosion { get; } = erosion;
}

/// <summary>
/// 英雄联盟爆竹飞弹（<c>*_Mis</c> 17 个发射器、<c>*_Tar</c> 10 个发射器）的共用重建。原版海克斯“双生火焰”
/// （<c>Augment_TwinFire_Mis/Tar</c>）与“点亮他们！”借用的 <c>Kiwi_Augment_Set_Firecracker_Mis/Tar</c> 的发射器参数完全相同，
/// 只有几张贴图换成别的皮肤素材，所以曲线、寿命、颜色写在这里，贴图由各自的数据类按 <see cref="HextechFirecrackerEmitter"/> 给出。
/// </summary>
/// <remarks>
/// 原版弹体坐标系的 Y 轴是飞行方向（火箭模型绕 X 轴转 90°，鼻锥朝 +Y），各发射器的 Y 偏移在这里换成沿切线的前后偏移，
/// 以火箭中心（原版 Y = 10）为原点；Z 偏移（-10）只有几个像素，省略。原版的三条烟带（<c>SMOKE</c>、<c>SMOKE1</c>、<c>SMOKE2</c>）
/// 不画：烟留在弹道上半秒多才散，几发叠起来成了挡在两个角色之间的灰白带子。粒子数按“同屏存活数”削减：尾部火星每秒 100 颗只留 2 个循环槽，命中烟团 7 团留 2 团等。
/// </remarks>
internal static class HextechFirecrackerMissileVfx
{
	// 原版火箭网格（Base_Kiwi_Augment_FirecrackerOnHitMissile.scb）半径 0.396、长 2.244，乘出生缩放 [30, 30, 42]。
	private const float RocketHalfLength = 2.244f * 42f * 0.5f;
	private const float RocketHalfWidth = 0.396f * 30f;
	private const float ShadowHalfLength = 2.244f * 46f * 0.5f;
	private const float ShadowHalfWidth = 0.396f * 40f;
	private const float BodyLife = 2f;
	// 原版的爆竹是范围伤害：火箭长约 0.7 个英雄身位，命中焦痕半径 180（近三个身位）。模组里它是一轮 3~6 发、
	// 打单体的小飞弹，照搬会比角色还抢眼，所以整发（尺寸、位移、速度）统一缩小；各发射器之间的比例不变。
	private const float PresentationScale = 0.45f;

	private static readonly Color BackdropColor = new(0.2f, 0.2f, 0.29f, 0.3f);
	private static readonly Color HaloBlue = new(0.13f, 0.06f, 1f, 0.1f);
	private static readonly Color HaloOrange = new(1f, 0.41f, 0.06f, 0.15f);
	private static readonly Color FlameColor = new(1f, 0.302f, 0.0275f, 0.502f);
	private static readonly Color JetColor = new(0.1294f, 0.1725f, 1f, 0.5f);

	private static readonly (float, float)[] SparkGrow = [(0f, 0f), (0.2f, 1f), (0.6f, 1f), (1f, 0.1f)];
	private static readonly (float, Color)[] SparkFade = [(0f, Colors.White), (0.5f, new Color(1f, 0.5765f, 0.2706f)), (1f, new Color(0.5137f, 0.1059f, 0.0667f))];
	private static readonly (float, Color)[] StreakGreenFade = [(0f, new Color(0.5843f, 1f, 0.8784f)), (0.5f, new Color(0.2039f, 1f, 0.8f)), (1f, new Color(0.0824f, 0.5137f, 0.2745f))];
	private static readonly (float, Color)[] StreakPinkFade = [(0f, new Color(0.9569f, 0.4667f, 1f)), (0.5f, new Color(0.949f, 0.2627f, 1f)), (1f, new Color(0.5137f, 0.0235f, 0.2745f))];

	private static readonly (float, float)[] TrailBirthWidth = [(0f, 1f), (0.3f, 1f), (0.5f, 0f)];
	private static readonly (float, float)[] TrailWidth = [(0f, 1f), (0.2f, 1f), (1f, 1.2f)];
	private static readonly (float, float)[] TrailBirthFade = [(0.1f, 0f), (0.15f, 1f)];
	private static readonly (float, Color)[] TrailFade =
	[
		(0f, new Color(0.2078f, 0.7001f, 0.9843f, 0f)),
		(0.1037f, new Color(0.1451f, 0.6019f, 0.9843f)),
		(0.3f, new Color(0.0667f, 0.4435f, 0.9843f)),
		(0.6f, new Color(0.0235f, 0.1964f, 0.5211f, 0.3804f)),
		(0.73f, new Color(0f, 0.0412f, 0.2277f, 0.149f)),
		(1f, new Color(0.0902f, 0.0412f, 0.1081f, 0f))
	];
	private static readonly Color TrailColor = new(0.87f, 0.87f, 0.87f, 0.25f);
	private static readonly (float, float)[] TrailErosion = [(0.3f, 0f), (1f, 1f)];

	private static readonly (float, float)[] TempTrailWidth = [(0f, 0.2f), (0.3f, 0.7f), (1f, 0.4f)];
	private static readonly (float, float)[] TempTrailBirthFade = [(0f, 0f), (0.04f, 1f)];
	private static readonly (float, Color)[] TempTrailFade =
	[
		(0f, new Color(0.4863f, 0.9569f, 1f)),
		(0.1f, new Color(0.2902f, 0.8824f, 1f)),
		(0.35f, new Color(0.102f, 0.6118f, 1f, 0.5922f)),
		(0.8f, new Color(0.0157f, 0.2471f, 0.5255f, 0.3686f)),
		(1f, new Color(0f, 0f, 0.1098f, 0f))
	];
	private static readonly (float, float)[] TempTrailErosion = [(0.6f, 0f), (1f, 1f)];

	private static readonly (float, float)[] RibbonWidth = [(0f, 0.4f), (0.2f, 0.7f), (1f, 0.1f)];
	private static readonly (float, float)[] RibbonBirthFade = [(0f, 0f), (0.2f, 1f), (0.8f, 1f), (1f, 0f)];
	private static readonly (float, Color)[] RibbonFade =
	[
		(0f, new Color(0.3433f, 0.6847f, 1f, 0f)),
		(0.3f, new Color(0.096f, 0.4037f, 1f, 0.4902f)),
		(0.7f, new Color(0.0295f, 0.1518f, 0.7333f, 0.2078f)),
		(1f, new Color(0.0443f, 0.0032f, 0.2784f, 0f))
	];
	private static readonly (float, float)[] CoreRibbonWidth = [(0f, 0.7f), (0.25f, 0.7f), (1f, 0.1f)];
	private static readonly (float, float)[] CoreRibbonBirthFade = [(0f, 0f), (0.05f, 1f), (0.8f, 1f), (1f, 0f)];
	private static readonly (float, float)[] CoreRibbonFade = [(0f, 0f), (0.1f, 1f), (0.35f, 1f), (1f, 0f)];
	private static readonly Color CoreRibbonColor = new(1f, 0.58f, 0.11f);

	private static readonly (float, float)[] DarkFlashFade = [(0f, 0f), (0.2f, 1f), (0.559f, 0.7722f), (0.7945f, 0.3847f), (1f, 0f)];
	private static readonly Color DarkFlashColor = new(0.17f, 0.11f, 0.25f, 0.25f);
	private static readonly (float, float)[] ScorchGrow = [(0f, 0f), (0.1f, 1f)];
	private static readonly (float, Color)[] ScorchFade =
	[
		(0f, new Color(0.1759f, 0.4683f, 0.6902f, 0f)),
		(0.05f, new Color(0.0568f, 0.5846f, 0.6902f)),
		(0.4827f, new Color(0.6902f, 0.111f, 0.1489f, 0.5725f)),
		(0.743f, new Color(0.6643f, 0.1164f, 0.0889f, 0.2701f)),
		(1f, new Color(0.2896f, 0.1895f, 0.4033f, 0f))
	];
	private static readonly (float, float)[] MoteWidth = [(0f, 1.4f), (0.35f, 0.65f), (1f, 0f)];
	private static readonly (float, float)[] MoteLength = [(0f, 0.5f), (1f, 0f)];
	private static readonly Color MoteCyan = new(0.0824f, 0.9843f, 1f);
	private static readonly Color MoteMagenta = new(1f, 0.0118f, 0.9843f);
	private static readonly Color FlyingShapeColor = new(0.18f, 0.85f, 1f, 0.5f);
	private static readonly (float, float)[] FlyingShapeFade = [(0.1f, 0f), (0.2f, 1f)];
	private static readonly (float, float)[] FlyingShapeErosion = [(0.3f, 0f), (1f, 1f)];
	private static readonly (float, float)[] ImpactSmokeGrow = [(0f, 0.3f), (0.1f, 1f), (0.3f, 1.1f), (0.35f, 1.1f), (0.55f, 1f), (1f, 0.8f)];
	private static readonly (float, Color)[] ImpactSmokeFade =
	[
		(0f, new Color(1f, 0.7373f, 0.3098f, 0f)),
		(0.1f, new Color(1f, 0.2941f, 0.0824f)),
		(0.55f, new Color(0.2431f, 0.1961f, 0.4275f, 0.6706f)),
		(0.7f, new Color(0.1686f, 0.102f, 0.4392f, 0.349f)),
		(1f, new Color(0.1451f, 0.0784f, 0.3216f, 0f))
	];
	private static readonly (float, Color)[] FlashFade =
	[
		(0f, new Color(1f, 0.4196f, 0.0039f, 0f)),
		(0.2f, new Color(1f, 0.8196f, 0.3647f)),
		(0.3159f, new Color(1f, 0.349f, 0.0235f)),
		(0.5f, new Color(1f, 0.2f, 0f, 0.8902f)),
		(0.7326f, new Color(1f, 0.3137f, 0.0431f, 0.4667f)),
		(1f, new Color(0.8824f, 0.2157f, 1f, 0f))
	];
	private static readonly (float, float)[] BlastWidth = [(0f, 0.28f), (0.5f, 1.82f), (1f, 2.24f)];
	private static readonly (float, float)[] BlastLength = [(0f, 0.8f), (0.5f, 1.6f), (1f, 2.4f)];
	private static readonly (float, Color)[] BlastFade =
	[
		(0f, new Color(1f, 0.7765f, 0.3882f)),
		(0.45f, new Color(1f, 0.7647f, 0.0588f)),
		(0.6f, new Color(0.8941f, 0.2706f, 0.149f, 0.702f)),
		(1f, new Color(0.1216f, 0f, 0.1647f, 0f))
	];
	private static readonly (float, float)[] FlareGrow = [(0f, 0f), (0.1f, 1f), (1f, 0f)];
	private static readonly (float, Color)[] FlareFade = [(0f, new Color(1f, 0.7843f, 0.2863f)), (0.7f, new Color(1f, 0.4152f, 0.055f))];
	private static readonly (float, float)[] BurstGrow = [(0f, 0.5f), (0.25f, 1f), (1f, 2f)];
	private static readonly (float, float)[] BurstErosion = [(0f, 0f), (0.2f, 0.3f), (1f, 1f)];
	private static readonly (float, Color)[] BurstFade = [(0.4f, new Color(0.122f, 0.7466f, 1f)), (1f, new Color(0.0923f, 0.2087f, 0.5765f))];

	/// <summary>
	/// 登记一发爆竹飞弹；<paramref name="directory"/> 是贴图目录，<paramref name="textureFor"/> 给出每类发射器的贴图。
	/// 轨道按原版绘制次序（pass）从下到上建立。
	/// </summary>
	internal static void Build(HextechMissileRig rig, string directory, Func<HextechFirecrackerEmitter, HextechMissileTexture> textureFor)
	{
		rig.ScaleUnits(PresentationScale);

		HextechVfxLayer? Layer(string name, HextechFirecrackerEmitter emitter, bool additive, int columns = 1)
		{
			HextechMissileTexture texture = textureFor(emitter);
			return rig.Layer(directory, name, texture.Texture, additive, erosion: texture.Erosion, columns: columns, rows: columns);
		}

		void Trail(string name, HextechFirecrackerEmitter emitter, bool additive, HextechMissileTrail trail)
		{
			HextechMissileTexture texture = textureFor(emitter);
			rig.AddTrail(directory, name, texture.Texture, additive, trail, texture.Erosion);
		}

		// ---- 飞行：*_Mis ----
		AddBodyGlow(rig, Layer("GlowBackdrop", HextechFirecrackerEmitter.Backdrop, additive: false), -5f, 190f * 0.9f, 95f * 0.9f, BackdropColor);
		Trail(
			"Trail",
			HextechFirecrackerEmitter.SmokeTrail,
			additive: false,
			new HextechMissileTrail
			{
				Life = 0.4f,
				ForwardUnits = 20f,
				HalfWidth = life => 35f * HextechVfxCurve.At(TrailWidth, life),
				BirthWidth = emitted => HextechVfxCurve.At(TrailBirthWidth, emitted),
				Color = life => TrailColor * HextechVfxCurve.At(TrailFade, life),
				BirthColor = emitted => Colors.White with { A = HextechVfxCurve.At(TrailBirthFade, emitted) },
				ErosionDrive = TrailErosion,
				UvScale = new Vector2(0.5f, 1f),
				UvScroll = new Vector2(0.8f, 0f)
			});
		Trail(
			"TempTrail",
			HextechFirecrackerEmitter.SmokeTrail,
			additive: false,
			new HextechMissileTrail
			{
				Life = 0.19f,
				ForwardUnits = 20f,
				HalfWidth = life => 45f * HextechVfxCurve.At(TempTrailWidth, life),
				Color = life => Colors.White with { A = 0.25f } * HextechVfxCurve.At(TempTrailFade, life),
				BirthColor = emitted => Colors.White with { A = HextechVfxCurve.At(TempTrailBirthFade, emitted) },
				ErosionDrive = TempTrailErosion,
				UvScale = new Vector2(1f / 1.5f, 1f),
				UvScroll = new Vector2(0.2f, 0f)
			});
		Trail(
			"Ribbon",
			HextechFirecrackerEmitter.Ribbon,
			additive: false,
			new HextechMissileTrail
			{
				Life = 0.23f,
				ForwardUnits = 65f,
				HalfWidth = life => 50f * HextechVfxCurve.At(RibbonWidth, life),
				Color = life => new Color(0.9412f, 0.8235f, 1f, 0.25f) * HextechVfxCurve.At(RibbonFade, life),
				BirthColor = emitted => Colors.White with { A = HextechVfxCurve.At(RibbonBirthFade, emitted) }
			});
		AddBodyGlow(rig, Layer("HaloBlue", HextechFirecrackerEmitter.SoftBall, additive: false), 10f, 145f, 80f, HaloBlue);
		Trail(
			"CoreRibbon",
			HextechFirecrackerEmitter.Ribbon,
			additive: true,
			new HextechMissileTrail
			{
				Life = 0.15f,
				ForwardUnits = -10f,
				HalfWidth = life => 10f * HextechVfxCurve.At(CoreRibbonWidth, life),
				Color = life => CoreRibbonColor with { A = HextechVfxCurve.At(CoreRibbonFade, life) },
				BirthColor = emitted => Colors.White with { A = HextechVfxCurve.At(CoreRibbonBirthFade, emitted) }
			});
		AddBodyGlow(rig, Layer("HaloOrange", HextechFirecrackerEmitter.SoftBall, additive: false), 10f, 110f, 80f, HaloOrange);
		AddBodyGlow(rig, Layer("RocketOutline", HextechFirecrackerEmitter.Rocket, additive: false), 1f, ShadowHalfLength, ShadowHalfWidth, new Color(0f, 0f, 0f, 0.5f));
		AddBodyGlow(rig, Layer("Rocket", HextechFirecrackerEmitter.Rocket, additive: false), 0f, RocketHalfLength, RocketHalfWidth, Colors.White with { A = 0.65f });
		AddFlameShell(rig, Layer("FlameShell", HextechFirecrackerEmitter.FlameShell, additive: true, columns: 2));
		AddJet(rig, Layer("Jet", HextechFirecrackerEmitter.Jet, additive: true));
		AddTailSparks(rig, 2, 0.15f, slot => Layer($"StreakGreen{slot + 1}", HextechFirecrackerEmitter.Mote, additive: true), 20, StreakGreenFade, atlas: false);
		AddTailSparks(rig, 2, 0.25f, slot => Layer($"StreakPink{slot + 1}", HextechFirecrackerEmitter.Mote, additive: true), 30, StreakPinkFade, atlas: false);
		AddTailSparks(rig, 2, 0.1f, slot => Layer($"Spark{slot + 1}", HextechFirecrackerEmitter.Spark, additive: true, columns: 2), 40, SparkFade, atlas: true);

		// ---- 命中：*_Tar ----
		AddImpactGlow(rig, Layer("DarkFlash", HextechFirecrackerEmitter.ImpactGlow, additive: false), 200f, 0.4f, life => DarkFlashColor * new Color(1f, 1f, 1f, HextechVfxCurve.At(DarkFlashFade, life)), 50);
		AddScorch(rig, Layer("Scorch", HextechFirecrackerEmitter.SoftBall, additive: false));
		for (int i = 0; i < 2; i++)
		{
			AddImpactMote(rig, Layer($"MoteCyan{i + 1}", HextechFirecrackerEmitter.Mote, additive: true), MoteCyan, 60 + i);
			AddImpactMote(rig, Layer($"MoteMagenta{i + 1}", HextechFirecrackerEmitter.Mote, additive: true), MoteMagenta, 70 + i);
		}

		AddFlyingShape(rig, Layer("FlyingShape", HextechFirecrackerEmitter.FlyingShapes, additive: true, columns: 2), 80);
		for (int i = 0; i < 2; i++)
		{
			AddImpactSmoke(rig, Layer($"ImpactSmoke{i + 1}", HextechFirecrackerEmitter.ImpactSmoke, additive: false, columns: 2), 90 + i);
		}

		AddImpactGlow(rig, Layer("Flash", HextechFirecrackerEmitter.ImpactGlow, additive: true), 150f, 0.2f, life => Colors.White with { A = 0.3f } * HextechVfxCurve.At(FlashFade, life), 51);
		for (int i = 0; i < 2; i++)
		{
			AddBlastSpike(rig, Layer($"BlastSpike{i + 1}", HextechFirecrackerEmitter.BlastShapes, additive: false, columns: 2), 0.03f + i * 0.1f, 100 + i);
		}

		AddFlare(rig, Layer("Flare", HextechFirecrackerEmitter.Flare, additive: true));
		AddBurst(rig, Layer("Burst", HextechFirecrackerEmitter.Burst, additive: true));
	}

	/// <summary>贴着弹体、颜色恒定的面片（光晕、火箭本体与描边）。</summary>
	private static void AddBodyGlow(HextechMissileRig rig, HextechVfxLayer? layer, float forwardUnits, float halfAlong, float halfAcross, Color color)
	{
		rig.AddBody(
			layer,
			(target, time) =>
			{
				rig.PlaceOnBody(target, time, forwardUnits, halfAlong, halfAcross);
				target.Sprite.Modulate = color;
			});
	}

	/// <summary>
	/// 原版 <c>OrbHead</c>：半胶囊网格（半径 24.7、长 65.9，纵向再乘 4 × 0.5→1.2），圆顶在火箭前方 45 单位处、向后包住弹体，
	/// 贴图每秒沿 U 滚动 -3，溶解阈值在 2 秒寿命里从 0 升到 1。网格按侧视离线渲成 4 帧（U 各错开 1/4）的 2×2 图集，
	/// 每秒 12 帧轮换相当于原版的滚动；长度随寿命按原版缩放曲线伸长。
	/// </summary>
	private static void AddFlameShell(HextechMissileRig rig, HextechVfxLayer? layer)
	{
		rig.AddBody(
			layer,
			(target, time) =>
			{
				float age = time - rig.Launch;
				float halfLength = 65.9f * 4f * Mathf.Lerp(0.5f, 1.2f, age / BodyLife) * 0.5f;
				rig.PlaceOnBody(target, time, 45f - halfLength, halfLength, 24.7f);
				target.SetFrame((int)(age * 12f) % 4, 2, 2);
				target.SetErosion(age / BodyLife);
				target.Sprite.Modulate = FlameColor;
			});
	}

	/// <summary>原版 <c>GlowTop</c>：蓝色锥形光（半宽 47 × 半长 70，再乘 0.9），在火箭前方 15 单位处，尖端朝后。</summary>
	private static void AddJet(HextechMissileRig rig, HextechVfxLayer? layer)
	{
		rig.AddBody(
			layer,
			(target, time) =>
			{
				rig.PlaceOnBody(target, time, 15f, 47f * 0.9f, 70f * 0.9f, -Mathf.Pi * 0.5f);
				target.Sprite.Modulate = JetColor;
			});
	}

	/// <summary>
	/// 原版 <c>Sparks</c>、<c>Sparks1</c>、<c>Sparks2</c>：从火箭尾部（原版 Y = -40）向后喷出，速度在 ±100 横向、0~600 向后的盒子里取，
	/// 阻尼 1、重力 75，沿速度方向拉长；尺寸随寿命 0 → 1 → 1 → 0.1。
	/// </summary>
	private static void AddTailSparks(
		HextechMissileRig rig,
		int slots,
		float life,
		Func<int, HextechVfxLayer?> create,
		int stream,
		(float, Color)[] fade,
		bool atlas)
	{
		rig.AddSpray(
			slots,
			life,
			create,
			(layer, birth, progress, age, particle) =>
			{
				Vector2 back = -rig.DirectionAt(birth);
				Vector2 velocity = (back * 600f * (0.4f + 0.6f * rig.Random01(stream, particle))
					+ back.Orthogonal() * 100f * rig.RandomSigned(stream + 1, particle)) * rig.Unit;
				Vector2 position = rig.PointAt(birth, -50f)
					+ velocity * (1f - MathF.Exp(-age))
					+ new Vector2(0f, 0.5f * 75f * age * age * rig.Unit);
				float grow = HextechVfxCurve.At(SparkGrow, progress);
				float jitter = 0.5f + 0.5f * rig.Random01(stream + 2, particle);
				// 原版尾部火星半宽 16 × 半长 25，光条半宽 10 × 半长 50。
				float halfAcross = (atlas ? 16f : 10f) * jitter * grow;
				float halfAlong = (atlas ? 25f : 50f) * jitter * grow;
				layer.Place(position, halfAlong * 2f * rig.Unit, halfAcross * 2f * rig.Unit, velocity.Angle());
				if (atlas)
				{
					layer.SetFrame((int)(rig.Random01(stream + 3, particle) * 4f), 2, 2);
				}

				layer.Sprite.Modulate = HextechVfxCurve.At(fade, progress);
			});
	}

	private static void AddImpactGlow(HextechMissileRig rig, HextechVfxLayer? layer, float halfUnits, float life, Func<float, Color> color, int stream)
	{
		float rotation = rig.Random01(stream, 0) * Mathf.Tau;
		rig.AddImpact(
			layer,
			0f,
			life,
			(target, progress, _) =>
			{
				rig.PlaceAtTarget(target, Vector2.Zero, halfUnits, halfUnits, rotation);
				target.Sprite.Modulate = color(progress);
			});
	}

	/// <summary>原版 <c>Scorch3</c>：平躺的圆形焦痕（半径 180），由青转红再转紫地褪去；侧视里纵向压扁。</summary>
	private static void AddScorch(HextechMissileRig rig, HextechVfxLayer? layer)
	{
		float alpha = 0.75f * (0.5f + 0.5f * rig.Random01(55, 0));
		rig.AddImpact(
			layer,
			0f,
			0.4f,
			(target, progress, _) =>
			{
				float half = 180f * HextechVfxCurve.At(ScorchGrow, progress);
				rig.PlaceAtTarget(target, Vector2.Zero, half, half * HextechVfxUnits.GroundSquash);
				Color color = HextechVfxCurve.At(ScorchFade, progress);
				target.Sprite.Modulate = color with { A = color.A * alpha };
			});
	}

	/// <summary>原版 <c>motes3</c> / <c>motes4</c>：青色与品红光点以每秒 1200（横）/ 500（纵）向四周迸出，阻尼 7、重力 150，沿速度拉长。</summary>
	private static void AddImpactMote(HextechMissileRig rig, HextechVfxLayer? layer, Color color, int stream)
	{
		Vector2 velocity = new(1200f * rig.RandomSigned(stream, 0), -500f * rig.RandomSigned(stream, 1));
		float life = 0.5f * (0.5f + 0.5f * rig.Random01(stream, 2));
		rig.AddImpact(
			layer,
			0f,
			life,
			(target, progress, age) =>
			{
				float decay = MathF.Exp(-7f * age);
				Vector2 offset = velocity / 7f * (1f - decay) + new Vector2(0f, 0.5f * 150f * age * age);
				Vector2 current = velocity * decay + new Vector2(0f, 150f * age);
				rig.PlaceAtTarget(
					target,
					offset,
					100f * HextechVfxCurve.At(MoteLength, progress) * Mathf.Clamp(current.Length() * 0.012f, 0.3f, 1.5f),
					30f * HextechVfxCurve.At(MoteWidth, progress),
					current.Angle());
				target.Sprite.Modulate = color;
			});
	}

	/// <summary>原版 <c>SpikeShapes2</c>：青色碎光以每秒 1000 单位向外飞散（阻尼 4），沿速度方向半长 185 × 半宽 30，寿命后段溶解。</summary>
	private static void AddFlyingShape(HextechMissileRig rig, HextechVfxLayer? layer, int stream)
	{
		Vector2 velocity = new(1000f * rig.RandomSigned(stream, 0), -300f * rig.RandomSigned(stream, 1));
		float jitter = 0.5f + 0.5f * rig.Random01(stream, 2);
		float life = 0.3f * (0.5f + 0.5f * rig.Random01(stream, 3));
		layer?.SetFrame((int)(rig.Random01(stream, 4) * 4f), 2, 2);
		rig.AddImpact(
			layer,
			0.05f,
			life,
			(target, progress, age) =>
			{
				Vector2 offset = velocity / 4f * (1f - MathF.Exp(-4f * age));
				rig.PlaceAtTarget(target, offset, 185f * jitter * Mathf.Lerp(0.8f, 0.64f, progress), 30f * jitter * 0.8f, velocity.Angle());
				target.SetErosion(HextechVfxCurve.At(FlyingShapeErosion, progress));
				target.Sprite.Modulate = FlyingShapeColor * new Color(1f, 1f, 1f, HextechVfxCurve.At(FlyingShapeFade, progress));
			});
	}

	/// <summary>原版 <c>Smoke3</c>：烟团从半径 80 的球面上以每秒 500 单位向外推开（阻尼 4），由橙红转紫灰，寿命内溶解殆尽。</summary>
	private static void AddImpactSmoke(HextechMissileRig rig, HextechVfxLayer? layer, int stream)
	{
		Vector2 outward = Vector2.FromAngle(rig.Random01(stream, 0) * Mathf.Tau);
		Vector2 start = outward * 80f * rig.Random01(stream, 1);
		float speed = 500f * rig.Random01(stream, 2);
		float half = 50f * (0.5f + 0.5f * rig.Random01(stream, 3));
		float alpha = 0.5f * (0.5f + 0.5f * rig.Random01(stream, 4));
		float life = 0.8f * (0.5f + 0.5f * rig.Random01(stream, 5));
		float rotation = rig.Random01(stream, 6) * Mathf.Tau;
		layer?.SetFrame((int)(rig.Random01(stream, 7) * 4f), 2, 2);
		rig.AddImpact(
			layer,
			0f,
			life,
			(target, progress, age) =>
			{
				float size = half * HextechVfxCurve.At(ImpactSmokeGrow, progress);
				rig.PlaceAtTarget(target, start + outward * speed / 4f * (1f - MathF.Exp(-4f * age)), size, size, rotation);
				target.SetErosion(progress);
				Color color = HextechVfxCurve.At(ImpactSmokeFade, progress);
				target.Sprite.Modulate = color with { A = color.A * alpha };
			});
	}

	/// <summary>
	/// 原版 <c>Spikes2</c>：爆裂尖刺从命中点朝随机方向伸出（射线片：底边在命中点，长度为半长的两倍），先黄后橙再暗紫地褪去。
	/// 原版出生时绕 X、Y 轴各随机转 0~360°，投到屏幕上长宽各按随机角的余弦缩短，这里照样取一个随机的透视缩短。
	/// </summary>
	private static void AddBlastSpike(HextechMissileRig rig, HextechVfxLayer? layer, float delay, int stream)
	{
		float angle = rig.Random01(stream, 0) * Mathf.Tau;
		Vector2 outward = Vector2.FromAngle(angle);
		float halfWidth = 60f * Mathf.Lerp(0.5f, 1.5f, rig.Random01(stream, 1)) * Foreshortening(rig.Random01(stream, 5));
		float halfLength = 115f * Mathf.Lerp(0.7f, 1f, rig.Random01(stream, 2)) * Foreshortening(rig.Random01(stream, 6));
		float life = 0.3f * (0.5f + 0.5f * rig.Random01(stream, 3));
		layer?.SetFrame((int)(rig.Random01(stream, 4) * 4f), 2, 2);
		rig.AddImpact(
			layer,
			delay,
			life,
			(target, progress, _) =>
			{
				float length = halfLength * HextechVfxCurve.At(BlastLength, progress);
				rig.PlaceAtTarget(target, outward * length, halfWidth * HextechVfxCurve.At(BlastWidth, progress), length, angle + Mathf.Pi * 0.5f);
				target.Sprite.Modulate = HextechVfxCurve.At(BlastFade, progress) * new Color(1f, 1f, 1f, 0.5f);
			});
	}

	/// <summary>随机转角下面片投到屏幕的缩短比例（转角余弦的绝对值），下限 0.3，免得退化成细线。</summary>
	private static float Foreshortening(float random01)
	{
		return Math.Max(0.3f, MathF.Abs(MathF.Cos(random01 * Mathf.Pi)));
	}

	/// <summary>原版 <c>MainFlash4</c>：十字星芒（半径 130），0.02 秒内张满、0.2 秒内收回，黄转橙。</summary>
	private static void AddFlare(HextechMissileRig rig, HextechVfxLayer? layer)
	{
		float rotation = rig.Random01(110, 0) * Mathf.Tau;
		rig.AddImpact(
			layer,
			0f,
			0.2f,
			(target, progress, _) =>
			{
				float half = 130f * HextechVfxCurve.At(FlareGrow, progress);
				rig.PlaceAtTarget(target, Vector2.Zero, half, half, rotation);
				target.Sprite.Modulate = HextechVfxCurve.At(FlareFade, progress);
			});
	}

	/// <summary>原版 <c>prestige_Glow2</c>：命中后 0.05 秒的青蓝星爆（半径 100，0.5 → 2 倍），0.1 秒内被溶解吃掉。</summary>
	private static void AddBurst(HextechMissileRig rig, HextechVfxLayer? layer)
	{
		float half = 100f * (0.5f + 0.5f * rig.Random01(120, 0));
		float rotation = rig.Random01(120, 1) * Mathf.Tau;
		rig.AddImpact(
			layer,
			0.05f,
			0.1f,
			(target, progress, _) =>
			{
				float size = half * HextechVfxCurve.At(BurstGrow, progress);
				rig.PlaceAtTarget(target, Vector2.Zero, size, size, rotation);
				target.SetErosion(HextechVfxCurve.At(BurstErosion, progress));
				target.Sprite.Modulate = HextechVfxCurve.At(BurstFade, progress);
			});
	}
}
