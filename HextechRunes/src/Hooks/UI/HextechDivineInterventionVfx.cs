using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace HextechRunes;

/// <summary>神圣干预触发时，每个受益玩家身上一次性的星落圣域演出，画面内容见 <see cref="HextechDivineInterventionRig"/>。</summary>
internal static class HextechDivineInterventionVfx
{
	private const string LogTag = "DivineInterventionVfx";

	/// <summary>
	/// 纯本地表现、发射后不管：由战斗命令链同步调用，命令不一定跑在主线程，读碰撞框坐标、挂节点一律延后到主线程执行；
	/// 异常只记日志，不影响随后的无实体结算。
	/// </summary>
	internal static void Play(Creature? creature)
	{
		try
		{
			// 先查注册表：测试进程与非战斗场景没有节点，直接返回，不触碰任何 Godot 单例。
			if (creature == null || creature.IsDead || HextechCreatureNodeRegistry.TryGet(creature) == null)
			{
				return;
			}

			Callable.From(() => PlayNow(creature)).CallDeferred();
		}
		catch (Exception ex)
		{
			LogPlayFailure(ex);
		}
	}

	private static void PlayNow(Creature creature)
	{
		try
		{
			NCreature? creatureNode = HextechCreatureNodeRegistry.TryGet(creature) ?? NCombatRoom.Instance?.GetCreatureNode(creature);
			if (!GodotObject.IsInstanceValid(creatureNode)
				|| !creatureNode.IsNodeReady()
				|| creatureNode.Hitbox == null)
			{
				return;
			}

			DivineInterventionVisual.Play(creatureNode);
		}
		catch (Exception ex)
		{
			LogPlayFailure(ex);
		}
	}

	private static void LogPlayFailure(Exception ex)
	{
		HextechLog.Warn(LogTag, $"Could not play divine intervention: {ex.Message}");
	}

	private sealed class DivineInterventionVisual : HextechBehindCreatureVisual
	{
		private const string NodeName = "HextechRunes_DivineIntervention";
		private static readonly Vector2 GroundOffset = new(0f, -18f);

		private Node2D? _front;
		private HextechDivineInterventionRig? _rig;
		private float _elapsed;

		private DivineInterventionVisual(NCreature creature)
			: base(creature, LogTag, "Divine intervention")
		{
		}

		protected override bool IsAlive => base.IsAlive && GodotObject.IsInstanceValid(_front);

		internal static void Play(NCreature creature)
		{
			Launch(new DivineInterventionVisual(creature));
		}

		protected override bool Start()
		{
			if (!TryCreateRoot(NodeName, visible: true) || Root is not { } root)
			{
				return false;
			}

			// 地面圈、光柱底衬、暗色底与环身光圈远半圈在身后层；光柱、星辰、闪光与增益辉光挂在生物节点自己的末尾，画在立绘之上。
			_front = new Node2D { Name = NodeName + "_Front" };
			Creature.AddChildSafely(_front);
			UpdatePosition();
			_rig = HextechDivineInterventionRig.TryCreate(
				root,
				_front,
				HextechVfxUnits.PixelsPerUnit(Creature.Hitbox.Size.X),
				Math.Max(Creature.GetBottomOfHitbox().Y - Creature.GetTopOfHitbox().Y, 1f));
			if (_rig == null)
			{
				return false;
			}

			_rig.Apply(0f);
			HextechLog.Info(LogTag, $"Attached node={root.GetPath()} creature={Creature.Entity?.ModelId.Entry ?? "<unknown>"}.");
			return true;
		}

		protected override bool Tick()
		{
			if (Root is not { } root || _rig is not { } rig || _elapsed >= rig.Duration)
			{
				return false;
			}

			_elapsed += ClampedFrameDelta(root);
			EnsureRenderOrder();
			UpdatePosition();
			rig.Apply(_elapsed);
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

		private void UpdatePosition()
		{
			Vector2 feet = Creature.GetBottomOfHitbox() + GroundOffset;
			if (Root != null)
			{
				Root.GlobalPosition = feet;
			}

			if (_front != null)
			{
				_front.GlobalPosition = feet;
			}
		}
	}
}
