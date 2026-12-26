// Real monitors: Windows' display settings for on/off, DDC/CI over the video cable for inputs and levels,
// Windows' own brightness control for laptop screens, and the PC's volume.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

public class RealScreens : IScreens
{
    [StructLayout(LayoutKind.Sequential)] struct LUID { public uint Low; public int High; }
    [StructLayout(LayoutKind.Sequential)] struct Source { public LUID Adapter; public uint Id, Mode, Status; }
    [StructLayout(LayoutKind.Sequential)] struct Target { public LUID Adapter; public uint Id, Mode, Tech, Rotation, Scaling, RateNum, RateDen, Scanline; public int Available; public uint Status; }
    [StructLayout(LayoutKind.Sequential)] struct PathInfo { public Source S; public Target T; public uint Flags; }
    // Width, Height, X and Y are only meaningful for source modes (Type 1).
    [StructLayout(LayoutKind.Explicit, Size = 64)] struct ModeInfo {
        [FieldOffset(0)] public uint Type; [FieldOffset(4)] public uint Id; [FieldOffset(8)] public LUID Adapter;
        [FieldOffset(16)] public uint Width; [FieldOffset(20)] public uint Height; [FieldOffset(24)] public uint Format;
        [FieldOffset(28)] public int X; [FieldOffset(32)] public int Y; [FieldOffset(36)] public uint C;
        [FieldOffset(40)] public ulong D; [FieldOffset(48)] public ulong E; [FieldOffset(56)] public ulong F; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct TargetName {
        public uint Type, Size; public LUID Adapter; public uint Id, Flags, Tech; public ushort Mfg, Prod; public uint Instance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Friendly;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Path; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SourceName {
        public uint Type, Size; public LUID Adapter; public uint Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Gdi; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct MonitorInfoEx {
        public int Size; public RECT Monitor, Work; public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Physical {
        public IntPtr Handle; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description; }
    delegate bool EnumProc(IntPtr mon, IntPtr dc, ref RECT r, IntPtr data);

    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint np, [In, Out] PathInfo[] p, ref uint nm, [In, Out] ModeInfo[] m, IntPtr z);
    [DllImport("user32.dll")] static extern int SetDisplayConfig(uint np, [In] PathInfo[] p, uint nm, [In] ModeInfo[] m, uint flags);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref TargetName n);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SourceName n);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, EnumProc cb, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr mon, ref MonitorInfoEx info);
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr mon, out uint n);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr mon, uint n, [Out] Physical[] p);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitor(IntPtr h);
    [DllImport("dxva2.dll")] static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte code, out uint type, out uint cur, out uint max);
    [DllImport("dxva2.dll")] static extern bool SetVCPFeature(IntPtr h, byte code, uint value);
    [DllImport("dxva2.dll")] static extern bool GetCapabilitiesStringLength(IntPtr h, out uint len);
    [DllImport("dxva2.dll", CharSet = CharSet.Ansi)] static extern bool CapabilitiesRequestAndCapabilitiesReply(IntPtr h, StringBuilder s, uint len);

    const uint ALL = 1, ACTIVE = 2, NO_MODE = 0xffffffff;
    const uint EXTEND = 0x4, SUPPLIED = 0x20, VALIDATE = 0x40, APPLY = 0x80, SAVE = 0x200, ALLOW_CHANGES = 0x400;
    const byte INPUT = 0x60;
    static readonly Dial[] Dials = { Dial.Brightness, Dial.Contrast, Dial.Volume };

    // What each monitor said it can do. Asked once, because it takes a second or two.
    class Talk { public bool Answers; public Dictionary<byte, List<byte>> Codes; public HashSet<Dial> Has = new HashSet<Dial>(); }
    readonly Dictionary<string, Talk> talks = new Dictionary<string, Talk>();
    Dictionary<string, Screen> last = new Dictionary<string, Screen>();

    // ---------- finding ----------

    public List<Screen> Scan(bool retest)
    {
        var all = Layout();
        if (retest) talks.Clear();
        foreach (var s in all)
        {
            Screen was;
            // Ask a silent monitor again when it has just been turned on.
            if (last.TryGetValue(s.Path, out was) && !was.Active && s.Active && talks.ContainsKey(s.Path) && !talks[s.Path].Answers) talks.Remove(s.Path);
            if (s.Active && !s.Mirrored)
            {
                if (s.Internal) { int v = LaptopBrightness(s.Path, -1); if (v >= 0) { s.Answers = true; s.Levels[Dial.Brightness] = new Level { Value = v, Max = 100 }; } }
                else With(s, h => { Ask(s, h); return true; });
            }
            Talk t;
            if (talks.TryGetValue(s.Path, out t) && !s.Internal) { s.Answers = t.Answers; if (t.Codes != null && t.Codes.ContainsKey(INPUT)) s.Inputs = t.Codes[INPUT].ToList(); }
        }
        last = all.ToDictionary(s => s.Path);
        return all;
    }

    void Ask(Screen s, IntPtr h)
    {
        Talk t; uint cur, max; bool fresh = !talks.TryGetValue(s.Path, out t);
        if (fresh)
        {
            talks[s.Path] = t = new Talk { Codes = ReadCodes(h) };
            t.Answers = t.Codes != null || Read(h, (byte)Dial.Brightness, out cur, out max) || Read(h, INPUT, out cur, out max);
        }
        if (!t.Answers) return;
        if ((t.Codes == null || t.Codes.ContainsKey(INPUT)) && Read(h, INPUT, out cur, out max)) s.Input = (byte)(cur & 0xFF);
        foreach (var d in Dials)
        {
            if (fresh ? t.Codes != null && !t.Codes.ContainsKey((byte)d) : !t.Has.Contains(d)) continue;
            if (Read(h, (byte)d, out cur, out max) && max > 0 && max <= 0xFFFF && cur <= max) { t.Has.Add(d); s.Levels[d] = new Level { Value = (int)cur, Max = (int)max }; }
        }
    }

    List<Screen> Layout()
    {
        PathInfo[] p; ModeInfo[] modes; var found = new Dictionary<string, Screen>();
        Query(ALL, out p, out modes);
        foreach (var x in p)
        {
            if (x.T.Available == 0) continue;
            var n = NameOf(x.T);
            if (string.IsNullOrEmpty(n.Path) || found.ContainsKey(n.Path)) continue;
            // 0x80000000, 6, 11 and 13 are the built-in panel connections.
            bool inside = x.T.Tech == 0x80000000 || x.T.Tech == 6 || x.T.Tech == 11 || x.T.Tech == 13;
            found[n.Path] = new Screen { Path = n.Path, Tech = x.T.Tech, Internal = inside, Product = string.IsNullOrWhiteSpace(n.Friendly) ? "Monitor" : n.Friendly.Trim() };
        }
        Query(ACTIVE, out p, out modes);
        foreach (var x in p)
        {
            Screen s;
            if (!found.TryGetValue(NameOf(x.T).Path ?? "", out s) || x.S.Mode == NO_MODE) continue;
            var m = modes[x.S.Mode];
            s.Active = true; s.Primary = m.X == 0 && m.Y == 0;
            s.At = new Place { Path = s.Path, X = m.X, Y = m.Y, W = (int)m.Width, H = (int)m.Height, Rotation = x.T.Rotation };
            var g = new SourceName { Type = 1, Adapter = x.S.Adapter, Id = x.S.Id }; g.Size = (uint)Marshal.SizeOf(g);
            if (DisplayConfigGetDeviceInfo(ref g) == 0) s.Gdi = g.Gdi;
        }
        foreach (var g in found.Values.Where(s => s.Active).GroupBy(s => s.Gdi).Where(g => g.Count() > 1)) foreach (var s in g) s.Mirrored = true;
        return found.Values.ToList();
    }

    static TargetName NameOf(Target t)
    {
        var n = new TargetName { Type = 2, Adapter = t.Adapter, Id = t.Id }; n.Size = (uint)Marshal.SizeOf(n);
        DisplayConfigGetDeviceInfo(ref n); return n;
    }

    static void Query(uint flags, out PathInfo[] p, out ModeInfo[] m)
    {
        int rc;
        do
        {
            uint np, nm;
            Check(GetDisplayConfigBufferSizes(flags, out np, out nm), "read the display setup");
            p = new PathInfo[np]; m = new ModeInfo[nm];
            rc = QueryDisplayConfig(flags, ref np, p, ref nm, m, IntPtr.Zero);
            if (rc == 0) { Array.Resize(ref p, (int)np); Array.Resize(ref m, (int)nm); }
        } while (rc == 122); // the setup changed between the two calls
        Check(rc, "read the display setup");
    }
    static void Check(int rc, string what) { if (rc != 0) throw new Exception("Windows couldn't " + what + " (error " + rc + ")."); }

    // ---------- on, off and position ----------

    public void Arrange(List<Place> want)
    {
        if (want.Count == 0) throw new Exception("At least one screen has to stay on.");
        var names = new HashSet<string>(want.Select(w => w.Path));
        bool everything = Layout().All(s => names.Contains(s.Path)), unknown = want.Any(w => w.W == 0);
        // Changing input can make a monitor drop out and come back, so check that the result sticks.
        for (int i = 0; i < 3; i++)
        {
            // If a position isn't known and everything is wanted, Windows remembers its own layout best.
            int rc = everything && unknown ? 1 : Send(want, SUPPLIED | APPLY | SAVE | ALLOW_CHANGES);
            if (rc != 0 && everything) rc = SetDisplayConfig(0, null, 0, null, EXTEND | APPLY);
            if (i == 2) Check(rc, "change the screens");
            for (int wait = 0; wait < 6; wait++)
            {
                Thread.Sleep(wait == 0 ? 1200 : 500);
                if (names.SetEquals(Layout().Where(s => s.Active).Select(s => s.Path))) return;
                if (rc != 0) break;
            }
        }
        throw new Exception("Windows didn't accept that change. Press Windows+P and choose Extend to get all your screens back.");
    }

    // Changes nothing: would Windows accept this? 0 = yes.
    public int WouldAccept(List<Place> want) { return Send(want, SUPPLIED | VALIDATE | ALLOW_CHANGES); }

    static int Send(List<Place> want, uint flags)
    {
        PathInfo[] p; ModeInfo[] m; Query(ALL, out p, out m);
        var who = p.Select(x => x.T.Available != 0 || (x.Flags & 1) != 0 ? NameOf(x.T).Path : "").ToArray();
        var used = new HashSet<string>(); var paths = new List<PathInfo>(); var modes = new List<ModeInfo>(); var map = new Dictionary<uint, uint>();
        Func<Source, string> key = s => s.Adapter.High + ":" + s.Adapter.Low + ":" + s.Id;
        var fresh = new List<Place>();
        foreach (var w in want)
        {
            int at = Enumerable.Range(0, p.Length).Where(i => (p[i].Flags & 1) != 0 && who[i] == w.Path).DefaultIfEmpty(-1).First();
            if (at < 0) { fresh.Add(w); continue; }
            var x = p[at]; used.Add(key(x.S));
            bool resized = w.W > 0 && x.S.Mode != NO_MODE && (m[x.S.Mode].Width != w.W || m[x.S.Mode].Height != w.H || x.T.Rotation != w.Rotation);
            x.S.Mode = Copy(x.S.Mode, m, modes, map);
            if (w.W > 0 && x.S.Mode != NO_MODE) { var s = modes[(int)x.S.Mode]; s.X = w.X; s.Y = w.Y; s.Width = (uint)w.W; s.Height = (uint)w.H; modes[(int)x.S.Mode] = s; }
            if (resized) { x.T.Mode = NO_MODE; x.T.Rotation = w.Rotation; x.T.RateNum = x.T.RateDen = 0; x.T.Scanline = 0; } else x.T.Mode = Copy(x.T.Mode, m, modes, map);
            paths.Add(x);
        }
        foreach (var w in fresh)
        {
            int at = Enumerable.Range(0, p.Length).Where(i => who[i] == w.Path && p[i].T.Available != 0 && !used.Contains(key(p[i].S))).DefaultIfEmpty(-1).First();
            if (at < 0) return 31;
            var x = p[at]; used.Add(key(x.S)); x.Flags = 1; x.S.Mode = x.T.Mode = NO_MODE; x.T.RateNum = x.T.RateDen = 0; x.T.Scanline = 0;
            x.T.Rotation = w.Rotation == 0 ? 1 : w.Rotation; x.T.Scaling = 128; // let Windows choose the scaling
            if (w.W > 0)
            {
                modes.Add(new ModeInfo { Type = 1, Id = x.S.Id, Adapter = x.S.Adapter, Width = (uint)w.W, Height = (uint)w.H, Format = 4, X = w.X, Y = w.Y });
                x.S.Mode = (uint)modes.Count - 1;
            }
            paths.Add(x);
        }
        return SetDisplayConfig((uint)paths.Count, paths.ToArray(), (uint)modes.Count, modes.ToArray(), flags);
    }

    static uint Copy(uint old, ModeInfo[] m, List<ModeInfo> to, Dictionary<uint, uint> map)
    {
        if (old == NO_MODE) return old;
        uint n; if (!map.TryGetValue(old, out n)) { n = (uint)to.Count; to.Add(m[old]); map[old] = n; }
        return n;
    }

    // ---------- talking to a monitor ----------

    static T With<T>(Screen s, Func<IntPtr, T> use)
    {
        T result = default(T);
        EnumProc cb = delegate(IntPtr mon, IntPtr dc, ref RECT r, IntPtr d)
        {
            var info = new MonitorInfoEx(); info.Size = Marshal.SizeOf(info);
            if (!GetMonitorInfo(mon, ref info) || info.Device != s.Gdi) return true;
            uint n; if (!GetNumberOfPhysicalMonitorsFromHMONITOR(mon, out n) || n == 0) return false;
            var phys = new Physical[n]; if (!GetPhysicalMonitorsFromHMONITOR(mon, n, phys)) return false;
            try { result = use(phys[0].Handle); } finally { foreach (var x in phys) DestroyPhysicalMonitor(x.Handle); }
            return false;
        };
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero); GC.KeepAlive(cb);
        return result;
    }

    static bool Read(IntPtr h, byte code, out uint cur, out uint max)
    {
        uint type; cur = max = 0;
        for (int i = 0; i < 3; i++) { if (GetVCPFeatureAndVCPFeatureReply(h, code, out type, out cur, out max)) return true; Thread.Sleep(60); }
        return false;
    }

    static Dictionary<byte, List<byte>> ReadCodes(IntPtr h)
    {
        for (int i = 0; i < 3; i++)
        {
            uint len;
            if (GetCapabilitiesStringLength(h, out len) && len > 0)
            {
                var s = new StringBuilder((int)len);
                if (CapabilitiesRequestAndCapabilitiesReply(h, s, len)) { var c = Words.Codes(s.ToString()); if (c.Count > 0) return c; }
            }
            Thread.Sleep(100);
        }
        return null;
    }

    Screen Get(string path) { Screen s; return last.TryGetValue(path, out s) && s.Active && !s.Mirrored ? s : null; }

    public bool SetInput(string path, byte input)
    {
        var s = Get(path); if (s == null) return false;
        for (int i = 0; i < 3; i++)
        {
            bool sent = With(s, h => SetVCPFeature(h, INPUT, input));
            Thread.Sleep(sent ? 2000 : 500); if (!sent) continue;
            uint now = With(s, h => { uint c, m; return Read(h, INPUT, out c, out m) ? c & 0xFF : 0; });
            if (now == 0 || now == input) return true; // no answer is normal once it's showing something else
        }
        return false;
    }

    public bool SetDial(string path, Dial d, int value)
    {
        var s = Get(path); if (s == null) return false;
        if (s.Internal) return d == Dial.Brightness && LaptopBrightness(path, value) >= 0;
        return With(s, h => { for (int i = 0; i < 3; i++) { if (SetVCPFeature(h, (byte)d, (uint)value)) { Thread.Sleep(50); return true; } Thread.Sleep(60); } return false; });
    }

    public int ReadDial(string path, Dial d)
    {
        var s = Get(path); if (s == null) return -1;
        if (s.Internal) return LaptopBrightness(path, -1);
        return With(s, h => { uint c, m; return Read(h, (byte)d, out c, out m) ? (int)c + 1 : 0; }) - 1;
    }

    // Reads (value = -1) or sets a built-in screen's brightness, 0 to 100. Returns -1 if it can't.
    static int LaptopBrightness(string path, int value)
    {
        var bits = path.Split('#'); if (bits.Length < 3) return -1;
        string id = "DISPLAY\\" + bits[1] + "\\" + bits[2];
        try
        {
            using (var q = new ManagementObjectSearcher("root\\wmi", value < 0 ? "SELECT * FROM WmiMonitorBrightness" : "SELECT * FROM WmiMonitorBrightnessMethods"))
                foreach (ManagementObject o in q.Get())
                    using (o)
                    {
                        if (!((string)o["InstanceName"]).StartsWith(id, StringComparison.OrdinalIgnoreCase)) continue;
                        if (value < 0) return (byte)o["CurrentBrightness"];
                        o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)value }); return value;
                    }
        }
        catch (ManagementException) { } // desktops don't have this
        catch (COMException) { } catch (UnauthorizedAccessException) { }
        return -1;
    }
}

// ---------- sleeping screens ----------

public class RealPower : IPower
{
    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Time; }
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput i);
    [DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid setting, uint flags);
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
    static Guid displayState = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
    IntPtr window;

    public void Attach(IntPtr w) { window = w; RegisterPowerSettingNotification(w, ref displayState, 0); }
    public void ScreensOff() { PostMessage(window, 0x112, (IntPtr)0xF170, (IntPtr)2); } // "monitor power: off"
    public bool Lock() { return LockWorkStation(); }
    // Belongs to the calling thread, so always call it from the window's. Windows clears it if the app closes.
    public void StayAwake(bool on) { SetThreadExecutionState(on ? 0x80000001 : 0x80000000); }
    public int IdleMs() { var i = new LastInput { Size = 8 }; return GetLastInputInfo(ref i) ? (int)((uint)Environment.TickCount - i.Time) : int.MaxValue; }

    // Reads a WM_POWERBROADCAST message. Null if it isn't about the screens going off or on.
    public static bool? Heard(int msg, IntPtr w, IntPtr l)
    {
        if (msg != 0x218 || (int)w != 0x8013 || l == IntPtr.Zero || (Guid)Marshal.PtrToStructure(l, typeof(Guid)) != displayState) return null;
        int state = Marshal.ReadInt32(l, 20); return state == 0 ? false : state == 1 ? true : (bool?)null; // 2 = dimmed
    }
}

// ---------- the PC's own volume ----------

public interface IVolume { bool Read(out int percent, out bool muted); void Set(int percent); void Mute(bool on); }

public class PcVolume : IVolume
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Devices { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices { [PreserveSig] int EnumAudioEndpoints(int flow, int state, out IntPtr list); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [PreserveSig] int Activate(ref Guid iid, int context, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr n); [PreserveSig] int UnregisterControlChangeNotify(IntPtr n); [PreserveSig] int GetChannelCount(out uint n);
        [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid context); [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        [PreserveSig] int GetMasterVolumeLevel(out float db); [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint c, float db, ref Guid context); [PreserveSig] int SetChannelVolumeLevelScalar(uint c, float level, ref Guid context);
        [PreserveSig] int GetChannelVolumeLevel(uint c, out float db); [PreserveSig] int GetChannelVolumeLevelScalar(uint c, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool on, ref Guid context); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool on);
    }

    // The default device can change at any time, so look it up each time.
    static bool Use(Action<IEndpointVolume> act)
    {
        object devices = null, volume = null; IDevice device = null;
        try
        {
            devices = new Devices(); var iid = typeof(IEndpointVolume).GUID;
            if (((IDevices)devices).GetDefaultAudioEndpoint(0, 1, out device) != 0 || device.Activate(ref iid, 23, IntPtr.Zero, out volume) != 0) return false;
            act((IEndpointVolume)volume); return true;
        }
        catch (COMException) { return false; }
        catch (InvalidCastException) { return false; }
        finally { foreach (var o in new[] { volume, device, devices }) if (o != null) Marshal.ReleaseComObject(o); }
    }
    public bool Read(out int percent, out bool muted)
    {
        float v = 0; bool m = false;
        bool ok = Use(e => { e.GetMasterVolumeLevelScalar(out v); e.GetMute(out m); });
        percent = (int)Math.Round(v * 100); muted = m; return ok;
    }
    public void Set(int percent) { var g = Guid.Empty; Use(e => e.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(100, percent)) / 100f, ref g)); }
    public void Mute(bool on) { var g = Guid.Empty; Use(e => e.SetMute(on, ref g)); }
}
