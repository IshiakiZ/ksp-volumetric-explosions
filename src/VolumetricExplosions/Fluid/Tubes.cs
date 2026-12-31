using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// p143 (2026-12-06; the owner's word of 2026-12-05, "all the bdarmory smoke is the previous volumetric smoke version's smoke,
    /// not our new smoke engine"): the smoke trails of BD Armory's missiles and rockets, out of the windows, laid and drawn by this
    /// engine (Tune.ArmoryTubes). A trail is kilometres long, a few metres across and lasts a minute: as windows it would take
    /// hundreds, each stepped every frame. It is not simulated. Each is a chain of nodes laid along the missile's way, and the
    /// smoke between two nodes is a Gaussian tube: extinction sigma0 exp(-d^2 / 2 r^2) at d from its axis, with the white smoke
    /// the motor made over that metre (its smoke a second over its speed through the air) spread over it, so that the tube's
    /// optical depth across, tau0 = Mec lambda / (sqrt(2 pi) r), falls as it widens (r^2 = r0^2 + 2 K t, Tune.TubeSpread) and
    /// it drifts with the wind. Its light (trails.comp): the sun's once-scattered light exactly (the sun's depth to a point of a
    /// Gaussian tube is an erf), and the rest (the sun's light scattered more than once, the sky's, the ground's) from a table
    /// made once by Monte Carlo, tools/tubes/tube_table.py (tube_light.bin, within a few per cent of the path tracer: METHOD.md p143),
    /// read for each node by trailprep.comp. The processor bins the segments by the picture's tiles, nearest first; a pixel
    /// samples each segment its ray passes at even shares of the segment's opacity along it (the optical depth along a ray
    /// through a Gaussian tube is an erf too, and the erf's inverse places the samples). The picture is laid into the windows'
    /// by view.comp where along each ray its smoke lies (as the far pass's is, p128), or alone onto the game's.
    /// p143b (2026-12-06): a smooth tube is a grey pipe (session 231). The tubes have lumps now: their smoke cut off at a lumpy
    /// face and swollen and pinched along their length, by a map of rounded lumps on rounded lumps laid on each trail by its
    /// arc length and the way round it (Tune.TubeLumps and the rest; trails.comp's header says how), and a piece of trail's
    /// ends fade in and out over a few of its radii (Tune.TubeFade).
    /// p143c (2026-12-06, session 232): the face lit by its own slopes (Tune.TubeRelief), the trails narrower (TubeSpread 0.12),
    /// and a piece begun a jet's reach behind the nozzle (Tune.TubeJet), where the launch window's smoke is.
    /// p143d (2026-12-06, session 233): round lumps (Tune.TubeLumpAspect; MakePuffs, LumpTile): they stood up as curtains on a
    /// level trail seen side-on.
    /// p143e (2026-12-06, session 234): the map's three octaves kept apart (r, g, b) and each faded as its lumps shrink in the
    /// picture (Tune.TubeLumpPxGone and the rest): from 400 m the finest lumps' slopes lit the trails as a grain of pixels.
    /// </summary>
    public sealed class Tubes
    {
        // ---------------------------------------------------------------- the light table
        static Texture2D table;
        static bool tableTried;
        static float omega = 0.999f, g1 = 0.72f, g2 = -0.25f, gMix = 0.12f;      // as the table was made with (its file says)
        // (p146) the soot's table (tube_light_soot.bin, made as the white smoke's with the soot's albedo, the same phase function):
        // the light of a burning thing's dark trail (Tune.ArmorySoot). None: those trails are the old engine's.
        static Texture2D tableSoot;
        static float omegaSoot = 0.22f;
        /// <summary>Soot's albedo (green), as its table was made with.</summary>
        internal static float SootAlbedo { get { return omegaSoot; } }
        static readonly float[] Tau0Grid = { 0.05f, 0.12f, 0.25f, 0.5f, 1f, 2f, 4f, 8f, 16f, 32f };
        static readonly float[] ThetaGrid = { 4f, 18f, 36f, 54f, 72f, 90f };
        /// <summary>For the log: how the table was read (or why it was not).</summary>
        public static string TableNote = "";

        /// <summary>
        /// The table (tube_light.bin in the mod's PluginData: 8.5 MB squeezed, 22 MB on the card), read once a game. False where it
        /// is missing or not of the shape trailprep.comp is written for: the trails are then the old engine's, as before.
        /// </summary>
        public static bool Load()
        {
            if (tableTried) return table != null;
            tableTried = true;
            string path = Path.Combine(SmokeFlight.Dir, "tube_light.bin");
            try
            {
                if (!File.Exists(path)) { TableNote = path + " is missing"; Debug.Log("[SmokeLab] missile trails: " + TableNote + "; they are the old engine's"); return false; }
                var sw = System.Diagnostics.Stopwatch.StartNew();
                table = ReadTable(path, "tube_light", out omega, out g1, out g2, out gMix);
                TableNote = "read in " + sw.ElapsedMilliseconds + " ms (albedo " + omega.ToString("F4") + ")";
                // (p146) the soot's, for a burning thing's trail (Tune.ArmorySoot): without it those are the old engine's
                string sootPath = Path.Combine(SmokeFlight.Dir, "tube_light_soot.bin");
                if (File.Exists(sootPath))
                {
                    try
                    {
                        sw.Reset(); sw.Start();
                        float sg1, sg2, sgm;
                        tableSoot = ReadTable(sootPath, "tube_light_soot", out omegaSoot, out sg1, out sg2, out sgm);
                        TableNote += "; the soot's in " + sw.ElapsedMilliseconds + " ms (albedo " + omegaSoot.ToString("F4") + ")";
                    }
                    catch (Exception e) { tableSoot = null; TableNote += "; the soot's not read (" + e.Message + "): burning things' trails the old engine's"; }
                }
                else TableNote += "; no soot table: burning things' trails the old engine's";
                // (p143b) the lumps' map, once a game with the table (at a flight's start: Flight.cs)
                if (puffs == null)
                {
                    try
                    {
                        sw.Reset(); sw.Start();
                        float[][] oct = MakePuffs(out puffMean, octMean);
                        var px = new Color[PuffN * PuffN];
                        for (int i = 0; i < px.Length; i++) px[i] = new Color(oct[0][i], oct[1][i], oct[2][i], 0f);
                        puffs = new Texture2D(PuffN, PuffN, TextureFormat.RGBAHalf, false, true)
                            { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, name = "SmokeLab/tube puffs", hideFlags = HideFlags.DontUnloadUnusedAsset };
                        puffs.SetPixels(px);
                        puffs.Apply(false, true);
                        TableNote += "; the lumps' map made in " + sw.ElapsedMilliseconds + " ms (its mean " + puffMean.ToString("F3") + ")";
                    }
                    catch (Exception e) { TableNote += "; the lumps' map not made (" + e.Message + "): smooth tubes"; puffs = null; }
                }
                Debug.Log("[SmokeLab] missile trails: the light table " + TableNote);
                return true;
            }
            catch (Exception e)
            {
                TableNote = "not read: " + e.Message;
                Debug.LogError("[SmokeLab] missile trails: the light table could not be read (" + e.Message + "); they are the old engine's");
                if (table != null) UnityEngine.Object.Destroy(table);
                table = null;
                return false;
            }
        }

        /// <summary>
        /// A light table as tube_export.py writes it (TUB2: its grids checked against trailprep.comp's), as a texture of half
        /// floats kept for the game's whole run, and the albedo and phase function it was made with (throws where it is not).
        /// </summary>
        static Texture2D ReadTable(string path, string name, out float om, out float a1, out float a2, out float am)
        {
            using (var f = File.OpenRead(path))
            using (var r = new BinaryReader(f))
            {
                var magic = r.ReadBytes(4);
                if (magic.Length != 4 || magic[0] != 'T' || magic[1] != 'U' || magic[2] != 'B' || magic[3] != '2') throw new Exception("not a TUB2 table");
                int nt = r.ReadInt32(), nth = r.ReadInt32(), nr = r.ReadInt32(), na = r.ReadInt32(), ng = r.ReadInt32(), nph = r.ReadInt32(), w = r.ReadInt32(), h = r.ReadInt32();
                if (nt != Tau0Grid.Length || nth != ThetaGrid.Length || nr != 18 || na != 8 || ng != 13 || nph != 25 || w != 450 || h != 6240)
                    throw new Exception("a table of another shape (" + nt + ", " + nth + ", " + nr + ", " + na + ", " + ng + ", " + nph + ")");
                for (int i = 0; i < nt; i++) if (Mathf.Abs(r.ReadSingle() - Tau0Grid[i]) > 1e-4f) throw new Exception("another tau0 grid");
                for (int i = 0; i < nth; i++) if (Mathf.Abs(r.ReadSingle() - ThetaGrid[i]) > 1e-3f) throw new Exception("another theta grid");
                float reach = r.ReadSingle(), gStep = r.ReadSingle(), pFirst = r.ReadSingle(), pStep = r.ReadSingle();
                if (Mathf.Abs(reach - 4.5f) > 1e-4f || Mathf.Abs(gStep - 15f) > 1e-3f || Mathf.Abs(pFirst + 180f) > 1e-3f || Mathf.Abs(pStep - 15f) > 1e-3f)
                    throw new Exception("another grid of directions");
                om = r.ReadSingle(); a1 = r.ReadSingle(); a2 = r.ReadSingle(); am = r.ReadSingle();
                int n = r.ReadInt32();
                int m = w * h * 3;
                var packed = new byte[2 * m];
                using (var inflate = new DeflateStream(new MemoryStream(r.ReadBytes(n)), CompressionMode.Decompress))
                {
                    int got = 0;
                    while (got < packed.Length) { int k = inflate.Read(packed, got, packed.Length - got); if (k <= 0) break; got += k; }
                    if (got != packed.Length) throw new Exception("cut short");
                }
                // (the half floats' high bytes all and then their low bytes all, three to a texel: RGBA half floats for the card)
                var texels = new byte[w * h * 8];
                for (int i = 0, j = 0; i < w * h; i++)
                {
                    int o = i * 8;
                    for (int c = 0; c < 3; c++, j++) { texels[o + 2 * c] = packed[m + j]; texels[o + 2 * c + 1] = packed[j]; }
                    texels[o + 6] = 0x00; texels[o + 7] = 0x3C;
                }
                // (kept for the game's whole run: never unloaded between scenes as unused)
                var tex = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true)
                    { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "SmokeLab/" + name, hideFlags = HideFlags.DontUnloadUnusedAsset };
                tex.LoadRawTextureData(texels);
                tex.Apply(false, true);
                return tex;
            }
        }

        // ---------------------------------------------------------------- (p143b) the lumps' map
        static Texture2D puffs;
        static float puffMean = 0.5f;
        static readonly float[] octMean = new float[3];      // (p143e) each octave's mean in the map (trails.comp's uOctM)
        const int PuffN = 256;
        const int PuffFirst = 6;                               // the map's first octave's lumps a tile along (each next's twice as many)
        /// <summary>Whether the tubes are drawn with lumps (trails.comp's face and beads): the map made, and Tune.TubeLumps or TubeBeads on.</summary>
        static bool Lumpy { get { return puffs != null && Tune.TubeLumps + Tune.TubeBeads > 0f; } }

        // (p143d) The map's lumps round the trail to every one along it: the face's tile along is then set (Draw) so that its
        // lumps, read round on the cylinder TubeWiden of the face's radii out, are as long as they are high seen side-on
        const float PuffRound = 4f / 3f;

        /// <summary>
        /// (p143b) The lumps' height map (trails.comp's uPuffs; proto/trail_lumps.py's make_puffs, the same recipe, another
        /// generator): rounded lumps on rounded lumps, tileable both ways. Per octave a jittered lattice of g by g points a tile,
        /// each the middle of a dome of radius 0.62 of a cell (its height sqrt(R^2 - d^2) / R), the octave's height over a place
        /// its highest dome's; the octaves (6, 12 and 24 points a tile, weighed 1, 0.5 and 0.25) summed, then laid between 0 and 1.
        /// Columns along the trail, rows round it. Domes, not the windows' cones (a row of thorns on a tube's outline:
        /// proto/out/trail_lumps_cmp2.png). Arithmetic alone (some 1.8 million domes looked at). (p143d) Round it, PuffRound
        /// times as many points (8, 16 and 32): the domes are round in the lattice's cells, so a tile is PuffRound times as
        /// long along as round where the lumps are round (in session 233, six round, the lumps stood up as curtains).
        /// (p143e) Returned as its three octaves apart, each laid as the whole is (the map is their sum less the lowest it
        /// reaches, mean its mean), their means in octMean: the kernel fades each as its lumps grow too small to show.
        /// </summary>
        static float[][] MakePuffs(out float mean, float[] octMean)
        {
            const int n = PuffN;
            const float R = 0.62f;
            var h = new float[n * n];
            var oct = new float[3][];
            var rng = new System.Random(5);
            int[] sizes = { PuffFirst, 2 * PuffFirst, 4 * PuffFirst };
            float[] weights = { 1f, 0.5f, 0.25f };
            for (int o = 0; o < sizes.Length; o++)
            {
                int g = sizes[o], gv = Mathf.RoundToInt(g * PuffRound);
                oct[o] = new float[n * n];
                var gx = new float[g * gv];
                var gy = new float[g * gv];
                for (int j = 0; j < gv; j++)
                    for (int i = 0; i < g; i++) { gx[i + g * j] = i + (float)rng.NextDouble(); gy[i + g * j] = j + (float)rng.NextDouble(); }
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float X = (x + 0.5f) * g / n, Y = (y + 0.5f) * gv / n;
                        int cx = (int)X, cy = (int)Y;
                        float best = 0f;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int ix = cx + dx, iy = cy + dy, wx = (ix % g + g) % g, wy = (iy % gv + gv) % gv;
                                float ex = X - (gx[wx + g * wy] + ix - wx), ey = Y - (gy[wx + g * wy] + iy - wy);
                                float d2 = R * R - ex * ex - ey * ey;
                                if (d2 > 0f) best = Mathf.Max(best, Mathf.Sqrt(d2) / R);
                            }
                        h[x + n * y] += weights[o] * best;
                        oct[o][x + n * y] = weights[o] * best;
                    }
            }
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (float f in h) { lo = Mathf.Min(lo, f); hi = Mathf.Max(hi, f); }
            float span = Mathf.Max(hi - lo, 1e-6f);
            double sum = 0.0;
            for (int i = 0; i < h.Length; i++) sum += (h[i] - lo) / span;
            mean = (float)(sum / h.Length);
            for (int o = 0; o < oct.Length; o++)
            {
                double so = 0.0;
                for (int i = 0; i < oct[o].Length; i++) { oct[o][i] /= span; so += oct[o][i]; }
                octMean[o] = (float)(so / oct[o].Length);
            }
            return oct;
        }

        /// <summary>
        /// (p143d) The face's lumps' tile along the trail, in the face's radii (trails.comp's uLump.w): a turn of the map round
        /// is 2 pi TubeWiden face radii where it is read (the cylinder the lumps reach out to), its lumps PuffRound times as
        /// many round as along, so the tile is TubeLumpAspect 2 pi TubeWiden / (PuffRound TubeAround) for lumps TubeLumpAspect
        /// times as long as they are high seen side-on (7.07 at 1: 15.5 of the tube's radii while the trail is young, about as
        /// in session 233, 25 once it is old).
        /// </summary>
        static float LumpTile
        {
            get { return Mathf.Max(Tune.TubeLumpAspect, 0.05f) * 2f * Mathf.PI * Mathf.Max(Tune.TubeWiden, 1f) / (PuffRound * Mathf.Max(Mathf.Round(Tune.TubeAround), 1f)); }
        }

        static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        /// <summary>(For the log, p143b.) The tubes' spread, their lumps' settings and their ends' fades.</summary>
        public static string LumpNote
        {
            get
            {
                string s = "spread " + Tune.TubeSpread.ToString("G3") + " m^2/s, ends faded over " + Tune.TubeFade.ToString("G3") + " radii, a piece begun "
                    + Tune.TubeJet.ToString("G3") + " nozzle radii behind the nozzle; relief " + Tune.TubeRelief.ToString("G3") + " (slopes over "
                    + Tune.TubeReliefStep.ToString("G3") + " of a tile); ";
                if (!Lumpy) return s + (puffs == null ? "smooth tubes (no lumps' map)" : "smooth tubes (Tune.TubeLumps and TubeBeads 0)");
                return s + "lumps " + Tune.TubeLumps.ToString("G3") + " (tile " + LumpTile.ToString("G3") + " face radii, as long as high times " + Tune.TubeLumpAspect.ToString("G3")
                    + ", " + Tune.TubeAround.ToString("G3") + " round, " + PuffRound.ToString("G3") + " as many lumps round as along, fill "
                    + Tune.TubeFill.ToString("G3") + "), beads " + Tune.TubeBeads.ToString("G3") + " (tile " + Tune.TubeBeadTile.ToString("G3") + "), layers from "
                    + Tune.TubeLumpAge.ToString("G3") + " s, widen at most " + Tune.TubeWiden.ToString("G3") + ", face " + Tune.TubeEdge.ToString("G3") + " radii to "
                    + Tune.TubeEdgeOld.ToString("G3") + " from " + Tune.TubeEdgeFrom.ToString("G3") + " to " + Tune.TubeEdgeTo.ToString("G3") + " s"
                    + "; an octave's lumps faded from " + Tune.TubeLumpPxWhole.ToString("G3") + " to " + Tune.TubeLumpPxGone.ToString("G3") + " pixels long (their light from "
                    + Tune.TubeReliefPxWhole.ToString("G3") + " to " + Tune.TubeReliefPxGone.ToString("G3") + ")";
            }
        }

        // ---------------------------------------------------------------- the trails
        const float MecWhite = 1.6f;                        // m^2 per g: the white smoke's mass extinction (SmokeLight.Mec.y)
        const float MecSoot = 9.5f;                         // (p146) m^2 per g: soot's (SmokeLight.Mec.x)
        const float MecWater = 0.35f;                       // (p218) m^2 per g: droplets' (SmokeLight.Mec.z)
        // (p253) anomalous diffraction's phase a metre of a drop's radius, 4 pi (m - 1) / wavelength (water's 1.333 at 550
        // nm), and the drops' density, g/m3 (optical.comp's uDrop)
        public const float DropPhase = 7.608e6f, DropRho = 1e6f;

        /// <summary>(p253, Tune.DropSize) the light a gram of drops takes, m2/g, as optical.comp has it: their radius from the
        /// water on each of the soot's particles (Tune.DropSootN a gram; water and soot alike a metre of the tube, g), by van
        /// de Hulst's anomalous diffraction; never less than MecWater (drops grown on few nuclei, a cloud's). The air's own
        /// nuclei, which the windows count as well, are left out: in a trail the soot's are some hundred times as many.</summary>
        public static float WaterMec(float water, float soot)
        {
            if (Tune.DropSize < 0.5f || water <= 1e-9f) return MecWater;
            double n = Mathf.Max(soot, 0f) * (double)Tune.DropSootN;
            if (n <= 0.0) return MecWater;
            double r = System.Math.Pow(0.2387324 * water / (DropRho * n), 1.0 / 3.0), p = DropPhase * r;
            double Q = p < 0.3 ? 0.5 * p * p : 2.0 - 4.0 * System.Math.Sin(p) / p + 4.0 * (1.0 - System.Math.Cos(p)) / (p * p);
            return Mathf.Max((float)(0.75 * Q / (DropRho * r)), MecWater);
        }
        const float Sqrt2Pi = 2.5066283f;
        static readonly Vector3 Grass = new Vector3(0.13f, 0.15f, 0.09f);      // the ground's albedo under them (Window.PrepareLight's away from a pad)
        static readonly Vector3 Concrete = new Vector3(0.30f, 0.30f, 0.27f);   // (p151b) a pad's or the runway's (Window.PrepareLight's on a pad)

        sealed class Node
        {
            public Vector3 Off;             // m from its trail's anchor, along the anchor's axes (as a window's frame: Ex, up, Ez)
            public double Born;             // the game's clock when it was laid
            public float R0;                // the trail's radius here as laid (its Gaussian's standard deviation), m
            public float Lambda;            // g of white smoke a metre of trail
            public float Wake;              // ((0.14.4)) laid into a craft's wake: its radius cubed grows by so much a second, m^3/s (0: by the air's eddies, as the others)
            // ((0.14.4)) such a one's: how long it is in filling the wake, s; its place along the trail as its lumps are laid by it, how much
            // shorter that is than the way itself (Stretch), and its lumps' widening (FeedLeak; KCard 0: none of these, Dist is its place)
            public float Fills, AlongCard, Stretch, KCard;
            public float Along { get { return KCard > 0f ? AlongCard : Dist; } }
            public float WakeWide(float age)
            {
                float c = age / (age + Mathf.Max(Fills, 1e-4f));
                return Mathf.Pow(R0 * R0 * R0 + Wake * age * c * c, 1f / 3f);
            }
            public bool Gap;                // nothing between this node and the one before (the trail was not fed meanwhile)
            public float Dist;              // (p143b) m along the trail from its first node as laid (the lumps are laid on it by this)
            public float Soot;              // (p146) its trail's kind, set each frame by Prepare: soot's share of its smoke's extinction
            public Vector3 Kg = new Vector3(-1f, 0f, 0f);  // (p218) a climb's: its soot, white smoke and the exhaust's water, g a metre
                                            // (x below 0: not a climb's node)
            public float HeatKg;            // (p218) a climb's: the exhaust's heat a metre, K kg (Exhaust.Heat times its kg a metre)
            public float Cond = -1f;        // (p218) a climb's: its water condensed now, g a metre (Condensed), and when that was worked out
            public double WetAt = -1.0;
            public float R0Card;            // (p218) the radius as laid that the card is given: one that makes a climb's trail as wide as
                                            // its own K does by the trails' spread (trails.comp sizes the lumps by uLump2.y)
            // (p219) a climb's: where it is in the game's world this frame (Prepare), and what the trail window that last held it had
            // there (TakeFrom): its extinction a metre (m), soot's share of that, its radius squared (m^2), the tube's own extinction
            // a metre then less its soot's, and when that was and how old the node was then (TakenExt below 0: nothing taken)
            public Vector3d World;
            public int WorldFrame = -1;
            public float TakenExt = -1f, TakenSoot, TakenR2, TakenModel, TakenAge;
            public double TakenAt;
                                            // (1 a burning part's soot, 0 white smoke; p147: a hit's puff, between)
            // this frame's
            public Vector3 P;               // from the camera, the game's axes
            public float R, Tau0;
            public float From, To;          // (p143b) where its piece of trail (between gaps) begins and ends, along it
            public bool Last;               // (p143b) its piece is the trail's last (its head at the nozzle, if it is being fed)
            public Vector3 Tan;             // along the trail, toward its newer end
            public int Index;               // its block in the light picture (-1: none)
            // its light, worked out when it is laid and again now and then
            public double LitAt = -1.0;
            // (p153b) a leak's mist: the share of its droplets' liquid not yet evaporated, and when that was last worked out
            public float Liquid = 1f;
            public double EvapAt = -1.0;
            public Vector3 SunE, Sky, Gnd, Up;
            // ((0.14.4), Tune.TubeFires) the light of the flames and fires near it, each frame (Fired): the way most of it comes from, what comes that way (lux, by colour), and what comes from all round over that
            public Vector3 FireTo, FireE;
            public float FireAll;
            // (p151) a still fire's column's (Off its foot): the law its soot rises by, the soot laid a second as it left the
            // flame (g), and the puffing's share of that then (FeedColumn)
            public ColumnLaw Law;
            public float Rate, Beat = 1f;
            // (p151b, Tune.ColumnMove) its own rise so far, moved on by the column's law as it is now (ColumnLaw.Move): zeta^(4/3)
            // over the plume's virtual origin, the bent-over rise's 3/2 power, the foot's zeta it was laid at, and when it was
            // last moved; the column's draught's sum when it was laid (Trail.GustSum); and where it is now from the anchor and
            // its spread (for ThinColumn)
            public float Z43, B15, Zf0;
            public double MovedAt;
            public Vector3 W0, ColAt;
            public float ColSig;
            // (p151c, Tune.TubeCarry) the way across its axis its lumps are laid round from, in its anchor's axes (as Off) and this
            // frame from the camera (Prepare carries it along the trail and keeps it); (Tune.ColumnCap) the first node of a
            // column's piece (FeedColumn), and whether this node's piece begins with one this frame (its head the cap's)
            public Vector3 Xr, Xw;
            public bool XrSet, First, Capped;
            public Node[] Cap;              // (p151c) a first node's cap over it, three nodes laid out afresh each frame (Prepare)
        }
        /// <summary>(p151c) The cap's nodes' heights over a column's first node, in the cap's face radii (a hemisphere's).</summary>
        static readonly float[] CapH = { 0.45f, 0.8f, 1f };

        /// <summary>
        /// (p151, Tune.ArmoryFireColumn) How a still fire's soot rises from its column's foot: Heskestad's plume, its soot carried up
        /// at Tune.ColumnRise of the speed on its axis, so that (z - z0)^(4/3) = zf^(4/3) + (4/3) A t, spread Tune.ColumnSpread
        /// (z - z0) (T0/Tair)^(1/2); in a wind U across it no higher than a bent-over plume (Briggs: 1.6 F^(1/3) t^(2/3) U^(-1/3)),
        /// spread as its rise over Tune.ColumnBent there. A fire's column makes a new one when its heat, its foot or the wind
        /// changes by more than a little; each node keeps the one it was laid with.
        /// </summary>
        sealed class ColumnLaw
        {
            public readonly float Qc;                       // kW: the fire's convective heat (0.7 of what it gives out)
            public readonly float Zf;                       // m: the column's foot over the plume's virtual origin
            public readonly float U;                        // m/s: the wind across it it was made for (its K and Dw)
            readonly float z43, a, f13, floor, bk;
            public float Z43Foot { get { return z43; } }
            public readonly float Sig0;                     // m: its soot's spread at the foot
            public readonly float K;                        // m^2/s: its lumps' widening, r^2 = Sig0^2 + 2 K t, fitted over its first 20 s
            public readonly float Dw;                       // m/s: the way along it its lumps are laid by (its soot's speed at ColumnLumpAt)

            public ColumnLaw(float qc, float zf, float r, float u)
            {
                Qc = Mathf.Max(qc, 1f);
                Zf = Mathf.Max(zf, 0.2f);
                U = Mathf.Max(u, 0f);
                z43 = Mathf.Pow(Zf, 4f / 3f);
                a = Mathf.Max(Tune.ColumnRise, 0.05f) * 1.03f * Mathf.Pow(Qc, 1f / 3f);
                f13 = Mathf.Pow(0.02776f * Qc, 1f / 3f);   // (g Qc / (rho cp T) at 1.2 kg/m^3, 1005 J/kg/K, 293 K; Qc in kW)
                bk = Mathf.Pow(1.6f * f13, 1.5f);           // (p151b: Briggs's rise's 3/2 power grows at bk U^(-1/2))
                floor = 0.3f * Mathf.Max(r, 0.05f);
                Sig0 = Spread(Zf);
                float dz, s20;
                At(20f, U, out dz, out s20);
                K = Mathf.Max((s20 * s20 - Sig0 * Sig0) / 40f, 0.01f);
                Dw = Mathf.Max(Speed(Mathf.Max(Tune.ColumnLumpAt, 0f), U), 0.2f);
            }

            /// <summary>The plume's soot spread in still air (its Gaussian's standard deviation, m), zeta over the virtual origin.</summary>
            float Spread(float zeta)
            {
                zeta = Mathf.Max(zeta, 0.05f);
                // (Heskestad's excess temperature on the axis: 24.9 Qc^(2/3) (z - z0)^(-5/3) K, Qc in kW; held to a flame's)
                float dT = Mathf.Min(24.9f * Mathf.Pow(Qc, 2f / 3f) * Mathf.Pow(zeta, -5f / 3f), 1000f);
                return Mathf.Max(Tune.ColumnSpread * zeta * Mathf.Sqrt(1f + dT / 288f), floor);
            }

            /// <summary>Its soot's rise over the foot (m) and spread (m) at age t (s), in a wind of u (m/s) across it.</summary>
            public void At(float t, float u, out float dz, out float sig)
            {
                t = Mathf.Max(t, 0f);
                float zeta = Mathf.Pow(z43 + (4f / 3f) * a * t, 0.75f), rs = zeta - Zf;
                dz = rs; sig = Spread(zeta);
                if (u < 0.05f || rs <= 1e-4f) return;
                float rb = 1.6f * f13 * Mathf.Pow(t, 2f / 3f) / Mathf.Pow(u, 1f / 3f);
                // (the lower of the two rises, smoothly: their fourth powers added as reciprocals; wb the bent-over plume's share)
                float q = Mathf.Max(rb / rs, 1e-3f), q4 = q * q * q * q, wb = 1f / (1f + q4);
                dz = rs * Mathf.Pow(1f + 1f / q4, -0.25f);
                sig = Mathf.Lerp(Spread(Zf + dz), Mathf.Sqrt(Sig0 * Sig0 + dz * dz / (Tune.ColumnBent * Tune.ColumnBent)), wb);
            }

            /// <summary>Its soot's speed along the column at age t (m/s): its rise's and the wind's together.</summary>
            public float Speed(float t, float u)
            {
                float d0, d1, s;
                At(t, u, out d0, out s);
                At(t + 0.05f, u, out d1, out s);
                float w = (d1 - d0) / 0.05f;
                return Mathf.Sqrt(w * w + u * u);
            }

            /// <summary>
            /// (p151b) A node's soot moved on by dt (s) in the column as it is now, in a wind u across it: zeta^(4/3) grows at (4/3) A
            /// (as At's), the bent-over rise's 3/2 power at (1.6 F^(1/3))^(3/2) U^(-1/2) (Briggs's, t^(2/3) U^(-1/3), to the 3/2).
            /// Exact over any dt while the law holds, so a long frame moves it as far as short ones.
            /// </summary>
            public void Move(ref float z43n, ref float b15n, float dt, float u)
            {
                if (dt <= 0f) return;
                z43n += (4f / 3f) * a * dt;
                if (u >= 0.05f) b15n += bk * dt / Mathf.Sqrt(u);
            }

            /// <summary>
            /// (p151b) Where a node so far risen is (Move): its rise over the foot it was laid at, zeta zf0 (m), its soot's spread (m)
            /// and its speed along the column (m/s), as At's for a node that rose by this law alone.
            /// </summary>
            public void Place(float z43n, float b15n, float zf0, float u, out float dz, out float sig, out float speed)
            {
                float zeta = Mathf.Pow(Mathf.Max(z43n, 1e-6f), 0.75f), rs = Mathf.Max(zeta - zf0, 0f);
                float ws = a * Mathf.Pow(Mathf.Max(zeta, 0.05f), -1f / 3f), w = ws;        // (d zeta / dt)
                dz = rs; sig = Spread(zf0 + rs);
                if (u >= 0.05f && rs > 1e-4f)
                {
                    float rb = Mathf.Pow(Mathf.Max(b15n, 1e-9f), 2f / 3f);
                    float q = Mathf.Max(rb / rs, 1e-3f), q4 = q * q * q * q, wb = 1f / (1f + q4);
                    dz = rs * Mathf.Pow(1f + 1f / q4, -0.25f);
                    sig = Mathf.Lerp(Spread(zf0 + dz), Mathf.Sqrt(Sig0 * Sig0 + dz * dz / (Tune.ColumnBent * Tune.ColumnBent)), wb);
                    // (the soft minimum's rate: d/dt (rs^-4 + rb^-4)^(-1/4) = (1 - wb) (dz/rs) rs' + wb (dz/rb) rb')
                    float wbent = (2f / 3f) * bk / (Mathf.Sqrt(u) * Mathf.Sqrt(Mathf.Max(rb, 1e-3f)));
                    w = (1f - wb) * (dz / rs) * ws + wb * (dz / Mathf.Max(rb, 1e-3f)) * wbent;
                }
                speed = Mathf.Sqrt(w * w + u * u);
            }
        }

        sealed class Trail
        {
            public int Id;
            public bool Climb;                              // (p218) the flown craft's trail: drawn only where no window awake holds it
            public float K = -1f, Life = -1f;               // (p218) its own widening (m^2/s) and life (s); below 0: Tune.TubeSpread, TubeLife
            public bool Soot;                               // (p146) a burning part's soot (dark: the soot table, MecSoot), not white smoke
            public float Seed;                              // (p143b) where in the lumps' map its lumps are taken from
            public CelestialBody Body;
            public double Lat, Lon, Alt;                    // its anchor: where it began, fixed to the ground as the air is
            public float GroundY = float.NaN;               // (p152) the ground under its anchor, m along its up (its shadow falls there)
            public Vector3d O, Ex, Ey, Ez;                  // the anchor and its axes in the game's world, this frame
            public readonly List<Node> Nodes = new List<Node>();
            public double FedAt, ThinnedAt;
            // ((0.14.4)) its newest end goes with a craft: that one's velocity, and the end as it was laid. Where craft are drawn carried on from
            // their last physics step, so is it (Riders.Since)
            public bool Rides;
            public Vector3 Going, LaidOff;
            public float LaidDist, LaidAlong;
            // (p147) a puff (a hit's): five nodes about its middle, laid out afresh each frame (Prepare), its own life and growth
            public bool Puff;
            public Vector3 PuffAt, PuffAxis;                // its middle (from the anchor, along its axes) and the way it is drawn out along
            public double PuffBorn;
            public float PuffLife, PuffR0, PuffBurst, PuffGrams, PuffShare;    // s; m; m; g of white smoke's worth; soot's share of it
            public float PuffFall, PuffKeep;                // (p147b) the seconds its coarse earth falls back in (0: none), and the share left
            // (p149) a gun's cloud: what is laid into it adds to its volume (its burst radius the cube root of the two's cubes), not
            // to its smoke in the same Gaussian as a hit's earth; and its middle where it was said, not HitLift lengths off a face
            public bool PuffVolume;
            public float PuffLift = -1f;                    // (lengths along its axis its middle stands off where it was said; < 0: Tune.HitLift)
            // (p151) a still fire's column (FeedColumn): its nodes placed each frame by their ColumnLaw, its law now
            public bool Column;
            public ColumnLaw Law;
            // (p151b, Tune.ColumnGust) its draught: a velocity across that wanders (an Ornstein-Uhlenbeck process, rms ColumnGust,
            // memory ColumnGustTime), and its sum over time; a node is carried by the sum since it was laid (Node.W0)
            public Vector3 Gust, GustSum;
            public double GustAt = -1.0;
            public System.Random Rng;
            // (p151b, Tune.ColumnPaved) its foot stands on something built (the runway): its light from below that much concrete
            public bool Paved;
            // (p153) a fuel leak's mist: its smoke fades as e^(-age / Evap) as its droplets evaporate (s; 0: a smoke that does not)
            public float Evap;
            // (p153b) and its vapour's density where it saturates the air (g/m^3, the last fed's air), and the fuel each gram of its
            // trail's white smoke stands for (its droplets' extinction over the white smoke's: MecWhite over theirs, a gram)
            public float SatRho, FuelPerWhite;
            // ((0.14.4)) in a craft's wake: how wide that is now (Node.Wake), when it was last told, and the width a second old its lumps
            // are laid for all along, and their widening
            public float WakeNow, WideCard, KCard;
            public double WakeAt = -1.0;

            /// <summary>Where the anchor is in the game's world now, and its axes (as Window.UpdateFrame's).</summary>
            public void Frame()
            {
                O = Body.GetWorldSurfacePosition(Lat, Lon, Alt);
                Ey = (O - Body.position).normalized;
                Vector3d axis = Body.bodyTransform.up;
                Ex = Vector3d.Cross(axis, Ey);
                if (Ex.sqrMagnitude < 1e-6) Ex = Vector3d.Cross(Body.bodyTransform.right, Ey);
                Ex = Ex.normalized;
                Ez = Vector3d.Cross(Ex, Ey).normalized;
            }
            public Vector3 ToOff(Vector3d world) { var d = world - O; return new Vector3((float)Vector3d.Dot(d, Ex), (float)Vector3d.Dot(d, Ey), (float)Vector3d.Dot(d, Ez)); }
            public Vector3 DirToOff(Vector3d v) { return new Vector3((float)Vector3d.Dot(v, Ex), (float)Vector3d.Dot(v, Ey), (float)Vector3d.Dot(v, Ez)); }
        }

        readonly Dictionary<int, Trail> byId = new Dictionary<int, Trail>();
        readonly List<Trail> trails = new List<Trail>();
        /// <summary>Stopped after an error (logged by SmokeFlight): the trails are the old engine's from then on, this flight.</summary>
        public bool Failed;
        /// <summary>Whether there is any trail to draw (the camera's hook is kept on for it).</summary>
        public bool Any { get { return trails.Count > 0; } }
        /// <summary>For the log: trails, nodes, and this frame's segments in view, their blocks of light, tile entries.</summary>
        public int Count { get { return trails.Count; } }
        public int NodeCount { get { int n = 0; foreach (var t in trails) n += t.Nodes.Count; return n; } }
        public int Segments, Lit, Entries;
        public int Fed;                                     // missiles' frames taken, all told
#if DEV
        /// <summary>(Development build: each trail's life, and how old and how high its oldest smoke is.)</summary>
        public string Ages()
        {
            double now = Planetarium.GetUniversalTime(); string s = "";
            foreach (var t in trails)
                if (t.Nodes.Count > 0) s += (t.Climb ? "climb" : "trail") + " life " + t.Life.ToString("F0") + " s, " + t.Nodes.Count + " nodes, the oldest " + (now - t.Nodes[0].Born).ToString("F1") + " s old and "
                    + (t.Alt + t.Nodes[0].Off.y).ToString("F0") + " m up, the newest " + (t.Alt + t.Nodes[t.Nodes.Count - 1].Off.y).ToString("F0") + " m; ";
            return s;
        }
#endif

        /// <summary>
        /// A missile's or rocket's motor this frame (Lab.Tube): its nozzle (the game's world), its velocity over the ground, the white
        /// smoke it makes a second (g), its nozzle's radius (m). Its trail goes on from where it was last frame, or begins here.
        /// </summary>
        public bool Feed(int id, CelestialBody body, Vector3d rim, Vector3d going, float white, float nozzle)
        {
            return Lay(id, body, rim, going, white, Mathf.Clamp(Tune.TubeWidth * nozzle, 0.3f, 3f), Tune.TubeJet * nozzle);
        }

        /// <summary>
        /// (p144) A burning flare this frame (Lab.FlareTube): where it is (the game's world), its velocity over the ground, the white
        /// smoke it makes a second (g), and how wide its smoke is as it leaves it (m, the Gaussian's standard deviation). No jet
        /// carries a flare's smoke back: its trail is laid from the flare on.
        /// </summary>
        public bool FeedFlare(int id, CelestialBody body, Vector3d at, Vector3d going, float white, float r0)
        {
            return Lay(id, body, at, going, white, Mathf.Clamp(r0, 0.05f, 3f), 0f);
        }

        /// <summary>
        /// (p218, Tune.ClimbTubes) The flown craft's engines this frame, together (SmokeFlight.FeedClimb): where they are (the game's
        /// world), their velocity over the ground and the white smoke they make a second (g). Its trail is laid as a missile's, but
        /// as wide as the windows hand it over (Tune.ClimbTubeR0), widening by its own K and lasting its own life, and it is drawn
        /// only where no window awake holds it (Shown): the windows lay and draw the young trail, the tube the old.
        /// </summary>
        public bool FeedClimb(int id, CelestialBody body, Vector3d at, Vector3d going, float soot, float white, float water, float heat)
        {
            // (laid by its extinction as white smoke's, the contrail's droplets left out: Prepare works its depth out from Kg)
            float eq = (MecSoot * soot + MecWhite * white) / MecWhite + 1e-3f;
            if (!Lay(id, body, at, going, eq, Mathf.Max(Tune.ClimbTubeR0, 0.3f), 0f)) return false;
            Trail tr;
            if (!byId.TryGetValue(id, out tr)) return true;
            tr.Climb = true; tr.K = Mathf.Max(Tune.ClimbTubeK, 0f); tr.Life = ClimbLife();
            // (the head, which goes with the nozzle, takes this frame's; the nodes laid with it this frame theirs too: the head's
            // smoke a metre over what it was laid with is seconds a metre)
            var ns = tr.Nodes;
            for (int i = ns.Count - 1; i >= 0; i--)
            {
                var nd = ns[i];
                if (i < ns.Count - 1 && nd.Kg.x >= 0f) break;
                float perM = nd.Lambda / eq;
                nd.Kg = new Vector3(soot * perM, white * perM, water * perM);
                nd.HeatKg = heat * perM;                    // (K kg/s over m/s: Exhaust.Heat times the exhaust's kg a metre)
                nd.Cond = -1f;
            }
            return true;
        }

        /// <summary>(p218) The windows' air's humidity (Window.Humidity), the share of what saturates it at the ground.</summary>
        public float Humidity = 0.65f;

        /// <summary>Saturation over liquid water, g of vapour a kg of air (react.comp's qsatP: Magnus).</summary>
        static float QSat(float T, float P)
        {
            T = Mathf.Max(T, 150f);
            float es = 610.94f * Mathf.Exp(17.625f * (T - 273.15f) / (T - 30.11f));
            return es >= P ? 1000f : Mathf.Min(622f * es / (P - 0.378f * es), 1000f);
        }

        /// <summary>(p218) The air at a point as the windows have it: height, temperature, pressure (Pa), density, its water
        /// (g/kg) and what saturates it (false above the atmosphere).</summary>
        bool Air(CelestialBody body, Vector3d at, out double alt, out float Ta, out float P, out float rho, out float qa, out float qs0)
        {
            return Air(body, at, Humidity, out alt, out Ta, out P, out rho, out qa, out qs0);
        }
        static bool Air(CelestialBody body, Vector3d at, float humid, out double alt, out float Ta, out float P, out float rho, out float qa, out float qs0)
        {
            alt = 0.0; Ta = P = rho = qa = qs0 = 0f;
            if (body == null || !body.atmosphere) return false;
            alt = body.GetAltitude(at);
            if (alt >= body.atmosphereDepth) return false;
            double pk = body.GetPressure(alt), Tk = Math.Max(body.GetTemperature(alt), 60.0);
            P = (float)Math.Max(pk * 1000.0, 1.0); Ta = (float)Tk;
            rho = (float)Math.Max(body.GetDensity(pk, Tk), 1e-5);
            qs0 = QSat(Ta, P);
            qa = Mathf.Min(humid * (float)Math.Exp(-Math.Max(alt, 0.0) / Window.HumidFall), 1f) * Mathf.Min(qs0, 60f);
            return true;
        }

        /// <summary>
        /// (p218) A climb's water condensed now, g a metre of its tube: the exhaust mixed with the air about it as its Gaussian has
        /// it (its share falling as exp(-u) from the axis, u = d^2 / 2 r^2), its water and its heat with it (the heat radiated
        /// away over Tune.ClimbTubeCool), and what the air there holds over what saturates it at its temperature condensed, its
        /// latent heat taken as the windows' (react.comp: 2.488 K a g/kg, one Newton step): the Schmidt-Appleman mixing line
        /// across the tube's section, 2 pi r^2 rho times the integral over u (24 samples). The air as the windows have it
        /// (Window.UpdateFrame: the game's, its humidity falling with height over Window.HumidFall).
        /// </summary>
        float Condensed(CelestialBody body, Vector3d at, Node nd, float r, float age)
        {
            return Condensed(body, at, nd.Kg.z, nd.HeatKg, r, age, Humidity);
        }
        /// <summary>The same of so much water and heat a metre (ClimbTrail).</summary>
        internal static float Condensed(CelestialBody body, Vector3d at, float water, float heatKg, float r, float age, float humid)
        {
            if (water <= 0f) return 0f;
            double alt;
            float Ta, P, rho, qa, qs0;
            if (!Air(body, at, humid, out alt, out Ta, out P, out rho, out qa, out qs0)) return 0f;
            float room = 2f * Mathf.PI * r * r * rho;                                       // kg of air a metre, the Gaussian's
            float w0 = water / room;                                                        // g/kg of the exhaust's water on its axis
            float t0 = heatKg * Mathf.Exp(-age / Mathf.Max(Tune.ClimbTubeCool, 1f)) / room;   // K over the air on its axis
            float U = Mathf.Clamp(Mathf.Log(w0 / (1e-3f * qs0 + 1e-9f)), 0f, 20f);
            if (U <= 0f) return 0f;
            const int N = 24;
            float du = U / N, sum = 0f;
            for (int k = 0; k < N; k++)
            {
                float e = Mathf.Exp(-(k + 0.5f) * du);
                float T = Ta + t0 * e, q = qa + w0 * e, qs = QSat(T, P);
                // ((session 613) nothing condenses above the boiling point: right behind the nozzle, where the "air" is all exhaust, this asked for more water a kilogram than the kilogram, and
                // half a kilogram a metre came down out of six hundred degrees: a white drum behind every liquid engine)
                if (q <= qs || qs >= 1000f) continue;
                float tc = T - 30.11f, dlog = 17.625f * 243.04f / (tc * tc);
                sum += (q - qs) / (1f + 2.488f * qs * dlog);
            }
            return Mathf.Min(room * sum * du, water + room * qa);
        }

        // ---------------------------------------------------------------- (p219) the trail windows' trail taken over
        sealed class TakeAsk
        {
            public Window W;
            public readonly List<Node> Nodes = new List<Node>();
            public readonly List<Trail> Trails = new List<Trail>();
            public readonly List<Vector3> At = new List<Vector3>(), Dir = new List<Vector3>();
            public readonly List<float> Reach = new List<float>(), Age = new List<float>(), Model = new List<float>();
            public int X, Y, Z, Tiles, Width;
            public float Cell, Fine;
            public double Time;
        }
        readonly Dictionary<Window, double> takenAt = new Dictionary<Window, double>();
        int takeNext, takesPending;
        /// <summary>For the log: the trail windows read back for the climb's tube, the answers taken, and the nodes that took one.</summary>
        public static int TakesAsked, TakesDone, NodesTaken;
        /// <summary>(p219c) For the log: the nodes asked for, by the window's extinction about them over the tube's own: under
        /// 0.25, 0.5, 0.8, 1.25, 2, 4 and over (TakeBins).</summary>
        public static readonly int[] TakeRatio = new int[7];
        static readonly float[] TakeBins = { 0.25f, 0.5f, 0.8f, 1.25f, 2f, 4f };
        /// <summary>(p219c, for the log) The reads under ClimbTubeTakeLeast: with nothing at all in the stencil, and with some, by the
        /// window's cells (up to 8 m, 16, 32 and over); and the reads taken: how far the trail's middle lay off the node, summed
        /// over the stencil's reach, and how many lay over half of it out.</summary>
        public static readonly int[] HoleEmpty = new int[3], HoleThin = new int[3];
        public static double TakenOffSum; public static int TakenOffFar;

        /// <summary>
        /// (p219, Tune.ClimbTubeTake) Once a frame after Prepare: the next trail window due for it, neither fading in nor being
        /// retired, has the level of its light's optical volume whose cells are its own read back, for every climb node two cells
        /// and more inside its box to take the trail there over as the window has it (TakeDone).
        /// </summary>
        public void TakeFrom(List<Window> keepers)
        {
            if (Tune.ClimbTubes < 0.5f || Tune.ClimbTubeTake < 0.5f || keepers == null || keepers.Count == 0 || takesPending > 2) return;
            bool anyClimb = false;
            foreach (var tr in trails) if (tr.Climb && tr.Nodes.Count > 1) { anyClimb = true; break; }
            if (!anyClimb) return;
            double now = Planetarium.GetUniversalTime();
            int frame = Time.frameCount;
            for (int tries = 0; tries < keepers.Count; tries++)
            {
                var w = keepers[(takeNext + tries) % keepers.Count];
                if (w == null || w.Asleep || w.Retire >= 0f || w.Presence < 0.999f || w.Light == null || w.Light.Fade < 0.999f) continue;
                double last;
                if (takenAt.TryGetValue(w, out last) && now - last < Tune.ClimbTubeTakeEvery && now >= last) continue;
                var o = w.Light.Optics;
                int R = Mathf.Max(w.Sim.R, 1), k = Mathf.RoundToInt(Mathf.Log(R, 2f)) - 1;
                Atlas lev = k < 0 ? o : o != null && o.Mip != null && k < o.Mip.Length ? o.Mip[k] : null;
                if (lev == null || lev.Tex == null || !lev.Tex.IsCreated() || lev.Format != RenderTextureFormat.ARGBHalf) continue;
                takeNext = (takeNext + tries + 1) % keepers.Count;
                if (takenAt.Count > 4 * keepers.Count + 8)
                {
                    var gone = new List<Window>();
                    foreach (var kv in takenAt) if (!keepers.Contains(kv.Key)) gone.Add(kv.Key);
                    foreach (var g in gone) takenAt.Remove(g);
                }
                takenAt[w] = now;
                float cell = w.Sim.H / R * (1 << (k + 1));
                var ask = new TakeAsk { W = w, X = lev.X, Y = lev.Y, Z = lev.Z, Tiles = lev.Tiles, Width = lev.Width, Cell = cell, Fine = w.Sim.H / R, Time = now };
                Vector3 size = w.Size;
                float margin = 0.25f * cell;
                foreach (var climb in trails)
                {
                    if (!climb.Climb) continue;
                    var ns = climb.Nodes;
                    for (int i = 0; i < ns.Count; i++)
                    {
                        var nd = ns[i];
                        if (nd.Kg.x < 0f || nd.WorldFrame != frame) continue;
                        Vector3 p = w.ToWin(nd.World);
                        if (Mathf.Min(Mathf.Min(Mathf.Min(p.x, size.x - p.x), Mathf.Min(p.y, size.y - p.y)), Mathf.Min(p.z, size.z - p.z)) < margin) continue;
                        var a = ns[Mathf.Max(i - 1, 0)]; var b = ns[Mathf.Min(i + 1, ns.Count - 1)];
                        if (a.WorldFrame != frame || b.WorldFrame != frame) continue;
                        Vector3 t = w.DirToWin((Vector3)(b.World - a.World));
                        if (t.sqrMagnitude < 1e-6f) continue;
                        ask.Nodes.Add(nd); ask.Trails.Add(climb); ask.At.Add(p); ask.Dir.Add(t.normalized);
                        ask.Reach.Add(Mathf.Max(3f * nd.R, 2.5f * cell));
                        ask.Age.Add(Mathf.Max((float)(now - nd.Born), 0f));
                        ask.Model.Add(MecWhite * nd.Kg.y + WaterMec(nd.Cond, nd.Kg.x) * Mathf.Max(nd.Cond, 0f));
                    }
                }
                if (ask.Nodes.Count == 0) return;
                takesPending++; TakesAsked++;
                UnityEngine.Rendering.AsyncGPUReadback.Request(lev.Tex, 0, r =>
                {
                    takesPending--;
                    if (r.hasError) return;
                    try { TakeDone(ask, r.GetData<ushort>()); TakesDone++; }
                    catch (Exception e) { Debug.LogError("[SmokeLab] the climb's tube could not take a trail window's trail: " + e); Tune.ClimbTubeTake = 0f; }
                });
                return;
            }
        }

        /// <summary>
        /// (p219) A trail window's optical volume read back: each node asked for takes the smoke about it, weighed by a tent two cells
        /// either way along the trail and within its reach across: its extinction a metre, soot's share by the absorption (the
        /// rest taken as white smoke's), its radius by the second moment about the trail's middle there, less a cell's own
        /// spread, and that middle as its place.
        /// </summary>
        void TakeDone(TakeAsk a, Unity.Collections.NativeArray<ushort> d)
        {
            float c = a.Cell, c3 = c * c * c, L = 2f * c;
            for (int n = 0; n < a.Nodes.Count; n++)
            {
                var nd = a.Nodes[n];
                Vector3 p = a.At[n], t = a.Dir[n];
                float reach = a.Reach[n];
                // (the cells about it outside the box are counted as well, without smoke, so that a node near a face, whose tent and
                // disc the face cuts, is scaled up by the share of them inside, as if the trail went on beyond it as it is inside;
                // the stencil's own box, axis by axis: the tent's reach along the trail and the disc's across)
                float bx = Mathf.Abs(t.x) * L + Mathf.Sqrt(Mathf.Max(1f - t.x * t.x, 0f)) * reach;
                float by = Mathf.Abs(t.y) * L + Mathf.Sqrt(Mathf.Max(1f - t.y * t.y, 0f)) * reach;
                float bz = Mathf.Abs(t.z) * L + Mathf.Sqrt(Mathf.Max(1f - t.z * t.z, 0f)) * reach;
                int x0 = Mathf.FloorToInt((p.x - bx) / c), x1 = Mathf.FloorToInt((p.x + bx) / c);
                int y0 = Mathf.FloorToInt((p.y - by) / c), y1 = Mathf.FloorToInt((p.y + by) / c);
                int z0 = Mathf.FloorToInt((p.z - bz) / c), z1 = Mathf.FloorToInt((p.z + bz) / c);
                double se = 0.0, sa = 0.0, s2 = 0.0, gAll = 0.0, gIn = 0.0;
                Vector3d s1 = Vector3d.zero;
                for (int z = z0; z <= z1; z++)
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            Vector3 q = new Vector3((x + 0.5f) * c - p.x, (y + 0.5f) * c - p.y, (z + 0.5f) * c - p.z);
                            float along = Vector3.Dot(q, t);
                            if (along <= -L || along >= L) continue;
                            Vector3 perp = q - along * t;
                            float rho2 = perp.sqrMagnitude;
                            if (rho2 > reach * reach) continue;
                            double g = 1.0 - Mathf.Abs(along) / L;
                            gAll += g;
                            if (x < 0 || y < 0 || z < 0 || x >= a.X || y >= a.Y || z >= a.Z) continue;
                            gIn += g;
                            int i = ((z / a.Tiles) * a.Y + y) * a.Width + (z % a.Tiles) * a.X + x;
                            float ex = Mathf.HalfToFloat(d[4 * i]), ab = Mathf.HalfToFloat(d[4 * i + 1]);
                            if (!(ex > 0f) || float.IsInfinity(ex)) continue;
                            double wgt = g * c3 * ex;
                            se += wgt; sa += wgt * Mathf.Clamp(ab / ex, 0f, 1f); s2 += wgt * rho2;
                            s1 += (Vector3d)perp * wgt;
                        }
                if (gIn < 0.45 * gAll) continue;
                // (p219c) the window's extinction about the node against the tube's own: a hole or another smoke left out
                float takenExt = (float)(se / L * gAll / gIn), own = MecSoot * Mathf.Max(nd.Kg.x, 0f) + a.Model[n];
                float ratio = own > 1e-6f ? takenExt / own : (takenExt > 1e-6f ? 1e3f : 0f);
                int bin = 0;
                while (bin < TakeBins.Length && ratio >= TakeBins[bin]) bin++;
                TakeRatio[bin]++;
                int sizeClass = c <= 8.5f ? 0 : c <= 16.5f ? 1 : 2;
                if (se <= 1e-6) { HoleEmpty[sizeClass]++; continue; }
                if (Tune.ClimbTubeTakeLeast > 0f && ratio < Tune.ClimbTubeTakeLeast) { HoleThin[sizeClass]++; continue; }
                if (Tune.ClimbTubeTakeMost > 0f && ratio > Tune.ClimbTubeTakeMost) continue;
                Vector3 mid = (Vector3)(s1 / se);
                float off = mid.magnitude / Mathf.Max(reach, 1e-3f);
                TakenOffSum += off; if (off > 0.5f) TakenOffFar++;
                // (its width as the window draws it: the fine cells' smoke, of which these cells are the means of two a side, which
                // spreads it by a quarter of a fine cell's square, drawn between their middles, which spreads it by a sixth; one fine
                // cell's smoke drawn so at the least)
                float hf = a.Fine, v = 0.5f * ((float)(s2 / se) - mid.sqrMagnitude);
                float r2 = Mathf.Max(Mathf.Max(v - hf * hf / 12f, hf * hf / 6f), 1f);
                float absShare = (float)(sa / se);
                nd.TakenExt = takenExt;
                nd.TakenSoot = Mathf.Clamp01((absShare - (1f - omega)) / Mathf.Max(omega - omegaSoot, 1e-3f));
                nd.TakenR2 = r2;
                nd.TakenAge = a.Age[n]; nd.TakenAt = a.Time; nd.TakenModel = a.Model[n];
                Vector3d dw = (Vector3d)a.W.DirFromWin(mid);
                Trail tr = a.Trails[n];
                nd.Off += new Vector3((float)Vector3d.Dot(dw, tr.Ex), (float)Vector3d.Dot(dw, tr.Ey), (float)Vector3d.Dot(dw, tr.Ez));
                NodesTaken++;
            }
        }

        int climbNodes, climbHidden, probeBelowI = -2;
        double dumpedAt = -1e9;
        System.Text.StringBuilder dumping;
        double climbLogged;
        // (for the log) last frame's tiles whose list of segments was full, the segments turned away from them, and the most
        // a tile was asked to hold (Tune.TubeMost cuts each list, nearest first)
        int tilesFull, tileTurned, tileAsked;
        int mergedNodes, mergeNodesIn;                      // (p220, for the log) last frame's nodes passed over, of the nodes looked at
        int[] tileAsks;
        string climbProbe = "", probeBelow = "";

        /// <summary>(p218) For the log: a climb's node, its height and age, what it holds a metre, its air and its axis's warmth
        /// and water over that air, and the nearest window box's face (metres inside it, negative outside).</summary>
        string Probe(CelestialBody body, Vector3d at, Node nd, float r, float ext, float age, float shown)
        {
            var sb = new System.Text.StringBuilder();
            double alt;
            float Ta, P, rho, qa, qs0;
            bool air = Air(body, at, out alt, out Ta, out P, out rho, out qa, out qs0);
            float room = 2f * Mathf.PI * r * r * Mathf.Max(rho, 1e-5f);
            float t0 = nd.HeatKg * Mathf.Exp(-age / Mathf.Max(Tune.ClimbTubeCool, 1f)) / room;
            sb.Append(alt.ToString("F0")).Append(" m up, ").Append(age.ToString("F1")).Append(" s old, r ").Append(r.ToString("F1"))
              .Append(" m, shown ").Append(shown.ToString("F2")).Append("; soot ").Append(nd.Kg.x.ToString("G3")).Append(" white ").Append(nd.Kg.y.ToString("G3"))
              .Append(" water ").Append(nd.Kg.z.ToString("G3")).Append(" condensed ").Append(nd.Cond.ToString("G3")).Append(" g/m, heat ")
              .Append(nd.HeatKg.ToString("G3")).Append(" K kg/m, extinction ").Append(ext.ToString("G3")).Append(" m");
            if (air)
                sb.Append("; air ").Append(Ta.ToString("F1")).Append(" K ").Append((P * 0.001f).ToString("F2")).Append(" kPa, water ").Append(qa.ToString("G3"))
                  .Append(" g/kg of ").Append(qs0.ToString("G3")).Append(" saturating; on the axis +").Append(t0.ToString("F2")).Append(" K, +")
                  .Append((nd.Kg.z / room).ToString("G3")).Append(" g/kg (saturating there ").Append(QSat(Ta + t0, P).ToString("G3")).Append(")");
            float best = float.NegativeInfinity;
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                Vector3d d = at - b.O;
                float x = (float)Vector3d.Dot(d, b.Ex), y = (float)Vector3d.Dot(d, b.Ey), z = (float)Vector3d.Dot(d, b.Ez);
                float inside = Mathf.Min(Mathf.Min(Mathf.Min(x, b.Size.x - x), Mathf.Min(y, b.Size.y - y)), Mathf.Min(z, b.Size.z - z));
                if (inside > best) best = inside;
            }
            if (boxes.Count > 0) sb.Append("; ").Append(best.ToString("F0")).Append(" m inside the nearest box");
            if (nd.TakenExt >= 0f)
                sb.Append("; taken ").Append((Planetarium.GetUniversalTime() - nd.TakenAt).ToString("F1")).Append(" s ago: extinction ")
                  .Append(nd.TakenExt.ToString("G3")).Append(" m, soot's share ").Append(nd.TakenSoot.ToString("F2")).Append(", r ")
                  .Append(Mathf.Sqrt(nd.TakenR2).ToString("F1")).Append(" m (the tube's own then ").Append(nd.TakenModel.ToString("G3")).Append(" m less its soot's)");
            return sb.ToString();
        }

        // (p218) the boxes of the windows awake this frame, for Shown: each one's low corner and axes in the game's world, its size,
        // how far inside it the tube is gone, and how much of the picture is its (coming in, fading out)
        struct Box { public Vector3d O, Ex, Ey, Ez, Mid; public Vector3 Size; public float Ramp, Weight, Reach2; }
        readonly List<Box> boxes = new List<Box>();

        /// <summary>(p218) The windows awake this frame, whose boxes hide a climb's tube (SmokeFlight.Draw, before Prepare).</summary>
        public void SetBoxes(List<Window> windows)
        {
            boxes.Clear();
            foreach (var w in windows)
            {
                if (w.Asleep) continue;
                Humidity = w.Humidity;
                float weight = w.Presence * Mathf.Clamp01(w.Light.Fade);
                if (weight <= 0.01f) continue;
                Vector3 size = w.Size;
                Vector3d o = w.WinToWorld(Vector3.zero), ex = w.WinToWorld(Vector3.right) - o, ey = w.WinToWorld(Vector3.up) - o, ez = w.WinToWorld(Vector3.forward) - o;
                float ramp = Mathf.Max(Tune.ClimbTubeRamp, 0f) * w.Sim.H, half = 0.5f * size.magnitude + ramp;
                boxes.Add(new Box { O = o, Ex = ex, Ey = ey, Ez = ez, Mid = w.WinToWorld(0.5f * size), Size = size,
                                    Ramp = ramp, Weight = weight, Reach2 = half * half });
            }
        }

        /// <summary>(p218) How much of a climb's tube is drawn at this point of the game's world: none inside a window awake (by its
        /// weight: coming in, or being retired), all outside every one; with Tune.ClimbTubeRamp over 0, coming in over so many
        /// of a window's cells outside its faces. Not within them: where two trail windows meet, the point is in both at
        /// once, and a ramp inside each face would draw the tube over their smoke along every such face.</summary>
        float Shown(Vector3d p)
        {
            float shown = 1f;
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                if ((p - b.Mid).sqrMagnitude > b.Reach2) continue;
                Vector3d d = p - b.O;
                float x = (float)Vector3d.Dot(d, b.Ex), y = (float)Vector3d.Dot(d, b.Ey), z = (float)Vector3d.Dot(d, b.Ez);
                float inside = Mathf.Min(Mathf.Min(Mathf.Min(x, b.Size.x - x), Mathf.Min(y, b.Size.y - y)), Mathf.Min(z, b.Size.z - z));
                float cover = b.Ramp > 0f ? Smooth01((inside + b.Ramp) / b.Ramp) : inside >= 0f ? 1f : 0f;
                if (cover <= 0f) continue;
                shown *= 1f - b.Weight * cover;
                if (shown <= 0f) return 0f;
            }
            return shown;
        }

        /// <summary>
        /// (p146) A burning part of a craft that is moving (Lab.ArmoryFire): where its fire is (the game's world), its velocity over
        /// the ground, the soot it makes a second (g), and how wide its smoke is as it leaves the flames (m). Its trail is soot:
        /// MecSoot's extinction and the soot table's light (albedo 0.22), dark as a burning ship's smoke is. False without the
        /// soot table (the old engine keeps the fire's smoke then).
        /// </summary>
        public bool FeedSoot(int id, CelestialBody body, Vector3d at, Vector3d going, float soot, float r0)
        {
            if (Failed || !Load() || tableSoot == null) return false;
            return Lay(id, body, at, going, soot, Mathf.Clamp(r0, 0.3f, 3f), 0f, true);
        }

        /// <summary>
        /// (p153, Tune.ArmoryLeaks) A fuel leak this frame where the air atomizes it (Lab.Leak): where it sprays from (the game's
        /// world), its velocity over the ground, the fuel it loses a second as mist (kg), how wide its mist is as it leaves the
        /// hole (m), and the air's pressure (kPa) and temperature (K) there. Its trail is laid from the leak on (no jet), white:
        /// its droplets (their Sauter mean Tune.LeakDrop at 100 m/s through the air, as the speed's inverse root) take out light
        /// as so much water, 3 / (rho_l d32) to the kilogram, laid as the white smoke that hides as much (MecWhite to the gram);
        /// its smoke fades as e^(-age / Evap) as they evaporate (Tune.LeakEvapK). Its trail's evaporating time is the last fed's.
        /// </summary>
        // ((0.14.4) widest: r0's most, m. drag: the area of the air the craft it pours from holds up, m^2: its mist is then as wide as that
        // craft's wake, not as the air's own small eddies spread a thin stream. A wake holds the momentum the drag gives it, half the
        // speed times that area to the metre second, and draws in the air beside it at Tune.WakeIn of its own speed: r^3 grows by
        // (3 WakeIn / 2 pi) drag speed t, and the Gaussian's standard deviation is 0.7 of that radius.)
        public bool FeedLeak(int id, CelestialBody body, Vector3d at, Vector3d going, float kgs, float r0, float pKpa, float tK, float widest = 1.5f, float drag = 0f)
        {
            if (Failed || body == null || kgs <= 0f) return false;
            float v = Mathf.Max((float)going.magnitude, 1f);
            float d32 = Mathf.Max(Tune.LeakDrop, 1e-6f) * Mathf.Sqrt(100f / Mathf.Clamp(v, 25f, 400f));
            float k = 3f / (800f * d32) * 1e-3f;           // m^2 per g of fuel (kerosene's 800 kg/m^3)
            float evap = LeakEvap(d32, pKpa, tK);
            LeakEvapLast = evap; LeakKgsLast = kgs;
            if (!Lay(id, body, at, going, 1000f * kgs * k / MecWhite, Mathf.Clamp(r0, 0.05f, widest), 0f)) return false;
            Trail tr;
            if (byId.TryGetValue(id, out tr))
            {
                tr.Evap = evap; tr.SatRho = LeakSatRho(tK); tr.FuelPerWhite = MecWhite / k;
                if (drag > 0f)
                {
                    // (the liquid itself holds up the air as well: tonnes of it a second leave all their speed in it)
                    float rho = Mathf.Max(pKpa, 1f) * 1000f / (287f * Mathf.Clamp(tK > 1f ? tK : 288f, 150f, 450f));
                    drag += 2f * kgs / (rho * v);
                    float wake = 0.343f * 3f * Tune.WakeIn / (2f * Mathf.PI) * drag * v;           // (0.7 cubed: the standard deviation's)
                    // (half a craft holds up less of the air than all of it did: its wake narrows over some tenths of a second, as the air in it goes on)
                    double now = Planetarium.GetUniversalTime();
                    tr.WakeNow = tr.WakeAt < 0.0 || now - tr.WakeAt > 1.0 ? wake : Mathf.Lerp(wake, tr.WakeNow, Mathf.Exp(-(float)(now - tr.WakeAt) / 0.3f));
                    tr.WakeAt = now;
                    // Its lumps are laid along it as long as they are wide: by its length over its width a second old, one width for the whole
                    // trail and the lengths told apart where it is narrower or wider. (By its length over its width as it is, they were
                    // squeezed to rings where it widens fast, and slid along it as it grew. The last node but one is worked out again too:
                    // it was the head until this frame and has gone on with the hole since.) It fills the wake within three times the
                    // craft's breadth: a cone behind the hole at first.
                    int last = tr.Nodes.Count - 1;
                    for (int i = Mathf.Max(0, last - 1); i <= last; i++)
                    {
                        var nd = tr.Nodes[i];
                        if (i == last || nd.Wake <= 0f) { nd.Wake = tr.WakeNow; nd.Fills = 3f * Mathf.Sqrt(drag) / v; }
                        float wide = nd.WakeWide(1f);
                        if (tr.WideCard <= 0f) { tr.WideCard = wide; tr.KCard = Mathf.Max(0.5f * (wide * wide - nd.R0 * nd.R0), 1e-3f); }
                        nd.Stretch = tr.WideCard / wide;
                        nd.AlongCard = i > 0 ? tr.Nodes[i - 1].Along + (nd.Dist - tr.Nodes[i - 1].Dist) * nd.Stretch : nd.Dist;
                        nd.KCard = tr.KCard;
                        tr.LaidAlong = nd.AlongCard;
                    }
                }
            }
            LeaksFed++;
            return true;
        }

        /// <summary>
        /// (p153) A kerosene mist's evaporating time (s): droplets of Sauter mean d32 (m) whose squared diameters fall off
        /// exponentially (their mean (d32 / 1.33)^2) take out light as e^(-K t / that mean), K the d^2 law's constant: Tune.LeakEvapK
        /// at 293 K and an atmosphere, as kerosene's vapour pressure with the temperature (its heat of vaporizing 42 kJ/mol: 5050 K
        /// over R), the vapour's diffusion and the air's density together as T^0.75, and over the air's pressure. From a fifth
        /// of a second to ten minutes.
        /// </summary>
        public static float LeakEvap(float d32, float pKpa, float tK)
        {
            float T = Mathf.Clamp(tK > 1f ? tK : 288f, 150f, 450f), p = Mathf.Max(pKpa, 1f);
            float K = Mathf.Max(Tune.LeakEvapK, 1e-14f) * Mathf.Pow(T / 293f, 0.75f) * Mathf.Exp(-5050f * (1f / T - 1f / 293f)) * (101.325f / p);
            float s = d32 / 1.33f;
            return Mathf.Clamp(s * s / K, 0.2f, 600f);
        }

        /// <summary>
        /// (p153b) The density of kerosene's vapour that saturates air at <paramref name="tK"/> (g/m^3): from the same d^2 law the
        /// evaporating time is (LeakEvap), K = 8 D rho_v / rho_l (dilute vapour: ln(1 + B) as B), its diffusivity D 6e-6 m^2/s at
        /// 293 K: 10 g/m^3 there (a vapour pressure of some 0.15 kPa), as its vapour pressure with the temperature over T.
        /// </summary>
        public static float LeakSatRho(float tK)
        {
            float T = Mathf.Clamp(tK > 1f ? tK : 288f, 150f, 450f);
            return 1000f * Mathf.Max(Tune.LeakEvapK, 1e-14f) * 800f / (8f * 6e-6f) * Mathf.Exp(-5050f * (1f / T - 1f / 293f)) * 293f / T;
        }

        /// <summary>(p153) For the log: the leaks' trails now, leaks' frames fed all told, and the last fed's mist (kg/s) and evaporating time (s).</summary>
        public int LeakCount { get { int n = 0; foreach (var t in trails) if (t.Evap > 0f) n++; return n; } }
        public int LeaksFed;
        public float LeakEvapLast, LeakKgsLast;

        /// <summary>
        /// (p151, Tune.ArmoryFireColumn) A still fire this frame (Lab.ArmoryFire): where it is (the game's world), the soot it makes
        /// a second (g), its radius (m) and the heat it gives out (kW). Its soot is laid as a column rising from its flame by the
        /// plume's laws (ColumnLaw): a node at the column's foot, Tune.ColumnFrom of Heskestad's flame height up, goes with the
        /// fire and is left there to rise every Tune.ColumnStep seconds. False without the soot table (the old engine keeps the
        /// fire's smoke then).
        /// </summary>
        public bool FeedColumn(int id, CelestialBody body, Vector3d at, float soot, float r, float qKw)
        {
            if (Failed || body == null || soot <= 0f || qKw <= 0f || !Load() || tableSoot == null) return false;
            double now = Planetarium.GetUniversalTime();
            Trail tr;
            if (!byId.TryGetValue(id, out tr) || tr.Body != body || !tr.Column)
            {
                tr = new Trail { Id = id, Soot = true, Column = true, Body = body, Lat = body.GetLatitude(at), Lon = body.GetLongitude(at), Alt = body.GetAltitude(at),
                    FedAt = now, Seed = 1f + 1.37f * (((id % 89) + 89) % 89) };
                // (p151b) on the runway or a building: lit from below by concrete as far as that fills its view of the ground
                try { tr.Paved = Tune.ColumnPaved > 0f && SmokeFlight.Built(body, at, 30f); } catch (Exception) { tr.Paved = false; }
                byId[id] = tr;
                trails.Add(tr);
            }
            tr.Frame();
            // (its flame's height and the plume's virtual origin, Heskestad's: L = 0.235 Q^0.4 - 1.02 D, z0 = 0.083 Q^0.4 - 1.02 D)
            r = Mathf.Max(r, 0.05f);
            float D = 2f * r, q4 = Mathf.Pow(qKw, 0.4f);
            float L = Mathf.Max(0.235f * q4 - 1.02f * D, 0.5f * r), z0 = 0.083f * q4 - 1.02f * D;
            float foot = Mathf.Clamp01(Tune.ColumnFrom) * L, qc = 0.7f * qKw, zf = Mathf.Max(foot - z0, 0.2f);
            float U = new Vector2(Window.Wind.x, Window.Wind.z).magnitude;
            var law = tr.Law;
            if (law == null || Mathf.Abs(qc - law.Qc) > 0.03f * law.Qc || Mathf.Abs(zf - law.Zf) > 0.03f * law.Zf || Mathf.Abs(U - law.U) > 0.5f)
                tr.Law = law = new ColumnLaw(qc, zf, r, U);
            ColumnQ = qKw; ColumnFoot = foot; ColumnR = r;
            Vector3 off = tr.ToOff(at) + Vector3.up * foot;
            // (its puffing, Tune.ColumnPuffing (p151d; FirePuffing's until then): Cetegen and Ahmed's 1.5 D^(-1/2) a second, each
            // fire at its own phase, as Flight.Puffing)
            float beat = 1f;
            if (Tune.ColumnPuffing > 0f)
            {
                double cyc = 1.5 / Math.Sqrt(D) * now + ((id & 0xFFFF) * 0.6180339) % 1.0;
                beat = 1f + Mathf.Clamp01(Tune.ColumnPuffing) * Mathf.Sin(2f * Mathf.PI * (float)(cyc - Math.Floor(cyc)));
            }
            bool gap = now - tr.FedAt > 0.3;
            int n = tr.Nodes.Count;
            if (n < 2 || gap)
            {
                float dist = n > 0 ? tr.Nodes[n - 1].Dist + 5f * law.Sig0 : 0f;
                tr.Nodes.Add(AtFoot(new Node { Gap = n > 0, Dist = dist, First = true }, tr, law, off, now, soot, beat));      // (p151c: its head's)
                tr.Nodes.Add(AtFoot(new Node { Dist = dist }, tr, law, off, now, soot, beat));     // the head, at the foot
            }
            else
            {
                // the head stays at the foot until the node before it is ColumnStep old, then it is left to rise and another is laid
                var head = tr.Nodes[n - 1];
                var before = tr.Nodes[n - 2];
                AtFoot(head, tr, law, off, now, soot, beat);
                head.Dist = before.Dist + law.Dw * (float)(now - before.Born);
                if (now - before.Born >= Mathf.Max(Tune.ColumnStep, 0.02f))
                    tr.Nodes.Add(AtFoot(new Node { Dist = head.Dist }, tr, law, off, now, soot, beat));
            }
            tr.FedAt = now;
            Fed++;
            return true;
        }
        /// <summary>
        /// (p151b) Soot's extinction (Tune.SootSpectral) or albedo (SootOmegaTilt) in red and blue over green's, for an Angstrom exponent
        /// alpha: (lambda / 550 nm)^(-alpha) at red's 610 and blue's 465 nm (as trails.comp's uSootF, uSootW).
        /// </summary>
        internal static Vector3 SootBy(float alpha)
        {
            return new Vector3(Mathf.Pow(610f / 550f, -alpha), 1f, Mathf.Pow(465f / 550f, -alpha));
        }

        /// <summary>
        /// (p151d) A segment's end plane as trails.comp cuts it by (its normal): the way along the trail at its node, held within
        /// 60 degrees of the segment's own axis <paramref name="ax"/>. Where a trail turns back on itself the way along it at a
        /// node stands across the segments there (or anywhere: the ways to its two neighbours cancel), and a segment cut by
        /// planes standing along its axis ran on far past its end (ksp/build/run_s247's spike over a young column; a missile
        /// turned hard about would do the same). A bend of up to 120 degrees keeps the plane its two segments share at the joint.
        /// </summary>
        static Vector3 EndPlane(Vector3 n, Vector3 ax)
        {
            float c = Vector3.Dot(n, ax);
            if (c >= 0.5f) return n;
            Vector3 p = n - c * ax;
            float pl = p.magnitude;
            return pl > 1e-5f ? 0.5f * ax + 0.8660254f * (p / pl) : ax;
        }

        /// <summary>(p151) Still fires' columns now.</summary>
        public int ColumnCount { get { int n = 0; foreach (var t in trails) if (t.Column) n++; return n; } }
        /// <summary>(p151b) For the log: the last column fed's heat (kW), its foot's height (m) and its fire's radius (m).</summary>
        public float ColumnQ, ColumnFoot, ColumnR;

        /// <summary>(p151b) A column's node put at its foot as the fire is now: its rise begun afresh there (Node.Z43 and on).</summary>
        static Node AtFoot(Node nd, Trail tr, ColumnLaw law, Vector3 off, double now, float soot, float beat)
        {
            nd.Off = off; nd.Born = now; nd.R0 = law.Sig0; nd.Law = law; nd.Rate = soot; nd.Beat = beat;
            nd.Z43 = law.Z43Foot; nd.B15 = 0f; nd.Zf0 = law.Zf; nd.MovedAt = now;
            nd.W0 = tr.GustSum; nd.ColAt = off; nd.ColSig = law.Sig0;
            return nd;
        }

        /// <summary>
        /// (p151b, Tune.ColumnGust) A column's draught brought up to now: its velocity across wanders as an Ornstein-Uhlenbeck
        /// process (rms ColumnGust, memory ColumnGustTime; steps of half a second at most, so a long frame wanders as short ones
        /// do), its sum over time with it. Begun at a random draught, as the air is found.
        /// </summary>
        static void StepGust(Trail tr, double now)
        {
            float s = Mathf.Max(Tune.ColumnGust, 0f), tg = Mathf.Max(Tune.ColumnGustTime, 0.5f);
            if (tr.GustAt < 0.0)
            {
                tr.Rng = new System.Random(tr.Id * 7919 + 17);
                tr.Gust = new Vector3(s * Gauss(tr.Rng), 0f, s * Gauss(tr.Rng));
                tr.GustAt = now;
                return;
            }
            float dt = Mathf.Min((float)(now - tr.GustAt), 60f);
            if (dt <= 0f) return;
            tr.GustAt = now;
            while (dt > 0f)
            {
                float h = Mathf.Min(dt, 0.5f);
                dt -= h;
                float e = Mathf.Exp(-h / tg), k = s * Mathf.Sqrt(Mathf.Max(1f - e * e, 0f));
                Vector3 g0 = tr.Gust;
                tr.Gust = new Vector3(g0.x * e + k * Gauss(tr.Rng), 0f, g0.z * e + k * Gauss(tr.Rng));
                tr.GustSum += 0.5f * (g0 + tr.Gust) * h;
            }
        }
        static float Gauss(System.Random r)
        {
            double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
        }

        /// <summary>
        /// (p149, Tune.ArmoryGuns) A gun firing fast as it goes through the air (Flight.Gun): where its cloud's middle is (the game's
        /// world), its velocity over the ground, the smoke it makes a second (g of white smoke's worth), and the radius of a round's
        /// cloud (m). A trail of white smoke, its smoke a metre what it makes a second over its speed through the air, the slowest
        /// taken as Tune.GunStreamSpeed (not a motor's Tune.TubeSlow: no jet carries a gun's smoke back from it).
        /// </summary>
        public bool FeedGun(int id, CelestialBody body, Vector3d at, Vector3d going, float white, float r0)
        {
            return Lay(id, body, at, going, white, Mathf.Clamp(r0, 0.1f, 8f), 0f, false, Mathf.Max(Tune.GunStreamSpeed, 0.5f));
        }

        /// <summary>
        /// (p147, Tune.ArmoryHits) A puff of smoke at once (a hit's): where it struck (the game's world), the way it is drawn out
        /// along (the face's normal), its grams of white smoke's worth (what takes out as much light: its extinction over
        /// MecWhite), its radius as it leaves (m, the Gaussian's standard deviation), the radius the hit flings it out to (m), how
        /// long it lasts (s), and soot's share of its extinction (0 to 1: a pale hit's grit drawn as white smoke and soot together,
        /// a dark one's mostly soot). A trail of its own of five nodes, never fed again; past Tune.PuffMost the oldest goes.
        /// </summary>
        public bool FeedPuff(CelestialBody body, Vector3d at, Vector3d along, float grams, float r0, float burst, float life, float share,
            float fall = 0f, float keep = 1f, bool volume = false, float lift = -1f)
        {
            share = Mathf.Clamp01(share);
            if (Failed || body == null || grams <= 0f || life <= 0f || !Load()) return false;
            if (tableSoot == null) { if (share > 0.5f) return false; share = 0f; }     // (no soot table: a pale one white, a dark one the old engine's)
            keep = Mathf.Clamp01(keep);
            // (p147b, Tune.PuffMerge: laid into a young puff it falls within: the nearest such)
            if (Tune.PuffMerge > 0f && puffsNow > 0)
            {
                double at0 = Planetarium.GetUniversalTime();
                Trail best = null; float bestD = 0f; Vector3 bestOff = Vector3.zero;
                for (int t = 0; t < trails.Count; t++)
                {
                    var pt = trails[t];
                    if (!pt.Puff || pt.Body != body || at0 - pt.PuffBorn > Tune.PuffMergeAge || pt.PuffVolume != volume) continue;
                    pt.Frame();
                    Vector3 off = pt.ToOff(at);
                    float d = (off - pt.PuffAt).magnitude, reach = Tune.PuffMerge * Mathf.Max(PuffRadius(pt, (float)(at0 - pt.PuffBorn)), burst);
                    if (d < reach && (best == null || d < bestD)) { best = pt; bestD = d; bestOff = off; }
                }
                if (best != null)
                {
                    float age = Mathf.Max((float)(at0 - best.PuffBorn), 0f);
                    // (its earth falls back by the puff's age: what is added is what is in the air now)
                    float g = grams / Mathf.Max(PuffFallen(best, age), 0.2f), G = best.PuffGrams + g, w2 = g / G;
                    // (the two Gaussians together: the middle their centre of mass, the spread their variances and their middles' apart)
                    Vector3 dv = bestOff - best.PuffAt;
                    best.PuffAt += dv * w2;
                    // (p149: a gun's rounds on one spot: their gas's volumes added, the cloud as big as all of it)
                    float b1 = best.PuffBurst, bb = volume ? Mathf.Pow(b1 * b1 * b1 + burst * burst * burst, 2f / 3f)
                                                          : (1f - w2) * b1 * b1 + w2 * burst * burst;
                    best.PuffBurst = Mathf.Sqrt(bb + w2 * (1f - w2) * dv.sqrMagnitude);
                    best.PuffShare = Mathf.Lerp(best.PuffShare, share, w2);
                    best.PuffGrams = G;
                    best.PuffLife = Mathf.Max(best.PuffLife, age + life);
                    if (fall > 0f && best.PuffFall <= 0f) { best.PuffFall = fall; best.PuffKeep = keep; }
                    Fed++; Merged++;
                    return true;
                }
            }
            int most = Mathf.Max(8, Mathf.RoundToInt(Tune.PuffMost));
            if (puffsNow >= most)
            {
                int oldest = -1;
                for (int t = 0; t < trails.Count; t++) if (trails[t].Puff && (oldest < 0 || trails[t].PuffBorn < trails[oldest].PuffBorn)) oldest = t;
                if (oldest >= 0) { trails.RemoveAt(oldest); puffsNow--; }
            }
            double now = Planetarium.GetUniversalTime();
            int id = puffIds = puffIds <= int.MinValue + 2 ? -1 : puffIds - 1;
            var tr = new Trail { Id = id, Soot = false, Body = body, Lat = body.GetLatitude(at), Lon = body.GetLongitude(at), Alt = body.GetAltitude(at), FedAt = now,
                Seed = 1f + 1.37f * (((id % 89) + 89) % 89), Puff = true, PuffBorn = now, PuffLife = life, PuffR0 = Mathf.Max(r0, 0.05f),
                PuffBurst = Mathf.Max(burst, 0f), PuffGrams = grams, PuffShare = share, PuffFall = Mathf.Max(fall, 0f), PuffKeep = keep,
                PuffVolume = volume, PuffLift = lift };
            tr.Frame();
            tr.PuffAt = tr.ToOff(at);
            Vector3 ax = tr.DirToOff(along);
            tr.PuffAxis = ax.sqrMagnitude > 1e-8f ? ax.normalized : Vector3.up;
            for (int k = 0; k < 5; k++) tr.Nodes.Add(new Node { Off = tr.PuffAt, Born = now, R0 = tr.PuffR0, Lambda = 0f, Dist = k });
            trails.Add(tr);
            Fed++; Puffed++; puffsNow++;
            return true;
        }
        static int puffIds = -1;
        int puffsNow;
        /// <summary>(p147b) Hits laid into a young puff, all told (Tune.PuffMerge).</summary>
        public int Merged;

        /// <summary>((0.14.4)) An end of a trail rounded off: three nodes more on half a ball as wide as its face, thinning out toward its
        /// middle; on: past its last node, else before its first.</summary>
        void RoundEnd(Node end, bool on)
        {
            if (end.Cap == null) end.Cap = new[] { new Node(), new Node(), new Node() };
            float Rv = Mathf.Max(Tune.TubeEdge, 1f) * end.R, way = on ? 1f : -1f;
            for (int k = 0; k < 3; k++)
            {
                float hk = CapH[k], s = Mathf.Sqrt(Mathf.Max(1f - hk * hk, 0f));
                var c = end.Cap[k];
                c.P = end.P + end.Tan * (way * hk * Rv);
                c.R = Mathf.Max(end.R * s, 0.15f * end.R);
                c.Tau0 = k == 2 ? 0f : end.Tau0 * s;
                c.Tan = end.Tan; c.Xw = end.Xw; c.Up = end.Up; c.Soot = end.Soot;
                c.Dist = end.Dist + way * hk * Rv; c.AlongCard = end.Along + way * hk * Rv * end.Stretch; c.KCard = end.KCard; c.Stretch = end.Stretch;
                c.Born = end.Born; c.R0 = end.R0; c.Law = null;
                c.SunE = end.SunE; c.Sky = end.Sky; c.Gnd = end.Gnd; c.LitAt = end.LitAt;
                c.Index = -1;
            }
            if (on)
            {
                pairA.Add(end); pairB.Add(end.Cap[0]);
                pairA.Add(end.Cap[0]); pairB.Add(end.Cap[1]);
                pairA.Add(end.Cap[1]); pairB.Add(end.Cap[2]);
            }
            else
            {
                pairA.Add(end.Cap[2]); pairB.Add(end.Cap[1]);
                pairA.Add(end.Cap[1]); pairB.Add(end.Cap[0]);
                pairA.Add(end.Cap[0]); pairB.Add(end);
            }
        }

        /// <summary>(p147, p147b) A puff's spread (the Gaussian's standard deviation, m) <paramref name="age"/> s after it was laid:
        /// r^2 = r0^2 + B^2 (1 - e^(-t/T)) + 2 K t, K Tune.PuffSpread, times its burst's radius in metres (at least once) with
        /// Tune.PuffSpreadBig.</summary>
        static float PuffRadius(Trail tr, float age)
        {
            float flung = 1f - Mathf.Exp(-age / Mathf.Max(Tune.PuffBurstTime, 0.02f));
            float rb2 = tr.PuffR0 * tr.PuffR0 + tr.PuffBurst * tr.PuffBurst;
            float K = Mathf.Max(Tune.PuffSpread, 0f) * (Tune.PuffSpreadBig > 0.5f ? Mathf.Max(1f, Mathf.Sqrt(rb2)) : 1f);
            return Mathf.Sqrt(tr.PuffR0 * tr.PuffR0 + tr.PuffBurst * tr.PuffBurst * flung + 2f * K * age);
        }

        /// <summary>(p147b) The share of a puff's smoke still in the air <paramref name="age"/> s after it was laid: its coarse earth
        /// falls back within PuffFall seconds, PuffKeep of it left (1 for a puff with none).</summary>
        static float PuffFallen(Trail tr, float age)
        {
            return tr.PuffFall > 0f ? tr.PuffKeep + (1f - tr.PuffKeep) * Mathf.Exp(-age / tr.PuffFall) : 1f;
        }
        /// <summary>(p147) Puffs laid, all told.</summary>
        public int Puffed;
        /// <summary>(p147) Puffs alive now.</summary>
        public int PuffCount { get { return puffsNow; } }

        /// <summary>A trail's head this frame: its trail goes on from where it was last frame, or begins here; reach (m): how far behind
        /// it a jet has carried the smoke it made in its first moment (p143c); soot: a burning part's soot (p146).</summary>
        bool Lay(int id, CelestialBody body, Vector3d rim, Vector3d going, float white, float r0, float reach, bool soot = false, float slow = -1f)
        {
            if (Failed || body == null || white <= 0f || !Load()) return false;
            double now = Planetarium.GetUniversalTime();
            Trail tr;
            if (!byId.TryGetValue(id, out tr) || tr.Body != body || tr.Soot != soot || tr.Column)     // (p151: a still fire's column is left to rise)
            {
                tr = new Trail { Id = id, Soot = soot, Body = body, Lat = body.GetLatitude(rim), Lon = body.GetLongitude(rim), Alt = body.GetAltitude(rim), FedAt = now,
                    Seed = 1f + 1.37f * (((id % 89) + 89) % 89) };
                byId[id] = tr;
                trails.Add(tr);
            }
            tr.Frame();
            Vector3 off = tr.ToOff(rim);
            // (its smoke a metre: what the motor makes a second over its speed through the air, a slow one's taken as Tune.TubeSlow:
            // the jet itself carries its smoke back from a missile just off its rail)
            float speed = Mathf.Max((tr.DirToOff(going) - Window.Wind).magnitude, slow >= 0f ? Mathf.Max(slow, 0.5f) : Tune.TubeSlow);
            float lambda = white / speed;
            bool gap = now - tr.FedAt > 0.3;
            int n = tr.Nodes.Count;
            if (n < 2 || gap)
            {
                // (p143b: the way along it goes on across a gap, as the missile went)
                float dist = n > 0 ? tr.Nodes[n - 1].Dist + (off - tr.Nodes[n - 1].Off).magnitude : 0f;
                // (p143c, Tune.TubeJet: a piece begins a jet's reach behind the nozzle. The motor's jet carries its smoke back
                // along it some tens of nozzles before it has slowed to the air's speed, so that the smoke a missile has made
                // in its first moment out of a launch window lies behind it, back toward the window; laid from the nozzle on,
                // the trail began some 15 m short of the window's smoke, sky between them, where the old engine's puffs,
                // blown back, met it (ksp/build/run_s232/handover3.jpg). Later on the path behind the nozzle is the trail.)
                Vector3 vAir = tr.DirToOff(going) - Window.Wind;
                float vl = vAir.magnitude;
                if (reach > 0.5f && vl > 1f)
                {
                    tr.Nodes.Add(new Node { Off = off - vAir * (reach / vl), Born = now, R0 = r0, Lambda = lambda, Gap = n > 0, Dist = dist });
                    tr.Nodes.Add(new Node { Off = off, Born = now, R0 = r0, Lambda = lambda, Dist = dist + reach });  // the head, which goes with the nozzle
                }
                else
                {
                    tr.Nodes.Add(new Node { Off = off, Born = now, R0 = r0, Lambda = lambda, Gap = n > 0, Dist = dist });
                    tr.Nodes.Add(new Node { Off = off, Born = now, R0 = r0, Lambda = lambda, Dist = dist });          // the head, which goes with the nozzle
                }
            }
            else
            {
                // the head goes with the nozzle until it is far enough from the node before it to be left there
                var head = tr.Nodes[n - 1];
                var before = tr.Nodes[n - 2];
                head.Off = off; head.Born = now; head.R0 = r0; head.Lambda = lambda;
                head.Dist = before.Dist + (off - before.Off).magnitude;
                float step = Mathf.Max(Tune.TubeStep, 2f * r0);
                if ((off - before.Off).sqrMagnitude >= step * step)
                    tr.Nodes.Add(new Node { Off = off, Born = now, R0 = r0, Lambda = lambda, Dist = head.Dist });
            }
            tr.FedAt = now;
            var newest = tr.Nodes[tr.Nodes.Count - 1];
            tr.Rides = !soot && slow < 0f; tr.Going = tr.DirToOff(going); tr.LaidOff = newest.Off; tr.LaidDist = newest.Dist;
            Fed++;
            return true;
        }

        /// <summary>
        /// ((0.14.4)) How long a climb's tube lasts, s, by how long the player has smoke hang (Rocket Smoke's "How long it hangs",
        /// SmokeFlight.HostHangs): Tune.ClimbTubeLife at the usual and in proportion over it. Under it by the power that brings it,
        /// at the slider's least (0.3), to the 36 s the trail windows are kept there and kept the trail before there were tubes:
        /// 300 x 0.3^1.76. Until then a climb's tube heeded no slider, as a player found: set to its least, the trail from the
        /// launch still hung there at 80 km.
        /// </summary>
        internal static float ClimbLife()
        {
            float h = SmokeFlight.HostHangs;
            return Mathf.Max(Tune.ClimbTubeLife * (h < 1f ? Mathf.Pow(h, 1.76f) : h), 5f);
        }

        /// <summary>Once a frame (SmokeFlight.Tick): the oldest nodes dropped, straight stretches of old trail laid with fewer nodes.</summary>
        public void Step()
        {
            if (trails.Count == 0) return;
            double now = Planetarium.GetUniversalTime();
            var world = FlightGlobals.currentMainBody;
            int total = 0;
            puffsNow = 0;
            for (int t = trails.Count - 1; t >= 0; t--)
            {
                var tr = trails[t];
                var ns = tr.Nodes;
                int drop = 0;
                if (tr.Climb) tr.Life = ClimbLife();                                                       // (moved while it hangs, it heeds the slider at once)
                // (p153: a leak's mist kept five of its evaporating times, by when it has faded to a 150th)
                double keep = tr.Evap > 0f ? Math.Min(Tune.TubeLife, 5.0 * tr.Evap) : tr.Life > 0f ? tr.Life : Tune.TubeLife;
                while (drop < ns.Count && now - ns[drop].Born > keep) drop++;
                if (drop > 0) ns.RemoveRange(0, drop);
                bool fed = now - tr.FedAt < 0.3;
                if (tr.Body != world || ns.Count < 2 && !fed || now < tr.FedAt - 1.0       // (another world; gone; the clock gone back: a reverted flight)
                    || tr.Puff && (now - tr.PuffBorn > tr.PuffLife || ns.Count != 5))   // (p147: a puff at its life's end, or cut by the nodes' cap)
                {
                    trails.RemoveAt(t);
                    Trail was;
                    if (byId.TryGetValue(tr.Id, out was) && was == tr) byId.Remove(tr.Id);
                    continue;
                }
                if (tr.Column && Tune.ColumnMove > 0.5f) Overtaken(tr);                                    // (p151d)
                if (!tr.Puff && now - tr.ThinnedAt > 0.5) { tr.ThinnedAt = now; if (tr.Column) ThinColumn(tr, now); else Thin(tr, now); }
                if (tr.Puff) puffsNow++;
                total += ns.Count;
            }
            // (too many nodes all told: the oldest trail's oldest go first)
            int most = Mathf.Max(256, Mathf.RoundToInt(Tune.TubeNodes));
            while (total > most && trails.Count > 0)
            {
                Trail oldest = null;
                foreach (var tr in trails) if (tr.Nodes.Count > 0 && (oldest == null || tr.Nodes[0].Born < oldest.Nodes[0].Born)) oldest = tr;
                if (oldest == null) break;
                int k = Mathf.Min(total - most, Mathf.Max(1, oldest.Nodes.Count - 2));
                oldest.Nodes.RemoveRange(0, k);
                total -= k;
                if (oldest.Nodes.Count < 2) { total -= oldest.Nodes.Count; oldest.Nodes.Clear(); }
            }
        }

        /// <summary>
        /// Fewer nodes where an old trail runs straight: a node whose neighbours are within six of its radii of each other and
        /// that lies within 0.15 of a radius of the line between them is dropped (as the trail widens, its nodes may be further
        /// apart and it is drawn as well). Never the first or the last two (the newest is the head), nor beside a gap.
        /// </summary>
        static void Thin(Trail tr, double now)
        {
            var ns = tr.Nodes;
            float K = tr.K >= 0f ? tr.K : Tune.TubeSpread;
            for (int i = 1; i + 2 < ns.Count; i++)
            {
                Node a = ns[i - 1], b = ns[i], c = ns[i + 1];
                float age = (float)(now - b.Born);
                if (age < 1f) break;                        // (the rest are newer still)
                if (b.Gap || c.Gap) continue;
                float r = Mathf.Sqrt(b.R0 * b.R0 + 2f * K * age);
                Vector3 ac = c.Off - a.Off;
                float l2 = ac.sqrMagnitude;
                if (l2 > 36f * r * r) continue;
                float f = Vector3.Dot(b.Off - a.Off, ac) / Mathf.Max(l2, 1e-6f);
                if ((b.Off - a.Off - f * ac).sqrMagnitude > 0.0225f * r * r) continue;
                ns.RemoveAt(i);                             // (and the node after it is left alone this time round)
            }
        }

        /// <summary>
        /// (p151) Fewer nodes where a still fire's column has slowed and widened: a node whose neighbours (where their laws put
        /// them now) are closer together than Tune.ColumnThin of its radius is dropped (its smoke a metre is its own rate over its
        /// speed, so none is lost). Never the first or the last two, nor beside a gap, nor younger than a second.
        /// </summary>
        /// <summary>
        /// (p151d) A column's soot that what came after it has risen past: dropped, the node past it taking its place (its piece's
        /// first, if it was). A growing fire's flame grows taller, and its column's foot with it: the soot of its first moments
        /// is laid lower than the next, rises no faster, and is passed (as a starting plume's stem feeds its cap). Left in,
        /// its chain of nodes folded back on itself: the way along the trail at the fold stood across the segments there, and
        /// a segment cut by end planes standing along its axis ran on far past its end, a dark spike over the young column
        /// that was gone at once when the node was thinned out (ksp/build/run_s247, qc1 and qcc, from 2.3 s to 4.2 s); and the
        /// cap, laid over the first node, faced down. Not the head, which goes with the foot until the next is laid (ColumnMove:
        /// the nodes' places, ColAt, are Prepare's).
        /// </summary>
        static void Overtaken(Trail tr)
        {
            var ns = tr.Nodes;
            for (int i = 1; i + 1 < ns.Count; i++)
            {
                Node a = ns[i - 1], b = ns[i];
                if (b.Gap || b.ColAt.y <= a.ColAt.y) continue;
                b.Gap = a.Gap; b.First = a.First;
                ns.RemoveAt(i - 1);
                i = Math.Max(i - 2, 0);                     // (the node now before it looked at again)
            }
        }

        static void ThinColumn(Trail tr, double now)
        {
            float k = Tune.ColumnThin;
            if (k <= 0f) return;
            var ns = tr.Nodes;
            Vector3 wind = Window.Wind;
            float U = new Vector2(wind.x, wind.z).magnitude;
            bool moved = Tune.ColumnMove > 0.5f;
            for (int i = 1; i + 2 < ns.Count; i++)
            {
                Node a = ns[i - 1], b = ns[i], c = ns[i + 1];
                float ageB = (float)(now - b.Born);
                if (ageB < 1f) break;                       // (the rest are younger still)
                if (b.Gap || c.Gap || a.Law == null || b.Law == null || c.Law == null) continue;
                Vector3 apart;
                float sb;
                if (moved)
                {
                    // (p151b) where Prepare last put them
                    apart = a.ColAt - c.ColAt;
                    sb = b.ColSig;
                }
                else
                {
                    float ageA = (float)(now - a.Born), ageC = (float)(now - c.Born), da, dc, s;
                    a.Law.At(ageA, U, out da, out s);
                    c.Law.At(ageC, U, out dc, out s);
                    b.Law.At(ageB, U, out s, out sb);
                    apart = a.Off - c.Off + Vector3.up * (da - dc) + Window.Carried(ageA) - Window.Carried(ageC);
                }
                if (apart.sqrMagnitude < k * k * sb * sb) ns.RemoveAt(i);      // (and the node after it is left alone this time round)
            }
        }

        public void Clear() { trails.Clear(); byId.Clear(); puffsNow = 0; }

        // ---------------------------------------------------------------- this frame's picture
        public const int Tile = 16;                         // pixels a side of the tiles the segments are binned by
        const int Cols = 30, BlockW = 51, BlockH = 18;      // the light picture: a node's block, blocks a row (trailprep.comp)
        const int SegW = 12, NodeW = 8, ListW = 1024;       // texels a row of the segments' and the nodes' textures; entries a row of the list's
                                                            // (p151c: the segments' 10, their ends' lumps' ways across, Node.Xw; (0.14.4) and two the fires' light)
        readonly List<Node> pairA = new List<Node>(), pairB = new List<Node>();    // (p151c) a trail's segments' ends this frame, its caps' first

        struct Seg
        {
            public Node A, B; public float Key, X0, Y0, X1, Y1, Rad, Seed;
            public bool Seen, Shadow;                       // (p152) in view itself; its shadow on the ground in view
            public float SX0, SY0, SX1, SY1, SRad;          // (p152) its shadow's place on the picture, as X0 to Rad
        }
        readonly List<Seg> segs = new List<Seg>();
        static readonly Comparison<Seg> ByKey = (a, b) => a.Key.CompareTo(b.Key);
        List<int>[] tileLists;
        List<int>[] coarseLists;                            // (p147c) the coarse tiles' lists (Tune.TubeCoarse)
        int[] coarseFirst;
        /// <summary>(p147c) For the log: the last picture's entries in the coarse tiles' lists (of Entries), and the processor's
        /// time (ms, smoothed) for the whole of Prepare, its binning by tiles, and its handing of the tables to the card.</summary>
        public int EntriesCoarse;
        public float PrepMs, BinMs, UpMs;
        int tilesX, tilesY, nSeg, nNode, nList;
        float widest;                               // ((0.14.4)) the farthest any segment's smoke reaches from its axis (m): how far past a surface found trails.comp still looks for a nearer one
        float[] segBuf = new float[0], nodeBuf = new float[0], tileBuf = new float[0], listBuf = new float[0];
        // (p152, Tune.TubeShadow) the tubes' shadows on the host's scene: the segments whose shadows fall under each tile of
        // ShadowTile pixels (their entries after the coarse tiles' in the list), whether this picture has them, and the
        // sun's least height (the sine of its elevation) for any
        const int ShadowTile = 64;
        const float ShadowSun = 0.08f;
        List<int>[] shadowLists;
        float[] shadowTileBuf = new float[0];
        byte[] shadowTileBytes;
        Texture2D shadowTileTex;
        int shadowTilesX = 1, shadowTilesY = 1;
        bool shadowsNow;
        /// <summary>(p152) For the log: the last picture's entries in the shadows' lists.</summary>
        public int EntriesShadow;
        byte[] segBytes, nodeBytes, tileBytes, listBytes;
        Texture2D segTex, nodeTex, tileTex, listTex;
        RenderTexture lightTex;
        Kernel prep, draw;
        readonly List<Kernel> mine = new List<Kernel>();
        Vector3 sunDir;
        float shadowSin = 1f;                               // (p239) the sine of the sun's height where the camera is
        float shadowThrough = 1f;                           // ((0.14.4)) how much of the sun the weather's clouds let through there
        int litTurn;                                        // where the light's round of refreshes is

        /// <summary>(session 614) Whether any of a trail in view hides a third and more of what is behind it: thinner than the windows' cells, it wants the screen's own lines (Flight.FineLines).</summary>
        public bool Fine;
        /// <summary>
        /// The trails as this camera sees them, for a picture of w by h: each node placed, sized and lit, the segments in view
        /// listed nearest first and binned by the picture's tiles, all of it handed to the card (false if none is in view).
        /// </summary>
        public bool Prepare(Camera cam, int w, int h)
        {
            nSeg = nNode = nList = 0; Segments = Lit = Entries = EntriesCoarse = 0; Fine = false;
            if (trails.Count == 0 || !Load()) return false;
            long prepFrom = System.Diagnostics.Stopwatch.GetTimestamp();
            double now = Planetarium.GetUniversalTime();
            var ct = cam.transform;
            Vector3d camW = ct.position;
            Vector3 F = ct.forward, Rt = ct.right, U = ct.up;
            float tanHalf = Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad), aspect = (float)w / h;
            Vector3d sunPos = Planetarium.fetch.Sun.position;
            sunDir = (Vector3)(sunPos - camW).normalized;
            shadowSin = Vector3.Dot(sunDir, (Vector3)FlightGlobals.getUpAxis(camW));     // (p239: the sun's true height where the camera is)
            shadowThrough = Overhead.At(FlightGlobals.currentMainBody, camW, sunPos).Sun;
            float pixel = 2f * tanHalf / h;                 // a pixel's width a metre off, m
            Vector3 wind = Window.Wind;
            float spread = Tune.TubeSpread, life = Tune.TubeLife;
            float cU = new Vector2(wind.x, wind.z).magnitude, cBeat = Mathf.Max(Tune.ColumnBeatFade, 0.05f);    // (p151: the columns' wind across, puffing's fade)
            bool colMove = Tune.ColumnMove > 0.5f;                                                          // (p151b)
            bool shadows = shadowsNow = Tune.TubeShadow > 0.5f && VolumetricExplosions.Settings.Shadows;    // (p152; and the mod's own switch, (0.14.4))
            bool capOn = Tune.ColumnCap > 1e-3f, carry = Tune.TubeCarry > 0.5f;                             // (p151c)
            // (p143b) the farthest the beads and the face's lumps together may widen a tube (trails.comp's reach)
            float wm = Lumpy ? Tune.TubeWiden * Tune.TubeWiden : 1f;
            int refresh = 64;                               // nodes' light worked out again this frame (besides new ones)
            segs.Clear();
            int maxSegs = Mathf.Clamp(Mathf.RoundToInt(Tune.TubeSegs), 64, 16384);
            float mergePx = Mathf.Max(Tune.TubeMerge, 0f);                                                  // (p220)
            // (p218: what the climb's tube was last frame, in the log every three seconds while it is on)
            if (Tune.ClimbTubes > 0.5f && climbNodes > 0 && now - climbLogged > 3.0)
            {
                climbLogged = now;
                Debug.Log("[SmokeLab] the climb's tube: " + climbNodes + " nodes, " + climbHidden + " hidden in " + boxes.Count + " windows' boxes"
                          + "; trail windows read " + TakesAsked + " times (" + TakesDone + " answered), " + NodesTaken + " nodes taken"
                          + " (the window's over the tube's own, under 0.25/0.5/0.8/1.25/2/4/over: " + string.Join("/", Array.ConvertAll(TakeRatio, x => x.ToString())) + ")"
                          + "; holes in cells up to 8/16/over m: nothing " + string.Join("/", Array.ConvertAll(HoleEmpty, x => x.ToString()))
                          + ", too little " + string.Join("/", Array.ConvertAll(HoleThin, x => x.ToString()))
                          + "; the trail's middle off the node " + (NodesTaken > 0 ? (TakenOffSum / NodesTaken).ToString("F2") : "-") + " of the reach, " + TakenOffFar + " over half"
                          + "; last frame " + tilesFull + " tiles full (" + tileTurned + " segments turned away, the most asked of a tile " + tileAsked + ")"
                          + ", " + mergedNodes + " of " + mergeNodesIn + " nodes passed over (TubeMerge)"
                          + (climbProbe.Length > 0 ? "; " + climbProbe : ""));
            }
            climbNodes = climbHidden = 0; climbProbe = probeBelow = ""; probeBelowI = -2;
            mergedNodes = mergeNodesIn = 0;
            dumping = null;
            if (Tune.ClimbTubeDump > 0f && Tune.ClimbTubes > 0.5f && (now - dumpedAt >= Tune.ClimbTubeDump || now < dumpedAt))
            {
                dumpedAt = now;
                dumping = new System.Text.StringBuilder();
                dumping.Append("# at ").Append(now.ToString("F2")).Append(" frame ").Append(Time.frameCount).Append(", ").Append(boxes.Count)
                       .Append(" boxes; i, m up, m along, s old, gap, shown, r m, extinction m, soot's share, own law's m, taken m (-1 none), taken s ago\n");
            }
            foreach (var tr in trails)
            {
                tr.Frame();
                if (tr.Column && colMove) StepGust(tr, now);                                               // (p151b)
                Vector3d rel = tr.O - camW;
                var ns = tr.Nodes;
                if (tr.Rides && ns.Count > 0)
                {
                    var end = ns[ns.Count - 1];
                    Vector3 on = now - tr.FedAt < Math.Max(0.05, 1.6 * Time.deltaTime) ? tr.Going * VolumetricExplosions.Riders.Since : Vector3.zero;
                    float far = on.magnitude;
                    end.Off = tr.LaidOff + on; end.Dist = tr.LaidDist + far; end.AlongCard = tr.LaidAlong + far * end.Stretch;
                }
                // (p143b) each node's piece of trail, between gaps: where along the trail it begins and ends, and whether it is
                // the last (its head at the nozzle while the motor feeds it)
                for (int i = 0; i < ns.Count; i++) ns[i].From = i == 0 || ns[i].Gap ? ns[i].Dist : ns[i - 1].From;
                // (p151c) a column's piece whose first node is the first laid has the starting plume's cap for a head: it is not
                // faded in along its first radii (its cap rounds it off over the top)
                for (int i = 0; i < ns.Count; i++) ns[i].Capped = i == 0 || ns[i].Gap ? capOn && tr.Column && ns[i].First && i + 1 < ns.Count && !ns[i + 1].Gap : ns[i - 1].Capped;
                for (int i = ns.Count - 1; i >= 0; i--)
                {
                    bool end = i == ns.Count - 1 || ns[i + 1].Gap;
                    ns[i].To = end ? ns[i].Dist : ns[i + 1].To;
                    ns[i].Last = end ? i == ns.Count - 1 : ns[i + 1].Last;
                }
                // ((0.14.4) a stream in a craft's wake: only while it runs. One whose tank went up was a flat cut left standing in the air until the third of a second was over)
                bool fedNow = now - tr.FedAt < (tr.WideCard > 0f ? Math.Max(0.05, 1.6 * Time.deltaTime) : 0.3);
                float mec = tr.Soot ? MecSoot : MecWhite;
                float spreadT = tr.K >= 0f ? tr.K : spread, lifeT = tr.Life > 0f ? tr.Life : life;      // (p218: a climb's own)
                // (p152) the ground under it (from the camera), its up, and the sun's height over it (the sine of its elevation)
                Vector3 gP = Vector3.zero, gU = Vector3.up;
                float su = 0f;
                if (shadows)
                {
                    if (float.IsNaN(tr.GroundY))
                    {
                        double ga = tr.Body.TerrainAltitude(tr.Lat, tr.Lon, false);
                        tr.GroundY = (float)Math.Min(ga - tr.Alt, 0.0);
                    }
                    gU = (Vector3)tr.Ey;
                    gP = (Vector3)(rel + tr.Ey * tr.GroundY);
                    su = Vector3.Dot(sunDir, gU);
                }
                // (p147) a hit's puff: its five nodes laid out afresh each frame. Its width r grows as the hit flings it out and
                // its own eddies mix it (Tune.PuffBurstTime, PuffSpread), its length along the face's normal PuffLong times that;
                // its middle HitLift lengths off the face, carried by the wind and risen with its warmth (PuffRise); its smoke
                // along it a Gaussian, none at its ends (the nodes 1.25 lengths apart, from -2.5 to 2.5), faded over the last half
                // of its life. Its lumps sized as a trail's that wide (trails.comp reckons a trail's width from its laid radius
                // and age: the radius given is the one that makes it this puff's).
                float pAge = 0f, pR = 0f, pLen = 1f, pFade = 1f, pLam = 0f, pR0 = 0f;
                Vector3 pMid = Vector3.zero;
                if (tr.Puff)
                {
                    if (ns.Count != 5) continue;
                    pAge = Mathf.Max((float)(now - tr.PuffBorn), 0f);
                    pR = PuffRadius(tr, pAge);
                    pLen = Mathf.Max(Tune.PuffLong, 0.3f) * pR;
                    float fl = Mathf.Clamp01((tr.PuffLife - pAge) / (0.5f * tr.PuffLife));
                    pFade = fl * fl * (3f - 2f * fl);
                    pLam = tr.PuffGrams * PuffFallen(tr, pAge) / (Sqrt2Pi * pLen);
                    pMid = tr.PuffAt + tr.PuffAxis * ((tr.PuffLift >= 0f ? tr.PuffLift : Tune.HitLift) * pLen) + Window.Carried(pAge) + Vector3.up * (Tune.PuffRise * pAge);
                    pR0 = Mathf.Sqrt(Mathf.Max(pR * pR - 2f * spread * pAge, 0.01f));
                }
                for (int i = 0; i < ns.Count; i++)
                {
                    var nd = ns[i];
                    nd.Soot = tr.Puff ? tr.PuffShare : tr.Soot ? 1f : 0f;
                    nd.R0Card = -1f;
                    float age = Mathf.Max((float)(now - nd.Born), 0f);
                    float r, tau0;
                    if (tr.Puff)
                    {
                        float x = 1.25f * (i - 2);
                        nd.Off = pMid + tr.PuffAxis * (x * pLen);
                        nd.Dist = 100f + x * pLen;
                        nd.R0 = pR0;
                        nd.P = (Vector3)(rel + tr.Ex * nd.Off.x + tr.Ey * nd.Off.y + tr.Ez * nd.Off.z);
                        r = pR;
                        // (white smoke's extinction: PuffGrams is so much of white smoke's worth, whatever its share of soot)
                        tau0 = i == 0 || i == 4 ? 0f : MecWhite * pLam * Mathf.Exp(-0.5f * x * x) / (Sqrt2Pi * r) * pFade;
                    }
                    else
                    {
                        float fade = Mathf.Clamp01((lifeT - age) / (0.25f * lifeT));
                        if (tr.Column && nd.Law != null)
                        {
                            // (p151) a still fire's column: its soot risen and spread by its law, carried by the wind; its smoke a
                            // metre what the fire made a second over its speed along the column now, its puffing mixed out
                            float dz, sig, sp;
                            Vector3 off;
                            if (colMove && tr.Law != null)
                            {
                                // (p151b) by the column's law now, its own rise kept; and carried by the column's draught since
                                // it was laid
                                float dtm = (float)(now - nd.MovedAt);
                                if (dtm > 0f) { tr.Law.Move(ref nd.Z43, ref nd.B15, dtm, cU); nd.MovedAt = now; }
                                tr.Law.Place(nd.Z43, nd.B15, nd.Zf0, cU, out dz, out sig, out sp);
                                off = nd.Off + Vector3.up * dz + Window.Carried(age) + (tr.GustSum - nd.W0);
                                nd.ColAt = off; nd.ColSig = sig;
                            }
                            else
                            {
                                nd.Law.At(age, cU, out dz, out sig);
                                sp = nd.Law.Speed(age, cU);
                                off = nd.Off + Vector3.up * dz + Window.Carried(age);
                            }
                            nd.P = (Vector3)(rel + tr.Ex * off.x + tr.Ey * off.y + tr.Ez * off.z);
                            r = sig;
                            float beat = 1f + (nd.Beat - 1f) * Mathf.Exp(-age / cBeat);
                            tau0 = MecSoot * nd.Rate * beat / (Mathf.Max(sp, 0.05f) * Sqrt2Pi * r) * fade * fade * (3f - 2f * fade);
                        }
                        else
                        {
                            Vector3 off = nd.Off + Window.Carried(age);
                            nd.P = (Vector3)(rel + tr.Ex * off.x + tr.Ey * off.y + tr.Ez * off.z);
                            r = Mathf.Sqrt(nd.R0 * nd.R0 + 2f * spreadT * age);
                            // ((0.14.4) in a craft's wake: as wide as that)
                            if (nd.Wake > 0f) r = Mathf.Max(r, nd.WakeWide(age));
                            tau0 = mec * nd.Lambda / (Sqrt2Pi * r) * fade * fade * (3f - 2f * fade);
                            if (tr.Climb && nd.Kg.x >= 0f)
                            {
                                // (p218) its soot and white smoke a metre and the exhaust's water condensed as its tube's air has it
                                // now (Condensed, every half second), soot's share of what it takes out of the light; none where a
                                // window awake holds the trail (Shown); and the card's laid radius one that the trails' spread makes
                                // as wide as this
                                Vector3d at = camW + (Vector3d)nd.P;
                                nd.World = at; nd.WorldFrame = Time.frameCount;
                                // (p219) one a trail window has been read for: widening from the width it had there, its soot as it
                                // had it, the rest going over to the tube's own over Tune.ClimbTubeRelax (TakeFrom)
                                bool taken = nd.TakenExt >= 0f && Tune.ClimbTubeTake > 0.5f;
                                if (taken) r = Mathf.Sqrt(Mathf.Max(nd.TakenR2 + 2f * spreadT * Mathf.Max(age - nd.TakenAge, 0f), 0.01f));
                                if (nd.Cond < 0f || now - nd.WetAt > 0.5) { nd.Cond = Condensed(tr.Body, at, nd, r, age); nd.WetAt = now; }
                                float sootExt = MecSoot * nd.Kg.x, own = MecWhite * nd.Kg.y + WaterMec(nd.Cond, nd.Kg.x) * nd.Cond;
                                if (taken)
                                {
                                    sootExt = nd.TakenSoot * nd.TakenExt;
                                    float rest = (1f - nd.TakenSoot) * nd.TakenExt - nd.TakenModel;
                                    own = Mathf.Max(own + rest * Mathf.Exp(-(float)(now - nd.TakenAt) / Mathf.Max(Tune.ClimbTubeRelax, 0.1f)), 0f);
                                }
                                float ext = sootExt + own;
                                nd.Soot = ext > 0f ? sootExt / ext : 0f;
                                float shownNow = Shown(at);
                                tau0 = ext / (Sqrt2Pi * r) * fade * fade * (3f - 2f * fade) * shownNow;
                                if (dumping != null)
                                    dumping.Append(i).Append(' ').Append(tr.Body.GetAltitude(at).ToString("F0")).Append(' ').Append(nd.Dist.ToString("F0"))
                                           .Append(' ').Append(age.ToString("F2")).Append(' ').Append(nd.Gap ? 1 : 0).Append(' ').Append(shownNow.ToString("F2"))
                                           .Append(' ').Append(r.ToString("F1")).Append(' ').Append(ext.ToString("G3")).Append(' ').Append(nd.Soot.ToString("F2"))
                                           .Append(' ').Append((MecSoot * nd.Kg.x + MecWhite * nd.Kg.y + WaterMec(nd.Cond, nd.Kg.x) * Mathf.Max(nd.Cond, 0f)).ToString("G3"))
                                           .Append(' ').Append(taken ? nd.TakenExt.ToString("G3") : "-1").Append(' ').Append(taken ? (now - nd.TakenAt).ToString("F1") : "-1").Append('\n');
                                climbNodes++;
                                if (shownNow < 0.05f) climbHidden++;
                                if (climbProbe.Length == 0 && Tune.ClimbTubes > 0.5f && now - climbLogged > 2.9)
                                {
                                    // (the node just below where the windows take the trail over, and the one hidden over it)
                                    if (shownNow >= 0.05f) { probeBelow = Probe(tr.Body, at, nd, r, ext, age, shownNow); probeBelowI = i; }
                                    else if (probeBelowI == i - 1 && probeBelow.Length > 0)
                                        climbProbe = "below the windows: " + probeBelow + "; the first hidden: " + Probe(tr.Body, at, nd, r, ext, age, shownNow);
                                }
                                nd.R0Card = Mathf.Sqrt(Mathf.Max(r * r - 2f * spread * age, 0.01f));
                            }
                            if (tr.Evap > 0f)
                            {
                                if (Tune.LeakSat > 0.5f && tr.SatRho > 0f && tr.FuelPerWhite > 0f)
                                {
                                    // (p153b) its droplets evaporate as fast as the air round them takes their vapour: by (1 - S) of
                                    // the free rate, S its vapour's share of what saturates its tube's air (its fuel a metre over
                                    // the saturated vapour in a Gaussian tube's room, 4 pi r^2 a metre), never past where S is 1
                                    if (nd.EvapAt < 0.0) { nd.Liquid = 1f; nd.EvapAt = now; }
                                    float dte = (float)(now - nd.EvapAt);
                                    if (dte > 0f)
                                    {
                                        float a = nd.Lambda * tr.FuelPerWhite / (tr.SatRho * 4f * Mathf.PI * r * r);
                                        float was = nd.Liquid, S = Mathf.Clamp01(a * (1f - was));
                                        nd.Liquid = was * Mathf.Exp(-dte * (1f - S) / tr.Evap);
                                        if (a > 1f) nd.Liquid = Mathf.Max(nd.Liquid, Mathf.Min(was, 1f - 1f / a));
                                        nd.EvapAt = now;
                                    }
                                    tau0 *= nd.Liquid;
                                }
                                else tau0 *= Mathf.Exp(-age / tr.Evap);                                         // (p153: a leak's mist)
                            }
                        }
                        // (p143b) a piece's ends fade in and out over a few of its radii (the launch window's hand-over, a gap, the
                        // oldest nodes dropped, a motor burnt out: until p143b each a flat cut across the tube, ksp/build/run_s231);
                        // the head of one still fed over its laid radius and a half (its smoke is there up to the nozzle)
                        if (Tune.TubeFade > 0f)
                        {
                            float fe = Tune.TubeFade * r;
                            // ((0.14.4) a stream of tonnes a second is so dense that no fading shows: its ends are rounded off below)
                            bool round = nd.Wake > 0f && !(nd.Last && fedNow);
                            tau0 *= (nd.Capped || nd.Wake > 0f ? 1f : Smooth01((nd.Dist - nd.From) / fe)) * (round ? 1f : Smooth01((nd.To - nd.Dist) / (nd.Last && fedNow ? 1.5f * nd.R0 : fe)));
                        }
                    }
                    // (no thinner than most of a pixel: a trail far off is drawn as wide as that and as much thinner, its smoke
                    // across it the same, so that its pixels do not flicker as rays pass and miss it)
                    float least = 0.6f * pixel * Mathf.Max(Vector3.Dot(nd.P, F), 0f);
                    if (r < least) { tau0 *= r / least; r = least; }
                    nd.R = r; nd.Tau0 = tau0; nd.Index = -1;
                    if (nd.LitAt < 0.0) Light(tr, nd, sunPos, now);
                }
                // (the light of the older nodes again, a few a frame: the sun moves, and so do they)
                for (int k = 0; k < ns.Count && refresh > 0; k++)
                {
                    var nd = ns[(litTurn + k) % ns.Count];
                    if (now - nd.LitAt > 2.0) { Light(tr, nd, sunPos, now); refresh--; }
                }
                // (along the trail at each node: between the ways to its neighbours)
                for (int i = 0; i < ns.Count; i++)
                {
                    bool before = i > 0 && !ns[i].Gap, after = i + 1 < ns.Count && !ns[i + 1].Gap;
                    Vector3 d = Vector3.zero;
                    if (before) { var e = ns[i].P - ns[i - 1].P; float l = e.magnitude; if (l > 1e-4f) d += e / l; }
                    if (after) { var e = ns[i + 1].P - ns[i].P; float l = e.magnitude; if (l > 1e-4f) d += e / l; }
                    float dl = d.magnitude;
                    ns[i].Tan = dl > 1e-6f ? d / dl : i > 0 ? ns[i - 1].Tan : Vector3.up;
                }
                // (p151c, Tune.TubeCarry) each node's way across its axis that its lumps are laid round from (trails.comp's
                // trailAt): carried along the trail from the node before it (turned square to its own axis by the least turn)
                // and kept by each node from frame to frame in its anchor's axes, turned only as its own axis turns. Laid round
                // from the up there alone (as until p151c, and with TubeCarry 0) the frame spun round an axis standing within a
                // few degrees of upright, and a young column's lumps were a starburst of streaks (ksp/build/run_s246, fdg at 2
                // and 3 s).
                Vector3 exF = (Vector3)tr.Ex, eyF = (Vector3)tr.Ey, ezF = (Vector3)tr.Ez;
                for (int i = 0; i < ns.Count; i++)
                {
                    var nd = ns[i];
                    if (!carry) { nd.Xw = nd.Up.sqrMagnitude > 0.5f ? nd.Up : eyF; continue; }     // (trails.comp turns it square)
                    Vector3 t = nd.Tan, x;
                    bool carried = i > 0 && !nd.Gap;
                    if (nd.XrSet) x = exF * nd.Xr.x + eyF * nd.Xr.y + ezF * nd.Xr.z;
                    else x = carried ? ns[i - 1].Xw : eyF;
                    x -= Vector3.Dot(x, t) * t;
                    if (x.sqrMagnitude < 0.01f)
                    {
                        x = carried ? ns[i - 1].Xw : eyF;
                        x -= Vector3.Dot(x, t) * t;
                        if (x.sqrMagnitude < 0.01f) x = Vector3.Cross(t, Mathf.Abs(t.x) < 0.9f ? Vector3.right : Vector3.up);
                    }
                    x.Normalize();
                    nd.Xw = x;
                    nd.Xr = new Vector3(Vector3.Dot(x, exF), Vector3.Dot(x, eyF), Vector3.Dot(x, ezF));
                    nd.XrSet = true;
                }
                // (p151c, Tune.ColumnCap) a column's head while it is the soot of its first moments: the starting plume's cap
                // (Turner 1962: a buoyant vortex ring leading the column, wider than it), not the column cut off flat where its
                // first node is (its face, a cylinder, ended there: run_s246's flat-topped heads with their smears sideways).
                // Its first node and those under it widened to ColumnCap times the first's radius, back to their own over
                // ColumnCapUnder of the cap's face radii down the column; over it three nodes on a hemisphere of the cap's face
                // radius (TubeEdge of its radii), their smoke as dense as the head's, none at the top.
                pairA.Clear(); pairB.Clear();
                if (capOn && tr.Column)
                    for (int i = 0; i < ns.Count; i++)
                    {
                        var top = ns[i];
                        if (!top.Capped || !(i == 0 || top.Gap)) continue;
                        float R = top.R * Mathf.Max(Tune.ColumnCap, 1f), Rv = Mathf.Max(Tune.TubeEdge, 1f) * R;
                        float under = Mathf.Max(Tune.ColumnCapUnder, 0.1f) * Rv, dn = 0f;
                        for (int j = i; j < ns.Count; j++)
                        {
                            if (j > i) { if (ns[j].Gap) break; dn += (ns[j].P - ns[j - 1].P).magnitude; }
                            if (dn >= under) break;
                            if (R > ns[j].R) ns[j].R = Mathf.Lerp(ns[j].R, R, Smooth01(1f - dn / under));
                        }
                        if (top.Cap == null) top.Cap = new[] { new Node(), new Node(), new Node() };
                        Vector3 outw = -top.Tan;
                        for (int k = 0; k < 3; k++)
                        {
                            float hk = CapH[k], s = Mathf.Sqrt(Mathf.Max(1f - hk * hk, 0f));
                            var c = top.Cap[k];
                            c.P = top.P + outw * (hk * Rv);
                            c.R = Mathf.Max(R * s, 0.15f * R);
                            c.Tau0 = k == 2 ? 0f : top.Tau0 * s;
                            c.Tan = top.Tan; c.Xw = top.Xw; c.Up = top.Up; c.Soot = top.Soot;
                            c.Dist = top.Dist - hk * Rv; c.Born = top.Born; c.R0 = top.R0; c.Law = top.Law;
                            c.SunE = top.SunE; c.Sky = top.Sky; c.Gnd = top.Gnd; c.LitAt = top.LitAt;
                            c.Index = -1;
                        }
                        pairA.Add(top.Cap[2]); pairB.Add(top.Cap[1]);
                        pairA.Add(top.Cap[1]); pairB.Add(top.Cap[0]);
                        pairA.Add(top.Cap[0]); pairB.Add(top);
                    }
                // ((0.14.4) a leak's stream in a craft's wake: both its ends round, but the one still at the hole)
                if (tr.WideCard > 0f)
                    for (int i = 0; i < ns.Count; i++)
                    {
                        var nd = ns[i];
                        if (nd.Wake <= 0f) continue;
                        if ((i == 0 || nd.Gap) && i + 1 < ns.Count && !ns[i + 1].Gap) RoundEnd(nd, false);
                        else if ((i == ns.Count - 1 || ns[i + 1].Gap) && !nd.Gap && i > 0 && !(nd.Last && fedNow)) RoundEnd(nd, true);
                    }
                // (p220, Tune.TubeMerge) far off, or seen end on, a trail's nodes lie a pixel or less apart on the picture and a
                // tile's list (Tune.TubeMost, nearest first) was used up by the nearer ones: the farther trail went undrawn a tile's
                // breadth at a time (session 479: the lowest settings' climb from the tripod, up to 95 segments asked of a tile).
                // Its nodes are passed over while the stretch from the last one kept runs no more than TubeMerge pixels, the trail
                // taken as straight there and its smoke and light as mixed along it, as they are along any segment.
                if (mergePx > 0f && ns.Count > 2) MergePairs(ns, mergePx, wm, F, Rt, U, tanHalf, aspect, w, h);
                else for (int i = 1; i < ns.Count; i++) if (!ns[i].Gap) { pairA.Add(ns[i - 1]); pairB.Add(ns[i]); }
                for (int k = 0; k < pairA.Count; k++)
                {
                    Node a = pairA[k], b = pairB[k];
                    if (a.Tau0 < 0.003f && b.Tau0 < 0.003f) continue;
                    Vector3 ab = b.P - a.P;
                    float l2 = ab.sqrMagnitude;
                    if (l2 < 1e-6f) continue;
                    float rr = 4f * Mathf.Max(a.R, b.R) * wm;
                    // the nearest the camera comes to its axis
                    float f = Mathf.Clamp01(-Vector3.Dot(a.P, ab) / l2);
                    float key = (a.P + f * ab).magnitude;
                    var s = new Seg { A = a, B = b, Key = key, Seed = tr.Seed };
                    s.Seen = Footprint(a.P, b.P, rr, F, Rt, U, tanHalf, aspect, w, h, ref s);
                    // (p152) its shadow on the ground under its trail, along the sun's way, where that is in view (a segment out
                    // of view may cast one that is: the top of a fire's column over the picture's edge)
                    if (shadows && su > ShadowSun)
                    {
                        Vector3 sa = OnGround(a.P, gP, gU, su), sb = OnGround(b.P, gP, gU, su);
                        var sh = new Seg();
                        if (Footprint(sa, sb, Mathf.Min(rr / su, 3f * rr) + 1f, F, Rt, U, tanHalf, aspect, w, h, ref sh))
                        { s.Shadow = true; s.SX0 = sh.X0; s.SY0 = sh.Y0; s.SX1 = sh.X1; s.SY1 = sh.Y1; s.SRad = sh.Rad; }
                    }
                    if (!s.Seen && !s.Shadow) continue;
                    if (s.Seen && Mathf.Max(a.Tau0, b.Tau0) > 0.4f) Fine = true;
                    segs.Add(s);
                }
            }
            if (dumping != null)
            {
                try { File.AppendAllText(Path.Combine(SmokeFlight.Dir, "climbtube_dump.txt"), dumping.ToString()); }
                catch (Exception e) { Debug.LogError("[SmokeLab] the climb's tube's dump: " + e.Message); Tune.ClimbTubeDump = 0f; }
                dumping = null;
            }
            litTurn += 64;
            if (segs.Count == 0) return false;
            segs.Sort(ByKey);
            // the nodes the segments in view have, a block each in the light picture (the nearest segments first, as many as
            // are allowed)
            int maxNodes = Mathf.Clamp(Mathf.RoundToInt(Tune.TubeLit), 60, 8190);
            int kept = 0;
            for (int i = 0; i < segs.Count && kept < maxSegs; i++)
            {
                var s = segs[i];
                int need = (s.A.Index < 0 ? 1 : 0) + (s.B.Index < 0 ? 1 : 0);
                if (nNode + need > maxNodes) continue;
                if (s.A.Index < 0) s.A.Index = nNode++;
                if (s.B.Index < 0) s.B.Index = nNode++;
                segs[kept++] = s;
            }
            segs.RemoveRange(kept, segs.Count - kept);
            nSeg = segs.Count;
            // ---- the nodes: what trailprep.comp reads ----
            Grow(ref nodeBuf, NodeW * 4 * Rows(nNode));
            LampsNear(camW);
            for (int i = 0; i < segs.Count; i++) { WriteNode(segs[i].A); WriteNode(segs[i].B); }
            // ---- the segments ----
            Grow(ref segBuf, SegW * 4 * Rows(nSeg));
            widest = 0f;
            for (int i = 0; i < nSeg; i++)
            {
                var s = segs[i];
                int o = i * SegW * 4;
                Node a = s.A, b = s.B;
                widest = Mathf.Max(widest, 4f * Mathf.Max(a.R, b.R) * wm);
                Put(segBuf, o, a.P, a.R); Put(segBuf, o + 4, b.P, b.R);
                segBuf[o + 8] = a.Tau0; segBuf[o + 9] = b.Tau0; segBuf[o + 10] = a.Index; segBuf[o + 11] = b.Index;
                // (p151d: its end planes held within 60 degrees of square to its axis, EndPlane)
                Vector3 axS = b.P - a.P;
                float axL = axS.magnitude;
                axS = axL > 1e-6f ? axS / axL : a.Tan;
                Put(segBuf, o + 12, EndPlane(a.Tan, axS), a.Along); Put(segBuf, o + 16, EndPlane(b.Tan, axS), b.Along);
                Put(segBuf, o + 20, 0.5f * (a.SunE + b.SunE), s.Seed);
                // (p146: its albedo, for trails.comp; p147: by soot's share; p151: a still fire's column's its lumps' widening K, as
                // less than nothing: trails.comp gives it soot's albedo, uOmegaSoot)
                var law = a.Law ?? b.Law;
                Put(segBuf, o + 24, (a.Up + b.Up).normalized, law != null ? -Mathf.Max(law.K, 1e-3f) : Mathf.Lerp(omega, omegaSoot, a.Soot));
                // (p143b) the ends' ages and their radii as laid: the lumps' layers and how many pixels across they come out
                segBuf[o + 28] = Mathf.Max((float)(now - a.Born), 0f); segBuf[o + 29] = Mathf.Max((float)(now - b.Born), 0f);
                segBuf[o + 30] = a.R0Card > 0f ? a.R0Card : a.R0; segBuf[o + 31] = b.R0Card > 0f ? b.R0Card : b.R0;
                // (p151c) the ways across their axes the lumps are laid round from (trails.comp's trailAt)
                Put(segBuf, o + 32, a.Xw, 0f); Put(segBuf, o + 36, b.Xw, b.KCard);
                // ((0.14.4)) the fires' light on it
                Vector3 fireE = 0.5f * (a.FireE + b.FireE), fireTo = a.FireTo * a.FireE.magnitude + b.FireTo * b.FireE.magnitude;
                bool fired = fireE.sqrMagnitude > 0f && fireTo.sqrMagnitude > 0f;
                Put(segBuf, o + 40, fired ? fireTo.normalized : Vector3.up, fired ? 1f : 0f); Put(segBuf, o + 44, fireE, 0f);
            }
            // ---- the tiles: each one's segments, nearest first ----
            long binFrom = System.Diagnostics.Stopwatch.GetTimestamp();
            tilesX = (w + Tile - 1) / Tile; tilesY = (h + Tile - 1) / Tile;
            int nt = tilesX * tilesY;
            if (tileLists == null || tileLists.Length < nt)
            {
                var was = tileLists;
                tileLists = new List<int>[nt];
                for (int i = 0; i < nt; i++) tileLists[i] = was != null && i < was.Length ? was[i] : new List<int>();
            }
            for (int i = 0; i < nt; i++) tileLists[i].Clear();
            if (tileAsks == null || tileAsks.Length < nt) tileAsks = new int[nt];
            System.Array.Clear(tileAsks, 0, nt);
            tilesFull = tileTurned = tileAsked = 0;
            // (p147c, Tune.TubeCoarse) the coarse tiles, cf fine ones a side, for the segments whose footprint is wider than
            // Tune.TubeCoarseAt pixels: a puff some 300 pixels round is some 90 entries of them, not some 1,100 of the fine ones
            int cf = Mathf.Clamp(Mathf.RoundToInt(Tune.TubeCoarse), 1, 16);
            int CT = Tile * cf;
            int ctX = (tilesX + cf - 1) / cf, ctY = (tilesY + cf - 1) / cf, nc = cf > 1 ? ctX * ctY : 0;
            if (nc > 0 && (coarseLists == null || coarseLists.Length < nc))
            {
                var was = coarseLists;
                coarseLists = new List<int>[nc];
                for (int i = 0; i < nc; i++) coarseLists[i] = was != null && i < was.Length ? was[i] : new List<int>();
            }
            for (int i = 0; i < nc; i++) coarseLists[i].Clear();
            float coarseAt = Mathf.Max(Tune.TubeCoarseAt, Tile);
            int perTile = Mathf.Clamp(Mathf.RoundToInt(Tune.TubeMost), 1, 1024);
            for (int i = 0; i < nSeg; i++)
            {
                var s = segs[i];
                if (!s.Seen) continue;                      // (p152: its shadow alone is in view)
                bool big = nc > 0 && s.Rad > coarseAt;
                int T = big ? CT : Tile, nx = big ? ctX : tilesX, ny = big ? ctY : tilesY;
                var lists = big ? coarseLists : tileLists;
                float reachT = 0.7072f * T;
                int tx0 = Mathf.Max(0, (int)Mathf.Floor((Mathf.Min(s.X0, s.X1) - s.Rad) / T)), tx1 = Mathf.Min(nx - 1, (int)Mathf.Floor((Mathf.Max(s.X0, s.X1) + s.Rad) / T));
                int ty0 = Mathf.Max(0, (int)Mathf.Floor((Mathf.Min(s.Y0, s.Y1) - s.Rad) / T)), ty1 = Mathf.Min(ny - 1, (int)Mathf.Floor((Mathf.Max(s.Y0, s.Y1) + s.Rad) / T));
                float dx = s.X1 - s.X0, dy = s.Y1 - s.Y0, d2 = dx * dx + dy * dy, reach = s.Rad + reachT;
                for (int ty = ty0; ty <= ty1; ty++)
                    for (int tx = tx0; tx <= tx1; tx++)
                    {
                        // (the tile's middle within reach of the segment as drawn on the picture)
                        float cx = (tx + 0.5f) * T - s.X0, cy = (ty + 0.5f) * T - s.Y0;
                        float q = d2 > 1e-6f ? Mathf.Clamp01((cx * dx + cy * dy) / d2) : 0f;
                        float ex = cx - q * dx, ey = cy - q * dy;
                        if (ex * ex + ey * ey > reach * reach) continue;
                        var list = lists[ty * nx + tx];
                        if (list.Count < perTile) list.Add(i);
                        else
                        {
                            if (list.Count == perTile && !big && tileAsks[ty * nx + tx] == perTile) tilesFull++;
                            tileTurned++;
                        }
                        if (!big) { int asked = ++tileAsks[ty * nx + tx]; if (asked > tileAsked) tileAsked = asked; }
                    }
            }
            Grow(ref tileBuf, tilesX * tilesY * 4);
            int total = 0, totalC = 0;
            for (int i = 0; i < nt; i++) total += tileLists[i].Count;
            for (int i = 0; i < nc; i++) totalC += coarseLists[i].Count;
            // (p152, Tune.TubeShadow) the segments' shadows on the ground, binned by tiles of ShadowTile pixels where they fall
            int stX = (w + ShadowTile - 1) / ShadowTile, stY = (h + ShadowTile - 1) / ShadowTile, nst = stX * stY, totalS = 0;
            if (shadowLists == null || shadowLists.Length < nst)
            {
                var was = shadowLists;
                shadowLists = new List<int>[nst];
                for (int i = 0; i < nst; i++) shadowLists[i] = was != null && i < was.Length ? was[i] : new List<int>();
            }
            for (int i = 0; i < nst; i++) shadowLists[i].Clear();
            if (shadows)
            {
                float reachS = 0.7072f * ShadowTile;
                for (int i = 0; i < nSeg; i++)
                {
                    var s = segs[i];
                    if (!s.Shadow) continue;
                    int tx0 = Mathf.Max(0, (int)Mathf.Floor((Mathf.Min(s.SX0, s.SX1) - s.SRad) / ShadowTile)), tx1 = Mathf.Min(stX - 1, (int)Mathf.Floor((Mathf.Max(s.SX0, s.SX1) + s.SRad) / ShadowTile));
                    int ty0 = Mathf.Max(0, (int)Mathf.Floor((Mathf.Min(s.SY0, s.SY1) - s.SRad) / ShadowTile)), ty1 = Mathf.Min(stY - 1, (int)Mathf.Floor((Mathf.Max(s.SY0, s.SY1) + s.SRad) / ShadowTile));
                    float dx = s.SX1 - s.SX0, dy = s.SY1 - s.SY0, d2 = dx * dx + dy * dy, reach = s.SRad + reachS;
                    for (int ty = ty0; ty <= ty1; ty++)
                        for (int tx = tx0; tx <= tx1; tx++)
                        {
                            float cx = (tx + 0.5f) * ShadowTile - s.SX0, cy = (ty + 0.5f) * ShadowTile - s.SY0;
                            float q = d2 > 1e-6f ? Mathf.Clamp01((cx * dx + cy * dy) / d2) : 0f;
                            float ex = cx - q * dx, ey = cy - q * dy;
                            if (ex * ex + ey * ey > reach * reach) continue;
                            var list = shadowLists[ty * stX + tx];
                            if (list.Count < perTile) list.Add(i);
                        }
                }
                for (int i = 0; i < nst; i++) totalS += shadowLists[i].Count;
            }
            Grow(ref listBuf, ListW * Rows((total + totalC + totalS + ListW - 1) / ListW, 1));
            for (int i = 0; i < nt; i++)
            {
                var list = tileLists[i];
                tileBuf[i * 4] = nList; tileBuf[i * 4 + 1] = list.Count; tileBuf[i * 4 + 2] = 0f; tileBuf[i * 4 + 3] = 0f;
                for (int k = 0; k < list.Count; k++) listBuf[nList++] = list[k];
            }
            // (the coarse lists after the fine ones; each fine tile told where its coarse tile's is, in its texel's z and w)
            if (nc > 0)
            {
                if (coarseFirst == null || coarseFirst.Length < nc) coarseFirst = new int[nc];
                for (int c = 0; c < nc; c++)
                {
                    var list = coarseLists[c];
                    coarseFirst[c] = nList;
                    for (int k = 0; k < list.Count; k++) listBuf[nList++] = list[k];
                }
                for (int ty = 0; ty < tilesY; ty++)
                    for (int tx = 0; tx < tilesX; tx++)
                    {
                        int i = ty * tilesX + tx, c = (ty / cf) * ctX + tx / cf;
                        tileBuf[i * 4 + 2] = coarseFirst[c]; tileBuf[i * 4 + 3] = coarseLists[c].Count;
                    }
            }
            Grow(ref shadowTileBuf, nst * 4);
            for (int i = 0; i < nst; i++)
            {
                var list = shadowLists[i];
                shadowTileBuf[i * 4] = nList; shadowTileBuf[i * 4 + 1] = list.Count; shadowTileBuf[i * 4 + 2] = 0f; shadowTileBuf[i * 4 + 3] = 0f;
                for (int k = 0; k < list.Count; k++) listBuf[nList++] = list[k];
            }
            shadowTilesX = stX; shadowTilesY = stY; EntriesShadow = totalS;
            Segments = nSeg; Lit = nNode; Entries = nList - totalS; EntriesCoarse = totalC;
            BinMs = Mathf.Lerp(BinMs, (float)((System.Diagnostics.Stopwatch.GetTimestamp() - binFrom) * 1000.0 / System.Diagnostics.Stopwatch.Frequency), 0.05f);
            // ---- to the card ----
            long upFrom = System.Diagnostics.Stopwatch.GetTimestamp();
            Upload(ref nodeTex, ref nodeBytes, nodeBuf, NodeW, nodeBuf.Length / (NodeW * 4), TextureFormat.RGBAFloat, 16);
            Upload(ref segTex, ref segBytes, segBuf, SegW, segBuf.Length / (SegW * 4), TextureFormat.RGBAFloat, 16);
            Upload(ref tileTex, ref tileBytes, tileBuf, tilesX, tilesY, TextureFormat.RGBAFloat, 16);
            Upload(ref listTex, ref listBytes, listBuf, ListW, listBuf.Length / ListW, TextureFormat.RFloat, 4);
            Upload(ref shadowTileTex, ref shadowTileBytes, shadowTileBuf, shadowTilesX, shadowTilesY, TextureFormat.RGBAFloat, 16);
            long doneAt = System.Diagnostics.Stopwatch.GetTimestamp();
            double tick = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            UpMs = Mathf.Lerp(UpMs, (float)((doneAt - upFrom) * tick), 0.05f);
            PrepMs = Mathf.Lerp(PrepMs, (float)((doneAt - prepFrom) * tick), 0.05f);
            return true;
        }

        /// <summary>(p152) Where a point's shadow falls on the ground (the plane through gP across gU), along the sun's way: the
        /// point itself if it is not over the ground. su: the sun's height over the ground (the sine of its elevation).</summary>
        Vector3 OnGround(Vector3 p, Vector3 gP, Vector3 gU, float su)
        {
            float hgt = Vector3.Dot(p - gP, gU);
            return hgt > 0f ? p - sunDir * (hgt / su) : p;
        }

        /// <summary>
        /// (p220) A trail's segments this frame into pairA and pairB, its nodes passed over while the stretch from the last one kept
        /// runs no more than px pixels on the picture (the length of its path there, not the distance between its ends). Kept: the
        /// first and the last of each piece (between gaps), any node within its tube's reach of the camera's plane (and the nodes
        /// either side of it), and a node where the smoke begins or ends (its tau0 under 0.003 and a neighbour's not, or the other
        /// way round: segments with both ends so thin are not drawn, so a stretch passed over is all drawn or all not). (p220b) And
        /// only while the nodes passed over, and the one beyond, are alike (Alike) the stretch's first.
        /// </summary>
        void MergePairs(List<Node> ns, float px, float wm, Vector3 F, Vector3 Rt, Vector3 U, float tanHalf, float aspect, int w, int h)
        {
            float kx = 0.5f * w / (tanHalf * aspect), ky = 0.5f * h / tanHalf;
            float alike = Mathf.Max(Tune.TubeMergeAlike, 0f);
            int a = 0;
            float run = 0f, xPrev = 0f, yPrev = 0f;
            bool okPrev = Project(ns[0], wm, F, Rt, U, kx, ky, out xPrev, out yPrev);
            for (int i = 1; i < ns.Count; i++)
            {
                Node nd = ns[i];
                float x, y;
                bool ok = Project(nd, wm, F, Rt, U, kx, ky, out x, out y);
                if (nd.Gap)
                {
                    if (i - 1 > a) Joined(ns, a, i - 1);
                    a = i; run = 0f;
                }
                else
                {
                    float dx = x - xPrev, dy = y - yPrev;
                    float step = ok && okPrev ? Mathf.Sqrt(dx * dx + dy * dy) : float.PositiveInfinity;
                    if (i - 1 > a)
                    {
                        bool thin = ns[i - 1].Tau0 < 0.003f;
                        if (run + step > px || thin != (ns[i - 2].Tau0 < 0.003f) || thin != (nd.Tau0 < 0.003f)
                            || !Alike(ns[a], ns[i - 1], alike) || !Alike(ns[a], nd, alike))
                        {
                            Joined(ns, a, i - 1);
                            a = i - 1; run = 0f;
                        }
                    }
                    run += step;
                }
                xPrev = x; yPrev = y; okPrev = ok;
            }
            if (ns.Count - 1 > a) Joined(ns, a, ns.Count - 1);
        }

        /// <summary>(p220b) Whether two nodes' smoke (tau0), radius and sunlight are within the share k of each other, and their
        /// soot's shares within k.</summary>
        static bool Alike(Node p, Node q, float k)
        {
            if (Mathf.Abs(p.Tau0 - q.Tau0) > k * Mathf.Max(p.Tau0, q.Tau0)) return false;
            if (Mathf.Abs(p.R - q.R) > k * Mathf.Max(p.R, q.R)) return false;
            if (Mathf.Abs(p.Soot - q.Soot) > k) return false;
            float sp = p.SunE.magnitude, sq = q.SunE.magnitude;
            return Mathf.Abs(sp - sq) <= k * Mathf.Max(sp, sq);
        }

        /// <summary>(p220) One segment from node a to node b of a trail, the nodes between passed over.</summary>
        void Joined(List<Node> ns, int a, int b)
        {
            pairA.Add(ns[a]); pairB.Add(ns[b]);
            mergedNodes += b - a - 1;
            mergeNodesIn += b - a;
        }

        /// <summary>(p220) A node's place on the picture (pixels from its middle), if it lies beyond its tube's reach of the camera's
        /// plane.</summary>
        static bool Project(Node nd, float wm, Vector3 F, Vector3 Rt, Vector3 U, float kx, float ky, out float x, out float y)
        {
            float z = Vector3.Dot(nd.P, F);
            if (z <= 4f * nd.R * wm + 1f) { x = y = 0f; return false; }
            x = Vector3.Dot(nd.P, Rt) / z * kx;
            y = Vector3.Dot(nd.P, U) / z * ky;
            return true;
        }

        /// <summary>The segment's place on the picture (pixels: its ends, and how far its tube can reach either side of the line
        /// between them), if any of it is in view and in front of the camera.</summary>
        static bool Footprint(Vector3 pa, Vector3 pb, float rr, Vector3 F, Vector3 Rt, Vector3 U, float tanHalf, float aspect, int w, int h, ref Seg s)
        {
            const float zn = 0.05f;
            float za = Vector3.Dot(pa, F), zb = Vector3.Dot(pb, F);
            if (za < -rr && zb < -rr) return false;                                    // behind the camera, all of it
            if (za < rr + zn || zb < rr + zn)
            {
                // an end within its reach of the camera's plane, or behind it: the part in front, as wide as the camera's
                // nearness to it allows (the whole picture where the camera is near or in the tube)
                if (za < zn && zb < zn) { s.X0 = s.X1 = 0.5f * w; s.Y0 = s.Y1 = 0.5f * h; s.Rad = w + h; return true; }
                if (za < zn) { pa = pa + (pb - pa) * ((zn - za) / (zb - za)); za = zn; }
                if (zb < zn) { pb = pb + (pa - pb) * ((zn - zb) / (za - zb)); zb = zn; }
            }
            float k = 0.5f * h / tanHalf;                   // pixels a radian, near the middle
            s.X0 = (Vector3.Dot(pa, Rt) / (za * tanHalf * aspect) + 1f) * 0.5f * w;
            s.Y0 = (Vector3.Dot(pa, U) / (za * tanHalf) + 1f) * 0.5f * h;
            s.X1 = (Vector3.Dot(pb, Rt) / (zb * tanHalf * aspect) + 1f) * 0.5f * w;
            s.Y1 = (Vector3.Dot(pb, U) / (zb * tanHalf) + 1f) * 0.5f * h;
            float zNear = Mathf.Min(za, zb);
            if (Tune.TubeSphere > 0.5f)
            {
                // (p147c) the outline its spheres cast: one of radius rr seen at an angle theta off the picture's middle, alpha
                // across, reaches k (tan(theta + alpha) - tan theta) = k sin(alpha) / (cos(theta + alpha) cos(theta)) out from
                // where its middle falls; alpha taken from the nearer end's depth (the nearest any of it is, and over its own
                // way to it) and theta the farther end's off the middle: no sphere along it reaches farther
                float sa = rr / Mathf.Max(zNear, zn);
                if (sa >= 0.98f) s.Rad = w + h;
                else
                {
                    float ca = Mathf.Sqrt(1f - sa * sa);
                    float ct = Mathf.Clamp(Mathf.Min(za / Mathf.Max(pa.magnitude, 1e-4f), zb / Mathf.Max(pb.magnitude, 1e-4f)), 0.05f, 1f);
                    float st = Mathf.Sqrt(1f - ct * ct), cta = ct * ca - st * sa;
                    s.Rad = cta > 0.05f ? Mathf.Min(k * sa / (cta * ct) + 1f, w + h) : w + h;
                }
            }
            else s.Rad = Mathf.Min(rr / Mathf.Max(zNear - rr, zn) * k * 1.2f + 1f, w + h);
            float x0 = Mathf.Min(s.X0, s.X1) - s.Rad, x1 = Mathf.Max(s.X0, s.X1) + s.Rad, y0 = Mathf.Min(s.Y0, s.Y1) - s.Rad, y1 = Mathf.Max(s.Y0, s.Y1) + s.Rad;
            return x1 >= 0f && x0 <= w && y1 >= 0f && y0 <= h;
        }

        /// <summary>A node's light, from where it is: the sun's irradiance, the sky's mean radiance over the upper half of the sky,
        /// and the ground's under it (Window.SunAndSky, as the windows' at its height).</summary>
        static void Light(Trail tr, Node nd, Vector3d sunPos, double now)
        {
            Vector3d world = tr.O + tr.Ex * nd.Off.x + tr.Ey * nd.Off.y + tr.Ez * nd.Off.z;
            Vector3d upD = world - tr.Body.position;
            double rad = upD.magnitude;
            upD /= Math.Max(rad, 1.0);
            double alt = rad - tr.Body.Radius;
            float pres = (float)Math.Max(tr.Body.GetPressure(alt) * 1000.0, 50.0);
            float sinEl = (float)Vector3d.Dot((sunPos - world).normalized, upD);
            Vector3 sunE, zen, hor;
            Vector3 far;
            Overhead.Shade under = Overhead.At(tr.Body, world, sunPos);
            Window.SunAndSky(sinEl, pres, under, out sunE, out zen, out hor, out far, tr.Body);     // ((0.14.4) under the weather's clouds)
            nd.SunE = sunE;
            // (the sky's radiance, hor + (zen - hor) mu^0.42, over the upper half: its mean, and what it and the sun put on the
            // ground, which sends back its albedo of that over pi)
            nd.Sky = hor + (zen - hor) / 1.42f;
            Vector3 onGround = sunE * Mathf.Max(sinEl, 0f) + Mathf.PI * hor + (2f * Mathf.PI / 2.42f) * (zen - hor);
            Vector3 albedo = !tr.Body.ocean && Tune.LooseGround > 0.5f && SmokeFlight.HostGround.x > 0f ? SmokeFlight.HostGround : Grass;
            if (tr.Paved && Tune.ColumnPaved > 0f)
            {
                // (p151b) a column standing on the runway: the concrete's share of its view of the ground, a strip's view factor
                // from this high (its foot some metres over it)
                float h = Mathf.Max(nd.ColAt.y, 0f) + 2f, a = Tune.ColumnPaved;
                albedo = Vector3.Lerp(albedo, Concrete, a / Mathf.Sqrt(a * a + h * h));
            }
            nd.Gnd = Window.FromBelow(under, Vector3.Scale(albedo, onGround) / Mathf.PI);
            nd.Up = (Vector3)upD;
            nd.LitAt = now;
        }

        /// <summary>A node's row for trailprep.comp: (log tau0, the sun's angle to the axis, the way to the camera's angle to it
        /// and azimuth round it from the sun's side), (the same from the up side), the sun's irradiance, the sky's, the ground's.</summary>
        void WriteNode(Node nd)
        {
            int o = nd.Index * NodeW * 4;
            if (nodeBuf[o + 31] == 1f && nodeBuf[o + 30] == nd.Index) return;      // (written already this frame)
            Vector3 W = -nd.P;
            float wl = W.magnitude;
            W = wl > 1e-4f ? W / wl : -nd.Tan;
            float thS, gS, pS, thE, gE, pE;
            Angles(nd.Tan, sunDir, W, out thS, out gS, out pS);
            Angles(nd.Tan, nd.Up, W, out thE, out gE, out pE);
            nodeBuf[o] = Mathf.Log(Mathf.Max(nd.Tau0, 1e-3f)); nodeBuf[o + 1] = thS; nodeBuf[o + 2] = gS; nodeBuf[o + 3] = pS;
            nodeBuf[o + 4] = thE; nodeBuf[o + 5] = gE; nodeBuf[o + 6] = pE; nodeBuf[o + 7] = nd.Soot;   // (p146: which table; p147: soot's share, the two mixed)
            Put(nodeBuf, o + 8, nd.SunE, 0f); Put(nodeBuf, o + 12, nd.Sky, 0f); Put(nodeBuf, o + 16, nd.Gnd, 0f);
            Fired(nd);
            if (nd.FireE.sqrMagnitude > 0f)
            {
                float thF, gF, pF;
                Angles(nd.Tan, nd.FireTo, W, out thF, out gF, out pF);
                nodeBuf[o + 20] = thF; nodeBuf[o + 21] = gF; nodeBuf[o + 22] = pF; nodeBuf[o + 23] = nd.FireAll;
                Put(nodeBuf, o + 24, nd.FireE, 0f);
            }
            nodeBuf[o + 30] = nd.Index; nodeBuf[o + 31] = 1f;                       // (texel 7: a mark that it is written)
        }

        /// <summary>((0.14.4), Tune.TubeFires) A fire that lights the trails near it: an engine's flame, Long m from At along Way and R m to a side, or a blast's fireball (Long 0), R m in radius; its light (cd, by colour) sideways, and of a
        /// ball the share it sends straight up or down, at 45 degrees and level (Ways, by Up; none: all round alike).</summary>
        public struct Lamp { public Vector3 At, Way, Cd, Up, Ways; public float Long, R, Reach2; }
        readonly List<Lamp> lamps = new List<Lamp>();
        const float FireLeast = 300f;                       // (lux: a three hundredth of the sun's; what gives less is left out)
        static float Lum(Vector3 c) { return 0.2126f * c.x + 0.7152f * c.y + 0.0722f * c.z; }

        /// <summary>The fires that light the trails this frame, from the camera.</summary>
        void LampsNear(Vector3d camW)
        {
            lamps.Clear();
            if (Tune.TubeFires <= 0f) return;
            foreach (var f in SceneLights.Fires) lamps.Add(new Lamp { At = (Vector3)(f.At - camW), Cd = f.Cd, Up = (Vector3)f.Up, Ways = f.Ways, R = Mathf.Max(f.R, 1f) });
            SmokeFlight.FlamesNow(camW, Window.NightOpen(shadowSin), lamps);
            for (int i = lamps.Count - 1; i >= 0; i--)
            {
                var l = lamps[i];
                l.Cd *= Tune.TubeFires;
                float far = Mathf.Sqrt(Lum(l.Cd) / FireLeast) + l.Long + l.R;
                l.Reach2 = far * far;
                lamps[i] = l;
            }
        }

        /// <summary>The fires' light on a node: each fire's as from its middle, a flame's from four places along it, none nearer than its own size; of all of it the way it comes from together, and the rest as from all round.</summary>
        void Fired(Node nd)
        {
            nd.FireE = Vector3.zero; nd.FireAll = 0f;
            Vector3 one = Vector3.zero, sum = Vector3.zero;
            float all = 0f;
            for (int i = 0; i < lamps.Count; i++)
            {
                var l = lamps[i];
                Vector3 to = l.At - nd.P;
                if (to.sqrMagnitude > l.Reach2) continue;
                float lum = Lum(l.Cd), size = l.R + (l.Long > 0f ? 0.5f * nd.R : 0f);
                int parts = l.Long > 0f ? 4 : 1;
                for (int p = 0; p < parts; p++)
                {
                    Vector3 d = parts > 1 ? to + l.Way * ((p + 0.5f) / parts * l.Long) : to;
                    float d2 = d.sqrMagnitude, len = Mathf.Sqrt(Mathf.Max(d2, 1e-6f)), e = 1f / (parts * (d2 + size * size));
                    if (parts > 1) { float c = Vector3.Dot(d, l.Way) / len; e *= Mathf.Max(Mathf.Sqrt(Mathf.Max(1f - c * c, 0f)), 0.15f); }       // (seen from its end it is as much shorter)
                    else if (l.Ways != Vector3.zero)
                    {
                        float t = Mathf.Acos(Mathf.Clamp01(Mathf.Abs(Vector3.Dot(d, l.Up)) / len)) * (Mathf.Rad2Deg / 45f);
                        e *= Mathf.Clamp01(t <= 1f ? Mathf.Lerp(l.Ways.x, l.Ways.y, t) : Mathf.Lerp(l.Ways.y, l.Ways.z, t - 1f));
                    }
                    one += d * (lum * e / len); sum += l.Cd * e; all += lum * e;
                }
            }
            if (all < FireLeast) return;
            float way = one.magnitude, k = Mathf.Max(way / all, 1e-3f);
            nd.FireTo = way > 1e-3f * all ? one / way : nd.Up.sqrMagnitude > 0.5f ? nd.Up : Vector3.up;
            nd.FireE = sum * k;
            nd.FireAll = (1f - Mathf.Min(k, 1f)) / (k * 4f * Mathf.PI);
        }

        /// <summary>
        /// The frame a light is laid out in round a tube's axis (as tube_table.py's and trails.comp's): z the axis turned toward
        /// the light, x the light's way square to it, y = z cross x. The light's angle to the axis (0 to 90), and the way to the
        /// camera's angle to z and azimuth round it from x (degrees).
        /// </summary>
        static void Angles(Vector3 axis, Vector3 toward, Vector3 W, out float theta, out float gamma, out float phi)
        {
            float c = Vector3.Dot(toward, axis);
            Vector3 z = c >= 0f ? axis : -axis;
            Vector3 xp = toward - c * axis;
            Vector3 x = xp.sqrMagnitude > 1e-6f ? xp.normalized : Vector3.Cross(z, Mathf.Abs(z.x) < 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 y = Vector3.Cross(z, x);
            theta = Mathf.Acos(Mathf.Clamp(Mathf.Abs(c), 0f, 1f)) * Mathf.Rad2Deg;
            gamma = Mathf.Acos(Mathf.Clamp(Vector3.Dot(W, z), -1f, 1f)) * Mathf.Rad2Deg;
            phi = Mathf.Atan2(Vector3.Dot(W, y), Vector3.Dot(W, x)) * Mathf.Rad2Deg;
        }

        static void Put(float[] b, int o, Vector3 v, float w) { b[o] = v.x; b[o + 1] = v.y; b[o + 2] = v.z; b[o + 3] = w; }
        /// <summary>Rows for n things, a power of two from <paramref name="least"/> (so that the textures are seldom made anew).</summary>
        static int Rows(int n, int least = 64) { int r = least; while (r < n) r *= 2; return r; }
        /// <summary>A buffer of at least n, cleared (the marks in the nodes' rows with it); made anew, smaller, where it is more
        /// than four times what is needed (a busy frame once must not make every later frame send as much to the card).</summary>
        static void Grow(ref float[] b, int n)
        {
            if (b.Length < n || b.Length > 4 * n && b.Length > 16384) b = new float[n];
            else Array.Clear(b, 0, b.Length);
        }

        static void Upload(ref Texture2D tex, ref byte[] bytes, float[] data, int w, int h, TextureFormat format, int texelBytes)
        {
            h = Mathf.Max(h, 1);
            if (tex == null || tex.width != w || tex.height != h)
            {
                if (tex != null) UnityEngine.Object.Destroy(tex);
                tex = new Texture2D(w, h, format, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "SmokeLab/tubes" };
            }
            int n = w * h * texelBytes;
            if (bytes == null || bytes.Length != n) bytes = new byte[n];
            Buffer.BlockCopy(data, 0, bytes, 0, Math.Min(n, data.Length * 4));
            tex.LoadRawTextureData(bytes);
            tex.Apply(false, false);
        }

        /// <summary>
        /// Draw the trails Prepare found: each node's light (trailprep.comp), then the picture (trails.comp) into pic and aux from
        /// column offX on, w by h. <paramref name="stats"/>: aux takes where along each ray the trails' smoke lies, for view.comp;
        /// otherwise the scene's depth, for the composite.
        /// </summary>
        // ((0.14.4) air: with the air between the camera and it on it already, for a picture laid in where the windows' has it on (tubelay.comp))
        public void Draw(RenderTexture pic, RenderTexture aux, int offX, int w, int h, Camera cam, Texture depth, bool stats, bool air = false)
        {
            if (nSeg == 0) return;
            long runFrom = System.Diagnostics.Stopwatch.GetTimestamp();
            try { DrawInner(pic, aux, offX, w, h, cam, depth, stats, air); }
            finally { RunMs = Mathf.Lerp(RunMs, (float)((System.Diagnostics.Stopwatch.GetTimestamp() - runFrom) * 1000.0 / System.Diagnostics.Stopwatch.Frequency), 0.05f); }
        }
        /// <summary>(p147c) For the log: the processor's time (ms, smoothed) handing the card the trails' two kernels.</summary>
        public float RunMs;

        void DrawInner(RenderTexture pic, RenderTexture aux, int offX, int w, int h, Camera cam, Texture depth, bool stats, bool air)
        {
            if (prep == null) { prep = SmokeFlight.Kernels.Get("trailprep"); draw = SmokeFlight.Kernels.Get("trails"); mine.Add(prep); mine.Add(draw); }
            int rows = (nNode + Cols - 1) / Cols, lh = BlockH * Mathf.Max(8, (rows + 7) / 8 * 8);
            if (lightTex == null || lightTex.height < BlockH * rows)
            {
                if (lightTex != null) { lightTex.Release(); UnityEngine.Object.Destroy(lightTex); }
                lightTex = new RenderTexture(Cols * BlockW, lh, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                    { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "SmokeLab/tubes light" };
                lightTex.Create();
            }
            // (all of it: a part by rows through GL.Viewport may be counted from the bottom on D3D11, where the kernel's pixel
            // numbers are counted from the top; the blocks past the last node return at once)
            prep.Flat("uTable", table).Flat("uTableSoot", tableSoot != null ? tableSoot : table).Flat("uNodes", nodeTex).I("uNumNodes", nNode).RunFlat(lightTex);
            var t = cam.transform;
            bool hasDepth = depth != null;
            var dpar = hasDepth ? new Vector4(1f, cam.nearClipPlane, cam.farClipPlane, SystemInfo.usesReversedZBuffer ? 1f : 0f) : Vector4.zero;
            Texture dtex = hasDepth ? depth : Texture2D.whiteTexture;
            draw.Flat("uDepth", dtex).I3("uDepthSize", dtex.width, dtex.height, 0).V("uDepthPar", dpar).I3("uRes", w, h, 0).I("uOffX", offX)
                .V("uCamR", t.right).V("uCamU", t.up).V("uCamF", t.forward).F("uTanHalf", Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad))
                .V("uSunDir", sunDir).F("uG1", g1).F("uG2", g2).F("uGMix", gMix).F("uOmega", omega).F("uOmegaSoot", omegaSoot)
                .V("uSootF", SootBy(Tune.SootSpectral)).V("uSootW", SootBy(Tune.SootOmegaTilt)).F("uColEdge", Mathf.Clamp01(Tune.ColumnEdge))
                .Flat("uSeg", segTex).Flat("uTiles", tileTex).Flat("uList", listTex).Flat("uLight", lightTex).V("uLightSize", new Vector4(lightTex.width, lightTex.height, 0f, 0f))
                .I("uTile", Tile).I("uMost", Mathf.Clamp(Mathf.RoundToInt(Tune.TubeMost), 1, 1024)).I("uSamples", Mathf.Clamp(Mathf.RoundToInt(Tune.TubeSamples), 1, 32))
                .F("uTauCut", Mathf.Clamp(Tune.TubeTauCut, 1e-6f, 0.05f)).F("uWidest", widest)
                .F("uStats", stats ? 1f : 0f)
                // (p152) the shadows' bins and how much of a host surface's light is not the sun's (Settings.ShadowAmb)
                .Flat("uShadowTiles", shadowsNow && shadowTileTex != null ? (Texture)shadowTileTex : tileTex).I("uShadowTile", ShadowTile)
                .F("uShadow", shadowsNow && shadowTileTex != null ? 1f : 0f).F("uShadowAmb", Window.ShadowFloor(SmokeFlight.S != null ? Mathf.Clamp01(SmokeFlight.S.ShadowAmb) : 0.35f, shadowSin, shadowThrough));
            if (!stats || air) AirBetween.Set(draw, t.position, d => d); else AirBetween.None(draw);          // ((0.14.4) drawn alone, the air between; else the windows' picture has it)
            // (p143b) the lumps: their map, strengths, tiles, layers, the face (none: a smooth tube, as p143's)
            bool lumpy = Lumpy;
            float tanH = Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad);
            draw.Flat("uPuffs", lumpy ? (Texture)puffs : Texture2D.whiteTexture)
                .V("uLump", new Vector4(lumpy ? Tune.TubeLumps : 0f, lumpy ? Tune.TubeBeads : 0f, puffMean, LumpTile))
                .V("uLump2", new Vector4(Tune.TubeBeadTile, Tune.TubeSpread, Mathf.Max(Tune.TubeLumpAge, 0.01f), Mathf.Max(Tune.TubeWiden, 1f)))
                .V("uEdge", new Vector4(Tune.TubeEdge, Tune.TubeEdgeFrom, Mathf.Max(Tune.TubeEdgeTo, Tune.TubeEdgeFrom + 0.01f), Tune.TubeEdgeOld))
                .F("uAround", Mathf.Max(Mathf.Round(Tune.TubeAround), 0f)).F("uPix", 0.5f * (SmokeDots.Drawing != null ? SmokeDots.Drawing.H : h) / tanH).F("uFill", Tune.TubeFill).F("uRim", Mathf.Max(Tune.TubeRim, 0f))
                .V("uRelief", new Vector4(lumpy ? Mathf.Max(Tune.TubeRelief, 0f) : 0f, Mathf.Max(Tune.TubeReliefStep, 0.005f), 0f, 0f))
                .V("uOct", new Vector4(Tune.TubeLumpPxGone, Tune.TubeLumpPxWhole, Tune.TubeReliefPxGone, Tune.TubeReliefPxWhole))
                .V("uOctM", new Vector4(octMean[0], octMean[1], octMean[2], PuffFirst));
            if (SmokeDots.Drawing != null) { SmokeDots.Drawing.Eye(draw, d => d); draw.I("uTile", Tile / 2).I("uShadowTile", ShadowTile / 2); }     // (a line for each two by two pixels: Dots.cs)
            if (offX > 0 || pic.width != w) draw.RunFlat(pic, aux, new Rect(offX, 0f, w, h));
            else draw.RunFlat(pic, aux);
        }

        // ---------------------------------------------------------------- drawn with no window awake
        Kernel composite, glare, glareUp, hisDim;
        readonly RenderTexture[] glareLevels = new RenderTexture[5];

        /// <summary>The trails' picture laid over the game's, where no window is awake to lend its own (SmokeLight.Compose);
        /// (0.14.4) hidden by the clouds laid on before it where it lies behind them.</summary>
        public void Composite(Texture scene, RenderTexture hdr, RenderTexture target, float ev100, bool sceneLinear, float glareStrength, RenderTexture aux, Texture depth, Vector4 depthPar,
                              LaidClouds cloudsA, LaidClouds cloudsB, Vector2 tanHalf)
        {
            if (composite == null)
            {
                composite = SmokeFlight.Kernels.Get("composite"); glare = SmokeFlight.Kernels.Get("glare_mode0"); glareUp = SmokeFlight.Kernels.Get("glare_mode1");
                hisDim = SmokeFlight.Kernels.Get("hisdim");
                mine.Add(composite); mine.Add(glare); mine.Add(glareUp); mine.Add(hisDim);
            }
            SmokeLight.Compose(composite, glare, glareUp, glareLevels, scene, hdr, target, ev100, sceneLinear, glareStrength, aux, depth, depthPar,
                               Tune.SootSpectral > 0f, cloudsA, cloudsB, hisDim, tanHalf);        // (p151b)
        }

        public void Release()
        {
            Clear();
            if (lightTex != null) { lightTex.Release(); UnityEngine.Object.Destroy(lightTex); lightTex = null; }
            foreach (var tex in new[] { segTex, nodeTex, tileTex, listTex, shadowTileTex }) if (tex != null) UnityEngine.Object.Destroy(tex);
            segTex = nodeTex = tileTex = listTex = shadowTileTex = null;
            if (SmokeFlight.Kernels != null) SmokeFlight.Kernels.Give(mine);
            prep = draw = composite = glare = glareUp = hisDim = null;
        }
    }
}
