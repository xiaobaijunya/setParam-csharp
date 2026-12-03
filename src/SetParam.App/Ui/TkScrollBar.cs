using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace SetParam.App.Ui;

/// <summary>
/// 旧版 Tk 滚动条：16px 宽、灰底、两端箭头、3D 凹凸滑块。
/// Avalonia Simple 主题的滚动条太细且是平面，这里自绘，保证和旧版一致。
/// </summary>
public sealed class TkScrollBar : Control
{
    private const double Thickness = 16;
    private const double ArrowSize = 16;

    private static readonly Color Face = Color.FromRgb(0xF0, 0xF0, 0xF0);
    private static readonly Color LightEdge = Colors.White;
    private static readonly Color DarkEdge = Color.FromRgb(0x80, 0x80, 0x80);
    private static readonly Color TrackEdge = Color.FromRgb(0xA0, 0xA0, 0xA0);
    private static readonly Color ThumbFace = Color.FromRgb(0xC0, 0xC0, 0xC0);

    private Orientation _orientation = Orientation.Vertical;
    private double _minimum;
    private double _maximum = 1;
    private double _viewportSize;
    private double _value;
    private double _smallChange = 1;
    private double _largeChange = 10;
    private bool _dragging;
    private double _dragStartValue;
    private double _dragStartPosition;

    public TkScrollBar()
    {
        Focusable = false;
        ClipToBounds = true;
    }

    public Orientation Orientation
    {
        get => _orientation;
        set
        {
            if (_orientation == value)
            {
                return;
            }

            _orientation = value;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    public double Minimum
    {
        get => _minimum;
        set
        {
            _minimum = value;
            Coerce();
            InvalidateVisual();
        }
    }

    public double Maximum
    {
        get => _maximum;
        set
        {
            _maximum = value;
            Coerce();
            InvalidateVisual();
        }
    }

    public double ViewportSize
    {
        get => _viewportSize;
        set
        {
            _viewportSize = value;
            Coerce();
            InvalidateVisual();
        }
    }

    public double Value
    {
        get => _value;
        set
        {
            var coerced = CoerceValue(value);
            if (Math.Abs(coerced - _value) < 1e-9)
            {
                return;
            }

            _value = coerced;
            InvalidateVisual();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public double SmallChange
    {
        get => _smallChange;
        set => _smallChange = Math.Max(value, 0.0001);
    }

    public double LargeChange
    {
        get => _largeChange;
        set => _largeChange = Math.Max(value, 0.0001);
    }

    public event EventHandler? ValueChanged;

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = Orientation == Orientation.Vertical ? Thickness : availableSize.Width;
        var height = Orientation == Orientation.Vertical ? availableSize.Height : Thickness;
        if (double.IsInfinity(width))
        {
            width = Thickness;
        }

        if (double.IsInfinity(height))
        {
            height = Thickness;
        }

        return new Size(width, height);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var face = new SolidColorBrush(Face);
        context.FillRectangle(face, new Rect(Bounds.Size));

        var border = new Pen(new SolidColorBrush(DarkEdge), 1);
        context.DrawRectangle(null, border, new Rect(0.5, 0.5, Math.Max(Bounds.Width - 1, 0), Math.Max(Bounds.Height - 1, 0)));

        if (Orientation == Orientation.Vertical)
        {
            DrawArrow(context, new Rect(0, 0, Bounds.Width, ArrowSize), true);
            DrawArrow(context, new Rect(0, Bounds.Height - ArrowSize, Bounds.Width, ArrowSize), false);
            DrawThumb(context, true);
        }
        else
        {
            DrawArrow(context, new Rect(0, 0, ArrowSize, Bounds.Height), true, horizontal: true);
            DrawArrow(context, new Rect(Bounds.Width - ArrowSize, 0, ArrowSize, Bounds.Height), false, horizontal: true);
            DrawThumb(context, false);
        }
    }

    private void DrawArrow(DrawingContext context, Rect rect, bool up, bool horizontal = false)
    {
        DrawBevel(context, rect);
        var centerX = rect.X + (rect.Width / 2);
        var centerY = rect.Y + (rect.Height / 2);
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            if (!horizontal)
            {
                var dy = up ? -4 : 4;
                g.BeginFigure(new Point(centerX - 4, centerY - dy), true);
                g.LineTo(new Point(centerX + 4, centerY - dy));
                g.LineTo(new Point(centerX, centerY + dy));
            }
            else
            {
                var dx = up ? -4 : 4;
                g.BeginFigure(new Point(centerX - dx, centerY - 4), true);
                g.LineTo(new Point(centerX - dx, centerY + 4));
                g.LineTo(new Point(centerX + dx, centerY));
            }

            g.EndFigure(true);
        }

        context.DrawGeometry(Brushes.Black, null, geometry);
    }

    private void DrawThumb(DrawingContext context, bool vertical)
    {
        var geometry = ThumbRect(vertical);
        if (geometry.Width <= 0 || geometry.Height <= 0)
        {
            return;
        }

        DrawBevel(context, geometry, raised: true);
    }

    private Rect ThumbRect(bool vertical)
    {
        var length = vertical ? Bounds.Height : Bounds.Width;
        var track = Math.Max(length - (ArrowSize * 2), 1);
        var range = Math.Max(Maximum - Minimum, 0);
        var visible = Math.Clamp(ViewportSize, 0, range);
        var thumb = range <= 0 ? track : Math.Max(ArrowSize, track * (visible / range));
        thumb = Math.Min(thumb, track);
        var movable = Math.Max(track - thumb, 1);
        var fraction = range - visible <= 1e-9
            ? 0
            : Math.Clamp((Value - Minimum) / (range - visible), 0, 1);
        var start = ArrowSize + (fraction * movable);
        return vertical
            ? new Rect(0, start, Bounds.Width, thumb)
            : new Rect(start, 0, thumb, Bounds.Height);
    }

    private static void DrawBevel(DrawingContext context, Rect rect, bool raised = true)
    {
        var fill = new SolidColorBrush(raised ? ThumbFace : Face);
        context.FillRectangle(fill, rect);
        var light = new Pen(new SolidColorBrush(raised ? LightEdge : LightEdge), 1);
        var dark = new Pen(new SolidColorBrush(raised ? DarkEdge : DarkEdge), 1);
        context.DrawLine(light, rect.TopLeft, rect.TopRight);
        context.DrawLine(light, rect.TopLeft, rect.BottomLeft);
        context.DrawLine(dark, rect.BottomLeft, rect.BottomRight);
        context.DrawLine(dark, rect.TopRight, rect.BottomRight);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetPosition(this);
        var vertical = Orientation == Orientation.Vertical;
        var length = vertical ? Bounds.Height : Bounds.Width;
        var pos = vertical ? point.Y : point.X;

        if (pos < ArrowSize)
        {
            Value -= SmallChange;
        }
        else if (pos > length - ArrowSize)
        {
            Value += SmallChange;
        }
        else
        {
            var thumb = ThumbRect(vertical);
            var inside = vertical
                ? point.Y >= thumb.Y && point.Y <= thumb.Bottom
                : point.X >= thumb.X && point.X <= thumb.Right;
            if (inside)
            {
                _dragging = true;
                _dragStartValue = Value;
                _dragStartPosition = pos;
                e.Pointer.Capture(this);
            }
            else if (pos < (vertical ? thumb.Y : thumb.X))
            {
                Value -= LargeChange;
            }
            else
            {
                Value += LargeChange;
            }
        }

        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_dragging)
        {
            return;
        }

        var vertical = Orientation == Orientation.Vertical;
        var point = e.GetPosition(this);
        var pos = vertical ? point.Y : point.X;
        var length = vertical ? Bounds.Height : Bounds.Width;
        var track = Math.Max(length - (ArrowSize * 2), 1);
        var range = Math.Max(Maximum - Minimum, 0);
        var visible = Math.Clamp(ViewportSize, 0, range);
        var thumb = range <= 0 ? track : Math.Max(ArrowSize, track * (visible / range));
        var movable = Math.Max(track - thumb, 1);
        var delta = (pos - _dragStartPosition) / movable * Math.Max(range - visible, 0);
        Value = _dragStartValue + delta;
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragging)
        {
            _dragging = false;
            e.Pointer.Capture(null);
        }
    }

    private void Coerce() => _value = CoerceValue(_value);

    private double CoerceValue(double value)
    {
        var max = Math.Max(Maximum - ViewportSize, Minimum);
        return Math.Clamp(value, Minimum, max);
    }
}
