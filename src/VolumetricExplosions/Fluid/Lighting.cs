using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>The luminous supersonic core of an exhaust (proto/shaders/plume.glsl), in the window's metres.</summary>
    public sealed class Plume
    {
        public Vector3 Pos, Dir = Vector3.down;
        public float R0 = 1f, Length = 30f, T0 = 2300f, T1 = 1500f, Kappa = 1.5f, Spread = 0.06f, Shock, Contrast, Speed = 300f;
        public bool Smoky;                                  // its engine's exhaust is smoke: drawn even while the host draws its own flames (Tune.SmokyCores)
        public bool Elsewhere;                              // (0.14.4) another mod draws its engine's flame (Jet.Elsewhere): drawn only as a smoky core
        public bool Beyond;                                 // (0.14.4) outside this window: its light alone, never drawn
    }

    /// <summary>
    /// (0.14.4) Raymarched clouds laid on the host's picture before the air's smoke, as their maker shares them: their light
    /// with how much shows through them (Pic, in a), how far off along each ray they lie (Dist, r, in Unit metres), and whether
    /// they are read the other way up (hisdim.comp).
    /// </summary>
    public struct LaidClouds
    {
        public Texture Pic, Dist;
        public float Unit;
        public bool Flip;
        public bool On { get { return Pic != null && Dist != null; } }
    }

    /// <summary>
    /// Lighting and the on-screen pass of proto/render.py, through the fragment kernels: optical volume, sun depth,
    /// diffusion-solved scattered light with light exchanged between billows, surface layer, and the picture.
    /// Photometric units (lux, cd/m2) as in the prototype.
    /// </summary>
    public sealed class SmokeLight
    {
        public Vector3 SunDir = new Vector3(0.45f, 0.62f, 0.35f).normalized;
        public Vector3 SunE = new Vector3(104700f, 99500f, 92100f);
        public Vector3 SkyZen = new Vector3(1680f, 3020f, 6700f), SkyHor = new Vector3(7140f, 8090f, 9520f);
        public Vector3 Ground = new Vector3(0.13f, 0.15f, 0.09f), DustTint = new Vector3(0.97f, 0.92f, 0.84f);
        public float G1 = 0.72f, G2 = -0.25f, GMix = 0.12f, GroundY = 0f;
        public Vector4 Mec = new Vector4(9.5f, 1.6f, 0.35f, 0.8f);
        public double[] Albedo = { 0.22, 0.995, 0.9999, 0.92 };
        public float OpenK = 2f, TauMax = 1e9f;
        public readonly List<Plume> Plumes = new List<Plume>();
        public float Time;
        public bool DrawPlumes = true;                     // false: the flames light the smoke but are not drawn (a host draws its own)
        public bool FastSun = true;                        // sun depth by doubling (lvsum.comp) instead of the 96-step march
        public float Sor = 0f;                             // over-relaxation of the scattered-light sweeps (0: plain Jacobi sweeps)
        // The scattered light by multigrid (difjacobi.comp RESID, difrestrict.comp, difcoarse.comp, difprolong.comp).
        // A sweep moves the light one cell, so its broad part took sweeps by the square of a cloud's width in cells and
        // was seconds behind moving smoke: a launch's whole rising column darker than it should be, a box where it
        // met the better-lit top of the standing window (ksp/build/run_s134/lagmaps.png). Over-relaxed sweeps
        // settled it at 12 a frame, 24 passes where 6, or flickered (omega 1.9: run_s137). So once a solve what is
        // left over is handed to Grids coarser grids, each twice the cell and an eighth of the work, solved there
        // and added back (GridShare of it), and GridSweeps red-black sweeps follow. 0 grids: sweeps (the count Solve
        // is given, Sor), and that is how every level is flown. NOT IN USE: over a ball and a column of thick steam
        // 2 grids and 2 sweeps settle as 24 over-relaxed passes do for the work of 6 (proto/test_mg_light.py), but
        // flown the light was no nearer settled than with 6 over-relaxed sweeps and the picture changed twice as
        // much from frame to frame (ksp/build/run_s138), and over smoke with wide thin edges, as flown smoke has,
        // the cycle does not settle at all (test_mg_light.py haze): the coarser grids' equation is worked out
        // afresh from averaged smoke and is not the fine one's. What it needs is the fine equation itself summed
        // down (each coarse link the sum of the fine links it stands for, written 2026-12-02).
        public int Grids = 0, GridSweeps = 2;
        public bool LastPlain = true;                      // the last sweep of a solve is not over-relaxed (Solve says why)
        public float GridShare = 0.8f;
        public float Fade = 1f;                            // below 1 the smoke thins out optically (a window being retired)
        /// <summary>(p219) The smoke's optical properties a fine cell (optical.comp: extinction, absorption, dust's extinction, a
        /// glow's), with their coarser levels (Mip): what the climb's tube reads back to take a trail window's trail over.</summary>
        public Atlas Optics { get { return o; } }
        public float HazeCut = 0f;                         // smoke thinner than this share of the smoke around it is dropped (optical.comp; 0 = none)
        public float ShadowAmb = 0.35f;                    // the part of a host surface's light that is not the sun's
        public float SunSin = 1f;                          // (p239) the sine of the sun's true height here (SunDir is held over the horizon)
        public float SunShare = 1f;                        // ((0.14.4)) how much of the sun the weather's clouds let through here (Overhead)
        public float FlameOpen = 1f;                       // ((0.14.4)) how much brighter than by day a flame's light on the smoke is shown (Window.NightOpen)
        /// <summary>(p239) The shadow's floor on the host's scene just now: ShadowAmb with the sun high, none (1) once the game's
        /// sun has left the ground (Window.ShadowFloor, Tune.ShadowSun).</summary>
        public float ShadowFloor { get { return Window.ShadowFloor(ShadowAmb, SunSin, SunShare); } }

        readonly FluidSim sim;
        readonly Kernels kernels;
        readonly int lx, ly, lz;
        const int DR = 2;
        readonly float hf, dh;
        readonly Vector3 box;
        readonly Atlas o, k, q, qs, qe, keep, ga, pl, mx;
        readonly Atlas lv, lv2;                            // sun depth, and its scratch copy: every window's of this size (Atlas.Borrow),
        readonly Atlas[] lentLv;                           // so the two change pictures, not places
        readonly Atlas[] phi = new Atlas[2], ps = new Atlas[2], pj = new Atlas[2], pn = new Atlas[2];
        Atlas was, dlt;                                    // the fluence before this solve, and what the solve changed (difcarry.comp): made when first wanted
        // (p216, Tune.LendLight) the volumes a solve writes before it reads them, and nothing reads after it: every window's of
        // this size together (Atlas.Borrow). The second of each pair changes PICTURES with the first (SwapWith), never places.
        Atlas[] lentQ, lentKeep, lentSecond, lentSecondN, lentWas, lentLeft;
        bool lends;
        Kernel carry0, carry1;
        // the multigrid's coarser levels, made when first wanted
        class Level { public int Nx, Ny, Nz, L; public Atlas K, Src, Leak, R; public Atlas[] E = new Atlas[2]; public Atlas[] LentK, LentS, LentE; }
        List<Level> levels;
        int levelsFor = -1;
        Atlas left0, leak0;                                // what is left over on the lighting grid, and its leak
        Kernel left, coarse, coarseLeft, restrictK, prolong;
        /// <summary>A window inside this one takes the change of its light: this solve keeps it (set each frame by the host).</summary>
        public bool HandsDown;
        /// <summary>The change kept is this frame's.</summary>
        public bool Changed;
        /// <summary>The share of its coarser window's change (Beyond) this window's fluence takes before its own sweeps; 0 = none.</summary>
        public float CarryShare;
        readonly Kernel boundsK;
        readonly Kernel optical, lightvol, setup, shift, pllight, gather, jacobi, surf0, surf1, surf2, surf3, render, develop, composite, shift4, lvsum0, lvsum1, lvjoin, glare, glareUp, hisDim;
        readonly Texture2D bb;
        static Texture2D nothingBehind;                    // 1 x 1: no light, everything let through
        const float BbMin = 300f, BbMax = 4000f;
        const int BbN = 512;
        readonly Color[] bbTable = new Color[BbN];
        int frame;

        readonly List<Kernel> kernelsMine = new List<Kernel>();      // given back when the window is dropped (Kernels.Give)
        Kernel Take(string kernel) { var got = kernels.Get(kernel); kernelsMine.Add(got); return got; }

        public SmokeLight(Kernels kernels, FluidSim sim)
        {
            this.kernels = kernels; this.sim = sim;
            lx = sim.Mx / DR; ly = sim.My / DR; lz = sim.Mz / DR;
            hf = sim.H / sim.R; dh = hf * DR;
            box = new Vector3(sim.Nx * sim.H, sim.Ny * sim.H, sim.Nz * sim.H);
            var half = RenderTextureFormat.ARGBHalf; var full = RenderTextureFormat.ARGBFloat;
            o = new Atlas(sim.Mx, sim.My, sim.Mz, half, FilterMode.Bilinear, 1);
            lv = new Atlas(sim.Mx, sim.My, sim.Mz, half);
            lentLv = Atlas.Borrow("sun", 1, sim.Mx, sim.My, sim.Mz, half); lv2 = lentLv[0];
            k = new Atlas(lx, ly, lz, half, FilterMode.Point);
            // (p216, 2026-12-18: what a solve works in, lent. A climb at the high settings holds 18 to 21 windows of some 200 MB
            // each, and this PC's card, a language model's server holding 9 GB of its 16, was full through session 455's;
            // these are 47 MB of a window's 106 for its light, and a card of 6 or 8 GB has no room for the rest twenty times.
            // What stays each window's own: k and phi[0] (the window inside reads them, Far), dlt (and the change it hands
            // down), mx, o, lv and the surface's ps, pj and pn[0] (the picture reads them).)
            lends = Tune.LendLight > 0.5f;
            if (lends)
            {
                lentQ = Atlas.Borrow("light q", 3, lx, ly, lz, full, FilterMode.Point); q = lentQ[0]; qs = lentQ[1]; qe = lentQ[2];
                lentKeep = Atlas.Borrow("light keep", 3, lx, ly, lz, half, FilterMode.Point); keep = lentKeep[0]; ga = lentKeep[1]; pl = lentKeep[2];
            }
            else
            {
                q = new Atlas(lx, ly, lz, full, FilterMode.Point); qs = new Atlas(lx, ly, lz, full, FilterMode.Point); qe = new Atlas(lx, ly, lz, full, FilterMode.Point);
                keep = new Atlas(lx, ly, lz, half, FilterMode.Point);
                ga = new Atlas(lx, ly, lz, half, FilterMode.Point);
                pl = new Atlas(lx, ly, lz, half, FilterMode.Point);
            }
            ga.Clear(new Color(0f, 0f, 0f, 1f));
            mx = new Atlas(lx, ly, lz, full, FilterMode.Bilinear, 1);
            phi[0] = new Atlas(lx, ly, lz, full); ps[0] = new Atlas(lx, ly, lz, full); pj[0] = new Atlas(lx, ly, lz, full); pn[0] = new Atlas(lx, ly, lz, half);
            if (lends)
            {
                lentSecond = Atlas.Borrow("light second", 3, lx, ly, lz, full); phi[1] = lentSecond[0]; ps[1] = lentSecond[1]; pj[1] = lentSecond[2];
                lentSecondN = Atlas.Borrow("light second n", 1, lx, ly, lz, half); pn[1] = lentSecondN[0];
            }
            else
            {
                phi[1] = new Atlas(lx, ly, lz, full); ps[1] = new Atlas(lx, ly, lz, full); pj[1] = new Atlas(lx, ly, lz, full); pn[1] = new Atlas(lx, ly, lz, half);
            }
            optical = Take("optical"); boundsK = Take("bounds"); lightvol = Take("lightvol"); setup = Take("difsetup"); shift = Take("difshift");
            pllight = Take("pllight"); gather = Take("difgather"); jacobi = Take("difjacobi");
            surf0 = Take("difsurf_mode0"); surf1 = Take("difsurf_mode1"); surf2 = Take("difsurf_mode2"); surf3 = Take("difsurf_mode3");
            render = Take("render_msmode2"); develop = Take("develop"); composite = Take("composite"); shift4 = Take("shift4");
            lvsum0 = Take("lvsum_stage0"); lvsum1 = Take("lvsum_stage1"); lvjoin = Take("lvjoin"); glare = Take("glare_mode0"); glareUp = Take("glare_mode1"); hisDim = Take("hisdim");
            carry0 = Take("difcarry_mode0"); carry1 = Take("difcarry_mode1");
            bb = new Texture2D(BbN, 3, TextureFormat.RGBAFloat, false, true);       // (p102e: three rows, BbRows)
            bb.filterMode = FilterMode.Bilinear; bb.wrapMode = TextureWrapMode.Clamp;
            FillBlackbody();
            kernels.BuildMips(o); kernels.BuildMips(mx);
        }

        // ---- constants of the phase function --------------------------------------------------------------------
        public float GEff { get { return (1f - GMix) * G1 + GMix * G2; } }
        public float FDelta { get { return (1f - GMix) * G1 * G1 + GMix * G2 * G2; } }
        public float GStar { get { return (GEff - FDelta) / (1f - FDelta); } }
        // what the picture pass reads (View.cs)
        public Atlas O { get { return o; } }
        public Atlas Lv { get { return lv; } }
        public Atlas PS { get { return ps[0]; } }
        public Atlas PJ { get { return pj[0]; } }
        public Atlas PN { get { return pn[0]; } }
        public Texture Blackbody { get { return bb; } }
        public Vector4 BlackbodyRange { get { return new Vector4(BbMin, BbMax, 0f, 0f); } }

        /// <summary>Luminance (cd/m2, linear sRGB) of a black body against temperature: Planck's law through the CIE 1931
        /// observer (Wyman, Sloan and Shirley's analytic fit), as proto/render.py's blackbody_table.</summary>
        void FillBlackbody()
        {
            // (Once for every window: the table is the same for all of them, and working it out is two million
            // exponentials, 55 ms. Each window worked out its own until 2026-11-25, and that was the long frame every
            // time a trail window was made or two were merged, about once a second on the way to space: 66 ms and
            // 120 ms, at 64 cells and at 24 alike, ksp/build/run_s71 and run_s74.)
            if (bbOnce != null)
            {
                Array.Copy(bbOnce, bbTable, BbN);
                bb.SetPixels(BbRows()); bb.Apply(false);
                return;
            }
            const double h = 6.62607015e-34, c = 2.99792458e8, kB = 1.380649e-23;
            Func<double, double, double, double, double> g = (lam, mu, s1, s2) => Math.Exp(-0.5 * Math.Pow((lam - mu) / (lam < mu ? s1 : s2), 2));
            for (int i = 0; i < BbN; i++)
            {
                double T = BbMin + (BbMax - BbMin) * i / (BbN - 1), X = 0, Y = 0, Z = 0;
                for (double lam = 380; lam <= 780; lam += 1)
                {
                    double xb = 1.056 * g(lam, 599.8, 37.9, 31.0) + 0.362 * g(lam, 442.0, 16.0, 26.7) - 0.065 * g(lam, 501.1, 20.4, 26.2);
                    double yb = 0.821 * g(lam, 568.8, 46.9, 40.5) + 0.286 * g(lam, 530.9, 16.3, 31.1);
                    double zb = 1.217 * g(lam, 437.0, 11.8, 36.0) + 0.681 * g(lam, 459.0, 26.0, 13.8);
                    double lm = lam * 1e-9;
                    double B = 2 * h * c * c / Math.Pow(lm, 5) / (Math.Exp(h * c / (lm * kB * T)) - 1) * 1e-9;
                    X += 683 * B * xb; Y += 683 * B * yb; Z += 683 * B * zb;
                }
                bbTable[i] = new Color((float)Math.Max(0, 3.2406 * X - 1.5372 * Y - 0.4986 * Z), (float)Math.Max(0, -0.9689 * X + 1.8758 * Y + 0.0415 * Z),
                                       (float)Math.Max(0, 0.0557 * X - 0.2040 * Y + 1.0570 * Z), 1f);
            }
            bbOnce = (Color[])bbTable.Clone();
            bb.SetPixels(BbRows()); bb.Apply(false);
        }
        // (p102e) The table's three rows: the black body's light in the middle one (v = 0.5, where every kernel reads it)
        // and in the two outer ones that light summed over temperature from the table's foot, K cd/m2 (view.comp's
        // blackbodyInt): what a straight run of heat between two temperatures sends, exactly, from two looks. (In both
        // outer rows, so that it is read the same whichever way up the graphics layer keeps the rows.)
        Color[] BbRows()
        {
            var rows = new Color[3 * BbN];
            double dT = (double)(BbMax - BbMin) / (BbN - 1), sr = 0, sg = 0, sb = 0;
            for (int i = 0; i < BbN; i++)
            {
                if (i > 0)
                {
                    sr += 0.5 * (bbTable[i - 1].r + bbTable[i].r) * dT;
                    sg += 0.5 * (bbTable[i - 1].g + bbTable[i].g) * dT;
                    sb += 0.5 * (bbTable[i - 1].b + bbTable[i].b) * dT;
                }
                var sum = new Color((float)sr, (float)sg, (float)sb, 1f);
                rows[i] = sum; rows[BbN + i] = bbTable[i]; rows[2 * BbN + i] = sum;
            }
            return rows;
        }
        static Color[] bbOnce;

        /// <summary>Sky irradiance on surfaces facing +x -x +y -y +z -z, by quadrature of the sky model (row 6 of the parameters).</summary>
        void WriteSky()
        {
            // The sky's radiance is SkyHor + (SkyZen - SkyHor) * mu^0.42, mu the sine of the height above the horizon: what
            // falls on a face is SkyHor times one integral and (SkyZen - SkyHor) times another, and both are the same for
            // every window and every frame. (Until 2026-11-24 the quadrature, 27,648 terms, was done here each time: 6 to
            // 14 ms of the processor a frame with six windows.)
            if (skyFlat == null) SkyTable();
            Vector3 over = SkyZen - SkyHor;
            for (int m = 0; m < 8; m++)
            {
                if (m >= 6) { sim.Params.SetPixel(m, 6, Color.clear); continue; }
                Vector3 f = SkyHor * skyFlat[m] + over * skyHigh[m];
                sim.Params.SetPixel(m, 6, new Color(f.x, f.y, f.z, 0f));
            }
        }

        static float[] skyFlat, skyHigh;
        static void SkyTable()
        {
            Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            var flat = new double[6]; var high = new double[6];
            const int NM = 48, NP = 96;
            double dw = (1.0 / NM) * (2.0 * System.Math.PI / NP);
            for (int i = 0; i < NM; i++)
            {
                float mu = (i + 0.5f) / NM, sn = Mathf.Sqrt(1f - mu * mu), w = Mathf.Pow(mu, 0.42f);
                for (int j = 0; j < NP; j++)
                {
                    float a = (j + 0.5f) / NP * 2f * Mathf.PI;
                    var d = new Vector3(sn * Mathf.Cos(a), mu, sn * Mathf.Sin(a));
                    for (int m = 0; m < 6; m++)
                    {
                        double c = Mathf.Max(Vector3.Dot(d, n[m]), 0f) * dw;
                        flat[m] += c; high[m] += c * w;
                    }
                }
            }
            skyFlat = new float[6]; skyHigh = new float[6];
            for (int m = 0; m < 6; m++) { skyFlat[m] = (float)flat[m]; skyHigh[m] = (float)high[m]; }
        }

        Vector3 WritePlumes()
        {
            var col = Vector3.zero;
            for (int i = 0; i < 8; i++)
            {
                if (i < Plumes.Count)
                {
                    var p = Plumes[i]; var d = p.Dir.normalized;
                    sim.Params.SetPixel(i, 7, new Color(p.Pos.x, p.Pos.y, p.Pos.z, p.R0));
                    sim.Params.SetPixel(i, 8, new Color(d.x, d.y, d.z, p.Length));
                    sim.Params.SetPixel(i, 9, new Color(p.T0, p.T1, p.Kappa, p.Spread));
                    sim.Params.SetPixel(i, 10, new Color(p.Shock, p.Contrast, p.Speed, 0f));
                    foreach (float sx in new[] { 0.1f, 0.3f, 0.5f })
                    {
                        var c = bbTable[Mathf.Clamp((int)((p.T0 + (p.T1 - p.T0) * sx - BbMin) / (BbMax - BbMin) * (BbN - 1)), 0, BbN - 1)];
                        col += new Vector3(c.r, c.g, c.b);
                    }
                }
                else for (int r = 7; r <= 10; r++) sim.Params.SetPixel(i, r, Color.clear);
            }
            float lum = 0.2126f * col.x + 0.7152f * col.y + 0.0722f * col.z;
            return (lum > 0f ? col / lum : Vector3.one) * FlameOpen;
        }

        Kernel Scene(Kernel kk, int w = 8, int hgt = 8)
        {
            return kk.Tex("uO", o).Flat("uBB", bb).Flat("kParams", sim.Params).I3("uRes", w, hgt, 0).V("uBox", box).V("uSunDir", SunDir).V("uSunE", SunE)
                     .V("uSkyZen", SkyZen).V("uSkyHor", SkyHor).V("uGroundAlb", Ground).F("uGroundY", GroundY).V("uDustTint", DustTint)
                     .F("uG1", G1).F("uG2", G2).F("uGMix", GMix).V("uBBRange", new Vector4(BbMin, BbMax, 0f, 0f)).F("uTAmb", sim.TAmb).I("uFrame", frame)
                     .I("uNumPl", Mathf.Min(Plumes.Count, 8)).F("uPlTime", Time);
        }

        /// <summary>Smoke to optical properties, their mip levels, and the sun's optical depth to every smoke cell.</summary>
        public void UpdateOptics()
        {
            optical.Tex("uA", sim.A).Tex("uB", sim.B).I3("uM", sim.Mx, sim.My, sim.Mz).F("uRhoAmb", sim.RhoAmb).F("uTAmb", sim.TAmb).V("uMEC", Mec * Fade).F("uDustSeen", Tune.DustSeen * sim.Thin)
                   .V("uDrop", new Vector4(Tune.DropSize > 0.5f ? Tune.DropSootN : 0f, Tune.DropAirN, Tubes.DropPhase, Tubes.DropRho)).F("uDropMec", Mec.z)   // (p253)
                   .V("uAbs", new Vector4((float)(1 - Albedo[0]), (float)(1 - Albedo[1]), (float)(1 - Albedo[2]), (float)(1 - Albedo[3])))
                   .F("uSeg", sim.Seg).F("uSegMax", sim.SegMax).F("uSegFuel", sim.SegFuel).F("uSegAir", sim.SegAir).F("uClump", sim.Clump)
                   .F("uOwnNear", Tune.OwnNear).F("uOwnTrue", Tune.OwnTrue)          // (p103)
                   .F("uOwnBurnt", sim.OwnBurnt)                                     // (p137b: a blast's windows)
                   .F("uFireTold", Tune.FireBend > 0f ? 1f : 0f)                     // (p264)
                   .V("uSkin", sim.Skin).Tex("uStir", sim.Stirred)                   // (p265)
                   // (the haze cut reads the volume as it last was, over 8 and over 32 cells: its own coarser levels)
                   .Tex("uOwasA", o.Mip[2]).Tex("uOwasB", o.Mip[4]).F("uHazeCut", HazeCut).F("uHfO", hf)
                   // (p173, Tune.SeaParts: a blast at sea's flying drops, SprayParts.cs; no more than Tune.SeaPartsDepthMost of optical
                   // depth a smoke cell, which the march draws without dark specks)
                   .Tex("uSprayD", sim.SprayOn && sim.SprayD0 != null ? sim.SprayD0 : sim.A)
                   .V("uSprayOpt", new Vector4(sim.SprayOn && sim.SprayD0 != null && !(sim.SprayEarth ? Tune.EarthDots > 0.5f : Tune.SeaDots > 0.5f || SprayParts.FlakesOn) ? 1f : 0f, 1f / (sim.H * sim.H * sim.H), Mathf.Max(Tune.SeaPartsDepthMost, 0f) / Mathf.Max(hf, 1e-3f),
                                               sim.SprayEarth ? 1f + Mathf.Clamp01(1f - Tune.EarthPartsAlbedo) : 0f))
                   .Run(o);
            OpticsAt = sim.Origin;                               // (p154: where the window stood when what AskDensest reads was made)
            kernels.BuildMips(o, Tune.BlockMost > 0.5f);         // (p118: and each block's densest cell, for view.comp's long steps)
            // (p226b, Tune.EarthDots) an explosive's earth drawn as dots is not in the optical volume: the sun's light counts
            // its clods and the powder its parcels carry (spraysplat.hlsl) where they fly, as the air's dust and the clods
            // drawn here would stop it (lvsum.comp, lightvol.comp), and so does the scattered light's solve (p226c, Solve)
            Atlas sd0, sd1;
            Vector4 sprayL;
            SprayLight(out sd0, out sd1, out sprayL);
            if (!FastSun)
            {
                lightvol.Tex("uO", o).Tex("uSprayD0", sd0).Tex("uSprayD1", sd1).V("uSprayL", sprayL).I3("uLV", sim.Mx, sim.My, sim.Mz).V("uBox", box).V("uSunDir", SunDir).F("uHf", hf).F("uGeff", GEff).F("uFd", FDelta).Run(lv);
                return;
            }
            // by doubling: samples one cell apart on the sun's dominant axis; each pass doubles the reach (see lvsum.comp)
            Vector3 d = SunDir;
            float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z), m = Mathf.Max(ax, Mathf.Max(ay, az));
            Vector3 v = d / m;
            int n = ax >= ay && ax >= az ? sim.Mx : (ay >= az ? sim.My : sim.Mz);
            int passes = Mathf.CeilToInt(Mathf.Log(n, 2f) - 1e-4f);
            Atlas dst = passes % 2 == 1 ? lv : lv2, src = dst == lv ? lv2 : lv;
            for (int i = 0; i < passes; i++)
            {
                if (i == 0) lvsum0.Tex("uO", o).Tex("uSprayD0", sd0).Tex("uSprayD1", sd1).V("uSprayL", sprayL).I3("uLV", sim.Mx, sim.My, sim.Mz).V("uOff", v).F("uLen", hf / m).F("uGeff", GEff).F("uFd", FDelta).Run(dst);
                else lvsum1.Tex("uT", src).I3("uLV", sim.Mx, sim.My, sim.Mz).V("uOff", v * (1 << i)).Run(dst);
                var t = dst; dst = src; src = t;
            }
        }

        /// <summary>(p226b, p226c, Tune.EarthDots) What the light counts of an explosive's earth drawn as dots: its parcels' two
        /// volumes (FluidSim.SprayD0, SprayD1: the clods' faces, the powder they carry) and how (lvsum.comp's uSprayL).</summary>
        void SprayLight(out Atlas sd0, out Atlas sd1, out Vector4 sprayL)
        {
            // (p230: and a blast at sea's drops drawn as dots, Tune.SeaDots: what they take in of the light the air's water's share)
            // (p254: or as flakes, Tune.SeaFlakes)
            bool dotsLit = sim.SprayOn && (sim.SprayEarth ? Tune.EarthDots > 0.5f : Tune.SeaDots > 0.5f || SprayParts.FlakesOn) && sim.SprayD0 != null && sim.SprayD1 != null;
            sd0 = dotsLit ? sim.SprayD0 : sim.A; sd1 = dotsLit ? sim.SprayD1 : sim.A;
            // (p255, Tune.SeaDropsWater) a blast at sea's drops are water: x 2 keeps them out of the dust's share (its tint,
            // difsetup.comp), and their fine water absorbs as the air's water does, not as the dust (Albedo[3])
            bool water = !sim.SprayEarth && Tune.SeaDropsWater > 0.5f;
            sprayL = new Vector4(dotsLit ? (water ? 2f : 1f) : 0f, 1f / (sim.H * sim.H * sim.H), Mathf.Clamp01(1f - (sim.SprayEarth ? Tune.EarthPartsAlbedo : (float)Albedo[2])),
                                 Mathf.Clamp01(1f - (float)(water ? Albedo[2] : Albedo[3])));
        }

        /// <summary>
        /// This window lies inside a coarser one: carry its sun depth on through that window (lvjoin.comp). Call after
        /// both windows' UpdateOptics and before Solve. <paramref name="lo"/> is the coarser window's low corner in this
        /// window's metres, <paramref name="size"/> its size.
        /// </summary>
        public void JoinSun(SmokeLight coarser, Vector3 lo, Vector3 size)
        {
            lvjoin.Tex("uT", lv).Tex("uP", coarser.lv).I3("uLV", sim.Mx, sim.My, sim.Mz).V("uBox", box).V("uSunDir", SunDir)
                  .V("uPLo", lo).V("uPBox", size).F("uEps", 0.5f * coarser.hf).Run(lv2);
            lv.SwapWith(lv2);
        }

        /// <summary>
        /// The lighting of the coarser window around this one, if any, and that window's low corner in this window's
        /// metres: beyond this window's faces the smoke goes on in it, and so does its scattered light (difjacobi.comp,
        /// difsurf.comp: uOutL). Without it a window's faces were open sky to the cells inside.
        /// </summary>
        public SmokeLight Beyond;
        public Vector3 BeyondLo;

        Kernel Far(Kernel kk)
        {
            var b = Beyond;
            if (b == null) return kk.I("uOutL", 0).Tex("uOutK", k).Tex("uOutPhi", phi[0]);
            return kk.I("uOutL", 1).Tex("uOutK", b.k).Tex("uOutPhi", b.phi[0]).V("uOutOffL", -BeyondLo / b.dh).F("uOutScaleL", dh / b.dh).I3("uOutDN", b.lx, b.ly, b.lz);
        }

        /// <summary>Scattered light by diffusion. Warm-started: a few sweeps and one outer pass every frame, or many once.</summary>
        public void Solve(int iters, bool reset = false, int outer = 1)
        {
            float eps = 0.004f, dmax = 10f * dh, trStar = (1f - GEff) / (1f - FDelta);
            WriteSky(); var plColor = WritePlumes(); sim.Params.Apply(false);
            Atlas sd0, sd1;
            Vector4 sprayL;
            SprayLight(out sd0, out sd1, out sprayL);                          // (p226c)
            Scene(setup).V("uSkin", sim.Skin).Tex("uStir", sim.Stirred).F("uFireAges", Tune.FireAges).Tex("uSolid", sim.SolidVol).F("uLightSolid", Tune.LightSolid).Tex("uLv", lv).Tex("uSprayD0", sd0).Tex("uSprayD1", sd1).V("uSprayL", sprayL).I3("uDN", lx, ly, lz).I("uDR", DR).F("uHf", hf).F("uDH", dh).F("uTauMax", TauMax).F("uGeff", GEff).F("uFd", FDelta).Run(k, qs, qe);
            if (WantGlow) MeasureGlow();
            shift.Tex("uK", k).Tex("uQs", qs).Tex("uQe", qe).I3("uDN", lx, ly, lz).F("uDH", dh).F("uEps", eps).F("uDmax", dmax).F("uGstar", GStar)
                 .F("uOpen", 1f).F("uStair", 1f).F("uTrStar", trStar).F("uSub", 1f).F("uGroundY", GroundY).V("uSunDir", SunDir).Run(q, keep);
            Scene(pllight).I3("uDN", lx, ly, lz).I("uDR", DR).F("uDH", dh).F("uGeff", GEff).Run(pl);
            if (reset)
            {
                phi[0].Clear(Color.clear); phi[1].Clear(Color.clear); ga.Clear(new Color(0f, 0f, 0f, 1f)); mx.Clear(Color.clear);
            }
            // (the light's change handed down from the coarser window, and this window's own kept for the one inside it:
            // difcarry.comp)
            if (HandsDown)
            {
                if (was == null)
                {
                    if (lends) { lentWas = Atlas.Borrow("light was", 1, lx, ly, lz, RenderTextureFormat.ARGBFloat); was = lentWas[0]; }
                    else was = new Atlas(lx, ly, lz, RenderTextureFormat.ARGBFloat);
                    dlt = new Atlas(lx, ly, lz, RenderTextureFormat.ARGBFloat); dlt.Clear(Color.clear);
                }
                Graphics.Blit(phi[0].Tex, was.Tex);
            }
            if (!reset && CarryShare > 0f && Beyond != null && Beyond.Changed && Beyond.dlt != null)
            {
                var b = Beyond;
                carry1.Tex("uPhi", phi[0]).Tex("uChange", b.dlt).I3("uDN", lx, ly, lz).V("uOutOffL", -BeyondLo / b.dh).F("uOutScaleL", dh / b.dh)
                      .I3("uOutDN", b.lx, b.ly, b.lz).F("uTheta", CarryShare).Run(phi[1]);
                phi[0].SwapWith(phi[1]);
            }
            outer = Mathf.Max(1, outer);
            bool grids = Grids > 0;
            if (grids) { MakeLevels(Grids); grids = levels.Count > 0; }
            for (int oi = 0; oi < outer; oi++)
            {
                Scene(gather).F("uGroundSees", Tune.GroundSees).Tex("uMx", mx).I3("uDN", lx, ly, lz).I("uDR", DR).F("uDH", dh).F("uGeff", GEff).F("uOpenK", OpenK).F("uOpen", 1f).Run(ga);
                // (by multigrid: one cycle a solve; a new window's light, from nothing, as many as eight to each gathering)
                int turns = grids ? (reset ? Mathf.Clamp(iters / outer, 1, 8) : 1) : Mathf.Max(1, iters / outer);
                for (int i = 0; i < turns; i++)
                {
                    if (grids)
                    {
                        // (a new window's cells hold nothing yet, and the left-over is counted from what a cell holds: a sweep first)
                        if (reset && i == 0) Sweep(plColor, eps, dmax, 0, 1f); if (reset && i == 0) Sweep(plColor, eps, dmax, 1, 1f);
                        Cycle(plColor, eps, dmax);
                        continue;
                    }
                    // one sweep: Jacobi in one pass, or the two colours of a chessboard in turn, over-relaxed
                    // (The last sweep of a solve is not over-relaxed. Over-relaxed, the fine part of what is wrong turns
                    // as it shrinks, by omega - 1 a sweep: 0.7 at 1.7, an eighth left after 6 sweeps to ring into the
                    // next frame over smoke that has moved, and the picture changed a quarter more from frame to frame
                    // than under 12 sweeps or plain ones (ksp/build/run_s135, run_s139). A plain sweep takes the fine
                    // part out and leaves the broad part, which is what the over-relaxed ones are for. LastPlain 0 = off.)
                    float omega = Sor > 0f ? (LastPlain && i == turns - 1 && !reset ? 1f : Sor) : 1f;
                    for (int pass = 0; pass < (Sor > 0f ? 2 : 1); pass++) Sweep(plColor, eps, dmax, Sor > 0f ? pass : -1, omega);
                }
                Far(Scene(surf0)).Tex("uPhi", phi[0]).Tex("uK", k).Tex("uLv", lv).Tex("uGA", ga).Tex("uQ", q).Tex("uQs", qs).Tex("uPL", pl).Tex("uKeep", keep)
                            .I3("uDN", lx, ly, lz).F("uDH", dh).F("uEps", eps).F("uDmax", dmax).F("uOpen", 1f).F("uFit", 1f).F("uTrStar", trStar)
                            .V("uPlColor", plColor).Run(ps[0], pj[0], pn[0]);
                Scene(surf3).Tex("uPS", ps[0]).Tex("uPJ", pj[0]).Tex("uPN", pn[0]).I3("uDN", lx, ly, lz).F("uDH", dh).Run(mx);
                kernels.BuildMips(mx);
            }
            if (HandsDown) { carry0.Tex("uPhi", phi[0]).Tex("uWas", was).I3("uDN", lx, ly, lz).Run(dlt); Changed = true; }
            Scene(surf2).Tex("uPS", ps[0]).Tex("uPJ", pj[0]).Tex("uPN", pn[0]).I3("uDN", lx, ly, lz).F("uDH", dh).Run(ps[1], pj[1], pn[1]);
            Scene(surf1).V("uSkin", sim.Skin).Tex("uStir", sim.Stirred).Tex("uPS", ps[1]).Tex("uPJ", pj[1]).Tex("uPN", pn[1]).I3("uDN", lx, ly, lz).F("uDH", dh).Run(ps[0], pj[0], pn[0]);
            if (DumpTo != null) { string to = DumpTo; DumpTo = null; WriteDump(to); }
        }

        /// <summary>(Tune.LightDump, a measuring tool, never for play: ksp/build/light_check.py in the research folder) Set
        /// to a file's path to have the next solve write the light's volumes there when it ends, while the volumes it
        /// borrows (p216) are still its own: the fluence (phi), what the picture and the dots read (PS), the coefficients
        /// (K: sigma_a, sigma_tr), the fire's own source (Qe), the light gathered from facing smoke (GA), the plumes' light
        /// (PL) and the whole source (Q), each on the lighting grid.</summary>
        public string DumpTo;
        public string DumpNote = "";

        void WriteDump(string path)
        {
            var vols = new[] { phi[0], ps[0], k, qe, ga, pl, q };
            try
            {
                using (var f = new System.IO.BinaryWriter(System.IO.File.Create(path)))
                {
                    f.Write(0x4C46444Cu); f.Write(1);                    // "LDFL", the layout's version
                    f.Write(lx); f.Write(ly); f.Write(lz); f.Write(DR);
                    f.Write(dh); f.Write(hf); f.Write(box.x); f.Write(box.y); f.Write(box.z);
                    f.Write(sim.Origin.x); f.Write(sim.Origin.y); f.Write(sim.Origin.z); f.Write(sim.H);
                    f.Write(SunDir.x); f.Write(SunDir.y); f.Write(SunDir.z); f.Write(SunE.x); f.Write(SunE.y); f.Write(SunE.z);
                    f.Write(Ground.x); f.Write(Ground.y); f.Write(Ground.z); f.Write(GroundY); f.Write(TauMax); f.Write(Time);
                    f.Write(vols.Length);
                    foreach (var a in vols)
                    {
                        float[] px = FluidSim.ReadAtlas(a).ToArray();
                        int t = a.Tiles, w = a.Width;
                        float unit = a == ga || a == pl ? 1024f : 1f;       // (what these two are kept in: difgather.comp)
                        for (int z = 0; z < lz; z++)
                            for (int y = 0; y < ly; y++)
                                for (int x = 0; x < lx; x++)
                                {
                                    int i = 4 * (((z / t) * ly + y) * w + (z % t) * lx + x);
                                    f.Write(unit * px[i]); f.Write(unit * px[i + 1]); f.Write(unit * px[i + 2]); f.Write(px[i + 3]);
                                }
                    }
                }
                DumpNote = System.IO.Path.GetFileName(path) + " at " + Time.ToString("0.###") + " s";
            }
            catch (Exception e) { DumpNote = System.IO.Path.GetFileName(path) + " not written: " + e.Message; }
            Debug.Log("[SmokeLab] light written: " + DumpNote);
        }

        Kernel Sweeping(Kernel kk, Vector3 plColor, float eps, float dmax)
        {
            return Far(Scene(kk)).Tex("uPhi", phi[0]).Tex("uK", k).Tex("uQ", q).Tex("uLv", lv).Tex("uGA", ga).Tex("uPL", pl).I3("uDN", lx, ly, lz)
                                 .F("uDH", dh).F("uEps", eps).F("uDmax", dmax).F("uStair", 1f).F("uOpen", 1f).F("uFit", 1f).V("uPlColor", plColor);
        }

        void Sweep(Vector3 plColor, float eps, float dmax, int parity, float omega)
        {
            Sweeping(jacobi, plColor, eps, dmax).I("uParity", parity).F("uOmega", omega).F("uSorKnee", Tune.SorKnee).Run(phi[1]);
            phi[0].SwapWith(phi[1]);
        }

        /// <summary>The coarser grids of the multigrid cycle: each twice the cell of the one before, while every side
        /// halves evenly and stays four cells or more.</summary>
        void MakeLevels(int want)
        {
            if (levels != null && levelsFor == want) return;
            FreeLevels();
            if (left == null)
            {
                left = Take("difjacobi_resid1"); coarse = Take("difcoarse_mode0"); coarseLeft = Take("difcoarse_mode1");
                restrictK = Take("difrestrict"); prolong = Take("difprolong");
            }
            levels = new List<Level>(); levelsFor = want;
            var full = RenderTextureFormat.ARGBFloat;
            if (lends) { lentLeft = Atlas.Borrow("light left", 2, lx, ly, lz, full, FilterMode.Point); left0 = lentLeft[0]; leak0 = lentLeft[1]; }
            else { left0 = new Atlas(lx, ly, lz, full, FilterMode.Point); leak0 = new Atlas(lx, ly, lz, full, FilterMode.Point); }
            int nx = lx, ny = ly, nz = lz;
            for (int l = 1; l <= want; l++)
            {
                if (nx % 2 != 0 || ny % 2 != 0 || nz % 2 != 0 || Mathf.Min(nx, Mathf.Min(ny, nz)) / 2 < 4) break;
                nx /= 2; ny /= 2; nz /= 2;
                var lv2 = new Level { Nx = nx, Ny = ny, Nz = nz, L = l };
                if (lends)
                {
                    // (a level's volumes hold nothing from one cycle to the next: E[0] is cleared at the start of each)
                    lv2.LentK = Atlas.Borrow("light level k", 1, nx, ny, nz, RenderTextureFormat.ARGBHalf, FilterMode.Point); lv2.K = lv2.LentK[0];
                    lv2.LentS = Atlas.Borrow("light level s", 3, nx, ny, nz, full, FilterMode.Point); lv2.Src = lv2.LentS[0]; lv2.Leak = lv2.LentS[1]; lv2.R = lv2.LentS[2];
                    lv2.LentE = Atlas.Borrow("light level e", 2, nx, ny, nz, full); lv2.E[0] = lv2.LentE[0]; lv2.E[1] = lv2.LentE[1];
                }
                else
                {
                    lv2.K = new Atlas(nx, ny, nz, RenderTextureFormat.ARGBHalf, FilterMode.Point);
                    lv2.Src = new Atlas(nx, ny, nz, full, FilterMode.Point); lv2.Leak = new Atlas(nx, ny, nz, full, FilterMode.Point);
                    lv2.R = new Atlas(nx, ny, nz, full, FilterMode.Point);
                    lv2.E[0] = new Atlas(nx, ny, nz, full); lv2.E[1] = new Atlas(nx, ny, nz, full);
                }
                levels.Add(lv2);
            }
        }

        void FreeLevels()
        {
            if (levels == null) return;
            foreach (var lv2 in levels)
            {
                if (lv2.LentK != null) { Atlas.GiveBack(lv2.LentK); Atlas.GiveBack(lv2.LentS); Atlas.GiveBack(lv2.LentE); }
                else { lv2.K.Release(); lv2.Src.Release(); lv2.Leak.Release(); lv2.R.Release(); lv2.E[0].Release(); lv2.E[1].Release(); }
            }
            if (lentLeft != null) { Atlas.GiveBack(lentLeft); lentLeft = null; }
            else { left0.Release(); leak0.Release(); }
            levels = null; left0 = leak0 = null; levelsFor = -1;
        }

        Kernel Coarse(Kernel kk, Level v, float eps, float dmax)
        {
            return kk.Tex("uPhi", v.E[0]).Tex("uK", v.K).Tex("uLeft", v.Src).Tex("uLeak", v.Leak).I3("uDN", v.Nx, v.Ny, v.Nz)
                     .F("uDH", dh * (1 << v.L)).F("uEps", eps).F("uDmax", dmax).F("uInner", 1f - 1f / (1 << v.L)).F("uOmega", 1f);
        }

        void CoarseSweeps(Level v, int n, float eps, float dmax)
        {
            for (int i = 0; i < 2 * n; i++)
            {
                Coarse(coarse, v, eps, dmax).I("uParity", i & 1).Run(v.E[1]);
                var t = v.E[0]; v.E[0] = v.E[1]; v.E[1] = t;
            }
        }

        /// <summary>One multigrid cycle for the scattered light (the fields above say what for).</summary>
        void Cycle(Vector3 plColor, float eps, float dmax)
        {
            Sweeping(left, plColor, eps, dmax).I("uParity", -1).F("uOmega", 1f).Run(left0, leak0);
            Atlas kf = k, rf = left0, lf = leak0;
            for (int i = 0; i < levels.Count; i++)
            {
                var v = levels[i];
                bool last = i == levels.Count - 1;
                restrictK.Tex("uKf", kf).Tex("uRf", rf).Tex("uLf", lf).I3("uDN", v.Nx, v.Ny, v.Nz).Run(v.K, v.Src, v.Leak);
                v.E[0].Clear(Color.clear);
                CoarseSweeps(v, last ? 6 : 1, eps, dmax);
                if (!last)
                {
                    Coarse(coarseLeft, v, eps, dmax).I("uParity", -1).Run(v.R);
                    kf = v.K; rf = v.R; lf = v.Leak;
                }
            }
            for (int i = levels.Count - 2; i >= 0; i--)
            {
                var v = levels[i];
                prolong.Tex("uPhi", v.E[0]).Tex("uE", levels[i + 1].E[0]).Tex("uK", v.K).I3("uDN", v.Nx, v.Ny, v.Nz)
                       .F("uDH", dh * (1 << v.L)).F("uEps", eps).F("uFloor", 0f).F("uShare", 1f).Run(v.E[1]);
                var t = v.E[0]; v.E[0] = v.E[1]; v.E[1] = t;
                CoarseSweeps(v, 1, eps, dmax);
            }
            prolong.Tex("uPhi", phi[0]).Tex("uE", levels[0].E[0]).Tex("uK", k).I3("uDN", lx, ly, lz)
                   .F("uDH", dh).F("uEps", eps).F("uFloor", 1f).F("uShare", GridShare).Run(phi[1]);
            phi[0].SwapWith(phi[1]);
            for (int i = 0; i < 2 * Mathf.Max(1, GridSweeps); i++) Sweep(plColor, eps, dmax, i & 1, 1f);
        }

        /// <summary>The picture, in cd/m2, as the prototype draws it (its own sky and ground): camera in the window's metres.</summary>
        /// <summary>
        /// With a host's depth buffer (depthPar: 1, near plane, far plane, 1 if reversed) the march stops at what the host
        /// drew, and the alpha also carries the smoke's shadow on that surface.
        /// </summary>
        public void Render(RenderTexture hdr, Vector3 camPos, Vector3 right, Vector3 up, Vector3 forward, float tanHalf, bool noBackground = false,
                           Texture depth = null, Vector4 depthPar = default(Vector4), Texture behind = null, int clipMode = 0,
                           Vector3 clipLo = default(Vector3), Vector3 clipHi = default(Vector3), bool shade = true)
        {
            if (nothingBehind == null)
            {
                nothingBehind = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
                nothingBehind.SetPixel(0, 0, new Color(0f, 0f, 0f, 1f)); nothingBehind.Apply(false);
            }
            frame++;
            var plColor = WritePlumes(); sim.Params.Apply(false);
            if (depth == null) depthPar = Vector4.zero;
            Scene(render, hdr.width, hdr.height).Flat("uDepth", depth != null ? depth : Texture2D.whiteTexture).V("uDepthPar", depthPar)
                .Flat("uBehind", behind != null ? behind : nothingBehind).V("uClipLo", clipLo).V("uClipHi", clipHi).F("uClipMode", clipMode)
                .F("uShade", shade ? 1f : 0f).F("uShadowAmb", ShadowFloor).I("uNumPl", DrawPlumes ? Mathf.Min(Plumes.Count, 8) : 0).Tex("uLv", lv).Tex("uFlu", phi[0]).Tex("uPS", ps[0]).Tex("uPJ", pj[0]).Tex("uPN", pn[0]).Tex("uMx", mx)
                .V("uCamPos", camPos).V("uCamR", right).V("uCamU", up).V("uCamF", forward).F("uTanHalf", tanHalf)
                .F("uStep", hf * 0.75f).F("uSurf", 1f).F("uHf", hf).I("uDR", DR).F("uDH", dh).F("uOpenK", OpenK).F("uGroundGather", 1f).F("uCubic", 1f)
                .F("uNoBg", noBackground ? 1f : 0f).F("uGeff", GEff).F("uFd", FDelta).F("uB2w", 1f - FDelta).F("uG2b", GStar).V("uPlColor", plColor)
                .RunFlat(hdr);
        }

        /// <summary>Camera response for a display (exposure, filmic curve, sRGB).</summary>
        public void Develop(RenderTexture hdr, RenderTexture ldr, float ev100 = 14.6f)
        {
            develop.Flat("uHdr", hdr).I3("uRes", hdr.width, hdr.height, 0).F("uExposure", 1f / (1.2f * Mathf.Pow(2f, ev100))).RunFlat(ldr);
        }

        /// <summary>A host's finished picture with the smoke over it (the picture pass's output, no background).</summary>
        // (p98) each level's share of the glow, from the half-size level to the one 32 times smaller
        static readonly float[] GlareShare = { 0.30f, 0.24f, 0.19f, 0.15f, 0.12f };
        readonly RenderTexture[] glareLevels = new RenderTexture[5];

        /// <summary>
        /// With <paramref name="aux"/> (the scene depth each smoke pixel stopped at) and the host's depth buffer, a smoke
        /// picture smaller than the host's is laid on by depth, pixel by pixel.
        /// </summary>
        public void Composite(Texture scene, RenderTexture hdr, RenderTexture target, float ev100 = 14.6f, bool sceneLinear = false, float glareStrength = 0f,
                              RenderTexture aux = null, Texture depth = null, Vector4 depthPar = default(Vector4),
                              LaidClouds cloudsA = default(LaidClouds), LaidClouds cloudsB = default(LaidClouds), Vector2 tanHalf = default(Vector2), bool told = false)
        {
            Compose(composite, glare, glareUp, glareLevels, scene, hdr, target, ev100, sceneLinear, glareStrength, aux, depth, depthPar, false,
                    cloudsA, cloudsB, hisDim, tanHalf, -1f, 0f, told);
        }

        /// <summary>Composite's work, with the kernels and the glare's levels given: (p143) also the missile trails', drawn
        /// while no window is awake to lend its own (Tubes.Composite).</summary>
        /// <summary>(tests, Tune.HisProbe) Set to have the next frame drawn beside laid clouds tell the log what their dimming did.</summary>
        public static bool HisProbeAsk;
        static Texture2D ReadBack(RenderTexture rt)
        {
            // (by way of a picture of floats: read straight from one of half floats of one channel, the numbers come back as
            // the halves' own bits, and Blackrack's deck three kilometres off read as "31 m", session 608)
            RenderTexture full = RenderTexture.GetTemporary(rt.width, rt.height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            Graphics.Blit(rt, full);
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBAFloat, false, true);
            RenderTexture.active = full;
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
            t.Apply(false);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(full);
            return t;
        }
        // (tests) What hisdim.comp did, row band by row band as read back (tenths, the first as ReadPixels gives it): of the
        // pixels where the smoke lies (aux a under 1e29), how many, where they lie (median, m), their light after against
        // before, and what the scene is left before and after; and what the clouds' pictures hold, read on the processor
        static void ProbeHis(RenderTexture before, RenderTexture after, RenderTexture aux, LaidClouds a)
        {
            var was = RenderTexture.active;
            Texture2D b = null, f = null, x = null;
            try
            {
                b = ReadBack(before); f = ReadBack(after); x = ReadBack(aux);
                int w = before.width, h = before.height;
                Color[] cb = b.GetPixels(), cf = f.GetPixels(), cx = x.GetPixels();
                int wx = x.width, hx = x.height;
                var sb = new System.Text.StringBuilder("[SmokeLab] test: clouds' dimming probe (" + w + " x " + h + ", aux " + wx + " x " + hx + "), by tenths of rows as read back:");
                for (int band = 0; band < 10; band++)
                {
                    int n = 0, all = 0; double lb = 0, lf = 0, ab = 0, af = 0; var at = new List<float>();
                    for (int y = band * h / 10; y < (band + 1) * h / 10; y += 4)
                        for (int xx = 0; xx < w; xx += 4)
                        {
                            all++;
                            int ix = Mathf.Min(xx * wx / w, wx - 1), iy = Mathf.Min(y * hx / h, hx - 1);
                            Color q = cx[iy * wx + ix];
                            Color p0 = cb[y * w + xx], p1 = cf[y * w + xx];
                            ab += p0.a; af += p1.a;
                            if (q.a >= 1e29f) continue;
                            n++; at.Add(q.a);
                            lb += p0.r + p0.g + p0.b; lf += p1.r + p1.g + p1.b;
                        }
                    at.Sort();
                    sb.Append(" | " + band + ": " + n + " of " + all + " smoky, at " + (n > 0 ? at[n / 2].ToString("F0") : "-") + " m, light " +
                              (lb > 0 ? (lf / lb).ToString("F2") : "-") + ", left " + (ab / all).ToString("F2") + " -> " + (af / all).ToString("F2"));
                }
                var pc = a.Pic as Texture2D; var pd = a.Dist as Texture2D;
                if (pc != null && pd != null)
                    sb.Append(" | clouds' pictures at v 0.25 and 0.75: a " + pc.GetPixelBilinear(0.5f, 0.25f).a.ToString("F2") + ", " + pc.GetPixelBilinear(0.5f, 0.75f).a.ToString("F2") +
                              "; distance " + pd.GetPixelBilinear(0.5f, 0.25f).r.ToString("F2") + ", " + pd.GetPixelBilinear(0.5f, 0.75f).r.ToString("F2") + " x " + a.Unit);
                else if (a.Pic is RenderTexture && a.Dist is RenderTexture)
                {
                    // (his own, as copied: by tenths of rows, how much of the picture they cover, and how far off they lie there)
                    Texture2D c = ReadBack((RenderTexture)a.Pic), d = ReadBack((RenderTexture)a.Dist);
                    int cw = c.width, ch = c.height;
                    Color[] cc = c.GetPixels(), dd = d.GetPixels();
                    sb.Append(" | clouds' pictures " + cw + " x " + ch + ", by tenths: cover");
                    for (int band = 0; band < 10; band++)
                    {
                        double cover = 0, far = 0; int n = 0;
                        for (int y = band * ch / 10; y < (band + 1) * ch / 10; y += 8)
                            for (int xx = 0; xx < cw; xx += 8) { double q = Mathf.Clamp01(1f - cc[y * cw + xx].a); n++; cover += q; far += q * dd[y * cw + xx].r * a.Unit; }
                        sb.Append(" " + (cover / n).ToString("F2") + (cover > 0.002 * n ? " at " + (far / cover).ToString("F0") + " m" : "") + ";");
                    }
                    if (Tune.HisProbe > 1.5f) ProbePicture(cb, cf, w, h, cc, dd, cw, ch, a.Unit);
                    UnityEngine.Object.Destroy(c); UnityEngine.Object.Destroy(d);
                }
                else sb.Append(" | clouds' pictures: " + (a.Pic != null ? a.Pic.GetType().Name + " " + a.Pic.width + " x " + a.Pic.height : "none"));
                Debug.Log(sb.ToString());
            }
            catch (Exception e) { Debug.Log("[SmokeLab] test: clouds' dimming probe failed: " + e.Message); }
            finally
            {
                RenderTexture.active = was;
                if (b != null) UnityEngine.Object.Destroy(b);
                if (f != null) UnityEngine.Object.Destroy(f);
                if (x != null) UnityEngine.Object.Destroy(x);
            }
        }

        // (tests, Tune.HisProbe 2) four small pictures in one, all in the textures' own order of rows, first row last: the clouds'
        // cover, how far off they lie (white at 20 km), the smoke's opacity before the dimming and after it
        static void ProbePicture(Color[] before, Color[] after, int w, int h, Color[] cloud, Color[] dist, int cw, int ch, float unit)
        {
            string at = System.IO.Path.Combine(KSPUtil.ApplicationRootPath, "GameData/SmokeLab/PluginData");
            if (!System.IO.Directory.Exists(at)) at = System.IO.Path.Combine(KSPUtil.ApplicationRootPath, "GameData/VolumetricExplosions/PluginData");
            if (!System.IO.Directory.Exists(at)) return;
            const int W = 480, H = 270;
            var o = new byte[W * 2 * H * 2 * 3];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int s = (y * h / H) * w + x * w / W, c = (y * ch / H) * cw + x * cw / W;
                    float[] v = { 1f - cloud[c].a, dist[c].r * unit / 20000f, 1f - before[s].a, 1f - after[s].a };
                    for (int k = 0; k < 4; k++)
                    {
                        int row = (k / 2) * H + (H - 1 - y), col = (k % 2) * W + x, i = (row * W * 2 + col) * 3;
                        o[i] = o[i + 1] = o[i + 2] = (byte)(255f * Mathf.Clamp01(v[k]));
                    }
                }
            using (var f = System.IO.File.Create(System.IO.Path.Combine(at, "his_" + UnityEngine.Time.frameCount + ".ppm")))
            {
                var head = System.Text.Encoding.ASCII.GetBytes("P6\n" + W * 2 + " " + H * 2 + "\n255\n");
                f.Write(head, 0, head.Length); f.Write(o, 0, o.Length);
            }
        }

        public static void Compose(Kernel composite, Kernel glare, Kernel glareUp, RenderTexture[] glareLevels, Texture scene, RenderTexture hdr, RenderTexture target,
                                   float ev100, bool sceneLinear, float glareStrength, RenderTexture aux, Texture depth, Vector4 depthPar, bool rgbT = false,
                                   LaidClouds cloudsA = default(LaidClouds), LaidClouds cloudsB = default(LaidClouds), Kernel hisDim = null,
                                   Vector2 tanHalf = default(Vector2), float toe = -1f, float iris = 0f, bool told = false)
        {
            RenderTexture glareSum = null, hidden = null, hiddenAux = null;
            bool joint = aux != null && depth != null && (hdr.width != target.width || hdr.height != target.height);
            rgbT = rgbT && aux != null;                 // (p151b: the tubes drawn alone hand the red's and the blue's let-through in aux's g and b)
            // ((0.14.4) Clouds laid on before the smoke (Blackrack's, A; Natural Weather's, B), with aux holding where the smoke
            // lies (the near pass's uDeepOut, and the missile trails drawn alone): what lies behind them hidden by them in the
            // smoke's own picture, before the glare and the composite read it, so that a flame behind them does not glow
            // through them either (hisdim.comp))
            if (hisDim != null && (cloudsA.On || cloudsB.On) && aux != null)
            {
                hidden = RenderTexture.GetTemporary(hdr.width, hdr.height, 0, hdr.format, RenderTextureReadWrite.Linear);
                hidden.filterMode = hdr.filterMode; hidden.wrapMode = hdr.wrapMode;
                hisDim.Flat("uHdr", hdr).Flat("uAux", aux)
                      .Flat("uCloudA", cloudsA.On ? cloudsA.Pic : Texture2D.whiteTexture).Flat("uDistA", cloudsA.On ? cloudsA.Dist : Texture2D.blackTexture)
                      .Flat("uCloudB", cloudsB.On ? cloudsB.Pic : Texture2D.whiteTexture).Flat("uDistB", cloudsB.On ? cloudsB.Dist : Texture2D.blackTexture)
                      .V("uA", new Vector4(cloudsA.On ? 1f : 0f, cloudsA.Flip ? 1f : 0f, cloudsA.Unit, 0f))
                      .V("uB", new Vector4(cloudsB.On ? 1f : 0f, cloudsB.Flip ? 1f : 0f, cloudsB.Unit, 0f))
                      .I3("uRes", hdr.width, hdr.height, 0).V("uTanHalf", new Vector4(tanHalf.x, tanHalf.y, 0f, 0f)).F("uAlone", rgbT ? 1f : 0f);
                if (rgbT)
                {
                    hiddenAux = RenderTexture.GetTemporary(aux.width, aux.height, 0, aux.format, RenderTextureReadWrite.Linear);
                    hiddenAux.filterMode = aux.filterMode; hiddenAux.wrapMode = aux.wrapMode;
                    hisDim.RunFlat(hidden, hiddenAux);
                }
                else hisDim.RunFlat(hidden);
                if (HisProbeAsk) { HisProbeAsk = false; ProbeHis(hdr, hidden, aux, cloudsA.On ? cloudsA : cloudsB); }
                hdr = hidden;
                if (rgbT) aux = hiddenAux;
            }
            composite.F("uRgbT", rgbT ? 1f : 0f).F("uToe", toe < 0f ? Tune.FilmToe : toe).F("uBleed", toe < 0f ? Mathf.Clamp(Tune.FilmBleed, 0f, 0.5f) : 0f).F("uIris", iris);
            composite.Flat("uAux", joint || rgbT ? (Texture)aux : Texture2D.whiteTexture).Flat("uDepth", joint ? depth : Texture2D.whiteTexture)
                     .I3("uDepthSize", joint ? depth.width : 1, joint ? depth.height : 1, 0).I3("uLowRes", hdr.width, hdr.height, 0)
                     .V("uDepthPar", depthPar).F("uJoint", joint ? 1f : 0f).F("uTold", told && !rgbT ? 1f : 0f).V("uTanHalf", new Vector4(tanHalf.x, tanHalf.y, 0f, 0f));
            float exposure = 0.6f / (1.2f * Mathf.Pow(2f, ev100));
            if (glareStrength > 0f)
            {
                // the glare chain: what is too bright to show, halved five times (glare.comp MODE 0)
                Texture src = hdr;
                int w = hdr.width, h = hdr.height;
                for (int i = 0; i < 5; i++)
                {
                    w = Mathf.Max(1, w / 2); h = Mathf.Max(1, h / 2);
                    var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                    rt.filterMode = FilterMode.Bilinear; rt.wrapMode = TextureWrapMode.Clamp;
                    glare.Flat("uSrc", src).I3("uRes", w, h, 0).F("uScale", i == 0 ? exposure : 1f).F("uKnee", i == 0 ? 1.5f : 0f)
                         .F("uFirst", i == 0 ? 1f : 0f).RunFlat(rt);
                    glareLevels[i] = rt; src = rt;
                }
                // (p98) and added back from the coarsest, each sum widened into the next finer level (MODE 1)
                RenderTexture up = null;
                for (int i = 4; i >= 0; i--)
                {
                    var lv = glareLevels[i];
                    var rt = RenderTexture.GetTemporary(lv.width, lv.height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                    rt.filterMode = FilterMode.Bilinear; rt.wrapMode = TextureWrapMode.Clamp;
                    glareUp.Flat("uSrc", lv).Flat("uUp", up != null ? (Texture)up : Texture2D.blackTexture).I3("uRes", lv.width, lv.height, 0)
                           .F("uW", GlareShare[i]).F("uHasUp", up != null ? 1f : 0f).RunFlat(rt);
                    if (up != null) RenderTexture.ReleaseTemporary(up);
                    up = rt;
                }
                glareSum = up;
            }
            composite.Flat("uG1", glareStrength > 0f ? (Texture)glareSum : Texture2D.blackTexture);
            composite.F("uGlare", glareStrength);
            composite.Flat("uScene", scene).Flat("uHdr", hdr).I3("uRes", target.width, target.height, 0)
                     .F("uExposure", 1f / (1.2f * Mathf.Pow(2f, ev100))).F("uSceneLinear", sceneLinear ? 1f : 0f).RunFlat(target);
            if (glareStrength > 0f)
            {
                for (int i = 0; i < 5; i++) { RenderTexture.ReleaseTemporary(glareLevels[i]); glareLevels[i] = null; }
                RenderTexture.ReleaseTemporary(glareSum);
            }
            if (hidden != null) RenderTexture.ReleaseTemporary(hidden);
            if (hiddenAux != null) RenderTexture.ReleaseTemporary(hiddenAux);
        }

        /// <summary>
        /// (2026-12-06, Tune.TrailLightCopy) This window's scattered light warm-started from another's of the same size at the
        /// same place: its fluence and what it gathered. A trail window is made as a copy of the follower's coarsest window
        /// and filled with its smoke, and its first lighting, eight times a frame's sweeps from nothing (Window.SolveLight),
        /// came once a second in a launch's first minute with the merges' (session 260's lf2: 108 frames of windows made,
        /// merged or dropped, 2.4 s over the middle frame). False if the two differ in size.
        /// </summary>
        public bool WarmFrom(SmokeLight other)
        {
            if (other == null || other == this || other.lx != lx || other.ly != ly || other.lz != lz) return false;
            Graphics.Blit(other.phi[0].Tex, phi[0].Tex);
            if (other.ga != ga) Graphics.Blit(other.ga.Tex, ga.Tex);
            Graphics.Blit(other.mx.Tex, mx.Tex);
            kernels.BuildMips(mx);
            return true;
        }

        /// <summary>The window moved by whole simulation cells: the scattered light's warm start moves with the smoke.</summary>
        public void Shift(Vector3Int cells)
        {
            if (cells == Vector3Int.zero) return;
            int sx = cells.x * sim.R / DR, sy = cells.y * sim.R / DR, sz = cells.z * sim.R / DR;
            shift4.Tex("uIn", phi[0]).I3("uSN", lx, ly, lz).I3("uSh", sx, sy, sz).Run(phi[1]);
            phi[0].SwapWith(phi[1]);
            shift4.Tex("uIn", mx).I3("uSN", lx, ly, lz).I3("uSh", sx, sy, sz).Run(qe);         // qe is rebuilt by the next solve
            Graphics.Blit(qe.Tex, mx.Tex);
            kernels.BuildMips(mx);
        }

        /// <summary>Mean extinction (1/m) in the coarsest level of the optical volume at the last look: 0 = no smoke in the window.</summary>
        public float Densest = 1f;
        /// <summary>The box the smoke lay in at the last look, as shares of the window (0 to 1 along each axis), a coarse cell to spare all round.</summary>
        public Vector3 BoundsLo = Vector3.zero, BoundsHi = Vector3.one;
        /// <summary>
        /// (p154) The same box without the coarse cell to spare (the slabs that hold smoke, edge to edge), where the window's low
        /// corner was (Sim.Origin) when the smoke it was read from was made into the optical volume (OpticsAt, UpdateOptics), and
        /// whether it has been read at all. The box is a few frames old and the window may have moved since: a nuclear cloud's
        /// windows follow its top by it (Flight.MeasureNuke), and taken as shares of where the window is now, every move it made
        /// would read as the cloud rising by as much, and it would chase its own reading up.
        /// </summary>
        public Vector3 TightLo = Vector3.zero, TightHi = Vector3.one, BoundsAt, OpticsAt;
        /// <summary>(session 632) The slabs that hold at least a twentieth of the densest one's smoke, as TightLo and TightHi: the cloud one sees, without the thin haze round it (Flight.FollowBlasts).</summary>
        public Vector3 CloudLo = Vector3.zero, CloudHi = Vector3.one;
        /// <summary>(session 632) And the slabs with smoke one could see across some tens of metres of it: eight ten thousandths of the light held back a metre (Flight.GrowNests).</summary>
        public Vector3 HazeLo = new Vector3(0.5f, 0.5f, 0.5f), HazeHi = new Vector3(0.5f, 0.5f, 0.5f);
        public bool BoundsKnown;
        /// <summary>
        /// (p154b) The coarse y slab (of the sixteen AskDensest reads) from which AboveLo and AboveHi count the smoke across
        /// x and z, set by whoever wants it (a nuclear cloud's windows that stand on the ground: Flight.TickNukes), and the
        /// box across x and z of the smoke from that slab up as last read (edge to edge, as TightLo and TightHi), with
        /// AboveAny false if there was none there. The dust a nuclear front lifts lies on the ground out to most of a
        /// kilometre and fills a fine window's floor from side to side at once; the cloud over it is the box above it.
        /// </summary>
        public int BoundsFloor;
        public Vector3 AboveLo = Vector3.zero, AboveHi = Vector3.one;
        public bool AboveAny;
        public int AboveFloor;
        /// <summary>(p154b) How many slabs AskDensest's boxes are counted in along each axis (sixteen for a window of 64 cells).</summary>
        public int SlabsX = 16, SlabsY = 16, SlabsZ = 16;
        Atlas boundsRow;
        bool asking;
        // (p196, 2026-12-08) Where the game's clock is held to the frames (Time.captureFramerate: a film, or a test flight's
        // pinned step, the harness's pinFps), the answer is taken exactly HeldFrames frames after it was asked, waited for
        // if it has not come by then. A nuclear cloud's windows are moved by it (Flight.MeasureNuke) and let go at its
        // sides, and windows put to sleep: taken as it came back, one to three frames later as the card's queue had it,
        // two flights of the same burst with the step pinned ran alike to 20 s and then apart, by up to 7% in the cloud's
        // top (session 366), so that a change could be told from the air's own course only by pairs of pairs. Elsewhere
        // the answer is taken as it comes and never waited for, as until now.
        public const int HeldFrames = 3;
        UnityEngine.Rendering.AsyncGPUReadbackRequest held;
        int heldFrame = -1, heldNx, heldNy, heldNz, heldFloor;
        Vector3 heldAt;
        ushort[] heldData;
        bool heldBad;
        /// <summary>
        /// Ask the graphics card, without waiting for it, how much smoke the window holds (64 texels come back a few
        /// frames later). A window found empty, with nothing feeding it, can be left alone: see SmokeFlight.
        /// </summary>
        public void AskDensest()
        {
            if (asking || o.Mip == null) return;
            asking = true;
            // the densest smoke in each slab across x, y and z of the level with cells eight times the size (bounds.comp):
            // sixteen texels, from which come both how much smoke there is and the box it lies in
            var level = o.Mip[2];
            if (boundsRow == null) boundsRow = new Atlas(32, 1, 1, RenderTextureFormat.ARGBHalf, FilterMode.Point);
            int nx = level.X, ny = level.Y, nz = level.Z;
            int floor = Mathf.Clamp(BoundsFloor, 0, 16);
            boundsK.Tex("uSrc", level).I3("uSrcN", nx, ny, nz).I("uFloor", floor).Run(boundsRow);
            var at = OpticsAt;
            if (UnityEngine.Time.captureFramerate > 0)
            {
                // (p196: kept, and taken on its frame by TakeHeldBounds)
                held = UnityEngine.Rendering.AsyncGPUReadback.Request(boundsRow.Tex, 0);
                heldFrame = UnityEngine.Time.frameCount; heldNx = nx; heldNy = ny; heldNz = nz; heldFloor = floor; heldAt = at;
                heldData = null; heldBad = false;
                return;
            }
            UnityEngine.Rendering.AsyncGPUReadback.Request(boundsRow.Tex, 0, r =>
            {
                asking = false;
                if (r.hasError) return;
                TakeBounds(r.GetData<ushort>().ToArray(), nx, ny, nz, floor, at);
            });
        }

        /// <summary>
        /// (p196) A held answer to AskDensest: copied out on the frame it comes back (its data lasts no longer), and taken
        /// HeldFrames frames after it was asked, waited for then if it has not come (called every frame for every window).
        /// </summary>
        public void TakeHeldBounds()
        {
            if (heldFrame < 0) return;
            if (heldData == null && !heldBad && held.done) CopyHeld();
            if (UnityEngine.Time.frameCount < heldFrame + HeldFrames) return;
            if (heldData == null && !heldBad) { held.WaitForCompletion(); CopyHeld(); }
            heldFrame = -1;
            asking = false;
            if (heldData != null) TakeBounds(heldData, heldNx, heldNy, heldNz, heldFloor, heldAt);
            heldData = null;
        }

        void CopyHeld()
        {
            try { if (held.hasError) heldBad = true; else heldData = held.GetData<ushort>().ToArray(); }
            catch (System.Exception) { heldBad = true; }      // (its data gone: a frame it came back on was not seen here)
        }

        void TakeBounds(ushort[] d, int nx, int ny, int nz, int floor, Vector3 at)
        {
            {
                float most = 0f;
                var lo = new Vector3(1f, 1f, 1f); var hi = Vector3.zero;
                int[] n = { nx, ny, nz };
                bool fits = nx <= 16 && ny <= 16 && nz <= 16;
                for (int i = 0; i < 16 && 4 * i + 2 < d.Length; i++)
                    for (int a = 0; a < 3; a++)
                    {
                        float e = Mathf.HalfToFloat(d[4 * i + a]);
                        most = Mathf.Max(most, e);
                        if (e > 1e-6f && i < n[a]) { lo[a] = Mathf.Min(lo[a], (i - 1f) / n[a]); hi[a] = Mathf.Max(hi[a], (i + 2f) / n[a]); }
                    }
                Densest = most;
                if (!fits || most <= 1e-6f) { BoundsLo = Vector3.zero; BoundsHi = Vector3.one; }
                else { BoundsLo = Vector3.Max(lo, Vector3.zero); BoundsHi = Vector3.Min(hi, Vector3.one); }
                // (p154: the slabs themselves, the spare slab taken off again)
                var tlo = Vector3.zero; var thi = Vector3.one;
                if (fits && most > 1e-6f) for (int a = 0; a < 3; a++) { tlo[a] = Mathf.Clamp01(lo[a] + 1f / n[a]); thi[a] = Mathf.Clamp01(hi[a] - 1f / n[a]); }
                TightLo = tlo; TightHi = thi; BoundsAt = at; BoundsKnown = fits;
                var clo = Vector3.zero; var chi = Vector3.one;
                if (fits && most > 1e-6f)
                    for (int a = 0; a < 3; a++)
                    {
                        clo[a] = 1f; chi[a] = 0f;
                        for (int i = 0; i < n[a] && 4 * i + 2 < d.Length; i++)
                            if (Mathf.HalfToFloat(d[4 * i + a]) > Mathf.Max(1e-6f, 0.05f * most)) { clo[a] = Mathf.Min(clo[a], (float)i / n[a]); chi[a] = Mathf.Max(chi[a], (i + 1f) / n[a]); }
                        if (chi[a] <= clo[a]) { clo[a] = tlo[a]; chi[a] = thi[a]; }
                    }
                CloudLo = clo; CloudHi = chi;
                var zlo = new Vector3(0.5f, 0.5f, 0.5f); var zhi = zlo;
                if (fits)
                    for (int a = 0; a < 3; a++)
                        for (int i = 0; i < n[a] && 4 * i + 2 < d.Length; i++)
                            if (Mathf.HalfToFloat(d[4 * i + a]) > 8e-4f) { zlo[a] = Mathf.Min(zlo[a], (float)i / n[a]); zhi[a] = Mathf.Max(zhi[a], (i + 1f) / n[a]); }
                HazeLo = zlo; HazeHi = zhi;
                // (p154b: the x and z slabs counted from the floor slab up, texels 16 to 31)
                var alo = new Vector3(1f, 0f, 1f); var ahi = new Vector3(0f, 1f, 0f);
                bool any = false;
                for (int i = 0; i < 16 && 4 * (16 + i) + 2 < d.Length; i++)
                {
                    float ex = Mathf.HalfToFloat(d[4 * (16 + i)]), ez = Mathf.HalfToFloat(d[4 * (16 + i) + 2]);
                    if (ex > 1e-6f && i < nx) { any = true; alo.x = Mathf.Min(alo.x, (float)i / nx); ahi.x = Mathf.Max(ahi.x, (i + 1f) / nx); }
                    if (ez > 1e-6f && i < nz) { any = true; alo.z = Mathf.Min(alo.z, (float)i / nz); ahi.z = Mathf.Max(ahi.z, (i + 1f) / nz); }
                }
                AboveAny = fits && any;
                if (AboveAny) { AboveLo = alo; AboveHi = ahi; } else { AboveLo = Vector3.zero; AboveHi = Vector3.one; }
                AboveFloor = floor;
                SlabsX = nx; SlabsY = ny; SlabsZ = nz;
            }
        }

        // ---- the light the window's fire sends into the game's scene (p97, 2026-12-04) ----
        /// <summary>
        /// The light what glows in this window sends out into the game's scene, as last measured (glow.comp, from the
        /// solve's own emission, a few frames behind): its intensity averaged over the ways it goes (cd, linear RGB),
        /// and the luminance-weighted middle of where it comes from (metres from the window's low corner). GlowGot is
        /// the frame (Time.frameCount) the answer came back, -1 before the first. A blast's lamp is set from it
        /// (Lights.cs): until then a formula for a fireball in air set it, and on Duna it lit the ground for ten seconds
        /// after the fire drawn had gone out.
        /// </summary>
        public Vector3 Glow, GlowAt;
        public int GlowGot = -1;
        /// <summary>(session 613) The light its lamp was last given, when (the game's seconds) and from where (as GlowAt): it falls no faster, and
        /// goes to a new place no faster, than over GlowHold (Lights.cs).</summary>
        public float GlowShownAt = -1f;
        public Vector3 GlowShown, GlowShownWays, GlowPlace;
        /// <summary>(p199) The light the lamp sends each way: the luminance (cd) of what goes straight down, 45 degrees
        /// down (the mean of the four ways round) and level (the mean of the four); and for the log what goes up and the
        /// six ways' mean (p97's lamp, cd, linear RGB). With Tune.GlowWays 1 the lamp is as bright as the greatest of the
        /// three that light the ground, in Glow, and stands where the light 45 degrees down and level comes from (the two
        /// places weighted by how much goes each way), in GlowAt.</summary>
        public Vector3 GlowMean;
        public float GlowDown, GlowSlope, GlowSide, GlowUp;
        static float Lum(Vector3 v) { return 0.2126f * v.x + 0.7152f * v.y + 0.0722f * v.z; }
        /// <summary>Set to have the next solve measure the glow (one measure on its way back at a time).</summary>
        public bool WantGlow;
        Kernel glow0, glow1;
        Atlas glowG, glowP, glowRow;
        bool glowAsking;

        /// <summary>Right after the solve's setup, while uK and uQe are this frame's (Shift borrows qe).</summary>
        void MeasureGlow()
        {
            WantGlow = false;
            if (glowAsking) return;
            int n = Mathf.Max(lx, Mathf.Max(ly, lz));
            if (glowRow == null)
            {
                glow0 = Take("glow_mode0"); glow1 = Take("glow_mode1");
                // (p199) 2 N x N columns for each of seven ways: the three axes, then the four 45 degrees down
                glowG = new Atlas(2 * n, n, 7, RenderTextureFormat.ARGBFloat, FilterMode.Point);
                glowP = new Atlas(2 * n, n, 7, RenderTextureFormat.ARGBFloat, FilterMode.Point);
                glowRow = new Atlas(28 * n, 1, 1, RenderTextureFormat.ARGBFloat, FilterMode.Point);
            }
            bool ways = Tune.GlowWays > 0.5f;
            glow0.Tex("uK", k).Tex("uQe", qe).I3("uDN", lx, ly, lz).F("uDH", dh).F("uWays", ways ? 1f : 0f).Run(glowG, glowP);
            glow1.Tex("uG", glowG).Tex("uP", glowP).I("uN", n).Run(glowRow);
            glowAsking = true;
            float cell = dh;
            UnityEngine.Rendering.AsyncGPUReadback.Request(glowRow.Tex, 0, r =>
            {
                glowAsking = false;
                if (r.hasError) return;
                var d = r.GetData<float>();
                // per way (0 = x, 1 = y, up, 2 = z, both ends; 3 to 6 the four 45 degrees down): the light, the luminance
                // out of the low end, and the places' sums and weights
                var S = new Vector3[7]; var P = new Vector3[7]; var lo = new float[7]; var w = new float[7];
                int rows = 2 * n;
                for (int i = 0; i < 28 * n && 4 * i + 3 < d.Length; i++)
                {
                    int a = i / (2 * rows);
                    if (i - a * 2 * rows < rows) { S[a] += new Vector3(d[4 * i], d[4 * i + 1], d[4 * i + 2]); lo[a] += d[4 * i + 3]; }
                    else { P[a] += new Vector3(d[4 * i], d[4 * i + 1], d[4 * i + 2]); w[a] += d[4 * i + 3]; }
                }
                // (the six ways summed: their mean is the intensity of a lamp that sends out as much light in all)
                Vector3 mean = (S[0] + S[1] + S[2]) / 6f;
                float all = Lum(mean);
                GlowMean = mean;
                GlowDown = lo[1];
                GlowUp = Mathf.Max(0f, Lum(S[1]) - lo[1]);
                GlowSide = 0.25f * (Lum(S[0]) + Lum(S[2]));
                GlowSlope = 0.25f * (lo[3] + lo[4] + lo[5] + lo[6]);
                float wAll = w[0] + w[1] + w[2], wSlope = w[3] + w[4] + w[5] + w[6];
                float most = Mathf.Max(GlowDown, Mathf.Max(GlowSlope, GlowSide));
                if (!ways || most <= 0f)
                {
                    Glow = mean;
                    if (wAll > 0f) GlowAt = (P[0] + P[1] + P[2]) / wAll * cell;
                }
                else
                {
                    // (p199) The lamp lights the ground, the pad and the buildings round the blast with what the fire sends
                    // their way: as bright as the greatest of the downward, 45-degree and level measures, the cookie taking
                    // each way down to its own (Lights.cs), coloured as all the light is. It stands where the light that
                    // reaches the ground round the blast comes from, the light between 45 degrees down and level: the
                    // places of the two, weighted by how much goes each way. (The 45-degree light's own place alone is
                    // the burning wreck's at the cloud's foot for a blast's first seconds, session 375: from there a lamp
                    // reaches the ground 150 m off only at a graze, where the fireball's upper part lights it from higher.)
                    Glow = all > 0f ? mean * (most / all) : Vector3.zero;
                    float wLevel = w[0] + w[2];
                    Vector3 atAll = wAll > 0f ? (P[0] + P[1] + P[2]) / wAll * cell : GlowAt;
                    Vector3 atLevel = wLevel > 0f ? (P[0] + P[2]) / wLevel * cell : atAll;
                    Vector3 atSlope = wSlope > 0f ? (P[3] + P[4] + P[5] + P[6]) / wSlope * cell : atLevel;
                    float toward = GlowSlope + GlowSide;
                    GlowAt = toward > 0f ? (atSlope * GlowSlope + atLevel * GlowSide) / toward : atAll;
                }
                GlowGot = UnityEngine.Time.frameCount;
            });
        }

        static Texture2D statTex;
        /// <summary>
        /// For the test log: the optical volume read back from the graphics card. Greatest extinction (1/m) and the
        /// volume (m3) of cells whose extinction is over 0.05/m (visible haze) and over 0.5/m (opaque within metres).
        /// Slow (a whole volume comes back): for pictures taken by a test, not for every frame.
        /// </summary>
        public void Stats(out float max, out float hazy, out float dense)
        {
            max = 0f; hazy = 0f; dense = 0f;
            int w = o.Width, h = o.Height;
            if (statTex == null || statTex.width != w || statTex.height != h)
            {
                if (statTex != null) UnityEngine.Object.Destroy(statTex);
                statTex = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true);
            }
            var old = RenderTexture.active;
            RenderTexture.active = o.Tex;
            statTex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = old;
            var px = statTex.GetRawTextureData<float>();
            int nHazy = 0, nDense = 0;
            for (int i = 0; i < px.Length; i += 4)
            {
                float e = px[i];
                if (e > max) max = e;
                if (e > 0.05f) nHazy++;
                if (e > 0.5f) nDense++;
            }
            float cell = hf * hf * hf;
            hazy = nHazy * cell; dense = nDense * cell;
        }

        // ---- values that cannot be (Tune.Probe) ----
        /// <summary>
        /// This window's volumes read back without waiting, and what in them cannot be told to the log: not a number,
        /// infinite, below nothing where nothing is the least, a temperature under absolute zero. For the navy blots that
        /// stood in the low level's smoke for one frame (2026-12-03). <paramref name="who"/> names the window in the log;
        /// <paramref name="frame"/> is the frame's number in a film's table (SmokeFlight.Frames).
        /// </summary>
        public void Probe(string who, int frame)
        {
            ProbeOne(who, frame, "O", o, 0x7, float.NegativeInfinity);        // extinction, absorption, dust (the heat may be below)
            ProbeOne(who, frame, "Lv", lv, 0x7, float.NegativeInfinity);       // the sun's depth, three ways
            ProbeOne(who, frame, "K", k, 0xF, float.NegativeInfinity);         // absorption per colour, and sigma_tr
            ProbeOne(who, frame, "phi", phi[0], 0x7, float.NegativeInfinity);  // the scattered light
            ProbeOne(who, frame, "PS", ps[0], 0xF, float.NegativeInfinity);    // the surface's light, log(1 + x), and its cap
            ProbeOne(who, frame, "PJ", pj[0], 0x7, float.NegativeInfinity);    // the surface's flux, log(1 + x)
            ProbeOne(who, frame, "PN", pn[0], 0x0, float.NegativeInfinity);    // the surface's normal
            ProbeOne(who, frame, "Q", q, 0x8, float.NegativeInfinity);         // the light's source, and the share sent straight back
            ProbeOne(who, frame, "keep", keep, 0x7, float.NegativeInfinity);
            ProbeOne(who, frame, "PL", pl, 0x0, float.NegativeInfinity);       // the flames' light
            ProbeOne(who, frame, "A", sim.A, 0x6, -0.9f * sim.TAmb);           // heat (above absolute zero), fuel, burnt gas
            ProbeOne(who, frame, "B", sim.B, 0x0, float.NegativeInfinity);
        }
        public static int ProbeAsked, ProbeBad;              // readbacks asked for, and those that found something, since the start
        static int probeLines, probeSecond = -1;
        void ProbeOne(string who, int frame, string what, Atlas a, int nonNeg, float floorX)
        {
            if (a == null || a.Tex == null || !a.Tex.IsCreated()) return;
            bool half = a.Format == RenderTextureFormat.ARGBHalf;
            if (!half && a.Format != RenderTextureFormat.ARGBFloat) return;
            int X = a.X, Y = a.Y, Z = a.Z, tiles = a.Tiles, width = a.Width;
            ProbeAsked++;
            float jumpFloor = Tune.Probe < 1.5f ? 0f : what == "O" ? 0.5f / hf : what == "Lv" ? 2f : what == "PS" ? 0.3f : 0f;
            string jumpKey = who + "/" + what;
            Vector3 jumpAt = sim.Origin;
            float jumpCell = sim.Mx * hf / Mathf.Max(1, X);           // this volume's cell, metres
            UnityEngine.Rendering.AsyncGPUReadback.Request(a.Tex, 0, r =>
            {
                if (r.hasError) return;
                int n = r.width * r.height;
                int[] bad = new int[4], neg = new int[4];
                float[] least = { 0f, 0f, 0f, 0f }, most = { 0f, 0f, 0f, 0f };
                int under = 0, first = -1;
                float leastX = float.PositiveInfinity;
                Unity.Collections.NativeArray<ushort> dh = default(Unity.Collections.NativeArray<ushort>);
                Unity.Collections.NativeArray<float> df = default(Unity.Collections.NativeArray<float>);
                if (half) dh = r.GetData<ushort>(); else df = r.GetData<float>();
                for (int i = 0; i < n; i++)
                {
                    int px = i % width, py = i / width;
                    if ((py / Y) * tiles + px / X >= Z) continue;            // a tile past the last slice
                    bool hit = false;
                    for (int ch = 0; ch < 4; ch++)
                    {
                        float v;
                        if (half)
                        {
                            ushort bits = dh[4 * i + ch];
                            if ((bits & 0x7C00) == 0x7C00) { bad[ch]++; hit = true; continue; }
                            if ((bits & 0x8000) == 0 && ch != 0) { if (bits > 0x7000) { v = Mathf.HalfToFloat(bits); if (v > most[ch]) most[ch] = v; } continue; }
                            v = Mathf.HalfToFloat(bits);
                        }
                        else
                        {
                            v = df[4 * i + ch];
                            if (float.IsNaN(v) || float.IsInfinity(v)) { bad[ch]++; hit = true; continue; }
                        }
                        if (v > most[ch]) most[ch] = v;
                        if (v < least[ch]) least[ch] = v;
                        if (((nonNeg >> ch) & 1) != 0 && v < -1e-6f) { neg[ch]++; hit = true; }
                        if (ch == 0 && v < floorX) { under++; hit = true; }
                        if (ch == 0 && v < leastX) leastX = v;
                    }
                    if (hit && first < 0) first = i;
                }
                if (jumpFloor > 0f) Jumps(who, frame, what, jumpKey, jumpAt, jumpFloor, jumpCell, half, dh, df, n, width, X, Y, Z, tiles);
                if (first < 0) return;
                ProbeBad++;
                int sec = Mathf.FloorToInt(UnityEngine.Time.unscaledTime);
                if (sec != probeSecond) { probeSecond = sec; probeLines = 0; }
                if (++probeLines > 120) return;
                int fx = first % width, fy = first / width;
                int cx = fx % X, cy = fy % Y, cz = (fy / Y) * tiles + fx / X;
                var sb = new System.Text.StringBuilder("[SmokeLab] probe f");
                sb.Append(frame).Append(' ').Append(who).Append(' ').Append(what).Append(':');
                for (int ch = 0; ch < 4; ch++)
                    if (bad[ch] > 0 || neg[ch] > 0) sb.Append(" ch").Append(ch).Append(' ').Append(bad[ch]).Append(" not finite, ").Append(neg[ch]).Append(" below 0 (least ").Append(least[ch].ToString("G4")).Append(')');
                if (under > 0) sb.Append(" ").Append(under).Append(" under ").Append(floorX.ToString("F0")).Append(" (least ").Append(leastX.ToString("F0")).Append(')');
                sb.Append("; most ").Append(most[0].ToString("G4")).Append(' ').Append(most[1].ToString("G4")).Append(' ').Append(most[2].ToString("G4")).Append(' ').Append(most[3].ToString("G4"));
                sb.Append("; first at cell ").Append(cx).Append(' ').Append(cy).Append(' ').Append(cz).Append(" of ").Append(X).Append(' ').Append(Y).Append(' ').Append(Z).Append(": ");
                for (int ch = 0; ch < 4; ch++) sb.Append(ch > 0 ? " " : "").Append((half ? Mathf.HalfToFloat(dh[4 * first + ch]) : df[4 * first + ch]).ToString("G4"));
                Debug.Log(sb.ToString());
            });
        }

        // (Tune.Probe 2: each window's last reading of O, Lv and PS, channel 0, and where the window stood)
        static readonly System.Collections.Generic.Dictionary<string, float[]> jumpWas = new System.Collections.Generic.Dictionary<string, float[]>();
        static readonly System.Collections.Generic.Dictionary<string, Vector3> jumpWasAt = new System.Collections.Generic.Dictionary<string, Vector3>();
        static void Jumps(string who, int frame, string what, string key, Vector3 at, float floor, float cell, bool half,
                          Unity.Collections.NativeArray<ushort> dh, Unity.Collections.NativeArray<float> df, int n, int width, int X, int Y, int Z, int tiles)
        {
            float[] was;
            Vector3 wasAt = at;
            bool known = jumpWas.TryGetValue(key, out was) && was.Length == n && jumpWasAt.TryGetValue(key, out wasAt);
            // (a window that moved by whole cells since the last reading: each cell against the one that stood where it
            // stands now. Until 2026-12-04 a window that had moved was not compared, and the blots come with moves, p80)
            Vector3 dc = (at - wasAt) / Mathf.Max(cell, 1e-6f);
            var sh = new Vector3Int(Mathf.RoundToInt(dc.x), Mathf.RoundToInt(dc.y), Mathf.RoundToInt(dc.z));
            bool same = known && (dc - (Vector3)sh).sqrMagnitude < 1e-4f;
            var now = new float[n];
            int up = 0, down = 0, upAt = -1, downAt = -1;
            float upBy = 0f, downBy = 0f, upFrom = 0f, downFrom = 0f;     // (the reading each was compared with, p87b)
            for (int i = 0; i < n; i++)
            {
                int px = i % width, py = i / width;
                if ((py / Y) * tiles + px / X >= Z) continue;
                float v = half ? Mathf.HalfToFloat(dh[4 * i]) : df[4 * i];
                if (float.IsNaN(v) || float.IsInfinity(v)) v = 0f;
                now[i] = v;
                if (!same) continue;
                float p;
                if (sh == Vector3Int.zero) p = was[i];
                else
                {
                    int qx = px % X + sh.x, qy = py % Y + sh.y, qz = (py / Y) * tiles + px / X + sh.z;
                    if (qx < 0 || qy < 0 || qz < 0 || qx >= X || qy >= Y || qz >= Z) continue;
                    p = was[((qz / tiles) * Y + qy) * width + (qz % tiles) * X + qx];
                }
                if (v > Tune.ProbeJump * p + floor) { up++; if (v - p > upBy) { upBy = v - p; upAt = i; upFrom = p; } }
                else if (p > Tune.ProbeJump * v + floor) { down++; if (p - v > downBy) { downBy = p - v; downAt = i; downFrom = p; } }
            }
            jumpWas[key] = now; jumpWasAt[key] = at;
            if (up + down == 0) return;
            int sec = Mathf.FloorToInt(UnityEngine.Time.unscaledTime);
            if (sec != probeSecond) { probeSecond = sec; probeLines = 0; }
            if (++probeLines > 120) return;
            var sb = new System.Text.StringBuilder("[SmokeLab] jump f");
            sb.Append(frame).Append(' ').Append(who).Append(' ').Append(what).Append(':');
            if (sh != Vector3Int.zero) sb.Append(" (moved ").Append(sh.x).Append(' ').Append(sh.y).Append(' ').Append(sh.z).Append(')');
            JumpPart(sb, up, "up", upAt, upFrom, now, width, X, Y, tiles);
            sb.Append(',');
            JumpPart(sb, down, "down", downAt, downFrom, now, width, X, Y, tiles);
            Debug.Log(sb.ToString());
        }
        static void JumpPart(System.Text.StringBuilder sb, int count, string how, int at, float from, float[] now, int width, int X, int Y, int tiles)
        {
            sb.Append(' ').Append(count).Append(' ').Append(how);
            if (at < 0) return;
            int fx = at % width, fy = at / width;
            sb.Append(" (most ").Append(from.ToString("G4")).Append(" to ").Append(now[at].ToString("G4"))
              .Append(" at cell ").Append(fx % X).Append(' ').Append(fy % Y).Append(' ').Append((fy / Y) * tiles + fx / X).Append(')');
        }

        public void Release()
        {
            Atlas.GiveBack(lentLv);
            foreach (var t in new[] { o, lv, k, mx, phi[0], ps[0], pj[0], pn[0] }) t.Release();
            if (lends) { Atlas.GiveBack(lentQ); Atlas.GiveBack(lentKeep); Atlas.GiveBack(lentSecond); Atlas.GiveBack(lentSecondN); }
            else foreach (var t in new[] { q, qs, qe, keep, ga, pl, phi[1], ps[1], pj[1], pn[1] }) t.Release();
            UnityEngine.Object.Destroy(bb);
            if (boundsRow != null) boundsRow.Release();
            if (glowRow != null) { glowG.Release(); glowP.Release(); glowRow.Release(); glowRow = null; }
            if (was != null)
            {
                if (lentWas != null) { Atlas.GiveBack(lentWas); lentWas = null; } else was.Release();
                dlt.Release(); was = dlt = null;
            }
            FreeLevels();
            kernels.Give(kernelsMine);
        }
    }
}
