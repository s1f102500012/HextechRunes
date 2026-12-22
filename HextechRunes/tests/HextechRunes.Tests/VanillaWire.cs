using System.Collections;
using System.Reflection;
using System.Text.Json;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace HextechRunes.Tests;

/// <summary>
/// 原版存档 JSON 与联机封包的往返工具。两条路径的差别正是本模组奖励最容易出错的地方：
/// JSON 保存完整 ModelId，封包大多只写 Entry，读回时由原版按字段推断类别
/// （例如 <see cref="SerializableReward.CardPoolIds"/> 读成 CARD_POOL，来源读成 ENCOUNTER）。
/// 测试进程不跑原版 <see cref="ModelIdSerializationCache"/> 初始化，写包前要临时补齐本次用到的
/// Entry、Category 和 SavedProperty 名，并调整位宽；读完后完整还原映射与位宽，不影响其他测试。
/// 原版遇到未登记 ID 会走 Log.Warn，而测试进程里原版 Logger 会段错误，所以必须事先补齐。
/// </summary>
internal static class VanillaWire
{
	private const int MaxCollectDepth = 8;

	/// <summary>按原版存档用的 JsonTypeInfo 序列化后再读回。</summary>
	internal static T JsonRoundTrip<T>(T value)
	{
		var info = JsonSerializationUtility.GetTypeInfo<T>();
		return JsonSerializer.Deserialize(JsonSerializer.Serialize(value, info), info)
			?? throw new InvalidOperationException($"{typeof(T).Name} JSON round trip produced null");
	}

	/// <summary>
	/// 用原版 PacketWriter/PacketReader 写一遍再读回，并断言读包恰好消费了写入的全部位。
	/// 需要补进映射的 ModelId 从 <paramref name="value"/> 的对象图里自动收集（字段、属性、集合元素）；
	/// 对象图里看不到、但写包时会用到的 ID 由 <paramref name="extraIds"/> 补充。
	/// </summary>
	internal static T PacketRoundTrip<T>(T value, params ModelId[] extraIds)
		where T : IPacketSerializable, new()
	{
		Collected collected = Collect(value);
		using (RegisterNetIds(collected.Ids.Concat(extraIds), collected.PropertyNames))
		{
			PacketWriter writer = new();
			writer.Write(value);
			PacketReader reader = new();
			reader.Reset(writer.Buffer);
			T received = reader.Read<T>();
			if (writer.BitPosition != reader.BitPosition)
			{
				throw new InvalidOperationException(
					$"{typeof(T).Name} packet not fully consumed: wrote {writer.BitPosition} bits, read {reader.BitPosition} bits");
			}

			return received;
		}
	}

	/// <summary>从对象图中收集所有非空 ModelId（去重、保持首次出现顺序）。</summary>
	internal static IReadOnlyList<ModelId> CollectModelIds(object? value) => Collect(value).Ids;

	/// <summary>
	/// 临时向原版双向映射补齐 Entry、Category 与 SavedProperty 名，按补齐后的表长放大位宽（不缩小）。
	/// 释放时还原四组映射与位宽。
	/// </summary>
	internal static IDisposable RegisterNetIds(IEnumerable<ModelId> ids, IEnumerable<string>? propertyNames = null)
	{
		ModelId[] list = ids.Where(static id => id != null).ToArray();
		NetIdScope scope = new();
		try
		{
			scope.Add("Entry", "_entryNameToNetIdMap", "_netIdToEntryNameMap", list.Select(static id => id.Entry));
			scope.Add("Category", "_categoryNameToNetIdMap", "_netIdToCategoryNameMap", list.Select(static id => id.Category));
			scope.Add("Property", "_propertyNameToNetIdMap", "_netIdToPropertyNameMap", propertyNames ?? []);
			return scope;
		}
		catch
		{
			scope.Dispose();
			throw;
		}
	}

	private sealed record Collected(List<ModelId> Ids, List<string> PropertyNames);

	private static Collected Collect(object? root)
	{
		Collected result = new([], []);
		HashSet<ModelId> seenIds = [];
		HashSet<string> seenNames = new(StringComparer.Ordinal);
		HashSet<object> visited = new(ReferenceEqualityComparer.Instance);
		Assembly vanilla = typeof(ModelId).Assembly;

		void Visit(object? value, int depth)
		{
			if (value == null || depth > MaxCollectDepth)
			{
				return;
			}

			if (value is ModelId id)
			{
				if (seenIds.Add(id))
				{
					result.Ids.Add(id);
				}

				return;
			}

			Type type = value.GetType();
			// 不进入模型实例：存档结构里只该出现 ID，模型自身的运行时状态与写包无关。
			if (value is string || type.IsPrimitive || type.IsEnum || value is AbstractModel || value is Delegate)
			{
				return;
			}

			if (!type.IsValueType && !visited.Add(value))
			{
				return;
			}

			if (value is IEnumerable sequence)
			{
				foreach (object? item in sequence)
				{
					Visit(item, depth + 1);
				}

				return;
			}

			if (type.Assembly != vanilla)
			{
				return;
			}

			// SavedProperties 在封包里按属性名查表，名字同样要登记。
			if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(SavedProperties.SavedProperty<>)
				&& type.GetField("name")?.GetValue(value) is string name && seenNames.Add(name))
			{
				result.PropertyNames.Add(name);
			}

			const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
			foreach (FieldInfo field in type.GetFields(flags))
			{
				Visit(field.GetValue(value), depth + 1);
			}

			foreach (PropertyInfo property in type.GetProperties(flags))
			{
				if (property.GetIndexParameters().Length == 0 && property.GetMethod != null)
				{
					Visit(property.GetValue(value), depth + 1);
				}
			}
		}

		Visit(root, 0);
		return result;
	}

	private sealed class NetIdScope : IDisposable
	{
		private static readonly Type Cache = typeof(ModelIdSerializationCache);
		private readonly Stack<Action> _restore = new();

		public void Add(string kind, string forwardName, string reverseName, IEnumerable<string> values)
		{
			var forward = (Dictionary<string, int>)AccessTools.Field(Cache, forwardName).GetValue(null)!;
			var reverse = (List<string>)AccessTools.Field(Cache, reverseName).GetValue(null)!;
			KeyValuePair<string, int>[] forwardSnapshot = forward.ToArray();
			string[] reverseSnapshot = reverse.ToArray();
			PropertyInfo bits = AccessTools.Property(Cache, kind + "IdBitSize")
				?? throw new MissingMemberException(Cache.FullName, kind + "IdBitSize");
			int previousBits = (int)bits.GetValue(null)!;
			_restore.Push(() =>
			{
				bits.SetValue(null, previousBits);
				forward.Clear();
				foreach ((string key, int netId) in forwardSnapshot)
				{
					forward.Add(key, netId);
				}

				reverse.Clear();
				reverse.AddRange(reverseSnapshot);
			});

			foreach (string value in values)
			{
				if (forward.TryAdd(value, reverse.Count))
				{
					reverse.Add(value);
				}
			}

			// 原版按 ceil(log2(表长)) 取位宽；这里取 floor(log2)+1，对任意表长都足够，且写读两端一致。
			int required = reverse.Count == 0 ? 0 : int.Log2(reverse.Count) + 1;
			bits.SetValue(null, Math.Max(previousBits, required));
		}

		public void Dispose()
		{
			while (_restore.TryPop(out Action? restore))
			{
				restore();
			}
		}
	}
}
