using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PCBetaMAUI.Services;

/// <summary>
/// 处理论坛返回的 403「异常请求验证」滑块页。
/// </summary>
internal static class SessionReviewHandler
{
    public const string SessionReviewUrl = "https://bbs.pcbeta.com/__session_review";
    public const string SessionReviewCookieName = "session_reviewed";

    private static readonly Regex ChallengeRegex =
        new(@"data-challenge=[""']([^""']+)[""']", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex DistanceRegex =
        new(@"data-distance=[""']([^""']+)[""']", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool IsVerificationPage(string? html)
    {
        if (string.IsNullOrEmpty(html))
            return false;

        return IsSessionReviewPage(html) || IsEnvironmentVerificationPage(html);
    }

    public static bool IsSessionReviewPage(string? html)
    {
        if (string.IsNullOrEmpty(html))
            return false;

        return html.Contains("异常请求验证", StringComparison.Ordinal)
            || html.Contains("请求异常，请完成安全验证", StringComparison.Ordinal)
            || html.Contains("/__session_review", StringComparison.Ordinal)
            || html.Contains("data-challenge=", StringComparison.Ordinal)
               && html.Contains("data-distance=", StringComparison.Ordinal);
    }

    public static bool IsEnvironmentVerificationPage(string? html)
    {
        if (string.IsNullOrEmpty(html))
            return false;

        return html.Contains("请启用 JavaScript", StringComparison.OrdinalIgnoreCase)
            || html.Contains("access_env_challenge", StringComparison.OrdinalIgnoreCase)
            || html.Contains("action=environment", StringComparison.OrdinalIgnoreCase)
               && html.Contains("/__access_review", StringComparison.OrdinalIgnoreCase);
    }

    public static async Task<bool> TryPassAsync(
        HttpClient httpClient,
        string verificationHtml,
        string targetUrl,
        CancellationToken cancellationToken = default)
    {
        var challengeMatch = ChallengeRegex.Match(verificationHtml ?? string.Empty);
        var distanceMatch = DistanceRegex.Match(verificationHtml ?? string.Empty);

        if (!challengeMatch.Success || !distanceMatch.Success)
        {
            if (!IsEnvironmentVerificationPage(verificationHtml))
            {
                Debug.WriteLine("⚠️ 验证响应不是可识别的滑块页或环境校验页");
                return false;
            }

            Debug.WriteLine("⚠️ 当前响应是环境校验页，先刷新环境校验并重新获取滑块参数");
            var refreshedHtml = await RefreshVerificationPageAsync(
                httpClient,
                targetUrl,
                cancellationToken);

            challengeMatch = ChallengeRegex.Match(refreshedHtml ?? string.Empty);
            distanceMatch = DistanceRegex.Match(refreshedHtml ?? string.Empty);
        }

        if (!challengeMatch.Success || !distanceMatch.Success)
        {
            Debug.WriteLine("⚠️ 刷新后的响应仍缺少 challenge/distance，无法提交滑块验证");
            return false;
        }

        if (!Uri.TryCreate(targetUrl, UriKind.Absolute, out var target))
        {
            Debug.WriteLine($"⚠️ 滑块验证目标 URL 无效: {targetUrl}");
            return false;
        }

        var returnTo = target.PathAndQuery + target.Fragment;
        var form = new Dictionary<string, string>
        {
            ["action"] = "slide",
            ["distance"] = distanceMatch.Groups[1].Value,
            ["challenge"] = challengeMatch.Groups[1].Value,
            ["return_to"] = returnTo,
            ["client_platform"] = "Win32",
            ["screen_resolution"] = "1280x800",
            ["webgl_vendor"] = "Google Inc. (Intel)",
            ["webgl_renderer"] = "ANGLE (Intel, Intel(R) UHD Graphics 620 (0x00003EA0) Direct3D11 vs_5_0 ps_5_0, D3D11)"
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, SessionReviewUrl)
        {
            Content = new FormUrlEncodedContent(form)
        };
        request.Headers.Referrer = target;
        request.Headers.Accept.ParseAdd("application/json");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            Debug.WriteLine($"❌ /__session_review 请求失败: {(int)response.StatusCode}");
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var ok = document.RootElement.TryGetProperty("ok", out var property)
                && property.ValueKind == JsonValueKind.True;

            Debug.WriteLine(ok
                ? "✅ 已通过 /__session_review 会话验证"
                : $"❌ /__session_review 验证未通过: {body}");
            return ok;
        }
        catch (JsonException)
        {
            Debug.WriteLine($"❌ /__session_review 返回非 JSON 内容: {body}");
            return false;
        }
    }

    private static async Task<string?> RefreshVerificationPageAsync(
        HttpClient httpClient,
        string targetUrl,
        CancellationToken cancellationToken)
    {
        using (var environmentContent = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["action"] = "environment",
            ["platform"] = "Win32",
            ["webdriver"] = "0",
            ["headless"] = "0",
            ["cdp"] = "1"
        }))
        using (var environmentRequest = new HttpRequestMessage(
                   HttpMethod.Post,
                   "https://bbs.pcbeta.com/__access_review")
        {
            Content = environmentContent
        })
        {
            environmentRequest.Headers.Accept.ParseAdd("application/json");
            using var environmentResponse = await httpClient.SendAsync(
                environmentRequest,
                cancellationToken);
            await environmentResponse.Content.ReadAsByteArrayAsync(cancellationToken);
        }

        using var pageResponse = await httpClient.GetAsync(targetUrl, cancellationToken);
        var pageBytes = await pageResponse.Content.ReadAsByteArrayAsync(cancellationToken);
        return Encoding.UTF8.GetString(pageBytes);
    }

    public static string? GetCookie(CookieContainer? container, string url, string name)
    {
        if (container == null || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return null;

        try
        {
            return container.GetCookies(uri)
                .Cast<Cookie>()
                .FirstOrDefault(cookie => cookie.Name == name)
                ?.Value;
        }
        catch
        {
            return null;
        }
    }
}
