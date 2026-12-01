namespace HextechRunes;

public enum HextechRarityTier
{
	Silver = 0,
	Gold = 1,
	Prismatic = 2
}

internal enum MonsterHexKind
{
	// 已移除的数值 18/24/26/33/47/64/65/71/72/82/92/96/98 保持空洞，勿复用。
	Slap = 0,
	EscapePlan = 1,
	HeavyHitter = 2,
	BigStrength = 3,
	Tormentor = 4,
	ProtectiveVeil = 5,
	Repulsor = 6,
	Thornmail = 7,
	Sturdy = 8,
	DawnbringersResolve = 9,
	ShrinkRay = 10,
	Firebrand = 11,
	SuperBrain = 12,
	AstralBody = 13,
	Nightstalking = 14,
	CourageOfColossus = 15,
	GlassCannon = 16,
	Goliath = 17,
	HandOfBaron = 19,
	CantTouchThis = 20,
	MasterOfDuality = 21,
	Goldrend = 22,
	TankEngine = 23,
	ShrinkEngine = 25,
	LightEmUp = 27,
	MountainSoul = 28,
	TwiceThrice = 29,
	Loop = 30,
	ServantMaster = 31,
	BackToBasics = 32,
	MadScientist = 34,        // 显示为"升级：蜂群术士"（棱彩，EntomancerHex）；成员名与编号是配置/遥测/存档契约，不改
	FirstAidKit = 35,
	SpeedDemon = 36,
	DivineIntervention = 37,
	Sonata = 38,
	FeyMagic = 39,
	FinalForm = 40,
	UnmovableMountain = 41,
	MikaelsBlessing = 42,
	DevilsDance = 43,
	FrostWraith = 44,
	CuttingEdgeAlchemist = 45,
	BloodPact = 46,
	Doomsday = 48,
	ClownCollege = 49,
	SingularityAI = 50,
	ProteinShake = 51,
	GoldenSpatula = 52,
	StartupRoutine = 53,
	WarmogsSpirit = 54,
	HailToTheKing = 55,
	EightPennyGate = 56,
	HastyScribble = 57,
	DizzySpinning = 58,
	BrutalForce = 59,
	BloodArmor = 60,
	JinlianBox = 61,
	MirrorReflection = 62,
	DuffsVintage = 63,
	Upgrade = 66,
	NearDeathFeast = 67,
	BlueCandleMedkit = 68,
	TanksShield = 69,
	Zealot = 70,
	SerpentsFang = 73,
	PandorasBox = 74,
	ForbiddenGrimoire = 75,
	AncientWine = 76,
	Porcupine = 77,
	MonarchsGaze = 78,
	SwiftAndSafe = 79,
	TezcatarasMercy = 80,
	ArcanePunch = 81, // 升级：感染棱柱；保留原敌方秘术冲拳的存档/配置身份。
	Mystery = 83,
	MindOverMatter = 84,
	Omega = 85,
	ManipulateReality = 86,
	Compensation = 87,
	OminousPact = 88,
	SolidTime = 89,
	ForgottenSoul = 90,
	Cerberus = 91,
	Archmage = 93,
	BloodIdol = 94,
	OmniDragonSoul = 95,
	Corrosion = 97,
	Judicator = 99,
	SoulEater = 100,
	DeathHarvest = 101,
	GiantSlayer = 102,
	DualWield = 103,

	SkulkingColony = 104,      // 升级：鬼祟珊瑚群
	PhantasmalGardener = 105,  // 升级：花园幽灵鳗
	Queen = 106,               // 升级：女王
	LagavulinMatriarch = 107,  // 升级：乐加维林族母
	Exoskeleton = 108,         // 升级：外骨骼虫
	TestSubject = 109,         // 升级：实验体

	// 以下为独立敌方海克斯（多数无对应我方 rune,个别如珠光护手为我方符文的敌方版）。
	// 枚举值 append-only:net-id/存档兼容依赖数值,只在尾部追加,勿重排勿复用旧值。
	LeafSlime = 110,           // 升级：树叶史莱姆（白银）
	ShrinkerBeetle = 111,      // 升级：缩小甲虫（白银）
	Inklet = 112,              // 升级：墨宝（白银）
	PhrogParasite = 113,       // 升级：异蛙寄生虫（黄金）
	Vantom = 114,              // 升级：墨影幻灵（黄金）
	Aeonglass = 115,           // 升级：永世沙漏（棱彩）

	TheLost = 116,             // 升级：失落之物（白银）
	TheForgotten = 117,        // 升级：遗忘之物（白银）
	SlimedBerserker = 118,     // 升级：史莱姆狂战士（黄金）
	GlobeHead = 119,           // 升级：电球头（黄金）
	Myte = 120,                // 升级：异螨（黄金）
	Byrdonis = 121,            // 升级：多尼斯异鸟（棱彩）

	JeweledGauntlet = 122,     // 珠光护手（棱彩）
	FossilStalker = 123,       // 升级：化石追踪者（黄金）
	TungstenRod = 124,         // 升级：钨合金棍（黄金）

	AncientStatue = 125,       // 升级：旧日雕像（棱彩）
	HundredRefinements = 126,  // 百炼成钢（黄金）
	VitalitySurge = 127,       // 生机迸发（黄金）
	IInspect = 128,            // 我细看（棱彩）
	IGrip = 129,               // 我紧握（棱彩）
	TwilightVeil = 130,        // 薄暮法衣（黄金）
	Stats = 131,               // 属性！（白银）
	StatsOnStats = 132,        // 属性叠属性！（黄金）
	StatsOnStatsOnStats = 133, // 属性叠属性叠属性！（棱彩）
	MiserableFate = 134,       // 悲惨命运（棱彩）
	LivingFog = 135,          // 升级：活雾（棱彩）
	CeremonialBeast = 136,    // 升级：仪式兽（棱彩）
	SoulFysh = 137,           // 升级：灵魂异鱼（黄金）
	ThievingHopper = 138,     // 升级：偷窃草蜢（黄金）
	HauntedShip = 139,        // 升级：幽灵船（白银）
	ReforgedHelmet = 140,     // 重铸战盔（棱彩）
	EndlessRotation = 141,    // 轮转不息（棱彩）
	SomethingForNothing = 142, // 无本万利（棱彩）
	CorruptedBranch = 143,    // 腐化树枝（棱彩）
	MoreTheMerrier = 144,     // 多多益善（黄金）
	Enlightenment = 145,       // 开悟（棱彩）
	CorruptHeart = 146,       // 升级：腐化之心（棱彩）
	BadTaste = 147,           // 恶趣味（白银）
	TransmuteSilver = 148,    // 质变：白银阶（黄金）
	TransmuteGold = 149,      // 质变：黄金阶（棱彩）
	SpinToWin = 150,          // 转出胜利（棱彩，SpinToWinHex）；我方同名符文是黄金 SpinToWinRune
	Bloodthirst = 151,        // 渴血（白银）
	AnthonyBias = 152,        // 安东尼的偏见（黄金）
	Overflow = 153,           // 溢流（黄金）
	MindToMatter = 154,       // 由心及物（白银）
	Chomper = 155,            // 升级：啃咬机（黄金）
	VineShambler = 156,       // 升级：藤蔓蹒跚者（黄金）
	SpinyToad = 157,          // 升级：棘刺蟾蜍（棱彩）
	ScrollOfBiting = 158,     // 升级：咬人卷轴（棱彩）
	SpectralKnight = 159,     // 升级：幽灵骑士（黄金）
	OwlMagistrate = 160,      // 升级：猫头鹰法官（黄金）
	FanTheHammer = 161,       // 连拨击锤（棱彩）；与我方同名符文共用 FanTheHammerRune 作展示遗物
	BrokenGoldenCrown = 162,  // 破碎金冠（白银）；与我方同名符文共用 BrokenGoldenCrownRune 作展示遗物
	RedEnvelope = 163,        // 红包（黄金）；与我方同名符文共用 RedEnvelopeRune 作展示遗物
	PunchConstruct = 164,     // 升级：拳击构装体（黄金）
	KinPriest = 165,          // 升级：同族神官（棱彩）
	MechaKnight = 166         // 升级：机甲骑士（黄金）
}
