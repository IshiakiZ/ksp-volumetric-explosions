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
        readonly Window frame;                                   // a window of the frame the parcels fly in: they keep its metres
        readonly RenderTexture[] P = new RenderTexture[2], V = new RenderTexture[2], S = new RenderTexture[2];
        int cur;
        Kernel fly, splat, smooth;
        readonly List<Kernel> mine = new List<Kernel>();
        readonly Dictionary<Window, Atlas[]> raw = new Dictionary<Window, Atlas[]>();
        readonly List<Window> wins = new List<Window>(), gone = new List<Window>();
        readonly HashSet<Window> laid = new HashSet<Window>();           // every window it has laid its drops in (Release)
        Atlas none;                                              // (bound where there is no window: never read)
        /// <summary>s since the blast, as the parcels have flown it.</summary>
        public float Age;
        float shedOver;                                          // s flown since the parcels' mist was last started again
        bool fresh = true;
        float sinceFly;                                          // s of frames since they last flew
        Window finest;                                           // the finest window of their frame: they fly with its steps
        readonly Dictionary<Window, float> laidFor = new Dictionary<Window, float>();   // each window's step they were last laid for, s
        public bool Done;
        /// <summary>Its throw, for the log.</summary>
        public string Said;
        Vector3 from, up;
        float seaH, g, rhoA, seed;
        static int thrown;                      // (p174c) blasts at sea thrown this game
        Vector4 spall, vent, plume, jets, drop, brk, splash, mass, bubble, shield;
        public float W, Depth, DepthThrow, Bubble, Period, VentSpeed, VentWide, VentAt, VentFor, SpallReach, SpallTop, VentWater, SpallWater, VentShare;
        public float Sheet;                     // (p173e) how thick the vent's sheets are thrown, m
        int checkNext;
        static readonly float[] CheckAt = { 0.25f, 0.5f, 1f, 2f, 3f, 4f, 6f, 8f, 12f, 16f, 24f, 32f, 1e9f };
        static readonly string[] WN = { "uW0", "uW1", "uW2" }, KN = { "uK0", "uK1", "uK2" }, MN = { "uM0", "uM1", "uM2" },
                                 AtN = { "uW0At", "uW1At", "uW2At" }, NN = { "uW0N", "uW1N", "uW2N" };

        SprayParts(Spout s, Window home, int rows)
        {
            Spout = s; frame = home; Rows = rows;
            for (int i = 0; i < 2; i++) { P[i] = Flat(); V[i] = Flat(); S[i] = Flat(); }
            var ks = SmokeFlight.Kernels;
            fly = ks.Get("sprayparts"); mine.Add(fly);
            splat = ks.Get("spraysplat"); mine.Add(splat);
            smooth = ks.Get("spraysmooth"); mine.Add(smooth);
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
                p = new SprayParts(s, home, Mathf.Clamp(Mathf.RoundToInt(Tune.SeaPartsRows), 1, 1024));
                if (p.Throw()) return p;
                p.Release();
                Debug.Log("[SmokeLab] a blast at sea's drops: nothing thrown (" + s.Tnt.ToString("F0") + " kg TNT " + s.Depth.ToString("F1") + " m down, p173)");
            }
            catch (Exception e) { Debug.LogError("[SmokeLab] a blast at sea's drops: " + e); if (p != null) p.Release(); }
            return null;
        }

        /// <summary>
        /// The throw's figures from the charge (Spout.Tnt, kg of TNT) and its depth (Spout.Depth), the sea's gravity and the air:
        /// the shock's spall (Cole's peak pressure and decay time) and, where the charge lies less deep than its gas bubble grows,
        /// the bubble's vent (its most radius and period by the usual figures, its wall's speed when it reaches the surface by
        /// Rayleigh's, doubled at the free surface). False where it throws nothing.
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
            float least = Mathf.Max(Tune.SeaPartsSpallLeast, 0.1f), dT = DepthThrow;
            Func<float, float> vUp = h =>
            {
                float R = Mathf.Sqrt(h * h + dT * dT), Pk = Mathf.Min(52.4e6f * Mathf.Pow(W3 / R, 1.13f), 2e8f);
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
                float th = 92.5e-6f * W3 * Mathf.Pow(W3 / R, -0.22f);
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
            // (p174c, 2026-12-07) Each blast its own jets: the chance starts from where it went off, when, and how many blasts at
            // sea this game has thrown, so that two at the same place (a test's flights, a second torpedo on the same spot) still
            // differ, as no two real ones are alike; Settings.TestSeed above nought pins it for setting one look against another.
            float ts = global::VolumetricExplosions.Settings.TestSeed;
            thrown++;
            seed = ts > 0f ? (ts * 7919f) % 613f
                 : (float)(Math.Abs(Spout.Lat * 7919.0 + Spout.Lon * 104729.0 + Planetarium.GetUniversalTime() * 7.31 + thrown * 97.0) % 613.0);
            spall = new Vector4(W3, SpallReach, keep, least);
            vent = new Vector4(VentSpeed, VentWide, VentAt, VentFor);
            bubble = new Vector4(Bubble, 2f / 3f * Ph / RhoW, Mathf.Max(Tune.SeaPartsVentSpeed, 0f), Mathf.Max(Tune.SeaPartsLean, 0f));
            plume = new Vector4(Mathf.Max(Tune.SeaPartsCos, 0f), Mathf.Max(Tune.SeaPartsScatter, 0f), Mathf.Clamp01(Tune.SeaPartsLate), Mathf.Clamp01(Tune.SeaPartsGaps));
            jets = new Vector4(Mathf.Max(Tune.SeaPartsJetFreq, 0.5f), Mathf.Clamp01(Tune.SeaPartsJetLeast), Mathf.Clamp(Tune.SeaPartsJetWide, 0.2f, 1.5f), VentShare);
            // (p173e: the vent's sheets as thick as a share of the water over the bubble, Tune.SeaPartsSheet)
            Sheet = Mathf.Max(Tune.SeaPartsSheet > 0f ? Tune.SeaPartsSheet * DepthThrow : Tune.SeaPartsVentDrop, 1e-5f);
            drop = new Vector4(Mathf.Max(Tune.SeaPartsSpallDrop, 1e-5f), Sheet, Mathf.Max(Tune.SeaPartsDropSpread, 0f), Mathf.Max(Tune.SeaPartsDropMost, 1e-4f));
            shield = new Vector4(Tune.SeaPartsShield > 0.5f ? 1f : 0f, Mathf.Clamp(Mathf.Round(Tune.SeaPartsShieldSteps), 1f, 16f), Tune.SeaPartsBirth > 0.5f ? 1f : 0f, 0f);
            brk = new Vector4(Mathf.Max(Tune.SeaPartsWeber, 1f), Mathf.Max(Tune.SeaPartsBreakTime, 0.1f), Mathf.Clamp01(Tune.SeaPartsShed), Mathf.Max(Tune.SeaPartsMist, 1e-7f));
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
                if (x != null && x.Sim != null && x.Retire < 0f && x.Body == Spout.Body && x.SameFrame(frame)) wins.Add(x);
            wins.Sort((a, b) => a.Sim.H.CompareTo(b.Sim.H));
            gone.Clear();
            foreach (var kv in raw) if (!wins.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var x in gone) { foreach (var a in raw[x]) a.Release(); raw.Remove(x); laidFor.Remove(x); }
            finest = wins.Count > 0 ? wins[0] : null;
            foreach (var w in wins) if (laid.Contains(w) && w.Sim.SprayD0 != null) w.Sim.SprayOn = true;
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
            if (Age > Mathf.Max(Tune.SeaPartsLife, 1f)) Done = true;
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
            float h = dt / n;
            for (int i = 0; i < n; i++) FlyStep(h, dt);
            sinceFly = 0f;
        }

        /// <summary>The parcels laid in <paramref name="w"/>'s air cells for its step of <paramref name="dt"/> s.</summary>
        void Lay(Window w, float dt)
        {
            var sim = w.Sim;
            if (sim.SprayD0 == null || sim.SprayD0.Tex == null)
            {
                sim.SprayD0 = new Atlas(sim.Nx, sim.Ny, sim.Nz, RenderTextureFormat.ARGBFloat, FilterMode.Bilinear);
                sim.SprayD1 = new Atlas(sim.Nx, sim.Ny, sim.Nz, RenderTextureFormat.ARGBFloat, FilterMode.Bilinear);
            }
            bool smoothOn = Tune.SeaPartsSmooth > 0.5f;
            Atlas t0 = sim.SprayD0, t1 = sim.SprayD1;
            if (smoothOn)
            {
                Atlas[] r;
                if (!raw.TryGetValue(w, out r) || r[0].Tex == null)
                {
                    r = new[] { new Atlas(sim.Nx, sim.Ny, sim.Nz, RenderTextureFormat.ARGBFloat, FilterMode.Point), new Atlas(sim.Nx, sim.Ny, sim.Nz, RenderTextureFormat.ARGBFloat, FilterMode.Point) };
                    raw[w] = r;
                }
                t0 = r[0]; t1 = r[1];
            }
            t0.Clear(Color.clear); t1.Clear(Color.clear);
            laid.Add(w); laidFor[w] = dt;
            splat.Flat("uP", P[cur]).Flat("uV", V[cur]).Flat("uS", S[cur])
                 .V("uPartDim", new Vector4(PerRow, Rows, 0f, 0f))
                 .V("uSplatAt", new Vector4(sim.Origin.x, sim.Origin.y, sim.Origin.z, sim.H))
                 .V("uSplatN", new Vector4(sim.Nx, sim.Ny, sim.Nz, t0.Tiles))
                 .V("uSplatOut", new Vector4(t0.Width, t0.Height, 0f, 0f))
                 .V("uSplatK", new Vector4(shedOver > 1e-6f ? 1f / shedOver : 0f, RhoW, 2f * Mathf.Max(Tune.SeaPartsOptic, 0f), Tune.SeaPartsCouple > 0.5f ? 1f : 0f))
                 .V("uSplatG", new Vector4(-g * dt * up.x, -g * dt * up.y, -g * dt * up.z, dt))
                 .RunPoints(8 * PerRow * Rows, t0, t1);
            if (smoothOn) smooth.Tex("uD0", t0).Tex("uD1", t1).I3("uSN", sim.Nx, sim.Ny, sim.Nz)
                                .V("uSmooth", new Vector4(Tune.SeaPartsSmoothPull > 0.5f ? 1f : 0f, 0f, 0f, 0f)).Run(sim.SprayD0, sim.SprayD1);
            sim.SprayOn = true;
        }

        /// <summary>A step of <paramref name="h"/> s, against the air as the windows' step of <paramref name="dt"/> s will leave it.</summary>
        void FlyStep(float h, float dt)
        {
            Age += h;
            var k = fly.Flat("uP", P[cur]).Flat("uV", V[cur]).Flat("uS", S[cur]);
            for (int i = 0; i < 3; i++)
            {
                if (i < wins.Count && wins[i].Sim.SprayD0 != null)
                {
                    var sim = wins[i].Sim;
                    k.Tex(WN[i], sim.Vel).Tex(KN[i], sim.SprayD0).Tex(MN[i], sim.SprayD1)
                     .V(AtN[i], new Vector4(sim.Origin.x, sim.Origin.y, sim.Origin.z, sim.H))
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
             .V("uPartDrop", drop).V("uPartBreak", brk).V("uPartSplash", splash).V("uPartMass", mass)
             .V("uPartWind", new Vector4(wind.x, wind.y, wind.z, Tune.SeaPartsFeel > 0.5f && Tune.SeaPartsCouple > 0.5f ? dt : 0f));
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
            int n = PerRow * Rows, flying = 0, gone = 0;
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
                float m = v[4 * i + 3], over = Vector3.Dot(x, up) - seaH;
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
            line.Append("[SmokeLab] a blast at sea's drops at " + Age.ToString("F2") + " s: " + flying + " flying, " + gone + " gone of " + n + "; "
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
                                dc += (Vector3d)(m * (sim.Origin + new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * sim.H));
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
                Vector3 lo = sim.Origin, top = sim.Origin + new Vector3(sim.Nx, sim.Ny, sim.Nz) * sim.H, gdt = -g * dtw * up;
                for (int i = 0; i < n; i++)
                {
                    if (!(p[4 * i + 3] > 0f)) continue;
                    var x = new Vector3(p[4 * i], p[4 * i + 1], p[4 * i + 2]);
                    if (x.x < lo.x || x.y < lo.y || x.z < lo.z || x.x > top.x || x.y > top.y || x.z > top.z) continue;
                    float m = v[4 * i + 3];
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
            foreach (var kv in raw) foreach (var a in kv.Value) a.Release();
            raw.Clear();
            foreach (var w in laid)
                if (w != null && w.Sim != null)
                {
                    w.Sim.SprayOn = false;
                    if (w.Sim.SprayD0 != null) { w.Sim.SprayD0.Release(); w.Sim.SprayD0 = null; }
                    if (w.Sim.SprayD1 != null) { w.Sim.SprayD1.Release(); w.Sim.SprayD1 = null; }
                }
            if (none != null) { none.Release(); none = null; }
            if (SmokeFlight.Kernels != null) SmokeFlight.Kernels.Give(mine);
        }
    }
}
