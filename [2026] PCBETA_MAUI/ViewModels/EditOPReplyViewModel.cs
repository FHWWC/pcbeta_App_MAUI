using CommunityToolkit.Mvvm.Input;
using PCBetaMAUI.Models;
using PCBetaMAUI.Services;
using PCBetaMAUI.Views;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using static PCBetaMAUI.Services.ApiService;

namespace PCBetaMAUI.ViewModels;

/// <summary>
/// 编辑楼主发帖页面 ViewModel
/// 处理楼主（原始发帖人）的帖子编辑业务逻辑
/// 使用传统的 INotifyPropertyChanged 而不是 ObservableObject
/// </summary>
public class EditOPReplyViewModel : INotifyPropertyChanged
{
    private readonly ApiService _apiService;
    
    // 基本参数
    private string _boardId = string.Empty;
    private string _threadId = string.Empty;
    private string _postId = string.Empty;
    private string _boardName = string.Empty;
    private string _threadTitle = string.Empty;
    private string _postContent = string.Empty;
    private string _originalContent = string.Empty;
    private int _characterCount;
    private int _threadTitleCharCount;
    private bool _isSubmitEnabled;
    private bool _isLoading = true;

    // 编辑特有参数
    private string _formhash = string.Empty;
    private string _uid = string.Empty;
    private string _hash = string.Empty;
    private string _posttime = string.Empty;
    private string _typeId = "0";

    // ✅ 主题分类选项
    private List<(string id, string name)> _typeIdOptions = new();
    private List<(string id, string name)> _readpermOptions = new();

    // ✅ 额外选项参数（10个）
    private string _selectedTypeId = "0";
    private string _replycreditTimes = "1";
    private string _replycreditExtcredits = "0";
    private string _replycreditMembertimes = "1";
    private string _replycreditRandom = "100";
    private string _readperm = "";
    private string _price = "";
    private bool _hiddenreplies = false;
    private bool _ordertype = false;
    private bool _allownoticeauthor = true;
    private bool _usesig = true;
    private bool _isPollPost;
    private bool _isRewardPost;
    private string _rewardPrice = "10";
    private string _rewardPriceAfterTax = "11";
    private int _minimumRewardPrice = 10;
    private string _rewardPriceHint = string.Empty;
    private string _rewardTimeoutHint = string.Empty;
    private string _rewardPriceValidationMessage = string.Empty;
    private bool _isDebatePost;
    private string _affirmPoint = string.Empty;
    private string _negaPoint = string.Empty;
    private DateTime _debateEndDate = DateTime.Today.AddDays(7);
    private TimeSpan _debateEndTime = new(23, 59, 0);
    private string _umpire = string.Empty;
    private string _umpireValidationMessage = string.Empty;
    private bool _isUmpireValid;
    private bool _isCheckingUmpire;
    private string _checkedUmpire = string.Empty;
    private string _pollMaxChoices = "1";
    private string _pollExpiration = string.Empty;
    private bool _pollVisibility;
    private bool _pollOvert;
    private bool _canAddPollOption = true;
    private string _pollPage = "1";
    private string _pollUploadAlbum = string.Empty;
    private string _pollNewAlbum = string.Empty;
    private readonly List<string> _unusedAttachmentIds = new();
    private const int MaxPollOptions = 30;

    public ObservableCollection<UploadedFileInfo> UploadedImages { get; }
    public ObservableCollection<UploadedFileInfo> UploadedAttachments { get; }
    public ObservableCollection<NewThreadPollOption> PollOptions { get; } = new();

    public bool IsPollPost
    {
        get => _isPollPost;
        private set => SetProperty(ref _isPollPost, value);
    }

    public bool IsDebatePost
    {
        get => _isDebatePost;
        private set => SetProperty(ref _isDebatePost, value);
    }

    public string AffirmPoint
    {
        get => _affirmPoint;
        set => SetProperty(ref _affirmPoint, value);
    }

    public string NegaPoint
    {
        get => _negaPoint;
        set => SetProperty(ref _negaPoint, value);
    }

    public DateTime DebateEndDate
    {
        get => _debateEndDate;
        set => SetProperty(ref _debateEndDate, value);
    }

    public TimeSpan DebateEndTime
    {
        get => _debateEndTime;
        set => SetProperty(ref _debateEndTime, value);
    }

    public string Umpire
    {
        get => _umpire;
        set
        {
            if (SetProperty(ref _umpire, value))
            {
                var username = value?.Trim() ?? string.Empty;
                if (string.IsNullOrEmpty(username))
                {
                    IsUmpireValid = true;
                    UmpireValidationMessage = string.Empty;
                    _checkedUmpire = string.Empty;
                }
                else if (!string.Equals(username, _checkedUmpire, StringComparison.Ordinal))
                {
                    IsUmpireValid = false;
                    UmpireValidationMessage = string.Empty;
                }
            }
        }
    }

    public string UmpireValidationMessage
    {
        get => _umpireValidationMessage;
        private set => SetProperty(ref _umpireValidationMessage, value);
    }

    public bool IsUmpireValid
    {
        get => _isUmpireValid;
        private set => SetProperty(ref _isUmpireValid, value);
    }

    public bool IsCheckingUmpire
    {
        get => _isCheckingUmpire;
        private set => SetProperty(ref _isCheckingUmpire, value);
    }

    public string RewardPriceHint
    {
        get => _rewardPriceHint;
        private set => SetProperty(ref _rewardPriceHint, value);
    }

    public string RewardTimeoutHint
    {
        get => _rewardTimeoutHint;
        private set => SetProperty(ref _rewardTimeoutHint, value);
    }

    public bool IsRewardPost
    {
        get => _isRewardPost;
        private set => SetProperty(ref _isRewardPost, value);
    }

    public string RewardPrice
    {
        get => _rewardPrice;
        set
        {
            if (SetProperty(ref _rewardPrice, value))
                UpdateRewardPricePreview();
        }
    }

    public string RewardPriceAfterTax
    {
        get => _rewardPriceAfterTax;
        private set => SetProperty(ref _rewardPriceAfterTax, value);
    }

    public string RewardPriceValidationMessage
    {
        get => _rewardPriceValidationMessage;
        private set => SetProperty(ref _rewardPriceValidationMessage, value);
    }

    public string PollMaxChoices
    {
        get => _pollMaxChoices;
        set => SetProperty(ref _pollMaxChoices, value);
    }

    public string PollExpiration
    {
        get => _pollExpiration;
        set => SetProperty(ref _pollExpiration, value);
    }

    public bool PollVisibility
    {
        get => _pollVisibility;
        set => SetProperty(ref _pollVisibility, value);
    }

    public bool PollOvert
    {
        get => _pollOvert;
        set => SetProperty(ref _pollOvert, value);
    }

    public bool CanAddPollOption
    {
        get => _canAddPollOption;
        private set => SetProperty(ref _canAddPollOption, value);
    }

    // 绑定属性
    public string PostContent
    {
        get => _postContent;
        set
        {
            if (SetProperty(ref _postContent, value))
            {
                CharacterCount = value?.Length ?? 0;
                UpdateSubmitButtonState();
            }
        }
    }

    public string OriginalContent
    {
        get => _originalContent;
        set => SetProperty(ref _originalContent, value);
    }

    public int CharacterCount
    {
        get => _characterCount;
        set => SetProperty(ref _characterCount, value);
    }

    public int ThreadTitleCharCount
    {
        get => _threadTitleCharCount;
        set => SetProperty(ref _threadTitleCharCount, value);
    }

    public bool IsSubmitEnabled
    {
        get => _isSubmitEnabled;
        set => SetProperty(ref _isSubmitEnabled, value);
    }

    public string ThreadTitle
    {
        get => _threadTitle;
        set
        {
            if (SetProperty(ref _threadTitle, value))
            {
                ThreadTitleCharCount = value?.Length ?? 0;
                UpdateSubmitButtonState();
            }
        }
    }

    public string BoardName
    {
        get => _boardName;
        set => SetProperty(ref _boardName, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public string BoardId
    {
        get => _boardId;
        set => SetProperty(ref _boardId, value);
    }

    public string ThreadId
    {
        get => _threadId;
        set => SetProperty(ref _threadId, value);
    }

    public string PostId
    {
        get => _postId;
        set => SetProperty(ref _postId, value);
    }
    public string Posttime
    {
        get => _posttime;
        set => SetProperty(ref _posttime, value);
    }

    public string TypeId
    {
        get => _typeId;
        set => SetProperty(ref _typeId, value);
    }

    public List<(string id, string name)> TypeIdOptions
    {
        get => _typeIdOptions;
        set => SetProperty(ref _typeIdOptions, value);
    }

    public List<(string id, string name)> ReadpermOptions
    {
        get => _readpermOptions;
        set => SetProperty(ref _readpermOptions, value);
    }

    public string SelectedTypeId
    {
        get => _selectedTypeId;
        set
        {
            if (SetProperty(ref _selectedTypeId, value))
            {
                UpdateSubmitButtonState();
            }
        }
    }

    public string ReplycreditTimes
    {
        get => _replycreditTimes;
        set => SetProperty(ref _replycreditTimes, value);
    }

    public string ReplycreditExtcredits
    {
        get => _replycreditExtcredits;
        set => SetProperty(ref _replycreditExtcredits, value);
    }

    public string ReplycreditMembertimes
    {
        get => _replycreditMembertimes;
        set => SetProperty(ref _replycreditMembertimes, value);
    }

    public string ReplycreditRandom
    {
        get => _replycreditRandom;
        set => SetProperty(ref _replycreditRandom, value);
    }

    public string Readperm
    {
        get => _readperm;
        set => SetProperty(ref _readperm, value);
    }

    public string Price
    {
        get => _price;
        set => SetProperty(ref _price, value);
    }

    public bool Hiddenreplies
    {
        get => _hiddenreplies;
        set => SetProperty(ref _hiddenreplies, value);
    }

    public bool Ordertype
    {
        get => _ordertype;
        set => SetProperty(ref _ordertype, value);
    }

    public bool Allownoticeauthor
    {
        get => _allownoticeauthor;
        set => SetProperty(ref _allownoticeauthor, value);
    }

    public bool Usesig
    {
        get => _usesig;
        set => SetProperty(ref _usesig, value);
    }

    // 命令
    public IAsyncRelayCommand PickImageCommand { get; }
    public IAsyncRelayCommand PickAttachmentCommand { get; }
    public IAsyncRelayCommand<UploadedFileInfo> DeleteImageCommand { get; }
    public IAsyncRelayCommand<UploadedFileInfo> DeleteAttachmentCommand { get; }
    public IAsyncRelayCommand<UploadedFileInfo> InsertImageCommand { get; }
    public IAsyncRelayCommand<UploadedFileInfo> InsertAttachmentCommand { get; }
    public IAsyncRelayCommand SubmitEditCommand { get; }
    public IAsyncRelayCommand CheckUmpireCommand { get; }
    public IAsyncRelayCommand CancelCommand { get; }
    public IRelayCommand AddPollOptionCommand { get; }
    public IRelayCommand<NewThreadPollOption> MovePollOptionUpCommand { get; }
    public IRelayCommand<NewThreadPollOption> MovePollOptionDownCommand { get; }
    public IAsyncRelayCommand<NewThreadPollOption> PickPollOptionImageCommand { get; }
    public IRelayCommand<NewThreadPollOption> RemovePollOptionImageCommand { get; }
    public IRelayCommand<NewThreadPollOption> RemovePollOptionCommand { get; }

    /// <summary>
    /// 无参构造函数 - 用于 XAML 数据绑定和 Shell 导航
    /// </summary>
    public EditOPReplyViewModel() : this(new ApiService(), "", "", "", "")
    {
    }

    public EditOPReplyViewModel(ApiService apiService, string boardId, string threadId, string postId, string boardName)
    {
        _apiService = apiService;
        _boardId = boardId;
        _threadId = threadId;
        _postId = postId;
        _boardName = boardName;

        UploadedImages = new ObservableCollection<UploadedFileInfo>();
        UploadedAttachments = new ObservableCollection<UploadedFileInfo>();

        // 初始化命令
        PickImageCommand = new AsyncRelayCommand(OnPickImageAsync);
        PickAttachmentCommand = new AsyncRelayCommand(OnPickAttachmentAsync);
        DeleteImageCommand = new AsyncRelayCommand<UploadedFileInfo>(OnDeleteImageAsync);
        DeleteAttachmentCommand = new AsyncRelayCommand<UploadedFileInfo>(OnDeleteAttachmentAsync);
        InsertImageCommand = new AsyncRelayCommand<UploadedFileInfo>(OnInsertImageAsync);
        InsertAttachmentCommand = new AsyncRelayCommand<UploadedFileInfo>(OnInsertAttachmentAsync);
        SubmitEditCommand = new AsyncRelayCommand(OnSubmitEditAsync);
        CheckUmpireCommand = new AsyncRelayCommand(CheckUmpireAsync);
        CancelCommand = new AsyncRelayCommand(OnCancelAsync);
        AddPollOptionCommand = new RelayCommand(AddPollOption);
        MovePollOptionUpCommand = new RelayCommand<NewThreadPollOption>(MovePollOptionUp);
        MovePollOptionDownCommand = new RelayCommand<NewThreadPollOption>(MovePollOptionDown);
        PickPollOptionImageCommand = new AsyncRelayCommand<NewThreadPollOption>(OnPickPollOptionImageAsync);
        RemovePollOptionImageCommand = new RelayCommand<NewThreadPollOption>(RemovePollOptionImage);
        RemovePollOptionCommand = new RelayCommand<NewThreadPollOption>(RemovePollOption);

        UpdateSubmitButtonState();
    }

    /// <summary>
    /// 初始化编辑页面信息
    /// </summary>
    public void Initialize(string boardId, string threadId, string postId, string boardName, string threadTitle)
    {
        BoardId = boardId;
        ThreadId = threadId;
        PostId = postId.Replace("post_","");
        BoardName = boardName;
        ThreadTitle = threadTitle;

        Debug.WriteLine($"✅ EditOPReplyViewModel 初始化: fid={boardId}, tid={threadId}, pid={postId}");
    }

    /// <summary>
    /// 异步加载编辑页面数据
    /// </summary>
    public async Task LoadEditPageDataAsync()
    {
        try
        {
            IsLoading = true;
            Debug.WriteLine($"📄 开始加载编辑页面数据: fid={BoardId}, tid={ThreadId}, pid={PostId}");

            if (string.IsNullOrEmpty(BoardId) || string.IsNullOrEmpty(ThreadId) || string.IsNullOrEmpty(PostId))
            {
                Debug.WriteLine("⚠️ 参数不完整，无法加载编辑页面");
                return;
            }

            var editUrl = $"https://bbs.pcbeta.com/forum.php?mod=post&action=edit&fid={BoardId}&tid={ThreadId}&pid={PostId}&inajax=1";
            Debug.WriteLine($"📝 编辑页面URL: {editUrl}");

            var pageHtml = await _apiService.GetPageHtmlAsync(editUrl);

            if (string.IsNullOrEmpty(pageHtml))
            {
                Debug.WriteLine("❌ 无法获取编辑页面HTML");
                await ShowErrorAlert("加载失败", "无法加载编辑页面");
                return;
            }

            if (ApiService.TryExtractAlertMessage(pageHtml, out var alertMessage))
            {
                Debug.WriteLine($"⚠️ 编辑页面返回提示信息: {alertMessage}");
                await ShowErrorAlert("编辑提示", alertMessage);
                await GoBackAsync();
                return;
            }

            // 从HTML中提取关键数据
            _formhash = ExtractFormHashFromHtml(pageHtml);
            _uid = ExtractUidFromHtml(pageHtml);
            _hash = ExtractHashFromHtml(pageHtml);

            await ParsePollDataFromHtmlAsync(pageHtml);

            Posttime = ExtractPostTimeFromHtml(pageHtml);
            var originalContent = ExtractMessageFromHtml(pageHtml);
            var subject = ExtractSubjectFromHtml(pageHtml);
            var extractedTypeId = ExtractTypeIdFromHtml(pageHtml);

            Debug.WriteLine($"✅ 提取的数据:");
            Debug.WriteLine($"   - formhash: {_formhash}");
            Debug.WriteLine($"   - posttime: {Posttime}");
            Debug.WriteLine($"   - subject: {subject}");
            Debug.WriteLine($"   - typeid: {extractedTypeId}");

            // 设置原始内容和编辑内容
            OriginalContent = originalContent;
            PostContent = originalContent;
            
            // 设置标题
            if (!string.IsNullOrEmpty(subject))
            {
                ThreadTitle = subject;
            }

            // 设置主题分类
            if (!string.IsNullOrEmpty(extractedTypeId))
            {
                SelectedTypeId = extractedTypeId;
                TypeId = extractedTypeId;
                Debug.WriteLine($"✅ 设置主题分类: {extractedTypeId}");
            }

            ParseExtraParametersFromHtml(pageHtml);
            ParseTypeIdOptionsFromHtml(pageHtml);
            ParseReadpermOptionsFromHtml(pageHtml);
            await LoadExistingAttachmentsAsync(pageHtml);

            Debug.WriteLine("✅ 编辑页面数据加载完成");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 加载编辑页面数据失败: {ex.Message}\n{ex.StackTrace}");
            await ShowErrorAlert("加载失败", $"加载编辑页面数据失败: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task ParsePollDataFromHtmlAsync(string html)
    {
        try
        {
            IsRewardPost = System.Text.RegularExpressions.Regex.IsMatch(
                html,
                "<input\\b(?=[^>]*\\btype\\s*=\\s*['\\\"]hidden['\\\"])(?=[^>]*\\bname\\s*=\\s*['\\\"]special['\\\"])(?=[^>]*\\bvalue\\s*=\\s*['\\\"]3['\\\"])[^>]*>",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            IsDebatePost = System.Text.RegularExpressions.Regex.IsMatch(
                html,
                "<input\\b(?=[^>]*\\btype\\s*=\\s*['\\\"]hidden['\\\"])(?=[^>]*\\bname\\s*=\\s*['\\\"]special['\\\"])(?=[^>]*\\bvalue\\s*=\\s*['\\\"]5['\\\"])[^>]*>",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (IsDebatePost)
                ParseDebateParametersFromHtml(html);

            if (IsRewardPost)
            {
                var panelMatch = System.Text.RegularExpressions.Regex.Match(
                    html,
                    @"<div\b(?=[^>]*\bclass\s*=\s*[""'][^""']*\bexfm\b[^""']*[""'])[^>]*>(?<content>.*?)</div\s*>",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
                var rewardPanel = panelMatch.Success ? panelMatch.Groups["content"].Value : html;
                var rewardPriceMatch = System.Text.RegularExpressions.Regex.Match(
                    rewardPanel,
                    "<input\\b(?=[^>]*\\bname\\s*=\\s*['\\\"]rewardprice['\\\"])(?<attrs>[^>]*)>",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                var rewardValueMatch = System.Text.RegularExpressions.Regex.Match(
                    rewardPriceMatch.Groups["attrs"].Value,
                    "\\bvalue\\s*=\\s*(['\\\"])(?<value>.*?)\\1",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
                if (rewardValueMatch.Success)
                {
                    var originalPrice = System.Net.WebUtility.HtmlDecode(rewardValueMatch.Groups["value"].Value);
                    _minimumRewardPrice = int.TryParse(originalPrice, out var parsedPrice) ? parsedPrice : 10;
                    RewardPrice = originalPrice;
                }

                var rewardHints = System.Text.RegularExpressions.Regex.Matches(
                    rewardPanel,
                    @"<p\b(?=[^>]*\bclass\s*=\s*[""'][^""']*\bmtn\b[^""']*\bxg1\b[^""']*[""'])[^>]*>(?<text>.*?)</p\s*>",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
                RewardPriceHint = rewardHints.Count > 0 ? ExtractHtmlText(rewardHints[0].Groups["text"].Value) : string.Empty;
                RewardTimeoutHint = rewardHints.Count > 1 ? ExtractHtmlText(rewardHints[1].Groups["text"].Value) : string.Empty;

                if (!rewardValueMatch.Success)
                    UpdateRewardPricePreview();
            }

            IsPollPost = System.Text.RegularExpressions.Regex.IsMatch(
                html,
                "<input\\b(?=[^>]*\\btype\\s*=\\s*['\\\"]hidden['\\\"])(?=[^>]*\\bname\\s*=\\s*['\\\"]polls['\\\"])(?=[^>]*\\bvalue\\s*=\\s*['\\\"]yes['\\\"])[^>]*>",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            PollOptions.Clear();
            if (!IsPollPost)
            {
                Debug.WriteLine("ℹ️ 当前编辑帖子不是投票帖");
                return;
            }

            var optionMatches = System.Text.RegularExpressions.Regex.Matches(
                html,
                "<input\\b(?=[^>]*\\bname\\s*=\\s*['\\\"]polloption\\[(?<id>\\d+)\\]['\\\"])(?<attrs>[^>]*)>",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            foreach (System.Text.RegularExpressions.Match optionMatch in optionMatches)
            {
                var optionId = optionMatch.Groups["id"].Value;
                var attributes = optionMatch.Groups["attrs"].Value;
                var valueMatch = System.Text.RegularExpressions.Regex.Match(
                    attributes,
                    "\\bvalue\\s*=\\s*(['\\\"])(?<value>.*?)\\1",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
                var option = new NewThreadPollOption
                {
                    OptionId = optionId,
                    Text = valueMatch.Success ? System.Net.WebUtility.HtmlDecode(valueMatch.Groups["value"].Value) : string.Empty,
                    DisplayOrder = ExtractPollValue(html, $"displayorder\\[{System.Text.RegularExpressions.Regex.Escape(optionId)}\\]") ?? "0"
                };

                option.PollImageAid = ExtractPollValue(html, $"pollimage\\[{System.Text.RegularExpressions.Regex.Escape(optionId)}\\]") ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(option.PollImageAid))
                {
                    var imageUrl = ExtractPollImageUrl(html, optionId);
                    option.PollImageUrl = imageUrl ?? string.Empty;
                    option.PollImageSource = await ImageDataLoader.LoadAsync(option.PollImageUrl);
                }

                PollOptions.Add(option);
            }

            PollMaxChoices = ExtractPollValue(html, "maxchoices") ?? "1";
            PollExpiration = ExtractPollValue(html, "expiration") ?? string.Empty;
            PollVisibility = ExtractPollCheckbox(html, "visibilitypoll");
            PollOvert = ExtractPollCheckbox(html, "overt");
            _pollPage = ExtractPollValue(html, "page") ?? "1";
            _pollUploadAlbum = ExtractSelectedPollValue(html, "uploadalbum") ?? ExtractPollValue(html, "uploadalbum") ?? string.Empty;
            _pollNewAlbum = ExtractPollValue(html, "newalbum") ?? "请输入相册名称";
            _unusedAttachmentIds.Clear();
            var unusedMatches = System.Text.RegularExpressions.Regex.Matches(
                html,
                "<input\\b(?=[^>]*\\bname\\s*=\\s*['\\\"]unused\\[\\]['\\\"])[^>]*\\bvalue\\s*=\\s*(['\\\"])(?<value>.*?)\\1[^>]*>",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
            foreach (System.Text.RegularExpressions.Match unusedMatch in unusedMatches)
                _unusedAttachmentIds.Add(System.Net.WebUtility.HtmlDecode(unusedMatch.Groups["value"].Value));
            CanAddPollOption = PollOptions.Count < MaxPollOptions;
            Debug.WriteLine($"✅ 投票帖解析完成: {PollOptions.Count} 个已有选项");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 解析编辑投票数据失败: {ex.Message}");
        }
    }

    private void ParseDebateParametersFromHtml(string html)
    {
        try
        {
            var panelStart = System.Text.RegularExpressions.Regex.Match(
                html,
                @"<div\b(?=[^>]*\bclass\s*=\s*[""'][^""']*\bexfm\b[^""']*[""'])[^>]*>",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var panel = panelStart.Success ? ExtractDivPanel(html, panelStart) : html;

            AffirmPoint = ExtractTextAreaValue(panel, "affirmpoint");
            NegaPoint = ExtractTextAreaValue(panel, "negapoint");
            Umpire = ExtractInputValue(panel, "umpire");
            _checkedUmpire = Umpire.Trim();
            IsUmpireValid = true;
            UmpireValidationMessage = string.Empty;

            var endTime = ExtractInputValue(panel, "endtime");
            if (DateTime.TryParseExact(endTime, "yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var parsedEndTime))
            {
                DebateEndDate = parsedEndTime.Date;
                DebateEndTime = parsedEndTime.TimeOfDay;
            }

            Debug.WriteLine($"✅ 辩论帖设置已加载: 正方字数={AffirmPoint.Length}, 反方字数={NegaPoint.Length}, 裁判={Umpire}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 解析编辑辩论数据失败: {ex.Message}");
        }
    }

    private static string ExtractDivPanel(string html, System.Text.RegularExpressions.Match openingTag)
    {
        var divTags = System.Text.RegularExpressions.Regex.Matches(
            html,
            @"</?div\b[^>]*>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var depth = 1;
        foreach (System.Text.RegularExpressions.Match tag in divTags)
        {
            if (tag.Index < openingTag.Index + openingTag.Length)
                continue;

            if (tag.Value.StartsWith("</", StringComparison.Ordinal))
                depth--;
            else if (!tag.Value.EndsWith("/>", StringComparison.Ordinal))
                depth++;

            if (depth == 0)
                return html.Substring(openingTag.Index + openingTag.Length, tag.Index - openingTag.Index - openingTag.Length);
        }

        return string.Empty;
    }

    private static string ExtractTextAreaValue(string html, string name)
    {
        var match = System.Text.RegularExpressions.Regex.Match(
            html,
            $"<textarea\\b(?=[^>]*\\bname\\s*=\\s*['\\\"]{System.Text.RegularExpressions.Regex.Escape(name)}['\\\"])[^>]*>(?<value>.*?)</textarea\\s*>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
        return match.Success ? System.Net.WebUtility.HtmlDecode(match.Groups["value"].Value).Trim() : string.Empty;
    }

    private static string ExtractInputValue(string html, string name)
    {
        var inputMatch = System.Text.RegularExpressions.Regex.Match(
            html,
            $"<input\\b(?=[^>]*\\bname\\s*=\\s*['\\\"]{System.Text.RegularExpressions.Regex.Escape(name)}['\\\"])[^>]*>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
        if (!inputMatch.Success)
            return string.Empty;

        var valueMatch = System.Text.RegularExpressions.Regex.Match(
            inputMatch.Value,
            "\\bvalue\\s*=\\s*(['\\\"])(?<value>.*?)\\1",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
        return valueMatch.Success ? System.Net.WebUtility.HtmlDecode(valueMatch.Groups["value"].Value).Trim() : string.Empty;
    }

    private async Task CheckUmpireAsync()
    {
        var username = Umpire.Trim();
        if (string.IsNullOrWhiteSpace(username))
        {
            IsUmpireValid = true;
            UmpireValidationMessage = string.Empty;
            _checkedUmpire = string.Empty;
            return;
        }

        IsCheckingUmpire = true;
        IsUmpireValid = false;
        UmpireValidationMessage = "正在检查裁判用户名...";
        try
        {
            var (isValid, message) = await _apiService.CheckUserExistsAsync(username);
            IsUmpireValid = isValid;
            UmpireValidationMessage = message;
            _checkedUmpire = isValid ? username : string.Empty;
        }
        catch (Exception ex)
        {
            IsUmpireValid = false;
            _checkedUmpire = string.Empty;
            UmpireValidationMessage = "裁判用户名检查失败，请稍后重试";
            Debug.WriteLine($"❌ 检查裁判用户名失败: {ex.Message}");
        }
        finally
        {
            IsCheckingUmpire = false;
        }
    }

    private static string ExtractHtmlText(string html)
    {
        var text = System.Text.RegularExpressions.Regex.Replace(html, "<.*?>", string.Empty);
        return System.Net.WebUtility.HtmlDecode(text).Trim();
    }

    private void UpdateRewardPricePreview()
    {
        if (!int.TryParse(RewardPrice, out var price))
        {
            RewardPriceAfterTax = string.Empty;
            RewardPriceValidationMessage = string.IsNullOrWhiteSpace(RewardPrice) ? "请输入悬赏价格" : "填写无效";
            return;
        }

        if (price > 32767)
        {
            RewardPriceAfterTax = string.Empty;
            RewardPriceValidationMessage = "悬赏价格不能高于 32767";
            return;
        }

        if (price < _minimumRewardPrice)
        {
            RewardPriceAfterTax = string.Empty;
            RewardPriceValidationMessage = "不能降低悬赏积分";
            return;
        }

        if (price < 10)
        {
            RewardPriceAfterTax = string.Empty;
            RewardPriceValidationMessage = "悬赏价格不能低于 10";
            return;
        }

        RewardPriceAfterTax = Math.Ceiling(price + price * 0.02).ToString();
        RewardPriceValidationMessage = string.Empty;
    }

    private static string? ExtractPollValue(string html, string fieldNamePattern)
    {
        var match = System.Text.RegularExpressions.Regex.Match(
            html,
            $"<input\\b(?=[^>]*\\bname\\s*=\\s*['\\\"]{fieldNamePattern}['\\\"])(?<attrs>[^>]*)>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!match.Success)
            return null;

        var valueMatch = System.Text.RegularExpressions.Regex.Match(
            match.Groups["attrs"].Value,
            "\\bvalue\\s*=\\s*(['\\\"])(?<value>.*?)\\1",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
        return valueMatch.Success ? System.Net.WebUtility.HtmlDecode(valueMatch.Groups["value"].Value) : string.Empty;
    }

    private static string? ExtractSelectedPollValue(string html, string fieldName)
    {
        var selectMatch = System.Text.RegularExpressions.Regex.Match(
            html,
            $"<select\\b(?=[^>]*\\bname\\s*=\\s*['\\\"]{System.Text.RegularExpressions.Regex.Escape(fieldName)}['\\\"])[^>]*>(?<options>.*?)</select>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
        if (!selectMatch.Success)
            return null;

        var optionMatch = System.Text.RegularExpressions.Regex.Match(
            selectMatch.Groups["options"].Value,
            "<option\\b(?=[^>]*\\bselected(?:\\s*=\\s*['\\\"]selected['\\\"])?)(?<attrs>[^>]*)>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
        if (!optionMatch.Success)
            return null;

        var valueMatch = System.Text.RegularExpressions.Regex.Match(
            optionMatch.Groups["attrs"].Value,
            "\\bvalue\\s*=\\s*(['\\\"])(?<value>.*?)\\1",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
        return valueMatch.Success ? System.Net.WebUtility.HtmlDecode(valueMatch.Groups["value"].Value) : null;
    }

    private static string? ExtractPollImageUrl(string html, string optionId)
    {
        var aidPattern = System.Text.RegularExpressions.Regex.Escape(optionId);
        var match = System.Text.RegularExpressions.Regex.Match(
            html,
            $"<input\\b(?=[^>]*\\bname\\s*=\\s*['\\\"]pollimage\\[{aidPattern}\\]['\\\"])[^>]*>.*?<span\\b[^>]*id\\s*=\\s*['\\\"]poll_img_preview_\\d+_menu['\\\"][^>]*>(?<preview>.*?)</span>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
        if (!match.Success)
            return null;

        var imageMatch = System.Text.RegularExpressions.Regex.Match(
            match.Groups["preview"].Value,
            "<img\\b[^>]*\\bsrc\\s*=\\s*(['\\\"])(?<url>.*?)\\1",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
        if (!imageMatch.Success)
            return null;

        var imageUrl = System.Net.WebUtility.HtmlDecode(imageMatch.Groups["url"].Value);
        return Uri.TryCreate(imageUrl, UriKind.Absolute, out _)
            ? imageUrl
            : $"{ApiService.BaseUrl.TrimEnd('/')}/{imageUrl.TrimStart('/') }";
    }

    private static bool ExtractPollCheckbox(string html, string fieldName)
    {
        return System.Text.RegularExpressions.Regex.IsMatch(
            html,
            $"<input\\b(?=[^>]*\\btype\\s*=\\s*['\\\"]checkbox['\\\"])(?=[^>]*\\bname\\s*=\\s*['\\\"]{fieldName}['\\\"])(?=[^>]*\\bchecked(?:\\s*=\\s*['\\\"]checked['\\\"])?)[^>]*>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    private void AddPollOption()
    {
        if (!IsPollPost || PollOptions.Count >= MaxPollOptions)
            return;

        PollOptions.Add(new NewThreadPollOption());
        CanAddPollOption = PollOptions.Count < MaxPollOptions;
    }

    private void RemovePollOption(NewThreadPollOption? option)
    {
        if (option is null || !string.IsNullOrEmpty(option.OptionId))
            return;

        PollOptions.Remove(option);
        CanAddPollOption = PollOptions.Count < MaxPollOptions;
    }

    private void MovePollOptionUp(NewThreadPollOption? option)
    {
        var index = option is null ? -1 : PollOptions.IndexOf(option);
        if (index > 0)
        {
            PollOptions.Move(index, index - 1);
        }
    }

    private void MovePollOptionDown(NewThreadPollOption? option)
    {
        var index = option is null ? -1 : PollOptions.IndexOf(option);
        if (index >= 0 && index < PollOptions.Count - 1)
        {
            PollOptions.Move(index, index + 1);
        }
    }

    private async Task OnPickPollOptionImageAsync(NewThreadPollOption? option)
    {
        if (option is null || option.IsUploadingImage)
            return;

        if (!string.IsNullOrWhiteSpace(option.OptionId) && string.IsNullOrWhiteSpace(option.PollImageAid))
        {
            await ShowErrorAlert("无法添加图片", "已有但原本没有图片的投票选项不支持添加图片");
            return;
        }

        try
        {
            var file = await FilePicker.PickAsync(new PickOptions
            {
                FileTypes = FilePickerFileType.Images,
                PickerTitle = "选择投票选项图片"
            });
            if (file is null)
                return;

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (extension is not (".jpg" or ".jpeg" or ".gif" or ".png" or ".bmp"))
            {
                await ShowErrorAlert("图片格式不支持", "投票选项图片仅支持 JPG、JPEG、GIF、PNG 和 BMP 格式");
                return;
            }

            if (new FileInfo(file.FullPath).Length > 2 * 1024 * 1024)
            {
                await ShowErrorAlert("图片过大", "投票选项图片不能超过 2 MB");
                return;
            }

            option.IsUploadingImage = true;
            var previousAid = option.PollImageAid;
            var existingAid = !string.IsNullOrWhiteSpace(option.OptionId) ? previousAid : null;
            var result = await _apiService.UploadPollOptionImageAsync(file.FullPath, _uid, _hash, BoardId, existingAid);
            if (!result.IsSuccess || string.IsNullOrWhiteSpace(result.Aid))
            {
                await ShowErrorAlert("上传失败", result.ErrorMessage ?? "投票选项图片上传失败");
                return;
            }

            option.PollImageAid = result.Aid;
            option.PollImageUrl = result.SmallImageUrl ?? result.BigImageUrl ?? string.Empty;
            option.PollImageSource = await ImageDataLoader.LoadAsync(option.PollImageUrl);
            option.IsPollImageReplaced = !string.IsNullOrWhiteSpace(option.OptionId) &&
                                         !string.IsNullOrWhiteSpace(previousAid);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 编辑投票图片上传失败: {ex.Message}");
            await ShowErrorAlert("上传失败", ex.Message);
        }
        finally
        {
            option.IsUploadingImage = false;
        }
    }

    private static void RemovePollOptionImage(NewThreadPollOption? option)
    {
        if (option is null)
            return;

        option.PollImageAid = string.Empty;
        option.PollImageUrl = string.Empty;
        option.PollImageSource = null;
    }

    /// <summary>
    /// 从HTML中提取formhash
    /// </summary>
    private string ExtractFormHashFromHtml(string html)
    {
        try
        {
            var match = System.Text.RegularExpressions.Regex.Match(
                html,
                @"<input\s+type=""hidden""\s+name=""formhash""\s+id=""formhash""\s+value=""([^""]+)""",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );

            if (match.Success)
                return match.Groups[1].Value;

            // 备用模式
            match = System.Text.RegularExpressions.Regex.Match(
                html,
                @"<input[^>]*name=""formhash""[^>]*value=""([^""]+)""",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );

            return match.Success ? match.Groups[1].Value : "";
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取formhash失败: {ex.Message}");
            return "";
        }
    }

    /// <summary>
    /// 从HTML中提取posttime
    /// </summary>
    private string ExtractPostTimeFromHtml(string html)
    {
        try
        {
            var match = System.Text.RegularExpressions.Regex.Match(
                html,
                @"<input\s+type=""hidden""\s+name=""posttime""\s+id=""posttime""\s+value=""(\d+)""",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );

            if (match.Success)
                return match.Groups[1].Value;

            match = System.Text.RegularExpressions.Regex.Match(
                html,
                @"<input[^>]*name=""posttime""[^>]*value=""(\d+)""",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );

            return match.Success ? match.Groups[1].Value : "";
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取posttime失败: {ex.Message}");
            return "";
        }
    }

    /// <summary>
    /// 从HTML中提取message
    /// </summary>
    private string ExtractMessageFromHtml(string html)
    {
        try
        {
            var match = System.Text.RegularExpressions.Regex.Match(
                html,
                @"<textarea\s+name=""message""[^>]*>([^<]*)</textarea>",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline
            );

            if (match.Success)
            {
                var content = match.Groups[1].Value;
                content = System.Net.WebUtility.HtmlDecode(content);
                return NormalizeLineEndings(content).Trim();
            }

            match = System.Text.RegularExpressions.Regex.Match(
                html,
                @"<textarea[^>]*id=""e_textarea""[^>]*>([^<]*)</textarea>",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline
            );

            if (match.Success)
            {
                var content = match.Groups[1].Value;
                content = System.Net.WebUtility.HtmlDecode(content);
                return NormalizeLineEndings(content).Trim();
            }

            Debug.WriteLine($"⚠️ 未找到message内容");
            return "";
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取message失败: {ex.Message}");
            return "";
        }
    }

    private static string NormalizeLineEndings(string content)
    {
        return content.Replace("\r\n", "\n").Replace('\r', '\n');
    }

    /// <summary>
    /// 从HTML中提取subject
    /// </summary>
    private string ExtractSubjectFromHtml(string html)
    {
        try
        {
            var match = System.Text.RegularExpressions.Regex.Match(
                html,
                @"<input\s+type=""text""\s+name=""subject""[^>]*value=""([^""]*)""",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );

            if (match.Success)
            {
                var subject = match.Groups[1].Value;
                return System.Net.WebUtility.HtmlDecode(subject);
            }

            return "";
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取subject失败: {ex.Message}");
            return "";
        }
    }

    /// <summary>
    /// 从HTML中提取typeid
    /// </summary>
    private string ExtractTypeIdFromHtml(string html)
    {
        try
        {
            var match = System.Text.RegularExpressions.Regex.Match(
                html,
                @"<option[^>]*value=""([^""]+)""[^>]*selected[^>]*>",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );

            if (match.Success)
                return match.Groups[1].Value;

            match = System.Text.RegularExpressions.Regex.Match(
                html,
                @"<option[^>]*selected=""selected""[^>]*value=""([^""]+)""",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );

            return match.Success ? match.Groups[1].Value : "0";
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提取typeid失败: {ex.Message}");
            return "0";
        }
    }

    /// <summary>
    /// 解析主题分类选项
    /// </summary>
    private void ParseTypeIdOptionsFromHtml(string html)
    {
        try
        {
            var options = new List<(string id, string name)>();

            // 先限定到主题分类对应的 select，避免把页面中其它下拉框的 option 混入。
            var selectPattern = @"<select[^>]*name=""typeid""[^>]*>(.*?)</select>";
            var selectMatch = System.Text.RegularExpressions.Regex.Match(
                html,
                selectPattern,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase |
                System.Text.RegularExpressions.RegexOptions.Singleline
            );

            if (!selectMatch.Success)
            {
                Debug.WriteLine("⚠️ 未找到 typeid select 块");
                TypeIdOptions = options;
                return;
            }

            var optionPattern = @"<option[^>]*value=""([^""]+)""[^>]*>([^<]+)</option>";
            var optionMatches = System.Text.RegularExpressions.Regex.Matches(
                selectMatch.Groups[1].Value,
                optionPattern,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );

            foreach (System.Text.RegularExpressions.Match match in optionMatches)
            {
                var id = match.Groups[1].Value;
                var name = System.Net.WebUtility.HtmlDecode(match.Groups[2].Value.Trim());

                if (name.Contains("选择") || name.Contains("分类"))
                    continue;

                options.Add((id, name));
                Debug.WriteLine($"  - 主题分类: {id} = {name}");
            }

            TypeIdOptions = options;
            Debug.WriteLine($"✅ 已加载 {options.Count} 个主题分类选项");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 解析主题分类失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 解析阅读权限选项
    /// </summary>
    private void ParseReadpermOptionsFromHtml(string html)
    {
        try
        {
            var options = new List<(string id, string name)>();
            var pattern = @"name=""readperm"".*?</select>";
            var selectMatch = System.Text.RegularExpressions.Regex.Match(html, pattern, 
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);

            if (selectMatch.Success)
            {
                var selectContent = selectMatch.Value;
                var optionRegex = new System.Text.RegularExpressions.Regex(
                    @"<option\s+value=""([^""]+)""[^>]*>([^<]+)</option>",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase
                );

                var matches = optionRegex.Matches(selectContent);
                foreach (System.Text.RegularExpressions.Match match in matches)
                {
                    var id = match.Groups[1].Value;
                    var name = System.Net.WebUtility.HtmlDecode(match.Groups[2].Value.Trim());
                    options.Add((id, name));
                    Debug.WriteLine($"  - 阅读权限: {id} = {name}");
                }

                if (options.Count > 0)
                {
                    ReadpermOptions = options;
                    Debug.WriteLine($"✅ 已加载 {options.Count} 个阅读权限选项");
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 解析阅读权限失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 解析额外的表单参数
    /// </summary>
    private void ParseExtraParametersFromHtml(string html)
    {
        try
        {
            var tempValue = ReplycreditTimes;
            ExtractInputValue(html, "replycredit_times", ref tempValue);
            ReplycreditTimes = tempValue;

            tempValue = ReplycreditExtcredits;
            ExtractInputValue(html, "replycredit_extcredits", ref tempValue);
            ReplycreditExtcredits = tempValue;

            tempValue = ReplycreditMembertimes;
            ExtractSelectValue2(html, "replycredit_membertimes", ref tempValue);
            ReplycreditMembertimes = tempValue;

            tempValue = ReplycreditRandom;
            ExtractSelectValue2(html, "replycredit_random", ref tempValue);
            ReplycreditRandom = tempValue;

            tempValue = Readperm;
            ExtractSelectValue(html, "readperm", ref tempValue);
            Readperm = tempValue;

            tempValue = Price;
            ExtractInputValue(html, "price", ref tempValue);
            Price = tempValue;

            // ✅ 提取4个复选框参数
            Hiddenreplies = ExtractCheckboxValue(html, "hiddenreplies");
            Ordertype = ExtractCheckboxValue(html, "ordertype");
            Allownoticeauthor = ExtractCheckboxValue(html, "allownoticeauthor");
            Usesig = ExtractCheckboxValue(html, "usesig");

            Debug.WriteLine($"✅ 已解析额外表单参数");
            Debug.WriteLine($"   - 复选框: hiddenreplies={Hiddenreplies}, ordertype={Ordertype}, allownoticeauthor={Allownoticeauthor}, usesig={Usesig}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 解析额外参数失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 从HTML中提取输入框的值
    /// </summary>
    private void ExtractInputValue(string html, string fieldName, ref string value)
    {
        try
        {
            var pattern = $@"<input[^>]*name=""{fieldName}""[^>]*value=""([^""]*)""";
            var match = System.Text.RegularExpressions.Regex.Match(html, pattern, 
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            if (match.Success)
                value = System.Net.WebUtility.HtmlDecode(match.Groups[1].Value);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 提取输入框值失败 ({fieldName}): {ex.Message}");
        }
    }

    /// <summary>
    /// 从HTML中提取下拉框的选中值，使用适用于 select+name（阅读权限）
    /// </summary>
    private void ExtractSelectValue(string html, string fieldName, ref string value)
    {
        try
        {
            var pattern = $@"<select[^>]*name=""{fieldName}""[^>]*>[\s\S]*?<option(?=[^>]*selected=""selected"")(?=[^>]*value=""([^""]*)"")[^>]*>";
            var match = System.Text.RegularExpressions.Regex.Match(html, pattern, 
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);

            if (match.Success)
                value = System.Net.WebUtility.HtmlDecode(match.Groups[1].Value);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 提取下拉框值失败 ({fieldName}): {ex.Message}");
        }
    }
    /// <summary>
    /// 从HTML中提取下拉框的选中值，使用适用于 select+id（中奖率,每人最多获得几次）
    /// </summary>
    private void ExtractSelectValue2(string html, string fieldName, ref string value)
    {
        try
        {
            var pattern = $@"<select[^>]*id=""{fieldName}""[^>]*>[\s\S]*?<option(?=[^>]*selected=""selected"")(?=[^>]*value=""([^""]*)"")[^>]*>";
            var match = System.Text.RegularExpressions.Regex.Match(html, pattern, 
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);

            if (match.Success)
                value = System.Net.WebUtility.HtmlDecode(match.Groups[1].Value);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 提取下拉框值失败 ({fieldName}): {ex.Message}");
        }
    }

    /// <summary>
    /// 从HTML中提取复选框的选中状态
    /// </summary>
    private bool ExtractCheckboxValue(string html, string fieldName)
    {
        try
        {
            var pattern = $@"<input[^>]*type=""checkbox""[^>]*name=""{fieldName}""[^>]*(checked=""checked"")[^>]*>";
            var match = System.Text.RegularExpressions.Regex.Match(html, pattern, 
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            return match.Success;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 提取复选框值失败 ({fieldName}): {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// 从编辑页面HTML中加载已有的附件
    /// </summary>
    private async Task LoadExistingAttachmentsAsync(string pageHtml)
    {
        try
        {
            Debug.WriteLine("📎 开始加载已有的附件...");

            var xmlParsingService = new XmlParsingService();
            var (existingImages, existingAttachments) = await xmlParsingService.ExtractAttachmentsFromEditPageHtmlAsync(pageHtml);

            UploadedImages.Clear();
            UploadedAttachments.Clear();

            var isDarkMode = Application.Current?.RequestedTheme == AppTheme.Dark;

            foreach (var image in existingImages)
            {
                var fileInfo = new UploadedFileInfo
                {
                    AttachmentId = image.AttachmentId,
                    IsExistingAttachment = true,
                    FileName = image.FileName,
                    FileSize = image.FileSize,
                    Description = image.Description,
                    ReadPerm = image.ReadPerm,
                    Price = image.Price,
                    LocalPath = image.LocalPath,
                    RemoteUrl = string.IsNullOrWhiteSpace(image.RemoteUrl) ? image.LocalPath : image.RemoteUrl,
                    StatusText = "已上传",
                    StatusColor =isDarkMode ? Color.FromArgb("#7FA3FF") : Color.FromArgb("#4C6EF5")
                };

                var (thumbnailSource, fileSize) = await LoadThumbnailSourceWithFileSizeAsync(fileInfo.RemoteUrl);
                fileInfo.ThumbnailSource = thumbnailSource;
                fileInfo.FileSize = fileSize;
                UploadedImages.Add(fileInfo);
                Debug.WriteLine($"  ✅ 加载图片: {image.FileName} (ID={image.AttachmentId})");
            }

            foreach (var attachment in existingAttachments)
            {
                var fileInfo = new UploadedFileInfo
                {
                    AttachmentId = attachment.AttachmentId,
                    IsExistingAttachment = true,
                    FileTypeIconUrl = attachment.FileTypeIconUrl,
                    FileName = attachment.FileName,
                    FileSize = attachment.FileSize,
                    Description = attachment.Description,
                    ReadPerm = attachment.ReadPerm,
                    Price = attachment.Price,
                    LocalPath = attachment.LocalPath,
                    RemoteUrl = attachment.RemoteUrl,
                    StatusText = "已上传",
                    StatusColor =isDarkMode ? Color.FromArgb("#7FA3FF") : Color.FromArgb("#4C6EF5")
                };

                fileInfo.ThumbnailSource = await LoadThumbnailSourceAsync(fileInfo.FileTypeIconUrl);

                UploadedAttachments.Add(fileInfo);
                Debug.WriteLine($"  ✅ 加载附件: {attachment.FileName} (ID={attachment.AttachmentId})");
            }

            Debug.WriteLine($"✅ 附件加载完成: {existingImages.Count} 个图片, {existingAttachments.Count} 个普通附件");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 加载附件失败: {ex.Message}");
        }
    }

    private static async Task<ImageSource?> LoadThumbnailSourceAsync(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return null;
        }

        try
        {
            return await ImageDataLoader.LoadAsync(imageUrl);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 加载附件缩略图失败: {imageUrl}, {ex.Message}");
            return null;
        }
    }

    private static Task<(ImageSource? imageSource, string fileSize)> LoadThumbnailSourceWithFileSizeAsync(string? imageUrl)
    {
        return ImageDataLoader.LoadWithFileSizeAsync(imageUrl);
    }

    private static bool IsImageFileName(string? fileName)
    {
        var extension = Path.GetExtension(fileName ?? string.Empty);
        return extension.Equals(".gif", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".webp", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".svg", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 选择图片
    /// </summary>
    private async Task OnPickImageAsync()
    {
        try
        {
            var result = await FilePicker.PickAsync(new PickOptions
            {
                FileTypes = FilePickerFileType.Images,
                PickerTitle = "选择图片"
            });

            if (result != null)
                await UploadImageAsync(result);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 选择图片错误: {ex.Message}");
            await ShowErrorAlert("选择图片失败", ex.Message);
        }
    }

    /// <summary>
    /// 上传图片
    /// </summary>
    private async Task UploadImageAsync(FileResult fileResult)
    {
        try
        {
            var fileInfo = new UploadedFileInfo
            {
                FileName = Path.GetFileName(fileResult.FullPath),
                LocalPath = fileResult.FullPath,
                FileSize = await GetFileSizeStringAsync(fileResult.FullPath),
                IsUploading = true,
                StatusText = "上传中..."
            };

            UploadedImages.Add(fileInfo);

            //var (formhash, uid, hash) = await GetAuthenticationParamsAsync();
            var uploadResult = await UploadFileAsync(fileResult.FullPath, isImage: true, _uid, _hash);

            if (uploadResult?.IsSuccess == true && uploadResult.Detail != null)
            {
                var detail = uploadResult.Detail;
                fileInfo.RemoteUrl = detail.Url ?? "";
                fileInfo.AttachmentId = detail.AttachmentId ?? "";
                fileInfo.FileTypeIconUrl = detail.FileTypeIconUrl ?? string.Empty;
                fileInfo.RemoteUrl = detail.ImageUrl ?? fileInfo.RemoteUrl;
                fileInfo.ThumbnailSource = await LoadThumbnailSourceAsync(fileInfo.RemoteUrl);
                fileInfo.IsUploading = false;
                fileInfo.StatusText = "上传成功";
                fileInfo.StatusColor = Colors.Green;
                Debug.WriteLine($"✅ 图片上传成功: {fileInfo.FileName}");
            }
            else
            {
                UploadedImages.Remove(fileInfo);
                await ShowErrorAlert("上传失败", uploadResult?.ErrorMessage ?? "图片上传失败，请重试");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 上传图片错误: {ex.Message}");
            await ShowErrorAlert("上传错误", ex.Message);
        }
    }

    /// <summary>
    /// 选择附件
    /// </summary>
    private async Task OnPickAttachmentAsync()
    {
        try
        {
            var fileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                { DevicePlatform.iOS, new[] { "public.image", "public.archive", "public.data" } },
                { DevicePlatform.macOS, new[] { "public.image", "public.archive", "public.data" } },
                { DevicePlatform.Android, new[] { "image/*", "application/zip", "application/x-rar-compressed", "application/x-7z-compressed", "application/x-bittorrent" } },
                { DevicePlatform.WinUI, new[] { ".gif", ".jpg", ".jpeg", ".png", ".webp", ".zip", ".rar", ".7z", ".torrent", ".sitx" } }
            });

            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "选择附件",
                FileTypes = fileTypes
            });

            if (result != null)
                await UploadAttachmentAsync(result);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 选择附件错误: {ex.Message}");
            await ShowErrorAlert("选择附件失败", ex.Message);
        }
    }

    /// <summary>
    /// 上传附件
    /// </summary>
    private async Task UploadAttachmentAsync(FileResult fileResult)
    {
        try
        {
            var fileInfo = new UploadedFileInfo
            {
                FileName = Path.GetFileName(fileResult.FullPath),
                LocalPath = fileResult.FullPath,
                FileSize = await GetFileSizeStringAsync(fileResult.FullPath),
                IsUploading = true,
                StatusText = "上传中..."
            };

            UploadedAttachments.Add(fileInfo);

            //var (formhash, uid, hash) = await GetAuthenticationParamsAsync();
            var uploadResult = await UploadFileAsync(fileResult.FullPath, isImage: false, _uid, _hash);

            if (uploadResult?.IsSuccess == true && uploadResult.Detail != null)
            {
                var detail = uploadResult.Detail;
                fileInfo.RemoteUrl = detail.Url ?? "";
                fileInfo.AttachmentId = detail.AttachmentId ?? "";
                fileInfo.FileTypeIconUrl = detail.FileTypeIconUrl ?? string.Empty;
                fileInfo.ThumbnailSource = await LoadThumbnailSourceAsync(fileInfo.FileTypeIconUrl);
                fileInfo.IsUploading = false;
                fileInfo.StatusText = "上传成功";
                fileInfo.StatusColor = Colors.Green;
                Debug.WriteLine($"✅ 附件上传成功: {fileInfo.FileName}");
            }
            else
            {
                UploadedAttachments.Remove(fileInfo);
                await ShowErrorAlert("上传失败", uploadResult?.ErrorMessage ?? "附件上传失败，请重试");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 上传附件错误: {ex.Message}");
            await ShowErrorAlert("上传错误", ex.Message);
        }
    }

    /// <summary>
    /// 删除图片
    /// </summary>
    private async Task OnDeleteImageAsync(UploadedFileInfo? fileInfo)
    {
        if (fileInfo == null) return;

        try
        {
            if (!string.IsNullOrEmpty(fileInfo.AttachmentId))
                await DeleteAttachmentFromServerAsync(fileInfo.AttachmentId);

            UploadedImages.Remove(fileInfo);
            Debug.WriteLine($"✅ 删除图片: {fileInfo.FileName}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 删除图片错误: {ex.Message}");
            await ShowErrorAlert("删除失败", ex.Message);
        }
    }

    /// <summary>
    /// 删除附件
    /// </summary>
    private async Task OnDeleteAttachmentAsync(UploadedFileInfo? fileInfo)
    {
        if (fileInfo == null) return;

        try
        {
            if (!string.IsNullOrEmpty(fileInfo.AttachmentId))
                await DeleteAttachmentFromServerAsync(fileInfo.AttachmentId);

            UploadedAttachments.Remove(fileInfo);
            Debug.WriteLine($"✅ 删除附件: {fileInfo.FileName}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 删除附件错误: {ex.Message}");
            await ShowErrorAlert("删除失败", ex.Message);
        }
    }

    /// <summary>
    /// 插入图片
    /// </summary>
    private async Task OnInsertImageAsync(UploadedFileInfo? fileInfo)
    {
        if (fileInfo == null || string.IsNullOrEmpty(fileInfo.AttachmentId))
        {
            await ShowErrorAlert("插入失败", "图片未上传或附件ID为空");
            return;
        }

        try
        {
            var tag = $"[attachimg]{fileInfo.AttachmentId}[/attachimg]";
            InsertTextAtCursor(tag);
            Debug.WriteLine($"✅ 已插入图片标签");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 插入图片标签失败: {ex.Message}");
            await ShowErrorAlert("插入失败", ex.Message);
        }
    }

    /// <summary>
    /// 插入附件
    /// </summary>
    private async Task OnInsertAttachmentAsync(UploadedFileInfo? fileInfo)
    {
        if (fileInfo == null || string.IsNullOrEmpty(fileInfo.AttachmentId))
        {
            await ShowErrorAlert("插入失败", "附件未上传或附件ID为空");
            return;
        }

        try
        {
            var tag = $"[attach]{fileInfo.AttachmentId}[/attach]";
            InsertTextAtCursor(tag);
            Debug.WriteLine($"✅ 已插入附件标签");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 插入附件标签失败: {ex.Message}");
            await ShowErrorAlert("插入失败", ex.Message);
        }
    }

    /// <summary>
    /// 在编辑器光标位置插入文本
    /// </summary>
    private void InsertTextAtCursor(string text)
    {
        if (string.IsNullOrEmpty(text))
            return;

        try
        {
            var navStack = Shell.Current?.Navigation.NavigationStack;
            if (navStack == null || navStack.Count == 0)
            {
                Debug.WriteLine("⚠️ 无法获取导航栈");
                return;
            }

            var currentPage = navStack.Last() as EditOPReplyPage;
            if (currentPage == null)
            {
                Debug.WriteLine("⚠️ 当前页面不是EditOPReplyPage");
                return;
            }

            var postContentField = currentPage.GetType().GetField("PostContentEditor",
                System.Reflection.BindingFlags.IgnoreCase | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            if (postContentField == null)
            {
                Debug.WriteLine("⚠️ 未找到PostContentEditor字段");
                return;
            }

            var editor = postContentField.GetValue(currentPage) as Editor;
            if (editor == null)
            {
                Debug.WriteLine("⚠️ PostContentEditor为null");
                return;
            }

            var cursorPos = editor.CursorPosition;
            if (cursorPos < 0)
            {
                cursorPos = PostContent.Length;
                Debug.WriteLine($"⚠️ 无法获取光标位置，默认插入到末尾");
            }

            var newContent = PostContent.Insert(cursorPos, text);
            PostContent = newContent;

            editor.CursorPosition = cursorPos + text.Length;

            Debug.WriteLine($"✅ 文本已插入");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 插入文本异常: {ex.Message}");
        }
    }

    /// <summary>
    /// 从服务器删除附件
    /// </summary>
    private async Task DeleteAttachmentFromServerAsync(string attachmentId)
    {
        try
        {
            //var (formhash, _, _) = await GetAuthenticationParamsAsync();
            var deleteUrl = $"https://bbs.pcbeta.com/forum.php?mod=ajax&action=deleteattach&inajax=yes&aids[]={attachmentId}&tid={ThreadId}&pid={PostId}&formhash={_formhash}";
            await _apiService.DeleteAttachmentAsync(deleteUrl);
            Debug.WriteLine($"✅ 服务器删除附件: aid={attachmentId}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 服务器删除附件失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 获取页面认证参数
    /// </summary>
    private async Task<(string formhash, string uid, string hash)> GetAuthenticationParamsAsync() 
    {
        try
        {
            var pageHtml = await _apiService.GetThreadPageHtmlAsync(ThreadId);

            if (string.IsNullOrEmpty(pageHtml))
            {
                Debug.WriteLine("⚠️ 无法获取回帖页面 HTML");
                return ("", "", "");
            }

            var formhash = ExtractFormHashFromHtml(pageHtml);
            var uid = ExtractUidFromHtml(pageHtml);
            var hash = ExtractHashFromHtml(pageHtml);

            Debug.WriteLine($"✅ 提取认证参数");
            return (formhash, uid, hash);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 获取认证参数失败: {ex.Message}");
            return ("", "", "");
        }
    }

    private string ExtractUidFromHtml(string html)
    {
        var match = System.Text.RegularExpressions.Regex.Match(
            html,
            @"uid[""']?\s*:\s*[""']?(\d+)[""']?",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase
        );
        return match.Success ? match.Groups[1].Value : "";
    }

    private string ExtractHashFromHtml(string html)
    {
        var match = System.Text.RegularExpressions.Regex.Match(
            html,
            @"hash[""']?\s*:\s*[""']([a-f0-9]{32})[""']",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase
        );
        return match.Success ? match.Groups[1].Value : "";
    }

    /// <summary>
    /// 通用文件上传方法
    /// </summary>
    private async Task<UploadResult?> UploadFileAsync(string filePath, bool isImage, string uid, string hash)
    {
        try
        {
            var uploadUrl = isImage
                ? $"https://bbs.pcbeta.com/misc.php?mod=swfupload&action=swfupload&operation=upload&type=image"
                : $"https://bbs.pcbeta.com/misc.php?mod=swfupload&action=swfupload&operation=upload&fid={BoardId}";

            var uploadResult = await _apiService.UploadFileAsync(uploadUrl, filePath, uid, hash, isImage, BoardId);

            if (uploadResult?.IsSuccess != true || uploadResult.Detail == null)
            {
                Debug.WriteLine($"❌ 文件上传失败: {uploadResult?.ErrorMessage ?? "未返回上传结果"}");
                return uploadResult ?? new UploadResult { IsSuccess = false, ErrorMessage = "未返回上传结果" };
            }

            var detail = uploadResult.Detail;
            Debug.WriteLine($"✅ 文件上传成功，附件ID: {detail.AttachmentId}");

            if (!string.IsNullOrEmpty(detail.AttachmentId) && !string.IsNullOrEmpty(BoardId))
            {
                var iconUrl = await _apiService.BindAttachmentAndGetIconUrlAsync(detail.AttachmentId, BoardId, isImage);
                if (isImage)
                    detail.ImageUrl = iconUrl;
                else
                    detail.FileTypeIconUrl = iconUrl;

                if (!string.IsNullOrWhiteSpace(iconUrl))
                    Debug.WriteLine($"✅ 附件绑定成功");
                else
                    Debug.WriteLine($"⚠️ 附件绑定失败（但上传成功）");
            }

            return uploadResult;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 文件上传请求错误: {ex.Message}");
            return new UploadResult { IsSuccess = false, ErrorMessage = ex.Message };
        }
    }

    /// <summary>
    /// 提交编辑
    /// </summary>
    private async Task OnSubmitEditAsync()
    {
        Debug.WriteLine($"🚀 OnSubmitEditAsync 被调用");
        try
        {
            if (string.IsNullOrEmpty(ThreadTitle) || ThreadTitle.Length < 2)
            {
                await ShowErrorAlert("提示", "请输入至少2个字符的帖子标题");
                return;
            }

            if (string.IsNullOrEmpty(PostContent) || PostContent.Length < 8)
            {
                await ShowErrorAlert("提示", "请输入至少8个字符的帖子内容");
                return;
            }

            if (SelectedTypeId == "0")
            {
                await ShowErrorAlert("提示", "请选择主题分类");
                return;
            }

            if (string.IsNullOrEmpty(_formhash) || string.IsNullOrEmpty(Posttime))
            {
                await ShowErrorAlert("错误", "无法获取必要的编辑参数，请重新加载页面");
                return;
            }

            PollPostData? pollPostData = null;
            if (IsPollPost)
            {
                var validOptions = PollOptions.Where(option => !string.IsNullOrWhiteSpace(option.Text)).ToList();
                if (validOptions.Count < 2 || validOptions.Count > MaxPollOptions)
                {
                    await ShowErrorAlert("投票设置", $"投票选项必须为 2 到 {MaxPollOptions} 项");
                    return;
                }

                for (var index = 0; index < validOptions.Count; index++)
                    validOptions[index].DisplayOrder = index.ToString();

                if (!int.TryParse(PollMaxChoices, out var maxChoices) || maxChoices < 1 || maxChoices > validOptions.Count)
                {
                    await ShowErrorAlert("投票设置", $"最多可选票数必须在 1 到 {validOptions.Count} 之间");
                    return;
                }

                if (!string.IsNullOrWhiteSpace(PollExpiration) &&
                    (!int.TryParse(PollExpiration, out var expiration) || expiration < 0))
                {
                    await ShowErrorAlert("投票设置", "记票天数必须为空或大于等于 0 的整数");
                    return;
                }

                pollPostData = new PollPostData
                {
                    IsSingleBoxMode = false,
                    Options = validOptions,
                    MaxChoices = PollMaxChoices,
                    Expiration = PollExpiration,
                    VisibilityPoll = PollVisibility,
                    Overt = PollOvert,
                    Page = _pollPage,
                    DeleteAttachOp = "0",
                    UploadAlbum = _pollUploadAlbum,
                    NewAlbum = _pollNewAlbum,
                    UnusedAttachmentIds = _unusedAttachmentIds.ToList()
                };
            }
            else if (IsRewardPost)
            {
                if (!int.TryParse(RewardPrice, out var rewardPrice) ||
                    rewardPrice < _minimumRewardPrice || rewardPrice < 10 || rewardPrice > 32767)
                {
                    RewardPriceValidationMessage = rewardPrice < _minimumRewardPrice
                        ? "不能降低悬赏积分"
                        : "悬赏价格必须为 10 到 32767 之间的整数";
                    await ShowErrorAlert("悬赏设置", RewardPriceValidationMessage);
                    return;
                }
            }
            else if (IsDebatePost)
            {
                if (string.IsNullOrWhiteSpace(AffirmPoint))
                {
                    await ShowErrorAlert("辩论设置", "请输入正方观点");
                    return;
                }

                if (string.IsNullOrWhiteSpace(NegaPoint))
                {
                    await ShowErrorAlert("辩论设置", "请输入反方观点");
                    return;
                }

                if (!string.IsNullOrWhiteSpace(Umpire) &&
                    (!IsUmpireValid || !string.Equals(Umpire.Trim(), _checkedUmpire, StringComparison.Ordinal)))
                {
                    await ShowErrorAlert("辩论设置", "请重新检查裁判用户名");
                    return;
                }
            }

            Debug.WriteLine($"📝 提交编辑请求");

            var attachmentMetadataList = BuildAttachmentMetadataList();

            // ✅ 改为调用 SubmitEditOPReplyAsync，传递所有编辑楼主发帖所需的参数
            ApiResultModel result = await _apiService.SubmitEditOPReplyAsync(
                BoardId,
                ThreadId,
                PostId,
                ThreadTitle,  // ✅ 新增：编辑楼主发帖需要标题
                PostContent,
                _formhash,
                Posttime,
                attachmentMetadataList,
                // ✅ 新增：13个额外参数
                ReplycreditTimes,
                ReplycreditExtcredits,
                ReplycreditMembertimes,
                ReplycreditRandom,
                Readperm,
                Price,
                Hiddenreplies,
                Ordertype,
                Allownoticeauthor,
                Usesig,
                SelectedTypeId,
                pollPostData,
                IsRewardPost,
                RewardPrice,
                IsDebatePost,
                AffirmPoint,
                NegaPoint,
                $"{DebateEndDate:yyyy-MM-dd} {DebateEndTime:hh\\:mm}",
                Umpire
            );

            if (result.IsSuccess)
            {
                Debug.WriteLine($"✅ 帖子编辑成功");
                await ShowSuccessAlert("更新成功", string.IsNullOrWhiteSpace(result.Message) ? "帖子已更新" : result.Message);
                await NavigateAfterSubmitAsync(result);
            }
            else
            {
                Debug.WriteLine($"❌ 帖子编辑失败");
                await ShowErrorAlert("编辑失败", string.IsNullOrWhiteSpace(result.Message) ? "楼主发帖编辑失败" : result.Message);
                await GoBackAsync();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 提交编辑错误: {ex.Message}\n{ex.StackTrace}");
            await ShowErrorAlert("提交错误", ex.Message);
            await GoBackAsync();
        }
    }

    private async Task NavigateAfterSubmitAsync(ApiResultModel result)
    {
        var previousThreadPage = GetPreviousThreadContentPage();

        if (string.IsNullOrWhiteSpace(result.ThreadId))
        {
            await GoBackAsync();
            if (previousThreadPage != null)
                await previousThreadPage.RefreshAuthorContentAsync(ThreadId);
            return;
        }

        await GoBackAsync();
        if (previousThreadPage != null)
            await previousThreadPage.RefreshAuthorContentAsync(result.ThreadId);
    }

    private ThreadContentPage? GetPreviousThreadContentPage()
    {
        var navStack = Shell.Current?.Navigation.NavigationStack;
        return navStack != null && navStack.Count >= 2
            ? navStack[^2] as ThreadContentPage
            : null;
    }

    private async Task GoBackAsync()
    {
        try
        {
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 返回上一页失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 构建附件元数据列表
    /// </summary>
    private List<AttachmentMetadata> BuildAttachmentMetadataList()
    {
        var metadataList = new List<AttachmentMetadata>();

        foreach (var image in UploadedImages)
        {
            if (!string.IsNullOrEmpty(image.AttachmentId))
            {
                metadataList.Add(new AttachmentMetadata
                {
                    AttachmentId = image.AttachmentId,
                    Description = image.Description ?? "",
                    ReadPerm = image.ReadPerm ?? "0",
                    Price = image.Price ?? "0",
                    IsAttachment = false
                });
            }
        }

        foreach (var attachment in UploadedAttachments)
        {
            if (!string.IsNullOrEmpty(attachment.AttachmentId))
            {
                metadataList.Add(new AttachmentMetadata
                {
                    AttachmentId = attachment.AttachmentId,
                    Description = attachment.Description ?? "",
                    ReadPerm = attachment.ReadPerm ?? "0",
                    Price = attachment.Price ?? "0",
                    IsAttachment = true
                });
            }
        }

        Debug.WriteLine($"✅ 构建附件元数据列表: {metadataList.Count} 个附件");
        return metadataList;
    }

    /// <summary>
    /// 取消编辑
    /// </summary>
    private async Task OnCancelAsync()
    {
        var result = await Application.Current!.MainPage!.DisplayAlert(
            "取消确认",
            "确定要取消编辑吗？本次已上传的文件将被删除，本次编辑之前就已经存在的文件不会被删除。",
            "取消编辑", "继续编辑");

        if (result)
        {
            foreach (var file in UploadedImages.ToList())
            {
                if (!file.IsExistingAttachment && !string.IsNullOrEmpty(file.AttachmentId))
                    await DeleteAttachmentFromServerAsync(file.AttachmentId);
            }

            foreach (var file in UploadedAttachments.ToList())
            {
                if (!file.IsExistingAttachment && !string.IsNullOrEmpty(file.AttachmentId))
                    await DeleteAttachmentFromServerAsync(file.AttachmentId);
            }

            try
            {
                await Shell.Current.GoToAsync("..");
                Debug.WriteLine($"✅ 取消编辑，返回上一页成功");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"❌ 返回失败: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 更新提交按钮状态
    /// </summary>
    private void UpdateSubmitButtonState()
    {
        IsSubmitEnabled = !string.IsNullOrWhiteSpace(PostContent) && PostContent.Length >= 8 
                       && !string.IsNullOrWhiteSpace(ThreadTitle) && ThreadTitle.Length >= 2
                       && SelectedTypeId != "0";
    }

    /// <summary>
    /// 获取文件大小字符串
    /// </summary>
    private async Task<string> GetFileSizeStringAsync(string filePath)
    {
        try
        {
            var fileInfo = new FileInfo(filePath);
            return FormatFileSize(fileInfo.Length);
        }
        catch
        {
            return "未知大小";
        }
    }

    private static string FormatFileSize(long sizeInBytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB" };
        double len = sizeInBytes;
        int order = 0;

        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len = len / 1024;
        }

        return $"{len:0.##} {sizes[order]}";
    }

    /// <summary>
    /// 显示错误提示
    /// </summary>
    private async Task ShowErrorAlert(string title, string message)
    {
        await MainThread.InvokeOnMainThreadAsync(() =>
            App.Current?.MainPage?.DisplayAlert(title, message, "确定")
        );
    }

    /// <summary>
    /// 显示成功提示
    /// </summary>
    private async Task ShowSuccessAlert(string title, string message)
    {
        await MainThread.InvokeOnMainThreadAsync(() =>
            App.Current?.MainPage?.DisplayAlert(title, message, "确定")
        );
    }

    // INotifyPropertyChanged 实现
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}
