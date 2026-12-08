namespace HextechRunes;

/// <summary>
/// 点亮他们！的发射器贴图：原版这个海克斯没有专属粒子，技能 <c>Augment_ARAM_LightemUp_Spell</c> / <c>_Spell2</c> 的飞弹经共享解析表指向
/// <c>Kiwi_Augment_Set_Firecracker_Mis</c>，命中是同表的 <c>Kiwi_Augment_Set_Firecracker_Tar</c>。
/// 发射器参数与双生火焰相同，重建见 <see cref="HextechFirecrackerMissileVfx"/>；贴图在 <see cref="HextechAssets.LightEmUpEffectImages"/>，出处见目录内 SOURCE.md。
/// </summary>
internal static class HextechLightEmUpVfx
{
	internal static void Build(HextechMissileRig rig)
	{
		HextechFirecrackerMissileVfx.Build(rig, HextechAssets.LightEmUpEffectImages, TextureFor);
	}

	private static HextechMissileTexture TextureFor(HextechFirecrackerEmitter emitter)
	{
		return emitter switch
		{
			HextechFirecrackerEmitter.Rocket => new("base_kiwi_augment_firecrackeronhitmissile_side"),
			HextechFirecrackerEmitter.FlameShell => new("base_head_trail01c_2x2", erosion: "base_noisec"),
			HextechFirecrackerEmitter.Jet => new("base_mask01"),
			HextechFirecrackerEmitter.Backdrop => new("base_aura_self_02"),
			HextechFirecrackerEmitter.SoftBall => new("common_ball32_02"),
			HextechFirecrackerEmitter.Spark => new("base_sparks_01"),
			HextechFirecrackerEmitter.Mote => new("base_glow5"),
			HextechFirecrackerEmitter.SmokeTrail => new("base_root_mesh_cloud_05", erosion: "base_einstein_01_mult"),
			HextechFirecrackerEmitter.Ribbon => new("base_item_spectral_trail"),
			HextechFirecrackerEmitter.ImpactGlow => new("sett_skin19_aura_self_03"),
			HextechFirecrackerEmitter.BlastShapes => new("teemo_skin37_ba_blastshapes"),
			HextechFirecrackerEmitter.FlyingShapes => new("teemo_skin37_r_animeshapes02", erosion: "teemo_skin37_r_erosionshapes01"),
			HextechFirecrackerEmitter.Flare => new("teemo_skin37_q_mask02"),
			HextechFirecrackerEmitter.ImpactSmoke => new("teemo_skin37_smoke_05", erosion: "teemo_skin37_noise"),
			HextechFirecrackerEmitter.Burst => new("sett_skin19_ba_impactt", erosion: "sett_skin19_ba_impacttero"),
			_ => throw new ArgumentOutOfRangeException(nameof(emitter), emitter, null)
		};
	}
}
