using System.Reflection;
using Godot;
using HarmonyLib;
using FormVfxKind = HextechRunes.HextechFormVfxSafetyHooks.FormVfxKind;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using System.Text.Json;

namespace HextechRunes.Tests;

internal static partial class Program
{
	[HextechTest]
	private static void MadScientistOrbLayoutOnlyTweensFirstTen()
	{
		Equal(10, HextechPlayerRuneHooks.ResolveTweenedOrbCount(true, 11, 11), "the eleventh Mad Scientist orb should skip layout tweening");
		Equal(10, HextechPlayerRuneHooks.ResolveTweenedOrbCount(true, 40, 40), "Mad Scientist tween work should stay capped as slots grow");
		Equal(7, HextechPlayerRuneHooks.ResolveTweenedOrbCount(true, 40, 7), "the first ten visible slots should keep their normal tween");
		Equal(11, HextechPlayerRuneHooks.ResolveTweenedOrbCount(false, 11, 11), "non-Mad Scientist large layouts should keep existing tween behavior");

		MethodInfo layout = typeof(HextechPlayerRuneHooks).GetMethod(
			"OrbTweenLayoutPrefixCore",
			BindingFlags.Static | BindingFlags.NonPublic)
			?? throw new MissingMethodException(nameof(HextechPlayerRuneHooks), "OrbTweenLayoutPrefixCore");
		MethodInfo[] calls = PatchProcessor.GetOriginalInstructions(layout)
			.Select(static instruction => instruction.operand)
			.OfType<MethodInfo>()
			.ToArray();
		Expect(
			calls.Any(static method => method.DeclaringType == typeof(Engine) && method.Name == nameof(Engine.GetProcessFrames)),
			"Mad Scientist orb layout should coalesce duplicate work within one process frame");
		Expect(
			calls.Any(static method => method.Name == "set_Position"),
			"overflow orbs should move directly to their unchanged layout target");
	}

	[HextechTest]
	private static void SymphonyOfWarPreservesDemonAndSerpentFormVfx()
	{
		Expect(
			HextechFormVfxSafetyHooks.ShouldPreserveExistingForSymphony(
				FormVfxKind.Demon,
				FormVfxKind.Serpent),
			"Symphony of War should preserve Serpent Form VFX when Demon Form is added");
		Expect(
			HextechFormVfxSafetyHooks.ShouldPreserveExistingForSymphony(
				FormVfxKind.Serpent,
				FormVfxKind.Demon),
			"Symphony of War should preserve Demon Form VFX when Serpent Form is added");
		Expect(
			HextechFormVfxSafetyHooks.ShouldPreserveExistingForSymphony(
				FormVfxKind.Other,
				FormVfxKind.Demon),
			"later non-Symphony forms should not erase Demon Form VFX");
		Expect(
			HextechFormVfxSafetyHooks.ShouldPreserveExistingForSymphony(
				FormVfxKind.Other,
				FormVfxKind.Serpent),
			"later non-Symphony forms should not erase Serpent Form VFX");
		Expect(
			!HextechFormVfxSafetyHooks.ShouldPreserveExistingForSymphony(
				FormVfxKind.Other,
				FormVfxKind.Other),
			"non-Symphony forms should retain vanilla last-form-wins behavior");
		Expect(
			!HextechFormVfxSafetyHooks.ShouldPreserveExistingForSymphony(
				FormVfxKind.Demon,
				FormVfxKind.Demon),
			"reapplying a form should replace its stale same-type VFX");
	}

	/// <summary>
	/// 批处理不再拦截任何 Hook.* 分发点:它只管一组并行飞行动画(替代逐张内置动画)和进场偏移。
	/// 出牌事件由代表牌走原版 CardCmd.AutoPlay 如实发出。
	/// </summary>
	[HextechTest]
	private static void FormAutoPlayBatchOnlySuppressesDuplicateFlyVfx()
	{
		DemonForm firstCard = new();
		DemonForm secondCard = new();
		DemonForm outsideCard = new();
		HextechFormAutoPlayBatchState batch = new([firstCard, secondCard]);

		using (batch.BeginPowerCardFlyVfxPreview([firstCard, secondCard]))
		{
			Expect(batch.ShouldPlayPowerCardFlyVfx(firstCard), "form batch should show the first card in its group VFX");
			Expect(batch.ShouldPlayPowerCardFlyVfx(secondCard), "form batch should show later cards in its group VFX");
		}
		Expect(!batch.ShouldPlayPowerCardFlyVfx(firstCard), "form batch should suppress the first card's built-in duplicate VFX");
		Expect(!batch.ShouldPlayPowerCardFlyVfx(secondCard), "form batch should suppress later cards' built-in duplicate VFX");
		Expect(batch.ShouldPlayPowerCardFlyVfx(outsideCard), "form batch should not suppress VFX for non-batch cards");

		string[] hookTargets = BuildPatchManifest()
			.Where(line => line.StartsWith("combat.form-auto-play", StringComparison.Ordinal))
			.Where(line => line.Contains("MegaCrit.Sts2.Core.Hooks.Hook.", StringComparison.Ordinal))
			.ToArray();
		Expect(hookTargets.Length == 0, "form batch must not patch any Hook.* dispatcher: " + string.Join("; ", hookTargets));
	}

	[HextechTest]
	private static void FormAutoPlayBatchOffsetsCardsBeforeTheyEnterPlay()
	{
		DemonForm firstCard = new();
		DemonForm middleCard = new();
		DemonForm lastCard = new();
		DemonForm outsideCard = new();
		HextechFormAutoPlayBatchState batch = new([firstCard, middleCard, lastCard]);

		Expect(batch.TryGetHorizontalOffset(firstCard, out float firstOffset), "first form should have an entry offset");
		Expect(batch.TryGetHorizontalOffset(middleCard, out float middleOffset), "middle form should have an entry offset");
		Expect(batch.TryGetHorizontalOffset(lastCard, out float lastOffset), "last form should have an entry offset");
		Equal(-190f, firstOffset, "first form should enter left of center");
		Equal(0f, middleOffset, "middle form should enter at center");
		Equal(190f, lastOffset, "last form should enter right of center");
		Expect(!batch.TryGetHorizontalOffset(outsideCard, out _), "non-batch cards should keep the vanilla play target");
	}

	/// <summary>
	/// 代表牌走原版结算自己的数值 × 出牌次数;次要牌的贡献 = Σ(数值 × 各自出牌次数),0 次不贡献。
	/// 代表牌优先选流电牌,保证整批只触发一次电击。
	/// </summary>
	[HextechTest]
	private static void FormAutoPlaySecondaryContributionSumsAmountTimesPlayCount()
	{
		decimal total = HextechFormAutoPlayHooks.SumSecondaryContribution([(2m, 1), (2m, 2), (3m, 0)]);
		Equal(6m, total, "secondary contribution should weight each card by its own play count and skip zero plays");
		Equal(0m, HextechFormAutoPlayHooks.SumSecondaryContribution([]), "no secondaries means no extra power");

		// 规范模型不能读 DynamicVars;这里只验证代表牌的选择规则。
		DemonForm first = new();
		DemonForm second = new();
		Expect(
			ReferenceEquals(HextechFormAutoPlayHooks.SelectPrimary([first, second]), first),
			"without galvanized the first form is the representative");
		Equal(1m, HextechFormAutoPlayHooks.GetFormAmount(new ReaperForm()), "reaper form contributes one stack per play without touching dynamic vars");
	}

	[HextechTest]
	private static void FormAutoPlayBatchCombinesOnlyEffectNeutralEnchantments()
	{
		Expect(HextechFormAutoPlayHooks.IsCombinedEffectSafeEnchantment(null), "unenchanted forms should combine");
		Expect(
			HextechFormAutoPlayHooks.IsCombinedEffectSafeEnchantment(new MegaCrit.Sts2.Core.Models.Enchantments.Clone()),
			"forms enchanted only with Clone should combine");
		Expect(
			!HextechFormAutoPlayHooks.IsCombinedEffectSafeEnchantment(new MegaCrit.Sts2.Core.Models.Enchantments.Sharp()),
			"forms with effect-changing enchantments should keep the per-card path");
		Expect(
			!HextechFormAutoPlayHooks.IsCombinedEffectSafeEnchantment(new UniversalSpiral()),
			"forms with replay enchantments should keep the per-card path");
	}

	/// <summary>
	/// 按原版重建的死亡之环与米凯尔的祝福：骨架里按文件名引用的贴图都要在各自目录里，目录里也不留无人引用的贴图。
	/// </summary>
	[HextechTest]
	private static void RebuiltLeagueVfxTexturesMatchTheirRigs()
	{
		string effects = Path.Combine(AuditRoot, "assets", "images", "effects");
		foreach ((string directory, string rig) in new[]
		{
			("circle_of_death", "HextechCircleOfDeathRig.cs"),
			("mikaels_blessing", "HextechMikaelsBlessingRig.cs"),
			("divine_intervention", "HextechDivineInterventionRig.cs"),
			("magic_missile", "HextechMagicMissileVfx.cs"),
			("twin_flames", "HextechTwinFlamesVfx.cs"),
			("light_em_up", "HextechLightEmUpVfx.cs")
		})
		{
			string source = File.ReadAllText(Path.Combine(AuditRoot, "src", "Hooks", "UI", rig));
			string[] referenced = System.Text.RegularExpressions.Regex.Matches(source, "\"([a-z0-9]+(?:[_-][a-z0-9]+)+)\"")
				.Select(match => match.Groups[1].Value)
				.Distinct(StringComparer.Ordinal)
				.ToArray();
			string[] onDisk = Directory.EnumerateFiles(Path.Combine(effects, directory), "*.png")
				.Select(file => Path.GetFileNameWithoutExtension(file))
				.ToArray();
			Expect(referenced.Length > 0, $"{rig} should reference textures by file name");
			string[] missing = referenced.Except(onDisk, StringComparer.Ordinal).ToArray();
			Expect(missing.Length == 0, $"{rig} textures missing from effects/{directory}: " + string.Join(", ", missing));
			string[] unused = onDisk.Except(referenced, StringComparer.Ordinal).ToArray();
			Expect(unused.Length == 0, $"unreferenced effects/{directory} textures: " + string.Join(", ", unused));
		}

		foreach (string path in new[] { HextechAssets.HandOfBaronAuraRunePath, HextechAssets.HandOfBaronAuraRuneMultPath, HextechAssets.HandOfBaronOverlayPath, HextechAssets.HandOfBaronAuraSmokePath, HextechAssets.SoftRingEffectPath, HextechAssets.MikaelsBlessingAoeRunePath })
		{
			string relative = path[HextechAssets.ImageRoot.Length..];
			Expect(File.Exists(Path.Combine(AuditRoot, "assets", "images", relative)), "vfx texture missing from assets: " + relative);
		}
	}

	/// <summary>
	/// 男爵纹路接管立绘材质的规矩：只接管空材质和原版色相材质；着色器保留原版色相参数名，
	/// 原版之后调色相（<c>SetScaleAndHue</c> 直接写当前材质的 <c>h</c>）才不会落空。
	/// </summary>
	[HextechTest]
	private static void HandOfBaronOverlayOnlyTakesOverPlainOrHueMaterials()
	{
		Expect(HandOfBaronOverlayVisual.CanTakeOver(hasMaterial: false, shaderPath: null), "a body without a material can be covered");
		Expect(HandOfBaronOverlayVisual.CanTakeOver(hasMaterial: true, shaderPath: HandOfBaronOverlayVisual.VanillaHueShaderPath), "the vanilla hue material can be covered");
		Expect(!HandOfBaronOverlayVisual.CanTakeOver(hasMaterial: true, shaderPath: "res://shaders/vfx/potion/vfx_potion_liquid_overlay_shader.gdshader"), "the potion overlay keeps the body while it plays");
		Expect(!HandOfBaronOverlayVisual.CanTakeOver(hasMaterial: true, shaderPath: null), "a custom material is left alone");

		foreach (string uniform in new[] { "uniform float h:", "uniform float s:", "uniform float v " })
		{
			Expect(HandOfBaronOverlayVisual.ShaderCode.Contains(uniform, StringComparison.Ordinal), "overlay shader should keep the vanilla hue uniform: " + uniform);
		}

		float level = 0f;
		for (int i = 0; i < 60; i++)
		{
			level = HandOfBaronOverlayVisual.StepLevel(level, wanted: true, 1f / 60f);
		}

		Equal(1f, level, "overlay is fully in after a second");
		Expect(HandOfBaronOverlayVisual.StepLevel(level, wanted: false, 0.1f) < 1f, "overlay fades once it is no longer wanted");
		Equal(0f, HandOfBaronOverlayVisual.StepLevel(0.01f, wanted: false, 0.1f), "overlay level stops at zero");

		// 纹路大小只看图集总面积：图集按一半比例导出（面积四分之一），纹路在图集里也只占一半边长，屏幕上大小不变。
		Equal(HandOfBaronOverlayVisual.AtlasTileSize(1024f * 1024f) / 2f, HandOfBaronOverlayVisual.AtlasTileSize(512f * 512f), "overlay tile follows the atlas export scale");
		Expect(HandOfBaronOverlayVisual.AtlasTileSize(0f) > 0f, "overlay tile falls back when the atlas cannot be read");
	}

	/// <summary>原版粒子曲线的取值与积分，以及三维地面坐标到侧视屏幕坐标的换算。</summary>
	[HextechTest]
	private static void VfxCurvesAndGroundProjectionFollowTheSourceData()
	{
		(float, float)[] keys = [(0.2f, 1f), (0.6f, 3f), (1f, 0f)];
		Equal(1f, HextechVfxCurve.At(keys, 0f), "curve before the first key holds its value");
		Equal(2f, HextechVfxCurve.At(keys, 0.4f), "curve interpolates between keys");
		Equal(0f, HextechVfxCurve.At(keys, 2f), "curve after the last key holds its value");
		// 0~0.2 按首值 1 → 0.2；0.2~0.6 梯形 (1+3)/2*0.4 = 0.8；0.6~1 梯形 (3+0)/2*0.4 = 0.6。
		Expect(Math.Abs(HextechVfxCurve.Integral(keys, 1f) - 1.6f) < 1e-5f, "curve integral covers the whole range");
		Expect(Math.Abs(HextechVfxCurve.Integral(keys, 0.4f) - 0.5f) < 1e-5f, "curve integral stops mid-segment");

		// 地面上朝镜头的 100 单位只占屏幕纵向的一小段，离地高度原样向上。
		Vector2 projected = HextechVfxUnits.Project(new Vector2(40f, 100f), 30f);
		Expect(Math.Abs(projected.X - 40f) < 1e-5f, "ground x maps straight to screen x");
		Expect(Math.Abs(projected.Y - (100f * HextechVfxUnits.GroundSquash - 30f)) < 1e-5f, "ground depth is squashed and height goes up");
		Expect(Math.Abs(HextechVfxUnits.PixelsPerUnit(260f) - 2f) < 1e-5f, "a 260px hitbox is one champion width (130 units)");
		Expect(Math.Abs(HextechVfxUnits.PixelsPerUnit(10000f) - 360f / HextechVfxUnits.ChampionWidth) < 1e-5f, "oversized hitboxes are clamped");
	}

	/// <summary>原始图片按文件头识别编码：打包后特效贴图的路径仍是 .png，内容可能是 WebP。</summary>
	[HextechTest]
	private static void RawImageFormatIsDetectedFromTheFileHeader()
	{
		byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D];
		byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10];
		byte[] webp = [.. "RIFF"u8, 0x24, 0, 0, 0, .. "WEBPVP8 "u8];
		byte[] wave = [.. "RIFF"u8, 0x24, 0, 0, 0, .. "WAVEfmt "u8];
		Equal(HextechTextures.RawImageFormat.Png, HextechTextures.DetectRawImageFormat(png), "png header");
		Equal(HextechTextures.RawImageFormat.Jpeg, HextechTextures.DetectRawImageFormat(jpeg), "jpeg header");
		Equal(HextechTextures.RawImageFormat.WebP, HextechTextures.DetectRawImageFormat(webp), "webp header");
		Equal(HextechTextures.RawImageFormat.Png, HextechTextures.DetectRawImageFormat(wave), "other RIFF containers are not webp");
		Equal(HextechTextures.RawImageFormat.Png, HextechTextures.DetectRawImageFormat([]), "empty input falls back to png");
	}

	/// <summary>
	/// 打包时特效目录的 PNG 会换成有损 WebP，被着色器当数据读的贴图除外：选择界面粒子数据里的溶解图与颜色查找图、
	/// 特效骨架里按 erosion / palette 传入的贴图。打包脚本里的无损清单必须正好是这些文件。
	/// </summary>
	[HextechTest]
	private static void PackedEffectDataTexturesStayLossless()
	{
		string images = Path.Combine(AuditRoot, "assets", "images");
		HextechKiwiVfxLibrary library = HextechKiwiVfxLibrary.Parse(
			File.ReadAllText(Path.Combine(images, "effects", "kiwi_selection", "kiwi_selection_vfx.json")));
		HashSet<string> expected = new(StringComparer.Ordinal);
		foreach (HextechKiwiVfxEmitter emitter in library.Systems.Values.SelectMany(static emitters => emitters))
		{
			if (emitter.Erosion != null)
			{
				expected.Add($"images/{emitter.Erosion.Texture}.png");
			}

			if (emitter.ColorTexture != null)
			{
				expected.Add($"images/{emitter.ColorTexture}.png");
			}
		}

		foreach ((string directory, string rig) in new[]
		{
			("circle_of_death", "HextechCircleOfDeathRig.cs"),
			("mikaels_blessing", "HextechMikaelsBlessingRig.cs"),
			("divine_intervention", "HextechDivineInterventionRig.cs"),
			("magic_missile", "HextechMagicMissileVfx.cs"),
			("twin_flames", "HextechTwinFlamesVfx.cs"),
			("light_em_up", "HextechLightEmUpVfx.cs")
		})
		{
			string source = File.ReadAllText(Path.Combine(AuditRoot, "src", "Hooks", "UI", rig));
			foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(source, "(?:erosion|palette): \"([a-z0-9_-]+)\""))
			{
				expected.Add($"images/effects/{directory}/{match.Groups[1].Value}.png");
			}
		}

		string packScript = File.ReadAllText(Path.Combine(AuditRoot, "tools", "pack_mod.gd"));
		System.Text.RegularExpressions.Match list = System.Text.RegularExpressions.Regex.Match(
			packScript,
			@"const LOSSLESS_FILES: Array\[String\] = \[(.*?)\]",
			System.Text.RegularExpressions.RegexOptions.Singleline);
		Expect(list.Success, "pack_mod.gd should declare LOSSLESS_FILES");
		string[] listed = System.Text.RegularExpressions.Regex.Matches(list.Groups[1].Value, "\"([^\"]+)\"")
			.Select(match => match.Groups[1].Value)
			.ToArray();
		string[] unlisted = expected.Except(listed, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
		Expect(unlisted.Length == 0, "data textures that would be packed as lossy WebP: " + string.Join(", ", unlisted));
		string[] stale = listed.Except(expected, StringComparer.Ordinal).ToArray();
		Expect(stale.Length == 0, "LOSSLESS_FILES entries no longer read as data: " + string.Join(", ", stale));
		string[] missing = listed.Where(path => !File.Exists(Path.Combine(AuditRoot, "assets", path))).ToArray();
		Expect(missing.Length == 0, "LOSSLESS_FILES entries missing from assets: " + string.Join(", ", missing));
	}
}
