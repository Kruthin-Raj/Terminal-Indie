// Builds each frame as a small RGB image (two pixels per character cell), with real lights and shadows.
// This half holds the level picture, the scenery, the particles and the lighting. Sprites.cs draws the rest.
using System;
using System.Collections.Generic;

public sealed class Theme
{
    public int skyTop, skyBot, far, near, rock, deep, accent; // colours as they look in daylight
    public float ar, ag, ab;                                   // the little light that the dark has
    public int scenery;
}

public static class Themes
{
    static int C(int r, int g, int b) { return r << 16 | g << 8 | b; }
    static Theme Make(int st, int sb, int far, int near, int rock, int deep, int acc, float r, float g, float b, int sc)
    {
        Theme t = new Theme();
        t.skyTop = st; t.skyBot = sb; t.far = far; t.near = near; t.rock = rock; t.deep = deep; t.accent = acc; t.ar = r; t.ag = g; t.ab = b; t.scenery = sc;
        return t;
    }
    public static readonly Theme[] All = {
        Make(C(96,110,176), C(214,168,170), C(128,118,176), C(92,88,146), C(148,126,150), C(62,50,84), C(120,214,188), .20f,.23f,.40f, 0),
        Make(C(142,196,150), C(236,222,150), C(128,170,104), C(84,122,72), C(148,106,74), C(66,44,40), C(150,214,84), .20f,.27f,.26f, 1),
        Make(C(104,184,204), C(226,226,196), C(112,166,180), C(72,122,144), C(136,152,160), C(48,66,84), C(98,214,200), .16f,.27f,.36f, 2),
        Make(C(112,150,236), C(250,190,190), C(170,160,226), C(122,116,190), C(166,140,168), C(78,62,100), C(244,206,240), .24f,.22f,.42f, 3),
        Make(C(142,128,206), C(246,188,206), C(144,126,190), C(104,90,154), C(132,140,184), C(54,54,96), C(222,240,255), .20f,.25f,.44f, 4),
        Make(C(74,84,160), C(255,176,104), C(150,112,150), C(104,78,120), C(156,118,122), C(66,42,64), C(255,196,122), .24f,.20f,.36f, 5),
        Make(C(98,132,226), C(255,186,160), C(158,146,214), C(104,100,172), C(166,140,168), C(78,62,100), C(244,206,240), .24f,.22f,.42f, 6), // title and ending
        Make(C(64,62,140), C(176,122,190), C(96,86,156), C(64,58,118), C(120,108,160), C(50,42,84), C(170,160,240), .30f,.28f,.52f, 6), // where the Dark lives
    };
}

public struct Particle { public float x, y, vx, vy, life, max, grav, drag; public int col; }

public partial class Renderer
{
    const int T = Level.T;
    const int BW = 256, BH = 160;       // size of the wrap-around scenery layers
    const int STAR = 0x7FFFFFFF;

    public int VW, VH;
    public int[] pix;                    // the finished picture
    public char[] sym;                   // the symbol each pixel would like to be drawn with
    char pen = '#'; char[] mapSym;
    int[] alb; byte[] kind;              // colour before lighting; 0 = background, 1 = rock, 2 = object
    float[] lr, lg, lb;
    public float camX, camY, shake;
    public float dawn, dawnX, dawnY;     // radius and centre of the spreading daylight
    public Particle[] parts = new Particle[900];
    public bool Framed;                  // hold the picture exactly where it is asked to be
    public bool Symbols;                 // the symbol look, which must hold still
    int nextPart, ox, oy, bgTheme = -1;
    Random rnd = new Random(7);
    float[] depth = new float[256];

    protected Level lv; protected Theme th; protected int MW, MH; int[] map; byte[] mapKind; int[] bg;

    static readonly byte[] angTab = new byte[129 * 129];
    static readonly float[] cosT = new float[256], sinT = new float[256];
    static Renderer()
    {
        for (int y = -64; y <= 64; y++) for (int x = -64; x <= 64; x++)
                angTab[(y + 64) * 129 + x + 64] = (byte)((int)Math.Round(Math.Atan2(y, x) / (2 * Math.PI) * 256) & 255);
        for (int i = 0; i < 256; i++) { cosT[i] = (float)Math.Cos(i * Math.PI / 128); sinT[i] = (float)Math.Sin(i * Math.PI / 128); }
    }

    // ---- colour and noise ------------------------------------------------------------------------

    public static int Rgb(float r, float g, float b)
    {
        int R = r < 0 ? 0 : r > 255 ? 255 : (int)r, G = g < 0 ? 0 : g > 255 ? 255 : (int)g, B = b < 0 ? 0 : b > 255 ? 255 : (int)b;
        return R << 16 | G << 8 | B;
    }
    public static int Mix(int a, int b, float t)
    {
        if (t <= 0) return a;
        if (t >= 1) return b;
        float u = 1 - t;
        return Rgb((a >> 16 & 255) * u + (b >> 16 & 255) * t, (a >> 8 & 255) * u + (b >> 8 & 255) * t, (a & 255) * u + (b & 255) * t);
    }
    public static int Mul(int a, float k) { return Rgb((a >> 16 & 255) * k, (a >> 8 & 255) * k, (a & 255) * k); }
    public static int Add(int a, int b, float k) { return Rgb((a >> 16 & 255) + (b >> 16 & 255) * k, (a >> 8 & 255) + (b >> 8 & 255) * k, (a & 255) + (b & 255) * k); }
    public static float Clamp(float v, float a, float b) { return b < a ? (a + b) / 2 : v < a ? a : v > b ? b : v; }

    static uint Hash(int a, int b)
    {
        uint h = unchecked((uint)a * 0x9E3779B1u ^ (uint)b * 0x85EBCA77u);
        h ^= h >> 15; h = unchecked(h * 0x2C1B3C6Du); h ^= h >> 12; h = unchecked(h * 0x297A2D39u);
        return h ^ h >> 15;
    }
    static float H01(int a, int b) { return (Hash(a, b) & 0xFFFF) / 65535f; }
    static float Noise(float x, float y, int seed)
    {
        int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y); float fx = x - xi, fy = y - yi;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); xi += seed * 131;
        float a = H01(xi, yi), b = H01(xi + 1, yi), c = H01(xi, yi + 1), d = H01(xi + 1, yi + 1);
        return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
    }

    public void Resize(int w, int h)
    {
        if (w == VW && h == VH) return;
        VW = w; VH = h; pix = new int[w * h]; alb = new int[w * h]; kind = new byte[w * h]; sym = new char[w * h];
        lr = new float[w * h]; lg = new float[w * h]; lb = new float[w * h];
    }

    // ---- building a level's picture --------------------------------------------------------------

    public virtual void Load(Level level, Theme theme)
    {
        lv = level; th = theme; MW = lv.W * T; MH = lv.H * T;
        map = new int[MW * MH]; mapKind = new byte[MW * MH]; mapSym = new char[MW * MH];
        dawn = 0; shake = 0; Array.Clear(parts, 0, parts.Length);
        int seed = lv.number * 17 + 3;
        PaintRock(seed);
        PaintDetails(seed);
        BuildScenery(seed); bgTheme = -1;
    }

    void PaintRock(int seed)
    {
        // distance from each rock pixel to open air, so rock fades into shadow as it gets deeper
        byte[] dist = new byte[MW * MH];
        for (int y = 0; y < MH; y++) for (int x = 0; x < MW; x++) dist[y * MW + x] = lv.Rock(x / T, y / T) ? (byte)60 : (byte)0;
        for (int y = 0; y < MH; y++) for (int x = 0; x < MW; x++)
            {
                int i = y * MW + x, d = dist[i];
                if (x > 0) d = Math.Min(d, dist[i - 1] + 1);
                if (y > 0) d = Math.Min(d, dist[i - MW] + 1);
                dist[i] = (byte)d;
            }
        for (int y = MH - 1; y >= 0; y--) for (int x = MW - 1; x >= 0; x--)
            {
                int i = y * MW + x, d = dist[i];
                if (x < MW - 1) d = Math.Min(d, dist[i + 1] + 1);
                if (y < MH - 1) d = Math.Min(d, dist[i + MW] + 1);
                dist[i] = (byte)d;
            }
        for (int y = 0; y < MH; y++) for (int x = 0; x < MW; x++)
            {
                int i = y * MW + x, d = dist[i];
                if (d == 0) continue;
                float n = Noise(x * 0.16f, y * 0.3f, seed) * 0.6f + H01(x, y + seed * 999) * 0.4f;
                int c = Mul(Mix(th.rock, th.deep, Math.Min(1, (d - 1) / 9f)), 0.80f + n * 0.40f);
                int row = y / 6, off = (int)(H01(row, seed) * 11);
                if (y % 6 == 0 || (x + off) % 11 == 0) c = Mul(c, 0.84f); // faint seams, like stacked stone
                if (d > 12) c = Mul(c, Math.Max(0.35f, 1 - (d - 12) / 26f));
                bool top = y > 0 && dist[i - MW] == 0, top2 = y > 1 && dist[i - 2 * MW] == 0;
                if (top) c = Mix(th.accent, th.rock, H01(x, y) * 0.35f);
                else if (top2 && H01(x, y * 3) < 0.55f) c = Mix(th.accent, th.rock, 0.5f);
                map[i] = c; mapKind[i] = 1; mapSym[i] = RockSymbol(x, y, d, top);
            }
    }

    // Heavy symbols at the surface, lighter ones deeper in, so rock looks solid without any gaps.
    static char RockSymbol(int x, int y, int d, bool top)
    {
        uint h = Hash(x, y / 2 + 500);
        if (top) return '#';
        if (d <= 3) return "####%#"[(int)(h % 6)];
        if (d <= 8) return "%%%%#%"[(int)(h % 6)];
        if (d <= 14) return "====+="[(int)(h % 6)];
        return "----=-"[(int)(h % 6)];
    }
    static char SceneSymbol(int x, int y, bool near)
    {
        uint h = Hash(x, y / 2 + (near ? 900 : 1300));
        return near ? "===+===="[(int)(h % 8)] : ";;;:;;;;"[(int)(h % 8)];
    }

    // grass, hanging roots, spikes and thin platforms
    void PaintDetails(int seed)
    {
        for (int ty = 0; ty < lv.H; ty++) for (int tx = 0; tx < lv.W; tx++)
            {
                char c = lv.At(tx, ty); int px = tx * T, py = ty * T;
                if (c == 'i') { pen = '_'; for (int x = 0; x < T; x++) { Put(px + x, py, 0xE8FAFF); Put(px + x, py + 1, Mix(0xA8D8F4, th.rock, 0.25f)); } } // ice on top of rock
                if (lv.Rock(tx, ty)) continue;
                if (c == '.' && lv.At(tx, ty + 1) == '#' && !lv.calm)
                    for (int x = 0; x < T; x++)
                    {
                        float h = H01(px + x, ty + seed * 7); pen = h < 0.13f ? '|' : h < 0.28f ? '"' : ',';
                        if (h < 0.42f) Put(px + x, py + 3, Mix(th.accent, th.rock, h));
                        if (h < 0.13f) Put(px + x, py + 2, th.accent);
                    }
                if (c == '.' && lv.At(tx, ty - 1) == '#')
                    for (int x = 0; x < T; x++)
                    {
                        float h = H01(px + x, ty + seed * 13); int len = h < 0.10f ? 3 + (int)(h * 40) : h < 0.28f ? 1 : 0;
                        if (lv.number == 1 && h < 0.10f) len += 4;
                        pen = len > 1 ? '|' : '\'';
                        for (int y = 0; y < len; y++) Put(px + x, py + y, Mix(th.rock, lv.number == 4 ? th.accent : th.deep, y / 7f));
                    }
                pen = c;
                if (c == '^' || c == 'v')
                    for (int y = 0; y < T; y++) for (int x = 0; x < T; x++)
                        {
                            int up = c == '^' ? T - 1 - y : y; // 0 at the base of the spike
                            bool on = up == 0 || up == 1 && (x == 1 || x == 2) || up == 2 && x == 1 || up == 3 && x == 1 && (tx & 1) == 0;
                            if (on) Put(px + x, py + y, Mix(0xAEB6D8, 0xFFFFFF, up / 3f));
                        }
                if (c == '=')
                    for (int x = 0; x < T; x++)
                    {
                        Put(px + x, py, Mix(th.accent, th.rock, 0.25f)); Put(px + x, py + 1, Mul(th.rock, 0.75f));
                        if (x == 0 && lv.At(tx - 1, ty) != '=' || x == 3 && lv.At(tx + 1, ty) != '=') Put(px + x, py + 2, Mul(th.rock, 0.6f));
                    }
            }
    }

    void Put(int x, int y, int c) { if (x < 0 || y < 0 || x >= MW || y >= MH) return; map[y * MW + x] = c; mapKind[y * MW + x] = 2; mapSym[y * MW + x] = pen; }

    // Two parallax layers that wrap sideways: far ones first, then near ones. -1 means see-through.
    void BuildScenery(int seed)
    {
        bg = new int[BW * BH * 2];
        for (int layer = 0; layer < 2; layer++)
        {
            int baseCol = layer == 0 ? th.far : th.near, s = seed + layer * 5;
            for (int x = 0; x < BW; x++)
            {
                double a = x * 2 * Math.PI / BW;
                double wav = Math.Sin(a * 3 + s) * 0.5 + Math.Sin(a * 7 + s * 2.1) * 0.3 + Math.Sin(a * 13 + s * 3.3) * 0.2;
                double up1 = Math.Pow(Math.Abs(Math.Sin(a * (layer == 0 ? 5 : 4) + s)), 9) + 0.6 * Math.Pow(Math.Abs(Math.Sin(a * (layer == 0 ? 8.5 : 6.5) + s * 1.7)), 14);
                double dn1 = Math.Pow(Math.Abs(Math.Sin(a * (layer == 0 ? 4.5 : 5.5) + s * 2.9)), 10) + 0.5 * Math.Pow(Math.Abs(Math.Sin(a * 9 + s * 0.7)), 12);
                for (int y = 0; y < BH; y++)
                {
                    int i = layer * BW * BH + y * BW + x;
                    bg[i] = Shape(x, y, layer, s, a, wav, up1, dn1)
                        ? Mul(baseCol, 0.86f + 0.22f * H01(x / 2, y / 2 + s) + (BH - y) / (float)BH * 0.12f) : -1;
                }
            }
        }
    }

    bool Shape(int x, int y, int layer, int s, double a, double wav, double spk, double spk2)
    {
        double up = BH - y; bool far = layer == 0;
        switch (th.scenery)
        {
            case 0: // stalagmites and stalactites
                return up < 26 + wav * 10 + spk * (far ? 60 : 46) || y < 20 + wav * 8 + spk2 * (far ? 48 : 38);
            case 1: // giant roots
                {
                    if (up < 18 + wav * 8 || y < 26 + wav * 12 + Math.Abs(Math.Sin(a * 16)) * 8) return true;
                    int n = far ? 9 : 6; double sway = Math.Sin(y * 0.05 + s) * 4 + Math.Sin(y * 0.021) * 5;
                    for (int k = 0; k < n; k++)
                    {
                        double c = (k + H01(k, s) * 0.7) * BW / n + sway * (k % 2 == 0 ? 1 : -1), w = (far ? 2.5 : 4) + H01(k, s + 9) * 3 + Math.Max(0, 40 - up) * 0.12;
                        double dx = Math.Abs(x - c);
                        if (Math.Min(dx, BW - dx) < w) return true;
                    }
                    return false;
                }
            case 2: // drowned arches
                {
                    if (up < 16 + wav * 4) return true;
                    int p = far ? 32 : 64; double u = x % p - p / 2.0, r = p * 0.36, top = far ? 58 : 44, v = y - top - r;
                    bool hole = Math.Abs(u) < r && v > 0 || u * u + v * v < r * r;
                    return !hole && y > top - 12 - (Math.Abs(u) > p * 0.42 ? 8 : 0) && (H01(x / p, s) > 0.22 || y > top + 40 + wav * 14);
                }
            case 3: // mountains
                return up < 40 + (far ? 34 : 6) + wav * 34 + spk * 26;
            case 4: // a palace of ice spires with lit-window gaps
                {
                    if (up < 30 + wav * 8) return true;
                    int p = far ? 32 : 64; double u = Math.Abs(x % p - p / 2.0), h = 60 + H01(x / p, s) * 60 - layer * 24;
                    if (!(up < h - u * (far ? 5.5 : 3.6) && u < p * 0.36)) return false;
                    return !(u < 1.5 && up < h - 16 && (int)up % 14 < 5);
                }
            case 6: // rolling hills under a wide sky
                return up < (far ? 29 + wav * 12 + spk * 5 : 15 + wav * 9);
            default: // broken peaks
                return up < 22 + wav * 16 + spk * 34 + (far ? 14 : 0);
        }
    }

    // ---- particles -------------------------------------------------------------------------------

    public void Spawn(float x, float y, float vx, float vy, float life, int col, float grav, float drag)
    {
        Particle p; p.x = x; p.y = y; p.vx = vx; p.vy = vy; p.life = p.max = life; p.col = col; p.grav = grav; p.drag = drag;
        parts[nextPart] = p; nextPart = (nextPart + 1) % parts.Length;
    }
    public float Rnd(float a, float b) { return a + (float)rnd.NextDouble() * (b - a); }
    public void Burst(float x, float y, int n, float speed, float life, int c1, int c2, float grav)
    {
        for (int i = 0; i < n; i++)
        {
            float a = Rnd(0, 6.283f), s = speed * Rnd(0.25f, 1);
            Spawn(x, y, (float)Math.Cos(a) * s, (float)Math.Sin(a) * s, life * Rnd(0.5f, 1), Mix(c1, c2, Rnd(0, 1)), grav, 1.6f);
        }
    }
    public void UpdateParts(float dt)
    {
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].life <= 0) continue;
            float k = Math.Max(0, 1 - parts[i].drag * dt);
            parts[i].life -= dt;
            parts[i].vx *= k; parts[i].vy = parts[i].vy * k + parts[i].grav * dt;
            parts[i].x += parts[i].vx * dt; parts[i].y += parts[i].vy * dt;
        }
    }

    // ---- light -----------------------------------------------------------------------------------

    // Rays are walked outwards once per angle, then every pixel just looks up how far its ray got.
    void Light(World w, float x, float y, float radius, float r, float g, float b, bool shadows)
    {
        if (radius < 2) return;
        if (radius > 62) radius = 62;
        float sx = x - ox, sy = y - oy;
        if (sx < -radius || sy < -radius || sx > VW + radius || sy > VH + radius) return;
        if (shadows)
            for (int a = 0; a < 256; a++)
            {
                float d = 0;
                while (d < radius)
                {
                    d += 1;
                    if (w.Solid((int)Math.Floor((x + cosT[a] * d) / T), (int)Math.Floor((y + sinT[a] * d) / T))) break;
                }
                depth[a] = d;
            }
        int x0 = Math.Max(0, (int)(sx - radius)), x1 = Math.Min(VW - 1, (int)(sx + radius));
        int y0 = Math.Max(0, (int)(sy - radius)), y1 = Math.Min(VH - 1, (int)(sy + radius));
        float ir = 1 / radius, r2 = radius * radius; int cx = (int)Math.Floor(sx), cy = (int)Math.Floor(sy);
        for (int py = y0; py <= y1; py++)
            for (int px = x0; px <= x1; px++)
            {
                float dx = px + 0.5f - sx, dy = py + 0.5f - sy, d2 = dx * dx + dy * dy;
                if (d2 >= r2) continue;
                float d = (float)Math.Sqrt(d2), f = 1 - d * ir;
                f = f * f * (1.4f - 0.4f * f) * 1.25f;
                if (shadows)
                {
                    int ax = Math.Max(-64, Math.Min(64, px - cx)), ay = Math.Max(-64, Math.Min(64, py - cy));
                    float over = d - depth[angTab[(ay + 64) * 129 + ax + 64]];
                    if (over > 0) f *= over > 7 ? 0.06f : 1 - over * 0.134f; // light soaks a little way into rock
                }
                int i = py * VW + px; lr[i] += f * r; lg[i] += f * g; lb[i] += f * b;
            }
    }

    public void Camera(float px, float py, float vx, float dt, bool snap)
    {
        float tx = px - VW * 0.5f + vx * 0.30f, ty = py - VH * 0.54f;
        float kx = snap ? 1 : 1 - (float)Math.Exp(-dt * 5.5f), ky = snap ? 1 : 1 - (float)Math.Exp(-dt * 6.5f);
        // Small jumps do not move the picture up and down; it follows once you leave the middle band.
        float band = snap || Framed ? 0 : VH * 0.11f; ty = Clamp(ty, 0, MH - VH); ty = ty > camY + band ? ty - band : ty < camY - band ? ty + band : camY;
        camX = Clamp(camX + (tx - camX) * kx, 0, MW - VW); camY = Clamp(camY + (ty - camY) * ky, 0, MH - VH);
        shake = Math.Max(0, shake - dt * 9);
    }

    // ---- the whole picture -----------------------------------------------------------------------

    public virtual void Draw(World w, float px, float py, float t)
    {
        ox = (int)Math.Floor(camX + 0.5f); oy = (int)Math.Floor(camY + 0.5f);
        if (Symbols) oy &= ~1;               // move by whole characters only: half steps would reshape every symbol
        else if (shake > 0.2f) { ox += (int)Math.Round(Rnd(-shake, shake)); oy += (int)Math.Round(Rnd(-shake, shake)); }
        PaintBase();
        DrawTiles(w, t);
        PlaceLights(w, px, py, t);
        Combine(t);
        DrawGlow(w, px, py, t);
    }

    void PaintBase()
    {
        float vf = MH > VH ? Clamp(camY / (MH - VH), 0, 1) : 0.5f;
        int f0 = (int)Math.Floor(camX * 0.22f), f1 = (int)Math.Floor(camX * 0.48f);
        int o0 = (int)((BH - VH) * (0.35f + 0.3f * vf)), o1 = (int)((BH - VH) * (0.15f + 0.7f * vf));
        if (Symbols) { o0 &= ~1; o1 &= ~1; }
        int outside = Mul(th.deep, 0.35f);
        for (int y = 0; y < VH; y++)
        {
            int sky = Mix(th.skyTop, th.skyBot, (float)y / VH), my = y + oy;
            int b0 = Math.Max(0, Math.Min(BH - 1, y + o0)) * BW, b1 = Math.Max(0, Math.Min(BH - 1, y + o1)) * BW + BW * BH;
            for (int x = 0; x < VW; x++)
            {
                int i = y * VW + x, mx = x + ox;
                if (mx >= 0 && my >= 0 && mx < MW && my < MH)
                {
                    int m = my * MW + mx;
                    if (mapKind[m] != 0) { alb[i] = map[m]; kind[i] = mapKind[m]; sym[i] = mapSym[m]; continue; }
                }
                else if (!(lv.openSky && my < 0 && mx >= 0 && mx < MW)) { alb[i] = outside; kind[i] = 1; sym[i] = ' '; continue; }
                int c = bg[b1 + (x + f1 & 255)]; sym[i] = ' ';
                if (c >= 0) sym[i] = SceneSymbol(x + f1 & 255, y + o1, true);
                else
                {
                    c = bg[b0 + (x + f0 & 255)];
                    if (c >= 0) sym[i] = SceneSymbol(x + f0 & 255, y + o0, false);
                    else if (lv.openSky && dawn <= 0 && Hash(x + f0 / 2, y + o0) % 211 == 0) { c = STAR; sym[i] = '*'; }
                    else c = sky;
                }
                alb[i] = c; kind[i] = 0;
            }
        }
    }

    void PlaceLights(World w, float px, float py, float t)
    {
        Array.Clear(lr, 0, lr.Length); Array.Clear(lg, 0, lg.Length); Array.Clear(lb, 0, lb.Length);
        // Flicker moves in steps, 14 a second, so the terminal is not repainted more than it needs to be.
        float step = (float)Math.Floor(t * 14), fl = 0.95f + 0.05f * (float)(Math.Sin(step * 2.4f) * Math.Sin(step * 0.9f));
        if (Symbols) { step = 0; fl = 1; }   // steady light
        for (int i = 0; i < lv.lanterns.Count; i++)
        {
            float lx = lv.lanterns[i].x * T + 2, ly = lv.lanterns[i].y * T - 3;
            if (w.Shines(i)) Light(w, lx, ly, 50 * (0.97f + 0.03f * (float)Math.Sin(step + i)), 1.35f, 0.92f, 0.50f, true);
            else Light(w, lx, ly, 11, 0.35f, 0.32f, 0.45f, true);
        }
        ExtraLights(w, t, step);
        for (int i = 0; i < lv.shards.Count; i++)
            if ((w.shardMask >> i & 1) == 0) Light(w, lv.shards[i].x * T + 2, lv.shards[i].y * T + 2, 17, 0.45f, 0.85f, 0.95f, true);
        for (int i = 0; i < w.chills.Length; i++)
            if (w.chills[i].gone <= 0 && !w.done) Light(w, w.chills[i].x, w.chills[i].y, 16, 0.35f, 0.55f, 1.0f, false);
        for (int i = 0, n = 0; i < w.burn.Length && n < 10; i += 3)
            if (w.burn[i] > 0 && w.burn[i] < 0.45f) { n++; Light(w, lv.brambles[i].x * T + 2, lv.brambles[i].y * T + 2, 24, 0.9f, 0.45f, 0.12f, false); }
        float bx = lv.beacon.x * T + 2, by = lv.beacon.y * T - 8;
        if (w.done) Light(w, bx, by, 62, 2, 1.6f, 0.9f, false); else Light(w, bx, by, 24, 0.55f, 0.42f, 0.6f, false);
        if (!w.dead && !w.done)
        {
            float h = w.heat / 100, flare = Math.Max(0, w.dashCd / 0.32f);
            if (w.dim) h *= 0.15f;
            Light(w, px + 1.5f, py + 2, (17 + 27 * h) * fl * (w.dim ? 0.55f : 1) + flare * 14, 1.35f + flare, 0.78f + 0.2f * h + flare * 0.7f, 0.30f + 0.18f * h + flare * 0.3f, true);
        }
    }

    void Combine(float t)
    {
        float dr2 = dawn * dawn, inner = Math.Max(0, dawn - 14);
        for (int y = 0; y < VH; y++)
            for (int x = 0; x < VW; x++)
            {
                int i = y * VW + x, c = alb[i]; bool back = kind[i] == 0;
                if (c == STAR && back) { pix[i] = (x * 7 + (int)(t * 2)) % 9 == 0 ? 0x9098C0 : 0x606890; continue; }
                float r = lr[i], g = lg[i], b = lb[i], ar = th.ar, ag = th.ag, ab = th.ab;
                if (back) { r *= 0.50f; g *= 0.50f; b *= 0.50f; ar *= 0.62f; ag *= 0.62f; ab *= 0.62f; }
                else if (kind[i] == 2) { ar *= 1.75f; ag *= 1.75f; ab *= 1.75f; } // things you touch stay readable in the dark
                if (dawn > 0)
                {
                    float dx = x + ox - dawnX, dy = y + oy - dawnY, d2 = dx * dx + dy * dy;
                    if (d2 < dr2)
                    {
                        float d = (float)Math.Sqrt(d2), e = Math.Min(1, (dawn - d) / 40), edge = d > inner ? (d - inner) / 14 : 0;
                        ar += (1.00f - ar) * e + edge; ag += (0.95f - ag) * e + edge * 0.8f; ab += (0.87f - ab) * e + edge * 0.45f;
                        r *= 1 - e * 0.7f; g *= 1 - e * 0.7f; b *= 1 - e * 0.7f;
                    }
                }
                pix[i] = Rgb((c >> 16 & 255) * (r + ar), (c >> 8 & 255) * (g + ag), (c & 255) * (b + ab));
            }
    }
}
