// THE SMALLEST SUN - the game loop, menus, story and saving.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

[assembly: AssemblyTitle("The Smallest Sun")]
[assembly: AssemblyVersion("1.0.0.0")]

public sealed class Save
{
    public int unlocked = 1; public bool music = true, sound = true, gentle, finished, blocks, letters;
    public int[] shards = new int[Levels.Count]; public float[] best = new float[Levels.Count];
    string file;

    public int Total { get { int n = 0; foreach (int s in shards) for (int i = 0; i < 3; i++) n += s >> i & 1; return n; } }

    public static Save Load(string file)
    {
        Save s = new Save(); s.file = file;
        try
        {
            if (File.Exists(file))
                foreach (string line in File.ReadAllLines(file))
                {
                    int e = line.IndexOf('='); if (e < 0) continue;
                    string k = line.Substring(0, e).Trim(); string[] v = line.Substring(e + 1).Split(',');
                    if (k == "unlocked") s.unlocked = Math.Max(1, Math.Min(Levels.Count, int.Parse(v[0])));
                    if (k == "music") s.music = v[0] == "1";
                    if (k == "sound") s.sound = v[0] == "1";
                    if (k == "gentle") s.gentle = v[0] == "1";
                    if (k == "blocks") s.blocks = v[0] == "1";
                    if (k == "letters") s.letters = v[0] == "1";
                    if (k == "finished") s.finished = v[0] == "1";
                    if (k == "shards") for (int i = 0; i < Math.Min(v.Length, Levels.Count); i++) s.shards[i] = int.Parse(v[i]) & 7;
                    if (k == "best") for (int i = 0; i < Math.Min(v.Length, Levels.Count); i++) s.best[i] = Math.Max(0, float.Parse(v[i], CultureInfo.InvariantCulture));
                }
        }
        catch { } // a damaged save should never stop the game from starting
        return s;
    }
    public void Store()
    {
        if (file == null) return;
        string[] b = new string[best.Length]; for (int i = 0; i < b.Length; i++) b[i] = best[i].ToString("0.00", CultureInfo.InvariantCulture);
        try
        {
            File.WriteAllLines(file, new string[] { "unlocked=" + unlocked, "finished=" + (finished ? 1 : 0), "shards=" + string.Join(",", shards), "best=" + string.Join(",", b),
                "music=" + (music ? 1 : 0), "sound=" + (sound ? 1 : 0), "gentle=" + (gentle ? 1 : 0), "blocks=" + (blocks ? 1 : 0), "letters=" + (letters ? 1 : 0) });
        }
        catch { }
    }
}

public sealed class Game
{
    enum State { Title, Settings, Chapters, Cards, Play, Paused, Ending }

    const int DARKVOICE = 0xC9B8FF, WARM = 0xFFD28A, DIM = 0x8C88A8, WHITE = 0xF4F0FF;
    static readonly string[] Roman = { "I", "II", "III", "IV", "V", "VI" };
    static readonly string[] Under = { "where the spark fell", "where everything is thirsty", "where they sang to the dark", "where the wind goes home", "where the Cold keeps house", "the last lantern in the world" };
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

    readonly Term term = new Term(); readonly Audio au = new Audio(); Save save;
#if HD
    readonly HdRenderer rd = new HdRenderer(); double gpu;
#else
    readonly Renderer rd = new Renderer();
#endif
    int[] cf, cb; char[] cc; int zoom = 1, step = 4;
    State state = State.Title, back = State.Title; int sel, chapter; bool quit;
    double fpsAt; int fpsN, fps, targetFps; float slow;
    float clock, stateT;

    World w; Level lv; float acc, ppx, ppy, runTime, fadeIn; bool jumpP, flareP; int oldBest; float oldTime;
    readonly bool[] told = new bool[64]; readonly Queue<string> lines = new Queue<string>(); string line; float lineT; int typed;
    float emberT, moteT; double burnSfx;
    string[] cards; int card; float cardT; State afterCards;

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
        if (Arg(args, "--verify", null) != null) return Dev.Verify(-1) ? 0 : 1;
        if (Arg(args, "--window", null) != null && Relaunch(args)) return 0;
        Game g = new Game();
        try { return g.Run(args); }
        catch (Exception e)
        {
            g.au.Stop(); g.term.Close();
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
        term.Open(Arg(args, "--hidden", null) == null, Arg(args, "--windowed", null) == null); rd.Start(); if (Arg(args, "--symbols", null) != null) save.letters = true; if (Arg(args, "--real", null) != null) save.letters = false;
#else
        if (!term.Open(delegate { save.Store(); }))
        {
            Console.Error.WriteLine("This game needs a real terminal window. Double-click SmallestSun.exe, or run it from Windows Terminal.");
            return 1;
        }
#endif
        System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
        au.SoundOn = save.sound; au.MusicOn = save.music; au.Music(6, 0.5f);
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
            rd.Finish(); GL.Finish(); gpu += (term.Now - now - gpu) * 0.03;
            if (gpu > 0.80 / targetFps && rd.Scale > 0.5f && stateT > 1.5f) { rd.SetScale(rd.Scale > 0.8f ? 0.75f : 0.5f); gpu = 0.3 / targetFps; } // a slow graphics chip gets a slightly softer picture, not a slower game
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
        save.Store(); au.Stop(); term.Close();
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
    void Frost(float k) { rd.Frost = k * (save.letters ? 0.85f : 0.8f + 0.2f * (float)Math.Sin(clock * 5)); }
    void Gems(float x, float y, int mask) { for (int i = 0; i < 3; i++) rd.Gem((x + i * 2.1f) * ColW, y * RowH, RowH * 0.40f, (mask >> i & 1) != 0 ? 0x9FE8FF : 0x6C7C9C, (mask >> i & 1) != 0); }
    void Hud()
    {
        float h = Math.Max(0, Math.Min(1, w.heat / 100)), x = 2 * ColW, y = 1.1f * RowH, wd = 25 * ColW, ht = RowH * 0.62f; int hot = Renderer.Mix(0x78ACFF, 0xFFA93A, Math.Min(1, w.heat / 55)); if (w.heat < 25 && (int)(clock * 5) % 2 == 0) hot = 0xE8F2FF;
        rd.Panel(x - 3, y - 3, wd + 6, ht + 6, ht, 0x0A0814, 0x0A0814, 0.72f); if (h > 0.01f) { rd.Panel(x, y, Math.Max(ht, wd * h), ht, ht, Renderer.Mix(hot, 0xFFFFFF, 0.38f), Renderer.Mix(hot, 0x802818, 0.25f), 1); rd.Glow(x + Math.Max(ht, wd * h) - ht / 2, y + ht / 2, ht * 1.7f, ht * 1.7f, hot, 0.55f); }
        bool ready = w.dashReady && w.dashCd <= 0; float fx = x + wd + ht * 1.7f; rd.Panel(fx - ht * 0.62f, y + ht / 2 - ht * 0.62f, ht * 1.24f, ht * 1.24f, ht, ready ? 0xFFF0B8 : 0x3A3450, ready ? 0xFF9A3C : 0x2A2640, 1); if (ready) rd.Glow(fx, y + ht / 2, ht * 1.8f, ht * 1.8f, 0xFFB050, 0.5f);
        Gems(33.5f, 1.41f, w.shardMask); string r = Clock(runTime) + "    " + fps + " fps"; rd.Write(HdRenderer.SMALL, rd.PW - 2 * ColW, 0.75f * RowH, r, r.Length, 2, 0xA7A2C2, 0xA7A2C2, 1, 1);
    }
#else
    const int GAP = 1;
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

    static bool Up(int k) { return k == 38 || k == 'W'; }
    static bool Down(int k) { return k == 40 || k == 'S'; }
    static bool Yes(int k) { return k == 13 || k == 32 || k == 'Z'; }
    static bool JumpKey(int k) { return k == 32 || k == 'Z' || k == 'K' || k == 38 || k == 'W'; }
    static bool FlareKey(int k) { return k == 'X' || k == 'J' || k == 'C'; }

    void Go(State s) { state = s; stateT = 0; sel = 0; }
    void Pause() { Go(State.Paused); au.Hush(true); term.ReleaseAll(); }

    void Frame(float dt)
    {
        foreach (int k in term.Pressed) if (k == 'M' && state != State.Cards) { save.music = !save.music; au.MusicOn = save.music; } else if (k == 'G')
            {
#if HD
                save.letters = !save.letters;
#else
                save.blocks = !save.blocks;
#endif
            }
#if HD
        foreach (int k in term.Pressed) if (k == 0xBB || k == 0x6B) rd.SymbolSize(1); else if (k == 0xBD || k == 0x6D) rd.SymbolSize(-1); // + and -
        rd.Letters = save.letters;
#else
        rd.Symbols = !save.blocks;
#endif
        switch (state)
        {
            case State.Title: Title(dt); break;
            case State.Settings: Settings(dt); break;
            case State.Chapters: Chapters(dt); break;
            case State.Cards: Cards(dt); break;
            case State.Play: Play(dt); break;
            case State.Paused: Paused(); break;
            case State.Ending: Ending(dt); break;
        }
    }

    // Moves the selection and returns the chosen item, or -1.
    int Menu(int count)
    {
        int chosen = -1;
        foreach (int k in term.Pressed)
        {
            if (Up(k)) { sel = (sel + count - 1) % count; au.Play(Sfx.Move, 0, 0); }
            else if (Down(k)) { sel = (sel + 1) % count; au.Play(Sfx.Move, 0, 0); }
            else if (Yes(k) && chosen < 0) { chosen = sel; au.Play(Sfx.Select, 0, 0); }
        }
        return chosen;
    }
    bool Esc() { foreach (int k in term.Pressed) if (k == 27 || k == 8) return true; return false; }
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

    void Title(float dt)
    {
        string[] items = { save.unlocked > 1 || save.finished ? "Continue" : "Begin", "Chapters", "Settings", "Quit" };
        int c = Menu(items.Length);
        Backdrop(dt, 6, 0);
        int big = rd.VW > 150 ? 3 : 2, y = (int)(rd.VH * 0.13f);
        rd.BigText("THE SMALLEST", rd.VW / 2, y, 1, 0xE8D8FF, 0xA890E0, clock);
        bool sy = rd.Symbols; int below = sy ? 12 : 8, size = sy ? (rd.VH > 72 ? 4 : 2) : big + 1, high = sy ? 5 * size : 5 * (big + 1);
        rd.BigText("SUN", rd.VW / 2, y + below, size, 0xFFF6C8, 0xFF8A30, clock);
        Blit();
        int row = Math.Max((y + below + high + (sy ? 2 : 5)) * zoom / 2 + 1, term.Rows / 2);
        Items(row, items);
        if (save.Total > 0) Centre(term.Rows - 1, save.Total + " of 18 star shards", 0x9FE8FF);
        Centre(term.Rows - 2, 
#if HD
            "arrows or WASD to move     SPACE jump     X flare     M music     G symbols     F11 window"
#else
            "arrows or WASD to move   SPACE jump   X flare   M music   G change look"
#endif
            , DIM);
        if (term.Legacy) Centre(0, "Walking here: tap left or right to go, tap DOWN to stop.", 0xFFB0A0);
        if (c == 0) { int n = Math.Min(save.unlocked, Levels.Count) - 1; if (n == 0 && !save.finished) ShowCards(Opening, State.Play); else Begin(n); }
        if (c == 1) Go(State.Chapters);
        if (c == 2) { back = State.Title; Go(State.Settings); }
        if (c == 3) quit = true;
    }

    void Settings(float dt)
    {
        string[] items = { "Music         " + (save.music ? "on " : "off"), "Sound         " + (save.sound ? "on " : "off"), "Gentle mode   " + (save.gentle ? "on " : "off"), 
#if HD
            "Look          " + (save.letters ? "symbols" : "real"),
#else
            "Look      " + (save.blocks ? " blocks" : "symbols"),
#endif
            "Back" };
        int c = Menu(items.Length);
        if (back == State.Title) Backdrop(dt, 6, 0); else rd.Draw(w, w.px, w.py, clock);
        Blit(); Shade(0, 0, term.Cols, term.Rows, 0.5f);
        int y = term.Rows / 2 - 4; Heading(y, "S E T T I N G S", WHITE); Items(y + 2, items);
        Centre(y + 2 + 5 * GAP + 2, "Gentle mode: you no longer cool down, and the Cold bites less.", DIM);
        if (c == 0) { save.music = !save.music; au.MusicOn = save.music; }
        if (c == 1) { save.sound = !save.sound; au.SoundOn = save.sound; }
        if (c == 2) { save.gentle = !save.gentle; if (w != null) w.gentle = save.gentle; }
#if HD
        if (c == 3) save.letters = !save.letters;
#else
        if (c == 3) save.blocks = !save.blocks;
#endif
        if (c == 4 || Esc()) { save.Store(); Go(back); }
    }

    static string Clock(float t) { int m = (int)t / 60; return m + ":" + (t - m * 60).ToString("00.0", CultureInfo.InvariantCulture); }
    static string Shards(int mask) { return ((mask & 1) != 0 ? "*" : "-") + " " + ((mask & 2) != 0 ? "*" : "-") + " " + ((mask & 4) != 0 ? "*" : "-"); }

    void Chapters(float dt)
    {
        int c = Menu(Levels.Count);
        Backdrop(dt, sel < save.unlocked ? sel : 6, 0); Blit();
        int y = term.Rows / 2 - 6; Shade(term.Cols / 2 - 32, y - 1, 64, 8 + 6 * GAP, 0.45f);
        Heading(y, "C H A P T E R S", WHITE);
        for (int i = 0; i < Levels.Count; i++)
        {
            bool open = i < save.unlocked; string name = open ? Levels.Names[i] : ". . .";
            int tone = i == sel ? (open ? WARM : 0x7A6A78) : open ? 0xC8C0DC : 0x605C74;
#if HD
            float ry = y + 2 + i * GAP, left = term.Cols / 2f - 28; if (i == sel) rd.Panel((left - 1.5f) * ColW, (ry + 0.02f) * RowH, 59 * ColW, RowH * 1.38f, RowH * 0.68f, 0xB8622A, 0x7A3420, open ? 0.55f : 0.2f);
            rd.Write(HdRenderer.UI, left * ColW, ry * RowH, Roman[i], Roman[i].Length, 0, tone, tone, 1, 1); rd.Write(HdRenderer.UI, (left + 6) * ColW, ry * RowH, name, name.Length, 0, tone, tone, 1, 1);
            if (open) { Gems(left + 36, ry + 0.58f, save.shards[i]); string best = save.best[i] > 0 ? Clock(save.best[i]) : "-"; rd.Write(HdRenderer.UI, (left + 55) * ColW, ry * RowH, best, best.Length, 2, tone, tone, 1, 1); }
#else
            string s = (i == sel ? "> " : "  ") + Roman[i].PadRight(5) + name.PadRight(22) + (open ? Shards(save.shards[i]) + "   " + (save.best[i] > 0 ? Clock(save.best[i]).PadLeft(7) : "      -") : "".PadRight(15));
            Centre(y + 2 + i, s, tone);
#endif
        }
        Centre(y + 4 + 6 * GAP, "ENTER play   ESC back", DIM);
        if (c >= 0 && c < save.unlocked) { if (c == 0) ShowCards(Opening, State.Play); else Begin(c); }
        else if (Esc()) Go(State.Title);
    }

    // ---- story cards ------------------------------------------------------------------------------------

    void ShowCards(string[] text, State then) { cards = text; card = 0; cardT = 0; typed = 0; afterCards = then; if (then == State.Play) chapter = 0; Go(State.Cards); }

    void Cards(float dt)
    {
        cardT += dt; bool next = false, skip = Esc(); foreach (int k in term.Pressed) if (Yes(k) || FlareKey(k)) next = true;
        string s = cards[card]; int shown = (int)(cardT * 30);
        if (shown < s.Length) { Blips(s, shown); if (next && cardT > 0.15f) { cardT = 1000; next = false; } }
        else if (cardT < 999) { cardT = 1000; next = false; }
        Clear(0x07060E);
        Typed(term.Rows / 2 - 1, s, shown, 0xE6DCFF);
        if (cardT > 1001) Centre(term.Rows - 3, "SPACE to go on     ESC to skip", 0x5E5A78);
        if (skip || next) { card++; cardT = 0; typed = 0; if (skip || card >= cards.Length) Begin(chapter); }
    }
    void Blips(string s, int shown) { if (shown / 3 != typed) { typed = shown / 3; int i = Math.Min(s.Length - 1, shown); if (s[i] != ' ') au.Play(Sfx.Voice, 0, s[i]); } }

    // ---- playing -----------------------------------------------------------------------------------------

    void Begin(int n)
    {
        chapter = n; lv = Levels.Make(n); w = new World(lv); w.events = new List<GameEvent>(); w.gentle = save.gentle && !demo;
        rd.Load(lv, Themes.All[n]); rd.Camera(w.px, w.py, 0, 0, true);
        acc = 0; ppx = w.px; ppy = w.py; runTime = 0; fadeIn = 0; jumpP = flareP = false;
        Array.Clear(told, 0, told.Length); lines.Clear(); line = null; au.Hush(false); au.Music(n, 0.05f); Go(State.Play); term.ReleaseAll();
        if (demo) { route = Dev.Route(n, false, false); tick = 0; }
    }

    Inp ReadInput()
    {
        Inp k = new Inp();
        if (demo)
        {
            int at = tick / Dev.HOLD; if (route == null || at >= route.Count) return k;
            k = Dev.Act(route[at]); bool first = tick % Dev.HOLD == 0, flare = k.FlareP;
            k.JumpP = k.Jump && first && !(at > 0 && Dev.Jumps(route[at - 1])); k.FlareP = flare && first; tick++;
            return k;
        }
        k.L = term.Held(37, 'A', 'A'); k.R = term.Held(39, 'D', 'D'); k.U = term.Held(38, 'W', 'W'); k.D = term.Held(40, 'S', 'S');
        k.Jump = term.Held(32, 'Z', 'K') || k.U; k.JumpP = jumpP; k.FlareP = flareP; jumpP = flareP = false;
        return k;
    }

    void Play(float dt)
    {
        foreach (int k in term.Pressed)
        {
            if (demo) log.AppendLine("key " + k + " at " + clock.ToString("0.0"));
            if (JumpKey(k)) jumpP = true;
            if (FlareKey(k)) flareP = true;
            if (w.done) continue;
            if (k == 27 || k == 'P') { if (demo) { quit = true; return; } Pause(); PlayDraw(0); return; }
            if (k == 'R') w.Kill();
        }
        fadeIn = Math.Min(1, fadeIn + dt * 2.2f); acc += dt;
        while (acc >= World.DT)
        {
            acc -= World.DT; ppx = w.px; ppy = w.py; w.Step(ReadInput());
            if (!w.done && !w.dead) runTime += World.DT;
            if (Math.Abs(ppx - w.px) > 6 || Math.Abs(ppy - w.py) > 6) { ppx = w.px; ppy = w.py; }
            foreach (GameEvent e in w.events) Happened(e);
            w.events.Clear();
        }
        Listen(); Ambience(dt); rd.UpdateParts(dt);
        if (w.done)
        {
            rd.dawn = Math.Max(0, w.doneT - 0.5f) * (60 + w.doneT * 60);
            rd.Camera(lv.beacon.x * 4, lv.beacon.y * 4 - 6, 0, dt * 0.5f, false);
        }
        else { float f = Math.Min(1, acc / World.DT); rd.Camera(ppx + (w.px - ppx) * f, ppy + (w.py - ppy) * f, w.vx, dt, false); }
        PlayDraw(dt);
        if (w.done && w.doneT > 3.2f) Results();
    }

    void Happened(GameEvent e)
    {
        float pan = (e.x - rd.camX - rd.VW / 2f) / (rd.VW * 0.7f);
        switch (e.e)
        {
            case Ev.Jump: au.Play(Sfx.Jump, pan, 0); for (int i = 0; i < 4; i++) rd.Spawn(e.x, e.y, rd.Rnd(-14, 14), rd.Rnd(-6, 0), 0.3f, 0xB08870, 0, 2); break;
            case Ev.Land: if (e.a > 60) { au.Play(Sfx.Land, pan, 0); for (int i = 0; i < 6; i++) rd.Spawn(e.x, e.y - 0.5f, rd.Rnd(-26, 26), rd.Rnd(-9, 0), 0.35f, 0xC09070, 20, 3); } break;
            case Ev.Flare: au.Play(Sfx.Flare, pan, 0); rd.Burst(e.x, e.y, 26, 55, 0.5f, 0xFFF0B0, 0xFF7020, 0); rd.shake = Math.Max(rd.shake, 1.0f); break;
            case Ev.Lantern:
                au.Play(Sfx.Lantern, pan, 0); rd.Burst(e.x, e.y - 3, 46, 48, 1.1f, 0xFFF4C0, 0xFFA040, -10);
                int lit = 0; for (int i = 0; i < lv.lanterns.Count; i++) lit += w.lit >> i & 1;
                au.Music(chapter, lit / (float)lv.lanterns.Count); break;
            case Ev.Shard: au.Play(Sfx.Shard, pan, 0); rd.Burst(e.x, e.y, 40, 50, 0.9f, 0xE0FFFF, 0x60A0FF, 0); break;
            case Ev.Hurt: au.Play(Sfx.Hurt, pan, 0); rd.Burst(e.x, e.y, 22, 50, 0.5f, 0xC0E0FF, 0x5080FF, 30); rd.shake = 2.4f; break;
            case Ev.Die: au.Play(Sfx.Die, pan, 0); rd.Burst(e.x, e.y, 70, 70, 1.0f, 0xFFE0A0, 0xE04020, 50); rd.shake = 3f; break;
            case Ev.Respawn: rd.Camera(w.px, w.py, 0, 0, true); fadeIn = 0; au.Play(Sfx.Respawn, 0, 0); rd.Burst(e.x, e.y, 24, 30, 0.7f, 0xFFF0B0, 0xFF8030, -20); break;
            case Ev.Burn:
                for (int i = 0; i < 3; i++) rd.Spawn(e.x + rd.Rnd(-2, 2), e.y, rd.Rnd(-8, 8), rd.Rnd(-34, -8), rd.Rnd(0.4f, 1.1f), i == 0 ? 0xFFE080 : 0xFF6020, -20, 1);
                if (term.Now - burnSfx > 0.045) { burnSfx = term.Now; au.Play(Sfx.Burn, pan, 0); }
                break;
            case Ev.Crumble: au.Play(Sfx.Crumble, pan, e.a); for (int i = 0; i < (e.a == 0 ? 3 : 9); i++) rd.Spawn(e.x + rd.Rnd(-2, 2), e.y + 2, rd.Rnd(-6, 6), rd.Rnd(0, 10), 0.7f, 0xA08878, 90, 0); break;
            case Ev.Melt: au.Play(Sfx.Melt, pan, 0); rd.Burst(e.x, e.y, 44, 60, 0.8f, 0xFFFFFF, 0x60A8FF, 25); rd.shake = Math.Max(rd.shake, 1.6f); break;
            case Ev.Beacon:
                au.Play(Sfx.Beacon, 0, 0); au.Music(chapter == 5 ? 7 : chapter, 1); rd.shake = 3; rd.dawnX = e.x; rd.dawnY = e.y; rd.Burst(e.x, e.y - 8, 160, 90, 1.8f, 0xFFFFE0, 0xFF9030, -8);
                lines.Clear(); line = null; oldBest = save.shards[chapter]; oldTime = save.best[chapter];
                log.AppendLine("chapter " + (chapter + 1) + " finished in " + runTime.ToString("0.0") + "s, falls " + w.deaths);
                if (!demo)
                {
                    save.shards[chapter] |= w.shardMask; if (oldTime <= 0 || runTime < oldTime) save.best[chapter] = runTime;
                    save.unlocked = Math.Max(save.unlocked, Math.Min(Levels.Count, chapter + 2)); if (chapter == 5) save.finished = true; save.Store();
                }
                break;
        }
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
            else rd.Spawn(x, y, rd.Rnd(-3, 3), rd.Rnd(-4, 2), rd.Rnd(1.5f, 3.5f), chapter == 1 ? 0x4C6028 : chapter == 2 ? 0x2C5864 : chapter == 5 ? 0x603828 : 0x40405C, 0, 0);
        }
        if (w.done) for (int i = 0; i < 2; i++) rd.Spawn(lv.beacon.x * 4 + 2 + rd.Rnd(-4, 4), lv.beacon.y * 4 - 14, rd.Rnd(-10, 10), rd.Rnd(-40, -14), rd.Rnd(0.6f, 1.8f), 0xFFB050, -4, 0.6f);
    }

    // The voice in the dark: lines wait their turn, so nothing is cut off by running ahead.
    void Listen()
    {
        int tx = (int)(w.CX / 4), ty = (int)(w.CY / 4);
        for (int i = 0; i < lv.story.Count; i++)
        {
            Story s = lv.story[i]; if (told[i] || tx < s.x || tx >= s.x + s.w || ty < s.y || ty >= s.y + s.h || w.dead || w.done) continue;
            told[i] = true; lines.Enqueue(s.text);
        }
    }
    void Caption(float dt)
    {
        if (line == null && lines.Count > 0 && stateT > 1.2f) { line = lines.Dequeue(); lineT = 0; typed = 0; }
        if (line == null) return;
        lineT += dt; int shown = (int)(lineT * 34); if (shown < line.Length) Blips(line, shown);
        float full = line.Length / 34f, stay = full + (lines.Count > 0 ? 1.8f : 3.6f);
        List<string> l = Wrap(line, Math.Min(64, term.Cols - 8));
        Typed(term.Rows - 2 - l.Count, line, shown, lineT > stay - 0.4f ? 0x7A6F9C : DARKVOICE);
        if (lineT > stay) line = null;
    }

    void PlayDraw(float dt)
    {
        float f = Math.Min(1, acc / World.DT);
        rd.Draw(w, ppx + (w.px - ppx) * f, ppy + (w.py - ppy) * f, clock);
        if (!w.done && w.heat < 32 && !w.dead) Frost((32 - w.heat) / 32);
        float fade = w.dead ? Math.Min(1, Math.Max(0, (0.85f - w.deadT) / 0.35f)) : fadeIn; if (fade < 1) rd.Fade(fade);
        bool card = stateT < 3.4f && !demo && !w.done && w.deaths == 0; string nm = Levels.Names[chapter];
        bool big = card && Renderer.TextWidth(nm, 1) < rd.VW - 6;
        if (big) rd.BigText(nm, rd.VW / 2, rd.VH / 4, 1, 0xFFF4DC, 0xC8A0F0, clock);
        Blit();
        if (w.done) return;
        if (card)
        {
            int y = rd.VH / 4 * zoom / 2; Centre(y - 2, "CHAPTER " + Roman[chapter], DIM); if (!big) Centre(y, nm, WHITE);
            Centre(y + (rd.Symbols ? 6 : 4), Under[chapter], 0xC0B0E0);
        }
        Hud(); Caption(dt);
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
        Text(18 + N, 0, Shards(w.shardMask) + " ", 0x9FE8FF);
        string r = " " + Clock(runTime) + "   " + fps + " fps "; Text(term.Cols - r.Length - 1, 0, r, DIM);
    }
#endif

    void Results()
    {
        if (demo) { if (w.doneT > 4.5f) quit = true; return; }
        int y = term.Rows / 2 - 5, x = term.Cols / 2 - 22; Shade(x, y, 44, 11, 0.28f);
        Heading(y + 1, "CHAPTER " + Roman[chapter] + " COMPLETE", WARM);
        Centre(y + 3, "time    " + Clock(runTime) + (oldTime > 0 && runTime < oldTime ? "   new best!" : oldTime > 0 ? "   best " + Clock(oldTime) : ""), WHITE);
#if HD
        Gems(term.Cols / 2f - 2.1f, y + 4.95f, w.shardMask | oldBest);
#else
        Centre(y + 4, "shards  " + Shards(w.shardMask | oldBest), 0x9FE8FF);
#endif
        Centre(y + 4 + GAP, w.deaths == 0 ? "never went out" : "went out " + w.deaths + (w.deaths == 1 ? " time" : " times"), WHITE);
        if (w.doneT < 3.8f) return;
        Centre(y + 8, chapter == 5 ? "SPACE to see the morning" : "SPACE for the next chapter     ESC title", DIM);
        bool next = false; foreach (int k in term.Pressed) if (Yes(k)) next = true;
        if (next) { au.Play(Sfx.Select, 0, 0); if (chapter == 5) { card = 0; cardT = 0; typed = 0; Go(State.Ending); } else Begin(chapter + 1); }
        else if (Esc()) { if (chapter == 5) { card = 0; cardT = 0; typed = 0; Go(State.Ending); } else ToTitle(); }
    }

    void ToTitle() { au.Hush(false); au.Music(6, 0.5f); Array.Clear(rd.parts, 0, rd.parts.Length); w = null; Go(State.Title); }

    void Paused()
    {
        string[] items = { "Keep going", "Back to the last lantern", "Start this chapter again", "Settings", "Leave to title" };
        int c = Menu(items.Length); bool p = Esc(); foreach (int k in term.Pressed) if (k == 'P') p = true;
        if (stateT < 0.05f) p = false; // the key press that opened this menu
        rd.Draw(w, w.px, w.py, clock); Blit(); Shade(0, 0, term.Cols, term.Rows, 0.38f);
        int y = term.Rows / 2 - 4; Heading(y, "P A U S E D", WHITE); Items(y + 2, items);
        Centre(y + 2 + 5 * GAP + 2, "The dark will wait. It is good at that.", 0x7E74A0);
        if (c == 0 || p) { au.Hush(false); Resume(); }
        if (c == 1) { au.Hush(false); Resume(); w.Kill(); }
        if (c == 2) Begin(chapter);
        if (c == 3) { back = State.Paused; Go(State.Settings); }
        if (c == 4) ToTitle();
    }
    void Resume() { state = State.Play; stateT = 10; acc = 0; jumpP = flareP = false; term.ReleaseAll(); }

    void Ending(float dt)
    {
        cardT += dt; bool all = save.Total == 18; int count = Closing.Length + (all ? 1 : 0);
        Backdrop(dt, 6, Math.Min(1, stateT / 14f));
        bool next = false; foreach (int k in term.Pressed) if (Yes(k) || k == 27) next = true;
        if (card >= count)
        {
            rd.BigText("THE END", rd.VW / 2, rd.VH / 5, rd.VW > 110 ? 2 : 1, 0xFFFFFF, 0xFFC060, clock); Blit();
            Centre(term.Rows - 4, all ? "All 18 star shards found. Thank you for giving some back." : save.Total + " of 18 star shards found. The others are still waiting.", 0xFFF0D0);
            if (cardT > 1.5f) { Centre(term.Rows - 2, "SPACE to return", 0xD0C0E0); if (next) ToTitle(); }
            return;
        }
        Blit(); string s = card < Closing.Length ? Closing[card] : Secret; int shown = (int)(cardT * 26); if (shown < s.Length) Blips(s, shown);
        Typed(term.Rows / 4, s, shown, 0xFFF8E8);
        if (next && shown < s.Length) cardT = s.Length / 26f; else if (next || cardT > s.Length / 26f + 4.5f) { card++; cardT = 0; typed = 0; }
    }
}
