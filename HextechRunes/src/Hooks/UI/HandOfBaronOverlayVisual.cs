using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace HextechRunes;

/// <summary>
/// 男爵之手罩在立绘上的紫色纹路：我方持有者的角色和他的奥斯提，以及敌方持有时的全部怪物。
/// 原版英雄联盟的做法是把单位自己的模型放大 1% 再画一遍、贴滚动的纹路贴图并加色混合；
/// 这里换成给立绘的普通材质套一层着色器，在同一次绘制里把纹路加到立绘颜色上，立绘的透明度就是遮罩；
/// 纹路按图层各自的贴图坐标铺，每个部件带着自己那一块纹路动。
/// </summary>
/// <remarks>
/// 换材质走的是原版药水泼洒覆盖层（<c>NCreatureVisuals.TryApplyLiquidOverlay</c>）同一条路，并与它相互让位：
/// 只在立绘的普通材质为空或是原版色相材质时接管，接管时把色相参数带过来；
/// 原版之后再调色相会直接写到当前材质上，所以着色器保留同名的 <c>h</c>/<c>s</c>/<c>v</c>。
/// 药水覆盖层生效期间不抢；它结束时会把我们的材质放回去，届时不该显示就再还原。
/// 带自定义材质的立绘不处理，保持原样。
/// </remarks>
internal sealed class HandOfBaronOverlayVisual : HextechCreatureAttachedVisual
{
	private const string LogTag = "BaronOverlay";
	private const string DisplayName = "Hand of Baron overlay visual";

	/// <summary>原版色相材质的着色器；只认它和空材质，别的都当作自定义外观。</summary>
	internal const string VanillaHueShaderPath = "res://shaders/hsv.gdshader";

	/// <summary>
	/// 整张纹路贴图铺开的边长，占图集总面积开方的比例。立绘各部件摊平后的总面积和它在屏幕上的大小成正比，
	/// 这样不管图集按什么比例导出（原版从骨架的六分之一到三分之二都有），纹路在屏幕上都约是半个身位宽。
	/// </summary>
	internal const float TilePerAtlasSide = 0.35f;
	private const float FallbackTileSize = 512f;

	/// <summary>纹路叠加的最大强度。原版是满强度加色，在二维立绘上整只发紫，这里收到一半左右。</summary>
	private const float Strength = 0.5f;
	private const float FadeInSeconds = 0.5f;
	private const float FadeOutSeconds = 0.8f;

	/// <summary>
	/// 色相部分与原版 <c>res://shaders/hsv.gdshader</c> 逐行一致（参数同名、缺省值同为不变色）；
	/// 纹路按图集像素铺开并随时间滚动：每个图层（部件）各自带着自己那一块纹路，跟着部件一起移动、旋转和变形，
	/// 和原版模型上按贴图坐标分块的效果一致。取样时在周围一圈再取八个点做柔化（<c>softness</c> 是这一圈的半径，按整张贴图的比例），
	/// 亮纹和底色之间过渡得更缓。颜色直接加在立绘上；半透明的部分（脚下的影子）不加，
	/// 和原版药水覆盖层只盖不透明像素是同一个考虑。
	/// </summary>
	internal const string ShaderCode = """
		shader_type canvas_item;
		render_mode blend_mix;
		uniform sampler2D overlay_texture : repeat_enable, filter_linear;
		uniform float tile_size = 240.0;
		uniform vec2 scroll_rate = vec2(0.2, 0.1);
		uniform float strength = 0.0;
		uniform float softness = 0.05;
		uniform float h: hint_range(0,1) = 1;
		uniform float s: hint_range(0,5) = 1;
		uniform float v = 1;
		varying vec4 modulate_color;
		void vertex() {
			modulate_color = COLOR;
		}
		void fragment() {
			mat3 RGB_to_YIQ = mat3(
				vec3(0.2989,  0.5959,  0.2115),
				vec3(0.5870, -0.2774, -0.5229),
				vec3(0.1140, -0.3216,  0.3114));
			vec4 col = texture(TEXTURE, UV);
			col.rgb = RGB_to_YIQ * col.rgb;
			float hue = 1.0 - h;
			hue = mix(0, 6.283185, hue);
			float sin_hue = sin(hue);
			float cos_hue = cos(hue);
			mat3 hue_shift = mat3(
				vec3(1.0, 0, 0),
				vec3(0, cos_hue, -sin_hue),
				vec3(0, sin_hue, cos_hue));
			col.rgb *= hue_shift;
			mat3 sat_shift = mat3(
				vec3(1.0, 0, 0),
				vec3(0, s, 0),
				vec3(0, 0, s));
			col.rgb = sat_shift * col.rgb;
			col.rgb = mix(vec3(0,0,0), col.rgb, v);
			col.rgb = inverse(RGB_to_YIQ) * col.rgb;
			col *= modulate_color;
			vec2 at = UV / TEXTURE_PIXEL_SIZE / tile_size + TIME * scroll_rate;
			vec3 glow = texture(overlay_texture, at).rgb * 0.2;
			for (int i = 0; i < 8; i++) {
				float angle = float(i) * 0.7853982;
				glow += texture(overlay_texture, at + vec2(cos(angle), sin(angle)) * softness).rgb * 0.1;
			}
			col.rgb += glow * strength * smoothstep(0.5, 0.9, col.a);
			COLOR = col;
		}
		""";

	private static readonly Lazy<Shader> OverlayShader = new(() => new Shader { Code = ShaderCode });
	private static readonly StringName OverlayTextureParameter = "overlay_texture";
	private static readonly StringName TileSizeParameter = "tile_size";
	private static readonly StringName StrengthParameter = "strength";
	private static readonly StringName[] HueParameters = ["h", "s", "v"];

	private ShaderMaterial? _overlay;
	private Material? _saved;
	private float _level;

	private HandOfBaronOverlayVisual(NCreature creature)
		: base(creature, LogTag, DisplayName)
	{
	}

	protected override Node? FrameNode => Creature;

	internal static void TryAttach(NCreature? creature)
	{
		TryAttach(
			creature,
			LogTag,
			DisplayName,
			static node => node.Hitbox != null && node.Entity != null,
			static node => new HandOfBaronOverlayVisual(node));
	}

	/// <summary>当前的普通材质能否被纹路材质接管：空材质，或原版色相材质。</summary>
	internal static bool CanTakeOver(bool hasMaterial, string? shaderPath)
	{
		return !hasMaterial || shaderPath == VanillaHueShaderPath;
	}

	/// <summary>纹路强度朝目标淡入淡出一步。</summary>
	internal static float StepLevel(float level, bool wanted, float delta)
	{
		return wanted
			? Mathf.Min(1f, level + delta / FadeInSeconds)
			: Mathf.Max(0f, level - delta / FadeOutSeconds);
	}

	private static bool ShouldShow(NCreature node)
	{
		if (node.Entity is not { IsAlive: true } creature)
		{
			return false;
		}

		if (creature.Player is { } player)
		{
			return player.GetRelic<HandOfBaronRune>() != null;
		}

		if (creature.PetOwner is { } petOwner)
		{
			return HandOfBaronRune.IsOstyOf(petOwner, creature) && petOwner.GetRelic<HandOfBaronRune>() != null;
		}

		return creature.Monster != null
			&& HextechMayhemModifier.FindIn(creature.CombatState?.RunState) is { } modifier
			&& modifier.HasActiveMonsterHex(MonsterHexKind.HandOfBaron);
	}

	protected override bool Start()
	{
		if (HextechTextures.LoadUiTexture(HextechAssets.HandOfBaronOverlayPath) is not { } texture)
		{
			return false;
		}

		_overlay = new ShaderMaterial { Shader = OverlayShader.Value };
		_overlay.SetShaderParameter(OverlayTextureParameter, texture);
		_overlay.SetShaderParameter(StrengthParameter, 0f);
		return true;
	}

	protected override bool Tick()
	{
		if (_overlay is not { } overlay)
		{
			return false;
		}

		if (Creature.Visuals is not { } visuals || !GodotObject.IsInstanceValid(visuals) || visuals.SpineBody is not { } spine)
		{
			return true;
		}

		bool wanted = ShouldShow(Creature);
		Material? current = spine.GetNormalMaterial();
		if (!ReferenceEquals(current, overlay))
		{
			if (!wanted || !CanTakeOver(current != null, (current as ShaderMaterial)?.Shader?.ResourcePath))
			{
				return true;
			}

			TakeOver(spine, overlay, current);
		}

		_level = StepLevel(_level, wanted, ClampedFrameDelta(Creature));
		if (!wanted && _level <= 0f)
		{
			GiveBack(spine);
			return true;
		}

		overlay.SetShaderParameter(StrengthParameter, _level * Strength);
		return true;
	}

	private void TakeOver(MegaSprite spine, ShaderMaterial overlay, Material? current)
	{
		_saved = current;
		if (current is ShaderMaterial hue)
		{
			foreach (StringName parameter in HueParameters)
			{
				overlay.SetShaderParameter(parameter, hue.GetShaderParameter(parameter));
			}
		}
		else
		{
			foreach (StringName parameter in HueParameters)
			{
				overlay.SetShaderParameter(parameter, 1f);
			}
		}

		overlay.SetShaderParameter(TileSizeParameter, AtlasTileSize(AtlasArea(spine)));
		spine.SetNormalMaterial(overlay);
	}

	private void GiveBack(MegaSprite spine)
	{
		spine.SetNormalMaterial(_saved!);
		_saved = null;
		_level = 0f;
	}

	/// <summary>纹路在图集像素里的铺开边长，由图集各页面积之和决定。</summary>
	internal static float AtlasTileSize(float atlasArea)
	{
		return atlasArea > 0f ? TilePerAtlasSide * Mathf.Sqrt(atlasArea) : FallbackTileSize;
	}

	/// <summary>立绘图集各页的面积之和；读不到时返回 0。</summary>
	private static float AtlasArea(MegaSprite spine)
	{
		if (spine.BoundObject.Get("skeleton_data_res").AsGodotObject() is not { } data
			|| data.Get("atlas_res").AsGodotObject() is not { } atlas)
		{
			return 0f;
		}

		float area = 0f;
		foreach (Variant page in atlas.Call("get_textures").AsGodotArray())
		{
			if (page.AsGodotObject() is Texture2D texture)
			{
				area += texture.GetWidth() * (float)texture.GetHeight();
			}
		}

		return area;
	}

	protected override void Release()
	{
		if (_overlay is not { } overlay)
		{
			return;
		}

		_overlay = null;
		if (GodotObject.IsInstanceValid(Creature)
			&& Creature.Visuals is { } visuals
			&& GodotObject.IsInstanceValid(visuals)
			&& visuals.SpineBody is { } spine
			&& ReferenceEquals(spine.GetNormalMaterial(), overlay))
		{
			GiveBack(spine);
		}
	}
}
