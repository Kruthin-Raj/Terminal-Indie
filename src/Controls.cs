// Everything you can press: the keyboard with keys you can change, and Xbox-style controllers through Windows' own XInput.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public enum Act { Left, Right, Up, Down, Jump, Flare, Pause, Restart, Music, Look, Throw, Shield, Rope }

public sealed class Pad
{
    [StructLayout(LayoutKind.Sequential)] public struct State { public uint packet; public ushort buttons; public byte lt, rt; public short lx, ly, rx, ry; }
    [StructLayout(LayoutKind.Sequential)] struct Motor { public ushort low, high; }
    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern int Get14(int i, out State s);
    [DllImport("xinput1_4.dll", EntryPoint = "XInputSetState")] static extern int Set14(int i, ref Motor m);
    [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")] static extern int Get91(int i, out State s);
    [DllImport("xinput9_1_0.dll", EntryPoint = "XInputSetState")] static extern int Set91(int i, ref Motor m);

    public const int UP = 1, DOWN = 2, LEFT = 4, RIGHT = 8, START = 0x10, VIEW = 0x20, LB = 0x100, RB = 0x200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000, LT = 0x10000, RT = 0x20000;
    int lib = 14, slot = -1, look; float wait, buzz; bool buzzing;
    public Func<State?> Fake;                                // the tests pretend to be a controller
    public bool Connected; public int Buttons, Pressed; public float X1, Y1;

    int Get(int i, out State s)
    {
        s = new State();
        if (Fake != null) { State? f = Fake(); if (f == null || i != 0) return 1; s = f.Value; return 0; }
        try { if (lib == 14) return Get14(i, out s); if (lib == 91) return Get91(i, out s); }
        catch (DllNotFoundException) { lib = lib == 14 ? 91 : 0; }
        catch (EntryPointNotFoundException) { lib = lib == 14 ? 91 : 0; }
        return 1;
    }

    // Asking Windows about a controller that is not there is slow, so only one empty place is tried every second.
    public void Update(float dt, bool active)
    {
        State s = new State(); int before = Buttons; Pressed = 0;
        if (slot >= 0 && Get(slot, out s) != 0) { slot = -1; wait = 0.2f; }
        if (slot < 0)
        {
            wait -= dt; if (wait <= 0) { wait = look == 3 ? 1f : 0.05f; if (Get(look, out s) == 0) slot = look; look = (look + 1) % 4; }
        }
        Connected = slot >= 0; Buttons = 0; X1 = Y1 = 0;
        if (Connected && active)
        {
            Buttons = s.buttons; if (s.lt > 60) Buttons |= LT; if (s.rt > 60) Buttons |= RT;
            X1 = s.lx / 32767f; Y1 = s.ly / 32767f; Pressed = Buttons & ~before;
        }
        if (buzz > 0) buzz -= dt;
        if (buzzing && (buzz <= 0 || !active)) Stop();
    }
    public void Rumble(float low, float high, float seconds)
    {
        if (slot < 0 || Fake != null) return;
        Motor m; m.low = (ushort)(low * 65535); m.high = (ushort)(high * 65535); buzz = seconds; buzzing = true; Send(ref m);
    }
    public void Stop() { buzzing = false; buzz = 0; if (slot < 0 || Fake != null) return; Motor m = new Motor(); Send(ref m); }
    void Send(ref Motor m) { try { if (lib == 14) Set14(slot, ref m); else if (lib == 91) Set91(slot, ref m); } catch { lib = 0; } }
}

public sealed class Controls
{
    public const int Count = 13;
    public static int[][] DefaultKeys()
    {
        return new int[][] { new int[] { 37, 'A' }, new int[] { 39, 'D' }, new int[] { 38, 'W' }, new int[] { 40, 'S' }, new int[] { 32, 'Z', 'K' }, new int[] { 'X', 'J', 'C' }, new int[] { 'P' }, new int[] { 'R' }, new int[] { 'M' }, new int[] { 'G' }, new int[] { 'V', 'F' }, new int[] { 'Q' }, new int[] { 'E' } };
    }
    public static int[] DefaultPad() { return new int[] { 0, 0, 0, 0, Pad.A, Pad.X | Pad.RB | Pad.RT, Pad.START, Pad.VIEW, 0, 0, Pad.Y, Pad.LB | Pad.LT, Pad.B }; }
    public static readonly string[] Names = { "Left", "Right", "Up", "Down", "Jump", "Flare", "Pause", "Last lantern", "Music on or off", "Change look", "Throw an ember", "Shield", "Rope" };

    // Keys that must keep their own meaning: Escape, Enter, F10, F11, Alt, the Windows keys, locks and Print Screen.
    public static bool Allowed(int k) { return k > 7 && k < 255 && k != 27 && k != 13 && k != 0x79 && k != 0x7A && k != 0x12 && k != 0x5B && k != 0x5C && k != 0x5D && k != 0x14 && k != 0x90 && k != 0x91 && k != 0x2C; }

    // Whatever a save file says, every action ends up with at least one key, and no key does two things.
    public static void Repair(int[][] keys, int[] pad)
    {
        int[][] d = DefaultKeys(); HashSet<int> used = new HashSet<int>();
        for (int a = 0; a < Count; a++)
        {
            List<int> l = new List<int>(); foreach (int k in keys[a]) if (Allowed(k) && used.Add(k)) l.Add(k);
            keys[a] = l.ToArray();
        }
        for (int a = 0; a < Count; a++)
        {
            if (keys[a].Length > 0) continue;
            foreach (int k in d[a]) if (used.Add(k)) { keys[a] = new int[] { k }; break; }
            for (int k = 'A'; k <= 'Z' && keys[a].Length == 0; k++) if (used.Add(k)) keys[a] = new int[] { k }; // its usual keys are taken: any free letter
            if (keys[a].Length > 0) continue;
            int[][] fresh = DefaultKeys(); for (int i = 0; i < Count; i++) keys[i] = fresh[i]; break; // hopeless: start over
        }
        int[] dp = DefaultPad(); if (pad[(int)Act.Jump] == 0 || pad[(int)Act.Flare] == 0 || (pad[(int)Act.Jump] & pad[(int)Act.Flare]) != 0) for (int i = 0; i < Count; i++) pad[i] = dp[i];
        pad[(int)Act.Pause] |= Pad.START;
        for (int a = (int)Act.Music; a < Count; a++) for (int b = 0; b < Count; b++) if (b != a && (b < a || b < (int)Act.Music)) pad[a] &= ~pad[b]; // no button does two things
    }

    public readonly Pad Stick = new Pad(); public bool UsingPad;
    // this frame
    public bool Ok, Back, Up, Down, Left, Right, Fast; public int RawKey, RawPad; readonly bool[] hit = new bool[Count], hitKey = new bool[Count], hitPad = new bool[Count];
    Save save; Term term; float repeat; int lastDir;

    public void Use(Save s, Term t) { save = s; term = t; }
    static bool Has(int[] l, int k) { foreach (int x in l) if (x == k) return true; return false; }

    public void Update(float dt, bool active)
    {
        Ok = Back = Up = Down = Left = Right = false; RawKey = RawPad = 0; Array.Clear(hit, 0, Count); Array.Clear(hitKey, 0, Count); Array.Clear(hitPad, 0, Count);
        foreach (int k in term.Pressed)
        {
            UsingPad = false; if (RawKey == 0) RawKey = k;
            for (int a = 0; a < Count; a++) if (Has(save.keys[a], k)) hit[a] = true;
            if (k == 38) Up = true; else if (k == 40) Down = true; else if (k == 37) Left = true; else if (k == 39) Right = true;
            else if (Has(save.keys[(int)Act.Up], k)) Up = true; else if (Has(save.keys[(int)Act.Down], k)) Down = true; else if (Has(save.keys[(int)Act.Left], k)) Left = true; else if (Has(save.keys[(int)Act.Right], k)) Right = true;
            else if (k == 13 || k == 32 || Has(save.keys[(int)Act.Jump], k)) Ok = true;
            else if (k == 27 || k == 8) Back = true;
            if (k == 27) hit[(int)Act.Pause] = true;
            if (save.upJumps && Has(save.keys[(int)Act.Up], k)) hit[(int)Act.Jump] = true;
        }
        Array.Copy(hit, hitKey, Count);
        Stick.Update(dt, active);
        if (Stick.Pressed != 0)
        {
            UsingPad = true; RawPad = Stick.Pressed;
            for (int a = 0; a < Count; a++) if ((save.pad[a] & Stick.Pressed) != 0) hit[a] = hitPad[a] = true;
            if ((Stick.Pressed & Pad.A) != 0) Ok = true;
            if ((Stick.Pressed & Pad.B) != 0) Back = true;
            if ((Stick.Pressed & Pad.START) != 0) hit[(int)Act.Pause] = true;
        }
        // the stick and the cross move through menus, and repeat when held
        int dir = PadUp ? 1 : PadDown ? 2 : PadLeft ? 3 : PadRight ? 4 : 0;
        if (dir != 0) UsingPad = true;
        bool go = false; if (dir != lastDir) { go = dir != 0; repeat = 0.38f; } else if (dir != 0 && (repeat -= dt) <= 0) { go = true; repeat = 0.11f; }
        lastDir = dir; if (go) { if (dir == 1) Up = true; if (dir == 2) Down = true; if (dir == 3) Left = true; if (dir == 4) Right = true; }
    }

    bool PadUp { get { return Stick.Y1 > 0.55f || (Stick.Buttons & Pad.UP) != 0; } }
    bool PadDown { get { return Stick.Y1 < -0.55f || (Stick.Buttons & Pad.DOWN) != 0; } }
    bool PadLeft { get { return Stick.X1 < -0.36f || (Stick.Buttons & Pad.LEFT) != 0; } }
    bool PadRight { get { return Stick.X1 > 0.36f || (Stick.Buttons & Pad.RIGHT) != 0; } }

    public bool Hit(Act a) { return hit[(int)a]; }

    // ---- two players ---------------------------------------------------------------------------------------------
    // Either the first player has the keyboard and the second the controller, or they share the keyboard:
    // the arrows and the keys right of M for the first, WASD and the keys around it for the second.
    static readonly int[][] One = { new int[] { 37 }, new int[] { 39 }, new int[] { 38 }, new int[] { 40 }, new int[] { 38, 0xBC }, new int[] { 0xBE, 0x60 }, null, null, null, null, new int[] { 0xBF, 0x6E }, new int[] { 'L' }, new int[] { 0xBA, 'K' } };
    static readonly int[][] Two = { new int[] { 'A' }, new int[] { 'D' }, new int[] { 'W' }, new int[] { 'S' }, new int[] { 'W', 32 }, new int[] { 'F' }, null, null, null, null, new int[] { 'T' }, new int[] { 'Q' }, new int[] { 'E' } };
    public const string OneHint = "ARROWS move and jump   . flare   / throw   L shield   ; rope", TwoHint = "WASD move and jump   F flare   T throw   Q shield   E rope";
    public bool Shared { get { return save.two == 1; } }

    bool Down1(int[] l) { foreach (int k in l) if (term.Held(k, k, k)) return true; return false; }
    bool Hit1(int[] l) { foreach (int k in l) if (term.Pressed.Contains(k)) return true; return false; }
    Inp Split(int[][] m)
    {
        Inp i = new Inp(); i.L = Down1(m[0]); i.R = Down1(m[1]); i.U = Down1(m[2]); i.D = Down1(m[3]); i.Jump = Down1(m[4]); i.JumpP = Hit1(m[4]); i.Flare = Down1(m[5]); i.FlareP = Hit1(m[5]); i.ThrowP = Hit1(m[10]); i.Shield = Down1(m[11]); i.Rope = Down1(m[12]); return i;
    }
    // What a player does this frame. player: 0 alone, 1 or 2 when there are two.
    public Inp Read(int player)
    {
        if (player != 0 && Shared) return Split(player == 1 ? One : Two);
        Inp i = new Inp(); bool keys = player != 2, pads = player != 1; bool[] h = player == 0 ? hit : player == 1 ? hitKey : hitPad;
        i.L = keys && KeyHeld(Act.Left) || pads && PadLeft; i.R = keys && KeyHeld(Act.Right) || pads && PadRight; i.U = keys && KeyHeld(Act.Up) || pads && PadUp; i.D = keys && KeyHeld(Act.Down) || pads && PadDown;
        i.Jump = Hold(Act.Jump, keys, pads) || keys && save.upJumps && KeyHeld(Act.Up); i.JumpP = h[(int)Act.Jump]; i.Flare = Hold(Act.Flare, keys, pads); i.FlareP = h[(int)Act.Flare]; i.ThrowP = h[(int)Act.Throw]; i.Shield = Hold(Act.Shield, keys, pads); i.Rope = Hold(Act.Rope, keys, pads);
        return i;
    }
    bool Hold(Act a, bool keys, bool pads) { return keys && KeyHeld(a) || pads && (save.pad[(int)a] & Stick.Buttons) != 0; }
    bool KeyHeld(Act a) { foreach (int k in save.keys[(int)a]) if (term.Held(k, k, k)) return true; return false; }
    public bool Held(Act a)
    {
        if (KeyHeld(a) || (save.pad[(int)a] & Stick.Buttons) != 0) return true;
        switch (a)
        {
            case Act.Left: return PadLeft;
            case Act.Right: return PadRight;
            case Act.Up: return PadUp;
            case Act.Down: return PadDown;
            case Act.Jump: return save.upJumps && KeyHeld(Act.Up);
        }
        return false;
    }

    // ---- changing them ----------------------------------------------------------------------------------------

    // Gives an action a new key. If that leaves another action without any, the two swap, so nothing is ever out of reach.
    public static bool Bind(Save s, Act act, int key, bool add)
    {
        if (!Allowed(key)) return false;
        int a = (int)act; int old = s.keys[a][0]; List<int> mine = new List<int>(add ? s.keys[a] : new int[0]);
        if (Has(s.keys[a], key)) { if (!add) s.keys[a] = new int[] { key }; return true; }
        if (add && mine.Count >= 3) mine.RemoveAt(2);
        for (int b = 0; b < Count; b++)
        {
            if (b == a || !Has(s.keys[b], key)) continue;
            List<int> l = new List<int>(s.keys[b]); l.Remove(key);
            if (l.Count == 0) { l.Add(old); mine.Remove(old); }
            s.keys[b] = l.ToArray();
        }
        mine.Add(key); s.keys[a] = mine.ToArray(); return true;
    }
    public static bool BindPad(Save s, Act act, int button)
    {
        if (act < Act.Jump || button == Pad.START || (button & 15) != 0) return false; // moving and pausing stay where they are
        button &= -button; int a = (int)act, old = s.pad[a] & ~Pad.START; old &= -old;
        for (int b = 0; b < Count; b++) if (b != a && (s.pad[b] & button) != 0) { s.pad[b] &= ~button; if (s.pad[b] == 0 && (b == (int)Act.Jump || b == (int)Act.Flare)) s.pad[b] = old != button ? old : 0; }
        s.pad[a] = button | (act == Act.Pause ? Pad.START : 0); Repair(s.keys, s.pad); return true;
    }

    public static string KeyName(int k)
    {
        if (k >= 'A' && k <= 'Z' || k >= '0' && k <= '9') return ((char)k).ToString();
        if (k >= 0x70 && k <= 0x87) return "F" + (k - 0x6F);
        if (k >= 0x60 && k <= 0x69) return "NUM " + (k - 0x60);
        switch (k)
        {
            case 37: return "LEFT ARROW"; case 39: return "RIGHT ARROW"; case 38: return "UP ARROW"; case 40: return "DOWN ARROW"; case 32: return "SPACE"; case 9: return "TAB"; case 8: return "BACKSPACE";
            case 16: return "SHIFT"; case 17: return "CTRL"; case 33: return "PAGE UP"; case 34: return "PAGE DOWN"; case 35: return "END"; case 36: return "HOME"; case 45: return "INSERT"; case 46: return "DELETE";
            case 0x6A: return "NUM *"; case 0x6B: return "NUM +"; case 0x6D: return "NUM -"; case 0x6E: return "NUM ."; case 0x6F: return "NUM /";
            case 0xBA: return ";"; case 0xBB: return "="; case 0xBC: return ","; case 0xBD: return "-"; case 0xBE: return "."; case 0xBF: return "/"; case 0xC0: return "`"; case 0xDB: return "["; case 0xDC: return "\\"; case 0xDD: return "]"; case 0xDE: return "'";
        }
        return "KEY " + k;
    }
    public static string PadName(int mask)
    {
        List<string> l = new List<string>(); int[] b = { Pad.A, Pad.B, Pad.X, Pad.Y, Pad.LB, Pad.RB, Pad.LT, Pad.RT, Pad.START, Pad.VIEW, 0x40, 0x80 }; string[] n = { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "MENU", "VIEW", "LEFT STICK", "RIGHT STICK" };
        for (int i = 0; i < b.Length; i++) if ((mask & b[i]) != 0) l.Add(n[i]);
        return l.Count == 0 ? "-" : string.Join(" ", l.ToArray());
    }
    public string KeysOf(Act a) { List<string> l = new List<string>(); foreach (int k in save.keys[(int)a]) l.Add(KeyName(k)); return string.Join(", ", l.ToArray()); }
    // the name to show in a hint: the button of whatever was used last
    public string Hint(Act a)
    {
        if (UsingPad && a < Act.Jump) return Names[(int)a].ToUpperInvariant();
        if (UsingPad) { string p = PadName(save.pad[(int)a]); int cut = p.IndexOf(' '); return cut > 0 ? p.Substring(0, cut) : p; }
        return KeyName(save.keys[(int)a][0]);
    }
}
