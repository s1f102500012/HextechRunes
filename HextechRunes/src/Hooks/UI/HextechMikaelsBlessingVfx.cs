using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace HextechRunes;

/// <summary>米凯尔的祝福（卡牌与敌方海克斯）净化时，目标身上一次性的暖金净化演出，画面内容见 <see cref="HextechMikaelsBlessingRig"/>。</summary>
internal static class HextechMikaelsBlessingVfx
{
	private const string LogTag = "MikaelsBlessingVfx";

	/// <summary>
	/// 纯本地表现:由战斗命令链同步调用,命令不一定跑在主线程,读碰撞框坐标、挂节点一律延后到主线程执行;
	/// 异常只记日志,不影响随后的治疗与净化结算。
	/// </summary>
	internal static void Play(Creature? creature)
	{
		try
		{
			// 先查注册表:测试进程与非战斗场景没有节点,直接返回,不触碰任何 Godot 单例。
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

			MikaelsBlessingBurstVisual.Play(creatureNode);
		}
		catch (Exception ex)
		{
			LogPlayFailure(ex);
		}
	}

	private static void LogPlayFailure(Exception ex)
	{
		HextechLog.Warn(LogTag, $"Could not play cleansing burst: {ex.Message}");
	}

	private sealed class MikaelsBlessingBurstVisual : HextechBehindCreatureVisual
	{
		private const string NodeName = "HextechRunes_MikaelsBlessingBurst";
		private static readonly Vector2 GroundOffset = new(0f, -18f);

		private Node2D? _front;
		private HextechMikaelsBlessingRig? _rig;
		private float _elapsed;

		private MikaelsBlessingBurstVisual(NCreature creature)
			: base(creature, LogTag, "Cleansing burst")
		{
		}

		protected override bool IsAlive => base.IsAlive && GodotObject.IsInstanceValid(_front);

		internal static void Play(NCreature creature)
		{
			Launch(new MikaelsBlessingBurstVisual(creature));
		}

		protected override bool Start()
		{
			if (!TryCreateRoot(NodeName, visible: true) || Root is not { } root)
			{
				return false;
			}

			// 地面部分在身后层；光柱、金环近半圈与胸口净化挂在生物节点自己的末尾，画在立绘之上。
			_front = new Node2D { Name = NodeName + "_Front" };
			Creature.AddChildSafely(_front);
			UpdatePosition();
			_rig = HextechMikaelsBlessingRig.TryCreate(
				root,
				_front,
				HextechVfxUnits.PixelsPerUnit(Creature.Hitbox.Size.X),
				Math.Max(Creature.GetBottomOfHitbox().Y - Creature.GetTopOfHitbox().Y, 1f));
			if (_rig == null)
			{
				return false;
			}

			_rig.Apply(0f);
			HextechLog.Info(LogTag, $"Burst attached node={root.GetPath()} creature={Creature.Entity?.ModelId.Entry ?? "<unknown>"}.");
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
