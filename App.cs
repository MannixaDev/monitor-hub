// Monitor Hub's window, tray icon and start-up.
//   (no arguments)   open the window          --tray   start hidden by the clock
//   --demo           pretend monitors          --quit   exit the copy that is running
//   For testing: --selftest <file>   --check <file> (reads the real monitors, changes nothing)
//                --shot <png> <scene> <light|dark>   --uitest <file>   --icon <file>
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2", FrameworkDisplayName = ".NET Framework 4.7.2")]
[assembly: AssemblyTitle("Monitor Hub")]
[assembly: AssemblyProduct("Monitor Hub")]
[assembly: AssemblyVersion("1.3.0.0")]

static class UI
{
    public const string App = "Monitor Hub";
    static readonly FontFamily Glyphs = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

    public static bool WindowsIsDark()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) return k != null && k.GetValue("AppsUseLightTheme") is int && (int)k.GetValue("AppsUseLightTheme") == 0;
    }
    public static T Col<T>(this T e, string brush) where T : FrameworkElement
    {
        e.SetResourceReference(e is TextBlock ? TextBlock.ForegroundProperty : e is Border ? Border.BackgroundProperty : Shape.FillProperty, brush); return e;
    }
    public static TextBlock Text(string s, double size = 14, string brush = "Ink", bool bold = false) { return new TextBlock { Text = s, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal }.Col(brush); }
    public static TextBlock Glyph(string code, double size = 16) { var t = new TextBlock { Text = code, FontFamily = Glyphs, FontSize = size, VerticalAlignment = VerticalAlignment.Center }; t.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("(TextElement.Foreground)") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Control), 1) }); return t; }
    static TextBlock Follow(string s) { var t = new TextBlock { Text = s, VerticalAlignment = VerticalAlignment.Center }; t.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Control), 1) }); return t; }
    public static object Label(string s, string glyph = null)
    {
        if (glyph == null) return Follow(s);
        var p = new StackPanel { Orientation = Orientation.Horizontal }; var g = Follow(glyph); g.FontFamily = Glyphs; g.Margin = new Thickness(0, 0, s == "" ? 0 : 8, 0); if (s == "") g.FontSize = 16; p.Children.Add(g);
        if (s != "") p.Children.Add(Follow(s)); return p;
    }
    public static Button Btn(string style, string text, string glyph, string name, Action click)
    {
        var b = new Button { Content = Label(text, glyph) }; b.SetResourceReference(FrameworkElement.StyleProperty, style); AutomationProperties.SetName(b, name ?? text);
        if (name != null && name != text) b.ToolTip = name; b.Click += delegate { click(); }; return b;
    }
    public static TextBlock Heading(string s, double size) { var t = Text(s, size, "Ink", true); t.SetResourceReference(TextBlock.FontFamilyProperty, "Head"); t.SetResourceReference(TextBlock.FontStyleProperty, "HeadStyle"); t.SetResourceReference(TextBlock.FontWeightProperty, "HeadWeight"); return t; }
    public static T Pad<T>(this T e, double l, double t, double r, double b) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
    public static StackPanel Stack(params UIElement[] kids) { var p = new StackPanel(); foreach (var k in kids) p.Children.Add(k); return p; }
    public static StackPanel Row(params UIElement[] kids) { var p = Stack(kids); p.Orientation = Orientation.Horizontal; return p; }

    // The logo: a big and a small screen. 32 x 32 units.
    public static void Logo(DrawingContext dc)
    {
        var tile = new LinearGradientBrush(Color.FromRgb(74, 144, 255), Color.FromRgb(38, 88, 214), 60);
        dc.DrawRoundedRectangle(tile, null, new Rect(1, 1, 30, 30), 7, 7);
        dc.DrawRoundedRectangle(Brushes.White, null, new Rect(6, 8, 15, 11), 2, 2); dc.DrawRectangle(Brushes.White, null, new Rect(12, 19, 3, 3)); dc.DrawRoundedRectangle(Brushes.White, null, new Rect(9, 21.5, 9, 2), 1, 1);
        dc.DrawRoundedRectangle(tile, null, new Rect(17.5, 11.5, 11, 14), 2.5, 2.5); dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(190, 216, 255)), null, new Rect(19, 13, 8, 11), 1.5, 1.5);
    }
    public static BitmapSource LogoImage(int size)
    {
        var v = new DrawingVisual(); using (var dc = v.RenderOpen()) { dc.PushTransform(new ScaleTransform(size / 32.0, size / 32.0)); Logo(dc); }
        var b = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
    }
}

// The picture of the desk at the top of the window.
class DeskMap : FrameworkElement
{
    public List<Screen> Screens = new List<Screen>(); public event Action<int> Picked;
    readonly List<Rect> spots = new List<Rect>();
    public DeskMap() { Cursor = Cursors.Hand; SetResourceReference(TagProperty, "Bg"); }
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e) { base.OnPropertyChanged(e); if (e.Property == TagProperty) InvalidateVisual(); }
    Brush Get(string n) { return (Brush)FindResource(n); }
    static Size Shape(Place p) { bool tall = p.Rotation == 2 || p.Rotation == 4; return tall ? new Size(Math.Min(p.W, p.H), Math.Max(p.W, p.H)) : new Size(p.W, p.H); }
    protected override void OnRender(DrawingContext dc)
    {
        spots.Clear(); dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); if (Screens.Count == 0 || ActualWidth < 50) return;
        double x0 = Screens.Min(s => s.Seat.X), y0 = Screens.Min(s => s.Seat.Y), w = Screens.Max(s => s.Seat.X + Shape(s.Seat).Width) - x0, h = Screens.Max(s => s.Seat.Y + Shape(s.Seat).Height) - y0;
        double k = Math.Min((ActualWidth - 20) / w, (ActualHeight - 30) / h); k = Math.Min(k, 0.115); double ox = (ActualWidth - w * k) / 2, oy = (ActualHeight - h * k) / 2;
        for (int i = 0; i < Screens.Count; i++)
        {
            var s = Screens[i]; var z = Shape(s.Seat); var r = new Rect(ox + (s.Seat.X - x0) * k + 3, oy + (s.Seat.Y - y0) * k + 3, Math.Max(12, z.Width * k - 6), Math.Max(12, z.Height * k - 6)); spots.Add(r);
            string fill = !s.Active ? "ScreenOff" : s.ShowsPc ? "Accent" : "WarnBg", ink = !s.Active ? "Dim" : s.ShowsPc ? "OnAccent" : "Warn";
            var pen = new Pen(Get(s.Active && s.ShowsPc ? "Accent" : s.Active ? "Warn" : "Track"), 1.5); if (!s.Active) pen.DashStyle = new DashStyle(new double[] { 4, 3 }, 0);
            double round = Math.Min(20, Theme.Now.R.TopRight);
            if (Theme.Now.Id == "kawaii") foreach (int side in new[] { -1, 1 }) { double ex = r.X + r.Width / 2 + side * r.Width * 0.3, e = Math.Min(16, r.Width * 0.12); dc.DrawGeometry(Get(fill), pen, Art.Line(new[] { new Point(ex - e, r.Y + 5), new Point(ex + side * e * 0.5, r.Y - e * 0.95), new Point(ex + e, r.Y + 5) })); }
            if (Theme.Now.Id == "overdrive") foreach (int side in new[] { -1, 1 }) { double ex = side < 0 ? r.X : r.Right; dc.DrawGeometry(pen.Brush, null, Art.Line(new[] { new Point(ex, r.Y + 26), new Point(ex + side * 9, r.Y - 9), new Point(ex - side * 26, r.Y) })); }
            dc.DrawRoundedRectangle(Get(fill), pen, r, round, round);
            string state = !s.Active ? "Off" : s.ShowsPc ? "This PC" : Words.Input(s.Input, s.Inputs);
            bool room = r.Height > 58 && r.Width > 70; Put(dc, (i + 1).ToString(), room ? 24 : 18, ink, r, room ? -11 : 0); if (room) Put(dc, state, 12, ink, r, 15);
        }
    }
    void Put(DrawingContext dc, string s, double size, string ink, Rect r, double dy)
    {
        var f = new FormattedText(s, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(new FontFamily(Theme.Now.Font), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, Get(ink), VisualTreeHelper.GetDpi(this).PixelsPerDip) { MaxTextWidth = Math.Max(10, r.Width - 6), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center };
        dc.DrawText(f, new Point(r.X + 3, r.Y + r.Height / 2 - f.Height / 2 + dy));
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { int i = spots.FindIndex(r => r.Contains(e.GetPosition(this))); if (i >= 0 && Picked != null) Picked(i); }
}

// Icon, slider and percentage. Sends changes while dragging, then checks the monitor really changed.
class DialRow : Grid
{
    public readonly Slider Slider = new Slider(); public bool Pumping;
    readonly TextBlock value = UI.Text("", 13, "Dim"); bool quiet; int max = 100; int? pending;
    readonly Func<int, bool> send; readonly Func<int> read; readonly Action<bool> done;
    public DialRow(string glyph, string name, Func<int, bool> send, Func<int> read, Action<bool> done)
    {
        this.send = send; this.read = read; this.done = done; Margin = new Thickness(0, 3, 0, 3); ToolTip = name;
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) }); ColumnDefinitions.Add(new ColumnDefinition()); ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
        var g = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 16, VerticalAlignment = VerticalAlignment.Center }.Col("Dim");
        SetColumn(Slider, 1); SetColumn(value, 2); value.TextAlignment = TextAlignment.Right; value.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(Slider, name);
        Children.Add(g); Children.Add(Slider); Children.Add(value);
        Slider.ValueChanged += delegate { value.Text = Math.Round(Slider.Value) + "%"; if (quiet) return; pending = (int)Math.Round(Slider.Value * max / 100); if (!Pumping) Pump(); };
    }
    public void Show(int v, int top) { if (Pumping) return; max = Math.Max(1, top); quiet = true; Slider.Value = v * 100.0 / max; value.Text = Math.Round(Slider.Value) + "%"; quiet = false; }
    async void Pump()
    {
        Pumping = true; int last = 0, got = -1; bool sent = true;
        try
        {
            while (pending != null)
            {
                while (pending != null) { last = pending.Value; pending = null; int v = last; sent = await Task.Run(() => send(v)); }
                await Task.Delay(400); if (pending == null) got = await Task.Run(read);
            }
        }
        catch (Exception) { sent = false; }
        Pumping = false; bool ok = sent && got >= 0 && Math.Abs(got - last) <= Math.Max(1, max * 3 / 100);
        if (!ok && got >= 0) Show(got, max);
        done(ok);
    }
}

class Card : Border
{
    public readonly string Path; public Screen S; public readonly Dictionary<Dial, DialRow> Dials = new Dictionary<Dial, DialRow>();
    readonly HubWindow hub; readonly TextBlock number = UI.Text("", 13, "Accent", true), name = UI.Heading("", 16), sub = UI.Text("", 12, "Dim"), pillText = UI.Text("", 12, "Ink", true), note = UI.Text("", 12.5, "Dim");
    readonly Border pill = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 2, 9, 3), HorizontalAlignment = HorizontalAlignment.Left };
    public readonly CheckBox Power = new CheckBox(); public readonly WrapPanel Inputs = new WrapPanel(); readonly StackPanel inputBox, dialBox = new StackPanel(); public readonly Button Fix; readonly Button mine; bool quiet;

    public Card(HubWindow hub, Screen s)
    {
        this.hub = hub; Path = s.Path; Width = 312; Margin = new Thickness(8); Padding = new Thickness(18, 16, 18, 14); SetResourceReference(CornerRadiusProperty, "CardR"); BorderThickness = new Thickness(1); this.Col("Card"); SetResourceReference(BorderBrushProperty, "Line");
        Power.SetResourceReference(StyleProperty, "Switch"); Power.VerticalAlignment = VerticalAlignment.Top; name.TextTrimming = TextTrimming.CharacterEllipsis; name.TextWrapping = TextWrapping.NoWrap; name.MaxWidth = 158;
        Power.Click += delegate { bool on = Power.IsChecked == true; Power.IsChecked = !on; hub.Power(S, on); };
        var badge = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(7), Child = number, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top }.Col("Soft"); number.HorizontalAlignment = HorizontalAlignment.Center; number.VerticalAlignment = VerticalAlignment.Center;
        var pen = UI.Btn("Icon", "", "\uE70F", "Rename", () => hub.Rename(S)); pen.Padding = new Thickness(5, 2, 5, 2); pen.LayoutTransform = new ScaleTransform(0.8, 0.8);
        var head = new DockPanel(); DockPanel.SetDock(Power, Dock.Right); DockPanel.SetDock(badge, Dock.Left); head.Children.Add(Power); head.Children.Add(badge); head.Children.Add(UI.Stack(UI.Row(name, pen), sub));
        pill.Child = pillText; pill.Margin = new Thickness(0, 12, 0, 4);
        inputBox = UI.Stack(UI.Text("Input", 12.5, "Dim").Pad(0, 8, 0, 6), Inputs);
        Fix = UI.Btn("Link", "How to fix this", null, "How to fix this", () => hub.ShowFix(S)); mine = UI.Btn("Link", "Actually, this is my PC", null, "Actually, this is my PC", () => hub.Mine(S));
        Child = UI.Stack(head, pill, inputBox, dialBox, note.Pad(0, 8, 0, 0), Fix, mine);
    }

    public void Show(Screen s, int n, bool busy)
    {
        S = s; var v = Verdict.Of(s); number.Text = n.ToString(); name.Text = s.Name; name.ToolTip = s.Name;
        sub.Text = (s.Name.StartsWith(s.Product) ? "" : s.Product + "  ·  ") + (s.Active ? s.At.W + " × " + s.At.H + (s.Primary ? "  ·  Main" : "") : "Not in use");
        quiet = true; Power.IsChecked = s.Active; Power.IsEnabled = !busy; AutomationProperties.SetName(Power, s.Name + " on or off"); Power.ToolTip = s.Active ? "Turn off for this PC" : "Turn on";
        pillText.Text = v.Label; string t = v.Tone == Tone.Good ? "Good" : v.Tone == Tone.Some ? "Warn" : "Quiet"; pill.Col(t + "Bg"); pillText.Col(t);
        bool other = s.Active && !s.ShowsPc;
        note.Text = other ? "Showing another device on " + Words.Input(s.Input, s.Inputs) + "." + (v.Note == "" ? "" : " " + v.Note) : v.Note;
        note.Visibility = Vis(note.Text != ""); Fix.Visibility = Vis(v.CanFix); mine.Visibility = Vis(other);
        inputBox.Visibility = Vis(s.Active && s.Inputs.Count > 1);
        if (Inputs.Children.Count != s.Inputs.Count || Inputs.Children.Cast<RadioButton>().Where((b, i) => (byte)b.Tag != s.Inputs[i]).Any())
        {
            Inputs.Children.Clear();
            foreach (byte code in s.Inputs)
            {
                byte c = code; var b = new RadioButton { Content = UI.Label(Words.Input(c, s.Inputs)), Tag = c, GroupName = Path }; AutomationProperties.SetName(b, Words.Input(c, s.Inputs)); b.SetResourceReference(StyleProperty, "Choice");
                b.Click += delegate { if (!quiet) { Mark(); hub.Input(S, c); } }; Inputs.Children.Add(b);
            }
        }
        Mark(); foreach (RadioButton b in Inputs.Children) b.IsEnabled = !busy;
        foreach (var d in new[] { Dial.Brightness, Dial.Contrast, Dial.Volume })
        {
            DialRow row; Level l; bool has = s.Levels.TryGetValue(d, out l);
            if (!Dials.TryGetValue(d, out row))
            {
                if (!has) continue; Dial dd = d;
                row = new DialRow(d == Dial.Brightness ? "\uE706" : d == Dial.Contrast ? "\uE7A1" : "\uE767", d.ToString(), x => hub.Director.SetDial(Path, dd, x), () => hub.Director.ReadDial(Path, dd), ok => { if (!ok) hub.Say(S.Name + " didn't respond to that change.", true); });
                Dials[d] = row; dialBox.Children.Add(row);
            }
            row.Visibility = Vis(has); row.Slider.IsEnabled = !busy; if (has) row.Show(l.Value, l.Max);
        }
        Opacity = s.Active ? 1 : 0.85; quiet = false;
    }
    void Mark() { foreach (RadioButton b in Inputs.Children) b.IsChecked = (byte)b.Tag == S.Input; }
    static Visibility Vis(bool on) { return on ? Visibility.Visible : Visibility.Collapsed; }
}

class HubWindow : Window
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public readonly Director Director; readonly Store store; readonly IVolume volume; readonly IPower power; readonly Away away; readonly bool demo, test;
    public List<Screen> Screens = new List<Screen>(); public readonly Dictionary<string, Card> Cards = new Dictionary<string, Card>();
    readonly DeskMap map = new DeskMap { Height = 150 }; readonly WrapPanel cards = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center }, setups = new WrapPanel();
    readonly TextBlock status = UI.Text("Looking for your monitors...", 13, "Dim"); readonly Border statusDot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 9, 0) };
    readonly Backdrop backdrop = new Backdrop(); readonly Fx fx = new Fx(); readonly Mascot mascot = new Mascot { Width = 150, Height = 212, Margin = new Thickness(20, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom };
    readonly TextBlock speech = UI.Text("", 14, "Ink"); readonly Border bubble = new Border { CornerRadius = new CornerRadius(16, 16, 16, 3), BorderThickness = new Thickness(1.5), Padding = new Thickness(14, 7, 14, 8), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(174, 6, 24, 0) }.Col("Panel");
    readonly Grid root = new Grid(), overlay = new Grid { Visibility = Visibility.Collapsed }; readonly DialRow pcVolume; readonly Button mute; bool muted;
    readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) }; WF.NotifyIcon tray;
    public bool Busy; bool scanning, quitting, toldTray, rescan; Action escape; IInputElement focusBack;

    public HubWindow(IScreens io, IVolume volume, IPower power, Store store, bool demo, bool test)
    {
        this.store = store; this.volume = volume; this.power = power; away = new Away(power); this.demo = demo; this.test = test; Director = new Director(io, store);
        Title = demo ? UI.App + " (demo)" : UI.App; Width = 1040; Height = 780; MinWidth = 420; MinHeight = 480; WindowStartupLocation = WindowStartupLocation.CenterScreen; Icon = UI.LogoImage(64);
        SetResourceReference(FontFamilyProperty, "Font"); FontSize = 14; UseLayoutRounding = true; Topmost = store.OnTop && !test; SetResourceReference(BackgroundProperty, "Bg"); SetResourceReference(ForegroundProperty, "Ink");
        if (test) { WindowStartupLocation = WindowStartupLocation.Manual; Left = Top = -6000; ShowInTaskbar = false; ShowActivated = false; }

        // Header
        var head = new DockPanel { Margin = new Thickness(24, 18, 18, 6) };
        var tools = UI.Row(UI.Btn("Icon", "Show numbers", "\uE7F4", "Show each monitor's number on its screen", Identify), UI.Btn("Icon", "", "\uE72C", "Check monitors again", () => Reload(true)), UI.Btn("Icon", "", "\uE713", "Settings", ShowSettings)); DockPanel.SetDock(tools, Dock.Right); head.Children.Add(tools);
        head.Children.Add(UI.Row(new Image { Source = UI.LogoImage(64), Width = 30, Height = 30, Margin = new Thickness(0, 0, 12, 0) }, Mid(UI.Heading(UI.App, 22)), Mid(UI.Text(demo ? "Demo: pretend monitors" : "", 13, "Warn").Pad(12, 4, 0, 0))));
        // Footer
        pcVolume = new DialRow("", "This PC's volume", v => { volume.Set(v); return true; }, () => { int p; bool m; return volume.Read(out p, out m) ? p : -1; }, ok => { if (!ok) Say("Windows didn't change the volume.", true); }) { Width = 250 };
        pcVolume.ColumnDefinitions[0].Width = new GridLength(0); mute = UI.Btn("Icon", "", "\uE767", "Mute this PC", () => { volume.Mute(!muted); ShowVolume(); });
        var foot = new DockPanel { Margin = new Thickness(24, 10, 24, 12) }; var vol = UI.Row(Mid(UI.Text("PC volume", 13, "Dim")), mute, pcVolume); DockPanel.SetDock(vol, Dock.Right); foot.Children.Add(vol);
        statusDot.Col("Good"); DockPanel.SetDock(statusDot, Dock.Left); foot.Children.Add(statusDot); status.VerticalAlignment = VerticalAlignment.Center; status.Margin = new Thickness(0, 0, 20, 0); AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite); foot.Children.Add(status);
        var footBar = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = foot }.Col("Card"); footBar.SetResourceReference(Border.BorderBrushProperty, "Line");
        // Middle
        bubble.Child = speech; bubble.SetResourceReference(Border.BorderBrushProperty, "Line"); var desk = new Grid(); desk.Children.Add(UI.Stack(bubble, map)); desk.Children.Add(mascot);
        map.Picked += i => { if (i < Screens.Count) { Cards[Screens[i].Path].BringIntoView(); Cards[Screens[i].Path].Power.Focus(); } };
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Content = UI.Stack(setups.Pad(24, 6, 24, 4), desk, cards.Pad(12, 2, 12, 16)) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition()); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(scroll, 1); Grid.SetRow(footBar, 2); Grid.SetRowSpan(overlay, 3); overlay.SetResourceReference(Panel.BackgroundProperty, "Shade"); KeyboardNavigation.SetTabNavigation(overlay, KeyboardNavigationMode.Cycle);
        foreach (var e in new FrameworkElement[] { backdrop, fx }) Grid.SetRowSpan(e, 3); root.Children.Add(backdrop); root.Children.Add(head); root.Children.Add(scroll); root.Children.Add(footBar); root.Children.Add(overlay); root.Children.Add(fx); Content = root; ShowSetups(); Dress();
        Activated += delegate { Moving(); }; Deactivated += delegate { Moving(); }; StateChanged += delegate { Moving(); };
        PreviewMouseLeftButtonDown += (o, e) => { if (Animate) fx.Click(e.GetPosition(fx)); };

        SourceInitialized += delegate { DarkTitle(); if (!test) { HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(Hook); power.Attach(new WindowInteropHelper(this).Handle); Hotkeys(); } };
        PreviewKeyDown += (o, e) => { if (e.Key == Key.Escape && escape != null) { e.Handled = true; escape(); } };
        IsVisibleChanged += delegate { Moving(); if (IsVisible) Reload(false); else if (leaving != null) { hideAfter = false; OverlayMain.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); } };
        timer.Tick += delegate { away.Tick(clock.ElapsedMilliseconds); if (IsVisible && WindowState != WindowState.Minimized) Reload(false); };
        if (!test) { SystemEvents.DisplaySettingsChanged += DisplayChanged; SystemEvents.UserPreferenceChanged += PreferenceChanged; SystemEvents.SessionSwitch += SessionChanged; MakeTray(); timer.Start(); }
        if (!store.Welcomed && !test) ShowWelcome();
    }
    static T Mid<T>(T e) where T : FrameworkElement { e.VerticalAlignment = VerticalAlignment.Center; return e; }

    // ---------- showing ----------

    public void Say(string s, bool trouble = false) { status.Text = s; statusDot.Col(trouble ? "Warn" : Busy ? "Accent" : "Good"); if (Theme.Now.Id != "kawaii") return; mascot.Mood = trouble ? Mood.Worried : Busy ? Mood.Busy : Mood.Happy; speech.Text = (trouble ? "Gomen ne... " : Busy ? "Ganbaru! " : "Yay! ") + s; }

    // ---------- themes ----------

    bool Animate { get { return store.Motion && SystemParameters.ClientAreaAnimation; } }
    // Backdrops only move while the window is in use.
    void Moving() { bool on = Animate && IsVisible && IsActive && WindowState != WindowState.Minimized; backdrop.Live = on; mascot.Live = on && Theme.Now.Id == "kawaii"; if (!on && !test) fx.Stop(); }
    public void Dress()
    {
        Theme.Apply(store.Theme); Theme.Cycle(this, Animate); var show = Theme.Now.Id == "kawaii" ? Visibility.Visible : Visibility.Collapsed; mascot.Visibility = bubble.Visibility = show; double side = show == Visibility.Visible ? 178 : 24; map.Margin = new Thickness(side, 6, side, 6); // the same space on both sides keeps the monitors above their cards
        if (show == Visibility.Visible) { speech.Text = "Hi, I'm Moni-chan! Let's look after your screens together."; mascot.Mood = Mood.Happy; }
        if (new WindowInteropHelper(this).Handle != IntPtr.Zero) DarkTitle(); backdrop.InvalidateVisual(); map.InvalidateVisual(); Moving();
    }
    IEnumerable<Point> Spots() { return Screens.Count == 0 ? new Point[0] : new[] { map.TransformToVisual(fx).Transform(new Point(map.ActualWidth / 2, map.ActualHeight / 2)) }; }
    // Screens go blank for a moment while they switch, so wait until the burst can be seen.
    async void Celebrate(bool trouble, bool now = false) { if (!Animate || !Theme.Now.Special) return; if (!demo && !now) await Task.Delay(2500); if (IsVisible && WindowState != WindowState.Minimized) fx.Land(trouble, Spots()); }

    public void Display()
    {
        if (!Cards.Keys.OrderBy(k => k).SequenceEqual(Screens.Select(s => s.Path).OrderBy(k => k))) { cards.Children.Clear(); Cards.Clear(); foreach (var s in Screens) Cards[s.Path] = new Card(this, s); }
        for (int i = 0; i < Screens.Count; i++) Cards[Screens[i].Path].Show(Screens[i], i + 1, Busy);
        var order = Screens.Select(s => (UIElement)Cards[s.Path]).ToList();
        if (!cards.Children.Cast<UIElement>().SequenceEqual(order)) { cards.Children.Clear(); foreach (var c in order) cards.Children.Add(c); }
        map.Screens = Screens; map.InvalidateVisual(); AutomationProperties.SetName(map, "Picture of your desk with " + Screens.Count + " screens"); setups.IsEnabled = !Busy; ShowVolume();
    }
    void ShowVolume()
    {
        int p; bool ok = volume.Read(out p, out muted); pcVolume.IsEnabled = mute.IsEnabled = ok; if (ok) pcVolume.Show(p, 100);
        mute.Content = UI.Label("", muted ? "\uE74F" : "\uE767"); string n = muted ? "Unmute this PC" : "Mute this PC"; mute.ToolTip = n; AutomationProperties.SetName(mute, n);
    }

    public async void Reload(bool retest) { await Refresh(retest); }
    public async Task Refresh(bool retest)
    {
        if (Busy || resting || Cards.Values.Any(c => c.Dials.Values.Any(d => d.Pumping))) return;
        if (scanning) { rescan = true; return; }
        scanning = true; bool first = Screens.Count == 0; if (retest) Say("Checking each monitor again...");
        try
        {
            var list = await Task.Run(() => Director.Look(retest));
            if (!Busy) { Screens = list; Display(); if (first || retest) { int q = list.Count(s => Verdict.Of(s).CanFix); Say(list.Count + (list.Count == 1 ? " monitor" : " monitors") + " found." + (q == 0 ? "" : " " + q + (q == 1 ? " isn't" : " aren't") + " answering."), q > 0); } }
        }
        catch (Exception e) { Say(e.Message, true); }
        scanning = false; if (rescan) { rescan = false; Reload(false); }
    }
    void DisplayChanged(object o, EventArgs e) { Dispatcher.BeginInvoke((Action)(() => Reload(false))); }
    void PreferenceChanged(object o, UserPreferenceChangedEventArgs e) { if (e.Category == UserPreferenceCategory.General) Dispatcher.BeginInvoke((Action)delegate { bool d = UI.WindowsIsDark(); if (store.Theme == "auto" && d != Theme.Now.Dark) Dress(); }); }
    void DarkTitle() { int on = (bool)Application.Current.Resources["Dark"] ? 1 : 0; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref on, 4); }

    // ---------- doing ----------

    public async Task<Report> Run(string doing, Func<Report> act, Action keep = null, bool force = false)
    {
        if (Busy) return null;
        Busy = true; Say(doing); Display(); Report r = null; string wrong = null;
        try { r = await Task.Run(act); } catch (Exception e) { wrong = e.Message; }
        try { Screens = await Task.Run(() => Director.Look()); } catch (Exception e) { wrong = wrong ?? e.Message; }
        Busy = false; Display(); Say(wrong ?? r.Message, wrong != null || r.Trouble);
        if (!IsVisible && tray != null) tray.ShowBalloonTip(4000, UI.App, wrong ?? r.Message, WF.ToolTipIcon.None);
        KeepOnVisibleScreen(); Celebrate(wrong != null || r.Trouble);
        if (r != null && r.Ask && r.Before != null && (store.Countdown || force)) { if (!IsVisible && !test) ShowUp(); Countdown(r, keep); } else if (r != null && keep != null) keep();
        return r;
    }

    public async void Power(Screen s, bool on) { await Run("Turning " + s.Name + (on ? " on..." : " off..."), () => on ? Director.TurnOn(s.Path) : Director.TurnOff(s.Path)); }
    public void Input(Screen s, byte code)
    {
        string name = Words.Input(code, s.Inputs); Action go = async delegate { await Run("Changing " + s.Name + " to " + name + "...", () => Director.SetInput(s.Path, code), null, true); };
        if (s.PcInput != 0 && code != s.PcInput && Director.IsLastVisible(Screens, s))
            Ask("This is your only visible screen", "After the change you won't see this PC. If you don't press Keep, " + UI.App + " will try to switch back after 15 seconds. Some monitors ignore that, so know where your monitor's own input button is.", "Change it", go);
        else go();
    }
    public void Mine(Screen s) { byte i = s.Input; Director.ThisIsMyPc(s.Path, i); Say("Got it. " + Words.Input(i, s.Inputs) + " on " + s.Name + " is this PC."); Reload(false); }
    public async void Use(Setup s)
    {
        await Run("Switching to \"" + s.Name + "\"...", () => { var r = Director.Apply(s); if (s.PcVolume >= 0) volume.Set(s.PcVolume); return r; }, () => { if (!s.Trusted) { s.Trusted = true; Keep(); } });
    }
    async void Undo(Report r) { CloseOverlay(); var b = r.Before; b.Name = "The way it was"; b.Trusted = true; await Run("Putting things back...", () => { var x = Director.Apply(b); if (!x.Trouble) x.Message = "Everything is back the way it was."; return x; }); }
    void Keep() { if (!store.Save()) Say("Your settings couldn't be saved.", true); }

    // Don't leave the window on a monitor that is off or showing something else.
    void KeepOnVisibleScreen()
    {
        if (demo || test || !IsVisible) return;
        var seen = WF.Screen.AllScreens.Where(w => Screens.Any(s => s.ShowsPc && s.Gdi == w.DeviceName)).ToList(); var src = PresentationSource.FromVisual(this); if (seen.Count == 0 || src == null) return;
        double k = src.CompositionTarget.TransformToDevice.M11; var mid = new System.Drawing.Point((int)((Left + ActualWidth / 2) * k), (int)((Top + ActualHeight / 2) * k));
        if (seen.Any(w => w.Bounds.Contains(mid))) return;
        var a = seen[0].WorkingArea; WindowState = WindowState.Normal; Left = a.X / k + Math.Max(0, (a.Width / k - ActualWidth) / 2); Top = a.Y / k + Math.Max(0, (a.Height / k - ActualHeight) / 2);
    }

    void Identify()
    {
        if (demo) { Say("The demo has no real screens to number. Match them with the picture above."); return; }
        var src = PresentationSource.FromVisual(this); double k = src.CompositionTarget.TransformToDevice.M11; var open = new List<Window>();
        for (int i = 0; i < Screens.Count; i++)
        {
            var w = WF.Screen.AllScreens.FirstOrDefault(x => x.DeviceName == Screens[i].Gdi); if (w == null || !Screens[i].Active) continue;
            var box = new Border { CornerRadius = new CornerRadius(16), Child = UI.Stack(Center(UI.Text((i + 1).ToString(), 96, "OnAccent", true)), Center(UI.Text(Screens[i].Name, 18, "OnAccent"))), Padding = new Thickness(20) }.Col("Accent");
            var n = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true, ShowInTaskbar = false, ShowActivated = false, IsHitTestVisible = false, Width = 280, Height = 220, Left = w.Bounds.X / k + 40, Top = w.Bounds.Y / k + 40, Content = box }; n.Show(); open.Add(n);
        }
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; t.Tick += delegate { t.Stop(); foreach (var n in open) n.Close(); }; t.Start();
    }
    static TextBlock Center(TextBlock t) { t.TextAlignment = TextAlignment.Center; return t; }

    // ---------- saved setups ----------

    void ShowSetups()
    {
        setups.Children.Clear();
        foreach (var x in store.Setups)
        {
            var s = x; var b = UI.Btn("Plain", s.Name, "\uE7F4", "Use \"" + s.Name + "\"" + (s.Hotkey > 0 ? " (Ctrl+Alt+" + s.Hotkey + ")" : ""), () => Use(s)); b.Margin = new Thickness(0, 0, 2, 8);
            Button more = null; more = UI.Btn("Icon", "", "\uE712", "More for \"" + s.Name + "\"", () => SetupMenu(s).IsOpen = true); more.Margin = new Thickness(0, 0, 10, 8); setups.Children.Add(b); setups.Children.Add(more);
        }
        var add = UI.Btn(store.Setups.Count == 0 ? "Main" : "Plain", "Save setup", "\uE710", "Save how your monitors are now, to bring back in one click", () => EditSetup(null)); add.Margin = new Thickness(0, 0, 12, 8); setups.Children.Add(add);
        OffButton = UI.Btn("Plain", "Screens off", "\uE708", "Turn every screen off and leave this PC running", ScreensOff); OffButton.Margin = new Thickness(0, 0, 12, 8); setups.Children.Add(OffButton);
        if (store.Setups.Count == 0) setups.Children.Add(Mid(UI.Text("Arrange your monitors how you like, then save it to bring back in one click.", 13, "Dim").Pad(0, 0, 0, 8)));
    }
    ContextMenu SetupMenu(Setup s)
    {
        var m = new ContextMenu { Placement = PlacementMode.MousePoint }; Action<string, Action> add = (t, a) => { var i = new MenuItem { Header = t }; i.Click += delegate { a(); }; m.Items.Add(i); };
        add("Use it", () => Use(s)); add("Name and shortcut", () => EditSetup(s));
        add("Update to how things are now", () => { var n = Director.Capture(s.Name, Screens, s.Items.Any(i => i.Dials.Count > 0)); s.Items = n.Items; s.Trusted = false; int p; bool q; if (s.PcVolume >= 0 && volume.Read(out p, out q)) s.PcVolume = p; Say("\"" + s.Name + "\" updated."); Keep(); });
        add("Delete", () => Ask("Delete \"" + s.Name + "\"?", "Your monitors won't change. You can't undo this.", "Delete", () => { store.Setups.Remove(s); ShowSetups(); Hotkeys(); Say("\"" + s.Name + "\" deleted."); Keep(); }));
        return m;
    }
    void EditSetup(Setup old)
    {
        if (Screens.Count == 0) return;
        var name = new TextBox { Text = old == null ? "" : old.Name, MaxLength = 30 }; AutomationProperties.SetName(name, "Setup name");
        var levels = Check("Include brightness, contrast and volume of each monitor", true); var pc = Check("Include this PC's volume", false); var keys = new WrapPanel(); int key = old == null ? 0 : old.Hotkey;
        for (int i = 0; i <= 9; i++)
        {
            int n = i; var taken = store.Setups.FirstOrDefault(s => s != old && s.Hotkey == n && n > 0);
            var b = new RadioButton { Content = UI.Label(n == 0 ? "None" : n.ToString()), GroupName = "keys", IsChecked = key == n, IsEnabled = taken == null, ToolTip = taken == null ? null : "Used by \"" + taken.Name + "\"" }; b.SetResourceReference(StyleProperty, "Choice"); AutomationProperties.SetName(b, n == 0 ? "No shortcut" : "Ctrl+Alt+" + n); b.Checked += delegate { key = n; }; keys.Children.Add(b);
        }
        var wrong = UI.Text("", 13, "Warn"); var list = string.Join("\n", Screens.Select(s => "•  " + s.Name + ": " + (s.Active ? "on" : "off") + (s.Input != 0 && s.Inputs.Count > 1 ? ", " + Words.Input(s.Input, s.Inputs) : "")));
        Action save = delegate
        {
            string n = name.Text.Trim(); if (n == "") { wrong.Text = "Give it a name first."; name.Focus(); return; }
            if (store.Setups.Any(s => s != old && s.Name.Equals(n, StringComparison.CurrentCultureIgnoreCase))) { wrong.Text = "You already have one called that."; name.Focus(); return; }
            // What's on screen now has clearly worked, so there's no need to ask about it later.
            var s2 = old; if (s2 == null) { s2 = Director.Capture(n, Screens, levels.IsChecked == true); s2.Trusted = true; int p; bool q; if (pc.IsChecked == true && volume.Read(out p, out q)) s2.PcVolume = p; store.Setups.Add(s2); }
            s2.Name = n; s2.Hotkey = key; CloseOverlay(); ShowSetups(); Say("\"" + n + "\" saved."); Keep(); Hotkeys();
        };
        var parts = new List<UIElement> { UI.Text("Name", 13, "Dim").Pad(0, 0, 0, 5), name };
        if (old == null) parts.AddRange(new UIElement[] { UI.Text("This will save", 13, "Dim").Pad(0, 14, 0, 4), UI.Text(list, 13.5), levels.Pad(0, 14, 0, 0), pc.Pad(0, 10, 0, 0) });
        parts.AddRange(new UIElement[] { UI.Text("Keyboard shortcut: Ctrl + Alt +", 13, "Dim").Pad(0, 16, 0, 6), keys, wrong });
        Popup(old == null ? "Save setup" : "Name and shortcut", UI.Stack(parts.ToArray()), "Save", save, "Cancel", CloseOverlay); name.Focus(); name.SelectAll();
    }
    static CheckBox Check(string text, bool on) { var c = new CheckBox { Content = new TextBlock { Text = text }, IsChecked = on }; c.SetResourceReference(StyleProperty, "Switch"); AutomationProperties.SetName(c, text); return c; }

    // ---------- screens off ----------

    public Button OffButton; public int OffSeconds = 5; readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    DispatcherTimer leaving; bool hideAfter, offShown, resting; int trip;

    // Counts down first, so that letting go of the mouse doesn't wake the screens again.
    public void ScreensOff()
    {
        if (Busy || overlay.Visibility == Visibility.Visible) { ShowUp(); return; }
        hideAfter = !IsVisible; if (hideAfter) ShowUp();
        int left = OffSeconds; var text = UI.Text("", 14, "Ink"); var lockToo = Check("Lock it too", store.LockToo); var t = leaving = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        Action show = delegate { text.Text = left > 0 ? "Let go of the mouse. Your screens go off in " + left + (left == 1 ? " second." : " seconds.") : "Waiting for the mouse and keyboard to be still..."; }; show();
        lockToo.Click += delegate { store.LockToo = lockToo.IsChecked == true; Keep(); left = OffSeconds; show(); };
        t.Tick += delegate { if (left > 0) left--; show(); if (left > 0 || power.IdleMs() < 1000) return; t.Stop(); leaving = null; Leave(); };
        Popup("Screens off", UI.Stack(text, UI.Text("This PC keeps running. Move the mouse or press a key to turn them back on.", 14, "Dim").Pad(0, 6, 0, 0), lockToo.Pad(0, 18, 0, 0), UI.Text("Asks you to sign in when you come back.", 12.5, "Dim").Pad(0, 3, 60, 0)), "Cancel", delegate { t.Stop(); leaving = null; CloseOverlay(); if (hideAfter) { hideAfter = false; Hide(); } }, null, null); t.Start();
    }
    async void Leave()
    {
        offShown = true; int mine = ++trip; bool andLock = store.LockToo;
        if (demo && !test) { Back("The demo leaves your real screens on.", false); return; }
        if (!away.Start(andLock)) { Back("Windows wouldn't lock this PC, so the screens were left on.", true); return; }
        // Stays up while they're off, so the key that wakes them can't press anything else in this window.
        Popup("Your screens are off", UI.Text("Move the mouse or press a key to turn them back on.", 14, "Dim"), "OK", () => Back("Your screens are on.", false), null, null);
        if (andLock) await Task.Delay(test ? 10 : 1500); // the lock screen has to be up first
        power.ScreensOff(); await Task.Delay(test ? 600 : 8000);
        if (mine == trip && away.NeverWentOff()) Back("Windows kept the screens on.", true);
    }
    void Back(string message, bool trouble)
    {
        if (offShown) { offShown = false; CloseOverlay(); if (hideAfter && !trouble) Hide(); hideAfter = false; }
        Say(message, trouble);
    }
    // Sleeping monitors don't answer questions, so leave them alone until they've had time to wake.
    public async void DisplayPower(bool on)
    {
        if (!on) resting = true;
        if (away.Display(on, clock.ElapsedMilliseconds)) { await Task.Delay(test ? 50 : 1000); Back("Welcome back. Your screens are on.", false); }
        if (!on || !resting) return;
        await Task.Delay(test ? 50 : 3000); if (!away.Dark) { resting = false; Reload(false); }
    }
    void SessionChanged(object o, SessionSwitchEventArgs e) { if (e.Reason == SessionSwitchReason.SessionUnlock) Dispatcher.BeginInvoke((Action)away.Unlocked); }

    // ---------- pop-ups ----------

    public Button OverlayMain, OverlayOther;
    void Popup(string title, UIElement body, string main, Action onMain, string other, Action onOther, double width = 460)
    {
        if (overlay.Visibility != Visibility.Visible) focusBack = Keyboard.FocusedElement; overlay.Children.Clear(); var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) }; OverlayOther = null;
        if (other != null) { OverlayOther = UI.Btn("Plain", other, null, null, onOther); OverlayOther.Margin = new Thickness(0, 0, 10, 0); buttons.Children.Add(OverlayOther); }
        OverlayMain = UI.Btn("Main", main, null, null, onMain); OverlayMain.IsDefault = true; buttons.Children.Add(OverlayMain); escape = onOther ?? onMain;
        var box = new Border { Padding = new Thickness(26, 22, 26, 22), BorderThickness = new Thickness(1), Child = UI.Stack(UI.Heading(title, 20).Pad(0, 0, 0, 14), body, buttons) }.Col("Panel"); box.SetResourceReference(Border.CornerRadiusProperty, "CardR"); box.SetResourceReference(Border.BorderBrushProperty, "Line"); AutomationProperties.SetName(box, title);
        overlay.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, MaxWidth = width, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16), Content = box });
        overlay.Visibility = Visibility.Visible; foreach (UIElement e in root.Children) if (e != overlay && e != fx) e.IsEnabled = false; OverlayMain.Focus();
    }
    void CloseOverlay() { overlay.Visibility = Visibility.Collapsed; overlay.Children.Clear(); escape = null; foreach (UIElement e in root.Children) e.IsEnabled = true; if (focusBack != null) focusBack.Focus(); }
    void Ask(string title, string text, string yes, Action go) { Popup(title, UI.Text(text, 14, "Dim"), yes, () => { CloseOverlay(); go(); }, "Cancel", CloseOverlay); }

    DispatcherTimer count;
    void Countdown(Report r, Action keep)
    {
        if (count != null) count.Stop(); int left = 15; var text = UI.Text("", 14, "Dim"); var fill = new Border { CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Height = 6 }.Col("Accent"); var bar = new Border { CornerRadius = new CornerRadius(3), Height = 6, Width = 406, Margin = new Thickness(0, 16, 0, 0), Child = fill, HorizontalAlignment = HorizontalAlignment.Left }.Col("Track");
        Action show = delegate { text.Text = r.Message + " If you don't answer, it will be undone in " + left + (left == 1 ? " second." : " seconds."); fill.Width = 406 * left / 15.0; }; show(); var t = count = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        Action undo = delegate { t.Stop(); Undo(r); }; t.Tick += delegate { left--; if (left <= 0) undo(); else show(); };
        Popup("Keep this?", UI.Stack(text, bar), "Keep", () => { t.Stop(); CloseOverlay(); if (keep != null) keep(); }, "Undo", undo); t.Start();
    }

    static UIElement Step(string n, string title, string text)
    {
        var num = UI.Text(n, 14, "Accent", true); num.HorizontalAlignment = HorizontalAlignment.Center; num.VerticalAlignment = VerticalAlignment.Center; var b = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Child = num, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 14, 0) }.Col("Soft");
        var d = new DockPanel { Margin = new Thickness(0, 0, 0, 16) }; DockPanel.SetDock(b, Dock.Left); d.Children.Add(b); d.Children.Add(UI.Stack(UI.Text(title, 14.5, "Ink", true), UI.Text(text, 13.5, "Dim").Pad(0, 2, 0, 0))); return d;
    }
    public void ShowFix(Screen s, bool tried = false)
    {
        var body = UI.Stack(UI.Text(tried ? s.Name + " still isn't answering. If you've tried all three, it probably can't be controlled from a PC. On/off will still work." : "Windows can see " + s.Name + ", but it isn't answering control commands. These are the usual causes, easiest first.", 14, tried ? "Warn" : "Dim").Pad(0, 0, 0, 18),
            Step("1", "Turn on DDC/CI", "Use the buttons on the monitor to open its menu. Look for a setting called DDC/CI, often under Setup, System or Other, and turn it on."),
            Step("2", "Plug straight into the PC", "Docks, adapters and some cables block these commands. Try a direct cable."), Step("3", "Press Check again", "This only asks the monitor a question. It won't change anything."));
        Popup("Get more control of " + s.Name, body, "Check again", async delegate
        {
            OverlayMain.IsEnabled = false; OverlayMain.Content = UI.Label("Checking..."); await Refresh(true); var now = Screens.FirstOrDefault(x => x.Path == s.Path);
            if (overlay.Visibility != Visibility.Visible) return; if (now != null && now.Answers) { CloseOverlay(); Say(now.Name + " is answering now."); } else ShowFix(s, true);
        }, "Close", CloseOverlay, 520);
    }
    void ShowWelcome()
    {
        var body = UI.Stack(UI.Text("Control all your screens from one place, without reaching for their buttons.", 14, "Dim").Pad(0, 0, 0, 18), Step("1", "Your monitors are found for you", "Each one gets a card showing what it can do. Some offer more than others."),
            Step("2", "Try things safely", "After a bigger change you'll be asked to keep it. If you can't see the question, it's undone after 15 seconds."), Step("3", "Save your favourites", "Get everything how you like it, press Save setup, and bring it back in one click."),
            UI.Text("Closing the window keeps " + UI.App + " by the clock. Right-click its icon there to exit.", 13, "Dim"));
        Popup("Welcome to " + UI.App, body, "Get started", () => { CloseOverlay(); store.Welcomed = true; Keep(); }, null, null, 520);
    }
    public void Rename(Screen s)
    {
        var box = new TextBox { Text = s.Name, MaxLength = 30 }; AutomationProperties.SetName(box, "Monitor name");
        Popup("Rename this monitor", UI.Stack(box, UI.Text("Leave it empty to use the monitor's own name.", 13, "Dim").Pad(0, 8, 0, 0)), "Save", () => { string n = box.Text.Trim(); if (n == "") store.Names.Remove(s.Path); else store.Names[s.Path] = n; CloseOverlay(); Say("Name saved."); Keep(); Reload(false); }, "Cancel", CloseOverlay); box.Focus(); box.SelectAll();
    }
    void ShowSettings()
    {
        var start = Check("Start with Windows", StartsWithWindows()); var count = Check("Ask \"Keep this?\" after bigger changes", store.Countdown); var top = Check("Keep this window on top", store.OnTop); start.IsEnabled = !demo;
        start.Click += delegate { try { using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) if (start.IsChecked == true) k.SetValue("MonitorHub", RunCommand); else k.DeleteValue("MonitorHub", false); } catch (Exception e) { Say("Couldn't change that: " + e.Message, true); } };
        count.Click += delegate { store.Countdown = count.IsChecked == true; Keep(); }; top.Click += delegate { Topmost = store.OnTop = top.IsChecked == true; Keep(); };
        var looks = new WrapPanel(); foreach (var x in Theme.All)
        {
            var th = x; var b = new RadioButton { Content = Tile(th), GroupName = "theme", IsChecked = store.Theme == th.Id }; b.SetResourceReference(StyleProperty, "Choice"); b.Padding = new Thickness(0); AutomationProperties.SetName(b, th.Name + " theme");
            b.Checked += delegate { store.Theme = th.Id; Dress(); Keep(); Celebrate(false, true); }; looks.Children.Add(b);
        }
        var motion = Check("Animations", store.Motion); motion.Click += delegate { store.Motion = motion.IsChecked == true; Dress(); Keep(); };
        Popup("Settings", UI.Stack(UI.Text("Theme", 13, "Dim").Pad(0, 0, 0, 6), looks, motion.Pad(0, 8, 0, 0), UI.Text("The bolder themes have moving backgrounds and some flashes. They pause while you use another window.", 12.5, "Dim").Pad(0, 3, 60, 0), start.Pad(0, 16, 0, 0), count.Pad(0, 16, 0, 0), UI.Text("Undoes the change if you don't answer. Changing a monitor's input always asks.", 12.5, "Dim").Pad(0, 3, 60, 0), top.Pad(0, 16, 0, 0), UI.Btn("Link", "Show the welcome again", null, null, ShowWelcome).Pad(0, 16, 0, 0)), "Done", CloseOverlay, null, null, 590);
    }
    // A tiny picture of the theme
    static UIElement Tile(Theme t)
    {
        var name = (FrameworkElement)UI.Label(t.Name); name.HorizontalAlignment = HorizontalAlignment.Center; Func<Theme, UIElement> mini = m =>
        {
            Func<string, Brush> b = k => Art.B(m.Colour(k)); var bar = new Border { Height = 7, Width = 30, CornerRadius = new CornerRadius(3), Background = b("Accent"), HorizontalAlignment = HorizontalAlignment.Left }; var l1 = new Border { Height = 4, Width = 44, Background = b("Ink"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 5) };
            var dots = UI.Row(new[] { "Good", "Warn", "Line" }.Select(k => (UIElement)new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = b(k), Margin = new Thickness(0, 6, 5, 0) }).ToArray());
            return new Border { Background = b("Bg"), Padding = new Thickness(9, 5, 9, 5), Child = new Border { Background = b("Panel"), CornerRadius = new CornerRadius(Math.Min(10, m.CardR.TopLeft), Math.Min(10, m.CardR.TopRight), Math.Min(10, m.CardR.BottomRight), Math.Min(10, m.CardR.BottomLeft)), Padding = new Thickness(8, 5, 8, 4), Child = UI.Stack(l1, bar, dots) } };
        };
        UIElement pic; if (t.Id != "auto") pic = mini(t); else { var g = new Grid(); g.Children.Add(mini(Theme.Get("light"))); var half = mini(Theme.Get("dark")); half.Clip = new RectangleGeometry(new Rect(74, 0, 80, 80)); g.Children.Add(half); pic = g; }
        return UI.Stack(new Border { Width = 148, Child = pic, Margin = new Thickness(-4, 0, -4, 6) }, name);
    }
    static string RunCommand { get { return "\"" + WF.Application.ExecutablePath + "\" --tray"; } }
    static bool StartsWithWindows() { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && (k.GetValue("MonitorHub") as string) == RunCommand; }

    // ---------- shortcuts, tray, closing ----------

    void Hotkeys()
    {
        var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero || demo || test) return; var taken = new List<string>();
        for (int i = 1; i <= 9; i++) { UnregisterHotKey(h, i); if (store.Setups.Any(s => s.Hotkey == i) && !RegisterHotKey(h, i, 0x4003, (uint)('0' + i))) taken.Add("Ctrl+Alt+" + i); }
        if (taken.Count > 0) Say(Words.Join(taken, "and") + " is already used by another app, so that shortcut won't work.", true);
    }
    IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) { var on = RealPower.Heard(msg, w, l); if (on != null) DisplayPower(on.Value); if (msg == 0x312) { var s = store.Setups.FirstOrDefault(x => x.Hotkey == (int)w); if (s != null && !Busy && overlay.Visibility != Visibility.Visible) Use(s); handled = true; } return IntPtr.Zero; }
    void MakeTray()
    {
        var menu = new WF.ContextMenuStrip(); tray = new WF.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(WF.Application.ExecutablePath), Text = Title, ContextMenuStrip = menu, Visible = true };
        tray.MouseClick += (o, e) => { if (e.Button == WF.MouseButtons.Left) ShowUp(); };
        menu.Opening += (o, e) => { e.Cancel = false; menu.Items.Clear(); menu.Items.Add("Open", null, delegate { ShowUp(); }); menu.Items.Add(new WF.ToolStripSeparator()); foreach (var x in store.Setups) { var s = x; menu.Items.Add(s.Name.Replace("&", "&&"), null, delegate { if (!Busy && overlay.Visibility != Visibility.Visible) Use(s); else ShowUp(); }); } if (store.Setups.Count > 0) menu.Items.Add(new WF.ToolStripSeparator()); menu.Items.Add("Screens off", null, delegate { ScreensOff(); }); menu.Items.Add(new WF.ToolStripSeparator()); menu.Items.Add("Exit", null, delegate { Quit(); }); };
    }
    public void ShowUp() { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; KeepOnVisibleScreen(); Activate(); }
    public void Quit() { quitting = true; Close(); }
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!quitting && !demo && !test) { e.Cancel = true; Hide(); if (!toldTray) tray.ShowBalloonTip(4000, UI.App, "Still running here. Click the icon to open it.", WF.ToolTipIcon.None); toldTray = true; return; }
        timer.Stop(); if (!test) { SystemEvents.DisplaySettingsChanged -= DisplayChanged; SystemEvents.UserPreferenceChanged -= PreferenceChanged; SystemEvents.SessionSwitch -= SessionChanged; } if (tray != null) { tray.Visible = false; tray.Dispose(); }
        base.OnClosing(e); Application.Current.Shutdown();
    }

    // ---------- pictures for checking the design ----------

    public async Task Shot(string file, string scene)
    {
        for (int i = 0; i < 100 && Screens.Count == 0; i++) await Task.Delay(30);
        if (scene == "welcome") ShowWelcome(); if (scene == "fix") ShowFix(Screens.First(s => !s.Answers)); if (scene == "save") EditSetup(null); if (scene == "settings") ShowSettings(); if (scene == "off") ScreensOff();
        if (scene == "burst" || scene == "oops") { Say(scene == "oops" ? "Stubborn 22 didn't respond to that change." : "\"Gaming\" is ready.", scene == "oops"); fx.Land(scene == "oops", Spots()); fx.Stop2(); for (int i = 0; i < 16; i++) fx.Step(0.02); }
        if (scene == "keep") Countdown(new Report { Message = "Studio 27 is now on HDMI 1.", Before = new Setup() }, null);
        if (scene == "used")
        {
            await Task.Run(() => { Director.SetInput("full", 0x11); Director.TurnOff("some"); }); store.Names["full"] = "Left"; store.Setups.Add(new Setup { Name = "Work", Hotkey = 1 }); store.Setups.Add(new Setup { Name = "Gaming" }); ShowSetups(); await Refresh(false); Say("Stubborn 22 didn't respond to that change.", true);
        }
        await Task.Delay(300); UpdateLayout(); var b = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32); var v = new DrawingVisual(); using (var dc = v.RenderOpen()) dc.DrawRectangle(Background, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight)); b.Render(v); b.Render(root);
        var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(file)) p.Save(f);
    }
    public Store Store { get { return store; } } public Fx Fx { get { return fx; } }
    public string StatusText { get { return status.Text; } }
    public bool Asking { get { return overlay.Visibility == Visibility.Visible; } }
}

static class Program
{
    [STAThread]
    static int Main(string[] a)
    {
        string mode = a.Length > 0 ? a[0] : "";
        if (mode == "--icon") { SaveIcon(a[1]); return 0; }
        if (mode == "--selftest") { try { File.WriteAllLines(a[1], SelfTest.Run(System.IO.Path.GetDirectoryName(a[1]))); return 0; } catch (Exception e) { File.WriteAllText(a[1], "FAIL " + e); return 1; } }
        if (mode == "--check") { try { File.WriteAllLines(a[1], CheckReal()); return 0; } catch (Exception e) { File.WriteAllText(a[1], "FAIL " + e); return 1; } }

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher)); // the window starts work before Run
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml")) app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(s));
        Theme.Apply(mode == "--shot" ? a[3] : "auto");
        if (mode == "--demo") { new HubWindow(new DemoScreens(), new DemoVolume(), new DemoPower(), Store.Load(null), true, false).Show(); return app.Run(); }
        if (mode == "--shot") { var st = Store.Load(null); st.Theme = a[3]; var w = new HubWindow(a.Length > 4 ? new DemoScreens("full", "some") { Delay = 0 } : new DemoScreens { Delay = 0 }, new DemoVolume(), new DemoPower(), st, true, true); if (a.Length > 4) w.Width = 800; w.Loaded += async delegate { try { await w.Shot(a[1], a[2]); } catch (Exception e) { File.WriteAllText(a[1] + ".txt", e.ToString()); } w.Quit(); }; w.Show(); return app.Run(); }
        if (mode == "--uitest") { UiTest(a[1]); return app.Run(); }

        bool first;
        using (var one = new Mutex(true, "MonitorHub.One", out first)) using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "MonitorHub.Show")) using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, "MonitorHub.Quit"))
        {
            if (mode == "--quit") { if (!first) quit.Set(); return 0; }
            if (!first) { show.Set(); return 0; }
            string file = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonitorHub", "settings.json"); int d = Array.IndexOf(a, "--data"); if (d >= 0) file = a[d + 1];
            var w = new HubWindow(new RealScreens(), new PcVolume(), new RealPower(), Store.Load(file), false, false); new WindowInteropHelper(w).EnsureHandle(); // so shortcuts work while hidden
            ThreadPool.RegisterWaitForSingleObject(show, delegate { w.Dispatcher.BeginInvoke((Action)w.ShowUp); }, null, -1, false); ThreadPool.RegisterWaitForSingleObject(quit, delegate { w.Dispatcher.BeginInvoke((Action)w.Quit); }, null, -1, true);
            if (mode != "--tray") w.Show(); int rc = app.Run(); GC.KeepAlive(one); return rc;
        }
    }

    // Reads the real monitors and asks Windows whether each on/off change would be accepted. Changes nothing.
    static List<string> CheckReal()
    {
        var io = new RealScreens(); var clock = System.Diagnostics.Stopwatch.StartNew(); var all = new Director(io, Store.Load(null)).Look(); var log = new List<string> { "first look ms=" + clock.ElapsedMilliseconds }; clock.Restart(); io.Scan(false); log.Add("next look ms=" + clock.ElapsedMilliseconds);
        foreach (var s in all) { var v = Verdict.Of(s); log.Add(string.Format("{0} | active={1} main={2} {3},{4} {5}x{6} rot={7} tech={8} | input={9:X2} pc={10:X2} of {11} | {12} | {13}: {14}", s.Name, s.Active, s.Primary, s.At.X, s.At.Y, s.At.W, s.At.H, s.At.Rotation, s.Tech, s.Input, s.PcInput, string.Join(",", s.Inputs.Select(i => Words.Input(i, s.Inputs))), string.Join(" ", s.Levels.Select(l => l.Key + "=" + l.Value.Value + "/" + l.Value.Max)), v.Label, v.Note)); }
        var on = all.Where(s => s.Active).Select(s => s.At.Copy()).ToList(); log.Add("Windows would accept: as it is now rc=" + io.WouldAccept(on)); int right = on.Max(p => p.X + p.W);
        foreach (var s in all.Where(s => !s.Active)) { log.Add("  " + s.Name + " on at the right rc=" + io.WouldAccept(on.Concat(new[] { new Place { Path = s.Path, X = right, W = 1920, H = 1080 } }).ToList())); log.Add("  " + s.Name + " on at the left rc=" + io.WouldAccept(on.Concat(new[] { new Place { Path = s.Path, X = -1920, W = 1920, H = 1080 } }).ToList())); log.Add("  " + s.Name + " on, position unknown rc=" + io.WouldAccept(on.Concat(new[] { new Place { Path = s.Path } }).ToList())); }
        if (on.Count > 1) foreach (var p in on) { var rest = on.Where(x => x != p).Select(x => x.Copy()).ToList(); int dx = rest[0].X, dy = rest[0].Y; foreach (var x in rest) { x.X -= dx; x.Y -= dy; } log.Add("  one off rc=" + io.WouldAccept(rest)); }
        int vol; bool m; bool? heard = null; var power = new RealPower(); using (var h = new HwndSource(new HwndSourceParameters("check")))
        {
            h.AddHook((IntPtr x, int msg, IntPtr w, IntPtr l, ref bool done) => { heard = RealPower.Heard(msg, w, l) ?? heard; return IntPtr.Zero; }); power.Attach(h.Handle);
            var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f);
        }
        log.Add("Windows says the screens are " + (heard == null ? "(no answer)" : heard.Value ? "awake" : "asleep")); log.Add("idle ms=" + power.IdleMs()); log.Add("PC volume: " + (new PcVolume().Read(out vol, out m) ? vol + "%" + (m ? " muted" : "") : "not available")); return log;
    }

    // Works the real window on pretend monitors, off-screen.
    static void UiTest(string file)
    {
        var log = new List<string>(); var io = new DemoScreens { Delay = 50 }; var pw = new DemoPower(); var w = new HubWindow(io, new DemoVolume(), pw, Store.Load(null), true, true) { OffSeconds = 1 }; Action<string, bool> Is = (n, ok) => log.Add((ok ? "pass " : "FAIL ") + n + " | " + w.StatusText);
        Action<ButtonBase> press = b => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Func<Task> settle = async () => { await Task.Delay(150); for (int i = 0; i < 100 && w.Busy; i++) await Task.Delay(30); await Task.Delay(50); };
        w.Loaded += async delegate
        {
            try
            {
                for (int i = 0; i < 100 && w.Cards.Count == 0; i++) await Task.Delay(30); Is("a card for each monitor", w.Cards.Count == 5);
                w.Cards["some"].Power.IsChecked = false; press(w.Cards["some"].Power); await settle(); Is("switch turns it off and asks", !io.All[1].S.Active && w.Asking); press(w.OverlayOther); await settle(); Is("Undo brings it back", io.All[1].S.Active && !w.Asking);
                press((RadioButton)w.Cards["full"].Inputs.Children[1]); await settle(); Is("input button works and asks", io.All[0].S.Input == 0x11 && w.Asking); press(w.OverlayMain); await settle(); Is("Keep keeps it", io.All[0].S.Input == 0x11 && !w.Asking);
                press((RadioButton)w.Cards["liar"].Inputs.Children[1]); await settle(); Is("stubborn input reported, button stays put", w.StatusText.Contains("didn't respond") && ((RadioButton)w.Cards["liar"].Inputs.Children[0]).IsChecked == true);
                w.Cards["full"].Dials[Dial.Brightness].Slider.Value = 25; await Task.Delay(700); Is("slider changes the monitor", io.All[0].S.Levels[Dial.Brightness].Value == 25);
                w.Cards["liar"].Dials[Dial.Brightness].Slider.Value = 10; await Task.Delay(700); Is("stubborn slider reported and springs back", w.StatusText.Contains("didn't respond") && w.Cards["liar"].Dials[Dial.Brightness].Slider.Value == 80);
                press(w.Cards["silent"].Fix); await Task.Delay(50); Is("help opens", w.Asking); press(w.OverlayMain); await Task.Delay(400); Is("still silent: help stays open", w.Asking); io.All[3].S.Answers = true; io.All[3].S.Levels[Dial.Brightness] = new Level { Value = 50, Max = 100 }; press(w.OverlayMain); await Task.Delay(400); Is("answers now: help closes", !w.Asking && w.Cards["silent"].Dials.Count == 1);
                press(w.OffButton); Is("Screens off counts down first", w.Asking && pw.Offs == 0); press(w.OverlayMain); await Task.Delay(1400); Is("Cancel leaves them on", !w.Asking && pw.Offs == 0 && !pw.Awake);
                pw.Idle = 0; press(w.OffButton); await Task.Delay(2300); Is("waits until the mouse is still", w.Asking && pw.Offs == 0); pw.Idle = 5000; for (int i = 0; i < 100 && pw.Offs == 0; i++) await Task.Delay(20); Is("then turns them off without locking", pw.Offs == 1 && pw.Awake && pw.Locks == 0);
                w.DisplayPower(false); await Task.Delay(900); Is("stays put while they're off", w.Asking && pw.Awake); w.DisplayPower(true); await Task.Delay(300); Is("moving the mouse brings everything back", !w.Asking && w.StatusText.Contains("Welcome back") && io.All.Count(f => f.S.Active) == 5);
                w.Store.LockToo = true; press(w.OffButton); await Task.Delay(2100); Is("locks too, and says if they never went off", pw.Locks == 1 && pw.Offs == 2 && !w.Asking && !pw.Awake && w.StatusText.Contains("kept the screens on"));
                pw.Refuses = true; press(w.OffButton); await Task.Delay(1300); Is("no lock, no screens off", pw.Offs == 2 && !w.Asking && w.StatusText.Contains("wouldn't lock"));
                foreach (var th in Theme.All) { w.Store.Theme = th.Id; w.Dress(); w.Say("Trying " + th.Name); w.Fx.Land(false, new[] { new Point(100, 100) }); await Task.Delay(120); w.Fx.Land(true, new Point[0]); await Task.Delay(60); Is("theme " + th.Name + " draws", ((SolidColorBrush)w.FindResource("Ink")).Color == Theme.Real(th.Id).Colour("Ink")); }
                w.Store.Theme = "auto"; w.Dress(); w.Cards["laptop"].Power.IsChecked = false; press(w.Cards["laptop"].Power); await settle(); var t = System.Diagnostics.Stopwatch.StartNew(); while (w.Asking && t.Elapsed.TotalSeconds < 20) await Task.Delay(100); double s = t.Elapsed.TotalSeconds; await settle(); Is("nobody answers: undone after " + s.ToString("0") + "s", s > 13 && s < 17 && io.All[4].S.Active);
            }
            catch (Exception e) { log.Add("FAIL " + e); }
            File.WriteAllLines(file, log); w.Quit();
        };
        w.Show();
    }

    static void SaveIcon(string file)
    {
        var sizes = new[] { 16, 24, 32, 48, 256 }; var pngs = sizes.Select(s => { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(UI.LogoImage(s))); using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); } }).ToList();
        using (var w = new BinaryWriter(File.Create(file)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int at = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) { w.Write((byte)(sizes[i] % 256)); w.Write((byte)(sizes[i] % 256)); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(pngs[i].Length); w.Write(at); at += pngs[i].Length; }
            foreach (var p in pngs) w.Write(p);
        }
    }
}
