using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using vmPing.Probes;

namespace vmPing.Controls
{
    // A small latency graph for a probe card: the recent round-trip times as a line with a soft
    // wash under it, and a short tick at the bottom for each lost ping.
    public class Sparkline : FrameworkElement
    {
        public static readonly DependencyProperty StatisticsProperty = DependencyProperty.Register(
            nameof(Statistics), typeof(PingStatistics), typeof(Sparkline),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnStatisticsChanged));

        public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
            nameof(Stroke), typeof(Brush), typeof(Sparkline),
            new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty LossBrushProperty = DependencyProperty.Register(
            nameof(LossBrush), typeof(Brush), typeof(Sparkline),
            new FrameworkPropertyMetadata(Brushes.Red, FrameworkPropertyMetadataOptions.AffectsRender));

        // The text box the graph lies behind. Where its visible lines reach, the graph fades out,
        // so the two cross as little as possible.
        public static readonly DependencyProperty TextSourceProperty = DependencyProperty.Register(
            nameof(TextSource), typeof(TextBox), typeof(Sparkline),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public TextBox TextSource
        {
            get => (TextBox)GetValue(TextSourceProperty);
            set => SetValue(TextSourceProperty, value);
        }

        public PingStatistics Statistics
        {
            get => (PingStatistics)GetValue(StatisticsProperty);
            set => SetValue(StatisticsProperty, value);
        }

        public Brush Stroke
        {
            get => (Brush)GetValue(StrokeProperty);
            set => SetValue(StrokeProperty, value);
        }

        public Brush LossBrush
        {
            get => (Brush)GetValue(LossBrushProperty);
            set => SetValue(LossBrushProperty, value);
        }

        private bool _isSubscribed;
        private TextBox _watchedBox;

        private void WatchedBox_Changed(object sender, RoutedEventArgs e)
        {
            QueueRedraw();
        }
        private bool _isRedrawQueued;

        public Sparkline()
        {
            // Listen only while on screen, so a removed card isn't kept alive by its statistics.
            Loaded += (s, e) =>
            {
                Subscribe(Statistics);
                _watchedBox = FindTextBox();
                if (_watchedBox != null)
                {
                    _watchedBox.TextChanged += WatchedBox_Changed;
                    _watchedBox.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(WatchedBox_Changed));
                }
            };
            Unloaded += (s, e) =>
            {
                Unsubscribe(Statistics);
                if (_watchedBox != null)
                {
                    _watchedBox.TextChanged -= WatchedBox_Changed;
                    _watchedBox.RemoveHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(WatchedBox_Changed));
                    _watchedBox = null;
                }
            };
        }

        private static void OnStatisticsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            Sparkline sparkline = (Sparkline)d;
            sparkline.Unsubscribe(e.OldValue as PingStatistics);
            if (sparkline.IsLoaded)
            {
                sparkline.Subscribe(e.NewValue as PingStatistics);
            }
        }

        private void Subscribe(PingStatistics statistics)
        {
            if (statistics != null && !_isSubscribed)
            {
                statistics.PropertyChanged += Statistics_PropertyChanged;
                _isSubscribed = true;
                InvalidateVisual();
            }
        }

        private void Unsubscribe(PingStatistics statistics)
        {
            if (statistics != null && _isSubscribed)
            {
                statistics.PropertyChanged -= Statistics_PropertyChanged;
                _isSubscribed = false;
            }
        }

        private void Statistics_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(PingStatistics.HistoryVersion) || _isRedrawQueued)
            {
                return;
            }

            QueueRedraw();
        }

        // Pings arrive on a background thread; drawing happens on the UI thread, after the text has laid out.
        private void QueueRedraw()
        {
            if (_isRedrawQueued)
            {
                return;
            }
            _isRedrawQueued = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _isRedrawQueued = false;
                InvalidateVisual();
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        protected override void OnRender(DrawingContext dc)
        {
            PingStatistics statistics = Statistics;
            double width = ActualWidth;
            double height = ActualHeight;
            if (statistics == null || width <= 0 || height <= 0)
            {
                return;
            }

            long?[] history = statistics.GetHistory();
            if (history.Length == 0)
            {
                return;
            }

            // The newest sample sits at the right edge; older ones step to the left.
            int slots = PingStatistics.HistoryLength;
            double step = width / (slots - 1);
            int offset = slots - history.Length;

            long[] times = history.Where(t => t.HasValue).Select(t => t.Value).ToArray();
            double max = Math.Max(10, times.Length == 0 ? 0 : times.Max() * 1.25);
            double bottom = height - 2;
            double top = 4;

            Point[] points = history
                .Select((t, i) => new { t, x = (offset + i) * step })
                .Where(p => p.t.HasValue)
                .Select(p => new Point(p.x, bottom - (p.t.Value / max) * (bottom - top)))
                .ToArray();

            // Fade the graph out where the text is: faint under the text, full strength past its right edge.
            double textRight = MeasureTextRight();
            bool isMasked = textRight > 0;
            if (isMasked)
            {
                const double ramp = 48;
                double start = Math.Min(textRight, width);
                LinearGradientBrush mask = new LinearGradientBrush
                {
                    MappingMode = BrushMappingMode.Absolute,
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(Math.Max(width, start + ramp), 0)
                };
                double end = mask.EndPoint.X;
                mask.GradientStops.Add(new GradientStop(Color.FromArgb(30, 0, 0, 0), 0));
                mask.GradientStops.Add(new GradientStop(Color.FromArgb(30, 0, 0, 0), start / end));
                mask.GradientStops.Add(new GradientStop(Colors.Black, Math.Min(1, (start + ramp) / end)));
                mask.Freeze();
                dc.PushOpacityMask(mask);
            }

            if (points.Length > 0)
            {
                Brush stroke = Stroke ?? Brushes.Gray;

                // The wash under the line, in the line's color at low opacity.
                if (points.Length > 1 && stroke is SolidColorBrush solid)
                {
                    Color c = solid.Color;
                    Brush wash = new SolidColorBrush(Color.FromArgb(31, c.R, c.G, c.B));
                    wash.Freeze();
                    StreamGeometry area = new StreamGeometry();
                    using (StreamGeometryContext ctx = area.Open())
                    {
                        ctx.BeginFigure(new Point(points[0].X, height), true, true);
                        ctx.PolyLineTo(points, false, false);
                        ctx.LineTo(new Point(points[points.Length - 1].X, height), false, false);
                    }
                    area.Freeze();
                    dc.DrawGeometry(wash, null, area);
                }

                Pen pen = new Pen(stroke, 1.75) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                pen.Freeze();
                if (points.Length == 1)
                {
                    dc.DrawEllipse(stroke, null, points[0], 2, 2);
                }
                else
                {
                    StreamGeometry line = new StreamGeometry();
                    using (StreamGeometryContext ctx = line.Open())
                    {
                        ctx.BeginFigure(points[0], false, false);
                        ctx.PolyLineTo(points.Skip(1).ToArray(), true, true);
                    }
                    line.Freeze();
                    dc.DrawGeometry(null, pen, line);
                }
            }

            // A tick at the bottom for each lost ping.
            Pen lossPen = new Pen(LossBrush ?? Brushes.Red, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            lossPen.Freeze();
            for (int i = 0; i < history.Length; i++)
            {
                if (!history[i].HasValue)
                {
                    double x = (offset + i) * step;
                    dc.DrawLine(lossPen, new Point(x, height - 8), new Point(x, height - 2));
                }
            }

            if (isMasked)
            {
                dc.Pop();
            }
        }

        // The text box given in TextSource, else the one beside the graph in the same panel.
        private TextBox FindTextBox()
        {
            if (TextSource != null)
            {
                return TextSource;
            }
            return (VisualTreeHelper.GetParent(this) as Panel)?.Children.OfType<TextBox>().FirstOrDefault();
        }

        private Typeface _typeface;
        private double _charWidth;
        private double _charWidthFontSize;

        // The right edge of the longest visible line of the text box, in this graph's coordinates.
        // 0 when there is no text box or nothing to measure.
        private double MeasureTextRight()
        {
            TextBox box = FindTextBox();
            if (box == null || !box.IsVisible)
            {
                return 0;
            }

            int count = box.LineCount;
            if (count <= 0)
            {
                return 0;
            }

            // The lines on screen; before the box has laid them out, the last few lines.
            int first = box.GetFirstVisibleLineIndex();
            int last = box.GetLastVisibleLineIndex();
            if (first < 0 || last < first)
            {
                last = count - 1;
                first = Math.Max(0, count - 30);
            }

            int longest = 0;
            for (int i = first; i <= last; i++)
            {
                string line = box.GetLineText(i);
                if (line != null)
                {
                    longest = Math.Max(longest, line.TrimEnd().Length);
                }
            }
            if (longest == 0)
            {
                return 0;
            }

            // The output uses a fixed-width font, so one character's width gives the line's width.
            if (_typeface == null || _charWidthFontSize != box.FontSize ||
                !_typeface.FontFamily.Equals(box.FontFamily))
            {
                _typeface = new Typeface(box.FontFamily, box.FontStyle, box.FontWeight, box.FontStretch);
                _charWidthFontSize = box.FontSize;
                FormattedText sample = new FormattedText("0000000000", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    _typeface, box.FontSize, Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                _charWidth = sample.WidthIncludingTrailingWhitespace / 10;
            }

            // Where the text box starts, seen from here, plus its inner padding.
            Point origin;
            try
            {
                origin = box.TranslatePoint(new Point(0, 0), this);
            }
            catch (InvalidOperationException)
            {
                // Not in the same visual tree (yet): don't fade.
                return 0;
            }
            return origin.X + 6 + longest * _charWidth;
        }
    }
}
