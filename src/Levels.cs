// Six hand-made chapters. Horizontal ones are built left to right from sections;
// vertical ones are carved out with boxes. Units are tiles (4 pixels).
using System;
using System.Collections.Generic;

public sealed class Builder
{
    const int MAXW = 460;
    public Level lv = new Level(); public int Off; // rows added above everything that was placed so far
    char[] g; int H, cx = 2;
    List<Pt> bs = new List<Pt>(), cs = new List<Pt>();

    public Builder(int number, string name, int h, char fill)
    {
        lv.number = number; lv.name = name; H = h;
        g = new char[MAXW * h];
        for (int i = 0; i < g.Length; i++) g[i] = fill;
    }
    readonly Dictionary<int, int> member = new Dictionary<int, int>();
    public void Set(int x, int y, char c) { g[(y + Off) * MAXW + x] = c; }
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
    public void Start(int x, int y) { lv.start = new Pt(x, y + Off); }
    public void Beacon(int x, int y) { lv.beacon = new Pt(x, y + Off); }
    public void Lantern(int x, int y) { lv.lanterns.Add(new Pt(x, y + Off)); }
    public void Shard(int x, int y) { lv.shards.Add(new Pt(x, y + Off)); }
    public void Chill(int x, int y) { lv.chills.Add(new Pt(x, y + Off)); }
    public void Say(int x, int y, int w, int h, string s) { Story t = new Story(); t.x = x; t.y = y + Off; t.w = w; t.h = h; t.text = s; lv.story.Add(t); }
    public void Star(int x, int y) { lv.stars.Add(new Pt(x, y + Off)); }
    public void Gift(int x, int y, int kind) { Gift t = new Gift(); t.x = x; t.y = y + Off; t.kind = kind; lv.gifts.Add(t); }
    public void Gold(int x, int y) { lv.golds.Add(new Pt(x, y + Off)); }
    public void Hook(int x, int y) { lv.hooks.Add(new Pt(x, y + Off)); }
    public void Keep(int x, int y, params string[] lines) { Keeper k = new Keeper(); k.x = x; k.y = y + Off; k.lines = lines; lv.keeper = k; }
    public void Mark(int x, int y) { lv.marks.Add(new Pt(x, y + Off)); }
    public void Puff(int x, int y, int w) { Box(x, y, w, 1, 'O'); }
    public void Pillar(int x, int y, int w) { Box(x, y, w, H - Off - y, '#'); }
    public void Ice(int x, int y, int w) { Box(x, y, w, 1, 'i'); }
    // A fuse runs along a line of tiles, leaving everything that is already solid alone.
    public void Fuse(int x0, int y0, int x1, int y1)
    {
        int dx = Math.Sign(x1 - x0), dy = Math.Sign(y1 - y0), x = x0, y = y0;
        while (true) { if (g[(y + Off) * MAXW + x] == '.') Set(x, y, 'f'); if (x == x1 && y == y1) break; x += dx; y += dy; }
    }
    public int Gate(char kind) { Gate t = new Gate(); t.kind = kind; lv.gates.Add(t); return lv.gates.Count - 1; }
    public void Part(int gate, int x, int y, int w, int h)
    {
        Box(x, y, w, h, lv.gates[gate].kind);
        for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) { member[(j + Off) * MAXW + i] = gate; lv.gates[gate].tiles.Add(new Pt(i, j + Off)); }
    }
    public void Bell(int x, int y, int gate, float hold) { Bell b = new Bell(); b.x = x; b.y = y + Off; b.gate = gate; b.hold = hold; b.order = -1; lv.bells.Add(b); }
    public void Tune(int x, int y, int order, int gate) { Bell b = new Bell(); b.x = x; b.y = y + Off; b.gate = gate; b.order = order; lv.bells.Add(b); lv.tune++; lv.tuneGate = gate; }
    public void Tip(int x, int w, string s) { Story t = new Story(); t.x = x; t.y = 0; t.w = w; t.h = H; t.text = s; lv.tips.Add(t); }
    public void Say(int x, string s) { Say(x, 0, 6, H, s); }
    public void Mover(int x0, int y0, int x1, int y1, int w, float period, float phase)
    {
        Mover m = new Mover();
        m.x0 = x0 * 4; m.y0 = (y0 + Off) * 4; m.x1 = x1 * 4; m.y1 = (y1 + Off) * 4; m.w = w * 4; m.period = period; m.phase = phase;
        lv.movers.Add(m);
    }
    public void Drip(int x, float period, float phase, int fromY)
    {
        fromY += Off; int y = fromY; while (y < H && g[y * MAXW + x] != '#' && g[y * MAXW + x] != '~') y++;
        Drip d = new Drip(); d.x = x * 4 + 2; d.y0 = fromY * 4 + 1; d.y1 = y * 4; d.period = period; d.phase = phase;
        lv.drips.Add(d);
    }
    public Level Done(int width)
    {
        List<Pt> fs = new List<Pt>(), ix = new List<Pt>(), ps = new List<Pt>();
        int W = width > 0 ? width : cx + 2;
        lv.W = W; lv.H = H; lv.m = new char[W * H]; lv.idx = new int[W * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                char c = g[y * MAXW + x];
                lv.m[y * W + x] = c;
                if (c == 'B') { lv.idx[y * W + x] = bs.Count; bs.Add(new Pt(x, y)); }
                if (c == 'f') { lv.idx[y * W + x] = fs.Count; fs.Add(new Pt(x, y)); }
                if (c == 'I') { lv.idx[y * W + x] = ix.Count; ix.Add(new Pt(x, y)); }
                if (c == '~' && y > 0 && lv.m[(y - 1) * W + x] != '~') { lv.idx[y * W + x] = ps.Count; ps.Add(new Pt(x, y)); }
                if (c == 'G' || c == 'H' || c == 'T' || c == 'X') lv.idx[y * W + x] = member[y * MAXW + x];
                if (c == 'C') { lv.idx[y * W + x] = cs.Count; cs.Add(new Pt(x, y)); }
            }
        lv.fuses = fs.ToArray(); lv.ices = ix.ToArray(); lv.nFuse = fs.Count; lv.nIce = ix.Count; lv.pools = ps.ToArray(); lv.nPool = ps.Count; lv.layout = Layout();
        lv.brambles = bs.ToArray(); lv.crumbles = cs.ToArray(); lv.nBramble = bs.Count; lv.nCrumble = cs.Count;
        return lv;
    }
    // A number that changes whenever the chapter does, so old race ghosts are never matched with a new layout.
    int Layout()
    {
        uint h = 2166136261;
        foreach (char c in lv.m) h = unchecked((h ^ c) * 16777619);
        foreach (Pt p in lv.lanterns) h = unchecked((h ^ (uint)(p.x * 1000 + p.y)) * 16777619);
        foreach (Mover m in lv.movers) h = unchecked((h ^ (uint)(m.x0 * 7 + m.y0 * 131 + m.x1 * 17 + m.y1 + m.period * 100)) * 16777619);
        return (int)(h & 0x7FFFFFFF);
    }
}

public sealed class Chapter
{
    public string name, under; public int theme, song; public bool final, secret;
    public Chapter(string n, string u, int t, int s) { name = n; under = u; theme = t; song = s; }
}

public static class Levels
{
    public const int Main = 6, Secret = 6, Count = 7, AllShards = 18;   // six chapters, then the secret one
    public const int TitleSong = 6, EndSong = 7, TitleTheme = 6;
    public static readonly Chapter[] Info = {
        new Chapter("THE HOLLOW", "where the spark fell", 0, 0), new Chapter("ROOTWORKS", "where everything is thirsty", 1, 1), new Chapter("THE DROWNED CHOIR", "where they sang to the dark", 2, 2),
        new Chapter("GALE STAIR", "where the wind goes home", 3, 3), new Chapter("THE FROST COURT", "where the Cold keeps house", 4, 4), new Chapter("THE COLD SUN", "the last lantern in the world", 5, 5) { final = true },
        new Chapter("WHERE THE DARK LIVES", "one evening, some time later", 7, 8) { secret = true } };

    public static Level Make(int n)
    {
        switch (n)
        {
            case 0: return Hollow();
            case 1: return Roots();
            case 2: return Choir();
            case 3: return Gale();
            case 4: return Frost();
            case 5: return Sun();
            default: return Dark();
        }
    }

    static Level Hollow()
    {
        Builder b = new Builder(0, Info[0].name, 30, '#'); int s;
        s = b.Sec(14, 10, 19); b.Start(s + 3, 18);
        b.Say(s, "There you are, little one. You fell such a long way.");
        b.Tip(s, 9, "{move}  walk"); b.Tip(s + 9, 15, "{jump}  jump     hold it to go higher");
        b.Sec(5, 10, 17); b.Sec(5, 9, 15);
        s = b.Sec(12, 8, 19); b.Lantern(s + 7, 18); b.Tip(s, 7, "Thin platforms: jump up through them, {down} + {jump} drops back down"); b.Tip(s + 7, 5, "A lit lantern is where you come back to     {restart}  go back to it");
        b.Say(s + 1, "That is a lantern. It remembers the sun. Stand close, and it will warm you.");
        b.Box(s, 12, 3, 1, '='); b.Box(s + 3, 4, 5, 5, '.'); b.Box(s + 4, 9, 3, 1, '='); b.Shard(s + 5, 6);
        b.Pit(4, 8, 22, '^');
        s = b.Sec(10, 8, 19); b.Say(s, "Away from the lanterns you lose warmth. We all do. Keep moving.");
        // new: puffcaps
        s = b.Sec(9, 7, 19); b.Puff(s + 5, 18, 2); b.Tip(s, 9, "Hold {jump} while you land on it"); b.Say(s - 3, "Puffcaps. They throw you back up. Hold jump as you land, and they throw you higher.");
        s = b.Sec(9, 5, 13);
        s = b.Pit(16, 4, 25, '^'); b.Pillar(s + 4, 19, 2); b.Puff(s + 4, 18, 2); b.Pillar(s + 10, 19, 2); b.Puff(s + 10, 18, 2);
        s = b.Sec(11, 4, 13); b.Lantern(s + 5, 12); b.Gift(s + 9, 12, Power.Moth); b.Say(s + 2, "You bounce very well, for somebody who fell.");
        s = b.Sec(9, 4, 10);
        s = b.Sec(13, 4, 19); b.Box(s, 16, 2, 1, '='); b.Box(s + 1, 13, 3, 1, '='); b.Box(s + 7, 10, 3, 1, '='); b.Shard(s + 8, 8);
        s = b.Sec(10, 11, 19); b.Lantern(s + 4, 18); b.Tip(s + 2, 17, "Jump, then  {flare}  flare across     hold a direction to aim it");
        b.Say(s + 3, "You can burn brighter, for a moment. Press {flare} to FLARE. It costs warmth. Most good things do.");
        b.Pit(9, 9, 23, '^');
        s = b.Sec(10, 9, 19); b.Say(s, "Well burned. Hold a direction to choose where you flare. Even up.");
        // a quick way over the water, for those who bounce and flare upwards
        b.Puff(s + 7, 18, 2); b.Box(s + 6, 3, 4, 7, '.'); b.Box(s + 6, 3, 27, 4, '.'); b.Set(s + 16, 6, '^'); b.Set(s + 17, 6, '^'); b.Set(s + 24, 6, '^'); b.Mark(s + 20, 6);
        b.Pit(5, 13, 20, '~'); b.Sec(5, 13, 19); s = b.Pit(8, 11, 20, '~'); b.Box(s + 3, 8, 2, 3, '.'); b.Shard(s + 3, 11);
        s = b.Sec(12, 9, 19); b.Box(s + 1, 3, 3, 7, '.'); b.Lantern(s + 6, 18);
        s = b.Sec(14, 3, 19); b.Hook(s + 5, 9); b.Box(s + 9, 7, 5, 12, '#'); b.Box(s + 9, 9, 5, 10, '.'); b.Gold(s + 12, 6); // up there, for somebody who can swing
        b.Keep(s + 11, 18, "Oh! A light. A real one. I thought I was the last to look after these.", "I am the lantern keeper. I light them, the Cold blows them out, I light them. It is steady work.", "See that lamp on its hook? With a good rope, a person could swing right up to that ledge. I am too old for it.");
        s = b.Sec(8, 9, 19);
        // the floor gives way behind you
        b.Say(s + 7, "This floor is very old. Whatever happens, do not stop.");
        s = b.Pit(38, 9, 26, '^'); b.Box(s, 19, 38, 1, 'C'); b.Box(s + 10, 19, 2, 1, '.'); b.Box(s + 20, 19, 3, 1, '.'); b.Box(s + 28, 18, 4, 1, 'C'); b.Box(s + 28, 19, 4, 1, '.');
        s = b.Sec(10, 9, 19); b.Lantern(s + 4, 18); b.Say(s, "There. Breathe. I forget that you do not need to.");
        b.Sec(4, 8, 16); b.Sec(4, 6, 13); s = b.Sec(24, 3, 13); b.Say(s, "There is the beacon. Go and wake it up.");
        b.Beacon(s + 15, 12);
        return b.Done(0);
    }

    static Level Roots()
    {
        Builder b = new Builder(1, Info[1].name, 30, '#'); int s;
        s = b.Sec(14, 11, 20); b.Start(s + 3, 19);
        b.Say(s, "These roots used to drink sunlight. Now they only remember being thirsty.");
        s = b.Sec(3, 11, 20); b.Box(s, 11, 3, 9, 'B'); b.Say(s - 5, "Brambles. Flare, and they burn.");
        s = b.Sec(9, 10, 20); b.Lantern(s + 5, 19);
        s = b.Sec(6, 14, 20); b.Box(s, 14, 6, 6, 'B');
        s = b.Sec(4, 9, 20);
        // new: fuse roots
        s = b.Sec(19, 9, 20); int g = b.Gate('G'); b.Part(g, s + 15, 9, 2, 11); b.Fuse(s + 4, 18, s + 4, 13); b.Fuse(s + 4, 13, s + 14, 13);
        b.Say(s - 3, "A dry root, all the way to that gate. Fire will run along it, if somebody lights the end.");
        s = b.Sec(9, 9, 20); b.Lantern(s + 4, 19); b.Say(s, "The gate grows shut again. Roots are patient.");
        s = b.Pit(16, 7, 26, '^'); b.Box(s + 3, 20, 4, 1, '='); b.Box(s + 10, 18, 4, 1, '=');
        int s2 = b.Sec(7, 7, 20); b.Fuse(s - 2, 18, s - 2, 10); b.Fuse(s - 2, 10, s + 18, 10); g = b.Gate('G'); b.Part(g, s2 + 3, 7, 2, 13); b.Box(s + 12, 3, 12, 4, '.'); b.Box(s + 13, 12, 4, 1, '='); b.Mark(s + 19, 6); // or climb over the gate
        s = b.Sec(9, 9, 20); b.Lantern(s + 4, 19); b.Gift(s + 7, 19, Power.Throw);
        s = b.Sec(12, 9, 20); int fl = b.Gate('X'); b.Part(fl, s + 4, 20, 3, 2); b.Box(s + 1, 22, 10, 5, '.'); b.Box(s + 3, 24, 5, 1, '='); b.Gold(s + 9, 25);
        b.Keep(s + 9, 19, "Mind the floor there. It is cracked right through.", "One good burst of heat would open it. I would not know how to do that. I only have a match.", "You burn very politely, you know. Most fires just take things.");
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
        // race your own fire
        s = b.Sec(48, 9, 20); g = b.Gate('G'); b.Part(g, s + 45, 9, 2, 11); b.Fuse(s + 3, 18, s + 3, 11); b.Fuse(s + 3, 11, s + 44, 11);
        b.Say(s - 3, "That is a very long root. You had better be quick.");
        b.Box(s + 10, 18, 2, 2, '#'); b.Box(s + 17, 19, 2, 1, '^'); b.Box(s + 22, 17, 2, 3, '#'); b.Box(s + 24, 19, 4, 1, '^'); b.Box(s + 28, 18, 2, 2, '#'); b.Box(s + 36, 19, 2, 1, '^');
        s = b.Sec(9, 9, 20); b.Lantern(s + 3, 19); b.Say(s, "You raced a fire, and you are the fire. I liked that.");
        b.Sec(4, 9, 17); b.Sec(4, 7, 14); s = b.Sec(24, 4, 14); b.Beacon(s + 15, 13);
        b.Say(s, "I could tell you I am a friend. But you should decide that for yourself.");
        return b.Done(0);
    }

    static Level Choir()
    {
        Builder b = new Builder(2, Info[2].name, 30, '#'); int s;
        s = b.Sec(14, 8, 20); b.Start(s + 3, 19);
        b.Say(s, "People sang here on the longest night, so the dark would not feel lonely.");
        s = b.Pit(16, 7, 22, '~'); b.Mover(s + 1, 20, s + 11, 20, 4, 6.5f, 0); b.Say(s - 3, "Water will put you out. Do not trust it, however softly it sings.");
        s = b.Sec(9, 8, 20); b.Lantern(s + 4, 19); b.Gift(s + 7, 19, Power.Shield); b.Say(s + 1, "It worked, you know. The singing.");
        s = b.Sec(20, 13, 20); b.Drip(s + 3, 2.4f, 0, 13); b.Drip(s + 8, 2.4f, 0.8f, 13); b.Drip(s + 13, 2.4f, 1.6f, 13); b.Drip(s + 17, 2.4f, 0.4f, 13);
        s = b.Pit(24, 4, 22, '~');
        b.Mover(s + 3, 20, s + 3, 10, 4, 7, 0); b.Mover(s + 10, 13, s + 16, 13, 4, 6, 0.25f); b.Shard(s + 9, 6);
        s = b.Sec(10, 5, 15); b.Lantern(s + 5, 14);
        b.Say(s + 1, "Every lantern you light, I have to take a step back. I do not mind.");
        b.Pit(4, 5, 22, '~'); b.Sec(2, 5, 16); b.Pit(5, 5, 22, '~'); s = b.Sec(2, 5, 15); b.Chill(s - 2, 11);
        s = b.Pit(6, 5, 22, '~'); b.Sec(3, 5, 17); s = b.Pit(8, 5, 22, '~'); b.Chill(s + 4, 13); b.Shard(s + 4, 18);
        s = b.Sec(10, 8, 20); b.Lantern(s + 4, 19);
        // new: bells
        s = b.Sec(11, 8, 20); int g = b.Gate('H'); b.Bell(s + 7, 16, g, 6); b.Say(s, "One of their bells. Flare, and it will ring. The stones still remember the song.");
        s = b.Pit(20, 6, 23, '~'); b.Part(g, s + 2, 20, 3, 1); b.Part(g, s + 8, 19, 3, 1); b.Part(g, s + 14, 20, 3, 1); b.Box(s + 5, 13, 2, 1, '='); b.Box(s + 13, 13, 2, 1, '='); b.Mark(s + 13, 12); b.Box(s - 5, 14, 3, 1, '='); b.Box(s - 9, 17, 3, 1, '=');
        s = b.Sec(12, 8, 20); b.Lantern(s + 4, 19); g = b.Gate('T'); b.Bell(s + 9, 16, g, 7); b.Say(s + 5, "This one sang the water away. It always came back.");
        s = b.Sec(18, 8, 27); b.Part(g, s, 21, 18, 6); b.Box(s, 24, 3, 3, '#'); b.Box(s + 15, 24, 3, 3, '#'); b.Box(s + 8, 8, 2, 15, '#');
        s = b.Sec(9, 8, 20); b.Lantern(s + 4, 19);
        // a flooded passage above, far too long to jump
        b.Box(s + 1, 2, 4, 6, '.'); b.Box(s + 1, 17, 3, 1, '='); b.Box(s + 5, 14, 3, 1, '='); b.Box(s + 1, 11, 3, 1, '='); b.Box(s + 2, 8, 3, 1, '='); b.Box(s - 27, 2, 28, 3, '.'); b.Box(s - 23, 5, 24, 2, '~'); b.Gold(s - 26, 4);
        b.Keep(s + 7, 19, "They built that passage before the water came. Nobody has been along it since.", "If only the water would hold still for a moment, eh?", "I used to sing here. Second row, and always a little late.");
        s = b.Sec(22, 7, 20); g = b.Gate('G'); b.Tune(s + 5, 16, 1, g); b.Tune(s + 10, 16, 2, g); b.Tune(s + 15, 16, 0, g); b.Part(g, s + 20, 7, 2, 13);
        b.Say(s, "Three bells, and one way to ring them. Watch which one glows first.");
        s = b.Sec(9, 7, 20); b.Lantern(s + 4, 19); b.Say(s, "Oh. I have not heard that in such a long time.");
        s = b.Sec(14, 7, 20); b.Gift(s + 9, 19, Power.Frost); b.Say(s, "Look. One of the Cold's little ones, all by itself. Go gently. Stay close, and do not flare.");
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
        Builder b = new Builder(3, Info[3].name, 154, '.');
        b.lv.openSky = true;
        const int W = 46;
        b.Box(0, 0, 2, 154, '#'); b.Box(W - 2, 0, 2, 154, '#');
        b.Off = 62; b.Box(0, 86, W, 6, '#');
        b.Start(5, 85); b.Lantern(12, 85);
        b.Say(2, 78, 16, 10, "The wind here only goes up. Let it carry you.");
        b.Box(19, 66, 5, 20, '|'); b.Box(26, 68, 18, 3, '#'); b.Lantern(37, 67);
        int door = b.Gate('G'); b.Box(33, 82, 11, 1, '#'); b.Box(33, 83, 1, 3, 'g'); b.Box(38, 83, 1, 3, '#'); b.Part(door, 40, 82, 2, 1); b.Bell(36, 83, door, 1e9f); b.Gold(42, 85);
        b.Keep(28, 85, "I hung a bell behind that grating, once. Then I lost the key. Story of my life.", "Something small would fit through the bars. Something small and warm.", "The wind here took my hat in the spring. If you see a hat, it is mine. You may borrow it.");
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
        b.Box(11, 12, 26, 3, '#'); b.Lantern(28, 11); b.Gift(33, 11, Power.Rope);
        b.Off = 0;
        // new: turning wind
        b.Box(2, 53, 42, 19, 'w'); b.Say(11, 66, 20, 8, "This wind cannot make up its mind. Wait for it to turn, then go with it.");
        b.Box(37, 71, 5, 1, '='); b.Box(29, 68, 4, 1, '='); b.Box(19, 65, 4, 1, '='); b.Box(9, 62, 4, 1, '='); b.Box(3, 59, 4, 1, '='); b.Box(13, 57, 4, 1, '=');
        b.Hook(25, 63); b.Hook(15, 58); b.Hook(35, 64); b.Box(22, 54, 14, 2, '#'); b.Lantern(31, 53); b.Chill(26, 61);
        // one long storm to the top
        b.Say(22, 46, 14, 9, "The whole storm goes up from here. Do not land. You will not need to.");
        b.Box(14, 53, 4, 1, '='); b.Box(5, 37, 5, 16, '|'); b.Box(13, 28, 5, 16, 'u'); b.Box(21, 20, 5, 16, '|'); b.Box(29, 12, 5, 16, 'u'); b.Chill(19, 33);
        b.Box(36, 13, 8, 3, '#'); b.Beacon(40, 12);
        b.Say(30, 4, 14, 9, "Look how high you are. Most fires never see this.");
        return b.Done(W);
    }

    static Level Frost()
    {
        Builder b = new Builder(4, Info[4].name, 30, '#'); int s;
        s = b.Sec(14, 10, 21); b.Start(s + 3, 20);
        b.Say(s, "You will have worked out who I am by now.");
        s = b.Pit(16, 7, 25, '^'); b.Chill(s + 6, 17); b.Chill(s + 11, 16);
        b.Say(s - 4, "Melt the Cold in mid-air, and you can flare again at once.");
        s = b.Sec(9, 8, 20); b.Lantern(s + 5, 19); b.Say(s + 1, "I am the Dark. I was here before anything. I am not your enemy.");
        // new: ice
        s = b.Sec(17, 8, 20); b.Ice(s + 2, 20, 15); b.Say(s, "Ice. Your feet will want to keep going after you have stopped.");
        b.Pit(6, 8, 25, '^'); s = b.Sec(15, 8, 20); b.Ice(s, 20, 15); b.Box(s + 8, 19, 2, 1, '^');
        s = b.Sec(8, 8, 20); b.Lantern(s + 4, 19);
        s = b.Sec(9, 8, 20); b.Gift(s + 4, 19, Power.Burst);
        s = b.Sec(16, 12, 20); b.Box(s + 3, 12, 2, 8, 'I'); b.Box(s + 9, 12, 3, 8, 'I'); b.Say(s - 3, "A flare will melt this. It does not stay melted.");
        s = b.Pit(16, 7, 25, '^'); b.Box(s + 2, 20, 12, 1, 'I'); b.Say(s - 3, "And think before you flare on it.");
        s = b.Sec(12, 8, 20); b.Box(s + 3, 20, 4, 7, '.'); b.Box(s + 3, 23, 4, 1, '='); b.Box(s + 7, 23, 13, 4, 'z'); b.Box(s + 20, 23, 5, 4, '.'); b.Gold(s + 23, 25);
        b.Keep(s + 9, 19, "Do not go down there without something to hide behind. That is winter's own breath.", "I walked through it once with a dustbin lid. Lost the lid.", "One more chapter to go, by my reckoning. I will light the last lamp for you.");
        s = b.Sec(9, 8, 20); b.Lantern(s + 4, 19);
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
        // the lanterns go out
        s = b.Sec(52, 8, 20); Hunt h = new Hunt(); h.x = s + 4; h.y = 8; h.w = 5; h.h = 12; h.fromX = s - 10; h.fromY = 14; h.until = b.lv.lanterns.Count; b.lv.hunt = h;
        b.Say(s - 2, "Something is wrong. Listen. I did not do that. Do not look back.");
        b.Box(s + 10, 18, 3, 2, '#'); b.Ice(s + 14, 20, 8); b.Box(s + 22, 17, 2, 3, '#'); b.Box(s + 24, 19, 3, 1, '^'); b.Box(s + 27, 17, 3, 3, '#'); b.Box(s + 34, 8, 2, 12, 'I'); b.Box(s + 40, 18, 2, 2, '#'); b.Box(s + 42, 19, 3, 1, '^');
        b.Box(s + 14, 14, 4, 1, '='); b.Box(s + 21, 12, 4, 1, '='); b.Box(s + 28, 12, 4, 1, '='); b.Mark(s + 29, 11); // high and quick
        s = b.Sec(10, 8, 20); b.Lantern(s + 4, 19); b.Say(s, "It is all right. It cannot come in here. Neither can I, quite, but I am close.");
        b.Sec(4, 8, 17); b.Sec(4, 6, 14); s = b.Sec(24, 3, 14); b.Beacon(s + 15, 13);
        b.Say(s, "One more. The big one. I will be right beside you. I always am.");
        return b.Done(0);
    }

    static Level Sun()
    {
        Builder b = new Builder(5, Info[5].name, 154, '.');
        b.lv.openSky = true; b.lv.chase = true;
        const int W = 44;
        b.Box(0, 0, 2, 154, '#'); b.Box(W - 2, 0, 2, 154, '#'); b.Box(0, 126, W, 4, '#'); b.Box(0, 149, W, 5, '#');
        // the Long Winter waits at the bottom
        b.Start(4, 148); b.Lantern(8, 148); b.Keep(6, 148, "This is as far as I go. It is a big one, and I am a small old person with a box of matches.", "Every fire I ever lit was practice for meeting you. Off you go.");
        Arena a = new Arena(); a.x0 = 8; a.x1 = (W - 2) * 4; a.top = 130 * 4; a.floor = 149 * 4; a.wakeX = 12; a.helpers = 3; a.braziers = new Pt[] { new Pt(15, 148), new Pt(24, 148), new Pt(36, 148) }; b.lv.arena = a;
        a.gate = b.Gate('G'); b.Part(a.gate, 19, 126, 6, 4); a.steps = b.Gate('H'); b.Part(a.steps, 20, 142, 4, 1); b.Part(a.steps, 14, 139, 4, 1); b.Part(a.steps, 20, 136, 4, 1); b.Part(a.steps, 26, 133, 4, 1); b.Part(a.steps, 20, 131, 4, 1);
        b.Box(10, 145, 5, 1, '='); b.Box(29, 145, 5, 1, '='); b.Chill(14, 141); b.Chill(22, 142); b.Chill(31, 141);
        b.Say(2, 130, 9, 20, "That is the sun, far up there. It has gone cold. And something is lying in front of the way up.");
        b.Lantern(10, 125);
        b.Say(2, 108, 40, 10, "That is the Cold. RUN.");
        // first climb: plain jumps
        b.Box(20, 123, 5, 1, '='); b.Box(27, 120, 5, 1, '='); b.Box(34, 117, 6, 1, '='); b.Box(26, 114, 5, 1, '='); b.Box(18, 111, 5, 1, '=');
        b.Box(10, 108, 5, 1, '='); b.Box(3, 105, 5, 1, '='); b.Box(11, 102, 5, 1, '='); b.Box(18, 99, 14, 2, '#'); b.Lantern(27, 98);
        b.Shard(3, 101);
        // second: wind and tired stones
        b.Box(35, 80, 5, 19, '|'); b.Box(27, 81, 6, 1, '='); b.Box(20, 79, 4, 1, 'C'); b.Box(13, 77, 4, 1, 'C'); b.Box(6, 75, 4, 1, 'C');
        b.Box(12, 72, 4, 1, '='); b.Box(18, 70, 12, 2, '#'); b.Ice(18, 70, 4); b.Lantern(24, 69); b.Chill(12, 80); b.Shard(39, 75); b.Box(36, 77, 5, 1, '=');
        b.Say(2, 60, 40, 12, "Higher. I can hold it back a little. Not for long.");
        // third: brambles and the Cold's children
        b.Box(33, 67, 5, 1, '='); b.Box(36, 64, 5, 1, '='); b.Box(28, 61, 5, 1, '='); b.Box(2, 57, 27, 2, '#'); int wall = b.Gate('X'); b.Box(2, 52, 6, 1, '#'); b.Part(wall, 7, 53, 1, 4); b.Gold(3, 55); b.Hook(24, 47); b.Hook(33, 51); b.Box(33, 57, 9, 2, '#'); b.Box(29, 57, 4, 2, 'B');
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

    // One evening, some time later. Light and dark have changed places: stones of the dark leave when you shine on them,
    // stones of light only exist while you do. Holding down makes you dim.
    static Level Dark()
    {
        Builder b = new Builder(6, Info[6].name, 36, '#'); b.lv.openSky = true; b.lv.calm = true; int s;
        s = b.Sec(18, 0, 26); b.Start(s + 3, 25); b.Star(s + 14, 23);
        b.Say(s, "You came back. In the evening, too. Nobody visits me in the evening.");
        b.Say(s + 9, "I have eighteen stars to hang, and you found every one. Would you help?");
        s = b.Pit(17, 0, 32, '~'); b.Box(s + 2, 26, 4, 1, 'D'); b.Box(s + 9, 25, 4, 1, 'D'); b.Star(s + 4, 23); b.Star(s + 11, 22);
        b.Say(s - 5, "These stones are mine. They are shy of light. Hold {down} to be a little dimmer.");
        s = b.Sec(10, 0, 26); b.Lantern(s + 5, 25); b.Star(s + 8, 23);
        s = b.Pit(18, 0, 32, '~'); b.Box(s + 3, 25, 4, 1, 'l'); b.Box(s + 10, 24, 4, 1, 'l'); b.Star(s + 5, 22); b.Star(s + 12, 21);
        b.Say(s - 4, "And these are yours. They are only there when you shine.");
        s = b.Sec(10, 0, 24); b.Lantern(s + 5, 23);
        b.Say(s, "Do you know, I was never angry with the sun. I only wished it would stay for dinner.");
        s = b.Pit(30, 0, 32, '~'); b.Box(s + 3, 24, 3, 1, 'D'); b.Box(s + 9, 23, 3, 1, 'l'); b.Box(s + 15, 22, 3, 1, 'D'); b.Box(s + 21, 21, 3, 1, 'l'); b.Star(s + 4, 21); b.Star(s + 10, 20); b.Star(s + 16, 19); b.Star(s + 22, 18);
        s = b.Sec(12, 0, 20); b.Lantern(s + 5, 19); b.Star(s + 10, 17);
        b.Say(s, "People think I hide things. I only keep them safe until the morning.");
        // a stair of both kinds, up into the sky
        s = b.Sec(22, 0, 26); b.Box(s + 3, 23, 4, 1, 'l'); b.Box(s + 9, 20, 4, 1, 'D'); b.Box(s + 15, 17, 4, 1, 'l'); b.Box(s + 9, 14, 4, 1, 'D'); b.Box(s + 3, 11, 4, 1, 'l'); b.Box(s + 9, 9, 13, 2, '#');
        b.Star(s + 5, 20); b.Star(s + 11, 17); b.Star(s + 17, 14); b.Star(s + 11, 11); b.Lantern(s + 14, 8);
        s = b.Sec(26, 0, 26); b.Box(s + 2, 10, 4, 1, 'D'); b.Box(s + 9, 12, 4, 1, 'l'); b.Box(s + 16, 14, 4, 1, 'D'); b.Star(s + 4, 7); b.Star(s + 11, 9); b.Star(s + 18, 11);
        s = b.Sec(26, 0, 16); b.Lantern(s + 3, 15); b.Beacon(s + 17, 15);
        b.Keep(s + 8, 15, "Would you look at that. All eighteen. I never thought I would sit down for an evening.", "The Dark makes a very good cup of tea, it turns out.");
        b.Say(s, "There. Look up. That is what I do all night. It is much nicer with somebody.");
        return b.Done(0);
    }
}
