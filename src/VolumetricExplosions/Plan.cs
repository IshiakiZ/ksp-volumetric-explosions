using System.Collections.Generic;
using UnityEngine;

namespace VolumetricExplosions
{
    /// <summary>
    /// What one explosion is going to be: decided once, from what blew up, why, and where, and then
    /// handed to the <see cref="Site"/> that sets the particles off.
    /// </summary>
    public sealed class Plan
    {
        // ---- where
        public CelestialBody body;
        public Vector3d world, up;
        public float air;                  // density of the air against Kerbin at sea level (0 in a vacuum)
        public float gravity;              // metres a second squared
        public bool oxygen, vacuum, space; // space: high up in a vacuum, where the cloud flies along with the wreck
        public bool ground;                // the blast touches the ground (or the water)
        public float height;               // metres above the ground or the water, when one is near
        public bool surfaceBelow;          // there is ground or water within reach below
        public Vector3d surfacePoint, surfaceNormal;
        public bool water, underwater, paved;
        public bool warm;                  // the Air's warm-up's own, set off out of sight at a flight's start (no blow on the sea)
        public Color dust;                 // colour of the ground there
        public float daylight;             // 0 night to 1 day

        // ---- what
        public Vector3d velocity;          // of the wreck over the ground
        public Cause cause;
        public float impact;               // metres a second
        public float fire;                 // kilograms of propellant that burn
        // (session 612) of what: fuel with its own oxidiser, solid propellant, monopropellant, kilograms; and how much all that went weighed,
        // tonnes (for a blast with no air round it: Fluid/Lab.cs Airless)
        public float firePair, fireSolid, fireMono, mass;
        public float radius;               // of the fireball, metres (0: no fire)
        public float reach;                // of the blast itself: dust, sparks, debris
        public float tall;                 // (since 2026-11-19) a building coming down: how high it stood (Cause.Collapse, see Site.Rubble)
        public float soot;                 // 0 clean flame to 1 thick black smoke
        public float smokeShade;           // how light the smoke is, 0.03 soot to 0.8 steam
        public int tint;                   // flame colours: 0 fuel, 1 solid propellant and burning metal, 2 monopropellant, 3 electric, 4 hydrogen
        public float vapour;               // kilograms of cold cloud that does not burn
        // (p169, 2026-12-06) what that cloud is, for the simulated air (Fluid/Lab.cs Vapour): kilograms of oxidiser spilt that
        // boils off, of gas let out of its tank, and of liquid that does not burn here (fuel with no oxygen to burn in, more than
        // the air burns, water); and whether the simulated air took it (the particles then lay none of it). Liquid hydrogen left
        // over is not liquid that hangs (it boils at 20 K and its cold gas rises, which the simulated air does not know): light
        public float spilt, gasOut, wet, light;
        public bool vapourAir;
        // (p169e) A blast in the sea or at its surface whose water the simulated air throws up (Lab.Sea): the jets it is thrown in,
        // chosen there, which the particles' streaks go up too (Site.Splash, which then lays none of its lumps): each one's
        // way round (radians from east towards north), its tilt from the level, how high its water goes as so much of the
        // splash's reach, and how grey the explosive's gas makes it (0 to 1); the splash's reach, metres; and whether it was
        // under the water.
        public bool seaAir, seaUnder;
        public int seaJets;
        public float seaReach;
        public float[] seaTurn, seaTilt, seaHigh, seaGrey;
        public float charge;             // kilograms of propellant that went off, before water put out what would have burnt (for the water a blast throws up)
        public float drowned;              // how much of a crash into the sea's fire the water put out (0 to 0.75): it burst as it drove into the water
        public float sparks, chunks, dirt; // how many of each to throw
        public bool whiteTrails;           // burning propellant leaves white trails, not dark ones
        public float burn;                 // seconds a fire stays burning on the ground afterwards
        public float explosive;            // (since 0.10.0) kilograms of TNT a warhead or a shell set off in it (BD Armory's: see Warheads)
        public float detonated;            // how much of the fireball is that explosive's, 0 to 1: a flash over in a moment, dark smoke at once, no fire left
        public bool small;                 // a small shell's and nothing else: laid with few particles, no shock front, no rising heat (see Warheads)
        public bool fluid;                 // (since 2026-11-24) its fire, smoke and dust are the simulated air's (see Fluid/Lab.cs): the patch it goes to lays none of them
        public string label;
        public List<Death> wreck;          // the destroyed parts that may leave pieces
        public Vector3 at, going;          // the place and the wreck's motion, in the frame of the Site the explosion went to

        static readonly List<Death> parts = new List<Death>();
#if DEV
        internal static int Buried;          // (development build: how many blasts went off under the ground and were put on it, see Where and Air.Blasts)
#endif

        /// <summary>How wide the fireball of so many kilograms of fuel is, its radius in metres (see where it is used; and Site.Burst, for many blasts that are one fire).</summary>
        internal static float FuelRadius(double fire) => fire > 0.5 ? Mathf.Min(45f, Settings.Size * 1.75f * Mathf.Pow((float)fire, 0.29f)) : 0f;

        public static Plan Make(Vector3d world, float strength)
        {
            Plan p = Where(world);
            Records.Take(world, parts);
            CelestialBody body = p.body;
            float below = p.height;
            What(p, strength, body, below);
            return p;
        }

        /// <summary>
        /// The place alone: its air, the ground or the water under it, the light. What a blast is made of comes after
        /// (see What); smoke that is no blast's, a running engine's, needs no more than this.
        /// </summary>
        public static Plan Where(Vector3d world)
        {
            var p = new Plan { world = world };
            p.body = FlightGlobals.currentMainBody ?? FlightGlobals.getMainBody(world);
            CelestialBody body = p.body;
            p.up = FlightGlobals.getUpAxis(body, world);
            p.gravity = (float)FlightGlobals.getGeeForceAtPosition(world, body).magnitude;
            double altitude = body.GetAltitude(world);

            // ---- the air
            double pressure = body.atmosphere ? FlightGlobals.getStaticPressure(world, body) : 0.0;
            double density = pressure > 0 ? FlightGlobals.getAtmDensity(pressure, FlightGlobals.getExternalTemperature(world, body), body) : 0.0;
            p.air = Mathf.Clamp((float)(density / 1.225), 0f, 8f);
            p.vacuum = p.air < 0.004f;
            p.oxygen = body.atmosphere && body.atmosphereContainsOxygen && p.air > 0.02f;

            // ---- the ground and the water
            Vector3 up = (Vector3)p.up;
            float below = float.MaxValue;
            if (Physics.Raycast((Vector3)world + up * 3f, -up, out RaycastHit hit, 700f, 1 << 15, QueryTriggerInteraction.Ignore))
            {
                below = Mathf.Max(0f, hit.distance - 3f);
                p.surfaceBelow = true;
                p.surfacePoint = (Vector3d)hit.point;
                p.surfaceNormal = (Vector3d)hit.normal;
                p.paved = hit.collider != null && (hit.collider.GetComponentInParent<PQSCity>() != null || hit.collider.GetComponentInParent<PQSCity2>() != null);
            }
            else if (Physics.Raycast((Vector3)world + up * 300f, -up, out RaycastHit over, 297f, 1 << 15, QueryTriggerInteraction.Ignore))
            {
                // (Since 2026-11-19.) Nothing under it, and ground over it: it went off under the ground, where the game's physics had
                // pushed a part in a crash (two parts or a part and the ground pressed into each other are pushed apart at whatever
                // speed undoes it in one step, through the ground if need be). It goes off on the ground over it. With nothing found
                // under it, it was taken to be in the air over the sea's level: in a crash on the runway, six of a Kerbal X's blasts
                // went off ten to forty metres under the runway, in patches of their own whose ground was seventy metres down, their
                // fireballs climbing out of the runway as a column of fire (the films of that day, pace1, with Air.Fires).
                world = (Vector3d)over.point + p.up * 0.3;
                p.world = world;
                altitude = body.GetAltitude(world);
                below = 0f;
                p.surfaceBelow = true;
                p.surfacePoint = (Vector3d)over.point;
                p.surfaceNormal = (Vector3d)over.normal;
                p.paved = over.collider != null && (over.collider.GetComponentInParent<PQSCity>() != null || over.collider.GetComponentInParent<PQSCity2>() != null);
#if DEV
                Buried++;
#endif
            }
            if (body.ocean && altitude < below)
            {
                // The sea is nearer than the sea bed.
                p.water = altitude < 600.0;
                p.underwater = altitude < -0.75;
                if (p.water)
                {
                    below = (float)Mathf.Max(0f, (float)altitude);
                    p.surfaceBelow = true;
                    p.surfacePoint = world - p.up * altitude;
                    p.surfaceNormal = p.up;
                    p.paved = false;
                }
            }
            p.height = below;
            p.space = p.vacuum && below > 2000f;
            // The colours below are as the ground looks on the screen; what the dust reflects is roughly the square of that.
            Color seen = Ground(body, world, p.paved);
            p.dust = new Color(seen.r * seen.r * 1.2f, seen.g * seen.g * 1.2f, seen.b * seen.b * 1.2f);

            Vector3d sunward = (Planetarium.fetch.Sun.position - world).normalized;
            p.daylight = Mathf.Clamp01((float)Vector3d.Dot(p.up, sunward) * 5f + 0.4f);
            return p;
        }

        /// <summary>What blew up there, and so what the blast is to be.</summary>
        static void What(Plan p, float strength, CelestialBody body, float below)
        {
            Vector3d world = p.world;
            // ---- what blew up
            double fuel = 0, oxidizer = 0, solid = 0, mono = 0, gas = 0, ore = 0, charge = 0, vapour = 0, dry = 0, thrust = 0, explosive = 0;
            bool hydrogen = false, any = parts.Count > 0;
            Vector3d momentum = Vector3d.zero;
            int overheated = 0;
            bool flung = any;
            foreach (Death d in parts)
            {
                flung &= d.flung;
                fuel += d.fuel; oxidizer += d.oxidizer; solid += d.solid; mono += d.mono; gas += d.gas; ore += d.ore; charge += d.charge; vapour += d.vapour; explosive += d.explosive;
                dry += d.dry; thrust += d.thrust; hydrogen |= d.hydrogen;
                momentum += d.velocity * d.dry;
                if (d.cause == Cause.Overheat) overheated++;
                if (d.cause != Cause.Unknown && (p.cause == Cause.Unknown || d.impact > p.impact)) p.cause = d.cause;
                p.impact = Mathf.Max(p.impact, d.impact);
            }
            foreach (Death d in parts)
                if (d.shells != null || d.looks != null) { if (p.wreck == null) p.wreck = new List<Death>(); p.wreck.Add(d); }      // (p115: looks too)
            // (p174a, 2026-12-07) A charge more than twice its own radius under the sea is under the water, however small (TNT's
            // radius 0.0526 W^1/3 m): the 0.75 m rule (Where) let session 320's 50 kg charge 0.5 m down burst as a fireball in the
            // air as well, in a window of its own, its soot rising as dark lumps, where the water over it holds its gas until the
            // bubble vents.
            if (p.water && !p.underwater && explosive > 0.0005)
            {
                double depth = -body.GetAltitude(world), a0 = 0.0526 * System.Math.Pow(explosive, 1.0 / 3.0);
                if (depth > 2.0 * a0 && depth > 0.05) p.underwater = true;
            }
            if (any) p.velocity = momentum / System.Math.Max(1e-6, dry);
            else
            {
                Vessel near = Nearest(world);
                if (near != null) p.velocity = near.srf_velocity;
            }
            if (p.cause == Cause.Unknown && overheated > 0) p.cause = Cause.Overheat;
            float speed = (float)p.velocity.magnitude;
            if (p.impact <= 0f && (p.cause == Cause.Crash || p.cause == Cause.Collision)) p.impact = speed;

            // (Since 2026-11-30, not released yet: ksp-volumetric-explosions issue 6, fires on Duna.) Air with no oxygen in it, as Duna's and
            // Eve's: what has its own oxidiser burns there as anywhere (fuel and oxidiser mixed, solid propellant, monopropellant, an
            // explosive), and nothing else does. In a vacuum all is as it was: a blast's fire there is a short flash.
            bool smothers = !p.oxygen && !p.vacuum;

            // ---- what burns here
            double pair = System.Math.Min(fuel, oxidizer / 1.222);          // fuel that has its own oxidiser with it
            double spareFuel = fuel - pair, spareOxidizer = oxidizer - pair * 1.222;
            double burnsInAir = p.oxygen ? spareFuel * 0.7 * Mathf.Clamp01(p.air * 1.5f) : 0.0;
            double fromPair = pair * 2.222, fromSolid = solid * 0.8, fromMono = mono * 0.4;
            double fire = fromPair + burnsInAir + fromSolid + fromMono;
            p.firePair = (float)fromPair; p.fireSolid = (float)fromSolid; p.fireMono = (float)fromMono;
            p.mass = (float)(dry + (fuel + oxidizer + solid + mono + ore) / 1000.0);
            // (p169: apart, for the simulated air; vapour so far is the parts' water and ammonia)
            p.spilt = (float)(spareOxidizer * 0.5); p.gasOut = (float)gas;
            p.wet = (float)(vapour + (hydrogen ? 0.0 : spareFuel - burnsInAir)); p.light = hydrogen ? (float)(spareFuel - burnsInAir) : 0f;
            vapour += (spareFuel - (p.oxygen ? spareFuel * 0.7 * Mathf.Clamp01(p.air * 1.5f) : 0.0)) + spareOxidizer * 0.5 + gas * 3.0;
            if (thrust > 0) fire += 4.0 + thrust * 0.05;                  // a running engine goes up with what is in its lines

            // (Soot six tenths as light since 2026-11-16, 0.065 for 0.11: a fuel fire's smoke is black, a twentieth of the light that falls on it
            // thrown back, and at a ninth a young fireball stood under a veil of sunlit grey that hid its fire, a ball of dust; set
            // against each other on film that day, soot-1 and soot-0.5.)
            float soot = 0.8f, shade = 0.065f;
            p.tint = 0;
            if (fire > 0.5)
            {
                // Each propellant's share of the fire sets how dirty it burns and what the smoke looks like.
                double w = fromPair + burnsInAir + fromSolid + fromMono + 1e-6;
                // (p233: a fuel burning with its own oxidiser at SmokeLab.Tune.PairSoot, 0.8 until 2026-12-18)
                soot = (float)((fromPair * SmokeLab.Tune.PairSoot + burnsInAir * 1.0 + fromSolid * 0.5 + fromMono * 0.12) / w);
                shade = (float)((fromPair * 0.065 + burnsInAir * 0.05 + fromSolid * 0.45 + fromMono * 0.6) / w);
                if (fromSolid > fromPair + burnsInAir && fromSolid > fromMono) p.tint = 1;
                else if (fromMono > fromPair + burnsInAir) p.tint = 2;
                if (hydrogen) { p.tint = 4; soot *= 0.05f; shade = 0.7f; }
                p.whiteTrails = p.tint == 1;
            }

            if (!any)
            {
                // Nothing known about the source (another mod's explosion, a building): go by how hard the game says it was.
                fire = strength > 0.08f ? 1500.0 * Mathf.Pow(strength, 2.2f) : 0.0;
                dry = 0.2 + strength * 2.0;
                p.firePair = (float)fire; p.mass = (float)dry;
            }
            else if (fire < 1.0 && charge > 40 && vapour < 1.0)
            {
                // A battery or a probe core: a blue-white electrical flash.
                fire = System.Math.Min(charge / 60.0, 10.0);
                p.tint = 3; soot = 0.15f; shade = 0.25f;
            }
            // An empty part still goes with a small bang; but not one that broke by striking something, nor one the physics flung.
            // (2026-11-19: an empty tank crushed on the ground does not burn. A Kerbal X emptied and slid along the runway at twenty-five
            // metres a second went up in a wall of fire and black smoke filling the view, every empty part's nine kilograms of fire,
            // and some parts that a test had torn out of the launch clamps thrown hundreds of metres into the sky, where they burnt
            // up as overheated; NASA's drop of a helicopter's airframe with no fuel in it onto soil at Langley in 2013 throws up a
            // little dust, no fire and no smoke. Such a part's blast is its pieces, its sparks and the dust it throws up: slid with
            // the clamps let go first, the emptied Kerbal X threw up dust and pieces, and nothing burnt.)
            // (Nor, since 2026-11-30, one in air with no oxygen: there is nothing in it to burn.)
            else if (fire < 1.0 && strength > 0.3f && vapour < 1.0 && ore < 1.0 && !flung && !smothers && p.cause != Cause.Crash && p.cause != Cause.Collision)
                fire = 20.0 * strength * strength;
            if (p.cause == Cause.Overheat && !flung)
            {
                // Burning up rather than bursting: bright, clean, and showering sparks. (Since 2026-11-30: in air with no oxygen its metal
                // does not burn. What glows there is the air itself, shocked by how fast it comes in, and the metal melted off into
                // it: nothing below 600 m/s, all of it from 2 km/s. The sparks, hot metal thrown off, are as they were.)
                fire += dry * 25.0 * (smothers ? Mathf.Clamp01((speed - 600f) / 1400f) : 1f);
                soot *= 0.35f;
                if (fromPair + burnsInAir < 5.0 && p.tint == 0) p.tint = 1;
            }
            // (Since 2026-11-19.) A building of the space centre coming down (see Razing.Dust): nothing burns; its dust, below.
            bool collapse = p.cause == Cause.Collapse;
            if (collapse) { fire = 0.0; vapour = 0.0; p.spilt = p.gasOut = p.wet = p.light = 0f; }
            p.charge = (float)fire;
            // ((session 615, 2026-12-28) Fuel that goes up less deep than half as far as its own gas pushes the water back (3.38 (W / head)^1/3 m, W a tenth of it as TNT) is
            // open to the air at once: some of it burns over the sea, the less the deeper. Until then all of a wreck's fire went out where its tanks were three quarters of a
            // metre under, and none of it a hand higher: the same crash was a white column without a spark or a fireball, by which frame it broke up in.)
            float opened = 1f;
            if (p.underwater && p.water && explosive <= 0.0005 && fire > 0.5)
            {
                double depth = System.Math.Max(-body.GetAltitude(world), 0.0), bubble = 3.38 * System.Math.Pow(0.1 * fire / (10.3 * System.Math.Max(p.air, 0.05f) + depth), 1.0 / 3.0);
                opened = Mathf.Clamp01(1f - (float)(depth / (0.5 * bubble)));
                if (opened > 0.05f) p.underwater = false;
            }
            if (p.underwater) { vapour += fire; fire = 0; }
            // (A craft that strikes the sea fast bursts as it drives into the water, not on it: most of what would have burnt
            // is under the surface when it goes, and comes up as a column of spray and steam with a smaller fire over it. The
            // faster, the more: from 25 m/s, three quarters by 100. A blast on a craft afloat, or one that only touched the
            // water, keeps its fire.)
            else if (p.water && p.height < 3f && (opened < 1f || (p.cause == Cause.Crash || p.cause == Cause.Collision) && p.impact > 25f))
            {
                p.drowned = p.cause == Cause.Crash || p.cause == Cause.Collision ? Mathf.Clamp((p.impact - 25f) / 100f, 0f, 0.75f) : 0f;
                p.drowned = 1f - (1f - p.drowned) * opened;
                vapour += fire * p.drowned; fire *= 1.0 - p.drowned;
            }
            if (p.vacuum) soot = 0f;                                       // nothing for smoke to form in or hang in

            // Real fireballs are wider still (about 5.8 m times the cube root of the kilograms); this is that shape of law, a little smaller.
            float fuelRadius = FuelRadius(fire);
            // ---- a warhead's or a shell's high explosive (since 0.10.0: BD Armory's, see Warheads)
            // (It does not burn in the air round it as fuel does: it goes off all at once, its oxygen in it, in a flash over in a few
            // hundredths of a second for a shell and some tenths for a big bomb; and it leaves a ball of hot gas thick with soot (TNT
            // has too little oxygen in it to burn all its carbon), dark smoke as soon as it has spread and cooled. Its ball is taken
            // here as 3.6 m across times the cube root of the kilograms: a 40 mm shell's 2.3 m, a 500 lb bomb's 16, a tonne's 36; and
            // what it throws, its dust and the ground, a little less than twice as far. Under the water it is all a column of spray,
            // see Splash.)
            float heRadius = explosive > 0.0005 && !p.underwater ? Mathf.Min(45f, Settings.Size * 1.8f * Mathf.Pow((float)explosive, 1f / 3f)) : 0f;
            p.radius = Mathf.Min(45f, Mathf.Pow(fuelRadius * fuelRadius * fuelRadius + heRadius * heRadius * heRadius, 1f / 3f));
            p.explosive = (float)explosive;
            p.detonated = p.radius > 0f ? heRadius * heRadius * heRadius / (p.radius * p.radius * p.radius) : 0f;
            if (p.detonated > 0f)
            {
                // Its smoke dark grey to black, and its flash white-hot where it is most of the fire.
                soot = Mathf.Lerp(soot, p.vacuum ? 0f : 0.85f, p.detonated);
                shade = Mathf.Lerp(shade, 0.07f, p.detonated);
                if (p.detonated > 0.5f) p.tint = 1;
            }
            p.small = explosive > 0.0 && explosive < Warheads.SmallBelow && fire < 1.0 && vapour < 1.0;

            p.fire = (float)fire;
            p.soot = Mathf.Clamp01(soot);
            p.smokeShade = shade;
            p.vapour = (float)vapour;
            float heft = Mathf.Pow((float)System.Math.Max(0.02, dry), 0.33f);
            p.reach = Mathf.Max(p.radius, Settings.Size * (1.0f + 1.1f * heft + Mathf.Min(p.impact, 150f) * 0.03f));
            if (explosive > 0.0) p.reach = Mathf.Max(p.reach, Settings.Size * 3.2f * Mathf.Pow((float)explosive, 1f / 3f));
            p.ground = p.surfaceBelow && below < p.reach * 0.9f + 1.5f;
            if (collapse)
            {
                // (as far round as the share of the building this cloud is for, and as high as it stood; and its dust the concrete's,
                // wherever it falls)
                float across = 0f;
                foreach (Death d in parts) { across = Mathf.Max(across, d.size); p.tall = Mathf.Max(p.tall, d.tall); }
                p.reach = Mathf.Max(3f, across);
                p.ground = p.surfaceBelow && below < p.tall + 10f;
                // (grey and a little brown, darker than the concrete it comes from lies: in NASA's photographs of the Cape's towers
                // brought down the dust at their foot is a middling grey against the pale pad. As a blast's dust off the paving, it
                // stood over the fallen hangar as a white cloud, the film of 2026-11-19.)
                Color concrete = Ground(body, world, true);
                p.dust = new Color(concrete.r * 0.62f, concrete.g * 0.6f, concrete.b * 0.57f);
            }

            p.sparks = collapse ? 0f : ((14f + 22f * heft * (1f + Mathf.Min(p.impact, 120f) / 40f) + Mathf.Sqrt((float)solid) * 3f + Mathf.Sqrt((float)charge) * 2f) * (p.cause == Cause.Overheat && !flung ? 2.5f : 1f)
                       + (explosive > 0.0 ? 6f + 18f * Mathf.Pow((float)explosive, 1f / 3f) : 0f));
            // (burning pieces from what burns: an explosive's fragments are too small and too quick to trail smoke)
            // (and, since 2026-11-30, in air with no oxygen only the solid propellant's, which has its own oxidiser in it)
            p.chunks = fuelRadius > 1.5f ? (smothers && any ? 0f : Mathf.Min(18f, 2f + fuelRadius * 0.7f)) + Mathf.Min(14f, Mathf.Sqrt((float)solid) * 0.35f) : 0f;
            p.dirt = p.ground && !p.water ? (collapse ? 1f : (p.paved ? 0.35f : 1f) * (1f + (float)ore / 300f) * (1f + 0.5f * p.detonated)) : 0f;
            bool spills = fromPair + burnsInAir > 20.0 && (p.oxygen || fromPair > 20.0);
            // How long what is spilt goes on burning on the ground. A pool of kerosene burns away at about a twentieth of a
            // kilogram a second from each square metre of it (some four millimetres of its depth a minute: Babrauskas 1983 has
            // 0.039 for kerosene and 0.054 for jet fuel). Take a fifth of what blew up to be left lying in a pool as wide as the
            // fire here is drawn (a radius four tenths of the fireball's, which goes as the 0.29th power of the kilograms): that
            // is 2.6 seconds times the kilograms to the power 0.42. Half a minute for four hundred kilograms, a minute and a half
            // for four tonnes, nearly three minutes for twenty, and never more than three. (Until 0.6.2 it was three seconds to
            // half a minute whatever was spilt, fifteen seconds for a tonne: a wreck's fire was dying down by the time the smoke
            // of its blast had lifted enough for it to be seen.)
            float spilt = (float)(fromPair + burnsInAir);
            float burns = Settings.TestBlaze == 1f ? Mathf.Clamp(2f + 0.4f * Mathf.Sqrt(spilt), 3f, 30f) : Mathf.Clamp(2.6f * Mathf.Pow(Mathf.Max(spilt, 1f), 0.42f), 6f, 180f);
            // (Since 2026-11-30: in air with no oxygen what is spilt goes out as soon as the oxidiser spilt with it is gone, a second
            // to five. Until then a pool burned on Duna for up to three minutes, as it does on Kerbin.)
            if (smothers) burns = Mathf.Clamp(0.5f * Mathf.Pow(Mathf.Max(spilt, 1f), 0.25f), 1f, 5f);
            p.burn = p.ground && !p.water && !p.vacuum && spills ? burns * Mathf.Max(0.3f, Settings.Smoke) : 0f;

            p.label = (any ? parts.Count + " part(s)" : "unknown source, strength " + strength.ToString("F2")
#if DEV
                + " (" + Records.NearestSaid(world) + ")"
#endif
                ) + ", " + p.cause + (p.impact > 0 ? " at " + p.impact.ToString("F0") + " m/s" : "") + (flung ? " (flung by the physics)" : "") +
                ", fire " + p.fire.ToString("F0") + " kg" + (p.explosive > 0f ? ", explosive " + p.explosive.ToString(p.explosive < 1f ? "F3" : "F1") + " kg of TNT (" + (p.detonated * 100f).ToString("F0") + "% of the fireball" + (p.small ? ", a small shell's" : "") + ")" : "") +
                " (radius " + p.radius.ToString("F1") + " m, soot " + p.soot.ToString("F2") + ", tint " + p.tint + "), vapour " + p.vapour.ToString("F0") +
                " kg, air " + p.air.ToString("F3") + (p.oxygen ? " with oxygen" : "") + (p.space ? ", space" : "") + (p.ground ? (p.water ? ", on water" : p.paved ? ", on paving" : ", on the ground") : p.height < 1e6f ? ", " + p.height.ToString("F0") + " m up" : ", nothing below") +
                (p.underwater ? ", under water" : "") + ", " + body.bodyName;
            if (Settings.Log) Addon.Log("blast: " + p.label);
        }

        /// <summary>The loaded vessel closest to the blast: the wreck it came from, or what is left of it.</summary>
        static Vessel Nearest(Vector3d world)
        {
            Vessel best = null;
            double bestDistance = 150.0 * 150.0;
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v.rootPart == null) continue;
                double d = (v.CoMD - world).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = v; }
            }
            return best;
        }

        /// <summary>The colour of the dust a blast would raise here.</summary>
        internal static Color Ground(CelestialBody body, Vector3d world, bool paved)
        {
            // (The space centre's paving, its runway and its pads, is pale concrete: 0.71 to 0.75 on the screen in the sun, the films of
            // 2026-11-19. Until then 0.30, from the first version, which made the dust a crash threw up off the runway near black, a dark
            // cloud as from a fire over an empty craft that had broken up there: concrete's dust is pale grey, as in the photographs of
            // the Cape's towers brought down.)
            if (paved) return new Color(0.70f, 0.68f, 0.64f);
            string biome = "";
            try { biome = ScienceUtil.GetExperimentBiome(body, body.GetLatitude(world), body.GetLongitude(world)) ?? ""; } catch { }
            biome = biome.ToLowerInvariant();
            // ((0.14.4), since 2026-12-27) Where the table below has no colours of its own for the ground, on a world it does not name or where Parallax
            // paints the terrain, the ground is looked at as it is drawn (GroundLook): the dust is nine tenths of that, as the table's is over
            // the worlds it names. Not where the top is a living one, whose dust is of the earth under it.)
            bool living = body.atmosphere && body.ocean && !Dry(biome) && !Icy(biome);
            if (!living && (!Named(body.bodyName) || GroundLook.Repainted((Vector3)world, (Vector3)(world - body.position).normalized)) && GroundLook.At(body, world, out Color drawn)) return drawn * 0.9f;
            if (biome.Contains("ice") || biome.Contains("pole") || biome.Contains("snow") || biome.Contains("glacier")) return new Color(0.72f, 0.74f, 0.78f);
            switch (body.bodyName)
            {
                case "Kerbin": return Earth(biome);
                case "Mun": return new Color(0.33f, 0.33f, 0.34f);
                case "Minmus": return new Color(0.52f, 0.66f, 0.60f);
                case "Duna": return new Color(0.55f, 0.27f, 0.14f);
                case "Ike": return new Color(0.25f, 0.24f, 0.24f);
                case "Eve": return new Color(0.36f, 0.24f, 0.46f);
                case "Gilly": return new Color(0.40f, 0.33f, 0.27f);
                case "Moho": return new Color(0.36f, 0.26f, 0.20f);
                case "Dres": return new Color(0.42f, 0.40f, 0.38f);
                case "Laythe": return new Color(0.42f, 0.38f, 0.30f);
                case "Vall": return new Color(0.60f, 0.68f, 0.72f);
                case "Tylo": return new Color(0.55f, 0.53f, 0.50f);
                case "Bop": return new Color(0.32f, 0.26f, 0.20f);
                case "Pol": return new Color(0.60f, 0.55f, 0.35f);
                case "Eeloo": return new Color(0.70f, 0.72f, 0.75f);
            }
            // (A world not named, a planet pack's or Real Solar System's, since 2026-12-27; until then one brown on every one of them. With
            // air and seas its earth is taken as Kerbin's, whose top may be green and whose dust is not; else the dust is of the
            // colour its terrain is drawn in there, a little darker: over the named worlds the table's dust is nine tenths of how the
            // ground looks, and that 0.85 of the terrain's own corner colours (Fragmentation's measure, its Ground.SeenOn).)
            if (body.atmosphere && body.ocean) return Earth(biome);
            if (TerrainColour(body, world, out Color own)) return own * 0.77f;
            return body.atmosphere ? new Color(0.50f, 0.36f, 0.24f) : new Color(0.36f, 0.35f, 0.34f);
        }

        /// <summary>
        /// ((0.14.4), since 2026-12-27) How loose the ground is there: grams of fine dust a blast's wind lifts off a square metre of it (x),
        /// and an engine's jet off it to the kilogram of its gas (y). Nought where it is soil under grass or stone, whose own
        /// figures the simulated air has (Tune.BlastDust, GroundDust). Sand and dry earth give hundreds of times as much, and a
        /// dusty world more yet. (Rockets landing on Mars dug 5 to 18 cm out of the ground under them in a second or two, some
        /// kilograms for each of their gas's, the finest part of which, a tenth or so, stays in the air; a blast over desert sand
        /// stands on a skirt of dust as wide as the fireball twice over. First flown at 400 and 900 on Duna: eight tonnes of it
        /// in the air within three seconds of a crash, and pitch dark for a camera 130 m off.)
        /// </summary>
        internal static Vector2 Loose(CelestialBody body, Vector3d world, bool paved)
        {
            if (paved || body == null || !body.atmosphere) return Vector2.zero;
            string biome = "";
            try { biome = (ScienceUtil.GetExperimentBiome(body, body.GetLatitude(world), body.GetLongitude(world)) ?? "").ToLowerInvariant(); } catch { }
            if (Icy(biome)) return new Vector2(40f, 200f);                              // (snow, blown off the top)
            if (!body.ocean) return new Vector2(150f, 300f);                             // (Duna, and a planet pack's Mars)
            // (not the shores: the game calls the grass round the space centre that too)
            return biome.Contains("desert") || biome.Contains("badlands") || biome.Contains("dune") || body.bodyName == "Eve" || body.bodyName == "Laythe" ? new Vector2(80f, 250f) : Vector2.zero;
        }

        static bool Named(string world)
        {
            switch (world)
            {
                case "Kerbin": case "Mun": case "Minmus": case "Duna": case "Ike": case "Eve": case "Gilly": case "Moho": case "Dres":
                case "Laythe": case "Vall": case "Tylo": case "Bop": case "Pol": case "Eeloo": return true;
                default: return false;
            }
        }

        static bool Dry(string biome) => biome.Contains("desert") || biome.Contains("badlands") || biome.Contains("dune") || biome.Contains("shore") || biome.Contains("beach");
        static bool Icy(string biome) => biome.Contains("ice") || biome.Contains("pole") || biome.Contains("snow") || biome.Contains("glacier");

        /// <summary>The dust of a world with air and seas, Kerbin's or one like it, by its biome's name.</summary>
        static Color Earth(string biome)
        {
            if (biome.Contains("desert") || biome.Contains("badlands") || biome.Contains("shore") || biome.Contains("beach")) return new Color(0.50f, 0.42f, 0.28f);
            if (biome.Contains("tundra")) return new Color(0.50f, 0.48f, 0.44f);
            if (biome.Contains("mountain")) return new Color(0.36f, 0.33f, 0.30f);
            return new Color(0.30f, 0.25f, 0.17f);
        }

        static readonly List<Color> corners = new List<Color>(1200);
        static readonly List<int> indices = new List<int>(7200);

        /// <summary>
        /// The colour the game gave the world's terrain under a place: its mesh's corner colours (the world's own colour maps and
        /// noise), found by a look straight down at the terrain's layer. As Fragmentation reads it for its scars. False over water, a
        /// building or paving, or where the terrain is not there (yet).
        /// </summary>
        internal static bool TerrainColour(CelestialBody body, Vector3d world, out Color colour)
        {
            colour = Color.grey;
            try
            {
                Vector3 up = (world - body.position).normalized;
                if (!Physics.Raycast((Vector3)world + up * 60f, -up, out RaycastHit hit, 400f, 1 << 15, QueryTriggerInteraction.Ignore)) return false;
                var mc = hit.collider as MeshCollider;
                if (mc == null || hit.triangleIndex < 0 || mc.GetComponent<PQ>() == null) return false;
                Mesh m = mc.sharedMesh;
                if (m == null || !m.isReadable) return false;
                m.GetColors(corners);
                int n = corners.Count, t = hit.triangleIndex * 3;
                if (n == 0) return false;
                m.GetTriangles(indices, 0);
                if (t + 2 >= indices.Count) return false;
                int a = indices[t], b = indices[t + 1], c = indices[t + 2];
                if (a >= n || b >= n || c >= n) return false;
                colour = (corners[a] + corners[b] + corners[c]) / 3f;
                colour.a = 1f;
                return colour.r + colour.g + colour.b > 0.01f;                      // (a quad not yet coloured is black)
            }
            catch (System.Exception) { return false; }
        }
    }
}
