using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// (p173, 2026-12-07, Tune.SeaParts) A blast at sea's water as parcels of drops that fly: thrown by the charge at its depth,
    /// pulled down by gravity, held back by the air and dragging it along, broken up by it and stripped of mist, and lost to the
    /// sea where they come down (sprayparts.comp says how). Nothing is set in the air after the throw: each frame the parcels
    /// are laid into the air cells of every window of their frame (spraysplat.hlsl, spraysmooth.comp: the light they stop, the
    /// mist they shed, their drag), the windows' steps take that (optical.comp, react.comp, forces.comp), and the parcels fly
    /// on against the finest window's air as their own drag leaves it. Until then the spray was a shape set in the air every
    /// step (Tune.SeaSpray, spray.glsl), its drops all held back alike: once past their top the whole spray came down as one
    /// body, a rigid slow fall, and every blast was the same shape grown or shrunk. Made by Flight's spouts once a blast at
    /// sea is laid (Make: null where it throws nothing); stepped each frame before the windows (Step); gone after
    /// Tune.SeaPartsLife s or with its blast (Release).
    /// </summary>
    public sealed class SprayParts
    {
        public const int PerRow = 512;
        const float RhoW = 1025f, SoundW = 1500f, Mu = 1.8e-5f, Sigma = 0.072f;
        public readonly Spout Spout;
        public readonly int Rows;
        // (p225, Tune.EarthParts) an explosive's crater on land (Spout.Land): its earth thrown as parcels of clods (ThrowEarth),
        // the same flight, the ground where the sea was, its grains as dense as rhoP and what they shed the air's dust
        public readonly bool Earth;
        readonly float rhoP;
        Vector4 earthA, earthB, earthC, earthD;
        /// <summary>(p225) Its crater, m round, the earth it throws, kg, and of that the powder thrown as dust, kg.</summary>
        public float Crater, EarthKg, Powder;
        readonly Window frame;                                   // a window of the frame the parcels fly in: they keep its metres
        readonly RenderTexture[] P = new RenderTexture[2], V = new RenderTexture[2], S = new RenderTexture[2];
        int cur;
        Kernel fly, splat, smooth;
        Kernel dots;                                             // (p226, Tune.EarthDots) an explosive's earth drawn as its clods
        Kernel flakes, flakeLight;                               // (p254, Tune.SeaFlakes) a blast at sea's water drawn as its flakes, and each parcel's light for them
        RenderTexture flakeL0, flakeL1;                          // (p254) each parcel's light this frame (seaflake.comp MODE 2)
        /// <summary>(p254) After an error drawing a blast at sea's flakes: drawn no more this game, the parcels the march's
        /// again (Lighting's uSprayOpt).</summary>
        public static bool FlakesBroken;
        readonly List<Kernel> mine = new List<Kernel>();
        readonly List<Window> wins = new List<Window>(), gone = new List<Window>();
        readonly HashSet<Window> laid = new HashSet<Window>();           // every window it has laid its drops in (Release)
        Atlas none;                                              // (bound where there is no window: never read)
        /// <summary>s since the blast, as the parcels have flown it.</summary>
        public float Age;
        float shedOver;                                          // s flown since the parcels' mist was last started again
        bool fresh = true;
        float sinceFly;                                          // s of frames since they last flew
        Window finest;                                           // the finest window of their frame: they fly with its steps
        Window At { get { return finest != null ? finest : frame; } }      // (session 615) whose frame and light they are drawn by: the one they were laid by may be gone, its place no longer kept up
        // (2026-12-29) They feel and feed every window standing over them, whatever its frame. Until then only those of the frame they were thrown in: a rocket is several blasts, the later ones
        // bring boxes of their own, and the mist the first ones' drops shed lay in boxes drawn no more, or in none: some splashes came down in a white surge and others on a bare sea.
        readonly Dictionary<Window, Vector3> offs = new Dictionary<Window, Vector3>();      // where each one's frame begins in the parcels' own
        Vector3 Off(Window w)
        {
            Vector3 o;
            return w != frame && offs.TryGetValue(w, out o) ? o : Vector3.zero;
        }
        Vector3 Low(Window w) { return w.Sim.Origin + Off(w); }
        Vector3 Here(Vector3d world) { return At.ToFrame(world) + Off(At); }
        /// <summary>The three they feel: the finest two and the widest.</summary>
        Window Of(int i) { return i < wins.Count ? wins[i == 2 ? wins.Count - 1 : i] : null; }
        bool Over(Window x)
        {
            if (x.SameFrame(frame)) return true;
            if (x.NukeOf != null || x.Distance(Spout.World) > 22f * Mathf.Pow(Mathf.Max(W, 1e-3f), 1f / 3f)) return false;
            Vector3 o;
            if (offs.TryGetValue(x, out o)) return !float.IsNaN(o.x);
            bool same = frame.FrameOf(x, out o);
            offs[x] = same ? o : new Vector3(float.NaN, 0f, 0f);
            return same;
        }
        readonly Dictionary<Window, float> laidFor = new Dictionary<Window, float>();   // each window's step they were last laid for, s
        public bool Done;
        /// <summary>Its throw, for the log.</summary>
        public string Said;
        Vector3 from, up;
        float seaH, g, rhoA, seed;
        static int thrown;                      // (p174c) blasts at sea thrown this game
        Vector4 spall, vent, plume, jets, drop, brk, splash, mass, bubble, shield, skirt, fine;
        public float W, Depth, DepthThrow, Bubble, Period, VentSpeed, VentWide, VentAt, VentFor, SpallReach, SpallTop, VentWater, SpallWater, VentShare;
        public float Sheet;                     // (p173e) how thick the vent's sheets are thrown, m
        /// <summary>(p235, Tune.SeaFoamField) The sea's foam field its parcels feed as they come down on the sea (Flight sets it).</summary>
        public SeaFoam Foam;
        Vector3 foamE, foamN;                   // (p235) east and north at the blast, in its frame
        int checkNext;
        static readonly float[] CheckAt = { 0.25f, 0.5f, 1f, 2f, 3f, 4f, 6f, 8f, 12f, 16f, 24f, 32f, 1e9f };
        static readonly string[] LvN = { "uLv0", "uLv1", "uLv2" }, PsN = { "uPS0", "uPS1", "uPS2" }, SdN = { "uSD0", "uSD1", "uSD2" }, LoN = { "uLo0", "uLo1", "uLo2" }, BoxN = { "uBox0", "uBox1", "uBox2" };
        static readonly string[] WN = { "uW0", "uW1", "uW2" }, KN = { "uK0", "uK1", "uK2" }, MN = { "uM0", "uM1", "uM2" },
                                 AtN = { "uW0At", "uW1At", "uW2At" }, NN = { "uW0N", "uW1N", "uW2N" };

        SprayParts(Spout s, Window home, int rows)
        {
            Spout = s; frame = home; Rows = rows;
            Earth = s.Land; rhoP = Earth ? Mathf.Max(Tune.EarthPartsGrain, 100f) : RhoW;
            for (int i = 0; i < 2; i++) { P[i] = Flat(); V[i] = Flat(); S[i] = Flat(); }
            var ks = SmokeFlight.Kernels;
            fly = ks.Get("sprayparts"); mine.Add(fly);
            splat = ks.Get("spraysplat"); mine.Add(splat);
            smooth = ks.Get("spraysmooth"); mine.Add(smooth);
            // (p226: taken whatever Tune.EarthDots says, which Dots reads each frame: a flight may change it as it goes; p230:
            // the sea's drops too, by Tune.SeaDots)
            if (ks.Has("earthdots")) { dots = ks.Get("earthdots"); mine.Add(dots); }
            // (p254: the sea's water as its flakes, by Tune.SeaFlakes, read each frame)
            if (!Earth && ks.Has("seaflakes") && ks.Has("seaflake_mode0") && ks.Has("seaflake_mode1") && ks.Has("seaflake_mode2") && ks.Has("seaflake_mode3"))
            {
                flakes = ks.Get("seaflakes"); mine.Add(flakes);
                flakeLight = ks.Get("seaflake_mode2"); mine.Add(flakeLight);
                flakeL0 = Flat(); flakeL1 = Flat();
            }
            none = new Atlas(1, 1, 1, RenderTextureFormat.ARGBFloat);
        }

        RenderTexture Flat()
        {
            var rt = new RenderTexture(PerRow, Rows, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            rt.filterMode = FilterMode.Point; rt.wrapMode = TextureWrapMode.Clamp; rt.useMipMap = false; rt.autoGenerateMips = false;
            rt.Create();
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = old;
            return rt;
        }

        /// <summary>The parcels of a blast at sea laid in <paramref name="home"/> (its frame theirs), or null where it throws nothing.</summary>
        public static SprayParts Make(Spout s, Window home)
        {
            if (s == null || home == null || home.Sim == null || s.Body == null || !s.Body.atmosphere || SmokeFlight.Kernels == null) return null;
            SprayParts p = null;
            try
            {
                // (session 615, Tune.SeaPartsFor: a smaller blast's water in as many fewer parcels as its column's face is smaller, an eighth of them at the least)
                float some = s.Land || !(Tune.SeaPartsFor > 0f) ? 1f : Mathf.Clamp(Mathf.Pow(Mathf.Max(s.Tnt, 0.01f) / Tune.SeaPartsFor, 2f / 3f), s.Bare ? 0.0625f : 0.125f, 1f);
                p = new SprayParts(s, home, Mathf.Clamp(Mathf.RoundToInt((s.Land ? Tune.EarthPartsRows : Tune.SeaPartsRows) * some), 1, 1024));
                if (s.Land ? p.ThrowEarth() : p.Throw()) return p;
                p.Release();
                Debug.Log(s.Land ? "[SmokeLab] an explosive's earth: nothing thrown (" + s.Tnt.ToString("F0") + " kg TNT " + s.Over.ToString("F1") + " m over the ground, p225)"
                                 : "[SmokeLab] a blast at sea's drops: nothing thrown (" + s.Tnt.ToString("F0") + " kg TNT " + s.Depth.ToString("F1") + " m down, p173)");
            }
            catch (Exception e) { Debug.LogError("[SmokeLab] a blast's parcels: " + e); if (p != null) p.Release(); }
            return null;
        }

        /// <summary>
        /// (p225, Tune.EarthParts) The throw's figures for an explosive's crater on land (Spout.Tnt, kg of TNT; Spout.Over, how high
        /// over the ground it went off): the crater (EarthPartsCrater W^1/3 m round, a bowl EarthPartsDepth of that deep), the earth
        /// it throws (EarthPartsShare of the bowl's, less the higher it went off, none at 1.2 W^1/3), and the speeds, times and
        /// angles it goes at (Housen and Holsapple's ejecta: sprayparts.comp's throwOf says how, false where it throws nothing).
        /// </summary>
        bool ThrowEarth()
        {
            var body = Spout.Body;
            g = Mathf.Max((float)(body.GeeASL * 9.81), 0.5f);
            double alt = Math.Max(Spout.Alt, 0.0), pk = body.GetPressure(alt), T = Math.Max(body.GetTemperature(alt), 60.0);
            rhoA = (float)Math.Max(body.GetDensity(pk, T), 1e-3);
            W = Mathf.Max(Spout.Tnt, 0.01f);
            float W3 = Mathf.Pow(W, 1f / 3f);
            float Rc = Mathf.Max(Tune.EarthPartsCrater, 0.01f) * W3, Hc = Mathf.Max(Tune.EarthPartsDepth, 0f) * Rc;
            float high = Mathf.Clamp01(1f - Mathf.Max(Spout.Over, 0f) / (1.2f * W3));
            float earth = high * Mathf.Clamp01(Tune.EarthPartsShare) * Mathf.Max(Tune.EarthPartsRho, 1f) * 0.5f * Mathf.PI * Rc * Rc * Hc;
            if (!(earth > 1f)) return false;
            // (thrown from the crushed ground round the charge out to the rim: each parcel carries its ring's earth, x (1 - (x / R)^2)
            // of the bowl's depth there; norm the mean of that over the ring thrown, s = x / R from si to 1)
            float xi = Mathf.Min(Mathf.Max(Tune.EarthPartsInner, 0f) * W3, 0.5f * Rc), si = xi / Rc;
            float norm = (1f - si) * (1f + si) * (1f + si) / 4f;
            float vs = Mathf.Max(Tune.EarthPartsC1, 0f) * Mathf.Sqrt(g * Rc), mu = Mathf.Clamp(Tune.EarthPartsMu, 0.2f, 0.8f);
            float Tc = Mathf.Max(Tune.EarthPartsTime, 0f) * Mathf.Sqrt(Rc / g), most = Mathf.Max(Tune.EarthPartsMost, 1f);
            float fastest = Mathf.Min(vs * Mathf.Pow(Mathf.Max(si, 1e-3f), -1f / mu) * Mathf.Pow(Mathf.Max(1f - si / 1.1f, 0f), 0.3f), most);
            Depth = DepthThrow = Bubble = Period = SpallReach = SpallTop = SpallWater = 0f;
            VentWide = VentSpeed = VentAt = VentFor = VentWater = VentShare = Sheet = 0f;
            Crater = Rc; EarthKg = earth;
            // (its frame: the home window's; the ground under the blast, and up)
            from = frame.ToFrame(Spout.World);
            Vector3d ea, ua, na;
            Spout.Axes(out ea, out ua, out na);
            up = frame.DirToWin((Vector3)ua).normalized;
            seaH = Vector3.Dot(from, up);
            float ts = global::VolumetricExplosions.Settings.TestSeed;
            thrown++;
            seed = ts > 0f ? (ts * 7919f) % 613f
                 : (float)(Math.Abs(Spout.Lat * 7919.0 + Spout.Lon * 104729.0 + Planetarium.GetUniversalTime() * 7.31 + thrown * 97.0) % 613.0);
            spall = Vector4.zero; vent = Vector4.zero; bubble = Vector4.zero;
            plume = new Vector4(0f, Mathf.Max(Tune.EarthPartsScatter, 0f), 0f, Mathf.Clamp01(Tune.EarthPartsGaps));
            jets = new Vector4(Mathf.Max(Tune.EarthPartsJetFreq, 0.5f), Mathf.Clamp01(Tune.EarthPartsJetLeast), Mathf.Clamp(Tune.EarthPartsJetWide, 0.2f, 1.5f), 1f);
            // (x and y the clods at the middle and the rim, z their spread; w: a falling clod holds together whatever its size)
            drop = new Vector4(Mathf.Max(Tune.EarthPartsClodIn, 1e-5f), Mathf.Max(Tune.EarthPartsClodOut, 1e-5f), Mathf.Max(Tune.EarthPartsClodSpread, 0f), 1f);
            // (z: each thrown at its own time, as the vent's; w: the earth's way)
            shield = new Vector4(Tune.SeaPartsShield > 0.5f ? 1f : 0f, Mathf.Clamp(Mathf.Round(Tune.SeaPartsShieldSteps), 1f, 16f), 1f, 1f);
            brk = new Vector4(Mathf.Max(Tune.SeaPartsWeber, 1f), Mathf.Max(Tune.EarthPartsBreakTime, 0.1f), Mathf.Clamp01(Tune.EarthPartsFines), Mathf.Max(Tune.EarthPartsDust, 1e-7f));
            skirt = Vector4.zero; fine = new Vector4(1f, 0f, 0f, 0f);
            splash = new Vector4(Mathf.Clamp01(Tune.EarthPartsSplash), Mathf.Max(Tune.EarthPartsSplashFrom, 0f), Mu, Mathf.Max(Tune.EarthPartsCohesion, 1e-3f));
            mass = new Vector4(0f, 0f, SoundW, rhoP);
            earthA = new Vector4(Rc, vs, 1f / mu, most);
            earthB = new Vector4(Tc, xi, Tune.EarthPartsAngleMid * Mathf.Deg2Rad, Tune.EarthPartsAngleRim * Mathf.Deg2Rad);
            // (the crushed ground's powder, Spout.Dust kg: thrown from each parcel as Pmax (v / vP)^2 of its earth, all of it
            // from vP on, v its throw's speed before the fingers gather it; Pmax so that the parcels throw Spout.Dust in all)
            float vP = Mathf.Max(Tune.EarthPartsPowderSpeed, 1f), wSum = 0f, sSum = 0f;
            for (int i = 0; i < 400; i++)
            {
                float s = si + (1f - si) * (i + 0.5f) / 400f, ring = s * (1f - s * s);
                float vH = Mathf.Min(vs * Mathf.Pow(s, -1f / mu) * Mathf.Pow(Mathf.Max(1f - s / 1.1f, 0f), 0.3f), most), q = vH / vP;
                wSum += ring * Mathf.Min(q * q, 1f); sSum += ring;
            }
            float powderOf = sSum > 0f ? earth * wSum / sSum : 0f, pMax = powderOf > 1e-3f ? Mathf.Clamp01(Mathf.Max(Spout.Dust, 0f) / powderOf) : 0f;
            Powder = pMax * powderOf;
            earthC = new Vector4(pMax, vP, earth, Mathf.Max(norm, 1e-4f));
            earthD = new Vector4(Mathf.Max(Tune.EarthPartsPowderTime, 0f), 0f, 0f, 0f);  // (p225c: shed as it flies)
            Said = W.ToString("F0") + " kg TNT " + Spout.Over.ToString("F1") + " m over the ground: its crater " + (2f * Rc).ToString("F1") + " m across and "
                   + Hc.ToString("F1") + " m deep, " + (earth / 1000f).ToString("F1") + " t of earth thrown from " + xi.ToString("F2") + " m out at up to "
                   + fastest.ToString("F0") + " m/s, the rim's last at " + Tc.ToString("F2") + " s, " + Tune.EarthPartsAngleMid.ToString("F0") + " to "
                   + Tune.EarthPartsAngleRim.ToString("F0") + " degrees up, in fingers " + Tune.EarthPartsJetFreq.ToString("F1") + " to the radian; clods "
                   + (1000f * Tune.EarthPartsClodIn).ToString("F0") + " to " + (1000f * Tune.EarthPartsClodOut).ToString("F0") + " mm; " + Powder.ToString("F0")
                   + " kg of it powder, shed as dust over its first " + Tune.EarthPartsPowderTime.ToString("F2") + " s of flight (" + (100f * pMax).ToString("F0") + "% of what is thrown at " + vP.ToString("F0") + " m/s and over); " + (PerRow * Rows)
                   + " parcels, their fingers' chance from " + seed.ToString("F1") + (ts > 0f ? " (TestSeed)" : "") + " (p225)";
            return true;
        }

        /// <summary>
        /// The throw's figures from the charge (Spout.Tnt, kg of TNT) and its depth (Spout.Depth), the sea's gravity and the air:
        /// the shock's spall (Cole's peak pressure and decay time) and, where the charge lies less deep than its gas bubble grows,
        /// the bubble's vent (its most radius and period by the usual figures, its wall's speed when it reaches the surface by
        /// Rayleigh's, doubled at the free surface, false where it throws nothing).
        /// </summary>
        bool Throw()
        {
            var body = Spout.Body;
            g = Mathf.Max((float)(body.GeeASL * 9.81), 0.5f);
            double alt = Math.Max(Spout.Alt, 0.0), pk = body.GetPressure(alt), T = Math.Max(body.GetTemperature(alt), 60.0);
            float pAir = (float)Math.Max(pk * 1000.0, 1.0);
            rhoA = (float)Math.Max(body.GetDensity(pk, T), 1e-3);
            W = Mathf.Max(Spout.Tnt, 0.01f);
            float W3 = Mathf.Pow(W, 1f / 3f);
            Depth = Mathf.Max(Spout.Depth, 0f);
            float Ph = pAir + RhoW * g * Depth, head = Ph / (RhoW * 9.81f);
            Bubble = 3.38f * Mathf.Pow(W / head, 1f / 3f);
            Period = 2.11f * W3 / Mathf.Pow(head, 5f / 6f);
            DepthThrow = Mathf.Max(Depth, Mathf.Max(0.25f * Bubble, 0.1f * W3));
            // (the spall: out to where it lifts the sea at Tune.SeaPartsSpallLeast)
            float least = Mathf.Max(Tune.SeaPartsSpallLeast, 0.1f), dT = DepthThrow, WS = Mathf.Pow(Mathf.Max(W * Mathf.Clamp01(Spout.Shock), 1e-3f), 1f / 3f);       // (session 615: what of it strikes)
            Func<float, float> vUp = h =>
            {
                float R = Mathf.Sqrt(h * h + dT * dT), Pk = Mathf.Min(52.4e6f * Mathf.Pow(WS / R, 1.13f), 2e8f);
                return 2f * Pk / (RhoW * SoundW) * dT / R;
            };
            SpallReach = 0f;
            if (vUp(0f) > least)
            {
                float lo = 0f, hi = 1f;
                while (vUp(hi) > least && hi < 1e5f) hi *= 2f;
                for (int i = 0; i < 40; i++) { float m = 0.5f * (lo + hi); if (vUp(m) > least) lo = m; else hi = m; }
                SpallReach = lo;
            }
            float share = Mathf.Clamp01(Tune.SeaPartsSpallShare), keep = Mathf.Max(Tune.SeaPartsSpallSpeed, 0f);
            SpallWater = 0f;
            for (int i = 0; i < 64; i++)
            {
                float h = (i + 0.5f) / 64f * SpallReach, R = Mathf.Sqrt(h * h + dT * dT), cs = dT / R;
                float th = 92.5e-6f * WS * Mathf.Pow(WS / R, -0.22f);
                SpallWater += share * RhoW * Mathf.Min(SoundW * th * cs, 0.5f * dT) * 2f * Mathf.PI * h * SpallReach / 64f;
            }
            float v0 = keep * vUp(0f);
            SpallTop = v0 * v0 / (2f * g);
            // (the vent)
            bool vents = DepthThrow < 0.95f * Bubble;
            VentWide = VentSpeed = VentAt = VentFor = VentWater = VentShare = 0f;
            if (vents)
            {
                VentWide = Mathf.Sqrt(Bubble * Bubble - DepthThrow * DepthThrow) * Mathf.Max(Tune.SeaPartsVentWide, 0f);
                float wall = Mathf.Sqrt(2f / 3f * Ph / RhoW * (Mathf.Pow(Bubble / DepthThrow, 3f) - 1f));
                VentSpeed = Mathf.Min(2f * wall, Mathf.Max(Tune.SeaPartsVentMost, 1f)) * Mathf.Max(Tune.SeaPartsVentSpeed, 0f);
                VentAt = 0.5f * Period * Mathf.Pow(DepthThrow / Bubble, 2.5f);
                VentFor = Mathf.Max(0.5f * Period - VentAt, 0.05f);
                VentWater = RhoW * Mathf.PI * VentWide * VentWide * DepthThrow * Mathf.Max(Tune.SeaPartsMass, 0f);
                VentShare = SpallReach > 0f ? Mathf.Clamp01(Tune.SeaPartsShare) : 1f;
                if (!(VentWater > 0f) || !(VentSpeed > 0.5f)) { VentShare = 0f; VentSpeed = 0f; }
            }
            if (!(VentSpeed > 0f) && !(SpallReach > 0f && SpallWater > 0f)) return false;
            int nAll = PerRow * Rows, nVent = Mathf.FloorToInt(nAll * VentShare);
            // (its frame: the home window's; the sea's surface over the charge, and up)
            from = frame.ToFrame(Spout.World);
            Vector3d ea, ua, na;
            Spout.Axes(out ea, out ua, out na);
            up = frame.DirToWin((Vector3)ua).normalized;
            seaH = Vector3.Dot(from, up);
            foamE = frame.DirToWin((Vector3)ea).normalized; foamN = frame.DirToWin((Vector3)na).normalized;
            // (p174c, 2026-12-07) Each blast its own jets: the chance starts from where it went off, when, and how many blasts at
            // sea this game has thrown, so that two at the same place (a test's flights, a second torpedo on the same spot) still
            // differ, as no two real ones are alike; Settings.TestSeed above nought pins it for setting one look against another.
            float ts = global::VolumetricExplosions.Settings.TestSeed;
            thrown++;
            seed = ts > 0f ? (ts * 7919f) % 613f
                 : (float)(Math.Abs(Spout.Lat * 7919.0 + Spout.Lon * 104729.0 + Planetarium.GetUniversalTime() * 7.31 + thrown * 97.0) % 613.0);
            spall = new Vector4(WS, SpallReach, keep, least);
            vent = new Vector4(VentSpeed, VentWide, VentAt, VentFor);
            bubble = new Vector4(Bubble, 2f / 3f * Ph / RhoW, Mathf.Max(Tune.SeaPartsVentSpeed, 0f), Mathf.Max(Tune.SeaPartsLean, 0f));
            plume = new Vector4(Mathf.Max(Tune.SeaPartsCos, 0f), Mathf.Max(Tune.SeaPartsScatter, 0f), Mathf.Clamp01(Tune.SeaPartsLate), Mathf.Clamp01(Tune.SeaPartsGaps));
            jets = new Vector4(Mathf.Max(Tune.SeaPartsJetFreq, 0.5f), Mathf.Clamp01(Tune.SeaPartsJetLeast), Mathf.Clamp(Tune.SeaPartsJetWide, 0.2f, 1.5f), VentShare);
            // (p173e: the vent's sheets as thick as a share of the water over the bubble, Tune.SeaPartsSheet)
            Sheet = Mathf.Max(Tune.SeaPartsSheet > 0f ? Tune.SeaPartsSheet * DepthThrow : Tune.SeaPartsVentDrop, 1e-5f);
            drop = new Vector4(Mathf.Max(Tune.SeaPartsSpallDrop, 1e-5f), Sheet, Mathf.Max(Tune.SeaPartsDropSpread, 0f), Mathf.Max(Tune.SeaPartsDropMost, 1e-4f));
            shield = new Vector4(Tune.SeaPartsShield > 0.5f ? 1f : 0f, Mathf.Clamp(Mathf.Round(Tune.SeaPartsShieldSteps), 1f, 16f), Tune.SeaPartsBirth > 0.5f ? 1f : 0f, 0f);
            brk = new Vector4(Mathf.Max(Tune.SeaPartsWeber, 1f), Mathf.Max(Tune.SeaPartsBreakTime, 0.1f), Mathf.Clamp01(Tune.SeaPartsShed), Mathf.Max(Tune.SeaPartsMist, 1e-7f));
            skirt = new Vector4(Mathf.Clamp01(Tune.SeaPartsSkirt), Mathf.Max(Tune.SeaPartsSkirtFrom, 0.5f), Mathf.Max(Tune.SeaPartsSkirtUp, 0f), Mathf.Max(Tune.SeaPartsSkirtDrop, 1e-4f));
            fine = new Vector4(Mathf.Clamp01(Tune.SeaPartsFine), Mathf.Max(Tune.SeaPartsMistUp, 0f), Mathf.Max(Tune.SeaPartsMistMost, 0f), 0f);
            splash = new Vector4(Mathf.Clamp01(Tune.SeaPartsSplash), Mathf.Max(Tune.SeaPartsSplashFrom, 0f), Mu, Sigma);
            mass = new Vector4(share, nVent > 0 ? VentWater / nVent : 0f, SoundW, RhoW);
            Said = W.ToString("F0") + " kg TNT " + Depth.ToString("F1") + " m down (thrown as from " + DepthThrow.ToString("F1") + " m): its bubble "
                   + Bubble.ToString("F1") + " m round at most, " + Period.ToString("F2") + " s; "
                   + (VentSpeed > 0f ? "it vents " + VentWide.ToString("F1") + " m round at " + VentAt.ToString("F2") + " s for " + VentFor.ToString("F2") + " s, its water thrown up to "
                                       + VentSpeed.ToString("F0") + " m/s (" + (VentSpeed * VentSpeed / (2f * g)).ToString("F0") + " m without the air), " + (VentWater / 1000f).ToString("F0") + " t"
                                       + " in sheets " + (Sheet * 1000f).ToString("F0") + " mm thick"
                                     : "it does not vent")
                   + "; its spall out to " + SpallReach.ToString("F0") + " m, up to " + v0.ToString("F0") + " m/s (" + SpallTop.ToString("F0") + " m), "
                   + (SpallWater / 1000f).ToString("F1") + " t of spray; " + nAll + " parcels, " + nVent + " the vent's, its jets' chance from "
                   + seed.ToString("F1") + (ts > 0f ? " (TestSeed)" : "")
                   + (Tune.SeaPartsShield > 0.5f ? ", its spray shielding its own drops" : "") + (Tune.SeaPartsBirth > 0.5f ? ", each thrown as the bubble's wall reaches it" : "")
                   + " (p173e)";
            return true;
        }

        /// <summary>
        /// A frame (Flight calls it before the windows step, having cleared their SprayOn): the windows of its frame found (the
        /// finest first), the drops last laid in each kept on. The parcels fly with the finest window's steps (BeforeStep), so
        /// that the drag they take the air takes back over the same step; where it has not stepped for Tune.SeaPartsWait s
        /// (asleep, or gone), they are laid in every window and flown here.
        /// </summary>
        public void Step(float dt, List<Window> all)
        {
            if (Done) return;
            wins.Clear();
            foreach (var x in all)
                if (x != null && x.Sim != null && x.Retire < 0f && x.Body == Spout.Body && Over(x)) wins.Add(x);
            wins.Sort((a, b) => a.Sim.H != b.Sim.H ? a.Sim.H.CompareTo(b.Sim.H) : (a.SameFrame(frame) ? 0 : 1).CompareTo(b.SameFrame(frame) ? 0 : 1));
            gone.Clear();
            foreach (var kv in laidFor) if (!wins.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var x in gone) laidFor.Remove(x);
            finest = wins.Count > 0 ? wins[0] : null;
            if (finest == null) frame.UpdateFrame();
            foreach (var w in wins) if (laid.Contains(w) && w.Sim.SprayD0 != null) { w.Sim.SprayOn = true; w.Sim.SprayEarth |= Earth; }
            sinceFly += dt;
            if (sinceFly > Mathf.Max(Tune.SeaPartsWait, 0.05f))
            {
                float took = Mathf.Min(sinceFly, 0.1f);
                foreach (var w in wins) Lay(w, took);
                Fly(took);
            }
            if (Tune.SeaPartsCheck > 0.5f && Age >= CheckAt[checkNext])
            {
                while (Age >= CheckAt[checkNext]) checkNext++;
                Check();
            }
            if (Age > Mathf.Max(Earth ? Tune.EarthPartsLife : Tune.SeaPartsLife, 1f)) Done = true;
        }

        /// <summary>
        /// Flight, just before window <paramref name="w"/> steps <paramref name="took"/> s: the parcels laid in its cells for that
        /// step, and if it is the finest of their frame, flown over the same step against its air as the step will leave it.
        /// </summary>
        public void BeforeStep(Window w, float took)
        {
            if (Done || w == null || !(took > 0f) || !wins.Contains(w)) return;
            Lay(w, took);
            if (w == finest) Fly(took);
        }

        /// <summary><paramref name="dt"/> s flown in steps of no more than Tune.SeaPartsStep, the mist they shed started again.</summary>
        void Fly(float dt)
        {
            shedOver = 0f; fresh = true;
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / Mathf.Max(Tune.SeaPartsStep, 0.002f) - 1e-3f), 1, 8);
            float h = dt / n, a0 = Age;
            for (int i = 0; i < n; i++) FlyStep(h, dt);
            sinceFly = 0f;
            // (p235) the parcels that came down on the sea in these steps laid in its foam field
            if (Foam != null && !Foam.Done && !Earth) Foam.Lay(P[cur], S[cur], PerRow, Rows, from, foamE, foamN, a0, Age);
        }

        /// <summary>The parcels laid in <paramref name="w"/>'s air cells for its step of <paramref name="dt"/> s.</summary>
        void Lay(Window w, float dt)
        {
            var sim = w.Sim;
            // (p225b) every blast's parcels laid in the window this round add up: the first clears what is laid, the others'
            // points add to it (the splat adds where they fall), and each smooths the sum so far into SprayD0 and SprayD1, the
            // last laid so leaving them all (until 2026-12-18 each blast had raw volumes of its own and the last to be laid
            // overwrote the rest's: two blasts in a window, and only the newer one's earth or water was seen or felt)
            bool first = sim.SprayRoundLaid != sim.SprayRound;
            sim.SprayRoundLaid = sim.SprayRound;
            if (sim.SprayD0 == null || sim.SprayD0.Tex == null)
            {
                first = true;
                sim.SprayD0 = new Atlas(sim.Nx, sim.Ny, sim.Nz, RenderTextureFormat.ARGBFloat, FilterMode.Bilinear);
                sim.SprayD1 = new Atlas(sim.Nx, sim.Ny, sim.Nz, RenderTextureFormat.ARGBFloat, FilterMode.Bilinear);
            }
            bool smoothOn = Tune.SeaPartsSmooth > 0.5f;
            Atlas t0 = sim.SprayD0, t1 = sim.SprayD1;
            if (smoothOn)
            {
                if (sim.SprayRaw0 == null || sim.SprayRaw0.Tex == null || sim.SprayRaw1 == null || sim.SprayRaw1.Tex == null)
                {
                    if (sim.SprayRaw0 != null) sim.SprayRaw0.Release();
                    if (sim.SprayRaw1 != null) sim.SprayRaw1.Release();
                    sim.SprayRaw0 = new Atlas(sim.Nx, sim.Ny, sim.Nz, RenderTextureFormat.ARGBFloat, FilterMode.Point);
                    sim.SprayRaw1 = new Atlas(sim.Nx, sim.Ny, sim.Nz, RenderTextureFormat.ARGBFloat, FilterMode.Point);
                    first = true;
                }
                t0 = sim.SprayRaw0; t1 = sim.SprayRaw1;
            }
            if (first) { t0.Clear(Color.clear); t1.Clear(Color.clear); }
            if (laid.Add(w)) sim.SprayUsers++;
            if (!Earth) w.MistLeft = 60f;
            laidFor[w] = dt;
            // (p240, Tune.EarthPartsPath) an explosive's earth's powder laid at up to so many points along each parcel's last
            // flight (two to a cell of its length), and kept as laid where the rest is smoothed (spraysmooth.comp's uSmooth.y).
            // (A blast at sea's mist laid the same, session 544: the pictures the same to a quarter of a grey level, the
            // drops' own light-stopping making its look, and the mist kept twice as long, concentrated: not taken.)
            int nPath = Earth && Tune.EarthPartsPath > 1.5f ? Mathf.Clamp(Mathf.RoundToInt(Tune.EarthPartsPath), 2, 16) : 1;
            // (p241, Tune.SeaPartsSpread) a blast at sea's parcel stands for thousands of drops of many sizes, which the air
            // slows each its own way, so that they part as they fly: its light-stopping laid at SeaPartsSpreadPoints points
            // spread about it, a normal's deviation of SeaPartsSpread m/s for the time since the blast (no more than
            // SeaPartsSpreadMost m), the last where it is; its pull, push, water and mist where it is alone. Laid where it is,
            // a jet's parcels coming to the top of their way together drew it as one round ball.
            float spreadR = !Earth && Tune.SeaPartsSpread > 0f ? Mathf.Min(Tune.SeaPartsSpread * Age, Mathf.Max(Tune.SeaPartsSpreadMost, 0f)) : 0f;
            bool spreadOn = spreadR > 0.1f * sim.H && Tune.SeaPartsSpreadPoints > 1.5f;
            if (spreadOn) nPath = Mathf.Clamp(Mathf.RoundToInt(Tune.SeaPartsSpreadPoints), 2, 16);
            splat.Flat("uP", P[cur]).Flat("uV", V[cur]).Flat("uS", S[cur])
                 .V("uPartDim", new Vector4(PerRow, Rows, 0f, seed))
                 // (p226b: and the powder its parcels still carry, for the sun's light when the earth is drawn as dots)
                 .V("uSplatE", new Vector4(Earth ? Mathf.Max(Tune.EarthDotsPowderFaces, 0f) : 0f, Age, nPath, shedOver))
                 .V("uSplatF", new Vector4(spreadOn ? spreadR : 0f, spreadOn ? 1f : 0f, 0f, 0f))
                 .V("uSplatUp", new Vector4(up.x, up.y, up.z, seaH))
                 .V("uEarthA", earthA).V("uEarthB", earthB).V("uEarthC", earthC).V("uEarthD", earthD)
                 .V("uSplatAt", new Vector4(Low(w).x, Low(w).y, Low(w).z, sim.H))
                 .V("uSplatN", new Vector4(sim.Nx, sim.Ny, sim.Nz, t0.Tiles))
                 .V("uSplatOut", new Vector4(t0.Width, t0.Height, 0f, 0f))
                 .V("uSplatK", new Vector4(shedOver > 1e-6f ? 1f / shedOver : 0f, rhoP, 2f * Mathf.Max(Earth ? Tune.EarthPartsOptic : Tune.SeaPartsOptic, 0f), Tune.SeaPartsCouple > 0.5f ? 1f : 0f))
                 .V("uSplatG", new Vector4(-g * dt * up.x, -g * dt * up.y, -g * dt * up.z, dt))
                 .RunPoints(8 * nPath * PerRow * Rows, t0, t1);
            if (smoothOn) smooth.Tex("uD0", t0).Tex("uD1", t1).I3("uSN", sim.Nx, sim.Ny, sim.Nz)
                                .V("uSmooth", new Vector4(Tune.SeaPartsSmoothPull > 0.5f ? 1f : 0f, Earth && nPath > 1 ? 1f : 0f, 0f, 0f)).Run(sim.SprayD0, sim.SprayD1);
            sim.SprayOn = true;
            sim.SprayEarth = first ? Earth : sim.SprayEarth || Earth;   // (p225: its light the earth's, what it sheds the air's dust)
        }

        /// <summary>A step of <paramref name="h"/> s, against the air as the windows' step of <paramref name="dt"/> s will leave it.</summary>
        /// <summary>(p226, Tune.EarthDots; p230, Tune.SeaDots) Whether it draws its earth as clods, or the sea's drops as
        /// dots (DrawDots).</summary>
        public bool Dots { get { return dots != null && !Done && Age > 0f && (Earth ? Tune.EarthDots > 0.5f : Tune.SeaDots > 0.5f); } }

        /// <summary>(p254, Tune.SeaFlakes) Whether it draws a blast at sea's water as its flakes (DrawFlakes).</summary>
        public bool Flakes { get { return flakes != null && !Done && Age > 0f && !Earth && Tune.SeaFlakes > 0.5f && !FlakesBroken; } }

        /// <summary>How high a blast's water is thrown, m (the Navy's plumes: 30 W^1/3).</summary>
        public float High { get { return 30f * Mathf.Pow(Mathf.Max(W, 1e-3f), 1f / 3f); } }

        /// <summary>(2026-12-29, Tune.SeaSoft) How far its water is a veil by now (seaflake.comp MODE 1).</summary>
        public float Veil
        {
            get
            {
                float x = Mathf.Clamp01((Ripe - Tune.SeaSoftFrom) / Mathf.Max(Tune.SeaSoftFull - Tune.SeaSoftFrom, 0.01f));
                return Tune.SeaSoft > 0f ? Mathf.Lerp(Mathf.Clamp01(Tune.SeaSoft) * x * x * (3f - 2f * x), 1f, Rain) : 0f;
            }
        }

        /// <summary>How long ago it was thrown, of the time water thrown as high as the splash stands takes to its top.</summary>
        float Ripe { get { return Age / Mathf.Sqrt(2f * High / Mathf.Max(g, 0.1f)); } }

        /// <summary>(2026-12-29) How far it is no veil any more but rain: its large drops long down, the small ones spread wide.</summary>
        public float Rain { get { float x = Mathf.Clamp01((Ripe - Tune.SeaSoftFull) / 1.2f); return x * x * (3f - 2f * x); } }

        /// <summary>Which way is up as <paramref name="cam"/> sees it.</summary>
        public Vector2 UpSeen(Camera cam)
        {
            if (At == null) return Vector2.up;
            var v = new Vector2(Vector3.Dot(At.DirToWin(cam.transform.right), up), Vector3.Dot(At.DirToWin(cam.transform.up), up));
            return v.sqrMagnitude > 0.01f ? v.normalized : Vector2.up;
        }

        /// <summary>(p254) Whether flakes are drawn this game at all (the parcels left out of the march's picture).</summary>
        public static bool FlakesOn { get { return Tune.SeaFlakes > 0.5f && !FlakesBroken && SmokeFlight.Kernels != null && SmokeFlight.Kernels.Has("seaflakes"); } }

        /// <summary>
        /// (p226, Tune.EarthDots) An explosive's earth drawn as its clods and the powder they still carry (earthdots.hlsl), as
        /// <paramref name="cam"/> sees them: into <paramref name="front"/> those nearer it than the crater, into
        /// <paramref name="back"/> the rest, each its light times its optical depth and its optical depth, added up
        /// (Flight.DrawEarthDots lays them with the smoke's picture: underlay.comp, the pictures are the smoke's size).
        /// </summary>
        /// (p230b) <paramref name="occ"/>: x 1 the dots hide those behind them, y 0 the bins' pass (into front, the bins) and 1
        /// the light's (reading <paramref name="bins"/>), z the crater's depth along the camera's forward, w a bin's depth.
        public void DrawDots(Camera cam, RenderTexture front, RenderTexture back, Texture depth, Vector4 dpar, Vector4 occ, Texture bins)
        {
            if (!Dots || At == null || At.Light == null) return;
            var t = cam.transform;
            var L = At.Light;
            Texture dtex = depth != null ? depth : Texture2D.whiteTexture;
            Vector3 cp = Here(t.position), cr = At.DirToWin(t.right), cf = At.DirToWin(t.forward);
            float alb = Earth ? (float)L.Albedo[3] : (float)L.Albedo[2];    // (p230: the sea's drops the air's water's albedo)
            dots.Flat("uP", P[cur]).Flat("uV", V[cur]).Flat("uS", S[cur]).Flat("uDepth", dtex)
                .V("uPartDim", new Vector4(PerRow, Rows, 0f, seed))
                .V("uEarthA", earthA).V("uEarthB", earthB).V("uEarthC", earthC).V("uEarthD", new Vector4(earthD.x, Age, 0f, 0f))
                .V("uFrom", from)
                .V("uCamPos", new Vector4(cp.x, cp.y, cp.z, Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad)))
                .V("uCamR", new Vector4(cr.x, cr.y, cr.z, (float)front.width / Mathf.Max(front.height, 1)))
                .V("uCamU", At.DirToWin(t.up))
                .V("uCamF", new Vector4(cf.x, cf.y, cf.z, cam.nearClipPlane))
                .V("uDots", new Vector4(Mathf.Max(Earth ? Tune.EarthDotsSpread : Tune.SeaDotsSpread, 0f), Mathf.Max(Tune.EarthDotsPowderFaces, 0f), Mathf.Max(Tune.EarthDotsLeast, 0.1f), Mathf.Max(Tune.EarthDotsShutter, 0f)))
                .V("uDotsK", new Vector4(Mathf.Max(Earth ? Tune.EarthPartsOptic : Tune.SeaPartsOptic, 0f), rhoP, front.height, front.width))
                // (p230: the sea's drops all scatterers, white, of the air's water's albedo: uDotsL.w 1)
                .V("uDotsL", new Vector4(Tune.EarthDotsLump, Mathf.Clamp01(Earth ? Tune.EarthDotsClodAlbedo : Tune.SeaDotsWhite), alb, Earth ? 0f : 1f))
                // (p230b: the sea's parcels drawn out along their way, a thick one's light scattered over and over in it; the
                // dots hiding each other, by the bins of depth; p237: an explosive's earth's drawn out along their way by their age)
                .V("uDotsS", new Vector4(Earth ? 0f : Mathf.Max(Tune.SeaDotsStretch, 0f), !Earth && Tune.SeaDotsWhite > 0f ? 1f : 0f, 1f - L.GEff,
                                         Earth ? Mathf.Max(Tune.EarthDotsStretch, 0f) : 0f))
                .V("uDotsO", occ).Flat("uBins", bins != null ? bins : Texture2D.blackTexture)
                // (p226b) lit as the smoke round it: the window's sun depth, the smoke's phase function and its split
                .Tex("uLv", L.Lv)
                .V("uLightLo", new Vector4(Low(At).x, Low(At).y, Low(At).z, L.Lv != null ? 1f : 0f)).V("uLightBox", At.Size)
                .V("uPhase", new Vector4(L.G1, L.G2, L.GMix, 0f)).V("uPhaseB", new Vector4(1f - L.FDelta, L.GStar, 0f, 0f))
                // (p226c) and the scattered light's solve, which counts them: its light at the smoke's faces (Lighting.PS); a unit
                // of the dust's optical depth sends albedo (1 - g) of phi / 4 pi where thin, 1 / (1 - g albedo) times that where
                // thick, and its sun's broad lobe 1 / (1 - f albedo) times more where thick, as view.comp's dust does
                .Tex("uPS", L.PS)
                .V("uDif", new Vector4(alb * (1f - L.GEff), 1f / Mathf.Max(1f - L.GEff * alb, 1e-3f),
                                       1f / Mathf.Max(1f - L.FDelta * alb, 1e-3f), L.PS != null ? 1f : 0f))
                .V("uSunDir", L.SunDir).V("uSunE", L.SunE).V("uSkyZen", L.SkyZen).V("uSkyHor", L.SkyHor).V("uGroundAlb", L.Ground).V("uTint", Earth ? (Vector4)L.DustTint : Vector4.one)
                .V("uUp", up)
                .V("uDepthPar", depth != null ? dpar : Vector4.zero).V("uDepthSize", new Vector4(dtex.width, dtex.height, 0f, 0f))
                .RunTris(6 * PerRow * Rows, front, back);
        }

        /// <summary>
        /// (p254, Tune.SeaFlakes) The part of the smoke's picture (<paramref name="w"/> by <paramref name="h"/> pixels, its rows from
        /// the bottom up) its flakes may fall in, x0 to x1 and y0 to y1, and how near and far they may lie along the camera's forward,
        /// m: a box over the blast as far round and as high as its water has flown by now, half the wind's drift on since the blast
        /// and as much wider. In the cube root of the charge's kilograms (w3) and the time since the blast over it (tau, s): its
        /// water out to 3 at tau 0.04, 6.5 at 0.2, 11 at 0.43 and 20.5 at 0.86, up to 4.6, 22, 36 and 41 (session 555's parcels, 100
        /// and 1,000 kg alike so measured): the box 4 + 24 tau round, Tune.SeaFlakesWide at most, and 8 + 90 tau high,
        /// Tune.SeaFlakesHigh at most. False where none of it lies before the camera.
        /// </summary>
        public bool FlakeBox(Camera cam, int w, int h, out float x0, out float y0, out float x1, out float y1, out float zn, out float zf)
        {
            x0 = y0 = x1 = y1 = zn = zf = 0f;
            if (!Flakes || At == null) return false;
            var t = cam.transform;
            Vector3 cp = Here(t.position), cr = At.DirToWin(t.right), cu = At.DirToWin(t.up), cf = At.DirToWin(t.forward);
            float w3 = Mathf.Pow(Mathf.Max(W, 1e-3f), 1f / 3f);
            Vector3 wind = wins.Count > 0 ? wins[wins.Count - 1].Sim.WindAmb : Vector3.zero;
            wind -= Vector3.Dot(wind, up) * up;
            float tau = Age / w3;
            float R = Mathf.Min(Mathf.Max(Tune.SeaFlakesWide, 1f), 4f + 24f * tau) * w3 + 0.5f * wind.magnitude * Age;
            float top = Mathf.Min(Mathf.Max(Tune.SeaFlakesHigh, 1f), 8f + 90f * tau) * w3;
            Vector3 c0 = from + 0.5f * Age * wind;
            Vector3 e1 = Vector3.Cross(up, Mathf.Abs(up.x) < 0.9f ? Vector3.right : Vector3.forward).normalized, e2 = Vector3.Cross(up, e1);
            float tanH = Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad), asp = (float)w / Mathf.Max(h, 1);
            bool round = false;
            float lx = 1e9f, ly = 1e9f, hx = -1e9f, hy = -1e9f, zmin = 1e9f, zmax = -1e9f, near = Mathf.Max(cam.nearClipPlane, 0.05f);
            for (int k = 0; k < 8; k++)
            {
                Vector3 X = c0 + ((k & 1) == 0 ? -R : R) * e1 + ((k & 2) == 0 ? -R : R) * e2 + ((k & 4) == 0 ? -2f : top) * up;
                Vector3 dw = X - cp;
                float z = Vector3.Dot(dw, cf);
                zmin = Mathf.Min(zmin, z); zmax = Mathf.Max(zmax, z);
                if (z < near) { round = true; continue; }
                float xn = Vector3.Dot(dw, cr) / (tanH * asp * z), yn = Vector3.Dot(dw, cu) / (tanH * z);
                lx = Mathf.Min(lx, xn); hx = Mathf.Max(hx, xn); ly = Mathf.Min(ly, yn); hy = Mathf.Max(hy, yn);
            }
            if (zmax < near) return false;
            if (round) { lx = ly = -1f; hx = hy = 1f; }          // (the camera in the box or beside it: the whole picture)
            x0 = Mathf.Clamp(Mathf.Floor((lx + 1f) * 0.5f * w) - 2f, 0f, w); x1 = Mathf.Clamp(Mathf.Ceil((hx + 1f) * 0.5f * w) + 2f, 0f, w);
            y0 = Mathf.Clamp(Mathf.Floor((ly + 1f) * 0.5f * h) - 2f, 0f, h); y1 = Mathf.Clamp(Mathf.Ceil((hy + 1f) * 0.5f * h) + 2f, 0f, h);
            zn = Mathf.Max(near, zmin - 5f); zf = Mathf.Max(zmax + 5f, zn + 1f);
            return x1 > x0 && y1 > y0;
        }

        /// <summary>
        /// (p254, Tune.SeaFlakes) A blast at sea's water drawn as its flakes (seaflakes.hlsl), as <paramref name="cam"/> sees it, into
        /// <paramref name="col"/> (their light, and 1 where one is) and <paramref name="zt"/> (their depth along the camera's forward,
        /// and 1 / the shade the march lays on them), whose depth buffer keeps the nearest: the part <paramref name="rect"/> (x, y its
        /// low corner, z, w its size, pixels) of a smoke's picture <paramref name="pic"/>.x by .y pixels, pic.z samples a pixel
        /// across, pic.w 1 where Unity's depth runs reversed; that buffer's span <paramref name="zn"/> to <paramref name="zf"/> m.
        /// </summary>
        public void DrawFlakes(Camera cam, RenderTexture col, RenderTexture zt, Texture depth, Vector4 dpar, Vector4 rect, Vector4 pic, float zn, float zf)
        {
            if (!Flakes || At == null || At.Light == null) return;
            var t = cam.transform;
            var L = At.Light;
            Texture dtex = depth != null ? depth : Texture2D.whiteTexture;
            Vector3 cp = Here(t.position), cr = At.DirToWin(t.right), cf = At.DirToWin(t.forward);
            float per = Mathf.Clamp(Mathf.Round(Tune.SeaFlakesPer), 1f, 64f);
            // each parcel's light, once for all its flakes: the open sky's and the sea's all round where no solve is given
            Vector3 sunW = L.SunDir, upW = up;
            float sea = Mathf.Max(Vector3.Dot(sunW, upW), 0f) * Tune.SeaFlakesSeaAlbedo / Mathf.PI;
            Vector3 round = 0.5f * (0.5f * (L.SkyZen + L.SkyHor) + sea * L.SunE);
            // (session 615: from every box of its nest it has drops laid in, the finest first; the one it was laid by may be gone by now)
            flakeLight.Flat("uP", P[cur]).Flat("uV", V[cur]).V("uSunDir", L.SunDir);
            int n = 0;
            for (int i = 0; i < 3; i++)
            {
                var x = Of(i);
                if (x == null || x.Light == null || x.Light.Lv == null || x.Sim.SprayD0 == null || !laid.Contains(x)) continue;
                Vector3 o = Low(x), z = x.Size;
                flakeLight.Tex(LvN[n], x.Light.Lv).Tex(PsN[n], x.Light.PS != null ? x.Light.PS : none).Tex(SdN[n], x.Sim.SprayD0).V(LoN[n], new Vector4(o.x, o.y, o.z, 1f)).V(BoxN[n], new Vector4(z.x, z.y, z.z, x.Sim.H));
                n++;
            }
            for (; n < 3; n++) flakeLight.Tex(LvN[n], none).Tex(PsN[n], none).Tex(SdN[n], none).V(LoN[n], Vector4.zero).V(BoxN[n], Vector4.one);
            flakeLight
                .V("uRound", new Vector4(round.x, round.y, round.z, L.PS != null ? 1f : 0f)).V("uCamAt", cp).I3("uRes", PerRow, Rows, 0)
                .RunFlat(flakeL0, flakeL1);
            flakes.Flat("uP", P[cur]).Flat("uV", V[cur]).Flat("uDepth", dtex).Flat("uL0", flakeL0).Flat("uL1", flakeL1)
                .V("uPartDim", new Vector4(PerRow, Rows, 0f, seed))
                .V("uCamPos", new Vector4(cp.x, cp.y, cp.z, Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad)))
                .V("uCamR", new Vector4(cr.x, cr.y, cr.z, pic.x / Mathf.Max(pic.y, 1f)))
                .V("uCamU", At.DirToWin(t.up))
                .V("uCamF", new Vector4(cf.x, cf.y, cf.z, cam.nearClipPlane))
                .V("uRect", rect).V("uPic", pic)
                .V("uFlk", new Vector4(per, Mathf.Max(Tune.SeaFlakesSpread, 0f), Mathf.Max(Tune.SeaFlakesLeast, 0.1f), Mathf.Max(Tune.SeaFlakesAlong, 0f)))
                .V("uFlkB", new Vector4(Mathf.Max(Tune.SeaFlakesFaces, 0f), RhoW, (float)L.Albedo[2], 0f))
                .V("uFlkC", new Vector4(zn, zf, seaH, Mathf.Max(Tune.SeaFlakesThick, 0f)))
                .V("uFlkD", new Vector4(1f - L.GEff, Mathf.Max(Tune.SeaFlakesDrawn, 0f), Mathf.Max(Tune.SeaFlakesMost, 0.05f), L.PS != null ? 1f : 0f))
                .V("uFlkS", new Vector4(Mathf.Max(Tune.SeaStrand, 0f) * Age, g * Age, Mathf.Max(Tune.SeaStrandMost, 0f), Mathf.Max(Tune.SeaStrandThin, 0f)))
                .V("uFlkN", new Vector4(Mathf.Max(Tune.SeaFray, 0f) * Age, Tune.SeaVeil, Veil, 0f))
                .V("uFlkM", new Vector4(Mathf.Clamp01(Tune.SeaTuft), Mathf.Max(Tune.SeaTuftGrain, 1f), Mathf.Max(Tune.SeaTuftShare, 0.02f), Mathf.Max(Tune.SeaTuftLong, 1f)))
                .V("uPhase", new Vector4(L.G1, L.G2, L.GMix, 0f)).V("uPhaseB", new Vector4(1f - L.FDelta, L.GStar, 0f, 0f))
                .V("uSunDir", L.SunDir).V("uSunE", L.SunE).V("uUp", up)
                .V("uDepthPar", depth != null ? dpar : Vector4.zero).V("uDepthSize", new Vector4(dtex.width, dtex.height, 0f, 0f))
                .RunTris(6 * (int)per * PerRow * Rows, col, zt);
        }

        void FlyStep(float h, float dt)
        {
            Age += h;
            var k = fly.Flat("uP", P[cur]).Flat("uV", V[cur]).Flat("uS", S[cur]);
            for (int i = 0; i < 3; i++)
            {
                var x = Of(i);
                if (x != null && x.Sim.SprayD0 != null)
                {
                    var sim = x.Sim;
                    k.Tex(WN[i], sim.Vel).Tex(KN[i], sim.SprayD0).Tex(MN[i], sim.SprayD1)
                     .V(AtN[i], new Vector4(Low(x).x, Low(x).y, Low(x).z, sim.H))
                     .V(NN[i], new Vector4(sim.Nx, sim.Ny, sim.Nz, sim.RhoAmb * sim.H * sim.H * sim.H));
                }
                else k.Tex(WN[i], none).Tex(KN[i], none).Tex(MN[i], none).V(AtN[i], Vector4.zero).V(NN[i], Vector4.one);
            }
            Vector3 wind = wins.Count > 0 ? wins[wins.Count - 1].Sim.WindAmb : Vector3.zero;
            k.V("uPartDim", new Vector4(PerRow, Rows, fresh ? 1f : 0f, seed))
             .V("uPartT", new Vector4(Age, h, seaH, g))
             .V("uPartUp", new Vector4(up.x, up.y, up.z, rhoA))
             .V("uPartFrom", new Vector4(from.x, from.y, from.z, DepthThrow))
             .V("uPartSpall", spall).V("uPartVent", vent).V("uPartPlume", plume).V("uPartJets", jets).V("uPartBubble", bubble).V("uPartShield", shield)
             .V("uPartDrop", drop).V("uPartBreak", brk).V("uPartSplash", splash).V("uPartMass", mass).V("uPartSkirt", skirt).V("uPartFine", fine)
             .V("uEarthA", earthA).V("uEarthB", earthB).V("uEarthC", earthC).V("uEarthD", earthD)
             .V("uPartWind", new Vector4(wind.x, wind.y, wind.z, Tune.SeaPartsFeel > 0.5f && Tune.SeaPartsCouple > 0.5f ? dt : 0f))
             // (p235) what each parcel churns of the sea where it comes down, for its foam field
             .V("uPartFoam", Foam != null && !Foam.Done && !Earth ? new Vector4(1f / (Mathf.Max(Tune.SeaFoamHit, 0.1f) * Mathf.Max(Tune.SeaFoamHit, 0.1f)), Mathf.Max(Tune.SeaFoamHitMost, 0f),
                                                                                       Tune.SeaFoamSpallLeast * Tune.SeaFoamSpallLeast, 0f) : Vector4.zero)    // (p235b: z the least speed that churns any, squared)
             // (p242) the eddies smaller than the windows' cells, that part the drops of one jet
             .V("uPartTurb", new Vector4(Earth ? 0f : Mathf.Max(Tune.SeaPartsTurb, 0f), Mathf.Max(Tune.SeaPartsTurbLife, 1e-3f), Mathf.Max(Tune.SeaPartsTurbLeast, 1e-3f),
                 Tune.SeaPartsSmoothPull > 0.5f ? 1f : 0f));
            int nx = 1 - cur;
            k.RunFlat(P[nx], V[nx], S[nx]);
            cur = nx; fresh = false; shedOver += h;
        }

        static Texture2D readTex;
        static float[] Read(RenderTexture rt)
        {
            if (readTex == null || readTex.width != rt.width || readTex.height != rt.height)
            {
                if (readTex != null) UnityEngine.Object.Destroy(readTex);
                readTex = new Texture2D(rt.width, rt.height, TextureFormat.RGBAFloat, false, true);
            }
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            readTex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
            RenderTexture.active = old;
            return readTex.GetRawTextureData<float>().ToArray();
        }

        /// <summary>
        /// For the log (Tune.SeaPartsCheck, slow: read back): how many parcels are flying and gone, their water aloft, how high and
        /// how wide they are, their drops' size and speeds; and in each window, the water its air cells were given against the
        /// water of the parcels inside it and where its middle is against theirs (the splat's own check: a volume laid upside
        /// down or not added up would show here).
        /// </summary>
        void Check()
        {
            float[] p = Read(P[cur]), v = Read(V[cur]), sv = Read(S[cur]);
            int n = PerRow * Rows, flying = 0, gone = 0, again = 0;
            double upAgain = 0;
            double water = 0, hi = 0, wSum = 0, dSum = 0, upMost = 0, downMost = 0;
            var hs = new List<float>(n);
            Vector3d mid = Vector3d.zero;
            float wide = 0f;
            for (int i = 0; i < n; i++)
            {
                float d = p[4 * i + 3];
                if (d < 0f) { gone++; continue; }
                if (d == 0f) continue;
                flying++;
                var x = new Vector3(p[4 * i], p[4 * i + 1], p[4 * i + 2]);
                float m = Mathf.Abs(v[4 * i + 3]), over = Vector3.Dot(x, up) - seaH;
                if (v[4 * i + 3] < 0f) { again++; upAgain += m; }
                Vector3 vel = new Vector3(v[4 * i], v[4 * i + 1], v[4 * i + 2]);
                float vu = Vector3.Dot(vel, up);
                water += m; wSum += m * over; dSum += m * d; mid += (Vector3d)(m * x);
                if (over > hi) hi = over;
                if (vu > upMost) upMost = vu;
                if (vu < downMost) downMost = vu;
                Vector3 off = x - from;
                off -= Vector3.Dot(off, up) * up;
                if (off.magnitude > wide) wide = off.magnitude;
                hs.Add(over);
            }
            hs.Sort();
            float h50 = hs.Count > 0 ? hs[hs.Count / 2] : 0f, h90 = hs.Count > 0 ? hs[(int)(0.9f * (hs.Count - 1))] : 0f;
            var line = new System.Text.StringBuilder();
            line.Append((Earth ? "[SmokeLab] an explosive's earth at " : "[SmokeLab] a blast at sea's drops at ") + Age.ToString("F2") + " s: " + flying + " flying (" + again + " splashed up again, " + (upAgain / 1000.0).ToString("F1") + " t), " + gone + " gone of " + n + "; "
                        + (water / 1000.0).ToString("F1") + " t aloft, its middle " + (water > 0 ? wSum / water : 0).ToString("F1") + " m up, half under "
                        + h50.ToString("F1") + " m, 90% under " + h90.ToString("F1") + " m, the highest " + hi.ToString("F1") + " m, the widest " + wide.ToString("F0")
                        + " m out; its drops " + (water > 0 ? 1000.0 * dSum / water : 0).ToString("F2") + " mm by their water; up at " + upMost.ToString("F1") + " m/s at most, down at "
                        + (-downMost).ToString("F1"));
            Vector3 pm = water > 0 ? (Vector3)(mid / water) : Vector3.zero;
            foreach (var w in wins)
            {
                var sim = w.Sim;
                if (sim.SprayD0 == null || sim.SprayD1 == null) continue;
                float dtw;
                if (!laidFor.TryGetValue(w, out dtw)) dtw = 0f;
                // (each read back into the one buffer: copied)
                float[] d0 = FluidSim.ReadAtlas(sim.SprayD0).ToArray(), d1 = FluidSim.ReadAtlas(sim.SprayD1).ToArray(), ua = FluidSim.ReadAtlas(sim.Vel).ToArray();
                int tl = sim.SprayD0.Tiles, wd = sim.SprayD0.Width, vtl = sim.Vel.Tiles, vwd = sim.Vel.Width;
                Func<int, int, int, int> at = (x, y, z) => 4 * (((z / tl) * sim.Ny + y) * wd + (z % tl) * sim.Nx + x);
                Func<int, int, int, int> vat = (x, y, z) => 4 * (((z / vtl) * sim.Ny + y) * vwd + (z % vtl) * sim.Nx + x);
                double dm = 0, mist = 0, kd = 0, kud = 0;
                Vector3d dc = Vector3d.zero, sd = Vector3d.zero;
                for (int z = 0; z < sim.Nz; z++)
                    for (int y = 0; y < sim.Ny; y++)
                        for (int x = 0; x < sim.Nx; x++)
                        {
                            int iv = at(x, y, z);
                            float m = d0[iv + 3], K = d0[iv + 2];
                            if (m > 0f)
                            {
                                dm += m; mist += d0[iv + 1];
                                dc += (Vector3d)(m * (Low(w) + new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * sim.H));
                            }
                            if (K > 0f)
                            {
                                kd += K; sd += new Vector3d(d1[iv], d1[iv + 1], d1[iv + 2]);
                                // (the air at the cell's middle: each way the mean of its low face and the next)
                                int a0 = vat(x, y, z), ax = vat(Mathf.Min(x + 1, sim.Nx - 1), y, z), ay = vat(x, Mathf.Min(y + 1, sim.Ny - 1), z), az = vat(x, y, Mathf.Min(z + 1, sim.Nz - 1));
                                var u = new Vector3(0.5f * (ua[a0] + ua[ax]), 0.5f * (ua[a0 + 1] + ua[ay + 1]), 0.5f * (ua[a0 + 2] + ua[az + 2]));
                                kud += K * Vector3.Dot(u, up);
                            }
                        }
                // (the parcels inside the window: their water and its middle, their pull and push as the splat lays them)
                double inside = 0, kp = 0;
                Vector3d ic = Vector3d.zero, sp = Vector3d.zero;
                Vector3 lo = Low(w), top = lo + new Vector3(sim.Nx, sim.Ny, sim.Nz) * sim.H, gdt = -g * dtw * up;
                for (int i = 0; i < n; i++)
                {
                    if (!(p[4 * i + 3] > 0f)) continue;
                    var x = new Vector3(p[4 * i], p[4 * i + 1], p[4 * i + 2]);
                    if (x.x < lo.x || x.y < lo.y || x.z < lo.z || x.x > top.x || x.y > top.y || x.z > top.z) continue;
                    float m = Mathf.Abs(v[4 * i + 3]);
                    inside += m; ic += (Vector3d)(m * x);
                    double K = m / (Mathf.Max(sv[4 * i + 2], 1e-4f) + dtw);
                    kp += K; sp += K * (Vector3d)(new Vector3(v[4 * i], v[4 * i + 1], v[4 * i + 2]) + gdt);
                }
                Vector3 dcm = dm > 0 ? (Vector3)(dc / dm) : Vector3.zero, icm = inside > 0 ? (Vector3)(ic / inside) : Vector3.zero;
                double upD = Vector3d.Dot(sd, (Vector3d)up), upP = Vector3d.Dot(sp, (Vector3d)up);
                line.Append("; the " + sim.H.ToString("0.#") + " m window #" + w.Serial + " holds " + (dm / 1000.0).ToString("F1") + " t of the "
                            + (inside / 1000.0).ToString("F1") + " t inside it, its middle " + (dcm - icm).magnitude.ToString("F1") + " m off theirs (up "
                            + Vector3.Dot(dcm - icm, up).ToString("F1") + "), mist " + mist.ToString("F1") + " kg/s; pull laid " + (kd / 1000.0).ToString("F1")
                            + " t/s of their " + (kp / 1000.0).ToString("F1") + ", push up " + (upD / 1000.0).ToString("F0") + " kN of their " + (upP / 1000.0).ToString("F0")
                            + "; by their pull, the drops go up at " + (kd > 0 ? upD / kd : 0).ToString("F1") + " m/s and their air at " + (kd > 0 ? kud / kd : 0).ToString("F1")
                            + " (laid for " + (1000f * dtw).ToString("F0") + " ms)");
            }
            Debug.Log(line.ToString());
        }

        /// <summary>
        /// For a test (Flight.DumpFields): every parcel written out, little-endian: "SPTS", version 1, the parcels, then floats:
        /// its age (s), the sea's height along up, up (xyz), the sea's surface over the charge (xyz), the charge (kg TNT), its
        /// depth (m); then each parcel's P (xyz frame m, w its drops' diameter, m: 0 not thrown, under 0 gone) and V (xyz m/s,
        /// w its water, kg). ksp/build/parts_plot.py draws them.
        /// </summary>
        public void Dump(string path)
        {
            float[] p = Read(P[cur]), v = Read(V[cur]);
            int n = PerRow * Rows;
            using (var f = new System.IO.BinaryWriter(System.IO.File.Create(path)))
            {
                f.Write(new[] { (byte)'S', (byte)'P', (byte)'T', (byte)'S' });
                f.Write(1); f.Write(n);
                f.Write(Age); f.Write(seaH); f.Write(up.x); f.Write(up.y); f.Write(up.z); f.Write(from.x); f.Write(from.y); f.Write(from.z);
                f.Write(W); f.Write(Depth);
                for (int i = 0; i < n; i++)
                {
                    for (int c = 0; c < 4; c++) f.Write(p[4 * i + c]);
                    for (int c = 0; c < 4; c++) f.Write(v[4 * i + c]);
                }
            }
        }

        /// <summary>Its volumes and kernels given back; the windows' drops taken away.</summary>
        public void Release()
        {
            Done = true;
            for (int i = 0; i < 2; i++)
                foreach (var rt in new[] { P[i], V[i], S[i] })
                    if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); }
            foreach (var rt in new[] { flakeL0, flakeL1 })                  // (p254)
                if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); }
            flakeL0 = flakeL1 = null;
            // (p225b: a window's volumes given back by the last blast laid there to go)
            foreach (var w in laid)
                if (w != null && w.Sim != null && --w.Sim.SprayUsers <= 0)
                {
                    var sim = w.Sim;
                    sim.SprayUsers = 0; sim.SprayOn = false; sim.SprayEarth = false;
                    if (sim.SprayD0 != null) { sim.SprayD0.Release(); sim.SprayD0 = null; }
                    if (sim.SprayD1 != null) { sim.SprayD1.Release(); sim.SprayD1 = null; }
                    if (sim.SprayRaw0 != null) { sim.SprayRaw0.Release(); sim.SprayRaw0 = null; }
                    if (sim.SprayRaw1 != null) { sim.SprayRaw1.Release(); sim.SprayRaw1 = null; }
                }
            laid.Clear();
            if (none != null) { none.Release(); none = null; }
            if (SmokeFlight.Kernels != null) SmokeFlight.Kernels.Give(mine);
        }
    }
}
