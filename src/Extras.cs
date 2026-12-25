// Drawing for the pieces added in the second update, in the terminal version: puffcaps, fuses, gates, bells, ice,
// stones of light and dark, the thing that follows you, the Long Winter, stars, and the ghost you race.
using System;
using System.Collections.Generic;

public partial class Renderer
{
    public bool ghostOn; public float ghostX, ghostY; public int ghostFace = 1; // your best run, playing beside you

    protected static bool SameFuse(char c) { return c == 'f' || c == 'G' || c == 'H' || c == 'T'; }
    // Which bell of a tune is glowing right now, showing the order again and again. -1 in the pause between.
    protected static int TuneGlow(World w) { float p = w.time % (w.lv.tune + 1.5f); return p < w.lv.tune ? (int)p : -1; }

    void Fill(int X, int Y, int top, int body, char a, char b)
    {
        for (int y = 0; y < T; y++) for (int x = 0; x < T; x++) { pen = (x + y / 2) % 2 == 0 ? a : b; A(X + x, Y + y, y == 0 ? top : Mul(body, 0.82f + 0.3f * H01(X + x, Y + y))); }
    }
    // the outline of something that is not there at the moment
    void Hollow(int X, int Y, int c) { pen = '.'; for (int x = 0; x < T; x += 2) A(X + x, Y, Mul(c, 0.55f)); }

    void DrawExtra(World w, char c, int tx, int ty, int i, float t)
    {
        int X = tx * T, Y = ty * T;
        switch (c)
        {
            case 'O':
                {
                    int sq = w.puff == ty * lv.W + tx && w.puffT < 0.16f ? 1 : 0;
                    pen = '|'; for (int y = 2; y < T; y++) { A(X + 1, Y + y, 0xD8C8E0); A(X + 2, Y + y, 0xB0A0C0); }
                    for (int x = 0; x < T; x++) { pen = 'O'; A(X + x, Y + sq, x == 0 ? 0xFF9AC8 : 0xF070B0); A(X + x, Y + 1 + sq, 0xC04890); }
                    break;
                }
            case 'f':
                {
                    float b = w.fuse[i]; bool hot = b > 0 && b < 0.32f; int col = hot ? 0xFFD060 : b > 0 ? 0x40302C : 0xB08850; bool l = SameFuse(lv.At(tx - 1, ty)), r = SameFuse(lv.At(tx + 1, ty)), u = SameFuse(lv.At(tx, ty - 1)), d = SameFuse(lv.At(tx, ty + 1));
                    pen = hot ? '*' : l || r ? '-' : '|';
                    for (int y = 0; y < T; y++) for (int x = 0; x < T; x++) if ((y == 1 || y == 2) && (x == 1 || x == 2 || x < 1 && l || x > 2 && r) || (x == 1 || x == 2) && (y < 1 && u || y > 2 && d)) A(X + x, Y + y, col);
                    break;
                }
            case 'G':
                if (w.gate[i] <= 0) { for (int y = 0; y < T; y++) for (int x = 0; x < T; x++) { bool bar = x == 0 || x == 3; pen = bar ? '|' : 'H'; A(X + x, Y + y, bar ? 0xC09A68 : Mul(0x7A5638, 0.8f + 0.4f * H01(X + x, Y + y))); } }
                else { pen = '.'; A(X, Y + 1, 0x6A5038); A(X + 3, Y + 3, 0x6A5038); }
                break;
            case 'H': if (w.gate[i] > 0) Fill(X, Y, 0xF0E0B0, Mix(th.rock, 0xE8D8A8, 0.4f), '=', w.gate[i] < 1.2f && (int)(t * 8) % 2 == 0 ? '.' : '#'); else if (lv.arena == null) Hollow(X, Y, 0xD8C890); break;
            case 'I': if (w.ice[i] <= 0) Fill(X, Y, 0xF0FCFF, 0x8CC8EC, '[', ']'); else if (w.ice[i] > 3.2f && (int)(t * 8) % 2 == 0) Hollow(X, Y, 0xA0D8F8); break;
            case 'D': if (w.Solid(tx, ty)) Fill(X, Y, 0xB8A0FF, 0x5A4A9C, '#', '%'); else Hollow(X, Y, 0x8070D0); break;
            case 'l': if (w.Solid(tx, ty)) Fill(X, Y, 0xFFF0B0, 0xD8A050, '#', '='); else Hollow(X, Y, 0xE0B060); break;
            case 'X': if (w.gate[i] <= 0) { Fill(X, Y, th.accent, th.rock, '#', '%'); pen = '/'; A(X + (ty % 2 == 0 ? 1 : 2), Y + 1, 0x1C1420); A(X + (ty % 2 == 0 ? 2 : 1), Y + 2, 0x1C1420); A(X + 1, Y + 3, 0x1C1420); A(X + 3, Y, 0x1C1420); } break;
            case 'g': for (int y = 0; y < T; y++) for (int x = 0; x < T; x++) if (x == 1 || y == 0) { pen = x == 1 ? '|' : '-'; A(X + x, Y + y, 0xA8A0B8); } break;
            case 'z': { uint h = Hash(X + (int)(t * 26), Y / 2); if (h % 7 < 2) { pen = '-'; for (int x = 0; x < T; x++) A(X + x, Y + (int)(h >> 5 & 3), 0xD8F0FF); } else if (h % 7 == 3) { pen = '*'; A(X + (int)(h >> 7 & 3), Y + (int)(h >> 9 & 3), 0xFFFFFF); } break; }
            case 'w': { float k = World.Turn(w.time); if (k > 0.05f) DrawWind(X, Y, '>', t); else if (k < -0.05f) DrawWind(X, Y, '<', t); break; }
            case 'u': if (World.Breath(w.time)) DrawWind(X, Y, '|', t); break;
        }
    }

    void DrawBell(World w, int i, float t)
    {
        Bell b = lv.bells[i]; int X = b.x * T + 2, Y = b.y * T + (w.bell[i] > 0.35f ? (int)(t * 20) % 2 : 0);
        bool glow = b.order >= 0 && w.gate[lv.tuneGate] <= 0 && TuneGlow(w) == b.order, rung = b.order >= 0 && (w.tuneAt > b.order || w.gate[lv.tuneGate] > 0);
        int c = glow || rung ? 0xFFF0B0 : 0xD0A050; pen = '|'; for (int y = -8; y < 0; y++) A(X, Y + y, 0x80706C);
        pen = '#'; for (int y = 0; y < 5; y++) { int h = y == 0 ? 1 : y < 4 ? 2 : 3; for (int x = -h; x <= h; x++) A(X + x, Y + y, x < 0 ? c : Mul(c, 0.7f)); }
        pen = 'o'; A(X, Y + 5, 0xFFE8A0);
        if (b.order >= 0) for (int k = 0; k <= b.order; k++) { pen = 'o'; A(X - b.order + k * 2, Y - 10, c); }
    }

    void ExtraLights(World w, float t, float step)
    {
        int x0 = Math.Max(0, ox / T - 3), x1 = Math.Min(lv.W - 1, (ox + VW) / T + 3), y0 = Math.Max(0, oy / T - 3), y1 = Math.Min(lv.H - 1, (oy + VH) / T + 3), n = 0;
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
            {
                char c = lv.m[y * lv.W + x];
                if (c == 'O' && lv.At(x - 1, y) != 'O') Light(w, x * T + 4, y * T, 14, 0.75f, 0.35f, 0.60f, false);
                if (c == 'f') { float f = w.fuse[lv.idx[y * lv.W + x]]; if (f > 0 && f < 0.25f && n++ < 6) Light(w, x * T + 2, y * T + 2, 18, 0.9f, 0.55f, 0.18f, false); }
            }
        FoundLights(w);
        foreach (Bell b in lv.bells) Light(w, b.x * T + 2, b.y * T + 2, 13, 0.55f, 0.42f, 0.18f, false);
        for (int i = 0; i < lv.stars.Count; i++) if ((w.starMask >> i & 1) != 0) Light(w, lv.stars[i].x * T + 2, lv.stars[i].y * T + 2, 30, 0.6f, 0.62f, 0.85f, false);
        if (lv.arena == null) return;
        for (int i = 0; i < lv.arena.braziers.Length; i++) if ((w.boss.lit >> i & 1) != 0) Light(w, lv.arena.braziers[i].x * T + 2, lv.arena.braziers[i].y * T - 3, 38, 1.1f, 0.75f, 0.42f, false);
        if (w.boss.awake) { if (w.boss.Open) Light(w, w.boss.x, w.boss.y, 34, 1.2f, 0.55f, 0.18f, false); else Light(w, w.boss.x, w.boss.y, 34, 0.30f, 0.48f, 0.85f, false); }
    }

    // glowing things that are drawn after the light
    float pyNow;
    void ExtraGlow(World w, float px, float t)
    {
        for (int i = 0; i < lv.stars.Count; i++)
        {
            int X = lv.stars[i].x * T + 2, Y = lv.stars[i].y * T + 2;
            if ((w.starMask >> i & 1) == 0) { float p = 0.45f + 0.3f * (float)Math.Sin(t * 2 + i); G(X, Y, 0xA8B8FF, p); G(X - 1, Y, 0xA8B8FF, p * 0.6f); G(X + 1, Y, 0xA8B8FF, p * 0.6f); Put(X - 1, Y, "(+)", 0x98A8E8); continue; }
            pen = '*'; for (int k = -2; k <= 2; k++) { E(X + k, Y, k == 0 ? 0xFFFFFF : 0xE0E8FF); E(X, Y + k, k == 0 ? 0xFFFFFF : 0xE0E8FF); }
            G(X - 1, Y - 1, 0xC8D0FF, 0.7f); G(X + 1, Y - 1, 0xC8D0FF, 0.7f); G(X - 1, Y + 1, 0xC8D0FF, 0.7f); G(X + 1, Y + 1, 0xC8D0FF, 0.7f);
        }
        FoundGlow(w, px, pyNow, t);
        if (w.follow.on) DrawFollower(w, px, t);
        if (lv.arena != null && (w.boss.awake || !w.boss.over)) DrawBoss(w, px, t);
    }

    void DrawFollower(World w, float px, float t)
    {
        int X = (int)Math.Floor(w.follow.x), Y = (int)Math.Floor(w.follow.y); pen = '\0'; bool dazed = w.follow.stun > 0;
        for (int y = -7; y <= 7; y++) for (int x = -8; x <= 8; x++)
            {
                float d = (float)Math.Sqrt(x * x * 0.8f + y * y); if (d > 7.4f || y > 4 && (x + (int)(t * 5)) % 3 == 0) continue;
                E(X + x, Y + y, d > 6 ? (dazed ? 0x7888B8 : 0x3C4C84) : 0x0C1024);
            }
        int look = px > w.follow.x ? 1 : -1; string eye = dazed ? "x   x" : "O   O"; Put(X - 2 + look, Y - 1, eye, 0xE8F4FF); Put(X - 3, Y + 2, "/VVVVV\\", 0x90A8E0);
    }

    void DrawBoss(World w, float px, float t)
    {
        Boss b = w.boss; Arena a = lv.arena; float gone = b.over ? Math.Min(1, b.overT / 2.5f) : 0; if (gone >= 1) return;
        int X = (int)Math.Floor(b.x), Y = (int)Math.Floor(b.y + gone * 26); bool open = b.Open, warn = b.mode == Boss.WARN && !b.over;
        if (warn && (int)(t * 10) % 2 == 0) { pen = ':'; for (int y = Y + 9; y < a.floor; y += 2) for (int x = -8; x <= 8; x += 4) G(X + x, y, 0x80B0FF, 0.5f); }
        if (warn) X += (int)(t * 40) % 2;
        for (int y = -9; y <= 10; y++) for (int x = -10; x <= 10; x++)
            {
                float d = (float)Math.Sqrt(x * x * 0.82f + y * y), edge = 9 + ((x + 20) % 4 == 0 ? 1 : 0); if (d > edge || y > 7 && (x + 20) % 4 > 1) continue;
                if (gone > 0 && H01(x, y) < gone) continue;
                float n = H01(X + x - (int)b.x, y * 3); int c = Mix(Mix(0xE0F4FF, 0x6890D0, (y + 9) / 19f), 0xFFFFFF, d > 7.5f ? 0.45f : n * 0.2f); if (b.over) c = Mix(c, 0xFFC070, gone);
                pen = d > 7.5f ? '#' : n > 0.6f ? '%' : '+'; E(X + x, Y + y, c);
            }
        int look = px > b.x + 3 ? 1 : px < b.x - 3 ? -1 : 0; pen = ' ';
        for (int s = -1; s <= 1; s += 2) for (int y = -4; y <= -2; y++) for (int x = -1; x <= 1; x++) E(X + s * 4 + x + look, Y + y, 0x101838);
        Put(X - 5 + look, Y - 3, b.over ? "u" : "O", 0xE8F8FF); Put(X + 4 + look, Y - 3, b.over ? "u" : "O", 0xE8F8FF);
        // the crack in its chest: dark when closed, burning when it can be reached
        pen = open ? '*' : '/'; int cr = open ? ((int)(t * 12) % 2 == 0 ? 0xFFE080 : 0xFF9030) : b.over ? 0xFFE0A0 : 0x3C5890;
        for (int y = 0; y <= 6; y++) { int x = y % 4 < 2 ? 0 : 1; E(X + x, Y + y, cr); if (open || b.over) { E(X + x - 1, Y + y, 0xFF8020); E(X + x + 1, Y + y, 0xFF8020); } }
        if (b.volleyT >= 0 && !b.over)
            for (int i = 0; i < World.ICICLES; i++)
            {
                int ix = (int)w.IcicleX(i); float iy = w.IcicleY(i);
                if (iy < 0) { pen = 'v'; int shake = (int)(t * 24) % 2; for (int y = 0; y < 4; y++) E(ix + shake, (int)a.top + y, 0xC8E8FF); pen = ':'; if ((int)(t * 8) % 2 == 0) for (int y = 8; y < a.floor - a.top; y += 6) G(ix, (int)a.top + y, 0x90C0FF, 0.5f); continue; }
                if (iy > a.floor) continue; pen = 'V'; for (int y = 0; y < 7; y++) for (int x = -(6 - y) / 3; x <= (6 - y) / 3; x++) E(ix + x, (int)iy - 6 + y, y > 3 ? 0xFFFFFF : 0xA8D8FF);
            }
    }

    void DrawRival(float t)
    {
        int X = (int)Math.Floor(ghostX + 0.5f), Y = (int)Math.Floor(ghostY + 0.5f);
        for (int y = 0; y < 5; y++) for (int x = 0; x < 3; x++) G(X + x, Y + y, 0x90B0E0, 0.32f);
        G(X + 1, Y - 1, 0x90B0E0, 0.25f); Put(X, Y + 1, ghostFace > 0 ? "(''" : "'')", 0xA8C0E8); Put(X, Y - 1, " ) ", 0x88A0D0);
    }
}
