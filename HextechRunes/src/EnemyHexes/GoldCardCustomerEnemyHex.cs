using MegaCrit.Sts2.Core.Entities.Merchant;

namespace HextechRunes;

/// <summary>
/// 金牌顾客（敌方，黄金）：商店商品价格增加 50/75/100 金币。
/// 删牌服务也是商店条目，同样加价；先加价、后打折（会员卡、信使等折扣作用于加价后的价格）；
/// 联机时每名玩家的商店条目各自先加价、再按各自的折扣遗物打折。
/// </summary>
internal sealed class GoldCardCustomerEnemyHex : HextechEnemyHexEffect
{
	internal override MonsterHexKind Kind => MonsterHexKind.GoldCardCustomer;

	// 原版 MerchantEntry.Cost 在商店房间里把基准价 _cost 交给 Hook.ModifyMerchantPrice，按“牌组 → 遗物 → Modifier”
	// 依次修改；折扣遗物排在 Mayhem 之前，所以加价不能放在 Mayhem 自己的 ModifyMerchantPrice 里（那样是先打折后加价），
	// 改由分发前缀在进入监听器之前改基准价（见 HextechShopForgeHooks.PricePatch）。
	internal override decimal ModifyMerchantBasePrice(HextechEnemyHexContext context, Player player, MerchantEntry entry, decimal price)
	{
		if (player.RunState != context.RunState)
		{
			return price;
		}

		return price + context.TierValue(Kind, 50, 75, 100);
	}
}
