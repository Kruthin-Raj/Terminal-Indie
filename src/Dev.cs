// Developer checks: a solver that really plays each level, using the same rules as the player.
// Run with:  SmallestSun.exe --verify   (or --verify 3 for one chapter)
using System;
using System.Collections.Generic;

public static class Dev
{
    sealed class Node { public World w; public Node parent; public byte act; public int depth, flares; public float value; }

    static readonly Inp[] acts = MakeActs();
    static Inp[] MakeActs()
    {
        List<Inp> l = new List<Inp>();
        for (int d = -1; d <= 1; d++) for (int j = 0; j < 2; j++) { Inp i = new Inp(); i.L = d < 0; i.R = d > 0; i.Jump = j == 1; l.Add(i); }
        for (int d = -1; d <= 1; d++) for (int u = 0; u < 2; u++) { if (d == 0 && u == 0) continue; Inp i = new Inp(); i.L = d < 0; i.R = d > 0; i.U = u == 1; i.FlareP = true; l.Add(i); }
        Inp dn = new Inp(); dn.D = true; dn.Jump = true; l.Add(dn);
        for (int d = -1; d <= 1; d++) for (int j = 0; j < 2; j++) { if (d == 0 && j == 1) continue; Inp i = new Inp(); i.L = d < 0; i.R = d > 0; i.Jump = j == 1; i.D = true; l.Add(i); } // only useful where you can dim
        return l.ToArray();
    }
    const int BASIC = 12;
    // the powers: throwing (left, right, up left, up right, up), shield, rope, holding a charge, letting go
    static readonly Inp[] more = MakeMore();
    static Inp[] MakeMore()
    {
        List<Inp> l = new List<Inp>(acts); Inp i;
        for (int d = -1; d <= 1; d++) for (int u = 0; u < 2; u++) { if (d == 0 && u == 0) continue; i = new Inp(); i.L = d < 0; i.R = d > 0; i.U = u == 1; i.ThrowP = true; l.Add(i); }
        for (int d = -1; d <= 1; d += 2) { i = new Inp(); i.L = d < 0; i.R = d > 0; i.Shield = true; l.Add(i); }
        for (int d = -1; d <= 1; d++) for (int u = 0; u < 2; u++) { i = new Inp(); i.L = d < 0; i.R = d > 0; i.U = u == 1; i.Rope = true; l.Add(i); }
        i = new Inp(); i.Flare = true; l.Add(i); return l.ToArray();
    }
    public const int HOLD = 8;

    public static void Apply(World w, byte act)
    {
        if (act == more.Length - 1) { Inp f = new Inp(); f.Flare = true; for (int i = 0; i < 90 && !w.dead; i++) w.Step(f); w.Step(new Inp()); return; } // charge up and let go
        Inp k = more[act]; bool flare = k.FlareP, toss = k.ThrowP, prevJump = w.jumpHeld;
        for (int i = 0; i < (k.Shield ? 3 * HOLD : HOLD); i++) // walking behind a shield is slow
        {
            k.JumpP = k.Jump && i == 0 && !prevJump; k.FlareP = flare && i == 0; k.ThrowP = toss && i == 0;
            w.Step(k);
            if (w.done || w.dead) return;
        }
    }
    public static Inp Act(byte a) { return acts[a]; }
    public static bool Jumps(byte a) { return acts[a].Jump; }

    static int[] Field(Level lv, List<Pt> goals)
    {
        int[] d = new int[lv.W * lv.H]; for (int i = 0; i < d.Length; i++) d[i] = 99999;
        Queue<int> q = new Queue<int>(); foreach (Pt goal in goals) { int g = goal.y * lv.W + goal.x; d[g] = 0; q.Enqueue(g); }
        int[] ox = { 1, -1, 0, 0, 1, 1, -1, -1 }, oy = { 0, 0, 1, -1, 1, -1, 1, -1 };
        while (q.Count > 0)
        {
            int c = q.Dequeue(), x = c % lv.W, y = c / lv.W;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + ox[k], ny = y + oy[k];
                if (nx < 0 || ny < 0 || nx >= lv.W || ny >= lv.H) continue;
                char t = lv.m[ny * lv.W + nx];
                if (lv.Rock(nx, ny) || t == '~' || t == '^' || t == 'v') continue;
                if (k > 3 && (lv.Rock(nx, y) || lv.Rock(x, ny))) continue;
                int n = ny * lv.W + nx; if (d[n] <= d[c] + 1) continue;
                d[n] = d[c] + 1; q.Enqueue(n);
            }
        }
        return d;
    }

    // goal numbers: 600 the golden shard, 0.. lantern, 100.. shard, 200.. gate, 300.. bells of the tune rung, 400.. star, 1000 beacon
    static bool Reached(World w, int goal)
    {
        if (goal == 1000) return w.done;
        if (goal >= 500000) { Pt h = w.lv.lanterns[goal - 500000]; return w.ground && Math.Abs(h.x * 4 + 2 - w.CX) < 8 && Math.Abs(h.y * 4 - w.CY) < 8; }
        if (goal == 600) return w.gold;
        if (goal >= 500) { Pt m = w.lv.marks[goal - 500]; return w.ground && w.dashT <= 0 && Math.Abs(m.x * 4 + 2 - w.CX) < 7 && Math.Abs(m.y * 4 + 1 - w.CY) < 5; }
        if (goal >= 400) return (w.starMask >> (goal - 400) & 1) != 0 && w.ground && w.dashT <= 0;
        if (goal >= 300) return w.tuneAt >= goal - 300;
        if (goal >= 200) // opened by its bell, or its fuse has been lit
        {
            if (w.gate[goal - 200] > 0) return true; if (w.fuse.Length == 0) return false;
            foreach (int i in FuseIndex(w.lv, goal - 200)) if (w.fuse[i] > 0) return true;
            return false;
        }
        if (goal >= 100) return (w.shardMask >> (goal - 100) & 1) != 0 && w.ground && w.dashT <= 0; // and landed safely
        return (w.lit >> goal & 1) != 0;
    }
    static List<Pt> Targets(Level lv, int goal)
    {
        List<Pt> l = new List<Pt>();
        if (goal == 1000) l.Add(lv.beacon);
        else if (goal >= 500000) l.Add(lv.lanterns[goal - 500000]);
        else if (goal == 600) l.Add(lv.golds[0]);
        else if (goal >= 500) l.Add(lv.marks[goal - 500]);
        else if (goal >= 400) l.Add(lv.stars[goal - 400]);
        else if (goal >= 300) { foreach (Bell b in lv.bells) if (b.order == goal - 301) l.Add(new Pt(b.x, b.y)); }
        else if (goal >= 200)
        {
            foreach (Bell b in lv.bells) if (b.gate == goal - 200 && b.order < 0) l.Add(new Pt(b.x, b.y));
            if (lv.gates[goal - 200].kind == 'X') l.AddRange(lv.gates[goal - 200].tiles);
            if (l.Count == 0) foreach (Pt f in FuseOf(lv, goal - 200)) l.Add(f);
        }
        else if (goal >= 100) l.Add(lv.shards[goal - 100]);
        else l.Add(lv.lanterns[goal]);
        return l;
    }
    static Level cachedFor; static readonly Dictionary<int, int[]> cached = new Dictionary<int, int[]>();
    static int[] FuseIndex(Level lv, int gate)
    {
        if (cachedFor != lv) { cached.Clear(); cachedFor = lv; }
        int[] r; if (cached.TryGetValue(gate, out r)) return r;
        List<int> l = new List<int>(); foreach (Pt p in FuseOf(lv, gate)) l.Add(lv.idx[p.y * lv.W + p.x]);
        return cached[gate] = l.ToArray();
    }
    static List<Pt> FuseOf(Level lv, int gate)
    {
        List<Pt> found = new List<Pt>(); HashSet<int> seen = new HashSet<int>(); Queue<Pt> q = new Queue<Pt>();
        foreach (Pt p in lv.gates[gate].tiles) q.Enqueue(p);
        while (q.Count > 0)
        {
            Pt p = q.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                int x = p.x + (d == 0 ? 1 : d == 1 ? -1 : 0), y = p.y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                if (lv.At(x, y) != 'f' || !seen.Add(y * lv.W + x)) continue;
                found.Add(new Pt(x, y)); q.Enqueue(new Pt(x, y));
            }
        }
        return found;
    }

    static bool Clocked(Level lv) { if (lv.movers.Count > 0 || lv.drips.Count > 0) return true; foreach (char c in lv.m) if (c == 'w' || c == 'u') return true; return false; }
    static ulong Mixed(ulong k, int v) { return unchecked(k * 1000003 + (ulong)(uint)(v + 7777)); }
    static ulong Key(World w, bool jump, bool clocked)
    {
        int burnt = 0, gone = 0, lit = 0, gates = 0, cold = 0;
        for (int i = 0; i < w.burn.Length; i++) if (w.burn[i] > 0) burnt++;
        for (int i = 0; i < w.chills.Length; i++) if (w.chills[i].gone > 0) gone |= 1 << i;
        for (int i = 0; i < w.fuse.Length; i++) if (w.fuse[i] > 0) lit++;
        for (int i = 0; i < w.gate.Length; i++) if (w.gate[i] > 0) gates |= 1 << i;
        for (int i = 0; i < w.ice.Length; i++) if (w.ice[i] > 0) cold++;
        ulong k = 14695981039346656037;
        k = Mixed(k, (int)(w.px / 2)); k = Mixed(k, (int)(w.py / 2 + 50)); k = Mixed(k, (int)((w.vx + 120) / 30)); k = Mixed(k, (int)((w.vy + 120) / 25));
        k = Mixed(k, (w.dashReady ? 1 : 0) + (w.dashT > 0 ? 2 : 0) + (w.ground ? 4 : 0) + (jump ? 8 : 0) + (w.dim ? 16 : 0) + (w.follow.on ? 32 : 0));
        k = Mixed(k, burnt / 4); k = Mixed(k, gone); k = Mixed(k, w.lit); k = Mixed(k, lit > 0 ? 1 + lit / 6 : 0); k = Mixed(k, gates); k = Mixed(k, cold / 6); k = Mixed(k, w.tuneAt); k = Mixed(k, w.starMask); k = Mixed(k, w.shardMask);
        if (w.powers != 0) { k = Mixed(k, (int)(w.heat / 20)); k = Mixed(k, (w.roped ? 1 : 0) + (w.shield ? 2 : 0) + (w.charged ? 4 : 0) + (w.embers[0].on ? 8 : 0) + (int)(w.charge * 8) * 16); if (w.roped) k = Mixed(k, (int)(w.ropeL / 5)); if (w.embers[0].on) k = Mixed(k, (int)(w.embers[0].x / 6) * 100 + (int)(w.embers[0].y / 6)); int fr = 0; for (int i = 0; i < w.frost.Length; i++) if (w.frost[i] > 0) fr++; k = Mixed(k, fr / 3); }
        if (clocked) k = Mixed(k, (int)(w.time * 1.5f % 24));
        if (w.follow.on) k = Mixed(k, (int)(w.follow.x / 16));
        return k;
    }

    // Best-first search over real game states.
    static Node Solve(World from, int goal, int limit, out int seen)
    {
        Level lv = from.lv; List<Pt> targets = Targets(lv, goal); Pt near = targets[0]; int[] f = Field(lv, targets); int[] safe = null; if (goal >= 100 && goal < 200) { List<Pt> l = new List<Pt>(lv.lanterns); l.Add(lv.beacon); safe = Field(lv, l); } // once a shard is caught, head for the nearest light
        bool clocked = goal != 600 && goal < 500000 && Clocked(lv);
        HashSet<ulong> vis = new HashSet<ulong>(); List<Node>[] bucket = new List<Node>[40000];
        Node root = new Node(); root.w = from.Clone(); seen = 0; if (Reached(root.w, goal)) return root;
        bucket[0] = new List<Node>(); bucket[0].Add(root); int lo = 0, count = from.powers != 0 ? more.Length : lv.calm ? acts.Length : BASIC;
        while (seen < limit)
        {
            while (lo < bucket.Length && (bucket[lo] == null || bucket[lo].Count == 0)) lo++;
            if (lo >= bucket.Length) return null;
            List<Node> bl = bucket[lo]; Node n = bl[bl.Count - 1]; bl.RemoveAt(bl.Count - 1); seen++;
            for (byte a = 0; a < count; a++)
            {
                if (a >= BASIC && a < acts.Length && !lv.calm) continue;
                if (more[a].FlareP && (!n.w.dashReady || n.w.dashCd > 0.05f)) continue;
                if (a == more.Length - 1 && (goal < 200 || goal >= 400 || !n.w.ground || f[Math.Max(0, Math.Min(lv.H - 1, (int)(n.w.CY / 4))) * lv.W + Math.Max(0, Math.Min(lv.W - 1, (int)(n.w.CX / 4)))] > 6)) continue; // only worth it next to what it should open
                if (more[a].ThrowP && (n.w.throwCd > 0.05f || n.w.embers[0].on && n.w.embers[1].on)) continue;
                World w = n.w.Clone(); Apply(w, a); if (w.dead) continue;
                Node c = new Node(); c.w = w; c.parent = n; c.act = a; c.depth = n.depth + 1; c.flares = n.flares + (more[a].FlareP || more[a].ThrowP ? 1 : 0);
                if (Reached(w, goal)) return c;
                if (w.done || !vis.Add(Key(w, more[a].Jump, clocked))) continue;
                int tx = Math.Max(0, Math.Min(lv.W - 1, (int)(w.CX / 4))), ty = Math.Max(0, Math.Min(lv.H - 1, (int)(w.CY / 4)));
                int h = f[ty * lv.W + tx]; if (h > 9000) h = 60 + Math.Abs(tx - near.x) + Math.Abs(ty - near.y);
                if (safe != null && (w.shardMask >> (goal - 100) & 1) != 0) h = safe[ty * lv.W + tx] / 8;
                int p = Math.Min(bucket.Length - 1, h * 3 + c.depth / 2 + c.flares * (goal >= 200 && goal < 400 ? 2 : 14));
                if (bucket[p] == null) bucket[p] = new List<Node>();
                bucket[p].Add(c); if (p < lo) lo = p;
            }
        }
        return null;
    }

    // The boss moves by itself, so it is played forward in time, always keeping the most promising few hundred futures.
    static float Worth(World w)
    {
        Boss b = w.boss; float dx = Math.Abs(b.x - w.CX), dy = Math.Abs(b.y - w.CY), v = b.phase * 1000 + b.hits * 400 + w.heat * 2;
        if (b.phase == 2)
        {
            float best = 999; for (int i = 0; i < w.lv.arena.braziers.Length; i++) { if ((b.lit >> i & 1) != 0) { v += 300; continue; } best = Math.Min(best, Math.Abs(w.lv.arena.braziers[i].x * 4 + 2 - w.CX) + Math.Abs(w.lv.arena.braziers[i].y * 4 - w.CY) * 0.5f); }
            return v - (best > 900 ? 0 : best * 1.5f);
        }
        if (b.Open || b.phase == 1) return v - (dx + dy) * 1.5f;
        return v - Math.Abs(dx - 24);
    }
    static Node Fight(World from, float seconds)
    {
        const int WIDTH = 260; List<Node> beam = new List<Node>(); Node r = new Node(); r.w = from.Clone(); beam.Add(r);
        for (int step = 0; step < seconds * 120 / HOLD; step++)
        {
            List<Node> next = new List<Node>(); HashSet<ulong> vis = new HashSet<ulong>();
            foreach (Node n in beam)
                for (byte a = 0; a < BASIC; a++)
                {
                    if (acts[a].FlareP && (!n.w.dashReady || n.w.dashCd > 0.05f)) continue;
                    World w = n.w.Clone(); Apply(w, a); if (w.dead) continue;
                    ulong k = Mixed(Mixed(Key(w, acts[a].Jump, false), (int)(w.boss.x / 4)), w.boss.hits * 100 + w.boss.phase * 10 + w.boss.lit * 1000 + w.boss.mode); if (!vis.Add(k)) continue;
                    Node c = new Node(); c.w = w; c.parent = n; c.act = a; c.value = Worth(w); if (w.boss.over) return c; next.Add(c);
                }
            next.Sort(delegate(Node x, Node y) { return y.value.CompareTo(x.value); });
            if (next.Count > WIDTH) next.RemoveRange(WIDTH, next.Count - WIDTH);
            if (next.Count == 0) return null; beam = next;
        }
        return null;
    }

    static void Path(Node n, List<byte> into)
    {
        List<byte> l = new List<byte>(); while (n.parent != null) { l.Add(n.act); n = n.parent; }
        l.Reverse(); into.AddRange(l);
    }

    // Gates that have to be opened on the way to a lantern: those lying between here and there.
    static List<int> Between(World cur, Pt to)
    {
        List<int> l = new List<int>(); Level lv = cur.lv; float x = cur.CX / 4;
        for (int g = 0; g < lv.gates.Count; g++)
        {
            if (cur.gate[g] > 0 || lv.arena != null || lv.gates[g].kind == 'X' || Optional(lv, g)) continue; int gx = lv.gates[g].tiles[0].x; if (gx > Math.Min(x, to.x) && gx < Math.Max(x, to.x)) l.Add(g);
        }
        return l;
    }

    // Only look for a shard from the stretch of level it belongs to.
    static bool Around(World from, Pt s, Pt to)
    {
        if (from.lv.openSky) { float y = from.CY / 4; return s.y > Math.Min(y, to.y) - 8 && s.y < Math.Max(y, to.y) + 8; }
        float x = from.CX / 4; return s.x > Math.Min(x, to.x) - 12 && s.x < Math.Max(x, to.x) + 12;
    }

    static bool Optional(Level lv, int g) { foreach (Pt q in lv.golds) foreach (Pt p in lv.gates[g].tiles) if (Math.Abs(p.x - q.x) + Math.Abs(p.y - q.y) < 8) return true; return false; } // the door of a secret room

    // Returns the full route for the level, or null when some part of it cannot be reached.
    public static List<byte> Route(int level, bool log, bool everything)
    {
        Level lv = Levels.Make(level); World cur = new World(lv); cur.noGifts = true; List<byte> route = new List<byte>(); bool ok = true; int marked = 0; int seen, small = lv.chase || level == 4 ? 250000 : 60000;
        List<int> goals = new List<int>(); if (lv.stars.Count > 0) for (int i = 0; i < lv.stars.Count; i++) goals.Add(400 + i); else for (int i = 0; i < lv.lanterns.Count; i++) goals.Add(i);
        goals.Add(1000); bool[] got = new bool[lv.shards.Count];
        for (int gi = 0; gi < goals.Count; gi++)
        {
            int goal = goals[gi]; if (Reached(cur, goal)) continue;
            if (lv.arena != null && goal == 1 && !cur.boss.over)
            {
                float t1 = cur.time; Node b = Fight(cur, 100); if (b == null) { if (log) Console.WriteLine("  FAIL the boss could not be warmed"); return null; }
                if (log) Console.WriteLine("  ok   BOSS warmed      +" + (b.w.time - t1).ToString("0.0") + "s  heat left " + b.w.heat.ToString("0")); Path(b, route); cur = b.w;
            }
            float t0 = cur.time; World start = cur; string how = ""; List<int> gates = Between(cur, goal == 1000 ? lv.beacon : Targets(lv, goal)[0]); List<byte> part = new List<byte>(); bool lost = false;
            foreach (int g in gates)
            {
                bool tune = g == lv.tuneGate; List<int> steps = new List<int>(); if (tune) for (int i = 1; i <= lv.tune; i++) steps.Add(300 + i); else steps.Add(200 + g);
                foreach (int st in steps) { Node o = Solve(cur, st, 150000, out seen); if (o == null) { if (log) Console.WriteLine("  FAIL gate " + g + " cannot be opened"); lost = true; break; } Path(o, part); cur = o.w; }
                if (lost) return null; how += tune ? "  (tune played)" : "  (gate " + g + " opened)";
            }
            Node n = Solve(cur, goal, 400000, out seen);
            string name = goal == 1000 ? "beacon" : goal >= 400 ? "star " + (goal - 400) : "lantern " + goal;
            if (n == null) { if (log) Console.WriteLine("  FAIL " + name + "  explored " + seen + how); return null; }
            if (log) Console.WriteLine("  ok   " + name.PadRight(10) + " +" + (n.w.time - t0).ToString("0.0") + "s  heat " + n.w.heat.ToString("0") + "  flares " + n.flares + "  explored " + seen + how);
            if (everything)
                for (int s = 0; s < lv.shards.Count; s++)
                {
                    if (got[s] || !Around(start, lv.shards[s], goal == 1000 ? lv.beacon : Targets(lv, goal)[0])) continue; int e2, e3 = 0; Node m = Solve(start, 100 + s, small, out e2); World from = start;
                    if (m == null && gates.Count > 0) m = Solve(cur, 100 + s, small, out e2);
                    if (m == null) { if (log) Console.WriteLine("       shard " + s + " not from here, explored " + e2); continue; }
                    Node back = Solve(m.w, goal, small * 2, out e3); // from the shard you must still be able to go on, gates included
                    if (back == null) { World c2 = m.w; bool fine = true; foreach (int g in gates) { if (g == lv.tuneGate) { for (int i = 1; i <= lv.tune && fine; i++) { Node o = Solve(c2, 300 + i, 150000, out e3); if (o == null) fine = false; else c2 = o.w; } } else { Node o = Solve(c2, 200 + g, 150000, out e3); if (o == null) fine = false; else c2 = o.w; } } if (fine) back = Solve(c2, goal, 200000, out e3); }
                    if (back == null) { if (log) Console.WriteLine("       shard " + s + " reached with heat " + m.w.heat.ToString("0") + " but no way on, explored " + e3); continue; }
                    got[s] = true; if (log) Console.WriteLine("  ok   shard " + s + " and on to " + name + ", heat " + back.w.heat.ToString("0"));
                }
            if (everything)
                for (int m = 0; m < lv.marks.Count; m++)
                {
                    if (!Around(start, lv.marks[m], goal == 1000 ? lv.beacon : Targets(lv, goal)[0]) || lv.marks[m].x < start.CX / 4) continue; int e4, e5 = 0;
                    Node up = Solve(start, 500 + m, 200000, out e4), on = up == null ? null : Solve(up.w, goal, 200000, out e5); bool good = on != null;
                    marked |= good ? 1 << m : 0; if (log) Console.WriteLine((good ? "  ok   " : "       ") + "quick way " + m + (good ? " and on to " + name + " in " + (on.w.time - start.time).ToString("0.0") + "s" : up == null ? " not from here" : " reached, but no way on"));
                }
            Path(n, part); cur = n.w;
            if (goal < 100 && cur.heat < 92) // warm up at the lantern, as anybody would
            {
                cur = cur.Clone();
                for (int i = 0; i < 40 && cur.heat < 92; i++) { World w = cur.Clone(); Apply(w, 2); if (w.dead || lv.chase && w.chasing && w.cold - w.py < 30) break; part.Add(2); cur = w; }
            }
            route.AddRange(part);
        }
        if (everything && marked != (1 << lv.marks.Count) - 1) { ok = false; if (log) Console.WriteLine("  FAIL a quick way"); }
        if (everything) for (int s = 0; s < got.Length; s++) if (!got[s]) { ok = false; if (log) Console.WriteLine("  FAIL shard " + s); }
        if (lv.stars.Count > 0 && everything) for (int i = 0; i < lv.lanterns.Count; i++) if ((cur.lit >> i & 1) == 0) { Node l = Solve(Plain(lv), i, 400000, out seen); if (l == null) { ok = false; if (log) Console.WriteLine("  FAIL lantern " + i); } }
        if (log) Console.WriteLine("  total " + cur.time.ToString("0.0") + "s");
        return ok ? route : null;
    }

    static World Plain(Level lv) { World w = new World(lv); w.noGifts = true; return w; }

    // The secret room of a chapter: reachable with all powers and back out again, and not without them.
    public static bool SecretRoom(int level, bool log) { return SecretRoom(level, log, 0); }
    public static bool SecretRoom(int level, bool log, int part) // part: 0 all, 1 only whether it works, 2 only what it needs
    {
        Level lv = Levels.Make(level); if (lv.golds.Count == 0) return true; Pt g = lv.golds[0]; int best = -1, d0 = int.MaxValue; bool ok = true; int seen;
        for (int i = 0; i < lv.lanterns.Count; i++) { int d = Math.Abs(lv.lanterns[i].x - g.x) + 2 * Math.Abs(lv.lanterns[i].y - g.y); if (lv.arena != null && lv.lanterns[i].y > lv.arena.top / 4) continue; if (d < d0) { d0 = d; best = i; } }
        World w = new World(lv); w.powers = Power.All; w.lit = 0; for (int i = 0; i <= best; i++) w.lit |= 1 << i; w.boss.over = lv.arena != null; w.checkpoint = best; w.Respawn(); w.invuln = 0;
        if (part != 1) foreach (int need in new int[] { Power.Throw, Power.Shield, Power.Rope, Power.Burst, Power.Frost }) // is any single power enough to leave out?
        {
            World t = w.Clone(); t.powers = Power.All & ~need; Node n = SolveSecret(t, 25000, out seen); if (n == null && log) Console.WriteLine("       needs " + (need == 1 ? "ember" : need == 2 ? "shield" : need == 4 ? "rope" : need == 8 ? "burst" : "the little ghost"));
        }
        if (part == 2) return true;
        Node m = SolveSecret(w, 150000, out seen); if (m == null) { if (log) Console.WriteLine("  FAIL secret room not reached, explored " + seen); return false; }
        if (log) Console.WriteLine("  ok   secret room +" + (m.w.time - w.time).ToString("0.0") + "s  heat " + m.w.heat.ToString("0"));
        Node back = best + 1 < lv.lanterns.Count ? Solve(m.w, best + 500001, 100000, out seen) : null; if (back == null && !lv.chase) back = Solve(m.w, best + 500000, 100000, out seen); if (back == null) { ok = false; if (log) Console.WriteLine("  FAIL no way out of the secret room"); } else if (log) Console.WriteLine("  ok   and on to a lantern");
        World p = w.Clone(); p.powers = 0; p.noGifts = true; Node cheat = Solve(p, 600, 60000, out seen); if (cheat != null) { ok = false; if (log) Console.WriteLine("  FAIL it can be entered without any power"); } else if (log) Console.WriteLine("  ok   closed without powers (explored " + seen + ")");
        return ok;
    }
    static Node SolveSecret(World w, int limit, out int seen)
    {
        for (int g = 0; g < w.lv.gates.Count; g++)
        {
            bool near = false; foreach (Pt p in w.lv.gates[g].tiles) if (Math.Abs(p.x - w.lv.golds[0].x) + Math.Abs(p.y - w.lv.golds[0].y) < 14) near = true;
            if (!near || w.gate[g] > 0 || w.lv.gates[g].kind == 'H' || w.lv.gates[g].kind == 'T' || w.lv.arena != null && w.lv.gates[g].kind == 'G') continue;
            Node o = Solve(w, 200 + g, limit, out seen); if (o == null) return null; w = o.w;
        }
        return Solve(w, 600, limit, out seen);
    }

    public static bool Verify(int only)
    {
        bool all = true;
        for (int i = 0; i < Levels.Count; i++)
        {
            if (only >= 0 && i != only) continue;
            Console.WriteLine("Chapter " + (i + 1) + "  " + Levels.Info[i].name);
            if (Route(i, true, true) == null) all = false;
            if (!SecretRoom(i, true)) all = false;
        }
        Console.WriteLine(all ? "ALL CHAPTERS AND SHARDS REACHABLE" : "PROBLEMS FOUND");
        return all;
    }
}
