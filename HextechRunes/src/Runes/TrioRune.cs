namespace HextechRunes;

/// <summary>
/// 三重唱（愚者专属）：当你拥有所有旋律时，你打出的牌会重放1次。
/// 本文件只放与版本无关的声明（数值、存档属性、可用性），各变体都编译；
/// 悬浮提示（引用 0.111.0 没有的能力/卡牌）、钩子与战斗逻辑在 <c>Fool/TrioRune.V113.cs</c>，只在 0.114.0 及以上的变体编译。
/// </summary>
public sealed partial class TrioRune : HextechRelicBase
{
	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new DynamicVar("Replays", 1m)
	];

	// 旧变体没有愚者，恒为 false；触发时仍要再判角色（设计裁决：角色限定符文在触发时仍判断角色）。
	public override bool IsAvailableForPlayer(Player player)
	{
		return IsFoolPlayer(player);
	}
}
