// Drawing for powers, friends and clothes in the terminal version. The HD version has its own drawing but shares these settings.
using System;
using System.Collections.Generic;

public partial class Renderer
{
    public int flame, hat, flame2 = 1;                                  // what the first and second player wear
    public float px2, py2;                                              // where the second player is drawn
    public bool mothOn, friendOn; public float mothX, mothY, friendX, friendY; public int friendFace = 1;
    public bool Posing; // in the wardrobe the spark stands still beside the list
    public float ringX, ringY, ringT = 9;                               // the wave of a burst

    static readonly string[] HatSymbols = { "", "*", "/^\\", "o##", "[#]", "vVv" };

    void Hat(int X, int Y, int which)
    {
        if (which == 0) return; Outfit o = Wardrobe.Hats[which]; int[] c = { o.core, o.mid, o.tip }; pen = '\0';
        if (which == 1) { E(X + 1, Y - 2, o.core); E(X, Y - 2, o.mid); E(X + 2, Y - 2, o.mid); E(X + 1, Y - 3, o.mid); }
        else if (which == 5) { for (int x = 0; x < 3; x++) { E(X + x, Y - 1, o.mid); E(X + x, Y - 2, x == 1 ? o.core : o.mid); } }
        else { for (int x = 0; x < 3; x++) E(X + x, Y - 1, which == 3 ? o.tip : o.mid); E(X + 1, Y - 2, o.mid); E(X + 1, Y - 3, which == 2 ? o.tip : which == 3 ? o.core : o.mid); if (which == 4) { E(X, Y - 2, o.mid); E(X + 2, Y - 2, o.mid); E(X - 1, Y - 1, o.tip); E(X + 3, Y - 1, o.tip); } }
        string s = HatSymbols[which]; Put(X + (3 - s.Length) / 2, Y - 2, s, which == 4 ? 0xC8B8E0 : o.mid);
    }

    void FoundLit(World w, float t)
    {
        foreach (Pt h in lv.hooks)
        {
            int X = h.x * T + 2, Y = h.y * T; pen = '|'; for (int y = -10; y < -1; y++) A(X, Y + y, 0x7A6C68);
            pen = '='; for (int x = -2; x <= 2; x++) A(X + x, Y - 1, 0xB09870); pen = '['; for (int y = 0; y < 4; y++) { A(X - 2, Y + y, 0xB09870); } pen = ']'; for (int y = 0; y < 4; y++) A(X + 2, Y + y, 0xB09870); pen = '='; for (int x = -2; x <= 2; x++) A(X + x, Y + 4, 0xB09870);
        }
        if (lv.keeper == null) return;
        {
            int X = lv.keeper.x * T, Y = lv.keeper.y * T + 3; bool l = false; pen = '\0';
            for (int y = 0; y < 6; y++) for (int x = -(y > 3 ? 2 : 1); x <= (y > 3 ? 2 : 1) - 0; x++) A(X + 2 + x, Y - 5 + y, Mix(0x7A6A92, 0x4A3E60, y / 6f)); // a long coat
            for (int x = -1; x <= 1; x++) for (int y = 0; y < 3; y++) A(X + 2 + x, Y - 8 + y, y == 0 ? 0x5A4A70 : 0xE8C8A8); for (int x = -2; x <= 2; x++) A(X + 2 + x, Y - 9, 0x5A4A70);
            Put(X + 1, Y - 7, l ? "''\"" : "\"''", 0x302028); Put(X + 1, Y - 5, "\\w/", 0xE8E8F0); Put(X + 5, Y - 5, "[*]", 0xFFD070); Put(X, Y - 2, "/###\\", 0x8A7AA8);
        }
    }

    static readonly int[] GiftColour = { 0xFFB050, 0x70C8FF, 0xD0A060, 0xFF7050, 0xE8E0C0, 0xB0D8FF };
    static readonly string[] GiftSymbols = { "(o)", "(#)", "@~~", "*X*", "}{", "(oo)" };
    protected static int KindIndex(int bit) { int i = 0; while (bit > 1) { bit >>= 1; i++; } return i; }
    protected bool GiftThere(World w, int i) { return !w.noGifts && (w.giftMask >> i & 1) == 0 && (w.powers & lv.gifts[i].kind) == 0; }

    void FoundGlow(World w, float px, float py, float t)
    {
        foreach (Pt h in lv.hooks) { int X = h.x * T + 2, Y = h.y * T; pen = '*'; for (int y = 0; y < 4; y++) for (int x = -1; x <= 1; x++) E(X + x, Y + y, y < 1 ? 0xFFC868 : 0xFFF0C0); }
        for (int i = 0; i < lv.gifts.Count; i++)
        {
            if (!GiftThere(w, i)) continue; int k = KindIndex(lv.gifts[i].kind), X = lv.gifts[i].x * T + 2, Y = lv.gifts[i].y * T + (int)Math.Round(Math.Sin(t * 2) * 1.2) - (k == 5 ? 0 : 2), c = GiftColour[k]; pen = '\0';
            for (int y = -5; y <= 5; y++) for (int x = -6; x <= 6; x++) { float d = (float)Math.Sqrt(x * x + y * y); if (d < 6) G(X + x, Y + y, c, (1 - d / 6) * 0.45f); }
            for (int y = -1; y <= 2; y++) for (int x = -1; x <= 1; x++) E(X + x, Y + y, Mix(c, 0xFFFFFF, y < 1 ? 0.5f : 0.1f)); Put(X - GiftSymbols[k].Length / 2, Y, GiftSymbols[k], 0xFFFFFF);
            if (k == 5 && w.giftT > 0.05f) { int n = (int)(w.giftT / 1.6f * 8); Put(X - 4, Y - 6, new string('=', Math.Min(8, n)).PadRight(8, '-'), 0xFFD890); }
        }
        if (!w.gold) foreach (Pt g in lv.golds)
            {
                int X = g.x * T + 2, Y = g.y * T + 1 + (int)Math.Round(Math.Sin(t * 2.2) * 1.2); pen = '\0'; for (int y = -3; y <= 3; y++) for (int x = -3; x <= 3; x++) { int m = Math.Abs(x) + Math.Abs(y); if (m <= 3) E(X + x, Y + y, m == 0 ? 0xFFFFFF : m < 3 ? 0xFFE890 : 0xF0A830); else G(X + x, Y + y, 0xFFC040, 0.3f); }
                Put(X - 1, Y, "<$>", 0x6A3800);
            }
        Bodies(w, px, py, t); if (w.guest != null && !w.guest.dead) Bodies(w.guest, px2, py2, t);
        if (friendOn) { int X = (int)friendX, Y = (int)friendY; pen = '\0'; for (int y = -1; y <= 2; y++) for (int x = -1; x <= 1; x++) G(X + x, Y + y, 0xA8D8FF, 0.75f); Put(X - 1, Y, friendFace > 0 ? "(''" : "'')", 0xE8F8FF); Put(X - 1, Y + 2, (int)(t * 5) % 2 == 0 ? "'v'" : "v'v", 0x90B8F0); }
        if (mothOn) { int X = (int)Math.Floor(mothX), Y = (int)Math.Floor(mothY); bool open = (int)(t * 11) % 2 == 0; pen = '\0'; E(X, Y, 0xF8F0D0); E(X - 1, Y, 0xE0D0A0); E(X + 1, Y, 0xE0D0A0); if (open) { E(X - 1, Y - 1, 0xE0D0A0); E(X + 1, Y - 1, 0xE0D0A0); } Put(X - 1, Y, open ? "}o{" : ")|(", 0x604020); }
        if (ringT < 0.45f) { float r = ringT / 0.45f * World.BURST_R; for (int a = 0; a < 96; a++) { float an = a * 0.06545f; pen = '*'; G((int)(ringX + Math.Cos(an) * r), (int)(ringY + Math.Sin(an) * r), 0xFFD080, 1 - ringT / 0.45f); } }
    }

    // what hangs around a player: embers in flight, the shield, the rope, a growing charge
    void Bodies(World w, float x, float y, float t)
    {
        foreach (Ember e in w.embers) if (e.on) { int X = (int)Math.Floor(e.x), Y = (int)Math.Floor(e.y); pen = '\0'; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) E(X + a, Y + b, a == 0 && b == 0 ? 0xFFFFE8 : 0xFFA040); Put(X, Y, "o", 0x502000); }
        if (w.dead) return; float cx = x + 1.5f, cy = y + 2.5f;
        if (w.shield) for (int a = 0; a < 48; a++) { float an = a * 0.1309f, r = 7 + (w.blockT < 0.2f ? 1 : 0); pen = Math.Abs(Math.Cos(an)) > 0.8 ? (Math.Cos(an) > 0 ? ')' : '(') : '-'; int X = (int)Math.Floor(cx + Math.Cos(an) * r), Y = (int)Math.Floor(cy + Math.Sin(an) * r * 0.95f); G(X, Y, w.blockT < 0.2f ? 0xFFFFFF : 0x80D0FF, 0.8f); if (((a + (int)(t * 10)) & 3) == 0) E(X, Y, 0xC8F0FF); }
        if (w.roped) { float dx = w.ropeX - cx, dy = w.ropeY - cy; int n = (int)Math.Max(Math.Abs(dx), Math.Abs(dy)); pen = Math.Abs(dx) < Math.Abs(dy) * 0.4f ? '|' : dx > 0 == dy > 0 ? '\\' : '/'; for (int i = 2; i < n; i++) E((int)(cx + dx * i / n), (int)(cy + dy * i / n), i % 3 == 0 ? 0xFFF0C0 : 0xE0A860); }
        if (w.charge > 0.12f) { float k = Math.Min(1, w.charge / World.CHARGE), r = 9 - 5 * k; for (int a = 0; a < 10; a++) { float an = a * 0.6283f + t * 6; pen = '*'; int X = (int)(cx + Math.Cos(an) * r), Y = (int)(cy + Math.Sin(an) * r); E(X, Y, w.charged ? 0xFFFFFF : 0xFFC060); } }
    }

    void FoundLights(World w)
    {
        foreach (Pt h in lv.hooks) Light(w, h.x * T + 2, h.y * T + 2, 30, 0.95f, 0.66f, 0.34f, true);
        if (lv.keeper != null) Light(w, lv.keeper.x * T + 7, lv.keeper.y * T, 22, 0.8f, 0.55f, 0.28f, false);
        for (int i = 0; i < lv.gifts.Count; i++) if (GiftThere(w, i)) Light(w, lv.gifts[i].x * T + 2, lv.gifts[i].y * T, 20, 0.6f, 0.55f, 0.5f, false);
        if (!w.gold) foreach (Pt g in lv.golds) Light(w, g.x * T + 2, g.y * T + 2, 20, 0.9f, 0.68f, 0.25f, true);
        foreach (Ember e in w.embers) if (e.on) Light(w, e.x, e.y, 20, 1.0f, 0.55f, 0.2f, true);
        World g2 = w.guest; if (g2 == null) return; foreach (Ember e in g2.embers) if (e.on) Light(w, e.x, e.y, 20, 1.0f, 0.55f, 0.2f, true);
        if (g2.dead || w.done) return; float k = g2.heat / 100, f = Math.Max(0, g2.dashCd / 0.32f); int c = Wardrobe.Mid(flame2, 0);
        Light(w, px2 + 1.5f, py2 + 2, 17 + 27 * k + f * 14, 0.4f + (c >> 16 & 255) / 255f * (0.9f + f), 0.4f + (c >> 8 & 255) / 255f * (0.55f + f * 0.6f), 0.25f + (c & 255) / 255f * (0.4f + f * 0.4f), true);
    }
}
