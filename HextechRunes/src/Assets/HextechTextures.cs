using Godot;

namespace HextechRunes;

/// <summary>
/// 模组自建 UI 与特效用的纹理加载:原始 PNG/JPG 手动解码进模组私有缓存,不设 ResourcePath、不进原版 AssetCache
/// （原版 Cache 会 Dispose 路径相同但类型不符的资源，不能将自建纹理挂到其路径上）。
/// 走原版模型 getter 的图标(遗物/卡牌/能力)不经这里,直接由 PCK 内已导入资源满足。
/// </summary>
internal static class HextechTextures
{
	private static readonly Dictionary<string, Texture2D> TextureCache = new();
	private static readonly Dictionary<string, CompressedTexture2D> CompressedTextureCache = new();
	private static readonly Dictionary<string, Texture2D?> VanillaTextureCache = new(StringComparer.Ordinal);
	private static readonly HashSet<string> WarnedTextureMissPaths = new(StringComparer.Ordinal);
	private static Texture2D? _missingTexture;

	/// <summary>加载本模组自带的 UI/特效纹理;未命中时每个路径只告警一次,调用方不必再自行告警。</summary>
	internal static Texture2D? LoadUiTexture(string path)
	{
		if (TextureCache.TryGetValue(path, out Texture2D? cached))
		{
			if (IsTextureUsable(cached))
			{
				return cached;
			}

			TextureCache.Remove(path);
		}

		// 原始图像字节在支持的游戏版本间稳定,图片资源只手动解码;非图片路径(.tres 等)才走 ResourceLoader。
		bool isRawImage = IsRawImagePath(path);
		Texture2D? texture = isRawImage
			? LoadRawImageTexture(path)
			: LoadTextureThroughResourceLoader(path);
		if (texture != null && IsTextureUsable(texture))
		{
			TextureCache[path] = texture;
			return texture;
		}

		WarnTextureMissOnce(path, isRawImage ? "raw image decode miss" : "ResourceLoader miss");
		return null;
	}

	internal static CompressedTexture2D? LoadCompressedTexture(string path)
	{
		if (CompressedTextureCache.TryGetValue(path, out CompressedTexture2D? cachedTexture))
		{
			if (IsTextureUsable(cachedTexture))
			{
				return cachedTexture;
			}

			CompressedTextureCache.Remove(path);
		}

		try
		{
			if (ResourceLoader.Load<CompressedTexture2D>(path) is { } loadedTexture && IsTextureUsable(loadedTexture))
			{
				CompressedTextureCache[path] = loadedTexture;
				return loadedTexture;
			}
		}
		catch (Exception ex)
		{
			LogFailure(nameof(LoadCompressedTexture), ex);
		}

		WarnTextureMissOnce(path, "ResourceLoader returned no usable compressed texture");
		return null;
	}

	/// <summary>
	/// 加载原版 PCK 内的贴图(已导入资源,走 ResourceLoader);失败返回 null,调用方回退到程序化纹理。
	/// 结果(含未命中)按路径缓存,避免每次建粒子都重新查找。
	/// </summary>
	internal static Texture2D? LoadVanillaTexture(string resPath)
	{
		if (VanillaTextureCache.TryGetValue(resPath, out Texture2D? cached))
		{
			return cached != null && GodotObject.IsInstanceValid(cached) ? cached : null;
		}

		Texture2D? texture = ResourceLoader.Load(resPath) as Texture2D;
		VanillaTextureCache[resPath] = texture;
		return texture;
	}

	internal static Texture2D? GetMissingTexture()
	{
		if (IsTextureUsable(_missingTexture))
		{
			return _missingTexture;
		}

		try
		{
			const int size = 64;
			Image image = Image.CreateEmpty(size, size, useMipmaps: false, Image.Format.Rgba8);
			image.Fill(new Color(0.12f, 0.14f, 0.18f, 0.96f));
			Color accent = new(0.72f, 0.76f, 0.84f, 0.9f);
			for (int i = 10; i < size - 10; i++)
			{
				image.SetPixel(i, i, accent);
				image.SetPixel(size - 1 - i, i, accent);
			}

			_missingTexture = ImageTexture.CreateFromImage(image);
			return IsTextureUsable(_missingTexture) ? _missingTexture : null;
		}
		catch (Exception ex)
		{
			LogFailure(nameof(GetMissingTexture), ex);
			return null;
		}
	}

	internal static bool IsTextureUsable(Texture2D? texture)
	{
		if (texture == null)
		{
			return false;
		}

		try
		{
			return GodotObject.IsInstanceValid(texture) && texture.GetWidth() > 0 && texture.GetHeight() > 0;
		}
		catch (ObjectDisposedException)
		{
			return false;
		}
	}

	internal static void LogFailure(string site, Exception ex)
	{
		if (HextechRunLogBudget.TryConsume("assets.hook-failure", 10))
		{
			HextechLog.Error("Assets", $"{site} failed; keeping original result: {ex}");
		}
	}

	private static bool IsRawImagePath(string path)
	{
		return path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
			|| path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
			|| path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase);
	}

	private static Texture2D? LoadTextureThroughResourceLoader(string path)
	{
		try
		{
			return ResourceLoader.Load<Texture2D>(path);
		}
		catch (Exception ex)
		{
			LogFailure(nameof(LoadTextureThroughResourceLoader), ex);
			return null;
		}
	}

	/// <summary>图片文件头对应的编码；认不出时按 PNG 处理（解码失败自会报错）。</summary>
	internal enum RawImageFormat
	{
		Png,
		Jpeg,
		WebP
	}

	/// <summary>
	/// 按文件头而不是扩展名判断编码：打包时特效目录的 PNG 会原路径换成有损 WebP 以压缩包体（见 tools/pack_mod.gd），
	/// 源码与资源路径仍写 .png。
	/// </summary>
	internal static RawImageFormat DetectRawImageFormat(ReadOnlySpan<byte> bytes)
	{
		if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8))
		{
			return RawImageFormat.WebP;
		}

		return bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xD8 ? RawImageFormat.Jpeg : RawImageFormat.Png;
	}

	/// <summary>把原始图片字节解码进 <paramref name="image"/>；可在后台线程调用。</summary>
	internal static bool TryDecodeRawImage(Image image, byte[] bytes)
	{
		Error err = DetectRawImageFormat(bytes) switch
		{
			RawImageFormat.WebP => image.LoadWebpFromBuffer(bytes),
			RawImageFormat.Jpeg => image.LoadJpgFromBuffer(bytes),
			_ => image.LoadPngFromBuffer(bytes)
		};
		return err == Error.Ok;
	}

	private static Texture2D? LoadRawImageTexture(string path)
	{
		// 解码与建纹理整体兜底:LoadUiTexture 链上没有别的护栏。
		try
		{
			byte[] bytes = Godot.FileAccess.GetFileAsBytes(path);
			if (bytes.Length == 0)
			{
				return null;
			}

			Image image = new();
			if (!TryDecodeRawImage(image, bytes))
			{
				return null;
			}

			ImageTexture? imageTexture = ImageTexture.CreateFromImage(image);
			if (!IsTextureUsable(imageTexture))
			{
				imageTexture?.Dispose();
				return null;
			}

			return imageTexture;
		}
		catch (Exception ex)
		{
			LogFailure(nameof(LoadRawImageTexture), ex);
			return null;
		}
	}

	// 加载失败最终表现是静默 NOPE 占位,肉眼难归因;每路径告警一次方便定位打包/命名问题。
	private static void WarnTextureMissOnce(string path, string reason)
	{
		if (WarnedTextureMissPaths.Add(path))
		{
			HextechLog.Warn("Assets", $"Texture load miss ({reason}): {path}");
		}
	}
}
