using System.Net.Http;
using System.Diagnostics;
using PCBetaMAUI.Models;
using System.Text.Json;
using System.Text;

namespace PCBetaMAUI.Services;

/// <summary>
/// 全局 HttpClient 管理
/// 因为接口调用不返回 Auth Token，所以在应用程序生命周期内使用同一个 HttpClient
/// 通过 CookieContainer 管理用户会话
/// </summary>
public static class HttpClientManager
{
    private static readonly AsyncLocal<int> _autoRecoverySuppression = new();
    private static readonly SemaphoreSlim _reauthenticationLock = new(1, 1);
    //  改为可变的引用，支持重新创建
    private static HttpClientWithCookieManagement _httpClientWrapper =
        CreateNewHttpClient().GetAwaiter().GetResult();

    /// <summary>
    /// 获取全局 HttpClient 实例的包装对象
    /// </summary>
    public static HttpClientWithCookieManagement Instance => _httpClientWrapper;

    /// <summary>
    /// 创建全新的 HttpClient 和 Handler
    /// </summary>
    private static async Task<HttpClientWithCookieManagement> CreateNewHttpClient()
    {
        var handler = new HttpClientHandler
        {
            UseCookies = true,
            CookieContainer = new System.Net.CookieContainer(),
            AllowAutoRedirect = true,
            //  自动处理各种内容编码
            AutomaticDecompression = System.Net.DecompressionMethods.All
        };

        InitializeJavaScriptVerificationCookies(handler.CookieContainer);

        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        // 根据运行平台设置 User-Agent
        AppOnlineConfig config=new AppOnlineConfig();

        try
        {
            var appResult = await new HttpClient().GetStringAsync("https://pastebin.com/raw/ajyLmGX1").ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(appResult))
            {
                config=JsonSerializer.Deserialize<AppOnlineConfig>(appResult);
            }

        }
        catch(Exception ex)
        {

        }

#if ANDROID
        if (!string.IsNullOrWhiteSpace(config.AndroidUA))
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd(config.AndroidUA);
        }

        //client.DefaultRequestHeaders.Add("sec-ch-ua-mobile", "?0");
        //client.DefaultRequestHeaders.Add("sec-ch-ua-platform", "Windows");
#else
        if (!string.IsNullOrWhiteSpace(config.WinUA))
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd(config.WinUA);
        }
#endif

        //  添加Accept-Encoding头部
        client.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate, br");
        //  添加Accept-Language头部
        client.DefaultRequestHeaders.Add("Accept-Language", "zh-CN,zh;q=0.9");

        return new HttpClientWithCookieManagement(client, handler);
    }

    /// <summary>
    /// 初始化服务端 JavaScript 校验脚本需要的 Cookie。
    /// HttpClient 不执行 JavaScript，因此手动写入脚本会设置的校验值。
    /// </summary>
    private static void InitializeJavaScriptVerificationCookies(System.Net.CookieContainer cookieContainer)
    {
        var uri = new Uri("https://pcbeta.com");
        cookieContainer.Add(uri, new System.Net.Cookie("access_js_verified", "1", "/", "pcbeta.com"));
        cookieContainer.Add(uri, new System.Net.Cookie("access_js_platform", "Win32", "/", "pcbeta.com"));

        Debug.WriteLine("✅ 已初始化 pcbeta.com 域 JavaScript 校验 Cookie");
    }

    /// <summary>
    /// ⚠️ 重置 HttpClient（创建全新实例）
    /// 这是最彻底的方式清除所有 Cookie 和会话信息
    /// </summary>
    public static async Task ResetHttpClientAsync()
    {
        try
        {
            Debug.WriteLine("⚠️ 正在重置 HttpClient...");

            // 释放旧的 HttpClient 和 Handler
            _httpClientWrapper?.Dispose();

            // 创建全新的 HttpClient 和 Handler
            _httpClientWrapper = await CreateNewHttpClient().ConfigureAwait(false);

            Debug.WriteLine(" HttpClient 已重置，所有 Cookie 已清除");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 重置 HttpClient 时出错: {ex.Message}");
        }
    }

    internal static bool IsAutoRecoverySuppressed => _autoRecoverySuppression.Value > 0;

    internal static IDisposable SuppressAutoRecovery()
    {
        _autoRecoverySuppression.Value++;
        return new AutoRecoveryScope();
    }

    internal static SemaphoreSlim GetReauthenticationLock() => _reauthenticationLock;

    private sealed class AutoRecoveryScope : IDisposable
    {
        public void Dispose()
        {
            _autoRecoverySuppression.Value = Math.Max(0, _autoRecoverySuppression.Value - 1);
        }
    }
}

/// <summary>
/// HttpClient 包装器，提供Cookie管理功能
/// </summary>
public class HttpClientWithCookieManagement : IDisposable
{
    private const string LoginPageUrl = "https://bbs.pcbeta.com/member.php?mod=logging&action=login";
    private const string AccessReviewUrl = "https://bbs.pcbeta.com/__access_review";
    private static readonly SemaphoreSlim _sessionReviewLock = new(1, 1);
    private readonly HttpClient _httpClient;
    private readonly HttpClientHandler _handler;
    private readonly Task _environmentVerificationTask;
    private bool _disposed = false;

    public HttpClientWithCookieManagement(HttpClient httpClient, HttpClientHandler handler)
    {
        _httpClient = httpClient;
        _handler = handler;
        _environmentVerificationTask = VerifyEnvironmentAsync();
    }

    /// <summary>
    /// 获取基础 HttpClient 实例
    /// </summary>
    public HttpClient Client => _httpClient;

    /// <summary>
    /// 执行 GET 请求
    /// </summary>
    private async Task VerifyEnvironmentAsync()
    {
        try
        {
            using (var pageResponse = await _httpClient.GetAsync(LoginPageUrl))
            {
                await pageResponse.Content.ReadAsStringAsync();
                pageResponse.EnsureSuccessStatusCode();
            }

            var loginUri = new Uri(LoginPageUrl);
            var challengeCookie = _handler.CookieContainer
                .GetCookies(loginUri)
                .Cast<System.Net.Cookie>()
                .FirstOrDefault(cookie => cookie.Name == "access_env_challenge");

            if (challengeCookie == null)
            {
                return;
                //throw new InvalidOperationException("访问登录页后未获取 access_env_challenge Cookie");
            }

            using var reviewContent = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["action"] = "environment",
                ["platform"] = "Win32",
                ["webdriver"] = "0",
                ["headless"] = "0",
                ["cdp"] = "1"
            });

            using var reviewResponse = await _httpClient.PostAsync(AccessReviewUrl, reviewContent);
            var reviewResultText= await reviewResponse.Content.ReadAsStringAsync();
            reviewResponse.EnsureSuccessStatusCode();

            var verifiedCookie = _handler.CookieContainer
                .GetCookies(new Uri(AccessReviewUrl))
                .Cast<System.Net.Cookie>()
                .FirstOrDefault(cookie => cookie.Name == "access_env_verified");

            if (verifiedCookie == null)
            {
                //throw new InvalidOperationException("环境审核响应未获取 access_env_verified Cookie");
                return;
            }

            //Debug.WriteLine("✅ PCBETA 环境验证完成，已获取 access_env_verified Cookie");
        }
        catch (Exception ex)
        {
            //Debug.WriteLine($"❌ PCBETA 环境验证失败: {ex.Message}");
            return;
        }
    }

    public async Task<HttpResponseMessage> GetAsync(string requestUri)
    {
        return await SendWithAutoRecoveryAsync(
            client => client.SendGetRawAsync(requestUri),
            requestUri);
    }

    /// <summary>
    /// 下载二进制内容
    /// </summary>
    public async Task<byte[]> GetByteArrayAsync(string requestUri)
    {
        try
        {
            using var response = await GetAsync(requestUri);
            var responseBytes = await response.Content.ReadAsByteArrayAsync();
            var contentType = response.Content.Headers.ContentType?.ToString() ?? "未提供";

            Debug.WriteLine($"📥 二进制请求: {requestUri}");
            Debug.WriteLine($"   状态码: {(int)response.StatusCode} {response.ReasonPhrase}");
            Debug.WriteLine($"   Content-Type: {contentType}");
            Debug.WriteLine($"   响应长度: {responseBytes.Length} bytes");

            var responsePreview = GetResponsePreview(responseBytes);
            if (!response.IsSuccessStatusCode)
            {
                Debug.WriteLine($"❌ 请求失败，响应内容预览: {responsePreview}");
                throw new HttpRequestException(
                    $"下载失败: {(int)response.StatusCode} {response.ReasonPhrase}; URL={requestUri}; Content-Type={contentType}");
            }

            if (IsJavaScriptVerificationResponse(responsePreview))
            {
                Debug.WriteLine($"❌ 检测到 JavaScript 校验页面，未返回图片: {requestUri}");
                Debug.WriteLine($"   校验页内容预览: {responsePreview}");
                throw new InvalidOperationException(
                    $"服务器返回 JavaScript 校验页面而非二进制图片: {requestUri}");
            }

            if (responseBytes.Length == 0)
            {
                Debug.WriteLine($"⚠️ 请求成功但响应为空: {requestUri}");
            }

            return responseBytes;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ GetByteArrayAsync 异常: URL={requestUri}");
            Debug.WriteLine($"   异常类型: {ex.GetType().FullName}");
            Debug.WriteLine($"   异常信息: {ex.Message}");
            Debug.WriteLine($"   InnerException: {ex.InnerException?.Message ?? "无"}");
            throw;
        }
    }

    private static string GetResponsePreview(byte[] responseBytes)
    {
        if (responseBytes.Length == 0)
        {
            return "<空响应>";
        }

        var previewLength = Math.Min(responseBytes.Length, 512);
        var preview = System.Text.Encoding.UTF8.GetString(responseBytes, 0, previewLength)
            .Replace("\r", " ")
            .Replace("\n", " ");
        return preview.Length > 300 ? preview[..300] : preview;
    }

    private static bool IsJavaScriptVerificationResponse(string responsePreview)
    {
        return responsePreview.Contains("请启用 JavaScript", StringComparison.OrdinalIgnoreCase) ||
               responsePreview.Contains("access_js_verified", StringComparison.OrdinalIgnoreCase) ||
               responsePreview.Contains("access_js_platform", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 执行 POST 请求
    /// </summary>
    public async Task<HttpResponseMessage> PostAsync(string requestUri, HttpContent content)
    {
        var contentBytes = await content.ReadAsByteArrayAsync();
        var contentHeaders = content.Headers.ToDictionary(header => header.Key, header => header.Value.ToArray());

        await EnsureSessionReviewedAsync();

        return await SendWithAutoRecoveryAsync(
            client => client.SendPostRawAsync(requestUri, CreateContent(contentBytes, contentHeaders)),
            requestUri);
    }

    /// <summary>
    /// 使用指定的 HttpRequestMessage 发送请求
    /// </summary>
    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        var contentBytes = request.Content == null ? null : await request.Content.ReadAsByteArrayAsync();
        var requestHeaders = request.Headers.ToDictionary(header => header.Key, header => header.Value.ToArray());
        var contentHeaders = request.Content?.Headers
            .ToDictionary(header => header.Key, header => header.Value.ToArray());

        await EnsureSessionReviewedAsync();

        return await SendWithAutoRecoveryAsync(client =>
        {
            var retryRequest = new HttpRequestMessage(request.Method, request.RequestUri);
            foreach (var header in requestHeaders)
                retryRequest.Headers.TryAddWithoutValidation(header.Key, header.Value);

            if (contentBytes != null)
                retryRequest.Content = CreateContent(contentBytes, contentHeaders);

            return client.SendRequestRawAsync(retryRequest);
        }, request.RequestUri?.ToString());
    }

    /// <summary>
    /// 执行 HEAD 请求
    /// </summary>
    public async Task<HttpResponseMessage> HeadAsync(string requestUri)
    {
        return await SendWithAutoRecoveryAsync(client => client.SendHeadRawAsync(requestUri), requestUri);
    }

    private async Task<HttpResponseMessage> SendWithAutoRecoveryAsync(
        Func<HttpClientWithCookieManagement, Task<HttpResponseMessage>> send,
        string? targetUrl = null)
    {
        var response = await send(this);
        var responseBytes = await ReadAndRestoreContentAsync(response);

        if (IsAccessChallengeResponse(responseBytes) &&
            !HttpClientManager.IsAutoRecoverySuppressed)
        {
            Debug.WriteLine("⚠️ 检测到 JavaScript 环境校验页，开始刷新访问校验");
            var accessReviewPassed = await TryAccessReviewAsync();
            if (accessReviewPassed)
            {
                response.Dispose();
                Debug.WriteLine("🔁 访问校验刷新成功，重试原请求");
                var accessReviewResponse = await send(HttpClientManager.Instance);
                await ReadAndRestoreContentAsync(accessReviewResponse);
                return accessReviewResponse;
            }

            Debug.WriteLine("❌ 访问校验刷新失败，继续执行其他会话恢复逻辑");
        }

        if (response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable &&
            !HttpClientManager.IsAutoRecoverySuppressed)
        {
            Debug.WriteLine("⚠️ 请求返回 503 全局人机验证，开始自动重新认证");
            var reauthenticated = await TryReauthenticateAsync();
            if (reauthenticated)
            {
                response.Dispose();
                Debug.WriteLine("🔁 自动重新认证成功，重试原请求");
                var reauthenticatedResponse = await send(HttpClientManager.Instance);
                await ReadAndRestoreContentAsync(reauthenticatedResponse);
                return reauthenticatedResponse;
            }

            Debug.WriteLine("❌ 自动重新认证失败，不再重试原请求");
            return response;
        }

        if (!IsAccessChallengeResponse(responseBytes) &&
            !SessionReviewHandler.IsVerificationPage(Encoding.UTF8.GetString(responseBytes)))
        {
            return response;
        }

        var html = Encoding.UTF8.GetString(responseBytes);
        if (!await EnsureSessionReviewedAsync(html, targetUrl))
        {
            Debug.WriteLine("⚠️ 会话滑块验证失败，不再重试原请求");
            return await CreateResponseWithContentAsync(response, responseBytes);
        }

        response.Dispose();
        var retryResponse = await send(HttpClientManager.Instance);
        await ReadAndRestoreContentAsync(retryResponse);
        return retryResponse;
    }

    private async Task<bool> EnsureSessionReviewedAsync(string? verificationHtml = null, string? targetUrl = null)
    {
        if (HasSessionReviewCookie())
            return true;

        await _sessionReviewLock.WaitAsync();
        try
        {
            if (HasSessionReviewCookie())
                return true;

            if (!string.IsNullOrWhiteSpace(verificationHtml) && !string.IsNullOrWhiteSpace(targetUrl))
                return await SessionReviewHandler.TryPassAsync(
                    _httpClient,
                    verificationHtml,
                    targetUrl);

            using var response = await _httpClient.GetAsync("https://bbs.pcbeta.com/forum.php?inajax=1");
            var html = await response.Content.ReadAsStringAsync();
            if (SessionReviewHandler.IsVerificationPage(html))
            {
                return await SessionReviewHandler.TryPassAsync(
                    _httpClient,
                    html,
                    "https://bbs.pcbeta.com/forum.php?inajax=1");
            }

            return HasSessionReviewCookie();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 会话滑块验证异常: {ex.Message}");
            return false;
        }
        finally
        {
            _sessionReviewLock.Release();
        }
    }

    private bool HasSessionReviewCookie()
    {
        const string cookieUrl = "https://pcbeta.com/";
        return SessionReviewHandler.GetCookie(
                   _handler.CookieContainer,
                   cookieUrl,
                   SessionReviewHandler.SessionReviewCookieName) is not null;
    }

    private static bool IsHtmlResponse(HttpResponseMessage response, byte[] responseBytes)
    {
        var contentType = response.Content.Headers.ContentType?.MediaType;
        if (string.Equals(contentType, "text/html", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(contentType, "application/xhtml+xml", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var previewLength = Math.Min(responseBytes.Length, 256);
        if (previewLength == 0)
            return false;

        var preview = Encoding.UTF8.GetString(responseBytes, 0, previewLength).TrimStart();
        return preview.StartsWith("<!doctype html", StringComparison.OrdinalIgnoreCase) ||
               preview.StartsWith("<html", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 调用服务器访问验证接口，刷新验证 Cookie。
    /// 此请求必须绕过 SendWithAutoRecoveryAsync，避免验证请求再次触发自动恢复。
    /// </summary>
    private async Task<bool> TryAccessReviewAsync()
    {
        try
        {
            using var reviewContent = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["action"] = "environment",
                ["platform"] = "Win32",
                ["webdriver"] = "0",
                ["headless"] = "0",
                ["cdp"] = "1"
            });

            using var reviewResponse = await _httpClient.PostAsync(AccessReviewUrl, reviewContent);
            var reviewText = await reviewResponse.Content.ReadAsStringAsync();

            if (!reviewResponse.IsSuccessStatusCode)
            {
                Debug.WriteLine($"⚠️ AccessReviewUrl 返回状态码 {(int)reviewResponse.StatusCode}");
                return false;
            }

            var verifiedCookie = _handler.CookieContainer
                .GetCookies(new Uri(AccessReviewUrl))
                .Cast<System.Net.Cookie>()
                .FirstOrDefault(cookie => cookie.Name == "access_env_verified");

            var success = verifiedCookie != null ||
                !IsAccessChallengeResponse(Encoding.UTF8.GetBytes(reviewText));

            Debug.WriteLine(success
                ? "✅ AccessReviewUrl 调用完成，准备重试原请求"
                : "⚠️ AccessReviewUrl 调用后仍未通过访问验证");
            return success;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ AccessReviewUrl 调用异常: {ex.Message}");
            return false;
        }
    }

    private async Task<bool> TryReauthenticateAsync()
    {
        await HttpClientManager.GetReauthenticationLock().WaitAsync();
        try
        {
            var passwordService = new PasswordSecurityService();
            var username = await passwordService.GetLastUsernameAsync();
            if (string.IsNullOrWhiteSpace(username))
                return false;

            var password = await passwordService.GetPasswordAsync(username);
            if (string.IsNullOrWhiteSpace(password))
                return false;

            var questionId = await passwordService.GetSecurityQuestionIdAsync(username);
            var answer = await passwordService.GetSecurityAnswerAsync(username);
            var apiService = new ApiService();

            using (HttpClientManager.SuppressAutoRecovery())
            {
                await apiService.LogoutAsync();
                await HttpClientManager.ResetHttpClientAsync();
                var (success, _) = await apiService.LoginAsync(username, password, questionId, answer);
                Debug.WriteLine(success ? "✅ 自动重新登录成功" : "❌ 自动重新登录失败");
                return success;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 自动重新登录异常: {ex.Message}");
            return false;
        }
        finally
        {
            HttpClientManager.GetReauthenticationLock().Release();
        }
    }

    private static async Task<byte[]> ReadAndRestoreContentAsync(HttpResponseMessage response)
    {
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var headers = response.Content.Headers.ToDictionary(header => header.Key, header => header.Value.ToArray());
        response.Content = CreateContent(bytes, headers);
        return bytes;
    }

    private static bool IsAccessChallengeResponse(byte[] responseBytes)
    {
        var content = Encoding.UTF8.GetString(responseBytes);
        return content.Contains("<!doctype html", StringComparison.OrdinalIgnoreCase) &&
               content.Contains("请启用 JavaScript", StringComparison.OrdinalIgnoreCase);
    }

    private static ByteArrayContent CreateContent(byte[] bytes, IDictionary<string, string[]>? headers = null)
    {
        var content = new ByteArrayContent(bytes);
        if (headers != null)
        {
            foreach (var header in headers)
                content.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
        return content;
    }

    private static async Task<HttpResponseMessage> CreateResponseWithContentAsync(
        HttpResponseMessage response, byte[] responseBytes)
    {
        response.Content = CreateContent(responseBytes);
        await Task.CompletedTask;
        return response;
    }

    private async Task<HttpResponseMessage> SendGetRawAsync(string requestUri)
    {
        await _environmentVerificationTask;
        return await _httpClient.GetAsync(requestUri);
    }

    private async Task<HttpResponseMessage> SendPostRawAsync(string requestUri, HttpContent content)
    {
        await _environmentVerificationTask;
        return await _httpClient.PostAsync(requestUri, content);
    }

    private async Task<HttpResponseMessage> SendRequestRawAsync(HttpRequestMessage request)
    {
        await _environmentVerificationTask;
        return await _httpClient.SendAsync(request);
    }

    private async Task<HttpResponseMessage> SendHeadRawAsync(string requestUri)
    {
        await _environmentVerificationTask;
        using var request = new HttpRequestMessage(HttpMethod.Head, requestUri);
        return await _httpClient.SendAsync(request);
    }

    /// <summary>
    /// 清除所有保存的 Cookie
    /// ⚠️ 用于退出登录时调用，清除用户会话
    /// 
    /// 这个方法使用两种策略：
    /// 1. 尝试标记所有 Cookie 为过期（某些情况下可能无效）
    /// 2. 创建新的 CookieContainer（部分清除）
    /// 
    /// 最彻底的方法：调用 HttpClientManager.ResetHttpClient() 创建全新的 HttpClient
    /// </summary>
    public void ClearCookies()
    {
        try
        {
            if (_handler?.CookieContainer != null)
            {
                //  策略1：获取所有域的 Cookie 并标记为过期
                try
                {
                    var domains = new[] { "bbs.pcbeta.com", "i.pcbeta.com", "pcbeta.com", ".pcbeta.com" };
                    int totalCleared = 0;

                    foreach (var domain in domains)
                    {
                        try
                        {
                            var uri = new Uri($"https://{domain}");
                            var cookies = _handler.CookieContainer.GetCookies(uri);

                            foreach (System.Net.Cookie cookie in cookies)
                            {
                                cookie.Expired = true;
                                totalCleared++;
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"⚠️ 清除 {domain} 的 Cookie 时出错: {ex.Message}");
                        }
                    }

                    Debug.WriteLine($"📋 已标记 {totalCleared} 个 Cookie 为过期");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"⚠️ 标记 Cookie 过期失败: {ex.Message}");
                }

                //  策略2：创建全新的 CookieContainer（这会清除所有 Cookie）
                try
                {
                    _handler.CookieContainer = new System.Net.CookieContainer();
                    Debug.WriteLine(" 已创建新的 CookieContainer");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"❌ 创建新 CookieContainer 失败: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 清除 Cookie 时出错: {ex.Message}");
        }
    }

    /// <summary>
    /// 清除特定域名的 Cookie
    /// </summary>
    public void ClearCookiesForDomain(string domain)
    {
        try
        {
            if (_handler?.CookieContainer != null)
            {
                // 获取指定域的所有 Cookie
                var uri = new Uri($"https://{domain}");
                var cookies = _handler.CookieContainer.GetCookies(uri);

                Debug.WriteLine($"📋 准备清除域 {domain} 的 {cookies.Count} 个 Cookie");

                // 遍历并删除所有 Cookie
                foreach (System.Net.Cookie cookie in cookies)
                {
                    cookie.Expired = true;
                }

                Debug.WriteLine($" 已清除域 {domain} 的 Cookie");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 清除特定域 Cookie 时出错: {ex.Message}");
        }
    }

    /// <summary>
    /// 获取 CookieContainer（用于调试或高级操作）
    /// </summary>
    public System.Net.CookieContainer? GetCookieContainer()
    {
        return _handler?.CookieContainer;
    }

    /// <summary>
    /// 获取当前保存的所有 Cookie 数量（用于调试）
    /// </summary>
    public int GetCookieCount()
    {
        try
        {
            if (_handler?.CookieContainer == null)
                return 0;

            var domains = new[] { "bbs.pcbeta.com", "i.pcbeta.com", "pcbeta.com" };
            int totalCount = 0;

            foreach (var domain in domains)
            {
                try
                {
                    var uri = new Uri($"https://{domain}");
                    var cookies = _handler.CookieContainer.GetCookies(uri);
                    totalCount += cookies.Count;
                }
                catch { }
            }

            return totalCount;
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>
    /// 释放资源
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        try
        {
            _handler?.Dispose();
            _httpClient?.Dispose();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 释放资源时出错: {ex.Message}");
        }

        _disposed = true;
    }
}
