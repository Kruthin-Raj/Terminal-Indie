// Every sound is synthesised here while you play: no audio files. A small mixer runs on its own thread
// and feeds Windows' waveOut. The music grows as more lanterns are lit.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

public enum Sfx { Jump, Land, Flare, Lantern, Shard, Hurt, Die, Burn, Crumble, Melt, Beacon, Blip, Move, Select, Respawn, Voice, Bounce, Bell, Wrong, Open, Shut, Thaw, Fuse, Follow, Push, Star, Wake, Warn, Slam, Icicle, Crack, Phase, Warmed, Gift, Gold, Throw, Splash, Block, Hook, Unhook, Charge, Burst, Freeze, Revive, Shy, Keeper }

public sealed class Audio
{
    public const int SR = 44100; const int N = 512, BUFS = 5;

    enum Osc { Sine, Tri, Saw, Pulse, Noise, Bell }

    struct Voice
    {
        public bool on; public Osc osc; public float phase, phase2, f0, f1, amp, attack, dur, release, t, delay, cut0, cut1, lp1, lp2, pan, wet, vib; public uint seed; public bool music;
    }

    sealed class Song { public int bpm; public int[][] chords; public int[] scale; public int root, seed; public float drive; public int[] tune; }

    readonly Voice[] v = new Voice[72];
    readonly object gate = new object();
    readonly float[] sine = new float[4097];
    public bool MusicOn = true; float soundGain = 1, musicGain = 1;
    // 0 to 10; music sounds right at 7 and effects at 8
    public void Volume(int music, int sound) { musicGain = (float)Math.Pow(music / 7.0, 1.5); soundGain = (float)Math.Pow(sound / 8.0, 1.5); }
    float musicVol; public float Intensity;
    Song song; int songId = -99; double stepT; int step; bool quiet;
    uint noise = 12345;

    // a small stereo reverb
    readonly float[][] comb = new float[8][]; readonly int[] cp = new int[8]; readonly float[] cl = new float[8];
    readonly float[][] ap = new float[4][]; readonly int[] pp = new int[4];

    static readonly int[] minor = { 0, 3, 5, 7, 10 }, major = { 0, 2, 4, 7, 9 };
    readonly Song[] songs;

    public Audio()
    {
        for (int i = 0; i <= 4096; i++) sine[i] = (float)Math.Sin(i * 2 * Math.PI / 4096);
        int[] cs = { 1557, 1617, 1491, 1422, 1580, 1640, 1514, 1445 }, aps = { 556, 441, 579, 464 };
        for (int i = 0; i < 8; i++) comb[i] = new float[cs[i]];
        for (int i = 0; i < 4; i++) ap[i] = new float[aps[i]];
        songs = new Song[] {
            Make(76, 57, minor, 11, 0.1f, new int[]{57,60,64}, new int[]{53,57,60}, new int[]{55,60,64}, new int[]{55,59,62}),   // Hollow: Am F C G
            Make(88, 62, minor, 23, 0.35f, new int[]{50,57,65}, new int[]{55,59,62}, new int[]{50,57,65}, new int[]{48,55,64}),  // Roots: Dm G Dm C
            Make(66, 64, minor, 37, 0.0f, new int[]{52,59,67}, new int[]{48,55,64}, new int[]{57,60,64}, new int[]{50,57,66}),   // Choir: Em C Am D
            Make(104, 60, major, 41, 0.45f, new int[]{48,55,64}, new int[]{50,57,66}, new int[]{52,59,67}, new int[]{55,59,62}), // Gale: C D Em G
            Make(92, 60, minor, 53, 0.55f, new int[]{48,55,63}, new int[]{56,60,63}, new int[]{53,60,68}, new int[]{55,58,62}),  // Frost: Cm Ab Fm Gm
            Make(138, 62, minor, 67, 1.0f, new int[]{50,57,65}, new int[]{58,62,65}, new int[]{48,55,64}, new int[]{57,60,64}),  // Cold Sun: Dm Bb C Am
            Make(60, 65, major, 71, 0.0f, new int[]{53,60,69}, new int[]{50,57,65}, new int[]{58,62,65}, new int[]{48,55,64}),   // Title: F Dm Bb C
            Make(72, 60, major, 83, 0.15f, new int[]{48,55,64}, new int[]{55,59,62}, new int[]{57,60,64}, new int[]{53,57,60}),  // Ending: C G Am F
            Make(58, 60, major, 97, 0.0f, new int[]{48,55,64}, new int[]{57,60,64}, new int[]{53,60,69}, new int[]{55,59,62}),   // Where the Dark lives: C Am F G
        };
    }

    // Writes a four-phrase tune (A A' B A) from the song's scale, always the same one for the same seed.
    Song Make(int bpm, int root, int[] scale, int seed, float drive, params int[][] chords)
    {
        Song s = new Song(); s.bpm = bpm; s.root = root; s.scale = scale; s.seed = seed; s.drive = drive; s.chords = chords;
        Random r = new Random(seed); int[] a = Phrase(r, 5), b = Phrase(r, 7); s.tune = new int[64];
        for (int i = 0; i < 16; i++) { s.tune[i] = a[i]; s.tune[16 + i] = i < 12 ? a[i] : -99; s.tune[32 + i] = b[i]; s.tune[48 + i] = a[i]; }
        s.tune[28] = 5; s.tune[60] = 0; s.tune[61] = s.tune[62] = s.tune[63] = -99;
        return s;
    }
    static int[] Phrase(Random r, int start)
    {
        int[] p = new int[16]; int n = start;
        for (int i = 0; i < 16; i++)
        {
            bool strong = i % 4 == 0; p[i] = -99;
            if (r.NextDouble() > (strong ? 0.92 : i % 2 == 0 ? 0.5 : 0.18)) continue;
            n += r.Next(-2, 3); if (n < 1) n = 2; if (n > 9) n = 8;
            p[i] = n;
        }
        return p;
    }
    static float Hz(float midi) { return 440f * (float)Math.Pow(2, (midi - 69) / 12.0); }

    // ---- what the game calls ------------------------------------------------------------------------

    public void Music(int id, float intensity)
    {
        lock (gate)
        {
            Intensity = intensity;
            if (id == songId) return;
            songId = id; song = id < 0 ? null : songs[id]; stepT = 0; step = 0;
            for (int i = 0; i < v.Length; i++) if (v[i].on && v[i].music) { v[i].dur = Math.Min(v[i].dur, v[i].t); v[i].release = Math.Min(v[i].release, 0.4f); }
        }
    }
    public void Hush(bool on) { quiet = on; }

    int Add(Osc o, float f0, float f1, float amp, float attack, float dur, float release, float delay, float cut0, float cut1, float pan, float wet, bool music)
    {
        int best = -1; float age = -1;
        for (int i = 0; i < v.Length; i++)
        {
            if (!v[i].on) { best = i; break; }
            float a = v[i].t - v[i].dur; if (a > age || best < 0) { age = a; best = i; }
        }
        Voice x = new Voice();
        x.on = true; x.osc = o; x.f0 = f0; x.f1 = f1; x.amp = amp; x.attack = Math.Max(0.002f, attack); x.dur = dur; x.release = Math.Max(0.005f, release); x.delay = delay;
        x.cut0 = cut0; x.cut1 = cut1; x.pan = pan; x.wet = wet; x.seed = noise = noise * 1664525 + 1013904223; x.music = music;
        v[best] = x; return best;
    }
    void S(Osc o, float f0, float f1, float amp, float a, float d, float r, float delay, float c0, float c1, float pan, float wet) { Add(o, f0, f1, amp * soundGain, a, d, r, delay, c0, c1, pan, wet, false); }

    public void Play(Sfx s, float pan, int n)
    {
        if (soundGain <= 0) return;
        if (pan < -0.8f) pan = -0.8f; if (pan > 0.8f) pan = 0.8f;
        lock (gate)
        {
            int[] sc = song != null ? song.scale : minor; int root = song != null ? song.root : 57;
            switch (s)
            {
                case Sfx.Jump: S(Osc.Tri, 300, 560, .20f, .004f, .05f, .07f, 0, 0, 0, pan, .15f); break;
                case Sfx.Land: S(Osc.Sine, 130, 60, .20f, .002f, .03f, .07f, 0, 0, 0, pan, .05f); S(Osc.Noise, 0, 0, .35f, .002f, .02f, .05f, 0, 900, 300, pan, .05f); break;
                case Sfx.Flare:
                    S(Osc.Noise, 0, 0, .34f, .005f, .08f, .22f, 0, 900, 5200, pan, .35f); S(Osc.Saw, 180, 620, .10f, .004f, .08f, .14f, 0, 2600, 900, pan, .3f);
                    S(Osc.Sine, 90, 48, .26f, .002f, .06f, .12f, 0, 0, 0, pan, .1f); break;
                case Sfx.Lantern:
                    for (int i = 0; i < 6; i++) S(Osc.Bell, Hz(root + 12 + sc[i % 5] + 12 * (i / 5)), 0, .13f, .003f, .05f, 1.3f, i * .075f, 0, 0, pan * .5f, .6f);
                    S(Osc.Noise, 0, 0, .16f, .01f, .05f, .35f, 0, 700, 2600, pan, .3f); break;
                case Sfx.Shard:
                    for (int i = 0; i < 5; i++) S(Osc.Bell, Hz(root + 12 + sc[(i * 2) % 5] + 12 * (i * 2 / 5)), 0, .10f, .002f, .03f, .9f, i * .055f, 0, 0, pan, .7f); break;
                case Sfx.Hurt: S(Osc.Pulse, 260, 110, .22f, .002f, .08f, .14f, 0, 1800, 500, pan, .2f); S(Osc.Noise, 0, 0, .18f, .002f, .05f, .12f, 0, 3000, 700, pan, .2f); break;
                case Sfx.Die:
                    S(Osc.Tri, 440, 70, .24f, .004f, .35f, .4f, 0, 0, 0, pan, .5f); S(Osc.Noise, 0, 0, .26f, .01f, .25f, .7f, .04f, 5000, 400, pan, .5f); break;
                case Sfx.Burn: S(Osc.Noise, 0, 0, .30f, .002f, .03f, .16f, 0, 2600, 600, pan, .2f); S(Osc.Noise, 0, 0, .12f, .001f, .004f, .015f, .03f + (noise >> 8 & 63) * .002f, 7000, 3000, pan, .1f); break;
                case Sfx.Crumble: S(Osc.Noise, 0, 0, n == 0 ? .45f : 1.0f, .003f, .05f, n == 0 ? .08f : .22f, 0, 700, 180, pan, .15f); break;
                case Sfx.Melt:
                    S(Osc.Noise, 0, 0, .22f, .003f, .06f, .3f, 0, 6500, 1500, pan, .5f);
                    for (int i = 0; i < 3; i++) S(Osc.Bell, Hz(root + 19 + sc[i + 1]), 0, .11f, .002f, .03f, .6f, i * .04f, 0, 0, pan, .5f); break;
                case Sfx.Beacon:
                    S(Osc.Noise, 0, 0, .30f, .6f, .5f, 2.6f, 0, 300, 5000, 0, .6f); S(Osc.Sine, 40, 65, .34f, .3f, .8f, 1.8f, 0, 0, 0, 0, .2f);
                    for (int i = 0; i < 9; i++) S(Osc.Bell, Hz(root + sc[(i * 2) % 5] + 12 * (i * 2 / 5)), 0, .11f, .004f, .1f, 2.4f, .25f + i * .11f, 0, 0, (i % 2 * 2 - 1) * .5f, .8f);
                    int[] c = { 0, 7, 12, 16, 19, 24 };
                    for (int i = 0; i < 6; i++) S(Osc.Saw, Hz(root - 12 + c[i]) * (1 + i * .0008f), 0, .055f, .7f, 2.0f, 2.2f, .3f, 500, 2600, (i % 2 * 2 - 1) * .45f, .7f); break;
                case Sfx.Blip: case Sfx.Voice: S(Osc.Sine, 215 + n % 7 * 11, 190, .07f, .004f, .015f, .04f, 0, 0, 0, 0, .5f); break;
                case Sfx.Move: S(Osc.Tri, 520, 540, .09f, .002f, .015f, .05f, 0, 0, 0, 0, .3f); break;
                case Sfx.Select: S(Osc.Bell, 523, 0, .13f, .002f, .03f, .4f, 0, 0, 0, 0, .5f); S(Osc.Bell, 784, 0, .13f, .002f, .03f, .5f, .07f, 0, 0, 0, .5f); break;
                case Sfx.Bounce: S(Osc.Sine, 170, n == 0 ? 420 : 620, .30f, .003f, .07f, .16f, 0, 0, 0, pan, .3f); S(Osc.Tri, 340, n == 0 ? 640 : 900, .08f, .003f, .05f, .12f, .02f, 0, 0, pan, .4f); break;
                case Sfx.Bell: { float f = Hz(root + sc[n * 2 % 5] + 12 * (n * 2 / 5)); S(Osc.Bell, f, 0, .24f, .002f, .05f, 2.6f, 0, 0, 0, pan, .8f); S(Osc.Bell, f * 2.76f, 0, .06f, .002f, .02f, 1.1f, 0, 0, 0, pan, .8f); S(Osc.Sine, f * .5f, 0, .12f, .004f, .05f, 1.8f, 0, 0, 0, pan, .6f); break; }
                case Sfx.Wrong: S(Osc.Tri, 196, 180, .14f, .004f, .12f, .25f, .06f, 0, 0, pan, .4f); S(Osc.Tri, 185, 165, .14f, .004f, .12f, .3f, .2f, 0, 0, pan, .4f); break;
                case Sfx.Open: S(Osc.Noise, 0, 0, .60f, .05f, .18f, .35f, 0, 260, 700, pan, .4f); S(Osc.Sine, 62, 92, .22f, .03f, .2f, .25f, 0, 0, 0, pan, .2f); break;
                case Sfx.Shut: S(Osc.Noise, 0, 0, .55f, .02f, .1f, .25f, 0, 600, 200, pan, .3f); S(Osc.Sine, 84, 50, .22f, .004f, .06f, .18f, .08f, 0, 0, pan, .2f); break;
                case Sfx.Thaw: S(Osc.Noise, 0, 0, .12f, .002f, .03f, .22f, 0, 8000, 2200, pan, .4f); S(Osc.Bell, 1250 + (noise >> 7 & 255), 0, .05f, .002f, .01f, .25f, 0, 0, 0, pan, .5f); break;
                case Sfx.Fuse: S(Osc.Noise, 0, 0, .10f, .002f, .02f, .06f, 0, 5200, 2600, pan, .1f); break;
                case Sfx.Follow: S(Osc.Saw, 55, 49, .20f, .5f, .9f, 1.4f, 0, 180, 420, 0, .7f); S(Osc.Saw, 58.5f, 52, .20f, .5f, .9f, 1.4f, 0, 180, 420, 0, .7f); S(Osc.Noise, 0, 0, .14f, .6f, .5f, 1.4f, 0, 500, 1400, 0, .7f); break;
                case Sfx.Push: S(Osc.Noise, 0, 0, .30f, .003f, .08f, .4f, 0, 3000, 500, pan, .6f); S(Osc.Sine, 120, 60, .26f, .003f, .06f, .3f, 0, 0, 0, pan, .4f); break;
                case Sfx.Star: for (int i = 0; i < 4; i++) S(Osc.Bell, Hz(72 + major[(n + i) % 5] + 12 * ((n + i) / 5 % 2)), 0, .10f, .003f, .04f, 1.6f, i * .09f, 0, 0, pan, .8f); break;
                case Sfx.Wake: S(Osc.Saw, 41, 37, .26f, .9f, 1.2f, 1.8f, 0, 140, 500, 0, .8f); S(Osc.Saw, 61.5f, 55, .16f, .9f, 1.2f, 1.8f, .1f, 140, 500, 0, .8f); S(Osc.Noise, 0, 0, .30f, 1.1f, .4f, 1.6f, 0, 300, 2200, 0, .7f); break;
                case Sfx.Warn: S(Osc.Saw, 98, 147, .13f, .08f, .45f, .2f, 0, 400, 1500, pan, .4f); break;
                case Sfx.Slam: S(Osc.Sine, 92, 30, .46f, .002f, .1f, .38f, 0, 0, 0, pan, .3f); S(Osc.Noise, 0, 0, .70f, .002f, .06f, .4f, 0, 1500, 180, pan, .4f); break;
                case Sfx.Icicle: for (int i = 0; i < 5; i++) S(Osc.Bell, 1500 + i * 210, 0, .045f, .002f, .01f, .35f, i * .11f, 0, 0, (i - 2) * .3f, .6f); break;
                case Sfx.Crack: S(Osc.Noise, 0, 0, .40f, .002f, .05f, .4f, 0, 7000, 900, pan, .6f); for (int i = 0; i < 4; i++) S(Osc.Bell, Hz(root + 12 + sc[i]), 0, .12f, .002f, .03f, .8f, i * .04f, 0, 0, pan, .6f); break;
                case Sfx.Phase: S(Osc.Saw, 73, 49, .22f, .02f, .5f, 1.2f, 0, 900, 160, 0, .7f); S(Osc.Noise, 0, 0, .35f, .01f, .2f, 1.2f, 0, 4000, 300, 0, .7f); break;
                case Sfx.Warmed: S(Osc.Sine, 110, 55, .24f, .2f, .8f, 1.6f, 0, 0, 0, 0, .5f); for (int i = 0; i < 8; i++) S(Osc.Bell, Hz(root + sc[(i * 2) % 5] + 12 * (i * 2 / 5)), 0, .11f, .004f, .08f, 2.0f, .2f + i * .13f, 0, 0, (i % 2 * 2 - 1) * .4f, .8f); break;
                case Sfx.Gift: for (int i = 0; i < 8; i++) S(Osc.Bell, Hz(60 + major[i % 5] + 12 * (i / 5)), 0, .13f, .003f, .06f, 1.8f, i * .10f, 0, 0, (i % 2 * 2 - 1) * .3f, .8f); S(Osc.Saw, Hz(48), 0, .05f, .3f, 1.0f, 1.2f, 0, 400, 2200, -.3f, .7f); S(Osc.Saw, Hz(55), 0, .05f, .3f, 1.0f, 1.2f, 0, 400, 2200, .3f, .7f); break;
                case Sfx.Gold: for (int i = 0; i < 6; i++) S(Osc.Bell, Hz(67 + major[i % 5] + 12 * (i / 5)), 0, .12f, .002f, .05f, 1.5f, i * .07f, 0, 0, pan, .8f); break;
                case Sfx.Throw: S(Osc.Noise, 0, 0, .20f, .004f, .04f, .14f, 0, 900, 3600, pan, .25f); S(Osc.Tri, 380, 700, .10f, .003f, .05f, .08f, 0, 0, 0, pan, .2f); break;
                case Sfx.Splash: S(Osc.Noise, 0, 0, .22f, .002f, .03f, n == 1 ? .35f : .12f, 0, n == 1 ? 5500 : 2200, 500, pan, .3f); break;
                case Sfx.Block: S(Osc.Bell, 880, 0, .14f, .002f, .03f, .5f, 0, 0, 0, pan, .5f); S(Osc.Sine, 220, 150, .16f, .002f, .05f, .12f, 0, 0, 0, pan, .3f); break;
                case Sfx.Hook: S(Osc.Tri, 210, 330, .18f, .002f, .03f, .10f, 0, 0, 0, pan, .3f); S(Osc.Bell, 1320, 0, .07f, .002f, .02f, .4f, .02f, 0, 0, pan, .5f); break;
                case Sfx.Unhook: S(Osc.Noise, 0, 0, .14f, .004f, .05f, .16f, 0, 1200, 3000, pan, .3f); break;
                case Sfx.Charge: S(Osc.Bell, 1046, 0, .12f, .003f, .05f, .7f, 0, 0, 0, pan, .6f); S(Osc.Bell, 1568, 0, .09f, .003f, .05f, .7f, .05f, 0, 0, pan, .6f); break;
                case Sfx.Burst: S(Osc.Sine, 110, 34, .46f, .002f, .12f, .5f, 0, 0, 0, pan, .3f); S(Osc.Noise, 0, 0, .55f, .003f, .10f, .7f, 0, 6500, 400, pan, .6f); S(Osc.Saw, 140, 520, .12f, .004f, .12f, .3f, 0, 3000, 600, pan, .5f); break;
                case Sfx.Freeze: S(Osc.Bell, 1700 + (noise >> 6 & 511), 0, .045f, .002f, .01f, .22f, 0, 0, 0, pan, .5f); break;
                case Sfx.Revive: S(Osc.Tri, 330, 660, .16f, .02f, .10f, .25f, 0, 0, 0, pan, .6f); S(Osc.Bell, 784, 0, .10f, .003f, .04f, .8f, .1f, 0, 0, pan, .7f); break;
                case Sfx.Shy: S(Osc.Sine, 900, 520, .12f, .01f, .07f, .12f, 0, 0, 0, pan, .5f); break;
                case Sfx.Keeper: S(Osc.Tri, 330 + n % 7 * 17, 300, .06f, .004f, .02f, .04f, 0, 0, 0, 0, .4f); break;
                case Sfx.Respawn: S(Osc.Noise, 0, 0, .12f, .15f, .05f, .3f, 0, 500, 2500, pan, .4f); S(Osc.Tri, 220, 440, .10f, .1f, .1f, .25f, 0, 0, 0, pan, .5f); break;
            }
        }
    }

    // ---- music --------------------------------------------------------------------------------------

    int M(Osc o, float midi, float amp, float a, float d, float r, float c0, float c1, float pan, float wet) { return Add(o, Hz(midi), 0, amp, a, d, r, 0, c0, c1, pan, wet, true); }

    void Step(Song s)
    {
        float eighth = 30f / s.bpm, I = Intensity; int bar = step / 8, at = step % 8; int[] ch = s.chords[bar % s.chords.Length];
        int low = ch[0]; while (low > 47) low -= 12;
        if (at == 0) // pad: slow, soft, slightly detuned
        {
            float len = eighth * 8;
            for (int i = 0; i < 3; i++)
            {
                M(Osc.Saw, ch[i] + .05f, .040f, len * .35f, len * .8f, len * .6f, 380, 700 + 700 * I, -.55f + i * .5f, .6f);
                M(Osc.Saw, ch[i] - .05f, .040f, len * .35f, len * .8f, len * .6f, 380, 700 + 700 * I, .55f - i * .5f, .6f);
            }
            M(Osc.Sine, low, .15f, .03f, eighth * 5, eighth * 2, 0, 0, 0, .1f);
        }
        if (s.drive > .3f && (at == 3 || at == 6) || s.drive > .9f && at % 2 == 1) M(Osc.Tri, low + (at == 6 ? 7 : 0), .10f, .006f, eighth * .7f, .12f, 0, 0, 0, .1f);
        if (I > .12f && (s.drive > .3f || at % 2 == 0 || I > .6f)) // arpeggio
        {
            int[] pat = { 0, 1, 2, 1, 0, 2, 1, 2 }; int k = pat[(at + bar) % 8];
            M(Osc.Bell, ch[k] + 12 + (at == 5 ? 12 : 0), .045f + .02f * I, .003f, .04f, .7f, 0, 0, at % 2 == 0 ? -.4f : .4f, .65f);
        }
        int n = s.tune[step % 64];
        if (n > -90 && (I > .4f || bar / 8 % 2 == 1)) // melody, sung softly
        {
            int hold = 1; while (hold < 6 && s.tune[(step + hold) % 64] < -90) hold++;
            float m = s.root + 12 * (n / 5) + s.scale[n % 5];
            v[M(Osc.Tri, m, .085f, .03f, eighth * hold * .8f, .25f, 0, 0, .12f, .55f)].vib = 1;
        }
        if (s.drive > .3f && I > .25f) // heartbeat and hats
        {
            if (at == 0 || at == 4 && s.drive > .5f) Add(Osc.Sine, 118, 42, .26f * (.6f + .4f * s.drive), .002f, .05f, .12f, 0, 0, 0, 0, .05f, true);
            if (at % 2 == 1) Add(Osc.Noise, 0, 0, .030f * (.5f + s.drive), .001f, .008f, .035f, 0, 9000, 7000, at % 4 == 1 ? -.35f : .35f, .15f, true);
            if (at == 4 && s.drive > .5f) Add(Osc.Noise, 0, 0, .075f, .001f, .02f, .11f, 0, 2600, 1400, .1f, .35f, true);
        }
        step++;
    }

    // ---- mixing ---------------------------------------------------------------------------------------

    float Sin(float p) { p -= (float)Math.Floor(p); float x = p * 4096; int i = (int)x; return sine[i] + (sine[i + 1] - sine[i]) * (x - i); }

    public void Render(short[] o, int frames)
    {
        lock (gate)
        {
            float target = MusicOn ? (quiet ? 0.35f : 1f) * musicGain : 0f;
            for (int n = 0; n < frames; n++)
            {
                musicVol += (target - musicVol) * 0.00008f;
                if (song != null && MusicOn)
                {
                    stepT -= 1.0 / SR;
                    if (stepT <= 0) { Step(song); stepT += 30.0 / song.bpm * (step % 2 == 1 ? 1.04 : 0.96); }
                }
                float L = 0, R = 0, WL = 0, WR = 0;
                for (int i = 0; i < v.Length; i++)
                {
                    if (!v[i].on) continue;
                    if (v[i].delay > 0) { v[i].delay -= 1f / SR; continue; }
                    float t = v[i].t, env; v[i].t = t + 1f / SR;
                    if (t < v[i].attack) env = t / v[i].attack; else env = 1;
                    float k = t / (v[i].dur + v[i].release * .5f); if (k > 1) k = 1;
                    if (t > v[i].dur)
                    {
                        float u = (t - v[i].dur) / v[i].release;
                        if (u >= 1) { v[i].on = false; continue; }
                        env *= (1 - u) * (1 - u);
                    }
                    float f = v[i].f1 > 0 ? v[i].f0 + (v[i].f1 - v[i].f0) * k : v[i].f0, s;
                    if (v[i].vib > 0 && t > .15f) f *= 1 + .005f * Sin(t * 5.2f);
                    float p = v[i].phase + f / SR; if (p >= 1) p -= 1; v[i].phase = p;
                    switch (v[i].osc)
                    {
                        case Osc.Sine: s = Sin(p); break;
                        case Osc.Tri: s = p < .5f ? p * 4 - 1 : 3 - p * 4; break;
                        case Osc.Saw: s = p * 2 - 1; break;
                        case Osc.Pulse: s = p < .35f ? .7f : -.7f; break;
                        case Osc.Bell:
                            float q = v[i].phase2 + f * 3.01f / SR; if (q >= 1) q -= 1; v[i].phase2 = q;
                            float idx = .28f * (1 - Math.Min(1, t * 3)); s = Sin(p + idx * Sin(q)); break;
                        default: uint z = v[i].seed; z ^= z << 13; z ^= z >> 17; z ^= z << 5; v[i].seed = z; s = (int)z / 2147483648f; break;
                    }
                    if (v[i].cut0 > 0)
                    {
                        float c = (v[i].cut0 + (v[i].cut1 - v[i].cut0) * k) * 6.283f / SR; if (c > .9f) c = .9f;
                        v[i].lp1 += (s - v[i].lp1) * c; v[i].lp2 += (v[i].lp1 - v[i].lp2) * c; s = v[i].lp2;
                    }
                    s *= env * v[i].amp * (v[i].music ? musicVol * .85f : 1);
                    float l = s * (1 - Math.Max(0, v[i].pan)), r = s * (1 + Math.Min(0, v[i].pan));
                    L += l; R += r; WL += l * v[i].wet; WR += r * v[i].wet;
                }
                // reverb
                float rl = 0, rr = 0;
                for (int i = 0; i < 8; i++)
                {
                    float[] d = comb[i]; float y = d[cp[i]]; cl[i] = y * .72f + cl[i] * .28f;
                    d[cp[i]] = (i < 4 ? WL : WR) + cl[i] * .83f + 1e-18f; if (++cp[i] >= d.Length) cp[i] = 0;
                    if (i < 4) rl += y; else rr += y;
                }
                rl *= .25f; rr *= .25f;
                for (int i = 0; i < 4; i++)
                {
                    float[] d = ap[i]; float y = d[pp[i]], x = i < 2 ? rl : rr, w = x + y * .5f; d[pp[i]] = w; float outp = y - w * .5f; if (++pp[i] >= d.Length) pp[i] = 0;
                    if (i < 2) rl = outp; else rr = outp;
                }
                L += rl * .9f; R += rr * .9f;
                o[n * 2] = Soft(L); o[n * 2 + 1] = Soft(R);
            }
        }
    }
    static short Soft(float x) { x *= 1.25f; x = x > 3 ? 1 : x < -3 ? -1 : x * (27 + x * x) / (27 + 9 * x * x); return (short)(x * 31000); }

    // ---- waveOut ----------------------------------------------------------------------------------------

    [StructLayout(LayoutKind.Sequential)] struct Fmt { public ushort tag, ch; public uint sr, bps; public ushort align, bits, cb; }
    [StructLayout(LayoutKind.Sequential)] struct Hdr { public IntPtr data; public uint len, rec; public IntPtr user; public uint flags, loops; public IntPtr next, res; }
    [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, int dev, ref Fmt f, IntPtr cb, IntPtr inst, uint flags);
    [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);

    volatile bool run; Thread th;
    public bool Working;
    public void Start() { run = true; th = new Thread(Loop); th.IsBackground = true; th.Priority = ThreadPriority.Highest; th.Start(); }
    public void Stop() { run = false; if (th != null) th.Join(500); }

    void Loop()
    {
        while (run)
        {
            // If there is no speaker, or it gets unplugged, keep trying quietly instead of failing.
            if (!Session() && run) { Working = false; for (int i = 0; i < 20 && run; i++) Thread.Sleep(100); }
        }
    }

    bool Session()
    {
        Fmt f = new Fmt(); f.tag = 1; f.ch = 2; f.sr = SR; f.bits = 16; f.align = 4; f.bps = SR * 4;
        AutoResetEvent ev = new AutoResetEvent(false); IntPtr h;
        if (waveOutOpen(out h, -1, ref f, ev.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000) != 0) return false;
        int hs = Marshal.SizeOf(typeof(Hdr)), flagsAt = (int)Marshal.OffsetOf(typeof(Hdr), "flags"); IntPtr[] hd = new IntPtr[BUFS], mem = new IntPtr[BUFS]; short[] pcm = new short[N * 2]; bool ok = true;
        for (int i = 0; i < BUFS; i++)
        {
            mem[i] = Marshal.AllocHGlobal(N * 4); hd[i] = Marshal.AllocHGlobal(hs);
            Hdr x = new Hdr(); x.data = mem[i]; x.len = N * 4; Marshal.StructureToPtr(x, hd[i], false);
            waveOutPrepareHeader(h, hd[i], hs); Marshal.WriteInt32(hd[i], flagsAt, Marshal.ReadInt32(hd[i], flagsAt) | 1);
        }
        Working = true;
        while (run && ok)
        {
            for (int i = 0; i < BUFS; i++)
            {
                if ((Marshal.ReadInt32(hd[i], flagsAt) & 1) == 0) continue;
                Render(pcm, N); Marshal.Copy(pcm, 0, mem[i], N * 2);
                Marshal.WriteInt32(hd[i], flagsAt, Marshal.ReadInt32(hd[i], flagsAt) & ~1);
                if (waveOutWrite(h, hd[i], hs) != 0) { ok = false; break; }
            }
            if (!ev.WaitOne(1000)) ok = false;
        }
        waveOutReset(h); waveOutClose(h);
        for (int i = 0; i < BUFS; i++) { Marshal.FreeHGlobal(mem[i]); Marshal.FreeHGlobal(hd[i]); }
        return ok;
    }
}
