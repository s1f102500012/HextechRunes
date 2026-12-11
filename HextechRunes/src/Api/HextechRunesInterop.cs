namespace HextechRunes;

// 给不引用 HextechRunes.dll 的模组用（反射或 RitsuLib [ModInterop]）：签名只出现 BCL 与原版类型。
// 公开签名一经发布不再改动——调用方绑定的是完整参数列表，加参数就是 MissingMethodException。
// 新能力一律新增方法并递增 ApiVersion。
public static class HextechRunesInterop
{
	private static readonly object ExtraActProviderLock = new();
	private static readonly List<Func<IRunState, string?>> ExtraActProviders = [];

	/// <summary>
	/// 本类公开契约的版本。1 = RegisterPlayerRune、SetPlayerRunePoolLabel、RegisterConfigSectionTitle、RegisterExtraActProvider；
	/// 2 = RegisterPlayerRune 的 flags 新增 GuaranteedFirstPick，新增 SetPlayerRuneCharacter；
	/// 3 = 新增 RegisterEnemyHex。
	/// </summary>
	public static int ApiVersion => 3;

	/// <summary>
	/// 注册外部玩家符文，符文类型只需继承 RelicModel，且 Rarity 必须是 RelicRarity.Starter。
	/// 必须在模组初始化阶段、共享遗物池首次枚举前调用。
	/// </summary>
	/// <param name="runeType">具体、封闭的 RelicModel 子类。</param>
	/// <param name="rarity">海克斯品级名：Silver / Gold / Prismatic（不区分大小写）。</param>
	/// <param name="flags">PlayerRuneFlags 名称，逗号分隔；null 或空串为 None。GuaranteedFirstPick 需要 ApiVersion ≥ 2。</param>
	/// <param name="characterPool">角色池名：Ironclad / Silent / Regent / Defect / Necrobinder / Fool（愚者只在 0.114.0 及以上有对应角色）；null 为通用。</param>
	/// <param name="characterOrder">角色池内排序。</param>
	/// <param name="tagKey">海克斯标签键；null 或空白为 COMPREHENSIVE。</param>
	/// <param name="assetModId">图标与配置菜单来源显示用的模组 ID；null 视为本体。</param>
	/// <param name="isAvailableForPlayer">可选的发放过滤；联机两端必须对同一输入给出相同结果。</param>
	/// <exception cref="ArgumentException">类型或名称参数无效；此时不产生任何登记。</exception>
	/// <exception cref="InvalidOperationException">模型池或 SavedProperty 注册窗口已经关闭。</exception>
	public static void RegisterPlayerRune(
		Type runeType,
		string rarity,
		string? flags,
		string? characterPool,
		int characterOrder,
		string? tagKey,
		string? assetModId,
		Func<Player, bool>? isAvailableForPlayer)
	{
		HextechRarityTier parsedRarity = ParseEnumName<HextechRarityTier>(rarity, nameof(rarity));
		PlayerRuneFlags parsedFlags = ParsePlayerRuneFlags(flags);
		PlayerRuneCharacterPool? parsedCharacterPool = string.IsNullOrWhiteSpace(characterPool)
			? null
			: ParseEnumName<PlayerRuneCharacterPool>(characterPool, nameof(characterPool));
		HextechRunesApi.RegisterPlayerRuneCore(
			runeType,
			typeof(RelicModel),
			parsedRarity,
			parsedFlags,
			parsedCharacterPool,
			characterOrder,
			string.IsNullOrWhiteSpace(tagKey) ? HextechPlayerRuneRegistry.DefaultTagKey : tagKey,
			assetModId,
			isAvailableForPlayer);
	}

	/// <summary>
	/// 注册外部敌方海克斯。需要 ApiVersion ≥ 3。必须在模组初始化阶段、共享遗物池首次枚举前调用。
	/// 展示遗物只承载标题、图标与 relics 表的 &lt;图片文件名词干&gt;.enemyDescription，其 Rarity 必须是 RelicRarity.Starter；
	/// 效果是对每个敌人（开战时、战斗中加入、首领转阶段）施加一次 powerType，层数按强度档位取对应的 amount。
	/// </summary>
	/// <param name="displayRelicType">具体、封闭的 RelicModel 子类，只作展示载体，不进任何玩家池。</param>
	/// <param name="powerType">具体、封闭的 PowerModel 子类；效果完全由能力自己的原版钩子实现。</param>
	/// <param name="rarity">海克斯品级名：Silver / Gold / Prismatic（不区分大小写）。</param>
	/// <param name="amountAct1">强度档位 1（第一幕）施加的层数；不大于 0 表示该档不施加。</param>
	/// <param name="amountAct2">强度档位 2（第二幕）施加的层数。</param>
	/// <param name="amountAct3">强度档位 3（第三幕及之后、无尽循环）施加的层数。</param>
	/// <param name="flags">EnemyHexFlags 名称，逗号分隔；目前只有 Disabled（新配置里默认关闭）；null 或空串为 None。</param>
	/// <param name="assetModId">图标路径与配置菜单来源分组用的模组 ID；null 视为本体。</param>
	/// <param name="isAvailable">可选的抽取过滤；联机各端必须对同一局给出相同结果。</param>
	/// <exception cref="ArgumentException">类型、品级或标志名无效；此时不产生任何登记。</exception>
	/// <exception cref="InvalidOperationException">身份与已有敌方海克斯冲突，或模型池注册窗口已经关闭。</exception>
	public static void RegisterEnemyHex(
		Type displayRelicType,
		Type powerType,
		string rarity,
		int amountAct1,
		int amountAct2,
		int amountAct3,
		string? flags,
		string? assetModId,
		Func<IRunState, bool>? isAvailable)
	{
		HextechRarityTier parsedRarity = ParseEnumName<HextechRarityTier>(rarity, nameof(rarity));
		EnemyHexFlags parsedFlags = ParseFlagNames<EnemyHexFlags>(flags, nameof(flags));
		HextechRunesApi.RegisterEnemyHexCore(
			displayRelicType,
			powerType,
			parsedRarity,
			amountAct1,
			amountAct2,
			amountAct3,
			parsedFlags,
			assetModId,
			isAvailable);
	}

	/// <summary>
	/// 指定符文在选择界面和配置菜单上显示的来源标签，文字取 relic_collection 表的 HEXTECH_POOL.&lt;poolKey&gt;。
	/// 可以选已有的键（GENERIC、IRONCLAD 等），也可以在自己模组的 relic_collection.json 里新增。
	/// 未指定时，带角色池的符文显示角色名，其余显示“通用”。只影响界面文字，不影响发放。
	/// </summary>
	/// <exception cref="ArgumentException">类型不是具体的 RelicModel，或 poolKey 为空白。</exception>
	public static void SetPlayerRunePoolLabel(Type runeType, string poolKey)
	{
		HextechRunesApi.ValidateConcreteModelType(runeType, typeof(RelicModel), nameof(runeType), "Player rune");
		HextechExternalContentRegistry.SetPlayerRunePoolLabel(runeType, RequireKey(poolKey, nameof(poolKey)));
	}

	/// <summary>
	/// 指定符文所属的角色，给原版五个角色池以外的角色（例如模组角色）用：当前角色就是 characterType 时，
	/// 该符文在三选一里享受角色专属加权，与 characterPool 对原版角色的效果相同。只影响权重，不限制谁能拿到，
	/// 限制发放请用 RegisterPlayerRune 的 isAvailableForPlayer。以第一次登记为准。需要 ApiVersion ≥ 2。
	/// </summary>
	/// <exception cref="ArgumentException">runeType 不是具体的 RelicModel，或 characterType 不是具体的 CharacterModel。</exception>
	public static void SetPlayerRuneCharacter(Type runeType, Type characterType)
	{
		HextechRunesApi.ValidateConcreteModelType(runeType, typeof(RelicModel), nameof(runeType), "Player rune");
		HextechRunesApi.ValidateConcreteModelType(characterType, typeof(CharacterModel), nameof(characterType), "Character");
		HextechExternalContentRegistry.SetPlayerRuneCharacter(runeType, characterType);
	}

	/// <summary>
	/// 指定配置菜单里该模组内容（符文、锻造器与敌方海克斯）的分组标题，文字取 relic_collection 表的 titleKey。
	/// assetModId 与注册内容时传入的一致。未指定时显示“外部模组：&lt;assetModId&gt;”。只影响界面文字。
	/// </summary>
	/// <exception cref="ArgumentException">assetModId 或 titleKey 为空白。</exception>
	public static void RegisterConfigSectionTitle(string assetModId, string titleKey)
	{
		HextechExternalContentRegistry.RegisterConfigSectionTitle(
			RequireKey(assetModId, nameof(assetModId)),
			RequireKey(titleKey, nameof(titleKey)));
	}

	private static string RequireKey(string? value, string parameterName)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			throw new ArgumentException($"{parameterName} must not be empty.", parameterName);
		}

		return value.Trim();
	}

	// 只认枚举名：数字字符串会让调用方悄悄绑定到内部序号。
	internal static TEnum ParseEnumName<TEnum>(string? value, string parameterName)
		where TEnum : struct, Enum
	{
		string trimmed = value?.Trim() ?? string.Empty;
		foreach (string name in Enum.GetNames<TEnum>())
		{
			if (string.Equals(name, trimmed, StringComparison.OrdinalIgnoreCase))
			{
				return Enum.Parse<TEnum>(name);
			}
		}

		throw new ArgumentException(
			$"Unknown {typeof(TEnum).Name} name '{value}'. Expected one of: {string.Join(", ", Enum.GetNames<TEnum>())}.",
			parameterName);
	}

	internal static PlayerRuneFlags ParsePlayerRuneFlags(string? flags)
	{
		return ParseFlagNames<PlayerRuneFlags>(flags, nameof(flags));
	}

	// 逗号分隔的标志名；None 本身也是合法名字，结果等于不传。
	private static TFlags ParseFlagNames<TFlags>(string? flags, string parameterName)
		where TFlags : struct, Enum
	{
		ulong result = 0;
		if (string.IsNullOrWhiteSpace(flags))
		{
			return default;
		}

		foreach (string part in flags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			result |= Convert.ToUInt64(ParseEnumName<TFlags>(part, parameterName));
		}

		return (TFlags)Enum.ToObject(typeof(TFlags), result);
	}

	public static void RegisterExtraActProvider(Func<IRunState, string?> provider)
	{
		ArgumentNullException.ThrowIfNull(provider);
		lock (ExtraActProviderLock)
		{
			if (!ExtraActProviders.Contains(provider))
			{
				ExtraActProviders.Add(provider);
			}
		}
	}

	internal static string? GetCurrentExtraActId(IRunState runState)
	{
		Func<IRunState, string?>[] providers;
		lock (ExtraActProviderLock)
		{
			providers = ExtraActProviders.ToArray();
		}

		foreach (Func<IRunState, string?> provider in providers)
		{
			try
			{
				string? stageId = provider(runState);
				if (!string.IsNullOrWhiteSpace(stageId))
				{
					return stageId.Trim();
				}
			}
			catch (Exception ex)
			{
				if (HextechRunLogBudget.TryConsume("compat.extra-act-provider", 3))
				{
					HextechLog.Warn("Mayhem", $"Extra act provider failed and was ignored: {ex.Message}");
				}
			}
		}

		return null;
	}
}
