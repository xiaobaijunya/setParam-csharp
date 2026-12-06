using Avalonia.Controls;
using Avalonia.Input;

namespace SetParam.App.Views;

/// <summary>
/// 鏃х増 .progress 绐楀彛锛坧roc-setParam.tcl:6391-6450锛夌殑鐙珛鎵挎媴鑰呫€?/// 瀵瑰簲涓変釜 Tcl 杩囩▼锛歩nitProgressWindow / updateProgressWindow / deleteProgressWindow锛?/// 鍒嗗埆鏄犲皠涓?<see cref="Show"/> / <see cref="Update"/> / <see cref="Hide"/>銆?/// 鍏ㄧ▼搴忓彧鏈変竴涓繘搴︾獥锛堟棫鐗堟槸鍏ㄥ眬 prgWindow锛夛紝鎵€浠ヨ繖閲屾槸闈欐€佺殑锛?see cref="Current"/> 鍗?prgWindow銆?/// </summary>
public partial class ProgressWindow : Window
{
    /// <summary>initProgressWindow 鐨勯粯璁ゆ爣棰橈紙纭紪鐮佸瓧闈㈤噺锛屼笉璧版枃妗堣〃锛夈€?/summary>
    public const string DefaultTitle = "now processing...";

    /// <summary>mergeParamFile 鐢ㄧ殑鏍囬锛堝悓鏍风‖缂栫爜锛夈€?/summary>
    public const string MergingTitle = "now merging...";

    /// <summary>readPluginResult 鐢ㄧ殑鏍囬锛堝悓鏍风‖缂栫爜锛夈€?/summary>
    public const string LoadingTitle = "now loading...";

    /// <summary>褰撳墠瀛樺湪鐨勮繘搴︾獥锛堟棫鐗堢殑 $prgWindow锛夛紱涓嶅瓨鍦ㄦ椂涓?null銆?/summary>
    public static ProgressWindow? Current { get; private set; }

    public ProgressWindow()
        : this(DefaultTitle)
    {
    }

    private ProgressWindow(string title)
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);
        Title = SetParam.App.Localization.LocalizationService.T(title);
        Closed += (_, _) =>
        {
            if (ReferenceEquals(Current, this))
            {
                Current = null;
            }
        };
    }

    /// <summary>v(progress)锛?..100锛坱tk::progressbar 鐨?-maximum 榛樿 100锛夈€?/summary>
    public double Progress
    {
        get => Bar.Value;
        set => Bar.Value = Math.Clamp(value, Bar.Minimum, Bar.Maximum);
    }

    /// <summary>
    /// initProgressWindow {title}锛氫笉瀛樺湪鏃跺垱寤哄苟鏄剧ず锛涘凡瀛樺湪鏃跺彧鎶婅繘搴﹀綊闆躲€佹敼鏍囬锛?    /// 涓嶉噸寤猴紙:6394-6402锛岄潪 Darwin 鍒嗘敮鐨勩€屽凡瀛樺湪鐩存帴 return銆? 杩涘害褰掗浂锛夈€?    /// </summary>
    public static ProgressWindow Show(Window? owner, string title = DefaultTitle)
    {
        if (Current is { } existing)
        {
            existing.Progress = 0; // set v(progress) 0
            existing.Title = SetParam.App.Localization.LocalizationService.T(title);
            existing.Activate();
            return existing;
        }

        var window = new ProgressWindow(title);
        Current = window;

        // 鏈変富绐楀彛鏃舵寕鎴?owned window锛堝搴旀棫鐗堢嫭绔?toplevel + -toolwindow锛夛紝鐒跺悗闈炴ā鎬佹樉绀猴細
        // 杩涘害绐楀繀椤昏兘琚富娴佺▼鍙嶅 Update锛屾墍浠ヤ笉鑳界敤 ShowDialog銆?        if (owner is not null)
        {
            window.Owner = owner;
        }

        window.Show();
        window.Activate();
        return window;
    }

    /// <summary>
    /// updateProgressWindow {progress} {title ""}锛氱獥鍙ｄ笉瀛樺湪鏃堕潤榛樿繑鍥烇紱title 闈炵┖鎵嶆敼鏍囬锛?6429-6439锛夈€?    /// </summary>
    public static void Update(double progress, string? title = null)
    {
        if (Current is not { } window)
        {
            return;
        }

        if (!string.IsNullOrEmpty(title))
        {
            window.Title = SetParam.App.Localization.LocalizationService.T(title);
        }

        window.Progress = progress;
        window.Activate();
    }

    /// <summary>deleteProgressWindow锛氬瓨鍦ㄥ垯鍏抽棴锛堟棫鐗堥潪 Darwin 鍏?grab release 鍐?destroy锛夈€?/summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        // 旧版 bind $prgWindow <Escape> "destroy $prgWindow"（proc-setParam.tcl:6410）：
        // 关闭进度窗即中断进度显示；调用方后续的 Update/Hide 会因 Current 为空而 no-op。
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
            return;
        }

        base.OnKeyDown(e);
    }

    public static new void Hide()
    {
        if (Current is not { } window)
        {
            return;
        }

        Current = null;
        window.Close();
    }
}

// INTEGRATION: 鏃犳瀯閫犵鍚嶅彲鐢紙鏋勯€犲嚱鏁扮鏈夛級锛屽彧鐢ㄩ潤鎬佷笁浠跺锛?//   ProgressWindow.Show(Window? owner, string title = "now processing...")  鈫?initProgressWindow
//   ProgressWindow.Update(double progress, string? title = null)            鈫?updateProgressWindow
//   ProgressWindow.Hide()                                                  鈫?deleteProgressWindow
//   ProgressWindow.Current锛堝彲涓?null锛岀瓑浠?isExist $prgWindow锛?// 涓荤獥鍙ｄ笉闇€瑕佹彁渚涗换浣曟暟鎹紱owner 浼犱富绐楀彛鍗冲彲锛堟棫鐗堟墜宸ョ畻 .progress 鐨勪綅缃负涓荤獥鍙ｄ腑蹇?-100/-5锛?// 杩欓噷鐢?WindowStartupLocation=CenterOwner 瀹屾垚鍚屾牱鏁堟灉锛夈€?// 杩涘害璇箟锛堣皟鐢ㄦ柟鐓ф妱锛屽埆淇锛夛細doEstimateParam 鐢?100*i/paramUsize锛坕 鏄鍙凤級锛?// mergeParamFile 绗竴娈电敤 100*cnt/dataMax 涓旀枃妗?"Merge start ($paramUsize / $dataMax)"锛堝垎瀛愭槸鎬昏鏁帮紝婧愮爜 bug锛夛紱
// 绗簩娈电敤 100*i/llength($appendParam) 涓斾笉鎹㈡枃妗堛€傝法绾跨▼鏇存柊鏃惰鍒囧洖 UI 绾跨▼鍐嶈皟鐢?Update銆?
