using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>What the player (or a test) can set. Read once from PluginData/settings.cfg when there is one.</summary>
    public sealed class Settings
    {
        public bool Enabled = true;
        public int Nx = 64, Ny = 64, Nz = 64;               // velocity cells; smoke cells are twice as fine
        public float Cell = 2f;                             // metres per velocity cell
        public float RenderScale = 1f;                      // picture pass size against the screen
        public int Sweeps = 6;                              // lighting relaxation sweeps a frame
        public int LightEvery = 1;                          // relight every so many frames
        public bool Deluge = true;                          // sound-suppression water at the launch pad
        public bool DrawFlame = true;                       // draw the luminous cores (they light the smoke either way)
        public float Ev100 = 14.6f;                         // camera exposure for daylight
        public float ShadowAmb = 0.35f;
        public bool FastSun = true;                         // sun shadows by doubling instead of marching (cheaper; the picture is 4% brighter
                                                            // against the path tracer than with the march, with the same scatter)
        public int Reset;                                   // change this number in the file to clear the smoke and start the windows afresh
        public bool HideStockSmoke = true;                  // the game's own smoke puffs are not drawn while this smoke is
        public bool HideStockExplosions = true;             // the game's explosion sprites are not drawn where a simulated blast is
        public bool SlowOuter = true;                       // outer windows are stepped and lit every other frame
        public float Wind = 0f, WindFrom = 270f;            // a steady breeze, m/s, and the compass direction it comes from (0 = still air)
        // Over-relaxed sweeps for the scattered light: Sweeps times a frame the two colours of a chessboard in turn, each
        // cell taken Sor times as far as its neighbours ask (0 = plain Jacobi sweeps, one pass each). The light's
        // broad part takes sweeps by the square of a cloud's width in cells: with 6 Jacobi sweeps a frame a launch's
        // rising column was 3.2 grey levels darker than its settled light and showed a box where it met the standing
        // window's better-lit top; with 6 sweeps at 1.7 it is 1.3 behind, with 12 0.4, and the film flickers no more
        // (ksp/build/run_s135). Not over 1.7: at 1.9 the light rings over moving smoke, the picture changing five times
        // as much from frame to frame (run_s137), though a kick over held smoke settles fastest there.
        public float Sor = 1.7f;
        public int LightGrids = 0;                          // the scattered light by multigrid over so many coarser grids (Lighting.cs,
                                                            // SmokeLight.Grids: not in use, it says why; 0 = Sweeps sweeps a frame)
        public int GridSweeps = 2;                          // and so many red-black sweeps after each cycle
        public float Glare = 0.12f;                         // camera glare around flames and fireballs (0 = none)
        public float SceneLight = 1f;                       // flames and fireballs light the game's own scene (0 = off)
        public float Detail = 1f;                           // sub-grid detail on the smoke's edges (0 = off): lumps finer than the
                                                            // grid on a cloud's outline, carried with the smoke
        public bool JoinSun = true;                         // a window's sun shadows carry on through its outer window
        public bool Outer = true;                           // outer windows, each of cells twice the size, around the standing window and the follower
        // how many, one inside the next (the follower's hold the trail behind a rocket). The standing window has two since
        // 2026-11-24: a pad cloud is past the first one's 128 m within 20 s, and what lay beyond was held only by the
        // follower's 8 m window, which left the ground with the rocket and took the cloud's rim with it, a cell-high
        // strip at a time (the one-frame pops of ksp/tests/session15.cfg's film, named by its frame notes).
        public int SiteLevels = 2, ChaseLevels = 3;
        public int BlastLevels = 1;                         // and round a blast's own window (its cloud climbs out of that window's top
                                                            // within ten seconds or so, and would end there)
        public bool Terrain = true;                         // the game's ground and buildings are solid to the smoke
        // The smoke's picture is drawn smaller while frames run slow and at its full size again when they run fast
        // (Flight.Draw: the frame-rate guard). The picture pass is where a heavy scene's time goes, by the square of
        // the picture's size, and smoke drawn at two thirds of the screen and laid over it by the scene's depth is
        // hard to tell from smoke drawn at the whole of it; fifteen frames a second is not hard to tell from sixty.
        public bool Adaptive = true;
        public bool OnePass = true;                        // every window in one picture pass (view.comp) instead of one pass each
        public bool Chase = true;                           // a second window follows the vessel when it leaves the first
        public float Linger = 120f;                         // seconds a window with nothing feeding it is kept
        // How many standing windows the follower's coarsest outer window may leave along the rocket's path (0 = none: the
        // trail then ends where that window's floor is, a few hundred metres under the rocket). Each is a whole window
        // (some 210 MB of the graphics card's memory at 64 cells, 100 at 48, 32 at 32 and 15 at 24: session 264).
        public int TrailWindows = 6;
        public bool Step = true, Relight = true, Draw = true;      // switches for measuring what each part costs
        public bool Hold;                                   // and for measuring: the windows kept where and as they are (none made, moved, faded or dropped)
        public string Quality = "high";
        public bool QualitySaid;                            // the engine's own file names a preset (the host's is then not used)
        public float StepRate = 66f;                        // the most steps a second a window takes (0 = one every frame, however short)
        // The most outer and trail windows stepped in one frame (0 = every one whose turn it is); the standing window,
        // the follower and any window with a source in it are stepped every frame besides. Late in a launch a dozen
        // windows are awake, and what a step costs is mostly the asking for its 130 passes, the same for a window of
        // any size: on a laptop that, not the cells, is what there is too much of (ksp/build/run_s66).
        public int StepsAFrame = 3;
        // The test step's time, ms, on the slowest card this level is meant for (SmokeFlight.Measure; the same figures
        // as the host's choice of level, VolumetricExplosions.Lab.SlowestFor). A card that many times faster steps
        // that many times StepsAFrame windows a frame: only a card at the bottom of the level's range has its outer
        // windows taking turns. 0 = not said (as many as StepsAFrame, whatever the card).
        public float SlowestMs = 0f;
        public bool Spare = true;                           // a window's worth of volumes is kept ready for a blast
        public bool Cut = true;                             // the picture pass marches a standing window only in the box its smoke lies in
        // Windows found empty, with nothing feeding them, cost nothing until something does. On inside the owner's mods
        // (since 2026-11-24): a rocket standing on the pad has its windows ready and asleep. Flown both ways
        // (ksp/build/run_s51 msleep against run_s49b mdyna): the launch cloud is the same, and the frame while standing
        // 7.2 ms against 9.5.
        public bool Sleep = true;
        public bool Depth = true;                           // false: the smoke is drawn over everything, whatever the game drew in front (for finding faults)
        public int StepX = 1, LightX = 1, DrawX = 1;        // for measuring only: do that part so many times over. (The game's own work
                                                            // on the processor hides the graphics card's until the card is the slower of
                                                            // the two; the cost of a part is the frame time's rise from 3 times to 5, halved.)

        /// <summary>
        /// A named set of the numbers that decide cost. The windows stay about the same size in metres; what changes is
        /// how finely they are cut, how big the picture pass is and how many windows are stepped a frame. (The light is solved
        /// again every frame at every level: LightEvery 1.)
        ///   high    64 cells of 2 m (smoke cells of 1 m): a desktop graphics card of the middle class or better (since session 614; a fast one before)
        ///   medium  48 cells of 2.5 m, picture at half size: an older desktop graphics card
        ///   low     32 cells of 3.5 m, picture at half size: a laptop's graphics card
        ///   lowest  24 cells of 5 m, one outer window each, picture at four tenths, one outer or trail window stepped a
        ///           frame: a laptop's built-in graphics
        /// Anything named after it in the settings file overrides it. (Every case sets every number another case
        /// sets: a level is laid over the last one, and until 2026-11-25 "low" left its over-relaxed lighting behind.)
        /// The follower has two outer windows at every level but the lowest: every flight flown inside the owner's
        /// mods until 2026-11-25 was flown so (the tests said chaseLevels = 2), where "high" and "medium" said three
        /// here, and three flown for the first time (run_s66) cost a quarter of the frames for a trail seen no sooner.
        /// </summary>
        public bool Preset(string q)
        {
            switch ((q ?? "").Trim().ToLowerInvariant())
            {
                // (Every level steps its smoke and lights it again every frame. Lit on every second or third step, with
                // the sweeps over-relaxed to make up, the lower levels' smoke changed brightness in beats, twice as much
                // on a frame it was lit as on one it was not, and at 30 steps a second the lowest moved on every other
                // frame: "low FPS, jittery, flickery in colour, with shadows". Fewer sweeps a frame instead: they start
                // from the frame before.)
                case "lowest": Nx = Ny = Nz = 24; Cell = 5f; RenderScale = 0.4f; Sweeps = 1; LightEvery = 1; SiteLevels = 1; ChaseLevels = 1; Sor = 1.7f; TrailWindows = 1; StepRate = 66f; StepsAFrame = 1; SlowestMs = 90f; break;
                case "low": Nx = Ny = Nz = 32; Cell = 3.5f; RenderScale = 0.5f; Sweeps = 2; LightEvery = 1; SiteLevels = 2; ChaseLevels = 2; Sor = 1.7f; TrailWindows = 2; StepRate = 66f; StepsAFrame = 2; SlowestMs = 58f; break;
                case "medium": Nx = Ny = Nz = 48; Cell = 2.5f; RenderScale = 0.5f; Sweeps = 3; LightEvery = 1; SiteLevels = 2; ChaseLevels = 2; Sor = 1.7f; TrailWindows = 4; StepRate = 66f; StepsAFrame = 2; SlowestMs = 18f; break;
                case "high": Nx = Ny = Nz = 64; Cell = 2f; RenderScale = 1f; Sweeps = 6; LightEvery = 1; SiteLevels = 2; ChaseLevels = 2; Sor = 1.7f; TrailWindows = 6; StepRate = 66f; StepsAFrame = 3; SlowestMs = 11.5f; break;
                default: return false;
            }
            Quality = q.Trim().ToLowerInvariant();
            return true;
        }

        public static Settings Load(string path)
        {
            var s = new Settings();
            s.Preset(SmokeFlight.HostQuality);
            s.Deluge = SmokeFlight.HostDeluge;
            if (!File.Exists(path)) return s;
            var node = ConfigNode.Load(path);
            Tune.Load(node);
            if (node != null && node.HasNode("SMOKELAB")) { node = node.GetNode("SMOKELAB"); Tune.Load(node); }
            if (node == null) return s;
            string q = node.GetValue("quality");
            if (q != null && !s.Preset(q)) Debug.Log("[SmokeLab] quality = " + q + " is not one of lowest, low, medium, high");
            s.QualitySaid = q != null;
            node.TryGetValue("reset", ref s.Reset);
            node.TryGetValue("depth", ref s.Depth);
            node.TryGetValue("sleep", ref s.Sleep); node.TryGetValue("cut", ref s.Cut); node.TryGetValue("spare", ref s.Spare); node.TryGetValue("stepRate", ref s.StepRate); node.TryGetValue("stepsAFrame", ref s.StepsAFrame);
            node.TryGetValue("draw", ref s.Draw);               // false: everything runs but the smoke is not drawn (to see what else is on screen)
            node.TryGetValue("enabled", ref s.Enabled);
            node.TryGetValue("cellsX", ref s.Nx); node.TryGetValue("cellsY", ref s.Ny); node.TryGetValue("cellsZ", ref s.Nz);
            node.TryGetValue("cell", ref s.Cell); node.TryGetValue("renderScale", ref s.RenderScale);
            node.TryGetValue("sweeps", ref s.Sweeps); node.TryGetValue("lightEvery", ref s.LightEvery);
            node.TryGetValue("deluge", ref s.Deluge); node.TryGetValue("drawFlame", ref s.DrawFlame);
            node.TryGetValue("ev100", ref s.Ev100); node.TryGetValue("shadowAmb", ref s.ShadowAmb);
            node.TryGetValue("trailWindows", ref s.TrailWindows);
            node.TryGetValue("fastSun", ref s.FastSun); node.TryGetValue("chase", ref s.Chase); node.TryGetValue("onePass", ref s.OnePass); node.TryGetValue("outer", ref s.Outer); node.TryGetValue("siteLevels", ref s.SiteLevels); node.TryGetValue("chaseLevels", ref s.ChaseLevels); node.TryGetValue("joinSun", ref s.JoinSun); node.TryGetValue("detail", ref s.Detail); node.TryGetValue("sceneLight", ref s.SceneLight); node.TryGetValue("glare", ref s.Glare); node.TryGetValue("sor", ref s.Sor); node.TryGetValue("lightGrids", ref s.LightGrids); node.TryGetValue("gridSweeps", ref s.GridSweeps); node.TryGetValue("wind", ref s.Wind); node.TryGetValue("windFrom", ref s.WindFrom); node.TryGetValue("slowOuter", ref s.SlowOuter); node.TryGetValue("hideStockExplosions", ref s.HideStockExplosions); node.TryGetValue("terrain", ref s.Terrain); node.TryGetValue("hideStockSmoke", ref s.HideStockSmoke); node.TryGetValue("linger", ref s.Linger);
            return s;
        }
    }

    /// <summary>
    /// The smoke in flight. It keeps windows of simulated air where they are needed: one standing on the ground where
    /// the vessel being flown sits (the launch cloud lives there and stays there), and, once the vessel has climbed out
    /// of that, one that follows it. The follower is on the same grid as the standing window, starts as a copy of what
    /// they share, and writes itself into the standing window every frame while they overlap, so what it leaves behind
    /// is already there, with no seam. Windows are fed from running engines and from parts that blow up, stepped and lit
    /// every frame, and laid over the flight camera's picture back to front.
    ///
    /// Inside Volumetric Explosions (since 2026-11-24) it is made by that mod's Air and stepped by it once a frame
    /// (Tick), and what it simulates is said to it from there (VolumetricExplosions.Lab): the blasts (Burst), the
    /// running nozzles (Said) and the small things that burn, smoke or raise dust (Puffs, it finds nothing out for
    /// itself).
    /// </summary>
    public sealed partial class SmokeFlight : MonoBehaviour
    {
        public static SmokeFlight Instance;
        public static Kernels Kernels;

        /// <summary>
        /// Load the kernels and hand each to the graphics driver now, long before a flight: at the main menu. The first
        /// flight after the game starts runs a tenth to a sixth slower than the next, the picture pass up to twice as
        /// slow for the same work (ksp/build/run_s60 mlA against mlB, run_s61 mlE against mlF: the same flight twice
        /// running), which looks like the driver still making its good version of a program of over a megabyte.
        /// Half a minute's head start, which is what the main menu gives in a test, changed nothing (run_s62, mlG): this
        /// costs 20 ms and gives the driver minutes in real play, and whether it helps there is not known. The card is
        /// then timed by the menu a few steps a frame (LabEarly, CardTiming).
        /// </summary>
        public static void Early()
        {
            SmokeView.NoiseAhead();         // (p141: the picture pass's lump noise, on another thread while the menu is up)
            ClimbTrail.Ahead();             // (session 613: and the lumps of a climbing rocket's trail)
            if (Kernels == null) Kernels = new Kernels(Path.Combine(Dir, "kernels-windows.bundle"));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Kernels.Warm();
            Debug.Log("[SmokeLab] kernels made ready at the main menu in " + sw.ElapsedMilliseconds + " ms");
        }

        /// <summary>
        /// How long this graphics card takes over the test step, in ms (under nought: not measured): what the host's
        /// "auto" level goes by. A card's memory says little (a laptop's built-in graphics reports half the
        /// computer's), its name less; this is the engine's own work, timed. The best figure of every time it has
        /// been measured: a card just handed the programs, or idling at a menu, reads up to three times slow.
        /// </summary>
        public static float CardMs = -1f;
        /// <summary>How the steps of the last timing went, ms: the first four, every sixteenth after, the last (for the log).</summary>
        public static string MeasureNote = "";
        /// <summary>How many times the card has been timed, and the latest figure (for the log, and for deciding whether to time it again).</summary>
        public static int CardTimed;
        public static float CardLastMs = -1f;
        /// <summary>
        /// Whether any timing was carried through to its end. One cut short (the menu left within its first second) has seen the
        /// card at its idle clock only: this one, that takes 4 ms, read 16 and flew at the low level for as long as the game ran.
        /// </summary>
        public static bool CardSettled;

        /// <summary>Time the card once more, all at once (0.6 to 2 s of this thread: for a flight's start only) and keep the best figure.</summary>
        public static void TimeCard(string when)
        {
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                CardTiming t = StartTiming();
                try { while (!t.Run(float.MaxValue)) { } }
                finally { t.Release(); }
                Record(t, when, sw.ElapsedMilliseconds + " ms");
            }
            catch (Exception e) { Debug.Log("[SmokeLab] the graphics card's speed could not be measured " + when + ": " + e.Message); }
        }

        /// <summary>
        /// (N4, 2026-12-06) A timing to be done a few steps a frame (CardTiming.Run with a frame's share): the main menu
        /// timed the card three times over, all at once, and froze for 0.6 to 2 s each time (throws if it cannot start).
        /// </summary>
        public static CardTiming StartTiming()
        {
            if (Kernels == null) Kernels = new Kernels(Path.Combine(Dir, "kernels-windows.bundle"));
            // (the made-up slower card of a test, Tune.SlowCard in the engine's own file, counts here too)
            if (S == null && File.Exists(SettingsPath)) Tune.Load(ConfigNode.Load(SettingsPath));
            return new CardTiming(Kernels, Mathf.Clamp(Mathf.RoundToInt(Tune.SlowCard), 1, 64));
        }

        /// <summary>A finished timing's figure kept (the best of all counts) and written to the log.</summary>
        public static void Record(CardTiming t, string when, string took)
        {
            if (!(t.Best > 0f)) return;
            CardLastMs = t.Best;
            MeasureNote = t.Note;
            CardTimed++;
            if (t.Done) CardSettled = true;
            if (CardMs <= 0f || CardLastMs < CardMs) CardMs = CardLastMs;
            Debug.Log("[SmokeLab] this graphics card (" + SystemInfo.graphicsDeviceName + ") took " + CardLastMs.ToString("F1") + " ms over the test step " + when
                      + " (the best so far " + CardMs.ToString("F1") + "; measured in " + took + "; its steps went " + MeasureNote + ")");
            // (2026-12-18: and what of its memory is this game's, CardMemory)
            if (CardMemory.Read())
                Debug.Log("[SmokeLab] the graphics card's memory: " + SystemInfo.graphicsMemorySize + " MB, the system's budget for this game "
                          + CardMemory.BudgetMB + " MB, the game holds " + CardMemory.UsedMB + " MB");
        }

        /// <summary>
        /// Time the test step: a step of a 32-cell window with every pass drawn 32 times over. That is the cells' work of
        /// four steps of a window at the high level, in a sixteenth of one's memory, so that it can be asked of any card;
        /// and it is enough work that the card's own share is three quarters of the time even on a fast one (asking
        /// for a step's 130 passes takes the processor about a millisecond whatever the card: ksp/build/run_s66).
        /// The first step is not counted (the driver makes each program ready on its first use). After it the steps
        /// are timed one by one, the card made to finish before and after each (Atlas.Sync), and the fastest is the
        /// answer; and they go on for six tenths of a second at the least and until the last five are all within a
        /// tenth of the fastest, two seconds at the most: a card that was idling at a menu, or is in the middle of
        /// loading a scene, takes that long to come to its speed (the fastest of six steps read 32, 3.7 and 12 ms at
        /// one main menu: ksp/build/run_s65b). <paramref name="slow"/> is for measuring only: the card made that many
        /// times slower again, as Tune.SlowCard does in flight.
        /// </summary>
        public static float Measure(Kernels k, int slow = 1)
        {
            var t = new CardTiming(k, slow);
            try { while (!t.Run(float.MaxValue)) { } }
            finally { t.Release(); }
            MeasureNote = t.Note;
            return t.Best;
        }

        /// <summary>
        /// Measure's test step, timed a frame's share at a time (N4, 2026-12-06): Run times steps until the share is
        /// spent, one at the least, and says whether the timing is over, by Measure's rule (six tenths of a second of
        /// timed steps at the least, until the last five are within a tenth of the fastest; two seconds at the most). The
        /// card is made to finish the frame's own work before the first step of each share, so that each step is timed
        /// alone. Kernel.Repeat is the test's only within Run: whatever stops the timing between frames, nothing else
        /// runs repeated. Release when done with it, or when it is given up.
        /// </summary>
        public sealed class CardTiming
        {
            FluidSim sim;
            readonly int repeat;
            double best = double.MaxValue, spent;
            int n, settled;
            bool primed;
            readonly System.Text.StringBuilder note = new System.Text.StringBuilder();
            /// <summary>The timing is over (or it failed: Best is then under nought).</summary>
            public bool Done;
            /// <summary>The fastest step so far, ms; under nought before any.</summary>
            public float Best { get { return best < double.MaxValue ? (float)best : -1f; } }
            public int Steps { get { return n; } }
            public string Note { get { return note.ToString(); } }

            public CardTiming(Kernels k, int slow)
            {
                sim = new FluidSim(k, 32, 32, 32, 3.5f, 2) { Whole = true };      // (its air is empty: since the smoke's passes look only where something is, they would do nothing)
                repeat = 32 * Mathf.Max(1, slow);
            }

            public bool Run(float shareMs)
            {
                if (Done || sim == null) return true;
                var frame = System.Diagnostics.Stopwatch.StartNew();
                var sw = new System.Diagnostics.Stopwatch();
                int was = Kernel.Repeat;
                try
                {
                    Kernel.Repeat = repeat;
                    Atlas.Sync(sim.Vel.Tex);
                    // (the first step is not counted: the driver makes each program ready on its first use)
                    if (!primed) { sim.Step(1f / 30f); Atlas.Sync(sim.Vel.Tex); primed = true; }
                    do
                    {
                        sw.Reset(); sw.Start();
                        sim.Step(1f / 30f);
                        Atlas.Sync(sim.Vel.Tex);
                        double ms = sw.Elapsed.TotalMilliseconds;
                        spent += ms;
                        best = Math.Min(best, ms);
                        settled = ms <= 1.1 * best ? settled + 1 : 0;
                        if (n < 4 || n % 16 == 0) note.Append(ms.ToString("F1")).Append(' ');
                        n++;
                        if (spent > 2000.0 || spent > 600.0 && settled >= 5 && n >= 6)
                        {
                            note.Append("... ").Append(ms.ToString("F1")).Append(" (").Append(n).Append(" steps, ").Append(spent.ToString("F0")).Append(" ms of them)");
                            Done = true;
                        }
                    }
                    while (!Done && frame.Elapsed.TotalMilliseconds < shareMs);
                }
                catch { Done = true; best = double.MaxValue; throw; }
                finally { Kernel.Repeat = was; }
                return Done;
            }

            public void Release()
            {
                if (sim != null) sim.Release();
                sim = null;
            }
        }
        public static Settings S;
        public readonly List<Window> Windows = new List<Window>();
        public Window Site, Chase;                          // the standing window the vessel is (or was last) in; the follower
        /// <summary>(session 613) The window a blast has that took the standing one's place (InNest): the craft's smoke is laid there while its engines are in it.</summary>
        Window stood;
        Window Standing { get { if (stood != null && (Site != null || stood.Retire >= 0f || !Windows.Contains(stood))) stood = null; return Site ?? stood; } }
        readonly Dictionary<Window, Window> outer = new Dictionary<Window, Window>();      // a window's outer window (cells twice the size)
        public readonly List<Jet> Jets = new List<Jet>();
        public readonly List<Blast> Blasts = new List<Blast>();
        public readonly List<Thump> Thumps = new List<Thump>();
        public readonly List<Spout> Spouts = new List<Spout>();          // (p169e) blasts in the sea or at its surface whose water is this engine's
        public readonly List<SeaFoam> Foams = new List<SeaFoam>();       // (p235) the white water they left on the sea, kept after their parcels
        public readonly List<NukeBurst> Nukes = new List<NukeBurst>();        // (p154) nuclear explosions whose clouds are this engine's
        /// <summary>(p143) BD Armory's missiles' and rockets' trails out of the windows: chains of tubes, laid and drawn here (Tubes.cs).</summary>
        public readonly Tubes Tubes = new Tubes();
        /// <summary>(session 612) The blasts with no air round them (Airless.cs).</summary>
        public readonly Airless Airless = new Airless();
        /// <summary>(session 616) What is heard of them, as their gas sweeps past the camera (GasSound.cs).</summary>
        public readonly GasSound Gas = new GasSound();
        /// <summary>(session 613) The flown craft's trail as one body (ClimbTrail.cs).</summary>
        public readonly ClimbTrail Climb = new ClimbTrail();
        /// <summary>(session 613) The picture drawn by dots, one line of sight for each two by two pixels a frame (Tune.PicDots).</summary>
        public SmokeDots Dots = new SmokeDots();
        public float StepMs, LightMs, DrawMs;               // CPU-side time of each part, smoothed (the GPU's share shows in the frame time)
        public float SourcesMs, JetMs;                      // the windows' sources set (SetSources), and the made jets' weight sums in it (p93)
        readonly System.Diagnostics.Stopwatch srcWatch = new System.Diagnostics.Stopwatch();
        long jetTicksMark;
        public int Frames;
        // (p196b, 2026-12-08) The frames counted from when the game's clock was last held to the frames (Time.captureFramerate:
        // a film, or a test flight's pinned step), and the count the looks at the smoke's box (Lighting.AskDensest) and the
        // outer windows' turns go by while it is held: Frames itself counts from the scene's start, and a test pins the
        // clock only once its craft has settled, after a number of frames the loading had, so a burst's looks fell on
        // other frames of its life in every flight.
        int pinFrames, pinnedAt;
        int Beat { get { return Time.captureFramerate > 0 ? pinFrames : Frames; } }

        SmokeCamera hook;
        bool broken;
        float landed;
        readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        readonly List<Window> order = new List<Window>();
        readonly List<int> parts = new List<int>();
        readonly List<KeyValuePair<Window, Window>> links = new List<KeyValuePair<Window, Window>>();
        SmokeView viewPass;
        SceneLights lights;
        static DateTime settingsStamp;                      // the settings file's date when it was last read
        static Settings own;                                // the settings read here, and the host's preset they were read for
        static string ownFor;
        // (the engine's own figures, for tuning: a file nobody needs to have. The mod's settings.cfg is the player's.)
        static string SettingsPath { get { return Path.Combine(Dir, "smoke.cfg"); } }
        FXMonger monger;
        static readonly System.Reflection.FieldInfo stockBlasts =
            typeof(FXMonger).GetField("explosionObjects", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        public static string Dir { get { return Path.Combine(VolumetricExplosions.Settings.Folder, "PluginData"); } }   // (wherever the mod was put, since 0.14.2: Settings.Folder)
        /// <summary>Stopped after an error (logged): whoever feeds it goes back to doing without it.</summary>
        public bool Broken { get { return broken; } }
        /// <summary>The nozzles said for this frame (emptied by Tick). One with no flow says only that its craft may light an engine: the windows are placed for it ahead.</summary>
        public readonly List<Jet> Said = new List<Jet>();
        /// <summary>The small sources said for this frame (emptied by Tick): each is laid into whatever windows hold it, and begins none.</summary>
        public readonly List<Puff> Puffs = new List<Puff>();
        /// <summary>The preset the host wants (lowest, low, medium, high), used when the engine's own file names none.</summary>
        public static string HostQuality = "high";
        public static bool HostDeluge = true;
        /// <summary>How much water a launch pad pours, against Tune.PadWater (the host's "how much steam").</summary>
        public static float HostSteam = 1f;
        /// <summary>How long a window nothing feeds is kept, against Settings.Linger (the host's "how long it hangs").</summary>
        public static float HostHangs = 1f;
        /// <summary>False while the host has the simulated air switched off: nothing is stepped (the host does not ask) and nothing drawn.</summary>
        public static bool HostOn = true;
        /// <summary>When the host last drew an engine's flame itself (the game's clock): for a second after, no flame cores are
        /// drawn here and no engine's light is thrown on the scene from here (the cores light the smoke all the same).</summary>
        public static float HostFlamesAt = -100f;
        static bool HostFlames { get { return Time.time - HostFlamesAt < 1f; } }
        // (session 613) where those flames begin, on what they ride, and how long each is, as last said: a trail's smoke shows where its flame ends
        // ((0.14.4) which way each goes, how wide its nozzle is and its light, cd by colour, for the trails near it: Tubes.Fired)
        struct Fire { public Transform On; public Vector3 At, Way, Going, Cd; public float Long, Wide; }
        static readonly List<Fire> hostFires = new List<Fire>();
        static int firesSaid;
        internal static void HostFire(Transform on, Vector3d at, float flameLong, Vector3 way = default(Vector3), float wide = 0f, Vector3 cd = default(Vector3), Vector3 going = default(Vector3))
        {
            if (Time.frameCount != firesSaid) { hostFires.Clear(); firesSaid = Time.frameCount; }
            if (on != null && flameLong > 0f && hostFires.Count < 64) hostFires.Add(new Fire { On = on, At = on.InverseTransformPoint((Vector3)at), Long = flameLong, Way = on.InverseTransformDirection(way), Going = on.InverseTransformDirection(going), Wide = wide, Cd = cd });
        }
        /// <summary>((0.14.4)) The engines' flames that light smoke now, from the camera: those another part of the mods draws, or, if it draws none, the jets' own; open: how much brighter than by day they are shown.</summary>
        internal static void FlamesNow(Vector3d cam, float open, List<Tubes.Lamp> to)
        {
            if (HostFlames)
            {
                foreach (var f in hostFires)
                    if (f.On != null && f.Cd != Vector3.zero) to.Add(new Tubes.Lamp { At = f.On.TransformPoint(f.At) + f.On.TransformDirection(f.Going) * VolumetricExplosions.Riders.Since - (Vector3)cam, Way = f.On.TransformDirection(f.Way), Long = f.Long, R = f.Wide + 0.045f * f.Long, Cd = f.Cd * open });
                return;
            }
            foreach (var j in SceneLights.Flames) to.Add(new Tubes.Lamp { At = (Vector3)(j.At - cam), Way = (Vector3)j.Up, Long = j.R, R = j.Ways.x + 0.045f * j.R, Cd = j.Cd * open });
        }
        /// <summary>How long the flame is that another part of the mods draws within so many metres of a place, m; 0: none said there.</summary>
        internal static float FlameAt(Vector3d at, float within)
        {
            float most = 0f;
            if (HostFlames) foreach (var f in hostFires) if (f.On != null && f.Long > most && (f.On.TransformPoint(f.At) - (Vector3)at).sqrMagnitude < within * within) most = f.Long;
            return most;
        }
        /// <summary>(0.14.4) Whether the air draws engines' flames at all: this test setting and the player's (Settings.AirFlames).</summary>
        bool AirFlames { get { return S.DrawFlame && VolumetricExplosions.Settings.AirFlames; } }
        /// <summary>The wind ten metres up where things are happening, the game's axes, m/s, if the host says one.</summary>
        public static Vector3 HostWind;
        public static bool HostWindSet;
        /// <summary>How damp the air is at the ground where things are happening, 0 to 1, if the host says (under nought: it does not, and each window keeps its own 0.65).</summary>
        public static float HostHumidity = -1f;
        /// <summary>The colour of dust off the ground where things are happening (the host knows the ground): every window's dust is drawn so.</summary>
        public static Vector3 HostDustTint = new Vector3(0.97f, 0.92f, 0.84f);
        /// <summary>((0.14.4)) How loose the ground is where things are happening (the host knows the ground): g of fine dust a blast's wind lifts off a square
        /// metre of it (x), and a jet for each kilogram of its gas (y); 0, 0: as any soil's (Tune.BlastDust, Tune.GroundDust).</summary>
        public static Vector2 HostLoose = Vector2.zero;
        /// <summary>((0.14.4), Tune.LooseGround) How much of the light on it the bare ground there sends back up, by colour (nought: as the windows have it).</summary>
        public static Vector3 HostGround = Vector3.zero;
        static readonly List<Jet> noJets = new List<Jet>();

        void Awake()
        {
            Instance = this;
            try
            {
                var stamp = File.Exists(SettingsPath) ? File.GetLastWriteTimeUtc(SettingsPath) : DateTime.MinValue;
                // (also when it changed between flights, or the host wants another preset than the one these were read for; not
                // when someone else has put settings of their own there, as a test does)
                if (S == null || stamp != settingsStamp || S == own && ownFor != HostQuality && !S.QualitySaid) { S = own = Settings.Load(SettingsPath); ownFor = HostQuality; }
                settingsStamp = stamp;
                SmokeView.NoiseAhead();     // (p141: begun at the main menu; here only if it was not)
                ClimbTrail.Ahead();
                if (Kernels == null) Kernels = new Kernels(Path.Combine(Dir, "kernels-windows.bundle"));
                var sw = System.Diagnostics.Stopwatch.StartNew();
                CardLost.Doing("the programs made ready");
                Kernels.Warm();
                if (sw.ElapsedMilliseconds > 5) Debug.Log("[SmokeLab] kernels made ready in " + sw.ElapsedMilliseconds + " ms");
            }
            catch (Exception e) { broken = true; Debug.LogError("[SmokeLab] cannot start: " + e); }
            // (p143: the missile trails' light table, 22 MB on the card, read as the flight loads where BD Armory is here: not at
            // the first missile, where its tenth of a second would be a hitch)
            // (p218: or where the flown craft's trail is laid as a tube, Tune.ClimbTubes)
            try { if (!broken && S != null && S.OnePass && (Tune.ClimbTubes > 0.5f || Tune.ArmoryTubes > 0.5f && VolumetricArmory.Bda.Look())) Tubes.Load(); }
            catch (Exception e) { Debug.LogError("[SmokeLab] the missile trails' light table: " + e); }
        }

        void OnDestroy()
        {
            for (int i = Spouts.Count - 1; i >= 0; i--) DropSpout(i);          // (p173: their parcels of drops)
            foreach (var f in Foams) f.Release();                                 // (p235: and their foam)
            Foams.Clear();
            foreach (var w in Windows) w.Release();
            foreach (var b in Blasts) DropShards(b);
            Windows.Clear(); keepers.Clear(); Site = Chase = null;
            Sources.Clear();
            if (viewPass != null) viewPass.Release();
            if (lastSmoke != null) { lastSmoke.Release(); Destroy(lastSmoke); lastSmoke = null; }
            if (lastCost != null) { lastCost.Release(); Destroy(lastCost); lastCost = null; }
            if (underlay != null && Kernels != null) { Kernels.Give(new List<Kernel> { underlay }); underlay = null; }
            FreeProbes();
            Atlas.FreeSpare();
            if (lights != null) lights.Release();
            Tubes.Release();
            Climb.Release();
            Dots.Release();
            Airless.Release(); Gas.Release();
            if (hook != null) Destroy(hook);
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// So many kilograms of propellant go up here (the game's axes), in a wreck going over the ground at this
        /// velocity. False where it is not simulated: no air to speak of (in a vacuum the gas of an explosion flies apart
        /// in a fraction of a second and nothing hangs, rises or rolls), or, with onlyWithRoom, no window there already
        /// with room for it and no blast waiting that it would join (a small blast gets no window of its own). (p96) With
        /// what the parts that died in it looked like (the host's, as it likes), of which its burning fragments are pieces.
        /// </summary>
        public bool Burst(CelestialBody body, Vector3d w, float kg, bool solid, Vector3d drift, bool onlyWithRoom, float sooty = 1f, float bang = 0f, float dirt = 0f,
                          List<object> shells = null, float pale = 0f)
        {
            try
            {
                if (broken || body == null || !(kg > 0f)) return false;
                if (!body.atmosphere || body.GetPressure(body.GetAltitude(w)) < 1.0) return false;
                foreach (var b in Blasts)                           // a rocket breaking up is many parts at once: one fireball
                    if (b.Body == body && b.Owner == null && (b.World - w).magnitude < 12.0)
                    {
                        b.Sooty = (b.Sooty * b.Mass + sooty * kg) / (b.Mass + kg);
                        b.Bang = (b.Bang * b.Mass + bang * kg) / (b.Mass + kg);
                        b.Pale = (b.Pale * b.Mass + pale * kg) / (b.Mass + kg);         // (p201b: a battery's white haze, by its share)
                        b.Mass += kg; b.Solid = b.Solid && solid; b.Dirt += dirt;
                        b.In((float)(body.GetPressure(body.GetAltitude(w)) * 1000.0), body.atmosphereContainsOxygen);
                        b.AddShells(shells);
                        return true;
                    }
                if (onlyWithRoom)
                {
                    // (a small one beside a fire still burning is part of that fire: a rocket's many small parts each go with a
                    // bang of their own, and are not each to be a fireball with fragments of its own)
                    foreach (var b in Blasts)
                        if (b.Body == body && b.Owner != null && b.Age < b.BurstTime + b.BurnTime && (b.World - w).magnitude < Mathf.Max(12f, 0.75f * b.FireballDiameter))
                        {
                            b.Mass += kg;
                            b.AddShells(shells);
                            return true;
                        }
                    var like = new Blast { Mass = kg, Bang = bang };
                    like.In((float)(body.GetPressure(body.GetAltitude(w)) * 1000.0), body.atmosphereContainsOxygen);
                    float d = like.FireballDiameter;
                    bool room = false;
                    foreach (var x in Windows)
                        if (x.Feeds && !x.Going && x.Body == body && x.Distance(w) <= 0f && x.Size.y >= 2.2f * d && x.Size.x >= 2.2f * d && x.Size.z >= 2.2f * d) { room = true; break; }
                    if (!room) return false;
                }
                Blasts.Add(new Blast { Body = body, Lat = body.GetLatitude(w, false), Lon = body.GetLongitude(w, false), Alt = body.GetAltitude(w), Mass = kg, Solid = solid, Drift = drift, Sooty = sooty,
                                       Bang = bang, Dirt = dirt, Pale = Mathf.Clamp01(pale) });
                Blasts[Blasts.Count - 1].AddShells(shells);
                Blasts[Blasts.Count - 1].In((float)(body.GetPressure(body.GetAltitude(w)) * 1000.0), body.atmosphereContainsOxygen);
                return true;
            }
            catch (Exception e) { Debug.LogError("[SmokeLab] " + e); return false; }
        }

        /// <summary>
        /// A hard blow on the ground here with nothing burning, throwing things so far: so many kilograms of dust thrown
        /// up, driven out at this speed. Laid in a window that stands on the ground there with cells fine enough to hold
        /// it, or in a small window made for it; false where there is neither (nor air).
        /// </summary>
        public bool Thud(CelestialBody body, Vector3d w, float reach, float kg, float speed, bool ownWindow = true, float lasts = Thump.Time, float air = 0f, float foot = 0f, float tall = 0f)
        {
            try
            {
                if (broken || body == null || !(kg > 0f)) return false;
                if (!body.atmosphere || body.GetPressure(body.GetAltitude(w)) < 1.0) return false;
                foreach (var t in Thumps)                           // a craft coming apart on the ground is many blows at once: one cloud
                    if (t.Body == body && t.Age < 0.1f && (t.World - w).magnitude < Mathf.Max(0.6f * t.Reach, 6f))
                    {
                        t.Dust += kg; t.Reach = Mathf.Max(t.Reach, reach); t.Speed = Mathf.Max(t.Speed, speed); t.Lasts = Mathf.Max(t.Lasts, lasts); t.Air += air; t.Foot = Mathf.Max(t.Foot, foot); t.Tall = Mathf.Max(t.Tall, tall);
                        return true;
                    }
                // (eight bursts at once at the most: with all of them going, the nearest takes this one's dust. Refused, the
                // seventy parts of a rocket falling flat left sixty-two of their blows to the particles: run_s51, mempty.)
                if (Thumps.Count >= 8)
                {
                    Thump near = null; double best = 80.0;
                    foreach (var t in Thumps)
                    {
                        if (t.Body != body || t.Age >= t.Lasts) continue;
                        double d = (t.World - w).magnitude;
                        if (d < best) { best = d; near = t; }
                    }
                    if (near != null) { near.Dust += kg; near.Air += air; near.Reach = Mathf.Max(near.Reach, reach); return true; }
                    Thumps.RemoveAt(0);
                }
                // (the finest window there that takes sources, however coarse: a window of its own inside one would be drawn in
                // its place, with none of its smoke and none of its fire: ksp/build/run_s49b, mpad)
                Window at = null;
                foreach (var x in Windows)
                    if (x.Feeds && x.Body == body && x.Sim.Ground && Stands(x, w) && (at == null || x.Sim.H < at.Sim.H)) at = x;
                // ((p212b, Tune.ThumpNear) one whose cloud reaches into such a window, its middle outside it by less than its
                // reach, is that window's, its middle moved in by as much: session 433's thump, 2 m outside the standing 2 m
                // window, got a small nest whose coarsest window, faces of still air, ran through the blast beside it)
                if (at == null && Tune.ThumpNear > 0.5f)
                {
                    foreach (var x in Windows)
                        if (x.Feeds && x.Body == body && x.Sim.Ground && StandsNear(x, w, reach) && (at == null || x.Sim.H < at.Sim.H)) at = x;
                    if (at != null) w = MovedInto(at, w);
                }
                if (at == null && ownWindow) at = reach <= 12f ? SmallAt(body, w) : BigAt(body, w, reach);
                if (at == null) return false;
                Thumps.Add(new Thump { Body = body, Lat = body.GetLatitude(w, false), Lon = body.GetLongitude(w, false), Alt = body.GetAltitude(w), Reach = reach, Dust = kg, Speed = speed, Lasts = Mathf.Clamp(lasts, Thump.Time, 20f), Air = air, Foot = foot, Tall = tall, Owner = at });
                return true;
            }
            catch (Exception e) { Debug.LogError("[SmokeLab] " + e); return false; }
        }

        /// <summary>
        /// (p169e, Tune.SeaAir) The ground a window stands on at sea: the sea's surface, where what a ray down met first is under it
        /// (the sea bed: the game's rays go through the water). A blast's window at sea stood on the sea bed, 561 m down 5 km east
        /// of the runway: a blast at the surface had a window in the air over it, smoke and all able to go under the sea, and a
        /// small window or a blow's dust none at all (too far over its ground).
        /// </summary>
        static Vector3d OnSea(CelestialBody body, Vector3d ground, double lat, double lon)
        {
            if (Tune.SeaAir > 0.5f && body != null && body.ocean && body.GetAltitude(ground) < 0.0) return body.GetWorldSurfacePosition(lat, lon, 0.0);
            return ground;
        }

        /// <summary>
        /// (p169e, Tune.SeaAir) A blast in the sea or at its surface (Lab.Sea): the water it throws up, the explosive's gas that comes up
        /// with it and the surge of its water falling back, laid by the window over it (Window.LaySpout) from the sea's surface over
        /// the blast. Taken where a window that takes sources stands over the sea there, or one is coming for the blast's fire
        /// (<paramref name="coming"/>: it waits for that, and for the burst to be over, as a blast's vapour does), or one can be made
        /// for it: a small window for a splash 12 m round whose column is low enough for one, else one as tall as its column wants
        /// (BigAt, cells of up to 8 m). False where there is none, or too little air: the particles then draw all of it as before.
        /// </summary>
        internal bool Spout(Spout s, bool coming)
        {
            try
            {
                if (broken || S == null || !S.Enabled || s == null || s.Body == null) return false;
                Vector3d w = s.World;
                if (!s.Body.atmosphere || s.Body.GetPressure(s.Body.GetAltitude(w)) < 1.0) return false;
                float tall = s.High != null && s.High.Length > 0 ? s.High[0] : s.Reach;
                // ((session 624), Tune.SeaStrike) a piece that only strikes the water: lost in a far greater splash there, and where no window stands none made for a little one
                if (s.Bare)
                    foreach (var o in Spouts) if (!o.Land && o.Body == s.Body && o.Tnt > 8f * s.Tnt && o.Age < o.Lasts && (o.World - w).magnitude < o.Reach) return true;
                Window at = Home(s.Body, w);
                if (at == null && !coming && s.Bare && s.Tnt < Tune.SeaStrikeLeast) return true;
                // (BigAt's cells are 2.6 x 2 x its reach over the cells it has up: a reach of 0.163 times the column's height makes
                // the window 0.85 of that high, its outer window carrying on what climbs out of its top and runs out past its sides)
                if (at == null && !coming)
                    at = s.Bare || s.Reach <= 12f && tall <= 0.2f * S.Ny * S.Cell ? SmallAt(s.Body, w)
                       : BigAt(s.Body, w, Mathf.Max(Mathf.Clamp(Tune.SeaWindowTall, 0.1f, 0.3f) * tall, 0.5f * s.Reach));
                if (at == null && !coming) return false;
                if (Joined(s)) return true;
                if (Spouts.Count >= 8)
                {
                    foreach (var o in Spouts) if (o.Tnt < s.Tnt) { DropLeast(); break; }
                    if (Spouts.Count >= 8) return true;                     // (less than any of the eight there: not thrown)
                }
                Spouts.Add(s);
                return true;
            }
            catch (Exception e) { Debug.LogError("[SmokeLab] " + e); return false; }
        }

        /// <summary>
        /// (p225, Tune.EarthParts) An explosive that goes off on the ground, as its window is found: its crater's earth thrown as
        /// parcels of clods that fly (SprayParts in its earth's way), in its window's frame, from the ground under it, from its
        /// first frame on; p136's jets of earth then not laid for it (Window.SetSources), the parcels carrying their share of its
        /// dust (Window.JetShare: Flight.DustRings lays the rest). None but an explosive (Bang over a half) that says it digs
        /// (Dirt), inside a window that stands on the ground, no higher over it than 1.2 times the cube root of its kilograms of
        /// TNT (within a cell of it taken as on it); none on an airless body (no window).
        /// </summary>
        void ThrowEarth(Blast b)
        {
            if (b == null || b.Earthed) return;
            b.Earthed = true;
            try
            {
                if (Tune.EarthParts < 0.5f || b.Bang <= 0.5f || b.Dirt <= 0f || b.Body == null) return;
                var w = b.Owner;
                if (w == null || w.Sim == null || !w.Sim.Ground) return;
                Vector3 c = w.ToWin(b.World), size = w.Size;
                if (c.x < 0f || c.z < 0f || c.x > size.x || c.z > size.z) return;
                float W = Mathf.Max(b.Mass * b.Bang, 0.001f), W3 = Mathf.Pow(W, 1f / 3f);
                float floor = w.GroundAt(c.x, c.z), over = Mathf.Max(c.y - floor - w.Sim.H, 0f);
                if (over >= 1.2f * W3) return;
                Vector3d g = w.WinToWorld(new Vector3(c.x, floor, c.z));
                var s = new Spout
                {
                    Body = b.Body, Lat = b.Body.GetLatitude(g), Lon = b.Body.GetLongitude(g), Alt = b.Body.GetAltitude(g),
                    Land = true, Tnt = W, Over = over, Reach = Mathf.Max(Tune.EarthPartsCrater, 0.01f) * W3,
                    // (the powder: EarthPartsPowder of the host's dust that p136's jets carried, Window.JetShare's share, which
                    // the rings leave to them; worked out here: JetShare keeps the first it gives, and this blast's comes after)
                    Dust = Mathf.Clamp01(Tune.EarthPartsPowder) * Mathf.Clamp01(Tune.EarthJetShare) * Mathf.Clamp01(1f - over / (1.2f * W3)) * b.Dirt,
                    Ways = new Vector3[0], Long = new float[] { 0f }, High = new float[] { 0f }, Grey = new float[] { 0f }, Speed = new float[] { 0f },
                    Age = 0f, Owner = w
                };
                s.Parts = SprayParts.Make(s, w);
                if (s.Parts == null) return;
                b.EarthThrown = true;
                if (Spouts.Count >= 8) DropLeast();
                Spouts.Add(s);
                Debug.Log("[SmokeLab] an explosive's earth, in the " + w.Sim.H.ToString("0.#") + " m window #" + w.Serial + ": " + s.Parts.Said);
            }
            catch (Exception e) { Debug.LogError("[SmokeLab] " + e); }
        }

        /// <summary>
        /// (session 615, Tune.SeaJoin) More of a wreck gone up beside a splash not yet thrown: one splash of both, their TNT added, its place and depth their middle by it, its reach as
        /// their waters' together. A rocket that went into the sea made eleven in a quarter of a second, each with 32,768 parcels of its own in the same water; and eight were
        /// kept, so that the first and largest vanished as the last came.
        /// </summary>
        bool Joined(Spout s)
        {
            if (!(Tune.SeaJoin > 0f) || s.Land) return false;
            foreach (var o in Spouts)
            {
                if (o.Land || o.Age >= 0f || !(o.Hold > 0f) || o.Body != s.Body || (o.World - s.World).magnitude > Mathf.Max(o.Reach, s.Reach)) continue;
                float all = Mathf.Max(o.Tnt + s.Tnt, 1e-4f), k = s.Tnt / all;
                if (s.Tnt > o.Tnt) { o.Ways = s.Ways; o.Long = s.Long; o.High = s.High; o.Grey = s.Grey; o.Speed = s.Speed; }
                o.Lat += (s.Lat - o.Lat) * k; o.Lon += (s.Lon - o.Lon) * k; o.Alt += (s.Alt - o.Alt) * k;
                o.Depth = Mathf.Lerp(o.Depth, s.Depth, k); o.Shock = Mathf.Lerp(o.Shock, s.Shock, k);
                o.Reach = Mathf.Pow(o.Reach * o.Reach * o.Reach + s.Reach * s.Reach * s.Reach, 1f / 3f);
                o.Top = Mathf.Max(o.Top, s.Top); o.Under |= s.Under; o.Water += s.Water; o.Soot += s.Soot; o.Tnt = all;
                return true;
            }
            return false;
        }

        /// <summary>The least of the splashes and craters let go for a new one (the oldest until session 615, which was a crash's own largest).</summary>
        void DropLeast()
        {
            int least = 0;
            for (int i = 1; i < Spouts.Count; i++) if (Spouts[i].Tnt < Spouts[least].Tnt) least = i;
            DropSpout(least);
        }

        /// <summary>(p173) A blast at sea let go: its parcels of drops too (SprayParts.cs), with the windows' drops they laid.</summary>
        void DropSpout(int i)
        {
            var s = Spouts[i];
            if (s.Parts != null) { s.Parts.Release(); s.Parts = null; }
            Spouts.RemoveAt(i);
        }

        /// <summary>
        /// (p169e, since session 298, Tune.SeaFoamLit) The white foam the newest blast at sea leaves on the water, drawn on the sea's
        /// face by the march (view.comp uFoam*): Tune.SeaFoamWide of its reach out (three tenths narrower at first, as wide by half
        /// a second), white at once (in a tenth of a second), as white as Tune.SeaFoamWhite and some Tune.SeaFoamAging s later
        /// Tune.SeaFoamAged, its gaps between patches filling Tune.SeaFoamGaps of the sea at first and Tune.SeaFoamGapsAged once
        /// aged, gone over the last four tenths of the time its spray rains (Spout.Rains: its sources' time and a minute).
        /// </summary>
        void SeaFoamOn(SmokeView v)
        {
            v.FoamOn = false;
            if (Tune.SeaFoamLit < 0.5f || Tune.SeaAir < 0.5f) return;
            if (Tune.SeaFoamField > 0.5f && FoamField() != null) return;      // (p235: its field drawn instead, DrawEarthDots)
            Spout s = null;
            foreach (var x in Spouts) if (!x.Land && x.Age >= 0f && x.Body == FlightGlobals.currentMainBody && x.Rains) s = x;
            if (s == null) return;
            float t = s.Age, end = s.Lasts + 60f, aged = Mathf.Exp(-t / Mathf.Max(Tune.SeaFoamAging, 0.1f));
            Vector3d e, up, n;
            s.Axes(out e, out up, out n);
            v.FoamOn = true;
            v.FoamWorld = s.World;
            v.FoamUp = (Vector3)up;
            v.FoamWide = Mathf.Max(Tune.SeaFoamWide, 0f) * s.Reach * Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(t / 0.5f));
            v.FoamCover = Mathf.SmoothStep(0f, 1f, t / 0.1f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.6f * end) / (0.4f * end)));
            v.FoamWhite = Mathf.Lerp(Tune.SeaFoamAged, Tune.SeaFoamWhite, aged);
            v.FoamGaps = Mathf.Lerp(Tune.SeaFoamGapsAged, Tune.SeaFoamGaps, aged);
            v.FoamPatch = Mathf.Max(Tune.SeaFoamPatch, 1f);
            v.FoamSeed = (float)(Math.Abs(s.Lat * 7919.0 + s.Lon * 104729.0) % 61.0);
        }

        /// <summary>
        /// (p169e, since session 301, Tune.SeaFoamGround) What that foam sends up into the smoke: the white disc lights a column's
        /// foot from below as the dark sea round it does not (in the Navy's film of USS Jackson's shock trial the column's foot is
        /// white where ours, lit from below by the sea alone, was black). Each window standing on the sea takes for its ground
        /// the foam's white over the share of its floor the disc covers (Window.FoamShare, PrepareLight); the light model puts
        /// the column's own shadow on its ground, so under the column the foam sends up only what the sky gives it.
        /// </summary>
        void SeaFoamGround()
        {
            // (p235, Tune.SeaFoamField) the field's: the sea it whitens as read back of it, as a disc of the old edge that covers as
            // much, round the middle of its cover, as white as its foam on the mean
            var fld = Tune.SeaFoamField > 0.5f ? FoamField() : null;
            if (fld != null)
            {
                Vector3d fm = fld.MiddleWorld();
                float r = fld.Radius;
                foreach (var w in Windows)
                {
                    w.FoamShare = 0f;
                    if (!w.AtSea || !(Tune.SeaFoamGround > 0f) || !(r > 0f)) continue;
                    w.FoamWhite = fld.White;
                    w.FoamShare = Mathf.Clamp01(Tune.SeaFoamGround) * w.FloorUnder(fm, r);
                }
                return;
            }
            Spout s = null;
            if (Tune.SeaFoamGround > 0f && Tune.SeaFoamLit > 0.5f && Tune.SeaAir > 0.5f)
                foreach (var x in Spouts) if (!x.Land && x.Age >= 0f && x.Body == FlightGlobals.currentMainBody && x.Rains) s = x;
            foreach (var w in Windows)
            {
                w.FoamShare = 0f;
                if (s == null || !w.AtSea) continue;
                float t = s.Age, end = s.Lasts + 60f, aged = Mathf.Exp(-t / Mathf.Max(Tune.SeaFoamAging, 0.1f));
                float wide = Mathf.Max(Tune.SeaFoamWide, 0f) * s.Reach * Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(t / 0.5f));
                float cover = Mathf.SmoothStep(0f, 1f, t / 0.1f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.6f * end) / (0.4f * end)));
                float gaps = Mathf.Lerp(Tune.SeaFoamGapsAged, Tune.SeaFoamGaps, aged);
                w.FoamWhite = Mathf.Lerp(Tune.SeaFoamAged, Tune.SeaFoamWhite, aged);
                w.FoamShare = Mathf.Clamp01(Tune.SeaFoamGround) * cover * Mathf.Lerp(gaps, 1f, 0.5f) * w.FloorUnder(s.World, wide);
            }
        }

        /// <summary>(p235) The newest foam field on this world that has been stepped, or null.</summary>
        SeaFoam FoamField()
        {
            // (the largest: the newest until session 624, which a piece falling after a crash would be)
            SeaFoam most = null;
            for (int i = Foams.Count - 1; i >= 0; i--)
                if (Foams[i] != null && !Foams[i].Done && Foams[i].T > 0f && Foams[i].Body == FlightGlobals.currentMainBody && (most == null || Foams[i].Side > most.Side)) most = Foams[i];
            return most;
        }

        /// <summary>(session 624) The smallest of the foams let go for a new one (the oldest until then, which was a crash's own once its pieces had foams too).</summary>
        void DropFoam()
        {
            int least = 0;
            for (int i = 1; i < Foams.Count; i++) if (Foams[i].Side < Foams[least].Side) least = i;
            foreach (var s in Spouts) if (s.Parts != null && s.Parts.Foam == Foams[least]) s.Parts.Foam = null;
            Foams[least].Release(); Foams.RemoveAt(least);
        }

        /// <summary>(p235) The window a foam field is lit as: the finest standing over it, else any of its world's that is lit.</summary>
        Window FoamLight(SeaFoam f)
        {
            var w = Home(f.Body, f.World);
            if (w != null && w.Light != null) return w;
            foreach (var x in Windows) if (x != null && x.Body == f.Body && x.Light != null && x.Retire < 0f) return x;
            return null;
        }

        /// <summary>(p235) The wind over a foam field, m/s east and north: its light window's air outside the windows' smoke.</summary>
        Vector2 FoamWind(SeaFoam f)
        {
            var w = FoamLight(f);
            if (w == null || w.Sim == null) return Vector2.zero;
            Vector3d e, up, n;
            f.Axes(out e, out up, out n);
            Vector3 a = w.Sim.WindAmb, eF = w.DirToWin((Vector3)e).normalized, nF = w.DirToWin((Vector3)n).normalized;
            return new Vector2(Vector3.Dot(a, eF), Vector3.Dot(a, nF));
        }

        /// <summary>
        /// (p169e) The window a blast at sea is laid by: the finest that takes sources and stands over its place. Its outer windows
        /// carry on what climbs out of it, and take from it; a coarser window of another frame there would not be drawn where
        /// this one is (p169c, Mist.Into).
        /// </summary>
        Window Home(CelestialBody body, Vector3d w)
        {
            Window at = null;
            foreach (var x in Windows)
                if (x.Feeds && x.Retire < 0f && x.Body == body && x.Sim.Ground && Stands(x, w) && (at == null || x.Sim.H < at.Sim.H)) at = x;
            return at;
        }

        /// <summary>Whether a place on the ground is a window's to take: inside it, or under its floor by no more than two cells (ground that falls away from where the window stands).</summary>
        static bool Stands(Window x, Vector3d w)
        {
            Vector3 p = x.ToWin(w), s = x.Size;
            return p.x >= 0f && p.z >= 0f && p.x <= s.x && p.z <= s.z && p.y >= -2f * x.Sim.H && p.y <= s.y;
        }

        /// <summary>(p212b) Whether a place lies within so far of a window's sides, as Stands has it otherwise.</summary>
        static bool StandsNear(Window x, Vector3d w, float far)
        {
            Vector3 p = x.ToWin(w), s = x.Size;
            return p.x >= -far && p.z >= -far && p.x <= s.x + far && p.z <= s.z + far && p.y >= -2f * x.Sim.H && p.y <= s.y;
        }

        /// <summary>(p212b) A place moved inside a window's sides, a cell in, at its own height.</summary>
        static Vector3d MovedInto(Window x, Vector3d w)
        {
            Vector3 p = x.ToWin(w), s = x.Size;
            float h = x.Sim.H;
            p.x = Mathf.Clamp(p.x, h, s.x - h); p.z = Mathf.Clamp(p.z, h, s.z - h);
            return x.WinToWorld(p);
        }

        /// <summary>A small window on the ground under a place, for something small there (see AssignWindows); null where there may be none.
        /// (p142: or for a BD Armory missile's or rocket's launch cloud, LaunchAt: not a blast's.)</summary>
        Window SmallAt(CelestialBody body, Vector3d p, bool blast = true, float cell = 0f, int more = 0)
        {
            // (p150, Tune.ArmoryFireCells: a still fire's own window may be finer, cell, with more outer windows round it)
            if (Tune.SmallBlast <= 0.5f || S.Ny < 48) return null;
            Vector3d up = (p - body.position).normalized;
            double lat = body.GetLatitude(p, false), lon = body.GetLongitude(p, false);
            RaycastHit hit;
            Vector3d ground = Physics.Raycast((Vector3)(p + up * 2.0), -(Vector3)up, out hit, 4000f, 1 << 15)
                ? (Vector3d)hit.point : body.GetWorldSurfacePosition(lat, lon, Math.Max(body.TerrainAltitude(lat, lon, true), 0.0));
            ground = OnSea(body, ground, lat, lon);                                          // (p169e)
            if ((p - ground).magnitude > 0.2f * S.Ny * S.Cell) return null;                 // well clear of the ground: nothing to raise
            Window oldest = null; int count = 0;
            foreach (var w in Windows)
                if (w != Site && w != Chase && !IsOuter(w) && w.Sim.Nx < S.Nx && w.Retire < 0f) { count++; if (oldest == null || w.Quiet > oldest.Quiet) oldest = w; }
            if (count >= 3 && oldest != null) GoOver(oldest, 2f);
            var own = new Window(Kernels, body, ground, S.Nx / 2, S.Ny / 2, S.Nz / 2, cell > 0f ? cell : 0.5f * S.Cell);
            own.Paved = Built(body, p, 0.25f * S.Ny * S.Cell);                                   // (p142b)
            if (Tune.BlastSink > 0.5f && S.Terrain) { own.ScanGround(true); own.UpdateFrame(); }
            Setup(own);
            MakeOuters(own, p, S.BlastLevels + Mathf.Max(more, 0));
            if (blast) MarkBlast(own);                                               // (p113)
            Inherit(own, p);
            happened += blast ? "small window made; " : "launch window made; ";
            return own;
        }

        /// <summary>
        /// A window for a big cloud of dust with nothing burning (a building coming down), where none stands: of the usual
        /// number of cells, each as large as it takes for the cloud to have room (up to 8 m). Only while there are fewer
        /// than two such windows: none is let go for it, and where there is no room there is no dust.
        /// </summary>
        Window BigAt(CelestialBody body, Vector3d p, float reach)
        {
            int count = 0;
            foreach (var w in Windows)
                if (w != Site && w != Chase && !IsOuter(w) && w.Sim.Nx >= S.Nx && w.Retire < 0f && w.NukeOf == null) count++;
            if (count >= 2) return null;
            float h = Mathf.Clamp(Mathf.Ceil(2.6f * 2f * reach / S.Ny * 2f) / 2f, S.Cell, 8f);
            Vector3d up = (p - body.position).normalized;
            double lat = body.GetLatitude(p, false), lon = body.GetLongitude(p, false);
            // (on the land itself, not on what a ray down from the place meets first: the place may be the roof of the
            // building that is coming down, and the window would stand on that)
            Vector3d ground = body.GetWorldSurfacePosition(lat, lon, Math.Max(body.TerrainAltitude(lat, lon, true), 0.0));
            var own = new Window(Kernels, body, ground, S.Nx, S.Ny, S.Nz, h);
            Setup(own);
            MakeOuters(own, p, S.BlastLevels);
            Inherit(own, p);
            happened += "dust window made; ";
            return own;
        }

        /// <summary>
        /// A window just made where coarser windows already hold smoke (the far part of a launch cloud in the standing
        /// window's outer windows, say) begins, with its own outer windows, as a copy of what the finest of them holds
        /// there, and comes into the picture gradually: it is drawn in their place from now on, and would otherwise
        /// show a box of clear air in the smoke.
        /// </summary>
        void Inherit(Window own, Vector3d p)
        {
            var mine = new List<Window> { own };
            Window o;
            for (int i = 0; i < 4 && outer.TryGetValue(mine[mine.Count - 1], out o); i++) mine.Add(o);
            // (p95, Tune.NestInherit: what every window of another frame that each of them meets holds, the coarsest first so
            // that the finest has the last word: at each point what the picture showed there. Until 2026-12-04 the finest
            // window over the place alone, and only as far as that one reached.)
            if (Tune.NestInherit > 0.5f)
            {
                foreach (var w in mine) if (TakeOthers(w, mine) > 0) w.FadeIn = Tune.FadeInTime;
                return;
            }
            Window under = null;
            foreach (var x in Windows)
                if (!mine.Contains(x) && x.Body == own.Body && x.Distance(p) <= 0f && (under == null || x.Sim.H < under.Sim.H)) under = x;
            if (under == null) return;
            foreach (var w in mine) { w.Adopt(under); w.FadeIn = Tune.FadeInTime; }
        }

        /// <summary>
        /// p95 (2026-12-04): a window just made takes over what the windows of other frames that it meets hold, the coarsest
        /// first, so that the finest has the last word: at each point it holds what the picture showed there, and it is drawn
        /// in their place from now on (the first window whose box holds a point is the one drawn, view.comp). A blast's own
        /// window took only the finer windows it replaced: in session 176's Duna drop a blast made 29 s in got a window of
        /// 2.5 m cells where the 7 m window of the 16 t blast before it, another frame, held a dark cloud, and inside that
        /// box the cloud was not drawn, a straight cut on the dune to the film's end (ksp/build/run_s176, d_high from frame
        /// 960; ksp/build/edge_cut.py). Not those in <paramref name="skip"/> (the window's own nest, returns how many it
        /// took from).
        /// </summary>
        int TakeOthers(Window m, List<Window> skip)
        {
            var srcs = new List<Window>();
            foreach (var x in Windows)
                if (x != m && x.Body == m.Body && !x.SameFrame(m) && (skip == null || !skip.Contains(x)) && Meets(m, x)) srcs.Add(x);
            srcs.Sort((x, y) => y.Sim.H.CompareTo(x.Sim.H));
            foreach (var x in srcs) m.Adopt(x);
            m.Filled = Time.frameCount;
            if (srcs.Count > 0)
            {
                // (said, so that a flight shows whether the case came up: two crashes are never alike, and a picture's
                // edge cannot tell a box's cut from a cloud's own edge)
                var said = new StringBuilder();
                foreach (var x in srcs) said.Append(said.Length > 0 ? ", " : "").Append(x.Sim.H.ToString("0.#")).Append(" m #").Append(x.Serial);
                if (VolumetricExplosions.Lab.Chatty) Debug.Log("[SmokeLab] a " + m.Sim.H.ToString("0.#") + " m window just made (#" + m.Serial + ") takes over what windows of other frames hold where it is: " + said);
            }
            return srcs.Count;
        }

        /// <summary>(p112) Whether a window meets any of a window's outer windows.</summary>
        bool MeetsNest(Window a, Window b)
        {
            Window o = a, next;
            for (int i = 0; i < 4 && outer.TryGetValue(o, out next); i++) { if (Meets(next, b)) return true; o = next; }
            return false;
        }

        /// <summary>Whether two windows' boxes meet: b's box in a's metres, their axes taken as one (they differ by the
        /// world's turn between their places, as Window.Adopt takes them to).</summary>
        static bool Meets(Window a, Window b)
        {
            Vector3 lo = a.ToWin(b.CornerWorld), hi = lo + b.Size, s = a.Size;
            return lo.x < s.x && lo.y < s.y && lo.z < s.z && hi.x > 0f && hi.y > 0f && hi.z > 0f;
        }

        /// <summary>Whether any window holds this place (the game's axes): a small source said there would be laid.</summary>
        public bool Holds(Vector3d w)
        {
            foreach (var x in Windows) if (x.Distance(w) <= 0f) return true;
            return false;
        }

        /// <summary>
        /// (p142) Whether a window that takes sources, and is not going, holds this place (the game's axes): a jet said there is laid.
        /// With a margin (p142b): whether one comes within so many metres of it.
        /// </summary>
        public bool Lays(Vector3d w, float margin = 0f)
        {
            foreach (var x in Windows) if (x.Feeds && x.Retire < 0f && x.Distance(w) <= margin) return true;
            return false;
        }

        /// <summary>
        /// (p142b, Tune.Paved) Whether what a ray down from this place meets first is something built (the runway, a building, a
        /// launch pad) and not a quad of the land's own surface (PQ), within so many metres.
        /// </summary>
        internal static bool Built(CelestialBody body, Vector3d p, float reach)
        {
            if (body == null) return false;
            Vector3d up = (p - body.position).normalized;
            RaycastHit hit;
            return Physics.Raycast((Vector3)(p + up * 2.0), -(Vector3)up, out hit, reach, 1 << 15) && hit.collider != null
                   && hit.collider.GetComponentInParent<PQ>() == null;
        }

        /// <summary>
        /// (p142, Tune.ArmoryAir) A small window on the ground under a BD Armory missile's or rocket's motor that burns near the
        /// ground where no window takes sources (Lab.Missile), for its launch cloud: as for a small blast (SmallAt), and counted
        /// with those (three at the most), but not marked a blast's. Only where there is air and the craft being flown is
        /// loaded; null where none may be made.
        /// </summary>
        internal Window LaunchAt(CelestialBody body, Vector3d p)
        {
            try
            {
                var v = FlightGlobals.ActiveVessel;
                if (broken || S == null || !S.Enabled || S.Hold || body == null || !body.atmosphere || v == null || v.packed || v.mainBody != body) return null;
                // (a missile flying high is not looked for the ground under every frame: well over what SmallAt allows, over the
                // land's height or the sea's, none is asked for)
                double lat = body.GetLatitude(p, false), lon = body.GetLongitude(p, false);
                if (body.GetAltitude(p) - Math.Max(body.TerrainAltitude(lat, lon, true), 0.0) > 0.2 * S.Ny * S.Cell + 50.0) return null;
                // (p142b, Tune.ArmoryNear: nor for one far from the camera)
                var cam = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
                if (cam != null && Tune.ArmoryNear > 0f && ((Vector3d)cam.transform.position - p).magnitude > Tune.ArmoryNear) return null;
                var own = SmallAt(body, p, false);
                if (own != null) Debug.Log("[SmokeLab] launch window made: " + own.Sim.Nx + " cells of " + own.Sim.H.ToString("0.#") + " m, for a motor "
                                           + body.GetAltitude(p).ToString("F0") + " m up");
                return own;
            }
            catch (Exception e) { Debug.LogError("[SmokeLab] " + e); return null; }
        }

        // ---- (p145) BD Armory's smoke screens ----
        readonly Dictionary<int, float> screensTaken = new Dictionary<int, float>();   // a screen's id -> when it was taken (Time.time)

        /// <summary>
        /// (p145, Tune.ArmoryScreens) A BD Armory smoke screen's canister this frame, <paramref name="since"/> seconds after it began
        /// to pour (Lab.Screen, for Volumetric Armory): its smoke laid as Tune.ArmoryScreenPuffs puffs at random places in a ball
        /// about it that grows to Tune.ArmoryScreenR round over the pour (the cube root of a random number for how far out, so
        /// the ball fills evenly), none under the ground. Taken where a window that takes sources holds the canister, or, at
        /// its first moments only (under 0.3 s), where a small window could be made on the ground under it as for a launch
        /// cloud (LaunchAt); once taken, laid for the whole pour wherever it goes (what falls outside every window is lost),
        /// so that the old engine never has half of it (true if laid this frame).
        /// </summary>
        internal bool Screen(CelestialBody body, Vector3d at, Vector3 going, int id, float since)
        {
            if (broken || S == null || !S.Enabled || body == null || since > Tune.ArmoryScreenPour) return false;
            float taken;
            if (!screensTaken.TryGetValue(id, out taken) || Time.time - taken > Tune.ArmoryScreenPour + 1f)
            {
                if (!Lays(at))
                {
                    if (since > 0.3f) return false;
                    var made = Tune.ArmoryScreenFit > 0.5f ? ScreenAt(body, at, going, since) : LaunchAt(body, at);
                    if (made == null || !Lays(at)) return false;
                }
                if (screensTaken.Count > 64) screensTaken.Clear();
                screensTaken[id] = Time.time;
                screenFrom[id] = at;
                // (p145c: pellets where the canister is near enough the ground for them to fall into its window and burn there)
                if (pelletsOut.Count > 64) pelletsOut.Clear();
                pelletsOut.Remove(id);
                if (Tune.ArmoryScreenLook > 0.5f && Tune.ArmoryScreenPellets >= 0.5f && Tune.ArmoryPelletShare > 0f && GroundUnder(body, at) > -25.0) pelletsOut[id] = 0;
                Debug.Log("[SmokeLab] smoke screen " + id + " taken by the simulated air " + since.ToString("0.00") + " s into its pour, "
                          + body.GetAltitude(at).ToString("F1") + " m up, its canister going " + going.magnitude.ToString("F1") + " m/s");
            }
            Vector3d up = (at - body.position).normalized;
            // (the ground under it, a ray down, or the land's height or the sea's: puffs kept a little over it, not laid into it)
            double ground = GroundUnder(body, at);
            float grown = ScreenBall(since), pour = Mathf.Max(Tune.ArmoryScreenPour, 0.1f);
            int n = Mathf.Clamp(Mathf.RoundToInt(Tune.ArmoryScreenPuffs), 1, 8);
            // (p145c, Tune.ArmoryScreenLook: the burst's share, the rest the pellets')
            bool look = Tune.ArmoryScreenLook > 0.5f;
            int thrown;
            bool pel = pelletsOut.TryGetValue(id, out thrown);
            // (p145d, Tune.ArmoryScreenWall: many pellets, wider, longer, the burst as p145b's)
            bool wall = look && Tune.ArmoryScreenWall > 0.5f;
            int nPel = pel ? Mathf.Clamp(Mathf.RoundToInt(wall ? Tune.ArmoryWallPellets : Tune.ArmoryScreenPellets), 1, 32) : 0;
            float share = pel ? Mathf.Clamp01(wall ? Tune.ArmoryWallShare : Tune.ArmoryPelletShare) : 0f;
            float each = (1f - share) * Tune.ArmoryScreenWhite / pour / n;
            // (p145b, Tune.ArmoryScreenSwell: the rate as the ball's volume, over its mean through the pour)
            if (Tune.ArmoryScreenSwell > 0.5f)
            {
                float mean3 = 0f;
                for (int i = 0; i < 32; i++) { float g = ScreenBall((i + 0.5f) / 32f * pour); mean3 += g * g * g / 32f; }
                each *= grown * grown * grown / Mathf.Max(mean3, 1e-3f);
            }
            for (int k = 0; k < n && Puffs.Count < 400; k++)
            {
                Vector3 way = UnityEngine.Random.onUnitSphere;
                // (p145c: lumps, most a third of the largest)
                float u = UnityEngine.Random.value;
                float r = look && !wall ? grown * Mathf.Clamp(Tune.ArmoryScreenLump, 0.02f, 0.4f) * Mathf.Lerp(0.33f, 1f, u * u) : grown * UnityEngine.Random.Range(0.18f, 0.32f);
                Vector3d c = at + (Vector3d)(way * (grown * Mathf.Pow(UnityEngine.Random.value, 1f / 3f)));
                double over = Vector3d.Dot(c - at, up) - ground;
                if (over < 0.5 * r) c += up * (0.5 * r - over);
                Puffs.Add(new Puff { Body = body, World = c, Vel = going, R = r, White = each, Heat = each * Tune.ArmoryScreenHeat, Id = id });
            }
            // (p145c) the pellets due by the end of this frame, thrown from the canister: level up to ArmoryPelletThrow m/s any
            // way, from 5 down to 3 up, with a third of the canister's own speed; each burns its share of the pellets' smoke
            if (pel && thrown < nPel)
            {
                int due = Mathf.Min(nPel, Mathf.CeilToInt(nPel * Mathf.Clamp01((since + Time.deltaTime) / pour)));
                Vector3d e1 = Vector3d.Cross(up, Math.Abs(up.y) < 0.9 ? Vector3d.up : Vector3d.right).normalized, e2 = Vector3d.Cross(up, e1);
                Vector3d groundAt = at + up * ground;
                double ut = Planetarium.GetUniversalTime();
                for (int k = thrown; k < due && pellets.Count < 256; k++)
                {
                    float a = UnityEngine.Random.value * 2f * Mathf.PI, level = UnityEngine.Random.Range(0.15f, 1f) * (wall ? Tune.ArmoryWallThrow : Tune.ArmoryPelletThrow);
                    float life = Mathf.Max((wall ? Tune.ArmoryWallBurn : Tune.ArmoryPelletBurn) * UnityEngine.Random.Range(0.6f, 1f), 0.5f);
                    // (p145e, Tune.ArmoryWallFall: that share of a wall's pellet's smoke in its first ArmoryWallFlare seconds)
                    float fall = wall ? Mathf.Clamp01(Tune.ArmoryWallFall) : 0f, flareFor = Mathf.Max(Tune.ArmoryWallFlare, 0.1f);
                    float grams = share * Tune.ArmoryScreenWhite / nPel;
                    pellets.Add(new Pellet
                    {
                        Body = body, Id = id, Born = ut, Life = life,
                        Rel = at - body.position, Up = up, Ground = groundAt - body.position,
                        V = (Vector3d)going * 0.3 + (e1 * Mathf.Cos(a) + e2 * Mathf.Sin(a)) * level + up * UnityEngine.Random.Range(-5f, 3f),
                        Rate = (1f - fall) * grams / (0.875f * life), R = wall ? Tune.ArmoryWallR : Tune.ArmoryPelletR,
                        Flare = fall * grams / flareFor, FlareFor = flareFor,
                    });
                }
                pelletsOut[id] = due;
            }
            // (said as the pour ends: how far its canister went, for what the window under its first moment holds)
            Vector3d from;
            if (since + Time.deltaTime > Tune.ArmoryScreenPour && screenFrom.TryGetValue(id, out from))
            {
                screenFrom.Remove(id);
                Debug.Log("[SmokeLab] smoke screen " + id + " poured: its canister " + (at - from).magnitude.ToString("F1") + " m from where it was taken, "
                          + (Vector3d.Dot(at - from, up)).ToString("F1") + " m of it up, going " + going.magnitude.ToString("F1") + " m/s");
            }
            return true;
        }
        readonly Dictionary<int, Vector3d> screenFrom = new Dictionary<int, Vector3d>();
        readonly Dictionary<int, int> pelletsOut = new Dictionary<int, int>();       // (p145c) a screen's pellets thrown so far (none: it has none)

        /// <summary>(p145c) The ground's height under a point, from it along the way up (under it: less than 0): a ray down, or the
        /// land's height or the sea's.</summary>
        static double GroundUnder(CelestialBody body, Vector3d at)
        {
            Vector3d up = (at - body.position).normalized;
            RaycastHit hit;
            if (Physics.Raycast((Vector3)(at + up * 2.0), -(Vector3)up, out hit, 200f, 1 << 15)) return Vector3d.Dot((Vector3d)hit.point - at, up);
            double lat = body.GetLatitude(at, false), lon = body.GetLongitude(at, false);
            return Math.Max(body.TerrainAltitude(lat, lon, true), 0.0) - body.GetAltitude(at);
        }

        /// <summary>
        /// (p145c) A smoke screen's burning pellet: red phosphorus thrown from its canister as the grenade bursts, falling with the
        /// canister's own drag, burning where it lies. Kept from the world's middle (the game's axes move as the craft goes far).
        /// </summary>
        sealed class Pellet
        {
            public CelestialBody Body;
            public Vector3d Rel, V;             // from the world's middle, m; its velocity over the ground, m/s
            public Vector3d Up, Ground;         // the way up where it was thrown, and the ground under that, from the world's middle
            public double Born;                 // the game's clock when it was thrown
            public float Age, Life, Rate;       // s it has burnt, s it burns, g of white smoke a second (its last quarter dying down)
            public float R = 0.9f;              // (p145d) the radius of the puff it is laid as, m
            public float Flare, FlareFor;       // (p145e) g of white smoke a second over its first FlareFor seconds, on top of Rate
            public bool Down;                   // lying on the ground
            public int Id;
        }
        readonly List<Pellet> pellets = new List<Pellet>();

        /// <summary>(p145c) Once a frame, before the frame's work (Tick): the pellets moved on, those lying on the ground stopped
        /// there, and each one's smoke said as a warm puff (a streak along its way while it falls).</summary>
        void TickPellets()
        {
            float dt = Time.deltaTime;
            double now = Planetarium.GetUniversalTime();
            var world = FlightGlobals.currentMainBody;
            for (int i = pellets.Count - 1; i >= 0; i--)
            {
                var pl = pellets[i];
                pl.Age += dt;
                if (pl.Body != world || pl.Age > pl.Life || now < pl.Born - 1.0) { pellets.RemoveAt(i); continue; }
                if (!pl.Down && dt > 0f)
                {
                    Vector3d w = pl.Body.position + pl.Rel;
                    double alt = Math.Max(pl.Body.GetAltitude(w), 0.0);
                    double rho = pl.Body.GetDensity(pl.Body.GetPressure(alt), Math.Max(pl.Body.GetTemperature(alt), 60.0));
                    double s = pl.V.magnitude;
                    pl.V += (-Tune.ArmoryScreenDrag * rho * s * pl.V + FlightGlobals.getGeeForceAtPosition(w)) * dt;
                    pl.Rel += pl.V * dt;
                    double over = Vector3d.Dot(pl.Rel - pl.Ground, pl.Up);
                    if (over <= 0.2) { pl.Rel += pl.Up * (0.2 - over); pl.V = Vector3d.zero; pl.Down = true; }
                }
                // (p145e) the red phosphorus the burst spreads burns fastest in the open air as it flies and falls: the trails that
                // fill a screen down to the ground in its first seconds, laid as puffs ArmoryWallFlareR round; then it smoulders where it lies
                bool flaring = pl.Flare > 0f && pl.Age < pl.FlareFor;
                float white = pl.Rate * Mathf.Clamp01((pl.Life - pl.Age) / (0.25f * pl.Life)) + (flaring ? pl.Flare : 0f);
                if (white <= 0f || Puffs.Count >= 400) continue;
                float prl = Mathf.Max(flaring ? Mathf.Max(pl.R, Tune.ArmoryWallFlareR) : pl.R, 0.1f);
                Puffs.Add(new Puff { Body = pl.Body, World = pl.Body.position + pl.Rel + pl.Up * (pl.Down ? prl : 0f), Vel = (Vector3)pl.V, R = prl, White = white, Heat = white * Tune.ArmoryScreenHeat, Id = pl.Id });
            }
        }

        /// <summary>(p147) A hit's smoke being laid into a window, a little each frame over its Lay seconds (a puff is a rate).</summary>
        sealed class HitPuff
        {
            public CelestialBody Body;
            public Vector3d Rel;                // where it struck, from the world's middle
            public Vector3 Out;                 // the face's normal
            public float Age, Lay, Size;        // s since it struck; s it is laid over; m (0.02 of its caliber)
            public float Burst;                 // (p147b) m: the radius it is flung out to (HitBurst times its size)
            public float Soot, Dust, Heat;      // g and J, all told
            public float White;                 // (p149) g, all told: a gun's smoke
            public int Id;
        }
        readonly List<HitPuff> hits = new List<HitPuff>();
        /// <summary>(p147) Hits laid into windows, all told (the log's).</summary>
        public int HitsLaid;
        int hitIds;

        /// <summary>
        /// (p147, Tune.ArmoryHits) A hit's smoke, at once: where it struck (the game's world), the face's normal, the shell's
        /// caliber (mm), whether it is a dark one (BD Armory's PenFX, past 30 mm: an explosive's soot). Its smoke is Tune.HitSmoke
        /// grams of white smoke's worth for 20 mm, as the cube of the caliber; a dark hit's HitDark of it soot, a pale one's (grit)
        /// HitPale; on the ground (p147b, Lab.Hit's test) earth and dust, HitGroundDark and HitGroundPale of it soot, its coarse
        /// part falling back. Where a window that takes sources holds it, laid there over HitLay seconds as dust and soot with the
        /// explosive's warmth (TickHits); anywhere else, where tubes may be drawn, a puff of them (Tubes.FeedPuff, false where
        /// neither took it).
        /// </summary>
        internal bool Hit(CelestialBody body, Vector3d at, Vector3 normal, float caliber, bool dark, bool ground, bool tubes)
        {
            float c = Mathf.Clamp(caliber, 5f, 400f) / 20f;
            float size = Mathf.Clamp(0.4f * c, 0.3f, 2.5f);
            float grams = Mathf.Max(Tune.HitSmoke, 0f) * c * c * c;
            if (grams <= 0f) return false;
            float share = Mathf.Clamp01(ground ? (dark ? Tune.HitGroundDark : Tune.HitGroundPale) : (dark ? Tune.HitDark : Tune.HitPale));
            float burst = Mathf.Max(Tune.HitBurst, 0f) * size;
            Vector3 n = normal.sqrMagnitude > 1e-6f ? normal.normalized : (Vector3)(at - body.position).normalized;
            if (Lays(at))
            {
                // (as much light taken as its white smoke's worth: dust 0.35 m^2 to the gram, soot 9.5, white smoke 1.6)
                if (hits.Count >= 64) return false;
                hits.Add(new HitPuff { Body = body, Rel = at - body.position, Out = n, Lay = Mathf.Max(Tune.HitLay, 0.02f), Size = size, Burst = burst,
                    Dust = (1f - share) * grams * (1.6f / 0.35f), Soot = share * grams * (1.6f / 9.5f), Heat = Mathf.Max(Tune.HitHeat, 0f) * grams,
                    Id = 0x48000000 + (hitIds++ & 0xffffff) });
                HitsLaid++;
                return true;
            }
            if (!tubes) return false;
            float life = Mathf.Clamp(Tune.HitLife * Mathf.Sqrt(c), 2f, 20f);
            return Tubes.FeedPuff(body, at, n, grams, 0.5f * size, burst, life, share, ground ? Tune.HitDustFall : 0f, Tune.HitDustKeep);
        }

        /// <summary>(p147) Once a frame, with the pellets: each hit being laid into a window said as this frame's puff of it, out
        /// from the face it struck and growing as it is laid.</summary>
        void TickHits()
        {
            float dt = Time.deltaTime;
            var world = FlightGlobals.currentMainBody;
            for (int i = hits.Count - 1; i >= 0; i--)
            {
                var h = hits[i];
                if (h.Body != world || h.Age > h.Lay) { hits.RemoveAt(i); continue; }
                // (p147b, Tune.HitWindowBurst: growing out to the radius it is flung to, as a tube puff does; p147's grew to one and a
                // half times its size, hard balls in a window of 1 m cells)
                float far = Tune.HitWindowBurst > 0.5f ? Mathf.Max(h.Burst, h.Size) : 1.5f * h.Size;
                float r = Mathf.Lerp(0.5f * h.Size, far, Mathf.Clamp01(h.Age / h.Lay));
                h.Age += dt;
                if (Puffs.Count >= 400) continue;
                float per = 1f / h.Lay;
                Puffs.Add(new Puff { Body = h.Body, World = h.Body.position + h.Rel + (Vector3d)(h.Out * r), Vel = h.Out * (2f * far / h.Lay), R = r,
                    Soot = h.Soot * per, Dust = h.Dust * per, White = h.White * per, Heat = h.Heat * per, Id = h.Id });
            }
        }

        // ---- (p169) a blast's vapour ----
        /// <summary>
        /// (p169) What a blast let out that does not burn there (Lab.Vapour): the heat it takes from the air as it boils off and
        /// expands, in which the air's own water condenses, and its fine drops; laid into a window over Tune.VapourPour seconds as a
        /// ball (on the ground a dome) growing to its reach. Kept from the world's middle (the game's axes move as the craft goes far).
        /// </summary>
        sealed class Mist
        {
            public CelestialBody Body;
            public Vector3d Rel, Up;            // its middle from the world's middle, m; the way up there
            public Vector3 Vel;                 // the way it drifts, m/s over the ground (the game's axes)
            public float Reach;                 // the radius of the ball it fills at its widest, m
            public float Cold, Water;           // J it takes from the air and g of fine drops, all told
            public bool OnGround;               // laid as a dome on the ground under it
            public float Hollow;                // (p169d) the radius of the blast's own fireball about its middle, m: laid only outside it
            public double Ground;               // the ground's height from its middle along the way up (under it: less than 0)
            public float Age = -1f;             // s since its first puffs were laid (less than 0: waiting for a window)
            public float Waited;                // s it has waited for one
            public int Id;
            /// <summary>
            /// (p169c) The windows it goes into: the finest that takes sources and holds its middle, and that one's outer windows
            /// (which take over from it where it reaches, and carry what lies beyond it). Not another nest's coarser windows about
            /// it: those never take from a window of another frame, so what was laid in them lay there unseen under the finer
            /// window, 13 to 74 kg of fog in the craft's standing window's outer windows over a blast 120 m off (sessions 274 to
            /// 278), to be drawn when the blast's windows went.
            /// </summary>
            public readonly List<Window> Into = new List<Window>();
        }
        readonly List<Mist> mists = new List<Mist>();
        int mistIds;
        /// <summary>(p169) Blasts' vapour laid into windows, and lost waiting for one, all told (the log's).</summary>
        public int MistsLaid, MistsLost;
        /// <summary>
        /// (p169b) This frame's puffs of blasts' vapour (TickMists), kept apart from the host's Puffs: a window takes them first
        /// in its step (FeedMists), a quarter of its places at the most. (Thought, after session 276, to be why a burning blast's
        /// vapour was not seen: that a big fireball's own pieces took every place in its window. Flown in session 278 it changed
        /// nothing there. What took it: the burst's source, which makes its ball over, and the fire's pieces, which heat their
        /// cells up to Tune.SmallFireCap whatever they held; and what was seen of it in the fields lay in another nest's coarser
        /// windows, which are not drawn where the finer one is: Mist.Into, p169c.)
        /// </summary>
        readonly List<Puff> mistPuffs = new List<Puff>();
        readonly List<Mist> mistOf = new List<Mist>();      // (p169c) whose each of them is

        /// <summary>
        /// (p169c) Whether a blast's burst is being laid within so many metres of this place, or is still to be (its window not yet
        /// made: Assign, within 0.06 s): its source makes its ball over at 90 a second (Window.SetSources), and what was laid there
        /// meanwhile is gone.
        /// </summary>
        bool Bursting(CelestialBody body, Vector3d at, float reach)
        {
            foreach (var b in Blasts)
                if (b.Body == body && (b.Owner == null || b.Age <= b.BurstTime) && (b.World - at).magnitude < b.Radius + reach) return true;
            return false;
        }

        /// <summary>
        /// (p169, Tune.BlastVapour) A blast's vapour (Lab.Vapour): its middle (on the ground where it lies on it), the way it drifts
        /// (m/s over the ground), the radius of the ball it fills (m), the heat it takes from the air (J) and its fine drops (g);
        /// (p169d) the radius of the blast's own fireball about it, <paramref name="hollow"/>, inside which it is not laid.
        /// Taken where a window that takes sources holds it, or where one is coming for the blast's fire or dust
        /// (<paramref name="coming"/>: it waits for that window, TickMists), or where one can be made for it as for a blow's dust
        /// (Thud: a small window on the ground under it, a big one for a cloud over 12 m round). False where there is none, or no
        /// air to speak of (under 1 kPa): the particles then lay it (SiteBlasts.Vapour).
        /// </summary>
        internal bool Vapour(CelestialBody body, Vector3d at, Vector3 drift, float reach, float coldJ, float dropsG, bool onGround, bool coming, float hollow = 0f)
        {
            try
            {
                if (broken || S == null || !S.Enabled || body == null || !(coldJ > 0f || dropsG > 0f)) return false;
                if (!body.atmosphere || body.GetPressure(body.GetAltitude(at)) < 1.0) return false;
                bool held = Lays(at);
                if (!held && !coming)
                {
                    var made = reach <= 12f ? SmallAt(body, at) : BigAt(body, at, reach);
                    held = made != null && Lays(at);
                }
                if (!held && !coming) return false;
                if (mists.Count >= 16) mists.RemoveAt(0);
                Vector3d up = (at - body.position).normalized;
                mists.Add(new Mist { Body = body, Rel = at - body.position, Up = up, Vel = drift, Reach = Mathf.Max(reach, 0.5f), Cold = Mathf.Max(coldJ, 0f),
                                     Water = Mathf.Max(dropsG, 0f), OnGround = onGround, Ground = GroundUnder(body, at), Id = 0x4D000000 + (mistIds++ & 0xffffff),
                                     Hollow = Mathf.Max(hollow, 0f) });
                return true;
            }
            catch (Exception e) { Debug.LogError("[SmokeLab] " + e); return false; }
        }

        /// <summary>
        /// (p169) Once a frame, with the pellets and the hits: each blast's vapour being laid said as this frame's puffs of it, at
        /// random places in its ball (the cube root of a random number for how far out, so that it fills evenly), the ball growing
        /// from a third of its reach to all of it over Tune.VapourPour seconds; on the ground a dome as wide again by the cube root
        /// of two (the same room), none of it under the ground. Its heat goes as less than none, its drops as the cloud's water.
        /// </summary>
        void TickMists()
        {
            float dt = Time.deltaTime;
            var world = FlightGlobals.currentMainBody;
            float pour = Mathf.Max(Tune.VapourPour, 0.05f);
            int n = Mathf.Clamp(Mathf.RoundToInt(Tune.VapourPuffs), 1, 8);
            for (int i = mists.Count - 1; i >= 0; i--)
            {
                var m = mists[i];
                if (m.Body != world) { mists.RemoveAt(i); continue; }
                Vector3d at = m.Body.position + m.Rel;
                if (m.Age < 0f)
                {
                    // (waiting for the window the blast's fire or dust is to have)
                    if (!Lays(at))
                    {
                        m.Waited += dt;
                        if (m.Waited > 1.5f)
                        {
                            mists.RemoveAt(i); MistsLost++;
                            Debug.Log("[SmokeLab] a blast's vapour lost: no window took it in " + m.Waited.ToString("F1") + " s");
                        }
                        continue;
                    }
                    // (p169c: and for the burst of a blast there to be over, which would make the place over; a few tenths of a second
                    // at most, 0.0116 s by the cube root of its kilograms. The fire spill's vapour began 0.06 s into its 0.16 s burst.)
                    if (Bursting(m.Body, at, 1.3f * m.Reach)) { m.Waited += dt; continue; }
                    m.Age = 0f;
                    MistsLaid++;
                    Debug.Log("[SmokeLab] a blast's vapour laid" + (m.Waited > 0f ? " after " + m.Waited.ToString("F2") + " s" : "") + ": "
                              + (m.Cold / 1e6f).ToString("F1") + " MJ taken from the air, " + (m.Water / 1000f).ToString("F1") + " kg of fine drops, "
                              + m.Reach.ToString("F1") + " m round" + (m.OnGround ? " on the ground" : "") + ", " + m.Body.GetAltitude(at).ToString("F1") + " m up, "
                              + (m.Ground <= 0.0 ? (-m.Ground).ToString("F1") + " m over the ground under it" : "under the ground by " + m.Ground.ToString("F1") + " m"));
                }
                if (m.Age > pour) { mists.RemoveAt(i); continue; }
                // (p169c) the windows it goes into this frame (Mist.Into); those of the last frame where none holds it now
                Window home = null;
                foreach (var x in Windows)
                    if (x.Feeds && x.Retire < 0f && x.Body == m.Body && x.Distance(at) <= 0f && (home == null || x.Sim.H < home.Sim.H)) home = x;
                if (home != null)
                {
                    m.Into.Clear(); m.Into.Add(home);
                    Window o = home, next;
                    for (int j = 0; j < 4 && outer.TryGetValue(o, out next); j++) { m.Into.Add(next); o = next; }
                }
                // (p169d: in the shell outside the blast's own fireball, Mist.Hollow, growing out from it; with none, the ball as before)
                float ball = m.Reach * (m.OnGround ? 1.26f : 1f), inner = Mathf.Min(m.Hollow, 0.95f * ball), i3 = inner * inner * inner;
                float grown = inner + (ball - inner) * Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0f, 1f, m.Age / pour));
                m.Age += dt;
                m.Rel += (Vector3d)(m.Vel * dt);
                Vector3 up = (Vector3)m.Up;
                for (int k = 0; k < n && mistPuffs.Count < 64; k++)
                {
                    Vector3 way = UnityEngine.Random.onUnitSphere;
                    if (m.OnGround) { float u = Vector3.Dot(way, up); if (u < 0f) way -= 2f * u * up; }
                    float r = (grown - inner) * UnityEngine.Random.Range(0.25f, 0.4f);
                    Vector3d c = at + (Vector3d)(way * Mathf.Pow(i3 + UnityEngine.Random.value * (grown * grown * grown - i3), 1f / 3f));
                    double over = Vector3d.Dot(c - at, m.Up) - m.Ground;
                    if (over < 0.5 * r) c += m.Up * (0.5 * r - over);
                    mistPuffs.Add(new Puff { Body = m.Body, World = c, Vel = m.Vel, R = r, Heat = -m.Cold / pour / n, Water = m.Water / pour / n, Id = m.Id });
                    mistOf.Add(m);
                }
            }
        }

        /// <summary>(p149) Guns' frames of fire laid, all told, and how: tube puffs, stream trails, windows (the log's).</summary>
        public int GunsLaid, GunPuffs, GunStreams, GunWindows;

        /// <summary>
        /// (p149, Tune.ArmoryGuns) A gun's smoke this frame: its muzzle (the game's world), the way its barrel points, its velocity
        /// over the ground, how fast it fires (rounds a minute), the rounds fired this frame from this muzzle (a fraction for a fast
        /// gun's share of a frame), a round's propellant (kg), the air's pressure there (Pa), the id its stream trail is kept by.
        /// The smoke a round: GunSmoke grams of white smoke's worth a kilogram of propellant, GunSoot of it soot; its gas GunHeat
        /// joules a kilogram, whose blast's own length R0 = (E / p)^(1/3) sizes its cloud (its middle GunReach R0 out along the
        /// barrel, its radius GunBurst R0). Where a window that takes sources holds the muzzle, laid there as a hit is (TickHits:
        /// out along the barrel and growing over GunLay seconds, white smoke with its warmth); anywhere else where tubes may be
        /// drawn, from a gun firing GunStream rounds a second or more and going through the air at GunStreamSpeed or more a
        /// trail of white smoke (Tubes.FeedGun), else a puff (Tubes.FeedPuff: a burst on one spot one cloud as big as all its gas,
        /// false where neither took it).
        /// </summary>
        internal bool Gun(CelestialBody body, Vector3d muzzle, Vector3 dir, Vector3 going, float rpm, float shots, float charge, float pressure, int id, bool tubes)
        {
            if (body == null || shots <= 0f || charge <= 0f) return false;
            float grams = Mathf.Max(Tune.GunSmoke, 0f) * charge * shots;
            if (grams <= 0f) return false;
            float share = Mathf.Clamp01(Tune.GunSoot);
            float gas = Mathf.Max(Tune.GunHeat, 0f) * charge;                                    // J a round's gas
            float r0 = Mathf.Pow(Mathf.Max(gas, 1f) / Mathf.Max(pressure, 100f), 1f / 3f);     // m, a round's blast's own length
            float burst = Mathf.Max(Tune.GunBurst, 0.05f) * r0;
            Vector3 n = dir.sqrMagnitude > 1e-6f ? dir.normalized : (Vector3)(muzzle - body.position).normalized;
            Vector3d mid = muzzle + (Vector3d)(n * (Mathf.Max(Tune.GunReach, 0f) * r0));
            if (Lays(muzzle))
            {
                // (as much light taken as its white smoke's worth: soot 9.5 m^2 to the gram, white smoke 1.6)
                if (hits.Count >= 64) return false;
                hits.Add(new HitPuff { Body = body, Rel = muzzle - body.position, Out = n, Lay = Mathf.Max(Tune.GunLay, 0.02f), Size = burst,
                    Burst = Mathf.Max(Tune.GunReach, 0f) * r0 + burst, White = (1f - share) * grams, Soot = share * grams * (1.6f / 9.5f),
                    Heat = gas * shots, Id = 0x46000000 + (hitIds++ & 0xffffff) });
                GunsLaid++; GunWindows++;
                return true;
            }
            if (!tubes) return false;
            // (its speed through the air: its velocity in the frame the wind is kept in, the tubes' own, Tubes.Trail.Frame)
            Vector3d upD = (muzzle - body.position).normalized;
            Vector3d ex = Vector3d.Cross((Vector3d)body.bodyTransform.up, upD);
            if (ex.sqrMagnitude < 1e-6) ex = Vector3d.Cross((Vector3d)body.bodyTransform.right, upD);
            ex = ex.normalized;
            Vector3d ez = Vector3d.Cross(ex, upD).normalized;
            Vector3d gd = (Vector3d)going;
            float through = (new Vector3((float)Vector3d.Dot(gd, ex), (float)Vector3d.Dot(gd, upD), (float)Vector3d.Dot(gd, ez)) - Window.Wind).magnitude;
            if (rpm / 60f >= Tune.GunStream && through >= Tune.GunStreamSpeed && id != 0)
            {
                // (its smoke a second: a round's times the rounds a second this muzzle fires, as this frame's share says)
                float dt = Mathf.Max(Time.deltaTime, 1e-3f);
                if (!Tubes.FeedGun(0x47000000 ^ id, body, mid, (Vector3d)going, grams / dt, burst)) return false;
                GunsLaid++; GunStreams++;
                return true;
            }
            float life = Mathf.Clamp(Tune.GunLife * Mathf.Sqrt(r0), 2f, 30f);
            if (!Tubes.FeedPuff(body, mid, (Vector3d)n, grams, 0.5f * burst, burst, life, share, 0f, 1f, true, 0f)) return false;
            GunsLaid++; GunPuffs++;
            return true;
        }

        /// <summary>(p145) The radius of the ball a smoke screen's pour lays its puffs in, <paramref name="since"/> s into it, m.</summary>
        static float ScreenBall(float since)
        {
            return Tune.ArmoryScreenR * Mathf.Lerp(0.25f, 1f, Mathf.SmoothStep(0f, 1f, since / Mathf.Max(Tune.ArmoryScreenPour, 0.1f)));
        }

        /// <summary>
        /// (p145b, Tune.ArmoryScreenFit) A window for a BD Armory smoke screen whose canister is at <paramref name="at"/>, going
        /// <paramref name="going"/> (m/s over the ground), <paramref name="since"/> s into its pour. The canister's flight to the
        /// pour's end is foretold as BD Armory flies it (CMSmoke.FixedUpdate: a drag of Tune.ArmoryScreenDrag times the air's
        /// density times v^2 against its way, and the body's gravity, in steps of 0.02 s), and with it the box that holds the
        /// cloud the pour lays round it (1.2 times the ball's radius at each moment: the puffs' own reach). The window has 32
        /// cells each way, of the finest of 1, 1.5, 2, 3 and 4 m (half the usual cell to twice it) that hold the box across and
        /// up with a cell to spare; its middle is under the box's; it stands on the ground, or, where the box's foot is clear of
        /// the ground by over a quarter of the window's height, is raised so that its middle is the box's (as a blast's window
        /// is, AssignWindows). Counted with the small windows (three at the most: the quietest goes for it). Null where none
        /// may be made (as LaunchAt: no air, the craft being flown not loaded, farther than Tune.ArmoryNear from the camera).
        /// </summary>
        internal Window ScreenAt(CelestialBody body, Vector3d at, Vector3 going, float since)
        {
            try
            {
                var v = FlightGlobals.ActiveVessel;
                if (broken || S == null || !S.Enabled || S.Hold || body == null || !body.atmosphere || v == null || v.packed || v.mainBody != body) return null;
                if (Tune.SmallBlast <= 0.5f || S.Ny < 48) return null;
                var cam = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
                if (cam != null && Tune.ArmoryNear > 0f && ((Vector3d)cam.transform.position - at).magnitude > Tune.ArmoryNear) return null;
                Vector3d up = (at - body.position).normalized;
                // (the canister's flight, as BD Armory flies it: its offsets from where it is now, each with the reach of the
                // pour's ball then)
                double alt0 = body.GetAltitude(at);
                double rho = body.GetDensity(body.GetPressure(Math.Max(alt0, 0.0)), Math.Max(body.GetTemperature(Math.Max(alt0, 0.0)), 60.0));
                double k = Tune.ArmoryScreenDrag * rho;
                Vector3d g = FlightGlobals.getGeeForceAtPosition(at), p = Vector3d.zero, vel = (Vector3d)going;
                Vector3d e1 = Vector3d.Cross(up, Math.Abs(up.y) < 0.9 ? Vector3d.up : Vector3d.right).normalized, e2 = Vector3d.Cross(up, e1);
                double hLo = double.MaxValue, hHi = double.MinValue, xLo = double.MaxValue, xHi = double.MinValue, zLo = double.MaxValue, zHi = double.MinValue;
                var pts = new List<Vector4>();
                float pour = Mathf.Max(Tune.ArmoryScreenPour, 0.1f);
                // (p145c: the burst's lumps are smaller, so its reach is nearer the ball's own: 1.5 m cells, not 2)
                float reachK = Tune.ArmoryScreenLook > 0.5f ? Mathf.Clamp(Tune.ArmoryScreenReach, 0.8f, 1.5f) : 1.2f;
                for (float t = since; t <= pour + 1e-3f && pts.Count < 400; t += 0.02f)
                {
                    float reach = reachK * ScreenBall(t);
                    double y = Vector3d.Dot(p, up), x = Vector3d.Dot(p, e1), z = Vector3d.Dot(p, e2);
                    pts.Add(new Vector4((float)x, (float)y, (float)z, reach));
                    hLo = Math.Min(hLo, y - reach); hHi = Math.Max(hHi, y + reach);
                    xLo = Math.Min(xLo, x - reach); xHi = Math.Max(xHi, x + reach);
                    zLo = Math.Min(zLo, z - reach); zHi = Math.Max(zHi, z + reach);
                    double s = vel.magnitude;
                    vel += (-k * s * vel + g) * 0.02;
                    p += vel * 0.02;
                }
                // (across: the farthest reach from the box's middle, whichever way the window's own axes lie)
                double cx = 0.5 * (xLo + xHi), cz = 0.5 * (zLo + zHi), across = 0.0;
                foreach (var q in pts) across = Math.Max(across, Math.Sqrt((q.x - cx) * (q.x - cx) + (q.z - cz) * (q.z - cz)) + q.w);
                Vector3d mid = at + e1 * cx + e2 * cz;
                // (the ground under the cloud's middle, a ray down from over the cloud's top, or the land's height or the sea's)
                double lat = body.GetLatitude(mid, false), lon = body.GetLongitude(mid, false);
                RaycastHit hit;
                Vector3d groundPt = Physics.Raycast((Vector3)(mid + up * (hHi + 2.0)), -(Vector3)up, out hit, (float)(hHi - hLo) + 4000f, 1 << 15)
                    ? (Vector3d)hit.point : body.GetWorldSurfacePosition(lat, lon, Math.Max(body.TerrainAltitude(lat, lon, true), 0.0));
                double gH = Vector3d.Dot(groundPt - at, up);            // (the ground's height from the canister: under it, less than 0)
                double foot = Math.Max(hLo - gH, 0.0), top = Math.Max(hHi - gH, 1.0), tall = hHi - Math.Max(hLo, gH), midH = 0.5 * (hLo + hHi) - gH;
                float h = 0f; bool raised = false;
                foreach (float f in new[] { 0.5f, 0.75f, 1f, 1.5f, 2f })
                {
                    h = f * S.Cell;
                    float box = 0.5f * S.Ny * h;
                    // (raised only where its floor would be over two cells clear of the ground: a window off the ground has none in it)
                    raised = foot > 0.25 * box && midH - 0.5 * box > 2.0 * h;
                    if (16f * h >= across + h && box >= (raised ? tall : top) + 2f * h) break;
                }
                // (counted with the small windows: three at the most)
                Window oldest = null; int count = 0;
                foreach (var w in Windows)
                    if (w != Site && w != Chase && !IsOuter(w) && w.Sim.Nx < S.Nx && w.Retire < 0f) { count++; if (oldest == null || w.Quiet > oldest.Quiet) oldest = w; }
                if (count >= 3 && oldest != null) GoOver(oldest, 2f);
                var own = new Window(Kernels, body, groundPt, S.Nx / 2, S.Ny / 2, S.Nz / 2, h);
                if (raised)
                {
                    own.Sim.Origin.y = Mathf.Max(Mathf.Round((float)(midH - 0.5 * own.Size.y) / h), 2f) * h;
                    own.Sim.Ground = false;
                    own.UpdateFrame();
                }
                else
                {
                    own.Paved = Built(body, groundPt + up * 1.0, 0.25f * S.Ny * S.Cell);
                    if (Tune.BlastSink > 0.5f && S.Terrain) { own.ScanGround(true); own.UpdateFrame(); }
                }
                Setup(own);
                Vector3d middle = mid + up * (0.5 * (hLo + hHi));
                MakeOuters(own, middle, S.BlastLevels);
                Inherit(own, middle);
                happened += "screen window made; ";
                Debug.Log("[SmokeLab] smoke screen window made: " + own.Sim.Nx + " cells of " + h.ToString("0.##") + " m, " + (raised ? "raised " + own.Sim.Origin.y.ToString("F0") + " m off the ground" : "on the ground")
                          + "; the cloud foretold " + (2.0 * across).ToString("F0") + " m across, from " + foot.ToString("F0") + " to " + top.ToString("F0") + " m over the ground, the canister's flight "
                          + p.magnitude.ToString("F1") + " m (" + Vector3d.Dot(p, up).ToString("F1") + " m up) to the pour's end, going " + vel.magnitude.ToString("F1") + " m/s then");
                return own;
            }
            catch (Exception e) { Debug.LogError("[SmokeLab] " + e); return null; }
        }

        /// <summary>
        /// (p146, Tune.ArmoryFires) A small window on the ground under a BD Armory fire on a part of a craft that stands still near
        /// the ground (Lab.ArmoryFire), where no window that takes sources holds it: as a launch cloud's (SmallAt, not marked a
        /// blast's), counted with the small windows, three at the most; but only where one is free, or the quietest of them has had
        /// nothing laid in it for Tune.ArmoryFireIdle seconds and goes for it. A fire never puts out a window in use: in a battle
        /// a dozen parts burn at once, and each new one would put out the last (null where none may be made).
        /// </summary>
        internal Window FireAt(CelestialBody body, Vector3d p, float reach = 0f)
        {
            try
            {
                var v = FlightGlobals.ActiveVessel;
                if (broken || S == null || !S.Enabled || S.Hold || body == null || !body.atmosphere || v == null || v.packed || v.mainBody != body) return null;
                if (Tune.SmallBlast <= 0.5f || S.Ny < 48) return null;
                var cam = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
                if (cam != null && Tune.ArmoryNear > 0f && ((Vector3d)cam.transform.position - p).magnitude > Tune.ArmoryNear) return null;
                double lat = body.GetLatitude(p, false), lon = body.GetLongitude(p, false);
                if (body.GetAltitude(p) - Math.Max(body.TerrainAltitude(lat, lon, true), 0.0) > Tune.ArmoryFireUp + 2.0) return null;
                Window quietest = null; int count = 0;
                foreach (var w in Windows)
                    if (w != Site && w != Chase && !IsOuter(w) && w.Sim.Nx < S.Nx && w.Retire < 0f) { count++; if (quietest == null || w.Quiet > quietest.Quiet) quietest = w; }
                if (count >= 3 && (quietest == null || quietest.Quiet < Tune.ArmoryFireIdle)) return null;
                // (p150, Tune.ArmoryFireCells: cells of the fire's width over so many, in quarter metres, from a quarter to a half of
                // the usual cell; one more outer window when finer than the small windows' half cell, so that its outermost is as large)
                float cell = 0f; int more = 0;
                if (Tune.ArmoryFireCells > 0f && reach > 0f)
                {
                    cell = Mathf.Clamp(Mathf.Round(2f * reach / Tune.ArmoryFireCells * 4f) / 4f, 0.25f * S.Cell, 0.5f * S.Cell);
                    if (cell < 0.5f * S.Cell - 1e-3f) more = 1;
                }
                var own = SmallAt(body, p, false, cell, more);
                // (p146b, Tune.ArmoryFireMix: mixed by the eddies its cells cannot hold, as a crash's fire windows and their outer windows are)
                if (own != null && Tune.ArmoryFireMix > 0.5f)
                {
                    own.Fire = true;
                    Window o = own, next;
                    for (int i = 0; i < 4 && outer.TryGetValue(o, out next); i++) { next.FireOuter = true; o = next; }
                }
                if (own != null) Debug.Log("[SmokeLab] fire window made: " + own.Sim.Nx + " cells of " + own.Sim.H.ToString("0.#") + " m, for a fire "
                                           + (body.GetAltitude(p) - Math.Max(body.TerrainAltitude(lat, lon, true), 0.0)).ToString("F0") + " m over the land or the sea");
                return own;
            }
            catch (Exception e) { Debug.LogError("[SmokeLab] " + e); return null; }
        }

        /// <summary>The ground under a vessel: the game's scenery if a ray finds it, or else the terrain height.</summary>
        static Vector3d GroundUnder(Vessel v)
        {
            Vector3d com = v.GetWorldPos3D();
            Vector3d up = (com - v.mainBody.position).normalized;
            RaycastHit hit;
            Vector3 from = v.CoM + (Vector3)up * 2f, down = -(Vector3)up;
            // ((session 615, 2026-12-28) over the sea, the sea: the ray goes through it. A rocket coming down at sea had its window placed over the sea bed, 561 m under it: open below,
            // so that its fireball hung through the water's face, and no window at all for the water it threw up)
            if (Physics.Raycast(from, down, out hit, 4000f, 1 << 15)) return OnSea(v.mainBody, (Vector3d)hit.point, v.latitude, v.longitude);
            double ground = Math.Max(v.terrainAltitude, 0.0);
            return v.mainBody.GetWorldSurfacePosition(v.latitude, v.longitude, ground);
        }

        void Setup(Window w)
        {
            w.Deluge = S.Deluge;
            w.Light.DrawPlumes = S.DrawFlame; w.Light.ShadowAmb = S.ShadowAmb;
            Windows.Add(w);
        }

        /// <summary>The first window: on the ground under the vessel if it is near the ground, around it if it is not.</summary>
        void Place(Vessel v, Vector3d focus)
        {
            var w = new Window(Kernels, v.mainBody, GroundUnder(v), S.Nx, S.Ny, S.Nz, S.Cell);
            w.OnPad = v.LandedOrSplashed && v.landedAt != null && v.landedAt.Contains("LaunchPad");
            w.Paved = Built(v.mainBody, v.GetWorldPos3D(), 0.25f * S.Ny * S.Cell);              // (p142b)
            float height = w.ToFrame(focus).y, box = w.Size.y;
            if (height > 0.6f * box)
            {
                w.Sim.Origin.y = Mathf.Max(0f, Mathf.Round((height - 0.75f * box) / S.Cell) * S.Cell);
                w.Sim.Ground = w.Sim.Origin.y <= 0f;
                w.UpdateFrame();
            }
            if (w.Sim.Ground && S.Terrain) { w.ScanGround(true); w.UpdateFrame(); }
            Setup(w);
            if (w.Sim.Ground) Site = w; else Chase = w;
            float wideX = w.Sim.Ground ? Tune.SiteWide : 1f, wideZ = wideX;
            if (w.Sim.Ground && wideX > 1f && Tune.SiteWideAxis > 0.5f) TrenchAxis(w, ref wideX, ref wideZ);
            MakeOuters(w, focus, w.Sim.Ground ? S.SiteLevels : S.ChaseLevels, wideX, wideZ);
            // One window's worth of volumes made now and set aside (Atlas.cs keeps them): a blast's window is then made
            // of them in the frame of the blast instead of asking the graphics card for some 210 MB there and then, which,
            // with the first lighting, froze the game for two seconds at the very moment of an explosion
            // (ksp/look.py lag, ksp/build/run_s31).
            if (S.Spare && !spared) { spared = true; new Window(Kernels, w, w.Sim.Origin).Release(); }
            Debug.Log("[SmokeLab] window placed: " + S.Nx + " x " + S.Ny + " x " + S.Nz + " cells of " + S.Cell + " m, "
                      + (!w.Sim.Ground ? "in the air" : w.OnPad ? "on the launch pad" : "on open ground")
                      + ", air " + w.Sim.RhoAmb.ToString("F3") + " kg/m3 at " + w.Sim.TAmb.ToString("F0") + " K");
        }

        /// <summary>
        /// The outer window of a window: the same number of cells (or for a standing window's first, p81, more across the
        /// ground), each twice the size, around it. It has no sources of its own; every frame it takes the finer windows'
        /// smoke where they lie inside it, and carries on what leaves them.
        /// </summary>
        /// <summary>(p113) A blast's window and its outer windows marked as such (Window.ForBlast).</summary>
        void MarkBlast(Window own)
        {
            own.ForBlast = true;
            Window o = own, next;
            for (int i = 0; i < 4 && outer.TryGetValue(o, out next); i++) { next.ForBlast = true; o = next; }
        }

        void MakeOuters(Window inner, Vector3d focus, int levels, float wide = 1f, float wideZ = -1f, Blast b = null)
        {
            if (!S.Outer) return;
            // (wide: the first outer window has so many times the cells along x, and wideZ along z (wide if not given),
            // p81 Tune.SiteWide, p84 Tune.SiteWideAxis; the ones round it have the innermost window's)
            if (wideZ < 0f) wideZ = wide;
            int nx = inner.Sim.Nx, ny = inner.Sim.Ny, nz = inner.Sim.Nz;
            for (int i = 0; i < levels && inner.Sim.H * 2f <= 64f; i++)
            {
                float fx = i == 0 && wide > 1f ? wide : 1f, fz = i == 0 && wideZ > 1f ? wideZ : 1f;
                int wx = fx > 1f ? Mathf.Max(nx, Mathf.RoundToInt(nx * fx / 16f) * 16) : nx, wz = fz > 1f ? Mathf.Max(nz, Mathf.RoundToInt(nz * fz / 16f) * 16) : nz;
                inner = MakeOuter(inner, focus, wx, ny, wz, b == null || Tune.BlastFollow < 0.5f ? 0.75f : Mathf.Clamp(Tune.BlastUnder - GoesUp(b) / (ny * inner.Sim.H * 2f), 0.15f, 0.75f));
            }
        }

        /// <summary>
        /// p84 (Tune.SiteWideAxis): a pad's flame trench sends its jets out one way, so the standing window's first outer
        /// window is widened only along the line the pad's vents (the trench's ends, Sources.PadVents) lie on: at the
        /// space centre's pad north and south, z (its jet out to 190 m by 29 s, x within 21 m: METHOD.md, after session
        /// 174). Where no vent is known within 100 m, or they lie along neither axis, or the window is not on a pad, it is
        /// not widened at all (p88b: until then both ways, as p81, which off the pad was four times the cells for a jet
        /// that is not there).
        /// </summary>
        void TrenchAxis(Window w, ref float wideX, ref float wideZ)
        {
            if (!w.OnPad) { wideX = wideZ = 1f; return; }
            Sources.FindPadVents();          // (p91: not yet found at the first launch of a game, placed before ignition)
            Vector3 mid = w.Sim.Origin + 0.5f * w.Size;
            float ax = 0f, az = 0f; int n = 0;
            foreach (var t in Sources.PadVents)
            {
                if (t == null) continue;
                Vector3 d = w.ToFrame(t.position) - mid;
                if (Mathf.Abs(d.x) > 100f || Mathf.Abs(d.z) > 100f) continue;
                ax += Mathf.Abs(d.x); az += Mathf.Abs(d.z); n++;
            }
            if (az > 2f * ax && n > 0) wideX = 1f;
            else if (ax > 2f * az && n > 0) wideZ = 1f;
            else wideX = wideZ = 1f;
            Debug.Log("[SmokeLab] the pad's trench: " + n + " vents, " + ax.ToString("F0") + " m across x and " + az.ToString("F0")
                      + " m across z in all; its first outer window widened " + wideX.ToString("0.##") + " times along x, " + wideZ.ToString("0.##") + " along z");
        }

        Window MakeOuter(Window inner, Vector3d focus, int nx, int ny, int nz, float under = 0.75f)
        {
            float h2 = inner.Sim.H * 2f;
            Vector3 size2 = new Vector3(nx, ny, nz) * h2, o = inner.Sim.Origin + 0.5f * inner.Size - 0.5f * size2;
            if (inner.Sim.Ground) o.y = inner.Sim.FloorY;
            else o.y = Mathf.Max(inner.Sim.FloorY, inner.ToFrame(focus).y - under * size2.y);
            o = new Vector3(Mathf.Round(o.x / h2) * h2, Mathf.Round(o.y / h2) * h2, Mathf.Round(o.z / h2) * h2);
            if (inner.Sim.Ground) o.y = inner.Sim.FloorY;
            return NewOuter(inner, o, nx, ny, nz);
        }

        /// <summary>An outer window round a window, its low corner at <paramref name="o"/> (MakeOuter; p83 PartOuters).</summary>
        Window NewOuter(Window inner, Vector3 o, int nx, int ny, int nz)
        {
            var w = new Window(Kernels, inner, o, 2, nx, ny, nz);
            w.Feeds = false;
            w.Level = inner.Level + 1; w.Phase = Windows.Count;
            // (p232, Tune.GroundCoarse: every outer window on the ground looks for its ground, whatever its cells, and lowers
            // its floor to the lowest of it, as the window it is round did; 0: cells up to 8 m only, and no lowering)
            if (w.Sim.Ground && S.Terrain && Tune.GroundCoarse > 0.5f) { w.ScanGround(true); w.UpdateFrame(); }
            else if (w.Sim.Ground && S.Terrain && w.Sim.H <= 8f) w.ScanGround(false);
            Setup(w);
            outer[inner] = w;
            return w;
        }

        /// <summary>Whether a window is one of the outer windows around another, at any remove.</summary>
        bool Around(Window w, Window inner)
        {
            Window o;
            for (int i = 0; i < 8 && inner != null && outer.TryGetValue(inner, out o); i++) { if (o == w) return true; inner = o; }
            return false;
        }

        /// <summary>p83: an outer window the follower shares with the standing window (Tune.ShareOuters).</summary>
        bool Shared(Window w) { return Site != null && Chase != null && w != Site && w != Chase && Around(w, Site) && Around(w, Chase); }

        /// <summary>How many outer windows a window has, one round the other.</summary>
        int ChainLength(Window w)
        {
            int n = 0; Window o;
            while (n < 8 && outer.TryGetValue(w, out o) && Windows.Contains(o)) { n++; w = o; }
            return n;
        }

        /// <summary>
        /// p83 (Tune.ShareOuters): the follower's outer windows are the standing window's own, shared, until one of them
        /// would have to move with the follower, now or at <paramref name="ahead"/> (where the vessel will be in
        /// Tune.ShareLead seconds). That one, and any finer one still shared, is then copied into a window of the
        /// follower's own in the same place (as many cells as the window inside it, round the shared one's middle across:
        /// the box the follower's own was made in before, from which Follow moves it as it moved that one), which
        /// follows the vessel from then on while the standing window keeps its own. Its light starts from nothing:
        /// until Tune.FollowerSettle seconds old it is drawn after the standing one's and never in its place by depth
        /// (Rank, Window.Parted), and the lead lets that pass before it moves. Until then the follower's outer windows
        /// were made at once in the very boxes of the standing window's, held only a copy of their smoke (taken over
        /// every frame, the standing one's being the one drawn) and were stepped and lit for nothing until they first
        /// climbed: ksp/build/run_s174, sh_m2, the follower made 13.2 s after ignition, its 7 m outer window first moved
        /// at 16.4 s and its 14 m one at 20.5 s, each about 1.2 ms of the frame's 16 or so of smoke work.
        /// </summary>
        void PartOuters(Vector3d focus, Vector3d ahead)
        {
            shareChain.Clear();
            Window w = Chase, o;
            for (int i = 0; i < 8 && outer.TryGetValue(w, out o); i++) { shareChain.Add(o); w = o; }
            int last = -1;
            for (int i = 0; i < shareChain.Count; i++)
                if (Shared(shareChain[i]) && (shareChain[i].WouldFollow(focus) || shareChain[i].WouldFollow(ahead))) last = i;
            if (last < 0) return;
            Window inner = Chase;
            for (int i = 0; i <= last; i++)
            {
                var x = shareChain[i];
                if (!Shared(x)) { inner = x; continue; }
                int nx = inner.Sim.Nx, ny = inner.Sim.Ny, nz = inner.Sim.Nz;
                float h2 = x.Sim.H;
                // (round the shared window's middle, not the follower's: centred on a follower that had moved across, the
                // copy would stand out past the shared window's side and start empty there, where the coarser window
                // holds the smoke, and be drawn over it as the finer)
                Vector3 c = x.Sim.Origin + 0.5f * x.Size - 0.5f * new Vector3(nx, ny, nz) * h2;
                var y = NewOuter(inner, new Vector3(Mathf.Round(c.x / h2) * h2, x.Sim.Origin.y, Mathf.Round(c.z / h2) * h2), nx, ny, nz);
                y.Parted = true;
                y.TakeFrom(x);
                if (i + 1 < shareChain.Count) outer[y] = shareChain[i + 1];
                inner = y;
                happened += "a shared outer window parted; ";
                Debug.Log("[SmokeLab] the follower's " + h2.ToString("0.#") + " m outer window parted from the standing window's, the vessel "
                          + Chase.ToFrame(focus).y.ToString("F0") + " m up");
            }
        }
        readonly List<Window> shareChain = new List<Window>();
        readonly List<Window> padChain = new List<Window>();        // (p164c) the standing window and its outer windows, Tune.PadMix

        /// <summary>
        /// The game draws an explosion as flat sprites. Where a simulated blast has just gone off, those sprites are
        /// switched off (the particle systems' renderers only: the sound plays, and explosions of parts with no
        /// propellant, which get no simulated blast, are left as they are).
        /// </summary>
        readonly Dictionary<FXObject, int> stockDone = new Dictionary<FXObject, int>();
        void HideStockBlasts()
        {
            if (!S.HideStockExplosions || stockBlasts == null) return;
            bool any = false;
            foreach (var b in Blasts) if (b.Age < 1.5f) { any = true; break; }
            if (!any) { if (stockDone.Count > 0) stockDone.Clear(); return; }
            if (monger == null) monger = FindObjectOfType<FXMonger>();
            if (monger == null) return;
            var list = stockBlasts.GetValue(monger) as List<FXObject>;
            if (list == null) return;
            foreach (var fx in list)
            {
                // ((session 614) hidden in five frames running: it stays so. Each part's effect asked after in every frame of a blast's first second and a half was the dearest thing in some)
                int times;
                if (fx == null || stockDone.TryGetValue(fx, out times) && times >= 5 || fx.effectObj == null) continue;
                Vector3d p = fx.effectObj.transform.position;
                foreach (var b in Blasts)
                {
                    if (b.Age >= 1.5f || (b.World - p).magnitude > Mathf.Max(30f, 2f * b.Radius)) continue;
                    foreach (var ps in fx.systems)
                    {
                        if (ps == null) continue;
                        var r = ps.GetComponent<ParticleSystemRenderer>();
                        if (r != null && r.enabled) r.enabled = false;
                    }
                    stockDone.TryGetValue(fx, out times); stockDone[fx] = times + 1;
                    break;
                }
            }
        }

        /// <summary>Whether a point is inside a blast's own window (which then does the work of the standing window there).</summary>
        /// <summary>
        /// Whether a blast's own window (or its fire's) stands within a standing window's reach of a place, for as long as
        /// that window is kept. No standing window is placed there then. Windows on different frames never take each
        /// other's smoke, and the picture draws each point from the finest window that holds it: a standing window
        /// placed on the pad six seconds after a crash there, 2 m cells and empty, hid the blast's column in its whole
        /// box, 128 m of sky, until a finer window still was made for the blast's fire (ksp/build/run_s114, v_crash3,
        /// 20 to 26 s). InBlast alone asks only whether the place itself lies in such a window.
        /// </summary>
        bool BlastNear(Vector3d p)
        {
            float reach = 0.5f * S.Nx * S.Cell;
            foreach (var w in Windows) if (w != Site && w != Chase && w.Feeds && w.Distance(p) <= reach) return true;
            return false;
        }

        bool InBlast(Vector3d p)
        {
            foreach (var w in Windows) if (w != Site && w != Chase && w.Feeds && w.Distance(p) <= 0f) return true;
            return false;
        }

        bool IsOuter(Window w) { foreach (var kv in outer) if (kv.Value == w) return true; return false; }

        /// <summary>
        /// Which window simulates a blast: one that holds it with room for its fireball to grow and lift, or else a
        /// window of its own, with cells sized so that the fireball has that room.
        /// </summary>
        bool spared;

        void Assign(Blast b)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            AssignWindows(b);
            Throw(b);
            ThrowEarth(b);                                                         // (p225)
            if (clock.Elapsed.TotalMilliseconds > 5.0) Debug.Log("[SmokeLab] a blast's windows took " + clock.Elapsed.TotalMilliseconds.ToString("F0") + " ms to make");
        }

        /// <summary>
        /// p126 (Tune.BlastCarry): how far on a blast's own window stands, along the way the wreck went over the ground: half
        /// of where its puff is at 20 s (Blast.PuffWent; nothing going down, as on the ground), at most so far that 0.6 of the
        /// fireball's width <paramref name="d"/> is still behind the blast in a window <paramref name="width"/> wide.
        /// Nothing under 5 m/s over the ground.
        /// </summary>
        Vector3d CarryShift(Blast b, Vector3d up, float width, float d)
        {
            double vy = Vector3d.Dot(b.Drift, up);
            Vector3d flat = b.Drift - up * vy;
            float vh = (float)flat.magnitude, V = Mathf.Sqrt(vh * vh + (float)(Math.Max(vy, 0.0) * Math.Max(vy, 0.0))), u;
            if (vh < 5f) return Vector3d.zero;
            double pk = b.Body.GetPressure(Math.Max(b.Alt, 0.0)), T = Math.Max(b.Body.GetTemperature(Math.Max(b.Alt, 0.0)), 60.0);
            float rho = (float)Math.Max(b.Body.GetDensity(pk, T), 1e-3);
            float shift = Mathf.Min(0.5f * b.PuffWent(V, rho, 20f, out u) * vh / V, 0.5f * width - 0.6f * d);
            return shift > 0f ? flat * (shift / vh) : Vector3d.zero;
        }

        /// <summary>(session 632) How far up a blast's puff goes in 20 s by the wreck's own speed, down where it was falling (Blast.PuffWent).</summary>
        static float GoesUp(Blast b)
        {
            float v = (float)b.Drift.magnitude, u;
            if (Tune.BlastCarry < 0.5f || v < 5f) return 0f;
            double alt = Math.Max(b.Alt, 0.0);
            float rho = (float)Math.Max(b.Body.GetDensity(b.Body.GetPressure(alt), Math.Max(b.Body.GetTemperature(alt), 60.0)), 1e-3);
            return b.PuffWent(v, rho, 20f, out u) * (float)(Vector3d.Dot(b.Drift, (b.World - b.Body.position).normalized) / v);
        }

        /// <summary>
        /// (p135) Whether the middle of window <paramref name="w"/>'s smoke (the box it lay in at the last look; its middle where it
        /// holds none) is inside window <paramref name="own"/>'s box. Windows near each other have their axes alike (as
        /// AssignWindows' orphans are measured).
        /// </summary>
        static bool SmokeIn(Window own, Window w)
        {
            Vector3 c = own.ToWin(w.CornerWorld) + Vector3.Scale(0.5f * (w.Light.BoundsLo + w.Light.BoundsHi), w.Size), s = own.Size;
            return c.x >= 0f && c.y >= 0f && c.z >= 0f && c.x <= s.x && c.y <= s.y && c.z <= s.z;
        }

        /// <summary>
        /// (session 613, 2026-12-28, Tune.BlastInNest) Whether a blast is taken by a coarser window of the nest that stands there already. One of its
        /// own, with cells for its fireball, took the place of every finer one where it stood: a rocket blown up over the launch pad had the pad's 2, 4
        /// and 8 m windows thrown away for its own of 4.5 and 9 m, and within three frames the launch's cloud was blurred and the dust rolling out
        /// round the pad was gone (ksp/build/seams/a_haze.jpg). But the nest's own 4 m window had room for that ball. So where an
        /// outer window of a nest on the ground has room for the ball to grow and lift (Tune.BlastNestRoom of its width each way, the ball's own width
        /// inside its sides and over it) in cells no more than BlastInNest times those it would get, that one is the blast's window from here on, as if
        /// made for it, with all it holds; nothing is made or thrown away. The finer windows inside it that the ball would come to go over to it
        /// (GoOver): one ball in two windows, each with nothing for a pressure at its open faces, was two half balls, each blowing up by itself, with
        /// a brim squeezed out where they met (ksp/build/seams/cd_1.jpg, those it does not reach stay).
        /// </summary>
        bool InNest(Blast b, Vector3d p, float d, float h, float coarser = 1f)
        {
            Window owner = null;
            foreach (var o in Windows)
            {
                if (o.Feeds || !o.Sim.Ground || o.Retire >= 0f || o.NukeOf != null || o.Body != b.Body || fires.ContainsKey(o) || !IsOuter(o)) continue;
                if (o.Sim.H > Tune.BlastInNest * coarser * h || owner != null && o.Sim.H >= owner.Sim.H) continue;
                Vector3 c = o.ToWin(p), s = o.Size;
                if (Mathf.Min(s.x, Mathf.Min(s.y, s.z)) < Tune.BlastNestRoom * d) continue;
                if (c.x < 0.75f * d || c.z < 0.75f * d || c.x > s.x - 0.75f * d || c.z > s.z - 0.75f * d || c.y > s.y - d || c.y < -2f * o.Sim.H) continue;
                owner = o;
            }
            if (owner == null) return false;
            var go = new List<Window>();
            foreach (var f in Windows)
            {
                if (f == owner || f.Sim.H >= owner.Sim.H || f.Going || !f.SameFrame(owner) || !Around(owner, f)) continue;
                // (the ball at its widest and as far again up, and the ring of dust it lifts)
                Vector3 c = f.ToWin(p), s = f.Size; float r = 0.7f * d;
                if (c.x > -r && c.z > -r && c.x < s.x + r && c.z < s.z + r && c.y > -1.7f * d && c.y < s.y + r) go.Add(f);
            }
            var said = new StringBuilder();
            foreach (var f in go)
            {
                if (f.OnPad) owner.OnPad = true;                 // (a blast on the launch pad stands on concrete too; p142b and on the runway)
                if (f.Paved) owner.Paved = true;
                foreach (var x in Blasts) if (x.Owner == f) GoesOn(x, owner);
                said.Append(said.Length > 0 ? ", " : "").Append(f.Sim.H.ToString("0.#")).Append(" m");
                bool standing = f == Site;
                GoOver(f, Tune.GoOver);
                if (standing) stood = owner;
            }
            owner.Feeds = true; owner.Quiet = 0f; owner.Asleep = false;
            b.Owner = owner;
            OutOfTheWay(owner, p, d); ComesFirst(owner, p, d);
            MarkBlast(owner);
            int level = 0;
            Window up = owner;
            for (int i = 0; i < 5 && up != null; i++) { up.Level = level++; Window o2; up = outer.TryGetValue(up, out o2) ? o2 : null; }
            happened += "blast in the nest there; ";
            Debug.Log("[SmokeLab] blast of " + b.Mass.ToString("F0") + " kg takes the " + owner.Sim.H.ToString("0.#") + " m window that stands there, not one of its own of " + h.ToString("0.#") + " m (fireball about "
                      + d.ToString("F0") + " m)" + (go.Count > 0 ? "; inside it " + said + " go over to it" : "") + ", the wreck going " + b.Drift.magnitude.ToString("F0") + " m/s");
            return true;
        }

        /// <summary>
        /// (session 615, Window.Before) The window that holds a new fireball comes before every outer window of another nest that the ball comes to, however fine that
        /// one's cells are. A shuttle that blew up 280 m over its pad: its 6 m window held a ball 111 m across, the pad's 4 m outer window, 256 m high, was drawn in
        /// front of it, and the ball was cut off level at that one's top (ksp/build/reel/sh1.jpg). One with sources of its own stays in front: it lays what of the ball
        /// reaches into it itself (Window.Lent).
        /// </summary>
        void ComesFirst(Window owner, Vector3d p, float d)
        {
            if (Tune.BlastFirst < 0.5f) return;
            foreach (var f in Windows)
            {
                if (f == owner || f.Feeds || f.Body != owner.Body || f.SameFrame(owner) || f.Counts >= owner.Counts || f.NukeOf != null || !IsOuter(f)) continue;
                Vector3 c = f.ToWin(p), s = f.Size; float r = 0.7f * d;
                if (c.x > -r && c.z > -r && c.x < s.x + r && c.z < s.z + r && c.y > -1.7f * d && c.y < s.y + r)
                {
                    owner.Before = 0.99f * f.Counts;
                    Debug.Log("[SmokeLab] a blast's " + owner.Sim.H.ToString("0.#") + " m window (#" + owner.Serial + ") comes before another nest's outer one of " + f.Sim.H.ToString("0.#") + " m (#" + f.Serial + "), which its fireball of " + d.ToString("F0") + " m comes to");
                }
            }
        }

        /// <summary>(session 615) Finer windows that are on their way out (GoOver: up to eight seconds of it) and that a new fireball comes to are gone at
        /// once: they are drawn in the place of the window that holds it, and do not hold it themselves.</summary>
        void OutOfTheWay(Window owner, Vector3d p, float d)
        {
            foreach (var f in Windows)
            {
                if (f == owner || !f.Going || f.Sim.H >= owner.Sim.H || f.Body != owner.Body) continue;
                Vector3 c = f.ToWin(p), s = f.Size; float r = 0.7f * d;
                if (c.x > -r && c.z > -r && c.x < s.x + r && c.z < s.z + r && c.y > -1.7f * d && c.y < s.y + r) f.Retire = Mathf.Min(f.Retire, 0.02f);
            }
        }

        /// <summary>(session 613) Whether a fireball so wide would lie inside a window's sides; and whether it has room to lift under its top.</summary>
        static bool Within(Window w, Vector3d p, float d)
        {
            Vector3 c = w.ToWin(p), s = w.Size; float r = Tune.BlastFits * d;
            return c.x >= r && c.z >= r && c.x <= s.x - r && c.z <= s.z - r;
        }
        static bool Under(Window w, Vector3d p, float d) { return w.ToWin(p).y <= w.Size.y - 1.2f * d; }

        /// <summary>(session 613) A blast goes on in another window, which holds its fire from here on. The light its fire sends into the scene, as last
        /// measured where it was, goes with it until that window's own measure is back, some frames later (Lights.cs): the ground round a rocket
        /// going up went dark for four frames in the middle of its fireball.</summary>
        static void GoesOn(Blast b, Window to) { var from = b.Owner; b.Owner = to; GlowOver(from, to); }

        static void GlowOver(Window from, Window to)
        {
            if (from == null || to == null || from == to || from.Light == null || to.Light == null) return;
            var a = from.Light; var t = to.Light; int now = Time.frameCount;
            if (a.GlowGot < 0 || now - a.GlowGot > 45) return;
            if (t.GlowGot >= 0 && now - t.GlowGot <= 45 && t.Glow.sqrMagnitude >= a.Glow.sqrMagnitude) return;
            t.Glow = a.Glow; t.GlowMean = a.GlowMean; t.GlowDown = a.GlowDown; t.GlowSlope = a.GlowSlope; t.GlowSide = a.GlowSide; t.GlowUp = a.GlowUp;
            t.GlowAt = to.ToWin(from.WinToWorld(a.GlowAt)); t.GlowGot = a.GlowGot; t.GlowShown = a.GlowShown; t.GlowShownWays = a.GlowShownWays; t.GlowShownAt = a.GlowShownAt;
            t.GlowPlace = to.ToWin(from.WinToWorld(a.GlowPlace));
        }

        /// <summary>(session 613) A window goes over to the coarser one around it, which holds its smoke, within so many seconds (Window.Going). It is
        /// no longer the standing window or the follower, and no window takes its smoke from it any more. One with none around it thins out where it
        /// stands. (Retired alone, a window is neither stepped nor lit any more: it stood there frozen and was gone in a frame.)</summary>
        void GoOver(Window f, float seconds, bool level = false)
        {
            Window over;
            f.Going = true; f.Thins = !outer.TryGetValue(f, out over) || !Windows.Contains(over);
            f.Retire = f.RetireSpan = Mathf.Max(seconds, 0.02f);
            if (!level) f.Level = 0;
            if (Site == f) Site = null;
            if (Chase == f) Chase = null;
        }

        void AssignWindows(Blast b)
        {
            float d = b.FireballDiameter;
            Vector3d p = b.World;
            Window room = null;
            foreach (var w in Windows)
                if (w.Feeds && !w.Going && w.Body == b.Body && (w.Distance(p) <= 0f || w.Sim.Ground && Stands(w, p)) && w.Size.y >= 2.2f * d && w.Size.x >= 2.2f * d && w.Size.z >= 2.2f * d
                    && (room == null || w.Sim.H < room.Sim.H)) room = w;
            float h = Mathf.Max(S.Cell, Mathf.Ceil(2.6f * d / S.Ny * 2f) / 2f);
            // ((session 613, Tune.BlastFits) and the ball inside the standing window: one 55 m wide, 4 m from its side, blew up in it alone, and what
            // of it lay past the side stood there as a flat upright slab, ksp/build/seams/h_close.jpg. Beside it, it gets one of its own; over its top,
            // the next window of the nest, a coarser one too: a rocket torn apart up there has its larger blasts still to come, and with a nest for
            // each the launch's went. Another blast's window takes them as it is.)
            if (room != null && (room == Site || room == Chase) && Tune.BlastFits > 0f)
            {
                bool beside = !Within(room, p, d);
                if (beside || !Under(room, p, d))
                {
                    if (Tune.BlastInNest > 0f && InNest(b, p, d, h, beside ? 1f : 1.65f)) return;
                    if (beside) room = null;
                }
            }
            if (room != null)
            {
                if (fires.ContainsKey(room)) Coarsen(room);        // (a blast in a window whose ground fire has finer windows: they go first)
                b.Owner = room;
                OutOfTheWay(room, p, d); ComesFirst(room, p, d);
                return;
            }
            if (Tune.BlastInNest > 0f && InNest(b, p, d, h)) return;
            // A small blast gets a small window: half as many cells each way, each of half the size, where its fireball has
            // room in that (under some 37 kg of propellant at the high preset: a ball 12 m across in a box of 32 m). An
            // eighth of the memory and of the work of a full one, and finer for it; its outer window, of the usual cell,
            // carries its cloud on. (Not at the low preset, whose windows are 32 cells already.)
            int nx = S.Nx, ny = S.Ny, nz = S.Nz;
            bool small = Tune.SmallBlast > 0.5f && S.Ny >= 48 && 2.6f * d <= 0.25f * S.Ny * S.Cell;
            if (small) { nx /= 2; ny /= 2; nz /= 2; h = 0.5f * S.Cell; }
            // (session 630: and one the card has no room for in the usual number of cells gets half as many each way, twice as large: the same box, an eighth of the memory)
            else if (S.Ny >= 48 && !CardHolds((long)nx * ny * nz * (1 + S.BlastLevels)))
            {
                nx /= 2; ny /= 2; nz /= 2; h *= 2f; small = true;
                Debug.Log("[SmokeLab] the card has " + RoomOnCard() + " MB left: this blast's windows in half as many cells each way");
            }
            Vector3d up = (p - b.Body.position).normalized;
            // (p126, Tune.BlastCarry: a blast whose fireball carries the wreck's speed gets its window further on along the way
            // the wreck went over the ground, by half of where its puff is at 20 s, 0.6 of the fireball's width kept behind it)
            Vector3d at = p, on = Vector3d.zero;
            double atLat = b.Lat, atLon = b.Lon;
            if (Tune.BlastCarry > 0.5f) { on = CarryShift(b, up, nx * h, d); at = p + on; atLat = b.Body.GetLatitude(at, false); atLon = b.Body.GetLongitude(at, false); }
            RaycastHit hit;
            Vector3d ground = Physics.Raycast((Vector3)(at + up * 2.0), -(Vector3)up, out hit, 4000f, 1 << 15)
                ? (Vector3d)hit.point : b.Body.GetWorldSurfacePosition(atLat, atLon, Math.Max(b.Body.TerrainAltitude(atLat, atLon, true), 0.0));
            ground = OnSea(b.Body, ground, atLat, atLon);                                    // (p169e)
            var own = new Window(Kernels, b.Body, ground, nx, ny, nz, h);
            float height = own.ToFrame(p).y, box = own.Size.y;
            // ((session 632) with more room the way the wreck was falling or climbing: its puff goes on that way first)
            float below = Tune.BlastFollow < 0.5f ? 0.4f : Mathf.Clamp(0.4f - GoesUp(b) / box, 0.2f, 0.7f);
            if (height > Mathf.Max(0.5f, below) * box)
            {
                own.Sim.Origin.y = Mathf.Round((height - below * box) / h) * h;
                own.Sim.Ground = false;
                own.UpdateFrame();
            }
            // Its floor on the lowest ground under it, as a rocket's standing window's is (since 2026-11-24). A launch pad
            // stands on a mound some ten metres high: with the floor at the pad's own height the ground round the mound was
            // under the window, smoke ran out over it on an imaginary floor, and whatever happened down there (the pad's
            // tanks coming down, a piece landing) was outside the window and got a window of its own, drawn in this one's
            // place where they met (ksp/build/run_s51, mpad2: thirteen windows).
            // (Tune.BlastSink, off for now: on a floor of solid cells the ground fire burns far cooler, the solver's own fault,
            // see Tune. Without it a place up to two cells under the floor is still this window's: Stands.)
            if (Tune.BlastSink > 0.5f && own.Sim.Ground && S.Terrain && (Tune.GroundCoarse > 0.5f || own.Sim.H <= 8f)) { own.ScanGround(true); own.UpdateFrame(); }
            // A blast this size takes over the scene around it: finer windows inside its window would otherwise be drawn in
            // place of the fireball where they are (each point is drawn from the finest window that holds it).
            // It takes their smoke with it (coarsest first, so the finest has the last word), then they go.
            // (p135, Tune.BlastKeepApart: only those whose smoke is mostly in this window, the middle of the box it lay in at
            // the last look inside this one's box; another blast's window beside this one stays, with its outer windows)
            var gone = new List<Window>();
            foreach (var w in Windows)
                if (w.Body == b.Body && w.Sim.H < h && own.Distance(w.CornerWorld) < 0.5f * own.Size.x && (Tune.BlastKeepApart < 0.5f || SmokeIn(own, w)) && w.NukeOf == null) gone.Add(w);
            gone.Sort((x, y) => y.Sim.H.CompareTo(x.Sim.H));
            // (p95, Tune.NestInherit: and with them every other window it meets, of whatever frame and cells, the coarsest
            // first; the finer ones that go have the last word, as before. A blast made where another blast's coarser
            // window already held a cloud showed a box of clear air in it: TakeOthers. Here, before any of them goes.)
            // (TakeOthers passes over windows of its own frame: one of those that go, should there be one, last, as before)
            if (Tune.NestInherit > 0.5f) { TakeOthers(own, null); foreach (var w in gone) if (w.SameFrame(own)) own.Adopt(w); }
            else foreach (var w in gone) own.Adopt(w);
            foreach (var w in gone) { if (w.OnPad) own.OnPad = true; if (w.Paved) own.Paved = true; }   // (a blast on the launch pad stands on concrete too; p142b and on the runway)
            // (and the outer windows of an earlier blast's window that goes, coarser than this one or not: they hold a copy
            // of the same smoke, which would live on beside this window's and show wherever this window does not reach.
            // A rocket's own outer windows stay: they hold its trail.)
            var theirs = new List<Window>();
            foreach (var w in gone)
            {
                Window o;
                if (w != Site && w != Chase && !IsOuter(w) && !IsFire(w) && outer.TryGetValue(w, out o) && !gone.Contains(o) && !theirs.Contains(o)) theirs.Add(o);
            }
            for (int i = 0; i < theirs.Count; i++) { Window o; if (outer.TryGetValue(theirs[i], out o) && !gone.Contains(o) && !theirs.Contains(o)) theirs.Add(o); }
            // (the outer windows of those that go which are left: looked at again below, once this blast has its own)
            var left = new List<Window>();
            foreach (var w in gone)
            {
                Window o = w, next;
                for (int i = 0; i < 4 && outer.TryGetValue(o, out next); i++)
                {
                    o = next;
                    if (!gone.Contains(o) && !theirs.Contains(o) && !left.Contains(o)) left.Add(o);
                }
            }
            foreach (var w in gone) { GlowOver(w, own); Drop(w); }
            foreach (var w in theirs) if (Windows.Contains(w)) Drop(w);
            // at most two such windows at once (and, counted apart, three small ones): the one quiet longest goes
            Window oldest = null; int count = 0;
            foreach (var w in Windows)
                if (w != Site && w != Chase && !IsOuter(w) && (w.Sim.Nx < S.Nx) == small && w.Retire < 0f && w.NukeOf == null) { count++; if (oldest == null || w.Quiet > oldest.Quiet) oldest = w; }
            if (count >= (small ? 3 : 2) && oldest != null) { if (small) GoOver(oldest, 2f); else Drop(oldest); }
            Setup(own);
            b.Owner = own;
            MakeOuters(own, p, S.BlastLevels, 1f, -1f, b);
            ComesFirst(own, p, d);
            MarkBlast(own);                                                          // (p113)
            // (p95: its outer windows too, each from every window of another frame it meets, coming into the picture over
            // 2.5 s; the window itself took them above, before the windows it replaced went. Before the rocket's outer
            // windows left on the ground are taken over below, so that they, finer, have the last word.)
            if (Tune.NestInherit > 0.5f)
            {
                var nestIn = new List<Window> { own };
                Window nq;
                for (int i = 0; i < 4 && outer.TryGetValue(nestIn[nestIn.Count - 1], out nq); i++) nestIn.Add(nq);
                for (int i = 1; i < nestIn.Count; i++) if (TakeOthers(nestIn[i], nestIn) > 0) nestIn[i].FadeIn = Tune.FadeInTime;
            }
            else if (small) Inherit(own, p);
            // A rocket's outer window on the ground left by the windows this blast took: where one of this blast's own
            // outer windows, with cells no more than twice as coarse, holds the whole of it, it held a second copy of the
            // same smoke, no longer fed from inside, stepped and lit every frame and drawn at the rim (a rocket
            // destroyed on the pad: the standing window's 8 m outer window with 500 kg of the launch's white smoke,
            // ksp/build/run_s125). Its smoke and wind go to this blast's outer windows no finer than itself, and it
            // goes. (A blast's cells go by its fireball, 6.5 and 13 m there: asked for the same cells, none had.
            // In the air a rocket's outer windows stay: they hold its trail, in cells a blast's would coarsen.)
            // (p112, Tune.OrphanAny: and every window on the ground of another frame left with nothing inside it that this
            // blast's windows meet, whatever left it so: an earlier blast's windows too fine to take it, say. Those only by a
            // window of the same cells: an earlier blast's own finer window is not coarsened away.)
            var anyLeft = new List<Window>();
            if (Tune.OrphanOuter > 0.5f && Tune.OrphanAny > 0.5f)
                foreach (var x in Windows)
                {
                    if (x == own || x == Site || x == Chase || left.Contains(x) || x.Body != own.Body || !x.Sim.Ground || x.SameFrame(own) || x.NukeOf != null) continue;
                    if (IsOuter(x) || IsFire(x) || !Meets(own, x) && !MeetsNest(own, x)) continue;
                    left.Add(x); anyLeft.Add(x);
                }
            if (Tune.OrphanOuter > 0.5f && left.Count > 0)
            {
                var nest = new List<Window>(); Window n2 = own, n3;
                for (int i = 0; i < 4 && outer.TryGetValue(n2, out n3); i++) { nest.Add(n3); n2 = n3; }
                left.Sort((x, y) => y.Sim.H.CompareTo(x.Sim.H));
                foreach (var o in left)
                {
                    if (!Windows.Contains(o) || o.Body != own.Body || !o.Sim.Ground) continue;
                    bool same = false;
                    foreach (var m in nest)
                    {
                        if (m.Sim.H > 2.01f * o.Sim.H || m.Sim.H < 0.99f * o.Sim.H) continue;
                        if (anyLeft.Contains(o) && m.Sim.H > 1.01f * o.Sim.H) continue;        // (p112)
                        Vector3 lo = m.ToWin(o.CornerWorld), hi = lo + o.Size, ms = m.Size;
                        // (p112b, Tune.OrphanSmoke: the box its smoke lay in at the last look, a coarse cell to spare all
                        // round, not the whole of its box: an 8 m window 8.2 m higher than the blast's was left by 0.2 m)
                        if (Tune.OrphanSmoke > 0.5f) { Vector3 c0 = lo; lo = c0 + Vector3.Scale(o.Light.BoundsLo, o.Size); hi = c0 + Vector3.Scale(o.Light.BoundsHi, o.Size); }
                        float slack = m.Sim.H;
                        if (lo.x >= -slack && lo.y >= -slack && lo.z >= -slack && hi.x <= ms.x + slack && hi.y <= ms.y + slack && hi.z <= ms.z + slack) same = true;
                    }
                    if (!same) continue;
                    Window took = null;
                    for (int i = nest.Count - 1; i >= 0; i--)
                        if (nest[i].Sim.H >= 0.99f * o.Sim.H) { nest[i].Adopt(o); took = nest[i]; }
                    // (p112: a blast whose own window it was goes on in the finest that took it; Drop would end it)
                    if (took != null && Tune.OrphanAny > 0.5f) foreach (var ob in Blasts) if (ob.Owner == o) GoesOn(ob, took);
                    Debug.Log("[SmokeLab] the blast's outer windows take over a " + o.Sim.H.ToString("0.#") + " m outer window left by the windows it took (#" + o.Serial + ")");
                    Drop(o);
                }
            }
            happened += "blast window made; ";
            Debug.Log("[SmokeLab] blast of " + b.Mass.ToString("F0") + " kg gets its own window, cells of " + h + " m (fireball about " + d.ToString("F0") + " m)"
                      // (p126: the wreck's speed over the ground, and how far on its window stands with Tune.BlastCarry)
                      + ", the wreck going " + b.Drift.magnitude.ToString("F0") + " m/s" + (on.sqrMagnitude > 0.0 ? ", its window " + on.magnitude.ToString("F0") + " m on along its way" : ""));
        }

        // ---- (p154) nuclear explosions: their clouds in chains of windows of their own ----

        /// <summary>The brown of a nuclear cloud's nitrogen oxides (the old engine's cap, 0.58, 0.36, 0.21, as a tint), Tune.NukeTint.</summary>
        static readonly Vector3 NukeColour = new Vector3(0.92f, 0.64f, 0.42f);

        /// <summary>
        /// (p154, Tune.ArmoryNukes; the old engine's Air.LayNuke through Lab.Nuke) A nuclear explosion of <paramref name="kt"/>
        /// kilotons here, with the old engine's model of it: its fireball's radius at its widest, how long it glows, how high
        /// over the ground it went off, how far the ground takes its blast and gives it dust, and where its rise stops. Its cloud
        /// is this engine's, in a chain of windows of its own made at the next frame (AssignNuke). False where it is not: too
        /// little air, or another being simulated (one at a time: each takes four windows).
        /// </summary>
        public bool Nuke(CelestialBody body, Vector3d world, float kt, float rmax, float tlum, float height, float couple, float dirt,
                         bool groundKnown, bool water, Vector3d groundWorld, float topModel, float skirtReach = 0f)
        {
            try
            {
                if (broken || S == null || !S.Enabled || body == null || !(kt > 0f) || !body.atmosphere) return false;
                double alt = body.GetAltitude(world), kpa = body.GetPressure(alt);
                if (kpa * 1000.0 < Tune.NukeAir * 101325.0) return false;
                foreach (var x in Nukes) if (x.Age < Tune.NukeLife) return false;
                var n = new NukeBurst { Body = body, Lat = body.GetLatitude(world, false), Lon = body.GetLongitude(world, false), Alt = alt, Kt = kt, Rmax = rmax,
                                        Tlum = tlum, Height = height, Couple = couple, Dirt = dirt, GroundKnown = groundKnown, Water = water, TopModel = topModel,
                                        SkirtReach = skirtReach };
                if (groundKnown) { n.GLat = body.GetLatitude(groundWorld, false); n.GLon = body.GetLongitude(groundWorld, false); n.GAlt = body.GetAltitude(groundWorld); }
                double T = Math.Max(body.GetTemperature(alt), 60.0);
                float gam = body.atmosphereAdiabaticIndex > 1.01 ? (float)body.atmosphereAdiabaticIndex : 1.4f;
                // (the old engine's rise is worked from 0.564 of the yield heating the air its cloud is made of: Site.Nuclear.HeatShare)
                n.Work((float)(kpa * 1000.0), (float)T, gam, 0.564f * Tune.NukeHeat, Tune.NukeT, Tune.NukeShellT, Tune.NukeOut);
                // (p154b) the share of its dust that is its nitrogen oxides' brown, kg for kg of what Window.LayNuke lays: the oxides
                // in its fireball and in the warm air round it, the earth of its crater in its fireball, its stem's and its skirt's
                {
                    float rho = (float)Math.Max(body.GetDensity(kpa, T), 1e-4);
                    float mBall = n.BallVolume * rho * (float)T / ((float)T + Tune.NukeT), mShell = n.ShellVolume * rho * (float)T / ((float)T + Tune.NukeShellT);
                    float nox = (Tune.NukeBrown * mBall + Mathf.Max(Tune.NukeShellBrown, 0f) * mShell) / 1000f;
                    bool earth = groundKnown && !water;
                    float crater = water ? 0f : Tune.NukeDust * couple * dirt * mBall / 1000f;
                    float stemKg = earth && dirt > 0.05f ? 1000f * Tune.NukeStem * kt * dirt : 0f;
                    float skirtKg = earth && skirtReach > 0f && (Tune.NukeSkirtDirt < 0.5f || dirt > 0.05f) ? 1000f * Tune.NukeSkirt * kt * (Tune.NukeSkirtDirt > 0.5f ? dirt : 1f) : 0f;
                    n.BrownShare = nox / Mathf.Max(nox + crater + stemKg + skirtKg, 1e-3f);
                }
                Nukes.Add(n);
                Debug.Log("[SmokeLab] a nuclear explosion of " + kt.ToString("0.###") + " kt, " + height.ToString("F0") + " m over the ground (coupling " + couple.ToString("0.##")
                          + ", dirt " + dirt.ToString("0.##") + "), is this engine's: " + (n.Heat / 1e12f).ToString("F2") + " TJ for its cloud, a fireball " + n.Rf.ToString("F0")
                          + " m round of " + (n.BallVolume / 1e6f).ToString("F2") + " million m3 at +" + Tune.NukeT.ToString("F0") + " K in warm air " + n.Rs.ToString("F0")
                          + " m round (" + (n.ShellVolume / 1e6f).ToString("F1") + " million m3 at +" + Tune.NukeShellT.ToString("F0") + " K), laid over " + n.BurstTime.ToString("F2")
                          + " s; the old engine's rise has its top stop " + topModel.ToString("F0") + " m over it" + (water ? "; over the sea" : "")
                          + (skirtReach > 0f ? "; its front lifts dust out to " + skirtReach.ToString("F0") + " m" : "")
                          + "; its dust " + (100f * n.BrownShare).ToString("F0") + "% its nitrogen oxides' brown");
                return true;
            }
            catch (Exception e) { Debug.LogError("[SmokeLab] " + e); return false; }
        }

        /// <summary>
        /// (p154) A nuclear explosion's windows: the finest round its burst, its cells a Tune.NukeCells-th of its fireball's radius
        /// (9.5 m for 1.5 kt in the air: a box 600 m high for its first seconds), and Tune.NukeLevels outer windows round it, each
        /// with cells twice the size, up to Tune.NukeTopCell (76 m for 1.5 kt: a box 4.9 km high that holds its cloud to its
        /// stopping). They stand on the ground under it, or round it high up, and follow its top as it rises (FollowNukes); the
        /// finest goes as the cloud outgrows it (TickNukes). The finer windows of other things that its first one covers are
        /// taken in and go, as a blast's window takes them (AssignWindows): left, each would be drawn in the cloud's place.
        /// </summary>
        void AssignNuke(NukeBurst n)
        {
            float scale = 64f / Mathf.Max(S.Ny, 8), top = Mathf.Max(Tune.NukeTopCell, S.Cell);
            float h = Mathf.Clamp(Mathf.Round(n.Rf / Mathf.Max(Tune.NukeCells, 1f) * scale * 2f) / 2f, S.Cell, top);
            Vector3d p = n.World;
            Vector3d ground = n.GroundKnown ? n.GroundWorld : n.Body.GetWorldSurfacePosition(n.Lat, n.Lon, Math.Max(n.Body.TerrainAltitude(n.Lat, n.Lon, true), 0.0));
            var own = new Window(Kernels, n.Body, ground, S.Nx, S.Ny, S.Nz, h);
            own.NukeOf = n;
            float height = own.ToFrame(p).y, box = own.Size.y;
            if (height > 0.45f * box)
            {
                own.Sim.Origin.y = Mathf.Round((height - 0.4f * box) / h) * h;
                own.Sim.Ground = false;
            }
            own.UpdateFrame();
            var gone = new List<Window>();
            foreach (var w in Windows)
                if (w.Body == n.Body && w.Sim.H < h && w != Site && w != Chase && w.NukeOf == null && !IsOuter(w) && !IsFire(w) && Meets(own, w) && SmokeIn(own, w)) gone.Add(w);
            if (Tune.NestInherit > 0.5f) TakeOthers(own, null);
            else foreach (var w in gone) own.Adopt(w);
            Setup(own);
            n.Chain.Clear(); n.Chain.Add(own);
            Window inner = own;
            int levels = S.Outer ? Mathf.Clamp(Mathf.RoundToInt(Tune.NukeLevels), 0, 4) : 0;
            for (int i = 0; i < levels && inner.Sim.H * 2f <= top + 1e-3f; i++)
            {
                inner = MakeOuter(inner, p, S.Nx, S.Ny, S.Nz);
                inner.NukeOf = n;
                inner.UpdateFrame();
                n.Chain.Add(inner);
            }
            MarkBlast(own);
            if (Tune.NestInherit > 0.5f)
                for (int i = 1; i < n.Chain.Count; i++) if (TakeOthers(n.Chain[i], n.Chain) > 0) n.Chain[i].FadeIn = Tune.FadeInTime;
            foreach (var w in gone) if (Windows.Contains(w)) Drop(w);
            n.Owner = own;
            n.Cloud = own.ToFrame(p) + new Vector3(0f, n.Rs, 0f); n.Half = n.Rs;
            happened += "nuclear windows made; ";
            var said = new StringBuilder();
            foreach (var w in n.Chain) said.Append(said.Length > 0 ? ", " : "").Append(w.Sim.H.ToString("0.#")).Append(" m (").Append(w.Size.y.ToString("F0")).Append(" m high)");
            Debug.Log("[SmokeLab] the nuclear explosion's windows: " + said + (gone.Count > 0 ? "; " + gone.Count + " finer windows it covers taken in and gone" : ""));
        }

        /// <summary>
        /// (p154, every frame) Each nuclear explosion's windows made at its first frame (AssignNuke), kept from being let go
        /// while it lasts (Tune.NukeLife), the finest of them stepped every frame and each coarser one as an outer window of
        /// that (Level), and its finest let go, fading, once its cloud reaches that window's sides: its smoke is in the next
        /// one already, which draws it where it no longer is, and takes its sources from then on (Owner). Its stem's dust is
        /// laid in the finest of them that stands on the ground (StemIn), which the finest leaves as it follows the cloud up.
        /// </summary>
        void TickNukes(float dt)
        {
            for (int i = Nukes.Count - 1; i >= 0; i--)
            {
                var n = Nukes[i];
                if (!n.Made)
                {
                    n.Made = true;
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    try { AssignNuke(n); }
                    catch (Exception e) { Debug.LogError("[SmokeLab] a nuclear cloud's windows could not be made: " + e); }
                    if (n.Chain.Count == 0) { Nukes.RemoveAt(i); continue; }
                    Debug.Log("[SmokeLab] the nuclear cloud's windows took " + clock.Elapsed.TotalMilliseconds.ToString("F0") + " ms to make");
                    continue;
                }
                n.Age += dt;
                n.Chain.RemoveAll(w => !Windows.Contains(w));
                if (n.Chain.Count == 0) { Debug.Log("[SmokeLab] the nuclear cloud of " + n.Kt.ToString("0.###") + " kt has gone with its windows, at " + n.Age.ToString("F0") + " s"); Nukes.RemoveAt(i); continue; }
                bool ending = n.Age > Tune.NukeLife;
                n.Owner = null; n.StemIn = null;
                int live = 0;
                foreach (var w in n.Chain)
                {
                    if (w.Retire >= 0f) continue;
                    if (ending) { GoOver(w, 8f, true); continue; }
                    if (n.Owner == null) n.Owner = w;
                    if (n.StemIn == null && w.Sim.Ground) n.StemIn = w;
                    w.Quiet = 0f;
                    w.Level = live++;
                    // (p154b, Tune.NukeFloor) on the ground, the slab from which its cloud is looked for across: over the ground by
                    // the larger of four cells and the fireball's radius, under which lies the dust its front lifts
                    // (p155d) with Tune.NukeCapFloor, also in a window that has followed its cloud up off the ground, where the
                    // ground lies under its floor (g below 0) and the floor stays as high over the ground: session 253's 11.5 m
                    // windows went at 23 to 24 s, as soon as they were lifted 12 m, the skirt's dust and warm air then counted again
                    bool lifted = !w.Sim.Ground && Tune.NukeCapFloor > 0f && n.SkirtReach > 0f && n.GroundKnown;
                    if (Tune.NukeFloor > 0.5f && (w.Sim.Ground || lifted))
                    {
                        float g = n.GroundKnown ? w.ToWin(n.GroundWorld).y : -w.Sim.Origin.y;
                        if (w.Sim.Ground) g = Mathf.Max(g, 0f);
                        float over = g + Mathf.Max(4f * w.Sim.H, n.Rf);
                        // (p155c, Tune.NukeCapFloor: and no lower than that share of its cloud's top over the ground, as last
                        // measured: the dust and warm air its front spreads along the ground rise higher than the floor above)
                        if (Tune.NukeCapFloor > 0f && n.Seen) over = Mathf.Max(over, g + Mathf.Clamp01(Tune.NukeCapFloor) * n.Cloud.y);
                        w.Light.BoundsFloor = Mathf.Clamp(Mathf.CeilToInt(over / (w.Size.y / Mathf.Max(w.Light.SlabsY, 1)) - 1e-3f), 0, 15);
                    }
                    else w.Light.BoundsFloor = 0;
                }
                if (ending || S.Hold) continue;
                MeasureNuke(n);
                var f = n.Owner;
                if (f != null && live > 1 && n.Age > Mathf.Max(n.BurstTime + 2f, 8f) && f.Light.BoundsKnown && f.Light.Densest > 1e-6f
                    && (f.Light.AboveFloor == 0 || f.Light.AboveAny))
                {
                    Vector3 lo = f.Light.BoundsLo, hi = f.Light.BoundsHi;
                    // (p154b: over its floor slab, with the slab to spare that BoundsLo and BoundsHi have)
                    if (f.Light.AboveFloor > 0)
                    {
                        var L = f.Light;
                        lo.x = L.AboveLo.x - 1f / L.SlabsX; hi.x = L.AboveHi.x + 1f / L.SlabsX;
                        lo.z = L.AboveLo.z - 1f / L.SlabsZ; hi.z = L.AboveHi.z + 1f / L.SlabsZ;
                    }
                    if (lo.x <= 0.02f || hi.x >= 0.98f || lo.z <= 0.02f || hi.z >= 0.98f)
                    {
                        GoOver(f, 3f);
                        Debug.Log("[SmokeLab] the nuclear cloud at " + n.Age.ToString("F1") + " s reaches the sides of its " + f.Sim.H.ToString("0.#") + " m window, which goes: " + NukeNote(n));
                    }
                }
                if (VolumetricExplosions.Lab.Chatty && Mathf.FloorToInt(n.Age / 5f) != Mathf.FloorToInt((n.Age - dt) / 5f)) Debug.Log("[SmokeLab] " + NukeNote(n));
            }
        }

        /// <summary>
        /// (p154) Where a nuclear explosion's cloud is: its top, its middle across and its half-width, in its windows' frame
        /// (metres over the ground under it), from the finest of its windows whose box holds it but at its foot: the slabs of a
        /// sixteenth of the box its smoke lay in at that window's last look (Light.TightLo and TightHi), where the window stood
        /// when that smoke was made into its optical volume (Light.BoundsAt; it may have moved since). A window with smoke in its
        /// top slab or a side slab does not hold it (the cloud may go on beyond its box), but for the coarsest. Held under half as
        /// high again as the old engine's rise has its top stop, should the look go wrong.
        /// </summary>
        void MeasureNuke(NukeBurst n)
        {
            const float edge = 0.5f / 16f;
            for (int k = 0; k < n.Chain.Count; k++)
            {
                var w = n.Chain[k];
                var L = w.Light;
                if (w.Retire >= 0f || !L.BoundsKnown || L.Densest <= 1e-6f) continue;
                Vector3 lo = L.TightLo, hi = L.TightHi;
                // (p154b: across, the smoke over its floor slab only, the ground's dust left out; none there, and its cloud is
                // taken to be over the window's middle, as it is where it went off)
                if (L.AboveFloor > 0)
                {
                    if (L.AboveAny) { lo.x = L.AboveLo.x; hi.x = L.AboveHi.x; lo.z = L.AboveLo.z; hi.z = L.AboveHi.z; }
                    else { lo.x = lo.z = 0.5f - 0.5f / L.SlabsX; hi.x = hi.z = 0.5f + 0.5f / L.SlabsX; }
                }
                bool last = k == n.Chain.Count - 1;
                if (!last && (hi.y >= 1f - edge || lo.x <= edge || hi.x >= 1f - edge || lo.z <= edge || hi.z >= 1f - edge)) continue;
                Vector3 s = w.Size, a = L.BoundsAt + Vector3.Scale(lo, s), b = L.BoundsAt + Vector3.Scale(hi, s);
                float most = n.Chain[0].ToFrame(n.World).y + 1.5f * Mathf.Max(n.TopModel, 4f * n.Rs);
                n.Cloud = new Vector3(0.5f * (a.x + b.x), Mathf.Min(b.y, most), 0.5f * (a.z + b.z));
                n.Half = 0.5f * Mathf.Max(b.x - a.x, b.z - a.z);
                n.Seen = true; n.SeenBy = w.Sim.H;
                return;
            }
        }

        /// <summary>
        /// (p154, after the vessel's windows have moved, on the frames each window steps) Each of a nuclear explosion's windows
        /// keeps its cloud's top between Tune.NukeTopLo and NukeTopHi of its height (but never under its floor) and its middle
        /// in the middle third across: the finest follows the cloud up off the ground in its first seconds, the coarser ones
        /// as it outgrows them.
        /// </summary>
        void FollowNukes()
        {
            foreach (var n in Nukes)
            {
                if (!n.Made || !n.Seen || n.Age > Tune.NukeLife) continue;
                foreach (var w in n.Chain)
                {
                    if (w.Retire >= 0f || !Windows.Contains(w)) continue;
                    if (Tune.MoveOnStep > 0.5f && !w.Due) continue;
                    Vector3 s = w.Size;
                    w.FollowFrame(n.Cloud, new Vector3(0.32f * s.x, Tune.NukeTopLo * s.y, 0.32f * s.z), new Vector3(0.32f * s.x, (1f - Tune.NukeTopHi) * s.y, 0.32f * s.z));
                }
            }
        }

        /// <summary>
        /// (session 632, Tune.BlastFollow) The windows of a blast in the air go with its cloud, as a nuclear one's do: its top, and its middle across, as the finest of them
        /// saw them last in which the cloud does not reach the top or a side (the coarsest in any case). The finest goes up with the cap, and what hangs under it stays in
        /// the next one. A blast's windows on the ground stay where they are.
        /// </summary>
        void FollowBlasts()
        {
            const float edge = 0.5f / 16f;
            foreach (var own in Windows)
            {
                if (!own.ForBlast || own.Sim.Ground || own.NukeOf != null || own == Site || own == Chase || own.Retire >= 0f || IsOuter(own) || IsFire(own) || fires.ContainsKey(own)) continue;
                blastChain.Clear(); blastChain.Add(own);
                Window o = own, next;
                for (int i = 0; i < 4 && outer.TryGetValue(o, out next) && next != Site && next != Chase && !Shared(next) && Windows.Contains(next); i++) { blastChain.Add(next); o = next; }
                bool seen = false; Vector3 a = Vector3.zero, b = Vector3.zero;
                for (int k = 0; k < blastChain.Count && !seen; k++)
                {
                    var L = blastChain[k].Light;
                    if (blastChain[k].Retire >= 0f || !L.BoundsKnown || L.Densest <= 1e-6f) continue;
                    Vector3 lo = L.CloudLo, hi = L.CloudHi, s = blastChain[k].Size;
                    if (k < blastChain.Count - 1 && (hi.y >= 1f - edge || lo.x <= edge || hi.x >= 1f - edge || lo.z <= edge || hi.z >= 1f - edge)) continue;
                    a = L.BoundsAt + Vector3.Scale(lo, s); b = L.BoundsAt + Vector3.Scale(hi, s); seen = true;
                }
                if (!seen) continue;
                var top = new Vector3(0.5f * (a.x + b.x), b.y, 0.5f * (a.z + b.z));
                foreach (var w in blastChain)
                {
                    if (w.Retire >= 0f || w.Asleep || Tune.MoveOnStep > 0.5f && !w.Due) continue;
                    Vector3 s = w.Size;
                    if (w.FollowFrame(top, new Vector3(0.32f * s.x, -1e9f, 0.32f * s.z), new Vector3(0.32f * s.x, (1f - Tune.BlastTopHi) * s.y, 0.32f * s.z))) BlastMoves++;
                }
            }
        }
        readonly List<Window> blastChain = new List<Window>();

        /// <summary>
        /// (session 632, Tune.NestGrow) A nest whose smoke comes near the sides of its outermost window, or a blast's near its top, gets another window round it, of cells twice
        /// the size, while there is still clear air between the two: the smoke then goes over into it as from each of the finer ones, and ends nowhere in a flat face. In the
        /// air, where a blast's windows go with their cloud (FollowBlasts), only once it is as wide as they are. Not while the picture is lowered for the frame rate's sake.
        /// </summary>
        void GrowNests(float dt)
        {
            if (!S.Outer || cardShort || guardScale < 0.99f || (growClock += dt) < 0.2f) return;
            growClock = 0f;
            // (in the last of the sixteen slabs the bounds know: a launch's jets go out to 190 m of the 256 the pad's nest has each way. The top's fade is three times as deep: TopFade)
            const float near = 0.5f / 16f, under = 2.5f / 16f;
            foreach (var w in Windows)
            {
                Window o;
                if (w.Retire >= 0f || w.Asleep || w.NukeOf != null || !IsOuter(w) || keepers.Contains(w) || outer.TryGetValue(w, out o) && Windows.Contains(o)) continue;
                // (once, a small one twice: a smouldering piece that rolls on and on had them made one round the other out to two kilometres)
                if (w.Grown && w.Size.x > 200f) continue;
                bool site = Site != null && Around(w, Site), low = w.Sim.Ground;
                if (!low && !w.ForBlast || Chase != null && Around(w, Chase) || !w.Light.BoundsKnown) continue;
                if (2f * Mathf.Min(w.Size.x, w.Size.z) > (w.ForBlast && !site ? Tune.GrowBlast : Tune.GrowSite)) continue;
                Vector3 lo = w.Light.HazeLo, hi = w.Light.HazeHi;
                bool grow = low ? lo.x < near || hi.x > 1f - near || lo.z < near || hi.z > 1f - near || !site && hi.y > 1f - under
                                : lo.x < near && hi.x > 1f - near || lo.z < near && hi.z > 1f - near || hi.y - lo.y > 1f - near;
                int nx = Mathf.Min(w.Sim.Nx, S.Nx), ny = Mathf.Min(w.Sim.Ny, S.Ny), nz = Mathf.Min(w.Sim.Nz, S.Nz);
                if (!grow || !CardHolds((long)nx * ny * nz)) continue;
                var g = MakeOuter(w, w.WinToWorld(0.5f * w.Size), nx, ny, nz, 0.5f);
                g.Grown = true; g.ForBlast = w.ForBlast; g.OnPad = w.OnPad; g.Paved = w.Paved;
                happened += "a nest grown; ";
                Debug.Log("[SmokeLab] smoke comes near the edge of window " + w.Serial + " (" + w.Sim.H.ToString("0.##") + " m cells, " + w.Size.x.ToString("F0") + " m wide): one of " + g.Sim.H.ToString("0.##") + " m cells, " + g.Size.x.ToString("F0") + " m wide, stands round it now");
                return;                 // (the list of windows has changed)
            }
        }
        float growClock;
        /// <summary>(session 632) How often a blast's window went after its cloud, all told (Lab.Boxes says it).</summary>
        public int BlastMoves;

        /// <summary>(p154) A nuclear cloud's state for the log: its top and width as measured, and its windows.</summary>
        string NukeNote(NukeBurst n)
        {
            var sb = new StringBuilder();
            sb.Append("nuclear cloud of ").Append(n.Kt.ToString("0.###")).Append(" kt at ").Append(n.Age.ToString("F1")).Append(" s: ");
            if (n.Seen) sb.Append("top ").Append(n.Cloud.y.ToString("F0")).Append(" m over its ground, ").Append(n.Half.ToString("F0")).Append(" m round, its middle ")
                          .Append(n.Cloud.x.ToString("F0")).Append(", ").Append(n.Cloud.z.ToString("F0")).Append(" (seen in the ").Append(n.SeenBy.ToString("0.#")).Append(" m window)");
            else sb.Append("not seen yet");
            sb.Append("; its windows");
            foreach (var w in n.Chain)
                sb.Append(' ').Append(w.Sim.H.ToString("0.#")).Append(" m from ").Append(w.Sim.Origin.y.ToString("F0")).Append(" m up").Append(w.Retire >= 0f ? " (going)" : "")
                  .Append(w == n.Owner ? " (its burst)" : "").Append(w == n.StemIn ? " (its stem)" : "").Append(',');
            sb.Append(" the old engine's rise has its top stop ").Append(n.TopModel.ToString("F0")).Append(" m over where it went off");
            return sb.ToString();
        }

        // ---- the burning fragments a blast throws out (Brands.cs) ----
        readonly List<Glow> glows = new List<Glow>();
        /// <summary>
        /// ((0.14.4)) How long a flame trails behind what burns going so fast through the air (m), as wide as twice reach; and how much of its
        /// size and of its brightness the wind leaves it. What is shed burns for some 0.2 s where the air tears it off in drops half a
        /// millimetre across, at 25 m/s. But a drop holds together only as large as 12 sigma / (rho q^2), a thirtieth of a millimetre at 100 m/s,
        /// and burns away as its width squared: past 40 m/s the tail grows shorter again, and what is left of it is the lee of the piece, some
        /// six times its breadth long, where the air is stirred in so fast that it burns in a tenth of the room and with little soot to shine.
        /// (Until now 0.2 s of its way whatever its speed: a piece off a rocket that broke up at 300 m/s drew a thin line sixty metres long,
        /// pink against the sky.)
        /// </summary>
        static float Blown(float q, float reach, out float room, out float shine)
        {
            float x = q / 30f, y = q / 40f, z = q / 200f;
            room = 1f / (1f + x * x / (1f + x));
            shine = 1f / (1f + z * z);
            return 0.2f * q / (1f + y * y) + 6f * reach * x * x / (1f + x * x);
        }
        // (p104) The small fires said as puffs (Lab.Trail: another mod's wreck; Lab.Burning: this mod's own wreckage)
        // drawn as the fragments' flames are (Tongue): a tongue from where it burns, as long as a fire of its power is
        // tall, blown back along its way, its lumps numbered by the thing's own number. Until now only their heat and
        // soot were laid in the air, and in Duna's thin air that heat sat at brands.comp's cap and was drawn as orange
        // eggs and orbs (ksp/build/run_s192).
        readonly List<Puff> puffFires = new List<Puff>();
        void PuffGlows()
        {
            foreach (var pf in puffFires)
            {
                Vector3 up = pf.Body != null ? (Vector3)(pf.World - pf.Body.position).normalized : Vector3.up, v = pf.Vel;
                float q = v.magnitude;
                Vector3 d = (4f * up - v).normalized;                              // (a flame's own rise, some 4 m/s, against the wind of its way)
                float kw = Mathf.Max(pf.Heat, 2e5f) / 1000f, R = Mathf.Pow(kw / 4200f, 1f / 3f), reach = pf.R;
                float room, shine, Lm = Blown(q, reach, out room, out shine);
                R *= Mathf.Pow(room, 1f / 3f);
                float Lb = Mathf.Max(0.235f * Mathf.Pow(kw, 0.4f) - 2.04f * reach, 1.5f * R) * room, L = Mathf.Sqrt(Lb * Lb + Lm * Lm);
                float r0 = Mathf.Max(Mathf.Sqrt(2.72f * R * R * R / L), 0.6f * reach);
                bool solid = pf.White > pf.Soot;
                // (p150, Tune.FirePuffing: a still fire's tongue grows and shrinks as it puffs, by a quarter of what leaves its tip)
                float pulse = q < 1f ? 1f + 0.25f * Mathf.Clamp01(Tune.FirePuffing) * PuffPhase(pf) : 1f;
                glows.Add(new Glow
                {
                    World = pf.World + (Vector3d)(d * (0.5f * reach + 0.3f * r0)), R = r0, Tail = d * (L * pulse), Speed = 3f + 0.5f * q,
                    T = solid ? 2700f : 1600f, Opacity = 0.8f * Mathf.Sqrt(Mathf.Clamp01(pf.Fire)) * (solid ? 1f : shine), Seed = ((pf.Id & 0xFFFF) * 0.6180339f) % 97f,
                });
            }
        }
        // (p103) The fragments' flames the picture can show, the biggest as seen first (Tune.GlowRank). The picture draws
        // so many of those it is handed (View.GlowMost) and leaves out the rest; handed in the order they were made, the
        // flames drawn were the first made, wherever they were: at 21 s of a Duna crash 46 of 47 lay in the picture and
        // 23 of those were not drawn, while flames behind the camera were (ksp/build/run_s192, flames_seen.py). Flames
        // outside the picture are dropped; the rest go by their length and width over their distance, times their opacity.
        readonly List<KeyValuePair<float, int>> glowRank = new List<KeyValuePair<float, int>>();
        readonly List<Glow> glowKeep = new List<Glow>();
        void RankGlows(Camera cam, Vector3d eye)
        {
            Transform ct = cam.transform;
            Vector3 cf = ct.forward, cr = ct.right, cu = ct.up;
            float th = Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad), tw = th * cam.aspect;
            glowRank.Clear();
            for (int i = 0; i < glows.Count; i++)
            {
                Glow g = glows[i];
                Vector3 mid = (Vector3)(g.World - eye) + 0.5f * g.Tail;
                float half = 0.5f * g.Tail.magnitude + g.R, z = Vector3.Dot(mid, cf);
                if (z < -half) continue;                                         // behind the camera
                // (the ball against each of the frame's four sides: its middle is (|x| - tw z) / sqrt(1 + tw^2) from the side's
                // plane, and it is out if that is more than its radius and a pixel's width there. p103b: until then |x| - half
                // against tw z, which dropped a flame whose ball reached up to four tenths of its radius into the picture at an
                // edge, ksp/build/rank_cull_check.py)
                float px = 2f * th * Mathf.Max(z, 0f) / Mathf.Max(cam.pixelHeight, 1), hp = half + px;
                if (Mathf.Abs(Vector3.Dot(mid, cr)) - tw * z > hp * Mathf.Sqrt(1f + tw * tw)
                    || Mathf.Abs(Vector3.Dot(mid, cu)) - th * z > hp * Mathf.Sqrt(1f + th * th)) continue;
                glowRank.Add(new KeyValuePair<float, int>(2f * half / Mathf.Max(z + half, 0.5f) * g.Opacity, i));
            }
            glowRank.Sort((a, b) => b.Key.CompareTo(a.Key));
            glowKeep.Clear();
            foreach (var kv in glowRank) glowKeep.Add(glows[kv.Value]);
            glows.Clear(); glows.AddRange(glowKeep);
        }
        // (p96) Makes a fragment's piece (IShard) of one of the host's shells, about so far from its middle to its edge, m;
        // null where it cannot. Set by the host (the explosions mod's Lab); with none, the fragments are flames alone.
        public static Func<object, float, IShard> MakeShard;
        static int shardFrame = -1, shardsMade;
        static float shardMs;

        void Throw(Blast b)
        {
            if (Tune.Brands <= 0f || b.Brands.Count > 0 || b.Bang > 0.5f) return;      // (an explosive's fragments are too small and too quick to trail smoke)
            float tonnes = Mathf.Max(b.Mass / 1000f, 0.02f);
            int count = Mathf.Clamp(Mathf.RoundToInt(Tune.Brands * (2f + 1.45f * Mathf.Sqrt(tonnes))), 0, 16);
            float v0 = Tune.BrandSpeed * 22f * Mathf.Pow(tonnes, 0.27f), R = b.Radius;
            Vector3d e, up, n; b.Axes(out e, out up, out n);
            var drift = new Vector3((float)Vector3d.Dot(b.Drift, e), (float)Vector3d.Dot(b.Drift, up), (float)Vector3d.Dot(b.Drift, n));
            // (a wreck that came down on the ground: its fall ends there; what it had along the ground carries the pieces on)
            if (b.Owner != null && b.Owner.Sim.Ground && drift.y < 0f) drift.y = 0f;
            for (int i = 0; i < count; i++)
            {
                // any way round, and mostly upwards: what goes out level or downwards from a blast on the ground stays in it
                float az = UnityEngine.Random.value * 2f * Mathf.PI, el = (15f + 65f * Mathf.Pow(UnityEngine.Random.value, 0.8f)) * Mathf.Deg2Rad;
                if (b.Owner != null && !b.Owner.Sim.Ground) el = Mathf.Asin(2f * UnityEngine.Random.value - 1f);         // in the air: any way at all
                var dir = new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Sin(az));
                float u = UnityEngine.Random.value;
                var br = new Brand { Solid = b.Solid };
                br.Pos = dir * 0.8f * R + new Vector3(0f, 0.3f * R, 0f);
                br.Vel = drift + dir * v0 * (0.4f + 0.6f * UnityEngine.Random.value);
                br.Beta = 80f + 270f * UnityEngine.Random.value;
                br.Life = b.Solid ? 8f + 25f * u : 4f + 14f * u * u;
                // (p111, Tune.BrandOxy: in air with no oxygen a piece of kerosene burns only on the oxidiser it carries away)
                if (Tune.BrandOxy > 0.5f && !b.Solid && b.Body != null && b.Body.atmosphere && !b.Body.atmosphereContainsOxygen) br.Life = Mathf.Min(br.Life, 1f + 2f * u);
                br.Fuel = (b.Solid ? 4f : 1f) * 0.25f * Mathf.Pow(tonnes, 0.33f) * (0.5f + UnityEngine.Random.value);
                // (p96: what it is, a piece of the rocket as large as what it burns says, half a metre from its middle to its
                // edge for 0.35 kg/s of kerosene, going as the square root: it burns over its surface; tumbling 2 to 9 times a
                // second, Tune.BrandShards)
                br.Reach = Mathf.Clamp(0.5f * Mathf.Sqrt(br.Fuel / ((b.Solid ? 4f : 1f) * 0.35f)) * (0.8f + 0.4f * UnityEngine.Random.value), 0.25f, 2.5f);
                br.Spin = UnityEngine.Random.onUnitSphere * (2f + 7f * UnityEngine.Random.value);
                br.Turn = UnityEngine.Random.rotation;
                br.Seed = 100f * UnityEngine.Random.value;
                b.Brands.Add(br);
            }
            Debug.Log("[SmokeLab] the blast throws " + count + " burning fragments, the fastest at " + v0.ToString("F0") + " m/s, " + b.Shells.Count + " parts' shapes (p110b)");
        }

        void FlyBrands(Blast b, float dt)
        {
            if (b.Brands.Count == 0) return;
            Vector3d e, up, n; b.Axes(out e, out up, out n);
            Vector3d o = b.World;
            float g = b.Owner != null ? b.Owner.Sim.Grav : 9.81f, rho = b.Owner != null ? b.Owner.Sim.RhoAmb : 1.2f;
            // (p96, Tune.BrandShards: each its piece of the rocket, made as it is first flown, three a frame at most: cutting
            // one out of a part's mesh takes a millisecond or so, and a big blast throws sixteen)
            // (p110, Tune.ShellsShared: a blast handed no parts' shapes takes those of the nearest blast of its crash that has some)
            List<object> shellsOf = b.Shells;
            if (shellsOf.Count == 0 && Tune.ShellsShared > 0.5f)
            {
                double nearest = 1000.0;
                foreach (var other in Blasts)
                    if (other != b && other.Body == b.Body && other.Shells.Count > 0)
                    {
                        double apart = (other.World - b.World).magnitude;
                        if (apart < nearest) { nearest = apart; shellsOf = other.Shells; }
                    }
                if (shellsOf.Count > 0 && !b.Borrowed)
                {
                    b.Borrowed = true;
                    Debug.Log("[SmokeLab] a blast with no parts' shapes borrows " + shellsOf.Count + " of a blast " + nearest.ToString("F0") + " m off for its fragments (p110b)");
                }
            }
            bool pieces = Tune.BrandShards > 0.5f && MakeShard != null && shellsOf.Count > 0;
            if (shardFrame != Time.frameCount)
            {
                // (what making them cost the frame before, for the log: a weak computer feels it as a hitch)
                if (shardsMade > 0) Debug.Log("[SmokeLab] " + shardsMade + " burning fragments' pieces of the rocket made in " + shardMs.ToString("F1") + " ms");
                shardFrame = Time.frameCount; shardsMade = 0; shardMs = 0f;
            }
            Quaternion axes = Quaternion.LookRotation((Vector3)n, (Vector3)up);
            for (int i = b.Brands.Count - 1; i >= 0; i--)
            {
                var br = b.Brands[i];
                br.Age += dt;
                if (br.Age >= Until(br) || br.Pos.y < -600f) { DropShard(br); b.Brands.RemoveAt(i); continue; }
                if (br.Shard == null && pieces && !br.NoShard && shardsMade < 3 && br.Age < br.Life)
                {
                    shardsMade++;
                    var making = System.Diagnostics.Stopwatch.StartNew();
                    try { br.Shard = MakeShard(shellsOf[UnityEngine.Random.Range(0, shellsOf.Count)], br.Reach); }
                    catch (Exception ex) { br.Shard = null; Debug.LogWarning("[SmokeLab] a fragment's piece could not be made: " + ex.Message); }
                    if (br.Shard == null) br.NoShard = true;
                    shardMs += (float)making.Elapsed.TotalMilliseconds;
                }
                if (br.Landed) { PlaceShard(br, o, e, up, n, axes); continue; }
                br.Vel += (new Vector3(0f, -g, 0f) - 0.5f * rho * br.Vel.magnitude / br.Beta * br.Vel) * dt;
                Vector3 next = br.Pos + br.Vel * dt;
                Vector3d w0 = o + e * br.Pos.x + up * br.Pos.y + n * br.Pos.z, w1 = o + e * next.x + up * next.y + n * next.z;
                var seg = (Vector3)(w1 - w0);
                float len = seg.magnitude;
                RaycastHit hit;
                // ((session 614) one ray for the next third of a second of its way, from a little over it, where that meets nothing: then none for half of
                // that. A ray a frame for each of a hundred pieces was the dearest thing a blast did on the processor.)
                bool ask = len > 1e-4f && br.Age >= br.Free;
                if (ask && dt > 0f && dt < 0.08f)
                {
                    float ahead = 0.3f / dt * len, over = 0.5f * g * 0.09f + 0.3f; Vector3 to = seg * (ahead / len) - (Vector3)up * over, lift = (Vector3)up * 0.3f;
                    if (!Physics.Raycast((Vector3)w0 + lift, to.normalized, to.magnitude, 1 << 15) && !Physics.Raycast((Vector3)w0 + lift, seg / len, ahead, 1 << 15)) { br.Free = br.Age + 0.15f; ask = false; }
                }
                if (ask && Physics.Raycast((Vector3)w0, seg / len, out hit, len, 1 << 15))
                {
                    // down: what is left of it burns where it lies
                    Vector3d h = (Vector3d)hit.point - o;
                    br.Pos = new Vector3((float)Vector3d.Dot(h, e), (float)Vector3d.Dot(h, up) + 0.4f, (float)Vector3d.Dot(h, n));
                    br.Vel = Vector3.zero; br.Landed = true; br.Down = br.Age; br.Spin = Vector3.zero;
                    if (Tune.BrandGround > 0f && !br.Solid) GroundFire(br);                 // (p107)
                }
                else br.Pos = next;
                if (b.Body.ocean && b.Body.GetAltitude(w1) < -0.5) { DropShard(br); b.Brands.RemoveAt(i); continue; }        // into the sea: out
                // (p96: it tumbles as it flies)
                float spun = br.Spin.magnitude;
                if (spun > 1e-3f) br.Turn = Quaternion.AngleAxis(spun * dt * Mathf.Rad2Deg, br.Spin / spun) * br.Turn;
                PlaceShard(br, o, e, up, n, axes);
            }
        }

        /// <summary>
        /// (p107, Tune.BrandGround) A fragment of kerosene come down: nothing fans its flame now, and what is left on it
        /// drips off and burns where it lies as a pool fire does, kerosene's 0.055 kg a square metre a second over the
        /// piece's footprint (pi x Reach^2): some an eighth of its rate in the air, for eight times as long. The fuel it had
        /// still to burn on its old envelope (Brand.Out) is kept, burnt on the same kind of envelope at the new rate. In
        /// session 194 each burned 9 to 27 MW for 4 to 18 s on the ground and left a black column standing (run_s194b).
        /// </summary>
        static void GroundFire(Brand br)
        {
            if (br.Life <= br.Age + 0.2f || br.Fuel <= 0f) return;
            float x0 = br.Age / br.Life;
            float left = br.Fuel * br.Life * (x0 < 0.6f ? 0.8f - x0 : 1.25f * (1f - x0) * (1f - x0));    // kg still to burn
            float rate = Mathf.Min(Tune.BrandGround * 0.055f * Mathf.PI * br.Reach * br.Reach, br.Fuel);    // kg/s at its fullest now
            if (rate <= 0f || left <= 0f) return;
            float life = Mathf.Min((left / rate + br.Age) / 0.8f, br.Age + 300f);
            // (with little left, the new envelope would start already dying down: then only the rate is lowered)
            if (br.Age / life < 0.6f) br.Life = life;
            br.Fuel = rate;
        }

        /// <summary>(p96) Until what age a fragment is kept: its life; a piece of the rocket, burnt out, lies where it came
        /// down for twenty seconds more, and is in the air a minute at most after it has gone out.</summary>
        static float Until(Brand br) { return br.Shard == null ? br.Life : br.Landed ? Mathf.Max(br.Life, br.Down) + 20f : br.Life + 60f; }

        /// <summary>(p96) A fragment's piece put where the fragment is, as hot as its flame makes it, shrinking away over its
        /// last two seconds.</summary>
        static void PlaceShard(Brand br, Vector3d o, Vector3d e, Vector3d up, Vector3d n, Quaternion axes)
        {
            if (br.Shard == null) return;
            float heat = br.Age < br.Life ? 0.35f + 0.65f * br.Out : 0.35f * Mathf.Exp(-(br.Age - br.Life) / 8f);
            // (one lying on the ground a fifth of its reach above it, not the 0.4 m its flame and smoke are laid at)
            Vector3 at = br.Landed ? br.Pos - new Vector3(0f, 0.4f - 0.2f * br.Shard.Reach, 0f) : br.Pos;
            try { br.Shard.Place(o + e * at.x + up * at.y + n * at.z, axes * br.Turn, heat, Mathf.Clamp01((Until(br) - br.Age) / 2f)); }
            catch (Exception) { DropShard(br); br.NoShard = true; }
        }

        /// <summary>(p96) A fragment's piece taken away.</summary>
        static void DropShard(Brand br)
        {
            if (br.Shard == null) return;
            try { br.Shard.Remove(); } catch (Exception) { }
            br.Shard = null;
        }

        /// <summary>(p96) The pieces of a blast's fragments taken away: the blast goes, or the flight.</summary>
        static void DropShards(Blast b) { foreach (var br in b.Brands) DropShard(br); }

        /// <summary>
        /// (p96, Tune.BrandFlame) A fragment's flame as a flame is: not a ball but a tongue, standing up from it at rest as
        /// a fire's flame does (Heskestad's flame height for its heat, the piece's width taken as the fire's), blown back
        /// along its way in flight, what it sheds burning for some 0.2 s in the air it flies through (a drop of kerosene
        /// half a millimetre across burns away in about that: the d-squared law, K about 1 mm2/s); as much flame as the
        /// ball held (1 MW to the cubic metre), so narrower the longer it is, but never narrower than the piece, and from
        /// just behind the piece, which shows at its head. Its lumps go along it at a flame's own few m/s and half the
        /// wind's. Kerosene's at 1600 K, a sooty flame's orange: at 1800 K the balls read as yellow orbs (the owner, of
        /// session 176's Duna drop, 2026-12-04).
        /// </summary>
        static void Tongue(ref Glow gl, Brand br, Vector3d e, Vector3d up, Vector3d n)
        {
            Vector3 v = br.Landed ? Vector3.zero : br.Vel;                          // over the ground, in the blast's frame (y up)
            float q = v.magnitude;
            Vector3 d = (new Vector3(0f, 4f, 0f) - v).normalized;                    // (a flame's own rise, some 4 m/s, against the wind of its flight)
            float reach = br.Shard != null ? br.Shard.Reach : br.Reach;
            float room, shine, Lm = Blown(q, reach, out room, out shine);
            float R = gl.R * Mathf.Pow(room, 1f / 3f), kw = Mathf.Max(br.Power, 2e5f) / 1000f;
            float Lb = Mathf.Max(0.235f * Mathf.Pow(kw, 0.4f) - 2.04f * reach, 1.5f * R) * room;
            if (!br.Solid) gl.Opacity *= shine;
            float L = Mathf.Sqrt(Lb * Lb + Lm * Lm);
            float r0 = Mathf.Max(Mathf.Sqrt(2.72f * R * R * R / L), 0.6f * reach);
            var dw = (Vector3)(e * d.x + up * d.y + n * d.z);
            gl.World += (Vector3d)(dw * (0.5f * reach + 0.3f * r0));
            gl.R = r0;
            gl.Tail = dw * L;
            gl.Speed = 3f + 0.5f * q;
            if (!br.Solid) gl.T = 1600f;
        }

        /// <summary>
        /// (p106, Tune.DustRings) The dust a burst shakes loose off open ground, laid as its wave goes out over it: four
        /// rings at 0.15, 0.3, 0.45 and 0.6 of the fireball's width, each reached when the wave has run so far at the
        /// air's speed of sound, and laid over the 0.8 s after (the wind behind the wave lifting it). What the wave shakes
        /// loose goes as each ring's radius; the host's crater or furrow (Blast.Dirt) on the inner three. Each step the ring
        /// most behind is given all it is owed, as eight chords. The whole is what it was until now, when it was all laid
        /// in one step: a flat bright pancake 100 m and more across in a single frame (run_s194b, kb0_high bf5).
        /// </summary>
        void DustRings(Window w, Blast b, float hf)
        {
            const int Rings = 4;
            const float Lift = 0.8f;
            float D = b.FireballDiameter;
            // ((0.14.4), Tune.LooseGround: off sand and dust hundreds of times what a soil gives, by the ground where it went off)
            // (and since 2026-12-28 the blast's own wind lifts that, where it blows: Window.Loosened. Laid in rings it lay round the fire like a plate)
            if (b.DustDone == null) b.Loose = Tune.LooseGround > 0.5f && !w.Paved && Tune.WindDust <= 0f ? Mathf.Max(HostLoose.x, Tune.BlastDust) : Tune.BlastDust;
            float shaken = w.OnPad ? 0f : b.Loose * Mathf.PI * 0.42f * D * D;
            if (b.DustDone == null)
            {
                // (not on a launch pad, which is concrete, and wet: unless it is an explosive, which breaks it)
                if (!w.Sim.Ground || (w.OnPad && b.Bang <= 0.5f) || (Tune.BlastDust <= 0f && b.Dirt <= 0f)) { b.Dusted = true; return; }
                b.DustDone = new float[Rings];
                float jets = w.JetShare(b);
                Debug.Log("[SmokeLab] the burst shakes " + ((shaken + 1000f * b.Dirt * (1f - jets)) / 1000f).ToString("F1") + " kg of dust loose from the ground, laid as its wave goes out (p106)"
                          + (jets > 0f ? "; " + (b.Dirt * jets).ToString("F1") + (b.EarthThrown ? " kg more goes up with its earth, which flies (p225)"
                                                                                       : " kg more goes up in jets of earth (p136)") : ""));
            }
            var body = w.Body;
            float c = body != null && body.atmosphere && body.atmosphereMolarMass > 0.0
                ? Mathf.Sqrt((float)(body.atmosphereAdiabaticIndex * 8.314 * w.Sim.TAmb / body.atmosphereMolarMass))
                : D / Mathf.Max(b.BurstTime, 0.05f);
            int pick = -1; float most = 0f; bool allDue = true;
            for (int k = 0; k < Rings; k++)
            {
                float due = Mathf.Clamp01((b.Age - D * (0.15f + 0.15f * k) / Mathf.Max(c, 1f)) / Lift);
                if (due < 1f) allDue = false;
                float owed = due - b.DustDone[k];
                if (owed > most) { most = owed; pick = k; }
            }
            if (pick < 0 || most < 0.04f) { if (allDue) b.Dusted = true; return; }
            if (w.BrN > 8) return;                                  // (this step's places are taken: the next step's)
            // (an explosive that throws jets of earth lays the rest low, a skirt twice Tune.EarthRingHalf thick, p136b: the
            // 4 m laid till then, a band 8 m thick right through the fireball, its hot gas lifted into a smooth dome)
            // ((0.14.4) off sand and dust lower still, and in lumps: 8 m thick and even all round, it stood there like a cushion)
            bool loose = b.Loose > 5f * Mathf.Max(Tune.BlastDust, 0.1f);
            float Rk = D * (0.15f + 0.15f * pick), r = Mathf.Max(1.5f * hf, w.JetShare(b) > 0f || loose ? Tune.EarthRingHalf : 4f);
            float dirt = pick == 0 ? 0.5f : pick == 1 ? 0.3f : pick == 2 ? 0.2f : 0f;
            // (less what goes up in its jets of earth, p136, Window.JetShare)
            float grams = most * (shaken * (0.15f + 0.15f * pick) / 1.5f + 1000f * b.Dirt * (1f - w.JetShare(b)) * dirt);
            b.DustDone[pick] += most;
            Vector3 at = w.ToWin(b.World);
            for (int k = 0; k < 8; k++)
            {
                float a0 = k * Mathf.PI / 4f + 0.39f * pick, a1 = a0 + Mathf.PI / 4f;
                var p0 = new Vector3(at.x + Rk * Mathf.Cos(a0), 0f, at.z + Rk * Mathf.Sin(a0));
                var p1 = new Vector3(at.x + Rk * Mathf.Cos(a1), 0f, at.z + Rk * Mathf.Sin(a1));
                p0.y = w.GroundAt(p0.x, p0.z) + r; p1.y = w.GroundAt(p1.x, p1.z) + r;
                w.BrA[w.BrN] = new Vector4(p0.x, p0.y, p0.z, r);
                w.BrB[w.BrN] = new Vector4(p1.x, p1.y, p1.z, 0f);
                float lump = 1f;
                if (loose)
                {
                    // (its own at each place of each ring, the same from step to step; a mean of one)
                    float n = Mathf.Repeat(Mathf.Sin((k + 8 * pick + 1) * 12.9898f + (float)(b.Lon * 78.233)) * 43758.547f, 1f), m = Mathf.Repeat(17.31f * n, 1f);
                    lump = 0.25f + 1.5f * n; float wide = r * (0.7f + 0.9f * m), out_ = (0.5f - m) * 0.2f * Rk;
                    p0 += new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * out_; p1 -= new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * out_;
                    p0.y = w.GroundAt(p0.x, p0.z) + 0.8f * wide; p1.y = w.GroundAt(p1.x, p1.z) + 0.8f * wide;
                    w.BrA[w.BrN] = new Vector4(p0.x, p0.y, p0.z, wide);
                    w.BrB[w.BrN] = new Vector4(p1.x, p1.y, p1.z, 0f);
                }
                w.BrC[w.BrN] = new Vector4(0f, 0f, lump * grams / 8f, 0f);
                w.BrN++;
            }
        }

        /// <summary>What the burning fragments inside a window give off during the step it is about to take.</summary>
        void FeedBrands(Window w, float step)
        {
            w.BrN = 0;
            // (p169b: blasts' vapour first, before the fire's own pieces take the places)
            if (mistPuffs.Count > 0) FeedMists(w, step);
            float hf = w.Sim.H / w.Sim.R;
            Vector3 size = w.Size;
            // On open ground the pressure wave of a burst shakes dust loose under and around the fireball, and the air
            // that then rushes in under the rising ball carries it up the stem: why a real stem is paler than its cap
            // (research/02: "a black-brown mushroom cap on a paler dust stem", "ground dust jumps under the ring"). Laid
            // once, as two rings on the ground, added to what is there (an emitter would have put out the fire it lies
            // under). Not on a launch pad: concrete, and wet.
            foreach (var b in Blasts)
            {
                if (Tune.DustRings > 0.5f) { if (!b.Dusted && b.Owner == w) DustRings(w, b, hf); continue; }      // (p106)
                if (b.Dusted || b.Owner != w || b.Age < 0.5f * b.BurstTime) continue;
                b.Dusted = true;
                // (not on a launch pad, which is concrete, and wet: unless it is an explosive, which breaks it)
                if (!w.Sim.Ground || (w.OnPad && b.Bang <= 0.5f) || (Tune.BlastDust <= 0f && b.Dirt <= 0f)) continue;
                float D = b.FireballDiameter, r = Mathf.Max(1.5f * hf, 4f);
                // (what the wave shakes loose, from the ground out to 0.65 of a diameter; and what the host says the blast
                // itself throws up: an explosive's crater, a crash's furrow)
                float grams = (w.OnPad ? 0f : Tune.BlastDust * Mathf.PI * 0.42f * D * D) + 1000f * b.Dirt;
                Vector3 c = w.ToWin(b.World);
                for (int ring = 0; ring < 2 && w.BrN < Window.Places; ring++)
                {
                    float R = (ring == 0 ? 0.3f : 0.55f) * D, share = (ring == 0 ? 0.35f : 0.65f) / 8f;
                    for (int k = 0; k < 8 && w.BrN < Window.Places; k++)
                    {
                        float a0 = k * Mathf.PI / 4f, a1 = (k + 1) * Mathf.PI / 4f;
                        var p0 = new Vector3(c.x + R * Mathf.Cos(a0), 0f, c.z + R * Mathf.Sin(a0));
                        var p1 = new Vector3(c.x + R * Mathf.Cos(a1), 0f, c.z + R * Mathf.Sin(a1));
                        p0.y = w.GroundAt(p0.x, p0.z) + r; p1.y = w.GroundAt(p1.x, p1.z) + r;
                        w.BrA[w.BrN] = new Vector4(p0.x, p0.y, p0.z, r);
                        w.BrB[w.BrN] = new Vector4(p1.x, p1.y, p1.z, 0f);
                        w.BrC[w.BrN] = new Vector4(0f, 0f, grams * share, 0f);
                        w.BrN++;
                    }
                }
                Debug.Log("[SmokeLab] the burst shakes " + (grams / 1000f).ToString("F1") + " kg of dust loose from the ground");
            }
            foreach (var b in Blasts)
            {
                if (b.Brands.Count == 0 || b.Body != w.Body) continue;
                bool gather = Tune.BrandGround > 0f;                                      // (p107b)
                Vector3d e, up, n; b.Axes(out e, out up, out n);
                // ((session 614) the blast's axes in this window's once, not each piece's place by way of the world's)
                Vector3 oW = w.ToWin(b.World), eW = w.DirToWin((Vector3)e), uW = w.DirToWin((Vector3)up), nW = w.DirToWin((Vector3)n);
                float far = 3f * Mathf.Max(hf, 1.2f);
                foreach (var br in b.Brands)
                {
                    if (w.BrN >= Window.Places && !gather) return;
                    float amount = br.Out;
                    if (amount <= 0f) continue;
                    Vector3 bp = br.Pos, bv = br.Vel;
                    var p1 = new Vector3(oW.x + eW.x * bp.x + uW.x * bp.y + nW.x * bp.z, oW.y + eW.y * bp.x + uW.y * bp.y + nW.y * bp.z, oW.z + eW.z * bp.x + uW.z * bp.y + nW.z * bp.z);
                    float swept = far + (Mathf.Abs(bv.x) + Mathf.Abs(bv.y) + Mathf.Abs(bv.z)) * step;       // (well outside the window: nothing more to work out)
                    if (p1.x < -swept || p1.x > size.x + swept || p1.z < -swept || p1.z > size.z + swept || p1.y > size.y + swept) continue;
                    var back = new Vector3(eW.x * bv.x + uW.x * bv.y + nW.x * bv.z, eW.y * bv.x + uW.y * bv.y + nW.y * bv.z, eW.z * bv.x + uW.z * bv.y + nW.z * bv.z) * step;
                    Vector3 p0 = p1 - back;
                    // (p114, Tune.FlameColumn: lying still, it burns as a pool fire, up the height of its flame)
                    if (Tune.FlameColumn > 0.5f && br.Landed) { p0 = p1; p1 = p0 + new Vector3(0f, FlameHeight(br.Power, br.Shard != null ? br.Shard.Reach : br.Reach), 0f); }
                    float r = Mathf.Max(hf, 1.2f), m = 3f * r;
                    if (Mathf.Max(p0.x, p1.x) < -m || Mathf.Max(p0.y, p1.y) < -m || Mathf.Max(p0.z, p1.z) < -m
                        || Mathf.Min(p0.x, p1.x) > size.x + m || Mathf.Min(p0.y, p1.y) > size.y + m || Mathf.Min(p0.z, p1.z) > size.z + m) continue;
                    float burnt = br.Fuel * amount * step;                                  // kg
                    if (gather)
                    {
                        // (p107b: gathered, those within a cell and a half of each other as one; the strongest laid first, below)
                        float heatJ = br.Power * step * Tune.BrandHeat;
                        float sootG = br.Solid ? 0f : 45f * Tune.BrandSmoke * burnt * b.Sooty, whiteG = br.Solid ? 300f * Tune.BrandSmoke * burnt : 0f;
                        int into = Beside(brandLumps.Count, p1, p0, 1.5f * hf, true);
                        if (into < 0) { Ends(brandLumps.Count, p1, p0); brandLumps.Add(new Lump { P0 = p0, P1 = p1, R = r, Heat = heatJ, Soot = sootG, White = whiteG, W = br.Power }); }
                        else { var l = brandLumps[into]; l.Heat += heatJ; l.Soot += sootG; l.White += whiteG; l.W += br.Power; brandLumps[into] = l; }
                        continue;
                    }
                    w.BrA[w.BrN] = new Vector4(p0.x, p0.y, p0.z, r);
                    w.BrB[w.BrN] = new Vector4(p1.x, p1.y, p1.z, br.Power * step * Tune.BrandHeat);
                    w.BrC[w.BrN] = new Vector4(br.Solid ? 0f : 45f * Tune.BrandSmoke * burnt * b.Sooty, br.Solid ? 300f * Tune.BrandSmoke * burnt : 0f, 0f, 0f);
                    w.BrN++;
                    w.Quiet = 0f;
                }
            }
            if (brandLumps.Count > 0)
            {
                // (p107b) the gathered fragments, the strongest first while there are places
                if (brandLumps.Count > Window.Places - w.BrN) brandLumps.Sort((x, y) => y.W.CompareTo(x.W));
                for (int k = 0; k < brandLumps.Count && w.BrN < Window.Places; k++)
                {
                    var l = brandLumps[k];
                    w.BrA[w.BrN] = new Vector4(l.P0.x, l.P0.y, l.P0.z, l.R);
                    w.BrB[w.BrN] = new Vector4(l.P1.x, l.P1.y, l.P1.z, l.Heat);
                    w.BrC[w.BrN] = new Vector4(l.Soot, l.White, 0f, 0f);
                    w.BrN++;
                    w.Quiet = 0f;
                }
                brandLumps.Clear();
            }
            FeedPuffs(w, step);
        }

        /// <summary>
        /// (p114) The height of a fire's flame, m, as Tongue and PuffGlows draw it: Heskestad's mean flame height for its heat
        /// (W) and its width (twice its reach, m), at least one and a half times the radius of a ball of its flame (1 MW to the
        /// cubic metre).
        /// </summary>
        static float FlameHeight(float watts, float reach)
        {
            float kw = Mathf.Max(watts, 2e5f) / 1000f, R = Mathf.Pow(kw / 4200f, 1f / 3f);
            return Mathf.Max(0.235f * Mathf.Pow(kw, 0.4f) - 2.04f * reach, 1.5f * R);
        }

        /// <summary>
        /// (p150, Tune.FirePuffing) Where a still fire's flame is in its puffing now, -1 to 1: a pool fire's flame necks and lets a
        /// ring of hot gas and soot go from its tip at Cetegen and Ahmed's 1.5 D^(-1/2) a second (D its width, m), each fire at its
        /// own phase (by its number, as its tongue's lumps go, 0 where FirePuffing is off).
        /// </summary>
        static float PuffPhase(Puff pf)
        {
            if (Tune.FirePuffing <= 0f) return 0f;
            float f = 1.5f / Mathf.Sqrt(Mathf.Max(2f * pf.R, 0.05f)), phase = ((pf.Id & 0xFFFF) * 0.6180339f) % 1f;
            return Mathf.Sin(2f * Mathf.PI * (f * Time.time + phase));
        }

        /// <summary>(p150, Tune.FirePuffing) How much of its mean leaves a still fire's flame's tip now: 1 + FirePuffing times its phase.</summary>
        static float Puffing(Puff pf) => 1f + Mathf.Clamp01(Tune.FirePuffing) * PuffPhase(pf);

        /// <summary>
        /// (p148, Tune.FirePush) Each fire at rest in the window (a puff with flame, moving under a metre a second) holds the air
        /// in a column from where it burns up its flame and its soot's lump (as FeedPuffs lays them: SootUp, SootTip) at the
        /// speed Heskestad's plume has on its axis at the flame's tip, u0 = 1.03 Qc^(1/3) (z - z0)^(-1/3) (kW, m; Qc 0.7 of its
        /// heat, z0 his virtual origin 0.083 Q^(2/5) - 1.02 D), times the flame's width over the column's: the column is at least
        /// a cell and a half round, and so carries about the push a flame of its own width does. An emitter that pushes the air
        /// and leaves what it holds alone (emit.glsl's p136 cone: spread -1, no soot or dust), relaxing the wind to that speed at
        /// FirePushRate a second. A real flame drives its plume from the moment it is lit; the grid's, a tongue 0.7 m round in
        /// cells of 1 m, rose at 0.3 m/s half a second in and took 2 to 3 s to get going (session 241, fx3).
        /// </summary>
        void PushFires(Window w)
        {
            int np = 0;
            float h = w.Sim.H, hf = w.Sim.H / w.Sim.R;
            Vector3 size = w.Size;
            for (int i = 0; i < Puffs.Count && np < w.Pushes.Length && w.Sim.Emitters.Count < 8; i++)
            {
                var pf = Puffs[i];
                if (pf.Body != w.Body || pf.Fire <= 0.01f || pf.Heat <= 0f || pf.Vel.sqrMagnitude >= 1f) continue;
                Vector3 foot = w.ToWin(pf.World);
                if (foot.x < 0f || foot.y < 0f || foot.z < 0f || foot.x > size.x || foot.y > size.y || foot.z > size.z) continue;
                float kw = Mathf.Max(pf.Heat, 2e5f) / 1000f, Rb = Mathf.Pow(kw / 4200f, 1f / 3f), L = FlameHeight(pf.Heat, pf.R);
                float r0 = Mathf.Max(Mathf.Sqrt(2.72f * Rb * Rb * Rb / L), 0.6f * pf.R), rs = Mathf.Max(hf, 0.6f * r0);
                float len = 0.5f * pf.R + 0.3f * r0 + L + rs;                     // (to the top of the soot's lump, FeedPuffs)
                float z0 = 0.083f * Mathf.Pow(kw, 0.4f) - 2.04f * pf.R;
                float u0 = 1.03f * Mathf.Pow(0.7f * kw, 1f / 3f) * Mathf.Pow(Mathf.Max(L - z0, 0.5f), -1f / 3f);
                float R = Mathf.Max(1.2f * r0, 1.5f * h);
                var e = w.Pushes[np++];
                e.On = true; e.Pos = foot; e.Dir = Vector3.up; e.Radius = R; e.Length = len;
                e.Speed = Tune.FirePush * u0 * Mathf.Min(1f, r0 / R) * Puffing(pf); e.Spread = -1f;          // (p150: and in puffs) e.Rate = Mathf.Max(Tune.FirePushRate, 0.1f); e.Volume = 0f;
                e.T = 0f; e.Fuel = 0f; e.Prod = 0f; e.Vapor = 0f; e.Soot = 0f; e.White = 0f; e.Water = 0f; e.Dust = 0f;
                e.VNoise = 0f; e.SNoise = 0f; e.NFreq = 0.3f; e.NRate = 2f; e.Made = 0f; e.Carry = Vector3.zero;
                w.Sim.Emitters.Add(e);
                FirePushes++;
            }
        }
        /// <summary>(p148) Fires' pushes laid in windows' steps, all told (the log's).</summary>
        public int FirePushes;

        // ---- the small sources the host says (Puffs): a burning piece of wreckage, a wreck's fire, dust scraped up ----
        // Laid as the fragments are, through the same sixteen places a step has. There may be a couple of hundred of
        // them in a crash, so those within a cell and a half of each other are laid as one, and of what is then left
        // the strongest sixteen (less what the blasts' own fragments took) are laid.
        struct Lump { public Vector3 P0, P1; public float R, Heat, Soot, White, Dust, Water, W; }       // (p169: Water, fine drops; Heat may be less than none)
        readonly List<Lump> lumps = new List<Lump>();
        readonly List<Lump> brandLumps = new List<Lump>();       // (p107b) a step's burning fragments, gathered (amounts for the step)

        // (a lump into the one whose end is within "near" of its own, or a lump of its own: at most 64)
        void Lumped(Lump add, float near)
        {
            int k = Beside(lumps.Count, add.P1, add.P0, near, false);
            if (k >= 0)
            {
                var l = lumps[k];
                l.R = Mathf.Max(l.R, add.R); l.Heat += add.Heat; l.Soot += add.Soot; l.White += add.White; l.Dust += add.Dust; l.Water += add.Water; l.W += add.W;
                lumps[k] = l;
            }
            else if (lumps.Count < 64) { Ends(lumps.Count, add.P1, add.P0); lumps.Add(add); }
        }
        // ((session 614) the ends of the lumps being gathered, in plain numbers beside the list, which hands out a copy of a whole lump each time it is asked:
        // a hundred pieces, each held against all that came before it, for every step of every window, took the processor longer than the step's passes)
        float[] lumpEnds = new float[6 * 128];
        void Ends(int k, Vector3 p1, Vector3 p0)
        {
            int o = 6 * k;
            if (o + 6 > lumpEnds.Length) Array.Resize(ref lumpEnds, 2 * lumpEnds.Length);
            var e = lumpEnds; e[o] = p1.x; e[o + 1] = p1.y; e[o + 2] = p1.z; e[o + 3] = p0.x; e[o + 4] = p0.y; e[o + 5] = p0.z;
        }
        int Beside(int n, Vector3 p1, Vector3 p0, float near, bool both)
        {
            var e = lumpEnds; float n2 = near * near, x = p1.x, y = p1.y, z = p1.z;
            for (int k = 0, o = 0; k < n; k++, o += 6)
            {
                float dx = e[o] - x, dy = e[o + 1] - y, dz = e[o + 2] - z;
                if (dx * dx + dy * dy + dz * dz >= n2) continue;
                if (!both) return k;
                dx = e[o + 3] - p0.x; dy = e[o + 4] - p0.y; dz = e[o + 5] - p0.z;
                if (dx * dx + dy * dy + dz * dz < n2) return k;
            }
            return -1;
        }

        /// <summary>
        /// (p169b) This frame's puffs of blasts' vapour laid in a window's step before anything else takes its places: those
        /// within a cell and a half of each other as one, a quarter of the places at the most (8 of 32), the strongest kept and
        /// what the others held shared among them, so that none of the cold or the drops is lost for want of a place.
        /// </summary>
        void FeedMists(Window w, float step)
        {
            lumps.Clear();
            float hf = w.Sim.H / w.Sim.R, near = 1.5f * hf;
            Vector3 size = w.Size;
            for (int i = 0; i < mistPuffs.Count; i++)
            {
                var pf = mistPuffs[i];
                if (pf.Body != w.Body || !mistOf[i].Into.Contains(w)) continue;          // (p169c: its own nest only, Mist.Into)
                Vector3 p1 = w.ToWin(pf.World);
                float r = Mathf.Max(hf, pf.R), m = 3f * r;
                if (p1.x < -m || p1.y < -m || p1.z < -m || p1.x > size.x + m || p1.y > size.y + m || p1.z > size.z + m) continue;
                Lumped(new Lump { P0 = p1 - w.DirToWin(pf.Vel) * step, P1 = p1, R = r, Heat = pf.Heat, Water = pf.Water,
                                  W = pf.Water + Mathf.Abs(pf.Heat) * 1e-5f }, near);
            }
            int most = Mathf.Min(Window.Places / 4, Window.Places - w.BrN);
            if (lumps.Count > most && most > 0)
            {
                lumps.Sort((a, b) => b.W.CompareTo(a.W));
                float heat = 0f, water = 0f, keptHeat = 0f, keptWater = 0f;
                for (int k = 0; k < lumps.Count; k++) { heat += lumps[k].Heat; water += lumps[k].Water; if (k < most) { keptHeat += lumps[k].Heat; keptWater += lumps[k].Water; } }
                float sh = keptHeat != 0f ? heat / keptHeat : 1f, sw = keptWater > 0f ? water / keptWater : 1f;
                for (int k = 0; k < most; k++) { var l = lumps[k]; l.Heat *= sh; l.Water *= sw; lumps[k] = l; }
            }
            for (int k = 0; k < lumps.Count && k < most; k++)
            {
                var l = lumps[k];
                w.BrA[w.BrN] = new Vector4(l.P0.x, l.P0.y, l.P0.z, l.R);
                w.BrB[w.BrN] = new Vector4(l.P1.x, l.P1.y, l.P1.z, l.Heat * step);
                w.BrC[w.BrN] = new Vector4(0f, 0f, 0f, l.Water * step);
                w.BrN++;
                w.Quiet = 0f;
            }
            lumps.Clear();
        }

        void FeedPuffs(Window w, float step)
        {
            if (Puffs.Count == 0 || w.BrN >= Window.Places) return;
            lumps.Clear();
            float hf = w.Sim.H / w.Sim.R, near = 1.5f * hf;
            Vector3 size = w.Size;
            for (int i = 0; i < Puffs.Count; i++)
            {
                var pf = Puffs[i];
                if (pf.Body != w.Body) continue;
                Vector3 p1 = w.ToWin(pf.World);
                float r = Mathf.Max(hf, pf.R), m = 3f * r;
                if (p1.x < -m || p1.y < -m || p1.z < -m || p1.x > size.x + m || p1.y > size.y + m || p1.z > size.z + m) continue;
                Vector3 p0 = p1 - w.DirToWin(pf.Vel) * step, foot = p1;
                // (p114, Tune.FlameColumn: a fire at rest, up the height of its flame)
                if (Tune.FlameColumn > 0.5f && pf.Fire > 0.01f && pf.Heat > 0f && pf.Vel.sqrMagnitude < 1f) { p0 = p1; p1 = p0 + new Vector3(0f, FlameHeight(pf.Heat, pf.R), 0f); }
                // (p122, Tune.SootUp: a flame over two cells tall gives its soot along its upper half, bent back along its way as
                // PuffGlows draws it; its heat, white smoke and dust where it burns. Laid at its foot, the soot hid the flame.)
                float soot = pf.Soot, footHeat = pf.Heat;
                if (Tune.SootUp > 0.5f && pf.Fire > 0.01f && pf.Heat > 0f && pf.Soot > 0f)
                {
                    Vector3 vw = w.DirToWin(pf.Vel);
                    float q = vw.magnitude, Lb = FlameHeight(pf.Heat, pf.R), L = Mathf.Sqrt(Lb * Lb + 0.04f * q * q);
                    if (L > 2f * hf)
                    {
                        Vector3 d = (new Vector3(0f, 4f, 0f) - vw).normalized;
                        float kw = Mathf.Max(pf.Heat, 2e5f) / 1000f, Rb = Mathf.Pow(kw / 4200f, 1f / 3f);
                        float r0 = Mathf.Max(Mathf.Sqrt(2.72f * Rb * Rb * Rb / L), 0.6f * pf.R), rs = Mathf.Max(hf, 0.6f * r0);
                        // (p146c, Tune.SootClear: the lump's own spread kept off the flame's lower half, and for a flame hardly
                        // taller than the lump is wide laid at its tip and over it)
                        float s0 = Tune.SootClear > 0.5f ? Mathf.Min(0.5f * L + rs, L) : 0.5f * L, s1 = Tune.SootClear > 0.5f ? Mathf.Max(L, 0.5f * L + rs) : L;
                        // (p146d, Tune.SootTip: from where PuffGlows begins the tongue, over the share of it a fire of its width hides:
                        // none a metre across, half ten metres across and wider)
                        if (Tune.SootTip > 0.5f)
                        {
                            float a0 = 0.5f * pf.R + 0.3f * r0, hide = 0.5f * Mathf.Clamp01((2f * pf.R - 1f) / 9f);
                            s0 = a0 + (1f - hide) * L + 0.5f * rs;
                            s1 = Mathf.Max(a0 + L + rs, s0 + rs);
                        }
                        // (p150, Tune.FireHeatUp and FirePuffing: a still fire's soot leaves its flame's tip in the flame's hot gas,
                        // with that share of its heat, and in puffs; the rest of its heat round its foot, steady)
                        bool still = pf.Vel.sqrMagnitude < 1f;
                        float up = still ? Mathf.Clamp01(Tune.FireHeatUp) : 0f, beat = still ? Puffing(pf) : 1f;
                        Lumped(new Lump { P0 = foot + d * s0, P1 = foot + d * s1, R = rs, Soot = pf.Soot * beat, Heat = up * pf.Heat * beat, W = pf.Soot }, near);
                        footHeat = (1f - up) * pf.Heat;
                        soot = 0f;
                    }
                }
                Lumped(new Lump { P0 = p0, P1 = p1, R = r, Heat = footHeat, Soot = soot, White = pf.White, Dust = pf.Dust, Water = pf.Water,
                                  W = soot + pf.White + pf.Dust + pf.Water + Mathf.Abs(footHeat) * 1e-5f }, near);
            }
            if (lumps.Count > Window.Places - w.BrN) lumps.Sort((a, b) => b.W.CompareTo(a.W));
            for (int k = 0; k < lumps.Count && w.BrN < Window.Places; k++)
            {
                var l = lumps[k];
                w.BrA[w.BrN] = new Vector4(l.P0.x, l.P0.y, l.P0.z, l.R);
                w.BrB[w.BrN] = new Vector4(l.P1.x, l.P1.y, l.P1.z, l.Heat * step);
                w.BrC[w.BrN] = new Vector4(l.Soot * step, l.White * step, l.Dust * step, l.Water * step);
                w.BrN++;
                w.Quiet = 0f;
            }
        }

        // ---- the fire a blast leaves on the ground ----
        // A blast gets one window, with cells sized to its fireball (6 m for an 80 t rocket), and every finer window
        // where it stands is taken into it: right for the fireball, which fills it. But a pad explosion with kerosene on
        // board leaves a fire burning on the ground for minutes, flames a few tens of metres tall under a steady black
        // column (research/02, the timeline from 30 s on), and in 6 m cells that fire was four cells across: no flame
        // to be seen and a column of strands (ksp/build/run_s31). So once the fireball has lifted clear, the ground
        // around the wreck gets finer windows, each of half the cell size of the one around it, filled from the blast's
        // window and nested in it exactly as a launch pad's standing windows are nested in each other; the fire burns
        // in the finest of them.
        readonly Dictionary<Window, List<Window>> fires = new Dictionary<Window, List<Window>>();   // a blast's window -> the finer windows inside it, coarsest first

        bool IsFire(Window w) { foreach (var kv in fires) if (kv.Value.Contains(w)) return true; return false; }

        void Refine(Blast b)
        {
            var at = b.Owner;
            if (at == null || !Windows.Contains(at)) { b.Fine = true; return; }
            // the blast's own window, and the finer ones made in it so far (one is made at a time, a few frames apart:
            // two in one frame were a hitch of 100 ms)
            Window top = at; List<Window> made = null;
            foreach (var kv in fires) if (kv.Key == at || kv.Value.Contains(at)) { top = kv.Key; made = kv.Value; }
            // A window may hold several blasts (a rocket's far ends; the capsule that comes down on the wreck seconds
            // later): none of their fireballs may still be in it, and the windows go round the largest one's fire.
            // (First flown, the capsule's own small blast, 1.7 s old, put them round itself six seconds into the big one.)
            foreach (var x in Blasts)
                if (x.Owner == at)
                {
                    if (x.Age <= x.BurstTime + Tune.FireAfter * x.BurnTime) return;
                    if (!x.Solid && (b.Solid || x.Mass > b.Mass)) b = x;
                }
            int levels = Mathf.RoundToInt(Tune.FireLevels);
            if (S.Quality == "low") levels = Mathf.Min(levels, 1);
            int have = made != null ? made.Count : 0;
            Window parent = have > 0 ? made[have - 1] : top;
            bool more = have < levels && 0.5f * parent.Sim.H >= 0.75f * S.Cell - 1e-3f && top.Sim.Ground && !b.Solid && b.Sooty >= 0.15f && b.Bang <= 0.5f && Tune.PoolFire > 0f && top.Sim.Oxy > 0.5f
                        && !(made == null && IsFire(top));
            if (!more) { foreach (var x in Blasts) if (x.Owner == at) x.Fine = true; return; }
            if (have > 0 && parent.Age < 0.4f) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            float hp = parent.Sim.H, h = 0.5f * hp;
            Vector3 size = new Vector3(parent.Sim.Nx, parent.Sim.Ny, parent.Sim.Nz) * h, po = parent.Sim.Origin, ps = parent.Size;
            Vector3 p = parent.ToFrame(b.World);
            // centred on the wreck, on the grid lines of the window around it and inside it, standing on its floor
            var o = new Vector3(po.x + Mathf.Round((p.x - 0.5f * size.x - po.x) / hp) * hp, po.y, po.z + Mathf.Round((p.z - 0.5f * size.z - po.z) / hp) * hp);
            o.x = Mathf.Clamp(o.x, po.x, po.x + ps.x - size.x); o.z = Mathf.Clamp(o.z, po.z, po.z + ps.z - size.z);
            var f = new Window(Kernels, parent, o, 0.5f);
            f.Sim.Ground = true;
            f.Adopt(parent, true);
            f.FadeIn = Tune.FadeInTime;
            f.Fire = true;
            if (Tune.FireLumps > 0.5f) f.LumpCell = top.Sim.H / top.Sim.R;
            f.Phase = Windows.Count;
            Setup(f);
            outer[f] = parent;
            if (made == null) { made = new List<Window>(); fires[top] = made; }
            made.Add(f);
            // turns: the finest every frame, each coarser one half as often
            for (int i = 0; i < made.Count; i++) made[i].Level = made.Count - 1 - i;
            int level = made.Count;
            Window up = top;
            for (int i = 0; i < 4 && up != null; i++) { up.Level = level++; Window o2; up = outer.TryGetValue(up, out o2) ? o2 : null; }
            foreach (var x in Blasts) if (x.Owner == at && !x.Solid) GoesOn(x, f);
            happened += "fire window made; ";
            Debug.Log("[SmokeLab] the fire a blast left gets a finer window, cells of " + h.ToString("0.##") + " m, " + b.Age.ToString("F1") + " s after the blast ("
                      + clock.Elapsed.TotalMilliseconds.ToString("F0") + " ms)");
        }

        /// <summary>A blast's window gives up the finer windows of its ground fire (a new blast needs the whole of it).</summary>
        void Coarsen(Window own)
        {
            List<Window> list;
            if (!fires.TryGetValue(own, out list)) return;
            var copy = new List<Window>(list);
            for (int i = copy.Count - 1; i >= 0; i--)
            {
                foreach (var b in Blasts) if (b.Owner == copy[i]) { GoesOn(b, own); b.Fine = false; }
                if (Windows.Contains(copy[i])) Drop(copy[i]);
            }
            fires.Remove(own);
            int level = 0;
            Window up = own;
            for (int i = 0; i < 4 && up != null; i++) { up.Level = level++; Window o2; up = outer.TryGetValue(up, out o2) ? o2 : null; }
        }

        // ---- where a frame's time goes on the graphics card ----
        // The card works behind the processor, so a stopwatch round a pass times only the asking; the test's own
        // benchmark (each part done 3 and 5 times over) gave figures that contradicted each other while the cost swung
        // between 25 and 70 ms a frame. With ProfileOnce set, one frame is done with the card made to finish after each
        // part (Atlas.Sync), and the parts' times are logged: each window's step, the hand-overs between windows, the
        // lighting's preparation, each window's lighting, the game's own picture, and the smoke's picture pass.
        public bool ProfileOnce;
        int profileTrailAt = -1;                            // (Tune.ProfileTrail: the frame to time part by part)
        bool profiling;
        System.Text.StringBuilder prof;
        readonly System.Diagnostics.Stopwatch profClock = new System.Diagnostics.Stopwatch();
        void Mark(string what, RenderTexture rt, string fmt = "F1")
        {
            if (!profiling) return;
            Atlas.Sync(rt);
            prof.Append(what).Append(' ').Append(profClock.Elapsed.TotalMilliseconds.ToString(fmt)).Append("; ");
            profClock.Reset(); profClock.Start();
        }

        // ---- where a slow frame's time goes on the processor (2026-12-06) ----
        // A launch's ticks are 2 to 4 ms on the processor here, but some are 20 to 50 (session 259's lf1: 26 of 2,482
        // frames, in bursts some 0.6 s apart). Each part of the tick is timed (a stopwatch's reading), and a tick over
        // Tune.SlowTick ms is written out part by part, once in two seconds at most (in the test game, or with log = true).
        readonly System.Diagnostics.Stopwatch tickClock = new System.Diagnostics.Stopwatch();
        readonly string[] tickNames = new string[24];
        readonly double[] tickMs = new double[24];
        readonly double[] tickKB = new double[24];          // (tests) the garbage each part of the tick made, KB
        long monoAtMark = -1;
        int tickN;
        double tickMark;
        int tickSteps;              // (the windows stepped in this tick, and the time their sources took)
        double tickSrcMs;
        float slowTickLogged = -10f;
        void TickMark(string what)
        {
            Proc.Mark(what);
            double now = tickClock.Elapsed.TotalMilliseconds;
            if (tickN < tickNames.Length)
            {
                // (tests: the managed heap's growth over the part too; a part the collector ran in counts none)
                if (tickStatsOn && monoAtTick >= 0)
                {
                    long m = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                    tickKB[tickN] = monoAtMark >= 0 && m >= monoAtMark ? (m - monoAtMark) / 1024.0 : 0.0;
                    monoAtMark = m;
                }
                else tickKB[tickN] = 0.0;
                tickNames[tickN] = what; tickMs[tickN] = now - tickMark; tickN++;
            }
            tickMark = now;
        }
        void TickEnd()
        {
            double total = tickClock.Elapsed.TotalMilliseconds;
            if (tickStatsOn) TickStat(total);
            if (Tune.SlowTick <= 0f || total < Tune.SlowTick || Time.realtimeSinceStartup - slowTickLogged < 2f || !VolumetricExplosions.Lab.Chatty) return;
            slowTickLogged = Time.realtimeSinceStartup;
            var sb = new System.Text.StringBuilder("[SmokeLab] a slow tick on the processor, " + total.ToString("F1") + " ms, " + Windows.Count + " windows: ");
            for (int i = 0; i < tickN; i++) if (tickMs[i] >= 0.3) sb.Append(tickNames[i]).Append(' ').Append(tickMs[i].ToString("F1")).Append("; ");
            sb.Append("(").Append(tickSteps).Append(" steps; the sources ").Append(tickSrcMs.ToString("F1")).Append(" ms) ");
            if (happened.Length > 0) sb.Append("(").Append(happened.Trim()).Append(")");
            Debug.Log(sb.ToString());
        }

        int groundTurn;                                         // (p256) where the windows' looks at their ground go on from

        // (p256, for tests) Each part of the tick over a stretch of ticks: its time in all, its longest and how many ticks it
        // took over 2 ms of; and the windows' looks at their ground (Window.LooksFrom). From TickPartsFrom to TickParts: the test
        // harness asks from ignition to the last picture (h144). Nothing is counted until it is asked for.
        readonly Dictionary<string, double[]> tickStats = new Dictionary<string, double[]>();
        readonly List<string> tickStatOrder = new List<string>();
        int tickStatTicks, tickStatOver;
        double tickStatMs, tickStatLongest;
        bool tickStatsOn;
        // (and the garbage made: the managed heap's use at the tick's start and end, and from one tick's start to the next,
        // the whole game's; a tick or a frame the collector ran in is not counted, its heap having shrunk)
        long monoAtTick = -1, monoAtFrame = -1;
        double garbageTickKB, garbageTickMost, garbageFrameKB, garbageFrameMost;
        int garbageTicks, garbageFrames, garbageCollected;
        void TickGarbageFrom()
        {
            long now = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            if (monoAtFrame >= 0)
            {
                long made = now - monoAtFrame;
                if (made >= 0) { garbageFrames++; garbageFrameKB += made / 1024.0; garbageFrameMost = Math.Max(garbageFrameMost, made / 1024.0); }
                else garbageCollected++;
            }
            monoAtFrame = now; monoAtTick = now; monoAtMark = now;
        }
        public void TickPartsFrom()
        {
            tickStats.Clear(); tickStatOrder.Clear(); tickStatTicks = 0; tickStatOver = 0; tickStatMs = 0.0; tickStatLongest = 0.0; tickStatsOn = true;
            monoAtTick = -1; monoAtFrame = -1; garbageTickKB = garbageTickMost = garbageFrameKB = garbageFrameMost = 0.0; garbageTicks = garbageFrames = garbageCollected = 0;
            Window.LooksFrom();
        }
        void TickStat(double total)
        {
            tickStatTicks++; tickStatMs += total;
            if (monoAtTick >= 0)
            {
                long made = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - monoAtTick;
                if (made >= 0) { garbageTicks++; garbageTickKB += made / 1024.0; garbageTickMost = Math.Max(garbageTickMost, made / 1024.0); }
                monoAtTick = -1;
            }
            if (total > tickStatLongest) tickStatLongest = total;
            if (total > 8.0) tickStatOver++;
            for (int i = 0; i < tickN; i++)
            {
                double[] v;
                if (!tickStats.TryGetValue(tickNames[i], out v)) { v = new double[4]; tickStats[tickNames[i]] = v; tickStatOrder.Add(tickNames[i]); }
                v[0] += tickMs[i];
                if (tickMs[i] > v[1]) v[1] = tickMs[i];
                if (tickMs[i] > 2.0) v[2] += 1.0;
                v[3] += tickKB[i];
            }
        }
        public string TickParts()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(tickStatTicks).Append(" ticks, ").Append(tickStatMs.ToString("F0")).Append(" ms in all, the longest ").Append(tickStatLongest.ToString("F1"))
              .Append(" ms, ").Append(tickStatOver).Append(" over 8 ms; by part (in all, the longest, the ticks it took over 2 ms of): ");
            foreach (var name in tickStatOrder)
            {
                var v = tickStats[name];
                if (v[0] < 0.5 && v[1] < 0.5) continue;
                sb.Append(name).Append(' ').Append(v[0].ToString("F0")).Append(" ms, ").Append(v[1].ToString("F1")).Append(", ").Append((int)v[2]).Append("; ");
            }
            sb.Append("the windows' looks at their ground: ").Append(Window.LooksWhole).Append(" whole (").Append(Window.MsWhole.ToString("F1")).Append(" ms), ")
              .Append(Window.LooksPart).Append(" in part (").Append(Window.ColumnsPart).Append(" columns, ").Append(Window.MsPart.ToString("F1")).Append(" ms), ")
              .Append(Window.LooksSolid).Append(" only their solid cells laid again (").Append(Window.MsSolid.ToString("F1")).Append(" ms); the longest ")
              .Append(Window.MsLongest.ToString("F1")).Append(" ms");
            sb.Append("; garbage made: the air's tick ").Append(garbageTicks > 0 ? (garbageTickKB / garbageTicks).ToString("F1") : "?").Append(" KB a tick (the most ")
              .Append(garbageTickMost.ToString("F0")).Append(" KB), the whole game ").Append(garbageFrames > 0 ? (garbageFrameKB / garbageFrames).ToString("F0") : "?")
              .Append(" KB a frame (the most ").Append(garbageFrameMost.ToString("F0")).Append(" KB), collected in ").Append(garbageCollected).Append(" frames");
            // (and by part of the tick, KB a tick: what makes the air's own)
            if (tickStatTicks > 0)
            {
                sb.Append("; the air's garbage by part, KB a tick:");
                foreach (var name in tickStatOrder)
                {
                    double kb = tickStats[name][3] / tickStatTicks;
                    if (kb >= 0.05) sb.Append(' ').Append(name).Append(' ').Append(kb.ToString("F1")).Append(';');
                }
            }
            return sb.ToString();
        }

        // (and a window's step part by part, Tune.StepParts: FluidSim.Part)
        readonly List<string> partNames = new List<string>();
        readonly Dictionary<string, double> partMs = new Dictionary<string, double>();
        readonly System.Diagnostics.Stopwatch partClock = new System.Diagnostics.Stopwatch();
        void PartMark(string what, RenderTexture rt)
        {
            Atlas.Sync(rt);
            double was;
            if (!partMs.TryGetValue(what, out was)) partNames.Add(what);
            partMs[what] = was + partClock.Elapsed.TotalMilliseconds;
            partClock.Reset(); partClock.Start();
        }

        string happened = "";
        /// <summary>Windows made, merged and dropped in the frame just past (for the test's lag record).</summary>
        public string Happened { get { return happened; } }

        // ---- the trail a rocket leaves ----
        // The follower's windows go with the rocket and hold a few hundred metres of trail under it; the standing
        // window's hold the first few hundred metres over the pad. Between and behind them there was nothing: a trail
        // ended in mid-air. So where the follower's coarsest outer window goes, standing windows of its own size stay:
        // one is made, as a copy, whenever that window is more than half a box from every standing window on its grid
        // (so each overlaps the last by half), keeps taking that window's smoke while the two overlap, and lives on by
        // itself afterwards like any standing window, until nothing has fed it for S.Linger seconds.
        readonly List<Window> boxesNoKeepers = new List<Window>();      // (Tune.PicKeepersOut: the windows hiding the tube then)
        readonly List<Window> keepers = new List<Window>();
        readonly System.Diagnostics.Stopwatch firstClock = new System.Diagnostics.Stopwatch();
        readonly List<Window> farOrder = new List<Window>();        // the windows of the picture's far pass, when one pass is not enough
        readonly List<Window> leave = new List<Window>();           // the near pass's windows whose boxes the far pass leaves alone
        readonly List<int> leaveMask = new List<int>();             // (p211) and the far windows that leave each alone, a bit a window
        readonly List<Window> shadeAll = new List<Window>();        // both passes' windows, for the shadow on the scene (p70)
        readonly List<Window> turns = new List<Window>();           // the windows that would be stepped this frame, where there are more than S.StepsAFrame
        readonly List<Window> ranked = new List<Window>();          // the windows awake, the nearest the camera first (Draw)
        static readonly Comparison<Window> ByTurn = (a, b) => b.Turn.CompareTo(a.Turn);
        static readonly Comparison<Window> ByCoarseness = (a, b) => b.Sim.H.CompareTo(a.Sim.H);
        readonly List<Window> litOrder = new List<Window>();        // the windows in the order their scattered light is solved
        static readonly Comparison<Window> ByNearness = (a, b) =>
        {
            if (a.SeenNow != b.SeenNow) return a.SeenNow ? -1 : 1;          // (p214: the nests the camera sees first)
            int c = a.Near.CompareTo(b.Near); return c != 0 ? c : a.Sim.H.CompareTo(b.Sim.H);
        };
        // (the follower first, then the standing window; but a follower under half a second old after the standing one: its
        // light has had no time to settle, and drawn in the standing chain's place at once the pad's cloud went dark
        // for a frame as it was made)
        // (p83: an outer window just parted from the standing window's after that one, for as long)
        static int Rank(Window w) { return Instance != null && w == Instance.Chase ? (w.Age < Tune.FollowerSettle ? 2 : 0) : Instance != null && w == Instance.Site ? 1 : w.Parted && w.Age < Tune.FollowerSettle ? 3 : 2; }
        // ((session 624) and the older of two as near: a nest counts as near as its largest box, so with the camera inside two
        // blasts' boxes both were 0 m off, neither came first, and neither took the other's air where they met: two airs in
        // one place, each with a wind of its own, one of them drawn.)
        static readonly Comparison<Window> ByFineness = (a, b) =>
        {
            int c = a.Counts.CompareTo(b.Counts); if (c != 0) return c;
            c = Rank(a).CompareTo(Rank(b)); if (c != 0) return c;
            c = a.Near.CompareTo(b.Near); return c != 0 ? c : a.Serial.CompareTo(b.Serial);
        };

        // ---- (Tune.NestShare, session 384) two nests where they meet ----------------------------------------------------
        // Windows of one frame take each other's smoke every frame (Window.TakeFrom); windows of two frames did only when one
        // was made (p95, TakeOthers). The picture draws each point from the first window, by ByFineness, whose box holds it,
        // so where a standing window's nest and a blast's stood side by side, a window of the one hid the other's smoke in
        // its whole box: session 380's fr2b, a Kerbal X flung along the runway, whose fire and smoke ended at a flat face at
        // the standing 2 m window's side and at a flat top. Now each window takes, where they meet, every window of another
        // frame that is drawn in front of it (Window.TakeAcross), in the order that leaves it holding what is drawn at each
        // place; the window drawn there reads that back through its faces from its own outer windows, as a nest's finer
        // window does, and lays a blast of the window behind it as its own (Window.DrawnOver, SetSources).
        readonly List<Window> shareList = new List<Window>(), startList = new List<Window>(), prevOver = new List<Window>();
        readonly HashSet<long> sharesSaid = new HashSet<long>();
        /// <summary>Whether the last picture drew window a in front of window b where both boxes hold a point: the same pass,
        /// a first by ByFineness. (The far pass draws its windows in another frame's near windows' boxes too, both: not so.)
        /// (p211, Tune.CrossPass) And a of the near pass, b of the far one, a first by ByFineness: the far pass leaves a's box
        /// to it there (Draw's holes), so b takes a's state where they meet as in one pass. Until p211 two nests split
        /// between the passes took nothing from each other: session 429's e110f, the standing 4 m window holding the
        /// crash's column as taken before the split, 4.5 kg of soot, drawn over the crash's own windows' 4.1.</summary>
        static bool DrawnBefore(Window a, Window b)
        {
            return a.Pass > 0 && ByFineness(a, b) < 0 && (a.Pass == b.Pass || (Tune.CrossPass > 0.5f && a.Pass == 1 && b.Pass == 2));
        }

        // ---- (p211, Tune.PassJoin, session 431) the picture's two passes, joined where their windows meet ----------------
        // The picture draws each point from the first window, by ByFineness, whose box holds it, but only within one pass;
        // the far pass's picture is laid into the near one's where its smoke lies (p128), whatever the near pass drew there.
        // Two nests split between the passes, a crash's beside the standing chain on the pad (session 429's e110f: from
        // 12 s the crash's 2 m and 4 m windows went to the far pass, the standing 2, 4 and 8 m windows and the follower's
        // three filling the near one), were drawn over each other where they met, and NestShare's takes, which hand each
        // window what is drawn in its place, stopped at the split. Now a window goes to the near pass only with every window
        // drawn in front of it where they meet, and theirs in turn, or it waits for the far one: no far window is drawn in
        // front of a near one, the far pass leaves each near window's box to the far windows drawn behind it there (Draw's
        // holes, a mask a box), and the near windows' takes go on across the passes (DrawnBefore): the picture is the one
        // pass's. What goes to the far pass is what is drawn behind: in e110f the standing 8 m window and the trail windows.
        // (The follower's chain, drawn in the near pass whatever else there is, goes there alone where all it meets does not
        // fit, as before.)
        readonly List<Window> joinWith = new List<Window>();
        /// <summary>(p211) Which pass each awake window of <c>ranked</c> (nearest first) goes to: Pass, order and farOrder.</summary>
        void JoinPasses(int nearMost, float chaseNear)
        {
            int nearCount = 0;
            foreach (var x in ranked)
            {
                if (x.Pass == 1) continue;
                joinWith.Clear(); joinWith.Add(x); x.Pass = 3;           // (3: with x, for now)
                for (int i = 0; i < joinWith.Count && nearCount + joinWith.Count <= nearMost; i++)
                {
                    var y = joinWith[i];
                    foreach (var a in ranked)
                        if (a.Pass == 0 && ByFineness(a, y) < 0 && Meets(a, y)) { a.Pass = 3; joinWith.Add(a); }
                }
                bool fits = nearCount + joinWith.Count <= nearMost;
                foreach (var c in joinWith) c.Pass = fits ? 1 : 0;
                if (fits) nearCount += joinWith.Count;
                else if (chaseNear < 0f && x.Near == chaseNear && x.SeenNow && nearCount < nearMost) { x.Pass = 1; nearCount++; }
            }
            // (more windows awake than the far pass holds besides: the near pass's places left go to the nearest of them, as
            // before p211, whatever is drawn in front of them where they meet, rather than leave them undrawn)
            int left = ranked.Count - nearCount;
            foreach (var x in ranked)
                if (x.Pass != 1 && nearCount < nearMost && left > SmokeView.Max) { x.Pass = 1; nearCount++; left--; }
            int farCount = 0;
            foreach (var x in ranked)
            {
                if (x.Pass == 1) order.Add(x);
                else if (farCount < SmokeView.Max) { x.Pass = 2; farOrder.Add(x); farCount++; }
            }
        }

        /// <summary>(NestShare) Each window's windows of other frames that it is drawn in front of where they meet, by the last
        /// picture (Window.DrawnOver), and those of them it was not in front of before (Window.Inherit).</summary>
        void NoteDrawnOver()
        {
            foreach (var w in Windows)
            {
                prevOver.Clear(); prevOver.AddRange(w.DrawnOver);
                w.DrawnOver.Clear(); w.Inherit.Clear();
                if (Tune.NestShare < 0.5f || w.Asleep || w.Pass == 0) continue;
                foreach (var f in Windows)
                    if (f != w && f.Pass > 0 && !w.SameFrame(f) && DrawnBefore(w, f) && Meets(w, f))
                    {
                        w.DrawnOver.Add(f);
                        // ((session 387) not from one made or woken in the frame of that picture: nothing was drawn from it
                        // before, and it took what it holds there that frame, of this window's. A standing 2 m window took a
                        // blast's 2.5 m and 5 m windows' over its own the frame after they were made, over the 5 m window's
                        // whole box: blocks of their cells in its fire, and a straight line where the 2.5 m window's face had
                        // been, in session 385's g10F and g11, Flight.ShareNests' "starts from")
                        if (!prevOver.Contains(f) && (Tune.InheritFresh > 0.5f || f.AwakeFrames > 1)) w.Inherit.Add(f);
                    }
            }
        }

        /// <summary>
        /// (NestShare) Window w's hand-overs when a window of another frame that the picture draws meets it; false if none does
        /// (then TakeFrom's alone, as before). Each window drawn in front of it where they meet, and its own finer ones that
        /// TakeFrom takes, the last drawn first, so that each place has what the first of them there holds. A window newly
        /// drawn in front of one (woken, made, or the order changed) first takes that one's smoke where they meet, once: that
        /// is what was drawn there.
        /// </summary>
        bool ShareNests(Window w)
        {
            shareList.Clear(); startList.Clear();
            bool fresh = w.AwakeFrames <= 1, again = false;   // (fresh: woken or made this frame, in no picture yet)
            if (!fresh && w.Pass == 0) return false;          // (awake, but in neither pass: not drawn)
            foreach (var f in Windows)
            {
                if (f == w || f.Pass == 0 || f.Going || w.SameFrame(f) || !Meets(w, f)) continue;
                if (fresh ? ByFineness(f, w) < 0 : DrawnBefore(f, w)) shareList.Add(f);
                // ((session 387) nor, new itself, from one as new: it holds what it took this frame, and nothing was drawn
                // from it, NoteDrawnOver)
                else if (fresh ? ByFineness(w, f) < 0 && (Tune.InheritFresh > 0.5f || f.AwakeFrames > 1) : w.Inherit.Contains(f)) startList.Add(f);
            }
            // ((session 616, Tune.FillOnce) the one drawn first has the last word; and one just filled, by windows that may be gone by now, keeps what it has)
            bool filled = Tune.FillOnce > 0.5f && fresh && Time.frameCount - w.Filled <= 1;
            if (Tune.FillOnce > 0.5f) startList.Sort(ByFineness); else startList.Reverse();
            for (int i = startList.Count - 1; i >= 0; i--)
            {
                var f = startList[i];
                if (!filled && !w.TakeAcross(f, true)) continue;
                if (fresh && !w.DrawnOver.Contains(f)) w.DrawnOver.Add(f);
                w.Quiet = Mathf.Min(w.Quiet, f.Quiet);
                if (filled) continue;
                again = true;
                SaidShare(w, f, "starts from");
            }
            w.Inherit.Clear();
            if (shareList.Count == 0 && !again) return false;
            foreach (var f in Windows) if (f != w && !f.Going && f.Sim.H < w.Sim.H && w.CanTake(f)) shareList.Add(f);
            // (Tune.SharePrune, session 387) No take of a window of another frame that a window also on the list holds: one
            // drawn after it in the same pass and awake, whose box holds its box, its cells no coarser than this window's.
            // That one took what is drawn in its box (from the windows drawn before it, of its own frame and of others), so
            // this window gets the same from it, at a size of cell it keeps anyway. Such takes, of a window two or three
            // times finer, with up to 27 points a cell, were the dearest (session 386, ksp/build/take_cost.py). ((p206,
            // Tune.CopySwell) only through a window finer than this one: one of cells alike passes this one its state only
            // where the deep rule gives it the place (p202b), and its copy of the finer window is not held here as one
            // (FluidSim.NoteTaken): session 409's crash 4 m window took the standing 4 m window's copy of the standing 2 m
            // window's fire and burnt it again, 3,074 m3/s made in that box, where the 2 m window made 15.)
            bool pruneFiner = Tune.CopySwell > 0.5f;
            if (Tune.SharePrune > 0.5f && !fresh)
                for (int i = shareList.Count - 1; i >= 0; i--)
                {
                    var x = shareList[i];
                    if (w.SameFrame(x)) continue;
                    bool held = false;
                    for (int j = 0; j < shareList.Count && !held; j++)
                    {
                        var c = shareList[j];
                        held = c != x && !c.Asleep && c.Pass > 0 && c.Pass == x.Pass && c.Sim.H > x.Sim.H
                               && (pruneFiner ? c.Sim.H < 0.99f * w.Sim.H : c.Sim.H <= w.Sim.H)
                               && ByFineness(x, c) < 0 && Within(x, c);
                    }
                    if (held) { shareList.RemoveAt(i); SharesPruned++; }
                }
            shareList.Sort(ByFineness);
            for (int i = shareList.Count - 1; i >= 0; i--)
            {
                var f = shareList[i];
                bool across = !w.SameFrame(f);
                // ((p202) not in the band inside f's faces that f keeps as this one's, Window.TakeBand)
                float inset = across && Window.SeamPair(f, w) && f.DrawnOver.Contains(w) ? Tune.SeamBand : 0f;
                if (!(across ? w.TakeAcross(f, again, inset) : w.TakeFrom(f, again))) continue;
                w.Quiet = Mathf.Min(w.Quiet, f.Quiet);
                if (!w.TookNow) continue;
                again = true;          // (it wrote over what the next ones copied: they copy again)
                if (across) SharesMade++;
                if (across) SaidShare(w, f, "takes");
            }
            return true;
        }
        /// <summary>(NestShare) Copies between windows of two frames made, all told (the log's).</summary>
        public int SharesMade;
        /// <summary>(Tune.SharePrune) Takes left out, another window on the list holding what they would take (the log's).</summary>
        public int SharesPruned;
        /// <summary>(Tune.TakeOnTurn) Frames a window's takes waited for its next step (the log's).</summary>
        public int TakesWaited;

        /// <summary>Whether window a's box lies in window b's, to half of b's cell.</summary>
        static bool Within(Window a, Window b)
        {
            Vector3 lo = b.ToWin(a.CornerWorld), hi = lo + a.Size, s = b.Size;
            float t = 0.5f * b.Sim.H;
            return lo.x >= -t && lo.y >= -t && lo.z >= -t && hi.x <= s.x + t && hi.y <= s.y + t && hi.z <= s.z + t;
        }

        /// <summary>
        /// (Tune.TakeOnTurn, session 387) Whether window w takes from the others this frame: in the frame before it steps
        /// (Due, by its level), or when it is new, or newly drawn in front of another. What it takes, where another window is
        /// drawn in its place, is read by its own step, and the finer windows of its frame read it through their faces, as
        /// they read what it holds of its own, stepped as seldom. An outer window stepped every second or fourth frame took
        /// every frame all the same, its finer window having stepped (Window.TakeFrom's laziness): each take is 0.05 to 0.25
        /// ms on the card, and NestShare's takes were 1 to 2 ms a frame where two nests met (session 386).
        /// </summary>
        bool TakesNow(Window w, bool count = true)
        {
            if (w.AwakeFrames <= 1 || w.Inherit.Count > 0 || w.Level == 0 || !S.SlowOuter) return true;
            if ((Beat + 1 + w.Phase) % Mathf.Max(1, (1 << w.Level) / CardRoom()) == 0) return true;
            if (count) TakesWaited++;
            return false;
        }

        // ---- (p202, Tune.SeamBand, session 401) two nests' windows of cells alike, joined as overset grids -------------------
        // At equal cells the standing nest's window is drawn in front of a blast's (Rank), and since p200 the blast's window took
        // the standing one's whole state in its box every frame. The standing window reads its faces from its own coarser outer
        // window, so a crash's column beside it came in only where the air ran into it; where the air ran out through its face,
        // toward the column (entrainment), the column's smoke, heat and eddies stopped at that face, and what the blast window's
        // step carried across was overwritten by the next take: the column rose along the face cut flat, 180 px of straight
        // side (session 393's n2; METHOD, the straight edge traced). Now the window in front keeps a band inside its faces as
        // the one behind's: it takes that one's state there (Window.TakeBand), first, and that one takes its state only inside
        // the band (ShareNests' inset), each step reading the other's across the band.
        readonly List<Window> bandList = new List<Window>();
        /// <summary>(p202) Bands kept, all told (the log's).</summary>
        public int BandsMade;

        void SeamBands()
        {
            if (Tune.SeamBand <= 0f || Tune.NestShare < 0.5f) return;
            foreach (var w in Windows)
            {
                if (w.Asleep || w.Retire >= 0f || w.DrawnOver.Count == 0) continue;
                if (Tune.TakeOnTurn > 0.5f && !TakesNow(w, false)) continue;
                bandList.Clear();
                foreach (var f in w.DrawnOver) if (Window.SeamPair(w, f)) bandList.Add(f);
                if (bandList.Count == 0) continue;
                // (the last drawn first: where two such windows hold a place, the band is the first's, as the picture draws)
                bandList.Sort(ByFineness);
                bool again = false;
                for (int i = bandList.Count - 1; i >= 0; i--)
                {
                    var f = bandList[i];
                    if (!w.TakeBand(f, Tune.SeamBand, again)) continue;
                    w.Quiet = Mathf.Min(w.Quiet, f.Quiet);
                    if (!w.TookNow) continue;
                    again = true;
                    BandsMade++;
                    SaidBand(w, f);
                }
            }
        }
        readonly HashSet<long> bandsSaid = new HashSet<long>();
        void SaidBand(Window w, Window f)
        {
            long key = ((long)w.Serial << 32) | (uint)f.Serial;
            if (!bandsSaid.Add(key)) return;
            Debug.Log("[SmokeLab] seam band: window " + w.Serial + " (" + w.Sim.H.ToString("0.##") + " m cells) keeps " + Tune.SeamBand.ToString("0.#")
                      + " cells inside its faces" + (w.Sim.Ground ? " (not over its floor)" : "") + " as window " + f.Serial + "'s (" + f.Sim.H.ToString("0.##")
                      + " m cells, of another frame, drawn behind it), which takes its state only inside them (p202)");
        }

        // (p202, Tune.PreTake, for tests) the fields written again after the next steps, before the hand-overs
        string preTakeAt;
        float preTakeTime;

        // (the first time each pair shares: where the other's box is, for the field dumps' books, whose windows are each in
        // their own frame)
        void SaidShare(Window w, Window f, string how)
        {
            long key = ((long)w.Serial << 32) | (uint)f.Serial;
            if (!sharesSaid.Add(key)) return;
            Vector3 lo = w.ToWin(f.CornerWorld) + w.Sim.Origin;
            Debug.Log("[SmokeLab] nest share: window " + w.Serial + " (" + w.Sim.H.ToString("0.##") + " m cells, at " + V(w.Sim.Origin) + ") " + how
                      + " window " + f.Serial + " (" + f.Sim.H.ToString("0.##") + " m cells, of another frame, its low corner at " + V(lo)
                      + " in this one's frame, its origin " + V(f.Sim.Origin) + " in its own) where they meet");
        }
        static string V(Vector3 v) { return "(" + v.x.ToString("F1") + ", " + v.y.ToString("F1") + ", " + v.z.ToString("F1") + ")"; }

        Window Coarsest(Window inner)
        {
            Window o;
            for (int i = 0; i < 8 && inner != null && outer.TryGetValue(inner, out o); i++) inner = o;
            return inner;
        }

        // ---- (p251, Tune.CardGuard) the card's memory guard ----
        int trailCap = -1;                          // the trail windows' number it allows (-1: S.TrailWindows)
        bool cardShort;                             // the card's room short at its last reading: no merges
        float cardClock, roomEasyFor, sinceShed = 99f;
        long guardUsedMB = -1, guardLiveMB = -1;
        /// <summary>(p251) The game's room on the card at the guard's last reading, MB (-1: not known, or the guard off).</summary>
        public long CardRoomMB = -1;
        /// <summary>(p251) The trail windows' number now: S.TrailWindows, or fewer where the card's memory guard has lowered it.</summary>
        public int TrailCap { get { return S == null ? -1 : trailCap >= 0 ? Mathf.Min(trailCap, S.TrailWindows) : S.TrailWindows; } }

        /// <summary>The game's room on the card now, MB: the least of the system's budget for it less what it holds, and the card's own memory less what
        /// every program holds of it; -1 where that is not known, 0 and up otherwise.</summary>
        internal static long RoomOnCard()
        {
            if (!CardMemory.Read()) return -1;
            long room = CardMemory.BudgetMB - CardMemory.UsedMB, all = CardMemory.AllUsedMB;
            // (a card of its own memory only: a processor's graphics keeps a few hundred MB of its own and the rest in the
            // computer's memory, which the counter does not count)
            if (all > 0 && CardMemory.TotalMB >= 2048) room = Math.Min(room, CardMemory.TotalMB - all);
            return Math.Max(room, 0L);
        }
        /// <summary>The room the guard keeps free on the card, MB.</summary>
        internal static long RoomKept() { return Math.Max((long)Tune.CardLowMB, (long)(Tune.CardLowShare * CardMemory.TotalMB)); }

        /// <summary>
        /// (session 630, 2026-12-30) Whether the card has room for a window of so many cells more with the room its guard keeps left over. Two boosters that blew up at once on a laptop card of 8 GB
        /// opened four windows of 64 cells beside the launch's three; the card was full, the game could make no more pictures, and the driver reset it (0x887A0007, and the game with it).
        /// What a cell takes is what the windows there are take now, a cell.
        /// </summary>
        internal bool CardHolds(long cells)
        {
            if (Tune.CardGuard < 0.5f) return true;
            long room = RoomOnCard(), held = 0;
            if (room < 0) return true;
            foreach (var w in Windows) held += (long)w.Sim.Nx * w.Sim.Ny * w.Sim.Nz;
            double each = held > 200000 ? Math.Min(Math.Max((double)(Atlas.LiveBytes - Atlas.SpareBytes) / held, 300.0), 1500.0) : 760.0;
            return room + (Atlas.SpareBytes >> 20) - (long)(cells * each / 1048576.0) >= RoomKept();
        }
        /// <summary>(session 630) Whether the card is so short that nothing new is to be opened on it at all: a blast is the particles' then (Lab.Blast).</summary>
        internal bool CardFull { get { return Tune.CardGuard > 0.5f && CardRoomMB >= 0 && CardRoomMB < RoomKept() / 2; } }
        /// <summary>(session 630) How many flights of this game the card has run short in: "auto" goes so many levels lower in the next (Lab.Level).</summary>
        internal static int RanShort;
        bool saidShort;
        /// <summary>(session 630) The window whose smoke will be missed least goes over to those around it: one that sleeps before one that does not, then the one that has had nothing new for longest; never the
        /// one a craft stands in.</summary>
        bool Shed()
        {
            Window worst = null;
            foreach (var w in Windows)
            {
                if (w.Retire >= 0f || w.Going || w == Site || w == Chase || w.NukeOf != null) continue;
                if (worst == null || w.Asleep && !worst.Asleep || w.Asleep == worst.Asleep && w.Quiet > worst.Quiet) worst = w;
            }
            if (worst == null) return false;
            foreach (var b in Blasts) if (b.Owner == worst && b.Age < b.BurstTime + 1.5f) return false;       // (it is all fire still)
            GoOver(worst, 1.2f);
            return true;
        }

        /// <summary>Whether any window is awake, and whether an engine's smoke goes into one (Flown).</summary>
        internal bool AnyAwake { get { foreach (var w in Windows) if (!w.Asleep) return true; return false; } }
        internal bool AnyFed { get { if (Jets.Count == 0) return false; foreach (var w in Windows) if (!w.Asleep && w.Fed > 0) return true; return false; } }

        /// <summary>
        /// (p251, 2026-12-19, session 583; Tune.CardGuard) Four times a second, the game's room on the card: the least of the
        /// system's budget for it less what it holds, and the card's own memory less what every program holds of it
        /// (CardMemory.AllUsedMB). Short (under a tenth of the card's own memory, Tune.CardLowShare, or Tune.CardLowMB if
        /// more), or the game's figure on the card fallen by more than Tune.CardDropMB that its volumes do not explain (the
        /// system moving its things off the card): the kept textures are freed, merges of trail windows held, and the trail
        /// windows' number lowered by one each time the last one faded could have gone (its fade and half a second), down to
        /// one, the oldest faded out. Easy (Tune.CardEasyMB over short) for ten seconds: the number up by one and the kept
        /// textures' budget back.
        /// </summary>
        void GuardCard()
        {
            if (Tune.CardGuard < 0.5f)
            {
                trailCap = -1; Atlas.SpareLimit = -1; cardShort = false; CardRoomMB = -1;
                return;
            }
            float dt = Time.unscaledDeltaTime;
            sinceShed += dt; cardClock += dt;
            if (cardClock < 0.25f) return;
            float span = cardClock; cardClock = 0f;
            long room = RoomOnCard();
            if (room < 0) { CardRoomMB = -1; cardShort = false; return; }
            long live = Atlas.LiveBytes >> 20;
            bool moved = guardUsedMB >= 0 && guardUsedMB - CardMemory.UsedMB > (long)Tune.CardDropMB + Math.Max(0L, guardLiveMB - live);
            guardUsedMB = CardMemory.UsedMB; guardLiveMB = live;
            CardRoomMB = room;
            // (short of a tenth of the card's own memory, 600 MB at the least: session 583's card moved the game's things
            // off it with 0.7 to 1.5 GB of its 16 free by the counter, the driver's own room and the gaps between the
            // programs' allocations not in it)
            long low = RoomKept();
            cardShort = room < low || moved;
            float fade = Tune.ClimbTubes > 0.5f && Tune.ClimbTubeTake > 0.5f ? Mathf.Clamp(Tune.ClimbTubeFade, 0.5f, 6f) : 6f;
            if (cardShort)
            {
                roomEasyFor = 0f;
                string why = "the card's memory short (room " + room + " MB" + (moved ? ", the game's things moved off it" : "") + "): ";
                if (Atlas.SpareLimit != 0) { Atlas.SpareLimit = 0; Atlas.TrimSpare(); happened += why + "kept volumes freed; "; }
                // (session 630: and under half of what is to be kept free, window after window)
                if (CardFull)
                {
                    if (!saidShort) { saidShort = true; RanShort++; Debug.Log("[SmokeLab] the graphics card is all but full (" + room + " MB left of " + CardMemory.TotalMB + "): fewer windows of simulated air until it has room again"); }
                    if (sinceShed >= 1.2f && Windows.Count > 1 && Shed()) { sinceShed = 0f; happened += why + "a window let go; "; return; }
                }
                if (sinceShed >= fade + 0.5f)
                {
                    int liveKeepers = 0;
                    foreach (var x in keepers) if (x.Retire < 0f) liveKeepers++;
                    int want = Mathf.Max(1, Mathf.Min(TrailCap, liveKeepers) - 1);
                    if (want < TrailCap || liveKeepers > want)
                    {
                        trailCap = want;
                        if (liveKeepers > want)
                            for (int i = 0; i < keepers.Count; i++)
                                if (keepers[i].Retire < 0f) { keepers[i].Retire = fade; keepers[i].RetireSpan = fade; break; }
                        sinceShed = 0f;
                        happened += why + "trail windows to " + trailCap + "; ";
                    }
                }
            }
            else if (room > low + (long)Tune.CardEasyMB)
            {
                roomEasyFor += span;
                if (roomEasyFor >= 10f && (trailCap >= 0 || Atlas.SpareLimit >= 0))
                {
                    roomEasyFor = 0f;
                    Atlas.SpareLimit = -1;
                    if (trailCap >= 0 && ++trailCap >= S.TrailWindows) trailCap = -1;
                    happened += "the card's memory easy (room " + room + " MB): trail windows up to " + TrailCap + ", kept volumes again; ";
                }
            }
            else roomEasyFor = 0f;
        }

        void KeepTrail()
        {
            var top = Coarsest(Chase);
            // (p83: while the follower's coarsest window is still the standing window's own there is no trail to keep)
            if (top == null || top == Chase || !Windows.Contains(top) || Shared(top)) return;
            Vector3 size = top.Size;
            foreach (var w in Windows)
                if (w != top && w.SameGrid(top) && !Around(w, Chase))
                {
                    Vector3 d = w.Sim.Origin - top.Sim.Origin;
                    if (Mathf.Abs(d.x) <= 0.5f * size.x && Mathf.Abs(d.y) <= 0.5f * size.y && Mathf.Abs(d.z) <= 0.5f * size.z) return;
                }
            // (Tune.ProfileTrail: the card made to finish what came before, so that the making below is timed alone)
            if (Tune.ProfileTrail > 0.5f) Atlas.Sync(top.Sim.Vel.Tex);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            double kernelMs = Kernels.GetMs, volumeMs = Atlas.MakeMs;
            int kernelNew = Kernels.GetNew, volumeNew = Atlas.MadeNew;
            var k = new Window(Kernels, top, top.Sim.Origin);
            string cost = "made in " + clock.Elapsed.TotalMilliseconds.ToString("F0") + " ms (its kernels " + (Kernels.GetMs - kernelMs).ToString("F0") + " ms, " + (Kernels.GetNew - kernelNew)
                          + " of them new; its volumes " + (Atlas.MakeMs - volumeMs).ToString("F0") + " ms, " + (Atlas.MadeNew - volumeNew) + " of them new)";
            k.Feeds = false; k.Level = top.Level; k.Phase = Windows.Count;
            if (k.Sim.Ground && S.Terrain && (Tune.GroundCoarse > 0.5f || k.Sim.H <= 8f)) k.ScanGround(false);     // (p232)
            Setup(k);
            if (Tune.TrailLightCopy > 0.5f) k.LightFrom(top);         // (its light the copied window's: SmokeLight.WarmFrom)
            keepers.Add(k);                 // (it is filled later this frame, with the other trail windows, once the windows have stepped and moved)
            // (p213: and now as well, from the window it copies as that one is, so that a merge below, which may take it,
            // takes smoke rather than an empty box; taken again later this frame where the copied window has stepped)
            if (Tune.TrailFreshKept > 0.5f) k.TakeFrom(top);
            happened += "trail window made; ";
            if (Tune.ProfileTrail > 0.5f)
            {
                Atlas.Sync(k.Sim.Vel.Tex);
                Debug.Log("[SmokeLab] trail window made: its making, filling and the card's part of them " + clock.Elapsed.TotalMilliseconds.ToString("F1") + " ms, "
                          + (Atlas.MadeNew - volumeNew) + " volumes new, " + (Kernels.GetNew - kernelNew) + " kernels new");
            }
            if (Tune.ProfileTrail > 0.5f) profileTrailAt = Time.frameCount + Mathf.RoundToInt(Tune.ProfileTrail) - 1;
            if (VolumetricExplosions.Lab.Chatty) Debug.Log("[SmokeLab] trail window " + keepers.Count + " made, cells of " + k.Sim.H.ToString("0.#") + " m, its floor at " + k.Sim.Origin.y.ToString("F0") + " m, " + cost);
            // No more than so many. The two oldest of one cell size become one window of twice the cell size (twice the
            // box: it holds both), so the same number of windows holds a trail that grows longer and coarser towards
            // its old end, which is the far end; only when nothing can be merged does the oldest go, fading.
            int live = 0;
            foreach (var x in keepers) if (x.Retire < 0f) live++;
            // (p251: so many as the card's memory guard allows, and no merge while the card is short: a merge makes its
            // window before the two it takes go)
            for (int guard = 0; guard < 8 && live > TrailCap; guard++)
            {
                if (!cardShort && MergeOldest(Tune.TrailFreshKept > 0.5f ? k : null)) { live--; continue; }
                // (p219b, Tune.ClimbTubeFade: under the climb's tube, which has taken the window's trail as it draws it, faded out
                // sooner than the six seconds a trail window otherwise fades over, the picture going over to the tube meanwhile)
                float fade = Tune.ClimbTubes > 0.5f && Tune.ClimbTubeTake > 0.5f ? Mathf.Clamp(Tune.ClimbTubeFade, 0.5f, 6f) : 6f;
                for (int i = 0; i < keepers.Count; i++)
                    if (keepers[i].Retire < 0f) { keepers[i].Retire = fade; keepers[i].RetireSpan = fade; live--; break; }
            }
        }

        /// <summary>
        /// (session 613, Tune.ClimbBody) Whether the flown craft's trail is laid as a body of its own now (ClimbTrail): fast enough and off the
        /// ground, with another mod to draw its flames. A craft that slows down again keeps it until it has nearly stopped.
        /// </summary>
        internal bool Riding;
        /// <summary>(session 630) Trails of their own are laid for the craft that fly on by themselves too (ClimbTrail.Others).</summary>
        public bool Trailing { get; private set; }
        /// <summary>Whether the window that stands on the ground has the smoke made there: all of it but its top.</summary>
        bool Stood(Vector3d at)
        {
            Window site = Standing;
            if (site == null || site.Asleep || site.Body != FlightGlobals.currentMainBody) return false;
            Vector3 p = site.ToFrame(at) - site.Sim.Origin, size = site.Size;
            return p.y <= 0.7f * size.y && p.y >= 0f && p.x >= 0f && p.z >= 0f && p.x <= size.x && p.z <= size.z;
        }
        bool canRide;                                          // (session 615) it is nearly fast enough: sooner that than a follower for a few tenths of a second
        void Ride()
        {
            var v = FlightGlobals.ActiveVessel;
            bool can = Tune.ClimbBody > 0.5f && !Climb.Failed && S != null && S.OnePass && HostFlames && Tune.ClimbTubes > 0.5f && v != null && v.mainBody != null && v.mainBody.atmosphere && Kernels != null && Kernels.Has("body") && Kernels.Has("bodyrow");
            canRide = false;
            Trailing = can && Tune.BodyOthers > 0.5f;
            if (!can) { Riding = false; return; }
            float speed = (float)v.srfSpeed, high = v.heightFromTerrain >= 0f ? v.heightFromTerrain : (float)v.altitude;
            canRide = speed > 0.7f * Tune.BodyFrom && high > 80f;
            Riding = Riding ? speed > 0.6f * Tune.BodyFrom && high > 40f : speed > Tune.BodyFrom && high > 80f;
        }

        /// <summary>Whether its engines have left the standing window by its top, or stand in none: until then its smoke is that window's.</summary>
        bool Left(Vessel v)
        {
            Window site = Standing;
            if (site == null || site.Asleep || site.Body != v.mainBody) return true;
            Vector3d at = Vector3d.zero;
            double m = 0.0;
            foreach (var j in Said) if (j.Active && j.Mdot > 0f) { at += j.Pos * j.Mdot; m += j.Mdot; }
            if (m <= 0.0) return true;
            Vector3 p = site.ToFrame(at / m) - site.Sim.Origin, size = site.Size;
            return p.y > 0.7f * size.y || p.x < 0f || p.z < 0f || p.x > size.x || p.z > size.z;
        }

        /// <summary>
        /// (p218, Tune.ClimbTubes) The flown craft's engines this frame, together: their flow-weighted place, their velocity, and
        /// the soot (the windows' law: by the air's thinness, Window.SetSources), white smoke, water and heat they make a second,
        /// laid as one tube (Tubes.FeedClimb). Not where the air is thinner than Tune.ClimbTubeThin Pa.
        /// </summary>
        Func<Vector3d, bool> stoodAt;
        void FeedClimb()
        {
            var v = FlightGlobals.ActiveVessel;
            if (v == null || v.mainBody == null || !v.mainBody.atmosphere) return;
            float pres = (float)(v.mainBody.GetPressure(v.altitude) * 1000.0);
            if (Riding || Trailing)
            {
                Climb.Begin();
                if (pres >= Tune.BodyThin || !Riding) Climb.Ground(v.altitude - Math.Max(v.heightFromTerrain >= 0f ? v.heightFromTerrain : v.altitude, 0.0));
                if (Riding && pres >= Tune.BodyThin && Left(v)) Climb.Feed(v, Said, pres);
                if (Trailing) Climb.Others(Said, v.mainBody, stoodAt ?? (stoodAt = Stood));
                Climb.Lay(v.mainBody);
            }
            if (Riding) return;
            if (pres < Tune.ClimbTubeThin) return;
            float high = Exhaust.SootLeft(pres);                // (p247)
            double flow = 0.0, soot = 0.0, white = 0.0, water = 0.0, heat = 0.0;
            Vector3d at = Vector3d.zero;
            Vector3 vel = Vector3.zero;
            foreach (var j in Said)
            {
                if (!j.Active || j.Tail || j.Mdot <= 0f || j.Kind == null) continue;
                double m = j.Mdot;
                flow += m; at += j.Pos * m; vel = j.Vel;
                soot += m * Mathf.Lerp(j.Kind.Soot, j.Kind.SootHigh * Tune.SootHighMul, high); white += m * j.Kind.White; water += m * j.Kind.Vapor; heat += m * j.Kind.Heat;
            }
            if (flow <= 0.0) return;
            if (Site == null && stood != null && !Left(v)) return;      // (a blast's window holds it all)
            Tubes.FeedClimb(unchecked((int)v.persistentId) ^ 0x5C1B0000, v.mainBody, at / flow, (Vector3d)vel, (float)soot, (float)white, (float)water, (float)heat);
        }

        bool MergeOldest(Window fresh)
        {
            // (p213, Tune.TrailFreshKept: not the window KeepTrail has just made while another pair can be merged. The
            // furthest pair from a camera on the ground is the newest, so the new window was the one merged, before it
            // took its smoke (later in the frame): the merged window took it empty, and while it went, unstepped and
            // never filled, the merged window took its emptiness again at each of its own steps, and every coarser window
            // took the gap in turn. Session 449: a gap every second trail window, a bead every 530 m up the whole trail.
            // Left out, it keeps the newest stretch of the trail in its fine cells as well. With nothing else to merge, as
            // with one or two trail windows, it is merged as before, KeepTrail having filled it first.)
            int pick = PairToMerge(fresh);
            if (pick < 0 && fresh != null) pick = PairToMerge(null);
            if (pick >= 0)
            {
                int i = pick;
                Window a = keepers[i], b = keepers[i + 1];
                float h2 = a.Sim.H * 2f;
                Vector3 size = a.Size, o = a.Sim.Origin - new Vector3(0.5f * size.x, 0f, 0.5f * size.z);
                o = new Vector3(Mathf.Floor(o.x / h2) * h2, Mathf.Floor(o.y / h2) * h2, Mathf.Floor(o.z / h2) * h2);
                if (Tune.ProfileTrail > 0.5f) Atlas.Sync(a.Sim.Vel.Tex);
                var mclock = System.Diagnostics.Stopwatch.StartNew();
                int mNew = Atlas.MadeNew;
                var m = new Window(Kernels, a, o, 2);
                m.Feeds = false; m.Level = a.Level + 1; m.Phase = Windows.Count;
                Setup(m);
                m.GentleFirst = Tune.TrailLightCopy > 0.5f;
                m.TakeFrom(a); m.TakeFrom(b);
                if (Tune.ProfileTrail > 0.5f)
                {
                    Atlas.Sync(m.Sim.Vel.Tex);
                    Debug.Log("[SmokeLab] trail windows merged: the new one's making, filling and the card's part of them " + mclock.Elapsed.TotalMilliseconds.ToString("F1")
                              + " ms, " + (Atlas.MadeNew - mNew) + " volumes new");
                }
                keepers.Insert(i, m);
                // (the two go a second later, unfaded: by then the new one has been lit, and it shows the same smoke)
                a.Retire = 1f; a.RetireSpan = 0f; b.Retire = 1f; b.RetireSpan = 0f;
                happened += "two trail windows merged; ";
                if (VolumetricExplosions.Lab.Chatty) Debug.Log("[SmokeLab] two trail windows of " + a.Sim.H.ToString("0.#") + " m cells merged into one of " + h2.ToString("0.#") + " m"
                                                               + (a == fresh || b == fresh ? ", the one just made among them" : ""));
                return true;
            }
            return false;
        }

        /// <summary>Of the trail windows next to each other in keepers, the pair MergeOldest merges (the index of its first),
        /// leaving out any pair with <paramref name="skip"/>; -1 if none.</summary>
        int PairToMerge(Window skip)
        {
            // (the pair furthest from the camera, not the oldest: seen from the ground the old end of a trail is the near
            // one, and merged there first it stood as a smooth fat column over the pad after a minute)
            var cam = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
            int pick = -1; float most = -1f;
            for (int i = 0; i + 1 < keepers.Count; i++)
            {
                Window a = keepers[i], b = keepers[i + 1];
                // (up to cells of 128 m: the far end of a trail 12 km long is a line a few pixels wide)
                // (p218: with the climb's tube, up to Tune.ClimbTubeCell: the oldest trail window is dropped instead, and the tube
                // drawn where it was)
                float most2 = Tune.ClimbTubes > 0.5f ? Mathf.Max(Tune.ClimbTubeCell, 1f) : 128f;
                if (a.Retire >= 0f || b.Retire >= 0f || !a.SameGrid(b) || a.Sim.H * 2f > most2 + 0.01f) continue;
                if (skip != null && (a == skip || b == skip)) continue;
                float d = cam != null ? Mathf.Min(a.Distance(cam.transform.position), b.Distance(cam.transform.position)) + 1f : keepers.Count - i;
                // (a finer pair before a coarser one at the same distance: there is more to gain)
                d /= a.Sim.H;
                if (d > most) { most = d; pick = i; }
            }
            return pick;
        }

        /// <summary>
        /// What the smoke did in the frame just drawn, as one line of a table: the frame's number, the game's clock, where
        /// the space centre stands in the game's own coordinates (it jumps when the game moves its origin), then each
        /// window with what was done to it, then windows made and dropped. A test film saves one line a frame beside its
        /// pictures, so that when ksp/look.py film finds a pop in one frame, what happened in that frame can be read off.
        /// </summary>
        public string FrameNote()
        {
            var sb = new StringBuilder();
            var sc = SpaceCenter.Instance != null ? SpaceCenter.Instance.transform.position : Vector3.zero;
            sb.Append(Frames).Append(',').Append(Time.time.ToString("F3")).Append(',').Append((1000f * Time.unscaledDeltaTime).ToString("F1")).Append(',')
              .Append(sc.x.ToString("F2")).Append(' ').Append(sc.y.ToString("F2")).Append(' ').Append(sc.z.ToString("F2")).Append(',');
            foreach (var w in Windows)
            {
                sb.Append(w.Sim.H.ToString("0.#")).Append(w == Site ? "m site" : w == Chase ? "m follower" : IsOuter(w) ? "m outer" : keepers.Contains(w) ? "m trail" : "m own");
                if (w.Asleep) sb.Append(" asleep");
                if (w.SteppedNow) sb.Append(" stepped");
                if (w.Lit) sb.Append(" lit");
                if (w.MovedNow != Vector3Int.zero) sb.Append(" moved ").Append(w.MovedNow.x).Append(' ').Append(w.MovedNow.y).Append(' ').Append(w.MovedNow.z);
                if (w.Light.Fade < 1f) sb.Append(" fading ").Append(w.Light.Fade.ToString("F2"));
                if (w.Presence < 1f) sb.Append(" coming ").Append(w.Presence.ToString("F2"));   // (p95's fade-in: the picture going over to it; p208b)
                if (!w.Asleep) sb.Append(w.Pass == 1 ? " near" : w.Pass == 2 ? " far" : " undrawn");
                sb.Append(" | ");
            }
            sb.Append(',').Append(happened);
            return sb.ToString();
        }

        // (p208b) The picture's uFallSeam: Tune.FallSeam 1 only while some window is coming in (Window.Presence below 1,
        // p95's fade-in), 0 otherwise. (p208c: the whole chain's handover; where no window comes in it draws what the
        // two windows did before, but for where a third window's face lies in a settled window's three cells.) view.comp
        // tests each sample's two windows itself, so to a card that reads the value as it comes this changes nothing; a
        // driver that folds held-still values into the program (NVIDIA's, p179) can leave p208's work out of it while
        // nothing comes in, as it can with 0. Session 412's launch bench, four rounds at 26 s: 42.4, 42.1, 41.7 and 26.1 ms
        // without p208, 44.3, 43.9, 38.8 and 33.7 with it, the drop in the last rounds most likely the driver's folding
        // (untested), and there p208 cost 29%, not 4%. (Values over 1.5 are given as they are: 2 always, 3 always in p208c's
        // order, for tests, p208d.)
        float FallSeamNow()
        {
            if (Tune.FallSeam > 1.5f || Tune.FallSeam < 0.5f) return Tune.FallSeam;
            foreach (var w in Windows) if (w.Presence < 1f) return Tune.FallSeam;
            return 0f;
        }

        void Drop(Window w)
        {
            happened += "dropped a " + w.Sim.H.ToString("0.#") + " m window; ";
            Windows.Remove(w);
            keepers.Remove(w);
            foreach (var x in Windows) x.Forget(w);
            Window mine;
            if (outer.TryGetValue(w, out mine)) outer.Remove(w);              // its outer window lives on, on its own clock
            // (a ground fire's fine window: the fire goes back to the window around it; a blast's window with such
            // windows inside it: they live on by themselves)
            if (IsFire(w))
            {
                foreach (var kv in fires) kv.Value.Remove(w);
                if (mine != null && Windows.Contains(mine)) foreach (var b in Blasts) if (b.Owner == w) GoesOn(b, mine);
            }
            fires.Remove(w);
            // (every window it was the outer window of: since p83 the follower and the standing window can share one)
            var unlink = new List<Window>();
            foreach (var kv in outer) if (kv.Value == w) unlink.Add(kv.Key);
            foreach (var inner in unlink) outer.Remove(inner);
            if (Site == w) Site = null;
            if (Chase == w) Chase = null;
            foreach (var b in Blasts) if (b.Owner == w) b.Age = 1e9f;
            w.Release();
        }

        /// <summary>One frame's work, asked for by the host once everything that feeds it has been said (the explosions mod's Air.LateUpdate).</summary>
        /// <summary>The passes the graphics card was given between the last two of the engine's frames (Kernel.Runs; p90).</summary>
        public int PassesLastFrame;
        int runsMark;
        public void Tick()
        {
            CardLost.Look();
            Window.Laid.Clear();                                       // (p142: filled again as the windows lay their jets this frame)
            if (broken || S == null || !S.Enabled) { Said.Clear(); Puffs.Clear(); mistPuffs.Clear(); mistOf.Clear(); return; }
            Kernel.Repeat = Mathf.Clamp(Mathf.RoundToInt(Tune.SlowCard), 1, 64);
            // (p90: the passes drawn since the last frame's start: its steps, hand-overs, lighting and the smoke's picture)
            PassesLastFrame = Kernel.Runs - runsMark; runsMark = Kernel.Runs;
            // (p104: the puffs that burn, kept for the picture, which is drawn after they are cleared)
            puffFires.Clear();
            if (Tune.PuffFlames > 0.5f) foreach (var pf in Puffs) if (pf.Fire > 0.01f && pf.Heat > 0f) puffFires.Add(pf);
            // (p145c: the smoke screens' burning pellets, said with the host's puffs)
            if (pellets.Count > 0)
            {
                try { TickPellets(); }
                catch (Exception e) { pellets.Clear(); Debug.LogError("[SmokeLab] smoke screen pellets stopped after an error: " + e); }
            }
            // (p147: BD Armory's hits being laid into windows)
            if (hits.Count > 0)
            {
                try { TickHits(); }
                catch (Exception e) { hits.Clear(); Debug.LogError("[SmokeLab] hits' puffs stopped after an error: " + e); }
            }
            // (p169: blasts' vapour being laid into windows)
            if (mists.Count > 0)
            {
                try { TickMists(); }
                catch (Exception e) { mists.Clear(); Debug.LogError("[SmokeLab] blasts' vapour stopped after an error: " + e); }
            }
            // (p218, Tune.ClimbTubes) the flown craft's engines laid as a tube as well, from this frame's jets
            Ride();
            if (Tune.ClimbTubes > 0.5f && S.OnePass && !Tubes.Failed && Said.Count > 0)
            {
                try { FeedClimb(); }
                catch (Exception e) { Tune.ClimbTubes = 0f; Debug.LogError("[SmokeLab] the climb's tube stopped after an error: " + e); }
            }
            try { Frame(); }
            finally { Said.Clear(); Puffs.Clear(); mistPuffs.Clear(); mistOf.Clear(); }
            // (p143: the missile trails' oldest nodes dropped, and the camera's hook made for them where no window is)
            if (Tubes.Any)
            {
                try { Tubes.Step(); if (FlightGlobals.ready) MakeHook(); }
                catch (Exception e) { Tubes.Failed = true; Tubes.Clear(); Debug.LogError("[SmokeLab] the missile trails stopped after an error (the old engine's from now on): " + e); }
            }
            // (session 613) the flown craft's trail
            if (Climb.Any)
            {
                try { Climb.Step(SmokeLab.Tubes.ClimbLife()); if (FlightGlobals.ready) MakeHook(); }
                catch (Exception e) { ClimbFailed(e); }
            }
            // (session 612) the blasts with no air round them
            if (Airless.Any)
            {
                try { Airless.Step(); if (FlightGlobals.ready) MakeHook(); }
                catch (Exception e) { AirlessFailed(e); }
            }
            try { Gas.Tick(Airless); }
            catch (Exception e) { Gas.Failed = true; Gas.Release(); Debug.LogError("[SmokeLab] the sound of a blast's gas stopped after an error (the game's bangs at once from now on): " + e); }
            // (the camera's hook only while there is something to draw: with it on, the game draws its whole picture into a
            // picture of its own first and copies it, every frame, smoke or no smoke)
            if (hook != null)
            {
                bool any = (Tubes.Any || Climb.Any) && S.OnePass || Airless.Any;
                if (!any) foreach (var w in Windows) if (!w.Asleep) { any = true; break; }
                if (hook.enabled != any) hook.enabled = any;
            }
        }

        /// <summary>
        /// The windows' wind this frame (Window.Wind, in a window's axes: x east or west, y up, z north): the engine's own file's
        /// breeze, blowing from its compass direction; or, where that asks for none, the host's, the game's axes turned into a
        /// window's (p151b: or into the same axes at the craft where no window is awake, Window.UpdateFrame's way, for the
        /// columns and trails then).
        /// </summary>
        void SetWind(Vessel v)
        {
            // (p151c: the windows' axes are x west and z south (Cross(the planet's axis, up), as Window and Tubes make them), so a
            // wind from the compass direction WindFrom blows along +(sin, 0, cos) of it in them, as NaturalWeather's east and north
            // turned round. Until p151c the sign was the other way: a wind "from 270" blew the windows' and tubes' smoke west,
            // ksp/build/run_s246's fdw)
            Window.Wind = S.Wind * new Vector3(Mathf.Sin(S.WindFrom * Mathf.Deg2Rad), 0f, Mathf.Cos(S.WindFrom * Mathf.Deg2Rad));
            if (!HostWindSet || S.Wind > 0f) return;
            Vector3 hw;
            if (Windows.Count > 0) hw = Windows[0].DirToWin(HostWind);
            else if (v != null && v.mainBody != null)
            {
                var b = v.mainBody;
                Vector3d ey = (v.GetWorldPos3D() - b.position).normalized, ex = Vector3d.Cross(b.bodyTransform.up, ey);
                if (ex.sqrMagnitude < 1e-6) ex = Vector3d.Cross(b.bodyTransform.right, ey);
                ex = ex.normalized;
                Vector3d ez = Vector3d.Cross(ex, ey).normalized, d = HostWind;
                hw = new Vector3((float)Vector3d.Dot(d, ex), 0f, (float)Vector3d.Dot(d, ez));
            }
            else return;
            hw.y = 0f;
            Window.Wind = hw;
        }

        /// <summary>The camera's hook, on the flight camera (made anew where that is another camera than it was).</summary>
        void MakeHook()
        {
            var cam = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
            if (cam != null && (hook == null || hook.gameObject != cam.gameObject))
            {
                if (hook != null) Destroy(hook);
                hook = cam.gameObject.AddComponent<SmokeCamera>();
            }
        }

        void Frame()
        {
            try
            {
                Proc.From("tick");
                tickClock.Reset(); tickClock.Start(); tickMark = 0.0; tickN = 0; tickSteps = 0; tickSrcMs = 0.0;
                Kernel.StampFrame(true); Kernel.StampFor("made");
                if (tickStatsOn) TickGarbageFrom();
                if (!FlightGlobals.ready) return;
                // (no vessel being flown, after a crash say, does not stop the smoke that is already there)
                var v = FlightGlobals.ActiveVessel;
                // One window's worth of volumes made a few seconds into each flight where there is air, and set aside (Atlas.cs
                // keeps them): a blast's window is then made of them in the frame of the blast, whatever is being flown. (Place
                // does the same for a rocket's own windows; a plane or a rover has none of those.)
                if (S.Spare && !spared && v != null && !v.packed && Time.timeSinceLevelLoad > 4f && v.mainBody.atmosphere && v.mainBody.GetPressure(v.altitude) > 1.0)
                {
                    spared = true;
                    new Window(Kernels, v.mainBody, GroundUnder(v), S.Nx, S.Ny, S.Nz, S.Cell).Release();
                }
                // (p151b: the wind first, before the return just below: a still fire's column or a missile's trail with no window
                // awake drifts on it too; in session 245 a column in a 5 m/s wind stood straight, Window.Wind never set: no
                // window, blast or jet was there)
                SetWind(v);
                if (Windows.Count == 0 && Blasts.Count == 0 && Said.Count == 0 && Thumps.Count == 0 && Nukes.Count == 0) return;      // nothing to simulate: nothing is made
                var world = v != null ? v.mainBody : Windows.Count > 0 ? Windows[0].Body : Blasts.Count > 0 ? Blasts[0].Body : FlightGlobals.currentMainBody;
                if (world == null) return;
                // (p86, Tune.KeepOtherWorlds 0: windows and blasts on another world than the craft's are dropped. Left over
                // from before a jump there (a cheat's "set position", the harness's drop on Duna) they cannot be seen from
                // here, and each window costs a step and a lighting every frame; and the picture is drawn in the frame of
                // its finest window (View.Draw), so one of these, ten thousand million metres off, put every box and ray
                // out by a kilometre: session 169's Duna crash, with the high level's pad windows left on Kerbin (2, 4 and
                // 8 m against the blast's 3.5, placed at the pad just before the drop), made its smoke and drew none of it
                // from 22 to 34 s.)
                if (Tune.KeepOtherWorlds < 0.5f)
                {
                    for (int i = Windows.Count - 1; i >= 0; i--)
                        if (Windows[i].Body != world)
                        {
                            Debug.Log("[SmokeLab] a " + Windows[i].Sim.H.ToString("0.#") + " m window on " + (Windows[i].Body != null ? Windows[i].Body.bodyName : "no world")
                                      + " dropped: the craft is at " + world.bodyName);
                            Drop(Windows[i]);
                        }
                    for (int i = Blasts.Count - 1; i >= 0; i--) if (Blasts[i].Body != world) { DropShards(Blasts[i]); Blasts.RemoveAt(i); }
                    for (int i = Nukes.Count - 1; i >= 0; i--) if (Nukes[i].Body != world) Nukes.RemoveAt(i);       // (p154)
                }
                MakeHook();
                bool air = v == null || v.mainBody.atmosphere && v.mainBody.GetPressure(v.altitude) > 1.0;       // kPa: enough air for smoke to hang in
                if (FlightDriver.Pause || Time.timeScale <= 0f) return;
                // (Under the game's physical time warp, two to four times, a frame is that many frames' worth of the game's
                // clock: the air's step may then be twice as long as otherwise, so that at up to four times at sixty frames
                // a second the smoke keeps the game's time. Held to a thirtieth of a second, it ran at two thirds of the
                // game's speed at three times and at half of it at four.)
                bool quick = TimeWarp.WarpMode == TimeWarp.Modes.LOW && TimeWarp.CurrentRate > 1.5f;
                // (p155b, Tune.FrameStep: as long as the frame up to that, 1/30 s until now)
                float dt = Mathf.Clamp(Time.deltaTime, 1f / 240f, quick ? 1f / 15f : Mathf.Clamp(Tune.FrameStep, 1f / 60f, 0.1f));
                // Time warp on rails: the game's clock runs so many times faster than the frames. The air cannot be stepped
                // through hours in a frame, and need not be: what burns, and how long a window is kept, go by the game's
                // clock, so a fire is out and its smoke faded and gone after as much of the game's time as without the
                // warp. (Going by the frames, a blast's column ten seconds old would still stand and burn after three
                // hours of warp: so the old particles did, the owner's GitHub report of 2026-11-28, Volumetric Explosions #6.)
                float rails = TimeWarp.WarpMode == TimeWarp.Modes.HIGH && TimeWarp.CurrentRate > 1.5f ? TimeWarp.CurrentRate : 1f;
                Frames++;
                if (Time.captureFramerate > 0) { if (pinnedAt != Time.captureFramerate) { pinnedAt = Time.captureFramerate; pinFrames = 0; } pinFrames++; }      // (p196b)
                else pinnedAt = 0;
                happened = "";
                // (p208b: and under Settings.Hold, the windows' ages held too: a held bench's settings are each drawn with the windows
                // coming in as far as at its start. Session 413's benches aged them on: the made-up crash's 4 m outer window, 1 s
                // old at 2 s, was fully in after the bench's first round.)
                foreach (var w in Windows) { w.SteppedNow = false; w.MovedNow = Vector3Int.zero; if (!S.Hold) w.Age += dt; }

                // the settings file is read again when it changes, so the look can be tuned while the game runs
                if (Frames % 30 == 0)
                {
                    var stamp = File.Exists(SettingsPath) ? File.GetLastWriteTimeUtc(SettingsPath) : DateTime.MinValue;
                    if (stamp != settingsStamp)
                    {
                        settingsStamp = stamp;
                        var fresh = Settings.Load(SettingsPath);
                        bool again = fresh.Reset != S.Reset || fresh.Nx != S.Nx || fresh.Ny != S.Ny || fresh.Nz != S.Nz || fresh.Cell != S.Cell
                                     || fresh.Outer != S.Outer || fresh.Terrain != S.Terrain || fresh.SiteLevels != S.SiteLevels || fresh.ChaseLevels != S.ChaseLevels;
                        S = fresh;
                        if (again) for (int i = Windows.Count - 1; i >= 0; i--) Drop(Windows[i]);
                        Debug.Log("[SmokeLab] settings read again" + (again ? ", windows started afresh" : ""));
                        if (!S.Enabled) return;
                    }
                }
                TickMark("settings");
                SetWind(v);                                 // (again: the settings may have been read afresh just above)
                Window.Blow(Planetarium.GetUniversalTime());
                // the nozzles the host said. Whether the craft being flown has an engine that runs or may: its windows are
                // placed and kept for that, and let go when it has had none for as long as a window lingers.
                Jets.Clear();
                bool wanted = false;
                foreach (var j in Said) { if (j.Active) wanted = true; if (j.Mdot > 1e-3f && j.Kind != null) Jets.Add(j); }
                Sources.HideStockSmoke = S.HideStockSmoke;
                Sources.Scene(Jets.Count > 0);
                TickMark("the game's smoke");
                // what the windows are placed around: where the flown vessel's exhaust leaves it
                Vector3d focus = v != null ? v.GetWorldPos3D() : Vector3d.zero;
                double mass = 0; Vector3d sum = Vector3d.zero;
                Vector3d jetWay = Vector3d.zero;
                foreach (var j in Jets) if (j.Active) { sum += j.Pos * j.Mdot; mass += j.Mdot; jetWay += (Vector3d)j.Dir * j.Mdot; }
                if (mass > 0) focus = sum / mass;
                // (p249, Tune.FollowJet) what the follower and its outer windows keep in their upper part: the jets' hand-over,
                // where the grid's smoke begins, by the follower's own reckoning of it last frame (Window.HandOver)
                Vector3d chaseAt = focus;
                if (Tune.FollowJet > 0.5f && Chase != null && mass > 0 && Chase.HandOver > 0f && jetWay.sqrMagnitude > 1e-12)
                    chaseAt = focus + jetWay.normalized * Mathf.Min(Chase.HandOver, Tune.FollowJetMost);
                Sources.Cluster(Jets, Mathf.Max(2.5f, 1.2f * S.Cell), 5);
                bool bursting = false;
                // (several blasts waiting for a window, as when a rocket's parts all go in one frame but lie more than
                // 12 m apart: the largest gets its window first, and the others then find room in it. In the order they
                // came, a small one got a window of its own that the large one's replaced a tenth of a second later:
                // two windows made in the frame of the explosion, 110 ms each, where one does.)
                int waiting = 0;
                foreach (var b in Blasts) if (b.Owner == null) waiting++;
                if (waiting > 1) Blasts.Sort((x, y) => (x.Owner == null ? x.Mass : -1f).CompareTo(y.Owner == null ? y.Mass : -1f));
                for (int i = Blasts.Count - 1; i >= 0; i--)
                {
                    var b = Blasts[i];
                    if (b.Owner == null)
                    {
                        b.Hold += dt;                                  // a few frames for the rest of the wreck to join it
                        if (b.Hold >= 0.06f) Assign(b);
                        continue;
                    }
                    if (b.Age <= b.BurstTime) bursting = true;
                    b.Age += dt * rails;
                    if (!b.BurstLogged && b.Age > b.BurstTime + 0.5f && VolumetricExplosions.Lab.Chatty)      // (p246: the tests' and a player's log setting only)
                    {
                        b.BurstLogged = true;
                        Debug.Log("[SmokeLab] a blast's burst (" + b.Mass.ToString("0.#") + " kg): " + b.BurstLaid.ToString("0.0000") + " s laid of " + b.BurstTime.ToString("0.0000")
                                  + " (" + (b.BurstTime > 0f ? b.BurstLaid / b.BurstTime : 0f).ToString("0.00") + "), frames of " + (1000f * dt).ToString("0.0") + " ms");
                    }
                    FlyBrands(b, dt);
                    // (p97) the light its fire sends into the scene, measured in its window every other frame while it is
                    // young and every eighth after (Lights.cs sets its lamp from it)
                    if (Tune.GlowLight > 0.5f && S.SceneLight > 0f && (Frames + i) % (b.Age < 15f ? 2 : 8) == 0) b.Owner.Light.WantGlow = true;
                    if (!b.Fine && b.Age > b.BurstTime + Tune.FireAfter * b.BurnTime && b.Age < b.BurstTime + 0.8f * Blast.PoolTime) Refine(b);
                    if (b.Age > b.BurstTime + Mathf.Max(3f * b.BurnTime, Blast.PoolTime)) { DropShards(b); Blasts.RemoveAt(i); }
                }
                TickMark("blasts");
                // (p154) the nuclear explosions' windows: made, kept, handed from the finer to the coarser as the cloud grows
                if (Nukes.Count > 0)
                {
                    try { TickNukes(dt * rails); }
                    catch (Exception e) { Debug.LogError("[SmokeLab] the nuclear clouds stopped after an error: " + e); Nukes.Clear(); }
                }

                TickMark("nukes");
                for (int i = Thumps.Count - 1; i >= 0; i--)
                {
                    var t = Thumps[i];
                    t.Age += dt * rails;
                    // (its window gone under it, as a pad's standing window goes into a blast's the moment after the pad's tower
                    // began to fall: the finest window now standing there has the rest of its burst)
                    if (!Windows.Contains(t.Owner))
                    {
                        t.Owner = null;
                        Vector3d tw = t.World;
                        foreach (var x in Windows)
                            if (x.Feeds && !x.Going && x.Body == t.Body && x.Sim.Ground && x.Distance(tw) <= 0f && (t.Owner == null || x.Sim.H < t.Owner.Sim.H)) t.Owner = x;
                    }
                    // (a building coming down: its block of solid cells comes down with it. The windows that hold the place look
                    // at their ground again as it sinks and once more when it is gone; left standing, the block held the dust
                    // on the roof of a building that was no longer there: ksp/build/run_s61, raze1.)
                    // ((p256, Tune.GroundKeep) each window asked to look again round the building only, as far as its foot or its
                    // reach and two cells more: below, each looks once for all that asked it, GroundLooks windows a frame)
                    if (t.Lasting && t.Age >= t.NextScan && S.Terrain)
                    {
                        t.NextScan = t.Age + 0.6f;
                        Vector3d tw = t.World;
                        foreach (var x in Windows)
                            if (x.Body == t.Body && x.Sim.Ground && x.HasGround && x.Sim.H <= 8f && Stands(x, tw))
                            {
                                if (Tune.GroundKeep > 0.5f) x.AskGround(tw, Mathf.Max(t.Foot, t.Reach));
                                else x.ScanGround(false);
                            }
                    }
                    if (t.Age > (t.Lasting ? t.Lasts + 2.5f : 1f) || t.Owner == null) Thumps.RemoveAt(i);
                }
                // (p256) The windows asked to look at their ground again. A building comes down in stretches, each a thump of its
                // own made in the same frame, and each made every window there look at all its ground again every 0.6 s, all in
                // that frame: 16 to 17 ms on the processor in session 595's pad burst (the slow ticks' "thumps"), for two
                // stretches of the pad's tanks and three windows. Now each window looks once, at the columns round them, and
                // no more than GroundLooks windows in a frame (the rest in the frames after: a frame or two late in 0.6 s).
                // (In turns, from the window after the last that looked: a big building's many stretches could ask the first
                // windows in the list again every frame, and those after them would wait as long as it came down.)
                if (Tune.GroundKeep > 0.5f && Windows.Count > 0)
                {
                    int looks = 0, most = Mathf.Max(1, Mathf.RoundToInt(Tune.GroundLooks)), n = Windows.Count;
                    for (int k = 0; k < n && looks < most; k++)
                    {
                        int j = (groundTurn + k) % n;
                        if (!Windows[j].GroundAsked) continue;
                        Windows[j].LookAsked(); looks++;
                        groundTurn = j + 1;
                    }
                }
                // (p169e) Blasts at sea: each waits for a blast's burst there to be over (its window made, its ball made over no more),
                // then is laid by the finest window over its place (Window.LaySpout); and every window over it lets its spray fall
                // back as rain while it lasts and for a minute after (react.comp uDropFall).
                foreach (var x in Windows) { x.SeaRain = false; if (x.Sim != null) { x.Sim.SprayOn = false; x.Sim.SprayEarth = false; x.Sim.SprayRound++; } }
                for (int i = Spouts.Count - 1; i >= 0; i--)
                {
                    var s = Spouts[i];
                    if (s.Body != FlightGlobals.currentMainBody) { DropSpout(i); continue; }
                    Vector3d sw = s.World;
                    if (s.Age < 0f)
                    {
                        // (its water as parcels has nothing in the air for the burst to wipe out: they go at once, session 615)
                        if (s.Waited < s.Hold || !(Tune.SeaParts > 0.5f && Tune.SeaJoin > 0f) && Bursting(s.Body, sw, s.Reach) || Home(s.Body, sw) == null)
                        {
                            s.Waited += dt * rails;
                            if (s.Waited > 1.5f) { DropSpout(i); Debug.Log("[SmokeLab] a blast at sea's splash lost: no window took it in " + s.Waited.ToString("F1") + " s"); }
                            continue;
                        }
                        s.Age = 0f;
                        s.Owner = Home(s.Body, sw);
                        // (p173, Tune.SeaParts: its water as parcels of drops that fly, in the frame of the window that lays it)
                        if (Tune.SeaParts > 0.5f && s.Parts == null)
                        {
                            s.Parts = SprayParts.Make(s, s.Owner);
                            if (s.Parts != null) Debug.Log("[SmokeLab] a blast at sea's drops: " + s.Parts.Said);
                            // (p235, Tune.SeaFoamMake: the white water it leaves on the sea, as a field its throw and its parcels feed)
                            if (s.Parts != null && !s.Land && Tune.SeaFoamMake > 0.5f)
                            {
                                var fo = SeaFoam.Make(s, s.Parts);
                                if (fo != null) { s.Parts.Foam = fo; Foams.Add(fo); if (Foams.Count > 8) DropFoam(); Debug.Log("[SmokeLab] a blast at sea's foam: " + fo.Said); }
                            }
                        }
                        Debug.Log("[SmokeLab] a blast at sea's splash laid" + (s.Waited > 0f ? " after " + s.Waited.ToString("F2") + " s" : "") + " in the " + s.Owner.Sim.H.ToString("0.#")
                                  + " m window #" + s.Owner.Serial + ": " + s.Ways.Length + " jets up to " + s.High[0].ToString("F0") + " m (its water at the top in " + s.Top.ToString("F1")
                                  + " s), " + s.Water.ToString("F0") + " kg of fine water, " + s.Soot.ToString("F1") + " kg of the explosive's soot, " + s.Reach.ToString("F1") + " m reach"
                                  + (s.Under ? ", under the water" : ", at the surface") + " (p169e)");
                    }
                    else s.Age += dt * rails;
                    if (s.Owner == null || !Windows.Contains(s.Owner) || s.Owner.Retire >= 0f) s.Owner = Home(s.Body, sw);
                    // (p173: the parcels keep it while they fly)
                    bool flying = s.Parts != null && !s.Parts.Done;
                    if (!flying && (!s.Rains || (s.Owner == null && s.Age > s.Lasts))) { DropSpout(i); continue; }
                    if (s.Parts != null)
                    {
                        // (p173, Tune.SeaParts: laid into the windows' air cells, then flown on; its rain is its own parcels')
                        s.Parts.Step(s.Age > 0f ? dt * rails : 0f, Windows);
                        if (s.Parts.Done) { s.Parts.Release(); s.Parts = null; s.Age = Mathf.Max(s.Age, s.Lasts + 60f); }
                        continue;
                    }
                    // (from when its water comes back down; every window that stands over it: its place lies on their floor, so
                    // not by Distance, which a hair under the floor fails, session 282)
                    if (s.Age >= Tune.SeaRainFrom * s.Top)
                        foreach (var x in Windows) if (x.Body == s.Body && Stands(x, sw)) x.SeaRain = true;
                }

                // (p235) the foam the blasts at sea left on the water: fed, faded and drifted, each with the wind there
                for (int i = Foams.Count - 1; i >= 0; i--)
                {
                    var fo = Foams[i];
                    if (fo.Done || fo.Body != FlightGlobals.currentMainBody) { fo.Release(); Foams.RemoveAt(i); continue; }
                    bool fed = false;
                    foreach (var sp in Spouts) if (sp != null && sp.Parts != null && sp.Parts.Foam == fo && !sp.Parts.Done) { fed = true; break; }
                    fo.Step(dt * rails, FoamWind(fo), fed);
                    string told = fo.Tell();
                    if (told != null) Debug.Log("[SmokeLab] a blast at sea's foam " + told + " (p235)");
                    if (fo.Done) { Debug.Log("[SmokeLab] a blast at sea's foam gone " + fo.T.ToString("F0") + " s after it (p235)"); fo.Release(); Foams.RemoveAt(i); }
                }
                TickMark("thumps");
                if (lights == null) lights = new SceneLights();
                lights.Gain = S.SceneLight;
                lights.Update(HostFlames ? noJets : Jets, Blasts, world);
                Proc.Mark("lamps");
                HideStockBlasts();
                TickMark("scene lights");
                GuardCard();                                            // (p251)

                // ---- which windows there are ----
                PacedNow = 0;
                mostSteps = MostSteps; slides = Slides;
                foreach (var w in Windows)
                {
                    w.UpdateFrame();
                    w.Owed += dt;
                    w.Deluge = S.Deluge && HostDeluge;
                    // ((p154) a nuclear cloud's dust tinted towards the brown of its nitrogen oxides, Tune.NukeTint)
                    // (p154b, Tune.NukeTintShare: a nuclear cloud's windows' dust as brown as the share of it that is its oxides)
                    w.Light.DustTint = w.NukeOf != null && Tune.NukeTint > 0f
                        ? Vector3.Lerp(HostDustTint, NukeColour, Mathf.Clamp01(Tune.NukeTint) * (Tune.NukeTintShare > 0.5f ? Mathf.Clamp01(w.NukeOf.BrownShare) : 1f)) : HostDustTint;
                    if (HostHumidity >= 0f) w.Humidity = HostHumidity;
                    // an outer window moves, steps and is lit on its own frames only (a window must not move without stepping)
                    // (An outer window is stepped and lit every second frame, the next one out every fourth: the saving a card
                    // at the bottom of its level's range needs. A card with room to spare does it as many times oftener,
                    // CardRoom: stepped on some frames and not on others, the upper column of a launch moved on a
                    // two-frame beat in the films of 2026-11-25, at every level.)
                    w.Due = w.Level == 0 || !S.SlowOuter || slides || (Beat + w.Phase) % Mathf.Max(1, (1 << w.Level) / CardRoom()) == 0;
                    // (a window on its way out is left as it is: it fades, or is hidden behind the window that took its
                    // smoke over, and nothing in it needs working out again)
                    // ((session 613) but for one going over to the coarser window around it: Window.Going)
                    if (w.Retire >= 0f && !w.Going) w.Due = false;
                    // (p85, Tune.MoveOnStep: nor one that will not be stepped this frame, the frame coming too soon after its
                    // last step (StepRate). Moved without a step, its box went a cell on while its smoke, which the next
                    // step's advection moves, had not, and the picture drew it a cell off for the frame: above 72 frames a
                    // second only, so never in a test film at 60, but in play on a fast card.)
                    if (Tune.MoveOnStep > 0.5f && S.Step && w.Owed < StepWait(w)) w.Due = false;
                    // (p244, Tune.UnseenPace) A window whose whole nest the camera saw nothing of at the last picture, in a
                    // view a little wider than its own (SeenWide, Draw), with nothing feeding it, is stepped when its owed time
                    // would pass its longest step by the next frame, and only then, whatever its level's beat (which could
                    // make it wait past that and drop time) and out of the turns: its air keeps the game's time, stepped and
                    // lit a half to a thirty-second as often, and its jerks seen by nobody.
                    // ((session 613, Tune.FarPace) And one so far off that its smoke goes no part of a pixel worth seeing in a frame, at the pace that says.)
                    w.PaceDue = false;
                    if ((Tune.UnseenPace > 0.5f && !w.SeenWide || w.FarOff) && S.Step && w.Fed == 0 && w.Retire < 0f)
                    {
                        bool now = w.FarOff ? w.Owed + 0.5f * dt > Mathf.Min(w.Pace, w.LongestStep / 1.5f) : w.Owed + dt > w.LongestStep;
                        if (w.Due && !now) PacedNow++;
                        w.Due = now; w.PaceDue = now;
                    }
                    if (S.Terrain && w.Sim.Ground && !w.HasGround && w.Body == world && (Tune.GroundCoarse > 0.5f || w.Sim.H <= 8f)) w.ScanGround(false);   // come down to the ground (p232: any cells)
                }
                // (one far off that the camera sees nothing of waits as it is until it does: nobody knows it for a cloud some seconds younger. A launch's
                // cloud, under a rocket kilometres up and out of its camera's view, was stepped on for minutes.)
                foreach (var w in Windows) if (w.OutOfSight && w.Fed == 0 && w.Quiet > 2f && w.Retire < 0f) { w.Due = w.PaceDue = false; w.Owed = 0f; PacedNow++; }
                // (of those far off, one a frame, the one that has waited the longest against its pace: the frames stay even. The others have
                // half their pace again to wait before any time is lost.)
                {
                    Window first = null; float most = 0f;
                    foreach (var w in Windows)
                        if (w.PaceDue && w.FarOff && !w.Asleep) { float late = w.Owed / Mathf.Min(w.Pace, w.LongestStep); if (late > most) { first = w; most = late; } }
                    foreach (var w in Windows) if (w.PaceDue && w.FarOff && w != first && w.Owed + dt < w.LongestStep) { w.Due = w.PaceDue = false; PacedNow++; }
                }
                TickMark("windows' state");
                // The standing window, the follower and any window with a source in it are stepped every frame: theirs is
                // the smoke that is looked at, and stepped on some frames and not on others it moves in jerks ("low FPS,
                // jittery", the owner of the lower levels' films of 2026-11-25, where they took turns with the rest). Of
                // the others, the outer windows and the trail's, no more than S.StepsAFrame in a frame: past that they
                // take turns, each by how long it has waited against how often its turn comes anyway, the trail's last.
                // One that waits is stepped the further when its turn comes (Window.LongestStep).
                if (S.StepsAFrame > 0 && S.Step)
                {
                    turns.Clear();
                    foreach (var w in Windows) if (w.Due && !w.Asleep && w.Owed >= Mathf.Max(StepWait(w), 1e-4f) && w.Fed == 0 && w != Site && w != Chase && !w.PaceDue) turns.Add(w);     // (p244: an unseen one at its pace is stepped)
                    // (A card with room to spare has more of them stepped: as many times the level's figure as the card
                    // is faster than the slowest the level is for. A window that waits two frames in three moves in
                    // jerks too, the upper column of a launch at the lowest level; only a card at the bottom of its
                    // level's range needs that saving. A made-up slower card, Tune.SlowCard, counts as that much slower.
                    // To the nearest whole: a card half as fast again as the level's slowest has twice as many stepped.)
                    int allowed = S.StepsAFrame;
                    allowed *= CardRoom();
                    StepsNow = allowed;
                    if (turns.Count > allowed)
                    {
                        foreach (var w in turns) w.Turn = w.Owed / (1 << w.Level) * (keepers.Contains(w) ? 0.5f : 1f);
                        turns.Sort(ByTurn);
                        for (int i = allowed; i < turns.Count; i++) turns[i].Due = false;
                    }
                }
                // (session 613, Tune.DotRate) Stepped every second frame or less often, all of a nest in the same one, every second frame
                // would be a long one: they take turns, the one that has waited longest first, as many a frame as come due in one.
                if (S.Step && slides && mostSteps > 0f && mostSteps * dt < 0.7f)
                {
                    turns.Clear(); float come = 0f;
                    foreach (var w in Windows)
                    {
                        if (w.Asleep || w.Retire >= 0f || w.FarOff) continue;
                        float wait = Mathf.Max(StepWait(w), 1e-4f); come += dt / wait;
                        if (w.Due && w.Owed >= wait && !w.PaceDue) { w.Turn = w.Owed / wait; turns.Add(w); }
                    }
                    int share = Mathf.Max(1, Mathf.CeilToInt(come * 1.02f));
                    if (turns.Count > share)
                    {
                        turns.Sort(ByTurn);
                        for (int i = share; i < turns.Count; i++) if (turns[i].Owed + dt < 1.85f * StepWait(turns[i])) turns[i].Due = false;
                    }
                }
                TickMark("turns");
                if (air && v != null && !v.packed && !S.Hold)
                {
                    if (Site != null && Site.Body != v.mainBody) Site = null;
                    if (Chase != null && Chase.Body != v.mainBody) Drop(Chase);
                    // (session 613, Tune.ClimbBody) a craft whose trail is its own body has no window climb with it, nor any begun for it in the
                    // air; one that had when it took over fades where it stands, with those round it, and those along its trail
                    if (Riding && Chase != null)
                    {
                        foreach (var o in Windows) if (o != Site && o.Retire < 0f && (o == Chase || keepers.Contains(o) || Around(o, Chase) && !Shared(o))) { o.Retire = 12f; o.RetireSpan = 12f; }
                        happened += "the follower lets go: the trail is a body from here; ";
                        Chase = null;
                    }
                    if (Riding) { }
                    else if (Site == null && Chase == null) { if (wanted && !InBlast(focus) && !BlastNear(focus)) Place(v, focus); }
                    else if (Chase == null)
                    {
                        float height = Site.ToFrame(focus).y, box = Site.Size.y;       // height above the frame's ground point
                        float away = Site.Distance(focus);
                        if (away > 4f * box) { Site = null; if (wanted && !BlastNear(focus)) Place(v, focus); }       // somewhere else entirely (a vessel switch)
                        else if (S.Chase && height - Site.Sim.Origin.y > 0.8f * box && (Tune.BlastFirst < 0.5f || wanted && !InBlast(focus)))
                        {
                            // ((session 615) A shuttle left the standing window at 24 m/s and its trail took over at 25: a follower was made for a fifth of a second, and
                            // stood there fading for twelve more, stepped and lit all the while.)
                            if (canRide) { Riding = true; happened += "the trail is a body from here, a little early: no follower; "; }
                            else
                            {
                            // climbing out of the standing window: a follower on the same grid, begun as a copy of what they share
                            // ((session 615) none for a wreck whose engines are out, nor in the middle of a blast's window: one was begun for what was
                            // left of a shuttle, in its own fireball, and cut that up between its 2 m and 4 m windows and the blast's.)
                            Vector3 o = Site.Sim.Origin;
                            o.y = Mathf.Max(Site.Sim.FloorY, Mathf.Round((height - 0.75f * box) / S.Cell) * S.Cell);
                            Chase = new Window(Kernels, Site, o);
                            Setup(Chase);
                            Chase.TakeFrom(Site);
                            // (p83, Tune.ShareOuters: its outer windows would lie in the very boxes of the standing
                            // window's and, until one of them climbed, only hold a copy of their smoke, stepped and lit
                            // for nothing; it has the standing window's own until PartOuters gives it its own)
                            Window siteOuter;
                            if (Tune.ShareOuters > 0.5f && S.Outer && S.SiteLevels == S.ChaseLevels && S.ChaseLevels > 0 && ChainLength(Site) == S.ChaseLevels && outer.TryGetValue(Site, out siteOuter))
                                outer[Chase] = siteOuter;
                            else MakeOuters(Chase, focus, S.ChaseLevels);
                            Debug.Log("[SmokeLab] follower window started at " + height.ToString("F0") + " m");
                            happened += "follower window started; ";
                            }
                        }
                        else if (!S.Chase || Tune.BlastFirst < 0.5f || height - Site.Sim.Origin.y <= 0.8f * box)
                        {
                            if (Tune.MoveOnStep < 0.5f || Site.Due) Site.Follow(focus, false);
                            foreach (var o in Windows) if (o.Due && Around(o, Site)) o.Follow(focus, false);
                        }
                    }
                    if (Chase != null)
                    {
                        // (p83: an outer window it shares with the standing window parts from it before it would move;
                        // nothing is shared unless Tune.ShareOuters was on when the follower was made)
                        if (Site != null) PartOuters(chaseAt, chaseAt + v.srf_velocity * Tune.ShareLead);
                        if (Tune.MoveOnStep < 0.5f || Chase.Due) Chase.Follow(chaseAt);
                        foreach (var o in Windows) if (o.Due && Around(o, Chase) && !Shared(o)) o.Follow(chaseAt);
                        if (S.TrailWindows > 0) KeepTrail();
                        // back on the ground and staying there: the follower becomes the standing window of this place
                        landed = Chase.Sim.Ground && v.LandedOrSplashed ? landed + dt : 0f;
                        if (landed > 5f)
                        {
                            for (int i = Windows.Count - 1; i >= 0; i--)
                                if (Windows[i] != Chase && Windows[i].Overlaps(Chase)) Drop(Windows[i]);
                            Site = Chase; Chase = null; landed = 0f;
                            Site.OnPad = v.landedAt != null && v.landedAt.Contains("LaunchPad");
                            Site.Paved = Built(v.mainBody, v.GetWorldPos3D(), 0.25f * S.Ny * S.Cell);     // (p142b)
                        }
                    }
                }
                else if (Chase != null && !air && !S.Hold) Drop(Chase);                                    // no air: nothing for smoke to hang in
                TickMark("placed");
                if (Nukes.Count > 0 && !S.Hold) FollowNukes();                                              // (p154)
                if (Tune.BlastFollow > 0.5f && !S.Hold) FollowBlasts();
                if (Tune.NestGrow > 0.5f && !S.Hold) GrowNests(dt);

                // ---- feed, step, light ----
                Vector3d sun = Planetarium.fetch.Sun.position;
                // each window reads what lies outside its sides from its outer window, if it has one (set afresh every
                // frame: windows come and go)
                foreach (var w in Windows) w.Sim.Outer = null;
                TickMark("nukes followed");
                // (Tune.ProfileTrail: the frame a trail window is made, or one so many frames after it, timed part by part)
                if (profileTrailAt == Time.frameCount) { ProfileOnce = true; Debug.Log("[SmokeLab] the frame timed next is " + (Tune.ProfileTrail < 1.5f ? "the one" : (Mathf.RoundToInt(Tune.ProfileTrail) - 1) + " after the one") + " a trail window was made in"); }
                profiling = ProfileOnce && Windows.Count > 0;
                if (profiling)
                {
                    prof = new System.Text.StringBuilder(); profClock.Reset(); profClock.Start();
                    Atlas.Sync(Windows[0].Sim.Vel.Tex);
                    // (Tune.ProfileTrail: what the card still had to do when this frame's parts began, timed too)
                    if (Tune.ProfileTrail > 0.5f) prof.Append("the card's work asked before ").Append(profClock.Elapsed.TotalMilliseconds.ToString("F1")).Append("; ");
                    profClock.Reset(); profClock.Start();
                }
                if (Tune.ReadOuter > 0.5f)
                    foreach (var kv in outer)
                        if (Windows.Contains(kv.Key) && Windows.Contains(kv.Value)) kv.Key.Sim.Outer = kv.Value.Sim;
                // (The coarsest window of the standing chain has none: what comes in through its faces is clear, still air.
                // But a trail comes down on it for seconds after lift-off, and the trail over its top is in a trail
                // window. Where one lies over the middle of its top face, with cells no finer than its own, that one is
                // read as its outer window.)
                if (Tune.ReadOuter > 0.5f && Tune.TrailAbove > 0.5f && Site != null && keepers.Count > 0)
                {
                    var top = Coarsest(Site);
                    if (top != null && !top.Asleep && top.Sim.Outer == null)
                    {
                        Vector3 o = top.Sim.Origin, sz = top.Size;
                        var over = new Vector3(o.x + 0.5f * sz.x, o.y + sz.y + 0.5f * top.Sim.H, o.z + 0.5f * sz.z);
                        Window best = null;
                        foreach (var k in keepers)
                        {
                            if (k == top || k.Asleep || k.Retire >= 0f || !Windows.Contains(k) || !k.SameFrame(top) || k.Sim.H < top.Sim.H - 1e-3f) continue;
                            Vector3 ko = k.Sim.Origin, ks = k.Size;
                            if (over.x < ko.x || over.y < ko.y || over.z < ko.z || over.x >= ko.x + ks.x || over.y >= ko.y + ks.y || over.z >= ko.z + ks.z) continue;
                            if (best == null || k.Sim.H < best.Sim.H) best = k;
                        }
                        if (best != null) top.Sim.Outer = best.Sim;
                    }
                }
                // (p164c, Tune.PadMix: the standing window and its outer windows mix by the eddies their cells cannot hold, as a
                // blast's do: a trench end's jet, three metres across in cells of two, ran out along the ground as an even tube
                // and neither slowed, spread nor rose, session 268)
                padChain.Clear();
                if (Tune.PadMix > 0.5f && Site != null)
                {
                    Window o = Site, next; padChain.Add(o);
                    for (int i = 0; i < 4 && outer.TryGetValue(o, out next); i++) { padChain.Add(next); o = next; }
                }
                NoteDrawnOver();          // (NestShare: from the last picture's passes and order)
                Kernel.SetAll = Tune.SetAll > 0.5f;
                for (int i = Windows.Count - 1; i >= 0; i--)
                {
                    var w = Windows[i];
                    // (the follower lies over a standing window of its own cells while the rocket climbs out of it, and
                    // that window takes the follower's smoke and wind every frame: Window.Over)
                    w.Over = Chase != null && w != Chase && !Chase.Asleep && w.Overlaps(Chase) ? Chase : null;
                    w.PadMix = padChain.Contains(w);
                    srcWatch.Start(); Proc.Mark("window's turn");
                    w.Sim.SumsNow = Tune.JetSumsAll > 0.5f || StepsIn(w);
                    w.SetSources(Jets, Blasts, dt, Thumps, Nukes, Spouts);
                    if (Tune.TrailPours > 0.5f && w.JetsIn == 0 && w.Sim.Ground && w.Retire < 0f && Climb.Any && w == Standing) Climb.Pour(w);
                    if (Tune.FirePush > 0f && Puffs.Count > 0) PushFires(w);          // (p148)
                    srcWatch.Stop(); Proc.Mark("sources");
                    // (the swirl the grid smears, put back: by the window's role; FluidSim.Confine)
                    w.Sim.Confine = w == Site || w == Chase ? Tune.ConfineFine : IsOuter(w) ? Tune.Confine : Tune.ConfineOther;
                    w.Sim.ConfCap = Tune.ConfineCap;
                    if (w != Site && w != Chase) w.Sim.SgsGain *= Tune.SgsCoarse;
                    w.Light.FastSun = S.FastSun; w.Light.Sor = S.Sor;
                    w.Light.Grids = S.LightGrids; w.Light.GridSweeps = S.GridSweeps; w.Light.GridShare = Tune.GridShare;
                    w.Light.LastPlain = Tune.LastPlain > 0.5f;
                    // how much smoke the window holds and the box it lies in, looked up every 20th frame (p196: with the
                    // clock held to the frames, the answer taken on a set frame after it was asked)
                    w.Light.TakeHeldBounds();
                    if ((Beat + 7 * i) % 20 == 0 && !w.OutOfSight) w.Light.AskDensest();
                    // (a window that moves, or has a source in it, is marched whole: its smoke outruns the last look)
                    w.Cut = S.Cut && Tune.PicCut > 0.5f && w.Fed == 0 && w != Chase && !(Chase != null && Around(w, Chase) && !Shared(w));     // (p109: Tune.PicCut)
                    if (S.Sleep)
                    {
                        // empty and unfed: asleep. Awake again the moment a source appears in it, or the finer window
                        // inside it (or the follower passing through it) is awake.
                        bool fedFromInside = Chase != null && w != Chase && !Chase.Asleep && w.Sim.H == Chase.Sim.H && w.Overlaps(Chase);
                        foreach (var kv in outer) if (kv.Value == w && !kv.Key.Asleep) fedFromInside = true;
                        w.Asleep = w.Fed == 0 && w.Quiet > 2f && w.Light.Densest < 2e-5f && !fedFromInside;
                        // ((session 613) The weather's wind may have turned since it was made: an empty one takes it as it is now, before there
                        // is anything in it. A craft loaded in a calm and launched in a storm had its cloud stand still in the calm's air while
                        // its trail blew away from it.)
                        if (w.Asleep && (Beat + 7 * i) % 32 == 0 && (Window.Wind - w.Sim.WindAmb).sqrMagnitude > 0.04f) w.Sim.SetWind(Window.Wind);
                    }
                    else w.Asleep = false;
                    w.AwakeFrames = w.Asleep ? 0 : w.AwakeFrames + 1;        // (NestShare: 1 in the frame it is made or wakes)
                    if (S.Step && !w.Asleep)
                    {
                        watch.Reset(); watch.Start();
                        // (never a step of no length: a window made this frame is owed nothing yet, and the pressure solve
                        // divides by the step. That 0/0 made every window's wind not-a-number from its first frame, from the
                        // day the outer windows came in until 2026-11-23 21:20: the smoke never left its sources.)
                        // (and never more than StepRate steps a second: at 120 frames a second, with only a blast's two windows
                        // to draw, the solver's steps were half as long as in any launch, and a blast window's wind ran away
                        // to 300 m/s from half a minute on, fire or no fire. A frame too soon after the last step waits.)
                        if (StepsIn(w)) {
                            float took = Mathf.Min(w.Owed, w.LongestStep);
                            // (a window with a source in it takes a long step in parts: Tune.FedStep)
                            int inParts = w.Fed > 0 && Tune.FedStep > 0f ? Mathf.Clamp(Mathf.CeilToInt(took / Tune.FedStep - 0.05f), 1, 3) : 1;
                            Proc.Mark("window's turn"); FeedBrands(w, took); Proc.Mark("burning pieces fed");
                            bool stepSplit = profiling && Tune.StepParts > 0.5f;
                            if (stepSplit) { partNames.Clear(); partMs.Clear(); FluidSim.Part = PartMark; partClock.Reset(); partClock.Start(); }
                            // (p173b: a blast at sea's drops laid in its cells for this step, and flown with it if it is their finest)
                            w.Sim.SprayRound++;                                   // (p225b: a new round of laying its drops)
                            Kernel.StampFor("step", w.Sim.H);
                            foreach (var sp in Spouts) if (sp != null && sp.Parts != null && !sp.Parts.Done) sp.Parts.BeforeStep(w, took);
                            w.Step(took, Mathf.Max(bursting ? 3 : 1, inParts) * Mathf.Max(1, S.StepX) * Mathf.Max(1, Mathf.RoundToInt(Tune.StepSplit)));
                            tickSteps++;
                            if (w.BurstOf != null) w.BurstOf.BurstLaid += w.BurstSecs;       // (p246)
                            FluidSim.Part = null;
                            w.Owed = 0f; w.Took = took;
                            if (profiling) Mark("step " + w.Sim.H.ToString("0.##") + " m", w.Sim.Vel.Tex);
                            if (stepSplit)
                            {
                                prof.Append("(its parts, each waited for:");
                                foreach (var partName in partNames) prof.Append(' ').Append(partName).Append(' ').Append(partMs[partName].ToString("F2")).Append(',');
                                prof.Append(" the rest in the last push); ");
                            }
                        }
                        StepMs = Mathf.Lerp(StepMs, (float)watch.Elapsed.TotalMilliseconds, 0.05f);
                    }
                }
                Kernel.StampFor("handed over");
                // (the sources' time a frame, and the jet sums' in it: p93)
                SourcesMs = Mathf.Lerp(SourcesMs, (float)srcWatch.Elapsed.TotalMilliseconds, 0.05f);
                tickSrcMs = srcWatch.Elapsed.TotalMilliseconds;
                srcWatch.Reset();
                JetMs = Mathf.Lerp(JetMs, (float)((FluidSim.JetTicks - jetTicksMark) * 1000.0 / System.Diagnostics.Stopwatch.Frequency), 0.05f);
                jetTicksMark = FluidSim.JetTicks;
                TickMark("stepped");
                // (p202, Tune.PreTake, for tests) the fields again after the steps and before the hand-overs, in the first frame
                // with a step after a test wrote them: what the takes are about to overwrite (ksp/build/take_erase.py)
                if (preTakeAt != null && tickSteps > 0)
                {
                    string pre = preTakeAt; preTakeAt = null;
                    var serials = new StringBuilder();
                    foreach (var w in Windows) serials.Append(serials.Length > 0 ? "," : "").Append(w.Serial);
                    try { Debug.Log("[SmokeLab] fields before the hand-overs (Tune.PreTake), at " + preTakeTime.ToString("0.###") + " s, windows " + serials + ": " + DumpFields(pre, preTakeTime)); }
                    catch (Exception e) { Debug.Log("[SmokeLab] fields before the hand-overs not written: " + e.Message); }
                }
                // (Tune.ProfileTakes: in a profiled frame each pass of the hand-overs waited for and logged, after a wait alone)
                if (profiling && Tune.ProfileTakes > 0.5f && Windows.Count > 0 && S.Step)
                {
                    var syncOn = Windows[0].Sim.Vel.Tex;
                    Mark("before the hand-overs", syncOn);
                    Mark("a wait alone", syncOn, "F3");
                    Mark("another wait alone", syncOn, "F3");
                    FluidSim.PassDone = what => Mark(what, syncOn, "F3");
                }
                if (S.Step)
                {
                    // ((p206) a window that takes this frame holds, in its steps until it next takes, the boxes these takes
                    // note of the finer windows: FluidSim.NoteTaken)
                    foreach (var w in Windows) if (Tune.TakeOnTurn < 0.5f || TakesNow(w, false)) w.Sim.BeginTaken();
                    // standing windows of the follower's size keep what it leaves behind; then every window takes from
                    // the windows of half its cell size inside it
                    if (Chase != null)
                        foreach (var w in Windows)
                            if (w != Chase && !w.Asleep && w.Sim.H == Chase.Sim.H && w.TakeFrom(Chase)) w.Quiet = 0f;
                    // The follower's outer windows and the standing window's cover the same space while the rocket is low,
                    // cell for cell, and until 2026-11-24 each kept its own version of it: the follower's began empty and
                    // only ever held what the fine windows gave them, a third of the pad cloud. The picture is drawn from
                    // the standing one's and blended into the next window at its faces, so each time the follower's outer
                    // window climbed a cell, a strip of the cloud's foot changed from one version to the other in a single
                    // frame (ksp/look.py film: pops 8 and 12 frames apart). The standing one's is the version drawn: the
                    // follower's take it over where they overlap.
                    if (Chase != null && Site != null)
                        foreach (var w in Windows)
                            if (!w.Asleep && Around(w, Chase))
                                foreach (var x in Windows)
                                    if (x != w && x.Sim.H == w.Sim.H && Around(x, Site) && w.TakeFrom(x)) w.Quiet = Mathf.Min(w.Quiet, x.Quiet);
                    // The trail's windows. Each takes, where they overlap: the standing window's outer window of its size
                    // (that one's version is the standing one), the trail windows older than itself (theirs are the ones
                    // drawn), and last the follower's coarsest window while that is still there (the freshest, and the
                    // same for every trail window it reaches).
                    if (keepers.Count > 0)
                    {
                        var top = Chase != null ? Coarsest(Chase) : null;
                        for (int i = 0; i < keepers.Count; i++)
                        {
                            var k = keepers[i];
                            // ((p213b, Tune.TrailGoingFilled) one merged away goes on taking the follower's coarsest window
                            // where they meet, until it goes: merged as soon as it was made (MergeOldest, with one or two
                            // trail windows), its box is the one the rocket is climbing through, and the smoke laid there in
                            // its last second was missing from it, drawn in front of that window's there, and from the
                            // merged window, which takes it: session 450's l1, a gap of 56 to 112 m every 300 m of trail)
                            if (k.Retire >= 0f && !k.Asleep && Tune.TrailGoingFilled > 0.5f && top != null && top != Chase && top.Sim.H == k.Sim.H) k.TakeFrom(top);
                            if (k.Asleep || k.Retire >= 0f) continue;
                            if (Site != null)
                                foreach (var x in Windows)
                                    if (x.Sim.H == k.Sim.H && Around(x, Site) && k.TakeFrom(x)) k.Quiet = Mathf.Min(k.Quiet, x.Quiet);
                            for (int j = 0; j < i; j++) if (k.TakeFrom(keepers[j])) k.Quiet = Mathf.Min(k.Quiet, keepers[j].Quiet);
                            if (top != null && top != Chase && top.Sim.H == k.Sim.H && k.TakeFrom(top)) k.Quiet = 0f;
                        }
                    }
                    SeamBands();          // (p202: the bands first, from what the windows behind hold after their steps)
                    foreach (var w in Windows)
                    {
                        if (w.Asleep || w.Retire >= 0f) continue;
                        if (Tune.TakeOnTurn > 0.5f && !TakesNow(w)) continue;
                        if (Tune.NestShare > 0.5f && ShareNests(w)) continue;
                        foreach (var f in Windows)
                            if (f != w && !f.Going && f.Sim.H < w.Sim.H && w.TakeFrom(f)) w.Quiet = Mathf.Min(w.Quiet, f.Quiet);
                    }
                }
                FluidSim.PassDone = null;
                TickMark("hand-overs");
                if (Windows.Count > 0) Mark("hand-overs", Windows[0].Sim.Vel.Tex);
                for (int i = Windows.Count - 1; i >= 0 && !S.Hold; i--)
                {
                    var w = Windows[i];
                    // (under time warp on rails no window is kept for the craft's sake, and each has been quiet for the game's time)
                    if (rails > 1f) w.Quiet += dt * (rails - 1f);
                    bool kept = rails <= 1f && wanted && !Riding && (w == Chase || w == Site && Chase == null || Chase != null && Around(w, Chase) || Site != null && Chase == null && Around(w, Site));
                    float linger = S.Linger * HostHangs;
                    if (!kept && w.Quiet > linger) { Drop(w); continue; }
                    if (w.Retire >= 0f) { w.Retire -= dt; if (w.Retire <= 0f) { Drop(w); continue; } }
                    bool leaving = !kept;
                    w.Light.Fade = leaving ? Mathf.Clamp01((linger - w.Quiet) / 20f) : 1f;
                    if (w.Retire >= 0f && w.RetireSpan > 0f && (!w.Going || w.Thins)) w.Light.Fade = Mathf.Min(w.Light.Fade, Mathf.Clamp01(w.Retire / w.RetireSpan));
                }
                TickMark("kept or dropped");
                // Each window is lit again on every so many of its own turns (not of the frames: an outer window whose
                // turn never fell on a lighting frame would stay dark), and the windows take different frames for it.
                bool lighting = false;
                int every = Mathf.Max(1, S.LightEvery);
                LitLessNow = 0; LitNow = 0;
                foreach (var w in Windows)
                {
                    // (a trail window's smoke changes slowly and is far off: it is lit on every fourth of its turns, but
                    // always on its first, or it would stand unlit for seconds)
                    // ((p244f) and an unseen nest's on every fourth: Tune.UnseenLight)
                    bool litLess = w.LitOnce && !w.SeenView;
                    int ev = every * ((w.LitOnce && keepers.Contains(w) && !(w.GentleFirst && w.Age < 1.5f)) || litLess ? 4 : 1);
                    if (litLess && !w.Asleep && w.Due) LitLessNow++;
                    // ((session 613) one just made is lit in that very frame, its step due or not: stepped thirty times a second and drawn
                    // sixty, a blast's window stood unlit, which is empty, for a frame or two in the place of those it had taken)
                    bool turnNow = w.Due && !w.Asleep && w.Turns++ % ev == 0;
                    w.Lit = S.Relight && !w.Asleep && (turnNow || !w.LitOnce);
                    if (w.Lit) { w.LitOnce = true; LitNow++; }
                    lighting |= w.Lit;
                }
                if (lighting)
                {
                    watch.Reset(); watch.Start();
                    for (int rep = 0; rep < Mathf.Max(1, S.LightX); rep++)
                    {
                    if (rep == 0) SeaFoamGround();                                  // (p169e, since session 301)
                    foreach (var w in Windows) if (w.Lit) { int r0 = Kernel.Runs; Kernel.StampFor("light", w.Sim.H); w.PrepareLight(sun); w.LightPasses = Kernel.Runs - r0; }
                    Kernel.StampFor("light, the rest");
                    if (Windows.Count > 0) Mark("lighting prepared", Windows[0].Sim.Vel.Tex);
                    // the scattered light of a window inside an outer window carries on across its faces
                    foreach (var w in Windows) { w.Light.Beyond = null; w.Light.HandsDown = false; w.Light.Changed = false; w.Light.CarryShare = 0f; }
                    if (Tune.ReadOuter > 0.5f)
                        foreach (var kv in outer)
                            if (Windows.Contains(kv.Key) && Windows.Contains(kv.Value))
                            {
                                kv.Key.Light.Beyond = kv.Value.Light; kv.Key.Light.BeyondLo = kv.Value.Sim.Origin - kv.Key.Sim.Origin;
                                // (and the change its light makes this frame is handed down: by so much that this window
                                // lags no further behind moving smoke than the coarsest window of its nest, Lighting.Solve)
                                if (Tune.LightCarry > 0f)
                                {
                                    Window top = kv.Value, up;
                                    for (int i = 0; i < 6 && outer.TryGetValue(top, out up) && Windows.Contains(up); i++) top = up;
                                    float ratio = kv.Key.Sim.H / top.Sim.H;
                                    kv.Value.Light.HandsDown = true;
                                    kv.Key.Light.CarryShare = Mathf.Clamp01(Tune.LightCarry * (1f - ratio * ratio));
                                }
                            }
                    // a window inside its outer window: the sun's depth carries on through the outer one
                    // (coarsest pair first, so that what is carried on through one outer window is itself carried on through the next)
                    if (S.JoinSun)
                    {
                        links.Clear();
                        foreach (var kv in outer) links.Add(kv);
                        links.Sort((x, y) => y.Key.Sim.H.CompareTo(x.Key.Sim.H));
                        foreach (var kv in links)
                            if (kv.Key.Lit) kv.Key.Light.JoinSun(kv.Value.Light, kv.Value.Sim.Origin - kv.Key.Sim.Origin, kv.Value.Size);
                    }
                    // (coarsest first: a window's scattered light carries on across its faces from its outer window's, and a
                    // window lit for the first time before its outer window had been read an outer window with no light)
                    litOrder.Clear(); litOrder.AddRange(Windows); litOrder.Sort(ByCoarseness);
                    foreach (var w in litOrder)
                        if (w.Lit)
                        {
                            bool first = !w.SolvedOnce && VolumetricExplosions.Lab.Chatty; w.SolvedOnce = true;          // (timed for the log only)
                            if (first) { GL.Flush(); firstClock.Reset(); firstClock.Start(); }
                            int runsLit = Kernel.Runs;
                            Kernel.StampFor("light", w.Sim.H);
                            w.SolveLight(S.Sweeps);
                            Kernel.StampFor("light, the rest");
                            w.LightPasses += Kernel.Runs - runsLit;
                            if (profiling) Mark("lit " + w.Sim.H.ToString("0.##") + " m", w.Sim.Vel.Tex);
                            if (first) { GL.Flush(); Debug.Log("[SmokeLab] the first lighting of a " + w.Sim.H.ToString("0.#") + " m window took " + firstClock.Elapsed.TotalMilliseconds.ToString("F0") + " ms on the processor"); }
                        }
                    }
                    LightMs = Mathf.Lerp(LightMs, (float)watch.Elapsed.TotalMilliseconds, 0.05f);
                    // (Tune.Probe: what each lit window's volumes hold that cannot be, read back without waiting)
                    if (Tune.Probe > 0.5f)
                        foreach (var w in Windows)
                            if (w.Lit && !w.Asleep)
                                w.Light.Probe(w.Sim.H.ToString("0.#") + (w == Site ? "m site" : w == Chase ? "m follower" : IsOuter(w) ? "m outer" : keepers.Contains(w) ? "m trail" : "m own") + "#" + w.Serial, Frames);
                }
                // (p215: the next window's volumes made ahead, a few a frame, after this frame's windows were made)
                if (Tune.MakeAhead > 0.5f) Atlas.Ahead(Mathf.RoundToInt(Tune.MakeAhead));
                TickMark("lit"); TickEnd();
            }
            catch (Exception e)
            {
                broken = true;
                Debug.LogError("[SmokeLab] stopped after an error: " + e);
            }
        }

        /// <summary>
        /// (session 613) What a camera's view says of the windows before anything is drawn. Whether it sees anything of a window's nest in a view a little
        /// wider than its own (p244f, Tune.UnseenLight, whatever feeds it: a nest it sees nothing of is lit on every fourth of its turns, as a trail
        /// window always is; its light is its picture's alone, the air's own cooling reads its own opacity, coarsen.comp, and the shadow on the scene is
        /// worked out over the windows drawn, sunshade.comp; a camera turning to it finds it lit on its next turn, the widened view a little ahead of
        /// that). And how fast its smoke goes in the picture (Tune.FarPace), for the pace of those far off: never the follower's own nest, which moves
        /// only as it steps, nor a young fireball's. True if there is any window awake for the picture: one far off that it sees nothing of is none.
        /// </summary>
        bool Look(Camera cam)
        {
            var chaseTop = Chase != null && !Chase.Asleep && Windows.Contains(Chase) ? Coarsest(Chase) : null;
            float perM = cam.pixelHeight / (2f * Mathf.Tan(0.5f * Mathf.Deg2Rad * cam.fieldOfView));
            bool any = false;
            foreach (var win in Windows)
            {
                win.SeenView = win.Asleep || Tune.UnseenLight < 0.5f || !win.Unseen(cam, Mathf.Max(1f, Tune.UnseenWiden));
                win.Pace = Tune.FarPace * Mathf.Max(win.Away(cam.transform.position), 1f) / (12f * perM);
                win.FarOff = !win.Asleep && win.Pace > 0.02f && win.Sim.BallR <= 0f && win != Chase
                             && !(chaseTop != null && (win == chaseTop || Meets(win, chaseTop)));
            }
            if (Tune.UnseenLight > 0.5f)
                for (int turn = 0; turn < 4; turn++)
                    foreach (var kv in outer)
                        if (!kv.Key.Asleep && !kv.Value.Asleep && kv.Key.SeenView != kv.Value.SeenView) kv.Key.SeenView = kv.Value.SeenView = true;
            foreach (var win in Windows) if (!win.Asleep && !win.OutOfSight) any = true;
            return any;
        }

        /// <summary>
        /// Called by the camera's hook with the game's finished picture: lay the smoke over it. Windows are drawn back
        /// to front, each taking what is behind it; a standing window that the follower passes through is drawn in two
        /// parts, behind the follower's box and in front of it, and leaves the box itself to the follower.
        /// </summary>
        public bool Draw(Camera cam, RenderTexture src, RenderTexture dst)
        {
            Kernel.StampFrame(false); Kernel.StampFor("picture");
            if (broken || !HostOn || S == null || !S.Enabled || !S.Draw) return false;
            Proc.From("picture");
            bool anyAwake = Look(cam);
            Proc.Mark("look");
            // (p143: BD Armory's missile trails, laid into the windows' smoke where along each ray they lie, or alone over the
            // game's picture where no window is awake)
            bool trails = S.OnePass && (Tubes.Any && !Tubes.Failed || Climb.Any);
            if (!anyAwake && !trails) return false;
            try
            {
                watch.Reset(); watch.Start();
                // ---- the frame-rate guard ----
                // The smoke's picture pass is timed by itself every two seconds (the graphics card made to finish before it
                // and after it: Atlas.Sync), and the picture is sized so that the pass stays within Tune.PictureBudget
                // milliseconds: its cost goes with the number of pixels. Two earlier guards went by the frame's length
                // alone. The first sat at half size although the solver, not the picture, was what the frame was long
                // from; the second, which took a smaller picture back if frames were not shorter for it, gave it back
                // while the load was still rising (ksp/build/run_s46 f1, run_s47 k1). Not while a film is taken (its
                // frames must all be drawn alike), and not measured at all while frames are fast at full size.
                bool timing = false;
                // (p243, Tune.GuardCardClock) Where it can be, the pass is timed on the graphics card's own clock (CardClock):
                // every frame it is drawn, the processor never waiting, and the guard takes the middle of the last few times
                // when it comes to choose. 2: timed both ways, the guard going by the wait as before, the log giving both.
                bool clock = Tune.GuardCardClock > 0.5f && S.Adaptive && Time.captureFramerate == 0 && CardClock.Ready;
                bool clockOnly = clock && Tune.GuardCardClock < 1.5f;
                if (clock) CardClock.Gather(Time.unscaledTime);
                if (!S.Adaptive || Time.captureFramerate > 0) guardScale = 1f;
                else
                {
                    float ms = Time.unscaledDeltaTime * 1000f, now = Time.unscaledTime;
                    timing = now >= nextTiming && ms < 250f && (guardScale < 1f || ms > Tune.GuardFast);
                    // (p165, Tune.GuardBack: timing the pass makes the processor wait for the graphics card twice, and the
                    // frame it is timed in and the next are two to four frames long: 55 to 130 ms every two seconds in
                    // session 267's launch and crashes at the high level, wherever frames were over GuardFast. So it is
                    // timed again twice as late each time the picture's size stays as it was, up to GuardBackMost seconds
                    // apart, and at once, two seconds after the last, when the frames have grown or shrunk by a quarter
                    // since it was last timed.)
                    if (!timing && Tune.GuardBack > 0.5f && timedFrame > 0f && frameMs > 0f && ms < 250f && now >= lastTiming + 2f
                        && (guardScale < 1f || ms > Tune.GuardFast) && (frameMs > 1.25f * timedFrame || frameMs < 0.75f * timedFrame))
                    { timing = true; guardEvery = 2f; }
                    if (timing) { nextTiming = now + 2f; lastTiming = now; timedFrame = frameMs; }
                    // (how long frames are, the frames the pass is timed in left out: timing it makes that frame longer; not on
                    // the card's own clock, p243)
                    if ((!timing || clockOnly) && ms < 250f) frameMs = frameMs <= 0f ? ms : Mathf.Lerp(frameMs, ms, 0.1f);
                }
                Proc.Mark("guard");
                float had = FineLines(cam, cam.pixelHeight * S.RenderScale * guardScale) / Mathf.Max(cam.pixelHeight * S.RenderScale, 1f);
                int w = Mathf.Max(64, Mathf.RoundToInt(cam.pixelWidth * S.RenderScale * had)), h = Mathf.Max(36, Mathf.RoundToInt(cam.pixelHeight * S.RenderScale * had));
                var depth = S.Depth ? Shader.GetGlobalTexture("_CameraDepthTexture") : null;
                // ((0.14.4) The game keeps its picture in display (gamma) colours, with an HDR camera too: HDR only lets it hold more
                // than white, and TUFX has developed it by now. Taken for linear light whenever the camera was HDR (TUFX, and other
                // mods of the game's looks, make it so), the smoke's own light went into it undeveloped: smoke that should have
                // shown at 124 of 255 showed at 55, a solid booster's white trail near black (a player's report, 2026-12-26).)
                bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear && cam.allowHDR && src.format != RenderTextureFormat.ARGB32 && src.format != RenderTextureFormat.Default;
                Vector3d eye = cam.transform.position;
                bool tubes = false;
                tubesOver = false;
                if (trails)
                {
                    try
                    {
                        if (Tune.PicKeepersOut > 0.5f) { boxesNoKeepers.Clear(); foreach (var x in Windows) if (!keepers.Contains(x)) boxesNoKeepers.Add(x); }
                        if (Tubes.Any && !Tubes.Failed) { Tubes.SetBoxes(Tune.PicKeepersOut > 0.5f ? boxesNoKeepers : Windows); tubes = Tubes.Prepare(cam, w, h); Tubes.TakeFrom(keepers); }
                    }
                    catch (Exception e) { TubesFailed(e); }
                    tubesDrawn = tubes; climbDrawn = false;
                    if (Climb.Any)
                    {
                        // (the windows that hold its smoke themselves: the standing one; and a follower's that has let go, while it fades)
                        try
                        {
                            holding.Clear();
                            Window held = Standing;
                            if (held != null) holding.Add(held);
                            foreach (var x in Windows) if (x != held && x.Feeds && (x == Chase || x.Retire >= 0f && x.RetireSpan == 12f)) holding.Add(x);
                            Climb.SetBoxes(holding); climbDrawn = Climb.Prepare(cam, w, h, SmokeLab.Tubes.ClimbLife()); tubes |= climbDrawn;
                        }
                        catch (Exception e) { ClimbFailed(e); }
                    }
                }
#if DEV
                if (BoxLog != null) LogBoxes(cam);
#endif
                Proc.Mark("trails made ready");
                if (!anyAwake) return tubes && DrawTubesAlone(cam, src, dst, w, h, depth, linear);

                RenderTexture acc = null, aux = null;
                // ((0.14.4) Blackrack's clouds, or Natural Weather's, laid on in this frame's picture: the near pass writes where its
                // smoke lies, and what lies behind the clouds is hidden by them (hisdim.comp); see SmokeCamera.OnRenderObject)
                LaidClouds his = HisLaid, weather = WeatherLaid;
                if ((his.On || weather.On) && Tune.HisProbe > 0.5f && Time.unscaledTime >= hisProbeNext) { hisProbeNext = Time.unscaledTime + 1f; SmokeLight.HisProbeAsk = true; }
                // (p254, Tune.SeaFlakes) a blast at sea's water drawn as its flakes, to be laid into the smoke's picture when that is done
                DrawSeaFlakes(cam, depth, w, h);
                Mark("the game's own picture", src);
                order.Clear(); parts.Clear();
                if (S.OnePass)
                {
                    // one march through every window: finest cells first, and of equals the follower, then the standing one
                    if (viewPass == null)
                    {
                        // (made anew in each flight, at its first smoke picture with windows in it: p141)
                        var madeIn = System.Diagnostics.Stopwatch.StartNew();
                        viewPass = new SmokeView(Kernels);
                        Debug.Log("[SmokeLab] the picture pass made in " + madeIn.ElapsedMilliseconds + " ms (" + SmokeView.LastNoise + ")");
                    }
                    // More windows than one pass draws (a long trail): two passes, the far one first and the near one over
                    // its picture; beyond two passes' worth they wait. Which is which: by how near the camera a window is,
                    // and a window is as near as the nearest window it is the outer window of; the follower and its outer
                    // windows are in the near pass whatever else there is, and the standing window while the camera is by
                    // it; of windows as near as each other, the finer first. (By the box's own distance alone, as it was
                    // until 2026-11-25, trail windows with cells of 64 and 128 m, which hold the camera, took the places of
                    // the follower's own outer windows; the follower's newest smoke was then judged thin against a window
                    // that had not been handed it yet, and for a second the trail under the nozzles was not there:
                    // ksp/build/run_s77, gap_launch.) The far pass leaves the near pass's boxes alone (View: leave).
                    farOrder.Clear(); ranked.Clear();
                    // (Tune.PicFinerOut, tests: windows of finer cells than that left out, their coarser windows' copies drawn)
                    foreach (var win in Windows) { win.Pass = 0; win.LeftAlone = false; win.HeldBy = 0; if (!win.Asleep) { win.Near = win.Distance(eye); if (!(Tune.PicFinerOut > 0f && win.Sim.H < Tune.PicFinerOut) && !(Tune.PicKeepersOut > 0.5f && keepers.Contains(win))) ranked.Add(win); } }
                    for (int turn = 0; turn < 4; turn++)
                        foreach (var kv in outer) if (!kv.Key.Asleep && !kv.Value.Asleep && kv.Value.Near > kv.Key.Near) kv.Value.Near = kv.Key.Near;
                    float chaseNear = Chase != null && Chase.Age < Tune.FollowerSettle ? -0.5f : -2f;      // (a new follower's chain after the standing one's: Rank)
                    if (Chase != null && !Chase.Asleep) { Chase.Near = chaseNear; foreach (var win in ranked) if (Around(win, Chase) && !Shared(win)) win.Near = chaseNear; }
                    foreach (var win in ranked) win.Settling = Chase != null && Chase.Age < Tune.FollowerSettle && (win == Chase || Around(win, Chase) && !Shared(win)) || win.Parted && win.Age < Tune.FollowerSettle;
                    if (Site != null && !Site.Asleep && Site.Near < 4f * Site.Size.y) { Site.Near = -1f; foreach (var win in ranked) if (Around(win, Site) && win.Near > -1f) win.Near = -1f; }
                    // And a window is never behind its own outer window: seen from outside, the outer one's box is the nearer
                    // of the two, so with eight windows awake it was the finest one of a nest, the blast's own, that went to
                    // the far pass, which leaves alone the very box it lies in. (A crash on the pad, 2026-11-25: the
                    // fireball's cap was not there for seven seconds and then stood in the sky with a flat foot, where it
                    // came out of its window's top into the outer one: ksp/build/run_s98, v_crash.) A nest now counts as
                    // one distance, its finest windows first, so that what is left to the far pass is its coarsest.
                    for (int turn = 0; turn < 4; turn++)
                        foreach (var kv in outer) if (!kv.Key.Asleep && !kv.Value.Asleep && kv.Key.Near > kv.Value.Near) kv.Key.Near = kv.Value.Near;
                    // (p214, Tune.UnseenLast) And a nest the camera sees nothing of after every nest it sees some of, the
                    // follower's too, so that it takes a place in a pass only if one is left. Session 449's tf at 60 s, a Kerbal
                    // X 15.8 km up seen from the ground 3.2 km from the pad: the two passes' fourteen places held the six
                    // windows round the pad, the standing chain's and two burning boosters', all below the picture's foot,
                    // and the four newest trail windows, of 8 and 16 m cells under the follower's, were not drawn: the trail
                    // there was drawn from the trail windows of 32 to 128 m cells that hold their copies (ksp/build/in_view.py).
                    foreach (var win in ranked) win.SeenNow = Tune.UnseenLast < 0.5f || !win.Unseen(cam);
                    if (Tune.UnseenLast > 0.5f)
                        for (int turn = 0; turn < 4; turn++)
                            foreach (var kv in outer)
                                if (!kv.Key.Asleep && !kv.Value.Asleep && kv.Key.SeenNow != kv.Value.SeenNow) kv.Key.SeenNow = kv.Value.SeenNow = true;
                    // (p244, Tune.UnseenPace) And whether it sees anything of the nest in a view widened by UnseenWiden, for the
                    // steps: a nest it sees nothing of is stepped at its longest step's pace (the tick's windows' state). Every
                    // window awake, whether drawn or not; a window asleep or just made counts as seen.
                    // ((p244b) And as seen: a window anything feeds, and one whose box meets the follower's coarsest window's (the
                    // follower's own nest, and the newest trail windows, which take its copy at their steps): the follower's outer
                    // windows move only when they step, so that, held back, they fell behind it and the smoke it let out outside
                    // their boxes was lost, and the trail windows made from them came out 280 to 300 m apart where 264, and
                    // thinner. Session 558.) ((p244d) And one that holds an explosive's fireball in its first half minute (SetSources'
                    // ballR): laid in a fifth of a second, it burns for twenty, and how it burns, mixes and rises goes by the length
                    // of its steps; paced at 1/15 s, it kept half as much soot again (sessions 560, 561, 564). (p244c) Or one fed
                    // within the last Tune.UnseenQuiet seconds, 0 since session 563: at 30 s, next to none was ever paced.)
                    // ((p244e, Tune.UnseenGround 0) And one standing on the ground: a pad's cloud paced came out with a quarter to
                    // four fifths more of itself over 0.05/m, in six launches of six (sessions 559, 565): the air's mixing goes by
                    // the length of its steps.)
                    var chaseTop = Chase != null && !Chase.Asleep && Windows.Contains(Chase) ? Coarsest(Chase) : null;
                    foreach (var win in Windows)
                        win.SeenWide = win.Asleep || Tune.UnseenPace < 0.5f || win.Fed > 0 || win.Quiet < Tune.UnseenQuiet || win.Sim.BallR > 0f
                                       || (Tune.UnseenGround < 0.5f && win.Sim.Ground)
                                       || (chaseTop != null && (win == chaseTop || Meets(win, chaseTop)))
                                       || !win.Unseen(cam, Mathf.Max(1f, Tune.UnseenWiden));
                    if (Tune.UnseenPace > 0.5f)
                        for (int turn = 0; turn < 4; turn++)
                            foreach (var kv in outer)
                                if (!kv.Key.Asleep && !kv.Value.Asleep && kv.Key.SeenWide != kv.Value.SeenWide) kv.Key.SeenWide = kv.Value.SeenWide = true;
                    ranked.Sort(ByNearness);
                    // (Tune.PassMost, for tests: fewer windows in the near pass, the rest far, p128)
                    int nearMost = Mathf.Clamp(Mathf.RoundToInt(Tune.PassMost), 1, SmokeView.Max);
                    if (Tune.PassJoin > 0.5f && ranked.Count > nearMost) JoinPasses(nearMost, Chase != null && !Chase.Asleep ? chaseNear : 0f);
                    else
                    for (int i = 0; i < ranked.Count && i < nearMost + SmokeView.Max; i++)
                    {
                        ranked[i].Pass = i < nearMost ? 1 : 2;
                        (i < nearMost ? order : farOrder).Add(ranked[i]);
                    }
                    // (each pass wants its windows finest cells first, and of equals the follower, then the standing one)
                    order.Sort(ByFineness); farOrder.Sort(ByFineness);
                    // (2026-12-16) No window left to draw, though some are awake (Tune.PicFinerOut, for tests, can leave out
                    // every one): only the trails. View.Draw takes its first window as the frame's own (wins[0]), and with none
                    // the drawing stopped after an error and the old engine made the flight's smoke (session 427's n9E).
                    if (order.Count == 0) { FreeFlakes(); return tubes && DrawTubesAlone(cam, src, dst, w, h, depth, linear); }
                    // (session 613, Tune.PicDots) the lines of sight drawn this frame: all the picture's pixels, or one of each two by two (Dots.cs)
                    Proc.Mark("windows in order");
                    int vw = w, vh = h;
                    bool dots = false;
                    float dotUnit = 0.5f / Mathf.Pow(2f, Shown);
                    try { dots = Tune.CostMap < 0.5f && Dots.Begin(cam, w, h, depth, order, farOrder); if (dots) { vw = Dots.Dw; vh = Dots.Dh; } }
                    catch (Exception e) { DotsFailed(e); dots = false; }
                    // ((0.14.4), Tune.TubesWhole) the missiles' trails and torn tanks' streams after it, a line through every pixel (LayTubes)
                    if (dots && tubesDrawn && Tune.TubesWhole > 0.5f && Kernels.Has("tubelay")) { tubesOver = true; tubes = climbDrawn; }
                    Proc.Mark("lines begun");
                    acc = Volumes.Picture(vw, vh);
                    acc.filterMode = FilterMode.Bilinear;
                    aux = Volumes.Picture(vw, vh);
                    aux.filterMode = FilterMode.Point;
                    viewPass.Detail = S.Detail; viewPass.Bumps = Tune.LumpBumps; viewPass.Veil = Tune.LumpVeil; viewPass.VeilCut = Tune.LumpVeilCut; viewPass.Halo = Tune.LumpHalo; viewPass.Fade = Tune.LumpFade; viewPass.Face = Tune.LumpFace; viewPass.LumpSkip = Tune.LumpSkip; viewPass.SkinK = Tune.LumpSkinK; viewPass.Warp = Tune.LumpWarp; viewPass.Crease = Tune.LumpCrease; viewPass.WarpScale = Tune.LumpWarpScale; viewPass.Keep = Tune.LumpKeep; viewPass.KeepW = Tune.LumpKeepW; viewPass.KeepA = Tune.LumpKeepA; viewPass.KeepRamp = Tune.LumpKeepRamp; viewPass.KeepReach = Tune.LumpKeepReach; viewPass.Frames = Tune.OtherFrames; viewPass.SoftGive = Tune.SoftGive; viewPass.Ragged = Mathf.Clamp(Tune.SeamRagged, 0f, 4f); viewPass.RagLen = Mathf.Clamp(Tune.SeamRagLen, 0.25f, 8f); viewPass.SameDeep = Tune.SameDeep; viewPass.SameBand = Tune.SameBand; viewPass.FallSeam = FallSeamNow(); viewPass.TrOnly = Tune.PicTrOnly;
                    viewPass.Blocks = Tune.BlockSkip > 0.5f; viewPass.SunChain = Tune.SunChain > 0.5f; viewPass.ChainTie = Tune.ChainTie; viewPass.TopFade = Tune.TopFade; viewPass.ClearFade = Tune.ClearFade > 0.5f; viewPass.Skip = Tune.EmptySkip; viewPass.Thin = Tune.ThinOut; viewPass.PixK = Tune.PixStep; viewPass.LodK = Tune.FarLod; viewPass.Budget = Tune.RayBudget; viewPass.GlowStep = Tune.GlowStep; viewPass.GlowKeep = Tune.GlowKeep; viewPass.GlowMost = Mathf.Clamp(Mathf.RoundToInt(Tune.GlowMost), 0, 48); viewPass.GlowSub = Tune.GlowSub; viewPass.GlowNear = Tune.GlowNear; viewPass.FireBend = Tune.FireBend; viewPass.FireSmooth = Tune.FireSmooth; viewPass.FireAges = Tune.FireSkin > 0f ? Tune.FireAges : 0f; viewPass.GlowFine = Tune.GlowFine; viewPass.GlowEdges = Tune.GlowEdges; viewPass.StepK = Tune.StepK; viewPass.Deep = Tune.DeepStep; viewPass.ThinStep = Tune.ThinStep; viewPass.ThinMost = Tune.ThinMost; viewPass.BlockMost = Tune.BlockMost; viewPass.LumpDeep = Tune.LumpDeep; viewPass.StopT = Tune.MarchStop; viewPass.LinK = Tune.ThinLinear; viewPass.Split = Tune.SplitTest; viewPass.Tiny = Tune.TinyStep; viewPass.Jitter = Tune.Jitter > 0.5f;
                    if (dots) viewPass.StepK = Tune.DotStepK;
                    SeaFoamOn(viewPass);                                                    // (p169e, since session 298)
                    viewPass.FaceHeld = Tune.FaceHeld > 0.5f;                               // (p211)
                    if (timing && !clockOnly) { Atlas.Sync(src); guardClock.Reset(); guardClock.Start(); }
                    if (clock) CardClock.Before();
                    RenderTexture behind = null, shadeTex = null, farAt = null;
                    int farShade = 0;
                    bool far = farOrder.Count > 0;
                    // (p143: the missile trails' picture, and where along each ray their smoke lies, go into the same two
                    // pictures as the far pass's, to the right of it: the near pass reads 63 textures, and the game runs none
                    // with more than 64. Twice as wide where there is a far pass too.)
                    int bw = far && tubes ? 2 * vw : vw;
                    if (far || tubes)
                    {
                        behind = Volumes.Picture(bw, vh);
                        behind.filterMode = FilterMode.Point;
                        // (p128: and where along each ray its smoke lies, for the near pass to lay it in there and not behind all
                        // of its own: Tune.FarDepth; always where there are trails, whose picture is laid in so)
                        if (Tune.FarDepth > 0.5f || tubes)
                        {
                            farAt = Volumes.Picture(bw, vh);
                            farAt.filterMode = FilterMode.Point;
                        }
                    }
                    if (far)
                    {
                        // (p70: the shadow on the scene over the windows of both passes, once; the far pass then folds in
                        // none and the near pass reads it. Each pass folded in its own until 2026-12-03: twice the shadow's
                        // floor, and the smoke a new window had copied counted twice. Tune.OneShade.)
                        if (Tune.OneShade > 0.5f)
                        {
                            shadeTex = RenderTexture.GetTemporary(vw, vh, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear);
                            shadeTex.filterMode = FilterMode.Point;
                            shadeAll.Clear(); shadeAll.AddRange(order); shadeAll.AddRange(farOrder);
                            // ((0.14.4) with the mod's "Smoke's shadow" off there is none to work out: Window.ShadowFloor)
                            if (VolumetricExplosions.Settings.Shadows) viewPass.Shade(shadeTex, cam, shadeAll, depth, order[0]);
                            else { Graphics.SetRenderTarget(shadeTex); GL.Clear(false, true, Color.clear); }
                            farShade = 2;
                        }
                        // (The boxes it leaves alone are those of near windows that can hold the same smoke as one of its own:
                        // windows on one frame take each other's smoke where they overlap, Window.TakeFrom, and windows on
                        // different frames never do. A blast's outer window in this pass lost what it held wherever the
                        // standing window's chain, another frame's, had a box.)
                        leave.Clear();
                        // (And only where the near window is the FINER of the two: a window takes the smoke of every finer
                        // window on its frame that it meets, so in a finer near window's box a far window holds a copy; windows
                        // of one size take nothing from each other. A crash on the pad, 2026-11-30, three blasts' nests awake:
                        // one blast's 8 m outer window went to the far pass, another blast's own window, also of 8 m and on the
                        // same frame, was near, and the far window's smoke inside that box, a column's whole middle, was left
                        // to a window that did not hold it: for six seconds the cloud's head stood in the sky over nothing,
                        // until a window was made and the order changed. ksp/build/run_s114, v_crash3, frames 1000 to 1310.)
                        // ((p210, Tune.FarLeaveMeets, session 430) and only far windows that meet it: one that does not holds no
                        // copy of its smoke. A trail window of the standing frame, its floor at 520 m, made the far pass leave the
                        // standing 2 m and 4 m windows' boxes on the pad alone, a crash's windows' smoke in them too, drawn in
                        // neither pass there: the crash's column cut straight at the 4 m window's east face, session 429's e110f.)
                        // ((p211, Tune.CrossPass, session 431) Each near window's box left alone by the far windows drawn behind
                        // it where they meet, of any frame, and by those alone (a mask a box: view.comp): one pass of all the
                        // windows would draw the near one there, and the far windows drawn in front of it as they are (with
                        // PassJoin none is). Each such window holds a copy of the near one's state there: a coarser one of its
                        // frame (Window.TakeFrom), one of another frame (ShareNests, DrawnBefore across the passes). Not one
                        // of its frame and its cells: those take nothing from each other, one pass draws the point from the
                        // one it lies deeper inside (view.comp's uSameDeep), and split between the passes they are drawn
                        // both, as before.)
                        leaveMask.Clear();
                        if (Tune.CrossPass > 0.5f)
                            foreach (var n in order)
                            {
                                int m = 0;
                                for (int j = 0; j < farOrder.Count && j < SmokeView.Max; j++)
                                {
                                    var f = farOrder[j];
                                    if (ByFineness(n, f) < 0 && Meets(n, f) && !(f.SameFrame(n) && Mathf.Abs(f.Sim.H - n.Sim.H) < 0.01f * n.Sim.H)) m |= 1 << j;
                                }
                                if (m != 0) { leave.Add(n); leaveMask.Add(m); n.LeftAlone = true; n.HeldBy = m; }
                            }
                        else
                        {
                            bool meetsOnly = Tune.FarLeaveMeets > 0.5f;
                            foreach (var n in order)
                            {
                                bool copy = false, own = false;
                                foreach (var f in farOrder)
                                    if (f.SameFrame(n) && (!meetsOnly || Meets(n, f))) { if (n.Sim.H < f.Sim.H - 1e-3f) copy = true; else own = true; }
                                if (copy && !own) { leave.Add(n); leaveMask.Add((1 << SmokeView.Max) - 1); n.LeftAlone = true; n.HeldBy = (1 << SmokeView.Max) - 1; }
                            }
                        }
                        viewPass.Draw(behind, farAt != null ? farAt : aux, cam, farOrder, depth, false, null, null, leave, false, null, farShade, null, farAt != null,
                                      null, -1, false, tubes, leaveMask);
                        if (profiling) Mark("the smoke's far picture (" + farOrder.Count + " windows)", behind);
                    }
                    int trailX = -1;
                    if (tubes && DrawTubes(behind, farAt, far ? vw : 0, vw, vh, cam, depth, true))
                    {
                        trailX = far ? vw : 0;
                        if (profiling) Mark("the missile trails' picture (" + Tubes.Segments + " pieces of " + Tubes.Count + " trails)", behind);
                    }
                    Proc.Mark("pictures, values");
                    glows.Clear();
                    foreach (var b in Blasts)
                    {
                        if (b.Brands.Count == 0 || Tune.BrandGlow <= 0f) continue;
                        Vector3d e, up, n; b.Axes(out e, out up, out n);
                        Vector3d o = b.World;
                        foreach (var br in b.Brands)
                        {
                            float brOp = 0.8f * Mathf.Sqrt(br.Out);
                            if (brOp < 0.01f) continue;                   // (gone out: a piece lying burnt out has no flame, p96)
                            var brGlow = new Glow { World = o + e * br.Pos.x + up * br.Pos.y + n * br.Pos.z, R = br.Radius, T = br.Solid ? 2700f : 1800f, Opacity = brOp, Seed = br.Seed };
                            if (Tune.BrandFlame > 0.5f) Tongue(ref brGlow, br, e, up, n);
                            glows.Add(brGlow);
                        }
                    }
                    if (Tune.PuffFlames > 0.5f) PuffGlows();                                    // (p104)
                    if (Tune.GlowRank > 0.5f && glows.Count > 0) RankGlows(cam, eye);          // (p103)
                    Proc.Mark("glows");
                    coresLeft = climbDrawn ? Mathf.Max(0f, coresLeft - Time.deltaTime / 0.7f) : 1f;
                    viewPass.CoreShare = coresLeft * coresLeft;
                    for (int rep = 0; rep < Mathf.Max(1, S.DrawX); rep++) viewPass.Draw(acc, aux, cam, order, depth, AirFlames && !HostFlames, behind, glows, null, AirFlames && Tune.SmokyCores > 0.5f && coresLeft > 0.01f, shadeTex, shadeTex != null ? 1 : 0, farAt, false, far ? farOrder : null, trailX, !far, deepOut: Tune.CostMap < 0.5f);
                    if (shadeTex != null) RenderTexture.ReleaseTemporary(shadeTex);
                    {
                        // ((session 614) whether the computed picture can be seen: on this card, the first time there is something to see)
                        bool smokes = false;
                        foreach (var x in order)
                        {
                            if (x.Fed == 0 || x.Age < 2f || x.Light.Densest < 0.02f || x.Unseen(cam)) continue;
                            // (the middle of the box its smoke lay in when it was last looked up, well inside the picture)
                            Vector3 on = cam.WorldToViewportPoint((Vector3)x.WinToWorld(Vector3.Scale(0.5f * (x.Light.BoundsLo + x.Light.BoundsHi), x.Size)));
                            if (on.z > 0f && on.x > 0.08f && on.x < 0.92f && on.y > 0.08f && on.y < 0.92f) smokes = true;
                        }
                        Volumes.Look(acc, smokes);
                    }
                    if (dots)
                    {
                        if (profiling) Mark("the smoke's lines (" + order.Count + " windows)", acc, "F2");
                        try { Dots.Take(ref acc, ref aux, cam, order, farOrder, dotUnit, profiling ? (what, rt) => Mark(what, rt, "F2") : (Action<string, RenderTexture>)null); }
                        catch (Exception e) { DotsFailed(e); }
                    }
                    if (tubesOver)
                    {
                        LayTubes(ref acc, ref aux, cam, depth);
                        if (profiling) Mark("the missile trails laid in (" + Tubes.Segments + " pieces of " + Tubes.Count + " trails)", acc);
                    }
                    if (clock) CardClock.After();
                    float took = -1f;
                    if (timing)
                    {
                        float waited = -1f, onCard = clock ? CardClock.Recent(Time.unscaledTime, 1f) : -1f;
                        if (!clockOnly) { Atlas.Sync(acc); waited = (float)guardClock.Elapsed.TotalMilliseconds; }
                        if (clock && !clockOnly)
                            happened += "the pass timed " + waited.ToString("F1") + " ms by waiting, " + (onCard >= 0f ? onCard.ToString("F1") : "-") +
                                        " on the card's clock (newest " + CardClock.Newest.ToString("F1") + "); ";
                        took = clockOnly ? onCard : waited;
                        // (none on the card's clock yet, a moment after the smoke came into view: timed again the next frame)
                        if (took < 0f) { nextTiming = 0f; timing = false; }
                    }
                    if (timing)
                    {
                        PictureMs = took;
                        // the pass's cost goes with the picture's pixels: the size that would bring it to the budget,
                        // most of the way there at once (and no fiddling over a few hundredths)
                        // (The pass's share of the frame: what is left of the frame aimed at after everything else in it, the
                        // windows' steps, their lighting and the game's own picture. With a fixed 12 ms the heaviest view of
                        // a launch at the high level ran at 40 frames a second on a fast card, the pass at its 12 ms and the
                        // rest of the frame at 11: ksp/build/run_s87, whole_high_launch.)
                        float besides = frameMs > 0f ? Mathf.Max(frameMs - PictureMs, 0f) : 0f;
                        float share = Mathf.Clamp(Tune.FrameTarget - besides, Tune.PictureLeast, Tune.PictureBudget);
                        // ((session 614) of the size it was drawn at: the smoke's own, where that is the smaller)
                        float want = Mathf.Clamp(Mathf.Min(guardScale, had) * Mathf.Sqrt(share / Mathf.Max(PictureMs, 0.5f)), Tune.GuardFloor, 1f);
                        float to = Mathf.Round(Mathf.Lerp(guardScale, want, 0.75f) * 50f) / 50f;
                        if (Mathf.Abs(to - guardScale) >= 0.04f || (to >= 1f && guardScale < 1f))
                        {
                            guardScale = Mathf.Clamp(to, Tune.GuardFloor, 1f);
                            happened += "picture scale " + guardScale.ToString("F2") + " (the pass took " + PictureMs.ToString("F0") + " ms of a frame of " + frameMs.ToString("F0") + "); ";
                            guardEvery = 2f;
                        }
                        else if (Tune.GuardBack > 0.5f) guardEvery = Mathf.Min(2f * guardEvery, Mathf.Max(Tune.GuardBackMost, 2f));
                        if (Tune.GuardBack > 0.5f) nextTiming = lastTiming + guardEvery;          // (p165)
                    }
                    if (profiling)
                    {
                        if (profiling) Mark("the smoke's picture (" + order.Count + " windows)", acc);
                        // (p175, Tune.ProbePasses: the same picture again into textures kept for the flight, and the sun's shade
                        // pass, each timed; only where the picture had no far pass and no trails, so that the call is the same)
                        if (Tune.ProbePasses > 0.5f) ProbePasses(cam, order, depth, w, h, behind == null && shadeTex == null && farAt == null);
                        Debug.Log("[SmokeLab] one frame's parts on the graphics card, ms: " + prof);
                        LastProfile = prof.ToString();
                        profiling = false; ProfileOnce = false;
                    }
                    if (behind != null) RenderTexture.ReleaseTemporary(behind);
                    if (farAt != null) RenderTexture.ReleaseTemporary(farAt);
                    // a small copy of what each pixel cost (view.comp writes it beside the scene's depth), for CostNote
                    if (lastCost == null) { lastCost = new RenderTexture(320, 180, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); lastCost.filterMode = FilterMode.Point; }
                    Graphics.Blit(aux, lastCost);
                    lastCostW = aux.width; lastCostH = aux.height; lastCostDeep = Tune.CostMap < 0.5f;
                    order.Clear();
                }
                // otherwise window by window, back to front (0 whole, 1 in front of the follower's box, 2 behind it)
                var rest = new List<Window>();
                if (!S.OnePass) foreach (var win in Windows) if (win != Chase) rest.Add(win);
                rest.Sort((a, b) => b.Distance(eye).CompareTo(a.Distance(eye)));          // farthest first
                float dChase = Chase != null ? Chase.Distance(eye) : 0f;
                if (S.OnePass) { }
                else if (Chase == null) foreach (var win in rest) { order.Add(win); parts.Add(0); }
                else
                {
                    foreach (var win in rest) if (!win.Overlaps(Chase) && win.Distance(eye) >= dChase) { order.Add(win); parts.Add(0); }
                    foreach (var win in rest) if (win.Overlaps(Chase)) { order.Add(win); parts.Add(2); }
                    order.Add(Chase); parts.Add(0);
                    for (int i = rest.Count - 1; i >= 0; i--) if (rest[i].Overlaps(Chase)) { order.Add(rest[i]); parts.Add(1); }
                    foreach (var win in rest) if (!win.Overlaps(Chase) && win.Distance(eye) < dChase) { order.Add(win); parts.Add(0); }
                }
                for (int i = 0; i < order.Count; i++)
                {
                    var next = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                    next.filterMode = FilterMode.Bilinear;
                    var win = order[i];
                    // the smoke's shadow on the game's surfaces: once per window (the part in front), and where a standing
                    // window holds the same smoke as the follower, from the standing one only
                    bool shade = parts[i] != 2 && (win != Chase || rest.Count == 0 || !AnyOverlap(rest));
                    win.Draw(cam, next, depth, acc, Chase, parts[i], shade);
                    if (acc != null) RenderTexture.ReleaseTemporary(acc);
                    acc = next;
                }
                // (p226, Tune.EarthDots) an explosive's earth drawn as its clods, over and under the smoke's picture
                // ((2026-12-29) after a blast at sea's flakes: the foam lies behind them)
                // (p254) a blast at sea's flakes into the smoke's picture
                LayFlakes(ref acc, ref aux, w, h, S.OnePass && Tune.CostMap < 0.5f);
                acc = DrawEarthDots(cam, acc, depth, w, h);
                // a small copy of the smoke's own picture, for the test log (Describe reads it back)
                if (lastSmoke == null)
                {
                    lastSmoke = new RenderTexture(160, 90, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                    lastSmoke.filterMode = FilterMode.Bilinear;
                }
                Graphics.Blit(acc, lastSmoke);
                // The game's picture can arrive upside down against every other texture (Unity, Direct3D, anti-aliasing on);
                // Unity's own copy puts it the usual way up, and the kernels then work row for row.
                var scene = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
                Graphics.Blit(src, scene);
                var done = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
                Windows[0].Light.Composite(scene, acc, done, Shown, linear, S.Glare, aux, depth,
                                           new Vector4(1f, cam.nearClipPlane, cam.farClipPlane, SystemInfo.usesReversedZBuffer ? 1f : 0f),
                                           Tune.CostMap < 0.5f ? his : default(LaidClouds), Tune.CostMap < 0.5f ? weather : default(LaidClouds), TanHalf(cam), S.OnePass && toldDeep);
                if (aux != null) RenderTexture.ReleaseTemporary(aux);
                Graphics.Blit(done, dst);
                RenderTexture.ReleaseTemporary(done);
                RenderTexture.ReleaseTemporary(scene);
                RenderTexture.ReleaseTemporary(acc);
                FreeFlakes();
                Proc.Mark("the rest");
                DrawMs = Mathf.Lerp(DrawMs, (float)watch.Elapsed.TotalMilliseconds, 0.05f);
                return true;
            }
            catch (Exception e)
            {
                FreeFlakes();
                // ((session 614) the computed picture's error, if it was that: drawn from the next frame on; the same again without it and the simulated air stops, as before)
                if (Volumes.On) { Volumes.Fail(e); return false; }
                broken = true;
                Debug.LogError("[SmokeLab] drawing stopped after an error: " + e);
                return false;
            }
        }

        /// <summary>
        /// (session 614, 2026-12-28, Tune.PicCells) How many lines the smoke's picture is drawn with, of whole, the screen's. No more than give a cell of the finest smoke in view PicCells pixels where the middle of its box is: what
        /// lies between two cells is even, and lines drawn through it only cost (at 1080p and up the picture was the dearest part of a blast, its cost by the pixel; a blast 120 m off in cells of 2 m drawn with 360 lines or 1080
        /// differed by a third of a level of 255). No fewer than PicLeast, nor than one in PicLarge of the screen's: the streaks behind burning pieces are thinner than a cell. All of them where something finer than cells is drawn in:
        /// a craft's own dense trail, a missile's, an explosive's clods of earth, a sea blast's flakes. In eighths of the screen's, and down a step only when well under it, so that it seldom changes (Dots.cs carries the picture over).
        /// </summary>
        float FineLines(Camera cam, float whole)
        {
            float least = Mathf.Max(Tune.PicLeast, whole / Mathf.Max(Tune.PicLarge, 1f)), open = 2f * Mathf.Tan(0.5f * Mathf.Deg2Rad * cam.fieldOfView), most = 0f;
            toldDeep = false;
            if (Tune.PicCells <= 0f || !Slides || whole <= least)
            {
#if DEV
                FineWhy = "of " + whole.ToString("F0") + " lines all; the guard has " + guardScale.ToString("F2");
#endif
                fineOf = 8; return whole;
            }
            if (Spouts.Count > 0 || Tubes.Any && Tubes.Fine || Tune.SeaFoamField > 0.5f && FoamField() != null) most = 1e9f;
            else
            {
                if (Climb.Any) most = Tune.PicRound * Climb.Fine;
                Vector3d eye = cam.transform.position;
                foreach (var x in Windows)
                    if (!x.Asleep && !x.Unseen(cam)) most = Mathf.Max(most, Tune.PicCells * (x.ToWin(eye) - 0.5f * x.Size).magnitude * x.Sim.Mx / Mathf.Max(x.Size.x, 1f));
            }
            float want = 8f * Mathf.Max(least, most * open) / whole;
            int step = Mathf.Clamp(Mathf.CeilToInt(want - 0.01f), 1, 8);
            if (step > fineOf || want < fineOf - 1.2f) fineOf = step;
#if DEV
            FineWhy = "of " + whole.ToString("F0") + " lines " + fineOf + "/8; the guard has " + guardScale.ToString("F2") + "; wanted " + want.ToString("F2") + " eighths; spouts " + Spouts.Count + ", trails " + (Tubes.Any ? Tubes.Fine ? "dense" : "thin" : "none") + ", the craft's " + (Climb.Any ? (Tune.PicRound * Climb.Fine * open).ToString("F0") : "none");
#endif
            toldDeep = fineOf < 8;
            return whole * fineOf / 8f;
        }
        int fineOf = 8;                                     // (the eighths of the screen's lines the smoke's picture has now)
        bool toldDeep;                                      // (whether it has fewer than the screen, laid on by where each line's smoke lies)
#if DEV
        internal static string FineWhy = "";
#endif
        /// <summary>For the tests: the eighths of the screen's lines the smoke's picture has now.</summary>
        public int FineOf { get { return fineOf; } }

        /// <summary>(p143) The missile trails drawn into pic and aux from column offX on; false, and the trails the old engine's from
        /// then on, after an error (logged), which must not stop the windows' smoke.</summary>
        bool DrawTubes(RenderTexture pic, RenderTexture aux, int offX, int w, int h, Camera cam, Texture depth, bool stats)
        {
            if (!climbDrawn)
            {
                try { Tubes.Draw(pic, aux, offX, w, h, cam, depth, stats); return true; }
                catch (Exception e) { TubesFailed(e); return false; }
            }
            // (session 613: the flown craft's trail; the missiles', where there are any, drawn first and laid in with it)
            RenderTexture first = null, firstAt = null;
            try
            {
                if (tubesDrawn && !tubesOver)
                {
                    first = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); firstAt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                    first.filterMode = firstAt.filterMode = FilterMode.Point;
                    try { Tubes.Draw(first, firstAt, 0, w, h, cam, depth, stats); }
                    catch (Exception e) { TubesFailed(e); RenderTexture.ReleaseTemporary(first); RenderTexture.ReleaseTemporary(firstAt); first = firstAt = null; }
                }
                Climb.Draw(pic, aux, offX, w, h, cam, depth, stats, first, firstAt);
                return true;
            }
            catch (Exception e) { ClimbFailed(e); return false; }
            finally { if (first != null) RenderTexture.ReleaseTemporary(first); if (firstAt != null) RenderTexture.ReleaseTemporary(firstAt); }
        }
        bool tubesDrawn, climbDrawn;
        bool tubesOver;                                     // ((0.14.4) this frame's missiles' trails and streams are laid in after the windows' smoke)
        Kernel tubeLay;
        /// <summary>((0.14.4), Tune.TubesWhole) The missiles' trails and the streams out of torn tanks, drawn with a line through every pixel, laid into the windows' smoke's finished picture (tubelay.comp).</summary>
        void LayTubes(ref RenderTexture acc, ref RenderTexture aux, Camera cam, Texture depth)
        {
            int w = acc.width, h = acc.height;
            Func<FilterMode, RenderTexture> room = m => { var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); rt.filterMode = m; return rt; };
            RenderTexture pic = room(FilterMode.Point), at = room(FilterMode.Point), img = room(FilterMode.Bilinear), known = room(FilterMode.Point);
            try
            {
                Tubes.Draw(pic, at, 0, w, h, cam, depth, true, true);
                if (tubeLay == null) tubeLay = Kernels.Get("tubelay");
                tubeLay.Flat("uAcc", acc).Flat("uAux", aux).Flat("uTub", pic).Flat("uTubAt", at).RunFlat(img, known);
                var a = acc; var b = aux;
                acc = img; aux = known; img = a; known = b;
            }
            catch (Exception e) { TubesFailed(e); }
            foreach (var rt in new[] { pic, at, img, known }) RenderTexture.ReleaseTemporary(rt);
        }
        float coresLeft = 1f;                               // (how much of a smoky engine's own glow in the windows is still drawn: it fades as its trail becomes a body with a glow of its own)
        /// <summary>(session 613) The most steps a second a window takes now: the level's, or Tune.DotRate where the picture carries the smoke on between two (Dots.cs).</summary>
        float MostSteps { get { return Slides ? Mathf.Min(S.StepRate > 0f ? S.StepRate : 1e3f, Tune.DotRate) : S.StepRate; } }
        bool Slides { get { return Tune.PicDots > 0.5f && Tune.DotShift > 0.5f && Tune.DotRate > 0f && !Dots.Failed && Kernels != null && Kernels.Has("dotkeep"); } }
        /// <summary>The shortest time between two steps of a window now (0: none), s. An outer one's smoke goes half as many of its cells in the same time: it is stepped the less often (Tune.DotOuter), where the picture carries the smoke on.</summary>
        float StepWait(Window w) { return mostSteps > 0f ? 0.92f / mostSteps * (slides ? Mathf.Pow(2f, Mathf.Clamp(Tune.DotOuter, 0f, 1f) * Mathf.Min(w.Level, 4)) : 1f) : 0f; }
        float mostSteps; bool slides;
        /// <summary>Whether a window that is awake takes a step in this frame.</summary>
        bool StepsIn(Window w) { return w.Due && w.Owed > 1e-4f && (mostSteps <= 0f || w.Owed >= StepWait(w)); }
        void DotsFailed(Exception e)
        {
            Dots.Failed = true;
            Dots.Release();
            Debug.LogError("[SmokeLab] drawing by dots stopped after an error (whole pictures from now on): " + e);
        }
        readonly List<Window> holding = new List<Window>();

        void ClimbFailed(Exception e)
        {
            Climb.Failed = true;
            Climb.Clear();
            Riding = false;
            Debug.LogError("[SmokeLab] the craft's own trail stopped after an error (windows of simulated air from now on): " + e);
        }

        void TubesFailed(Exception e)
        {
            Tubes.Failed = true;
            Tubes.Clear();
            Debug.LogError("[SmokeLab] the missile trails stopped after an error (the old engine's from now on): " + e);
        }

        /// <summary>The exposure the smoke is shown at: the camera's by day, opened or closed by as much as a film has done it to the
        /// finished picture under it (Overhead.FilmOpened).</summary>
        float Shown { get { return S.Ev100 - Overhead.FilmOpened(); } }

        void AirlessFailed(Exception e)
        {
            Airless.Failed = true;
            Airless.Clear();
            Debug.LogError("[SmokeLab] the blasts with no air round them stopped after an error (the old engine's from now on): " + e);
        }

        /// <summary>(session 612) The blasts with no air round them, over the picture with the smoke in it, or the game's own where there is none.</summary>
        internal bool DrawAirless(Camera cam, RenderTexture src, RenderTexture dst)
        {
            if (broken || !HostOn || S == null || !S.Enabled || !S.Draw || !Airless.Any) return false;
            try
            {
                var depth = S.Depth ? Shader.GetGlobalTexture("_CameraDepthTexture") : null;
                bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear && cam.allowHDR && src.format != RenderTextureFormat.ARGB32 && src.format != RenderTextureFormat.Default;
                return Airless.Draw(cam, src, dst, S.RenderScale * guardScale, S.Ev100, Shown, S.Glare, depth, linear, HisLaid, WeatherLaid, TanHalf(cam));
            }
            catch (Exception e) { AirlessFailed(e); return false; }
        }

#if DEV
        /// <summary>(Tests, ksp/seamlook.py) A file a line is written to each frame: the windows as the camera sees them, each corner by its place on the picture (0 to 1, from below) and its distance.</summary>
        internal static System.IO.StreamWriter BoxLog;
        void LogBoxes(Camera cam)
        {
            var b = new StringBuilder(); var inv = System.Globalization.CultureInfo.InvariantCulture;
            b.Append(Time.frameCount).Append(' ').Append(Time.time.ToString("F3", inv));
            for (int i = 0; i < Windows.Count; i++)
            {
                Window x = Windows[i];
                b.Append(" | ").Append(i).Append(' ').Append(x == Site ? 's' : x == Chase ? 'c' : IsOuter(x) ? 'o' : 'b').Append(' ').Append(x.Level).Append(' ').Append(x.Sim.H.ToString("0.###", inv)).Append(' ').Append(x.Asleep ? 0 : 1).Append(' ').Append(x.Presence.ToString("F2", inv))
                 .Append(' ').Append(x.Retire >= 0f ? 1 : 0).Append(' ').Append(x.Age.ToString("F2", inv));
                for (int c = 0; c < 8; c++)
                {
                    Vector3 p = x.Sim.Origin + x.Sim.H * new Vector3((c & 1) != 0 ? x.Sim.Nx : 0, (c & 2) != 0 ? x.Sim.Ny : 0, (c & 4) != 0 ? x.Sim.Nz : 0);
                    Vector3 v = cam.WorldToViewportPoint((Vector3)x.InWorld(p));
                    b.Append(' ').Append(v.x.ToString("F4", inv)).Append(',').Append(v.y.ToString("F4", inv)).Append(',').Append(v.z.ToString("F1", inv));
                }
            }
            BoxLog.WriteLine(b.ToString()); BoxLog.Flush();
        }
#endif

        /// <summary>(p143) The missile trails alone over the game's picture, where no window is awake to lay them into its smoke.</summary>
        bool DrawTubesAlone(Camera cam, RenderTexture src, RenderTexture dst, int w, int h, Texture depth, bool linear)
        {
            var acc = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            acc.filterMode = FilterMode.Bilinear;
            var aux = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            aux.filterMode = FilterMode.Point;
            try
            {
                if (!DrawTubes(acc, aux, 0, w, h, cam, depth, false)) return false;
                if (profiling) Mark("the missile trails' picture, alone (" + Tubes.Segments + " pieces of " + Tubes.Count + " trails)", acc);
                // (a small copy of the smoke's own picture, for the test log, as the windows' is)
                if (lastSmoke == null)
                {
                    lastSmoke = new RenderTexture(160, 90, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                    lastSmoke.filterMode = FilterMode.Bilinear;
                }
                Graphics.Blit(acc, lastSmoke);
                var scene = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
                Graphics.Blit(src, scene);
                var done = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
                Tubes.Composite(scene, acc, done, Shown, linear, S.Glare, aux, depth,
                                new Vector4(1f, cam.nearClipPlane, cam.farClipPlane, SystemInfo.usesReversedZBuffer ? 1f : 0f),
                                HisLaid, WeatherLaid, TanHalf(cam));
                Graphics.Blit(done, dst);
                RenderTexture.ReleaseTemporary(done);
                RenderTexture.ReleaseTemporary(scene);
                DrawMs = Mathf.Lerp(DrawMs, (float)watch.Elapsed.TotalMilliseconds, 0.05f);
                return true;
            }
            finally
            {
                RenderTexture.ReleaseTemporary(acc);
                RenderTexture.ReleaseTemporary(aux);
            }
        }

        bool AnyOverlap(List<Window> rest)
        {
            foreach (var w in rest) if (w.Overlaps(Chase)) return true;
            return false;
        }

        // (p254, Tune.SeaFlakes) a blast at sea's flakes this frame: their samples (light and cover; depth and 1 / shade), the host's
        // depth with them in it, the part of the smoke's picture they cover and that picture's size and samples a pixel across
        RenderTexture flakeC, flakeZ;
        Vector4 flakeRect, flakePic;
        // (2026-12-29) what of this frame's flakes is a veil, how far spread and which way up (SprayParts.Veil), and the host's own depth, with nothing of ours in it
        Vector4 flakeVeil, flakeUp, flakeHostPar;
        Texture flakeHost;
        RenderTexture flakeV0, flakeV1;                         // the veils alone, small and spread (seaflake.comp MODE 0, 3), and how many pixels of the smoke's picture a texel is across
        int flakeCoarse = 2;
        Kernel flakeLay, flakeSmall, flakeSpread;
        bool flakesSaid;
        int flakeProbeNext;
        float flakeProbeAge;
        static readonly float[] FlakeProbeAt = { 0.5f, 1f, 2f, 3f, 4f, 6f, 8f, 1e9f };

        /// <summary>
        /// (p254, Tune.SeaFlakes) A blast at sea's water drawn as its flakes before the smoke (SprayParts.DrawFlakes) in the part
        /// of the smoke's picture (<paramref name="w"/> by <paramref name="h"/>) its blasts' boxes fall in, Tune.SeaFlakesSS samples
        /// a pixel across (fewer where that would be more than Tune.SeaFlakesBudget samples). LayFlakes lays them into the smoke's
        /// picture. After an error, never again this game (logged once).
        /// </summary>
        void DrawSeaFlakes(Camera cam, Texture depth, int w, int h)
        {
            FreeFlakes();
            if (!SprayParts.FlakesOn || Kernels == null) return;
            float x0 = w, y0 = h, x1 = 0f, y1 = 0f, zn = 1e9f, zf = 0f, age = 0f, veils = 0f;
            bool any = false;
            flakeVeil = Vector4.zero; flakeUp = new Vector4(0f, 1f, 0f, 0f);
            foreach (var sp in Spouts)
            {
                if (sp == null || sp.Parts == null || !sp.Parts.Flakes) continue;
                float a0, b0, a1, b1, n0, f0;
                if (!sp.Parts.FlakeBox(cam, w, h, out a0, out b0, out a1, out b1, out n0, out f0)) continue;
                any = true; age = sp.Parts.Age;
                float high = sp.Parts.High;
                if (sp.Parts.Veil > 0.003f && high > veils)
                {
                    // (the largest's: spread by its height, as large as that is seen halfway through its box)
                    float tanH = Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad), rain = sp.Parts.Rain, px = h / 720f;
                    Vector2 u2 = sp.Parts.UpSeen(cam);
                    veils = high; flakeUp = new Vector4(u2.x, u2.y, tanH * w / Mathf.Max(h, 1), tanH);
                    float seen = high * h / (Mathf.Max(n0 + f0, 1f) * tanH);
                    flakeVeil = new Vector4(1f, Mathf.Clamp(Mathf.Lerp(Tune.SeaSoftWide, Tune.SeaRainWide, rain) * seen, 0.5f, 14f * px), Mathf.Clamp(Mathf.Lerp(Tune.SeaSoftLong, Tune.SeaRainLong, rain) * seen, 0.5f, 48f * px), 0f);
                }
                x0 = Mathf.Min(x0, a0); y0 = Mathf.Min(y0, b0); x1 = Mathf.Max(x1, a1); y1 = Mathf.Max(y1, b1); zn = Mathf.Min(zn, n0); zf = Mathf.Max(zf, f0);
            }
            if (!any) return;
            try
            {
                if (flakeLay == null) { flakeSmall = Kernels.Get("seaflake_mode0"); flakeLay = Kernels.Get("seaflake_mode1"); flakeSpread = Kernels.Get("seaflake_mode3"); }
                // (the part in steps of 128 pixels: a temporary picture of a new size is made afresh, and the box grows each frame)
                int qx0 = Mathf.Clamp(Mathf.FloorToInt(x0 / 128f) * 128, 0, w - 1), qy0 = Mathf.Clamp(Mathf.FloorToInt(y0 / 128f) * 128, 0, h - 1);
                int qx1 = Mathf.Clamp(Mathf.CeilToInt(x1 / 128f) * 128, qx0 + 1, w), qy1 = Mathf.Clamp(Mathf.CeilToInt(y1 / 128f) * 128, qy0 + 1, h);
                x0 = qx0; y0 = qy0;
                int rw = qx1 - qx0, rh = qy1 - qy0;
                int ss = Mathf.Clamp(Mathf.RoundToInt(Tune.SeaFlakesSS), 1, 4);
                while (ss > 1 && (float)rw * rh * ss * ss > Tune.SeaFlakesBudget) ss--;
                bool rev = SystemInfo.usesReversedZBuffer;
                flakeRect = new Vector4(x0, y0, rw, rh);
                flakePic = new Vector4(w, h, ss, rev ? 1f : 0f);
                flakeC = RenderTexture.GetTemporary(rw * ss, rh * ss, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                flakeZ = RenderTexture.GetTemporary(rw * ss, rh * ss, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear);
                flakeC.filterMode = FilterMode.Point; flakeZ.filterMode = FilterMode.Point;
                Graphics.SetRenderTarget(flakeZ); GL.Clear(false, true, Color.clear);
                Graphics.SetRenderTarget(flakeC); GL.Clear(true, true, Color.clear);
                var dpar = new Vector4(1f, cam.nearClipPlane, cam.farClipPlane, rev ? 1f : 0f);
                foreach (var sp in Spouts) if (sp != null && sp.Parts != null && sp.Parts.Flakes) sp.Parts.DrawFlakes(cam, flakeC, flakeZ, depth, dpar, flakeRect, flakePic, zn, zf);
                if (!flakesSaid)
                {
                    flakesSaid = true;
                    Debug.Log("[SmokeLab] a blast at sea's water drawn as its flakes (p254): " + Mathf.Clamp(Mathf.Round(Tune.SeaFlakesPer), 1f, 64f) + " a parcel, over "
                              + rw + " by " + rh + " of the smoke's " + w + " by " + h + " pixels, " + ss + " samples a pixel across, " + zn.ToString("F0") + " to "
                              + zf.ToString("F0") + " m deep" + (depth != null ? ", the host's depth " + depth.width + " by " + depth.height : ", no host depth")
                              + (rev ? ", reversed" : ""));
                }
                flakeHost = depth; flakeHostPar = dpar;
                if (flakeVeil.x > 0.5f)
                {
                    // (as coarse as the spread allows: the samples of its two passes lie at most two texels apart)
                    int d = 2; while (d < 32 && flakeVeil.z > 6f * d) d *= 2;
                    flakeCoarse = d;
                    int sw = (rw + d - 1) / d, sh = (rh + d - 1) / d;
                    Func<RenderTextureFormat, RenderTexture> small = f =>
                    {
                        var rt = RenderTexture.GetTemporary(sw, sh, 0, f, RenderTextureReadWrite.Linear);
                        rt.filterMode = FilterMode.Bilinear; rt.wrapMode = TextureWrapMode.Clamp;
                        return rt;
                    };
                    flakeV0 = small(RenderTextureFormat.ARGBHalf); flakeV1 = small(RenderTextureFormat.RGFloat);
                    RenderTexture t0 = small(RenderTextureFormat.ARGBHalf), t1 = small(RenderTextureFormat.RGFloat);
                    flakeSmall.Flat("uFlakeC", flakeC).Flat("uFlakeZ", flakeZ).V("uPic", new Vector4(w, h, ss * d, 0f)).I3("uRes", sw, sh, 0).RunFlat(flakeV0, flakeV1);
                    // (each less what the coarseness itself spreads: half a texel)
                    float up_ = Mathf.Sqrt(Mathf.Max(flakeVeil.z * flakeVeil.z / (d * d) - 0.25f, 0f)), side = Mathf.Sqrt(Mathf.Max(flakeVeil.y * flakeVeil.y / (d * d) - 0.25f, 0f));
                    flakeSpread.Flat("uVeilC", flakeV0).Flat("uVeilZ", flakeV1).V("uAlong", new Vector4(flakeUp.x, flakeUp.y, up_, 1f / sw)).F("uTall", 1f / sh).I3("uRes", sw, sh, 0).RunFlat(t0, t1);
                    flakeSpread.Flat("uVeilC", t0).Flat("uVeilZ", t1).V("uAlong", new Vector4(flakeUp.y, -flakeUp.x, side, 1f / sw)).F("uTall", 1f / sh).I3("uRes", sw, sh, 0).RunFlat(flakeV0, flakeV1);
                    RenderTexture.ReleaseTemporary(t0); RenderTexture.ReleaseTemporary(t1);
                }
                try { ProbeFlakes(age); } catch (Exception e) { Debug.LogWarning("[SmokeLab] the flakes' probe (p254): " + e.Message); }
            }
            catch (Exception e)
            {
                SprayParts.FlakesBroken = true;
                Debug.LogError("[SmokeLab] a blast at sea's water is no longer drawn as its flakes, after an error (p254): " + e);
                FreeFlakes();
            }
        }

        /// <summary>(p254) This frame's flakes into the smoke's picture <paramref name="acc"/> (seaflake.comp MODE 1) and into what is told of it (<paramref name="aux"/>: where along each line it lies): new pictures in their places,
        /// or as they were where none are drawn. <paramref name="told"/>: aux says that.</summary>
        void LayFlakes(ref RenderTexture acc, ref RenderTexture aux, int w, int h, bool told)
        {
            if (acc == null || flakeC == null || flakeLay == null) return;
            RenderTexture next = null, known = null;
            try
            {
                next = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                known = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                next.filterMode = acc.filterMode; known.filterMode = FilterMode.Point;
                told &= aux != null;
                flakeLay.Flat("uSmoke", acc).Flat("uAux", told ? (Texture)aux : Texture2D.whiteTexture).F("uAuxOn", told ? 1f : 0f).Flat("uFlakeC", flakeC).Flat("uFlakeZ", flakeZ).V("uRect", flakeRect).V("uPic", flakePic)
                        .V("uVeil", flakeV0 != null ? new Vector4(1f, 1f / (flakeCoarse * flakeV0.width), 1f / (flakeCoarse * flakeV0.height), 0f) : Vector4.zero).V("uVeilUp", flakeUp)
                        .Flat("uVeilC", flakeV0 != null ? (Texture)flakeV0 : Texture2D.blackTexture).Flat("uVeilZ", flakeV1 != null ? (Texture)flakeV1 : Texture2D.blackTexture)
                        .Flat("uDepth", flakeHost != null ? flakeHost : Texture2D.whiteTexture).V("uDepthPar", flakeHost != null ? flakeHostPar : Vector4.zero)
                        .V("uDepthSize", flakeHost != null ? new Vector4(flakeHost.width, flakeHost.height, 0f, 0f) : Vector4.one)
                        .I3("uRes", w, h, 0).RunFlat(next, known);
                var was = acc; acc = next; next = was;
                if (told) { was = aux; aux = known; known = was; }
            }
            catch (Exception e)
            {
                SprayParts.FlakesBroken = true;
                Debug.LogError("[SmokeLab] a blast at sea's flakes are no longer laid with the smoke, after an error (p254): " + e);
            }
            if (next != null) RenderTexture.ReleaseTemporary(next);
            if (known != null) RenderTexture.ReleaseTemporary(known);
        }

        void FreeFlakes()
        {
            if (flakeC != null) { RenderTexture.ReleaseTemporary(flakeC); flakeC = null; }
            if (flakeZ != null) { RenderTexture.ReleaseTemporary(flakeZ); flakeZ = null; }
            if (flakeV0 != null) { RenderTexture.ReleaseTemporary(flakeV0); flakeV0 = null; }
            if (flakeV1 != null) { RenderTexture.ReleaseTemporary(flakeV1); flakeV1 = null; }
            flakeHost = null;
        }

        /// <summary>(p254, for tests: Tune.SeaFlakesProbe) At a blast's FlakeProbeAt ages, its flakes' samples read back (slow) and
        /// logged: how many of the part are covered, and their light.</summary>
        void ProbeFlakes(float age)
        {
            if (Tune.SeaFlakesProbe < 0.5f || flakeC == null) return;
            if (age < flakeProbeAge) flakeProbeNext = 0;
            flakeProbeAge = age;
            if (age < FlakeProbeAt[flakeProbeNext]) return;
            while (age >= FlakeProbeAt[flakeProbeNext]) flakeProbeNext++;
            var tex = new Texture2D(flakeC.width, flakeC.height, TextureFormat.RGBAHalf, false, true);
            var old = RenderTexture.active;
            RenderTexture.active = flakeC;
            tex.ReadPixels(new Rect(0, 0, flakeC.width, flakeC.height), 0, 0, false);
            RenderTexture.active = old;
            var raw = tex.GetRawTextureData<ushort>();
            long n = raw.Length / 4, covered = 0;
            double lum = 0, most = 0;
            for (long i = 0; i < n; i++)
            {
                if (Mathf.HalfToFloat(raw[(int)(4 * i + 3)]) < 0.5f) continue;
                covered++;
                double l = 0.2126 * Mathf.HalfToFloat(raw[(int)(4 * i)]) + 0.7152 * Mathf.HalfToFloat(raw[(int)(4 * i + 1)]) + 0.0722 * Mathf.HalfToFloat(raw[(int)(4 * i + 2)]);
                lum += l; if (l > most) most = l;
            }
            UnityEngine.Object.Destroy(tex);
            Debug.Log("[SmokeLab] a blast at sea's flakes at " + age.ToString("F2") + " s: " + covered + " of " + n + " samples covered ("
                      + (n > 0 ? 100.0 * covered / n : 0).ToString("F1") + "%), their light " + (covered > 0 ? lum / covered : 0).ToString("F0") + " cd/m2 on the mean, "
                      + most.ToString("F0") + " at most (p254)");
        }

        RenderTexture lastSmoke, lastCost;
        Kernel underlay;                // (p226) lays the earth's clods with the smoke's picture
        bool dotsBroken;                // (p226) after an error drawing them: never again this flight

        /// <summary>
        /// (p226, Tune.EarthDots) An explosive's earth drawn as its clods (SprayParts.DrawDots) and laid with the smoke's
        /// picture <paramref name="acc"/> (underlay.comp: those nearer the camera than their crater over it, the rest under
        /// it): a new picture in its place (acc released), or acc as it was where no earth flies. Its pictures are the
        /// smoke's size, <paramref name="w"/> by <paramref name="h"/>; after an error, the smoke's alone (logged once).
        /// </summary>
        RenderTexture DrawEarthDots(Camera cam, RenderTexture acc, Texture depth, int w, int h)
        {
            if (acc == null || dotsBroken || Kernels == null) return acc;
            bool any = false;
            if (Tune.EarthDots >= 0.5f) foreach (var sp in Spouts) if (sp != null && sp.Parts != null && sp.Parts.Dots) { any = true; break; }
            bool foam = Tune.SeaFoamField > 0.5f && FoamField() != null;       // (p235: the sea's foam fields, under the smoke)
            if (!any && !foam) return acc;
            RenderTexture front = null, back = null, next = null, bins = null;
            try
            {
                if (underlay == null) underlay = Kernels.Get("underlay");
                front = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                back = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                front.filterMode = FilterMode.Point; back.filterMode = FilterMode.Point;
                Graphics.SetRenderTarget(front); GL.Clear(false, true, Color.clear);
                Graphics.SetRenderTarget(back); GL.Clear(false, true, Color.clear);
                var dpar = new Vector4(1f, cam.nearClipPlane, cam.farClipPlane, SystemInfo.usesReversedZBuffer ? 1f : 0f);
                // (p230b, Tune.DotsOcclude) the dots hiding those behind them: first each pixel's optical depth into four bins of
                // depth round the newest blast's crater (two in front of it, two behind, a bin as deep as its reach), then each
                // dot's light let through by those in front of it
                bool occ = any && Tune.DotsOcclude > 0.5f;
                var occV = Vector4.zero;
                if (occ)
                {
                    Spout s0 = null;
                    foreach (var sp in Spouts) if (sp != null && sp.Parts != null && sp.Parts.Dots) s0 = sp;
                    var ct = cam.transform;
                    float zs = Vector3.Dot((Vector3)(s0.World - (Vector3d)ct.position), ct.forward);
                    occV = new Vector4(1f, 0f, zs, Mathf.Max((s0.Land ? 2f : 1f) * s0.Reach, 2f));
                    bins = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                    bins.filterMode = FilterMode.Point;
                    Graphics.SetRenderTarget(bins); GL.Clear(false, true, Color.clear);
                    foreach (var sp in Spouts) if (sp != null && sp.Parts != null && sp.Parts.Dots) sp.Parts.DrawDots(cam, bins, back, depth, dpar, occV, null);
                    occV.y = 1f;
                }
                if (any) foreach (var sp in Spouts) if (sp != null && sp.Parts != null && sp.Parts.Dots) sp.Parts.DrawDots(cam, front, back, depth, dpar, occV, bins);
                if (foam) foreach (var fo in Foams) if (fo != null && !fo.Done && fo.Body == FlightGlobals.currentMainBody) fo.Draw(cam, front, back, depth, dpar, FoamLight(fo), bins, occ, S.OnePass && !any);
                next = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                next.filterMode = acc.filterMode;
                underlay.Flat("uSmoke", acc).Flat("uFront", front).Flat("uBack", back).I3("uRes", w, h, 0).V("uLay", new Vector4(occ ? 1f : 0f, 0f, 0f, 0f)).RunFlat(next);
                RenderTexture.ReleaseTemporary(front); RenderTexture.ReleaseTemporary(back);
                if (bins != null) { RenderTexture.ReleaseTemporary(bins); bins = null; }
                RenderTexture.ReleaseTemporary(acc);
                return next;
            }
            catch (Exception e)
            {
                dotsBroken = true;
                Debug.LogError("[SmokeLab] an explosive's earth is no longer drawn as its clods, after an error (p226): " + e);
                if (front != null) RenderTexture.ReleaseTemporary(front);
                if (back != null) RenderTexture.ReleaseTemporary(back);
                if (next != null) RenderTexture.ReleaseTemporary(next);
                if (bins != null) RenderTexture.ReleaseTemporary(bins);
                return acc;
            }
        }
        int lastCostW, lastCostH;                           // the size of the picture lastCost is a small copy of
        bool lastCostDeep;                                  // ((0.14.4) it holds where the smoke lies: view.comp, uDeepOut; Tune.CostMap)

        // (p175, for tests: Tune.ProbePasses) Two pictures and a shade kept for the flight, of the picture's size.
        RenderTexture probeAcc, probeAux, probeShade;

        void ProbePasses(Camera cam, List<Window> wins, Texture depth, int w, int h, bool alike)
        {
            // which depth texture the picture read: the game's camera hands it over as a shader global
            if (depth == null) prof.Append("depth none; ");
            else
            {
                var drt = depth as RenderTexture;
                prof.Append("depth #").Append(depth.GetInstanceID()).Append(' ').Append(depth.width).Append('x').Append(depth.height)
                    .Append(drt != null ? " " + drt.format : " " + depth.GetType().Name).Append(' ').Append(depth.name).Append("; ");
            }
            if (!alike || viewPass == null || wins.Count == 0) { prof.Append("probes left out (a far pass or trails); "); return; }
            if (probeAcc == null || probeAcc.width != w || probeAcc.height != h)
            {
                FreeProbes();
                probeAcc = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                probeAcc.filterMode = FilterMode.Bilinear; probeAcc.Create();
                probeAux = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                probeAux.filterMode = FilterMode.Point; probeAux.Create();
                probeShade = new RenderTexture(w, h, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear);
                probeShade.filterMode = FilterMode.Point; probeShade.Create();
            }
            viewPass.Draw(probeAcc, probeAux, cam, wins, depth, AirFlames && !HostFlames, null, glows, null, AirFlames && Tune.SmokyCores > 0.5f,
                          null, 0, null, false, null, -1, true);
            Mark("probe: the picture again into kept textures", probeAcc);
            viewPass.Shade(probeShade, cam, wins, depth, wins[0]);
            Mark("probe: the sun's shade over the scene", probeShade);
        }

        void FreeProbes()
        {
            if (probeAcc != null) { probeAcc.Release(); Destroy(probeAcc); probeAcc = null; }
            if (probeAux != null) { probeAux.Release(); Destroy(probeAux); probeAux = null; }
            if (probeShade != null) { probeShade.Release(); Destroy(probeShade); probeShade = null; }
        }
        float guardScale = 1f;                              // what the frame-rate guard has the smoke's picture at, of its set size
        float nextTiming;                                   // when the picture pass is next timed
        float lastTiming, timedFrame, guardEvery = 2f;      // (p165) when it was last timed, the frames' length then, and the seconds to the next
        float frameMs;                                      // how long frames are, smoothed (the guard's)
        readonly System.Diagnostics.Stopwatch guardClock = new System.Diagnostics.Stopwatch();
        /// <summary>What the smoke's picture pass last took on the graphics card, ms (0 = not timed yet).</summary>
        public float PictureMs;
        /// <summary>The parts of the last frame timed part by part (ProfileOnce), as logged.</summary>
        public string LastProfile = "";
        /// <summary>The share of its set size the frame-rate guard draws the smoke's picture at now.</summary>
        public float GuardScale { get { return guardScale; } }
        /// <summary>How many times faster this graphics card is than the slowest the level in use is meant for, to the nearest
        /// whole (1 where that is not known): Settings.SlowestMs over the test step's time, a made-up slower card
        /// (Tune.SlowCard) counted as that much slower.</summary>
        int CardRoom()
        {
            if (!(S.SlowestMs > 0f) || !(CardMs > 0f)) return 1;
            return Mathf.Clamp(Mathf.RoundToInt(S.SlowestMs / (CardMs * Mathf.Max(1f, Tune.SlowCard))), 1, 16);
        }
        /// <summary>The most outer and trail windows stepped in a frame just now (Settings.StepsAFrame, times the card's room to spare).</summary>
        public int StepsNow { get; private set; }
        /// <summary>(p244) The windows stepped in the last tick, and those of them that would have been due and were not, the camera
        /// seeing nothing of their nests (Tune.UnseenPace): for the test's lag record.</summary>
        public int StepsLast { get { return tickSteps; } }
        /// <summary>(p244f) The windows due this tick that were lit on every fourth of their turns as unseen (h140's lag record).</summary>
        public int LitLessNow { get; private set; }
        /// <summary>(h140) The windows lit this tick.</summary>
        public int LitNow { get; private set; }
        public int PacedNow { get; private set; }
        static Texture2D lastCostCopy;

        /// <summary>
        /// The cost map of the last picture drawn: how many turns of the march loop each pixel took, how many samples it
        /// looked at and how many of those held smoke and were shaded in full (view.comp). Saved as a picture (samples
        /// shaded in full: black none, through blue, green and yellow to white at 120 and over) and summed up in a line. The frame's
        /// time is in the picture pass whenever it is anywhere, and the pass's time is in these.
        /// </summary>
        public string CostNote(string pngPath)
        {
            if (lastCost == null) return "no cost map yet";
            // ((0.14.4) the near pass's second picture holds where its smoke lies, not what its pixels cost, but with Tune.CostMap 1)
            if (lastCostDeep) return "march cost a pixel: not counted (Tune.CostMap 1 counts it); picture " + lastCostW + " x " + lastCostH;
            int w = lastCost.width, h = lastCost.height;
            if (lastCostCopy == null) lastCostCopy = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true);
            var old = RenderTexture.active;
            RenderTexture.active = lastCost;
            lastCostCopy.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = old;
            var px = lastCostCopy.GetRawTextureData<float>();
            int n = px.Length / 4;
            double it = 0, sh = 0, fi = 0; float most = 0f; int over100 = 0, over400 = 0, full30 = 0;
            var img = new Texture2D(w, h, TextureFormat.RGB24, false);
            var cols = new Color32[n];
            for (int i = 0; i < n; i++)
            {
                float a = px[4 * i + 1], b = px[4 * i + 2], c = px[4 * i + 3];
                it += a; sh += b; fi += c; most = Mathf.Max(most, c);
                if (b > 100f) over100++; if (b > 400f) over400++; if (c > 30f) full30++;
                float x = Mathf.Clamp01(c / 120f);
                // black, blue, green, yellow, white
                Color col = x < 0.25f ? Color.Lerp(Color.black, Color.blue, x / 0.25f) : x < 0.5f ? Color.Lerp(Color.blue, Color.green, (x - 0.25f) / 0.25f)
                          : x < 0.75f ? Color.Lerp(Color.green, Color.yellow, (x - 0.5f) / 0.25f) : Color.Lerp(Color.yellow, Color.white, (x - 0.75f) / 0.25f);
                cols[i] = col;
            }
            img.SetPixels32(cols); img.Apply(false);
            try { if (pngPath != null) File.WriteAllBytes(pngPath, img.EncodeToPNG()); } catch (Exception) { }
            Destroy(img);
            string split = "";
            if (Tune.SplitTest > 0.5f && lastCostW > 0)
            {
                // Squares drawn without what is being tried, and the squares between with it (view.comp, uSplit): what each
                // kind costs. Which way up the copy is read is not known here: both are tried, and the one that sets the
                // two kinds further apart is the right one (the wrong one mixes them).
                string best = ""; double apart = -1.0;
                for (int flip = 0; flip < 2; flip++)
                {
                    double[] si = new double[2], ss = new double[2], sf = new double[2]; int[] k = new int[2];
                    for (int j = 0; j < h; j++)
                        for (int i = 0; i < w; i++)
                        {
                            float x = (i + 0.5f) * lastCostW / w, y = ((flip == 0 ? j : h - 1 - j) + 0.5f) * lastCostH / h;
                            float fx = x / Tune.SplitTest, fy = y / Tune.SplitTest;
                            float ex = Mathf.Min(fx - Mathf.Floor(fx), Mathf.Ceil(fx) - fx) * Tune.SplitTest, ey = Mathf.Min(fy - Mathf.Floor(fy), Mathf.Ceil(fy) - fy) * Tune.SplitTest;
                            if (ex < 3f || ey < 3f) continue;               // (not on a square's edge)
                            int kind = ((int)Mathf.Floor(fx) + (int)Mathf.Floor(fy)) % 2 == 0 ? 0 : 1;      // 0: without
                            int q = 4 * (j * w + i);
                            si[kind] += px[q + 1]; ss[kind] += px[q + 2]; sf[kind] += px[q + 3]; k[kind]++;
                        }
                    if (k[0] == 0 || k[1] == 0) continue;
                    double d = Math.Abs(ss[0] / k[0] - ss[1] / k[1]) + Math.Abs(si[0] / k[0] - si[1] / k[1]);
                    if (d > apart)
                    {
                        apart = d;
                        best = "; squares without: " + (si[0] / k[0]).ToString("F0") + " turns, " + (ss[0] / k[0]).ToString("F1") + " looked at, " + (sf[0] / k[0]).ToString("F1") + " in full; squares with: "
                               + (si[1] / k[1]).ToString("F0") + " turns, " + (ss[1] / k[1]).ToString("F1") + " looked at, " + (sf[1] / k[1]).ToString("F1") + " in full";
                    }
                }
                split = best;
            }
            return "march cost a pixel: " + (it / n).ToString("F0") + " turns of the loop, " + (sh / n).ToString("F1") + " samples looked at, " + (fi / n).ToString("F1")
                   + " shaded in full; " + (100.0 * over100 / n).ToString("F1") + "% of pixels look at over 100 samples, " + (100.0 * full30 / n).ToString("F1") + "% shade over 30 in full, the most "
                   + most.ToString("F0") + "; picture " + lastCostW + " x " + lastCostH + split;
        }
        static Texture2D lastSmokeCopy;

        /// <summary>What the smoke's own picture held on the last frame drawn: how much of the screen it covers and how thickly.</summary>
        string PictureNote()
        {
            if (lastSmoke == null) return "no smoke picture drawn yet";
            if (lastSmokeCopy == null) lastSmokeCopy = new Texture2D(lastSmoke.width, lastSmoke.height, TextureFormat.RGBAFloat, false, true);
            var old = RenderTexture.active;
            RenderTexture.active = lastSmoke;
            lastSmokeCopy.ReadPixels(new Rect(0, 0, lastSmoke.width, lastSmoke.height), 0, 0, false);
            RenderTexture.active = old;
            var px = lastSmokeCopy.GetRawTextureData<float>();
            int n = px.Length / 4, thin = 0, thick = 0;
            float least = 1f, brightest = 0f;
            for (int i = 0; i < px.Length; i += 4)
            {
                float lum = 0.2126f * px[i] + 0.7152f * px[i + 1] + 0.0722f * px[i + 2], through = px[i + 3];
                if (through < 0.9f) thin++;
                if (through < 0.3f) thick++;
                if (through < least) least = through;
                if (lum > brightest) brightest = lum;
            }
            return "smoke picture: " + (100f * thin / n).ToString("F1") + "% of the screen lets under 90% through, " + (100f * thick / n).ToString("F1")
                   + "% under 30%, least " + least.ToString("F3") + ", brightest " + brightest.ToString("F0") + " cd/m2";
        }

        /// <summary>
        /// For a test's log: the standing window and its first outer window, level by level over the heights round the
        /// standing window's top face: smoke per metre of height, and the air going up and coming down through each
        /// level (the measure proto/test_chase.py prints, to find why a trail is cut at that face in the game).
        /// </summary>
        public string ColumnNote()
        {
            if (Site == null) return "no standing window";
            var sb = new StringBuilder();
            Window o;
            outer.TryGetValue(Site, out o);
            foreach (var w in new[] { Site, o })
            {
                if (w == null || !Windows.Contains(w)) continue;
                float[] smoke, up, down;
                w.Sim.Column(out smoke, out up, out down);
                sb.Append(w == Site ? "standing window" : "; its outer window").Append(" (cells of ").Append(w.Sim.H.ToString("0.#")).Append(" m, floor at ").Append(w.Sim.Origin.y.ToString("F0"))
                  .Append(" m), row: smoke kg/m, air up and down in thousand m3/s:");
                int n = smoke.Length, step = w == Site ? 2 : 1;
                for (int j = 0; j < n; j += step)
                    sb.Append(' ').Append(j).Append(": ").Append(smoke[j].ToString("F2")).Append(' ').Append((up[j] * 1e-3f).ToString("F0")).Append(' ').Append((down[j] * 1e-3f).ToString("F0")).Append(',');
            }
            return sb.ToString();
        }

        /// <summary>For a test: every window written out cell by cell (FluidSim.Dump), to files that begin with
        /// <paramref name="prefix"/>. Returns what was written.</summary>
        public string DumpFields(string prefix, float time)
        {
            var sb = new StringBuilder();
            int n = 0;
            // ((p202, Tune.PreTake) and again after the next steps, before the hand-overs: tag + "_pre")
            if (Tune.PreTake > 0.5f && !prefix.EndsWith("_pre")) { preTakeAt = prefix + "_pre"; preTakeTime = time; }
            foreach (var w in Windows)
            {
                int kind = w == Site ? 0 : w == Chase ? 1 : IsOuter(w) ? 2 : 3;
                string name = prefix + "_w" + n + (kind == 0 ? "_standing" : kind == 1 ? "_follower" : kind == 2 ? "_outer" : "_other") + ".fld";
                try { w.Sim.Dump(name, kind, w.Level, time); sb.Append(System.IO.Path.GetFileName(name)).Append(' '); }
                catch (Exception e) { sb.Append("(window ").Append(n).Append(" not written: ").Append(e.Message).Append(") "); }
                // (Tune.LightDump: and its light, at the end of its next solve: "light written" in the log)
                if (Tune.LightDump > 0.5f && w.Light != null) w.Light.DumpTo = System.IO.Path.ChangeExtension(name, null) + "_light.lfd";
                n++;
            }
            // (p173: a blast at sea's parcels of drops, each where it is and how it goes: ksp/build/parts_plot.py)
            int k = 0;
            foreach (var s in Spouts)
            {
                if (s == null || s.Parts == null || s.Parts.Done) continue;
                string name = prefix + "_parts" + k + ".fpts";
                try { s.Parts.Dump(name); sb.Append(System.IO.Path.GetFileName(name)).Append(' '); }
                catch (Exception e) { sb.Append("(parcels ").Append(k).Append(" not written: ").Append(e.Message).Append(") "); }
                k++;
            }
            return sb.ToString();
        }

        public string Describe(bool measure = true)
        {
            var sb = new StringBuilder();
            sb.Append("windows ").Append(Windows.Count).Append(", jets ").Append(Jets.Count).Append(", blasts ").Append(Blasts.Count)
              .Append(", stock smoke effects hidden ").Append(Sources.HideStockSmoke ? Sources.StockHidden : 0)
              .Append(", made sources have given ").Append(FluidSim.GivenGas.ToString("F0")).Append(" kg of gas with ")
              .Append(FluidSim.GivenWhite.ToString("F1")).Append(" kg of white smoke so far")
              .Append(", passes drawn last frame ").Append(PassesLastFrame);
            foreach (var w in Windows)
            {
                sb.Append("; ").Append(w == Chase ? "follower" : w == Site ? "standing" : IsOuter(w) ? "outer" : "other").Append(" window (").Append(w.Sim.H).Append(" m cells) at ").Append(w.Sim.Origin.ToString("F0"))
                  .Append(w.Sim.Ground ? " on the ground" : " in the air").Append(w.Asleep ? ", asleep" : "")
                  .Append(w.Presence < 1f ? ", coming in " + w.Presence.ToString("F2") : "")       // (p95's fade-in, p208b)
                  .Append(", ").Append(w.GroundNote()).Append(", sources ").Append(w.Fed)
                  .Append(", a step ").Append(w.Sim.StepPasses).Append(" passes, lit ").Append(w.LightPasses).Append(" passes");
                if (FluidSim.Budget)
                    sb.Append(", white smoke by the books: holds ").Append(w.Sim.BNow.ToString("F1")).Append(" kg (").Append(w.Sim.BSolid.ToString("F1")).Append(" of it in solid cells), sources and burning ").Append(w.Sim.BReact.ToString("F1"))
                      .Append(", carrying ").Append(w.Sim.BCarried.ToString("F1")).Append(" where owed ").Append(w.Sim.BOwed.ToString("F1"))
                      .Append(", between steps ").Append(w.Sim.BBetween.ToString("F1")).Append(", told ").Append(w.Sim.BGiven.ToString("F1")).Append(" kg")
                      // (p89: and outside its finer windows' boxes, its own cells: ksp/budget.py sets the carrying there against
                      // what the finer window let out)
                      .Append(w.Sim.BHasFine ? ", outside the finer windows: holds " + w.Sim.BNowU.ToString("F1") + ", sources and burning " + w.Sim.BReactU.ToString("F1")
                              + ", carrying " + w.Sim.BCarriedU.ToString("F1") + ", between steps " + w.Sim.BBetweenU.ToString("F1") + " kg" : "")
                      // (2026-12-08: what the carrying left in the ground's cells and what react.comp's copies changed there;
                      // what the hold made and its blocks' take-back: ksp/budget.py)
                      .Append(", the ground's cells: the carrying left ").Append(w.Sim.BIntoSolid.ToString("F1")).Append(", the copies ").Append(w.Sim.BSolidCopies.ToString("F1"))
                      .Append(" kg, the hold made ").Append(w.Sim.BHoldMade.ToString("F1")).Append(", its blocks' take-back ").Append(w.Sim.BHoldTake.ToString("F1")).Append(" kg")
                      // (2026-12-08: the sources' white under the land, told and never made: budget_src.comp)
                      .Append(", the sources' white under the land ").Append(w.Sim.BToldLand.ToString("F1")).Append(" kg")
                      // (2026-12-08: of the ground's cells', the part beside open air at its own height: budget_land.comp)
                      .Append(", beside open air the carrying left ").Append(w.Sim.BIntoSide.ToString("F1")).Append(", the copies ").Append(w.Sim.BCopiesSide.ToString("F1")).Append(" kg");
                foreach (var e in w.Sim.Emitters)
                    sb.Append(" [").Append(e.Length > 0f ? "jet" : e.Length < 0f ? "wall jet" : "burst").Append(" at ").Append(e.Pos.ToString("F1")).Append(" thick ").Append((-e.Length).ToString("F1")).Append(" r ").Append(e.Radius.ToString("F1")).Append(" m, ").Append(e.Speed.ToString("F0"))
                      .Append(" m/s, +").Append(e.T.ToString("F0")).Append(" K, white ").Append(e.White.ToString("F1")).Append(", soot ").Append(e.Soot.ToString("F2"))
                      .Append(", vapour ").Append(e.Vapor.ToString("F0")).Append(", water ").Append(e.Water.ToString("F0")).Append(" g/kg]");
                if (measure)
                {
                    try
                    {
                        float max, hazy, dense;
                        w.Light.Stats(out max, out hazy, out dense);
                        sb.Append(", holds smoke: extinction up to ").Append(max.ToString("F2")).Append("/m, ").Append((hazy / 1000f).ToString("F0"))
                          .Append(" thousand m3 over 0.05/m, ").Append((dense / 1000f).ToString("F0")).Append(" thousand over 0.5/m");
                    }
                    catch (Exception e) { sb.Append(", (smoke could not be read back: ").Append(e.Message).Append(")"); }
                    if (w.Level == 0) { try { sb.Append(", ").Append(w.Sim.Note()); } catch (Exception e) { sb.Append(", (fields not read: ").Append(e.Message).Append(")"); } }
                }
            }
            if (measure) { try { sb.Append("; ").Append(PictureNote()); } catch (Exception e) { sb.Append("; (picture not read: ").Append(e.Message).Append(")"); } }
            sb.Append("; CPU ms: step ").Append(StepMs.ToString("F2")).Append(", sources ").Append(SourcesMs.ToString("F2")).Append(" (jet sums ").Append(JetMs.ToString("F2"))
              .Append("), light ").Append(LightMs.ToString("F2")).Append(", draw ").Append(DrawMs.ToString("F2"));
            sb.Append("; jet sums since last said ").Append(FluidSim.JetSums).Append(" (").Append(FluidSim.JetFastSums).Append(" from the integral), ")
              .Append(FluidSim.JetPoints).Append(" lattice points looked at");
            if (FluidSim.JetChecked > 0) sb.Append(", ").Append(FluidSim.JetChecked).Append(" checked against the full sum, worst ").Append((100.0 * FluidSim.JetWorst).ToString("+0.000;-0.000")).Append("%");
            FluidSim.JetSums = 0; FluidSim.JetFastSums = 0; FluidSim.JetPoints = 0; FluidSim.JetChecked = 0; FluidSim.JetWorst = 0.0;
            sb.Append("; outer and trail windows stepped a frame: up to ").Append(StepsNow);
            sb.Append("; the camera put back before the smoke's picture in ").Append(SmokeCamera.OffFrames).Append(" frames since last said, by up to ").Append(SmokeCamera.OffMost.ToString("F2")).Append(" m")
              .Append(Tune.DrawnCamera > 0.5f ? " (the picture made from where the scene was drawn)" : " (and the picture made from there: Tune.DrawnCamera 0)");
            SmokeCamera.OffFrames = 0; SmokeCamera.OffMost = 0f;
            // (p143) the missile trails: how many, their nodes, and the last picture's segments, lit nodes and tile entries
            sb.Append("; missile trails ").Append(Tubes.Count).Append(" (").Append(Tubes.NodeCount).Append(" nodes, ").Append(Tubes.Fed).Append(" motors' frames fed")
              .Append(", ").Append(Tubes.PuffCount).Append(" hits' puffs now, ").Append(Tubes.Puffed).Append(" laid as tubes (").Append(Tubes.Merged).Append(" more into young ones) and ").Append(HitsLaid).Append(" into windows; nest shares made ").Append(SharesMade).Append(", left out ").Append(SharesPruned).Append(", seam bands kept ").Append(BandsMade).Append(", steps holding a finer window's copy ").Append(FluidSim.TakenSteps).Append(" (boxes left out ").Append(FluidSim.TakenDropped).Append(")").Append(", steps holding a seam's copy ").Append(FluidSim.SeamSteps).Append(" (seams left out ").Append(FluidSim.SeamsDropped).Append(")").Append(", takes waited for a step ").Append(TakesWaited).Append(", hand-over passes ").Append(FluidSim.SmokeTakes).Append(" of smoke and ").Append(FluidSim.WindTakes).Append(" of wind by frame ").Append(Frames).Append(", boxed takes ").Append(FluidSim.BoxTakesMade).Append(FluidSim.BoxWhole > 0 ? " over " + (100.0 * FluidSim.BoxCells / FluidSim.BoxWhole).ToString("0.0") + "% of their windows" : "").Append("; fires' pushes laid ").Append(FirePushes).Append(", still fires' columns ").Append(Tubes.ColumnCount).Append(Tubes.ColumnCount > 0 ? " (the last fed " + Tubes.ColumnQ.ToString("0") + " kW, its foot " + Tubes.ColumnFoot.ToString("0.0") + " m up, the fire " + Tubes.ColumnR.ToString("0.00") + " m round)" : "")
              .Append(", leaks' mists ").Append(Tubes.LeakCount).Append(" (").Append(Tubes.LeaksFed).Append(" frames fed")
              .Append(Tubes.LeaksFed > 0 ? ", the last " + Tubes.LeakKgsLast.ToString("F2") + " kg/s of mist evaporating in " + Tubes.LeakEvapLast.ToString("F1") + " s" : "").Append(")")   // (p153)
              .Append(Tubes.Failed ? ", STOPPED after an error" : "").Append("; last picture: ").Append(Tubes.Segments).Append(" segments, ").Append(Tubes.Lit)
              .Append(" nodes lit, ").Append(Tubes.Entries).Append(" tile entries (").Append(Tubes.EntriesCoarse).Append(" of them coarse tiles')")
              .Append(" and ").Append(Tubes.EntriesShadow).Append(" of shadows' tiles")
              .Append("; processor ms: prepared ").Append(Tubes.PrepMs.ToString("F2")).Append(" (binned ").Append(Tubes.BinMs.ToString("F2"))
              .Append(", handed over ").Append(Tubes.UpMs.ToString("F2")).Append("), kernels run ").Append(Tubes.RunMs.ToString("F2"))
              .Append("; guns' frames laid ").Append(GunsLaid).Append(" (as puffs ").Append(GunPuffs).Append(", streams ").Append(GunStreams).Append(", into windows ").Append(GunWindows).Append(")")
              .Append("; light table ").Append(SmokeLab.Tubes.TableNote)
              .Append("; ").Append(SmokeLab.Tubes.LumpNote).Append(")");
            sb.Append("; the craft's own trail: ").Append(Climb.Report()).Append(Climb.Failed ? ", STOPPED after an error" : Riding ? ", riding" : "");
            sb.Append("; blasts with no air round them ").Append(Airless.Told());
            return sb.ToString();
        }
    }

    /// <summary>Sits on the flight camera: asks for the scene's depth, and hands the finished picture to the smoke.</summary>
    public sealed partial class SmokeFlight
    {
        // (0.14.4) Blackrack's volumetric clouds' pictures for the air's smoke (hisdim.comp): his clouds' light with how much
        // shows through them, and how far off they lie (his own names), as SmokeCamera takes them in this frame
        internal static Texture HisCloud, HisDist;
        internal static int HisFrame = -1;
        /// <summary>His clouds, and Natural Weather's (below), as laid on this frame's picture; Pic null where none were.</summary>
        static LaidClouds HisLaid
        {
            get
            {
                bool on = HisFrame == Time.frameCount && HisCloud != null && HisDist != null;
                return new LaidClouds { Pic = on ? HisCloud : null, Dist = on ? HisDist : null, Unit = 100f, Flip = VolumetricExplosions.Layers.HisFlip };
            }
        }
        static LaidClouds WeatherLaid
        {
            get
            {
                bool on = WeatherFrame == Time.frameCount && WeatherCloud != null && WeatherDist != null;
                return new LaidClouds { Pic = on ? WeatherCloud : null, Dist = on ? WeatherDist : null, Unit = 1000f };
            }
        }
        /// <summary>The tangents of half the camera's view across and up.</summary>
        static Vector2 TanHalf(Camera cam) { return new Vector2(1f / cam.projectionMatrix.m00, 1f / cam.projectionMatrix.m11); }
        static Texture2D fakeHisCloud, fakeHisDist;
        static float fakeHisAt = -1f;
        internal static void TakeHis(Camera cam, RenderTexture cloud, RenderTexture dist)
        {
            HisCloud = HisDist = null;
            TakeWeather(cam);
            if (Tune.FakeHis > 0f) { FakeHis(); return; }
            if (cloud == null || dist == null) return;              // (his clouds not installed, the setting off, or no smoke to hide)
            // (white where his clouds were not laid on this frame, his renderer's own sign: Scatterer's default, and his OnPostRender's)
            HisCloud = cloud; HisDist = dist; HisFrame = Time.frameCount;
        }
        /// <summary>Whether this frame's picture may hold smoke: his clouds' pictures are copied only then.</summary>
        internal bool AnySmoke { get { return !broken && HostOn && S != null && S.Enabled && S.Draw && (Windows.Count > 0 || S.OnePass && (Tubes.Any && !Tubes.Failed || Climb.Any) || Airless.Any); } }

        // (0.14.4) Natural Weather's clouds, the same way: laid on among the see-through things, their pictures handed to every
        // shader and taken back after them, before the air's smoke is laid on. Its Clouds.Laid (after its 0.8.0) says what it
        // laid on this camera in this frame; bound once by reflection (neither mod needs the other for this), and called as a
        // delegate, which makes no garbage.
        delegate bool LaidFn(Camera cam, out Texture pic, out Texture dist);
        static LaidFn weatherLaid;
        static float hisProbeNext;
        static bool weatherLooked;
        internal static Texture WeatherCloud, WeatherDist;
        internal static int WeatherFrame = -1;
#if DEV
        /// <summary>(Development build: "off" or "on": Natural Weather's clouds not read, or read; "probe" and "no probe": Tune.HisProbe 2 and 0; says whether they are and whether this frame's were there.)</summary>
        public static string WeatherTry(string how)
        {
            if (how == "off") Tune.WeatherOff = 1f; else if (how == "on") Tune.WeatherOff = 0f; else if (how == "probe") Tune.HisProbe = 2f; else if (how == "no probe") Tune.HisProbe = 0f;
            return "Natural Weather's clouds " + (!weatherLooked ? "not looked for yet" : weatherLaid == null ? "not read" : "read") + (Tune.WeatherOff > 0.5f ? ", switched off" : "")
                + ", last laid " + (WeatherFrame < 0 ? "never" : (Time.frameCount - WeatherFrame) + " frames ago") + (WeatherCloud != null ? ", " + WeatherCloud.width + " by " + WeatherCloud.height : "");
        }
#endif
        static void TakeWeather(Camera cam)
        {
            WeatherCloud = WeatherDist = null;
            if (Tune.WeatherOff > 0.5f) return;
            if (!weatherLooked)
            {
                weatherLooked = true;
                try
                {
#if DEV
                    // (a development build has all the mods in one assembly; the Natural Weather that is installed is an older one)
                    var here = typeof(SmokeFlight).Assembly.GetType("NaturalWeather.Clouds", false);
                    var laid = here != null ? here.GetMethod("Laid", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static) : null;
                    if (laid != null) weatherLaid = (LaidFn)Delegate.CreateDelegate(typeof(LaidFn), laid, false);
#endif
                    foreach (var a in AssemblyLoader.loadedAssemblies)
                    {
                        if (a.name != "NaturalWeather" || weatherLaid != null) continue;
                        var t = a.assembly.GetType("NaturalWeather.Clouds", false);
                        var m = t != null ? t.GetMethod("Laid", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static) : null;
                        if (m != null) weatherLaid = (LaidFn)Delegate.CreateDelegate(typeof(LaidFn), m, false);
                    }
                }
                catch (Exception e) { weatherLaid = null; Debug.Log("[SmokeLab] Natural Weather's clouds not read: " + e.Message); }
                Debug.Log("[SmokeLab] Natural Weather's clouds " + (weatherLaid != null ? "read: the air's smoke behind them is hidden by them"
                                                                                       : "not read (not installed, or from before it said what it laid on)"));
            }
            if (weatherLaid == null) return;
            Texture c, d;
            try { if (!weatherLaid(cam, out c, out d)) return; }
            catch (Exception e) { weatherLaid = null; Debug.Log("[SmokeLab] Natural Weather's clouds not read: " + e.Message); return; }
            var cr = c as RenderTexture; var dr = d as RenderTexture;
            if (cr == null || dr == null || !cr.IsCreated() || !dr.IsCreated()) return;
            WeatherCloud = cr; WeatherDist = dr; WeatherFrame = Time.frameCount;
        }

        // (tests, Tune.FakeHis: a cloud of his drawn nowhere, its pictures made up: over the screen's upper part, above
        // FakeHisEdge of its height, so much of what is behind shows through as FakeHisThrough, FakeHis metres off)
        static void FakeHis()
        {
            if (fakeHisCloud == null || fakeHisAt != Tune.FakeHis + 1000f * Tune.FakeHisEdge + 1e6f * Tune.FakeHisThrough)
            {
                const int H = 256;
                if (fakeHisCloud == null)
                {
                    fakeHisCloud = new Texture2D(4, H, TextureFormat.RGBAFloat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                    fakeHisDist = new Texture2D(4, H, TextureFormat.RFloat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                }
                var c = new Color[4 * H]; var d = new Color[4 * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < 4; x++)
                    {
                        bool cloud = (y + 0.5f) / H > Tune.FakeHisEdge;
                        c[y * 4 + x] = new Color(0f, 0f, 0f, cloud ? Tune.FakeHisThrough : 1f);
                        d[y * 4 + x] = new Color(cloud ? Tune.FakeHis / 100f : -1f, 0f, 0f, 0f);
                    }
                fakeHisCloud.SetPixels(c); fakeHisCloud.Apply(false);
                fakeHisDist.SetPixels(d); fakeHisDist.Apply(false);
                fakeHisAt = Tune.FakeHis + 1000f * Tune.FakeHisEdge + 1e6f * Tune.FakeHisThrough;
            }
            HisCloud = fakeHisCloud; HisDist = fakeHisDist; HisFrame = Time.frameCount;
        }
    }

    public sealed class SmokeCamera : MonoBehaviour
    {
        Camera cam;

        void OnEnable()
        {
            cam = GetComponent<Camera>();
            if (cam != null) cam.depthTextureMode |= DepthTextureMode.Depth;
        }

        Vector3 drawnAt;
        Quaternion drawnTurn;
        int drawnFrame = -1;
        /// <summary>For the test log: how far the camera stood, when the smoke's picture was made, from where the scene had been drawn from (the most since last asked, m), and in how many frames it was anywhere else.</summary>
        public static float OffMost;
        public static int OffFrames;

        // (after every Camera.onPreCull: where this frame's scene is drawn from)
        void OnPreRender()
        {
            if (cam == null) return;
            drawnAt = cam.transform.position; drawnTurn = cam.transform.rotation; drawnFrame = Time.frameCount;
            VolumetricExplosions.Riders.Note();
            SetTake();
        }

        // (0.14.4) Blackrack's volumetric clouds' pictures, copied while they are set. His renderer hands them to every shader as
        // it lays his clouds on (a command buffer, AfterForwardOpaque) and sets his cloud picture back to white in its
        // OnPostRender, which Unity calls before OnRenderImage, where the air's smoke is laid on: there it would find white, no
        // cloud anywhere (the old engine's sheet reads them as it is drawn, among the see-through things). So a command buffer
        // of ours, after the see-through things, copies the two (histake.comp), in frames that may have smoke to hide; without
        // his clouds, or with the setting off, there is none.
        const UnityEngine.Rendering.CameraEvent TakeAt = UnityEngine.Rendering.CameraEvent.AfterForwardAlpha;
        UnityEngine.Rendering.CommandBuffer take;
        RenderTexture takenCloud, takenDist;
        bool taking;
        void SetTake()
        {
            var f = SmokeFlight.Instance;
            bool want = f != null && f.AnySmoke && VolumetricExplosions.Layers.HisClouds && SmokeFlight.Kernels != null && SmokeFlight.Kernels.Has("histake");
            if (want && (take == null || takenCloud == null || takenCloud.width != cam.pixelWidth || takenCloud.height != cam.pixelHeight))
            {
                LetTaken();
                int w = cam.pixelWidth, h = cam.pixelHeight;
                takenCloud = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "SmokeLab his clouds", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                takenDist = new RenderTexture(w, h, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear) { name = "SmokeLab his clouds' distance", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                takenCloud.Create(); takenDist.Create();
                var k = SmokeFlight.Kernels.Get("histake").I3("uRes", w, h, 0);
                take = new UnityEngine.Rendering.CommandBuffer { name = "SmokeLab his clouds' pictures" };
                take.SetRenderTarget(new UnityEngine.Rendering.RenderTargetIdentifier[] { takenCloud, takenDist }, takenCloud);
                take.DrawProcedural(Matrix4x4.identity, k.Mat, 0, MeshTopology.Triangles, 3, 1);
            }
            if (want == taking) return;
            if (want) cam.AddCommandBuffer(TakeAt, take); else cam.RemoveCommandBuffer(TakeAt, take);
            taking = want;
        }
        void LetTaken()
        {
            if (taking && cam != null) cam.RemoveCommandBuffer(TakeAt, take);
            taking = false;
            if (take != null) { take.Release(); take = null; }
            if (takenCloud != null) { takenCloud.Release(); Destroy(takenCloud); takenCloud = null; }
            if (takenDist != null) { takenDist.Release(); Destroy(takenDist); takenDist = null; }
        }
        void OnDisable() { LetTaken(); }

        // (after the scene and before OnPostRender: what this frame's picture has of his clouds and of Natural Weather's, TakeWeather)
        void OnRenderObject()
        {
            if (cam != null && Camera.current == cam) SmokeFlight.TakeHis(cam, taking ? takenCloud : null, taking ? takenDist : null);
        }

#if DEV
        SmokeDots dotsWhole; readonly Dictionary<Window, float> picTimes = new Dictionary<Window, float>();
        /// <summary>(Development build, Tune.DotsBoth) Each frame's smoke drawn twice, by dots and whole (Tune.PicDots): the middle half of the one on the left of the screen, of the other on its right.
        /// (session 614) DotsBoth 2: whole both times, computed over 3-D textures and drawn from the atlases (Tune.PicCard).</summary>
        /// (DotsBoth 3: with the lines the smoke asks for, and with the screen's: Tune.PicCells.)
        bool DrawBoth(SmokeFlight f, RenderTexture src, RenderTexture to)
        {
            float was = Tune.PicDots, wasCard = Tune.PicCard, wasCells = Tune.PicCells; bool lines = Tune.DotsBoth > 2.5f, cards = !lines && Tune.DotsBoth > 1.5f;
            var dotsWas = f.Dots;
            RenderTexture a = RenderTexture.GetTemporary(src.width, src.height, 0, src.format), b = RenderTexture.GetTemporary(src.width, src.height, 0, src.format), both = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
            bool drew = false;
            try
            {
                Tune.PicDots = cards ? 0f : 1f; if (cards) Tune.PicCard = 1f;
                picTimes.Clear(); foreach (var x in f.Windows) picTimes[x] = x.PicTime;
                if (f.Draw(cam, src, a)) drew = true; else Graphics.Blit(src, a);
                Tune.PicDots = lines ? 1f : 0f; if (cards) Tune.PicCard = 0f;
                if (lines) { Tune.PicCells = 0f; f.Dots = dotsWhole ?? (dotsWhole = new SmokeDots()); float at; foreach (var x in f.Windows) if (picTimes.TryGetValue(x, out at)) x.PicTime = at; }
                if (f.Draw(cam, src, b)) drew = true; else Graphics.Blit(src, b);
                int w = src.width / 2, h = src.height;
                Graphics.CopyTexture(a, 0, 0, w / 2, 0, w, h, both, 0, 0, 0, 0); Graphics.CopyTexture(b, 0, 0, w / 2, 0, w, h, both, 0, 0, w, 0);
                if (drew) Graphics.Blit(both, to);
            }
            finally { Tune.PicDots = was; Tune.PicCard = wasCard; Tune.PicCells = wasCells; f.Dots = dotsWas; RenderTexture.ReleaseTemporary(a); RenderTexture.ReleaseTemporary(b); RenderTexture.ReleaseTemporary(both); }
            return drew;
        }
#endif
        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            var f = SmokeFlight.Instance;
            if (f == null || cam == null) { Graphics.Blit(src, dst); return; }
            // The smoke's picture is made from where the scene was drawn from, which is not always where the camera
            // stands by now. The Smooth Running mod carries the camera's pivot on with the craft it follows, by the
            // craft's speed times the time since the last physics step, just before the cameras draw, and puts it back
            // when the main camera has drawn: before this is called. The scene and its depth were then the carried
            // camera's and the smoke the other's, up to 0.03 s of the craft's speed apart and differently every frame:
            // the ground jumped up and down against the smoke, and the smoke was cut at the ground in the wrong place
            // (the owner, watching a pad fire and a launch on 2026-12-02; and every test film until 2026-11-25, where
            // "the scenery crept under the camera while the smoke stayed put").
            Transform t = cam.transform;
            Vector3 at = t.position; Quaternion turn = t.rotation;
            bool moved = drawnFrame == Time.frameCount && (at != drawnAt || turn != drawnTurn);
            if (moved) { OffFrames++; OffMost = Mathf.Max(OffMost, (at - drawnAt).magnitude); }
            moved &= Tune.DrawnCamera > 0.5f;
            if (moved) t.SetPositionAndRotation(drawnAt, drawnTurn);
            bool drew = false;
            // (session 612) the blasts with no air round them over it all
            RenderTexture mid = f.Airless.Any ? RenderTexture.GetTemporary(src.width, src.height, 0, src.format) : null;
            try
            {
#if DEV
                if (Tune.DotsBoth > 0.5f) drew = DrawBoth(f, src, mid != null ? mid : dst); else
#endif
                drew = f.Draw(cam, src, mid != null ? mid : dst);
                if (mid != null)
                {
                    if (f.DrawAirless(cam, drew ? mid : src, dst)) drew = true;
                    else if (drew) Graphics.Blit(mid, dst);
                }
            }
            finally
            {
                if (moved) t.SetPositionAndRotation(at, turn);
                if (mid != null) RenderTexture.ReleaseTemporary(mid);
            }
            if (!drew) Graphics.Blit(src, dst);
        }
    }
}
