// Flames and hats. They cost star shards, but buying one never lowers the number of shards you have found.
public sealed class Outfit
{
    public string name; public int cost, core, mid, tip; // colours of a flame, from the inside out
    public Outfit(string n, int c, int a, int b, int d) { name = n; cost = c; core = a; mid = b; tip = d; }
}

public static class Wardrobe
{
    public static readonly Outfit[] Flames = {
        new Outfit("Ember", 0, 0xFFFBE0, 0xFFC040, 0xFF7820), new Outfit("Deep blue", 3, 0xE0F4FF, 0x4CA8FF, 0x2050F0), new Outfit("Forest green", 3, 0xF0FFD8, 0x70E850, 0x20A838), new Outfit("Violet", 3, 0xF4E4FF, 0xB868FF, 0x6828E0),
        new Outfit("Rose", 3, 0xFFECF0, 0xFF7CA8, 0xF02868), new Outfit("White gold", 5, 0xFFFFF4, 0xFFE8A8, 0xF0B848), new Outfit("Rainbow", 6, 0xFFFFFF, 0xFFC040, 0xFF4080) };
    public static readonly Outfit[] Hats = {
        new Outfit("No hat", 0, 0, 0, 0), new Outfit("Flower", 1, 0xFFE070, 0xFF90C0, 0x50B060), new Outfit("Party hat", 2, 0xFFFFFF, 0xFF60A0, 0x40B0FF), new Outfit("Winter hat", 2, 0xFFFFFF, 0xD83838, 0xF0F0F8), new Outfit("Top hat", 3, 0x7A3038, 0x3A3448, 0x2A2438), new Outfit("Crown", 5, 0xFF5070, 0xFFD848, 0xE09820) };
    public const int GoldWorth = 3, Rainbow = 6;

    static int Hue(float h) { h -= (float)System.Math.Floor(h); float r = System.Math.Abs(h * 6 - 3) - 1, g = 2 - System.Math.Abs(h * 6 - 2), b = 2 - System.Math.Abs(h * 6 - 4); return Renderer.Rgb(r * 255, g * 255, b * 255); }
    public static int Core(int flame) { return Flames[flame].core; }
    public static int Mid(int flame, float t) { return flame == Rainbow ? Renderer.Mix(Hue(t * 0.35f), 0xFFFFFF, 0.25f) : Flames[flame].mid; }
    public static int Tip(int flame, float t) { return flame == Rainbow ? Hue(t * 0.35f + 0.22f) : Flames[flame].tip; }
}
