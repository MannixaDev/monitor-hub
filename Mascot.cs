// Moni-chan, the Kawaii theme's mascot. An original character, drawn in code on a 200 x 240 canvas.
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

enum Mood { Calm, Happy, Worried, Busy }

class Mascot : FrameworkElement
{
    Mood mood; double t = 1, since = 9; DateTime last; readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) };
    public Mascot() { IsHitTestVisible = false; timer.Tick += delegate { var n = DateTime.UtcNow; double dt = Math.Min(0.1, (n - last).TotalSeconds); last = n; t += dt; since += dt; if (mood == Mood.Happy && since > 5) mood = Mood.Calm; InvalidateVisual(); }; }
    public bool Live { set { if (value == timer.IsEnabled) return; last = DateTime.UtcNow; timer.IsEnabled = value; } }
    public Mood Mood { set { mood = value; since = 0; InvalidateVisual(); } }

    static readonly Brush hair = Two("#FFB7D5", "#F58DBB"), hairBack = Two("#F08AB8", "#DB6BA2"), skin = Art.B(Art.A("#FFEADF", 1)), shade = Art.B(Art.A("#F9CDBF", 1)), hood = Two("#FFFFFF", "#E9DEFA"), lilac = Art.B(Art.A("#CDB8F5", 1)), ribbon = Art.B(Art.A("#FF5C97", 1)), blush = Art.B(Art.A("#FF8FAE", 0.55)), iris = Two("#6B2F63", "#E065A8"), socks = Art.B(Art.A("#FFFFFF", 1)), shoe = Art.B(Art.A("#FF7DB0", 1)), mouth = Art.B(Art.A("#D9476F", 1)), screen = Two("#8FE3FF", "#B7A2FF"), shine = Art.B(Art.A("#FFFFFF", 0.65));
    static readonly Pen ink = Art.P(Art.A("#8A3B63", 1), 2.2), thin = Art.P(Art.A("#8A3B63", 1), 1.6), lash = Art.P(Art.A("#5A2348", 1), 3.6);
    static Brush Two(string a, string b) { var g = new LinearGradientBrush(Art.A(a, 1), Art.A(b, 1), 90); g.Freeze(); return g; }
    static readonly Geometry tail = Art.G("M56,74 C28,72 6,104 10,142 C12,168 22,186 40,194 C34,180 40,170 48,160 C58,146 66,120 66,92 Z"), tailLine = Art.G("M46,88 C30,104 24,130 30,160"),
        backHair = Art.G("M42,92 C38,44 66,24 100,24 C134,24 162,44 158,92 C158,118 150,138 138,150 L62,150 C50,138 42,118 42,92 Z"),
        face = Art.G("M53,90 C51,124 74,147 100,147 C126,147 149,124 147,90 C147,60 128,46 100,46 C72,46 53,60 53,90 Z"),
        fringe = Art.G("M46,98 C38,52 64,27 100,27 C136,27 162,52 154,98 C151,88 147,80 141,73 C140,83 137,90 132,95 C131,84 127,75 120,68 C117,80 111,88 102,93 C103,83 101,75 97,68 C91,80 82,89 71,94 C72,86 70,79 66,72 C57,78 50,87 46,98 Z"),
        lockHair = Art.G("M47,90 C42,108 45,126 54,139 C59,126 61,108 59,88 Z"), ear = Art.G("M54,56 C50,36 52,20 58,12 C70,16 82,24 90,34 Z"), earIn = Art.G("M60,46 C58,34 59,26 62,22 C69,25 76,30 80,35 Z"), gloss = Art.G("M66,52 C76,42 90,38 104,38 C92,43 80,49 70,60 Z"),
        body = Art.G("M78,146 C66,152 60,178 58,204 C72,211 128,211 142,204 C140,178 134,152 122,146 Z"), hoodCollar = Art.G("M74,150 C84,162 116,162 126,150 C122,142 78,142 74,150 Z"), arm = Art.G("M74,156 C60,164 54,180 60,192 C66,198 76,196 80,190 L82,170 Z"),
        bow = Art.G("M0,0 C-10,-12 -22,-10 -20,0 C-22,10 -10,12 0,0 C10,-12 22,-10 20,0 C22,10 10,12 0,0 Z"), happyEye = Art.G("M-10,3 C-6,-8 6,-8 10,3"), smile = Art.G("M92,126 C94,137 106,137 108,126 C103,129 97,129 92,126 Z"), sad = Art.G("M94,133 C97,128 103,128 106,133"), drop = Art.G("M0,-9 C5,-1 7,3 5,7 C3,11 -3,11 -5,7 C-7,3 -5,-1 0,-9 Z");

    void Both(DrawingContext dc, Action draw) { draw(); dc.PushTransform(new ScaleTransform(-1, 1, 100, 0)); draw(); dc.Pop(); }

    protected override void OnRender(DrawingContext dc)
    {
        double k = Math.Min(ActualWidth / 200, ActualHeight / 250); if (k <= 0) return; bool happy = mood == Mood.Happy, worried = mood == Mood.Worried;
        double hop = happy && since < 1.6 ? -Math.Abs(Math.Sin(since * 7.5)) * 10 * (1 - since / 1.6) : 0, sway = Math.Sin(t * 1.8), bob = sway * 1.4;
        dc.PushTransform(new TranslateTransform((ActualWidth - 200 * k) / 2, ActualHeight - 240 * k)); dc.PushTransform(new ScaleTransform(k, k));
        dc.DrawEllipse(Art.B(Art.A("#C97AA4", 0.28)), null, new Point(100, 234), 40 + hop, 5); dc.PushTransform(new TranslateTransform(0, hop));
        // Legs and shoes
        foreach (double x in new[] { 86.0, 114.0 }) { dc.DrawRoundedRectangle(skin, thin, new Rect(x - 7, 198, 14, 22), 5, 5); dc.DrawRoundedRectangle(socks, thin, new Rect(x - 7.5, 212, 15, 14), 4, 4); dc.DrawRoundedRectangle(shoe, ink, new Rect(x - 11, 221, 22, 12), 6, 6); }
        dc.PushTransform(new TranslateTransform(0, bob));
        // Twin tails swing from the ribbons
        Both(dc, () => { dc.PushTransform(new RotateTransform(sway * 3 + (happy ? Math.Sin(t * 9) * 4 : 0), 54, 80)); dc.DrawGeometry(hair, ink, tail); dc.DrawGeometry(null, thin, tailLine); dc.Pop(); });
        dc.DrawGeometry(hairBack, ink, backHair);
        // Hoodie, with a little monitor held in front
        dc.DrawGeometry(hood, ink, body); dc.DrawGeometry(lilac, thin, Art.G("M58,198 C72,206 128,206 142,198 L142,204 C128,211 72,211 58,204 Z")); Both(dc, () => dc.DrawGeometry(hood, ink, arm)); dc.DrawGeometry(lilac, thin, hoodCollar);
        double tilt = happy ? Math.Sin(t * 8) * 5 : sway * 1.2; dc.PushTransform(new RotateTransform(tilt, 100, 186)); dc.DrawRoundedRectangle(Art.B(Art.A("#FFFFFF", 1)), ink, new Rect(74, 166, 52, 36), 6, 6); dc.DrawRoundedRectangle(screen, null, new Rect(78.5, 170.5, 43, 27), 3, 3); dc.DrawRoundedRectangle(Art.B(Art.A("#FFFFFF", 1)), thin, new Rect(91, 202, 18, 5), 2, 2); Art.Put(dc, Art.Heart, worried ? Art.B(Art.A("#FFFFFF", 0.6)) : ribbon, 100, 184, 8 + Math.Sin(t * 4), 0); dc.Pop();
        Both(dc, () => dc.DrawEllipse(skin, thin, new Point(73, 187), 6.5, 6.5));
        // Head
        Both(dc, () => { dc.PushTransform(new RotateTransform(Math.Sin(t * 5) > 0.93 ? -5 : worried ? -12 : 0, 72, 46)); dc.DrawGeometry(hair, ink, ear); dc.DrawGeometry(Art.B(Art.A("#FFE1EC", 1)), null, earIn); dc.Pop(); });
        dc.DrawGeometry(skin, ink, face); dc.DrawGeometry(shade, null, Art.G("M56,84 C70,98 130,98 144,84 L142,72 L58,72 Z"));
        Both(dc, () => dc.DrawEllipse(blush, null, new Point(67, 123), 8, 4.5)); Eyes(dc, happy, worried);
        if (worried) dc.DrawGeometry(null, thin, sad); else if (mood == Mood.Busy) dc.DrawEllipse(mouth, thin, new Point(100, 130), 3, 3.4); else dc.DrawGeometry(mouth, thin, smile);
        dc.DrawGeometry(hair, ink, fringe); Both(dc, () => dc.DrawGeometry(hair, thin, lockHair)); dc.DrawGeometry(shine, null, gloss);
        Both(dc, () => { dc.PushTransform(new MatrixTransform(0.78, 0.2, -0.2, 0.78, 50, 74)); dc.DrawGeometry(ribbon, ink, bow); dc.DrawEllipse(ribbon, ink, new Point(0, 0), 4.5, 4.5); dc.Pop(); });
        if (worried) { dc.PushTransform(new TranslateTransform(146, 62 + Math.Sin(t * 2) * 2)); dc.DrawGeometry(Art.B(Art.A("#8FD6FF", 0.95)), thin, drop); dc.Pop(); }
        if (happy) for (int i = 0; i < 3; i++) { double f = (t * 0.6 + i / 3.0) % 1; Art.Put(dc, Art.Heart, Art.B(Art.A("#FF5C97", 1 - f)), 164 + 12 * Math.Sin(f * 6 + i), 70 - f * 60, 5 + 3 * f, 0); }
        dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop();
    }

    void Eyes(DrawingContext dc, bool happy, bool worried)
    {
        double blink = !happy && t % 3.7 < 0.13 ? 0.12 : 1, look = mood == Mood.Busy ? Math.Sin(t * 5) * 2.5 : 0;
        for (int s = 0; s < 2; s++)
        {
            double x = s == 0 ? 78 : 122, side = s == 0 ? -1 : 1;
            if (happy) { dc.PushTransform(new TranslateTransform(x, 109)); dc.DrawGeometry(null, lash, happyEye); dc.Pop(); continue; }
            dc.PushTransform(new ScaleTransform(1, blink, x, 112)); dc.DrawEllipse(Brushes.White, null, new Point(x, 109), 10.5, 13); dc.DrawEllipse(iris, null, new Point(x + look, 110), 8.8, 11.8); dc.DrawEllipse(Art.B(Art.A("#4A1C42", 1)), null, new Point(x + look, 109), 4.2, 6);
            dc.DrawEllipse(Brushes.White, null, new Point(x - 3 + look, 104), 3.6, 4); dc.DrawEllipse(Brushes.White, null, new Point(x + 3.4 + look, 115), 1.9, 2); dc.Pop();
            double up = blink < 1 ? 11 : 0; var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(x - side * 9, 101 + up), false, false); c.QuadraticBezierTo(new Point(x + side * 1, 92 + up), new Point(x + side * 11, 103 + up), true, true); c.LineTo(new Point(x + side * 14, 101 + up), true, true); } dc.DrawGeometry(null, lash, g);
            if (worried) dc.DrawLine(thin, new Point(x - side * 7, 86), new Point(x + side * 8, 91));
        }
    }
}
