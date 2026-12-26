using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using Microsoft.Maui.Controls;

namespace PCBetaMAUI.Services;

/// <summary>
/// In-memory cache for forum section logos. The cache lasts only for the current app process.
/// </summary>
public static class ForumLogoCache
{
    private static readonly ConcurrentDictionary<string, Lazy<Task<byte[]?>>> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static async Task<ImageSource?> LoadAsync(string logoUrl)
    {
        if (string.IsNullOrWhiteSpace(logoUrl))
            return null;

        var cacheKey = logoUrl.Trim();
        var lazyImage = Cache.GetOrAdd(
            cacheKey,
            static key => new Lazy<Task<byte[]?>>(
                () => LoadBytesAsync(key),
                LazyThreadSafetyMode.ExecutionAndPublication));

        var imageBytes = await lazyImage.Value;
        if (imageBytes is null or { Length: 0 })
        {
            Cache.TryRemove(new KeyValuePair<string, Lazy<Task<byte[]?>>>(cacheKey, lazyImage));
            return null;
        }

        return ImageSource.FromStream(() => new MemoryStream(imageBytes, writable: false));
    }

    private static async Task<byte[]?> LoadBytesAsync(string logoUrl)
    {
        try
        {
            var imageSource = await ImageDataLoader.LoadAsync(logoUrl);
            if (imageSource is null)
                return null;

            return await ReadImageSourceAsync(imageSource);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"板块 Logo 缓存加载失败: {logoUrl}, {ex.Message}");
            return null;
        }
    }

    private static async Task<byte[]?> ReadImageSourceAsync(ImageSource imageSource)
    {
        if (imageSource is not StreamImageSource streamImageSource)
            return null;

        var stream = await streamImageSource.Stream(CancellationToken.None);
        if (stream is null)
            return null;

        await using (stream)
        {
            await using var memoryStream = new MemoryStream();
            await stream.CopyToAsync(memoryStream);
            return memoryStream.ToArray();
        }
    }
}
