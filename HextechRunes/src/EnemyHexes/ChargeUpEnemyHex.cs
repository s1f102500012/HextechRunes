namespace HextechRunes;

/// <summary>蓄能（敌方，黄金）：每当敌人受到负面效果时，获得 1 点活力。不设每回合上限。</summary>
internal sealed class ChargeUpEnemyHex : HextechEnemyHexEffect
{
	internal const int VigorPerDebuff = 1;

	internal override MonsterHexKind Kind => MonsterHexKind.ChargeUp;

	// “受到负面效果”与扇巴掌、恶趣味同一口径：由 HextechEnemyPowerTriggerHelper.IsEnemyDebuffReceived 判定后分发到这里
	//（只认存活敌人身上新增或外部施加的负面变化，临时能力与减益自然递减不算）。
	internal override async Task AfterEnemyDebuffReceived(HextechEnemyHexContext context, Creature target)
	{
		await PowerCmd.Apply<VigorPower>(target, VigorPerDebuff, target, null);
	}
}
