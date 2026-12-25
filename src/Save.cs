// Progress and settings. Written so that a crash, a damaged file or two open copies of the game cannot lose anything.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

public sealed class Save
{
    public const int Version = 2;
    // progress
    public int unlocked = 1; public bool finished; public int[] shards = new int[Levels.Count]; public float[] best = new float[Levels.Count];
    public int powers, golds, flames = 1, hats = 1; // bits: what was found, which chapters gave their golden shard, what was bought
    // settings
    public int flame, hat; public int two; public bool moth = true; // two players: 0 no, 1 sharing the keyboard, 2 keyboard and controller
    public bool music = true, gentle, blocks, letters, race, rumble = true, upJumps = true, window, showFps = true; public int musicVol = 7, soundVol = 8;
    public int quality, scale, limit;                       // quality: 0 auto, 1 low, 2 medium, 3 high. scale: 0 full, 1 three quarters, 2 half. limit: 0 display, 1 half, 2 quarter
    public int[][] keys = Controls.DefaultKeys(); public int[] pad = Controls.DefaultPad();
    string file;

    public int Total { get { int n = 0; foreach (int s in shards) for (int i = 0; i < 3; i++) n += s >> i & 1; return n; } }
    static int Bits(int m) { int n = 0; for (; m != 0; m &= m - 1) n++; return n; }
    public int Purse // what is left to spend
    {
        get { int n = Total + Bits(golds) * Wardrobe.GoldWorth; for (int i = 0; i < Wardrobe.Flames.Length; i++) if ((flames >> i & 1) != 0) n -= Wardrobe.Flames[i].cost; for (int i = 0; i < Wardrobe.Hats.Length; i++) if ((hats >> i & 1) != 0) n -= Wardrobe.Hats[i].cost; return n; }
    }
    public bool SecretOpen { get { return finished && Total >= Levels.AllShards; } }
    public bool Open(int chapter) { return chapter < Levels.Main ? chapter < unlocked : SecretOpen; }
    public string Folder { get { return file == null ? null : Path.GetDirectoryName(file); } }

    public static Save Load(string file)
    {
        Save s = new Save(); s.file = file;
        int version = s.Read(file); if (version < 0) version = s.Read(file + ".bak");          // fall back to the previous copy
        if (version >= 0 && version < Version)
        {
            // The chapters have changed since: old times no longer mean anything. Everything else is kept, and so is the old file.
            try { string old = Path.Combine(Path.GetDirectoryName(file), "save-before-update.txt"); if (!File.Exists(old) && File.Exists(file)) File.Copy(file, old); } catch { }
            Array.Clear(s.best, 0, s.best.Length);
        }
        return s;
    }

    static int Num(string v, int lo, int hi, int otherwise) { int n; return int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? Math.Max(lo, Math.Min(hi, n)) : otherwise; }

    // Returns the version of the file, 1 for files from before there were versions, or -1 when there is nothing usable.
    int Read(string path)
    {
        string[] all; try { if (!File.Exists(path)) return -1; all = File.ReadAllLines(path); } catch { return -1; }
        int version = 1, known = 0;
        foreach (string line in all)
        {
            int e = line.IndexOf('='); if (e < 0) continue;
            string k = line.Substring(0, e).Trim(); string[] v = line.Substring(e + 1).Trim().Split(','); bool on = v[0] == "1"; known++;
            switch (k)
            {
                case "version": version = Num(v[0], 1, 9999, 1); break;
                case "unlocked": unlocked = Num(v[0], 1, Levels.Main, 1); break;
                case "finished": finished = on; break;
                case "shards": for (int i = 0; i < Math.Min(v.Length, Levels.Count); i++) shards[i] = Num(v[i], 0, 7, 0); break;
                case "best":
                    for (int i = 0; i < Math.Min(v.Length, Levels.Count); i++) { float f; if (float.TryParse(v[i], NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f > 0 && f < 360000) best[i] = f; }
                    break;
                case "music": music = on; break;
                case "sound": if (!on) soundVol = 0; break;     // from older files
                case "musicvolume": musicVol = Num(v[0], 0, 10, 7); break;
                case "soundvolume": soundVol = Num(v[0], 0, 10, 8); break;
                case "powers": powers = Num(v[0], 0, Power.All, 0); break;
                case "golds": golds = Num(v[0], 0, (1 << Levels.Main) - 1, 0); break;
                case "flames": flames = Num(v[0], 0, (1 << Wardrobe.Flames.Length) - 1, 1) | 1; break;
                case "hats": hats = Num(v[0], 0, (1 << Wardrobe.Hats.Length) - 1, 1) | 1; break;
                case "flame": flame = Num(v[0], 0, Wardrobe.Flames.Length - 1, 0); break;
                case "hat": hat = Num(v[0], 0, Wardrobe.Hats.Length - 1, 0); break;
                case "two": two = Num(v[0], 0, 2, 0); break;
                case "moth": moth = on; break;
                case "gentle": gentle = on; break;
                case "blocks": blocks = on; break;
                case "letters": letters = on; break;
                case "race": race = on; break;
                case "rumble": rumble = on; break;
                case "upjumps": upJumps = on; break;
                case "window": window = on; break;
                case "showfps": showFps = on; break;
                case "quality": quality = Num(v[0], 0, 3, 0); break;
                case "scale": scale = Num(v[0], 0, 2, 0); break;
                case "limit": limit = Num(v[0], 0, 2, 0); break;
                default:
                    known--;
                    for (int a = 0; a < Controls.Count; a++)
                    {
                        if (k == "key." + (Act)a)
                        {
                            List<int> l = new List<int>(); foreach (string x in v) { int n = Num(x, 0, 255, 0); if (Controls.Allowed(n) && l.Count < 3 && !l.Contains(n)) l.Add(n); }
                            if (l.Count > 0) keys[a] = l.ToArray();
                        }
                        if (k == "pad." + (Act)a) pad[a] = Num(v[0], 0, 0x3FFFF, pad[a]);
                    }
                    break;
            }
        }
        if (known == 0) return -1;
        if ((flames >> flame & 1) == 0) flame = 0; if ((hats >> hat & 1) == 0) hat = 0; // only what you own
        Controls.Repair(keys, pad); return version;
    }

    public void Store()
    {
        if (file == null) return;
        try
        {
            // Another copy of the game may have saved in the meantime: keep the best of both.
            Save disk = new Save(); if (disk.Read(file) == Version)
            {
                unlocked = Math.Max(unlocked, disk.unlocked); finished |= disk.finished; powers |= disk.powers; golds |= disk.golds; flames |= disk.flames; hats |= disk.hats;
                for (int i = 0; i < Levels.Count; i++) { shards[i] |= disk.shards[i]; if (disk.best[i] > 0 && (best[i] <= 0 || disk.best[i] < best[i])) best[i] = disk.best[i]; }
            }
            List<string> l = new List<string>(); string[] b = new string[best.Length]; for (int i = 0; i < b.Length; i++) b[i] = best[i].ToString("0.000", CultureInfo.InvariantCulture);
            l.Add("version=" + Version); l.Add("unlocked=" + unlocked); l.Add("finished=" + (finished ? 1 : 0)); l.Add("shards=" + string.Join(",", shards)); l.Add("best=" + string.Join(",", b));
            l.Add("powers=" + powers); l.Add("golds=" + golds); l.Add("flames=" + flames); l.Add("hats=" + hats); l.Add("flame=" + flame); l.Add("hat=" + hat); l.Add("two=" + two); l.Add("moth=" + (moth ? 1 : 0));
            l.Add("music=" + (music ? 1 : 0)); l.Add("musicvolume=" + musicVol); l.Add("soundvolume=" + soundVol); l.Add("gentle=" + (gentle ? 1 : 0)); l.Add("blocks=" + (blocks ? 1 : 0)); l.Add("letters=" + (letters ? 1 : 0));
            l.Add("race=" + (race ? 1 : 0)); l.Add("rumble=" + (rumble ? 1 : 0)); l.Add("upjumps=" + (upJumps ? 1 : 0)); l.Add("window=" + (window ? 1 : 0)); l.Add("showfps=" + (showFps ? 1 : 0)); l.Add("quality=" + quality); l.Add("scale=" + scale); l.Add("limit=" + limit);
            for (int a = 0; a < Controls.Count; a++) { l.Add("key." + (Act)a + "=" + string.Join(",", keys[a])); l.Add("pad." + (Act)a + "=" + pad[a]); }
            string tmp = file + ".tmp"; File.WriteAllLines(tmp, l.ToArray());
            if (File.Exists(file)) File.Replace(tmp, file, file + ".bak"); else File.Move(tmp, file);
        }
        catch { } // a full or read-only disk must not stop the game
    }
}
