// Developer checks: a solver that really plays each level, plus helpers for pictures and sound files.
// Run with:  SmallestSun.exe --verify
using System;
using System.Collections.Generic;
using System.Text;

public static class Dev
{
    sealed class Node { public World w; public Node parent; public byte act; public int depth, flares; }

    static readonly Inp[] acts = MakeActs();
    static Inp[] MakeActs()
    {
        List<Inp> l = new List<Inp>();
        for (int d = -1; d <= 1; d++) for (int j = 0; j < 2; j++) { Inp i = new Inp(); i.L = d < 0; i.R = d > 0; i.Jump = j == 1; l.Add(i); }
        for (int d = -1; d <= 1; d++) for (int u = 0; u < 2; u++) { if (d == 0 && u == 0) continue; Inp i = new Inp(); i.L = d < 0; i.R = d > 0; i.U = u == 1; i.FlareP = true; l.Add(i); }
        Inp dn = new Inp(); dn.D = true; dn.Jump = true; l.Add(dn);
        return l.ToArray();
    }
    public const int HOLD = 8;

    public static void Apply(World w, byte act, bool prevJump)
    {
        Inp k = acts[act]; bool flare = k.FlareP;
        for (int i = 0; i < HOLD; i++)
        {
            k.JumpP = k.Jump && i == 0 && !prevJump; k.FlareP = flare && i == 0;
            w.Step(k);
            if (w.done || w.dead) return;
        }
    }
    public static Inp Act(byte a) { return acts[a]; }
    public static bool Jumps(byte a) { return acts[a].Jump; }

    static int[] Field(Level lv, Pt goal)
    {
        int[] d = new int[lv.W * lv.H]; for (int i = 0; i < d.Length; i++) d[i] = 99999;
        Queue<int> q = new Queue<int>(); int g = goal.y * lv.W + goal.x; d[g] = 0; q.Enqueue(g);
        int[] ox = { 1, -1, 0, 0, 1, 1, -1, -1 }, oy = { 0, 0, 1, -1, 1, -1, 1, -1 };
        while (q.Count > 0)
        {
            int c = q.Dequeue(), x = c % lv.W, y = c / lv.W;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + ox[k], ny = y + oy[k];
                if (nx < 0 || ny < 0 || nx >= lv.W || ny >= lv.H) continue;
                char t = lv.m[ny * lv.W + nx];
                if (t == '#' || t == '~' || t == '^' || t == 'v') continue;
                if (k > 3 && (lv.At(nx, y) == '#' || lv.At(x, ny) == '#')) continue;
                int n = ny * lv.W + nx; if (d[n] <= d[c] + 1) continue;
                d[n] = d[c] + 1; q.Enqueue(n);
            }
        }
        return d;
    }

    // Best-first search over real game states. goal: 0..n lantern, 100+ shard, 1000 beacon
    static Node Solve(World from, int goal, int limit, out int seen)
    {
        Level lv = from.lv;
        Pt target = goal == 1000 ? lv.beacon : goal >= 100 ? lv.shards[goal - 100] : lv.lanterns[goal];
        int[] f = Field(lv, target);
        HashSet<ulong> vis = new HashSet<ulong>();
        List<Node>[] bucket = new List<Node>[40000];
        Node root = new Node(); root.w = from.Clone(); root.act = 0;
        bucket[0] = new List<Node>(); bucket[0].Add(root);
        int lo = 0; seen = 0;
        while (seen < limit)
        {
            while (lo < bucket.Length && (bucket[lo] == null || bucket[lo].Count == 0)) lo++;
            if (lo >= bucket.Length) return null;
            List<Node> bl = bucket[lo]; Node n = bl[bl.Count - 1]; bl.RemoveAt(bl.Count - 1); seen++;
            for (byte a = 0; a < acts.Length; a++)
            {
                if (acts[a].FlareP && (!n.w.dashReady || n.w.dashCd > 0.05f)) continue;
                World w = n.w.Clone();
                Apply(w, a, n.parent != null && acts[n.act].Jump);
                if (w.dead) continue;
                Node c = new Node(); c.w = w; c.parent = n; c.act = a; c.depth = n.depth + 1; c.flares = n.flares + (acts[a].FlareP ? 1 : 0);
                if (goal == 1000 ? w.done : goal >= 100 ? (w.shardMask >> (goal - 100) & 1) != 0 : (w.lit >> goal & 1) != 0) return c;
                if (w.done) continue;
                int burnt = 0; for (int i = 0; i < w.burn.Length; i++) if (w.burn[i] > 0) burnt++;
                int gone = 0; for (int i = 0; i < w.chills.Length; i++) if (w.chills[i].gone > 0) gone |= 1 << i;
                ulong key = (ulong)(int)(w.px / 2); key = key * 1000003 + (ulong)(int)(w.py / 2 + 50);
                key = key * 1000003 + (ulong)(int)((w.vx + 120) / 30); key = key * 1000003 + (ulong)(int)((w.vy + 120) / 25);
                key = key * 1000003 + (ulong)((w.dashReady ? 1 : 0) + (w.dashT > 0 ? 2 : 0) + (w.ground ? 4 : 0) + (acts[a].Jump ? 8 : 0));
                key = key * 1000003 + (ulong)(burnt / 4); key = key * 1000003 + (ulong)gone; key = key * 1000003 + (ulong)w.lit;
                if (lv.movers.Count > 0 || lv.drips.Count > 0) key = key * 1000003 + (ulong)(int)(w.time * 1.5f % 12);
                if (!vis.Add(key)) continue;
                int tx = Math.Max(0, Math.Min(lv.W - 1, (int)(w.CX / 4))), ty = Math.Max(0, Math.Min(lv.H - 1, (int)(w.CY / 4)));
                int h = f[ty * lv.W + tx]; if (h > 9000) h = 60 + Math.Abs(tx - target.x) + Math.Abs(ty - target.y);
                int p = Math.Min(bucket.Length - 1, h * 3 + c.depth / 2 + c.flares * 14);
                if (bucket[p] == null) bucket[p] = new List<Node>();
                bucket[p].Add(c); if (p < lo) lo = p;
            }
        }
        return null;
    }

    static void Path(Node n, List<byte> into)
    {
        List<byte> l = new List<byte>(); while (n.parent != null) { l.Add(n.act); n = n.parent; }
        l.Reverse(); into.AddRange(l);
    }

    // Returns the full route for the level, or null when some part of it cannot be reached.
    public static List<byte> Route(int level, bool log, bool shards)
    {
        Level lv = Levels.Make(level); World cur = new World(lv); List<byte> route = new List<byte>(); bool ok = true;
        int seen; bool[] got = new bool[lv.shards.Count];
        for (int g = 0; g <= lv.lanterns.Count; g++)
        {
            int goal = g == lv.lanterns.Count ? 1000 : g; float t0 = cur.time;
            if ((cur.lit >> g & 1) != 0 && goal != 1000) continue;
            Node n = Solve(cur, goal, 250000, out seen);
            if (n == null) { if (log) Console.WriteLine("  FAIL " + (goal == 1000 ? "beacon" : "lantern " + g) + "  explored " + seen); return null; }
            if (log) Console.WriteLine("  ok   " + (goal == 1000 ? "beacon   " : "lantern " + g) + "  +" + (n.w.time - t0).ToString("0.0") + "s  heat on arrival " + n.w.heat.ToString("0") + "  flares " + n.flares + "  explored " + seen);
            if (shards)
                for (int s = 0; s < lv.shards.Count; s++)
                {
                    if (got[s]) continue;
                    int e2, e3; Node m = Solve(cur, 100 + s, 150000, out e2);
                    if (m == null) continue;
                    Node back = Solve(m.w, goal, 400000, out e3);
                    if (back == null) { if (log) Console.WriteLine("       shard " + s + " reachable but no way on from it"); continue; }
                    got[s] = true;
                    if (log) Console.WriteLine("  ok   shard " + s + " (then on to the next light), heat " + back.w.heat.ToString("0") + "  explored " + e2);
                }
            Path(n, route); cur = n.w;
        }
        if (shards) for (int s = 0; s < got.Length; s++) if (!got[s]) { ok = false; if (log) Console.WriteLine("  FAIL shard " + s); }
        if (log) Console.WriteLine("  total " + cur.time.ToString("0.0") + "s");
        return ok ? route : null;
    }

    public static bool Verify(int only)
    {
        bool all = true;
        for (int i = 0; i < Levels.Count; i++)
        {
            if (only >= 0 && i != only) continue;
            Console.WriteLine("Chapter " + (i + 1) + "  " + Levels.Names[i]);
            if (Route(i, true, true) == null) all = false;
        }
        Console.WriteLine(all ? "ALL CHAPTERS AND SHARDS REACHABLE" : "PROBLEMS FOUND");
        return all;
    }
}
