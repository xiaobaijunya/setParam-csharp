using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace SetParam.App.Localization;

/// <summary>运行时支持的语言。持久化时使用 <see cref="LanguageCodes"/> 中的短代码。</summary>
public enum AppLanguage
{
    English,
    Japanese,
    Chinese,
}

public static class LanguageCodes
{
    public const string English = "en";
    public const string Japanese = "ja";
    public const string Chinese = "zh";

    public static AppLanguage Parse(string? code) => code?.Trim().ToLowerInvariant() switch
    {
        Japanese => AppLanguage.Japanese,
        Chinese => AppLanguage.Chinese,
        _ => AppLanguage.English,
    };

    public static string ToCode(this AppLanguage language) => language switch
    {
        AppLanguage.Japanese => Japanese,
        AppLanguage.Chinese => Chinese,
        _ => English,
    };

    public static string NativeName(this AppLanguage language) => language switch
    {
        AppLanguage.Japanese => "日本語",
        AppLanguage.Chinese => "简体中文",
        _ => "English",
    };
}

/// <summary>
/// 运行时本地化：以英文原文为 key，切换语言后遍历所有已打开窗口的视觉/逻辑树立即刷新。
/// 控件当前的原文和上次套用的译文保存在 <see cref="ConditionalWeakTable{TKey,TValue}"/> 中，
/// 因此重复切换不会叠加翻译；代码后来写入的动态文本也不会被误翻。
/// </summary>
public static class LocalizationService
{
    private sealed class EntryState
    {
        public EntryState(string original, string applied)
        {
            Original = original;
            Applied = applied;
        }

        public string Original { get; }

        public string Applied { get; }
    }

    private static readonly ConditionalWeakTable<AvaloniaObject, Dictionary<string, EntryState>> States = new();
    private static readonly ConditionalWeakTable<AvaloniaObject, object> Excluded = new();
    private static readonly Dictionary<string, List<string>> JapaneseToEnglish = BuildReverse(AppLanguage.Japanese);
    private static readonly Dictionary<string, List<string>> ChineseToEnglish = BuildReverse(AppLanguage.Chinese);

    /// <summary>当前语言；默认英文（与旧版英文版一致）。</summary>
    public static AppLanguage CurrentLanguage { get; private set; } = AppLanguage.English;

    public static string CurrentCode => CurrentLanguage.ToCode();

    /// <summary>语言切换完成后触发；自绘控件据此重绘、主窗口据此重建菜单。</summary>
    public static event EventHandler? LanguageChanged;

    /// <summary>从设置中恢复语言（不触发刷新，应在创建主窗口之前调用）。</summary>
    public static void Initialize(string? code)
    {
        CurrentLanguage = LanguageCodes.Parse(code);
    }

    /// <summary>切换语言：刷新所有已打开窗口并通知订阅者。</summary>
    public static void SetLanguage(AppLanguage language)
    {
        if (CurrentLanguage == language)
        {
            return;
        }

        CurrentLanguage = language;
        ApplyToOpenWindows();
        LanguageChanged?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>翻译英文原文；没有译文时回退英文。</summary>
    public static string T(string english)
    {
        if (string.IsNullOrEmpty(english))
        {
            return english;
        }

        if (CurrentLanguage == AppLanguage.English)
        {
            return english;
        }

        if (!Translations.Entries.TryGetValue(english, out var translation))
        {
            return english;
        }

        return CurrentLanguage == AppLanguage.Japanese ? translation.Japanese : translation.Chinese;
    }

    /// <summary>带格式参数的翻译，例如 T("saved: {0}", path)。</summary>
    public static string T(string english, params object?[] args)
    {
        var text = T(english);
        return args.Length == 0 ? text : string.Format(CultureInfo.InvariantCulture, text, args);
    }

    /// <summary>立即把当前语言套用到指定窗口（新建窗口在构造末尾调用）。</summary>
    public static void Apply(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        Walk(window, new HashSet<object>(ReferenceEqualityComparer.Instance));
    }

    /// <summary>立即把当前语言套用到任意控件子树（菜单等未挂到窗口上的元素）。</summary>
    public static void ApplyTo(AvaloniaObject control)
    {
        ArgumentNullException.ThrowIfNull(control);
        Walk(control, new HashSet<object>(ReferenceEqualityComparer.Instance));
    }

    /// <summary>标记控件不参与翻译（用于颜色名、算法名等同时充当数据值的字符串）。</summary>
    public static void Exclude(AvaloniaObject control)
    {
        ArgumentNullException.ThrowIfNull(control);
        Excluded.Remove(control);
        Excluded.Add(control, control);
    }

    /// <summary>按控件现有文本重新套用当前语言（用于代码刚刚写入文案之后）。</summary>
    public static void Refresh(AvaloniaObject control)
    {
        ArgumentNullException.ThrowIfNull(control);
        LocalizeObject(control);
    }

    private static void ApplyToOpenWindows()
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            return;
        }

        foreach (var window in desktop.Windows)
        {
            try
            {
                Apply(window);
            }
            catch (Exception)
            {
                // 单个窗口刷新失败（例如正在关闭）不应中断其它窗口的切换。
            }
        }
    }

    /// <summary>
    /// 译文 → 英文 key 的反向表。同一译文可能对应多个英文 key（旧版文案就有多条同译，
    /// 例如「...Initialisation File」与「...Initialisation File...」），因此保留全部候选，
    /// 由 <see cref="ResolveEnglish"/> 优先选用控件上次使用的那个 key。
    /// </summary>
    private static Dictionary<string, List<string>> BuildReverse(AppLanguage language)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var (english, translation) in Translations.Entries)
        {
            var text = language == AppLanguage.Japanese ? translation.Japanese : translation.Chinese;
            if (string.IsNullOrEmpty(text))
            {
                continue;
            }

            if (!result.TryGetValue(text, out var candidates))
            {
                candidates = [];
                result[text] = candidates;
            }

            if (!candidates.Contains(english, StringComparer.Ordinal))
            {
                candidates.Add(english);
            }
        }

        return result;
    }

    /// <summary>同译文多候选时优先沿用原 key，其次取第一个，避免两个相似 key 互相串位。</summary>
    private static string PickEnglish(List<string> candidates, string? preferredKey) =>
        preferredKey is not null && candidates.Contains(preferredKey, StringComparer.Ordinal)
            ? preferredKey
            : candidates[0];

    private static void Walk(object? node, HashSet<object> visited)
    {
        if (node is null || !visited.Add(node))
        {
            return;
        }

        if (node is AvaloniaObject avaloniaObject)
        {
            LocalizeObject(avaloniaObject);
        }

        switch (node)
        {
            case Window window:
                Walk(window.Content, visited);
                break;
            case ContentControl contentControl:
                Walk(contentControl.Content, visited);
                break;
            case Decorator decorator:
                Walk(decorator.Child, visited);
                break;
            case Panel panel:
                foreach (var child in panel.Children)
                {
                    Walk(child, visited);
                }

                break;
        }

        if (node is HeaderedContentControl headered)
        {
            Walk(headered.Header, visited);
        }

        if (node is MenuItem menuItem)
        {
            Walk(menuItem.Header, visited);
        }

        if (node is ItemsControl itemsControl)
        {
            foreach (var item in itemsControl.Items)
            {
                Walk(item, visited);
            }
        }

        // 独立弹出根：ContextMenu / ContextFlyout / ToolTip / Popup / Flyout 不在主视觉树里，
        // 必须从附加属性或自身内容单独下探，否则切换语言时它们保持旧语言。
        if (node is Control control)
        {
            if (control.ContextMenu is { } contextMenu)
            {
                Walk(contextMenu, visited);
            }

            if (control.ContextFlyout is { } contextFlyout)
            {
                Walk(contextFlyout, visited);
            }

            if (ToolTip.GetTip(control) is { } tip and not string)
            {
                Walk(tip, visited);
            }
        }

        if (node is Flyout flyout)
        {
            Walk(flyout.Content, visited);
        }

        if (node is MenuFlyout menuFlyout)
        {
            foreach (var item in menuFlyout.Items)
            {
                Walk(item, visited);
            }
        }

        if (node is Popup popup)
        {
            Walk(popup.Child, visited);
        }

        if (node is Visual visual)
        {
            foreach (var child in visual.GetVisualChildren())
            {
                Walk(child, visited);
            }
        }
    }

    private static void LocalizeObject(AvaloniaObject target)
    {
        if (Excluded.TryGetValue(target, out _))
        {
            return;
        }

        if (target is Window window)
        {
            LocalizeString(window, "Title", () => window.Title, value => window.Title = value);
        }

        if (target is MenuItem menuItem)
        {
            LocalizeString(menuItem, "Header", () => menuItem.Header as string,
                value => menuItem.Header = value);
        }

        if (target is HeaderedContentControl headered)
        {
            LocalizeString(headered, "Header", () => headered.Header as string,
                value => headered.Header = value);
        }

        if (target is ContentControl contentControl)
        {
            LocalizeString(contentControl, "Content", () => contentControl.Content as string,
                value => contentControl.Content = value);
        }

        if (target is TextBlock textBlock)
        {
            LocalizeString(textBlock, "Text", () => textBlock.Text, value => textBlock.Text = value);
        }

        if (target is TextBox textBox)
        {
            // Avalonia 12 已弃用 TextBox.Watermark（等价于 PlaceholderText），只用新名。
            LocalizeString(textBox, "PlaceholderText", () => textBox.PlaceholderText,
                value => textBox.PlaceholderText = value);
        }

        if (target is Control control)
        {
            LocalizeString(control, "ToolTip.Tip", () => ToolTip.GetTip(control) as string,
                value => ToolTip.SetTip(control, value));
        }
    }

    private static void LocalizeString(
        AvaloniaObject target,
        string property,
        Func<string?> getter,
        Action<string> setter)
    {
        var current = getter();
        if (string.IsNullOrEmpty(current))
        {
            return;
        }

        var states = States.GetOrCreateValue(target);
        states.TryGetValue(property, out var state);
        if (state is not null && state.Applied == current)
        {
            var next = T(state.Original);
            if (!string.Equals(next, current, StringComparison.Ordinal))
            {
                setter(next);
            }

            return;
        }

        var english = ResolveEnglish(current, state?.Original);
        if (english is null)
        {
            // 动态内容（路径、数字、文件名等）：清掉旧状态，绝不误翻。
            states.Remove(property);
            return;
        }

        var translated = T(english);
        states[property] = new EntryState(english, translated);
        if (!string.Equals(translated, current, StringComparison.Ordinal))
        {
            setter(translated);
        }
    }

    private static string? ResolveEnglish(string text, string? preferredKey)
    {
        if (Translations.Entries.ContainsKey(text))
        {
            return text;
        }

        if (JapaneseToEnglish.TryGetValue(text, out var fromJapanese))
        {
            return PickEnglish(fromJapanese, preferredKey);
        }

        return ChineseToEnglish.TryGetValue(text, out var fromChinese)
            ? PickEnglish(fromChinese, preferredKey)
            : null;
    }
}
