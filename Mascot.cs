// Moni-chan, the Kawaii theme's mascot. One picture per mood (in the art folder); the movement is added here.
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

enum Mood { Calm, Happy, Worried, Busy }

class Mascot : FrameworkElement
{
    Mood mood; double t = 1, since = 9; DateTime last; readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) };
    public Mascot() { IsHitTestVisible = false; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); timer.Tick += delegate { var n = DateTime.UtcNow; double dt = Math.Min(0.1, (n - last).TotalSeconds); last = n; t += dt; since += dt; if (mood == Mood.Happy && since > 5) mood = Mood.Calm; InvalidateVisual(); }; }
    public bool Live { set { if (value == timer.IsEnabled) return; last = DateTime.UtcNow; timer.IsEnabled = value; } }
    public Mood Mood { set { mood = value; since = 0; InvalidateVisual(); } }

    protected override void OnRender(DrawingContext dc)
    {
        bool happy = mood == Mood.Happy, blink = mood == Mood.Calm && t % 3.7 < 0.14;
        var pic = Art.Pic("moni-" + (blink ? Mood.Happy : mood).ToString().ToLowerInvariant()); // the happy picture has closed eyes and the same smile
        double h = ActualHeight - 12, w = h * pic.PixelWidth / pic.PixelHeight; if (h <= 0) return; if (w > ActualWidth) { w = ActualWidth; h = w * pic.PixelHeight / pic.PixelWidth; }
        double x = ActualWidth / 2, floor = ActualHeight, hop = happy && since < 1.6 ? Math.Abs(Math.Sin(since * 7.5)) * 10 * (1 - since / 1.6) : 0;
        double lean = happy && since < 1.6 ? Math.Sin(t * 9) * 2 : mood == Mood.Busy ? Math.Sin(t * 6) * 0.8 : Math.Sin(t * 1.5) * 1.1, breath = 1 + Math.Sin(t * 2.2) * 0.008;
        dc.PushTransform(new TranslateTransform(0, -hop)); dc.PushTransform(new RotateTransform(lean, x, floor)); dc.PushTransform(new ScaleTransform(1, breath, x, floor));
        dc.DrawImage(pic, new Rect(x - w / 2, floor - h, w, h)); dc.Pop(); dc.Pop(); dc.Pop();
        if (happy) for (int i = 0; i < 3; i++) { double f = (t * 0.6 + i / 3.0) % 1; Art.Put(dc, Art.Heart, Art.B(Art.A("#FF5C97", 1 - f)), x + w * 0.44 + 6 * Math.Sin(f * 6 + i), h * 0.34 - f * h * 0.26, 4 + 3 * f, 0); }
    }
}
