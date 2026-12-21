using System.Text.Json;

namespace HextechRunes;

internal static partial class HextechTelemetry
{
	private static TelemetryConfig LoadConfig()
	{
		return LoadConfig(GetConfigPath(), message => HextechLog.Warn("Mayhem", message));
	}

	internal static TelemetryConfig LoadConfig(string path, Action<string> warn)
	{
		try
		{
			EnsureConfigFile(path);
			return ParseConfig(File.ReadAllText(path));
		}
		catch (Exception ex)
		{
			warn($"Telemetry config read failed, upload disabled: {ex.Message}");
		}

		return new TelemetryConfig(false, DefaultEndpoint);
	}

	/// <summary>
	/// 解析 telemetry_config.json。endpoint 缺失/为空时只补默认地址,保留用户写的 enabled
	/// (<c>{"enabled":false}</c> 必须仍是关闭);文档为空或损坏时关闭本次上报，不覆盖配置。
	/// </summary>
	internal static TelemetryConfig ParseConfig(string json)
	{
		TelemetryConfig? config = JsonSerializer.Deserialize<TelemetryConfig>(json, JsonOptions);
		if (config == null)
		{
			return new TelemetryConfig(false, DefaultEndpoint);
		}

		return string.IsNullOrWhiteSpace(config.Endpoint)
			? config with { Endpoint = DefaultEndpoint }
			: config;
	}

	private static void EnsureConfigFile(string configPath)
	{
		if (File.Exists(configPath))
		{
			return;
		}

		Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
		TelemetryConfig config = new(true, DefaultEndpoint);
		// 即使检查后有其他进程创建了文件，也不能覆盖对方的选择。
		using FileStream file = new(configPath, FileMode.CreateNew, FileAccess.Write);
		JsonSerializer.Serialize(file, config, new JsonSerializerOptions(JsonOptions) { WriteIndented = true });
	}

	private static string GetConfigPath()
	{
		return HextechDataPaths.GetFilePath(ConfigFileName);
	}

	private static string GetPendingPath()
	{
		return HextechDataPaths.GetFilePath(PendingFileName);
	}
}
