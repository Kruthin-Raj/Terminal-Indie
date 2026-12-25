// Talks to the Windows console: keys going down and up, steady frame timing, and fast coloured output.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

public sealed class Term
{
    [StructLayout(LayoutKind.Explicit, Size = 20)]
    struct Record
    {
        [FieldOffset(0)] public ushort type;
        [FieldOffset(4)] public int down;      // for focus records: gained or lost
        [FieldOffset(10)] public ushort vk;
    }
    [StructLayout(LayoutKind.Sequential)] struct Coord { public short X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct Rect { public short L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct Info { public Coord size, cursor; public ushort attr; public Rect win; public Coord max; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string device;
        public ushort spec, driver, size, extra; public uint fields; public int x, y; public uint orient, fixedOut;
        public short color, duplex, yres, tt, collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string form;
        public ushort logPixels; public uint bits, width, height, flags, hz, a, b, c, d, e, f, g, h;
    }
    delegate bool CtrlHandler(uint kind);

    [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int n);
    [DllImport("kernel32.dll")] static extern bool GetConsoleMode(IntPtr h, out uint m);
    [DllImport("kernel32.dll")] static extern bool SetConsoleMode(IntPtr h, uint m);
    [DllImport("kernel32.dll")] static extern uint GetConsoleOutputCP();
    [DllImport("kernel32.dll")] static extern bool SetConsoleOutputCP(uint cp);
    [DllImport("kernel32.dll")] static extern bool GetConsoleScreenBufferInfo(IntPtr h, out Info i);
    [DllImport("kernel32.dll")] static extern bool GetNumberOfConsoleInputEvents(IntPtr h, out uint n);
    [DllImport("kernel32.dll", EntryPoint = "ReadConsoleInputW")] static extern bool ReadConsoleInput(IntPtr h, [Out] Record[] r, uint len, out uint read);
    [DllImport("kernel32.dll")] static extern unsafe bool WriteFile(IntPtr h, byte* b, int len, out int done, IntPtr o);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWaitableTimerExW(IntPtr a, string n, uint flags, uint access);
    [DllImport("kernel32.dll")] static extern bool SetWaitableTimer(IntPtr h, ref long due, int period, IntPtr a, IntPtr b, bool resume);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll")] static extern bool SetConsoleCtrlHandler(CtrlHandler h, bool add);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string dev, int mode, ref DevMode m);

    IntPtr hin, hout, timer; uint oldIn, oldOut, oldCp; bool active; CtrlHandler handler;
    public int Cols, Rows;
    public bool Legacy;                 // this terminal does not report real key releases
    public bool FocusLost, Focused = true;
    readonly bool[] held = new bool[256];
    readonly double[] heldUntil = new double[256];
    public readonly List<int> Pressed = new List<int>();
    readonly Record[] rec = new Record[128];
    int instantUps; double lastDown; int lastVk;
    readonly Stopwatch clock = Stopwatch.StartNew();
    double nextFrame;

    // what is on screen now
    int[] pf, pb; char[] pc; bool repaint = true;
    byte[] buf = new byte[1 << 20]; int len;
    public int LastBytes;
    static readonly byte[][] num = MakeNum();
    static byte[][] MakeNum() { byte[][] n = new byte[1000][]; for (int i = 0; i < 1000; i++) n[i] = Encoding.ASCII.GetBytes(i.ToString()); return n; }

    public double Now { get { return clock.Elapsed.TotalSeconds; } }

    public static int RefreshRate()
    {
        DevMode m = new DevMode(); m.size = (ushort)Marshal.SizeOf(typeof(DevMode));
        if (EnumDisplaySettingsW(null, -1, ref m) && m.hz >= 30 && m.hz <= 1000) return (int)m.hz;
        return 60;
    }

    public bool Open(Action onClose)
    {
        hin = GetStdHandle(-10); hout = GetStdHandle(-11);
        if (!GetConsoleMode(hin, out oldIn) || !GetConsoleMode(hout, out oldOut)) return false;
        oldCp = GetConsoleOutputCP(); SetConsoleOutputCP(65001);
        SetConsoleMode(hin, 0x0080 | 0x0008);                 // no line editing, no quick-edit; tell us about resizes
        if (!SetConsoleMode(hout, 0x0001 | 0x0004 | 0x0008)) { SetConsoleMode(hin, oldIn); return false; } // escape codes on
        active = true;
        handler = delegate(uint kind) { if (onClose != null) onClose(); Close(); return false; };
        SetConsoleCtrlHandler(handler, true);
        timer = CreateWaitableTimerExW(IntPtr.Zero, null, 2, 0x1F0003); // high-resolution: precise waits without burning a core
        if (timer == IntPtr.Zero) timer = CreateWaitableTimerExW(IntPtr.Zero, null, 0, 0x1F0003);
        Raw("\x1b[?1049h\x1b[?25l\x1b[?7l\x1b[0m\x1b[2J\x1b]0;The Smallest Sun\x07");
        Measure();
        return true;
    }

    public void Close()
    {
        if (!active) return;
        active = false;
        Raw("\x1b[?2026l\x1b[0m\x1b[?7h\x1b[?25h\x1b[?1049l");
        SetConsoleMode(hin, oldIn); SetConsoleMode(hout, oldOut); SetConsoleOutputCP(oldCp);
    }

    unsafe void Raw(string s) { byte[] b = Encoding.UTF8.GetBytes(s); int d; fixed (byte* p = b) WriteFile(hout, p, b.Length, out d, IntPtr.Zero); }

    // True when the window changed size.
    public bool Measure()
    {
        Info i; if (!GetConsoleScreenBufferInfo(hout, out i)) return false;
        int c = Math.Max(1, i.win.R - i.win.L + 1), r = Math.Max(1, i.win.B - i.win.T + 1);
        if (c == Cols && r == Rows) return false;
        Cols = c; Rows = r; int n = c * r; pf = new int[n]; pb = new int[n]; pc = new char[n]; repaint = true;
        return true;
    }

    // ---- keys ------------------------------------------------------------------------------------

    static bool IsDirection(int vk) { return vk == 37 || vk == 39 || vk == 'A' || vk == 'D'; }

    public void ReadKeys()
    {
        Pressed.Clear(); FocusLost = false; double now = Now; uint n, got;
        while (GetNumberOfConsoleInputEvents(hin, out n) && n > 0)
        {
            if (!ReadConsoleInput(hin, rec, (uint)rec.Length, out got) || got == 0) break;
            for (int i = 0; i < got; i++)
            {
                if (rec[i].type == 0x10) { Focused = (rec[i].down & 0xFF) != 0; if ((rec[i].down & 0xFF) == 0) { FocusLost = true; Array.Clear(held, 0, 256); } continue; }
                if (rec[i].type != 1) continue;
                int vk = rec[i].vk & 255; if (vk == 0) continue;
                if (rec[i].down != 0)
                {
                    lastDown = now; lastVk = vk;
                    if (!held[vk] || Legacy) Pressed.Add(vk);
                    held[vk] = true;
                    if (Legacy)
                    {
                        heldUntil[vk] = IsDirection(vk) ? double.MaxValue : now + 0.22;
                        if (vk == 37 || vk == 'A') { held[39] = held['D'] = false; }
                        if (vk == 39 || vk == 'D') { held[37] = held['A'] = false; }
                        if (vk == 40 || vk == 'S') { held[37] = held[39] = held['A'] = held['D'] = false; }
                    }
                }
                else
                {
                    // Real fingers never release within the same few milliseconds. If that keeps happening,
                    // the terminal is inventing the releases, so walking switches to "tap to go, down to stop".
                    if (vk == lastVk && now - lastDown < 0.002) { if (++instantUps >= 3) Legacy = true; }
                    else if (vk == lastVk && now - lastDown > 0.02) { instantUps = 0; Legacy = false; }
                    if (!Legacy) held[vk] = false;
                }
            }
        }
        if (Legacy) for (int i = 0; i < 256; i++) if (held[i] && now > heldUntil[i]) held[i] = false;
    }
    public bool Held(int a, int b, int c) { return held[a] || held[b] || held[c]; }
    public void ReleaseAll() { Array.Clear(held, 0, 256); }

    // ---- frame timing ------------------------------------------------------------------------------

    public void WaitFrame(double seconds)
    {
        nextFrame += seconds; double now = Now;
        if (nextFrame < now - seconds * 2) nextFrame = now;
        double left = nextFrame - now;
        if (left <= 0) return;
        if (left > 0.0006) { long due = -(long)((left - 0.0004) * 1e7); SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false); WaitForSingleObject(timer, 200); }
        while (Now < nextFrame) System.Threading.Thread.SpinWait(20);
    }

    // ---- output --------------------------------------------------------------------------------------

    void B(byte b) { buf[len++] = b; }
    void N(int v) { byte[] d = num[v]; for (int i = 0; i < d.Length; i++) buf[len++] = d[i]; }
    void Colour(int kind, int c)
    {
        B(27); B((byte)'['); B((byte)kind); B((byte)'8'); B((byte)';'); B((byte)'2'); B((byte)';');
        N(c >> 16 & 255); B((byte)';'); N(c >> 8 & 255); B((byte)';'); N(c & 255); B((byte)'m');
    }

    public const char HALF = '\u2580';

    // Sends only the cells that changed. fg is the upper pixel and bg the lower one for HALF cells.
    public unsafe void Present(int[] fg, int[] bg, char[] ch)
    {
        len = 0; int need = fg.Length * 48 + 256; if (buf.Length < need) buf = new byte[need];
        foreach (char c in "\x1b[?2026h") B((byte)c); // draw the whole frame at once, no tearing
        if (repaint) { foreach (char c in "\x1b[0m\x1b[2J") B((byte)c); for (int i = 0; i < pc.Length; i++) pc[i] = '\0'; repaint = false; }
        int start = len, cf = -1, cb = -1, cx = -1, cy = -1;
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Cols; x++)
            {
                int i = y * Cols + x, f = fg[i], b = bg[i]; char c = ch[i];
                if (c == HALF && f == b) c = ' ';
                if (c == ' ') f = b;
                if (pc[i] == c && pf[i] == f && pb[i] == b) continue;
                pc[i] = c; pf[i] = f; pb[i] = b;
                if (cy != y || cx > x || cx < 0) { B(27); B((byte)'['); N(y + 1); B((byte)';'); N(x + 1); B((byte)'H'); }
                else if (cx < x) { B(27); B((byte)'['); if (x - cx > 1) N(x - cx); B((byte)'C'); }
                if (c == HALF && (f == cb || b == cf)) { int s = f; f = b; b = s; c = '\u2584'; } // same picture, fewer colour changes
                if (b != cb) { Colour('4', b); cb = b; }
                if (c != ' ' && f != cf) { Colour('3', f); cf = f; }
                if (c < 128) B((byte)c);
                else if (c < 0x800) { B((byte)(0xC0 | c >> 6)); B((byte)(0x80 | c & 63)); }
                else { B((byte)(0xE0 | c >> 12)); B((byte)(0x80 | c >> 6 & 63)); B((byte)(0x80 | c & 63)); }
                cx = x + 1; cy = y;
            }
        LastBytes = len - start;
        if (len == start) return;
        foreach (char c in "\x1b[?2026l") B((byte)c);
        int done, off = 0;
        fixed (byte* p = buf) while (off < len) { if (!WriteFile(hout, p + off, len - off, out done, IntPtr.Zero) || done <= 0) break; off += done; }
    }
}
