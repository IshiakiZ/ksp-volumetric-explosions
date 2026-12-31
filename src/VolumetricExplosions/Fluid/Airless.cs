using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>(session 612) What went off where there is no air to speak of: the host's account of it (Lab.Airless).</summary>
    public struct AirlessBlast
    {
        public CelestialBody Body;
        /// <summary>Where, in the game's world just now; gravity's way up there, and the ground's.</summary>
        public Vector3d World, Up, Normal;
        public float Gravity;                   // m/s2
        /// <summary>It touches the ground (World is then the place on it, and High how far over it it went off, m); or it is far over
        /// any (it goes its own way round the body from here on).</summary>
        public bool OnGround, Far;
        public float High;
        /// <summary>The wreck's motion over the ground, m/s.</summary>
        public Vector3 Going;
        /// <summary>Kilograms: propellant that burns before it has flown apart; what freezes of the rest; the fine ash of solid propellant.</summary>
        public float Burnt, Ice, Ash;
        /// <summary>The blow: megajoules into the ground, and the speed it was struck at, m/s; how readily the ground gives (0: nothing to dig).</summary>
        public float Megajoules, Hit, Dirt;
        /// <summary>The thin air there: kg/m3 and Pa (0: none).</summary>
        public float AirRho, AirPa;
        /// <summary>Its flame's colours, as the plan's tint: 0 fuel, 1 solid propellant, 2 monopropellant, 3 a battery, 4 hydrogen.</summary>
        public int Kind;
        /// <summary>The ground's albedo there, linear, by colour.</summary>
        public Vector3 Albedo;
    }

    /// <summary>
    /// (session 612, 2026-12-27) Blasts where there is no air, or next to none: on the Mun, in orbit, over the top of the sky. Until
    /// then they were the older particles' (the simulated air has nothing to work in there), a slow orange fire billowing for two or
    /// three seconds and a flat grey dome of dust. Without air nothing billows and nothing hangs: the fire is a flash, over as soon
    /// as its gas has flown apart; what the tanks let out boils and freezes at once and flies on as a white cloud, thinner and
    /// thinner; and the dust goes up in rays and comes down again, all of it, as fast as it went.
    /// (Until session 615 the frost was a heart and white fingers alone, as the dust is rays: one saw a burst of spikes and no vapour.
    /// The player: "also on the mun there would be a vapor cloud". Gas that is let go flies apart as one ball, thick in the
    /// middle, with a thin veil ahead of it, and what billows it had as it broke out only grow. And in session 616: "a relatively
    /// perfect sphere, with dust thrown out at the front of that gas wave": the ball rounder, a ragged ring of dust running out just ahead
    /// of its foot, and the coarser frost left when the vapour is gone, falling back to the ground. GasSound.cs: what is heard of it.)
    ///
    /// Nothing is stepped for it. Every bit keeps the speed it left with, so the cloud is one picture of speeds, stretched by the
    /// time gone by and let fall (Kernels/shaders/airfn.glsl says how, and what is drawn): right at any frame rate and any warp, at
    /// no cost while nothing went off, and its light is worked out once. A frame costs one pass over the part of the screen it
    /// covers, at half the screen's size or less, and one that combs its grain out (aircomb.comp).
    ///
    /// How much there is of everything goes by what was aboard and how hard it struck (Shape, and the host's Lab.Airless).
    /// </summary>
    public sealed class Airless
    {
        sealed class One
        {
            public CelestialBody Body;
            public bool OnGround, Far;
            public double Lat, Lon, Alt;                // where it went off, fixed to the body
            public Orbit Path;                          // (far over any ground) the wreck's own way round the body from there
            public bool Held;                           // (and, for when the craft beside it is lost: where it was from the body at the last frame before that, how it went from the craft, and how old it was)
            public Vector3d Hold, Drift;
            public double HeldAge;
            public Quaternion Born;                     // the body's turn when it went off, turned back: its own frame is the world's axes then
            public Vector3 Up, Normal, Going;
            public float Gravity, Dirt, Hit, Megajoules, AirRho, AirPa, High;
            public float Burnt, Ice, Ash;
            public int Kind;
            public Vector3 Albedo, DustA;
            public double Age;
            public float Drawn;                         // (how thick it was when last drawn, for which to let go first)
            public float Leaving = -1f;                 // (seconds since it was let go for a newer one: it fades out over LeaveIn)
            // ---- its shape (Shape)
            public float Qd, IceM2, Si, Sd, S0, R0, Rf, Burns, Stop, Settle, Lasts, FrostLasts;
            public float Dust;
            public Vector4 PIce, PDust, PDust2, PNorm, PFog, PFog2, PFront;
            public bool Passed;                         // (its gas's own edge has come to the camera: Felt)
            public float V, Reach;                      // (the vapour's cloud: its greatest speed, 0 without one; how far any of it reaches by now, m)
            public Vector3 TurnA, TurnB, SideA, SideB;
            public bool Turned, New, Said;
            // ---- its light, once
            public RenderTexture Light;
            public Vector3 LitBy;
            public float LitSi, LitSd, LitS0;
            public bool Lit;
            // ---- this frame's
            public Vector3d At;
            public Quaternion Turn;
            public float Dist, Way, Fell, Fire, FireLum, Candela;
        }

        readonly List<One> all = new List<One>();
        /// <summary>The most at once: with so many going the thinnest is let go for a new one.</summary>
        const int Most = 8;
        const float LeaveIn = 0.7f;
        public bool Failed;
        public bool Any { get { return !Failed && all.Count > 0; } }
        public int Count { get { return all.Count; } }
        /// <summary>For the log: how many went off, how many joined one just gone off, and the last one's figures.</summary>
        public int Born_, Joined;
        public string Last = "";

        // (what the fingers' map holds on the whole, airjets.comp's: read off it once, research airless/means.py: over all ways the
        // mean of (.45 + .55 min(g, 3)) (.55 + 1.3 r)^3, and of g times r cubed)
        const float HeartMean = 0.76463f, FingerMean = 0.02773f;
        // (and what its rays, their own speeds and their lumps leave of the dust's cone and of its sheet, for the sizes a blast has:
        // airless/dustmass.py; within a twentieth from 0.3 t at 20 m/s to 60 t at 400)
        const float ConeMean = 0.70f, SheetMean = 0.171f;
        // (session 615) With the vapour's cloud (airfn.glsl, fogOf): the share of the frost's shadow the slow heart and the fingers have then, and
        // the cloud's own (the finest frost has the most of it, and more to a kilogram); how much room its picture of speeds takes, of its
        // greatest speed cubed (airless/airlab.py sums it up; a smooth ball's .957); how far its billows stand out and how thin it is between
        // them; and its veil: how much faster (gas alone let out of a tank at 90 K: 400 m/s at the most), its shadow against the cloud's, its streaks.
        const float HeartFogged = 0.40f, FingersFogged = 0.02f, FogMuch = 7f, FogRoom = 0.955f, FogBillow = 0.40f, FogHoles = 0.8f, FogBroad = 0.45f, VeilFar = 2.4f, VeilMuch = 0.045f, VeilStreaks = 0.35f;
        // (session 616) The ball's billows stand out less than half as far as at first, its broadest lumps half as far again (FogBroad): one sees a sphere, a
        // little uneven. The slow heart is the coarser frost, lumps that go up a few tens of metres and come down again (HeartSpeedFogged: of the frost's
        // greatest speed), and outlasts the vapour. And the gas drives so many kilograms of dust before it for each of its own (a
        // third), a little ahead of its edge, so thick (of that speed) and so high; FrontMean: what its streamers leave of such a ring (airless/airlab.py, frontheld);
        // FrontFar: airfn.glsl's FRONTFAR.
        const float HeartSpeedFogged = 0.07f, FrontGas = 0.3f, FrontAhead = 1.05f, FrontThick = 0.13f, FrontHigh = 10.5f * Mathf.Deg2Rad, FrontMean = 0.747f, FrontFar = 1.65f;
        const float HeartSpeed = 0.16f, HeartShare = 0.55f, SheetShare = 0.02f, SheetGas = 0.25f, DustPower = 4.6f;
        const float GasBlow = 0.02f;                               // (MJ to the ground a kilogram burnt over it)
        const float ConeUp = 48f * Mathf.Deg2Rad, ConeWide = 8f * Mathf.Deg2Rad, SheetWide = 6f * Mathf.Deg2Rad;
        /// <summary>Square metres of shadow a kilogram makes: ice grains some 110 microns across; alumina, 16; the ground's dust, 120 and coarser with it.</summary>
        const float IceArea = 14f, AshArea = 48f, DustArea = 7f;
        /// <summary>Frozen propellant in grains that small goes back to gas in seconds: as much off a grain's width in every one, so that
        /// what they cover goes as the square, and none is left after so many (in space, over the ground, and where thin air holds it).
        /// (On the sun's warmth alone it would last a few times longer; but whoever blows a craft up in orbit stands a hundred metres
        /// from it, inside the cloud, and looked at a grey screen for six seconds: gas flies apart into nothing.)</summary>
        const float IceLasts = 5f, IceLastsLow = 5f, IceLastsHeld = 25f;
        /// (session 616) The coarser frost lasts longer, long enough to be seen falling back: what of all of it covers anything by now is counted by that
        /// one's age (Frozen), and the vapour's own share of it against that (Vapour).
        const float FrostLow = 30f, FrostOpen = 12f, FrostHeld = 40f;
        static float Left(One o, float lasts) { float left = Mathf.Max(0f, 1f - (float)o.Age / lasts); return o.IceM2 * left * left + AshArea * o.Ash; }
        static float Frozen(One o) { return Left(o, o.FrostLasts); }
        static float Vapour(One o) { return o.V > 0f ? Left(o, o.Lasts) / Mathf.Max(Frozen(o), 1e-6f) : 1f; }
        /// <summary>The more goes up at once, the less of it ends as fine frost and the faster that flies: it is a tank's skin that is torn
        /// to mist more than its depth, the fire inside takes the rest back to gas, and that fire, which grows with all of it, has the less
        /// frost to push. From so many kilograms on what it covers grows as their root, and its speed as their sixth root. (A rocket with
        /// forty tonnes in it hid all there was to see for seven seconds; now three.)</summary>
        const float IceMuch = 1500f;
        const float SunLux = 133000f;
        /// <summary>A ground's albedo is so many times the light it is drawn as in full sun, taken back through the film's curve (Lab.Airless).</summary>
        internal const float AlbedoBack = Mathf.PI * (1.2f * 24833f / 0.6f) / SunLux;
        static float Filmed(float x) { return Mathf.Clamp01(x * (2.51f * x + 0.03f) / (x * (2.43f * x + 0.59f) + 0.14f)); }

        /// <summary>One more. True where it is this engine's to draw (also where there was nothing to see of it).</summary>
        public bool Add(AirlessBlast b)
        {
            if (Failed || b.Body == null) return false;
            var k = SmokeFlight.Kernels;
            if (k == null || !k.Has("airless") || !k.Has("airlight") || !k.Has("airjets") || !k.Has("airsoft") || !k.Has("aircomb")) return false;
            // (a craft that comes apart is many parts at once, and in the moments after: one cloud)
            foreach (One o in all)
            {
                if (o.Body != b.Body || o.OnGround != b.OnGround || o.Far != b.Far || o.Age > 0.25 || o.Leaving >= 0f) continue;
                Place(o);
                float near = Mathf.Max(10f, 3f * (o.R0 + o.Rf));
                if ((o.At - b.World).magnitude > near) continue;
                o.Burnt += b.Burnt; o.Ice += b.Ice; o.Ash += b.Ash; o.Megajoules += b.Megajoules;
                o.Hit = Mathf.Max(o.Hit, b.Hit); o.Dirt = Mathf.Max(o.Dirt, b.Dirt);
                if (b.Burnt > 0.5f * o.Burnt) o.Kind = b.Kind;
                o.New = true; Joined++;
                return true;
            }
            // (nothing burns, freezes or flies off the ground: a part that broke in open space leaves its pieces and its sparks)
            if (b.Burnt < 0.05f && b.Ice < 0.05f && b.Ash < 0.02f && !(b.Dirt > 0f && b.Megajoules > 1e-4f)) return true;
            // (Too many: the one there is the least of to see is let go, fading out over a good half second. It went at once until 2026-12-27:
            // a rocket that lost its tanks one by one on Minmus stood in a white haze of theirs, and with the ninth, a battery's, the
            // haze was gone from one frame to the next.)
            int kept = 0, thin = -1;
            for (int i = 0; i < all.Count; i++) if (all[i].Leaving < 0f) { kept++; if (thin < 0 || Shows(all[i]) < Shows(all[thin])) thin = i; }
            if (kept >= Most) all[thin].Leaving = 0f;
            if (all.Count >= Most + 4)
            {
                int gone = 0;
                for (int i = 1; i < all.Count; i++) if (all[i].Leaving > all[gone].Leaving) gone = i;
                Drop(gone);
            }
            var n = new One
            {
                Body = b.Body, OnGround = b.OnGround, Far = b.Far, Lat = b.Body.GetLatitude(b.World, false), Lon = b.Body.GetLongitude(b.World, false),
                Alt = b.Body.GetAltitude(b.World), Born = Quaternion.Inverse(b.Body.bodyTransform.rotation),
                Up = ((Vector3)b.Up).normalized, Normal = b.OnGround ? ((Vector3)b.Normal).normalized : ((Vector3)b.Up).normalized, Going = b.Going, Gravity = b.Gravity,
                Dirt = b.Dirt, Hit = b.Hit, Megajoules = b.Megajoules, AirRho = b.AirRho, AirPa = b.AirPa, Burnt = b.Burnt, Ice = b.Ice, Ash = b.Ash, Kind = b.Kind, High = b.High,
                Albedo = b.Albedo, New = true, Drawn = float.MaxValue
            };
            if (b.Far)
            {
                double ut = Planetarium.GetUniversalTime();
                n.Path = new Orbit();
                n.Path.UpdateFromStateVectors((b.World - b.Body.position).xzy, ((Vector3d)b.Going + b.Body.getRFrmVel(b.World)).xzy, b.Body, ut);
            }
            all.Add(n); Born_++;
            return true;
        }

        void Drop(int i)
        {
            One o = all[i];
            if (o.Light != null) { o.Light.Release(); UnityEngine.Object.Destroy(o.Light); o.Light = null; }
            all.RemoveAt(i);
        }

        /// <summary>
        /// What it throws and how fast, from what blew up. The ice: the lungs of a tank opened to nothing blow it out at some 160 m/s at
        /// the most (the vapour of a cold liquid at its boiling point, half its speed of sound with the frost it carries), over half of
        /// it far slower. The dust: what a blow of so many megajoules digs out of loose ground (craters in sand go as its energy to
        /// the 0.8 or 0.9, and shallower the heavier things are: Holsapple's scaling), most of it barely leaving the hole, a little as
        /// fast as the blow itself. The fire: gas that flies apart as it burns, lit for a tenth to a third of a second.
        /// </summary>
        static void Shape(One o)
        {
            float g = Mathf.Max(o.Gravity, 0.05f);
            float big = Mathf.Clamp(o.Ice / IceMuch, 1f, 60f);
            o.Si = 160f * Mathf.Pow(big, 1f / 6f);
            o.IceM2 = IceArea * o.Ice / Mathf.Sqrt(big);
            o.Dust = o.OnGround && o.Dirt > 0f ? o.Dirt * Tune.AirlessDug * Mathf.Pow(o.Megajoules + GasBlow * o.Burnt, 0.9f) * Mathf.Pow(1.63f / g, 0.4f) : 0f;
            float crater = Mathf.Pow(o.Dust / 1500f, 1f / 3f);
            // (session 616: and what the gas drives before it, off ground that gives)
            bool fogged = Tune.AirlessFog > 0f && ClimbTrail.Lumps() != null;
            float driven = fogged && o.OnGround ? Tune.AirlessFront * FrontGas * Mathf.Clamp01(o.Dirt) * (o.Burnt + o.Ice) : 0f;
            o.Dust += driven;
            o.Qd = DustArea * o.Dust;
            float front = o.Dust > 0f ? driven / o.Dust : 0f;
            o.S0 = 1.6f * Mathf.Sqrt(g * Mathf.Max(crater, 0.3f));
            // (a blow throws it up out of its crater; the gas alone, of a tank that burst where it stood, sweeps the more of it off along
            // the ground, and carries the finest of it faster the more gas there was)
            float gas = GasBlow * o.Burnt, low = SheetShare + SheetGas * gas / Mathf.Max(gas + o.Megajoules, 1e-3f);
            o.Sd = Mathf.Min(320f, 30f + Mathf.Max(0.8f * o.Hit, 45f * Mathf.Pow(o.Burnt / 1000f, 1f / 3f)));
            o.Rf = 0.7f * Mathf.Pow(o.Burnt, 1f / 3f) * (o.Kind == 3 ? 1.4f : 1f);
            // (0.15.3: longer, two to four times. By a third of a second it was over before one saw that there had been any: "there should be at least a little bit of fire", a player, 2026-12-30)
            o.Burns = 0.42f * Mathf.Pow(o.Burnt / 1000f, 1f / 3f) + 0.35f;
            o.R0 = 0.6f * Mathf.Pow((o.Burnt + 2f * o.Ice) / 1000f, 1f / 3f) + 0.4f;
            // (thin air stops what flies once it has swept up as much of it as flew off, and a grain of ice in 0.04 / rho metres; and then
            // it hangs, and settles as grains that small do in air that thin)
            o.Stop = float.PositiveInfinity; o.Settle = float.PositiveInfinity;
            if (o.AirRho > 1e-9f)
            {
                float kg = Mathf.Max(o.Burnt + o.Ice + o.Ash + 0.1f * o.Dust, 1f);
                o.Stop = (Mathf.Pow(3f * kg / (4f * Mathf.PI * o.AirRho), 1f / 3f) + 0.042f / o.AirRho) / o.Si;
                o.Settle = 0.016f * (1f + 480f / Mathf.Max(o.AirPa, 0.01f));
                if (o.Stop > 300f) { o.Stop = float.PositiveInfinity; o.Settle = float.PositiveInfinity; }
            }
            // (with nothing on any side of it, a third faster than over ground, which takes up half the push)
            bool open = float.IsInfinity(o.Stop) && o.Far;
            if (open) o.Si *= 1.35f;
            o.Lasts = open ? IceLasts : float.IsInfinity(o.Stop) ? IceLastsLow : IceLastsHeld;
            o.FrostLasts = !fogged ? o.Lasts : open ? FrostOpen : float.IsInfinity(o.Stop) ? FrostLow : FrostHeld;
            // ---- so that each picture of speeds holds one (kilogram, once their shadows are laid on it)
            float half = o.OnGround ? 0.5f : 1f, sh = (fogged ? HeartSpeedFogged : HeartSpeed) * o.Si;
            float heart = HeartMean * half * 4f * Mathf.PI * sh * sh * sh * Mathf.Sqrt(Mathf.PI) / 4f;
            float finger = FingerMean * half * o.Si * o.Si * o.Si * 4f * Mathf.PI * 8f / 105f;        // (of one: the integral of (1 - x2)^2 x2)
            double cone = 0, sheet = 0, slow = 0, fast = 0;
            const int N = 256;
            for (int i = 0; i < N; i++)
            {
                double el = (i + 0.5) / N * (0.5 * Math.PI), c = (el - ConeUp) / ConeWide, s = el / SheetWide;
                cone += Math.Exp(-c * c) * Math.Cos(el); sheet += Math.Exp(-s * s) * Math.Cos(el);
                // (the speeds close together where they are slow)
                double q = (i + 0.5) / N, v = o.Sd * q * q, dv = 2.0 * o.Sd * q / N;
                double e = 1.0 - Math.Min(Math.Max((v / o.Sd / 0.72 - 0.35) / 0.65, 0.0), 1.0);
                slow += Math.Pow(1.0 + v / o.S0, -DustPower) * v * v * e * dv;
                fast += v * v / (v * v + 0.0025 * o.Sd * o.Sd) * e * dv;
            }
            double de = 0.5 * Math.PI / N;
            cone *= de * 2.0 * Math.PI * slow; sheet *= de * 2.0 * Math.PI * fast;
            float heartShare = fogged ? HeartFogged : HeartShare, fingerShare = fogged ? FingersFogged : 1f - HeartShare;
            o.V = fogged ? Tune.AirlessFog * o.Si : 0f;
            o.PFog = new Vector4(o.V, fogged ? FogMuch / (FogRoom * half * o.V * o.V * o.V) : 0f, FogBillow, FogHoles);
            o.PFog2 = new Vector4(VeilFar, VeilMuch * FogRoom / (VeilFar * VeilFar * VeilFar * 4f * Mathf.PI * 16f / 315f), VeilStreaks, FogBroad);     // (of a veil: the integral of (1 - x2)^3 x2)
            float vf = FrontAhead * o.V;
            o.PFront = front > 0f ? new Vector4(vf, front / (FrontMean * vf * vf * vf * Mathf.Sqrt(Mathf.PI) * FrontThick * (1f + 1.5f * FrontThick * FrontThick) * 2f * Mathf.PI * (0.5f * Mathf.Sqrt(Mathf.PI) * FrontHigh)), FrontThick, FrontHigh) : Vector4.zero;
            o.PIce = new Vector4(o.Si, sh, heartShare, o.OnGround ? 1f : 0f);
            o.PDust = new Vector4(o.Sd, o.S0, DustPower, 0.9f);
            o.PDust2 = new Vector4(ConeUp, ConeWide, SheetWide, 0f);
            o.PNorm = new Vector4(heartShare / heart, fingerShare / finger, (float)((1.0 - front) * (1.0 - low) / (cone * ConeMean)), (float)((1.0 - front) * low / (sheet * SheetMean)));
            // (what the light falls on: a grain's own share, from the ground's albedo as a deep bed of such grains sends it back)
            for (int i = 0; i < 3; i++) { float a = Mathf.Clamp(o.Albedo[i], 0.01f, 0.95f), r = (1f - a) / (1f + a); o.DustA[i] = 1f - r * r; }
            if (!o.Turned)
            {
                // (every blast its own: turned by where it was, the same place the same wherever a test flies it from)
                o.Turned = true;
                var luck = new System.Random(unchecked((int)(o.Lat * 1e6) * 31 + (int)(o.Lon * 1e6) * 7 + (int)(o.Burnt * 10f) + (int)(o.Ice * 10f)));
                float u = (float)luck.NextDouble(), v = 2f * Mathf.PI * (float)luck.NextDouble(), w = 2f * Mathf.PI * (float)luck.NextDouble();
                var turn = new Quaternion(Mathf.Sqrt(1f - u) * Mathf.Sin(v), Mathf.Sqrt(1f - u) * Mathf.Cos(v), Mathf.Sqrt(u) * Mathf.Sin(w), Mathf.Sqrt(u) * Mathf.Cos(w));
                o.TurnA = turn * Vector3.right; o.TurnB = turn * Vector3.up;
                Vector3 any = Mathf.Abs(o.Normal.y) < 0.9f ? Vector3.up : Vector3.right;
                Vector3 a = Vector3.Cross(o.Normal, any).normalized, b = Vector3.Cross(o.Normal, a);
                float at = 2f * Mathf.PI * (float)luck.NextDouble();
                o.SideA = Mathf.Cos(at) * a + Mathf.Sin(at) * b; o.SideB = Vector3.Cross(o.Normal, o.SideA);
            }
            o.New = false;
        }

        /// <summary>Where its middle is by now, how its frame is turned, how far what left at 1 m/s has got, and how far all of it has fallen.</summary>
        static void Place(One o)
        {
            float t = (float)o.Age;
            o.Turn = o.Body.bodyTransform.rotation * o.Born;
            bool thin = !float.IsInfinity(o.Stop);
            o.Way = (thin ? o.Stop * (1f - Mathf.Exp(-t / o.Stop)) * (1f + 0.12f * Mathf.Sqrt(Mathf.Max(t / o.Stop - 1f, 0f))) : t) + o.R0 / 60f;
            float fell = thin ? o.Gravity * o.Settle * (t - o.Settle * (1f - Mathf.Exp(-t / o.Settle))) : 0.5f * o.Gravity * t * t;
            o.Fell = o.Far && !thin ? 0f : fell;
            if (o.Far && o.Path != null && !thin)
            {
                Vessel ship = FlightGlobals.ActiveVessel;
                if (o.Held && (ship == null || ship.state == Vessel.State.DEAD))
                {
                    // (a craft lost with nothing left of it: from then on the game's world no longer goes along with it, at once, and all that
                    // still flies its orbit would be off at some kilometres a second. The camera had flown beside it, and so it goes on
                    // for what is left of the blast: the cloud drifts on as it had, seen from there)
                    o.At = o.Body.position + o.Hold + o.Drift * (o.Age - o.HeldAge);
                    return;
                }
                o.At = o.Path.getPositionAtUT(Planetarium.GetUniversalTime());
                // (the game moves things in its physics' steps, and the picture is drawn between them: carried on by as much, beside the
                // craft being flown, whose own motion the camera goes along with)
                if (ship != null)
                {
                    Vector3d drift = o.Path.getOrbitalVelocityAtUT(Planetarium.GetUniversalTime()).xzy - ship.obt_velocity;
                    if (VolumetricExplosions.Warp.Rate <= 1f) o.At += drift * Mathf.Clamp(Time.time - Time.fixedTime, 0f, 0.05f);
                    o.Held = true; o.Hold = o.At - o.Body.position; o.Drift = drift; o.HeldAge = o.Age;
                }
                return;
            }
            o.At = o.Body.GetWorldSurfacePosition(o.Lat, o.Lon, o.Alt);
            // (over the ground, and not on it: the middle goes on as the wreck went)
            if (!o.OnGround) o.At += (Vector3d)(o.Turn * o.Going) * (thin ? o.Stop * (1f - Mathf.Exp(-t / o.Stop)) : t);
        }

        /// <summary>How deep it still is, looked through at its middle: under some thousandths there is nothing to see.</summary>
        static float Depth(One o)
        {
            float w2 = Mathf.Max(o.Way * o.Way, 1e-6f), sh = o.PIce.y;
            float ice = Frozen(o) * (o.PIce.z / (Mathf.PI * sh * sh) + (o.V > 0f ? Vapour(o) * 1.07f * FogMuch / ((o.OnGround ? 0.5f : 1f) * o.V * o.V) : 0f)) / w2;
            if (!float.IsInfinity(o.Stop)) ice *= Fade(o);
            float dust = 0f;
            if (o.Qd > 0f)
            {
                // (of the dust only what left fast enough to be up there yet)
                float up = Mathf.Max(0.67f * o.Gravity * (float)o.Age, o.S0);
                if (up < 0.8f * o.Sd) dust = o.Qd * Mathf.Pow(up / o.S0, 3f - DustPower) / (Mathf.PI * up * up * w2);
            }
            return Mathf.Max(ice, dust);
        }
        static float Fade(One o) { return Mathf.Exp(-Mathf.Max(0f, (float)o.Age - 3f * o.Stop) / 20f); }
        static float Left(One o) { float x = Mathf.Clamp01(o.Leaving / LeaveIn); return 1f - x * x * (3f - 2f * x); }

        /// <summary>How much of it there is to see from where the camera is: how deep it is through its middle, or, from within it, round the camera.</summary>
        static float Shows(One o)
        {
            if (o.Drawn >= float.MaxValue) return float.MaxValue;
            Camera cam = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
            if (cam == null) return o.Drawn;
            Vector3 v = (Vector3)((Vector3d)cam.transform.position - o.At + (Vector3d)(o.Turn * o.Up) * o.Fell) / Mathf.Max(o.Way, 1e-3f);
            float s = v.magnitude, x = s / (0.5f * o.Si), sh = o.PIce.y, w2 = Mathf.Max(o.Way * o.Way, 1e-6f), round = 0f;
            // (the mean over all ways of its picture of speeds, airfn.glsl's, times the way out from there: as far again as it is from the middle)
            float ice = Frozen(o) * (float.IsInfinity(o.Stop) ? 1f : Fade(o));
            round += ice * (o.PNorm.x * 0.76f * Mathf.Exp(-s * s / (sh * sh)) + (x < 1f ? o.PNorm.y * 0.22f * (1f - x * x) * (1f - x * x) : 0f) + (o.V > 0f && s < o.V ? Vapour(o) * o.PFog.y * (1f - s * s / (o.V * o.V)) * (1f - s * s / (o.V * o.V)) : 0f));
            if (o.Qd > 0f && s < o.Sd)
            {
                float el = Mathf.Asin(Mathf.Clamp(Vector3.Dot(v, o.Turn * o.Normal) / Mathf.Max(s, 1e-3f), -1f, 1f)), c = (el - ConeUp) / (2f * ConeWide), low = el / (2f * SheetWide);
                round += o.Qd * (o.PNorm.z * Mathf.Pow(1f + s / o.S0, -DustPower) * Mathf.Exp(-c * c) + o.PNorm.w * Mathf.Exp(-low * low) / (s * s + 0.0025f * o.Sd * o.Sd));
            }
            return Mathf.Max(o.Drawn * Mathf.Clamp01(0.5f * o.Way * Mathf.Max(sh, o.S0) / Mathf.Max(s * o.Way, 1f) + 0.05f), round * Mathf.Max(s, 1f) / w2);
        }

        /// <summary>
        /// (session 616) What the gas does to who stands there just now: how hard it pushes, Pa, its density times its speed squared, all blasts' together; how hard
        /// the dust does that it drives before it; and, where the front of a blast's gas has come there since the last call, how hard that one will push at the
        /// most, and how far it has come, m (GasSound.cs hears by it). The gas is half of what the tanks held of frost, and all that burnt; a seventh of it runs ahead as the veil,
        /// more than twice as fast as the ball: it pushes hardest where it is at two thirds of its own greatest speed, and comes as the view fills with white, long before the ball's own edge does.
        /// </summary>
        internal float Felt(Vector3d at, out float grit, out float came, out float far)
        {
            float push = 0f;
            grit = came = far = 0f;
            foreach (One o in all)
            {
                float kg = o.Burnt + o.Ice;
                if (o.New || o.Leaving >= 0f || !(kg > 0.5f) || !(o.Way > 1e-3f)) continue;
                Vector3 up = o.Turn * o.Normal, along = o.OnGround ? 0.5f * (o.Turn * Vector3.ProjectOnPlane(o.Going, o.Normal)) : Vector3.zero;
                Vector3 v = (Vector3)(at - o.At + (Vector3d)(o.Turn * o.Up) * o.Fell) / o.Way - along;
                float s = v.magnitude, half = o.OnGround ? 0.5f : 1f, V = o.V > 0f ? o.V : 0.8f * o.Si, W = VeilFar * V, w3 = o.Way * o.Way * o.Way;
                float slowed = float.IsInfinity(o.Stop) ? 1f : Mathf.Exp(-2f * (float)o.Age / o.Stop);
                float e = Mathf.Max(0f, 1f - s * s / (V * V)), q = Mathf.Max(0f, 1f - s * s / (W * W));
                push += slowed * s * s / w3 * kg * (0.86f * e * e / (FogRoom * half * V * V * V) + 0.14f * q * q * q / (half * W * W * W * 4f * Mathf.PI * 16f / 315f));
                if (o.PFront.x > 0f)
                {
                    float el = Mathf.Asin(Mathf.Clamp(Vector3.Dot(v, up) / Mathf.Max(s, 1e-3f), -1f, 1f)), a = (s / o.PFront.x - 1f) / (1.6f * FrontThick), b = Mathf.Max(el, 0f) / FrontHigh;
                    grit += slowed * s * s / w3 * o.Dust * o.PFront.y * Mathf.Exp(-a * a - b * b);
                }
                if (o.Passed || s >= 0.78f * W) continue;
                o.Passed = true;
                // (of the ball's and the veil's greatest push at one place the ball's is the greater, by half: 0.86 and 0.14 of the gas times the most of (1 - x2)^2 x^5 and (1 - x2)^3 x^5)
                float r = Mathf.Max(s * o.Way, 5f), most = slowed * 0.0391f * kg * V * V / (FogRoom * half * r * r * r);
                if (most > came) { came = most; far = r; }
#if DEV
                VolumetricExplosions.Blast.Note("the edge of a cloud " + (float)o.Age + " s old comes, " + r.ToString("F0") + " m from its middle, " + (o.At - at).magnitude.ToString("F0") + " m from where it went off: " + most.ToString("G3") + " Pa at the most; V "
                    + V.ToString("F0") + " m/s, way " + o.Way.ToString("F2") + ", along " + along.magnitude.ToString("F0") + ", " + o.Burnt.ToString("F0") + " kg burnt, " + o.Ice.ToString("F0") + " kg frozen, " + o.Dust.ToString("F0") + " kg of dust");
#endif
            }
            return push;
        }
        /// <summary>(session 616) Whether a blast just gone off there let out gas that will carry its sound.</summary>
        internal bool GasNear(Vector3d at)
        {
            foreach (One o in all)
                if (o.Age < 2.0 && o.Burnt + o.Ice > 0.5f && (o.At - at).magnitude < Mathf.Max(60f, 4f * (o.R0 + o.Rf))) return true;
            return false;
        }

        /// <summary>Once a frame, before anything is drawn.</summary>
        public void Step()
        {
            float dt = Time.deltaTime * Mathf.Max(1f, VolumetricExplosions.Warp.Rate);
            for (int i = all.Count - 1; i >= 0; i--)
            {
                One o = all[i];
                if (o.Body == null) { Drop(i); continue; }
                if (o.New) Shape(o);
                if (!o.Said) { o.Said = true; Say(o); }
                o.Age += dt;
                if (o.Leaving >= 0f) { o.Leaving += Mathf.Max(dt, 1e-4f); if (o.Leaving >= LeaveIn) { Drop(i); continue; } }
                Place(o);
                FireNow(o);
                o.Drawn = o.Age < 0.5 ? float.MaxValue : Depth(o);
                if (o.Drawn < 0.004f && o.Fire <= 0f || o.Age > 180.0) Drop(i);
            }
            Lamps();
        }

        void Say(One o)
        {
            Last = o.Burnt.ToString("F0") + " kg burnt in " + o.Burns.ToString("F2") + " s, " + o.Ice.ToString("F0") + " kg frozen" + (o.Ash > 0f ? ", " + o.Ash.ToString("F0") + " kg of ash" : "")
                   + (o.Dust > 0f ? ", " + o.Dust.ToString("F0") + " kg of dust (" + o.Megajoules.ToString("F1") + " MJ, struck at " + o.Hit.ToString("F0") + " m/s) up to " + o.Sd.ToString("F0") + " m/s" : "")
                   + (float.IsInfinity(o.Stop) ? "" : ", stopped by the thin air in " + (o.Stop * o.Si).ToString("F0") + " m")
                   + (o.OnGround ? ", on the ground" : o.Far ? ", in space" : ", over the ground") + ", " + o.Body.bodyName;
            if (VolumetricExplosions.Lab.Chatty) Debug.Log("[SmokeLab] a blast with no air round it: " + Last);
        }

        /// <summary>The fire by now: full within a frame or two, burning as long as its propellant lasts together, then gone.</summary>
        static void FireNow(One o)
        {
            float t = (float)o.Age, tb = o.Burns;
            o.Fire = o.FireLum = o.Candela = 0f;
            if (!(o.Burnt > 0.02f) || t > 2f * tb) return;
            float late = Mathf.Max(0f, t / tb - 0.75f), on = Mathf.Min(1f, (t + 0.012f) / (0.12f * tb)) * Mathf.Exp(-late * late / 0.03f);
            if (on < 1e-3f) return;
            // (with nothing to hold it it swells as it burns, some three tenths as fast as the gas flies off, and cools: Heat. A flash that is white for an instant, and then a flame as bright as the camera still
            // shows its orange: at sixty times what is white here it stayed a white lamp in the fog all along)
            o.Fire = (o.Rf * (0.45f + 0.55f * Mathf.Min(1f, t / (0.35f * tb))) + 0.3f * Mathf.Max(o.V, 0.6f * o.Si) * Mathf.Min(t, 1.2f * tb)) * Mathf.Sqrt(on);
            o.FireLum = Tune.AirlessFire * on * (0.07f + 0.93f * Mathf.Exp(-t / (0.1f * tb))) * Mathf.Exp(-0.8f * t / tb) * (o.Kind == 1 ? 1.5f : o.Kind == 2 ? 0.3f : o.Kind == 4 ? 0.35f : 1f);
            o.Candela = o.FireLum * Mathf.PI * o.Rf * Mathf.Max(o.Rf, 0.5f * o.Fire) * on * 1.6f;
        }
        /// <summary>(0.15.3) What is left of the fire's heat, 1 as it lights: from yellow to a dull orange as it swells.</summary>
        static float Heat(One o) { return Mathf.Lerp(1f, 0.68f, Mathf.Clamp01((float)o.Age / (1.3f * o.Burns))); }
        static Vector3 FireColour(One o)
        {
            // (what burns with a colour of its own keeps it; kerosene and solid propellant go from yellow to orange as they cool)
            Vector3 c = FireColour(o.Kind);
            return o.Kind == 3 || o.Kind == 4 ? c : Vector3.Lerp(c, new Vector3(1f, 0.40f, 0.11f), Mathf.Clamp01((float)o.Age / (0.7f * o.Burns)));
        }
        static Vector3 FireColour(int kind)
        {
            return kind == 1 ? new Vector3(1f, 0.84f, 0.62f) : kind == 2 ? new Vector3(1f, 0.80f, 0.60f) : kind == 3 ? new Vector3(0.62f, 0.78f, 1f)
                 : kind == 4 ? new Vector3(0.95f, 0.86f, 1f) : new Vector3(1f, 0.72f, 0.42f);
        }

        // ---------------------------------------------------------------- the light its flash throws on the game's own scene
        readonly List<Light> lamps = new List<Light>();
        GameObject lampRoot;
        void Lamps()
        {
            int n = 0;
            if (Tune.AirlessLamp > 0f)
                foreach (One o in all)
                {
                    if (!(o.Candela > 0f) || n >= 3) continue;
                    if (lampRoot == null) lampRoot = new GameObject("SmokeLab airless lamps");
                    if (lamps.Count <= n)
                    {
                        var go = new GameObject("SmokeLab airless lamp " + n);
                        go.transform.parent = lampRoot.transform;
                        var made = go.AddComponent<Light>();
                        made.type = LightType.Point; made.shadows = LightShadows.None; made.renderMode = LightRenderMode.Auto; made.enabled = false;
                        lamps.Add(made);
                    }
                    Light l = lamps[n];
                    // (as SceneLights.Set: far enough that it has fallen to half a hundredth of the sun's light at the edge, within reason)
                    float range = Mathf.Clamp(Mathf.Sqrt(o.Candela / 500f), 20f, 800f), k = Tune.AirlessLamp * 25f * o.Candela / (100000f * range * range);
                    Vector3 c = FireColour(o.Kind);
                    l.transform.position = (Vector3)(o.At + (Vector3d)(o.Turn * o.Normal) * Mathf.Max(0.6f * o.Fire, 1.5f));
                    l.range = range; l.intensity = Mathf.Min(k, 8f); l.color = new Color(c.x, c.y, c.z, 1f); l.enabled = k > 0.02f;
                    n++;
                }
            for (; n < lamps.Count; n++) if (lamps[n] != null) lamps[n].enabled = false;
        }

        // ---------------------------------------------------------------- drawn
        readonly List<Kernel> mine = new List<Kernel>();
        Kernel kJets, kSoft, kLight, kDraw, kComb, composite, glare, glareUp, hisDim;
        readonly RenderTexture[] glareLevels = new RenderTexture[5];
        RenderTexture jets;
        readonly List<One> order = new List<One>();
        Vector3d eyeNow;
        int Farther(One a, One b) { return b.Dist.CompareTo(a.Dist); }
        Comparison<One> farther;
        /// <summary>For the log: the processor's time handing the card a frame of them, ms, and the last picture's size.</summary>
        public float RunMs;
        public int Wide, Tall, Steps;

        Kernel Take(string name) { var k = SmokeFlight.Kernels.Get(name); mine.Add(k); return k; }
        static RenderTexture Made(int w, int h, RenderTextureFormat f, string name)
        {
            var t = new RenderTexture(w, h, 0, f, RenderTextureReadWrite.Linear) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            t.Create();
            return t;
        }
        static void Free(ref RenderTexture t) { if (t != null) { t.Release(); UnityEngine.Object.Destroy(t); t = null; } }

        static readonly Vector3 LevelWay = new Vector3(0f, 0f, 1f);

        /// <summary>
        /// All of them over the game's picture (src, to dst): one after the other, each with its grain combed out laid in with the others by
        /// what lies before what (aircomb.comp), then all laid on as any of the air's smoke is (SmokeLight.Compose). False if there is nothing to draw.
        /// </summary>
        /// <param name="scale">The smoke's own picture size against the screen (its settings' and its guard's).</param>
        /// <param name="ev100">The exposure the game's scene is lit for; <paramref name="evShown"/> the one the finished picture is shown at (a film may have opened it).</param>
        public bool Draw(Camera cam, RenderTexture src, RenderTexture dst, float scale, float ev100, float evShown, float glareShare, Texture depth, bool linear, LaidClouds cloudsA, LaidClouds cloudsB, Vector2 tanHalf)
        {
            if (all.Count == 0) { iris = seen = waited = 0f; return false; }
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            if (kDraw == null)
            {
                kJets = Take("airjets"); kSoft = Take("airsoft"); kLight = Take("airlight"); kDraw = Take("airless"); kComb = Take("aircomb");
                composite = Take("composite"); glare = Take("glare_mode0"); glareUp = Take("glare_mode1"); hisDim = Take("hisdim");
                farther = Farther;
            }
            if (jets == null || !jets.IsCreated())
            {
                // (drawn once a game, and the softer and softer ones made of it laid beside it: airfn.glsl, jetsAt)
                Free(ref jets);
                var fine = Made(1024, 1024, RenderTextureFormat.ARGBHalf, "SmokeLab/airless fingers, fine");
                kJets.I3("uN", 1024, 1024, 0).RunFlat(fine);
                jets = Made(1536, 1024, RenderTextureFormat.ARGBHalf, "SmokeLab/airless fingers");
                kSoft.I3("uN", 1536, 1024, 0).Flat("uFine", fine).RunFlat(jets);
                Free(ref fine);
            }
            // (its size: the smoke's own, and no more than so many pixels: a cloud this soft shows no more of them, and what it costs
            // goes with their number)
            float most = Mathf.Max(Tune.AirlessPixels, 0.05f) * 1e6f, all_ = (float)cam.pixelWidth * cam.pixelHeight;
            float size = Mathf.Min(Mathf.Clamp(scale, 0.25f, 1f), Mathf.Sqrt(most / all_));
            int w = Mathf.Max(64, Mathf.RoundToInt(cam.pixelWidth * size)), h = Mathf.Max(36, Mathf.RoundToInt(cam.pixelHeight * size));
            Wide = w; Tall = h;
            Transform ct = cam.transform;
            eyeNow = (Vector3d)ct.position;
            Vector3 camR = ct.right, camU = ct.up, camF = ct.forward;
            float tan = Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad);
            bool hasDepth = depth != null;
            var dpar = hasDepth ? new Vector4(1f, cam.nearClipPlane, cam.farClipPlane, SystemInfo.usesReversedZBuffer ? 1f : 0f) : Vector4.zero;
            Texture dtex = hasDepth ? depth : Texture2D.whiteTexture;
            Steps = Mathf.Clamp(Mathf.RoundToInt(Tune.AirlessSteps * (scale >= 0.9f ? 1f : scale >= 0.45f ? 0.8f : 0.6f)), 8, 96);
            order.Clear();
            foreach (One o in all)
            {
                if (o.New) Shape(o);
                Place(o);                                   // (the world may have been shifted since the frame's start)
                o.Dist = (float)(o.At - (Vector3d)(o.Turn * o.Up) * o.Fell - eyeNow).magnitude;
                order.Add(o);
            }
            order.Sort(farther);
            RenderTexture pic = Temp(w, h, FilterMode.Bilinear), aux = Temp(w, h, FilterMode.Point), shown = Temp(w, h, FilterMode.Bilinear), told = Temp(w, h, FilterMode.Point);
            RenderTexture shown1 = order.Count > 1 ? Temp(w, h, FilterMode.Bilinear) : null, told1 = order.Count > 1 ? Temp(w, h, FilterMode.Point) : null;
            RenderTexture scene = null, done = null;
            float white = 1.2f * Mathf.Pow(2f, ev100), whiteShown = 1.2f * Mathf.Pow(2f, evShown), balls = 0f;
            try
            {
                for (int i = 0; i < order.Count; i++)
                {
                    One o = order[i];
                    if (i > 0) { Swap(ref shown, ref shown1); Swap(ref told, ref told1); }
                    float ball;
                    Vector3 to = DrawOne(o, cam, pic, aux, w, h, camR, camU, camF, tan, dtex, dpar, white, out ball);
                    kComb.Flat("uNew", pic).Flat("uAux", aux).F("uHasUnder", i > 0 ? 1f : 0f).Flat("uUnder", i > 0 ? (Texture)shown1 : Texture2D.blackTexture).Flat("uUnderAux", i > 0 ? (Texture)told1 : Texture2D.blackTexture)
                         .V("uMid", new Vector3(Vector3.Dot(to, camR), Vector3.Dot(to, camU), Vector3.Dot(to, camF))).F("uBall", o.Reach).F("uTanHalf", tan).I3("uRes", w, h, 0).F("uWhite", whiteShown)
                         .I("uSide", Mathf.Clamp(Mathf.RoundToInt(Tune.AirlessComb), 0, 16)).F("uLast", i == order.Count - 1 ? 1f : 0f).F("uSoft", Mathf.Max(0.5f, 0.15f * Mathf.Min(ball, balls))).RunFlat(shown, told);
                    balls = Mathf.Max(balls, ball);
#if DEV
                    if (benchTimes > 0 && o == all[all.Count - 1]) Timed(o, pic, aux, shown, told);
#endif
                }
                scene = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
                Graphics.Blit(src, scene);
                done = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
                // (aux as the trails drawn alone hand it: what is let through, by red and by blue, and how far off it lies: hisdim.comp hides
                // it behind clouds by that)
                SmokeLight.Compose(composite, glare, glareUp, glareLevels, scene, shown, done, evShown, linear, glareShare, told, depth, dpar, cloudsA.On || cloudsB.On, cloudsA, cloudsB, hisDim, tanHalf, 1f, Look(shown, whiteShown));
                Graphics.Blit(done, dst);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(pic); RenderTexture.ReleaseTemporary(aux); RenderTexture.ReleaseTemporary(shown); RenderTexture.ReleaseTemporary(told);
                if (shown1 != null) RenderTexture.ReleaseTemporary(shown1);
                if (told1 != null) RenderTexture.ReleaseTemporary(told1);
                if (scene != null) RenderTexture.ReleaseTemporary(scene);
                if (done != null) RenderTexture.ReleaseTemporary(done);
            }
            RunMs = Mathf.Lerp(RunMs, (float)((System.Diagnostics.Stopwatch.GetTimestamp() - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency), 0.1f);
            return true;
        }

        /// <summary>
        /// The camera's iris: a cloud of ice in the sun is ten times as bright as the Mun's ground, and where one goes off close by, the
        /// camera stands within it a second later. Set for the ground, it then showed three to four seconds of nothing but white. So
        /// what the clouds put on the screen is measured (a few hundred of its dots, read back without waiting), and the picture closed
        /// for it as Natural Light's eye closes for a bright view, by seven tenths of the stops it is over a middling one: after a
        /// quarter of a second (a flash is over by then), fast; and opened again slowly. That eye itself reads the picture before
        /// any smoke is laid on it (how many stops, now).
        /// </summary>
        float Look(RenderTexture shown, float whiteShown)
        {
            if (Tune.AirlessIris <= 0f || !SystemInfo.supportsAsyncGPUReadback) return iris = 0f;
            float dt = Time.captureFramerate > 0 ? Time.deltaTime : Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (!asked)
            {
                if (small == null || !small.IsCreated()) { Free(ref small); small = Made(32, 18, RenderTextureFormat.ARGBFloat, "SmokeLab/airless, how bright"); }
                Graphics.Blit(shown, small);
                asked = true;
                float per = 0.6f / whiteShown;
                UnityEngine.Rendering.AsyncGPUReadback.Request(small, 0, r =>
                {
                    asked = false;
                    if (r.hasError) return;
                    var dots = r.GetData<Vector4>();
                    float sum = 0f;
                    for (int i = 0; i < dots.Length; i++) { float x = dots[i].y * per; if (x > 0f) sum += Mathf.Min(x, 4f); }
                    seen = sum / Mathf.Max(dots.Length, 1);
                });
            }
            float wanted = Mathf.Clamp(0.7f * Mathf.Log(Mathf.Max(seen, 1e-4f) / 0.16f, 2f), 0f, Tune.AirlessIris);
            if (wanted <= iris) waited = 0f;
            else if (waited < 0.25f) { waited += dt; wanted = iris; }
            return iris = Mathf.MoveTowards(iris, wanted, (wanted > iris ? 2.5f : 0.8f) * dt);
        }
        float iris, seen, waited;
        bool asked;
        RenderTexture small;

        static void Swap(ref RenderTexture a, ref RenderTexture b) { RenderTexture c = a; a = b; b = c; }
        // (whole floats: a flash is some millions of candela a square metre, past what a half holds)
        static RenderTexture Temp(int w, int h, FilterMode filter)
        {
            var t = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            t.filterMode = filter; t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        // (where the blast's middle lies on the picture, from the camera to it given: airless.comp, uPhase. In doubles: it may lie far off the
        // picture's edge, or behind the camera, where the lines through it still meet)
        static Vector4 Phase(Vector3 camR, Vector3 camU, Vector3 camF, Vector3 to, float tan, int w, int h)
        {
            double z = Vector3.Dot(to, camF), least = 1e-6 * Math.Max(to.magnitude, 1e-3);
            if (Math.Abs(z) < least) z = z < 0.0 ? -least : least;
            double x = 0.5 * w + Vector3.Dot(to, camR) / (z * tan) * 0.5 * h, y = 0.5 * h + Vector3.Dot(to, camU) / (z * tan) * 0.5 * h;
            double a = 0.6180340 * x, b = 0.6180340 * y, c = 0.7548777 * x, d = 0.7548777 * y;
            return new Vector4((float)(a - Math.Floor(a)), (float)(b - Math.Floor(b)), (float)(c - Math.Floor(c)), (float)(d - Math.Floor(d)));
        }

        /// <summary>One blast's march, into its two pictures (airless.comp). Tells the way from the camera to where its fingers' lines meet, and
        /// how far from there it reaches, m.</summary>
        Vector3 DrawOne(One o, Camera cam, RenderTexture pic, RenderTexture aux, int w, int h, Vector3 camR, Vector3 camU, Vector3 camF, float tan, Texture dtex, Vector4 dpar, float white, out float ball)
        {
            Quaternion back = Quaternion.Inverse(o.Turn);
            Vector3d sunAt = Planetarium.fetch.Sun.position, middle = o.At - (Vector3d)(o.Turn * o.Up) * o.Fell;
            Vector3 toSun = (Vector3)(sunAt - o.At).normalized, sun = (back * toSun).normalized;
            Vector3 eye = back * (Vector3)(eyeNow - middle);
            // ---- its light's picture, when it has none, or the ways of what it throws or the sun's have changed since
            if (o.Light == null || !o.Light.IsCreated()) { Free(ref o.Light); o.Light = Made(576, 384, RenderTextureFormat.ARGBHalf, "SmokeLab/airless light"); o.Lit = false; }
            if (o.Lit && (Vector3.Dot(sun, o.LitBy) < 0.9994f || Mathf.Abs(o.Si - o.LitSi) > 0.05f * o.LitSi || Mathf.Abs(o.Sd - o.LitSd) > 0.1f * o.LitSd || Mathf.Abs(o.S0 - o.LitS0) > 0.1f * o.LitS0)) o.Lit = false;
            if (!o.Lit)
            {
                Speeds(kLight, o).I3("uN", 576, 384, 0).V("uSun", sun).RunFlat(o.Light);
                o.Lit = true; o.LitBy = sun; o.LitSi = o.Si; o.LitSd = o.Sd; o.LitS0 = o.S0;
            }
            // ---- the light there: the sun's as the game has its colour, through what thin air there is, none in the world's own shadow
            Vector3d outward = o.At - o.Body.position;
            double r = Math.Max(outward.magnitude, 1.0), R = o.Body.Radius;
            float sinEl = (float)Vector3d.Dot(outward / r, (Vector3d)toSun);
            Vector3 sunE, zen, hor, far;
            Window.SunAndSky(Mathf.Max(sinEl, 0.05f), o.AirPa, Overhead.At(o.Body, o.At, sunAt), out sunE, out zen, out hor, out far);
            Light lamp = Sun.Instance != null ? Sun.Instance.sunLight : null;
            Color sc = lamp != null ? lamp.color : Color.white;
            float top = Mathf.Max(sc.r, Mathf.Max(sc.g, Mathf.Max(sc.b, 0.01f))), clear = Mathf.Max(sunE.x / 124800f, 0f);
            sunE = o.AirPa > 100f ? sunE : new Vector3(sc.r / top, sc.g / top, sc.b / top) * (SunLux * clear);
            float night = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.10f, 0.10f, sinEl));
            // (and at night as much as the game lights its own scene by then, or the cloud would be a hole in the stars)
            Vector3 zenN = Vector3.zero, horN = Vector3.zero, none;
            if (night > 0f) Window.SunAndSky(-0.3f, o.AirPa, Overhead.Shade.Open, out none, out zenN, out horN, out far);
            Vector4 horizon = new Vector4(0f, 0f, 0f, 1f);
            Vector3 ground;
            if (o.OnGround || !o.Far)
            {
                // (each bit of it sees the sun over the ground's edge or does not, by how high it is: airless.comp, risen)
                Vector3 up = back * (Vector3)(outward / r), level = Vector3.ProjectOnPlane(sun, up);
                level = level.sqrMagnitude > 1e-8f ? level.normalized : Vector3.zero;
                horizon = new Vector4(level.x, level.y, level.z, sinEl);
                ground = Vector3.Scale(o.Albedo, sunE) * (Mathf.Max(sinEl, 0f) / Mathf.PI);
            }
            else
            {
                // (in the world's shadow, or out of it: half the sun's disc is a quarter of a degree)
                double limb = Math.Asin(Math.Min(R / r, 1.0)) * Mathf.Rad2Deg, off = Math.Acos(Mathf.Clamp(-sinEl, -1f, 1f)) * Mathf.Rad2Deg;
                sunE *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.27f, 0.27f, (float)(off - limb)));
                // (and the world below throws back what it is lit by, from so much of the sky as it fills)
                // (a world with air is brighter from above than the ground under the craft: the air and the clouds on the whole)
                Vector3 below = o.Body.atmosphere ? Vector3.Max(o.Albedo, new Vector3(0.27f, 0.30f, 0.34f)) : o.Albedo;
                ground = below * (SunLux * Mathf.Max(sinEl, 0f) / Mathf.PI) * (float)(1.0 - Math.Sqrt(Math.Max(1.0 - R * R / (r * r), 0.0)));
            }
            ground += Vector3.Lerp(0.5f * (zen + hor), 0.5f * (zenN + horN), night);
            // (and never darker than a white thing stands in what light the game gives its scene there: a world without air has a little of
            // it at night too, and the cloud was a black hole in the ground)
            // (Of a white thing in full sun, a seventh at the most: a mod's light over a bright deck of cloud is as strong as the sun itself, by
            // its own film's scale, and the cloud was burnt out to one white by it.) The dust so stands as dark as the ground it came off:
            // that ground's colour as the game multiplies it with that light, as shown and not as light, or it was a black hole in it.
            Color lent = Lent();
            Vector3 groundD = Vector3.Scale(o.DustA, ground);
            for (int i = 0; i < 3; i++)
            {
                float most = 0.15f * SunLux / Mathf.PI, shown = Mathf.LinearToGammaSpace(Filmed(o.Albedo[i] / AlbedoBack));
                ground[i] = Mathf.Max(ground[i], Mathf.Min(2.6f * Window.Unfilmed(Mathf.GammaToLinearSpace(Mathf.Clamp01(0.8f * lent[i]))) * white / 0.6f, most));
                groundD[i] = Mathf.Max(groundD[i], Mathf.Min(3f * Window.Unfilmed(Mathf.GammaToLinearSpace(Mathf.Clamp01(1.3f * shown * lent[i]))) * white / 0.6f, most * o.DustA[i]));
            }
            // ---- its shadow on the scene: as dark as the game's own shadows are there
            float shadow = VolumetricExplosions.Settings.Shadows ? Mathf.Clamp01(Tune.AirlessShadow * ShadowDepth(lamp, sinEl)) : 0f;
            float t = (float)o.Age, frost = 0.12f + 0.88f * (1f - Mathf.Exp(-t / 0.25f)), fade = (float.IsInfinity(o.Stop) ? 1f : Fade(o)) * Left(o);
            // (what flies out fastest keeps half of the wreck's own motion along the ground, the dust more, and what barely leaves keeps none: the lines meet where it struck, and the cloud leans the way it went.
            // Until 0.15.3 half and a quarter of it for all of the ice and the dust, and the place their lines meet slid along with them)
            Vector3 along = o.OnGround ? Vector3.ProjectOnPlane(o.Going, o.Normal) : Vector3.zero, goI = Vector3.ClampMagnitude(0.5f * along, 0.45f * o.Si), goD = Vector3.ClampMagnitude(0.7f * along, 0.45f * o.Sd);
            // ((0.15.4) where something burns the gas is too hot to freeze at first: the fire is seen, and the white comes as it goes out. A tenth of the fog hides a fire as well as all of it: so next to none at first)
            if (o.Burnt > 0.02f) { float cold = 1f - Mathf.Exp(-t * t / Mathf.Pow(0.2f + o.Burns, 2f)); frost = 0.004f + 0.996f * cold * cold * cold; }
            float ice = Frozen(o) * frost * fade, dust = o.Qd * fade, fireR = o.Fire * 7f;
            Vector3 core = Vector3.zero, fireAt = o.Up * o.Fell + (o.OnGround ? Mathf.Max(0.5f * o.Fire, o.High) * o.Normal : Vector3.zero);
            Vector3 to = (Vector3)(middle - eyeNow) + o.Turn * core;
            ball = Mathf.Max(ice > 0f ? (o.Si + 1.25f * goI.magnitude) * o.Way : 0f, dust > 0f ? (o.Sd + 1.25f * goD.magnitude) * o.Way : 0f, o.Fire > 0f ? fireR + (fireAt - core).magnitude : 0f);
            o.Reach = Mathf.Max(Mathf.Max(ball, ice > 0f ? (1.15f * VeilFar * o.V + 1.25f * goI.magnitude) * o.Way : 0f), dust > 0f ? (FrontFar * o.PFront.x + 1.25f * goD.magnitude) * o.Way : 0f);
            // (from within it: what flies past close by is let through, or one sees nothing for it. From outside nothing of the kind. And the vapour, which
            // hides for two seconds whatever lies in it from one who stands in it, is there less than a third of what it is)
            float within = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1.2f, ball / Mathf.Max(to.magnitude, 1f)));
            // (the vapour's share left against the coarser frost's, and so of all the ice's shadow: the light's picture has them as they were at birth)
            float vapour = o.V > 0f ? Vapour(o) * (1f - 0.75f * within * Mathf.Clamp01(Tune.AirlessClear / 0.9f)) : 1f, rest = HeartFogged + FingersFogged, iceLeft = o.V > 0f ? (FogMuch * vapour + rest) / (FogMuch + rest) : 1f;
            // (another one's fire within this cloud: a craft goes part by part, and each new flash lights from within what the ones before left)
            Vector4 flash = Vector4.zero, flashC = Vector4.zero;
            float best = 0f;
            foreach (One p in all)
            {
                if (p == o || p.Fire <= 0f || p.Candela <= 0f || p.Body != o.Body) continue;
                Vector3 there = back * (Vector3)(p.At - middle) + back * (p.Turn * (p.OnGround ? Mathf.Max(0.5f * p.Fire, p.High) * p.Normal : Vector3.zero));
                float cd = p.Candela * Mathf.InverseLerp(1.2f, 0.5f, (there - core).magnitude / Mathf.Max(ball, 0.1f));
                if (cd <= best) continue;
                best = cd;
                flash = new Vector4(there.x, there.y, there.z, cd);
                Vector3 c = FireColour(p);
                flashC = new Vector4(c.x, c.y, c.z, p.Fire);
            }
            Kernel k = Speeds(kDraw, o);
            k.Flat("uDepth", dtex).I3("uDepthSize", dtex.width, dtex.height, 0).V("uDepthPar", dpar).I3("uRes", w, h, 0).F("uTanHalf", tan)
             .Flat("uLight", o.Light)
             .V("uCamR", back * camR).V("uCamU", back * camU).V("uCamF", back * camF).V("uEye", eye)
             .V("uGoI", goI).V("uGoD", goD).V("uCore", core)
             .F("uClear", Tune.AirlessClear * to.magnitude * within)
             .V("uFireAt", fireAt).V("uSun", sun).V("uSunE", sunE).V("uGnd", ground).V("uGndD", groundD)
             .F("uWay", o.Way).V("uMuch", new Vector4(ice, dust, 0f, 0f)).V("uDustA", o.DustA)
             .V("uFire", new Vector4(o.Fire, o.FireLum, (o.Kind == 1 ? 3300f : 2900f) * Heat(o), 1.6f)).V("uFire2", new Vector4(0.8f, o.Kind == 3 ? 1f : o.Kind == 4 ? 0.7f : o.Kind == 2 ? 0.4f : 0f, 7f, 0f))
             .V("uFireC", FireColour(o)).F("uFireI", o.Candela).V("uFlash", flash).V("uFlashC", flashC).V("uHorizon", horizon).F("uBodyR", (float)R).I("uSteps", Steps).F("uShadow", shadow)
             .V("uIceMore", new Vector4(0.95f, vapour, iceLeft, 0f)).V("uNear", new Vector4(0.10f, 1f, 0f, 0f)).V("uPhase", Phase(camR, camU, camF, to, tan, w, h));
            k.RunFlat(pic, aux);
#if DEV
            litSaid = o.Age.ToString("F2") + " s old; sun " + sunE.ToString("F0") + " lx, " + (Mathf.Asin(sinEl) * Mathf.Rad2Deg).ToString("F0") + " degrees up; sky over it " + zen.ToString("F0") + ", at its edge " + hor.ToString("F0")
                      + "; from all round " + ground.ToString("F0") + " cd/m2, by the dust " + groundD.ToString("F0") + " (the game's own " + lent.ToString("F3") + ", set as " + RenderSettings.ambientMode + "); white at " + white.ToString("F0") + "; air " + o.AirPa.ToString("F1") + " Pa; the ground's albedo " + o.Albedo.ToString("F3");
#endif
            return to;
        }

#if DEV
        static string litSaid = "nothing drawn yet";
        /// <summary>(Development.) The light the last blast drawn stood in.</summary>
        public static string Lit(string text) { return litSaid; }
        static int benchTimes;
        static string benched = "";
        static Texture2D one1;
        /// <summary>(Development.) What the march costs the card on the next picture: "N" asks, "" tells what the last one came to.</summary>
        public static string Bench(string text)
        {
            int n;
            if (int.TryParse(text, out n) && n > 0) { benchTimes = n; benched = ""; return "asked"; }
            return benched;
        }
        static void Waited(RenderTexture t)
        {
            // (one dot read back: the card has done all it was given by then)
            if (one1 == null) one1 = new Texture2D(1, 1, TextureFormat.RGBAFloat, false);
            RenderTexture had = RenderTexture.active;
            RenderTexture.active = t; one1.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false); RenderTexture.active = had;
        }
        static double Timed(Kernel k, RenderTexture first, RenderTexture second, int n)
        {
            Waited(first);
            double a = 0, b = 0;
            for (int turn = 0; turn < 3; turn++)
                for (int half = 0; half < 2; half++)
                {
                    var w = System.Diagnostics.Stopwatch.StartNew();
                    for (int i = 0; i < n * (1 + half); i++) k.RunFlat(first, second);
                    Waited(first);
                    if (half == 0) a += w.Elapsed.TotalMilliseconds; else b += w.Elapsed.TotalMilliseconds;
                }
            return (b - a) / (3.0 * n);
        }
        void Timed(One o, RenderTexture pic, RenderTexture aux, RenderTexture shown, RenderTexture told)
        {
            int n = benchTimes; benchTimes = 0;
            benched = o.Age.ToString("F2") + " s old, " + pic.width + " x " + pic.height + ": " + Timed(kDraw, pic, aux, n).ToString("F3") + " ms, its comb " + Timed(kComb, shown, told, n).ToString("F3");
        }
#endif

        /// <summary>A kernel with the blast's picture of speeds on it (airfn.glsl's). (uIce2: seven lumps along a finger, how far apart
        /// they stand, how far a finger strays from the straight line, and its head. It strays by half a degree: at two it curled
        /// like a tentacle, and nothing curls where nothing pushes.)</summary>
        Kernel Speeds(Kernel k, One o)
        {
            return k.V("uIce", o.PIce).V("uIce2", new Vector4(7f, 0.9f, 0.008f, 0.5f)).F("uBlur", Tune.AirlessBlur).V("uDust", o.PDust).V("uDust2", o.PDust2).V("uNorm", o.PNorm).V("uFront", o.PFront).V("uFog", o.PFog).V("uFog2", o.PFog2).Flat("uDomes", o.V > 0f ? ClimbTrail.Lumps() : Texture2D.blackTexture).V("uUp", o.Normal)
                    .V("uTurnA", o.TurnA).V("uTurnB", o.TurnB).V("uSideA", o.SideA).V("uSideB", o.SideB).Flat("uJets", jets);
        }

        /// <summary>The light the game gives its scene from all round just now, as it shows a white thing in it: its own flat colour, or, where
        /// a mod gives it a probe (Natural Light does), the mean of that. (A probe's numbers are amounts of light, whichever way the game
        /// keeps its colours; the flat colour is as shown.)</summary>
        static Color Lent()
        {
            switch (RenderSettings.ambientMode)
            {
                case UnityEngine.Rendering.AmbientMode.Custom:
                case UnityEngine.Rendering.AmbientMode.Skybox:
                    var probe = RenderSettings.ambientProbe;
                    return new Color(Mathf.LinearToGammaSpace(Mathf.Max(probe[0, 0], 0f)), Mathf.LinearToGammaSpace(Mathf.Max(probe[1, 0], 0f)), Mathf.LinearToGammaSpace(Mathf.Max(probe[2, 0], 0f)), 1f);
                case UnityEngine.Rendering.AmbientMode.Trilight:
                    return 0.25f * RenderSettings.ambientSkyColor + 0.5f * RenderSettings.ambientEquatorColor + 0.25f * RenderSettings.ambientGroundColor;
                default: return RenderSettings.ambientLight;
            }
        }

        /// <summary>
        /// How much of the scene's own light is the sun's there: what a shadow may take. The game adds its lights in display values (the
        /// ambient light and the sun's, times the ground's colour), and the smoke is laid on in scene light, so the two are taken back
        /// through the film's curve: ground that shows a third of white in the sun and a tenth of that in the shade is a fortieth as bright there.
        /// </summary>
        static float ShadowDepth(Light lamp, float sinEl)
        {
            Color a = Lent();
            float amb = 0.2126f * a.r + 0.7152f * a.g + 0.0722f * a.b, sun = 0f;
            if (lamp != null && lamp.enabled) { Color c = lamp.color; sun = lamp.intensity * (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) * Mathf.Max(sinEl, 0f); }
            if (amb + sun < 1e-4f) return 0f;
            const float shown = 0.35f;
            float lit = Window.Unfilmed(Mathf.GammaToLinearSpace(shown)), dark = Window.Unfilmed(Mathf.GammaToLinearSpace(shown * amb / (amb + sun)));
            return 1f - Mathf.Clamp01(dark / Mathf.Max(lit, 1e-5f));
        }

        /// <summary>What there is, for the log.</summary>
        public string Told()
        {
            return all.Count + " now (" + Born_ + " went off, " + Joined + " more joined them" + (Failed ? "; STOPPED after an error" : "") + "; the last picture " + Wide + " x " + Tall + " in " + Steps
                   + " steps, processor ms " + RunMs.ToString("F2") + (Last.Length > 0 ? "; the last: " + Last : "") + ")";
        }

        public void Clear()
        {
            for (int i = all.Count - 1; i >= 0; i--) Drop(i);
            foreach (Light l in lamps) if (l != null) l.enabled = false;
        }

        public void Release()
        {
            Clear();
            Free(ref jets); Free(ref small);
            lamps.Clear();
            if (lampRoot != null) { UnityEngine.Object.Destroy(lampRoot); lampRoot = null; }
            if (SmokeFlight.Kernels != null && mine.Count > 0) SmokeFlight.Kernels.Give(mine);
            kJets = kSoft = kLight = kDraw = kComb = composite = glare = glareUp = hisDim = null;
        }
    }
}
