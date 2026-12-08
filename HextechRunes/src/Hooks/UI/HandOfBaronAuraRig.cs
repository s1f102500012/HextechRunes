using Godot;

namespace HextechRunes;

/// <summary>
/// 男爵之手脚下光环的节点与逐帧摆放，按原版 <c>Kiwi_ARAM_HandOfBaron_VFX</c> 的四个发射器重建：
/// 向内收缩的暗紫光环脉冲、获得时放大急转再落定的符文、常驻慢转的符文、三条从符文边缘甩出并升起的紫色触须
/// （子系统 <c>SRX_Buf_Baron_Child</c>）。只依赖 Godot；尺寸一律用原版单位，由调用方给出每单位像素数。
/// 地面三层画在角色身后；触须绕着角色转，转到远侧时画在身后，转到近侧时画在身前。
/// </summary>
internal sealed class HandOfBaronAuraRig
{
	private const float RuneRadiusUnits = 50f;

	private const float RingRadiusUnits = 60f;
	private const float RingPeriod = 1f / 0.7f;
	// 原版这个发射器没有写粒子寿命，按引擎缺省的 1 秒处理。
	private const float RingLifetime = 1f;
	private static readonly Color RingColor = new(0.4157f, 0.0314f, 0.5137f);
	private static readonly (float, Color)[] RingFade =
	[
		(0f, new Color(0f, 0f, 0f, 0f)),
		(0.2f, Colors.White),
		(1f, new Color(0f, 0f, 0f, 0f))
	];

	private const float ProcDuration = 0.5f;
	private static readonly Color ProcColor = new(1f, 0.8078f, 1f);
	private static readonly (float, float)[] ProcScale = [(0f, 1.6f), (0.2f, 2.25f), (1f, 1f)];
	private static readonly (float, float)[] ProcTurnRate = [(0f, -300f), (0.2f, -360f), (1f, -150f)];
	private static readonly (float, Color)[] ProcFade =
	[
		(0f, new Color(0.1922f, 0.0157f, 0.2706f, 0f)),
		(0.5f, Colors.White),
		(1f, new Color(0.7882f, 0.4902f, 1f))
	];

	private static readonly Color RuneColor = new(0.9373f, 0.4314f, 0.898f);
	private const float RuneTurnRate = -40f;
	private const float RuneMultTurnRate = -45f;

	private const int WispArms = 3;
	private const int WispPoints = 14;
	private const float WispEmitRadiusUnits = 35f;
	private const float WispLifetime = 0.8f;
	// 原版颜色曲线在寿命 0.8 处已全透明，拖尾只画到这里。
	private const float WispVisibleLife = 0.8f;
	private const float WispAcceleration = 500f;
	private const float WispWidthUnits = 40f;
	private static readonly Color WispBlendColor = new(0.3412f, 0.0275f, 0.4745f, 0.4902f);
	private static readonly Color WispBlendPeak = new(0.9725f, 0.6863f, 0.4902f);
	private static readonly Color WispAddColor = new(0.83f, 0.13f, 1f);
	private static readonly Color WispAddPeak = new(0.9725f, 0.4902f, 0.9333f);

	private readonly Node2D _ground;
	private readonly HextechVfxLayer? _ring;
	private readonly HextechVfxLayer? _proc;
	private readonly HextechVfxLayer? _rune;
	// 每条触须在身后、身前各有一份，同一时刻只显示一份。
	private readonly List<(Line2D Far, Line2D Near)> _wisps = [];
	private readonly Vector2[] _wispBuffer = new Vector2[WispPoints];

	private HandOfBaronAuraRig(Node2D behindRoot, Node2D frontRoot)
	{
		_ground = new Node2D
		{
			Name = "Ground",
			Scale = new Vector2(1f, HextechVfxUnits.GroundSquash)
		};
		behindRoot.AddChild(_ground);
		_ring = HextechVfxLayer.TryCreate(_ground, "CardGround", HextechAssets.SoftRingEffectPath, additive: false);
		_rune = HextechVfxLayer.TryCreate(
			_ground, "DecalPersist", HextechAssets.HandOfBaronAuraRunePath, additive: true, multPath: HextechAssets.HandOfBaronAuraRuneMultPath);
		_proc = HextechVfxLayer.TryCreate(_ground, "DecalProc", HextechAssets.HandOfBaronAuraRunePath, additive: true);
		for (int arm = 0; arm < WispArms; arm++)
		{
			AddWisp(behindRoot, frontRoot, $"Tentacle{arm + 1}Blend", additive: false, WispBlendColor, WispBlendPeak);
			AddWisp(behindRoot, frontRoot, $"Tentacle{arm + 1}Add", additive: true, WispAddColor, WispAddPeak);
		}
	}

	/// <summary>
	/// <paramref name="behindRoot"/> 画在角色身后，<paramref name="frontRoot"/> 画在角色身前，两者原点都在脚下；符文贴图缺失返回 null。
	/// </summary>
	internal static HandOfBaronAuraRig? TryCreate(Node2D behindRoot, Node2D frontRoot)
	{
		HandOfBaronAuraRig rig = new(behindRoot, frontRoot);
		return rig._rune == null || rig._proc == null ? null : rig;
	}

	/// <summary>
	/// 摆到 <paramref name="time"/> 这一刻。<paramref name="shownFor"/> 是光环本次出现后经过的秒数，前半秒播获得时的符文爆闪；
	/// <paramref name="unit"/> 是每原版单位的像素数。
	/// </summary>
	internal void Apply(float time, float shownFor, float unit)
	{
		ApplyRing(time, unit);
		ApplyRune(shownFor, unit);
		ApplyWisps(time, unit);
	}

	private void ApplyRing(float time, float unit)
	{
		float age = Mathf.PosMod(time, RingPeriod);
		if (_ring == null || age >= RingLifetime)
		{
			_ring?.Hide();
			return;
		}

		float life = age / RingLifetime;
		float diameter = RingRadiusUnits * 2f * unit * Mathf.Lerp(1f, 0.5f, life);
		_ring.Place(Vector2.Zero, diameter, diameter);
		_ring.Sprite.Modulate = RingColor * HextechVfxCurve.At(RingFade, life);
	}

	private void ApplyRune(float shownFor, float unit)
	{
		float diameter = RuneRadiusUnits * 2f * unit;
		if (shownFor < ProcDuration)
		{
			float life = shownFor / ProcDuration;
			float scale = HextechVfxCurve.At(ProcScale, life);
			_proc?.Place(Vector2.Zero, diameter * scale, diameter * scale, ProcAngle(life));
			if (_proc != null)
			{
				_proc.Sprite.Modulate = ProcColor * HextechVfxCurve.At(ProcFade, life);
			}

			_rune?.Hide();
			return;
		}

		// 原版爆闪符文与常驻符文各有各的初始朝向；这里让常驻符文接着爆闪结束时的角度转，交接不跳。
		float persisted = shownFor - ProcDuration;
		_proc?.Hide();
		_rune?.Place(Vector2.Zero, diameter, diameter, ProcAngle(1f) + Mathf.DegToRad(RuneTurnRate) * persisted);
		_rune?.SetMult(Vector2.Zero, Mathf.DegToRad(RuneMultTurnRate) * persisted);
		if (_rune != null)
		{
			_rune.Sprite.Modulate = RuneColor;
		}
	}

	private static float ProcAngle(float life)
	{
		return Mathf.DegToRad(HextechVfxCurve.Integral(ProcTurnRate, life) * ProcDuration);
	}

	private void ApplyWisps(float time, float unit)
	{
		float turn = Mathf.DegToRad(RuneTurnRate);
		for (int i = 0; i < _wisps.Count; i++)
		{
			float armAngle = Mathf.Tau * (i / 2) / WispArms;
			for (int p = 0; p < WispPoints; p++)
			{
				// 拖尾上第 p 个点是 age 秒前从发射点甩出的那一段：沿当时的径向向外加速，同时向上升。
				float age = WispAgeAt(p / (float)(WispPoints - 1));
				float angle = armAngle + turn * (time - age);
				float drift = 0.5f * WispAcceleration * age * age;
				Vector2 ground = Vector2.FromAngle(angle) * (WispEmitRadiusUnits + drift);
				_wispBuffer[p] = HextechVfxUnits.Project(ground, drift) * unit;
			}

			// 地面坐标的纵轴朝向镜头：发射点在近侧（最亮那一段的角度正弦为正）时整条画在身前。
			// 切换发生在触须转到角色正左或正右、不与身体重叠的时候。
			bool near = MathF.Sin(armAngle + turn * (time - WispLifetime * 0.45f)) > 0f;
			(Line2D far, Line2D nearLine) = _wisps[i];
			Line2D shown = near ? nearLine : far;
			(near ? far : nearLine).Visible = false;
			shown.Visible = true;
			shown.Points = _wispBuffer;
			shown.Width = WispWidthUnits * unit;
			(shown.Material as ShaderMaterial)?.SetShaderParameter("uv_offset", new Vector2(0.33f - 0.5f * time, 0f));
		}
	}

	/// <summary>
	/// 拖尾上线长比例为 <paramref name="along"/> 处那一段的年龄。位移随年龄平方增长，
	/// 所以按线长均匀取点时年龄取平方根，点在线上才大致等距。
	/// </summary>
	private static float WispAgeAt(float along)
	{
		return WispLifetime * WispVisibleLife * MathF.Sqrt(along);
	}

	private void AddWisp(Node2D behindRoot, Node2D frontRoot, string name, bool additive, Color color, Color peak)
	{
		Texture2D? texture = HextechTextures.LoadUiTexture(HextechAssets.HandOfBaronAuraSmokePath);
		ShaderMaterial? farMaterial = HextechVfxLayer.TryCreateMaterial(additive);
		ShaderMaterial? nearMaterial = HextechVfxLayer.TryCreateMaterial(additive);
		if (texture == null || farMaterial == null || nearMaterial == null)
		{
			return;
		}

		// Line2D 的渐变与宽度曲线按线长取值，这里把原版按寿命写的曲线换到线长上：
		// 颜色出生透明、寿命 0.45 处最亮、0.8 处熄灭；宽度 0 → 寿命 0.1 处满宽 → 寿命末半宽。
		const int Stops = 9;
		float[] offsets = new float[Stops];
		Color[] colors = new Color[Stops];
		Curve width = new();
		for (int i = 0; i < Stops; i++)
		{
			float along = i / (float)(Stops - 1);
			float life = WispAgeAt(along) / WispLifetime;
			offsets[i] = along;
			colors[i] = color * HextechVfxCurve.At(
				[(0f, Colors.White with { A = 0f }), (0.45f, peak), (WispVisibleLife, new Color(0.2f, 0f, 0f, 0f))],
				life);
			width.AddPoint(new Vector2(along, HextechVfxCurve.At([(0f, 0f), (0.1f, 1f), (1f, 0.5f)], life)));
		}

		Gradient gradient = new()
		{
			Offsets = offsets,
			Colors = colors
		};
		Line2D Create(Node2D parent, ShaderMaterial material)
		{
			Line2D wisp = new()
			{
				Name = name,
				Visible = false,
				Texture = texture,
				TextureMode = Line2D.LineTextureMode.Stretch,
				TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled,
				TextureFilter = CanvasItem.TextureFilterEnum.Linear,
				JointMode = Line2D.LineJointMode.Round,
				Gradient = gradient,
				WidthCurve = width,
				Material = material
			};
			parent.AddChild(wisp);
			return wisp;
		}

		_wisps.Add((Create(behindRoot, farMaterial), Create(frontRoot, nearMaterial)));
	}
}
