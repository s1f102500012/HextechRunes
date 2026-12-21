using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Saves;

namespace HextechRunes;

internal sealed class HextechForgeChoiceReward : Reward
{
	private readonly List<RelicModel> _options;

	public HextechForgeChoiceReward(IReadOnlyList<RelicModel> options, Player player)
		: base(player)
	{
		_options = options.Select(CreateMutableOption).ToList();
	}

	protected override RewardType RewardType => RewardType.Relic;

	public override int RewardsSetIndex => 4;

	public override LocString Description => new(HextechRuneLabels.LocTable, "HEXTECH_FORGE_CHOICE_REWARD");

	public override bool IsPopulated => _options.Count > 0;

	protected override string IconPath => GetForgeRewardIconPath();

	internal ModelId ClaimedForgeId { get; private set; } = ModelId.none;

	public override void Populate()
	{
		MarkContentAsSeen();
	}

	protected override async Task<bool> OnSelect()
	{
		// RewardSynchronizer already broadcasts the obtained forge. Reserving a
		// PlayerChoiceSynchronizer id here is unsafe because reward OnSelect runs
		// only on the choosing client, which desyncs vanilla choice counters.
		RelicModel? selected = await HextechForgeSelectionCoordinator.SelectForge(Player, _options, "reward", syncMultiplayerChoice: false);
		if (selected == null)
		{
			return false;
		}

		ClaimedForgeId = selected.CanonicalId();
		await HextechForgeGrantHelper.ObtainSelectedForge(Player, selected, syncObtainedRelic: true);
		HextechLog.Info("ForgeChoiceReward", $"Obtained selected forge: player={Player.NetId} relic={selected.CanonicalId().Entry}");
		return true;
	}

	public override SerializableReward ToSerializable()
	{
		return new SerializableReward
		{
			// Gold rewards deserialize safely before our postfix replaces the marker with this custom reward.
			RewardType = RewardType.Gold,
			GoldAmount = 0,
			CardPoolIds = _options.Select(static relic => relic.CanonicalId()).ToList(),
			OptionCount = _options.Count,
			CustomDescriptionEncounterSourceId = ModelDb.GetId<RandomForgeShopRelic>(),
		};
	}

	public override void MarkContentAsSeen()
	{
		foreach (RelicModel relic in _options)
		{
			SaveManager.Instance.MarkRelicAsSeen(relic);
		}
	}

	internal static bool TryFromSavedReward(
		SerializableReward save,
		Player player,
		[NotNullWhen(true)] out HextechForgeChoiceReward? reward)
	{
		reward = null;
		if (save.RewardType != RewardType.Gold || save.GoldAmount != 0 || save.WasGoldStolenBack || save.CardPoolIds.Count == 0)
		{
			return false;
		}

		// JSON 保留完整 ID。原版 SerializableReward 联机封包只写 Entry，
		// 读包时把来源和候选分别补成 Encounter 和 CardPool。只为本奖励的精确标记还原类别。
		ModelId marker = ModelDb.GetId<RandomForgeShopRelic>();
		bool fromPacket = save.CustomDescriptionEncounterSourceId != marker;
		if (fromPacket && save.CustomDescriptionEncounterSourceId != new ModelId(ModelId.SlugifyCategory<EncounterModel>(), marker.Entry))
		{
			return false;
		}

		int requestedCount = Math.Clamp(save.OptionCount, 0, HextechStableModelIdListCodec.MaxCount);
		if (requestedCount == 0)
		{
			LogForgeRestoreSkip(ModelId.none, $"invalid option count {save.OptionCount}");
			return false;
		}

		List<RelicModel> options = new(requestedCount);
		int scanned = 0;
		foreach (ModelId savedId in save.CardPoolIds)
		{
			if (scanned++ >= HextechStableModelIdListCodec.MaxCount)
			{
				LogForgeRestoreSkip(savedId, "saved option list exceeds the supported limit");
				break;
			}

			ModelId id = fromPacket && savedId.Category == ModelId.SlugifyCategory<CardPoolModel>()
				? new ModelId(marker.Category, savedId.Entry)
				: savedId;
			AbstractModel? model = ModelDb.GetByIdOrNull<AbstractModel>(id);
			if (model is not RelicModel relic)
			{
				LogForgeRestoreSkip(id, model == null ? "model is not registered" : $"model type is {model.GetType().FullName}");
				continue;
			}

			if (!HextechCatalog.IsHextechForgeRelic(relic))
			{
				LogForgeRestoreSkip(id, "model is no longer registered as a Hextech forge");
				continue;
			}

			options.Add(relic);
			if (options.Count >= requestedCount)
			{
				break;
			}
		}

		if (options.Count == 0)
		{
			LogForgeRestoreSkip(ModelId.none, "no valid saved forge options remain");
			return false;
		}

		// 上面已确认每个选项都是登记过的锻造器，构造时按 ID 取规范实例不会失败。
		reward = new HextechForgeChoiceReward(options, player);
		return true;
	}

	private static RelicModel CreateMutableOption(RelicModel relic)
	{
		ModelId id = relic.CanonicalId();
		return ModelDb.GetById<RelicModel>(id).ToMutable();
	}

	private string GetForgeRewardIconPath()
	{
		RelicModel? firstOption = _options.FirstOrDefault();
		return firstOption != null && HextechCatalog.TryGetForgeRarity(firstOption, out HextechRarityTier rarity)
			? HextechAssets.GetForgeIconPath(rarity)
			: ImageHelper.GetImagePath("ui/reward_screen/reward_icon_relic.png");
	}

	private static void LogForgeRestoreSkip(ModelId id, string reason)
	{
		if (HextechRunLogBudget.TryConsume("rewards.forge-choice-restore-skip", 12))
		{
			HextechLog.Warn("ForgeChoiceReward", $"Saved forge option skipped: id={id} reason={reason}.");
		}
	}
}
