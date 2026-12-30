using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmokeLab
{
    /// <summary>
    /// (session 614, 2026-12-28) Volumes as real 3-D textures, for the kernels that run as compute programs (Kernel.Way): today the
    /// picture pass. The air is worked out in atlases (Atlas.cs), flat pictures of a volume's slices, which any card can draw into. The
    /// picture reads the same cells some hundreds of times a ray, and each smooth look at an atlas is two looks and thirty instructions of
    /// finding the place. So what the picture reads is laid into a 3-D texture beside its atlas whenever it has changed (volumes.hlsl), and a
    /// look there is one look: the same picture in a third of the card's time (METHOD.md: a pad blast's 3.4 ms at 720p 1.1, a launch's 1.8 0.3).
    /// Where the card or the graphics system cannot (Can), or Tune.PicCard is 0, the picture is drawn from the atlases as before.
    /// </summary>
    public static class Volumes
    {
        static int can = -1;
        /// <summary>Whether this graphics system runs them: Direct3D 11's compute shaders over 3-D textures they may write (the programs are packed for it alone).</summary>
        public static bool Can
        {
            get
            {
                if (can < 0)
                {
                    // (at that level every card writes floats of these kinds into a texture of three dimensions: Direct3D asks it of them)
                    can = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.supportsComputeShaders && SystemInfo.graphicsShaderLevel >= 50 && SystemInfo.supports3DRenderTextures ? 1 : 0;
                    Debug.Log("[SmokeLab] the picture's volumes as 3-D textures: " + (can == 1 ? "this card can" : "not on this graphics system, drawn from the atlases"));
                }
                return can == 1;
            }
        }
        static bool failed;
        public static bool On { get { return Tune.PicCard > 0.5f && !failed && !doubt && lay[1] != null && Can; } }
        /// <summary>After an error in here: drawn from the atlases for the rest of the game.</summary>
        public static void Fail(System.Exception e)
        {
            if (!failed) Debug.LogWarning("[SmokeLab] the picture's 3-D volumes are left out for the rest of this game, it is drawn from the atlases: " + e);
            failed = true; want.Clear();
        }

        // ---- whether what the program makes can be seen
        // A graphics driver that does not do what it is asked says nothing: the picture is empty, or no numbers. So while an engine smokes or something burns in
        // a window in view the picture is looked at, three times in a game at the most, a second and a half apart (it is handed over some frames later, and nobody
        // waits for it): any smoke on it and it is never asked after again. None in all three, and one frame is drawn from the atlases and looked at in its turn: with
        // smoke on that one the computed picture is at fault, and it is drawn from the atlases from then on; with none on that either there was none to see (it lay
        // behind a hill, or under the picture's edge), and it is asked again half a minute on. What is no number is at fault at once. (Until the evening of 2026-12-28 three
        // looks with none were enough, and a window in view was: a shuttle filmed from half a kilometre off, its pad just under the picture, put it out of use.)
        static bool seen, doubt; static int looks; static float nextLook;
        /// <summary>For the log and the tests.</summary>
        public static string Looked = "not looked at yet";
        public static void Look(RenderTexture picture, bool smokes)
        {
            if (doubt && !smokes) { doubt = false; looks = 0; nextLook = Time.unscaledTime + 5f; }
            if (seen || failed || !smokes || Time.unscaledTime < nextLook || !SystemInfo.supportsAsyncGPUReadback) return;
            bool atlases = doubt;
            if (!atlases && (looks >= 3 || !On)) return;
            doubt = false;
            nextLook = Time.unscaledTime + 1.5f; int which = atlases ? 4 : ++looks;
            AsyncGPUReadback.Request(picture, 0, r =>
            {
                if (failed) return;
                if (r.hasError) { if (which >= 3) looks = 0; return; }
                var d = r.GetData<Vector4>(); int n = 0, some = 0, bad = 0;
                // (its fourth number: what of the light from behind comes through)
                for (int i = 0; i < d.Length; i += 13) { float a = d[i].w; n++; if (float.IsNaN(a) || float.IsInfinity(a)) bad++; else if (a < 0.98f) some++; }
                Looked = (which == 4 ? "drawn from the atlases" : "look " + which) + ": smoke on " + some + " of " + n + " places, no number on " + bad;
                if (which == 4)
                {
                    if (some > n / 500) Fail(new System.Exception("nothing on it three times, and smoke on the one drawn from the atlases (" + Looked + ")"));
                    else { looks = 0; nextLook = Time.unscaledTime + 30f; }
                }
                else if (bad > n / 50) Fail(new System.Exception("what the card made of it is no number (" + Looked + ")"));
                else if (some > 0) seen = true;
                else if (which == 3) { doubt = true; nextLook = 0f; }
            });
        }

        // ---- the programs that lay atlases into them, one to six at once ----
        static readonly ComputeShader[] lay = new ComputeShader[7];
        static readonly int dim = Shader.PropertyToID("uDim");
        static readonly int[] from = Ids("uFrom"), to = Ids("kTo");
        static int[] Ids(string stem) { var o = new int[6]; for (int i = 0; i < 6; i++) o[i] = Shader.PropertyToID(stem + i); return o; }
        public static void Program(string name, ComputeShader c)
        {
            if (name.StartsWith("SmokeLab/volumes_n", System.StringComparison.Ordinal)) lay[name[name.Length - 1] - '0'] = c;
        }

        // ---- one beside each atlas that is asked for ----
        static readonly List<Atlas> want = new List<Atlas>();
        static readonly Atlas[] some = new Atlas[6];

        /// <summary>The volume as a 3-D texture. What it holds now is laid in by the next Flush.</summary>
        public static RenderTexture Of(Atlas a)
        {
            if (a.Solid == null || !a.Solid.IsCreated()) { a.Solid = Make(a.X, a.Y, a.Z, a.Format, a.Filter, a.Wrap); a.SolidFrom = -1; }
            if (a.SolidFrom != a.Drawn) { a.SolidFrom = a.Drawn; want.Add(a); }
            return a.Solid;
        }

        /// <summary>Lay in what has changed of the volumes asked for since the last time (before the pass that reads them).</summary>
        public static void Flush()
        {
            if (want.Count == 0) return;
            for (int i = 0; i < want.Count; i++)
            {
                var a = want[i];
                if (a == null) continue;
                int n = 0;
                for (int j = i; j < want.Count && n < 6; j++)
                {
                    var b = want[j];
                    if (b == null || b.X != a.X || b.Y != a.Y || b.Z != a.Z || b.Tiles != a.Tiles) continue;
                    some[n++] = b; want[j] = null;
                }
                var c = lay[n];
                c.SetVector(dim, a.Dim);
                for (int j = 0; j < n; j++) { c.SetTexture(0, from[j], some[j].Tex); c.SetTexture(0, to[j], some[j].Solid); some[j] = null; }
                c.Dispatch(0, (a.X + 7) / 8, (a.Y + 7) / 8, (a.Z + 3) / 4);
                Laid++;
            }
            want.Clear();
        }
        /// <summary>For the log: how many times a program that lays them in was run.</summary>
        public static int Laid;

        static RenderTexture none;
        /// <summary>A volume of one empty cell, for what a program names and does not read.</summary>
        public static RenderTexture None { get { if (none == null || !none.IsCreated()) none = Make(1, 1, 1, RenderTextureFormat.ARGBHalf, FilterMode.Bilinear, 0); return none; } }

        /// <summary>A compute program run once over a scrap of a picture, so that the graphics driver makes it now and not in the first frame it is wanted in.</summary>
        public static void Try(string name, ComputeShader c, RenderTexture first, RenderTexture second)
        {
            if (name.StartsWith("SmokeLab/view", System.StringComparison.Ordinal))
            {
                int slots = SmokeView.Max, at = name.IndexOf("nwin", System.StringComparison.Ordinal);
                if (at >= 0) slots = name[at + 4] - '0';
                SmokeView.Named(c, slots);
                c.SetTexture(0, Kernel.to0, first); c.SetTexture(0, Kernel.to1, second);
                c.Dispatch(0, 1, 1, 1);
            }
            else if (name.StartsWith("SmokeLab/volumes_n", System.StringComparison.Ordinal))
            {
                int n = name[name.Length - 1] - '0'; var into = new RenderTexture[n];
                c.SetVector(dim, new Vector4(1f, 1f, 1f, 1f));
                for (int i = 0; i < n; i++) { into[i] = Make(1, 1, 1, RenderTextureFormat.ARGBHalf, FilterMode.Bilinear, 0); c.SetTexture(0, from[i], Texture2D.blackTexture); c.SetTexture(0, to[i], into[i]); }
                c.Dispatch(0, 1, 1, 1);
                foreach (var t in into) Free(t);
            }
        }

        // Textures of volumes that have been given up, kept for the next of the same make, as the atlases' are (Atlas.Release): making one
        // costs the frame it is made in.
        static readonly Dictionary<long, Stack<RenderTexture>> spare = new Dictionary<long, Stack<RenderTexture>>();
        /// <summary>What they hold of the card's memory, the spares too (counted in Atlas.LiveBytes as well).</summary>
        public static long Held;
        static long spareBytes;
        const long SpareMost = 200L << 20;
        static long Kind(int x, int y, int z, RenderTextureFormat f, FilterMode filter, int wrap) { return ((long)x << 48) | ((long)y << 34) | ((long)z << 20) | ((long)(int)f << 8) | ((long)(int)filter << 4) | (long)wrap; }
        static long Kind(RenderTexture t) { return Kind(t.width, t.height, t.volumeDepth, t.format, t.filterMode, t.wrapMode == TextureWrapMode.Repeat ? 2 : 0); }
        static long BytesOf(RenderTexture t) { return Atlas.BytesOf(t.width, t.height * t.volumeDepth, t.format); }

        static RenderTexture Make(int x, int y, int z, RenderTextureFormat format, FilterMode filter, int wrap)
        {
            Stack<RenderTexture> st;
            if (spare.TryGetValue(Kind(x, y, z, format, filter, wrap == 2 ? 2 : 0), out st))
                while (st.Count > 0)
                {
                    var old = st.Pop();
                    if (old == null) continue;
                    spareBytes -= BytesOf(old);
                    if (old.IsCreated()) return old;
                }
            var t = new RenderTexture(x, y, 0, format, RenderTextureReadWrite.Linear)
            {
                dimension = TextureDimension.Tex3D, volumeDepth = z, enableRandomWrite = true, filterMode = filter, wrapMode = wrap == 2 ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                useMipMap = false, autoGenerateMips = false, anisoLevel = 0, name = "smoke volume",
            };
            if (!t.Create()) Fail(new System.Exception("a volume of " + x + " x " + y + " x " + z + " could not be made"));
            Atlas.LiveBytes += BytesOf(t); Held += BytesOf(t);
            return t;
        }

        /// <summary>An atlas gone: its 3-D texture kept for the next like it, or freed.</summary>
        public static void Let(Atlas a)
        {
            var t = a.Solid;
            if (ReferenceEquals(t, null)) return;
            a.Solid = null; a.SolidFrom = -1; want.Remove(a);
            if (t == null) return;
            long b = BytesOf(t);
            if (t.IsCreated() && spareBytes + b <= SpareMost && Atlas.SpareLimit < 0)
            {
                Stack<RenderTexture> st;
                if (!spare.TryGetValue(Kind(t), out st)) spare[Kind(t)] = st = new Stack<RenderTexture>();
                st.Push(t); spareBytes += b;
            }
            else Free(t);
        }
        static void Free(RenderTexture t) { Atlas.LiveBytes -= BytesOf(t); Held -= BytesOf(t); t.Release(); Object.Destroy(t); }

        /// <summary>Free the kept ones (when the scene is left, or the card is short of memory).</summary>
        public static void FreeSpare()
        {
            foreach (var st in spare.Values) foreach (var t in st) if (t != null) Free(t);
            spare.Clear(); spareBytes = 0; want.Clear();
        }

        /// <summary>A flat picture for this frame that a compute program may write into as well: a temporary one, four floats a pixel.</summary>
        public static RenderTexture Picture(int w, int h)
        {
            var t = RenderTexture.GetTemporary(new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGBFloat, 0) { sRGB = false, enableRandomWrite = On, useMipMap = false, autoGenerateMips = false });
            if (!t.IsCreated()) t.Create();                                  // (one drawn into is made then; one a compute program writes is not, and what it writes is lost)
            return t;
        }
    }
}
