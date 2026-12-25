// The memory of your best run through a chapter: where you were, thirty times a second, and when you lit each lantern.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

public sealed class Rival
{
    public const int Rate = 30; const float Fine = 16;
    readonly List<int> xs = new List<int>(), ys = new List<int>(); readonly List<bool> right = new List<bool>();
    public float time; public int layout; public float[] split = new float[32];

    public void Add(float x, float y, int face) { if (xs.Count < Rate * 3600) { xs.Add((int)Math.Round(x * Fine)); ys.Add((int)Math.Round(y * Fine)); right.Add(face > 0); } }
    public int Length { get { return xs.Count; } }

    public bool At(float t, out float x, out float y, out int face)
    {
        float p = t * Rate; int i = (int)p; x = y = 0; face = 1; if (i < 0 || i >= xs.Count) return false;
        int j = Math.Min(xs.Count - 1, i + 1); float f = p - i; if (Math.Abs(xs[j] - xs[i]) + Math.Abs(ys[j] - ys[i]) > 24 * Fine) f = 0; // it went back to a lantern: do not slide across the level
        x = (xs[i] + (xs[j] - xs[i]) * f) / Fine; y = (ys[i] + (ys[j] - ys[i]) * f) / Fine; face = right[i] ? 1 : -1; return true;
    }

    static string FileFor(string folder, int chapter) { return Path.Combine(Path.Combine(folder, "ghosts"), "chapter" + (chapter + 1) + ".txt"); }

    // Null when there is none, when it is damaged, or when the chapter has changed since.
    public static Rival Load(string folder, int chapter, int layout)
    {
        if (folder == null) return null;
        try
        {
            string f = FileFor(folder, chapter); if (!File.Exists(f)) return null; string[] l = File.ReadAllLines(f); if (l.Length < 5 || l[0] != "smallest sun ghost 1" || int.Parse(l[1]) != layout) return null;
            Rival r = new Rival(); r.layout = layout; r.time = float.Parse(l[2], CultureInfo.InvariantCulture); string[] s = l[3].Split(','); for (int i = 0; i < Math.Min(s.Length, 32); i++) r.split[i] = float.Parse(s[i], CultureInfo.InvariantCulture);
            int x = 0, y = 0; foreach (string p in l[4].Split(' ')) { if (p.Length == 0) continue; string[] q = p.Split(','); x += int.Parse(q[0]); y += int.Parse(q[1]); r.xs.Add(x); r.ys.Add(y); r.right.Add(q[2] == "1"); }
            return r.xs.Count < 2 ? null : r;
        }
        catch { return null; }
    }
    public void Store(string folder, int chapter)
    {
        if (folder == null || xs.Count < 2) return;
        try
        {
            string f = FileFor(folder, chapter); Directory.CreateDirectory(Path.GetDirectoryName(f)); StringBuilder b = new StringBuilder(); int x = 0, y = 0;
            for (int i = 0; i < xs.Count; i++) { b.Append(xs[i] - x).Append(',').Append(ys[i] - y).Append(',').Append(right[i] ? '1' : '0').Append(' '); x = xs[i]; y = ys[i]; }
            string[] s = new string[split.Length]; for (int i = 0; i < s.Length; i++) s[i] = split[i].ToString("0.000", CultureInfo.InvariantCulture);
            string tmp = f + ".tmp"; File.WriteAllLines(tmp, new string[] { "smallest sun ghost 1", layout.ToString(), time.ToString("0.000", CultureInfo.InvariantCulture), string.Join(",", s), b.ToString() });
            if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f);
        }
        catch { }
    }
}
