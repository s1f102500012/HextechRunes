namespace HextechRunes;

internal static partial class HextechCombatHooks
{
	// 潦草急就(敌方)：战斗中手牌上限减少 1/2/3。原版上限只有这一个静态 getter。
	// Harmony 禁止内联只对打补丁之后才编译的代码生效：别的模组先打过补丁的读取方（如 BaseLib 转译的抽牌、加牌状态机）
	// 编译时已内联常量 10，看不到本后缀。所以先打 getter，再给每个读取方挂空后缀，让 Harmony 按当前补丁重新编译它们，与加载顺序无关。
	[HextechPatch("combat.max-cards-in-hand", "潦草急就")]
	private static class MaxCardsInHandPatch
	{
		private static void Apply(Harmony harmony)
		{
			MethodInfo getter = AccessTools.PropertyGetter(typeof(CardPile), nameof(CardPile.MaxCardsInHand))
				?? throw new MissingMethodException(typeof(CardPile).FullName, nameof(CardPile.MaxCardsInHand));
			PatchGetterAndRecompileReaders(harmony, getter, new HarmonyMethod(typeof(MaxCardsInHandPatch), nameof(Postfix)));
		}

		private static void Postfix(ref int __result)
		{
			if (!CombatManager.Instance.IsInProgress
				|| HextechMayhemModifier.FindIn(RunManager.Instance.DebugOnlyGetState()) is not HextechMayhemModifier modifier)
			{
				return;
			}

			int reduction = HastyScribbleEnemyHex.GetHandLimitReduction(new HextechEnemyHexContext(modifier));
			if (reduction > 0)
			{
				__result = Math.Max(1, __result - reduction);
			}
		}
	}

	/// <summary>
	/// 给 <paramref name="getter"/> 打后缀，并让它所在程序集里的每个读取方按当前补丁重新编译。
	/// </summary>
	internal static void PatchGetterAndRecompileReaders(Harmony harmony, MethodInfo getter, HarmonyMethod postfix)
	{
		harmony.Patch(getter, postfix: postfix);
		IReadOnlyList<MethodInfo> readers = FindMethodsCalling(getter);
		if (readers.Count == 0)
		{
			// getter 后缀已生效；没有读取方说明原版改了读取方式，抛出让 HextechPatcher 报告失败，而不是静默成功。
			throw new InvalidOperationException($"no method in {getter.Module.Assembly.GetName().Name} calls {getter.DeclaringType?.Name}.{getter.Name}");
		}

		HarmonyMethod recompile = new(typeof(HextechCombatHooks), nameof(RecompileReaderPostfix));
		foreach (MethodInfo reader in readers)
		{
			harmony.Patch(reader, postfix: recompile);
		}
	}

	private static void RecompileReaderPostfix()
	{
	}

	/// <summary>
	/// <paramref name="target"/> 所在程序集里 IL 直接 <c>call</c> 它的读取方（含 async 状态机的 MoveNext）。
	/// </summary>
	internal static IReadOnlyList<MethodInfo> FindMethodsCalling(MethodInfo target)
	{
		const byte CallOpCode = 0x28;
		const BindingFlags DeclaredMethods = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
		int token = target.MetadataToken;
		List<MethodInfo> callers = [];
		foreach (Type type in AccessTools.GetTypesFromAssembly(target.Module.Assembly))
		{
			foreach (MethodInfo method in type.GetMethods(DeclaredMethods))
			{
				byte[]? il = method.GetMethodBody()?.GetILAsByteArray();
				if (il == null)
				{
					continue;
				}

				for (int i = 0; i + 4 < il.Length; i++)
				{
					if (il[i] == CallOpCode && BitConverter.ToInt32(il, i + 1) == token)
					{
						callers.Add(method);
						break;
					}
				}
			}
		}

		return callers;
	}
}
