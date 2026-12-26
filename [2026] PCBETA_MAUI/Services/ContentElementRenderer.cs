using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.ApplicationModel;
using CommunityToolkit.Maui.Views;
using PCBetaMAUI.Controls;
using PCBetaMAUI.Models;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
#if ANDROID
using AndroidTextView = Android.Widget.TextView;
using AndroidActionMode = Android.Views.ActionMode;
using AndroidMenu = Android.Views.IMenu;
using AndroidMenuItem = Android.Views.IMenuItem;
#endif

namespace PCBetaMAUI.Services;

/// <summary>
/// 将 ContentElement 动态转换为 MAUI UI 控件
/// </summary>
public static class ContentElementRenderer
{
    /// <summary>
    /// 将 ContentElements 列表渲染为 MAUI 控件，添加到指定的布局容器中
    /// 支持按 HorizontalGroupId 分组的横向排列（来自 ignore_js_op 标签的文本元素）
    /// </summary>
    public static void RenderContentElements(VerticalStackLayout container, List<ContentElement>? elements, string? referer = null, ScrollView? ownerScrollView = null, bool enableImageVirtualization = false)
    {
        if (container == null || elements == null || elements.Count == 0)
            return;

        // 清空容器中的现有内容
        container.Clear();

        // 获取所有不同的 HorizontalGroupId
        var groupIds = elements
            .Where(e => e.HorizontalGroupId != null)
            .Select(e => e.HorizontalGroupId!)
            .Distinct()
            .ToList();

        // 为每个分组 ID 构建一个包含该分组的所有文本元素索引的集合
        var groupElementIndices = new Dictionary<string, HashSet<int>>();
        foreach (var groupId in groupIds)
        {
            groupElementIndices[groupId] = new HashSet<int>();
            for (int i = 0; i < elements.Count; i++)
            {
                if (elements[i].HorizontalGroupId == groupId)
                {
                    groupElementIndices[groupId].Add(i);
                }
            }

        }

        // 追踪已渲染的分组
        var renderedGroups = new HashSet<string>();
        HorizontalStackLayout? currentHorizontalLayout = null;

        for (int i = 0; i < elements.Count; i++)
        {
            var element = elements[i];

            Debug.WriteLine($"🔍 RenderContentElements - 处理第 {i} 个元素: Type={element.Type}, HorizontalGroupId={element.HorizontalGroupId}, FileName={element.FileName}");

            // 如果该元素属于某个分组
            if (element.HorizontalGroupId != null && !renderedGroups.Contains(element.HorizontalGroupId))
            {
                Debug.WriteLine($"✅ 创建新的横向容器，分组ID={element.HorizontalGroupId}");
                var groupElements = groupElementIndices[element.HorizontalGroupId]
                    .OrderBy(x => x)
                    .Select(x => elements[x])
                    .ToList();

                // 附件 Logo 和附件信息改为上下排列，避免 Logo 位于附件框左侧
                if (groupElements.Any(groupElement => groupElement.Type == ContentElementType.Image) &&
                    groupElements.Any(groupElement => groupElement.Type == ContentElementType.Attachment))
                {
                    var attachmentGroupGrid = new Grid
                    {
                        RowSpacing = 5,
                        Margin = new Thickness(0, 5),
                        HorizontalOptions = LayoutOptions.Fill,
                    };

                    for (int row = 0; row < groupElements.Count; row++)
                    {
                        attachmentGroupGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                        var groupElement = groupElements[row];
                        Debug.WriteLine($"  └─ 添加附件分组内的元素 {row}: {groupElement.FileName}");
                        var view = ConvertElementToView(groupElement, isHorizontal: false, referer, ownerScrollView, enableImageVirtualization);
                        if (view != null)
                        {
                            if (groupElement.Type == ContentElementType.Image)
                            {
                                view.HorizontalOptions = LayoutOptions.Start;
                                const double logoHeight = 35;
                                var logoWidth = groupElement.ImageWidth > 0 && groupElement.ImageHeight > 0
                                    ? Math.Min(300, Math.Max(1, logoHeight * groupElement.ImageWidth / groupElement.ImageHeight))
                                    : logoHeight;

                                if (view is VirtualizingImageView virtualizingImageView)
                                {
                                    virtualizingImageView.ConfigureLogoLayout(logoWidth, logoHeight);
                                }
                                else if (view is Image image)
                                {
                                    image.Aspect = Aspect.AspectFit;
                                    image.WidthRequest = logoWidth;
                                    image.HeightRequest = logoHeight;
                                }
                                else
                                {
                                    view.WidthRequest = logoWidth;
                                    view.HeightRequest = logoHeight;
                                }
                            }

                            Grid.SetRow(view, row);
                            attachmentGroupGrid.Add(view);
                        }
                    }

                    container.Add(attachmentGroupGrid);
                }
                else
                {
                    // 创建新的横向容器并添加该分组的所有文本元素
                    currentHorizontalLayout = new HorizontalStackLayout
                    {
                        Spacing = 5,
                        Margin = new Thickness(0, 5),
                        VerticalOptions = LayoutOptions.Center
                    };
                    container.Add(currentHorizontalLayout);

                    // 添加该分组中的所有文本元素
                    foreach (var groupElementIndex in groupElementIndices[element.HorizontalGroupId].OrderBy(x => x))
                    {
                        var groupElement = elements[groupElementIndex];
                        Debug.WriteLine($"  └─ 添加分组内的元素 {groupElementIndex}: {groupElement.FileName}");
                        //  修复：传入 referer 参数并传入滚动容器及虚拟化标识
                        var view = ConvertElementToView(groupElement, isHorizontal: true, referer, ownerScrollView, enableImageVirtualization);
                        if (view != null)
                        {
                            currentHorizontalLayout.Add(view);
                        }
                    }
                }

                renderedGroups.Add(element.HorizontalGroupId);
            }
            // 如果该元素不属于任何分组，则正常渲染它
            else if (element.HorizontalGroupId == null)
            {
                Debug.WriteLine($"✅ 直接添加元素到容器: {element.FileName}");
                currentHorizontalLayout = null;
                //  修复：传入 referer 参数
                var view = ConvertElementToView(element, isHorizontal: false, referer, ownerScrollView, enableImageVirtualization);
                if (view != null)
                {
                    container.Add(view);
                }
            }
            else
            {
                Debug.WriteLine($"⏭️ 跳过已渲染的分组ID={element.HorizontalGroupId}");
            }
        }

#if ANDROID
        EnableAndroidTextSelection(container);
#endif
    }

#if ANDROID
    private static void EnableAndroidTextSelection(Element element)
    {
        if (element is Label label)
        {
            void EnableNativeSelection(object? sender, EventArgs args)
            {
                if (label.Handler?.PlatformView is AndroidTextView textView)
                {
                    textView.SetTextIsSelectable(true);
                    textView.Focusable = true;
                    textView.FocusableInTouchMode = true;
                    textView.LongClickable = true;
                    textView.CustomSelectionActionModeCallback = new ClearFocusAfterSelectionCallback(textView);
                }
            }

            label.HandlerChanged -= EnableNativeSelection;
            label.HandlerChanged += EnableNativeSelection;
            EnableNativeSelection(label, EventArgs.Empty);
            return;
        }

        if (element is Layout layout)
        {
            foreach (var child in layout.Children)
            {
                if (child is Element childElement)
                    EnableAndroidTextSelection(childElement);
            }
        }

        if (element is Border border && border.Content is Element borderContent)
            EnableAndroidTextSelection(borderContent);

        if (element is ContentView contentView && contentView.Content is Element content)
            EnableAndroidTextSelection(content);

        if (element is Microsoft.Maui.Controls.ScrollView scrollView && scrollView.Content is Element scrollContent)
            EnableAndroidTextSelection(scrollContent);
    }

    public static void ClearAndroidTextSelection(Element element)
    {
        if (element is Label label && label.Handler?.PlatformView is AndroidTextView labelTextView)
        {
            var editableText = labelTextView.EditableText;
            if (editableText != null && labelTextView.HasSelection)
                Android.Text.Selection.RemoveSelection(editableText);

            labelTextView.ClearFocus();
            if (editableText != null)
                labelTextView.ClearComposingText();
        }

        if (element is Layout layout)
        {
            foreach (var child in layout.Children)
            {
                if (child is Element childElement)
                    ClearAndroidTextSelection(childElement);
            }
        }

        if (element is Border border && border.Content is Element borderContent)
            ClearAndroidTextSelection(borderContent);

        if (element is ContentView contentView && contentView.Content is Element content)
            ClearAndroidTextSelection(content);

        if (element is Microsoft.Maui.Controls.ScrollView scrollView && scrollView.Content is Element scrollContent)
            ClearAndroidTextSelection(scrollContent);
    }

    private sealed class ClearFocusAfterSelectionCallback : Java.Lang.Object, AndroidActionMode.ICallback
    {
        private readonly AndroidTextView _textView;

        public ClearFocusAfterSelectionCallback(AndroidTextView textView)
        {
            _textView = textView;
        }

        public bool OnCreateActionMode(AndroidActionMode mode, AndroidMenu menu) => true;

        public bool OnPrepareActionMode(AndroidActionMode mode, AndroidMenu menu) => false;

        public bool OnActionItemClicked(AndroidActionMode mode, AndroidMenuItem item) => false;

        public void OnDestroyActionMode(AndroidActionMode mode)
        {
            _textView.Post(() =>
            {
                if (_textView.IsFocused)
                    _textView.ClearFocus();
            });
        }
    }

#endif

    /// <summary>
    /// 将单个 ContentElement 转换为对应的 View
    ///  修复：添加 referer 参数，用于文件下载
    /// </summary>
    private static View? ConvertElementToView(ContentElement element, bool isHorizontal = false, string? referer = null, ScrollView? ownerScrollView = null, bool enableImageVirtualization = false)
    {
        return element.Type switch
        {
            ContentElementType.Text => CreateTextLabel(element, isHorizontal),
            ContentElementType.Bold => CreateBoldLabel(element, isHorizontal),
            ContentElementType.Italic => CreateItalicLabel(element, isHorizontal),
            ContentElementType.Link => CreateLinkLabel(element),
            ContentElementType.Image => CreateImageView(element, ownerScrollView, enableImageVirtualization),
            ContentElementType.Attachment => CreateAttachmentButton(element, referer),
            ContentElementType.Emoji => CreateEmojiImage(element),
            ContentElementType.Code => CreateCodeBlock(element, isHorizontal),
            ContentElementType.Quote => CreateQuoteBlock(element, isHorizontal),
            ContentElementType.Table => CreateTableView(element),
            ContentElementType.TableRow => CreateTableRowView(element, 0),
            ContentElementType.TableCell => CreateTableCell(element, referer),
            ContentElementType.LineBreak => CreateLineBreak(),
            ContentElementType.Separator => CreateSeparator(),
            ContentElementType.Locked => CreateLockedPanel(element),
            _ => null
        };
    }

    /// <summary>
    /// 创建普通文本标签
    ///  改进：支持文本换行，避免被遮挡
    ///  新增：支持暗色模式
    /// </summary>
    private static Label CreateTextLabel(ContentElement element, bool isHorizontal = false)
    {
        var label = new Label
        {
            Text = element.Text ?? string.Empty,
            FontSize = isHorizontal ? 12 : 14,
            //  改进：即使是横向排列，也使用 WordWrap 支持换行
            LineBreakMode = LineBreakMode.WordWrap,
            Padding = new Thickness(isHorizontal ? 2 : 0, 2),
            VerticalOptions = isHorizontal ? LayoutOptions.Center : LayoutOptions.Start,
            //  改进：添加水平自动换行
            HorizontalOptions = LayoutOptions.Fill,
            //  新增：支持暗色模式
            TextColor = Application.Current?.RequestedTheme == AppTheme.Dark 
                ? Colors.White 
                : Colors.Black,
        };

        //  改进：根据情景设置合理的宽度
        if (isHorizontal)
        {
            // 在水平布局中，允许更多宽度
            label.MaximumWidthRequest = 200;  // 增加到 200
        }

        return label;
    }

    /// <summary>
    /// 创建粗体文本标签
    ///  改进：支持文本换行
    ///  新增：支持暗色模式
    /// </summary>
    private static Label CreateBoldLabel(ContentElement element, bool isHorizontal = false)
    {
        var label = new Label
        {
            Text = element.Text ?? string.Empty,
            FontSize = isHorizontal ? 12 : 14,
            FontAttributes = FontAttributes.Bold,
            //  改进：使用 WordWrap 支持换行
            LineBreakMode = LineBreakMode.WordWrap,
            Padding = new Thickness(isHorizontal ? 2 : 0, 2),
            VerticalOptions = isHorizontal ? LayoutOptions.Center : LayoutOptions.Start,
            //  改进：添加水平自动换行
            HorizontalOptions = LayoutOptions.Fill,
            //  新增：支持暗色模式
            TextColor = Application.Current?.RequestedTheme == AppTheme.Dark 
                ? Colors.White 
                : Colors.Black,
        };

        //  改进：根据情景设置合理的宽度
        if (isHorizontal)
        {
            label.MaximumWidthRequest = 200;  // 增加到 200
        }

        return label;
    }

    /// <summary>
    /// 创建斜体文本标签
    ///  改进：支持文本换行
    ///  新增：支持暗色模式
    /// </summary>
    private static Label CreateItalicLabel(ContentElement element, bool isHorizontal = false)
    {
        var label = new Label
        {
            Text = element.Text ?? string.Empty,
            FontSize = isHorizontal ? 12 : 14,
            FontAttributes = FontAttributes.Italic,
            //  改进：使用 WordWrap 支持换行
            LineBreakMode = LineBreakMode.WordWrap,
            Padding = new Thickness(isHorizontal ? 2 : 0, 2),
            VerticalOptions = isHorizontal ? LayoutOptions.Center : LayoutOptions.Start,
            //  改进：添加水平自动换行
            HorizontalOptions = LayoutOptions.Fill,
            //  新增：支持暗色模式
            TextColor = Application.Current?.RequestedTheme == AppTheme.Dark 
                ? Colors.White 
                : Colors.Black,
        };

        //  改进：根据情景设置合理的宽度
        if (isHorizontal)
        {
            label.MaximumWidthRequest = 200;  // 增加到 200
        }

        return label;
    }

    /// <summary>
    /// 创建可点击的链接标签
    /// 支持普通链接和可下载资源（图片、PDF等）
    /// </summary>
    private static View CreateLinkLabel(ContentElement element)
    {
        var label = new Label
        {
            Text = element.Title ?? element.Text ?? element.Url ?? "链接",
            TextColor = Colors.Blue,
            TextDecorations = TextDecorations.Underline,
            FontSize = 14,
            LineBreakMode = LineBreakMode.TailTruncation,
            Padding = new Thickness(0, 2),
        };

        // 添加点击手势
        var tapGesture = new TapGestureRecognizer();
        tapGesture.Tapped += async (s, e) => await OnLinkTapped(element.Url, element.Title);
        label.GestureRecognizers.Add(tapGesture);

        return label;
    }

    /// <summary>
    /// 创建图片视图（支持点击下载）
    /// </summary>
    private static View CreateImageView(ContentElement element, ScrollView? ownerScrollView = null, bool enableImageVirtualization = false)
    {
        if (string.IsNullOrEmpty(element.Url))
        {
            Debug.WriteLine("⚠️ 图片 URL 为空");
            return new Label { Text = "[图片加载失败]" };
        }

        try
        {
            // 验证 URL 格式
            if (!Uri.TryCreate(element.Url, UriKind.Absolute, out var uri))
            {
                Debug.WriteLine($"⚠️ 无效的图片 URL: {element.Url}");
                return new Label { Text = "[图片 URL 无效]" };
            }

            // 如果是 GIF，则在 Android 上使用 GifImageView（尝试原生 GifDrawable），其它平台回退为普通 Image
            bool isGif = uri.AbsolutePath.EndsWith(".gif", StringComparison.OrdinalIgnoreCase) ||
                         element.FileName?.EndsWith(".gif", StringComparison.OrdinalIgnoreCase) == true;

            if (isGif && DeviceInfo.Platform == DevicePlatform.Android)
            {
                var gifView = new GifImageView(element.Url, element.ImageWidth, element.ImageHeight);

                // 点击预览：在 Android 上使用 ShowGif
                var tapGestureGif = new TapGestureRecognizer();
                tapGestureGif.Tapped += (s, e) => PCBetaMAUI.Services.ImageOverlayManager.ShowGif(element.Url);
                gifView.GestureRecognizers.Add(tapGestureGif);

                // 如果启用了虚拟化并且提供了滚动容器，则包装 VirtualizingImageView 的占位逻辑
                if (enableImageVirtualization && ownerScrollView != null)
                {
                    double reservedHeight = element.ImageHeight > 0 ? element.ImageHeight : 200;
                    // 使用内部的 fallback image 来虚拟化：创建一个 Image 占位并传入 VirtualizingImageView
                    var placeholderImg = new Image { Aspect = Aspect.AspectFit };
                    placeholderImg.WidthRequest = element.ImageWidth > 0 ? Math.Min(element.ImageWidth, 300) : -1;
                    _ = LoadImageAsync(placeholderImg, element.Url);
                    return new VirtualizingImageView(placeholderImg, reservedHeight, ownerScrollView);
                }

                return gifView;
            }

            var image = new Image
            {
                Aspect = Aspect.AspectFit,
                Margin = new Thickness(0, 10),
            };

            // 如果指定了宽度和高度
            if (element.ImageWidth > 0)
            {
                image.WidthRequest = Math.Min(element.ImageWidth, 300); // 最大宽度 300
                if (element.ImageHeight > 0)
                    image.HeightRequest = element.ImageHeight * (element.ImageWidth <= 300 ? element.ImageWidth / 300 : 1);
            }

            // 添加点击手势：显示全屏图片查看器（使用 CommunityToolkit Popup，避免页面导航导致的生命周期重载）
            var tapGesture = new TapGestureRecognizer();
            tapGesture.Tapped += async (s, e) =>
            {
                try
                {
                    if (isGif && DeviceInfo.Platform == DevicePlatform.Android)
                    {
                        PCBetaMAUI.Services.ImageOverlayManager.ShowGif(element.Url);
                    }
                    else
                    {
                        PCBetaMAUI.Services.ImageOverlayManager.Show(image.Source, element.Url);
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"❌ 打开图片弹窗失败: {ex.Message}");
                }
            };
            image.GestureRecognizers.Add(tapGesture);
            var base64Title = new Label
            {
                Text = "Base64 图片",
                FontSize = 14,
                FontAttributes = FontAttributes.Bold,
                TextColor = Application.Current?.RequestedTheme == AppTheme.Dark
                    ? Color.FromArgb("#FFD166")
                    : Color.FromArgb("#8A5A00")
            };
                // 如果启用了图片虚拟化并且提供了滚动容器，则创建一个占位容器用于按需显示/隐藏图片，且不改变布局高度
                if (enableImageVirtualization && ownerScrollView != null)
                {
                    if (element.IsBase64Image)
                    {
                        var base64Panel = new Border
                        {
                            Padding = new Thickness(10, 8),
                            Margin = new Thickness(0, 5),
                            Stroke = Color.FromArgb("#E6B566"),
                            StrokeThickness = 1,
                            StrokeShape = new RoundRectangle { CornerRadius = 5 },
                            BackgroundColor = Application.Current?.RequestedTheme == AppTheme.Dark
                                ? Color.FromArgb("#3A321E")
                                : Color.FromArgb("#FFF8E1"),
                            Content = new VerticalStackLayout
                            {
                                Spacing = 4,
                                Children =
                                {
                                    base64Title,
                                    image,
                                    CreateBase64DownloadButton(element)
                                }
                            }
                        };
                        _ = LoadImageAsync(image, element.Url);
                        return base64Panel;
                    }

                    // 使用已知图片高度（如果有）作为保留高度，否则使用默认值
                    double reservedHeight = element.ImageHeight > 0 ? element.ImageHeight : 200;
                    _ = LoadImageAsync(image, element.Url);
                    return new VirtualizingImageView(image, reservedHeight, ownerScrollView);
                }

                _ = LoadImageAsync(image, element.Url);
                if (element.IsBase64Image)
                {
                    return new Border
                    {
                        Padding = new Thickness(10, 8),
                        Margin = new Thickness(0, 5),
                        Stroke = Color.FromArgb("#E6B566"),
                        StrokeThickness = 1,
                        StrokeShape = new RoundRectangle { CornerRadius = 5 },
                        BackgroundColor = Application.Current?.RequestedTheme == AppTheme.Dark
                            ? Color.FromArgb("#3A321E")
                            : Color.FromArgb("#FFF8E1"),
                        Content = new VerticalStackLayout
                        {
                            Spacing = 4,
                            Children =
                            {
                                base64Title,
                                image,
                                CreateBase64DownloadButton(element)
                            }
                        }
                    };
                }

                return image;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"❌ 创建图片视图错误: {ex.Message}");
                return new Label { Text = $"[图片加载错误]" };
            }
        }

    private static Button CreateBase64DownloadButton(ContentElement element)
    {
        var button = new Button
        {
            Text = "下载图片",
            FontSize = 12,
            Padding = new Thickness(12, 5),
            HorizontalOptions = LayoutOptions.Start,
            BackgroundColor = Color.FromArgb("#D2691E"),
            TextColor = Colors.White
        };

        button.Clicked += async (_, _) =>
            await OnAttachmentDownloadClicked(element.Url, element.FileName);
        return button;
    }

    private static async Task LoadImageAsync(Image image, string imageUrl)
    {
        try
        {
            Debug.WriteLine($"🖼️ 开始下载帖子图片/表情: {imageUrl}");
            var imageSource = await ImageDataLoader.LoadAsync(imageUrl);
            if (imageSource == null)
            {
                Debug.WriteLine($"⚠️ 图片加载结果为空: {imageUrl}");
                return;
            }

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                image.Source = imageSource;
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 网络图片/表情加载失败: {imageUrl}");
            Debug.WriteLine($"   异常类型: {ex.GetType().FullName}");
            Debug.WriteLine($"   异常信息: {ex.Message}");
            Debug.WriteLine($"   InnerException: {ex.InnerException?.Message ?? "无"}");
        }
    }

    /// <summary>
    /// 简单的虚拟化图片容器：保持占位高度不变，通过监听 ScrollView 的 Scrolled 事件在视口外隐藏图片以释放内存（只是隐藏图片内容，不移除容器）
    /// 注意：此实现对 Android 使用原生可见性检测以提高准确性；其他平台退回到简单的测量比较。
    /// </summary>
    private class VirtualizingImageView : ContentView
    {
        private readonly Image _image;
        private readonly View _placeholder;
        private readonly ScrollView _ownerScrollView;
        private readonly double _reservedHeight;

        public VirtualizingImageView(Image image, double reservedHeight, ScrollView ownerScrollView)
        {
            _image = image;
            _reservedHeight = reservedHeight;
            _ownerScrollView = ownerScrollView;

            HeightRequest = _reservedHeight;
            // 占位视图保留空间，不可见但占位
            _placeholder = new BoxView { BackgroundColor = Colors.Transparent, HeightRequest = _reservedHeight };

            // 初始：显示图片，隐藏占位
            _image.IsVisible = true;
            _placeholder.IsVisible = false;

            var grid = new Grid();
            grid.Add(_placeholder);
            grid.Add(_image);
            Content = grid;

            // 订阅滚动事件
            _ownerScrollView.Scrolled += OwnerScrollView_Scrolled;

            // 也在大小变化时检查一次
            SizeChanged += (s, e) => CheckVisibility();

            // 延迟首次检查，等布局完成
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                await Task.Delay(60);
                CheckVisibility();
            });
        }

        public void ConfigureLogoLayout(double width, double height)
        {
            WidthRequest = width;
            HeightRequest = height;
            _image.Aspect = Aspect.AspectFit;
            _image.WidthRequest = width;
            _image.HeightRequest = height;
            _placeholder.WidthRequest = width;
            _placeholder.HeightRequest = height;
        }

        private void OwnerScrollView_Scrolled(object? sender, ScrolledEventArgs e)
        {
            CheckVisibility();
        }

        private void CheckVisibility()
        {
            try
            {
                // 如果没有 handler，等下一次
                if (Handler == null)
                    return;

#if ANDROID
                var nativeView = Handler.PlatformView as Android.Views.View;
                if (nativeView != null)
                {
                    var rect = new Android.Graphics.Rect();
                    bool visible = nativeView.GetGlobalVisibleRect(rect);
                    // 如果在屏幕上可见区域高度为0，视为不可见
                    bool isVisibleOnScreen = visible && rect.Height() > 0;
                    ToggleImageVisibility(isVisibleOnScreen);
                    return;
                }
#endif

                // 跨平台回退：基于父滚动位置和自身相对位置的简单判断
                if (_ownerScrollView.Content is Layout contentLayout)
                {
                    double y = 0;
                    // 计算自身在 contentLayout 内的大致 Y 值
                    foreach (var child in contentLayout.Children)
                    {
                        if (child == this)
                            break;
                        y += child.Height;
                    }

                    double scrollY = _ownerScrollView.ScrollY;
                    double viewportTop = scrollY;
                    double viewportBottom = scrollY + _ownerScrollView.Height;

                    double elementTop = y;
                    double elementBottom = y + _reservedHeight;

                    bool intersects = !(elementBottom < viewportTop || elementTop > viewportBottom);
                    ToggleImageVisibility(intersects);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"❌ VirtualizingImageView CheckVisibility 错误: {ex.Message}");
            }
        }

        private void ToggleImageVisibility(bool show)
        {
            // 当图片需要隐藏时，隐藏 _image 并显示占位，反之则加载图片并显示
            if (show)
            {
                if (!_image.IsVisible)
                {
                    _placeholder.IsVisible = false;
                    _image.IsVisible = true;
                }
            }
            else
            {
                if (_image.IsVisible)
                {
                    // 隐藏图片，但保留占位空间
                    _image.IsVisible = false;
                    _placeholder.IsVisible = true;
                }
            }
        }

        protected override void OnParentSet()
        {
            base.OnParentSet();
            if (Parent == null)
            {
                try
                {
                    _ownerScrollView.Scrolled -= OwnerScrollView_Scrolled;
                }
                catch { }
            }
        }
    }

    /// <summary>
    /// 创建附件块 - 显示完整的附件信息（文件名、大小、下载次数、上传时间）
    ///  增强：显示完整的附件元数据
    ///  修复：现在支持传入 Referer，确保下载时使用正确的来源页面
    ///  改进：添加加载动画，下载时禁用按钮并显示旋转的加载指示器
    ///  新增：支持付费附件购买功能
    ///  新增：支持暗色模式
    /// </summary>
    private static View CreateAttachmentButton(ContentElement element, string? referer = null)
    {
        var isDarkMode = Application.Current?.RequestedTheme == AppTheme.Dark;
        var attachmentPanel = new Border
        {
            Stroke =Color.FromArgb("#E0E0E0"),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 15 },
            Margin = new Thickness(0),
            BackgroundColor = isDarkMode ? Color.FromArgb("#2D2D2D") : Color.FromArgb("#F0F0F0")
        };

        var attachmentContainer = new VerticalStackLayout
        {
            Padding = new Thickness(12),
            Spacing = 8
        };

        // 第一行：文件名 + 下载/购买按钮
        var headerGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection { new ColumnDefinition(GridLength.Star), new ColumnDefinition(new GridLength(100)) },
            RowDefinitions = new RowDefinitionCollection { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) },
            ColumnSpacing = 10,
            RowSpacing = 0,
        };

        // 文件名图标和文本
        var fileName = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 5,
            HorizontalOptions = LayoutOptions.FillAndExpand,
            VerticalOptions = LayoutOptions.Center,
            Margin = new Thickness(0, 0, 0, 10)
        };
        var fileNameIcon = new Label
        {
            Text = "\uE723",
            FontFamily = "Segoe Fluent Icons",
            FontSize = 16,
            VerticalOptions = LayoutOptions.Center,
            TextColor = isDarkMode ? Colors.White : Colors.Black,
        };
        Grid.SetColumn(fileNameIcon, 0);
        fileName.Add(fileNameIcon);

        var fileNameText = new Label
        {
            Text = element.FileName ?? "附件",
            FontSize = 14,
            FontAttributes = FontAttributes.Bold,
            MaxLines = 2,
            LineBreakMode = LineBreakMode.TailTruncation,
            HorizontalOptions = LayoutOptions.FillAndExpand,
            VerticalOptions = LayoutOptions.Center,
            TextColor = isDarkMode ? Colors.White : Colors.Black,
        };
        Grid.SetColumn(fileNameText, 1);
        fileName.Add(fileNameText);

        Grid.SetColumn(fileName, 0);
        Grid.SetRow(fileName, 0);
        headerGrid.Add(fileName);

        // 检查是否为付费附件
        var isPaidAttachment = element.SalePrice.HasValue && element.SalePrice.Value > 0;

        // 按钮文本和颜色
        var buttonText = isPaidAttachment ? $"购买 ({element.SalePrice} PB币) " : string.Empty;
        var buttonColor = isPaidAttachment ? Color.FromArgb("#FF9800") : Colors.DodgerBlue; // 购买按钮用橙色

        var actionButton = new Button
        {
            Text = buttonText,
            ImageSource = isPaidAttachment ? null : new FontImageSource
            {
                Glyph = "\uE896",
                Size = 20,
                Color = Colors.White,
                FontFamily = "Segoe Fluent Icons"
            },
            BackgroundColor = buttonColor,
            TextColor = Colors.White,
            Padding = new Thickness(0),
            FontSize = 11,
            CornerRadius = 5,
            WidthRequest = isPaidAttachment ? 85 : 50,
        };

        // 加载动画指示器（初始隐藏）
        var loadingIndicator = new ActivityIndicator
        {
            IsRunning = false,
            IsVisible = false,
            Color = Colors.White,
            Scale = 0.8,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
        };

        // 创建一个容器来放置按钮和加载动画，使它们重叠
        var buttonContainer = new Grid
        {
            WidthRequest = isPaidAttachment ? 85 : 70,
            HeightRequest = 35,
            ColumnDefinitions = new ColumnDefinitionCollection { new ColumnDefinition(GridLength.Star) },
            RowDefinitions = new RowDefinitionCollection { new RowDefinition(GridLength.Star) },
            Padding = new Thickness(0),
            ColumnSpacing = 0,
            RowSpacing = 0,
        };

        buttonContainer.Add(actionButton, 0, 0);
        buttonContainer.Add(loadingIndicator, 0, 0);

        //  修复：捕获参数并在点击时传入
        var attachmentUrl = element.Url;
        var attachmentFileName = element.FileName;
        var attachmentId = element.AttachmentId;
        var originalButtonColor = buttonColor;

        actionButton.Clicked += async (s, e) =>
        {
            // 禁用按钮并显示加载动画
            actionButton.IsEnabled = false;
            actionButton.BackgroundColor = Colors.Gray;  // 变灰色表示禁用
            actionButton.Opacity = 0.6;  // 降低透明度增强禁用效果
            loadingIndicator.IsVisible = true;
            loadingIndicator.IsRunning = true;

            try
            {
                if (isPaidAttachment)
                {
                    // 付费附件：显示购买确认窗口
                    await OnAttachmentBuyClicked(attachmentId, attachmentFileName, element.SalePrice ?? 0, referer);
                    await RefreshCurrentPage(); // 购买完成后刷新页面，更新附件状态
                }
                else
                {
                    // 免费附件：直接下载
                    await OnAttachmentDownloadClicked(attachmentUrl, attachmentFileName, referer);
                }
            }
            finally
            {
                // 完成后，启用按钮并隐藏加载动画
                actionButton.IsEnabled = true;
                actionButton.BackgroundColor = originalButtonColor;  // 恢复原始颜色
                actionButton.Opacity = 1.0;  // 恢复透明度
                loadingIndicator.IsRunning = false;
                loadingIndicator.IsVisible = false;
            }
        };

        Grid.SetColumn(buttonContainer, 1);
        Grid.SetRow(buttonContainer, 0);
        Grid.SetRowSpan(buttonContainer, 2);
        buttonContainer.HorizontalOptions = LayoutOptions.Center;
        headerGrid.Add(buttonContainer);

        // 第二行：文件大小 + 下载次数 + 售价信息
        var infoStack = new VerticalStackLayout
        {
            Spacing=5,
            Padding = new Thickness(0),
        };

        HorizontalStackLayout CreateInfoItem(string glyph, string text, Color textColor, double fontSize = 12, FontAttributes fontAttributes = FontAttributes.None)
        {
            var item = new HorizontalStackLayout
            {
                Spacing = 4,
                Padding = new Thickness(0),
                VerticalOptions = LayoutOptions.Center,
            };
            item.Add(new Label
            {
                Text = glyph,
                FontFamily = "Segoe Fluent Icons",
                FontSize = fontSize,
                TextColor = textColor,
                VerticalOptions = LayoutOptions.Center,
            });
            item.Add(new Label
            {
                Text = text,
                FontSize = fontSize,
                FontAttributes = fontAttributes,
                TextColor = textColor,
                MaxLines = 1,
                LineBreakMode = LineBreakMode.TailTruncation,
                HorizontalOptions = LayoutOptions.FillAndExpand,
                VerticalOptions = LayoutOptions.Center,
            });
            return item;
        }

        if (!string.IsNullOrEmpty(element.FileSize))
        {
            infoStack.Add(CreateInfoItem("\uE8A5", element.FileSize,
                isDarkMode ? Color.FromArgb("#B0B0B0") : Colors.Gray, fontSize: 14));
        }

        if (element.DownloadCount.HasValue && element.DownloadCount.Value > 0)
        {
            infoStack.Add(CreateInfoItem("\uE896", $"{element.DownloadCount} 次",
                isDarkMode ? Color.FromArgb("#B0B0B0") : Colors.Gray, fontSize: 14));
        }

        if (isPaidAttachment)
        {
            infoStack.Add(CreateInfoItem("\uE7B8", $"售价: {element.SalePrice} PB币",
                isDarkMode ? Color.FromArgb("#808080") : Colors.Gray, fontAttributes: FontAttributes.Bold, fontSize: 14));
        }

        if (!string.IsNullOrEmpty(element.UploadTime))
        {
            infoStack.Add(CreateInfoItem("\uE787", $"{element.UploadTime} 上传",
                isDarkMode ? Color.FromArgb("#808080") : Colors.Gray, fontSize: 14));
        }

        if (!string.IsNullOrWhiteSpace(element.Description))
        {
            infoStack.Add(CreateInfoItem("\uEF60", element.Description,
                isDarkMode ? Color.FromArgb("#B0B0B0") : Colors.Gray, fontSize: 14));
        }

        if (infoStack.Children.Count > 0)
        {
            Grid.SetColumn(infoStack, 0);
            Grid.SetRow(infoStack, 1);
            headerGrid.Add(infoStack);
        }

        attachmentContainer.Add(headerGrid);

        attachmentPanel.Content=attachmentContainer;

        return attachmentPanel;
    }

    /// <summary>
    /// 创建表情图片
    /// 改进：如果 URL 为空或无效，显示备用文本而不是空白
    /// </summary>
    private static View CreateEmojiImage(ContentElement element)
    {
        if (string.IsNullOrEmpty(element.Url))
        {
            // ✅ 修复：当 Url 为空时，使用 Text 作为备用显示文本
            // 这样可以避免返回空 Label，导致后续内容无法显示
            return new Label 
            { 
                Text = element.Text ?? "[表情]",
                FontSize = 16,  // 与表情图片大小相符
                VerticalOptions = LayoutOptions.Center,
                Margin = new Thickness(2, 0)
            };
        }

        try
        {
            // 统一通过 HttpClientManager 下载表情图片，确保使用 Cookie 并输出完整诊断信息
            var image = new Image
            {
                WidthRequest = 24,
                HeightRequest = 24,
                Aspect = Aspect.AspectFit,
                Margin = new Thickness(2, 0),
            };

            _ = LoadImageAsync(image, element.Url);

            return image;
        }
        catch (Exception ex)
        {
            // ✅ 修复：如果 URL 加载失败，显示备用文本而不是空白
            Debug.WriteLine($"⚠️ 表情图片加载失败 ({element.Url}): {ex.Message}");
            return new Label 
            { 
                Text = element.Text ?? "[表情]",
                FontSize = 16,
                VerticalOptions = LayoutOptions.Center,
                Margin = new Thickness(2, 0)
            };
        }
    }

    /// <summary>
    /// 创建内容被锁定时显示的提示面板。
    /// </summary>
    private static View CreateLockedPanel(ContentElement element)
    {
        return new Border
        {
            Padding = new Thickness(10, 8),
            Margin = new Thickness(0, 5),
            Stroke = Color.FromArgb("#E6B566"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 5 },
            BackgroundColor = Application.Current?.RequestedTheme == AppTheme.Dark
                ? Color.FromArgb("#3A321E")
                : Color.FromArgb("#FFF8E1"),
            Content = new Label
            {
                Text = element.Text ?? string.Empty,
                FontSize = 12,
                LineBreakMode = LineBreakMode.WordWrap,
                TextColor = Application.Current?.RequestedTheme == AppTheme.Dark
                    ? Color.FromArgb("#FFD166")
                    : Color.FromArgb("#8A5A00")
            }
        };
    }

    /// <summary>
    /// 创建代码块
    ///  新增：支持暗色模式
    /// </summary>
    private static View CreateCodeBlock(ContentElement element, bool isHorizontal = false)
    {
        var isDarkMode = Application.Current?.RequestedTheme == AppTheme.Dark;
        var frame = new Frame
        {
            BorderColor = Colors.Gray,
            CornerRadius = 8,
            Padding = new Thickness(12),
            Margin = new Thickness(0, 10),
            BackgroundColor = isDarkMode ? Color.FromArgb("#3D3D3D") : Color.FromArgb("#F5F5F5"),
        };

        var label = new Label
        {
            Text = element.Text ?? string.Empty,
            FontSize = isHorizontal ? 10 : 12,
            FontFamily = "Courier New",
            LineBreakMode = isHorizontal ? LineBreakMode.TailTruncation : LineBreakMode.CharacterWrap,
            TextColor = isDarkMode ? Colors.White : Colors.Black,
        };

        if (isHorizontal)
        {
            label.MaximumWidthRequest = 150;
        }

        frame.Content = label;
        return frame;
    }

    /// <summary>
    /// 创建引用块
    ///  修复：添加 Title 显示，显示引用者和时间信息
    ///  新增：支持暗色模式
    /// </summary>
    private static View CreateQuoteBlock(ContentElement element, bool isHorizontal = false)
    {
        var isDarkMode = Application.Current?.RequestedTheme == AppTheme.Dark;
        var outerContainer = new VerticalStackLayout
        {
            Spacing = 0,
            Padding = new Thickness(0),
            Margin = new Thickness(0, isHorizontal ? 0 : 10),
            //BackgroundColor = isDarkMode ? Colors.LightGray: Colors.Gray
        };

        //  修复：显示 Title（如果有）- 包含引用者和时间信息
        if (!string.IsNullOrEmpty(element.Title))
        {
            var titleLabel = new Label
            {
                Text = "[引用]  "+element.Title,
                FontSize = isHorizontal ? 10 : 12,
                FontAttributes = FontAttributes.Bold,
                TextColor =  isDarkMode ? Color.FromArgb("#7FA3FF") : Color.FromArgb("#4C6EF5"),
                LineBreakMode = LineBreakMode.WordWrap,
                Padding = new Thickness(isHorizontal ? 6 : 12, 8, isHorizontal ? 6 : 12, 4),
                BackgroundColor = isDarkMode ? Color.FromArgb("#334155") : Color.FromArgb("#f2f2f2")
            };

            outerContainer.Add(titleLabel);
        }

        // 引用内容容器 - Grid 结构
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection { new ColumnDefinition(8), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 0,
            Padding = new Thickness(0),
        };

        // 左侧边框
        var border = new BoxView
        {
            Color = Colors.Blue,
            WidthRequest = 4,
        };
        grid.Add(border, 0, 0);

        // 引用内容
        var content = new Border
        {
            Stroke =Color.FromArgb("#E0E0E0"),
            StrokeThickness = 0,
            //StrokeShape = new RoundRectangle { CornerRadius = 5 },
            Padding = new Thickness(isHorizontal ? 6 : 12),
            Margin = new Thickness(0),
            BackgroundColor = isDarkMode ? Color.FromArgb("#1E1E1E") : Color.FromArgb("#F9F9F9"),
        };

        var label = new Label
        {
            Text = element.Text ?? string.Empty,
            FontSize = isHorizontal ? 10 : 13,
            LineBreakMode = isHorizontal ? LineBreakMode.TailTruncation : LineBreakMode.WordWrap,
            TextColor = isDarkMode ? Color.FromArgb("#B0B0B0") : Colors.Gray,
        };

        if (isHorizontal)
        {
            label.MaximumWidthRequest = 150;
        }

        content.Content = label;
        grid.Add(content, 1, 0);

        outerContainer.Add(grid);
        return outerContainer;
    }

     /// <summary>
     /// 解析查询字符串为参数字典
     /// </summary>
     private static Dictionary<string, string> ParseQueryString(string query)
     {
         var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

         if (string.IsNullOrEmpty(query))
             return parameters;

         // 分割参数对
         var pairs = query.Split('&');
         foreach (var pair in pairs)
         {
             var keyValue = pair.Split('=');
             if (keyValue.Length >= 2)
             {
                 var key = Uri.UnescapeDataString(keyValue[0]);
                 var value = Uri.UnescapeDataString(keyValue[1]);
                 parameters[key] = value;
             }
         }

         return parameters;
     }

     /// <summary>
     /// 创建表格单元格容器
     /// 将单元格内的所有元素（支持多行通过 LineBreak）横向或纵向布局
     ///  改进：容器填满分配的单元格宽度，横向文本使用 ScrollView 支持横向滚动
     ///  修复：添加 referer 参数，用于文件下载
     /// </summary>
     private static View CreateTableCell(ContentElement element, string? referer = null)
     {
         // 创建一个垂直布局容器来包含单元格内的所有元素
         var cellContainer = new VerticalStackLayout
         {
             Spacing = 0,
             Padding = new Thickness(0),
             //  关键：让单元格容器填满分配的宽度
             HorizontalOptions = LayoutOptions.Fill,
         };

         if (element.Children != null && element.Children.Count > 0)
         {
             // 当前水平组的临时容器
             HorizontalStackLayout? currentHorizontalLayout = null;

             foreach (var childElement in element.Children)
             {
                 if (childElement.Type == ContentElementType.LineBreak)
                 {
                     // LineBreak：结束当前水平布局，开始新行
                     currentHorizontalLayout = null;
                     // 添加行分隔符（可选的垂直空间）
                     cellContainer.Add(new BoxView 
                     { 
                         HeightRequest = 0,
                         BackgroundColor = Colors.Transparent 
                     });
                     continue;
                 }

                 // 检查是否有 HorizontalGroupId（表示应该横向排列）
                 if (!string.IsNullOrEmpty(childElement.HorizontalGroupId))
                 {
                     // 如果当前没有水平布局，或者分组 ID 改变了，创建新的
                     if (currentHorizontalLayout == null || 
                         currentHorizontalLayout.ClassId != childElement.HorizontalGroupId)
                     {
                         currentHorizontalLayout = new HorizontalStackLayout
                         {
                             Spacing = 2,
                             Padding = new Thickness(0),
                             VerticalOptions = LayoutOptions.Start,
                             ClassId = childElement.HorizontalGroupId,
                             HorizontalOptions = LayoutOptions.Start,
                         };

                         //  新增：为水平布局包装 ScrollView，支持横向滚动
                         var horizontalScrollView = new ScrollView
                         {
                             Orientation = ScrollOrientation.Horizontal,
                             HorizontalScrollBarVisibility = ScrollBarVisibility.Always,
                             VerticalScrollBarVisibility = ScrollBarVisibility.Never,
                             Content = currentHorizontalLayout,
                             HeightRequest = 50,
                             HorizontalOptions = LayoutOptions.Fill,
                         };
                         cellContainer.Add(horizontalScrollView);
                     }

                     //  修复：传入 referer 参数
                     var view = ConvertElementToView(childElement, isHorizontal: true, referer);
                     if (view != null)
                     {
                         currentHorizontalLayout.Add(view);
                     }
                 }
                 else
                 {
                     // 没有 HorizontalGroupId：垂直排列
                     currentHorizontalLayout = null;
                     //  修复：传入 referer 参数
                     var view = ConvertElementToView(childElement, isHorizontal: false, referer);
                     if (view != null)
                     {
                         cellContainer.Add(view);
                     }
                 }
             }
         }

         return cellContainer;
     }

    /// <summary>
    /// 创建表格视图
    /// 新结构：Table → TableRow → TableCell → Elements
    /// 每个 TableRow 包含多个 TableCell，正确表示行列结构
    ///  改进：填满父容器宽度，不留空白
    /// </summary>
    private static View CreateTableView(ContentElement element)
    {
        var stackLayout = new VerticalStackLayout
        {
            Margin = new Thickness(0, 10),
            Spacing = 0,
            BackgroundColor = Colors.Gray,
            //  关键：让 StackLayout 填满可用宽度
            HorizontalOptions = LayoutOptions.Fill,
        };

        if (element.Children != null && element.Children.Count > 0)
        {
            int rowCount = 0;
            foreach (var rowElement in element.Children)
            {
                //  新结构：直接处理 TableRow
                if (rowElement.Type == ContentElementType.TableRow)
                {
                    var rowView = CreateTableRowView(rowElement, element.ColumnCount);
                    stackLayout.Add(rowView);
                    rowCount++;
                }
            }

            Debug.WriteLine($" 表格渲染：{rowCount} 行 × {element.ColumnCount} 列");
        }

        //  改进：不使用 ScrollView 包装，让表格直接填满父容器
        // ScrollView 会干扰宽度计算
        return stackLayout;
    }

    /// <summary>
    /// 创建表格行视图
    /// 新方法：直接处理 TableRow 元素
    /// TableRow.Children 包含多个 TableCell
    ///  改进：使用 Star GridLength 填满可用宽度，每列等宽
    ///  新增：支持暗色模式
    /// </summary>
    private static View CreateTableRowView(ContentElement rowElement, int columnCount)
    {
        var isDarkMode = Application.Current?.RequestedTheme == AppTheme.Dark;
        var grid = new Grid
        {
            ColumnSpacing = 1,
            RowSpacing = 0,
            BackgroundColor = Colors.Gray,
            Padding = new Thickness(0),
            //  关键：让 Grid 填满可用宽度
            HorizontalOptions = LayoutOptions.Fill,
        };

        //  改进：使用 Star 让所有列等宽填满可用宽度
        // Star 分布：每列获得等份的可用宽度，确保填满屏幕宽度
        for (int i = 0; i < columnCount; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        // 添加行中的每个单元格
        if (rowElement.Children != null)
        {
            int columnIndex = 0;
            foreach (var cellElement in rowElement.Children)
            {
                if (columnIndex >= columnCount)
                    break;

                var columnSpan = Math.Clamp(cellElement.ColumnSpan, 1, columnCount - columnIndex);

                // 为每个单元格创建容器
                var cellFrame = new Frame
                {
                    BorderColor = Colors.Gray,
                    CornerRadius = 0,
                    Padding = new Thickness(8),
                    Margin = new Thickness(0),
                    BackgroundColor = isDarkMode ? Color.FromArgb("#1E1E1E") : Colors.White,
                    //  让 Frame 填满分配的列宽
                    HorizontalOptions = LayoutOptions.Fill,
                };

                //  处理 TableCell 类型
                View cellContent;
                if (cellElement.Type == ContentElementType.TableCell)
                {
                    // TableCell 已经包含了单元格内的所有内容，直接渲染
                    cellContent = CreateTableCell(cellElement);
                }
                else
                {
                    // 其他类型：转换为通用视图
                    cellContent = ConvertElementToView(cellElement, isHorizontal: false) ?? 
                                 CreateTextLabel(cellElement, isHorizontal: false);
                }

                cellFrame.Content = cellContent;
                grid.Add(cellFrame, columnIndex, 0);
                Grid.SetColumnSpan(cellFrame, columnSpan);
                columnIndex += columnSpan;
            }
        }

        return grid;
    }

    /// <summary>
    /// 创建表格行视图（旧方法 - 保留以兼容现有代码）
    /// 支持单元格内的复杂内容（链接、图片、加粗文本等）
    /// </summary>
    private static View CreateTableRow(List<ContentElement> cells, int columnCount = 0)
    {
        // 如果未指定列数，从单元格数量推导
        if (columnCount <= 0)
        {
            columnCount = cells.Count > 0 ? cells.Count : 1;
        }

        var grid = new Grid
        {
            ColumnSpacing = 1,
            RowSpacing = 0,
            BackgroundColor = Colors.Gray,
            Padding = new Thickness(0),
        };

        // 根据列数设置列定义（而不是根据单元格数量）
        for (int i = 0; i < columnCount; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        // 添加单元格
        for (int i = 0; i < cells.Count && i < columnCount; i++)
        {
            var cellElement = cells[i];

            // 为每个单元格创建容器
            var cellFrame = new Frame
            {
                BorderColor = Colors.Gray,
                CornerRadius = 0,
                Padding = new Thickness(8),
                Margin = new Thickness(0),
                BackgroundColor = Colors.White,
            };

            // 根据元素类型创建单元格内容
            View cellContent;

            //  处理新的 TableCell 类型
            if (cellElement.Type == ContentElementType.TableCell)
            {
                // TableCell 已经包含了单元格内的所有内容，直接渲染
                cellContent = CreateTableCell(cellElement);
            }
            // 检查是否是多元素单元格（包含 LineBreak 或多个内容元素）
            else if (cellElement.Type == ContentElementType.Text && 
                cellElement.HorizontalGroupId == "multi_element_cell" && 
                cellElement.Children != null && cellElement.Children.Count > 1)
            {
                // 多元素单元格：使用 VerticalStackLayout 来显示多行内容
                var stackLayout = new VerticalStackLayout
                {
                    Spacing = 0,
                    Padding = new Thickness(0),
                };

                foreach (var childElement in cellElement.Children)
                {
                    if (childElement.Type == ContentElementType.LineBreak)
                    {
                        // 换行：添加空白区域
                        stackLayout.Add(new BoxView { HeightRequest = 8, BackgroundColor = Colors.Transparent });
                    }
                    else if (childElement.Type == ContentElementType.Link)
                    {
                        stackLayout.Add(CreateLinkLabel(childElement));
                    }
                    else if (childElement.Type == ContentElementType.Bold)
                    {
                        stackLayout.Add(CreateBoldLabel(childElement, isHorizontal: false));
                    }
                    else if (childElement.Type == ContentElementType.Text)
                    {
                        stackLayout.Add(CreateTextLabel(childElement, isHorizontal: false));
                    }
                    else if (childElement.Type == ContentElementType.Image)
                    {
                        stackLayout.Add(CreateImageView(childElement));
                    }
                    else
                    {
                        var view = ConvertElementToView(childElement, isHorizontal: false);
                        if (view != null)
                            stackLayout.Add(view);
                    }
                }

                cellContent = stackLayout;
            }
            else if (cellElement.Type == ContentElementType.Link)
            {
                // 链接单元格
                cellContent = CreateLinkLabel(cellElement);
            }
            else if (cellElement.Type == ContentElementType.Bold)
            {
                // 加粗文本单元格
                cellContent = CreateBoldLabel(cellElement, isHorizontal: false);
            }
            else if (cellElement.Type == ContentElementType.Text)
            {
                // 普通文本单元格
                cellContent = CreateTextLabel(cellElement, isHorizontal: false);
            }
            else if (cellElement.Type == ContentElementType.Image)
            {
                // 图片单元格
                cellContent = CreateImageView(cellElement);
            }
            else if (cellElement.Type == ContentElementType.LineBreak)
            {
                // 换行 - 在表格单元格中应该显示为垂直空间
                cellContent = new Label { Text = "", HeightRequest = 10 };
            }
            else
            {
                // 其他类型：转换为通用视图
                cellContent = ConvertElementToView(cellElement, isHorizontal: false) ?? CreateTextLabel(cellElement, isHorizontal: false);
            }

            // 处理链接的特殊情况（CreateLinkLabel 返回的可能是 Frame）
            if (cellContent is Frame linkFrame && cellElement.Type == ContentElementType.Link)
            {
                cellFrame.Content = linkFrame.Content;
            }
            else
            {
                cellFrame.Content = cellContent;
            }

            grid.Add(cellFrame, i, 0);
        }

        return grid;
    }

    // ⚠️ 旧方法已删除 - 不再需要按列数或分隔符分组
    // 新的表格结构使用 TableRow 容器，直接包含 TableCell 元素
    // 这使得行列结构更清晰，渲染逻辑更简单

    /// <summary>
    /// 创建换行符（空白区域）
    /// </summary>
    private static View CreateLineBreak()
    {
        return new BoxView
        {
            HeightRequest = 1,
            BackgroundColor = Colors.Transparent,
            Margin = new Thickness(0, 5),
        };
    }

    /// <summary>
    /// 创建分隔符
    /// </summary>
    private static View CreateSeparator()
    {
        return new BoxView
        {
            HeightRequest = 1,
            BackgroundColor = Colors.LightGray,
            Margin = new Thickness(0, 10),
        };
    }


    /// <summary>
    /// 从 Shell 导航栈获取当前页面
    /// </summary>
    private static ContentPage? GetCurrentPageFromShell()
    {
        try
        {
            var shell = Shell.Current;
            if (shell != null)
            {
                // 获取导航栈中的当前页面
                var navigation = shell.Navigation;
                if (navigation.NavigationStack.Count > 0)
                {
                    var currentPage = navigation.NavigationStack[navigation.NavigationStack.Count - 1];
                    return currentPage as ContentPage;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 从 Shell 获取页面失败: {ex.Message}");
        }

        return null;
    }

    /// <summary>
    /// 刷新当前页面
    ///  新增：支持购买完成后刷新页面
    /// 支持 ThreadContentPage 和其他带有 RefreshAsync 方法的页面
    ///  改进：更强大的页面查找和刷新机制
    /// </summary>
    private static async Task RefreshCurrentPage()
    {
        try
        {
            // 方案1：尝试从 Shell 的导航栈获取当前页面
            ContentPage? currentPage = GetCurrentPageFromShell();

            if (currentPage == null)
            {
                // 方案2：从应用程序主窗口获取
                currentPage = Application.Current?.Windows[0].Page as ContentPage;
            }

            Debug.WriteLine($"🔍 当前页面类型: {currentPage?.GetType().Name ?? "null"}");

            if (currentPage != null)
            {
                // 尝试调用页面上的刷新方法
                if (await TryInvokeRefreshAsync(currentPage))
                {
                    Debug.WriteLine(" 页面刷新成功（使用 RefreshAsync）");
                    return;
                }

                // 如果页面有 ViewModel，尝试调用 ViewModel 的刷新方法
                var viewModel = currentPage.BindingContext;
                if (viewModel != null)
                {
                    Debug.WriteLine($"🔍 ViewModel 类型: {viewModel.GetType().Name}");
                    if (await TryInvokeRefreshAsync(viewModel))
                    {
                        Debug.WriteLine(" 页面刷新成功（使用 ViewModel.RefreshAsync）");
                        return;
                    }
                }

                Debug.WriteLine("⚠️ 当前页面或 ViewModel 不支持刷新");
            }
            else
            {
                Debug.WriteLine("⚠️ 无法获取当前页面");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 页面刷新失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 尝试调用对象上的 RefreshAsync 方法（使用反射）
    /// 支持任何具有 public async Task RefreshAsync() 方法的对象
    /// </summary>
    private static async Task<bool> TryInvokeRefreshAsync(object? target)
    {
        if (target == null)
            return false;

        try
        {
            var refreshMethod = target.GetType().GetMethod(
                "RefreshAsync",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance,
                null,
                System.Type.EmptyTypes,
                null
            );

            if (refreshMethod != null && refreshMethod.ReturnType == typeof(Task))
            {
                Debug.WriteLine($"🔄 调用 {target.GetType().Name}.RefreshAsync()...");
                var task = (Task?)refreshMethod.Invoke(target, null);
                if (task != null)
                {
                    await task;
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 调用 RefreshAsync 失败: {ex.Message}");
        }

        return false;
    }

    /// <summary>
    /// 链接点击事件处理
    /// 支持：
    /// 1. 论坛内部链接（viewthread）- 导航到 ThreadContentPage
    /// 2. 论坛板块链接（forum）- 导航到 ThreadListPage
    /// 3. 可下载资源 - 使用 FileSaver
    /// 4. 其他链接 - 使用浏览器打开
    /// </summary>
    private static async Task OnLinkTapped(string? url, string? title)
    {
        if (string.IsNullOrEmpty(url))
            return;

        try
        {
            // 检查是否为论坛内部链接
            if (IsInternalForumLink(url, out var linkType, out var linkParams))
            {
                await HandleInternalForumLink(linkType, linkParams);
                return;
            }

            // 检查是否为可下载的文件类型
            if (IsDownloadableUrl(url))
            {
                var downloadService = new FileDownloadService();
                await downloadService.DownloadAndSaveFileAsync(url, title);
            }
            else
            {
                // 普通链接在浏览器中打开
                await Launcher.OpenAsync(new Uri(url));
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 打开链接错误: {ex.Message}");
            await Application.Current?.Windows[0].Page?.DisplayAlertAsync("错误", $"无法打开链接: {ex.Message}", "确定");
        }
    }

    /// <summary>
    /// 检查是否为论坛内部链接
    /// </summary>
    private static bool IsInternalForumLink(string url, out string linkType, out Dictionary<string, string> parameters)
    {
        linkType = string.Empty;
        parameters = new Dictionary<string, string>();

        if (string.IsNullOrEmpty(url))
            return false;

        var lowerUrl = url.ToLower();

        // 检查是否为viewthread链接（查看帖子）
        // 格式1: https://bbs.pcbeta.com/viewthread-XXXXX-X-X.html
        // 格式2: https://bbs.pcbeta.com/forum.php?mod=viewthread&tid=XXXXXX
        if (lowerUrl.Contains("viewthread"))
        {
            linkType = "viewthread";
            ExtractViewThreadParams(url, parameters);
            return !string.IsNullOrEmpty(parameters.ContainsKey("tid") ? parameters["tid"] : null);
        }

        // 检查是否为forum链接（查看板块）
        // 格式: https://bbs.pcbeta.com/forum-XXX-X.html 或 https://bbs.pcbeta.com/forum-HarmonyOS-1.html
        if (lowerUrl.Contains("forum-") && !lowerUrl.Contains("viewthread"))
        {
            linkType = "forum";
            ExtractForumParams(url, parameters);
            return !string.IsNullOrEmpty(parameters.ContainsKey("fid") ? parameters["fid"] : null);
        }

        return false;
    }

    /// <summary>
    /// 提取 viewthread 链接的参数
    /// </summary>
    private static void ExtractViewThreadParams(string url, Dictionary<string, string> parameters)
    {
        try
        {
            var lowerUrl = url.ToLower();

            // 尝试从查询字符串中提取 tid（格式: ?mod=viewthread&tid=2069023）
            var questionIndex = url.IndexOf('?');
            if (questionIndex > -1)
            {
                var query = url.Substring(questionIndex + 1);
                var queryParams = ParseQueryString(query);

                if (queryParams.TryGetValue("tid", out var tid))
                {
                    parameters["tid"] = tid;
                    if (queryParams.TryGetValue("page", out var page))
                        parameters["page"] = page;
                    Debug.WriteLine($"🔗 提取 viewthread 参数（查询字符串）: tid={tid}, page={page ?? "1"}");
                    return;
                }
            }

            // 尝试从路径中提取 tid（格式: viewthread-2069023-X-X.html）
            var match = Regex.Match(lowerUrl, @"viewthread[/-](\d+)[/-]", RegexOptions.IgnoreCase);
            if (match.Success && match.Groups.Count > 1)
            {
                parameters["tid"] = match.Groups[1].Value;
                Debug.WriteLine($"🔗 提取 viewthread 参数（路径）: tid={match.Groups[1].Value}");
                return;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 提取 viewthread 参数失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 提取 forum 链接的参数
    /// </summary>
    private static void ExtractForumParams(string url, Dictionary<string, string> parameters)
    {
        try
        {
            var lowerUrl = url.ToLower();

            // 格式: forum-573-1.html 或 forum-HarmonyOS-1.html
            // 提取第一个参数作为 fid（可能是数字或名称）
            var match = Regex.Match(lowerUrl, @"forum[/-]([^/-]+)[/-]", RegexOptions.IgnoreCase);
            if (match.Success && match.Groups.Count > 1)
            {
                var forumId = match.Groups[1].Value;
                parameters["fid"] = forumId;

                // 尝试提取页码
                var pageMatch = Regex.Match(lowerUrl, @"forum[/-][^/-]+[/-](\d+)");
                if (pageMatch.Success && pageMatch.Groups.Count > 1)
                {
                    parameters["page"] = pageMatch.Groups[1].Value;
                }

                var pageValue = parameters.ContainsKey("page") ? parameters["page"] : "1";
                Debug.WriteLine($"🔗 提取 forum 参数: fid={forumId}, page={pageValue}");
                return;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"⚠️ 提取 forum 参数失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 处理论坛内部链接导航
    /// </summary>
    private static async Task HandleInternalForumLink(string linkType, Dictionary<string, string> parameters)
    {
        try
        {
            var navigationService = new NavigationService();
            var apiService = new ApiService();

            if (linkType == "viewthread")
            {
                // 导航到 ThreadContentPage
                if (parameters.TryGetValue("tid", out var tid))
                {
                    var page = parameters.ContainsKey("page") ? parameters["page"] : "1";
                    Debug.WriteLine($"📄 导航到 viewthread: tid={tid}, page={page}");

                    // 获取帖子信息以获取标题
                    try
                    {
                        int pageNum = int.Parse(page);
                        var threadContent = await apiService.GetThreadContentAsync(tid, pageNum);
                        var threadTitle = threadContent?.Title ?? $"Thread {tid}";

                        await navigationService.NavigateToAsync("threadcontent", new Dictionary<string, object>
                        {
                            { "threadId", tid },
                            { "threadTitle", threadTitle },
                            { "page", pageNum }
                        });
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"⚠️ 获取帖子信息失败: {ex.Message}，使用默认标题");
                        await navigationService.NavigateToAsync("threadcontent", new Dictionary<string, object>
                        {
                            { "threadId", tid },
                            { "threadTitle", $"Thread {tid}" }
                        });
                    }
                }
            }
            else if (linkType == "forum")
            {
                // 导航到 ThreadListPage
                if (parameters.TryGetValue("fid", out var fid))
                {
                    var page = parameters.ContainsKey("page") ? parameters["page"] : "1";
                    Debug.WriteLine($"📋 导航到 forum: fid={fid}, page={page}");

                    // 获取板块信息
                    try
                    {
                        int pageNum = int.Parse(page);
                        var forumName = $"Forum {fid}";  // 默认名称

                        await navigationService.NavigateToAsync("threadlist", new Dictionary<string, object>
                        {
                            { "boardId", fid },
                            { "forumName", forumName },
                            { "page", pageNum }
                        });
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"⚠️ 导航到板块失败: {ex.Message}");
                        await Application.Current?.Windows[0].Page?.DisplayAlertAsync("错误", $"无法打开板块: {ex.Message}", "确定");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 处理论坛内部链接失败: {ex.Message}");
            await Application.Current?.Windows[0].Page?.DisplayAlertAsync("错误", $"链接处理失败: {ex.Message}", "确定");
        }
    }

    /// <summary>
    /// 附件下载事件处理
    /// 使用FileDownloadService处理文件下载
    ///  修复：现在支持传入 Referer 参数，确保下载时使用正确的来源页面
    /// </summary>
    private static async Task OnAttachmentDownloadClicked(string? url, string? fileName, string? referer = null)
    {
        if (string.IsNullOrEmpty(url))
        {
            await Application.Current?.Windows[0].Page?.DisplayAlertAsync("错误", "无法获取下载链接", "确定");
            return;
        }

        try
        {
            var downloadService = new FileDownloadService();
            //  修复：传入正确的 Referer 参数
            await downloadService.DownloadAndSaveFileAsync(url, fileName, referer);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 附件下载错误: {ex.Message}");
            await Application.Current?.Windows[0].Page?.DisplayAlertAsync("错误", 
                $"下载失败: {ex.Message}", "确定");
        }
    }

    /// <summary>
    /// 判断URL是否为可下载的文件类型
    /// </summary>
    private static bool IsDownloadableUrl(string url)
    {
        if (string.IsNullOrEmpty(url))
            return false;

        // 转换为小写进行比较
        var lowerUrl = url.ToLower();

        // 判断URL是否包含文件扩展名或下载关键字
        var downloadableExtensions = new[] { 
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
            ".zip", ".rar", ".7z", ".exe", ".apk",
            ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp",
            ".mp3", ".mp4", ".avi", ".mkv", ".mov",
            ".txt", ".csv", ".json", ".xml"
        };

        // 检查文件扩展名
        foreach (var ext in downloadableExtensions)
        {
            if (lowerUrl.EndsWith(ext) || lowerUrl.Contains(ext + "?"))
                return true;
        }

        // 检查URL中是否包含下载相关的关键字
        if (lowerUrl.Contains("attachment") || lowerUrl.Contains("download") || lowerUrl.Contains("file"))
            return true;

        return false;
    }

    /// <summary>
    /// 附件购买事件处理
    /// 显示购买确认窗口，用户确认后调用购买接口
    ///  新增：支持付费附件购买功能
    ///  改进：从购买确认页面提取必需的表单参数（formhash、referer、aid）
    /// </summary>
    private static async Task OnAttachmentBuyClicked(string? attachmentId, string? fileName, int salePrice, string? referer = null)
    {
        if (string.IsNullOrEmpty(attachmentId))
        {
            await Application.Current?.Windows[0].Page?.DisplayAlertAsync("错误", "无法获取附件ID", "确定");
            return;
        }

        try
        {
            var apiService = new ApiService();
            var xmlParsingService = new XmlParsingService();

            // 第一步：获取购买确认页面
            Debug.WriteLine($"📝 正在获取购买确认信息...（AID: {attachmentId}）");
            var confirmPageHtml = await apiService.GetAttachmentBuyConfirmPageAsync(attachmentId);

            if (string.IsNullOrEmpty(confirmPageHtml))
            {
                await Application.Current?.Windows[0].Page?.DisplayAlertAsync("错误", "无法获取购买信息", "确定");
                return;
            }

            //  新增：从购买确认页面提取隐藏参数
            var purchaseParams = xmlParsingService.ExtractAttachmentPurchaseParams(confirmPageHtml);
            if (string.IsNullOrEmpty(purchaseParams.FormHash))
            {
                await Application.Current?.Windows[0].Page?.DisplayAlertAsync("错误", "无法提取购买参数，请重试", "确定");
                return;
            }

            // 第二步：显示购买确认对话框
            var mainPage = Application.Current?.Windows[0].Page;
            if (mainPage == null)
                return;

            var confirmMessage = $"附件名称: {fileName}\n\n" +
                                $"售价: {salePrice} PB币\n\n" +
                                $"确认购买此附件吗？";

            var result = await mainPage.DisplayAlertAsync("购买确认", confirmMessage, "确认购买", "取消");

            if (!result)
            {
                Debug.WriteLine("❌ 用户取消购买");
                return;
            }

            // 第三步：调用购买接口，传入提取的参数
            Debug.WriteLine($"💳 正在处理购买请求...（AID: {attachmentId}）");
            var buyResult = await apiService.BuyAttachmentAsync(
                attachmentId,
                formhash: purchaseParams.FormHash,
                referer: purchaseParams.Referer,
                tid: purchaseParams.Tid
            );

            if (buyResult?.IsSuccess == true)
            {
                // 购买成功
                await mainPage.DisplayAlertAsync(
                    "购买成功",
                    $"附件购买成功！即将开始下载...",
                    "确定");

                Debug.WriteLine($" 附件购买成功（AID: {attachmentId}）");

                // 如果返回了下载链接，自动下载
                if (!string.IsNullOrEmpty(buyResult.DownloadUrl))
                {
                    var downloadService = new FileDownloadService();
                    await downloadService.DownloadAndSaveFileAsync(buyResult.DownloadUrl, fileName, referer);
                }
            }
            else
            {
                // 购买失败
                var errorMsg = buyResult?.Message ?? "购买失败，请检查PB币余额";
                await mainPage.DisplayAlertAsync("购买失败", errorMsg, "确定");
                Debug.WriteLine($"❌ 附件购买失败: {errorMsg}");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ 附件购买错误: {ex.Message}");
            await Application.Current?.Windows[0].Page?.DisplayAlertAsync("错误", $"购买失败: {ex.Message}", "确定");
        }
    }
}