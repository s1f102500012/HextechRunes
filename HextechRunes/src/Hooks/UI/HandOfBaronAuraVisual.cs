using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace HextechRunes;

/// <summary>
/// 男爵之手持有者脚下的紫色常驻光环，画面内容见 <see cref="HandOfBaronAuraRig"/>。
/// 地面部分挂在身后层；绕到近侧的触须挂在生物节点自己的末尾，画在立绘之上。
/// 每次从隐藏变为显示（开战、战斗中获得、复活）重播一遍获得时的符文爆闪。
/// </summary>
internal sealed class HandOfBaronAuraVisual : HextechBehindCreatureVisual
{
	private const string NodeName = "HextechRunes_HandOfBaronAura";
	private const string LogTag = "BaronAura";
	private static readonly Vector2 GroundOffset = new(0f, -18f);

	private Node2D? _front;
	private HandOfBaronAuraRig? _rig;
	private float _time;
	private float _shownFor;

	private HandOfBaronAuraVisual(NCreature creature)
		: base(creature, LogTag, "Hand of Baron aura visual")
	{
	}

	protected override bool IsAlive => base.IsAlive && GodotObject.IsInstanceValid(_front);

	internal static void TryAttach(NCreature? creature)
	{
		TryAttach(
			creature,
			LogTag,
			"Hand of Baron aura visual",
			static node => node.Hitbox != null && node.Entity?.Player != null,
			static node => new HandOfBaronAuraVisual(node));
	}

	private static bool ShouldShow(NCreature creature)
	{
		return creature.Entity?.Player?.GetRelic<HandOfBaronRune>() != null
			&& creature.Entity.IsAlive;
	}

	protected override bool Start()
	{
		if (!TryCreateRoot(NodeName, visible: false) || Root is not { } root)
		{
			return false;
		}

		_front = new Node2D
		{
			Name = NodeName + "_Front",
			Visible = false
		};
		Creature.AddChildSafely(_front);
		_rig = HandOfBaronAuraRig.TryCreate(root, _front);
		return _rig != null;
	}

	protected override bool Tick()
	{
		if (Root is not { } root || _front is not { } front || _rig is not { } rig)
		{
			return false;
		}

		bool visible = ShouldShow(Creature);
		root.Visible = visible;
		front.Visible = visible;
		if (!visible)
		{
			_shownFor = 0f;
			return true;
		}

		EnsureRenderOrder();
		float dt = ClampedFrameDelta(root);
		_time = Mathf.PosMod(_time + dt, 3600f);
		_shownFor += dt;
		Vector2 feet = Creature.GetBottomOfHitbox() + GroundOffset;
		root.GlobalPosition = feet;
		front.GlobalPosition = feet;
		rig.Apply(_time, _shownFor, HextechVfxUnits.PixelsPerUnit(Creature.Hitbox.Size.X));
		return true;
	}

	protected override void Release()
	{
		base.Release();
		if (GodotObject.IsInstanceValid(_front))
		{
			_front.QueueFree();
		}
	}
}
