using Godot;

namespace HextechRunes;

/// <summary>
/// 一发飞弹的一次性演出骨架：出手延迟 → 沿二次贝塞尔弧线飞向目标 → 抵达时目标身上爆开 → 拖尾与火星自然消散。
/// 骨架只负责弹道、时间表和三种原版粒子形态（贴着弹体的面片、世界空间的拖尾、飞行途中持续喷出的粒子），
/// 具体用哪些发射器、什么贴图与曲线由各飞弹的数据类在 <see cref="TryCreate"/> 的回调里登记。
/// 只依赖 Godot；整个演出是时间的纯函数，调用方每帧给出已播放秒数。
/// </summary>
/// <remarks>
/// 随机量（火星方向、碎片大小等）由飞弹序号与两端坐标算出的种子经散列取得，同一发重放时画面一致，不使用随机数生成器。
/// 弹体坐标系照原版飞弹粒子：前进方向是飞行切线，原版的 Y 偏移沿切线前后摆放；尺寸用原版单位，弹体按施法者换算，命中按目标换算。
/// </remarks>
internal sealed class HextechMissileRig
{
	private readonly HextechVfxTimeline _timeline = new();
	private readonly List<Action<float>> _continuous = [];
	private readonly Node2D _root;
	private readonly Vector2 _from;
	private readonly Vector2 _control;
	private readonly int _seed;
	private float _continuousEnd;

	private HextechMissileRig(Node2D root, Vector2 from, Vector2 control, Vector2 to, float launch, float flight, float unit, float targetUnit, int missileIndex)
	{
		_root = root;
		_from = from;
		_control = control;
		Target = to;
		Launch = launch;
		Flight = flight;
		Unit = unit;
		TargetUnit = targetUnit;
		_seed = unchecked(missileIndex * 40503 ^ (int)MathF.Round(from.X) * 73856093 ^ (int)MathF.Round(to.X) * 19349663 ^ (int)MathF.Round(control.Y) * 83492791);
	}

	/// <summary>出手时刻（秒）。</summary>
	internal float Launch { get; }

	/// <summary>飞行时长（秒）。</summary>
	internal float Flight { get; }

	/// <summary>弹道抵达目标的时刻；命中轨道从这里起算。</summary>
	internal float Arrival => Launch + Flight;

	/// <summary>弹体与拖尾每原版单位的像素数。</summary>
	internal float Unit { get; private set; }

	/// <summary>命中爆发每原版单位的像素数。</summary>
	internal float TargetUnit { get; private set; }

	/// <summary>
	/// 把这发飞弹的全部尺寸、位移与速度按 <paramref name="factor"/> 缩放，弹道与时刻不变；须在登记发射器之前调用。
	/// 给原版体量与模组里的用途对不上的飞弹用（原版是范围爆炸、模组里是打单体的小飞弹）。
	/// </summary>
	internal void ScaleUnits(float factor)
	{
		Unit *= factor;
		TargetUnit *= factor;
	}

	/// <summary>命中点（<c>root</c> 坐标系）。</summary>
	internal Vector2 Target { get; }

	/// <summary>全部轨道播完的秒数。</summary>
	internal float Duration => Math.Max(_timeline.Duration, _continuousEnd);

	/// <summary>
	/// 在 <paramref name="root"/> 里建一发飞弹：从 <paramref name="from"/> 出发、以 <paramref name="control"/> 为贝塞尔控制点飞向 <paramref name="to"/>，
	/// <paramref name="launch"/> 秒后出手、飞 <paramref name="flight"/> 秒。<paramref name="build"/> 登记这种飞弹的全部发射器。
	/// 两点重合或贴图全部缺失时返回 null。
	/// </summary>
	internal static HextechMissileRig? TryCreate(
		Node2D root,
		Vector2 from,
		Vector2 control,
		Vector2 to,
		float launch,
		float flight,
		float unit,
		float targetUnit,
		int missileIndex,
		Action<HextechMissileRig> build)
	{
		if (from.DistanceSquaredTo(to) < 1f || flight <= 0f)
		{
			return null;
		}

		HextechMissileRig rig = new(root, from, control, to, launch, flight, unit, targetUnit, missileIndex);
		build(rig);
		return rig.Duration > 0f ? rig : null;
	}

	internal void Apply(float time)
	{
		_timeline.Apply(time);
		foreach (Action<float> apply in _continuous)
		{
			apply(time);
		}
	}

	// ---- 弹道 ----

	/// <summary>
	/// 飞行进度（0 到 1）到弧线参数的换算：起步约为平均速度的三分之一、末段加速，像出膛后被推进的弹体；
	/// 抵达时刻不受影响。
	/// </summary>
	private static float Ease(float progress)
	{
		return progress * (0.35f + 0.65f * progress);
	}

	private float CurveParameterAt(float time)
	{
		return Ease(Mathf.Clamp((time - Launch) / Flight, 0f, 1f));
	}

	/// <summary>弹体中心在 <paramref name="time"/> 时刻的位置；出手前停在起点，抵达后停在终点。</summary>
	internal Vector2 PositionAt(float time)
	{
		float s = CurveParameterAt(time);
		return _from.Lerp(_control, s).Lerp(_control.Lerp(Target, s), s);
	}

	/// <summary>弹体在 <paramref name="time"/> 时刻的前进方向（单位向量）。</summary>
	internal Vector2 DirectionAt(float time)
	{
		float s = CurveParameterAt(time);
		Vector2 tangent = (_control - _from) * (1f - s) + (Target - _control) * s;
		return tangent.LengthSquared() > 1e-6f ? tangent.Normalized() : _from.DirectionTo(Target);
	}

	/// <summary>弹体坐标系里沿前进方向偏 <paramref name="forwardUnits"/> 原版单位的点。</summary>
	internal Vector2 PointAt(float time, float forwardUnits)
	{
		return PositionAt(time) + DirectionAt(time) * forwardUnits * Unit;
	}

	// ---- 随机量 ----

	/// <summary>
	/// 第 <paramref name="stream"/> 组第 <paramref name="index"/> 个随机量，落在 [0, 1)。由种子散列得出，
	/// 同一发飞弹每帧取到同一个值，所以画面仍是时间的纯函数。
	/// </summary>
	internal float Random01(int stream, int index)
	{
		unchecked
		{
			uint h = (uint)_seed ^ (uint)(stream * 0x27d4eb2d) ^ (uint)(index * 0x165667b1);
			h ^= h >> 15;
			h *= 0x85ebca6b;
			h ^= h >> 13;
			h *= 0xc2b2ae35;
			h ^= h >> 16;
			return (h & 0xFFFFFF) / 16777216f;
		}
	}

	/// <summary>[-1, 1) 内的随机量。</summary>
	internal float RandomSigned(int stream, int index)
	{
		return Random01(stream, index) * 2f - 1f;
	}

	// ---- 图层 ----

	/// <summary>在 <paramref name="directory"/> 下按文件名（不含扩展名）建一层，用法同 <see cref="HextechVfxLayer.TryCreate"/>。</summary>
	internal HextechVfxLayer? Layer(
		string directory,
		string name,
		string texture,
		bool additive,
		string? mult = null,
		string? erosion = null,
		string? palette = null,
		int columns = 1,
		int rows = 1)
	{
		return HextechVfxLayer.TryCreate(
			_root,
			name,
			directory + texture + ".png",
			additive,
			mult == null ? null : directory + mult + ".png",
			erosion == null ? null : directory + erosion + ".png",
			palette == null ? null : directory + palette + ".png",
			columns,
			rows);
	}

	/// <summary>
	/// 贴着弹体的面片：出手到抵达之间显示，抵达即消失（原版飞弹命中时销毁）。
	/// <paramref name="step"/> 的参数依次是图层与当前绝对时刻，用 <see cref="PlaceOnBody"/> 摆放。
	/// </summary>
	internal void AddBody(HextechVfxLayer? layer, Action<HextechVfxLayer, float> step)
	{
		_timeline.Add(layer, Launch, Flight, (target, _, age) => step(target, Launch + age));
	}

	/// <summary>
	/// 把面片摆在弹体上：中心沿前进方向偏 <paramref name="forwardUnits"/>，贴图横轴（U）顺着前进方向，
	/// 沿飞行方向半长 <paramref name="halfAlongUnits"/>、横向半宽 <paramref name="halfAcrossUnits"/>（原版单位）。
	/// </summary>
	internal void PlaceOnBody(HextechVfxLayer layer, float time, float forwardUnits, float halfAlongUnits, float halfAcrossUnits, float extraRotation = 0f)
	{
		layer.Place(
			PointAt(time, forwardUnits),
			halfAlongUnits * 2f * Unit,
			halfAcrossUnits * 2f * Unit,
			DirectionAt(time).Angle() + extraRotation);
	}

	/// <summary>
	/// 命中爆发：抵达后 <paramref name="delay"/> 秒起播，寿命 <paramref name="life"/> 秒；
	/// <paramref name="step"/> 的参数依次是图层、寿命进度（0 到 1）、已存活秒数。
	/// </summary>
	internal void AddImpact(HextechVfxLayer? layer, float delay, float life, Action<HextechVfxLayer, float, float> step)
	{
		_timeline.Add(layer, Arrival + delay, life, step);
	}

	/// <summary>
	/// 减法混合的命中面片（原版混合模式 2，按"压暗"理解：贴图亮处把底下画面减暗），用于给随后的亮闪打底。
	/// <paramref name="step"/> 的参数依次是精灵、寿命进度；用 <see cref="PlaceSpriteAtTarget"/> 摆放。
	/// </summary>
	internal void AddSubtractiveImpact(string directory, string name, string texture, float delay, float life, Action<Sprite2D, float> step)
	{
		Texture2D? image = HextechTextures.LoadUiTexture(directory + texture + ".png");
		if (image == null || life <= 0f)
		{
			return;
		}

		Sprite2D sprite = new()
		{
			Name = name,
			Texture = image,
			Centered = true,
			Visible = false,
			TextureFilter = CanvasItem.TextureFilterEnum.Linear,
			Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Sub }
		};
		_root.AddChild(sprite);
		float start = Arrival + delay;
		_continuous.Add(time =>
		{
			float age = time - start;
			sprite.Visible = age >= 0f && age < life;
			if (sprite.Visible)
			{
				step(sprite, age / life);
			}
		});
		_continuousEnd = Math.Max(_continuousEnd, start + life);
	}

	/// <summary>把精灵摆在命中点，直径 <paramref name="radiusUnits"/> × 2（目标单位）。</summary>
	internal void PlaceSpriteAtTarget(Sprite2D sprite, float radiusUnits)
	{
		sprite.Position = Target;
		sprite.Scale = Vector2.One * (radiusUnits * 2f * TargetUnit / Math.Max(sprite.Texture.GetWidth(), 1));
	}

	/// <summary>在命中点偏 <paramref name="offsetUnits"/>（目标单位）处摆一个半宽 × 半高的面片。</summary>
	internal void PlaceAtTarget(HextechVfxLayer layer, Vector2 offsetUnits, float halfWidthUnits, float halfHeightUnits, float rotation = 0f)
	{
		layer.Place(Target + offsetUnits * TargetUnit, halfWidthUnits * 2f * TargetUnit, halfHeightUnits * 2f * TargetUnit, rotation);
	}

	/// <summary>
	/// 飞行途中持续喷出的粒子：<paramref name="slots"/> 个图层轮流发射，每个图层每 <paramref name="life"/> 秒重生一次，
	/// 合起来相当于每秒 slots / life 颗；最后一颗在抵达时刻前出生，之后自然熄灭。
	/// <paramref name="create"/> 按槽位序号建图层；<paramref name="step"/> 的参数依次是图层、出生时刻、寿命进度、已存活秒数、粒子编号（取随机量用）。
	/// </summary>
	internal void AddSpray(int slots, float life, Func<int, HextechVfxLayer?> create, Action<HextechVfxLayer, float, float, float, int> step)
	{
		float spacing = life / slots;
		for (int slot = 0; slot < slots; slot++)
		{
			HextechVfxLayer? layer = create(slot);
			if (layer == null)
			{
				continue;
			}

			float first = Launch + slot * spacing;
			if (first > Arrival)
			{
				layer.Hide();
				continue;
			}

			int lastCycle = (int)MathF.Floor((Arrival - first) / life);
			int slotIndex = slot;
			_continuous.Add(time =>
			{
				int cycle = Math.Min((int)MathF.Floor((time - first) / life), lastCycle);
				float birth = first + cycle * life;
				float age = time - birth;
				if (cycle < 0 || age >= life)
				{
					layer.Hide();
					return;
				}

				step(layer, birth, age / life, age, cycle * slots + slotIndex);
			});
			_continuousEnd = Math.Max(_continuousEnd, first + lastCycle * life + life);
		}
	}

	/// <summary>
	/// 世界空间的拖尾：飞行途中每一刻在弹体上留下一个节点，节点存活 <see cref="HextechMissileTrail.Life"/> 秒，
	/// 相邻节点连成带状网格，宽度与颜色按各节点的年龄取值；抵达后不再留新节点，旧节点逐个老去消失。
	/// <paramref name="erosion"/> 是溶解贴图，阈值按节点年龄取 <see cref="HextechMissileTrail.ErosionDrive"/>。
	/// </summary>
	internal void AddTrail(string directory, string name, string texture, bool additive, HextechMissileTrail trail, string? erosion = null)
	{
		HextechMissileTrailMesh? mesh = HextechMissileTrailMesh.TryCreate(
			_root,
			name,
			directory + texture + ".png",
			additive,
			erosion == null ? null : directory + erosion + ".png",
			trail);
		if (mesh == null)
		{
			return;
		}

		_continuous.Add(time => mesh.Apply(this, time));
		_continuousEnd = Math.Max(_continuousEnd, Arrival + trail.Life);
	}
}

/// <summary>一条拖尾的原版参数；曲线都按节点寿命进度（0 = 刚留下，1 = 将消失）取值，宽度与位移用原版单位。</summary>
internal sealed class HextechMissileTrail
{
	/// <summary>节点寿命（秒）。</summary>
	internal required float Life { get; init; }

	/// <summary>节点留在弹体前方多远（原版单位，负值在后方）。</summary>
	internal float ForwardUnits { get; init; }

	/// <summary>半宽随寿命进度的曲线。</summary>
	internal required Func<float, float> HalfWidth { get; init; }

	/// <summary>颜色（含透明度）随寿命进度的曲线。</summary>
	internal required Func<float, Color> Color { get; init; }

	/// <summary>按节点出生时距出手的秒数再乘的宽度（原版随发射器寿命变化的出生缩放）；为空时恒为 1。</summary>
	internal Func<float, float>? BirthWidth { get; init; }

	/// <summary>按节点出生时距出手的秒数再乘的颜色（原版随发射器寿命变化的出生颜色）；为空时为白色。</summary>
	internal Func<float, Color>? BirthColor { get; init; }

	/// <summary>溶解阈值随寿命进度的关键帧，至多 4 个；为空时不溶解。</summary>
	internal (float Time, float Value)[]? ErosionDrive { get; init; }

	/// <summary>贴图沿拖尾（U = 寿命进度）与横向的重复次数。</summary>
	internal Vector2 UvScale { get; init; } = Vector2.One;

	/// <summary>贴图每秒平移量。</summary>
	internal Vector2 UvScroll { get; init; }
}

/// <summary>
/// 拖尾的带状网格：<see cref="Polygon2D"/> 两侧各一列顶点，顶点色给出按年龄的颜色，贴图横坐标是寿命进度；
/// 溶解阈值按寿命进度在着色器里取，所以同一条拖尾新的一端完整、老的一端先被吃掉。
/// </summary>
internal sealed class HextechMissileTrailMesh
{
	private const int Samples = 20;

	private const string ShaderTemplate = """
		shader_type canvas_item;
		render_mode BLEND_MODE, unshaded;

		uniform sampler2D erosion_texture : filter_linear, repeat_enable;
		uniform bool use_erosion = false;
		uniform vec2 uv_scale = vec2(1.0);
		uniform vec2 uv_offset = vec2(0.0);
		uniform vec4 drive_time = vec4(0.0, 1.0, 1.0, 1.0);
		uniform vec4 drive_value = vec4(0.0);
		uniform float erosion_feather = 0.15;

		// 节点着色（顶点色）在顶点阶段取，理由同 HextechVfxLayer。
		varying vec4 tint;

		void vertex() {
			tint = COLOR;
		}

		float drive(float t) {
			if (t <= drive_time.x) {
				return drive_value.x;
			}
			if (t <= drive_time.y) {
				return mix(drive_value.x, drive_value.y, (t - drive_time.x) / max(drive_time.y - drive_time.x, 1e-4));
			}
			if (t <= drive_time.z) {
				return mix(drive_value.y, drive_value.z, (t - drive_time.y) / max(drive_time.z - drive_time.y, 1e-4));
			}
			if (t <= drive_time.w) {
				return mix(drive_value.z, drive_value.w, (t - drive_time.z) / max(drive_time.w - drive_time.z, 1e-4));
			}
			return drive_value.w;
		}

		void fragment() {
			vec2 uv = UV * uv_scale + uv_offset;
			vec4 base = texture(TEXTURE, uv);
			vec3 rgb = max(base.rgb - vec3(BLACK_FLOOR), vec3(0.0));
			float alpha = base.a;
			if (use_erosion) {
				float threshold = drive(UV.x);
				alpha *= smoothstep(threshold, threshold + erosion_feather, texture(erosion_texture, uv).r);
			}
			COLOR = vec4(rgb * tint.rgb, alpha * tint.a);
		}
		""";

	private static readonly Lazy<Shader> AdditiveShader = new(() => new Shader
	{
		Code = ShaderTemplate.Replace("BLEND_MODE", "blend_add").Replace("BLACK_FLOOR", "0.03")
	});

	private static readonly Lazy<Shader> MixShader = new(() => new Shader
	{
		Code = ShaderTemplate.Replace("BLEND_MODE", "blend_mix").Replace("BLACK_FLOOR", "0.0")
	});

	private readonly Polygon2D _polygon;
	private readonly ShaderMaterial _material;
	private readonly HextechMissileTrail _trail;
	private readonly Vector2 _textureSize;
	private readonly Vector2[] _centers = new Vector2[Samples];
	private readonly float[] _ages = new float[Samples];
	private readonly Vector2[] _points = new Vector2[Samples * 2];
	private readonly Vector2[] _uvs = new Vector2[Samples * 2];
	private readonly Color[] _colors = new Color[Samples * 2];

	private HextechMissileTrailMesh(Polygon2D polygon, ShaderMaterial material, HextechMissileTrail trail, Vector2 textureSize)
	{
		_polygon = polygon;
		_material = material;
		_trail = trail;
		_textureSize = textureSize;
	}

	internal static HextechMissileTrailMesh? TryCreate(Node2D parent, string name, string texturePath, bool additive, string? erosionPath, HextechMissileTrail trail)
	{
		Texture2D? texture = HextechTextures.LoadUiTexture(texturePath);
		if (texture == null)
		{
			return null;
		}

		ShaderMaterial material = new()
		{
			Shader = (additive ? AdditiveShader : MixShader).Value
		};
		if (erosionPath != null)
		{
			Texture2D? erosion = HextechTextures.LoadUiTexture(erosionPath);
			if (erosion == null)
			{
				return null;
			}

			material.SetShaderParameter("erosion_texture", erosion);
			material.SetShaderParameter("use_erosion", trail.ErosionDrive != null);
			if (trail.ErosionDrive is { Length: > 0 } drive)
			{
				// 不足 4 个关键帧时用末值补齐，着色器按 4 段折线取值。
				(float Time, float Value) Key(int i) => drive[Math.Min(i, drive.Length - 1)];
				material.SetShaderParameter("drive_time", new Vector4(Key(0).Time, Key(1).Time, Key(2).Time, Key(3).Time));
				material.SetShaderParameter("drive_value", new Vector4(Key(0).Value, Key(1).Value, Key(2).Value, Key(3).Value));
			}
		}

		material.SetShaderParameter("uv_scale", trail.UvScale);
		// 两列顶点之间按三角形连接；拓扑固定，每帧只改顶点位置、贴图坐标与颜色。
		int[][] triangles = new int[(Samples - 1) * 2][];
		for (int i = 0; i < Samples - 1; i++)
		{
			triangles[i * 2] = [i, i + 1, Samples + i];
			triangles[i * 2 + 1] = [i + 1, Samples + i + 1, Samples + i];
		}

		Godot.Collections.Array polygons = [];
		foreach (int[] triangle in triangles)
		{
			polygons.Add(triangle);
		}

		Polygon2D polygon = new()
		{
			Name = name,
			Texture = texture,
			TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
			TextureFilter = CanvasItem.TextureFilterEnum.Linear,
			Material = material,
			Visible = false,
			Antialiased = false
		};
		polygon.Polygon = new Vector2[Samples * 2];
		polygon.Polygons = polygons;
		parent.AddChild(polygon);
		return new HextechMissileTrailMesh(polygon, material, trail, new Vector2(Math.Max(texture.GetWidth(), 1), Math.Max(texture.GetHeight(), 1)));
	}

	internal void Apply(HextechMissileRig rig, float time)
	{
		// 仍存活的节点出生在 [time - 寿命, time] 与 [出手, 抵达] 的交集里；在这段出生时刻上均匀取点。
		float newest = Math.Min(time, rig.Arrival);
		float oldest = Math.Max(time - _trail.Life, rig.Launch);
		if (newest - oldest < 1e-4f || time < rig.Launch)
		{
			_polygon.Visible = false;
			return;
		}

		for (int i = 0; i < Samples; i++)
		{
			float birth = Mathf.Lerp(newest, oldest, i / (float)(Samples - 1));
			_ages[i] = time - birth;
			_centers[i] = rig.PointAt(birth, _trail.ForwardUnits);
		}

		for (int i = 0; i < Samples; i++)
		{
			Vector2 along = _centers[Math.Max(i - 1, 0)] - _centers[Math.Min(i + 1, Samples - 1)];
			if (along.LengthSquared() < 1e-6f)
			{
				along = rig.DirectionAt(time - _ages[i]);
			}

			float life = Mathf.Clamp(_ages[i] / _trail.Life, 0f, 1f);
			float emitted = time - _ages[i] - rig.Launch;
			float birthWidth = _trail.BirthWidth?.Invoke(emitted) ?? 1f;
			Vector2 side = along.Normalized().Orthogonal() * _trail.HalfWidth(life) * birthWidth * rig.Unit;
			Color color = _trail.Color(life) * (_trail.BirthColor?.Invoke(emitted) ?? Colors.White);
			_points[i] = _centers[i] + side;
			_points[Samples + i] = _centers[i] - side;
			_uvs[i] = new Vector2(life * _textureSize.X, 0f);
			_uvs[Samples + i] = new Vector2(life * _textureSize.X, _textureSize.Y);
			_colors[i] = color;
			_colors[Samples + i] = color;
		}

		_polygon.Polygon = _points;
		_polygon.UV = _uvs;
		_polygon.VertexColors = _colors;
		_material.SetShaderParameter("uv_offset", _trail.UvScroll * time);
		_polygon.Visible = true;
	}
}
