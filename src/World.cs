// The rules of the game. Fully deterministic, no drawing or sound in here,
// which is what lets the solver in Dev.cs play every level by itself.
using System;
using System.Collections.Generic;

public struct Inp { public bool L, R, U, D, Jump, JumpP, FlareP, Flare, ThrowP, Shield, Rope; }

public enum Ev { Jump, Land, Flare, Lantern, Shard, Hurt, Die, Burn, Crumble, Melt, Beacon, Respawn, Step, Bounce, Fuse, Open, Shut, Bell, Wrong, Thaw, Follow, Push, Star, Wake, Warn, Slam, Icicle, Crack, Phase, Brazier, Warmed, Gift, Gold, Throw, Splash, Block, Hook, Unhook, Charge, Burst, Freeze, Lost, Revive, Shy }

public struct GameEvent { public Ev e; public float x, y; public int a; }

public sealed class Mover
{
    public float x0, y0, x1, y1, period, phase; public int w; // pixels
    float F(float t) { return 0.5f - 0.5f * (float)Math.Cos(2 * Math.PI * (t / period + phase)); }
    public float X(float t) { return x0 + (x1 - x0) * F(t); }
    public float Y(float t) { return y0 + (y1 - y0) * F(t); }
}

public sealed class Drip
{
    public float x, y0, y1, period, phase;
    public const float G = 170;
    // Position is a pure function of time, so drips carry no state. Returns -1 when no drop is falling.
    public float Y(float t)
    {
        float s = (t + phase) % period - 0.5f; // first half second: the drop swells on the ceiling
        if (s < 0) return y0;
        float y = y0 + 0.5f * G * s * s;
        return y > y1 ? -1 : y;
    }
    public bool Falling(float t) { return (t + phase) % period >= 0.5f; }
}

public struct Chill { public float x, y; public float gone; public float t; }

public sealed class Story { public int x, y, w, h; public string text; }

// Things that switch between two states for a while: 'G' a gate that opens, 'H' stones that rise, 'T' water that drains.
public sealed class Gate { public char kind; public List<Pt> tiles = new List<Pt>(); }

public sealed class Bell { public int x, y, gate, order; public float hold; } // order >= 0: part of a tune that must be rung in turn

// Where something large starts to follow you, and which lantern makes it stop.
public sealed class Hunt { public int x, y, w, h, fromX, fromY, until; }

public sealed class Arena { public float x0, x1, top, floor; public int gate, steps, helpers, wakeX; public Pt[] braziers; }

public struct Boss
{
    public bool awake, over; public int phase, hits, mode, cycle, lit, volley; public float x, y, t, rest, volleyT, overT;
    public const int HOVER = 0, WARN = 1, SLAM = 2, STUCK = 3, RISE = 4, CALL = 5, FLOAT = 6;
    public const float R = 9;
    // the glowing crack can be reached
    public bool Open { get { return awake && !over && rest <= 0 && (phase == 0 && mode == STUCK || phase == 1 && mode == FLOAT); } }
}

// Powers and friends, found along the way. Bits of World.powers.
public static class Power { public const int Throw = 1, Shield = 2, Rope = 4, Burst = 8, Moth = 16, Frost = 32, All = 63; public const int Count = 6; }

public struct Ember { public bool on; public float x, y, vx, vy, t; }

public sealed class Gift { public int x, y, kind; } // kind: which bit of World.powers

public sealed class Keeper { public int x, y; public string[] lines; }

public struct Follower { public bool on, gone; public float x, y, stun; }

public struct Pt { public int x, y; public Pt(int a, int b) { x = a; y = b; } }

public sealed class Level
{
    public const int T = 4; // pixels per tile
    public int number, W, H;
    public string name;
    public char[] m;
    public int[] idx; // bramble / crumble index per tile
    public int nBramble, nCrumble;
    public Pt[] brambles, crumbles;
    public Pt start, beacon;
    public List<Pt> lanterns = new List<Pt>(), shards = new List<Pt>(), chills = new List<Pt>();
    public List<Mover> movers = new List<Mover>();
    public List<Drip> drips = new List<Drip>();
    public List<Story> story = new List<Story>(), tips = new List<Story>(); // tips name keys, and stay for as long as you are there
    public bool chase;
    public bool calm;                                       // nothing here makes you colder
    public List<Gift> gifts = new List<Gift>(); public List<Pt> golds = new List<Pt>(), hooks = new List<Pt>(); public Keeper keeper;
    public Pt[] fuses, ices, pools; public int nFuse, nIce, nPool; public List<Gate> gates = new List<Gate>(); public List<Bell> bells = new List<Bell>(); public int tune, tuneGate = -1;
    public List<Pt> marks = new List<Pt>(); // points on the faster, harder ways; only the solver looks at them
    public List<Pt> stars = new List<Pt>(); public Hunt hunt; public Arena arena; public int layout;
    public bool Rock(int x, int y) { char c = At(x, y); return c == '#' || c == 'i'; }
    public bool openSky;

    public char At(int x, int y)
    {
        if (x < 0 || x >= W) return '#';
        if (y < 0) return openSky ? '.' : '#';
        if (y >= H) return '#';
        return m[y * W + x];
    }
}

public sealed class World
{
    public const float DT = 1f / 120f;
    public const float PW = 3, PH = 5;
    const int T = Level.T;
    const float RUN = 40, JUMP = 76, GUP = 210, GDOWN = 245, FALL = 92;
    const float DASH = 112, DASHT = 0.15f;
    public const float FLARECOST = 7, LANTERN_R = 24;
    const float CRUMBLE_HOLD = 0.5f, CRUMBLE_BACK = 2.8f;

    public Level lv;
    public float time, px, py, vx, vy, heat = 100;
    public bool ground, dead, done, dashReady = true, gentle;
    public float coyote, jumpBuf, flareBuf, dashT, dashCd, dashX, dashY, invuln, deadT, doneT, cold, dropT;
    public int face = 1, lit, shardMask, checkpoint = -1, ride = -1, deaths;
    public bool chasing, jumping;
    bool wasGround;
    public float[] burn, crumb, fuse, gate, ice, bell; public int tuneAt, starMask, puff = -1; public float puffT = 9; public bool dim; public Boss boss; public Follower follow;
    public const float GLOW = 17;    // how near a stone of light or dark must be to notice you

    // powers
    public int powers; public bool noGifts, gold, shield, roped, charged; public int giftMask; public float giftT, throwCd, charge, ropeX, ropeY, ropeL, blockT = 9; bool flareDown, ropeDown;
    public Ember[] embers = new Ember[2]; public float[] frost;
    public const float THROWCOST = 4, SHIELDCOST = 13, BURSTCOST = 22, CHARGE = 0.65f, ROPE = 46, BURST_R = 27, FROST_HOLD = 1.15f, FROST_BACK = 2.6f;
    // the second player lives in a World of their own that shares everything but the body
    public World host, guest;

    const float FUSE_STEP = 0.10f, FUSE_BACK = 5f, ICE_BACK = 4f, FOREVER = 1e9f;
    public Chill[] chills;
    public List<GameEvent> events; // null while the solver is running

    public World(Level l)
    {
        lv = l;
        burn = new float[l.nBramble];
        crumb = new float[l.nCrumble];
        chills = new Chill[l.chills.Count];
        frost = new float[l.nPool]; fuse = new float[l.nFuse]; ice = new float[l.nIce]; gate = new float[l.gates.Count]; bell = new float[l.bells.Count];
        ResetBoss();
        ResetChills();
        Place(l.start);
        cold = l.H * T + 30;
    }

    public World Clone()
    {
        World w = (World)MemberwiseClone();
        w.burn = (float[])burn.Clone();
        w.crumb = (float[])crumb.Clone();
        w.chills = (Chill[])chills.Clone();
        w.fuse = (float[])fuse.Clone(); w.ice = (float[])ice.Clone(); w.gate = (float[])gate.Clone(); w.bell = (float[])bell.Clone();
        w.frost = (float[])frost.Clone(); w.embers = (Ember[])embers.Clone();
        w.events = null;
        return w;
    }

    public float CX { get { return px + PW / 2; } }
    public float CY { get { return py + PH / 2; } }

    void Emit(Ev e, float x, float y, int a)
    {
        if (events == null) return;
        GameEvent g; g.e = e; g.x = x; g.y = y; g.a = a;
        events.Add(g);
    }

    void Place(Pt p) { px = p.x * T + 0.5f; py = (p.y + 1) * T - PH; vx = vy = 0; }

    void ResetChills()
    {
        for (int i = 0; i < chills.Length; i++)
        {
            Chill c = new Chill();
            c.x = lv.chills[i].x * T + 2; c.y = lv.chills[i].y * T + 2; c.t = i * 1.7f;
            chills[i] = c;
        }
    }

    // ---- two players ------------------------------------------------------------------------------------------

    public void Join()
    {
        World g = (World)MemberwiseClone(); g.host = this; g.guest = null; g.embers = new Ember[2]; guest = g; g.Body(px - 4, py); // beside the first
        if (g.Hit(g.px, g.py)) { g.px = px; }
    }
    public void Leave() { guest = null; }
    void Body(float x, float y)
    {
        px = x; py = y; vx = vy = 0; dead = false; deadT = 0; dashT = dashCd = 0; dashReady = true; ride = -1; coyote = jumpBuf = flareBuf = 0; ground = jumping = roped = shield = charged = false; charge = 0;
        for (int i = 0; i < embers.Length; i++) embers[i].on = false;
    }
    // What both players see of the world is kept in the first one and copied over around each of the guest's steps.
    static void Share(World a, World b)
    {
        b.time = a.time; b.lit = a.lit; b.shardMask = a.shardMask; b.checkpoint = a.checkpoint; b.tuneAt = a.tuneAt; b.starMask = a.starMask; b.boss = a.boss; b.follow = a.follow; b.cold = a.cold; b.chasing = a.chasing;
        b.done = a.done; b.doneT = a.doneT; b.gold = a.gold; b.giftMask = a.giftMask; b.powers = a.powers; b.puff = a.puff; b.puffT = a.puffT; b.gentle = a.gentle; b.events = a.events; b.noGifts = a.noGifts; b.giftT = a.giftT;
    }
    public void StepBoth(Inp a, Inp b)
    {
        World g = guest; Step(a); Share(this, g); g.Step(b); Share(g, this); g.deaths = 0;
        if (done) return;
        if (dead && g.dead) { if (Math.Min(deadT, g.deadT) > 0.85f) { Respawn(); } return; }
        if (dead && deadT > 1.6f && g.ground) Rescue(g); else if (g.dead && g.deadT > 1.6f && ground) g.Rescue(this);
    }
    // comes back at the other's side, a little cold
    public void Rescue(World other) { Body(other.px, other.py); heat = 65; invuln = 1.6f; face = other.face; Emit(Ev.Revive, CX, CY, host == null ? 0 : 1); }
    World Other { get { return host ?? guest; } }
    // the living player nearest to a point: that is whom the Cold goes after
    World Nearest(float x, float y)
    {
        World g = guest; if (g == null || g.dead) return this; if (dead) return g;
        return Math.Abs(g.CX - x) + Math.Abs(g.CY - y) < Math.Abs(CX - x) + Math.Abs(CY - y) ? g : this;
    }

    public void Respawn()
    {
        dead = false; deadT = 0; heat = 100; invuln = 1.2f; dashT = 0; dashReady = true; dashCd = 0; ride = -1;
        coyote = jumpBuf = flareBuf = 0; ground = false; jumping = false;
        Array.Clear(crumb, 0, crumb.Length); Array.Clear(fuse, 0, fuse.Length); Array.Clear(ice, 0, ice.Length);
        for (int i = 0; i < gate.Length; i++) if (gate[i] < FOREVER / 2) gate[i] = 0; // what was opened for good stays open
        if (lv.tuneGate >= 0 && gate[lv.tuneGate] <= 0) tuneAt = 0;
        follow = new Follower(); dim = roped = shield = charged = false; charge = 0; Array.Clear(frost, 0, frost.Length); for (int i = 0; i < embers.Length; i++) embers[i].on = false;
        ResetChills(); ResetBoss();
        Pt p = checkpoint >= 0 ? lv.lanterns[checkpoint] : lv.start;
        Place(p);
        chasing = false;
        cold = Math.Min(lv.H * T + 30, py + 64);
        if (guest != null) { Share(this, guest); guest.Body(px, py); guest.heat = 100; guest.invuln = 1.2f; }
        Emit(Ev.Respawn, CX, CY, 0);
    }

    public void Kill()
    {
        if (dead || done) return;
        dead = true; deadT = 0; deaths++; roped = shield = false; charge = 0; charged = false;
        Emit(Ev.Die, CX, CY, 0);
    }

    public bool Solid(int tx, int ty)
    {
        char c = lv.At(tx, ty);
        if (c == '#') return true;
        if (c == 'B') return burn[lv.idx[ty * lv.W + tx]] == 0;
        if (c == 'C') { float v = crumb[lv.idx[ty * lv.W + tx]]; return v < CRUMBLE_HOLD; }
        if (c == 'i') return true;
        if (c == 'I') return ice[lv.idx[ty * lv.W + tx]] == 0;
        if (c == 'G') return gate[lv.idx[ty * lv.W + tx]] <= 0;
        if (c == 'H') return gate[lv.idx[ty * lv.W + tx]] > 0;
        if (c == 'D') return !Lit(tx, ty);               // a stone of the dark: your light makes it go away
        if (c == 'l') return Lit(tx, ty);                // a stone of light: only there while you shine on it
        if (c == 'X') return gate[lv.idx[ty * lv.W + tx]] <= 0;   // cracked rock, until something bursts it
        if (c == 'g') return true;                       // a grating: only an ember fits through
        if (c == '~') { int i = Pool(tx, ty); return i >= 0 && frost[i] > 0 && frost[i] < FROST_HOLD; }
        return false;
    }
    public bool Near(int tx, int ty) { float dx = tx * T + 2 - CX, dy = ty * T + 2 - CY; return dx * dx + dy * dy < GLOW * GLOW; }
    bool Lit(int tx, int ty) { if (!dim && !dead && Near(tx, ty)) return true; World o = Other; return o != null && !o.dim && !o.dead && o.Near(tx, ty); }
    int Pool(int tx, int ty) { return tx < 0 || ty < 1 || tx >= lv.W || ty >= lv.H || lv.m[(ty - 1) * lv.W + tx] == '~' || lv.m[(ty - 1) * lv.W + tx] == '#' ? -1 : lv.idx[ty * lv.W + tx]; }
    public float Frozen(int tx, int ty) { int i = Pool(tx, ty); return i < 0 ? 0 : frost[i]; } // age of the ice on this piece of water, 0 = none
    static bool Changes(char c) { return c == 'G' || c == 'H' || c == 'I' || c == 'D' || c == 'l' || c == '~' || c == 'X'; }
    public bool Wet(int tx, int ty) { char c = lv.At(tx, ty); return c == '~' || c == 'T' && gate[lv.idx[ty * lv.W + tx]] <= 0; }
    public bool Shines(int lantern) { return (lit >> lantern & 1) != 0 && !(follow.on && lantern < lv.hunt.until); }
    // Turning wind blows right, rests, blows left, rests. Breathing updrafts stop now and then. Both follow the clock.
    public static float Turn(float t) { float p = t % 5f; return p < 1.9f ? Math.Min(1, p * 4) : p < 2.5f ? 0 : p < 4.4f ? -Math.Min(1, (p - 2.5f) * 4) : 0; }
    public static bool Breath(float t) { return t % 3.6f < 2.4f; }

    static int Fl(float v) { return (int)Math.Floor(v); }

    bool Hit(float x, float y)
    {
        int x0 = Fl(x / T), x1 = Fl((x + PW - 0.001f) / T), y0 = Fl(y / T), y1 = Fl((y + PH - 0.001f) / T);
        for (int ty = y0; ty <= y1; ty++)
            for (int tx = x0; tx <= x1; tx++)
                if (Solid(tx, ty) && !(Changes(lv.At(tx, ty)) && Inside(tx, ty))) return true;
        return false;
    }
    // Something that closes or freezes around you never traps you.
    bool Inside(int tx, int ty) { return px + PW > tx * T + 0.01f && px < tx * T + T - 0.01f && py + PH > ty * T + 0.01f && py < ty * T + T - 0.01f; }

    void MoveX(float dx)
    {
        if (dx == 0) return;
        float nx = px + dx;
        if (!Hit(nx, py)) { px = nx; return; }
        if (dashT > 0) // forgive clipping a corner while dashing
        {
            for (int k = 1; k <= 2; k++)
            {
                if (!Hit(nx, py - k)) { px = nx; py -= k; return; }
                if (!Hit(nx, py + k)) { px = nx; py += k; return; }
            }
        }
        if (dx > 0) px = Fl((nx + PW - 0.001f) / T) * T - PW;
        else px = (Fl(nx / T) + 1) * T;
        vx = 0;
    }

    void MoveY(float dy, bool dropThrough)
    {
        float ny = py + dy;
        if (dy < 0)
        {
            if (!Hit(px, ny)) { py = ny; return; }
            for (int k = 1; k <= 2; k++) // slide around ceiling corners
            {
                if (!Hit(px + k, ny)) { px += k; py = ny; return; }
                if (!Hit(px - k, ny)) { px -= k; py = ny; return; }
            }
            py = (Fl(ny / T) + 1) * T;
            vy = 0;
            return;
        }
        float land = float.MaxValue; int onMover = -1;
        if (Hit(px, ny)) land = Fl((ny + PH - 0.001f) / T) * T;
        float b0 = py + PH, b1 = ny + PH;
        if (!dropThrough)
        {
            int ty = Fl(b1 / T);
            float top = ty * T;
            if (b0 <= top + 0.01f && b1 >= top)
                for (int tx = Fl(px / T); tx <= Fl((px + PW - 0.001f) / T); tx++)
                    if (lv.At(tx, ty) == '=') land = Math.Min(land, top);
            for (int i = 0; i < lv.movers.Count; i++)
            {
                Mover m = lv.movers[i];
                float mx = m.X(time), my = m.Y(time), mp = m.Y(time - DT);
                if (px + PW > mx && px < mx + m.w && b0 <= Math.Max(my, mp) + 0.6f && b1 >= my && my < land) { land = my; onMover = i; }
            }
        }
        if (land < float.MaxValue)
        {
            py = land - PH;
            if (!wasGround && vy > 50) Emit(Ev.Land, CX, land, (int)vy);
            vy = 0; ground = true; ride = onMover;
        }
        else py = ny;
    }

    public bool InLanternLight(float x, float y, float r)
    {
        for (int i = 0; i < lv.lanterns.Count; i++)
        {
            if (!Shines(i)) continue;
            float dx = lv.lanterns[i].x * T + 2 - x, dy = lv.lanterns[i].y * T + 2 - y;
            if (dx * dx + dy * dy < r * r) return true;
        }
        if (lv.arena != null)
            for (int i = 0; i < lv.arena.braziers.Length; i++)
            {
                if ((boss.lit >> i & 1) == 0) continue;
                float dx = lv.arena.braziers[i].x * T + 2 - x, dy = lv.arena.braziers[i].y * T + 2 - y;
                if (dx * dx + dy * dy < r * r) return true;
            }
        return false;
    }

    bool OnIce()
    {
        int fy = Fl((py + PH + 0.5f) / T);
        for (int tx = Fl(px / T); tx <= Fl((px + PW - 0.001f) / T); tx++) if (lv.At(tx, fy) == 'i') return true;
        return false;
    }

    bool OnThin() // standing only on something you can drop through
    {
        if (ride >= 0) return true;
        int fy = Fl((py + PH + 0.5f) / T);
        for (int tx = Fl(px / T); tx <= Fl((px + PW - 0.001f) / T); tx++) if (Solid(tx, fy)) return false;
        return true;
    }

    void Hurt(float dmg, float fromX) { Hurt(dmg, fromX, false); }
    void Hurt(float dmg, float fromX, bool heavy)
    {
        if (invuln > 0 || dashT > 0) return;
        if (shield)
        {
            if (blockT > 0.4f) { blockT = 0; Emit(Ev.Block, CX, CY, 0); }
            if (!heavy) return; dmg *= 0.5f; shield = false; // the heaviest blows break through
        }
        roped = false;
        heat -= gentle ? dmg * 0.4f : dmg;
        invuln = 1.1f;
        vx = CX < fromX ? -52 : 52; vy = -42; ground = false; jumping = false;
        Emit(Ev.Hurt, CX, CY, 0);
        if (heat <= 0) { heat = 0; Kill(); }
    }

    void Ignite(float x0, float y0, float x1, float y1)
    {
        for (int ty = Fl(y0 / T); ty <= Fl(y1 / T); ty++)
            for (int tx = Fl(x0 / T); tx <= Fl(x1 / T); tx++)
                IgniteTile(tx, ty);
    }

    void IgniteTile(int tx, int ty)
    {
        if (tx < 0 || ty < 0 || tx >= lv.W || ty >= lv.H) return;
        char c = lv.m[ty * lv.W + tx]; int i = lv.idx[ty * lv.W + tx];
        if (c == 'f') { if (fuse[i] == 0) { fuse[i] = 0.001f; Emit(Ev.Fuse, tx * T + 2, ty * T + 2, 0); } return; }
        if (c == 'I') { if (ice[i] == 0) { ice[i] = 0.001f; Emit(Ev.Thaw, tx * T + 2, ty * T + 2, 0); } return; }
        if (c != 'B') return;
        if (burn[i] != 0) return;
        burn[i] = 0.001f;
        Emit(Ev.Burn, tx * T + 2, ty * T + 2, 0);
    }

    void Activate(int g, float seconds)
    {
        if (g < 0) return;
        Pt p = lv.gates[g].tiles[0];
        if (gate[g] <= 0) Emit(Ev.Open, p.x * T + 2, p.y * T + 2, g);
        gate[g] = Math.Max(gate[g], seconds);
    }

    void StepSwitches()
    {
        for (int i = 0; i < fuse.Length; i++)
        {
            if (fuse[i] <= 0) continue;
            float b = fuse[i]; fuse[i] += DT; Pt p = lv.fuses[i];
            if (b < FUSE_STEP && fuse[i] >= FUSE_STEP)
                for (int d = 0; d < 4; d++)
                {
                    int x = p.x + (d == 0 ? 1 : d == 1 ? -1 : 0), y = p.y + (d == 2 ? 1 : d == 3 ? -1 : 0); char c = lv.At(x, y);
                    if (c == 'f' || c == 'B') IgniteTile(x, y);
                    else if (c == 'G' || c == 'H' || c == 'T') Activate(lv.idx[y * lv.W + x], 3.2f);
                }
            if (fuse[i] > FUSE_BACK) fuse[i] = 0;
        }
        for (int i = 0; i < ice.Length; i++)
        {
            if (ice[i] <= 0) continue;
            float b = ice[i]; ice[i] += DT; Pt p = lv.ices[i];
            if (b < 0.04f && ice[i] >= 0.04f)
                for (int d = 0; d < 4; d++) { int x = p.x + (d == 0 ? 1 : d == 1 ? -1 : 0), y = p.y + (d == 2 ? 1 : d == 3 ? -1 : 0); if (lv.At(x, y) == 'I') IgniteTile(x, y); }
            if (ice[i] > ICE_BACK) ice[i] = 0;
        }
        for (int i = 0; i < gate.Length; i++)
        {
            if (gate[i] <= 0 || gate[i] > FOREVER / 2) continue;
            gate[i] -= DT; if (gate[i] <= 0) { gate[i] = 0; Emit(Ev.Shut, lv.gates[i].tiles[0].x * T + 2, lv.gates[i].tiles[0].y * T + 2, i); }
        }
        for (int i = 0; i < bell.Length; i++) if (bell[i] > 0) bell[i] -= DT;
        for (int i = 0; i < frost.Length; i++) if (frost[i] > 0 && (frost[i] += DT) > FROST_BACK) frost[i] = 0;
    }

    void Ring(float x, float y, float rx, float ry)
    {
        for (int i = 0; i < bell.Length; i++)
        {
            Bell b = lv.bells[i];
            if (bell[i] > 0 || Math.Abs(b.x * T + 2 - x) > rx || Math.Abs(b.y * T + 3 - y) > ry) continue;
            bell[i] = 0.7f; Emit(Ev.Bell, b.x * T + 2, b.y * T + 2, b.order < 0 ? i : b.order);
            if (b.order < 0) { Activate(b.gate, b.hold); continue; }
            if (gate[lv.tuneGate] > 0) continue;
            if (b.order == tuneAt) { if (++tuneAt == lv.tune) Activate(lv.tuneGate, FOREVER); }
            else { tuneAt = b.order == 0 ? 1 : 0; Emit(Ev.Wrong, b.x * T + 2, b.y * T + 2, 0); }
        }
    }

    // Something large and slow that no flare can melt, only push back. It stops when you reach the next lantern.
    void StepFollower()
    {
        Hunt h = lv.hunt; if (h == null || follow.gone) return;
        World n = Nearest(follow.x, follow.y); int tx = Fl(n.CX / T), ty = Fl(n.CY / T);
        if (!follow.on)
        {
            if (tx < h.x || tx >= h.x + h.w || ty < h.y || ty >= h.y + h.h || (lit >> h.until & 1) != 0) return;
            follow.on = true; follow.x = h.fromX * T; follow.y = h.fromY * T; follow.stun = 0.8f; Emit(Ev.Follow, follow.x, follow.y, 0);
        }
        if ((lit >> h.until & 1) != 0) { follow.on = false; follow.gone = true; Emit(Ev.Melt, follow.x, follow.y, 1); return; }
        float dx = n.CX - follow.x, dy = n.CY - follow.y, d = Math.Max(0.01f, (float)Math.Sqrt(dx * dx + dy * dy));
        if (follow.stun > 0) follow.stun -= DT;
        else { float sp = gentle ? 14 : 20; follow.x += dx / d * sp * DT; follow.y += dy / d * sp * DT; }
    }
    void TouchFollower()
    {
        if (!follow.on || Math.Abs(CX - follow.x) > 7 || Math.Abs(CY - follow.y) > 7.5f) return;
        if (dashT > 0) { if (PushFollower(1.7f)) dashReady = true; } else Hurt(30, follow.x);
    }
    bool PushFollower(float dazed)
    {
        if (follow.stun > 0) return false; float dx = CX - follow.x, dy = CY - follow.y, d = Math.Max(0.01f, (float)Math.Sqrt(dx * dx + dy * dy));
        follow.stun = dazed; follow.x -= dx / d * 12; follow.y -= dy / d * 6; Emit(Ev.Push, follow.x, follow.y, 0); return true;
    }

    // ---- the Long Winter ------------------------------------------------------------------------------------
    // It is not killed but warmed. Everything it does follows the clock and where you are, never chance.

    void ResetBoss()
    {
        if (lv.arena == null || boss.over) return;
        int phase = boss.phase; bool awake = boss.awake; boss = new Boss(); boss.phase = phase; boss.awake = awake;
        boss.x = (lv.arena.x0 + lv.arena.x1) / 2; boss.y = lv.arena.top + 12; boss.volleyT = -1; boss.lit = phase == 2 ? 0 : (1 << lv.arena.braziers.Length) - 1;
        if (phase == 1) boss.mode = Boss.FLOAT;
    }
    public const float ICICLE_WARN = 1.0f; public const int ICICLES = 6;
    public float IcicleX(int i) { Arena a = lv.arena; float w = a.x1 - a.x0 - 10; return a.x0 + 5 + (i * w / ICICLES + (boss.volley * 13 + i * 7) % 11 + 1.5f) % w; }
    // height of a falling icicle's point, or -1 while it is still a warning
    public float IcicleY(int i) { float t = boss.volleyT - ICICLE_WARN - i * 0.12f; if (boss.volleyT < 0 || t < 0) return -1; return lv.arena.top + 0.5f * 190 * t * t; }

    void StepBoss()
    {
        Arena a = lv.arena; if (a == null) return;
        if (boss.over) { boss.overT += DT; return; }
        if (!boss.awake) { World f = guest != null && !guest.dead && guest.px > px ? guest : this; if (f.px > a.wakeX * T && f.py > a.top) { boss.awake = true; boss.t = 0; Emit(Ev.Wake, boss.x, boss.y, 0); } return; }
        float dt = gentle ? DT * 0.7f : DT; boss.t += dt; boss.rest -= dt;
        float dx = Nearest(boss.x, boss.y).CX - boss.x;
        switch (boss.mode)
        {
            case Boss.HOVER:
                {
                    float sp = (boss.phase == 2 ? 30 : 36) * dt; boss.x += Math.Max(-sp, Math.Min(sp, dx)); boss.x = Math.Max(a.x0 + Boss.R, Math.Min(a.x1 - Boss.R, boss.x));
                    float ty = a.top + 12; boss.y += Math.Max(-50 * dt, Math.Min(50 * dt, ty - boss.y));
                    if (boss.t > 1.5f && Math.Abs(dx) < 12 || boss.t > 2.8f)
                    {
                        boss.cycle++; boss.t = 0;
                        if (boss.cycle % 3 == 0) { boss.mode = Boss.CALL; boss.volleyT = 0; boss.volley++; Emit(Ev.Icicle, boss.x, boss.y, 0); }
                        else { boss.mode = Boss.WARN; Emit(Ev.Warn, boss.x, boss.y, 0); }
                    }
                    break;
                }
            case Boss.WARN: if (boss.t > 0.8f) { boss.mode = Boss.SLAM; boss.t = 0; } break;
            case Boss.SLAM: boss.y += 165 * dt; if (boss.y >= a.floor - Boss.R) { boss.y = a.floor - Boss.R; boss.mode = Boss.STUCK; boss.t = 0; Emit(Ev.Slam, boss.x, a.floor, 0); } break;
            case Boss.STUCK: if (boss.t > (boss.phase == 2 ? 1.5f : 2.4f)) { boss.mode = Boss.RISE; boss.t = 0; } break;
            case Boss.RISE: boss.y -= 62 * dt; if (boss.y <= a.top + 12) { boss.mode = Boss.HOVER; boss.t = 0; } break;
            case Boss.CALL: if (boss.t > 2.4f) { boss.mode = Boss.HOVER; boss.t = 0.6f; } break;
            case Boss.FLOAT:
                {
                    float mid = (a.x0 + a.x1) / 2, reach = (a.x1 - a.x0) / 2 - 24, wx = mid + (float)Math.Sin(boss.t * 0.55f) * reach, wy = a.floor - 38 + (float)Math.Sin(boss.t * 1.1f) * 5;
                    boss.x += Math.Max(-40 * dt, Math.Min(40 * dt, wx - boss.x)); boss.y += Math.Max(-40 * dt, Math.Min(40 * dt, wy - boss.y));
                    if (boss.volleyT < 0 && boss.t % 6f > 5f) { boss.volleyT = 0; boss.volley++; Emit(Ev.Icicle, boss.x, boss.y, 0); }
                    break;
                }
        }
        if (boss.volleyT >= 0)
        {
            boss.volleyT += dt; bool any = false;
            for (int i = 0; i < ICICLES; i++)
            {
                float y = IcicleY(i); if (y < 0) { any = true; continue; }
                if (y <= a.floor) any = true;
            }
            if (!any) boss.volleyT = -1;
        }
    }

    void HitBoss()
    {
        boss.hits++; boss.rest = 1.4f; Emit(Ev.Crack, boss.x, boss.y, boss.hits);
        if (boss.phase == 0) { boss.mode = Boss.RISE; boss.t = 0; }
        if (boss.hits < 2) return;
        boss.hits = 0; boss.phase++; boss.t = 0; boss.cycle = 0; boss.volleyT = -1; boss.mode = boss.phase == 1 ? Boss.FLOAT : Boss.RISE;
        if (boss.phase == 2) boss.lit = 0;
        Emit(Ev.Phase, boss.x, boss.y, boss.phase);
    }
    void LightBrazier(int i)
    {
        Arena a = lv.arena; if (boss.phase != 2 || (boss.lit >> i & 1) != 0) return;
        boss.lit |= 1 << i; heat = Math.Min(100, heat + 30); Emit(Ev.Brazier, a.braziers[i].x * T + 2, a.braziers[i].y * T, i);
        if (boss.lit == (1 << a.braziers.Length) - 1) { boss.over = true; boss.overT = 0; heat = 100; Activate(a.gate, FOREVER); Activate(a.steps, FOREVER); Emit(Ev.Warmed, boss.x, boss.y, 0); }
    }

    void TouchBoss()
    {
        Arena a = lv.arena; if (a == null || !boss.awake || boss.over) return; float dx = CX - boss.x, dy = CY - boss.y;
        if (boss.volleyT >= 0)
            for (int i = 0; i < ICICLES; i++) { float y = IcicleY(i); if (y >= 0 && y <= a.floor && Math.Abs(IcicleX(i) - CX) < 2.8f && y > py && y - 7 < py + PH) { Hurt(16, IcicleX(i) + 0.1f); if (dead) return; } }
        if (Math.Abs(dx) < Boss.R - 0.5f && Math.Abs(dy) < Boss.R + 1)
        {
            if (boss.Open && dashT > 0)
            { dashReady = true; dashCd = 0; heat = Math.Min(100, heat + 15); HitBoss(); }
            else if (boss.mode != Boss.STUCK && boss.mode != Boss.RISE && boss.rest <= 0 && dashT <= 0) { Hurt(boss.mode == Boss.SLAM ? 28 : 18, boss.x, boss.mode == Boss.SLAM); if (dead) return; }
        }
        for (int i = 0; i < a.braziers.Length && !boss.over; i++) if (Math.Abs(a.braziers[i].x * T + 2 - CX) < 5 && Math.Abs(a.braziers[i].y * T + 1 - CY) < 7) LightBrazier(i);
    }

    public bool jumpHeld; // whether jump was down in the last step; the solver needs to know
    public void Step(Inp k)
    {
        if (host == null) time += DT; jumpHeld = k.Jump;
        if (done) { if (host == null) doneT += DT; return; }
        bool alone = host == null && guest == null;
        if (dead) { deadT += DT; if (alone) { if (deadT > 0.85f) Respawn(); return; } }
        if (host == null && !(dead && guest != null && guest.dead)) StepWorld();
        if (!dead) StepBody(k);
    }

    // Everything that goes on whether you move or not.
    void StepWorld()
    {
        for (int i = 0; i < burn.Length; i++)
        {
            if (burn[i] <= 0 || burn[i] > 1) continue;
            float b = burn[i]; burn[i] += DT;
            if (b < 0.07f && burn[i] >= 0.07f)
            {
                Pt p = lv.brambles[i];
                IgniteTile(p.x - 1, p.y); IgniteTile(p.x + 1, p.y); IgniteTile(p.x, p.y - 1); IgniteTile(p.x, p.y + 1);
            }
        }
        for (int i = 0; i < crumb.Length; i++)
        {
            if (crumb[i] <= 0) continue;
            float c = crumb[i]; crumb[i] += DT;
            Pt p = lv.crumbles[i];
            if (c < CRUMBLE_HOLD && crumb[i] >= CRUMBLE_HOLD) Emit(Ev.Crumble, p.x * T + 2, p.y * T + 2, 1);
            if (crumb[i] > CRUMBLE_BACK && !Covers(p) && (guest == null || !guest.Covers(p))) crumb[i] = 0;
        }
        puffT += DT; StepSwitches();
        for (int i = 0; i < chills.Length; i++) MoveChill(i);
        StepFollower(); StepBoss();
    }
    bool Covers(Pt p) { return px + PW > p.x * T && px < p.x * T + T && py + PH > p.y * T && py < p.y * T + T; }

    // the Cold: pale things that drift through walls and fear lantern light
    void MoveChill(int i)
    {
        Chill c = chills[i]; c.t += DT;
        if (lv.arena != null && i < lv.arena.helpers && (boss.phase != 1 || boss.over)) { c.gone = 0.6f; chills[i] = c; return; } // these only come when they are called
        if (c.gone > 0)
        {
            c.gone -= DT;
            if (c.gone <= 0) { c.gone = 0; c.x = lv.chills[i].x * T + 2; c.y = lv.chills[i].y * T + 2; }
            chills[i] = c; return;
        }
        World n = Nearest(c.x, c.y);
        float hx = lv.chills[i].x * T + 2 + (float)Math.Sin(c.t * 0.9f) * 7, hy = lv.chills[i].y * T + 2 + (float)Math.Sin(c.t * 1.7f) * 2;
        float dx = n.CX - c.x, dy = n.CY - c.y, d = (float)Math.Sqrt(dx * dx + dy * dy), homeD = (c.x - hx) * (c.x - hx) + (c.y - hy) * (c.y - hy), sp = 15;
        if (!(d < 30 && homeD < 60 * 60 && !InLanternLight(n.CX, n.CY, LANTERN_R))) { dx = hx - c.x; dy = hy - c.y; d = (float)Math.Sqrt(dx * dx + dy * dy); sp = Math.Min(20, d * 4); }
        if (d > 0.01f) { c.x += dx / d * sp * DT; c.y += dy / d * sp * DT; }
        chills[i] = c;
    }
    void Melt(int i, float back) { Chill c = chills[i]; c.gone = 5; chills[i] = c; heat = Math.Min(100, heat + back); Emit(Ev.Melt, c.x, c.y, 0); }
    void TouchChills()
    {
        for (int i = 0; i < chills.Length; i++)
        {
            Chill c = chills[i]; if (c.gone > 0 || Math.Abs(c.x - CX) >= 4.2f || Math.Abs(c.y - CY) >= 5) continue;
            if (dashT > 0) { Melt(i, 14); dashReady = true; dashCd = 0; } else { Hurt(24, c.x); if (dead) return; }
        }
    }

    // ---- powers -----------------------------------------------------------------------------------------------

    bool Has(int p) { return (powers & p) != 0; }

    void StepPowers(Inp k, int dir)
    {
        throwCd -= DT; blockT += DT;
        // ember: a small thrown flame
        if (k.ThrowP && Has(Power.Throw) && throwCd <= 0 && dashT <= 0)
            for (int i = 0; i < embers.Length; i++)
            {
                if (embers[i].on) continue; Ember e = new Ember(); e.on = true; e.x = CX; e.y = CY - 1; bool up = k.U && !k.D, side = dir != 0 || !up && !k.D;
                e.vx = side ? face * (up ? 58 : 84) + vx * 0.4f : vx * 0.3f; e.vy = up ? (side ? -96 : -132) : k.D ? 60 : -30;
                embers[i] = e; throwCd = 0.3f; if (!gentle) heat = Math.Max(1, heat - THROWCOST); Emit(Ev.Throw, e.x, e.y, 0); break;
            }
        // shield: safe from almost everything, but slow, and it burns warmth
        bool want = k.Shield && Has(Power.Shield) && dashT <= 0 && !roped && heat > (shield ? 1.5f : 8);
        shield = want; if (shield) { heat = Math.Max(1, heat - (gentle ? SHIELDCOST * 0.5f : SHIELDCOST) * DT); }
        // rope: hold on to the nearest burning lamp above you
        if (k.Rope && !ropeDown && Has(Power.Rope) && !roped && dashT <= 0) Grab();
        if (roped && (!k.Rope || dashT > 0)) { roped = false; vx *= 1.12f; if (vy < 0) vy *= 1.08f; Emit(Ev.Unhook, CX, CY, 0); }
        ropeDown = k.Rope;
        // burst: hold the flare button, then let go
        if (k.Flare && flareDown && Has(Power.Burst) && dashT <= 0 && heat > 6 && !roped)
        {
            charge += DT; if (charge >= CHARGE && !charged) { charged = true; Emit(Ev.Charge, CX, CY, 0); }
        }
        else if (!k.Flare) { if (charged) Burst(); charge = 0; charged = false; }
        flareDown = k.Flare;
    }

    public bool RopeSpot(out float x, out float y)
    {
        float best = ROPE * ROPE; x = y = 0; bool found = false;
        for (int i = 0; i < lv.hooks.Count + lv.lanterns.Count; i++)
        {
            bool hook = i < lv.hooks.Count; if (!hook && !Shines(i - lv.hooks.Count)) continue; Pt p = hook ? lv.hooks[i] : lv.lanterns[i - lv.hooks.Count];
            float hx = p.x * T + 2, hy = hook ? p.y * T + 2 : p.y * T - 3, dx = hx - CX, dy = hy - CY, d = dx * dx + dy * dy;
            if (dy > -6 || d > best || !Clear(CX, CY, hx, hy)) continue; best = d; x = hx; y = hy; found = true;
        }
        return found;
    }
    bool Clear(float x0, float y0, float x1, float y1)
    {
        int n = (int)(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) / 2) + 1;
        for (int i = 1; i < n; i++) if (Solid(Fl((x0 + (x1 - x0) * i / n) / T), Fl((y0 + (y1 - y0) * i / n) / T))) return false;
        return true;
    }
    void Grab()
    {
        float x, y; if (!RopeSpot(out x, out y)) return;
        roped = true; ropeX = x; ropeY = y; ropeL = (float)Math.Sqrt((x - CX) * (x - CX) + (y - CY) * (y - CY)); dashReady = true; jumping = false; ground = false; ride = -1; coyote = 0; Emit(Ev.Hook, x, y, 0);
    }
    void Swing(Inp k, int dir)
    {
        if (k.U) ropeL -= 34 * DT; if (k.D) ropeL += 34 * DT; ropeL = Math.Max(9, Math.Min(ROPE, ropeL));
        float dx = CX - ropeX, dy = CY - ropeY, d = Math.Max(0.01f, (float)Math.Sqrt(dx * dx + dy * dy)), nx = dx / d, ny = dy / d;
        if (ground) { float w = dir * RUN - vx, m = 460 * DT; vx += Math.Max(-m, Math.Min(m, w)); } // still standing: walk as usual
        vy += GUP * DT; if (dy > 0) { vx += dir * 95 * ny * DT; vy += -dir * 95 * nx * DT; }
        vx *= 1 - 0.12f * DT; vy *= 1 - 0.12f * DT;
        float ex = dx + vx * DT, ey = dy + vy * DT, e = (float)Math.Sqrt(ex * ex + ey * ey);
        if (e > ropeL) // taut: lose the part of the speed that pulls outwards, and stay on the circle
        {
            nx = ex / e; ny = ey / e; float outward = vx * nx + vy * ny; if (outward > 0) { vx -= outward * nx; vy -= outward * ny; }
            float pull = Math.Min(e - ropeL, 0.9f) / DT; vx -= nx * pull * 0.5f; vy -= ny * pull * 0.5f;
        }
        float sp = (float)Math.Sqrt(vx * vx + vy * vy); if (sp > 118) { vx *= 118 / sp; vy *= 118 / sp; } // never fast enough to slip through a wall
        if (jumpBuf > 0) { jumpBuf = 0; roped = false; vy = Math.Max(-122, Math.Min(vy, 0) - 34); Emit(Ev.Unhook, CX, CY, 1); }
    }

    void Burst()
    {
        if (!gentle) heat = Math.Max(1, heat - BURSTCOST); Emit(Ev.Burst, CX, CY, 0);
        for (int ty = Fl((CY - BURST_R) / T); ty <= Fl((CY + BURST_R) / T); ty++) for (int tx = Fl((CX - BURST_R) / T); tx <= Fl((CX + BURST_R) / T); tx++)
            {
                float dx = tx * T + 2 - CX, dy = ty * T + 2 - CY; if (dx * dx + dy * dy > BURST_R * BURST_R) continue;
                IgniteTile(tx, ty); if (lv.At(tx, ty) == 'X') Activate(lv.idx[ty * lv.W + tx], FOREVER);
            }
        for (int i = 0; i < chills.Length; i++) if (chills[i].gone <= 0 && Math.Abs(chills[i].x - CX) < BURST_R && Math.Abs(chills[i].y - CY) < BURST_R) Melt(i, 6);
        Ring(CX, CY, BURST_R, BURST_R); if (follow.on && Math.Abs(follow.x - CX) < BURST_R + 6 && Math.Abs(follow.y - CY) < BURST_R + 6) { follow.stun = 0; PushFollower(3f); }
        if (boss.Open && Math.Abs(boss.x - CX) < BURST_R && Math.Abs(boss.y - CY) < BURST_R) HitBoss();
    }

    void StepEmbers()
    {
        for (int i = 0; i < embers.Length; i++)
        {
            Ember e = embers[i]; if (!e.on) continue; e.t += DT; e.vy += 150 * DT; float x = e.x + e.vx * DT, y = e.y + e.vy * DT; int tx = Fl(x / T), ty = Fl(y / T); char c = lv.At(tx, ty); bool stop = e.t > 2.2f || y > lv.H * T || Wet(tx, ty);
            if (c == 'f' || c == 'B' || c == 'I') { if (c != 'f' || fuse[lv.idx[ty * lv.W + tx]] == 0) { bool solid = c != 'f' && Solid(tx, ty); IgniteTile(tx, ty); stop |= solid; } }
            else if (Solid(tx, ty) && c != 'g') stop = true;
            for (int k = 0; k < chills.Length && !stop; k++) if (chills[k].gone <= 0 && Math.Abs(chills[k].x - x) < 4.5f && Math.Abs(chills[k].y - y) < 5) { Melt(k, 8); stop = true; }
            if (!stop && follow.on && Math.Abs(follow.x - x) < 7 && Math.Abs(follow.y - y) < 7.5f) { PushFollower(1f); stop = true; }
            Ring(x, y, 4, 6);
            if (lv.arena != null && boss.awake && !boss.over) for (int k = 0; k < lv.arena.braziers.Length && !boss.over; k++) if (Math.Abs(lv.arena.braziers[k].x * T + 2 - x) < 4 && Math.Abs(lv.arena.braziers[k].y * T - 1 - y) < 6) LightBrazier(k);
            if (stop) { e.on = false; Emit(Ev.Splash, e.x, e.y, Wet(tx, ty) ? 1 : 0); } else { e.x = x; e.y = y; }
            embers[i] = e;
        }
    }

    // The little ghost runs ahead and freezes the water you are about to touch. The ice does not last, so keep moving.
    void FreezeWater()
    {
        int y0 = Fl((py + PH) / T), x0 = Fl((px - 5) / T), x1 = Fl((px + PW + 5) / T);
        for (int ty = y0; ty <= y0 + 2; ty++) for (int tx = x0; tx <= x1; tx++)
            {
                if (lv.At(tx, ty) != '~' || ty * T < py + PH - 0.5f || ty * T - (py + PH) > 9) continue; int i = Pool(tx, ty); if (i < 0 || frost[i] > 0) continue;
                frost[i] = 0.001f; Emit(Ev.Freeze, tx * T + 2, ty * T, 0);
            }
    }

    void TakeGifts()
    {
        if (noGifts) return;
        for (int i = 0; i < lv.gifts.Count; i++)
        {
            Gift g = lv.gifts[i]; if ((giftMask >> i & 1) != 0 || Has(g.kind)) continue; float dx = Math.Abs(g.x * T + 2 - CX), dy = Math.Abs(g.y * T + 1 - CY);
            if (g.kind == Power.Frost) // this one has to be won over: stay close, and do not flare
            {
                if (dx > 16 || dy > 10) { if (host == null) giftT = Math.Max(0, giftT - DT * 0.5f); continue; }
                if (dashT > 0) { if (giftT > 0.05f) Emit(Ev.Shy, g.x * T + 2, g.y * T, 0); giftT = 0; continue; }
                giftT += DT; if (giftT < 1.6f) continue;
            }
            else if (dx > 5 || dy > 7) continue;
            giftMask |= 1 << i; powers |= g.kind; giftT = 0; heat = 100; Emit(Ev.Gift, g.x * T + 2, g.y * T, g.kind);
        }
        for (int i = 0; i < lv.golds.Count; i++) if (!gold && Math.Abs(lv.golds[i].x * T + 2 - CX) < 5.5f && Math.Abs(lv.golds[i].y * T + 2 - CY) < 6) { gold = true; heat = 100; Emit(Ev.Gold, lv.golds[i].x * T + 2, lv.golds[i].y * T + 2, 0); }
    }

    // ---- one step of one body ------------------------------------------------------------------------------------

    void StepBody(Inp k)
    {
        coyote -= DT; jumpBuf -= DT; flareBuf -= DT; dashCd -= DT; invuln -= DT; dropT -= DT;
        if (k.JumpP) jumpBuf = 0.11f;
        if (k.FlareP) flareBuf = 0.1f;
        dim = lv.calm && k.D;

        // riding a moving platform
        if (ride >= 0)
        {
            Mover m = lv.movers[ride];
            float dx = m.X(time) - m.X(time - DT), ny = m.Y(time) - PH;
            if (dx != 0 && !Hit(px + dx, py)) px += dx;
            if (!Hit(px, ny)) py = ny;
            if (px + PW <= m.X(time) || px >= m.X(time) + m.w) ride = -1;
        }

        int dir = (k.R ? 1 : 0) - (k.L ? 1 : 0);
        if (dir != 0 && dashT <= 0) face = dir;

        StepPowers(k, dir);

        // flare: a burst of light that is also a dash
        if (flareBuf > 0 && dashReady && dashCd <= 0 && dashT <= 0)
        {
            flareBuf = 0; dashT = DASHT; dashCd = 0.32f; dashReady = false; jumping = false;
            float ax = dir, ay = (k.D ? 1 : 0) - (k.U ? 1 : 0);
            if (ax == 0 && ay == 0) ax = face;
            if (ax != 0 && ay != 0) { ax *= 0.7071f; ay *= 0.7071f; }
            dashX = ax; dashY = ay;
            if (!gentle) heat = Math.Max(1, heat - FLARECOST);
            ground = false; ride = -1; coyote = 0; roped = shield = false;
            Ignite(px - 5, py - 4, px + PW + 5, py + PH + 1);
            Emit(Ev.Flare, CX, CY, 0);
        }

        char here = lv.At(Fl(CX / T), Fl(CY / T)); float turn = 0;
        if (here == 'u') here = Breath(time) ? '|' : '.';
        if (here == 'w') turn = Turn(time) * 30;
        if (dashT > 0)
        {
            dashT -= DT;
            vx = dashX * DASH; vy = dashY * DASH;
            Ignite(px - 2, py - 2, px + PW + 2, py + PH + 1); Ring(CX, CY, 6, 8);
            if (dashT <= 0) { vx = dashX * 50; vy = dashY < 0 ? dashY * 44 : dashY * 60; }
        }
        else if (roped) Swing(k, dir);
        else
        {
            float want = dir * RUN * (shield ? 0.6f : 1);
            if (here == '>') want += 24;
            if (here == '<') want -= 24;
            want += turn;
            float acc = dir != 0 ? (ground ? 460 : 340) : (ground ? 520 : 230);
            if (ground && ride < 0 && OnIce()) acc = dir != 0 ? 105 : 26;
            if (Math.Abs(vx) > RUN + 25 && Math.Sign(vx) == dir) acc = 120;
            if (vx < want) vx = Math.Min(want, vx + acc * DT); else vx = Math.Max(want, vx - acc * DT);

            if (jumpBuf > 0 && ground && k.D && OnThin()) { jumpBuf = 0; dropT = 0.12f; coyote = 0; }
            if (jumpBuf > 0 && (ground || coyote > 0))
            {
                vy = -JUMP; jumpBuf = 0; coyote = 0; ground = false; ride = -1; jumping = true;
                Emit(Ev.Jump, CX, py + PH, 0);
            }
            if (jumping && !k.Jump && vy < -30) { vy = -30; jumping = false; }
            if (vy >= 0) jumping = false;

            float g = vy < 0 ? GUP : GDOWN;
            if (Math.Abs(vy) < 14 && k.Jump) g *= 0.55f;
            vy += g * DT;
            if (here == '|')
            {
                vy -= (k.D ? 260 : 620) * DT;
                vy = Math.Max(vy, jumping ? -105 : -50); // holding jump rides it faster, but not without end
            }
            if (vy > FALL) vy = FALL;
        }

        wasGround = ground;
        ground = false;
        int oldRide = ride; ride = -1;
        if (Has(Power.Frost) && vy >= 0) FreezeWater();
        MoveX(vx * DT);
        MoveY(vy * DT, dropT > 0);
        if (oldRide >= 0 && ride < 0 && vy >= 0 && !ground) coyote = 0.09f;
        if (ground)
        {
            coyote = 0.09f;
            if (dashT <= 0) dashReady = true;
            int fy = Fl((py + PH + 0.5f) / T);
            for (int tx = Fl(px / T); tx <= Fl((px + PW - 0.001f) / T); tx++)
                if (lv.At(tx, fy) == 'C')
                {
                    int i = lv.idx[fy * lv.W + tx];
                    if (crumb[i] == 0) { crumb[i] = 0.001f; Emit(Ev.Crumble, tx * T + 2, fy * T, 0); }
                }
        }

        // hazards
        if (py > lv.H * T + 6) { Kill(); return; }
        for (int ty = Fl(py / T); ty <= Fl((py + PH - 0.01f) / T); ty++)
            for (int tx = Fl(px / T); tx <= Fl((px + PW - 0.01f) / T); tx++)
            {
                char c = lv.At(tx, ty);
                float lx = tx * T, ly = ty * T;
                if (py + PH > ly + 2 && Wet(tx, ty)) { Kill(); return; }
                if (c == 'O' && vy > 0 && dashT <= 0 && py + PH > ly + 1 && py + PH < ly + 4.5f)
                {
                    vy = k.Jump ? -116 : -88; jumping = false; ground = false; coyote = 0; jumpBuf = 0; ride = -1; dashReady = true; puff = ty * lv.W + tx; puffT = 0; Emit(Ev.Bounce, CX, ly, k.Jump ? 1 : 0);
                }
                if (c == 'z') { if (shield) { if (blockT > 0.4f) { blockT = 0; Emit(Ev.Block, CX, CY, 1); } } else { heat -= 240 * DT; if (heat <= 0) { heat = 0; Kill(); return; } } }
                if (c == '^' && py + PH > ly + 2 && px + PW > lx + 0.8f && px < lx + 3.2f) { Kill(); return; }
                if (c == 'v' && py < ly + 2 && px + PW > lx + 0.8f && px < lx + 3.2f) { Kill(); return; }
            }
        for (int i = 0; i < lv.drips.Count; i++)
        {
            Drip d = lv.drips[i];
            if (Math.Abs(d.x - CX) > 2.4f || !d.Falling(time)) continue;
            float y = d.Y(time);
            if (y >= py - 1 && y <= py + PH) { Hurt(15, d.x + 0.1f); if (dead) return; }
        }

        TouchChills(); if (dead) return;
        TouchFollower(); if (dead) return;
        TouchBoss(); if (dead) return;
        StepEmbers(); TakeGifts();

        // lanterns, shards, beacon
        for (int i = 0; i < lv.lanterns.Count; i++)
        {
            if (Math.Abs(lv.lanterns[i].x * T + 2 - CX) > 5 || Math.Abs(lv.lanterns[i].y * T + 1 - CY) > 7) continue;
            if ((lit >> i & 1) == 0) { lit |= 1 << i; checkpoint = i; if (lv.chase) cold = Math.Max(cold, py + 52); Emit(Ev.Lantern, lv.lanterns[i].x * T + 2, lv.lanterns[i].y * T, i); }
            else if (ground) checkpoint = i;
        }
        for (int i = 0; i < lv.shards.Count; i++)
            if ((shardMask >> i & 1) == 0 && Math.Abs(lv.shards[i].x * T + 2 - CX) < 5 && Math.Abs(lv.shards[i].y * T + 2 - CY) < 5.5f)
            { shardMask |= 1 << i; heat = Math.Min(100, heat + 20); Emit(Ev.Shard, lv.shards[i].x * T + 2, lv.shards[i].y * T + 2, i); }
        for (int i = 0; i < lv.stars.Count; i++)
            if ((starMask >> i & 1) == 0 && Math.Abs(lv.stars[i].x * T + 2 - CX) < 5 && Math.Abs(lv.stars[i].y * T + 2 - CY) < 5.5f)
            { starMask |= 1 << i; Emit(Ev.Star, lv.stars[i].x * T + 2, lv.stars[i].y * T + 2, i); }
        if (starMask == (1 << lv.stars.Count) - 1 && Math.Abs(lv.beacon.x * T + 2 - CX) < 7 && Math.Abs(lv.beacon.y * T + 2 - CY) < 9)
        { done = true; Emit(Ev.Beacon, lv.beacon.x * T + 2, lv.beacon.y * T, 0); return; }

        // the rising Cold of the last chapter
        if (lv.chase)
        {
            if (!chasing && checkpoint >= 0 && (lv.arena == null || boss.over && py + PH < lv.arena.top - 6) && py + PH < lv.lanterns[checkpoint].y * T - 6) { chasing = true; cold = Math.Min(cold, py + 70); }
            if (chasing)
            {
                float gap = cold - (py + PH); if (host == null || host.dead)
                cold -= (gentle ? 0.6f : 1f) * (8.5f + Math.Max(0, gap - 45) * 0.6f) * DT;
                if (py + PH > cold + 1) { Kill(); return; }
            }
        }

        if (InLanternLight(CX, CY, LANTERN_R)) heat = Math.Min(100, heat + 45 * DT);
        else if (!gentle && !lv.calm) { heat -= 2.4f * DT; if (heat <= 0) { heat = 0; Kill(); } }
    }
}
