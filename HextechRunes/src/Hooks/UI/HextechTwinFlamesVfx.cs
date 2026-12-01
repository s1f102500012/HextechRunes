namespace HextechRunes;

/// <summary>
/// 双生火焰的发射器贴图：原版 <c>Augment_TwinFire_Mis</c>（友方配色，敌方配色的 <c>_Mis_Enemy</c> 不用）与 <c>Augment_TwinFire_Tar</c>。
/// 发射器参数与爆竹飞弹相同，重建见 <see cref="HextechFirecrackerMissileVfx"/>；贴图在 <see cref="HextechAssets.TwinFlamesEffectImages"/>，出处见目录内 SOURCE.md。
/// </summary>
internal static class HextechTwinFlamesVfx
{
	internal static void Build(HextechMissileRig rig)
	{
		HextechFirecrackerMissileVfx.Build(rig, HextechAssets.TwinFlamesEffectImages, TextureFor);
	}

	private static HextechMissileTexture TextureFor(HextechFirecrackerEmitter emitter)
	{
		return emitter switch
		{
			HextechFirecrackerEmitter.Rocket => new("base_kiwi_augment_firecrackeronhitmissile_side"),
			HextechFirecrackerEmitter.FlameShell => new("base_head_trail01c_2x2", erosion: "base_noisec"),
			HextechFirecrackerEmitter.Jet => new("base_mask01"),
			HextechFirecrackerEmitter.Backdrop => new("fiora_skin80_3026_items_glow_03"),
			HextechFirecrackerEmitter.SoftBall => new("common_ball32_02"),
			HextechFirecrackerEmitter.Spark => new("base_sparks_01"),
			HextechFirecrackerEmitter.Mote => new("base_glow5"),
			HextechFirecrackerEmitter.SmokeTrail => new("base_root_mesh_cloud_05", erosion: "3026_items_einstein_01_mult"),
			HextechFirecrackerEmitter.Ribbon => new("base_item_spectral_trail"),
			HextechFirecrackerEmitter.ImpactGlow => new("sett_skin19_aura_self_03"),
			HextechFirecrackerEmitter.BlastShapes => new("teemo_skin37_ba_blastshapes"),
			HextechFirecrackerEmitter.FlyingShapes => new("aurelionsol_base_r_animeshapes02", erosion: "teemo_skin37_r_erosionshapes01"),
			HextechFirecrackerEmitter.Flare => new("teemo_skin37_q_mask02"),
			HextechFirecrackerEmitter.ImpactSmoke => new("teemo_base_smoke_01", erosion: "tristana_skin41_noise"),
			HextechFirecrackerEmitter.Burst => new("sett_skin19_ba_impactt", erosion: "sett_skin19_ba_impacttero"),
			_ => throw new ArgumentOutOfRangeException(nameof(emitter), emitter, null)
		};
	}
}
