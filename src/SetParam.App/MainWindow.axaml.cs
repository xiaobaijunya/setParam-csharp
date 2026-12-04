using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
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
    private readonly List<List<OtoEntry>> _undo = [];
    private readonly List<List<OtoEntry>> _redo = [];
    private bool _dirty;
    private bool _suppressSelection;
    private string _autoFocus = "P";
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
    private MenuItem? _recentFoldersMenu;
    private MenuItem? _recentParentsMenu;
    private MenuItem? _undoItem;
    private MenuItem? _redoItem;
    private readonly MenuItem _showWaveItem;
    private readonly MenuItem _showSpectrumItem;
    private readonly MenuItem _showPowerItem;
    private readonly MenuItem _showF0Item;

    public MainWindow()
    {
        InitializeComponent();
        LocalizationService.Apply(this);
        LocalizationService.LanguageChanged += OnLanguageChanged;

        _showWaveItem = CheckItem("Show Waveform", true, value =>
        {
            Canvas.ShowWave = value;
            Canvas.WaveHeight = value ? Math.Max(100, Canvas.WaveHeight) : 0;
            LayoutPanels();
            Canvas.InvalidateVisual();
        });
        _showSpectrumItem = CheckItem("Show Spectrum", false, value =>
        {
            Canvas.ShowSpectrum = value;
            Canvas.SpectrumHeight = value ? ParamCanvas.DefaultSpecHeight : 0;
            Canvas.RefreshAnalysis();
            LayoutPanels();
        });
        _showPowerItem = CheckItem("Show Power", false, value =>
        {
            Canvas.ShowPower = value;
            Canvas.PowerHeight = value ? ParamCanvas.DefaultPowHeight : 0;
            Canvas.RefreshAnalysis();
            LayoutPanels();
        });
        _showF0Item = CheckItem("Show F0", false, value =>
        {
            Canvas.ShowF0 = value;
            Canvas.F0Height = value ? ParamCanvas.DefaultF0Height : 0;
            Canvas.RefreshAnalysis();
            LayoutPanels();
        });

        ParamTable.SelectionChanged += (_, _) => OnTableSelectionChanged();
        ParamTable.EditStarted += (_, _) => PushUndo();
        ParamTable.CellCommitted += (_, e) => OnTableCellCommitted(e);
        ParamTable.CommandRequested += HandleTableCommand;
        Canvas.EntryValuesChanged += OnCanvasValuesChanged;
        Canvas.EditStarted += PushUndo;
        Canvas.PointerPressed += OnCanvasPointerPressed;
        Canvas.SizeChanged += (_, _) => LayoutPanels();
        Canvas.ViewChanged += SyncTimeScroll;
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

        SaveDirButton.Click += async (_, _) => await ChooseFolder();
        SaveDirPickButton.Click += async (_, _) => await ChooseFolder();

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

    private void OnAfterFirstRender()
    {
        StartupProbe.WriteLog();
        _settings = SettingsStore.Load();
        ApplySettings();
        BuildMenu();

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
            LoadVoicebank(voicebank);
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
        file.Items.Add(CommandItem("Save Voice Configurations (Ctrl+s)", SaveCurrentSet));
        file.Items.Add(CommandItem("Save Voice Configurations as ... (Ctrl+Shift+s)", SaveCurrentSetAs));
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
        zoom.Items.Add(CommandItem("x1 (Show Whole Waveform)", () => Canvas.ZoomTo(0)));
        zoom.Items.Add(CommandItem("x10", () => ZoomFactor(10)));
        zoom.Items.Add(CommandItem("x50", () => ZoomFactor(50)));
        zoom.Items.Add(CommandItem("x100", () => ZoomFactor(100)));
        zoom.Items.Add(CommandItem("Maximum Zoom", () => ZoomFactor(100)));
        zoom.Items.Add(CommandItem("Change Zoom...", OpenChangeZoom));
        show.Items.Add(zoom);
        var axis = new MenuItem { Header = "Time Axis" };
        axis.Items.Add(RadioItem("Second", true, () =>
        {
            Canvas.TimeAxisBars = false;
            Canvas.InvalidateVisual();
        }, null));
        axis.Items.Add(RadioItem("Musical Bar", false, () =>
        {
            Canvas.TimeAxisBars = true;
            Canvas.InvalidateVisual();
            OpenBpm();
        }, null));
        show.Items.Add(axis);
        show.Items.Add(new Separator());
        show.Items.Add(_showWaveItem);
        show.Items.Add(_showSpectrumItem);
        show.Items.Add(_showPowerItem);
        show.Items.Add(_showF0Item);
        show.Items.Add(new Separator());
        var topmost = CheckItem("Always On Top", false, value => Topmost = value);
        show.Items.Add(topmost);
        show.Items.Add(CommandItem("Set Transparency Rate", OpenAlpha));
        menu.Items.Add(show);

        // Options
        var options = new MenuItem { Header = "Options" };
        var mouse = new MenuItem { Header = "Mouse and Key Settings" };
        var setSMenu = new MenuItem { Header = "When left blank is modified, " };
        setSMenu.Items.Add(RadioItem("other parameters are modified accordingly to keep relative positions. (Shift+l)", !Canvas.SetS,
            () => { Canvas.SetS = false; ParamTable.KeepOtherParamsAbsolute = false; }, setSMenu));
        setSMenu.Items.Add(RadioItem("other parameters keep their positions in the wav file. (Shift+l)", Canvas.SetS,
            () => { Canvas.SetS = true; ParamTable.KeepOtherParamsAbsolute = true; }, setSMenu));
        mouse.Items.Add(setSMenu);
        var setPMenu = new MenuItem { Header = "When preutterlance is modified, " };
        setPMenu.Items.Add(RadioItem("other parameters are modified accordingly to keep relative positions. (Shift+p)", !Canvas.SetP,
            () => { Canvas.SetP = false; }, setPMenu));
        setPMenu.Items.Add(RadioItem("other parameters keep their positions in the wav file. (Shift+p)", Canvas.SetP,
            () => { Canvas.SetP = true; }, setPMenu));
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
            _recentFoldersMenu.Items.Add(CommandItem($"{i}: {path}", () => LoadVoicebank(path)));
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
            _recentParentsMenu.Items.Add(CommandItem($"{i}: {path}", () => LoadVoicebank(path)));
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
            item.Click += (_, _) => ShowSet(set, null);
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
        if (_currentSet is null || _currentEntry is null || _currentSet.File.Entries.Count <= 1)
        {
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
        TypeLabel.Text = string.Empty;
        AliasLabel.Text = string.IsNullOrEmpty(_currentEntry.Alias) ? string.Empty : $"({_currentEntry.Alias})";
    }

    private void UpdateMessage()
    {
        if (_currentSet is null || _currentSet.File.Entries.Count == 0)
        {
            MessageLabel.Text = "0 / 0";
            return;
        }

        MessageLabel.Text = $"{ParamTable.SelectedRow + 1} / {_currentSet.File.Entries.Count}";
    }

    private void OnCanvasValuesChanged()
    {
        ParamTable.Refresh();
        UpdateMessage();
        SetDirty(true);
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
        Focus();
    }

    private void LoadVoicebank(string root)
    {
        var scan = VoicebankLayout.LoadAll(root);
        _loadedSets = scan.Sets;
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
    }

    private void ShowSet(VoicebankOtoSet set, OtoEntry? preferred)
    {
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
        }
        else
        {
            Canvas.ClearWav();
            UpdateRecInfo();
        }

        RebuildScaleMenu();
        Title = $"setParam 4.0-b170506 - {set.File.SourcePath}";
    }

    private void HandleOpenRequest(VLabelerOpenRequest request)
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
            LoadVoicebank(path);
        }
    }

    private async Task OpenOtoFile()
    {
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

        // 先扫描目录以保留多音阶菜单，但当前 set 必须是被选中的那个 oto.ini。
        var scan = VoicebankLayout.LoadAll(dir);
        _loadedSets = scan.Sets;
        var selected = scan.Sets.FirstOrDefault(set =>
            string.Equals(Path.GetFullPath(set.File.SourcePath ?? string.Empty), Path.GetFullPath(path!),
                StringComparison.OrdinalIgnoreCase))
            ?? scan.Sets.FirstOrDefault();
        if (selected is null)
        {
            SetStatus(T("no oto.ini: {0}", dir));
            return;
        }

        ShowSet(selected, null);
        SaveDirButton.Content = dir;
        RememberRecent(dir);
        RebuildScaleMenu();
        SetStatus(T("loaded {0} scale(s): {1}", scan.Sets.Count, dir));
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

    private void PushUndo()
    {
        if (_currentSet is null)
        {
            return;
        }

        _undo.Add(Snapshot());
        if (_undo.Count > 100)
        {
            _undo.RemoveAt(0);
        }

        _redo.Clear();
        UpdateUndoMenu();
        SetDirty(true);
    }

    private List<OtoEntry> Snapshot()
        => _currentSet!.File.Entries.Select(Clone).ToList();

    private static OtoEntry Clone(OtoEntry source)
        => new(source.FileName, source.Alias, source.S, source.C, source.E, source.P, source.O, source.Comment);

    private void Undo()
    {
        if (_currentSet is null || _undo.Count == 0)
        {
            return;
        }

        _redo.Add(Snapshot());
        var snapshot = _undo[^1];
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

        _undo.Add(Snapshot());
        var snapshot = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        Restore(snapshot);
        UpdateUndoMenu();
    }

    private void Restore(List<OtoEntry> snapshot)
    {
        if (_currentSet is null)
        {
            return;
        }

        var index = ParamTable.SelectedRow;
        _currentSet.File.Entries.Clear();
        foreach (var entry in snapshot)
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

    private void SaveCurrentSet()
    {
        if (_currentSet?.File.SourcePath is not { } path)
        {
            return;
        }

        try
        {
            OtoBackup.BackupBeforeSave(path);
            _currentSet.File.Save(path, writeComments: true);
            SetDirty(false);
            SetStatus(T("saved: {0}", path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus(T("save failed: {0}", ex.Message));
        }
    }

    private async void SaveCurrentSetAs()
    {
        if (_currentSet is null)
        {
            return;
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
            return;
        }

        var path = file.TryGetLocalPath();
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        _currentSet.File.Save(path, writeComments: true);
        SetStatus(T("saved: {0}", path));
    }

    private async void LoadInitialisationFile()
    {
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
        SettingsStore.Save(_settings);
        SetStatus(T("settings saved"));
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
        Canvas.F0MinHz = _settings.F0.MinHz;
        Canvas.F0MaxHz = _settings.F0.MaxHz;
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
        Canvas.RefreshColors();
    }

    private async void OpenSettings()
    {
        _settings ??= SettingsStore.Load();
        var dialog = new SettingsWindow(_settings);
        if (await dialog.ShowDialog<bool>(this))
        {
            _settings = dialog.Settings;
            SettingsStore.Save(_settings);
            ApplySettings();
            SetStatus(T("settings saved"));
        }
    }

    private async void OpenChangeCell()
    {
        if (_currentSet is null)
        {
            return;
        }

        var current = _currentEntry;
        var cell = current is null ? string.Empty : TkTable.CellText(current, ParamTable.SelectedColumn);
        var dialog = new ChangeCellWindow(1, cell, 1, "0");
        if (!await dialog.ShowDialog<bool>(this))
        {
            return;
        }

        if (!double.TryParse(dialog.CcVal, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            value = 0;
        }

        var cells = ParamTable.GetSelectedCells();
        if (cells.Count == 0 && _currentEntry is not null)
        {
            cells = [(ParamTable.SelectedRow, ParamTable.SelectedColumn)];
        }

        var restrict = dialog.RestrictMode;
        double? limit = double.TryParse(dialog.RVal, NumberStyles.Float, CultureInfo.InvariantCulture, out var r)
            ? r
            : null;

        PushUndo();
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

            if (limit is { } bound && restrict is >= 2 and <= 4)
            {
                if (restrict == 2 && currentValue != bound) continue;
                if (restrict == 3 && currentValue < bound) continue;
                if (restrict == 4 && currentValue > bound) continue;
            }

            var result = dialog.CcMode switch
            {
                1 => OtoMath.Cut3(currentValue + value),
                -1 => OtoMath.Cut3(currentValue - value),
                0 => value,
                2 => Math.Truncate(currentValue),
                _ => currentValue,
            };

            var text = dialog.CcMode == 2
                ? ((long)result).ToString(CultureInfo.InvariantCulture)
                : result.ToString("0.###", CultureInfo.InvariantCulture);
            if (ParamTable.ApplyCellText(row, column, text))
            {
                changed++;
            }
        }

        ParamTable.Refresh();
        Canvas.RefreshEntry();
        SetDirty(true);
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
        if (string.IsNullOrEmpty(rule) || rule == "%a")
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
            var remove = new List<OtoEntry>();
            foreach (var entry in targets)
            {
                if (!AliasTools.TryResolveSerial(entry.Alias, entry.FileId, aliasMax, counts, out var resolved))
                {
                    remove.Add(entry);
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
        var lengths = new Dictionary<string, double?>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var entry = _currentSet.File.Entries[row];
            var length = WavLengthFor(entry, lengths);
            if (length is null)
            {
                errors++;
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
            try
            {
                var wav = WavDecoder.Read(path);
                var start = Math.Clamp((int)Math.Round(s * wav.SampleRate), 0, Math.Max(wav.FrameCount - 1, 0));
                var end = Math.Clamp((int)Math.Round(e * wav.SampleRate), start + 1, wav.FrameCount);
                if (end <= start)
                {
                    continue;
                }

                var trimmed = AudioTools.Trim(wav, start, end);
                var temp = path + ".setparam-tmp";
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
                SetStatus(T("trim failed: {0}: {1}", entry.FileName, ex.Message));
            }
        }

        if (changed == 0)
        {
            SetStatus(T("no wav files were cut."));
            return;
        }

        // 旧版 cutBlank 会 clearUndo：wav 已被改写，不能再靠参数撤销恢复。
        _undo.Clear();
        _redo.Clear();
        UpdateUndoMenu();
        ParamTable.Refresh();
        if (_currentEntry is not null)
        {
            Canvas.SetEntry(_currentEntry);
            Canvas.RefreshEntry();
        }

        SetDirty(true);
        SetStatus(T("cut {0} wav file(s). {1} skipped.", changed, errors));
    }

    private bool SetEValue() => Canvas.SetE;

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
        PushUndo();
        for (var i = 0; i < files.Count; i++)
        {
            var name = files[i];
            var path = Path.Combine(dir, name);
            try
            {
                await Task.Run(() =>
                {
                    var wav = WavDecoder.Read(path);
                    var start = (int)Math.Round(left * wav.SampleRate);
                    var end = wav.FrameCount - (int)Math.Round(right * wav.SampleRate);
                    var trimmed = AudioTools.Trim(wav, start, end);
                    var temp = path + ".setparam-tmp";
                    WavWriter.Write(trimmed, temp);
                    File.Move(temp, path, true);
                });
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                SetStatus(T("trim failed: {0}: {1}", name, ex.Message));
            }

            ProgressWindow.Update(100.0 * i / Math.Max(files.Count, 1), "Trimming wav files");
        }

        ProgressWindow.Hide();

        if (dialog.AdjustSE)
        {
            foreach (var entry in _currentSet.File.Entries)
            {
                if (!files.Contains(entry.FileName, StringComparer.OrdinalIgnoreCase))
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

        if (Canvas.WavPath is { } current && File.Exists(current))
        {
            Canvas.LoadWav(current);
            Canvas.SetEntry(_currentEntry);
            Canvas.RefreshEntry();
        }

        _undo.Clear();
        _redo.Clear();
        UpdateUndoMenu();
        SetDirty(true);
        await TkMessageBox.ShowAsync(this, "Finished.", "Trim wav Files", "OK");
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

        var targets = dialog.Scope == ZeroCrossScope.SelectedRegion && _currentEntry is not null
            ? new List<OtoEntry> { _currentEntry }
            : _currentSet.File.Entries.ToList();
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
        await dialog.ShowDialog<bool>(this);
        _autoFocus = dialog.AutoFocus;
    }

    private async void OpenSynTest()
    {
        var dialog = new SynTestWindow(_synEngine, _synTone, _synOctave, _synCSpeed, _synLength,
            _synVolume, _synFlag, _synMod);
        await dialog.ShowDialog<bool>(this);
        _synEngine = dialog.SynEngine;
        _synTone = dialog.SynTone;
        _synOctave = dialog.SynOctave;
        _synCSpeed = dialog.SynCSpeed;
        _synLength = dialog.SynLength;
        _synVolume = dialog.SynVolume;
        _synFlag = dialog.SynFlag;
        _synMod = dialog.SynMod;
    }

    private async void OpenUttTiming()
    {
        var dialog = new UttTimingWindow(_uttClickWav, _uttTempo, _uttPreCount, _uttMix);
        await dialog.ShowDialog<bool>(this);
        _uttClickWav = dialog.ClickWav;
        _uttTempo = dialog.Tempo;
        _uttPreCount = dialog.PreCount;
        _uttMix = dialog.Mix;
    }

    private async void OpenBpm()
    {
        var dialog = new BpmWindow("Sec.", "120", "0", "120", "0");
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

            Canvas.TimeAxisBars = true;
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
        DoSearch(_keyword, _searchDirection == 0, _searchMatch == "sub");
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

            var estimated = ParamEstimator.Estimate(wav, entry.FileName, options);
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
                var adjusted = await Task.Run(() => GenParamAutoAdjust2.Apply(
                    generated, directory, tool, dialog.AutoAdjustRen2Opt,
                    dialog.AutoAdjustRen2Pattern, dialog.UnderScoreMode));
                SetStatus(T("MFCC auto correction: {0} rows", adjusted));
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

            if (kept.Count == 0)
            {
                await TkMessageBox.ShowAsync(this,
                    "No parameter matches the ust file.  The list was not changed.", "Error", "OK");
                return;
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

        var file = await MergeParamFileDialog.PickFileAsync(this, _currentSet.File.SourcePath);
        if (string.IsNullOrEmpty(file) || !File.Exists(file))
        {
            return;
        }

        try
        {
            var detection = EncodingDetector.DetectFile(file);
            var other = OtoFile.Load(file, detection.Encoding);
            PushUndo();
            var added = 0;
            foreach (var entry in other.Entries)
            {
                var exists = _currentSet.File.Entries.Any(e =>
                    string.Equals(e.FileName, entry.FileName, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(e.Alias, entry.Alias, StringComparison.Ordinal));
                if (!exists)
                {
                    _currentSet.File.Entries.Add(Clone(entry));
                    added++;
                }
            }

            _suppressSelection = true;
            ParamTable.Entries = _currentSet.File.Entries;
            _suppressSelection = false;
            ParamTable.Refresh();
            SetDirty(true);
            SetStatus(T("merged {0} entries: {1}", added, file));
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
        var comparer = byKana
            ? StringComparer.Create(CultureInfo.GetCultureInfo("ja-JP"), false)
            : StringComparer.OrdinalIgnoreCase;
        var sorted = byKana
            ? _currentSet.File.Entries.OrderBy(e => e.Alias, comparer).ThenBy(e => e.FileName, comparer).ToList()
            : _currentSet.File.Entries.OrderBy(e => e.FileName, comparer).ToList();
        _currentSet.File.Entries.Clear();
        _currentSet.File.Entries.AddRange(sorted);
        _suppressSelection = true;
        ParamTable.Entries = _currentSet.File.Entries;
        _suppressSelection = false;
        ParamTable.Refresh();
        SetDirty(true);
        SetStatus(byKana ? T("sorted by KANA") : T("sorted by wav file name"));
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

        var renamed = 0;
        foreach (var path in files.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(path);
            if (name.StartsWith('_'))
            {
                continue;
            }

            try
            {
                File.Move(path, Path.Combine(dir, "_" + name));
                renamed++;
            }
            catch (IOException)
            {
                // 既に _name が存在する場合は旧版同様にスキップ。
            }
        }

        foreach (var entry in _currentSet.File.Entries)
        {
            if (!entry.FileName.StartsWith('_'))
            {
                entry.FileName = "_" + entry.FileName;
            }
        }

        ParamTable.Refresh();
        if (Canvas.WavPath is { } current && File.Exists(current))
        {
            var renamedPath = Path.Combine(dir, "_" + Path.GetFileName(current));
            Canvas.LoadWav(File.Exists(renamedPath) ? renamedPath : current);
            Canvas.SetEntry(_currentEntry);
            Canvas.RefreshEntry();
        }

        SetDirty(true);
        await TkMessageBox.ShowAsync(this, T("Finished. (num={0})", renamed), "Insert '_'", "OK");
    }

    private void OpenExternal(string url)
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = url,
            UseShellExecute = true,
        });
    }

    private void ZoomFactor(double factor)
    {
        if (Canvas.Wav is not { } wav)
        {
            return;
        }

        var width = Math.Max(Canvas.Bounds.Width - ParamCanvas.YAxisWidth - 1, 1);
        Canvas.ZoomTo(width / Math.Max(wav.DurationSeconds / factor, 1e-6));
    }

    private async void ShowVersion()
    {
        await TkMessageBox.ShowAsync(this, "setParam version 4.0-b170506", "Version", "OK");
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
        MessageLabel.Text = text;
    }

    private void SetDirty(bool dirty)
    {
        _dirty = dirty;
        Title = _currentSet?.File.SourcePath is { } path
            ? $"setParam 4.0-b170506 - {path}{(dirty ? " *" : string.Empty)}"
            : $"setParam 4.0-b170506{(dirty ? " *" : string.Empty)}";
    }

    private void TogglePlay()
    {
        var path = Canvas.WavPath;
        AudioPlayback.Toggle(path);
        SetStatus(AudioPlayback.IsPlaying ? T("playing...") : T("stopped"));
    }

    private void PlayRange()
    {
        if (Canvas.Wav is not { } wav || Canvas.GetPlayRange() is not { } range)
        {
            return;
        }

        AudioPlayback.PlayRange(wav, range.StartFrame, range.EndFrame);
        SetStatus(T("playing S-E..."));
    }

    private void PlaySyn()
    {
        if (AudioPlayback.IsPlaying)
        {
            AudioPlayback.Stop();
            SetStatus(T("stopped"));
            return;
        }

        if (_currentSet is null || Canvas.GetParamTimes() is not { } times)
        {
            return;
        }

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
        };
        foreach (var arg in new[]
                 {
                     input,
                     output,
                     $"{_synTone}{_synOctave}",
                     _synCSpeed,
                     _synFlag,
                     (entry.S.Value / 1000d).ToString("0.######", CultureInfo.InvariantCulture),
                     _synLength,
                     (entry.C.Value / 1000d).ToString("0.######", CultureInfo.InvariantCulture),
                     (entry.E.Value / 1000d).ToString("0.######", CultureInfo.InvariantCulture),
                     _synVolume,
                     _synMod,
                 })
        {
            start.ArgumentList.Add(arg);
        }

        try
        {
            using var process = System.Diagnostics.Process.Start(start);
            if (process is null)
            {
                return;
            }

            process.WaitForExit(120000);
            if (!File.Exists(output))
            {
                SetStatus(T("synthesis failed."));
                return;
            }

            AudioPlayback.Play(WavDecoder.Read(output));
            SetStatus(T("playing synthesized voice..."));
            try
            {
                File.Delete(output);
            }
            catch (IOException)
            {
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            SetStatus(T("synthesis failed: {0}", ex.Message));
        }
    }

    private void PlayUttTiming()
    {
        if (Canvas.Wav is not { } wav || Canvas.GetParamTimes() is not { } times)
        {
            return;
        }

        var tempo = ParseDouble(_uttTempo, 100);
        var preCount = ParseInt(_uttPreCount);
        var mixed = UttTimingMixer.Build(wav, times.S, times.E, times.P, preCount, tempo, _uttMix);
        AudioPlayback.Play(mixed);
        SetStatus(T("pre-utterance check playback..."));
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
        AudioPlayback.PlayRange(wav, startFrame, endFrame);
        SetStatus(T("playing range {0}...", mode));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Source is TextBox)
        {
            base.OnKeyDown(e);
            return;
        }

        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);

        if (ctrl)
        {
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
                    SaveCurrentSetAs();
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
            e.Handled = true;
            return;
        }

        if (shift && e.Key == Key.P)
        {
            Canvas.SetP = !Canvas.SetP;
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
                Canvas.Zoom(false);
                e.Handled = true;
                return;
            case Key.F12:
                Canvas.Zoom(true);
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

    private void MoveRow(int delta)
    {
        if (_currentSet is null || _currentSet.File.Entries.Count == 0)
        {
            return;
        }

        ParamTable.SelectedRow = Math.Clamp(ParamTable.SelectedRow + delta, 0, _currentSet.File.Entries.Count - 1);
        ParamTable.EnsureRowVisible(ParamTable.SelectedRow);

        // 旧版 v(autoFocus)：换行时把焦点移到指定参数列（S/O/P/C/E/none）。
        var column = _autoFocus.ToLowerInvariant() switch
        {
            "s" => 1,
            "o" => 2,
            "p" => 3,
            "c" => 4,
            "e" => 5,
            _ => -1,
        };
        if (column > 0)
        {
            ParamTable.SelectedColumn = column;
        }
    }
}






