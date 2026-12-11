namespace HextechRunes;

/// <summary>
/// 忠诚（愚者专属）：回合开始时，使你的所有箭矢松脱。
/// 本文件只放与版本无关的声明（数值、存档属性、可用性），各变体都编译；
/// 悬浮提示（引用 0.111.0 没有的能力/卡牌）、钩子与战斗逻辑在 <c>Fool/LoyaltyRune.V113.cs</c>，只在 0.114.0 及以上的变体编译。
/// </summary>
public sealed partial class LoyaltyRune : HextechRelicBase
{
	// 旧变体没有愚者，恒为 false；触发时仍要再判角色（设计裁决：角色限定符文在触发时仍判断角色）。
	public override bool IsAvailableForPlayer(Player player)
	{
		return IsFoolPlayer(player);
	}
}
