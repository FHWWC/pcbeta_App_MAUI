using System.Diagnostics;
using System.Text.RegularExpressions;
using PCBetaMAUI.Models;

namespace PCBetaMAUI.Services;

/// <summary>
///  新增：XmlParsingService 的回帖解析扩展
/// 提取论坛帖子的用户回复（回帖）信息，包含用户信息、楼层号、发帖时间、IP属地等
/// </summary>
public partial class XmlParsingService
{
    private static (bool CanComment, bool CanReply) ExtractPostActionPermissions(string postHtml)
    {
        try
        {
            var actionCellPattern =
                "<td\\b(?=[^>]*\\bclass\\s*=\\s*['\\x22][^'\\x22]*\\bplc\\b[^'\\x22]*['\\x22])(?=[^>]*\\bstyle\\s*=\\s*['\\x22][^'\\x22]*overflow\\s*:\\s*visible\\s*;?[^'\\x22]*['\\x22])[^>]*>.*?</td>";
            var actionCells = Regex.Matches(
                postHtml,
                actionCellPattern,
                RegexOptions.IgnoreCase | RegexOptions.Singleline);

            if (actionCells.Count == 0)
            {
                Debug.WriteLine("⚠️ 当前 post 未找到操作按钮区域");
                return (false, false);
            }

            var actionHtml = actionCells[actionCells.Count - 1].Value;
            var canComment = Regex.IsMatch(
                actionHtml,
                "<a\\b(?=[^>]*\\bclass\\s*=\\s*['\\x22][^'\\x22]*\\bcmmnt\\b[^'\\x22]*['\\x22])[^>]*>",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var canReply = Regex.IsMatch(
                actionHtml,
                "<a\\b(?=[^>]*\\bclass\\s*=\\s*['\\x22][^'\\x22]*\\bfastre\\b[^'\\x22]*['\\x22])[^>]*>",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);

            Debug.WriteLine($" 操作权限解析: CanComment={canComment}, CanReply={canReply}");
            return (canComment, canReply);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 解析操作按钮权限失败: {ex.Message}");
            return (false, false);
        }
    }

    /// <summary>
    ///  新增：从HTML中提取回帖列表
    /// 从 <div id="post_XXXXXXXXX"> 元素提取用户的回复
    /// 注意：
    /// - 第一页（currentPage=1）：第一个 post 是楼主发帖，从第二个开始才是用户回帖
    /// - 第二页及以后：所有 post 都是用户回帖，从第一个开始加载
    /// </summary>
    private List<ReplyInfo>? ExtractRepliesFromHtml(string htmlContent, bool isFirstPage = true)
    {
        var replies = new List<ReplyInfo>();

        try
        {
            // 找所有 <div id="post_*"> 元素（第一个是楼主，后续是回帖）
            var postPattern = @"<div[^>]*id=""(post_\d+)""[^>]*>";
            var postMatches = Regex.Matches(htmlContent, postPattern, RegexOptions.IgnoreCase);

            if (postMatches.Count == 0)
            {
                // 没有任何post
                Debug.WriteLine("⏭️ 没有检测到任何post");
                return null;
            }

            // 确定起始索引：
            // - 如果是第一页，跳过第一个post（楼主），从第二个开始
            // - 如果不是第一页，从第一个post开始加载（都是用户回帖）
            int startIndex = isFirstPage ? 1 : 0;

            if (isFirstPage && postMatches.Count <= 1)
            {
                // 第一页只有楼主，没有回帖
                Debug.WriteLine("⏭️ 第一页没有检测到回帖（只有楼主）");
                return null;
            }

            // 从起始索引开始提取回帖
            for (int i = startIndex; i < postMatches.Count; i++)
            {
                var postMatch = postMatches[i];
                var postId = postMatch.Groups[1].Value;

                // 提取这个 post 的完整内容
                // 从当前 <div id="post_*"> 开始，到下一个 <div id="post_*"> 或 <div id="postlistreply"> 结束
                int startIndexContent = postMatch.Index + postMatch.Length;
                int endIndex = htmlContent.Length;

                // 找下一个 post 的位置
                if (i + 1 < postMatches.Count)
                {
                    endIndex = postMatches[i + 1].Index;
                }
                else
                {
                    // 找 postlistreply div 的位置（回帖列表的结束标记）
                    var endMatch = Regex.Match(
                        htmlContent.Substring(startIndexContent),
                        @"<div[^>]*id=""postlistreply""",
                        RegexOptions.IgnoreCase
                    );
                    if (endMatch.Success)
                    {
                        endIndex = startIndexContent + endMatch.Index;
                    }
                }

                var postHtml = htmlContent.Substring(postMatch.Index, endIndex - postMatch.Index);
                var reply = ExtractReplyFromPost(postHtml, postId);

                if (reply != null)
                {
                    replies.Add(reply);
                    Debug.WriteLine($" 提取回帖: {reply.Username} - 楼层:{reply.FloorNumber}");
                }
            }

            return replies.Count > 0 ? replies : null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取回帖列表错误: {ex.Message}");
            return null;
        }
    }

    private static string ExtractUserIdFromProfileUrl(string profileUrl)
    {
        if (string.IsNullOrWhiteSpace(profileUrl))
            return string.Empty;

        var userIdMatch = Regex.Match(
            profileUrl,
            @"space-uid-(\d+)|[?&]uid=(\d+)|^\?(\d+)$",
            RegexOptions.IgnoreCase);

        if (!userIdMatch.Success)
            return string.Empty;

        for (var index = 1; index < userIdMatch.Groups.Count; index++)
        {
            if (userIdMatch.Groups[index].Success)
                return userIdMatch.Groups[index].Value;
        }

        return string.Empty;
    }

    /// <summary>
    ///  新增：从单个 post HTML 中提取回帖信息
    /// </summary>
    private ReplyInfo? ExtractReplyFromPost(string postHtml, string postId)
    {
        try
        {
            var reply = new ReplyInfo { ReplyId = postId };
            var standLabelMatch = Regex.Match(
                postHtml,
                @"<label\b[^>]*\bclass\s*=\s*['""](?<class>[^'""]*)['""][^>]*>(?<content>.*?)</label>",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            while (standLabelMatch.Success &&
                   !standLabelMatch.Groups["class"].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                       .Any(className => Regex.IsMatch(className, @"^pdbts(?:_[012])?$", RegexOptions.IgnoreCase)))
            {
                standLabelMatch = standLabelMatch.NextMatch();
            }

            if (standLabelMatch.Success)
            {
                var debateVoteHtml = standLabelMatch.Groups["content"].Value;
                var standMatch = Regex.Match(
                    debateVoteHtml,
                    @"<a\b[^>]*>(?<stand>.*?)</a>",
                    RegexOptions.IgnoreCase | RegexOptions.Singleline);
                var supportMatch = Regex.Match(
                    debateVoteHtml,
                    @"<a\b(?=[^>]*\bid\s*=\s*['""]voterdebate_\d+['""])[^>]*>(?<text>.*?)</a>",
                    RegexOptions.IgnoreCase | RegexOptions.Singleline);

                if (standMatch.Success)
                {
                    reply.DebateStand = HtmlDecode(StripHtmlTags(standMatch.Groups["stand"].Value)).Trim();
                    var standValueMatch = Regex.Match(standLabelMatch.Groups["class"].Value, @"(?:^|\s)pdbts_([012])(?:\s|$)", RegexOptions.IgnoreCase);
                    if (standValueMatch.Success && int.TryParse(standValueMatch.Groups[1].Value, out var standValue))
                        reply.DebateStandValue = standValue;
                    reply.HasDebateSupport = !string.IsNullOrWhiteSpace(reply.DebateStand);
                }

                if (reply.HasDebateSupport && supportMatch.Success)
                {
                    var supportText = HtmlDecode(StripHtmlTags(supportMatch.Groups["text"].Value)).Trim();
                    var countMatch = Regex.Match(supportText, @"\d+");
                    if (countMatch.Success && int.TryParse(countMatch.Value, out var supportCount))
                        reply.DebateSupportCount = supportCount;

                    reply.CanSupportDebateButton = true;
                }
            }

            var actionPermissions = ExtractPostActionPermissions(postHtml);
            reply.CanComment = actionPermissions.CanComment;
            reply.CanReply = actionPermissions.CanReply;

            // 1. 提取楼层号 - 关键特征是 id="postnum" 属性
            // 楼层号链接格式可能包含多种形式：
            // - 纯文本：<a href="..." id="postnum56578180" ...>沙发</a> 或 <a ...>楼主</a>
            // - 包含HTML标签：<a ...><em>6</em><sup>F</sup></a> （数字楼层）
            // 用户名链接格式：<a href="...space-uid..." class="xi2">用户名</a>
            // 两者都在 <strong> 标签内，需要用 id="postnum" 来区分

            // 修改方案1：使用 (.*?) 来匹配任何内容（包括HTML标签），然后剥离标签
            var floorPattern = @"<a[^>]*id=""postnum[^>]*>(.*?)</a>";
            var floorMatch = Regex.Match(postHtml, floorPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);

            if (floorMatch.Success)
            {
                var floorHtml = floorMatch.Groups[1].Value;
                // 先剥离HTML标签，再解码HTML实体
                reply.FloorNumber = HtmlDecode(StripHtmlTags(floorHtml).Trim());
                Debug.WriteLine($" 楼层号提取成功: {reply.FloorNumber}");
            }
            else
            {
                // 备用方案：如果主方案没有匹配，尝试在 <strong> 内查找
                var floorPattern2 = @"<strong[^>]*>(.*?)</strong>";
                var floorMatch2 = Regex.Match(postHtml, floorPattern2, RegexOptions.IgnoreCase | RegexOptions.Singleline);
                if (floorMatch2.Success)
                {
                    var floorText = floorMatch2.Groups[1].Value;
                    // 确保不是用户名（用户名链接包含 space-uid）
                    if (!floorText.Contains("space-uid", StringComparison.OrdinalIgnoreCase))
                    {
                        floorText = StripHtmlTags(floorText).Trim();
                        reply.FloorNumber = HtmlDecode(floorText);
                        Debug.WriteLine($" 楼层号备用方案成功: {reply.FloorNumber}");
                    }
                }
            }

            // 2. 提取用户信息（左侧栏）
            // 用户名：<a href="..." class="xi2 an">用户名</a>
            var usernamePattern = @"class=""xw1""[^>]*>([^<]+)</a>";
            var usernameMatch = Regex.Match(postHtml, usernamePattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (usernameMatch.Success)
            {
                reply.Username = HtmlDecode(usernameMatch.Groups[1].Value.Trim());
            }

            reply.UserLevel = ExtractUserLevelText(postHtml);

            // 3. 提取用户ID（UID）和个人空间链接
            // UID: <a href="?1419113" target="_blank" class="xi2">1419113</a>
            var uidPattern = @"<a[^>]*href=""(\?(\d+))""[^>]*class=""xi2""[^>]*>(\d+)</a>";
            var uidMatch = Regex.Match(postHtml, uidPattern, RegexOptions.IgnoreCase);
            if (uidMatch.Success)
            {
                reply.UserId = uidMatch.Groups[3].Value.Trim();
                reply.ProfileUrl = uidMatch.Groups[1].Value.Trim();
            }
                else
                {
                    var profileMatch = Regex.Match(postHtml, @"space-uid-(\d+)", RegexOptions.IgnoreCase);
                    if (profileMatch.Success)
                        reply.UserId = profileMatch.Groups[1].Value;
                }

            reply.IsOnline = IsUserOnline(postHtml);

            // 4. 提取头像URL
            // <img src="https://uc.pcbeta.com/data/avatar/..." class="user_avatar">
            var avatarPattern = @"<img[^>]*src=""([^""]+)""[^>]*class=""user_avatar""";
            var avatarMatch = Regex.Match(postHtml, avatarPattern, RegexOptions.IgnoreCase);
            if (avatarMatch.Success)
            {
                reply.AvatarUrl = avatarMatch.Groups[1].Value.Trim();
            }

            // 5. 提取发帖时间 - 格式：发表于 2015-8-30 19:32
            var timePattern = @"<em[^>]*>发表于\s+([^<]+)</em>";
            var timeMatch = Regex.Match(postHtml, timePattern, RegexOptions.IgnoreCase);
            if (timeMatch.Success)
            {
                reply.PostTime = ParseThreadPostTime(HtmlDecode(timeMatch.Groups[1].Value.Trim()));
            }

            // 6. 提取IP属地 - 格式：IPv4属地北京 或 IPv4属地浙江
            var ipPattern = @">(IPv.*?属地([^<\|]+))(?:</|$)";
            var ipMatch = Regex.Match(postHtml, ipPattern, RegexOptions.IgnoreCase);
            if (ipMatch.Success)
            {
                reply.IPLocation = HtmlDecode(ipMatch.Groups[1].Value.Trim());
            }

            // 7. 提取楼层中的回帖奖励，例如：回帖奖励 +10 PB币
            var rewardPattern = @"<div[^>]*class=""[^""]*\bcm\b[^""]*""[^>]*>.*?<h3[^>]*class=""[^""]*\bpsth\b[^""]*""[^>]*>(?<reward>.*?)</h3>";
            var rewardMatches = Regex.Matches(postHtml, rewardPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
            foreach (Match rewardMatch in rewardMatches)
            {
                var rewardText = HtmlDecode(StripHtmlTags(rewardMatch.Groups["reward"].Value));
                rewardText = Regex.Replace(rewardText, @"\s+", " ").Trim();

                // psth 也用于“点评”，只有明确包含“回帖奖励”时才显示。
                if (rewardText.Contains("回帖奖励", StringComparison.Ordinal))
                {
                    reply.ReplyRewardText = rewardText;
                    break;
                }
            }

            // 8. 提取回帖内容
            var messageHtml = ExtractReplyMessageContent(postHtml);
            if (!string.IsNullOrEmpty(messageHtml))
            {
                reply.ContentElements = ParseRichTextContent(postHtml,messageHtml, skipEditStatus: false);

                // 9a. 提取回帖中的附件
                // 注意：ParseRichTextContent 可能已经从富文本中提取了附件
                // ExtractReplyAttachments 会再次提取附件元素
                // 需要对两个源的附件进行去重，防止添加重复的附件
                var attachmentElements = ExtractReplyAttachments(postHtml);
                if (attachmentElements != null && attachmentElements.Count > 0)
                {
                    // 从 ParseRichTextContent 已有的附件中收集所有 AttachmentId
                    var existingAttachmentIds = new HashSet<string>();
                    foreach (var elem in reply.ContentElements)
                    {
                        if (elem.Type == ContentElementType.Attachment && !string.IsNullOrEmpty(elem.AttachmentId))
                        {
                            existingAttachmentIds.Add(elem.AttachmentId);
                            Debug.WriteLine($" 从 ParseRichTextContent 找到现有附件: {elem.FileName} (aid={elem.AttachmentId})");
                        }
                    }

                    // 仅添加还没有的附件
                    int newAttachmentCount = 0;
                    foreach (var att in attachmentElements)
                    {
                        if (string.IsNullOrEmpty(att.AttachmentId) || !existingAttachmentIds.Contains(att.AttachmentId))
                        {
                            reply.ContentElements.Add(att);
                            newAttachmentCount++;
                            Debug.WriteLine($" ✅ 添加新附件: {att.FileName} (aid={att.AttachmentId})");
                        }
                        else
                        {
                            Debug.WriteLine($" ⚠️ 跳过重复附件: {att.FileName} (aid={att.AttachmentId})");
                        }
                    }

                    Debug.WriteLine($" 回帖附件统计: 已有{existingAttachmentIds.Count}个，新增{newAttachmentCount}个");
                }

                reply.PlainTextContent = GeneratePlainText(reply.ContentElements);
            }

            // 9. 提取编辑状态
            var editStatusPattern = @"<i[^>]*class=""pstatus""[^>]*>\s*本帖最后由\s*([^\s于]+)\s*于\s*([^\s]+(?:\s+\d+:\d+)?)\s*编辑\s*</i>";
            var editStatusMatch = Regex.Match(postHtml, editStatusPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (editStatusMatch.Success)
            {
                var editedBy = HtmlDecode(editStatusMatch.Groups[1].Value.Trim());
                var editedAt = editStatusMatch.Groups[2].Value.Trim();
                reply.EditStatus = $"本帖最后由 {editedBy} 于 {editedAt} 编辑";
                Debug.WriteLine($" 回帖编辑状态: {reply.EditStatus}");
            }

            // 10. 提取评论（点评）
            var comments = ExtractReplyComments(postHtml);
            if (comments != null && comments.Count > 0)
            {
                reply.Comments = comments;
                Debug.WriteLine($" 回帖评论数: {comments.Count}");
            }

            // 11. 提取评分信息
            var ratingSummary = ExtractReplyRatings(postHtml);
            if (ratingSummary != null)
            {
                reply.RatingSummary = ratingSummary;
                Debug.WriteLine($" 回帖评分数: {ratingSummary.TotalRatingCount}");
            }

            // ✅ 新增：12. 提取评分URL（用于评分按钮）
            var ratingUrl = ExtractRatingUrl(postHtml);
            if (!string.IsNullOrEmpty(ratingUrl))
            {
                reply.RatingUrl = ratingUrl;
                Debug.WriteLine($" 回帖评分URL: {ratingUrl}");
            }

            // ✅ 新增：11b. 提取编辑URL（用于编辑按钮）
            var editUrl = ExtractEditUrl(postHtml);
            if (!string.IsNullOrEmpty(editUrl))
            {
                reply.EditUrl = editUrl;
                reply.CanEdit = true;
                Debug.WriteLine($" 回帖编辑URL: {editUrl}");
            }

            // 12. 设置操作按钮的可见性
            //reply.CanComment = !string.IsNullOrEmpty(messageHtml);
            reply.CanRate = !string.IsNullOrEmpty(messageHtml) && !string.IsNullOrEmpty(ratingUrl);
            //reply.CanReply = !string.IsNullOrEmpty(messageHtml);

            return reply;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取单个回帖错误: {ex.Message}");
            return null;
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
    /// <summary>
    ///  新增：从回帖HTML中提取消息内容
    /// 与楼主使用相同的方法
    /// </summary>
    private string ExtractReplyMessageContent(string postHtml)
    {
        try
        {
            // Find the opening <td class="t_f" id="postmessage_*">
            var openingPattern = @"<td[^>]*class=""t_f""[^>]*id=""postmessage_(\d+)""[^>]*>";
            var openingMatch = Regex.Match(postHtml, openingPattern, RegexOptions.IgnoreCase);

            if (!openingMatch.Success)
                return ExtractReplyPcbContent(postHtml);

            int startIndex = openingMatch.Index + openingMatch.Length;
            int nestingLevel = 1;
            int currentIndex = startIndex;

            while (currentIndex < postHtml.Length && nestingLevel > 0)
            {
                int tdOpenIndex = postHtml.IndexOf("<td", currentIndex, StringComparison.OrdinalIgnoreCase);
                int tdCloseIndex = postHtml.IndexOf("</td>", currentIndex, StringComparison.OrdinalIgnoreCase);

                if (tdCloseIndex == -1)
                    return postHtml.Substring(startIndex);

                if (tdOpenIndex != -1 && tdOpenIndex < tdCloseIndex)
                {
                    int tagEndIndex = postHtml.IndexOf(">", tdOpenIndex, StringComparison.OrdinalIgnoreCase);
                    if (tagEndIndex != -1 && tagEndIndex < tdCloseIndex)
                    {
                        nestingLevel++;
                        currentIndex = tagEndIndex + 1;
                    }
                    else
                    {
                        currentIndex = tdOpenIndex + 3;
                    }
                }
                else
                {
                    nestingLevel--;
                    if (nestingLevel == 0)
                        return postHtml.Substring(startIndex, tdCloseIndex - startIndex);

                    currentIndex = tdCloseIndex + 5;
                }
            }

            return postHtml.Substring(startIndex);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取回帖消息内容错误: {ex.Message}");
            return string.Empty;
        }
    }

    private string ExtractReplyPcbContent(string postHtml)
    {
        var pcbMatch = Regex.Match(
            postHtml,
            @"<div\b[^>]*\bclass\s*=\s*[\""'][^\""']*\bpcb\b[^\""']*[\""'][^>]*>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
        if (!pcbMatch.Success)
            return string.Empty;

        var openingEnd = postHtml.IndexOf('>', pcbMatch.Index);
        var closingIndex = openingEnd >= 0
            ? FindMatchingClosingTag(postHtml, openingEnd + 1, "div")
            : -1;
        if (openingEnd < 0 || closingIndex < 0)
            return string.Empty;

        return postHtml.Substring(openingEnd + 1, closingIndex - openingEnd - 1);
    }

    /// <summary>
    ///  新增：从回帖HTML中提取评论（点评）
    /// 使用与楼主相同的逻辑
    /// </summary>
    private List<CommentInfo>? ExtractReplyComments(string postHtml)
    {
        try
        {
            // 使用完整的 div 匹配提取评论容器，避免 locked 内部的 </div> 截断外层评论。
            var commentContainers = ExtractBlocksByClass(postHtml, "cm");
            if (commentContainers.Count == 0)
                return null;

            var comments = new List<CommentInfo>();

            foreach (var commentContainerHtml in commentContainers)
            {
                var commentBlocks = ExtractBlocksByClass(commentContainerHtml, "pstl");
                foreach (var commentHtml in commentBlocks)
                {
                    // 提取用户名
                    var usernameMatch = Regex.Match(commentHtml, @"<a[^>]*class=""xi2 xw1""[^>]*>([^<]+)</a>");
                    var username = usernameMatch.Success ? HtmlDecode(usernameMatch.Groups[1].Value.Trim()) : "匿名";
                    var userIdMatch = Regex.Match(commentHtml, @"space-uid-(\d+)|href=['""]\?(\d+)['""]", RegexOptions.IgnoreCase);
                    var userId = userIdMatch.Success ? (userIdMatch.Groups[1].Success ? userIdMatch.Groups[1].Value : userIdMatch.Groups[2].Value) : string.Empty;

                    // 提取头像URL
                    var avatarMatch = Regex.Match(commentHtml, @"<img[^>]*src=""([^""]+)""[^>]*class=""user_avatar""");
                    var avatarUrl = avatarMatch.Success ? avatarMatch.Groups[1].Value.Trim() : null;

                    // 提取评论时间戳
                    var timestampMatch = Regex.Match(commentHtml, @"<span[^>]*class=""[^""]*xg1[^""]*""[^>]*>.*?发表于\s*(.*?)</span>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                    var timestamp = timestampMatch.Success ? HtmlDecode(timestampMatch.Groups[1].Value.Trim()) : "";

                    var commentText = ExtractPlainCommentText(commentHtml);

                    if (!string.IsNullOrEmpty(commentText))
                    {
                        comments.Add(new CommentInfo
                        {
                            Username = username,
                            UserId = userId,
                            AvatarUrl = avatarUrl,
                            Timestamp = timestamp,
                            CommentText = commentText
                        });
                    }
                }
            }

            return comments.Count > 0 ? comments : null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取回帖评论错误: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    ///  新增：从回帖HTML中提取评分信息
    /// 使用与楼主相同的逻辑
    /// </summary>
    private RatingSummary? ExtractReplyRatings(string postHtml)
    {
        try
        {
            // 查找 <dl id="ratelog_*" class="rate">
            var ratingPattern = @"<dl[^>]*id=""ratelog_\d+""[^>]*class=""rate""[^>]*>(.*?)</dl>";
            var ratingMatch = Regex.Match(postHtml, ratingPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);

            if (!ratingMatch.Success)
                return null;

            var ratingHtml = ratingMatch.Value;
            var ratingSummary = new RatingSummary { RatingDetails = new List<RatingInfo>() };

            // 提取总评分数：<strong><a href="..." onclick="...">26</a></strong>
            var totalRatingMatch = Regex.Match(ratingHtml, @"<strong><a[^>]*>(\d+)</a></strong>");
            if (totalRatingMatch.Success)
            {
                ratingSummary.TotalRatingCount = int.Parse(totalRatingMatch.Groups[1].Value);
            }

            var viewAllMatch = Regex.Match(
                ratingHtml,
                @"<a\b[^>]*href\s*=\s*[""']([^""']*)[""'][^>]*>\s*(?:<[^>]+>\s*)*查看全部评分(?:\s*</[^>]+>\s*)*\s*</a>",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (viewAllMatch.Success)
            {
                ratingSummary.ViewAllRatingsUrl = HtmlDecode(viewAllMatch.Groups[1].Value.Trim());
                Debug.WriteLine($" 回帖查看全部评分链接: {ratingSummary.ViewAllRatingsUrl}");
            }

            // 提取评分详情 - 每条评分：<li><p id="rate_*">...评分内容...</p>...
            var ratingItemPattern = @"<li>.*?<p[^>]*id=""rate_\d+[^>]*>.*?</li>";
            var ratingMatches = Regex.Matches(ratingHtml, ratingItemPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);

            foreach (Match match in ratingMatches)
            {
                var itemHtml = match.Value;

                // 提取用户名和头像
                var usernameMatch = Regex.Match(
                    itemHtml,
                    @"<a[^>]*href=""([^"" ]*)""[^>]*target=""_blank""[^>]*>([^<]+)</a>",
                    RegexOptions.IgnoreCase | RegexOptions.Singleline);
                var username = usernameMatch.Success ? HtmlDecode(usernameMatch.Groups[2].Value.Trim()) : "匿名";
                var userId = ExtractUserIdFromProfileUrl(itemHtml);

                var avatarMatch = Regex.Match(itemHtml, @"<img[^>]*src=""([^""]+)""[^>]*class=""user_avatar""");
                var avatarUrl = avatarMatch.Success ? avatarMatch.Groups[1].Value.Trim() : null;

                // 提取评分内容（包括 tip 中的评分说明和具体分数）
                // 格式：tip="<strong>评分说明</strong> <em class='xi1'>PB币 + 1 </em>"
                var contentMatch = Regex.Match(
                    itemHtml,
                    @"<p[^>]*onmouseover=""showTip\(this\)""[^>]*tip=""(.*?)""",
                    RegexOptions.IgnoreCase | RegexOptions.Singleline);
                var ratingContent = contentMatch.Success
                    ? StripHtmlTags(HtmlDecode(contentMatch.Groups[1].Value)).Trim()
                    : string.Empty;

                if (!string.IsNullOrEmpty(username))
                {
                    ratingSummary.RatingDetails.Add(new RatingInfo
                    {
                        Username = username,
                        UserId = userId,
                        AvatarUrl = avatarUrl,
                        RatingContent = ratingContent
                    });
                }
            }

            return ratingSummary.TotalRatingCount > 0 || ratingSummary.RatingDetails.Count > 0 ? ratingSummary : null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取回帖评分错误: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    ///  新增：从回帖HTML中提取附件
    /// 回帖附件支持两种格式：
    /// 1. inline span 格式：<span id="attach_*">...<a>文件名</a>...<em>(大小, 下载次数, 售价)</em>...</span>
    /// 2. pattl 容器格式：<div class="pattl">...<dl class="tattl">...<a>文件名</a>...</dl></div>
    ///    文件信息包含多个 <p> 标签：文件大小、下载积分、售价等
    /// </summary>
    private List<ContentElement>? ExtractReplyAttachments(string postHtml)
    {
        var attachments = new List<ContentElement>();
        var attachmentIds = new HashSet<string>();  // 用于去重

        try
        {
            // 方式1：提取 inline span 格式的附件
            var inlineAttachments = ExtractReplyInlineAttachments(postHtml);
            if (inlineAttachments != null && inlineAttachments.Count > 0)
            {
                foreach (var att in inlineAttachments)
                {
                    if (!string.IsNullOrEmpty(att.AttachmentId) && !attachmentIds.Contains(att.AttachmentId))
                    {
                        attachments.Add(att);
                        attachmentIds.Add(att.AttachmentId);
                        Debug.WriteLine($" ✅ 添加 inline 附件: {att.FileName} (aid={att.AttachmentId})");
                    }
                    else
                    {
                        Debug.WriteLine($" ⚠️ 跳过重复的 inline 附件: {att.FileName} (aid={att.AttachmentId})");
                    }
                }
                Debug.WriteLine($" 从 inline span 提取回帖附件: {inlineAttachments.Count} 个");
            }

            // 方式2：提取 pattl 容器中的附件（用户上传的文件）
            var pattlAttachments = ExtractReplyPattlAttachments(postHtml);
            if (pattlAttachments != null && pattlAttachments.Count > 0)
            {
                foreach (var att in pattlAttachments)
                {
                    if (!string.IsNullOrEmpty(att.AttachmentId) && !attachmentIds.Contains(att.AttachmentId))
                    {
                        attachments.Add(att);
                        attachmentIds.Add(att.AttachmentId);
                        Debug.WriteLine($" ✅ 添加 pattl 附件: {att.FileName} (aid={att.AttachmentId})");
                    }
                    else
                    {
                        Debug.WriteLine($" ⚠️ 跳过重复的 pattl 附件: {att.FileName} (aid={att.AttachmentId})");
                    }
                }
                Debug.WriteLine($" 从 pattl 容器提取回帖附件: {pattlAttachments.Count} 个");
            }

            Debug.WriteLine($" 回帖总共提取附件: {attachments.Count} 个 (去重后)");
            return attachments.Count > 0 ? attachments : null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取回帖附件错误: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    ///  新增：从回帖HTML中提取 inline span 格式的附件
    /// 使用与楼主相同的 ParseAttachmentSpan 逻辑
    /// inline span 结构：<span id="attach_*"><a href="...">文件名</a><em>(大小, 下载次数)</em></span>
    /// </summary>
    private List<ContentElement>? ExtractReplyInlineAttachments(string postHtml)
    {
        var attachments = new List<ContentElement>();

        try
        {
            // 查找所有 <span id="attach_*"> 元素
            // 模式需要灵活匹配，支持任何 href 格式（mod=attachment 或 attachpay）
            var spanPattern = @"<span[^>]*id=""attach_\d+""[^>]*>(.*?)</span>";
            var spanMatches = Regex.Matches(postHtml, spanPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);

            if (spanMatches.Count == 0)
            {
                Debug.WriteLine("ℹ️ 回帖中未找到 inline span 附件");
                return null;
            }

            foreach (Match spanMatch in spanMatches)
            {
                var spanTag = spanMatch.Value;  // 完整的 <span>...</span>

                try
                {
                    // 使用与楼主相同的逻辑解析附件
                    var attachment = ParseReplyAttachmentSpan(spanTag, postHtml);
                    if (attachment != null)
                    {
                        attachments.Add(attachment);
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"❌ 解析回帖 inline 附件错误: {ex.Message}");
                    continue;
                }
            }

            if (attachments.Count > 0)
            {
                Debug.WriteLine($" 回帖 inline 附件提取完成，共 {attachments.Count} 个");
                return attachments;
            }

            Debug.WriteLine("ℹ️ 回帖中未能提取到 inline 附件");
            return null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取回帖 inline 附件错误: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    ///  新增：解析回帖附件容器 &lt;span id="attach_*"&gt;
    /// 使用与楼主相同的 ParseAttachmentSpan 逻辑
    /// 支持两种结构：
    /// 1. 已购买附件（mod=attachment）：SalePrice = null
    /// 2. 未购买附件（attachpay）：SalePrice > 0
    /// </summary>
    private ContentElement? ParseReplyAttachmentSpan(string spanTag, string fullHtmlContent)
    {
        try
        {
            // 支持两种链接格式：
            // 1. 已购买：href="...mod=attachment..."
            // 2. 未购买：href="...attachpay..."
            var linkMatch = Regex.Match(spanTag, @"<a[^>]*href=""([^""]*(?:mod=attachment|attachpay)[^""]*)""[^>]*>([^<]+)</a>", RegexOptions.IgnoreCase | RegexOptions.Singleline);

            if (!linkMatch.Success)
                return null;

            var downloadUrl = HtmlDecode(linkMatch.Groups[1].Value.Trim());
            var fileName = HtmlDecode(linkMatch.Groups[2].Value.Trim());

            if (string.IsNullOrEmpty(downloadUrl) || string.IsNullOrEmpty(fileName))
            {
                Debug.WriteLine("⚠️ 回帖附件容器解析：缺少下载URL或文件名");
                return null;
            }

            //  新增：区分两种附件类型
            bool isPaidAttachment = downloadUrl.Contains("attachpay");

            // 提取文件大小和下载次数
            // 已购买：(大小, 下载次数: X)
            // 未购买：(...下载次数: X, 售价: Y PB币)
            var sizeMatch = Regex.Match(spanTag, @"\(([^,]+),\s*下载次数:\s*(\d+)", RegexOptions.IgnoreCase);
            var fileSize = "";
            var downloadCount = "";

            if (sizeMatch.Success)
            {
                fileSize = sizeMatch.Groups[1].Value.Trim();  // e.g., "459.47 KB"
                downloadCount = sizeMatch.Groups[2].Value.Trim();  // e.g., "19009"
                Debug.WriteLine($" 回帖附件容器: 文件={fileName}, 大小={fileSize}, 下载={downloadCount}次");
            }

            // 构建文件大小显示：大小 (下载次数)
            string fileSizeDisplay = fileSize;
            if (!string.IsNullOrEmpty(downloadCount))
            {
                fileSizeDisplay = $"{fileSize} ({downloadCount}次)";
            }

            //  新增：从span中提取附件ID，并从隐藏菜单中提取上传时间
            string? uploadTime = null;
            string? attachmentId = null;
            var idMatch = Regex.Match(spanTag, @"id=""attach_(\d+)""", RegexOptions.IgnoreCase);
            if (idMatch.Success)
            {
                attachmentId = idMatch.Groups[1].Value;
                if (!string.IsNullOrEmpty(fullHtmlContent))
                {
                    uploadTime = ExtractReplyUploadTimeFromHiddenMenu(fullHtmlContent, attachmentId);
                }
            }

            //  新增：提取销售价格（仅未购买附件）
            int? salePrice = null;
            if (isPaidAttachment)
            {
                // 格式：售价: 1 PB币 或 售价:1PB币
                var priceMatch = Regex.Match(spanTag, @"售价:\s*(\d+)\s*PB币", RegexOptions.IgnoreCase);
                if (priceMatch.Success)
                {
                    if (int.TryParse(priceMatch.Groups[1].Value, out int price))
                    {
                        salePrice = price;
                        Debug.WriteLine($" 回帖未购买附件: {fileName}, 售价={price} PB币");
                    }
                }
            }

            return new ContentElement
            {
                Type = ContentElementType.Attachment,
                Url = downloadUrl,
                FileName = fileName,
                FileSize = fileSizeDisplay,
                Description = ExtractAttachmentDescription(spanTag),
                UploadTime = uploadTime,
                AttachmentId = attachmentId,
                SalePrice = salePrice,  //  null = 已购买，> 0 = 未购买
                HorizontalGroupId = null  //  回帖附件不需要水平分组
            };
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 回帖附件容器解析错误: {ex.Message}");
        }

        return null;
    }

    /// <summary>
    ///  新增：从隐藏的附件菜单中提取回帖附件的上传日期
    /// 查找格式：&lt;div class="y"&gt;2025-12-17 23:18 上传&lt;/div&gt;
    /// </summary>
    private string? ExtractReplyUploadTimeFromHiddenMenu(string htmlContent, string attachmentId)
    {
        try
        {
            // 构建隐藏菜单的ID模式：attach_4238522_menu
            var menuPattern = $@"<div[^>]*id=""attach_{Regex.Escape(attachmentId)}_menu""[^>]*>.*?<div[^>]*class=""[^""]*\by\b[^""]*""[^>]*>([^<]*上传[^<]*)</div>";
            var match = Regex.Match(htmlContent, menuPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);

            if (match.Success)
            {
                var uploadTime = match.Groups[1].Value.Trim();
                // 移除末尾的 "上传" 字符，只保留时间戳
                uploadTime = Regex.Replace(uploadTime, @"\s*上传\s*$", "", RegexOptions.IgnoreCase).Trim();
                Debug.WriteLine($" 从隐藏菜单提取回帖上传时间: {uploadTime}");
                return uploadTime;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 从隐藏菜单提取回帖上传时间错误: {ex.Message}");
        }

        return null;
    }

    /// <summary>
    ///  新增：从回帖的 pattl 容器中提取附件
    /// pattl 容器结构：<div class="pattl">...<dl class="tattl">...<a href="...">文件名</a>...<em>(大小, 下载次数)</em>...</dl></div>
    /// </summary>
    private List<ContentElement>? ExtractReplyPattlAttachments(string postHtml)
    {
        var attachments = new List<ContentElement>();

        try
        {
            // 查找 <div class="pattl">...</div> 容器
            var pattlPattern = @"<div[^>]*class=""pattl""[^>]*>(.*?)</div>(.*?)comment";
            var pattlMatches = Regex.Matches(postHtml, pattlPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);

            if (pattlMatches.Count == 0)
            {
                Debug.WriteLine("ℹ️ 回帖中未找到 pattl 容器，可能没有附件");
                return null;
            }

            foreach (Match pattlMatch in pattlMatches)
            {
                var pattlContent = pattlMatch.Value;

                // 移除 <ignore_js_op> 标签包装（这些标签会破坏 <dl> 块的完整性）
                pattlContent = Regex.Replace(pattlContent, @"</?ignore_js_op[^>]*>", "", RegexOptions.IgnoreCase);

                // 查找所有 <dl class="tattl">...</dl> 块
                var dlPattern = @"<dl[^>]*class=""[^""]*tattl[^""]*""[^>]*>(.*?)</dl>";
                var dlMatches = Regex.Matches(pattlContent, dlPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);

                if (dlMatches.Count == 0)
                {
                    Debug.WriteLine("ℹ️ pattl 容器中未找到 tattl 列表块");
                    continue;
                }

                foreach (Match dlMatch in dlMatches)
                {
                    var dlContent = dlMatch.Value;

                    // 查找所有 <dd>...</dd> 块（每个 <dd> 代表一个附件）
                    var ddPattern = @"<dd[^>]*>(.*?)</dd>";
                    var ddMatches = Regex.Matches(dlContent, ddPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);

                    if (ddMatches.Count == 0)
                    {
                        Debug.WriteLine("ℹ️ tattl 块中未找到 dd 元素");
                        continue;
                    }

                    foreach (Match ddMatch in ddMatches)
                    {
                        var ddContent = ddMatch.Value;

                        try
                        {
                            // 步骤1：提取第一个 <a> 标签（文件名和链接）
                            var linkPattern = @"<a[^>]*href=""([^""]*)""[^>]*>([^<]+)</a>";
                            var linkMatch = Regex.Match(ddContent, linkPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);

                            if (!linkMatch.Success)
                            {
                                continue;
                            }

                            var downloadUrl = HtmlDecode(linkMatch.Groups[1].Value.Trim());
                            var fileName = HtmlDecode(linkMatch.Groups[2].Value.Trim());

                            if (string.IsNullOrEmpty(downloadUrl) || string.IsNullOrEmpty(fileName))
                            {
                                continue;
                            }

                            // 步骤2：从 URL 中提取 aid 参数
                            var aidMatch = Regex.Match(downloadUrl, @"aid=([^&]+)", RegexOptions.IgnoreCase);

                            if (!aidMatch.Success)
                            {
                                Debug.WriteLine($"⚠️ 无法从 URL 中提取 aid 参数: {downloadUrl.Substring(0, Math.Min(60, downloadUrl.Length))}...");
                                continue;
                            }

                            var attachmentId = aidMatch.Groups[1].Value;

                            Debug.WriteLine($" 提取回帖 pattl 附件: {fileName}, URL={downloadUrl.Substring(0, Math.Min(80, downloadUrl.Length))}..., aid={attachmentId}");

                            // 步骤3：创建附件元素
                            var attachment = CreateReplyAttachmentElement(downloadUrl, attachmentId, fileName, ddContent);
                            if (attachment != null)
                            {
                                attachments.Add(attachment);
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"❌ 解析回帖 <dd> 块中的单个附件错误: {ex.Message}");
                            continue;
                        }
                    }
                }
            }

            if (attachments.Count > 0)
            {
                Debug.WriteLine($" 回帖 pattl 附件提取完成，共 {attachments.Count} 个");
                return attachments;
            }

            Debug.WriteLine("ℹ️ 回帖中未能提取到任何附件");
            return null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取回帖 pattl 附件错误: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    ///  新增：创建 pattl 格式的回帖附件元素
    /// 直接使用楼主的 CreatePattlAttachmentElement 逻辑
    /// </summary>
    private ContentElement? CreateReplyAttachmentElement(string downloadUrl, string attachmentId, string fileName, string ddContent)
    {
        try
        {
            //  步骤 1：判断链接类型决定是否已购买
            // 根据URL类型判断：这是帖子内部逻辑的直接应用
            bool isPaidAttachment = ddContent.Contains("购买");
            bool canDirectDownload = downloadUrl.Contains("mod=attachment");

            //付费附件需重新匹配URL
            if (isPaidAttachment)
            {
                var linkMatch = Regex.Match(ddContent, @"<a[^>]*href=""([^""]*)""[^>]*>购买</a>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                if (linkMatch.Success)
                {
                    downloadUrl = HtmlDecode(linkMatch.Groups[1].Value.Trim());

                    var aidMatch = Regex.Match(downloadUrl, @"aid=([^&]+)", RegexOptions.IgnoreCase);
                    if (aidMatch.Success)
                    {
                        attachmentId = aidMatch.Groups[1].Value;
                    }
                }
            }

            Debug.WriteLine($" pattl 附件链接分析: {fileName}, isPaid={isPaidAttachment}, canDownload={canDirectDownload}, URL={downloadUrl.Substring(0, Math.Min(60, downloadUrl.Length))}...");

            //  步骤 2：提取文件大小和下载次数
            // 真实结构：<p>1.12 KB, 下载次数: 1, 下载积分: PB币 -1 </p>
            // 注意：必须使用 <p[^>]*> 来正确匹配所有 <p> 标签及其属性
            // 并使用 [^<]+ 来精确匹配到第一个逗号前的内容，避免跨越多个 <p> 标签
            var sizeMatch = Regex.Match(ddContent, @"<p[^>]*>\s*([^<,]+?)\s*,\s*下载次数:\s*(\d+)", RegexOptions.IgnoreCase);

            var fileSize = "";
            var downloadCount = "";

            if (sizeMatch.Success)
            {
                fileSize = sizeMatch.Groups[1].Value.Trim();  // e.g., "1.12 KB"
                downloadCount = sizeMatch.Groups[2].Value.Trim();  // e.g., "1"
                Debug.WriteLine($" pattl 附件: 文件={fileName}, 大小={fileSize}, 下载={downloadCount}次");
            }
            else
            {
                Debug.WriteLine($"⚠️ 未能从 <p> 标签中提取文件大小，尝试从其他位置...");
                // 备选方案：尝试从 <em class="xg1"> 提取（以防某些页面有这种格式）
                var fallbackMatch = Regex.Match(ddContent, @"<em[^>]*class=""[^""]*xg1[^""]*""[^>]*>\s*\(([^,]+),\s*下载次数:\s*(\d+)\)", RegexOptions.IgnoreCase);
                if (fallbackMatch.Success)
                {
                    fileSize = fallbackMatch.Groups[1].Value.Trim();
                    downloadCount = fallbackMatch.Groups[2].Value.Trim();
                    Debug.WriteLine($" 从备选位置提取: 大小={fileSize}, 下载={downloadCount}次");
                }
            }

            // 构建文件大小显示
            string fileSizeDisplay = fileSize;
            if (!string.IsNullOrEmpty(downloadCount))
            {
                fileSizeDisplay = $"{fileSize} ({downloadCount}次)";
            }

            //  步骤 3：提取上传时间
            // 模式：<p class="y">2026-3-27 15:59 上传</p>
            var uploadTimeMatch = Regex.Match(ddContent, @"<p class=""y"">(.*?) 上传</p>", RegexOptions.IgnoreCase);

            var uploadTime = "";
            if (uploadTimeMatch.Success)
            {
                uploadTime = uploadTimeMatch.Groups[1].Value.Trim();
                // 移除末尾的 "上传" 字符，只保留时间戳
                uploadTime = Regex.Replace(uploadTime, @"\s*上传\s*$", "", RegexOptions.IgnoreCase).Trim();
                Debug.WriteLine($" 提取上传时间: {uploadTime}");
            }
            else
            {
                Debug.WriteLine($"⚠️ 未能从 <p> 标签中提取上传时间，尝试从其他位置...");
                // 备选方案：尝试从 <span class="y"> 提取（以防某些页面有这种格式）
                var fallbackMatch = Regex.Match(ddContent, @"<span class=""y"">(.*?) 上传</span>", RegexOptions.IgnoreCase);
                if (fallbackMatch.Success)
                {
                    uploadTime = fallbackMatch.Groups[1].Value.Trim();
                    // 移除末尾的 "上传" 字符，只保留时间戳
                    uploadTime = Regex.Replace(uploadTime, @"\s*上传\s*$", "", RegexOptions.IgnoreCase).Trim();
                    Debug.WriteLine($" 从备选位置提取上传时间: {uploadTime}");
                }
            }

            //  步骤 4：根据链接类型判断是否需要购买
            // 核心逻辑：与帖子内部逻辑一致
            int? salePrice = null;

            if (isPaidAttachment)
            {
                // 这是购买链接，需要从HTML中提取售价
                // 模式：售价: <strong>1 PB币</strong> 或 售价: 1 PB币
                var priceMatch = Regex.Match(ddContent, @"售价:\s*(?:<strong>)?(\d+)(?:</strong>)?\s*PB币", RegexOptions.IgnoreCase);
                if (priceMatch.Success && int.TryParse(priceMatch.Groups[1].Value, out int price))
                {
                    salePrice = price;
                    Debug.WriteLine($" pattl 付费附件（需要购买）: 文件={fileName}, 售价={price} PB币");
                }
                else
                {
                    // 如果找不到价格但是有购买链接，默认设为1（防止漏掉付费附件）
                    salePrice = 1;
                    Debug.WriteLine($"⚠️ 付费附件但未找到价格，默认=1 PB币: {fileName}");
                }
            }
            else if (canDirectDownload)
            {
                // 这是直接下载链接，说明可以下载（无论免费还是已购买）
                salePrice = null;
                Debug.WriteLine($" pattl 可下载附件（免费或已购买）: {fileName}");
            }

            return new ContentElement
            {
                Type = ContentElementType.Attachment,
                Url = downloadUrl,
                FileName = fileName,
                FileSize = fileSizeDisplay,
                Description = ExtractAttachmentDescription(ddContent),
                UploadTime = uploadTime,
                AttachmentId = attachmentId,
                SalePrice = salePrice,  //  null = 可下载，> 0 = 需要购买
                DownloadCount = int.TryParse(downloadCount, out var count) ? count : 0,
                HorizontalGroupId = null  // 回帖附件不需要横向分组
            };
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 创建 pattl 附件元素错误: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// ✅ 新增：从回帖HTML中提取评分URL
    /// 评分按钮格式：<a href="javascript:;" onclick="showWindow('rate', 'forum.php?mod=misc&action=rate&tid=2068108&pid=57924204'..."
    /// </summary>
    private string? ExtractRatingUrl(string postHtml)
    {
        try
        {
            // 匹配评分URL，从 onclick 属性中提取
            // 格式: onclick="showWindow('rate', 'forum.php?mod=misc&action=rate&tid=2068108&pid=57924204'..."
            var pattern = @"onclick=""showWindow\s*\(\s*'rate'\s*,\s*'([^']+)'";
            var match = Regex.Match(postHtml, pattern, RegexOptions.IgnoreCase);

            if (match.Success)
            {
                var ratingUrl = HtmlDecode(match.Groups[1].Value.Trim());
                Debug.WriteLine($"✅ 提取评分URL: {ratingUrl}");
                return ratingUrl;
            }

            Debug.WriteLine($"⚠️ 未能从HTML中提取评分URL");
            return null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取评分URL错误: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// ✅ 新增：从回帖HTML中提取编辑URL
    /// 编辑按钮格式：<a class="editp" href="forum.php?mod=post&action=edit&fid=16&tid=2069511&pid=57955816&page=1">编辑</a>
    /// </summary>
    private string? ExtractEditUrl(string postHtml)
    {
        try
        {
            // 匹配编辑按钮，从 href 属性中提取 URL
            // 格式: <a class="editp" href="forum.php?mod=post&action=edit&fid=16&tid=2069511&pid=57955816&page=1">编辑</a>
            var pattern = @"<a\s+class=""editp""[^>]*href=""([^""]+)""[^>]*>";
            var match = Regex.Match(postHtml, pattern, RegexOptions.IgnoreCase);

            if (match.Success)
            {
                var editUrl = HtmlDecode(match.Groups[1].Value.Trim());
                Debug.WriteLine($"✅ 提取编辑URL: {editUrl}");
                return editUrl;
            }

            Debug.WriteLine($"⚠️ 未能从HTML中提取编辑URL");
            return null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取编辑URL错误: {ex.Message}");
            return null;
        }
    }
}
