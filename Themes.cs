// Monitor Hub's themes: colours, fonts and shapes, the moving backdrops, and the bursts when something happens.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public class Theme
{
    public string Id, Name, Font = "Segoe UI", Head = "Segoe UI", Yay = "", Oops = ""; public bool Dark = true, Slant;
    public CornerRadius R = new CornerRadius(7), CardR = new CornerRadius(12); public string[] Colours;
    public bool Special { get { return Yay != ""; } }

    // The order of every Colours list below.
    public static readonly string[] Keys = { "Bg", "Card", "Line", "Soft", "Hover", "Track", "Ink", "Dim", "Accent", "OnAccent", "GoodBg", "Good", "WarnBg", "Warn", "QuietBg", "Quiet", "Shade", "ScreenOff", "Panel" };
    public static readonly List<Theme> All = new List<Theme>
    {
        new Theme { Id = "auto", Name = "Match Windows" },
        new Theme { Id = "light", Name = "Light", Dark = false, Colours = C("#F4F6F9 #FFFFFF #DCE1E8 #F3F5F8 #0D000000 #C3CAD4 #1B2230 #566070 #2463D6 #FFFFFF #DDF4E6 #17663A #FCEFD2 #7C5205 #E9EDF2 #4B5565 #80101828 #D9DEE6 #FFFFFF") },
        new Theme { Id = "dark", Name = "Dark", Colours = C("#1B1D22 #25282F #363B45 #2D3139 #14FFFFFF #4A505D #F1F3F6 #A9B0BD #5B9DFF #0B1626 #1D3A2C #7FDDA6 #40341A #F2C46B #333842 #B9C0CC #B0000000 #30343D #25282F") },
        new Theme { Id = "overdrive", Name = "Overdrive", Head = "Impact", Slant = true, Font = "Bahnschrift, Segoe UI", R = new CornerRadius(0, 9, 0, 9), CardR = new CornerRadius(0, 22, 0, 22), Yay = "UNLEASHED", Oops = "MISFIRE",
            Colours = C("#0A0C12 #EC141822 #3A4356 #1D2330 #2600E1FF #465067 #EAF2FA #A2AEC2 #00E1FF #04141A #0C3038 #5CEBFF #42210A #FF9A4D #252B38 #B4BFD0 #C0000000 #1A1F2A #141822") },
        new Theme { Id = "kawaii", Name = "Kawaii", Dark = false, Head = "Comic Sans MS", R = new CornerRadius(16), CardR = new CornerRadius(26), Yay = "Yatta!", Oops = "Oh no...",
            Colours = C("#FFF0F6 #F4FFFFFF #F7C6DB #FFF1F7 #14E0559A #F0BCD3 #5A2A48 #85506F #C4347A #FFFFFF #DFF5EA #1C6B4A #FFE9C9 #84500A #F3E3F5 #6B4A78 #80603050 #F3DDE9 #FFFFFF") },
        new Theme { Id = "rgb", Name = "RGB Gaming", Head = "Bahnschrift, Segoe UI", Font = "Bahnschrift, Segoe UI", R = new CornerRadius(5), CardR = new CornerRadius(10), Yay = "GG", Oops = "LAG SPIKE",
            Colours = C("#08080C #F012121A #3C3C50 #1C1C28 #1FFFFFFF #404052 #F4F4FA #A8A8BC #4FE3FF #08080C #10331F #6CF09A #3D3210 #FFD15C #262634 #BCBCD0 #C0000000 #1C1C28 #12121A") },
        new Theme { Id = "synthwave", Name = "Synthwave", Head = "Segoe Script", R = new CornerRadius(4), CardR = new CornerRadius(8), Yay = "Radical!", Oops = "Bummer...",
            Colours = C("#1A0B2E #EA251040 #6B3392 #331654 #1FFF5FB7 #6A3C90 #FBEFFF #CDAFE2 #FF5FB7 #25041A #123C48 #5FF0E0 #4A2A1A #FFC46B #3A1F58 #D9C2EA #C00A0214 #2A1446 #251040") },
        new Theme { Id = "terminal", Name = "Terminal", Head = "Consolas", Font = "Consolas", R = new CornerRadius(0), CardR = new CornerRadius(0), Yay = "> OK_", Oops = "> ERROR_",
            Colours = C("#050A06 #F00A140C #1F5A2E #0E2013 #1F3DFF74 #25552F #A8FFBC #6FCB86 #3DFF74 #03140A #0F3318 #6CFF93 #33290A #FFD75E #12291A #8BD69D #C8000000 #0C1A10 #0A140C") },
        new Theme { Id = "sea", Name = "Deep Sea", Head = "Segoe UI Semibold", R = new CornerRadius(14), CardR = new CornerRadius(20), Yay = "Smooth sailing", Oops = "Rough seas",
            Colours = C("#062236 #E80B3149 #1D5A78 #114159 #1F4FE0D2 #2F6F8D #E9FAFF #A3CBDD #4FE0D2 #03211F #0E4A48 #7FF0DE #4A3420 #FFC98A #1A4A63 #BBD8E6 #C0021420 #0F3A52 #0B3149") }
    };
    static string[] C(string s) { return s.Split(' '); }
    public static Theme Get(string id) { return All.FirstOrDefault(t => t.Id == id) ?? All[0]; }
    public static Theme Real(string id) { var t = Get(id); return t.Id == "auto" ? Get(UI.WindowsIsDark() ? "dark" : "light") : t; }
    public static Theme Now = All[2];
    public Color Colour(string key) { return (Color)ColorConverter.ConvertFromString(Colours[Array.IndexOf(Keys, key)]); }

    public static void Apply(string id)
    {
        var t = Now = Real(id); var r = Application.Current.Resources;
        foreach (var k in Keys) { var b = new SolidColorBrush(t.Colour(k)); b.Freeze(); r[k] = b; }
        r["Dark"] = t.Dark; r["R"] = t.R; r["CardR"] = t.CardR; r["Font"] = new FontFamily(t.Font); r["Head"] = new FontFamily(t.Head); r["HeadStyle"] = t.Slant ? FontStyles.Oblique : FontStyles.Normal; r["HeadWeight"] = t.Head == "Impact" ? FontWeights.Normal : FontWeights.SemiBold;
    }

    // RGB Gaming: the accent and every outline cycle through the colours. All are light enough for dark text on top.
    static readonly Color[] Wheel = new[] { "#FF6B8A", "#FFB03B", "#F4F05A", "#5AF08A", "#4FE3FF", "#97A2FF", "#E58BFF" }.Select(s => (Color)ColorConverter.ConvertFromString(s)).ToArray();
    public static Color Rainbow(double at) { at = (at - Math.Floor(at)) * Wheel.Length; int i = (int)at % Wheel.Length; var a = Wheel[i]; var b = Wheel[(i + 1) % Wheel.Length]; float f = (float)(at - Math.Floor(at)); return Color.FromRgb((byte)(a.R + (b.R - a.R) * f), (byte)(a.G + (b.G - a.G) * f), (byte)(a.B + (b.B - a.B) * f)); }
    public static void Cycle(FrameworkElement on, bool moving)
    {
        on.Resources.Remove("Accent"); on.Resources.Remove("Line"); if (Now.Id != "rgb") return;
        var turn = new RotateTransform(0, 0.5, 0.5); var line = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1), RelativeTransform = turn }; for (int i = 0; i <= 7; i++) line.GradientStops.Add(new GradientStop(Wheel[i % 7], i / 7.0));
        var accent = new SolidColorBrush(Wheel[4]); if (!moving) { on.Resources["Line"] = line; on.Resources["Accent"] = accent; return; }
        var c = new ColorAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(14), RepeatBehavior = RepeatBehavior.Forever }; for (int i = 0; i <= 7; i++) c.KeyFrames.Add(new LinearColorKeyFrame(Wheel[(i + 4) % 7], KeyTime.FromPercent(i / 7.0)));
        var a = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(8)) { RepeatBehavior = RepeatBehavior.Forever }; Timeline.SetDesiredFrameRate(c, 15); Timeline.SetDesiredFrameRate(a, 20);
        accent.BeginAnimation(SolidColorBrush.ColorProperty, c); turn.BeginAnimation(RotateTransform.AngleProperty, a);
        on.Resources["Line"] = line; on.Resources["Accent"] = accent; // last, because WPF locks a still brush as soon as it is used
    }

    // How readable a is on b, from 1 to 21. 4.5 is the usual minimum for text.
    public static double Contrast(Color a, Color b) { double x = Light(a), y = Light(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }
    static double Light(Color c) { Func<byte, double> f = v => { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }; return 0.2126 * f(c.R) + 0.7152 * f(c.G) + 0.0722 * f(c.B); }
    static Color Over(Color a, Color b) { double k = a.A / 255.0; return Color.FromRgb((byte)(a.R * k + b.R * (1 - k)), (byte)(a.G * k + b.G * (1 - k)), (byte)(a.B * k + b.B * (1 - k))); }
    public static List<string> Unreadable()
    {
        var bad = new List<string>();
        foreach (var t in All.Where(x => x.Colours != null))
        {
            if (t.Colours.Length != Keys.Length) { bad.Add(t.Name + " has the wrong number of colours"); continue; }
            Color bg = t.Colour("Bg"), card = Over(t.Colour("Card"), bg), panel = t.Colour("Panel");
            Action<string, Color, double> need = (k, on, min) => { double c = Contrast(t.Colour(k), on); if (c < min) bad.Add(t.Name + ": " + k + " " + c.ToString("0.0")); };
            foreach (var on in new[] { bg, card, panel, t.Colour("Soft") }) { need("Ink", on, 7); need("Dim", on, 4.5); }
            need("Accent", card, 4.5); need("OnAccent", t.Colour("Accent"), 4.5); need("Good", t.Colour("GoodBg"), 4.5); need("Warn", t.Colour("WarnBg"), 4.5); need("Warn", panel, 4.5); need("Quiet", t.Colour("QuietBg"), 4.5); need("Dim", t.Colour("ScreenOff"), 4.5);
            if (t.Id == "rgb") foreach (var w in Wheel) need("OnAccent", w, 7);
        }
        return bad;
    }
}

static class Art
{
    public static Color A(string hex, double a) { var c = (Color)ColorConverter.ConvertFromString(hex); return Color.FromArgb((byte)(a * 255), c.R, c.G, c.B); }
    public static Color A(Color c, double a) { return Color.FromArgb((byte)(Math.Max(0, Math.Min(1, a)) * 255), c.R, c.G, c.B); }
    public static Brush B(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    public static Pen P(Color c, double w) { var p = new Pen(B(c), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
    public static Geometry G(string path) { var g = Geometry.Parse(path); g.Freeze(); return g; }
    public static Geometry Line(IList<Point> p) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(p[0], true, false); c.PolyLineTo(p.Skip(1).ToList(), true, true); } g.Freeze(); return g; }
    // About 1 unit in radius
    public static readonly Geometry Heart = G("M0,0.9 C-1.5,-0.1 -0.9,-1 -0.35,-0.85 C-0.1,-0.8 0,-0.55 0,-0.45 C0,-0.55 0.1,-0.8 0.35,-0.85 C0.9,-1 1.5,-0.1 0,0.9 Z"), Star = G("M0,-1 L0.28,-0.32 L1,-0.28 L0.44,0.18 L0.62,0.9 L0,0.5 L-0.62,0.9 L-0.44,0.18 L-1,-0.28 L-0.28,-0.32 Z"),
        Petal = G("M0,1 C-0.9,0.3 -0.7,-0.7 -0.2,-0.95 L0,-0.7 L0.2,-0.95 C0.7,-0.7 0.9,0.3 0,1 Z");
    public static void Put(DrawingContext dc, Geometry g, Brush b, double x, double y, double size, double turn) { dc.PushTransform(new TranslateTransform(x, y)); dc.PushTransform(new RotateTransform(turn)); dc.PushTransform(new ScaleTransform(size, size)); dc.DrawGeometry(b, null, g); dc.Pop(); dc.Pop(); dc.Pop(); }
    // Pictures from the art folder, built into the app
    static readonly Dictionary<string, BitmapSource> pics = new Dictionary<string, BitmapSource>();
    public static BitmapSource Pic(string name) { BitmapSource p; if (pics.TryGetValue(name, out p)) return p; using (var s = typeof(Art).Assembly.GetManifestResourceStream(name + ".png")) p = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); p.Freeze(); return pics[name] = p; }
    // The same "random" number every time for the same n
    public static double R(int n) { double x = Math.Sin(n * 127.1 + 11.7) * 43758.5453; return x - Math.Floor(x); }
    public static FormattedText Text(string s, string font, double size, Brush b, bool slant) { return new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily(font), slant ? FontStyles.Oblique : FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), size, b, 1.0); }
}

// The scene behind everything. Pauses when the window isn't in use.
class Backdrop : FrameworkElement
{
    double t = 20; DateTime last; readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(50) };
    public Backdrop() { IsHitTestVisible = false; ClipToBounds = true; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); timer.Tick += delegate { var n = DateTime.UtcNow; t += Math.Min(0.1, (n - last).TotalSeconds); last = n; InvalidateVisual(); }; }
    public bool Live { set { bool on = value && Theme.Now.Special; if (on == timer.IsEnabled) return; last = DateTime.UtcNow; timer.IsEnabled = on; } get { return timer.IsEnabled; } }
    static double Wrap(double v) { return v - Math.Floor(v); }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 10 || h < 10) return;
        switch (Theme.Now.Id) { case "overdrive": Overdrive(dc, w, h); break; case "kawaii": Kawaii(dc, w, h); break; case "rgb": Rgb(dc, w, h); break; case "synthwave": Synth(dc, w, h); break; case "terminal": Terminal(dc, w, h); break; case "sea": Sea(dc, w, h); break; }
    }

    static readonly Brush hex = Hex();
    static Brush Hex()
    {
        var d = new GeometryDrawing(null, new Pen(Art.B(Art.A("#8FB8E0", 0.10)), 1), Art.G("M0,12 L14,4 L28,12 L28,28 L14,36 L0,28 Z M14,36 L14,48 M14,0 L14,4"));
        var b = new DrawingBrush(d) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 28, 48), ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 28, 48) }; b.Freeze(); return b;
    }
    static void Glow(DrawingContext dc, Color c, double a, double x, double y, double rx, double ry) { var b = new RadialGradientBrush(Art.A(c, a), Art.A(c, 0)); b.Freeze(); dc.DrawEllipse(b, null, new Point(x, y), rx, ry); }

    void Overdrive(DrawingContext dc, double w, double h)
    {
        Color cy = Art.A("#00E1FF", 1), or = Art.A("#FF7014", 1); double p = 0.5 + 0.5 * Math.Sin(t * 1.6);
        dc.DrawRectangle(hex, null, new Rect(0, 0, w, h)); Glow(dc, or, 0.20 + 0.08 * p, 0, h * 0.62, w * 0.42, h * 0.5); Glow(dc, cy, 0.18 + 0.08 * (1 - p), w, h * 0.45, w * 0.42, h * 0.5);
        for (int i = 0; i < 5; i++) // speed slashes in the corners
        {
            double y = h * 0.30 + i * 22, l = 150 - i * 24; dc.DrawGeometry(Art.B(Art.A(or, 0.55 - i * 0.09)), null, Art.Line(new[] { new Point(0, y), new Point(l, y - 26), new Point(l - 16, y - 16), new Point(0, y + 7) }));
            dc.DrawGeometry(Art.B(Art.A(cy, 0.55 - i * 0.09)), null, Art.Line(new[] { new Point(w, y), new Point(w - l, y - 26), new Point(w - l + 16, y - 16), new Point(w, y + 7) }));
        }
        for (int i = 0; i < 46; i++) { double x = Art.R(i) * w + Math.Sin(t + i) * 14, y = h * (1 - Wrap(Art.R(i + 90) + t * (0.03 + 0.05 * Art.R(i + 40)))), f = y / h; dc.DrawLine(Art.P(Art.A(i % 3 == 0 ? cy : or, 0.75 * f), 1 + Art.R(i + 7) * 1.4), new Point(x, y), new Point(x + 1, y + 7)); }
    }

    void Kawaii(DrawingContext dc, double w, double h)
    {
        var dot = Art.B(Art.A("#FFFFFF", 0.75)); for (int y = 0; y * 44 < h + 44; y++) for (int x = 0; x * 44 < w + 44; x++) dc.DrawEllipse(dot, null, new Point(x * 44 + (y % 2) * 22, y * 44), 6, 6);
        var cloud = Art.B(Art.A("#FFFFFF", 0.85)); var under = Art.B(Art.A("#FFD3E6", 0.8));
        for (int i = 0; i * 74 < w + 120; i++) { double x = i * 74 + Math.Sin(t * 0.4 + i) * 6, r = 44 + 20 * Art.R(i); dc.DrawEllipse(under, null, new Point(x + 30, h - 66), r, r * 0.8); }
        for (int i = 0; i * 62 < w + 120; i++) { double x = i * 62 + Math.Sin(t * 0.5 + i * 2) * 6, r = 40 + 18 * Art.R(i + 9); dc.DrawEllipse(cloud, null, new Point(x, h - 46), r, r * 0.8); }
        for (int i = 0; i < 26; i++) { double y = Wrap(Art.R(i + 60) + t * (0.02 + 0.025 * Art.R(i))) * (h + 40) - 20, x = Wrap(Art.R(i) + t * 0.008) * w + Math.Sin(t * 0.9 + i) * 22; Art.Put(dc, i % 6 == 0 ? Art.Heart : Art.Petal, Art.B(Art.A(i % 2 == 0 ? "#FF9CC6" : "#FFC2DC", 0.8)), x, y, 6 + 4 * Art.R(i + 3), t * 40 * (Art.R(i + 5) - 0.5) + i * 50); }
    }

    void Rgb(DrawingContext dc, double w, double h)
    {
        for (int i = 0; i < 6; i++) { double a = t * (0.14 + 0.05 * i) + i * 1.05; Glow(dc, Theme.Rainbow(i / 6.0 + t * 0.05), 0.26, w * (0.5 + 0.52 * Math.Cos(a)), h * (0.5 + 0.5 * Math.Sin(a * 1.3)), w * 0.32, h * 0.36); }
        for (int e = 0; e < 2; e++)
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; for (int i = 0; i <= 10; i++) b.GradientStops.Add(new GradientStop(Theme.Rainbow(i / 10.0 + (e == 0 ? -1 : 1) * t * 0.16), i / 10.0)); b.Freeze();
            double y = e == 0 ? 0 : h - 4; dc.DrawRectangle(b, null, new Rect(0, y, w, 4)); dc.PushOpacity(0.18); dc.DrawRectangle(b, null, new Rect(0, e == 0 ? 4 : h - 16, w, 12)); dc.Pop();
        }
        for (int i = 0; i < 30; i++) { double x = Art.R(i) * w, y = Art.R(i + 30) * h, k = 0.5 + 0.5 * Math.Sin(t * 2 + i * 1.7); var c = Theme.Rainbow(x / w + t * 0.1); dc.DrawRoundedRectangle(Art.B(Art.A(c, 0.05 + 0.13 * k)), Art.P(Art.A(c, 0.12 + 0.25 * k), 1), new Rect(x, y, 20, 20), 4, 4); }
    }

    void Synth(DrawingContext dc, double w, double h)
    {
        double hz = h * 0.60; var sky = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Art.A("#1A0B2E", 1), 0), new GradientStop(Art.A("#3A1259", 1), 0.62), new GradientStop(Art.A("#8A2A77", 1), 1) }, 90); sky.Freeze(); dc.DrawRectangle(sky, null, new Rect(0, 0, w, hz));
        for (int i = 0; i < 70; i++) dc.DrawEllipse(Art.B(Art.A("#FFFFFF", 0.25 + 0.4 * (0.5 + 0.5 * Math.Sin(t * 1.5 + i)))), null, new Point(Art.R(i) * w, Art.R(i + 80) * hz * 0.8), 1.1, 1.1);
        double r = Math.Min(w, h) * 0.27; var c = new Point(w / 2, hz - r * 0.45); var sun = new LinearGradientBrush(Art.A("#FFD36B", 0.95), Art.A("#FF3D9A", 0.95), 90); sun.Freeze();
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, hz))); Glow(dc, Art.A("#FF5FB7", 1), 0.4, c.X, c.Y, r * 2, r * 2); dc.DrawEllipse(sun, null, c, r, r); var gap = Art.B(Art.A("#4A1766", 1)); for (int i = 0; i < 7; i++) dc.DrawRectangle(gap, null, new Rect(c.X - r, c.Y + r * (-0.05 + i * 0.15), r * 2, 2 + i * 1.5));
        dc.Pop(); var hill = Art.B(Art.A("#220C3C", 1)); var ridge = Art.P(Art.A("#5FF0E0", 0.7), 1.5);
        for (int side = 0; side < 2; side++) { var p = new List<Point>(); for (int i = 0; i <= 8; i++) { double x = i * w * 0.042; p.Add(new Point(side == 0 ? x : w - x, hz - (i % 2 == 0 ? 0.25 : 1) * h * 0.13 * (1 - i / 8.0) * (0.6 + 0.6 * Art.R(i + side * 9)))); } var g = Art.Line(p); var f = p.ToList(); f.Add(new Point(p[8].X, hz)); f.Add(new Point(p[0].X, hz)); dc.DrawGeometry(hill, null, Art.Line(f)); dc.DrawGeometry(null, ridge, g); }
        dc.DrawRectangle(Art.B(Art.A("#14062A", 1)), null, new Rect(0, hz, w, h - hz)); var grid = Art.P(Art.A("#FF5FB7", 0.65), 1.2);
        for (int i = 0; i < 12; i++) { double y = hz + (h - hz) * Math.Pow((i + Wrap(t * 0.7)) / 12, 2.2); dc.DrawLine(grid, new Point(0, y), new Point(w, y)); } for (int i = -16; i <= 16; i++) dc.DrawLine(grid, new Point(w / 2 + i * w * 0.035, hz), new Point(w / 2 + i * w * 0.17, h)); dc.DrawLine(Art.P(Art.A("#5FF0E0", 0.9), 2), new Point(0, hz), new Point(w, hz));
    }

    static readonly Dictionary<string, FormattedText> letters = new Dictionary<string, FormattedText>();
    void Terminal(DrawingContext dc, double w, double h)
    {
        const string set = "01<>[]{}/\\|=+*#$%&HDMIDPVGA";
        for (int col = 0; col * 22 < w; col++)
        {
            double head = Wrap(Art.R(col) + t * (0.05 + 0.07 * Art.R(col + 70))) * (h + 340);
            for (int k = 0; k < 14; k++)
            {
                double y = Math.Floor((head - k * 20) / 20) * 20; if (y < -20 || y > h) continue; char ch = set[(int)(Art.R(col * 31 + (int)(y / 20) + (int)(t * 0.7 + Art.R(col)) * 7) * set.Length)]; int a = k == 0 ? 60 : 36 - k * 2; string key = ch + "" + a;
                FormattedText f; if (!letters.TryGetValue(key, out f)) letters[key] = f = Art.Text(ch.ToString(), "Consolas", 15, Art.B(Color.FromArgb((byte)(a * 2), 61, 255, 116)), false); dc.DrawText(f, new Point(col * 22 + 4, y));
            }
        }
        var line = Art.B(Color.FromArgb(46, 0, 0, 0)); for (double y = 0; y < h; y += 4) dc.DrawRectangle(line, null, new Rect(0, y, w, 1.5));
        double s = Wrap(t * 0.11) * (h + 120) - 120; var sweep = new LinearGradientBrush(Color.FromArgb(0, 61, 255, 116), Color.FromArgb(20, 61, 255, 116), 90); sweep.Freeze(); dc.DrawRectangle(sweep, null, new Rect(0, Math.Max(0, s), w, Math.Max(0, Math.Min(120, s + 120))));
    }

    static readonly string[] Shoal = { "clownfish", "tang", "butterflyfish", "betta", "puffer", "turtle" }; // all face left
    void Sea(DrawingContext dc, double w, double h)
    {
        var water = new LinearGradientBrush(Art.A("#0C4A66", 1), Art.A("#04182A", 1), 90); water.Freeze(); dc.DrawRectangle(water, null, new Rect(0, 0, w, h));
        for (int i = 0; i < 6; i++) { double x = w * (0.04 + i * 0.19) + Math.Sin(t * 0.3 + i) * 30; var ray = new LinearGradientBrush(Art.A("#BFF6FF", 0.13), Art.A("#BFF6FF", 0), 90); ray.Freeze(); dc.DrawGeometry(ray, null, Art.Line(new[] { new Point(x, 0), new Point(x + 46, 0), new Point(x + 150, h * 0.8), new Point(x - 10, h * 0.8) })); }
        var sand = Art.B(Art.A("#0F3A4C", 1)); dc.DrawEllipse(sand, null, new Point(w * 0.25, h - 20), w * 0.5, 80); dc.DrawEllipse(sand, null, new Point(w * 0.8, h - 10), w * 0.5, 80);
        for (int i = 0; i * 34 < w; i++) { if (Art.R(i + 200) < 0.35) continue; double x = i * 34 + 10 * Art.R(i), tall = 60 + 130 * Art.R(i + 20); var p = new List<Point>(); for (int k = 0; k <= 8; k++) p.Add(new Point(x + Math.Sin(t * 1.1 + k * 0.6 + i) * k * 2.4, h - 50 - tall * k / 8)); dc.DrawGeometry(null, Art.P(Art.A(i % 2 == 0 ? "#1E8C7A" : "#2BA58A", 0.75), 6), Art.Line(p)); }
        for (int i = 0; i < 9; i++)
        {
            // Two in three keep to the open water above and below the cards, where they can be seen.
            bool left = i % 2 == 0, turtle = i % 6 == 5; double r = Art.R(i + 11), k = Wrap(Art.R(i) + t * (turtle ? 0.010 : 0.012 + 0.018 * Art.R(i + 4))), lane = (i + i / 3) % 3 == 0 ? 0.82 + 0.07 * r : (i + i / 3) % 3 == 1 ? 0.15 + 0.24 * r : 0.42 + 0.34 * r;
            var pic = Art.Pic(Shoal[i % 6]); double fw = (turtle ? 74 : 42) + 24 * Art.R(i + 2), fh = fw * pic.PixelHeight / pic.PixelWidth, x = (left ? 1 - k : k) * (w + 180) - 90, y = h * lane + Math.Sin(t * 1.4 + i) * 7;
            dc.PushTransform(new ScaleTransform(left ? 1 : -1, 1, x, y)); dc.PushTransform(new RotateTransform(Math.Sin(t * 1.4 + i + 1.2) * 4, x, y)); dc.DrawImage(pic, new Rect(x - fw / 2, y - fh / 2, fw, fh)); dc.Pop(); dc.Pop();
        }
        for (int i = 0; i < 34; i++) { double y = h * (1 - Wrap(Art.R(i + 5) + t * (0.03 + 0.05 * Art.R(i)))), x = Art.R(i + 44) * w + Math.Sin(t * 1.7 + i) * 9, r = 2 + 6 * Art.R(i + 9); dc.DrawEllipse(Art.B(Art.A("#DFFBFF", 0.10)), Art.P(Art.A("#DFFBFF", 0.5), 1), new Point(x, y), r, r); }
    }
}

// Bursts on top of everything: when a change lands, and small ones on each click. Never blocks the mouse.
class Fx : FrameworkElement
{
    class Bit { public double X, Y, Vx, Vy, Life, Max, Size, Turn, Spin; public Color C; public int Kind; }
    class Ring { public Point At; public double T, Size; public Color C; }
    class Bolt { public Point A, B; public double Life; public int Seed; public Color C; }
    readonly List<Bit> bits = new List<Bit>(); readonly List<Ring> rings = new List<Ring>(); readonly List<Bolt> bolts = new List<Bolt>(); readonly Random rnd = new Random();
    string banner; double bannerT = 9; bool bad, running; TimeSpan last;
    public Fx() { IsHitTestVisible = false; ClipToBounds = true; }
    public bool Playing { get { return bits.Count > 0 || rings.Count > 0 || bolts.Count > 0 || bannerT < 2; } }

    static string[] Palette(string id) { switch (id) { case "overdrive": return new[] { "#00E1FF", "#FF7014", "#FFFFFF" }; case "kawaii": return new[] { "#FF7DB4", "#FFB3D4", "#FFD76E", "#B7A2FF", "#8FE3C8" }; case "synthwave": return new[] { "#FF5FB7", "#5FF0E0", "#FFD36B" }; case "terminal": return new[] { "#3DFF74", "#A8FFBC" }; case "sea": return new[] { "#DFFBFF", "#4FE0D2" }; default: return new[] { "#FF6B8A", "#FFB03B", "#F4F05A", "#5AF08A", "#4FE3FF", "#97A2FF", "#E58BFF" }; } }

    public void Click(Point at) { if (!Theme.Now.Special) return; Spray(at, 12, 190); Start(); }
    public void Land(bool trouble, IEnumerable<Point> spots)
    {
        var t = Theme.Now; if (!t.Special) return; bad = trouble; banner = trouble ? t.Oops : t.Yay; bannerT = 0; var c = trouble ? t.Colour("Warn") : t.Id == "rgb" ? Theme.Rainbow(rnd.NextDouble()) : t.Colour("Accent"); var l = spots.ToList(); if (l.Count == 0) l.Add(new Point(ActualWidth / 2, ActualHeight * 0.3));
        foreach (var p in l) { Spray(p, trouble ? 24 : 70, 420); rings.Add(new Ring { At = p, C = c, Size = 420 }); if (!trouble) rings.Add(new Ring { At = p, C = Colors.White, Size = 260 }); }
        if (t.Id == "overdrive" && !trouble) foreach (var p in l) for (int i = 0; i < 3; i++) bolts.Add(new Bolt { A = new Point(ActualWidth * (0.15 + 0.35 * i), -10), B = p, Life = 0.5 + 0.1 * i, Seed = rnd.Next(), C = i == 1 ? Art.A("#FF7014", 1) : Art.A("#00E1FF", 1) });
        Start();
    }
    void Spray(Point at, int n, double speed)
    {
        var t = Theme.Now; var pal = bad && speed > 200 ? new[] { t.Id == "kawaii" ? "#7FB8F0" : t.Colours[13] } : Palette(t.Id); if (bits.Count > 420) return;
        for (int i = 0; i < n; i++)
        {
            double a = rnd.NextDouble() * 6.283, v = speed * (0.2 + 0.8 * rnd.NextDouble()), life = 0.5 + 0.9 * rnd.NextDouble();
            bits.Add(new Bit { X = at.X, Y = at.Y, Vx = Math.Cos(a) * v, Vy = Math.Sin(a) * v - 60, Life = life, Max = life, Size = 3 + 6 * rnd.NextDouble(), Turn = rnd.Next(360), Spin = rnd.Next(-300, 300), C = Art.A(pal[rnd.Next(pal.Length)], 1), Kind = rnd.Next(3) });
        }
    }
    void Start() { if (running) return; running = true; last = TimeSpan.Zero; CompositionTarget.Rendering += Frame; }
    public void Stop() { bits.Clear(); rings.Clear(); bolts.Clear(); bannerT = 9; if (running) { running = false; CompositionTarget.Rendering -= Frame; } InvalidateVisual(); }
    public void Stop2() { if (running) { running = false; CompositionTarget.Rendering -= Frame; } } // hold still for a picture
    void Frame(object o, EventArgs e) { var n = ((RenderingEventArgs)e).RenderingTime; if (last == TimeSpan.Zero) last = n; double dt = (n - last).TotalSeconds; if (dt <= 0) return; last = n; Step(Math.Min(dt, 0.05)); if (!Playing) Stop(); }
    public void Step(double dt)
    {
        double g = Theme.Now.Id == "sea" ? -160 : Theme.Now.Id == "kawaii" ? 130 : 420; bannerT += dt;
        foreach (var b in bits) { b.Life -= dt; b.X += b.Vx * dt; b.Y += b.Vy * dt; b.Vy += g * dt; b.Vx *= Math.Exp(-dt * 1.6); b.Turn += b.Spin * dt; } bits.RemoveAll(b => b.Life <= 0);
        foreach (var r in rings) r.T += dt * 1.5; rings.RemoveAll(r => r.T >= 1); foreach (var b in bolts) { b.Life -= dt; if (rnd.Next(4) == 0) b.Seed = rnd.Next(); } bolts.RemoveAll(b => b.Life <= 0); InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var t = Theme.Now; double w = ActualWidth, h = ActualHeight; if (!t.Special || w < 10) return;
        foreach (var r in rings) { double s = r.Size * (1 - Math.Pow(1 - r.T, 2.4)); dc.DrawEllipse(null, Art.P(Art.A(r.C, 0.18 * (1 - r.T)), 20 * (1 - r.T) + 1), r.At, s, s); dc.DrawEllipse(null, Art.P(Art.A(r.C, 0.8 * (1 - r.T)), 3), r.At, s, s); }
        foreach (var b in bolts)
        {
            var r = new Random(b.Seed); var p = new List<Point> { b.A }; for (int i = 1; i < 14; i++) p.Add(new Point(b.A.X + (b.B.X - b.A.X) * i / 14 + (r.NextDouble() - 0.5) * 46, b.A.Y + (b.B.Y - b.A.Y) * i / 14 + (r.NextDouble() - 0.5) * 26)); p.Add(b.B); var g = Art.Line(p); double a = Math.Min(1, b.Life * 3);
            dc.DrawGeometry(null, Art.P(Art.A(b.C, 0.16 * a), 20), g); dc.DrawGeometry(null, Art.P(Art.A(b.C, 0.65 * a), 7), g); dc.DrawGeometry(null, Art.P(Art.A(Colors.White, a), 2.5), g);
        }
        foreach (var b in bits)
        {
            double a = Math.Min(1, b.Life / b.Max * 1.6); var c = Art.B(Art.A(b.C, a));
            switch (t.Id)
            {
                case "overdrive": dc.DrawLine(Art.P(Art.A(b.C, a), b.Size * 0.35), new Point(b.X, b.Y), new Point(b.X - b.Vx * 0.04, b.Y - b.Vy * 0.04)); break;
                case "kawaii": Art.Put(dc, b.Kind == 0 ? Art.Heart : b.Kind == 1 ? Art.Star : Art.Petal, c, b.X, b.Y, b.Size * 1.3, b.Turn * 0.3); break;
                case "synthwave": Art.Put(dc, b.Kind == 0 ? Art.Star : Art.G("M0,-1 L0.9,0.7 L-0.9,0.7 Z"), c, b.X, b.Y, b.Size, b.Turn); break;
                case "terminal": dc.PushOpacity(a); dc.DrawText(Art.Text(b.Kind == 0 ? "0" : b.Kind == 1 ? "1" : "#", "Consolas", 9 + b.Size, Art.B(b.C), false), new Point(b.X, b.Y)); dc.Pop(); break;
                case "sea": dc.DrawEllipse(Art.B(Art.A(b.C, a * 0.2)), Art.P(Art.A(b.C, a), 1.3), new Point(b.X, b.Y), b.Size, b.Size); break;
                default: dc.PushTransform(new RotateTransform(b.Turn, b.X, b.Y)); dc.DrawRectangle(c, null, new Rect(b.X - b.Size / 2, b.Y - b.Size / 2, b.Size, b.Size)); dc.Pop(); break;
            }
        }
        if (bannerT < 1.8 && !string.IsNullOrEmpty(banner))
        {
            // Along the top, clear of any question in the middle.
            double a = bannerT > 1.4 ? (1.8 - bannerT) / 0.4 : 1, grow = bannerT < 0.16 ? 1.8 - 0.8 * bannerT / 0.16 : 1, y = 64; var c = bad ? t.Colour("Warn") : t.Id == "rgb" ? Theme.Rainbow(bannerT * 0.6) : t.Colour("Accent");
            dc.PushOpacity(a); dc.DrawRectangle(Art.B(Art.A(t.Colour("Panel"), 0.94)), null, new Rect(0, y - 44, w, 88)); dc.DrawRectangle(Art.B(c), null, new Rect(0, y - 46, w, 3)); dc.DrawRectangle(Art.B(c), null, new Rect(0, y + 43, w, 3));
            dc.PushTransform(new ScaleTransform(grow, grow, w / 2, y)); var f = Art.Text(banner, t.Head, 50, Art.B(c), t.Slant); dc.DrawText(f, new Point(w / 2 - f.Width / 2, y - f.Height / 2)); dc.Pop(); dc.Pop();
        }
    }
}
