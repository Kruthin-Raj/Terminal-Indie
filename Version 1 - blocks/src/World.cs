// The rules of the game. Fully deterministic, no drawing or sound in here,
// which is what lets the solver in Dev.cs play every level by itself.
using System;
using System.Collections.Generic;

public struct Inp { public bool L, R, U, D, Jump, JumpP, FlareP; }

public enum Ev { Jump, Land, Flare, Lantern, Shard, Hurt, Die, Burn, Crumble, Melt, Beacon, Respawn, Step }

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
    public List<Story> story = new List<Story>();
    public bool chase;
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
    public float[] burn, crumb;
    public Chill[] chills;
    public List<GameEvent> events; // null while the solver is running

    public World(Level l)
    {
        lv = l;
        burn = new float[l.nBramble];
        crumb = new float[l.nCrumble];
        chills = new Chill[l.chills.Count];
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

    public void Respawn()
    {
        dead = false; deadT = 0; heat = 100; invuln = 1.2f; dashT = 0; dashReady = true; dashCd = 0; ride = -1;
        coyote = jumpBuf = flareBuf = 0; ground = false; jumping = false;
        Array.Clear(crumb, 0, crumb.Length);
        ResetChills();
        Pt p = checkpoint >= 0 ? lv.lanterns[checkpoint] : lv.start;
        Place(p);
        chasing = false;
        cold = Math.Min(lv.H * T + 30, py + 64);
        Emit(Ev.Respawn, CX, CY, 0);
    }

    public void Kill()
    {
        if (dead || done) return;
        dead = true; deadT = 0; deaths++;
        Emit(Ev.Die, CX, CY, 0);
    }

    public bool Solid(int tx, int ty)
    {
        char c = lv.At(tx, ty);
        if (c == '#') return true;
        if (c == 'B') return burn[lv.idx[ty * lv.W + tx]] == 0;
        if (c == 'C') { float v = crumb[lv.idx[ty * lv.W + tx]]; return v < CRUMBLE_HOLD; }
        return false;
    }

    static int Fl(float v) { return (int)Math.Floor(v); }

    bool Hit(float x, float y)
    {
        int x0 = Fl(x / T), x1 = Fl((x + PW - 0.001f) / T), y0 = Fl(y / T), y1 = Fl((y + PH - 0.001f) / T);
        for (int ty = y0; ty <= y1; ty++)
            for (int tx = x0; tx <= x1; tx++)
                if (Solid(tx, ty)) return true;
        return false;
    }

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
            if ((lit >> i & 1) == 0) continue;
            float dx = lv.lanterns[i].x * T + 2 - x, dy = lv.lanterns[i].y * T + 2 - y;
            if (dx * dx + dy * dy < r * r) return true;
        }
        return false;
    }

    bool OnThin() // standing only on something you can drop through
    {
        if (ride >= 0) return true;
        int fy = Fl((py + PH + 0.5f) / T);
        for (int tx = Fl(px / T); tx <= Fl((px + PW - 0.001f) / T); tx++) if (Solid(tx, fy)) return false;
        return true;
    }

    void Hurt(float dmg, float fromX)
    {
        if (invuln > 0 || dashT > 0) return;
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
        if (tx < 0 || ty < 0 || tx >= lv.W || ty >= lv.H || lv.m[ty * lv.W + tx] != 'B') return;
        int i = lv.idx[ty * lv.W + tx];
        if (burn[i] != 0) return;
        burn[i] = 0.001f;
        Emit(Ev.Burn, tx * T + 2, ty * T + 2, 0);
    }

    public void Step(Inp k)
    {
        time += DT;
        if (done) { doneT += DT; return; }
        if (dead) { deadT += DT; if (deadT > 0.85f) Respawn(); return; }

        coyote -= DT; jumpBuf -= DT; flareBuf -= DT; dashCd -= DT; invuln -= DT; dropT -= DT;
        if (k.JumpP) jumpBuf = 0.11f;
        if (k.FlareP) flareBuf = 0.1f;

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
            if (crumb[i] > CRUMBLE_BACK)
            {
                bool over = px + PW > p.x * T && px < p.x * T + T && py + PH > p.y * T && py < p.y * T + T;
                if (!over) crumb[i] = 0;
            }
        }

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

        // flare: a burst of light that is also a dash
        if (flareBuf > 0 && dashReady && dashCd <= 0 && dashT <= 0)
        {
            flareBuf = 0; dashT = DASHT; dashCd = 0.32f; dashReady = false; jumping = false;
            float ax = dir, ay = (k.D ? 1 : 0) - (k.U ? 1 : 0);
            if (ax == 0 && ay == 0) ax = face;
            if (ax != 0 && ay != 0) { ax *= 0.7071f; ay *= 0.7071f; }
            dashX = ax; dashY = ay;
            if (!gentle) heat = Math.Max(1, heat - FLARECOST);
            ground = false; ride = -1; coyote = 0;
            Ignite(px - 5, py - 4, px + PW + 5, py + PH + 1);
            Emit(Ev.Flare, CX, CY, 0);
        }

        char here = lv.At(Fl(CX / T), Fl(CY / T));
        if (dashT > 0)
        {
            dashT -= DT;
            vx = dashX * DASH; vy = dashY * DASH;
            Ignite(px - 2, py - 2, px + PW + 2, py + PH + 1);
            if (dashT <= 0) { vx = dashX * 50; vy = dashY < 0 ? dashY * 44 : dashY * 60; }
        }
        else
        {
            float want = dir * RUN;
            if (here == '>') want += 24;
            if (here == '<') want -= 24;
            float acc = dir != 0 ? (ground ? 460 : 340) : (ground ? 520 : 230);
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
                if (vy < -50 && !jumping) vy = Math.Max(vy, -50);
            }
            if (vy > FALL) vy = FALL;
        }

        wasGround = ground;
        ground = false;
        int oldRide = ride; ride = -1;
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
                if (c == '~' && py + PH > ly + 2) { Kill(); return; }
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

        // the Cold: pale things that drift through walls and fear lantern light
        for (int i = 0; i < chills.Length; i++)
        {
            Chill c = chills[i];
            c.t += DT;
            if (c.gone > 0)
            {
                c.gone -= DT;
                if (c.gone <= 0) { c.gone = 0; c.x = lv.chills[i].x * T + 2; c.y = lv.chills[i].y * T + 2; }
                chills[i] = c; continue;
            }
            float hx = lv.chills[i].x * T + 2 + (float)Math.Sin(c.t * 0.9f) * 7, hy = lv.chills[i].y * T + 2 + (float)Math.Sin(c.t * 1.7f) * 2;
            float dx = CX - c.x, dy = CY - c.y, d = (float)Math.Sqrt(dx * dx + dy * dy);
            bool safe = InLanternLight(CX, CY, LANTERN_R);
            float homeD = (c.x - hx) * (c.x - hx) + (c.y - hy) * (c.y - hy);
            float sp = 15;
            if (d < 30 && !safe && homeD < 60 * 60) { }
            else { dx = hx - c.x; dy = hy - c.y; d = (float)Math.Sqrt(dx * dx + dy * dy); sp = Math.Min(20, d * 4); }
            if (d > 0.01f) { c.x += dx / d * sp * DT; c.y += dy / d * sp * DT; }
            float ex = c.x - CX, ey = c.y - CY;
            if (Math.Abs(ex) < 4.2f && Math.Abs(ey) < 5)
            {
                if (dashT > 0)
                {
                    c.gone = 5; heat = Math.Min(100, heat + 14); dashReady = true; dashCd = 0;
                    Emit(Ev.Melt, c.x, c.y, 0);
                }
                else { chills[i] = c; Hurt(24, c.x); if (dead) return; }
            }
            chills[i] = c;
        }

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
        if (Math.Abs(lv.beacon.x * T + 2 - CX) < 7 && Math.Abs(lv.beacon.y * T + 2 - CY) < 9)
        { done = true; Emit(Ev.Beacon, lv.beacon.x * T + 2, lv.beacon.y * T, 0); return; }

        // the rising Cold of the last chapter
        if (lv.chase)
        {
            if (!chasing && checkpoint >= 0 && py + PH < lv.lanterns[checkpoint].y * T - 6) chasing = true;
            if (chasing)
            {
                float gap = cold - (py + PH);
                cold -= (gentle ? 0.6f : 1f) * (8.5f + Math.Max(0, gap - 45) * 0.6f) * DT;
                if (py + PH > cold + 1) { Kill(); return; }
            }
        }

        if (InLanternLight(CX, CY, LANTERN_R)) heat = Math.Min(100, heat + 45 * DT);
        else if (!gentle) { heat -= 2.4f * DT; if (heat <= 0) { heat = 0; Kill(); } }
    }
}
