using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// One window of simulated air in the game's world: a solver and its lighting, in a frame fixed to the ground
    /// (x east, y up, z north at the point it was placed over), which the game's moving origin does not disturb.
    /// It turns engines and blasts into the solver's sources and knows the ground under it. Windows made on one
    /// another's grid (the same frame; cells equal or twice the size) hand smoke to each other cell for cell.
    /// </summary>
    public sealed class Window
    {
        public readonly FluidSim Sim;
        public readonly SmokeLight Light;
        public readonly CelestialBody Body;
        public bool OnPad, Deluge = true;
        public bool Grown;                                  // (session 632) made round a nest whose smoke came near its edge (Flight.GrowNests)
        public bool Paved;                                  // (p142b) stands on something built (the runway, a building): a jet landing here raises no dust (Tune.Paved)
        public bool AtSea;                                  // (p169e) over half its ground the sea's surface (ScanGround): its light from below the sea's (Tune.SeaGround)
        public float FoamShare, FoamWhite;                  // (p169e, since session 301) the share of its floor a blast's foam whitens, and how white (Flight.SeaFoamGround)
        public bool Feeds = true;                           // false: an outer window, fed only by the finer windows inside it
        /// <summary>(p142) The ids of the jets the windows laid in the engine's last frame (Jet.Id; cleared as each frame begins,
        /// SmokeFlight.Tick): a BD Armory missile's owner gives the old particle engine its flame alone while its id is here.</summary>
        public static readonly HashSet<int> Laid = new HashSet<int>();
        static void LaidJet(in Jet j)
        {
            if (j.Id == 0) return;
            Laid.Add(j.Id);
            foreach (var kv in Sources.Merged) if (kv.Value == j.Id) Laid.Add(kv.Key);
        }
        public float Retire = -1f;                          // seconds until it is dropped (below 0: not being retired)
        public bool Cut;                                    // the picture pass marches it only in the box its smoke was last found in (standing windows with no source)
        public float RetireSpan = 6f;                       // the seconds it fades over as it goes (0: it does not fade, something else already shows its smoke)
        public float Humidity = 0.65f;
        public float Quiet;                                 // seconds since anything last fed it
        public float Age;                                   // seconds since it was made
        float landFrom, landLast = -10f;                     // ((0.14.4)) when a jet began to land here on open ground, and when one last did (Tune.OpenRun)
        float ventSaid = -1f;                               // (p164) when its trench ends were last said in the log (test harness)
        public bool Settling;                               // a new follower's window, its light not settled: never drawn in another's place by depth (Flight.Draw, view.comp uDeepOk)
        public bool Parted;                                 // p83: copied from an outer window the follower shared with the standing window (Flight.PartOuters)
        public float LumpCell;                              // the cell its picture's lumps are sized by, m (0 = its own smoke cell): view.comp uLc
        public bool Fire;                                   // one of the finer windows a fire gets (Flight.Refine): the mixing by missing eddies is made up here (Tune.MixWhere)
        public bool ForBlast;                               // (p113) made for a blast, or an outer window of one (Flight.AssignWindows, SmallAt): Tune.MixElseBlast
        public bool FireOuter;                              // (p146b) an outer window of a BD Armory fire's window (Flight.FireAt): mixed as a blast's are (Tune.ArmoryFireMix)
        public bool PadMix;                                 // (p164c) the standing window or one of its outer windows, with Tune.PadMix: mixed as a blast's are
        public NukeBurst NukeOf;                            // (p154) one of a nuclear explosion's windows (Flight.AssignNuke): its air's state goes with height (UpdateFrame)
        public float FadeIn;                                // seconds over which the picture goes over to it from the coarser window around it (0 = at once)
        /// <summary>
        /// (session 613, Flight.GoOver) Being retired by going over to the coarser window around it, which holds its smoke and no longer takes it from
        /// here: the picture passes to that one from this one's faces inwards over RetireSpan, the way it comes to a new one, and until then this one
        /// is stepped and lit as ever. (One only retired is neither: it stands still as it was, and is gone from one frame to the next.)
        /// </summary>
        public bool Going;
        /// <summary>(session 613) No coarser window stands round one that goes: its smoke thins where it stands.</summary>
        public bool Thins;
        /// <summary>
        /// (session 615, Flight.ComesFirst) How fine its cells count as where windows of different nests meet (Flight.ByFineness: which of them is drawn, and
        /// which takes the other's smoke), m; 0 = as they are. A large blast's window counts as finer than the outer windows of another nest that its fireball
        /// comes to: those are drawn from what they were handed, have no sources of their own, and never hear of it.
        /// </summary>
        public float Before;
        public float Counts { get { return Before > 0f ? Before : Sim.H; } }
        /// <summary>How far the picture has gone over to this window, 0 to 1.</summary>
        public float Presence
        {
            get
            {
                float come = FadeIn > 0f ? Mathf.Clamp01(Age / FadeIn) : 1f;
                return Going && !Thins && Retire >= 0f && RetireSpan > 0f ? Mathf.Min(come, Mathf.Clamp01(Retire / RetireSpan)) : come;
            }
        }
        public int Fed;                                     // sources this frame
        public bool Due = true;                             // stepped and lit this frame (outer windows take turns)
        public int Level;                                   // 0 for a window with sources; an outer window is one more than what it holds
        public int Phase;                                   // which of its 2^Level frames is its turn
        public int Turns = turnSeed++;                      // its turns so far (the windows start apart, so their lighting falls on different frames)
        public bool Lit;                                    // lit again this frame
        public bool LitOnce;                                // it has been lit at least once
        public bool SolvedOnce;                             // its scattered light has been solved at least once
        public int LightPasses;                             // the passes its last lighting drew, prepared and solved (Kernel.Runs; p92)
        public bool SteppedNow;                             // stepped this frame, and by how many cells its box moved (for the test films' frame notes)
        public Vector3Int MovedNow;
        public bool Asleep;                                 // holds no smoke and nothing feeds it: not stepped, lit or drawn until something does
        public bool SeaRain;                                // (p169e) a blast at sea's spray in it falls back as rain this frame (Flight's spouts; react.comp uDropFall)
        static int turnSeed;
        // (a number of its own, for the probe's lines: the probe kept each window's last reading under its size and kind,
        // and two outer windows of one size, the standing window's and the follower's, were one window to it, p87)
        public readonly int Serial = serials++;
        static int serials;
        public float Owed;                                  // seconds of game time not yet stepped
        /// <summary>(p249) The flown vessel's free jets' hand-over distance from their nozzles this frame, by their flows, as
        /// this window works it out (SetSources: by its cells and its air); 0 with none. The follower's is what it follows by.</summary>
        public float HandOver;
        float jetSaidAt = -10f;                             // (Tune.JetSay)
        public float Turn;                                  // how much it is its turn to be stepped, where not every window can be (SmokeFlight: StepsAFrame)
        public float Near;                                  // how near the camera it counts as being, metres (SmokeFlight.Draw: which pass draws it)
        public bool SeenNow = true;                         // (p214) the camera sees some of its nest's boxes (Unseen): ranked before those it does not
        public bool SeenView = true;                        // (p244f) the camera sees some of its nest in the widened view (Flight.Draw): if not, lit on every fourth of its turns
        public bool SeenWide = true;                        // (p244) the same in a view widened by Tune.UnseenWiden: if not, it is stepped at its longest step's pace
        public bool PaceDue;                                // (p244) unseen, and its owed time would pass its longest step by the next frame: stepped now, out of the turns
        public int Pass;                                    // which pass of the picture drew it last: 1 the near one, 2 the far one, 0 neither
        public bool LeftAlone;                              // (p210, the tests' log) in the near pass, its box left alone by the far pass then
        public int HeldBy;                                  // (p211) and by which of that pass's windows, a bit a window by its place there (View.FaceHeld)
        public int Filled = -10;                            // (session 616, Tune.FillOnce) the frame it was filled from the other windows in as it was made (Flight.TakeOthers)
        public int AwakeFrames;                             // (NestShare) frames on end it has been awake: 1 in the frame it is made or wakes
        /// <summary>
        /// The longest step it takes at once, seconds. A fifteenth of a second for cells of 2 m and twice that for
        /// each doubling, as it has been from the start at the high level (wind of 100 m/s crosses three cells in it);
        /// coarser cells take the same three cells' worth, so a window that waits its turn, or a slow frame, does not
        /// leave its smoke behind the clock. Never less than it was: a small window's cells are finer than 2 m.
        /// </summary>
        public float LongestStep { get { return Mathf.Max((1 << Level) / 15f, Sim.H / 30f) * (FarOff ? 1.5f : 1f); } }
        /// <summary>(session 613, Tune.FarPace) How long its smoke, going at a launch cloud's speed, takes to go so small a part of a pixel in the
        /// picture, at the box's nearest point, that nobody sees it (seconds); and that being longer than a step need be: it is stepped at that pace
        /// then, or its longest step's if that is shorter (Flight's windows' state).</summary>
        /// <summary>(Dots.cs) Its air's clock, as it was drawn (Sim.Time + Since), at the last picture it was in; under nought: in none yet.</summary>
        public float PicTime = -1f;
        /// <summary>(session 613, Dots.cs) How long its last step was, s.</summary>
        public float Took;
        /// <summary>(session 613, Dots.cs) How much later than its state its smoke is drawn: the time since its last step, s.</summary>
        public float Since { get { return Mathf.Clamp(Owed, 0f, Retire >= 0f || Asleep ? 0.1f : 0.25f); } }
        public float Pace;
        public bool FarOff;
        /// <summary>Far off, by some kilometres, and nothing of its nest in the camera's view or near it: neither stepped nor drawn (Flight.Look).</summary>
        public bool OutOfSight { get { return FarOff && !SeenView && Pace > 0.12f; } }
        /// <summary>How far a place in the game's world is from this window's box, m (0 inside it).</summary>
        public float Away(Vector3 world)
        {
            Vector3 c = ToWin(world), s = Size;
            return new Vector3(Mathf.Max(0f, Mathf.Max(-c.x, c.x - s.x)), Mathf.Max(0f, Mathf.Max(-c.y, c.y - s.y)), Mathf.Max(0f, Mathf.Max(-c.z, c.z - s.z))).magnitude;
        }

        readonly double lat, lon, alt;                      // the frame's origin: a point on the ground
        Vector3d originW, ex, ey, ez;                       // this frame's place and axes in the game's world
        bool lit;
        /// <summary>(Tune.TrailLightCopy) Its first lighting a frame's sweeps twice over from nothing, not FirstSweeps times as
        /// many: a merged trail window, which the two finer windows it was made of hide for its first second.</summary>
        public bool GentleFirst;
        /// <summary>(Tune.TrailLightCopy) Its scattered light warm-started from a window of the same size at the same place
        /// (SmokeLight.WarmFrom): it is then lit as if it had been lit before.</summary>
        public bool LightFrom(Window other)
        {
            if (other == null || !other.lit || !Light.WarmFrom(other.Light)) return false;
            lit = true;
            return true;
        }
        float[] ground;                                     // height of the ground under each column of velocity cells, frame metres (null: not scanned)
        byte[] solid;
        readonly List<Emitter> emitters = new List<Emitter>();
        /// <summary>(p148) The fires' pushes this window's steps take (Flight.PushFires), laid after SetSources.</summary>
        public readonly Emitter[] Pushes = { new Emitter(), new Emitter(), new Emitter(), new Emitter() };
        readonly List<Plume> plumes = new List<Plume>();

        static readonly Vector3 SunE0 = new Vector3(124800f, 128500f, 141900f);      // sunlight above the air, lux per channel
        static readonly Vector3 AirExt = new Vector3(0.11f, 0.16f, 0.27f);           // the air's optical depth at the zenith, sea level
        static readonly Vector3 SkyZen0 = new Vector3(1680f, 3020f, 6700f), SkyHor0 = new Vector3(7140f, 8090f, 9520f);

        /// <summary>The steady wind new windows start with, m/s along the frame's axes (x, z across the ground).</summary>
        public static Vector3 Wind;

        // ---- (session 614) the way the wind has gone, a place every half second for some eight minutes
        // What hangs in the air is where the wind of all its seconds has carried it. A trail's smoke stood at the wind of now times its age: the weather's wind is said
        // once a second, and at each word the end of a trail some minutes old went aside by its age times what had changed.
        const int BlownN = 1024;
        static readonly Vector3[] blown = new Vector3[BlownN];
        static long blownAt; static double blownUt = -1.0; static Vector3 blownNow;
        static int Place(long k) { int i = (int)(k % BlownN); return i < 0 ? i + BlownN : i; }     // (a new game's clock begins at nought)
        /// <summary>Once a frame, the wind said (Flight.SetWind).</summary>
        public static void Blow(double ut)
        {
            double dt = ut - blownUt;
            if (blownUt < 0.0 || dt < -0.01 || dt > 120.0)
            {
                // (a flight begins, or the clock has leapt: as if it had blown so all along)
                blownNow = Vector3.zero; blownUt = ut; blownAt = (long)Math.Floor(2.0 * ut);
                for (int i = 0; i < BlownN; i++) blown[Place(blownAt - i)] = Wind * (float)(0.5 * (blownAt - i) - ut);
                return;
            }
            if (dt <= 0.0) return;
            Vector3 was = blownNow; blownNow += Wind * (float)dt;
            for (long to = (long)Math.Floor(2.0 * ut); blownAt < to; ) { blownAt++; blown[Place(blownAt)] = Vector3.Lerp(was, blownNow, (float)((0.5 * blownAt - blownUt) / dt)); }
            blownUt = ut;
        }
        /// <summary>How far the wind has carried what has hung in it for so many seconds, m (the windows' axes, as Wind).</summary>
        public static Vector3 Carried(float age)
        {
            if (blownUt < 0.0 || age <= 0f) return Wind * Mathf.Max(age, 0f);
            double at = 2.0 * (blownUt - age); long k = (long)Math.Floor(at), first = blownAt - (BlownN - 2);
            if (k < first) return blownNow - blown[Place(first)] + Wind * (float)(0.5 * (first - at));
            Vector3 a = blown[Place(k)];
            if (k >= blownAt) { float f = (float)((at - blownAt) / Math.Max(2.0 * blownUt - blownAt, 1e-6)); return blownNow - Vector3.Lerp(blown[Place(blownAt)], blownNow, f); }
            Vector3 b = blown[Place(k + 1)]; float g = (float)(at - k);
            return new Vector3(blownNow.x - a.x - (b.x - a.x) * g, blownNow.y - a.y - (b.y - a.y) * g, blownNow.z - a.z - (b.z - a.z) * g);
        }

        public Vector3 Size { get { return new Vector3(Sim.Nx, Sim.Ny, Sim.Nz) * Sim.H; } }
        /// <summary>Height above sea level of the window's middle, metres.</summary>
        public double Altitude { get { return alt + Sim.Origin.y + 0.5 * Sim.Ny * Sim.H; } }

        public Window(Kernels k, CelestialBody body, Vector3d groundPoint, int nx, int ny, int nz, float h)
            : this(k, body, body.GetLatitude(groundPoint, false), body.GetLongitude(groundPoint, false), body.GetAltitude(groundPoint),
                   new Vector3(-0.5f * nx * h, 0f, -0.5f * nz * h), nx, ny, nz, h) { }

        /// <summary>A window on another window's grid (the same frame), its low corner at <paramref name="origin"/>, its
        /// cells <paramref name="scale"/> times the size (1, 2, or a half for a finer window inside it).</summary>
        public Window(Kernels k, Window grid, Vector3 origin, float scale = 1f)
            : this(k, grid.Body, grid.lat, grid.lon, grid.alt, origin, grid.Sim.Nx, grid.Sim.Ny, grid.Sim.Nz, grid.Sim.H * scale)
        {
            OnPad = grid.OnPad; Paved = grid.Paved; Deluge = grid.Deluge; Humidity = grid.Humidity;
            Sim.FloorY = grid.Sim.FloorY; Sim.Ground = origin.y <= Sim.FloorY;
        }

        /// <summary>The same, with its own number of cells each way (p81: a standing window's first outer window made
        /// wider than tall, Tune.SiteWide).</summary>
        public Window(Kernels k, Window grid, Vector3 origin, float scale, int nx, int ny, int nz)
            : this(k, grid.Body, grid.lat, grid.lon, grid.alt, origin, nx, ny, nz, grid.Sim.H * scale)
        {
            OnPad = grid.OnPad; Paved = grid.Paved; Deluge = grid.Deluge; Humidity = grid.Humidity;
            Sim.FloorY = grid.Sim.FloorY; Sim.Ground = origin.y <= Sim.FloorY;
        }

        Window(Kernels k, CelestialBody body, double lat, double lon, double alt, Vector3 origin, int nx, int ny, int nz, float h)
        {
            Body = body;
            this.lat = lat; this.lon = lon; this.alt = alt;
            CardLost.Doing("a window of " + nx + " x " + ny + " x " + nz + " cells of " + h.ToString("0.#") + " m");
            Sim = new FluidSim(k, nx, ny, nz, h, 2);
            Sim.Origin = origin; Sim.Ground = origin.y <= 0f;
            // one chemistry for flames and blasts alike (the prototype's explosion set)
            Sim.IgnT = 650f; Sim.BurnRate = 60f; Sim.SootYield = 80f; Sim.Cool = 55f; Sim.CoolMin = 0.06f; Sim.SootOx = 0.6f; Sim.Evap = 0f;
            Sim.SgsGain = 1.2f;
            if (Wind.sqrMagnitude > 0f) Sim.SetWind(Wind);
            Light = new SmokeLight(k, Sim);
            for (int i = 0; i < 8; i++) { emitters.Add(new Emitter()); plumes.Add(new Plume()); }
            UpdateFrame();
        }

        /// <summary>A frame's origin and axes in the game's world now.</summary>
        static void Axes(CelestialBody body, double lat, double lon, double alt, out Vector3d o, out Vector3d x, out Vector3d y, out Vector3d z)
        {
            o = body.GetWorldSurfacePosition(lat, lon, alt);
            y = (o - body.position).normalized;
            Vector3d axis = body.bodyTransform.up;
            x = Vector3d.Cross(axis, y);
            if (x.sqrMagnitude < 1e-6) { Vector3d other = body.bodyTransform.right; x = Vector3d.Cross(other, y); }
            x = x.normalized;
            z = Vector3d.Cross(x, y).normalized;
        }

        /// <summary>
        /// (2026-12-29) Where another window's frame begins in this one's, by their places on the body alone (this one may be gone, its
        /// place in the world no longer kept up). False where their axes stand more than a hundredth apart, as beside a pole.
        /// </summary>
        public bool FrameOf(Window o, out Vector3 at)
        {
            Vector3d a, x, y, z, b, u, v, t;
            Axes(Body, lat, lon, alt, out a, out x, out y, out z);
            Axes(Body, o.lat, o.lon, o.alt, out b, out u, out v, out t);
            Vector3d d = b - a;
            at = new Vector3((float)Vector3d.Dot(d, x), (float)Vector3d.Dot(d, y), (float)Vector3d.Dot(d, z));
            return Vector3d.Dot(x, u) > 0.99995 && Vector3d.Dot(y, v) > 0.99995;
        }

        /// <summary>(2026-12-29) s for which the mist a blast at sea's drops shed in it still falls out of its air (SprayParts.Lay sets it, Tune.SeaMistFall).</summary>
        public float MistLeft;

        /// <summary>Where the frame is in the game's world now (the world's origin moves with the vessel being flown).</summary>
        public void UpdateFrame()
        {
            Axes(Body, lat, lon, alt, out originW, out ex, out ey, out ez);

            double h = Altitude;
            double pk = Body.GetPressure(h), T = Math.Max(Body.GetTemperature(h), 60.0);
            Sim.Pres = (float)Math.Max(pk * 1000.0, 50.0);
            Sim.TAmb = (float)T;
            Sim.RhoAmb = (float)Math.Max(Body.GetDensity(pk, T), 1e-4);
            Sim.Grav = (float)FlightGlobals.getGeeForceAtPosition(originW, Body).magnitude;
            double tc = T - 273.15, es = 610.94 * Math.Exp(17.625 * tc / (tc + 243.04));
            double qs = 622.0 * es / Math.Max(Sim.Pres - 0.378 * es, 1.0);                       // saturation, g of vapour per kg of air
            Sim.Humid = Humidity;
            Sim.QvAmb = (float)(Humidity * Math.Exp(-Math.Max(Sim.Origin.y + 0.5 * Sim.Ny * Sim.H, 0.0) / HumidFall) * Math.Min(qs, 60.0));
            Light.GroundY = Sim.FloorY - Sim.Origin.y;
            // (p154) A nuclear cloud's window, kilometres high: the air's state with height in it (react.comp), from the game's
            // air 250 m over and under its middle. Its stability held between buoyancy frequencies of 0.006 and 0.025 a second, as
            // the old engine's rise is (Site.Nuclear: Earth's troposphere is about 0.0113, its stratosphere 0.02).
            // (p172i, Tune.OneAir: every window's, its stability only with OneAir 2)
            bool nukeAir = NukeOf != null && Tune.NukeStrat > 0f;
            if (nukeAir || Tune.OneAir > 0.5f)
            {
                double up = h + 250.0, dn = Math.Max(h - 250.0, 0.0), span = Math.Max(up - dn, 1.0);
                double Tu = Body.GetTemperature(up), Td = Body.GetTemperature(dn);
                double pu = Math.Max(Body.GetPressure(up), 1e-9), pd = Math.Max(Body.GetPressure(dn), 1e-9);
                double gam = Body.atmosphereAdiabaticIndex > 1.01 ? Body.atmosphereAdiabaticIndex : 1.4;
                double molar = Body.atmosphereMolarMass > 1e-4 ? Body.atmosphereMolarMass : 0.0289644;
                double cp = gam / (gam - 1.0) * 8.31446 / molar;
                Sim.Lapse = (float)((Td - Tu) / span);
                float n2lo = 0.006f * 0.006f, n2hi = 0.025f * 0.025f, toStrat = Sim.TAmb / Mathf.Max(Sim.Grav, 0.05f);
                float stable = nukeAir ? Tune.NukeStrat : Tune.OneAir > 1.5f ? 1f : 0f;
                Sim.Strat = stable * Mathf.Clamp(-Sim.Lapse + (float)(Sim.Grav / cp), n2lo * toStrat, n2hi * toStrat);
                Sim.InvHs = (float)(Math.Log(pd / pu) / span);
                Sim.QvDecay = (float)(1.0 / HumidFall);
                Sim.ZRef = 0.5f * Sim.Ny * Sim.H;
            }
            else { Sim.Strat = 0f; Sim.Lapse = 0f; Sim.InvHs = 0f; Sim.QvDecay = 0f; Sim.ZRef = 0f; }
        }

        /// <summary>The height over the ground over which the air's water vapour falls by e (UpdateFrame; react.comp's uQvDecay), m.</summary>
        public const double HumidFall = 2500.0;

        public Vector3 ToFrame(Vector3d world)
        {
            Vector3d d = world - originW;
            return new Vector3((float)Vector3d.Dot(d, ex), (float)Vector3d.Dot(d, ey), (float)Vector3d.Dot(d, ez));
        }
        public Vector3 ToWin(Vector3d world) { return ToFrame(world) - Sim.Origin; }
        /// <summary>A way in the game's world (a camera's axis) in this window's frame.</summary>
        public Vector3 WayInFrame(Vector3d way) { return new Vector3((float)Vector3d.Dot(way, ex), (float)Vector3d.Dot(way, ey), (float)Vector3d.Dot(way, ez)); }
        /// <summary>
        /// (p214, Tune.UnseenLast) Whether the camera sees nothing of this window's box: all eight of its corners beyond one
        /// face of the view's pyramid (left, right, top, bottom, or behind the camera). Says "seen" of a box that lies past a
        /// corner of the pyramid without entering it, which only keeps such a box where it was in the ranking.
        /// </summary>
        public bool Unseen(Camera cam, float widen = 1f)
        {
            Vector3 c = ToWin(cam.transform.position), f = WayInFrame(cam.transform.forward), r = WayInFrame(cam.transform.right),
                    u = WayInFrame(cam.transform.up), s = Size;
            // ((p244) widen: the pyramid's sides opened out, the tangents of its half angles so many times as large)
            float ty = Mathf.Tan(0.5f * Mathf.Deg2Rad * cam.fieldOfView) * widen, tx = ty * cam.aspect;
            int left = 0, right = 0, top = 0, bottom = 0, behind = 0;
            for (int i = 0; i < 8; i++)
            {
                var d = new Vector3((i & 1) != 0 ? s.x : 0f, (i & 2) != 0 ? s.y : 0f, (i & 4) != 0 ? s.z : 0f) - c;
                float z = Vector3.Dot(d, f), x = Vector3.Dot(d, r), y = Vector3.Dot(d, u);
                if (x > z * tx) right++;
                if (-x > z * tx) left++;
                if (y > z * ty) top++;
                if (-y > z * ty) bottom++;
                if (z < 0f) behind++;
            }
            return left == 8 || right == 8 || top == 8 || bottom == 8 || behind == 8;
        }
        /// <summary>
        /// A point given in metres from the window's low corner, in the game's world as it is now (ToWin turned round):
        /// the frame's origin is found again from the ground, not taken as UpdateFrame last left it, since the world's
        /// origin may have moved since (Lights.cs asks before the windows' frames are brought up to date).
        /// </summary>
        public Vector3d WinToWorld(Vector3 p)
        {
            Vector3 f = p + Sim.Origin;
            return Body.GetWorldSurfacePosition(lat, lon, alt) + ex * f.x + ey * f.y + ez * f.z;
        }
        /// <summary>The window's low corner in the game's world.</summary>
        public Vector3d CornerWorld { get { Vector3 o = Sim.Origin; return originW + ex * o.x + ey * o.y + ez * o.z; } }
        internal Vector3d InWorld(Vector3 f) { return FrameToWorld(f); }
        Vector3d FrameToWorld(Vector3 f) { return originW + ex * f.x + ey * f.y + ez * f.z; }
        public Vector3 DirToWin(Vector3 v)
        {
            Vector3d d = v;
            return new Vector3((float)Vector3d.Dot(d, ex), (float)Vector3d.Dot(d, ey), (float)Vector3d.Dot(d, ez));
        }
        /// <summary>A direction given in the window's axes, in the game's world (DirToWin turned round).</summary>
        public Vector3 DirFromWin(Vector3 v) { return (Vector3)(ex * v.x + ey * v.y + ez * v.z); }
        /// <summary>(NestShare) Whether a blast is a window of another frame's that this one is drawn in front of where they meet:
        /// its burst and its pool fire are laid in this one too (SetSources).</summary>
        // ((p202) and of a window drawn in front of this one that keeps a band of this one's: there this one's is drawn)
        bool Lent(Blast b) { return b.Owner != null && b.Owner != this && (DrawnOver.Contains(b.Owner) || (b.Owner.DrawnOver.Contains(this) && SeamPair(b.Owner, this))); }
        /// <summary>(p203, Tune.LentReach) Whether a blast counts in this window's own burning (SetSources: its soot yield, its
        /// fireball's stirring): its own, or lent (Lent) and reaching into it: its fireball at its largest, its burst's first
        /// gas or its pool fire, round where its own window lays it, within this window's box.</summary>
        bool Burns(Blast b)
        {
            if (b.Owner == this) return true;
            if (!Lent(b)) return false;
            if (Tune.LentReach < 0.5f) return true;
            Window o = b.Owner;
            Vector3 c = ToWin(o.FrameToWorld(o.ToWin(b.World) + o.Sim.Origin));
            float reach = Mathf.Max(Mathf.Max(b.Radius, 0.5f * b.FireballDiameter), Tune.PoolFire * b.PoolRadius);
            return Inside(c, reach);
        }

        /// <summary>(p202, Tune.SeamBand) Whether window <paramref name="front"/>, drawn in front of window <paramref name="back"/>
        /// of another frame, keeps a band of that one's inside its faces (TakeBand): the one behind's cells at most SeamCoarse
        /// times the front one's, both awake and drawn, neither a nuclear cloud's.</summary>
        public static bool SeamPair(Window front, Window back)
        {
            return Tune.SeamBand > 0f && Tune.NestShare > 0.5f && front != null && back != null && front != back && !front.Asleep && !back.Asleep
                   && front.Pass > 0 && back.Pass > 0 && !front.SameFrame(back) && back.Sim.H <= Tune.SeamCoarse * front.Sim.H + 1e-3f
                   && front.NukeOf == null && back.NukeOf == null;
        }
        /// <summary>
        /// p126 (Tune.BlastCarry): where a blast's source is while it bursts, <paramref name="c"/> being where the wreck blew
        /// up in this window, and the speed it holds its gas at: as a puff given the wreck's momentum goes on
        /// (Blast.PuffWent). On the ground nothing goes down into it. Kept within the window, its radius inside the sides.
        /// </summary>
        /// <summary>
        /// (p221, Tune.BlastHold) The radius of the ball of air that goes along with blast <paramref name="b"/>'s source at its
        /// puff's speed <paramref name="uc"/> while it bursts: as much as holds the wreck's momentum (its propellant's mass at the
        /// wreck's speed; the ball's made gas, the air in the rest of it, and half its volume of the air round it that a moving ball
        /// pushes along), at least 1.1 times the ball of all the gas made so far, and at least the source's own <paramref name="R"/>.
        /// Widened by 1.12 for the ball's soft edge (emit.glsl: full to 0.75 of its radius, nothing at it), which holds 0.71 of it.
        /// </summary>
        float HoldRadius(Blast b, float uc, float R)
        {
            Vector3 v = DirToWin((Vector3)b.Drift);
            if (Sim.Ground && v.y < 0f) v.y = 0f;
            float V = v.magnitude, rhoA = Mathf.Max(Sim.RhoAmb, 1e-3f), rhoG = rhoA * Sim.TAmb / (Sim.TAmb + Tune.BlastT);
            float made = b.GasVolume * Mathf.Clamp01(b.Age / Mathf.Max(b.BurstTime, 1e-3f));
            // ((rhoG made + rhoA (W - made) + rhoA W / 2) uc = M V)
            float W = (b.Mass * V / Mathf.Max(uc, 1f) + (rhoA - rhoG) * made) / (1.5f * rhoA);
            W = Mathf.Max(W, 1.1f * made);
            return Mathf.Max(1.12f * Mathf.Pow(0.75f * W / Mathf.PI, 1f / 3f), R);
        }

        Vector3 Carried(Blast b, Vector3 c, float R, out Vector3 carry)
        {
            carry = Vector3.zero;
            Vector3 v = DirToWin((Vector3)b.Drift);
            if (Sim.Ground && v.y < 0f) v.y = 0f;
            float V = v.magnitude, u;
            if (V < 1f) return c;
            float went = b.PuffWent(V, Sim.RhoAmb, b.Age, out u);
            carry = v * (u / V);
            Vector3 p = c + v * (went / V), s = Size;
            float m = Mathf.Min(R, 0.25f * Mathf.Min(s.x, Mathf.Min(s.y, s.z)));
            return new Vector3(Mathf.Clamp(p.x, m, s.x - m), Sim.Ground ? Mathf.Min(p.y, s.y - m) : Mathf.Clamp(p.y, m, s.y - m), Mathf.Clamp(p.z, m, s.z - m));
        }
        /// <summary>
        /// (p169e, Tune.SeaAir) A blast in the sea or at its surface (Flight.Spout): its sources this frame, from place ne on, six
        /// places at the most; returns the next free one. By the time since it went off, t, and T, the time its tallest jet's
        /// water takes to the top of its flight:
        ///  - the dome: the water the shock throws up over the blast, a short wide cone up from the sea Tune.SeaDome of its water,
        ///    its air driven up as fast as a third of the tallest jet's water is thrown, for a quarter of T;
        ///  - the column: the rest of its water but the fall's, up the middle jets as one (Tune.SeaSideJets of the rest as jets of
        ///    their own): a cone from its root at the sea towards the top of its water's flight, as far
        ///    as its water's front is by then, the water laid in the room it then takes up (its root, longest fed, the densest),
        ///    its air driven along it at Tune.SeaJetSpeed of the speed its water is thrown at, slowing to nothing by
        ///    Tune.SeaJetTime of the time its water takes to its top; under the water the explosive's soot in it (its gas comes up
        ///    the middle), and Tune.SeaGasHeat K a second while it is driven;
        ///  - the fall, from Tune.SeaFallFrom of T to 2.2 T: the air its water drags down as it falls back, driven down a column as
        ///    wide as the splash's reach, up to Tune.SeaFallHigh of the tallest jet's height, at Tune.SeaSurge times a third of the
        ///    speed its water comes back at, strongest at the sea, and turned out along the sea at its foot, where the falling
        ///    water lays the rest of its spray, Tune.SeaFall of it: the base surge.
        /// With Tune.SeaFountain 1 (the seventh round) the column and the fall's cone are one, LayFountain: the column as the
        /// fountain its water is, rising and falling back, from the blast to 2 T; the fall then only lays its foot and turns it out.
        /// The dome, the column, the fall and the surge wet their air towards its saturation, Tune.SeaWet a second: the spray
        /// too coarse to hang, the particles', dries into it (react.comp, an adding source's vapour).
        /// Each adds what it carries to the air there by mass and leaves the rest (a spread under -0.5, react.comp; as a jet of earth
        /// out of a crater does, p136). What is laid falls back as rain over what hangs once its water comes down, from
        /// Tune.SeaRainFrom of T (react.comp uDropFall, SeaRain), the finest left as mist to drift, drying where the air is drier
        /// than it (the moist thermodynamics, with the cold of drying).
        /// </summary>
        int LaySpout(Spout s, int ne)
        {
            float h = Sim.H, t = s.Age, rho = Sim.RhoAmb;
            if (s.Ways == null || s.Ways.Length == 0) return ne;
            Vector3 c = ToWin(s.World);
            var root = new Vector3(c.x, Mathf.Max(c.y, GroundAt(c.x, c.z)) + 0.5f * h, c.z);
            if (!Inside(root, 0f)) return ne;
            Vector3d ea, ua, na; s.Axes(out ea, out ua, out na);
            Vector3 up = DirToWin((Vector3)ua).normalized;
            float g = Mathf.Max((float)(s.Body.GeeASL * 9.81), 0.5f), T = Mathf.Max(s.Top, 0.3f), uCap = 2.2f * h * 60f;
            float dome = Mathf.Clamp01(Tune.SeaDome), fall = Mathf.Clamp(Tune.SeaFall, 0f, 1f - dome), jetWater = s.Water * (1f - dome - fall);
            // (In cells coarser than Tune.SeaWaterCell metres the fine water is laid thinner in proportion: the water to the
            // kilogram of air in its column is the same at every size, so the optical depth of a cell grows with the cell, and
            // past some ten in one cell the march draws it with dark specks: session 283's tb2, 4 m cells at 17 g/kg, 16 to 28
            // dark spots in 10,000 at 8 to 10 s, where 2 m cells at the same load showed 3 to 6. Thinned so, a column 50 m
            // across still holds an optical depth of some fifty: as white.)
            float thin = Mathf.Min(1f, Mathf.Max(Tune.SeaWaterCell, 0.1f) / h);
            // (p169e, eighth round, Tune.SeaSpray: the water of the dome, the column and the fall's curtain thrown as coarse spray,
            // set where its drops are, SetSpray; the sources below then drive its air, lay its soot, warm and wet it, and lay none)
            bool spray = Tune.SeaSpray > 0.5f;
            // The dome.
            float Td = Mathf.Clamp(0.25f * T, 0.2f, 1.2f);
            if (t < Td && ne < 6 && dome > 0f)
            {
                float f = t / Td, front = 1f - (1f - f) * (1f - f);             // (its front, as a thrown body's: fast at first)
                float Rd = Mathf.Min(Mathf.Max(0.9f * s.Reach, 2.5f * h), 0.3f * Mathf.Min(Size.x, Size.z));
                float Ld = Within(root, up, Mathf.Max(Rd * (0.4f + 1.2f * front), 2f * h));
                float U = Mathf.Min(Mathf.Sqrt(2f * g * s.High[0]) / 3f, uCap) * (1f - f);
                float room = 0.55f * Mathf.PI * Rd * Rd * Ld;
                var e = emitters[ne++];
                e.Pos = root; e.Dir = up; e.Radius = Rd; e.Length = Ld; e.Spread = -1f; e.Speed = U; e.Rate = 30f; e.Volume = 0f;
                e.T = 0f; e.Fuel = 0f; e.Prod = 0f; e.Vapor = Mathf.Max(Tune.SeaWet, 0f); e.Soot = 0f; e.White = 0f; e.Dust = 0f;
                // (g a second to the kilogram of cold air: all of it by Td, the most at first)
                e.Water = spray ? 0f : 1000f * s.Water * thin * dome * 2f * (1f - f) / Td / (rho * room);       // (with Tune.SeaSpray, the spray's)
                e.VNoise = 0.3f * U + 1f; e.SNoise = 0.6f; e.NFreq = 1f / Rd; e.NRate = Mathf.Max(U / (2f * Rd), 2f);
                Sim.Emitters.Add(e);
            }
            // The column: the jets up the middle as one, along the way of them all (each by how high its water goes), as wide as
            // Tune.SeaColumnWidth of the reach at the sea and widening Tune.SeaJetFlare a metre, as tall as the tallest's water
            // goes; with the Tune.SeaSideJets tallest of the rest as jets of their own (none by default: the particles' streaks
            // draw them, flown as cones of their own they stood out of the sea as straight tubes, session 282's ta1).
            Vector3 way = Vector3.zero;
            float midHigh = 0f;
            for (int m = 0; m < s.Ways.Length; m++)
                if (s.Ways[m].y > 0.85f) { way += s.High[m] * s.Ways[m]; midHigh += s.High[m]; }      // (a middle jet's chord stands 61 to 88 degrees, the rest's 25 to 56)
            if (!(midHigh > 0f)) { way = Vector3.up; midHigh = s.High[0]; }
            way = way.normalized;
            if (way.y < 0.5f) way = Vector3.up;
            way = Upright(way);
            int sideAll = Mathf.Clamp(Mathf.RoundToInt(Tune.SeaSideJets), 0, 4);
            var side = new int[sideAll];
            int sides = 0;
            float sum = midHigh;
            for (int m = 0; m < s.Ways.Length && sides < sideAll; m++)
                if (!(s.Ways[m].y > 0.85f)) { side[sides++] = m; sum += s.High[m]; }
            bool fountain = Tune.SeaFountain > 0.5f;
            float curtain = Mathf.Clamp01(Tune.SeaCurtain);
            for (int k = -1; k < sides && ne < 6; k++)
            {
                bool column = k < 0;
                int m = column ? 0 : side[k];
                Vector3 w3 = column ? way : s.Ways[m];
                float high = s.High[m], Tm = Mathf.Sqrt(2f * high / g), Tj = Mathf.Max(Tune.SeaJetTime * Tm, 0.2f);
                if (column && fountain)
                {
                    ne = LayFountain(s, ne, root, w3, high, Tm, g, uCap, thin, spray ? 0f : jetWater * (midHigh / sum) + s.Water * fall * curtain);
                    continue;
                }
                if (t >= Tj) continue;
                float f = Mathf.Min(t / Tm, 1f), front = 1f - (1f - f) * (1f - f), ease = 1f - t / Tj;
                Vector3 d = DirToWin((Vector3)(ea * w3.x + ua * w3.y + na * w3.z)).normalized;
                float R0 = Mathf.Max((column ? Tune.SeaColumnWidth : Tune.SeaJetWidth) * s.Reach, 0.8f * h), sp = Mathf.Clamp(Tune.SeaJetFlare, 0f, 0.45f);
                float L = Within(root, d, column ? high / w3.y : s.Long[m]), len = Mathf.Max(L * front, 2f * R0), R1 = R0 + sp * len;
                float room = 0.55f * Mathf.PI * len * (R0 * R0 + R0 * R1 + R1 * R1) / 3f;
                // (driven at Tune.SeaJetSpeed of the speed its water is thrown at, the column's straight up to the tallest's height)
                float speed = column ? Mathf.Sqrt(2f * g * high) / w3.y : s.Speed[m];
                // (The column so that the air at its front goes at Tune.SeaJetSpeed of its water's front, 1 - f of the speed it
                // was thrown at, and faster below as the cone narrows, which keeps the volume passing (emit.glsl: R0^2 / R^2), at
                // most 1.2 times the throw. Driven at its root at 0.6 of the throw slowing to nothing by 0.6 of its time, as
                // first, the column's air came up at a third of its water's speed and stood at half its height: in session 283's
                // tb1 at 14 m/s 1 s after the blast, its top 36 m up at 2 s and 52 at 4, where its water was 70 and 102 m up.)
                float U = column ? Mathf.Min(Tune.SeaJetSpeed * speed * (1f - f) * (R1 * R1) / (R0 * R0), 1.2f * speed)
                                 : Tune.SeaJetSpeed * speed * ease;
                U = Mathf.Min(U, uCap);
                float rate = 2f * ease / Tj;                                     // (its share laid a second: all of it by Tj)
                var e = emitters[ne++];
                e.Pos = root; e.Dir = d; e.Radius = R0; e.Length = len; e.Spread = -1f - sp; e.Speed = U; e.Rate = 30f; e.Volume = 0f;
                // (its vapour, as the dome's, the fall's and the surge's: how fast the coarse spray, the particles', wets its air
                // to its saturation, Tune.SeaWet a second, react.comp)
                e.Fuel = 0f; e.Prod = 0f; e.Vapor = Mathf.Max(Tune.SeaWet, 0f); e.White = 0f; e.Dust = 0f; e.Soot = 0f;
                e.T = column && s.Under ? Tune.SeaGasHeat * rate : 0f;
                e.Water = 1000f * jetWater * thin * ((column ? midHigh : high) / sum) * rate / (rho * room);
                e.VNoise = 0.45f * U + 1f; e.SNoise = 0.5f; e.NFreq = 1f / R0; e.NRate = Mathf.Max(U / (2f * R0), 2f);
                Sim.Emitters.Add(e);
                // (The explosive's gas comes up the middle, as in the Navy's photographs: its soot laid in the column's cone by
                // a source of its own that does not push (rate 0), over the first Tune.SeaSootTime of the column's time, in
                // patches (Tune.SeaSootPatch: its noise, its own and finer than the water's), so that the column is white with
                // grey in it and not grey through. Laid with the water, as first, the column was a dark grey all through to
                // nearly black from the side, 31 to 48 of 255 (session 283's tb1): a gram of soot to some three hundred of drops,
                // and soot takes 9.5 m2 a gram of the light and keeps a fifth, where a drop takes 0.35 and gives it all back.)
                if (column && s.Soot > 0f && ne < 6)
                {
                    float Ts = Mathf.Max(Tune.SeaSootTime * Tj, 0.2f);
                    if (t < Ts)
                    {
                        float rs = 2f * (1f - t / Ts) / Ts;
                        var q = emitters[ne++];
                        q.Pos = root; q.Dir = d; q.Radius = R0; q.Length = len; q.Spread = -1f - sp; q.Speed = U; q.Rate = 0f; q.Volume = 0f;
                        q.T = 0f; q.Fuel = 0f; q.Prod = 0f; q.Vapor = 0f; q.White = 0f; q.Dust = 0f; q.Water = 0f;
                        q.Soot = 1000f * s.Soot * rs / (rho * room);
                        q.VNoise = 0f; q.SNoise = Mathf.Max(Tune.SeaSootPatch, 0f); q.NFreq = 1.4f / R0; q.NRate = Mathf.Max(U / (2f * R0), 2f);
                        Sim.Emitters.Add(q);
                    }
                }
            }
            // The fall: the air the column's water drags down, the water coming back through it as rain, and the spray it throws up
            // off the sea where it lands.
            float F0 = Mathf.Clamp(Tune.SeaFallFrom, 0.3f, 2f) * T, F1 = 2.2f * T;
            {
                // (the spray held back by the air, Tune.SeaSprayDrag: from its top's time, as SetSpray's surge, till its top's
                // water is back at the sea and a little after)
                float v0, top, back;
                if (SprayGoes(Mathf.Max(s.High[0], 1f), g, out v0, out top, out back) > 0f) { F0 = Mathf.Clamp(Tune.SeaFallFrom, 0.3f, 2f) * top; F1 = 1.1f * back; }
            }
            if (t > F0 && t < F1 && Tune.SeaSurge > 0f)
            {
                float f = (t - F0) / (F1 - F0), env = Mathf.Sin(Mathf.PI * f);
                // (as wide as the column is a quarter of the way up)
                float Rc = Mathf.Min(Mathf.Max(Tune.SeaColumnWidth * s.Reach + 0.25f * Mathf.Clamp(Tune.SeaJetFlare, 0f, 0.45f) * s.High[0], 2f * h), 0.25f * Mathf.Min(Size.x, Size.z));
                float down = Mathf.Min(Tune.SeaSurge * Mathf.Sqrt(2f * g * s.High[0]) / 3f, uCap) * env;
                // (the share of the fall's water laid a second: all of it by F1, the most while the most falls)
                float pace = env * Mathf.PI / (2f * (F1 - F0));
                // (as deep as Tune.SeaSurgeHigh of the tallest jet's height: the Navy's base surges stand a fifth to a third
                // as high as their columns; laid 2 cells deep, session 283's was a thin white ring)
                float thick = Mathf.Min(Mathf.Max(2f * h, Tune.SeaSurgeHigh * s.High[0]), 0.4f * Size.y);
                // (p169e, fifth round: Tune.SeaCurtain of the fall's water laid in its cone as it comes down, the rain drawn white,
                // and the rest at its foot as wide as it, where the water lands, the surge's disc pushing it out along the sea,
                // Tune.SeaSurgeWide of the reach in radius. All of it laid in that disc, 1.2 of the reach across, as in session
                // 285 (SeaCurtain 0, SeaSurgeWide 0), the air there now wet, stood as a drum: a white cylinder with straight
                // sides 25 to 30 m round and a flat top that hardly spread, the column's top floating off over it at 8 to
                // 10 s with nothing under it.)
                // (With the fountain, Tune.SeaFountain 1, its own falling water is the curtain, and this cone is not laid.)
                bool foot = Tune.SeaSurgeWide > 0f;
                if (ne < 6 && !fountain)
                {
                    // (Tune.SeaFallDrop 1: its top comes down with the tallest jet's water, High - g (t - T)^2 / 2 once past its top,
                    // so that the column clears from the top down as its water leaves it; 0 = up to Tune.SeaFallHigh of the height
                    // till F1, as in session 286, where the rain laid high late in the fall stood on over the surge as a thin column
                    // of mist to the end, 16 s)
                    float Lw = Mathf.Max(Tune.SeaFallHigh, 0.1f) * s.High[0];
                    if (Tune.SeaFallDrop > 0f && t > T) Lw = Mathf.Min(Lw, s.High[0] - 0.5f * g * (t - T) * (t - T));
                    float Lc = Within(root, up, Mathf.Max(Lw, thick)), R1 = Rc + 0.05f * Lc;
                    var e = emitters[ne++];
                    e.Pos = root; e.Dir = up; e.Radius = Rc; e.Length = Lc; e.Spread = -1.05f; e.Speed = -down; e.Rate = 20f; e.Volume = 0f;
                    e.T = 0f; e.Fuel = 0f; e.Prod = 0f; e.Vapor = Mathf.Max(Tune.SeaWet, 0f); e.Soot = 0f; e.White = 0f; e.Dust = 0f;
                    e.Water = 1000f * s.Water * thin * fall * curtain * pace / (rho * 0.55f * Mathf.PI * Lc * (Rc * Rc + Rc * R1 + R1 * R1) / 3f);
                    e.VNoise = 0.3f * down + 1f; e.SNoise = 0.5f; e.NFreq = 0.5f / Rc; e.NRate = Mathf.Max(down / (2f * Rc), 1f);
                    Sim.Emitters.Add(e);
                }
                if (foot && ne < 6 && fall > 0f && curtain < 1f)
                {
                    // (laid by a source that does not push, rate 0, as the soot is: the fall and the disc move its air)
                    var q = emitters[ne++];
                    q.Pos = new Vector3(root.x, root.y - 0.5f * h, root.z); q.Dir = up; q.Radius = Rc; q.Length = thick; q.Spread = -1f; q.Speed = 0f; q.Rate = 0f; q.Volume = 0f;
                    q.T = 0f; q.Fuel = 0f; q.Prod = 0f; q.Vapor = Mathf.Max(Tune.SeaWet, 0f); q.Soot = 0f; q.White = 0f; q.Dust = 0f;
                    q.Water = 1000f * s.Water * thin * fall * (1f - curtain) * pace / (rho * 0.55f * Mathf.PI * Rc * Rc * thick);
                    q.VNoise = 0f; q.SNoise = 0.8f; q.NFreq = 1.5f / thick; q.NRate = 4f;
                    Sim.Emitters.Add(q);
                }
                // (and a disc on the sea whose air goes out along it, faster towards its rim, as where any jet lands (emit.glsl))
                if (ne < 6 && (foot || fall > 0f))
                {
                    float Rf = Mathf.Min(Mathf.Max((foot ? Tune.SeaSurgeWide : 1.2f) * s.Reach, 3f * h), 0.3f * Mathf.Min(Size.x, Size.z));
                    var e = emitters[ne++];
                    e.Pos = new Vector3(root.x, root.y - 0.5f * h, root.z); e.Dir = up; e.Radius = Rf; e.Length = -thick; e.Spread = -1f; e.Speed = Mathf.Min(0.8f * down, uCap); e.Rate = 20f; e.Volume = 0f;
                    e.T = 0f; e.Fuel = 0f; e.Prod = 0f; e.Vapor = Mathf.Max(Tune.SeaWet, 0f); e.Soot = 0f; e.White = 0f; e.Dust = 0f;
                    e.Water = foot ? 0f : 1000f * s.Water * thin * fall * (1f - curtain) * pace / (rho * 0.6f * Mathf.PI * Rf * Rf * thick);
                    e.VNoise = 0.35f * down + 1f; e.SNoise = 0.6f; e.NFreq = 1f / thick; e.NRate = 4f;
                    Sim.Emitters.Add(e);
                }
            }
            return ne;
        }

        /// <summary>
        /// (p169e, eighth round, Tune.SeaSpray) A blast at sea's coarse spray where its drops are (react.comp sprayIn), set in this
        /// window from the blast till its tallest jet's water is back at the sea (SprayGoes), if it reaches into it: the water
        /// of the dome, of the column and of the fall's curtain, thrown from the blast at every speed up to its lobe's each way,
        /// the column's lobe Tune.SeaSprayLobe narrow round its middle jets' way, as fast as those go to the tallest's height, and
        /// the dome's Tune.SeaSprayDome of that, wide; jets Tune.SeaSprayJets short of the most between them, Tune.SeaSprayJetFreq
        /// across. In it the air keeps Tune.SeaSprayMist g/kg of its own besides (the mist the spray leaves), and once its water
        /// comes down, in the base surge's layer on the sea, all it holds and as much again of the spray as comes into it. No
        /// load over Tune.SeaSprayMost (the march draws a cell darker than some ten of optical depth with dark specks); in cells
        /// coarser than Tune.SeaWaterCell thinner in proportion, as the water the sources lay.
        /// </summary>
        /// <summary>
        /// (p173, Tune.SeaParts) A blast at sea whose water flies as parcels of drops (SprayParts.cs): only the explosive's gas,
        /// which comes up through the vent with its water, its soot laid by a source that does not push (rate 0) over the vent,
        /// as wide as it and as tall as the vent's water has gone, from when the bubble breaks through till it has done
        /// throwing, all of Spout.Soot by then. The drops drag the air up with them and down again.
        /// </summary>
        int LayPartsGas(Spout s, int ne)
        {
            var p = s.Parts;
            if (p == null || !(s.Soot > 0f) || !(p.VentSpeed > 0f) || ne >= 6) return ne;
            float h = Sim.H, t = s.Age, t0 = p.VentAt, t1 = p.VentAt + p.VentFor;
            if (t < t0 || t > t1) return ne;
            Vector3 c = ToWin(s.World);
            var root = new Vector3(c.x, Mathf.Max(c.y, GroundAt(c.x, c.z)) + 0.5f * h, c.z);
            if (!Inside(root, 0f)) return ne;
            Vector3d ea, ua, na; s.Axes(out ea, out ua, out na);
            Vector3 up = DirToWin((Vector3)ua).normalized;
            float R0 = Mathf.Max(0.6f * p.VentWide, h), len = Within(root, up, Mathf.Max(Mathf.Min(0.5f * p.VentSpeed * (t - t0), 0.5f * p.VentSpeed * p.VentFor), 2f * R0));
            float room = 0.55f * Mathf.PI * R0 * R0 * len, rate = 1f / Mathf.Max(p.VentFor, 0.05f);
            var q = emitters[ne++];
            q.Pos = root; q.Dir = up; q.Radius = R0; q.Length = len; q.Spread = -1f; q.Speed = 0f; q.Rate = 0f; q.Volume = 0f;
            q.T = 0f; q.Fuel = 0f; q.Prod = 0f; q.Vapor = 0f; q.White = 0f; q.Dust = 0f; q.Water = 0f;
            q.Soot = 1000f * s.Soot * rate / (Sim.RhoAmb * room);
            q.VNoise = 0f; q.SNoise = Mathf.Max(Tune.SeaSootPatch, 0f); q.NFreq = 1.4f / R0; q.NRate = 2f;
            Sim.Emitters.Add(q);
            return ne;
        }

        bool SetSpray(Spout s)
        {
            float h = Sim.H, t = s.Age;
            if (Tune.SeaSpray < 0.5f || s.Body != Body || s.Ways == null || s.Ways.Length == 0 || !(t > 0f)) return false;
            float g = Mathf.Max((float)(s.Body.GeeASL * 9.81), 0.5f);
            // (the column's way: its middle jets', as LaySpout takes it, and their share of the jets' water)
            Vector3 way = Vector3.zero;
            float midHigh = 0f, sum;
            for (int m = 0; m < s.Ways.Length; m++)
                if (s.Ways[m].y > 0.85f) { way += s.High[m] * s.Ways[m]; midHigh += s.High[m]; }
            if (!(midHigh > 0f)) { way = Vector3.up; midHigh = s.High[0]; }
            way = way.normalized;
            if (way.y < 0.5f) way = Vector3.up;
            way = Upright(way);
            sum = midHigh;
            int sideAll = Mathf.Clamp(Mathf.RoundToInt(Tune.SeaSideJets), 0, 4), sides = 0;
            for (int m = 0; m < s.Ways.Length && sides < sideAll; m++)
                if (!(s.Ways[m].y > 0.85f)) { sum += s.High[m]; sides++; }
            // (thrown up its way as fast as takes the tallest jet's water to its height: with the air's drag, Tune.SeaSprayDrag,
            // faster, its reach growing as f = tau (1 - e^-t/tau) and let down by D = g tau (t - f), SprayGoes; till its top's
            // water is back at the sea)
            float H = Mathf.Max(s.High[0], 1f), v0, top, back, tau = SprayGoes(H, g, out v0, out top, out back);
            float V = v0 / Mathf.Max(way.y, 0.5f);
            if (t >= 1.05f * back) return false;
            float f = t, D = 0.5f * g * t * t;
            if (tau > 0f) { f = tau * (1f - Mathf.Exp(-t / tau)); D = g * tau * (t - f); }
            Vector3 c = ToWin(s.World);
            // (since session 295, Tune.SeaSpall: and the shock's white disc on the sea, Tune.SeaSpallWide of its reach out, till
            // Tune.SeaSpallTill of the time its tallest jet's water takes to its top)
            float spallTill = Mathf.Max(Tune.SeaSpallTill, 0f) * top, spallWide = Mathf.Max(Tune.SeaSpallWide, 0f) * s.Reach;
            bool spall = Tune.SeaSpall > 0f && spallWide > h && t < spallTill;
            float reach = Mathf.Max(V * f, spall ? spallWide : 0f);
            if (c.x + reach < 0f || c.z + reach < 0f || c.x - reach > Size.x || c.z - reach > Size.z) return false;
            Vector3d ea, ua, na; s.Axes(out ea, out ua, out na);
            Vector3 up = DirToWin((Vector3)ua).normalized, axis = DirToWin((Vector3)(ea * way.x + ua * way.y + na * way.z)).normalized;
            float k = Mathf.Max(Tune.SeaSprayLobe, 0.5f), vd = Mathf.Clamp01(Tune.SeaSprayDome), a = Mathf.Clamp(Tune.SeaSprayJets, 0f, 0.9f);
            // (since session 301, Tune.SeaSpread: its ways spread out from its middle's as it ages, react.comp sprayIn: up to that
            // many degrees, as the power Tune.SeaSpreadPow of its time over its tallest jets' time to their top; the gaps between
            // its jets filling as they spread, by the spread over a jet's own width, Tune.SeaJetWide lattice cells at
            // Tune.SeaSprayJetFreq cells to the radian)
            float spread = Mathf.Clamp(Tune.SeaSpread, 0f, 60f) * Mathf.Deg2Rad
                           * Mathf.Pow(Mathf.Clamp01(t / Mathf.Max(top, 0.1f)), Mathf.Clamp(Tune.SeaSpreadPow, 0.25f, 4f));
            // (since session 303, Tune.SeaSpreadTip: only out along its jets, as that power of a drop's share of the tallest
            // jets' reach, react.comp working out each drop's spread and the gaps it fills; the jets' room below is taken at
            // that spread's mean over the reach)
            // (p172, Tune.SeaSpreadFill: how fast they fill, 0 not at all, each jet keeping its own reach as it spreads)
            float tipPow = Mathf.Clamp(Tune.SeaSpreadTip, 0f, 4f), fill = Mathf.Max(Tune.SeaSprayJetFreq, 0.5f) / Mathf.Clamp(Tune.SeaJetWide, 0.2f, 1.5f)
                                                                       * Mathf.Clamp(Tune.SeaSpreadFill, 0f, 2f);
            float aJets = a / (1f + spread * fill / (1f + tipPow));
            // (the room of its lobe: V / Vmax over the half of the sky, its way taken as up; spread, each way's as the way that
            // much nearer the middle's; and unspread, I0)
            float I = 0f, I0 = 0f;
            const int n = 64;
            for (int i = 0; i < n; i++)
            {
                float th = (i + 0.5f) * 0.5f * Mathf.PI / n, ct = Mathf.Cos(th);
                I += Mathf.Max(Mathf.Pow(Mathf.Cos(Mathf.Max(th - spread, 0f)), k), vd * Mathf.Sqrt(ct)) * Mathf.Sin(th);
                I0 += Mathf.Max(Mathf.Pow(ct, k), vd * Mathf.Sqrt(ct)) * Mathf.Sin(th);
            }
            I *= Mathf.PI * Mathf.PI / n;
            I0 *= Mathf.PI * Mathf.PI / n;
            float dome = Mathf.Clamp01(Tune.SeaDome), fall = Mathf.Clamp(Tune.SeaFall, 0f, 1f - dome), curtain = Mathf.Clamp01(Tune.SeaCurtain);
            // (Tune.SeaSprayMore: the coarse spray that many times the fine water: the sea a blast throws up is far more than
            // the mist it leaves, and set where its drops are its load is held under Tune.SeaSprayMost a cell)
            float M = s.Water * Mathf.Max(Tune.SeaSprayMore, 0f) * (dome + (1f - dome - fall) * (midHigh / sum) + fall * curtain);
            float thin = Mathf.Min(1f, Mathf.Max(Tune.SeaWaterCell, 0.1f) / h);
            // (p170, Tune.SeaThinOwn: the load thinned by the cells of the window that owns the blast, so that an outer window
            // holds it as thick to the metre as the blast's own; the most a cell still by this window's cells)
            float hOwn = Tune.SeaThinOwn > 0.5f && s.Owner != null && s.Owner.Sim != null ? Mathf.Max(s.Owner.Sim.H, 0.1f) : h;
            float thinLoad = Mathf.Min(1f, Mathf.Max(Tune.SeaWaterCell, 0.1f) / hOwn);
            // (the room its jets leave of the lobe, near enough: the mass is laid at the load the lobe without them would have; one
            // by one, Tune.SeaJetsOne, the mean of J^3 over the lobe sampled as react.comp's sprayJets takes it, fitted)
            bool one = Tune.SeaJetsOne > 0.5f;
            float wide = Mathf.Clamp(Tune.SeaJetWide, 0.2f, 1.5f);
            float jets = Mathf.Pow(1f - (one ? Mathf.Clamp(0.82f - 0.7f * (wide - 0.6f), 0.4f, 0.95f) : 0.75f) * aJets, 3f);
            // (react.comp lets it down by uSprayUp.w t^2 / 2 with uSprayAt.w for t: D)
            Sim.SprayAt = new Vector4(c.x, c.y, c.z, f);
            Sim.SprayUp = new Vector4(up.x, up.y, up.z, 2f * D / Mathf.Max(f * f, 1e-6f));
            Sim.SprayAxis = new Vector4(axis.x, axis.y, axis.z, V);
            Sim.SprayLobe = new Vector4(k, vd, a, Mathf.Max(Tune.SeaSprayJetFreq, 0.5f));
            Sim.SpraySpread = new Vector4(spread, tipPow, spread > 0f ? I0 / Mathf.Max(I, 1e-6f) : 1f, fill);
            Sim.SprayLoad = new Vector4(1000f * M * thinLoad / (V * I * Sim.RhoAmb * jets), Mathf.Max(hOwn, 0.1f * s.Reach),
                                        Mathf.Max(Tune.SeaSprayMost, 0f) * thin, Mathf.Max(Tune.SeaSprayMist, 0f) * thinLoad);
            // (p172g, Tune.SeaCarry: its air carried down as its drops fall, forces.comp; the drops thrown at v go at v e^-t/tau
            // less g tau (1 - e^-t/tau), or at v less g t without the drag; whole where the load is the most the blast's own
            // window's cell holds)
            float ex = tau > 0f ? Mathf.Exp(-t / tau) : 1f, falls = tau > 0f ? g * tau * (1f - ex) : g * t;
            Sim.SprayCarry = new Vector4(Mathf.Max(Tune.SeaCarry, 0f), ex, falls, Mathf.Max(Tune.SeaSprayMost, 0f) * thinLoad);
            // (the base surge's layer from when its water comes down, Tune.SeaFallFrom of the time its tallest jet's takes up;
            // before, the spray sets the water all the way down to the sea)
            float thick = Mathf.Min(Mathf.Max(2f * h, Tune.SeaSurgeHigh * H), 0.4f * Size.y);
            // (w: more of its water thrown fast than slow, as that power of its speed, Tune.SeaSprayFast)
            Sim.SprayFloor = new Vector4(Vector3.Dot(c, up), t > Mathf.Clamp(Tune.SeaFallFrom, 0.3f, 2f) * top ? thick : -4f * h, 2f * h,
                                         Mathf.Clamp(Tune.SeaSprayFast, 0f, 4f));
            Sim.SpraySeed = (float)(Math.Abs(s.Lat * 7919.0 + s.Lon * 104729.0) % 613.0);
            Sim.SprayJet = new Vector4(wide, Mathf.Clamp01(Tune.SeaJetLeast), Mathf.Clamp01(Tune.SeaJetMiddle), one ? 1f : 0f);
            // (since session 298: the explosive's soot through its column's water, Tune.SeaSprayGrey g a g, washed out as its drops
            // fall, Tune.SeaSootWash; its jets thinning at their tips, Tune.SeaSprayTip of their reach)
            Sim.SprayGrey = new Vector4(Mathf.Max(Tune.SeaSprayGrey, 0f), Sim.SprayGrey.y, Mathf.Clamp(Tune.SeaSprayTip, 0f, 0.6f),
                                        Mathf.Clamp(Tune.SeaSprayTipTop, 0f, 0.99f));
            // (since session 300: billows on its face, Tune.SeaSprayBillow of its tallest jets' reach across, standing out
            // Tune.SeaBillowOut of that, no finer than Tune.SeaBillowLeast cells; its rim no softer than Tune.SeaSprayRim)
            Sim.SprayBillow = new Vector4(Mathf.Clamp(Tune.SeaSprayBillow, 0f, 0.5f), Mathf.Clamp(Tune.SeaBillowOut, 0f, 3f),
                                          Mathf.Clamp(Tune.SeaBillowLeast, 1f, 16f), Mathf.Clamp(Tune.SeaSprayRim, 0f, 0.5f));
            // (the shock's white disc, react.comp uSpall: three tenths narrower at first, as wide by half a second; the layer of
            // cells on the sea; white by 0.15 s and thinning over the last four tenths of its time, when the base surge's layer,
            // Tune.SeaFallFrom, takes over from it)
            Sim.Spall = spall ? new Vector4(spallWide * Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(t / 0.5f)), h,
                                            Tune.SeaSpall * thin * Mathf.SmoothStep(0f, 1f, t / 0.15f)
                                            * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.6f * spallTill) / Mathf.Max(0.4f * spallTill, 1e-3f))), 1f)
                              : Vector4.zero;
            return true;
        }

        /// <summary>
        /// (p169e, since session 292, Tune.SeaLeanMost) The way a blast at sea's column goes, its middle jets', leaning no more
        /// than that many degrees off up: at the surface (session 291's ti3) their mean leant some 20 degrees, and the column
        /// with it, where the Navy's stand up straight.
        /// </summary>
        static Vector3 Upright(Vector3 way)
        {
            float most = Mathf.Clamp(Tune.SeaLeanMost, 0f, 60f) * Mathf.Deg2Rad, off = Mathf.Acos(Mathf.Clamp(way.y, -1f, 1f));
            return off > most && off > 1e-4f ? Vector3.Slerp(Vector3.up, way, most / off).normalized : way;
        }

        /// <summary>
        /// (p169e, eighth round, second part, Tune.SeaSprayDrag) How a blast at sea's spray goes, its tallest jet's water
        /// <paramref name="high"/> m up. Held back by the air as a drag growing with its speed would, in a time tau, Tune.SeaSprayDrag
        /// of T (the time the same water thrown without it takes to its top), a drop thrown at v is at v f - D up at time t, with
        /// f = tau (1 - e^-t/tau) and D = g tau (t - f): at its top sooner, then coming down at g tau at most. Gives the speed
        /// straight up that takes it to that height (<paramref name="v0"/>), when it is there (<paramref name="top"/>) and when back
        /// at the sea (<paramref name="back"/>); without the drag (or Tune.SeaSpray 0) a thrown body's, sqrt(2 g high), T and 2 T.
        /// Returns tau, 0 for none. (Thrown so, session 290's th1, the spray's water was back in the sea four seconds after its
        /// top: the dome's and half the column's 4 s after the blast, a faint ghost of it left, where the Navy's stand.)
        /// </summary>
        static float SprayGoes(float high, float g, out float v0, out float top, out float back)
        {
            float T = Mathf.Sqrt(2f * high / g), kappa = Tune.SeaSprayDrag;
            if (!(kappa > 0.01f) || Tune.SeaSpray < 0.5f) { v0 = g * T; top = T; back = 2f * T; return 0f; }
            float tau = kappa * T, c = high / (g * tau * tau), beta = c + Mathf.Sqrt(2f * c) + 1f;
            // (its top at high when beta - ln(1 + beta) = c, beta = v0 / g tau: by Newton's way from above, where it is convex)
            for (int i = 0; i < 16; i++)
                beta = Mathf.Max(beta - (beta - Mathf.Log(1f + beta) - c) * (1f + beta) / beta, 1e-3f);
            v0 = g * tau * beta;
            top = tau * Mathf.Log(1f + beta);
            // (back at the sea when t = tau (beta + 1) (1 - e^-t/tau): s = t / tau, from beta + 1 on)
            float s = beta + 1f;
            for (int i = 0; i < 24; i++) s = (beta + 1f) * (1f - Mathf.Exp(-s));
            back = tau * s;
            return tau;
        }

        /// <summary>
        /// (p169e, seventh round, Tune.SeaFountain) The column as the fountain its water is, from the blast to twice T, the time
        /// its tallest jet's water (<paramref name="high"/> m up) takes to its top. Thrown at every speed up to the fastest, its
        /// water stands at time t from the sea to its front, High (2 u - u^2) up with u = t / T, and at height z goes at
        /// z / t - g t / 2: fastest at the front, at the sea already falling back. A cone along the middle jets' way
        /// (<paramref name="w3"/>) from its root at the sea to that front, Tune.SeaColumnWidth of the reach wide at the sea and
        /// widening Tune.SeaJetFlare a metre, whose air is set going so (Tune.SeaJetSpeed of it; emit.glsl uEmFan.y, a push
        /// growing along the cone from its root's), and in which its water, <paramref name="water"/> kg, is laid the faster the
        /// sooner, (2 - u) / 2T of it a second: the same to every kilogram of air the cone holds as it stretches (the cone's
        /// room grows as 2 u - u^2, the rate falls as 2 - u). Under the water the explosive's soot up it too, over its first
        /// Tune.SeaSootTime of T, by a source of its own that does not push (returns the next free place).
        /// </summary>
        int LayFountain(Spout s, int ne, Vector3 root, Vector3 w3, float high, float Tm, float g, float uCap, float thin, float water)
        {
            float t = s.Age, h = Sim.H, rho = Sim.RhoAmb;
            // (with the spray held back by the air, Tune.SeaSprayDrag, its air goes as its water does, till its top's is back)
            float v0, top, back, tau = SprayGoes(high, g, out v0, out top, out back);
            if (ne >= 6 || !(Tm > 0f) || t >= back) return ne;
            Vector3d ea, ua, na; s.Axes(out ea, out ua, out na);
            Vector3 d = DirToWin((Vector3)(ea * w3.x + ua * w3.y + na * w3.z)).normalized;
            float tt = Mathf.Max(t, 0.05f), u = Mathf.Min(tt / Tm, 2f), lean = Mathf.Max(w3.y, 0.5f);
            float R0 = Mathf.Max(Tune.SeaColumnWidth * s.Reach, 0.8f * h), sp = Mathf.Clamp(Tune.SeaJetFlare, 0f, 0.45f);
            // (its front's height, and the speeds up at its root and its front, as its water's: thrown, H (2u - u^2) and at
            // height z, z / t - g t / 2; held back, v0 f - D and (z + D) e / f - g tau (1 - e), e = e^-t/tau)
            float Z = high * Mathf.Max(2f * u - u * u, 0f), wr = -0.5f * g * tt, wf = g * Tm * (1f - u);
            if (tau > 0f)
            {
                float ex = Mathf.Exp(-tt / tau), f = tau * (1f - ex), D = g * tau * (tt - f), falls = g * tau * (1f - ex);
                Z = Mathf.Max(v0 * f - D, 0f); wr = D * ex / f - falls; wf = v0 * ex - falls;
            }
            // (its front along the cone, and the cone at least two cells long)
            float L = Within(root, d, Z / lean), len = Mathf.Max(L, 2f * h), R1 = R0 + sp * len;
            float room = 0.55f * Mathf.PI * len * (R0 * R0 + R0 * R1 + R1 * R1) / 3f;
            // (the speeds along it, as its water's along its way: so that its push grows by 1 / t a metre (thrown) where the
            // front is where the water's is, less where the cone is longer than that)
            float k = Mathf.Max(Tune.SeaJetSpeed, 0f);
            float Ur = Mathf.Clamp(k * wr / lean, -uCap, uCap), Uf = Mathf.Clamp(k * wf / lean, -uCap, uCap);
            float share = (2f - u) / (2f * Tm);                                  // (its water's share laid a second)
            var e = emitters[ne++];
            e.Pos = root; e.Dir = d; e.Radius = R0; e.Length = len; e.Spread = -1f - sp; e.Speed = Ur; e.Grad = (Uf - Ur) / len; e.Rate = 20f; e.Volume = 0f;
            e.Fuel = 0f; e.Prod = 0f; e.Vapor = Mathf.Max(Tune.SeaWet, 0f); e.White = 0f; e.Dust = 0f; e.Soot = 0f;
            e.T = s.Under ? Tune.SeaGasHeat * share : 0f;
            e.Water = 1000f * water * thin * share / (rho * room);
            float most = Mathf.Max(Mathf.Abs(Ur), Mathf.Abs(Uf));
            e.VNoise = 0.45f * most + 1f; e.SNoise = 0.6f; e.NFreq = 1.2f / R0; e.NRate = Mathf.Max(most / (2f * R0), 2f);
            Sim.Emitters.Add(e);
            // (The explosive's gas comes up the middle, as in the Navy's photographs: its soot in patches, as the column's.)
            float Ts = Mathf.Max(Tune.SeaSootTime * Tm, 0.2f);
            if (s.Soot > 0f && t < Ts && ne < 6)
            {
                float rs = 2f * (1f - t / Ts) / Ts;
                var q = emitters[ne++];
                q.Pos = root; q.Dir = d; q.Radius = R0; q.Length = len; q.Spread = -1f - sp; q.Speed = Ur; q.Grad = 0f; q.Rate = 0f; q.Volume = 0f;
                q.T = 0f; q.Fuel = 0f; q.Prod = 0f; q.Vapor = 0f; q.White = 0f; q.Dust = 0f; q.Water = 0f;
                q.Soot = 1000f * s.Soot * rs / (rho * room);
                q.VNoise = 0f; q.SNoise = Mathf.Max(Tune.SeaSootPatch, 0f); q.NFreq = 1.4f / R0; q.NRate = Mathf.Max(most / (2f * R0), 2f);
                Sim.Emitters.Add(q);
            }
            return ne;
        }

        /// <summary>(p169e) How far a source from <paramref name="root"/> may reach along <paramref name="d"/>, at most <paramref name="L"/>: a cell inside the window.</summary>
        float Within(Vector3 root, Vector3 d, float L)
        {
            Vector3 s = Size;
            for (int a = 0; a < 3; a++)
            {
                if (d[a] > 1e-3f) L = Mathf.Min(L, (s[a] - Sim.H - root[a]) / d[a]);
                else if (d[a] < -1e-3f) L = Mathf.Min(L, (Sim.H - root[a]) / d[a]);
            }
            return Mathf.Max(L, 2f * Sim.H);
        }

        /// <summary>
        /// (p136) The share of a blast's dust (Blast.Dirt) its jets of earth carry (Tune.EarthJets), reckoned once: none
        /// but an explosive's on the ground, and less the higher over it it went off, none at 1.2 times the cube root of
        /// its kilograms of TNT in metres (within a cell of the ground taken as on it, Flight.DustRings lays the rest).
        /// </summary>
        public float JetShare(Blast b)
        {
            if (b.JetShare >= 0f) return b.JetShare;
            float share = 0f;
            if ((Tune.EarthJets > 0.5f || b.EarthThrown) && b.Bang > 0.5f && b.Dirt > 0f && Sim.Ground)
            {
                Vector3 c = ToWin(b.World);
                float size = Mathf.Pow(Mathf.Max(b.Mass * b.Bang, 0.001f), 1f / 3f), over = Mathf.Max(c.y - GroundAt(c.x, c.z) - Sim.H, 0f);
                share = Mathf.Clamp01(Tune.EarthJetShare) * Mathf.Clamp01(1f - over / (1.2f * size));
            }
            b.JetShare = share;
            return share;
        }
        /// <summary>(p136b) A jet of earth's radius at its root: Tune.EarthJetWidth times the cube root of the explosive's
        /// kilograms of TNT, never under 0.8 of a cell, so that the grid still pushes along it.</summary>
        public float JetRoot(float size) { return Mathf.Max(Tune.EarthJetWidth * size, 0.8f * Sim.H); }
        /// <summary>
        /// (p136) The ways and lengths of the jets of earth an explosive throws up out of its crater: the old particles'
        /// (Site.Thrown), fanned round it each its own way, 15 to 45 degrees off the upright, three to eight times the
        /// cube root of its kilograms of TNT long and the steeper the longer; each kept a cell inside the window. The same
        /// at the same place whenever it is flown, so that two ways of drawing it can be set side by side.
        /// </summary>
        void MakeJets(Blast b, float size, Vector3 root, float share)
        {
            int count = Mathf.Clamp((int)(3f + 1.5f * size), 3, 6);
            b.JetWay = new Vector3[count]; b.JetLong = new float[count];
            // (Tune.EarthJetSeed above 0: the same jets in every flight, each blast's its own by its weight, p136b)
            var luck = new System.Random(Tune.EarthJetSeed > 0.5f ? unchecked((int)Tune.EarthJetSeed * 7919 + (int)(10f * b.Mass))
                                                                  : unchecked((int)(b.Lat * 1e7) * 31 + (int)(b.Lon * 1e7)));
            Func<float, float, float> Luck = (lo, hi) => lo + (hi - lo) * (float)luck.NextDouble();
            Vector3d ea, ua, na; b.Axes(out ea, out ua, out na);
            Vector3 s = Size;
            float first = Luck(0f, 2f * Mathf.PI), most = 0f, least = float.MaxValue;
            for (int m = 0; m < count; m++)
            {
                float turn = first + (m + Luck(-0.3f, 0.3f)) * 2f * Mathf.PI / count, tilt = Luck(0.78f, 1.35f);     // (from the level)
                var way = new Vector3(Mathf.Cos(turn) * Mathf.Cos(tilt), Mathf.Sin(tilt), Mathf.Sin(turn) * Mathf.Cos(tilt));
                float L = size * Luck(3f, 8f) * Mathf.Lerp(0.6f, 1f, (tilt - 0.78f) / 0.57f);
                Vector3 d = DirToWin((Vector3)(ea * way.x + ua * way.y + na * way.z)).normalized;
                for (int a = 0; a < 3; a++)
                {
                    if (d[a] > 1e-3f) L = Mathf.Min(L, (s[a] - Sim.H - root[a]) / d[a]);
                    else if (d[a] < -1e-3f) L = Mathf.Min(L, (Sim.H - root[a]) / d[a]);
                }
                b.JetWay[m] = way; b.JetLong[m] = Mathf.Max(L, 2f * Sim.H);
                most = Mathf.Max(most, b.JetLong[m]); least = Mathf.Min(least, b.JetLong[m]);
            }
            Debug.Log("[SmokeLab] the explosive digs: " + count + " jets of earth " + least.ToString("F0") + " to " + most.ToString("F0") + " m long, "
                      + (2f * JetRoot(size)).ToString("F1") + " m wide at the root and widening " + (2f * Tune.EarthJetFlare).ToString("F2") + " m a metre, in cells of "
                      + Sim.H.ToString("F1") + " m, " + (b.Dirt * share).ToString("F1") + " kg of its " + b.Dirt.ToString("F1") + " kg of dust in them (p136)");
        }
        /// <summary>Distance from a world point to the window (0 inside).</summary>
        public float Distance(Vector3d world)
        {
            Vector3 p = ToWin(world), s = Size;
            var q = new Vector3(Mathf.Max(Mathf.Max(-p.x, p.x - s.x), 0f), Mathf.Max(Mathf.Max(-p.y, p.y - s.y), 0f), Mathf.Max(Mathf.Max(-p.z, p.z - s.z), 0f));
            return q.magnitude;
        }
        public bool SameFrame(Window o) { return o.Body == Body && o.lat == lat && o.lon == lon && o.alt == alt; }
        public bool SameGrid(Window o) { return SameFrame(o) && o.Sim.H == Sim.H; }
        bool BoxesMeet(Window o)
        {
            Vector3 a = Sim.Origin, b = o.Sim.Origin, sa = Size, sb = o.Size;
            return a.x < b.x + sb.x && b.x < a.x + sa.x && a.y < b.y + sb.y && b.y < a.y + sa.y && a.z < b.z + sb.z && b.z < a.z + sa.z;
        }
        public bool Overlaps(Window o) { return SameGrid(o) && BoxesMeet(o); }
        /// <summary>Take the other window's smoke and wind where the two overlap: a copy if its cells are the same size,
        /// a mean over each cell's eight if they are half the size (returns whether anything was taken).</summary>
        public bool TakeFrom(Window o, bool force = false)
        {
            TookNow = false;
            if (!SameFrame(o) || !BoxesMeet(o)) return false;
            bool same = o.Sim.H == Sim.H;
            if (!same && Mathf.Abs(Sim.H - 2f * o.Sim.H) >= 1e-3f) return false;
            // (where the finer window lies, for the made-up eddies' fading at the join: FluidSim.NoteFiner)
            if (!same) { Vector3 flo = (o.Sim.Origin - Sim.Origin) / Sim.H; Sim.NoteFiner(flo, flo + new Vector3(o.Sim.Nx, o.Sim.Ny, o.Sim.Nz) * (o.Sim.H / Sim.H)); }
            // ((p206) and its air, held as taken in this window's steps until its next takes: FluidSim.NoteTaken. Here too
            // when the take below copies nothing new: what it copied last is still in place, this window not having stepped since.)
            if (!same && FluidSim.TakeWind) NoteHeld(o);
            // Nothing to copy if neither window has changed since the last time: the other has not stepped or taken
            // anything, and this one has not stepped (a step writes over what was taken). A long trail's windows step
            // every 8th to 32nd frame, and copying each into each every frame doubled the frame's time.
            // (force: this window took something else over that copy since, NestShare)
            long sign = ((long)o.Version << 32) | (uint)Steps;
            long was;
            if (!force && Tune.LazyTakes > 0.5f && took.TryGetValue(o, out was) && was == sign) return true;
            Vector3 d = (Sim.Origin - o.Sim.Origin) / o.Sim.H;
            var off = new Vector3Int(Mathf.RoundToInt(d.x), Mathf.RoundToInt(d.y), Mathf.RoundToInt(d.z));
            if (same) Sim.Overlay(o.Sim, off);
            else Sim.TakeFiner(o.Sim, off, Tune.RimFlux > 0.5f);
            took[o] = sign;
            Version++;
            TookNow = true;
            return true;
        }
        /// <summary>
        /// (p206, Tune.CopySwell, session 408) Window <paramref name="o"/>, finer than this one, is taken over this one's own air
        /// (TakeFrom, TakeAcross): its box in this window's wind cells, as its fields lie in this one's (a move still to be
        /// applied not yet in either), for FluidSim.NoteTaken. Of another frame, the box holding its eight corners.
        /// </summary>
        void NoteHeld(Window o)
        {
            if (Tune.CopySwell <= 0.5f) return;
            Vector3 at = o.ToWin(FrameToWorld(Sim.Origin - Sim.Pending)) + o.Sim.Pending;
            Vector3 ax = o.DirToWin((Vector3)ex), ay = o.DirToWin((Vector3)ey), az = o.DirToWin((Vector3)ez), s = o.Size;
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            for (int k = 0; k < 8; k++)
            {
                Vector3 m = new Vector3((k & 1) != 0 ? s.x : 0f, (k & 2) != 0 ? s.y : 0f, (k & 4) != 0 ? s.z : 0f) - at;
                var q = new Vector3(Vector3.Dot(m, ax), Vector3.Dot(m, ay), Vector3.Dot(m, az)) / Sim.H;
                lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q);
            }
            Sim.NoteTaken(lo, hi);
        }
        /// <summary>Whether TakeFrom could take from that window: one frame, boxes that meet, its cells the same or half the size.</summary>
        public bool CanTake(Window o) { return SameFrame(o) && BoxesMeet(o) && (o.Sim.H == Sim.H || Mathf.Abs(Sim.H - 2f * o.Sim.H) < 1e-3f); }

        /// <summary>
        /// (Tune.NestShare, session 384) Take a window of another frame's smoke and wind where it lies over this one (across.comp),
        /// lazily as TakeFrom. Windows of two frames took nothing from each other but when one was made (p95, Flight.TakeOthers),
        /// and the picture draws each point from the first window whose box holds it: a standing window's nest beside a
        /// blast's then hid the blast's smoke wherever one of its windows was drawn first, and the fire ended at a flat face at
        /// that window's side (session 380, fr2b). Flight takes in this window, where they meet, every window of another frame
        /// that is drawn in its place (and, last of all, the window it reads its faces from takes its finer ones of its own
        /// frame): so each window holds what is drawn where it is not, and the window drawn reads it back through its faces
        /// from its own outer windows, as a nest's finer window does (returns whether anything was taken).
        /// </summary>
        public bool TakeAcross(Window o, bool force = false, float inset = 0f)
        {
            TookNow = false;
            if (SameFrame(o)) return false;
            // ((p206) a finer window's air, held as taken until this window's next takes, as TakeFrom's)
            if (inset <= 0f && o.Sim.H < 0.99f * Sim.H && FluidSim.TakeWind) NoteHeld(o);
            // (this window's fields' low corner in the other's fields' metres, each where its fields are: a move still to be
            // applied is not yet in them; and this window's axes in the other's frame, which differ by the world's turn
            // between the two places)
            Vector3 at = o.ToWin(FrameToWorld(Sim.Origin - Sim.Pending)) + o.Sim.Pending;
            // ((p202) inset: the other window, drawn in front of this one, keeps a band of that many of its cells inside its
            // faces as this one's (TakeBand): nothing taken there. Not over its floor on the ground, where it keeps none.)
            Vector3 inLo = inset > 0f ? new Vector3(inset, o.Sim.Ground ? 0f : inset, inset) : Vector3.zero, inHi = inset * Vector3.one;
            // ((p222, Tune.SeamHeld) and through such a seam, its copy held as taken until this window's next takes, as a
            // finer window's: here too when the take below copies nothing new)
            if (inset > 0f && Tune.SeamHeld > 0.5f && FluidSim.TakeWind)
                Sim.NoteSeam(o.Sim, at, o.DirToWin((Vector3)ex), o.DirToWin((Vector3)ey), o.DirToWin((Vector3)ez), inLo, inHi, false, Vector3.zero, Vector3.zero, Tune.SeamDeep > 0.5f);
            long sign = ((long)o.Version << 32) | (uint)Steps;
            long was;
            if (!force && Tune.LazyTakes > 0.5f && tookAcross.TryGetValue(o, out was) && was == sign) return true;
            Sim.TakeAcross(o.Sim, at, o.DirToWin((Vector3)ex), o.DirToWin((Vector3)ey), o.DirToWin((Vector3)ez), inLo, inHi, false, Vector3.zero, Vector3.zero, inset > 0f && Tune.SeamDeep > 0.5f);
            tookAcross[o] = sign;
            Version++;
            TookNow = true;
            AcrossTakes++;
            return true;
        }

        /// <summary>
        /// (p202, Tune.SeamBand, session 401) This window, drawn in front of window <paramref name="o"/> of another frame with
        /// cells alike, takes that one's whole state in a band of <paramref name="band"/> of its own cells inside its faces
        /// (not over its floor on the ground), where that one's box holds it; that one takes this one's only inside the band
        /// (TakeAcross's inset). So the two overlap as overset grids are joined: each window's step reads the other's across
        /// the band, and what the one behind carries across this one's face is this one's, not overwritten by the next take.
        /// Until now this window's faces read only its own coarser outer window, and where the air ran out through a face
        /// toward a crash's column beside it, nothing came in: the column rose along the face cut flat (session 393's n2).
        /// </summary>
        public bool TakeBand(Window o, float band, bool force = false)
        {
            TookNow = false;
            if (SameFrame(o) || band <= 0f) return false;
            Vector3 at = o.ToWin(FrameToWorld(Sim.Origin - Sim.Pending)) + o.Sim.Pending;
            Vector3 lo = new Vector3(band, Sim.Ground ? 0f : band, band), hi = band * Vector3.one;
            // ((p222, Tune.SeamHeld) what it takes in the band, and past it where that one lies deeper, held as taken)
            if (Tune.SeamHeld > 0.5f && FluidSim.TakeWind)
                Sim.NoteSeam(o.Sim, at, o.DirToWin((Vector3)ex), o.DirToWin((Vector3)ey), o.DirToWin((Vector3)ez), Vector3.zero, Vector3.zero, true, lo, hi, Tune.SeamDeep > 0.5f);
            long sign = ((long)o.Version << 32) | (uint)Steps;
            long was;
            if (!force && Tune.LazyTakes > 0.5f && tookBand.TryGetValue(o, out was) && was == sign) return true;
            Sim.TakeAcross(o.Sim, at, o.DirToWin((Vector3)ex), o.DirToWin((Vector3)ey), o.DirToWin((Vector3)ez), Vector3.zero, Vector3.zero, true, lo, hi, Tune.SeamDeep > 0.5f);
            tookBand[o] = sign;
            Version++;
            TookNow = true;
            BandTakes++;
            return true;
        }
        /// <summary>(p202) Copies TakeBand made, all told (the log's).</summary>
        public int BandTakes;

        /// <summary>Whether the last TakeFrom or TakeAcross copied anything now (false: there was nothing new, or nothing to take).</summary>
        public bool TookNow;
        /// <summary>(NestShare) Copies TakeAcross made, all told (the log's).</summary>
        public int AcrossTakes;
        /// <summary>(NestShare, Flight) The windows of other frames this one is drawn in front of where they meet, this frame:
        /// a blast that is one of theirs lays its burst and its pool fire in this one too (SetSources).</summary>
        public readonly List<Window> DrawnOver = new List<Window>();
        /// <summary>(NestShare, Flight) Of those, the ones it was not drawn in front of in the last picture: it takes their smoke where
        /// they meet once, before they take its (what was drawn there was theirs).</summary>
        public readonly List<Window> Inherit = new List<Window>();
        /// <summary>Counts every change of this window's smoke (a step, or smoke taken from another window); and its steps.</summary>
        public int Version, Steps;
        readonly Dictionary<Window, long> took = new Dictionary<Window, long>(), tookAcross = new Dictionary<Window, long>(), tookBand = new Dictionary<Window, long>();
        /// <summary>A window is gone: forget what was taken from it.</summary>
        public void Forget(Window o) { took.Remove(o); tookAcross.Remove(o); tookBand.Remove(o); DrawnOver.Remove(o); Inherit.Remove(o); }

        /// <summary>Take over another window's smoke and wind where this one covers it (any cell size, any frame).</summary>
        /// <param name="exact">Each smoke cell takes the other window's cell it lies in as it stands (for a finer window made
        /// inside a coarser one on the same grid lines), instead of a blend of that cell and its neighbours.</param>
        public void Adopt(Window o, bool exact = false) { Sim.Adopt(o.Sim, o.ToWin(CornerWorld), exact); }

        /// <summary>The window of this one's cell size that lies over it and whose smoke and wind it takes every frame
        /// where the two overlap (the follower over a standing window, Flight); null if none.</summary>
        public Window Over;
        // Whether that window has this source too. A made source (Tune.JetMade) is laid once: this window then
        // makes room for the gas and takes the gas itself from the other.
        bool Under(Emitter e)
        {
            if (Over == null || Over.Asleep || !Over.Feeds) return false;
            Vector3 mid = e.Pos + (e.Length > 0f ? e.Dir.normalized * (0.5f * e.Length) : Vector3.zero);
            return Over.Inside(mid + Sim.Origin - Over.Sim.Origin, 0f);        // one frame, one grid: the corners differ
        }
        bool Inside(Vector3 p, float margin)
        {
            Vector3 s = Size;
            // (>= at the floor: a source lying on the window's own floor is inside it)
            return p.x > -margin && p.y >= -margin && p.z > -margin && p.x < s.x + margin && p.y < s.y + margin && p.z < s.z + margin;
        }

        // ---- the ground under the window ----------------------------------------------------------------------------

        /// <summary>
        /// Find the game's ground under every column of the window (rays down onto its scenery: terrain, the launch pad,
        /// buildings) and make the cells below it solid, so smoke runs over a pad's edge and down its sides instead of
        /// floating on an imaginary floor. With <paramref name="sink"/>, a window standing on the ground first lowers its
        /// floor to the lowest ground found (in steps of two cells, at most 24 m).
        /// </summary>
        public void ScanGround(bool sink) { ScanGround(sink, -1, -1, -1, -1); }

        /// <summary>
        /// (p256, Tune.GroundKeep) The same, with the rays cast again only over columns x0 to x1 by z0 to z1 (inclusive) and
        /// the ground under the others kept as it was found: over all of them where x0 is below 0, where the window has no
        /// ground yet, or where its cells are too coarse to cast rays (their ground is the terrain's, read on a lattice over
        /// the whole window). Everything made from the ground after the rays (the terrain's height where none met anything,
        /// the sea, the solid cells) is made again as a whole look makes it, each column's being under the sea kept from the
        /// look that last cast its rays: while nothing has moved outside those columns, the ground and the solid cells come
        /// out as a whole look's would (Tune.GroundKeepCheck compares them in the log).
        /// </summary>
        void ScanGround(bool sink, int x0, int z0, int x1, int z1)
        {
            int nx = Sim.Nx, nz = Sim.Nz, ny = Sim.Ny;
            float h = Sim.H;
            bool coarse = Tune.GroundCoarse > 0.5f && h > Tune.GroundRaysMost;
            bool part = x0 >= 0 && ground != null && wetCol != null && !coarse;
            if (part) { x0 = Mathf.Clamp(x0, 0, nx - 1); x1 = Mathf.Clamp(x1, 0, nx - 1); z0 = Mathf.Clamp(z0, 0, nz - 1); z1 = Mathf.Clamp(z1, 0, nz - 1); }
            else { x0 = 0; z0 = 0; x1 = nx - 1; z1 = nz - 1; askX0 = int.MaxValue; }           // (a whole look answers what was asked)
            if (ground == null) { ground = new float[nx * nz]; solid = new byte[nx * ny * nz]; }
            if (wetCol == null) wetCol = new bool[nx * nz];
            var watch = System.Diagnostics.Stopwatch.StartNew();
            const float above = 300f;
            // (p232, Tune.GroundCoarse: a window of coarse cells casts no rays; it takes the terrain's own height below)
            if (coarse) { for (int c = 0; c < nx * nz; c++) ground[c] = -1e4f; }
            // (p163, Tune.GroundBatch: the rays as one batch on all the processor's cores, or one by one on the game's thread)
            else if (Tune.GroundBatch > 0.5f) GroundBatched(nx, nz, h, above, x0, z0, x1, z1);
            else GroundOneByOne(nx, nz, h, above, ground, x0, z0, x1, z1);
            // (p232: where no ray met anything, or none was cast, the terrain's own height)
            if (Tune.GroundCoarse > 0.5f) TerrainUnder(nx, nz, h);
            // (p169e, Tune.SeaAir: at sea the ground is the sea's surface, wherever the rays went through the water to the sea bed,
            // or, in a window standing on the sea, reached nothing (the sea bed is 561 m down 5 km east of the runway, the rays
            // reach 200 m under the frame); the frame's own origin stands alt over it. A ray over land that reached nothing (land
            // whose colliders are not there, far off) is left as it was: no ground known there.)
            // ((p256) whether each column is under the sea is kept: a part look finds it again for its own columns, whose rays
            // it cast, and the others' were found by the look that cast theirs; their ground is the sea's level already)
            if (Tune.SeaAir > 0.5f && Body.ocean)
            {
                float level = (float)(-alt);
                bool atSea = alt < 1.0 && Body.TerrainAltitude(lat, lon, true) < 0.0;
                int wet = 0;
                for (int z = 0; z < nz; z++)
                    for (int x = 0; x < nx; x++)
                    {
                        int c = x + nx * z;
                        if (x >= x0 && x <= x1 && z >= z0 && z <= z1)
                        {
                            wetCol[c] = ground[c] < level && (ground[c] > -1e3f || atSea);
                            if (wetCol[c]) ground[c] = level;
                        }
                        if (wetCol[c]) wet++;
                    }
                AtSea = 2 * wet > nx * nz;
            }
            else { AtSea = false; for (int c = 0; c < nx * nz; c++) wetCol[c] = false; }
            float lowest = 0f;
            for (int c = 0; c < nx * nz; c++)
                if (ground[c] > -1e3f) lowest = Mathf.Min(lowest, ground[c]);
            if (sink && Sim.Ground && Tune.GroundCoarse > 0.5f)
            {
                // (p232) from where the floor stands, in steps of two cells (an outer window's floor is the window's it is
                // round, its cells pairs of that one's), by at most GroundSinkShare of its height and 24 m whatever that is
                float lowKnown = 1e9f, step2 = 2f * h, f0 = Sim.FloorY;
                for (int c = 0; c < nx * nz; c++)
                    if (ground[c] > -1e3f) lowKnown = Mathf.Min(lowKnown, ground[c]);
                int most = Mathf.Max(Mathf.CeilToInt(24f / step2 - 1e-3f), Mathf.FloorToInt(Tune.GroundSinkShare * ny / 2f));
                int k = lowKnown > 1e8f ? 0 : Mathf.Clamp(Mathf.CeilToInt((f0 - lowKnown) / step2 - 1e-3f), 0, most);
                Sim.FloorY = f0 - k * step2; Sim.Origin.y = Sim.FloorY;
                Light.GroundY = 0f;
            }
            else if (sink && Sim.Ground)
            {
                float floor = Mathf.Max(Mathf.Floor(lowest / (2f * h)) * 2f * h, -24f);
                Sim.FloorY = floor; Sim.Origin.y = floor;
                Light.GroundY = 0f;
            }
            BuildSolid();
            double ms = watch.Elapsed.TotalMilliseconds;
            if (!checking)
            {
                if (part) { LooksPart++; MsPart += ms; ColumnsPart += (x1 - x0 + 1) * (z1 - z0 + 1); }
                else { LooksWhole++; MsWhole += ms; }
                MsLongest = Math.Max(MsLongest, ms);
            }
        }

        /// <summary>The window's cells under its ground (as it has it) made solid, and handed to its simulation.</summary>
        void BuildSolid()
        {
            int nx = Sim.Nx, nz = Sim.Nz, ny = Sim.Ny;
            float h = Sim.H;
            bool any = false;
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    float g = ground[x + nx * z];
                    // (Solid where the ground comes within half a metre of the cell's top, Tune.GroundFloat. Rounded, as it
                    // was, a cell the ground half filled was solid, and smoke lying on it stood in the air by up to half a
                    // cell with a level underside: 3 to 4 m in a fire's window of 6.5 or 8 m cells, which the owner saw at
                    // once, ksp/build/run_s126. Smoke in a cell the ground partly fills is cut by the ground itself in the
                    // picture, at the scene's own depth.)
                    float lift = Mathf.Min(Tune.GroundFloat, 0.5f * h);
                    int top = g < -1e3f ? 0 : Mathf.Clamp(Mathf.FloorToInt((g - Sim.Origin.y + lift) / h + 1e-3f), 0, ny);       // cells below the ground
                    for (int y = 0; y < ny; y++) solid[x + nx * (y + ny * z)] = y < top ? (byte)1 : (byte)0;
                    any |= top > 0;
                }
            Sim.SetSolid(any ? solid : null);
        }

        // ---- (p256, 2026-12-23, Tune.GroundKeep) the ground looked at again only where it can have changed --------------
        bool[] wetCol;                                      // each column's ground the sea's (p169e), as last found
        int askX0 = int.MaxValue, askZ0, askX1, askZ1;      // the columns asked to look at their ground again (AskGround)
        static bool checking;                               // (a whole look made by CheckLook: not counted)
        static int lookChecks;
        /// <summary>(p256, for the tests' log: from SmokeFlight.TickPartsFrom) The windows' looks at their ground: whole, in part
        /// (and how many columns those cast again), and their solid cells laid again from the ground they had, with the time
        /// each kind took on the processor, and the longest look.</summary>
        internal static int LooksWhole, LooksPart, LooksSolid;
        internal static long ColumnsPart;
        internal static double MsWhole, MsPart, MsSolid, MsLongest;
        internal static void LooksFrom() { LooksWhole = LooksPart = LooksSolid = 0; ColumnsPart = 0; MsWhole = MsPart = MsSolid = MsLongest = 0.0; }

        /// <summary>(p256) Whether columns of the window are waiting to look at their ground again (AskGround).</summary>
        public bool GroundAsked { get { return askX0 != int.MaxValue; } }

        /// <summary>
        /// (p256, Tune.GroundKeep) Ask the window to look at its ground again within <paramref name="radius"/> metres of a
        /// world point, and two of its cells more (a building coming down there: its foot or its reach, whichever is the
        /// greater). Asked again before it has looked, it looks once over all that was asked (LookAsked).
        /// </summary>
        public void AskGround(Vector3d world, float radius)
        {
            if (ground == null || Sim == null) return;
            Vector3 f = ToFrame(world);
            float h = Sim.H, r = Mathf.Max(radius, 0f) + 2f * h;
            int x0 = Mathf.Max(Mathf.FloorToInt((f.x - r - Sim.Origin.x) / h), 0), x1 = Mathf.Min(Mathf.FloorToInt((f.x + r - Sim.Origin.x) / h), Sim.Nx - 1);
            int z0 = Mathf.Max(Mathf.FloorToInt((f.z - r - Sim.Origin.z) / h), 0), z1 = Mathf.Min(Mathf.FloorToInt((f.z + r - Sim.Origin.z) / h), Sim.Nz - 1);
            if (x0 > x1 || z0 > z1) return;
            if (!GroundAsked) { askX0 = x0; askZ0 = z0; askX1 = x1; askZ1 = z1; return; }
            askX0 = Mathf.Min(askX0, x0); askZ0 = Mathf.Min(askZ0, z0); askX1 = Mathf.Max(askX1, x1); askZ1 = Mathf.Max(askZ1, z1);
        }

        /// <summary>(p256) Look at the ground again where it was asked (AskGround), and only there.</summary>
        public void LookAsked()
        {
            if (!GroundAsked) return;
            int x0 = askX0, z0 = askZ0, x1 = askX1, z1 = askZ1;
            askX0 = int.MaxValue;
            if (ground == null || Sim == null) return;
            ScanGround(false, x0, z0, x1, z1);
            if (Tune.GroundKeepCheck > 0.5f) CheckLook("columns " + x0 + " to " + x1 + " by " + z0 + " to " + z1 + " looked at again");
        }

        /// <summary>(p256, Tune.GroundKeep) Moved up or down and not across: the window's columns stand over the ground they
        /// stood over, which it has (its heights are the frame's, whatever the window's own floor); which of its cells lie
        /// under it is all that has changed. A whole look cast every column's rays again.</summary>
        void Resolid()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            BuildSolid();
            double ms = watch.Elapsed.TotalMilliseconds;
            LooksSolid++; MsSolid += ms; MsLongest = Math.Max(MsLongest, ms);
            if (Tune.GroundKeepCheck > 0.5f) CheckLook("its solid cells laid again from the ground it had, moved up or down");
        }

        /// <summary>(p256, Tune.GroundKeepCheck, tests) The window's ground and solid cells as a part look or a laying again
        /// left them, against a whole look made at once, in the log (forty a game at most).</summary>
        void CheckLook(string what)
        {
            if (lookChecks >= 40 || ground == null || solid == null) return;
            lookChecks++;
            var g = (float[])ground.Clone();
            var sd = (byte[])solid.Clone();
            bool sea = AtSea;
            checking = true;
            try { ScanGround(false); }
            finally { checking = false; }
            int dg = 0, ds = 0; float most = 0f;
            for (int c = 0; c < g.Length; c++) { float d = Mathf.Abs(g[c] - ground[c]); if (d > 1e-4f) { dg++; most = Mathf.Max(most, d); } }
            for (int c = 0; c < sd.Length; c++) if (sd[c] != solid[c]) ds++;
            Debug.Log("[SmokeLab] ground kept (p256), the " + Sim.H.ToString("0.##") + " m window #" + Serial + ": " + what + "; against a whole look made now, columns that differ "
                      + dg + (dg > 0 ? " (by up to " + most.ToString("F2") + " m)" : "") + ", solid cells that differ " + ds + " of " + sd.Length + (sea != AtSea ? "; at sea " + sea + " against " + AtSea : ""));
        }

        /// <summary>Where a ray straight down from <paramref name="above"/> metres up in the window's frame, over the middle of
        /// column x, z (or the q-th of its four quarters: q 0 to 3), starts, in the game's world.</summary>
        Vector3 GroundRayFrom(int x, int z, int q, float h, float above)
        {
            var f = q < 0 ? new Vector3(Sim.Origin.x + (x + 0.5f) * h, above, Sim.Origin.z + (z + 0.5f) * h)
                          : new Vector3(Sim.Origin.x + (x + 0.25f + 0.5f * (q & 1)) * h, above, Sim.Origin.z + (z + 0.25f + 0.5f * (q >> 1)) * h);
            return (Vector3)FrameToWorld(f);
        }

        /// <summary>The ground under every column (p256: of columns x0 to x1 by z0 to z1), one ray at a time on the game's thread
        /// (Tune.GroundBatch 0, as until p163): its height in the window's frame, or -1e4 where no ray met anything.</summary>
        void GroundOneByOne(int nx, int nz, float h, float above, float[] into, int x0, int z0, int x1, int z1)
        {
            Vector3 down = -(Vector3)ey;
            RaycastHit hit;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float g;
                    if (h < 4f)
                        g = Physics.Raycast(GroundRayFrom(x, z, -1, h, above), down, out hit, above + 200f, 1 << 15) ? above - hit.distance : -1e4f;
                    else
                    {
                        // A coarse cell is solid only if most of it is: four rays, and the ground is what three of them
                        // reach (the second lowest hit). One ray made a whole 6 m column solid for a lattice tower or a
                        // flagpole standing in it.
                        float a0 = 1e9f, a1 = 1e9f; int hits = 0;
                        for (int q = 0; q < 4; q++)
                        {
                            if (!Physics.Raycast(GroundRayFrom(x, z, q, h, above), down, out hit, above + 200f, 1 << 15)) continue;
                            float t = above - hit.distance; hits++;
                            if (t < a0) { a1 = a0; a0 = t; } else if (t < a1) a1 = t;
                        }
                        g = hits == 0 ? -1e4f : hits == 1 ? a0 : a1;
                    }
                    into[x + nx * z] = g;
                }
        }

        static int groundChecks;            // (the test harness's comparisons of the two ways made so far this game)

        /// <summary>(p232, Tune.GroundCoarse) The terrain's own height (the body's PQS: no buildings) under every column
        /// whose ground is not known (-1e4: no ray met anything, or none was cast), in the window's frame: read on a lattice
        /// of at most Tune.GroundLattice + 1 points a side over the columns' middles, and in straight lines between.</summary>
        void TerrainUnder(int nx, int nz, float h)
        {
            if (Body == null || Body.pqsController == null) return;
            int unknown = 0;
            for (int c = 0; c < nx * nz; c++) if (ground[c] < -1e3f) unknown++;
            if (unknown == 0) return;
            int step = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(nx, nz) / Mathf.Max(Tune.GroundLattice, 1f)));
            int lx = (nx - 1 + step - 1) / step + 1, lz = (nz - 1 + step - 1) / step + 1;
            var at = new float[lx * lz];
            for (int j = 0; j < lz; j++)
                for (int i = 0; i < lx; i++)
                {
                    float fx = Sim.Origin.x + (Mathf.Min(i * step, nx - 1) + 0.5f) * h, fz = Sim.Origin.z + (Mathf.Min(j * step, nz - 1) + 0.5f) * h;
                    Vector3d w = FrameToWorld(new Vector3(fx, 0f, fz));
                    double la = Body.GetLatitude(w), lo = Body.GetLongitude(w), a = Body.TerrainAltitude(la, lo, true);
                    at[i + lx * j] = ToFrame(Body.GetWorldSurfacePosition(la, lo, a)).y;
                }
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    int c = x + nx * z;
                    if (ground[c] > -1e3f) continue;
                    int i0 = Mathf.Min(x / step, lx - 1), j0 = Mathf.Min(z / step, lz - 1), i1 = Mathf.Min(i0 + 1, lx - 1), j1 = Mathf.Min(j0 + 1, lz - 1);
                    int x0 = Mathf.Min(i0 * step, nx - 1), x1 = Mathf.Min(i1 * step, nx - 1), z0 = Mathf.Min(j0 * step, nz - 1), z1 = Mathf.Min(j1 * step, nz - 1);
                    float tx = x1 > x0 ? (x - x0) / (float)(x1 - x0) : 0f, tz = z1 > z0 ? (z - z0) / (float)(z1 - z0) : 0f;
                    ground[c] = Mathf.Lerp(Mathf.Lerp(at[i0 + lx * j0], at[i1 + lx * j0], tx), Mathf.Lerp(at[i0 + lx * j1], at[i1 + lx * j1], tx), tz);
                }
        }

        /// <summary>(p163, Tune.GroundBatch) The same rays as GroundOneByOne, cast as one batch on the job system's threads
        /// (RaycastCommand: the nearest thing each meets, as Physics.Raycast), into the window's own ground. Under the test
        /// harness the first dozen are cast both ways and the two compared in the log.</summary>
        void GroundBatched(int nx, int nz, float h, float above, int x0, int z0, int x1, int z1)
        {
            int per = h < 4f ? 1 : 4, n = (x1 - x0 + 1) * (z1 - z0 + 1) * per;
            Vector3 down = -(Vector3)ey;
            // (as Physics.Raycast does by itself where the game has the physics follow every move of a transform at once)
            if (Physics.autoSyncTransforms) Physics.SyncTransforms();
            var watch = VolumetricExplosions.Lab.Chatty && groundChecks < 12 ? System.Diagnostics.Stopwatch.StartNew() : null;
            var rays = new Unity.Collections.NativeArray<RaycastCommand>(n, Unity.Collections.Allocator.TempJob,
                                                                        Unity.Collections.NativeArrayOptions.UninitializedMemory);
            var met = new Unity.Collections.NativeArray<RaycastHit>(n, Unity.Collections.Allocator.TempJob);   // (cleared: a ray that met nothing leaves its hit empty)
            try
            {
                int i = 0;
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                        for (int q = 0; q < per; q++)
                            rays[i++] = new RaycastCommand(GroundRayFrom(x, z, per == 1 ? -1 : q, h, above), down, above + 200f, 1 << 15, 1);
                RaycastCommand.ScheduleBatch(rays, met, 32).Complete();
                for (int z = z0, k = 0; z <= z1; z++)
                for (int x = x0; x <= x1; x++, k += per)
                {
                    int c = x + nx * z;
                    if (per == 1)
                    {
                        var r = met[k];
                        ground[c] = r.normal != Vector3.zero ? above - r.distance : -1e4f;
                        continue;
                    }
                    float a0 = 1e9f, a1 = 1e9f; int hits = 0;
                    for (int q = 0; q < 4; q++)
                    {
                        var r = met[k + q];
                        if (r.normal == Vector3.zero) continue;
                        float t = above - r.distance; hits++;
                        if (t < a0) { a1 = a0; a0 = t; } else if (t < a1) a1 = t;
                    }
                    ground[c] = hits == 0 ? -1e4f : hits == 1 ? a0 : a1;
                }
            }
            finally { rays.Dispose(); met.Dispose(); }
            if (watch == null) return;
            double batched = watch.Elapsed.TotalMilliseconds;
            var one = new float[nx * nz];
            watch.Reset(); watch.Start();
            GroundOneByOne(nx, nz, h, above, one, x0, z0, x1, z1);
            double single = watch.Elapsed.TotalMilliseconds;
            int differ = 0; float most = 0f;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = x + nx * z;
                    float d = Mathf.Abs(one[c] - ground[c]);
                    if (d > 0.01f) { differ++; most = Mathf.Max(most, d); }
                }
            groundChecks++;
            Debug.Log("[SmokeLab] ground scan of a " + h.ToString("0.##") + " m window: " + n + " rays in " + batched.ToString("F1")
                      + " ms as one batch, " + single.ToString("F1") + " ms one by one; columns that differ " + differ
                      + (differ > 0 ? " (by up to " + most.ToString("F2") + " m)" : ""));
        }

        public bool HasGround { get { return ground != null; } }
        /// <summary>(p232) How high over its floor a window that has moved still looks at its ground (40 m until then; a
        /// coarse window's ground matters as far up as a few of its cells).</summary>
        float KeepGroundUnder => Tune.GroundCoarse > 0.5f ? Mathf.Max(40f, 4f * Sim.H) : 40f;
        readonly List<Transform> vents = new List<Transform>();

        /// <summary>For the test log: the ground found under the window (window metres) and how many cells it made solid.</summary>
        public string GroundNote()
        {
            if (ground == null) return "ground not scanned";
            float lo = float.MaxValue, hi = float.MinValue; int missed = 0, n = 0;
            foreach (float g in ground) { if (g < -1e3f) { missed++; continue; } lo = Mathf.Min(lo, g - Sim.Origin.y); hi = Mathf.Max(hi, g - Sim.Origin.y); }
            if (solid != null) foreach (byte b in solid) if (b != 0) n++;
            int mid = Sim.Nx / 2 + Sim.Nx * (Sim.Nz / 2);
            // (a few solid cells only: say where, in the window's metres, and how high, for finding what they are)
            string where = "";
            if (solid != null && n > 0 && n <= 40)
                for (int z = 0; z < Sim.Nz; z++)
                    for (int x = 0; x < Sim.Nx; x++)
                    {
                        int top = 0;
                        for (int y = 0; y < Sim.Ny; y++) if (solid[x + Sim.Nx * (y + Sim.Ny * z)] != 0) top = y + 1;
                        if (top > 0) where += " [" + ((x + 0.5f) * Sim.H).ToString("F0") + ", " + ((z + 0.5f) * Sim.H).ToString("F0") + ": " + (top * Sim.H).ToString("F0") + " m]";
                    }
            return "ground " + lo.ToString("F1") + " to " + hi.ToString("F1") + " m above the window's floor (" + (ground[mid] - Sim.Origin.y).ToString("F1") + " at its middle), "
                   + n + " solid cells of " + (Sim.Nx * Sim.Ny * Sim.Nz) + (where.Length > 0 ? " in columns" + where : "") + (missed > 0 ? ", " + missed + " columns found no ground" : "");
        }

        /// <summary>Height of the ground under a point of the window, in the window's metres (its floor if not scanned).</summary>
        public float GroundAt(float wx, float wz)
        {
            float floor = Sim.FloorY - Sim.Origin.y;
            if (ground == null) return floor;
            int x = Mathf.Clamp((int)(wx / Sim.H), 0, Sim.Nx - 1), z = Mathf.Clamp((int)(wz / Sim.H), 0, Sim.Nz - 1);
            float g = ground[x + Sim.Nx * z];
            return g < -1e3f ? floor : Mathf.Max(g - Sim.Origin.y, floor);
        }

        /// <summary>
        /// Height of the lowest ground within a radius of a point, in the window's metres: the ground a building stands
        /// on, where the ground at the point itself is the building's roof (rays from above stop at it).
        /// </summary>
        float GroundLow(float wx, float wz, float radius)
        {
            float floor = Sim.FloorY - Sim.Origin.y;
            if (ground == null) return floor;
            float h = Sim.H, best = 1e9f;
            int r = Mathf.CeilToInt(radius / h), cx = (int)(wx / h), cz = (int)(wz / h);
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dz * dz > r * r) continue;
                    float g = ground[Mathf.Clamp(cx + dx, 0, Sim.Nx - 1) + Sim.Nx * Mathf.Clamp(cz + dz, 0, Sim.Nz - 1)];
                    if (g > -1e3f) best = Mathf.Min(best, g - Sim.Origin.y);
                }
            return best > 1e8f ? floor : Mathf.Max(best, floor);
        }

        /// <summary>
        /// Height of the highest ground within a radius of a point, in the window's metres: where something that wide
        /// comes down. (A launch pad has a flame pit a few metres across under the vehicle; a jet wider than the pit
        /// lands on the deck round it, and a source put down in the pit would be inside solid cells.)
        /// </summary>
        /// <summary>(p164b) Where a trench end's jet starts: at the foot of the pad's mound, in front of the vent (the window's
        /// metres; d its way out), over the ground under its cone from there on, not over the mound behind it.</summary>
        Vector3 VentMouth(Vector3 p, Vector3 d, float r)
        {
            float h = Sim.H, step = 0.5f * h;
            Vector3 f = new Vector3(d.x, 0f, d.z), side;
            if (f.sqrMagnitude < 1e-6f) { p.y = GroundTop(p.x, p.z, r) + 0.9f * r; return p; }
            f.Normalize(); side = new Vector3(-f.z, 0f, f.x);
            float reach = 3f * r + 2f * h, low = 1e9f;
            for (float s = 0f; s <= reach; s += step) low = Mathf.Min(low, GroundTop(p.x + f.x * s, p.z + f.z * s, 0f));
            float s0 = 0f;
            for (float s = 0f; s <= reach; s += step)
                if (GroundTop(p.x + f.x * s, p.z + f.z * s, 0f) <= low + 0.5f * h) { s0 = s; break; }
            p.x += f.x * s0; p.z += f.z * s0;
            float top = low;
            for (float s = 0f; s <= 3f * r; s += step)
                for (float q = -r; q <= r + 1e-3f; q += step)
                    top = Mathf.Max(top, GroundTop(p.x + f.x * s + side.x * q, p.z + f.z * s + side.z * q, 0f));
            p.y = top + 0.9f * r;
            return p;
        }

        /// <summary>(session 624) Whether the ground under a point of the window is the sea's surface.</summary>
        bool SeaUnder(float wx, float wz)
        {
            return wetCol != null && wetCol[Mathf.Clamp((int)(wx / Sim.H), 0, Sim.Nx - 1) + Sim.Nx * Mathf.Clamp((int)(wz / Sim.H), 0, Sim.Nz - 1)];
        }

        float GroundTop(float wx, float wz, float radius)
        {
            float floor = Sim.FloorY - Sim.Origin.y;
            if (ground == null) return floor;
            float h = Sim.H, best = floor;
            int r = Mathf.CeilToInt(radius / h), cx = (int)(wx / h), cz = (int)(wz / h);
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dz * dz > r * r) continue;
                    float g = ground[Mathf.Clamp(cx + dx, 0, Sim.Nx - 1) + Sim.Nx * Mathf.Clamp(cz + dz, 0, Sim.Nz - 1)];
                    if (g > -1e3f) best = Mathf.Max(best, g - Sim.Origin.y);
                }
            return best;
        }

        /// <summary>Move the window (whole cells) so that a world point keeps its place in it: the middle across, the
        /// upper part in height, so that most of the window is below and behind a climbing rocket.</summary>
        public void Follow(Vector3d world, bool vertical = true)
        {
            Vector3 s = Size;
            float lo = vertical ? 0.55f * s.y : -1e9f, hi = vertical ? 0.18f * s.y : -1e9f;
            var sh = Sim.Follow(ToFrame(world), new Vector3(0.32f * s.x, lo, 0.32f * s.z), new Vector3(0.32f * s.x, hi, 0.32f * s.z));
            MovedNow += sh;
            Light.Shift(sh);
            Light.GroundY = Sim.FloorY - Sim.Origin.y;
            if (ground != null && sh != Vector3Int.zero)
            {
                // the ground has moved under the window: look again while it is near, forget it once the window has climbed away
                // ((p256, Tune.GroundKeep) moved up or down only, a launch's follower climbing with its rocket: over the same
                // ground, its solid cells laid again from it)
                if (Sim.Origin.y - Sim.FloorY < KeepGroundUnder) { if (Tune.GroundKeep > 0.5f && sh.x == 0 && sh.z == 0) Resolid(); else ScanGround(false); }
                else { ground = null; solid = null; wetCol = null; askX0 = int.MaxValue; Sim.SetSolid(null); }
            }
        }

        /// <summary>
        /// (p154) Follow a point of its frame (its axes and place: ToFrame's) with margins of its own, in metres from the low and
        /// high faces (a nuclear cloud's windows keep its top in their upper part: Flight.FollowNukes, returns whether it moved).
        /// </summary>
        public bool FollowFrame(Vector3 framePoint, Vector3 lo, Vector3 hi)
        {
            var sh = Sim.Follow(framePoint, lo, hi);
            if (sh == Vector3Int.zero) return false;
            MovedNow += sh;
            Light.Shift(sh);
            Light.GroundY = Sim.FloorY - Sim.Origin.y;
            if (ground != null)
            {
                if (Sim.Origin.y - Sim.FloorY < KeepGroundUnder) { if (Tune.GroundKeep > 0.5f && sh.x == 0 && sh.z == 0) Resolid(); else ScanGround(false); }
                else { ground = null; solid = null; wetCol = null; askX0 = int.MaxValue; Sim.SetSolid(null); }
            }
            return true;
        }

        /// <summary>Whether Follow would move the window for this world point now (p83: Flight.PartOuters asks it of an
        /// outer window the follower shares with the standing window). Follow's margins: 0.32 of the box from each side
        /// across, 0.18 of it over the point and 0.55 under it, and never below the floor (FluidSim.Follow).</summary>
        public bool WouldFollow(Vector3d world)
        {
            Vector3 s = Size, rel = ToFrame(world) - Sim.Origin;
            if (rel.x < 0.32f * s.x || rel.x > s.x - 0.32f * s.x || rel.z < 0.32f * s.z || rel.z > s.z - 0.32f * s.z) return true;
            if (rel.y > s.y - 0.18f * s.y) return true;
            return rel.y < 0.55f * s.y && Mathf.RoundToInt((Sim.Origin.y - Sim.FloorY) / Sim.H) > 0;
        }

        /// <summary>
        /// Exhaust meeting a pad's water, by its energy balance. One kg of exhaust (holding <paramref name="vapour"/> kg of
        /// water vapour already) brings heat worth <paramref name="heat"/> kelvin of one kg of gas, is mixed into
        /// <paramref name="dilution"/> kg of gas in all, and meets <paramref name="water"/> kg of water. Water boils off (2,488 K
        /// of one kg of gas for each kg, the solver's own latent heat) until it is gone or the mixture is saturated at
        /// the temperature the remaining heat gives it. Returns that temperature excess; <paramref name="gone"/> is the kg
        /// boiled off. A real pad's 3 to 5 kg of water per kg of exhaust leaves a saturated fog at about 60 C,
        /// which is why a launch cloud is white at once and towers as it mixes with air.
        /// </summary>
        float Quench(float heat, float vapour, float water, float dilution, out float gone)
        {
            // (water that takes up heat and runs off: 4.17 times a kg of gas for each kg, and it leaves with what it took)
            float sink = 4.17f * Tune.PadWaterHeat;
            float lo = 0f, hi = water;
            for (int i = 0; i < 24; i++)
            {
                float x = 0.5f * (lo + hi);
                float tc = Sim.TAmb + (heat - 2488f * x) / (dilution + sink) - 273.15f;
                float es = 610.94f * Mathf.Exp(17.625f * tc / (tc + 243.04f));
                float holds = es < 0.95f * Sim.Pres ? dilution * 0.622f * es / (Sim.Pres - es) : float.PositiveInfinity;   // kg of vapour the mixture can hold
                if (vapour + x > holds) hi = x; else lo = x;
            }
            gone = lo;
            return Mathf.Clamp((heat - 2488f * gone) / (dilution + sink), 0f, 1900f);
        }

        /// <summary>
        /// This frame's engines and blasts as the solver's sources.
        /// A rocket jet leaves the nozzle at 2 to 3 km/s, far beyond what a grid of metre cells can carry, so it is handed
        /// to the solver further down, where it has mixed with enough air to have slowed (Ricou and Spalding's entrainment
        /// law for the distance; momentum is kept, so speed falls as mass grows). Nearer the nozzle than that it is the
        /// analytic luminous core. Where the ground is closer than the hand-over point the jet is handed over as the
        /// wall jet it becomes: a thin disc on the ground, spreading outwards from where the jet lands.
        /// </summary>
        /// <summary>How far behind its nozzle a jet has drawn in D times its own mass of air (p94). Still: D/K, Ricou and
        /// Spalding's (0.32 = 4 alpha). In a stream going its own way at V, the jet drawing air in by its excess speed
        /// over the stream (Vx/D at dilution D) and passing through the hand-over plane at V + Vx/D: further
        /// (research/01_plume_physics.md 4.4b). The same as still air at V = 0, and D/K at D = 1 either way.</summary>
        static float JetReach(float D, float flyV, float exV, float dE, float rhoAmb, float rhoExit)
        {
            double K = 0.32 * Math.Sqrt(rhoAmb / rhoExit) / dE, ve = flyV + exV;
            if (flyV < 1e-3 * ve) return (float)(D / K);
            double x = 2.0 * Math.Sqrt(ve) * (Math.Pow(flyV * (double)D + exV, 1.5) - Math.Pow(ve, 1.5)) / (3.0 * flyV * K * exV);
            return (float)(x + 1.0 / K);
        }

        /// <summary>
        /// (p154) A nuclear explosion's sources in its own window (SetSources, n.Owner), from emitter <paramref name="ne"/> on;
        /// returns the next free one. In its burst (NukeBurst.BurstTime) the heat that lifts its cloud is laid as gas made in two
        /// balls (NukeBurst.Work): the fireball, as large as it grows (Rf), of air thousands of kelvin hot that glows and loses
        /// its heat as a stirred black sphere does (SetSources' ballR), carrying the bomb's debris (white) and the brown of the
        /// nitrogen oxides its heat makes of the air (as dust, tinted: Flight.TickNukes), and on the ground the earth of its
        /// crater; and round it the warm air its front leaves behind, laid first, so that where the two meet the fireball's state
        /// is the one left. Then, while its cloud rises, the dust its afterwinds draw in over the ground to the foot of the
        /// cloud: added to the air in a disc on the ground under it (its wind left alone), for those winds to carry up as its
        /// stem, most of it in its first Tune.NukeStemTime seconds.
        /// </summary>
        int LayNuke(NukeBurst n, int ne, bool burst, bool stem, bool skirt)
        {
            float h = Sim.H, bt = n.BurstTime;
            Vector3 c = ToWin(n.World);
            float floor = Sim.Ground ? Sim.FloorY - Sim.Origin.y : -1e9f;
            float gy = n.GroundKnown ? Mathf.Max(ToWin(n.GroundWorld).y, floor) : floor;
            if (burst && n.Age <= bt && ne <= 6)
            {
                float rf = n.Rf, Ref = Mathf.Max(0.45f * rf, 1.5f * h), Res = Mathf.Max(Tune.NukeShellIn * n.Rs, 2f * h);
                // (the fireball's own room is in the warm ball's too, and what that makes there is made at the fireball's state:
                // that much less laid as the fireball's own)
                float overlap = Mathf.Pow(Mathf.Clamp01(Ref / Res), 3f);
                float ballV = Mathf.Max(n.BallVolume - overlap * n.ShellVolume, 0.3f * n.BallVolume);
                Vector3 cs = new Vector3(c.x, Mathf.Max(c.y, gy + Res), c.z), cf = new Vector3(c.x, Mathf.Max(c.y, gy + Ref), c.z);
                if (Inside(cs, 0f) && n.ShellVolume > 0f)
                {
                    var e = emitters[ne++];
                    e.Pos = cs; e.Dir = Vector3.up; e.Radius = Res; e.Length = 0f; e.Speed = 0f; e.Spread = 0f; e.Rate = 90f;
                    e.Volume = n.ShellVolume / bt / (4f / 3f * Mathf.PI * Res * Res * Res * 0.75f);
                    // (p154b, Tune.NukeShellBrown: the oxides the front makes of the air it heats, as brown dust)
                    e.T = Tune.NukeShellT; e.Fuel = 0f; e.Prod = 0f; e.Vapor = 0f; e.Soot = 0f; e.White = 0f; e.Water = 0f; e.Dust = Mathf.Max(Tune.NukeShellBrown, 0f);
                    e.VNoise = 0f; e.SNoise = 0.3f; e.NFreq = 2.25f / Res; e.NRate = 8f * Mathf.Sqrt(9f / Res);
                    Sim.Emitters.Add(e);
                }
                if (Inside(cf, 0f))
                {
                    var e = emitters[ne++];
                    e.Pos = cf; e.Dir = Vector3.up; e.Radius = Ref; e.Length = 0f; e.Speed = 0f; e.Spread = 0f; e.Rate = 90f;
                    e.Volume = ballV / bt / (4f / 3f * Mathf.PI * Ref * Ref * Ref * 0.75f);
                    e.T = Tune.NukeT; e.Fuel = 0f; e.Prod = 1f; e.Vapor = 0f; e.Soot = 0f; e.White = Tune.NukeWhite; e.Water = 0f;
                    e.Dust = Tune.NukeBrown + Tune.NukeDust * n.Couple * n.Dirt * (n.Water ? 0f : 1f);
                    e.VNoise = 40f * Mathf.Sqrt(Ref / 9f) * Mathf.Clamp01((Ref / (2.25f * h) - 1.5f) / 2.5f); e.SNoise = 0.5f; e.NFreq = 2.25f / Ref; e.NRate = 8f * Mathf.Sqrt(9f / Ref);
                    Sim.Emitters.Add(e);
                }
            }
            float stemFor = 4f * Mathf.Max(Tune.NukeStemTime, 1f);
            if (stem && n.Dirt > 0.05f && !n.Water && n.GroundKnown && Sim.Ground && n.Age > 0.5f * bt && n.Age < stemFor && Tune.NukeStem > 0f && ne <= 7)
            {
                Vector3 g = ToWin(n.GroundWorld);
                float Rd = Mathf.Clamp(Tune.NukeStemWide * n.Rf, 3f * h, 0.3f * Mathf.Min(Size.x, Size.z)), thick = 2f * h;
                g.y = Mathf.Ceil(Mathf.Max(gy, floor) / h - 0.01f) * h;
                if (Inside(new Vector3(g.x, g.y + h, g.z), 0f))
                {
                    var e = emitters[ne++];
                    // (kg a second: Tune.NukeStem tonnes a kiloton in all, as dirt has it, falling off as e^(-t/NukeStemTime))
                    float tau = Mathf.Max(Tune.NukeStemTime, 1f), kgs = 1000f * Tune.NukeStem * n.Kt * n.Dirt / tau * Mathf.Exp(-n.Age / tau);
                    float part = 0.6f * Mathf.PI * Rd * Rd * thick;
                    e.Pos = g; e.Dir = Vector3.up; e.Radius = Rd; e.Length = -thick; e.Speed = -1e6f; e.Spread = -1f; e.Rate = 0f; e.Volume = 0f;
                    e.T = 0f; e.Fuel = 0f; e.Prod = 0f; e.Vapor = 0f; e.Soot = 0f; e.White = 0f; e.Water = 0f;
                    e.Dust = 1000f * kgs / (Sim.RhoAmb * part);         // g/kg a second (react.comp, a spread under -0.5)
                    e.VNoise = 0f; e.SNoise = 0.8f; e.NFreq = 1f / thick; e.NRate = 1f;
                    Sim.Emitters.Add(e);
                }
            }
            // Its skirt: the dust its front lifts as it sweeps out along the ground (the old engine's NukeSkirt patch), Tune.NukeSkirt
            // tonnes a kiloton over its first Tune.NukeSkirtTime seconds, in a disc on the ground that grows with the front
            // (Tune.NukeSkirtSpeed m/s from the fireball's edge) out to as far as the front still lifts it, the air's wind left
            // alone: its own outflow and then the afterwinds, drawn in to the foot of the stem, carry it. As much on each square
            // metre in every window (its thickness is Tune.NukeSkirtCells of the window's cells: p154 two). (p154b, Tune.NukeSkirtDirt)
            // As much as its dirt: a burst five fireball radii up and more lifts none (session 250's 1.5 kt 1 km up laid a slab of it).
            if (skirt && ne <= 7 && n.GroundKnown && !n.Water)
            {
                Vector3 g = ToWin(n.GroundWorld);
                float Rk = Mathf.Max(Mathf.Min(n.Rf + Tune.NukeSkirtSpeed * n.Age, n.SkirtReach), 3f * h), thick = Mathf.Max(Tune.NukeSkirtCells, 1f) * h;
                g.y = Mathf.Ceil(Mathf.Max(gy, floor) / h - 0.01f) * h;
                var e = emitters[ne++];
                float kgs = 1000f * Tune.NukeSkirt * n.Kt * (Tune.NukeSkirtDirt > 0.5f ? n.Dirt : 1f) / Mathf.Max(Tune.NukeSkirtTime, 0.1f), part = 0.6f * Mathf.PI * Rk * Rk * thick;
                e.Pos = g; e.Dir = Vector3.up; e.Radius = Rk; e.Length = -thick; e.Speed = -1e6f; e.Spread = -1f; e.Rate = 0f; e.Volume = 0f;
                e.T = 0f; e.Fuel = 0f; e.Prod = 0f; e.Vapor = 0f; e.Soot = 0f; e.White = 0f; e.Water = 0f;
                e.Dust = 1000f * kgs / (Sim.RhoAmb * part);
                e.VNoise = 0f; e.SNoise = 0.8f; e.NFreq = 1f / Mathf.Max(thick, 0.25f * Rk / 8f); e.NRate = 1f;
                Sim.Emitters.Add(e);
            }
            return ne;
        }

        /// <summary>
        /// ((0.14.4), 2026-12-28, Tune.WindDust) What the wind lifts off the ground under this window, where that is sand or dust
        /// (react.comp, uRaise): by its pull on the ground (the wind's speed at half a cell over it, in the way a wind falls off towards
        /// ground two millimetres rough), White's rule for the sand it sets going and so much fine dust to the kilogram of sand gone a
        /// metre. It takes a wind of 0.22 m/s by its pull on Kerbin, and the more the thinner the air and the heavier the world. A
        /// crash's outflow, the draught into the foot of its column, an engine thirty metres over a desert: all of it one rule.
        /// The weather's own wind raises nothing here (it would fill the window to its walls): only what blows half as hard again.
        /// </summary>
        Vector4 Loosened()
        {
            // ((session 624) and off the sea its spray, by the same rule: x under 0, Tune.SeaSpume)
            float loose = !(Tune.LooseGround > 0.5f && Tune.WindDust > 0f) || OnPad || Paved && !AtSea ? 0f : AtSea ? 100f * Tune.SeaSpume : SmokeFlight.HostLoose.x;
            if (loose <= 0f) return Vector4.zero;
            float pull = 0.4f / Mathf.Log(Mathf.Max(0.5f * Sim.H, 0.1f) / 0.002f), g = Mathf.Max(Sim.Grav, 0.5f);
            float least = 0.22f * Mathf.Sqrt(g / 9.81f * 1.2f / Mathf.Max(Sim.RhoAmb, 1e-3f)) / pull;
            float weather = new Vector2(Sim.WindAmb.x, Sim.WindAmb.z).magnitude;
            if (AtSea) least = Tune.SeaSpumeFrom;
            return new Vector4((AtSea ? -1000f : 1000f) * Tune.WindDust * (loose / 100f) * 2.61f / g * pull * pull * pull / (Sim.H / Sim.R), Mathf.Max(least, 1.5f * weather + 1f), Tune.WindDustMost * Mathf.Max(Sim.Thin, 1f), 0.35f);
        }

        /// <summary>(p246) The blast whose burst this window's coming step lays as its own, and the seconds of it laid (Flight adds them to
        /// its books when the window steps).</summary>
        public Blast BurstOf;
        public float BurstSecs;

        static readonly List<Blast> claims = new List<Blast>();
        static bool Bursting(Blast b) { return b.Age <= b.BurstTime + 0.1f; }
        static readonly Comparison<Blast> ByClaim = (x, y) =>
        {
            bool a = Bursting(x), b = Bursting(y);
            if (a != b) return a ? -1 : 1;
            int c = y.Mass.CompareTo(x.Mass);
            return c != 0 ? c : y.Age.CompareTo(x.Age);
        };
        public void SetSources(List<Jet> jets, List<Blast> blasts, float dt, List<Thump> thumps = null, List<NukeBurst> nukes = null, List<Spout> spouts = null)
        {
            BurstOf = null; BurstSecs = 0f;
            Sim.Emitters.Clear(); Sim.StirYoung = 0f; Light.Plumes.Clear();
            for (int i = 0; i < emitters.Count; i++) { emitters[i].Fan = 0f; emitters[i].Grad = 0f; emitters[i].Rag = 0f; }   // (p166: only a trench end's jet is a fan; p169e: a sea blast's fountain alone grows its push along it)
            Sim.SgsGain = Tune.SgsGain; Sim.Moist = Tune.Moist; FluidSim.Budget = Tune.Budget > 0.5f; FluidSim.RoundSmoke = Tune.SmokeRound > 0.5f; FluidSim.RoundShare = Tune.RoundShare > 0.5f; FluidSim.RoundWind = Tune.WindRound > 0.5f; FluidSim.HoldBack = Tune.HoldBack > 0.5f; FluidSim.HoldSigned = Tune.HoldSigned > 0.5f; FluidSim.HoldOpen = Tune.HoldOpen > 0.5f; FluidSim.MadeRoom = Tune.MadeRoom > 0.5f; FluidSim.MacEdge = Tune.MacEdge > 0.5f; FluidSim.VCycles = Mathf.Max(1, Mathf.RoundToInt(Tune.VCycles));
            FluidSim.Pieces = Math.Max(1, (int)Math.Round(Tune.TracePieces)); FluidSim.Mac = Tune.Mac > 0.5f;
            FluidSim.SgsBlur = Math.Max(0, (int)Math.Round(Tune.SgsBlur)); FluidSim.SgsCap = Tune.SgsCap; FluidSim.SgsStay = Tune.SgsStay > 0.5f; FluidSim.JoinFade = Tune.SgsJoinFade;
            Sim.Seg = Tune.OwnGas; Sim.Cons = Tune.Conserve > 0.5f; Sim.SootOx = Tune.SootOx; Sim.Cool = Tune.Cool; Sim.CoolNet = Tune.CoolNet;
            Sim.SegAir = Tune.FlameAir; Sim.Rad = Tune.FlameRad; Sim.SootOxOwn = Tune.SootOxFlame; Sim.Clump = Tune.SootSheets;
            Light.HazeCut = Tune.HazeCut; Sim.OutFar = Tune.OutFar; Sim.Impose = Tune.Impose > 0.5f; Sim.TopLid = Tune.TopLid > 0.5f || (NukeOf != null && Tune.NukeLid > 0.5f); Sim.Ghost = Tune.Ghost > 0.5f; Sim.Visc = Tune.Visc; Sim.GhostV = Tune.GhostV > 0.5f; Sim.FarFaces = Tune.FarFaces > 0.5f;
            Sim.MarginUp = Mathf.Max(0, Mathf.RoundToInt(Tune.TakeMarginUp)); Sim.MarginOut = Tune.TakeMarginOut; FluidSim.TakeWind = Tune.TakeWind > 0.5f;
            Sim.Inlet = Tune.InletLoss > 0.5f; Sim.Fresh = Tune.FreshAir > 0.5f; Sim.ByMass = Tune.WindByMass > 0.5f; Sim.MassMix = Tune.WindMixByMass > 0.5f; Sim.ImposeSide = Tune.ImposeSide > 0.5f; Sim.ImposeUp = Tune.ImposeUp > 0.5f && !(NukeOf != null && Tune.NukeImposeUp < 0.5f); Sim.TopStill = NukeOf != null && Tune.NukeTopStill > 0.5f; Sim.ImposeSoft = Tune.ImposeSoft; Sim.OutPres = Tune.OuterPressure; Sim.OutTotal = Tune.FaceTotal > 0.5f; Sim.JetRamp = Tune.JetRamp > 0.5f;
            Sim.MixTime = Fire && Tune.FireMixTime > 0f ? Tune.FireMixTime : Tune.MixTime;
            Sim.SolidFill = Tune.SolidFill > 0.5f; Sim.PoolLie = Tune.PoolLie > 0.5f;
            Sim.DustFall = Tune.DustFall * Sim.Thin; Sim.DustHang = Tune.DustHang * Sim.Thin;
            Sim.Raise = Loosened();
            Sim.DropFall = SeaRain ? Mathf.Max(Tune.SeaDropFall, 0f) : 0f; Sim.DropHang = Mathf.Max(Tune.SeaDropHang, 0f);       // (p169e)
            // (2026-12-29: and what a blast at sea's flying drops shed, by its own figures, while it hangs and for a minute after)
            if (MistLeft > 0f) { MistLeft -= dt; if (!SeaRain) { Sim.DropFall = Mathf.Max(Tune.SeaMistFall, 0f); Sim.DropHang = Mathf.Max(Tune.SeaMistHang, 0f); } }
            Sim.SprayGrey = new Vector4(0f, SeaRain ? Mathf.Clamp01(Tune.SeaSootWash) : 0f, 0f, 0f);       // (p169e, since session 298: SetSpray sets x, z and w)
            Sim.SprayBillow = new Vector4(0f, 0f, 1f, 0.08f);                                                // (since session 300: SetSpray sets it)
            Sim.SpraySpread = new Vector4(0f, 0f, 1f, 0f);                                                   // (since session 301: SetSpray sets it)
            Sim.Cheb = Tune.ChebSweeps > 0.5f;
            Sim.FuelW = Tune.FuelWeight;
            // (p108: in the windows that are not a fire's finer ones, only what is missing, Tune.MixElse)
            bool mixElse = Tune.MixElse > 0f && Tune.MixWhere > 0.5f && Tune.MixWhere < 1.5f && !Fire && (Tune.MixElseBlast < 0.5f || ForBlast || FireOuter || PadMix);      // (p113, p146b, p164c)
            Sim.Mix = Tune.MixWhere > 1.5f || (Tune.MixWhere > 0.5f && Fire) || mixElse ? Tune.Mix : 0f;
            Sim.MixSmoke = Tune.MixSmoke; Sim.LumpStrain = Tune.LumpStrain;
            Sim.MixWind = Tune.MixWind; Sim.MixTau = Tune.MixTau; Sim.MixSeen = mixElse ? Tune.MixElse : Tune.MixSeen;
            Sim.Lean = Tune.LeanCarry > 0.5f;
            FluidSim.LeanHeat = Tune.LeanHeat; FluidSim.LeanVap = Tune.LeanVapour; FluidSim.LeanNear = Tune.LeanNear > 0.5f;
            Sim.BrCap = Tune.SmallFireCap > 0f ? Tune.SmallFireCap : 1500f;          // (p104)
            Sim.BrCold = Mathf.Max(Tune.VapourColdest, 0f);                          // (p169)
            Sim.OwnNear = Tune.OwnNearSim; Sim.OwnTrue = Tune.OwnTrueSim;            // (p105)
            Sim.Oxy = Body != null && Body.atmosphere && !Body.atmosphereContainsOxygen ? 0f : 1f;
            Light.Albedo[1] = Tune.WhiteAlbedo;
            int ne = 0, np = 0;
            foreach (var x in emitters) x.Carry = Vector3.zero;        // (p126: only a blast's burst carries a speed, set below)
            float h = Sim.H;
            // (how sooty what burns in this window burns: its blasts' own, by their propellant; kerosene's where it has none)
            float sootKg = 0f, allKg = 0f;
            foreach (var b in blasts) if (Burns(b)) { sootKg += b.Sooty * b.Mass; allKg += b.Mass; }
            Sim.SootYield = Tune.FireSoot * (allKg > 0f ? sootKg / allKg : 1f);
            // (p271, Tune.LumpsYoung: how often the lumps start afresh, by the age of the fire that has burnt here longest)
            Sim.TcSpan = FluidSim.TcPeriod; Sim.BlastNest = ForBlast;
            if (Tune.LumpsYoung > 0f)
            {
                float oldest = -1f;
                foreach (var b in blasts) if (b.Age < 30f && Burns(b)) oldest = Mathf.Max(oldest, b.Age);
                if (oldest >= 0f) Sim.TcSpan = Mathf.Clamp(Tune.LumpsYoung * oldest, 0.12f, FluidSim.TcPeriod);
                for (var o = Sim.Outer; o != null && o.BlastNest; o = o.Outer) { o.TcAsked = Sim.TcSpan; o.TcAskedAt = Time.time; }
            }
            // (p137b, Tune.OwnBurnt and FireballStir: in a blast's windows, its fireball's gas as a stirred, sooty ball's,
            // for an explosive's blast, Bang over a half, in its first half minute; the largest such fireball the window holds)
            float ballR = 0f;
            foreach (var b in blasts)
                // ((0.14.4) and for a fire that has burnt all it brought with it, in air that holds no oxygen: Blast.OwnAir. It goes by the
                // gas's density too, so in thin air such a ball is out in a second: kept behind its own soot it stood hot for five on Duna.)
                if ((b.Bang > 0.5f || b.OwnAir) && b.Age < b.BurstTime + 30f && (Burns(b) || (ForBlast && Inside(ToWin(b.World), 0f))))
                    ballR = Mathf.Max(ballR, 0.5f * b.FireballDiameter);
            // (p154) A nuclear explosion's windows: its fireball's air glows and loses its heat as a stirred black sphere does, as
            // an explosive's fireball's (above), for its first minute; and clear air in them loses none of itself (Tune.NukeCool:
            // air, however hot, gives off next to nothing; the general rate, 55 K/s at 1,000 K, is a fire's smoke's, and took the
            // heat of the warm ball round the fireball, which its cloud rises on, in some tens of seconds).
            if (NukeOf != null)
            {
                Sim.Cool = Tune.NukeCool;
                if (NukeOf.Age < 60f) ballR = Mathf.Max(ballR, NukeOf.Rf);
            }
            Sim.OwnBurnt = ballR > 0f ? Mathf.Clamp01(Tune.OwnBurnt) : 0f;
            Sim.BallR = ballR > 0f && Tune.FireballStir > 0f ? ballR / Tune.FireballStir : 0f;
            // ((session 613) Three places for pool fires, and up to five while there are bursts: those first, and of each the largest first. In
            // the order they came, the pool fires of a rocket's first small parts to go held all three, and nothing was laid of its tanks' burst.)
            claims.Clear(); int bursts = 0;
            foreach (var b in blasts) if (b.Owner == this || Lent(b)) { claims.Add(b); if (Bursting(b)) bursts++; }
            if (claims.Count > 1) claims.Sort(ByClaim);
            int places = Mathf.Clamp(bursts, 3, 5);
            foreach (var b in claims)
            {
                // ((NestShare, session 384) and a blast of a window of another frame that this one is drawn in front of where
                // they meet (Lent): its burst and its pool fire where they reach into this one, at the place its own window lays
                // them. That window takes this one's smoke where this one is drawn (Flight), and what it laid there itself
                // with it.)
                if (ne >= places) continue;
                Window o = b.Owner;                                   // (the window that lays it as its own)
                // (p246, Tune.BurstShare) The burst laid for the part of this window's coming step that falls within it: the step
                // ends at the blast's age now and is as long as the window is owed (at most its longest step), and the burst's gas
                // goes in at its rate for so much of the step as lies between the burst's start and BurstTime. It was laid whole in
                // every frame that ended no later than BurstTime, and not at all in the frame across it, so that how much of it
                // went in went by the frame rate (session 564).
                float span = Mathf.Max(Mathf.Min(Owed, LongestStep), 1e-4f) * (TimeWarp.WarpMode == TimeWarp.Modes.HIGH && TimeWarp.CurrentRate > 1.5f ? TimeWarp.CurrentRate : 1f);
                bool shared = Tune.BurstShare > 0.5f;
                float burstShare = shared ? Mathf.Clamp01((Mathf.Min(b.Age, b.BurstTime) - Mathf.Max(b.Age - span, 0f)) / span) : 1f;
                if (shared ? b.Age - span < b.BurstTime && burstShare <= 0f : false) continue;      // (a step before the burst began)
                if (shared ? b.Age - span >= b.BurstTime : b.Age > b.BurstTime)
                {
                    // Afterwards: spilt fuel burning on the ground under it, as a pool fire. Fuel vapour leaves the
                    // ground at a pool's own rate and burns where air reaches it; the flame and its black smoke feed
                    // the foot of the column for a minute, as after every pad explosion with kerosene on board.
                    float left = 1f - (b.Age - b.BurstTime) / Blast.PoolTime;
                    if (Tune.PoolFire <= 0f || b.Solid || b.Sooty < 0.15f || b.Bang > 0.5f || b.OwnAir || !Sim.Ground || left <= 0f) continue;      // (hydrogen, monopropellant and explosive leave no pool burning)
                    Vector3 g = o.ToWin(b.World);
                    float Rp = Mathf.Max(Tune.PoolFire * b.PoolRadius, 1.5f * h), th = Mathf.Max(h, 3f);
                    // (on the highest ground within some metres, as a jet lands on the deck round a pad's flame pit and not in it:
                    // since a blast's window stands on the lowest ground under it, the ground under the wreck's very middle
                    // can be the bottom of that pit, and a pool laid there is inside the deck: no fire at all, ksp/build/run_s52)
                    // (only where the window stands on the lowest ground, Tune.BlastSink: otherwise its floor is the wreck's own
                    // ground, and the ground under the wreck's middle is that floor, as it was in every flight before)
                    g.y = Tune.BlastSink > 0.5f ? o.GroundTop(g.x, g.z, Mathf.Clamp(0.6f * Rp, 2f * o.Sim.H, 10f)) : o.GroundAt(g.x, g.z);
                    if (!o.Inside(g, 0f)) continue;
                    if (o != this)
                    {
                        // (lent: where its own window lays it, on this window's ground, if it reaches into this window)
                        g = ToWin(o.FrameToWorld(g + o.Sim.Origin));
                        if (!Inside(g, Rp)) continue;
                        g.y = Tune.BlastSink > 0.5f ? GroundTop(g.x, g.z, Mathf.Clamp(0.6f * Rp, 2f * h, 10f)) : GroundAt(g.x, g.z);
                    }
                    var f = emitters[ne++];
                    float supply = 0.05f / (0.6f * th) * Mathf.Clamp01(3f * left);        // 1/s: 0.05 kg/m2/s of vapour at 0.6 kg/m3 into a layer th thick
                    // (its speed: the wind left alone, and the supply by mass, react.comp; -1e6 is by share of the gas, as it was)
                    f.Pos = g; f.Dir = Vector3.up; f.Radius = Rp; f.Length = -th; f.Speed = Tune.PoolByMass > 0.5f ? -1.2e6f : -1e6f; f.Spread = 0f; f.Rate = supply; f.Volume = supply;
                    f.T = Tune.PoolVaporT; f.Fuel = 1f; f.Prod = 0f; f.Vapor = 0f; f.Soot = 0f; f.White = 0f; f.Water = 0f; f.Dust = 0f;
                    // (To be tried, Tune.PoolBurnt: a share of the vapour burnt already as it leaves the layer. Over a real pool
                    // the flame stands a hand's breadth to a metre over the liquid, all across it: the grid's bottom cells hold
                    // that flame, not cold vapour. Laid as cold vapour, the fire is hot over a third of its pool and nowhere
                    // rich: the air drawn in along the ground cools the rim's vapour under its kindling point and carries it
                    // to the middle, where it burns in a column 7 to 9 m wide rising at 50 to 60 m/s, ksp/build/run_s88,
                    // fire2_high_pad. So much of each kilogram burnt with its fifteen of air: that much more gas, at the
                    // flame's heat, with the soot of what burnt, and the rest of the fuel in it still to burn higher up.)
                    if (Tune.PoolBurnt > 0f)
                    {
                        float burnt = Mathf.Clamp(Tune.PoolBurnt, 0f, 0.9f), gas = 1f + burnt * Sim.Stoich;
                        f.Fuel = (1f - burnt) / gas; f.Prod = burnt * (1f + Sim.Stoich) / gas;
                        f.T = (burnt * Sim.Heat + (1f - burnt) * Tune.PoolVaporT) / gas;
                        f.Soot = Sim.SootYield * burnt / gas;
                        f.Rate = supply * gas; f.Volume = supply * gas;
                    }
                    f.VNoise = 0f; f.SNoise = 0.3f; f.NFreq = 1f / Rp; f.NRate = 1f;
                    Sim.Emitters.Add(f);
                    continue;
                }
                Vector3 c = o.ToWin(b.World);
                float R = Mathf.Max(b.Radius, 1.5f * o.Sim.H);
                // (p126, Tune.BlastCarry: on along the way the wreck went, as a puff with its momentum goes, at that puff's speed)
                Vector3 carry = Vector3.zero;
                if (Tune.BlastCarry > 0.5f) c = o.Carried(b, c, R, out carry);
                if (o.Sim.Ground) c.y = Mathf.Max(c.y, o.GroundAt(c.x, c.z) + 0.66f * R);
                if (!o.Inside(c, 0f)) continue;
                if (o != this)
                {
                    // (lent: where its own window lays it, if it reaches into this window)
                    c = ToWin(o.FrameToWorld(c + o.Sim.Origin));
                    carry = DirToWin(o.DirFromWin(carry));
                    R = Mathf.Max(b.Radius, 1.5f * h);
                    if (!Inside(c, R)) continue;
                }
                var e = emitters[ne++];
                e.Pos = c; e.Dir = Vector3.up; e.Radius = R; e.Length = 0f; e.Speed = 0f; e.Spread = 0f; e.Rate = 90f; e.Carry = carry;
                e.Volume = b.GasVolume / b.BurstTime / (4f / 3f * Mathf.PI * R * R * R * 0.75f);
                // (an explosive carries most of its oxygen in it: half as much of its gas is left to burn in the air, and its
                // fireball is over that much sooner)
                // ((0.14.4), Blast.OwnAir: in air without oxygen what has not found its other half by now never burns: it is smoke)
                e.T = Tune.BlastT; e.Fuel = b.OwnAir ? 0f : (b.Solid ? 0.6f * Tune.BlastFuel : Tune.BlastFuel) * (1f - 0.5f * b.Bang); e.Prod = 1f - e.Fuel; e.Vapor = 120f;
                e.Soot = (b.Solid ? 1f : b.OwnAir ? 12f : 4f) * b.Sooty; e.White = b.Solid ? 150f : 0f; e.Water = 0f; e.Dust = 0f;
                // (p201b, Tune.BatteryWhite: a battery's flash vents its electrolyte, which condenses to a white haze, as a solid
                // motor's alumina is: its smoke laid as a solid blast's is, white with its little soot, by the share that is so.
                // As a liquid blast's, all soot (four times its figure, 0.19), it rose as a thin dark grey column where a
                // crushed lithium pack's smoke is white-grey: ksp/build/run_s393, k1.)
                if (!b.Solid && b.Pale > 0f) { e.Soot = Mathf.Lerp(4f, 1f, b.Pale) * b.Sooty; e.White = 150f * b.Pale; }
                // (p137, Tune.BangBurnt: so much of an explosive's afterburn done as its burst is laid, with the air it
                // takes, as its own blast stirs it in within tenths of a second: that much more gas, at the heat of the
                // mixture, with the soot and water of what burnt. Only an explosive's, Bang over a half.)
                float beta = Mathf.Clamp01(Tune.BangBurnt) * Mathf.Clamp01(2f * b.Bang - 1f);
                if (beta > 0f)
                {
                    float f0 = e.Fuel, gas = 1f + beta * f0 * Sim.Stoich;
                    e.Fuel = (1f - beta) * f0 / gas; e.Prod = 1f - e.Fuel;
                    e.T = (e.T + beta * f0 * Sim.Heat) / gas;
                    e.Soot = (e.Soot + beta * f0 * Sim.SootYield) / gas;
                    e.Vapor = (e.Vapor + beta * f0 * Sim.WaterYield) / gas;
                    e.Volume *= gas;
                }
                // (The stirring is lumps under half the source's radius across. Where that is under a cell, a source one to
                // three cells across, each cell gets one random push of up to 70 m/s and the fireball goes off to one side:
                // the lowest level's pad blast, in cells of 16.5 m, sent a tongue of smoke 150 m along the ground from one
                // corner, 134 m/s there, ksp/build/run_s79. It fades out as the source is under four cells across.)
                // (by the lumps' own size against the cell, R / 2.25 over h: by the source's radius in cells it was still two
                // thirds at the lowest level, where a source is made three cells in radius whatever its size)
                e.VNoise = 40f * Mathf.Sqrt(R / 9f) * Mathf.Clamp01((R / (2.25f * h) - 1.5f) / 2.5f); e.SNoise = 0.5f; e.NFreq = 2.25f / R; e.NRate = 8f * Mathf.Sqrt(9f / R);
                // (for the whole window: so not where another fire burns in it already, which each tank that went up late turned white all over for its tenth of a second)
                bool first = true;
                foreach (var q in blasts) if (q != b && q.Age > q.BurstTime + 0.1f && q.Age < 30f && q.Mass > 0.02f * b.Mass) { first = false; break; }
                if (first) Sim.StirYoung = Mathf.Max(Sim.StirYoung, 12f * Mathf.Sqrt(R / 9f));
                // ((p246) its rate of making and of setting the gas in its ball to its own by its share of the step in the burst)
                if (burstShare < 1f) { e.Volume *= burstShare; e.Rate *= burstShare; }
                // ((0.14.4), Tune.BurstRag: thrown out in lobes, each blast's own, and no more gas for it; not where the ball is a few smoke cells across, half the air's, whose lobes would be single cells)
                e.Rag = Tune.BurstRag * Mathf.Clamp01((2f * R / h - 2.5f) / 2f); e.Seed = Mathf.Repeat((float)((b.Lat * 7919.0 + b.Lon * 104729.0) % 64.0) + 0.731f * b.Mass, 64f);
                e.Volume /= 1f + 0.5f * e.Rag * e.Rag;
                if (o == this && BurstOf == null) { BurstOf = b; BurstSecs = burstShare * span; }
                Sim.Emitters.Add(e);
                // (p221, Tune.BlastHold: and the air round it that holds the wreck's momentum, with all the gas made so far, goes
                // along with it at that speed: a ball that sets the wind and nothing else, marked by a spread over 5, react.comp)
                if (Tune.BlastHold > 0.5f && carry.sqrMagnitude > 1f && ne < emitters.Count)
                {
                    float Rh = o.HoldRadius(b, carry.magnitude, R);
                    var hb = emitters[ne++];
                    hb.Pos = c; hb.Dir = Vector3.up; hb.Radius = Rh; hb.Length = 0f; hb.Speed = 0f; hb.Spread = 7f; hb.Rate = 90f; hb.Volume = 0f;
                    hb.Carry = carry; hb.T = 0f; hb.Fuel = 0f; hb.Prod = 0f; hb.Vapor = 0f; hb.Soot = 0f; hb.White = 0f; hb.Water = 0f; hb.Dust = 0f;
                    hb.VNoise = 0f; hb.SNoise = 0f; hb.NFreq = 0.3f; hb.NRate = 2f; hb.Made = 0f; hb.Fan = 0f; hb.Grad = 0f; hb.Rag = 0f;
                    Sim.Emitters.Add(hb);
                }
            }
            if (nukes != null)
                foreach (var n in nukes)
                {
                    // ((p154) its skirt in every one of its windows on the ground: each lays the part of it in its box, the finer's
                    // the one kept where they meet, as a finer window's smoke always is)
                    bool skirt = NukeOf == n && Sim.Ground && Retire < 0f && n.SkirtReach > 0f && n.Age < Tune.NukeSkirtTime && Tune.NukeSkirt > 0f
                                 && (Tune.NukeSkirtDirt < 0.5f || n.Dirt > 0.05f);
                    if ((n.Owner == this || n.StemIn == this || skirt) && ne <= 4) ne = LayNuke(n, ne, n.Owner == this, n.StemIn == this, skirt);
                }
            if (thumps != null)
                foreach (var t in thumps)
                {
                    if (t.Owner != this || ne >= (t.Lasting ? 6 : 3) || t.Age > t.Lasts || !Sim.Ground) continue;
                    Vector3 c = ToWin(t.World);
                    // (a building coming down: wider than its footprint, whose cells are solid until it has sunk)
                    float R0 = (t.Lasting ? 0.6f : 0.45f) * t.Reach;
                    float R = Mathf.Max(R0, 3f * h);        // (three cells at the least: a source a cell and a half wide laid a third of its dust, in a dozen cells)
                    // (and never wider than the window holds with room to roll out in: a ball that reached the window's wall
                    // was a heap cut off flat there)
                    R = Mathf.Min(R, 0.3f * Mathf.Min(Size.x, Size.z));
                    // (a low cap on the ground, the ball's middle a fifth of its radius under it: what is driven out of it goes
                    // out along the ground more than up. With the middle above the ground the dust of a rocket falling flat
                    // went up as a column fifteen metres high, like smoke: ksp/build/run_s52, mempty2.)
                    // (its middle a quarter of its radius over the ground's cells, whose top is a whole cell: most of the ball
                    // is then in the air, and it is wide and low for its dust)
                    // (a building's dust at the ground it stands on: the ground at the place itself is its roof)
                    float gy = Mathf.Ceil(Mathf.Max(t.Lasting ? GroundLow(c.x, c.z, R + h) : GroundAt(c.x, c.z), 0f) / h - 0.01f) * h;
                    c.y = gy + 0.25f * R;
                    if (!Inside(c, 0f)) continue;
                    var e = emitters[ne++];
                    // A building coming down is a piston: its floors fall on the air it holds, and that air has one way
                    // out, sideways at the level where the floors meet, which is at the ground by the time the dust is
                    // seen. Out of a 108 m hall 49 m across in four seconds that is 65 thousand cubic metres a second
                    // through a band a few metres high all round its foot: jets of tens of metres a second along the
                    // ground, loaded with the dust of the crushing, which is the surge a collapse throws out before
                    // anything rises. So the source is the one a rocket's jet makes where it lands (emit.glsl, a disc
                    // lying on the ground whose air leaves along it, faster towards the rim): two cells thick, as far
                    // round as the building's foot, its rim's speed what drives the building's air out in the time it
                    // falls. (Out of a ball at its foot the same air left over the whole of a dome, upwards as much as
                    // outwards, at 8 m/s: a heap that stood, ksp/build/run_s98 and run_s101.)
                    if (t.Lasting && t.Air > 0f && Tune.CollapseJet > 0.5f)
                    {
                        float thick = 2f * h;
                        // (The disc reaches past the building's corners by two cells: the building's own cells are solid
                        // until it has sunk, and no source works in a solid cell. A disc six tenths of the building's width
                        // in radius lay wholly inside mission control, 24 m across in cells of 2 m, and its dust came out
                        // over the roof as the roof sank, a flat table 20 m up: ksp/build/run_s102, v_mission3.)
                        if (t.Foot > 0f) R = Mathf.Min(Mathf.Max(0.71f * t.Foot + 2f * h, 3f * h), 0.3f * Mathf.Min(Size.x, Size.z));
                        float part = 0.6f * Mathf.PI * R * R * thick;                    // the disc's volume at full strength
                        // (of which what is open: the building's foot left out, a quarter of the disc at the least)
                        float open = Mathf.Max(part - t.Foot * t.Foot * thick, 0.25f * part);
                        float rim = Mathf.Clamp(t.Air / (t.Lasts * 2f * open / R), 4f, 60f);     // the source is 2 rim / R of its volume a second
                        // ((0.14.4), Tune.CollapseRise: the air pressed out goes with the speed of what falls, the dust with its square)
                        float rise = Mathf.Clamp(Tune.CollapseRise, 0f, 0.95f), gone = rise > 0f ? Mathf.Clamp01(t.Age / (rise * Mathf.Max(t.Lasts, 0.1f))) : 1f;
                        float drives = rim * gone / (1f - 0.5f * rise), lays = gone * gone / (1f - rise * 2f / 3f);
                        // (and where a fire stands there its own wind is left as it is: the sheet adds its dust and its air to it)
                        bool lit = false;
                        if (rise > 0f) foreach (var b in blasts) if (b.Owner == this && b.Age < b.BurstTime + b.BurnTime && (b.World - t.World).magnitude < b.FireballDiameter + R) lit = true;
                        // (It lies at the building's own foot, which the burst's place is: the lowest of its colliders as it
                        // stood. The lowest ground the window's rays found round the place was, for mission control, a roof
                        // 18 m up, until the building had sunk: its dust began as a table in the air. ksp/build/run_s105.)
                        float foot = Mathf.Max(Mathf.Floor(Mathf.Max(ToWin(t.World).y, 0f) / h) * h, Sim.FloorY - Sim.Origin.y);
                        e.Pos = new Vector3(c.x, Mathf.Min(gy, foot), c.z); e.Dir = Vector3.up; e.Radius = R; e.Length = -thick; e.Speed = lit ? -2e6f : drives; e.Spread = 0f; e.Rate = 40f;
                        e.Volume = 2f * drives / R;
                        e.T = 0f; e.Fuel = 0f; e.Prod = 0f; e.Vapor = 0f; e.Soot = 0f; e.White = 0f; e.Water = 0f;
                        // (the dust goes with the air: so much to the cubic metre driven out, whatever of the building's air
                        // the rim's greatest speed lets out in the time)
                        e.Dust = 1000f * t.Dust / (Sim.RhoAmb * t.Air);
                        // (Since 2026-12-02 added, not set: the building's dust over the disc's open room and the time it
                        // runs, g/kg a second, and the disc's cells otherwise left as they are (react.comp, a spread under
                        // -0.5). Set to the load above, the disc laid that load in all of its own room at once, two cells
                        // thick and two past the foot whatever the building, and in all the air a fire drew through it:
                        // twenty times the dust it was given, on a launch pad in cells of 6.5 m. ksp/build/run_s121.)
                        if (Tune.CollapseByMass > 0.5f)
                        {
                            e.Spread = -1f;
                            // (over the whole disc's room: over the mean of that and its open part, a launch pad's mound and
                            // the assembly building were laid 1.6 and 1.3 times what they were given, ksp/build/run_s124)
                            e.Dust = 1000f * t.Dust / (Sim.RhoAmb * part * Mathf.Max(t.Lasts, 0.1f));
                        }
                        e.Dust *= lays;
                        // (stirred at a third of its speed, in lumps as thick as the jet: its front breaks into lobes)
                        e.VNoise = 0.35f * rim; e.SNoise = 0.8f; e.NFreq = 1f / thick; e.NRate = Tune.CollapseRag > 0f ? 2f : 6f; e.Rag = Tune.CollapseRag;
                        Sim.Emitters.Add(e);
                        // And what falls leaves dust in the air it falls through: the walls break up all the way down,
                        // and their fine dust hangs where it was shed, round the building as high as it stood, long
                        // after the heavy surge has run out along the ground. A real collapse stands in a column of it.
                        // A source that changes what the air holds and leaves its wind alone but for stirring it (a
                        // speed under -1.5e6, as a piece's dust burst): a round column a little wider than the
                        // building, as high as it stood, filled gently, and only with dust light enough to hang.
                        if (Tune.CollapseShroud > 0f && t.Foot > 0f && t.Tall > 2f * h && ne < 8)
                        {
                            var veil = emitters[ne++];
                            float round = Mathf.Min(0.8f * t.Foot, 0.4f * Mathf.Min(Size.x, Size.z));     // (at full strength to just short of the walls: it fills what the building leaves as it sinks)
                            veil.Pos = e.Pos; veil.Dir = Vector3.up; veil.Radius = round; veil.Length = Mathf.Min(t.Tall, Size.y - e.Pos.y - 2f * h); veil.Speed = -2e6f; veil.Spread = 0f; veil.Rate = 1.5f;
                            veil.Volume = 0f;
                            veil.T = 0f; veil.Fuel = 0f; veil.Prod = 0f; veil.Vapor = 0f; veil.Soot = 0f; veil.White = 0f; veil.Water = 0f;
                            veil.Dust = Tune.CollapseShroud;
                            veil.VNoise = 6f; veil.SNoise = 0.9f; veil.NFreq = 4f / Mathf.Max(t.Foot, 4f * h); veil.NRate = 3f;
                            Sim.Emitters.Add(veil);
                        }
                        continue;
                    }
                    // ((0.14.4), Tune.ThumpSkirt) A blow's dust goes out along the ground. What comes down drives the air and the dust
                    // under it out to the sides, through the gap it closes, and nothing drives them up: a low sheet, tongues at its
                    // front, that rolls up as the air stops it. Until 2026-12-28 a ball of it stood over the place in one frame, smooth
                    // as glass, higher than the engines it came from, and hung there: a rocket that fell back on its pad at 13 m/s and
                    // stood on what was left stood in a grey dome for four seconds. (Not where something burns there: it holds the
                    // wind over its room, and a fire's own drives that air.)
                    bool burning = false;
                    foreach (var b in blasts) if (b.Owner == this && b.Age < b.BurstTime + 0.3f && (b.World - t.World).magnitude < 2.0 * t.Reach) burning = true;
                    if (!t.Lasting && Tune.ThumpSkirt > 0f && !burning)
                    {
                        float low = Mathf.Clamp(0.3f * R, 1.5f * h, 3f * h), rim = Mathf.Clamp(2.7f * Tune.ThumpSkirt * t.Speed, 4f, 20f) * Mathf.Min(1f, R0 / R);
                        float room = 0.6f * Mathf.PI * R * R * low;                     // the sheet's volume at full strength
                        e.Pos = new Vector3(c.x, gy, c.z); e.Dir = Vector3.up; e.Radius = R; e.Length = -low; e.Speed = rim; e.Spread = -1f; e.Rate = 40f;
                        e.Volume = 2f * rim / R;
                        e.T = 0f; e.Fuel = 0f; e.Prod = 0f; e.Vapor = 0f; e.Soot = 0f; e.White = 0f; e.Water = 0f;
                        e.Dust = 1000f * t.Dust / (Sim.RhoAmb * room * Mathf.Max(t.Lasts, 0.1f));
                        e.VNoise = 0.4f * rim; e.SNoise = 0.8f; e.NFreq = 1f / low; e.NRate = 6f; e.Rag = Tune.OpenRag;
                        Sim.Emitters.Add(e);
                        continue;
                    }
                    // (the ball's air driven out so that its edge leaves at Speed; what is laid is its own dust and what that
                    // outflow carries out of it meanwhile, together t.Dust. Of the ball's part over the ground, 2.86 R^3, the
                    // source is at full strength in the inner three quarters of the radius: some six tenths of that volume.)
                    // (The air driven out is the burst's own, not the widened ball's: a ball made three cells wide drives out
                    // as much air a second as the burst would have at its own size, so more slowly. At the lowest level a
                    // pad blast's window has cells of 16.5 m, a piece's dust burst of 9 m was a ball of 50 m, and its air
                    // left at the burst's speed all the same: a wind that carried the blast's smoke off to one side, "a
                    // random offshoot of smoke" in the owner's film of 2026-11-25.)
                    float own = Mathf.Min(1f, R0 * R0 / (R * R));
                    float push = 3f * t.Speed * own / R, dome = 0.6f * 2.86f * R * R * R;
                    // (its speed marks it as a source that stirs the air and does not hold it: forces.comp. Not a burst that
                    // lasts, a building coming down: nothing burns there for it to stand in the way of, and held and stirred
                    // as hard as it is driven its dust rolls out in lobes, where merely stirred it was a smooth dome:
                    // the assembly building in the films of 2026-11-25, first cut against ksp/build/run_s95.)
                    e.Pos = c; e.Dir = Vector3.up; e.Radius = R; e.Length = 0f; e.Speed = Tune.ThumpHolds > 0.5f || t.Lasting ? 0f : -2e6f; e.Spread = 0f; e.Rate = 40f;
                    e.Volume = push;
                    e.T = 0f; e.Fuel = 0f; e.Prod = 0f; e.Vapor = 0f; e.Soot = 0f; e.White = 0f; e.Water = 0f;
                    e.Dust = 1000f * t.Dust / (Sim.RhoAmb * dome * (1f + push * t.Lasts));
                    // (a burst that lasts, a building coming down: stirred as hard as it is driven, so that its front breaks into lobes)
                    bool lasting = t.Lasting;
                    // (a building's own air leaves slowly, a few metres a second over the whole of the ball; what breaks it up is
                    // the falling of the building through it, floors at ten and twenty metres a second: stirred at ten at least)
                    e.VNoise = (lasting ? Mathf.Max(t.Speed, 10f) : 0.5f * t.Speed) * own; e.SNoise = lasting ? 0.8f : 0.5f; e.NFreq = 2.25f / R; e.NRate = 6f;
                    Sim.Emitters.Add(e);
                }
            // (p136, Tune.EarthJets) The earth an explosive throws up out of its crater: three to six jets of dusty air in
            // a steep cone round it, each pushed out along its way at its length over a quarter of a second and slowing as
            // fast, for half a second after the burst. The earth is added to the air the jet holds as the jet grows: what of
            // the crater's falls due in the step (as the jet's length), spread over the room the jet then takes up, so
            // that its root, longest fed, is the densest. What the air does with it from then on is the solver's: carried
            // out along the jet, stirred, slowed by the air it drags along, falling out where it is heavy (react.comp).
            // Two of the window's eight places are left for engines' jets.
            if (Tune.EarthJets > 0.5f)
                foreach (var b in blasts)
                {
                    const float Tau = 0.25f;
                    // (p225: not for one whose earth flies as parcels, SprayParts.cs: they carry its share of the dust)
                    if (b.Owner != this || b.EarthThrown || b.Age <= b.BurstTime || b.Age > b.BurstTime + 2f * Tau || ne >= 6) continue;
                    float share = JetShare(b);
                    if (share <= 0f) continue;
                    Vector3 c = ToWin(b.World);
                    if (!Inside(c, 0f)) continue;
                    float size = Mathf.Pow(Mathf.Max(b.Mass * b.Bang, 0.001f), 1f / 3f), t = b.Age - b.BurstTime;
                    var root = new Vector3(c.x, GroundAt(c.x, c.z) + 0.5f * h, c.z);
                    if (b.JetWay == null) MakeJets(b, size, root, share);
                    Vector3d ea, ua, na; b.Axes(out ea, out ua, out na);
                    // (p136b: thinner, Tune.EarthJetWidth and EarthJetFlare; p136 laid 0.35 times the cube root, at least a
                    // cell, widening 0.12 m a metre)
                    float R0 = JetRoot(size), sp = Mathf.Clamp(Tune.EarthJetFlare, 0f, 0.45f), fade = Mathf.Exp(-t / Tau), sum = 0f;
                    foreach (float l in b.JetLong) sum += l;
                    // (all of it laid in the half second: what falls due by then, 1 - e^-2 of it, made the whole)
                    float grams = 1000f * b.Dirt * share / (1f - Mathf.Exp(-2f));
                    for (int m = 0; m < b.JetWay.Length && ne < 6; m++)
                    {
                        Vector3 way = b.JetWay[m];
                        Vector3 d = DirToWin((Vector3)(ea * way.x + ua * way.y + na * way.z)).normalized;
                        float L = b.JetLong[m], s = Mathf.Max(L * (1f - fade), 2f * R0), R1 = R0 + sp * s;
                        float room = 0.55f * Mathf.PI * s * (R0 * R0 + R0 * R1 + R1 * R1) / 3f;       // (its profile's mean, 0.55, times the cone's)
                        float speed = Mathf.Min(Mathf.Min(Tune.EarthJetSpeed * L / Tau, 120f), 2.2f * h * 60f) * fade;
                        var em = emitters[ne++];
                        // (a spread written as -1 - s: one that adds its earth and soot to the air and leaves the rest as it
                        // is, emit.glsl, react.comp; its push the same as any other's, forces.comp)
                        em.Pos = root; em.Dir = d; em.Radius = R0; em.Length = s; em.Spread = -1f - sp; em.Speed = speed; em.Rate = 30f; em.Volume = 0f;
                        em.T = 0f; em.Fuel = 0f; em.Prod = 0f; em.Vapor = 0f; em.White = 0f; em.Water = 0f;
                        // (g of earth a second to the kilogram of cold air, react.comp adding it by mass)
                        em.Dust = grams * (L / sum) * (fade / Tau) / (Sim.RhoAmb * room);
                        em.Soot = Tune.EarthJetSoot * em.Dust;
                        em.VNoise = 0.3f * speed; em.SNoise = 0.6f; em.NFreq = 0.5f / R0; em.NRate = Mathf.Max(speed / (2f * R0), 2f);
                        Sim.Emitters.Add(em);
                    }
                }
            // (p169e, Tune.SeaAir) A blast in the sea or at its surface: its water, its gas and its surge (LaySpout).
            Sim.SprayAt = Vector4.zero;
            if (spouts != null)
            {
                // (p173, Tune.SeaParts: a blast whose water flies as parcels of drops, SprayParts.cs, lays nothing of its water and
                // drives none of its air here: the drops do that; only its explosive's gas, LayPartsGas)
                foreach (var sp in spouts)
                    if (!sp.Land && sp.Owner == this && sp.Age >= 0f && sp.Age <= sp.Lasts && Sim.Ground && ne < 6) ne = sp.Parts != null ? LayPartsGas(sp, ne) : LaySpout(sp, ne);
                // (p169e, eighth round, Tune.SeaSpray: its coarse spray where its drops are, in its own window and in those round
                // it that it reaches into, which take the own window's smoke where they lie over it; one blast's a window, its own
                // first)
                bool sprayed = false;
                foreach (var sp in spouts) if (!sprayed && !sp.Land && sp.Parts == null && sp.Owner == this && Sim.Ground) sprayed = SetSpray(sp);
                foreach (var sp in spouts) if (!sprayed && !sp.Land && sp.Parts == null && sp.Owner != this && Sim.Ground) sprayed = SetSpray(sp);
            }
            float uCap = 2.2f * h * 60f;                                 // what the grid carries in a step at 60 frames a second
                                                                         // (not this frame's own length: the sources must not flicker with it)
            // Soot survives only where the air is too thin to burn it off behind the nozzle: by the air's pressure, and
            // steeply. A straight line in altitude, as first written, gave a kerosene rocket a black trail at 500 m;
            // (1 - p)^3, as then, a black trail from 4 km up.
            // ((p247) burnt out in the plume's afterburning by a rate that goes as the square of the pressure: Exhaust.SootLeft)
            float high = Exhaust.SootLeft(Sim.Pres);
            float handSum = 0f, handFlow = 0f;
            HandOver = 0f; JetsIn = 0;
            foreach (var j in jets)
            {
                var k = j.Kind;
                Vector3 P = ToWin(j.Pos), d = DirToWin(j.Dir).normalized, vv = DirToWin(j.Vel);
                float rE = j.ExitRadius, dE = 2f * rE;
                // metres of free flight before the ground (the ground under where the jet is heading, not under the nozzle)
                float sg = float.PositiveInfinity;
                if (Sim.Ground && d.y < -0.05f)
                {
                    sg = Mathf.Max(P.y - GroundTop(P.x, P.z, 2f * h), 0f) / -d.y;
                    Vector3 G0 = P + d * sg;
                    sg = Mathf.Max(P.y - GroundTop(G0.x, G0.z, 2f * h), 0f) / -d.y;
                }
                // ((session 624), Tune.SeaContact: or down onto the open sea)
                bool onSea = false;
                if (Tune.SeaContact > 0f && !OnPad && !float.IsInfinity(sg)) { Vector3 G1 = P + d * sg; onSea = SeaUnder(G1.x, G1.z); }
                // hand-over: slow enough for the grid, and wide enough for it to resolve
                // (p94, Tune.JetCoflow: in flight the air streams past the rocket at its speed along the jet, flyV. The jet
                // draws air in by how much faster it is than that stream, so it mixes less, stays narrower and reaches
                // further, and what it leaves in the air is its own speed over the air, exV = v_exit - flyV, shared with
                // the air drawn in: exV/D. research/01_plume_physics.md 4.4b. Until then the jet was worked out as a still
                // one's and the flight speed taken off afterwards, v_exit/D - flyV: from some 250 m/s its gas was made
                // moving forward after the rocket, with the momentum of all the air it had drawn in, and stirred the trail
                // of a fast rocket into billows.)
                bool coflow = Tune.JetCoflow > 0.5f;
                float alongV = Vector3.Dot(vv, d);                              // the rocket's velocity over the air along the jet: under 0 flying away from it
                float flyV = coflow ? Mathf.Clamp(-alongV, 0f, 0.98f * j.Ve) : 0f;
                float exV = coflow ? Mathf.Max(j.Ve + alongV, 0.02f * j.Ve) : j.Ve;
                float D = coflow ? Mathf.Max(1f, exV / Mathf.Min(Mathf.Clamp(exV / 10f, Tune.HandoverMin, Tune.HandoverMax), uCap))
                                 : j.Ve / Mathf.Min(Mathf.Clamp(j.Ve / 10f, Tune.HandoverMin, Tune.HandoverMax), uCap);
                float tex = 0f, rho = Sim.RhoAmb, rj = 1f, boiled = 0f;
                float heat = k.Heat, vapor = k.Vapor, water = 0f, dust = 0f;
                bool splash = false, wet = OnPad && Deluge;
                // (Five turns, and the last one changes nothing: a jet thinner than a cell is diluted further until it
                // is a cell wide, which cools it, which makes it thinner again. With three turns and the dilution
                // changed at the end of the last, the jet went on with a temperature, a density and a radius reckoned
                // for less dilution than it was handed over with: a tenth of its smoke short for an engine a quarter
                // of a cell wide.)
                for (int it = 0; it < 5; it++)
                {
                    float xc0 = coflow ? JetReach(D, flyV, exV, dE, Sim.RhoAmb, k.RhoExit) : D * dE / (0.32f * Mathf.Sqrt(Sim.RhoAmb / k.RhoExit));
                    splash = sg <= xc0 + 2f * h;
                    vapor = k.Vapor; water = 0f; dust = 0f; boiled = 0f;
                    tex = Mathf.Clamp(heat / D, 0f, 1900f);
                    // A jet that lands takes with it what it lands on: a launch pad's water (most of the exhaust is
                    // quenched by it to a saturated fog) or bare ground's dust.
                    if (splash && (wet || onSea))
                    {
                        float gone, pour = onSea ? Tune.SeaPour : Tune.PadWater * SmokeFlight.HostSteam, meets = onSea ? Tune.SeaContact : Tune.PadContact;
                        float fog = Quench(heat, 0.001f * k.Vapor, pour, D, out gone);
                        tex = Mathf.Lerp(tex, fog, meets);
                        boiled = gone * meets;
                        vapor = k.Vapor + 1000f * boiled;
                        water = 1000f * Tune.PadCarried * (pour - gone) * meets;
                    }
                    else if (splash && !OnPad && !(Paved && Tune.Paved > 0.5f)) dust = Tune.LooseGround > 0.5f ? Mathf.Max(Tune.GroundDust, SmokeFlight.HostLoose.y) : Tune.GroundDust;
                    rho = Sim.RhoAmb * Sim.TAmb / (Sim.TAmb + tex);
                    if (coflow)
                    {
                        // (the mixed gas passes the rocket at flyV + exV/D: through the hand-over plane a jet in flight is
                        // narrower. Its width goes as D to the power 1 - flyV/(2 Uv), so that is the power it is widened by.)
                        float Uv = flyV + exV / D;
                        rj = Mathf.Sqrt(j.Mdot * D / (Mathf.PI * rho * Uv));
                        if (rj < h && it < 4) D *= Mathf.Pow(h / rj, 1f / (1f - 0.5f * flyV / Uv));
                    }
                    else
                    {
                        rj = Mathf.Sqrt(j.Mdot * D * D / (Mathf.PI * rho * j.Ve));
                        if (rj < h && it < 4) D *= h / rj;
                    }
                }
                float u = exV / D;                                           // (the mixed gas's own speed over the air; v_exit/D with JetCoflow 0)
                // (What the gas carries is per kilogram of all of it: the exhaust, the air it has drawn in and, landed
                // on a wet pad, the steam it has boiled, which the source makes too. Shared over the first two only,
                // a landed jet's smoke came out 7% too rich: ksp/build/run_s156.)
                float Dg = Tune.JetMade > 0.5f ? D + boiled : D;
                float xc = coflow ? JetReach(D, flyV, exV, dE, Sim.RhoAmb, k.RhoExit) : D * dE / (0.32f * Mathf.Sqrt(Sim.RhoAmb / k.RhoExit));
                float jetLen = splash ? 0f : Mathf.Min(Mathf.Max(3f * rj, 3f * h), sg - xc);
                if (j.Active && !splash && !j.Tail && j.Mdot > 0f) { handSum += xc * j.Mdot; handFlow += j.Mdot; HandOver = handSum / handFlow; }
                // (p249: and where its hand-over lies in the window, the follower following that, its nozzle above it: the
                // picture draws the flames of the first window by fineness that has any, the follower, and the flame's length
                // is to this window's own hand-over and cone)
                if (np < 8 && !j.Tail && (Inside(P, 20f) || (Tune.FollowJet > 0.5f && !splash && Inside(P + d * xc, 0f))))
                {
                    // The luminous core. Over the hand-over stretch the solver's gas is at its mean temperature, too
                    // cool to glow, where a real jet's middle still burns: so the drawn flame reaches to the end of that
                    // stretch and is as wide there as the jet, and the smoke comes out of the end of a flame.
                    var pl = plumes[np++];
                    // (p94: in flight the core too reaches further before it has drawn in the air that cools it, by the same law:
                    // the dilution it ends at in still air, Ricou and Spalding's, reached so much further)
                    float core = k.FlameLength * dE;
                    if (coflow && !splash && flyV > 1f)
                    {
                        float Dc = Mathf.Max(1f, 0.32f * k.FlameLength * Mathf.Sqrt(Sim.RhoAmb / k.RhoExit));
                        core *= JetReach(Dc, flyV, exV, dE, Sim.RhoAmb, k.RhoExit) / JetReach(Dc, 0f, exV, dE, Sim.RhoAmb, k.RhoExit);
                    }
                    float flame = splash ? k.FlameLength * dE : Mathf.Max(core, xc + jetLen);
                    pl.Pos = P; pl.Dir = d; pl.R0 = rE; pl.Length = Mathf.Max(Mathf.Min(flame, sg), 0.5f);
                    pl.Spread = splash ? k.FlameSpread : Mathf.Max(k.FlameSpread, (rj - rE) / Mathf.Max(xc, 1f));
                    pl.T0 = k.FlameT0; pl.T1 = k.FlameT1; pl.Kappa = k.FlameKappa; pl.Speed = 0.15f * j.Ve;
                    pl.Shock = 0f; pl.Contrast = 0f;
                    pl.Smoky = k.White > 0f;
                    pl.Elsewhere = j.Elsewhere; pl.Beyond = false;
                    Light.Plumes.Add(pl);
                }
                else if (np < 8 && !j.Tail && Tune.FlameFar > 0f)
                {
                    // ((0.14.4) A flame that has left the window still lights its smoke: until now the cloud on the pad lost its light
                    // from one step to the next as the rocket rose out of the window, by night all it had. Its light alone, as far
                    // as it comes to anything here: so much of a day's sun, or by night, with the camera open, a tenth of that.)
                    float len = Mathf.Max(Mathf.Min(k.FlameLength * dE, sg), 0.5f), open = Light.FlameOpen;
                    Vector3 fire = P + d * (0.3f * len), size = Size;
                    Vector3 near = new Vector3(Mathf.Clamp(fire.x, 0f, size.x), Mathf.Clamp(fire.y, 0f, size.y), Mathf.Clamp(fire.z, 0f, size.z));
                    float least = Tune.FlameFar * (open > 2f ? 100f : 1000f);
                    if (SceneLights.Candela(k, rE, len) * open > least * (fire - near).sqrMagnitude)
                    {
                        var pl = plumes[np++];
                        pl.Pos = P; pl.Dir = d; pl.R0 = rE; pl.Length = len; pl.Spread = k.FlameSpread;
                        pl.T0 = k.FlameT0; pl.T1 = k.FlameT1; pl.Kappa = k.FlameKappa; pl.Speed = 0.15f * j.Ve;
                        pl.Shock = 0f; pl.Contrast = 0f;
                        pl.Smoky = false; pl.Elsewhere = j.Elsewhere; pl.Beyond = true;
                        Light.Plumes.Add(pl);
                    }
                }
                if (ne >= 8 || !Feeds || (j.Tail && splash)) continue;
                var em = emitters[ne];
                // (p142b, Tune.SplashColumn: a moving jet that lands comes down in a column from the end of its flame, which holds its
                // smoke on the way: a share of the gas is laid as that column, the rest as the disc. What a real column holds by the
                // metre is the jet's smoke a second over the speed it goes at over the ground there: the flight speed plus 0.82 of the
                // gas's mean speed over the air, which falls as 1/x from u at the hand-over. Laid at u, the column holds that much
                // when this share of the gas goes through it.)
                float colShare = 0f, cx0 = k.FlameLength * dE, cx1 = sg - 2f * h;
                if (splash && Tune.SplashColumn > 0f && !j.Active && !OnPad && flyV > 3f && cx1 - cx0 >= 2f * h && ne < 7)
                    colShare = Mathf.Clamp(u / (flyV + 0.82f * u * xc / Mathf.Max(0.5f * (cx0 + cx1), 1f)), 0f, Mathf.Clamp01(Tune.SplashColumn));
                if (!splash)
                {
                    float len = jetLen;
                    Vector3 c = P + d * xc;
                    if (!Inside(c + d * (0.5f * len), 0f)) continue;
                    if (Tune.JetSay > 0.5f && j.Active && Due && Age >= jetSaidAt + 1f)
                    {
                        jetSaidAt = Age;
                        Debug.Log("[SmokeLab] follower's jet: a " + h.ToString("0.##") + " m window (level " + Level + ", " + Age.ToString("F1")
                                  + " s old, " + (Sim.Origin.y + c.y).ToString("F0") + " m up): hand-over " + xc.ToString("F1") + " m out, "
                                  + c.y.ToString("F0") + " m over the window's floor of " + Size.y.ToString("F0") + ", cone " + len.ToString("F1")
                                  + " m, " + rj.ToString("F1") + " m wide, flown " + (-alongV).ToString("F0") + " m/s along it, owed "
                                  + (1000f * Owed).ToString("F0") + " ms");
                    }
                    // (The source's edge is soft, emit.glsl: speed and strength fall from 0.6 of the radius to its rim.
                    // As a source that SETS the gas inside it, the Dynawing's three, 2.6 MN by their nozzles, pushed
                    // 1.65 MN at the high level and 2.17 at the low, with a fifth more smoke than their boosters
                    // give, and no speed and width (Tune.JetFull, JetSpeed, JetWide) gave the smoke and the push
                    // both. Tune.JetMade, below, is what mended it.)
                    float full = Tune.JetFull > 0.5f ? 1f : 0f, uf = u * (1f + 0.145f * full) * Tune.JetSpeed;
                    em.Pos = c; em.Dir = d; em.Radius = rj * (1f + 0.16f * full) * Tune.JetWide; em.Length = len; em.Spread = 0.08f;
                    em.Speed = coflow ? uf : uf + Vector3.Dot(vv, d);  // over the ground (p94: u is the gas's own speed over the air already)
                    em.Volume = uf / len; em.Rate = 60f;
                    // (Tune.JetMade: the source makes the jet's own cubic metres of mixed gas a second, at its own
                    // state and speed, and sets nothing: FluidSim.MakeJet, react.comp.)
                    // (D times the exhaust's mass a second, at the mixed gas's density: u pi rj^2 is that at rest, p94)
                    if (Tune.JetMade > 0.5f && Sim.MakeJet(em, coflow ? D * j.Mdot / rho : u * Mathf.PI * rj * rj) && Under(em)) Sim.VolumeOnly(em);
                    float wave = Tune.JetNoiseWave * rj;
                    em.VNoise = Tune.JetNoise * u; em.SNoise = 0.3f; em.NFreq = 1f / wave; em.NRate = u / wave;
                }
                else
                {
                    // The landed jet: a disc on the ground, passing the mixed gas outwards through its rim. Not the thin
                    // fast sheet of a jet on a clean plate: a pad's pit, trench and edges make it thicker, slower and
                    // lumpy, and that is what billows up as a launch cloud does (Tune.RimSpeed, proto/pad_look.py).
                    Vector3 G = P + d * sg;
                    float Q = j.Mdot * (D + boiled) / rho * (1f - colShare);     // m3/s of mixed gas, the steam included (less the column's, p142b)
                    // ((0.14.4), Tune.OpenAspect, OpenSpeed: on open ground there is nothing to break the sheet up: it goes out
                    // low and fast. A pad's drum there, 26 m round and 35 high in Duna's air, stood on the dune as a box.)
                    bool open = !OnPad && Tune.OpenAspect > 0f;
                    float aspect = open ? Tune.OpenAspect : Tune.DiscAspect, rim = open ? Mathf.Min(Tune.OpenSpeed, uCap) : Tune.RimSpeed;
                    float Rs = Mathf.Max(Mathf.Sqrt(Q / (2f * Mathf.PI * 0.8f * aspect * rim)), 2f * h);
                    float th = Mathf.Max(aspect * Rs, 2f * h);
                    float us = Q / (2f * Mathf.PI * 0.8f * th * Rs);     // (the disc's profile carries about 0.8 of its thickness)
                    // ((0.14.4), 2026-12-28, Tune.OpenRun: a sheet that has only just begun has not run out that far yet. Laid whole at
                    // once, 40 m round in Duna's thin air, it stood there from one frame to the next, a soft box as wide as the
                    // window. It goes out from under the jet at so much of the landed gas's own speed, and no faster than one sees it go:
                    // in thin air, mixed with little, the gas has a thousand metres a second.)
                    if (open && Tune.OpenRun > 0f)
                    {
                        if (Age - landLast > 0.5f || Age < landFrom) landFrom = Age;
                        landLast = Age;
                        float run = Mathf.Max(rj, 2f * h) + Mathf.Min(Tune.OpenRun * exV / D, Tune.OpenRunMost) * (Age - landFrom);
                        if (run < Rs) { Rs = run; th = Mathf.Max(aspect * Rs, 2f * h); Q = us * (2f * Mathf.PI * 0.8f * th * Rs); }
                    }
                    // A pad with a flame trench lets the gas out at the trench's ends: one jet along the ground from each.
                    if (Tune.PadVents > 0.5f && OnPad)
                    {
                        vents.Clear();
                        foreach (var t in Sources.PadVents)
                        {
                            // (Two cells inside the window's sides. Not of its floor: a window that sinks its floor to the
                            // lowest ground in steps of two cells has the pad exactly two cells up wherever the ground round
                            // the pad is less than two cells lower, the trench's ends a hair under that, and the low and
                            // medium levels' launches had discs where the high level's had the trench's jets: a flat
                            // round sheet for a pad cloud, ksp/build/run_s155.)
                            if (t == null) continue;
                            Vector3 tw = ToWin(t.position);
                            if (tw.x > 2f * h && tw.z > 2f * h && tw.x < Size.x - 2f * h && tw.z < Size.z - 2f * h && tw.y > -h && tw.y < Size.y
                                && (tw - G).magnitude < 60f) vents.Add(t);
                        }
                        // (p164, 2026-12-06, the owner: "two rows of columns ... they don't go outward and up like real rocket
                        // smoke when it's on the platform". A made source (Tune.JetMade) makes its gas all along its length, at
                        // a speed growing from nothing at its near end to the jet's at its far end, and gives each face of the
                        // wind only the share of that speed the gas it has just made there is of what the face carries: the
                        // pressure sends the rest of what it makes out every way. A trench end's jet, thousands of cubic metres
                        // a second in a cone a few cells long, came out as a ball and rose as a column; the jet along the ground
                        // came only once the rocket had climbed and its own jet landed on the deck (ksp/build/trench_look.py on
                        // run_s263's rl1). Tune.VentHold 1: each end's jet is held at its exit speed by a second source over the
                        // same cone that sets the wind and leaves what the gas carries alone (a spread under -0.5, as a crater's
                        // jet of earth: emit.glsl, react.comp), at the speed the trench's push asks for at the width the window
                        // can give it: VentSpeed times the jet's own radius over the one laid, where the window's cells make it
                        // wider, so the same push at every level. Tune.VentMade 0: the ends as sources that set the gas inside
                        // them, as until 2026-11-27, whose long low jets session 14 flew.)
                        bool hold = Tune.VentHold > 0.5f, madeV = Tune.VentMade > 0.5f && Tune.JetMade > 0.5f;
                        if (vents.Count > 0 && ne + (hold && madeV ? 2 : 1) * vents.Count <= 8)
                        {
                            int beat = 0;
                            bool say = VolumetricExplosions.Lab.Chatty && Age < 10f && Age - ventSaid >= 0.25f;
                            if (say) ventSaid = Age;
                            foreach (var t in vents)
                            {
                                var ev = emitters[ne];
                                float share = Q / vents.Count;
                                float rn = Mathf.Sqrt(share / (Mathf.PI * Tune.VentSpeed));
                                float r = Mathf.Clamp(rn, 1.5f * h, 10f), uj = share / (Mathf.PI * r * r);
                                float uv = hold ? Tune.VentSpeed * Mathf.Min(1f, rn / r) : uj;
                                // A trench end does not blow steadily: the flow gusts, each end on its own beat. With
                                // the fine-grained noise below this is what makes the first seconds ragged jets along
                                // the ground and not two smooth round balls (the owner's word for them, 2026-11-24).
                                float gust = 1f + Tune.VentGust * Mathf.Sin(2f * Mathf.PI * (1.7f + 0.6f * beat) * Time.time + 2.1f * beat);
                                beat++;
                                Vector3 vp = ToWin(t.position), vd = DirToWin(t.forward);
                                vd.y = Mathf.Max(vd.y, 0.04f); vd.Normalize();
                                Vector3 vent0 = vp;
                                // (p164b, Tune.VentFoot: the trench's mouth is in the face of the pad's mound, at the foot of it,
                                // and its jet runs out along the ground in front. Laid 0.9 of its radius over the highest ground
                                // within its radius of the vent, it was laid over the mound's top behind it: 2.9 m over the deck
                                // at both ends of the stock pad, the south end 7.7 m over the ground it blows along, session 268's
                                // log. Here it starts where the ground in front of the vent first comes down to the lowest
                                // ground the cone reaches over, and lies over the highest ground under the cone from there on.)
                                if (Tune.VentFoot > 0.5f) vp = VentMouth(vp, vd, r);
                                else vp.y = GroundTop(vp.x, vp.z, r) + 0.9f * r;
                                ev.Pos = vp; ev.Dir = vd; ev.Radius = r; ev.Length = 3f * r; ev.Spread = 0.08f; ev.Speed = uv * gust; ev.Volume = uv * gust / (3f * r); ev.Rate = 60f;
                                ev.Fan = Tune.VentFan;          // (p166: its gas leaves fanned out sideways, emit.glsl)
                                ev.VNoise = 0.45f * uv; ev.SNoise = 0.5f; ev.NFreq = 1f / (1.3f * r); ev.NRate = uv / (1.3f * r);
                                ev.T = tex; ev.Fuel = 0f; ev.Prod = 0f; ev.Vapor = vapor / Dg; ev.White = k.White / Dg + Tune.Tracer; ev.Water = water / Dg; ev.Dust = dust / Dg;
                                ev.Soot = Mathf.Lerp(k.Soot, k.SootHigh * Tune.SootHighMul, high) / Dg;
                                bool made = madeV && Sim.MakeJet(ev, share * gust), under = made && Under(ev);
                                if (under) Sim.VolumeOnly(ev);
                                Sim.Emitters.Add(ev); ne++; LaidJet(j); JetsIn++;
                                bool held = false;
                                if (hold && made && !under && ne < 8)
                                {
                                    var eh = emitters[ne];
                                    eh.On = true; eh.Pos = vp; eh.Dir = vd; eh.Radius = r; eh.Length = 3f * r; eh.Spread = -1.08f; eh.Speed = Tune.VentHoldGain * uv * gust;
                                    eh.Rate = Tune.VentHoldRate; eh.Volume = 0f; eh.Made = 0f; eh.Carry = Vector3.zero; eh.Fan = Tune.VentFan;
                                    eh.VNoise = ev.VNoise; eh.SNoise = ev.SNoise; eh.NFreq = ev.NFreq; eh.NRate = ev.NRate;
                                    eh.T = 0f; eh.Fuel = 0f; eh.Prod = 0f; eh.Vapor = 0f; eh.White = 0f; eh.Water = 0f; eh.Dust = 0f; eh.Soot = 0f;
                                    Sim.Emitters.Add(eh); ne++; held = true;
                                }
                                if (say)
                                    Debug.Log("[SmokeLab] trench end " + beat + " of " + vents.Count + " (a " + h.ToString("F1") + " m window, " + Age.ToString("F2") + " s old): the jet's "
                                              + j.Mdot.ToString("F0") + " kg/s, mixed " + D.ToString("F1") + " times and " + boiled.ToString("F1") + " boiled, at "
                                              + tex.ToString("F0") + " K over the air, " + rho.ToString("F2") + " kg/m3; " + Q.ToString("F0") + " m3/s in all, "
                                              + share.ToString("F0") + " out of this end, " + r.ToString("F1") + " m wide (its own " + rn.ToString("F1") + "), "
                                              + uj.ToString("F0") + " m/s by its volume, laid at " + uv.ToString("F0") + " x " + gust.ToString("F2") + "; at ("
                                              + vp.x.ToString("F0") + ", " + vp.y.ToString("F1") + ", " + vp.z.ToString("F0") + "), " + (vp.y - GroundTop(vp.x, vp.z, 0f)).ToString("F1")
                                              + " m over the ground under it (" + (vent0.y - GroundTop(vent0.x, vent0.z, 0f)).ToString("F1") + " under the vent, "
                                              + new Vector2(vp.x - vent0.x, vp.z - vent0.z).magnitude.ToString("F1") + " m from it), heading (" + vd.x.ToString("F2") + ", " + vd.y.ToString("F2") + ", " + vd.z.ToString("F2")
                                              + ")" + (ev.Fan > 0f ? ", fanned " + ev.Fan.ToString("F2") + " across at its sides" : "") + "; " + (made ? "made" : "set") + (under ? ", room only" : "") + (held ? ", held" : "") + ", sources " + ne);
                            }
                            continue;
                        }
                    }
                    G.y = GroundTop(G.x, G.z, Rs);
                    if (!Inside(G, 0f)) continue;
                    em.Pos = G; em.Dir = Vector3.up; em.Radius = Rs; em.Length = -th; em.Spread = 0f; em.Speed = us;
                    em.Volume = 2f * us / Rs; em.Rate = 50f;
                    em.VNoise = Tune.DiscNoise * us; em.SNoise = 0.3f; em.NFreq = 0.5f / Rs; em.NRate = Mathf.Max(0.5f * us / Rs, 2f);
                    // (the open sheet's lumps are as large as it is thick, three cells at the least, and half of its dust is in them: with
                    // the pad's, of the whole disc's size, it ran out as one smooth ring, knitted cell by cell)
                    if (open && Tune.OpenLumps > 0f)
                    {
                        float lump = Mathf.Max(1.6f * th, 4f * h);
                        em.VNoise = Tune.OpenLumps * us; em.SNoise = 0.85f; em.NFreq = 1f / lump; em.NRate = Tune.OpenTurn * us / lump;
                        em.Rag = Tune.OpenRag;
                    }
                    if (Tune.JetMade > 0.5f && Sim.MakeJet(em, Q) && Under(em)) Sim.VolumeOnly(em);
                }
                // (the dust all in the disc: all the exhaust lands, but only the disc's gas is laid where it lands, p142b)
                em.T = tex; em.Fuel = 0f; em.Prod = 0f; em.Vapor = vapor / Dg; em.White = k.White / Dg + Tune.Tracer; em.Water = water / Dg; em.Dust = dust / Dg / (1f - colShare);
                em.Soot = Mathf.Lerp(k.Soot, k.SootHigh * Tune.SootHighMul, high) / Dg;
                Sim.Emitters.Add(em); ne++; LaidJet(j); JetsIn++;
                // (p142b) The column a moving jet comes down in, from the end of its flame to two cells over the ground, where it
                // lands in the grid as any jet does: as wide as the jet is half way down it (widening from the nozzle to the
                // hand-over), going at u, with no dust (what it raises is the disc's).
                if (colShare > 0f && ne < 8)
                {
                    float cLen = cx1 - cx0, rc = Mathf.Max(rE + (rj - rE) * 0.5f * (cx0 + cx1) / Mathf.Max(xc, 1f), h);
                    Vector3 c0 = P + d * cx0;
                    if (Inside(c0 + d * (0.5f * cLen), 0f))
                    {
                        var ec = emitters[ne];
                        ec.Pos = c0; ec.Dir = d; ec.Radius = rc; ec.Length = cLen; ec.Spread = 0.08f;
                        ec.Speed = coflow ? u : u + Vector3.Dot(vv, d); ec.Volume = u / cLen; ec.Rate = 60f;
                        if (Tune.JetMade > 0.5f && Sim.MakeJet(ec, j.Mdot * (D + boiled) / rho * colShare) && Under(ec)) Sim.VolumeOnly(ec);
                        float cw = Tune.JetNoiseWave * rc;
                        ec.VNoise = Tune.JetNoise * u; ec.SNoise = 0.3f; ec.NFreq = 1f / cw; ec.NRate = u / cw;
                        ec.T = tex; ec.Fuel = 0f; ec.Prod = 0f; ec.Vapor = vapor / Dg; ec.White = k.White / Dg + Tune.Tracer; ec.Water = water / Dg; ec.Dust = 0f;
                        ec.Soot = Mathf.Lerp(k.Soot, k.SootHigh * Tune.SootHighMul, high) / Dg;
                        Sim.Emitters.Add(ec); ne++;
                    }
                }
                // A jet still in the air above a launch pad raises steam where it comes down, not on its way there: a
                // zone on the pad in which the gas passing through is quenched (its wind is left alone), fading out as
                // the vehicle climbs.
                if (!splash && wet && ne < 8)
                {
                    float nearPad = Mathf.Clamp01(1f - (sg - xc) / Tune.WaterReach);
                    if (nearPad > 0.02f)
                    {
                        float D2 = D * Mathf.Max(1f, sg / xc), gone2;
                        float fog2 = Quench(heat, 0.001f * k.Vapor, (Tune.PadWater * SmokeFlight.HostSteam) * nearPad, D2, out gone2);
                        float c2 = Tune.PadContact;
                        Vector3 G = P + d * sg;
                        float Rq = Mathf.Clamp(rj * sg / xc, 2f * h, 20f), thq = Mathf.Max(2f * h, 0.5f * Rq);
                        G.y = GroundTop(G.x, G.z, Rq);
                        if (Inside(G, 0f))
                        {
                            var z = emitters[ne];
                            z.Pos = G; z.Dir = Vector3.up; z.Radius = Rq; z.Length = -thq; z.Spread = 0f;
                            z.Speed = -1e6f;                                 // marks a source that leaves the wind alone (forces.comp)
                            z.Rate = 30f * nearPad;
                            z.Volume = j.Mdot * gone2 * c2 / 0.6f / (Mathf.PI * Rq * Rq * thq * 0.8f);      // the steam itself, at 0.6 kg/m3
                            z.T = Mathf.Lerp(Mathf.Clamp(heat / D2, 0f, 1900f), fog2, c2); z.Fuel = 0f; z.Prod = 0f;
                            z.Vapor = (k.Vapor + 1000f * gone2 * c2) / D2;
                            z.Water = 1000f * Tune.PadCarried * ((Tune.PadWater * SmokeFlight.HostSteam) * nearPad - gone2) * c2 / D2;
                            z.White = k.White / D2; z.Soot = em.Soot * D / D2; z.Dust = 0f;
                            // (Tune.QuenchByHeat: the zone takes heat and gives steam for it, react.comp. Its
                            // temperature is the fog's; its vapour and water are what one kelvin taken from the gas
                            // raises, by the same balance: the jet as the law has it at the ground comes in at
                            // heat / D2 and leaves at the fog's temperature with that steam and spray.)
                            if (Tune.QuenchByHeat > 0.5f)
                            {
                                float fall = Mathf.Max(Mathf.Clamp(heat / D2, 0f, 1900f) - z.T, 1f);
                                z.Spread = -2f; z.Volume = 0f;
                                z.Vapor = 1000f * gone2 * c2 / D2 / fall;
                                z.Water /= fall;
                                z.White = 0f; z.Soot = 0f;
                            }
                            z.VNoise = 0f; z.SNoise = 0.3f; z.NFreq = 0.5f / Rq; z.NRate = 3f;
                            Sim.Emitters.Add(z); ne++;
                        }
                    }
                }
            }
            Fed = ne;
            if (ne > 0) Quiet = 0f; else Quiet += dt;
        }

        /// <summary>How many of the engines' jets this window's coming step lays.</summary>
        public int JetsIn;
        /// <summary>(session 615, ClimbTrail.Pour) A trail's smoke coming down into this window through its top, as wide as r, at V m/s, so many K over the air's warmth, of
        /// that density, with so much soot, white smoke and vapour in it (g/kg): laid as a jet's hand-over is.</summary>
        public void PourIn(Vector3 at, Vector3 way, float r, float V, float len, float warm, float rho, Vector3 holds)
        {
            if (Fed >= 7 || !Feeds || way.y > -0.3f || !Inside(at + way * (0.5f * len), 0f)) return;
            r = Mathf.Max(r, 1.5f * Sim.H); V = Mathf.Min(V, 2.2f * Sim.H * 60f);
            float full = Tune.JetFull > 0.5f ? 1f : 0f, uf = V * (1f + 0.145f * full) * Tune.JetSpeed, wave = Tune.JetNoiseWave * r;
            var em = emitters[Fed];
            em.On = true; em.Carry = Vector3.zero; em.Fan = 0f; em.Grad = 0f; em.Rag = 0f;
            em.Pos = at; em.Dir = way; em.Radius = r * (1f + 0.16f * full) * Tune.JetWide; em.Length = len; em.Spread = 0.08f;
            em.Speed = uf; em.Volume = uf / len; em.Rate = 60f; em.Made = 0f;
            if (Tune.JetMade > 0.5f && Sim.MakeJet(em, V * Mathf.PI * r * r) && Under(em)) Sim.VolumeOnly(em);
            em.VNoise = Tune.JetNoise * V; em.SNoise = 0.3f; em.NFreq = 1f / wave; em.NRate = V / wave;
            em.T = warm; em.Fuel = 0f; em.Prod = 0f; em.Soot = holds.x; em.White = holds.y; em.Vapor = holds.z; em.Water = 0f; em.Dust = 0f;
            Sim.Emitters.Add(em); Fed++; Quiet = 0f; PouredAt = Planetarium.GetUniversalTime();
            if (VolumetricExplosions.Lab.Chatty && Age - pourSaid >= 0.5f)
            {
                pourSaid = Age;
                Debug.Log("[SmokeLab] a trail pours into the " + Sim.H.ToString("0.#") + " m window through its top: " + r.ToString("F1") + " m wide, " + V.ToString("F0") + " m/s, " + warm.ToString("F0") + " K, "
                          + holds.y.ToString("F1") + " g/kg of white smoke, " + holds.x.ToString("F3") + " of soot; " + (V * Mathf.PI * r * r * rho * holds.y * 0.001f).ToString("F0") + " kg/s of the white");
            }
        }
        float pourSaid = -1f;
        /// <summary>When it was last poured into, and how far the trail that does it is shown down into it for that (0 to 1, ClimbTrail.Lowered).</summary>
        public double PouredAt = -1e9; public float Poured;

        public void Step(float dt, int substeps = 1)
        {
            SteppedNow = true;
            Version++; Steps++;
            Sim.Clock = Time.time;
            for (int i = 0; i < substeps; i++) Sim.Step(dt / substeps, FluidSim.VCycles);
            if (BrN > 0)
            {
                Sim.Splat(BrA, BrB, BrC, Mathf.Min(BrN, 16));
                // (p145d: the places past sixteen in a second pass, brands.comp's sixteen at a time)
                if (BrN > 16)
                {
                    int more = Mathf.Min(BrN, BrA.Length) - 16;
                    System.Array.Copy(BrA, 16, brA2, 0, more); System.Array.Copy(BrB, 16, brB2, 0, more); System.Array.Copy(BrC, 16, brC2, 0, more);
                    Sim.Splat(brA2, brB2, brC2, more);
                }
                BrN = 0;
            }
        }

        /// <summary>What burning fragments give off in this window during its next step (Flight.FeedBrands; FluidSim.Splat).</summary>
        public int BrN;
        public readonly Vector4[] BrA = new Vector4[32], BrB = new Vector4[32], BrC = new Vector4[32];
        readonly Vector4[] brA2 = new Vector4[16], brB2 = new Vector4[16], brC2 = new Vector4[16];
        /// <summary>(p145d, Tune.PuffPlaces) How many fragments' and puffs' places a step has: 32 (two of brands.comp's passes when more
        /// than sixteen are laid) or, as until then, 16. A smoke screen's burning pellets and its burst's puffs are more than sixteen.</summary>
        public static int Places { get { return Tune.PuffPlaces > 16.5f ? 32 : 16; } }

        /// <summary>The sun and sky for this place and hour, then the lighting: a few sweeps a frame, warm-started.</summary>
        public void Relight(Vector3d sunWorld, int sweeps) { PrepareLight(sunWorld); SolveLight(sweeps); }

        /// <summary>The camera curve of composite.comp, solved for the light that gives a displayed value ((0.14.4) as Tune.FilmToe has it).</summary>
        internal static float Unfilm(float y) { return Tune.FilmToe < 0.5f && y < 0.33401725f ? Mathf.Max(y, 0f) / 1.50284092f : Unfilmed(y); }

        /// <summary>The same for the curve with its foot, which the airless blasts are shown by (Airless).</summary>
        internal static float Unfilmed(float y)
        {
            y = Mathf.Clamp01(y);
            float a = 2.51f - 2.43f * y, b = 0.03f - 0.59f * y, c = -0.14f * y;
            return (-b + Mathf.Sqrt(Mathf.Max(b * b - 4f * a * c, 0f))) / (2f * a);
        }

        static System.Reflection.FieldInfo fullSunField;
        static bool fullSunLooked;
        static float groundSunSaidAt = -1e9f, groundSunSaid = -1f;

        /// <summary>
        /// (p239, Tune.ShadowSun) The game's own sun's share of a level ground's light just now, where the sun stands sinEl high,
        /// over its share with the same lights and the sun overhead (0 to 1): what of the game's scene a smoke's shadow can take,
        /// ShadowAmb's complement with the sun high. Session 541 read the grass in one view with the sun at thirteen heights: its
        /// sun's part is 97.5 sinE grey levels (to 4% from 60 degrees down to 4) over a night's 27.4 that holds at every height,
        /// and the game fades its sun's light near the horizon itself (Sun: sunLight's intensity from its full at sinE = fadeStart
        /// to none at -fadeEnd, the full kept in its scaledSunLight). So the share is r f sinE / (1 + r f sinE), r the sun's part
        /// over the ambient's with the sun overhead (3.56 there) and f that fade.
        /// </summary>
        /// <param name="through">((0.14.4)) How much of the sun the weather's clouds let through (Overhead). A weather mod dims the
        /// game's sun only while the scene's cameras draw, and the lamp is read here after that as often as not: a cloud of smoke
        /// in the rain laid a sunny noon's black shadow. The lesser of the two is taken, so that it is never dimmed twice.</param>
        internal static float GroundSunScale(float sinEl, float through = 1f)
        {
            var sun = Sun.Instance;
            Light lit = sun != null ? sun.sunLight : null;
            if (lit == null) return sinEl > 0f ? 1f : 0f;
            if (!fullSunLooked)
            {
                fullSunLooked = true;
                fullSunField = typeof(Sun).GetField("scaledSunLight", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            }
            Light full = fullSunField != null ? fullSunField.GetValue(sun) as Light : null;
            float i0 = full != null ? Mathf.Max(full.intensity, lit.intensity) : lit.intensity;
            float f = lit.enabled && i0 > 1e-4f ? Mathf.Clamp01(lit.intensity / i0) : 0f;
            f = Mathf.Min(f, through);
            Color c = lit.color, a = RenderSettings.ambientLight;
            float lumSun = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b, lumAmb = 0.2126f * a.r + 0.7152f * a.g + 0.0722f * a.b;
            float r = Tune.ShadowSunGain > 0f ? Tune.ShadowSunGain * lumSun * i0 / Mathf.Max(lumAmb, 1e-3f) : 3.56f;
            float now = r * f * Mathf.Max(sinEl, 0f);
            float scale = r > 1e-4f ? Mathf.Clamp01(now / (1f + now) * (1f + r) / r) : 0f;
            // (what it read, when it has moved, at most every two seconds: the sun's light, its full, the ambient)
            if (Mathf.Abs(scale - groundSunSaid) > 0.02f && Time.realtimeSinceStartup - groundSunSaidAt > 2f)
            {
                groundSunSaid = scale; groundSunSaidAt = Time.realtimeSinceStartup;
                Debug.Log("[SmokeLab] the scene's shadow: the game's sun's share of the ground's light " + scale.ToString("F3") + " of its share overhead (the sun "
                          + Mathf.Asin(Mathf.Clamp(sinEl, -1f, 1f)).ToString("F3") + " rad up, its light " + lit.intensity.ToString("F3") + " of " + i0.ToString("F3")
                          + " colour " + c.r.ToString("F3") + " " + c.g.ToString("F3") + " " + c.b.ToString("F3") + ", the ambient " + a.r.ToString("F3") + " "
                          + a.g.ToString("F3") + " " + a.b.ToString("F3") + "; sun over ambient " + (lumSun * i0 / Mathf.Max(lumAmb, 1e-3f)).ToString("F3")
                          + ", r " + r.ToString("F2") + ")");
            }
            return scale;
        }

        /// <summary>(p239) The smoke's shadow's floor on the game's scene: amb (ShadowAmb) with the sun high, rising to 1 as the
        /// game's sun leaves level ground (GroundSunScale), with Tune.ShadowSun; amb as until now without.</summary>
        /// <remarks>((0.14.4) 1, no shadow laid on anything, with the mod's own "Smoke's shadow" switched off: until then only the
        /// older engine heeded that switch, as a player found.)</remarks>
        internal static float ShadowFloor(float amb, float sinEl, float through = 1f)
        {
            if (!VolumetricExplosions.Settings.Shadows) return 1f;
            float floor = Tune.ShadowSun > 0.5f ? 1f - (1f - amb) * GroundSunScale(sinEl, through) : amb;
            // ((0.14.4)) It takes light from the scene as the camera's curve sees it, and was judged by the curve with its foot, which
            // made it deeper in dark ground: the same shadow without that foot (grass, sand and concrete to a few hundredths).
            return Tune.FilmToe < 0.5f ? Mathf.Pow(floor, 1.45f) : floor;
        }

        /// <summary>
        /// The sun's irradiance and the sky's radiance at the zenith and at the horizon, for a sun this high (the sine of its
        /// elevation) over air at this pressure (Pa): a window's (PrepareLight) and, since p143, a missile trail's (Tubes).
        /// </summary>
        internal static void SunAndSky(float sinEl, float pres, out Vector3 sunE, out Vector3 skyZen, out Vector3 skyHor)
        {
            Vector3 far;
            SunAndSky(sinEl, pres, Overhead.Shade.Open, out sunE, out skyZen, out skyHor, out far);
        }

        /// <summary>
        /// The same under the weather's clouds (Overhead). What a cloud takes from the sun is not lost: a share of the whole day's
        /// light comes down through it, from all over the sky. By the rule Natural Light lights the scene by (its UnderCloud), so that
        /// smoke and rocket keep the same light: the sky's own light by as much as the clouds leave of it, and the sun's light that they
        /// stop let through by the share they let through. As far as the sky is closed it is grey, of the colour of the whole
        /// day's light, sun's and sky's together, and three times as bright overhead as at the horizon (the CIE's overcast sky,
        /// L = Lz (1 + 2 mu) / 3; in the smoke's own form, skyHor + (skyZen - skyHor) mu^0.42, the pair that sends as much light onto
        /// level ground and has as bright a mean: 0.936 and 0.026 of Lz). <paramref name="skyFar"/>: how bright far, hazy air stands
        /// at the horizon (AirBetween): the clear sky's there, or two fifths of the closed one's overhead.
        /// </summary>
        internal static void SunAndSky(float sinEl, float pres, Overhead.Shade under, out Vector3 sunE, out Vector3 skyZen, out Vector3 skyHor, out Vector3 skyFar, CelestialBody body = null)
        {
            float el = Mathf.Asin(Mathf.Clamp(sinEl, -1f, 1f)) * Mathf.Rad2Deg;
            float airMass = 1f / (Mathf.Max(sinEl, 0f) + 0.50572f * Mathf.Pow(Mathf.Max(el, 0f) + 6.07995f, -1.6364f)) * pres / 101325f;
            float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.5f, 1.5f, el));
            sunE = new Vector3(SunE0.x * Mathf.Exp(-AirExt.x * airMass), SunE0.y * Mathf.Exp(-AirExt.y * airMass), SunE0.z * Mathf.Exp(-AirExt.z * airMass)) * up;
            float sky = Mathf.Max(Mathf.Pow(Mathf.Clamp01((sinEl + 0.12f) / 0.74f), 0.8f), 0.0005f);
            WorldSky(body, pres, out skyZen, out skyHor);
            skyZen *= sky; skyHor *= sky; skyFar = skyHor;
            Vector3 clearZen = skyZen, clearHor = skyHor, clearFar = skyFar;
            if (!under.IsOpen)
            {
                float level = Mathf.Max(sinEl, 0f);
                Vector3 fromSun = sunE * level, fromSky = Mathf.PI * skyHor + (2f * Mathf.PI / 2.42f) * (skyZen - skyHor);
                Vector3 now = fromSky * Mathf.Min(1f, under.Sky) + fromSun * ((1f - under.Sun) * Mathf.Clamp01(under.Sky / (1f + 3f * level)));
                // (and the eye opened for cloud in the light itself, never to more than the clear day's light: as Natural Light does it)
                float was = Lum(fromSun + fromSky), is_ = Lum(now + fromSun * under.Sun);
                now *= Mathf.Min(under.Eye, was / Mathf.Max(is_, 1e-6f));
                Vector3 by = new Vector3(now.x / Mathf.Max(fromSky.x, 1e-6f), now.y / Mathf.Max(fromSky.y, 1e-6f), now.z / Mathf.Max(fromSky.z, 1e-6f));
                Vector3 closed = (fromSun + fromSky) * (Lum(now) / Mathf.Max(was, 1e-6f) / (Mathf.PI * 7f / 9f));
                sunE *= under.Sun;
                skyZen = Vector3.Lerp(Vector3.Scale(skyZen, by), 0.936f * closed, under.Grey);
                skyHor = Vector3.Lerp(Vector3.Scale(skyHor, by), 0.026f * closed, under.Grey);
                skyFar = Vector3.Lerp(Vector3.Scale(skyFar, by), 0.4f * closed, under.Grey);
                // (and where the weather mod has measured its clouds' own light all round: the clear sky by as much of it as shows between them, and theirs, which
                // is a sunlit wall's or a dark base's as it is there. As much opened for the eye as the light above would be)
                if (under.Round > 0f)
                {
                    float open = Mathf.Min(under.Eye, was / Mathf.Max(is_, 1e-6f)), white = open * Lum(SunE0) / Mathf.PI;
                    Vector3 level2 = white * new Vector3(under.Level.r, under.Level.g, under.Level.b), above2 = white * new Vector3(under.Above.r, under.Above.g, under.Above.b);
                    // (from level and from above, as the smoke's own sky goes over from the one to the other, with as much light on level ground)
                    skyHor = Vector3.Lerp(skyHor, clearHor * (open * under.Level.a) + level2, under.Round);
                    skyZen = Vector3.Lerp(skyZen, clearZen * (open * under.Above.a) + level2 + 0.605f * (above2 - level2), under.Round);
                    skyFar = Vector3.Lerp(skyFar, clearFar * (open * under.Level.a) + level2, under.Round);
                }
            }
            // At night the game lights its own scene with an ambient light no real night has. The smoke gets the same,
            // as a floor under the sky's light, so that it is as visible as the ground and the rocket beside it:
            // the game's ambient colour taken back through the camera curve to the luminance that displays as it.
            Color amb = RenderSettings.ambientLight.linear;
            float toScene = 1f / (0.6f / (1.2f * Mathf.Pow(2f, 14.6f)));
            var floorL = new Vector3(Unfilm(amb.r), Unfilm(amb.g), Unfilm(amb.b)) * toScene
                         * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-6f, 6f, el)));       // by day the sky model is the light
            skyZen = Vector3.Max(skyZen, floorL); skyHor = Vector3.Max(skyHor, floorL); skyFar = Vector3.Max(skyFar, floorL);
        }

        static float Lum(Vector3 c) { return 0.2126f * c.x + 0.7152f * c.y + 0.0722f * c.z; }

        /// <summary>The light that comes up from below at a place whose ground would send up so much: by as much of it as shows between the clouds under the place, and theirs (Overhead.Shade.Below).</summary>
        internal static Vector3 FromBelow(Overhead.Shade under, Vector3 ground)
        {
            if (under.Round <= 0f) return ground;
            return Vector3.Lerp(ground, ground * under.Below.a + Lum(SunE0) / Mathf.PI * new Vector3(under.Below.r, under.Below.g, under.Below.b), under.Round);
        }

        /// <summary>
        /// The sky's light overhead and at the horizon, under a high sun, on this world at this pressure. The figures are Kerbin's (a
        /// clear day's on Earth). ((0.14.4), Tune.WorldSky) Until then every world had them, scaled by its pressure in Kerbin's:
        /// over Duna next to none, so that a cloud of red dust there had pitch black sides and what light it had was blue. Now
        /// each has its own, by the two things the game itself says of a world's air: the three wavelengths it draws the sky
        /// from (what air scatters goes as their inverse fourth power: that is the colour overhead) and the light it gives the
        /// scene under that sky (that is the colour at the horizon and how much there is), both beside Kerbin's; and thinning
        /// with height from that world's own sea level. So a planet pack's worlds have theirs, and Kerbin keeps its figures.
        /// </summary>
        static void WorldSky(CelestialBody body, float pres, out Vector3 zen, out Vector3 hor)
        {
            zen = SkyZen0; hor = SkyHor0;
            float full = 101325f;
            if (Tune.WorldSky > 0.5f && body != null && body.atmosphere)
            {
                if (skyBody != body)
                {
                    skyBody = body; skyBodyZen = SkyZen0; skyBodyHor = SkyHor0;
                    Color amb = body.atmosphericAmbientColor;
                    Vector3 lit = new Vector3(Mathf.Pow(Mathf.Max(amb.r, 0f), 2.2f), Mathf.Pow(Mathf.Max(amb.g, 0f), 2.2f), Mathf.Pow(Mathf.Max(amb.b, 0f), 2.2f));
                    if (Lum(lit) > 0.002f)
                    {
                        float much = Mathf.Clamp(Lum(lit) / Lum(AmbKerbin), 0.3f, 1.5f);
                        skyBodyHor = Beside(SkyHor0, lit, AmbKerbin) * much;
                        Vector3 w = Vector3.zero;
                        try { AtmosphereFromGround air = body.afg; if (air != null) w = new Vector3(air.waveLength.r, air.waveLength.g, air.waveLength.b); } catch (Exception) { }
                        skyBodyZen = (w.x > 0.1f && w.y > 0.1f && w.z > 0.1f ? Beside(SkyZen0, Scatters(w), Scatters(WaveKerbin)) : Beside(SkyZen0, lit, AmbKerbin)) * much;
                    }
                    skyBodySea = Mathf.Clamp((float)(body.atmospherePressureSeaLevel * 1000.0), 100f, 101325f);
                }
                zen = skyBodyZen; hor = skyBodyHor; full = skyBodySea;
            }
            float air1 = Mathf.Clamp01(pres / full);
            zen *= air1; hor *= air1;
        }
        static CelestialBody skyBody; static Vector3 skyBodyZen, skyBodyHor; static float skyBodySea = 101325f;
        // (Kerbin's own two: the light its air gives the scene, 0.243 0.251 0.255 on the screen, as light, and its sky's wavelengths)
        static readonly Vector3 AmbKerbin = new Vector3(0.0445f, 0.0478f, 0.0495f), WaveKerbin = new Vector3(0.650f, 0.570f, 0.475f);
        static Vector3 Scatters(Vector3 w) { return new Vector3(Mathf.Pow(w.x, -4f), Mathf.Pow(w.y, -4f), Mathf.Pow(w.z, -4f)); }
        /// <summary>Kerbin's figure in another world's colour, as bright as it was.</summary>
        static Vector3 Beside(Vector3 figure, Vector3 its, Vector3 kerbins)
        {
            var c = new Vector3(figure.x * its.x / kerbins.x, figure.y * its.y / kerbins.y, figure.z * its.z / kerbins.z);
            return c * (Lum(figure) / Mathf.Max(Lum(c), 1e-6f));
        }
        /// <summary>(For the development build.) What a world's sky gives, as it is worked out.</summary>
        public static string SkySaid(string of)
        {
            var o = new System.Text.StringBuilder();
            foreach (CelestialBody b in FlightGlobals.Bodies)
            {
                if (b == null || !b.atmosphere) continue;
                Vector3 z, h; WorldSky(b, (float)(b.atmospherePressureSeaLevel * 1000.0), out z, out h);
                o.Append(b.bodyName + ": overhead " + z.x.ToString("F0") + " " + z.y.ToString("F0") + " " + z.z.ToString("F0") + ", horizon " + h.x.ToString("F0") + " " + h.y.ToString("F0") + " " + h.z.ToString("F0") + "; ");
            }
            return o.ToString();
        }

        /// <summary>(p169e, since session 301) The mean over this window's floor of a foam disc's cover, the disc of that radius
        /// round world: whole within 0.55 of it and gone at its rim, as view.comp draws it (uFoam); 8 by 8 points.</summary>
        public float FloorUnder(Vector3d world, float radius)
        {
            if (!(radius > 0f)) return 0f;
            Vector3 c = ToWin(world);
            float sum = 0f;
            for (int i = 0; i < 8; i++)
                for (int k = 0; k < 8; k++)
                {
                    float x = (i + 0.5f) / 8f * Size.x - c.x, z = (k + 0.5f) / 8f * Size.z - c.z;
                    sum += 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, Mathf.Sqrt(x * x + z * z) / radius));
                }
            return sum / 64f;
        }

        /// <summary>
        /// ((0.14.4), Tune.FlameNight) How far a camera is opened for a launch by night against one by day: what the flames' light is
        /// shown brighter by, on the smoke and by this mod's own lamps. The smoke's exposure is a day's (Ev100 14.6), at which a
        /// flame's light on the cloud beside it by night was as faint as by day, dark grey beside a blazing flame, while the ground
        /// round it, lit by lamps made for the night (Natural Light's, Engine Flames'), was bright. Photographs of launches by night
        /// are taken at some EV 10: 4 to 5 stops more open. By the sun's height as those lamps go: all of it with the sun 3.6
        /// degrees under the horizon, none from 11 degrees over it.
        /// </summary>
        internal static float NightOpen(float sinEl)
        {
            return Mathf.Pow(Mathf.Max(Tune.FlameNight, 1f), 1f - Mathf.Clamp01(4f * sinEl + 0.25f));
        }

        /// <summary>First half: the sun and sky, the optical volume, the sun's depth through this window alone.</summary>
        public void PrepareLight(Vector3d sunWorld)
        {
            Vector3 s = DirToWin((sunWorld - originW).normalized).normalized;
            // what the ground sends back up into the smoke's shadowed side: a launch pad is pale concrete, not grass; (p169e,
            // Tune.SeaGround) nor is the sea, dark blue-green: grass's had a blast's white disc on the sea drawn beige
            // (session 296) and lit the undersides of its spray and surge twice as much from below as the sea does
            Light.Ground = OnPad ? new Vector3(0.30f, 0.30f, 0.27f)
                         : AtSea && Tune.SeaGround > 0.5f ? new Vector3(0.04f, 0.07f, 0.08f)
                         : Tune.LooseGround > 0.5f && SmokeFlight.HostGround.x > 0f ? SmokeFlight.HostGround : new Vector3(0.13f, 0.15f, 0.09f);     // ((0.14.4) bare ground its own)
            // (since session 301, Flight.SeaFoamGround) and a blast's foam whitens the sea under it
            if (AtSea && FoamShare > 0f) Light.Ground = Vector3.Lerp(Light.Ground, FoamWhite * Vector3.one, Mathf.Clamp01(FoamShare));
            // ((0.14.4) under the weather's clouds as they stand over the middle of the window)
            Vector3 mid = Sim.Origin + 0.5f * Size, far;
            Overhead.Shade under = Overhead.At(Body, FrameToWorld(new Vector3(mid.x, Mathf.Max(mid.y, 0f), mid.z)), sunWorld);
            SunAndSky(s.y, Sim.Pres, under, out Light.SunE, out Light.SkyZen, out Light.SkyHor, out far, Body);
#if DEV
            // (a test: the smoke in a room whose walls all shine alike, so many times a white thing in the sun, over a ground as white: smoke that takes no light up must come out as bright as the walls, neither more nor less)
            if (Tune.Furnace > 0f) { Light.SunE = Vector3.zero; Light.SkyZen = Light.SkyHor = Vector3.one * (Tune.Furnace * Lum(SunE0) / Mathf.PI); Light.Ground = Vector3.one * Tune.FurnaceGround; }
#endif
            Light.SunSin = s.y;                         // (p239: the scene's shadow goes by the sun's true height)
            Light.SunShare = under.Sun;
            Light.FlameOpen = NightOpen(s.y);
            s.y = Mathf.Max(s.y, 0.03f);
            Light.SunDir = s.normalized;
            Light.Time = Sim.Time;
            Light.UpdateOptics();
        }

        /// <summary>Second half: the scattered light.</summary>
        public void SolveLight(int sweeps)
        {
            // (A new window's light starts from nothing, and four frames' worth of sweeps with the light gathered once
            // left it half dark: in the frame the follower's windows are made over the pad's cloud, 14.6 s into a
            // launch, the whole cloud went dark grey for that one frame and took six more to come back, a flash in
            // every launch film: ksp/build/run_s91, v_launch, frame 879. Tune.FirstSweeps times as many sweeps, 32 at
            // the least, with the light gathered Tune.FirstGathers times on the way.)
            if (lit) Light.Solve(sweeps, false, 1);
            else if (GentleFirst) Light.Solve(2 * sweeps, true, 1);
            else
            {
                int gathers = Mathf.Max(1, Mathf.RoundToInt(Tune.FirstGathers));
                Light.Solve(Mathf.Max(Mathf.RoundToInt(Tune.FirstSweeps * sweeps), Mathf.Max(32, 4 * sweeps)), true, gathers);
            }
            lit = true;
        }

        /// <summary>
        /// The smoke's light and what it lets through, as this game camera sees it, stopping at what the game drew.
        /// <paramref name="behind"/> is what windows further along each ray have already drawn. With <paramref name="hole"/>, this
        /// window leaves that window's box to it: part 1 draws only what is in front of the box, part 2 only what is behind.
        /// (The one-window-at-a-time way; View.cs draws all of them in one pass.)
        /// </summary>
        public void Draw(Camera cam, RenderTexture hdr, Texture depth, Texture behind = null, Window hole = null, int part = 0, bool shade = true)
        {
            var t = cam.transform;
            var par = new Vector4(1f, cam.nearClipPlane, cam.farClipPlane, SystemInfo.usesReversedZBuffer ? 1f : 0f);
            Vector3 lo = Vector3.zero, hi = Vector3.zero;
            if (hole != null && part != 0) { lo = hole.Sim.Origin - Sim.Origin; hi = lo + hole.Size; } else part = 0;
            Light.Render(hdr, ToWin(t.position), DirToWin(t.right), DirToWin(t.up), DirToWin(t.forward), Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad),
                         true, depth, par, behind, part, lo, hi, shade);
        }

        public void Release() { Light.Release(); Sim.Release(); }
    }
}
