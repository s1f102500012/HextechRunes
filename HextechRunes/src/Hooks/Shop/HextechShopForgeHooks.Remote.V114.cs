#if STS2_114_OR_NEWER
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Entities.Merchant;

namespace HextechRunes;

internal static partial class HextechShopForgeHooks
{
	private static readonly ConditionalWeakTable<MerchantSynchronizer, RemoteMerchantPurchases> RemotePurchases = new();

	static partial void CheckRemotePurchaseLifetime()
	{
		RemoteMerchantPurchases.CurrentToken.ThrowIfCancellationRequested();
	}

	// 原版远端收到消息直接启动 PurchaseEntry。这里仅延后同一买家的按 Id 购买，保留外层消息处理和
	// 内层条目查找、库存/金币校验、选择与购买后回调。本机已有 TryBeginPurchase，不能二次排队。
	[HarmonyPatch(typeof(MerchantSynchronizer), "PurchaseEntry", typeof(Player), typeof(uint))]
	[HextechPatch("shop.random-forge.remote-purchase", "商店远端连续购买")]
	private static class RemotePurchasePatch
	{
		[HarmonyPrefix]
		[HarmonyPriority(Priority.Low)]
		private static bool Prefix(MerchantSynchronizer __instance, Player player, uint entryId, ref Task<bool> __result)
		{
			if (!HextechPlayerContextHelper.IsNetworkMultiplayerRun()
				|| HextechRuneSelectionCoordinator.IsLocalPlayer(RunManager.Instance, player)
				|| player.RunState.CurrentRoom is not MerchantRoom room)
			{
				return true;
			}

			MerchantInventory inventory = __instance.GetInventoryFor(player);
			if (!inventory.RelicEntries.Any(IsRandomForgeEntry))
			{
				return true;
			}

			RemoteMerchantPurchases purchases = RemotePurchases.GetOrCreateValue(__instance);
			__result = purchases.Enqueue(player.NetId, () =>
			{
				if (!ReferenceEquals(RunManager.Instance.MerchantSynchronizer, __instance)
					|| !ReferenceEquals(RunManager.Instance.DebugOnlyGetState(), player.RunState)
					|| !ReferenceEquals(player.RunState.CurrentRoom, room)
					|| !ReferenceEquals(__instance.GetInventoryFor(player), inventory))
				{
					purchases.WarnDropped(player.NetId, entryId, "run, room or inventory changed before the queued purchase started");
					return Task.FromResult(false);
				}

				return inventory.TryPurchaseEntryWithIdUnsynchronized(entryId);
			}, entryId);
			return false;
		}
	}

#if STS2_115_OR_NEWER
	[HarmonyPatch(typeof(MerchantRoom), nameof(MerchantRoom.BeforeExit), typeof(IRunState))]
	[HextechPatch("shop.random-forge.remote-drain", "商店离店前等待远端购买")]
	private static class DrainPurchasesPatch
	{
		[HarmonyPostfix]
		private static void Postfix(MerchantRoom __instance, IRunState? runState, ref Task __result)
		{
			if (HextechPlayerContextHelper.IsNetworkMultiplayerRun() && ReferenceEquals(runState?.CurrentRoom, __instance))
			{
				MerchantSynchronizer sync = RunManager.Instance.MerchantSynchronizer;
				__result = RemotePurchases.GetOrCreateValue(sync).DrainAfter(__result);
			}
		}
	}
#else
	// 0.114.0 没有离店握手（MerchantRoom.BeforeExit），Exit 时商店已不是当前房间，再等就会按错误的房间计价和补货。
	// 地图移动（NMapScreen 与闪电战 NBlitzTopBarMap 的 TravelToMapCoord）在进入下一格前等待 FadeOut，此时仍在商店。买家的购买与选择消息都先于
	// 触发移动的地图投票到达，所以正常情况只是等已收到的购买结算完。
	[HarmonyPatch(typeof(RunManager), nameof(RunManager.FadeOut))]
	[HextechPatch("shop.random-forge.remote-drain", "商店离店前等待远端购买")]
	private static class SettlePurchasesPatch
	{
		[HarmonyPostfix]
		private static void Postfix(RunManager __instance, ref Task __result)
		{
			if (HextechPlayerContextHelper.IsNetworkMultiplayerRun()
				&& __instance.DebugOnlyGetState()?.CurrentRoom is MerchantRoom
				&& RemotePurchases.TryGetValue(__instance.MerchantSynchronizer, out RemoteMerchantPurchases? purchases))
			{
				__result = purchases.SettleAfter(__result, RemoteMerchantPurchases.LeaveStallLimit);
			}
		}
	}
#endif

	private static void CloseRemotePurchases(MerchantSynchronizer sync)
	{
		if (RemotePurchases.TryGetValue(sync, out RemoteMerchantPurchases? purchases))
		{
			RemotePurchases.Remove(sync);
			purchases.Close();
		}
	}

	[HarmonyPatch(typeof(MerchantSynchronizer), nameof(MerchantSynchronizer.OnMerchantEntered))]
	[HextechPatch("shop.random-forge.remote-enter", "商店重开时清理旧购买")]
	private static class EnterMerchantPatch
	{
		[HarmonyPrefix]
		private static void Prefix(MerchantSynchronizer __instance) => CloseRemotePurchases(__instance);
	}

	[HarmonyPatch(typeof(MerchantSynchronizer), nameof(MerchantSynchronizer.OnMerchantExited))]
	[HextechPatch("shop.random-forge.remote-exit", "商店离店时清理旧购买")]
	private static class ExitMerchantPatch
	{
		[HarmonyPrefix]
		private static void Prefix(MerchantSynchronizer __instance) => CloseRemotePurchases(__instance);
	}

	[HarmonyPatch(typeof(MerchantSynchronizer), nameof(MerchantSynchronizer.Dispose))]
	[HextechPatch("shop.random-forge.remote-dispose", "商店同步器销毁时清理旧购买")]
	private static class DisposeMerchantPatch
	{
		[HarmonyPrefix]
		private static void Prefix(MerchantSynchronizer __instance) => CloseRemotePurchases(__instance);
	}

	[HarmonyPatch(typeof(MerchantSynchronizer), nameof(MerchantSynchronizer.SetMerchantInventory))]
	[HextechPatch("shop.random-forge.remote-inventory", "商店换库存时清理旧购买")]
	private static class ReplaceInventoryPatch
	{
		[HarmonyPrefix]
		private static void Prefix(MerchantSynchronizer __instance, Player player)
		{
			if (RemotePurchases.TryGetValue(__instance, out RemoteMerchantPurchases? purchases))
			{
				purchases.CloseBuyer(player.NetId);
			}
		}
	}

#if STS2_115_OR_NEWER
	[HarmonyPatch(typeof(MerchantSynchronizer), "OnPeerDisconnected", typeof(ulong))]
	[HextechPatch("shop.random-forge.remote-disconnect", "商店买家断线时结束等待")]
	private static class BuyerDisconnectedPatch
	{
		[HarmonyPrefix]
		private static void Prefix(MerchantSynchronizer __instance, ulong peerId)
		{
			if (RemotePurchases.TryGetValue(__instance, out RemoteMerchantPurchases? purchases))
			{
				purchases.CloseBuyer(peerId);
			}
		}
	}
#endif
}
#endif
