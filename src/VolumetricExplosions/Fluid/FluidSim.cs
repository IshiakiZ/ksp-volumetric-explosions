using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>A source of exhaust or of a blast, in the window's own metres (see proto/shaders/emit.glsl).</summary>
    public sealed class Emitter
    {
        public bool On = true;
        public Vector3 Pos, Dir = Vector3.down;
        public float Radius = 1f, Length, Speed, Spread, Rate = 60f, Volume;
        public float T, Fuel, Prod, Vapor;                 // temperature excess K, fuel and products fractions, vapour excess g/kg
        public float Soot, White, Water, Dust;             // g per kg of gas
        public float VNoise, SNoise, NFreq = 0.3f, NRate = 2f;
        public float Made;                                 // m3/s of gas a made source was told to make (FluidSim.MakeJet)
        public float Fan;                                  // (p166, a cone only) how far across its gas leaves at its sideways rim for 1 along (emit.glsl uEmFan; 0 = none)
        public float Grad;                                 // (p169e, a cone only) its push growing along it, m/s a metre from Speed at its root (emit.glsl uEmFan.y; 0 = none)
        public float Rag;                                  // ((0.14.4), a landed jet's disc and a blast's ball) how far its rim goes out in tongues or lobes, of its radius (emit.glsl uEmFan.z; 0 = round)
        public float Seed;                                 // (a ball's lobes, which way they go: 0 to 64)
        public Vector3 Carry;                              // (a sphere only, p126) the speed it holds its gas at besides its own outward one: a blast's wreck's
    }

    /// <summary>
    /// The fluid solver of proto/sim.py, run through the fragment-shader kernels: staggered velocity grid, variable
    /// density, multigrid pressure, combustion, steam, synthetic sub-grid turbulence. One instance is one window of air.
    /// </summary>
    public sealed class FluidSim
    {
        public readonly int Nx, Ny, Nz, R, Mx, My, Mz;
        public readonly float H;
        public float RhoAmb = 1.2f, TAmb = 293f, Grav = 9.81f, QvAmb = 10.3f, Time;
        /// <summary>((0.14.4)) How many times thinner the air is than the ground's on Kerbin (1 there and in thicker air). What is said of a load of dust by the
        /// cubic metre (how much of it is fine enough to be seen, how much hangs) is that many times more to the kilogram of such air.</summary>
        public float Thin { get { return Tune.LooseGround > 0.5f ? Mathf.Pow(Mathf.Clamp(1.2f / Mathf.Max(RhoAmb, 1e-3f), 1f, 40f), 0.7f) : 1f; } }
        public bool Ground = true;                         // false for a window in the air (all six sides open)
        public Vector3 Origin;                             // the window's low corner, in its host's metres (moves in whole cells)
        public float FloorY;                               // the lowest the low corner may go: where the window stands on the ground
        int shX, shY, shZ;                                 // the move still to be applied, cells (the next step's advection does it)
        float dtPrev;                                      // the length of the last step (cons.comp makes room for its burning)
        // chemistry (defaults as the prototype's)
        public float IgnT = 700f, BurnRate = 12f, Stoich = 15f, Heat = 33000f, SootYield = 60f, Cool = 60f, CoolMin = 1f, CoolNet = 0f,
                     Evap = 0f, SootOx = 0.5f, Pres = 101325f, WaterYield = 1300f, Moist = 1f;
        // Seg > 0: a cell's own gas (all that is not fresh air) burns, glows and cools at its own temperature while it
        // still holds that share of fuel (react.comp, optical.comp). Cons: smoke is carried per volume, so that mixing
        // conserves mass and heat (cons.comp, advect_scalar.comp).
        public float Seg = 0f, SegMax = 2600f;
        public bool Cons;
        // the rest of the flame model (react.comp): fuel share at which a flame counts as near, the excess air flame gas
        // carries, 1 = flame gas loses heat as a surface, how much faster soot burns out in flame gas, the thickness
        // of a flame's soot sheets (m), how strongly a fire's own gas absorbs heat radiation (1/m at the air's density)
        public float SegFuel = 0.003f, SegAir = 0.5f, Rad = 1f, SootOxOwn = 60f, Clump = 1.5f, Kgas = 0.25f;
        public float BrCap = 1500f;                         // (p104) brands.comp uBrCap: the most a fragment's or a puff's heat makes a cell over the air, K
        public float BrCold = 60f;                          // (p169) brands.comp uBrCold: the most a puff that takes heat makes a cell under the air, K
        public float OwnNear = 0f, OwnTrue = 0f;            // (p105) react.comp uOwnNear, uOwnTrue: optical.comp's gates on the own-gas rule (0 = as before)
        // (p137b, set for a blast's windows by Window.SetSources) react.comp, optical.comp, coarsen.comp uOwnBurnt: how far
        // a fire's gas with no fuel left counts as flame gas; react.comp uBallR: the radius of the fireball whose fire gas
        // loses its heat as a stirred black sphere's does, m (0 = none)
        public float OwnBurnt = 0f, BallR = 0f;
        // (p154, a nuclear cloud's windows, Window.UpdateFrame; 0 elsewhere) react.comp's air whose state goes with height:
        // how fast its potential temperature grows (K/m), its temperature falls (K/m), its pressure (1/m, as a share) and its
        // water (1/m) fall with height, and the height over the window's floor its own state (TAmb, Pres, QvAmb) is that of, m
        public float Strat = 0f, Lapse = 0f, InvHs = 0f, QvDecay = 0f, ZRef = 0f;
        int seed;                                           // (react.comp's uSeed: one more every step)
        public Vector4 Kir = new Vector4(2.7f, 0.02f, 0.13f, 0.1f);       // absorption of heat radiation, m2/g: soot, white, water, dust
        // Air entering through an open side pays Bernoulli's inlet loss (forces.comp); without it a jet that has once
        // reached a window's open side keeps pouring in after its source has gone (WindAmb: the steady wind outside).
        public bool Inlet = true;
        public Vector3 WindAmb;
        /// <summary>
        /// A coarser window around this one, in the same frame: what lies outside this window's sides is read from it
        /// (grid.glsl, uOut), so that wind and smoke come in through an open side as they are out there. Without it a
        /// rocket's trail could not come down into the standing window from above: its smoke piled up in a flat plate
        /// on the window's top face (session 11).
        /// </summary>
        public FluidSim Outer;
        public float Visc = 0.1f;                          // eddy viscosity for the wind: nu = Visc * h * u' (forces.comp; 0 = none)
        // The same eddies' mixing of what the air carries: Mix * h * u' in m2/s (mix.comp; 0 = none, as until 2026-11-30),
        // and the smoke's share of it (1 = mixed as the heat is).
        public float Mix = 0f, MixSmoke = 1f;
        // Only the eddies that are missing mix (sgs.comp): MixTau, the seconds a cell's running mean of its wind looks
        // back; MixSeen, how much of the wind's straying from that mean counts as eddies that are there; MixWind, the
        // wind's own share of the missing eddies' mixing (forces.comp; 0 = heat and smoke only).
        public float MixTau = 1f, MixSeen = 1f, MixWind = 1f;
        const float LenMix = 0.41f, PrMix = 0.7f;
        readonly Atlas[] mean = new Atlas[2];              // [now, last step]: each cell's running mean of its wind, and how far the wind strays
        int lastX, lastY, lastZ;                           // the cells the window moved in the last step (mean[0] is off by that)
        // The strain at which a layer of the lumps' carried coordinates counts for half in the picture (advect_tc.comp,
        // detail.glsl; 0 = a layer counts by its age alone, as until 2026-11-30).
        public float LumpStrain = 0f;
        public bool Lean = true;                           // the smoke's second advection stage is skipped where the first found nothing (advect_scalar.comp)
        /// <summary>(p186, Tune.LeanHeat and LeanVapour) The heat per volume and the water vapour, g/kg, under which the second
        /// stage counts a cell as nothing (advect_scalar.comp uLeanHeat, uLeanVap; 1e-4 and 1e-3 until p186).</summary>
        public static float LeanHeat = 3.5e-4f, LeanVap = 0.02f;
        /// <summary>(p186b, Tune.LeanNear) A cell is handed on unheld only where its six neighbours' first-stage answers are
        /// under the same (advect_scalar.comp uLeanNear): beside smoke, the hold's change the skip drops is not nothing.</summary>
        public static bool LeanNear = true;
        /// <summary>A gauge (Tune.Budget): every window weighs its white smoke three times a step. kg: what it holds now;
        /// the change over react.comp; over the carrying; what the carrying owed (the smoke of gas that react.comp
        /// made or warmed and that did not fit its cell); what came between steps (other windows, a move); and
        /// what this window's made sources were told to give.</summary>
        public static bool Budget;
        /// <summary>Test switches for the smoke's carrying (Tune.TracePieces, Tune.Mac; advect_scalar.comp).</summary>
        public static int Pieces = 1;
        /// <summary>The made-up eddies' strength as the smoke's carrying reads it: spread so many times over each
        /// cell's neighbours (sgs_smooth.comp) and held under so many m/s (0 = no limit, Tune.SgsBlur, Tune.SgsCap).</summary>
        public static int SgsBlur;
        public static float SgsCap;
        /// <summary>((0.14.4), Tune.SgsStay; grid.glsl sgsVel) Whether the made-up eddies' noise stands over the ground, not in the window.</summary>
        public static bool SgsStay;
        Atlas sgsSmA, sgsSmB;
        public static bool Mac = true;
        /// <summary>(p157, Tune.SmokeRound) The smoke's half-float stores rounded by chance (round.glsl); the seed differs every step.</summary>
        public static bool RoundSmoke;
        /// <summary>(p228, Tune.RoundShare) The smoke's stores draw one chance for the whole window, store by store (round.glsl).</summary>
        public static bool RoundShare;
        public static bool TakeWind = true;                // (Tune.TakeWind) false = TakeFiner takes the smoke alone
        /// <summary>(p157b, Tune.WindRound) The wind's half-float stores rounded by chance, in a window whose wind is in half floats.</summary>
        public static bool RoundWind;
        /// <summary>(p159, Tune.HoldBack) What the carrying's hold made from nothing (MacCormack's ripples under nothing by
        /// a sharp edge, held at nothing) is taken back block by block of 4 x 4 x 4 smoke cells, where it was made
        /// (advect_scalar.comp HOLD, holdsum.comp, react.comp). The four volumes: what the hold changed in each block and
        /// what the block holds, per volume, for fuel and burnt gas and for the four smokes.</summary>
        public static bool HoldBack;
        /// <summary>(p159b, Tune.HoldSigned) With HoldBack, the heat and the water vapour taken back too.</summary>
        public static bool HoldSigned;
        /// <summary>(p205, Tune.HoldSigned 2) The heat and the water vapour taken back toward nothing first: what the hold made
        /// from the cells over nothing, and past them from those under within their room over the block's least; what it lost
        /// to those under (react.comp holdTo, holdsum.comp's fifth and sixth volumes). Read from Tune here, while it is a test.</summary>
        public static bool HoldTo { get { return Tune.HoldSigned > 1.5f; } }
        /// <summary>(p189, Tune.HoldOpen) With HoldBack, each block's sums count its open cells alone: react.comp puts copies
        /// in the solid ones and scales only the open ones (holdsum.comp uHoldOpen).</summary>
        public static bool HoldOpen = true;
        /// <summary>(p195, Tune.MadeRoom, on by default) cons.comp moves a made source's room inside the wind cell as the
        /// warming's (uMadeRoom).</summary>
        public static bool MadeRoom = true;
        /// <summary>(2026-12-08, Tune.VCycles, a test) The pressure solve's V-cycles a step, as Window.Step asks.</summary>
        public static int VCycles = 2;
        /// <summary>(p172h, Tune.MacEdge) The carrying's second stage reads the first stage's answer at its forward point
        /// held inside the last cell centres (advect_scalar.comp uMacEdge).</summary>
        public static bool MacEdge;
        Atlas holdDA, holdDB, holdPA, holdPB, holdPC, holdPD;

        // ---- (session 613, Tune.Busy) Which blocks of eight smoke cells a side the smoke's own passes must work on ----
        readonly Kernel busyK, busyWideK;                  // (null with a bundle packed before them)
        Kernel busyCheckK;
        Atlas busy0, busy1, busyReach, busyMostA, busyMostB;
        Atlas[] holdOuts;
        int busyX, busyY, busyZ;
        bool busyMade;                                     // (busy1 is this window's as of its last step, in the place it stood in then)
        /// <summary>How damp the air is, of what it can hold (0 to 1).</summary>
        public float Humid = 0.65f;
        /// <summary>(Tune.BusyCheck, a test) The steps looked at, and the most that a block left alone would have come to hold in one: soot, white, dust (g/kg), heat (K), fuel or burnt gas, damp (g/kg).</summary>
        public static int BusyChecked;
        public static readonly float[] BusyMissed = new float[6];
        static long busyBlocks, busyOf, busyCarry, busyBurn, busyMadeIn;
        public static string BusySays()
        {
            if (BusyChecked == 0) return "";
            string s = " blocks looked at in " + BusyChecked + " steps: " + (100.0 * busyBlocks / Math.Max(busyOf, 1)).ToString("F0") + " % worked on whole; of the cells " + (12.5 * busyCarry / Math.Max(busyOf, 1)).ToString("F1") + " % carried and " + (12.5 * busyBurn / Math.Max(busyOf, 1)).ToString("F1") + " % burned and mixed (something made in " + (100.0 * busyMadeIn / Math.Max(busyOf, 1)).ToString("F1") + " % of the blocks); the most in the others: soot " + BusyMissed[0].ToString("G3") + ", white " + BusyMissed[1].ToString("G3")
                + ", dust " + BusyMissed[2].ToString("G3") + " g/kg, heat " + BusyMissed[3].ToString("G3") + " K, fuel or burnt gas " + BusyMissed[4].ToString("G3") + ", damp " + BusyMissed[5].ToString("G3") + " g/kg";
            BusyChecked = 0; busyBlocks = busyOf = busyCarry = busyBurn = busyMadeIn = 0; for (int i = 0; i < 6; i++) BusyMissed[i] = 0f;
            return s;
        }

        /// <summary>Every cell is worked on, whatever is in it: for the graphics card's test step (SmokeFlight.CardTiming), whose window is empty.</summary>
        public bool Whole;

        /// <summary>
        /// The map for the step about to be made, from what the window holds before it: each block with anything in it or about to be made in it, those round it, and
        /// those further off that the air may reach. False if every cell is to be worked on: a blast at sea, whose spray is laid anywhere.
        /// </summary>
        bool FindBusy(float dt, int emitters, bool sprayOn, Atlas eddies)
        {
            busyMade = false;
            if (Whole || busyK == null || Tune.Busy < 0.5f && Tune.BusyCheck < 0.5f || !Cons || sprayOn || SprayAt.w > 0f) return false;
            if (busy0 == null)
            {
                busyX = (Mx + 7) / 8; busyY = (My + 7) / 8; busyZ = (Mz + 7) / 8;
                busy0 = new Atlas(busyX, busyY, busyZ, RenderTextureFormat.ARGBFloat, FilterMode.Point);
                busyReach = new Atlas(busyX, busyY, busyZ, RenderTextureFormat.RGHalf, FilterMode.Point);
                busy1 = new Atlas(busyX, busyY, busyZ, RenderTextureFormat.RGHalf, FilterMode.Point);
            }
            var o = Outer; bool known = o != null && o.busyMade;
            float so = o != null ? o.H / o.R : 1f;
            Vector3 lies = o != null ? o.Origin - new Vector3(o.shX, o.shY, o.shZ) * o.H : Vector3.zero;
            float s1 = Mathf.Max(Tune.BusySmoke, 1e-7f);
            Emit(Common(busyK, dt, true), emitters).I3("uM", Mx, My, Mz).I3("uBN", busyX, busyY, busyZ).Tex("uA", a[0]).Tex("uB", b[0]).Tex("uVel", vel[0]).Tex("uSolid", solid)
                .V("uLeastA", new Vector4(Tune.BusyHeat, 1e-6f, 1e-6f, Tune.BusyDamp)).V("uLeastB", new Vector4(s1, 3f * s1, 3f * s1, 10f * s1))
                .F("uLiftSees", Humid > 0.88f ? 0.3f : 0f).V("uRaise", Raise).Tex("uEddy", eddies).V("uEddyMost", new Vector4(SgsGain, SgsCap))
                .I("uOut", o != null ? 1 : 0).F("uOutBusyOn", known ? 1f : 0f).Tex("uOutBusy", known ? o.busy1 : busy1)
                .I3("uOutBN", known ? o.busyX : 1, known ? o.busyY : 1, known ? o.busyZ : 1).V("uOutBAt", (Origin - lies) / (8f * so)).F("uOutBScale", H / R / so)
                .Run(busy0, busyReach);
            // (the margins are reckoned for smoke cells half as wide as the wind's: R 2, as every window has)
            busyWideK.I3("uBN", busyX, busyY, busyZ).Tex("uBusy0", busy0).Tex("uReach", busyReach).F("uTight", Tune.BusyTight > 0.5f && R == 2 ? 1f : 0f).F("uMixes", Mix > 0f ? 1f : 0f).Run(busy1);
            busyMade = true;
            return Tune.BusyCheck < 0.5f && react.Blocks && consK.Blocks;
        }

        void CheckBusy()
        {
            if (busyCheckK == null) busyCheckK = Take(kernelsFrom, "busywide_mode1");
            if (busyMostA == null) { busyMostA = new Atlas(busyX, busyY, busyZ, RenderTextureFormat.ARGBFloat, FilterMode.Point); busyMostB = new Atlas(busyX, busyY, busyZ, RenderTextureFormat.ARGBFloat, FilterMode.Point); }
            busyCheckK.I3("uBN", busyX, busyY, busyZ).I3("uM", Mx, My, Mz).Tex("uBusy0", busy1).Tex("uA", a[0]).Tex("uB", b[0]).Run(busyMostA, busyMostB);
            BusyChecked++;
            busyOf += busyX * busyY * busyZ;
            var pm = ReadAtlas(busy1);
            for (int i = 0; i < pm.Length; i += 4)
            {
                int carry = (int)(pm[i] + 0.5f) & 255, burn = (int)(pm[i + 1] + 0.5f);
                if (burn > 255) busyMadeIn++;
                for (int b = 0; b < 8; b++) { busyCarry += (carry >> b) & 1; busyBurn += (burn >> b) & 1; }
            }
            var pa = ReadAtlas(busyMostA);
            for (int i = 0; i < pa.Length; i += 4) { if (pa[i] < 0f) { busyBlocks++; continue; } BusyMissed[3] = Mathf.Max(BusyMissed[3], pa[i]); BusyMissed[4] = Mathf.Max(BusyMissed[4], pa[i + 1], pa[i + 2]); BusyMissed[5] = Mathf.Max(BusyMissed[5], pa[i + 3]); }
            var pb = ReadAtlas(busyMostB);
            for (int i = 0; i < pb.Length; i += 4) { BusyMissed[0] = Mathf.Max(BusyMissed[0], pb[i]); BusyMissed[1] = Mathf.Max(BusyMissed[1], pb[i + 1], pb[i + 2]); BusyMissed[2] = Mathf.Max(BusyMissed[2], pb[i + 3]); }
        }
        Atlas holdMA, holdTA;          // (p223, Tune.HoldCap: holdsum.comp's oHMA, oHTA)
        readonly bool windHalf;
        static int roundSeed;
        public double BNow, BReact, BCarried, BOwed, BBetween, BGiven, BSolid;
        // (2026-12-08, session 359's one window: with the copies in the ground's cells, what holds is not what the air
        // holds, and HoldBack's take-back is not told apart from the sources) The white smoke the carrying left in the
        // ground's cells over the step's own (react.comp then puts copies there: BSolidCopies, what that changed); what
        // the hold made (the blocks' sums of its changes) and what the blocks' take-back takes of it (each block's made,
        // held to within what the block holds: whole with HoldOpen).
        public double BIntoSolid, BSolidCopies, BHoldMade, BHoldTake;
        /// <summary>(2026-12-08, the books) The white the made sources' shapes held under the land since the window was made,
        /// kg: counted in BGiven, never made (react.comp's solid cells; budget_src.comp).</summary>
        public double BToldLand;
        Kernel budSrcK;
        double solidAt;
        /// <summary>(2026-12-08, the books) Of BIntoSolid and BSolidCopies, the part in solid smoke cells beside open air at
        /// their own height (budget_land.comp): the cells that can read the air's smoke into the land. The rest lie under a
        /// flat floor and read only the copies beside them.</summary>
        public double BIntoSide, BCopiesSide;
        double BSide, sideAt;
        Kernel budLandK;
        // (p89: the same outside the finer windows' boxes, this window's own cells; BHasFine: it had a finer window at
        // its last weighing. Read only while the finer windows stand still: a box that moves moves smoke in and out of
        // the reckoning, into "between".)
        public double BNowU, BReactU, BCarriedU, BBetweenU;
        /// <summary>The passes this window's last step drew (Kernel.Runs; p90), the books' weighing included.</summary>
        public int StepPasses;
        public bool BHasFine;
        double owedPrev;
        bool weighed;
        Atlas bud;
        double[] Weigh(Atlas A, Atlas B, float dt, bool owed)
        {
            if (bud == null) bud = new Atlas(Nx, Ny, Nz, RenderTextureFormat.ARGBFloat, FilterMode.Point);
            int fn = UnityEngine.Time.frameCount - fineFrame <= 2 ? fineN : 0;
            budgetK.I3("uN", Nx, Ny, Nz).F("uTAmb", TAmb).F("uDt", dt).I("uR", R).F("uOwed", owed ? 1f : 0f).Tex("uA", A).Tex("uB", B).Tex("uS", s).Tex("uSolid", solid)
                .I("uFineN", fn).V("uFineLo0", fineLo[0]).V("uFineHi0", fineHi[0]).V("uFineLo1", fineLo[1]).V("uFineHi1", fineHi[1]).Run(bud);
            var px = ReadAtlas(bud);
            double m = 0, o = 0, sol = 0, mu = 0;
            for (int i = 0; i < px.Length; i += 4) { m += px[i]; o += px[i + 1]; sol += px[i + 2]; mu += px[i + 3]; }
            double cell = Math.Pow(H / R, 3) * RhoAmb / 1000.0;       // kg of gas in a smoke cell, over 1000 g/kg
            BSolid = sol * cell;
            // (2026-12-08: of the land's, what lies beside open air at its own height; budget_land.comp)
            if (budLandK == null) budLandK = Take(kernelsFrom, "budget_land");
            budLandK.I3("uN", Nx, Ny, Nz).I("uR", R).F("uTAmb", TAmb).Tex("uA", A).Tex("uB", B).Tex("uSolid", solid).Run(bud);
            var lp = ReadAtlas(bud);
            double side = 0;
            for (int i = 0; i < lp.Length; i += 4) side += lp[i];
            BSide = side * cell;
            BHasFine = fn > 0;
            return new[] { m * cell, o * cell, mu * cell };
        }
        bool mixed;                                        // last step worked the mixing out: this step's react.comp has it to apply
        public bool Ghost = true;                          // smoke comes in through a face from the outer window at any speed (advect_scalar.comp)
        public float FuelW = 0f;                           // the weight of unburnt fuel vapour: 1 - 29 / its grams to the mole (coarsen.comp; Tune.FuelWeight)
        public float Oxy = 1f;                             // the share of the air a fire can burn with: 0 where the air holds no oxygen (react.comp)
        public Vector4 Raise = Vector4.zero;               // ((0.14.4)) the dust the wind lifts off the ground this window stands on (react.comp, uRaise; Window.Loosened)
        public float DustFall = 4000f, DustHang = 2f;      // dust over what hangs (g/kg) falls out, the heavier the load the faster (react.comp; Tune.DustFall)
        public float DropFall = 0f, DropHang = 4f;         // (p169e) a blast at sea's spray over what hangs falls back as rain, as dust does (react.comp; Tune.SeaDropFall): 0 = never
        // (p169e, eighth round, Tune.SeaSpray) a blast at sea's coarse spray where its drops are (react.comp sprayIn; Window.LaySpout): SprayAt.w 0 = none
        public Vector4 SprayAt, SprayUp, SprayAxis, SprayLobe, SprayLoad, SprayFloor;
        public float SpraySeed;
        public Vector4 SprayJet;        // (since session 292) react.comp uSprayJet: w 1 its jets one by one, x how wide, y the least speed, z the gaps up the middle
        public Vector4 Spall;           // (since session 295) react.comp uSpall: w 1 the shock's white disc on the sea, x how wide, m, y how high, m, z its load, g/kg
        public Vector4 SprayGrey;       // (since session 298) react.comp uSprayGrey: x g of soot a g of the coarse spray up its column, y the share of a cell's soot its falling drops take, z its jets' tips thinning over that share of their reach, w (since session 300) only on the ways within that cosine of the middle's (0 = all)
        public Vector4 SprayBillow;     // (since session 300) react.comp uSprayBillow: billows on the spray's face, x their size (a share of the tallest jets' reach, 0 = none), y how far they stand out (of their size), z their least size (smoke cells), w the rim's least depth (a share of the reach)
        public Vector4 SpraySpread;     // (since session 301) react.comp uSpraySpread: x how far its ways have spread out from its middle's,
                                        // radians (0 = none; Window.SetSpray); (since session 303) y the power of a drop's share of the
                                        // tallest jets' reach the spread goes as (0 = alike), z the lobe's room unspread over its room
                                        // spread, w how fast its gaps fill as it spreads (a radian over a jet's own width)
        /// <summary>(p173, Tune.SeaParts) A blast at sea's flying drops in this window's air cells (SprayParts.cs, spraysmooth.comp):
        /// SprayD0 x the light they stop, m2, y the mist they shed, kg/s, z their pull on the air, kg/s, w their water, kg; SprayD1
        /// xyz their push, N. Read by optical.comp, react.comp (the mist) and forces.comp (the drag) while SprayOn, which the drops
        /// set each frame they are laid here (Flight clears it first).</summary>
        public Atlas SprayD0, SprayD1;
        public bool SprayOn;
        /// <summary>(p225, Tune.EarthParts) Those are an explosive's earth: what they shed is the air's dust (react.comp), their light
        /// the earth's (optical.comp).</summary>
        public bool SprayEarth;
        /// <summary>(p225b) Every blast's parcels laid in this window in a round add up: SprayRaw0 and SprayRaw1 hold their
        /// points as laid (SprayParts.Lay: the first blast laid in a round clears them, the others add to them, each smoothing
        /// the sum so far into SprayD0 and SprayD1); the round is Flight's (one a frame, and one before each of the window's
        /// steps); SprayUsers the blasts that have laid here (the last of them to go gives the volumes back).</summary>
        public Atlas SprayRaw0, SprayRaw1;
        public int SprayRound, SprayRoundLaid = -1, SprayUsers;
        public Kernels KernelsFrom { get { return kernelsFrom; } }
        public Vector4 SprayCarry;      // (p172g, Tune.SeaCarry) forces.comp uSprayCarry: x how fast the falling spray carries its air down where its load is whole, 1/s (0 = not), y e^-t/tau of its drops' time, z how fast they fall, m/s, w the load that is whole, g/kg (Window.SetSpray)
        public bool PoolLie = true;                        // a pool that supplies by mass lies on each column's own ground (react.comp uPoolLie)
        public bool SolidFill = true;                      // solid cells keep a copy of the open cell over them (react.comp)
        public bool Impose = true;                         // the outer window's inward wind (read OutFar cells out) is put on the face
        // What is in one smoke cell burns as fast as it mixes: in MixTime times the time buoyancy takes to turn the cell
        // over, sqrt(2 x cell / g) (0: BurnRate times a second whatever the cell, see Tune.MixTime).
        public float MixTime = 0f;
        public bool TopLid = true;                         // the top lets out what the window's wind carries up and lets in only what the outer window sends down (forces.comp)
        // (p161, Tune.FarFaces) the wind through the window's far faces (east, north, top) is kept in w and pushed and
        // projected as the faces inside are (grid.glsl uFar); not with the lid, which keeps the top's wind there
        public bool FarFaces = false;
        bool FarOn => FarFaces && !TopLid;
        public bool GhostV = false;                        // the wind has the outer window as its cell beyond a face (advect_vel.comp), as the smoke has
        public bool JetRamp = false;                      // emit.glsl uEmRamp
        public Vector3 Drift;                             // the window's own speed as it follows, m/s (Follow)
        Vector3 driftPending; float driftAt;
        public bool MassMix = false;                       // the eddies' mixing of the wind by mass (forces.comp uMassMix)
        public float ImposeSoft = 0f;                      // over 0: the outer window's inward wind pushes on the face (Bernoulli) and is not put on it
        public bool ImposeSide = true, ImposeUp = true;    // Impose, for the side faces and for the top and bottom apart
        public bool TopStill;                              // (p160b, Tune.NukeTopStill) the air over the top face taken as still (forces.comp uTopStill)
        public bool ByMass = true;                         // the wind is carried by mass (advect_vel.comp uMass, wind_mass.comp)
        public bool Fresh = true;                          // the cells a moved window did not hold have the outside air's wind (advect_vel.comp uFresh)
        public bool OutTotal = false;                      // (p172e, Tune.FaceTotal) the outer window's wind past a face counted by its total pressure (grid.glsl uOutTotal)
        public float OutPres = 1f;                         // how much of the outer window's pressure slope is put on this window's wind (forces.comp uOutPres)
        public float OutFar = 3f;                          // cells beyond a face at which the outer window's wind is read for the inflow rule
        public int MarginUp = 0;                           // coarse cells under a finer window's top in which this window keeps its own wind (Tune.TakeMarginUp)
        public float MarginOut = 0f;                       // 1 = but takes the finer window's upward wind there where its air leaves (Tune.TakeMarginOut, p171)
        // Vorticity confinement: the swirl the grid smears, put back (vort.comp says how and why). Confine is its eps
        // (0 = none); ConfCap the most it changes the wind in a step, as a share of the speed across a cell at the
        // swirl's size. Set by the window's role every frame (Flight: Tune.Confine, ConfineFine, ConfineOther).
        public float Confine = 0f, ConfCap = 0.2f;
        // The made-up eddies fade out at the joins with other windows over so many of this window's cells (grid.glsl
        // joinFade; Tune.SgsJoinFade; 0 = not at all): at its own faces where an outer window lies beyond, and over and
        // round the finer windows it took from in the last frames (NoteFiner).
        public static float JoinFade;
        readonly Vector3[] fineLo = new Vector3[2], fineHi = new Vector3[2];
        int fineN, fineFrame = -10;
        /// <summary>A finer window's box in this window's cells, as taken from in this frame (Window.TakeFrom).</summary>
        public void NoteFiner(Vector3 lo, Vector3 hi)
        {
            int f = UnityEngine.Time.frameCount;
            if (f != fineFrame) { fineN = 0; fineFrame = f; }
            if (fineN < 2) { fineLo[fineN] = lo; fineHi[fineN] = hi; fineN++; }
        }

        // (p206, Tune.CopySwell, session 408) The boxes of this window's wind cells that hold a copy of a finer window's air
        // until its next step (Window.TakeFrom, TakeAcross): its step leaves them as taken and keeps their copied swelling
        // (react.comp, taken.glsl). Each take of a finer window put that window's unburnt fuel back, and this window's
        // coarser cells burnt it again every step: 29 times the fire's swelling, in a wind of its own (Tune.CopySwell).
        readonly Vector3[] takenLo = new Vector3[3], takenHi = new Vector3[3];
        int takenN;
        /// <summary>(p206) Held boxes that found no room, all told (the log's).</summary>
        public static long TakenDropped;
        /// <summary>(p206) Steps that left a copy of a finer window's air as taken, all told (the log's).</summary>
        public static long TakenSteps;
        /// <summary>(p206) A finer window's box in this window's wind cells, its air taken over this window's own and held
        /// as taken until this window next takes (BeginTaken): one inside a box held already adds nothing, and one holding a
        /// box held takes its place.</summary>
        public void NoteTaken(Vector3 lo, Vector3 hi)
        {
            const float e = 1e-3f;
            for (int i = 0; i < takenN; i++)
                if (lo.x >= takenLo[i].x - e && lo.y >= takenLo[i].y - e && lo.z >= takenLo[i].z - e
                    && hi.x <= takenHi[i].x + e && hi.y <= takenHi[i].y + e && hi.z <= takenHi[i].z + e) return;
            int n = 0;
            for (int i = 0; i < takenN; i++)
            {
                bool within = takenLo[i].x >= lo.x - e && takenLo[i].y >= lo.y - e && takenLo[i].z >= lo.z - e
                              && takenHi[i].x <= hi.x + e && takenHi[i].y <= hi.y + e && takenHi[i].z <= hi.z + e;
                if (!within) { takenLo[n] = takenLo[i]; takenHi[n] = takenHi[i]; n++; }
            }
            takenN = n;
            if (takenN < takenLo.Length) { takenLo[takenN] = lo; takenHi[takenN] = hi; takenN++; }
            else TakenDropped++;
        }
        /// <summary>(p206) The window takes from the others this frame (Flight, by Tune.TakeOnTurn): the boxes it holds are
        /// those its takes now note. Until then it holds the last ones in every step: an outer window that steps every
        /// frame (one with a source in it) takes only on its turn, the copy left in place between.</summary>
        public void BeginTaken() { takenN = 0; seamN = 0; }
        // (p222, Tune.SeamHeld) The seams through which this window took a window of another frame's state at its last takes
        // (Window.TakeBand, TakeAcross with an inset), held as taken in its steps until its next takes as the boxes above are:
        // seamheld.glsl's uSeamX values, each as across.comp's wind take has them.
        struct Seam { public Vector3 At, Ax, Ay, Az, InLo, InHi, BandLo, BandHi; public Vector4 N, F; }
        readonly Seam[] seams = new Seam[3];
        readonly FluidSim[] seamFrom = new FluidSim[3];
        int seamN;
        /// <summary>(p222) Seams that found no room, all told (the log's).</summary>
        public static long SeamsDropped;
        /// <summary>(p222) Steps that held a copy taken through a seam, all told (the log's).</summary>
        public static long SeamSteps;
        /// <summary>(p222, Tune.SeamHeld) This window takes <paramref name="src"/>'s state through a seam this frame, as
        /// TakeAcross with these values does (its wind pass): where it does, that window owns the place and this one holds a
        /// copy, left as taken in its steps until its next takes (seamheld.glsl). One from the same window again takes the
        /// earlier one's place.</summary>
        public void NoteSeam(FluidSim src, Vector3 at, Vector3 ax, Vector3 ay, Vector3 az, Vector3 inLo, Vector3 inHi, bool front, Vector3 bandLo, Vector3 bandHi, bool deep)
        {
            float rw = H / src.H;
            var s = new Seam
            {
                At = at / src.H, Ax = ax * rw, Ay = ay * rw, Az = az * rw, InLo = inLo, InHi = inHi, BandLo = bandLo, BandHi = bandHi,
                N = new Vector4(src.Nx, src.Ny, src.Nz, src.Ny - MarginUp * rw),
                F = new Vector4(front ? 1f : 0f, deep ? 1f : 0f, Ground ? 1f : 0f, src.Ground ? 1f : 0f)
            };
            for (int i = 0; i < seamN; i++) if (seamFrom[i] == src) { seams[i] = s; return; }
            if (seamN < seams.Length) { seams[seamN] = s; seamFrom[seamN] = src; seamN++; }
            else SeamsDropped++;
        }
        static readonly string[][] SeamNames = new string[3][];
        static string[] SeamNamesOf(int i)
        {
            if (SeamNames[i] == null)
            {
                string p = "uSeam" + i;
                SeamNames[i] = new[] { p + "At", p + "Ax", p + "Ay", p + "Az", p + "InLo", p + "InHi", p + "BandLo", p + "BandHi", p + "N", p + "F" };
            }
            return SeamNames[i];
        }
        static readonly string[] TakenLoName = { "uTaken0Lo", "uTaken1Lo", "uTaken2Lo" }, TakenHiName = { "uTaken0Hi", "uTaken1Hi", "uTaken2Hi" };
        /// <summary>(p206) The held boxes for taken.glsl, n of them: each the wind cells wholly inside, whose middles lie
        /// from lo to hi, under the MarginUp cells below the finer window's top in which this window keeps its own wind.</summary>
        Kernel WithTaken(Kernel k, int n, int sn)
        {
            k.I("uTakenN", n);
            // ((p222) and the seams held, n of them)
            k.I("uSeamCount", sn).I("uSeamWhole", Tune.SeamWhole > 0.5f ? 1 : 0);
            for (int i = 0; i < seams.Length; i++)
            {
                var nm = SeamNamesOf(i);
                var s = i < sn ? seams[i] : default(Seam);
                k.V(nm[0], s.At).V(nm[1], s.Ax).V(nm[2], s.Ay).V(nm[3], s.Az).V(nm[4], s.InLo).V(nm[5], s.InHi).V(nm[6], s.BandLo).V(nm[7], s.BandHi).V(nm[8], s.N).V(nm[9], s.F);
            }
            var half = new Vector3(0.5f, 0.5f, 0.5f);
            var e = new Vector3(1e-3f, 1e-3f, 1e-3f);
            for (int i = 0; i < takenLo.Length; i++)
            {
                k.V(TakenLoName[i], i < n ? takenLo[i] + half - e : Vector3.zero);
                k.V(TakenHiName[i], i < n ? takenHi[i] - half - new Vector3(0f, MarginUp, 0f) + e : Vector3.zero);
            }
            return k;
        }
        Atlas vortA, vortF;

        Kernel WithOuter(Kernel k, bool moving, bool smoke = false)
        {
            var o = Outer;
            if (o == null)
            {
                k.I("uOut", 0).Tex("uOutVel", vel[0]).F("uOutTotal", 0f).Tex("uOutP", p[0][0]);
                return smoke ? k.Tex("uOutA", a[0]).Tex("uOutB", b[0]) : k;
            }
            // (the fields about to be read were written before this window's pending move)
            Vector3 was = Origin - (moving ? new Vector3(shX, shY, shZ) * H : Vector3.zero);
            k.I("uOut", 1).Tex("uOutVel", o.vel[0]).I3("uOutN", o.Nx, o.Ny, o.Nz).V("uOutOff", (was - o.Origin) / o.H).F("uOutScale", H / o.H)
             .F("uOutTotal", OutTotal ? 1f : 0f).Tex("uOutP", o.p[0][0]);
            return smoke ? k.Tex("uOutA", o.a[0]).Tex("uOutB", o.b[0]) : k;
        }
        // synthetic sub-grid turbulence
        public float SgsGain = 0f, SgsCs = 0.3f, SgsLmax, SgsRate = 1.5f;
        /// <summary>((0.14.4), Tune.FireSkin; skin.glsl) How hot a fire's face is against its gas, and how fast the air is stirred below its cells (r, m/s).</summary>
        public Atlas Stirred { get { return sgs; } }
        /// <summary>(m/s) The least stirring while a burst blows its ball up: what the strain says of it is a step late, and a fire's first two frames were its darkest (Window.SetSources).</summary>
        public float StirYoung;
        public Vector4 Skin
        {
            get
            {
                if (Tune.FireSkin <= 0f) return Vector4.zero;
                const float Deep = 0.3f;                         // how deep the skin is, m
                return new Vector4(5.67e4f / (RhoAmb * TAmb * 1350f * Tune.FireSkin * Mathf.Pow(Mathf.Min(Deep / H, 1f), 1f / 3f)), Mathf.Max(Tune.FireStir, StirYoung), 4f * H / R, Tune.FireSkinCools > 0.5f ? 1f : 0f);
            }
        }
        public int SgsOct = 2;
        public readonly List<Emitter> Emitters = new List<Emitter>();

        public Atlas Vel { get { return vel[0]; } }

        static Texture2D readTex;
        internal static Unity.Collections.NativeArray<float> ReadAtlas(Atlas a)
        {
            int w = a.Width, h = a.Height;
            if (readTex == null || readTex.width != w || readTex.height != h)
            {
                if (readTex != null) UnityEngine.Object.Destroy(readTex);
                readTex = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true);
            }
            var old = RenderTexture.active;
            RenderTexture.active = a.Tex;
            readTex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = old;
            return readTex.GetRawTextureData<float>();
        }

        /// <summary>
        /// For a test's log, slow (two whole volumes come back from the graphics card): level by level up the window,
        /// white smoke and droplets (kg per metre of height), and the air crossing the level upward and downward
        /// (m3/s). One entry per velocity cell's height; index 0 is the image's first row of each tile, which is the
        /// window's floor or its top depending on how the graphics system lays textures (the floor is the end the
        /// pad's cloud is at).
        /// </summary>
        public void Column(out float[] smoke, out float[] up, out float[] down)
        {
            smoke = new float[Ny]; up = new float[Ny]; down = new float[Ny];
            var pb = ReadAtlas(b[0]);
            int wB = b[0].Width, hB = b[0].Height;
            float hf = H / R, cell = hf * hf * 1.2e-3f;                 // (g/kg) * kg/m3 * m2 = g... per metre of height, in kg
            for (int py = 0; py < hB; py++)
            {
                int y = (py % My) / R;
                float sum = 0f;
                int row = py * wB * 4;
                for (int px = 0; px < wB; px++) sum += pb[row + 4 * px + 1] + pb[row + 4 * px + 2];
                smoke[y] += sum * cell / R;
            }
            var pv = ReadAtlas(vel[0]);
            int wV = vel[0].Width, hV = vel[0].Height;
            for (int py = 0; py < hV; py++)
            {
                int y = py % Ny;
                int row = py * wV * 4;
                for (int px = 0; px < wV; px++)
                {
                    float w = pv[row + 4 * px + 1];
                    if (w > 0f) up[y] += w * H * H; else down[y] += w * H * H;
                }
            }
        }
        /// <summary>
        /// For a test, slow: the whole window written to a file, one record for each cell of the wind's grid, for
        /// ksp/fields.py in the research folder. Twelve integers and floats of heading (cells across, up and along;
        /// the cell in metres; the window's corner; what kind of window and its level; the time), then for each cell,
        /// x fastest, then y, then z: the wind on the cell's low faces (three), white smoke with droplets, soot, dust
        /// (g/kg, the mean over the cell), the heat over the air's (K), and the shares of the gas that are unburnt fuel
        /// and burnt gas, the droplets, the vapour and the wind's fourth number (twelve numbers a cell; the heading's last
        /// word says so in its second byte).
        /// </summary>
        public void Dump(string path, int kind, int level, float time)
        {
            float[] pv = ReadAtlas(vel[0]).ToArray();
            int tv = vel[0].Tiles, wV = vel[0].Width;
            float[] pa = ReadAtlas(a[0]).ToArray();
            int ta = a[0].Tiles, wA = a[0].Width;
            var pb = ReadAtlas(b[0]);
            int tb = b[0].Tiles, wB = b[0].Width;
            int r = a[0].X / Nx;
            using (var f = new System.IO.BinaryWriter(System.IO.File.Create(path)))
            {
                f.Write(Nx); f.Write(Ny); f.Write(Nz); f.Write(r);
                f.Write(H); f.Write(Origin.x); f.Write(Origin.y); f.Write(Origin.z);
                // (the last word: 1 = on the ground, 2 = the far faces kept (p161), and the numbers a cell in its second byte)
                f.Write(kind); f.Write(level); f.Write(time); f.Write((Ground ? 1 : 0) | (FarOn ? 2 : 0) | (12 << 8));
                float inv = 1f / (r * r * r);
                for (int z = 0; z < Nz; z++)
                    for (int y = 0; y < Ny; y++)
                        for (int x = 0; x < Nx; x++)
                        {
                            int iv = 4 * (((z / tv) * Ny + y) * wV + (z % tv) * Nx + x);
                            // (The smoke cells of a wind cell by mass, each by its density as a share of the air's; and
                            // the warmth written is the one that gives the cell the mass they have together. So a sum
                            // of density times what is written, ksp/amounts.py, is the kilograms the window holds.)
                            float white = 0f, soot = 0f, dust = 0f, heat = 0f, fuel = 0f, burnt = 0f, drops = 0f, vapour = 0f, ws = 0f;
                            for (int k = 0; k < r; k++)
                                for (int j = 0; j < r; j++)
                                    for (int i = 0; i < r; i++)
                                    {
                                        int zz = z * r + k;
                                        int ia = 4 * (((zz / ta) * Ny * r + y * r + j) * wA + (zz % ta) * Nx * r + x * r + i);
                                        int ib = 4 * (((zz / tb) * Ny * r + y * r + j) * wB + (zz % tb) * Nx * r + x * r + i);
                                        float wt = TAmb / Mathf.Max(TAmb + pa[ia], 0.25f * TAmb);
                                        ws += wt; fuel += wt * pa[ia + 1]; burnt += wt * pa[ia + 2]; soot += wt * pb[ib]; white += wt * (pb[ib + 1] + pb[ib + 2]); dust += wt * pb[ib + 3];
                                        drops += wt * pb[ib + 2]; vapour += wt * pa[ia + 3];
                                    }
                            f.Write(pv[iv]); f.Write(pv[iv + 1]); f.Write(pv[iv + 2]);
                            inv = 1f / ws; heat = TAmb * (r * r * r) / ws - TAmb;
                            f.Write(white * inv); f.Write(soot * inv); f.Write(dust * inv); f.Write(heat); f.Write(fuel * inv); f.Write(burnt * inv);
                            // (the droplets apart, which the white above holds too, and the vapour over the air's own: ksp/amounts.py)
                            f.Write(drops * inv); f.Write(vapour * inv);
                            // (and the wind's fourth number: with the far faces kept, the far face's own wind where this cell keeps it)
                            f.Write(pv[iv + 3]);
                        }
            }
        }
        public Atlas A { get { return a[0]; } }
        public Atlas B { get { return b[0]; } }
        // texture coordinates carried by the air, for detail finer than the grid (advect_tc.comp): two layers, restarted in turn
        public Atlas TcA { get { return tc0[0]; } }
        public Atlas TcB { get { return tc1[0]; } }
        public const float TcPeriod = 1.2f;                // seconds between a layer's fresh starts
        public float Clock;                                // the host's clock, the same for every window, so their layers restart together
        int lastTurn0 = -1, lastTurn1 = -1;                // the period each layer of carried coordinates last started afresh in
        readonly Atlas[] tc0 = new Atlas[2], tc1 = new Atlas[2];
        Kernel advTc;
        /// <summary>Weight of the first layer at a time on that clock: 0 when it has just started afresh, 1 at mid-life.</summary>
        public static float DetailWeight(float clock) { float ph = Mathf.Repeat(clock / TcPeriod, 1f); return 1f - Mathf.Abs(2f * ph - 1f); }
        /// <summary>(p271, Tune.LumpsYoung) Seconds between a layer's fresh starts in this window now: a young blast's go by its age. A ball that blows itself up
        /// draws the air at its side out several times its width in a second: with a layer 1.2 s old its lumps were thin shells round the ball, an onion's skins.
        /// How fast it does so goes as one over its age, so layers that live for a fixed share of that are all drawn out as little.</summary>
        public float TcSpan = TcPeriod;
        /// <summary>How far this window's layers have got ahead of the clock all the others go by, in periods; what a finer window inside it asks for, and when it did; made for a blast.</summary>
        float tcAhead; public float TcAsked = TcPeriod, TcAskedAt = -1f; public bool BlastNest;
        public float LumpsWeight(float clock) { return DetailWeight(clock + tcAhead * TcPeriod); }
        public readonly Texture2D Params;                  // array parameters of the kernels, one row each (kgen.PARAM_ROWS)
        const int FanRow = 19;                             // (p166) kgen.PARAM_ROWS' "uEmFan" (so the texture is 32 rows high, not 16)

        readonly Atlas[] vel = new Atlas[2], a = new Atlas[2], b = new Atlas[2];
        readonly Atlas velHat, velRhoHat, aHat, bHat, aScratch, bScratch, s, solid, sgs, meanA, meanB, lossA, lossB, gainA, gainB;
        // (p190, 2026-12-08) The wind's momentum and density for carrying it by mass (Tune.WindByMass, off since it was
        // written on 2026-12-02): made the first time a step carries it so. Until now every window made them whether or
        // not, two volumes of the wind's grid that nothing read: 4.2 MB for a window 64 wind cells a side, on every card.
        Atlas velMom, velRho;
        readonly Atlas[] lentFine;                         // a[1], b[1], aHat, bHat, aScratch, bScratch: every window's of this size (Atlas.Borrow)
        Atlas[] lentWay;                                   // (session 614, Tune.KeepWay) the paths the smoke came by, from the carrying's first stage to its second
        // (p216b, Tune.LendWind) and the wind's: the first stage's carried wind and its mass, the cells' means for the mixing,
        // the vortices and their force, the eddies' smoothed viscosity. A step writes each before it reads it, and nothing
        // reads one after the step.
        readonly bool lendsWind;
        readonly Atlas[] lentHat, lentRhoHat, lentMeans;
        Atlas[] lentVort, lentSgsSm;
        Atlas curl;
        readonly Atlas[] dyn = new Atlas[2];               // [now, last step]: density, divergence source, depth to open air, absorption
        readonly List<int[]> ln = new List<int[]>();
        readonly List<Atlas[]> p = new List<Atlas[]>();
        readonly List<Atlas> rhs = new List<Atlas>(), beta = new List<Atlas>();
        readonly Kernel vortK0, vortK1;
        readonly Kernel advV0, advV1, windMass, advS0, advS1, advS1h, holdsumK, react, consK, coarsen, forces, div, smooth, resid, restrictBeta, prolong, project, sgsK, sgsSmoothK, budgetK, mixK, shiftK, overlay1, overlay2, restrict0, restrict1, adopt1, adopt2;
        // (session 614, Tune.PackedP) The pressure's solver over volumes with four cells of a row to a texel (mg4.glsl): the same sums in about a quarter of the lookups. Its volumes
        // hold nothing between one step and the next and are every window's of the size together: a level's pressure and the one a sweep writes, what is asked of it, its densities.
        readonly Kernel pack4, smooth4, smoothAdd4, prolong4, resid4, restrictBeta4, unpack4, div4;
        List<Atlas[]> pk, rhs4, beta4;
        readonly Color[] row = new Color[8];

        Kernels kernelsFrom;
        readonly List<Kernel> kernelsMine = new List<Kernel>();      // given back when the window is dropped (Kernels.Give)
        Kernel Take(Kernels k, string kernel) { kernelsFrom = k; var got = k.Get(kernel); kernelsMine.Add(got); return got; }

        public FluidSim(Kernels k, int nx, int ny, int nz, float h, int r = 2)
        {
            Nx = nx; Ny = ny; Nz = nz; H = h; R = r; Mx = nx * r; My = ny * r; Mz = nz * r;
            SgsLmax = 3f * h;
            var half = RenderTextureFormat.ARGBHalf;
            // (p155, Tune.WindFull: the wind in full floats, so that what a step adds to it is kept however small; the three
            // that carry it by mass full too only when it is so carried)
            var wind = Tune.WindFull > 0.5f ? RenderTextureFormat.ARGBFloat : half;
            windHalf = wind == half;
            var windMassFmt = Tune.WindByMass > 0.5f ? wind : half;
            vel[0] = new Atlas(nx, ny, nz, wind); vel[1] = new Atlas(nx, ny, nz, wind);
            lendsWind = Tune.LendWind > 0.5f;
            if (lendsWind)
            {
                lentHat = Atlas.Borrow("wind hat " + (int)wind, 1, nx, ny, nz, wind); velHat = lentHat[0];
                lentRhoHat = Atlas.Borrow("wind rho hat " + (int)windMassFmt, 1, nx, ny, nz, windMassFmt); velRhoHat = lentRhoHat[0];
            }
            else
            {
                velHat = new Atlas(nx, ny, nz, wind);
                velRhoHat = new Atlas(nx, ny, nz, windMassFmt);           // (the first stage writes it whether or not: p190)
            }
            Func<Atlas> fine = () => new Atlas(Mx, My, Mz, half, FilterMode.Bilinear, 1);
            a[0] = fine(); b[0] = fine();
            // (The other six volumes of the smoke's grid hold nothing between one call and the next, and are every
            // window's of this size together: Atlas.Borrow. So a[0] and b[0] change PICTURES with them, SwapWith, where
            // until 2026-11-30 the two volumes of a pair changed places.)
            lentFine = Atlas.Borrow("smoke", 6, Mx, My, Mz, half, FilterMode.Bilinear, 1);
            a[1] = lentFine[0]; b[1] = lentFine[1]; aHat = lentFine[2]; bHat = lentFine[3]; aScratch = lentFine[4]; bScratch = lentFine[5];
            s = new Atlas(Mx, My, Mz, RenderTextureFormat.RGHalf, FilterMode.Point);     // r: divergence source, g: its warming part
            dyn[0] = new Atlas(nx, ny, nz, half, FilterMode.Point); dyn[1] = new Atlas(nx, ny, nz, half, FilterMode.Point);
            solid = new Atlas(nx, ny, nz, RenderTextureFormat.R8, FilterMode.Point);
            sgs = new Atlas(nx, ny, nz, RenderTextureFormat.RGHalf);
            mean[0] = new Atlas(nx, ny, nz, half, FilterMode.Point); mean[1] = new Atlas(nx, ny, nz, half, FilterMode.Point);
            // (for mix.comp: each wind cell's gas kilogram for kilogram, and what the mixing takes from it and gives it;
            // the last four are read between cells, and are nothing outside the window)
            if (lendsWind) { lentMeans = Atlas.Borrow("wind means", 2, nx, ny, nz, half, FilterMode.Point); meanA = lentMeans[0]; meanB = lentMeans[1]; }
            else { meanA = new Atlas(nx, ny, nz, half, FilterMode.Point); meanB = new Atlas(nx, ny, nz, half, FilterMode.Point); }
            lossA = new Atlas(nx, ny, nz, half, FilterMode.Bilinear, 1); lossB = new Atlas(nx, ny, nz, half, FilterMode.Bilinear, 1);
            gainA = new Atlas(nx, ny, nz, half, FilterMode.Bilinear, 1); gainB = new Atlas(nx, ny, nz, half, FilterMode.Bilinear, 1);
            // (one table for every window: it is the same for all of them, and filling it takes the processor half a
            // second, eight million cosines. Each new window used to fill its own: a blast, which makes two windows in the
            // frame it goes off, froze the game for over a second per blast event, and a long trail hitched every time it
            // made or merged a window. ksp/look.py lag found it.)
            if (sharedCurl == null || sharedCurl.Tex == null || !sharedCurl.Tex.IsCreated())
            {
                curl = sharedCurl = new Atlas(64, 64, 64, half, FilterMode.Bilinear, 2, 64);       // one row of tiles: see FillCurl
                FillCurl();
            }
            curl = sharedCurl;
            int[] n = { nx, ny, nz };
            ln.Add(n);
            while (ln[ln.Count - 1][0] % 2 == 0 && ln[ln.Count - 1][1] % 2 == 0 && ln[ln.Count - 1][2] % 2 == 0
                   && ln[ln.Count - 1][0] >= 8 && ln[ln.Count - 1][1] >= 8 && ln[ln.Count - 1][2] >= 8)
            {
                var q = ln[ln.Count - 1];
                ln.Add(new[] { q[0] / 2, q[1] / 2, q[2] / 2 });
            }
            foreach (var q in ln)
            {
                // (the finest level's pressure and densities are the step's own; the rest is the solver's: PlainLevels, PackedLevels)
                bool first = p.Count == 0;
                p.Add(first ? new[] { new Atlas(q[0], q[1], q[2], RenderTextureFormat.RFloat), new Atlas(q[0], q[1], q[2], RenderTextureFormat.RFloat) } : null);
                rhs.Add(null);
                beta.Add(first ? new Atlas(q[0], q[1], q[2], RenderTextureFormat.RHalf, FilterMode.Point) : null);
            }
            advV0 = Take(k, "advect_vel_stage0"); advV1 = Take(k, "advect_vel_stage1"); windMass = Take(k, "wind_mass");
            advS0 = Take(k, "advect_scalar_stage0"); advS1 = Take(k, "advect_scalar_stage1");
            advS1h = Take(k, "advect_scalar_stage1_hold1"); holdsumK = Take(k, "holdsum");
            react = Take(k, "react"); consK = Take(k, "cons"); coarsen = Take(k, "coarsen"); forces = Take(k, "forces"); div = Take(k, "divergence");
            smooth = Take(k, "mg_smooth"); resid = Take(k, "mg_residual_mode1"); restrictBeta = Take(k, "mg_restrict_beta");
            prolong = Take(k, "mg_prolong"); project = Take(k, "project");
            if (k.Has("mg4_smooth"))
            {
                pack4 = Take(k, "mg4_pack"); smooth4 = Take(k, "mg4_smooth"); smoothAdd4 = Take(k, "mg4_smooth_add1"); prolong4 = Take(k, "mg4_prolong_add1");
                resid4 = Take(k, "mg4_residual"); restrictBeta4 = Take(k, "mg4_restrict_beta"); unpack4 = Take(k, "mg4_unpack"); div4 = Take(k, "divergence_pack1");
            }
            sgsK = Take(k, "sgs"); sgsSmoothK = Take(k, "sgs_smooth"); budgetK = Take(k, "budget"); mixK = Take(k, "mix"); shiftK = Take(k, "shift");
            advTc = Take(k, "advect_tc");
            for (int i = 0; i < 2; i++) { tc0[i] = new Atlas(nx, ny, nz, RenderTextureFormat.ARGBHalf); tc1[i] = new Atlas(nx, ny, nz, RenderTextureFormat.ARGBHalf); }
            overlay1 = Take(k, "overlay_pair0"); overlay2 = Take(k, "overlay_pair1");
            restrict0 = Take(k, "restrict2_kind0"); restrict1 = Take(k, "restrict2_kind1");
            adopt1 = Take(k, "adopt_pair0"); adopt2 = Take(k, "adopt_pair1");
            across0 = Take(k, "across_kind0"); across1 = Take(k, "across_kind1");
            if (k.Has("boxcopy_pair0")) { boxcopy0 = Take(k, "boxcopy_pair0"); boxcopy1 = Take(k, "boxcopy_pair1"); }      // (Tune.BoxTakes)
            brandsK = Take(k, "brands"); pieceCopyK = Take(k, "piececopy");
            if (k.Has("busy") && k.Has("busywide_mode0")) { busyK = Take(k, "busy"); busyWideK = Take(k, "busywide_mode0"); }      // (Tune.Busy)
            vortK0 = Take(k, "vort_mode0"); vortK1 = Take(k, "vort_mode1");
            Params = new Texture2D(16, 32, TextureFormat.RGBAFloat, false, true);     // (32 rows since p166: FanRow is 19)
            Params.filterMode = FilterMode.Point;
            Params.wrapMode = TextureWrapMode.Clamp;
        }

        /// <summary>
        /// Divergence-free noise for the synthetic eddies: a sum of plane waves with whole wave numbers (so it tiles),
        /// each at right angles to its own wave vector (so it has no divergence), about six wavelengths to the tile.
        /// </summary>
        static Atlas sharedCurl;

        void FillCurl()
        {
            const int n = 64, modes = 32;
            var rng = new System.Random(7);
            var kv = new Vector3[modes]; var av = new Vector3[modes]; var ph = new float[modes];
            for (int m = 0; m < modes; m++)
            {
                Vector3 kk;
                do kk = new Vector3(rng.Next(-7, 8), rng.Next(-7, 8), rng.Next(-7, 8)); while (kk.magnitude < 4.5f || kk.magnitude > 7.5f);
                var any = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f);
                kv[m] = kk; av[m] = Vector3.Cross(kk.normalized, any).normalized; ph[m] = (float)(rng.NextDouble() * Math.PI * 2);
            }
            var tex = new Texture2D(n * n, n, TextureFormat.RGBAHalf, false, true);
            var px = new Color[n * n * n];
            float norm = Mathf.Sqrt(2f / modes) * Mathf.Sqrt(3f);     // unit RMS per component on average
            for (int z = 0; z < n; z++) for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                var v = Vector3.zero;
                for (int m = 0; m < modes; m++)
                    v += av[m] * Mathf.Cos(2f * Mathf.PI * (kv[m].x * x + kv[m].y * y + kv[m].z * z) / n + ph[m]);
                v *= norm;
                px[y * n * n + z * n + x] = new Color(v.x, v.y, v.z, 0f);
            }
            tex.SetPixels(px); tex.Apply(false);
            Graphics.Blit(tex, curl.Tex);
            UnityEngine.Object.Destroy(tex);
        }

        Kernel Common(Kernel k, float dt, bool moving = false)
        {
            return k.I3("uN", Nx, Ny, Nz).F("uH", H).F("uDt", dt).F("uRhoAmb", RhoAmb).F("uTAmb", TAmb)
                    .I3("uShift", moving ? shX : 0, moving ? shY : 0, moving ? shZ : 0).I("uGround", Ground ? 1 : 0)
                    .I("uRoundSeed", roundSeed).F("uRoundOn", RoundSmoke ? 1f : 0f).F("uRoundShare", RoundShare ? 1f : 0f).F("uRoundWindOn", RoundWind && windHalf ? 1f : 0f)
                    .I("uFar", FarOn ? 1 : 0);
        }

        /// <summary>
        /// A steady wind (m/s, in the window's axes; no vertical part): the air starts out moving with it. Nothing more
        /// is needed: a uniform flow through open sides has no divergence, so the pressure solve leaves it be, and what
        /// enters at the upwind side is read from the edge, which holds it (call before the first step).
        /// </summary>
        public void SetWind(Vector3 w)
        {
            var c = new Color(w.x, 0f, w.z, 0f);
            vel[0].Clear(c); vel[1].Clear(c); velHat.Clear(c); velRhoHat.Clear(c);
            if (velMom != null) { velMom.Clear(c); velRho.Clear(c); }
            WindAmb = new Vector3(w.x, 0f, w.z);
        }

        /// <summary>
        /// Keep a point (host metres) inside the window with the given margins from its low and high faces, by moving
        /// the window in whole cells; a window never goes below floor height 0, and stands on the ground when it is
        /// there. Returns the move in cells (the lighting moves its own fields by the same).
        /// </summary>
        public Vector3Int Follow(Vector3 point, Vector3 marginLo, Vector3 marginHi)
        {
            var sh = Vector3Int.zero;
            for (int a = 0; a < 3; a++)
            {
                float rel = point[a] - Origin[a], size = (a == 0 ? Nx : a == 1 ? Ny : Nz) * H;
                if (rel > size - marginHi[a]) sh[a] = Mathf.CeilToInt((rel - (size - marginHi[a])) / H);
                else if (rel < marginLo[a]) sh[a] = -Mathf.CeilToInt((marginLo[a] - rel) / H);
            }
            int floor = Mathf.RoundToInt((Origin.y - FloorY) / H);
            if (floor + sh.y < 0) sh.y = -floor;
            sh.x = Mathf.Clamp(sh.x, -Nx / 2, Nx / 2); sh.y = Mathf.Clamp(sh.y, -Ny / 2, Ny / 2); sh.z = Mathf.Clamp(sh.z, -Nz / 2, Nz / 2);
            shX += sh.x; shY += sh.y; shZ += sh.z;
            Origin += new Vector3(sh.x, sh.y, sh.z) * H;
            Ground = floor + sh.y <= 0;
            // (how fast the window itself is moving, over the last half second or so: restrict2.comp's uDrift)
            driftPending += new Vector3(sh.x, sh.y, sh.z) * H;
            float el = Time - driftAt;
            if (el > 1e-4f) { Drift = Vector3.Lerp(Drift, driftPending / el, 1f - Mathf.Exp(-el / 0.5f)); driftPending = Vector3.zero; driftAt = Time; }
            return sh;
        }

        // A jet's weight as emit.glsl has it (emWeight, the cone), and its sums over this window's lattices: the
        // scalars' cells, and the wind's faces (each axis' own lattice, weighed by how much of the jet points along
        // it). Lattice points beyond the window's sides count: of a cone half outside, half is made.
        static float JetWeight(Emitter e, Vector3 d, Vector3 P)
        {
            Vector3 rel = P - e.Pos;
            float t = Vector3.Dot(rel, d);
            if (e.Length < 0f)
            {
                // a landed jet's disc (emWeight's first case)
                if (t < 0f || t > -e.Length) return 0f;
                float rr = (rel - t * d).magnitude / e.Radius;
                if (rr >= 1f) return 0f;
                return (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, rr))) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, t / -e.Length)));
            }
            if (t < 0f || t > e.Length) return 0f;
            float r = (rel - t * d).magnitude / (e.Radius + e.Spread * t);
            if (r >= 1f) return 0f;
            return (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, r))) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, t / e.Length)));
        }

        byte[] solidMask;                                  // SetSolid's, kept for the sums below (one byte a wind cell)
        // nothing is made in a solid cell or under the floor of a window on the ground (react.comp), and no wind
        // is kept on a face of one (forces.comp)
        bool Blocked(Vector3 P)
        {
            int x = Mathf.FloorToInt(P.x / H), y = Mathf.FloorToInt(P.y / H), z = Mathf.FloorToInt(P.z / H);
            if (Ground && y < 0) return true;
            if (solidMask == null || x < 0 || y < 0 || z < 0 || x >= Nx || y >= Ny || z >= Nz) return false;
            return solidMask[x + Nx * (y + Ny * z)] != 0;
        }

        double JetSum(Emitter e, Vector3 d, Vector3 lo, Vector3 hi, float s, Vector3 off, int axis = -1)
        {
            Vector3 half = axis < 0 ? Vector3.zero : new Vector3(axis == 0 ? 0.5f * H : 0f, axis == 1 ? 0.5f * H : 0f, axis == 2 ? 0.5f * H : 0f);
            int x0 = Mathf.FloorToInt(lo.x / s) - 1, x1 = Mathf.CeilToInt(hi.x / s) + 1;
            int y0 = Mathf.FloorToInt(lo.y / s) - 1, y1 = Mathf.CeilToInt(hi.y / s) + 1;
            int z0 = Mathf.FloorToInt(lo.z / s) - 1, z1 = Mathf.CeilToInt(hi.z / s) + 1;
            if ((long)(x1 - x0) * (y1 - y0) * (z1 - z0) > 400000L) return 0.0;
            JetSums++; JetPoints += (long)(x1 - x0 + 1) * (y1 - y0 + 1) * (z1 - z0 + 1);
            double sum = 0.0;
            for (int z = z0; z <= z1; z++)
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var P = new Vector3((x + off.x) * s, (y + off.y) * s, (z + off.z) * s);
                        float w = JetWeight(e, d, P);
                        if (w <= 0f) continue;
                        if (axis < 0 ? Blocked(P) : Blocked(P - half) || Blocked(P + half)) continue;
                        sum += w;
                    }
            return sum;
        }

        // The sums cost the processor a weight for each lattice point they look at, four sums a jet, every frame, in
        // every window the jet is in. Until p93 they looked at every point of a box padded by the jet's widest radius
        // on every side: on the high level's climb, a jet handed over in the thin air some 20 m wide in a window of
        // 2 m cells, about 21 ms a frame (session 176), and past 400,000 points the jet was not made at all. Now
        // (Tune.JetFast 1) each sum looks only at the points of each row that can lie in the jet: the same points with
        // weight added in the same order, the same sum. And a cone at least Tune.JetFastCells lattice spacings wide
        // at its start, in open air, is summed from its integral: a smooth weight's lattice sum is its integral over a
        // cell's volume, all but a lattice error that falls fast as the cone grows in cells. Its start is a hard face,
        // whose error falls slowly, so the cone is carried on behind its start by a tail that fades smoothly to
        // nothing over 3 spacings: the whole is integrated, and the tail, a few cells thick, summed over the lattice
        // and taken off. Within 0.06% of the full sum at 6 spacings, any way the cone points and wherever it lies
        // (ksp/build/jet_sum_check.py).
        public static int JetSums, JetFastSums, JetChecked;    // since the picture's log line last said them (Flight.Describe)
        public static long JetPoints;                          // lattice points looked at, likewise
        public static double JetWorst;                         // the worst sum from the integral against the full one (Tune.JetCheck)
        public static long JetTicks;                           // the processor's time in MakeJet since the game began (Stopwatch ticks)
        /// <summary>(session 614) Whether what the sources are set for is a step taken this frame (Flight). Where it is not, nothing reads what they make, and the
        /// sums over their cells are left: at 60 frames a second they were worked out for two frames in three only to be thrown away.</summary>
        public bool SumsNow = true;

        // the jet's own box: round the segment from its start to its end, as far out across each axis as its widest
        // radius reaches
        static void JetBox(Emitter e, Vector3 d, out Vector3 lo, out Vector3 hi, out float rm, out float lt)
        {
            lt = Mathf.Abs(e.Length);
            rm = e.Length > 0f ? e.Radius + Mathf.Max(e.Spread, 0f) * e.Length : e.Radius;
            Vector3 a = e.Pos, b = e.Pos + d * lt;
            var ext = new Vector3(rm * Mathf.Sqrt(Mathf.Max(0f, 1f - d.x * d.x)), rm * Mathf.Sqrt(Mathf.Max(0f, 1f - d.y * d.y)),
                                  rm * Mathf.Sqrt(Mathf.Max(0f, 1f - d.z * d.z)));
            lo = Vector3.Min(a, b) - ext; hi = Vector3.Max(a, b) + ext;
        }

        // The stretch [a, b] (metres along x) of the row at height Y and depth Z that lies within rm of the axis
        // through o along d, between t0 and t1 along it; false if none. In doubles: a jet along x makes the quadratic
        // all but flat.
        static bool RowSpan(Vector3 o, Vector3 d, double t0, double t1, double rm, double Y, double Z, out double a, out double b)
        {
            a = double.NegativeInfinity; b = double.PositiveInfinity;
            t0 -= 1e-3; t1 += 1e-3; rm += 1e-3;                  // (a millimetre's slack: no row with a point of weight is ever left out)
            double dx = d.x, ry = Y - o.y, rz = Z - o.z;
            double c0 = d.y * ry + d.z * rz;                    // t = dx (X - o.x) + c0
            if (Math.Abs(dx) > 1e-7)
            {
                double p = (t0 - c0) / dx + o.x, q = (t1 - c0) / dx + o.x;
                a = Math.Min(p, q); b = Math.Max(p, q);
            }
            else if (c0 < t0 || c0 > t1) return false;
            // across the axis: (1 - dx^2) u^2 - 2 dx c0 u + (ry^2 + rz^2 - c0^2 - rm^2) <= 0, u = X - o.x
            double qa = 1.0 - dx * dx, qb = -2.0 * dx * c0, qc = ry * ry + rz * rz - c0 * c0 - rm * rm;
            if (qa > 1e-9)
            {
                double disc = qb * qb - 4.0 * qa * qc;
                if (disc < 0.0) return false;
                double sq = Math.Sqrt(disc);
                a = Math.Max(a, o.x + (-qb - sq) / (2.0 * qa)); b = Math.Min(b, o.x + (-qb + sq) / (2.0 * qa));
            }
            else if (qc > 0.0) return false;
            return a <= b;
        }

        // Where a row of the solid cells begins in solidMask, -1 where nothing in it can be solid; and whether one cell of that row is.
        int Solids(int y, int z) { return solidMask == null || y < 0 || z < 0 || y > solidTop || z >= Nz ? -1 : Nx * (y + Ny * z); }
        bool Solid(int row, int x) { return x >= 0 && x < Nx && solidMask[row + x] != 0; }
        int solidTop;                                      // the highest row of cells with a solid one in it

        // The full sum over the jet's own points, row by row (Tune.JetFast 1).
        double JetRows(Emitter e, Vector3 d, Vector3 lo, Vector3 hi, float rm, float lt, float s, Vector3 off, int axis)
        {
            int x0 = Mathf.FloorToInt(lo.x / s) - 1, x1 = Mathf.CeilToInt(hi.x / s) + 1;
            int y0 = Mathf.FloorToInt(lo.y / s) - 1, y1 = Mathf.CeilToInt(hi.y / s) + 1;
            int z0 = Mathf.FloorToInt(lo.z / s) - 1, z1 = Mathf.CeilToInt(hi.z / s) + 1;
            if ((long)(x1 - x0) * (y1 - y0) * (z1 - z0) > 2000000L) return 0.0;      // (a jet this big in a grounded window: not made, as before)
            // ((session 614) JetWeight and Blocked worked out along each row in plain numbers: the same points, the same weights, a quarter of the time.)
            bool disc = e.Length < 0f;
            double dx = d.x, dy = d.y, dz = d.z, ex = e.Pos.x, ey = e.Pos.y, ez = e.Pos.z, R0 = e.Radius, wider = disc ? 0.0 : e.Spread, sd = s;
            double side = disc ? 0.75 : 0.6, end = disc ? 0.6 : 0.85, sum = 0.0;
            int per = axis < 0 ? R : 1;
            for (int z = z0; z <= z1; z++)
                for (int y = y0; y <= y1; y++)
                {
                    // (the wind's cells the row's points lie in, and for a face the ones on its two sides: solid, or under a grounded window's floor)
                    int cy = y >= 0 ? y / per : -1, cz = z >= 0 ? z / per : -1, cy0 = axis == 1 ? cy - 1 : cy, cz0 = axis == 2 ? cz - 1 : cz;
                    if (Ground && cy0 < 0) continue;
                    double Y = (y + off.y) * sd, Z = (z + off.z) * sd, a, b;
                    if (!RowSpan(e.Pos, d, 0.0, lt, rm, Y, Z, out a, out b)) continue;
                    int xa = (int)Math.Max(x0, Math.Min(x1 + 1, Math.Ceiling(a / s - off.x) - 1)), xb = (int)Math.Min(x1, Math.Max(x0 - 1, Math.Floor(b / s - off.x) + 1));
                    if (xb < xa) continue;
                    JetPoints += xb - xa + 1;
                    int here = Solids(cy, cz), there = axis == 1 || axis == 2 ? Solids(cy0, cz0) : here;
                    double ry = Y - ey, rz = Z - ez, c0 = dy * ry + dz * rz, q = ry * ry + rz * rz;
                    for (int x = xa; x <= xb; x++)
                    {
                        double rx = (x + off.x) * sd - ex, t = dx * rx + c0;
                        if (t < 0.0 || t > lt) continue;
                        double wide = R0 + wider * t, r2 = rx * rx + q - t * t;
                        if (r2 >= wide * wide) continue;
                        double w = 1.0, u = (r2 > 0.0 ? Math.Sqrt(r2) / wide : 0.0) - side;
                        if (u > 0.0) { u /= 1.0 - side; w = 1.0 - u * u * (3.0 - 2.0 * u); }
                        u = t / lt - end;
                        if (u > 0.0) { u /= 1.0 - end; w *= 1.0 - u * u * (3.0 - 2.0 * u); }
                        if (w <= 0.0) continue;
                        if (here >= 0 || there >= 0)
                        {
                            int cx = x >= 0 ? x / per : -1;
                            if (here >= 0 && (Solid(here, cx) || axis == 0 && Solid(here, cx - 1)) || there >= 0 && there != here && Solid(there, cx)) continue;
                        }
                        sum += w;
                    }
                }
            return sum;
        }

        // A big cone's sum from its integral: the cone and a tail carried on 3 spacings behind its start (fading by a
        // smoothstep, narrowing as the cone widens) integrated in closed form, over a cell's volume, less the tail's own
        // sum over the lattice. (The radial profile 1 - smoothstep(0.6, 1, r) integrates over the unit disc to
        // 2 pi 0.324; the end's 1 - smoothstep(0.85, 1, t/L) times 1, t/L and (t/L)^2 over 0..1 to 0.925, 0.428375 and
        // 0.26485833; the tail's 1 - smoothstep(0, 1, v) times 1, v, v^2 to 0.5, 0.15 and 1/15.)
        double JetFastSum(Emitter e, Vector3 d, float s, Vector3 off)
        {
            double R0 = e.Radius, S = e.Spread, L = e.Length, dl = 3.0 * s, A = 2.0 * Math.PI * 0.324;
            double cone = A * L * (R0 * R0 * 0.925 + 2.0 * R0 * S * L * 0.428375 + S * S * L * L * 0.264858333333);
            double tail = A * dl * (R0 * R0 * 0.5 - 2.0 * R0 * S * dl * 0.15 + S * S * dl * dl / 15.0);
            // the tail's points: within R0 of the axis, from dl behind the start up to it
            Vector3 a0 = e.Pos - d * (float)dl;
            var ext = new Vector3(e.Radius * Mathf.Sqrt(Mathf.Max(0f, 1f - d.x * d.x)), e.Radius * Mathf.Sqrt(Mathf.Max(0f, 1f - d.y * d.y)),
                                  e.Radius * Mathf.Sqrt(Mathf.Max(0f, 1f - d.z * d.z)));
            Vector3 lo = Vector3.Min(a0, e.Pos) - ext, hi = Vector3.Max(a0, e.Pos) + ext;
            int x0 = Mathf.FloorToInt(lo.x / s) - 1, x1 = Mathf.CeilToInt(hi.x / s) + 1;
            int y0 = Mathf.FloorToInt(lo.y / s) - 1, y1 = Mathf.CeilToInt(hi.y / s) + 1;
            int z0 = Mathf.FloorToInt(lo.z / s) - 1, z1 = Mathf.CeilToInt(hi.z / s) + 1;
            float fdl = (float)dl;
            double sum = 0.0;
            for (int z = z0; z <= z1; z++)
                for (int y = y0; y <= y1; y++)
                {
                    double a, b;
                    if (!RowSpan(e.Pos, d, -dl, 0.0, R0, (y + off.y) * (double)s, (z + off.z) * (double)s, out a, out b)) continue;
                    int xa = (int)Math.Max(x0, Math.Min(x1 + 1, Math.Ceiling(a / s - off.x) - 1)), xb = (int)Math.Min(x1, Math.Max(x0 - 1, Math.Floor(b / s - off.x) + 1));
                    if (xb < xa) continue;
                    JetPoints += xb - xa + 1;
                    for (int x = xa; x <= xb; x++)
                    {
                        Vector3 rel = new Vector3((x + off.x) * s, (y + off.y) * s, (z + off.z) * s) - e.Pos;
                        float t = Vector3.Dot(rel, d);
                        if (t >= 0f || t < -fdl) continue;
                        float rr = (rel - t * d).magnitude / (e.Radius + e.Spread * t);
                        if (rr >= 1f) continue;
                        sum += (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, rr))) * (1f - Mathf.SmoothStep(0f, 1f, -t / fdl));
                    }
                }
            return (cone + tail) / ((double)s * s * s) - sum;
        }

        double JetSumNew(Emitter e, Vector3 d, float s, Vector3 off, int axis)
        {
            JetSums++;
            Vector3 lo, hi; float rm, lt;
            JetBox(e, d, out lo, out hi, out rm, out lt);
            // (open air: nothing solid in the window, and none of the jet within a cell of a grounded window's floor)
            bool open = (solidMask == null || lo.y >= (solidTop + 2) * H) && (!Ground || lo.y >= H);
            if (open && e.Length > 0f && e.Spread >= 0f && e.Spread * e.Length < 4f * e.Radius && e.Radius >= Tune.JetFastCells * s)
            {
                double fast = JetFastSum(e, d, s, off);
                JetFastSums++;
                if (Tune.JetCheck > 0.5f)
                {
                    double full = JetRows(e, d, lo, hi, rm, lt, s, off, axis);
                    if (full > 0.0)
                    {
                        double err = fast / full - 1.0;
                        JetChecked++;
                        if (Math.Abs(err) > Math.Abs(JetWorst)) JetWorst = err;
                    }
                }
                return fast;
            }
            return JetRows(e, d, lo, hi, rm, lt, s, off, axis);
        }

        /// <summary>Makes a jet (a cone, Length over 0) or a landed jet's disc (Length under 0) a source that makes q m3/s
        /// of gas at its own state and speed (react.comp, forces.comp: a rate under 0). False, and the emitter
        /// untouched, if it misses the lattice.</summary>
        public bool MakeJet(Emitter e, float q)
        {
            if (e.Length == 0f || q <= 0f) return false;
            if (!SumsNow) { e.Volume = 0f; e.Rate = -1e-6f; e.Made = q; return true; }
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            Vector3 d = e.Dir.sqrMagnitude > 1e-12f ? e.Dir.normalized : Vector3.down;
            float hf = H / R;
            double fine, fx, fy, fz;
            if (Tune.JetFast > 0.5f)
            {
                fine = JetSumNew(e, d, hf, new Vector3(0.5f, 0.5f, 0.5f), -1);
                fx = JetSumNew(e, d, H, new Vector3(0f, 0.5f, 0.5f), 0); fy = JetSumNew(e, d, H, new Vector3(0.5f, 0f, 0.5f), 1);
                fz = JetSumNew(e, d, H, new Vector3(0.5f, 0.5f, 0f), 2);
            }
            else
            {
                float rm = e.Length > 0f ? e.Radius + Mathf.Max(e.Spread, 0f) * e.Length : e.Radius;
                Vector3 a = e.Pos, b = e.Pos + d * Mathf.Abs(e.Length), pad = new Vector3(rm, rm, rm);
                Vector3 lo = Vector3.Min(a, b) - pad, hi = Vector3.Max(a, b) + pad;
                fine = JetSum(e, d, lo, hi, hf, new Vector3(0.5f, 0.5f, 0.5f));
                fx = JetSum(e, d, lo, hi, H, new Vector3(0f, 0.5f, 0.5f), 0); fy = JetSum(e, d, lo, hi, H, new Vector3(0.5f, 0f, 0.5f), 1);
                fz = JetSum(e, d, lo, hi, H, new Vector3(0.5f, 0.5f, 0f), 2);
            }
            JetTicks += System.Diagnostics.Stopwatch.GetTimestamp() - began;
#if DEV
            if (Tune.JetCheck > 1.5f)
            {
                // (the sums as they were worked out until session 614, a point at a time through JetWeight and Blocked, beside these)
                float rm1 = e.Length > 0f ? e.Radius + Mathf.Max(e.Spread, 0f) * e.Length : e.Radius;
                Vector3 b1 = e.Pos + d * Mathf.Abs(e.Length), pad1 = new Vector3(rm1, rm1, rm1), lo1 = Vector3.Min(e.Pos, b1) - pad1, hi1 = Vector3.Max(e.Pos, b1) + pad1;
                double[] was = { JetSum(e, d, lo1, hi1, hf, new Vector3(0.5f, 0.5f, 0.5f)), JetSum(e, d, lo1, hi1, H, new Vector3(0f, 0.5f, 0.5f), 0), JetSum(e, d, lo1, hi1, H, new Vector3(0.5f, 0f, 0.5f), 1), JetSum(e, d, lo1, hi1, H, new Vector3(0.5f, 0.5f, 0f), 2) }, isn = { fine, fx, fy, fz };
                for (int i = 0; i < 4; i++) if (was[i] > 0.5) { double err = isn[i] / was[i] - 1.0; JetChecked++; if (Math.Abs(err) > Math.Abs(JetWorst)) JetWorst = err; }
            }
#endif
            // (a jet's gas moves along its axis; a disc's outward across it)
            double face = e.Length > 0f ? d.x * d.x * fx + d.y * d.y * fy + d.z * d.z * fz
                                        : 0.5 * ((1f - d.x * d.x) * fx + (1f - d.y * d.y) * fy + (1f - d.z * d.z) * fz);
            if (fine < 0.5 || face < 0.05) return false;
            e.Volume = (float)(q / (fine * hf * hf * hf));
            e.Rate = -(float)(q / (face * H * H * H));
            e.Made = q;
            return true;
        }

        /// <summary>A made source (MakeJet) that makes room only: its gas and its wind are another window's, which lies
        /// over this one and whose smoke and wind this one takes every frame.</summary>
        public void VolumeOnly(Emitter e) { e.Speed = -1e6f; e.Rate = -2e9f; }

        int WriteEmitters()
        {
            int n = 0;
            Action<int, int, Color> put = (rowIndex, i, c) => Params.SetPixel(i, rowIndex, c);
            for (int i = 0; i < 8; i++) { for (int r = 0; r < 6; r++) Params.SetPixel(i, r, Color.clear); Params.SetPixel(i, FanRow, Color.clear); }
            foreach (var e in Emitters)
            {
                if (!e.On || n >= 8) continue;
                // (a sphere has no axis: its row holds the speed it carries instead, p126)
                var d = e.Length == 0f ? e.Carry : e.Dir.sqrMagnitude > 1e-12f ? e.Dir.normalized : Vector3.up;
                put(0, n, new Color(e.Pos.x, e.Pos.y, e.Pos.z, e.Radius));
                put(1, n, new Color(d.x, d.y, d.z, e.Length));
                put(2, n, new Color(e.Speed, e.Spread, e.Rate, e.Volume));
                put(3, n, new Color(e.T, e.Fuel, e.Prod, e.Vapor));
                put(4, n, new Color(e.Soot, e.White, e.Water, e.Dust));
                put(5, n, new Color(e.VNoise, e.SNoise, e.NFreq, e.NRate));
                put(FanRow, n, new Color(e.Length > 0f ? Mathf.Max(e.Fan, 0f) : 0f, e.Length > 0f ? e.Grad : 0f, e.Length <= 0f ? e.Rag : 0f, e.Seed));
                n++;
            }
            Params.Apply(false);
            return n;
        }

        Kernel Emit(Kernel k, int count)
        {
            return k.Flat("kParams", Params).I("uNumEm", count).F("uTime", Time).F("uEmRamp", JetRamp ? 1f : 0f);
        }

        void Smooth(int l, int count, float omega = 0.857f, bool withCoarser = false, bool fromNothing = false)
        {
            for (int i = 0; i < count; i++)
            {
                // (withCoarser: the first sweep after the coarser level's solve adds its correction as it reads, mg.glsl pAt)
                bool add = withCoarser && i == 0;
                smooth.F("uAddPc", add ? 1f : 0f).Tex("uPc", add ? p[l + 1][0] : p[l][0]).F("uZero", fromNothing && i == 0 ? 1f : 0f);
                smooth.Tex("uP", p[l][0]).Tex("uRhs", rhs[l]).Tex("uBeta", beta[l]).I3("uLN", ln[l][0], ln[l][1], ln[l][2])
                      .F("uLH", H * (1 << l)).F("uOmega", omega).I("uGroundP", Ground ? 1 : 0).I("uTopP", TopLid ? 1 : 0).Run(p[l][1]);
                var t = p[l][0]; p[l][0] = p[l][1]; p[l][1] = t;
            }
        }

        // The sweeps' relaxation, sweep by sweep (since 2026-11-30). A sweep is p + omega (Jacobi(p) - p), Richardson's
        // iteration on a matrix whose eigenvalues lie in (0, 2] whatever the densities and the solid cells; with the
        // omegas the reciprocals of the roots of a Chebyshev polynomial over the part of that range a level has to deal
        // with (a third of it and up on a level that has a coarser one under it; all of it on the coarsest), the same
        // kernel damps that part far faster than with one omega for every sweep. Two sweeps before and three after
        // where there were three and three at 0.857, and five on the coarsest level where there were twenty-four:
        // 33 passes a cycle on a window of 64 cells where there were 56, 19 for 40 on one of 24, and less left over
        // (of the residual's root mean square after two cycles, in the research folder's proto/mg_cheb.py, which has
        // these kernels in numpy, with the coarse levels' harmonic mean, mg_restrict_beta.comp: noise at every size
        // 0.02 to 0.04 where 0.03 to 0.19, a blast's hot ball 0.05 to 0.11 where 0.14 to 0.35, open-topped and
        // lidded, at 24, 32, 48 and 64 cells). On a fast card a pass costs about the same whatever it draws, and 48
        // of a step's 125 were sweeps over a grid of 4 x 4 x 4 cells.
        public bool Cheb = true;
        static readonly float[] ChebPre = Chebyshev(0.33f, 2f, 2), ChebPost = Chebyshev(0.33f, 2f, 3), ChebCoarse = Chebyshev(0.07f, 2f, 5);

        /// <summary>The omegas of Chebyshev's iteration over eigenvalues lo to hi in m sweeps, the largest and the smallest
        /// steps taken in turn (a run of the large ones alone grows the fine modes before the small ones damp them).</summary>
        static float[] Chebyshev(float lo, float hi, int m)
        {
            float c = 0.5f * (hi + lo), r = 0.5f * (hi - lo);
            var om = new float[m];
            for (int k = 0; k < m; k++) om[k] = 1f / (c + r * Mathf.Cos(Mathf.PI * (2 * k + 1) / (2 * m)));
            var order = new float[m];
            for (int i = 0, a = 0, b = m - 1; a <= b; ) { order[i++] = om[b--]; if (a <= b) order[i++] = om[a++]; }
            return order;
        }

        void Smooth(int l, float[] omegas, bool withCoarser = false, bool fromNothing = false)
        {
            for (int i = 0; i < omegas.Length; i++) Smooth(l, 1, omegas[i], withCoarser && i == 0, fromNothing && i == 0);
        }

        /// <summary>The coarser levels' volumes for the solver with a cell to a texel, made when it is first asked for.</summary>
        void PlainLevels()
        {
            if (rhs[0] != null) return;
            for (int l = 0; l < ln.Count; l++)
            {
                var q = ln[l];
                if (p[l] == null) p[l] = new[] { new Atlas(q[0], q[1], q[2], RenderTextureFormat.RFloat), new Atlas(q[0], q[1], q[2], RenderTextureFormat.RFloat) };
                rhs[l] = new Atlas(q[0], q[1], q[2], RenderTextureFormat.RFloat, FilterMode.Point);
                if (beta[l] == null) beta[l] = new Atlas(q[0], q[1], q[2], RenderTextureFormat.RHalf, FilterMode.Point);
            }
        }

        void PackedLevels()
        {
            if (pk != null) return;
            pk = new List<Atlas[]>(); rhs4 = new List<Atlas[]>(); beta4 = new List<Atlas[]>();
            foreach (var q in ln)
            {
                int w = (q[0] + 3) / 4;
                string of = " of " + q[0];                       // (rows of 6 cells and of 8 both make two texels)
                pk.Add(Atlas.Borrow("pressure" + of, 2, w, q[1], q[2], RenderTextureFormat.ARGBHalf, FilterMode.Point));
                rhs4.Add(Atlas.Borrow("asked" + of, 1, w, q[1], q[2], RenderTextureFormat.ARGBHalf, FilterMode.Point));
                beta4.Add(Atlas.Borrow("densities" + of, 1, w, q[1], q[2], RenderTextureFormat.ARGBHalf, FilterMode.Point));
            }
        }

        Kernel Level4(Kernel k, int l)
        {
            return k.Tex("uP", pk[l][0]).Tex("uBeta", beta4[l][0]).I3("uLN", ln[l][0], ln[l][1], ln[l][2]).I("uGroundP", Ground ? 1 : 0).I("uTopP", TopLid ? 1 : 0);
        }

        void Into4(Kernel k, int l) { k.Run(pk[l][1]); Swap(pk[l]); }

        void Smooth4(int l, float[] omegas, bool withCoarser, bool fromNothing)
        {
            for (int i = 0; i < omegas.Length; i++)
            {
                bool add = withCoarser && i == 0;
                // (on the finest grid the correction goes in in a pass of its own: a sweep would work it out seven times for each texel)
                if (add && l == 0) { Into4(Level4(prolong4, l).F("uZero", 0f).Tex("uPc", pk[l + 1][0]), l); add = false; }
                var k = Level4(add ? smoothAdd4 : smooth4, l).Tex("uRhs", rhs4[l][0]).F("uOmega", omegas[i]).F("uZero", fromNothing && i == 0 ? 1f : 0f);
                if (add) k.Tex("uPc", pk[l + 1][0]);
                Into4(k, l);
            }
        }

        void VCycle4(int l, bool fromNothing = false)
        {
            if (l == ln.Count - 1) { Smooth4(l, ChebCoarse, false, fromNothing); return; }
            Smooth4(l, ChebPre, false, fromNothing);
            Level4(resid4, l).Tex("uRhs", rhs4[l][0]).F("uZero", 0f).Run(rhs4[l + 1][0]);
            VCycle4(l + 1, true);
            Smooth4(l, ChebPost, true, false);
        }

        void VCycle(int l, bool fromNothing = false)
        {
            if (l == ln.Count - 1) { if (Cheb) Smooth(l, ChebCoarse, false, fromNothing); else Smooth(l, 24); return; }
            if (Cheb) Smooth(l, ChebPre, false, fromNothing); else Smooth(l, 3);
            resid.F("uAddPc", 0f).F("uZero", 0f).Tex("uPc", p[l][0]).Tex("uP", p[l][0]).Tex("uRhs", rhs[l]).Tex("uBeta", beta[l]).I3("uLN", ln[l][0], ln[l][1], ln[l][2])
                 .F("uLH", H * (1 << l)).I("uGroundP", Ground ? 1 : 0).I("uTopP", TopLid ? 1 : 0).Run(rhs[l + 1]);
            // (a coarser level starts from nothing: cleared for the old sweeps, taken as nothing by the new ones' first)
            if (Cheb) VCycle(l + 1, true);
            else { p[l + 1][0].Clear(Color.clear); VCycle(l + 1); }
            if (Cheb) { Smooth(l, ChebPost, true); return; }
            prolong.Tex("uP", p[l][0]).Tex("uPc", p[l + 1][0]).Tex("uBeta", beta[l]).I3("uLN", ln[l][0], ln[l][1], ln[l][2]).Run(p[l][1]);
            var t = p[l][0]; p[l][0] = p[l][1]; p[l][1] = t;
            Smooth(l, 3);
        }

        static void Swap(Atlas[] pair) { var t = pair[0]; pair[0] = pair[1]; pair[1] = t; }

        /// <summary>
        /// For timing a step part by part (Flight.cs, Tune.StepParts): called after each part with its name and a volume
        /// it wrote, for the caller to make the graphics card finish and read its clock (null but in a profiled frame).
        /// </summary>
        public static Action<string, RenderTexture> Part;

        /// <summary>One time step (the order is proto/sim.py's).</summary>
        /// <summary>What the made sources (MakeJet) of every window have been told to make since the game began: kg of gas,
        /// and kg of white smoke in it. A gauge: the smoke in the air against it says whether smoke is made or lost
        /// after its source (the log's picture lines, ksp/jetcal.py).</summary>
        public static double GivenGas, GivenWhite;

        public void Step(float dt, int vcycles = 2)
        {
            if (!(dt > 1e-5f)) return;                      // the pressure's right-hand side is divided by dt: no step of no length, ever
            roundSeed = (roundSeed + 1) & 0xFFFFF;
            int runs0 = Kernel.Runs;
            bool sprayOn = SprayOn && SprayD0 != null && SprayD1 != null;          // (p173, Tune.SeaParts)
            Proc.Mark("step begun");
            int count = WriteEmitters();
            Proc.Mark("emitters written");
            int seen = 0;
            foreach (var e in Emitters)
            {
                if (!e.On || seen++ >= 8) continue;
                if (!(e.Rate < 0f) || e.Rate < -1e9f) continue;
                double kg = (double)e.Made * RhoAmb * TAmb / (TAmb + e.T) * dt;
                GivenGas += kg; GivenWhite += kg * e.White * 1e-3; BGiven += kg * e.White * 1e-3;
            }
            if (Budget)
            {
                var w0 = Weigh(a[0], b[0], dt, false);
                if (weighed) { BBetween += w0[0] - BNow; BBetweenU += w0[2] - BNowU; }
                BNow = w0[0]; BNowU = w0[2]; solidAt = BSolid; sideAt = BSide;
                // (2026-12-08: the white the made sources' shapes hold under the land, which react.comp never makes: a solid
                // cell takes its copy and returns before the sources, while BGiven counts each source whole. budget_src.comp)
                if (count > 0)
                {
                    if (budSrcK == null) budSrcK = Take(kernelsFrom, "budget_src");
                    Emit(budSrcK, count).I3("uN", Nx, Ny, Nz).I("uR", R).F("uH", H).F("uDt", dt).F("uTAmb", TAmb).Tex("uSolid", solid).Run(bud);
                    var lx = ReadAtlas(bud);
                    double lw = 0;
                    for (int i = 0; i < lx.Length; i += 4) lw += lx[i];
                    BToldLand += lw * Math.Pow(H / R, 3) * RhoAmb / 1000.0;
                }
            }
            // (by mass: the densities are last step's coarsen.comp's, in the same place as the wind being read)
            if (ByMass)
            {
                if (velMom == null) { velMom = new Atlas(Nx, Ny, Nz, velRhoHat.Format); velRho = new Atlas(Nx, Ny, Nz, velRhoHat.Format); }
                windMass.I3("uN", Nx, Ny, Nz).Tex("uVel", vel[0]).Tex("uDyn", dyn[0]).Run(velMom, velRho);
            }
            WithOuter(Common(advV0, dt, true), true).Tex("uVel", vel[0]).F("uGhostV", GhostV ? 1f : 0f).F("uFresh", Fresh ? 1f : 0f).V("uWindAmb", WindAmb)
                .F("uMass", ByMass ? 1f : 0f).Tex("uMom", ByMass ? velMom : vel[0]).Tex("uRhoF", ByMass ? velRho : vel[0]).Run(velHat, velRhoHat);
            WithOuter(Common(advV1, dt, true), true).Tex("uVel", vel[0]).Tex("uHat", velHat).F("uGhostV", GhostV ? 1f : 0f).F("uFresh", Fresh ? 1f : 0f).V("uWindAmb", WindAmb)
                .F("uMass", ByMass ? 1f : 0f).Tex("uRhoHat", velRhoHat).Run(vel[1]);
            if (SgsGain > 0f || Mix > 0f || LumpStrain > 0f)
            {
                Common(sgsK, dt).Tex("uVel", vel[0]).F("uCs", SgsCs).Tex("uMeanPrev", mean[0]).I3("uMeanShift", lastX, lastY, lastZ)
                    .F("uMeanRate", Mix > 0f && MixTau > 0f ? dt / MixTau : 0f).F("uLenMix", LenMix).F("uSeen", MixSeen).Run(sgs, mean[1]);
                Swap(mean);
            }
            if (Part != null) Part("wind carried", vel[1].Tex);
            Atlas fromA = a[0], fromB = b[0];
            Atlas sgsCarry = sgs;
            if (SgsBlur > 0 && SgsGain > 0f)
            {
                if (sgsSmA == null)
                {
                    if (lendsWind) { lentSgsSm = Atlas.Borrow("wind sgs smooth", 2, Nx, Ny, Nz, RenderTextureFormat.RGHalf); sgsSmA = lentSgsSm[0]; sgsSmB = lentSgsSm[1]; }
                    else { sgsSmA = new Atlas(Nx, Ny, Nz, RenderTextureFormat.RGHalf); sgsSmB = new Atlas(Nx, Ny, Nz, RenderTextureFormat.RGHalf); }
                }
                for (int i = 0; i < SgsBlur; i++)
                {
                    Atlas to = i % 2 == 0 ? sgsSmA : sgsSmB;
                    sgsSmoothK.I3("uN", Nx, Ny, Nz).Tex("uIn", sgsCarry).Run(to);
                    sgsCarry = to;
                }
            }
            bool busy = FindBusy(dt, count, sprayOn, sgsCarry);
            {
                Atlas map = busy ? busy1 : solid;
                foreach (var k in new[] { consK, advS0, HoldBack && Cons && Mac ? advS1h : advS1, holdsumK, react }) k.Tex("uBusyMap", map).F("uBusyOn", busy ? 1f : 0f);
                react.F("uBare", Tune.ReactBare);
            }
            if (Part != null && busyMade) Part("the blocks found", busy1.Tex);
            if (Cons)
            {
                consK.Tex("uA", a[0]).Tex("uB", b[0]).Tex("uS", s).I3("uM", Mx, My, Mz).F("uTAmb", TAmb).I("uR", R).F("uDtPrev", dtPrev)
                     .I("uRoundSeed", roundSeed).F("uRoundOn", RoundSmoke ? 1f : 0f).F("uRoundShare", RoundShare ? 1f : 0f).F("uMadeRoom", MadeRoom ? 1f : 0f).I3("uBusyAt", shX * R, shY * R, shZ * R);
                // (a window about to move: this pass's cells are still where they were, the map's blocks where they will be)
                if (busy && shX == 0 && shY == 0 && shZ == 0) consK.RunBlocks(busy1, 8, aScratch, bScratch); else consK.Run(aScratch, bScratch);
                fromA = aScratch; fromB = bScratch;
                if (Part != null) Part("smoke per volume", bScratch.Tex);
            }
            // (p159: the second stage that also writes what its hold changed, into a[0] and b[0], which hold nothing
            // the carrying reads when the smoke is carried per volume: cons.comp has put it in aScratch, bScratch)
            bool hold = HoldBack && Cons && Mac;
            Kernel advS1u = hold ? advS1h : advS1;
            float tile = 6f * SgsLmax;                          // (the noise's own, for the longest of the eddies; the shorter ones' fit into it whole)
            Vector3 eddiesFrom = SgsStay && tile > 0f ? new Vector3(Mathf.Repeat(Origin.x - shX * H, tile), Mathf.Repeat(Origin.y - shY * H, tile), Mathf.Repeat(Origin.z - shZ * H, tile)) : Vector3.zero;
            foreach (var k in new[] { advS0, advS1u })
                WithOuter(Common(k, dt, true), true, true).V("uSgsFrom", eddiesFrom).Tex("uVel", vel[0]).Tex("uA", fromA).Tex("uB", fromB).Tex("uSgs", sgsCarry).Tex("uCurl", curl).I3("uM", Mx, My, Mz)
                    .F("uJoinFade", JoinFade).V("uJoinLo", Outer != null ? new Vector3(1f, Ground ? 0f : 1f, 1f) : Vector3.zero).V("uJoinHi", Outer != null ? Vector3.one : Vector3.zero)
                    .I("uFineN", UnityEngine.Time.frameCount - fineFrame <= 2 ? fineN : 0).V("uFineLo0", fineLo[0]).V("uFineHi0", fineHi[0]).V("uFineLo1", fineLo[1]).V("uFineHi1", fineHi[1])
                    .F("uSgsCap", SgsCap).F("uSgsGain", SgsGain).F("uSgsLmax", SgsLmax).F("uSgsPhase", Time * SgsRate).I("uSgsOct", SgsOct).F("uCons", Cons ? 1f : 0f).F("uGhost", Ghost ? 1f : 0f).F("uLean", Lean ? 1f : 0f).F("uLeanHeat", LeanHeat).F("uLeanVap", LeanVap).F("uLeanNear", LeanNear ? 1f : 0f).I("uPieces", Pieces).F("uMac", Mac ? 1f : 0f).F("uMacEdge", MacEdge ? 1f : 0f);
            // (a test's paths in pieces are traced twice, as they were)
            if (lentWay == null) lentWay = Atlas.Borrow("smoke's way", 1, Mx, My, Mz, RenderTextureFormat.ARGBHalf, FilterMode.Point);
            if (busy) advS0.RunBlocks(busy1, 8, aHat, bHat, lentWay[0], false); else advS0.Run(aHat, bHat, lentWay[0]);
            advS1u.Tex("uWay", lentWay[0]).F("uWayOn", Tune.KeepWay > 0.5f && Tune.TracePieces < 1.5f ? 1f : 0f);
            if (Part != null) Part("smoke carried there", bHat.Tex);
            if (hold)
            {
                // (the outermost window reads no outer window, and WithOuter binds its own a[0], b[0] there: not volumes this pass may write)
                if (Outer == null) advS1h.Tex("uOutA", aScratch).Tex("uOutB", bScratch);
                advS1h.Tex("uAhat", aHat).Tex("uBhat", bHat).F("uHoldSigned", HoldSigned ? 1f : 0f);
                if (busy) advS1h.RunBlocks(busy1, 8, a[1], b[1], a[0], b[0]); else advS1h.Run(a[1], b[1], a[0], b[0]);
            }
            else { advS1.Tex("uAhat", aHat).Tex("uBhat", bHat); if (busy) advS1.RunBlocks(busy1, 8, a[1], b[1]); else advS1.Run(a[1], b[1]); }
            if (Part != null) Part("and back", b[1].Tex);
            {
                // (by counting periods, not by catching the clock in a period's first moments: after a long frame the
                // step is cut short of the clock's jump, the moment was missed, and the layer lived two periods and was
                // stretched twice as far)
                float span = Clock - TcAskedAt < 0.25f ? Mathf.Min(TcSpan, TcAsked) : TcSpan, at = Clock / TcPeriod;
                // (ahead of the others: by where this step ends, so that no old layer is shown again after its weight has gone through nothing)
                if (span < 0.999f * TcPeriod) { tcAhead = Mathf.Repeat(tcAhead + dt * (1f / span - 1f / TcPeriod), 1f); at += dt / TcPeriod; }
                at += tcAhead;
                int turn0 = Mathf.FloorToInt(at), turn1 = Mathf.FloorToInt(at + 0.5f);
                var fresh = new Vector4(turn0 != lastTurn0 ? 1f : 0f, turn1 != lastTurn1 ? 1f : 0f, 0f, 0f);
                lastTurn0 = turn0; lastTurn1 = turn1;
                WithOuter(Common(advTc, dt, true), true).Tex("uVel", vel[0]).Tex("uTc0", tc0[0]).Tex("uTc1", tc1[0]).V("uFresh", fresh)
                    .Tex("uSgsT", sgs).F("uStrainPer", LumpStrain > 0f ? dt / (SgsCs * H * LumpStrain) : 0f).Run(tc0[1], tc1[1]);
                Swap(tc0); Swap(tc1);
                Clock += dt;
            }
            if (Part != null) Part("lumps carried", tc0[0].Tex);
            a[0].SwapWith(a[1]); b[0].SwapWith(b[1]); Swap(vel);
            // ((p206, Tune.CopySwell) what this window holds as a finer window's copy, left as taken, in every step until
            // its next takes (BeginTaken): not once the window moves, the boxes lying where it was. Out of the hold's block
            // sums and react's take-back alike.)
            if (shX != 0 || shY != 0 || shZ != 0) { takenN = 0; seamN = 0; }
            int heldN = Tune.CopySwell > 0.5f ? takenN : 0;
            if (heldN > 0) TakenSteps++;
            int seamsHeld = Tune.SeamHeld > 0.5f ? seamN : 0;
            if (seamsHeld > 0) SeamSteps++;
            if (hold)
            {
                // (what the hold changed is now in a[1], b[1]; added up block by block, with what the blocks hold, for react.comp)
                int hx = (Mx + 3) / 4, hy = (My + 3) / 4, hz = (Mz + 3) / 4;
                if (holdDA == null)
                {
                    holdDA = new Atlas(hx, hy, hz, RenderTextureFormat.ARGBFloat, FilterMode.Point); holdDB = new Atlas(hx, hy, hz, RenderTextureFormat.ARGBFloat, FilterMode.Point);
                    holdPA = new Atlas(hx, hy, hz, RenderTextureFormat.ARGBFloat, FilterMode.Point); holdPB = new Atlas(hx, hy, hz, RenderTextureFormat.ARGBFloat, FilterMode.Point);
                    holdPC = new Atlas(hx, hy, hz, RenderTextureFormat.ARGBFloat, FilterMode.Point);      // (p205)
                    holdPD = new Atlas(hx, hy, hz, RenderTextureFormat.ARGBFloat, FilterMode.Point);
                    holdMA = new Atlas(hx, hy, hz, RenderTextureFormat.ARGBFloat, FilterMode.Point);      // (p223)
                    holdTA = new Atlas(hx, hy, hz, RenderTextureFormat.ARGBFloat, FilterMode.Point);
                }
                WithTaken(holdsumK, heldN, seamsHeld).I3("uN", Nx, Ny, Nz).Tex("uDA", a[1]).Tex("uDB", b[1]).Tex("uA", a[0]).Tex("uB", b[0]).I3("uM", Mx, My, Mz).I3("uHN", hx, hy, hz).F("uTAmb", TAmb)
                        .Tex("uSolid", solid).F("uHoldOpen", HoldOpen ? 1f : 0f)
                        .F("uHoldCap", Tune.HoldCap).F("uHoldTo", HoldSigned && HoldTo ? 1f : 0f)      // (p223)
                        ;
                if (busy) { if (holdOuts == null) holdOuts = new[] { holdDA, holdDB, holdPA, holdPB, holdPC, holdPD, holdMA, holdTA }; holdsumK.RunBlocks(busy1, 2, holdOuts); }
                else holdsumK.Run(holdDA, holdDB, holdPA, holdPB, holdPC, holdPD, holdMA, holdTA);
                if (Budget)
                {
                    // (the books: the white smoke's channel, y, of each block's sums, per volume as Weigh's)
                    var hd = ReadAtlas(holdDB).ToArray();
                    var hp = ReadAtlas(holdPB);
                    double made = 0, take = 0;
                    for (int i = 1; i < hd.Length; i += 4)
                    {
                        made += hd[i];
                        if (hp[i] > 1e-20f) take += Math.Max(-hp[i], Math.Min(hp[i], hd[i]));
                    }
                    double kg = Math.Pow(H / R, 3) * RhoAmb / 1000.0;
                    BHoldMade += made * kg; BHoldTake += take * kg;
                }
            }
            if (Budget)
            {
                var w1 = Weigh(a[0], b[0], dt, false); BCarried += w1[0] - BNow; BCarriedU += w1[2] - BNowU; BOwed += owedPrev; BNow = w1[0]; BNowU = w1[2];
                BIntoSolid += BSolid - solidAt; solidAt = BSolid;
                BIntoSide += BSide - sideAt; sideAt = BSide;
            }
            int movedX = shX, movedY = shY, movedZ = shZ;     // what last step's volumes are off by now
            lastX = movedX; lastY = movedY; lastZ = movedZ;
            if (shX != 0 || shY != 0 || shZ != 0)
            {
                shiftK.Tex("uIn", p[0][0]).I3("uSN", Nx, Ny, Nz).I3("uSh", shX, shY, shZ).Run(p[0][1]);     // the pressure's warm start goes with the air
                Swap(p[0]);
                shX = shY = shZ = 0;
            }

            WithTaken(Emit(Common(react, dt), count), heldN, seamsHeld).Tex("uVelStart", vel[1])
                .Tex("ioA", a[0]).Tex("ioB", b[0]).Tex("uSolid", solid).I3("uM", Mx, My, Mz)
                .F("uIgnT", IgnT).F("uBurnRate", MixTime > 0f ? Mathf.Min(BurnRate, 1f / (MixTime * Mathf.Sqrt(2f * (H / R) / 9.81f))) : BurnRate).F("uStoich", Stoich).F("uHeat", Heat).F("uSootYield", SootYield).F("uFlameCap", Tune.FlameCap)      // (p224)
                .F("uHeatNoiseCap", Tune.HeatNoiseCap)                                 // (p227)
                .F("uCool", Cool).F("uCoolMin", CoolMin).F("uCoolNet", CoolNet).F("uEvap", Evap).F("uDustFall", DustFall).F("uDustHang", DustHang).V("uRaise", Raise).F("uDropFall", DropFall).F("uDropHang", DropHang).V("uSprayAt", SprayAt).V("uSprayUp", SprayUp).V("uSprayAxis", SprayAxis).V("uSprayLobe", SprayLobe).V("uSprayLoad", SprayLoad).V("uSprayFloor", SprayFloor).F("uSpraySeed", SpraySeed).V("uSprayJet", SprayJet).V("uSpall", Spall).V("uSprayGrey", SprayGrey).V("uSprayBillow", SprayBillow).V("uSpraySpread", SpraySpread).F("uOxy", Oxy).F("uSootOx", SootOx).F("uQvAmb", QvAmb).F("uPres", Pres)
                .F("uWaterYield", WaterYield).F("uMoist", Moist).F("uSeg", Seg).F("uSegMax", SegMax).F("uSegFuel", SegFuel).F("uSegAir", SegAir).F("uOwnNear", OwnNear).F("uOwnTrue", OwnTrue)
                .F("uOwnBurnt", OwnBurnt).F("uBallR", BallR).V("uSkin", Skin).Tex("uStir", sgs)      // (p265)
                .F("uStrat", Strat).F("uLapse", Lapse).F("uInvHs", InvHs).F("uQvDecay", QvDecay).F("uZRef", ZRef).I("uSeed", seed++).Tex("uVel", vel[0])
                .F("uRad", Rad).F("uSolidFill", SolidFill ? 1f : 0f).F("uPoolLie", PoolLie ? 1f : 0f).F("uSootOxOwn", SootOxOwn).F("uClump", Clump).F("uKgas", Kgas).V("uKir", Kir)
                .Tex("uDyn", dyn[0]).I3("uPrevShift", movedX, movedY, movedZ)
                .F("uMixOn", mixed ? 1f : 0f).Tex("uLossA", lossA).Tex("uLossB", lossB).Tex("uGainA", gainA).Tex("uGainB", gainB)
                .F("uHoldOn", hold ? 1f : 0f).Tex("uHDA", hold ? holdDA : a[0]).Tex("uHDB", hold ? holdDB : a[0]).Tex("uHPA", hold ? holdPA : a[0]).Tex("uHPB", hold ? holdPB : a[0])
                .Tex("uHPC", hold ? holdPC : a[0]).Tex("uHPD", hold ? holdPD : a[0]).F("uHoldTo", hold && HoldSigned && HoldTo ? 1f : 0f)      // (p205)
                .Tex("uHMA", hold ? holdMA : a[0]).Tex("uHTA", hold ? holdTA : a[0]).F("uHoldCap", hold ? Tune.HoldCap : 0f)      // (p223: 1 to 3)
                // (p173, Tune.SeaParts: the mist a blast at sea's flying drops shed, SprayParts.cs)
                .Tex("uSprayD", sprayOn ? SprayD0 : vel[0]).V("uSprayMist", new Vector4(sprayOn ? 1f : 0f, 1000f / (RhoAmb * H * H * H), sprayOn && SprayEarth ? 1f : 0f, sprayOn && !SprayEarth ? Mathf.Max(Tune.SeaPartsWet, 0f) / (H * H * H) : 0f));
            if (busy) react.RunBlocks(busy1, 8, aScratch, bScratch, s, true); else react.Run(aScratch, bScratch, s);
            a[0].SwapWith(aScratch); b[0].SwapWith(bScratch);
            if (busyMade && Tune.BusyCheck > 0.5f) CheckBusy();
            if (Budget)
            {
                var m2 = Weigh(a[0], b[0], dt, true); BReact += m2[0] - BNow; BReactU += m2[2] - BNowU; BNow = m2[0]; BNowU = m2[2]; owedPrev = m2[1]; weighed = true;
                BSolidCopies += BSolid - solidAt; solidAt = BSolid;
                BCopiesSide += BSide - sideAt; sideAt = BSide;
            }
            if (Part != null) Part("burning", b[0].Tex);

            Common(coarsen, dt).Tex("uA", a[0]).Tex("uB", b[0]).Tex("uS", s).Tex("uSolid", solid).I("uR", R).F("uQvAmb", QvAmb).F("uFuelW", FuelW)
                .Tex("uDynPrev", dyn[0]).I3("uPrevShift", movedX, movedY, movedZ).V("uKir", Kir).F("uKgas", Kgas)
                .F("uSeg", Seg).F("uSegFuel", SegFuel).F("uSegMax", SegMax).F("uSegAir", SegAir).F("uClump", Clump).F("uOwnBurnt", OwnBurnt).Run(dyn[1], beta[0], meanA, meanB);
            Swap(dyn);
            // (what the eddies below the grid mix this step, for the next step's react.comp to hand to the smoke cells)
            mixed = Mix > 0f;
            if (mixed)
                Common(mixK, dt).Tex("uMeanA", meanA).Tex("uMeanB", meanB).Tex("uSgsM", sgs).I3("uSgsOff", movedX, movedY, movedZ).Tex("uSolid", solid)
                    .F("uMix", Mix * LenMix / PrMix).F("uMixB", MixSmoke)
                    .Run(lossA, lossB, gainA, gainB);
            if (Part != null) Part("means and mixing", mixed ? gainB.Tex : meanB.Tex);
            bool four = smooth4 != null && Cheb && Tune.PackedP > 0.5f;
            if (four)
            {
                PackedLevels();
                pack4.Tex("uBeta", beta[0]).I3("uLN", ln[0][0], ln[0][1], ln[0][2]).Run(beta4[0][0]);
                for (int l = 1; l < ln.Count; l++)
                    restrictBeta4.Tex("uBeta", beta4[l - 1][0]).I3("uLN", ln[l][0], ln[l][1], ln[l][2]).F("uHarm", 1f).Run(beta4[l][0]);
            }
            else PlainLevels();
            for (int l = 1; l < ln.Count && !four; l++)
                restrictBeta.Tex("uBeta", beta[l - 1]).I3("uLN", ln[l][0], ln[l][1], ln[l][2]).F("uHarm", Cheb ? 1f : 0f).Run(beta[l]);

            bool conf = Confine > 0f;
            if (conf)
            {
                if (vortA == null)
                {
                    if (lendsWind) { lentVort = Atlas.Borrow("wind vort", 2, Nx, Ny, Nz, RenderTextureFormat.ARGBHalf, FilterMode.Point); vortA = lentVort[0]; vortF = lentVort[1]; }
                    else { vortA = new Atlas(Nx, Ny, Nz, RenderTextureFormat.ARGBHalf, FilterMode.Point); vortF = new Atlas(Nx, Ny, Nz, RenderTextureFormat.ARGBHalf, FilterMode.Point); }
                }
                WithOuter(Common(vortK0, dt), false).Tex("uVel", vel[0]).Run(vortA);
                Common(vortK1, dt).Tex("uVel", vel[0]).Tex("uVort", vortA).Tex("uBeta", beta[0]).F("uConfine", Confine).F("uConfCap", ConfCap).Run(vortF);
            }
            WithOuter(Emit(Common(forces, dt), count), false).Tex("uVel", vel[0]).F("uConfOn", conf ? 1f : 0f).Tex("uConf", conf ? vortF : vel[0]).Tex("uDyn", dyn[0]).Tex("uBeta", beta[0]).F("uGrav", Grav)
                .F("uOutPres", Outer != null ? OutPres : 0f).Tex("uOutP", (Outer ?? this).p[0][0]).Tex("uOutBeta", (Outer ?? this).beta[0])
                // (for a window inside an outer one the rule reads the outer window's wind OutFar cells beyond the face,
                // not at it: forces.comp says why)
                .F("uInlet", Inlet ? 1f : 0f).F("uOutFar", OutFar).F("uImpose", Impose ? 1f : 0f).F("uImposeSide", ImposeSide ? 1f : 0f).F("uImposeUp", ImposeUp ? 1f : 0f).F("uImposeSoft", ImposeSoft).F("uTopStill", TopStill ? 1f : 0f)
                .F("uMassMix", MassMix ? 1f : 0f).F("uMixHeat", Mix > 0f ? Mix * LenMix / PrMix : 0f).Tex("uSgsV", sgs).F("uVisc", SgsGain > 0f ? Visc : 0f).F("uViscMix", Mix > 0f ? Mix * MixWind * LenMix : 0f).V("uWindAmb", WindAmb)
                // (p172g, Tune.SeaCarry: the falling spray carries its air down with it, where its lobe is; spray.glsl)
                .V("uSprayCarry", SprayCarry).V("uSprayAt", SprayAt).V("uSprayUp", SprayUp).V("uSprayAxis", SprayAxis).V("uSprayLobe", SprayLobe)
                .V("uSprayLoad", SprayLoad).V("uSprayFloor", SprayFloor).F("uSpraySeed", SpraySeed).V("uSprayJet", SprayJet).V("uSprayGrey", SprayGrey)
                .V("uSprayBillow", SprayBillow).V("uSpraySpread", SpraySpread)
                // (p173, Tune.SeaParts: the drag of a blast at sea's flying drops on the air, SprayParts.cs)
                .Tex("uSprayD0", sprayOn ? SprayD0 : vel[0]).Tex("uSprayD1", sprayOn ? SprayD1 : vel[0])
                .V("uSprayPush", new Vector4(sprayOn && Tune.SeaPartsCouple > 0.5f ? 1f : 0f, 1f / (RhoAmb * H * H * H), 0f, 0f)).Run(vel[1]);
            Swap(vel);
            if (four)
                Common(div4, dt).Tex("uVel", vel[0]).Tex("uDyn", dyn[0]).I("uTopP", TopLid ? 1 : 0).I("uGroundP", Ground ? 1 : 0).Tex("uP0", p[0][0]).Tex("uBeta", beta4[0][0]).I3("uLN", ln[0][0], ln[0][1], ln[0][2])
                    .F("uScale", dt / H).Run(rhs4[0][0]);
            else Common(div, dt).Tex("uVel", vel[0]).Tex("uDyn", dyn[0]).I("uTopP", TopLid ? 1 : 0).Run(rhs[0]);
            if (Part != null) Part("forces", vel[0].Tex);
            for (int i = 0; i < vcycles; i++) { if (four) VCycle4(0, i == 0); else VCycle(0); }
            if (four)
            {
                unpack4.Tex("uP", pk[0][0]).Tex("uP0", p[0][0]).Tex("uBeta", beta[0]).F("uScale", dt / H).I3("uLN", ln[0][0], ln[0][1], ln[0][2]).Run(p[0][1]);
                Swap(p[0]);
            }
            if (Part != null) Part("pressure", vel[0].Tex);
            Common(project, dt).Tex("uVel", vel[0]).Tex("uP", p[0][0]).Tex("uBeta", beta[0]).Run(vel[1]);
            Swap(vel);
            Time += dt;
            dtPrev = dt;
            StepPasses = Kernel.Runs - runs0;
        }

        /// <summary>
        /// Take another window's smoke and wind where the two overlap. Both must be on the same grid, a whole number of
        /// velocity cells apart: the other's cell = this cell + <paramref name="off"/>.
        /// </summary>
        public void Overlay(FluidSim src, Vector3Int off)
        {
            // (Tune.BoxTakes: over the other's box alone, here from -off to its size less off, in either grid's cells)
            Vector3Int bs, ns, bw, nw;
            Vector3 o = off, far = new Vector3(src.Nx, src.Ny, src.Nz) - o;
            if (!BoxOf(-o * R, far * R, Mx, My, Mz, out bs, out ns)) return;
            BoxOf(-o, far, Nx, Ny, Nz, out bw, out nw);
            overlay2.Tex("uDst0", a[0]).Tex("uSrc0", src.a[0]).Tex("uDst1", b[0]).Tex("uSrc1", src.b[0]).I3("uDN", Mx, My, Mz)
                    .I3("uSrcN", src.Mx, src.My, src.Mz).I3("uOff", off.x * R, off.y * R, off.z * R);
            TakeSmoke(overlay2, bs, ns);
            overlay1.Tex("uDst0", vel[0]).Tex("uSrc0", src.vel[0]).I3("uDN", Nx, Ny, Nz).I3("uSrcN", src.Nx, src.Ny, src.Nz)
                    .I3("uOff", off.x, off.y, off.z).I("uSrcFar", src.FarOn ? 1 : 0).I("uDstFar", FarOn ? 1 : 0);
            TakeWindIn(overlay1, bw, nw);
        }

        // ---- (Tune.BoxTakes, session 384) A hand-over drawn over the box where the two windows meet alone. Every take was
        // drawn over the whole window, though a finer window covers an eighth of its outer one and two nests meet in a few
        // tenths of either or less: each a pass over 128^3 smoke cells at the high level. Now its kernel is drawn over the
        // box into the spare volumes (packed with box.hlsl's vertex program: Kernel.RunBox), and the box put back into the
        // window's own volumes (boxcopy.comp); off, over the whole window, the spares then the window's own (as before).
        // The kernels keep each cell outside the other window as it was, so the two ways come out alike.
        readonly Kernel boxcopy0, boxcopy1;                 // (null with a bundle packed before them: every take whole)
        /// <summary>(Tune.BoxTakes, for the log) The smoke's takes drawn over a box, the cells drawn and the cells of their windows.</summary>
        public static long BoxTakesMade, BoxCells, BoxWhole;
        /// <summary>(session 388, for the log) Hand-over passes drawn, all told: the smoke's and the wind's (each a take of one
        /// window into another, TakeFiner, Overlay or TakeAcross, over its box or its whole window).</summary>
        public static long SmokeTakes, WindTakes;
        /// <summary>(Tune.ProfileTakes, a profiled frame's) Called after each pass of a hand-over with what it was: Flight waits for
        /// the graphics card there and logs the time since the last (Flight.Mark).</summary>
        public static Action<string> PassDone;
        string TakeName(Kernel k, Vector3Int n, int nx, int ny, int nz)
        {
            return k.Name + " into " + H.ToString("0.##") + " m, " + (100.0 * n.x * n.y * n.z / ((double)nx * ny * nz)).ToString("0") + "%";
        }
        static readonly float Huge = 1e30f;

        /// <summary>(Tune.BoxTakes) The box of a volume's cells (its size nx, ny, nz) that holds the box from lo to hi (the
        /// volume's cells; hi past the last), two cells wider each way and cut to the volume. False if none is left: the
        /// windows do not meet.</summary>
        static bool BoxOf(Vector3 lo, Vector3 hi, int nx, int ny, int nz, out Vector3Int at, out Vector3Int n)
        {
            at = new Vector3Int(Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(lo.x, -1e6f)) - 2, 0, nx), Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(lo.y, -1e6f)) - 2, 0, ny),
                                Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(lo.z, -1e6f)) - 2, 0, nz));
            var end = new Vector3Int(Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(hi.x, 1e6f)) + 2, 0, nx), Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(hi.y, 1e6f)) + 2, 0, ny),
                                     Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(hi.z, 1e6f)) + 2, 0, nz));
            n = end - at;
            return n.x > 0 && n.y > 0 && n.z > 0;
        }

        /// <summary>(Tune.BoxTakes) The smoke's take, its kernel's values set: drawn over the box and put back, or (off) over the
        /// whole window and the spares made the window's own.</summary>
        void TakeSmoke(Kernel k, Vector3Int at, Vector3Int n)
        {
            SmokeTakes++;
            if (Tune.BoxTakes > 0.5f && k.Boxed && boxcopy1 != null)
            {
                BoxTakesMade++; BoxCells += (long)n.x * n.y * n.z; BoxWhole += (long)Mx * My * Mz;
                k.RunBox(at, n, a[1], b[1]);
                if (PassDone != null) PassDone(TakeName(k, n, Mx, My, Mz));
                boxcopy1.Tex("uSrc0", a[1]).Tex("uSrc1", b[1]).I3("uDN", Mx, My, Mz).RunBox(at, n, a[0], b[0]);
                if (PassDone != null) PassDone("its copy back");
            }
            else
            {
                k.Run(a[1], b[1]); a[0].SwapWith(a[1]); b[0].SwapWith(b[1]);
                if (PassDone != null) PassDone(TakeName(k, new Vector3Int(Mx, My, Mz), Mx, My, Mz));
            }
        }

        /// <summary>(Tune.BoxTakes) The wind's take, as TakeSmoke (nothing where the box is empty).</summary>
        void TakeWindIn(Kernel k, Vector3Int at, Vector3Int n)
        {
            if (n.x <= 0 || n.y <= 0 || n.z <= 0) return;
            WindTakes++;
            if (Tune.BoxTakes > 0.5f && k.Boxed && boxcopy0 != null)
            {
                k.RunBox(at, n, vel[1]);
                if (PassDone != null) PassDone(TakeName(k, n, Nx, Ny, Nz));
                boxcopy0.Tex("uSrc0", vel[1]).I3("uDN", Nx, Ny, Nz).RunBox(at, n, vel[0]);
                if (PassDone != null) PassDone("its copy back");
            }
            else
            {
                k.Run(vel[1]); Swap(vel);
                if (PassDone != null) PassDone(TakeName(k, new Vector3Int(Nx, Ny, Nz), Nx, Ny, Nz));
            }
        }

        /// <summary>(Tune.BoxTakes) Where another window's box lies in this one, of any frame: m = at + ux q.x + uy q.y + uz q.z is
        /// the other volume's cell coordinate of this volume's q (across.comp's uAt, uAx, uAy, uAz: this window's axes in the
        /// other's frame times its cell over the other's, at right angles, so q.x = ux . (m - at) / ux . ux); the other's box is
        /// 0 to srcN. Its eight corners' places here bound it.</summary>
        static bool AcrossBox(Vector3 at, Vector3 ux, Vector3 uy, Vector3 uz, Vector3 srcN, int nx, int ny, int nz, out Vector3Int lo, out Vector3Int n)
        {
            Vector3 mn = new Vector3(Huge, Huge, Huge), mx = -mn;
            float sx = 1f / Mathf.Max(ux.sqrMagnitude, 1e-12f), sy = 1f / Mathf.Max(uy.sqrMagnitude, 1e-12f), sz = 1f / Mathf.Max(uz.sqrMagnitude, 1e-12f);
            for (int i = 0; i < 8; i++)
            {
                var m = new Vector3((i & 1) != 0 ? srcN.x : 0f, (i & 2) != 0 ? srcN.y : 0f, (i & 4) != 0 ? srcN.z : 0f) - at;
                var q = new Vector3(Vector3.Dot(ux, m) * sx, Vector3.Dot(uy, m) * sy, Vector3.Dot(uz, m) * sz);
                mn = Vector3.Min(mn, q); mx = Vector3.Max(mx, q);
            }
            return BoxOf(mn, mx, nx, ny, nz, out lo, out n);
        }

        /// <summary>
        /// Take a finer window's smoke and wind where it lies inside this one (this window's cells are twice the size;
        /// <paramref name="off"/> is where this window's first cell starts, in the finer window's velocity cells).
        /// </summary>
        public void TakeFiner(FluidSim src, Vector3Int off, bool rim = false)
        {
            // (Tune.BoxTakes: over the finer window's box alone: this window's cell c is its cells 2c + off, in either grid)
            Vector3Int bs, ns, bw, nw;
            Vector3 offS = (Vector3)off * src.R, offW = off;
            if (!BoxOf(-0.5f * offS, 0.5f * (new Vector3(src.Mx, src.My, src.Mz) - offS), Mx, My, Mz, out bs, out ns)) return;
            BoxOf(-0.5f * offW, 0.5f * (new Vector3(src.Nx, src.Ny, src.Nz) - offW), Nx, Ny, Nz, out bw, out nw);
            restrict1.Tex("uDst0", a[0]).Tex("uSrc0", src.a[0]).Tex("uDst1", b[0]).Tex("uSrc1", src.b[0]).I3("uDN", Mx, My, Mz).F("uTAmb", TAmb)
                     .F("uRim", rim ? 1f : 0f).Tex("uSrcVel", src.vel[0]).I3("uSrcVN", src.Nx, src.Ny, src.Nz).I("uSrcR", src.R).V("uDrift", src.Drift)
                     .I3("uSrcN", src.Mx, src.My, src.Mz).I3("uOff", off.x * src.R, off.y * src.R, off.z * src.R)
                     .I("uRoundSeed", roundSeed = (roundSeed + 1) & 0xFFFFF).F("uRoundOn", RoundSmoke ? 1f : 0f).F("uRoundShare", RoundShare ? 1f : 0f);
            TakeSmoke(restrict1, bs, ns);
            if (!TakeWind) return;
            restrict0.Tex("uDst0", vel[0]).Tex("uSrc0", src.vel[0]).I3("uDN", Nx, Ny, Nz).I3("uSrcN", src.Nx, src.Ny, src.Nz)
                     .I3("uOff", off.x, off.y, off.z).I("uMarginUp", MarginUp).F("uMarginOut", MarginOut).I("uSrcFar", src.FarOn ? 1 : 0).I("uDstFar", FarOn ? 1 : 0)
                     .I("uRoundSeed", roundSeed = (roundSeed + 1) & 0xFFFFF).F("uRoundWindOn", RoundWind && windHalf ? 1f : 0f);
            TakeWindIn(restrict0, bw, nw);
        }

        /// <summary>The move still to be applied (the next step's advection does it), metres: the fields are where the window
        /// was before it, at Origin less this.</summary>
        public Vector3 Pending { get { return new Vector3(shX, shY, shZ) * H; } }

        readonly Kernel across0, across1;
        /// <summary>
        /// (Tune.NestShare, session 384) Take another window's smoke and wind where it lies over this one, whatever its frame
        /// and its cell size (across.comp): each cell the mean of so many points in it, the other's where a point lies in its
        /// box and this window's own where not; the smoke by mass. <paramref name="at"/>: this window's fields' low corner in
        /// the other window's fields' metres; <paramref name="ax"/>, <paramref name="ay"/>, <paramref name="az"/>: this
        /// window's axes in the other's frame.
        /// </summary>
        public void TakeAcross(FluidSim src, Vector3 at, Vector3 ax, Vector3 ay, Vector3 az)
        {
            TakeAcross(src, at, ax, ay, az, Vector3.zero, Vector3.zero, false, Vector3.zero, Vector3.zero);
        }

        /// <summary>
        /// (p202, Tune.SeamBand) As TakeAcross, a point taken only <paramref name="inLo"/> and <paramref name="inHi"/> inside the
        /// other window's low and high faces (its velocity cells); and with <paramref name="band"/> only this window's cells
        /// within <paramref name="bandLo"/> of its low faces or <paramref name="bandHi"/> of its high faces (its velocity cells)
        /// take anything (across.comp's uInLo, uInHi, uBandOn, uBandLo, uBandHi).
        /// </summary>
        public void TakeAcross(FluidSim src, Vector3 at, Vector3 ax, Vector3 ay, Vector3 az, Vector3 inLo, Vector3 inHi, bool band, Vector3 bandLo, Vector3 bandHi, bool deep = false)
        {
            // ((p202b, Tune.SeamDeep) deep: past the band, the deeper of the two windows decides, across.comp's uSeamDeep)
            int inOn = inHi.x > 0f || inHi.y > 0f || inHi.z > 0f ? 1 : 0, seamDeep = deep ? 1 : 0;
            float hf = H / R, sf = src.H / src.R, rs = hf / sf, rw = H / src.H;
            // (Tune.BoxTakes: over the box that holds the other window's, in this one's cells: across.comp keeps every cell none
            // of whose points lie in the other's box)
            Vector3Int bs, ns, bw, nw;
            if (!AcrossBox(at / sf, ax * rs, ay * rs, az * rs, new Vector3(src.Mx, src.My, src.Mz), Mx, My, Mz, out bs, out ns)) return;
            AcrossBox(at / src.H, ax * rw, ay * rw, az * rw, new Vector3(src.Nx, src.Ny, src.Nz), Nx, Ny, Nz, out bw, out nw);
            // ((p207, Tune.AcrossAir) with Tune.OneAir every window keeps each cell's heat over the air at that cell's own
            // height, so the other window's heat is this one's as it stands; what each window calls its own air is the air at
            // its middle, and the two differ by the air's cooling between their middles)
            float srcT = Tune.AcrossAir > 0.5f && Tune.OneAir > 0.5f ? TAmb : src.TAmb;
            across1.Tex("uDst0", a[0]).Tex("uSrc0", src.a[0]).Tex("uDst1", b[0]).Tex("uSrc1", src.b[0]).I3("uDN", Mx, My, Mz).I3("uSrcN", src.Mx, src.My, src.Mz)
                   .V("uAt", at / sf).V("uAx", ax * rs).V("uAy", ay * rs).V("uAz", az * rs).I("uK", Mathf.Clamp(Mathf.CeilToInt(rs - 0.01f), 1, 3))
                   .F("uTAmb", TAmb).F("uSrcTAmb", srcT)
                   .V("uInLo", inLo * src.R).V("uInHi", inHi * src.R).I("uBandOn", band ? 1 : 0).V("uBandLo", bandLo * R).V("uBandHi", bandHi * R)
                   .I("uInOn", inOn).I("uSeamDeep", seamDeep).F("uDstV", 1f / R).F("uSrcV", 1f / src.R).I("uDstGround", Ground ? 1 : 0).I("uSrcGround", src.Ground ? 1 : 0)
                   .I("uRoundSeed", roundSeed = (roundSeed + 1) & 0xFFFFF).F("uRoundOn", RoundSmoke ? 1f : 0f).F("uRoundShare", RoundShare ? 1f : 0f);
            TakeSmoke(across1, bs, ns);
            if (!TakeWind) return;
            // (under the other window's top, as TakeFiner: MarginUp of this window's cells, in the other's)
            across0.Tex("uDst0", vel[0]).Tex("uSrc0", src.vel[0]).I3("uDN", Nx, Ny, Nz).I3("uSrcN", src.Nx, src.Ny, src.Nz)
                   .V("uAt", at / src.H).V("uAx", ax * rw).V("uAy", ay * rw).V("uAz", az * rw).I("uK", Mathf.Clamp(Mathf.CeilToInt(rw - 0.01f), 1, 3))
                   .V("uRx", ax).V("uRy", ay).V("uRz", az).F("uTopLim", src.Ny - MarginUp * rw).F("uMarginOut", MarginOut)
                   .I("uDstFar", FarOn ? 1 : 0).I("uSrcFar", src.FarOn ? 1 : 0)
                   .V("uInLo", inLo).V("uInHi", inHi).I("uBandOn", band ? 1 : 0).V("uBandLo", bandLo).V("uBandHi", bandHi)
                   .I("uInOn", inOn).I("uSeamDeep", seamDeep).F("uDstV", 1f).F("uSrcV", 1f).I("uDstGround", Ground ? 1 : 0).I("uSrcGround", src.Ground ? 1 : 0)
                   .I("uRoundSeed", roundSeed = (roundSeed + 1) & 0xFFFFF).F("uRoundWindOn", RoundWind && windHalf ? 1f : 0f);
            TakeWindIn(across0, bw, nw);
        }

        /// <summary>
        /// Take over another window's smoke and wind where this one covers it, whatever its cell size (adopt.comp).
        /// <paramref name="corner"/> is this window's low corner in the other window's metres.
        /// </summary>
        public void Adopt(FluidSim src, Vector3 corner, bool exact = false)
        {
            var box = new Vector3(src.Nx, src.Ny, src.Nz) * src.H;
            Vector3 move = new Vector3(corner.x / box.x, corner.y / box.y, corner.z / box.z);
            float hf = H / R;
            adopt2.Tex("uDst0", a[0]).Tex("uSrc0", src.a[0]).Tex("uDst1", b[0]).Tex("uSrc1", src.b[0]).I3("uDN", Mx, My, Mz)
                  .V("uScale", new Vector3(hf / box.x, hf / box.y, hf / box.z)).V("uMove", move).F("uNearest", exact ? 1f : 0f).Run(a[1], b[1]);
            a[0].SwapWith(a[1]); b[0].SwapWith(b[1]);
            adopt1.Tex("uDst0", vel[0]).Tex("uSrc0", src.vel[0]).I3("uDN", Nx, Ny, Nz)
                  .V("uScale", new Vector3(H / box.x, H / box.y, H / box.z)).V("uMove", move).F("uNearest", 0f).I("uDstFar", FarOn ? 1 : 0).Run(vel[1]);
            Swap(vel);
        }

        readonly Kernel brandsK, pieceCopyK;
        /// <summary>
        /// Lay into the smoke what burning fragments gave off in the step just taken (brands.comp): for each, where it
        /// was at the start of the step and the radius of what it leaves (window metres), where it is now and the heat
        /// in joules (p169: less than none for what takes heat from the air), and the grams of soot, white smoke, dust and
        /// (p169) fine drops of liquid (sixteen at most).
        /// </summary>
        public void Splat(Vector4[] from, Vector4[] to, Vector4[] given, int count)
        {
            count = Mathf.Min(count, 16);
            if (count <= 0) return;
            for (int i = 0; i < count; i++)
            {
                Params.SetPixel(i, 11, new Color(from[i].x, from[i].y, from[i].z, from[i].w));
                Params.SetPixel(i, 12, new Color(to[i].x, to[i].y, to[i].z, to[i].w));
                Params.SetPixel(i, 13, new Color(given[i].x, given[i].y, given[i].z, given[i].w));
            }
            Params.Apply(false);
            brandsK.Flat("kParams", Params).Tex("uSrc0", a[0]).Tex("uSrc1", b[0]).I3("uDN", Mx, My, Mz).F("uHf", H / R)
                   .F("uRhoA", RhoAmb).F("uTA", TAmb).I("uNumBr", count).F("uBrCap", BrCap).F("uBrCold", BrCold);
            // (session 614: round each of them alone, into the spare volumes, and those boxes put back)
            int deep = 1;
            for (int i = 0; i < count; i++)
            {
                float reach = 3f * from[i].w, at0 = Mathf.Max(Mathf.Floor((Mathf.Min(from[i].z, to[i].z) - reach) / (H / R)), 0f), at1 = Mathf.Min(Mathf.Ceil((Mathf.Max(from[i].z, to[i].z) + reach) / (H / R)), Mz);
                deep = Mathf.Max(deep, (int)(at1 - at0) + 1);
            }
            deep = Mathf.Min(deep, Mz);
            brandsK.RunPieces(count, deep, H / R, a[1], b[1]);
            pieceCopyK.Flat("kParams", Params).Tex("uSrc0", a[1]).Tex("uSrc1", b[1]).I3("uDN", Mx, My, Mz).RunPieces(count, deep, H / R, a[0], b[0]);
        }

        /// <summary>(p238) The solid cells (velocity cells, point-filtered): the light's setup (difsetup.comp) reads them.</summary>
        public Atlas SolidVol => solid;
        Texture2D solidTex;
        byte[] solidRaw;
        /// <summary>Which velocity cells are solid (terrain, a launch pad): mask[x + Nx * (y + Ny * z)] != 0 (null clears it).</summary>
        public void SetSolid(byte[] mask)
        {
            solidMask = mask; solidTop = -1;
            if (mask != null) for (int i = mask.Length - 1, y; i >= 0; i--) if (mask[i] != 0 && (y = i / Nx % Ny) > solidTop) solidTop = y;
            if (mask == null) { solid.Clear(Color.clear); return; }
            if (solidTex == null)
            {
                solidTex = new Texture2D(solid.Width, solid.Height, TextureFormat.R8, false, true);
                solidTex.filterMode = FilterMode.Point;
                solidRaw = new byte[solid.Width * solid.Height];
            }
            int t = solid.Tiles, w = solid.Width;
            for (int z = 0; z < Nz; z++)
                for (int y = 0; y < Ny; y++)
                {
                    int row = (z / t) * Ny + y, col = (z % t) * Nx, src0 = Nx * (y + Ny * z);
                    for (int x = 0; x < Nx; x++) solidRaw[row * w + col + x] = mask[src0 + x] != 0 ? (byte)255 : (byte)0;
                }
            solidTex.LoadRawTextureData(solidRaw); solidTex.Apply(false);
            Graphics.Blit(solidTex, solid.Tex);
        }

        static float[] ReadBack(Atlas a)
        {
            var old = RenderTexture.active;
            RenderTexture.active = a.Tex;
            var tex = new Texture2D(a.Width, a.Height, TextureFormat.RGBAFloat, false, true);
            tex.ReadPixels(new Rect(0, 0, a.Width, a.Height), 0, 0, false);
            RenderTexture.active = old;
            var data = tex.GetRawTextureData<float>().ToArray();
            UnityEngine.Object.Destroy(tex);
            return data;
        }

        /// <summary>
        /// For a test's log: what the fields hold, read back from the graphics card (slow). Fastest wind, hottest gas,
        /// kg of water as droplets and as vapour above the air's own, kg of white smoke, the pressure's range, and how
        /// many values are not numbers.
        /// </summary>
        public string Note()
        {
            var v = ReadBack(vel[0]);
            float fastest = 0f; int bad = 0;
            int fastAt = 0; Vector3 fastV = Vector3.zero;
            for (int i = 0; i < v.Length; i += 4)
            {
                float m = v[i] * v[i] + v[i + 1] * v[i + 1] + v[i + 2] * v[i + 2];
                if (float.IsNaN(m) || float.IsInfinity(m)) { bad++; continue; }
                if (m > fastest) { fastest = m; fastAt = i / 4; fastV = new Vector3(v[i], v[i + 1], v[i + 2]); }
            }
            // where the fastest wind is (cells from the window's low corner) and which way it blows
            int wv = vel[0].Width, fpx = fastAt % wv, fpy = fastAt / wv;
            string fastWhere = " at cell (" + (fpx % Nx) + ", " + (fpy % Ny) + ", " + ((fpy / Ny) * vel[0].Tiles + fpx / Nx) + ") of " + Nx + ", blowing (" + fastV.x.ToString("F0") + ", " + fastV.y.ToString("F0") + ", " + fastV.z.ToString("F0") + ")";
            var av = ReadBack(a[0]); var bv = ReadBack(b[0]);
            double liquid = 0, vapour = 0, white = 0; float hottest = 0f, coldest = 0f;
            for (int i = 0; i < av.Length; i += 4)
            {
                if (float.IsNaN(av[i]) || float.IsNaN(av[i + 3]) || float.IsNaN(bv[i + 2]) || float.IsNaN(bv[i + 1])) { bad++; continue; }
                if (av[i] > hottest) hottest = av[i];
                if (av[i] < coldest) coldest = av[i];
                // (by the cell's own density, a share of the air's: hot gas is thin, and weighed as cold air the pad's
                // window held 664 kg of white smoke where it has 562, ksp/build/run_s154)
                float wt = TAmb / Mathf.Max(TAmb + av[i], 0.25f * TAmb);
                vapour += wt * av[i + 3]; liquid += wt * bv[i + 2]; white += wt * bv[i + 1];
            }
            double cell = Math.Pow(H / R, 3) * RhoAmb / 1000.0;       // kg of gas in a smoke cell, over 1000 g/kg
            var pv = ReadBack(p[0][0]);
            float pLo = float.MaxValue, pHi = float.MinValue;
            for (int i = 0; i < pv.Length; i += 4) { if (float.IsNaN(pv[i])) { bad++; continue; } pLo = Mathf.Min(pLo, pv[i]); pHi = Mathf.Max(pHi, pv[i]); }
            return "wind up to " + Mathf.Sqrt(fastest).ToString("F1") + " m/s" + fastWhere + ", coldest " + coldest.ToString("F0") + " K, hottest +" + hottest.ToString("F0") + " K, droplets " + (liquid * cell).ToString("F0")
                   + " kg, vapour " + (vapour * cell).ToString("F0") + " kg, white smoke " + (white * cell).ToString("F0") + " kg, pressure " + pLo.ToString("G3") + " to "
                   + pHi.ToString("G3") + (bad > 0 ? ", NOT NUMBERS: " + bad : "");
        }

        public void Release()
        {
            foreach (var t in new[] { tc0[0], tc0[1], tc1[0], tc1[1], vel[0], vel[1], a[0], b[0], s, dyn[0], dyn[1], solid, sgs, mean[0], mean[1], lossA, lossB, gainA, gainB }) t.Release();
            if (lendsWind) { Atlas.GiveBack(lentHat); Atlas.GiveBack(lentRhoHat); Atlas.GiveBack(lentMeans); }
            else foreach (var t in new[] { velHat, velRhoHat, meanA, meanB }) t.Release();
            if (velMom != null) { velMom.Release(); velRho.Release(); }
            if (bud != null) bud.Release();
            if (lentSgsSm != null) { Atlas.GiveBack(lentSgsSm); lentSgsSm = null; sgsSmA = sgsSmB = null; }
            else if (sgsSmA != null) { sgsSmA.Release(); sgsSmB.Release(); }
            if (lentVort != null) { Atlas.GiveBack(lentVort); lentVort = null; vortA = vortF = null; }
            else if (vortA != null) { vortA.Release(); vortF.Release(); }
            foreach (var t in new[] { busy0, busy1, busyReach, busyMostA, busyMostB }) if (t != null) t.Release();
            if (holdDA != null) { holdDA.Release(); holdDB.Release(); holdPA.Release(); holdPB.Release(); holdPC.Release(); holdPD.Release(); holdMA.Release(); holdTA.Release(); }
            if (SprayD0 != null) { SprayD0.Release(); SprayD0 = null; }               // (p173)
            if (SprayD1 != null) { SprayD1.Release(); SprayD1 = null; }
            if (SprayRaw0 != null) { SprayRaw0.Release(); SprayRaw0 = null; }         // (p225b)
            if (SprayRaw1 != null) { SprayRaw1.Release(); SprayRaw1 = null; }
            SprayOn = false; SprayEarth = false;
            foreach (var pair in p) if (pair != null) { pair[0].Release(); pair[1].Release(); }
            foreach (var t in rhs) if (t != null) t.Release();
            foreach (var t in beta) if (t != null) t.Release();
            if (pk != null) for (int l = 0; l < pk.Count; l++) { Atlas.GiveBack(pk[l]); Atlas.GiveBack(rhs4[l]); Atlas.GiveBack(beta4[l]); }
            Atlas.GiveBack(lentFine);
            if (lentWay != null) Atlas.GiveBack(lentWay);
            UnityEngine.Object.Destroy(Params);
            if (solidTex != null) UnityEngine.Object.Destroy(solidTex);
            if (kernelsFrom != null) kernelsFrom.Give(kernelsMine);
        }
    }
}
