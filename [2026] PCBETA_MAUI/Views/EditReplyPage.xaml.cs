using PCBetaMAUI.ViewModels;
using System.Diagnostics;

namespace PCBetaMAUI.Views;

/// <summary>
/// 编辑回帖页面 - 实现 IQueryAttributable 接口以接收 Shell 查询参数
/// </summary>
public partial class EditReplyPage : ContentPage, IQueryAttributable
{
    private string _threadId = string.Empty;
    private string _forumId = string.Empty;
    private string _postId = string.Empty;  // ✅ 新增：被编辑的回帖ID
    private string _threadTitle = string.Empty;
    private bool _isInitialized = false;

    public EditReplyPage()
    {
        InitializeComponent();
    }

    /// <summary>
    /// 实现 IQueryAttributable 接口 - 接收来自 Shell 导航的查询参数
    /// </summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        try
        {
            Debug.WriteLine($"📝 EditReplyPage ApplyQueryAttributes 被调用");
            Debug.WriteLine($"   参数数量: {query.Count}");

            if (query.ContainsKey("threadId"))
            {
                _threadId = Uri.UnescapeDataString(query["threadId"].ToString() ?? "");
                Debug.WriteLine($"✅ 从查询参数获取 ThreadId: {_threadId}");
            }

            if (query.ContainsKey("forumId"))
            {
                _forumId = Uri.UnescapeDataString(query["forumId"].ToString() ?? "");
                Debug.WriteLine($"✅ 从查询参数获取 ForumId: {_forumId}");
            }

            if (query.ContainsKey("postId"))
            {
                _postId = Uri.UnescapeDataString(query["postId"].ToString() ?? "");
                Debug.WriteLine($"✅ 从查询参数获取 PostId: {_postId}");
            }

            if (query.ContainsKey("threadTitle"))
            {
                _threadTitle = Uri.UnescapeDataString(query["threadTitle"].ToString() ?? "");
                Debug.WriteLine($"✅ 从查询参数获取 ThreadTitle: {_threadTitle}");
            }

            // BindingContext 设置后会触发 Loaded 事件
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ ApplyQueryAttributes 异常: {ex.Message}");
        }
    }

    private void ReplyEntry_HandlerChanged(object? sender, EventArgs e)
    {
        if (sender is not Entry entry || entry.Handler?.PlatformView is null)
            return;

#if ANDROID
        if (entry.Handler.PlatformView is Android.Widget.EditText editText)
        {
            var borderColor = Android.Graphics.Color.Rgb(173, 216, 230);
            var borderDrawable = new Android.Graphics.Drawables.GradientDrawable();
            borderDrawable.SetColor(Android.Graphics.Color.Transparent);
            borderDrawable.SetStroke(3, borderColor);
            borderDrawable.SetCornerRadius(5 * editText.Context.Resources.DisplayMetrics.Density);
            editText.Background = borderDrawable;
        }
#elif IOS || MACCATALYST
        if (entry.Handler.PlatformView is UIKit.UITextField textField)
        {
            textField.BorderStyle = UIKit.UITextBorderStyle.RoundedRect;
            textField.Layer.BorderWidth = 2;
            textField.Layer.BorderColor = UIKit.UIColor.FromRGB(173, 216, 230).CGColor;
            textField.Layer.CornerRadius = 5;
        }
#elif WINDOWS
        if (entry.Handler.PlatformView is Microsoft.UI.Xaml.Controls.TextBox textBox)
        {
            textBox.BorderThickness = new Microsoft.UI.Xaml.Thickness(2);
            textBox.BorderBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                Microsoft.UI.Colors.LightBlue);
        }
#endif
    }

    private void ReplyEditor_HandlerChanged(object? sender, EventArgs e)
    {
        if (sender is not Editor editor || editor.Handler?.PlatformView is null)
            return;

#if ANDROID
        if (editor.Handler.PlatformView is Android.Widget.EditText editText)
        {
            var borderColor = Android.Graphics.Color.Rgb(173, 216, 230);
            var borderDrawable = new Android.Graphics.Drawables.GradientDrawable();
            borderDrawable.SetColor(Android.Graphics.Color.Transparent);
            borderDrawable.SetStroke(3, borderColor);
            borderDrawable.SetCornerRadius(5 * editText.Context.Resources.DisplayMetrics.Density);
            editText.Background = borderDrawable;
        }
#elif IOS || MACCATALYST
        if (editor.Handler.PlatformView is UIKit.UITextView textView)
        {
            textView.Layer.BorderWidth = 2;
            textView.Layer.BorderColor = UIKit.UIColor.FromRGB(173, 216, 230).CGColor;
            textView.Layer.CornerRadius = 5;
        }
#elif WINDOWS
        if (editor.Handler.PlatformView is Microsoft.UI.Xaml.Controls.TextBox textBox)
        {
            textBox.BorderThickness = new Microsoft.UI.Xaml.Thickness(2);
            textBox.BorderBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                Microsoft.UI.Colors.LightBlue);
        }
#endif
    }

    private void ReplyPicker_HandlerChanged(object? sender, EventArgs e)
    {
        if (sender is not Picker picker || picker.Handler?.PlatformView is null)
            return;

#if ANDROID
        if (picker.Handler.PlatformView is Android.Views.View nativeView)
        {
            var borderColor = Android.Graphics.Color.Rgb(173, 216, 230);
            var radius = 5 * nativeView.Context.Resources.DisplayMetrics.Density;
            var borderDrawable = nativeView.Background as Android.Graphics.Drawables.GradientDrawable
                ?? new Android.Graphics.Drawables.GradientDrawable();

            if (nativeView.Background is not Android.Graphics.Drawables.GradientDrawable)
                borderDrawable.SetColor(Android.Graphics.Color.Transparent);

            borderDrawable.SetStroke(3, borderColor);
            borderDrawable.SetCornerRadius(radius);
            nativeView.Background = borderDrawable;
        }
#elif IOS || MACCATALYST
        if (picker.Handler.PlatformView is UIKit.UITextField textField)
        {
            textField.Layer.BorderWidth = 2;
            textField.Layer.BorderColor = UIKit.UIColor.FromRGB(173, 216, 230).CGColor;
            textField.Layer.CornerRadius = 5;
            textField.Layer.MasksToBounds = true;
        }
#elif WINDOWS
        if (picker.Handler.PlatformView is Microsoft.UI.Xaml.Controls.ComboBox comboBox)
        {
            comboBox.BorderThickness = new Microsoft.UI.Xaml.Thickness(2);
            comboBox.BorderBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                Microsoft.UI.Colors.LightBlue);
            comboBox.CornerRadius = new Microsoft.UI.Xaml.CornerRadius(5);
        }
#endif
    }

    /// <summary>
    /// 页面加载完成时初始化数据
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (!_isInitialized && !string.IsNullOrEmpty(_threadId))
        {
            _isInitialized = true;

            Debug.WriteLine($"📄 EditReplyPage OnAppearing: 开始初始化编辑页面");

            try
            {
                if (BindingContext is EditReplyViewModel viewModel)
                {
                    // 初始化页面信息
                    viewModel.Initialize(_forumId, _threadId, _postId, _threadTitle);

                    // 异步加载编辑页面数据
                    await viewModel.LoadEditPageDataAsync();

                    Debug.WriteLine($"✅ EditReplyPage 初始化完成");
                }
                else
                {
                    Debug.WriteLine($"❌ BindingContext 不是 EditReplyViewModel");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"❌ 初始化异常: {ex.Message}\n{ex.StackTrace}");
                await DisplayAlert("错误", $"初始化失败: {ex.Message}", "确定");
            }
        }
    }

    /// <summary>
    /// 提交按钮点击事件处理
    /// </summary>
    private void OnSubmitButtonClicked(object sender, EventArgs e)
    {
        Debug.WriteLine($"🔘 提交按钮被点击");
    }
}
