using System;
using System.Collections.Generic;
using UnityEngine;
using PropellantKind = VolumetricExplosions.PropellantKind;
using PropellantNames = VolumetricExplosions.PropellantNames;

namespace SmokeLab
{
    /// <summary>
    /// What one kind of rocket engine sends out, per kilogram of exhaust at the nozzle exit, and how its flame shines
    /// (numbers from research/01_plume_physics.md).
    /// </summary>
    public sealed class Exhaust
    {
        public string Name;
        public float RhoExit;                              // gas density at the exit plane, kg/m3
        public float Heat;                                 // K of temperature excess per unit dilution: sensible heat plus afterburning in air
        public float White, Soot, Vapor;                   // g per kg of exhaust: condensed white smoke (alumina), soot, water vapour
        public float SootHigh;                             // soot above 15 km. Near the ground the flame burns nearly all of a kerosene
                                                           // engine's soot in the air it mixes with; in thin air it survives (research/01, 2.2)
                                                           // (p247b, 2026-12-19: kerosene's 1.2 g/kg, a tenth of the 12 until then, the
                                                           // others' with it. The climate studies take 20 g/kg (10 to 40), never measured
                                                           // in a plume; DLR's CFD of soot radiation in kerosene engines' plumes, checked
                                                           // against flight data at several heights (Karl et al. 2025), 0.2 to 0.4 % of the
                                                           // exhaust, of particles some 1 um across: compact, those take some 1.8 m2/g of
                                                           // light where the fresh soot drawn here takes 9.5, so 3 g/kg of them is 0.6 to 3
                                                           // g/kg of it. At 12 the Kerbal X's young plume 10 to 15 km up was a black
                                                           // column (session 571); a kerosene rocket's high plume photographed is pale.)
        public float FlameT0, FlameT1, FlameKappa, FlameSpread, FlameLength;   // luminous core: K at the nozzle and at its end, absorption 1/m,
                                                                               // widening per metre, length in exit diameters
        // Ammonium perchlorate composite: 30% alumina by mass, fuel-rich (CO, H2) so it burns on in air.
        public static readonly Exhaust Solid = new Exhaust { Name = "solid", RhoExit = 0.20f, Heat = 7000f, White = 300f, Soot = 0.02f, SootHigh = 0.02f, Vapor = 90f,
                                                             FlameT0 = 2600f, FlameT1 = 1750f, FlameKappa = 3f, FlameSpread = 0.11f, FlameLength = 24f };
        // Kerosene and liquid oxygen: a little soot, a third water vapour, fuel-rich.
        public static readonly Exhaust Kerolox = new Exhaust { Name = "kerolox", RhoExit = 0.16f, Heat = 6000f, White = 0f, Soot = 0.03f, SootHigh = 1.2f, Vapor = 300f,
                                                               FlameT0 = 2200f, FlameT1 = 1500f, FlameKappa = 0.8f, FlameSpread = 0.09f, FlameLength = 18f };
        // Methane and liquid oxygen: almost no soot.
        public static readonly Exhaust Methalox = new Exhaust { Name = "methalox", RhoExit = 0.14f, Heat = 5500f, White = 0f, Soot = 0.01f, SootHigh = 0.06f, Vapor = 450f,
                                                                FlameT0 = 2100f, FlameT1 = 1400f, FlameKappa = 0.12f, FlameSpread = 0.09f, FlameLength = 16f };
        // Hydrogen and oxygen, or a monopropellant: steam and little else to see.
        public static readonly Exhaust Clean = new Exhaust { Name = "clean", RhoExit = 0.08f, Heat = 5000f, White = 0f, Soot = 0f, Vapor = 900f,
                                                             FlameT0 = 1900f, FlameT1 = 1300f, FlameKappa = 0.03f, FlameSpread = 0.09f, FlameLength = 14f };

        // Fuels that keep (nitrogen tetroxide with a hydrazine): a nearly clear flame, no soot to speak of, a third water.
        public static readonly Exhaust Storable = new Exhaust { Name = "storable", RhoExit = 0.13f, Heat = 5200f, White = 0f, Soot = 0.01f, SootHigh = 0.02f, Vapor = 330f,
                                                                FlameT0 = 2000f, FlameT1 = 1350f, FlameKappa = 0.06f, FlameSpread = 0.09f, FlameLength = 14f };

        /// <summary>
        /// (p247) The share of SootHigh, the soot that leaves the engine and survives in the thinnest air, that its plume's
        /// afterburning leaves at this pressure (Pa): the rest of the way from Soot to SootHigh. Burnt out at a rate over a
        /// time whose product, the Damkohler number, goes as the square of the air's pressure (the oxygen the air brings to
        /// the hot mixing layer, and how long the layer stays hot before the plume spreads into the air): exp(-SootDa p^2),
        /// p the pressure over the ground's. Tune.SootDa 40: next to none left below 7 km (a twentieth at 6.7 km, 36 kPa),
        /// a fifth at 10 km, four fifths at 15 km, all of it higher, as the climate modellers take it, all burnt at the
        /// ground and all left at 15 km (research/01, 2.2). Until 2026-12-19 (1 - p)^3, which left a quarter of it at
        /// 6.7 km: the Kerbal X's trail followed by the game's camera was black from 4 km up, where a kerosene rocket's in
        /// the photographs is a short white-grey plume fading out behind the flame (an Atlas V 401's, 2013-11-18, and a
        /// Falcon 9's low down), and the owner, of the smoke: "normal rocket fuel is never that black".
        /// </summary>
        public static float SootLeft(float pres)
        {
            float p = Mathf.Clamp01(pres / 101325f);
            if (Tune.SootBurn < 0.5f) { float thin = 1f - p; return thin * thin * thin; }
            return Mathf.Exp(-Tune.SootDa * p * p);
        }

        /// <summary>A copy that makes so many times the smoke (the player's "how much"): the flame is the same.</summary>
        public Exhaust Times(float much)
        {
            var e = (Exhaust)MemberwiseClone();
            e.White *= much; e.Soot *= much; e.SootHigh *= much; e.Vapor *= Mathf.Lerp(1f, much, 0.5f);
            return e;
        }

        /// <summary>The kind of exhaust an engine makes, from what it burns; null for engines that make none to simulate
        /// (air-breathing, electric, nuclear).</summary>
        public static Exhaust Of(ModuleEngines e)
        {
            bool solid = false, lf = false, ox = false, air = false, hydrogen = false, methane = false, mono = false;
            foreach (var p in e.propellants)
            {
                // (each name read as Keystone reads them, since 2026-12-23: until then only these names exactly, and a Merlin burning
                // "Subcooled RP-1" with "CooledLOX" let out nothing into the air)
                switch (PropellantNames.What(p.name))
                {
                    case PropellantKind.Solid: solid = true; break;
                    case PropellantKind.LiquidFuel: case PropellantKind.Kerosene: case PropellantKind.Alcohol: lf = true; break;
                    case PropellantKind.Oxygen: case PropellantKind.Oxidiser: ox = true; break;
                    case PropellantKind.Air: air = true; break;
                    case PropellantKind.Hydrogen: hydrogen = true; break;
                    case PropellantKind.Methane: methane = true; break;
                    case PropellantKind.Mono: case PropellantKind.Hydrazine: mono = true; break;
                    case PropellantKind.Kerolox: lf = true; ox = true; break;
                    case PropellantKind.Hydrolox: hydrogen = true; ox = true; break;
                    case PropellantKind.Methalox: methane = true; ox = true; break;
                }
            }
            if (air) return null;
            if (solid) return Solid;
            // Stock engines modelled on hydrogen engines (the Shuttle's main engine and its kin) burn the game's one
            // liquid fuel but should look the part: a nearly clear flame and pure white steam (research/01, 9.1).
            string part = e.part != null && e.part.partInfo != null ? e.part.partInfo.name : "";
            if (lf && ox && (part == "SSME" || part == "Size3EngineCluster" || part == "Size3AdvancedEngine")) return Clean;
            if (hydrogen && ox) return Clean;
            if (methane && ox) return Methalox;
            if (lf && ox) return Kerolox;
            if (mono) return Clean;
            return null;
        }
    }

    /// <summary>
    /// (Volumetric Explosions 0.14.4, a player's report of 2026-12-24) The engines whose flame Waterfall draws: those on a part with
    /// its ModuleWaterfallFX. The simulated air draws no flame of its own for them, and their light on the smoke stays. Engine
    /// Flames says the flames it draws (Lab.Flamed, which keeps the air's out of the picture), and hides Waterfall's for them;
    /// without it, Waterfall's plume and the air's own core were both drawn, the air's grainy where the picture is drawn small.
    /// Every loaded craft's engines are looked over once a second; a nozzle a host says by its mouth (Lab.Flowing) is the engine
    /// whose thrust transform is nearest that: a mouth lies along its own engine's axis from it, and side by side engines' axes
    /// go the same way.
    /// (2026-12-27: and those SmokeScreen draws, which Real Plume's flames are made with: a part with one of its effects that is not
    /// smoke, by the name of the effect's model.)
    /// </summary>
    public static class OtherFlames
    {
        struct Mouth { public Transform At; public bool Theirs; }
        static readonly List<Mouth> mouths = new List<Mouth>();
        static float lookedAt = -10f;
        static int theirs, told = -1;
        /// <summary>How many engines' parts Waterfall drew for at the last look.</summary>
        public static int Theirs { get { Look(); return theirs; } }

        static bool Drawn(Part p)
        {
            if (Tune.FakeOtherFlames > 0.5f) return true;            // (tests: every engine's flame taken for Waterfall's)
            for (int i = 0; i < p.Modules.Count; i++)
            {
                var m = p.Modules[i];
                if (m != null && m.moduleName == "ModuleWaterfallFX") return true;
            }
            // (SmokeScreen's effects stand on the part itself, as the game's own effects do)
            effects.Clear();
            p.GetComponents(effects);
            for (int i = 0; i < effects.Count; i++) if (effects[i] != null && Flame(effects[i])) { effects.Clear(); return true; }
            effects.Clear();
            return false;
        }

        static readonly List<EffectBehaviour> effects = new List<EffectBehaviour>();
        /// <summary>Each kind of effect met, and where it names its model if it is one of SmokeScreen's (null for the others).</summary>
        static readonly Dictionary<System.Type, System.Reflection.FieldInfo> models = new Dictionary<System.Type, System.Reflection.FieldInfo>();

        /// <summary>Whether an effect is a flame SmokeScreen draws: one of its emitters whose model is not called smoke.</summary>
        static bool Flame(EffectBehaviour fx)
        {
            var type = fx.GetType();
            System.Reflection.FieldInfo model;
            if (!models.TryGetValue(type, out model))
                models[type] = model = type.Name == "ModelMultiShurikenPersistFX" || type.Name == "ModelMultiParticlePersistFX"
                    ? type.GetField("modelName", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic) : null;
            if (model == null) return false;
            var name = model.GetValue(fx) as string;
            return !string.IsNullOrEmpty(name) && name.IndexOf("smoke", System.StringComparison.OrdinalIgnoreCase) < 0;
        }

        static void Look()
        {
            float now = Time.time;
            if (now - lookedAt < 1f && now >= lookedAt) return;
            lookedAt = now;
            mouths.Clear(); theirs = 0;
            var all = FlightGlobals.VesselsLoaded;
            if (all == null) return;
            for (int vi = 0; vi < all.Count; vi++)
            {
                var v = all[vi];
                if (v == null || v.packed || v.parts == null) continue;
                for (int pi = 0; pi < v.parts.Count; pi++)
                {
                    var p = v.parts[pi];
                    if (p == null || p.Modules == null) continue;
                    bool drawn = false, any = false;
                    for (int mi = 0; mi < p.Modules.Count; mi++)
                    {
                        var e = p.Modules[mi] as ModuleEngines;
                        if (e == null || e.thrustTransforms == null) continue;
                        if (!any) { any = true; drawn = Drawn(p); if (drawn) theirs++; }
                        for (int t = 0; t < e.thrustTransforms.Count; t++)
                            if (e.thrustTransforms[t] != null) mouths.Add(new Mouth { At = e.thrustTransforms[t], Theirs = drawn });
                    }
                }
            }
            if (theirs != told)
            {
                if (theirs > 0 || told > 0) Debug.Log("[SmokeLab] engines whose flame Waterfall or SmokeScreen draws, the air drawing none of its own for them: " + theirs + " of the loaded craft's");
                told = theirs;
            }
        }

        /// <summary>Whether Waterfall draws the flame of this engine's part.</summary>
        public static bool On(Part p)
        {
            Look();
            return theirs > 0 && p != null && p.Modules != null && Drawn(p);
        }

        /// <summary>Whether Waterfall draws the flame of the engine whose nozzle's mouth is here (the nearest thrust transform's).</summary>
        public static bool At(Vector3 mouth)
        {
            Look();
            if (theirs == 0) return false;
            float best = float.MaxValue; bool drawn = false;
            for (int i = 0; i < mouths.Count; i++)
            {
                var t = mouths[i].At;
                if (t == null) continue;
                float d = (t.position - mouth).sqrMagnitude;
                if (d < best) { best = d; drawn = mouths[i].Theirs; }
            }
            return drawn;
        }
    }

    /// <summary>One nozzle (or several close together, merged), in world space, this frame.</summary>
    public struct Jet
    {
        public Vector3d Pos;                               // exit plane centre
        public Vector3 Dir;                                // the way the exhaust goes
        public float Mdot, Ve;                             // kg/s, m/s
        public Exhaust Kind;
        public Vector3 Vel;                                // the vehicle's velocity over the ground, world axes
        public bool Active;                                // belongs to the vessel being flown
        public int Id;                                     // (p142) the id its owner says it by (a BD Armory missile's), so that whether a window laid it can be asked (Window.Laid); 0 none
        public bool Tail;                                  // (p142b, Tune.ArmoryTail) its nozzle has left the window: only its hand-over is laid, no flame and no landing, the host drawing the rest
        public bool Elsewhere;                             // (0.14.4) another mod draws its flame (Waterfall: OtherFlames): the air draws none of its own for it; its light on the smoke stays

        public float ExitRadius { get { return Mathf.Sqrt(Mdot / (Mathf.PI * Kind.RhoExit * Mathf.Max(Ve, 500f))); } }
    }

    /// <summary>A tank or motor that has just blown up.</summary>
    public sealed class Blast
    {
        public CelestialBody Body;
        public double Lat, Lon, Alt;                       // fixed to the ground, so it stays put whatever the game's origin does
        public float Mass;                                 // propellant that goes up, kg
        public bool Solid;
        public float Sooty = 1f;                           // how sooty it burns against kerosene and oxygen (the host's word): hydrogen 0.05, monopropellant 0.15
        // (p201b, Tune.BatteryWhite) how much of its smoke is a white haze rather than soot, 0 to 1 (the host's word): a battery's
        // electrolyte, vented and condensing white as a solid motor's alumina does; laid as White, as a solid blast's (Window)
        public float Pale;
        public float BurstLaid;                            // (p246) seconds of its burst its window's steps laid (Flight logs it once)
        public bool BurstLogged;
        public float Bang;                                 // how much of it is high explosive, 0 to 1 (the host's word): over half, it throws no burning
                                                           // fragments and leaves no fire on the ground, and less of its gas is left to burn in the air
        public float Dirt;                                 // kg of fine dust it throws up off the ground (the host's word), laid under it as it bursts
        public float Age;
        public float Hold;                                 // seconds waited for the rest of the wreck to go up with it
        public Window Owner;                               // the window that simulates it (one only)
        public bool Fine;                                  // its ground fire has been given finer windows (Flight.Refine)
        public bool Dusted;                                // the dust its burst shook loose has been laid (Flight.FeedBrands)
        public float[] DustDone;                           // (p106) the share of each ring's dust laid so far (Flight.DustRings)
        public float Loose;                                // ((0.14.4)) g of fine dust its wind lifts off a square metre of the ground it went off on
        public Vector3d Drift;                             // the wreck's velocity over the ground when it blew up (the game's axes)
        // (p136, Tune.EarthJets) the jets of earth an explosive throws up out of its crater: each one's way (east, up and
        // north at the blast, Axes) and length, m; and the share of its Dirt they carry, reckoned once (Window.JetShare)
        public Vector3[] JetWay;
        public float[] JetLong;
        public float JetShare = -1f;
        // (p225, Tune.EarthParts) its crater's earth looked at (Flight.ThrowEarth), and thrown as parcels that fly (then no jets)
        public bool Earthed, EarthThrown;
        public readonly List<Brand> Brands = new List<Brand>();     // the burning fragments it threw out
        // (p96) what the parts that died in it looked like, the host's (Flight.MakeShard makes its fragments' pieces of
        // them), sixteen at most
        public readonly List<object> Shells = new List<object>();
        public bool Borrowed;                  // (p110b) its fragments' pieces are cut from another blast's shapes, logged once
        public void AddShells(List<object> s)
        {
            if (s == null) return;
            foreach (var x in s) if (x != null && Shells.Count < 16) Shells.Add(x);
        }
        /// <summary>The frame its fragments fly in: level east and north (or thereabouts) and up, at the blast.</summary>
        public void Axes(out Vector3d e, out Vector3d up, out Vector3d n)
        {
            up = (World - Body.position).normalized;
            e = Vector3d.Cross((Vector3d)Body.bodyTransform.up, up);
            if (e.sqrMagnitude < 1e-9) e = Vector3d.Cross((Vector3d)Body.bodyTransform.right, up);
            e = e.normalized;
            n = Vector3d.Cross(up, e);
        }

        // ((0.14.4), Tune.BlastThin, since 2026-12-27) How many times as much room its gas takes as at sea level on Kerbin: the
        // same gas in air at a sixteenth of the pressure, Duna's, fills sixteen times the space, so that every length of a blast goes
        // as the cube root of its energy over the pressure round it (Sachs' rule). Until then every one was laid as at sea level:
        // over Duna a crash with four tonnes of propellant on board was a flame 15 m wide, out in half a second.
        public float Room = 1f;
        // (and in air without oxygen, on its own oxidiser alone: three fifths of the propellant finds its other half and burns,
        // 4.9 m3 of gas to the kilogram of all of it, but the air's oxygen, which makes most of a fireball, is not there)
        public bool OwnAir;
        float Wider { get { return Room == 1f && !OwnAir ? 1f : Mathf.Pow(Room * (OwnAir ? 4.9f / 3.1f : 1f), 1f / 3f); } }
        /// <summary>What the air at a place does to a blast there: its pressure, Pa, and whether it holds any oxygen.</summary>
        public void In(float pascals, bool oxygen)
        {
            Room = Tune.BlastThin > 0.5f ? Mathf.Clamp(101325f / Mathf.Max(pascals, 1f), 0.15f, 40f) : 1f;
            if (Room > 0.93f && Room < 1.07f) Room = 1f;                                    // (the ground's on Kerbin: as it was)
            OwnAir = Tune.BlastThin > 0.5f && !oxygen && Bang <= 0.5f;
        }
        public float FireballDiameter { get { return FireballOf(Mass) * (Room == 1f && !OwnAir ? 1f : Mathf.Pow(Room * (OwnAir ? 0.23f : 1f), 1f / 3f)); } }   // metres, at its largest (research/02)
        /// <summary>The width of the fireball of so many kilograms burning, metres, at its largest (research/02; p169d: Lab.Vapour's too).</summary>
        public static float FireballOf(float kg) { return 3.86f * Mathf.Pow(Mathf.Max(kg, 0f), 0.32f); }
        public float BurnTime { get { return 0.30f * Mathf.Pow(Mass, 0.32f); } }              // seconds its fireball burns (research/02)
        // (the three together: as much wider and longer as its gas takes more room, so that it comes out as fast as at sea level)
        public float Radius { get { return 0.418f * Mathf.Pow(Mass, 1f / 3f) * Wider; } }   // of the first hot gas: 9 m for 10 tonnes
        public float BurstTime { get { return 0.0116f * Mathf.Pow(Mass, 1f / 3f) * Wider; } } // 0.25 s for 10 tonnes
        public float GasVolume { get { return (OwnAir ? 4.9f : 3.1f) * Mass * Room; } }      // m3 of 2,500 K gas from the oxygen on board
        // What is left burning on the ground: a tenth of the fuel (0.29 of a kerosene and oxygen load) spilt 5 mm deep,
        // burning as a pool does, 0.05 kg/m2/s, which takes 80 s whatever its size.
        public float PoolRadius { get { return 0.048f * Mathf.Sqrt(Mass); } }                // 13.5 m for 79 t
        public const float PoolTime = 80f;
        /// <summary>
        /// p126: how far a puff of this blast's gas, given the wreck's speed <paramref name="v"/> (m/s), has gone after
        /// <paramref name="t"/> seconds in air of density <paramref name="rho"/>, and how fast it goes then (<paramref name="u"/>).
        /// A puff takes air into itself as it goes and keeps its momentum: its mass grows as M (1 + x/x*)^3, x* = (16 M / rho)^1/3
        /// (it widens by a quarter of the way it has come), so x = x* ((1 + 4t/t*)^1/4 - 1) and u = v (1 + 4t/t*)^-3/4, t* = x*/v:
        /// 91 t at 300 m/s at sea level goes 66 m in its burst, 240 m in 10 s, 350 m in 30 s.
        /// </summary>
        public float PuffWent(float v, float rho, float t, out float u)
        {
            u = v;
            if (v <= 0f || t <= 0f) return 0f;
            float xs = Mathf.Pow(16f * Mathf.Max(Mass, 1f) / Mathf.Max(rho, 1e-3f), 1f / 3f), k = 1f + 4f * t * v / xs;
            u = v * Mathf.Pow(k, -0.75f);
            return xs * (Mathf.Pow(k, 0.25f) - 1f);
        }
        public Vector3d World { get { return Body.GetWorldSurfacePosition(Lat, Lon, Alt); } }
    }

    /// <summary>
    /// (p154, 2026-12-06) A nuclear explosion (BD Armory's, through the old engine's Air.LayNuke, whose model of it gives the
    /// fireball's size and how far the ground takes it: Site.Nuclear): its cloud is this engine's, in a chain of windows of its
    /// own that follows the cloud up (Flight.AssignNuke, TickNukes), its burst laid in the finest of them (Window.LayNuke).
    /// </summary>
    public sealed class NukeBurst
    {
        public CelestialBody Body;
        public double Lat, Lon, Alt;                       // where it went off
        public double GLat, GLon, GAlt;                    // the ground (or sea) under it, where it is known
        public float Kt;                                   // kilotons
        public float Rmax;                                 // its fireball's radius at its widest, m (the old engine's: 180 W^0.4 ft at sea level)
        public float Tlum;                                 // how long its fireball glows, s
        public float Height;                               // over the ground under it, m
        public float Couple;                               // how far it is a burst on the ground: 1 touching it, 0 from three fireball radii up
        public float Dirt;                                 // how much dust its afterwinds draw up: 1 on the ground, 0 from five radii up
        public bool GroundKnown, Water;
        public float Heat;                                 // J that heats the air its cloud is made of (Tune.NukeHeat of the old engine's 0.564 of the yield)
        public float BallVolume, ShellVolume;              // m3 of fireball gas and of warm air laid (Window.LayNuke)
        public float Rs;                                   // the radius of the ball of both, m
        public float BurstTime;                            // s they are laid over
        public float Age;
        public bool Made;                                  // its windows were made (Flight.AssignNuke)
        public Window Owner;                               // the finest of its windows not on its way out: its burst is laid there
        public Window StemIn;                              // and the finest of them standing on the ground: its stem's dust is laid there
        public float SeenBy;                               // the cells of the window its cloud was last measured in, m
        public float TopModel;                             // where the old engine's rise has its top stop, m over where it went off (Site.Nuclear's zStop + bStop)
        public float SkirtReach;                           // how far out over the ground its front lifts dust, m (the old engine's skirt's; 0: none)
        public float BrownShare = 1f;                      // (p154b) the share of the dust it lays that is its nitrogen oxides' brown (the rest earth: crater, stem, skirt)
        public readonly List<Window> Chain = new List<Window>();      // its windows, the finest first
        public Vector3 Cloud;                              // its cloud's top middle in the chain's frame (x and z its middle, y its top), as last measured
        public float Half;                                 // and its half-width, m
        public bool Seen;                                  // measured at least once
        public string Note = "";                           // what became of it, for the log (Flight.NukeNote)
        /// <summary>Its fireball's radius: a burst on the ground's is a hemisphere of the same air, wider by the cube root of two.</summary>
        public float Rf { get { return Rmax * (1f + 0.26f * Mathf.Clamp01(Couple)); } }
        public Vector3d World { get { return Body.GetWorldSurfacePosition(Lat, Lon, Alt); } }
        public Vector3d GroundWorld { get { return GroundKnown ? Body.GetWorldSurfacePosition(GLat, GLon, GAlt) : World; } }

        /// <summary>
        /// The heat its cloud rises on, and the gas that carries it. Gas made at a pressure p takes as much room as its heat over
        /// cp/R p (at constant pressure the heat of a gas goes into its room: 3.5 p a cubic metre for air, however hot), so
        /// <paramref name="ballT"/> K over air at <paramref name="airT"/> holds 3.5 p T'/(T + T') a cubic metre. The fireball,
        /// Rf round, holds a tenth of it; the rest is laid as warm air round it, as hot as a blast front leaves what it has
        /// passed (<paramref name="shellT"/>), which is the larger room: some 160 m round for 1.5 kt at sea level.
        /// </summary>
        public void Work(float p, float airT, float gamma, float heatShare, float ballT, float shellT, float out1)
        {
            float hg = gamma / Mathf.Max(gamma - 1f, 0.05f) * p;
            Heat = heatShare * Kt * 4.184e12f;
            float hb = hg * ballT / (airT + ballT), hs = hg * shellT / (airT + shellT);
            float rf = Rf;
            BallVolume = 4f / 3f * Mathf.PI * rf * rf * rf;
            ShellVolume = Mathf.Max(Heat - BallVolume * hb, 0f) / Mathf.Max(hs, 1f);
            Rs = Mathf.Pow(3f * (BallVolume + ShellVolume) / (4f * Mathf.PI), 1f / 3f);
            BurstTime = Mathf.Max(0.3f, Rs / Mathf.Max(out1, 10f));
        }
    }

    /// <summary>
    /// A hard blow on the ground with nothing burning: the dust it throws up. A quarter of a second's burst of dusty
    /// air, cold, out of a low dome on the ground (Window.SetSources), which then rolls out and hangs as the air has it.
    /// </summary>
    public sealed class Thump
    {
        public CelestialBody Body;
        public double Lat, Lon, Alt;                       // fixed to the ground
        public float Reach;                                // how far the blow throws things, m
        public float Dust;                                 // kg of dust fine enough to hang
        public float Speed;                                // how fast the dusty air is driven out at the dome's edge, m/s
        public float Air;                                  // m3 of air it drives out in all (a building coming down: the air it held; 0 = by Speed)
        public float Foot;                                 // a building coming down: how wide its foot is, m (its cells are solid until it has sunk)
        public float Tall;                                 // and how high it stood, m
        public float Age;
        public Window Owner;
        public const float Time = 0.25f;                   // seconds a blow's burst lasts
        public float Lasts = Time;                         // seconds this one lasts (a building coming down: as long as it falls)
        public float NextScan = 0.3f;                      // its age at which the windows round it next look at their ground (a burst that lasts)
        public bool Lasting { get { return Lasts > 2f * Time; } }
        public Vector3d World { get { return Body.GetWorldSurfacePosition(Lat, Lon, Alt); } }
    }

    /// <summary>
    /// (p169e, Tune.SeaAir) A blast in the sea or at its surface, as the simulated air takes it (Lab.Sea, Flight.Spout): the water it
    /// throws up in the dome over it and in jets, the tallest up the middle; under the water an explosive's gas, which comes up
    /// through the dome grey with its smoke; and the air its water drags down as it falls back, which runs out along the sea
    /// as the base surge. Laid by the window over it (Window.LaySpout), from the sea's surface over the blast.
    /// </summary>
    public sealed class Spout
    {
        public CelestialBody Body;
        public double Lat, Lon, Alt;                       // the sea's surface over the blast
        public float Reach;                                // the splash's reach, m (the particles' own, Site.Splash)
        public bool Under;                                 // under the water: an explosive's gas comes up through the dome with its smoke
        public Vector3[] Ways;                             // its jets, the tallest first: each one's way (east, up, north) from its root to the top of its water's flight
        public float[] Long, High, Grey;                   // how far that is, m; how high its water goes, m; how grey with the gas, 0 to 1
        public float[] Speed;                              // how fast its water is thrown, m/s
        public float Water;                                // kg of fine water the air takes
        public float Soot;                                 // kg of the explosive's soot that comes up with its gas
        public float Top;                                  // s the tallest jet's water takes to its top
        public float Age = -1f;                            // s since it was first laid (under 0: waiting for a blast's burst there to be over)
        public float Waited;
        public Window Owner;
        public float Tnt;                                  // (p173) kg of TNT its blast is as, and how deep under the sea it went off, m (Lab.Sea)
        public float Depth;
        public float Shock = 1f;                          // (session 615) how much of that is a shock's: an explosive's all, burning fuel's a twentieth (it pushes the water, it does not strike it)
        public bool Bare;                                 // (session 624) a piece that only strikes the water, nothing of it burning or going off: a small splash by its blow (Tune.SeaStrike)
        public float Hold;                                // (session 615) s it waits for more of the same wreck to go up there, whose water is then thrown with its own (Flight.Joined)
        public SprayParts Parts;                           // (p173, Tune.SeaParts) its water as parcels of drops that fly (SprayParts.cs): no shape set in the air
        // (p225, Tune.EarthParts) an explosive's crater on land, its earth thrown as parcels (SprayParts in its earth's way): its
        // place the ground under the blast, Tnt the explosive's kg of TNT, Depth nought; no water, foam, rain or gas of its own
        public bool Land;
        public float Over;                                 // (p225) how high over the ground it went off, m
        public float Dust;                                 // (p225) kg of its crater's crushed ground thrown as powder, the air's dust
        public Vector3d World { get { return Body.GetWorldSurfacePosition(Lat, Lon, Alt); } }
        /// <summary>Seconds its sources run: its water up and down again, the surge with it.</summary>
        public float Lasts { get { return 2.2f * Top; } }
        /// <summary>Whether the windows over it let its spray fall back as rain (react.comp uDropFall): for a minute after.</summary>
        public bool Rains { get { return Age < Lasts + 60f; } }
        /// <summary>East, up and north there, as the particles' own frame has them (Frame: east is up crossed with the body's axis), so that its jets go the ways their streaks do.</summary>
        public void Axes(out Vector3d e, out Vector3d up, out Vector3d n)
        {
            up = (World - Body.position).normalized;
            e = Vector3d.Cross(up, (Vector3d)Body.transform.up);
            e = e.sqrMagnitude < 1e-8 ? Vector3d.Cross(up, Vector3d.forward).normalized : e.normalized;
            n = Vector3d.Cross(e, up);
        }
    }

    /// <summary>Reads the running engines of the loaded vessels each frame.</summary>
    public static class Sources
    {
        static readonly Dictionary<Guid, List<ModuleEngines>> engines = new Dictionary<Guid, List<ModuleEngines>>();
        static int refresh;

        public static void Clear() { engines.Clear(); pads = null; surfacesFound = null; renderersOf.Clear(); }

        /// <summary>
        /// The game's own smoke puffs (flat particles named for smoke in the stock effects) are hidden while the
        /// simulated smoke is drawn; flames and lights are left alone. Only the drawing is switched, so switching it
        /// back restores them.
        /// </summary>
        public static bool HideStockSmoke = true;
        public static int StockHidden;                      // how many of the game's smoke effects were found on the vessels at the last look
        static bool Smoky(Transform t)
        {
            for (int up = 0; up < 2 && t != null; up++, t = t.parent)
                if (t.name.IndexOf("smoke", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
        static void StockSmoke(Vessel v, bool show)
        {
            // (forceRenderingOff, not enabled: the game's effect code switches enabled itself, every frame, as the
            // effect's strength comes and goes, which undid the hiding)
            foreach (var e in v.GetComponentsInChildren<KSPParticleEmitter>(true))
            {
                if (e == null || !Smoky(e.transform)) continue;
                foreach (var r in e.GetComponentsInChildren<Renderer>(true)) if (r != null) r.forceRenderingOff = !show;
                StockHidden++;
            }
            foreach (var ps in v.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps == null || !Smoky(ps.transform)) continue;
                var r = ps.GetComponent<ParticleSystemRenderer>();
                if (r != null) { r.forceRenderingOff = !show; StockHidden++; }
            }
        }

        // The game's smoke that does not hang on a vessel: the launch pad's own (LaunchPadFX, a set of particle systems on
        // the pad that the engines above it feed) and the cloud and dust an engine raises from the ground under it
        // (SurfaceFX; its wake on water is left alone). Found by the owner on 2026-11-23: these were the thin wisps in
        // every picture, taken for the simulated cloud.
        static readonly System.Reflection.BindingFlags hiddenField = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        static readonly System.Reflection.FieldInfo padSystems = typeof(LaunchPadFX).GetField("ps", hiddenField);
        static readonly System.Reflection.FieldInfo srfCloud = typeof(SurfaceFX).GetField("srfCloud", hiddenField),
                                                    srfDust = typeof(SurfaceFX).GetField("srfDust", hiddenField);
        static readonly HashSet<int> padSeen = new HashSet<int>();
        /// <summary>Where launch pads let their smoke out (the ends of their flame trenches), as the game's own pad effect has them.</summary>
        public static readonly List<Transform> PadVents = new List<Transform>();
        // (2026-12-06) The pads and the surface effects were looked up with FindObjectsOfType every tenth frame, which goes
        // through every object in the scene: some 7 ms of the processor's frame at a launch from the space centre (session
        // 259's lf1: a tick of 8 to 11 ms every tenth frame, 2 to 3 between), and each system's renderers were looked up
        // afresh each time. The game keeps its surface effects in a list of its own (SurfaceFX.fxs), looked through for
        // them unless it cannot be read; the pads (the space centre's) are looked up when a flight begins, and again once
        // in 3,000 frames, or once in 300 while none is found or after one held has gone: each look took some 14 ms of a
        // launch's frame (session 261's slow ticks). A particle system's renderers are found once.
        static readonly System.Reflection.FieldInfo surfaceList = typeof(SurfaceFX).GetField("fxs",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        static LaunchPadFX[] pads;
        static SurfaceFX[] surfacesFound;
        static int lookedAt = -100000;
        static bool surfaceListShort;
        static readonly List<SurfaceFX> surfaces = new List<SurfaceFX>();
        static readonly Dictionary<int, ParticleSystemRenderer[]> renderersOf = new Dictionary<int, ParticleSystemRenderer[]>();
        static void LookAround()
        {
            int since = Time.frameCount - lookedAt;
            bool stale = pads == null || since > 3000 || (since > 300 && pads.Length == 0);
            if (!stale && since > 300) foreach (var p in pads) if (p == null) { stale = true; break; }
            if (!stale) return;
            pads = UnityEngine.Object.FindObjectsOfType<LaunchPadFX>();
            surfacesFound = surfaceList == null ? UnityEngine.Object.FindObjectsOfType<SurfaceFX>() : null;
            lookedAt = Time.frameCount;
        }
        static List<SurfaceFX> Surfaces()
        {
            surfaces.Clear();
            var list = surfaceList != null ? surfaceList.GetValue(null) as List<SurfaceFX> : null;
            if (list != null) for (int i = 0; i < list.Count; i++) if (list[i] != null) surfaces.Add(list[i]);
            if (surfacesFound != null)
                foreach (var fx in surfacesFound)
                    if (fx != null && !surfaces.Contains(fx))
                    {
                        surfaces.Add(fx);
                        if (list != null && !surfaceListShort) { surfaceListShort = true; Debug.Log("[SmokeLab] a surface effect not in the game's own list: " + fx.name); }
                    }
            return surfaces;
        }
        static void Hide(ParticleSystem ps, bool show)
        {
            if (ps == null) return;
            ParticleSystemRenderer[] rs;
            int id = ps.GetInstanceID();
            if (!renderersOf.TryGetValue(id, out rs))
            {
                if (renderersOf.Count > 2048) renderersOf.Clear();          // (systems gone with their craft or scene)
                renderersOf[id] = rs = ps.GetComponentsInChildren<ParticleSystemRenderer>(true);
            }
            foreach (var r in rs) if (r != null) r.forceRenderingOff = !show;
            StockHidden++;
        }
        /// <summary>
        /// The pads' vents looked up afresh, nothing hidden or shown (p91): for a window placed before the scene's own
        /// smoke was first looked at. SceneSmoke first runs at ignition, once engines are simulated, and a flight's
        /// standing window is placed when the flight begins: the first launch after the game started placed its window
        /// with no vent known, and its first outer window was not widened along the trench (ksp/build/run_s176, nd_low).
        /// </summary>
        public static void FindPadVents()
        {
            try
            {
                if (padSystems == null) return;
                PadVents.Clear();
                foreach (var pad in UnityEngine.Object.FindObjectsOfType<LaunchPadFX>())
                {
                    var list = padSystems.GetValue(pad) as ParticleSystem[];
                    if (list == null) continue;
                    foreach (var ps in list) if (ps != null) PadVents.Add(ps.transform);
                }
            }
            catch (Exception e) { Debug.Log("[SmokeLab] the pads' vents could not be looked up: " + e.Message); }
        }

        static void SceneSmoke(bool show)
        {
            try
            {
                PadVents.Clear();
                LookAround();
                if (padSystems != null)
                    foreach (var pad in pads)
                    {
                        if (pad == null) continue;
                        var list = padSystems.GetValue(pad) as ParticleSystem[];
                        if (list == null) continue;
                        foreach (var ps in list) { Hide(ps, show); if (ps != null) PadVents.Add(ps.transform); }
                        // once per pad, for the record: where the game lets its pad smoke out (the flame trench's ends)
                        // (a set, not the last one seen: with five launch sites loaded that wrote five lines every ten frames)
                        if (!padSeen.Add(pad.GetInstanceID())) continue;
                        var v = FlightGlobals.ActiveVessel;
                        var sb = new System.Text.StringBuilder("[SmokeLab] the game's launch pad smoke: " + pad.name + ", " + list.Length + " vents");
                        if (v != null)
                        {
                            Vector3d at = v.GetWorldPos3D(), up = (at - v.mainBody.position).normalized;
                            Vector3d east = Vector3d.Cross(v.mainBody.bodyTransform.up, up).normalized, north = Vector3d.Cross(up, east).normalized;
                            foreach (var ps in list)
                            {
                                if (ps == null) continue;
                                Vector3d r = (Vector3d)ps.transform.position - at, f = ps.transform.forward, u = ps.transform.up;
                                var sh = ps.shape; var mn = ps.main;
                                sb.Append("; ").Append(ps.name).Append(" at east ").Append(Vector3d.Dot(r, east).ToString("F1")).Append(" up ").Append(Vector3d.Dot(r, up).ToString("F1"))
                                  .Append(" north ").Append(Vector3d.Dot(r, north).ToString("F1")).Append(" m from the vessel, forward (").Append(Vector3d.Dot(f, east).ToString("F2")).Append(", ")
                                  .Append(Vector3d.Dot(f, up).ToString("F2")).Append(", ").Append(Vector3d.Dot(f, north).ToString("F2")).Append("), up (").Append(Vector3d.Dot(u, east).ToString("F2")).Append(", ")
                                  .Append(Vector3d.Dot(u, up).ToString("F2")).Append(", ").Append(Vector3d.Dot(u, north).ToString("F2")).Append("), shape ").Append(sh.shapeType).Append(" r ").Append(sh.radius.ToString("F1"))
                                  .Append(", speed ").Append(mn.startSpeed.constantMax.ToString("F0")).Append(", life ").Append(mn.startLifetime.constantMax.ToString("F1")).Append(" s");
                            }
                        }
                        Debug.Log(sb.ToString());
                    }
                foreach (var fx in Surfaces())
                {
                    if (srfCloud != null) Hide(srfCloud.GetValue(fx) as ParticleSystem, show);
                    if (srfDust != null) Hide(srfDust.GetValue(fx) as ParticleSystem, show);
                }
            }
            catch (Exception e) { Debug.Log("[SmokeLab] the game's ground smoke could not be looked up: " + e.Message); }
        }

        /// <summary>
        /// The game's smoke that hangs on no craft (the launch pad's own, and what an engine raises from the ground) is
        /// hidden while engines are being simulated, and given back when none is (looked at every tenth frame).
        /// </summary>
        public static void Scene(bool simulated)
        {
            if (refresh++ % 10 != 1) return;
            bool hide = simulated && HideStockSmoke;
            if (!hide && !sceneHidden) return;
            StockHidden = 0;
            SceneSmoke(!hide);
            sceneHidden = hide;
        }
        static bool sceneHidden;

        public static void Gather(List<Jet> jets)
        {
            jets.Clear();
            bool again = refresh++ % 60 == 0;
            if (again) { engines.Clear(); StockHidden = 0; }
            if (refresh % 10 == 1) SceneSmoke(!HideStockSmoke);     // (often: a surface effect is made the moment an engine lights near the ground)
            var active = FlightGlobals.ActiveVessel;
            var all = FlightGlobals.Vessels;
            for (int vi = 0; vi < all.Count; vi++)
            {
                var v = all[vi];
                if (v == null || !v.loaded || v.packed) continue;
                List<ModuleEngines> list;
                if (!engines.TryGetValue(v.id, out list))
                {
                    engines[v.id] = list = v.FindPartModulesImplementing<ModuleEngines>();
                    if (list.Count > 0) StockSmoke(v, !HideStockSmoke);
                }
                Vector3 vel = v.srf_velocity;
                for (int i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    if (e == null || !e.EngineIgnited || e.flameout || e.finalThrust < 0.05f || e.realIsp < 1f) continue;
                    var kind = Exhaust.Of(e);
                    if (kind == null) continue;
                    float ve = e.realIsp * 9.80665f, mdot = e.finalThrust * 1000f / ve;
                    int n = e.thrustTransforms.Count;
                    for (int t = 0; t < n; t++)
                    {
                        var tr = e.thrustTransforms[t];
                        if (tr == null) continue;
                        var mult = e.thrustTransformMultipliers;
                        float share = mult != null && t < mult.Count ? mult[t] : 1f / n;
                        if (share <= 0f) continue;
                        jets.Add(new Jet { Pos = tr.position, Dir = tr.forward, Mdot = mdot * share, Ve = ve, Kind = kind, Vel = vel, Active = v == active, Elsewhere = OtherFlames.On(e.part) });
                    }
                }
            }
        }

        /// <summary>Merge nozzles that are close together and point the same way: the grid cannot tell them apart, and
        /// their jets join within a few diameters anyway (keeps at most <paramref name="max"/>).</summary>
        /// <summary>(p142) The ids of the jets the last Cluster merged into another, and the id of the one each went into (Window.Laid).</summary>
        public static readonly Dictionary<int, int> Merged = new Dictionary<int, int>();
        static readonly List<int> remap = new List<int>();

        public static void Cluster(List<Jet> jets, float radius, int max)
        {
            Merged.Clear();
            for (int pass = 0; pass < 6; pass++)
            {
                jets.Sort((a, b) => b.Mdot.CompareTo(a.Mdot));
                for (int i = 0; i < jets.Count; i++)
                    for (int j = jets.Count - 1; j > i; j--)
                    {
                        Jet a = jets[i], b = jets[j];
                        if (a.Kind != b.Kind || a.Tail != b.Tail || Vector3.Dot(a.Dir, b.Dir) < 0.9f || (a.Pos - b.Pos).magnitude > radius) continue;
                        float m = a.Mdot + b.Mdot;
                        a.Pos = (a.Pos * a.Mdot + b.Pos * b.Mdot) / m;
                        a.Dir = (a.Dir * (a.Mdot * a.Ve) + b.Dir * (b.Mdot * b.Ve)).normalized;
                        a.Ve = (a.Ve * a.Mdot + b.Ve * b.Mdot) / m;
                        a.Vel = (a.Vel * a.Mdot + b.Vel * b.Mdot) / m;
                        a.Active |= b.Active;
                        // (p142: a jet with an id merged into one keeps being known by its id, through the one it went into)
                        if (a.Id == 0) a.Id = b.Id;
                        else if (b.Id != 0 && b.Id != a.Id)
                        {
                            remap.Clear();
                            foreach (var kv in Merged) if (kv.Value == b.Id) remap.Add(kv.Key);
                            foreach (int id in remap) Merged[id] = a.Id;
                            Merged[b.Id] = a.Id;
                        }
                        a.Mdot = m;
                        jets[i] = a; jets.RemoveAt(j);
                    }
                if (jets.Count <= max) return;
                radius *= 2f;
            }
            if (jets.Count > max) jets.RemoveRange(max, jets.Count - max);
        }

        /// <summary>The propellant a part holds that would burn if it broke up: kg, and whether it is a solid motor's.</summary>
        public static float Propellant(Part p, out bool solid)
        {
            double liquid = 0, grain = 0;
            for (int i = 0; i < p.Resources.Count; i++)
            {
                var r = p.Resources[i];
                double kg = r.amount * r.info.density * 1000.0;
                string n = r.resourceName;
                if (n == "SolidFuel") grain += kg;
                else if (n == "LiquidFuel" || n == "Oxidizer" || n == "MonoPropellant" || n == "LqdHydrogen" || n == "LqdOxygen" || n == "LqdMethane" || n == "Kerosene")
                    liquid += kg;
            }
            solid = grain > liquid;
            return (float)(liquid + grain);
        }
    }
}
