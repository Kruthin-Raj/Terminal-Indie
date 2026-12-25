// The small part of OpenGL that the HD version needs, loaded straight from the graphics driver.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

public static class GL
{
    public const int TRIANGLES = 4, FLOAT = 0x1406, UBYTE = 0x1401, TEX2D = 0x0DE1, RGBA = 0x1908, BGRA = 0x80E1, RED = 0x1903, RGBA8 = 0x8058, RGBA16F = 0x881A, R32F = 0x822E,
        BLEND = 0x0BE2, ONE = 1, ONE_MINUS_SRC_ALPHA = 0x0303, COLOR_BIT = 0x4000, FRAMEBUFFER = 0x8D40, COLOR0 = 0x8CE0, ARRAY = 0x8892, STREAM = 0x88E0,
        VERTEX = 0x8B31, FRAGMENT = 0x8B30, LINEAR = 0x2601, NEAREST = 0x2600, REPEAT = 0x2901, CLAMP = 0x812F, MIPLINEAR = 0x2703;

    [DllImport("opengl32", EntryPoint = "glViewport")] public static extern void Viewport(int x, int y, int w, int h);
    [DllImport("opengl32", EntryPoint = "glClearColor")] public static extern void ClearColor(float r, float g, float b, float a);
    [DllImport("opengl32", EntryPoint = "glClear")] public static extern void Clear(int m);
    [DllImport("opengl32", EntryPoint = "glEnable")] public static extern void Enable(int c);
    [DllImport("opengl32", EntryPoint = "glDisable")] public static extern void Disable(int c);
    [DllImport("opengl32", EntryPoint = "glBlendFunc")] public static extern void BlendFunc(int a, int b);
    [DllImport("opengl32", EntryPoint = "glDrawArrays")] public static extern void DrawArrays(int m, int f, int n);
    [DllImport("opengl32", EntryPoint = "glGenTextures")] static extern void GenTextures(int n, out int t);
    [DllImport("opengl32", EntryPoint = "glDeleteTextures")] static extern void DeleteTextures(int n, ref int t);
    [DllImport("opengl32", EntryPoint = "glBindTexture")] static extern void BindTexture(int t, int id);
    [DllImport("opengl32", EntryPoint = "glTexParameteri")] static extern void TexParameter(int t, int n, int v);
    [DllImport("opengl32", EntryPoint = "glTexImage2D")] static extern void TexImage(int t, int l, int f, int w, int h, int b, int ef, int ty, IntPtr p);
    [DllImport("opengl32", EntryPoint = "glPixelStorei")] static extern void PixelStore(int n, int v);
    [DllImport("opengl32", EntryPoint = "glReadPixels")] public static extern void ReadPixels(int x, int y, int w, int h, int f, int t, IntPtr p);
    [DllImport("opengl32", EntryPoint = "glGetString")] static extern IntPtr GetStr(int n);
    [DllImport("opengl32", EntryPoint = "glGetError")] public static extern int GetError();
    [DllImport("opengl32", EntryPoint = "glFinish")] public static extern void Finish();
    [DllImport("opengl32")] static extern IntPtr wglGetProcAddress(string n);
    [DllImport("opengl32")] static extern IntPtr wglCreateContext(IntPtr dc);
    [DllImport("opengl32")] static extern bool wglMakeCurrent(IntPtr dc, IntPtr rc);
    [DllImport("opengl32")] static extern bool wglDeleteContext(IntPtr rc);
    [DllImport("gdi32")] static extern int ChoosePixelFormat(IntPtr dc, ref Pfd p);
    [DllImport("gdi32")] static extern bool SetPixelFormat(IntPtr dc, int f, ref Pfd p);
    [DllImport("gdi32")] static extern bool SwapBuffers(IntPtr dc);
    [DllImport("user32")] static extern IntPtr GetDC(IntPtr w);
    [StructLayout(LayoutKind.Sequential)]
    struct Pfd { public ushort size, ver; public uint flags; public byte type, bits, rb, rs, gb, gs, bb, bs, ab, @as, acb, ar, ag, abb, aa, depth, stencil, aux, layer, res; public uint lm, vm, dm; }

    delegate int I_I(int a); delegate void V_I(int a); delegate void V_II(int a, int b); delegate void V_nI(int n, out int a);
    delegate void SrcF(int s, int n, string[] src, int[] len); delegate void GetIv(int s, int n, out int v); delegate void LogF(int s, int max, out int len, StringBuilder b);
    delegate int I_V(); delegate int LocF(int p, string n); delegate void U1i(int l, int v); delegate void U4f(int l, float a, float b, float c, float d);
    delegate void DataF(int t, IntPtr n, float[] d, int u); delegate void AttrF(int i, int n, int t, bool norm, int stride, IntPtr o);
    delegate void DelF(int n, ref int a); delegate void V_I2(int p);
    delegate void FbTexF(int t, int a, int tt, int tex, int l); delegate void DrawBufF(int n, int[] b); delegate bool SwapF(int n);
    static I_I createShader, checkFb; static V_I compile, link, use, enableAttr, bindVao, activeTex, genMip; static V_II attach, bindBuf, bindFb; static V_nI genBuf, genVao, genFb;
    static SrcF source; static GetIv shaderIv, progIv; static LogF shaderLog, progLog; static I_V createProg; static LocF loc; static U1i u1i; static U4f u4f;
    static DelF delFb; static V_I2 delProg, delShader;
    static DataF bufData; static AttrF attr; static FbTexF fbTex; static DrawBufF drawBufs; static SwapF swapInt;

    static IntPtr dc, rc; public static string Name = "";

    static T F<T>(string n) where T : class
    {
        IntPtr p = wglGetProcAddress(n); long v = p.ToInt64();
        if (v >= -1 && v <= 3) throw new Exception("This graphics driver is missing " + n);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
    }

    public static void Attach(IntPtr window)
    {
        dc = GetDC(window); Pfd p = new Pfd(); p.size = (ushort)Marshal.SizeOf(typeof(Pfd)); p.ver = 1; p.flags = 4 | 0x20 | 1; p.bits = 32; p.ab = 8;
        int f = ChoosePixelFormat(dc, ref p); if (f == 0 || !SetPixelFormat(dc, f, ref p)) throw new Exception("Could not set up the window for 3D graphics.");
        rc = wglCreateContext(dc); if (rc == IntPtr.Zero || !wglMakeCurrent(dc, rc)) throw new Exception("Could not start OpenGL.");
        Name = Marshal.PtrToStringAnsi(GetStr(0x1F01)) + " / OpenGL " + Marshal.PtrToStringAnsi(GetStr(0x1F02));
        createShader = F<I_I>("glCreateShader"); compile = F<V_I>("glCompileShader"); source = F<SrcF>("glShaderSource"); shaderIv = F<GetIv>("glGetShaderiv"); shaderLog = F<LogF>("glGetShaderInfoLog");
        createProg = F<I_V>("glCreateProgram"); attach = F<V_II>("glAttachShader"); link = F<V_I>("glLinkProgram"); progIv = F<GetIv>("glGetProgramiv"); progLog = F<LogF>("glGetProgramInfoLog"); use = F<V_I>("glUseProgram");
        loc = F<LocF>("glGetUniformLocation"); u1i = F<U1i>("glUniform1i"); u4f = F<U4f>("glUniform4f"); activeTex = F<V_I>("glActiveTexture"); genMip = F<V_I>("glGenerateMipmap");
        genBuf = F<V_nI>("glGenBuffers"); bindBuf = F<V_II>("glBindBuffer"); bufData = F<DataF>("glBufferData"); genVao = F<V_nI>("glGenVertexArrays"); bindVao = F<V_I>("glBindVertexArray");
        enableAttr = F<V_I>("glEnableVertexAttribArray"); attr = F<AttrF>("glVertexAttribPointer"); genFb = F<V_nI>("glGenFramebuffers"); bindFb = F<V_II>("glBindFramebuffer"); fbTex = F<FbTexF>("glFramebufferTexture2D");
        delFb = F<DelF>("glDeleteFramebuffers"); delProg = F<V_I2>("glDeleteProgram"); delShader = F<V_I2>("glDeleteShader");
        checkFb = F<I_I>("glCheckFramebufferStatus"); drawBufs = F<DrawBufF>("glDrawBuffers");
        try { swapInt = F<SwapF>("wglSwapIntervalEXT"); } catch { swapInt = null; }
        PixelStore(0x0CF5, 1); PixelStore(0x0D05, 1);
    }
    public static bool VSync(int n) { return swapInt != null && swapInt(n); }
    public static void Swap() { SwapBuffers(dc); }
    public static void Detach() { if (rc != IntPtr.Zero) { wglMakeCurrent(IntPtr.Zero, IntPtr.Zero); wglDeleteContext(rc); rc = IntPtr.Zero; } }

    public static int Texture(int internalFormat, int w, int h, int format, int type, IntPtr data, int min, int mag, int wrap)
    {
        int t; GenTextures(1, out t); BindTexture(TEX2D, t); TexImage(TEX2D, 0, internalFormat, w, h, 0, format, type, data);
        TexParameter(TEX2D, 0x2801, min); TexParameter(TEX2D, 0x2800, mag); TexParameter(TEX2D, 0x2802, wrap); TexParameter(TEX2D, 0x2803, wrap);
        if (min == MIPLINEAR) genMip(TEX2D);
        return t;
    }
    public static int Texture<A>(int internalFormat, int w, int h, int format, int type, A[] data, int min, int mag, int wrap) where A : struct
    {
        GCHandle g = GCHandle.Alloc(data, GCHandleType.Pinned);
        try { return Texture(internalFormat, w, h, format, type, g.AddrOfPinnedObject(), min, mag, wrap); } finally { g.Free(); }
    }
    public static void Delete(ref int t) { if (t != 0) DeleteTextures(1, ref t); t = 0; }
    public static void Bind(int unit, int tex) { activeTex(0x84C0 + unit); BindTexture(TEX2D, tex); }

    public static int Target(params int[] tex)
    {
        int f; genFb(1, out f); bindFb(FRAMEBUFFER, f); int[] b = new int[tex.Length];
        for (int i = 0; i < tex.Length; i++) { fbTex(FRAMEBUFFER, COLOR0 + i, TEX2D, tex[i], 0); b[i] = COLOR0 + i; }
        drawBufs(b.Length, b); int s = checkFb(FRAMEBUFFER); if (s != 0x8CD5) throw new Exception("Graphics target not supported (" + s.ToString("X") + ")");
        return f;
    }
    public static void DeleteTarget(ref int f) { if (f != 0) delFb(1, ref f); f = 0; }
    public static void DeleteProgram(ref int p) { if (p != 0) { delProg(p); locs.Clear(); } p = 0; }
    public static void To(int fbo, int w, int h) { bindFb(FRAMEBUFFER, fbo); Viewport(0, 0, w, h); }

    static int Shader(int kind, string src, string name)
    {
        int s = createShader(kind), ok, n; source(s, 1, new string[] { src }, new int[] { src.Length }); compile(s); shaderIv(s, 0x8B81, out ok);
        if (ok == 0) { StringBuilder b = new StringBuilder(8192); shaderLog(s, 8192, out n, b); throw new Exception("Shader " + name + ": " + b); }
        return s;
    }
    public static int Program(string name, string vs, string fs)
    {
        int p = createProg(), ok, n, v = Shader(VERTEX, vs, name), f = Shader(FRAGMENT, fs, name); attach(p, v); attach(p, f); link(p); delShader(v); delShader(f); progIv(p, 0x8B82, out ok);
        if (ok == 0) { StringBuilder b = new StringBuilder(8192); progLog(p, 8192, out n, b); throw new Exception("Shader link " + name + ": " + b); }
        return p;
    }
    static readonly System.Collections.Generic.Dictionary<string, int> locs = new System.Collections.Generic.Dictionary<string, int>(); static int cur;
    public static void Use(int p) { cur = p; use(p); }
    static int L(string n) { string k = cur + n; int l; if (!locs.TryGetValue(k, out l)) { l = loc(cur, n); locs[k] = l; } return l; }
    public static void Set(string n, float a, float b, float c, float d) { u4f(L(n), a, b, c, d); }
    public static void Set(string n, int rgb, float a) { u4f(L(n), (rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a); }
    public static void Tex(string n, int unit) { u1i(L(n), unit); }

    public static int Vao(out int buffer, params int[] sizes)
    {
        int v; genVao(1, out v); bindVao(v); genBuf(1, out buffer); bindBuf(ARRAY, buffer); int stride = 0, o = 0; foreach (int s in sizes) stride += s;
        for (int i = 0; i < sizes.Length; i++) { enableAttr(i); attr(i, sizes[i], FLOAT, false, stride * 4, (IntPtr)(o * 4)); o += sizes[i]; }
        return v;
    }
    public static void DrawVerts(int vao, int buffer, float[] d, int floats, int stride) { bindVao(vao); bindBuf(ARRAY, buffer); bufData(ARRAY, (IntPtr)(floats * 4), d, STREAM); DrawArrays(TRIANGLES, 0, floats / stride); }
}
