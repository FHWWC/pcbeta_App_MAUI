using System.Diagnostics;
using System.IO;
using Microsoft.Maui.Controls;
using SkiaSharp;
using Svg.Skia;

namespace PCBetaMAUI.Services;

public static class ImageDataLoader
{
    private const int MaxDecodedImageDimension = 2048;
    private const long MaxDecodedImagePixels = 4_000_000;

    public static bool IsBase64Image(string? imageUrl) =>
        !string.IsNullOrWhiteSpace(imageUrl) &&
        imageUrl.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase) &&
        imageUrl.Contains(";base64,", StringComparison.OrdinalIgnoreCase);

    public static bool TryDecodeBase64Image(string imageUrl, out byte[] imageBytes, out string extension)
    {
        imageBytes = Array.Empty<byte>();
        extension = "png";

        if (!IsBase64Image(imageUrl))
            return false;

        try
        {
            var commaIndex = imageUrl.IndexOf(',');
            if (commaIndex < 0)
                return false;

            var header = imageUrl[..commaIndex];
            var payload = imageUrl[(commaIndex + 1)..];
            var type = header["data:image/".Length..header.IndexOf(";base64", StringComparison.OrdinalIgnoreCase)]
                .ToLowerInvariant();
            extension = type == "jpeg" ? "jpg" : type;
            imageBytes = Convert.FromBase64String(payload);
            return imageBytes.Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static async Task<ImageSource?> LoadAsync(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
            return null;

        try
        {
            if (IsBase64Image(imageUrl))
            {
                if (!TryDecodeBase64Image(imageUrl.Trim(), out var base64Bytes, out _))
                    return null;

                var base64DisplayBytes = PrepareDisplayBytesForPlatform(base64Bytes, imageUrl);
                return base64DisplayBytes.Length == 0
                    ? null
                    : ImageSource.FromStream(() => new MemoryStream(base64DisplayBytes, writable: false));
            }

            var requestUrl = NormalizeRemoteImageUrl(imageUrl.Trim());
            if (requestUrl is null)
            {
                Debug.WriteLine($"图片地址不是有效的 HTTP/HTTPS URL: {imageUrl}");
                return null;
            }

            var imageBytes = await HttpClientManager.Instance.GetByteArrayAsync(requestUrl);
            if (imageBytes.Length == 0)
                return null;

            var displayBytes = IsSvg(imageBytes)
                ? ConvertSvgToPng(imageBytes, imageUrl)
                : PrepareDisplayBytesForPlatform(imageBytes, imageUrl);

            if (displayBytes.Length == 0)
                return null;

            // 普通图片和 GIF 保留完整字节流；SVG 转换为 PNG 后再交给 MAUI 控件显示。
            return ImageSource.FromStream(() => new MemoryStream(displayBytes, writable: false));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"图片数据流加载失败: {imageUrl}, {ex.Message}");
            return null;
        }
    }

    public static async Task<(ImageSource? imageSource, string fileSize)> LoadWithFileSizeAsync(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
            return (null, string.Empty);

        try
        {
            byte[] imageBytes;

            if (IsBase64Image(imageUrl))
            {
                if (!TryDecodeBase64Image(imageUrl.Trim(), out imageBytes, out _))
                    return (null, string.Empty);
            }
            else
            {
                var requestUrl = NormalizeRemoteImageUrl(imageUrl.Trim());
                if (requestUrl is null)
                {
                    Debug.WriteLine($"图片地址不是有效的 HTTP/HTTPS URL: {imageUrl}");
                    return (null, string.Empty);
                }

                imageBytes = await HttpClientManager.Instance.GetByteArrayAsync(requestUrl);
            }

            if (imageBytes.Length == 0)
                return (null, string.Empty);

            var displayBytes = IsSvg(imageBytes)
                ? ConvertSvgToPng(imageBytes, imageUrl)
                : PrepareDisplayBytesForPlatform(imageBytes, imageUrl);

            if (displayBytes.Length == 0)
                return (null, FormatFileSize(imageBytes.LongLength));

            return (
                ImageSource.FromStream(() => new MemoryStream(displayBytes, writable: false)),
                FormatFileSize(imageBytes.LongLength));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"图片数据流和文件大小加载失败: {imageUrl}, {ex.Message}");
            return (null, string.Empty);
        }
    }

    private static string FormatFileSize(long bytes)
    {
        const double unit = 1024;

        if (bytes < unit)
            return $"{bytes} B";

        var size = (double)bytes;
        var units = new[] { "KB", "MB", "GB", "TB" };
        var unitIndex = -1;

        while (size >= unit && unitIndex < units.Length - 1)
        {
            size /= unit;
            unitIndex++;
        }

        return $"{size.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} {units[unitIndex]}";
    }

    private static byte[] PrepareDisplayBytesForPlatform(byte[] imageBytes, string imageUrl)
    {
#if ANDROID
        return PrepareDisplayBytes(imageBytes, imageUrl);
#else
        return imageBytes;
#endif
    }

    private static byte[] PrepareDisplayBytes(byte[] imageBytes, string imageUrl)
    {
        if (imageBytes.Length == 0 || IsGif(imageBytes))
            return imageBytes;

        try
        {
            using var input = new SKMemoryStream(imageBytes);
            using var codec = SKCodec.Create(input);
            if (codec == null)
                return imageBytes;

            var sourceInfo = codec.Info;
            var scale = Math.Min(
                1d,
                Math.Min(
                    (double)MaxDecodedImageDimension / Math.Max(sourceInfo.Width, sourceInfo.Height),
                    Math.Sqrt((double)MaxDecodedImagePixels / Math.Max(1L, (long)sourceInfo.Width * sourceInfo.Height))));

            if (scale >= 1d)
                return imageBytes;

            var width = Math.Max(1, (int)Math.Round(sourceInfo.Width * scale));
            var height = Math.Max(1, (int)Math.Round(sourceInfo.Height * scale));
            var targetInfo = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);

            using var bitmap = new SKBitmap(targetInfo);
            var result = codec.GetPixels(targetInfo, bitmap.GetPixels());
            if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
                return imageBytes;

            using var resizedImage = SKImage.FromBitmap(bitmap);
            using var encoded = resizedImage.Encode(SKEncodedImageFormat.Jpeg, 90);
            var resizedBytes = encoded?.ToArray();
            if (resizedBytes is { Length: > 0 })
            {
                Debug.WriteLine($"图片已限制解码尺寸: {imageUrl}, {sourceInfo.Width}x{sourceInfo.Height} -> {width}x{height}");
                return resizedBytes;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"图片尺寸限制失败，保留原始数据: {imageUrl}, {ex.Message}");
        }

        return imageBytes;
    }

    private static bool IsGif(byte[] imageBytes) =>
        imageBytes.Length >= 6 &&
        (imageBytes[0..6].AsSpan().SequenceEqual("GIF87a"u8) ||
         imageBytes[0..6].AsSpan().SequenceEqual("GIF89a"u8));

    private static string? NormalizeRemoteImageUrl(string imageUrl)
    {
        if (Uri.TryCreate(imageUrl, UriKind.Absolute, out var absoluteUri) &&
            (absoluteUri.Scheme == Uri.UriSchemeHttp || absoluteUri.Scheme == Uri.UriSchemeHttps))
        {
            return absoluteUri.ToString();
        }

        if (Uri.TryCreate(new Uri(ApiService.BaseUrl), imageUrl.StartsWith('/') ? imageUrl : $"/{imageUrl}", out var relativeUri))
            return relativeUri.ToString();

        return null;
    }

    private static bool IsSvg(byte[] imageBytes)
    {
        var previewLength = Math.Min(imageBytes.Length, 4096);
        var preview = System.Text.Encoding.UTF8.GetString(imageBytes, 0, previewLength);
        return preview.Contains("<svg", StringComparison.OrdinalIgnoreCase);
    }

    private static byte[] ConvertSvgToPng(byte[] svgBytes, string imageUrl)
    {
        using var svgStream = new MemoryStream(svgBytes, writable: false);
        var svg = new SKSvg();
        var picture = svg.Load(svgStream);

        if (picture == null)
        {
            throw new InvalidOperationException($"SVG 图片没有有效的绘图内容: {imageUrl}");
        }

        var bounds = picture.CullRect;
        var width = Math.Max(1, (int)Math.Ceiling(bounds.Width));
        var height = Math.Max(1, (int)Math.Ceiling(bounds.Height));

        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        // 某些 SVG 的 viewBox/绘图边界不是从 (0, 0) 开始，先平移到 PNG 画布坐标系。
        canvas.Translate(-bounds.Left, -bounds.Top);
        canvas.DrawPicture(picture);
        canvas.Flush();

        using var pngData = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return pngData?.ToArray() ?? Array.Empty<byte>();
    }
}
