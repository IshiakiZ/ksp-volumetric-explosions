using System.Collections.Generic;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// The picture pass for the game (proto/shaders/view.comp): up to eight windows in one march. Every point is drawn
    /// from the first window in the list that holds it, so windows may overlap and nest, and the order along each ray
    /// is exact. All windows are placed in the first one's frame (frames a few hundred metres apart differ in direction
    /// by under a thousandth of a radian on a planet; that is ignored).
    /// </summary>
    public sealed class SmokeView
    {
        public const int Max = 7;                           // windows a pass (view.comp: seven, to stay under 64 textures)
        public const int MaxShade = 14;                     // windows the shadow on the scene is worked out over (sunshade.comp): both passes'
        readonly Kernel shade;
        // (p177, 2026-12-08) The picture pass's programs by the windows each is written for (view.comp NWIN): "view" for
        // seven, and view_nwin2 to view_nwin5 as pack.py packs them, each made at the first draw that wants it. A draw is
        // made with the smallest that holds its windows (Tune.ViewByCount 0: always the seven windows' one, as until then).
        // The seven windows' program is 4.6 MB with 225 temporaries and the driver compiles it again behind the game for
        // some 100 s after each blast, the picture costing twice as much while it does (sessions 332, 333); the two
        // windows' one is 1.4 MB with 115, built in a quarter of the time and drawing the picture in three quarters of it.
        Kernel view;                                        // the program of this draw
        int viewSlots = Max;                                // the windows it is written for
        int genSlots = Max;                                 // (p185: and the generic program's, the smallest packed that holds them)
        readonly Kernel[] views = new Kernel[Max + 1];
        readonly bool[] notPacked = new bool[Max + 1];
        readonly Kernel[] releases = new Kernel[Max + 1];          // (p180: the release programs; p185: by their own count of windows)
        readonly bool[] noRelease = new bool[Max + 1];
        Kernel nofRelease;                                  // (p185c: the seven windows' one for the near pass over the far one)
        bool noNof;
        readonly Kernel[] aloneReleases = new Kernel[Max + 1];     // (p185e: the near pass drawn alone's, by their own count of windows)
        readonly bool[] noAlone = new bool[Max + 1];
        readonly Kernels kernels;
        readonly List<Kernel> mine = new List<Kernel>();    // given back to the kernels' store when the pass goes (Release)
        readonly Texture2D pars;                            // the flames, rows 7 to 10 (kgen.PARAM_ROWS), in the common frame
        int frame;
        // (p178b, for tests: Tune.ViewFreeze, ViewPauseFrom and ViewPauseTo) the time of this pass's first draw, and what
        // the log was told last
        float firstAt = -1f;
        int testSaid, watchFrame = -1;
        Kernel baked;                                   // (p179, for tests: Tune.ViewBake; the one this draw is drawn with)
        readonly Dictionary<string, Kernel> bakes = new Dictionary<string, Kernel>();     // (p184: each bake looked for once)
        bool dumped;

        static readonly string[] O = Names("uO"), Lv = Names("uLv"), PS = Names("uPS"), PJ = Names("uPJ"), PN = Names("uPN"), Lo = Names("uLo"), CutLo = Names("uCutLo"), CutHi = Names("uCutHi"),
                                 Box = Names("uBox"), Hf = Names("uHf"), Lc = Names("uLc"), Tw = Names("uTw"), FadeLo = Names("uFadeLo"), FadeHi = Names("uFadeHi"), FadeM = Names("uFadeM"), FadeTop = Names("uFadeTop"), Bk = Names("uBk"), Fr = Names("uFr"),
                                 TcA = Names("uTcA"), TcB = Names("uTcB"), DeepOk = Names("uDeepOk"), ClearM = Names("uClearM"), RagM = Names("uRagM");
        static readonly string[] SLv = Names("uLv", MaxShade), SLo = Names("uLo", MaxShade), SBox = Names("uBox", MaxShade), SHf = Names("uHf", MaxShade);
        static string[] Names(string stem, int count = Max)
        {
            var n = new string[count];
            for (int i = 0; i < count; i++) n[i] = stem + i;
            return n;
        }
        public float Thin = 0.008f;                         // view.comp uThin: thin air in a fine window is drawn from the coarser one around it (0 = never)
        public bool Jitter = true;                          // view.comp uJit
        public float Tiny = 2e-4f;                          // view.comp uTiny: a sample losing under this share of the light in its step is passed over (0 = none is)
        public float LodK = 0.6f;                           // view.comp uLodK: smoke cells under this many pixels wide are drawn from the coarser window (0 = never)
        public float LumpDeep = 0f, StopT = 0.002f;        // view.comp uLumpDeep and uStopT: the lumps left out deep in, and where a ray stops
        public float Deep = 2f, LinK = 0.1f, Split;                     // view.comp uDeep, uLinK and uSplit: longer steps behind a cloud's face, thin smoke read with one look, and squares of the picture without either (0: none of it)
        public float Budget = 96f;                          // view.comp uBudget: samples a ray shades in full before its steps lengthen (0 = no limit)
        public float GlowStep = 1f;                         // view.comp uGlowStep (p99): past its budget a ray keeps the usual step through fire
        public float ThinStep = 0f, ThinMost = 4f;          // view.comp uThinStep, uThinMost (p117): longer steps through thin smoke (0: none)
        public float BlockMost = 0f;                        // view.comp uBlockMost (p118): the coarse level's third channel is each block's densest cell
        public float GlowKeep = 1f;                         // view.comp uGlowKeep (p100): thin smoke that glows keeps its light
        public int GlowMost = 24;                           // (p103) how many fragments' flames are drawn, at most 48 (view.comp MAX_GL)
        public float GlowSub = 3f;                          // view.comp uGlowSub (p102, p102b, p102d): where smoke glows, the points along a step its own light is marched at
        public float FireAges;                             // ages.glsl uFireAges (p266)
        public float FireBend, FireSmooth;                  // view.comp uFireBend, uFireSmooth (p264)
        public float GlowNear = 0.45f;                      // view.comp uGlowNear (p102b, p102c): smoke this warm (heat over soot) is marched finely
        public float GlowFine = 0f;                         // view.comp uGlowFine (p102c): such smoke marched in quarter steps (dear: p102d does it instead)
        public float GlowEdges = 2f;                        // view.comp uGlowEdges (p102e): where smoke is read with one look, its own light marched from cell plane to cell plane (2: in pieces of a third of a cell at most)
        public float StepK = 0.75f;                         // view.comp uStepK: the march step, in smoke cells
        public float PixK = 1.25f;                          // view.comp uPixK: no march step shorter than this many pixels' widths (0 = none)
        public float Skip = 5e-5f;                          // view.comp uSkip: air with under this optical depth to the smoke cell is gone over in strides of four cells (0 = never)
        public bool ClearFade;                              // near a face no other window holds beyond, a window's smoke fades into the clear air there (Tune.ClearFade, p124)
        readonly List<Vector3> farLo = new List<Vector3>(8), farHi = new List<Vector3>(8);   // (p128d: the far pass's windows, in Draw)
        public bool FaceHeld;                               // (p211, Tune.FaceHeld) a near window hands over at each face a far window holds on past, there unblended
        public float TopFade = 1f;                          // a window's top face blends over so many times its other faces' margin (Tune.TopFade, p82)
        public float ChainTie = 1f;                         // of windows the sun's ray starts in, the one it leaves last first (Tune.ChainTie, p80)
        public bool SunChain = true;                        // the scene's shadow adds up the windows the sun's ray passes through one after another (view.comp uSunChain)
        public bool Blocks = true;                          // empty air told block by block and gone over a block at a time (view.comp uBlocks)
        public float CoreShare = 1f;                       // how thick the cores drawn beside the host's own flames are (Draw's smokyFlames), of what they would be
        public float FineK = 1.5f;                          // optical depth of a march step above which a ray goes on in quarter steps (0 = never)
        public float Ragged = 0f, RagLen = 2f;              // view.comp uRagged, uRagLen: the handover between windows starts up to so many margins in from a face, by billows so many margins across (Tune.SeamRagged, p170; 0 = a flat plane)
        public float SoftGive = 1f;                        // 1 = thin smoke gives way to the coarser window by the coarse level blended (view.comp, uSoftGive)
        public float Frames = 1f;                          // 1 = a window with less smoke at a point than another frame's window there gives way to it (view.comp, uFrames)
        public float SameDeep = 0f, SameBand = 0f;         // of the windows of one cell size that hold a point, the one it is deepest inside drawn; blended over so many smoke cells (view.comp uSameDeep, uSameBand)
        public float TrOnly = 0f;                          // (tests, session 420) over 0: the picture is what each ray lets through times this, as grey (view.comp uTrOnly, Tune.PicTrOnly)
        public float FallSeam = 0f;                        // (p208c) the handover down the whole chain of windows holding the point: 1 while a window is coming in (Flight.FallSeamNow), 2 always, 3 always in p208c's order (tests, p208d) (view.comp uFallSeam, Tune.FallSeam)
        public float WarpScale = 1f;                       // the warp's noise coordinates times this (detail.glsl uLumpWarpScale)
        public float Warp = 0f, Crease = 0f;               // the lumps as a face moved in and out, cells from trough to crest (0 = carved), and how much a crease is dimmed (detail.glsl uLumpWarp, uLumpCrease)
        public float SkinK = 1f;                           // what counts as a dense body's skin, its bounds times this (detail.glsl uLumpSkinK)
        public float LumpSkip = 0f;                        // the lumps' looks left out where they would change nothing (detail.glsl uLumpSkip)
        public float Face = 0f;                            // a dense body's lumps looked up on its face, its inside left alone (detail.glsl uLumpFace)
        public float VeilCut = 0f;                         // the share of a veil's mottling taken away (detail.glsl uLumpVeilCut)
        public float Veil = 0f;                            // a veil thicker where the lumps peak, puffs not a net (detail.glsl uLumpVeil)
        public float Halo = 0f, Fade = 0f;                 // smoke round a dense body mottled, not carved; lumps fading where strained (detail.glsl uLumpHalo, uLumpFade)
        public float Keep = 1f, KeepW = 0.3f, KeepA = 0.12f, KeepRamp = 1.6f, KeepReach = 1.6f;   // (p209) a dense body's skin steepened, its smoke kept, not carved; the steepened half-width, the lumps' spread, the drawn ramp's width in smoke cells, how far in the smoke it is set against is read (detail.glsl uLumpKeep*)
        public float Bumps = 0f;                           // 1 = a dense cloud's lumps stand out as bumps where they were dug in as pits (detail.glsl, uLumpBumps)
        public float Detail = 0f, DetailTile = 14f, DetailEdge = 0.12f;     // sub-grid detail: strength (0 = off), smoke cells per noise tile, optical depth of a smoke cell below which smoke counts as edge
        // (p169e, since session 298) The white foam a blast at sea leaves on the water, drawn on the sea's face (view.comp uFoam*,
        // Flight.SeaFoamOn): FoamOn false = none; where (the sea's surface over the blast) and up there in the world; how far out,
        // m; how much of the sea it covers at most, 0 to 1; how white (its reflectance); its patches' size, m, and a number of its own.
        public bool FoamOn;
        public Vector3d FoamWorld;
        public Vector3 FoamUp;
        public float FoamWide, FoamCover, FoamWhite, FoamPatch, FoamSeed, FoamGaps;
        readonly Atlas noise;
        readonly bool ownNoise;                            // (p141: the texture is this pass's own, as before, and goes with it)

        public SmokeView(Kernels k)
        {
            kernels = k;
            Kernel.SetAside = null;              // (p180: the release programs again in each flight, set aside by its own values only)
            view = views[Max] = k.Get("view");
            shade = k.Get("sunshade");
            mine.Add(view); mine.Add(shade);
            pars = new Texture2D(48, 24, TextureFormat.RGBAFloat, false, true);          // (p103: 48 wide, for 48 flames)
            pars.filterMode = FilterMode.Point; pars.wrapMode = TextureWrapMode.Clamp;
            if (Tune.NoiseAhead > 0.5f)
            {
                // (p141) one texture of the noise for every flight, made again only if the card has lost it
                if (sharedNoise == null || sharedNoise.Tex == null || !sharedNoise.Tex.IsCreated())
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    float[] values = Noise();
                    long had = sw.ElapsedMilliseconds;
                    sharedNoise = new Atlas(64, 64, 64, RenderTextureFormat.RHalf, FilterMode.Bilinear, 2, 64);
                    FillNoise(sharedNoise, values, false);
                    LastNoise = "the lump noise " + noiseNote + "; " + had + " ms to have it here, " + (sw.ElapsedMilliseconds - had) + " ms to lay it in its texture; its values' hash " + Hash(values).ToString("x8");
                }
                else LastNoise = "the lump noise's texture kept from before";
                noise = sharedNoise;
            }
            else
            {
                // (as before p141: worked out here, on the game's thread, for this pass alone)
                var sw = System.Diagnostics.Stopwatch.StartNew();
                noise = new Atlas(64, 64, 64, RenderTextureFormat.RHalf, FilterMode.Bilinear, 2, 64);
                float[] values = MakeNoise();
                FillNoise(noise, values, true);
                ownNoise = true;
                LastNoise = "the lump noise worked out on the game's thread, as before p141, in " + sw.ElapsedMilliseconds + " ms; its values' hash " + Hash(values).ToString("x8");
            }
        }

        /// <summary>(For the log, p141.) FNV-1a over the values' bits: the same noise whichever thread worked it out.</summary>
        static uint Hash(float[] values)
        {
            var bits = new int[values.Length];
            System.Buffer.BlockCopy(values, 0, bits, 0, values.Length * 4);
            uint h = 2166136261u;
            foreach (int b in bits) { h ^= (uint)b; h *= 16777619u; }
            return h;
        }

        // ---- (p141) the lump noise, worked out once a game ----
        static float[] noiseOnce;                          // 0..1, in the order of the texture's pixels (row y, then z, then x)
        static System.Threading.Thread noiseThread;
        static readonly object noiseLock = new object();
        static string noiseNote = "";
        static Atlas sharedNoise;
        /// <summary>(For the log.) How the last picture pass made came by its lump noise, and what that cost.</summary>
        public static string LastNoise = "";

        /// <summary>
        /// (p141) Begin working the lump noise out on another thread, if it has not been (from the main menu, and as a
        /// flight starts in case the menu was never shown): pure arithmetic, nothing of the game's or Unity's touched.
        /// </summary>
        public static void NoiseAhead()
        {
            lock (noiseLock)
            {
                if (noiseOnce != null || noiseThread != null) return;
                noiseThread = new System.Threading.Thread(() =>
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    float[] made = null;
                    try { made = MakeNoise(); }
                    catch (System.Exception) { }
                    lock (noiseLock)
                        if (made != null && noiseOnce == null) { noiseOnce = made; noiseNote = "worked out on another thread in " + sw.ElapsedMilliseconds + " ms"; }
                });
                noiseThread.IsBackground = true;
                noiseThread.Priority = System.Threading.ThreadPriority.BelowNormal;
                noiseThread.Start();
            }
        }

        /// <summary>The noise: as worked out ahead, waited for if it is still being worked out, or worked out now.</summary>
        static float[] Noise()
        {
            System.Threading.Thread t;
            lock (noiseLock) { if (noiseOnce != null) return noiseOnce; t = noiseThread; }
            if (t != null)
            {
                var waited = System.Diagnostics.Stopwatch.StartNew();
                t.Join();
                lock (noiseLock)
                    if (noiseOnce != null) { noiseNote += " (waited for " + waited.ElapsedMilliseconds + " ms)"; return noiseOnce; }
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            float[] now = MakeNoise();
            lock (noiseLock)
            {
                if (noiseOnce == null) { noiseOnce = now; noiseNote = "worked out on the game's thread in " + sw.ElapsedMilliseconds + " ms"; }
                return noiseOnce;
            }
        }

        /// <summary>The noise's values laid into a texture of it (asBefore: by colours, as until p141; else as raw floats).</summary>
        static void FillNoise(Atlas into, float[] values, bool asBefore)
        {
            const int n = 64;
            var tex = new Texture2D(n * n, n, TextureFormat.RFloat, false, true);
            bool laid = false;
            if (!asBefore)
            {
                try
                {
                    var bytes = new byte[values.Length * 4];
                    System.Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
                    tex.LoadRawTextureData(bytes);
                    laid = true;
                }
                catch (System.Exception) { }
            }
            if (!laid)
            {
                var px = new Color[values.Length];
                for (int i = 0; i < px.Length; i++) px[i] = new Color(values[i], 0f, 0f, 0f);
                tex.SetPixels(px);
            }
            tex.Apply(false);
            Graphics.Blit(tex, into.Tex);
            Object.Destroy(tex);
        }

        /// <summary>
        /// Tileable lump noise in 0..1 (as lump_noise in proto/render.py): one minus the distance to the nearest of a
        /// jittered lattice of points, in two sizes, so that eating into a cloud with it leaves rounded lobes. (In the
        /// order of the texture's pixels: row y, then z, then x. Arithmetic alone, so that it may be worked out on any
        /// thread, p141.)
        /// </summary>
        static float[] MakeNoise()
        {
            const int n = 64;
            var v = new float[n * n * n];
            var rng = new System.Random(3);
            // (lumps of a fifth and a ninth of a tile: 2.8 and 1.6 smoke cells at 14 cells a tile. None smaller: the
            // picture is marched in steps of three quarters of a cell, and what is finer than two steps comes out
            // as noise from pixel to pixel. Until 2026-11-24 the sizes were 7 and 17 with a finer octave on top.)
            int[] sizes = { 5, 9 };
            float[] weights = { 0.6f, 0.4f };
            for (int o = 0; o < 2; o++)
            {
                int g = sizes[o];
                var pts = new Vector3[g * g * g];
                for (int k = 0; k < g; k++) for (int j = 0; j < g; j++) for (int i = 0; i < g; i++)
                    pts[i + g * (j + g * k)] = new Vector3(i + (float)rng.NextDouble(), j + (float)rng.NextDouble(), k + (float)rng.NextDouble());
                for (int z = 0; z < n; z++) for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    var p = new Vector3((x + 0.5f) * g / n, (y + 0.5f) * g / n, (z + 0.5f) * g / n);       // in lattice cells
                    int cx = (int)p.x, cy = (int)p.y, cz = (int)p.z;
                    float best = 1e9f;
                    for (int dz = -1; dz <= 1; dz++) for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                    {
                        int ix = cx + dx, iy = cy + dy, iz = cz + dz;
                        int wx = (ix % g + g) % g, wy = (iy % g + g) % g, wz = (iz % g + g) % g;
                        Vector3 q = pts[wx + g * (wy + g * wz)] + new Vector3(ix - wx, iy - wy, iz - wz);
                        best = Mathf.Min(best, (p - q).sqrMagnitude);
                    }
                    v[x + n * (y + n * z)] += weights[o] * Mathf.Clamp01(1f - Mathf.Sqrt(best));
                }
            }
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (float f in v) { lo = Mathf.Min(lo, f); hi = Mathf.Max(hi, f); }
            var px = new float[n * n * n];
            for (int z = 0; z < n; z++) for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                px[y * n * n + z * n + x] = (v[x + n * (y + n * z)] - lo) / (hi - lo);
            return px;
        }

        /// <summary>Draw the windows (finest first; at most eight are used) as this camera sees them, stopping at the game's depth.</summary>
        /// <param name="behind">The picture an earlier pass drew of windows further off, to lay this one over (or null).</param>
        /// <param name="glows">The flames of burning fragments, drawn at their own depth (or null).</param>
        /// <summary>
        /// <paramref name="leave"/>: windows another pass draws; this one leaves the boxes they are marched in alone.
        /// <paramref name="smokyFlames"/>: with drawFlames false, the cores of engines whose exhaust is smoke are drawn all the same.
        /// <paramref name="behindAt"/>: where along each ray the smoke of <paramref name="behind"/> lies (p128), to lay it in there;
        /// <paramref name="farOut"/>: this is the far pass, and writes that into <paramref name="aux"/> in the place of the cost.
        /// (p143) <paramref name="trailX"/>: the missile trails' picture is in <paramref name="behind"/> and <paramref name="behindAt"/>
        /// from this column on (-1: none); <paramref name="noFar"/>: they hold no far pass's picture (the trails' alone);
        /// <paramref name="leftHalf"/>: this is the far pass, drawing the left half of pictures twice its width (the trails the right).
        /// </summary>
        public void Draw(RenderTexture hdr, RenderTexture aux, Camera cam, List<Window> wins, Texture depth, bool drawFlames, RenderTexture behind = null, List<Glow> glows = null,
                         List<Window> leave = null, bool smokyFlames = false, Texture shadeIn = null, int shadeMode = 0,
                         Texture behindAt = null, bool farOut = false, List<Window> farBoxes = null, int trailX = -1, bool noFar = false, bool leftHalf = false,
                         List<int> leaveMask = null, bool deepOut = false)
        {
            int n = Mathf.Min(wins.Count, Max);
            Pick(n);
            // (p185c) The near pass drawn over the far one with seven windows, no flames, no fragments' fire and no boxes
            // left out (a clean launch's, all of it; sessions 345 to 348): with view_nof_release, the seven windows' release
            // program with that pass's switches and those counts packed in too. Session 348: 15.2 ms to the 19.9 of the
            // release program on the launch's held smoke, where any of them packed in alone gave 0.3 to 1 ms; the driver's
            // compiler keeps the program's values in registers only when all of them go. What would differ sets the release
            // programs aside (Kernel.Held): tested here as Draw sets each below.
            if (Tune.ViewNof > 0.5f && viewSlots == Max && releases[Max] != null && view == releases[Max] && !noNof
                && behind != null && !noFar && behindAt != null && shadeIn != null && shadeMode == 1 && !farOut && deepOut && trailX < 0
                && (glows == null || glows.Count == 0 || GlowMost <= 0) && (leave == null || leave.Count == 0)
                && !AnyPlume(wins, n, drawFlames, smokyFlames))
            {
                if (nofRelease == null)
                {
                    if (kernels.Has("view_nof_release")) { nofRelease = kernels.Get("view_nof_release"); mine.Add(nofRelease); }
                    else noNof = true;
                    Debug.Log("[SmokeLab] the near pass over the far one's release program: " + (nofRelease != null ? "view_nof_release (" + ReleaseValues.Count + " values, the count and " + ReleaseValues.NofCount + " of that pass's packed in)" : "none packed"));
                }
                if (nofRelease != null) view = nofRelease;
            }
            // (p185e) The near pass drawn alone (a launch's from 2 to 15 s): no far pass behind it, its shadow worked out over
            // its own windows, no trail, flames, fragments' fire or boxes left out: with its count's release program that has
            // those switches and counts packed in too, view_nwinC_alone_release (view_alone_release for seven). Session 351:
            // the launch's frames 16% the cheaper from 5 to 15 s with them for 4 to 7 windows (bake31). Tested as Draw sets
            // each below (uHasBehind, uShadeMode, uFarDepth, uFarOut, uHasTrail, uTrailX, uNumGl, uNumHo, uNumPl all 0).
            else if (Tune.ViewAlone > 0.5f && releases[viewSlots] != null && view == releases[viewSlots] && !noAlone[viewSlots]
                && !(behind != null && !noFar) && (shadeIn == null && shadeMode != 2 || shadeMode == 0) && !farOut && deepOut
                && !(trailX >= 0 && behind != null && behindAt != null) && trailX <= 0
                && (glows == null || glows.Count == 0 || GlowMost <= 0) && (leave == null || leave.Count == 0)
                && !AnyPlume(wins, n, drawFlames, smokyFlames))
            {
                int c = viewSlots;
                if (aloneReleases[c] == null)
                {
                    string name = (c == Max ? "view" : "view_nwin" + c) + "_alone_release";
                    if (kernels.Has(name)) { aloneReleases[c] = kernels.Get(name); mine.Add(aloneReleases[c]); }
                    else noAlone[c] = true;
                    Debug.Log("[SmokeLab] the near pass drawn alone's release program for " + c + " windows: " + (aloneReleases[c] != null ? name + " (" + ReleaseValues.Count + " values, the count and " + ReleaseValues.AloneCount + " of that pass's packed in)" : "none packed"));
                }
                if (aloneReleases[c] != null) view = aloneReleases[c];
            }
            // (p178b, for tests: the value watch, Tune.ValueWatch; and the near pass left out, Tune.ViewPauseFrom and
            // ViewPauseTo, or drawn again as it was, Tune.ViewFreeze: what the graphics driver builds the program again for)
            if (firstAt < 0f) firstAt = Time.realtimeSinceStartup;
            float since = Time.realtimeSinceStartup - firstAt;
            Kernel.Watch = Tune.ValueWatch > 0.5f;
            Kernel.JitterMask = Mathf.RoundToInt(Tune.ViewJitter) & 31;                  // (p178c; p179b: 16 the edge modes; p185d: 8 too)
            if (Kernel.GroupOf == null) Kernel.GroupOf = GroupOf;
            if (Time.frameCount != watchFrame) { watchFrame = Time.frameCount; Kernel.WatchDraw = 0; } else Kernel.WatchDraw++;
            bool alone = behind == null && !farOut && !leftHalf;
            // (p179, for tests: Tune.ViewBake N) a near pass drawn alone with view_nwin2_bakeN: view_nwin2 packed with the
            // switches, counts and settings a held flight's was drawn with as constants (kgen's BAKE): what is the driver's
            // folding of values worth, had we done it ourselves? (p184: the bake of the pass's own count of windows,
            // view_nwinC_bakeN or view_bakeN for seven, where one is packed; and which pass, Tune.ViewBakePass: 0 a near pass
            // drawn alone, 1 the near pass over the far one, 2 the far pass)
            // (p185: 3 every pass; with the generic program's count of windows, genSlots)
            int bakePass = Mathf.RoundToInt(Tune.ViewBakePass);
            bool bakeHere = bakePass == 3 || (bakePass == 1 ? behind != null && !farOut && !leftHalf : bakePass == 2 ? farOut : alone);
            baked = null;
            if (Tune.ViewBake > 0.5f && bakeHere)
            {
                // (p185d: the bake of the pass's own count of windows where one is packed, as the release programs are
                // drawn; else the generic program's count's)
                int bn = Mathf.RoundToInt(Tune.ViewBake);
                Kernel k = null;
                int slots = genSlots;
                foreach (int c in new[] { Mathf.Clamp(n, 1, Max), genSlots })
                {
                    string bakeName = (c == Max ? "view" : "view_nwin" + c) + "_bake" + bn;
                    if (!bakes.TryGetValue(bakeName, out k))
                    {
                        k = kernels.Has(bakeName) ? kernels.Get(bakeName) : null;
                        if (k != null) mine.Add(k);
                        bakes[bakeName] = k;
                        Debug.Log("[SmokeLab] test: the picture pass drawn with " + (k != null ? bakeName : "its own program: no " + bakeName + " packed"));
                    }
                    if (k != null) { slots = c; break; }
                }
                if (k != null) { baked = k; view = k; viewSlots = slots; }
            }
            view.Watched = Kernel.Watch || Kernel.JitterMask != 0;
            if (view.Way(Volumes.On) && !view.CsReady)
            {
                Named(view.Cs, viewSlots); view.CsReady = true; view.Forget();
                view.Levels = 1 << 2;                                    // (the third, blocks of eight cells: view.comp's coarse; or LevelAs' blocks of four in its place)
            }                        // (session 614: as a compute program over real 3-D textures, where the card can)
            if (alone && Tune.ViewPauseTo > Tune.ViewPauseFrom && since >= Tune.ViewPauseFrom && since < Tune.ViewPauseTo)
            {
                if (testSaid != 1) { testSaid = 1; Debug.Log("[SmokeLab] test: the picture pass left out " + since.ToString("F1") + " s after its first draw (Tune.ViewPauseFrom " + Tune.ViewPauseFrom + ", ViewPauseTo " + Tune.ViewPauseTo + ")"); }
                // (a picture of no smoke: no light, all let through, red and blue too, the scene's depth far)
                Graphics.SetRenderTarget(hdr); GL.Clear(false, true, new Color(0f, 0f, 0f, 1f));
                if (aux != null) { Graphics.SetRenderTarget(aux); GL.Clear(false, true, new Color(1e6f, 1f, 1f, 0f)); }
                return;
            }
            if (testSaid == 1) { testSaid = 0; Debug.Log("[SmokeLab] test: the picture pass drawn again " + since.ToString("F1") + " s after its first draw"); }
            if (alone && Tune.ViewFreeze > 0f && since > Tune.ViewFreeze)
            {
                if (testSaid != 2) { testSaid = 2; Debug.Log("[SmokeLab] test: the picture pass frozen " + since.ToString("F1") + " s after its first draw (Tune.ViewFreeze " + Tune.ViewFreeze + "): drawn with what it was set with then, the scene's depth alone set anew"); }
                view.Flat("uDepth", depth != null ? depth : Texture2D.whiteTexture);
                if (Kernel.Watch) view.WatchDrawn();
                view.RunFlat(hdr, aux);
                return;
            }
            bool keys = Tune.DrawKeys > 0.5f;
            if (keys) for (int i = 0; i < keyNow.Length; i++) keyNow[i] = -9;
            bool far = behind != null && !noFar;
            view.Flat("uBehind", behind != null ? (Texture)behind : Texture2D.blackTexture).F("uHasBehind", far ? 1f : 0f).F("uFrames", Frames).F("uSoftGive", SoftGive).F("uRagged", Ragged).F("uRagLen", RagLen).F("uSameDeep", SameDeep).F("uSameBand", SameBand).F("uFallSeam", FallSeam).F("uTrOnly", TrOnly);
            // (p70: the shadow on the scene, 0 worked out here over this pass's windows, 1 read from shadeIn, 2 none)
            view.Flat("uShadeIn", shadeIn != null ? shadeIn : Texture2D.blackTexture).F("uShadeMode", shadeIn != null || shadeMode == 2 ? shadeMode : 0);
            // (p128: where the far pass's smoke lies along each ray, for laying its picture in there; and in the far pass,
            // to write that in the place of the cost)
            view.Flat("uBehindAt", behindAt != null ? behindAt : Texture2D.blackTexture).F("uFarDepth", behindAt != null && far ? 1f : 0f).F("uFarOut", farOut ? 1f : 0f);
            // ((0.14.4) and where along each ray the near pass's own smoke lies, in the place of the cost, for the clouds laid on
            // before it to hide it by (hisdim.comp) and for the air between, which only then is drawn)
            view.F("uDeepOut", deepOut && !farOut ? 1f : 0f);
            view.F("uHasTrail", trailX >= 0 && behind != null && behindAt != null ? 1f : 0f).I("uTrailX", Mathf.Max(trailX, 0));
            int resX = leftHalf ? hdr.width / 2 : hdr.width;
            frame++;
            var first = wins[0];
            if (deepOut && !farOut) AirBetween.Set(view, cam.transform.position, first.DirToWin);
            var light = first.Light;
            // (p128d: in the near pass, the far pass's windows, for the clear-air fade: a window of this pass that one of
            // them holds on past every face it would fade at does not fade (Tune.ClearFade, p124), as the far window
            // carries its smoke on there. Told a window at a time, here: tested in the kernel a point at a time (p128b,
            // p128c), it held the shader compiler up for 20 minutes where 8 had done. Exact where windows nest, as a
            // nest's do; where a far window holds only some of the faces, the window fades at all of them, as before.)
            farLo.Clear(); farHi.Clear();
            if ((ClearFade || FaceHeld) && farBoxes != null)
                foreach (var fw in farBoxes)
                {
                    Vector3 flo = fw == first || fw.SameFrame(first) ? fw.Sim.Origin : first.ToFrame(fw.CornerWorld);
                    farLo.Add(flo); farHi.Add(flo + fw.Size);
                }
            for (int i = 0; i < viewSlots; i++)            // (p177: the program's own windows; those past n as the last, unread)
            {
                var w = wins[Mathf.Min(i, n - 1)];
                Vector3 lo = w == first || w.SameFrame(first) ? w.Sim.Origin : first.ToFrame(w.CornerWorld);
                bool heldOn = false;
                for (int k = 0; k < farLo.Count && !heldOn; k++)
                {
                    Vector3 a = farLo[k], b = farHi[k], hi = lo + w.Size;
                    float tol = w.Sim.H;                    // (more than a cell beyond each face: one shared is no face held)
                    heldOn = a.x < lo.x - tol && a.z < lo.z - tol && (w.Sim.Ground || a.y < lo.y - tol)
                             && b.x > hi.x + tol && b.y > hi.y + tol && b.z > hi.z + tol;
                }
                // (p211, FaceHeld: and at each face a far window that leaves its box alone holds on past, the whole face and
                // more than a cell beyond, it fades into no clear air (its flag 2, view.comp's clear$W): where no window of this
                // pass holds on past it, it hands over unblended to that one. That window holds what this one does in its box
                // (Window.TakeFrom; Flight.ShareNests across the passes) and carries it on past the face; faded into the clear
                // air over the usual margin, the smoke went thin along the face, the far window not drawn inside it. Into a
                // window of this pass holding on past the face it blends as before.)
                Vector3 fLo = new Vector3(1f, w.Sim.Ground ? 0f : 1f, 1f), fHi = Vector3.one;
                if (FaceHeld && farLo.Count > 0 && w.HeldBy != 0)
                {
                    Vector3 hi = lo + w.Size, hfL = Vector3.zero, hfH = Vector3.zero;
                    float tol = w.Sim.H;
                    for (int k = 0; k < farLo.Count; k++) if ((w.HeldBy >> k & 1) != 0) HeldPast(lo, hi, tol, farLo[k], farHi[k], ref hfL, ref hfH);
                    fLo = Vector3.Scale(fLo, Vector3.one + hfL); fHi = Vector3.Scale(fHi, Vector3.one + hfH);
                }
                view.Tex(TcA[i], w.Sim.TcA).Tex(TcB[i], w.Sim.TcB).Tex(O[i], w.Light.O).Tex(Lv[i], w.Light.Lv).Tex(PS[i], w.Light.PS).Tex(PJ[i], w.Light.PJ).Tex(PN[i], w.Light.PN)
                    .V(Lo[i], lo).V(Box[i], w.Size).F(Hf[i], w.Sim.H / w.Sim.R).F(Lc[i], w.LumpCell > 0f ? w.LumpCell : w.Sim.H / w.Sim.R).F(Tw[i], w.Sim.LumpsWeight(Time.time))
                    // (rays are marched only in the part of a standing window that holds smoke: SmokeLight.AskDensest)
                    .V(CutLo[i], lo + (w.Cut ? Vector3.Scale(w.Light.BoundsLo, w.Size) : Vector3.zero))
                    .V(CutHi[i], lo + (w.Cut ? Vector3.Scale(w.Light.BoundsHi, w.Size) : w.Size))
                    // near its faces a window blends into a coarser one around it (not at the face that is the ground)
                    // (a window just made inside a coarser one comes in gradually, from its middle outwards: the blending margin
                    // starts wider than the window and shrinks to its usual three cells)
                    .V(FadeLo[i], fLo).V(FadeHi[i], fHi)
                    .F(FadeM[i], 3f * w.Sim.H / Mathf.Max(w.Presence * w.Presence * w.Presence, 1e-6f)).F(FadeTop[i], TopFade)
                    // (p170: the ragged seams' margin, the usual three cells, however wide a window coming in or going has its own)
                    .F(RagM[i], 3f * w.Sim.H)
                    // (p124: and where no other window holds the point beyond a face, into the clear air there, over the usual margin;
                    // p128d: not a window the far pass holds on past its faces)
                    .F(ClearM[i], ClearFade && !heldOn ? 3f * w.Sim.H : 0f)
                    // (uSameDeep: drawn in the place of another window of its cells where the point is deeper inside it; not
                    // a window just made, a new follower's, whose light has had no time to settle, or one going)
                    .F(DeepOk[i], w.Settling || w.Presence < 0.99f || w.Light.Fade < 0.99f ? 0f : 1f);
                // (empty air by blocks: of eight smoke cells, or of four in a window under 96 of them across, whose level of
                // four-cell blocks is handed to the kernel in the place of the eight-cell one: view.comp, coarse and uBk)
                bool fine = Blocks && w.Light.O.X < 96 && w.Light.O.Mip != null && w.Light.O.Mip.Length > 2;
                view.F(Bk[i], fine ? 4f : 8f);
                // (which windows are of one frame: the place in the pass of the first window of this one's frame)
                int of = i;
                for (int j = 0; j < i && j < n; j++) if (wins[j].SameFrame(w)) { of = j; break; }
                view.F(Fr[i], of);
                if (fine) view.LevelAs(O[i], 3, w.Light.O.Mip[1]);
                if (keys)
                {
                    int b = KeyWin + KeyPer * i;
                    keyNow[b] = Mathf.Min(i, n - 1); keyNow[b + 1] = fine ? 4 : 8; keyNow[b + 2] = w.Sim.Ground ? 1 : 0;
                    keyNow[b + 3] = ClearFade && !heldOn ? 1 : 0; keyNow[b + 4] = w.Settling || w.Presence < 0.99f || w.Light.Fade < 0.99f ? 0 : 1;
                    keyNow[b + 5] = of; keyNow[b + 6] = (int)w.Light.O.Format; keyNow[b + 7] = (int)w.Light.Lv.Format; keyNow[b + 8] = (int)w.Light.PS.Format;
                    keyNow[b + 9] = (int)w.Sim.TcA.Format; keyNow[b + 10] = w.Light.O.Mip != null ? w.Light.O.Mip.Length : 0; keyNow[b + 11] = (int)w.Light.O.Filter;
                }
            }
            // the flames: those of the first window that has any, moved into the common frame
            int np = 0;
            for (int r = 7; r <= 10; r++) for (int i = 0; i < 8; i++) pars.SetPixel(i, r, Color.clear);
            if (drawFlames || smokyFlames)
                for (int wi = 0; wi < n && np == 0; wi++)
                {
                    var w = wins[wi];
                    Vector3 shift = w == first || w.SameFrame(first) ? w.Sim.Origin : first.ToFrame(w.CornerWorld);
                    foreach (var p in w.Light.Plumes)
                    {
                        if (np >= 8) break;
                        if (p.Beyond || (!(drawFlames && !p.Elsewhere) && !(smokyFlames && p.Smoky))) continue;
                        Vector3 pos = p.Pos + shift, d = p.Dir.normalized;
                        pars.SetPixel(np, 7, new Color(pos.x, pos.y, pos.z, p.R0));
                        pars.SetPixel(np, 8, new Color(d.x, d.y, d.z, p.Length));
                        pars.SetPixel(np, 9, new Color(p.T0, p.T1, p.Kappa * (drawFlames && !p.Elsewhere ? 1f : CoreShare), p.Spread));
                        pars.SetPixel(np, 10, new Color(p.Shock, p.Contrast, p.Speed, 0f));
                        np++;
                    }
                }
            int ng = glows != null ? Mathf.Min(glows.Count, Mathf.Clamp(GlowMost, 0, 48)) : 0;
            for (int i = 0; i < ng; i++)
            {
                Vector3 p = first.ToFrame(glows[i].World), tv = first.DirToWin(glows[i].Tail);
                pars.SetPixel(i, 14, new Color(p.x, p.y, p.z, glows[i].R));
                pars.SetPixel(i, 15, new Color(glows[i].T, glows[i].Opacity, glows[i].Speed, 0f));
                pars.SetPixel(i, 18, new Color(tv.x, tv.y, tv.z, glows[i].Seed));          // (p96: its tongue, view.comp)
            }
            view.I("uNumGl", ng);
            int nh = 0;
            if (leave != null)
                for (int li = 0; li < leave.Count; li++)
                {
                    if (nh >= 8) break;
                    var w = leave[li];
                    Vector3 lo = w == first || w.SameFrame(first) ? w.Sim.Origin : first.ToFrame(w.CornerWorld);
                    Vector3 a = lo + (w.Cut ? Vector3.Scale(w.Light.BoundsLo, w.Size) : Vector3.zero), b = lo + (w.Cut ? Vector3.Scale(w.Light.BoundsHi, w.Size) : w.Size);
                    // (p211: the windows of this pass that leave it alone, a bit a window by its place here; every one
                    // where none are said, as until p211)
                    int mask = leaveMask != null && li < leaveMask.Count ? leaveMask[li] : (1 << Max) - 1;
                    pars.SetPixel(nh, 16, new Color(a.x, a.y, a.z, mask));
                    pars.SetPixel(nh, 17, new Color(b.x, b.y, b.z, 0f));
                    nh++;
                }
            view.I("uNumHo", nh);
            pars.Apply(false);

            var t = cam.transform;
            bool hasDepth = depth != null;
            var dpar = hasDepth ? new Vector4(1f, cam.nearClipPlane, cam.farClipPlane, SystemInfo.usesReversedZBuffer ? 1f : 0f) : Vector4.zero;
            Texture dtex = hasDepth ? depth : Texture2D.whiteTexture;
            view.Tex("uNoise", noise).V("uDetail", new Vector4(Detail, DetailTile, DetailEdge, FluidSim.DetailWeight(Time.time))).F("uLumpBumps", Bumps).F("uLumpVeil", Veil).F("uLumpVeilCut", VeilCut).F("uLumpHalo", Halo).F("uLumpFade", Fade).F("uLumpFace", Face).F("uLumpSkip", LumpSkip).F("uLumpSkinK", SkinK).F("uLumpWarp", Warp).F("uLumpCrease", Crease).F("uLumpWarpScale", WarpScale).F("uLumpKeep", Keep).F("uLumpKeepW", KeepW).F("uLumpKeepA", KeepA).F("uLumpKeepRamp", KeepRamp).F("uLumpKeepReach", KeepReach);
            view.Flat("uBB", light.Blackbody).Flat("uDepth", dtex).Flat("kParams", pars)
                .I3("uDepthSize", dtex.width, dtex.height, 0).V("uDepthPar", dpar).I3("uRes", resX, hdr.height, 0)
                .V("uCamPos", first.ToFrame(t.position)).V("uCamR", first.DirToWin(t.right)).V("uCamU", first.DirToWin(t.up)).V("uCamF", first.DirToWin(t.forward))
                .F("uTanHalf", Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad))
                .V("uSunDir", light.SunDir).V("uSunE", light.SunE).V("uDustTint", light.DustTint)
                .F("uG1", light.G1).F("uG2", light.G2).F("uGMix", light.GMix).V("uBBRange", light.BlackbodyRange).F("uTAmb", first.Sim.TAmb)
                .I("uFrame", frame).F("uGeff", light.GEff).F("uFd", light.FDelta).F("uB2w", 1f - light.FDelta).F("uG2b", light.GStar)
                .F("uShadowAmb", light.ShadowFloor).F("uStepK", StepK).F("uBlocks", Blocks ? 1f : 0f).F("uSunChain", SunChain ? 1f : 0f).F("uChainTie", ChainTie).F("uSkip", Skip).F("uThin", Skip > 0f ? Thin : 0f).F("uPixK", PixK).F("uLodK", LodK).F("uTiny", Tiny).F("uJit", Jitter ? 1f : 0f).F("uBudget", Budget).F("uGlowStep", GlowStep).F("uGlowKeep", GlowKeep).F("uGlowSub", GlowSub).F("uGlowNear", GlowNear).F("uFireBend", FireBend).F("uFireSmooth", FireSmooth).F("uFireAges", FireAges).F("uGlowFine", GlowFine).F("uGlowEdges", GlowEdges).F("uDeep", Deep).F("uThinStep", ThinStep).F("uThinMost", ThinMost).F("uBlockMost", BlockMost).F("uLumpDeep", LumpDeep).F("uStopT", StopT).F("uLinK", LinK).F("uSplit", Split).F("uFineK", FineK).F("uPlStep", 0.5f).I("uNumWin", n).I("uNumPl", np).F("uPlTime", light.Time);
            // (p169e, since session 298: the foam on the sea, in this pass's frame; the sky's light on the sea's face is Lighting's
            // sky, SkyHor + (SkyZen - SkyHor) mu^0.42, over the half of the sky above it: SkyHor pi + (SkyZen - SkyHor) 2 pi / 2.42)
            if (FoamOn && FoamWide > 0f && FoamCover > 0f)
            {
                Vector3 fc = first.ToFrame(FoamWorld), fu = first.DirToWin(FoamUp).normalized;
                Vector3 sky = light.SkyHor * Mathf.PI + (light.SkyZen - light.SkyHor) * (2f * Mathf.PI / 2.42f);
                view.V("uFoamAt", new Vector4(fc.x, fc.y, fc.z, FoamWide)).V("uFoamUp", new Vector4(fu.x, fu.y, fu.z, Mathf.Clamp01(FoamCover)))
                    .V("uFoamLit", new Vector4(sky.x, sky.y, sky.z, Mathf.Clamp01(FoamWhite))).V("uFoamPatch", new Vector4(5f * Mathf.Max(FoamPatch, 1f), FoamSeed, Mathf.Clamp01(FoamGaps), 0f));     // (x: the noise's tile, its peaks a fifth and a ninth of it)
            }
            else view.V("uFoamAt", Vector4.zero);
            if (keys)
            {
                keyNow[0] = baked != null && view == baked ? 100 + viewSlots : nofRelease != null && view == nofRelease ? 300 + viewSlots
                    : aloneReleases[viewSlots] != null && view == aloneReleases[viewSlots] ? 400 + viewSlots : view == releases[viewSlots] ? 200 + viewSlots : viewSlots; keyNow[1] = n; keyNow[2] = np; keyNow[3] = ng; keyNow[4] = nh;
                keyNow[5] = shadeIn != null || shadeMode == 2 ? shadeMode : 0; keyNow[6] = far ? 1 : 0; keyNow[7] = behindAt != null && far ? 1 : 0;
                keyNow[8] = farOut ? 1 : 0; keyNow[9] = trailX >= 0 && behind != null && behindAt != null ? 1 : 0; keyNow[10] = leftHalf ? 1 : 0;
                keyNow[11] = FoamOn && FoamWide > 0f && FoamCover > 0f ? 1 : 0;
                keyNow[12] = !hasDepth ? -1 : depth is RenderTexture ? (int)((RenderTexture)depth).format : depth is Texture2D ? 500 + (int)((Texture2D)depth).format : 999;
                keyNow[13] = (int)hdr.format; keyNow[14] = aux != null ? (int)aux.format : -1; keyNow[15] = resX; keyNow[16] = hdr.height;
                keyNow[17] = Detail > 0f ? 1 : 0; keyNow[18] = Blocks ? 1 : 0; keyNow[19] = SunChain ? 1 : 0; keyNow[20] = Ragged > 0f ? 1 : 0;
                keyNow[21] = SameDeep > 0f ? 1 : 0; keyNow[22] = Skip > 0f ? 1 : 0; keyNow[23] = GlowFine > 0f ? 1 : 0;
                TellKey();
            }
            if (SmokeDots.Drawing != null) SmokeDots.Drawing.Eye(view, first.DirToWin);
            if (Kernel.Watch) view.WatchDrawn();                // (p178b)
            if (Kernel.Watch && Tune.ValueDump > 0f && !dumped && since >= Tune.ValueDump)
            { dumped = true; view.WatchDump(since.ToString("F1") + " s after the pass's first draw"); }      // (p179)
            if (leftHalf) view.RunFlat(hdr, aux, new Rect(0f, 0f, resX, hdr.height));
            else view.RunFlat(hdr, aux);
#if DEV
            if (DrawnTo != null && !farOut) { string to = DrawnTo; DrawnTo = null; WriteDrawn(to, hdr, aux, cam, wins, n, first, light); }
#endif
        }
#if DEV
        /// <summary>(Development build: Lab.Drawn) Where the next near pass writes what it has just been drawn from: each window's volumes as
        /// they are bound to it, the camera in its frame, and its picture.</summary>
        internal static string DrawnTo, DrawnSaid = "";
        void WriteDrawn(string to, RenderTexture hdr, RenderTexture aux, Camera cam, List<Window> wins, int n, Window first, SmokeLight light)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            System.Func<Vector3, string> V = v => v.x.ToString("R", ci) + " " + v.y.ToString("R", ci) + " " + v.z.ToString("R", ci);
            var t = cam.transform; var said = new System.Text.StringBuilder();
            said.Append("program ").Append(view == nofRelease ? "nof" : view == releases[viewSlots] ? "release" : aloneReleases[viewSlots] == view ? "alone" : "own").Append(' ').Append(viewSlots).Append('\n');
            said.Append("res ").Append(hdr.width).Append(' ').Append(hdr.height).Append('\n').Append("pos ").Append(V(first.ToFrame(t.position))).Append('\n').Append("right ").Append(V(first.DirToWin(t.right))).Append('\n')
                .Append("up ").Append(V(first.DirToWin(t.up))).Append('\n').Append("fwd ").Append(V(first.DirToWin(t.forward))).Append('\n').Append("tan ").Append(Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad).ToString("R", ci)).Append('\n')
                .Append("sun ").Append(V(light.SunDir)).Append('\n').Append("sunE ").Append(V(light.SunE)).Append('\n').Append("geff ").Append(light.GEff.ToString("R", ci)).Append('\n').Append("fd ").Append(light.FDelta.ToString("R", ci)).Append('\n')
                .Append("tamb ").Append(first.Sim.TAmb.ToString("R", ci)).Append('\n').Append("detail ").Append(Detail.ToString("R", ci)).Append('\n');
            using (var f = new System.IO.BinaryWriter(System.IO.File.Create(to + ".bin")))
            {
                for (int i = 0; i < n; i++)
                {
                    var w = wins[i]; Vector3 lo = w == first || w.SameFrame(first) ? w.Sim.Origin : first.ToFrame(w.CornerWorld);
                    said.Append("win ").Append(i).Append(' ').Append(V(lo)).Append(' ').Append(V(w.Size)).Append(' ').Append((w.Sim.H / w.Sim.R).ToString("R", ci)).Append(' ').Append(w.Presence.ToString("R", ci)).Append(' ')
                        .Append(w.Light.Fade.ToString("R", ci)).Append(' ').Append(w.Settling ? 1 : 0).Append('\n');
                    int k = 0;
                    foreach (var a in new[] { w.Light.O, w.Light.Lv, w.Light.PS, w.Light.PJ, w.Light.PN })
                    {
                        said.Append("vol ").Append("O Lv PS PJ PN".Split(' ')[k++]).Append(' ').Append(a.X).Append(' ').Append(a.Y).Append(' ').Append(a.Z).Append(' ').Append(a.Tiles).Append(' ').Append(a.Width).Append(' ').Append(a.Height).Append('\n');
                        float[] px = FluidSim.ReadAtlas(a).ToArray(); var raw = new byte[4 * px.Length]; System.Buffer.BlockCopy(px, 0, raw, 0, raw.Length); f.Write(raw);
                    }
                }
                foreach (var rt in new[] { hdr, aux })
                {
                    if (rt == null) continue;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBAFloat, false, true); var old = RenderTexture.active;
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false); RenderTexture.active = old;
                    said.Append("pic ").Append(rt == hdr ? "hdr" : "aux").Append(' ').Append(rt.width).Append(' ').Append(rt.height).Append('\n');
                    f.Write(tex.GetRawTextureData()); Object.Destroy(tex);
                }
            }
            System.IO.File.WriteAllText(to + ".txt", said.ToString()); DrawnSaid = to + ": " + n + " windows";
        }
#endif

        /// <summary>
        /// The smoke's shadow on the game's scene over the windows of both picture passes (sunshade.comp): the sun's optical
        /// depth from the surface at each pixel of the picture, in the frame of <paramref name="first"/>, the near pass's
        /// first window, which the near pass's own picture is drawn in. p70, 2026-12-03.
        /// </summary>
        public void Shade(RenderTexture dst, Camera cam, List<Window> wins, Texture depth, Window first)
        {
            int n = Mathf.Min(wins.Count, MaxShade);
            for (int i = 0; i < MaxShade; i++)
            {
                var w = wins[Mathf.Min(i, n - 1)];
                Vector3 lo = w == first || w.SameFrame(first) ? w.Sim.Origin : first.ToFrame(w.CornerWorld);
                shade.Tex(SLv[i], w.Light.Lv).V(SLo[i], lo).V(SBox[i], w.Size).F(SHf[i], w.Sim.H / w.Sim.R);
            }
            var t = cam.transform;
            bool hasDepth = depth != null;
            var dpar = hasDepth ? new Vector4(1f, cam.nearClipPlane, cam.farClipPlane, SystemInfo.usesReversedZBuffer ? 1f : 0f) : Vector4.zero;
            Texture dtex = hasDepth ? depth : Texture2D.whiteTexture;
            shade.Flat("uDepth", dtex).I3("uDepthSize", dtex.width, dtex.height, 0).V("uDepthPar", dpar).I3("uRes", dst.width, dst.height, 0)
                .V("uCamPos", first.ToFrame(t.position)).V("uCamR", first.DirToWin(t.right)).V("uCamU", first.DirToWin(t.up)).V("uCamF", first.DirToWin(t.forward))
                .F("uTanHalf", Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad)).V("uSunDir", first.Light.SunDir).I("uNumWin", n).F("uChainTie", ChainTie);
            if (SmokeDots.Drawing != null) SmokeDots.Drawing.Eye(shade, first.DirToWin);
            shade.RunFlat(dst);
        }

        /// <summary>(p211) Of the box lo..hi, the faces box a..b holds on past (1 in hLo and hHi): the whole face, to tol,
        /// and more than tol beyond it.</summary>
        static void HeldPast(Vector3 lo, Vector3 hi, float tol, Vector3 a, Vector3 b, ref Vector3 hLo, ref Vector3 hHi)
        {
            bool sx = a.x <= lo.x + tol && b.x >= hi.x - tol, sy = a.y <= lo.y + tol && b.y >= hi.y - tol, sz = a.z <= lo.z + tol && b.z >= hi.z - tol;
            if (sy && sz) { if (a.x < lo.x - tol) hLo.x = 1f; if (b.x > hi.x + tol) hHi.x = 1f; }
            if (sx && sz) { if (a.y < lo.y - tol) hLo.y = 1f; if (b.y > hi.y + tol) hHi.y = 1f; }
            if (sx && sy) { if (a.z < lo.z - tol) hLo.z = 1f; if (b.z > hi.z + tol) hHi.z = 1f; }
        }

        /// <summary>(session 614) Every texture a compute program names has to be set before it runs, read or not: those a draw may not set.</summary>
        public static void Named(ComputeShader c, int slots)
        {
            foreach (string n in new[] { "uBehind", "uShadeIn", "uBehindAt", "uBB", "uDepth", "kParams" }) c.SetTexture(0, Shader.PropertyToID(n), Texture2D.blackTexture);
            for (int i = 0; i < slots; i++)
            {
                foreach (var n in new[] { TcA, TcB, O, Lv, PS, PJ, PN }) c.SetTexture(0, Shader.PropertyToID(n[i]), Volumes.None);
                c.SetTexture(0, Shader.PropertyToID(O[i] + "_m3"), Volumes.None);
            }
            c.SetTexture(0, Shader.PropertyToID("uNoise"), Volumes.None);
        }

        public void Release() { Object.Destroy(pars); if (ownNoise) noise.Release(); kernels.Give(mine); }     // (p141: the shared noise stays; p177: the kernels kept for the next flight's pass)

        // (p178c, for tests: Tune.ViewJitter) The group of each of the picture pass's values: 1 the switches, counts and
        // settings; 2 the windows' own values and their volumes' shapes; 4 the scene's: the sun and the light, the foam,
        // the depth's and the picture's sizes, the lens; 8 those that change every frame or so anyway (the camera, the
        // frame's number, the detail's weight), never turned.
        static int GroupOf(string name)
        {
            if (name.EndsWith("_wrap_f", System.StringComparison.Ordinal)) return 16;     // (p179b: the volumes' edge modes)
            int m = name.IndexOf("_m", System.StringComparison.Ordinal);
            string stem = (m > 0 ? name.Substring(0, m) : name).TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            switch (stem)
            {
                case "uTcA": case "uTcB": case "uO": case "uLv": case "uPS": case "uPJ": case "uPN": case "uLo": case "uBox": case "uHf": case "uLc":
                case "uCutLo": case "uCutHi": case "uFadeLo": case "uFadeHi": case "uFadeM": case "uFadeTop": case "uRagM": case "uClearM": case "uDeepOk":
                case "uBk": case "uFr":
                    return 2;
                case "uSunDir": case "uSunE": case "uDustTint": case "uG": case "uGMix": case "uBBRange": case "uTAmb": case "uGeff": case "uFd": case "uB2w":
                case "uG2b": case "uShadowAmb": case "uPlTime": case "uFoamAt": case "uFoamUp": case "uFoamLit": case "uFoamPatch": case "uDepthPar":
                case "uDepthSize": case "uRes": case "uTanHalf":
                    return 4;
                case "uTw": case "uCamPos": case "uCamR": case "uCamU": case "uCamF": case "uFrame": case "uDetail":
                    return 8;
                default:
                    return 1;
            }
        }

        /// <summary>(p177) The program a draw of n windows is made with: the smallest packed that holds them.</summary>
        void Pick(int n)
        {
            viewSlots = Max;
            if (Tune.ViewByCount > 0.5f)
                for (int c = Mathf.Max(n, 1); c < Max; c++)
                {
                    if (views[c] == null && !notPacked[c])
                    {
                        string name = "view_nwin" + c;
                        if (kernels.Has(name)) { views[c] = kernels.Get(name); mine.Add(views[c]); }
                        else notPacked[c] = true;
                        Debug.Log("[SmokeLab] the picture pass's first draw of " + n + " windows: " + (views[c] != null ? "with " + name : "no " + name + " packed"));
                    }
                    if (views[c] != null) { viewSlots = c; break; }
                }
            genSlots = viewSlots;
            view = views[viewSlots];
            // (p180) Its release twin, packed with the values a release never changes as constants (kgen's release.json):
            // the same picture, and cheaper wherever the graphics driver draws its generic version of a program (all the
            // while on a driver that folds nothing in, and on NVIDIA's until it has built its own, for tens of seconds after
            // each new program in a launch, sessions 337 to 342). Set aside for the game once a value set differs (a test).
            // (p185: one written for each count of windows, 1 to 7, with that count packed in too, and drawn for that count
            // alone; a count without one is drawn with the generic program)
            if (Tune.ViewRelease > 0.5f && Kernel.SetAside == null)
            {
                int c = Mathf.Clamp(n, 1, Max);
                if (releases[c] == null && !noRelease[c])
                {
                    string name = (c == Max ? "view" : "view_nwin" + c) + "_release";
                    if (kernels.Has(name)) { releases[c] = kernels.Get(name); mine.Add(releases[c]); }
                    else noRelease[c] = true;
                    Debug.Log("[SmokeLab] the picture pass's release program for " + c + " windows: " + (releases[c] != null ? name + " (" + ReleaseValues.Count + " values and the count packed in)" : "none packed"));
                }
                if (releases[c] != null) { view = releases[c]; viewSlots = c; }
            }
        }

        // (p185c) Whether Draw lays any flame of the first n windows into the pass (its np over 0).
        static bool AnyPlume(List<Window> wins, int n, bool drawFlames, bool smokyFlames)
        {
            if (!drawFlames && !smokyFlames) return false;
            for (int wi = 0; wi < n; wi++)
                foreach (var p in wins[wi].Light.Plumes)
                    if (!p.Beyond && ((drawFlames && !p.Elsewhere) || (smokyFlames && p.Smoky))) return true;
            return false;
        }

        // ---- (p178, 2026-12-08, for tests: Tune.DrawKeys 1) What may have the graphics driver build versions of the picture
        // pass's program behind the game. Sessions 332 to 334: the driver compiles it again in pieces for some 100 s after
        // each blast, the picture twice as dear while a piece runs, and in a flight held still pieces still began 40 to 80 s
        // on; out of the game nothing tried set one off. Each draw's key: the program, the counts and switches among its
        // values, and the formats and sampling of its textures and targets; each key not drawn before in the flight is told
        // in the log once, with what changed since the last new key of the same pass, to be set beside the pieces' times.
        const int KeyWin = 24, KeyPer = 12;
        readonly int[] keyNow = new int[KeyWin + KeyPer * Max];
        readonly int[][] keyLast = new int[3][];
        readonly HashSet<ulong> keysSeen = new HashSet<ulong>();
        static readonly string[] KeyNames = { "program", "windows", "plumes", "glows", "boxes left", "shade mode", "behind", "far depth", "far out",
            "trail", "left half", "foam", "depth format", "picture format", "aux format", "width", "height", "detail", "blocks",
            "sun chain", "ragged", "same deep", "skip", "glow fine" };
        static readonly string[] KeyWinNames = { "is", "block", "ground", "clear fade", "deep ok", "frame", "O format", "Lv format", "PS format",
            "TcA format", "O levels", "O filter" };
        static readonly string[] KeyKinds = { "near alone", "near over far", "far" };

        static string KeyName(int i) { return i < KeyWin ? KeyNames[i] : "window " + (i - KeyWin) / KeyPer + " " + KeyWinNames[(i - KeyWin) % KeyPer]; }

        void TellKey()
        {
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < keyNow.Length; i++) { h ^= (uint)keyNow[i]; h *= 1099511628211UL; }
            if (!keysSeen.Add(h)) return;
            int kind = keyNow[8] > 0 ? 2 : keyNow[6] > 0 ? 1 : 0;
            var sb = new System.Text.StringBuilder("[SmokeLab] draw key " + keysSeen.Count + ", new (" + KeyKinds[kind] + "): ");
            var last = keyLast[kind];
            if (last == null)
            {
                for (int i = 0; i < keyNow.Length; i++) if (keyNow[i] != -9) sb.Append(KeyName(i)).Append(' ').Append(keyNow[i]).Append("; ");
                keyLast[kind] = last = new int[keyNow.Length];
            }
            else
                for (int i = 0; i < keyNow.Length; i++)
                    if (last[i] != keyNow[i]) sb.Append(KeyName(i)).Append(' ').Append(last[i]).Append(" to ").Append(keyNow[i]).Append("; ");
            System.Array.Copy(keyNow, last, keyNow.Length);
            Debug.Log(sb.ToString());
        }
    }
}
