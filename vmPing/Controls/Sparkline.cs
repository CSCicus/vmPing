using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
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
        private bool _isRedrawQueued;

        public Sparkline()
        {
            // Listen only while on screen, so a removed card isn't kept alive by its statistics.
            Loaded += (s, e) => Subscribe(Statistics);
            Unloaded += (s, e) => Unsubscribe(Statistics);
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

            // Pings arrive on a background thread; drawing happens on the UI thread.
            _isRedrawQueued = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _isRedrawQueued = false;
                InvalidateVisual();
            }));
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
        }
    }
}
