// Draws the same world as the terminal versions, but with every real pixel of the screen, on the graphics card.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;

public sealed class HdRenderer : Renderer
{
    const int T = Level.T; public const int VIEW = 80;   // the view is always 80 units (20 tiles) high
    public const int UI = 0, SMALL = 1, STORY = 2, TITLE = 3;
    public bool Letters; public int CellW = 6;           // the symbol look, and how small its symbols are
    public float Frost, Scale = 1; public int PW, PH;    // window size in pixels
    public int Screen;                                   // 0 is the window; the tests draw into memory instead

    float fade = 1, viewW; int[] sceneTex = new int[1], lightTex = new int[2]; int sceneFbo, lightFbo, sw, sh, lw, lh;
    int[] bloomTex = new int[5], bloomFbo = new int[5], bw = new int[5], bh = new int[5];
    int pLight, pGround, pThing, pDown, pUp, pPost, pUi, noiseTex, sdfTex, fontTex, glyphTex, glyphFor, vFull, bFull, vThing, bThing, vLight, bLight; bool ready, dirty = true;
    const int TONES = 14; const string Glyphs = " .,:;~=+*?%&#@" + "|/-\\"; // light to heavy, then the four edge directions

    enum Mode { Blank, World, Backdrop } Mode mode; bool pose; World w; float px, py, t, sunrise; readonly List<float> chillX = new List<float>(), chillY = new List<float>(); float lastT;
    static readonly float[] corner = { 0, 0, 1, 0, 0, 1, 1, 0, 1, 1, 0, 1 }, screen = { -1, -1, 3, -1, -1, 3 };

    // ---- set-up --------------------------------------------------------------------------------------------

    public int Quality; // 1 low, 2 medium, 3 high
    public void SetQuality(int q)
    {
        if (q == Quality) return; Quality = q; dirty = true; GL.DeleteProgram(ref pLight); GL.DeleteProgram(ref pGround); GL.DeleteProgram(ref pThing);
        pLight = GL.Program("light", Shaders.LightVertex, Shaders.At(q, Shaders.LightFragment)); pGround = GL.Program("ground", Shaders.FullVertex, Shaders.At(q, Shaders.GroundFragment)); pThing = GL.Program("things", Shaders.ThingVertex, Shaders.At(q, Shaders.ThingFragment));
    }

    public void Start()
    {
        string v = Shaders.FullVertex; SetQuality(3);
        pDown = GL.Program("down", v, Shaders.DownFragment); pUp = GL.Program("up", v, Shaders.UpFragment); pPost = GL.Program("post", v, Shaders.PostFragment); pUi = GL.Program("ui", Shaders.UiVertex, Shaders.UiFragment);
        vFull = GL.Vao(out bFull, 2); vThing = GL.Vao(out bThing, 2, 2, 4, 4, 1); vLight = GL.Vao(out bLight, 2, 4, 3);
        byte[] n = new byte[256 * 256]; new Random(11).NextBytes(n);
        noiseTex = GL.Texture(0x8229, 256, 256, GL.RED, GL.UBYTE, n, GL.LINEAR, GL.LINEAR, GL.REPEAT);
        sdfTex = GL.Texture(GL.R32F, 1, 1, GL.RED, GL.FLOAT, new float[] { -9 }, GL.LINEAR, GL.LINEAR, GL.CLAMP);
        th = Themes.All[6]; ready = true;
    }

    public void SetWindow(int w, int h)
    {
        if (w == PW && h == PH) return;
        PW = w; PH = h; viewW = VIEW * w / (float)h; Resize((int)Math.Ceiling(viewW), VIEW); dirty = true; BuildFonts();
    }

    static int Target(int w, int h) { return GL.Texture(GL.RGBA16F, w, h, GL.RGBA, GL.FLOAT, IntPtr.Zero, GL.LINEAR, GL.LINEAR, GL.CLAMP); }
    void Targets()
    {
        if (!dirty) return; dirty = false; GL.Finish();
        GL.DeleteTarget(ref sceneFbo); GL.DeleteTarget(ref lightFbo); for (int i = 0; i < 5; i++) GL.DeleteTarget(ref bloomFbo[i]);
        GL.Delete(ref sceneTex[0]); GL.Delete(ref lightTex[0]); GL.Delete(ref lightTex[1]); for (int i = 0; i < 5; i++) GL.Delete(ref bloomTex[i]);
        sw = Math.Max(16, (int)(PW * Scale)); sh = Math.Max(16, (int)(PH * Scale)); int part = Quality >= 3 ? 3 : Quality == 2 ? 4 : 6; lw = Math.Max(8, sw / part); lh = Math.Max(8, sh / part);
        sceneTex[0] = Target(sw, sh); sceneFbo = GL.Target(sceneTex); lightTex[0] = Target(lw, lh); lightTex[1] = Target(lw, lh); lightFbo = GL.Target(lightTex);
        for (int i = 0; i < 5; i++) { bw[i] = Math.Max(2, sw >> i + 1); bh[i] = Math.Max(2, sh >> i + 1); bloomTex[i] = Target(bw[i], bh[i]); bloomFbo[i] = GL.Target(bloomTex[i]); }
    }
    public void SetScale(float s) { if (s != Scale) { Scale = s; dirty = true; } }

    // Every rock pixel knows how deep it is, and every point of air how far the nearest rock is.
    public override void Load(Level level, Theme theme)
    {
        base.Load(level, theme); show = new float[level.W * level.H]; for (int i = 0; i < show.Length; i++) show[i] = -1; mode = Mode.Blank; w = null; chillX.Clear(); chillY.Clear();
        if (!ready) return;
        const int R = 8; int W = level.W * R, H = level.H * R; bool[] rock = new bool[W * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) rock[y * W + x] = level.Rock(x / R, y / R);
        float[] inside = Distance(rock, W, H, false), outside = Distance(rock, W, H, true), d = new float[W * H]; float u = (float)T / R;
        for (int i = 0; i < d.Length; i++) d[i] = rock[i] ? (inside[i] - 0.5f) * u : -(outside[i] - 0.5f) * u;
        GL.Delete(ref sdfTex); sdfTex = GL.Texture(GL.R32F, W, H, GL.RED, GL.FLOAT, d, GL.LINEAR, GL.LINEAR, GL.CLAMP);
    }
    static float[] Distance(bool[] g, int W, int H, bool to) // distance to the nearest cell where g == to
    {
        int n = W * H; int[] dx = new int[n], dy = new int[n]; for (int i = 0; i < n; i++) if (g[i] != to) dx[i] = dy[i] = 5000;
        for (int pass = 0; pass < 2; pass++)
            for (int j = 0; j < H; j++)
            {
                int y = pass == 0 ? j : H - 1 - j, s = pass == 0 ? -1 : 1;
                for (int k = 0; k < W; k++) { int x = pass == 0 ? k : W - 1 - k; Try(dx, dy, W, H, x, y, s, 0); Try(dx, dy, W, H, x, y, 0, s); Try(dx, dy, W, H, x, y, s, s); Try(dx, dy, W, H, x, y, -s, s); }
                for (int k = W - 1; k >= 0; k--) { int x = pass == 0 ? k : W - 1 - k; Try(dx, dy, W, H, x, y, -s, 0); }
            }
        float[] d = new float[n]; for (int i = 0; i < n; i++) d[i] = Math.Min(200, (float)Math.Sqrt((double)dx[i] * dx[i] + (double)dy[i] * dy[i]));
        return d;
    }
    static void Try(int[] dx, int[] dy, int W, int H, int x, int y, int ox, int oy)
    {
        int a = x + ox, b = y + oy; if (a < 0 || b < 0 || a >= W || b >= H) return;
        int i = y * W + x, j = b * W + a, nx = dx[j] + ox, ny = dy[j] + oy;
        if ((long)nx * nx + (long)ny * ny < (long)dx[i] * dx[i] + (long)dy[i] * dy[i]) { dx[i] = nx; dy[i] = ny; }
    }

    // ---- what the game asks for; the drawing itself happens in Finish -------------------------------------------

    public override void Draw(World world, float x, float y, float time) { w = world; px = x; py = y; t = time; mode = Mode.World; }
    public override void Backdrop(float time, int theme, float sun) { th = Themes.All[theme]; t = time; sunrise = sun; mode = Mode.Backdrop; pose = Posing; }
    public override void Fade(float k) { fade = k; }
    public void Blank() { mode = Mode.Blank; }
    public override void BigText(string s, int cx, int y, int scale, int c1, int c2, float time)
    {
        float u = PH / (float)VIEW, size = scale * 5 * u; // capital height in pixels
        if (scale == 1) Glow(cx * u, (y + scale * 2.5f) * u, Width(TITLE, s, size / cap) * 0.62f, size * 1.1f, 0x000000, 0.45f);
        Write(TITLE, cx * u, y * u - fonts[TITLE].top * size / cap, s, s.Length, 1, c1, c2, 1, size / cap);
    }

    // ---- quads ---------------------------------------------------------------------------------------------

    float[] vb = new float[13 * 6 * 4000]; int vn;
    void Quad(float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, float r, float g, float b, float a, float p0, float p1, float p2, float p3, int kind)
    {
        if (vn + 78 > vb.Length) Array.Resize(ref vb, vb.Length * 2);
        for (int i = 0; i < 12; i += 2)
        {
            float cx = corner[i], cy = corner[i + 1];
            vb[vn++] = x0 + (x1 - x0) * cx; vb[vn++] = y0 + (y1 - y0) * cy; vb[vn++] = u0 + (u1 - u0) * cx; vb[vn++] = v0 + (v1 - v0) * cy;
            vb[vn++] = r; vb[vn++] = g; vb[vn++] = b; vb[vn++] = a; vb[vn++] = p0; vb[vn++] = p1; vb[vn++] = p2; vb[vn++] = p3; vb[vn++] = kind;
        }
    }
    // a thing centred at x, y whose local coordinates are plain units
    void Thing(int kind, float x, float y, float l, float up, float rt, float dn, int rgb, float a, float p0, float p1, float p2, float p3)
    {
        if (x + rt < cx0 || x + l > cx0 + viewW || y + dn < cy0 || y + up > cy0 + VIEW) return;
        Quad(x + l, y + up, x + rt, y + dn, l, up, rt, dn, (rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a, p0, p1, p2, p3, kind);
    }
    void Halo(float x, float y, float r, int rgb, float k) { if (x + r < cx0 || x - r > cx0 + viewW || y + r < cy0 || y - r > cy0 + VIEW) return; Quad(x - r, y - r, x + r, y + r, -1, -1, 1, 1, (rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, k, 0, 0, 0, 0, 0); }

    float[] lb = new float[9 * 6 * 64]; int ln;
    void Lamp(float x, float y, float rad, float r, float g, float b, bool shadows)
    {
        if (rad < 1 || x + rad < cx0 || x - rad > cx0 + viewW || y + rad < cy0 || y - rad > cy0 + VIEW) return;
        if (ln + 54 > lb.Length) Array.Resize(ref lb, lb.Length * 2);
        for (int i = 0; i < 12; i += 2) { lb[ln++] = x + rad * (corner[i] * 2 - 1); lb[ln++] = y + rad * (corner[i + 1] * 2 - 1); lb[ln++] = x; lb[ln++] = y; lb[ln++] = rad; lb[ln++] = shadows ? 1 : 0; lb[ln++] = r; lb[ln++] = g; lb[ln++] = b; }
    }

    static float H(int a, int b) { uint h = unchecked((uint)a * 0x9E3779B1u ^ (uint)b * 0x85EBCA77u); h ^= h >> 15; h = unchecked(h * 0x2C1B3C6Du); h ^= h >> 12; h = unchecked(h * 0x297A2D39u); return ((h ^ h >> 15) & 0xFFFF) / 65535f; }
    static float S(double x) { return (float)Math.Sin(x); }

    // ---- a frame ---------------------------------------------------------------------------------------------

    float cx0, cy0, glideT;
    public void Finish()
    {
        Targets(); vn = ln = 0; bool world = mode == Mode.World && w != null; float calm = Letters ? 1 : 0;
        if (world)
        {
            cx0 = MW <= viewW ? (MW - viewW) / 2 : Clamp(camX, 0, MW - viewW); cy0 = camY;
            if (shake > 0.05f && !Letters) { cx0 += S(t * 61) * shake * 0.35f; cy0 += S(t * 47 + 1) * shake * 0.35f; }
            float unit = PH / (float)VIEW; // whole pixels, or whole symbols in the symbol look, so nothing shimmers while moving
            float gx = Letters ? CellW : 1, gy = Letters ? CellH : 1; cx0 = (float)Math.Round(cx0 * unit / gx) * gx / unit; cy0 = (float)Math.Round(cy0 * unit / gy) * gy / unit;
            Glide(Clamp(t - glideT, 0, 0.1f)); glideT = t; WorldLamps(); WorldThings();
        }
        else if (mode == Mode.Backdrop) { cx0 = cy0 = 0; BackdropThings(); }

        if (mode == Mode.Blank) { GL.To(Screen, PW, PH); GL.ClearColor(0.022f, 0.02f, 0.045f, 1); GL.Clear(GL.COLOR_BIT); }
        else
        {
            GL.Enable(GL.BLEND); GL.BlendFunc(GL.ONE, GL.ONE); GL.To(lightFbo, lw, lh); GL.ClearColor(0, 0, 0, 0); GL.Clear(GL.COLOR_BIT); Uniforms(pLight, world, calm);
            if (ln > 0) GL.DrawVerts(vLight, bLight, lb, ln, 9);
            GL.Disable(GL.BLEND); GL.To(sceneFbo, sw, sh); Uniforms(pGround, world, calm); GL.DrawVerts(vFull, bFull, screen, 6, 2);
            GL.Enable(GL.BLEND); GL.BlendFunc(GL.ONE, GL.ONE_MINUS_SRC_ALPHA); Uniforms(pThing, world, calm); if (vn > 0) GL.DrawVerts(vThing, bThing, vb, vn, 13);
            Glow();
            GL.To(Screen, PW, PH); GL.Use(pPost); GL.Bind(0, sceneTex[0]); GL.Bind(1, bloomTex[0]); GL.Bind(2, glyphTex); GL.Bind(3, noiseTex); GL.Tex("tSrc", 0); GL.Tex("tBloom", 1); GL.Tex("tGlyph", 2); GL.Tex("tNoise", 3);
            GL.Set("uPost", fade, Frost, t, Letters ? 0.30f : 0.85f); GL.Set("uSize", PW, PH, 0, 0); GL.Set("uSym", CellW, CellH, calm, TONES); GL.DrawVerts(vFull, bFull, screen, 6, 2);
        }
        GL.Enable(GL.BLEND); GL.BlendFunc(GL.ONE, GL.ONE_MINUS_SRC_ALPHA); GL.Use(pUi); GL.Bind(0, fontTex); GL.Tex("tFont", 0); GL.Set("uSize", PW, PH, 0, 0);
        if (un > 0) GL.DrawVerts(vThing, bThing, ub, un, 13);
        un = 0; fade = 1; Frost = 0;
    }

    void Glow()
    {
        GL.Disable(GL.BLEND); GL.Use(pDown); GL.Tex("tSrc", 0); int src = sceneTex[0], w0 = sw, h0 = sh;
        for (int i = 0; i < 5; i++) { GL.To(bloomFbo[i], bw[i], bh[i]); GL.Bind(0, src); GL.Set("uTexel", 1f / w0, 1f / h0, 0, i == 0 ? 1 : 0); GL.DrawVerts(vFull, bFull, screen, 6, 2); src = bloomTex[i]; w0 = bw[i]; h0 = bh[i]; }
        GL.Enable(GL.BLEND); GL.BlendFunc(GL.ONE, GL.ONE); GL.Use(pUp); GL.Tex("tSrc", 0);
        for (int i = 4; i > 0; i--) { GL.To(bloomFbo[i - 1], bw[i - 1], bh[i - 1]); GL.Bind(0, bloomTex[i]); GL.Set("uTexel", 1f / bw[i], 1f / bh[i], 0.75f, 0); GL.DrawVerts(vFull, bFull, screen, 6, 2); }
        GL.Disable(GL.BLEND);
    }

    void Uniforms(int p, bool world, float calm)
    {
        GL.Use(p); GL.Bind(0, noiseTex); GL.Bind(1, sdfTex); GL.Bind(2, p == pLight ? 0 : lightTex[0]); GL.Bind(3, p == pLight ? 0 : lightTex[1]); GL.Tex("tNoise", 0); GL.Tex("tSdf", 1); GL.Tex("tLight", 2); GL.Tex("tDir", 3);
        GL.Set("uCam", cx0, cy0, viewW, VIEW); GL.Set("uTime", t, calm, th.scenery, VIEW / (float)sh * 0.8f);
        GL.Set("uSkyTop", th.skyTop, 1); GL.Set("uSkyBot", th.skyBot, 1); GL.Set("uFar", th.far, 1); GL.Set("uNear", th.near, 1); GL.Set("uRock", th.rock, 1); GL.Set("uDeep", th.deep, 1); GL.Set("uAccent", th.accent, 1);
        if (world)
        {
            GL.Set("uAmb", th.ar, th.ag, th.ab, 1); GL.Set("uDawn", dawnX, dawnY, dawn, Math.Min(1, dawn / 20) * Math.Max(0, 1 - dawn / 500)); GL.Set("uSun", 0, 0, 0, 0);
            GL.Set("uMap", MW, MH, lv.openSky ? 1 : 0, 0); GL.Set("uScroll", cx0, Math.Max(0, MH - VIEW - cy0), Math.Max(0, cy0), 0);
        }
        else
        {
            float s = sunrise, k = 0.95f; GL.Set("uAmb", th.ar * k + (1.45f - th.ar) * s, th.ag * k + (1.32f - th.ag) * s, th.ab * k + (1.22f - th.ab) * s, 1); GL.Set("uDawn", 0, 0, 0, 0);
            GL.Set("uSun", viewW / 2, VIEW * (1.12f - 0.72f * s), 13.5f, s); GL.Set("uMap", 1, 1, 1, 0); GL.Set("uScroll", t * 6, 0, 0, 1);
        }
    }

    float Flicker(float seed) { return Letters ? 1 : 1 + 0.035f * S(t * 9.1f + seed) * S(t * 5.3f + seed * 2) + 0.02f * S(t * 23 + seed); }

    void WorldLamps()
    {
        for (int i = 0; i < lv.lanterns.Count; i++)
        {
            float x = lv.lanterns[i].x * T + 2, y = lv.lanterns[i].y * T - 2.6f;
            if (w.Shines(i)) Lamp(x, y, 54 * Flicker(i * 3), 1.30f, 0.86f, 0.44f, true); else Lamp(x, y, 12, 0.30f, 0.30f, 0.48f, false);
        }
        for (int i = 0; i < lv.shards.Count; i++) if ((w.shardMask >> i & 1) == 0) Lamp(lv.shards[i].x * T + 2, lv.shards[i].y * T + 2, 20, 0.40f, 0.82f, 0.95f, true);
        float glide = lastT == 0 || t < lastT ? 1 : 1 - (float)Math.Exp(-(t - lastT) * 45); lastT = t; // ghosts move 120 times a second; glide between the steps
        for (int i = 0; i < w.chills.Length; i++)
        {
            if (chillX.Count <= i) { chillX.Add(w.chills[i].x); chillY.Add(w.chills[i].y); }
            if (Math.Abs(chillX[i] - w.chills[i].x) + Math.Abs(chillY[i] - w.chills[i].y) > 6) { chillX[i] = w.chills[i].x; chillY[i] = w.chills[i].y; }
            chillX[i] += (w.chills[i].x - chillX[i]) * glide; chillY[i] += (w.chills[i].y - chillY[i]) * glide;
            if (w.chills[i].gone <= 0 && !w.done) Lamp(chillX[i], chillY[i], 19, 0.30f, 0.50f, 0.98f, false);
        }
        for (int i = 0, n = 0; i < w.burn.Length && n < 12; i += 3) if (w.burn[i] > 0 && w.burn[i] < 0.45f) { n++; Lamp(lv.brambles[i].x * T + 2, lv.brambles[i].y * T + 2, 26, 0.30f, 0.13f, 0.03f, false); }
        float bx = lv.beacon.x * T + 2, by = lv.beacon.y * T - 9;
        ExtraLamps(); FoundLamps();
        if (w.done) Lamp(bx, by, 95, 1.7f, 1.25f, 0.7f, false); else Lamp(bx, by, 28, 0.50f, 0.36f, 0.52f, false);
        if (!w.dead && !w.done)
        {
            float h = w.heat / 100, f = Math.Max(0, w.dashCd / 0.32f); if (Letters) f *= 0.5f;
            if (w.dim) h *= 0.15f;
            float lr = 1.20f + f * 0.45f, lg = 0.72f + 0.2f * h + f * 0.32f, lb = 0.29f + 0.18f * h + f * 0.15f; // your flame colours the world a little, but never so much that it gets hard to see
            if (flame > 0) { int c = Wardrobe.Mid(flame, t); lr = lr * 0.45f + (c >> 16 & 255) / 255f * 0.62f; lg = lg * 0.45f + (c >> 8 & 255) / 255f * 0.58f; lb = lb * 0.45f + (c & 255) / 255f * 0.55f; }
            Lamp(px + 1.5f, py + 2, (19 + 30 * h) * Flicker(1) * (w.dim ? 0.5f : 1) + f * 16, lr, lg, lb, true);
        }
    }

    void WorldThings()
    {
        int tx0 = Math.Max(0, (int)(cx0 / T) - 1), tx1 = Math.Min(lv.W - 1, (int)((cx0 + viewW) / T) + 1), ty0 = Math.Max(0, (int)(cy0 / T) - 3), ty1 = Math.Min(lv.H - 1, (int)((cy0 + VIEW) / T) + 1);
        // hanging things and grass, behind everything else
        for (int ty = ty0; ty <= ty1; ty++) for (int tx = tx0; tx <= tx1; tx++)
            {
                if (lv.At(tx, ty) != '.' || lv.calm) continue; float x = tx * T, y = ty * T;
                if (ty > 0 && lv.At(tx, ty - 1) == '#')
                    for (int k = 0; k < 5; k++)
                    {
                        float h = H(tx * 5 + k, ty * 7 + 1); if (h > 0.62f) continue; float len = 0.7f + h * h * 9 + (h < 0.10f ? (lv.number == 1 ? 9 : 4) : 0), bx = x + 0.4f + k * 0.8f, ww = 0.16f + len * (lv.number == 1 ? 0.03f : 0.075f); bool ice = lv.number == 4;
                        int c = ice ? 0xC4DCFF : lv.number == 1 ? 0x86603E : Mix(th.rock, th.deep, 0.45f); float sway = lv.number == 1 ? 1.5f + S(t * 1.1f + bx) * (Letters ? 0 : 1) : 0;
                        Quad(bx - 1.4f, y - 0.5f, bx + 1.4f, y + len, -1.4f, 0, 1.4f, 1, (c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f, 1, ww, bx, sway, ice ? 1 : 0, 17);
                    }
                if (lv.At(tx, ty + 1) == '#') Grass(x, y + T, tx, ty);
            }
        for (int i = 0; i < lv.lanterns.Count; i++) Thing(7, lv.lanterns[i].x * T + 2, lv.lanterns[i].y * T + T, -3.4f, -12, 3.4f, 0.1f, 0xFFFFFF, 1, w.Shines(i) ? 1 : 0, i * 2, 0, 0);
        if (lv.arena != null) for (int i = 0; i < lv.arena.braziers.Length; i++) Thing(7, lv.arena.braziers[i].x * T + 2, lv.arena.braziers[i].y * T + T, -3.4f, -12, 3.4f, 0.1f, 0xFFFFFF, 1, (w.boss.lit >> i & 1) != 0 ? 1 : 0, i * 2 + 1, 0, 0);
        DrawBeaconHd();
        for (int ty = ty0; ty <= ty1; ty++) for (int tx = tx0; tx <= tx1; tx++)
            {
                char c = lv.At(tx, ty); float x = tx * T, y = ty * T; int ix = lv.idx[ty * lv.W + tx];
                if (c == '=')
                {
                    if (tx > tx0 && lv.At(tx - 1, ty) == '=') continue; int n = 1; while (lv.At(tx + n, ty) == '=') n++;
                    float hw = n * T / 2f; Thing(1, x + hw, y + 0.85f, -hw - 0.3f, -1.2f, hw + 0.3f, 1.2f, Mix(th.rock, th.accent, 0.30f), 1, hw, 0.85f, tx * 3, 0);
                }
                else if (c == '^' || c == 'v')
                    for (int k = 0; k < 3; k++)
                    {
                        float h = 2.6f + H(tx * 3 + k, ty) * 1.5f, bx = x + 0.65f + k * 1.35f; bool up = c == '^'; float b0 = up ? y + T + 0.3f : y - 0.3f, b1 = up ? y + T - h : y + h; int col = lv.number == 1 ? 0xB8A48C : lv.number == 5 ? 0xC8A0A8 : 0xB4C2E6;
                        Quad(bx - 1.1f, b0, bx + 1.1f, b1, -1.1f, 0, 1.1f, 1, (col >> 16 & 255) / 255f, (col >> 8 & 255) / 255f, (col & 255) / 255f, 1, 0.78f, 0, 0, 0, 3);
                    }
                else if (c == 'B') { float b = w.burn[ix]; if (b < 0.30f) Quad(x, y, x + T, y + T, 0, 0, T, T, 1, 1, 1, 1, b, 0, 0, 0, 4); }
                else if (c == 'C') { float v = w.crumb[ix]; if (v < 0.5f) Thing(2, x + 2 + (v > 0 ? S(t * 70 + tx) * 0.16f : 0), y + 2, -2.2f, -2.2f, 2.2f, 2.2f, Mix(th.rock, 0xE8D8C8, 0.45f), 1, v * 2, tx * 1.7f, 0, 0); }
                else if (c == 'T' && w.Wet(tx, ty) && lv.At(tx, ty - 1) != 'T' && (tx == tx0 || lv.At(tx - 1, ty) != 'T' || lv.At(tx - 1, ty - 1) == 'T')) DrainWater(tx, ty);
                else if ("OfGHIDliXgz".IndexOf(c) >= 0) Extra(c, tx, ty, ix);
                else if (c == '~' && lv.At(tx, ty - 1) != '~' && (tx == tx0 || lv.At(tx - 1, ty) != '~'))
                {
                    int n = 1, d = 1; while (tx + n < lv.W && lv.At(tx + n, ty) == '~') n++; while (ty + d < lv.H && lv.At(tx, ty + d) == '~') d++;
                    Quad(x, y, x + n * T, y + d * T, 0, 0, n * T, d * T, 1, 1, 1, 1, 0, 0, 0, 0, 5);
                }
                else if ((c == '|' || c == '<' || c == '>' || c == 'w' || c == 'u') && (tx == 0 || lv.At(tx - 1, ty) != c || tx == tx0) && (ty == 0 || lv.At(tx, ty - 1) != c || ty == ty0))
                {
                    int n = 1, d = 1, x0 = tx, y0 = ty; while (x0 > 0 && lv.At(x0 - 1, ty) == c) x0--; while (y0 > 0 && lv.At(tx, y0 - 1) == c) y0--;
                    while (lv.At(x0 + n, ty) == c) n++; while (lv.At(tx, y0 + d) == c) d++;
                    if (c == 'u' && !World.Breath(w.time) || c == 'w' && Math.Abs(World.Turn(w.time)) < 0.05f) continue; // the wind is holding its breath
                    if (tx == Math.Max(tx0, x0) && ty == Math.Max(ty0, y0)) Quad(x0 * T, y0 * T, (x0 + n) * T, (y0 + d) * T, 0, 0, n * T, d * T, 1, 1, 1, 1, c == '|' || c == 'u' ? 0 : c == '<' || c == 'w' && World.Turn(w.time) < 0 ? 1 : 2, 0, n * T, d * T, 6);
                }
            }
        foreach (Mover m in lv.movers) { float hw = m.w / 2f; Thing(1, m.X(w.time) + hw, m.Y(w.time) + 1.15f, -hw - 0.3f, -1.6f, hw + 0.3f, 1.6f, 0xE2B468, 1, hw, 1.15f, m.phase * 40 + 9, 0); }
        for (int i = 0; i < lv.shards.Count; i++) if ((w.shardMask >> i & 1) == 0) Thing(12, lv.shards[i].x * T + 2, lv.shards[i].y * T + 2 + S(t * 2.4f + i) * 0.9f, -6, -6, 6, 6, 0xFFFFFF, 1, i * 2.1f, 0, 0, 0);
        foreach (Drip d in lv.drips) { float y = d.Y(w.time); if (y >= 0) { float grow = d.Falling(w.time) ? 1 : ((w.time + d.phase) % d.period) * 2; Quad(d.x - grow, y - 2.4f * grow, d.x + grow, y + 0.8f * grow, -1, -2.4f, 1, 0.8f, 1, 1, 1, 1, 0, 0, 0, 0, 13); } }
        for (int i = 0; i < w.burn.Length; i++) if (w.burn[i] > 0 && w.burn[i] < 0.45f && (lv.brambles[i].x + lv.brambles[i].y) % 2 == 0) { float k = 1 - w.burn[i] / 0.45f; float x = lv.brambles[i].x * T + 2, y = lv.brambles[i].y * T + 4; if (x > cx0 - 6 && x < cx0 + viewW + 6 && y > cy0 - 6 && y < cy0 + VIEW + 12) Quad(x - 3.4f, y, x + 3.4f, y - 9, -1, 0, 1, 1, 1, 1, 1, 1, k, 1.6f, 0, 0, 9); }
        float gone = w.done ? Math.Max(0, 1 - w.doneT * 1.5f) : 1;
        for (int i = 0; i < w.chills.Length; i++) if (w.chills[i].gone <= 0 && gone > 0) { Halo(chillX[i], chillY[i], 8, 0x4878E0, 0.35f * gone); Thing(11, chillX[i], chillY[i], -3.4f, -3.2f, 3.4f, 3.4f, 0xFFFFFF, 1, Clamp((px - chillX[i]) * 0.1f, -1, 1), i * 2.3f, gone, 0); }
        ExtraThings(); FoundThings();
        Sparks();
        if (ghostOn && !w.done) Quad(ghostX + 1.5f - 5, ghostY + 2.5f - 5.5f, ghostX + 1.5f + 5, ghostY + 2.5f + 2.9f, -5, -5.5f, 5, 2.9f, 0, 0, 0, 0, 1, 0, ghostFace, 0, 31);
        if (w.guest != null && !w.guest.dead && !w.done) Hero(w.guest, px2, py2, 1, flame2, 0);
        if (!w.dead && !w.done) Hero(w, px, py, 0, flame, hat);
        FrontThings();
        if (lv.chase && !w.done && w.cold < cy0 + VIEW + 26) { float top = Math.Max(cy0, w.cold - 28); Quad(cx0, top, cx0 + viewW, cy0 + VIEW, 0, top - w.cold, viewW, cy0 + VIEW - w.cold, 1, 1, 1, 1, 0, 0, 0, 0, 18); }
    }

    // ---- the second update's pieces --------------------------------------------------------------------------

    float[] show = new float[0]; float showT; // how solid each changing tile looks, so that they fade instead of blinking
    float Fade(int i, bool there) { float want = there ? 1 : 0; if (show[i] < 0) show[i] = want; show[i] += (want - show[i]) * showT; return show[i]; }

    void Extra(char c, int tx, int ty, int ix)
    {
        float x = tx * T, y = ty * T; int at = ty * lv.W + tx;
        switch (c)
        {
            case 'X': if (w.gate[ix] <= 0) Quad(x, y, x + T, y + T, 0, 0, T, T, 1, 1, 1, 1, 0, 0, 0, 0, 37); return;
            case 'g': Quad(x, y, x + T, y + T, 0, 0, T, T, 1, 1, 1, 1, 0, 0, 0, 0, 38); return;
            case 'z': if (tx > (int)(cx0 / T) - 1 && tx > 0 && lv.At(tx - 1, ty) == 'z' || lv.At(tx, ty - 1) == 'z') return; { int n = 1, d = 1; while (lv.At(tx + n, ty) == 'z') n++; while (lv.At(tx, ty + d) == 'z') d++; Quad(x, y, x + n * T, y + d * T, 0, 0, n * T, d * T, 1, 1, 1, 1, 0, 0, 0, 0, 39); } return;
            case 'O':
                if (lv.At(tx - 1, ty) == 'O') return;
                { bool two = lv.At(tx + 1, ty) == 'O'; bool hit = (w.puff == at || w.puff == at + 1) && w.puffT < 0.5f; float q = hit ? (float)(Math.Exp(-w.puffT * 9) * Math.Cos(w.puffT * 34)) : 0; Thing(19, x + (two ? 4 : 2), y + T, -5.5f, -6.5f, 5.5f, 0.2f, 0xFFFFFF, 1, q, tx, 0, 0); }
                return;
            case 'f': { float b = w.fuse[ix]; Quad(x, y, x + T, y + T, 0, 0, T, T, 1, 1, 1, b > 0 ? b < 0.32f ? 1 : 2 : 0, SameFuse(lv.At(tx - 1, ty)) ? 1 : 0, SameFuse(lv.At(tx + 1, ty)) ? 1 : 0, SameFuse(lv.At(tx, ty - 1)) ? 1 : 0, SameFuse(lv.At(tx, ty + 1)) ? 1 : 0, 20); return; }
            case 'G': { float o = 1 - Fade(at, w.gate[ix] <= 0); if (o < 0.98f) Quad(x, y, x + T, y + T, 0, 0, T, T, 1, 1, 1, 1, o, 0, 0, 0, 21); return; }
            case 'H': { float blink = w.gate[ix] > 0 && w.gate[ix] < 1.2f ? 0.72f + 0.28f * S(t * 22) : 1; Quad(x, y, x + T, y + T, 0, 0, T, T, 1, 1, 1, 1, Fade(at, w.gate[ix] > 0), 0, blink, lv.arena != null ? 1 : 0, 22); return; }
            case 'D': case 'l': Quad(x, y, x + T, y + T, 0, 0, T, T, 1, 1, 1, 1, Fade(at, w.Solid(tx, ty)), c == 'D' ? 1 : 2, 1, 0, 22); return;
            case 'I': { float f = Fade(at, w.ice[ix] <= 0); if (w.ice[ix] > 3.2f) f = Math.Max(f, 0.25f + 0.2f * S(t * 14)); if (f > 0.02f) Quad(x, y, x + T, y + T, 0, 0, T, T, 1, 1, 1, 1, f, 0, 0, 0, 23); return; }
            case 'i': if (tx > (int)(cx0 / T) - 1 && lv.At(tx - 1, ty) == 'i') return; { int n = 1; while (lv.At(tx + n, ty) == 'i') n++; Quad(x, y - 0.2f, x + n * T, y + 2.4f, 0, -0.2f, n * T, 2.4f, 1, 1, 1, 1, 0, 0, 0, 0, 24); } return;
        }
    }

    // a pool that can drain may stand on steps, so its water is drawn column by column
    void DrainWater(int tx, int ty)
    {
        int n = 1; while (tx + n < lv.W && lv.At(tx + n, ty) == 'T' && lv.At(tx + n, ty - 1) != 'T') n++;
        for (int i = 0; i < n; )
        {
            int d = 1, m = 1; while (lv.At(tx + i, ty + d) == 'T') d++;
            while (i + m < n) { int e = 1; while (lv.At(tx + i + m, ty + e) == 'T') e++; if (e != d) break; m++; }
            Quad((tx + i) * T, ty * T, (tx + i + m) * T, (ty + d) * T, 0, 0, m * T, d * T, 1, 1, 1, 1, 0, 0, 0, 0, 5); i += m;
        }
    }

    void ExtraLamps()
    {
        int x0 = Math.Max(0, (int)(cx0 / T) - 4), x1 = Math.Min(lv.W - 1, (int)((cx0 + viewW) / T) + 4), y0 = Math.Max(0, (int)(cy0 / T) - 4), y1 = Math.Min(lv.H - 1, (int)((cy0 + VIEW) / T) + 4), n = 0;
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
            {
                char c = lv.m[y * lv.W + x];
                if (c == 'O' && lv.At(x - 1, y) != 'O') Lamp(x * T + 4, y * T, 16, 0.62f, 0.26f, 0.48f, false);
                if (c == 'f') { float f = w.fuse[lv.idx[y * lv.W + x]]; if (f > 0 && f < 0.25f && n++ < 8) Lamp(x * T + 2, y * T + 2, 24, 0.75f, 0.40f, 0.12f, false); }
            }
        for (int i = 0; i < lv.bells.Count; i++) Lamp(lv.bells[i].x * T + 2, lv.bells[i].y * T + 2, 17 + BellGlow(i) * 14, 0.45f, 0.32f, 0.13f, false);
        for (int i = 0; i < lv.stars.Count; i++) if ((w.starMask >> i & 1) != 0) Lamp(lv.stars[i].x * T + 2, lv.stars[i].y * T + 2, 34, 0.42f, 0.45f, 0.72f, false);
        if (lv.arena == null) return;
        for (int i = 0; i < lv.arena.braziers.Length; i++) if ((w.boss.lit >> i & 1) != 0) Lamp(lv.arena.braziers[i].x * T + 2, lv.arena.braziers[i].y * T - 2.6f, 42 * Flicker(i * 5), 0.95f, 0.62f, 0.33f, true);
        if (w.boss.awake && !w.boss.over) { if (w.boss.Open) Lamp(bossX, bossY, 40, 1.05f, 0.45f, 0.13f, false); else Lamp(bossX, bossY, 40, 0.24f, 0.40f, 0.80f, false); }
        if (w.boss.over && w.boss.overT < 3) Lamp(bossX, bossY, 60 - w.boss.overT * 15, 1.3f, 0.75f, 0.3f, false);
    }
    float BellGlow(int i)
    {
        Bell b = lv.bells[i]; float ring = Math.Max(0, w.bell[i] / 0.7f); if (b.order < 0) return Math.Max(ring, 0.12f);
        if (w.gate[lv.tuneGate] > 0 || w.tuneAt > b.order) return 0.75f; return Math.Max(ring, TuneGlow(w) == b.order ? 1 : 0.05f);
    }

    float bossX, bossY, followX, followY, crack, lookAt;
    void Glide(float dt)
    {
        showT = 1 - (float)Math.Exp(-dt * 14); float k = 1 - (float)Math.Exp(-dt * 60);
        if (Math.Abs(bossX - w.boss.x) + Math.Abs(bossY - w.boss.y) > 30) { bossX = w.boss.x; bossY = w.boss.y; } bossX += (w.boss.x - bossX) * k; bossY += (w.boss.y - bossY) * k;
        if (Math.Abs(followX - w.follow.x) + Math.Abs(followY - w.follow.y) > 20) { followX = w.follow.x; followY = w.follow.y; } followX += (w.follow.x - followX) * k * 0.4f; followY += (w.follow.y - followY) * k * 0.4f;
        crack += ((w.boss.Open ? 1 : 0) - crack) * showT; lookAt += (Clamp((px - w.boss.x) * 0.06f, -1, 1) - lookAt) * showT;
    }

    void ExtraThings()
    {
        for (int i = 0; i < lv.bells.Count; i++) { Bell b = lv.bells[i]; float r = Math.Max(0, w.bell[i]); Thing(25, b.x * T + 2, b.y * T + 1, -7, -12, 7, 8, 0xFFFFFF, 1, r > 0 ? S(r * 30) * 0.35f * r : S(t * 0.9f + i) * 0.02f, BellGlow(i), b.order + 1, b.order >= 0 && (w.tuneAt > b.order || w.gate[lv.tuneGate] > 0) ? 1 : 0); }
        for (int i = 0; i < lv.stars.Count; i++) Thing(30, lv.stars[i].x * T + 2, lv.stars[i].y * T + 2, -8, -8, 8, 8, 0xFFFFFF, 1, (w.starMask >> i & 1) != 0 ? 1 : 0, i * 1.9f, 0, 0);
        if (w.follow.on) Thing(26, followX, followY, -13, -13, 13, 13, 0xFFFFFF, 1, Clamp((px - followX) * 0.08f, -1, 1), w.follow.stun > 0 ? 1 : 0, 0, 0);
        Arena a = lv.arena; if (a == null) return; Boss s = w.boss; float over = s.over ? Math.Min(1, s.overT / 2.8f) : 0; if (over >= 1) return;
        bool warn = s.mode == Boss.WARN && !s.over; float bx = bossX + (warn && !Letters ? S(t * 90) * 0.45f : 0), by = bossY + over * over * 24;
        if (warn) Quad(bx - 9, by + 6, bx + 9, a.floor, -1, 0, 1, 1, 1, 1, 1, 0.55f, 0, 0, 0, 0, 28);
        Halo(bx, by, 22, s.over ? 0xFF9A40 : crack > 0.5f ? 0xFF7A30 : 0x3C68C8, 0.40f);
        Thing(27, bx, by, -15, -15, 15, 15, 0xFFFFFF, 1, crack, lookAt, s.mode == Boss.SLAM || warn ? 1 : s.phase * 0.3f, over);
        if (s.volleyT < 0 || s.over) return;
        for (int i = 0; i < World.ICICLES; i++)
        {
            float ix = w.IcicleX(i), iy = w.IcicleY(i); bool wait = iy < 0; if (!wait && iy > a.floor + 3) continue; if (wait) { iy = a.top + 5; ix += Letters ? 0 : S(t * 60 + i) * 0.22f; Quad(ix - 2.2f, a.top + 5, ix + 2.2f, a.floor, -1, 0, 1, 1, 1, 1, 1, 0.35f, 0, 0, 0, 0, 28); }
            Quad(ix - 1.9f, iy - 7.5f, ix + 1.9f, iy, -1.9f, 0, 1.9f, 1, 0.80f, 0.92f, 1.1f, 1, 1.35f, 0, 0, 0, 3);
        }
    }

    void Grass(float x, float ground, int tx, int ty)
    {
        for (int k = 0; k < 7; k++)
        {
            float h = H(tx * 7 + k, ty * 3 + 2); if (h < 0.25f) continue; float bx = x + (k + H(k, tx)) * T / 7f, len = (lv.number == 1 ? 1.7f : lv.number == 4 ? 0.8f : 1.15f) * (0.45f + h * 1.1f);
            float push = px + 1.5f - bx, near = Math.Abs(push) < 3.5f && Math.Abs(py + 5 - ground) < 3 && !w.done ? (push > 0 ? -1 : 1) * (1 - Math.Abs(push) / 3.5f) * 1.1f : 0; // grass leans away from your feet
            float bend = (Letters ? 0 : S(t * 1.6f + bx * 0.21f) * 0.32f + S(t * 2.7f + bx * 0.6f) * 0.1f) + near; Blade(bx, ground + 0.35f, len + 0.35f, bend, Mix(th.accent, th.rock, H(k, tx + 40) * 0.5f));
        }
    }
    // a leaning blade is a slanted quad, so it needs its own corners
    void Blade(float x, float y, float len, float bend, int rgb)
    {
        if (vn + 78 > vb.Length) Array.Resize(ref vb, vb.Length * 2);
        for (int i = 0; i < 12; i += 2)
        {
            float u = corner[i] * 2 - 1, v = corner[i + 1]; vb[vn++] = x + u * 0.45f + bend * v * len * 0.7f; vb[vn++] = y - v * len; vb[vn++] = u * 0.45f; vb[vn++] = v;
            vb[vn++] = (rgb >> 16 & 255) / 255f; vb[vn++] = (rgb >> 8 & 255) / 255f; vb[vn++] = (rgb & 255) / 255f; vb[vn++] = 1; vb[vn++] = 0.20f; vb[vn++] = 0; vb[vn++] = 0; vb[vn++] = 0; vb[vn++] = 14;
        }
    }

    void DrawBeaconHd()
    {
        float x = lv.beacon.x * T + 2, y = lv.beacon.y * T + T;
        if (lv.number == 5) { Thing(15, x, lv.beacon.y * T - 5, -37, -37, 37, 37, 0xFFFFFF, 1, w.done ? Math.Min(1, w.doneT * 1.2f) : 0, 0, 0, 0); return; }
        Thing(8, x, y, -8, -13.4f, 8, 0.2f, 0xFFFFFF, 1, w.done ? 1 : 0, 0, 0, 0);
        if (w.done) { float g = Math.Min(1, w.doneT * 1.6f); Quad(x - 9, y - 11.5f, x + 9, y - 11.5f - 24 * g, -1.1f, 0, 1.1f, 1, 1, 1, 1, 1, 1, 0.55f, 0, 0, 9); }
    }

    static int Tint(int flame, float t, int from, float k) { return flame == 0 ? from : Mul(Mix(Wardrobe.Mid(flame, t), Wardrobe.Tip(flame, t), 0.4f), k); }

    // ---- powers, friends and clothes ------------------------------------------------------------------------------

    static readonly int[] foundColour = { 0xFFB050, 0x70C8FF, 0xD0A060, 0xFF7050, 0xE8E0C0, 0xB0D8FF };
    void FoundThings()
    {
        foreach (Pt h in lv.hooks) { Halo(h.x * T + 2, h.y * T + 2, 9, 0xFFA850, 0.35f); Thing(34, h.x * T + 2, h.y * T + 2, -3.2f, -13, 3.2f, 3.2f, 0xFFFFFF, 1, 0, 0, 0, 0); }
        if (lv.keeper != null) Thing(35, lv.keeper.x * T + 2, lv.keeper.y * T + T, -5, -11, 7, 0.2f, 0xFFFFFF, 1, 0, 0, 0, 0);
        for (int i = 0; i < lv.gifts.Count; i++)
        {
            if (!GiftThere(w, i)) continue; int k = KindIndex(lv.gifts[i].kind); float x = lv.gifts[i].x * T + 2, y = lv.gifts[i].y * T - 2.5f + S(t * 2) * 0.7f;
            if (k == 5) // a little one, shivering
            {
                float shy = 1 - Math.Min(1, w.giftT / 1.6f); x += Letters ? 0 : S(t * 31) * 0.12f * shy; Halo(x, y + 2, 9, Mix(0xFFB060, 0x5080E0, shy), 0.4f); SmallGhost(x, y + 3.2f, px > x ? 1 : -1, 1);
                if (w.giftT > 0.03f) { Quad(x - 5.2f, y - 5.2f, x + 5.2f, y - 4.2f, -5.2f, -0.5f, 5.2f, 0.5f, 0.10f, 0.09f, 0.16f, 1, 5.2f, 0.5f, 0, 0, 1); float f = Math.Min(1, w.giftT / 1.6f); Halo(x - 5 + 10 * f, y - 4.7f, 2.2f, 0xFFC070, 1.2f); for (float s = 0; s < f; s += 0.06f) Halo(x - 5 + 10 * s, y - 4.7f, 0.9f, 0xFFB050, 1.2f); }
            }
            else if (k == 4) { Halo(x, y, 9, 0xD8C890, 0.4f); Thing(33, x, y, -4, -3, 4, 3, 0xFFFFFF, 1, 1, 0, 0, 0); }
            else { Halo(x, y, 11, foundColour[k], 0.35f); Thing(36, x, y, -7, -7, 7, 7, 0xFFFFFF, 1, k, 0, 0, 0); }
        }
        if (!w.gold) foreach (Pt g in lv.golds) Thing(12, g.x * T + 2, g.y * T + 1.5f + S(t * 2.2f) * 0.8f, -6, -6, 6, 6, 0xFFFFFF, 1, 1, 1, 0, 0);
        if (friendOn && !w.done) { Halo(friendX, friendY, 5, 0x5890E8, 0.3f); SmallGhost(friendX, friendY + 0.6f, friendFace, 1); }
        if (ringT < 0.45f) { float k = ringT / 0.45f; Quad(ringX - 36, ringY - 36, ringX + 36, ringY + 36, -36, -36, 36, 36, 1, 1, 1, 1, World.BURST_R * (float)Math.Sqrt(k), k, 0, 0, 43); }
        for (int ty = Math.Max(0, (int)(cy0 / T)); ty <= Math.Min(lv.H - 1, (int)((cy0 + VIEW) / T)); ty++) for (int tx = Math.Max(0, (int)(cx0 / T) - 1); tx <= Math.Min(lv.W - 1, (int)((cx0 + viewW) / T)); tx++)
            {
                if (lv.At(tx, ty) != '~') continue; float a = w.Frozen(tx, ty); if (a <= 0 || a >= World.FROST_HOLD) continue; float x = tx * T, y = ty * T, k = Math.Min(1, a * 9) * Clamp((World.FROST_HOLD - a) * 2.4f, 0.12f, 1); Quad(x, y - 0.1f, x + T, y + 2, 0, -0.1f, T, 2, 1, 1, 1, 1, k, 0, 0, 0, 40);
            }
    }
    void SmallGhost(float x, float y, int face, float a) { if (x + 3 < cx0 || x - 3 > cx0 + viewW) return; Quad(x - 1.9f, y - 1.8f, x + 1.9f, y + 1.9f, -3.4f, -3.2f, 3.4f, 3.4f, 1, 1, 1, 1, face, 7.7f, a, 0, 11); }

    // drawn over the players
    void FrontThings()
    {
        if (!w.done) { Around(w, px, py, flame); if (w.guest != null && !w.guest.dead) Around(w.guest, px2, py2, flame2); }
        if (mothOn && !w.done) { Halo(mothX, mothY, 5, 0xE8D8A0, 0.35f); Quad(mothX - 3f, mothY - 2.3f, mothX + 3f, mothY + 2.3f, -4, -3, 4, 3, 1, 1, 1, 1, 1, 0, 0, 0, 33); }
    }
    void Around(World o, float x, float y, int fl)
    {
        foreach (Ember e in o.embers) if (e.on) { Halo(e.x, e.y, 6, Tint(fl, t, 0xFF7A24, 1), 0.7f); Halo(e.x, e.y, 2.6f, 0xFFD890, 1.5f); Halo(e.x, e.y, 1.4f, 0xFFFFFF, 1.4f); Halo(e.x - e.vx * 0.02f, e.y - e.vy * 0.02f, 2, Tint(fl, t, 0xFF8030, 1), 0.9f); }
        if (o.dead) return; float cx = x + 1.5f, cy = y + 2.5f;
        if (o.shield) Quad(cx - 9.5f, cy - 9.5f, cx + 9.5f, cy + 9.5f, -9.5f, -9.5f, 9.5f, 9.5f, 1, 1, 1, 1, Clamp(1 - o.blockT * 4, 0, 1), 0, 0, 0, 41);
        if (o.roped) Line(cx, cy - 1.5f, o.ropeX, o.ropeY, 0.42f);
        if (o.charge > 0.1f) { float k = Math.Min(1, o.charge / World.CHARGE); Halo(cx, cy, 7 + 9 * k, Tint(fl, t, 0xFF8A30, 1), 0.25f + 0.55f * k); for (int i = 0; i < 9; i++) { float a = i * 0.698f + t * (3 + 5 * k), r = 11 - 6 * k; Halo(cx + (float)Math.Cos(a) * r, cy + (float)Math.Sin(a) * r, 1.3f, o.charged ? 0xFFFFFF : 0xFFC060, 1.3f * k); } }
    }
    void Line(float x0, float y0, float x1, float y1, float half)
    {
        float dx = x1 - x0, dy = y1 - y0, l = Math.Max(0.01f, (float)Math.Sqrt(dx * dx + dy * dy)), nx = -dy / l * half, ny = dx / l * half; if (vn + 78 > vb.Length) Array.Resize(ref vb, vb.Length * 2);
        for (int i = 0; i < 12; i += 2) { float u = corner[i] * 2 - 1, v = corner[i + 1]; vb[vn++] = x0 + dx * v + nx * u; vb[vn++] = y0 + dy * v + ny * u; vb[vn++] = u; vb[vn++] = v * l; for (int k = 0; k < 4; k++) vb[vn++] = 1; for (int k = 0; k < 4; k++) vb[vn++] = 0; vb[vn++] = 42; }
    }
    void FoundLamps()
    {
        foreach (Pt h in lv.hooks) Lamp(h.x * T + 2, h.y * T + 2, 34 * Flicker(h.x), 0.85f, 0.56f, 0.28f, true);
        if (lv.keeper != null) Lamp(lv.keeper.x * T + 5.5f, lv.keeper.y * T + 1, 26 * Flicker(4), 0.72f, 0.46f, 0.22f, false);
        for (int i = 0; i < lv.gifts.Count; i++) if (GiftThere(w, i)) Lamp(lv.gifts[i].x * T + 2, lv.gifts[i].y * T - 2, 24, 0.45f, 0.40f, 0.36f, false);
        if (!w.gold) foreach (Pt g in lv.golds) Lamp(g.x * T + 2, g.y * T + 2, 24, 0.75f, 0.55f, 0.20f, true);
        EmberLamps(w); World o = w.guest; if (o == null) return; EmberLamps(o); if (o.dead || w.done) return;
        float k = o.heat / 100, f = Math.Max(0, o.dashCd / 0.32f); int c = Wardrobe.Mid(flame2, t); Lamp(px2 + 1.5f, py2 + 2, (19 + 30 * k) * Flicker(6) + f * 16, 0.35f + (c >> 16 & 255) / 255f * (0.8f + f * 0.4f), 0.35f + (c >> 8 & 255) / 255f * (0.55f + f * 0.3f), 0.25f + (c & 255) / 255f * (0.4f + f * 0.2f), true);
    }
    void EmberLamps(World o) { foreach (Ember e in o.embers) if (e.on) Lamp(e.x, e.y, 24, 0.95f, 0.50f, 0.18f, true); if (o.charge > 0.1f && !o.dead) Lamp(o.CX, o.CY, 20 + 26 * Math.Min(1, o.charge / World.CHARGE), 0.5f, 0.28f, 0.10f, true); if (o.shield) Lamp(o.CX, o.CY, 22, 0.15f, 0.30f, 0.50f, false); }

    readonly float[] feetOf = new float[2], feetTime = new float[2], leanOf = new float[2];
    void Hero(World w, float px, float py, int who, int flame, int hat)
    {
        if (w.invuln > 0 && w.heat < 99 && (int)(t * 14) % 2 == 0) return;
        float dt = Clamp(t - feetTime[who], 0, 0.05f); feetTime[who] = t; feetOf[who] += Math.Abs(w.vx) * dt * 0.42f; leanOf[who] += (Clamp(-w.vx / 40f, -1.6f, 1.6f) - leanOf[who]) * Math.Min(1, dt * 12); float feet = feetOf[who], lean = leanOf[who];
        float h = w.heat / 100, x = px + 1.5f, y = py + 2.5f; bool dash = w.dashT > 0, blink = (int)(t * 8) % 31 == 0;
        if (w.dim) h *= 0.25f;
        Halo(x, y, 9 + 4 * h, Tint(flame, t, Mix(0x902818, 0xFF7A24, h), 0.5f + 0.5f * h), dash ? 0.75f : w.dim ? 0.15f : 0.42f);
        float sx = dash ? 1 + 0.35f * Math.Abs(w.dashX) - 0.15f * Math.Abs(w.dashY) : 1 - Clamp(Math.Abs(w.vy) - 20, 0, 70) * 0.0022f, sy = dash ? 1 + 0.35f * Math.Abs(w.dashY) - 0.15f * Math.Abs(w.dashX) : 1 + Clamp(Math.Abs(w.vy) - 20, 0, 70) * 0.0022f;
        if (x + 6 < cx0 || x - 6 > cx0 + viewW) return;
        Quad(x - 5 * sx, y + 2.9f - 8.4f * sy, x + 5 * sx, y + 2.9f, -5, -5.5f, 5, 2.9f, blink ? 1 : 0, w.ground ? 0 : 1, flame / 8f, w.ground && Math.Abs(w.vx) > 4 ? feet : 0, h, lean, w.face, dash ? 0.7f : 0, 10);
        if (hat > 0) { float hx = x + lean * 0.35f, hy = y + 2.9f - 8.4f * sy + 5.5f * sy - 1.05f * sy; Quad(hx - 3, hy - 4.2f, hx + 3, hy + 0.6f, -3, -4.2f, 3, 0.6f, 1, 1, 1, 1, hat, lean, 0, 0, 32); }
    }

    void Sparks()
    {
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].life <= 0) continue; float k = parts[i].life / parts[i].max;
            Halo(parts[i].x, parts[i].y, 0.55f + 0.75f * k, parts[i].col, Math.Min(1.6f, k * 2.2f));
        }
    }

    void BackdropThings()
    {
        float x = viewW * 0.5f + S(t * 0.33f) * viewW * 0.36f, y = VIEW * 0.70f + S(t * 0.71f) * VIEW * 0.09f; float big = 1; if (pose) { x = viewW * 0.86f; y = VIEW * 0.55f + S(t * 1.4f) * 1.2f; big = 2.6f; }
        if (sunrise <= 0)
        {
            Lamp(x, y, 48 * Flicker(2), 1.25f, 0.80f, 0.40f, false); Halo(x, y, 15 * big, Tint(flame, t, 0xFF7A24, 1), 0.42f); float v = (float)Math.Cos(t * 0.33f);
            if (pose) v = 0.25f; Quad(x - 5 * big, y - 5.5f * big, x + 5 * big, y + 2.9f * big, -5, -5.5f, 5, 2.9f, (int)(t * 8) % 31 == 0 ? 1 : 0, 1, flame / 8f, 0, 1, -v * 0.9f, v > 0 ? 1 : -1, 0, 10);
            if (hat > 0) Quad(x - (3 + v * 0.3f) * big, y - 5.2f * big, x + (3 - v * 0.3f) * big, y - 0.4f * big, -3, -4.2f, 3, 0.6f, 1, 1, 1, 1, hat, -v * 0.9f, 0, 0, 32);
        }
        Sparks();
    }

    // ---- lettering --------------------------------------------------------------------------------------------

    struct Glyph { public float u0, v0, u1, v1, w, h, adv; }
    sealed class Face { public Glyph[] g = new Glyph[95]; public float height, top; }
    readonly Face[] fonts = new Face[4]; const float cap = 150; // the title face is drawn with capitals 150 pixels high
    float[] ub = new float[13 * 6 * 2000]; int un;
    int CellH { get { return CellW * 2; } }

    static Font Pick(string[] names, float px, FontStyle st)
    {
        foreach (string n in names) { Font f = new Font(n, px, st, GraphicsUnit.Pixel); if (f.Name == n) return f; f.Dispose(); }
        return new Font(FontFamily.GenericSansSerif, px, st, GraphicsUnit.Pixel);
    }

    void BuildFonts()
    {
        const int S = 2048; StringFormat sf = new StringFormat(StringFormat.GenericTypographic); sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
        float k = Math.Min(PH, 1600);
        using (Bitmap bm = new Bitmap(S, S, PixelFormat.Format32bppArgb)) using (Graphics gr = Graphics.FromImage(bm))
        {
            gr.Clear(Color.Black); gr.TextRenderingHint = TextRenderingHint.AntiAlias; float x = 4, y = 4;
            for (int f = 0; f < 4; f++)
            {
                Font font = f == TITLE ? Pick(new string[] { "Georgia", "Times New Roman" }, 216, FontStyle.Regular) : f == STORY ? Pick(new string[] { "Georgia", "Times New Roman" }, k * 0.0285f, FontStyle.Italic)
                    : f == UI ? Pick(new string[] { "Segoe UI Semibold", "Segoe UI" }, k * 0.0245f, FontStyle.Regular) : Pick(new string[] { "Segoe UI" }, k * 0.0200f, FontStyle.Regular);
                Face a = new Face(); fonts[f] = a; a.height = font.GetHeight(gr); a.top = 0; float pad = f == TITLE ? 6 : 3, over = font.Size * 0.22f;
                for (int c = 0; c < 95; c++)
                {
                    if (f == TITLE && !(c + 32 >= 'A' && c + 32 <= 'Z')) { a.g[c].adv = 62; continue; }
                    string s = ((char)(c + 32)).ToString(); float adv = gr.MeasureString(s, font, 9999, sf).Width, gw = adv + over * 2, gh = a.height;
                    if (x + gw + pad * 2 > S) { x = 4; y += gh + pad * 2; }
                    gr.DrawString(s, font, Brushes.White, x + over, y, sf); Glyph g; g.u0 = x / S; g.v0 = y / S; g.u1 = (x + gw) / S; g.v1 = (y + gh) / S; g.w = gw; g.h = gh; g.adv = adv; a.g[c] = g; x += gw + pad * 2;
                }
                if (f == TITLE) a.top = font.FontFamily.GetCellAscent(font.Style) * font.Size / font.FontFamily.GetEmHeight(font.Style) - cap; // where the capitals start
                x = 4; y += a.height + pad * 2; font.Dispose();
            }
            if (y > S - 2) throw new Exception("Lettering does not fit.");
            GL.Delete(ref fontTex); fontTex = Alpha(bm, GL.MIPLINEAR, GL.LINEAR);
        }
        BuildGlyphs();
    }

    static int Alpha(Bitmap bm, int min, int mag)
    {
        int W = bm.Width, H = bm.Height; byte[] a = new byte[W * H]; int[] row = new int[W]; BitmapData d = bm.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        for (int y = 0; y < H; y++) { System.Runtime.InteropServices.Marshal.Copy((IntPtr)(d.Scan0.ToInt64() + y * (long)d.Stride), row, 0, W); for (int x = 0; x < W; x++) a[y * W + x] = (byte)(row[x] >> 8); }
        bm.UnlockBits(d); return GL.Texture(0x8229, W, H, GL.RED, GL.UBYTE, a, min, mag, GL.CLAMP);
    }

    void BuildGlyphs()
    {
        glyphFor = CellW; int n = Glyphs.Length;
        using (Bitmap bm = new Bitmap(n * CellW, CellH, PixelFormat.Format32bppArgb)) using (Graphics gr = Graphics.FromImage(bm))
        {
            gr.Clear(Color.Black); gr.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; StringFormat sf = StringFormat.GenericTypographic;
            using (Font f = Pick(new string[] { "Consolas", "Courier New" }, CellW * 1.82f, FontStyle.Bold))
                for (int i = 0; i < n; i++)
                {
                    string s = Glyphs[i].ToString(); float gw = gr.MeasureString(s, f, 999, sf).Width; gr.SetClip(new Rectangle(i * CellW, 0, CellW, CellH));
                    gr.DrawString(s, f, Brushes.White, i * CellW + (CellW - gw) / 2, (CellH - f.GetHeight(gr)) / 2, sf);
                }
            GL.Delete(ref glyphTex); glyphTex = Alpha(bm, GL.NEAREST, GL.NEAREST);
        }
    }
    public void SymbolSize(int step) { CellW = Math.Max(4, Math.Min(14, CellW + step)); if (glyphFor != CellW) BuildGlyphs(); }

    void UiQuad(float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, int top, int bottom, float a, float p0, float p1, float p2, int kind)
    {
        if (un + 78 > ub.Length) Array.Resize(ref ub, ub.Length * 2);
        for (int i = 0; i < 12; i += 2)
        {
            float cx = corner[i], cy = corner[i + 1]; int c = cy < 0.5f ? top : bottom;
            ub[un++] = x0 + (x1 - x0) * cx; ub[un++] = y0 + (y1 - y0) * cy; ub[un++] = u0 + (u1 - u0) * cx; ub[un++] = v0 + (v1 - v0) * cy;
            ub[un++] = (c >> 16 & 255) / 255f; ub[un++] = (c >> 8 & 255) / 255f; ub[un++] = (c & 255) / 255f; ub[un++] = a; ub[un++] = p0; ub[un++] = p1; ub[un++] = p2; ub[un++] = 0; ub[un++] = kind;
        }
    }
    public void Panel(float x, float y, float pw, float ph, float r, int top, int bottom, float a) { UiQuad(x - 1, y - 1, x + pw + 1, y + ph + 1, -pw / 2 - 1, -ph / 2 - 1, pw / 2 + 1, ph / 2 + 1, top, bottom, a, pw / 2, ph / 2, Math.Min(r, Math.Min(pw, ph) / 2), 1); }
    public void Glow(float x, float y, float rx, float ry, int c, float a) { UiQuad(x - rx, y - ry, x + rx, y + ry, -rx, -ry, rx, ry, c, c, a, rx, ry, 0, 2); }
    public void Gem(float x, float y, float s, int c, bool full) { UiQuad(x - s, y - s * 1.3f, x + s, y + s * 1.3f, -s, -s * 1.3f, s, s * 1.3f, c, c, full ? 1 : 0.6f, s * 0.8f, s * 1.1f, full ? 1 : 0, 3); }

    public float Width(int font, string s, float k) { float n = 0; foreach (char c in s) n += fonts[font].g[c >= 32 && c < 127 ? c - 32 : 31].adv; return n * k; }
    public float Line(int font) { return fonts[font].height; }
    // align: 0 starts at x, 1 is centred on x, 2 ends at x. Only the first `shown` letters are drawn, but the line keeps its place.
    public void Write(int font, float x, float y, string s, int shown, int align, int top, int bottom, float a, float k)
    {
        if (fonts[font] == null) return; float n = Width(font, s, k), over = 0; x -= align == 1 ? n / 2 : align == 2 ? n : 0; float sh = Math.Max(1, PH / 700f * Math.Max(1, k * (font == TITLE ? 3 : 1)));
        for (int pass = 0; pass < 2; pass++)
        {
            float cx = x;
            for (int i = 0; i < Math.Min(shown, s.Length); i++)
            {
                char c = s[i]; Glyph g = fonts[font].g[c >= 32 && c < 127 ? c - 32 : 31]; over = (g.w - g.adv) / 2;
                if (g.w > 0) { float gx = cx - over * k + (pass == 0 ? sh : 0), gy = y + (pass == 0 ? sh : 0); if (font != TITLE) { gx = (float)Math.Round(gx); gy = (float)Math.Round(gy); } UiQuad(gx, gy, gx + g.w * k, gy + g.h * k, g.u0, g.v0, g.u1, g.v1, pass == 0 ? 0x05040C : top, pass == 0 ? 0x05040C : bottom, pass == 0 ? a * 0.75f : a, 0, 0, 0, 0); }
                cx += g.adv * k;
            }
        }
    }
}
