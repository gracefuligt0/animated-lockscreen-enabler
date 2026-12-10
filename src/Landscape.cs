using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Afterglow
{
    internal sealed class Landscape : FrameworkElement
    {
        private readonly Stopwatch clock = new Stopwatch();
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        private readonly Point[] stars = new Point[95];
        private readonly DrawingGroup sky = new DrawingGroup();
        private readonly DrawingGroup[] ridges = new DrawingGroup[4];

        internal Landscape()
        {
            ClipToBounds = true;
            var random = new Random(871);
            for (int i = 0; i < stars.Length; i++)
                stars[i] = new Point(random.NextDouble() * 1400 - 200, random.NextDouble() * 285);
            using (var d = sky.Open())
            {
                var dusk = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                dusk.GradientStops.Add(new GradientStop(Color.FromRgb(19, 19, 52), 0));
                dusk.GradientStops.Add(new GradientStop(Color.FromRgb(84, 61, 124), .45));
                dusk.GradientStops.Add(new GradientStop(Color.FromRgb(226, 148, 155), .76));
                dusk.GradientStops.Add(new GradientStop(Color.FromRgb(246, 182, 156), 1));
                d.DrawRectangle(dusk, null, new Rect(-200, 0, 1400, 500));
                var glow = new RadialGradientBrush(Color.FromArgb(115, 255, 202, 176), Colors.Transparent);
                var moon = new Point(708, 202);
                d.DrawEllipse(glow, null, moon, 136, 136);
                d.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 226, 200)), null, moon, 32, 32);
                for (int i = 0; i < stars.Length; i++)
                {
                    double radius = .5 + random.NextDouble() * .9;
                    d.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)random.Next(55, 181), 255, 242, 229)),
                        null, stars[i], radius, radius);
                }
            }
            sky.Freeze();
            Color[] colors = { Color.FromRgb(155, 112, 148), Color.FromRgb(104, 80, 123),
                Color.FromRgb(66, 52, 91), Color.FromRgb(39, 34, 63) };
            for (int i = 0; i < ridges.Length; i++)
            {
                var ridge = new StreamGeometry();
                using (var g = ridge.Open())
                {
                    g.BeginFigure(new Point(-200, 540), true, true);
                    for (int x = -200; x <= 1200; x += 5)
                    {
                        double y = 282 + i * 46 + 29 * Math.Sin(x * .009 + i * 2.3)
                            + 16 * Math.Sin(x * .016 - i * 2) + 5 * Math.Sin(x * .055 + i)
                            + random.NextDouble() * (2 + i);
                        g.LineTo(new Point(x, y), true, false);
                    }
                    g.LineTo(new Point(1200, 540), true, false);
                }
                ridges[i] = new DrawingGroup();
                using (var d = ridges[i].Open()) d.DrawGeometry(new SolidColorBrush(colors[i]), null, ridge);
                ridges[i].Freeze();
            }
            timer.Tick += delegate { InvalidateVisual(); };
            Loaded += delegate { timer.Start(); clock.Start(); };
            Unloaded += delegate { timer.Stop(); clock.Stop(); };
        }

        protected override void OnRender(DrawingContext d)
        {
            double scale = Math.Max(ActualWidth / 1000, ActualHeight / 500);
            if (scale <= 0) return;
            d.PushTransform(new TranslateTransform((ActualWidth - scale * 1000) / 2, (ActualHeight - scale * 500) / 2));
            d.PushTransform(new ScaleTransform(scale, scale));
            d.DrawDrawing(sky);
            double t = clock.Elapsed.TotalSeconds;
            for (int i = 0; i < ridges.Length; i++)
            {
                d.PushTransform(new TranslateTransform(Math.Sin(t * .055 + i) * (7 + i * 6), 0));
                d.DrawDrawing(ridges[i]);
                d.Pop();
            }
            d.Pop();
            d.Pop();
        }
    }
}
