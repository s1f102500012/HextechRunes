using HextechRunes;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace HextechRunesSponsorPack;

public sealed class CosplayRune : HextechRelicBase
{
	private static readonly Type[] RelicTypes =
	[
		typeof(Lantern)
	];

	public override bool HasUponPickupEffect => true;

	// 占位属性,自身恒为 0、不存值:本体在卡牌存档的 Props 里写入同名标记
	// (HextechRunesApi.PersistentInnateMarkerSavedPropertyName,见 KeywordPersistenceCardState),
	// 这个名字必须在 SavedProperty net-id 表里才能随存档/联机序列化,本属性就是它的登记载体。
	// 名字与类型都不能改:SavedProperty 集合决定 net-id 布局,改动会与旧版本不兼容。
	[SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
	private int SavedCosplayInnateMarker
	{
		get => 0;
		set { }
	}

	protected override IEnumerable<IHoverTip> ExtraHoverTips =>
	[
		HoverTipFactory.FromCard<FeelNoPain>(),
		HoverTipFactory.FromCard<Juggernaut>(),
		HoverTipFactory.FromCard<Stoke>(),
		HoverTipFactory.FromCard<BattleTrance>(),
		HoverTipFactory.FromKeyword(CardKeyword.Innate),
		.. HoverTipFactory.FromRelic<Lantern>()
	];

	public override async Task AfterObtained()
	{
		Flash();
		await AddInnateCard<FeelNoPain>();
		await AddInnateCard<Juggernaut>();
		await AddInnateCard<Stoke>();
		await AddInnateCard<BattleTrance>();
		await RelicBundleGrantHelper.GrantRelics(Owner, RelicTypes);
	}

	private Task AddInnateCard<TCard>()
		where TCard : CardModel
	{
		return AddCardCopiesToDeckOrHand<TCard>(1, static card =>
		{
			ApplyPersistentInnate(card);
		});
	}

	public override Task AfterCardEnteredCombat(CardModel card)
	{
		if (card.Owner != Owner)
		{
			return Task.CompletedTask;
		}

		if (HextechRunesApi.IsPersistentInnateTracked(card.DeckVersion))
		{
			HextechRunesApi.RestorePersistentInnate(card);
		}

		return Task.CompletedTask;
	}

	private static void ApplyPersistentInnate(CardModel card)
	{
		HextechRunesApi.TrackPersistentInnate(card);
		CardCmd.ApplyKeyword(card, CardKeyword.Innate);
	}
}
