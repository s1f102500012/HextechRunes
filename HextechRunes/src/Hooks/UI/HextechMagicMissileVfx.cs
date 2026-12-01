using Godot;

namespace HextechRunes;

/// <summary>
/// 魔法飞弹的发射器数据，按原版两个粒子系统重建：<c>Augment_ARAM_MagicMissile_Mis_Close</c>
/// （飞行中只有三条拖尾：暗红能量波、橙色亮芯与加法红晕，没有弹头模型）和 <c>Augment_ARAM_MagicMissile_tar</c>
/// （命中时的压暗底、四格闪光、黄色星芒与橙红辉光、紫红碎片）。贴图在 <see cref="HextechAssets.MagicMissileEffectImages"/>，出处见目录内 SOURCE.md。
/// </summary>
internal static class HextechMagicMissileVfx
{
	private const int ShardCount = 6;
	// 原版星芒与辉光的调色板取 64 行中的第 6 行（黑 → 暗红 → 橙 → 近白），纵坐标取该行中心。
	private const float HitPaletteRow = 6.5f / 64f;

	private static readonly (float, float)[] BlendTrailWidth = [(0f, 0.5f), (0.2f, 2f), (1f, 0.5f)];
	private static readonly (float, float)[] BlendTrailErosion = [(0f, 0.15f), (0.5582f, 0.3131f), (0.5802f, 0.8951f), (1f, 1f)];
	private static readonly Color BlendTrailColor = new(1f, 0.2115f, 0.2115f);
	private static readonly (float, float)[] BlendTrailFade = [(0f, 0f), (0.1f, 0f), (0.15f, 1f), (0.8f, 0.5f), (1f, 0f)];
	// 原版出生透明度随发射器寿命（0.7 秒）变化：0.105 秒内淡入，0.63 秒后淡出。
	private static readonly (float, float)[] BlendTrailBirthFade = [(0f, 0f), (0.105f, 1f), (0.63f, 1f), (0.7f, 0f)];

	private static readonly (float, float)[] BrightTrailWidth = [(0f, 0f), (0.1f, 0f), (0.6f, 4f), (1f, 0.1f)];
	private static readonly (float, Color)[] BrightTrailFade =
	[
		(0.2f, Colors.White),
		(0.6f, new Color(0.6602f, 0.1011f, 0.1409f)),
		(1f, new Color(0.4236f, 0.0438f, 0.0271f, 0f))
	];
	private static readonly (float, float)[] BrightTrailBirthFade = [(0f, 0f), (0.035f, 1f)];
	private static readonly Color BrightTrailColor = new(1f, 0.6446f, 0.2111f);
	private static readonly Color BrightTrailGlowColor = new(1f, 0.25f, 0.19f, 0.42f);

	private static readonly (float, float)[] HitCoreGrow = [(0f, 0f), (0.2f, 1f), (1f, 0f)];
	private static readonly Color HitCoreColor = new(1f, 0.9162f, 0f);
	private static readonly (float, float)[] DarkGlowGrow = [(0f, 0.5f), (1f, 5f)];
	private static readonly (float, float)[] DarkGlowFade = [(0.35f, 1f), (1f, 0f)];
	private static readonly (float, float)[] FlashGrow = [(0f, 0f), (0.3f, 1.2f), (1f, 1.5f)];
	private static readonly (float, Color)[] FlashFade =
	[
		(0f, new Color(1f, 0.8911f, 0.7098f)),
		(0.3f, new Color(1f, 0.3699f, 0.1529f)),
		(0.5f, new Color(0.3334f, 0.0314f, 0.5804f)),
		(1f, new Color(0.3373f, 0.0863f, 0.1325f, 0f))
	];
	private static readonly (float, float)[] ShardWidth = [(0f, 0.7f), (0.3f, 0.5f), (1f, 0f)];
	private static readonly (float, Color)[] ShardFade =
	[
		(0f, new Color(1f, 0.6038f, 0.1686f)),
		(0.2f, new Color(1f, 0.241f, 0.1529f)),
		(0.7f, new Color(0.4495f, 0.0275f, 1f, 0.5804f)),
		(1f, new Color(0.2476f, 0f, 0.4549f, 0f))
	];

	/// <summary>登记一发魔法飞弹的全部发射器；轨道按原版绘制次序（pass）从下到上建立。</summary>
	internal static void Build(HextechMissileRig rig)
	{
		const string Dir = HextechAssets.MagicMissileEffectImages;

		// ---- 飞行：Augment_ARAM_MagicMissile_Mis_Close ----
		rig.AddTrail(
			Dir,
			"BlendTrail",
			"briar_base_e_energywave_alpha1",
			additive: false,
			new HextechMissileTrail
			{
				Life = 0.4f,
				HalfWidth = life => 12f * HextechVfxCurve.At(BlendTrailWidth, life),
				Color = life => BlendTrailColor with { A = HextechVfxCurve.At(BlendTrailFade, life) },
				BirthColor = emitted => Colors.White with { A = HextechVfxCurve.At(BlendTrailBirthFade, emitted) },
				ErosionDrive = BlendTrailErosion,
				UvScale = new Vector2(1f, 0.7f),
				UvScroll = new Vector2(0.5f, 0f)
			},
			erosion: "tft8_starguardian_noise08");
		AddBrightTrail(rig, Dir, "BrightTrail", additive: false, 2f, BrightTrailColor);
		AddBrightTrail(rig, Dir, "BrightTrailGlow", additive: true, 4f, BrightTrailGlowColor);

		// ---- 命中：Augment_ARAM_MagicMissile_tar ----
		AddShards(rig, Dir);
		rig.AddSubtractiveImpact(
			Dir,
			"FlashDarkGlow",
			"circle_01",
			0f,
			0.2f,
			(sprite, life) =>
			{
				rig.PlaceSpriteAtTarget(sprite, 30f * HextechVfxCurve.At(DarkGlowGrow, life));
				sprite.Modulate = Colors.White with { A = HextechVfxCurve.At(DarkGlowFade, life) };
			});

		int flashFrame = (int)(rig.Random01(1, 0) * 4f);
		float flashSize = 40f * (0.5f + 0.5f * rig.Random01(1, 1));
		float flashRotation = rig.Random01(1, 2) * Mathf.Tau;
		HextechVfxLayer? flash = rig.Layer(Dir, "FlashHit", "flash_2x2", additive: false, columns: 2, rows: 2);
		flash?.SetFrame(flashFrame, 2, 2);
		rig.AddImpact(
			flash,
			0f,
			0.2f,
			(layer, life, _) =>
			{
				float half = flashSize * HextechVfxCurve.At(FlashGrow, life);
				rig.PlaceAtTarget(layer, Vector2.Zero, half, half, flashRotation);
				layer.Sprite.Modulate = HextechVfxCurve.At(FlashFade, life);
			});

		AddHitCore(rig, rig.Layer(Dir, "BrightFlash", "augment_magicmissile_hitcore", additive: false, palette: "hiteffect_gradient_64"), HitCoreColor, 3);
		AddHitCore(rig, rig.Layer(Dir, "BrightFlashAdd", "augment_magicmissile_hitcore_add", additive: true, palette: "hiteffect_gradient_64"), Colors.White, 4);
	}

	/// <summary>原版两条同形的亮芯拖尾：寿命 0.12 秒，新节点先没有宽度、寿命六成处最粗，颜色由亮转暗红。</summary>
	private static void AddBrightTrail(HextechMissileRig rig, string directory, string name, bool additive, float halfWidth, Color color)
	{
		rig.AddTrail(
			directory,
			name,
			"thresh_skin05_z_hold_01",
			additive,
			new HextechMissileTrail
			{
				Life = 0.12f,
				HalfWidth = life => halfWidth * HextechVfxCurve.At(BrightTrailWidth, life),
				Color = life => color * HextechVfxCurve.At(BrightTrailFade, life),
				BirthColor = emitted => Colors.White with { A = HextechVfxCurve.At(BrightTrailBirthFade, emitted) }
			});
	}

	private static void AddHitCore(HextechMissileRig rig, HextechVfxLayer? layer, Color color, int stream)
	{
		float rotation = rig.Random01(stream, 0) * Mathf.Tau;
		layer?.SetPaletteRow(HitPaletteRow);
		rig.AddImpact(
			layer,
			0f,
			0.26f,
			(target, life, _) =>
			{
				float half = 100f * HextechVfxCurve.At(HitCoreGrow, life);
				rig.PlaceAtTarget(target, Vector2.Zero, half, half, rotation);
				target.Sprite.Modulate = color;
			});
	}

	/// <summary>原版一次迸出 15 片、各自朝随机方向飞散并沿速度方向拉长；这里取 6 片。</summary>
	private static void AddShards(HextechMissileRig rig, string directory)
	{
		for (int i = 0; i < ShardCount; i++)
		{
			// 原版速度在 ±(300, 300, 400) 的盒子里取，纵深一维按地面压扁折进屏幕纵向。
			Vector2 velocity = new(
				300f * rig.RandomSigned(10, i),
				-300f * rig.RandomSigned(11, i) + 400f * HextechVfxUnits.GroundSquash * rig.RandomSigned(12, i));
			float life = 0.5f * (0.5f + 0.5f * rig.Random01(13, i));
			float halfWidth = 30f * (0.5f + 0.5f * rig.Random01(14, i));
			float halfLength = 45f * (0.5f + 0.5f * rig.Random01(15, i));
			HextechVfxLayer? shard = rig.Layer(directory, $"Shard{i + 1}", "hiteffect_shards", additive: false, columns: 2, rows: 2);
			shard?.SetFrame((int)(rig.Random01(16, i) * 4f), 2, 2);
			rig.AddImpact(
				shard,
				0f,
				life,
				(layer, progress, age) =>
				{
					rig.PlaceAtTarget(
						layer,
						velocity * age,
						halfWidth * HextechVfxCurve.At(ShardWidth, progress),
						halfLength,
						velocity.Angle() + Mathf.Pi * 0.5f);
					layer.Sprite.Modulate = HextechVfxCurve.At(ShardFade, progress);
				});
		}
	}
}
