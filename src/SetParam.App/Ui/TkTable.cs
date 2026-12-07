using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SetParam.App.Localization;
using SetParam.Core.Oto;
using static SetParam.App.Localization.LocalizationService;

namespace SetParam.App.Ui;

/// <summary>
/// 旧版 <c>.entpwindow.t</c>（Tktable）的 1:1 外观：
/// 标题列 Voice（#6D6D6D 白字）、标题行、数据格 #F0F0F0、选中格 #A0A0A0。
/// 列宽来自旧版实测：Voice 133px，其余 94px；表头 30px，行高 25px。
/// </summary>
public sealed class TkTable : UserControl
{
    public const int TitleWidth = 120;
    public const int ColumnWidth = 58;
    public const int HeaderHeight = 30;
    public const int ColumnCount = 8;

    /// <summary>数据行高（DIP）。旧版固定 25，可由设置 Appearance.TableRowHeight 接线覆盖。</summary>
    public double RowHeight { get; set; } = 25;

    /// <summary>参数表字号（DIP）。旧版固定 13，可由设置 Appearance.TableFontSize 接线覆盖。</summary>
    public new double FontSize { get; set; } = 13;

    private static readonly string[] Headers =
    [
        "Voice", "Left Blank", "Overlap", "Pre-utterance",
        "Consonant", "Right Blank", "Alias", "Comment",
    ];

    private static readonly Color TitleBack = Color.FromRgb(0x6D, 0x6D, 0x6D);
    private static readonly Color CellBack = Color.FromRgb(0xF0, 0xF0, 0xF0);
    private static readonly Color GridLine = Colors.White;
    private static readonly Color SelectedBack = Color.FromRgb(0xA0, 0xA0, 0xA0);
    private static readonly Color TextColor = Colors.Black;
    private static readonly Color TitleText = Colors.White;

    private readonly TkTableSurface _surface;
    private readonly TkScrollBar _vbar;
    private readonly TkScrollBar _hbar;
    private readonly TextBox _editor;
    private IReadOnlyList<OtoEntry> _entries = [];

    /// <summary>旧版 v(setS)：true = 改 S 时其它参数绝对位置不变，只重算数值。</summary>
    public bool KeepOtherParamsAbsolute { get; set; } = true;

    /// <summary>当前 wav 长度（秒），用于正 E 与绝对位置换算。</summary>
    public double SoundLengthSeconds { get; set; }
    private int _selectedRow;
    private int _selectedColumn = 1;
    private int _anchorRow;
    private int _anchorColumn = 1;
    private bool _dragSelect;

    /// <summary>在“音”标题列按下时 = 整行选择（旧版 tktable 点行标题选整行）。</summary>
    private bool _rowSelect;

    /// <summary>按下后指针真的移动过（用于区分“单击换行”和“拖选”）。</summary>
    private bool _dragMoved;

    /// <summary>
    /// 标题区选择模式：0=单元格/矩形，1=整行（点“音”列标题），2=整列（点顶部参数表头），3=全表（左上角）。
    /// 旧版 Tktable 设了 <c>-titlerows 1 -titlecols 1 -selectmode extended</c>，点标题会选中整行/整列。
    /// </summary>
    private int _titleSelectMode;

    /// <summary>各列宽度（DIP）；索引 0 是“音”标题列。旧版 tktable 可拖动标题边界改列宽。</summary>
    private readonly double[] _columnWidths = CreateDefaultColumnWidths();

    /// <summary>正在拖动的列（-1 = 没在调整列宽）。</summary>
    private int _resizeColumn = -1;
    private double _resizeStartX;
    private double _resizeStartWidth;

    /// <summary>数据列的水平滚动偏移（DIP）；“音”标题列冻结不滚（旧版 -titlecols 1）。</summary>
    private double _xOffset;

    private int _firstRow;
    private int _editRow = -1;
    private int _editColumn = -1;
    private bool _updatingBars;

    public TkTable()
    {
        Focusable = false;
        ClipToBounds = true;

        _surface = new TkTableSurface(this);
        _vbar = new TkScrollBar { Orientation = Orientation.Vertical, Width = 16 };
        _hbar = new TkScrollBar { Orientation = Orientation.Horizontal, Height = 16 };
        _hbar.Minimum = 0;
        _hbar.Maximum = 1;
        _hbar.ViewportSize = 1;
        _hbar.Value = 0;
        _editor = new TextBox
        {
            IsVisible = false,
            BorderThickness = new Thickness(2),
            BorderBrush = Brushes.Black,
            Background = Brushes.White,
            Foreground = Brushes.Black,
            FontFamily = new FontFamily("Tahoma"),
            FontSize = FontSize,
            Padding = new Thickness(2, 0),
            MinHeight = RowHeight - 4,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        _editor.KeyDown += OnEditorKeyDown;
        _editor.LostFocus += (_, _) => CommitEdit();

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        grid.Children.Add(_surface);
        Grid.SetRow(_vbar, 0);
        Grid.SetColumn(_vbar, 1);
        grid.Children.Add(_vbar);
        Grid.SetRow(_hbar, 1);
        Grid.SetColumn(_hbar, 0);
        grid.Children.Add(_hbar);
        Grid.SetRow(_editor, 0);
        Grid.SetColumn(_editor, 0);
        _editor.HorizontalAlignment = HorizontalAlignment.Left;
        _editor.VerticalAlignment = VerticalAlignment.Top;
        grid.Children.Add(_editor);

        Content = grid;
        ContextMenu = BuildContextMenu();
        LocalizationService.LanguageChanged += (_, _) =>
        {
            ContextMenu = BuildContextMenu();
            _surface.InvalidateVisual();
        };

        _vbar.ValueChanged += (_, _) =>
        {
            if (!_updatingBars)
            {
                SetFirstRow((int)Math.Round(_vbar.Value));
            }
        };
        _surface.PointerWheelChanged += OnWheel;
        _hbar.ValueChanged += (_, _) =>
        {
            if (_updatingBars || Math.Abs(_hbar.Value - _xOffset) < 0.01)
            {
                return;
            }

            _xOffset = _hbar.Value;
            _surface.InvalidateVisual();
        };
        _surface.SizeChanged += (_, _) =>
        {
            UpdateBars();
            UpdateHorizontalBar();
            _surface.InvalidateVisual();
        };
    }

    /// <summary>用户拖动表头改变列宽后触发（供主窗口把列宽写进 ui-state.json）。</summary>
    public event Action? ColumnWidthsChanged;

    /// <summary>返回当前各列宽度的副本（索引 0 = “音频”标题列）。</summary>
    public double[] GetColumnWidths() => (double[])_columnWidths.Clone();

    /// <summary>
    /// 恢复各列宽度；忽略非有限值/非正数，宽度夹在 40–400 DIP（与拖动时一致）。
    /// 数组比列数短时，缺的列保持默认值。
    /// </summary>
    public void SetColumnWidths(IReadOnlyList<double>? widths)
    {
        if (widths is null || widths.Count == 0)
        {
            return;
        }

        for (var i = 0; i < _columnWidths.Length && i < widths.Count; i++)
        {
            var width = widths[i];
            if (!double.IsFinite(width) || width <= 0)
            {
                continue;
            }

            _columnWidths[i] = Math.Clamp(width, 40, 400);
        }

        UpdateHorizontalBar();
        _surface.InvalidateVisual();
    }

    public IReadOnlyList<OtoEntry> Entries
    {
        get => _entries;
        set
        {
            _entries = value ?? [];
            _selectedRow = Math.Clamp(_selectedRow, 0, Math.Max(_entries.Count - 1, 0));
            _firstRow = Math.Clamp(_firstRow, 0, Math.Max(_entries.Count - VisibleRows, 0));
            UpdateBars();
            UpdateHorizontalBar();
            _surface.InvalidateVisual();
        }
    }

    public int SelectedRow
    {
        get => _selectedRow;
        set
        {
            var clamped = Math.Clamp(value, 0, Math.Max(_entries.Count - 1, 0));
            if (clamped == _selectedRow && _surface.IsVisible)
            {
                return;
            }

            _selectedRow = clamped;
            _anchorRow = clamped;
            _anchorColumn = _selectedColumn;
            EnsureRowVisible(_selectedRow);
            _surface.InvalidateVisual();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public int SelectedColumn
    {
        get => _selectedColumn;
        set
        {
            _selectedColumn = Math.Clamp(value, 0, ColumnCount - 1);
            // 拖动选择期间不能重置锚点：AutoFocus 会在每次 SelectionChanged 里改列，
            // 一旦重置锚点，矩形选区就永远塌成当前单格（用户报的“表格不能多选”）。
            if (!_dragSelect)
            {
                _anchorColumn = _selectedColumn;
                _anchorRow = _selectedRow;
            }

            _surface.InvalidateVisual();
        }
    }

    public int VisibleRows => Math.Max((int)((_surface.Bounds.Height - HeaderHeight) / RowHeight), 1);

    private static double[] CreateDefaultColumnWidths()
    {
        var widths = new double[ColumnCount];
        widths[0] = TitleWidth;
        for (var column = 1; column < ColumnCount; column++)
        {
            widths[column] = ColumnWidth;
        }

        return widths;
    }

    /// <summary>
    /// 第 <paramref name="column"/> 列的显示宽度（DIP）。
    /// 最后一列（注释）在总宽不足表格可视宽度时自动铺满剩余空间，避免右侧留下无意义空白。
    /// </summary>
    public double WidthOf(int column)
    {
        column = Math.Clamp(column, 0, ColumnCount - 1);
        var width = _columnWidths[column];
        if (column == ColumnCount - 1)
        {
            var total = TotalColumnWidth();
            var viewport = _surface.Bounds.Width;
            if (viewport > total)
            {
                width += viewport - total;
            }
        }

        return width;
    }

    /// <summary>第 <paramref name="column"/> 列左边界（DIP，相对表格）。</summary>
    public double LeftOf(int column)
    {
        var x = 0d;
        for (var i = 0; i < column && i < ColumnCount; i++)
        {
            x += _columnWidths[i];
        }

        return x;
    }

    private double TotalColumnWidth()
    {
        var total = 0d;
        for (var i = 0; i < ColumnCount; i++)
        {
            total += _columnWidths[i];
        }

        return total;
    }

    /// <summary>数据区（不含冻结的“音”列）的逻辑宽度。</summary>
    private double DataAreaWidth => Math.Max(TotalColumnWidth() - WidthOf(0), 0);

    /// <summary>数据列可见左边界（已扣除水平滚动偏移；“音”列固定在 x=0）。</summary>
    private double ViewLeftOf(int column)
        => column <= 0 ? 0 : WidthOf(0) + (LeftOf(column) - WidthOf(0)) - _xOffset;

    /// <summary>按 x 坐标命中列（表头/数据通用，考虑水平滚动）。</summary>
    private int ColumnAt(double x)
    {
        if (x < WidthOf(0))
        {
            return 0;
        }

        var logical = x - WidthOf(0) + _xOffset;
        var left = 0d;
        for (var column = 1; column < ColumnCount; column++)
        {
            left += WidthOf(column);
            if (logical < left)
            {
                return column;
            }
        }

        return ColumnCount - 1;
    }

    /// <summary>表头里 x 附近（±3px）的列右边界；没有则返回 -1。</summary>
    internal int HeaderBorderAt(double x)
    {
        var fixedRight = WidthOf(0);
        if (Math.Abs(x - fixedRight) <= 3)
        {
            return 0;
        }

        for (var column = 1; column < ColumnCount; column++)
        {
            var right = ViewLeftOf(column) + WidthOf(column);
            if (Math.Abs(x - right) <= 3)
            {
                return column;
            }
        }

        return -1;
    }

    private void ClampXOffset()
    {
        var viewport = Math.Max(_surface.Bounds.Width - WidthOf(0), 0);
        var max = Math.Max(DataAreaWidth - viewport, 0);
        _xOffset = Math.Clamp(_xOffset, 0, max);
    }

    private void UpdateHorizontalBar()
    {
        ClampXOffset();
        var viewport = Math.Max(_surface.Bounds.Width - WidthOf(0), 0);
        var max = Math.Max(DataAreaWidth - viewport, 0);
        _updatingBars = true;
        _hbar.Minimum = 0;
        _hbar.Maximum = max;
        _hbar.ViewportSize = viewport;
        _hbar.SmallChange = 20;
        _hbar.LargeChange = Math.Max(viewport * 0.8, 1);
        _hbar.Value = _xOffset;
        _updatingBars = false;
    }



    /// <summary>正在用鼠标拖拽选择矩形区域（供主窗口跳过 AutoFocus 改列）。</summary>
    public bool IsDragSelecting => _dragSelect;

    /// <summary>
    /// 真正的“拖选”中（按下后指针移动过）。单击换行时 <see cref="IsDragSelecting"/> 也为 true
    /// （按下即置位，松开才清零），不能用它判断是否该抑制 AutoFocus。
    /// </summary>
    public bool IsSelectionDragging => _dragSelect && _dragMoved;

    /// <summary>当前是“标题点选”（整行/整列/全表），AutoFocus 不应改列。</summary>
    public bool IsTitleSelection => _titleSelectMode != 0;

    /// <summary>当前是“点行标题选整行”。整行选择下改活动列不会塌掉选区，AutoFocus 可以照常切列。</summary>
    public bool IsRowSelection => _titleSelectMode == 1;

    public event EventHandler? SelectionChanged;

    /// <summary>右键菜单命令 id（copy/paste/duplicate/...），由主窗口执行。</summary>
    public event Action<string>? CommandRequested;

    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();
        void Add(string header, string command)
        {
            var item = new MenuItem { Header = T(header) };
            item.Click += (_, _) => CommandRequested?.Invoke(command);
            menu.Items.Add(item);
        }

        void Separator() => menu.Items.Add(new Separator());

        Add("Copy          (Ctrl+c)", "copy-comma");
        Add("Paste         (Ctrl+v)", "paste-comma");
        var copyWithSpace = new MenuItem { Header = T("Copy & Paste") };
        var copySpace = new MenuItem { Header = T("Copy  (delimiter = space)") };
        copySpace.Click += (_, _) => CommandRequested?.Invoke("copy-space");
        var pasteSpace = new MenuItem { Header = T("Paste (delimiter = space)") };
        pasteSpace.Click += (_, _) => CommandRequested?.Invoke("paste-space");
        copyWithSpace.Items.Add(copySpace);
        copyWithSpace.Items.Add(pasteSpace);
        menu.Items.Add(copyWithSpace);
        Separator();
        Add("Duplicate Parameter Row (Ctrl+i)", "duplicate");
        Add("Delete Parameter Row  (Ctrl+d)", "delete");
        Separator();
        Add("Find          (Ctrl+f)", "find");
        Add("Find Again    (Ctrl+g, Ctrl+n)", "find-again");
        Add("Find Previous (Ctrl+G, Ctrl+N)", "find-prev");
        Separator();
        Add("Change The Values in the Selection (Ctrl+m)", "change-cell");
        Add("Change Aliases", "change-alias");
        Add("Parameter Automatic Estimation (for CV Diphones)", "estimate");
        Add("Zero-cross Correction", "zero-cross");
        Separator();
        Add("Preferences", "settings");
        return menu;
    }

    /// <summary>单元格提交后触发；row 是 Entries 下标，column 0..7。</summary>
    public event EventHandler<TkTableCellEventArgs>? CellCommitted;

    /// <summary>开始编辑前触发（用于拍撤销快照）。</summary>
    public event EventHandler? EditStarted;

    public void Refresh() => _surface.InvalidateVisual();

    public void EnsureRowVisible(int row)
    {
        if (row < _firstRow)
        {
            SetFirstRow(row);
        }
        else if (row >= _firstRow + VisibleRows)
        {
            SetFirstRow(row - VisibleRows + 1);
        }
    }

    public void SetFirstRow(int row)
    {
        var max = Math.Max(_entries.Count - VisibleRows, 0);
        var value = Math.Clamp(row, 0, max);
        if (value == _firstRow)
        {
            SyncBar();
            return;
        }

        _firstRow = value;
        SyncBar();
        _surface.InvalidateVisual();
    }

    private void UpdateBars()
    {
        _updatingBars = true;
        _vbar.Minimum = 0;
        _vbar.Maximum = Math.Max(_entries.Count - VisibleRows, 0);
        _vbar.ViewportSize = VisibleRows;
        _vbar.SmallChange = 1;
        _vbar.LargeChange = Math.Max(VisibleRows - 1, 1);
        _vbar.Value = _firstRow;
        _updatingBars = false;
    }

    private void SyncBar()
    {
        _updatingBars = true;
        _vbar.Maximum = Math.Max(_entries.Count - VisibleRows, 0);
        _vbar.ViewportSize = VisibleRows;
        _vbar.Value = _firstRow;
        _updatingBars = false;
    }

    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        // 旧版 listboxScroll（proc-setParam.tcl:8892-8896）：yview scroll [expr -%D / 120] units。
        // Windows 的 %D 一格是 ±120，即 1 行/格；Avalonia 的 Delta.Y 一格是 ±1，
        // 所以等价的整数步长是 -(int)Delta.Y。旧版 Table 的 MouseWheel 没有 Shift 分支，
        // 这里也不因 Shift 吞掉滚动。
        var rows = (int)(-e.Delta.Y);
        if (rows == 0 && e.Delta.Y != 0)
        {
            // 高精度滚轮的 |Delta| < 1 时截断会变成 0，按方向仍走一行。
            rows = e.Delta.Y > 0 ? -1 : 1;
        }

        if (rows == 0)
        {
            return;
        }

        SetFirstRow(_firstRow + rows);
        e.Handled = true;
    }

    internal void OnSurfacePressed(Point point, bool doubleClick, bool extend)
    {
        if (_entries.Count == 0)
        {
            return;
        }

        // 表头按下：点顶部参数名 = 选整列；点左上角 = 全表（旧版 Tktable 的 title 行为）。
        if (point.Y < HeaderHeight)
        {
            var headerColumn = ColumnAt(point.X);
            var mode = headerColumn == 0 ? 3 : 2;
            if (!extend)
            {
                _anchorRow = 0;
                _anchorColumn = Math.Max(headerColumn, 1);
            }

            _titleSelectMode = mode;
            _rowSelect = false;
            _selectedColumn = Math.Max(headerColumn, 1);
            _dragSelect = !doubleClick;
            _dragMoved = false;
            _surface.InvalidateVisual();
            // 表头点选不改变当前行，不需要让主窗口重新 LoadEntry（也不应触发 AutoFocus 改列）。
            if (doubleClick)
            {
                _dragSelect = false;
            }

            return;
        }

        var row = RowAt(point.Y);
        var column = ColumnAt(point.X);

        var changed = row != _selectedRow;
        if (!extend)
        {
            // 标题列（音）按下 = 整行选择；参数列按下 = 单元格/矩形选择。
            _rowSelect = column == 0;
            _titleSelectMode = _rowSelect ? 1 : 0;
        }

        _selectedRow = row;
        _selectedColumn = column;
        if (!extend)
        {
            _anchorRow = row;
            _anchorColumn = column;
        }

        _dragSelect = !doubleClick;
        _dragMoved = false;
        _surface.InvalidateVisual();
        if (changed)
        {
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        if (doubleClick && column > 0)
        {
            BeginEdit(row, column, null);
        }
    }

    private int RowAt(double y)
        => Math.Clamp((int)((y - HeaderHeight) / RowHeight) + _firstRow, 0, _entries.Count - 1);

    internal void ExtendSelection(Point point)
    {
        if (!_dragSelect || _entries.Count == 0)
        {
            return;
        }

        if (_titleSelectMode is 2 or 3)
        {
            // 整列选择：拖动只改列范围（模式 3 的左上角全选不扩展）。
            if (_titleSelectMode == 3)
            {
                return;
            }

            var column = Math.Clamp(ColumnAt(point.X), 1, ColumnCount - 1);
            if (column == _selectedColumn)
            {
                return;
            }

            _dragMoved = true;
            _selectedColumn = column;
            _surface.InvalidateVisual();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        var row = RowAt(point.Y);
        if (_titleSelectMode == 1)
        {
            if (row == _selectedRow)
            {
                return;
            }

            _dragMoved = true;
            _selectedRow = row;
            _surface.InvalidateVisual();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        var cellColumn = Math.Clamp(ColumnAt(point.X), 1, ColumnCount - 1);
        if (row == _selectedRow && cellColumn == _selectedColumn)
        {
            return;
        }

        _dragMoved = true;
        _selectedRow = row;
        _selectedColumn = cellColumn;
        _surface.InvalidateVisual();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void EndDragSelect()
    {
        _dragSelect = false;
        _dragMoved = false;
        _surface.InvalidateVisual();
    }

    internal bool IsResizingColumn => _resizeColumn >= 0;

    internal void BeginColumnResize(int column, double x)
    {
        _resizeColumn = Math.Clamp(column, 0, ColumnCount - 1);
        _resizeStartX = x;
        _resizeStartWidth = WidthOf(_resizeColumn);
        _dragSelect = false;
    }

    internal void ResizeColumn(double x)
    {
        if (_resizeColumn < 0)
        {
            return;
        }

        // 旧版列宽可拖动；下限 40px（保证数字仍可读），上限 400px。
        // 表格支持横向滚动，因此允许列总宽超过可视区。
        var width = Math.Clamp(_resizeStartWidth + (x - _resizeStartX), 40, 400);
        if (Math.Abs(width - _columnWidths[_resizeColumn]) < 0.5)
        {
            return;
        }

        _columnWidths[_resizeColumn] = width;
        UpdateHorizontalBar();
        _surface.InvalidateVisual();
    }

    internal void EndColumnResize()
    {
        var changed = _resizeColumn >= 0;
        _resizeColumn = -1;
        _surface.Cursor = null;
        if (changed)
        {
            ColumnWidthsChanged?.Invoke();
        }
    }

    internal void UpdatePointer(Point point)
    {
        if (_resizeColumn >= 0)
        {
            _surface.Cursor = new Cursor(StandardCursorType.SizeWestEast);
            return;
        }

        _surface.Cursor = point.Y < HeaderHeight && HeaderBorderAt(point.X) >= 0
            ? new Cursor(StandardCursorType.SizeWestEast)
            : null;
    }

    private (int FirstRow, int FirstColumn, int LastRow, int LastColumn) SelectionRect()
    {
        var firstRow = _anchorRow <= _selectedRow ? _anchorRow : _selectedRow;
        var lastRow = _anchorRow >= _selectedRow ? _anchorRow : _selectedRow;

        switch (_titleSelectMode)
        {
            case 3:
                // 左上角：整张表。
                return (0, 1, Math.Max(_entries.Count - 1, 0), ColumnCount - 1);
            case 2:
                // 点参数表头：整列（所有行）。
                return (0,
                    Math.Clamp(Math.Min(_anchorColumn, _selectedColumn), 1, ColumnCount - 1),
                    Math.Max(_entries.Count - 1, 0),
                    Math.Clamp(Math.Max(_anchorColumn, _selectedColumn), 1, ColumnCount - 1));
            case 1:
                // 点行标题：整行（1..7 列）。
                return (firstRow, 1, lastRow, ColumnCount - 1);
            default:
                return (firstRow,
                    _anchorColumn <= _selectedColumn ? _anchorColumn : _selectedColumn,
                    lastRow,
                    _anchorColumn >= _selectedColumn ? _anchorColumn : _selectedColumn);
        }
    }

    /// <summary>当前矩形选区（用于复制/批量改值）。</summary>
    public IReadOnlyList<(int Row, int Column)> GetSelectedCells()
    {
        var (r1, c1, r2, c2) = SelectionRect();
        var result = new List<(int Row, int Column)>();
        for (var row = Math.Max(r1, 0); row <= Math.Min(r2, _entries.Count - 1); row++)
        {
            for (var column = Math.Max(c1, 1); column <= Math.Min(c2, ColumnCount - 1); column++)
            {
                result.Add((row, column));
            }
        }

        return result;
    }

    /// <summary>
    /// 复制当前选区为文本。与旧版 <c>copyCell</c>（proc-setParam.tcl:9479-9509）一致：
    /// 每行（包括最后一行）都以 <c>\n</c> 结尾；整行选择/锚点在“音”标题列时包含 Voice 列（列 0）。
    /// </summary>
    public string GetSelectionText(string delimiter)
    {
        var (r1, c1, r2, c2) = SelectionRect();
        // 旧版 getCurSelection 返回 tktable 的 curselection；选中行标题时列 0（fid）也在其中。
        var firstColumn = _rowSelect ? 0 : Math.Max(c1, 1);
        var lastColumn = Math.Min(c2, ColumnCount - 1);
        var lines = new List<string>();
        for (var row = Math.Max(r1, 0); row <= Math.Min(r2, _entries.Count - 1); row++)
        {
            var fields = new List<string>();
            for (var column = firstColumn; column <= lastColumn; column++)
            {
                fields.Add(CellText(_entries[row], column));
            }

            lines.Add(string.Join(delimiter, fields));
        }

        if (lines.Count == 0)
        {
            return string.Empty;
        }

        // copyCell 在 c>=cR 的每一格后追加 "\n"，最后一行同样有。
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    /// 从当前选区左上角开始粘贴矩形文本。返回写入的单元格数。
    /// 与旧版 <c>pasteCell</c>（proc-setParam.tcl:9516-9613）一致：只在选区内按
    /// <c>(r-pr)%cH</c> / <c>(c-pc)%cW</c> 平铺（1x1 源铺满整个选区），忽略末尾单个换行，
    /// 并在粘贴 S 列时临时强制 <c>v(setS)=0</c>（保其它参数的数值、位置随动）。
    /// </summary>
    public int PasteSelection(string text, string delimiter)
        => PasteSelection(text, delimiter, out _);

    /// <summary>
    /// 同 <see cref="PasteSelection(string, string)"/>；<paramref name="needsConfirm"/> 为 true 表示
    /// 复制块尺寸与选区尺寸不一致（且复制块不是 1x1），旧版此时会弹确认框（Tcl 9557-9566）。
    /// 旧版默认按钮是“是”，这里照旧执行粘贴，由调用方决定是否改用 <paramref name="needsConfirm"/> 先询问。
    /// </summary>
    public int PasteSelection(string text, string delimiter, out bool needsConfirm)
        => PasteSelection(text, delimiter, out needsConfirm, apply: true);

    /// <summary>
    /// 同 <see cref="PasteSelection(string, string, out bool)"/>；<paramref name="apply"/>=false 时
    /// 只解析并判断是否需要确认，不写入任何单元格（供调用方先弹确认框，见旧版 Tcl 9556-9566）。
    /// </summary>
    public int PasteSelection(string text, string delimiter, out bool needsConfirm, bool apply)
    {
        needsConfirm = false;
        if (_entries.Count == 0)
        {
            return 0;
        }

        // 旧版 regsub "\n$" 只去掉复制文本末尾的一个换行（copyCell 总会补一个）。
        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        if (normalized.EndsWith('\n'))
        {
            normalized = normalized[..^1];
        }

        var lines = normalized.Length == 0 ? [string.Empty] : normalized.Split('\n');
        var clip = new List<string[]>(lines.Length);
        foreach (var line in lines)
        {
            clip.Add(line.Length == 0 ? [string.Empty] : line.Split(delimiter));
        }

        // 旧版 cH/cW 由复制块决定；空行按 1 列处理（Tcl 9533-9544）。
        var cH = clip.Count;
        var cW = clip[0].Length > 0 ? clip[0].Length : 1;

        var (r1, c1, r2, c2) = SelectionRect();
        var firstRow = Math.Max(r1, 0);
        var lastRow = Math.Min(r2, _entries.Count - 1);
        var firstColumn = Math.Max(c1, 1);
        var lastColumn = Math.Min(c2, ColumnCount - 1);
        if (firstRow > lastRow || firstColumn > lastColumn)
        {
            return 0;
        }

        var pH = lastRow - firstRow + 1;
        var pW = lastColumn - firstColumn + 1;

        // 整行复制（含 Voice）再整行粘贴时，旧版的 pasteRegion 也包含列 0。
        // C# 的列 0 是只读的文件名，写入它没有意义；这里跳过源矩阵的第 0 列，
        // 让 8 列文本仍按 7 个数据列对齐（不弹“尺寸不一致”）。
        var sourceOffset = _rowSelect && cW == ColumnCount ? 1 : 0;
        var sourceWidth = cW - sourceOffset;
        if (sourceWidth <= 0)
        {
            sourceOffset = 0;
            sourceWidth = cW;
        }

        if ((cH != 1 || sourceWidth != 1) && (cH != pH || sourceWidth != pW))
        {
            needsConfirm = true;
        }

        if (!apply)
        {
            return 0;
        }

        var written = 0;
        var keepBackup = KeepOtherParamsAbsolute;
        // 旧版 pasteCell 对每个格子都临时 set v(setS) 0（Tcl 9598-9601）：
        // 改 S 时其它参数的数值不变，绝对位置随 S 平移。
        KeepOtherParamsAbsolute = false;
        try
        {
            for (var row = firstRow; row <= lastRow; row++)
            {
                var cr = (row - firstRow) % cH;
                var fields = clip[cr];
                for (var column = firstColumn; column <= lastColumn; column++)
                {
                    var cc = ((column - firstColumn) % sourceWidth) + sourceOffset;
                    var value = cc < fields.Length ? fields[cc] : string.Empty;
                    if (ApplyCellText(row, column, value, keepOtherParamsAbsolute: false))
                    {
                        written++;
                    }
                }
            }
        }
        finally
        {
            KeepOtherParamsAbsolute = keepBackup;
        }

        return written;
    }

    internal void OnSurfaceKey(KeyEventArgs e)
    {
        if (_entries.Count == 0)
        {
            return;
        }

        var handled = true;
        switch (e.Key)
        {
            case Key.Down:
                SelectedRow++;
                break;
            case Key.Up:
                SelectedRow--;
                break;
            case Key.Left:
                if (_selectedColumn > 0) SelectedColumn--;
                break;
            case Key.Right:
                if (_selectedColumn < ColumnCount - 1) SelectedColumn++;
                break;
            case Key.Tab:
                if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                {
                    if (_selectedColumn > 0) SelectedColumn--;
                    else { SelectedColumn = ColumnCount - 1; SelectedRow--; }
                }
                else if (_selectedColumn < ColumnCount - 1)
                {
                    SelectedColumn++;
                }
                else if (_selectedRow < _entries.Count - 1)
                {
                    // 旧版 bindCellRight（setParam.tcl:807-814）只做 v(listC)+1，
                    // 末列越过 paramUsizeC 后 setCellSelection（proc-setParam.tcl:9644-9655）
                    // 不再更新 v(listC)/v(listSeq)——但任务要求与 Tcl 的表格语义一致：
                    // 末列 → 下一行首列（列 1），末行末列保持不动。
                    SelectedColumn = 1;
                    SelectedRow++;
                }
                break;
            case Key.Enter:
                SelectedRow++;
                break;
            case Key.F2 when _selectedColumn > 0:
                BeginEdit(_selectedRow, _selectedColumn, null);
                break;
            default:
                handled = false;
                break;
        }

        if (handled)
        {
            e.Handled = true;
        }
    }

    public void BeginEdit(int row, int column, string? initial)
    {
        if (row < 0 || row >= _entries.Count || column <= 0 || column >= ColumnCount)
        {
            return;
        }

        CommitEdit();
        EditStarted?.Invoke(this, EventArgs.Empty);
        _editRow = row;
        _editColumn = column;
        EnsureRowVisible(row);

        var (x, y) = CellPosition(row, column);
        _editor.Margin = new Thickness(x + 2, y + 2, 0, 0);
        _editor.Width = WidthOf(column) + 2;
        _editor.Height = RowHeight + 1;
        _editor.FontSize = FontSize;
        _editor.Text = initial ?? CellText(_entries[row], column);
        _editor.IsVisible = true;
        _editor.Focus();
        if (initial is null)
        {
            _editor.SelectAll();
        }
        else
        {
            _editor.CaretIndex = _editor.Text?.Length ?? 0;
        }
    }

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CancelEdit();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            CommitEdit();
            SelectedRow++;
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Tab)
        {
            CommitEdit();
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                if (_selectedColumn > 1) SelectedColumn--;
            }
            else if (_selectedColumn < ColumnCount - 1)
            {
                SelectedColumn++;
            }
            e.Handled = true;
        }
    }

    private void CommitEdit()
    {
        if (!_editor.IsVisible || _editRow < 0 || _editRow >= _entries.Count)
        {
            return;
        }

        var row = _editRow;
        var column = _editColumn;
        var text = _editor.Text ?? string.Empty;
        CancelEdit();

        if (!TryApply(column, text, out var value))
        {
            return;
        }

        ApplyParsedValue(row, column, text, value);
    }

    /// <summary>
    /// 批量改值/粘贴直接写单元格。返回 false 表示数值非法。
    /// 旧版批量改值 <c>doChangeCell</c>（proc-setParam.tcl:1809-1837）只写 paramU 再
    /// <c>paramU2paramS</c>，完全无视 <c>v(setS)</c>；粘贴 <c>pasteCell</c>（9598-9601）也固定
    /// <c>v(setS)=0</c>。两者都是“其它参数数值不变、位置随动”，因此这里固定
    /// <paramref name="keepOtherParamsAbsolute"/>=false；单格编辑走 <see cref="CommitEdit"/>，
    /// 仍使用 <see cref="KeepOtherParamsAbsolute"/>。
    /// </summary>
    public bool ApplyCellText(int row, int column, string text)
        => ApplyCellText(row, column, text, keepOtherParamsAbsolute: false);

    /// <summary>显式指定是否保持其它参数的绝对位置（单格编辑用 true）。</summary>
    public bool ApplyCellText(int row, int column, string text, bool keepOtherParamsAbsolute)
    {
        if (row < 0 || row >= _entries.Count || column <= 0 || column >= ColumnCount)
        {
            return false;
        }

        if (!TryApply(column, text, out var value))
        {
            return false;
        }

        ApplyParsedValue(row, column, text, value, keepOtherParamsAbsolute);
        return true;
    }

    private void ApplyParsedValue(
        int row, int column, string text, OtoValue value, bool? keepOtherParamsAbsolute = null)
    {
        var entry = _entries[row];
        var keepAbsolute = keepOtherParamsAbsolute ?? KeepOtherParamsAbsolute;
        if (column == 1)
        {
            var oldS = entry.S.Value;
            var oAbs = oldS + entry.O.Value;
            var pAbs = oldS + entry.P.Value;
            var cAbs = oldS + entry.C.Value;
            var eAbs = entry.E.Value >= 0
                ? SoundLengthSeconds - (entry.E.Value / 1000d)
                : oldS + (entry.E.Value / -1000d);

            entry.S = value;
            if (keepAbsolute)
            {
                var newS = entry.S.Value;
                entry.O = OtoValue.FromValue(oAbs - newS);
                entry.P = OtoValue.FromValue(pAbs - newS);
                entry.C = OtoValue.FromValue(cAbs - newS);
                if (entry.E.Value < 0)
                {
                    entry.E = OtoValue.FromValue((newS - eAbs) * 1000d);
                }
            }
        }
        else
        {
            switch (column)
            {
                case 2: entry.O = value; break;
                case 3: entry.P = value; break;
                case 4: entry.C = value; break;
                case 5: entry.E = value; break;
                case 6: entry.Alias = text; break;
                case 7: entry.Comment = text; break;
            }
        }

        _surface.InvalidateVisual();
        CellCommitted?.Invoke(this, new TkTableCellEventArgs(row, column));
    }

    private void CancelEdit()
    {
        _editor.IsVisible = false;
        _editRow = -1;
        _editColumn = -1;
    }

    private static bool TryApply(int column, string text, out OtoValue value)
    {
        value = default;
        if (column is 6 or 7)
        {
            value = default;
            return true;
        }

        if (text.Trim().Length == 0)
        {
            value = OtoValue.Empty;
            return true;
        }

        if (text == "-")
        {
            value = new OtoValue("-");
            return true;
        }

        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            return false;
        }

        if (Math.Abs(number) > 1000000)
        {
            return false;
        }

        number = OtoMath.Cut3(number);
        value = OtoValue.FromValue(number);
        return true;
    }

    private (double X, double Y) CellPosition(int row, int column)
    {
        var y = HeaderHeight + ((row - _firstRow) * RowHeight);
        var x = ViewLeftOf(column);
        return (x, y);
    }

    internal static string CellText(OtoEntry entry, int column) => column switch
    {
        0 => entry.FileId,
        1 => entry.S.Raw,
        2 => entry.O.Raw,
        3 => entry.P.Raw,
        4 => entry.C.Raw,
        5 => entry.E.Raw,
        6 => entry.Alias,
        7 => entry.Comment,
        _ => string.Empty,
    };

    private void Draw(DrawingContext context)
    {
        var width = _surface.Bounds.Width;
        var height = _surface.Bounds.Height;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        context.FillRectangle(new SolidColorBrush(Colors.White), new Rect(0, 0, width, height));

        var titleBrush = new SolidColorBrush(TitleBack);
        var cellBrush = new SolidColorBrush(CellBack);
        var selectedBrush = new SolidColorBrush(SelectedBack);
        var gridPen = new Pen(new SolidColorBrush(GridLine), 2);
        var textBrush = new SolidColorBrush(TextColor);
        var titleTextBrush = new SolidColorBrush(TitleText);
        var normal = new Typeface(new FontFamily("Tahoma"), FontStyle.Normal, FontWeight.Normal);
        var fontSize = FontSize;
        var titleWidth = WidthOf(0);

        // 标题行底色（整行）
        context.FillRectangle(titleBrush, new Rect(0, 0, width, HeaderHeight));

        var visible = Math.Min(VisibleRows, Math.Max(_entries.Count - _firstRow, 0));
        var (selFirstRow, selFirstColumn, selLastRow, selLastColumn) = SelectionRect();

        // 数据区裁剪到冻结的“音频”列右侧：横向滚动时列内容不能盖住标题列。
        using (context.PushClip(new Rect(titleWidth, 0, Math.Max(width - titleWidth, 0), height)))
        {
            for (var i = 0; i < visible; i++)
            {
                var row = _firstRow + i;
                var y = HeaderHeight + (i * RowHeight);
                var entry = _entries[row];

                for (var column = 1; column < ColumnCount; column++)
                {
                    var x = ViewLeftOf(column);
                    var w = WidthOf(column);
                    if (x + w < titleWidth || x > width)
                    {
                        continue;
                    }

                    var rect = new Rect(x, y, w, RowHeight);
                    var selected = row >= selFirstRow && row <= selLastRow &&
                                   column >= selFirstColumn && column <= selLastColumn;
                    var active = row == _selectedRow && column == _selectedColumn;
                    context.FillRectangle(selected ? selectedBrush : cellBrush, rect);
                    context.DrawLine(gridPen, new Point(x + w - 1, y), new Point(x + w - 1, y + RowHeight));
                    context.DrawLine(gridPen, new Point(x, y + RowHeight - 1), new Point(x + w, y + RowHeight - 1));

                    if (active)
                    {
                        context.DrawRectangle(null, new Pen(Brushes.White, 2), new Rect(x + 1, y + 1, w - 2, RowHeight - 2));
                    }

                    var text = CellText(entry, column);
                    DrawText(context, text, normal, fontSize, selected ? Brushes.White : textBrush,
                        new Rect(x + 2, y, w - 4, RowHeight),
                        column is 6 or 7 ? TextAlignment.Left : TextAlignment.Center);
                }
            }

            // 数据列表头文字
            for (var column = 1; column < ColumnCount; column++)
            {
                var x = ViewLeftOf(column);
                var w = WidthOf(column);
                if (x + w < titleWidth || x > width)
                {
                    continue;
                }

                context.DrawLine(gridPen, new Point(x - 1, 0), new Point(x - 1, HeaderHeight));
                DrawText(context, T(Headers[column]), normal, fontSize, titleTextBrush,
                    new Rect(x + 2, 0, w - 4, HeaderHeight), TextAlignment.Center);
            }
        }

        // 冻结的“音频”标题列：最后画，保证横向滚动时不会被数据列覆盖。
        context.FillRectangle(titleBrush, new Rect(0, 0, titleWidth, height));
        for (var i = 0; i < visible; i++)
        {
            var row = _firstRow + i;
            var y = HeaderHeight + (i * RowHeight);
            DrawText(context, _entries[row].FileId, normal, fontSize, titleTextBrush,
                new Rect(4, y, titleWidth - 8, RowHeight), TextAlignment.Left);
        }

        DrawText(context, T(Headers[0]), normal, fontSize, titleTextBrush,
            new Rect(2, 0, titleWidth - 4, HeaderHeight), TextAlignment.Center);

        context.DrawLine(gridPen, new Point(0, HeaderHeight - 1), new Point(width, HeaderHeight - 1));
        context.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromRgb(0x70, 0x70, 0x70)), 1),
            new Rect(0.5, 0.5, width - 1, height - 1));
    }

    private static void DrawText(
        DrawingContext context, string text, Typeface typeface, double size,
        IBrush brush, Rect bounds, TextAlignment alignment)
    {
        if (string.IsNullOrEmpty(text) || bounds.Width <= 0)
        {
            return;
        }

        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            typeface, size, brush)
        {
            MaxTextWidth = Math.Max(bounds.Width, 1),
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };

        var x = alignment switch
        {
            TextAlignment.Center => bounds.X + ((bounds.Width - formatted.Width) / 2),
            TextAlignment.Right => bounds.Right - formatted.Width,
            _ => bounds.X,
        };
        var y = bounds.Y + ((bounds.Height - formatted.Height) / 2);
        context.DrawText(formatted, new Point(x, y));
    }

    private sealed class TkTableSurface : Control
    {
        private readonly TkTable owner;

        public TkTableSurface(TkTable owner)
        {
            this.owner = owner;
            Focusable = true;
            ClipToBounds = true;
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            owner.Draw(context);
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            Focus();
            var point = e.GetPosition(this);
            var props = e.GetCurrentPoint(this).Properties;

            // 旧版 Tktable 的右键只弹菜单，不改变当前选区；这里不能走 OnSurfacePressed。
            if (props.IsRightButtonPressed)
            {
                e.Handled = false;
                return;
            }

            if (!props.IsLeftButtonPressed)
            {
                return;
            }

            // 表头边界：拖动调整列宽（旧版 -bordercursor fleur + tktable 原生列宽拖拽）。
            if (point.Y < TkTable.HeaderHeight)
            {
                var border = owner.HeaderBorderAt(point.X);
                if (border >= 0)
                {
                    owner.BeginColumnResize(border, point.X);
                    e.Pointer.Capture(this);
                    e.Handled = true;
                    return;
                }
            }

            owner.OnSurfacePressed(point,
                e.ClickCount >= 2,
                e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            e.Pointer.Capture(this);
            e.Handled = true;
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            var point = e.GetPosition(this);
            owner.UpdatePointer(point);
            if (owner.IsResizingColumn)
            {
                owner.ResizeColumn(point.X);
                e.Handled = true;
                return;
            }

            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                owner.ExtendSelection(point);
            }
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            if (owner.IsResizingColumn)
            {
                owner.EndColumnResize();
                e.Pointer.Capture(null);
                e.Handled = true;
                return;
            }

            owner.EndDragSelect();
            e.Pointer.Capture(null);
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            if (!owner.IsResizingColumn)
            {
                Cursor = null;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            owner.OnSurfaceKey(e);
        }

        protected override void OnTextInput(TextInputEventArgs e)
        {
            base.OnTextInput(e);
            if (!string.IsNullOrEmpty(e.Text) && e.Text[0] >= ' ')
            {
                owner.BeginEdit(owner.SelectedRow, owner.SelectedColumn, e.Text);
                e.Handled = true;
            }
        }
    }
}

public sealed class TkTableCellEventArgs(int row, int column) : EventArgs
{
    public int Row { get; } = row;

    public int Column { get; } = column;
}
