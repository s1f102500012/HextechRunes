namespace HextechRunes;

internal static class HextechRewardSource
{
	// 仅用于 SerializableReward 的来源字段。JSON 保存完整 ID，原版封包只写 Entry，
	// 读包时将其还原为 EncounterModel 的类别。不能只比 Entry，也不能套用到预定模型 ID。
	internal static bool Matches(SerializableReward save, ModelId expected)
	{
		ModelId source = save.CustomDescriptionEncounterSourceId;
		return source == expected
			|| (source?.Entry == expected.Entry && source.Category == ModelId.SlugifyCategory<EncounterModel>());
	}
}
