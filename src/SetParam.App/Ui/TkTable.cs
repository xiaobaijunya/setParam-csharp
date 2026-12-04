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
    public const int TitleWidth = 133;
    public const int ColumnWidth = 94;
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

    /// <summary>正在用鼠标拖拽选择矩形区域（供主窗口跳过 AutoFocus 改列）。</summary>
    public bool IsDragSelecting => _dragSelect;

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
        if ((e.KeyModifiers & KeyModifiers.Shift) != 0)
        {
            return;
        }

        SetFirstRow(_firstRow - (int)Math.Round(e.Delta.Y * 3));
        e.Handled = true;
    }

    internal void OnSurfacePressed(Point point, bool doubleClick, bool extend)
    {
        if (_entries.Count == 0)
        {
            return;
        }

        var row = (int)((point.Y - HeaderHeight) / RowHeight) + _firstRow;
        row = Math.Clamp(row, 0, _entries.Count - 1);
        var column = point.X < TitleWidth
            ? 0
            : Math.Clamp(1 + (int)((point.X - TitleWidth) / ColumnWidth), 1, ColumnCount - 1);

        var changed = row != _selectedRow;
        if (!extend)
        {
            // 标题列（音）按下 = 整行选择；参数列按下 = 单元格/矩形选择。
            _rowSelect = column == 0;
        }

        _selectedRow = row;
        _selectedColumn = column;
        if (!extend)
        {
            _anchorRow = row;
            _anchorColumn = column;
        }

        _dragSelect = !doubleClick;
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

    internal void ExtendSelection(Point point)
    {
        if (!_dragSelect || _entries.Count == 0)
        {
            return;
        }

        var row = (int)((point.Y - HeaderHeight) / RowHeight) + _firstRow;
        row = Math.Clamp(row, 0, _entries.Count - 1);
        var column = point.X < TitleWidth
            ? 0
            : Math.Clamp(1 + (int)((point.X - TitleWidth) / ColumnWidth), 1, ColumnCount - 1);
        if (row == _selectedRow && column == _selectedColumn)
        {
            return;
        }

        _selectedRow = row;
        _selectedColumn = column;
        _surface.InvalidateVisual();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void EndDragSelect()
    {
        _dragSelect = false;
        _surface.InvalidateVisual();
    }

    private (int FirstRow, int FirstColumn, int LastRow, int LastColumn) SelectionRect()
    {
        var firstRow = _anchorRow <= _selectedRow ? _anchorRow : _selectedRow;
        var lastRow = _anchorRow >= _selectedRow ? _anchorRow : _selectedRow;
        if (_rowSelect)
        {
            // 整行选择：横向覆盖 1..ColumnCount-1（旧版点行标题后命令作用于整行）。
            return (firstRow, 1, lastRow, ColumnCount - 1);
        }

        return (firstRow,
            _anchorColumn <= _selectedColumn ? _anchorColumn : _selectedColumn,
            lastRow,
            _anchorColumn >= _selectedColumn ? _anchorColumn : _selectedColumn);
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

    public string GetSelectionText(string delimiter)
    {
        var (r1, c1, r2, c2) = SelectionRect();
        var lines = new List<string>();
        for (var row = Math.Max(r1, 0); row <= Math.Min(r2, _entries.Count - 1); row++)
        {
            var fields = new List<string>();
            for (var column = Math.Max(c1, 1); column <= Math.Min(c2, ColumnCount - 1); column++)
            {
                fields.Add(CellText(_entries[row], column));
            }

            lines.Add(string.Join(delimiter, fields));
        }

        return string.Join('\n', lines);
    }

    /// <summary>从当前选区左上角开始粘贴矩形文本。返回写入的单元格数。</summary>
    public int PasteSelection(string text, string delimiter)
    {
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var (r1, c1, _, _) = SelectionRect();
        var written = 0;
        for (var rowOffset = 0; rowOffset < lines.Length; rowOffset++)
        {
            var row = r1 + rowOffset;
            if (row < 0 || row >= _entries.Count)
            {
                break;
            }

            var fields = lines[rowOffset].Split(delimiter);
            for (var columnOffset = 0; columnOffset < fields.Length; columnOffset++)
            {
                var column = c1 + columnOffset;
                if (column < 1 || column >= ColumnCount)
                {
                    continue;
                }

                if (ApplyCellText(row, column, fields[columnOffset]))
                {
                    written++;
                }
            }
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
                else
                {
                    if (_selectedColumn < ColumnCount - 1) SelectedColumn++;
                    else { SelectedColumn = 0; SelectedRow++; }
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
        _editor.Width = ColumnWidth + 2;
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

    /// <summary>粘贴/批量操作直接写单元格。返回 false 表示数值非法。</summary>
    public bool ApplyCellText(int row, int column, string text)
    {
        if (row < 0 || row >= _entries.Count || column <= 0 || column >= ColumnCount)
        {
            return false;
        }

        if (!TryApply(column, text, out var value))
        {
            return false;
        }

        ApplyParsedValue(row, column, text, value);
        return true;
    }

    private void ApplyParsedValue(int row, int column, string text, OtoValue value)
    {
        var entry = _entries[row];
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
            if (KeepOtherParamsAbsolute)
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
        var x = column == 0 ? 0 : TitleWidth + ((column - 1) * ColumnWidth);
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

        // 标题列（整个高度）
        context.FillRectangle(titleBrush, new Rect(0, 0, TitleWidth, height));

        var visible = Math.Min(VisibleRows, Math.Max(_entries.Count - _firstRow, 0));
        var (selFirstRow, selFirstColumn, selLastRow, selLastColumn) = SelectionRect();
        for (var i = 0; i < visible; i++)
        {
            var row = _firstRow + i;
            var y = HeaderHeight + (i * RowHeight);
            var entry = _entries[row];

            for (var column = 1; column < ColumnCount; column++)
            {
                var x = TitleWidth + ((column - 1) * ColumnWidth);
                var rect = new Rect(x, y, ColumnWidth, RowHeight);
                var selected = row >= selFirstRow && row <= selLastRow &&
                               column >= selFirstColumn && column <= selLastColumn;
                var active = row == _selectedRow && column == _selectedColumn;
                context.FillRectangle(selected ? selectedBrush : cellBrush, rect);
                context.DrawLine(gridPen, new Point(x + ColumnWidth - 1, y), new Point(x + ColumnWidth - 1, y + RowHeight));
                context.DrawLine(gridPen, new Point(x, y + RowHeight - 1), new Point(x + ColumnWidth, y + RowHeight - 1));

                if (active)
                {
                    context.DrawRectangle(null, new Pen(Brushes.White, 2), new Rect(x + 1, y + 1, ColumnWidth - 2, RowHeight - 2));
                }

                var text = CellText(entry, column);
                DrawText(context, text, normal, fontSize, selected ? Brushes.White : textBrush,
                    new Rect(x + 2, y, ColumnWidth - 4, RowHeight),
                    column is 6 or 7 ? TextAlignment.Left : TextAlignment.Center);
            }

            // 标题列文字（文件名不带 .wav）
            DrawText(context, entry.FileId, normal, fontSize, titleTextBrush,
                new Rect(4, y, TitleWidth - 8, RowHeight), TextAlignment.Left);
        }

        // 标题行
        context.FillRectangle(titleBrush, new Rect(0, 0, width, HeaderHeight));
        for (var column = 0; column < ColumnCount; column++)
        {
            var x = column == 0 ? 0 : TitleWidth + ((column - 1) * ColumnWidth);
            var w = column == 0 ? TitleWidth : ColumnWidth;
            if (column > 0)
            {
                context.DrawLine(gridPen, new Point(x - 1, 0), new Point(x - 1, HeaderHeight));
            }

            DrawText(context, T(Headers[column]), normal, fontSize, titleTextBrush,
                new Rect(x + 2, 0, w - 4, HeaderHeight), TextAlignment.Center);
        }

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
            if (props.IsLeftButtonPressed || props.IsRightButtonPressed)
            {
                owner.OnSurfacePressed(point,
                    props.IsLeftButtonPressed && e.ClickCount >= 2,
                    e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                e.Pointer.Capture(this);
                e.Handled = true;
            }
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                owner.ExtendSelection(e.GetPosition(this));
            }
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            owner.EndDragSelect();
            e.Pointer.Capture(null);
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
