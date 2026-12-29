using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using BorderlessGaming.Logic.Core;

namespace BorderlessGaming.UI
{
    /// <summary>
    ///     Draws a monitor to scale with the game window on it. When interactive, the window can be moved and resized.
    /// </summary>
    public class MonitorPreview : FrameworkElement
    {
        private const double Grip = 14;
        private const double GripReach = 24;

        public static readonly DependencyProperty MonitorProperty = Register(nameof(Monitor), typeof(MonitorChoice), null);
        public static readonly DependencyProperty AreaProperty = Register(nameof(Area), typeof(Area), new Area());
        public static readonly DependencyProperty CaptionProperty = Register(nameof(Caption), typeof(string), null);
        public static readonly DependencyProperty InteractiveProperty = Register(nameof(Interactive), typeof(bool), false);

        private static readonly Brush Desk = Frozen("#24413D"), Bar = Frozen("#0F1F1D"), Bezel = Frozen("#0B1211"),
            Window = Frozen("#E8F6F3"), Fill = Frozen("#6FE0CF"), Ink = Frozen("#14201E"), Handle = Frozen("#0B6B62");

        private Point _from;
        private Area _start;
        private string _mode;
        private bool _snappedToCenter;

        public MonitorChoice Monitor { get => (MonitorChoice) GetValue(MonitorProperty); set => SetValue(MonitorProperty, value); }
        public Area Area { get => (Area) GetValue(AreaProperty); set => SetValue(AreaProperty, value); }
        public string Caption { get => (string) GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }
        public bool Interactive { get => (bool) GetValue(InteractiveProperty); set => SetValue(InteractiveProperty, value); }

        /// <summary>
        ///     Raised when the user moves or resizes the window
        /// </summary>
        public event Action<Area> AreaEdited;

        private double Frame => Interactive ? 8 : 0;
        private double Zoom => (ActualWidth - 2 * Frame) / Monitor.Bounds.Width;

        private static DependencyProperty Register(string name, Type type, object value)
        {
            return DependencyProperty.Register(name, type, typeof(MonitorPreview),
                new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));
        }

        private static Brush Frozen(string color)
        {
            var brush = (Brush) new BrushConverter().ConvertFromString(color);
            brush.Freeze();
            return brush;
        }

        protected override Size MeasureOverride(Size available)
        {
            if (Monitor == null) return new Size();
            var ratio = (double) Monitor.Bounds.Width / Monitor.Bounds.Height;
            var width = double.IsInfinity(available.Width) ? 400 : available.Width;
            if (!double.IsInfinity(available.Height))
            {
                width = Math.Min(width, (available.Height - 2 * Frame) * ratio + 2 * Frame);
            }
            return new Size(Math.Max(0, width), Math.Max(0, (width - 2 * Frame) / ratio + 2 * Frame));
        }

        protected override Size ArrangeOverride(Size final)
        {
            return DesiredSize.Width <= final.Width ? new Size(DesiredSize.Width, DesiredSize.Height) : final;
        }

        private Rect WindowRect()
        {
            return new Rect(Frame + Area.X * Zoom, Frame + Area.Y * Zoom, Math.Max(1, Area.Width * Zoom), Math.Max(1, Area.Height * Zoom));
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (Monitor == null || ActualWidth <= 2 * Frame) return;
            var bounds = Monitor.Bounds;
            var screen = new Rect(Frame, Frame, ActualWidth - 2 * Frame, bounds.Height * Zoom);
            if (Interactive) dc.DrawRoundedRectangle(Bezel, null, new Rect(0, 0, ActualWidth, screen.Height + 2 * Frame), 10, 10);
            dc.PushClip(new RectangleGeometry(screen));
            dc.DrawRectangle(Desk, null, screen);

            var rect = WindowRect();
            if (!Interactive)
            {
                dc.DrawRectangle(Fill, null, rect);
                dc.Pop();
                return;
            }

            // The part of the monitor that the taskbar takes
            var work = Monitor.WorkingArea;
            dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(screen), new RectangleGeometry(new Rect(
                Frame + (work.X - bounds.X) * Zoom, Frame + (work.Y - bounds.Y) * Zoom, work.Width * Zoom, work.Height * Zoom))));
            dc.DrawRectangle(Bar, null, screen);
            dc.Pop();

            var outline = new Pen(Fill, 2);
            dc.DrawRectangle(Window, outline, Rect.Inflate(rect, -1, -1));
            foreach (var corner in Corners(rect, Grip)) dc.DrawRectangle(Handle, null, corner.Rect);

            var name = Text(Caption ?? "", 19, FontWeights.Bold, rect.Width - 2 * Grip);
            var size = Text(Area.Width + " × " + Area.Height, 15, FontWeights.Normal, rect.Width - 2 * Grip);
            var top = rect.Y + (rect.Height - name.Height - size.Height) / 2;
            dc.DrawText(name, new Point(rect.X + Grip, top));
            dc.DrawText(size, new Point(rect.X + Grip, top + name.Height));

            if (_snappedToCenter)
            {
                var x = screen.X + screen.Width / 2;
                dc.DrawLine(new Pen(Handle, 2) { DashStyle = DashStyles.Dash }, new Point(x, screen.Top), new Point(x, screen.Bottom));
            }
            dc.Pop();
            if (IsKeyboardFocused) dc.DrawRoundedRectangle(null, new Pen(Fill, 3), new Rect(1.5, 1.5, ActualWidth - 3, screen.Height + 2 * Frame - 3), 9, 9);
        }

        private FormattedText Text(string text, double size, FontWeight weight, double width)
        {
            return new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal), size, Ink,
                VisualTreeHelper.GetDpi(this).PixelsPerDip)
            {
                MaxTextWidth = Math.Max(1, width), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Center
            };
        }

        private static (string Mode, Rect Rect)[] Corners(Rect r, double size)
        {
            return new[]
            {
                ("lt", new Rect(r.Left, r.Top, size, size)), ("rt", new Rect(r.Right - size, r.Top, size, size)),
                ("lb", new Rect(r.Left, r.Bottom - size, size, size)), ("rb", new Rect(r.Right - size, r.Bottom - size, size, size))
            };
        }

        private string ModeAt(Point p)
        {
            var rect = WindowRect();
            return Corners(rect, GripReach).FirstOrDefault(c => c.Rect.Contains(p)).Mode ?? (rect.Contains(p) ? "move" : null);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if (!Interactive || Monitor == null) return;
            Focus();
            _from = e.GetPosition(this);
            _mode = ModeAt(_from);
            _start = Area;
            if (_mode != null) CaptureMouse();
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!Interactive || Monitor == null) return;
            var p = e.GetPosition(this);
            if (!IsMouseCaptured)
            {
                var mode = ModeAt(p);
                Cursor = mode == null ? null : mode == "move" ? Cursors.SizeAll : mode == "lt" || mode == "rb" ? Cursors.SizeNWSE : Cursors.SizeNESW;
                return;
            }

            int width = Monitor.Bounds.Width, height = Monitor.Bounds.Height;
            double dx = (p.X - _from.X) / Zoom, dy = (p.Y - _from.Y) / Zoom, reach = 10 / Zoom;
            int Near(double value, params int[] targets)
            {
                foreach (var t in targets) if (Math.Abs(value - t) < reach) return t;
                return (int) Math.Round(value);
            }

            var s = _start;
            if (_mode == "move")
            {
                var center = (width - s.Width) / 2;
                var x = Near(s.X + dx, center, 0, width - s.Width);
                var y = Near(s.Y + dy, (height - s.Height) / 2, 0, height - s.Height);
                _snappedToCenter = x == center && s.Width < width;
                AreaEdited?.Invoke(s with { X = x, Y = y });
                InvalidateVisual();
                return;
            }

            int left = s.X, top = s.Y, right = s.X + s.Width, bottom = s.Y + s.Height;
            if (_mode[0] == 'l') left = Math.Clamp(Near(left + dx, 0), 0, Math.Max(0, right - WindowLayout.MinWidth));
            else right = Math.Clamp(Near(right + dx, width), Math.Min(width, left + WindowLayout.MinWidth), width);
            if (_mode[1] == 't') top = Math.Clamp(Near(top + dy, 0), 0, Math.Max(0, bottom - WindowLayout.MinHeight));
            else bottom = Math.Clamp(Near(bottom + dy, height), Math.Min(height, top + WindowLayout.MinHeight), height);
            AreaEdited?.Invoke(new Area(left, top, right - left, bottom - top));
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            ReleaseMouseCapture();
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            _mode = null;
            _snappedToCenter = false;
            InvalidateVisual();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!Interactive || Monitor == null) return;
            var (x, y) = e.Key switch { Key.Left => (-10, 0), Key.Right => (10, 0), Key.Up => (0, -10), Key.Down => (0, 10), _ => (0, 0) };
            if (x == 0 && y == 0) return;
            AreaEdited?.Invoke(Area with { X = Area.X + x, Y = Area.Y + y });
            e.Handled = true;
        }

        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) => InvalidateVisual();
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) => InvalidateVisual();
    }
}
