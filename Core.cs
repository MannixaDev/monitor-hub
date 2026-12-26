// Monitor Hub's rules: what a monitor can do, saved setups, and the safety checks.
// Nothing here talks to Windows. Real monitors are in RealScreens.cs, pretend ones in Demo.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

public enum Dial { Brightness = 0x10, Contrast = 0x12, Volume = 0x62 } // the monitor standard's own codes

public class Level { public int Value, Max; }

[DataContract]
public class Place
{
    [DataMember] public string Path = "";
    [DataMember] public int X, Y, W, H; // W = 0: size and position not known
    [DataMember] public uint Rotation = 1; // 1 normal, 2 and 4 are portrait
    public Place Copy() { return (Place)MemberwiseClone(); }
}

public class Screen
{
    public string Path = "", Product = "Monitor", Name = "", Gdi = "";
    public bool Active, Primary, Mirrored, Internal;
    public bool Answers;          // it replies to control commands
    public Place At = new Place();   // where Windows has it, when active
    public Place Seat = new Place(); // where to draw it, on or off
    public uint Tech;             // cable at the PC end: 10 DisplayPort, 5 HDMI, 4 DVI, 0 VGA
    public byte Input;            // input it is showing, 0 = unknown
    public byte PcInput;          // input this PC is plugged into, 0 = unknown
    public List<byte> Inputs = new List<byte>();
    public Dictionary<Dial, Level> Levels = new Dictionary<Dial, Level>();
    // An unknown input counts as showing the PC.
    public bool ShowsPc { get { return Active && (Input == 0 || PcInput == 0 || Input == PcInput); } }
}

public interface IScreens
{
    List<Screen> Scan(bool retest);          // connected monitors only
    void Arrange(List<Place> want);          // exactly these on, everything else off
    bool SetInput(string path, byte input);  // false if the monitor didn't change
    bool SetDial(string path, Dial d, int value);
    int ReadDial(string path, Dial d);       // -1 if there's no answer
}

public enum Tone { Good, Some, Quiet }

public class Verdict
{
    public string Label, Note = ""; public Tone Tone; public bool CanFix;

    public static Verdict Of(Screen s)
    {
        if (!s.Active) return new Verdict { Label = "Off", Tone = Tone.Quiet, Note = "Turn it on to change its settings." };
        if (s.Mirrored) return new Verdict { Label = "On/off only", Tone = Tone.Quiet, Note = "This screen is copying another one. Press Windows+P and choose Extend to control them separately." };
        if (s.Internal)
            return s.Levels.ContainsKey(Dial.Brightness)
                ? new Verdict { Label = "Laptop screen", Tone = Tone.Good, Note = "Built-in screens only offer brightness." }
                : new Verdict { Label = "On/off only", Tone = Tone.Quiet, Note = "Windows doesn't offer brightness control for this built-in screen." };
        if (!s.Answers) return new Verdict { Label = "On/off only", Tone = Tone.Quiet, CanFix = true, Note = "This screen isn't answering, so only on/off is available." };
        var missing = new List<string>();
        if (s.Inputs.Count < 2) missing.Add("input switching");
        foreach (Dial d in new[] { Dial.Brightness, Dial.Contrast, Dial.Volume }) if (!s.Levels.ContainsKey(d)) missing.Add(d.ToString().ToLowerInvariant());
        if (missing.Count == 0) return new Verdict { Label = "Full control", Tone = Tone.Good };
        return new Verdict { Label = "Some controls", Tone = Tone.Some, Note = "This monitor doesn't offer " + Words.Join(missing, "or") + "." };
    }
}

public static class Words
{
    public static string Join(IList<string> w, string last)
    {
        return w.Count < 2 ? string.Concat(w) : string.Join(", ", w.Take(w.Count - 1)) + " " + last + " " + w[w.Count - 1];
    }

    static readonly Dictionary<byte, string[]> families = new Dictionary<byte, string[]>
    {
        { 0x01, new[] { "VGA", "1" } }, { 0x02, new[] { "VGA", "2" } }, { 0x03, new[] { "DVI", "1" } }, { 0x04, new[] { "DVI", "2" } },
        { 0x05, new[] { "Composite", "1" } }, { 0x06, new[] { "Composite", "2" } }, { 0x07, new[] { "S-Video", "1" } }, { 0x08, new[] { "S-Video", "2" } },
        { 0x0C, new[] { "Component", "1" } }, { 0x0D, new[] { "Component", "2" } }, { 0x0E, new[] { "Component", "3" } },
        { 0x0F, new[] { "DisplayPort", "1" } }, { 0x10, new[] { "DisplayPort", "2" } }, { 0x11, new[] { "HDMI", "1" } }, { 0x12, new[] { "HDMI", "2" } }, { 0x1B, new[] { "USB-C", "1" } }
    };
    // "HDMI" when there's one, "HDMI 1" and "HDMI 2" when there are two.
    public static string Input(byte code, IEnumerable<byte> all)
    {
        string[] f;
        if (!families.TryGetValue(code, out f)) return "Input " + code;
        int same = all.Count(c => families.ContainsKey(c) && families[c][0] == f[0]);
        return same > 1 ? f[0] + " " + f[1] : f[0];
    }

    // Reads a monitor's own description of itself, like "(prot(monitor)vcp(10 12 60(0F 11) 62))".
    public static Dictionary<byte, List<byte>> Codes(string caps)
    {
        var found = new Dictionary<byte, List<byte>>();
        int at = caps.IndexOf("vcp(", StringComparison.OrdinalIgnoreCase);
        if (at < 0) return found;
        int depth = 1; byte last = 0; string word = "";
        for (int i = at + 4; i < caps.Length && depth > 0; i++)
        {
            char c = caps[i];
            if (Uri.IsHexDigit(c)) { word += c; if (word.Length < 2) continue; }
            if (word.Length > 0)
            {
                byte b = byte.Parse(word, NumberStyles.HexNumber); word = "";
                if (depth == 1) { last = b; if (!found.ContainsKey(b)) found[b] = new List<byte>(); }
                else if (depth == 2 && !found[last].Contains(b)) found[last].Add(b);
            }
            if (c == '(') { depth++; if (!found.ContainsKey(last)) found[last] = new List<byte>(); }
            if (c == ')') depth--;
        }
        return found;
    }
}

// ---------- what is remembered between runs ----------

[DataContract]
public class SetupItem
{
    [DataMember] public string Path = "", Name = "";
    [DataMember] public bool Active;
    [DataMember] public byte Input;
    [DataMember] public Dictionary<int, int> Dials = new Dictionary<int, int>();
    [DataMember] public Place At = new Place();
}

[DataContract]
public class Setup
{
    [DataMember] public string Name = "";
    [DataMember] public int Hotkey;          // 1 to 9 = Ctrl+Alt+number, 0 = none
    [DataMember] public bool Trusted;        // the user has kept it once, so it no longer asks
    [DataMember] public int PcVolume = -1;   // -1 = leave alone
    [DataMember] public List<SetupItem> Items = new List<SetupItem>();
}

[DataContract]
public class Store
{
    [DataMember] public Dictionary<string, string> Names = new Dictionary<string, string>();
    [DataMember] public Dictionary<string, byte> PcInputs = new Dictionary<string, byte>(), LastInputs = new Dictionary<string, byte>();
    [DataMember] public Dictionary<string, Place> Seats = new Dictionary<string, Place>();
    [DataMember] public Dictionary<string, List<Place>> Layouts = new Dictionary<string, List<Place>>(); // by which monitors were on
    [DataMember] public List<Setup> Setups = new List<Setup>();
    [DataMember] public bool Welcomed, OnTop, LockToo, Countdown = true, Motion = true;
    [DataMember] public string Theme = "auto";
    // Settings saved by an older version don't have these, and the values above aren't used when loading.
    [OnDeserializing] void Defaults(StreamingContext c) { Countdown = Motion = true; Theme = "auto"; }
    string file;

    public static Store Load(string file)
    {
        Store s = null;
        if (file != null && File.Exists(file))
        {
            try { using (var f = File.OpenRead(file)) s = (Store)Json().ReadObject(f); }
            catch (Exception)
            {
                // Damaged file: keep a copy, start fresh.
                try { File.Copy(file, file + ".damaged", true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
        if (s == null) s = new Store();
        s.file = file; s.Fill(); return s;
    }
    // Files from another version may lack some parts.
    void Fill()
    {
        Names = Names ?? new Dictionary<string, string>(); PcInputs = PcInputs ?? new Dictionary<string, byte>(); LastInputs = LastInputs ?? new Dictionary<string, byte>();
        Seats = Seats ?? new Dictionary<string, Place>(); Layouts = Layouts ?? new Dictionary<string, List<Place>>(); Setups = Setups ?? new List<Setup>();
    }
    static DataContractJsonSerializer Json() { return new DataContractJsonSerializer(typeof(Store)); }

    public bool Save()
    {
        if (file == null) return true;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp = file + ".new";
            using (var f = File.Create(tmp)) Json().WriteObject(f, this);
            if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}

public class Report
{
    public string Message = "";
    public bool Trouble;  // something didn't go to plan
    public bool Ask;      // worth a "Keep this?" countdown
    public Setup Before;  // how things were, for undo
}

// ---------- leaving the PC running with its screens off ----------

public interface IPower
{
    void Attach(IntPtr window);  // the window that will hear about the screens going off and on
    void ScreensOff();
    bool Lock();                 // false if Windows refused
    void StayAwake(bool on);     // stops the PC sleeping by itself; the screens can still go off
    int IdleMs();                // since the mouse or keyboard was last used
}

// The screens only go to sleep, as they do when you've been away a while, so there is no layout to undo.
public class Away
{
    const long Settled = 30000;
    readonly IPower power; bool slept, locked; long woke = -1;
    public bool Dark, Holding;   // the screens are asleep; this app is keeping the PC awake
    public Away(IPower power) { this.power = power; }

    public bool Start(bool andLock)
    {
        if (andLock && !power.Lock()) return false;
        locked = andLock; slept = false; woke = -1; Holding = true; power.StayAwake(true); return true;
    }
    // Windows says the screens went off or on. True when they come back after Start.
    public bool Display(bool on, long now)
    {
        Dark = !on; if (!Holding) return false;
        if (!on) { slept = true; woke = -1; return false; }
        if (!slept || woke >= 0) return false;
        woke = now; return true;
    }
    public void Unlocked() { locked = false; }
    // A bumped desk also wakes the screens, so keep the PC awake until someone is really using it again.
    public void Tick(long now) { if (Holding && !Dark && woke >= 0 && !locked && now - power.IdleMs() > woke + Settled) Stop(); }
    public bool NeverWentOff() { if (!Holding || slept) return false; Stop(); return true; }
    void Stop() { Holding = false; power.StayAwake(false); }
}

// ---------- doing things safely ----------

public class Director
{
    readonly IScreens io; readonly Store store;
    readonly object gate = new object(); // one operation at a time
    public Director(IScreens io, Store store) { this.io = io; this.store = store; }

    public List<Screen> Look(bool retest = false)
    {
        lock (gate)
        {
            var all = io.Scan(retest); bool changed = false;
            foreach (var s in all)
            {
                string name; byte b;
                s.Name = store.Names.TryGetValue(s.Path, out name) ? name : s.Internal ? "Laptop screen" : s.Product;
                if (s.Input != 0) { if (!store.LastInputs.TryGetValue(s.Path, out b) || b != s.Input) { store.LastInputs[s.Path] = s.Input; changed = true; } }
                else if (store.LastInputs.TryGetValue(s.Path, out b) && !s.Active) s.Input = b;
                // Once seen, the PC's own socket is remembered: a monitor with DisplayPort and USB-C looks the same for both.
                if (!store.PcInputs.TryGetValue(s.Path, out b)) { b = GuessPcInput(s); if (b != 0 && s.Active) { store.PcInputs[s.Path] = b; changed = true; } }
                s.PcInput = b;
            }
            var on = all.Where(s => s.Active).ToList();
            if (on.Count > 1 && on.All(s => !s.Mirrored))
            {
                string key = Key(on.Select(s => s.Path)); var now = on.Select(s => s.At.Copy()).ToList(); List<Place> had;
                if (!store.Layouts.TryGetValue(key, out had) || !Same(had, now)) { if (store.Layouts.Count > 40) store.Layouts.Clear(); store.Layouts[key] = now; changed = true; }
                if (on.Count == all.Count && now.Any(p => !store.Seats.ContainsKey(p.Path) || !Same(store.Seats[p.Path], p))) { foreach (var p in now) store.Seats[p.Path] = p; changed = true; }
            }
            if (changed) store.Save();
            Seat(all);
            // Same model twice? Number them from left to right.
            foreach (var g in all.GroupBy(s => s.Name).Where(g => g.Count() > 1))
            {
                int n = 1; foreach (var s in g.OrderBy(x => x.Seat.X).ThenBy(x => x.Seat.Y)) if (!store.Names.ContainsKey(s.Path)) s.Name += " (" + n++ + ")";
            }
            return all.OrderBy(s => s.Seat.X).ThenBy(s => s.Seat.Y).ToList();
        }
    }

    // Where to draw each monitor. Ones that are off go where they last were, or on the right.
    void Seat(List<Screen> all)
    {
        bool known = all.Any(s => !s.Active) && all.All(s => store.Seats.ContainsKey(s.Path));
        int right = all.Where(s => s.Active).Select(s => s.At.X + s.At.W).DefaultIfEmpty(0).Max();
        foreach (var s in all)
        {
            if (known) s.Seat = store.Seats[s.Path].Copy();
            else if (s.Active) s.Seat = s.At.Copy();
            else { s.Seat = new Place { Path = s.Path, X = right, W = 1920, H = 1080 }; right += 1920; }
        }
    }

    static byte GuessPcInput(Screen s)
    {
        byte[] fits = s.Tech == 10 ? new byte[] { 0x0F, 0x10, 0x1B } : s.Tech == 5 ? new byte[] { 0x11, 0x12 } : s.Tech == 4 ? new byte[] { 0x03, 0x04 } : new byte[0];
        if (fits.Contains(s.Input)) return s.Input;
        var has = s.Inputs.Where(i => fits.Contains(i)).ToList();
        return has.Count == 1 ? has[0] : (byte)0; // two possible sockets and neither seen in use: don't guess
    }

    static string Key(IEnumerable<string> paths) { return string.Join("|", paths.OrderBy(p => p, StringComparer.Ordinal)); }
    static bool Same(Place a, Place b) { return a.Path == b.Path && a.X == b.X && a.Y == b.Y && a.W == b.W && a.H == b.H && a.Rotation == b.Rotation; }
    static bool Same(List<Place> a, List<Place> b) { return a.Count == b.Count && a.All(p => b.Any(q => Same(p, q))); }

    // Windows needs one screen at 0,0: the main one if it's staying, or else the nearest.
    static List<Place> Normalise(IEnumerable<Place> places, string main)
    {
        var l = places.Select(p => p.Copy()).ToList();
        if (l.Any(p => p.W == 0)) return l;
        var o = l.FirstOrDefault(p => p.Path == main) ?? l.OrderBy(p => Math.Abs((long)p.X) + Math.Abs((long)p.Y)).First();
        int dx = o.X, dy = o.Y; foreach (var p in l) { p.X -= dx; p.Y -= dy; }
        return l;
    }

    public static bool IsLastVisible(IEnumerable<Screen> all, Screen s) { return !all.Any(o => o.Path != s.Path && o.ShowsPc); }

    static Screen Find(List<Screen> all, string path)
    {
        var s = all.FirstOrDefault(x => x.Path == path);
        if (s == null) throw new Exception("That monitor isn't connected any more.");
        return s;
    }

    public Report TurnOff(string path)
    {
        lock (gate)
        {
            var all = Look(); var s = Find(all, path);
            if (!s.Active) return new Report { Message = s.Name + " is already off." };
            if (IsLastVisible(all, s)) throw new Exception("That's the only screen showing this PC, so it stays on.");
            var before = Capture("", all, true);
            var main = all.FirstOrDefault(x => x.Active && x.Primary);
            io.Arrange(Normalise(all.Where(x => x.Active && x.Path != path).Select(x => x.At), main == null ? null : main.Path));
            return new Report { Message = s.Name + " is off.", Ask = true, Before = before };
        }
    }

    public Report TurnOn(string path)
    {
        lock (gate)
        {
            var all = Look(); var s = Find(all, path);
            if (s.Active) return new Report { Message = s.Name + " is already on." };
            var before = Capture("", all, true);
            var on = all.Where(x => x.Active || x == s).ToList(); List<Place> places;
            if (!store.Layouts.TryGetValue(Key(on.Select(x => x.Path)), out places))
                places = on.All(x => store.Seats.ContainsKey(x.Path)) ? Normalise(on.Select(x => store.Seats[x.Path]), null)
                    : on.Select(x => x == s ? new Place { Path = x.Path } : x.At.Copy()).ToList();
            io.Arrange(places);
            return new Report { Message = s.Name + " is on.", Before = before };
        }
    }

    public Report SetInput(string path, byte input)
    {
        lock (gate)
        {
            var all = Look(); var s = Find(all, path); string name = Words.Input(input, s.Inputs);
            if (!s.Active) throw new Exception("Turn " + s.Name + " on first. A monitor that's off can't take commands.");
            if (s.Input == input) return new Report { Message = s.Name + " is already on " + name + "." };
            var before = Capture("", all, true);
            if (!Switch(s, input)) throw new Exception(s.Name + " didn't respond. Try its own buttons to choose " + name + ".");
            return new Report { Message = s.Name + " is now on " + name + ".", Ask = input != s.PcInput, Before = before };
        }
    }

    bool Switch(Screen s, byte input)
    {
        if (!io.SetInput(s.Path, input)) return false;
        store.LastInputs[s.Path] = input; store.Save(); return true;
    }

    public bool SetDial(string path, Dial d, int v) { lock (gate) return io.SetDial(path, d, v); }
    public int ReadDial(string path, Dial d) { lock (gate) return io.ReadDial(path, d); }

    public Setup Capture(string name, List<Screen> all, bool levels)
    {
        return new Setup
        {
            Name = name,
            Items = all.Select(s => new SetupItem
            {
                Path = s.Path, Name = s.Name, Active = s.Active, Input = s.Input, At = s.Active ? s.At.Copy() : new Place { Path = s.Path },
                Dials = levels ? s.Levels.ToDictionary(l => (int)l.Key, l => l.Value.Value) : new Dictionary<int, int>()
            }).ToList()
        };
    }

    public Report Apply(Setup setup)
    {
        lock (gate)
        {
            var all = Look(); var notes = new List<string>(); var before = Capture("", all, true);
            var plan = all.ToDictionary(s => s.Path, s => setup.Items.FirstOrDefault(i => i.Path == s.Path)); // null: not in this setup, leave alone
            foreach (var i in setup.Items.Where(i => !plan.ContainsKey(i.Path))) notes.Add(i.Name + " isn't connected, so it was skipped");
            if (plan.Values.All(i => i == null)) throw new Exception("None of the monitors in this setup are connected.");
            var on = all.Where(s => plan[s.Path] == null ? s.Active : plan[s.Path].Active).ToList();
            Func<Screen, byte> goal = s => plan[s.Path] == null || plan[s.Path].Input == 0 || (s.Active && !s.Answers) ? s.Input : plan[s.Path].Input;
            if (!on.Any(s => goal(s) == 0 || s.PcInput == 0 || goal(s) == s.PcInput))
                throw new Exception("With the monitors connected now, this setup would leave you with no screen showing this PC. Nothing was changed.");

            // 1. Monitors about to go off only listen while they're still on.
            foreach (var s in all.Where(s => !on.Contains(s)))
            {
                if (s.Active) Tune(s, plan[s.Path], notes);
                else if (s.Input != 0 && plan[s.Path].Input != 0 && s.Input != plan[s.Path].Input) notes.Add(s.Name + " is off, so its input couldn't be changed");
            }
            // 2. On, off and position.
            var places = on.Select(s => plan[s.Path] != null && plan[s.Path].At.W > 0 ? plan[s.Path].At : s.Active ? s.At : new Place { Path = s.Path }).ToList();
            var now = all.Where(s => s.Active).ToList();
            if (Overlap(places)) places = on.Select(s => s.Active ? s.At : new Place { Path = s.Path }).ToList();
            var main = places.FirstOrDefault(p => p.X == 0 && p.Y == 0);
            if (now.All(s => !s.Mirrored) || now.Count != on.Count)
            {
                places = Normalise(places, main == null ? null : main.Path);
                if (!Same(places, now.Select(s => s.At).ToList())) io.Arrange(places);
            }
            // 3. Everything that's on.
            foreach (var s in Look().Where(s => s.Active && plan.ContainsKey(s.Path) && plan[s.Path] != null && plan[s.Path].Active)) Tune(s, plan[s.Path], notes);
            return new Report { Message = notes.Count == 0 ? "\"" + setup.Name + "\" is ready." : Words.Join(notes, "and") + ".", Trouble = notes.Count > 0, Ask = !setup.Trusted, Before = before };
        }
    }

    static bool Overlap(List<Place> p)
    {
        for (int i = 0; i < p.Count; i++) for (int j = i + 1; j < p.Count; j++)
            if (p[i].W > 0 && p[j].W > 0 && p[i].X < p[j].X + p[j].W && p[j].X < p[i].X + p[i].W && p[i].Y < p[j].Y + p[j].H && p[j].Y < p[i].Y + p[i].H) return true;
        return false;
    }

    // Levels first: after an input change some monitors stop listening.
    void Tune(Screen s, SetupItem want, List<string> notes)
    {
        foreach (var d in want.Dials)
        {
            Level l;
            if (s.Levels.TryGetValue((Dial)d.Key, out l) && l.Value != d.Value && !io.SetDial(s.Path, (Dial)d.Key, d.Value)) notes.Add(s.Name + " didn't change its " + ((Dial)d.Key).ToString().ToLowerInvariant());
        }
        if (want.Input != 0 && s.Input != 0 && s.Input != want.Input && s.Inputs.Contains(want.Input) && !Switch(s, want.Input))
            notes.Add(s.Name + " didn't change to " + Words.Input(want.Input, s.Inputs));
    }

    // "Actually, this is my PC": for adapters that make the PC end and the monitor end look different.
    public void ThisIsMyPc(string path, byte input) { lock (gate) { store.PcInputs[path] = input; store.Save(); } }
}
