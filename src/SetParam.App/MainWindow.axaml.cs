using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SetParam.App.Localization;
using SetParam.App.Ui;
using SetParam.App.Views;
using SetParam.Core.Audio;
using SetParam.Core.Dsp;
using SetParam.Core.OpenUtau;
using SetParam.Core.Oto;
using SetParam.Core.Settings;
using static SetParam.App.Localization.LocalizationService;

namespace SetParam.App;

public partial class MainWindow : Window
{
    private int _firstFrameRendered;
    private IReadOnlyList<VoicebankOtoSet> _loadedSets = [];
    private VoicebankOtoSet? _currentSet;
    private OtoEntry? _currentEntry;
    private SetParamSettings? _settings;
    private readonly List<UndoSnapshot> _undo = [];
    private readonly List<UndoSnapshot> _redo = [];
    private bool _dirty;
    private bool _forceClose;
    private bool _closePromptRunning;
    private bool _suppressSelection;
    private string _autoFocus = "P";
    private bool _synSettingsLoaded;
    private string _rowText = string.Empty;
    private string _statusText = string.Empty;
    private int _uttPlaybackVersion;
    private bool _uttSequenceActive;
    private bool _cutBlankEnabled;
    private string _keyword = string.Empty;
    private int _searchDirection = 1;
    private string _searchMatch = "full";
    private string _synEngine = string.Empty;
    private string _synTone = "C";
    private int _synOctave = 4;
    private string _synCSpeed = "100";
    private string _synLength = "1000";
    private string _synVolume = "100";
    private string _synFlag = string.Empty;
    private string _synMod = "0";
    private string _uttClickWav = string.Empty;
    private string _uttTempo = "100";
    private string _uttPreCount = "3";
    private double _uttMix = 0.5;
    private string _genBpm = "100";
    private string _genStart = "0";
    private string _genStartUnit = "msec";
    private string _genOverlap = "0";
    private string _genPre = "0";
    private string _genConsonant = "0";
    private string _genRight = "0";
    private string _genVLow = "5";
    private string _genSRange = "300";
    private string _genSuffix = string.Empty;
    private string _genAliasMax = "0";
    private string _genAliasRecList = string.Empty;
    private int _genUnderScoreMode;
    private int _genAutoAdjustRen = 1;
    private int _genAutoAdjustRen2;
    private int _genUseAliasMax;
    private string _genRen2Opt = "-s1 200 -s2 10 -l 2048 -p 128 -m 30 -t 1.0 -d tools";
    private string _genRen2Pattern = "\u3042 \u3044 \u3046 \u3048 \u304a \u3093";
    private string _estPreEmphasis = "0.97";
    private string _estWindowLength = "0.01";
    private string _estWindowType = "Hanning";
    private string _estHpfPattern = string.Empty;
    private string _estLpfPattern = string.Empty;
    private string _estVLow = "40";
    private string _estOvlRatio = "0.4";
    private readonly string?[] _playRangeStart = [null, null, null, null, null];
    private readonly string?[] _playRangeEnd = [null, null, null, null, null];
    private double _alpha = 1;
    private MenuItem? _scaleMenu;
    private MenuItem? _ePositiveItem;
    private MenuItem? _eNegativeItem;
    private MenuItem? _setSRelativeItem;
    private MenuItem? _setSAbsoluteItem;
    private MenuItem? _setPRelativeItem;
    private MenuItem? _setPAbsoluteItem;
    private MenuItem? _recentFoldersMenu;
    private MenuItem? _recentParentsMenu;
    private MenuItem? _undoItem;
    private MenuItem? _redoItem;
    /// <summary>Alt+F1 / Alt+F3 按住期间的联动目标（S 或 P）。</summary>
    private ParamKind? _altLinkKind;
    /// <summary>联动基准：当前行 + 按下 Alt+F1/F3 时的 S/P 毫秒值。</summary>
    private (OtoEntry Entry, double Value)? _altLinkSnapshot;
    /// <summary>最近一次鼠标在波形上的绝对秒数（F1–F5 与带锚点的缩放使用）。</summary>
    private double? _canvasPointerSeconds;
    /// <summary>
    /// 当前按住的 F1–F5（旧版 <c>pressedKey</c>）：按住期间画布指针移动会持续 setParam，
    /// 且只在首次按下时 PushUndo 一次（旧版 KeyPressF/KeyReleaseF 的撤销合并）。
    /// </summary>
    private ParamKind? _pressedParamKind;

    /// <summary>旧版 chCell(*) 的会话记忆：窗口关闭后重开沿用上次输入（globalVar.tcl:266-274）。</summary>
    private int _changeCellMode = 1;
    private string _changeCellValue = "0";
    private int _changeCellRestrict = 1;
    private string _changeCellRVal = "0";
    private ChangeCellWindow? _changeCellWindow;
    private MenuItem? _axisSecondItem;
    private MenuItem? _axisBarItem;

    /// <summary>旧版 v(autoBackup)（globalVar.tcl:164）：自动备份间隔，单位分钟。</summary>
    private const int AutoBackupMinutes = 5;

    /// <summary>旧版 v(backupParamFile)：当前声库目录下的 setParam-backup.ini。</summary>
    private string? _backupParamFile;

    /// <summary>旧版 after ... doAutoBackup（proc-setParam.tcl:7201-7202）。</summary>
    private DispatcherTimer? _autoBackupTimer;
    private readonly MenuItem _showWaveItem;
    private readonly MenuItem _showSpectrumItem;
    private readonly MenuItem _showPowerItem;
    private readonly MenuItem _showF0Item;

    /// <summary>独立于 settings.json 的界面状态（窗口/分栏/列宽/面板）。</summary>
    private UiStateSettings _uiState = new();
    private DispatcherTimer? _uiStateSaveTimer;
    /// <summary>界面状态恢复完成前不要写盘，否则会用默认值覆盖旧文件。</summary>
    private bool _uiStateReady;
    /// <summary>正在拖 GridSplitter；释放时持久化参数表宽度。</summary>
    private bool _splitterPressed;

    public MainWindow()
    {
        InitializeComponent();

        // 界面状态单独存 ui-state.json：启动先恢复窗口尺寸（避免先按默认尺寸显示再跳）。
        _uiState = UiStateStore.Load();
        if (_uiState.WindowWidth >= MinWidth)
        {
            Width = _uiState.WindowWidth;
        }

        if (_uiState.WindowHeight >= MinHeight)
        {
            Height = _uiState.WindowHeight;
        }

        SizeChanged += (_, _) => RequestUiStateSave();
        // GridSplitter/Thumb 自己会处理指针事件（Handled=true），必须用 handledEventsToo 才能收到。
        TableSplitter.AddHandler(PointerPressedEvent,
            (_, _) => _splitterPressed = true,
            RoutingStrategies.Bubble,
            handledEventsToo: true);
        TableSplitter.AddHandler(PointerReleasedEvent,
            (_, _) =>
            {
                if (_splitterPressed)
                {
                    _splitterPressed = false;
                    RequestUiStateSave();
                }
            },
            RoutingStrategies.Bubble,
            handledEventsToo: true);
        ParamTable.ColumnWidthsChanged += RequestUiStateSave;

        LocalizationService.Apply(this);
        LocalizationService.LanguageChanged += OnLanguageChanged;

        _showWaveItem = CheckItem("Show Waveform", true, value =>
        {
            Canvas.ShowWave = value;
            Canvas.WaveHeight = value ? Math.Max(100, Canvas.WaveHeight) : 0;
            LayoutPanels();
            Canvas.InvalidateVisual();
            RequestUiStateSave();
        });
        _showSpectrumItem = CheckItem("Show Spectrum", false, value =>
        {
            Canvas.ShowSpectrum = value;
            Canvas.SpectrumHeight = value ? ParamCanvas.DefaultSpecHeight : 0;
            Canvas.RefreshAnalysis();
            LayoutPanels();
            RequestUiStateSave();
        });
        _showPowerItem = CheckItem("Show Power", false, value =>
        {
            Canvas.ShowPower = value;
            Canvas.PowerHeight = value ? ParamCanvas.DefaultPowHeight : 0;
            Canvas.RefreshAnalysis();
            LayoutPanels();
            RequestUiStateSave();
        });
        _showF0Item = CheckItem("Show F0", false, value =>
        {
            Canvas.ShowF0 = value;
            Canvas.F0Height = value ? ParamCanvas.DefaultF0Height : 0;
            Canvas.RefreshAnalysis();
            LayoutPanels();
            RequestUiStateSave();
        });

        // 播放自然结束后刷新状态栏（旧版 snd play -command 回调清 v(playStatus)）。
        AudioPlayback.PlaybackEnded += OnPlaybackEnded;

        ParamTable.SelectionChanged += (_, _) => OnTableSelectionChanged();
        ParamTable.EditStarted += (_, _) => PushUndo();
        ParamTable.CellCommitted += (_, e) => OnTableCellCommitted(e);
        ParamTable.CommandRequested += HandleTableCommand;
        Canvas.EntryValuesChanged += OnCanvasValuesChanged;
        Canvas.EditStarted += PushUndo;
        Canvas.PointerPressed += OnCanvasPointerPressed;
        Canvas.PointerMoved += OnCanvasPointerMoved;
        Canvas.SizeChanged += (_, _) => LayoutPanels();
        Canvas.ViewChanged += SyncTimeScroll;
        // 画布滚轮/右键菜单发出的事件：换行、换 wav、面板高度变化。
        Canvas.RowStepRequested += delta => MoveRow(delta);
        Canvas.FileStepRequested += delta => MoveToAdjacentFileId(delta);
        Canvas.HeightRequested += () =>
        {
            LayoutPanels();
            SyncShowMenuChecks();
            RequestUiStateSave();
        };
        Canvas.ClickPlayRangeRequested += (start, end) =>
        {
            if (Canvas.Wav is not { } wav)
            {
                return;
            }

            var startFrame = Math.Clamp((int)Math.Round(start * wav.SampleRate), 0, Math.Max(wav.FrameCount - 1, 0));
            var endFrame = Math.Clamp((int)Math.Round(end * wav.SampleRate), startFrame + 1, wav.FrameCount);
            AudioPlayback.PlayRange(wav, startFrame, endFrame);
            SetStatus(T("playing nearest range..."));
        };

        // 画布右键菜单 / y 轴发出的请求（旧版 PopUpMenu、$cYaxis bind）。
        Canvas.BpmSettingsRequested += OpenBpm;
        Canvas.AlphaSettingsRequested += OpenAlpha;
        Canvas.AlwaysOnTopRequested += value =>
        {
            Topmost = value;
            if (_settings is not null)
            {
                _settings.View.AlwaysOnTop = value;
            }
        };
        Canvas.SetSPChanged += SyncSetSPChecks;
        Canvas.TimeAxisChanged += SyncTimeAxisChecks;

        SaveDirButton.Click += async (_, _) => await ChooseFolder();
        SaveDirPickButton.Click += async (_, _) => await ChooseFolder();

        // F10 在 Windows/Avalonia 里默认被菜单栏吃掉（"激活菜单栏"），OnKeyDown 收不到，
        // 所以用隧道阶段先截获 F10 = 测试合成。
        AddHandler(KeyDownEvent, OnTunnelKeyDown, RoutingStrategies.Tunnel);

        // 旧版 procDnd + setParam.tcl:898 `dnd bindtarget . text/uri-list <Drop>`：
        // 整个主窗口接受文件/目录拖放。
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);

        TimeScroll.ValueChanged += (_, _) =>
        {
            if (!_suppressSelection)
            {
                Canvas.ScrollSeconds = TimeScroll.Value;
            }
        };
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Interlocked.Exchange(ref _firstFrameRendered, 1) == 0)
        {
            StartupProbe.MarkFirstFrame();
            Dispatcher.UIThread.Post(OnAfterFirstRender, DispatcherPriority.Normal);
        }
    }

    private async void OnAfterFirstRender()
    {
        StartupProbe.WriteLog();
        _settings = SettingsStore.Load();
        // v(autoFocus) 在旧版是 global 变量，这里没有对应的 Core 设置项，单独落到
        // %LOCALAPPDATA%\setParam\autofocus.txt（见 LoadAutoFocus / SaveAutoFocus）。
        _autoFocus = LoadAutoFocus();
        ApplySettings();
        // 面板显隐/高度、分栏宽度、列宽来自独立的 ui-state.json（删除即恢复默认界面）。
        ApplyUiState();
        BuildMenu();

        // 无命令行的普通启动：恢复上一次打开过的声库目录（旧版启动时自动读回最近目录）。
        // 只尝试第一个仍存在的目录，失败静默忽略，启动阶段不弹任何错误框。
        if (AppCommandLine.VoicebankPath is null && AppCommandLine.WavPath is null &&
            _settings.RecentFolders.FirstOrDefault(Directory.Exists) is { } recent)
        {
            try
            {
                if (!await LoadVoicebank(recent))
                {
                    return;
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                SetStatus(ex.Message);
            }
        }

        if (AppCommandLine.WavPath is { } path)
        {
            try
            {
                Canvas.LoadWav(path);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                SetStatus(ex.Message);
            }
        }

        if (AppCommandLine.VoicebankPath is { } voicebank && Directory.Exists(voicebank))
        {
            await LoadVoicebank(voicebank);
        }

        AppServices.VLabeler?.SetHandler(request =>
            Dispatcher.UIThread.Post(() => HandleOpenRequest(request)));

        if (StartupProbe.BenchmarkMode &&
            Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown(0);
        }
    }

    private void BuildMenu()
    {
        var menu = TopMenu;
        menu.Items.Clear();

        // File
        var file = new MenuItem { Header = "File" };
        file.Items.Add(CommandItem("Set Save Folder", async () => await ChooseFolder()));
        _recentFoldersMenu = new MenuItem { Header = "Open Recent Folder..." };
        _recentParentsMenu = new MenuItem { Header = "Open The Parent of Recent Folder..." };
        file.Items.Add(_recentFoldersMenu);
        file.Items.Add(_recentParentsMenu);
        file.Items.Add(new Separator());
        file.Items.Add(CommandItem("Load Voice Configurations (Ctrl+o)", async () => await OpenOtoFile()));
        file.Items.Add(CommandItem("Save Voice Configurations (Ctrl+s)", () => SaveCurrentSet()));
        file.Items.Add(CommandItem("Save Voice Configurations as ... (Ctrl+Shift+s)", () => _ = SaveCurrentSetAs()));
        file.Items.Add(CommandItem("Pick up Minimum Voices for a ust File", OpenReadUst));
        file.Items.Add(CommandItem("Merge Another oto.ini", MergeOto));
        file.Items.Add(new Separator());
        file.Items.Add(CommandItem("Load Specified Initialisation File...", LoadInitialisationFile));
        file.Items.Add(CommandItem("Save Current Configurations to Initialisation File", SaveSettings));
        var unusual = new MenuItem { Header = "Normally Unused Features" };
        unusual.Items.Add(CommandItem("Generate Voice List from wav Files in Recording Folder", GenerateVoiceList));
        unusual.Items.Add(CommandItem("Load Voice List", LoadVoiceList));
        unusual.Items.Add(CommandItem("Save Voice List", SaveVoiceList));
        file.Items.Add(unusual);
        file.Items.Add(new Separator());
        _scaleMenu = new MenuItem { Header = "Voicebank Scale" };
        file.Items.Add(_scaleMenu);
        file.Items.Add(new Separator());
        file.Items.Add(CommandItem("Exit", Close));
        menu.Items.Add(file);

        // Undo
        var undo = new MenuItem { Header = "Undo" };
        _undoItem = CommandItem("Undo --", Undo);
        _redoItem = CommandItem("Redo --", Redo);
        undo.Items.Add(_undoItem);
        undo.Items.Add(_redoItem);
        menu.Items.Add(undo);

        // Show
        var show = new MenuItem { Header = "Show" };
        var zoom = new MenuItem { Header = "Time Zoom" };
        zoom.Items.Add(CommandItem("x1 (Always Show Whole Waveform)", () => Canvas.ZoomTo(0)));
        zoom.Items.Add(CommandItem("x1 (Show Whole Waveform)", () =>
        {
            if (Canvas.Wav is { } wav)
            {
                var width = Math.Max(Canvas.Bounds.Width - ParamCanvas.YAxisWidth - 1, 1);
                Canvas.ZoomTo(width / Math.Max(wav.DurationSeconds, 1e-6));
            }
        }));
        zoom.Items.Add(CommandItem("x10", () => ZoomFactor(10)));
        zoom.Items.Add(CommandItem("x50", () => ZoomFactor(50)));
        zoom.Items.Add(CommandItem("x100", () => ZoomFactor(100)));
        zoom.Items.Add(CommandItem("x1000", () => ZoomFactor(1000)));
        zoom.Items.Add(CommandItem("x5000", () => ZoomFactor(5000)));
        zoom.Items.Add(CommandItem("x10000", () => ZoomFactor(10000)));
        zoom.Items.Add(CommandItem("Maximum Zoom", ZoomMaximum));
        zoom.Items.Add(CommandItem("Change Zoom...", OpenChangeZoom));
        show.Items.Add(zoom);
        var axis = new MenuItem { Header = "Time Axis" };
        _axisSecondItem = RadioItem("Second", !Canvas.TimeAxisBars, () =>
        {
            Canvas.TimeAxisBars = false;
            Canvas.InvalidateVisual();
        }, axis);
        _axisBarItem = RadioItem("Musical Bar", Canvas.TimeAxisBars, () =>
        {
            Canvas.TimeAxisBars = true;
            Canvas.InvalidateVisual();
            OpenBpm();
        }, axis);
        axis.Items.Add(_axisSecondItem);
        axis.Items.Add(_axisBarItem);
        show.Items.Add(axis);
        show.Items.Add(new Separator());
        show.Items.Add(_showWaveItem);
        show.Items.Add(_showSpectrumItem);
        show.Items.Add(_showPowerItem);
        show.Items.Add(_showF0Item);
        show.Items.Add(new Separator());
        var topmost = CheckItem("Always On Top", Topmost, value => Topmost = value);
        show.Items.Add(topmost);
        show.Items.Add(CommandItem("Set Transparency Rate", OpenAlpha));
        menu.Items.Add(show);

        // Options
        var options = new MenuItem { Header = "Options" };
        var mouse = new MenuItem { Header = "Mouse and Key Settings" };
        var setSMenu = new MenuItem { Header = "When left blank is modified, " };
        _setSRelativeItem = RadioItem("other parameters are modified accordingly to keep relative positions. (Shift+l)", !Canvas.SetS,
            () => { Canvas.SetS = false; ParamTable.KeepOtherParamsAbsolute = false; }, setSMenu);
        _setSAbsoluteItem = RadioItem("other parameters keep their positions in the wav file. (Shift+l)", Canvas.SetS,
            () => { Canvas.SetS = true; ParamTable.KeepOtherParamsAbsolute = true; }, setSMenu);
        setSMenu.Items.Add(_setSRelativeItem);
        setSMenu.Items.Add(_setSAbsoluteItem);
        mouse.Items.Add(setSMenu);
        var setPMenu = new MenuItem { Header = "When preutterlance is modified, " };
        _setPRelativeItem = RadioItem("other parameters are modified accordingly to keep relative positions. (Shift+p)", !Canvas.SetP,
            () => { Canvas.SetP = false; }, setPMenu);
        _setPAbsoluteItem = RadioItem("other parameters keep their positions in the wav file. (Shift+p)", Canvas.SetP,
            () => { Canvas.SetP = true; }, setPMenu);
        setPMenu.Items.Add(_setPRelativeItem);
        setPMenu.Items.Add(_setPAbsoluteItem);
        mouse.Items.Add(setPMenu);
        mouse.Items.Add(CheckItem("Overlap value can be negative.", Canvas.AllowNegativeO,
            value => Canvas.AllowNegativeO = value));
        mouse.Items.Add(CheckItem("Unconstrained editing of right and left blank", Canvas.BlankBroom,
            value => Canvas.BlankBroom = value));
        mouse.Items.Add(CheckItem("F9 crops the region between the right and left blanks.", _cutBlankEnabled,
            async value => await ToggleCutBlank(value)));
        mouse.Items.Add(CheckItem("Utterance Timing Adjustment Mode", Canvas.TimingAdjustMode, value =>
        {
            Canvas.TimingAdjustMode = value;
            if (value)
            {
                // 旧版进入该模式时自动关闭“点击部分播放”，避免同一次点击触发播放。
                Canvas.ClickPlayRangeMode = false;
            }
        }));
        mouse.Items.Add(CheckItem("Partial play by click", Canvas.ClickPlayRangeMode,
            value => Canvas.ClickPlayRangeMode = value));
        options.Items.Add(mouse);
        var eMenu = new MenuItem { Header = "Notation of Right Blank Parameter" };
        _ePositiveItem = RadioItem("From the End of File (Positive value, UTAU v0.2.43 and before only accepts this)", Canvas.SetE,
            () => ChangeENotation(true), eMenu);
        _eNegativeItem = RadioItem("From the Left Blank (Negative value, available for UTAU v0.2.45beta and later)", !Canvas.SetE,
            () => ChangeENotation(false), eMenu);
        eMenu.Items.Add(_ePositiveItem);
        eMenu.Items.Add(_eNegativeItem);
        options.Items.Add(eMenu);
        options.Items.Add(new Separator());
        options.Items.Add(CommandItem("Utterance Timing Check Settings", OpenUttTiming));
        options.Items.Add(CommandItem("Test Synthesis Settings (Play=F10)", OpenSynTest));
        options.Items.Add(CommandItem("Region Play Settings", OpenPlayRange));
        options.Items.Add(CommandItem("Auto Focus Settings", OpenAutoFocus));
        options.Items.Add(CommandItem("Audio I/O Settings", OpenIo));
        options.Items.Add(CommandItem("Advanced Settings", OpenSettings));
        options.Items.Add(new Separator());
        var language = new MenuItem { Header = "Language" };
        foreach (var candidate in new[]
                 {
                     AppLanguage.English,
                     AppLanguage.Japanese,
                     AppLanguage.Chinese,
                 })
        {
            var item = new MenuItem
            {
                Header = candidate.NativeName(),
                ToggleType = MenuItemToggleType.CheckBox,
                IsChecked = LocalizationService.CurrentLanguage == candidate,
                GroupName = "Language",
            };
            var selected = candidate;
            item.Click += (_, _) => SelectLanguage(selected);
            language.Items.Add(item);
        }

        options.Items.Add(language);
        menu.Items.Add(options);

        // Tools
        var tools = new MenuItem { Header = "Tools" };
        var auto = new MenuItem { Header = "Parameter Automatic Estimation" };
        auto.Items.Add(CommandItem("CV  (Isolated Utterances) (1)", OpenEstimateParam));
        auto.Items.Add(CommandItem("CV  (Isolated Utterances) (2) (by External Tool 'lib-an')", ShowLibAnUnavailable));
        auto.Items.Add(CommandItem("VCV (Continuous Utterances)", OpenGenParam));
        tools.Items.Add(auto);
        var wav = new MenuItem { Header = "Edit Wav Files" };
        wav.Items.Add(CommandItem("Remove All DC Offsets", RemoveDcAll));
        wav.Items.Add(CommandItem("Insert '_' to the Head of wav File Name (VCV)", () => AddUnderScore(false)));
        wav.Items.Add(CommandItem("Insert '_' to the Head of wav & frq File Name (VCV)", () => AddUnderScore(true)));
        wav.Items.Add(CommandItem("Trim wav Files", OpenCutWav));
        wav.Items.Add(CommandItem("Convert Stereo to Monaural", ConvertMonoAll));
        tools.Items.Add(wav);
        var finish = new MenuItem { Header = "Post-processing Tools" };
        finish.Items.Add(CommandItem("Substitute CV (Isolated Utterances) Aliases for Lacking VCV (Continuous Utterances) Ones", AliasComplement));
        finish.Items.Add(CommandItem("Substitute Japanese-'o' for Japanese-'wo' if It Is Lacking", WoComplement));
        tools.Items.Add(finish);
        var sort = new MenuItem { Header = "Sort the Parameter List" };
        sort.Items.Add(CommandItem("Sort by KANA Order", () => SortEntries(true)));
        sort.Items.Add(CommandItem("Sort by Wav File Name Order", () => SortEntries(false)));
        tools.Items.Add(sort);
        tools.Items.Add(new Separator());
        tools.Items.Add(CommandItem("Change Aliases", OpenChangeAlias));
        tools.Items.Add(CommandItem("Zero-cross correction", OpenZeroCross));
        tools.Items.Add(CommandItem("Open the Save Folder with Explorer", OpenSaveFolder));
        menu.Items.Add(tools);

        // Help
        var help = new MenuItem { Header = "Help" };
        help.Items.Add(CommandItem("Version", ShowVersion));
        help.Items.Add(CommandItem("Visit Official Web Page",
            () => OpenExternal("http://nwp8861.web.fc2.com/soft/setParam/")));
        help.Items.Add(CommandItem("Visit Official Download Page",
            () => OpenExternal("https://osdn.net/users/nwp8861/pf/setParam/files/")));
        menu.Items.Add(help);

        RebuildScaleMenu();
        RebuildRecentMenus();
        UpdateUndoMenu();
        LocalizationService.ApplyTo(menu);
    }

    private void SyncENotationChecks()
    {
        if (_ePositiveItem is not null)
        {
            _ePositiveItem.IsChecked = Canvas.SetE;
        }

        if (_eNegativeItem is not null)
        {
            _eNegativeItem.IsChecked = !Canvas.SetE;
        }
    }

    /// <summary>Shift+L / Shift+P 直接改 Canvas 标志后，同步菜单勾选并重绘。</summary>
    private void SyncSetSPChecks()
    {
        if (_setSRelativeItem is not null)
        {
            _setSRelativeItem.IsChecked = !Canvas.SetS;
        }

        if (_setSAbsoluteItem is not null)
        {
            _setSAbsoluteItem.IsChecked = Canvas.SetS;
        }

        if (_setPRelativeItem is not null)
        {
            _setPRelativeItem.IsChecked = !Canvas.SetP;
        }

        if (_setPAbsoluteItem is not null)
        {
            _setPAbsoluteItem.IsChecked = Canvas.SetP;
        }

        Canvas.InvalidateVisual();
    }

    /// <summary>y 轴左键切换 Sec./Bar 后，同步 Show → Time Axis 的单选状态。</summary>
    private void SyncTimeAxisChecks()
    {
        if (_axisSecondItem is not null)
        {
            _axisSecondItem.IsChecked = !Canvas.TimeAxisBars;
        }

        if (_axisBarItem is not null)
        {
            _axisBarItem.IsChecked = Canvas.TimeAxisBars;
        }

        SyncTimeScroll();
        Canvas.InvalidateVisual();
    }

    /// <summary>
    /// 旧版 <c>changeE</c>：切换右空白的正/负记法，并在必要时把已有 E 值换算过去。
    /// choice：0 = 保持绝对位置只改写法；1 = 只变符号（位置跟着变）；2 = 不转换。
    /// </summary>
    private async void ChangeENotation(bool positive)
    {
        if (_currentSet is null)
        {
            Canvas.SetE = positive;
            SyncENotationChecks();
            return;
        }

        // 需要换符号的条目：切到正数时找负值，切到负数时找正值。空栏和 0 不参与。
        var targets = _currentSet.File.Entries
            .Where(entry => !entry.E.IsEmpty && (positive ? entry.E.Value < 0 : entry.E.Value > 0))
            .ToList();

        if (targets.Count == 0)
        {
            Canvas.SetE = positive;
            SyncENotationChecks();
            return;
        }

        var choice = await ChangeEDialog.ShowAsync(this, positive);
        if (choice == 2)
        {
            // Not Change：恢复菜单勾选，不改任何数据。
            SyncENotationChecks();
            return;
        }

        var lengths = new Dictionary<string, double?>(StringComparer.OrdinalIgnoreCase);
        var planned = new List<(OtoEntry Entry, double Value)>();
        var skipped = 0;

        foreach (var entry in targets)
        {
            if (choice == 1)
            {
                planned.Add((entry, -entry.E.Value));
                continue;
            }

            var length = WavLengthFor(entry, lengths);
            if (length is null || length <= 0)
            {
                skipped++;
                continue;
            }

            var s = entry.S.Value / 1000d;
            var eAbsolute = entry.E.Value >= 0
                ? length.Value - (entry.E.Value / 1000d)
                : s + (entry.E.Value / -1000d);

            var raw = positive
                ? (length.Value - eAbsolute) * 1000d
                : (s - eAbsolute) * 1000d;

            // 正数记法不能是负值；负数记法保持 <= 0，避免写出与记法相反的值。
            raw = positive ? Math.Max(raw, 0) : Math.Min(raw, 0);
            planned.Add((entry, raw));
        }

        if (planned.Count == 0)
        {
            Canvas.SetE = positive;
            SyncENotationChecks();
            SetStatus(T("right blank values were not changed because the wav files could not be read."));
            return;
        }

        PushUndo();
        foreach (var (entry, raw) in planned)
        {
            entry.E = OtoValue.FromValue(OtoMath.Cut3(raw));
        }

        Canvas.SetE = positive;
        SyncENotationChecks();
        ParamTable.Refresh();
        Canvas.RefreshEntry();
        SetDirty(true);

        SetStatus(skipped == 0
            ? T("converted {0} right blank value(s).", planned.Count)
            : T("converted {0} right blank value(s). {1} skipped (wav not found).", planned.Count, skipped));
    }

    private double? WavLengthFor(OtoEntry entry, Dictionary<string, double?> cache)
    {
        var directory = _currentSet?.Directory;
        if (string.IsNullOrEmpty(directory))
        {
            return null;
        }

        var path = Path.Combine(directory, entry.FileName);
        if (cache.TryGetValue(path, out var cached))
        {
            return cached;
        }

        double? length = null;
        try
        {
            length = WavDecoder.Read(path).DurationSeconds;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            length = null;
        }

        cache[path] = length;
        return length;
    }

    private void SelectLanguage(AppLanguage language)
    {
        _settings ??= SettingsStore.Load();
        _settings.Appearance.Language = language.ToCode();
        LocalizationService.SetLanguage(language);
        SettingsStore.Save(_settings);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        // 菜单项是在 BuildMenu 里动态生成的：按新语言重建一次，静态控件已由本地化服务遍历刷新。
        Dispatcher.UIThread.Post(BuildMenu, DispatcherPriority.Background);
    }

    private void RebuildRecentMenus()
    {
        if (_recentFoldersMenu is null || _recentParentsMenu is null)
        {
            return;
        }

        _recentFoldersMenu.Items.Clear();
        var folders = _settings?.RecentFolders ?? [];
        for (var i = 0; i < folders.Count; i++)
        {
            var path = folders[i];
            _recentFoldersMenu.Items.Add(CommandItem($"{i}: {path}", async () =>
            {
                if (await ConfirmDiscardEdits())
                {
                    await LoadVoicebank(path);
                }
            }));
        }

        if (folders.Count == 0)
        {
            _recentFoldersMenu.Items.Add(new MenuItem { Header = T("(none)"), IsEnabled = false });
        }

        _recentParentsMenu.Items.Clear();
        var parents = _settings?.RecentParentFolders ?? [];
        for (var i = 0; i < parents.Count; i++)
        {
            var path = parents[i];
            _recentParentsMenu.Items.Add(CommandItem($"{i}: {path}", async () =>
            {
                if (await ConfirmDiscardEdits())
                {
                    await LoadVoicebank(path);
                }
            }));
        }

        if (parents.Count == 0)
        {
            _recentParentsMenu.Items.Add(new MenuItem { Header = T("(none)"), IsEnabled = false });
        }
    }

    private void RememberRecent(string root)
    {
        _settings ??= SettingsStore.Load();
        static void Push(List<string> list, string value)
        {
            list.RemoveAll(x => string.Equals(x, value, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, value);
            if (list.Count > 30)
            {
                list.RemoveRange(30, list.Count - 30);
            }
        }

        Push(_settings.RecentFolders, root);
        var parent = Path.GetDirectoryName(root);
        if (!string.IsNullOrEmpty(parent))
        {
            Push(_settings.RecentParentFolders, parent);
        }

        SettingsStore.Save(_settings);
        RebuildRecentMenus();
    }

    private static MenuItem CommandItem(string header, Action action)
    {
        var item = new MenuItem { Header = T(header) };
        item.Click += (_, _) => action();
        return item;
    }

    private static MenuItem CheckItem(string header, bool isChecked, Action<bool> action)
    {
        var item = new MenuItem
        {
            Header = T(header),
            ToggleType = MenuItemToggleType.CheckBox,
            IsChecked = isChecked,
        };
        item.Click += (_, _) => action(item.IsChecked);
        return item;
    }

    private static MenuItem RadioItem(string header, bool isChecked, Action action, MenuItem? parent)
    {
        var item = new MenuItem
        {
            Header = T(header),
            ToggleType = MenuItemToggleType.Radio,
            IsChecked = isChecked,
            GroupName = parent?.Header?.ToString() ?? header,
        };
        item.Click += (_, _) => action();
        return item;
    }

    private void RebuildScaleMenu()
    {
        if (_scaleMenu is null)
        {
            return;
        }

        _scaleMenu.Items.Clear();
        if (_loadedSets.Count == 0)
        {
            _scaleMenu.Items.Add(new MenuItem { Header = T("(none)"), IsEnabled = false });
            return;
        }

        foreach (var set in _loadedSets)
        {
            var name = set.Name.Length == 0 ? T("(root)") : set.Name;
            var item = new MenuItem
            {
                Header = name,
                ToggleType = MenuItemToggleType.Radio,
                GroupName = "VoicebankScale",
                IsChecked = ReferenceEquals(set, _currentSet),
            };
            item.Click += async (_, _) =>
            {
                if (await ConfirmDiscardEdits())
                {
                    ShowSet(set, null);
                }
            };
            _scaleMenu.Items.Add(item);
        }
    }

    private void UpdateUndoMenu()
    {
        if (_undoItem is not null)
        {
            _undoItem.Header = _undo.Count == 0 ? T("Undo --") : T("Undo");
        }

        if (_redoItem is not null)
        {
            _redoItem.Header = _redo.Count == 0 ? T("Redo --") : T("Redo");
        }
    }

    private void SyncTimeScroll()
    {
        if (Canvas.Wav is not { } wav)
        {
            return;
        }

        _suppressSelection = true;
        TimeScroll.Minimum = 0;
        TimeScroll.Maximum = Math.Max(wav.DurationSeconds, 0);
        TimeScroll.ViewportSize = Math.Max(Canvas.ViewSeconds, 0.01);
        TimeScroll.Value = Math.Clamp(Canvas.ScrollSeconds, 0, Math.Max(wav.DurationSeconds - Canvas.ViewSeconds, 0));
        TimeScroll.SmallChange = Math.Max(Canvas.ViewSeconds / 10, 0.01);
        TimeScroll.LargeChange = Math.Max(Canvas.ViewSeconds, 0.01);
        _suppressSelection = false;
    }

    private void LayoutPanels()
    {
        var available = Canvas.Bounds.Height;
        if (available <= 0)
        {
            return;
        }

        var fixedHeight = (Canvas.ShowSpectrum ? Canvas.SpectrumHeight : 0) +
                          (Canvas.ShowPower ? Canvas.PowerHeight : 0) +
                          (Canvas.ShowF0 ? Canvas.F0Height : 0) +
                          ParamCanvas.TimeHeight;

        // 旧版本保存的面板高度可能来自“拖动失控”的坏状态（例如 powerh=425）：
        // 若固定面板之和已经挤掉波形最小高度，按比例缩回去，避免 F0/时间轴被裁掉。
        var maxFixed = (int)available - ParamCanvas.TimeHeight -
                       (Canvas.ShowWave ? ParamCanvas.MinWaveHeight : 0);
        if (maxFixed > 0 && fixedHeight > maxFixed)
        {
            var scale = (double)maxFixed / fixedHeight;
            if (Canvas.ShowSpectrum)
            {
                Canvas.SpectrumHeight = Math.Max(ParamCanvas.MinPanelHeight,
                    (int)Math.Round(Canvas.SpectrumHeight * scale));
            }

            if (Canvas.ShowPower)
            {
                Canvas.PowerHeight = Math.Max(ParamCanvas.MinPanelHeight,
                    (int)Math.Round(Canvas.PowerHeight * scale));
            }

            if (Canvas.ShowF0)
            {
                Canvas.F0Height = Math.Max(ParamCanvas.MinPanelHeight,
                    (int)Math.Round(Canvas.F0Height * scale));
            }

            fixedHeight = (Canvas.ShowSpectrum ? Canvas.SpectrumHeight : 0) +
                          (Canvas.ShowPower ? Canvas.PowerHeight : 0) +
                          (Canvas.ShowF0 ? Canvas.F0Height : 0) +
                          ParamCanvas.TimeHeight;
        }

        if (Canvas.ShowWave)
        {
            Canvas.WaveHeight = Math.Max((int)available - fixedHeight, ParamCanvas.MinWaveHeight);
        }

        Canvas.InvalidateVisual();
    }

    private void OnTableSelectionChanged()
    {
        if (_suppressSelection || _currentSet is null)
        {
            return;
        }

        var index = ParamTable.SelectedRow;
        if (index < 0 || index >= _currentSet.File.Entries.Count)
        {
            return;
        }

        _currentEntry = _currentSet.File.Entries[index];
        LoadEntry(_currentEntry, index);
        // 表格自己处理的 ↑↓ / Tab / 鼠标换行不经过 MoveRow，这里统一补一次自动聚焦。
        FocusAutoFocusParam();
    }

    private async void HandleTableCommand(string command)
    {
        switch (command)
        {
            case "copy-comma":
                await CopyCellText(",");
                return;
            case "copy-space":
                await CopyCellText(" ");
                return;
            case "paste-comma":
                await PasteCellText(",");
                return;
            case "paste-space":
                await PasteCellText(" ");
                return;
            case "duplicate":
                DuplicateCurrentRow();
                return;
            case "delete":
                DeleteCurrentRow();
                return;
            case "find":
                OpenSearch();
                return;
            case "find-again":
                DoSearch(_keyword, forward: true, _searchMatch == "sub");
                return;
            case "find-prev":
                DoSearch(_keyword, forward: false, _searchMatch == "sub");
                return;
            case "change-cell":
                OpenChangeCell();
                return;
            case "change-alias":
                OpenChangeAlias();
                return;
            case "estimate":
                OpenEstimateParam();
                return;
            case "zero-cross":
                OpenZeroCross();
                return;
            case "settings":
                OpenSettings();
                return;
        }
    }

    private async Task CopyCellText(string delimiter)
    {
        if (_currentEntry is null)
        {
            return;
        }

        var text = ParamTable.GetSelectionText(delimiter);
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            return;
        }

        var item = new DataTransferItem();
        item.SetText(text);
        var data = new DataTransfer();
        data.Add(item);
        await clipboard.SetDataAsync(data);
        SetStatus(T("copied: {0}", text));
    }

    /// <summary>
    /// 旧版 Ctrl+x（setParam.tcl:860）：<c>copyCell %W "," ; doChangeCell 0 "" 1 ""</c>，
    /// 即先复制选区，再把选中单元格清空；整个操作只产生一个撤销帧。
    /// </summary>
    private async Task CutCellText()
    {
        if (_currentSet is null)
        {
            return;
        }

        var cells = ParamTable.GetSelectedCells();
        await CopyCellText(",");
        if (cells.Count == 0)
        {
            return;
        }

        PushUndo();
        var cleared = 0;
        foreach (var (row, column) in cells)
        {
            // 列 0 是只读的 Voice 列；ApplyCellText 只接受 1..7。
            if (column > 0 && ParamTable.ApplyCellText(row, column, string.Empty))
            {
                cleared++;
            }
        }

        ParamTable.Refresh();
        if (_currentEntry is not null)
        {
            Canvas.SetEntry(_currentEntry);
            Canvas.RefreshEntry();
        }

        SetDirty(true);
        SetStatus(T("cleared {0} cells", cleared));
    }

    private async Task PasteCellText(string delimiter)
    {
        if (_currentEntry is null || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            return;
        }

        using var data = await clipboard.TryGetDataAsync();
        var text = data is null ? null : await data.TryGetTextAsync();
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        // 旧版 pasteCell：先判断复制块与选区尺寸是否一致；不一致时弹确认框（Tcl 9556-9566），
        // 默认按钮为“是”，用户选“否”则不粘贴、也不产生撤销帧。
        ParamTable.PasteSelection(text, delimiter, out var needsConfirm, apply: false);
        if (needsConfirm &&
            !await TkMessageBox.ShowAsync(
                this,
                T("Area sizes between source and destination are different. Would you want to paste?"),
                T("Confirmed"),
                "YesNo"))
        {
            return;
        }

        PushUndo();
        var written = ParamTable.PasteSelection(text, delimiter);
        if (written > 0 && _currentEntry is not null)
        {
            Canvas.SetEntry(_currentEntry);
            Canvas.RefreshEntry();
            OnTableCellCommitted(new TkTableCellEventArgs(ParamTable.SelectedRow, ParamTable.SelectedColumn));
        }
    }

    private void DuplicateCurrentRow()
    {
        if (_currentSet is null || _currentEntry is null)
        {
            return;
        }

        var index = _currentSet.File.Entries.IndexOf(_currentEntry);
        if (index < 0)
        {
            return;
        }

        PushUndo();
        var copy = Clone(_currentEntry);
        _currentSet.File.Entries.Insert(index + 1, copy);
        _suppressSelection = true;
        ParamTable.Entries = _currentSet.File.Entries;
        _suppressSelection = false;
        ParamTable.SelectedRow = index + 1;
        LoadEntry(copy, index + 1);
        SetDirty(true);
    }

    private void DeleteCurrentRow()
    {
        if (_currentSet is null || _currentEntry is null)
        {
            return;
        }

        // 旧版 deleteEntp（proc-setParam.tcl:9401-9421）：只有“同一个 wav 还有其它行”
        // （即由 duplicateEntp 复制出来的重复行）才允许删除，否则直接返回。
        var hasSibling = _currentSet.File.Entries.Any(other =>
            !ReferenceEquals(other, _currentEntry) &&
            string.Equals(other.FileId, _currentEntry.FileId, StringComparison.OrdinalIgnoreCase));
        if (!hasSibling)
        {
            var message = T("The only row of this wav file cannot be deleted.");
            SetStatus(message);
            _ = TkMessageBox.ShowAsync(this, message, T("Warning"), "OK");
            return;
        }

        var index = _currentSet.File.Entries.IndexOf(_currentEntry);
        if (index < 0)
        {
            return;
        }

        PushUndo();
        _currentSet.File.Entries.RemoveAt(index);
        _suppressSelection = true;
        ParamTable.Entries = _currentSet.File.Entries;
        _suppressSelection = false;
        var next = Math.Clamp(index, 0, _currentSet.File.Entries.Count - 1);
        ParamTable.SelectedRow = next;
        LoadEntry(_currentSet.File.Entries[next], next);
        SetDirty(true);
    }

    private void LoadEntry(OtoEntry entry, int index)
    {
        _currentEntry = entry;
        var wavPath = Path.Combine(_currentSet!.Directory, entry.FileName);
        if (File.Exists(wavPath))
        {
            if (!string.Equals(Canvas.WavPath, wavPath, StringComparison.OrdinalIgnoreCase))
            {
                Canvas.LoadWav(wavPath);
            }
        }
        else
        {
            Canvas.ClearWav();
        }

        Canvas.SetEntry(entry);
        Canvas.RefreshEntry();
        ParamTable.SoundLengthSeconds = Canvas.Wav?.DurationSeconds ?? 0;
        ParamTable.KeepOtherParamsAbsolute = Canvas.SetS;
        ParamTable.SelectedRow = index;
        SyncTimeScroll();
        UpdateRecInfo();
        UpdateMessage();
    }

    private void UpdateRecInfo()
    {
        if (_currentEntry is null)
        {
            RecLabel.Text = string.Empty;
            TypeLabel.Text = string.Empty;
            AliasLabel.Text = string.Empty;
            return;
        }

        RecLabel.Text = _currentEntry.FileId + " ";
        var setName = _currentSet?.Name;
        if (string.IsNullOrEmpty(setName))
        {
            setName = _currentSet?.File.SourcePath is { } sourcePath
                ? Path.GetFileName(sourcePath)
                : string.Empty;
        }

        // 旧版这一栏是“录音类型”（如 VCV / CV）；没有 recList 时用音阶名兜底，
        // 但根音库的 set 名就是 oto.ini，重复显示没有意义，此时留空。
        var otoFileName = _currentSet?.File.SourcePath is { } otoSource
            ? Path.GetFileName(otoSource)
            : null;
        TypeLabel.Text = string.Equals(setName, otoFileName, StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : setName ?? string.Empty;
        AliasLabel.Text = string.IsNullOrEmpty(_currentEntry.Alias) ? string.Empty : $"({_currentEntry.Alias})";
    }

    private void UpdateMessage()
    {
        // 状态栏只有一个 TextBlock（MainWindow.axaml 不在本次修改清单里），旧实现
        // UpdateMessage/SetStatus 互相覆盖：换行后操作提示会消失。这里把两部分拼起来，
        // 行号始终在左、操作提示附在后面，两者都不再丢失。
        _rowText = _currentSet is null || _currentSet.File.Entries.Count == 0
            ? "0 / 0"
            : $"{ParamTable.SelectedRow + 1} / {_currentSet.File.Entries.Count}";
        RefreshStatusBar();
    }

    private void OnCanvasValuesChanged()
    {
        ApplyAltLinkDelta();
        ParamTable.Refresh();
        UpdateMessage();
        SetDirty(true);
    }

    /// <summary>
    /// Alt+F1 / Alt+F3 联动：把当前行相对按下时基准的 S/P 增量平移到同 FileId 的其它行。
    /// 旧版 <c>_changeOtherS</c> 只在 <c>kind=="S" &amp;&amp; v(setS)==0</c>（proc-setParam.tcl:8438-8440）
    /// 或 <c>kind=="P" &amp;&amp; v(setP)==0</c>（:8496）分支里被调用；其余组合不动其它行。
    /// 负记法（E&lt;0）只跳过 E 的补偿，S/P 照移（:8651-8675）。
    /// </summary>
    private void ApplyAltLinkDelta()
    {
        if (_altLinkKind is not { } kind || _altLinkSnapshot is not { } snapshot ||
            _currentEntry is null)
        {
            return;
        }

        if (!ReferenceEquals(snapshot.Entry, _currentEntry))
        {
            ClearAltLink();
            return;
        }

        // 旧版 setParam 的 changeOtherS/changeOtherP 只在对应“保持相对位置”模式下生效。
        if (!AltLinkEnabled(kind))
        {
            ClearAltLink();
            return;
        }

        var current = KindValueMs(_currentEntry, kind);
        var delta = current - snapshot.Value;
        if (Math.Abs(delta) > 1e-9)
        {
            ShiftOtherRowsOfSameFile(_currentEntry, kind, delta);
        }

        _altLinkSnapshot = (_currentEntry, current);
    }

    /// <summary>旧版 setS/setP 门禁：只有“保持相对位置”模式才平移同 wav 其它行。</summary>
    private bool AltLinkEnabled(ParamKind kind)
        => kind switch
        {
            ParamKind.S => !Canvas.SetS,
            ParamKind.P => !Canvas.SetP,
            _ => false,
        };

    private static double KindValueMs(OtoEntry entry, ParamKind kind)
        => kind == ParamKind.S ? entry.S.Value : entry.P.Value;

    private void ShiftOtherRowsOfSameFile(OtoEntry source, ParamKind kind, double deltaMs)
    {
        if (_currentSet is null || kind is not (ParamKind.S or ParamKind.P) ||
            Math.Abs(deltaMs) < 1e-9)
        {
            return;
        }

        var max = Math.Max((Canvas.Wav?.DurationSeconds ?? 0) * 1000d, 0);
        foreach (var other in _currentSet.File.Entries)
        {
            if (ReferenceEquals(other, source) ||
                !string.Equals(other.FileId, source.FileId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // 旧版 _changeOtherS 的循环只在该行“有这个参数”时平移；E 的补偿才判 E>=0
            // （proc-setParam.tcl:8651-8675）。负记法行同样要平移 S/P，不能整行跳过。
            var shifted = KindValueMs(other, kind) + deltaMs;
            if (max > 0)
            {
                shifted = Math.Clamp(shifted, 0, max);
            }
            else
            {
                shifted = Math.Max(shifted, 0);
            }

            if (kind == ParamKind.S)
            {
                other.S = OtoValue.FromValue(shifted);
            }
            else
            {
                other.P = OtoValue.FromValue(shifted);
            }

            if (!other.E.IsEmpty && other.E.Value >= 0)
            {
                var e = other.E.Value - deltaMs;
                other.E = OtoValue.FromValue(max > 0 ? Math.Clamp(e, 0, max) : Math.Max(e, 0));
            }
        }
    }

    private void StartAltLink(ParamKind kind)
    {
        _altLinkKind = kind;
        _altLinkSnapshot = _currentEntry is { } entry ? (entry, KindValueMs(entry, kind)) : null;
    }

    private void ClearAltLink()
    {
        _altLinkKind = null;
        _altLinkSnapshot = null;
    }

    private void OnCanvasPointerMoved(object? sender, PointerEventArgs e)
    {
        if (Canvas.Wav is not { DurationSeconds: > 0 } wav)
        {
            _canvasPointerSeconds = null;
            return;
        }

        var x = e.GetPosition(Canvas).X;
        var seconds = Canvas.ScrollSeconds +
                      ((x - ParamCanvas.YAxisWidth - 1) / Math.Max(Canvas.PixelsPerSecond, 1e-6));
        _canvasPointerSeconds = Math.Clamp(seconds, 0, wav.DurationSeconds);

        // 旧版 <Motion>（setParam.tcl:541-553）：按住 F1–F5 / Alt+F1/F3 时指针移动继续 setParam。
        // 这里不压撤销点——撤销点已经在首次按下时压过一次。
        if (_pressedParamKind is { } pressed)
        {
            SetParamAtPointer(pressed, pushUndo: false);
        }
    }

    /// <summary>
    /// F1–F5：把鼠标位置设置为当前行的 S/O/P/C/E（旧版 setParam 的按键路径）。
    /// 本副本的 ParamCanvas 尚无 PointerSeconds / SetParamAt，因此在这里用公开的
    /// ScrollSeconds / PixelsPerSecond / EffectivePositiveE 等价实现。
    /// </summary>
    private void SetParamAtPointer(ParamKind kind, bool pushUndo = true)
    {
        if (_currentEntry is not { } entry || Canvas.Wav is not { DurationSeconds: > 0 } wav)
        {
            return;
        }

        var seconds = _canvasPointerSeconds ?? (Canvas.ScrollSeconds + (Canvas.ViewSeconds / 2));
        seconds = Math.Clamp(seconds, 0, wav.DurationSeconds);

        if (pushUndo)
        {
            PushUndo();
        }

        var positiveE = Canvas.EffectivePositiveE;
        var values = ReadEntryValues(entry, wav.DurationSeconds, positiveE);

        // 空 O/P/C/E 表示“该参数不存在”，不参与夹取（旧版 [array names paramS ...] 守卫）；
        // C 用 +∞ 表示无上界，传给约束函数前折成有限值；拖 C 时在拖动位置创建。
        var input = values;
        if (double.IsPositiveInfinity(input.C))
        {
            input = input with { C = wav.DurationSeconds };
        }

        if (kind == ParamKind.C && double.IsPositiveInfinity(values.C))
        {
            input = input with { C = Math.Clamp(seconds, 0, wav.DurationSeconds) };
        }

        var result = ParamConstraints.Apply(input, kind, seconds, new ParamConstraintOptions
        {
            SoundLength = wav.DurationSeconds,
            PushOthers = Canvas.BlankBroom,
            MoveSMovesOthers = !Canvas.SetS && kind == ParamKind.S,
            AllowNegativeO = Canvas.AllowNegativeO,
            IntegerMilliseconds = Canvas.IntegerMilliseconds,
            LinkAllParams = Canvas.FollowKind == kind,
        });
        WriteEntryValues(entry, result, wav.DurationSeconds, positiveE, kind, Canvas.IntegerMilliseconds);
        Canvas.SetEntry(entry);
        Canvas.RefreshEntry();
        OnCanvasValuesChanged();
    }

    private static ParamValues ReadEntryValues(OtoEntry entry, double wavSeconds, bool positiveE)
    {
        var s = entry.S.Value / 1000d;
        var o = s + (entry.O.Value / 1000d);
        var p = s + (entry.P.Value / 1000d);
        var c = entry.C.IsEmpty ? double.PositiveInfinity : s + (entry.C.Value / 1000d);
        var e = entry.E.IsEmpty
            ? wavSeconds
            : positiveE
                ? wavSeconds - (entry.E.Value / 1000d)
                : s + (entry.E.Value / -1000d);
        return new ParamValues(s, o, p, c, e, !positiveE);
    }

    private static void WriteEntryValues(
        OtoEntry entry,
        ParamValues values,
        double wavSeconds,
        bool positiveE,
        ParamKind kind,
        bool integerMilliseconds)
    {
        double ToMs(double seconds) => integerMilliseconds
            ? Math.Round(seconds * 1000d, MidpointRounding.AwayFromZero)
            : seconds * 1000d;

        var sMs = ToMs(values.S);

        // 旧版 paramS2paramU（proc-setParam.tcl:8369-8374）：只写原本存在的字段；
        // 本次按下/拖动的字段允许新建（例如 F4 拖 C）。
        if (!entry.S.IsEmpty || kind == ParamKind.S)
        {
            entry.S = OtoValue.FromValue(sMs);
        }

        if (!entry.O.IsEmpty || kind == ParamKind.O)
        {
            entry.O = OtoValue.FromValue(ToMs(values.O) - sMs);
        }

        if (!entry.P.IsEmpty || kind == ParamKind.P)
        {
            entry.P = OtoValue.FromValue(ToMs(values.P) - sMs);
        }

        if (!entry.C.IsEmpty || kind == ParamKind.C)
        {
            entry.C = OtoValue.FromValue(ToMs(values.C) - sMs);
        }

        // F1–F4 不凭空给原本为空的 E 造值；只有 F5 或 E 本来就有值时写回。
        if (kind == ParamKind.E || !entry.E.IsEmpty)
        {
            entry.E = OtoValue.FromValue(RightBlankNotation.EncodeWrite(
                values.S, values.E, wavSeconds, positiveE, integerMilliseconds));
        }
    }

    private void ReloadCurrentWav()
    {
        var path = Canvas.WavPath;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            SetStatus(T("wav file not found: {0}", path ?? string.Empty));
            return;
        }

        try
        {
            // LoadWav 内部保留 _fixedPps，因此重新载入不会丢缩放。
            Canvas.LoadWav(path);
            Canvas.SetEntry(_currentEntry);
            Canvas.RefreshEntry();
            SyncTimeScroll();
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            SetStatus(T("waveform reload failed: {0}: {1}", path, ex.Message));
        }
    }

    private void OnTableCellCommitted(TkTableCellEventArgs e)
    {
        if (_currentSet is null || e.Row < 0 || e.Row >= _currentSet.File.Entries.Count)
        {
            return;
        }

        _currentEntry = _currentSet.File.Entries[e.Row];
        Canvas.SetEntry(_currentEntry);
        Canvas.RefreshEntry();
        UpdateRecInfo();
        SetDirty(true);
    }

    private void OnCanvasPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // 兜底：若系统没有把 Alt 的 KeyUp 送到窗口，下一次不带 Alt 的点击也会退出联动。
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            ClearAltLink();
        }

        Focus();
    }

    // ------------------------------------------------------------------
    // 拖放（A2-1）：procDnd（proc-setParam.tcl:863-894）+ setParam.tcl:898
    // ------------------------------------------------------------------

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.TryGetFiles() is { Length: > 0 }
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        var files = e.DataTransfer.TryGetFiles();
        if (files is not { Length: > 0 })
        {
            return;
        }

        var path = files[0].TryGetLocalPath();
        if (!string.IsNullOrEmpty(path))
        {
            await HandleDroppedPath(path);
        }
    }

    /// <summary>
    /// 旧版 <c>procDnd</c>（proc-setParam.tcl:873-893）：
    /// 目录 → 以目录为声库加载；<c>*.ini</c> → 以父目录为声库并定位到该 set；
    /// 普通文件 → 用其所在目录。
    /// </summary>
    private async Task HandleDroppedPath(string path)
    {
        if (!await ConfirmDiscardEdits())
        {
            return;
        }

        string? directory = null;
        string? otoPath = null;
        if (Directory.Exists(path))
        {
            directory = path;
        }
        else if (path.EndsWith(".ini", StringComparison.OrdinalIgnoreCase))
        {
            // 旧版正则 {\.ini$}（-nocase）：只按扩展名判断，不要求文件确实存在。
            directory = Path.GetDirectoryName(path);
            otoPath = path;
        }
        else if (File.Exists(path))
        {
            directory = Path.GetDirectoryName(path);
        }

        if (string.IsNullOrEmpty(directory))
        {
            return;
        }

        if (otoPath is not null)
        {
            // 旧版 makeRecListFromDir 0 + readParamFile $obj（:881-884）。
            if (!await StartAutoBackupAsync(directory))
            {
                return;
            }

            LoadOtoInDirectory(directory, otoPath);
            return;
        }

        await LoadVoicebank(directory);
    }

    // ------------------------------------------------------------------
    // 自动备份（A2-2）：startAutoBackup/stopAutoBackup/doAutoBackup
    // （proc-setParam.tcl:7183-7230；间隔默认 v(autoBackup)=5，globalVar.tcl:164）
    // ------------------------------------------------------------------

    /// <summary>
    /// 旧版 <c>startAutoBackup</c>（proc-setParam.tcl:7183-7204）：切换目录时若
    /// <c>$saveDir/setParam-backup.ini</c> 已存在，提示“上次异常退出”，
    /// 默认按钮是“Exit setParam”（打开备份所在文件夹后退出）；
    /// 另一个按钮删除备份并继续。返回 false 表示用户选择退出。
    /// </summary>
    private async Task<bool> StartAutoBackupAsync(string directory)
    {
        StopAutoBackup();
        if (string.IsNullOrEmpty(directory))
        {
            return true;
        }

        _backupParamFile = Path.Combine(directory, "setParam-backup.ini");
        if (File.Exists(_backupParamFile))
        {
            var exit = await PromptBackupRecoveryAsync();
            if (exit)
            {
                OpenFolderInExplorer(directory);
                // 旧版此分支直接 exit（:7192-7197），不删除备份——备份要留给用户手工改名恢复。
                // 这里先清掉路径，避免 OnClosing 的 StopAutoBackup 把刚发现的备份删掉。
                _backupParamFile = null;
                _forceClose = true;
                Close();
                return false;
            }

            TryDeleteFile(_backupParamFile);
        }

        if (AutoBackupMinutes > 0)
        {
            _autoBackupTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(AutoBackupMinutes) };
            _autoBackupTimer.Tick += (_, _) => DoAutoBackup();
            _autoBackupTimer.Start();
        }

        return true;
    }

    /// <summary>旧版 <c>stopAutoBackup</c>（proc-setParam.tcl:7209-7217）：停表并删除备份。</summary>
    private void StopAutoBackup()
    {
        _autoBackupTimer?.Stop();
        _autoBackupTimer = null;
        if (_backupParamFile is { } path && File.Exists(path))
        {
            TryDeleteFile(path);
        }

        _backupParamFile = null;
    }

    /// <summary>旧版 <c>doAutoBackup</c>（proc-setParam.tcl:7222-7230）：把当前 paramU 写入备份。</summary>
    private void DoAutoBackup()
    {
        if (_backupParamFile is not { } path || _currentSet is null)
        {
            return;
        }

        try
        {
            // 旧版 saveParamFile $v(backupParamFile) 1；用 ToBytes 避免改动 SourcePath/注释文件。
            File.WriteAllBytes(path, _currentSet.File.ToBytes());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus(T("auto backup failed: {0}", ex.Message));
        }
    }

    /// <summary>旧版 tk_dialog（proc-setParam.tcl:7190-7191）：true = Exit setParam。</summary>
    private async Task<bool> PromptBackupRecoveryAsync()
    {
        var dialog = new Window
        {
            Title = T("Confirmed"),
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF0)),
            FontFamily = new FontFamily("Tahoma"),
            FontSize = 12,
        };

        var root = new Grid
        {
            Margin = new Thickness(16, 16, 16, 12),
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
            },
        };
        root.Children.Add(new TextBlock
        {
            Text = T("A backup file is found. The program may have terminated irregularly last time. " +
                     "In order to restore the previous state, move 'setParam-backup.ini' in the same " +
                     "folder as oto.ini, and rename it to oto.ini (to overwrite existing one, if any)."),
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 560,
        });

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 16, 0, 0),
        };
        Grid.SetRow(panel, 1);
        root.Children.Add(panel);

        var exit = true;
        var exitButton = new Button { Content = T("Exit setParam"), MinWidth = 96 };
        exitButton.Click += (_, _) => { exit = true; dialog.Close(); };
        panel.Children.Add(exitButton);
        var continueButton = new Button
        {
            Content = T("Delete backup.ini and Continue Operation"),
            MinWidth = 96,
        };
        continueButton.Click += (_, _) => { exit = false; dialog.Close(); };
        panel.Children.Add(continueButton);

        dialog.Content = root;
        LocalizationService.Apply(dialog);
        await dialog.ShowDialog(this);
        // 旧版 tk_dialog 默认按钮索引 0 = "Exit setParam"；直接关闭窗口也按默认处理。
        return exit;
    }

    private static void OpenFolderInExplorer(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = directory,
                UseShellExecute = true,
            });
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception)
        {
            // 打开资源管理器失败不影响退出流程。
        }
    }

    /// <summary>
    /// 旧版 <c>makeRecListFromDir</c>（proc-setParam.tcl:504-547）：切目录时先
    /// <c>stopAutoBackup</c>，再以 <c>$saveDir/setParam-backup.ini</c> 重新
    /// <c>startAutoBackup</c>。返回 false 表示用户在备份恢复提示里选择退出程序。
    /// </summary>
    private async Task<bool> LoadVoicebank(string root)
    {
        if (!await StartAutoBackupAsync(root))
        {
            return false;
        }

        var scan = VoicebankLayout.LoadAll(root);
        _loadedSets = scan.Sets;

        // 旧版 readParamFile（proc-setParam.tcl:7059-7101）：目录里有 wav、oto.ini 里没有对应行的，
        // 补一条空参数行，避免新录音在表格里完全看不到。
        var addedRows = 0;
        var loadErrors = new List<string>(scan.Errors);
        foreach (var loaded in scan.Sets)
        {
            try
            {
                var wavNames = Directory
                    .EnumerateFiles(loaded.Directory, "*.wav", SearchOption.TopDirectoryOnly)
                    .Select(Path.GetFileName)
                    .Where(name => !string.IsNullOrEmpty(name))
                    .Select(name => name!)
                    .ToArray();
                if (wavNames.Length > 0)
                {
                    addedRows += loaded.File.AddMissingWavEntries(loaded.Directory, wavNames);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                loadErrors.Add($"{loaded.Directory}: {ex.Message}");
            }
        }

        _scaleMenu?.Items.Clear();
        var first = scan.Sets.FirstOrDefault(s => s.File.Entries.Count > 0) ?? scan.Sets.FirstOrDefault();
        if (first is not null)
        {
            ShowSet(first, null);
        }

        SaveDirButton.Content = root;
        RememberRecent(root);
        RebuildScaleMenu();
        SetStatus(T("loaded {0} scale(s): {1}", scan.Sets.Count, root));
        if (addedRows > 0)
        {
            SetStatus(T("loaded {0} scale(s): {1} (+{2} wav without oto row)", scan.Sets.Count, root, addedRows));
        }

        if (loadErrors.Count > 0)
        {
            SetStatus(T("loaded {0} scale(s): {1} ({2} warnings)", scan.Sets.Count, root, loadErrors.Count));
        }

        return true;
    }

    private void ShowSet(VoicebankOtoSet set, OtoEntry? preferred)
    {
        // 撤销/重做快照只属于一个 oto.ini；换库/换音阶时必须清空，否则会把别的库的条目写进来。
        if (!ReferenceEquals(_currentSet, set))
        {
            _undo.Clear();
            _redo.Clear();
            UpdateUndoMenu();
        }

        _currentSet = set;
        _suppressSelection = true;
        ParamTable.Entries = set.File.Entries;
        _suppressSelection = false;

        var index = preferred is null ? 0 : set.File.Entries.IndexOf(preferred);
        if (index < 0)
        {
            index = 0;
        }

        if (set.File.Entries.Count > 0)
        {
            ParamTable.SelectedRow = index;
            LoadEntry(set.File.Entries[index], index);
            // 换 oto / 音阶后旧版同样会走 jumpRec 的聚焦逻辑。
            FocusAutoFocusParam();
        }
        else
        {
            Canvas.ClearWav();
            UpdateRecInfo();
        }

        RebuildScaleMenu();
        SyncENotationFromEntries();
        SetDirty(_dirty);
    }

    /// <summary>
    /// 载入音库后让"右空白记法"菜单跟文件实际记法一致（全负→负记法，全正→正记法，混合则不动）。
    /// 只同步 UI 状态，不改任何数据；写回规则本身由 <see cref="ParamCanvas.EffectivePositiveE"/> 保证。
    /// </summary>
    private void SyncENotationFromEntries()
    {
        if (_currentSet is null)
        {
            return;
        }

        var detected = RightBlankNotation.Detect(
            _currentSet.File.Entries.Where(entry => !entry.E.IsEmpty).Select(entry => entry.E.Value));
        if (detected is null || Canvas.SetE == detected.Value)
        {
            return;
        }

        Canvas.SetE = detected.Value;
        SyncENotationChecks();
    }

    private async void HandleOpenRequest(VLabelerOpenRequest request)
    {
        try
        {
            var root = Path.GetDirectoryName(request.ProjectFile);
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            {
                SetStatus(T("invalid projectFile: {0}", request.ProjectFile));
                return;
            }

            var scan = VoicebankLayout.LoadAll(root);
            _loadedSets = scan.Sets;
            var wanted = VoicebankLayout.NormalizeSetName(request.ParentFolderName);
            var set = scan.Sets.FirstOrDefault(s => s.Name == wanted) ?? scan.Sets.FirstOrDefault();
            if (set is null)
            {
                SetStatus(T("no oto.ini: {0}", root));
                return;
            }

            var entry = set.File.Entries.FirstOrDefault(e => e.Alias == request.EntryName)
                        ?? set.File.Entries.FirstOrDefault();
            if (!await ConfirmDiscardEdits())
            {
                return;
            }

            ShowSet(set, entry);
            RebuildScaleMenu();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            SetStatus(ex.Message);
        }
    }

    private async Task ChooseFolder()
    {
        if (!await ConfirmDiscardEdits())
        {
            return;
        }

        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = T("Set Recording Folder"),
            AllowMultiple = false,
        });
        if (folders.Count == 0)
        {
            return;
        }

        var path = folders[0].TryGetLocalPath();
        if (!string.IsNullOrEmpty(path))
        {
            await LoadVoicebank(path);
        }
    }

    private async Task OpenOtoFile()
    {
        if (!await ConfirmDiscardEdits())
        {
            return;
        }

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = T("Load Voice Configurations"),
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(T("UTAU param file (*.ini)")) { Patterns = ["*.ini"] }],
        });
        if (files.Count == 0)
        {
            return;
        }

        var path = files[0].TryGetLocalPath();
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        var dir = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(dir))
        {
            return;
        }

        LoadOtoInDirectory(dir, path);
    }

    /// <summary>
    /// 旧版 <c>procDnd</c> 的 <c>*.ini</c> 分支（proc-setParam.tcl:880-885）：以父目录为
    /// 声库目录扫描全部音阶，但当前 set 必须是被拖入/选中的那个 oto.ini
    /// （<c>makeRecListFromDir 0</c> + <c>readParamFile $obj</c>）。
    /// </summary>
    private bool LoadOtoInDirectory(string dir, string path)
    {
        // 先扫描目录以保留多音阶菜单，但当前 set 必须是被选中的那个 oto.ini。
        var scan = VoicebankLayout.LoadAll(dir);
        _loadedSets = scan.Sets;
        var selected = scan.Sets.FirstOrDefault(set =>
            string.Equals(Path.GetFullPath(set.File.SourcePath ?? string.Empty), Path.GetFullPath(path),
                StringComparison.OrdinalIgnoreCase))
            ?? scan.Sets.FirstOrDefault();
        if (selected is null)
        {
            SetStatus(T("no oto.ini: {0}", dir));
            return false;
        }

        ShowSet(selected, null);
        SaveDirButton.Content = dir;
        RememberRecent(dir);
        RebuildScaleMenu();
        SetStatus(T("loaded {0} scale(s): {1}", scan.Sets.Count, dir));
        return true;
    }

    private void OpenSaveFolder()
    {
        var dir = _currentSet?.Directory;
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
        {
            return;
        }

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = dir,
            UseShellExecute = true,
        });
    }

    private sealed record UndoSnapshot(string SourcePath, List<OtoEntry> Entries);

    private void PushUndo()
    {
        if (_currentSet is null)
        {
            return;
        }

        PushUndoSnapshot(Snapshot());
    }

    private void PushUndoSnapshot(UndoSnapshot snapshot)
    {
        _undo.Add(snapshot);
        if (_undo.Count > 100)
        {
            _undo.RemoveAt(0);
        }

        _redo.Clear();
        UpdateUndoMenu();
        SetDirty(true);
    }

    private UndoSnapshot Snapshot()
        => new(_currentSet!.File.SourcePath ?? string.Empty,
            _currentSet.File.Entries.Select(Clone).ToList());

    private bool SnapshotMatchesCurrentSet(UndoSnapshot snapshot)
    {
        var current = _currentSet?.File.SourcePath ?? string.Empty;
        if (string.Equals(snapshot.SourcePath, current, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        SetStatus(T("undo/redo ignored: the snapshot belongs to another voice configuration."));
        return false;
    }

    private static OtoEntry Clone(OtoEntry source)
        => new(source.FileName, source.Alias, source.S, source.C, source.E, source.P, source.O, source.Comment);

    private void Undo()
    {
        if (_currentSet is null || _undo.Count == 0)
        {
            return;
        }

        var snapshot = _undo[^1];
        if (!SnapshotMatchesCurrentSet(snapshot))
        {
            _undo.Clear();
            _redo.Clear();
            UpdateUndoMenu();
            return;
        }

        _redo.Add(Snapshot());
        _undo.RemoveAt(_undo.Count - 1);
        Restore(snapshot);
        UpdateUndoMenu();
    }

    private void Redo()
    {
        if (_currentSet is null || _redo.Count == 0)
        {
            return;
        }

        var snapshot = _redo[^1];
        if (!SnapshotMatchesCurrentSet(snapshot))
        {
            _undo.Clear();
            _redo.Clear();
            UpdateUndoMenu();
            return;
        }

        _undo.Add(Snapshot());
        _redo.RemoveAt(_redo.Count - 1);
        Restore(snapshot);
        UpdateUndoMenu();
    }

    private void Restore(UndoSnapshot snapshot)
    {
        if (_currentSet is null)
        {
            return;
        }

        var index = ParamTable.SelectedRow;
        _currentSet.File.Entries.Clear();
        foreach (var entry in snapshot.Entries)
        {
            _currentSet.File.Entries.Add(Clone(entry));
        }

        _suppressSelection = true;
        ParamTable.Entries = _currentSet.File.Entries;
        _suppressSelection = false;
        ParamTable.SelectedRow = Math.Clamp(index, 0, Math.Max(_currentSet.File.Entries.Count - 1, 0));
        if (_currentSet.File.Entries.Count > 0)
        {
            LoadEntry(_currentSet.File.Entries[ParamTable.SelectedRow], ParamTable.SelectedRow);
        }

        SetDirty(true);
    }

    private bool SaveCurrentSet()
    {
        if (_currentSet?.File.SourcePath is not { } path)
        {
            SetStatus(T("save failed: no save destination"));
            return false;
        }

        try
        {
            OtoBackup.BackupBeforeSave(path);
            _currentSet.File.Save(path, writeComments: true);
            SetDirty(false);
            SetStatus(T("saved: {0}", path));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus(T("save failed: {0}", ex.Message));
            return false;
        }
    }

    private async Task<bool> SaveCurrentSetAs()
    {
        if (_currentSet is null)
        {
            return false;
        }

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = T("Save Voice Configurations as"),
            SuggestedFileName = "oto.ini",
            DefaultExtension = "ini",
            FileTypeChoices = [new FilePickerFileType(T("UTAU param file (*.ini)")) { Patterns = ["*.ini"] }],
        });
        if (file is null)
        {
            return false;
        }

        var path = file.TryGetLocalPath();
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        try
        {
            _currentSet.File.Save(path, writeComments: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus(T("save failed: {0}", ex.Message));
            return false;
        }

        // 另存成功后当前 set 的 SourcePath 已被 OtoFile.Save 更新，标题/星号随之刷新。
        SetDirty(false);
        if (Path.GetDirectoryName(path) is { Length: > 0 } savedDir)
        {
            SaveDirButton.Content = savedDir;
            RememberRecent(savedDir);
        }

        SetStatus(T("saved: {0}", path));
        return true;
    }

    private async void LoadInitialisationFile()
    {
        if (!await ConfirmDiscardEdits())
        {
            return;
        }

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = T("Load Specified Initialisation File"),
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType(T("setParam settings (*.json)")) { Patterns = ["*.json"] },
                new FilePickerFileType(T("All Files")) { Patterns = ["*"] },
            ],
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path || !File.Exists(path))
        {
            return;
        }

        _settings = SettingsStore.Load(path);
        LocalizationService.SetLanguage(LanguageCodes.Parse(_settings.Appearance.Language));
        ApplySettings();
        SetStatus(T("settings loaded: {0}", path));
    }

    private void SaveSettings()
    {
        _settings ??= SettingsStore.Load();
        _settings.View ??= new ViewStateSettings();
        CaptureViewState();
        SetStatus(SettingsStore.TrySave(_settings)
            ? T("settings saved")
            : T("settings could not be saved"));
    }

    private void ApplySettings()
    {
        if (_settings is null)
        {
            return;
        }

        Canvas.IntegerMilliseconds = _settings.Editing.IntegerMilliseconds;
        Canvas.WaveScale = _settings.Waveform.Scale;
        Canvas.SpectrumOptions = new SpectrogramOptions
        {
            FftLength = _settings.Spectrum.FftLength,
            WindowLength = _settings.Spectrum.WindowLength,
            Window = _settings.Spectrum.Window,
            TopFrequency = _settings.Spectrum.TopFrequency,
            PreEmphasis = _settings.Spectrum.PreEmphasis,
            Brightness = _settings.Spectrum.Brightness,
            Contrast = _settings.Spectrum.Contrast,
            Colormap = _settings.Spectrum.Colormap,
        };
        Canvas.F0FrameSeconds = _settings.F0.FrameSeconds;
        Canvas.F0WindowSeconds = _settings.F0.WindowSeconds;
        // 画布的 F0 上下限只用于绘制：优先用“显示范围”（旧版 f0(showMinFreq/showMaxFreq)），
        // 没设置过才退回分析范围。
        Canvas.F0MinHz = _settings.F0.ShowMinHz > 0 ? _settings.F0.ShowMinHz : _settings.F0.MinHz;
        Canvas.F0MaxHz = _settings.F0.ShowMaxHz > 0 ? _settings.F0.ShowMaxHz : _settings.F0.MaxHz;
        // 显示范围（F0MinHz/F0MaxHz）与提取范围是两件事，旧版分别是 f0(showMin/showMax) 与 f0(min/max)。
        Canvas.F0AnalysisMinHz = _settings.F0.MinHz;
        Canvas.F0AnalysisMaxHz = _settings.F0.MaxHz;
        Canvas.F0FixRange = _settings.F0.FixRange;
        Canvas.F0UseSemitone = string.Equals(_settings.F0.Unit, "Semitone", StringComparison.OrdinalIgnoreCase);
        Canvas.F0ShowToneLines = _settings.F0.ShowToneLines;
        Canvas.F0ShowTargetLine = _settings.F0.ShowTargetLine;
        Canvas.F0TargetHz = _settings.F0.TargetHz;
        Canvas.WaveColor = ParseColor(_settings.Appearance.WaveColor, Colors.Black);
        Canvas.PowerColor = ParseColor(_settings.Appearance.PowerColor, Colors.Blue);
        Canvas.F0Color = ParseColor(_settings.Appearance.F0Color, Colors.Blue);
        Canvas.TargetF0Color = ParseColor(_settings.Appearance.TargetF0Color, Colors.Red);
        Canvas.PowerFrameSeconds = _settings.Power.FrameSeconds;
        Canvas.PowerWindowSeconds = _settings.Power.WindowSeconds;
        Canvas.PowerPreEmphasis = _settings.Power.PreEmphasis;
        Canvas.PowerWindowType = _settings.Power.Window;
        Canvas.ToneLineColor = ParseColor(_settings.Appearance.ToneLineColor, Color.FromRgb(0xFF, 0xFF, 0xF0));
        Canvas.F0Method = _settings.F0.Method;
        ParamTable.RowHeight = _settings.Appearance.TableRowHeight;
        ParamTable.FontSize = _settings.Appearance.TableFontSize;

        // 旧版启动恢复（setParam.tcl:349 wm attributes -alpha $v(alpha)）与 saveSettings
        // （proc-setParam.tcl:4990-5040）持久化的运行时状态。
        // 注意：面板显隐/高度、窗口与分栏尺寸属于“界面状态”，现在由独立的
        // %LOCALAPPDATA%\setParam\ui-state.json 负责（见 ApplyUiState），这里不再从
        // settings.json 的 View 里恢复，否则删掉 ui-state.json 也无法回到默认界面。
        _settings.View ??= new ViewStateSettings();
        var view = _settings.View;
        Canvas.SetS = view.SetS;
        Canvas.SetP = view.SetP;
        Canvas.AllowNegativeO = view.AllowNegativeO;
        Canvas.BlankBroom = view.BlankBroom;
        Canvas.TimingAdjustMode = view.TimingAdjustMode;
        Canvas.ClickPlayRangeMode = view.ClickPlayRangeMode;
        Canvas.TimeAxisBars = view.TimeAxisBars;
        Canvas.Bpm = view.Bpm > 0 ? view.Bpm : 120;
        Canvas.BpmOffsetSeconds = view.BpmOffset;
        _cutBlankEnabled = view.CutBlankEnabled;
        _alpha = view.Alpha is > 0 and <= 1 ? view.Alpha : 1;
        Opacity = _alpha;
        Topmost = view.AlwaysOnTop;
        ParamTable.KeepOtherParamsAbsolute = view.SetS;
        SyncShowMenuChecks();
        if (_axisSecondItem is not null && _axisBarItem is not null)
        {
            _axisSecondItem.IsChecked = !Canvas.TimeAxisBars;
            _axisBarItem.IsChecked = Canvas.TimeAxisBars;
        }

        Canvas.RefreshColors();
    }

    /// <summary>
    /// 把当前界面状态写回 <see cref="_settings"/>.View（旧版 Exit → saveSettings）。
    /// 在退出与“保存初始化文件”前调用，保证下次启动能恢复面板显隐/高度、BPM 等。
    /// </summary>
    private void CaptureViewState()
    {
        _settings ??= SettingsStore.Load();
        _settings.View ??= new ViewStateSettings();
        var view = _settings.View;
        view.ShowWave = Canvas.ShowWave;
        view.WaveHeight = Canvas.WaveHeight;
        view.ShowSpectrum = Canvas.ShowSpectrum;
        view.SpectrumHeight = Canvas.SpectrumHeight;
        view.ShowPower = Canvas.ShowPower;
        view.PowerHeight = Canvas.PowerHeight;
        view.ShowF0 = Canvas.ShowF0;
        view.F0Height = Canvas.F0Height;
        view.SetS = Canvas.SetS;
        view.SetP = Canvas.SetP;
        view.AllowNegativeO = Canvas.AllowNegativeO;
        view.BlankBroom = Canvas.BlankBroom;
        view.CutBlankEnabled = _cutBlankEnabled;
        view.TimingAdjustMode = Canvas.TimingAdjustMode;
        view.ClickPlayRangeMode = Canvas.ClickPlayRangeMode;
        view.TimeAxisBars = Canvas.TimeAxisBars;
        view.Bpm = Canvas.Bpm;
        view.BpmOffset = Canvas.BpmOffsetSeconds;
        view.Alpha = _alpha;
        view.AlwaysOnTop = Topmost;
    }

    /// <summary>
    /// “模型 → 界面”：恢复 <see cref="UiStateStore"/> 里的窗口尺寸、参数表宽度、列宽、
    /// 四个面板的显隐与高度。启动时在 <see cref="ApplySettings"/> 之后调用一次。
    /// </summary>
    private void ApplyUiState()
    {
        var ui = _uiState;
        if (ui.WindowWidth >= MinWidth)
        {
            Width = ui.WindowWidth;
        }

        if (ui.WindowHeight >= MinHeight)
        {
            Height = ui.WindowHeight;
        }

        // 参数表宽度：夹到窗口内，至少给波形留 200 DIP。
        var maxTableWidth = Math.Max(Width - 200, 200);
        var tableWidth = Math.Clamp(ui.TableWidth, 200, maxTableWidth);
        BodyGrid.ColumnDefinitions[0].Width = new GridLength(tableWidth);
        ParamTable.SetColumnWidths(ui.ColumnWidths);

        Canvas.ShowWave = ui.ShowWave;
        Canvas.ShowSpectrum = ui.ShowSpectrum;
        Canvas.ShowPower = ui.ShowPower;
        Canvas.ShowF0 = ui.ShowF0;
        Canvas.WaveHeight = ui.WaveHeight;
        Canvas.SpectrumHeight = ui.SpectrumHeight;
        Canvas.PowerHeight = ui.PowerHeight;
        Canvas.F0Height = ui.F0Height;
        LayoutPanels();
        SyncShowMenuChecks();
        Canvas.RefreshAnalysis();
        Canvas.InvalidateVisual();

        // 最大化要等窗口真正显示后再设置；ApplyUiState 由 OnAfterFirstRender 调用。
        if (ui.WindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }

        _uiStateReady = true;
    }

    /// <summary>把当前界面（窗口/分栏/列宽/面板）写回 <see cref="_uiState"/>。</summary>
    private void CaptureUiState()
    {
        // 最大化时 Bounds 是屏幕尺寸，还原尺寸要保留上一次 Normal 状态的值。
        if (WindowState == WindowState.Normal)
        {
            _uiState.WindowWidth = Math.Max(Bounds.Width, MinWidth);
            _uiState.WindowHeight = Math.Max(Bounds.Height, MinHeight);
        }

        // 最小化时窗口状态不是“用户选择的状态”，保留上一次的最大化标记。
        if (WindowState != WindowState.Minimized)
        {
            _uiState.WindowMaximized = WindowState == WindowState.Maximized;
        }

        var tableWidth = BodyGrid.ColumnDefinitions[0].ActualWidth;
        if (double.IsFinite(tableWidth) && tableWidth > 0)
        {
            _uiState.TableWidth = tableWidth;
        }

        _uiState.ColumnWidths = ParamTable.GetColumnWidths();
        _uiState.ShowWave = Canvas.ShowWave;
        _uiState.ShowSpectrum = Canvas.ShowSpectrum;
        _uiState.ShowPower = Canvas.ShowPower;
        _uiState.ShowF0 = Canvas.ShowF0;
        _uiState.WaveHeight = Canvas.WaveHeight;
        _uiState.SpectrumHeight = Canvas.SpectrumHeight;
        _uiState.PowerHeight = Canvas.PowerHeight;
        _uiState.F0Height = Canvas.F0Height;
    }

    /// <summary>
    /// 界面变化后延迟写盘（合并连续的拖动/尺寸变化）。
    /// 用 600ms 防抖：拖分栏/列宽时不会每像素写一次文件。
    /// </summary>
    private void RequestUiStateSave()
    {
        if (!_uiStateReady)
        {
            return;
        }

        _uiStateSaveTimer ??= CreateUiStateSaveTimer();
        _uiStateSaveTimer.Stop();
        _uiStateSaveTimer.Start();
    }

    private DispatcherTimer CreateUiStateSaveTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            FlushUiState();
        };
        return timer;
    }

    /// <summary>立即把界面状态写盘（退出前 / 定时器到点）。</summary>
    private void FlushUiState()
    {
        _uiStateSaveTimer?.Stop();
        if (!_uiStateReady)
        {
            return;
        }

        CaptureUiState();
        UiStateStore.TrySave(_uiState);
    }

    private async void OpenSettings()
    {
        _settings ??= SettingsStore.Load();
        // 详细设置只改波形/频谱/F0 等参数，不编辑“面板显隐/高度”等 View 状态。
        // 但菜单/鼠标改过这些状态时，_settings.View 可能还是旧值；先同步一次，
        // 否则点「应用」会用旧的 View 覆盖画布（表现为频谱/音高面板突然消失）。
        CaptureViewState();
        CaptureUiState();
        var dialog = new SettingsWindow(_settings);
        // Apply 按钮：SettingsWindow 已自行持久化，这里只负责把新值套回画布并刷新界面。
        dialog.SettingsApplied += (_, _) =>
        {
            _settings = dialog.Settings;
            CaptureViewState();
            ApplySettings();
            LayoutPanels();
            RequestUiStateSave();
            SetStatus(T("settings saved"));
        };
        if (await dialog.ShowDialog<bool>(this))
        {
            _settings = dialog.Settings;
            CaptureViewState();
            ApplySettings();
            LayoutPanels();
            RequestUiStateSave();
            SetStatus(SettingsStore.TrySave(_settings)
                ? T("settings saved")
                : T("settings could not be saved"));
        }
    }

    /// <summary>
    /// 旧版 changeCell（proc-setParam.tcl:1714-1786）：非模态窗口，无 grab。
    /// 打开后仍可在表格里自由框选；点 Run 时按“那一刻”的选区应用（doChangeCell:1809 getCurSelection）。
    /// </summary>
    private void OpenChangeCell()
    {
        if (_currentSet is null)
        {
            return;
        }

        if (_changeCellWindow is { } existing)
        {
            existing.Activate();
            return;
        }

        var dialog = new ChangeCellWindow(
            _changeCellMode, _changeCellValue, _changeCellRestrict, _changeCellRVal);
        _changeCellWindow = dialog;
        dialog.Applied += () => ApplyChangeCell(dialog);
        dialog.Closed += (_, _) =>
        {
            if (ReferenceEquals(_changeCellWindow, dialog))
            {
                _changeCellWindow = null;
            }

            Focus();
        };
        dialog.Show(this);
    }

    private void ApplyChangeCell(ChangeCellWindow dialog)
    {
        if (_currentSet is null)
        {
            return;
        }

        // chCell(*) 在旧版是全局量，关窗不重置；重开沿用上次输入。
        _changeCellMode = dialog.CcMode;
        _changeCellValue = dialog.CcVal;
        _changeCellRestrict = dialog.RestrictMode;
        _changeCellRVal = dialog.RVal;

        if (dialog.CcVal == "-")
        {
            _changeCellValue = "0";
        }

        if (!double.TryParse(_changeCellValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            value = 0;
        }

        // 关键：在点 Run 的这一刻取选区（窗口是非模态的，期间用户可以重新框选）。
        var cells = ParamTable.GetSelectedCells();
        if (cells.Count == 0 && _currentEntry is not null)
        {
            cells = [(ParamTable.SelectedRow, ParamTable.SelectedColumn)];
        }

        double? limit = double.TryParse(dialog.RVal, NumberStyles.Float, CultureInfo.InvariantCulture, out var r)
            ? r
            : null;

        var snapshot = Snapshot();
        var changed = 0;
        foreach (var (row, column) in cells)
        {
            if (row < 0 || row >= _currentSet.File.Entries.Count || column < 1 || column > 5)
            {
                continue;
            }

            var entry = _currentSet.File.Entries[row];
            if (!double.TryParse(TkTable.CellText(entry, column), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var currentValue))
            {
                currentValue = 0;
            }

            if (limit is { } bound && _changeCellRestrict is >= 2 and <= 4)
            {
                if (_changeCellRestrict == 2 && currentValue != bound) continue;
                if (_changeCellRestrict == 3 && currentValue < bound) continue;
                if (_changeCellRestrict == 4 && currentValue > bound) continue;
            }

            var result = _changeCellMode switch
            {
                1 => OtoMath.Cut3(currentValue + value),
                -1 => OtoMath.Cut3(currentValue - value),
                0 => value,
                2 => Math.Truncate(currentValue),
                _ => currentValue,
            };

            var text = _changeCellMode == 2
                ? ((long)result).ToString(CultureInfo.InvariantCulture)
                : result.ToString("0.###", CultureInfo.InvariantCulture);
            if (ParamTable.ApplyCellText(row, column, text))
            {
                changed++;
            }
        }

        ParamTable.Refresh();
        Canvas.RefreshEntry();
        if (changed > 0)
        {
            PushUndoSnapshot(snapshot);
        }

        SetStatus(T("change cell applied: {0}", changed));
    }

    private async void OpenChangeAlias()
    {
        if (_currentSet is null)
        {
            return;
        }

        var dialog = new ChangeAliasWindow("", "0", "0", "0");
        if (!await dialog.ShowDialog<bool>(this) || dialog.Scope == ChangeAliasScope.None)
        {
            return;
        }

        var rule = dialog.TransRule;
        // 旧版 doTransAlias（proc-setParam.tcl:1983）只在 transRule 为空时直接返回；
        // "%a" 仍是有效规则（配合删前后 N 字会改变别名），不能提前 return。
        if (string.IsNullOrEmpty(rule))
        {
            return;
        }

        var deletePre = ParseInt(dialog.DelPreNum);
        var deletePost = ParseInt(dialog.DelPostNum);
        var aliasMax = ParseInt(dialog.AliasMax);

        List<OtoEntry> targets;
        if (dialog.Scope == ChangeAliasScope.SelectedWavFiles)
        {
            targets = ParamTable.GetSelectedCells()
                .Select(cell => cell.Row)
                .Distinct()
                .Where(row => row >= 0 && row < _currentSet.File.Entries.Count)
                .Select(row => _currentSet.File.Entries[row])
                .ToList();
            if (targets.Count == 0 && _currentEntry is not null)
            {
                targets.Add(_currentEntry);
            }
        }
        else
        {
            targets = _currentSet.File.Entries.ToList();
        }
        if (targets.Count == 0)
        {
            return;
        }

        PushUndo();
        foreach (var entry in targets)
        {
            entry.Alias = AliasTools.ApplyRule(rule, entry, deletePre, deletePost);
        }

        var firstTargetIndex = _currentSet.File.Entries.IndexOf(targets[0]);
        if (targets.Any(t => t.Alias.Contains("%r", StringComparison.Ordinal)))
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            var remove = new HashSet<OtoEntry>();
            foreach (var entry in targets)
            {
                if (!AliasTools.TryResolveSerial(entry.Alias, entry.FileId, aliasMax, counts, out var resolved))
                {
                    // 旧版超限时调 deleteEntp（proc-setParam.tcl:2114-2116），而 deleteEntp 只在
                    // “同一 wav 还有其它行”时才真删（:9401-9421）；删不掉的行只清掉 %r（:2117-2122）。
                    var sameWav = _currentSet.File.Entries.Count(e =>
                        !ReferenceEquals(e, entry) &&
                        string.Equals(e.FileId, entry.FileId, StringComparison.OrdinalIgnoreCase));
                    if (sameWav > 0)
                    {
                        remove.Add(entry);
                    }
                    else
                    {
                        entry.Alias = entry.Alias.Replace("%r", string.Empty);
                    }
                }
                else
                {
                    entry.Alias = resolved;
                }
            }

            foreach (var entry in remove)
            {
                _currentSet.File.Entries.Remove(entry);
            }

            foreach (var entry in targets)
            {
                entry.Alias = entry.Alias.Replace("%r", string.Empty);
            }
        }

        _suppressSelection = true;
        ParamTable.Entries = _currentSet.File.Entries;
        _suppressSelection = false;
        var index = Math.Clamp(firstTargetIndex, 0, Math.Max(_currentSet.File.Entries.Count - 1, 0));
        if (_currentSet.File.Entries.Count > 0)
        {
            ParamTable.SelectedRow = index;
            LoadEntry(_currentSet.File.Entries[index], index);
        }

        ParamTable.Refresh();
        SetDirty(true);
        SetStatus(T("aliases changed: {0}", targets.Count));
    }

    private static Color ParseColor(string? text, Color fallback)
        => Color.TryParse(text, out var color) ? color : fallback;

    private static int ParseInt(string? text)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private async Task ToggleCutBlank(bool value)
    {
        if (value)
        {
            var ok = await TkMessageBox.ShowAsync(this,
                T("F9 cuts the wav files between the left and right blanks.\nThis rewrites the wav files and cannot be undone. Continue?"),
                T("Confirmed"), "Yes");
            if (!ok)
            {
                BuildMenu();
                return;
            }
        }

        _cutBlankEnabled = value;
    }

    /// <summary>旧版 F9 cutBlank：把每行 S..E 之外的部分裁掉，并把 S 归 0。</summary>
    private void CutBlank()
    {
        if (!_cutBlankEnabled || _currentSet is null)
        {
            return;
        }

        var rows = ParamTable.GetSelectedCells()
            .Select(cell => cell.Row)
            .Distinct()
            .Where(row => row >= 0 && row < _currentSet.File.Entries.Count)
            .ToList();
        if (rows.Count == 0)
        {
            rows.Add(ParamTable.SelectedRow);
        }

        var changed = 0;
        var errors = 0;
        var failedNames = new List<string>();
        string? reloadError = null;
        var lengths = new Dictionary<string, double?>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var entry = _currentSet.File.Entries[row];
            var length = WavLengthFor(entry, lengths);
            if (length is null)
            {
                errors++;
                AddUnique(failedNames, entry.FileName);
                continue;
            }

            var s = entry.S.Value / 1000d;
            var e = entry.E.Value >= 0
                ? length.Value - (entry.E.Value / 1000d)
                : s + (entry.E.Value / -1000d);
            if (s <= 0 && entry.E.Value == 0)
            {
                continue;
            }

            var path = Path.Combine(_currentSet.Directory, entry.FileName);
            var backup = path + ".bak";
            var temp = path + ".setparam-tmp";
            var backedUp = false;
            try
            {
                var wav = WavDecoder.Read(path);
                var start = Math.Clamp((int)Math.Round(s * wav.SampleRate), 0, Math.Max(wav.FrameCount - 1, 0));
                var end = Math.Clamp((int)Math.Round(e * wav.SampleRate), start + 1, wav.FrameCount);
                if (end <= start)
                {
                    continue;
                }

                // 覆盖前先备份；同名 .bak 直接覆盖，避免形成 .bak.bak 备份链。
                File.Copy(path, backup, overwrite: true);
                backedUp = true;
                var trimmed = AudioTools.Trim(wav, start, end);
                WavWriter.Write(trimmed, temp);
                File.Move(temp, path, true);

                entry.S = OtoValue.FromValue(0);
                entry.E = OtoValue.FromValue(SetEValue()
                    ? 0
                    : -OtoMath.Cut3(trimmed.DurationSeconds * 1000d));
                changed++;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                errors++;
                AddUnique(failedNames, entry.FileName);
                SetStatus(T("trim failed: {0}: {1}", entry.FileName, ex.Message));

                // 失败时从 .bak 回滚，避免留下写了一半的 wav。
                try
                {
                    if (backedUp && File.Exists(backup))
                    {
                        File.Copy(backup, path, overwrite: true);
                    }
                }
                catch (Exception restoreEx) when (restoreEx is IOException or UnauthorizedAccessException)
                {
                    SetStatus(T("restore failed: {0}: {1}", entry.FileName, restoreEx.Message));
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(temp))
                    {
                        File.Delete(temp);
                    }
                }
                catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException)
                {
                    SetStatus(T("temporary file cleanup failed: {0}", cleanupEx.Message));
                }
            }
        }

        if (changed == 0)
        {
            SetStatus(failedNames.Count == 0
                ? T("no wav files were cut.")
                : T("no wav files were cut. failed: {0}", string.Join(", ", failedNames)));
            return;
        }

        // 旧版 cutBlank 会 clearUndo：wav 已被改写，不能再靠参数撤销恢复。
        _undo.Clear();
        _redo.Clear();
        UpdateUndoMenu();
        ParamTable.Refresh();

        // 旧版 cutBlank 末尾会 readWavFile：必须重读波形，否则时间轴/波形仍是裁切前的时长。
        if (_currentEntry is not null)
        {
            var currentPath = Path.Combine(_currentSet.Directory, _currentEntry.FileName);
            if (File.Exists(currentPath))
            {
                try
                {
                    Canvas.LoadWav(currentPath);
                    ParamTable.SoundLengthSeconds = Canvas.Wav?.DurationSeconds ?? 0;
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    reloadError = T("waveform reload failed: {0}: {1}", _currentEntry.FileName, ex.Message);
                }
            }

            Canvas.SetEntry(_currentEntry);
            Canvas.RefreshEntry();
            SyncTimeScroll();
        }

        SetDirty(true);
        var summary = failedNames.Count == 0
            ? T("cut {0} wav file(s). {1} skipped.", changed, errors)
            : T("cut {0} wav file(s). {1} skipped. failed: {2}", changed, errors, string.Join(", ", failedNames));
        if (reloadError is not null)
        {
            summary = $"{summary} {reloadError}";
        }

        SetStatus(summary);
    }

    private static void AddUnique(List<string> names, string name)
    {
        if (!names.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            names.Add(name);
        }
    }

    private bool SetEValue() => Canvas.EffectivePositiveE;

    /// <summary>把 "が ぎ ぐ" 这种空格分隔的模式串切成列表；空串返回 null（= 不滤波）。</summary>
    private static IReadOnlyList<string>? SplitPatterns(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var parts = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? null : parts;
    }

    /// <summary>右键菜单改了面板显隐后，把 Show 菜单的勾选同步过来。</summary>
    private void SyncShowMenuChecks()
    {
        _showWaveItem.IsChecked = Canvas.ShowWave;
        _showSpectrumItem.IsChecked = Canvas.ShowSpectrum;
        _showPowerItem.IsChecked = Canvas.ShowPower;
        _showF0Item.IsChecked = Canvas.ShowF0;
    }

    private async void OpenCutWav()
    {
        if (_currentSet?.Directory is not { } dir || !Directory.Exists(dir))
        {
            return;
        }

        var dialog = new CutWavWindow("0", "0", true);
        if (!await dialog.ShowDialog<bool>(this))
        {
            return;
        }

        if (!double.TryParse(dialog.L, NumberStyles.Float, CultureInfo.InvariantCulture, out var left) ||
            !double.TryParse(dialog.R, NumberStyles.Float, CultureInfo.InvariantCulture, out var right) ||
            left < 0 || right < 0)
        {
            await TkMessageBox.ShowAsync(this, "The value of the length to cut is invalid.", "Error", "OK");
            return;
        }

        if (left == 0 && right == 0)
        {
            return;
        }

        var confirmed = await TkMessageBox.ShowAsync(this,
            "Both ends of all wav files in the recording folder are cut.  OK?",
            "Confirmed", "YesNo");
        if (!confirmed)
        {
            return;
        }

        var files = _currentSet.File.Entries
            .Select(e => e.FileName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var progress = ProgressWindow.Show(this, "Trimming wav files");
        var processed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var skipped = new List<string>();
        var failed = new List<string>();
        for (var i = 0; i < files.Count; i++)
        {
            var name = files[i];
            var path = Path.Combine(dir, name);
            try
            {
                var problem = await Task.Run(() =>
                {
                    var wav = WavDecoder.Read(path);
                    // left/right 不能把整段 wav 吃光（旧版只检查了 >= 0）。
                    if (left + right >= wav.DurationSeconds)
                    {
                        return $"too short ({wav.DurationSeconds.ToString("0.###", CultureInfo.InvariantCulture)}s)";
                    }

                    var start = (int)Math.Round(left * wav.SampleRate);
                    var end = wav.FrameCount - (int)Math.Round(right * wav.SampleRate);
                    if (end <= start)
                    {
                        return "cut length is not smaller than the wav";
                    }

                    var trimmed = AudioTools.Trim(wav, start, end);
                    var temp = path + ".setparam-tmp";
                    WavWriter.Write(trimmed, temp);
                    File.Move(temp, path, true);
                    return null;
                });

                if (problem is null)
                {
                    processed.Add(name);
                }
                else
                {
                    skipped.Add($"{name}: {problem}");
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                failed.Add($"{name}: {ex.Message}");
            }

            ProgressWindow.Update(100.0 * i / Math.Max(files.Count, 1), "Trimming wav files");
        }

        ProgressWindow.Hide();

        if (processed.Count > 0 && dialog.AdjustSE)
        {
            foreach (var entry in _currentSet.File.Entries)
            {
                if (!processed.Contains(entry.FileName))
                {
                    continue;
                }

                var s = Math.Max(0, entry.S.Value - (left * 1000));
                entry.S = OtoValue.FromValue(OtoMath.Cut3(s));
                if (right > 0 && entry.E.Value >= 0)
                {
                    var e = Math.Max(0, entry.E.Value - (right * 1000));
                    entry.E = OtoValue.FromValue(OtoMath.Cut3(e));
                }
            }

            ParamTable.Refresh();
            Canvas.RefreshEntry();
        }

        if (processed.Count > 0 && Canvas.WavPath is { } current && File.Exists(current))
        {
            Canvas.LoadWav(current);
            Canvas.SetEntry(_currentEntry);
            Canvas.RefreshEntry();
            ParamTable.SoundLengthSeconds = Canvas.Wav?.DurationSeconds ?? 0;
            SyncTimeScroll();
        }

        if (processed.Count > 0)
        {
            // wav 已改写，旧撤销快照不能再用于恢复。
            _undo.Clear();
            _redo.Clear();
            UpdateUndoMenu();
            SetDirty(true);
        }

        var summary = new List<string> { T("trimmed {0} wav file(s).", processed.Count) };
        if (skipped.Count > 0)
        {
            summary.Add(T("skipped (left + right >= wav length): {0}", string.Join(", ", skipped.Take(10))));
        }

        if (failed.Count > 0)
        {
            summary.Add(T("failed: {0}", string.Join(", ", failed.Take(10))));
        }

        await TkMessageBox.ShowAsync(this, string.Join('\n', summary), "Trim wav Files", "OK");
    }

    private async void OpenZeroCross()
    {
        if (_currentSet is null)
        {
            return;
        }

        var dialog = new ZeroCrossWindow(true, true, true, true, true);
        if (!await dialog.ShowDialog<bool>(this) || dialog.Scope == ZeroCrossScope.None)
        {
            return;
        }

        if (!dialog.CorrectLeftBlank && !dialog.CorrectConsonant && !dialog.CorrectRightBlank &&
            !dialog.CorrectPreUtterance && !dialog.CorrectOverlap)
        {
            return;
        }

        // 旧版 doZeroCross（proc-setParam.tcl:2396-2401）：非 all 模式遍历 getCurSelection，
        // 逐行去重后处理；没有多选时退回当前行。
        var entries = _currentSet.File.Entries;
        List<OtoEntry> targets;
        if (dialog.Scope == ZeroCrossScope.SelectedRegion)
        {
            targets = ParamTable.GetSelectedCells()
                .Select(cell => cell.Row)
                .Distinct()
                .Where(row => row >= 0 && row < entries.Count)
                .OrderBy(row => row)
                .Select(row => entries[row])
                .ToList();
        }
        else
        {
            targets = entries.ToList();
        }

        if (targets.Count == 0 && _currentEntry is not null)
        {
            targets.Add(_currentEntry);
        }

        if (targets.Count == 0)
        {
            return;
        }

        PushUndo();
        var progress = ProgressWindow.Show(this, "Zero-cross correction");
        var cache = new Dictionary<string, WavData>(StringComparer.OrdinalIgnoreCase);
        var directory = _currentSet.Directory;
        for (var i = 0; i < targets.Count; i++)
        {
            var entry = targets[i];
            if (!cache.TryGetValue(entry.FileName, out var wav))
            {
                var path = Path.Combine(directory, entry.FileName);
                if (!File.Exists(path))
                {
                    continue;
                }

                wav = WavDecoder.Read(path);
                cache[entry.FileName] = wav;
            }

            ApplyZeroCross(entry, wav, dialog);
            ProgressWindow.Update(100.0 * i / targets.Count, "Zero-cross correction");
        }

        ProgressWindow.Hide();
        _suppressSelection = true;
        ParamTable.Entries = _currentSet.File.Entries;
        _suppressSelection = false;
        ParamTable.Refresh();
        Canvas.RefreshEntry();
        SetDirty(true);
        SetStatus(T("zero-cross corrected: {0} rows", targets.Count));
    }

    private static void ApplyZeroCross(OtoEntry entry, WavData wav, ZeroCrossWindow dialog)
    {
        var sampleRate = wav.SampleRate;
        var length = wav.DurationSeconds;

        void Correct(ParamKind kind, bool enabled)
        {
            if (!enabled)
            {
                return;
            }

            var absolute = kind switch
            {
                ParamKind.S => entry.S.Value / 1000d,
                ParamKind.C => (entry.S.Value + entry.C.Value) / 1000d,
                ParamKind.P => (entry.S.Value + entry.P.Value) / 1000d,
                ParamKind.O => (entry.S.Value + entry.O.Value) / 1000d,
                ParamKind.E => entry.E.Value >= 0
                    ? length - (entry.E.Value / 1000d)
                    : (entry.S.Value - entry.E.Value) / 1000d,
                _ => 0,
            };

            var sample = (int)Math.Round(absolute * sampleRate);
            var half = (int)(0.03 * sampleRate);
            var f0 = PitchRenderer.EstimateF0At(wav, Math.Max(sample - (half / 2), 0));
            if (f0 > 0)
            {
                half = (int)(1.5 / f0 * sampleRate / 2);
            }

            var zero = AudioTools.FindUpwardZeroCrossing(wav, sample, half);
            var corrected = (double)zero / sampleRate;
            switch (kind)
            {
                case ParamKind.S:
                    entry.S = OtoValue.FromValue(OtoMath.Cut3(corrected * 1000d));
                    break;
                case ParamKind.C:
                    entry.C = OtoValue.FromValue(OtoMath.Cut3((corrected - (entry.S.Value / 1000d)) * 1000d));
                    break;
                case ParamKind.P:
                    entry.P = OtoValue.FromValue(OtoMath.Cut3((corrected - (entry.S.Value / 1000d)) * 1000d));
                    break;
                case ParamKind.O:
                    entry.O = OtoValue.FromValue(OtoMath.Cut3((corrected - (entry.S.Value / 1000d)) * 1000d));
                    break;
                case ParamKind.E:
                    var value = entry.E.Value >= 0
                        ? (length - corrected) * 1000d
                        : ((entry.S.Value / 1000d) - corrected) * 1000d;
                    entry.E = OtoValue.FromValue(OtoMath.Cut3(value));
                    break;
            }
        }

        Correct(ParamKind.S, dialog.CorrectLeftBlank);
        Correct(ParamKind.C, dialog.CorrectConsonant);
        Correct(ParamKind.E, dialog.CorrectRightBlank);
        Correct(ParamKind.P, dialog.CorrectPreUtterance);
        Correct(ParamKind.O, dialog.CorrectOverlap);
    }

    private async void OpenAutoFocus()
    {
        var dialog = new AutoFocusWindow(_autoFocus);
        // 旧版没有 OK/Cancel：关闭时返回 true 表示选择已改变（Escape 也是“即时生效”），
        // false 表示没变（例如直接关窗），此时不回写、也不落盘。
        if (await dialog.ShowDialog<bool>(this))
        {
            _autoFocus = dialog.AutoFocus;
            SaveAutoFocus(_autoFocus);
        }
    }

    /// <summary>v(autoFocus) 的持久化路径（Core 的 Editing 设置里没有这个字段）。</summary>
    private static string AutoFocusFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "setParam",
        "autofocus.txt");

    /// <summary>读 v(autoFocus)；文件缺失/损坏/非法值时用旧版默认值 "P"。</summary>
    private static string LoadAutoFocus()
    {
        try
        {
            if (!File.Exists(AutoFocusFilePath))
            {
                return "P";
            }

            return NormalizeAutoFocus(File.ReadAllText(AutoFocusFilePath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or NotSupportedException or System.Security.SecurityException)
        {
            return "P";
        }
    }

    /// <summary>写 v(autoFocus)；写盘失败不打扰用户（与 SettingsStore 的兜底策略一致）。</summary>
    private static void SaveAutoFocus(string value)
    {
        try
        {
            var path = AutoFocusFilePath;
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, NormalizeAutoFocus(value));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or NotSupportedException or System.Security.SecurityException)
        {
            // 设置没保存成功不影响编辑。
        }
    }

    private static string NormalizeAutoFocus(string? value)
        => value?.Trim().ToLowerInvariant() switch
        {
            "s" => "S",
            "o" => "O",
            "p" => "P",
            "c" => "C",
            "e" => "E",
            "none" => "none",
            _ => "P",
        };

    private async void OpenSynTest()
    {
        EnsureSynTestSettingsLoaded();
        var dialog = new SynTestWindow(_synEngine, _synTone, _synOctave, _synCSpeed, _synLength,
            _synVolume, _synFlag, _synMod);
        // 旧版没有 OK/Cancel，关闭即生效：ShowDialog 的 bool 恒为 false，不能据此丢弃输入。
        _ = await dialog.ShowDialog<bool>(this);
        _synEngine = NormalizeSynEngine(dialog.SynEngine);
        _synTone = dialog.SynTone;
        _synOctave = dialog.SynOctave;
        _synCSpeed = dialog.SynCSpeed;
        _synLength = dialog.SynLength;
        _synVolume = dialog.SynVolume;
        _synFlag = dialog.SynFlag;
        _synMod = dialog.SynMod;
        SaveSynTestSettings();
    }

    /// <summary>首次打开“合成测试设置”时从 syntest.json 回填上次的值。</summary>
    private void EnsureSynTestSettingsLoaded()
    {
        if (_synSettingsLoaded)
        {
            return;
        }

        _synSettingsLoaded = true;
        var state = SynTestStore.Load();
        _synEngine = NormalizeSynEngine(state.Engine);
        _synTone = state.Tone is { Length: > 0 } tone ? tone : "C";
        _synOctave = Math.Clamp(state.Octave, 2, 5);
        _synCSpeed = state.CSpeed ?? "100";
        _synLength = state.Length ?? "1000";
        _synVolume = state.Volume ?? "100";
        _synFlag = state.Flag ?? string.Empty;
        _synMod = state.Mod ?? "0";
    }

    private void SaveSynTestSettings()
    {
        // 保存失败不影响使用（SynTestStore.Save 内部已经吞掉 IO 异常）。
        SynTestStore.Save(new SynTestState
        {
            Engine = _synEngine,
            Tone = _synTone,
            Octave = _synOctave,
            CSpeed = _synCSpeed,
            Length = _synLength,
            Volume = _synVolume,
            Flag = _synFlag,
            Mod = _synMod,
        });
    }

    /// <summary>旧版未找到引擎时按钮显示日文占位符“指定なし”，不能当成真实路径保存/使用。</summary>
    private static string NormalizeSynEngine(string? engine)
        => string.IsNullOrWhiteSpace(engine) || engine == "指定なし" ? string.Empty : engine;

    private async void OpenUttTiming()
    {
        var dialog = new UttTimingWindow(_uttClickWav, _uttTempo, _uttPreCount, _uttMix);
        if (await dialog.ShowDialog<bool>(this))
        {
            _uttClickWav = dialog.ClickWav;
            _uttTempo = dialog.Tempo;
            _uttPreCount = dialog.PreCount;
            _uttMix = dialog.Mix;
        }
    }

    private async void OpenBpm()
    {
        // 旧版 setBPMWindow（proc-setParam.tcl:2720-2796）直接读写 v(timeUnit)/v(bpm)/v(bpmOffset)，
        // 打开时用当前值而不是写死 "Sec." / "120" / "0"。
        _settings ??= SettingsStore.Load();
        _settings.View ??= new ViewStateSettings();
        var view = _settings.View;
        view.TimeAxisBars = Canvas.TimeAxisBars;
        view.Bpm = Canvas.Bpm;
        view.BpmOffset = Canvas.BpmOffsetSeconds;

        var unit = view.TimeAxisBars ? "Bar" : "Sec.";
        var bpmText = view.Bpm.ToString("0.###", CultureInfo.InvariantCulture);
        var offsetText = view.BpmOffset.ToString("0.###", CultureInfo.InvariantCulture);
        var dialog = new BpmWindow(unit, bpmText, offsetText, bpmText, offsetText);
        if (await dialog.ShowDialog<bool>(this))
        {
            if (double.TryParse(dialog.Bpm, NumberStyles.Float, CultureInfo.InvariantCulture, out var bpm) && bpm > 0)
            {
                Canvas.Bpm = bpm;
            }

            if (double.TryParse(dialog.BpmOffset, NumberStyles.Float, CultureInfo.InvariantCulture, out var offset))
            {
                Canvas.BpmOffsetSeconds = offset;
            }

            // 旧版 Redraw scale：时间轴单位跟随对话框里的 radio，不再无条件切到 Bar。
            Canvas.TimeAxisBars = string.Equals(dialog.TimeUnit, "Bar", StringComparison.Ordinal);
            view.TimeAxisBars = Canvas.TimeAxisBars;
            view.Bpm = Canvas.Bpm;
            view.BpmOffset = Canvas.BpmOffsetSeconds;
            if (_axisSecondItem is not null && _axisBarItem is not null)
            {
                _axisSecondItem.IsChecked = !Canvas.TimeAxisBars;
                _axisBarItem.IsChecked = Canvas.TimeAxisBars;
            }

            SettingsStore.TrySave(_settings);
            Canvas.InvalidateVisual();
        }
    }

    private async void OpenPlayRange()
    {
        var dialog = new PlayRangeWindow(_playRangeStart, _playRangeEnd);
        if (await dialog.ShowDialog<bool>(this))
        {
            _playRangeStart[0] = dialog.Start1;
            _playRangeEnd[0] = dialog.End1;
            _playRangeStart[1] = dialog.Start2;
            _playRangeEnd[1] = dialog.End2;
            _playRangeStart[2] = dialog.Start3;
            _playRangeEnd[2] = dialog.End3;
            _playRangeStart[3] = dialog.Start4;
            _playRangeEnd[3] = dialog.End4;
            _playRangeStart[4] = dialog.Start5;
            _playRangeEnd[4] = dialog.End5;
        }
    }

    private async void OpenIo()
    {
        var dialog = new IoWindow();
        await dialog.ShowDialog<bool>(this);
    }

    private async void OpenAlpha()
    {
        var dialog = new AlphaWindow(_alpha);
        dialog.AlphaChanged += value =>
        {
            _alpha = value;
            Opacity = value;
        };
        await dialog.ShowDialog<bool>(this);
    }

    private async void OpenChangeZoom()
    {
        var dialog = new ChangeZoomWindow(100);
        if (await dialog.ShowDialog<bool>(this) && Canvas.Wav is { } wav)
        {
            var width = Math.Max(Canvas.Bounds.Width - ParamCanvas.YAxisWidth - 1, 1);
            Canvas.ZoomTo(width / Math.Max(wav.DurationSeconds, 1e-6) * (dialog.ZoomRate / 100.0));
        }
    }

    private async void OpenSearch()
    {
        var dialog = new SearchWindow(_keyword, _searchDirection, _searchMatch);
        if (!await dialog.ShowDialog<bool>(this))
        {
            return;
        }

        _keyword = dialog.Keyword;
        _searchDirection = dialog.SDirection;
        _searchMatch = dialog.SMatch;
        // 旧版 v(sdirection)：1=下（Next），0=上（Prev），见 setParam.tcl:142 与
        // doSearchParam（proc-setParam.tcl:4140-4145）。这里 forward=true 才是“向下”。
        DoSearch(_keyword, _searchDirection != 0, _searchMatch == "sub");
    }

    private void DoSearch(string keyword, bool forward, bool partial)
    {
        if (_currentSet is null || string.IsNullOrEmpty(keyword))
        {
            return;
        }

        var entries = _currentSet.File.Entries;
        var count = entries.Count;
        if (count == 0)
        {
            return;
        }

        bool Match(OtoEntry e)
        {
            bool Hit(string? text)
            {
                if (text is null)
                {
                    return false;
                }

                return partial
                    ? text.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                    : string.Equals(text, keyword, StringComparison.OrdinalIgnoreCase);
            }

            return Hit(e.FileId) || Hit(e.Alias) || Hit(e.Comment);
        }

        // 旧版 doSearchParamNext/Prev 的 direction：1 = 向下（行号递增），0 = 向上。
        var step = forward ? 1 : -1;
        for (var i = 1; i <= count; i++)
        {
            var index = ((ParamTable.SelectedRow + (i * step)) % count + count) % count;
            if (Match(entries[index]))
            {
                ParamTable.SelectedRow = index;
                ParamTable.EnsureRowVisible(index);
                return;
            }
        }

        SetStatus(T("Not Found."));
    }

    private async void OpenEstimateParam()
    {
        if (_currentSet is null)
        {
            return;
        }

        var dialog = new EstimateParamWindow(1)
        {
            PreEmphasis = _estPreEmphasis,
            WindowLength = _estWindowLength,
            WindowType = _estWindowType,
            VLow = _estVLow,
            OvlRatio = _estOvlRatio,
        };
        if (!string.IsNullOrEmpty(_estHpfPattern))
        {
            dialog.HpfPattern = _estHpfPattern;
        }

        if (!string.IsNullOrEmpty(_estLpfPattern))
        {
            dialog.LpfPattern = _estLpfPattern;
        }

        dialog.EditOvlPatternRequested += async (_, _) =>
        {
            var ovl = Path.Combine(AppContext.BaseDirectory, "estimate-ovlPattern.txt");
            if (File.Exists(ovl))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = ovl,
                    UseShellExecute = true,
                });
            }
            else
            {
                await TkMessageBox.ShowAsync(this, T("estimate-ovlPattern.txt was not found."), T("Warning"));
            }
        };
        if (!await dialog.ShowDialog<bool>(this) || dialog.Action == EstimateParamAction.None)
        {
            return;
        }

        // 旧版 _estimateParamAll（proc-setParam.tcl:6026-6030）：paramChanged 为真时先确认
        // "Current Parameters are Overwritten.  OK?"，默认按钮是 Cancel（第 2 个按钮）。
        // 取消则直接返回：不进入推定。因为 PushUndo() 在下方，所以也不会产生撤销帧。
        if (dialog.Action == EstimateParamAction.ApplyAll && _dirty &&
            !await TkMessageBox.ShowAsync(this, "Current Parameters are Overwritten.  OK?",
                T("Confirmed"), "YesNo"))
        {
            return;
        }

        _estPreEmphasis = dialog.PreEmphasis;
        _estWindowLength = dialog.WindowLength;
        _estWindowType = dialog.WindowType;
        _estHpfPattern = dialog.HpfPattern;
        _estLpfPattern = dialog.LpfPattern;
        _estVLow = dialog.VLow;
        _estOvlRatio = dialog.OvlRatio;

        var targets = dialog.Action == EstimateParamAction.ApplySelected
            ? ParamTable.GetSelectedCells()
                .Select(cell => cell.Row)
                .Distinct()
                .Where(row => row >= 0 && row < _currentSet.File.Entries.Count)
                .Select(row => _currentSet.File.Entries[row])
                .ToList()
            : _currentSet.File.Entries.ToList();
        if (targets.Count == 0)
        {
            return;
        }

        var estimateResources = EstimateResources.Load(AppContext.BaseDirectory);
        var options = new ParamEstimateOptions
        {
            FrameSeconds = ParseDouble(dialog.FrameLength, 0.002),
            MinConsonant = ParseDouble(dialog.MinConsonant, 0.001),
            UttHighDb = ParseDouble(dialog.UttHigh, 28),
            UttLowDb = ParseDouble(dialog.UttLow, 28),
            UttKeepDb = ParseDouble(dialog.UttKeep, 5),
            UttLengthSeconds = ParseDouble(dialog.UttLengthSec, 0.05),
            SilenceLengthSeconds = ParseDouble(dialog.SilLengthSec, 0),
            WindowSeconds = ParseDouble(dialog.WindowLength, 0.02),
            PreEmphasis = ParseDouble(dialog.PreEmphasis, 0.97),
            Window = dialog.WindowType,
            VLowDb = ParseDouble(dialog.VLow, 40),
            OvlRatio = ParseDouble(dialog.OvlRatio, 0.4),
            // 旧版按 tools/hpf-*.txt、lpf-*.txt 做 FIR 后重算功率；模式表来自 estimate-ovlPattern.txt。
            HighPassPatterns = SplitPatterns(dialog.HpfPattern),
            LowPassPatterns = SplitPatterns(dialog.LpfPattern),
            HighPassCoefficients = estimateResources.HighPassCoefficients,
            LowPassCoefficients = estimateResources.LowPassCoefficients,
            OverlapPatterns = estimateResources.OverlapPatterns,
            // 旧版 f0(min)/f0(max)：估计时 pYIN 的提取范围（proc-setParam.tcl:6262-6265）。
            F0MinHz = _settings?.F0.MinHz ?? 60,
            F0MaxHz = _settings?.F0.MaxHz ?? 800,
            // 旧版 estimate(S/E/C/P/O)=0 时，后续参数以 oto 里已有的值为基准（:6189/6252/6272/6301）。
            UseExistingS = dialog.EstimateS == 0,
            UseExistingE = dialog.EstimateE == 0,
            UseExistingC = dialog.EstimateC == 0,
            UseExistingP = dialog.EstimateP == 0,
            UseExistingO = dialog.EstimateO == 0,
        };

        PushUndo();
        var progress = ProgressWindow.Show(this, "Automatic Voice Parameter Estimation");
        var cache = new Dictionary<string, WavData>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < targets.Count; i++)
        {
            var entry = targets[i];
            if (!cache.TryGetValue(entry.FileName, out var wav))
            {
                var path = Path.Combine(_currentSet.Directory, entry.FileName);
                if (!File.Exists(path))
                {
                    continue;
                }

                wav = WavDecoder.Read(path);
                cache[entry.FileName] = wav;
            }

            var times = EntryParamTimes(entry, wav.DurationSeconds);
            var existing = new EstimatedParams(times.S, times.E, times.C, times.P, times.O);
            // 旧版 preEstimateParam：estimate(preEstimateParam)=1 时按每个 wav 重估阈值（:5490-5683）。
            var wavOptions = ParamEstimator.PreEstimate(
                wav, options, filteredWav: null, enabled: dialog.PreEstimateParam != 0);
            var estimated = ParamEstimator.Estimate(wav, entry.FileName, wavOptions, existing);
            if (dialog.EstimateS != 0)
            {
                entry.S = OtoValue.FromValue(OtoMath.Cut3(estimated.S * 1000d));
            }

            if (dialog.EstimateE != 0)
            {
                entry.E = OtoValue.FromValue(OtoMath.Cut3((wav.DurationSeconds - estimated.E) * 1000d));
            }

            if (dialog.EstimateC != 0)
            {
                entry.C = OtoValue.FromValue(OtoMath.Cut3(estimated.C * 1000d));
            }

            if (dialog.EstimateP != 0)
            {
                entry.P = OtoValue.FromValue(OtoMath.Cut3((estimated.P - (entry.S.Value / 1000d)) * 1000d));
            }

            if (dialog.EstimateO != 0)
            {
                entry.O = OtoValue.FromValue(OtoMath.Cut3((estimated.O - (entry.S.Value / 1000d)) * 1000d));
            }

            ProgressWindow.Update(100.0 * i / targets.Count, "Automatic Voice Parameter Estimation");
        }

        ProgressWindow.Hide();
        _suppressSelection = true;
        ParamTable.Entries = _currentSet.File.Entries;
        _suppressSelection = false;
        ParamTable.Refresh();
        Canvas.RefreshEntry();
        SetDirty(true);
        SetStatus(T("estimated S/E/C: {0} rows", targets.Count));
    }

    private static double ParseDouble(string? text, double fallback)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : fallback;

    private async void OpenGenParam()
    {
        var dialog = new GenParamWindow(1, _genBpm, _genStart, _genStartUnit, _genOverlap,
            _genPre, _genConsonant, _genRight, _genAutoAdjustRen, _genVLow, _genSRange,
            _genAutoAdjustRen2, _genRen2Opt, _genRen2Pattern, _genSuffix, _genUseAliasMax,
            _genAliasMax, _genAliasRecList, _genUnderScoreMode);
        dialog.SaveDir = _currentSet?.Directory ?? string.Empty;
        // 旧版 initGenParam2（proc-setParam.tcl:3319-3335）：读主表当前行的 O/P/C/E，
        // 缺失的参数按 0 处理。
        dialog.CurrentSettingProvider = () => _currentEntry is { } current
            ? (current.O.IsEmpty ? 0 : current.O.Value,
               current.P.IsEmpty ? 0 : current.P.Value,
               current.C.IsEmpty ? 0 : current.C.Value,
               current.E.IsEmpty ? 0 : current.E.Value)
            : (0d, 0d, 0d, 0d);
        if (await dialog.ShowDialog<bool>(this))
        {
            _genBpm = dialog.Bpm;
            _genStart = dialog.UtteranceStart;
            _genStartUnit = dialog.StartUnit;
            _genOverlap = dialog.Overlap;
            _genPre = dialog.PreUtterance;
            _genConsonant = dialog.Consonant;
            _genRight = dialog.RightBlank;
            _genAutoAdjustRen = dialog.AutoAdjustRen;
            _genVLow = dialog.VLow;
            _genSRange = dialog.SRange;
            _genAutoAdjustRen2 = dialog.AutoAdjustRen2;
            _genRen2Opt = dialog.AutoAdjustRen2Opt;
            _genRen2Pattern = dialog.AutoAdjustRen2Pattern;
            _genSuffix = dialog.Suffix;
            _genUseAliasMax = dialog.UseAliasMax;
            _genAliasMax = dialog.AliasMax;
            _genAliasRecList = dialog.AliasRecList;
            _genUnderScoreMode = dialog.UnderScoreMode;

            var set = _currentSet;
            if (set is null)
            {
                return;
            }

            var source = set.File.Entries.ToList();
            var directory = set.Directory;
            AppendMissingWavPlaceholders(source, directory);
            var fileOrder = new List<string>();
            if (!string.IsNullOrEmpty(dialog.AliasRecList) && File.Exists(dialog.AliasRecList))
            {
                try
                {
                    var encoding = EncodingDetector.DetectFile(dialog.AliasRecList).Encoding;
                    var isIni = string.Equals(Path.GetExtension(dialog.AliasRecList), ".ini",
                        StringComparison.OrdinalIgnoreCase);
                    foreach (var line in File.ReadLines(dialog.AliasRecList, encoding))
                    {
                        var tokens = isIni
                            ? line.Split('.').Take(1)
                            : line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                        foreach (var token in tokens)
                        {
                            if (!string.IsNullOrWhiteSpace(token) && !fileOrder.Contains(token, StringComparer.Ordinal))
                            {
                                fileOrder.Add(token);
                            }
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    SetStatus(T("alias list: {0}", ex.Message));
                }
            }

            var options = new GenParamOptions
            {
                Bpm = ParseDouble(dialog.Bpm, 100),
                Start = ParseDouble(dialog.UtteranceStart, 0),
                StartUnit = dialog.StartUnit,
                Overlap = ParseDouble(dialog.Overlap, 0),
                PreUtterance = ParseDouble(dialog.PreUtterance, 0),
                Consonant = ParseDouble(dialog.Consonant, 0),
                RightBlank = ParseDouble(dialog.RightBlank, 0),
                Suffix = dialog.Suffix,
                UseAliasMax = dialog.UseAliasMax != 0,
                AliasMax = ParseInt(dialog.AliasMax),
                UnderScoreMode = dialog.UnderScoreMode,
                AutoAdjustRen = dialog.AutoAdjustRen != 0,
                // 旧版 genParam(vLow)（proc-setParam.tcl:3430）：vLow 是功率阈值相对 aveP 的偏移量。
                AutoAdjustRenVLowDb = ParseDouble(dialog.VLow, 5),
                F0MinHz = _settings?.F0.MinHz ?? 60,
                F0MaxHz = _settings?.F0.MaxHz ?? 800,
                SearchRangeSeconds = ParseDouble(dialog.SRange, 300) / 1000d,
                FileOrder = fileOrder,
            };

            var cache = new Dictionary<string, WavData?>(StringComparer.OrdinalIgnoreCase);
            var generated = await Task.Run(() => GenParamGenerator.Generate(source, options, fileName =>
            {
                if (cache.TryGetValue(fileName, out var cached))
                {
                    return cached;
                }

                var path = Path.Combine(directory, fileName);
                WavData? wav = null;
                if (File.Exists(path))
                {
                    try
                    {
                        wav = WavDecoder.Read(path);
                    }
                    catch (Exception ex) when (ex is IOException or InvalidDataException)
                    {
                        wav = null;
                    }
                }

                cache[fileName] = wav;
                return wav;
            }));

            if (generated.Count == 0)
            {
                SetStatus(T("generate params: no rows"));
                return;
            }

            if (dialog.AutoAdjustRen2 != 0)
            {
                var tool = Path.Combine(AppContext.BaseDirectory, "tools", "modifyPre.exe");
                if (!File.Exists(tool))
                {
                    // 旧版 tools/modifyPre.exe 随包分发；缺失时必须明确提示，不能静默 0 行。
                    SetStatus(T("MFCC tool not found: {0}", tool));
                }
                else
                {
                    var adjusted = await Task.Run(() => GenParamAutoAdjust2.Apply(
                        generated, directory, tool, dialog.AutoAdjustRen2Opt,
                        dialog.AutoAdjustRen2Pattern, dialog.UnderScoreMode));
                    SetStatus(T("MFCC auto correction: {0} rows", adjusted));
                }
            }

            PushUndo();
            set.File.Entries.Clear();
            set.File.Entries.AddRange(generated);
            _suppressSelection = true;
            ParamTable.Entries = set.File.Entries;
            _suppressSelection = false;
            ParamTable.SelectedRow = 0;
            LoadEntry(set.File.Entries[0], 0);
            ParamTable.Refresh();
            SetDirty(true);
            SetStatus(T("generated {0} VCV rows", generated.Count));
        }
    }

    /// <summary>
    /// 旧版 doGenParam 遍历 <c>v(recList)</c>（proc-setParam.tcl:3601-3603），而 recList 是
    /// 目录下全部 wav（makeRecListFromDir，:518-524）；readParamFile 会为“有 wav 但 oto
    /// 无行”的文件补占位行（:7059-7085，A/S 空、S/C/E/P/O = 0）。这里在交给
    /// <see cref="GenParamGenerator"/> 前补上同样的占位条目，按文件名排序，且同一 wav
    /// 已有行时不再追加（生成器仍按 FileId 只取第一行）。
    /// </summary>
    private static void AppendMissingWavPlaceholders(List<OtoEntry> source, string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        var known = new HashSet<string>(source.Select(entry => entry.FileId), StringComparer.Ordinal);
        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(directory, "*.wav", SearchOption.TopDirectoryOnly).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        var names = files
            .Select(path => Path.GetFileName(path))
            .Where(name => !string.IsNullOrEmpty(name))
            .OrderBy(name => name, StringComparer.Ordinal);
        foreach (var name in names)
        {
            var placeholder = new OtoEntry(name, string.Empty, OtoValue.Zero, OtoValue.Zero,
                OtoValue.Zero, OtoValue.Zero, OtoValue.Zero);
            if (known.Add(placeholder.FileId))
            {
                source.Add(placeholder);
            }
        }
    }

    private async void OpenReadUst()
    {
        if (_currentSet is null)
        {
            return;
        }

        var dialog = new ReadUstWindow("0", string.Empty);
        if (!await dialog.ShowDialog<bool>(this) || dialog.Action == ReadUstAction.None)
        {
            return;
        }

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = T("Select Voice Configuration File"),
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType(T("UTAU ust file (*.ust)")) { Patterns = ["*.ust", "*.tmp"] },
                new FilePickerFileType(T("All Files")) { Patterns = ["*"] },
            ],
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path || !File.Exists(path))
        {
            return;
        }

        var detection = EncodingDetector.DetectFile(path);
        var lyrics = new List<string>();
        foreach (var line in File.ReadLines(path, detection.Encoding))
        {
            var parts = line.Split('=');
            if (parts.Length > 1 && parts[0] == "Lyric" && !lyrics.Contains(parts[1], StringComparer.Ordinal))
            {
                lyrics.Add(parts[1]);
            }
        }

        if (lyrics.Count == 0)
        {
            await TkMessageBox.ShowAsync(this, "No Lyric lines were found in the ust file.", "Error", "OK");
            return;
        }

        if (!int.TryParse(dialog.Limit, NumberStyles.Integer, CultureInfo.InvariantCulture, out var limit))
        {
            limit = 0;
        }

        var entries = _currentSet.File.Entries;
        var targets = new bool[entries.Count];
        var targetCount = 0;
        foreach (var lyric in lyrics)
        {
            var duplicate = 0;
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                var match = string.Equals(entry.FileId, lyric, StringComparison.Ordinal);
                if (!match)
                {
                    match = AliasTools.MatchesLyric(lyric, entry.Alias);
                }

                if (!match)
                {
                    continue;
                }

                duplicate++;
                if (limit > 0 && limit < duplicate)
                {
                    break;
                }

                if (!targets[i])
                {
                    targets[i] = true;
                    targetCount++;
                }
            }
        }

        if (targetCount == 0)
        {
            await TkMessageBox.ShowAsync(this,
                "No parameter matches the ust file.  The list was not changed.", "Error", "OK");
            return;
        }

        PushUndo();
        if (dialog.Action == ReadUstAction.DeleteEntries)
        {
            var kept = new List<OtoEntry>();
            for (var i = 0; i < entries.Count; i++)
            {
                if (targets[i])
                {
                    kept.Add(entries[i]);
                }
            }

            _currentSet.File.Entries.Clear();
            _currentSet.File.Entries.AddRange(kept);
        }
        else
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (!targets[i])
                {
                    continue;
                }

                var entry = entries[i];
                entry.Comment = string.IsNullOrEmpty(entry.Comment)
                    ? dialog.Comment
                    : $"{entry.Comment} {dialog.Comment}";
            }
        }

        _suppressSelection = true;
        ParamTable.Entries = _currentSet.File.Entries;
        _suppressSelection = false;
        var index = Math.Clamp(ParamTable.SelectedRow, 0, Math.Max(_currentSet.File.Entries.Count - 1, 0));
        if (_currentSet.File.Entries.Count > 0)
        {
            ParamTable.SelectedRow = index;
            LoadEntry(_currentSet.File.Entries[index], index);
        }

        ParamTable.Refresh();
        SetDirty(true);
        SetStatus(T("ust: matched {0} entries ({1})", targetCount, Path.GetFileName(path)));
    }

    private async void MergeOto()
    {
        if (_currentSet is null)
        {
            return;
        }

        // 旧版 mergeParamFile 的“参数已修改”确认被注释掉（proc-setParam.tcl:6639-6643）；
        // 合并在内存中进行且可 Ctrl+Z 撤销，因此这里也不弹 ConfirmDiscardEdits。
        var file = await MergeParamFileDialog.PickFileAsync(this, _currentSet.File.SourcePath);
        if (string.IsNullOrEmpty(file) || !File.Exists(file))
        {
            return;
        }

        try
        {
            var detection = EncodingDetector.DetectFile(file);
            // 旧版 mergeParamFile 只读参数，不读注释（proc-setParam.tcl:6684-6735 只取
            // fname/A/S/C/E/P/O 七列）；注释列必须保持当前库的原值。
            var other = OtoFile.Load(file, detection.Encoding, loadComments: false);
            PushUndo();
            var added = 0;
            var overwritten = 0;
            var missingWav = 0;
            var entries = _currentSet.File.Entries;
            foreach (var entry in other.Entries)
            {
                // 旧版以 fid + alias 精确匹配（proc-setParam.tcl:6689-6695）。
                var target = entries.FirstOrDefault(e =>
                    string.Equals(e.FileId, entry.FileId, StringComparison.Ordinal) &&
                    string.Equals(e.Alias, entry.Alias, StringComparison.Ordinal));
                if (target is not null)
                {
                    // 旧版把空栏参数当 0（:6697-6702），只覆盖 S/C/E/P/O（:6705-6709），
                    // 不动别名、文件名与注释。
                    target.S = entry.S.IsEmpty ? OtoValue.Zero : entry.S;
                    target.O = entry.O.IsEmpty ? OtoValue.Zero : entry.O;
                    target.P = entry.P.IsEmpty ? OtoValue.Zero : entry.P;
                    target.C = entry.C.IsEmpty ? OtoValue.Zero : entry.C;
                    target.E = entry.E.IsEmpty ? OtoValue.Zero : entry.E;
                    overwritten++;
                    continue;
                }

                // 旧版丢弃 wav 不存在的条目（proc-setParam.tcl:6755-6759）。
                if (!File.Exists(Path.Combine(_currentSet.Directory, entry.FileName)))
                {
                    missingWav++;
                    continue;
                }

                // 旧版按 fid 分组插入到该 fid 行块之后（:6762-6766）：
                // 找到第一处“前一行还是本 fid、这一行已不是”的位置插在其前；
                // 该 fid 不存在（或整段都在表尾）时 ins 停在 paramUsize，即追加到表尾。
                var insertAt = entries.Count;
                for (var i = 1; i < entries.Count; i++)
                {
                    if (string.Equals(entries[i - 1].FileId, entry.FileId, StringComparison.Ordinal) &&
                        !string.Equals(entries[i].FileId, entry.FileId, StringComparison.Ordinal))
                    {
                        insertAt = i;
                        break;
                    }
                }

                var copy = Clone(entry);
                copy.Comment = string.Empty;
                entries.Insert(insertAt, copy);
                added++;
            }

            _suppressSelection = true;
            ParamTable.Entries = _currentSet.File.Entries;
            _suppressSelection = false;
            ParamTable.Refresh();
            if (_currentEntry is not null)
            {
                Canvas.SetEntry(_currentEntry);
                Canvas.RefreshEntry();
            }

            SetDirty(true);
            SetStatus(T("merged {0} entries: {1}", added + overwritten, file));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            await MergeParamFileDialog.ShowFileIoErrorAsync(this, file);
            SetStatus(ex.Message);
        }
    }

    private async void GenerateVoiceList()
    {
        if (_currentSet is null)
        {
            return;
        }

        if (!Directory.Exists(_currentSet.Directory))
        {
            SetStatus(T("recording folder not found: {0}", _currentSet.Directory));
            return;
        }

        var ids = Directory.GetFiles(_currentSet.Directory, "*.wav", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileNameWithoutExtension)
            .Where(name => !string.IsNullOrEmpty(name))
            .Select(name => name!)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        await SaveVoiceListLines(ids);
    }

    private async void SaveVoiceList()
    {
        if (_currentSet is null)
        {
            return;
        }

        var ids = _currentSet.File.Entries
            .Select(entry => Morae.FileId(entry.FileName))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        await SaveVoiceListLines(ids);
    }

    private async Task SaveVoiceListLines(IReadOnlyList<string> ids)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = T("Save Voice List"),
            SuggestedFileName = "reclist.txt",
            DefaultExtension = "txt",
            FileTypeChoices = [new FilePickerFileType(T("Text")) { Patterns = ["*.txt"] }],
        });
        if (file?.TryGetLocalPath() is not { } path)
        {
            return;
        }

        await File.WriteAllLinesAsync(path, ids);
        SetStatus(T("voice list saved: {0}", path));
    }

    private async void LoadVoiceList()
    {
        if (_currentSet is null)
        {
            return;
        }

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = T("Load Voice List"),
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType(T("Text")) { Patterns = ["*.txt"] },
                new FilePickerFileType(T("All Files")) { Patterns = ["*"] },
            ],
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path || !File.Exists(path))
        {
            return;
        }

        var order = new List<string>();
        foreach (var line in await File.ReadAllLinesAsync(path))
        {
            var token = line.Trim();
            if (token.Length > 0 && !order.Contains(token, StringComparer.Ordinal))
            {
                order.Add(token);
            }
        }

        if (order.Count == 0)
        {
            return;
        }

        PushUndo();
        var entries = _currentSet.File.Entries;
        var sorted = new List<OtoEntry>();
        foreach (var id in order)
        {
            sorted.AddRange(entries.Where(entry =>
                string.Equals(Morae.FileId(entry.FileName), id, StringComparison.Ordinal)));
        }

        foreach (var entry in entries)
        {
            if (!sorted.Contains(entry))
            {
                sorted.Add(entry);
            }
        }

        entries.Clear();
        entries.AddRange(sorted);
        _suppressSelection = true;
        ParamTable.Entries = entries;
        _suppressSelection = false;
        ParamTable.Refresh();
        SetDirty(true);
        SetStatus(T("voice list loaded: {0}", path));
    }

    private void SortEntries(bool byKana)
    {
        if (_currentSet is null)
        {
            return;
        }

        PushUndo();
        // 旧版 sortByVowel：以别名第 2 段（假名部分）+ 第 1 段 + 末尾序号为键；
        // 别名空时退回 FileId。Tcl 的 string compare 等价于 ordinal 比较。
        var sorted = byKana
            ? _currentSet.File.Entries
                .OrderBy(KanaSortKey, StringComparer.Ordinal)
                .ThenBy(e => e.FileName, StringComparer.OrdinalIgnoreCase)
                .ToList()
            : _currentSet.File.Entries.OrderBy(e => e.FileName, StringComparer.OrdinalIgnoreCase).ToList();
        _currentSet.File.Entries.Clear();
        _currentSet.File.Entries.AddRange(sorted);
        _suppressSelection = true;
        ParamTable.Entries = _currentSet.File.Entries;
        _suppressSelection = false;
        ParamTable.Refresh();
        if (_currentEntry is { } selected)
        {
            var index = _currentSet.File.Entries.IndexOf(selected);
            if (index >= 0)
            {
                ParamTable.SelectedRow = index;
                LoadEntry(selected, index);
            }
        }

        SetDirty(true);
        SetStatus(byKana ? T("sorted by KANA") : T("sorted by wav file name"));
    }

    /// <summary>旧版 sortByVowel 的排序键（别名 "前 后" → "后" + "前" + 末尾数字）。</summary>
    private static string KanaSortKey(OtoEntry entry)
    {
        var key = string.IsNullOrEmpty(entry.Alias) ? entry.FileId : entry.Alias;
        var space = key.IndexOf(' ');
        var pre = space >= 0 ? key[..space] : string.Empty;
        var now = space >= 0 ? key[(space + 1)..] : key;
        var split = 0;
        while (split < now.Length && !char.IsAsciiDigit(now[split]))
        {
            split++;
        }

        // Tcl regexp ^([^0-9]+)(.*)$ 不匹配以数字开头的字符串：此时 now 原样保留。
        return split == 0
            ? pre + now
            : string.Concat(now.AsSpan(0, split), pre, now.AsSpan(split));
    }

    private async void RemoveDcAll()
    {
        if (_currentSet?.Directory is not { } dir || !Directory.Exists(dir))
        {
            return;
        }

        var confirmed = await TkMessageBox.ShowAsync(this,
            "DC offsets of all wav files in the recording folder are removed.  OK?",
            "Confirmed", "YesNo");
        if (!confirmed)
        {
            return;
        }

        await ProcessWavFiles(dir, "Removing DC offset", wav =>
        {
            AudioTools.RemoveDc(wav);
            return wav;
        });
    }

    private async void ConvertMonoAll()
    {
        if (_currentSet?.Directory is not { } dir || !Directory.Exists(dir))
        {
            return;
        }

        var confirmed = await TkMessageBox.ShowAsync(this,
            "All stereo wav files in the recording folder are converted to monaural.  OK?",
            "Confirmed", "YesNo");
        if (!confirmed)
        {
            return;
        }

        await ProcessWavFiles(dir, "Converting to monaural", wav => AudioTools.ConvertToMono(wav));
    }

    private async Task ProcessWavFiles(string dir, string title, Func<WavData, WavData> transform)
    {
        var files = Directory.GetFiles(dir, "*.wav", SearchOption.TopDirectoryOnly);
        if (files.Length == 0)
        {
            SetStatus(T("no wav files"));
            return;
        }

        var progress = ProgressWindow.Show(this, title);
        var errors = new List<string>();
        for (var i = 0; i < files.Length; i++)
        {
            var path = files[i];
            try
            {
                await Task.Run(() =>
                {
                    var wav = WavDecoder.Read(path);
                    var result = transform(wav);
                    var temp = path + ".setparam-tmp";
                    WavWriter.Write(result, temp);
                    File.Move(temp, path, true);
                });
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                errors.Add($"{Path.GetFileName(path)}: {ex.Message}");
            }

            ProgressWindow.Update(100.0 * i / files.Length, title);
        }

        ProgressWindow.Hide();

        if (Canvas.WavPath is { } current && File.Exists(current))
        {
            Canvas.LoadWav(current);
            Canvas.SetEntry(_currentEntry);
            Canvas.RefreshEntry();
        }

        SetStatus(errors.Count == 0
            ? T("{0}: {1} files", T(title), files.Length)
            : T("{0}: {1} ok, {2} failed", T(title), files.Length - errors.Count, errors.Count));
        if (errors.Count > 0)
        {
            await TkMessageBox.ShowAsync(this, string.Join('\n', errors.Take(10)), "Error", "OK");
        }
    }

    private async void AliasComplement()
    {
        if (_currentSet is null)
        {
            return;
        }

        var aliases = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in _currentSet.File.Entries)
        {
            if (!string.IsNullOrEmpty(entry.Alias) && entry.Alias.Contains(' '))
            {
                aliases.Add(entry.Alias);
            }
        }

        var addExternal = await TkMessageBox.ShowAsync(this,
            "Do you also use aliases from another oto.ini?", "Confirmed", "YesNo");
        if (addExternal)
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = T("Select the oto.ini to use together"),
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType(T("UTAU param file (*.ini)")) { Patterns = ["*.ini"] }],
            });
            if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            {
                try
                {
                    var detection = EncodingDetector.DetectFile(path);
                    var other = OtoFile.Load(path, detection.Encoding);
                    foreach (var entry in other.Entries)
                    {
                        if (!string.IsNullOrEmpty(entry.Alias))
                        {
                            aliases.Add(entry.Alias);
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    await TkMessageBox.ShowAsync(this, ex.Message, "File I/O Error", "OK");
                    return;
                }
            }
        }

        PushUndo();
        var entries = _currentSet.File.Entries;
        string[] vowels = ["a", "i", "u", "e", "o", "n", "-"];
        var added = 0;
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry.FileId.StartsWith('_'))
            {
                continue;
            }

            foreach (var previous in vowels)
            {
                var alias = $"{previous} {entry.FileId}";
                if (!aliases.Add(alias))
                {
                    continue;
                }

                var copy = Clone(entry);
                copy.Alias = alias;
                entries.Insert(i + 1, copy);
                i++;
                added++;
            }
        }

        if (added == 0)
        {
            _undo.RemoveAt(_undo.Count - 1);
            UpdateUndoMenu();
            await TkMessageBox.ShowAsync(this, "Finished. (num=0)", "Alias Complement", "OK");
            return;
        }

        _suppressSelection = true;
        ParamTable.Entries = entries;
        _suppressSelection = false;
        ParamTable.Refresh();
        SetDirty(true);
        await TkMessageBox.ShowAsync(this, T("Finished. (num={0})", added), "Alias Complement", "OK");
    }

    private async void WoComplement()
    {
        if (_currentSet is null)
        {
            return;
        }

        PushUndo();
        var added = 0;
        added += ComplementOne("お", "を");
        added += ComplementOne("じ", "ぢ");
        added += ComplementOne("ず", "づ");

        if (added == 0)
        {
            _undo.RemoveAt(_undo.Count - 1);
            UpdateUndoMenu();
            await TkMessageBox.ShowAsync(this, "Finished. (num=0)", "Substitute wo", "OK");
            return;
        }

        _suppressSelection = true;
        ParamTable.Entries = _currentSet.File.Entries;
        _suppressSelection = false;
        ParamTable.Refresh();
        SetDirty(true);
        await TkMessageBox.ShowAsync(this, T("Finished. (num={0})", added), "Substitute wo", "OK");
    }

    private int ComplementOne(string src, string dst)
    {
        if (_currentSet is null)
        {
            return 0;
        }

        var entries = _currentSet.File.Entries;
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            if (entry.Alias.Length >= 3 && entry.Alias[1] == ' ' && entry.Alias[2] == dst[0])
            {
                known.Add(entry.Alias);
            }
            else if (entry.FileId.StartsWith(dst, StringComparison.Ordinal) ||
                     entry.FileName.StartsWith(dst, StringComparison.Ordinal))
            {
                known.Add(entry.FileId);
            }
        }

        var added = 0;
        for (var i = entries.Count - 1; i >= 0; i--)
        {
            var entry = entries[i];
            if (!string.IsNullOrEmpty(entry.Alias) && entry.Alias.Contains(src, StringComparison.Ordinal))
            {
                var alias = ReplaceFirst(entry.Alias, src, dst);
                if (known.Add(alias))
                {
                    var copy = Clone(entry);
                    copy.Alias = alias;
                    entries.Insert(i + 1, copy);
                    added++;
                }
            }

            if (entry.FileId.StartsWith(src, StringComparison.Ordinal))
            {
                var alias = dst + entry.FileId[src.Length..];
                if (known.Add(alias))
                {
                    var copy = Clone(entry);
                    copy.Alias = alias;
                    entries.Insert(i + 1, copy);
                    added++;
                }
            }
        }

        return added;
    }

    private static string ReplaceFirst(string text, string search, string replacement)
    {
        var index = text.IndexOf(search, StringComparison.Ordinal);
        return index < 0 ? text : string.Concat(text.AsSpan(0, index), replacement, text.AsSpan(index + search.Length));
    }

    private async void AddUnderScore(bool whole)
    {
        if (_currentSet?.Directory is not { } dir || !Directory.Exists(dir))
        {
            return;
        }

        var message = whole
            ? "An underscore is added to the head of all wav and frq files.  OK?"
            : "An underscore is added to the head of all wav files.  OK?";
        if (!await TkMessageBox.ShowAsync(this, message, "Confirmed", "YesNo"))
        {
            return;
        }

        var files = new List<string>();
        foreach (var wav in Directory.GetFiles(dir, "?*.wav", SearchOption.TopDirectoryOnly))
        {
            var root = Path.Combine(dir, Path.GetFileNameWithoutExtension(wav));
            if (whole)
            {
                files.AddRange(Directory.GetFiles(dir, Path.GetFileName(root) + ".*"));
                files.AddRange(Directory.GetFiles(dir, Path.GetFileName(root) + "_wav.*"));
            }
            else
            {
                files.Add(wav);
            }
        }

        var wasDirty = _dirty;
        // 旧版 addUnderScore 在改名成功后 clearUndo（proc-setParam.tcl:1483）：
        // 磁盘文件名已经变了，不能再撤销回“表内旧名 + 磁盘新名”的不一致状态。
        var renamed = 0;
        var failures = new List<string>();
        var mapping = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in files.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(path);
            if (name.StartsWith('_'))
            {
                continue;
            }

            try
            {
                var newName = "_" + name;
                File.Move(path, Path.Combine(dir, newName));
                mapping[name] = newName;
                renamed++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 既に _name が存在する場合などは旧版同様にスキップし、FileName は書き換えない。
                failures.Add($"{name}: {ex.Message}");
            }
        }

        if (renamed == 0)
        {
            SetDirty(wasDirty);
            var emptyMessage = failures.Count == 0
                ? T("Finished. (num=0)")
                : T("Finished. (num=0)\n{0}", string.Join('\n', failures.Take(10)));
            await TkMessageBox.ShowAsync(this, emptyMessage, "Insert '_'", "OK");
            return;
        }

        foreach (var entry in _currentSet.File.Entries)
        {
            if (mapping.TryGetValue(entry.FileName, out var newName))
            {
                entry.FileName = newName;
            }
        }

        // 旧版 clearUndo：改名不可撤销（失败行仍保留原名，见上面的 failures 分支）。
        _undo.Clear();
        _redo.Clear();
        UpdateUndoMenu();
        ParamTable.Refresh();
        if (Canvas.WavPath is { } current)
        {
            var renamedPath = mapping.TryGetValue(Path.GetFileName(current), out var mapped)
                ? Path.Combine(dir, mapped)
                : current;
            if (File.Exists(renamedPath))
            {
                Canvas.LoadWav(renamedPath);
                Canvas.SetEntry(_currentEntry);
                Canvas.RefreshEntry();
            }
        }

        SetDirty(true);
        var messageText = T("Finished. (num={0})", renamed);
        if (failures.Count > 0)
        {
            messageText += "\n" + T("failed: {0}", string.Join(", ", failures.Take(10)));
        }

        await TkMessageBox.ShowAsync(this, messageText, "Insert '_'", "OK");
    }

    private void OpenExternal(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true,
            });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException
                                       or IOException or UnauthorizedAccessException)
        {
            SetStatus(T("failed to open: {0}", ex.Message));
        }
    }

    private void ZoomFactor(double factor)
    {
        if (Canvas.Wav is not { } wav)
        {
            return;
        }

        var width = Math.Max(Canvas.Bounds.Width - ParamCanvas.YAxisWidth - 1, 1);
        var pps = width / Math.Max(wav.DurationSeconds / factor, 1e-6);
        // 旧版最大 48000 px/秒；Canvas.ZoomTo 自己还会再夹一次。
        Canvas.ZoomTo(Math.Min(pps, 48000));
    }

    private void ZoomMaximum()
    {
        if (Canvas.Wav is null)
        {
            return;
        }

        Canvas.ZoomTo(48000, _canvasPointerSeconds);
    }

    private void ZoomAtPointer(double factor)
    {
        if (Canvas.Wav is null)
        {
            return;
        }

        // 旧版 F11/F12：1.5 倍缩放，锚点是鼠标所在时间。
        Canvas.ZoomTo(Canvas.PixelsPerSecond * factor, _canvasPointerSeconds);
    }

    private async void ShowVersion()
    {
        // 显示 "后端版本 + 本构建版本 + 构建时间"，避免分不清跑的是哪一份 exe。
        var asm = typeof(MainWindow).Assembly;
        var version = asm.GetName().Version?.ToString(3) ?? "?";
        var info = System.Reflection.CustomAttributeExtensions
            .GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(asm)
            ?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info) && info != version)
        {
            version = $"{version} ({info})";
        }

        var built = string.Empty;
        try
        {
            // 单文件发布时 Assembly.Location 为空，用进程路径；两者都拿不到就不显示时间。
            var location = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(location) && File.Exists(location))
            {
                built = File.GetLastWriteTime(location).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            built = string.Empty;
        }

        var text = $"setParam version 4.0-b170506\n" +
                   $"C# / Avalonia build {version}" +
                   (built.Length == 0 ? string.Empty : $"\nbuilt: {built}");
        await TkMessageBox.ShowAsync(this, text, "Version", "OK");
    }

    private async void ShowLibAnUnavailable()
    {
        await TkMessageBox.ShowAsync(this,
            "The external tool 'lib-an' (utau_lib_analyze) is not installed.\n" +
            "Install it under plugins/, or use CV (Isolated Utterances) (1).",
            "Warning", "OK");
    }

    private void SetStatus(string text)
    {
        _statusText = text;
        RefreshStatusBar();
    }

    /// <summary>行号（左）与操作提示（右）共用一个 TextBlock，避免互相覆盖。</summary>
    private void RefreshStatusBar()
    {
        MessageLabel.Text = _rowText.Length == 0
            ? _statusText
            : _statusText.Length == 0 ? _rowText : $"{_rowText}    {_statusText}";
    }

    private void SetDirty(bool dirty)
    {
        _dirty = dirty;
        // 标题用本构建的版本号（旧版是 4.0-b170506）；Help -> Version 里仍保留后端版本对照。
        var version = BuildVersionText();
        Title = _currentSet?.File.SourcePath is { } path
            ? $"setParam {version} - {path}{(dirty ? " *" : string.Empty)}"
            : $"setParam {version}{(dirty ? " *" : string.Empty)}";
    }

    private static string BuildVersionText()
        => typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "?";

    private enum UnsavedAction
    {
        Save,
        SaveAs,
        Discard,
        Cancel,
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        // 旧版 Exit（proc-setParam.tcl:8720-8724）在退出时无条件保存 ini/初始化文件：
        // 面板显隐、高度、setS/setP、BPM、alpha 等必须落盘，与是否有未保存的 oto 修改无关。
        _settings ??= SettingsStore.Load();
        _settings.View ??= new ViewStateSettings();
        CaptureViewState();
        SettingsStore.TrySave(_settings);

        // 界面状态单独落盘（窗口尺寸/分栏/列宽/面板）；即使 settings.json 保存失败也独立保留。
        FlushUiState();

        if (_forceClose || !_dirty ||
            e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown)
        {
            // 旧版 Exit（proc-setParam.tcl:8721）退出时 stopAutoBackup 删除备份文件。
            StopAutoBackup();
            base.OnClosing(e);
            return;
        }

        // dirty 时先取消关闭，异步确认后再真正 Close，避免在 Closing 里同步等待对话框。
        e.Cancel = true;
        if (_closePromptRunning)
        {
            return;
        }

        _closePromptRunning = true;
        Dispatcher.UIThread.Post(() => _ = ConfirmExitAsync(), DispatcherPriority.Normal);
    }

    private async Task ConfirmExitAsync()
    {
        try
        {
            var action = await AskUnsavedChangesAsync(
                T("The current voice configuration has unsaved changes. Save before exiting?"),
                allowSaveAs: true);
            switch (action)
            {
                case UnsavedAction.Cancel:
                    return;
                case UnsavedAction.Save when !SaveCurrentSet():
                    return;
                case UnsavedAction.SaveAs when !await SaveCurrentSetAs():
                    return;
            }

            _forceClose = true;
            Close();
        }
        finally
        {
            _closePromptRunning = false;
        }
    }

    /// <summary>当前 set 有未保存修改时询问；Save 成功或明确放弃才返回 true。</summary>
    private async Task<bool> ConfirmDiscardEdits()
    {
        if (!_dirty)
        {
            return true;
        }

        var action = await AskUnsavedChangesAsync(
            T("The current voice configuration has unsaved changes. Save before continuing?"));
        return action switch
        {
            UnsavedAction.Save => SaveCurrentSet(),
            UnsavedAction.Discard => true,
            _ => false,
        };
    }

    private async Task<UnsavedAction> AskUnsavedChangesAsync(string message, bool allowSaveAs = false)
    {
        var dialog = new Window
        {
            Title = T("Confirmed"),
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF0)),
            FontFamily = new FontFamily("Tahoma"),
            FontSize = 12,
        };

        var root = new Grid
        {
            Margin = new Thickness(16, 16, 16, 12),
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
            },
        };
        root.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 520,
        });

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 16, 0, 0),
        };
        Grid.SetRow(panel, 1);
        root.Children.Add(panel);

        var result = UnsavedAction.Cancel;
        void AddButton(string text, UnsavedAction action)
        {
            var button = new Button { Content = text, MinWidth = 72 };
            button.Click += (_, _) =>
            {
                result = action;
                dialog.Close();
            };
            panel.Children.Add(button);
        }

        // TkMessageBox 只支持 1/2 个按钮，这里自绘模态窗；退出时按旧版加“另存为”。
        AddButton(T("Save"), UnsavedAction.Save);
        if (allowSaveAs)
        {
            AddButton(T("Save Voice Configurations as"), UnsavedAction.SaveAs);
        }

        AddButton(T("Don't Save"), UnsavedAction.Discard);
        AddButton(T("Cancel"), UnsavedAction.Cancel);

        dialog.Content = root;
        LocalizationService.Apply(dialog);
        await dialog.ShowDialog(this);
        return result;
    }

    private void TogglePlay()
    {
        // 其它播放入口一旦触发，正在进行的 F8 多行序列就必须停手，不能再抢回音频设备。
        _uttPlaybackVersion++;
        _uttSequenceActive = false;
        var path = Canvas.WavPath;
        AudioPlayback.Toggle(path, Canvas.Wav?.DurationSeconds ?? 0);
        SetStatus(AudioPlayback.IsPlaying ? T("playing...") : T("stopped"));
    }

    /// <summary>
    /// 播放自然结束（旧版 snd play -command 回调）：状态栏复位成“stopped”。
    /// AudioPlayback 在后台线程触发，这里切回 UI 线程。
    /// </summary>
    private void OnPlaybackEnded()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!AudioPlayback.IsPlaying)
            {
                SetStatus(T("stopped"));
            }
        });
    }

    private void PlayRange()
    {
        if (Canvas.Wav is not { } wav || Canvas.GetPlayRange() is not { } range)
        {
            return;
        }

        _uttPlaybackVersion++;
        _uttSequenceActive = false;
        AudioPlayback.PlayRange(wav, range.StartFrame, range.EndFrame);
        SetStatus(T("playing S-E..."));
    }

    private async void PlaySyn()
    {
        if (AudioPlayback.IsPlaying)
        {
            _uttPlaybackVersion++;
            _uttSequenceActive = false;
            AudioPlayback.Stop();
            SetStatus(T("stopped"));
            return;
        }

        _uttPlaybackVersion++;
        _uttSequenceActive = false;
        if (_currentSet is null || Canvas.GetParamTimes() is not { } times)
        {
            return;
        }

        // 用户可能没打开过“合成测试设置”就直接按 F10，这里补一次持久化回填。
        EnsureSynTestSettingsLoaded();
        if (string.IsNullOrWhiteSpace(_synEngine) || !File.Exists(_synEngine))
        {
            _ = TkMessageBox.ShowAsync(this, T("Synthesis engine is not configured."), T("Warning"));
            return;
        }

        var entry = _currentEntry;
        if (entry is null)
        {
            return;
        }

        var tone = string.IsNullOrWhiteSpace(_synTone) ? "C" : _synTone;
        var octave = Math.Clamp(_synOctave, 2, 5);
        // 旧版 globalVar.tcl 的默认值；设置框里被清空/写成非法数字时不能把空串喂给引擎。
        var cspeed = SynNumber(_synCSpeed, "100");
        var length = SynNumber(_synLength, "1000");
        var volume = SynNumber(_synVolume, "100");
        var mod = SynNumber(_synMod, "0");

        var input = Path.Combine(_currentSet.Directory, entry.FileName);
        if (!File.Exists(input))
        {
            SetStatus(T("wav file not found: {0}", entry.FileName));
            return;
        }

        var output = Path.Combine(Path.GetTempPath(), $"setParam-syn-{Guid.NewGuid():N}.wav");
        var start = new System.Diagnostics.ProcessStartInfo(_synEngine)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            // resampler 会在"当前目录"读写 <wav>.frq 缓存；cwd 不是声库目录时它直接崩溃
            // （实测 0xC0000005）。UTAU 也是以声库目录为 cwd 调用引擎的。
            WorkingDirectory = _currentSet.Directory,
        };
        foreach (var arg in new[]
                 {
                     input,
                     output,
                     $"{tone}{octave}",
                     cspeed,
                     _synFlag,
                     // 旧版 playSyn 直接传 paramU 的毫秒值，不能除以 1000 变成秒。
                     entry.S.Value.ToString("0.###", CultureInfo.InvariantCulture),
                     length,
                     entry.C.Value.ToString("0.###", CultureInfo.InvariantCulture),
                     entry.E.Value.ToString("0.###", CultureInfo.InvariantCulture),
                     volume,
                     mod,
                 })
        {
            start.ArgumentList.Add(arg);
        }

        try
        {
            using var process = System.Diagnostics.Process.Start(start);
            if (process is null)
            {
                TryDeleteFile(output);
                SetStatus(T("synthesis failed."));
                return;
            }

            // RedirectStandardOutput/Error 后必须同时读走管道，否则引擎输出一多就会死锁。
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();
            var timedOut = false;
            using (var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(120)))
            {
                try
                {
                    await process.WaitForExitAsync(cancellation.Token);
                }
                catch (OperationCanceledException)
                {
                    timedOut = true;
                    try
                    {
                        process.Kill(entireProcessTree: true);
                    }
                    catch (Exception ex) when (ex is InvalidOperationException
                                                   or System.ComponentModel.Win32Exception or NotSupportedException)
                    {
                        SetStatus(T("synthesis timeout; failed to stop the engine: {0}", ex.Message));
                    }

                    try
                    {
                        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
                    }
                    catch (Exception ex) when (ex is TimeoutException or InvalidOperationException)
                    {
                        // 进程已退出或已无法等待，下面按 HasExited 判断。
                    }
                }
            }

            var stdout = string.Empty;
            var stderr = string.Empty;
            try
            {
                await Task.WhenAll(stdoutTask, stderrTask).WaitAsync(TimeSpan.FromSeconds(5));
                stdout = await stdoutTask;
                stderr = await stderrTask;
            }
            catch (TimeoutException)
            {
                // 引擎被杀但没有及时关闭输出管道：不再等待，避免 UI 线程卡死。
            }

            var exitCode = process.HasExited ? process.ExitCode : -1;
            if (timedOut || exitCode != 0 || !File.Exists(output))
            {
                TryDeleteFile(output);
                var detail = OneLine(stderr);
                if (detail.Length == 0)
                {
                    detail = OneLine(stdout);
                }

                if (detail.Length > 200)
                {
                    detail = detail[..200];
                }

                if (timedOut)
                {
                    SetStatus(detail.Length > 0
                        ? T("synthesis timed out: {0}", detail)
                        : T("synthesis timed out."));
                }
                else if (detail.Length > 0)
                {
                    SetStatus(T("synthesis failed: {0}", detail));
                }
                else
                {
                    SetStatus(T("synthesis failed (exit code {0}).", exitCode));
                }

                return;
            }

            AudioPlayback.Play(WavDecoder.Read(output));
            SetStatus(TryDeleteFile(output)
                ? T("playing synthesized voice...")
                : T("playing synthesized voice... (temporary file could not be deleted)"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            TryDeleteFile(output);
            SetStatus(T("synthesis failed: {0}", ex.Message));
        }
    }

    private static string OneLine(string text)
        => text.Replace('\r', ' ').Replace('\n', ' ').Trim();

    /// <summary>resampler 的数值参数：空串 / 非数字 / NaN / ∞ 一律换成旧版默认值。</summary>
    private static string SynNumber(string? text, string fallback)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
           && double.IsFinite(value)
            ? text!
            : fallback;

    private static bool TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private async void PlayUttTiming()
    {
        // 旧版 F8 是“播放/停止”切换：多行序列播放中再按一次应该停止，而不是叠一层。
        if (_uttSequenceActive)
        {
            _uttSequenceActive = false;
            _uttPlaybackVersion++;
            AudioPlayback.Stop();
            SetStatus(T("stopped"));
            return;
        }

        if (Canvas.Wav is not { } wav || Canvas.GetParamTimes() is null)
        {
            return;
        }

        if (_currentSet is null)
        {
            return;
        }

        // 旧版 playUttTiming 按表格矩形选区逐行混音（最多 20 行）；UttTimingMixer.Build 只做
        // 单行混音（Core 不归本智能体改），所以多选时按行顺序依次生成并播放，不伪造合并结果。
        var rows = CollectUttTimingRows();
        if (rows.Count > 20)
        {
            rows.RemoveRange(20, rows.Count - 20);
            _ = TkMessageBox.ShowAsync(this, T("Up to 20 rows can be checked at once."), T("Warning"));
        }

        var set = _currentSet;
        // 序列播放期间用户可能换行，画布里的 wav 只对应“开始播放时”的这一行。
        var canvasRow = ParamTable.SelectedRow;
        var tempo = ParseDouble(_uttTempo, 100);
        var preCount = ParseInt(_uttPreCount);
        // 旧版 click 音取 guideBGM/click.wav；读不到时由 UttTimingMixer 退回合成短音。
        // 旧版 doUttTimingSettings 先 crop 0 (beatLength-1) 再拼接（proc-setParam.tcl:2896-2906）。
        var beatSeconds = tempo > 0 ? 60d / tempo : 0d;
        var clickSamples = string.IsNullOrWhiteSpace(_uttClickWav) || !File.Exists(_uttClickWav)
            ? null
            : UttTimingMixer.LoadClickSamples(_uttClickWav, wav.SampleRate, beatSeconds);
        var version = ++_uttPlaybackVersion;
        _uttSequenceActive = true;
        SetStatus(T("pre-utterance check playback..."));

        try
        {
            foreach (var row in rows)
            {
                if (version != _uttPlaybackVersion)
                {
                    return;
                }

                if (row < 0 || row >= set.File.Entries.Count)
                {
                    continue;
                }

                var entry = set.File.Entries[row];
                WavData source;
                if (row == canvasRow)
                {
                    // 当前行直接用画布已载入的 wav，避免重复读盘。
                    source = wav;
                }
                else
                {
                    var sourcePath = Path.Combine(set.Directory, entry.FileName);
                    if (!File.Exists(sourcePath))
                    {
                        continue;
                    }

                    try
                    {
                        source = WavDecoder.Read(sourcePath);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
                    {
                        continue;
                    }
                }

                var rowTimes = EntryParamTimes(entry, source.DurationSeconds);
                var mixed = UttTimingMixer.Build(source, rowTimes.S, rowTimes.E, rowTimes.P, preCount, tempo, _uttMix, 0, clickSamples, beatSeconds);
                if (version != _uttPlaybackVersion)
                {
                    return;
                }

                AudioPlayback.Play(mixed);
                await Task.Delay(TimeSpan.FromSeconds(mixed.DurationSeconds + 0.03));
            }
        }
        finally
        {
            // 只有“这一轮序列仍然是当前序列”时才清标记；被新一轮取代时由新一轮维护。
            if (version == _uttPlaybackVersion)
            {
                _uttSequenceActive = false;
            }
        }
    }

    /// <summary>选区覆盖的行（按顺序去重）；没有多选时就是当前行。</summary>
    private List<int> CollectUttTimingRows()
    {
        var rows = new List<int>();
        foreach (var (row, _) in ParamTable.GetSelectedCells())
        {
            if (rows.Count == 0 || rows[^1] != row)
            {
                rows.Add(row);
            }
        }

        if (rows.Count == 0)
        {
            rows.Add(ParamTable.SelectedRow);
        }

        return rows;
    }

    /// <summary>某一行 S/O/P/C/E 的绝对秒数（与 ParamCanvas.ReadValues 的换算一致）。</summary>
    private static (double S, double O, double P, double C, double E) EntryParamTimes(
        OtoEntry entry,
        double wavSeconds)
    {
        var s = entry.S.Value / 1000d;
        return (s,
            s + (entry.O.Value / 1000d),
            s + (entry.P.Value / 1000d),
            s + (entry.C.Value / 1000d),
            entry.E.Value >= 0 ? wavSeconds - (entry.E.Value / 1000d) : s + (entry.E.Value / -1000d));
    }

    private void PlayNamedRange(int mode)
    {
        if (Canvas.Wav is not { } wav || Canvas.GetParamTimes() is not { } times)
        {
            return;
        }

        // 旧版 v(setPlayRange,n,start/end) 的 0..6 编码：
        // 0=文件头, 1=S, 2=O, 3=P, 4=C, 5=E, 6=文件末尾。
        static double Point(string? code, (double S, double O, double P, double C, double E) times, double duration) => code switch
        {
            "0" => 0d,
            "1" => times.S,
            "2" => times.O,
            "3" => times.P,
            "4" => times.C,
            "5" => times.E,
            "6" => duration,
            _ => double.NaN,
        };

        var duration = wav.DurationSeconds;
        var startCode = _playRangeStart[mode - 1];
        var endCode = _playRangeEnd[mode - 1];
        var start = Point(startCode, times, duration);
        var end = Point(endCode, times, duration);
        if (double.IsNaN(start))
        {
            start = mode == 1 ? 0d : times.S;
        }

        if (double.IsNaN(end))
        {
            end = mode switch
            {
                1 => times.S,
                2 => times.O,
                3 => times.P,
                4 => times.C,
                5 => times.E,
                _ => times.E,
            };
        }

        var startFrame = Math.Clamp((int)Math.Round(start * wav.SampleRate), 0, Math.Max(wav.FrameCount - 1, 0));
        var endFrame = Math.Clamp((int)Math.Round(end * wav.SampleRate), startFrame + 1, wav.FrameCount);
        _uttPlaybackVersion++;
        _uttSequenceActive = false;
        AudioPlayback.PlayRange(wav, startFrame, endFrame);
        SetStatus(T("playing range {0}...", mode));
    }

    /// <summary>隧道阶段的按键处理：只截菜单栏会吞掉的键（当前只有 F10）。</summary>
    private void OnTunnelKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.F10 || e.KeyModifiers != KeyModifiers.None || e.Source is TextBox)
        {
            return;
        }

        PlaySyn();
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {        if (e.Source is TextBox)
        {
            base.OnKeyDown(e);
            return;
        }

        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);

        // 已经松开 Alt 后的下一次按键就退出联动，避免残留状态影响普通编辑。
        if (_altLinkKind is not null && !alt)
        {
            ClearAltLink();
        }

        // 旧版 KeyPressAltF（proc-setParam.tcl:10465-10484）：Alt+F1 立即 setParam S ... 1，
        // Alt+F3 立即 setParam P ... 0 1；联动只在 setS==0 / setP==0 时生效（:8438-8440/:8496）。
        if (alt && !ctrl && e.Key is Key.F1 or Key.F3)
        {
            if (_pressedParamKind is not null)
            {
                // 旧版 pressedKey != "" 时直接忽略（吃掉键盘自动重复）。
                e.Handled = true;
                return;
            }

            var altKind = e.Key == Key.F1 ? ParamKind.S : ParamKind.P;
            if (AltLinkEnabled(altKind))
            {
                StartAltLink(altKind);
            }
            else
            {
                ClearAltLink();
            }

            _pressedParamKind = altKind;
            SetParamAtPointer(altKind);
            e.Handled = true;
            return;
        }

        // F1–F5：把鼠标位置设置为当前行的 S/O/P/C/E（无 Ctrl/Alt/Shift 时）。
        // 旧版 KeyPressF（:10433-10449）：首次按下 pushUndo + 立即 setParam，之后 <Motion> 跟随；
        // 自动重复（同一 kind 的 KeyDown）不再压栈，KeyUp 只清状态。
        if (!ctrl && !alt && !shift)
        {
            ParamKind? kind = e.Key switch
            {
                Key.F1 => ParamKind.S,
                Key.F2 => ParamKind.O,
                Key.F3 => ParamKind.P,
                Key.F4 => ParamKind.C,
                Key.F5 => ParamKind.E,
                _ => null,
            };
            if (kind is { } target)
            {
                if (_pressedParamKind is not null)
                {
                    e.Handled = true;
                    return;
                }

                _pressedParamKind = target;
                SetParamAtPointer(target);
                e.Handled = true;
                return;
            }
        }

        if (ctrl)
        {
            // P0：旧版 Ctrl+Alt+D 是 Tcl console 显隐（setParam.tcl:581-589），C# 没有 console
            // 应当什么都不做；绝不能落到下面的 DeleteCurrentRow / 粘贴 / 插入分支。
            // Ctrl+Alt 下只放行 Ctrl+Alt+P（播放 S–E）与 Ctrl+Alt+@（autoAdjustRen2sel）。
            if (alt)
            {
                switch (e.Key)
                {
                    case Key.P:
                        PlayRange();
                        e.Handled = true;
                        return;
                    case Key.D2:
                    case Key.OemTilde:
                        // 旧版 Ctrl+Alt+@ = autoAdjustRen2sel（setParam.tcl:886）。
                        e.Handled = true;
                        AutoAdjustRen2Selection();
                        return;
                    default:
                        e.Handled = true;
                        return;
                }
            }

            switch (e.Key)
            {
                case Key.F1:
                    PlayNamedRange(1);
                    e.Handled = true;
                    return;
                case Key.F2:
                    PlayNamedRange(2);
                    e.Handled = true;
                    return;
                case Key.F3:
                    PlayNamedRange(3);
                    e.Handled = true;
                    return;
                case Key.F4:
                    PlayNamedRange(4);
                    e.Handled = true;
                    return;
                case Key.F5:
                    PlayNamedRange(5);
                    e.Handled = true;
                    return;
                case Key.F6:
                    MoveRow(1);
                    e.Handled = true;
                    return;
                case Key.F7:
                    MoveRow(-1);
                    e.Handled = true;
                    return;
                // 旧版 setParam.tcl:824/835/836/847/848/856：
                // Ctrl+J = bindDown、Ctrl+K/Ctrl+U = bindUp、
                // Ctrl+H/Ctrl+B = bindLeft、Ctrl+L = bindRight。
                // C# 参数表以单元格为单位，统一落到 SelectedRow/SelectedColumn。
                case Key.J:
                    MoveRow(1);
                    e.Handled = true;
                    return;
                case Key.K:
                case Key.U:
                    MoveRow(-1);
                    e.Handled = true;
                    return;
                case Key.H:
                case Key.B:
                    MoveColumn(-1);
                    e.Handled = true;
                    return;
                case Key.L:
                    MoveColumn(1);
                    e.Handled = true;
                    return;
                case Key.X:
                    // 旧版 Ctrl+x = copyCell + doChangeCell 0 ""（setParam.tcl:860）。
                    _ = CutCellText();
                    e.Handled = true;
                    return;
                case Key.C:
                    _ = CopyCellText(",");
                    e.Handled = true;
                    return;
                case Key.V:
                    _ = PasteCellText(",");
                    e.Handled = true;
                    return;
                case Key.I:
                    DuplicateCurrentRow();
                    e.Handled = true;
                    return;
                case Key.D:
                    DeleteCurrentRow();
                    e.Handled = true;
                    return;
                case Key.F:
                    OpenSearch();
                    e.Handled = true;
                    return;
                case Key.G:
                    DoSearch(_keyword, forward: !shift, _searchMatch == "sub");
                    e.Handled = true;
                    return;
                case Key.N:
                    DoSearch(_keyword, forward: !shift, _searchMatch == "sub");
                    e.Handled = true;
                    return;
                case Key.M:
                    OpenChangeCell();
                    e.Handled = true;
                    return;
                case Key.S when shift:
                    _ = SaveCurrentSetAs();
                    e.Handled = true;
                    return;
                case Key.S:
                    SaveCurrentSet();
                    e.Handled = true;
                    return;
                case Key.O:
                    _ = OpenOtoFile();
                    e.Handled = true;
                    return;
                case Key.Z when shift:
                case Key.Y:
                    Redo();
                    e.Handled = true;
                    return;
                case Key.Z:
                    Undo();
                    e.Handled = true;
                    return;
                case Key.Space:
                    PlayRange();
                    e.Handled = true;
                    return;
                case Key.P when alt:
                    PlayRange();
                    e.Handled = true;
                    return;
                case Key.P:
                    TogglePlay();
                    e.Handled = true;
                    return;
                case Key.OemPlus:
                case Key.Add:
                    Canvas.Zoom(true);
                    e.Handled = true;
                    return;
                case Key.OemMinus:
                case Key.Subtract:
                    Canvas.Zoom(false);
                    e.Handled = true;
                    return;
                case Key.D0:
                    Canvas.ZoomTo(0);
                    e.Handled = true;
                    return;
            }
        }

        if (shift && e.Key == Key.L)
        {
            Canvas.SetS = !Canvas.SetS;
            ParamTable.KeepOtherParamsAbsolute = Canvas.SetS;
            SyncSetSPChecks();
            e.Handled = true;
            return;
        }

        if (shift && e.Key == Key.P)
        {
            Canvas.SetP = !Canvas.SetP;
            SyncSetSPChecks();
            e.Handled = true;
            return;
        }

        // 旧版 Alt+Left/Alt+Right = bindCellLeft/bindCellRight（setParam.tcl:804/815）。
        if (alt && !ctrl && (e.Key == Key.Left || e.Key == Key.Right))
        {
            MoveColumn(e.Key == Key.Right ? 1 : -1);
            e.Handled = true;
            return;
        }

        // Alt+↑/↓：上一个 / 下一个 wav（复用 Alt+F6/F7 的 FileId 跳转）。
        if (alt && !ctrl && (e.Key == Key.Up || e.Key == Key.Down))
        {
            MoveToAdjacentFileId(e.Key == Key.Down ? 1 : -1);
            e.Handled = true;
            return;
        }

        // 无修饰的 c：重新载入当前 wav（保留横向缩放）。
        if (!ctrl && !alt && !shift && e.Key == Key.C)
        {
            ReloadCurrentWav();
            e.Handled = true;
            return;
        }

        // 旧版 Alt+F6 / Alt+F7：跳到一个 FileId 不同的行（同一音源内切换 wav）。
        if (alt && !ctrl && (e.Key == Key.F6 || e.Key == Key.F7))
        {
            MoveToAdjacentFileId(e.Key == Key.F6 ? 1 : -1);
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case Key.Down:
            case Key.NumPad2:
            case Key.J:
            case Key.S:
                if (!ctrl) { MoveRow(1); e.Handled = true; }
                return;
            case Key.Up:
            case Key.NumPad8:
            case Key.K:
            case Key.W:
                if (!ctrl) { MoveRow(-1); e.Handled = true; }
                return;
            case Key.Right:
            case Key.NumPad6:
            case Key.L:
            case Key.D:
                Canvas.ScrollBy(Canvas.ViewSeconds / 10);
                e.Handled = true;
                return;
            case Key.Left:
            case Key.NumPad4:
            case Key.A:
            case Key.H:
                Canvas.ScrollBy(-Canvas.ViewSeconds / 10);
                e.Handled = true;
                return;
            case Key.Q:
                Canvas.ScrollToStart();
                e.Handled = true;
                return;
            case Key.Space:
            case Key.NumPad5:
                TogglePlay();
                e.Handled = true;
                return;
            case Key.F11:
                ZoomAtPointer(1 / 1.5);
                e.Handled = true;
                return;
            case Key.F12:
                ZoomAtPointer(1.5);
                e.Handled = true;
                return;
            case Key.F8:
                PlayUttTiming();
                e.Handled = true;
                return;
            case Key.F9:
                CutBlank();
                e.Handled = true;
                return;
            case Key.F10:
                PlaySyn();
                e.Handled = true;
                return;
            case Key.F6:
                MoveRow(1);
                e.Handled = true;
                return;
            case Key.F7:
                MoveRow(-1);
                e.Handled = true;
                return;
        }

        base.OnKeyDown(e);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        // 旧版 KeyReleaseF（proc-setParam.tcl:10454-10460）：pushUndo agn 把整段拖动合并成
        // 一个撤销步并清 pressedKey。本实现的撤销是“按下时快照一次”，因此这里只需清状态。
        if (_pressedParamKind is not null && e.Key is Key.F1 or Key.F2 or Key.F3 or Key.F4 or Key.F5)
        {
            _pressedParamKind = null;
            ClearAltLink();
        }

        // 旧版“松开 Alt 即退出联动”；松开 F1/F3 但 Alt 仍按住时保持联动。
        if (_altLinkKind is not null && !e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            ClearAltLink();
        }

        base.OnKeyUp(e);
    }

    /// <summary>
    /// 旧版 <c>autoAdjustRen2sel</c>（proc-setParam.tcl:3711-3743，Ctrl+Alt+@）：
    /// 取当前选区的行，按 FileName 连续分组，逐组调用 MFCC 二次修正。
    /// </summary>
    private async void AutoAdjustRen2Selection()
    {
        if (_currentSet is null || _currentSet.File.Entries.Count == 0)
        {
            return;
        }

        // 旧版 getCurSelection() 的行按出现顺序去重（:3714-3720）。
        var rows = new List<int>();
        foreach (var (row, _) in ParamTable.GetSelectedCells())
        {
            if (rows.Count == 0 || rows[^1] != row)
            {
                rows.Add(row);
            }
        }

        if (rows.Count == 0)
        {
            SetStatus(T("MFCC auto correction: no rows selected"));
            return;
        }

        // 旧版按 paramU(r,0)（文件名）连续分组（:3727-3738）。
        var groups = new List<List<OtoEntry>>();
        foreach (var row in rows)
        {
            if (row < 0 || row >= _currentSet.File.Entries.Count)
            {
                continue;
            }

            var entry = _currentSet.File.Entries[row];
            if (groups.Count > 0 &&
                string.Equals(groups[^1][^1].FileName, entry.FileName, StringComparison.Ordinal))
            {
                groups[^1].Add(entry);
            }
            else
            {
                groups.Add([entry]);
            }
        }

        if (groups.Count == 0)
        {
            return;
        }

        var tool = Path.Combine(AppContext.BaseDirectory, "tools", "modifyPre.exe");
        if (!File.Exists(tool))
        {
            // 旧版 tools/modifyPre.exe 随包分发；缺失时明确提示，不能静默。
            SetStatus(T("MFCC tool not found: {0}", tool));
            await TkMessageBox.ShowAsync(this, T("MFCC tool not found: {0}", tool), T("Warning"));
            return;
        }

        // 设置取 GenParamWindow 持久化的 genParam(autoAdjustRen2Opt/Pattern)（genparam.json）；
        // 读不到时退回当前内存值/内置默认值。
        var state = GenParamStore.LoadOrNull();
        var options = state?.AutoAdjustRen2Opt;
        if (string.IsNullOrWhiteSpace(options))
        {
            options = _genRen2Opt;
        }

        if (string.IsNullOrWhiteSpace(options))
        {
            options = GenParamAutoAdjust2.DefaultOptions;
        }

        var pattern = state?.AutoAdjustRen2Pattern;
        if (string.IsNullOrWhiteSpace(pattern))
        {
            pattern = _genRen2Pattern;
        }

        var underScoreMode = state?.UnderScoreMode ?? _genUnderScoreMode;
        var directory = _currentSet.Directory;

        PushUndo();
        var applied = await Task.Run(() =>
        {
            var total = 0;
            foreach (var group in groups)
            {
                total += GenParamAutoAdjust2.Apply(group, directory, tool, options, pattern, underScoreMode);
            }

            return total;
        });

        ParamTable.Refresh();
        if (_currentEntry is not null)
        {
            Canvas.SetEntry(_currentEntry);
            Canvas.RefreshEntry();
        }

        SetDirty(true);
        SetStatus(T("MFCC auto correction: {0} rows", applied));
    }

    /// <summary>
    /// 旧版 bindCellLeft/bindCellRight（setParam.tcl:798-815）、bindLeft/bindRight
    /// （setParam.tcl:841-856 的 leftInCell/rightInCell 在单元格边界时换列）：
    /// C# 参数表按单元格选择，统一实现为移动当前列。
    /// </summary>
    private void MoveColumn(int delta)
    {
        if (_currentSet is null || _currentSet.File.Entries.Count == 0)
        {
            return;
        }

        ParamTable.SelectedColumn = ParamTable.SelectedColumn + delta;
        ParamTable.EnsureRowVisible(ParamTable.SelectedRow);
    }

    private void MoveRow(int delta)
    {
        if (_currentSet is null || _currentSet.File.Entries.Count == 0)
        {
            return;
        }

        ParamTable.SelectedRow = Math.Clamp(ParamTable.SelectedRow + delta, 0, _currentSet.File.Entries.Count - 1);
        ParamTable.EnsureRowVisible(ParamTable.SelectedRow);
        FocusAutoFocusParam();
    }

    /// <summary>
    /// 旧版 nextWav / prevWav（Alt+F6 / Alt+F7）：跳到相邻的、FileId 不同的行。
    /// 普通 F6/F7 仍然是 MoveRow(±1)，语义不变。
    /// </summary>
    private void MoveToAdjacentFileId(int direction)
    {
        if (_currentSet is null)
        {
            return;
        }

        var entries = _currentSet.File.Entries;
        if (entries.Count == 0)
        {
            return;
        }

        var index = Math.Clamp(ParamTable.SelectedRow, 0, entries.Count - 1);
        var fileId = entries[index].FileId;
        for (var i = index + direction; i >= 0 && i < entries.Count; i += direction)
        {
            if (string.Equals(entries[i].FileId, fileId, StringComparison.Ordinal))
            {
                continue;
            }

            ParamTable.SelectedRow = i;
            ParamTable.EnsureRowVisible(i);
            FocusAutoFocusParam();
            return;
        }
    }

    /// <summary>
    /// 旧版 jumpRec 的“自动聚焦”：换行后选中 v(autoFocus) 对应的参数列，
    /// 并把该参数的绝对时间滚到画布中央（依赖 Canvas.GetParamTimes，不新增 Canvas API）。
    /// v(autoFocus) == "none" 或没有波形时只保留列选择（旧版同样只在 sndLength &gt; 0 时滚动）。
    /// </summary>
    private void FocusAutoFocusParam()
    {
        var column = _autoFocus.ToLowerInvariant() switch
        {
            "s" => 1,
            "o" => 2,
            "p" => 3,
            "c" => 4,
            "e" => 5,
            _ => -1,
        };
        if (column <= 0)
        {
            return;
        }

        // 真正的拖选期间不要抢列/滚动：改列会改掉矩形选区，滚动也会打断拖拽。
        // 单击换行（含点行标题整行选择）时 IsDragSelecting 虽为 true，但指针没移动过，
        // 必须继续执行 AutoFocus，否则“切换行后聚焦到指定参数线”不生效（v1.1.13 回归）。
        if (ParamTable.IsSelectionDragging)
        {
            return;
        }

        var canSelectColumn =
            ParamTable.IsRowSelection ||
            (!ParamTable.IsTitleSelection && ParamTable.GetSelectedCells().Count <= 1);
        if (canSelectColumn)
        {
            ParamTable.SelectedColumn = column;
        }

        if (Canvas.Wav is not { } wav || Canvas.GetParamTimes() is not { } times)
        {
            return;
        }

        var seconds = column switch
        {
            1 => times.S,
            2 => times.O,
            3 => times.P,
            4 => times.C,
            5 => times.E,
            _ => double.NaN,
        };
        if (!double.IsFinite(seconds))
        {
            return;
        }

        var view = Canvas.ViewSeconds;
        var target = Math.Clamp(
            seconds - (view / 2),
            0,
            Math.Max(wav.DurationSeconds - view, 0));
        // 值没变时不要重复 RebuildBitmap（多选拖拽换行时每个格子都会走这里）。
        if (Math.Abs(Canvas.ScrollSeconds - target) > 1e-9)
        {
            Canvas.ScrollSeconds = target;
        }
    }
}






