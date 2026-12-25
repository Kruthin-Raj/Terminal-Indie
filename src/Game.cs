// THE SMALLEST SUN - the game loop, menus, story and saving.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

[assembly: AssemblyTitle("The Smallest Sun")]
[assembly: AssemblyVersion("2.0.0.0")]

public sealed class Game
{
    enum State { Title, Settings, Keys, Graphics, Wardrobe, Chapters, Cards, Play, Paused, Ending }

    const int DARKVOICE = 0xC9B8FF, WARM = 0xFFD28A, DIM = 0x8C88A8, WHITE = 0xF4F0FF;
    static readonly string[] Roman = { "I", "II", "III", "IV", "V", "VI", "*" };
    static readonly string[] Opening = {
        "One evening the sun went down, and did not come back.",
        "The world waited for it. Then the world grew cold.",
        "But far below everything, in the deepest hollow there is, one spark was still awake." };
    static readonly string[] Closing = {
        "The smallest sun climbed inside the great cold one, and gave it everything.",
        "It was the first time anyone had ever given some back.",
        "Morning came.",
        "And when evening came after it, the Dark came too: gently, carrying the stars.",
        "Nobody was afraid." };
    const string Secret = "Some nights, if you count very carefully, there are eighteen stars that were not there before.";
    static readonly string[] Goodnight = {
        "Eighteen stars, each one in its place.",
        "The smallest sun and the Dark sat for a while, and looked at them, and neither had to say anything.",
        "Then it was nearly morning, and there was work to do." };

    readonly Term term = new Term(); readonly Audio au = new Audio(); readonly Controls ctl = new Controls(); Save save;
#if HD
    readonly HdRenderer rd = new HdRenderer(); double gpu; int autoStep, sample;
#else
    readonly Renderer rd = new Renderer();
#endif
    int[] cf, cb; char[] cc; int zoom = 1, step = 4;
    State state = State.Title, back = State.Title; int sel, chapter; bool quit;
    double fpsAt; int fpsN, fps, targetFps; float slow;
    float clock, stateT;

    World w; Level lv; float acc, ppx, ppy, runTime, fadeIn; bool started, kept; int oldBest; float oldTime;
    Rival rival, mine; int recTick; float gap; string note; float noteT; bool hadPad;
    int waiting = -1; bool adding;
    float gx2, gy2, lostT, lostT2, giftShow, mothT; string giftName, giftText; int talk; bool nearKeeper; Inp hold1, hold2; const int KEEPERVOICE = 0xFFD9A0;
    readonly bool[] told = new bool[64]; readonly Queue<string> lines = new Queue<string>(); string line; float lineT; int typed;
    float emberT, moteT; double burnSfx;
    string[] cards; int card; float cardT; bool thenPlay;

    // --demo: the solver plays through the real game
    List<byte> route; int tick; bool demo; readonly StringBuilder log = new StringBuilder(); double worst; long bytes, frames; double work;

    // ---- start-up -----------------------------------------------------------------------------------

    static string Arg(string[] a, string name, string otherwise)
    {
        for (int i = 0; i < a.Length; i++) if (a[i] == name) return i + 1 < a.Length && !a[i + 1].StartsWith("--") ? a[i + 1] : "";
        return otherwise;
    }

    [STAThread]
    public static int Main(string[] args)
    {
        if (Arg(args, "--verify", null) != null) return Dev.Verify(int.Parse("0" + Arg(args, "--verify", "")) - 1) ? 0 : 1;
        if (Arg(args, "--window", null) != null && Relaunch(args)) return 0;
        Game g = new Game();
        try { return g.Run(args); }
        catch (Exception e)
        {
            g.ctl.Stick.Stop(); g.au.Stop(); g.term.Close();
#if HD
            System.Windows.Forms.MessageBox.Show("The Smallest Sun stopped because of an error:\n\n" + e, "The Smallest Sun");
#else
            Console.Error.WriteLine("The Smallest Sun stopped because of an error:\n" + e);
#endif
            return 1;
        }
    }

    // Only with --window: open a separate full-screen Windows Terminal instead of playing right here.
    static bool Relaunch(string[] args)
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WT_SESSION"))) return false;
        string wt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\wt.exe");
        if (!File.Exists(wt)) return false;
        try
        {
            string exe = Assembly.GetExecutingAssembly().Location;
            ProcessStartInfo p = new ProcessStartInfo(wt, "-w -1 -F new-tab --title \"The Smallest Sun\" \"" + exe + "\" " + string.Join(" ", args).Replace("--window", ""));
            p.UseShellExecute = false; Process.Start(p);
            Console.WriteLine("Opening The Smallest Sun in Windows Terminal...  (F11 leaves full screen)");
            return true;
        }
        catch { return false; }
    }

    int Run(string[] args)
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        string d = Arg(args, "--demo", null); demo = d != null;
        save = demo ? new Save() : Save.Load(Path.Combine(dir, "save.txt"));
        int want; targetFps = int.TryParse(Arg(args, "--fps", ""), out want) && want >= 30 && want <= 1000 ? want : Term.RefreshRate();
#if HD
        term.Open(Arg(args, "--hidden", null) == null, Arg(args, "--windowed", null) == null && !save.window); rd.Start(); if (Arg(args, "--symbols", null) != null) save.letters = true; if (Arg(args, "--real", null) != null) save.letters = false;
#else
        if (!term.Open(delegate { save.Store(); }))
        {
            Console.Error.WriteLine("This game needs a real terminal window. Double-click SmallestSun.exe, or run it from Windows Terminal.");
            return 1;
        }
#endif
        System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
        if (Arg(args, "--no-controller", null) != null) ctl.Stick.Fake = delegate { return null; };
        ctl.Use(save, term); au.Volume(save.musicVol, save.soundVol); au.MusicOn = save.music; au.Music(Levels.TitleSong, 0.5f);
#if HD
        ApplyGraphics();
#endif
        if (Arg(args, "--mute", null) == null) au.Start();
        if (demo) { int n; chapter = int.TryParse(d, out n) ? Math.Max(1, Math.Min(Levels.Count, n)) - 1 : 0; Begin(chapter); }

        double last = term.Now;
        while (!quit)
        {
#if !HD
            term.WaitFrame(1.0 / targetFps);
#endif
            double now = term.Now; float dt = (float)Math.Min(0.05, now - last); last = now;
            clock += dt; stateT += dt;
            fpsN++; if (now - fpsAt >= 0.5) { fps = (int)Math.Round(fpsN / (now - fpsAt)); fpsN = 0; fpsAt = now; }
            term.Measure(); term.ReadKeys();
#if HD
            if (term.Closed) quit = true;
            if (save.window == term.Full && !demo) save.window = !term.Full; // F11 was pressed
#endif
            if (term.FocusLost && state == State.Play && !demo && !w.done) Pause();
            bool fits = Fit();
            if (!fits)
            {
                foreach (int k in term.Pressed) if (k == 27 || k == 'Q') quit = true;
                Clear(0x0A0A14); Centre(term.Rows / 2 - 1, "Please make this terminal a little bigger", WARM); Centre(term.Rows / 2, "It needs 80 x 24 characters and has " + term.Cols + " x " + term.Rows + ". Drag it larger, or press Ctrl and minus. Q quits.", DIM);
                if (state == State.Play && !w.done) Pause();
            }
            else Frame(dt);
#if HD
            rd.Finish();
            // How long the graphics card needs is looked at now and then. Waiting for it after every frame would keep a processor core busy for nothing.
            if (++sample % 12 == 0) { GL.Finish(); gpu += (term.Now - now - gpu) * 0.12; }
            if (save.quality == 0 && autoStep < Steps.Length - 1 && gpu > 0.80 / targetFps * (save.limit == 2 ? 4 : save.limit + 1) && stateT > 1.5f) { autoStep++; ApplyGraphics(); gpu = 0.3 / targetFps; } // a slow graphics chip gets a softer picture, not a slower game
            bool still = state != State.Play; term.Every = Math.Max(save.limit == 2 ? 4 : save.limit + 1, still && targetFps >= 100 ? 2 : 1); // menus do not need every frame
            term.Show(1.0 / targetFps); worst = Math.Max(worst, 0); frames++;
        }
#else
            term.Present(cf, cb, cc);
            double took = term.Now - now; work += took; frames++; bytes += term.LastBytes; worst = Math.Max(worst, took);
            // If the terminal cannot keep up, send slightly coarser colours; go back when there is room again.
            slow += ((float)took - slow) * 0.03f;
            if (slow > 0.9f / targetFps && step < 16) { step *= 2; slow = 0.5f / targetFps; }
            else if (slow < 0.22f / targetFps && step > 4) { step /= 2; slow = 0.5f / targetFps; }
        }
#endif
        ctl.Stick.Stop(); save.Store(); au.Stop(); term.Close();
        string lf = Arg(args, "--log", null);
        if (!string.IsNullOrEmpty(lf))
        {
            log.AppendLine("window " + term.Cols + "x" + term.Rows + "  target " + targetFps + "  frames " + frames + "  avg fps " + (frames / clock).ToString("0.0") + "  avg work ms " + (work / frames * 1000).ToString("0.00") + "  worst ms " + (worst * 1000).ToString("0.0")
                + "  avg KB/frame " + (bytes / 1024.0 / frames).ToString("0.0") + "  colour step " + step + "  audio " + au.Working + "  legacy keys " + term.Legacy);
            File.WriteAllText(lf, log.ToString());
        }
        return 0;
    }

#if HD
    // ---- the HD version: real pixels and proper lettering ------------------------------------------------------

    // Positions are given in the same rows and columns as in the terminal; a row is 1/40 of the window height.
    const float GAP = 1.5f; float RowH { get { return rd.PH / (float)term.Rows; } } float ColW { get { return rd.PW / (float)term.Cols; } }
    bool Fit() { rd.SetWindow(term.Width, term.Height); return true; }
    void Blit() { }
    void Clear(int c) { rd.Blank(); }
    void Text(float x, float y, string s, int colour) { rd.Write(HdRenderer.SMALL, x * ColW, y * RowH, s, s.Length, 0, colour, colour, 1, 1); }
    void Centre(float y, string s, int colour) { rd.Write(HdRenderer.SMALL, rd.PW / 2f, y * RowH, s, s.Length, 1, colour, colour, 1, 1); }
    void Heading(float y, string s, int colour) { rd.Write(HdRenderer.UI, rd.PW / 2f, y * RowH, s, s.Length, 1, colour, colour, 1, 1); }
    void Shade(float x0, float y0, float w0, float h0, float k)
    {
        if (w0 >= term.Cols) rd.Panel(-9, -9, rd.PW + 18, rd.PH + 18, 0, 0x06050E, 0x06050E, 1 - k); else rd.Panel(x0 * ColW, y0 * RowH, w0 * ColW, h0 * RowH, RowH * 0.6f, 0x120E20, 0x0A0814, 0.80f);
    }
    void Typed(float y, string s, int shown, int colour)
    {
        List<string> l = Wrap(s, 60); float widest = 0; foreach (string a in l) widest = Math.Max(widest, rd.Width(HdRenderer.STORY, a, 1));
        float lh = RowH * GAP, top = y * RowH; if (state != State.Cards && shown > 0) rd.Glow(rd.PW / 2f, top + lh * l.Count / 2, widest * 0.62f + RowH * 2, lh * l.Count * 0.5f + RowH * 2, 0x05040C, state == State.Ending ? 0.22f : 0.72f);
        foreach (string a in l) { rd.Write(HdRenderer.STORY, rd.PW / 2f, top, a, Math.Max(0, shown), 1, colour, colour, 1, 1); shown -= a.Length + 1; top += lh; }
    }
    void Items(float y, string[] items)
    {
        for (int i = 0; i < items.Length; i++)
        {
            string s = items[i].Trim(); int cut = s.IndexOf("   "); string value = cut > 0 ? s.Substring(cut).Trim() : null; if (cut > 0) s = s.Substring(0, cut);
            float py = (y + i * GAP) * RowH, mid = rd.PW / 2f, half = RowH * (value == null ? 5.2f : 7f); int c = i == sel ? 0xFFE2A8 : 0xA9A3C6;
            if (i == sel) rd.Panel(mid - half, py + RowH * 0.03f, half * 2, RowH * 1.36f, RowH * 0.68f, 0xB8622A, 0x7A3420, 0.62f);
            if (value == null) rd.Write(HdRenderer.UI, mid, py, s, s.Length, 1, c, c, 1, 1);
            else { rd.Write(HdRenderer.UI, mid - half + RowH, py, s, s.Length, 0, c, c, 1, 1); rd.Write(HdRenderer.UI, mid + half - RowH, py, value, value.Length, 2, c, c, 1, 1); }
        }
    }
    static readonly int[] StepQuality = { 3, 2, 2, 1, 1 }; static readonly float[] Steps = { 1, 1, 0.75f, 0.75f, 0.5f };
    void ApplyGraphics() { float chosen = save.scale == 0 ? 1 : save.scale == 1 ? 0.75f : 0.5f; rd.SetQuality(save.quality == 0 ? StepQuality[autoStep] : save.quality); rd.SetScale(save.quality == 0 ? Math.Min(chosen, Steps[autoStep]) : chosen); }
    static string Row(string label, string value) { return label + "   " + value; }
    void Frost(float k) { rd.Frost = k * (save.letters ? 0.85f : 0.8f + 0.2f * (float)Math.Sin(clock * 5)); }
    void Gems(float x, float y, int mask) { for (int i = 0; i < 3; i++) rd.Gem((x + i * 2.1f) * ColW, y * RowH, RowH * 0.40f, (mask >> i & 1) != 0 ? 0x9FE8FF : 0x6C7C9C, (mask >> i & 1) != 0); }
    void Hud()
    {
        float h = Math.Max(0, Math.Min(1, w.heat / 100)), x = 2 * ColW, y = 1.1f * RowH, wd = 25 * ColW, ht = RowH * 0.62f; int hot = Renderer.Mix(0x78ACFF, 0xFFA93A, Math.Min(1, w.heat / 55)); if (w.heat < 25 && (int)(clock * 5) % 2 == 0) hot = 0xE8F2FF;
        rd.Panel(x - 3, y - 3, wd + 6, ht + 6, ht, 0x0A0814, 0x0A0814, 0.72f); if (h > 0.01f) { rd.Panel(x, y, Math.Max(ht, wd * h), ht, ht, Renderer.Mix(hot, 0xFFFFFF, 0.38f), Renderer.Mix(hot, 0x802818, 0.25f), 1); rd.Glow(x + Math.Max(ht, wd * h) - ht / 2, y + ht / 2, ht * 1.7f, ht * 1.7f, hot, 0.55f); }
        bool ready = w.dashReady && w.dashCd <= 0; float fx = x + wd + ht * 1.7f; rd.Panel(fx - ht * 0.62f, y + ht / 2 - ht * 0.62f, ht * 1.24f, ht * 1.24f, ht, ready ? 0xFFF0B8 : 0x3A3450, ready ? 0xFF9A3C : 0x2A2640, 1); if (ready) rd.Glow(fx, y + ht / 2, ht * 1.8f, ht * 1.8f, 0xFFB050, 0.5f);
        if (lv.stars.Count == 0) Gems(33.5f, 1.41f, w.shardMask); else { string st = Count(w.starMask) + " / " + lv.stars.Count; rd.Gem(33.5f * ColW, 1.41f * RowH, RowH * 0.40f, 0xD8E0FF, true); rd.Write(HdRenderer.SMALL, 35 * ColW, 0.75f * RowH, st, st.Length, 0, 0xC8D0F4, 0xC8D0F4, 1, 1); }
        if (w.guest != null) { float g2 = w.guest.dead ? 0 : Math.Max(0, Math.Min(1, w.guest.heat / 100)), y2 = y + ht * 1.9f, w2 = wd * 0.7f; int c2 = Wardrobe.Mid(rd.flame2, clock); rd.Panel(x - 3, y2 - 3, w2 + 6, ht * 0.75f + 6, ht, 0x0A0814, 0x0A0814, 0.72f); if (g2 > 0.01f) rd.Panel(x, y2, Math.Max(ht, w2 * g2), ht * 0.75f, ht, Renderer.Mix(c2, 0xFFFFFF, 0.3f), c2, 1); }
        string r = Clock(runTime) + (save.showFps ? "    " + fps + " fps" : ""); rd.Write(HdRenderer.SMALL, rd.PW - 2 * ColW, 0.75f * RowH, r, r.Length, 2, 0xA7A2C2, 0xA7A2C2, 1, 1);
        if (lv.arena != null && w.boss.awake && !w.boss.over)
        {
            Centre(2.2f, "THE LONG WINTER", 0xC4DCFF); for (int i = 0; i < 3; i++) { bool past = i < w.boss.phase; float half = i == w.boss.phase ? (w.boss.phase == 2 ? Count(w.boss.lit) / 3f : w.boss.hits / 2f) : past ? 1 : 0; float bx = rd.PW / 2f + (i - 1.5f) * 9 * ColW; rd.Panel(bx + ColW * 0.4f, 3.75f * RowH, 8.2f * ColW, RowH * 0.26f, RowH * 0.13f, 0x2A3858, 0x1C2844, 0.85f); if (half > 0) rd.Panel(bx + ColW * 0.4f, 3.75f * RowH, 8.2f * ColW * half, RowH * 0.26f, RowH * 0.13f, 0xFFC070, 0xFF8030, 1); }
        }
    }
    void Note() { if (noteT > 0) Heading(5.2f, note, gap < 0 ? 0xFFD890 : 0x9CC4FF); }
#else
    const int GAP = 1;
    static string Row(string label, string value) { return label.PadRight(15) + value.PadLeft(9); }
    void Note() { if (noteT > 0) Centre(3, note, gap < 0 ? 0xFFD890 : 0x9CC4FF); }
    void Heading(int y, string s, int colour) { Centre(y, s, colour); }

    // ---- turning pixels and text into character cells ----------------------------------------------------

    bool Fit()
    {
        int n = term.Cols * term.Rows; if (cf == null || cf.Length != n) { cf = new int[n]; cb = new int[n]; cc = new char[n]; }
        if (term.Cols < 80 || term.Rows < 24) return false;
        zoom = Math.Max(1, Math.Min(term.Cols / 130, term.Rows * 2 / 64)); // very small fonts: keep the hero a sensible size
        rd.Resize((term.Cols + zoom - 1) / zoom, (term.Rows * 2 + zoom - 1) / zoom);
        return true;
    }
    int Q(int v) { v += step / 2; if (v > 255) v = 255; return v & -step; }
    static int Bright(int c) { return Math.Max(c >> 16 & 255, Math.Max(c >> 8 & 255, c & 255)); }

    // The symbol look: every character cell shows one ordinary keyboard symbol, coloured by the light that falls on it.
    void BlitSymbols()
    {
        int W = term.Cols, H = term.Rows;
        for (int y = 0; y < H; y++)
        {
            int a = y * 2 / zoom * rd.VW, b = (y * 2 + 1) / zoom * rd.VW;
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x, ia = a + x / zoom, ib = b + x / zoom, p = rd.pix[ia], q = rd.pix[ib], bp = Bright(p), bq = Bright(q);
                char c = bp >= bq && rd.sym[ia] != ' ' || rd.sym[ib] == ' ' ? rd.sym[ia] : rd.sym[ib];
                int ink = bp >= bq ? p : q, top = Math.Max(bp, bq);
                bool figure = c == '\0';                       // the hero and the Cold: solid colour, their faces go on top
                if (figure) c = '#';
                else if (c == ' ' && top >= 12)                // open air is filled too, always with the same quiet symbol
                    c = ':';
                float up = top == 0 ? 1 : Math.Min(255, top * 1.32f + Math.Min(26, top)) / top;
                ink = Renderer.Mul(ink, up); int back = Renderer.Mul(Renderer.Mix(p, q, 0.5f), figure ? 0.80f : 0.55f);
                cf[i] = Q(ink >> 16 & 255) << 16 | Q(ink >> 8 & 255) << 8 | Q(ink & 255); cb[i] = Q(back >> 16 & 255) << 16 | Q(back >> 8 & 255) << 8 | Q(back & 255); cc[i] = c;
            }
        }
        if (zoom > 1) return;
        // faces: dark lines on a bright body, bright lines on a dark one
        foreach (Renderer.Stamp s in rd.stamps)
        {
            int y = s.y >> 1; if (y < 0 || y >= H) continue;
            for (int k = 0; k < s.text.Length; k++) { int x = s.x + k; if (x >= 0 && x < W && s.text[k] != ' ') { int i = y * W + x; cc[i] = s.text[k]; cf[i] = Bright(cb[i]) > 105 ? 0x241018 : s.colour; } }
        }
    }

    void Blit()
    {
        if (!save.blocks) { BlitSymbols(); return; }
        int W = term.Cols, H = term.Rows;
        for (int y = 0; y < H; y++)
        {
            int a = y * 2 / zoom * rd.VW, b = (y * 2 + 1) / zoom * rd.VW;
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x, p = rd.pix[a + x / zoom], q = rd.pix[b + x / zoom];
                cf[i] = Q(p >> 16 & 255) << 16 | Q(p >> 8 & 255) << 8 | Q(p & 255); cb[i] = Q(q >> 16 & 255) << 16 | Q(q >> 8 & 255) << 8 | Q(q & 255); cc[i] = Term.HALF;
            }
        }
    }
    void Clear(int c) { for (int i = 0; i < cf.Length; i++) { cf[i] = cb[i] = c; cc[i] = ' '; } }
    void Text(int x, int y, string s, int colour)
    {
        if (y < 0 || y >= term.Rows) return;
        for (int k = 0; k < s.Length; k++, x++)
        {
            if (x < 0 || x >= term.Cols) continue;
            int i = y * term.Cols + x;
            if (cc[i] == Term.HALF) // darken bright scenery just enough to read the letters, and leave dark scenery alone
            {
                int m = Renderer.Mix(cf[i], cb[i], 0.5f), top = Math.Max(m >> 16 & 255, Math.Max(m >> 8 & 255, m & 255));
                cb[i] = (top > 44 ? Renderer.Mul(m, 44f / top) : m) & 0xFCFCFC;
            }
            else if (!save.blocks && Bright(cb[i]) > 30) cb[i] = Renderer.Mul(cb[i], 30f / Bright(cb[i]));
            cc[i] = s[k]; cf[i] = colour;
        }
    }
    void Centre(int y, string s, int colour) { if (!save.blocks) s = " " + s + " "; Text((term.Cols - s.Length) / 2, y, s, colour); }
    void Shade(int x0, int y0, int w0, int h0, float k)
    {
        for (int y = Math.Max(0, y0); y < Math.Min(term.Rows, y0 + h0); y++) for (int x = Math.Max(0, x0); x < Math.Min(term.Cols, x0 + w0); x++)
            { int i = y * term.Cols + x; cf[i] = Renderer.Mul(cf[i], k); cb[i] = Renderer.Mul(cb[i], k); }
    }
#endif
    static List<string> Wrap(string s, int width)
    {
        List<string> l = new List<string>(); string cur = "";
        foreach (string word in s.Split(' '))
        {
            if (cur.Length > 0 && cur.Length + 1 + word.Length > width) { l.Add(cur); cur = word; }
            else cur = cur.Length == 0 ? word : cur + " " + word;
        }
        l.Add(cur); return l;
    }
#if !HD
    // Shows the first `shown` letters of a wrapped text; lines stay put while they are being typed.
    void Typed(int y, string s, int shown, int colour)
    {
        foreach (string l in Wrap(s, Math.Min(64, term.Cols - 8)))
        {
            int n = Math.Max(0, Math.Min(l.Length, shown)); shown -= l.Length + 1;
            if (n > 0) { if (save.blocks) Text((term.Cols - l.Length) / 2, y, l.Substring(0, n), colour); else Text((term.Cols - l.Length) / 2 - 1, y, " " + l.Substring(0, n) + " ", colour); }
            y++;
        }
    }

#endif

    // ---- one frame ------------------------------------------------------------------------------------

    static int Count(int mask) { int n = 0; for (; mask != 0; mask &= mask - 1) n++; return n; }
    string OkName { get { return ctl.UsingPad ? "A" : "SPACE"; } }
    string BackName { get { return ctl.UsingPad ? "B" : "ESC"; } }
    void Buzz(float low, float high, float seconds) { if (save.rumble && ctl.UsingPad && !demo) ctl.Stick.Rumble(low, high, seconds); }

    void Go(State s) { state = s; stateT = 0; sel = 0; }
    void Pause() { Go(State.Paused); au.Hush(true); term.ReleaseAll(); ctl.Stick.Stop(); }

    void Frame(float dt)
    {
        ctl.Update(dt, term.Focused);
        if (hadPad && !ctl.Stick.Connected && ctl.UsingPad && state == State.Play && !w.done && !demo) Pause(); // the controller went away
        hadPad = ctl.Stick.Connected; if (noteT > 0) noteT -= dt;
        if (waiting < 0 && state != State.Cards)
        {
            if (ctl.Hit(Act.Music)) { save.music = !save.music; au.MusicOn = save.music; }
            if (ctl.Hit(Act.Look)) SwitchLook();
        }
#if HD
        if (waiting < 0) foreach (int k in term.Pressed) if (k == 0xBB || k == 0x6B) rd.SymbolSize(1); else if (k == 0xBD || k == 0x6D) rd.SymbolSize(-1); // + and -
        rd.Letters = save.letters; Dress();
#else
        rd.Symbols = !save.blocks; Dress();
#endif
        switch (state)
        {
            case State.Title: Title(dt); break;
            case State.Settings: Settings(dt); break;
            case State.Keys: Keys(dt); break;
            case State.Wardrobe: Clothes(dt); break;
#if HD
            case State.Graphics: Graphics(dt); break;
#endif
            case State.Chapters: Chapters(dt); break;
            case State.Cards: Cards(dt); break;
            case State.Play: Play(dt); break;
            case State.Paused: Paused(); break;
            case State.Ending: Ending(dt); break;
        }
    }

    void SwitchLook()
    {
#if HD
        save.letters = !save.letters;
#else
        save.blocks = !save.blocks;
#endif
    }

    // Moves the selection and returns the chosen item, or -1.
    int Menu(int count)
    {
        if (ctl.Up) { sel = (sel + count - 1) % count; au.Play(Sfx.Move, 0, 0); }
        else if (ctl.Down) { sel = (sel + 1) % count; au.Play(Sfx.Move, 0, 0); }
        else if (ctl.Ok) { au.Play(Sfx.Select, 0, 0); return sel; }
        return -1;
    }
    int Slide() { int d = ctl.Right ? 1 : ctl.Left ? -1 : 0; if (d != 0) au.Play(Sfx.Move, 0, 0); return d; }
    bool Esc() { return ctl.Back; }
#if !HD
    void Items(int y, string[] items)
    {
        for (int i = 0; i < items.Length; i++)
            if (i == sel) Centre(y + i, ">  " + items[i] + "  <", WARM); else Centre(y + i, items[i], DIM);
    }
#endif

    void Backdrop(float dt, int theme, float sunrise)
    {
        moteT -= dt; if (moteT < 0) { moteT = 0.10f; rd.Spawn(rd.Rnd(0, rd.VW), rd.VH + 1, rd.Rnd(-3, 3), rd.Rnd(-14, -6), rd.Rnd(3, 6), 0xFF9040, 0, 0); }
        rd.UpdateParts(dt); rd.Backdrop(clock, theme, sunrise);
    }

    string Hints()
    {
        string move = ctl.UsingPad ? "STICK" : save.keys[0][0] == 37 && save.keys[1][0] == 39 ? "ARROWS" : Controls.KeyName(save.keys[0][0]) + " " + Controls.KeyName(save.keys[1][0]);
        string s = move + " move   " + ctl.Hint(Act.Jump) + " jump   " + ctl.Hint(Act.Flare) + " flare   " + (ctl.UsingPad ? "MENU" : "ESC") + " pause";
#if HD
        return s + "   " + (ctl.UsingPad ? "" : Controls.KeyName(save.keys[(int)Act.Look][0]) + " symbols   F11 window");
#else
        return s + (ctl.UsingPad ? "" : "   " + Controls.KeyName(save.keys[(int)Act.Look][0]) + " look");
#endif
    }

    void Title(float dt)
    {
        string[] items = { save.unlocked > 1 || save.finished ? "Continue" : "Begin", "Chapters", "Settings", "Wardrobe", "Two players:  " + (save.two == 0 ? "no" : save.two == 1 ? "one keyboard" : "and controller"), "Quit" };
        int c = Menu(items.Length);
        Backdrop(dt, Levels.TitleTheme, 0);
        int big = rd.VW > 150 ? 3 : 2, y = (int)(rd.VH * 0.13f);
        rd.BigText("THE SMALLEST", rd.VW / 2, y, 1, 0xE8D8FF, 0xA890E0, clock);
        bool sy = rd.Symbols; int below = sy ? 12 : 8, size = sy ? (rd.VH > 72 ? 4 : 2) : big + 1, high = sy ? 5 * size : 5 * (big + 1);
        rd.BigText("SUN", rd.VW / 2, y + below, size, 0xFFF6C8, 0xFF8A30, clock);
        Blit();
        int row = Math.Max((y + below + high + (sy ? 2 : 5)) * zoom / 2 + 1, term.Rows / 2);
        Items(row, items);
        if (save.Total > 0 && save.two == 0) Centre(term.Rows - 1, save.Total + " of 18 star shards" + (save.SecretOpen && save.best[Levels.Secret] <= 0 ? "     Something new is waiting in Chapters" : ""), 0x9FE8FF);
        if (save.two != 0) { Centre(term.Rows - (GAP > 1 ? 3 : 2), ctl.Shared ? "first  " + Controls.OneHint : "first  the keyboard, with your own keys", 0xFFC890); Centre(term.Rows - (GAP > 1 ? 2 : 1), ctl.Shared ? "second  " + Controls.TwoHint : ctl.Stick.Connected ? "second  the controller" : "second  please connect a controller", ctl.Shared || ctl.Stick.Connected ? 0x90C8FF : 0xFFB0A0); }
        else Centre(term.Rows - 2, Hints(), DIM);
        if (term.Legacy) Centre(0, "Walking here: tap left or right to go, tap " + Controls.KeyName(save.keys[(int)Act.Down][0]) + " to stop.", 0xFFB0A0);
        if (c == 0) { int n = Math.Min(save.unlocked, Levels.Main) - 1; if (n == 0 && !save.finished) ShowCards(Opening, 0, true); else Begin(n); }
        if (c == 1) Go(State.Chapters);
        if (c == 2) { back = State.Title; Go(State.Settings); }
        if (c == 3) Go(State.Wardrobe);
        if (c == 4) save.two = (save.two + 1) % 3;
        if (c == 5) quit = true;
    }

    void Settings(float dt)
    {
        List<string> items = new List<string>();
        items.Add(Row("Music", save.music ? save.musicVol.ToString() : "off")); items.Add(Row("Sound", save.soundVol == 0 ? "off" : save.soundVol.ToString())); items.Add(Row("Gentle mode", save.gentle ? "on" : "off"));
#if HD
        items.Add(Row("Look", save.letters ? "symbols" : "real")); items.Add("Controls"); items.Add("Graphics");
#else
        items.Add(Row("Look", save.blocks ? "blocks" : "symbols")); items.Add("Controls");
#endif
        items.Add("Back"); int before = sel, c = Menu(items.Count), d = Slide();
        Behind(dt); int y = term.Rows / 2 - 6; Heading(y, "S E T T I N G S", WHITE); Items(y + 2, items.ToArray());
        string help = sel < 2 ? "Left and right change the volume." : sel == 2 ? "You no longer cool down, and the Cold is slower and kinder. Times are not kept." : sel == 3 ? "How the world is drawn." : sel == 4 ? "Change your keys and controller buttons." : sel == items.Count - 1 ? "" : "Quality, resolution and speed, for slower computers.";
        Centre(y + 3 + items.Count * GAP + 1, help, DIM);
        if (before == sel)
        {
            if (sel == 0 && (c == 0 || d != 0)) { if (c == 0) save.music = !save.music; else { save.musicVol = Math.Max(0, Math.Min(10, (save.music ? save.musicVol : 0) + d)); save.music = save.musicVol > 0; if (save.musicVol == 0) save.musicVol = 1; } au.MusicOn = save.music; au.Volume(save.musicVol, save.soundVol); }
            if (sel == 1 && (c == 1 || d != 0)) { save.soundVol = c == 1 ? (save.soundVol > 0 ? 0 : 8) : Math.Max(0, Math.Min(10, save.soundVol + d)); au.Volume(save.musicVol, save.soundVol); au.Play(Sfx.Lantern, 0, 0); }
            if (sel == 2 && (c == 2 || d != 0)) { save.gentle = !save.gentle; if (w != null && !demo) { w.gentle = save.gentle; if (save.gentle) kept = false; } }
            if (sel == 3 && (c == 3 || d != 0)) SwitchLook();
        }
        if (c == 4) { Go(State.Keys); return; }
#if HD
        if (c == 5) { Go(State.Graphics); return; }
#endif
        if (c == items.Count - 1 || Esc()) { save.Store(); Go(back); }
    }

    // the title sky, or the paused game, behind a settings screen
    void Behind(float dt)
    {
        if (back == State.Title) Backdrop(dt, Levels.TitleTheme, 0); else rd.Draw(w, w.px, w.py, clock);
        Blit(); Shade(0, 0, term.Cols, term.Rows, 0.42f);
    }

    void Keys(float dt)
    {
        const int EXTRA = Controls.Count; int count = EXTRA + 4;
        if (waiting >= 0) // the next thing pressed becomes the new key
        {
            int k = ctl.RawKey, b = ctl.RawPad; Act a = (Act)waiting;
            if (k == 27) { waiting = -1; note = null; }
            else if (k != 0) { if (Controls.Bind(save, a, k, adding)) { waiting = -1; note = null; au.Play(Sfx.Select, 0, 0); save.Store(); } else note = "The game needs that key for itself. Try another one."; }
            else if (b != 0) { if (Controls.BindPad(save, a, b)) { waiting = -1; note = null; au.Play(Sfx.Select, 0, 0); save.Store(); } else note = "Moving and the MENU button stay as they are on a controller."; }
            DrawKeys(dt, count); return;
        }
        int before = sel, c = Menu(count); bool more = ctl.Right && sel < EXTRA && before == sel, flip = ctl.Left || ctl.Right;
        if (c >= 0 && c < EXTRA || more) { waiting = sel; adding = more; note = null; }
        if ((c == EXTRA || flip && sel == EXTRA && before == sel)) save.upJumps = !save.upJumps;
        if ((c == EXTRA + 1 || flip && sel == EXTRA + 1 && before == sel)) { save.rumble = !save.rumble; Buzz(0.4f, 0.6f, 0.25f); }
        if (c == EXTRA + 2) { save.keys = Controls.DefaultKeys(); save.pad = Controls.DefaultPad(); save.upJumps = true; }
        DrawKeys(dt, count);
        if (c == EXTRA + 3 || Esc()) { save.Store(); term.ReleaseAll(); Go(State.Settings); sel = 4; }
    }

    void DrawKeys(float dt, int count)
    {
        const int EXTRA = Controls.Count; Behind(dt); int y = term.Rows / 2 - (GAP > 1 ? 14 : 10); Heading(y, "C O N T R O L S", WHITE);
        for (int i = 0; i < count; i++)
        {
            int tone = i == sel ? WARM : 0xB4AECC; string a = i < EXTRA ? Controls.Names[i] : i == EXTRA ? "Up also jumps" : i == EXTRA + 1 ? "Rumble" : i == EXTRA + 2 ? "Put everything back to normal" : "Back", k = "", b = "";
            if (i < EXTRA) { k = i == waiting ? (adding ? "+ press a key" : "press a key") : ctl.KeysOf((Act)i); b = i < (int)Act.Jump ? "stick or cross" : Controls.PadName(save.pad[i]); } else if (i == EXTRA) k = save.upJumps ? "on" : "off"; else if (i == EXTRA + 1) k = save.rumble ? "on" : "off";
#if HD
            float ry = y + 3.2f + i * 1.55f, left = term.Cols / 2f - 36; if (i == sel) rd.Panel((left - 1.5f) * ColW, (ry + 0.02f) * RowH, 75 * ColW, RowH * 1.38f, RowH * 0.68f, 0xB8622A, 0x7A3420, 0.55f);
            rd.Write(HdRenderer.UI, left * ColW, ry * RowH, a, a.Length, 0, tone, tone, 1, 1); rd.Write(HdRenderer.UI, (left + 24) * ColW, ry * RowH, k, k.Length, 0, i == waiting ? 0xFFFFFF : tone, tone, 1, 1); rd.Write(HdRenderer.UI, (left + 72) * ColW, ry * RowH, b, b.Length, 2, tone, tone, 1, 1);
#else
            Centre(y + 2 + i, (i == sel ? "> " : "  ") + a.PadRight(i >= EXTRA + 2 ? 30 : 17) + (i >= EXTRA + 2 ? "" : k.PadRight(31)) + b.PadLeft(i >= EXTRA + 2 ? 34 : 16), tone);
#endif
        }
        string help = waiting >= 0 ? note ?? "Press the new key or controller button for " + Controls.Names[waiting].ToUpperInvariant() + ".   ESC leaves it as it was." : sel < EXTRA ? OkName + " set a new key     RIGHT add another key     " + BackName + " back" : BackName + " back";
#if HD
        Centre(y + 3.2f + count * 1.55f + 1, help, waiting >= 0 ? 0xFFF0D0 : DIM);
#else
        Centre(y + 3 + count, help, waiting >= 0 ? 0xFFF0D0 : DIM);
#endif
    }

#if HD
    void Graphics(float dt)
    {
        string[] q = { "auto", "low", "medium", "high" }, z = { "full", "three quarters", "half" }; float now = rd.Scale;
        string[] items = { Row("Quality", q[save.quality]), Row("Resolution", z[save.scale]), Row("Frames", (targetFps >> save.limit) + " a second"), Row("Screen", save.window ? "window" : "full"), Row("Show fps", save.showFps ? "on" : "off"), "Back" };
        int before = sel, c = Menu(items.Length), d = Slide(); if (c >= 0 && c < 5) d = 1; if (before != sel) d = 0;
        Behind(dt); int y = term.Rows / 2 - 6; Heading(y, "G R A P H I C S", WHITE); Items(y + 2, items);
        string[] help = { "Auto starts high and lowers itself if your computer needs it. Low is for old laptops.", "The world is drawn at " + (int)(rd.PW * now) + " x " + (int)(rd.PH * now) + ". Lettering always stays sharp.", "Fewer frames keep a laptop cooler and quieter.", "F11 does the same at any time.", "The small number at the top right.", "" };
        Centre(y + 3 + items.Length * GAP + 1, help[sel], DIM);
        if (d != 0)
        {
            if (sel == 0) { save.quality = (save.quality + d + 4) % 4; autoStep = 0; gpu = 0; }
            if (sel == 1) save.scale = (save.scale + d + 3) % 3;
            if (sel == 2) save.limit = (save.limit + d + 3) % 3;
            if (sel == 2 && (targetFps >> save.limit) < 24) save.limit = d > 0 ? 0 : 1;
            if (sel == 3) { term.SetFull(save.window); save.window = !term.Full; }
            if (sel == 4) save.showFps = !save.showFps;
            ApplyGraphics();
        }
        if (c == 5 || Esc()) { save.Store(); Go(State.Settings); sel = 5; }
    }
#endif

    void Dress() { rd.flame = save.flame; rd.hat = save.hat; rd.flame2 = save.flame == 1 ? 4 : 1; }

    void Clothes(float dt)
    {
        int F = Wardrobe.Flames.Length, H = Wardrobe.Hats.Length, count = F + H + 2; int c = Menu(count);
        if (c >= 0 && c < F + H)
        {
            bool isHat = c >= F; int i = isHat ? c - F : c; Outfit o = isHat ? Wardrobe.Hats[i] : Wardrobe.Flames[i]; bool owned = ((isHat ? save.hats : save.flames) >> i & 1) != 0;
            if (!owned && save.Purse >= o.cost) { if (isHat) save.hats |= 1 << i; else save.flames |= 1 << i; owned = true; au.Play(Sfx.Gold, 0, 0); note = null; noteT = 0; }
            else if (!owned) { au.Play(Sfx.Wrong, 0, 0); note = "Not enough shards yet"; noteT = 1.6f; gap = 1; }
            if (owned) { if (isHat) save.hat = i; else save.flame = i; save.Store(); }
        }
        if (c == F + H) save.moth = !save.moth;
        // what you are looking at is what the spark behind the menu wears
        if (sel < F) rd.flame = sel; else if (sel < F + H) rd.hat = sel - F;
        rd.Posing = true; Backdrop(dt, Levels.TitleTheme, 0); rd.Posing = false; Blit(); int y = term.Rows / 2 - (GAP > 1 ? 15 : 11); Shade(term.Cols / 2 - 30, y - 1, 60, GAP > 1 ? 32 : 22, 0.45f); Heading(y, "W A R D R O B E", WHITE);
        Centre(y + 1 + (GAP > 1 ? 1 : 0), save.Purse + " star shards to spend     a golden one is worth " + Wardrobe.GoldWorth, 0xFFE0A0);
        for (int i = 0; i < count; i++)
        {
            bool isHat = i >= F && i < F + H, thing = i < F + H; int k = isHat ? i - F : i; Outfit o = isHat ? Wardrobe.Hats[k] : thing ? Wardrobe.Flames[k] : null; bool owned = thing && ((isHat ? save.hats : save.flames) >> k & 1) != 0, worn = thing && (isHat ? save.hat : save.flame) == k;
            string a = thing ? o.name : i == F + H ? "The moth shows the way" : "Back", b = !thing ? (i == F + H ? ((save.powers & Power.Moth) == 0 ? "not met yet" : save.moth ? "yes" : "no") : "") : worn ? "wearing" : owned ? "yours" : o.cost + (o.cost == 1 ? " shard" : " shards"); int tone = i == sel ? WARM : worn ? 0xFFF0D0 : owned || !thing ? 0xC0BAD8 : save.Purse >= o.cost ? 0x9FC8E8 : 0x7C7894;
#if HD
            float ry = y + 3.8f + i * 1.5f + (i >= F ? 0.6f : 0) + (i >= F + H ? 0.6f : 0), left = term.Cols / 2f - 25; if (i == sel) rd.Panel((left - 1.5f) * ColW, (ry + 0.02f) * RowH, 53 * ColW, RowH * 1.38f, RowH * 0.68f, 0xB8622A, 0x7A3420, 0.55f);
            if (thing && o.mid != 0) rd.Panel(left * ColW, (ry + 0.36f) * RowH, RowH * 0.72f, RowH * 0.72f, RowH * 0.36f, isHat ? o.mid : k == Wardrobe.Rainbow ? Wardrobe.Mid(k, clock) : o.mid, isHat ? o.tip : k == Wardrobe.Rainbow ? Wardrobe.Tip(k, clock) : o.tip, 1);
            rd.Write(HdRenderer.UI, (left + 4) * ColW, ry * RowH, a, a.Length, 0, tone, tone, 1, 1); rd.Write(HdRenderer.UI, (left + 49) * ColW, ry * RowH, b, b.Length, 2, tone, tone, 1, 1);
#else
            Centre(y + 3 + i, (i == sel ? "> " : "  ") + a.PadRight(26) + b.PadLeft(14), tone);
#endif
        }
        if (noteT > 0) Centre(y + (GAP > 1 ? 29 : 19), note, 0xFFB0A0); else Centre(y + (GAP > 1 ? 29 : 19), OkName + " buy or wear     " + BackName + " back", DIM);
        if (c == count - 1 || Esc()) { noteT = 0; save.Store(); Go(State.Title); sel = 3; }
    }

    static string Clock(float t) { int m = (int)t / 60; return m + ":" + (t - m * 60).ToString("00.0", CultureInfo.InvariantCulture); }
    static string Shards(int mask) { return ((mask & 1) != 0 ? "*" : "-") + " " + ((mask & 2) != 0 ? "*" : "-") + " " + ((mask & 4) != 0 ? "*" : "-"); }

    void Chapters(float dt)
    {
        int c = Menu(Levels.Count); if (Slide() != 0) save.race = !save.race;
        Backdrop(dt, save.Open(sel) ? Levels.Info[sel].theme : Levels.TitleTheme, 0); Blit();
        int y = term.Rows / 2 - 7; Shade(term.Cols / 2 - 32, y - 1, 64, 9 + 7 * GAP, 0.45f);
        Heading(y, "C H A P T E R S", WHITE);
        for (int i = 0; i < Levels.Count; i++)
        {
            bool open = save.Open(i), secret = Levels.Info[i].secret; string name = open ? Levels.Info[i].name : secret && save.finished ? "found with all 18 shards" : ". . .";
            int tone = i == sel ? (open ? WARM : 0x7A6A78) : open ? 0xC8C0DC : 0x605C74;
#if HD
            float ry = y + 2 + i * GAP, left = term.Cols / 2f - 28; if (i == sel) rd.Panel((left - 1.5f) * ColW, (ry + 0.02f) * RowH, 59 * ColW, RowH * 1.38f, RowH * 0.68f, 0xB8622A, 0x7A3420, open ? 0.55f : 0.2f);
            rd.Write(HdRenderer.UI, left * ColW, ry * RowH, Roman[i], Roman[i].Length, 0, tone, tone, 1, 1); rd.Write(HdRenderer.UI, (left + 6) * ColW, ry * RowH, name, name.Length, 0, tone, tone, 1, 1);
            if (open && secret) { string best2 = save.best[i] > 0 ? Clock(save.best[i]) : "-"; rd.Write(HdRenderer.UI, (left + 55) * ColW, ry * RowH, best2, best2.Length, 2, tone, tone, 1, 1); }
            else if (open) { Gems(left + 36, ry + 0.58f, save.shards[i]); string best = save.best[i] > 0 ? Clock(save.best[i]) : "-"; rd.Write(HdRenderer.UI, (left + 55) * ColW, ry * RowH, best, best.Length, 2, tone, tone, 1, 1); }
#else
            string s = (i == sel ? "> " : "  ") + Roman[i].PadRight(5) + name.PadRight(26) + (open ? (secret ? "     " : Shards(save.shards[i])) + "   " + (save.best[i] > 0 ? Clock(save.best[i]).PadLeft(7) : "      -") : "".PadRight(15));
            Centre(y + 2 + i, s, tone);
#endif
        }
        Centre(y + 3 + 7 * GAP, "< >  race against your best run: " + (save.race ? "ON" : "off"), save.race ? 0xA8C8FF : DIM);
        Centre(y + 5 + 7 * GAP, OkName + " play     " + BackName + " back", DIM);
        if (c >= 0 && save.Open(c)) { if (c == 0 && !save.race) ShowCards(Opening, 0, true); else Begin(c); }
        else if (Esc()) { save.Store(); Go(State.Title); }
    }

    // ---- story cards ------------------------------------------------------------------------------------

    void ShowCards(string[] text, int next, bool play) { cards = text; card = 0; cardT = 0; typed = 0; thenPlay = play; chapter = next; Go(State.Cards); }

    void Cards(float dt)
    {
        cardT += dt; bool skip = Esc(), next = ctl.Ok || ctl.Hit(Act.Flare);
        string s = cards[card]; int shown = (int)(cardT * 30);
        if (shown < s.Length) { Blips(s, shown); if (next && cardT > 0.15f) { cardT = 1000; next = false; } }
        else if (cardT < 999) { cardT = 1000; next = false; }
        Clear(0x07060E);
        Typed(term.Rows / 2 - 1, s, shown, 0xE6DCFF);
        if (cardT > 1001) Centre(term.Rows - 3, OkName + " to go on     " + BackName + " to skip", 0x5E5A78);
        if (skip || next) { card++; cardT = 0; typed = 0; if (skip || card >= cards.Length) { if (thenPlay) Begin(chapter); else ToTitle(); } }
    }
    void Blips(string s, int shown) { if (shown / 3 != typed) { typed = shown / 3; int i = Math.Min(s.Length - 1, shown); if (s[i] != ' ') au.Play(Sfx.Voice, 0, s[i]); } }

    // ---- playing -----------------------------------------------------------------------------------------

    void Begin(int n)
    {
        chapter = n; lv = Levels.Make(n); w = new World(lv); w.events = new List<GameEvent>(); w.gentle = save.gentle && !demo; w.noGifts = demo; if (!demo) { w.powers = save.powers; w.gold = (save.golds >> n & 1) != 0; }
        if (save.two != 0 && !demo) { w.Join(); w.guest.heat = 100; gx2 = w.guest.px; gy2 = w.guest.py; } lostT = lostT2 = giftShow = 0; talk = 0; nearKeeper = false; rd.mothOn = rd.friendOn = false; rd.ringT = 9; rd.friendX = w.px; rd.friendY = w.py; rd.mothX = w.px; rd.mothY = w.py - 10; hold1 = hold2 = new Inp();
        rd.Load(lv, Themes.All[Levels.Info[n].theme]); rd.Camera(w.px, w.py, 0, 0, true);
        acc = 0; ppx = w.px; ppy = w.py; runTime = 0; fadeIn = 0; started = false; kept = !w.gentle && w.guest == null; note = null; noteT = 0;
        mine = new Rival(); mine.layout = lv.layout; recTick = 0; rival = save.race && !demo && w.guest == null ? Rival.Load(save.Folder, n, lv.layout) : null; rd.ghostOn = false;
        Array.Clear(told, 0, told.Length); lines.Clear(); line = null; au.Hush(false); au.Music(Levels.Info[n].song, 0.05f); Go(State.Play); term.ReleaseAll();
        if (demo) { route = Dev.Route(n, false, false); tick = 0; }
    }

    Inp Route()
    {
        Inp k = new Inp(); int at = tick / Dev.HOLD; if (route == null || at >= route.Count) return k;
        k = Dev.Act(route[at]); bool first = tick % Dev.HOLD == 0, flare = k.FlareP;
        k.JumpP = k.Jump && first && !w.jumpHeld; k.FlareP = flare && first; tick++;
        return k;
    }
    // Presses are kept until a step of the game has used them, so none is lost between two frames.
    static Inp Gather(Inp now, Inp before) { now.JumpP |= before.JumpP; now.FlareP |= before.FlareP; now.ThrowP |= before.ThrowP; return now; }
    static Inp Used(Inp k) { k.JumpP = k.FlareP = k.ThrowP = false; return k; }

    void Play(float dt)
    {
        if (demo) foreach (int k in term.Pressed) log.AppendLine("key " + k + " at " + clock.ToString("0.0"));
        hold1 = Gather(ctl.Read(w.guest == null ? 0 : 1), hold1); if (w.guest != null) hold2 = Gather(ctl.Read(2), hold2);
        if (!w.done && ctl.Hit(Act.Pause)) { if (demo) { quit = true; return; } Pause(); PlayDraw(0); return; }
        if (!w.done && ctl.Hit(Act.Restart) && !demo && !(w.guest != null && ctl.Shared)) { w.Kill(); if (w.guest != null) w.guest.Kill(); }
        fadeIn = Math.Min(1, fadeIn + dt * 2.2f); acc += dt;
        while (acc >= World.DT)
        {
            acc -= World.DT; ppx = w.px; ppy = w.py; Inp go = demo ? Route() : hold1;
            if (w.guest == null) w.Step(go); else { gx2 = w.guest.px; gy2 = w.guest.py; w.StepBoth(go, hold2); go.L |= hold2.L; go.R |= hold2.R; hold2 = Used(hold2); if (Math.Abs(gx2 - w.guest.px) > 6 || Math.Abs(gy2 - w.guest.py) > 6) { gx2 = w.guest.px; gy2 = w.guest.py; } }
            hold1 = Used(hold1);
            if (go.L || go.R || go.Jump || go.FlareP) started = true;
            if (!w.done && started) { if (recTick++ % 4 == 0) mine.Add(w.px, w.py, w.face); runTime += World.DT; } // the clock starts when you do
            if (Math.Abs(ppx - w.px) > 6 || Math.Abs(ppy - w.py) > 6) { ppx = w.px; ppy = w.py; }
            foreach (GameEvent e in w.events) Happened(e);
            w.events.Clear();
        }
        if (rival != null) { float gx, gy; int gf; rd.ghostOn = rival.At(runTime + acc, out gx, out gy, out gf); rd.ghostX = gx; rd.ghostY = gy; rd.ghostFace = gf; }
        Listen(); Friends(dt); Ambience(dt); rd.UpdateParts(dt); if (rd.ringT < 5) rd.ringT += dt; if (giftShow > 0) giftShow -= dt;
        if (w.done)
        {
            rd.dawn = Math.Max(0, w.doneT - 0.5f) * (60 + w.doneT * 60);
            rd.Camera(lv.beacon.x * 4, lv.beacon.y * 4 - 6, 0, dt * 0.5f, false);
        }
        else
        {
            // during the fight the whole arena stays in view, if the window is tall enough for it
            float f = Math.Min(1, acc / World.DT), cy = ppy + (w.py - ppy) * f; rd.Framed = lv.arena != null && w.boss.awake && !w.boss.over && !w.dead && rd.VH >= lv.arena.floor - lv.arena.top;
            if (rd.Framed) cy = lv.arena.floor + 3 - rd.VH * 0.46f;
            float cx = ppx + (w.px - ppx) * f; if (w.guest != null) Together(dt, f, ref cx, ref cy);
            rd.Camera(cx, cy, w.guest == null ? w.vx : w.vx * 0.3f, dt, false);
        }
        PlayDraw(dt);
        if (w.done && w.doneT > 3.2f) Results();
    }

    // The picture stays between the two players. Whoever is left out of it for a moment is brought back to the other one.
    void Together(float dt, float f, ref float cx, ref float cy)
    {
        World g = w.guest; float ox = gx2 + (g.px - gx2) * f, oy = gy2 + (g.py - gy2) * f; bool one = !w.dead, two = !g.dead;
        if (one && two) { cx += Renderer.Clamp((ox - cx) * 0.5f, -rd.VW * 0.27f, rd.VW * 0.27f); if (!rd.Framed) cy += Renderer.Clamp((oy - cy) * 0.5f, -rd.VH * 0.2f, rd.VH * 0.2f); }
        else if (two) { cx = ox; if (!rd.Framed) cy = oy; }
        if (!one || !two) { lostT = lostT2 = 0; return; }
        lostT2 = Seen(g) ? 0 : lostT2 + dt; lostT = Seen(w) ? 0 : lostT + dt;
        if (lostT2 > 0.8f && w.ground) { g.Rescue(w); lostT2 = 0; } else if (lostT > 1.2f && g.ground) { w.Rescue(g); lostT = 0; }
    }
    bool Seen(World o) { return o.px > rd.camX - 6 && o.px < rd.camX + rd.VW + 4 && o.py > rd.camY - 12 && o.py < rd.camY + rd.VH + 8; }

    // The moth points at the nearest thing you have not found; the little ghost keeps you company.
    void Friends(float dt)
    {
        bool moth = (w.powers & Power.Moth) != 0 && save.moth && !demo; rd.mothOn = moth;
        if (moth)
        {
            float bx = 0, by = 0, best = 1e9f; bool found = false; mothT += dt;
            for (int i = 0; i < lv.shards.Count + (w.gold ? 0 : lv.golds.Count); i++) { bool gold = i >= lv.shards.Count; if (!gold && (w.shardMask >> i & 1) != 0) continue; Pt p = gold ? lv.golds[i - lv.shards.Count] : lv.shards[i]; float x = p.x * 4 + 2, y = p.y * 4 + 2, q = (x - w.CX) * (x - w.CX) + (y - w.CY) * (y - w.CY); if (q < best) { best = q; bx = x; by = y; found = true; } }
            float tx = w.CX - w.face * 6, ty = w.CY - 9, d = (float)Math.Sqrt(best); if (found) { if (d < 34) { tx = bx + (float)Math.Cos(mothT * 3) * 5; ty = by - 3 + (float)Math.Sin(mothT * 3) * 3; } else { tx = w.CX + (bx - w.CX) / d * 12; ty = w.CY - 4 + (by - w.CY) / d * 10; } }
            tx += (float)Math.Sin(mothT * 5.3f) * 1.6f; ty += (float)Math.Sin(mothT * 7.1f) * 1.4f; float k = 1 - (float)Math.Exp(-dt * 4.5f); if (Math.Abs(rd.mothX - w.CX) > 160) { rd.mothX = w.CX; rd.mothY = w.CY - 9; } rd.mothX += (tx - rd.mothX) * k; rd.mothY += (ty - rd.mothY) * k;
        }
        rd.friendOn = (w.powers & Power.Frost) != 0 && !demo && !w.dead;
        if (rd.friendOn)
        {
            float tx = w.CX - w.face * 8, ty = w.CY - 2 + (float)Math.Sin(clock * 2.3f) * 1.2f, k = 1 - (float)Math.Exp(-dt * 5); if (Math.Abs(rd.friendX - w.CX) + Math.Abs(rd.friendY - w.CY) > 90) { rd.friendX = tx; rd.friendY = ty; }
            if (Math.Abs(tx - rd.friendX) > 1) rd.friendFace = tx > rd.friendX ? 1 : -1; else rd.friendFace = w.face; rd.friendX += (tx - rd.friendX) * k; rd.friendY += (ty - rd.friendY) * k;
        }
        // the lantern keeper has something to say each time you come by
        if (lv.keeper == null || w.done || demo) return; float kx = Math.Abs(lv.keeper.x * 4 + 2 - w.CX), ky = Math.Abs(lv.keeper.y * 4 + 2 - w.CY);
        if (!nearKeeper && kx < 15 && ky < 9 && !w.dead) { nearKeeper = true; if (talk < lv.keeper.lines.Length && !save.race) for (; talk < lv.keeper.lines.Length; talk++) lines.Enqueue("\u0001" + lv.keeper.lines[talk]); }
        else if (nearKeeper && kx > 40) nearKeeper = false;
    }

    void Found(int kind)
    {
        string use; switch (kind)
        {
            case Power.Throw: giftName = "EMBER"; use = ctl.Hint(Act.Throw) + " throws a small flame. It lights, melts and rings things from afar."; break;
            case Power.Shield: giftName = "SHIELD"; use = "Hold " + ctl.Hint(Act.Shield) + " to hide behind a bubble of light. It burns your warmth."; break;
            case Power.Rope: giftName = "ROPE"; use = "Hold " + ctl.Hint(Act.Rope) + " below a burning lamp to swing. Up and down climb, let go to fly."; break;
            case Power.Burst: giftName = "BURST"; use = "Hold " + ctl.Hint(Act.Flare) + " until you shine, then let go. Cracked rock will not survive it."; break;
            case Power.Moth: giftName = "A MOTH"; use = "It likes you. It always flies towards the nearest star shard."; break;
            default: giftName = "A LITTLE GHOST"; use = "It was only cold. Now it freezes the water you run across. Keep moving!"; break;
        }
        giftText = use; giftShow = 11f;
    }

    void Happened(GameEvent e)
    {
        float pan = (e.x - rd.camX - rd.VW / 2f) / (rd.VW * 0.7f);
        switch (e.e)
        {
            case Ev.Jump: au.Play(Sfx.Jump, pan, 0); for (int i = 0; i < 4; i++) rd.Spawn(e.x, e.y, rd.Rnd(-14, 14), rd.Rnd(-6, 0), 0.3f, 0xB08870, 0, 2); break;
            case Ev.Land: if (e.a > 60) { au.Play(Sfx.Land, pan, 0); for (int i = 0; i < 6; i++) rd.Spawn(e.x, e.y - 0.5f, rd.Rnd(-26, 26), rd.Rnd(-9, 0), 0.35f, 0xC09070, 20, 3); } break;
            case Ev.Flare: au.Play(Sfx.Flare, pan, 0); Buzz(0.15f, 0.40f, 0.09f); rd.Burst(e.x, e.y, 26, 55, 0.5f, 0xFFF0B0, 0xFF7020, 0); rd.shake = Math.Max(rd.shake, 1.0f); break;
            case Ev.Lantern:
                au.Play(Sfx.Lantern, pan, 0); rd.Burst(e.x, e.y - 3, 46, 48, 1.1f, 0xFFF4C0, 0xFFA040, -10);
                int lit = 0; for (int i = 0; i < lv.lanterns.Count; i++) lit += w.lit >> i & 1;
                au.Music(Levels.Info[chapter].song, lit / (float)lv.lanterns.Count); Split(e.a); break;
            case Ev.Shard: au.Play(Sfx.Shard, pan, 0); rd.Burst(e.x, e.y, 40, 50, 0.9f, 0xE0FFFF, 0x60A0FF, 0); break;
            case Ev.Hurt: au.Play(Sfx.Hurt, pan, 0); Buzz(0.7f, 0.5f, 0.22f); rd.Burst(e.x, e.y, 22, 50, 0.5f, 0xC0E0FF, 0x5080FF, 30); rd.shake = 2.4f; break;
            case Ev.Die: au.Play(Sfx.Die, pan, 0); Buzz(0.9f, 0.6f, 0.35f); rd.Burst(e.x, e.y, 70, 70, 1.0f, 0xFFE0A0, 0xE04020, 50); rd.shake = 3f; break;
            case Ev.Respawn: rd.Camera(w.px, w.py, 0, 0, true); fadeIn = 0; if (w.guest != null) { gx2 = w.guest.px; gy2 = w.guest.py; } rd.friendX = w.px; rd.friendY = w.py; au.Play(Sfx.Respawn, 0, 0); rd.Burst(e.x, e.y, 24, 30, 0.7f, 0xFFF0B0, 0xFF8030, -20); break;
            case Ev.Burn:
                for (int i = 0; i < 3; i++) rd.Spawn(e.x + rd.Rnd(-2, 2), e.y, rd.Rnd(-8, 8), rd.Rnd(-34, -8), rd.Rnd(0.4f, 1.1f), i == 0 ? 0xFFE080 : 0xFF6020, -20, 1);
                if (term.Now - burnSfx > 0.045) { burnSfx = term.Now; au.Play(Sfx.Burn, pan, 0); }
                break;
            case Ev.Crumble: au.Play(Sfx.Crumble, pan, e.a); for (int i = 0; i < (e.a == 0 ? 3 : 9); i++) rd.Spawn(e.x + rd.Rnd(-2, 2), e.y + 2, rd.Rnd(-6, 6), rd.Rnd(0, 10), 0.7f, 0xA08878, 90, 0); break;
            case Ev.Melt: au.Play(Sfx.Melt, pan, 0); rd.Burst(e.x, e.y, 44, 60, 0.8f, 0xFFFFFF, 0x60A8FF, 25); rd.shake = Math.Max(rd.shake, 1.6f); break;
            case Ev.Gift:
                save.powers |= e.a; save.Store(); Found(e.a); au.Play(Sfx.Gift, pan, 0); Buzz(0.3f, 0.6f, 0.4f); rd.Burst(e.x, e.y, 90, 60, 1.4f, 0xFFFFFF, 0xFFC060, -6);
                if (e.a == Power.Frost) { rd.friendX = e.x; rd.friendY = e.y; Speak("Well. I have never seen one of them do that before. I think it wants to come along."); } break;
            case Ev.Gold: save.golds |= 1 << chapter; save.Store(); au.Play(Sfx.Gold, pan, 0); Buzz(0.2f, 0.5f, 0.3f); rd.Burst(e.x, e.y, 80, 60, 1.3f, 0xFFFFE0, 0xFFB030, 0); note = "A golden shard: 3 more for the wardrobe"; gap = -1; noteT = 4f; break;
            case Ev.Throw: au.Play(Sfx.Throw, pan, 0); Buzz(0.05f, 0.25f, 0.06f); break;
            case Ev.Splash: au.Play(Sfx.Splash, pan, e.a); rd.Burst(e.x, e.y, 14, 34, 0.45f, e.a == 1 ? 0xE0F4FF : 0xFFE0A0, e.a == 1 ? 0x70A8D0 : 0xFF7020, 40); break;
            case Ev.Block: au.Play(Sfx.Block, pan, 0); Buzz(0.2f, 0.4f, 0.08f); rd.Burst(e.x, e.y, 16, 46, 0.4f, 0xFFFFFF, 0x70C0FF, 0); break;
            case Ev.Hook: au.Play(Sfx.Hook, pan, 0); Buzz(0.1f, 0.3f, 0.06f); rd.Burst(e.x, e.y, 12, 26, 0.5f, 0xFFF0C0, 0xFFA040, 20); break;
            case Ev.Unhook: au.Play(Sfx.Unhook, pan, 0); break;
            case Ev.Charge: au.Play(Sfx.Charge, pan, 0); Buzz(0.1f, 0.5f, 0.15f); break;
            case Ev.Burst: au.Play(Sfx.Burst, pan, 0); Buzz(1f, 0.9f, 0.35f); rd.shake = 3f; rd.ringX = e.x; rd.ringY = e.y; rd.ringT = 0; rd.Burst(e.x, e.y, 130, 110, 0.9f, 0xFFFFE0, 0xFF7020, 0); break;
            case Ev.Freeze: for (int i = 0; i < 2; i++) rd.Spawn(e.x + rd.Rnd(-2, 2), e.y, rd.Rnd(-6, 6), rd.Rnd(-12, -2), rd.Rnd(0.3f, 0.7f), 0xC8ECFF, 20, 1); if (term.Now - burnSfx > 0.06) { burnSfx = term.Now; au.Play(Sfx.Freeze, pan, 0); } break;
            case Ev.Revive: au.Play(Sfx.Revive, pan, 0); rd.Burst(e.x, e.y, 40, 40, 0.9f, 0xFFFFFF, e.a == 1 ? 0x60A8FF : 0xFFA040, -10); break;
            case Ev.Shy: au.Play(Sfx.Shy, pan, 0); break;
            case Ev.Bounce: au.Play(Sfx.Bounce, pan, e.a); Buzz(0.1f, 0.3f, 0.07f); for (int i = 0; i < 10; i++) rd.Spawn(e.x + rd.Rnd(-3, 3), e.y, rd.Rnd(-16, 16), rd.Rnd(-26, -4), rd.Rnd(0.3f, 0.8f), 0xFF90C8, 40, 1); break;
            case Ev.Fuse: for (int i = 0; i < 3; i++) rd.Spawn(e.x, e.y, rd.Rnd(-16, 16), rd.Rnd(-20, 6), rd.Rnd(0.2f, 0.5f), 0xFFC050, 60, 1); if (term.Now - burnSfx > 0.05) { burnSfx = term.Now; au.Play(Sfx.Fuse, pan, 0); } break;
            case Ev.Open: case Ev.Shut:
                au.Play(e.e == Ev.Open ? Sfx.Open : Sfx.Shut, pan, 0); foreach (Pt q in lv.gates[e.a].tiles) if (q.x * 4 > rd.camX - 8 && q.x * 4 < rd.camX + rd.VW + 8 && q.y * 4 > rd.camY - 8 && q.y * 4 < rd.camY + rd.VH + 8) rd.Spawn(q.x * 4 + rd.Rnd(0, 4), q.y * 4 + rd.Rnd(0, 4), rd.Rnd(-8, 8), rd.Rnd(-8, 8), rd.Rnd(0.3f, 0.8f), 0xC0A070, 20, 1);
                break;
            case Ev.Bell: au.Play(Sfx.Bell, pan, e.a); Buzz(0.1f, 0.35f, 0.12f); for (int i = 0; i < 28; i++) { float an = i * 0.2244f; rd.Spawn(e.x, e.y + 2, (float)Math.Cos(an) * 46, (float)Math.Sin(an) * 46, 0.55f, 0xFFD880, 0, 1.2f); } break;
            case Ev.Wrong: au.Play(Sfx.Wrong, pan, 0); break;
            case Ev.Thaw: for (int i = 0; i < 3; i++) rd.Spawn(e.x + rd.Rnd(-2, 2), e.y, rd.Rnd(-10, 10), rd.Rnd(-14, 4), rd.Rnd(0.4f, 0.9f), 0xA8E0FF, 90, 0.5f); if (term.Now - burnSfx > 0.05) { burnSfx = term.Now; au.Play(Sfx.Thaw, pan, 0); } break;
            case Ev.Follow: au.Play(Sfx.Follow, 0, 0); au.Music(Levels.Info[chapter].song, 0.05f); Buzz(0.5f, 0.1f, 0.6f); rd.shake = Math.Max(rd.shake, 1.5f); break;
            case Ev.Push: au.Play(Sfx.Push, pan, 0); Buzz(0.4f, 0.4f, 0.12f); rd.Burst(e.x, e.y, 30, 55, 0.6f, 0xFFE0A0, 0x6080C0, 0); break;
            case Ev.Star: au.Play(Sfx.Star, pan, e.a); rd.Burst(e.x, e.y, 34, 36, 1.3f, 0xFFFFFF, 0x90A0FF, 0); break;
            case Ev.Wake: au.Play(Sfx.Wake, 0, 0); au.Music(Levels.Info[chapter].song, 0.55f); Buzz(0.6f, 0.2f, 0.9f); rd.shake = 2.5f; Speak("This is the Long Winter. It has eaten every fire it ever met. Let it fall, then flare into the crack."); break;
            case Ev.Warn: au.Play(Sfx.Warn, pan, 0); break;
            case Ev.Slam: au.Play(Sfx.Slam, pan, 0); Buzz(1f, 0.5f, 0.25f); rd.shake = 3f; for (int i = 0; i < 26; i++) rd.Spawn(e.x + rd.Rnd(-8, 8), e.y - 1, rd.Rnd(-60, 60), rd.Rnd(-34, -4), rd.Rnd(0.3f, 0.9f), 0xB8DCFF, 80, 1); break;
            case Ev.Icicle: au.Play(Sfx.Icicle, 0, 0); break;
            case Ev.Crack: au.Play(Sfx.Crack, pan, 0); Buzz(0.7f, 0.7f, 0.2f); rd.shake = 2.5f; rd.Burst(e.x, e.y, 80, 85, 1.0f, 0xFFF0C0, 0xFF7020, 20); break;
            case Ev.Phase:
                au.Play(Sfx.Phase, 0, 0); au.Music(Levels.Info[chapter].song, e.a == 1 ? 0.8f : 1f); rd.Burst(e.x, e.y, 90, 90, 1.2f, 0xFFFFFF, 0x70A0FF, 10);
                Speak(e.a == 1 ? "It is not angry with you. It is starving. Look, it is calling its little ones." : "It has swallowed the lanterns. You are the only light left in here. Wake them again."); break;
            case Ev.Brazier: au.Play(Sfx.Lantern, pan, 0); Buzz(0.1f, 0.3f, 0.12f); rd.Burst(e.x, e.y - 3, 46, 48, 1.1f, 0xFFF4C0, 0xFFA040, -10); break;
            case Ev.Warmed:
                au.Play(Sfx.Warmed, 0, 0); au.Music(Levels.Info[chapter].song, 0.2f); Buzz(0.4f, 0.8f, 0.8f); rd.shake = 3f; rd.Burst(e.x, e.y, 160, 95, 1.8f, 0xFFFFE0, 0xFF9030, -8);
                Speak("There. It was only ever cold."); lines.Enqueue("But it is not gone. It is under you. Go up, little one. Quickly now."); break;
            case Ev.Beacon:
                au.Play(Sfx.Beacon, 0, 0); au.Music(Levels.Info[chapter].final ? Levels.EndSong : Levels.Info[chapter].song, 1); Buzz(0.5f, 0.8f, 1.0f); rd.ghostOn = false; mine.time = runTime; rd.shake = 3; rd.dawnX = e.x; rd.dawnY = e.y; rd.Burst(e.x, e.y - 8, 160, 90, 1.8f, 0xFFFFE0, 0xFF9030, -8);
                lines.Clear(); line = null; oldBest = save.shards[chapter]; oldTime = save.best[chapter];
                log.AppendLine("chapter " + (chapter + 1) + " finished in " + runTime.ToString("0.0") + "s, falls " + w.deaths);
                if (!demo)
                {
                    save.shards[chapter] |= w.shardMask;
                    if (kept && (oldTime <= 0 || runTime < oldTime)) { save.best[chapter] = runTime; mine.Store(save.Folder, chapter); }
                    if (chapter < Levels.Main) save.unlocked = Math.Max(save.unlocked, Math.Min(Levels.Main, chapter + 2));
                    if (Levels.Info[chapter].final) save.finished = true;
                    save.Store();
                }
                break;
        }
    }

    // Something the Dark says at once, because it cannot wait.
    void Speak(string s) { if (save.race && !demo) return; lines.Clear(); line = null; lines.Enqueue(s); }

    // how far ahead of or behind your best run you are, at each lantern
    void Split(int lantern)
    {
        if (lantern >= mine.split.Length) return; mine.split[lantern] = runTime; if (rival == null || rival.split[lantern] <= 0) return;
        gap = runTime - rival.split[lantern]; note = (gap < 0 ? "- " : "+ ") + Math.Abs(gap).ToString("0.0", CultureInfo.InvariantCulture) + (gap < 0 ? "  ahead of your best" : "  behind your best"); noteT = 2.6f;
    }

    void Ambience(float dt)
    {
        emberT -= dt;
        if (emberT < 0 && !w.dead && !w.done)
        {
            emberT = w.dashT > 0 ? 0.006f : Math.Abs(w.vx) + Math.Abs(w.vy) > 20 ? 0.035f : 0.09f;
            rd.Spawn(w.CX + rd.Rnd(-1.5f, 1.5f), w.CY + rd.Rnd(-2, 2), rd.Rnd(-4, 4) - w.vx * 0.1f, rd.Rnd(-14, -4), rd.Rnd(0.3f, 0.8f), Renderer.Mix(0xFF5020, 0xFFC050, rd.Rnd(0, 1)), -8, 1);
        }
        moteT -= dt;
        if (moteT < 0)
        {
            moteT = chapter == 4 ? 0.03f : 0.09f; float x = rd.camX + rd.Rnd(0, rd.VW), y = rd.camY + rd.Rnd(0, rd.VH);
            if (chapter == 4) rd.Spawn(x, rd.camY - 1, rd.Rnd(-8, 3), rd.Rnd(8, 18), rd.Rnd(3, 6), 0x8090B0, 0, 0);
            else rd.Spawn(x, y, rd.Rnd(-3, 3), rd.Rnd(-4, 2), rd.Rnd(1.5f, 3.5f), chapter == 1 ? 0x4C6028 : chapter == 2 ? 0x2C5864 : chapter == 5 ? 0x603828 : chapter == Levels.Secret ? 0x5058A0 : 0x40405C, 0, 0);
        }
        if (w.done) for (int i = 0; i < 2; i++) rd.Spawn(lv.beacon.x * 4 + 2 + rd.Rnd(-4, 4), lv.beacon.y * 4 - 14, rd.Rnd(-10, 10), rd.Rnd(-40, -14), rd.Rnd(0.6f, 1.8f), 0xFFB050, -4, 0.6f);
    }

    // Puts the names of the keys in use into a text; with two players on one keyboard, those of both.
    string Fill(string s)
    {
        if (s.IndexOf('{') < 0) return s; bool pair = ctl.Shared, pad = ctl.UsingPad; int l = save.keys[0][0], r = save.keys[1][0];
        s = s.Replace("{move}", pair ? "ARROWS or A D" : pad ? "STICK" : l == 37 && r == 39 ? "LEFT and RIGHT ARROW" : Controls.KeyName(l) + " and " + Controls.KeyName(r));
        s = s.Replace("{jump}", pair ? "UP or W" : ctl.Hint(Act.Jump)).Replace("{flare}", pair ? ". or F" : ctl.Hint(Act.Flare)).Replace("{down}", pair ? "DOWN or S" : ctl.Hint(Act.Down));
        return s.Replace("{restart}", pair ? "ESC" : ctl.Hint(Act.Restart));
    }

    // Key hints of the place you are in, shown at the top until you move on.
    void Tips()
    {
        if (demo || save.race || w.dead || w.done || giftShow > 0 || noteT > 0) return; int tx = (int)(w.CX / 4);
        foreach (Story t in lv.tips) if (tx >= t.x && tx < t.x + t.w) { string s = Fill(t.text);
#if HD
            float half = rd.Width(HdRenderer.UI, s, 1) / 2 + RowH, y = 4.4f * RowH; rd.Panel(rd.PW / 2f - half, y - RowH * 0.12f, half * 2, RowH * 1.5f, RowH * 0.7f, 0x1A1428, 0x120E1E, 0.78f); Heading(4.4f, s, 0xFFF0D0);
#else
            Centre(w.guest != null ? 3 : 2, s, 0xFFF0D0);
#endif
            return; }
    }

    // What you can do by now, for the pause screen.
    string Abilities()
    {
        if (ctl.Shared) return (save.powers & 15) == 0 ? "" : "Two players: the keys are on the title screen"; List<string> l = new List<string>();
        if ((save.powers & Power.Throw) != 0) l.Add(ctl.Hint(Act.Throw) + " ember"); if ((save.powers & Power.Shield) != 0) l.Add("hold " + ctl.Hint(Act.Shield) + " shield"); if ((save.powers & Power.Rope) != 0) l.Add("hold " + ctl.Hint(Act.Rope) + " rope"); if ((save.powers & Power.Burst) != 0) l.Add("hold " + ctl.Hint(Act.Flare) + " and let go: burst");
        return string.Join("     ", l.ToArray());
    }

    // The voice in the dark: lines wait their turn, so nothing is cut off by running ahead.
    void Listen()
    {
        if (save.race && !demo) return; // racing: no stories
        World who = w.dead && w.guest != null ? w.guest : w; int tx = (int)(who.CX / 4), ty = (int)(who.CY / 4);
        for (int i = 0; i < lv.story.Count; i++)
        {
            Story s = lv.story[i]; if (told[i] || tx < s.x || tx >= s.x + s.w || ty < s.y || ty >= s.y + s.h || who.dead || w.done) continue;
            told[i] = true; lines.Enqueue(Fill(s.text));
        }
    }
    void Caption(float dt)
    {
        if (line == null && lines.Count > 0 && stateT > 1.2f) { line = lines.Dequeue(); lineT = 0; typed = 0; }
        if (line == null) return;
        bool old = line[0] == '\u0001'; string say = old ? line.Substring(1) : line; lineT += dt; int shown = (int)(lineT * 34); if (shown < say.Length) { if (shown / 3 != typed) { typed = shown / 3; if (say[shown] != ' ') au.Play(old ? Sfx.Keeper : Sfx.Voice, 0, say[shown]); } }
        float full = say.Length / 34f, stay = full + (lines.Count > 0 ? 1.8f : 3.6f);
        List<string> l = Wrap(say, Math.Min(64, term.Cols - 8));
        Typed(term.Rows - 2 - l.Count, say, shown, lineT > stay - 0.4f ? 0x7A6F9C : old ? KEEPERVOICE : DARKVOICE);
        if (lineT > stay) line = null;
    }

    void PlayDraw(float dt)
    {
        float f = Math.Min(1, acc / World.DT);
        if (w.guest != null) { rd.px2 = gx2 + (w.guest.px - gx2) * f; rd.py2 = gy2 + (w.guest.py - gy2) * f; }
        rd.Draw(w, ppx + (w.px - ppx) * f, ppy + (w.py - ppy) * f, clock);
        if (!w.done && w.heat < 32 && !w.dead) Frost((32 - w.heat) / 32);
        bool gone = w.dead && (w.guest == null || w.guest.dead); float fade = gone ? Math.Min(1, Math.Max(0, (0.85f - (w.guest == null ? w.deadT : Math.Min(w.deadT, w.guest.deadT))) / 0.35f)) : fadeIn; if (fade < 1) rd.Fade(fade);
        bool card = stateT < (save.race ? 1.6f : 3.4f) && !demo && !w.done && w.deaths == 0; string nm = Levels.Info[chapter].name;
        bool big = card && Renderer.TextWidth(nm, 1) < rd.VW - 6;
        if (big) rd.BigText(nm, rd.VW / 2, rd.VH / 4, 1, 0xFFF4DC, 0xC8A0F0, clock);
        Blit();
        if (w.done) return;
        if (card)
        {
            int y = rd.VH / 4 * zoom / 2; if (!Levels.Info[chapter].secret) Centre(y - 2, "CHAPTER " + Roman[chapter], DIM); if (!big) Centre(y, nm, WHITE);
            Centre(y + (rd.Symbols ? 6 : 4), Levels.Info[chapter].under, 0xC0B0E0);
        }
        Hud(); Note(); if (!card) Tips(); Caption(dt);
        if (giftShow > 0 && !card)
        {
            int y = term.Rows / 4; Heading(y, giftName, 0xFFE8B0);
            foreach (string l in Wrap(giftText, 60)) { y += GAP > 1 ? 2 : 1; Centre(y, l, 0xE8E0F4); }
        }
    }

#if !HD
    void Frost(float k)
    {
        float pulse = k * (0.7f + 0.3f * (float)Math.Sin(clock * 7));
        for (int y = 0; y < rd.VH; y++)
            for (int x = 0; x < rd.VW; x++)
            {
                int e = Math.Min(Math.Min(x, rd.VW - 1 - x), Math.Min(y, rd.VH - 1 - y)); if (e > 11) { x = Math.Max(x, rd.VW - 13); continue; }
                int i = y * rd.VW + x; rd.pix[i] = Renderer.Mix(rd.pix[i], 0x9CC8FF, (1 - e / 12f) * (1 - e / 12f) * pulse * 0.75f);
            }
    }

    void Hud()
    {
        const int N = 16; float h = w.heat / 100 * N; string part = save.blocks ? " \u258F\u258E\u258D\u258C\u258B\u258A\u2589\u2588" : ".--====##";
        int hot = Renderer.Mix(0x70A8FF, 0xFFB040, Math.Min(1, w.heat / 55)); if (w.heat < 25 && (int)(clock * 6) % 2 == 0) hot = 0xFFFFFF;
        Text(1, 0, " WARMTH ", hot);
        for (int i = 0; i < N; i++)
        {
            int fill = (int)Math.Round(Math.Max(0, Math.Min(1, h - i)) * 8), c = 9 + i;
            Text(c, 0, part[fill].ToString(), Renderer.Mix(hot, 0xFFF0B0, i / (float)N * 0.6f)); cb[c] = 0x241C30;
        }
        Text(9 + N, 0, "  FLARE  ", w.dashReady && w.dashCd <= 0 ? 0xFFE9A8 : 0x5A5068);
        Text(18 + N, 0, lv.stars.Count > 0 ? "* " + Count(w.starMask) + " / " + lv.stars.Count + " " : Shards(w.shardMask) + " ", 0x9FE8FF);
        if (w.guest != null) { int full = w.guest.dead ? 0 : (int)Math.Round(w.guest.heat / 100 * 12); Text(1, 1, " SECOND " + new string('#', full) + new string('.', 12 - full) + " ", Wardrobe.Mid(rd.flame2, clock)); }
        string r = " " + Clock(runTime) + (save.showFps ? "   " + fps + " fps " : " "); Text(term.Cols - r.Length - 1, 0, r, DIM);
        if (lv.arena != null && w.boss.awake && !w.boss.over) { string b = ""; for (int i = 0; i < 3; i++) { int full = i < w.boss.phase ? 6 : i > w.boss.phase ? 0 : i == 2 ? Count(w.boss.lit) * 2 : w.boss.hits * 3; b += " [" + new string('#', full) + new string('-', 6 - full) + "]"; } Centre(1, "THE LONG WINTER " + b, 0xC4DCFF); }
    }
#endif

    void Results()
    {
        if (demo) { if (w.doneT > 4.5f) quit = true; return; }
        bool final = Levels.Info[chapter].final, secret = Levels.Info[chapter].secret;
        int y = term.Rows / 2 - 5, x = term.Cols / 2 - 22; Shade(x, y, 44, 11, 0.28f);
        Heading(y + 1, secret ? "EVERY STAR IS HOME" : "CHAPTER " + Roman[chapter] + " COMPLETE", WARM);
        Centre(y + 3, "time    " + Clock(runTime) + (!kept ? (w.guest != null ? "   (together)" : "   (gentle mode)") : oldTime > 0 && runTime < oldTime ? "   new best!" : oldTime > 0 ? "   best " + Clock(oldTime) : ""), WHITE);
#if HD
        if (secret) Centre(y + 4, "18 stars", 0xC8D0F4); else Gems(term.Cols / 2f - 2.1f, y + 4.95f, w.shardMask | oldBest);
#else
        Centre(y + 4, secret ? "18 stars" : "shards  " + Shards(w.shardMask | oldBest), 0x9FE8FF);
#endif
        Centre(y + 4 + GAP, w.deaths == 0 ? "never went out" : "went out " + w.deaths + (w.deaths == 1 ? " time" : " times"), WHITE);
        if (w.doneT < 3.8f) return;
        Centre(y + 8, final ? OkName + " to see the morning" : secret ? OkName + " to go on" : OkName + " for the next chapter     " + BackName + " title", DIM);
        bool next = ctl.Ok, leave = Esc(); if (!next && !leave) return; if (next) au.Play(Sfx.Select, 0, 0);
        if (final) { card = 0; cardT = 0; typed = 0; Go(State.Ending); } else if (secret) ShowCards(Goodnight, 0, false); else if (next) Begin(chapter + 1); else ToTitle();
    }

    void ToTitle() { au.Hush(false); au.Music(Levels.TitleSong, 0.5f); rd.ghostOn = rd.mothOn = rd.friendOn = false; rd.ringT = 9; rival = null; Array.Clear(rd.parts, 0, rd.parts.Length); w = null; Go(State.Title); }

    void Paused()
    {
        string[] items = { "Keep going", "Back to the last lantern", "Start this chapter again", "Settings", "Leave to title" };
        int c = Menu(items.Length); bool p = Esc() || ctl.Hit(Act.Pause);
        if (stateT < 0.05f) p = false; // the key press that opened this menu
        rd.Draw(w, w.px, w.py, clock); Blit(); Shade(0, 0, term.Cols, term.Rows, 0.38f);
        int y = term.Rows / 2 - 4; Heading(y, "P A U S E D", WHITE); Items(y + 2, items);
        Centre(y + 2 + 5 * GAP + 2, "The dark will wait. It is good at that.", 0x7E74A0); Centre(y + 4 + 5 * GAP + 2, Hints(), DIM); Centre(y + 5 + 5 * GAP + 2, Abilities(), 0xFFD8A0);
        if (c == 0 || p) { au.Hush(false); Resume(); }
        if (c == 1) { au.Hush(false); Resume(); w.Kill(); }
        if (c == 2) Begin(chapter);
        if (c == 3) { back = State.Paused; Go(State.Settings); }
        if (c == 4) ToTitle();
    }
    void Resume() { state = State.Play; stateT = 10; acc = 0; hold1 = hold2 = new Inp(); term.ReleaseAll(); }

    void Ending(float dt)
    {
        cardT += dt; bool all = save.Total >= Levels.AllShards; int count = Closing.Length + (all ? 1 : 0);
        Backdrop(dt, Levels.TitleTheme, Math.Min(1, stateT / 14f));
        bool next = ctl.Ok || Esc();
        if (card >= count)
        {
            rd.BigText("THE END", rd.VW / 2, rd.VH / 5, rd.VW > 110 ? 2 : 1, 0xFFFFFF, 0xFFC060, clock); Blit();
            Centre(term.Rows - 4, all ? "All 18 star shards found. Somebody is waiting for you in Chapters." : save.Total + " of 18 star shards found. The others are still waiting.", 0xFFF0D0);
            if (cardT > 1.5f) { Centre(term.Rows - 2, OkName + " to return", 0xD0C0E0); if (next) ToTitle(); }
            return;
        }
        Blit(); string s = card < Closing.Length ? Closing[card] : Secret; int shown = (int)(cardT * 26); if (shown < s.Length) Blips(s, shown);
        Typed(term.Rows / 4, s, shown, 0xFFF8E8);
        if (next && shown < s.Length) cardT = s.Length / 26f; else if (next || cardT > s.Length / 26f + 4.5f) { card++; cardT = 0; typed = 0; }
    }
}
