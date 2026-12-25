// Everything that moves or glows: tiles with a life of their own, lanterns, the player, the Cold, lettering.
using System;
using System.Collections.Generic;

public partial class Renderer
{
    // A: paint before lighting. E: paint a colour that shines by itself. G: add glow. All in world pixels.
    void A(int x, int y, int c) { x -= ox; y -= oy; if (x < 0 || y < 0 || x >= VW || y >= VH) return; alb[y * VW + x] = c; kind[y * VW + x] = 2; sym[y * VW + x] = pen; }
    void E(int x, int y, int c) { x -= ox; y -= oy; if (x < 0 || y < 0 || x >= VW || y >= VH) return; pix[y * VW + x] = c; sym[y * VW + x] = pen; }
    void G(int x, int y, int c, float k) { x -= ox; y -= oy; if (x < 0 || y < 0 || x >= VW || y >= VH) return; pix[y * VW + x] = Add(pix[y * VW + x], c, k); }

    // Small characters made of symbols. x and y are screen pixels; the game lays them over the finished picture.
    public struct Stamp { public int x, y, colour; public string text; }
    public readonly List<Stamp> stamps = new List<Stamp>();
    void Put(int x, int y, string s, int c) { Stamp k; k.x = x - ox; k.y = y - oy; k.text = s; k.colour = c; stamps.Add(k); }

    void DrawTiles(World w, float t)
    {
        stamps.Clear();
        int tx0 = Math.Max(0, ox / T - 1), tx1 = Math.Min(lv.W - 1, (ox + VW) / T + 1), ty0 = Math.Max(0, oy / T - 1), ty1 = Math.Min(lv.H - 1, (oy + VH) / T + 1);
        for (int ty = ty0; ty <= ty1; ty++)
            for (int tx = tx0; tx <= tx1; tx++)
            {
                char c = lv.m[ty * lv.W + tx]; int i = lv.idx[ty * lv.W + tx];
                if (c == 'B') { if (w.burn[i] < 0.3f) DrawBramble(tx * T, ty * T); }
                else if (c == 'C') { if (w.crumb[i] < 0.5f) DrawCrumble(tx, ty, w.crumb[i], t); }
                else if (c == '~' || c == 'T') { if (w.Wet(tx, ty)) DrawWater(tx, ty, t); float ice = c == '~' ? w.Frozen(tx, ty) : 0; if (ice > 0 && ice < World.FROST_HOLD) { bool thin = ice > 0.75f && (int)(t * 14) % 2 == 0; pen = thin ? '-' : '='; for (int x = 0; x < T; x++) { A(tx * T + x, ty * T, 0xF0FCFF); if (!thin) A(tx * T + x, ty * T + 1, 0xB0E0F8); } } }
                else if ("OfGHIDlwuXgz".IndexOf(c) >= 0) DrawExtra(w, c, tx, ty, i, t);
                else if (c == '|' || c == '<' || c == '>') DrawWind(tx * T, ty * T, c, t);
            }
        pen = '=';
        foreach (Mover m in lv.movers)
        {
            int X = (int)Math.Floor(m.X(w.time) + 0.5f), Y = (int)Math.Floor(m.Y(w.time) + 0.5f);
            for (int x = 0; x < m.w; x++) for (int y = 0; y < 3; y++)
                    if (y < 2 || x >= 2 && x < m.w - 2)
                        A(X + x, Y + y, y == 0 ? 0xF0D890 : Mix(0xB08A50, 0x705030, (x % 4 == 0 ? 0.6f : 0) + y * 0.2f));
        }
        for (int i = 0; i < lv.lanterns.Count; i++) DrawLantern(lv.lanterns[i], w.Shines(i));
        if (lv.arena != null) for (int i = 0; i < lv.arena.braziers.Length; i++) DrawLantern(lv.arena.braziers[i], (w.boss.lit >> i & 1) != 0);
        for (int i = 0; i < lv.bells.Count; i++) DrawBell(w, i, t);
        FoundLit(w, t);
        if (lv.number != 5) DrawBeacon(); // the last beacon is the sun itself, drawn with the glowing things
    }

    void DrawBramble(int X, int Y)
    {
        for (int y = 0; y < T; y++) for (int x = 0; x < T; x++)
            {
                uint h = Hash(X + x, Y + y);
                bool gap = (X + x + Y + y) % 5 != 0 && (X + x - Y - y + 4000) % 7 != 0 && h % 5 != 0;
                pen = gap ? '.' : "&%*x"[(int)(h % 4)];
                A(X + x, Y + y, gap ? 0x381C2C : h % 9 == 0 ? 0xF0607A : Mix(0xB0586A, 0x6A3252, (h % 100) / 100f));
            }
    }

    void DrawCrumble(int tx, int ty, float touched, float t)
    {
        int X = tx * T, Y = ty * T, jig = touched > 0 ? ((int)(t * 40) + tx) % 2 : 0;
        for (int y = 0; y < T; y++) for (int x = 0; x < T; x++)
            {
                if (y == 3 && Hash(X + x, Y) % 3 != 0) continue;
                int k = Mix(th.rock, 0xE8D8C8, y == 0 ? 0.6f : 0.2f);
                pen = y < 2 ? '=' : '-';
                A(X + x, Y + y + jig, (x + y * 2 + tx) % 5 == 0 ? Mul(k, 0.5f) : k);
            }
    }

    void DrawWater(int tx, int ty, float t)
    {
        int X = tx * T, Y = ty * T, deep = 0; while (deep < 6 && (lv.At(tx, ty - 1 - deep) == '~' || lv.At(tx, ty - 1 - deep) == 'T')) deep++;
        bool surface = deep == 0; double q = Math.Floor(t * 8);
        for (int x = 0; x < T; x++)
        {
            int line = 0;
            if (surface) line = Math.Sin((X + x) * 0.45 + q * 0.35) + Math.Sin((X + x) * 0.21 - q * 0.22) > 0.5 ? 1 : 2;
            for (int y = line; y < T; y++)
            {
                pen = surface && y <= line + 1 ? '~' : (X + x + (int)q / 3 + (Y + y) / 2 * 3) % 7 < 2 ? '~' : (Y + y) / 2 % 2 == 0 ? '-' : '=';
                A(X + x, Y + y, surface && y == line ? 0xD0F6FF : Mix(0x46A8CC, 0x143E66, (y + deep * T) / 16f));
            }
        }
    }

    void DrawWind(int X, int Y, char c, float t)
    {
        for (int k = 0; k < T; k++)
        {
            uint h = Hash(c == '|' ? X + k : Y + k, 77);
            if (h % 5 > 1) continue;
            int len = 26 + (int)(h % 17), speed = 55 + (int)(h / 7 % 40), dir = c == '>' ? -1 : 1;
            for (int j = 0; j < T; j++)
            {
                int along = c == '|' ? Y + j : X + j, ph = (int)Math.Floor(along + dir * t * speed + h % 100) % len;
                if (ph < 0) ph += len;
                if (dir < 0) ph = len - 1 - ph;
                if (ph >= 7) continue;
                int sx = (c == '|' ? X + k : X + j) - ox, sy = (c == '|' ? Y + j : Y + k) - oy;
                if (sx < 0 || sy < 0 || sx >= VW || sy >= VH) continue;
                int q = sy * VW + sx; if (kind[q] != 0) continue;
                alb[q] = Mix(alb[q] == STAR ? th.skyTop : alb[q], 0xFFFFFF, 0.8f - ph * 0.09f); kind[q] = 2; sym[q] = c == '|' ? (ph < 2 ? '^' : '|') : ph < 2 ? c : '-';
            }
        }
    }

    void DrawLantern(Pt p, bool on)
    {
        int X = p.x * T, Y = p.y * T, post = 0x9A8478, dark = 0x5A4A50; pen = '|';
        for (int y = 0; y < 4; y++) A(X + 2, Y + y, y == 3 ? dark : post);
        A(X + 1, Y + 3, dark); A(X + 3, Y + 3, dark);
        pen = '-';
        for (int x = 0; x < 5; x++) { A(X + x, Y - 1, post); A(X + x, Y - 6, post); }
        for (int y = -5; y < -1; y++) { pen = '['; A(X, Y + y, post); pen = ']'; A(X + 4, Y + y, post); pen = on ? '*' : ' '; for (int x = 1; x < 4; x++) A(X + x, Y + y, on ? 0xFFD070 : 0x3A3850); }
        pen = '^'; A(X + 2, Y - 7, post); A(X + 2, Y - 8, dark);
    }

    void DrawBeacon()
    {
        int X = lv.beacon.x * T + 2, Y = lv.beacon.y * T + 3;
        for (int y = 0; y < 12; y++)
        {
            int w = y < 2 ? 6 : y < 4 ? 3 : y < 9 ? 2 : y - 6;
            for (int x = -w; x <= w; x++) { pen = x == -w ? (y > 8 ? '\\' : y < 2 ? '/' : '|') : x == w ? (y > 8 ? '/' : y < 2 ? '\\' : '|') : "=:+:"[(x + 40) % 4]; A(X + x, Y - y, Mix(0xD8C8D0, 0x786478, (Math.Abs(x) + (y % 4 == 0 ? 2 : 0)) / 7f)); }
        }
        pen = '=';
        for (int x = -6; x <= 6; x++) A(X + x, Y - 12, 0xE8D8C8);
    }

    // ---- things that shine -------------------------------------------------------------------------

    void DrawGlow(World w, float px, float py, float t)
    {
        if (lv.number == 5) DrawSun(w, t); else DrawBeaconFire(w, t);
        for (int i = 0; i < lv.lanterns.Count; i++)
        {
            int X = lv.lanterns[i].x * T + 2, Y = lv.lanterns[i].y * T;
            if (!w.Shines(i)) { G(X, Y - 3, 0x8090FF, 0.4f + 0.3f * (float)Math.Sin(t * 2.5f)); continue; }
            int f = (int)(t * 9 + i) % 3; pen = "*+x"[f];
            E(X, Y - 2, 0xFFFFF0); E(X, Y - 3, 0xFFF4C0); E(X + (f == 0 ? 1 : f == 1 ? -1 : 0), Y - 4, 0xFFC860); E(X - 1, Y - 2, 0xFFB850); E(X + 1, Y - 2, 0xFFB850);
        }
        for (int i = 0; i < lv.shards.Count; i++) if ((w.shardMask >> i & 1) == 0) DrawShard(i, t);
        foreach (Drip d in lv.drips)
        {
            float y = d.Y(w.time); if (y < 0) continue;
            pen = d.Falling(w.time) ? '!' : '.'; E((int)d.x, (int)y, 0xB0F0FF); if (d.Falling(w.time)) E((int)d.x, (int)y - 1, 0x4A98C0);
        }
        float fade = w.done ? 1 - w.doneT * 1.5f : 1;
        for (int i = 0; i < w.chills.Length; i++) if (w.chills[i].gone <= 0 && fade > 0) DrawChill(w.chills[i], px, t, fade);
        pen = '^';
        for (int i = 0; i < w.burn.Length; i++)
        {
            if (w.burn[i] <= 0 || w.burn[i] > 0.45f) continue;
            for (int k = 0; k < 5; k++) E(lv.brambles[i].x * T + rnd.Next(4), lv.brambles[i].y * T + 3 - rnd.Next(5), Mix(0xFFF0A0, 0xFF5018, (float)rnd.NextDouble()));
        }
        pyNow = py; ExtraGlow(w, px, t);
        if (ghostOn && !w.done) DrawRival(t);
        if (w.guest != null && !w.guest.dead && !w.done) DrawPlayer(w.guest, px2, py2, t, flame2, 0);
        if (!w.dead && !w.done) DrawPlayer(w, px, py, t, flame, hat);
        DrawParts();
        if (lv.chase && !w.done && w.cold < lv.H * T + 20) DrawRisingCold(w.cold, t);
    }

    void DrawParts()
    {
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].life <= 0) continue;
            float k = parts[i].life / parts[i].max; int x = (int)Math.Floor(parts[i].x), y = (int)Math.Floor(parts[i].y);
            G(x, y, parts[i].col, Math.Min(1, k * 1.4f)); x -= ox; y -= oy;
            if (x >= 0 && y >= 0 && x < VW && y < VH && sym[y * VW + x] != '\0') sym[y * VW + x] = k > 0.66f ? '*' : k > 0.33f ? '+' : '.';
        }
    }

    void DrawBeaconFire(World w, float t)
    {
        int X = lv.beacon.x * T + 2, Y = lv.beacon.y * T - 10;
        if (!w.done) { for (int i = -2; i <= 2; i++) G(X + i, Y, 0xFF7030, 0.35f + 0.25f * (float)Math.Sin(t * 2.2f + i)); return; }
        float g = Math.Min(1, w.doneT * 2);
        for (int y = 0; y < 16; y++)
        {
            float half = (1 - y / 16f) * 6 * g + (float)Math.Sin(y * 0.7f - t * 14) * 1.2f;
            for (int x = -7; x <= 7; x++) if (Math.Abs(x) < half) { pen = x < -half + 1.5f ? '(' : x > half - 1.5f ? ')' : "$%&*"[(x + 20 + (int)(y + t * 12)) % 4]; E(X + x, Y - y, Mix(0xFFFFE0, 0xFF8830, Math.Abs(x) / 8f + y / 20f)); }
        }
    }

    void DrawSun(World w, float t)
    {
        const int R = 17; int X = lv.beacon.x * T + 2, Y = lv.beacon.y * T - 5; float k = w.done ? Math.Min(1, w.doneT * 1.5f) : 0;
        for (int y = -R - 8; y <= R + 8; y++)
            for (int x = -R - 8; x <= R + 8; x++)
            {
                float d = (float)Math.Sqrt(x * x + y * y);
                if (d > R) { if (d < R + 8) G(X + x, Y + y, Mix(0x504870, 0xFFB040, k), (1 - (d - R) / 8) * (0.35f + 0.55f * k)); continue; }
                pen = d > R - 1.5f ? '@' : k > 0 ? "@#%"[(int)(Hash(x, y / 2) % 3)] : "%#;:?"[(int)(Hash(x, y / 2) % 5)];
                int c = Mix(0x625C7E, 0x2E2A46, d / R + (H01(x, y) - 0.5f) * 0.25f);
                if (Math.Abs(Noise(x * 0.17f + 40, y * 0.17f + 40, 5) - 0.5f) < 0.035f) c = Mix(0xFF9A40, 0xA03A30, 0.5f + 0.5f * (float)Math.Sin(Math.Floor(t * 10) * 0.2 + x * 0.3f));
                E(X + x, Y + y, Mix(c, Mix(0xFFFBE0, 0xFFC850, d / R), k));
            }
    }

    void DrawShard(int i, float t)
    {
        int X = lv.shards[i].x * T + 2, Y = lv.shards[i].y * T + 2 + (int)Math.Round(Math.Sin(t * 2.4 + i) * 1.2);
        Put(X - 1, Y, "<*>", 0xE8FFFF); pen = '.';
        for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++)
            {
                int m = Math.Abs(x) + Math.Abs(y);
                if (m <= 2) E(X + x, Y + y, m == 0 ? 0xFFFFFF : m == 1 ? 0xB8FFFF : Mix(0x40C8F0, 0xC080FF, 0.5f + 0.5f * (float)Math.Sin(t * 3 + x + i)));
            }
        int sp = (int)(t * 5 + i * 3) % 12;
        if (sp < 3) { G(X, Y - 3 - sp, 0x80E0FF, 0.6f); G(X + 3 + sp, Y, 0x80E0FF, 0.6f); G(X - 3 - sp, Y, 0x80E0FF, 0.6f); }
    }

    void DrawChill(Chill c, float px, float t, float fade)
    {
        int X = (int)Math.Floor(c.x), Y = (int)Math.Floor(c.y + 0.5f), eye = px > c.x ? 0 : -1; pen = '\0';
        if (fade > 0.5f)
        {
            Put(X - 1, Y - 2, ".-.", 0xD8F0FF); Put(X - 2, Y, eye == 0 ? "(.oo)" : "(oo.)", 0xE8F8FF); Put(X - 2, Y + 2, (int)(t * 6) % 2 == 0 ? "'^v^'" : "'v^v'", 0x80A8F0);
        }
        for (int y = -2; y <= 2; y++)
            for (int x = -2; x <= 2; x++)
            {
                if (y == -2 && Math.Abs(x) == 2) continue;                      // rounded head
                if (y == 2 && (x + 2 + (int)(t * 6)) % 2 != 0) continue;         // ragged, drifting hem
                if (y == 0 && (x == eye || x == eye + 2) && fade > 0.5f) { E(X + x, Y + y, 0x101838); continue; }
                G(X + x, Y + y, Mix(0xC8E8FF, 0x5080E0, (y + 2) / 5f), fade * 0.85f); // the glow behind the symbols
            }
    }

    void DrawRisingCold(float cold, float t)
    {
        for (int x = 0; x < VW; x++)
        {
            int wx = x + ox; float edge = cold + (float)Math.Sin(wx * 0.35f + t * 3) * 1.5f + (float)Math.Sin(wx * 0.13f - t * 2) * 2 - H01(wx, 5) * 3;
            for (int y = Math.Max(0, (int)edge - oy - 5); y < VH; y++)
            {
                float d = y + oy - edge; int i = y * VW + x;
                if (d < 0) { pix[i] = Add(pix[i], 0x6090E0, Math.Max(0, 1 + d / 5) * 0.5f); continue; }
                int c = d < 1.5f ? 0xF0FCFF : Mix(0x88B8F0, 0x182448, Math.Min(1, d / 22));
                bool fleck = Hash(wx, (int)(d + t * 6)) % 41 == 0; pix[i] = fleck ? Mix(c, 0xFFFFFF, 0.4f) : c;
                sym[i] = fleck ? '*' : d < 1.5f ? '^' : d < 8 ? "/\\|"[(int)(Hash(wx, 3) % 3)] : ":. '"[(int)(Hash(wx, (y + oy) / 2) % 4)];
            }
        }
    }

    void DrawPlayer(World w, float px, float py, float t, int flame, int hat)
    {
        if (w.invuln > 0 && (int)(t * 16) % 2 == 0) return;
        int X = (int)Math.Floor(px + 0.5f), Y = (int)Math.Floor(py + 0.5f); float h = w.heat / 100;
        int core = Mix(0xFFB070, Wardrobe.Core(flame), h), mid = Mix(flame == 0 ? 0xC84028 : Mul(Wardrobe.Mid(flame, t), 0.6f), Wardrobe.Mid(flame, t), h), tip = Mix(flame == 0 ? 0x802020 : Mul(Wardrobe.Tip(flame, t), 0.5f), Wardrobe.Tip(flame, t), h);
        if (w.dim) { core = Mix(core, 0x604870, 0.6f); mid = Mix(mid, 0x402848, 0.65f); tip = Mix(tip, 0x302040, 0.7f); }
        if (w.dashT > 0) { core = 0xFFFFFF; mid = 0xFFF4C0; tip = 0xFFD070; }
        int lean = w.vx > 12 ? -1 : w.vx < -12 ? 1 : 0, f = (int)(t * 12) % 4; pen = '\0'; // colour only: the symbols come from the stamps below
        bool walk = Math.Abs(w.vx) > 5 && (int)(t * 11) % 2 == 0;
        Put(X + lean, Y - 1, lean < 0 ? "~\\" : lean > 0 ? " /~" : f < 2 ? " ) " : " ( ", mid);
        Put(X, Y + 1, w.face > 0 ? "(''" : "'')", core); Put(X, Y + 3, !w.ground ? "'-'" : walk ? " | " : "/ \\", mid);
        for (int y = -4; y <= 7; y++) for (int x = -4; x <= 6; x++) { float d = (float)Math.Sqrt((x - 1) * (x - 1) + (y - 2) * (y - 2)); if (d < 6) G(X + x, Y + y, tip, (1 - d / 6) * 0.38f); }
        // body: three wide, a flame that leans as it runs
        for (int y = 1; y < 4; y++) for (int x = 0; x < 3; x++) E(X + x, Y + y, y == 3 || x == (w.face > 0 ? 0 : 2) ? mid : core);
        E(X + 1, Y, core); E(X + 1 + lean, Y, mid);
        if (lean == 0) E(X + (f < 2 ? 0 : 2), Y, mid);
        E(X + 1 + lean, Y - 1, mid); E(X + 1 + (lean != 0 ? lean * 2 : f == 1 ? 1 : f == 3 ? -1 : 0), Y - 2, tip);
        if (h > 0.5f && f != 2) E(X + 1 + lean * 2, Y - 3, Mul(tip, 0.8f));
        // eyes look where you are going, and blink now and then
        if ((int)(t * 10) % 37 != 0) { int e = w.face > 0 ? 1 : 0; E(X + e, Y + 2, 0x401818); E(X + e + 1, Y + 2, 0x401818); }
        bool stride = Math.Abs(w.vx) <= 5 || (int)(t * 11) % 2 == 0;
        if (w.ground && stride) { E(X, Y + 4, tip); E(X + 2, Y + 4, tip); } else E(X + 1, Y + 4, tip);
        Hat(X, Y, hat);
    }

    // ---- title backdrop and pixel lettering --------------------------------------------------------

    public virtual void Backdrop(float t, int theme, float sunrise)
    {
        th = Themes.All[theme];
        if (bgTheme != theme) { BuildScenery(theme * 17 + 3); bgTheme = theme; }
        ox = oy = 0;
        float sx = VW * 0.5f + (float)Math.Sin(t * 0.33f) * VW * 0.36f, sy = VH * 0.66f + (float)Math.Sin(t * 0.71f) * VH * 0.10f;
        if (Posing) { sx = VW * 0.87f; sy = VH * 0.55f; }
        int f0 = (int)(t * 1.5f), f1 = (int)(t * 3.5f), o0 = (int)((BH - VH) * 0.8f), o1 = BH - VH; float u = 1 - sunrise;
        for (int y = 0; y < VH; y++)
            for (int x = 0; x < VW; x++)
            {
                int c = bg[BW * BH + Math.Max(0, Math.Min(BH - 1, y + o1)) * BW + (x + f1 & 255)]; bool sky = false; char g = SceneSymbol(x + f1 & 255, y + o1, true);
                if (c < 0) { c = bg[Math.Max(0, Math.Min(BH - 1, y + o0)) * BW + (x + f0 & 255)]; g = SceneSymbol(x + f0 & 255, y + o0, false); }
                if (c < 0) { g = ' '; c = Mix(th.skyTop, th.skyBot, (float)y / VH); sky = true; }
                float dx = x - sx, dy = y - sy, f = Math.Max(0, 1 - (float)Math.Sqrt(dx * dx + dy * dy) / 44); f = f * f * (sky ? 0.33f : 0.95f);
                float am = sky ? 0.55f : 0.8f;
                int o = Rgb((c >> 16 & 255) * ((th.ar * am + f * 1.3f) * u + sunrise), (c >> 8 & 255) * ((th.ag * am + f * 0.85f) * u + sunrise * 0.94f), (c & 255) * ((th.ab * am + f * 0.42f) * u + sunrise * 0.86f));
                if (sky && sunrise < 0.5f && Hash(x + f0, y) % 173 == 0) { g = '*'; o = Add(o, 0x8890C8, (0.4f + 0.3f * (float)Math.Sin(Math.Floor(t * 6) * 0.25 + x)) * (1 - sunrise * 2)); }
                pix[y * VW + x] = o; sym[y * VW + x] = g; kind[y * VW + x] = sky ? (byte)0 : (byte)1;
            }
        stamps.Clear();
        if (sunrise > 0)
        {
            const int R = 15; int X = VW / 2, Y = (int)(VH * (1.05f - 0.65f * sunrise)); // it comes up from behind the hills
            for (int y = -R - 14; y <= R + 14; y++) for (int x = -R - 14; x <= R + 14; x++)
                {
                    float d = (float)Math.Sqrt(x * x + y * y);
                    int px = X + x, py = Y + y; if (d >= R + 14 || px < 0 || py < 0 || px >= VW || py >= VH) continue;
                    bool open = kind[py * VW + px] == 0;
                    pen = d > R - 1.5f ? '@' : "@#%"[(int)(Hash(x, y / 2) % 3)];
                    if (d <= R && open) E(px, py, Mix(0xFFFDE8, 0xFFD060, d / R)); else G(px, py, 0xFFB050, (d <= R ? 1 : 1 - (d - R) / 14) * (open ? 0.7f : 0.28f));
                }
        }
        else
        {
            int X = (int)sx, Y = (int)sy, k = (int)(t * 12) % 4, e = Math.Cos(t * 0.33f) > 0 ? 0 : -1;
            for (int y = -5; y <= 5; y++) for (int x = -5; x <= 5; x++) { float d = (float)Math.Sqrt(x * x + y * y); if (d < 6) G(X + x, Y + y, 0xFF7820, (1 - d / 6) * 0.5f); }
            pen = '\0'; Put(X - 1, Y - 2, k < 2 ? " ) " : " ( ", 0xFFC040); Put(X - 1, Y, e == 0 ? "(''" : "'')", 0xFFFBE0);
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) E(X + x, Y + y, 0xFFF4C8);
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) E(X + x, Y + y, Wardrobe.Core(flame)); E(X, Y - 2, Wardrobe.Mid(flame, t)); E(X + (k == 1 ? 1 : k == 3 ? -1 : 0), Y - 3, Wardrobe.Tip(flame, t)); Hat(X - 1, Y - 1, hat);
            E(X + e, Y, 0x401818); E(X + e + 1, Y, 0x401818);
        }
        DrawParts();
    }

    public virtual void Fade(float k) { for (int i = 0; i < pix.Length; i++) pix[i] = Mul(pix[i], k); }

    // 5x5 capitals, five hex pairs per letter
    const string font =
        "0E111F1111" + "1E111E111E" + "0F1010100F" + "1E1111111E" + "1F101E101F" + "1F101E1010" + "0F1013110F" + "11111F1111" + "0E0404040E" +
        "070202120C" + "11121C1211" + "101010101F" + "111B151111" + "1119151311" + "0E1111110E" + "1E111E1010" + "0E1115120D" + "1E111E1211" +
        "0F100E011E" + "1F04040404" + "111111110E" + "1111110A04" + "1111151B11" + "110A040A11" + "110A040404" + "1F0204081F";

    public static int TextWidth(string s, int scale) { int w = 0; foreach (char c in s) w += (c == ' ' ? 4 : 6) * scale; return w - scale; }

    public virtual void BigText(string s, int centre, int y, int scale, int c1, int c2, float t)
    {
        ox = oy = 0; int tall = Symbols ? 2 * ((scale + 1) / 2) : scale; if (Symbols) y &= ~1; pen = ' ';
        for (int pass = 0; pass < 2; pass++)
        {
            int x = centre - TextWidth(s, scale) / 2;
            foreach (char ch in s)
            {
                if (ch == ' ') { x += 4 * scale; continue; }
                for (int r = 0; r < 5; r++)
                {
                    int bits = Convert.ToInt32(font.Substring((ch - 'A') * 10 + r * 2, 2), 16);
                    for (int c = 0; c < 5; c++)
                    {
                        if ((bits >> (4 - c) & 1) == 0) continue;
                        for (int a = 0; a < scale; a++) for (int b = 0; b < tall; b++)
                            {
                                int X = x + c * scale + a, Y = y + r * tall + b; pen = pass == 0 ? ' ' : "#%#/"[(c + r * 3) % 4];
                                if (pass == 0) { E(X + 1, Y + (Symbols ? 2 : 1), 0x0A0814); continue; }
                                float sh = 0.5f + 0.5f * (float)Math.Sin(Math.Floor(t * 20) * 0.08 - X * 0.07);
                                E(X, Y, Mix(Mix(c1, c2, (r * tall + b) / (5f * tall)), 0xFFFFFF, sh * sh * sh * 0.35f));
                            }
                    }
                }
                x += 6 * scale;
            }
        }
    }
}
