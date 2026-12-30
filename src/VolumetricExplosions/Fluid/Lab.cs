using System;
using System.IO;
using UnityEngine;

namespace VolumetricExplosions
{
    /// <summary>
    /// At the main menu, once: the simulated air's programs are loaded and shown to the graphics driver, so that it has
    /// minutes and not seconds to make its good versions of them before the first rocket lights (SmokeFlight.Early).
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class LabEarly : MonoBehaviour
    {
        void Start()
        {
            try
            {
                Settings.Load();
                if (!Settings.Fluid) return;
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Direct3D11) return;
                if (!File.Exists(Path.Combine(SmokeLab.SmokeFlight.Dir, "kernels-windows.bundle"))) return;
                SmokeLab.SmokeFlight.Early();
                StartCoroutine(TimeCard());
            }
            catch (Exception e) { Addon.Log("the simulated air's programs could not be made ready at the main menu (" + e.Message + "): they are when a flight starts"); }
        }

        SmokeLab.SmokeFlight.CardTiming timing;
        string timingTook;

        /// <summary>
        /// The graphics card timed three times while the menu is up, seconds apart ("auto" goes by the best figure: timed
        /// once, a card that is busy with something else for a moment reads two or three times slow). Each timing is
        /// 0.6 to 2 s of steps, done a sixtieth of a second's worth a frame so that the menu goes on between them (N4,
        /// 2026-12-06: done all at once, each froze the menu).
        /// </summary>
        System.Collections.IEnumerator TimeCard()
        {
            for (int i = 0; i < 3; i++)
            {
                if (i > 0) yield return new WaitForSecondsRealtime(1.5f * i);
                if (HighLogic.LoadedScene != GameScenes.MAINMENU) yield break;
                try { timing = SmokeLab.SmokeFlight.StartTiming(); }
                catch (Exception e) { Debug.Log("[SmokeLab] the graphics card's speed could not be measured at the main menu: " + e.Message); timing = null; }
                if (timing == null) yield break;
                var wall = System.Diagnostics.Stopwatch.StartNew();
                int frames = 0;
                while (true)
                {
                    bool done;
                    try { done = timing.Run(16f); }
                    catch (Exception e) { Debug.Log("[SmokeLab] the graphics card's speed could not be measured at the main menu: " + e.Message); done = true; }
                    frames++;
                    timingTook = wall.ElapsedMilliseconds + " ms over " + frames + " frames";
                    if (done) break;
                    yield return null;
                    if (HighLogic.LoadedScene != GameScenes.MAINMENU) yield break;
                }
                Finish("at the main menu");
            }
        }

        /// <summary>The timing's figure kept if it got far enough, and its test window let go (also when the menu goes first).</summary>
        void Finish(string when)
        {
            if (timing == null) return;
            var t = timing;
            timing = null;
            t.Release();
            if (t.Done || t.Steps >= 3) SmokeLab.SmokeFlight.Record(t, t.Done ? when : when + ", cut short", timingTook);
        }

        void OnDestroy() { Finish("at the main menu"); }
    }

    /// <summary>
    /// The way from this mod to the simulated air (since 2026-11-24).
    ///
    /// Until then every fire, every smoke and every cloud of dust here was made of particles moved about by rules and
    /// drawn through a grid (Site and its parts). The files beside this one are another thing: air worked out as a fluid
    /// on the graphics card, in windows of cells that stand where something happens or go along with a rocket, lit by the
    /// sun and by its own fires and drawn in one pass (namespace SmokeLab: Flight.cs keeps the windows, FluidSim.cs steps
    /// one, Lighting.cs lights it, View.cs draws them; the programs it runs are in kernels-windows.bundle). It was built
    /// and measured against photographs and films of real launches and explosions apart from this mod, and brought in
    /// here whole, on the owner's word that the old fire and smoke were to go and this was to take their place.
    ///
    /// What it makes, where it runs: the fireball, the cloud, the burning fragments and the ground fire of every blast
    /// with two kilograms or more in it that burn (Blast), in a window of air that has room for it or a small one of
    /// its own; the dust of a blow on the ground with nothing burning, and of a building coming down where a window
    /// stands there; the smoke of rocket engines, the launch cloud and the trail (Flowing, said by Rocket Smoke nozzle
    /// by nozzle); and the smoke, the flame's heat and the dust of small things said every frame (Trail, Burning:
    /// Fragmentation's wrecks and pieces, and this mod's own flying pieces). Where there is air enough for it to work in
    /// (1 kPa), the particles lay no fire, smoke or dust of a blast at all, whatever it made of that blast: never the
    /// two side by side. What it has nothing of is the particles' still: sparks, pieces, the shock front, burn marks,
    /// what a blast does to the sea, engines' flames (while one is drawn, it draws no flame core of its own for that
    /// engine and throws no engine light), a craft's glow coming into the air, clouds, a small shell's burst, a nuclear
    /// explosion's flash (its cloud is the air's: Tune.ArmoryNukes), a battery's flash, a blast where there is no air or under water, a jet's trail of ice.
    ///
    /// It is given what this mod knows and it does not: the wind (the weather mod's, or the one made up for each place
    /// and half hour), how damp the air is (the weather mod's), the colour of the ground's dust, how sooty each blast
    /// burns (the plan's own figure), whether the pad has water, how long smoke is kept.
    ///
    /// It runs where its programs do: Direct3D 11 so far. Anywhere else, or switched off ("simulated_air" in the settings
    /// file), or stopped by an error, On is false and everything is made as it was before. How finely its air is cut is
    /// "simulated_air_quality": lowest, low, medium, high, or auto, which times the graphics card at this work when the
    /// game starts and takes the finest level it is fast enough for, or none at all on a card too slow for any.
    /// Its windows sleep while they are empty and nothing feeds them: a craft standing on the ground costs nothing.
    ///
    /// The notes in the files beside this one name pictures, films and measurements (ksp/build/run_..., research/...,
    /// proto/...): those are in the research workspace the engine was built in (with its METHOD.md), not in this
    /// repository.
    /// </summary>
    public static class Lab
    {
        static SmokeLab.SmokeFlight flight;
        static bool failed;
        // (the game's time the simulated air began this flight at: see HostFire)
        static float begun;
        /// <summary>Why it is not running, where it is not (for the settings page and the log).</summary>
        public static string Why = "";

        /// <summary>Whether the simulated air is running: blasts' fire and smoke and engines' smoke are its to make.</summary>
        public static bool On => flight != null && !flight.Broken && Settings.Fluid;

        /// <summary>
        /// Whether the engine writes its working notes to the log (each window made, merged and first lit, each blast's
        /// lamp four times a second, a nuclear cloud's top every five seconds): with the settings' "log" on, or where
        /// the test harness runs (its SmokeLabTest assembly loaded). Otherwise some hundreds of lines a launch (the
        /// release audit of 2026-12-06).
        /// </summary>
        public static bool Chatty => Settings.Log || Harness;
        static bool? harness;
        static bool Harness
        {
            get
            {
                if (harness == null)
                {
                    harness = false;
                    foreach (var a in AssemblyLoader.loadedAssemblies) if (a != null && a.name == "SmokeLabTest") { harness = true; break; }
                }
                return harness.Value;
            }
        }

        /// <summary>(The simulated air's own tick last frame, on the processor, ms: Air.LastMs includes it since it is stepped from Air.LateUpdate.)</summary>
        public static float LastMs;
        /// <summary>Under so much, nothing burns to speak of: the particles' dust and sparks are all there is to it.</summary>
        const float LeastFire = 2f;

        static int flightsTimed;
        static readonly string[] Levels = { "off", "lowest", "low", "medium", "high" };
        // The slowest the graphics card may be at the test step (SmokeLab.SmokeFlight.Measure, ms) for each level, for
        // "auto": see METHOD.md 7zg and the table beside ksp/build/run_s66 in the workspace the engine was built in. A card this slow at the test step is as slow again at a launch, where each level was flown on made-up slower cards.
        // (the same figures as each level's own SlowestMs, SmokeLab.Settings: keep them in step)
        // (Measured again on 2026-12-02, ksp/build/run_s125, this card at 3.4 ms: a launch's first 42 s at 45, 47, 54 and 61 frames a
        // second on cards 30, 10, 4 and 1 times slower; each figure below is the card on which that launch would average 50.)
        static readonly float[] SlowestFor = { float.MaxValue, 85f, 30f, 14f, 5.2f };

        /// <summary>The level the simulated air is to run at: one of Levels ("off": not at all), and why, for the log.</summary>
        internal static string Level(out string how)
        {
            string said = (Settings.FluidQuality ?? "").Trim().ToLowerInvariant();
            if (Array.IndexOf(Levels, said) > 0) { how = "named in the settings"; return said; }
            // "auto". By the card's own speed at this work: a card's memory says little, built-in graphics report half
            // the computer's as their own. Timed three times at the main menu, each for over half a second: the best
            // figure counts, and a card that was idling, or has only just been handed the programs, reads up to nine
            // times slow at first.
            float ms = SmokeLab.SmokeFlight.CardMs;
            int level = Levels.Length - 1;
            if (ms > 0f)
            {
                while (level > 0 && ms > SlowestFor[level]) level--;
                how = "auto: the graphics card takes " + ms.ToString("F1") + " ms over the test step";
            }
            else how = "auto: the graphics card could not be timed";
            // (no finer than the mod's own "quality" asks: 1 as installed)
            if (Settings.Quality < 0.55f) level = Mathf.Min(level, 2);
            else if (Settings.Quality < 0.9f) level = Mathf.Min(level, 3);
            // (and no finer than the card has memory for. A window comes to some 210 MB at the high level, 100 at medium and
            // 32 at low, and a launch holds up to twenty: at its peak high took 3.7 GB of the card over the game's own scene,
            // medium 1.7 and low 0.5 (session 264). High from 9 GB, medium from 5.)
            int mb = SystemInfo.graphicsMemorySize;
            if (mb > 0 && mb < 5000 && level > 2) { level = 2; how += ", and has " + mb + " MB"; }
            else if (mb > 0 && mb < 9000 && level > 3) { level = 3; how += ", and has " + mb + " MB"; }
            return Levels[level];
        }

        internal static void Begin(GameObject host)
        {
            flight = null;
            if (!Settings.Fluid) { Why = "switched off in the settings file (simulated_air)"; return; }
            if (failed) return;
            try
            {
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Direct3D11)
                {
                    failed = true;
                    Why = "the simulated air's programs are made for Direct3D 11 so far, and this game draws with " + SystemInfo.graphicsDeviceType;
                    Addon.Log(Why + ": fire and smoke are made as before");
                    return;
                }
                if (!File.Exists(Path.Combine(SmokeLab.SmokeFlight.Dir, "kernels-windows.bundle")))
                {
                    failed = true;
                    Why = "kernels-windows.bundle is missing from the mod's PluginData folder";
                    Addon.Log(Why + ": fire and smoke are made as before");
                    return;
                }
                // (the card timed now if it never was: the simulated air may have been switched on after the menu. Not
                // otherwise: as a flight starts every card is in the middle of loading the scene, and read five times slow.)
                if (SmokeLab.SmokeFlight.CardMs <= 0f && flightsTimed < 3)
                {
                    flightsTimed++;
                    string said = (Settings.FluidQuality ?? "").Trim().ToLowerInvariant();
                    if (Array.IndexOf(Levels, said) <= 0) SmokeLab.SmokeFlight.TimeCard("as a flight starts");
                }
                string how;
                string level = Level(out how);
                if (level == "off")
                {
                    // (not "failed": a level named in the settings brings it back at the next flight)
                    Why = "this graphics card is too slow for the simulated air (" + how + "; \"simulated_air_quality = lowest\" in the settings runs it all the same)";
                    Addon.Log(Why + ": fire and smoke are made as before");
                    return;
                }
                SmokeLab.SmokeFlight.HostQuality = level;
                var made = host.AddComponent<SmokeLab.SmokeFlight>();
                if (made.Broken)
                {
                    failed = true;
                    Why = "the simulated air could not start on this graphics card (see the log)";
                    UnityEngine.Object.Destroy(made);
                    Addon.Log(Why + ": fire and smoke are made as before");
                    return;
                }
                flight = made;
                begun = Time.time;
                // (p96: the burning fragments' pieces of the rocket, cut out of the parts that died in the blast: BrandPiece)
                SmokeLab.SmokeFlight.MakeShard = BrandPiece.Make;
                Why = "";
                Addon.Log("the simulated air is running (" + SmokeLab.SmokeFlight.S.Quality + ", " + how + ": windows of " + SmokeLab.SmokeFlight.S.Nx + " cells of " + SmokeLab.SmokeFlight.S.Cell + " m; the graphics card has "
                          + SystemInfo.graphicsMemorySize + " MB)");
            }
            catch (Exception ex)
            {
                failed = true; flight = null;
                Why = "the simulated air could not start: " + ex.Message;
                Debug.LogError("[VolumetricExplosions] " + Why + "\n" + ex);
            }
        }

        internal static void End()
        {
            // (the component goes with the Air's own object)
            flight = null;
        }

        static bool complained;
        static void Complain(Exception ex)
        {
            if (!complained) Debug.LogError("[VolumetricExplosions] the simulated air: " + ex);
            complained = true;
        }

        static float windAt = -10f;

        /// <summary>
        /// The wind the simulated air has, looked at once a second: over the ground under the craft being flown, the weather mod's
        /// (Sources.Wind) where there is one, or else the one this mod makes up for each place and half hour (Site.MadeUpWind:
        /// nine times in ten, none); none where the player asks for still air.
        /// </summary>
        static void Weather()
        {
            if (Time.time < windAt) return;
            windAt = Time.time + 1f;
            CelestialBody body = FlightGlobals.currentMainBody;
            Vessel v = FlightGlobals.ActiveVessel;
            Vector3 wind = Vector3.zero;
            if (body != null && v != null && Settings.Wind > 0f && Settings.Breeze != 0)
            {
                Vector3d at = v.CoMD;
                Vector3 up = (Vector3)FlightGlobals.getUpAxis(body, at), north = Vector3.ProjectOnPlane(body.transform.up, up).normalized, east = Vector3.Cross(up, north);
                bool said = false;
                if (Sources.Wind != null && Settings.TestWind < 0f)
                {
                    try
                    {
                        double lat = body.GetLatitude(at), lon = body.GetLongitude(at);
                        Vector3d ground = body.GetWorldSurfacePosition(lat, lon, Math.Max(body.TerrainAltitude(lat, lon, true), 0.0));
                        wind = (Vector3)Sources.Wind(ground + (Vector3d)up * 10.0, Planetarium.GetUniversalTime()).wind * Settings.Wind;
                        said = true;
                    }
                    catch (Exception) { }
                }
                if (!said)
                {
                    Site.MadeUpWind(body, at, out double angle, out float wind10);
                    wind = (east * (float)Math.Cos(angle) + north * (float)Math.Sin(angle)) * wind10;
                }
            }
            SmokeLab.SmokeFlight.HostWind = wind;
            SmokeLab.SmokeFlight.HostWindSet = true;
            // (and how damp the air is there, where a weather mod says: the water in an engine's exhaust stays cloud in damp air
            // and is gone in dry, which the simulated air works out for itself from this)
            float damp = -1f;
            if (Sources.Damp != null && body != null && v != null)
            {
                try { damp = Mathf.Clamp(Sources.Damp(v.CoMD, Planetarium.GetUniversalTime()), 0.05f, 0.99f); }
                catch (Exception) { damp = -1f; }
            }
            SmokeLab.SmokeFlight.HostHumidity = damp;
        }

        /// <summary>(Air.LateUpdate, once everything that feeds it has been said.) Its frame.</summary>
        internal static void Step()
        {
            if (flight == null) return;
            SmokeLab.SmokeFlight.HostOn = Settings.Fluid;
            if (!Settings.Fluid) { flight.Said.Clear(); flight.Puffs.Clear(); return; }
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            try { Weather(); } catch (Exception ex) { Complain(ex); }
            try { flight.Tick(); }
            catch (Exception ex) { Complain(ex); }
            LastMs = (float)((System.Diagnostics.Stopwatch.GetTimestamp() - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
        }

        /// <summary>
        /// A blast: whether its fire, its smoke and its dust are the simulated air's (the particles then lay none of them).
        /// Not a small shell's by itself (a fight sets off dozens a second), not under water, not where there is too little
        /// air, and not the warm-up's (nor a battery's flash where Tune.BatteryAir is 0); a building coming down only where a
        /// window can hold its dust.
        /// </summary>
        internal static bool Blast(Plan plan)
        {
            if (!On || plan == null) return false;
            try
            {
                if (plan.body == null) return false;
                // A building coming down (see Razing.Dust): nothing burns; a cloud of its concrete's dust as far round as the
                // stretch of it this plan is for and as high as it stood, some 4 g of fine dust for each cubic metre of that:
                // in a window that stands there, or one made for it while there is room for one more.
                if (plan.cause == Cause.Collapse)
                {
                    if (plan.warm || plan.underwater || plan.vacuum) return false;
                    if (!plan.body.atmosphere || plan.body.GetPressure(plan.body.GetAltitude(plan.world)) < 1.0) return false;
                    if (plan.dirt > 0f && plan.surfaceBelow)
                    {
                        float across = Mathf.Max(plan.reach, 3f), tall = Mathf.Clamp(plan.tall, 1f, 150f);
                        float most = Mathf.Max(plan.dust.r, Mathf.Max(plan.dust.g, plan.dust.b));
                        // (laid for as long as it falls from the height it stood, and driven out along the ground at six tenths of
                        // the speed its top comes down at: the air under a floor has nowhere else to go. Laid in a quarter of a
                        // second at 8 m/s, as a blow's dust is, it was a dome that stood and slumped: ksp/build/run_s58.)
                        // (and for a second and a half longer: the game's building stands a second before it sinks, and the
                        // cells it leaves must fill as they open. Stopped at the fall's own time, the assembly building left a
                        // hollow of clear air in the middle of its cloud, the sky showing through: ksp/build/run_s62, raze2b.)
                        float fall = Mathf.Sqrt(2f * tall / 9.81f);
                        // (Something long and low is not a building that long each way: a length of runway is two metres high
                        // and hundreds long, and was given the dust of a hall. Taken as no wider than six times its height:
                        // the assembly building, mission control and the pad's water tower are under that and as they were.)
                        float wide = Mathf.Min(across, 6f * tall);
                        // (Since 2026-11-30 the dust is laid at its weight, coarse and fine together, Tune.CollapseKg for each
                        // cubic metre the building took up, in about the air the building held, for as long as the game takes
                        // to sink it. A third heavier than the air round it, it runs out along the ground as a real collapse's
                        // cloud does, and the coarse falls out of it in its first half minute (react.comp, uDustFall). Laid at
                        // the weight of what hangs, 4 g a cubic metre, in three times the building's air and in six seconds
                        // whatever the building, it stood over the place as a heap and rose like smoke; and the assembly
                        // building, which the game sinks for longer than six seconds, left its cells open to clear air after
                        // the dust had stopped: blocks of sky with straight edges in the cloud, ksp/build/run_s98, v_building.)
                        // (The plan's reach is how far ROUND its foot this stretch of the building lies: half its width. Its
                        // foot is twice that across, and it fills about half the box that stands on that foot. Taken as the
                        // whole width, mission control's source lay inside the building, and its dust came out over the roof.)
                        float foot = 2f * wide, room = 0.5f * foot * foot * tall;
                        // (Since 2026-12-02: no more room than the ground it really stood on allows, and steelwork's dust a
                        // tenth of concrete's. A square as wide as the thing is long, half filled, is a hall: the launch
                        // pad's long tanks, 44 m by 6, its water tower and its flag pole were given 2.7 t of dust between
                        // them, and a pad fire stood in a brown column of it. ksp/build/run_s121, bench_fire_high_pad.)
                        if (SmokeLab.Tune.CollapseShare > 0.5f && Razing.Area > 0f) room *= Mathf.Clamp(2f * Razing.Area / (foot * foot), 0.02f, 1f);
                        float kg = SmokeLab.Tune.CollapseKg * room * (Razing.Steel ? SmokeLab.Tune.SteelDust : 1f);
                        float lasts = Mathf.Clamp(Razing.Sinks > 0.5f ? Razing.Sinks : fall + 1.5f, 2f, 20f);
                        float reach = Mathf.Max(wide, 0.6f * tall);
                        // (the speed at the edge of its ball, 0.6 of its reach in radius, that drives out the building's air in
                        // that time: Window.Feed makes the ball's air leave at this speed, 1.72 R^3 of it 3 / R times over a second)
                        float speed = Mathf.Clamp(room / (1.85f * lasts * reach * reach), 2f, 25f);
                        bool laid = flight.Thud(plan.body, plan.surfacePoint + plan.up * 0.2, reach, kg, speed, true, lasts, room, foot, tall);
                        if (laid) Addon.Log("something " + (Razing.Steel ? "of steel " : "") + across.ToString("F0") + " m long and " + tall.ToString("F0") + " m high came down: " + kg.ToString("F0")
                                            + " kg of dust for the simulated air, as from " + wide.ToString("F0") + " m across, over " + lasts.ToString("F1")
                                            + " s (the game sinks it for " + Razing.Sinks.ToString("F1") + "), its air driven out at " + speed.ToString("F1") + " m/s");
                        // (a building's dust is concrete and plaster, paler than the ground's: four tenths of the way to grey)
                        if (laid && most > 0.01f) SmokeLab.SmokeFlight.HostDustTint = DustOf(Color.Lerp(plan.dust, new Color(most, most, most, 1f), 0.4f));
                    }
                    // (the simulated air's or none: a long building's lengths coming down one after another were a grey wall of
                    // the particles' dust across the picture behind the simulated air's blast, ksp/build/run_s55)
                    return true;
                }
                // (p169e, Tune.SeaAir: a blast in the sea throws its water up in the simulated air, and nothing else of it is made
                // there: Sea. The particles then draw only its jets' streaks, SiteBlasts.Splash. Not a small shell's, a fight's.)
                bool sea = SmokeLab.Tune.SeaAir > 0.5f && plan.water && !plan.warm && !plan.vacuum && !plan.small && plan.tint != 3;
                if (sea && plan.underwater)
                {
                    try { plan.seaAir = Sea(plan, false); }
                    catch (Exception ex) { Complain(ex); plan.seaAir = false; }
                    return plan.seaAir;
                }
                // (a small shell's burst by itself: the particles' still, a fight sets off dozens a second)
                if (plan.warm || plan.underwater || plan.vacuum || plan.small) return false;
                // (p201, Tune.BatteryAir: tint 3 is a battery's or a probe core's flash, Plan.What's charge over 40 with nothing
                // that burns, its flash as a fire of so many kilograms, little soot (p201b: its smoke white). Since 2026-12-14 the simulated air's
                // as any blast's, from those figures: its fire, its smoke and the dust its blow throws up; the particles draw only
                // its blue-white sparks and its pieces. Left to the particles until then, a Kerbal X's Z-400 batteries breaking
                // off alone in a runway crash each laid the particles' whole blast, 1,000 to 2,400 grey puffs and burning pieces
                // trailing more, beside the simulated air's black columns: the owner's "remnants of the old smoke engine",
                // ksp/build/run_s391, n2, n3 and n6.)
                if (plan.tint == 3 && SmokeLab.Tune.BatteryAir < 0.5f) return false;
                // (where the air is too thin for the simulated air to work in, the particles' still: see SmokeFlight.Burst)
                if (!plan.body.atmosphere || plan.body.GetPressure(plan.body.GetAltitude(plan.world)) < 1.0) return false;
                Tint(plan.body, plan.world, plan.paved);
                // (how sooty it burns: the plan's own figure, 0.8 for fuel with its oxidiser, which is what the simulated air's fire was
                // measured as. Any blast with two kilograms or more that burn gets a fireball, in a window that has room for it or,
                // failing one, a small window of its own.)
                // A warhead's or a bomb's high explosive (the plan's "explosive", kilograms of TNT; "detonated", its share of the
                // fireball): a kilogram of it makes about the fireball a kilogram of fuel with its oxidiser does (3.6 m across
                // times the cube root, the plan's own law, against 3.9 times the 0.32th power), over sooner, and thick black
                // smoke at once (TNT has too little oxygen in it to burn its carbon); no burning pieces, no fire left lying.
                // What a blast on the ground throws up, by the plan's "dirt" (less off paving, more for an explosive, which
                // digs): fine dust enough to hang, a gram to each cubic metre of the blast's reach, thirty for an explosive.
                float bang = Mathf.Clamp01(plan.detonated);
                // (the settings' "How big explosions are", 0.3 to 3. The particles' blasts are drawn so much wider; the simulated air's fire is
                // worked out from what burns, so it is laid as if the cube of that times as much had gone up: about that much wider, and
                // longer-lived, smokier and hotter as a bigger blast is. Until 0.14.2 the slider reached only its dust here, and a tester
                // found the blasts "kinda small" even with it at the most, 2026-12-11.)
                float grown = Mathf.Pow(Mathf.Clamp(Settings.Size, 0.1f, 3f), 3f);
                float kgs = (plan.fire + plan.explosive) * grown;
                // (p233, Tune.FuelSoot: a propellant's soot cut by so much, an explosive's not: see Tune)
                float sooty = Mathf.Lerp(Mathf.Clamp(plan.soot / 0.8f, 0.03f, 1.25f) * (plan.tint == 1 ? 1f : SmokeLab.Tune.FuelSoot), 1.5f, bang);
                // (Solid propellant burns nearly clean: its smoke is alumina, white, and what carbon its binder holds is
                // burnt by its own oxidiser. The plan's figure for it, 0.5, was the particles' shade of grey; taken as soot it
                // made a quarter of the cloud's hiding power black, and a cloud of which a fifth of the light is taken in at
                // each grain sends back four tenths of what falls on it: dark grey, where such a blast's cloud is white-grey.
                // A fifth of that figure leaves a twentieth: six tenths sent back.)
                if (plan.tint == 1 && bang <= 0.5f) sooty *= SmokeLab.Tune.SolidSoot;
                float dirt = plan.dirt > 0f && plan.ground && !plan.water ? Mathf.Lerp(0.001f, 0.03f, bang) * plan.reach * plan.reach * plan.reach * Mathf.Min(plan.dirt, 2f) : 0f;
                // (p96: what the parts that died in it looked like, of which its burning fragments are pieces: BrandPiece)
                System.Collections.Generic.List<object> shells = null;
                if (plan.wreck != null && SmokeLab.Tune.BrandShards > 0.5f)
                    foreach (Death d in plan.wreck)
                        if (d != null && (d.shells ?? d.looks) != null)                       // (p115: its looks where no shells were kept)
                            foreach (Shell s in d.shells ?? d.looks)
                            {
                                if (shells == null) shells = new System.Collections.Generic.List<object>();
                                if (s != null && shells.Count < 16) shells.Add(s);
                            }
                // (p201b, Tune.BatteryWhite: a battery's smoke a white haze with its little soot, as a solid motor's)
                float pale = plan.tint == 3 ? Mathf.Clamp01(SmokeLab.Tune.BatteryWhite) : 0f;
                bool burns = kgs >= LeastFire && flight.Burst(plan.body, plan.world, kgs, plan.tint == 1 && bang <= 0.5f, plan.velocity, false, sooty, bang, dirt, shells, pale);
                // (p169e: at the sea's surface its water too, in the fire's window where it burns)
                if (sea && plan.ground)
                {
                    try { plan.seaAir = Sea(plan, burns); }
                    catch (Exception ex) { Complain(ex); plan.seaAir = false; }
                }
                bool thudded = false;
                // Nothing burning: what the blow throws up off the ground. Fine dust enough to hang, some 8 g for each cubic
                // metre of the blow's reach; driven out at a seventh of the speed it struck at. (An
                // empty craft dropped on soil throws up dust, no fire and no smoke: see Plan.What. At 0.4 g, first flown, a
                // 36 t rocket coming down flat at 24 m/s raised a puff that could not be seen from 300 m: run_s51, mempty.)
                if (!burns && plan.dirt > 0f && plan.ground && !plan.water && plan.surfaceBelow)
                {
                    // (and by the energy of the blow, where something struck the ground: half a kilogram to the megajoule. One plan
                    // is every part that died within some metres in one frame, a whole rocket coming down flat, and its reach says
                    // how heavy that was: Plan.What has reach = 1 + 1.1 x the cube root of the tonnes + 0.03 x the speed.)
                    float speed = Mathf.Min(plan.impact, 150f);
                    float tonnes = Mathf.Pow(Mathf.Max((plan.reach / Mathf.Max(Settings.Size, 0.1f) - 1f - 0.03f * speed) / 1.1f, 0f), 3f);
                    float megajoules = 0.5f * tonnes * 1000f * speed * speed * 1e-6f;
                    float kg = Mathf.Min(plan.dirt, 2f) * (0.008f * plan.reach * plan.reach * plan.reach + 0.5f * megajoules);
                    thudded = flight.Thud(plan.body, plan.surfacePoint + plan.up * 0.2, plan.reach, kg, Mathf.Clamp(0.15f * plan.impact, 2f, 10f));
                }
                // (p201: a battery's flash, now the simulated air's, said, as the particles' were counted in the patches' notes)
                if (plan.tint == 3)
                    Addon.Log("a battery's flash, " + plan.fire.ToString("F1") + " kg as a fire, is the simulated air's: " + (burns ? "a fireball of " + kgs.ToString("F1") + " kg" : thudded ? "the dust its blow throws up" : "nothing of it laid"));
                // (p169, Tune.BlastVapour 1: what blew out that does not burn here is the simulated air's too where it can be laid;
                // else the particles' cold white cloud, as before. Until p169 nothing at all was drawn for it here.)
                if (SmokeLab.Tune.BlastVapour > 0.5f && SmokeLab.Tune.BlastVapour < 1.5f && plan.vapour > 0.5f)
                {
                    try { plan.vapourAir = Vapour(plan, burns || thudded, burns ? kgs : 0f); }
                    catch (Exception ex) { Complain(ex); plan.vapourAir = false; }
                }
                // Its fire, smoke and dust are the simulated air's here whatever that made of them: the particles lay none. (A
                // blast it had refused, as the scene began, burnt on the pad as the old fire under the old black smoke: run_s51,
                // msleep.)
                return true;
            }
            catch (Exception ex) { Complain(ex); return false; }
        }

        /// <summary>
        /// (p169e, 2026-12-07) A blast in the sea or at its surface, for the simulated air (Tune.SeaAir). Its splash's reach and jets as
        /// the particles' splash reckons them (SiteBlasts.Splash, which now draws only their streaks, these same jets: the plan's
        /// seaJets): as wide as its fireball would have been in the air, the less the deeper it went off (none from 30 m down);
        /// 7 to 16 jets, a quarter of them and one more up the middle and the tallest (3 to 5.5 times the reach under the water,
        /// to 4.5 at the surface), the rest out every way 1.2 to 2.8 times; under the water each as grey as the explosive's gas
        /// makes it, up to 0.46 (the particles' VentDark times PlumeGrey). Its fine water Tune.SeaWater kg for each kg of TNT (a kg
        /// of fuel as a tenth of one), and under the water Tune.SeaSoot of an explosive's kilograms as the soot its gas brings up.
        /// Laid by the window over it (Flight.Spout), the fire's where it burns (<paramref name="burning"/>: it waits for that
        /// window). True if a window takes it (or one is coming for its fire). The same jets at the same place whenever it is
        /// flown (Settings.TestSeed above 0: by that), as a jet of earth out of a crater's (p136).
        /// </summary>
        static bool Sea(Plan plan, bool burning)
        {
            if (!plan.surfaceBelow || plan.body == null || !plan.body.atmosphere) return false;
            float depth = Mathf.Max(0f, (float)Vector3d.Dot(plan.surfacePoint - plan.world, plan.up));
            if (depth > 30f) return false;                                   // (too deep to break the surface: as the particles' splash)
            float size = Settings.Size;
            float charged = plan.charge > 0.5f ? size * 1.75f * Mathf.Pow(plan.charge, 0.29f) : 0f;
            if (plan.explosive > 0.001f) charged = Mathf.Max(charged, size * 3.2f * Mathf.Pow(plan.explosive, 1f / 3f));
            float reach = Mathf.Max(Mathf.Max(plan.reach, plan.radius), Mathf.Min(charged, 45f)) * (1f - depth / 40f);
            if (!(reach > 0.5f)) return false;
            bool under = plan.underwater || plan.drowned > 0.3f;
            float vented = under && plan.explosive > 0.001f ? 10f * plan.explosive / (10f * plan.explosive + plan.charge) : 0f;
            int jets = Mathf.Clamp(7 + (int)(0.3f * reach), 7, 16);
            double lat = plan.body.GetLatitude(plan.surfacePoint, false), lon = plan.body.GetLongitude(plan.surfacePoint, false);
            var luck = new System.Random(Settings.TestSeed > 0f ? unchecked((int)Settings.TestSeed * 7919) : unchecked((int)(lat * 1e7) * 31 + (int)(lon * 1e7)));
            Func<float, float, float> Luck = (lo, hi) => lo + (hi - lo) * (float)luck.NextDouble();
            plan.seaTurn = new float[jets]; plan.seaTilt = new float[jets]; plan.seaHigh = new float[jets]; plan.seaGrey = new float[jets];
            for (int j = 0; j < jets; j++)
            {
                bool middle = j < 1 + jets / 4;
                plan.seaTurn[j] = Luck(0f, 2f * Mathf.PI);
                plan.seaTilt[j] = middle ? Luck(1.3f, 1.55f) : Luck(0.75f, 1.25f);
                plan.seaHigh[j] = middle ? Luck(3f, under ? 5.5f : 4.5f) : Luck(1.2f, 2.8f);
                plan.seaGrey[j] = vented > 0f ? 0.65f * 0.7f * Luck(0f, 1f) : 0f;
            }
            plan.seaJets = jets; plan.seaReach = reach; plan.seaUnder = under;
            // The air's: the tallest first, each from its root towards the top of its water's flight: the chord, which stands half
            // as steep as the water is thrown (tan = tan(tilt) / 2).
            var order = new int[jets];
            for (int j = 0; j < jets; j++) order[j] = j;
            Array.Sort(order, (a, b) => plan.seaHigh[b].CompareTo(plan.seaHigh[a]));
            float g = Mathf.Max(plan.gravity, 0.5f);
            var s = new SmokeLab.Spout
            {
                Body = plan.body, Lat = lat, Lon = lon, Alt = plan.body.GetAltitude(plan.surfacePoint), Reach = reach, Under = under,
                Ways = new Vector3[jets], Long = new float[jets], High = new float[jets], Grey = new float[jets], Speed = new float[jets]
            };
            for (int k = 0; k < jets; k++)
            {
                int j = order[k];
                float tilt = plan.seaTilt[j], turn = plan.seaTurn[j], high = reach * plan.seaHigh[j], chord = Mathf.Atan(0.5f * Mathf.Tan(tilt));
                s.Ways[k] = new Vector3(Mathf.Cos(turn) * Mathf.Cos(chord), Mathf.Sin(chord), Mathf.Sin(turn) * Mathf.Cos(chord));
                s.Long[k] = high / Mathf.Sin(chord);
                s.High[k] = high;
                s.Grey[k] = plan.seaGrey[j];
                s.Speed[k] = Mathf.Sqrt(2f * g * high) / Mathf.Sin(tilt);
            }
            s.Top = Mathf.Sqrt(2f * s.High[0] / g);
            float tnt = plan.explosive + 0.1f * Mathf.Max(plan.charge, plan.fire);
            s.Water = Mathf.Max(SmokeLab.Tune.SeaWater, 0f) * tnt;
            s.Soot = vented > 0f ? Mathf.Max(SmokeLab.Tune.SeaSoot, 0f) * plan.explosive : 0f;
            s.Tnt = tnt; s.Depth = depth;                                    // (p173, Tune.SeaParts: what its drops are thrown by)
            if (!(s.Water > 0f)) return false;
            return flight.Spout(s, burning);
        }

        /// <summary>
        /// (p169, 2026-12-06) A blast's vapour for the simulated air: the plan's oxidiser spilt and gas let out as the heat they take
        /// from the air (Tune.VapourOxCold, VapourGasCold J a kilogram), in which the air's own water condenses as a cold fog, and its
        /// liquid that does not burn here as fine drops (Tune.VapourMist of it), in a ball as wide as the particles' cloud
        /// (SiteBlasts.Vapour's reach), laid on the ground as a dome where the blast is lower than that over it. True if it was
        /// taken (laid where a window holds it, or one is coming, <paramref name="coming"/>, for the blast's fire or dust, or one
        /// could be made on the ground under it; or taken by the blast's own fire, <paramref name="fireKg"/> kilograms burning in
        /// the simulated air, where its fireball is as wide as the vapour's ball).
        /// </summary>
        static bool Vapour(Plan plan, bool coming, float fireKg)
        {
            float cold = Mathf.Max(SmokeLab.Tune.VapourOxCold, 0f) * Mathf.Max(plan.spilt, 0f) + Mathf.Max(SmokeLab.Tune.VapourGasCold, 0f) * Mathf.Max(plan.gasOut, 0f);
            float drops = 1000f * Mathf.Clamp01(SmokeLab.Tune.VapourMist) * Mathf.Max(plan.wet, 0f);
            if (!(cold > 0f || drops > 0f)) return false;
            // (most of it liquid hydrogen boiling off, whose cold cloud rises: the particles' cloud, which the simulated air cannot be)
            if (plan.light > 0.5f * plan.vapour) return false;
            float reach = Mathf.Min(30f, Settings.Size * 1.3f * Mathf.Pow(plan.vapour, 0.3f));
            bool onGround = plan.surfaceBelow && plan.height < reach;
            // (p169d) The blast's own fire, where it burns in the simulated air, takes what of the vapour lies inside its fireball:
            // the oxidiser boils off into the flame and the fuel's drops burn in it, and none of that is seen (no photograph of a
            // burning spill shows the fog inside the fire). Laid there as cold and as drops of water (p169c) it slowed the fire's
            // burning while its pool went on feeding it fuel: the fire spill burnt a sixth more fuel, later, and the crash's fire was
            // still burning at its top at 6 s where its white cap was (sessions 278 and 279: xr1, xc1). The rest, outside the
            // fireball, is laid in the shell round it (Flight.Mist.Hollow); all of it where the fireball is as wide as its ball (its
            // dome on the ground), and the particles lay none of it either.
            float ball = reach * (onGround ? 1.26f : 1f), fireR = fireKg > 0f ? 0.5f * SmokeLab.Blast.FireballOf(fireKg) : 0f;
            string what = "a blast's vapour (" + plan.vapour.ToString("F0") + " kg: oxidiser spilt " + plan.spilt.ToString("F0") + ", gas " + plan.gasOut.ToString("F0")
                          + ", liquid " + plan.wet.ToString("F0") + ")";
            if (fireR >= ball)
            {
                Addon.Log(what + " taken by its fire: a fireball " + (2f * fireR).ToString("F0") + " m across, its ball " + (2f * ball).ToString("F0") + " m");
                return true;
            }
            float outside = 1f - fireR * fireR * fireR / (ball * ball * ball);
            cold *= outside; drops *= outside;
            Vector3d up = plan.up;
            // (it keeps most of the wreck's motion, as the particles' does; along the ground only, where it lies on it)
            Vector3 drift = 0.8f * (Vector3)plan.velocity;
            if (onGround) drift = Vector3.ProjectOnPlane(drift, (Vector3)up);
            bool laid = flight.Vapour(plan.body, onGround ? plan.surfacePoint + up * 0.2 : plan.world, drift, reach, cold, drops, onGround, coming, fireR);
            if (laid) Addon.Log(what + " for the simulated air: " + (cold / 1e6f).ToString("F1") + " MJ taken from the air, "
                                + (drops / 1000f).ToString("F1") + " kg of fine drops, " + reach.ToString("F1") + " m round" + (onGround ? ", on the ground" : "")
                                + (coming ? ", in the blast's window" : "")
                                + (fireR > 0f ? "; outside its fireball, " + (2f * fireR).ToString("F0") + " m across, which takes " + (100f * (1f - outside)).ToString("F0") + "% of it" : ""));
            return laid;
        }

        /// <summary>
        /// The simulated air's dust drawn in the ground's colour there: its hue the ground's as it looks on the screen (Plan.Ground),
        /// and light, as fine dust in the sun is beside the ground it came off.
        /// </summary>
        static void Tint(CelestialBody body, Vector3d world, bool paved)
        {
            Color seen = Plan.Ground(body, world, paved);
            SmokeLab.SmokeFlight.HostDustTint = DustOf(seen);
        }
        static float tintAt = -10f;

        /// <summary>
        /// What the simulated air is told of a dust's colour: how much of the light a grain of it sends on in each colour (the
        /// rest it takes in), which for a cloud to look as dust does must be near one in every colour: 0.97 in the ground's
        /// strongest colour and no less than 0.7 of that in its weakest. (The ground's own colour scaled to 0.8, first flown,
        /// made a thick cloud of it dark grey: light goes from grain to grain many times in a cloud, and loses that share each time.)
        /// </summary>
        static Vector3 DustOf(Color ground)
        {
            float most = Mathf.Max(ground.r, Mathf.Max(ground.g, ground.b));
            if (most <= 0.01f) return new Vector3(0.97f, 0.92f, 0.84f);
            return new Vector3(Sends(ground.r / most), Sends(ground.g / most), Sends(ground.b / most));
        }
        static float Sends(float share) => 0.97f * (1f - 0.3f * (1f - Mathf.Clamp01(share)));

        // ---- engines

        static readonly SmokeLab.Exhaust[] kinds = new SmokeLab.Exhaust[8];
        static readonly float[] kindMuch = new float[8];

        /// <summary>What an engine burning this sends out (the fuel as Exhaust.tint has it for engines), making so many times its usual smoke.</summary>
        static SmokeLab.Exhaust Kind(int fuel, float much)
        {
            if (fuel < 0 || fuel >= kinds.Length) fuel = 0;
            much = Mathf.Round(Mathf.Clamp(much, 0f, 4f) * 20f) / 20f;
            if (kinds[fuel] != null && kindMuch[fuel] == much) return kinds[fuel];
            SmokeLab.Exhaust was;
            switch (fuel)
            {
                case 1: was = SmokeLab.Exhaust.Solid; break;
                case 2: case 4: was = SmokeLab.Exhaust.Clean; break;
                case 5: was = SmokeLab.Exhaust.Methalox; break;
                case 6: was = SmokeLab.Exhaust.Storable; break;
                default: was = SmokeLab.Exhaust.Kerolox; break;
            }
            kinds[fuel] = much == 1f ? was : was.Times(much);
            kindMuch[fuel] = much;
            return kinds[fuel];
        }

        /// <summary>(Sources.Flowing.) A rocket engine's nozzle this frame. True if the simulated air is running where it is: there is air there to hold smoke.</summary>
        internal static bool Flowing(in Nozzle n)
        {
            if (!On) return false;
            try
            {
                CelestialBody body = FlightGlobals.currentMainBody;
                if (body == null || !body.atmosphere || body.GetPressure(body.GetAltitude(n.rim)) < 1.0) return false;
                Vector3 along = (Vector3)n.along;
                if (along.sqrMagnitude < 1e-6f) return false;
                // (the ground under the craft being flown, looked at every two seconds: what its jet raises off bare ground is that ground's dust)
                if (n.flown && Time.time - tintAt > 2f) { tintAt = Time.time; Tint(body, n.rim, false); }
                flight.Said.Add(new SmokeLab.Jet
                {
                    Pos = n.rim, Dir = along.normalized, Mdot = Mathf.Max(0f, n.flow), Ve = Mathf.Max(n.speed, 300f),
                    Kind = Kind(n.fuel, n.smoke <= 0f && n.flow > 0f ? 0f : n.smoke), Vel = (Vector3)n.going, Active = n.flown,
                    Elsewhere = SmokeLab.OtherFlames.At((Vector3)n.rim),
                });
                return true;
            }
            catch (Exception ex) { Complain(ex); return false; }
        }

        /// <summary>
        /// (p142, Tune.ArmoryAir; for Volumetric Armory.) A BD Armory missile's or rocket's motor this frame, as a nozzle (not the
        /// flown craft's: no window is placed for it as for that craft's engines), with the id its owner says it to Sources.Burning by.
        /// Said to the simulated air only where a window that takes sources holds it; where none does, it is being launched (lit
        /// a moment ago: never as it flies on, or a missile skimming the ground had a window made under it every tenth of a second,
        /// 49 in its first three seconds, session 229's first try) and it burns within 0.2 of a window's height of the ground, a
        /// small window is made on the ground under it for its launch cloud (SmokeFlight.LaunchAt).
        /// True if the simulated air lays its smoke: a window laid it the frame before (Window.Laid), or one was made for it just
        /// now. Its owner then gives the old particle engine its flame alone. (p142b) A nozzle just out of the windows is said as a
        /// tail (Jet.Tail), whose hand-over only a window lays, and false is answered: the old engine lays the trail from there on.
        /// </summary>
        internal static bool Missile(in Nozzle n, int id, bool launching)
        {
            if (!On || SmokeLab.Tune.ArmoryAir < 0.5f || id == 0 || n.flow <= 0f) return false;
            try
            {
                CelestialBody body = FlightGlobals.currentMainBody;
                if (body == null || !body.atmosphere || body.GetPressure(body.GetAltitude(n.rim)) < 1.0) return false;
                Vector3 along = (Vector3)n.along;
                if (along.sqrMagnitude < 1e-6f) return false;
                bool made = false, tail = false;
                if (!flight.Lays(n.rim))
                {
                    made = launching && flight.LaunchAt(body, n.rim) != null && flight.Lays(n.rim);
                    if (!made)
                    {
                        // (p142b, Tune.ArmoryTail: a nozzle just out of the window is said to it all the same, as a tail, while
                        // a window comes within 60 m: the window lays its jet from the hand-over on wherever that is still
                        // inside it, and the host the trail from the nozzle on)
                        if (SmokeLab.Tune.ArmoryTail < 0.5f || !flight.Lays(n.rim, 60f)) return false;
                        tail = true;
                    }
                }
                flight.Said.Add(new SmokeLab.Jet
                {
                    Pos = n.rim, Dir = along.normalized, Mdot = n.flow, Ve = Mathf.Max(n.speed, 300f),
                    Kind = Kind(n.fuel, n.smoke), Vel = (Vector3)n.going, Active = false, Id = id, Tail = tail,
                });
                return !tail && (made || SmokeLab.Window.Laid.Contains(id));
            }
            catch (Exception ex) { Complain(ex); return false; }
        }

        /// <summary>
        /// (p143, Tune.ArmoryTubes; for Volumetric Armory.) A BD Armory missile's or rocket's motor this frame where no window lays
        /// its smoke (Missile said false): its trail is laid by this engine's tubes (SmokeLab.Tubes: a chain of Gaussian tubes along
        /// its way, not simulated), with the white smoke its exhaust carries, from its nozzle (<paramref name="nozzle"/>: its radius,
        /// m) on. True if it was: its owner then gives the old particle engine its flame alone. Only where the simulated air's
        /// picture is drawn in one pass (Settings.OnePass), which is where the trails are laid into it.
        /// </summary>
        internal static bool Tube(in Nozzle n, int id, float nozzle)
        {
            if (!On || SmokeLab.Tune.ArmoryTubes < 0.5f || id == 0 || n.flow <= 0f) return false;
            var s = SmokeLab.SmokeFlight.S;
            if (s == null || !s.Enabled || !s.Draw || !s.OnePass || !SmokeLab.SmokeFlight.HostOn) return false;
            try
            {
                CelestialBody body = FlightGlobals.currentMainBody;
                if (body == null || !body.atmosphere || body.GetPressure(body.GetAltitude(n.rim)) < 1.0) return false;
                var kind = Kind(n.fuel, n.smoke);
                if (kind.White <= 0f) return false;
                return flight.Tubes.Feed(id, body, n.rim, n.going, n.flow * kind.White, nozzle);
            }
            catch (Exception ex) { Complain(ex); return false; }
        }

        /// <summary>
        /// (p144, Tune.ArmoryFlares; for Volumetric Armory.) A BD Armory flare burning this frame: its trail of white smoke laid by this
        /// engine's tubes (as a missile's, Tube, but from the flare on: no jet), <paramref name="white"/> grams of it a second, as wide
        /// as <paramref name="r0"/> (m) as it leaves the flare. True if it was: its owner then gives the old particle engine its flame
        /// alone. Only where the simulated air's picture is drawn in one pass (Settings.OnePass), as Tube.
        /// </summary>
        internal static bool FlareTube(Vector3d at, Vector3d going, int id, float white, float r0)
        {
            if (!On || SmokeLab.Tune.ArmoryTubes < 0.5f || SmokeLab.Tune.ArmoryFlares < 0.5f || id == 0 || white <= 0f) return false;
            var s = SmokeLab.SmokeFlight.S;
            if (s == null || !s.Enabled || !s.Draw || !s.OnePass || !SmokeLab.SmokeFlight.HostOn) return false;
            try
            {
                CelestialBody body = FlightGlobals.currentMainBody;
                if (body == null || !body.atmosphere || body.GetPressure(body.GetAltitude(at)) < 1.0) return false;
                return flight.Tubes.FeedFlare(id, body, at, going, white, r0);
            }
            catch (Exception ex) { Complain(ex); return false; }
        }

        /// <summary>
        /// (p154, Tune.ArmoryNukes) A nuclear explosion (Air.LayNuke: BD Armory's, through Sources.Nuke): its cloud, its stem and its
        /// skirt simulated in a chain of windows of this engine's own (SmokeFlight.Nuke), the old engine's numbers for it handed on
        /// (Site.Nuclear: its fireball's size, how high it went off, how far the ground takes its blast and gives it dust, how far
        /// out its front lifts dust and where its rise has its top stop). True if they are: the old engine then lays only its flash,
        /// its light, its front and the cloud of condensation behind that. Not in a vacuum or in space, not under water, not where
        /// the simulated air is off or not drawn, and not while another is (one at a time: Tune.NukeLife).
        /// </summary>
        internal static bool Nuke(Plan plan, Site.Nuclear n)
        {
            if (!On || plan == null || n == null || SmokeLab.Tune.ArmoryNukes < 0.5f) return false;
            var s = SmokeLab.SmokeFlight.S;
            if (s == null || !s.Enabled || !s.Draw || !SmokeLab.SmokeFlight.HostOn) return false;
            if (n.vacuum || n.space || plan.underwater || plan.body == null || !plan.body.atmosphere) return false;
            try
            {
                float skirt = n.skirt ? Mathf.Min(Mathf.Min(n.groundReach, 12f * n.Rmax), 2000f) : 0f;
                return flight.Nuke(plan.body, plan.world, n.kt, n.Rmax, n.tlum, n.height, n.couple, n.dirt, n.groundKnown, n.water, n.groundWorld, n.zStop + n.bStop, skirt);
            }
            catch (Exception ex) { Complain(ex); return false; }
        }

        /// <summary>
        /// (p153, Tune.ArmoryLeaks; for Volumetric Armory, and the test harness's made-up leaks.) A fuel leak this frame where the
        /// air it goes through breaks it into a mist: <paramref name="kgs"/> kilograms of it a second, sprayed from
        /// <paramref name="at"/> (the game's world) by a craft going so (over the ground), as wide as <paramref name="r0"/> (m) as it
        /// leaves the hole, in air at <paramref name="tempK"/> (K; 0: the world's air there). Its mist laid by this engine's tubes as a
        /// white trail that evaporates (Tubes.FeedLeak). True if it was: its owner then hides BD Armory's own spray and tells the
        /// old engine nothing. Only where the simulated air's picture is drawn in one pass (Settings.OnePass), as Tube.
        /// </summary>
        internal static bool Leak(Vector3d at, Vector3d going, int id, float kgs, float r0, float tempK)
        {
            if (!On || SmokeLab.Tune.ArmoryTubes < 0.5f || SmokeLab.Tune.ArmoryLeaks < 0.5f || id == 0 || kgs <= 0f) return false;
            var s = SmokeLab.SmokeFlight.S;
            if (s == null || !s.Enabled || !s.Draw || !s.OnePass || !SmokeLab.SmokeFlight.HostOn) return false;
            try
            {
                CelestialBody body = FlightGlobals.currentMainBody;
                if (body == null || !body.atmosphere) return false;
                double alt = body.GetAltitude(at), p = body.GetPressure(alt);
                if (p < 1.0) return false;
                float t = tempK > 1f ? tempK : (float)body.GetTemperature(alt);
                return flight.Tubes.FeedLeak(id, body, at, going, kgs, r0, (float)p, t);
            }
            catch (Exception ex) { Complain(ex); return false; }
        }

        /// <summary>
        /// (p145, Tune.ArmoryScreens; for Volumetric Armory.) A BD Armory smoke screen's canister this frame, <paramref name="since"/>
        /// seconds after it began to pour: its smoke laid into the simulated air where a window holds it, or in a small window made
        /// for it on the ground under it at its first moment (SmokeFlight.Screen). True if it was: its owner then tells the old
        /// particle engine nothing of it, and hides BD Armory's own.
        /// </summary>
        internal static bool Screen(Vector3d at, Vector3d going, int id, float since)
        {
            if (!On || SmokeLab.Tune.ArmoryScreens < 0.5f || id == 0) return false;
            try
            {
                CelestialBody body = FlightGlobals.currentMainBody;
                if (body == null || !body.atmosphere || body.GetPressure(body.GetAltitude(at)) < 1.0) return false;
                return flight.Screen(body, at, (Vector3)going, id, since);
            }
            catch (Exception ex) { Complain(ex); return false; }
        }

        /// <summary>
        /// (p146, Tune.ArmoryFires, ArmorySoot) A BD Armory fire on a part this frame, before it is said to Sources.Burning: at
        /// (the game's world), its craft's velocity over the ground, its flame's radius (m) and how far it has grown (0 to 1).
        /// 1: a window that takes sources holds it, or one was made for it on the ground under it (it stands still near the
        /// ground: Flight.FireAt): say it to Burning as before, and HostFire lays it. 2: it moves, no window holds it, and its
        /// soot was laid as a dark tube from it on (Tubes.FeedSoot), or (p151, Tune.ArmoryFireColumn) it stands still, no
        /// window holds it, and its soot was laid as a rising column (Tubes.FeedColumn): say its flame alone to Burning. 0:
        /// neither (the old engine's, as before).
        /// </summary>
        internal static int ArmoryFire(Vector3d at, Vector3d going, int id, float size, float grow)
        {
            if (!On || id == 0 || SmokeLab.Tune.HostFires < 0.5f) return 0;
            try
            {
                CelestialBody body = FlightGlobals.currentMainBody;
                if (body == null || !body.atmosphere || body.GetPressure(body.GetAltitude(at)) < 1.0) return 0;
                if (flight.Lays(at)) return 1;
                float speed = (float)going.magnitude;
                var s = SmokeLab.SmokeFlight.S;
                bool tubes = SmokeLab.Tune.ArmorySoot > 0.5f && SmokeLab.Tune.ArmoryTubes > 0.5f && s != null && s.Enabled && s.Draw && s.OnePass
                    && SmokeLab.SmokeFlight.HostOn;
                if (SmokeLab.Tune.ArmoryFires > 0.5f && speed < SmokeLab.Tune.ArmoryFireStill)
                {
                    // (p151, Tune.ArmoryFireColumn: its soot a column of tubes rising by the plume's laws, its flame the old engine's:
                    // kerosene burning at ArmoryFireRun of a pool's 0.055 kg/m^2/s once grown (Feed.FireAir says 0.35 of BD Armory's
                    // growth), its heat 28 MJ to the kilogram (a sooty pool fire's), its soot 45 g)
                    if (SmokeLab.Tune.ArmoryFireColumn > 0.5f && tubes && !NoOxygen())
                    {
                        float rc = Mathf.Max(size, 0.25f), runC = Mathf.Clamp01(grow);
                        if (SmokeLab.Tune.ArmoryFireRun > 0f) runC = Mathf.Clamp01(grow / 0.35f) * SmokeLab.Tune.ArmoryFireRun;
                        float kgC = 0.055f * Mathf.PI * rc * rc * runC;
                        if (kgC > 1e-4f && flight.Tubes.FeedColumn(id, body, at, 45f * kgC, rc, 28000f * kgC)) return 2;
                    }
                    return flight.FireAt(body, at, size) != null && flight.Lays(at) ? 1 : 0;              // (p150: its width, for Tune.ArmoryFireCells)
                }
                if (!tubes || NoOxygen()) return 0;
                // (its soot as HostFire reckons a burning thing's: kerosene fanned by its speed, 45 g to the kilogram)
                float r = Mathf.Max(size, 0.3f), area = Mathf.PI * r * r, run = Mathf.Clamp01(grow);
                float kg = Mathf.Lerp(0.055f, 0.35f, Mathf.Clamp01(speed / 30f)) * area * run;
                if (kg <= 1e-4f) return 0;
                return flight.Tubes.FeedSoot(id, body, at, going, 45f * kg, Mathf.Clamp(r, 0.3f, 3f)) ? 2 : 0;
            }
            catch (Exception ex) { Complain(ex); return 0; }
        }

        /// <summary>
        /// (p147, Tune.ArmoryHits; for Volumetric Armory.) A BD Armory hit's smoke, at once, where it struck (the game's world), out
        /// along the face's normal; its caliber (mm), and whether it is BD Armory's darker PenFX (past 30 mm). Laid into a window that
        /// takes sources and holds it, or anywhere else in the air as a puff of this engine's tubes where the simulated air's picture
        /// is drawn in one pass (Settings.OnePass), as a flare's trail is. True if it was: its owner then hides BD Armory's own and
        /// says nothing of it to the old engine.
        /// </summary>
        internal static bool Hit(Vector3d at, Vector3d normal, float caliber, bool dark)
        {
            if (!On || SmokeLab.Tune.ArmoryHits < 0.5f || caliber <= 0f) return false;
            var s = SmokeLab.SmokeFlight.S;
            if (s == null || !s.Enabled || !SmokeLab.SmokeFlight.HostOn) return false;
            try
            {
                CelestialBody body = FlightGlobals.currentMainBody;
                if (body == null || !body.atmosphere || body.GetPressure(body.GetAltitude(at)) < 1.0) return false;
                // (p147b, Tune.HitGround: on the ground if what lies a hand's breadth under it, back along the face's normal, is the
                // scenery's, layer 15: the terrain, the runway, the buildings; a part's colliders are on others)
                bool ground = false;
                if (SmokeLab.Tune.HitGround > 0.5f)
                {
                    Vector3 n = normal.sqrMagnitude > 1e-6 ? ((Vector3)normal).normalized : (Vector3)(at - body.position).normalized;
                    ground = Physics.Raycast((Vector3)at + 0.3f * n, -n, 0.6f, 1 << 15, QueryTriggerInteraction.Ignore);
                }
                return flight.Hit(body, at, (Vector3)normal, caliber, dark, ground, s.Draw && s.OnePass && SmokeLab.Tune.ArmoryTubes > 0.5f);
            }
            catch (Exception ex) { Complain(ex); return false; }
        }

        /// <summary>
        /// (p149, Tune.ArmoryGuns; for Volumetric Armory.) A gun's smoke this frame from one of its muzzles (the game's world): the way
        /// its barrel points, its velocity over the ground, how fast it fires (rounds a minute), the rounds this muzzle fired this
        /// frame (a fraction for a fast gun), and a round's propellant (kg). Laid into a window that takes sources and holds the
        /// muzzle, or anywhere else in the air as this engine's tubes where the simulated air's picture is drawn in one pass, as a
        /// hit's is (Flight.Gun). True if it was: its owner then hides BD Armory's own puffs and says nothing of it to the old engine.
        /// </summary>
        internal static bool Gun(Vector3d muzzle, Vector3d dir, Vector3d going, float rpm, float shots, float charge, int id)
        {
            if (!On || SmokeLab.Tune.ArmoryGuns < 0.5f || shots <= 0f || charge <= 0f) return false;
            var s = SmokeLab.SmokeFlight.S;
            if (s == null || !s.Enabled || !SmokeLab.SmokeFlight.HostOn) return false;
            try
            {
                CelestialBody body = FlightGlobals.currentMainBody;
                if (body == null || !body.atmosphere) return false;
                double kPa = body.GetPressure(body.GetAltitude(muzzle));
                if (kPa < 1.0) return false;
                return flight.Gun(body, muzzle, (Vector3)dir, (Vector3)going, rpm, shots, charge, (float)(kPa * 1000.0), id,
                                  s.Draw && s.OnePass && SmokeLab.Tune.ArmoryTubes > 0.5f);
            }
            catch (Exception ex) { Complain(ex); return false; }
        }

        /// <summary>(Sources.PadWater.) Whether water is poured under a rocket lifting off a launch pad.</summary>
        internal static bool Deluge { set { SmokeLab.SmokeFlight.HostDeluge = value; } }
        /// <summary>(Sources.Steam.) How much water the pad pours under a rocket, against the usual: what the launch cloud's steam is made of.</summary>
        internal static float Steam { set { SmokeLab.SmokeFlight.HostSteam = Mathf.Clamp(value, 0f, 3f); } }
        /// <summary>(Sources.Hangs.) How long smoke nothing feeds any more is kept, against the usual.</summary>
        internal static float Hangs { set { SmokeLab.SmokeFlight.HostHangs = Mathf.Clamp(value, 0.3f, 3f); } }

        /// <summary>(Air.Take.) An engine's flame was drawn by the particles this frame (Engine Flames'): the simulated air draws no flame of its own meanwhile.</summary>
        internal static void Flamed() { SmokeLab.SmokeFlight.HostFlamesAt = Time.time; }

#if DEV
        /// <summary>(Development build: every window's fields written to files that begin so, its light after its next solve with Tune.LightDump (Flight.DumpFields); no words: the windows as they are, in words.)</summary>
        public static string Fields(string prefix) => flight == null ? "no simulated air" : string.IsNullOrEmpty(prefix) ? flight.Describe(false) : flight.DumpFields(prefix, Time.time);
        /// <summary>(Development build: the next picture's near pass writes what it was drawn from to files of this name, .txt and .bin; no words: what was last written.)</summary>
        public static string Drawn(string to) { if (string.IsNullOrEmpty(to)) return SmokeLab.SmokeView.DrawnSaid; SmokeLab.SmokeView.DrawnSaid = ""; SmokeLab.SmokeView.DrawnTo = to; return "asked"; }
        /// <summary>(Development build: how the host's two smoke settings stand in the engine, and how old the trails' oldest smoke is.)</summary>
        public static string Hanging() => "hangs " + SmokeLab.SmokeFlight.HostHangs.ToString("F2") + ", smoke's shadow " + (Settings.Shadows ? "on" : "off") + "; " + (flight == null ? "no simulated air" : flight.Tubes.Ages());
        /// <summary>(Development build: numbers of the simulated air set by name, "LightDump 1 S.Linger 40": the smoke's Tune, or with S. before it its settings; says each as it was and is.)</summary>
        public static string Tuned(string words)
        {
            string[] t = (words ?? "").Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries); string said = "";
            for (int i = 0; i + 1 < t.Length; i += 2)
            {
                bool own = t[i].StartsWith("S.");
                var f = own ? typeof(SmokeLab.Settings).GetField(t[i].Substring(2)) : typeof(SmokeLab.Tune).GetField(t[i]);
                float v;
                if (f == null || !float.TryParse(t[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) { said += t[i] + ": no such number; "; continue; }
                object of = own ? SmokeLab.SmokeFlight.S : null, was = f.GetValue(of);
                f.SetValue(of, f.FieldType == typeof(bool) ? v > 0.5f : f.FieldType == typeof(int) ? (object)(int)v : (object)v);
                said += t[i] + " " + was + " -> " + f.GetValue(of) + "; ";
            }
            return said;
        }
#endif

        // ---- small things

        static void Puff(Vector3d world, Vector3 going, float radius, float soot, float white, float dust, float heat, float fire = 0f, int id = 0)
        {
            CelestialBody body = FlightGlobals.currentMainBody;
            if (body == null || flight.Puffs.Count >= 400) return;
            flight.Puffs.Add(new SmokeLab.Puff { Body = body, World = world, Vel = going, R = radius, Soot = soot, White = white, Dust = dust, Heat = heat, Fire = fire, Id = id });
        }

        /// <summary>
        /// (Trails.Smoking.) The smoke, the flame or the dust of a small thing this frame, as other mods say it, turned into
        /// what the simulated air is given: grams a second of soot, of white smoke or of dust, and the watts of a flame.
        /// Something burning burns about a third of a kilogram a second for each square metre of it (a wreck's fire a metre
        /// across, some kilogram a second), 45 g of soot and 28 MJ to the kilogram, or as solid propellant 300 g of white
        /// smoke and 3.8 MJ; something dark that only smokes gives a few grams of soot a second and a little warmth; pale
        /// smoke with no brown in it is a spray or steam; anything else that does not burn is dust off the ground. True if a
        /// window holds the place (as before: if the air there took it).
        /// </summary>
        internal static bool Trail(in Trail t)
        {
            if (!On) return false;
            try
            {
                if (!flight.Holds(t.at)) return false;
                float area = Mathf.PI * t.size * t.size, r = Mathf.Max(t.size, 0.3f);
                // (p111, Tune.BrandOxy: in air with no oxygen nothing but solid propellant burns; a hot piece only smokes, p111b)
                if (t.fire > 0.01f && t.tint != 1 && NoOxygen())
                    Puff(t.at, (Vector3)t.going, r, 6f * Mathf.Max(t.smoke, 0.5f) * area, 0f, 0f, 5e4f * Mathf.Max(t.smoke, 0.5f) * area);
                else if (t.fire > 0.01f)
                {
                    float kg = 0.35f * area * t.fire * Mathf.Max(t.smoke, 0.5f);
                    if (t.tint == 1) Puff(t.at, (Vector3)t.going, r, 0f, 300f * kg, 0f, 3.8e6f * kg, t.fire, t.id);
                    else Puff(t.at, (Vector3)t.going, r, 45f * kg, 0f, 0f, 28e6f * kg, t.fire, t.id);
                }
                // (by how dark it is said to be: under 0.2, smoke off something that has been in a fire; pale with no brown in it, a
                // spray or steam; anything else that does not burn, dust and grit off the ground, whatever brown is said of it.
                // Sorted by the brown first, a piece torn off on paving trailed black smoke with nothing burning: run_s51, mempty.)
                else if (t.shade < 0.2f) Puff(t.at, (Vector3)t.going, r, 6f * t.smoke * area, 0f, 0f, 5e4f * t.smoke * area);
                else if (t.shade >= 0.6f && t.warm < 0.15f) Puff(t.at, (Vector3)t.going, r, 0f, 60f * t.smoke * area, 0f, 0f);
                else Puff(t.at, (Vector3)t.going, r, 0f, 0f, 120f * t.smoke * area, 0f);
                return true;
            }
            catch (Exception ex) { Complain(ex); return false; }
        }

        /// <summary>
        /// (p120, Tune.HostFires; Sources.Burning.) Something another mod says is burning, dust or a spray this frame, made by the
        /// simulated air as a wreck's fire said through Trails is, not laid as the old engine's particles beside it: Fragmentation's
        /// pool of fuel alight where a craft came down (its mouth 0.85 of the pool's radius, up to 12 m) and the fire on the wreck
        /// it watches. A pool at rest burns kerosene's 0.055 kg a square metre a second over its mouth (as p107's fragments on the
        /// ground); a fire carried along burns faster, fanned, up to Lab.Trail's third of a kilogram at 30 m/s. Not taken: an
        /// engine's jet (a burning leak's, a missile's), a thermal, a re-entry glow, a smoke screen, or a place no window holds;
        /// those go to the old engine as before (but p236: something alight where no window is has its soot laid as tubes,
        /// OutsideFire). True if taken (and said so to Sources.Took, smoke and, if alight, flame).
        /// </summary>
        internal static bool HostFire(in Exhaust e)
        {
            if (!On || SmokeLab.Tune.HostFires < 0.5f) return false;
            if (e.kind != ExhaustKind.Burning && e.kind != ExhaustKind.Dust && e.kind != ExhaustKind.Spray) return false;
            try
            {
                if (e.amount <= 0.001f && e.fire <= 0.01f) return false;
                // (2026-12-16) Not handed to the old engine while the air is still starting: a flight's first window is placed
                // once its craft is unpacked, about a second and a half after the air begins, and a pool of fuel a crash left
                // alight is laid again from the save in the first second (Fragmentation's Marks.Restore). Given to the old engine,
                // its fire made black clouds of particles that still hung over the runway in the next test's first pictures (the
                // test harness's later throws, sessions 415 to 426). Taken and let go for those moments; the simulated air makes
                // it from the first window on. After ten seconds with no window (no air there), the old engine's as before.
                if (!flight.Holds(e.rim)) return flight.Windows.Count == 0 && Time.time - begun < 10f || OutsideFire(e);
                float r = Mathf.Max(e.nozzle, 0.3f), area = Mathf.PI * r * r, run = Mathf.Clamp01(e.running), smoke = Mathf.Max(e.amount, 0f);
                Vector3 going = (Vector3)e.going;
                bool lit = e.kind == ExhaustKind.Burning && e.fire > 0.01f && run > 0.02f;
                if (lit && e.tint != 1 && NoOxygen())
                {
                    // (p111: with no oxygen in the air, no flame: a hot thing's thin smoke)
                    Puff(e.rim, going, r, 6f * Mathf.Max(smoke, 0.5f) * area, 0f, 0f, 5e4f * Mathf.Max(smoke, 0.5f) * area, 0f, e.id);
                    lit = false;
                }
                else if (lit)
                {
                    float kg = Mathf.Lerp(0.055f, 0.35f, Mathf.Clamp01(going.magnitude / 30f)) * area * run;
                    if (e.tint == 1) Puff(e.rim, going, r, 0f, 300f * kg, 0f, 3.8e6f * kg, Mathf.Clamp01(e.fire), e.id);
                    else Puff(e.rim, going, r, 45f * kg, 0f, 0f, 28e6f * kg, Mathf.Clamp01(e.fire), e.id);
                }
                // (as Lab.Trail sorts what does not burn: a spray, or pale with no brown in it, white; dark, a smouldering thing's
                // smoke and a little warmth; anything else dust)
                else if (e.kind == ExhaustKind.Spray || e.shade >= 0.6f && e.warm < 0.15f) Puff(e.rim, going, r, 0f, 60f * smoke * area, 0f, 0f);
                else if (e.kind == ExhaustKind.Burning || e.shade < 0.2f) Puff(e.rim, going, r, 6f * smoke * area, 0f, 0f, 5e4f * smoke * area);
                else Puff(e.rim, going, r, 0f, 0f, 120f * smoke * area, 0f);
                Sources.Taken(e.id, true, lit);
                return true;
            }
            catch (Exception ex) { Complain(ex); return false; }
        }

        /// <summary>
        /// (p236, 2026-12-19, Tune.HostFireTubes) Something alight that HostFire is told of where no window holds it: its soot laid
        /// as a BD Armory fire's is (ArmoryFire): from a moving one a dark tube (p146, Tubes.FeedSoot), from a still one a rising
        /// column of tubes (p151, Tubes.FeedColumn) or, without those, a small window made on the ground under it (Flight.FireAt);
        /// its flame alone said to the old engine. True if its soot was laid so. Until now the old engine took it whole:
        /// Fragmentation's burning pieces thrown clear of a crash's windows, and what they lit where they came down, made black
        /// clouds of particles beside the simulated air's smoke for a minute and more (session 527's fall: 372 of the old
        /// engine's particles at 3 s, up to 906 by 60 s, all fed by one piece, id 900008, 45 m up; session 524's pad2).
        /// </summary>
        static bool OutsideFire(in Exhaust e)
        {
            // (not a flame said alone: a BD Armory fire's whose soot ArmoryFire laid already)
            if (SmokeLab.Tune.HostFireTubes < 0.5f || e.kind != ExhaustKind.Burning || e.fire <= 0.01f || e.amount <= 0.001f || NoOxygen())
                return false;
            float r = Mathf.Max(e.nozzle, 0.3f), run = Mathf.Clamp01(e.running), speed = (float)e.going.magnitude;
            // (HostFire's own reckoning of a burning thing: kerosene, fanned by its speed, 45 g of soot and 28 MJ to the kilogram)
            float kg = Mathf.Lerp(0.055f, 0.35f, Mathf.Clamp01(speed / 30f)) * Mathf.PI * r * r * run;
            if (run <= 0.02f || kg <= 1e-4f) return false;
            CelestialBody body = FlightGlobals.currentMainBody;
            if (body == null || !body.atmosphere || body.GetPressure(body.GetAltitude(e.rim)) < 1.0) return false;
            var s = SmokeLab.SmokeFlight.S;
            bool tubes = SmokeLab.Tune.ArmoryTubes > 0.5f && s != null && s.Enabled && s.Draw && s.OnePass && SmokeLab.SmokeFlight.HostOn;
            bool laid;
            if (speed < SmokeLab.Tune.ArmoryFireStill)
            {
                laid = SmokeLab.Tune.ArmoryFireColumn > 0.5f && tubes && flight.Tubes.FeedColumn(e.id, body, e.rim, 45f * kg, r, 28000f * kg);
                // (or a window of its own on the ground, as a BD Armory fire's: then HostFire lays it there)
                if (!laid && flight.FireAt(body, e.rim, r) != null && flight.Holds(e.rim)) { SayOutside(e, body, "given a window of its own on the ground"); return HostFire(e); }
            }
            else laid = tubes && flight.Tubes.FeedSoot(e.id, body, e.rim, e.going, 45f * kg, Mathf.Clamp(r, 0.3f, 3f));
            if (!laid) return false;
            SayOutside(e, body, speed < SmokeLab.Tune.ArmoryFireStill ? "its soot laid as a rising column of tubes" : "its soot laid as a dark tube");
            if (Air.Instance != null) { Exhaust flame = e; flame.amount = 0f; Air.Instance.Take(flame); }
            Sources.Taken(e.id, true, false);
            return true;
        }

        static readonly System.Collections.Generic.HashSet<int> outsideSaid = new System.Collections.Generic.HashSet<int>();
        /// <summary>(p236) Said once in the game's log for each thing alight laid outside the windows (the first 64 in a game).</summary>
        static void SayOutside(in Exhaust e, CelestialBody body, string how)
        {
            if (outsideSaid.Count >= 64 || !outsideSaid.Add(e.id)) return;
            Debug.Log("[SmokeLab] (p236) a fire no window holds, id " + e.id + ", " + body.GetAltitude(e.rim).ToString("F0") + " m up, going "
                      + e.going.magnitude.ToString("F1") + " m/s, " + Mathf.Max(e.nozzle, 0.3f).ToString("F1") + " m round: " + how);
        }

        /// <summary>(p111, Tune.BrandOxy) The air where the flight is has no oxygen in it to burn kerosene in (Duna's).</summary>
        static bool NoOxygen()
        {
            var body = FlightGlobals.currentMainBody;
            return SmokeLab.Tune.BrandOxy > 0.5f && body != null && body.atmosphere && !body.atmosphereContainsOxygen;
        }

        /// <summary>
        /// (This mod's own flying pieces: see Site.Pieces in Wreckage.cs.) A burning piece this frame, its trail so thick
        /// (0.15 to 0.55 m): from a fortieth of a kilogram a second burning to three tenths (the simulated air's own blasts throw
        /// burning fragments too, sixteen at the most, and with these as strong as those a pad blast was a tangle of dark arcs:
        /// ksp/build/run_s49b, mpad).
        /// </summary>
        internal static void Burning(Vector3d world, Vector3 going, float thick, bool white, float strength, int id = 0)
        {
            if (!On) return;
            try
            {
                float kg = 0.12f * (thick / 0.35f) * (thick / 0.35f) * strength;
                // (p111, Tune.BrandOxy: with no oxygen in the air, no flame: a hot piece's thin smoke)
                if (!white && NoOxygen()) { Puff(world, going, Mathf.Max(thick, 0.3f), 5f * kg, 0f, 0f, 2e6f * kg, 0f, id); return; }
                if (white) Puff(world, going, Mathf.Max(thick, 0.3f), 0f, 300f * kg, 0f, 3.8e6f * kg, strength, id);
                else Puff(world, going, Mathf.Max(thick, 0.3f), 45f * kg, 0f, 0f, 28e6f * kg, strength, id);
            }
            catch (Exception ex) { Complain(ex); }
        }
    }

    /// <summary>
    /// (Since Level 8, for Rocket Smoke.) One nozzle of a rocket engine this frame, by what goes through it: said every
    /// frame to Sources.Flowing while the simulated air is running (Sources.Simulated), in place of an Exhaust, whose
    /// figures are how the smoke is to look; these are what the engine is doing, and the look comes of that.
    /// </summary>
    public struct Nozzle
    {
        public Vector3d rim;           // the middle of the nozzle's mouth, in the scene's axes
        public Vector3d along;         // which way the jet goes
        public Vector3d going;         // how the nozzle is moving over the ground, metres a second, in the scene's axes (a vessel's srf_velocity)
        public float flow;             // kilograms a second through it now. Nought: not running, but it may be lit (said for the craft being flown while it stands on the ground, so that the air about it is ready)
        public float speed;            // how fast its exhaust leaves, metres a second (specific impulse times 9.80665)
        public int fuel;               // what it burns, as Exhaust.tint has it for engines: 0 kerosene, 1 solid propellant, 2 monopropellant, 4 hydrogen, 5 methane, 6 the fuels that keep
        public float smoke;            // how much smoke, against what that fuel makes: 1 as it is
        public bool flown;             // it is on the craft being flown: the air's windows go with that one
    }
}
