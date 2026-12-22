using System.Runtime.CompilerServices;

namespace HextechRunes;

/// <summary>
/// 「升级：播种/收割/铁斩波」系列符文的共用持久化层:让某一张卡每次被打出后,在本局游戏里永久提升
/// 自己的伤害(以及铁斩波的格挡),且是**逐张卡实例**累加——同名的另一张卡各自独立计数。
///
/// 实现要点(对齐原版 <c>GeneticAlgorithm</c> 的"打出后永久自增"做法):
///  - 累加值挂在**牌库本体**(<see cref="CardModel.DeckVersion"/>)上,因为战斗里手牌是它的克隆副本、战斗结束即弃,
///    只有牌库本体会随存档持久。打出时同时给战斗副本和牌库本体的 <c>DynamicVars</c> 基础值加成,所以本场立刻可见、
///    之后每场新克隆也继承。
///  - 原版卡的 <c>DynamicVars</c> 数值**不进存档**(<see cref="SerializableCard"/> 只存 id/升级等级/Props 等),
///    且这几张是 sealed 原版卡、无法加 <c>[SavedProperty]</c> 属性。于是作为 <see cref="HextechCardInstanceState"/>
///    的登记项,存档时把每张卡累计的加成写进它的 <see cref="SerializableCard.Props"/>,读档时读回并重新加到
///    <c>BaseValue</c> 上;牌库克隆复制计数、降级后补回白值也由同一登记项处理。
///  - Props 的两个键名由 <see cref="SelfUpgradeOnPlayRuneBase{TCard}"/> 的占位 SavedProperty 登记，
///    确保联机序列化可识别；版本差异由 <see cref="HextechSavedPropertyBootstrap"/> 处理。
/// </summary>
internal static class HextechSelfUpgradeCardStore
{
	internal const string DamageBonusSavedPropertyName = "HextechSelfUpgradeDamageBonus";
	internal const string BlockBonusSavedPropertyName = "HextechSelfUpgradeBlockBonus";

	private const string DamageVarName = "Damage";
	private const string BlockVarName = "Block";

	private sealed class Counters
	{
		public int Damage;
		public int Block;
	}

	// 以牌库本体(持久卡)为键累加;战斗克隆副本不计入,弃用后随 GC 回收。
	private static readonly ConditionalWeakTable<CardModel, Counters> BonusByCard = new();

	/// <summary>打出后给这张卡永久增加 <paramref name="amount"/> 点伤害白值(本局持久、逐实例)。</summary>
	internal static void AddDamageOnPlay(CardModel? playedCard, int amount)
	{
		if (playedCard == null || amount == 0)
		{
			return;
		}

		CardModel persistent = playedCard.DeckVersion ?? playedCard;
		BonusByCard.GetValue(persistent, static _ => new Counters()).Damage += amount;
		ApplyDamage(persistent, amount);
		if (!ReferenceEquals(persistent, playedCard))
		{
			ApplyDamage(playedCard, amount);
		}
	}

	/// <summary>打出后给这张卡永久增加 <paramref name="amount"/> 点格挡白值(本局持久、逐实例)。</summary>
	internal static void AddBlockOnPlay(CardModel? playedCard, int amount)
	{
		if (playedCard == null || amount == 0)
		{
			return;
		}

		CardModel persistent = playedCard.DeckVersion ?? playedCard;
		BonusByCard.GetValue(persistent, static _ => new Counters()).Block += amount;
		ApplyBlock(persistent, amount);
		if (!ReferenceEquals(persistent, playedCard))
		{
			ApplyBlock(playedCard, amount);
		}
	}

	private static void ApplyDamage(CardModel card, int amount)
	{
		if (card.DynamicVars.ContainsKey(DamageVarName))
		{
			card.DynamicVars.Damage.BaseValue += amount;
		}
	}

	private static void ApplyBlock(CardModel card, int amount)
	{
		if (card.DynamicVars.ContainsKey(BlockVarName))
		{
			card.DynamicVars.Block.BaseValue += amount;
		}
	}

	/// <summary>在 <see cref="HextechCardInstanceState"/> 登记的生命周期处理（登记顺序第一位）。</summary>
	internal static readonly IHextechCardInstanceState InstanceState = new LifecycleState();

	private sealed class LifecycleState : IHextechCardInstanceState
	{
		// 牌库克隆已继承 DynamicVars 的白值，只复制存档计数。
		public void AfterDeckClone(CardModel source, CardModel clone)
		{
			if (BonusByCard.TryGetValue(source, out Counters? counters))
			{
				BonusByCard.Add(clone, new Counters { Damage = counters.Damage, Block = counters.Block });
			}
		}

		// 战斗副本不复制计数：白值已随克隆继承，打出时经 DeckVersion 记到牌库本体上。
		public void AfterCombatClone(CardModel source, CardModel clone)
		{
		}

		public void AfterSave(CardModel card, SerializableCard save)
		{
			if (!BonusByCard.TryGetValue(card, out Counters? counters))
			{
				return;
			}

			if (counters.Damage != 0)
			{
				HextechCardSavedProps.SetInt(save, DamageBonusSavedPropertyName, counters.Damage);
			}

			if (counters.Block != 0)
			{
				HextechCardSavedProps.SetInt(save, BlockBonusSavedPropertyName, counters.Block);
			}
		}

		public void AfterLoad(SerializableCard save, CardModel card)
		{
			int damage = HextechCardSavedProps.GetInt(save.Props, DamageBonusSavedPropertyName);
			int block = HextechCardSavedProps.GetInt(save.Props, BlockBonusSavedPropertyName);
			if (damage == 0 && block == 0)
			{
				return;
			}

			Counters counters = BonusByCard.GetValue(card, static _ => new Counters());
			counters.Damage = damage;
			counters.Block = block;
			if (damage != 0)
			{
				ApplyDamage(card, damage);
			}

			if (block != 0)
			{
				ApplyBlock(card, block);
			}
		}

		// 降级后补回白值不需要快照：计数就在牌库本体上。
		public object? BeforeRebuild(CardModel card, HextechCardRebuild rebuild)
		{
			return null;
		}

		// 原版 DowngradeInternal(魔法骑士降级等)会用 canonical 克隆整体替换 _dynamicVars,
		// 把本 store 加在 BaseValue 上的累计值清零(例如升级铁斩波被降级后还原成 5/5,
		// 直到下场战斗从牌库本体重新克隆)。降级只应回退"升级",不应吞掉打出累计,这里把记账值补回去。
		// FinalizeUpgradeInternal 不替换 DynamicVars，不需要处理。
		public void AfterRebuild(CardModel card, HextechCardRebuild rebuild, object? snapshot)
		{
			if (rebuild != HextechCardRebuild.Downgrade)
			{
				return;
			}

			CardModel persistent = card.DeckVersion ?? card;
			if (!BonusByCard.TryGetValue(persistent, out Counters? counters))
			{
				return;
			}

			if (counters.Damage != 0)
			{
				ApplyDamage(card, counters.Damage);
			}

			if (counters.Block != 0)
			{
				ApplyBlock(card, counters.Block);
			}
		}
	}
}
