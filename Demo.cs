// Pretend monitors for demo mode and tests: one of each kind the app has to cope with.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

public class DemoScreens : IScreens
{
    public class Fake { public Screen S; public bool Liar; public Place Home; }
    public readonly List<Fake> All = new List<Fake>();
    public int Delay = 900, Arranges;

    public DemoScreens(params string[] kinds)
    {
        if (kinds.Length == 0) kinds = new[] { "full", "some", "liar", "silent", "laptop" };
        int x = 0;
        foreach (var k in kinds)
        {
            var s = new Screen { Path = k, Active = true, Primary = x == 0, Tech = 10, Input = 0x0F, Gdi = k };
            int w = 1920, h = 1080;
            if (k == "full") { s.Product = "Studio 27"; w = 2560; h = 1440; s.Inputs = new List<byte> { 0x0F, 0x11, 0x12, 0x1B }; Add(s, 70, 60, 35); }
            if (k == "some") { s.Product = "Office 24"; s.Inputs = new List<byte> { 0x0F, 0x11 }; Add(s, 45, 50, -1); }
            if (k == "liar") { s.Product = "Stubborn 22"; s.Inputs = new List<byte> { 0x0F, 0x01 }; Add(s, 80, 50, -1); }
            if (k == "silent") { s.Product = "Living room TV"; s.Tech = 5; s.Input = 0; w = 3840; h = 2160; }
            if (k == "laptop") { s.Product = "Built-in"; s.Internal = true; s.Input = 0; Add(s, 60, -1, -1); }
            s.Answers = k != "silent"; s.At = new Place { Path = k, X = x, Y = 0, W = w, H = h }; x += w;
            All.Add(new Fake { S = s, Liar = k == "liar", Home = s.At.Copy() });
        }
    }
    static void Add(Screen s, int b, int c, int v)
    {
        if (b >= 0) s.Levels[Dial.Brightness] = new Level { Value = b, Max = 100 };
        if (c >= 0) s.Levels[Dial.Contrast] = new Level { Value = c, Max = 100 };
        if (v >= 0) s.Levels[Dial.Volume] = new Level { Value = v, Max = 100 };
    }

    public List<Screen> Scan(bool retest)
    {
        if (retest) Thread.Sleep(Delay);
        return All.Select(f => new Screen
        {
            Path = f.S.Path, Product = f.S.Product, Gdi = f.S.Gdi, Active = f.S.Active, Primary = f.S.Active && f.S.At.X == 0 && f.S.At.Y == 0, Internal = f.S.Internal, Answers = f.S.Answers, Tech = f.S.Tech,
            At = f.S.At.Copy(), Input = f.S.Active ? f.S.Input : (byte)0, Inputs = f.S.Inputs.ToList(),
            Levels = f.S.Active ? f.S.Levels.ToDictionary(l => l.Key, l => new Level { Value = l.Value.Value, Max = l.Value.Max }) : new Dictionary<Dial, Level>()
        }).ToList();
    }
    Fake Get(string p) { return All.First(f => f.S.Path == p); }

    public void Arrange(List<Place> want)
    {
        Thread.Sleep(Delay); Arranges++;
        if (want.Count == 0) throw new Exception("At least one screen has to stay on.");
        if (!want.Any(w => w.W == 0) && !want.Any(w => w.X == 0 && w.Y == 0)) throw new Exception("test: nothing at 0,0");
        foreach (var f in All)
        {
            var w = want.FirstOrDefault(p => p.Path == f.S.Path); f.S.Active = w != null;
            if (w != null) f.S.At = w.W > 0 ? w.Copy() : f.Home.Copy();
        }
    }
    public bool SetInput(string p, byte input) { Thread.Sleep(Delay); var f = Get(p); if (!f.S.Active || !f.S.Answers || f.Liar) return false; f.S.Input = input; return true; }
    public bool SetDial(string p, Dial d, int v) { var f = Get(p); if (!f.S.Active || !f.S.Levels.ContainsKey(d)) return false; if (!f.Liar) f.S.Levels[d].Value = v; return true; }
    public int ReadDial(string p, Dial d) { var f = Get(p); return f.S.Active && f.S.Levels.ContainsKey(d) ? f.S.Levels[d].Value : -1; }
}

public class DemoVolume : IVolume
{
    int level = 40; bool off;
    public bool Read(out int percent, out bool muted) { percent = level; muted = off; return true; }
    public void Set(int percent) { level = percent; }
    public void Mute(bool on) { off = on; }
}

public class DemoPower : IPower
{
    public int Offs, Locks, Idle = 60000; public bool Awake, Refuses;
    public void Attach(IntPtr window) { }
    public void ScreensOff() { Offs++; }
    public bool Lock() { if (!Refuses) Locks++; return !Refuses; }
    public void StayAwake(bool on) { Awake = on; }
    public int IdleMs() { return Idle; }
}

public static class SelfTest
{
    static bool Kept(string file) { var s = Store.Load(file); s.LockToo = true; s.Save(); return Store.Load(file).LockToo; }
    public static List<string> Run(string folder)
    {
        var log = new List<string>();
        Action<string, bool> Is = (n, ok) => log.Add((ok ? "pass " : "FAIL ") + n);
        Func<Action, string> Fails = a => { try { a(); return null; } catch (Exception e) { return e.Message; } };

        var c = Words.Codes("(prot(monitor)type(LCD)model(X)cmds(01 02 60)vcp(02 10 12 14(01 05 06) 60(0F 11 ) 62 D6(01 04 05))mccs_ver(2.2))");
        Is("reads what a monitor offers", c.ContainsKey(0x10) && c.ContainsKey(0x62) && c[0x60].SequenceEqual(new byte[] { 0x0F, 0x11 }) && !c.ContainsKey(0x01));
        c = Words.Codes("(vcp(1012 60 (0F11)62))"); Is("copes with run-together codes", c.ContainsKey(0x10) && c.ContainsKey(0x12) && c[0x60].Count == 2 && c.ContainsKey(0x62));
        Is("copes with rubbish", Words.Codes("hello").Count == 0 && Words.Codes("vcp(((").Count <= 1);
        Is("input names", Words.Input(0x11, new byte[] { 0x0F, 0x11 }) == "HDMI" && Words.Input(0x12, new byte[] { 0x11, 0x12 }) == "HDMI 2" && Words.Input(0x99, new byte[0]) == "Input 153");

        var io = new DemoScreens { Delay = 0 }; string file = System.IO.Path.Combine(folder, "selftest.json"); System.IO.File.Delete(file);
        var st = Store.Load(file); var d = new Director(io, st); var all = d.Look();
        Func<string, Screen> S = p => d.Look().First(s => s.Path == p);
        Is("labels", string.Join(",", all.Select(s => Verdict.Of(s).Label)) == "Full control,Some controls,Some controls,On/off only,Laptop screen");
        Is("only the silent one offers a fix", all.Count(s => Verdict.Of(s).CanFix) == 1 && Verdict.Of(S("silent")).CanFix);

        var r = d.TurnOff("full"); Is("turn off the main screen", !S("full").Active && r.Ask && S("some").At.X == 0);
        Is("an off screen keeps its place on the map", d.Look()[0].Path == "full");
        d.TurnOn("full"); Is("turn on restores the layout", S("full").At.X == 0 && S("some").At.X == 2560 && S("laptop").Active);
        d.TurnOff("some"); r = d.TurnOff("full"); d.Apply(r.Before); Is("undo restores just the last change", S("full").Active && !S("some").Active);
        d.TurnOn("some");

        Is("a monitor that ignores commands is reported", (Fails(() => d.SetInput("liar", 0x01)) ?? "").Contains("didn't respond"));
        r = d.SetInput("full", 0x11); Is("change input asks to keep", r.Ask && S("full").Input == 0x11 && !S("full").ShowsPc);
        r = d.SetInput("full", 0x0F); Is("back to the PC doesn't ask", !r.Ask && S("full").ShowsPc);
        Is("off monitor refuses input", (Fails(() => { d.TurnOff("full"); d.SetInput("full", 0x11); }) ?? "").Contains("on first")); d.TurnOn("full");

        // The original problem: left monitor to the laptop, then off for the PC, then all back.
        var two = new DemoScreens("full", "some") { Delay = 0 }; var ts = Store.Load(null); var t = new Director(two, ts); Func<string, Screen> T = p => t.Look().First(s => s.Path == p);
        var home = t.Capture("Home", t.Look(), true); t.SetInput("full", 0x11);
        Is("last screen showing the PC can't go off", (Fails(() => t.TurnOff("some")) ?? "").Contains("only screen"));
        t.TurnOff("full"); t.SetDial("some", Dial.Brightness, 20); var work = t.Capture("Work", t.Look(), true);
        Is("off monitor's input is remembered", work.Items.First(i => i.Path == "full").Input == 0x11);
        r = t.Apply(home); Is("home setup", !r.Trouble && r.Ask && T("full").ShowsPc && T("full").At.X == 0 && T("some").At.X == 2560 && T("some").Levels[Dial.Brightness].Value == 45);
        r = t.Apply(work); Is("work setup", !r.Trouble && !T("full").Active && two.All[0].S.Input == 0x11 && T("some").At.X == 0 && T("some").Levels[Dial.Brightness].Value == 20);
        int moves = two.Arranges; t.Apply(work); Is("same setup again doesn't flicker the screens", two.Arranges == moves);
        work.Trusted = true; Is("a kept setup stops asking", !t.Apply(work).Ask);
        two.All.RemoveAt(1); Is("setup that would leave no screen is refused", (Fails(() => t.Apply(work)) ?? "").Contains("no screen"));
        r = t.Apply(home); Is("missing monitor is skipped and mentioned", r.Trouble && r.Message.Contains("isn't connected") && T("full").Active);

        var adapter = new DemoScreens("full", "some") { Delay = 0 }; adapter.All[1].S.Input = 0x11; var ad = new Director(adapter, Store.Load(null));
        Is("adapter looks like another device", !ad.Look()[1].ShowsPc); ad.ThisIsMyPc("some", 0x11); Is("'this is my PC' corrects it", ad.Look()[1].ShowsPc);
        var twins = new DemoScreens("full", "some") { Delay = 0 }; twins.All[1].S.Product = "Studio 27"; Is("twins get numbers", string.Join(",", new Director(twins, Store.Load(null)).Look().Select(s => s.Name)) == "Studio 27 (1),Studio 27 (2)");

        st.Names["full"] = "Left"; st.Setups.Add(home); st.Countdown = false; st.Save(); var again = Store.Load(file);
        Is("settings survive a restart", again.Names["full"] == "Left" && again.Setups[0].Items.Count == 2 && again.Setups[0].Items[0].Dials[0x10] == 70 && !again.Countdown && again.Layouts.Count > 0 && again.Setups[0].PcVolume == -1);
        System.IO.File.WriteAllText(file, "{\"Welcomed\":true}"); var older = Store.Load(file); Is("settings from version 1.0 still load", older.Welcomed && older.Theme == "auto" && older.Motion && older.Countdown);

        var pw = new DemoPower(); var aw = new Away(pw);
        Is("screens going off by themselves are left alone", !aw.Display(false, 0) && aw.Dark && !aw.Display(true, 1) && !pw.Awake);
        Is("the PC is kept awake while the screens are off", aw.Start(false) && pw.Awake && pw.Locks == 0 && !aw.Display(false, 1000) && !aw.NeverWentOff());
        Is("waking is noticed once", aw.Display(true, 100000) && !aw.Display(true, 100001));
        pw.Idle = 60000; aw.Tick(160000); Is("a bump doesn't let the PC sleep", pw.Awake); aw.Display(false, 170000); pw.Idle = 0; aw.Tick(180000); Is("nor does the screen going off again", pw.Awake);
        aw.Display(true, 200000); aw.Tick(210000); bool early = pw.Awake; aw.Tick(240000); Is("back to normal once the PC is really in use", early && !pw.Awake);
        aw.Start(true); aw.Display(false, 0); aw.Display(true, 1000); aw.Tick(90000); early = pw.Awake; aw.Unlocked(); aw.Tick(90000); Is("a locked PC stays awake until it's unlocked", pw.Locks == 1 && early && !pw.Awake);
        aw.Start(false); Is("notices if the screens never went off", aw.NeverWentOff() && !pw.Awake);
        pw.Refuses = true; Is("if it can't lock, nothing happens", !aw.Start(true) && !pw.Awake);
        Is("locking is off to start with, and remembered", !older.LockToo && Kept(file)); System.IO.File.WriteAllText(file, "{}");

        var bad = Theme.Unreadable(); Is("text is readable in every theme" + (bad.Count == 0 ? "" : ": " + string.Join(", ", bad)), bad.Count == 0);
        System.IO.File.WriteAllText(file, "{broken"); Is("damaged settings start fresh and keep a copy", Store.Load(file).Setups.Count == 0 && System.IO.File.Exists(file + ".damaged"));
        System.IO.File.Delete(file); System.IO.File.Delete(file + ".damaged");
        return log;
    }
}
