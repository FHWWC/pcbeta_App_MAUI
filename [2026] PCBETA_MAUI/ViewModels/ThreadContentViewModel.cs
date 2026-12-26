using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Maui.Views;
using CommunityToolkit.Maui.Extensions;
using PCBetaMAUI.Models;
using PCBetaMAUI.Services;
using PCBetaMAUI.Views;
using System.Collections.ObjectModel;
using System.Diagnostics;
using static PCBetaMAUI.Services.ApiService;
using Microsoft.Maui.Controls;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Graphics;

namespace PCBetaMAUI.ViewModels;

/// <summary>
/// ViewModel for thread content page showing individual thread/post content
/// </summary>
public partial class ThreadContentViewModel : ObservableObject
{
    private readonly ApiService _apiService;
    private readonly INavigationService _navigationService;
    private readonly IAlertService _alertService;  //  新增：弹窗服务
    private readonly UserBlockService _userBlockService = UserBlockService.Instance;
    private readonly UserViewHistoryService _userViewHistoryService = UserViewHistoryService.Instance;
    private string? _currentThreadId;
    private string? _currentForumId;
    private string? _boardName;
    private string _threadOwnerUserId = string.Empty;
    private bool _threadContentLoadedSuccessfully;
    private int _currentPage = 1;
    private int? _selectedStandFilter;
    private bool _hasStandFilter;
    private RatingFormData? _currentRatingFormData = null;  //  新增：当前评分表单数据（存储 formhash）

    [ObservableProperty]
    private string threadTitle = "Thread";

    [ObservableProperty]
    private string threadId = string.Empty;

    [ObservableProperty]
    private string author = string.Empty;

    [ObservableProperty]
    private string userLevel = string.Empty;

    [ObservableProperty]
    private bool isAuthorOnline;

    private ImageSource? _authorAvatarSource;

    public ImageSource? AuthorAvatarSource
    {
        get => _authorAvatarSource;
        private set => SetProperty(ref _authorAvatarSource, value);
    }

    [ObservableProperty]
    private string content = string.Empty;

    [ObservableProperty]
    private DateTime postTime = DateTime.MinValue;

    [ObservableProperty]
    private string otherIfm = string.Empty;

    [ObservableProperty]
    private string replyRewardText = string.Empty;

    [ObservableProperty]
    private bool hasReward;

    [ObservableProperty]
    private string rewardAmount = string.Empty;

    [ObservableProperty]
    private bool isRewardResolved;

    [ObservableProperty]
    private string threadID = string.Empty;

    [ObservableProperty]
    private int replies = 0;

    [ObservableProperty]
    private bool isLoading = false;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    [ObservableProperty]
    private bool hasContent = false;

    [ObservableProperty]
    private bool isAuthorBlocked;

    public bool CanBlockAuthor => !IsAuthorBlocked &&
        !string.IsNullOrWhiteSpace(ThreadAuthorInfo?.UserId) &&
        !string.Equals(ThreadAuthorInfo.UserId, UserCredentialsService.Instance.UserId, StringComparison.Ordinal);

    public bool CanReportAuthor => CanBlockAuthor;

    [RelayCommand]
    private static async Task OpenUserProfileAsync(string? userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            Debug.WriteLine("无法打开用户资料：头像对应的用户 ID 为空");
            return;
        }

        var targetUserId = userId.Trim();
        var currentUserId = UserCredentialsService.Instance.UserId?.Trim();

        if (!string.IsNullOrWhiteSpace(currentUserId) &&
            string.Equals(targetUserId, currentUserId, StringComparison.Ordinal))
        {
            await Shell.Current.GoToAsync("myprofile");
            return;
        }

        await Shell.Current.GoToAsync($"userprofile?userid={Uri.EscapeDataString(targetUserId)}");
    }

    [ObservableProperty]
    private bool canGoToPreviousPage = false;

    [ObservableProperty]
    private bool canGoToNextPage = false;

    [ObservableProperty]
    private int currentPage = 1;

    [ObservableProperty]
    private int totalPage = 1;

    private string _selectedStandFilterLabel = "全部";
    public string SelectedStandFilterLabel
    {
        get => _selectedStandFilterLabel;
        private set => SetProperty(ref _selectedStandFilterLabel, value);
    }

    public bool HasStandFilter
    {
        get => _hasStandFilter;
        private set => SetProperty(ref _hasStandFilter, value);
    }

    public int? SelectedStandFilter
    {
        get => _selectedStandFilter;
        private set => SetProperty(ref _selectedStandFilter, value);
    }

    [ObservableProperty]
    private List<ContentElement> contentElements = new();

    public string GetSelectableContentText()
    {
        if (ContentElements.Count == 0)
            return Content ?? string.Empty;

        var parts = new List<string>();
        AppendSelectableText(ContentElements, parts);
        return string.Concat(parts).Trim();
    }

    private static void AppendSelectableText(IEnumerable<ContentElement>? elements, List<string> parts)
    {
        if (elements == null)
            return;

        foreach (var element in elements)
        {
            switch (element.Type)
            {
                case ContentElementType.Text:
                case ContentElementType.Bold:
                case ContentElementType.Italic:
                case ContentElementType.Code:
                case ContentElementType.Quote:
                    if (!string.IsNullOrEmpty(element.Text))
                        parts.Add(element.Text);
                    break;
                case ContentElementType.Link:
                    if (!string.IsNullOrEmpty(element.Title ?? element.Text))
                        parts.Add(element.Title ?? element.Text!);
                    break;
                case ContentElementType.Attachment:
                    if (!string.IsNullOrEmpty(element.FileName))
                        parts.Add(element.FileName);
                    break;
                case ContentElementType.Table:
                case ContentElementType.TableRow:
                case ContentElementType.TableCell:
                    AppendSelectableText(element.Children, parts);
                    parts.Add("\n");
                    break;
                case ContentElementType.LineBreak:
                    parts.Add("\n");
                    break;
                case ContentElementType.Separator:
                    parts.Add("\n---\n");
                    break;
            }
        }
    }

    [ObservableProperty]
    private string currentThreadUrl = string.Empty;  //  新增：当前帖子URL（用于下载Referer）

    [ObservableProperty]
    private string? editStatus = null;  //  新增：编辑状态 - 格式：本帖最后由 用户 于 日期 编辑

    [ObservableProperty]
    private string? moderationInfo = null;  //  新增：审核信息 - 格式：本主题由 审核员 于 日期 审核通过

    [ObservableProperty]
    private PollInfo? poll;

    [ObservableProperty]
    private bool hasPoll;

    [ObservableProperty]
    private bool isSubmittingPoll;

    [ObservableProperty]
    private DebateInfo? debate;

    [ObservableProperty]
    private bool hasDebate;

    [ObservableProperty]
    private bool isSubmittingDebateVote;

    [ObservableProperty]
    private ObservableCollection<CommentInfo> comments = new();  //  新增：评论列表

    [ObservableProperty]
    private bool hasComments = false;  //  新增：是否有评论（用于控制UI可见性）

    [ObservableProperty]
    private RatingSummary? ratingSummaryData = null;  //  新增：评分汇总（改名以避免与RatingSummary类冲突）

    [ObservableProperty]
    private bool hasRatings = false;  //  新增：是否有评分（用于控制UI可见性）

    [ObservableProperty]
    private bool areCommentsExpanded = true;  //  新增：点评是否展开

    [ObservableProperty]
    private bool areRatingsExpanded = true;  //  新增：评分是否展开

    [ObservableProperty]
    private ObservableCollection<ReplyInfo> replyList = new();  //  新增：回帖列表

    [ObservableProperty]
    private bool hasReplies = false;  //  新增：是否有回帖（用于控制UI可见性）

    [ObservableProperty]
    private bool areRepliesExpanded = true;  //  新增：回帖是否展开

    [ObservableProperty]
    private bool canEditOp = false;  //  ✅ 新增：是否可以编辑楼主发帖

    [ObservableProperty]
    private bool canReplyThread = false;

    [ObservableProperty]
    private bool ratingFormVisible = false;  //  新增：评分表单是否显示

    [ObservableProperty]
    private ReplyInfo? selectedReply = null;  //  新增：当前选中的回帖（用于评分）

    [ObservableProperty]
    private int ratingScore = 3;  //  新增：评分分数（1-6），默认中间值

    [ObservableProperty]
    private string ratingScoreText = "3"; // 新增：用于在 UI 上绑定输入框的分数文本

    [ObservableProperty]
    private string ratingReason = string.Empty;  //  新增：评分理由（可选）

    [ObservableProperty]
    private bool isSubmittingRating = false;  //  新增：是否正在提交评分

    [ObservableProperty]
    private int minScore = 0;  //  新增：最小评分

    [ObservableProperty]
    private int maxScore = 6;  //  新增：最大评分

    [ObservableProperty]
    private int dailyRemaining = 0;  //  新增：今日剩余评分次数

    /// <summary>
    /// ✅ 新增：楼主信息（用于评分）
    /// </summary>
    [ObservableProperty]
    private ReplyInfo? threadAuthorInfo = null;  //  新增：楼主信息（作为一个特殊的ReplyInfo对象）

    // ========== 新增：点评（评论）相关属性 ==========
    [ObservableProperty]
    private bool commentFormVisible = false;  //  点评表单是否显示

    [ObservableProperty]
    private ReplyInfo? selectedCommentTarget = null;  //  当前要点评的回帖

    [ObservableProperty]
    private string commentText = string.Empty;  //  点评文本

    [ObservableProperty]
    private bool isSubmittingComment = false;  //  是否正在提交点评

    [ObservableProperty]
    private string commentFormHash = string.Empty;  //  点评表单的formhash（从页面获取）

    // 短提示面板内容和可见性（供页面显示/动画使用）
    [ObservableProperty]
    private string transientMessageText = string.Empty;

    [ObservableProperty]
    private bool transientMessageVisible = false;

    public string ForumId => _currentForumId ?? string.Empty;

    public string RatingRangeDisplay => $"可评分范围：{MinScore+1} - {MaxScore}";

    public ThreadContentViewModel()
    {
        _apiService = new ApiService();
        _navigationService = new NavigationService();
        _alertService = new AlertService();  //  新增：初始化弹窗服务
    }

    [RelayCommand]
    public async Task Favorite()
    {
        try
        {
            // 验证登录
            var loggedIn = await _apiService.IsLoggedInAsync();
            if (!loggedIn)
            {
                // 导航到登录页
                await _navigationService.NavigateToAsync("login");
                return;
            }

            // 确保有 formhash（若没有则尝试从线程页面获取）
            var formhash = _currentRatingFormData?.FormHash ?? string.Empty;
            if (string.IsNullOrEmpty(formhash))
            {
                try
                {
                    var fetched = await _apiService.GetFormHashFromThreadAsync(CurrentThreadUrl + "&inajax=1");
                    if (!string.IsNullOrEmpty(fetched))
                    {
                        formhash = fetched;
                        if (_currentRatingFormData == null) _currentRatingFormData = new RatingFormData { FormHash = fetched };
                        else _currentRatingFormData.FormHash = fetched;
                    }
                }
                catch { }
            }
            var tid = _currentThreadId ?? ThreadID;
            var url = $"https://bbs.pcbeta.com/home.php?mod=spacecp&ac=favorite&type=thread&id={Uri.EscapeDataString(tid)}&formhash={Uri.EscapeDataString(formhash)}&inajax=1";

            var response = await HttpClientManager.Instance.GetAsync(url);
            var content = await response.Content.ReadAsStringAsync();

            // 解析返回内容，检查是否包含 信息收藏成功 标识
            string message = "收藏失败";
            if (content.Contains("信息收藏成功") || content.Contains("succeedhandle_"))
            {
                message = "收藏成功";
            }
            else
            {
                // 尝试从CDATA中提取更详细错误信息
                var start = content.IndexOf("CDATA[");
                if (start >= 0)
                {
                    var end = content.IndexOf("]]", start);
                    if (end > start)
                    {
                        var cdata = content.Substring(start + 6, end - start - 6);
                        // 移除HTML标签
                        var plain = System.Text.RegularExpressions.Regex.Replace(cdata, "<.*?>", "");
                        plain = System.Net.WebUtility.HtmlDecode(plain).Trim();
                        if (!string.IsNullOrEmpty(plain)) message = plain;
                    }
                }
            }

            // 在 VM 中设置提示文本并控制可见性，UI 层负责动画
            TransientMessageText = message;
            // Show
            TransientMessageVisible = true;

            // 保持 4 秒后隐藏
            await Task.Delay(4000);
            TransientMessageVisible = false;

        }
        catch (Exception ex)
        {
            Debug.WriteLine($"收藏出错: {ex.Message}");
        }
    }

    /// <summary>
    /// Initializes the view model with thread ID
    /// </summary>
    public async Task InitializeAsync(string threadId, string threadTitle, string? forumId = null, string? boardName = null, int pageNum = 1)
    {
        HasStandFilter = false;
        _selectedStandFilter = null;
        _currentThreadId = threadId;
        _currentForumId = forumId;
        ThreadId = threadId;
        ThreadTitle = threadTitle;
        _boardName = boardName;
        _currentPage = pageNum;
        CurrentPage = pageNum;

        //  新增：构建当前页面的完整URL（用于下载Referer）
        CurrentThreadUrl = BuildThreadUrl(threadId, pageNum, _selectedStandFilter);
        Debug.WriteLine($"📄 当前页面URL: {CurrentThreadUrl}");
        Debug.WriteLine($"📄 Forum ID: {ForumId}");

        // 非首页响应只包含回帖列表，首次进入非首页时先单独加载第 1 页的楼主正文。
        if (pageNum > 1)
        {
            if (!await LoadAuthorContentAsync())
                return;
        }

        _threadContentLoadedSuccessfully = false;
        await LoadThreadContentAsync();

        if (_threadContentLoadedSuccessfully)
            await SaveViewHistoryAsync();
    }

    private async Task SaveViewHistoryAsync()
    {
        if (string.IsNullOrWhiteSpace(_currentThreadId) ||
            string.IsNullOrWhiteSpace(UserCredentialsService.Instance.UserId))
            return;

        try
        {
            await _userViewHistoryService.SaveAsync(
                ThreadTitle,
                Author,
                _threadOwnerUserId,
                CurrentThreadUrl.Split('&')[0],
                _currentThreadId,
                _boardName ?? _currentForumId ?? string.Empty,
                PostTime);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 保存帖子浏览记录失败: {ex.Message}");
        }
    }

    private static DateTime ParseThreadPostTime(string? postTime)
    {
        var value = (postTime ?? string.Empty)
            .Replace("发表于", string.Empty, StringComparison.Ordinal)
            .Trim();

        return DateTime.TryParse(value, out var result)
            ? result
            : DateTime.Now;
    }

    [RelayCommand]
    public async Task BlockUserAsync(string? userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            await _alertService.DisplayAlertAsync("无法屏蔽", "未获取到该用户UID。", "确定");
            return;
        }

        if (IsCurrentUser(userId))
            return;

        var userName = Author;
        if (userId != ThreadAuthorInfo?.UserId)
        {
            var reply = ReplyList.FirstOrDefault(x => x.UserId == userId);
            userName = reply?.Username ?? userName;
        }

        var page = Application.Current?.MainPage;
        if (page == null)
            return;
        var remark = await page.DisplayPromptAsync(
            "屏蔽用户", $"确定屏蔽用户“{userName}”（UID: {userId}）吗？\n请输入备注（可选）：", "确认屏蔽", "取消", "备注");
        if (remark == null)
            return;

        var result = await _userBlockService.AddAsync(userId, userName, CurrentThreadUrl, remark);
        if (!result.Success)
        {
            await _alertService.DisplayAlertAsync("屏蔽失败", result.Error, "确定");
            return;
        }

        await _alertService.DisplayAlertAsync("屏蔽成功", $"已屏蔽 {userName}（UID: {userId}）。", "确定");
        await RefreshAsync();
    }

    [RelayCommand]
    public async Task ReportReplyAsync(ReplyInfo? reply)
    {
        if (reply == null || string.IsNullOrWhiteSpace(reply.UserId) || IsCurrentUser(reply.UserId))
            return;

        await ShowReportPopupAsync(reply.Username, reply.UserId, GetPostId(reply), reply.FloorNumber);
    }

    [RelayCommand]
    public async Task ReportAuthorAsync()
    {
        if (ThreadAuthorInfo == null || !CanReportAuthor)
            return;

        await ShowReportPopupAsync(Author, ThreadAuthorInfo.UserId, GetPostId(ThreadAuthorInfo), "楼主");
    }

    private async Task ShowReportPopupAsync(string userName, string userId, string postId, string floorNumber)
    {
        var page = Shell.Current?.CurrentPage;
        if (page == null)
            return;

        var popup = new ReportPopup(userName, userId, postId, floorNumber,
            reason => SubmitReportAsync(userName, userId, postId, reason));
        await page.ShowPopupAsync(popup);
    }

    private async Task SubmitReportAsync(string userName, string userId, string postId, string reason)
    {
        try
        {
            var formHash = _currentRatingFormData?.FormHash;
            if (string.IsNullOrWhiteSpace(formHash))
                formHash = await _apiService.GetFormHashFromThreadAsync(CurrentThreadUrl + "&inajax=1");

            if (string.IsNullOrWhiteSpace(formHash))
            {
                await _alertService.DisplayAlertAsync("举报失败", "未获取到 formhash。", "确定");
                return;
            }

            var postIdValue = postId.StartsWith("post_", StringComparison.OrdinalIgnoreCase)
                ? postId[5..]
                : postId;
            var values = new Dictionary<string, string>
            {
                ["report_select"] = "其他",
                ["message"] = reason,
                ["referer"] = CurrentThreadUrl,
                ["reportsubmit"] = "true",
                ["rtype"] = "post",
                ["rid"] = postIdValue,
                ["fid"] = ForumId,
                ["url"] = string.Empty,
                ["inajax"] = "1",
                ["handlekey"] = $"miscreport{postIdValue}",
                ["formhash"] = formHash
            };

            using var requestContent = new FormUrlEncodedContent(values);
            var response = await HttpClientManager.Instance.PostAsync(
                "https://bbs.pcbeta.com/misc.php?mod=report&inajax=1", requestContent);
            var responseText = await response.Content.ReadAsStringAsync();
            await _alertService.DisplayAlertAsync("举报结果", ParseReportResult(responseText), "确定");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"举报失败: {ex.Message}");
            await _alertService.DisplayAlertAsync("举报失败", ex.Message, "确定");
        }
    }

    private static string ParseReportResult(string response)
    {
        var match = System.Text.RegularExpressions.Regex.Match(
            response,
            "errorhandle_[^\\(]+\\(\\s*['\"](?<message>.*?)['\"]\\s*,",
            System.Text.RegularExpressions.RegexOptions.Singleline);
        return match.Success
            ? System.Net.WebUtility.HtmlDecode(match.Groups["message"].Value).Trim()
            : "举报请求已提交。";
    }

    private bool IsCurrentUser(string userId) =>
        !string.IsNullOrWhiteSpace(UserCredentialsService.Instance.UserId) &&
        string.Equals(UserCredentialsService.Instance.UserId.Trim(), userId.Trim(), StringComparison.Ordinal);

    private static string GetPostId(ReplyInfo reply) =>
        !string.IsNullOrWhiteSpace(reply.ReplyId) ? reply.ReplyId : reply.Id;

    [RelayCommand]
    public async Task OpenReplyActionsAsync(ReplyInfo? reply)
    {
        if (reply == null || string.IsNullOrWhiteSpace(reply.UserId))
            return;

        var actions = new List<string>();
        if (!IsCurrentUser(reply.UserId))
        {
            actions.Add("屏蔽用户");
            actions.Add("举报");
        }

        if (actions.Count == 0)
            return;

        var action = await _alertService.DisplayActionSheetAsync(
            $"楼层 {reply.FloorNumber} 操作",
            "取消",
            actions.ToArray());

        if (action == "屏蔽用户")
            await BlockUserAsync(reply.UserId);
        else if (action == "举报")
            await ReportReplyAsync(reply);
    }

    public bool IsUserBlocked(string? userId, ISet<string> blockedIds) =>
        !string.IsNullOrWhiteSpace(userId) && blockedIds.Contains(userId);

    private static List<CommentInfo> FilterCommentsForDisplay(
        IEnumerable<CommentInfo>? comments,
        ISet<string> blockedIds)
    {
        if (comments == null)
            return new List<CommentInfo>();

        return comments.Select(comment => IsBlockedComment(comment, blockedIds)
            ? new CommentInfo
            {
                CommentId = comment.CommentId,
                Username = "该用户已被你屏蔽",
                UserId = string.Empty,
                CommentText = string.Empty,
                Timestamp = string.Empty
            }
            : comment).ToList();
    }

    private static bool IsBlockedComment(CommentInfo comment, ISet<string> blockedIds) =>
        !string.IsNullOrWhiteSpace(comment.UserId) && blockedIds.Contains(comment.UserId);

    private static RatingSummary? FilterRatingSummary(
        RatingSummary? ratingSummary,
        ISet<string> blockedIds)
    {
        if (ratingSummary == null)
            return null;

        var originalDetails = ratingSummary.RatingDetails ?? new List<RatingInfo>();
        var visibleDetails = originalDetails
            .Where(rating => !string.IsNullOrWhiteSpace(rating.UserId) && !blockedIds.Contains(rating.UserId)
                || string.IsNullOrWhiteSpace(rating.UserId))
            .ToList();
        var blockedDetailCount = originalDetails.Count - visibleDetails.Count;

        return new RatingSummary
        {
            TotalRatingCount = Math.Max(0, ratingSummary.TotalRatingCount - blockedDetailCount),
            ViewAllRatingsUrl = ratingSummary.ViewAllRatingsUrl,
            SummaryText = ratingSummary.SummaryText,
            RatingDetails = visibleDetails
        };
    }

    private async Task EnrichRatingsAsync(Models.ThreadContent threadContent)
    {
        var ratingTasks = new List<Task<(RatingSummary? Summary, RatingSummary? Original)>>();

        if (threadContent.RatingSummary != null && !string.IsNullOrWhiteSpace(threadContent.AuthorPostId))
        {
            ratingTasks.Add(LoadFullRatingsAsync(
                threadContent.RatingSummary,
                threadContent.AuthorPostId));
        }

        if (threadContent.ReplyList != null)
        {
            foreach (var reply in threadContent.ReplyList)
            {
                if (reply.RatingSummary == null || string.IsNullOrWhiteSpace(reply.ReplyId))
                    continue;

                ratingTasks.Add(LoadFullRatingsAsync(reply.RatingSummary, reply.ReplyId));
            }
        }

        await Task.WhenAll(ratingTasks);

        foreach (var task in ratingTasks)
        {
            var result = await task;
            if (result.Summary == null)
                continue;

            if (ReferenceEquals(threadContent.RatingSummary, result.Original))
            {
                threadContent.RatingSummary = result.Summary;
                continue;
            }

            var reply = threadContent.ReplyList?.FirstOrDefault(item =>
                ReferenceEquals(item.RatingSummary, result.Original));
            if (reply != null)
                reply.RatingSummary = result.Summary;
        }
    }

    private async Task<(RatingSummary? Summary, RatingSummary? Original)> LoadFullRatingsAsync(
        RatingSummary original,
        string postId)
    {
        var summary = await _apiService.GetAllRatingsAsync(
            original.ViewAllRatingsUrl,
            _currentThreadId ?? string.Empty,
            postId);

        if (summary == null)
            return (null, original);

        if (!string.IsNullOrWhiteSpace(summary.SummaryText))
            original.SummaryText = summary.SummaryText;

        if (summary.RatingDetails != null && original.RatingDetails != null)
        {
            var matchedOriginalRatings = new HashSet<RatingInfo>();

            foreach (var rating in summary.RatingDetails)
            {
                if (string.IsNullOrWhiteSpace(rating.UserId))
                    continue;

                var originalRating = original.RatingDetails.FirstOrDefault(item =>
                    !matchedOriginalRatings.Contains(item) &&
                    string.Equals(item.UserId, rating.UserId, StringComparison.Ordinal) &&
                    string.Equals(item.RatingContent, rating.RatingContent, StringComparison.Ordinal));

                originalRating ??= original.RatingDetails.FirstOrDefault(item =>
                    !matchedOriginalRatings.Contains(item) &&
                    string.Equals(item.UserId, rating.UserId, StringComparison.Ordinal));

                if (originalRating == null || string.IsNullOrWhiteSpace(rating.RatingTime))
                    continue;

                originalRating.RatingTime = rating.RatingTime;
                matchedOriginalRatings.Add(originalRating);
            }
        }

        return (original, original);
    }

    public async Task<bool> LoadAuthorContentAsync()
    {
        if (string.IsNullOrEmpty(_currentThreadId))
            return true;

        try
        {
            Debug.WriteLine($"🔄 单独刷新楼主内容: tid={_currentThreadId}");
            var threadContent = await _apiService.GetThreadContentAsync(_currentThreadId, 1);
            if (await HandleThreadAlertAsync(threadContent))
                return false;

            if (threadContent == null)
                return true;

            await EnrichRatingsAsync(threadContent);

            ThreadTitle = threadContent.Title ?? ThreadTitle;
            _currentForumId = threadContent.ForumId ?? _currentForumId;
            _threadOwnerUserId = threadContent.AuthorId ?? string.Empty;
            Author = threadContent.Author ?? "Unknown";
            UserLevel = threadContent.UserLevel.Split(",")[0];
            IsAuthorOnline = threadContent.IsAuthorOnline;
            AuthorAvatarSource = await LoadAvatarSourceAsync(threadContent.AuthorAvatarUrl);
            Content = string.IsNullOrEmpty(threadContent.PlainTextContent)
                ? threadContent.RawHtmlContent
                : threadContent.PlainTextContent;
            PostTime = ParseThreadPostTime(threadContent.PostTime);
            OtherIfm = threadContent.OtherIfm;
            Replies = threadContent.Replies;
            ThreadID = _currentThreadId;
            ReplyRewardText = threadContent.ReplyRewardText;
            HasReward = threadContent.HasReward;
            RewardAmount = threadContent.RewardAmount;
            IsRewardResolved = threadContent.IsRewardResolved;
            EditStatus = threadContent.EditStatus;
            ModerationInfo = threadContent.ModerationInfo;
            Poll = threadContent.Poll;
            HasPoll = Poll != null;
            await LoadPollImagesAsync(Poll);
            await PrepareDebateAvatarsAsync(threadContent.Debate);
            Debate = threadContent.Debate;
            HasDebate = Debate != null;
            CanEditOp = threadContent.CanEditOp;
            var authorBlockedIds = await _userBlockService.GetEnabledBlockedUserIdsAsync();
            RatingSummaryData = FilterRatingSummary(threadContent.RatingSummary, authorBlockedIds);
            if (RatingSummaryData?.RatingDetails != null)
                await PrepareRatingAvatarsAsync(RatingSummaryData.RatingDetails);
            HasRatings = RatingSummaryData != null &&
                (RatingSummaryData.TotalRatingCount > 0 || RatingSummaryData.RatingDetails.Count > 0);
            ContentElements = threadContent.ContentElements ?? new List<ContentElement>();
                    if (IsAuthorBlocked)
                    {
                        ContentElements = new List<ContentElement>();
                        Content = "楼主已被你屏蔽，帖子正文不加载，若要取消屏蔽，请在屏蔽管理页面进行操作。";
                    }
            HasContent = ContentElements.Count > 0;

            Debug.WriteLine($"✅ 楼主内容刷新完成，富文本元素数: {ContentElements.Count}");
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 单独刷新楼主内容失败: {ex.Message}");
            return true;
        }
    }

    /// <summary>
    /// 加载当前线程的内容
    /// </summary>
    [RelayCommand]
    public async Task LoadThreadContentAsync()
    {
        if (string.IsNullOrEmpty(_currentThreadId))
        {
            ErrorMessage = "错误：没有帖子ID";
            return;
        }

        IsLoading = true;
        ErrorMessage = string.Empty;

        try
        {
            var threadContent = await _apiService.GetThreadContentAsync(_currentThreadId, _currentPage, _selectedStandFilter);

            if (ContainsStandFilter(_apiService.LastPageContent))
            {
                HasStandFilter = true;
                if (_currentPage == 1 && TryGetSelectedStand(_apiService.LastPageContent, out var selectedStand))
                {
                    _selectedStandFilter = selectedStand;
                    SelectedStandFilter = selectedStand;
                    SelectedStandFilterLabel = selectedStand switch
                    {
                        1 => "正方",
                        2 => "反方",
                        0 => "中立",
                        _ => "全部"
                    };
                }
            }

            if (await HandleThreadAlertAsync(threadContent))
                return;

            if (threadContent != null)
            {
                _threadContentLoadedSuccessfully = true;
                ThreadTitle = threadContent.Title ?? ThreadTitle;
                _currentForumId = threadContent.ForumId ?? _currentForumId;
                if (!string.IsNullOrWhiteSpace(threadContent.AuthorId))
                    _threadOwnerUserId = threadContent.AuthorId;
                await EnrichRatingsAsync(threadContent);
                //只有在第一页才设置楼主信息和帖子内容等等，后续页只更新回帖列表和分页信息
                var blockedIds = await _userBlockService.GetEnabledBlockedUserIdsAsync();
                if (_currentPage == 1)
                {
                    Author = threadContent.Author ?? "Unknown";
                    UserLevel = threadContent.UserLevel.Split(",")[0]; ;
                    IsAuthorOnline = threadContent.IsAuthorOnline;
                    AuthorAvatarSource = await LoadAvatarSourceAsync(threadContent.AuthorAvatarUrl);
                    IsAuthorBlocked = IsUserBlocked(threadContent.AuthorId, blockedIds);
                    OnPropertyChanged(nameof(CanBlockAuthor));
                    OnPropertyChanged(nameof(CanReportAuthor));
                    // 使用纯文本版本显示（可以后续改为使用富文本元素列表）
                    Content = string.IsNullOrEmpty(threadContent.PlainTextContent)
                        ? threadContent.RawHtmlContent
                        : threadContent.PlainTextContent;
                    ContentElements = threadContent.ContentElements ?? new List<ContentElement>();
                    if (IsAuthorBlocked)
                    {
                        ContentElements = new List<ContentElement>();
                        Content = "楼主已被你屏蔽，帖子正文不加载，若要取消屏蔽，请在屏蔽管理页面进行操作。";
                    }
                    HasContent = ContentElements.Count > 0;

                    PostTime = ParseThreadPostTime(threadContent.PostTime);
                    OtherIfm = threadContent.OtherIfm;
                    Replies = threadContent.Replies;
                    ThreadID = _currentThreadId;
                    ReplyRewardText = threadContent.ReplyRewardText;
                    HasReward = threadContent.HasReward;
                    RewardAmount = threadContent.RewardAmount;
                    IsRewardResolved = threadContent.IsRewardResolved;

                    //  新增：赋值编辑状态和审核信息
                    EditStatus = threadContent.EditStatus;
                    ModerationInfo = threadContent.ModerationInfo;
                    Poll = threadContent.Poll;
                    HasPoll = Poll != null;
                    await LoadPollImagesAsync(Poll);
                    await PrepareDebateAvatarsAsync(threadContent.Debate);
                    Debate = threadContent.Debate;
                    HasDebate = Debate != null;

                    //  ✅ 新增：赋值编辑楼主发帖的权限和URL
                    CanEditOp = threadContent.CanEditOp;
                    CanReplyThread = threadContent.CanReplyThread;
                    Debug.WriteLine($" ViewModel 已设置 CanEditOp={CanEditOp}, EditOpUrl={threadContent.EditOpUrl?.Substring(0, Math.Min(50, threadContent.EditOpUrl?.Length ?? 0)) ?? "null"}");
                    if (!string.IsNullOrEmpty(EditStatus))
                    {
                        Debug.WriteLine($" ViewModel 已设置 EditStatus: {EditStatus}");
                    }

                    if (!string.IsNullOrEmpty(ModerationInfo))
                    {
                        Debug.WriteLine($" ViewModel 已设置 ModerationInfo: {ModerationInfo}");
                    }

                    //  新增：处理楼主帖子的点评
                    var visibleComments = IsAuthorBlocked
                        ? null
                        : FilterCommentsForDisplay(threadContent.Comments, blockedIds);
                    await PrepareCommentAvatarsAsync(visibleComments);
                    Comments.Clear();
                    HasComments = false;
                    if (visibleComments != null && visibleComments.Count > 0)
                    {
                        foreach (var comment in visibleComments)
                        {
                            Comments.Add(comment);
                        }
                        HasComments = true;
                        Debug.WriteLine($" ViewModel 已加载 {Comments.Count} 条评论");
                    }


                    //  新增：为楼主创建一个虚拟的 ReplyInfo 对象（用于评分）
                    ThreadAuthorInfo = new ReplyInfo
                    {
                        Id = !string.IsNullOrEmpty(threadContent.AuthorPostId)
                            ? $"post_{threadContent.AuthorPostId}"
                            : "post_1",  //  使用提取的post ID，如果为空则回退到post_1
                        Username = Author,
                        UserId = threadContent.AuthorId,
                        UserLevel = threadContent.UserLevel.Split(",")[0],
                        FloorNumber = "1楼",
                        PostTime = PostTime,
                        RatingUrl = threadContent.RatingUrl,
                        CanRate = !string.IsNullOrEmpty(threadContent.RatingUrl)
                    };
                    OnPropertyChanged(nameof(CanBlockAuthor));
                    OnPropertyChanged(nameof(CanReportAuthor));
                    // Ensure ReplyId is set (SubmitRatingAsync checks ReplyId). Keep it consistent with Id.
                    ThreadAuthorInfo.ReplyId = ThreadAuthorInfo.Id;
                    Debug.WriteLine($"✅ 为楼主创建 ReplyInfo: Id={ThreadAuthorInfo.Id}, Username={ThreadAuthorInfo.Username}, CanRate={ThreadAuthorInfo.CanRate}");


                    // 处理楼主帖子的评分，移除当前用户已屏蔽的评分者
                    RatingSummaryData = FilterRatingSummary(threadContent.RatingSummary, blockedIds);
                    if (RatingSummaryData?.RatingDetails != null)
                    {
                        await PrepareRatingAvatarsAsync(RatingSummaryData.RatingDetails);
                    }
                    HasRatings = RatingSummaryData != null && (RatingSummaryData.TotalRatingCount > 0 || RatingSummaryData.RatingDetails.Count > 0);
                    if (HasRatings)
                    {
                        Debug.WriteLine($" ViewModel 已加载评分汇总: 总数={RatingSummaryData?.TotalRatingCount ?? 0}, 详情数={RatingSummaryData?.RatingDetails.Count ?? 0}");
                    }

                }
                else
                {
                    Debate = null;
                    HasDebate = false;
                }

                // 处理回帖中的点评和评分
                if (threadContent.ReplyList != null)
                {
                    foreach (var reply in threadContent.ReplyList)
                    {
                        reply.IsBlocked = IsUserBlocked(reply.UserId, blockedIds);
                        if (reply.Comments != null)
                            reply.Comments = FilterCommentsForDisplay(reply.Comments, blockedIds);
                        reply.RatingSummary = FilterRatingSummary(reply.RatingSummary, blockedIds);
                    }
                }

                await PrepareReplyAvatarsAsync(threadContent.ReplyList?.Where(x => !x.IsBlocked));
                ReplyList.Clear();
                HasReplies = false;
                if (threadContent.ReplyList != null && threadContent.ReplyList.Count > 0)
                {
                    foreach (var reply in threadContent.ReplyList)
                    {
                        ReplyList.Add(reply);
                    }
                    HasReplies = true;
                    Debug.WriteLine($" ViewModel 已加载 {ReplyList.Count} 条回帖");
                }

                // 日志输出 - 用于调试
                Debug.WriteLine($" 加载帖子内容成功");
                Debug.WriteLine($"   - 标题: {ThreadTitle}");
                Debug.WriteLine($"   - 作者: {Author}");
                Debug.WriteLine($"   - 富文本元素数: {threadContent.ContentElements.Count}");
                Debug.WriteLine($"   - 评论数: {Comments.Count}");
                Debug.WriteLine($"   - 评分数: {RatingSummaryData?.TotalRatingCount ?? 0}");
                Debug.WriteLine($"   - 回帖数: {ReplyList.Count}");
                Debug.WriteLine($"   - 内容长度: {Content?.Length ?? 0} 字符");
                Debug.WriteLine($"   - 分页信息: 当前第 {threadContent.CurrentPage} 页，共 {threadContent.TotalPages} 页");

                // 更新分页按钮 - 基于实际的分页数据，而不是 Replies 字段
                CanGoToPreviousPage = _currentPage > 1;
                CanGoToNextPage = _currentPage < threadContent.TotalPages;
                TotalPage= threadContent.TotalPages;

                Debug.WriteLine($"📖 分页按钮状态: 上一页={CanGoToPreviousPage}, 下一页={CanGoToNextPage}");
            }
            else
            {
                ErrorMessage = "加载帖子内容失败";
                HasContent = false;
            }
        }

        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 加载线程内容错误: {ex.Message}");
            ErrorMessage = $"加载失败: {ex.Message}";
            HasContent = false;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task<bool> HandleThreadAlertAsync(Models.ThreadContent? threadContent)
    {
        string alertMessage;
        if (string.Equals(threadContent?.Id, "ERROR", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(threadContent.Title))
        {
            alertMessage = threadContent.Title;
        }
        else if (!ApiService.TryExtractAlertMessage(_apiService.LastPageContent, out alertMessage))
        {
            return false;
        }

        Debug.WriteLine($"⚠️ 帖子页面返回提示信息: {alertMessage}");
        await _alertService.DisplayAlertAsync("帖子提示", alertMessage, "确定");
        await _navigationService.NavigateToAsyncClearStack("mainthread");
        return true;
    }

    private static async Task LoadPollImagesAsync(PollInfo? poll)
    {
        if (poll?.Options == null)
            return;

        foreach (var option in poll.Options)
        {
            if (string.IsNullOrWhiteSpace(option.ImageUrl))
                continue;

            option.ImageSource = await ImageDataLoader.LoadAsync(option.ImageUrl);
        }
    }

    public async Task LoadThreadPageAsync(int page)
    {
        if (page <= 0 || string.IsNullOrWhiteSpace(_currentThreadId))
        {
            return;
        }

        _currentPage = page;
        CurrentPage = page;
        CurrentThreadUrl = BuildThreadUrl(_currentThreadId, page, _selectedStandFilter);
        await LoadThreadContentAsync();
    }

    [RelayCommand]
    private async Task SelectStandFilterAsync(string? standValue)
    {
        int? stand = null;
        if (!string.IsNullOrEmpty(standValue) &&
            int.TryParse(standValue, out var parsedStand) && parsedStand is >= 0 and <= 2)
        {
            stand = parsedStand;
        }

        if (_selectedStandFilter == stand)
            return;

        _selectedStandFilter = stand;
        SelectedStandFilter = stand;
        SelectedStandFilterLabel = stand switch
        {
            1 => "正方",
            2 => "反方",
            0 => "中立",
            _ => "全部"
        };
        _currentPage = 1;
        CurrentPage = 1;
        if (!string.IsNullOrWhiteSpace(_currentThreadId))
        {
            CurrentThreadUrl = BuildThreadUrl(_currentThreadId, 1, stand);
            await LoadThreadContentAsync();
        }
    }

    private static bool ContainsStandFilter(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return false;

        var decodedHtml = System.Net.WebUtility.HtmlDecode(html);
        return System.Text.RegularExpressions.Regex.IsMatch(
            decodedHtml,
            @"<ul\b(?=[^>]*\bclass\s*=\s*['""][^'""]*\bttp\b)[^>]*>[\s\S]*?按立场筛选[\s\S]*?stand\s*=\s*[012]",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    private static bool TryGetSelectedStand(string? html, out int? stand)
    {
        stand = null;
        if (string.IsNullOrWhiteSpace(html))
            return false;

        var decodedHtml = System.Net.WebUtility.HtmlDecode(html);
        var match = System.Text.RegularExpressions.Regex.Match(
            decodedHtml,
            @"<li\b[^>]*\bclass\s*=\s*['""][^'""]*\bxw1\b[^'""]*\ba\b[^'""]*['""][^>]*>\s*<a\b[^>]*\bstand\s*=\s*(?<stand>[012])",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
        if (!match.Success)
            return false;

        stand = int.Parse(match.Groups["stand"].Value, System.Globalization.CultureInfo.InvariantCulture);
        return true;
    }

    private static string BuildThreadUrl(string threadId, int page, int? stand)
    {
        var url = $"https://bbs.pcbeta.com/forum.php?mod=viewthread&tid={threadId}";
        if (page > 1)
            url += $"&page={page}";
        if (stand.HasValue)
            url += $"&stand={stand.Value}";
        return url;
    }

    private static async Task PrepareCommentAvatarsAsync(IEnumerable<CommentInfo>? comments)
    {
        if (comments == null)
        {
            return;
        }

        await Task.WhenAll(comments.Select(async comment =>
        {
            comment.AvatarSource = await LoadAvatarSourceAsync(comment.AvatarUrl);
        }));
    }

    private static async Task PrepareDebateAvatarsAsync(DebateInfo? debate)
    {
        if (debate == null)
            return;

        var participants = debate.Affirmative.Participants.Concat(debate.Negative.Participants);
        await Task.WhenAll(participants.Select(async participant =>
        {
            participant.AvatarSource = await LoadAvatarSourceAsync(participant.AvatarUrl);
        }));
    }

    private static async Task PrepareRatingAvatarsAsync(IEnumerable<RatingInfo> ratings)
    {
        await Task.WhenAll(ratings.Select(async rating =>
        {
            rating.AvatarSource = await LoadAvatarSourceAsync(rating.AvatarUrl);
        }));
    }

    private static async Task PrepareReplyAvatarsAsync(IEnumerable<ReplyInfo>? replies)
    {
        if (replies == null)
        {
            return;
        }

        await Task.WhenAll(replies.Select(async reply =>
        {
            reply.AvatarSource = await LoadAvatarSourceAsync(reply.AvatarUrl);
        }));
    }

    private static async Task<ImageSource?> LoadAvatarSourceAsync(string? avatarUrl)
    {
        var trimmedUrl = avatarUrl?.Trim();
        if (string.IsNullOrEmpty(trimmedUrl))
        {
            return null;
        }

        if (!Uri.TryCreate(trimmedUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return ImageSource.FromFile(trimmedUrl);
        }

        try
        {
            return await ImageDataLoader.LoadAsync(trimmedUrl);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Avatar loading failed: {trimmedUrl}, {ex.Message}");
            return null;
        }
    }

    [RelayCommand]
    public async Task SupportDebateReplyAsync(ReplyInfo? reply)
    {
        if (reply == null || !reply.HasDebateSupport || reply.IsSubmittingDebateSupport || reply.HasSupportedDebateReply)
            return;

        try
        {
            if (!await _apiService.IsLoggedInAsync())
            {
                await _navigationService.NavigateToAsync("login");
                return;
            }

            reply.IsSubmittingDebateSupport = true;
            var result = await _apiService.SupportDebateReplyAsync(_currentThreadId ?? string.Empty, reply.ReplyId);
            if (result.IsSuccess)
            {
                reply.DebateSupportCount++;
                reply.HasSupportedDebateReply = true;
            }

            await _alertService.DisplayAlertAsync(result.IsSuccess ? "支持成功" : "支持失败", result.Message, "确定");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 回帖辩论支持处理失败: {ex.Message}");
            await _alertService.DisplayAlertAsync("支持失败", ex.Message, "确定");
        }
        finally
        {
            reply.IsSubmittingDebateSupport = false;
        }
    }

    [RelayCommand]
    public async Task SubmitDebateVoteAsync(int stand)
    {
        if (Debate == null || IsSubmittingDebateVote || stand is not (1 or 2))
            return;

        var side = stand == 1 ? Debate.Affirmative : Debate.Negative;
        if (!side.CanVote)
            return;

        try
        {
            if (!await _apiService.IsLoggedInAsync())
            {
                await _navigationService.NavigateToAsync("login");
                return;
            }

            IsSubmittingDebateVote = true;
            var result = await _apiService.VoteDebateAsync(_currentThreadId ?? string.Empty, stand);
            await RefreshAsync();
            await _alertService.DisplayAlertAsync(result.IsSuccess ? "投票成功" : "投票结果", result.Message, "确定");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 辩论投票处理失败: {ex.Message}");
            await _alertService.DisplayAlertAsync("投票失败", ex.Message, "确定");
        }
        finally
        {
            IsSubmittingDebateVote = false;
        }
    }

    [RelayCommand]
    public async Task ShareBtn()
    {
        await Clipboard.SetTextAsync(CurrentThreadUrl);
        await _alertService.DisplayAlertAsync("提示信息", "已复制帖子URL，快去分享吧~", "确定");
    }


    /// <summary>
    /// Goes to the next page of the thread
    /// </summary>
    [RelayCommand]
    public async Task NextPageAsync()
    {
        _currentPage++;
        CurrentPage = _currentPage;
        await LoadThreadContentAsync();
    }

    /// <summary>
    /// Goes to the previous page of the thread
    /// </summary>
    [RelayCommand]
    public async Task PreviousPageAsync()
    {
        if (_currentPage > 1)
        {
            _currentPage--;
            CurrentPage = _currentPage;
            await LoadThreadContentAsync();
        }
    }

    /// <summary>
    /// Goes back to the thread list
    /// </summary>
    [RelayCommand]
    public async Task GoBackAsync()
    {
        await _navigationService.GoBackAsync();
    }

    /// <summary>
    /// Refreshes the current page
    /// </summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        await LoadThreadContentAsync();
    }

    [RelayCommand]
    public Task OpenPageJumpAsync()
    {
        if (TotalPage <= 1)
            return Task.CompletedTask;

        var popup = new PageJumpPopup(
            CurrentPage,
            TotalPage,
            async page =>
            {
                if (page != CurrentPage)
                    await LoadThreadPageAsync(page);
            });
        this.ShowPopup(popup);
        return Task.CompletedTask;
    }

    [RelayCommand]
    public Task OpenTextSelectionAsync()
    {
        var text = GetSelectableContentText();
        if (string.IsNullOrWhiteSpace(text))
            return Task.CompletedTask;

        ShowPopup(new TextSelectionPopup(text));
        return Task.CompletedTask;
    }

    private void ShowPopup(Popup popup)
    {
        if (Shell.Current?.CurrentPage is Page currentPage)
            _ = currentPage.ShowPopupAsync(popup);
    }

    [RelayCommand]
    public async Task SubmitPollAsync()
    {
        if (Poll == null || !Poll.CanVote || IsSubmittingPoll)
            return;

        var selectedIds = Poll.Options.Where(option => option.IsSelected).Select(option => option.Id).ToList();
        if (selectedIds.Count == 0)
        {
            ErrorMessage = "请选择至少一个投票选项";
            return;
        }

        if (!Poll.IsMultiple && selectedIds.Count > 1)
        {
            ErrorMessage = "单选投票只能选择一个选项";
            return;
        }

        if (Poll.MaxChoices > 0 && selectedIds.Count > Poll.MaxChoices)
        {
            ErrorMessage = $"最多只能选择 {Poll.MaxChoices} 项";
            return;
        }

        try
        {
            if (!await _apiService.IsLoggedInAsync())
            {
                await _navigationService.NavigateToAsync("login");
                return;
            }

            IsSubmittingPoll = true;
            var response = await _apiService.SubmitPollAsync(ForumId, _currentThreadId ?? string.Empty, Poll.FormHash, selectedIds);
            if (string.IsNullOrWhiteSpace(response))
            {
                ErrorMessage = "投票提交失败，请稍后重试";
                return;
            }

            if (_apiService.LastPageContent.Contains("错误", StringComparison.OrdinalIgnoreCase) ||
                _apiService.LastPageContent.Contains("不能投票", StringComparison.OrdinalIgnoreCase))
            {
                ErrorMessage = "投票未提交成功，请检查投票状态";
                return;
            }

            await RefreshAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"投票提交失败: {ex.Message}";
            Debug.WriteLine($"❌ {ErrorMessage}");
        }
        finally
        {
            IsSubmittingPoll = false;
        }
    }

    /// <summary>
    ///  新增：切换点评（评论）展开/收回状态
    /// </summary>
    [RelayCommand]
    public void ToggleCommentsExpanded()
    {
        AreCommentsExpanded = !AreCommentsExpanded;
        Debug.WriteLine($"💬 点评现在是：{(AreCommentsExpanded ? "展开" : "收回")}");
    }

    /// <summary>
    ///  新增：切换评分展开/收回状态
    /// </summary>
    [RelayCommand]
    public void ToggleRatingsExpanded()
    {
        AreRatingsExpanded = !AreRatingsExpanded;
        Debug.WriteLine($"⭐ 评分现在是：{(AreRatingsExpanded ? "展开" : "收回")}");
    }

    /// <summary>
    ///  新增：切换回帖展开/收回状态
    /// </summary>
    [RelayCommand]
    public void ToggleRepliesExpanded()
    {
        AreRepliesExpanded = !AreRepliesExpanded;
        Debug.WriteLine($"📝 回帖现在是：{(AreRepliesExpanded ? "展开" : "收回")}");
    }

    /// <summary>
    ///  新增：给楼主评分（从底部导航按钮触发）
    /// </summary>
    [RelayCommand]
    public async Task RateThreadAuthorAsync()
    {
        // 验证登录
        var loggedIn = await _apiService.IsLoggedInAsync();
        if (!loggedIn)
        {
            // 导航到登录页
            await _navigationService.NavigateToAsync("login");
            return;
        }

        if (ThreadAuthorInfo == null)
        {
            ErrorMessage = "无法获取楼主信息";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        if (!ThreadAuthorInfo.CanRate || string.IsNullOrEmpty(ThreadAuthorInfo.RatingUrl))
        {
            ErrorMessage = "该帖子暂无法评分";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        // 调用通用的 OpenRatingAsync，传递楼主信息
        await OpenRatingAsync(ThreadAuthorInfo);
    }

    /// <summary>
    [RelayCommand]
    public async Task OpenRatingAsync(ReplyInfo reply)
    {
        // 验证登录
        var loggedIn = await _apiService.IsLoggedInAsync();
        if (!loggedIn)
        {
            // 导航到登录页
            await _navigationService.NavigateToAsync("login");
            return;
        }

        if (reply == null)
        {
            ErrorMessage = "回帖信息无效";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        if (string.IsNullOrEmpty(reply.RatingUrl))
        {
            ErrorMessage = "该回帖暂无法评分";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        try
        {
            reply.RatingUrl += "&inajax=1";
            Debug.WriteLine($"⭐ 打开评分表单 (reply ID={reply.ReplyId}, rating URL={reply.RatingUrl})");

            // 设置选中的回帖
            SelectedReply = reply;
            IsSubmittingRating = true;
            RatingFormVisible = false;

            // 获取评分表单数据（评分范围、剩余次数、formhash 等）
            var ratingFormData = await _apiService.GetRatingFormAsync(reply.RatingUrl);

            if (ratingFormData != null)
            {
                MinScore = ratingFormData.MinScore;
                MaxScore = ratingFormData.MaxScore;
                DailyRemaining = ratingFormData.DailyRemaining;
                
                // 设置默认评分为中间值，确保不选择0分（如果MinScore为0则从1开始）
                int defaultScore = MinScore == 0 ? 1 : MinScore;
                if (MaxScore > 0)
                {
                    defaultScore = Math.Max(1, (MinScore + MaxScore) / 2);
                }
                RatingScore = defaultScore;
                RatingScoreText = RatingScore.ToString();
                RatingReason = string.Empty;

                // 保存表单数据（包含 formhash）用于后续提交
                _currentRatingFormData = ratingFormData;

                Debug.WriteLine($"✅ 评分表单数据加载成功: 评分范围={MinScore}-{MaxScore}, 今日剩余={DailyRemaining}, 默认分数={defaultScore}");
                if (!string.IsNullOrEmpty(ratingFormData.FormHash))
                {
                    Debug.WriteLine($"✅ formhash: {ratingFormData.FormHash.Substring(0, Math.Min(20, ratingFormData.FormHash.Length))}...");
                }

                // 只有评分表单加载成功后才显示评分窗口
                RatingFormVisible = true;
            }
            else
            {
                ErrorMessage = "无法加载评分表单";
                Debug.WriteLine($"❌ 评分表单数据加载失败");
                SelectedReply = null;
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"打开评分表单失败: {ex.Message}";
            Debug.WriteLine($"❌ 错误: {ErrorMessage}");
            SelectedReply = null;
        }
        finally
        {
            IsSubmittingRating = false;
        }
    }

    /// <summary>
    ///  新增：选择评分分数
    /// </summary>
    [RelayCommand]
    public void SelectRatingScore(string score)
    {
        if (int.TryParse(score, out int scoreValue) && scoreValue >= MinScore && scoreValue <= MaxScore)
        {
            RatingScore = scoreValue;
            RatingScoreText = scoreValue.ToString();
            Debug.WriteLine($"⭐ 选择评分: {scoreValue} 分");
        }
    }

    /// <summary>
    ///  新增：提交评分
    /// </summary>
    [RelayCommand]
    public async Task SubmitRatingAsync()
    {
        if (SelectedReply == null)
        {
            ErrorMessage = "没有选中要评分的回帖";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        if (string.IsNullOrEmpty(SelectedReply.ReplyId) || string.IsNullOrEmpty(SelectedReply.RatingUrl))
        {
            ErrorMessage = "回帖信息不完整";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        if (_currentRatingFormData == null || string.IsNullOrEmpty(_currentRatingFormData.FormHash))
        {
            ErrorMessage = "无法获取表单数据，评分失败";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        // 解析评分输入文本
        if (!int.TryParse(RatingScoreText, out var parsedScore))
        {
            ErrorMessage = "请输入有效的评分数值";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        // 不允许评分为0，且必须在 MinScore..MaxScore 范围内
        var minAllowed = Math.Max(1, MinScore);
        if (parsedScore < minAllowed || parsedScore > MaxScore)
        {
            ErrorMessage = $"评分必须在 {minAllowed} 到 {MaxScore} 范围内";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        // 将解析后的值写回 RatingScore
        RatingScore = parsedScore;

        try
        {
            IsSubmittingRating = true;

            // 从 ReplyId 中提取纯数字 pid（去掉 "post_" 前缀）
            var pidOnly = SelectedReply.ReplyId.Replace("post_", "");

            Debug.WriteLine($"📤 提交评分: TID={_currentThreadId}, PID={pidOnly}, Score={RatingScore}, FormHash={'*' + (_currentRatingFormData.FormHash?.Length ?? 0)}, Reason={RatingReason}");

            // 调用 API 提交评分，参数：tid, pid, formhash, referer, score1, reason
            ApiResultModel result = await _apiService.SubmitRatingAsync(
                tid: _currentThreadId ?? "",
                pid: pidOnly,  //  使用清理后的 pid（纯数字）
                formhash: _currentRatingFormData.FormHash ?? "",  //  使用提取的 formhash
                referer: SelectedReply.RatingUrl,
                score1: RatingScore.ToString(),  //  正确的参数名：score1
                reason: string.IsNullOrEmpty(RatingReason) ? null : RatingReason
            );

            if (result.IsSuccess)
            {
                ErrorMessage = "✅ 评分成功！";
                Debug.WriteLine($"✅ 评分提交成功");

                // 显示成功提示弹窗
                await _alertService.DisplayAlertAsync("评分成功", result.Message, "确定");

                // 关闭评分表单
                RatingFormVisible = false;
                SelectedReply = null;
                RatingScore = 3;
                RatingScoreText = RatingScore.ToString();
                RatingReason = string.Empty;
                _currentRatingFormData = null;

                // 刷新页面以更新评分信息
                await RefreshAsync();
            }
            else
            {
                ErrorMessage = "评分提交失败，请重试";
                Debug.WriteLine($"❌ 评分提交失败");

                // 显示失败提示弹窗
                await _alertService.DisplayAlertAsync("评分失败",result.Message, "确定");
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"提交评分失败: {ex.Message}";
            Debug.WriteLine($"❌ 错误: {ErrorMessage}");
        }
        finally
        {
            IsSubmittingRating = false;
        }
    }

    /// <summary>
    ///  新增：关闭评分表单
    /// </summary>
    [RelayCommand]
    public void CloseRatingForm()
    {
        RatingFormVisible = false;
        SelectedReply = null;
        RatingScore = 3;
        RatingScoreText = RatingScore.ToString();
        RatingReason = string.Empty;
        ErrorMessage = string.Empty;
        Debug.WriteLine($"❌ 关闭评分表单");
    }

    /// <summary>
    /// 打开回帖编辑窗口
    /// </summary>
    [RelayCommand]
    public async Task OpenReplyThreadAsync()
    {
        // 验证登录
        var loggedIn = await _apiService.IsLoggedInAsync();
        if (!loggedIn)
        {
            // 导航到登录页
            await _navigationService.NavigateToAsync("login");
            return;
        }

        if (string.IsNullOrEmpty(_currentThreadId))
        {
            ErrorMessage = "无法打开回帖窗口：thread ID 未设置";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        try
        {
            Debug.WriteLine($"📝 打开回帖窗口 (tid={_currentThreadId}, fid={ForumId})");

            // 导航到 ReplyThreadPage，并传递 threadId、forumId 和 threadTitle
            await _navigationService.NavigateToAsync("replythread", new Dictionary<string, object>
            {
                { "threadId", _currentThreadId },
                { "forumId", ForumId },
                { "threadTitle", ThreadTitle }
            });
        }
        catch (Exception ex)
        {
            ErrorMessage = $"打开回帖窗口失败: {ex.Message}";
            Debug.WriteLine($"❌ {ErrorMessage}");
        }
    }

    /// <summary>
    /// ✅ 新增：打开评论回复窗口
    /// 用于回复某个具体的评论
    /// ✅ 改进：传递 author 和 postTime 参数用于格式化回复
    /// </summary>
    [RelayCommand]
    public async Task OpenReplyCommentAsync(ReplyInfo comment)
    {
        // 验证登录
        var loggedIn = await _apiService.IsLoggedInAsync();
        if (!loggedIn)
        {
            // 导航到登录页
            await _navigationService.NavigateToAsync("login");
            return;
        }

        if (comment == null)
        {
            ErrorMessage = "评论信息无效";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        if (string.IsNullOrEmpty(_currentThreadId))
        {
            ErrorMessage = "无法打开评论回复窗口：thread ID 未设置";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        try
        {
            Debug.WriteLine($"💬 打开评论回复窗口 (tid={_currentThreadId}, fid={ForumId}, repquote={comment.Id.Replace("post_", "")})");

            // 导航到 ReplyThreadPage，并额外传递 repquote 参数
            await _navigationService.NavigateToAsync("replythread", new Dictionary<string, object>
            {
                { "threadId", _currentThreadId },
                { "forumId", ForumId },
                { "threadTitle", ThreadTitle },
                { "repquote", comment.ReplyId.Replace("post_", "") },  // ✅ 新增：评论ID参数
                { "userReplyContent", comment.PlainTextContent },  // ✅ 新增：用户评论内容
                { "author", comment.Username },  // ✅ 改进：传递评论者用户名
                { "postTime", comment.PostTime }  // ✅ 改进：传递发表时间
            });
        }
        catch (Exception ex)
        {
            ErrorMessage = $"打开评论回复窗口失败: {ex.Message}";
            Debug.WriteLine($"❌ {ErrorMessage}");
        }
    }

    partial void OnMinScoreChanged(int value)
    {
        OnPropertyChanged(nameof(RatingRangeDisplay));
    }

    partial void OnMaxScoreChanged(int value)
    {
        OnPropertyChanged(nameof(RatingRangeDisplay));
    }

    // ========== 新增：点评（评论）相关命令 ==========

    /// <summary>
    /// 打开点评表单
    /// </summary>
    [RelayCommand]
    public async Task OpenCommentAsync(ReplyInfo reply)
    {
        // 验证登录
        var loggedIn = await _apiService.IsLoggedInAsync();
        if (!loggedIn)
        {
            // 导航到登录页
            await _navigationService.NavigateToAsync("login");
            return;
        }

        if (reply == null)
        {
            ErrorMessage = "回帖信息无效";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        try
        {
            SelectedCommentTarget = reply;
            CommentText = string.Empty;

            // 从线程内容URL中提取formhash
            // URL格式: https://bbs.pcbeta.com/forum.php?mod=viewthread&tid=2069023
            CommentFormHash = _currentRatingFormData?.FormHash ?? "";

            // 如果没有cached formhash，需要从页面获取
            if (string.IsNullOrEmpty(CommentFormHash))
            {
                Debug.WriteLine($"📝 获取点评表单的formhash...");
                var formHash = await _apiService.GetFormHashFromThreadAsync(CurrentThreadUrl+"&inajax=1");
                if (!string.IsNullOrEmpty(formHash))
                {
                    CommentFormHash = formHash;
                    // 缓存到评分表单数据中
                    if (_currentRatingFormData == null)
                    {
                        _currentRatingFormData = new RatingFormData { FormHash = formHash };
                    }
                    else
                    {
                        _currentRatingFormData.FormHash = formHash;
                    }
                }
            }

            Debug.WriteLine($"💬 打开点评表单 (reply ID={reply.Id}, formhash={CommentFormHash?.Substring(0, Math.Min(20, CommentFormHash?.Length ?? 0)) ?? "unknown"}...)");

            // 显示点评表单
            CommentFormVisible = true;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"打开点评表单失败: {ex.Message}";
            Debug.WriteLine($"❌ 错误: {ErrorMessage}");
            SelectedCommentTarget = null;
        }
    }

    /// <summary>
    /// 关闭点评表单
    /// </summary>
    [RelayCommand]
    public void CloseCommentForm()
    {
        CommentFormVisible = false;
        SelectedCommentTarget = null;
        CommentText = string.Empty;
        ErrorMessage = string.Empty;
        Debug.WriteLine($"❌ 关闭点评表单");
    }

    /// <summary>
    /// 提交点评
    /// </summary>
    [RelayCommand]
    public async Task SubmitCommentAsync()
    {
        if (SelectedCommentTarget == null)
        {
            ErrorMessage = "没有选中要点评的回帖";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        if (string.IsNullOrEmpty(CommentText?.Trim()))
        {
            ErrorMessage = "点评内容不能为空";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        if (string.IsNullOrEmpty(_currentThreadId))
        {
            ErrorMessage = "线程ID未设置";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        if (string.IsNullOrEmpty(CommentFormHash))
        {
            ErrorMessage = "无法获取表单数据，点评失败";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        try
        {
            IsSubmittingComment = true;
            ErrorMessage = string.Empty;

            // 从 ReplyId/Id 中提取纯数字 pid（去掉 "post_" 前缀）
            var pidOnly = SelectedCommentTarget.ReplyId.Replace("post_", "");

            Debug.WriteLine($"📤 提交点评: TID={_currentThreadId}, PID={pidOnly}, FormHash={'*' + (CommentFormHash?.Length ?? 0)}, Comment={CommentText.Substring(0, Math.Min(50, CommentText.Length))}...");

            // 调用 API 提交点评
            ApiResultModel result = await _apiService.SubmitCommentAsync(
                tid: _currentThreadId,
                pid: pidOnly,
                formhash: CommentFormHash,
                message: CommentText
            );

            if (result.IsSuccess)
            {
                ErrorMessage = "✅ 点评成功！";
                Debug.WriteLine($"✅ 点评提交成功");

                // 显示成功提示弹窗
                await _alertService.DisplayAlertAsync("点评成功", "您的点评已提交成功", "确定");

                // 关闭点评表单
                CommentFormVisible = false;
                SelectedCommentTarget = null;
                CommentText = string.Empty;

                // 延迟刷新以确保服务器已更新
                await Task.Delay(1000);

                // 刷新页面以更新点评信息
                await RefreshAsync();
            }
            else
            {
                ErrorMessage = "点评提交失败，请重试";

                // 显示失败提示弹窗
                await _alertService.DisplayAlertAsync("点评失败", result.Message, "确定");
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"提交点评失败: {ex.Message}";
            Debug.WriteLine($"❌ 错误: {ErrorMessage}");
        }
        finally
        {
            IsSubmittingComment = false;
        }
    }

    /// <summary>
    /// ✅ 新增：打开编辑回帖窗口
    /// 用于编辑用户自己的回帖
    /// </summary>
    [RelayCommand]
    public async Task OpenEditReplyAsync(ReplyInfo reply)
    {
        if (reply == null)
        {
            ErrorMessage = "回帖信息无效";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        if (!reply.CanEdit || string.IsNullOrEmpty(reply.EditUrl))
        {
            ErrorMessage = "该回帖无法编辑";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        if (string.IsNullOrEmpty(_currentThreadId))
        {
            ErrorMessage = "无法打开编辑窗口：thread ID 未设置";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        try
        {
            // 从 ReplyId 中提取纯数字 pid（去掉 "post_" 前缀）
            var pidOnly = reply.ReplyId.Replace("post_", "");

            Debug.WriteLine($"✏️ 打开编辑回帖窗口 (tid={_currentThreadId}, pid={pidOnly}, editUrl={reply.EditUrl})");

            // 导航到 EditReplyPage，并传递编辑信息
            await _navigationService.NavigateToAsync("editreply", new Dictionary<string, object>
            {
                { "threadId", _currentThreadId },
                { "replyId", pidOnly },
                { "editUrl", reply.EditUrl },
                { "threadTitle", ThreadTitle },
                { "username", reply.Username },
                { "originalContent", reply.PlainTextContent },
                { "forumId", ForumId },
                { "postId", pidOnly }
            });
        }
        catch (Exception ex)
        {
            ErrorMessage = $"打开编辑窗口失败: {ex.Message}";
            Debug.WriteLine($"❌ {ErrorMessage}");
        }
    }
    /// <summary>
    /// ✅ 新增：打开编辑楼主发帖窗口
    /// 用于编辑当前用户自己发表的帖子（楼主发帖）
    /// </summary>
    [RelayCommand]
    public async Task OpenEditOpReplyAsync()
    {
        if (!CanEditOp)
        {
            ErrorMessage = "该帖子无法编辑";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        if (string.IsNullOrEmpty(_currentThreadId))
        {
            ErrorMessage = "无法打开编辑窗口：thread ID 未设置";
            Debug.WriteLine($"❌ {ErrorMessage}");
            return;
        }

        try
        {
            Debug.WriteLine($"✏️ 打开编辑楼主发帖窗口 (tid={_currentThreadId}, fid={ForumId})");

            // 导航到 EditOPReplyPage，并传递编辑信息
            await _navigationService.NavigateToAsync("editopreply", new Dictionary<string, object>
            {
                { "threadId", _currentThreadId },
                { "boardId", ForumId },
                { "threadTitle", ThreadTitle },
                { "boardName", _boardName },
                { "postId", ThreadAuthorInfo.Id }
            });
        }
        catch (Exception ex)
        {
            ErrorMessage = $"打开编辑窗口失败: {ex.Message}";
            Debug.WriteLine($"❌ {ErrorMessage}");
        }
    }
}
