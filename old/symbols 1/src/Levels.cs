// Six hand-made chapters. Horizontal ones are built left to right from sections;
// vertical ones are carved out with boxes. Units are tiles (4 pixels).
using System;
using System.Collections.Generic;

public sealed class Builder
{
    const int MAXW = 340;
    public Level lv = new Level();
    char[] g; int H, cx = 2;
    List<Pt> bs = new List<Pt>(), cs = new List<Pt>();

    public Builder(int number, string name, int h, char fill)
    {
        lv.number = number; lv.name = name; H = h;
        g = new char[MAXW * h];
        for (int i = 0; i < g.Length; i++) g[i] = fill;
    }
    public void Set(int x, int y, char c) { g[y * MAXW + x] = c; }
    public void Box(int x, int y, int w, int h, char c)
    {
        for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) Set(i, j, c);
    }
    // Open space between ceiling and floor rows; returns its left edge.
    public int Sec(int w, int ceil, int floor) { Box(cx, ceil, w, floor - ceil, '.'); cx += w; return cx - w; }
    public int Pit(int w, int ceil, int surface, char hazard)
    {
        Box(cx, ceil, w, surface - ceil, '.');
        Box(cx, surface, w, hazard == '~' ? H - surface - 1 : 1, hazard);
        cx += w; return cx - w;
    }
    public void Start(int x, int y) { lv.start = new Pt(x, y); }
    public void Beacon(int x, int y) { lv.beacon = new Pt(x, y); }
    public void Lantern(int x, int y) { lv.lanterns.Add(new Pt(x, y)); }
    public void Shard(int x, int y) { lv.shards.Add(new Pt(x, y)); }
    public void Chill(int x, int y) { lv.chills.Add(new Pt(x, y)); }
    public void Say(int x, int y, int w, int h, string s) { Story t = new Story(); t.x = x; t.y = y; t.w = w; t.h = h; t.text = s; lv.story.Add(t); }
    public void Say(int x, string s) { Say(x, 0, 6, H, s); }
    public void Mover(int x0, int y0, int x1, int y1, int w, float period, float phase)
    {
        Mover m = new Mover();
        m.x0 = x0 * 4; m.y0 = y0 * 4; m.x1 = x1 * 4; m.y1 = y1 * 4; m.w = w * 4; m.period = period; m.phase = phase;
        lv.movers.Add(m);
    }
    public void Drip(int x, float period, float phase, int fromY)
    {
        int y = fromY; while (y < H && g[y * MAXW + x] != '#' && g[y * MAXW + x] != '~') y++;
        Drip d = new Drip(); d.x = x * 4 + 2; d.y0 = fromY * 4 + 1; d.y1 = y * 4; d.period = period; d.phase = phase;
        lv.drips.Add(d);
    }
    public Level Done(int width)
    {
        int W = width > 0 ? width : cx + 2;
        lv.W = W; lv.H = H; lv.m = new char[W * H]; lv.idx = new int[W * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                char c = g[y * MAXW + x];
                lv.m[y * W + x] = c;
                if (c == 'B') { lv.idx[y * W + x] = bs.Count; bs.Add(new Pt(x, y)); }
                if (c == 'C') { lv.idx[y * W + x] = cs.Count; cs.Add(new Pt(x, y)); }
            }
        lv.brambles = bs.ToArray(); lv.crumbles = cs.ToArray(); lv.nBramble = bs.Count; lv.nCrumble = cs.Count;
        return lv;
    }
}

public static class Levels
{
    public const int Count = 6;
    public static readonly string[] Names = { "THE HOLLOW", "ROOTWORKS", "THE DROWNED CHOIR", "GALE STAIR", "THE FROST COURT", "THE COLD SUN" };

    public static Level Make(int n)
    {
        switch (n)
        {
            case 0: return Hollow();
            case 1: return Roots();
            case 2: return Choir();
            case 3: return Gale();
            case 4: return Frost();
            default: return Sun();
        }
    }

    static Level Hollow()
    {
        Builder b = new Builder(0, Names[0], 27, '#'); int s;
        s = b.Sec(14, 10, 19); b.Start(s + 3, 18);
        b.Say(s, "There you are, little one. You fell such a long way.");
        b.Sec(5, 10, 17); b.Sec(5, 9, 15);
        s = b.Sec(12, 8, 19); b.Lantern(s + 7, 18);
        b.Say(s + 1, "That is a lantern. It remembers the sun. Stand close, and it will warm you.");
        b.Box(s, 12, 3, 1, '='); b.Box(s + 4, 9, 3, 1, '='); b.Box(s + 3, 4, 5, 5, '.'); b.Box(s + 4, 9, 3, 1, '='); b.Shard(s + 5, 6);
        s = b.Pit(4, 8, 22, '^');
        s = b.Sec(10, 8, 19); b.Say(s, "Away from the lanterns you lose warmth. We all do. Keep moving.");
        b.Sec(4, 7, 16); b.Sec(4, 5, 13); s = b.Sec(9, 4, 10);
        s = b.Sec(13, 4, 19); b.Box(s, 16, 2, 1, '='); b.Box(s + 1, 13, 3, 1, '='); b.Box(s + 7, 10, 3, 1, '='); b.Shard(s + 8, 8);
        s = b.Sec(10, 11, 19); b.Lantern(s + 4, 18);
        b.Say(s + 3, "You can burn brighter, for a moment. Press X to FLARE. It costs warmth. Most good things do.");
        s = b.Pit(9, 9, 23, '^');
        s = b.Sec(8, 9, 19); b.Say(s, "Well burned. Hold a direction to choose where you flare. Even up.");
        b.Pit(5, 13, 20, '~'); b.Sec(5, 13, 19); s = b.Pit(8, 11, 20, '~'); b.Box(s + 3, 7, 2, 4, '.'); b.Shard(s + 3, 11);
        s = b.Sec(10, 9, 19); b.Lantern(s + 4, 18);
        b.Sec(4, 8, 16); b.Sec(4, 6, 13); s = b.Sec(24, 3, 13); b.Say(s, "There is the beacon. Go and wake it up.");
        b.Beacon(s + 15, 12);
        return b.Done(0);
    }

    static Level Roots()
    {
        Builder b = new Builder(1, Names[1], 28, '#'); int s;
        s = b.Sec(14, 11, 20); b.Start(s + 3, 19);
        b.Say(s, "These roots used to drink sunlight. Now they only remember being thirsty.");
        s = b.Sec(3, 11, 20); b.Box(s, 11, 3, 9, 'B'); b.Say(s - 5, "Brambles. Flare, and they burn.");
        s = b.Sec(9, 10, 20); b.Lantern(s + 5, 19);
        s = b.Sec(6, 14, 20); b.Box(s, 14, 6, 6, 'B');
        s = b.Sec(4, 9, 20);
        s = b.Pit(12, 9, 24, '^'); b.Box(s + 2, 20, 8, 1, 'B'); b.Say(s - 3, "Careful. Not everything in your way should burn.");
        s = b.Sec(9, 9, 20); b.Lantern(s + 4, 19);
        s = b.Sec(14, 3, 20);
        b.Box(s + 1, 17, 4, 1, '='); b.Box(s + 7, 15, 4, 1, '='); b.Box(s + 2, 12, 4, 1, '='); b.Box(s + 8, 10, 4, 1, '=');
        b.Box(s, 7, 3, 1, '='); b.Shard(s + 1, 5);
        s = b.Sec(12, 3, 9); b.Chill(s + 8, 6);
        b.Say(s - 3, 0, 8, 14, "That pale thing is the Cold. It is not angry. It is only hungry. Flare straight through it.");
        s = b.Pit(18, 3, 24, '^'); b.Box(s + 3, 10, 4, 1, '='); b.Chill(s + 10, 7); b.Box(s + 12, 10, 4, 1, '=');
        s = b.Sec(10, 4, 12); b.Lantern(s + 5, 11); b.Say(s + 1, "You keep looking over your shoulder. Is it me you are afraid of?");
        s = b.Sec(13, 4, 21); b.Box(s, 16, 13, 5, 'B'); b.Shard(s + 6, 19);
        s = b.Sec(7, 16, 21); b.Box(s + 2, 16, 3, 5, 'B');
        s = b.Pit(13, 10, 23, '~'); b.Box(s + 3, 20, 3, 1, 'B'); b.Box(s + 8, 20, 3, 1, 'B'); b.Shard(s + 7, 13);
        s = b.Sec(10, 10, 20); b.Lantern(s + 3, 19); b.Chill(s + 9, 16);
        b.Sec(4, 9, 17); b.Sec(4, 7, 14); s = b.Sec(24, 4, 14); b.Beacon(s + 15, 13);
        b.Say(s, "I could tell you I am a friend. But you should decide that for yourself.");
        return b.Done(0);
    }

    static Level Choir()
    {
        Builder b = new Builder(2, Names[2], 28, '#'); int s;
        s = b.Sec(14, 8, 20); b.Start(s + 3, 19);
        b.Say(s, "People sang here on the longest night, so the dark would not feel lonely.");
        s = b.Pit(16, 7, 22, '~'); b.Mover(s + 1, 20, s + 11, 20, 4, 6.5f, 0); b.Say(s - 3, "Water will put you out. Do not trust it, however softly it sings.");
        s = b.Sec(9, 8, 20); b.Lantern(s + 4, 19); b.Say(s + 1, "It worked, you know. The singing.");
        s = b.Sec(20, 13, 20); b.Drip(s + 3, 2.4f, 0, 13); b.Drip(s + 8, 2.4f, 0.8f, 13); b.Drip(s + 13, 2.4f, 1.6f, 13); b.Drip(s + 17, 2.4f, 0.4f, 13);
        s = b.Pit(24, 4, 22, '~');
        b.Mover(s + 3, 20, s + 3, 10, 4, 7, 0); b.Mover(s + 10, 13, s + 16, 13, 4, 6, 0.25f); b.Shard(s + 9, 6);
        s = b.Sec(10, 5, 15); b.Lantern(s + 5, 14);
        b.Say(s + 1, "Every lantern you light, I have to take a step back. I do not mind.");
        b.Pit(4, 5, 22, '~'); b.Sec(2, 5, 16); b.Pit(5, 5, 22, '~'); s = b.Sec(2, 5, 15); b.Chill(s - 2, 11);
        s = b.Pit(6, 5, 22, '~'); b.Sec(3, 5, 17); s = b.Pit(8, 5, 22, '~'); b.Chill(s + 4, 13); b.Shard(s + 4, 18);
        s = b.Sec(10, 8, 20); b.Lantern(s + 4, 19);
        s = b.Sec(12, 3, 20); b.Mover(s + 3, 19, s + 3, 9, 4, 8, 0); b.Box(s + 9, 14, 3, 1, '='); b.Drip(s + 2, 2.2f, 0, 3);
        s = b.Sec(10, 3, 8); b.Lantern(s + 5, 7);
        b.Say(s, 0, 6, 12, "Some of these stones are tired. They will hold you, but not for long.");
        s = b.Pit(24, 3, 22, '~'); b.Box(s + 3, 9, 3, 1, 'C'); b.Box(s + 9, 10, 3, 1, 'C'); b.Box(s + 14, 8, 3, 1, 'C'); b.Box(s + 19, 10, 3, 1, 'C'); b.Shard(s + 15, 4);
        s = b.Sec(24, 3, 12); b.Beacon(s + 15, 11);
        b.Say(s, "Listen. When it wakes, you can almost hear them again.");
        return b.Done(0);
    }

    static Level Gale()
    {
        Builder b = new Builder(3, Names[3], 92, '.');
        b.lv.openSky = true;
        const int W = 46;
        b.Box(0, 0, 2, 92, '#'); b.Box(W - 2, 0, 2, 92, '#'); b.Box(0, 86, W, 6, '#');
        b.Start(5, 85); b.Lantern(12, 85);
        b.Say(2, 78, 16, 10, "The wind here only goes up. Let it carry you.");
        b.Box(19, 66, 5, 20, '|'); b.Box(26, 68, 18, 3, '#'); b.Lantern(37, 67);
        b.Box(33, 78, 9, 1, '='); b.Box(28, 82, 4, 1, '='); b.Shard(40, 76);
        b.Say(30, 58, 14, 10, "Do you know why the sun went out? Nobody stole it. That is only what people say.");
        b.Box(20, 66, 4, 1, 'C'); b.Box(13, 64, 4, 1, 'C'); b.Box(12, 60, 3, 1, 'C'); b.Box(2, 57, 8, 3, '#'); b.Lantern(5, 56);
        b.Box(15, 59, 3, 1, '^'); b.Box(15, 60, 3, 1, '#');
        b.Say(2, 50, 8, 8, "It gave, and gave, and gave. And in all that time no one gave any back.");
        b.Box(11, 42, 4, 17, '|'); b.Box(17, 44, 12, 3, '#'); b.Chill(24, 40); b.Box(2, 48, 5, 1, '='); b.Shard(3, 46);
        b.Box(33, 42, 4, 1, '='); b.Box(39, 40, 5, 3, '#'); b.Lantern(42, 39);
        b.Box(22, 26, 22, 13, '<');
        b.Box(33, 37, 4, 1, '='); b.Box(38, 34, 4, 1, '='); b.Box(31, 31, 4, 1, '='); b.Box(37, 28, 4, 1, '='); b.Shard(43, 30);
        b.Say(30, 24, 14, 18, "It pushes at everyone the same. It is nothing you did.");
        b.Box(17, 26, 12, 3, '#'); b.Lantern(20, 25); b.Box(24, 25, 2, 1, '^');
        b.Box(4, 27, 4, 1, 'C'); b.Box(10, 26, 4, 1, 'C'); b.Box(4, 11, 4, 14, '|'); b.Chill(12, 18);
        b.Box(11, 12, 26, 3, '#'); b.Beacon(28, 11);
        b.Say(11, 4, 10, 9, "Look how high you are. Most fires never see this.");
        return b.Done(W);
    }

    static Level Frost()
    {
        Builder b = new Builder(4, Names[4], 30, '#'); int s;
        s = b.Sec(14, 10, 21); b.Start(s + 3, 20);
        b.Say(s, "You will have worked out who I am by now.");
        s = b.Pit(16, 7, 25, '^'); b.Chill(s + 6, 17); b.Chill(s + 11, 16);
        b.Say(s - 4, "Melt the Cold in mid-air, and you can flare again at once.");
        s = b.Sec(9, 8, 20); b.Lantern(s + 5, 19); b.Say(s + 1, "I am the Dark. I was here before anything. I am not your enemy.");
        s = b.Sec(12, 14, 20); b.Box(s + 4, 14, 2, 2, 'v'); b.Set(s + 8, 19, '^'); b.Set(s + 9, 19, '^'); b.Box(s + 4, 14, 2, 1, '#'); b.Box(s + 4, 15, 2, 1, 'v');
        s = b.Pit(18, 5, 25, '^'); b.Box(s + 3, 18, 3, 1, 'C'); b.Box(s + 8, 16, 3, 1, 'C'); b.Box(s + 13, 14, 3, 1, 'C'); b.Chill(s + 9, 11); b.Shard(s + 9, 7);
        s = b.Sec(10, 5, 14); b.Lantern(s + 5, 13);
        b.Say(s + 1, "When the sun fell asleep, I held its place for it. The Cold crept in behind me.");
        s = b.Sec(8, 5, 22); b.Box(s + 2, 8, 6, 14, '|'); b.Box(s, 21, 2, 1, '^'); b.Box(s + 2, 21, 6, 1, '^');
        s = b.Sec(9, 4, 9); b.Chill(s + 6, 6);
        s = b.Pit(22, 3, 25, '^'); b.Mover(s + 2, 10, s + 8, 12, 4, 6, 0); b.Mover(s + 13, 12, s + 18, 9, 4, 6, 0.5f); b.Chill(s + 11, 8); b.Shard(s + 11, 17); b.Box(s + 10, 19, 3, 1, 'C');
        b.Box(s + 6, 21, 3, 1, 'C'); b.Box(s + 15, 15, 3, 1, 'C');
        s = b.Sec(10, 6, 12); b.Lantern(s + 5, 11); b.Say(s + 1, "I was so tired, little one. It is hard work, being blamed.");
        s = b.Sec(14, 6, 21); b.Box(s + 5, 6, 3, 15, 'B'); b.Chill(s + 11, 14);
        s = b.Sec(9, 15, 21); b.Box(s + 6, 15, 2, 6, 'B');
        s = b.Pit(24, 8, 25, '^'); b.Chill(s + 6, 16); b.Chill(s + 11, 15); b.Chill(s + 16, 16); b.Box(s + 19, 19, 3, 1, 'C'); b.Shard(s + 11, 11);
        s = b.Sec(10, 9, 20); b.Lantern(s + 4, 19);
        b.Sec(4, 8, 17); b.Sec(4, 6, 14); s = b.Sec(24, 3, 14); b.Beacon(s + 15, 13);
        b.Say(s, "One more. The big one. I will be right beside you. I always am.");
        return b.Done(0);
    }

    static Level Sun()
    {
        Builder b = new Builder(5, Names[5], 132, '.');
        b.lv.openSky = true; b.lv.chase = true;
        const int W = 44;
        b.Box(0, 0, 2, 132, '#'); b.Box(W - 2, 0, 2, 132, '#'); b.Box(0, 126, W, 6, '#');
        b.Start(5, 125); b.Lantern(13, 125);
        b.Say(2, 119, 20, 8, "That is the sun, up there. It has gone cold. And that thing waking under you is not me.");
        b.Say(2, 108, 40, 10, "That is the Cold. RUN.");
        // first climb: plain jumps
        b.Box(20, 123, 5, 1, '='); b.Box(27, 120, 5, 1, '='); b.Box(34, 117, 6, 1, '='); b.Box(26, 114, 5, 1, '='); b.Box(18, 111, 5, 1, '=');
        b.Box(10, 108, 5, 1, '='); b.Box(3, 105, 5, 1, '='); b.Box(11, 102, 5, 1, '='); b.Box(18, 99, 14, 2, '#'); b.Lantern(27, 98);
        b.Shard(3, 101);
        // second: wind and tired stones
        b.Box(35, 80, 5, 19, '|'); b.Box(27, 81, 6, 1, '='); b.Box(20, 79, 4, 1, 'C'); b.Box(13, 77, 4, 1, 'C'); b.Box(6, 75, 4, 1, 'C');
        b.Box(12, 72, 4, 1, '='); b.Box(18, 70, 12, 2, '#'); b.Lantern(24, 69); b.Chill(12, 80); b.Shard(39, 75); b.Box(36, 77, 5, 1, '=');
        b.Say(2, 60, 40, 12, "Higher. I can hold it back a little. Not for long.");
        // third: brambles and the Cold's children
        b.Box(33, 67, 5, 1, '='); b.Box(36, 64, 5, 1, '='); b.Box(28, 61, 5, 1, '='); b.Box(2, 57, 27, 2, '#'); b.Box(33, 57, 9, 2, '#'); b.Box(29, 57, 4, 2, 'B');
        b.Chill(20, 52); b.Box(22, 54, 5, 1, '='); b.Box(14, 51, 5, 1, '='); b.Box(6, 48, 5, 1, '='); b.Box(13, 45, 5, 1, '='); b.Box(20, 43, 12, 2, '#'); b.Lantern(28, 42);
        b.Shard(4, 44);
        // last: everything at once
        b.Box(35, 40, 4, 1, 'C'); b.Box(37, 37, 4, 1, 'C'); b.Box(30, 34, 4, 1, 'C'); b.Chill(24, 32); b.Box(20, 32, 4, 1, 'C');
        b.Box(8, 14, 5, 20, '|'); b.Box(14, 30, 4, 1, 'C');
        b.Say(2, 18, 40, 14, "Every lantern in the world is awake because of you. There is only one left.");
        b.Box(15, 17, 14, 2, '#'); b.Lantern(18, 16);
        b.Say(14, 8, 10, 9, "Go on, little one. I will move aside.");
        b.Beacon(26, 12);
        return b.Done(W);
    }
}
