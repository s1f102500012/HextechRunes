using Godot;

namespace HextechRunes;

internal sealed partial class HextechRuneSelectionScreen
{
	private const string LocTable = HextechRuneLabels.LocTable;
	private const string RerollButtonTexturePath = "res://HextechRunes/images/ui/hextechRerollButton.png";
	private const string RerollButtonHoverTexturePath = "res://HextechRunes/images/ui/hextechRerollButtonHover.png";
	private const string RerollButtonUsedTexturePath = "res://HextechRunes/images/ui/hextechRerollButtonUsed.png";
	private const string RemoveButtonTexturePath = "res://HextechRunes/images/ui/hextechRemoveButton.png";
	private const string RemoveButtonHoverTexturePath = "res://HextechRunes/images/ui/hextechRemoveButtonHover.png";
	private const string RemoveButtonPressedTexturePath = "res://HextechRunes/images/ui/hextechRemoveButtonPressed.png";
	private const string RemoveButtonDisabledTexturePath = "res://HextechRunes/images/ui/hextechRemoveButtonDisabled.png";
	private const string UndoButtonTexturePath = "res://HextechRunes/images/ui/hextechUndoButton.png";
	private const string UndoButtonHoverTexturePath = "res://HextechRunes/images/ui/hextechUndoButtonHover.png";
	private const string UndoButtonPressedTexturePath = "res://HextechRunes/images/ui/hextechUndoButtonPressed.png";
	private const string UndoButtonDisabledTexturePath = "res://HextechRunes/images/ui/hextechUndoButtonDisabled.png";
	private const string AppearSfxPath = "res://HextechRunes/audio/hextechAppear.wav";
	private const string RerollButtonSfxPath = "res://HextechRunes/audio/hextechReroll.wav";
	private const string SelectSilverSfxPath = "res://HextechRunes/audio/hextechSelectSilver.wav";
	private const string SelectGoldSfxPath = "res://HextechRunes/audio/hextechSelectGold.wav";
	private const string SelectPrismaticSfxPath = "res://HextechRunes/audio/hextechSelectPrismatic.wav";
	private const string SilverCardFramePath = "res://HextechRunes/images/ui/augmentcard_frame_silver.png";
	private const string GoldCardFramePath = "res://HextechRunes/images/ui/augmentcard_frame_gold.png";
	private const string PrismaticCardFramePath = "res://HextechRunes/images/ui/augmentcard_frame_prismatic.png";

	private static readonly Vector2 PlayerRuneCardSize = new(344f, 592f);
	private const int PlayerRuneCardBottomMargin = 112;
	private const float PlayerRerollButtonTextureWidth = 76f;
	private const float PlayerRerollButtonTextureHeight = 46f;
	private const float PlayerRerollButtonHeight = 76f;
	private static readonly Vector2 PlayerRerollButtonSize = new(PlayerRerollButtonHeight * PlayerRerollButtonTextureWidth / PlayerRerollButtonTextureHeight, PlayerRerollButtonHeight);
	private const float EnemyRerollButtonHeight = 56f;
	private static readonly Vector2 EnemyRerollButtonSize = new(EnemyRerollButtonHeight * PlayerRerollButtonTextureWidth / PlayerRerollButtonTextureHeight, EnemyRerollButtonHeight);
	private static readonly Vector2 EnemyRemoveButtonSize = EnemyRerollButtonSize;
	private static readonly Vector2 EnemyUndoButtonSize = EnemyRerollButtonSize;
	// 原版选取界面粒子单位到本界面像素的换算：卡框四边形高 2×187 单位对应整张卡高；
	// 原版重随按钮高 48 像素、每单位 1.575 像素，按本界面按钮高度等比放大。
	private static readonly float KiwiVfxCardPixelsPerUnit = PlayerRuneCardSize.Y / 374f;
	private const float KiwiVfxButtonPixelsPerUnit = PlayerRerollButtonHeight * 1.575f / 48f;
	private const float PlayerRerollButtonBottomInset = 38f;
	// 各音效之间的相对响度照原版音频库里各自容器的增益（分贝）还原；SfxVolumeScale 是 0 分贝对应的音量比例。
	private const float SfxVolumeScale = 0.565f;
	private const float AppearSfxGainDb = 0f;
	private const float SelectSfxGainDb = -3f;
	private const float RerollSfxGainDb = -3.5f;
	// 原版“出现”与“选中”两个音效互相打断时的淡出时长（Stop 动作的过渡时间 500 毫秒）。
	private const double SfxCrossFadeSeconds = 0.5;
	private const ulong SelectionConfirmGuardDurationMsec = 1000;
}
