using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// A volume kept as a 2-D atlas: its Z slices laid side by side, <see cref="Tiles"/> to a row. Every kernel reads
    /// and writes volumes in this form, so nothing needs compute shaders or 3-D render targets.
    /// The layout rule is the prototype's (proto/glx_atlas.py), so the same kernels see the same texels.
    /// </summary>
    public sealed class Atlas
    {
        public readonly int X, Y, Z, Tiles, Rows;
        public readonly RenderTextureFormat Format;
        public readonly FilterMode Filter;
        public int Wrap;                 // 0 clamp to edge, 1 zero outside, 2 repeat (applied by the kernels' sampler)
        public RenderTexture Tex;
        static Texture2D syncTex;
        /// <summary>
        /// Wait until the graphics card has done everything asked of it so far (one texel of a render texture is read
        /// back, which cannot be answered before the work that came before it). For timing a frame's parts: the card
        /// works behind the processor, and a stopwatch round a pass times only the asking.
        /// </summary>
        public static void Sync(RenderTexture rt)
        {
            if (rt == null) return;
            if (syncTex == null) syncTex = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            syncTex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
            RenderTexture.active = old;
        }

        public Atlas[] Mip;              // coarser levels, built by Kernels.BuildMips

        public int Width { get { return Tiles * X; } }
        public int Height { get { return Rows * Y; } }
        public Vector4 Dim { get { return new Vector4(X, Y, Z, Tiles); } }

        public Atlas(int x, int y, int z, RenderTextureFormat format, FilterMode filter = FilterMode.Bilinear, int wrap = 0, int tiles = 0)
        {
            X = x; Y = y; Z = z; Format = format; Filter = filter; Wrap = wrap;
            if (tiles <= 0)
            {
                tiles = Mathf.CeilToInt(Mathf.Sqrt((float)z * y / x));
                tiles = Mathf.Max(1, Mathf.Min(tiles, Mathf.Min(16384 / x, z)));
            }
            Tiles = tiles;
            Rows = Mathf.CeilToInt((float)z / tiles);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Tex = Make();
            Clear(Color.clear);
            MakeMs += sw.Elapsed.TotalMilliseconds;
        }
        /// <summary>For the log: the time spent making volumes' textures, and how many were made new and how many were kept ones.</summary>
        public static double MakeMs;
        public static int MadeNew, MadeKept;

        // Textures of volumes that have been given up, kept for the next volume of the same make. A long trail makes two
        // windows and drops three every few seconds, each some twenty volumes and 210 MB: making and freeing them was a
        // hitch each time (a quarter of the frames over twice the middle one in ksp/build/run_s21).
        static readonly Dictionary<long, Stack<RenderTexture>> spare = new Dictionary<long, Stack<RenderTexture>>();
        static int spareCount;
        static long spareBytes;                             // what the kept textures hold on the graphics card
        // (Two windows' worth is kept: one for a blast's own window in the frame of the blast, one for the fire's or a
        // trail's. It was 160 textures, some four windows and near a gigabyte, on a card and a PC that other programs
        // need too: on 2026-11-24 this PC had 0.05 to 0.4 GB of memory free while the test game ran.)
        public const long SpareBudget = 480L << 20;
        /// <summary>(p217, Tune.SpareMB) the kept textures' budget now: Tune.SpareMB if set, else SpareBudget; no more than
        /// SpareLimit where the card's memory guard has set one (p251).</summary>
        static long SpareBudgetNow
        {
            get
            {
                long b = Tune.SpareMB >= 0f ? (long)Tune.SpareMB << 20 : SpareBudget;
                return SpareLimit >= 0 ? System.Math.Min(b, SpareLimit) : b;
            }
        }
        /// <summary>(p251) The kept textures' budget the card's memory guard has set while the card is short, bytes; -1: none.</summary>
        public static long SpareLimit = -1;
        /// <summary>(p251) Free kept textures until what is kept fits the budget now.</summary>
        public static void TrimSpare()
        {
            long budget = SpareBudgetNow;
            if (spareBytes <= budget) return;
            foreach (var st in spare.Values)
                while (st.Count > 0 && spareBytes > budget)
                {
                    var t = st.Pop(); spareCount--;
                    if (t == null) continue;
                    long b = BytesOf(t.width, t.height, t.format);
                    spareBytes = System.Math.Max(0L, spareBytes - b);
                    LiveBytes -= b; t.Release(); UnityEngine.Object.Destroy(t);
                }
            if (spareCount <= 0) spareBytes = 0;
        }
        long Bytes
        {
            get
            {
                int bpp = Format == RenderTextureFormat.ARGBFloat ? 16 : Format == RenderTextureFormat.ARGBHalf ? 8 : Format == RenderTextureFormat.RGFloat ? 8
                        : Format == RenderTextureFormat.RGHalf ? 4 : Format == RenderTextureFormat.RFloat ? 4 : Format == RenderTextureFormat.RHalf ? 2 : Format == RenderTextureFormat.R8 ? 1 : 8;
                return (long)Width * Height * bpp;
            }
        }
        long Kind { get { return ((long)Width << 40) | ((long)Height << 16) | ((long)(int)Format << 4) | (long)(int)Filter; } }

        /// <summary>Free the kept textures (when the scene is left).</summary>
        public static void FreeSpare()
        {
            foreach (var st in spare.Values) foreach (var t in st) if (t != null) { LiveBytes -= BytesOf(t.width, t.height, t.format); t.Release(); UnityEngine.Object.Destroy(t); }
            spare.Clear(); spareCount = 0; spareBytes = 0;
            recipe.Clear(); asks.Clear(); asksCount = 0; asksFrame = -1;      // (p215: a new scene starts its own)
            SpareLimit = -1;                                                  // (p251: and the guard reads the card afresh)
        }

        RenderTexture Make()
        {
            if (Tune.MakeAhead > 0.5f) Ask();
            Stack<RenderTexture> st;
            if (spare.TryGetValue(Kind, out st))
                while (st.Count > 0)
                {
                    var old = st.Pop(); spareCount--; spareBytes = System.Math.Max(0L, spareBytes - Bytes);
                    if (old != null && old.IsCreated()) { MadeKept++; return old; }         // (the constructor clears it)
                    if (old != null) LiveBytes -= BytesOf(old.width, old.height, old.format);
                }
            MadeNew++;
            return NewTexture(Width, Height, Format, Filter);
        }

        static RenderTexture NewTexture(int width, int height, RenderTextureFormat format, FilterMode filter)
        {
            var rt = new RenderTexture(width, height, 0, format, RenderTextureReadWrite.Linear);
            rt.filterMode = filter;
            rt.wrapMode = TextureWrapMode.Clamp;
            rt.useMipMap = false;
            rt.autoGenerateMips = false;
            rt.anisoLevel = 0;
            rt.Create();
            LiveBytes += BytesOf(width, height, format);
            return rt;
        }

        /// <summary>
        /// (2026-12-18, session 457) What the volumes' textures hold on the graphics card, the kept ones (SpareBytes) among
        /// them, for the lag record. Session 455 flew a climb at the high settings with this PC's card 15.6 to 15.9 GB full
        /// of its 16 (a language model's server held 9 of them) and every frame some 10 ms slower than session 453's: how
        /// much of that the smoke's own volumes were, nothing in a flight's record said.
        /// </summary>
        public static long LiveBytes;
        public static long SpareBytes { get { return spareBytes; } }

        // ---- (p215, Tune.MakeAhead) the next window's volumes made ahead, a few a frame ----
        // A window is made in one frame, its volumes with it, some seventy at the high settings. Those the spare stacks do not
        // hold are made new, and the card's driver makes room for them in that frame: a climb's trail windows, the game's
        // first flight, stuttered 57 to 138 ms in the frames after each was made while their number grew (session 450's t0;
        // its second flight's 21 ms, the driver's room freed by the first). What a frame that made a window asked for, kind by
        // kind, is kept as the recipe for the next, and Ahead makes what of it the spare stacks lack, so many textures a
        // frame and within their budget, so that the next window finds them made.
        sealed class Want { public int W, H, Count; public RenderTextureFormat F; public FilterMode Fi; }
        static Dictionary<long, Want> asks = new Dictionary<long, Want>(), recipe = new Dictionary<long, Want>();
        static int asksFrame = -1, asksCount;
        public static int MadeAhead;
        void Ask()
        {
            if (asksFrame != Time.frameCount) { CloseAsks(); asksFrame = Time.frameCount; }
            Want w;
            if (!asks.TryGetValue(Kind, out w)) asks[Kind] = w = new Want { W = Width, H = Height, F = Format, Fi = Filter };
            w.Count++; asksCount++;
        }
        static void CloseAsks()
        {
            // (a frame that asked for a window's worth, a dozen volumes or more, is the recipe for the next)
            if (asksCount >= 12) { var r = recipe; recipe = asks; asks = r; }
            asks.Clear(); asksCount = 0;
        }
        static long BytesOf(int width, int height, RenderTextureFormat format)
        {
            int bpp = format == RenderTextureFormat.ARGBFloat ? 16 : format == RenderTextureFormat.ARGBHalf ? 8 : format == RenderTextureFormat.RGFloat ? 8
                    : format == RenderTextureFormat.RGHalf ? 4 : format == RenderTextureFormat.RFloat ? 4 : format == RenderTextureFormat.RHalf ? 2 : format == RenderTextureFormat.R8 ? 1 : 8;
            return (long)width * height * bpp;
        }
        /// <summary>(p215) Make up to <paramref name="most"/> of the textures the last window's recipe wants and the spare stacks
        /// lack, cleared, into the spare stacks. Once a frame, after the frame's windows are made.</summary>
        public static void Ahead(int most)
        {
            if (asksFrame >= 0 && asksFrame != Time.frameCount) { CloseAsks(); asksFrame = -1; }
            foreach (var kv in recipe)
            {
                if (most <= 0) return;
                var w = kv.Value;
                long bytes = BytesOf(w.W, w.H, w.F);
                Stack<RenderTexture> st;
                if (!spare.TryGetValue(kv.Key, out st)) spare[kv.Key] = st = new Stack<RenderTexture>();
                while (st.Count < w.Count && most > 0 && spareBytes + bytes <= SpareBudgetNow)
                {
                    var rt = NewTexture(w.W, w.H, w.F, w.Fi);
                    var old = RenderTexture.active;
                    RenderTexture.active = rt;
                    GL.Clear(false, true, Color.clear);
                    RenderTexture.active = old;
                    st.Push(rt); spareCount++; spareBytes += bytes; most--; MadeAhead++;
                }
            }
        }

        public void Clear(Color c)
        {
            var old = RenderTexture.active;
            RenderTexture.active = Tex;
            GL.Clear(false, true, c);
            RenderTexture.active = old;
            if (Mip != null) foreach (var m in Mip) m.Clear(c);
        }

        // ---- scratch volumes, one set for every window of a size ----
        // Volumes that hold nothing between one call and the next (what a step's advection writes before it changes
        // places with the smoke, what a step works in, the sun depth's second copy) were each window's own: seven of
        // the eleven volumes of the smoke's grid a window has, 118 MB of 185 at the high level. Windows are stepped and
        // lit one after another, so one set serves all windows of one size. Whoever uses them changes PICTURES with
        // them (SwapWith), never the volumes themselves: the volumes are everybody's.
        sealed class Lent { public Atlas[] Vol; public int Users; }
        static readonly Dictionary<string, Lent> lent = new Dictionary<string, Lent>();
        public static Atlas[] Borrow(string what, int count, int x, int y, int z, RenderTextureFormat format, FilterMode filter = FilterMode.Bilinear, int wrap = 0)
        {
            string key = what + ":" + x + "x" + y + "x" + z;
            Lent l;
            if (!lent.TryGetValue(key, out l) || l.Vol[0].Tex == null || !l.Vol[0].Tex.IsCreated())
            {
                l = new Lent { Vol = new Atlas[count] };
                for (int i = 0; i < count; i++) l.Vol[i] = new Atlas(x, y, z, format, filter, wrap);
                lent[key] = l;
            }
            l.Users++;
            return l.Vol;
        }
        public static void GiveBack(Atlas[] vol)
        {
            string key = null;
            foreach (var kv in lent) if (kv.Value.Vol == vol) key = kv.Key;
            if (key != null)
            {
                if (--lent[key].Users > 0) return;
                lent.Remove(key);
            }
            foreach (var v in vol) if (v != null && v.Tex != null) v.Release();       // (the last user's, or a set that was replaced)
        }

        /// <summary>Exchange the pictures of two atlases of the same shape (ping-pong after an in-place kernel).</summary>
        public void SwapWith(Atlas other)
        {
            var t = Tex; Tex = other.Tex; other.Tex = t;
        }

        public void Release()
        {
            if (Tex != null)
            {
                // kept for the next volume of the same make, up to two windows' worth
                Stack<RenderTexture> st;
                if (!spare.TryGetValue(Kind, out st)) spare[Kind] = st = new Stack<RenderTexture>();
                if (spareBytes + Bytes <= SpareBudgetNow && Tex.IsCreated()) { st.Push(Tex); spareCount++; spareBytes += Bytes; }
                else { LiveBytes -= Bytes; Tex.Release(); UnityEngine.Object.Destroy(Tex); }
                Tex = null;
            }
            if (Mip != null) foreach (var m in Mip) m.Release();
        }

        public static RenderTextureFormat FormatOf(string name)
        {
            switch (name)
            {
                case "rgba16f": return RenderTextureFormat.ARGBHalf;
                case "rgba32f": return RenderTextureFormat.ARGBFloat;
                case "r16f": return RenderTextureFormat.RHalf;
                case "r32f": return RenderTextureFormat.RFloat;
                case "r8": return RenderTextureFormat.R8;
                default: throw new ArgumentException("no such format: " + name);
            }
        }
    }

    /// <summary>One kernel: a material on one of the bundle's shaders, drawn as a full-screen triangle into atlases.</summary>
    public sealed class Kernel
    {
        public readonly Material Mat;
        public readonly string Name;
        // (up to 8 volumes at once, Direct3D 11's targets: p205's holdsum.comp writes five, session 405; with four arrays here
        // its fifth threw in Run and stopped the simulated air, session 404)
        static readonly RenderBuffer[][] buffers = { null, new RenderBuffer[1], new RenderBuffer[2], new RenderBuffer[3], new RenderBuffer[4],
                                                     new RenderBuffer[5], new RenderBuffer[6], new RenderBuffer[7], new RenderBuffer[8] };

        public Kernel(string name, Shader shader)
        {
            Name = name;
            Mat = new Material(shader);
            Mat.hideFlags = HideFlags.HideAndDontSave;
        }

        // Property ids are looked up once per name: no strings are built while the game runs (that would feed the
        // garbage collector every frame, and a collection is a visible hitch).
        sealed class TexIds { public int Tex, Dim, Wrap; public string WrapName; public int[] MipTex = new int[Kernels.Mips - 1], MipDim = new int[Kernels.Mips - 1]; public string[] MipName = new string[Kernels.Mips - 1]; }
        readonly Dictionary<string, TexIds> texIds = new Dictionary<string, TexIds>();
        readonly Dictionary<string, int> ids = new Dictionary<string, int>(), intIds = new Dictionary<string, int>();
        static readonly int outDim = Shader.PropertyToID("uOutDim_f");

        int Id(string name)
        {
            int id;
            if (!ids.TryGetValue(name, out id)) ids[name] = id = Shader.PropertyToID(name);
            return id;
        }
        int IntId(string name)
        {
            int id;
            if (!intIds.TryGetValue(name, out id)) intIds[name] = id = Shader.PropertyToID(name + "_f");
            return id;
        }

        /// <summary>Bind a volume as an input: its picture, its shape, its edge behaviour, and its mip levels if it has them.</summary>
        public Kernel Tex(string name, Atlas a)
        {
            TexIds t;
            if (!texIds.TryGetValue(name, out t))
            {
                t = new TexIds { Tex = Shader.PropertyToID(name), Dim = Shader.PropertyToID(name + "_dim_f"), Wrap = Shader.PropertyToID(name + "_wrap_f"), WrapName = name + "_wrap_f" };
                for (int i = 0; i < t.MipTex.Length; i++)
                {
                    t.MipTex[i] = Shader.PropertyToID(name + "_m" + (i + 1));
                    t.MipDim[i] = Shader.PropertyToID(name + "_m" + (i + 1) + "_dim_f");
                    t.MipName[i] = name + "_m" + (i + 1);
                }
                texIds[name] = t;
            }
            Mat.SetTexture(t.Tex, a.Tex);
            Mat.SetVector(t.Dim, J(name, t.Dim, a.Dim));
            // (p179b: turned too, ViewJitter 16; the name kept with the ids since 2026-12-23: built here for every volume bound,
            // it was a new string each time, a few hundred a step, most of the 50 KB of garbage a tick the steps made, session 600)
            float wrap = J(t.WrapName, t.Wrap, (float)a.Wrap);
            Mat.SetFloat(t.Wrap, wrap);
            if (Fixed != null)                                          // (p180)
            {
                Held(t.Dim, name, " shape", a.Dim);
                Held(t.Wrap, name, " edge mode", new Vector4(wrap, 0f, 0f, 0f));
                if (a.Mip != null)
                    for (int i = 0; i < a.Mip.Length && i < t.MipTex.Length; i++) Held(t.MipDim[i], t.MipName[i], " shape", a.Mip[i].Dim);
            }
            if (a.Mip != null)
                for (int i = 0; i < a.Mip.Length && i < t.MipTex.Length; i++)
                {
                    Mat.SetTexture(t.MipTex[i], a.Mip[i].Tex);
                    Mat.SetVector(t.MipDim[i], J(t.MipName[i], t.MipDim[i], a.Mip[i].Dim));
                }
            if (Watch && Watched)
            {
                Saw(name, t.Tex, a.Dim, a.Tex);
                Saw(t.WrapName, t.Wrap, new Vector4(wrap, 0f, 0f, 0f), null);
                if (a.Mip != null)
                    for (int i = 0; i < a.Mip.Length && i < t.MipTex.Length; i++) Saw(t.MipName[i], t.MipTex[i], a.Mip[i].Dim, a.Mip[i].Tex);
            }
            return this;
        }

        public Kernel Flat(string name, Texture t) { int id = Id(name); Mat.SetTexture(id, t); if (Watch && Watched) Saw(name, id, Vector4.zero, t); return this; }
        /// <summary>Another volume in the place of one of a volume's coarser levels (after Tex has bound the volume itself):
        /// level is 1 for cells twice the size, 2 for four times, and so on.</summary>
        public Kernel LevelAs(string name, int level, Atlas a)
        {
            TexIds t;
            if (!texIds.TryGetValue(name, out t) || level < 1 || level > t.MipTex.Length) return this;
            Mat.SetTexture(t.MipTex[level - 1], a.Tex);
            Mat.SetVector(t.MipDim[level - 1], J(t.MipName[level - 1], t.MipDim[level - 1], a.Dim));
            if (Fixed != null) Held(t.MipDim[level - 1], t.MipName[level - 1], " shape", a.Dim);     // (p180)
            if (Watch && Watched) Saw(t.MipName[level - 1], t.MipTex[level - 1], a.Dim, a.Tex);
            return this;
        }
        public Kernel F(string name, float v) { int id = Id(name); v = J(name, id, v); Mat.SetFloat(id, v); if (Fixed != null) Held(id, name, null, new Vector4(v, 0f, 0f, 0f)); if (Watch && Watched) Saw(name, id, new Vector4(v, 0f, 0f, 0f), null); return this; }
        public Kernel V(string name, Vector4 v) { int id = Id(name); v = J(name, id, v); Mat.SetVector(id, v); if (Fixed != null) Held(id, name, null, v); if (Watch && Watched) Saw(name, id, v, null); return this; }
        public Kernel V(string name, Vector3 v) { int id = Id(name); var v4 = J(name, id, new Vector4(v.x, v.y, v.z, 0f)); Mat.SetVector(id, v4); if (Fixed != null) Held(id, name, null, v4); if (Watch && Watched) Saw(name, id, v4, null); return this; }
        /// <summary>An integer value: Unity materials carry floats, so the kernels read "name_f" and round.</summary>
        public Kernel I(string name, int v) { int id = IntId(name); float f = J(name, id, (float)v); Mat.SetFloat(id, f); if (Fixed != null) Held(id, name, null, new Vector4(f, 0f, 0f, 0f)); if (Watch && Watched) Saw(name, id, new Vector4(f, 0f, 0f, 0f), null); return this; }
        public Kernel I3(string name, int x, int y, int z) { int id = IntId(name); var v4 = J(name, id, new Vector4(x, y, z, 0f)); Mat.SetVector(id, v4); if (Fixed != null) Held(id, name, null, v4); if (Watch && Watched) Saw(name, id, v4, null); return this; }

        // ---- (p180, 2026-12-08) A release program's values packed in as constants (kgen's release.json, ReleaseValues.cs):
        // each value set on it is held against its constant, and one that differs (a test's Tune, a volume of another shape
        // or edge mode) sets the release programs aside for the rest of the game, told in the log once: the picture passes
        // draw with the generic programs from their next draw (View.Pick), the one draw before that with the constants.
        public Dictionary<int, Vector4> Fixed;
        public static string SetAside;
        void Held(int id, string name, string what, Vector4 v)
        {
            Vector4 c;
            if (SetAside != null || !Fixed.TryGetValue(id, out c)) return;
            for (int i = 0; i < 4; i++)
                if (Mathf.Abs(v[i] - c[i]) > 1e-6f * Mathf.Max(1f, Mathf.Abs(c[i])))       // (the value jitter's one bit passes)
                {
                    SetAside = name + what + " " + v.ToString("G7") + " against its constant " + c.ToString("G7");
                    Debug.Log("[SmokeLab] the picture pass's release programs set aside for the game (" + Name + "): " + SetAside);
                    return;
                }
        }

        // ---- (p178c, 2026-12-08, for tests: Tune.ViewJitter) The values of the groups in JitterMask (SmokeView.GroupOf names each
        // value's group) drawn with their lowest bit turned over every other frame: the same picture to a part in ten million,
        // but values the graphics driver cannot take for constants. Session 337: NVIDIA's driver builds the picture pass's
        // program again for the values it is handed, and draws with a version twice as dear until it has (p178b): which
        // values' folding is worth that?
        public static int JitterMask;
        public static System.Func<string, int> GroupOf;
        readonly Dictionary<int, int> groups = new Dictionary<int, int>();
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit)]
        struct Bits { [System.Runtime.InteropServices.FieldOffset(0)] public float F; [System.Runtime.InteropServices.FieldOffset(0)] public int I; }
        static float Turn(float f) { if (float.IsNaN(f) || float.IsInfinity(f)) return f; var b = new Bits { F = f }; b.I ^= 1; return b.F; }
        bool Jittered(string name, int id)
        {
            if (JitterMask == 0 || !Watched || (Time.frameCount & 1) == 0 || GroupOf == null) return false;
            int g;
            if (!groups.TryGetValue(id, out g)) groups[id] = g = GroupOf(name);
            return (g & JitterMask) != 0;
        }
        float J(string name, int id, float v) { return Jittered(name, id) ? Turn(v) : v; }
        Vector4 J(string name, int id, Vector4 v) { return Jittered(name, id) ? new Vector4(Turn(v.x), Turn(v.y), Turn(v.z), Turn(v.w)) : v; }

        // ---- (p178b, 2026-12-08, for tests: Tune.ValueWatch 1) Which of a picture pass's values change only now and then.
        // NVIDIA's driver builds the picture pass's program again in pieces at the same times after each blast (6 to 15, 42
        // to 48 and 70 to 76 s, sessions 335 and 336), the picture twice as dear meanwhile, with none of the draw keys (p178)
        // changing then; a driver may build versions of a program for the values it is handed. Each value and volume a
        // watched kernel is drawn with is kept, one for each draw of a frame, with the time it last changed: one that held
        // still for 3 s or more and then changes is told in the log (six times at most), and every 20 s which changed and
        // how often. What a draw is made with is what was set last before it (SmokeView.Draw calls WatchDrawn then).
        public bool Watched;
        public static bool Watch;                          // (SmokeView sets it each draw from Tune.ValueWatch)
        public static int WatchDraw;                       // (the draw of the frame this is: the passes share programs)
        sealed class Seen { public string Name; public Vector4 V, Now; public Texture T, NowT; public bool Pending; public float Since; public int Changes, Logged; }
        Dictionary<long, Seen> seen;
        float watchFrom;
        int watchDraws;

        void Saw(string name, int id, Vector4 v, Texture t)
        {
            if (seen == null) { seen = new Dictionary<long, Seen>(); watchFrom = Time.realtimeSinceStartup; watchDraws = 0; }
            long key = ((long)id << 3) | (long)(WatchDraw & 7);
            Seen s;
            if (!seen.TryGetValue(key, out s))
                seen[key] = s = new Seen { Name = WatchDraw > 0 ? name + " (draw " + (WatchDraw + 1) + ")" : name, V = v, T = t, Since = Time.realtimeSinceStartup };
            s.Now = v; s.NowT = t; s.Pending = true;
        }

        /// <summary>(p178b) Before each draw of a watched kernel: what it is drawn with now against what it was drawn with before.</summary>
        public void WatchDrawn()
        {
            if (seen == null) return;
            float now = Time.realtimeSinceStartup;
            foreach (var s in seen.Values)
            {
                if (!s.Pending) continue;
                s.Pending = false;
                if (s.Now.x == s.V.x && s.Now.y == s.V.y && s.Now.z == s.V.z && s.Now.w == s.V.w && ReferenceEquals(s.NowT, s.T)) continue;
                if (now - s.Since >= 3f && s.Logged < 6)
                {
                    s.Logged++;
                    Debug.Log("[SmokeLab] value watch: " + Name + ": " + s.Name + " held " + (now - s.Since).ToString("F1") + " s, now " + Say(s.Now, s.NowT) + " (was " + Say(s.V, s.T) + ")");
                }
                s.V = s.Now; s.T = s.NowT; s.Since = now; s.Changes++;
            }
            watchDraws++;
            if (now - watchFrom < 20f) return;
            var sb = new System.Text.StringBuilder("[SmokeLab] value watch, " + Name + ", the last " + (now - watchFrom).ToString("F0") + " s (" + watchDraws + " draws), changed: ");
            int still = 0;
            foreach (var s in seen.Values)
            {
                if (s.Changes == 0) { still++; continue; }
                sb.Append(s.Name).Append(' ').Append(s.Changes).Append("; ");
                s.Changes = 0;
            }
            sb.Append(still).Append(" held still");
            Debug.Log(sb.ToString());
            watchFrom = now; watchDraws = 0;
        }

        /// <summary>(p178b) A kept kernel handed out again: what it was drawn with before is forgotten.</summary>
        public void WatchForget() { seen = null; }

        /// <summary>(p179, for tests: Tune.ValueDump) Every value (not volume) the kernel was last drawn with in a frame's
        /// first draw, a line each with its group (GroupOf), for the program to be packed with them as constants
        /// (ksp/build/bake_from_dump.py writes kgen's bakes/bake1.json from them).</summary>
        public void WatchDump(string why)
        {
            if (seen == null) return;
            int k = 0;
            foreach (var s in seen.Values)
            {
                if (s.Name.IndexOf(" (draw", System.StringComparison.Ordinal) >= 0) continue;
                bool vol = !ReferenceEquals(s.T, null);
                if (vol && s.V == Vector4.zero) continue;               // (a flat texture: no shape to give)
                // (p179b: a volume's shape as the program reads it, name_dim_f, in its volume's group)
                Debug.Log("[SmokeLab] value dump, " + Name + ": " + (vol ? s.Name + "_dim_f" : s.Name) + " " + (GroupOf != null ? GroupOf(s.Name) : 0) + " " + Say(s.V, null));
                k++;
            }
            Debug.Log("[SmokeLab] value dump, " + Name + ": " + k + " values in all (" + why + ")");
        }

        static string Say(Vector4 v, Texture t)
        {
            string s = "(" + v.x.ToString("R") + ", " + v.y.ToString("R") + ", " + v.z.ToString("R") + ", " + v.w.ToString("R") + ")";
            if (ReferenceEquals(t, null)) return s;
            return t ? t.GetType().Name + " " + t.GetInstanceID() + " " + t.width + "x" + t.height + " " + s : "a texture since destroyed " + s;
        }

        /// <summary>
        /// For measuring only (Tune.SlowCard): every pass is drawn so many times over. A kernel reads only what it does
        /// not write and nothing is blended, so the result is the same; the graphics card does that many times the
        /// work, as one that many times slower would have to, and the processor asks hardly more than once.
        /// </summary>
        public static int Repeat = 1;
        /// <summary>For measuring only: the passes drawn since the game began, each counted once however many times
        /// Repeat draws it over (p90). A small window's step costs by its passes, not its cells (METHOD.md 7zm).</summary>
        public static int Runs;

        /// <summary>(Tune.BoxTakes, session 384) Packed with box.hlsl's vertex program (pack.py's BOXED, Kernels.BoxedKernel): drawn
        /// over a box of the volume's cells (RunBox); Run draws it over all of them.</summary>
        public bool Boxed;
        static readonly int boxLo = Shader.PropertyToID("uBoxLo"), boxN = Shader.PropertyToID("uBoxN"), boxOut = Shader.PropertyToID("uBoxOut");

        /// <summary>
        /// (Tune.BoxTakes, session 384) Draw into one to four volumes of the same shape over a box of their cells only: from
        /// <paramref name="lo"/>, <paramref name="n"/> cells across. Only for a kernel packed with box.hlsl's vertex program
        /// (Boxed): two triangles a slice of the box, each over the box's cells in that slice's place in the atlas.
        /// </summary>
        public void RunBox(Vector3Int lo, Vector3Int n, params Atlas[] outs)
        {
            var o = outs[0];
            Mat.SetVector(outDim, o.Dim);
            Mat.SetVector(boxLo, new Vector4(lo.x, lo.y, lo.z, 0f));
            Mat.SetVector(boxN, new Vector4(n.x, n.y, n.z, o.Tiles));
            Mat.SetVector(boxOut, new Vector4(o.Width, o.Height, o.X, o.Y));
            if (outs.Length == 1) Graphics.SetRenderTarget(o.Tex);
            else
            {
                var b = buffers[outs.Length];
                for (int i = 0; i < outs.Length; i++) b[i] = outs[i].Tex.colorBuffer;
                Graphics.SetRenderTarget(b, o.Tex.depthBuffer);
            }
            Mat.SetPass(0);
            Runs++;
            for (int i = 0; i < Repeat; i++) Graphics.DrawProceduralNow(MeshTopology.Triangles, 6 * n.z, 1);
        }

        // (2026-12-23) Run and RunBox with one to five volumes named take them in an array of their own, used again: through the
        // params array, every pass made a new one (session 600: with the names above, 50 KB of garbage a tick in the steps and
        // 25 KB in the light, a launch's). Never nested: neither draws another pass.
        static readonly Atlas[][] outsOf = { null, new Atlas[1], new Atlas[2], new Atlas[3], new Atlas[4], new Atlas[5] };
        static Atlas[] Outs(Atlas a) { var o = outsOf[1]; o[0] = a; return o; }
        static Atlas[] Outs(Atlas a, Atlas b) { var o = outsOf[2]; o[0] = a; o[1] = b; return o; }
        static Atlas[] Outs(Atlas a, Atlas b, Atlas c) { var o = outsOf[3]; o[0] = a; o[1] = b; o[2] = c; return o; }
        static Atlas[] Outs(Atlas a, Atlas b, Atlas c, Atlas d) { var o = outsOf[4]; o[0] = a; o[1] = b; o[2] = c; o[3] = d; return o; }
        static Atlas[] Outs(Atlas a, Atlas b, Atlas c, Atlas d, Atlas e) { var o = outsOf[5]; o[0] = a; o[1] = b; o[2] = c; o[3] = d; o[4] = e; return o; }
        static void Let(Atlas[] o) { System.Array.Clear(o, 0, o.Length); }     // (no volume kept from being let go)
        public void Run(Atlas a) { var o = Outs(a); Run(o); Let(o); }
        public void Run(Atlas a, Atlas b) { var o = Outs(a, b); Run(o); Let(o); }
        public void Run(Atlas a, Atlas b, Atlas c) { var o = Outs(a, b, c); Run(o); Let(o); }
        public void Run(Atlas a, Atlas b, Atlas c, Atlas d) { var o = Outs(a, b, c, d); Run(o); Let(o); }
        public void Run(Atlas a, Atlas b, Atlas c, Atlas d, Atlas e) { var o = Outs(a, b, c, d, e); Run(o); Let(o); }
        public void RunBox(Vector3Int lo, Vector3Int n, Atlas a) { var o = Outs(a); RunBox(lo, n, o); Let(o); }
        public void RunBox(Vector3Int lo, Vector3Int n, Atlas a, Atlas b) { var o = Outs(a, b); RunBox(lo, n, o); Let(o); }
        public void RunBox(Vector3Int lo, Vector3Int n, Atlas a, Atlas b, Atlas c) { var o = Outs(a, b, c); RunBox(lo, n, o); Let(o); }
        public void RunBox(Vector3Int lo, Vector3Int n, Atlas a, Atlas b, Atlas c, Atlas d) { var o = Outs(a, b, c, d); RunBox(lo, n, o); Let(o); }
        public void RunBox(Vector3Int lo, Vector3Int n, Atlas a, Atlas b, Atlas c, Atlas d, Atlas e) { var o = Outs(a, b, c, d, e); RunBox(lo, n, o); Let(o); }

        /// <summary>Draw into one to eight volumes of the same shape.</summary>
        public void Run(params Atlas[] outs)
        {
            if (Boxed) { RunBox(Vector3Int.zero, new Vector3Int(outs[0].X, outs[0].Y, outs[0].Z), outs); return; }
            Mat.SetVector(outDim, outs[0].Dim);
            if (outs.Length == 1) Graphics.SetRenderTarget(outs[0].Tex);
            else
            {
                var b = buffers[outs.Length];
                for (int i = 0; i < outs.Length; i++) b[i] = outs[i].Tex.colorBuffer;
                Graphics.SetRenderTarget(b, outs[0].Tex.depthBuffer);
            }
            Mat.SetPass(0);
            Runs++;
            for (int i = 0; i < Repeat; i++) Graphics.DrawProceduralNow(MeshTopology.Triangles, 3, 1);
        }

        /// <summary>Draw into two plain pictures of one size at once.</summary>
        public void RunFlat(RenderTexture first, RenderTexture second)
        {
            var b = buffers[2];
            b[0] = first.colorBuffer; b[1] = second.colorBuffer;
            Graphics.SetRenderTarget(b, first.depthBuffer);
            Mat.SetPass(0);
            Runs++;
            for (int i = 0; i < Repeat; i++) Graphics.DrawProceduralNow(MeshTopology.Triangles, 3, 1);
        }

        /// <summary>
        /// Draw into two plain pictures at once, only this part of them (pixels; the kernel sees the pictures' own pixel
        /// numbers there). p143: the far picture pass draws the left half of pictures twice its width, the missile trails
        /// the right, and the near pass reads both from the same two textures (it has room for no more).
        /// </summary>
        public void RunFlat(RenderTexture first, RenderTexture second, Rect part)
        {
            var b = buffers[2];
            b[0] = first.colorBuffer; b[1] = second.colorBuffer;
            Graphics.SetRenderTarget(b, first.depthBuffer);
            GL.Viewport(part);
            Mat.SetPass(0);
            Runs++;
            for (int i = 0; i < Repeat; i++) Graphics.DrawProceduralNow(MeshTopology.Triangles, 3, 1);
            GL.Viewport(new Rect(0f, 0f, first.width, first.height));
        }

        /// <summary>(p173) Draw into three plain pictures of one size at once (a blast at sea's drops, sprayparts.comp).</summary>
        public void RunFlat(RenderTexture first, RenderTexture second, RenderTexture third)
        {
            var b = buffers[3];
            b[0] = first.colorBuffer; b[1] = second.colorBuffer; b[2] = third.colorBuffer;
            Graphics.SetRenderTarget(b, first.depthBuffer);
            Mat.SetPass(0);
            Runs++;
            for (int i = 0; i < Repeat; i++) Graphics.DrawProceduralNow(MeshTopology.Triangles, 3, 1);
        }

        /// <summary>(p173) Draw <paramref name="count"/> points into one to four volumes of the same shape, each put where its
        /// vertex program puts it (spraysplat.hlsl: a blast at sea's drops laid into a window's air cells, added up where
        /// they fall). Drawn once whatever Repeat says: what it draws adds up.</summary>
        public void RunPoints(int count, params Atlas[] outs)
        {
            Mat.SetVector(outDim, outs[0].Dim);
            if (outs.Length == 1) Graphics.SetRenderTarget(outs[0].Tex);
            else
            {
                var b = buffers[outs.Length];
                for (int i = 0; i < outs.Length; i++) b[i] = outs[i].Tex.colorBuffer;
                Graphics.SetRenderTarget(b, outs[0].Tex.depthBuffer);
            }
            Mat.SetPass(0);
            Runs++;
            Graphics.DrawProceduralNow(MeshTopology.Points, count, 1);
        }

        /// <summary>(p226) Draw <paramref name="vertices"/> vertices as triangles into two plain pictures of one size at once, each
        /// put where its vertex program puts it (earthdots.hlsl: an explosive's earth drawn as its clods). Drawn once whatever
        /// Repeat says: what it draws adds up.</summary>
        public void RunTris(int vertices, RenderTexture first, RenderTexture second)
        {
            var b = buffers[2];
            b[0] = first.colorBuffer; b[1] = second.colorBuffer;
            Graphics.SetRenderTarget(b, first.depthBuffer);
            Mat.SetPass(0);
            Runs++;
            Graphics.DrawProceduralNow(MeshTopology.Triangles, vertices, 1);
        }

        /// <summary>(p235b) Draw <paramref name="vertices"/> vertices as triangles into one plain picture, each put where its vertex
        /// program puts it (seafoamsplat.hlsl: a blast at sea's parcels laid in its foam field as round spots). Drawn once whatever
        /// Repeat says: what it draws adds up.</summary>
        public void RunTris(int vertices, RenderTexture target)
        {
            Graphics.SetRenderTarget(target);
            Mat.SetPass(0);
            Runs++;
            Graphics.DrawProceduralNow(MeshTopology.Triangles, vertices, 1);
        }

        /// <summary>Draw into a plain picture (the on-screen pass).</summary>
        public void RunFlat(RenderTexture target)
        {
            Graphics.SetRenderTarget(target);
            Mat.SetPass(0);
            Runs++;
            for (int i = 0; i < Repeat; i++) Graphics.DrawProceduralNow(MeshTopology.Triangles, 3, 1);
        }
    }

    /// <summary>The bundle of kernels, loaded once.</summary>
    public sealed class Kernels
    {
        readonly Dictionary<string, Shader> shaders = new Dictionary<string, Shader>();
        Kernel mipdown;
        public const int Mips = 6;

        public Kernels(string bundlePath)
        {
            var bundle = AssetBundle.LoadFromFile(bundlePath);
            if (bundle == null) throw new Exception("the kernel bundle could not be loaded: " + bundlePath);
            foreach (var s in bundle.LoadAllAssets<Shader>()) shaders[s.name] = s;
            bundle.Unload(false);
            mipdown = Get("mipdown");
        }

        public int Count { get { return shaders.Count; } }
        /// <summary>(p177) Whether the bundle holds a kernel of this name that this graphics system can run.</summary>
        public bool Has(string kernel) { Shader s; return shaders.TryGetValue("SmokeLab/" + kernel, out s) && s != null && s.isSupported; }

        bool warmed;
        /// <summary>
        /// Draw every kernel once into a scrap of texture, so the graphics driver builds them all now (while a scene is
        /// loading) and not on the first frame that has smoke in it, where the largest would cost a visible hitch.
        /// </summary>
        public void Warm()
        {
            if (warmed) return;
            warmed = true;
            var rt = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGBHalf);
            foreach (var s in shaders.Values)
            {
                // (one this card cannot run is not drawn: Get refuses it with a word, when a window asks for it)
                if (s == null || !s.isSupported) continue;
                // (p180: nor a generic picture program whose release twin is drawn in its place)
                if (Tune.ViewRelease > 0.5f && shaders.ContainsKey(s.name + "_release")) continue;
                var m = new Material(s);
                Graphics.SetRenderTarget(rt);
                m.SetPass(0);
                Graphics.DrawProceduralNow(MeshTopology.Triangles, 3, 1);
                UnityEngine.Object.Destroy(m);
            }
            Graphics.SetRenderTarget(null);
            RenderTexture.ReleaseTemporary(rt);
        }

        // Kernels given back by windows that were dropped, kept for the next window (Give). Until 2026-11-25 every
        // window made a material of its own for each of its 43 kernels and none was destroyed: a trail window a second
        // on the way to space, each a long frame in the making (ksp/build/run_s71), and ten thousand materials left
        // behind by one ascent.
        readonly Dictionary<string, Stack<Kernel>> spareKernels = new Dictionary<string, Stack<Kernel>>();
        readonly Dictionary<string, Material> asMade = new Dictionary<string, Material>();
        /// <summary>For the log: the time spent handing kernels out, and how many were made new and how many were kept ones.</summary>
        public static double GetMs;
        public static int GetNew, GetKept;

        /// <summary>(Tune.BoxTakes, session 384) The kernels pack.py packs with box.hlsl's vertex program (its BOXED: the same
        /// list), drawn over a box of cells (Kernel.RunBox): the hand-overs between windows and the box's copy back.</summary>
        public static bool BoxedKernel(string kernel)
        {
            return kernel.StartsWith("across_", StringComparison.Ordinal) || kernel.StartsWith("boxcopy_", StringComparison.Ordinal)
                || kernel.StartsWith("restrict2_", StringComparison.Ordinal) || kernel.StartsWith("overlay_", StringComparison.Ordinal);
        }

        public Kernel Get(string kernel)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Kernel got = null;
            Stack<Kernel> st;
            if (spareKernels.TryGetValue(kernel, out st))
                while (st.Count > 0 && got == null)
                {
                    var old = st.Pop();
                    if (old == null || old.Mat == null) continue;
                    // (as it was made: nothing the window before set on it is left, neither a volume nor a number)
                    Material first;
                    if (!asMade.TryGetValue(kernel, out first) || first == null)
                    {
                        first = new Material(old.Mat.shader);
                        first.hideFlags = HideFlags.HideAndDontSave;
                        asMade[kernel] = first;
                    }
                    old.Mat.CopyPropertiesFromMaterial(first);
                    old.WatchForget();                                  // (p178b)
                    got = old; GetKept++;
                }
            if (got == null)
            {
                Shader s;
                if (!shaders.TryGetValue("SmokeLab/" + kernel, out s)) throw new Exception("no kernel called " + kernel);
                if (!s.isSupported) throw new Exception("this graphics system cannot run the kernel " + kernel);
                got = new Kernel(kernel, s) { Boxed = BoxedKernel(kernel) && Has("boxcopy_pair0") }; GetNew++;
                if (kernel.EndsWith("_release", StringComparison.Ordinal))         // (p180)
                {
                    got.Fixed = ReleaseValues.Ids();
                    // (p185) and the picture pass's own count of windows, packed in as uNumWin: view_release seven,
                    // view_nwinC_release C (View.Pick draws each for its count alone; this holds it to that)
                    if (kernel.StartsWith("view", StringComparison.Ordinal))
                    {
                        int c = SmokeView.Max;
                        if (kernel.StartsWith("view_nwin", StringComparison.Ordinal))
                            int.TryParse(kernel.Substring(9, kernel.IndexOf('_', 9) - 9), out c);
                        got.Fixed = new Dictionary<int, Vector4>(got.Fixed);
                        got.Fixed[Shader.PropertyToID("uNumWin")] = got.Fixed[Shader.PropertyToID("uNumWin_f")] = new Vector4(c, 0f, 0f, 0f);
                        if (kernel == "view_nof_release") ReleaseValues.AddNearOverFar(got.Fixed);       // (p185c)
                        if (kernel.EndsWith("_alone_release", StringComparison.Ordinal)) ReleaseValues.AddNearAlone(got.Fixed);       // (p185e)
                    }
                }
            }
            GetMs += sw.Elapsed.TotalMilliseconds;
            return got;
        }

        /// <summary>Kernels a dropped window has no more use for: kept for the next (two dozen of a kind at the most).</summary>
        public void Give(List<Kernel> them)
        {
            if (them == null) return;
            foreach (var k in them)
            {
                if (k == null || k.Mat == null) continue;
                Stack<Kernel> st;
                if (!spareKernels.TryGetValue(k.Name, out st)) spareKernels[k.Name] = st = new Stack<Kernel>();
                if (st.Count < 24) st.Push(k); else UnityEngine.Object.Destroy(k.Mat);
            }
            them.Clear();
        }

        /// <summary>Build (or refresh) the coarser levels of a volume: each the mean of its 2 x 2 x 2 children. (p118,
        /// most: of the optical volume, the third channel of each coarse level the densest cell's extinction in the
        /// block, mipdown.comp uMaxB.)</summary>
        public void BuildMips(Atlas a, bool most = false)
        {
            if (a.Mip == null)
            {
                a.Mip = new Atlas[Mips - 1];
                for (int l = 1; l < Mips; l++)
                    a.Mip[l - 1] = new Atlas(Mathf.Max(1, a.X >> l), Mathf.Max(1, a.Y >> l), Mathf.Max(1, a.Z >> l), a.Format, a.Filter, a.Wrap);
            }
            var src = a;
            var keep = a.Mip; a.Mip = null;                  // bind level by level, without the chain
            for (int l = 1; l < Mips; l++)
            {
                var dst = keep[l - 1];
                mipdown.Tex("uSrc", src).I3("uDstN", dst.X, dst.Y, dst.Z).F("uMaxB", most ? (l == 1 ? 1f : 2f) : 0f).Run(dst);
                src = dst;
            }
            a.Mip = keep;
        }
    }
}
