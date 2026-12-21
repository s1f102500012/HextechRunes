using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using HextechRunes;
using HextechRunesSponsorPack;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace HextechRunes.Tests;

internal static partial class Program
{
	[HextechTest]
	private static void MayhemTemporaryRestoreLeavesActiveCountersIntact()
	{
		using IDisposable models = InjectMissingModels(typeof(HextechMayhemModifier));
		HextechMayhemModifier template = ModelDb.Modifier<HextechMayhemModifier>();
		HextechMayhemModifier active = (HextechMayhemModifier)template.ToMutable();
		HextechMayhemCombatTrackingState prior = new();
		prior.BloodPactProcsThisTurn[7] = 1;
		SerializableModifier save = new()
		{
			Id = template.Id,
			Props = new SavedProperties
			{
				strings = [new SavedProperties.SavedProperty<string>(nameof(active.SavedCombatTrackingJson), prior.Serialize())]
			}
		};

		active.CombatTracking.BloodPactProcsThisTurn[7] = 2;
		HextechMayhemModifier temporary = (HextechMayhemModifier)ModifierModel.FromSerializable(save);
		Equal(1, temporary.CombatTracking.BloodPactProcsThisTurn[7], "older snapshot loaded into temporary modifier");
		Equal(2, active.CombatTracking.BloodPactProcsThisTurn[7], "live per-turn limit survives temporary restore");
		Equal(0, template.CombatTracking.BloodPactProcsThisTurn.Count, "canonical state stays empty");
		FieldInfo context = AccessTools.Field(typeof(HextechMayhemModifier), "_runContext");
		Equal(3, new[] { template, active, temporary }.Select(m => context.GetValue(m))
			.Distinct(ReferenceEqualityComparer.Instance).Count(), "each modifier owns its context");
	}

	[HextechTest]
	private static void ModelInstanceStateIsIsolatedAfterClone()
	{
		// 原版 MutableClone 先 MemberwiseClone 再调 DeepCloneFields/AfterCloned；本模组字段若没在这两处重建，
		// 模板与所有副本就共用同一个可变对象（#86：Mayhem 的 _runContext）。只扫描两个包自己声明的字段（含继承字段）。
		Assembly[] packages = [typeof(CollectorRune).Assembly, typeof(DesperateFinaleRune).Assembly];
		Type[] roots = [typeof(RelicModel), typeof(ModifierModel), typeof(PowerModel), typeof(CardModel)];
		List<string> failures = [];
		HashSet<string> usedAllowances = [];
		// 每类：具体子类总数 / 含可能共享引用字段、实际克隆比较过的数量。
		Dictionary<Type, int> total = roots.ToDictionary(static root => root, static _ => 0);
		Dictionary<Type, int> scanned = roots.ToDictionary(static root => root, static _ => 0);
		foreach (Type type in packages.SelectMany(a => a.GetTypes())
			.Where(t => !t.IsAbstract && !t.ContainsGenericParameters && roots.Any(t.IsSubclassOf))
			.OrderBy(static t => t.FullName, StringComparer.Ordinal))
		{
			total[roots.First(type.IsSubclassOf)]++;
			if (!GetPackageInstanceFields(type, packages).Any(field => MayHoldInstanceState(field.FieldType, packages)))
			{
				continue;
			}

			using IDisposable models = InjectMissingModels(type);
			AbstractModel template = ModelDb.GetById<AbstractModel>(ModelDb.GetId(type));
			AbstractModel first = CloneThroughVanilla(template);
			AbstractModel second = CloneThroughVanilla(template);
			scanned[roots.First(type.IsSubclassOf)]++;
			CompareCloneState(type.Name, template, first, second, packages, 0, failures, usedAllowances,
				new HashSet<object>(ReferenceEqualityComparer.Instance));

			if (type == typeof(CollectorRune))
			{
				FieldInfo field = AccessTools.Field(type, "_creditedExecutions");
				HashSet<Creature> credits = (HashSet<Creature>)field.GetValue(first)!;
				Expect(ReferenceEquals(credits.Comparer, ReferenceEqualityComparer.Instance), "collector identity comparer");
				credits.Add((Creature)RuntimeHelpers.GetUninitializedObject(typeof(Creature)));
				Equal(0, ((HashSet<Creature>)field.GetValue(second)!).Count, "collector credits stay local");
			}
		}

		Console.WriteLine($"  clone scan (compared/total): {string.Join(", ", roots.Select(root => $"{root.Name}={scanned[root]}/{total[root]}"))}");
		Expect(scanned[typeof(RelicModel)] > 0 && scanned[typeof(ModifierModel)] > 0,
			$"clone scan should reach relics and the Mayhem modifier: {string.Join(", ", scanned.Select(static p => $"{p.Key.Name}={p.Value}"))}");
		string[] staleAllowances = SharedByDesignCloneFields.Keys.Except(usedAllowances).ToArray();
		Expect(staleAllowances.Length == 0, $"白名单条目已不再命中，删掉它们: [{string.Join(", ", staleAllowances)}]");
		Expect(failures.Count == 0, $"克隆后实例数据必须独立（在 DeepCloneFields/AfterCloned 里重建）: [{string.Join("; ", failures)}]");
	}

	/// <summary>
	/// 按设计在模板与副本之间共享的字段，键为“声明类型.字段名”。每条都要写清理由；不再命中的条目会让测试失败。
	/// </summary>
	private static readonly Dictionary<string, string> SharedByDesignCloneFields = new(StringComparer.Ordinal)
	{
		// 赞助包条件附魔锻造器的选项表：集合表达式给 IReadOnlyList 生成的只读包装（编译器类型，落在本程序集），
		// 元素是不可变 record（卡牌类型、层数、创建附魔与悬浮提示的工厂委托），整局只读，不随实例变化。
		["MysticForge.Options"] = "只读选项配置表，元素为不可变 record",
		["EnchantmentForge.Options"] = "只读选项配置表，元素为不可变 record",
	};

	private const int MaxCloneScanDepth = 4;

	private static AbstractModel CloneThroughVanilla(AbstractModel template) => template switch
	{
		RelicModel relic => relic.ToMutable(),
		ModifierModel modifier => modifier.ToMutable(),
		PowerModel power => power.ToMutable(),
		CardModel card => card.ToMutable(),
		_ => throw new InvalidOperationException($"{template.GetType().Name} is not a scanned model kind")
	};

	private static IEnumerable<FieldInfo> GetPackageInstanceFields(Type type, Assembly[] packages)
	{
		for (Type? parent = type; parent != null && packages.Contains(parent.Assembly); parent = parent.BaseType)
		{
			foreach (FieldInfo field in parent.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
			{
				yield return field;
			}
		}
	}

	// 静态预筛：字段类型可能装着按实例独立的引用对象。值类型按值复制，委托与 Godot 节点不归模型实例所有。
	private static bool MayHoldInstanceState(Type fieldType, Assembly[] packages)
	{
		if (fieldType.IsValueType || fieldType == typeof(string) || typeof(Delegate).IsAssignableFrom(fieldType)
			|| typeof(Godot.GodotObject).IsAssignableFrom(fieldType) || typeof(AbstractModel).IsAssignableFrom(fieldType))
		{
			return false;
		}

		return fieldType.IsArray
			|| IsMutableCollectionType(fieldType)
			|| packages.Contains(fieldType.Assembly)
			|| fieldType == typeof(object)
			|| fieldType.IsInterface;
	}

	private enum CloneStateKind
	{
		Skip,
		Collection,
		PackageObject
	}

	// 按运行时值分类：只要求可变集合（含非空数组）和本模组声明的引用对象独立；原版类型、模型实例、委托、Godot 节点不归本模组字段所有。
	private static CloneStateKind ClassifyCloneState(object value, Assembly[] packages)
	{
		Type type = value.GetType();
		if (type.IsValueType || value is string or Delegate or Godot.GodotObject or AbstractModel)
		{
			return CloneStateKind.Skip;
		}

		if (value is Array array)
		{
			return array.Length > 0 ? CloneStateKind.Collection : CloneStateKind.Skip;
		}

		if (IsMutableCollectionType(type))
		{
			return CloneStateKind.Collection;
		}

		return packages.Contains(type.Assembly) ? CloneStateKind.PackageObject : CloneStateKind.Skip;
	}

	private static void CompareCloneState(
		string path,
		object template,
		object first,
		object second,
		Assembly[] packages,
		int depth,
		List<string> failures,
		HashSet<string> usedAllowances,
		HashSet<object> visited)
	{
		if (!visited.Add(first))
		{
			return;
		}

		foreach (FieldInfo field in GetPackageInstanceFields(first.GetType(), packages))
		{
			string key = $"{field.DeclaringType!.Name}.{CloneFieldDisplayName(field)}";
			string fieldPath = $"{path}.{CloneFieldDisplayName(field)}";
			object? t = field.GetValue(template);
			object? a = field.GetValue(first);
			object? b = field.GetValue(second);
			object? sample = a ?? b ?? t;
			if (sample == null)
			{
				// 延迟初始化的 null 没有引用可共享。
				continue;
			}

			CloneStateKind kind = ClassifyCloneState(sample, packages);
			if (kind == CloneStateKind.Skip)
			{
				continue;
			}

			// 模板已有的集合（含空集合）不能在克隆时丢失。延迟创建时两个副本也要一致。
			if (kind == CloneStateKind.Collection && (a == null || b == null))
			{
				failures.Add($"{fieldPath} (declared as {key}) is missing on a clone");
				continue;
			}

			// 任意两份非空值都不能是同一个对象：副本之间、副本与模板之间。
			if ((a != null && ReferenceEquals(a, b)) || (a != null && ReferenceEquals(a, t)) || (b != null && ReferenceEquals(b, t)))
			{
				// 字段已改为独立对象时，不再消费旧白名单。
				if (SharedByDesignCloneFields.ContainsKey(key))
				{
					usedAllowances.Add(key);
				}
				else
				{
					failures.Add($"{fieldPath} (declared as {key}) is shared");
				}
				continue;
			}

			if (kind == CloneStateKind.PackageObject && a != null && b != null && t != null && depth < MaxCloneScanDepth)
			{
				CompareCloneState(fieldPath, t, a, b, packages, depth + 1, failures, usedAllowances, visited);
			}
		}
	}

	private static string CloneFieldDisplayName(FieldInfo field)
	{
		// 自动属性的后备字段显示为属性名。
		string name = field.Name;
		return name.StartsWith('<') && name.IndexOf('>') is > 1 and int end ? name[1..end] : name;
	}

	private static string StaticStateManifestFileName => $"static_state_manifest.{ModInfo.TargetGameVersion}.txt";

	/// <summary>
	/// 可变静态字段清单快照:进程级可变状态是联机分叉与读档串状态的温床,新增一个就必须在这里显形并说明作用域。
	/// 列出非 readonly、非 const 的静态字段,以及类型为可变集合的 static readonly 字段(引用不变、内容可变,同样跨对局存活);
	/// 其余 readonly 字段(反射句柄、数组常量表、不可变/只读集合)不在此列。readonly 可变集合行末带 <c> [readonly]</c>。
	/// 用 HEXTECH_WRITE_PATCH_MANIFEST=1 重生成。
	/// </summary>
	[HextechTest]
	private static void StaticStateManifestMatchesCheckedInList()
	{
		string manifestPath = Path.Combine(AppContext.BaseDirectory, StaticStateManifestFileName);
		string[] actual = BuildStaticStateManifest();
		if (Environment.GetEnvironmentVariable("HEXTECH_WRITE_PATCH_MANIFEST") == "1")
		{
			string sourcePath = Path.Combine(FindTestsSourceDirectory(), StaticStateManifestFileName);
			File.WriteAllText(sourcePath, "# 由 HEXTECH_WRITE_PATCH_MANIFEST=1 生成;每行 = 类型.字段 : 字段类型(可变静态字段);行末 [readonly] = static readonly 的可变集合(规则见 IsMutableCollectionType)。\n" + string.Join("\n", actual) + "\n", Encoding.UTF8);
			Console.WriteLine($"static state manifest written: {sourcePath}");
		}

		Expect(File.Exists(manifestPath), $"{StaticStateManifestFileName} should exist at {manifestPath} (run with HEXTECH_WRITE_PATCH_MANIFEST=1 to generate)");
		string[] expected = File.ReadAllLines(manifestPath)
			.Select(static line => line.Trim())
			.Where(static line => line.Length > 0 && !line.StartsWith('#'))
			.ToArray();

		string[] missing = expected.Except(actual, StringComparer.Ordinal).ToArray();
		string[] unexpected = actual.Except(expected, StringComparer.Ordinal).ToArray();
		Expect(
			missing.Length == 0 && unexpected.Length == 0,
			$"static state manifest drift; removed: [{string.Join("; ", missing)}] new mutable statics: [{string.Join("; ", unexpected)}]");
	}

	internal static string[] BuildStaticStateManifest()
	{
		List<string> lines = [];
		foreach (Type type in typeof(ModEntry).Assembly.GetTypes())
		{
			if (type.Name.StartsWith('<'))
			{
				continue;
			}

			foreach (FieldInfo field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
			{
				if (field.IsLiteral || field.Name.StartsWith('<'))
				{
					continue;
				}

				if (field.IsInitOnly)
				{
					if (IsMutableCollectionType(field.FieldType))
					{
						lines.Add($"{type.FullName}.{field.Name} : {field.FieldType.Name} [readonly]");
					}

					continue;
				}

				lines.Add($"{type.FullName}.{field.Name} : {field.FieldType.Name}");
			}
		}

		lines.Sort(StringComparer.Ordinal);
		return lines.ToArray();
	}

	// 内容可变的泛型集合定义（含并发版本与 ConditionalWeakTable），以及声明为可变集合接口的字段。
	private static readonly Type[] MutableCollectionDefinitions =
	[
		typeof(Dictionary<,>),
		typeof(SortedDictionary<,>),
		typeof(SortedList<,>),
		typeof(HashSet<>),
		typeof(SortedSet<>),
		typeof(List<>),
		typeof(LinkedList<>),
		typeof(Queue<>),
		typeof(PriorityQueue<,>),
		typeof(Stack<>),
		typeof(ConcurrentDictionary<,>),
		typeof(ConcurrentQueue<>),
		typeof(ConcurrentStack<>),
		typeof(ConcurrentBag<>),
		typeof(ConditionalWeakTable<,>),
		typeof(IDictionary<,>),
		typeof(ISet<>),
		typeof(IList<>),
		typeof(ICollection<>),
	];

	/// <summary>
	/// static readonly 字段是否算跨对局的可变静态状态：字段类型（或其基类）是 <see cref="MutableCollectionDefinitions"/> 里的泛型集合。
	/// 数组不算（多是常量表）；不可变集合、<c>IReadOnly*</c>、<c>Frozen*</c>、<c>Immutable*</c> 不在表内，也不算。
	/// </summary>
	private static bool IsMutableCollectionType(Type fieldType)
	{
		for (Type? current = fieldType; current != null && current != typeof(object); current = current.BaseType)
		{
			if (current.IsGenericType && MutableCollectionDefinitions.Contains(current.GetGenericTypeDefinition()))
			{
				return true;
			}
		}

		return false;
	}
}
