// The HD version's window and keyboard. It answers the same questions as Term.cs does for the terminal,
// so the game itself does not need to know which one it is running in.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public sealed class Term
{
    sealed class Win : Form
    {
        public Term owner;
        protected override void WndProc(ref Message m)
        {
            const int DOWN = 0x100, UP = 0x101, SYSDOWN = 0x104, SYSUP = 0x105;
            if (m.Msg == DOWN || m.Msg == SYSDOWN) { int vk = (int)m.WParam & 255; owner.Key(vk, true, ((long)m.LParam >> 30 & 1) != 0); if (m.Msg == DOWN || vk == 0x79) return; }
            if (m.Msg == UP || m.Msg == SYSUP) { owner.Key((int)m.WParam & 255, false, false); if (m.Msg == UP) return; }
            if (m.Msg == 0x112 && ((int)m.WParam & 0xFFF0) == 0xF100) return; // Alt alone must not open a menu and freeze the game
            if (m.Msg == 0x14) { m.Result = (IntPtr)1; return; }              // no background flash
            base.WndProc(ref m);
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string device;
        public ushort spec, driver, size, extra; public uint fields; public int x, y; public uint orient, fixedOut; public short color, duplex, yres, tt, collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string form;
        public ushort logPixels; public uint bits, width, height, flags, hz, a, b, c, d, e, f, g, h;
    }
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string dev, int mode, ref DevMode m);
    [DllImport("user32")] static extern bool SetProcessDPIAware();
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryW(string n);

    public int Cols = 142, Rows = HdRenderer.VIEW / 2; public bool Legacy, FocusLost, Closed; public int Every = 1; int every = 1; public bool AlwaysFocused; public bool Focused { get { return AlwaysFocused || !hidden && Form.ActiveForm == win; } } bool hidden; public int LastBytes;
    public readonly List<int> Pressed = new List<int>(); readonly List<int> waiting = new List<int>(); readonly bool[] held = new bool[256];
    public static bool FastChip = true;
    readonly Stopwatch clock = Stopwatch.StartNew(); Win win; bool full, vsync, lost; double next, pace = 0.01;

    public double Now { get { return clock.Elapsed.TotalSeconds; } }
    public int Width { get { return Math.Max(64, win.ClientSize.Width); } }
    public int Height { get { return Math.Max(64, win.ClientSize.Height); } }
    public bool Active { get { return win.WindowState != FormWindowState.Minimized; } }

    public static int RefreshRate()
    {
        DevMode m = new DevMode(); m.size = (ushort)Marshal.SizeOf(typeof(DevMode));
        return EnumDisplaySettingsW(null, -1, ref m) && m.hz >= 30 && m.hz <= 1000 ? (int)m.hz : 60;
    }

    // show = false keeps the window invisible; the tests use that.
    public bool Open(bool show, bool fullScreen)
    {
        try { SetProcessDPIAware(); } catch { }
        try { if (FastChip) LoadLibraryW("nvapi64.dll"); } catch { } // on laptops with two graphics chips this asks for the fast one
        win = new Win(); win.owner = this; win.Text = "The Smallest Sun"; win.BackColor = Color.Black; win.MinimumSize = new Size(860, 520); win.StartPosition = FormStartPosition.Manual; win.KeyPreview = true;
        Rectangle s = Screen.PrimaryScreen.WorkingArea; int w = Math.Min(1280, s.Width - 40), h = w * 9 / 16; win.ClientSize = new Size(w, h); win.Location = new Point(s.X + (s.Width - win.Width) / 2, s.Y + Math.Max(0, (s.Height - win.Height) / 2));
        win.FormClosing += delegate(object o, FormClosingEventArgs e) { Closed = true; e.Cancel = e.CloseReason == CloseReason.UserClosing; };
        win.Deactivate += delegate { lost = true; Array.Clear(held, 0, 256); };
        GL.Attach(win.Handle); vsync = GL.VSync(1);
        hidden = !show; if (show) { if (fullScreen) SetFull(true); win.Show(); win.Activate(); Cursor.Hide(); }
        return true;
    }
    public void Close() { if (win == null) return; Cursor.Show(); GL.Detach(); win.Dispose(); win = null; }

    public void SetFull(bool on)
    {
        if (on == full) return; full = on;
        if (on) { win.FormBorderStyle = FormBorderStyle.None; win.Bounds = Screen.FromControl(win).Bounds; }
        else
        {
            Rectangle s = Screen.FromControl(win).WorkingArea; win.FormBorderStyle = FormBorderStyle.Sizable; int w = Math.Min(1280, s.Width - 40); win.ClientSize = new Size(w, w * 9 / 16);
            win.Location = new Point(s.X + (s.Width - win.Width) / 2, s.Y + Math.Max(0, (s.Height - win.Height) / 2));
        }
    }
    public bool Full { get { return full; } }

    void Key(int vk, bool down, bool repeat) { if (down && !repeat) waiting.Add(vk); held[vk] = down; }

    public bool Measure() { int c = Math.Max(80, (int)Math.Round((double)HdRenderer.VIEW * Width / Height)); bool changed = c != Cols; Cols = c; return changed; }
    public void ReadKeys()
    {
        Application.DoEvents(); FocusLost = lost; lost = false; Pressed.Clear(); Pressed.AddRange(waiting); waiting.Clear();
        if (Pressed.Contains(0x7A)) SetFull(!full); // F11
    }
    public bool Held(int a, int b, int c) { return held[a] || held[b] || held[c]; }
    public void ReleaseAll() { Array.Clear(held, 0, 256); }

    // The display itself sets the pace. Only when that is not available, or nothing is visible, does the game wait by itself.
    public void Show(double seconds)
    {
        if (Every != every) { every = Every; vsync = GL.VSync(every); } seconds *= every;
        GL.Swap(); double now = Now; if (!Active) { System.Threading.Thread.Sleep(30); next = now; return; }
        pace += (now - next - pace) * 0.05; next = now;
        if (pace < seconds * (vsync ? 0.6 : 0.9)) System.Threading.Thread.Sleep(1); // the display is not holding us back, so do not race
    }
}
