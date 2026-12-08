using Godot;

namespace HextechRunes;

/// <summary>
/// 按英雄联盟粒子材质的合成方式画一层贴图：主贴图（可滚动、可取图集的一格）× 乘法贴图，颜色可改由调色板贴图给出，
/// 透明度可按溶解贴图逐步吃掉。只依赖 Godot，不读战斗状态；着色与显隐用 <see cref="Sprite"/> 的 Modulate 与 Visible。
/// </summary>
/// <remarks>
/// 调色板：横坐标取主贴图红通道（暗部到亮部），纵坐标由调用方按粒子寿命给出，与原版 <c>VfxPaletteDefinitionData</c> 一致。
/// 溶解：溶解贴图红通道低于阈值的像素先消失，阈值之上 <c>feather</c> 宽度内渐隐。
/// </remarks>
internal sealed class HextechVfxLayer
{
	internal const string ShaderTemplate = """
		shader_type canvas_item;
		render_mode BLEND_MODE, unshaded;

		uniform sampler2D mult_texture : filter_linear, repeat_enable;
		uniform sampler2D erosion_texture : filter_linear, repeat_enable;
		uniform sampler2D palette_texture : filter_linear, repeat_disable;
		uniform bool use_mult = false;
		uniform bool use_erosion = false;
		uniform bool use_palette = false;
		uniform vec2 uv_scale = vec2(1.0);
		uniform vec2 uv_offset = vec2(0.0);
		uniform vec2 mult_offset = vec2(0.0);
		uniform float mult_rotation = 0.0;
		uniform float erosion = 0.0;
		uniform float erosion_feather = 0.15;
		uniform float palette_v = 1.0;

		// 片元阶段的 COLOR 已经乘过按原始坐标采样的主贴图，这里要的是纯粹的节点着色（Modulate 与顶点色），在顶点阶段取。
		varying vec4 tint;

		void vertex() {
			tint = COLOR;
		}

		void fragment() {
			vec4 base = texture(TEXTURE, UV * uv_scale + uv_offset);
			vec3 rgb = max(base.rgb - vec3(BLACK_FLOOR), vec3(0.0));
			float alpha = base.a;
			if (use_palette) {
				rgb = texture(palette_texture, vec2(clamp(base.r, 0.01, 0.99), clamp(palette_v, 0.01, 0.99))).rgb;
			}
			if (use_mult) {
				vec2 m = UV - vec2(0.5);
				m = vec2(m.x * cos(mult_rotation) - m.y * sin(mult_rotation), m.x * sin(mult_rotation) + m.y * cos(mult_rotation));
				vec4 mult = texture(mult_texture, m + vec2(0.5) + mult_offset);
				rgb *= mult.rgb;
				alpha *= mult.a;
			}
			if (use_erosion) {
				alpha *= smoothstep(erosion, erosion + erosion_feather, texture(erosion_texture, UV).r);
			}
			COLOR = vec4(rgb * tint.rgb, alpha * tint.a);
		}
		""";

	// 混合方式写在着色器的 render_mode 里，加法与普通混合各编译一份，全部图层共用。
	// 原版不带透明通道的贴图靠纯黑底配加法混合隐形，压缩后黑底残留一两级亮度，铺大了会露出方框；加法层把这点底色减掉。
	private static readonly Lazy<Shader> AdditiveShader = new(() => new Shader
	{
		Code = ShaderTemplate.Replace("BLEND_MODE", "blend_add").Replace("BLACK_FLOOR", "0.03")
	});

	private static readonly Lazy<Shader> MixShader = new(() => new Shader
	{
		Code = ShaderTemplate.Replace("BLEND_MODE", "blend_mix").Replace("BLACK_FLOOR", "0.0")
	});

	private readonly ShaderMaterial _material;
	private readonly Vector2 _textureSize;

	private HextechVfxLayer(Sprite2D sprite, ShaderMaterial material, Vector2 textureSize)
	{
		Sprite = sprite;
		_material = material;
		_textureSize = textureSize;
	}

	internal Sprite2D Sprite { get; }

	/// <summary>
	/// 建一层并挂到 <paramref name="parent"/> 下，初始隐藏；任一贴图缺失返回 null。
	/// <paramref name="columns"/> × <paramref name="rows"/> 是主贴图的图集格数，用 <see cref="SetFrame"/> 选格。
	/// </summary>
	internal static HextechVfxLayer? TryCreate(
		Node parent,
		string name,
		string texturePath,
		bool additive,
		string? multPath = null,
		string? erosionPath = null,
		string? palettePath = null,
		int columns = 1,
		int rows = 1)
	{
		Texture2D? texture = HextechTextures.LoadUiTexture(texturePath);
		ShaderMaterial? material = TryCreateMaterial(additive, multPath, erosionPath, palettePath);
		if (texture == null || material == null)
		{
			return null;
		}

		material.SetShaderParameter("uv_scale", new Vector2(1f / columns, 1f / rows));
		Sprite2D sprite = new()
		{
			Name = name,
			Texture = texture,
			Centered = true,
			Visible = false,
			Material = material,
			TextureFilter = CanvasItem.TextureFilterEnum.Linear,
			TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled
		};
		parent.AddChild(sprite);
		// 图集只改贴图坐标：节点仍按整张贴图的尺寸铺开，一格图像铺满整个节点。
		return new HextechVfxLayer(sprite, material, new Vector2(Math.Max(texture.GetWidth(), 1), Math.Max(texture.GetHeight(), 1)));
	}

	/// <summary>同一套合成材质，供 <see cref="Line2D"/> 之类自带贴图坐标的节点使用；任一贴图缺失返回 null。</summary>
	internal static ShaderMaterial? TryCreateMaterial(bool additive, string? multPath = null, string? erosionPath = null, string? palettePath = null)
	{
		ShaderMaterial material = new()
		{
			Shader = (additive ? AdditiveShader : MixShader).Value
		};
		return TryBind(material, "mult_texture", "use_mult", multPath)
			&& TryBind(material, "erosion_texture", "use_erosion", erosionPath)
			&& TryBind(material, "palette_texture", "use_palette", palettePath)
				? material
				: null;
	}

	/// <summary>摆到 <paramref name="position"/>（父节点坐标），缩放成 <paramref name="width"/> × <paramref name="height"/> 像素并显示。</summary>
	internal void Place(Vector2 position, float width, float height, float rotation = 0f)
	{
		Sprite.Position = position;
		Sprite.Rotation = rotation;
		Sprite.Scale = new Vector2(width / _textureSize.X, height / _textureSize.Y);
		Sprite.Visible = true;
	}

	internal void Hide()
	{
		Sprite.Visible = false;
	}

	/// <summary>主贴图整体平移（滚动贴图，或在图集里选格之外再偏移）。</summary>
	internal void SetScroll(Vector2 offset)
	{
		_material.SetShaderParameter("uv_offset", offset);
	}

	/// <summary>主贴图在节点上重复的次数（沿拉长方向平铺的光束用）；与图集选格不同时使用。</summary>
	internal void SetTiling(Vector2 repeats)
	{
		_material.SetShaderParameter("uv_scale", repeats);
	}

	/// <summary>选图集里的第 <paramref name="index"/> 格（按行从左到右）。</summary>
	internal void SetFrame(int index, int columns, int rows)
	{
		_material.SetShaderParameter("uv_offset", new Vector2(index % columns / (float)columns, index / columns % rows / (float)rows));
	}

	internal void SetMult(Vector2 offset, float rotation = 0f)
	{
		_material.SetShaderParameter("mult_offset", offset);
		_material.SetShaderParameter("mult_rotation", rotation);
	}

	internal void SetErosion(float amount, float feather = 0.15f)
	{
		_material.SetShaderParameter("erosion", amount);
		_material.SetShaderParameter("erosion_feather", feather);
	}

	internal void SetPaletteRow(float v)
	{
		_material.SetShaderParameter("palette_v", v);
	}

	private static bool TryBind(ShaderMaterial material, string sampler, string toggle, string? path)
	{
		if (path == null)
		{
			return true;
		}

		Texture2D? texture = HextechTextures.LoadUiTexture(path);
		if (texture == null)
		{
			return false;
		}

		material.SetShaderParameter(sampler, texture);
		material.SetShaderParameter(toggle, true);
		return true;
	}
}

/// <summary>
/// 原版（三维、俯视）粒子搬到本游戏（二维、侧视）时共用的换算。
/// 平躺在地面上的贴花纵向压扁成椭圆，世界竖直方向直接对应屏幕向上，正对镜头的面片原样正对屏幕；
/// 环绕身体的东西由各特效自己拆成身后与身前两半。
/// </summary>
internal static class HextechVfxUnits
{
	/// <summary>英雄联盟里英雄的碰撞直径（半径 65 单位）；目标碰撞框的宽度按这么多单位算。</summary>
	internal const float ChampionWidth = 130f;

	/// <summary>地面圆在侧视画面里的纵横比。</summary>
	internal const float GroundSquash = 0.36f;

	/// <summary>每原版单位的像素数；碰撞框宽度先夹到 120 ~ 360，避免极小或极大的目标把特效缩放得离谱。</summary>
	internal static float PixelsPerUnit(float hitboxWidth)
	{
		return Mathf.Clamp(hitboxWidth, 120f, 360f) / ChampionWidth;
	}

	/// <summary>地面坐标（x 向右，z 朝向镜头）加离地高度，换成屏幕坐标。</summary>
	internal static Vector2 Project(Vector2 ground, float height)
	{
		return new Vector2(ground.X, ground.Y * GroundSquash - height);
	}
}

/// <summary>
/// 一次性特效的时间表：每条轨道是一个图层在 [延迟, 延迟 + 寿命) 内的摆放函数，其余时间隐藏。
/// 整个特效是时间的纯函数，调用方每帧给出已播放秒数即可，不保存粒子状态。
/// </summary>
internal sealed class HextechVfxTimeline
{
	private readonly List<(HextechVfxLayer Layer, float Delay, float Life, Action<HextechVfxLayer, float, float> Step)> _tracks = [];

	/// <summary>最后一条轨道结束的时刻。</summary>
	internal float Duration { get; private set; }

	/// <summary>
	/// 加一条轨道；<paramref name="layer"/> 为 null（贴图缺失）时跳过。
	/// <paramref name="step"/> 的参数依次是图层、寿命进度（0 到 1）、已存活秒数。
	/// </summary>
	internal void Add(HextechVfxLayer? layer, float delay, float life, Action<HextechVfxLayer, float, float> step)
	{
		if (layer == null || life <= 0f)
		{
			return;
		}

		_tracks.Add((layer, delay, life, step));
		Duration = Math.Max(Duration, delay + life);
	}

	internal void Apply(float time)
	{
		foreach ((HextechVfxLayer layer, float delay, float life, Action<HextechVfxLayer, float, float> step) in _tracks)
		{
			float age = time - delay;
			if (age < 0f || age >= life)
			{
				layer.Hide();
				continue;
			}

			step(layer, age / life, age);
		}
	}
}

/// <summary>原版粒子曲线的取值：关键帧按时间升序，首尾之外取端点值，中间线性插值。</summary>
internal static class HextechVfxCurve
{
	internal static float At((float Time, float Value)[] keys, float t)
	{
		for (int i = 1; i < keys.Length; i++)
		{
			if (t < keys[i].Time)
			{
				return Mathf.Lerp(keys[i - 1].Value, keys[i].Value, Weight(keys[i - 1].Time, keys[i].Time, t));
			}
		}

		return keys[^1].Value;
	}

	internal static Vector2 At((float Time, Vector2 Value)[] keys, float t)
	{
		for (int i = 1; i < keys.Length; i++)
		{
			if (t < keys[i].Time)
			{
				return keys[i - 1].Value.Lerp(keys[i].Value, Weight(keys[i - 1].Time, keys[i].Time, t));
			}
		}

		return keys[^1].Value;
	}

	internal static Color At((float Time, Color Value)[] keys, float t)
	{
		for (int i = 1; i < keys.Length; i++)
		{
			if (t < keys[i].Time)
			{
				return keys[i - 1].Value.Lerp(keys[i].Value, Weight(keys[i - 1].Time, keys[i].Time, t));
			}
		}

		return keys[^1].Value;
	}

	/// <summary>曲线从 0 到 <paramref name="t"/> 的积分（速度曲线换算成位移或转角时用）；首个关键帧之前按其值算。</summary>
	internal static float Integral((float Time, float Value)[] keys, float t)
	{
		float total = 0f;
		float previousTime = 0f;
		float previousValue = keys[0].Value;
		foreach ((float time, float value) in keys)
		{
			if (time >= t)
			{
				break;
			}

			total += (previousValue + value) * 0.5f * (time - previousTime);
			previousTime = time;
			previousValue = value;
		}

		return total + (previousValue + At(keys, t)) * 0.5f * (t - previousTime);
	}

	private static float Weight(float t0, float t1, float t)
	{
		return t1 <= t0 ? 1f : Mathf.Clamp((t - t0) / (t1 - t0), 0f, 1f);
	}
}
