using Microsoft.Maui.Controls;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Storage;
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace PCBetaMAUI.Controls;

/// <summary>
/// GIF 显示控件：
/// - Android: 尝试使用 pl.droidsonroids.gif.GifDrawable（需在 Android 项目中添加依赖），
/// - 其它平台: 回退为普通 Image 显示第一帧。
/// </summary>
public class GifImageView : ContentView
{
    private const int MaxDecodedImageDimension = 2048;
    private const long MaxDecodedImagePixels = 4_000_000;

    private readonly Image _fallbackImage;
    public string Url { get; }
    public double GifWidth { get; }
    public double GifHeight { get; }

    public GifImageView(string url, double width = -1, double height = -1)
    {
        Url = url ?? string.Empty;
        GifWidth = width;
        GifHeight = height;

        _fallbackImage = new Image
        {
            Aspect = Aspect.AspectFit,
            Margin = new Thickness(0, 10),
        };

        if (GifWidth > 0)
            _fallbackImage.WidthRequest = Math.Min(GifWidth, 300);
        if (GifHeight > 0)
            _fallbackImage.HeightRequest = GifHeight;

        Content = _fallbackImage;
        _ = LoadFallbackImageAsync();
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        _ = TryApplyNativeGifAsync();
    }

    private async Task TryApplyNativeGifAsync()
    {
        try
        {
            if (DeviceInfo.Platform != DevicePlatform.Android)
                return; // 仅在 Android 上尝试原生 GIF

#if ANDROID
            if (string.IsNullOrEmpty(Url))
                return;

            var cacheFile = Path.Combine(FileSystem.CacheDirectory, $"gif_{Guid.NewGuid()}.gif");

            try
            {
                Debug.WriteLine($"🎞️ 开始通过 HttpClient 下载 GIF: {Url}");
                var imageBytes = await Services.HttpClientManager.Instance.GetByteArrayAsync(Url);
                Debug.WriteLine($"🎞️ GIF 下载完成: {Url}, 长度={imageBytes.Length} bytes");
                await File.WriteAllBytesAsync(cacheFile, imageBytes);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"⚠️ 下载 GIF 失败，回退到静态 Image: {ex.Message}");
                return;
            }

            try
            {
                var nativeImage = _fallbackImage.Handler?.PlatformView as Android.Widget.ImageView;
                if (nativeImage == null)
                {
                    await Task.Delay(80);
                    nativeImage = _fallbackImage.Handler?.PlatformView as Android.Widget.ImageView;
                }

                if (nativeImage != null)
                {
                    try
                    {
                        // Avoid a direct compile-time dependency on the optional "pl.droidsonroids.gif" binding.
                        // Try to create the GifDrawable via reflection; if that fails, fall back to a static bitmap.
                        Type gifType = null;
                        try
                        {
                            gifType = Type.GetType("pl.droidsonroids.gif.GifDrawable");
                        }
                        catch { }

                        if (gifType != null)
                        {
                            var bounds = GetImageBounds(cacheFile);
                            if (RequiresSampledDecode(bounds.width, bounds.height))
                            {
                                SetSampledBitmap(nativeImage, cacheFile);
                                return;
                            }

                            object gifInstance = null;
                            try
                            {
                                gifInstance = Activator.CreateInstance(gifType, cacheFile);
                            }
                            catch
                            {
                                // Ignore and fall through to bitmap fallback below
                            }

                            if (gifInstance is Android.Graphics.Drawables.Drawable drawable)
                            {
                                nativeImage.SetImageDrawable(drawable);
                            }
                            else
                            {
                                SetSampledBitmap(nativeImage, cacheFile);
                            }
                        }
                        else
                        {
                            SetSampledBitmap(nativeImage, cacheFile);
                        }
                    }
                    catch (Exception dex)
                    {
                        Debug.WriteLine($"❌ 设置 GifDrawable 失败: {dex.Message}");
                    }
                }

            }
            catch (Exception ex)
            {
                Debug.WriteLine($"❌ GifImageView Android handler error: {ex.Message}");
            }
#endif
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ GifImageView TryApplyNativeGifAsync 错误: {ex.Message}");
        }
    }

    private async Task LoadFallbackImageAsync()
    {
        try
        {
            if (string.IsNullOrEmpty(Url))
                return;

            Debug.WriteLine($"🎞️ 开始下载 GIF 静态预览: {Url}");
            var imageBytes = await Services.HttpClientManager.Instance.GetByteArrayAsync(Url);
            Debug.WriteLine($"🎞️ GIF 静态预览下载完成: {Url}, 长度={imageBytes.Length} bytes");
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
#if ANDROID
                using var bounds = new Android.Graphics.BitmapFactory.Options { InJustDecodeBounds = true };
                Android.Graphics.BitmapFactory.DecodeByteArray(imageBytes, 0, imageBytes.Length, bounds);
                var sampleSize = CalculateSampleSize(bounds.OutWidth, bounds.OutHeight);
                var options = new Android.Graphics.BitmapFactory.Options { InSampleSize = sampleSize };
                var bitmap = Android.Graphics.BitmapFactory.DecodeByteArray(imageBytes, 0, imageBytes.Length, options);
                if (bitmap != null)
                {
                    using var output = new MemoryStream();
                    bitmap.Compress(Android.Graphics.Bitmap.CompressFormat.Png, 100, output);
                    bitmap.Recycle();
                    _fallbackImage.Source = ImageSource.FromStream(() => new MemoryStream(output.ToArray(), writable: false));
                }
#else
                _fallbackImage.Source = ImageSource.FromStream(() =>
                    new MemoryStream(imageBytes, writable: false));
#endif
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 下载 GIF 静态预览失败: {ex.Message}");
        }
    }

#if ANDROID
    private static (int width, int height) GetImageBounds(string path)
    {
        using var options = new Android.Graphics.BitmapFactory.Options { InJustDecodeBounds = true };
        Android.Graphics.BitmapFactory.DecodeFile(path, options);
        return (options.OutWidth, options.OutHeight);
    }

    private static bool RequiresSampledDecode(int width, int height) =>
        width > 0 && height > 0 &&
        (width > MaxDecodedImageDimension || height > MaxDecodedImageDimension ||
         (long)width * height > MaxDecodedImagePixels);

    private static int CalculateSampleSize(int width, int height)
    {
        if (width <= 0 || height <= 0)
            return 1;

        var sampleSize = 1;
        while (width / (sampleSize * 2) >= 1 && height / (sampleSize * 2) >= 1 &&
               (width / (sampleSize * 2) > MaxDecodedImageDimension ||
                height / (sampleSize * 2) > MaxDecodedImageDimension ||
                (long)(width / (sampleSize * 2)) * (height / (sampleSize * 2)) > MaxDecodedImagePixels))
        {
            sampleSize *= 2;
        }

        return sampleSize;
    }

    private static void SetSampledBitmap(Android.Widget.ImageView imageView, string path)
    {
        var bounds = GetImageBounds(path);
        var options = new Android.Graphics.BitmapFactory.Options
        {
            InSampleSize = CalculateSampleSize(bounds.width, bounds.height)
        };
        var bitmap = Android.Graphics.BitmapFactory.DecodeFile(path, options);
        if (bitmap != null)
            imageView.SetImageBitmap(bitmap);
    }
#endif
}
