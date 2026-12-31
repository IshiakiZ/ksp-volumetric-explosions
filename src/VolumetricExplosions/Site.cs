using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace VolumetricExplosions
{
    /// <summary>
    /// One patch of air with explosions in it. Fire, smoke, dust and spray are all the same thing here:
    /// small particles carried by a model of the air around them (the blast's push, a rising bubble of hot
    /// gas that rolls over itself, wind, eddies, and the wash of ships and their engines), and shaded
    /// as a volume: the particles are counted into a grid, light is followed through the grid from the
    /// sun and from the sky, and each particle takes the light that reaches the place where it is.
    ///
    /// The game's own particle system only draws them. Nothing here is a picture of an explosion.
    /// </summary>
    public sealed partial class Site
    {
        public struct P
        {
            public float x, y, z;            // position in the site's frame: x east, y up, z north, metres
            public float vx, vy, vz;         // velocity; follows the air
            public float kx, ky, kz;         // extra velocity from a blast, which the air takes away
            public float r, grow, born;      // radius, how fast it spreads by itself, and the radius it started with
            public float swell;              // how much wider it gets for each metre a blast carries it (thin air only: see Wide)
            public float mass;               // of smoke in it: how much it hides is mass / r squared
            public float heat, cool;         // 1 white hot to 0 out, and how fast it cools, per second
            public float age, life, fadeIn;
            public float rise;               // climbs (negative: settles) at this speed
            public float drag, kloss;        // how firmly the air carries it, and how fast it takes the blast's push away, per second
            public float turb;               // how hard it is being stirred, metres a second
            public float turn, pace, octave; // how far round it is in its billows' round of turns (0 to 1); how fast the air where it is would have it go round, rounds a second; and which of the rounds it is on (see Afresh)
            public float rate;               // how fast it is in fact going round just now, rounds a second
            public float ux, uy, uz;         // the air's own motion where it is, as last looked up
            public float ax, ay, az;         // where this bit of smoke "was": the place whose billows it carries (see Afresh). Three reckonings for the big billows, which take turns (a, b, e),
            public float bx, by, bz;
            public float ex, ey, ez;
            public float cx, cy, cz;         // and three for the small ones, which take turns twice as fast (c, d, f)
            public float dx, dy, dz;
            public float fx, fy, fz;
            public float lit, sky, glow;     // sunlight reaching it, open sky above it, firelight on it
            public float roll, spin;
            public float ar, ag, ab;         // the colour of the smoke or dust itself
            public float flame;              // how brightly it burns (0 for dust and vapour)
            public byte tint, tile, flags, kind;     // (kind: in what was padding before the seed, so the record is the size it was, and the library's: see Loose)
            public uint seed;
        }

        /// <summary>
        /// (Since 2026-11-16; in a bit's "kind".) A bit that is drawn by itself, as a sprite, and is not put on the patch's grid: the
        /// thin trails of a blast's burning pieces, and the puffs where they come down. The grid has as many cells whatever it holds,
        /// and it was fitted round everything: a fuel blast's pieces, flying and landing a hundred metres and more from it, had its
        /// grid 320 m long and 256 m wide, each cell 5 m by 4 m, and nothing on it could be drawn finer than 9 m across: the
        /// fireball and its smoke were soft as cotton wool from 220 m, and each trail, half a metre thick as laid, a fuzzy
        /// caterpillar four metres thick (the films of that day, day-base). Left off the grid, the grid fits the fire and its
        /// smoke, some 90 m, and a thin trail is drawn as thin as it is. See Trail, Strike, the mover's end and StartLighting.
        /// </summary>
        const byte Loose = 1;
        float looseTill = -1f;                  // (the site's clock when the last of its loose bits will be gone)
        /// <summary>
        /// (Since 2026-11-23; in a bit's "kind".) A bit of a launch's cloud (see PadCloud): as the cloud climbs into cooler air its
        /// water condenses, where the air is damp as fast as the air the cloud takes in thins it; it lasts minutes, where the
        /// trench's smoke lasted three; and it stays warm, climbing for a minute or so, where until then each puff's climbing was
        /// gone within seconds: what the cloud leaves on the ground goes up after it.
        /// </summary>
        const byte Cloud = 2;
        /// <summary>
        /// (Since 2026-11-23; in a bit's "kind".) A bit of a launch's cloud that runs out from the trench's ends along the ground as a
        /// jet does along a wall (see the mover, and Site.CloudSheet): all that a Cloud bit is, and its push taken away as a jet's
        /// is, "kloss" then that law's own number. Both are of a launch's cloud: "kind" at Cloud or more.
        /// </summary>
        const byte Sheet = 3;

        const byte Ballistic = 1, DiesOnGround = 2, Exhausted = 4;      // (Exhausted: it came out of an engine: see the ships' wash in the mover)
        const byte Raised = 16;              // (an engine's young smoke that has taken up the ground's dust or spray where its jet struck: see the mover)
        const byte JetGas = 64;                 // (an engine's burning gas: its push is taken from it as a jet's is, by the air it draws in, see the mover and Flame; "kloss" is then that law's own number)
        /// <summary>
        /// Of an engine's burning gas, how many bits are kept as it slows: the gas spends longer in each metre the slower it
        /// goes, and kept whole there would be five times the bits to a metre at a flame's tip as at its nozzle. So some are
        /// spent early, by chance, as many as leave so many to a metre as the speed to this power was less; and each that is
        /// kept burns for those that were not (see the mover). Nought: none spent. One: as many to a metre everywhere.
        /// </summary>
        const float JetKept = 0.5f;
        const double StillAir = 0.9;         // how much of the time the air is still, as it comes (see Wind)
        const float Downhill = 4f;           // metres a second: how fast heavy smoke lying on the ground would run down a slope that was all but sheer (see the mover)

        struct Thermal { public float x, y, z, a, w, top, turn; public bool led, stem, pad; public float ah, av, eh, ev, lx, lz; }      // (led, stem, and what follows them: a nuclear explosion's, see SiteNuke.cs; pad: a launch's cloud's, see PadCloud)
        struct Lamp { public float x, y, z, vx, vy, vz, r, peak, power, age, life, climb, flash, seed; public byte tint; public bool steady, quiet; public int owner; public float flashFor, reach, pulse, lx, ly, lz; }      // (vx, vy, vz: the fire it is the light of was thrown on at this speed, which the air takes away; lx, ly, lz, since 2026-11-20: a lamp that is a line, a rocket's flame over its pad, its light coming from all along from x, y, z to so much further on, on the smoke alone, see lampFrom in volume.glsl; nought, a point)
        struct Fire { public float x, y, z, r, left, total, rate, due, soot, shade, scale, puff, tall, lick, smoky, ember; public byte tint; public int lamp; public bool patch; }      // (smoky: the share of its bits that turn to smoke; patch: one of the patches of spilt fuel burning round about the pool, see AddFire; ember: the next ember due, see Ember)
        struct Frag { public float x, y, z, vx, vy, vz, age, life, due, size, downAt; public byte tint; public bool white, down, lit; }
        struct Ball { public float x, y, z, vx, vy, vz, r, speed; }
        struct Jet { public float x, y, z, dx, dy, dz, r, speed, length; }
        // (cloud: the blast's size, the cube root of its charge in kilograms of TNT, in metres, where its front leaves a cloud behind it in damp air, else 0;
        // dew: how far the air at its middle is above its dew point, kelvin; lapse: how much less that is a metre higher; fire: its fireball's radius;
        // gone: how far the front has spread when the last of its cloud is gone. See Shock.)
        struct Wave { public float x, y, z, start, radius, reach, age, power, cloud, dew, lapse, fire, gone; public bool ground; public float dust, dustSize, dustFrom, dustReach, dustCarry; public Color dustColour; public float charge, over, tnt; }      // (charge, over: a nuclear explosion's front, see NukeWave)
        static readonly int weatherSun = Shader.PropertyToID("_WeatherShadowSun"), weatherFade = Shader.PropertyToID("_WeatherShadowFade");

        // ---- where
        public readonly CelestialBody body;
        public readonly bool space;
        readonly Frame frame;
        readonly GameObject root;
        readonly Transform t;

        // ---- the particles
        // (the lists from patches that have ended, where there are any, and theirs again when this one ends: see Spares.TakeList)
        P[] p = Spares.TakeList<P>(4096);
        P[] seen = Spares.TakeList<P>(4096);              // the particles as they were when the grid now being worked out was begun
        ParticleSystem.Particle[] draw = Spares.TakeList<ParticleSystem.Particle>(4096);
        static readonly P[] noParticles = new P[0];
        static readonly ParticleSystem.Particle[] noneDrawn = new ParticleSystem.Particle[0];
        int count;
        readonly ParticleSystem cloud, glowBack, glowFront;

        // ---- the same smoke and fire as a volume, where the game can draw one (see Lighting and the shader in tools/shaderpack)
        GameObject box;
        MeshRenderer boxRenderer;
        Material boxMaterial, cloudMaterial;
#if DEV
        internal Material CloudMaterial => cloudMaterial;   // (for the development build's switch between the sprites' shaders: Assets.SpriteTest)
#endif
        Material shownMaterial;              // where the smoke is drawn at half size: what puts that on the screen (see Air.Halves)
        RenderTexture small;
        bool halved;
        Texture3D volume, amounts, around, flow, clear, turns;
        // (the grid before's amounts, its box, and when each grid came: a fire that stands goes over from the one to the other, see FireWas)
        Texture3D amountsWas;
        Texture3D volumeWas;                      // (the light and heat of the grid before, kept as its amounts are: see FireWas)
        Texture3D aroundWas;                      // (and what was round about: how much smoke, how light, how dusty)
        static readonly int aroundNote = Shader.PropertyToID("_Around"), aroundWasNote = Shader.PropertyToID("_AroundWas");
        float wasMix, wasFlow;                    // (how much of the grid before is shown just now, and how far its smoke is carried on: see FireWas, TuneShadow)
        static readonly int volumeNote = Shader.PropertyToID("_Volume"), volumeWasNote = Shader.PropertyToID("_VolumeWas");
        Vector3 wasSize, wasMiddle, boxSize;
        float showAt, showGap = 0.05f;
        bool wasOk;
        // (where the cells have just stepped, since 2026-11-23: when the first grid after the step came, by the unscaled clock, the grid
        // from before it kept as the grid before till stepFor seconds after that, below nought not so; when the cells last stepped;
        // and the cells of the grid shown: see ShowVolume)
        float stepFrom = -1f, stepFor = StepFade, steppedAt = -1f;
        Vector3 shownCells;
        float gridAtG = -1f, gridGapG = 0.05f;     // (when the last grid was shown, by the game's clock, and the time between grids by it: for the fade where the cells step)
        internal const float StepFade = 0.4f;
        static readonly int amountNote = Shader.PropertyToID("_Amount"), amountWasNote = Shader.PropertyToID("_AmountWas"),
            fireWasSizeNote = Shader.PropertyToID("_VolFireWasSize"), fireWasOffsetNote = Shader.PropertyToID("_VolFireWasOffset");
        readonly Texture3D[] rests = new Texture3D[5];          // eighteen numbers of sixteen bits, four to a texture
        byte flameKind;                      // which fire's colours the volume shows: those of the biggest fire lately
        float flameWeight;
        float plasmaWarmth = 1f;             // (a re-entry glow's, since 2026-11-20: how far its colours have gone from the pink-violet of the air's own light to gold, 0 to 1: see PlasmaPink)
        Vector3 dustHue = new Vector3(1f, 0.85f, 0.65f);
        Color groundDust;
        bool groundBare, groundWet;
        ParticleSystem sparks, shards, ringFlat, ringAir, embers;
        readonly ParticleSystem.Particle[] glows = new ParticleSystem.Particle[160];
        readonly ParticleSystem.Particle[] flashes = new ParticleSystem.Particle[160], flashesSeen = new ParticleSystem.Particle[160];
        int flashCount;

        readonly Thermal[] thermals = new Thermal[24];
        readonly Lamp[] lamps = new Lamp[12];
        readonly Fire[] fires = new Fire[8];
        readonly Frag[] frags = new Frag[96];
        readonly Ball[] balls = new Ball[40];
        readonly Jet[] jets = new Jet[16];
        readonly Wave[] waves = new Wave[4];
        int thermalCount, lampCount, fireCount, fragCount, ballCount, jetCount, waveCount;
        float sound = 340f;                  // the speed of sound here, metres a second
        readonly Light[] lights = new Light[2];
        // (which lamp each of the two lights follows, by its seed, which no other lamp of the patch has (-1: none); and how far each
        // is faded in, 0 to 1, and how strong it is when wholly in: see the end of SiteBlasts.Lamps)
        readonly float[] lightFollows = { -1f, -1f }, lightLevel = new float[2], lightFull = new float[2], lightReach = new float[2];
        static float lampSeed;
        static int lightsOn;
#if DEV
        readonly float[] lightWas = new float[4];      // (see the lights' line in the log, SiteBlasts.cs)
#endif

        // ---- the surroundings
        float air, grip, gravity;            // density against Kerbin at sea level; how firmly that air holds things; m/s²

        /// <summary>
        /// Where the air is thin a blast goes further before the air has stopped it (see the mover), and what it
        /// throws out ends up that much further apart. Each puff of it gets wider by as much on the way, and no
        /// heavier: the same smoke spread through more room. Otherwise a blast on Duna, or high up, is a scatter
        /// of separate balls and not a cloud.
        /// </summary>
        float Wide => vacuum ? 1f : 1f / Mathf.Clamp(grip, 0.55f, 1f);
        /// <summary>How thin the air is, as an engine's flame feels it: 0 at the ground, a quarter at a tenth of the air, 1 with none (by how many times thinner, counted in tens).</summary>
        float Thin => ThinOf(air);
        /// <summary>The same for air of this thickness (against Kerbin's at sea level).</summary>
        /// <summary>
        /// (For the sheet: Layers.) The sky's light here as this patch's smoke is lit by it (rgb), and the air's density against
        /// Kerbin's at sea level (w): what the air between the camera and far smoke scatters, and how much of it there is.
        /// </summary>
        internal Vector4 Haze => new Vector4(Mathf.Max(ambR, 0.16f * sunR), Mathf.Max(ambG, 0.17f * sunG), Mathf.Max(ambB, 0.2f * sunB), space ? 0f : air);
        static float ThinOf(float air) => air < 0.004f ? 1f : Mathf.Pow(Mathf.Clamp01(-Mathf.Log10(Mathf.Max(air, 1e-4f)) / 3.2f), 1.2f);
        bool vacuum, sunUp;
        float daylight = 1f;        // (Look) how much of a day it is here: 0 at night, 1 with the sun more than ten degrees up
        Vector3 sunL;                        // towards the sun, in the site's frame
        internal bool cloudy;                // a thermal feeds this patch (ExhaustKind.Thermal): it is cloud, and lit as cloud
        float cloudFar;                      // and how far from where it began to be fed it goes on taking thermals (see Feeds)
        public bool Cloudy => cloudy;
        float sunR, sunG, sunB, ambR, ambG, ambB, fireR = 1f, fireG = 0.4f, fireB = 0.1f;
        float sunClear;                                           // (how bright the sun would be without the weather's clouds: see TuneShadow)
        float sunHidden;                                          // (how much of the sun's light the weather's clouds keep, 0 to 1: it comes from the sky instead; see Look, and the fires' light)
        float hueAt = -1f;                   // (when the colour of the fires' light was last set, by this patch's clock: see the end of Lamps)
        float windX, windZ, wind10, calm;
        float gustScale = 1f;                // how gusty the wind is against what the air makes up itself (a weather mod's wind: see Sources.Wind)
        float windGoneX, windGoneZ;          // how far the air has been carried since this began: the eddies in it are carried with it
        bool hasGround;                      // (what the ground is like is in SiteGround.cs)
        float bx0, by0, bz0, bx1, by1, bz1;  // a box round all the particles

        // ---- this frame
        float time, stepDt, lastBlast, lastRing = -10f, nextLook, scale = 4f;
        float fluidAt = -1000f;          // (since 2026-11-24) when a blast went off here whose fire and smoke the simulated air makes: see Burst
        // (how long after the last blast the grid still takes in what strays far from the rest of the cloud: an explosive's thrown
        // earth stands that far for seconds, see Thrown and Fit)
        float openFor = 0.6f;
        // (One fire of many blasts, since 2026-11-16, see Burst: how much fuel has gone up in the fire now being laid, how wide the fireball
        // of all of it is, where its middle is, when its last blast was, how many bits have been laid for it, and its lamp's seed.)
        float massFire, massR, massAt = -100f, massLaid, massLampSeed = -1f;
        Vector3 massC;
        float fireballFor = 4f;                  // (for how long after its last blast the fireball counts as burning: four seconds, or longer for a fire of many blasts)
        float fireballR, fireballAt = -100f;     // the biggest blast of the last few seconds: its radius and when (for the size of its flames' pattern, see TuneFire)
        float blazeWide, blazeSeen = -100f;      // the widest fire burning on the ship this patch goes along with, and when last (see Blaze)
#if DEV
        bool steamLitWas;                         // (development: whether the patch's steam was lit by its flame last frame, see TuneFire)
#endif
        int tick, chunks;
        Vector3 camL;
        float pixelAngle;
        readonly Action<int> chunkBody;
        static Light sunLamp;
        static readonly float[] sine = Sines();

        public int Count => count;
        /// <summary>
        /// Whether this ship's patch takes up one of the places for ships' flames (Air.MostFlames): while its ship is there and it
        /// has something in it or was fed a burning flame within half a second (a feed with its engine all but off draws nothing,
        /// and does not keep it). (Until 2026-11-04 every ship's patch took one until it was put away, and an empty one is kept for five seconds after its last feed, see Finished: in a crash the four places were held
        /// by the debris' spent re-entry glow, the fire of a pool of the wreck's fuel was refused its flame all that while, its
        /// smoke going up from bare ground, and when the four were put away together the pool's flame came on all at once and the
        /// fire's look changed in a frame. Settings.TestFlamePlaces 1: as until then.) And in its first second, whatever it holds:
        /// a patch just made has nothing in it yet and may not have been fed, and without this every flame asking in the same
        /// frame, and in the frames before the first puffs were laid, was given a patch of its own (24 at once in a crash).
        /// </summary>
        public bool HoldsFlamePlace => riding && (Settings.TestFlamePlaces == 1f || time < 1f || frame.Riding && (count > 0 || fireCount > 0 || lampCount > 0 || time - burnedAt < 0.5f));
        public bool Finished => !(riding && frame.Riding && time - fedAt < 5f) && !(mergedFrom != null && !mergeTaken) && count == 0 && fireCount == 0 && fragCount == 0 && lampCount == 0 && waveCount == 0 && time - lastBlast > 4f && pieces.Count == 0 && toBreak.Count == 0 && waiting.Count == 0
                                && (sparks == null || sparks.particleCount == 0) && (shards == null || shards.particleCount == 0) && (embers == null || embers.particleCount == 0) && !NukeKeeps;

        /// <summary>A patch of air where something has happened. (rides: a patch that goes along with a ship, for the flames of its engines: see Frame, and Under.)</summary>
        // ---- what a patch takes, made ahead (see Spares)
        static System.Threading.Tasks.Task toppingUp;

        /// <summary>
        /// (The air, once a frame while there are patches.) Keep two patches' worth of grids ready, made on a worker thread a
        /// patch's worth at a time, and a patch's worth of volume textures, made here, one a frame, and sent to the card at once.
        /// (coming: how many patches are giving their smoke to another, see Air.Merge, whose grids will be put by within a couple
        /// of seconds; counted as there already. A merge takes two patches' worth at once, the one made of two and the new patch
        /// it made room for, and until 2026-10-25 two more were made ahead straight after: the grids of the two then came back
        /// over the most kept and were let go, some 15 MB for the collector at every merge, every three seconds of a climb.)
        /// </summary>
        internal static void TopUp(int coming)
        {
            if (toppingUp == null || toppingUp.IsCompleted)
            {
                if (Spares.Count<float>(G3) + 4 * coming < 4 * 2)
                {
#if DEV
                    Addon.Log("a patch's worth of grids made ahead (frame " + Time.frameCount + ", " + coming + " to come back; " + Spares.Report().Split(';')[0] + ")");
#endif
                    toppingUp = System.Threading.Tasks.Task.Run(() => PutBy());
                }
            }
            if (Assets.Volume == null) return;
            if (Spares.Count(G, TextureFormat.RGBA32) < 2) Spares.PutByNew(G, TextureFormat.RGBA32, FilterMode.Bilinear);
            else if (Spares.Count(A, TextureFormat.RGBA32) < 3) Spares.PutByNew(A, TextureFormat.RGBA32, FilterMode.Bilinear);
            else if (Spares.Count(A, Assets.Sixteen) < 5) Spares.PutByNew(A, Assets.Sixteen, FilterMode.Bilinear);
            else if (Spares.Count(A, TextureFormat.R8) < 1) Spares.PutByNew(A, TextureFormat.R8, FilterMode.Point);
        }

        /// <summary>
        /// (The warm-up.) Volume textures for so many patches in all put by, each sent to the card once and its name asked for at once,
        /// out of sight: so that the patches of a climb send their grids without the game's thread waiting (see Sending).
        /// </summary>
        internal static void PutByTextures(int patches)
        {
            if (Assets.Volume == null) return;
            // (at most so many made, whatever the counts say)
            for (int k = 0; k < 12 * patches; k++)
            {
                if (Spares.Count(G, TextureFormat.RGBA32) < 2 * patches) Spares.PutByNew(G, TextureFormat.RGBA32, FilterMode.Bilinear);
                else if (Spares.Count(A, TextureFormat.RGBA32) < 3 * patches) Spares.PutByNew(A, TextureFormat.RGBA32, FilterMode.Bilinear);
                else if (Spares.Count(A, Assets.Sixteen) < 5 * patches) Spares.PutByNew(A, Assets.Sixteen, FilterMode.Bilinear);
                else if (Spares.Count(A, TextureFormat.R8) < patches) Spares.PutByNew(A, TextureFormat.R8, FilterMode.Point);
                else break;
            }
            Sending.Name(1000);
        }

        /// <summary>A patch's worth of grids, put by: those of its fields and its constructor (see them), the same sizes.</summary>
        static void PutBy()
        {
            try
            {
                for (int k = 0; k < 4; k++) Spares.Give(new float[G3], true);
                for (int k = 0; k < 2; k++) Spares.Give(new Color32[G3], true);
                for (int k = 0; k < 3; k++) Spares.Give(new Color32[A3], true);
                for (int k = 0; k < 2; k++) Spares.Give(new byte[A3], true);
                for (int k = 0; k < 2 + 2 * Carried; k++) Spares.Give(new float[A3], true);
                for (int k = 0; k < 5; k++) Spares.Give(new ushort[A3 * 4], true);
            }
            catch (Exception) { }
        }

        /// <summary>A new patch (in the development build, timed from here: see MadeTimes).</summary>
        public static Site Make(Plan plan, Transform rides = null)
        {
#if DEV
            Mark(0);
#endif
            return new Site(plan, rides);
        }

        public Site(Plan plan, Transform rides = null)
        {
            body = plan.body;
            riding = rides != null;
            Spares.Patches++; if (riding) Spares.Riding++;
#if DEV
            Mark(1);
#endif
            space = plan.space && !riding;
            if (riding) frame = new Frame(body, plan.world, rides);
            else
            {
                // Fixed to the ground under the blast where there is ground near; otherwise to the spot itself.
                Vector3d anchor = !space && plan.surfaceBelow && plan.height < 80f ? plan.surfacePoint : plan.world;
                frame = new Frame(body, anchor, space, plan.velocity + body.getRFrmVel(plan.world));
            }
            root = new GameObject("VolumetricExplosions site") { layer = Recipe.Layer };
            t = root.transform;
            frame.Apply(t);
#if DEV
            Mark(2);
#endif
            cloudMaterial = new Material(Assets.Cloud);
            cloud = Recipe.Drawn(t, "Cloud", cloudMaterial, 0f, Settings.MaxParticles, true);
            glowBack = Recipe.Drawn(t, "Glow", Assets.GlowBehind, 80f, glows.Length, false);
            glowFront = Recipe.Drawn(t, "Flash", Assets.Glow, -60f, glows.Length, false);
#if DEV
            Mark(3);
#endif
            if (Assets.Volume != null)
            {
                box = new GameObject("Volume") { layer = Recipe.Layer };
                box.transform.SetParent(t, false);
                box.AddComponent<MeshFilter>().sharedMesh = Assets.Cube;
                boxRenderer = box.AddComponent<MeshRenderer>();
                boxRenderer.motionVectorGenerationMode = Recipe.OwnMotion;      // (see the shadow's box, TuneShadow, and Recipe.OwnMotion)
                boxMaterial = new Material(Assets.Volume) { renderQueue = 3000 };
                // (each from a patch that has ended, where there is one: see Spares)
                volume = Spares.Volume(G, TextureFormat.RGBA32, FilterMode.Bilinear);
                amounts = Spares.Volume(G, TextureFormat.RGBA32, FilterMode.Bilinear);
                amountsWas = Spares.Volume(G, TextureFormat.RGBA32, FilterMode.Bilinear);
                volumeWas = Spares.Volume(G, TextureFormat.RGBA32, FilterMode.Bilinear);
                aroundWas = Spares.Volume(A, TextureFormat.RGBA32, FilterMode.Bilinear);
                around = Spares.Volume(A, TextureFormat.RGBA32, FilterMode.Bilinear);
                flow = Spares.Volume(A, TextureFormat.RGBA32, FilterMode.Bilinear);
                for (int n = 0; n < rests.Length; n++) rests[n] = Spares.Volume(A, Assets.Sixteen, FilterMode.Bilinear);
                boxMaterial.SetTexture("_Volume", volume);
                boxMaterial.SetTexture("_Amount", amounts);
                boxMaterial.SetTexture("_AmountWas", amountsWas);
                boxMaterial.SetTexture(volumeWasNote, volumeWas);
                boxMaterial.SetTexture(aroundWasNote, aroundWas);
                wasOk = false; stepFrom = -1f; steppedAt = -1f; shownCells = Vector3.zero; gridAtG = -1f;
                boxMaterial.SetTexture("_Around", around);
                boxMaterial.SetTexture("_Detail", Assets.Detail);
                boxMaterial.SetTexture("_Flow", flow);
                for (int n = 0; n < rests.Length; n++) boxMaterial.SetTexture("_Rest" + (char)('A' + n), rests[n]);
                for (int n = 0; n < restsWas.Length && n < rests.Length; n++)
                {
                    restsWas[n] = Spares.Volume(A, Assets.Sixteen, FilterMode.Bilinear);
                    boxMaterial.SetTexture("_Rest" + (char)('A' + n) + "Was", restsWas[n]);
                }
                restsWasOk = false; slowWentBefore = false;
                // (one byte a cell, read cell by cell: see Clearance)
                clear = Spares.Volume(A, TextureFormat.R8, FilterMode.Point);
                boxMaterial.SetTexture("_Clear", clear);
                turns = Spares.Volume(A, TextureFormat.RGBA32, FilterMode.Bilinear);
                boxMaterial.SetTexture("_Turns", turns);
                boxRenderer.sharedMaterial = boxMaterial;
                if (Assets.Enlarge != null) shownMaterial = new Material(Assets.Enlarge) { renderQueue = 3000 };
                // (A ship's patch is drawn after those that stay where they are. Its box and its trail's overlap, and two
                // volumes cannot be drawn into one another: drawn in whichever order their boxes happened to be sorted, the
                // flame now showed through the trail's smoke and now did not.)
                if (riding) { boxMaterial.renderQueue = 3001; if (shownMaterial != null) shownMaterial.renderQueue = 3001; }
                boxRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                boxRenderer.receiveShadows = false;
                boxRenderer.enabled = false;
            }
#if DEV
            Mark(4);
#endif
            chunkBody = RunChunk;
            lightBody = Lighting;
            depositBody = Deposit;
            composeBody = Compose;
            clearLayer = ClearLayer;
            gatherBody = Gather;
            aroundBody = () => { long t = System.Diagnostics.Stopwatch.GetTimestamp(); Around(); Air.Stage[4] = System.Diagnostics.Stopwatch.GetTimestamp() - t; };
            aroundLayer = AroundLayer;
            aroundSmooth = AroundSmooth;
            carryBody = () => { long t = System.Diagnostics.Stopwatch.GetTimestamp(); Carry(); Air.Stage[5] = System.Diagnostics.Stopwatch.GetTimestamp() - t; };
            carrySmooth = CarrySmooth;
            for (int c = 0; c < Carried; c++) { carryNext[c] = Spares.Take<float>(A3); carryNow[c] = Spares.Take<float>(A3); }
            for (int n = 0; n < cellsRest.Length; n++) cellsRest[n] = Spares.Take<ushort>(A3 * 4);
            sunBody = () => { long t = System.Diagnostics.Stopwatch.GetTimestamp(); Follow(gridSun, sunNext, 0.45f, layers[0], layers[1], shadeFar); Air.Stage[2] = System.Diagnostics.Stopwatch.GetTimestamp() - t; };        // (less than the smoke really blocks: light also finds its way round inside a cloud)
            skyBody = () => { long t = System.Diagnostics.Stopwatch.GetTimestamp(); Follow(gridUp, skyNext, 0.55f, layers[2], layers[3], shadeFar); Air.Stage[3] = System.Diagnostics.Stopwatch.GetTimestamp() - t; };
            jobBody = Moving;
#if DEV
            Mark(5);
#endif
            if (Native.Ready) NativeBegin();
            if (nativeWork == IntPtr.Zero) NeedRoom();
#if DEV
            Mark(6);
#endif
            Look();
            Wind(plan);
            if (plan.surfaceBelow && !space && !riding) Ground(plan.surfacePoint, plan.surfaceNormal);
            // (what the ground here is, for what an engine's jet raises from it: see Vents)
            groundDust = plan.dust; groundBare = plan.surfaceBelow && !plan.paved && !plan.water; groundWet = plan.water;
            float strongest = Mathf.Max(plan.dust.r, Mathf.Max(plan.dust.g, plan.dust.b));
            if (strongest > 0.01f) dustHue = new Vector3(plan.dust.r, plan.dust.g, plan.dust.b) / strongest;
            bx0 = by0 = bz0 = -1f; bx1 = by1 = bz1 = 1f;
#if DEV
            Mark(7);
            {
                double ms(int a, int b) => (marks[b] - marks[a]) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                // (the fields' time only where Mark(0) was set just before this patch was asked for)
                string fields = marks[0] != 0 && ms(0, 1) < 1000.0 ? ms(0, 1).ToString("F1") : "?";
                marks[0] = 0;
                MadeTimes.Add("at " + Time.realtimeSinceStartup.ToString("F1") + " s, " + (riding ? "riding: " : "plain: ") + "fields " + fields + ", frame " + ms(1, 2).ToString("F1") + ", sprites " + ms(2, 3).ToString("F1") + ", volume " + ms(3, 4).ToString("F1")
                              + ", grids " + ms(4, 5).ToString("F1") + ", library " + ms(5, 6).ToString("F1") + ", the rest " + ms(6, 7).ToString("F1") + " ms; " + Spares.Report().Split(';')[0]);
                if (MadeTimes.Count > 60) MadeTimes.RemoveAt(0);
            }
#endif
        }

#if DEV
        /// <summary>(Development build: a part of a patch's step, logged where it took more than 2 ms; the time it ended.)</summary>
        long Slow(string what, long from)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            double ms = (now - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (ms > 2.0) Addon.Log("a patch's " + what + " took " + ms.ToString("F1") + " ms (frame " + Time.frameCount + ", " + Role() + ", " + count + " puffs)");
            return now;
        }
        internal string Role() => riding ? "a ship's patch" : mergedFrom != null ? "taking two others' smoke" : mergeInto != null ? "giving its smoke" : vented ? "a trail's" : "other";

        static readonly long[] marks = new long[8];
        /// <summary>(Development build: where the time goes in making a patch, for the last forty made where Mark(0) was set just before.)</summary>
        public static readonly List<string> MadeTimes = new List<string>();
        public static void Mark(int k) => marks[k] = System.Diagnostics.Stopwatch.GetTimestamp();
        public static string Made() { string t = string.Join("\n", MadeTimes.ToArray()) + "\nnow " + Time.realtimeSinceStartup.ToString("F1") + " s"; MadeTimes.Clear(); return t; }
#endif

        bool givenBack;

        public void Dispose()
        {
#if DEV
            long put0 = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            // (a patch taking two others' smoke, gone before they gave way to it: they stay as they were)
            if (mergedFrom != null) foreach (Site s in mergedFrom) if (s.mergeInto == this) s.MergeOver();
            if (handedTo == this) { handedTo = null; handedCount = 0; }      // (and the room for the smoke they hand over is free for another)
            if (job != null) { try { job.Wait(); } catch (Exception) { } job = null; }
            if (raysOut) { raysOut = false; rayJob.Complete(); rays.Dispose(); hits.Dispose(); }
            EndSurvey();
            for (int n = 0; n < lights.Length; n++)
                if (lights[n] != null && lights[n].enabled) { lights[n].enabled = false; lightsOn = Mathf.Max(0, lightsOn - 1); }
            if (lighting != null) { try { lighting.Wait(); } catch (Exception) { } lighting = null; }
#if DEV
            long put1 = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            NativeEnd();
            RemovePieces();
            // (its grids and textures kept for the patches to come: nothing is working on them now, see above; once only)
            if (!givenBack)
            {
                givenBack = true;
                Spares.Give(volume); Spares.Give(amounts); Spares.Give(around); Spares.Give(flow); Spares.Give(clear); Spares.Give(turns);
                Spares.Give(amountsWas); Spares.Give(volumeWas); volumeWas = null; Spares.Give(aroundWas); aroundWas = null;
                for (int n = 0; n < rests.Length; n++) { Spares.Give(rests[n]); rests[n] = null; }
                for (int n = 0; n < restsWas.Length; n++) { Spares.Give(restsWas[n]); restsWas[n] = null; }
                volume = amounts = amountsWas = around = flow = clear = turns = null;
                Spares.Give(sunThrough); Spares.Give(skyThrough); Spares.Give(sunNext); Spares.Give(skyNext);
                Spares.Give(cellsA); Spares.Give(cellsB); Spares.Give(cellsC); Spares.Give(cellsD); Spares.Give(cellsE); Spares.Give(cellsClear); Spares.Give(carryKnown);
                Spares.Give(strainNext); Spares.Give(strainNow);
                Spares.GiveAll(carryNext); Spares.GiveAll(carryNow); Spares.GiveAll(cellsRest);
                if (field != null)
                {
                    Spares.GiveAll(field);
                    if (wide != null) foreach (float[][] level in wide) Spares.GiveAll(level);
                    if (spare != null) foreach (float[][] two in spare) Spares.GiveAll(two);
                    Spares.GiveAll(layers); Spares.Give(anything); Spares.Give(roundSmoke); Spares.Give(roundPale); Spares.Give(roundDust);
                    Spares.GiveAll(carryTemp); Spares.Give(clearWork);
                }
                foreach (float[][][] part in apart) if (part != null) foreach (float[][] level in part) Spares.GiveAll(level);
                Spares.GiveAll(stands); Spares.GiveAll(rows);
                sunThrough = skyThrough = sunNext = skyNext = strainNext = strainNow = null;
                Spares.GiveList(p); Spares.GiveList(seen); Spares.GiveList(draw);
                p = seen = noParticles; draw = noneDrawn;
            }
            if (boxMaterial != null) UnityEngine.Object.Destroy(boxMaterial);
            if (motionMaterial != null) UnityEngine.Object.Destroy(motionMaterial);
            if (shownMaterial != null) UnityEngine.Object.Destroy(shownMaterial);
            if (shadeMaterial != null) UnityEngine.Object.Destroy(shadeMaterial);
            if (small != null) { small.Release(); UnityEngine.Object.Destroy(small); }
            if (cloudMaterial != null) UnityEngine.Object.Destroy(cloudMaterial);
            if (root != null) UnityEngine.Object.Destroy(root);
            count = 0;
#if DEV
            double toMs = 1000.0 / System.Diagnostics.Stopwatch.Frequency, all = (System.Diagnostics.Stopwatch.GetTimestamp() - put0) * toMs;
            if (all > 2.0) Addon.Log("a patch put away in " + all.ToString("F1") + " ms (frame " + Time.frameCount + ", " + (riding ? "a ship's" : vented ? "a trail's" : "other")
                                     + "; waiting for its work " + ((put1 - put0) * toMs).ToString("F1") + " ms)");
#endif
        }

        /// <summary>Hand the grid that has just been finished to the shader, with the box it fills.</summary>
        void ShowVolume()
        {
#if DEV
            long q0 = System.Diagnostics.Stopwatch.GetTimestamp();
            // (Settings.TestTrace 1: each grid of the nearest patch with fire as it is shown, for setting against a film frame by
            // frame: where its box begins, its cells, and over the cells with flame the flame, its heat and the smoke between it
            // and the sun, as the card gets them)
            if ((Settings.TestTrace == 1f && NearestFlame) || (Settings.TestJetPhase == 1f && riding))
            {
                long burn = 0; double hot = 0.0, shade = 0.0; int cells = 0, top = 0;
                for (int n = 0; n < G3; n++)
                {
                    int b = cellsB[n].b << 8 | cellsB[n].a;
                    if (b == 0) continue;
                    burn += b; hot += b * (double)cellsA[n].a; shade += b * (double)(cellsA[n].r << 8 | cellsA[n].g); cells++;
                    if (b > top) top = b;
                }
                Debug.Log("[VolumetricExplosions] trace: frame " + Time.frameCount + " at " + Time.realtimeSinceStartup.ToString("F4") + ", grid of " + lightTime.ToString("F3") + ": box from "
                          + nx0.ToString("F2") + " " + ny0.ToString("F2") + " " + nz0.ToString("F2") + ", cells " + (1f / nix).ToString("F2") + " " + (1f / niy).ToString("F2") + " " + (1f / niz).ToString("F2")
                          + ", " + lightCount + " puffs, flame " + burn + " in " + cells + " cells, most " + top + ", heat " + (burn > 0 ? hot / burn : 0.0).ToString("F1")
                          + ", shaded " + (burn > 0 ? shade / burn : 0.0).ToString("F0"));
            }
#endif
            // (the grid before's amounts kept for its fire, the new grid sent to the other texture: see FireWas)
            Quaternion turnNow = turned ? Quaternion.LookRotation(turnZ, turnY) : Quaternion.identity;
            // (A patch's cells come in set sizes a quarter apart, see Rung, and where its cloud outgrows them they step to the next
            // all at once. Gone over from the grid before over the time between grids, as below, that was a change in one frame: in
            // Engine Flames' ignite film the trail over the pad turned from a streaked column into a broad soft mass between two
            // frames as its patch's cells along the climb stepped from 2.52 to 3.18 m (2026-11-23, TODO.md item 8: not the laying
            // of the puffs, the coarser grid itself). So since then, where the cells have just stepped, the grid from before the
            // step is kept as the grid before for StepFade seconds, the grids that come meanwhile each going in place of the one
            // shown, and the picture goes over from it to them over that time. Only where the smoke goes over from grid to grid at
            // all (its box standing and not turned anew) and there is no fire in the patch, whose flame would be as late (an
            // engine's flames' lamps light the smoke as they are each frame, not from the grids: a trail's patch has them); not in
            // a ship's own patch, whose cells step every few tenths of a second as it begins; else at once, as until then, and so
            // with TestStepFade 1. The fade lasts half as long as it has been since the cells last stepped, or since the patch began,
            // StepFade at the most, and is not made where that is no longer than going over from grid to grid takes anyway: a young
            // cloud growing fast steps its cells every few frames, and a fade still going when the next step came ended at once, the
            // grid from before the first step gone in a frame (the first film of it, effade, at 1.30 s: 7.7 % of the picture).)
            Vector3 cellsNow = new Vector3(1f / gix, 1f / giy, 1f / giz);
            bool stepped = shownCells.x > 0f && (Stepped(cellsNow.x, shownCells.x) || Stepped(cellsNow.y, shownCells.y) || Stepped(cellsNow.z, shownCells.z));
            Vector3 cellsWere = shownCells;
            shownCells = cellsNow;
            // (The fade is timed by the game's clock, as the smoke itself goes, since later the same day: by the clock on the wall,
            // as at first, a film whose frames came slower (129 ms each against 60, the shaders being compiled beside it) went
            // over in three of its frames instead of six or seven, and the motion tool counted three jumps (rec23, ef_ignite).
            // In play the two clocks go alike. So is the time between grids it is set against.)
            float stepNow = Time.time;
            if (gridAtG >= 0f) gridGapG = Mathf.Lerp(gridGapG, Mathf.Clamp(stepNow - gridAtG, 0.016f, 0.5f), 0.5f);
            gridAtG = stepNow;
            if (stepped)
            {
                stepFor = Mathf.Min(StepFade, 0.5f * (steppedAt >= 0f ? stepNow - steppedAt : time));
                steppedAt = stepNow;
            }
            bool fadeCan = Settings.TestStepFade != 1f && Settings.TestSmokeBlend != 1f && !riding && fireCount == 0 && flameCarried >= 0.999f && shownDrift.sqrMagnitude < 1e-6f
                           && stepFor > 1.5f * Mathf.Max(gridGapG, 0.016f);
            bool holding = stepFrom >= 0f && !stepped && fadeCan && wasOk && boxRenderer.enabled && box.transform.localRotation == turnNow;
            if (holding)
            {
                // (the grid before kept as it is; only the time between grids reckoned, for after)
                float nowU = Time.unscaledTime;
                showGap = Mathf.Lerp(showGap, Mathf.Clamp(nowU - showAt, 0.016f, 0.5f), 0.5f);
                showAt = nowU;
            }
            else if (Settings.TestFireBlend != 1f && amountsWas != null)
            {
                Texture3D keep = amounts; amounts = amountsWas; amountsWas = keep;
                boxMaterial.SetTexture(amountNote, amounts);
                boxMaterial.SetTexture(amountWasNote, amountsWas);
                // (and its light and heat the same, since 2026-11-16)
                if (volumeWas != null)
                {
                    keep = volume; volume = volumeWas; volumeWas = keep;
                    boxMaterial.SetTexture(volumeNote, volume);
                    boxMaterial.SetTexture(volumeWasNote, volumeWas);
                }
                if (aroundWas != null)
                {
                    keep = around; around = aroundWas; aroundWas = keep;
                    boxMaterial.SetTexture(aroundNote, around);
                    boxMaterial.SetTexture(aroundWasNote, aroundWas);
                }
                wasOk = boxRenderer.enabled && boxSize.x > 0f && box.transform.localRotation == turnNow;
                wasSize = boxSize; wasMiddle = boxMiddle;
                // (when the grid now going out of use was made, by the patch's own clock, and whether its box stood still: for its smoke, see FireWas)
                wasShownTime = beforeTime; wasStill = beforeDrift.sqrMagnitude < 1e-6f;
                wasGone = new Vector3((float)beforeGoneTurned.x, (float)beforeGoneTurned.y, (float)beforeGoneTurned.z);
                float nowU = Time.unscaledTime, gap = Mathf.Clamp(nowU - showAt, 0.016f, 0.5f);
                showGap = wasOk ? Mathf.Lerp(showGap, gap, 0.5f) : gap;
                showAt = nowU;
                stepFrom = stepped && wasOk && wasStill && fadeCan ? stepNow : -1f;
            }
            else { wasOk = false; stepFrom = -1f; }
#if DEV
            if (stepped)
                Debug.Log("[VolumetricExplosions] (dev) a " + (riding ? "ship's" : vented ? "trail's or pad's" : "blast's") + " patch's cells stepped at " + time.ToString("F2") + " s, frame " + Time.frameCount
                          + ", from " + cellsWere.ToString("F2") + " to " + cellsNow.ToString("F2") + (stepFrom >= 0f ? ": the grid before kept " + stepFor.ToString("F2") + " s" : ": shown at once (fade " + stepFor.ToString("F2") + " s, fire " + fireCount + ", lamps " + lampCount
                          + ", drift " + shownDrift.magnitude.ToString("F2") + ", was ok " + wasOk + ", still " + wasStill + ")"));
#endif
            // (sent from the render thread by the library where it can, see Sending; else, and the first time for each texture,
            // through Unity, which also makes the texture known to the library for the next)
            if (SendByLibrary())
            {
                slowTime = shownTime; slowSkipped = false;
#if DEV
                Tally(3, FastBytes + SlowBytes);
#endif
            }
            else
            {
                // (Since 2026-11-04, for a battle: each straight from the array the grid was made in, as the card has it, with no
                // working over pixel by pixel on the way (SetPixels32 took each Color32 as a colour to be put into the texture's
                // kind; these are of that kind already); and the slow fields, where the smoke "was" and whose turn it is, a grid in
                // two where that cannot be seen: see SlowFieldsGo.)
                bool slow = SlowFieldsGo();
                // (the billows' places of the grid before kept, where they are sent anew; gone over from only where the grid before sent its own too)
                if (slow && restsWas[0] != null && Settings.TestFireBlend != 1f && !holding)
                {
                    for (int n = 0; n < rests.Length && n < restsWas.Length; n++)
                    {
                        Texture3D keepRest = rests[n]; rests[n] = restsWas[n]; restsWas[n] = keepRest;
                        boxMaterial.SetTexture("_Rest" + (char)('A' + n), rests[n]);
                        boxMaterial.SetTexture("_Rest" + (char)('A' + n) + "Was", restsWas[n]);
                    }
                }
                if (!holding) restsWasOk = wasOk && slow && slowWentBefore && restsWas[0] != null && Settings.TestFireBlend != 1f;
                slowWentBefore = slow;
                volume.SetPixelData(cellsA, 0);
                amounts.SetPixelData(cellsB, 0);
                around.SetPixelData(cellsC, 0);
                flow.SetPixelData(cellsD, 0);
                clear.SetPixelData(cellsClear, 0);
                if (slow)
                {
                    for (int n = 0; n < rests.Length; n++) rests[n].SetPixelData(cellsRest[n], 0);
                    turns.SetPixelData(cellsE, 0);
                }
                volume.Apply(false);
                amounts.Apply(false);
                around.Apply(false);
                flow.Apply(false);
                clear.Apply(false);
                if (slow)
                {
                    for (int n = 0; n < rests.Length; n++) rests[n].Apply(false);
                    turns.Apply(false);
                }
                if (Sending.Ready)
                {
                    Sending.Sent(volume); Sending.Sent(amounts); Sending.Sent(around); Sending.Sent(flow); Sending.Sent(clear); Sending.Sent(turns);
                    for (int n = 0; n < rests.Length; n++) Sending.Sent(rests[n]);
                }
#if DEV
                ShowTimes[2] += 1;
                Tally(3, FastBytes + (slow ? SlowBytes : 0));
#endif
            }
#if DEV
            ShowTimes[0] += (System.Diagnostics.Stopwatch.GetTimestamp() - q0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; ShowTimes[3] += 1;
#endif
            var size = new Vector3(nx1 - nx0, ny1 - ny0, nz1 - nz0);
            var middle = new Vector3((nx0 + nx1) * 0.5f, (ny0 + ny1) * 0.5f, (nz0 + nz1) * 0.5f);
            boxMiddle = middle;
            boxSize = size;
            slid = Vector3.zero;
            box.transform.localRotation = turnNow;
            box.transform.localPosition = FromGrid(middle);
            box.transform.localScale = size;
            boxMaterial.SetVector("_VolSize", size);
            boxMaterial.SetVector("_VolOffset", middle);
            boxRenderer.enabled = true;
#if DEV
            // (development, Settings.TestTrace 2: each grid of a pad's patch, and of a ship's own, as it is shown, its box and its
            // strongest fire's lamp in it, for the small jumps late in some night launch films, 4.2 to 4.6 s)
            if (Settings.TestTrace == 2f && (trenches.Count > 0 || riding))
                Debug.Log("[VolumetricExplosions] (dev) a " + (riding ? "ship's" : "pad's") + " grid: frame " + Time.frameCount + ", box at " + middle.ToString("F2") + " of " + size.ToString("F2")
                          + ", lamp " + SlotLamp(0).ToString("F2") + ", turned " + turned + ", was ok " + wasOk + SlotsSaid() + ", " + lampCount + " lamps");
#endif
        }

        /// <summary>The grid just made, sent by the library (see Sending), if every one of this patch's textures has been on the card before.</summary>
        bool SendByLibrary()
        {
            if (nativeWork == IntPtr.Zero || !Sending.Ready) return false;
            if (!Sending.Known(volume) || !Sending.Known(amounts) || !Sending.Known(around) || !Sending.Known(flow) || !Sending.Known(clear) || !Sending.Known(turns)) return false;
            for (int n = 0; n < rests.Length; n++) if (!Sending.Known(rests[n])) return false;
            int sixteen = Assets.SixteenAsHalves ? 3 : 2;
            bool ok = Sending.Put(volume, 0, heldAt[cellsA], G3 * 4) && Sending.Put(amounts, 0, heldAt[cellsB], G3 * 4)
                   && Sending.Put(around, 0, heldAt[cellsC], A3 * 4) && Sending.Put(flow, 0, heldAt[cellsD], A3 * 4)
                   && Sending.Put(clear, 1, heldAt[cellsClear], A3) && Sending.Put(turns, 0, heldAt[cellsE], A3 * 4);
            for (int n = 0; ok && n < rests.Length; n++) ok = Sending.Put(rests[n], sixteen, restAt[n], A3 * 8);
            return ok;
        }

        /// <summary>How hard the smoke's cut edge is drawn (0: coming on gently over the width of a lump, as until 2026-11-16; 1: at once), and how much
        /// of its full thickness the smoke has just inside it (see the walk in volume.glsl).</summary>
        internal const float SkyByBillows = 1f;
        // (The smoke's surface, see the shader: how far it is drawn with one; the least smoke there is any of; how deep the billows cut into
        // it; over how much it comes on; how thick it is inside at the least; how much smoke round about it takes. Tried on a launch's cloud
        // held still, `surf1`: a least of 0.25 and 0.4 took a third and a half of the cloud away with the fringe; a cut of 0.7 left the grid's
        // own soft lumps, 1.3 lobes; coming on over 0.08, the lobes' edges were soft again from 75 m.)
        internal const float Surface = 1f, SurfaceLeast = 0.15f, SurfaceDeep = 1.3f, SurfaceRamp = 0.03f, SurfaceThick = 2f, SurfaceAbout = 0.12f;
        // (The smoke's outline, since 2026-11-23, the owner: "what if we have hard edges for everything except for the very outer
        // edges of where the player can currently see?". Where little smoke lies behind a place along the ray, the outline against
        // the sky or the ground beyond, the surface comes on over RimSoft where it does over SurfaceRamp within the outline; the
        // smoke behind looked for RimNear and RimFar cells of the coarse grids on. See the shader. Settings.TestRim 1: as hard all
        // round, as until then; TryRim another width.)
        internal const float RimSoft = 0.2f, RimNear = 3f, RimFar = 8f;
        static readonly int rimNote = Shader.PropertyToID("_VolRim");
        // (The big billows' size, as so many to what there were, and the small billows' share of the shade: see the shader. Tried on a launch's
        // cloud held still, `lit2`: at 0.4 of them the cloud was a few smooth balls; with none of the small billows' shade, a cumulus, too smooth.)
        internal const float BigBillows = 0.6f, SmallShade = 0.4f;
        // (And an engine's smoke's, since 2026-11-22: beside NASA's film of the Demo-2 launch from the berm, whose pad cloud is heaps of
        // large round domes, a launch's cloud at 0.6 and 0.4 was crusted all over with small lumps that changed as it went; at 0.4 and
        // 0.15, the domes, and 0.78 of the picture kept over 8 frames where it had kept 0.71: see EngineRound. A patch's look goes
        // between the two by how much of its smoke came out of an engine: see engineShare.)
        internal const float EngineBigBillows = 0.4f, EngineSmallShade = 0.15f;
        float engineShare = -1f;                // how much of this patch's smoke came out of an engine, by its mass (below nought: not yet looked at)
        internal const float EdgeHard = 1f, EdgeFull = 0.15f;
        /// <summary>How far the daylight on a nuclear explosion's cap is put out where its gas still glows (see the smoke's light in volume.glsl).</summary>
        internal const float CapFirelit = 1f;
        /// <summary>The camera's shoulder on the smoke, since 2026-11-20: how far light too strong for the picture goes over to white
        /// (see the smoke's light in volume.glsl; 0 as until then: the light clipped to its strongest channels, and the fires' deep
        /// orange on the pad's steam by the flame came out lemon-yellow by day and by night, where NASA's photographs of the Falcon 9
        /// have it gold going over to cream). Filmed by night at 0, 0.45, 0.6 and 1.5 (`lift_night_sh*`): 0.45 runs from gold through
        /// cream to white nearest the flame, 1.5 is white all over (Settings.TryShoulder another).</summary>
        internal const float Shoulder = 0.45f;
        /// <summary>How much paler dark smoke is drawn where it is thin (0.05 until 2026-11-16).</summary>
        internal const float ThinPale = 0.02f;
        /// <summary>How many pixels a cell of the billows' pattern is read across at the least (the smallest lumps drawn are some four cells).</summary>
        internal const float Fineness = 1.0f;       // (1.6 until 2026-11-16)

        /// <summary>The settings of the volume that change every frame.</summary>
        void TuneVolume()
        {
            // (the slots kept up whether or not there is a grid to draw just now, so that a patch shown again has them where its fires are)
            SmokeLamps(Settings.TestFreeze >= 3f ? 0f : Time.deltaTime);
            if (box == null || !boxRenderer.enabled) return;
            FireWas();
            // (the shader without the testing switches' code whenever none is set: the walk 6-13 % cheaper, the same picture to the bit;
            // research/rendering/experiments/smoke-shader-variants.md. The values set on the material stay with it.)
            Shader want = Assets.VolumeRelease != null && Settings.TestView == 0f && Settings.TestRounds == 0f ? Assets.VolumeRelease : Assets.Volume;
            if (want != null && boxMaterial.shader != want) boxMaterial.shader = want;
            // The grid in use was made from the smoke as it was a moment ago; the shader carries it on by as far as
            // the smoke has moved since (see Carry), and where the whole cloud is flying along, the box goes with it
            // (see shownDrift). (For testing: 1 leaves the smoke where the grid has it.)
            // (Not in a patch that goes along with a ship: there the gas streams through at a hundred metres a second and more, and
            // the picture of it stands still, new gas where the old was. Carried on between grids as drifting smoke is, the
            // head of the smoke and the end of the flame slid back for a frame or two and sprang forward with each new grid:
            // the smoke seemed to be made in lumps.)
            float since = Settings.TestSmoke == 1f || (riding && Settings.TestSmoke != 2f) ? 0f : Mathf.Clamp(time - shownTime, 0f, 0.3f);
            // (as far as something goes that started at that speed and is losing it to the air at that rate)
            float slowed = shownSlows * since;
            slid = shownDrift * (slowed > 1e-3f ? (1f - Mathf.Exp(-slowed)) / shownSlows : since);
            box.transform.localPosition = FromGrid(boxMiddle + slid);
            // From inside the cloud, what lies outside it is seen through the smoke: draw those sprites first (from outside, after).
            Vector3 eye = ToGrid(camL) - slid;
            bool within = eye.x > gx0 && eye.y > gy0 && eye.z > gz0 && eye.x < gx0 + G / gix && eye.y < gy0 + G / giy && eye.z < gz0 + G / giz;
            cloudMaterial.renderQueue = within ? 2995 : 3001;
            // (drawn before the smoke, from within, the smoke in front is laid over the puffs by the sheet itself: not taken off them
            // as well, see sprite.glsl)
            if (Assets.FrontReady) cloudMaterial.SetVector(Assets.SpriteKindNote, Assets.CloudKind(within));
            float billows = Mathf.Clamp01(grip * 1.6f);                           // it takes air to make smoke billow: none in a vacuum, less where the air is thin
            // (Water thrown up by a blast at the sea's surface is not smoke: spray and mist, bright and finely grained, not rolled into
            // big rounded billows. Cut as smoke is, a splash read as one soft lump stamped over and over, grey in its own shade: the
            // owner, 2026-10-20, "a very repetitive volumetric texture". So cut less deep, and shaded less by its own lumps.)
            if (seaBorn) billows *= Mathf.Clamp01(Settings.SeaBillows);
            float repeat = detailRepeat;                                          // fixed for the site: detail that changed scale with the cloud would swim (but a nuclear explosion's cap and stem, whose billows grow as they do: see BeginNuke)
            Vector3 gone = new Vector3((float)shownGoneTurned.x, (float)shownGoneTurned.y, (float)shownGoneTurned.z);
            boxMaterial.SetVector("_VolDetail", new Vector4(gone.x, gone.y, gone.z, 1f / repeat));
            // (never by more than a cell or so: the shader passes over empty air in strides of about that, on the strength of there being no smoke within one)
            boxMaterial.SetVector("_VolFlow", new Vector4(2f * shownFastest * since, Assets.SixteenAsHalves ? 1f : 2f * RestFar, 0.9f * cellNow, Assets.SixteenAsHalves ? 0f : -RestFar));
            // The finest step along a ray is fixed for the site too, at half a cell of the detail: the places a ray is
            // sampled at must not shift as the cloud grows. Where there is no smoke the steps are as long as the
            // grid's cells, a whole number of fine steps.
            // (The steps as long as when the pattern had 96 cells to its repeat, whatever it has now: the 160 it has since 2026-11-16 are there
            // for a fourth, finer size of lump, read only from near enough to show, not for shorter steps.)
            float texel = repeat / Assets.DetailCells, finest = 0.5f * repeat / 96f;
            float stride = Mathf.Pow(2f, Mathf.Floor(Mathf.Log(Mathf.Max(cellNow / finest, 1f), 2f)));
            // Drawn at half size and enlarged, or straight onto the screen. At half size a pixel is two of the screen's
            // wide, so steps may be twice as long and the smallest lumps drawn twice as big.
            // (A ship's flames are drawn whole, not at half size: their fine tongues and streaks are what makes them fire,
            // and enlarged from half size they were a blur of colour. Their box is small; it costs little. Except where the
            // ships' boxes cover much of the screen: see Layers.ShipsHalf.)
            // (Since 0.5.0 every patch's smoke is put on the screen together, in depth order, by Air's Layers: the box itself is not
            // drawn then, only walked into a picture of its own. See Layers.)
            // (And since 2026-10-25 the flames of a patch with fire burning in the open in it are walked whole, by themselves, as a
            // ship's flame is: see FlameRect and Whole.)
            bool layered = Air.Layered;
            halved = Settings.Half && (riding ? layered && Layers.ShipsHalf : layered ? Layers.AtlasHalf : shownMaterial != null);
            Material shown = halved && !layered ? shownMaterial : boxMaterial;
            if (boxRenderer.sharedMaterial != shown) boxRenderer.sharedMaterial = shown;
            if (boxRenderer.forceRenderingOff != layered) boxRenderer.forceRenderingOff = layered;
            float pixel = halved ? 2f : 1f, fineness = Settings.TestFine > 0f ? Settings.TestFine : Fineness;
            boxMaterial.SetVector("_VolStep", new Vector4(finest, Settings.TestEdge >= 0f ? Settings.TestEdge : EdgeHard, Settings.TestEdge2 >= 0f ? Settings.TestEdge2 : EdgeFull, Settings.TryB >= 0f ? Settings.TryB : ThinPale));
            boxMaterial.SetVector("_VolGrid", new Vector4(stride, pixel * 1.6f / Mathf.Sqrt(Settings.Quality), pixel * fineness / texel, Settings.TestView));
            // (at half size there are a quarter as many rays to walk, and each may be walked further in fine steps)
            boxMaterial.SetVector("_VolParams", new Vector4(Thickest, Mathf.Clamp(56f * Settings.Quality + 16f, 24f, 128f) * (halved ? 1.5f : 1f), Mathf.Clamp(Settings.Detail * 1.15f * billows, 0f, 0.85f), ThickestFlame));
            // (An engine's jet is a smoother thing than a fire in the open, and with no air to tear it, quite smooth.)
            // (And a nuclear fireball, while it glows: a ball of fire without a gap in it, breaking up into billows as it cools.)
            float smooth = riding ? Mathf.Lerp(0.6f, 1f, Thin) : nuke != null && nukeRole == NukeCap ? Mathf.Lerp(0.75f, 0.2f, Mathf.Clamp01(nuke.Age / nuke.tlum)) : 0f;
            boxMaterial.SetVector("_VolPeak", new Vector4(halved ? 1f : 0f, smooth, Settings.TestLattice, fullLength));
            // (and the same walked whole, for the flames' own walk: see Whole)
            wholeGrid = new Vector4(stride, 1.6f / Mathf.Sqrt(Settings.Quality), fineness / texel, Settings.TestView);
            wholeParams = new Vector4(Thickest, Mathf.Clamp(56f * Settings.Quality + 16f, 24f, 128f), Mathf.Clamp(Settings.Detail * 1.15f * billows, 0f, 0.85f), ThickestFlame);
            wholePeak = new Vector4(0f, smooth, Settings.TestLattice, fullLength);
            // (and at half size, for a ship's patch walked for the ships' picture as it is drawn when no Step has set this: see WalkShips)
            halfGrid = new Vector4(stride, 2f * 1.6f / Mathf.Sqrt(Settings.Quality), 2f * fineness / texel, Settings.TestView);
            halfParams = new Vector4(Thickest, Mathf.Clamp(56f * Settings.Quality + 16f, 24f, 128f) * 1.5f, wholeParams.z, ThickestFlame);
            halfPeak = new Vector4(1f, smooth, Settings.TestLattice, fullLength);
            // (smoke too thin to see is passed over: up to this much of what is behind it hidden, in all, along a ray. See the shader.)
            // (and how long ago the grid in use was made: the billows have gone on taking their turns since. The grid whose turns and
            // places the smoke "was" are on the card, that is: a grid in two may leave those as the one before had them, see
            // SlowFieldsGo, and the shader turns them on from when they were so. Every grid that sends them, the grid in use.)
            boxMaterial.SetVector("_VolThin", new Vector4(Mathf.Clamp(Settings.Thin, 0f, 8f) / 255f, Settings.TestFreeze >= 2f ? 0f : Mathf.Clamp(time - slowTime, 0f, 0.3f), Settings.TestRounds, nuke != null && nukeRole == NukeCap ? (Settings.TryA >= 0f ? Settings.TryA : CapFirelit) : 0f));
            boxMaterial.SetVector("_VolSun", new Vector4(sunR, sunG, sunB, 1.5f));
            boxMaterial.SetVector("_VolSunDir", (Vector3)(frame.east * sunL.x + frame.up * sunL.y + frame.north * sunL.z));
            Vector3 sunTurned = ToGrid(sunL);
            boxMaterial.SetVector("_VolSunLocal", new Vector4(sunTurned.x, sunTurned.y, sunTurned.z, 2.2f * billows));
            // (the sky's light by the billows and from the side: see the shader; not a nuclear explosion's patches, set by their own films)
            Vector3 upTurned = ToGrid(Vector3.up);
            // (The smoke's surface, since 2026-11-16: see the shader. Not with TestMass 1, which is the day's start. A splash's spray
            // too, since 2026-11-17: beside the Navy's photographs of its shock trials the spray without one was a soft white ball;
            // with one it has a hard edge at least, though it is a cloud still and not jets of water: see Splash. A nuclear explosion's patches too, since later that day: beside the
            // photographs of the Nevada tests (Buster-Jangle Dog by daylight, Upshot-Knothole Badger) its cap without one was a soft
            // blob; with one, a dark crust in lobes with the fire showing through its gaps, on a knotted stem. TryG 0: none.)
            Func<float, float, float> tryOr = (v, d) => v >= 0f ? v : d;
            boxMaterial.SetVector("_VolSurface", new Vector4(Settings.TestMass == 1f ? 0f : tryOr(Settings.TryG, Surface), tryOr(Settings.TryH, SurfaceLeast), tryOr(Settings.TryI, SurfaceDeep), tryOr(Settings.TryJ, SurfaceRamp)));
            bool asBefore = Settings.TestMass == 1f;
            // (an engine's smoke's billows larger, and less of the small ones' shade: see EngineBigBillows. Looked at every eighth frame.)
            if (engineShare < 0f || (Time.frameCount & 7) == 0)
            {
                float all = 0f, engines = 0f;
                for (int i = 0; i < count; i++)
                    if (p[i].life >= 0f && p[i].mass > 0f) { all += p[i].mass; if ((p[i].flags & Exhausted) != 0) engines += p[i].mass; }
                if (all > 0f) engineShare = engineShare < 0f ? engines / all : engineShare + (engines / all - engineShare) * 0.3f;
            }
            float engined = engineShare < 0f ? 0f : engineShare;
            float big = BigBillows + (EngineBigBillows - BigBillows) * engined, smallShade = SmallShade + (EngineSmallShade - SmallShade) * engined;
            boxMaterial.SetVector("_VolSurfaceIn", new Vector4(tryOr(Settings.TryK, SurfaceThick), tryOr(Settings.TryN, SurfaceAbout), asBefore ? 1f : tryOr(Settings.TryT, big), asBefore ? 1f : tryOr(Settings.TryU, smallShade)));
            boxMaterial.SetVector("_VolUpLocal", new Vector4(upTurned.x, upTurned.y, upTurned.z, nuke != null || Settings.TestMass == 1f ? 0f : SkyByBillows));
            // (The outline, since 2026-11-23: see RimSoft and the shader. Looked for so many cells of the coarse grids on along the ray.)
            float coarseCell = Mathf.Max(boxSize.x, Mathf.Max(boxSize.y, boxSize.z)) / 32f;
            boxMaterial.SetVector(rimNote, new Vector4(Settings.TestRim == 1f || Settings.TestMass == 1f ? 0f : tryOr(Settings.TryRim, RimSoft), RimNear * coarseCell, RimFar * coarseCell, 0f));
            // Out of doors a good deal of light comes from the whole sky, more than the game's own fill light allows for.
            // (A patch of cloud, high in the air, is lit in its shade by the sky and not by the ground's light, which is what the
            // scene's fill light near the ground mostly is: a heap of thermals had an orange-brown underside by it.)
            // (A nuclear explosion's cap by night has the scene's fill light, as its stem below it has: with the sky's alone, which is
            // none when the sun is down, the cap stood a flat black shape over a pale stem until 2026-11-09. By day as it was.)
            if (cloudy || nukeRole == NukeCap)
            {
                float day = 0.2126f * sunR + 0.7152f * sunG + 0.0722f * sunB, night = nukeRole == NukeCap ? Mathf.Clamp01(1f - 4f * day) : 0f;
                boxMaterial.SetVector("_VolAmb", new Vector4(Mathf.Max(0.34f * day, night * ambR), Mathf.Max(0.42f * day, night * ambG), Mathf.Max(0.56f * day, night * ambB), 0f));
            }
            else boxMaterial.SetVector("_VolAmb", new Vector4(Mathf.Max(ambR, 0.16f * sunR), Mathf.Max(ambG, 0.17f * sunG), Mathf.Max(ambB, 0.2f * sunB), 0f));
            // (A launch's steam by night, since 2026-11-20: its flame's light at its strongest less than by day, see SteamNightLevel.)
            float glowLevel = SteamLit ? FireGain(Settings.TrySteamLevel >= 0f ? Settings.TrySteamLevel : SteamNightLevel) : 1f;
            boxMaterial.SetVector("_VolGlow", new Vector4(fireR * glowLevel, fireG * glowLevel, fireB * glowLevel, Settings.TryShoulder >= 0f ? Settings.TryShoulder : Shoulder));
            // The strongest fires, for the light they throw on the smoke: three slots, each kept to its fire (see SmokeLamps).
            // (The shader reckons places in the box as it stood when its grid was made; where the box has gone along since, the fires are that much further back in it.)
            boxMaterial.SetVector("_VolLampA", SlotLamp(0));
            boxMaterial.SetVector("_VolLampB", SlotLamp(1));
            boxMaterial.SetVector("_VolLampC", SlotLamp(2));
            boxMaterial.SetVector(lampLineNotes[0], SlotLine(0));
            boxMaterial.SetVector(lampLineNotes[1], SlotLine(1));
            boxMaterial.SetVector(lampLineNotes[2], SlotLine(2));
            // (and which of them are fires burning in one place, the light of a fire on the ground that is not sliding: the smoke at the foot
            // of such a fire's column is carried no more than its flame is, see standsAt in volume.glsl. Only a slot more than half faded
            // in counts: the shader takes it as standing or not, wholly, and a slot fading over to another fire is neither for long.)
            float standing = (slotStands[0] && slotLevel[0] > 0.5f ? 1f : 0f) + (slotStands[1] && slotLevel[1] > 0.5f ? 2f : 0f) + (slotStands[2] && slotLevel[2] > 0.5f ? 4f : 0f);
            // (And as much stronger by night as the fires' light on the ground is, since 2026-11-19: see FireGain. On the ground alone
            // until then, a launch by night lit the grass gold for a hundred metres round and its own steam grey-white, the steam by
            // the flame hardly brighter than what the floodlights lit after the rocket had gone; NASA's night photographs (STS-38,
            // STS-97, STS-116, Antares in 2014) have the steam by the flame as bright as by day, gold-white to peach, falling away to
            // dark. TryW: so many times as strong at night instead (1: as until then). A launch's steam by night, since 2026-11-20,
            // SteamNight times instead, reaching further: see there.)
            float lampGain = FireGain(Settings.TryW >= 0f ? Settings.TryW : SteamLit ? SteamNight : 2.5f);
            boxMaterial.SetVector("_VolLamps", new Vector4(0.25f * lampGain * slotPower[0] * slotLevel[0], 0.25f * lampGain * slotPower[1] * slotLevel[1], 0.25f * lampGain * slotPower[2] * slotLevel[2], standing));
            // (and, for a launch's steam, how much of its rocket's flame's light it stops on the way: see SteamStops)
            boxMaterial.SetVector("_VolTint", new Vector4(dustHue.x, dustHue.y, dustHue.z, SteamLit ? (Settings.TrySteamStops >= 0f ? Settings.TrySteamStops : SteamStops) : 0f));
            // (and, for a launch's steam by night, its flame's light sent on inside it and a camera's tone curve on it: see SteamScatter)
            float steamNight = SteamLit ? FireGain(2f) - 1f : 0f;
            boxMaterial.SetVector("_VolSteamTone", new Vector4(steamNight * (Settings.TrySteamScatter >= 0f ? Settings.TrySteamScatter : SteamScatter),
                Settings.TrySteamReach >= 0f ? Settings.TrySteamReach : SteamReach, steamNight * (Settings.TrySteamKnee >= 0f ? Settings.TrySteamKnee : SteamKnee),
                steamNight * (Settings.TrySteamWhite >= 0f ? Settings.TrySteamWhite : SteamWhite)));
#if DEV
            // (development, Settings.TestTrace 2: the light a pad's patch is given each frame, its three lamps where they are and how
            // strong, for the small dip in the steam's light 4.5 s into a night launch, 2026-11-20)
            if (Settings.TestTrace == 2f && trenches.Count > 0)
                Debug.Log("[VolumetricExplosions] (dev) a pad's light: frame " + Time.frameCount + ", lamps " + boxMaterial.GetVector("_VolLamps").ToString("F3")
                          + " at " + SlotLamp(0).ToString("F2") + " " + SlotLamp(1).ToString("F2") + " " + SlotLamp(2).ToString("F2")
                          + ", glow " + boxMaterial.GetVector("_VolGlow").ToString("F3") + ", sky " + boxMaterial.GetVector("_VolAmb").ToString("F3") + ", sun " + boxMaterial.GetVector("_VolSun").ToString("F3")
                          + ", billows " + billows.ToString("F3") + ", step " + boxMaterial.GetVector("_VolStep").ToString("F3") + ", params " + boxMaterial.GetVector("_VolParams").ToString("F3"));
#endif
            TuneCuts();
            TuneScene();
            TuneShadow();
            TuneJet();
            TuneFire();
            TuneWakes();
            for (int n = 1; n <= 4; n++)
            {
                // The colours of this kind of fire at a quarter, half, three quarters and full heat.
                float h = n * 1.25f;
                int key = Mathf.Min(4, (int)h), at = (flameKind * 6 + key) * 3;
                float mix = h - key;
                // (An engine's flame is far brighter than a fire in the open: several times as bright as white paper in the sun.)
                // (and where the air is thin the gas is thin, and what is seen of it is its light alone: brighter for what there is of it;
                // not a re-entry glow's, whose brightness its maker gives by how hot the air is made)
                float gain = !riding ? 1f : flameKind == PlasmaKind ? PlasmaShines[n - 1]
                           : JetShines[n - 1] * Plumes[Mathf.Min((int)flameKind, FireKinds - 1)].shines * Mathf.Lerp(1f, 3f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.6f, Thin)));
                float cr = Mathf.Lerp(Flames[at], Flames[at + 3], mix), cg = Mathf.Lerp(Flames[at + 1], Flames[at + 4], mix), cb = Mathf.Lerp(Flames[at + 2], Flames[at + 5], mix);
                // (a kerosene engine's own flame in the Falcon 9's colours, and an electric pump's engine's, the same flame: see
                // JetFuelHues. Not a fire of the same fuel in the open, which keeps its own.)
                if (riding && (flameKind == 0 || flameKind == 3))
                {
                    float hue = Settings.TryJetHue >= 0f ? Settings.TryJetHue : JetFuelHue;
                    int m = (n - 1) * 3;
                    cr = Mathf.Lerp(cr, JetFuelHues[m], hue); cg = Mathf.Lerp(cg, JetFuelHues[m + 1], hue); cb = Mathf.Lerp(cb, JetFuelHues[m + 2], hue);
                    // (and twice as bright in the thick air, see JetFuelGain; in the thin air as it was)
                    gain *= Mathf.Lerp(Settings.TryJetGain >= 0f ? Settings.TryJetGain : JetFuelGain, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.6f, Thin)));
                }
                // (a re-entry glow not yet strong: the pink-violet of the air's own light, going over to orange and gold as it
                // strengthens, see Plasma)
                if (flameKind == PlasmaKind && plasmaWarmth < 1f)
                {
                    int m = (n - 1) * 3;
                    cr = Mathf.Lerp(PlasmaPink[m], cr, plasmaWarmth); cg = Mathf.Lerp(PlasmaPink[m + 1], cg, plasmaWarmth); cb = Mathf.Lerp(PlasmaPink[m + 2], cb, plasmaWarmth);
                }
                boxMaterial.SetVector("_VolHot" + n, new Vector4(gain * cr, gain * cg, gain * cb, 0f));
            }
        }

        /// <summary>
        /// A fire that burns where it is (not carried on with its gas: see TuneFire) is shown going over from the grid before's flame
        /// to this one's over the time between grids, as it would burn on, instead of in a step with each new grid (the owner,
        /// 2026-11-04: "That brighter flame has a frame rate of 15 or something, and the smoke has a normal frame rate": a far
        /// patch in a crash with several has its grids fifteen to twenty times a second, see GridRank). Its flame is so a grid
        /// late, a twentieth of a second. (TestFireBlend 1: from each grid as it comes, as until then.)
        /// </summary>
        void FireWas()
        {
            float on;
            // (where the cells have just stepped, over stepFor seconds from the first grid after the step, the grid from before it
            // kept till then: see ShowVolume; then this grid alone until the next comes)
            bool stepHeld = stepFrom >= 0f;
            if (stepHeld)
            {
                on = Mathf.Clamp01((Time.time - stepFrom) / Mathf.Max(stepFor, 0.016f));
                if (on >= 1f) { stepFrom = -1f; wasOk = false; }
            }
            else on = wasOk && Settings.TestFireBlend != 1f ? Mathf.Clamp01((Time.unscaledTime - showAt) / Mathf.Max(showGap, 0.016f)) : 1f;
            boxMaterial.SetVector(fireWasSizeNote, new Vector4(Mathf.Max(wasSize.x, 1e-3f), Mathf.Max(wasSize.y, 1e-3f), Mathf.Max(wasSize.z, 1e-3f), on));
            // (Since 2026-11-16 the smoke too, and flame that is carried on with its gas: each goes over from the grid before's to this
            // one's over the time between grids, the grid before's carried on to now as this one's is (w: twice how far its fastest
            // smoke has gone since it was made; less than nought: not so). The shader carries a grid's smoke on between grids by how
            // the smoke about each place was moving, which is a quarter of what changes from one grid to the next: the rest came
            // all at once with each new grid. Where the game draws many frames to a grid (a fast machine; a crash, whose patches wait
            // their turn for a grid) the whole cloud and its fire stepped at the grids' rate, seven or eight times a second, over
            // motion a quarter as large: found by tools/motion/rates.py on the day it was made, the grids held back to one frame in
            // seven (the film live-fire-slowgrids). Not where the box goes along with a cloud that flies (its grids' boxes are not
            // in one place), nor with TestSmokeBlend 1 (as until then).)
            bool smokeToo = on < 1f && wasStill && shownDrift.sqrMagnitude < 1e-6f && Settings.TestSmokeBlend != 1f;
            float sinceWas = Settings.TestSmoke == 1f || (riding && Settings.TestSmoke != 2f) ? 0f : Mathf.Clamp(time - wasShownTime, 0f, 0.6f);
            boxMaterial.SetVector(fireWasOffsetNote, new Vector4(wasMiddle.x, wasMiddle.y, wasMiddle.z, smokeToo ? 2f * shownFastest * sinceWas : -1f));
            // (for the smoke's shadow on the ground, which goes over the same way: see TuneShadow)
            wasMix = smokeToo ? 1f - on : 0f; wasFlow = 2f * shownFastest * sinceWas;
            // (and the billows' places: how far the pattern had been carried along with the smoke as a whole when the grid before was made; w: 1 where they go over too.
            // Not from a grid kept from before the cells stepped: tenths of a second old, it can say where the smoke "was" by a reckoning that has begun afresh since.)
            boxMaterial.SetVector(detailWasNote, new Vector4(wasGone.x, wasGone.y, wasGone.z, smokeToo && restsWasOk && Settings.TestSmokeBlend != 2f && !stepHeld ? 1f : 0f));
        }
        float wasShownTime, beforeTime;
        bool wasStill;
        Vector3 beforeDrift, wasGone;
        Vector3d beforeGoneTurned;
        // (The billows' places, since 2026-11-16: where the smoke "was" by each reckoning, as the grid before had it, kept as its
        // amounts are, and the place in the pattern mixed between the two. They are what is seen to step: each new grid says
        // afresh where the smoke now in each coarse cell "was", from where its particles in fact are, and what the carrying on
        // between grids had missed of that came all at once, a quarter to a third of a lump's width at every grid. Only where
        // this grid and the one before both sent them: see SlowFieldsGo.)
        readonly Texture3D[] restsWas = new Texture3D[5];
        bool restsWasOk, slowWentBefore;
        static readonly int detailWasNote = Shader.PropertyToID("_VolDetailWas");

        // ---- how a fire in the open is drawn (see firePattern in tools/shaderpack/volume.glsl)
        static readonly int fireNote = Shader.PropertyToID("_VolFire"), fireGoneNote = Shader.PropertyToID("_VolFireGone"),
            fireLookNote = Shader.PropertyToID("_VolFireLook"), fireLightNote = Shader.PropertyToID("_VolFireLight"), fireShineNote = Shader.PropertyToID("_VolFireShine");

        /// <summary>
        /// A fire's flames in the open (not an engine's: see TuneJet): their pattern rises through the burning gas at a couple of
        /// metres a second (flames lick upward faster than the gas they burn in drifts), at a size that goes with the fire: a
        /// fifth of a fireball's radius for a few seconds after it, then half the radius of the biggest fire burning on the ground
        /// (a pool fire's tongues are about as wide as half the pool; a small fire's finer), torn where thin as a fire in the air is.
        /// </summary>
        void TuneFire()
        {
            float biggest = 0f;
            for (int n = 0; n < fireCount; n++) biggest = Mathf.Max(biggest, 0.5f * fires[n].r);
            if (time - fireballAt < fireballFor) biggest = Mathf.Max(biggest, 0.2f * fireballR);
            if (time - blazeSeen < 1f) biggest = Mathf.Max(biggest, 0.6f * blazeWide); else blazeWide = 0f;
            if (biggest <= 0f) biggest = 0.6f;
            float size = Mathf.Clamp(biggest, 0.3f, 2.5f);
            // (w: 2 draws a fire in the open folded, its light stopped by its smoke, its hot smoke shining, as since 2026-10-18; 1 as
            // until then, for TestFire 2; 0 as a glow, as until 2026-10-10, for TestFire 1; 3 folded but lit as on that morning, for TestDusk 1)
            // (A nuclear fireball is no fuel fire: air too hot to see into, glowing of itself all over, white, then yellow, then
            // red as it cools, with no tongues and no soot in it. Drawn as a glow, lumped as its cloud is: see the smoothness in
            // TuneVolume. Until 2026-11-09 as a fuel fire's flame, folded, its creases dark with soot: a small orange fire with
            // dark red lumps in it, where the photographs show a ball brighter than the sun.)
            // (And a launch's steam, with nothing burning in it, lit by its rocket's flame as an engine's own smoke is (1), since
            // 2026-11-19: the day's light on it giving way to the flame's beside the flame, and that light not stopped by the steam on
            // its way. Lit as round a fire in the open (2), the day's light stayed whole on it, and the flame's light only washed the
            // white steam cream: in every photograph of a launch by day, NASA's of the Falcon 9 of 30 May 2020 and of Shuttle
            // launches, the steam beside the flame is orange and gold, white further off, its faces towards the sun cream. See
            // Ends. Nothing else differs for a patch with no fire in it: no flame is drawn in it, and its steam has no heat to shine
            // with. Tried and left: the flame's light on the steam a third or six tenths as strong by day as a fire's, so that it would
            // take the day's light off without being too bright to be orange: grey-peach steam, dull (`lift_steam2`, `lift_s06q3`).
            // Settings.TestPadLamp 1: as round a fire, as until then. See SteamLit.)
            boxMaterial.SetVector(fireNote, new Vector4(time * Settings.FireRises, 1f / (size * Settings.FireTongues), vacuum ? 0.3f : 0.9f, Settings.TestFire == 1f || nuke != null ? 0f : Settings.TestFire == 2f || SteamLit ? 1f : Settings.TestDusk == 1f ? 3f : 2f));
#if DEV
            // (development: say in the log whenever a pad's steam goes over from one lighting to the other, and why)
            if (SteamLit != steamLitWas && trenches.Count > 0)
            {
                steamLitWas = SteamLit;
                Debug.Log("[VolumetricExplosions] (dev) a pad's steam " + (steamLitWas ? "lit by its flame" : "lit as round a fire") + " at " + Time.time.ToString("F2") + " s: fires " + fireCount + ", burning wreckage " + fragCount
                    + ", fireball " + (time - fireballAt).ToString("F1") + " s ago, a blaze " + (time - blazeSeen).ToString("F1") + " s ago, " + count + " particles");
            }
#endif
            // (and its look, as the settings have it: see Settings.FireFine)
            boxMaterial.SetVector(fireLookNote, new Vector4(Settings.FireFine, Settings.FireDrawnUp, Settings.FireEdge, Settings.FireBillows));
            boxMaterial.SetVector(fireLightNote, new Vector4(Settings.FireBright, Settings.FireCreases, Settings.FireLightFalls, Settings.FireLight));
            boxMaterial.SetVector(fireShineNote, new Vector4(Settings.FireShineFrom, Settings.FireShine, Settings.FireShown, Settings.FireCut));
            // A fire that burns where it is, fed from its fuel as fast as its gas rises off it, stands where it is from one grid to the
            // next; flame that goes somewhere (a fireball rising, burning wreckage flying, a burning ship going by) is carried on with
            // its gas between grids, as smoke is (see _VolFireGone in volume.glsl). (Carried on as smoke is, a pool's fire rose off
            // its pool between one grid and the next, and dropped back on to it with the next, which came four times a second when
            // the game was busy: "the fire levitates a bit, resets, levitates a bit".)
            // (Burning fragments only while they fly: once down, each burns where it lies. Counted down or flying, as until 2026-10-21,
            // every crash's fires were carried as smoke is for as long as any piece of wreckage still burned, and rose and dropped back.)
            bool flying = false;
            for (int n = 0; n < fragCount && !flying; n++) flying = !frags[n].down;
            bool goes = fireCount == 0 || flying || time - fireballAt < fireballFor || time - blazeSeen < 1f || Settings.TestFire >= 1f;
            flameCarried = Mathf.MoveTowards(flameCarried, goes ? 1f : 0f, 2f * Time.deltaTime);
            // (And its flames' pattern is read where the smoke as a whole has gone by now, which goes on smoothly from frame to frame:
            // see firePattern. From where the shader has each bit of smoke, the grid's "was" carried on since it was made, that is so
            // much further on as the smoke as a whole has gone since then, and back by as far as the box has been carried along with it.)
            Vector3d further = airGoneTurned - shownGoneTurned;
            boxMaterial.SetVector(fireGoneNote, new Vector4(slid.x - (float)further.x, slid.y - (float)further.y, slid.z - (float)further.z, flameCarried));
        }
        float flameCarried = 1f;      // (how far a fire's flame is carried on with its gas between grids, 0 to 1: see TuneFire)

        // How bright an engine's flame is at a quarter, half, three quarters and full heat, against a fire in the open. Steeply
        // more the hotter: what gas gives off in light the eye sees goes with its heat many times over, so the white-hot core is
        // several times as bright as white paper in the sun and the cooled orange end of it a dull glow. (Nearly the same at
        // every heat, as it was at first, the orange end was as bright as the core and the picture cut it off to a flat yellow.)
        static readonly float[] JetShines = { 0.28f, 0.67f, 1.4f, 2.8f };
        // (Since 2026-11-20.) A kerosene engine's flame at its four heats, as the Falcon 9's is in NASA's film of Demo-2: the
        // hue of its soot's light orange all through, so that where it is thick it is far past white and the picture shows it
        // white, and at its rim, where there is little of it to see through, it shows its own orange (and with JetSheaths the gas
        // there is cooler as well), and twice as bright (JetFuelGain). Across the flame at 1.0, 1.2, 1.5, 2.0, 2.5 and 3.0 of the
        // white core's half widths out, red over blue against the sky's beside it (tools/dev/scratch-2026-11-20-pc/flameedge.py;
        // side films from 250 m, frames at 5 to 11 s): NASA's frame at 496 s +54 +71 +68 +43 +25 +14, at 493 and 500 s alike;
        // ours in the colours of fuel's fires in the open (the row of Flames), near white at full heat (1, 0.95, 0.74), +44 +36
        // +28 +20 +13 +8, a white flame with a white glow; in these with the sheath +116 +102 +63 +32 +20 +12, an orange flame
        // round a narrow white core, too orange at the core's edge and too little further out; and twice as bright, +77 +64 +49
        // +34 +23 +15, the white core wider and the orange round it. Its brightness over the sky's then +72 +58 +43 +28 +18 +11,
        // for NASA's +77 +53 +41 +22 +12 +7 (+68 +46 +33 +21 +13 +8 before). Still warmer than NASA's at the core's very edge,
        // where the camera's white runs on a little past the core, and not as orange a little further out. JetFuelHue: how far
        // over to these from the row of Flames (0 as until 2026-11-20).
        static readonly float[] JetFuelHues = { 0.66f, 0.17f, 0.03f,   1.00f, 0.45f, 0.10f,   1.00f, 0.62f, 0.24f,   1.00f, 0.72f, 0.38f };
        const float JetFuelHue = 1f;
        // (Since 2026-11-20.) How many times as bright a kerosene engine's flame and an electric pump's engine's are in the thick
        // air, going back to as they were by the thin air of 0.6 (Thin), where they have not been set against a real one: see
        // JetFuelHues. At 1.3 and 1.6 times, red over blue across the flame +99 +81 +51 +29 +19 +12 and +86 +69 +45 +29 +19 +12;
        // at twice, +77 +64 +49 +34 +23 +15, nearest NASA's +54 +71 +68 +43 +25 +14.
        const float JetFuelGain = 2f;
        // (A re-entry glow's colours at its four heats: bright, but within what the film shows, so that its gold, orange and
        // pink-violet are seen. With an engine's gains and its own 2.4, as until 2026-10-18, its hottest was 6.7 times white paper
        // in the sun before the steep end: every part of it white, and the film's glow a halo round it many times its size.)
        static readonly float[] PlasmaShines = { 1.44f, 1.76f, 2.24f, 2.72f };
        // (Since 2026-11-20.) A re-entry glow's colours at its four heats while it is faint: the pink-violet and magenta of the air's
        // own light (nitrogen's, and oxygen's red), as in the first streaks past Orion's window on its first flight (NASA,
        // jsc2022e046313 to 323: about 98,55,72 where it swirls); it goes over to the gold of the row above as it strengthens (see
        // plasmaWarmth). Pale pink where hottest, magenta where thin and cooling.
        static readonly float[] PlasmaPink = { 0.40f, 0.08f, 0.32f,   0.78f, 0.30f, 0.55f,   0.95f, 0.55f, 0.75f,   1.00f, 0.80f, 0.92f };

        /// <summary>
        /// What each kind of engine's flame is like: how it is made (Flame, in SiteExhaust) and how it is drawn (TuneJet).
        /// Kerosene and solid fuel burn thick and blinding, a solid body of white-hot gas that hides what is behind it, torn
        /// by the air at its edge and breaking up into orange tongues at its far end. Hydrogen is the other way about: next
        /// to no light of its own, a clear pale veil one sees through, with shock diamonds standing in it that glow of
        /// themselves (the others lie between).
        /// </summary>
        struct Plume
        {
            public float dense;         // how much flame its gas is, against kerosene's
            public float hot;           // how hot it leaves the nozzle (1: just white-hot; more: it stays white that much longer)
            public float cool;          // how fast it cools, against the time it takes to go the flame's length
            public float edge;          // how much cooler the gas at the jet's rim starts than at its middle
            public float shines;        // how bright, against kerosene's at the same heat
            public float tongues;       // how far the air tears its edge into tongues
            public float soot;          // how sooty its cooler streaks are
            public float diamonds;      // how strong its shock diamonds are, and how many
            public float count;
            public float body;          // how much flame makes it whole (a clear, faint flame is whole wherever there is any of it)
            public float clear;         // how much of it is left to see with no air round it, against the others
            public float soft;          // 0: it ends at a sharp edge where it thins, as fire does; 1: it thins away to nothing, a glow
            public float fades;         // 0: cooled, its gas is dark and hides what is behind it (soot); 1: cooled, it is gone from sight
            public float endTorn;       // how far its far end is broken up into tongues
            public float endCool;       // how much cooler its far end is drawn
            public float streaks;       // how far the pattern's streaks differ in heat at the nozzle,
            public float streaksFar;    // and far down the jet
            public float outer;         // how wide and how long its plume shows where there is no air to hold it in: 1 kerosene's (its soot
                                        // glows as the gas spreads: a broad orange cone many nozzles long), more a solid motor's (burning
                                        // metal), next to nothing hydrogen's (clear gas, cold as soon as it has spread)
        }
        static readonly Plume[] Plumes =
        {
            // (Since 2026-11-20 kerosene's flame glows on as it cools, yellow and then orange, and thins away (fades 0.8, soot 0.01),
            // where it went dark red and brown and hid what was behind it (fades 0, soot 0.05); it cools later (cool 0.35, endCool
            // 0.35, were 0.41 and 0.45), and its far half is mottled half as much (streaksFar 2, was 4). So it is one white-hot body
            // with an orange rim that breaks up into flickering tongues at its end, as the Falcon 9's in NASA's film of Demo-2 (its
            // core white, its rim about 185,145,105); as it was, a long orange fuse of hot and cold patches with dark streaks after
            // its first third: "the rocket fire does not look like or act like real rocket fire whatsoever", the owner said.)
            /* fuel (kerosene)  */ new Plume { dense = 1f,    hot = 1.9f, cool = 0.35f, edge = 0.75f, shines = 1f,   tongues = 0.8f,  soot = 0.01f,  diamonds = 0.12f, count = 4f, body = 1.6f, clear = 1f,   soft = 0f,   fades = 0.8f, endTorn = 0.7f, endCool = 0.35f, streaks = 1.25f, streaksFar = 2f, outer = 1f },
            /* solid fuel       */ new Plume { dense = 1.5f,  hot = 2f,   cool = 0.41f, edge = 0.6f,  shines = 1.3f, tongues = 0.75f, soot = 0.012f, diamonds = 0f,    count = 4f, body = 1.6f, clear = 1f,   soft = 0f,   fades = 0f,   endTorn = 0.7f, endCool = 0.4f,  streaks = 1.25f, streaksFar = 4f, outer = 1.25f },
            /* monopropellant   */ new Plume { dense = 0.12f, hot = 1f,   cool = 0.8f,  edge = 0.3f,  shines = 1.5f, tongues = 0.25f, soot = 0f,     diamonds = 0f,    count = 4f, body = 3f,   clear = 0.5f, soft = 0.8f, fades = 1f,   endTorn = 0.2f, endCool = 0.3f,  streaks = 0.8f,  streaksFar = 1.5f, outer = 0.15f },
            /* (electrical)     */ new Plume { dense = 1f,    hot = 1.9f, cool = 0.35f, edge = 0.75f, shines = 1f,   tongues = 0.8f,  soot = 0.01f,  diamonds = 0.12f, count = 4f, body = 1.6f, clear = 1f,   soft = 0f,   fades = 0.8f, endTorn = 0.7f, endCool = 0.35f, streaks = 1.25f, streaksFar = 2f, outer = 1f },
            /* hydrogen         */ new Plume { dense = 0.08f, hot = 1.5f, cool = 0.6f,  edge = 0.3f,  shines = 0.8f, tongues = 0.1f,  soot = 0f,     diamonds = 1.6f,  count = 5f, body = 7f,   clear = 0.7f, soft = 1f,   fades = 1f,   endTorn = 0f,   endCool = 0.3f,  streaks = 0.6f,  streaksFar = 1f, outer = 0.1f },
            /* methane          */ new Plume { dense = 0.25f, hot = 1.6f, cool = 0.45f, edge = 0.5f,  shines = 1.6f, tongues = 0.4f,  soot = 0f,     diamonds = 0.5f,  count = 4f, body = 4f,   clear = 0.8f, soft = 0.5f, fades = 0.7f, endTorn = 0.4f, endCool = 0.4f,  streaks = 1f,    streaksFar = 2.5f, outer = 0.35f },
            /* fuels that keep  */ new Plume { dense = 0.3f,  hot = 1.2f, cool = 0.55f, edge = 0.5f,  shines = 0.8f, tongues = 0.4f,  soot = 0.02f,  diamonds = 0.55f, count = 4f, body = 3f,   clear = 0.7f, soft = 0.5f, fades = 0.8f, endTorn = 0.3f, endCool = 0.4f,  streaks = 1f,    streaksFar = 2.5f, outer = 0.35f },
            /* a reactor's      */ new Plume { dense = 0.15f, hot = 1f,   cool = 0.7f,  edge = 0.3f,  shines = 1.5f, tongues = 0.2f,  soot = 0f,     diamonds = 0f,    count = 4f, body = 3f,   clear = 0.5f, soft = 1f,   fades = 1f,   endTorn = 0f,   endCool = 0.3f,  streaks = 0.6f,  streaksFar = 1f, outer = 0.2f },
            // (A re-entry glow's shock layer is the air rammed hot just ahead of the face: a smooth, steady layer with a sharp
            // edge, not a flame torn by the air at its rim; what tears is the wake. Soft-edged and torn as a flame, as until
            // 2026-10-21 (soft 0.6, tongues 0.8), the glow round a craft was "a soft, smoky glowing cloud, brightest nowhere in
            // particular" (the main chat, after the owner's "that fire doesnt look like a real re-entry, does it?"); see Plasma.)
            /* re-entry glow    */ new Plume { dense = 0.3f,  hot = 1.2f, cool = 0.5f,  edge = 0.5f,  shines = 2.4f, tongues = 0.35f, soot = 0f,     diamonds = 0f,    count = 4f, body = 2.5f, clear = 0.8f, soft = 0.25f, fades = 1f,  endTorn = 0.6f, endCool = 0.4f,  streaks = 1.4f,  streaksFar = 3f, outer = 0f },
            // (since 0.8.0) A jet's afterburner: thin, clear flame, blue-violet where it burns and yellow-white in its row of shock
            // diamonds, where the gas is squeezed and the fuel left in it lights again, with an orange tail; most of what shows is
            // the diamonds. And a kerosene engine's igniter (triethylaluminium and triethylborane, which light by themselves in air):
            // the green of the boron, for the moment the engine starts.
            /* an afterburner   */ new Plume { dense = 0.3f,  hot = 1.3f, cool = 0.5f,  edge = 0.5f,  shines = 1f,   tongues = 0.3f,  soot = 0f,     diamonds = 1.2f,  count = 6f, body = 3f,   clear = 0.7f, soft = 0.6f, fades = 0.9f, endTorn = 0.35f, endCool = 0.4f, streaks = 0.9f,  streaksFar = 2f, outer = 0.2f },
            /* an igniter's     */ new Plume { dense = 0.8f,  hot = 1.5f, cool = 0.45f, edge = 0.6f,  shines = 1.4f, tongues = 0.6f,  soot = 0f,     diamonds = 0f,    count = 4f, body = 2f,   clear = 1f,   soft = 0.3f, fades = 0.6f, endTorn = 0.6f, endCool = 0.4f,  streaks = 1.2f,  streaksFar = 3f, outer = 0.5f },
        };

        // ---- how a ship's flames are drawn (see jetPattern in tools/shaderpack/volume.glsl)
        Vector3 jetAxisL = Vector3.down, jetFromL;
        /// <summary>(What a kind of flame is like, Plumes, with what a development build is trying in its place for the sooty ones,
        /// kerosene's and a solid motor's: Settings.TryJetFades and the rest, each below nought as set.)</summary>
        static Plume PlumeOf(int kind)
        {
            Plume look = Plumes[Mathf.Clamp(kind, 0, FireKinds - 1)];
            if (kind <= 1)
            {
                if (Settings.TryJetFades >= 0f) look.fades = Settings.TryJetFades;
                if (Settings.TryJetSoot >= 0f) look.soot = Settings.TryJetSoot;
                if (Settings.TryJetStreaks >= 0f) look.streaks = Settings.TryJetStreaks;
                if (Settings.TryJetStreaksFar >= 0f) look.streaksFar = Settings.TryJetStreaksFar;
                if (Settings.TryJetEndCool >= 0f) look.endCool = Settings.TryJetEndCool;
                if (Settings.TryJetCool >= 0f) look.cool = Settings.TryJetCool;
                if (Settings.TryJetHot >= 0f) look.hot = Settings.TryJetHot;
                if (Settings.TryJetEdge >= 0f) look.edge = Settings.TryJetEdge;
                if (Settings.TryJetEndTorn >= 0f) look.endTorn = Settings.TryJetEndTorn;
                if (Settings.TryJetTongues >= 0f) look.tongues = Settings.TryJetTongues;
            }
            return look;
        }

        float jetNozzle = 0.5f, jetSpeed = 60f, jetLong = 10f, jetScroll, jetStrongest, jetSeen = -100f;
        // (the mouths of up to eight of the ship's nozzles, as they were told this frame: xyz where, in the patch's axes, w how wide)
        readonly Vector4[] jetMouth = new Vector4[8];
        int jetMouths;
        static readonly int[] jetAtNotes = { Shader.PropertyToID("_VolJetAt0"), Shader.PropertyToID("_VolJetAt1"), Shader.PropertyToID("_VolJetAt2"), Shader.PropertyToID("_VolJetAt3"),
                                             Shader.PropertyToID("_VolJetAt4"), Shader.PropertyToID("_VolJetAt5"), Shader.PropertyToID("_VolJetAt6"), Shader.PropertyToID("_VolJetAt7") };
        int jetKind;
        static readonly int jetBoilNote = Shader.PropertyToID("_VolJetBoil"), jetSheathNote = Shader.PropertyToID("_VolJetSheath");
        /// <summary>
        /// (Since 2026-11-20.) An engine's flame's outer part cooler than its core (volume.glsl, jetSheath): by so much of its heat
        /// at its edge, going to none between two thicknesses of the flame (its f there: 0 is none, 1 as thick as it gets), and at
        /// the nozzle so much of that, where the air has not yet got into the gas, all of it by half the flame's reach. By kind of
        /// flame, as Plumes: the sooty fuels' outer gas burns on with the air, yellow-orange round a white core; a clear flame has
        /// no such sheath. Settings.TryJetSheath and the others try other values, for every kind. Kerosene's (and the electric
        /// pumps' engines', the same flame) half its heat at the edge, from a flame 0.3 thick to 0.9, seven tenths of that at the
        /// nozzle: against NASA's film of the Falcon 9 (see JetFuelHues), 0.4 to 0.7 of the heat, and on the thinnest gas only
        /// (from 0.05 or 0.15, to 0.4 or 0.6), were tried; on the thinnest gas only, the orange band outside the white core was
        /// half NASA's, and at 0.7 the flame's far end went brown (these through a misted lens, see Natural Weather's Wet.Forget;
        /// through a clear one, 0.35 of the heat at 1.3 times as bright, red over blue across the flame +83 +63 +43 +27 +18 +12, as
        /// half at 1.6 times, and from 0.15 to 0.6 at 1.6 times +60 +53 +45 +33 +23 +15, a near white flame with a faint yellow
        /// edge). The others none: a solid motor's has not been set against a real one yet.
        /// </summary>
        static readonly float[] JetSheaths = { 0.5f, 0f, 0f, 0.5f, 0f, 0f, 0f, 0f, 0f, 0f, 0f };
        const float JetSheathFrom = 0.3f, JetSheathTo = 0.9f, JetSheathNozzle = 0.7f;
        float jetBoiled;              // (how far the flame's pattern has boiled: see TuneJet)
        static readonly int jetNote = Shader.PropertyToID("_VolJet"), jetFromNote = Shader.PropertyToID("_VolJetFrom"), jetLookNote = Shader.PropertyToID("_VolJetLook"), jetBodyNote = Shader.PropertyToID("_VolJetBody"), jetFlowNote = Shader.PropertyToID("_VolJetFlow"), jetEndNote = Shader.PropertyToID("_VolJetEnd"), jetGlowNote = Shader.PropertyToID("_VolJetGlow");

        /// <summary>
        /// A ship's flames: their pattern is held in the nozzle's frame and carried down the jet far slower than the gas
        /// (the gas's own pattern, going a hundred metres a second, was smeared to a blur between frames), at a size that
        /// goes with the nozzle: fast at the nozzle, where the game's smoothing draws it out into streaks, and slower and
        /// less drawn out the further down the jet, until at the flame's far end it is the slow lumps of a fire. What kind
        /// of flame it is comes from the strongest of the ship's engines (see Plumes); in thin air all of it smooths out
        /// into a clear bell. (Each frame; the strongest flame is chosen afresh in Vents.)
        /// </summary>
#if DEV
        long jetBitsWere;
#endif
        void TuneJet()
        {
            bool jet = riding && time - jetSeen < 1f;
            if (!jet)
            {
                boxMaterial.SetVector(jetLookNote, Vector4.zero);
                boxMaterial.SetVector(jetSheathNote, Vector4.zero);
                jetStrongest = 0f; jetMouths = 0;
                return;
            }
            // (A re-entry glow is not thinned by the thin air it is made in: it is there because of that air, rushing past at kilometres a
            // second, and its streaks and torn wake are the flow's. Thinned as an engine's flame is, as until 2026-10-18, at 70 km it was
            // drawn as a clear, smooth bell of light: "glowing volumetric things", the owner, 2026-10-17.)
            float thin = jetKind == PlasmaKind ? 0f : Thin;
            // Thirty of its own sizes a second at the nozzle, and a quarter of that by the flame's end: half its own size in a
            // frame there, which the game's smoothing between frames makes streaks of, as the eye makes of gas going that
            // fast; and by the flame's end slow enough that its lumps are seen, and seen to go. (Six, until 0.6.4: the
            // pattern took eight seconds to go the length of a big engine's flame, and the flame's owner said of it "the
            // fire moves very slowly". It was made slow to keep that smoothing from blurring it away; but a flame whose
            // pattern creeps is not seen as a fast one drawn sharp. It is seen as a slow one.)
            float size = Mathf.Clamp(1.1f * jetNozzle, 0.3f, 3f);
            jetScroll += Time.deltaTime * Settings.JetRuns * size;
            Vector3 axis = ToGrid(jetAxisL), from = ToGrid(jetFromL) - slid;
            boxMaterial.SetVector(jetNote, new Vector4(axis.x, axis.y, axis.z, jetScroll));
            // (And its far part boils, its lumps made afresh where they are, since 2026-11-20: see jetPattern. Not in thin air, where
            // it smooths out into a clear bell; nor a re-entry glow's, whose torn wake is the flow's own. The count taken back by a
            // multiple of the shader's sixty-four places, which leaves it where it was.)
            jetBoiled += Time.deltaTime * Mathf.Max(Settings.JetBoils, 0f);
            if (jetBoiled > 4096f) jetBoiled -= 4096f;
            boxMaterial.SetVector(jetBoilNote, new Vector4(jetBoiled, Settings.JetBoils > 0f && jetKind != PlasmaKind ? 1f - thin : 0f, Settings.JetBoilFrom, Mathf.Max(Settings.JetBoilFull, Settings.JetBoilFrom + 0.01f)));
            // (and its outer part cooler than its core, since 2026-11-20: see JetSheaths. Not in thin air, where it has no air to burn
            // on with.)
            float sheath = Settings.TryJetSheath >= 0f ? Settings.TryJetSheath : JetSheaths[Mathf.Clamp(jetKind, 0, JetSheaths.Length - 1)];
            boxMaterial.SetVector(jetSheathNote, new Vector4(sheath * (1f - thin), Settings.TryJetSheathFrom >= 0f ? Settings.TryJetSheathFrom : JetSheathFrom,
                Settings.TryJetSheathTo >= 0f ? Settings.TryJetSheathTo : JetSheathTo, Settings.TryJetSheathNozzle >= 0f ? Settings.TryJetSheathNozzle : JetSheathNozzle));
            boxMaterial.SetVector(jetFromNote, new Vector4(from.x, from.y, from.z, jetNozzle));
#if DEV
            if (Settings.TestJetPhase == 1f && gix > 0f)
                Addon.Log("(dev) jet at frame " + Time.frameCount + ": cell " + ((from.x - gx0) * gix).ToString("F3") + " " + ((from.y - gy0) * giy).ToString("F3") + " " +
                          ((from.z - gz0) * giz).ToString("F3") + " of " + (1f / gix).ToString("F2") + " " + (1f / giy).ToString("F2") + " " + (1f / giz).ToString("F2") +
                          " m; axis " + axis.x.ToString("F3") + " " + axis.y.ToString("F3") + " " + axis.z.ToString("F3") + (turned ? ", turned" : "") + "; nozzle " + jetNozzle.ToString("F2"));
            if (Settings.TestJetPhase == 1f)
            {
                // (and the flame's own bits, as they are now: how many, how much flame, its heat, age and how far down the jet, each by its flame)
                int jn = 0; double jf = 0.0, jh = 0.0, ja = 0.0, jd = 0.0, jl = 0.0;
                Vector3 fromL = jetFromL, alongL = jetAxisL;
                for (int i = 0; i < count; i++)
                {
                    if (p[i].life < 0f || (p[i].flags & JetGas) == 0) continue;
                    float f = p[i].flame;
                    jn++; jf += f; jh += f * p[i].heat; ja += f * p[i].age; jl += f * p[i].life;
                    jd += f * ((p[i].x - fromL.x) * alongL.x + (p[i].y - fromL.y) * alongL.y + (p[i].z - fromL.z) * alongL.z);
                }
                if (jf > 0.0)
                    Addon.Log("(dev) jet bits at frame " + Time.frameCount + ": " + jn + ", flame " + jf.ToString("F1") + ", heat " + (jh / jf).ToString("F4") + ", age " + (ja / jf).ToString("F4") +
                              " s, life " + (jl / jf).ToString("F4") + " s, down " + (jd / jf).ToString("F2") + " m; laid " + (Air.FlameBits - jetBitsWere) + ", long " + jetLong.ToString("F3") +
                              ", speed " + jetSpeed.ToString("F2") + ", room " + Air.Room().ToString("F3") + ", alive " + Air.Alive + ", frame's time " + (Time.deltaTime * 1000f).ToString("F1") + " ms");
                jetBitsWere = Air.FlameBits;
            }
#endif
            Plume look = PlumeOf(jetKind);
            // (a re-entry glow drawn soft-edged and torn as a flame, as until 2026-10-21 and again since 2026-11-20; TestPlasma 2: as the
            // thin head between, sharp-edged and smooth, see Plasma)
            if (jetKind == PlasmaKind && Settings.TestPlasma != 2f) { look.soft = 0.6f; look.tongues = 0.8f; }
            // (how far the flame reaches in this air: see Flame)
            float reach = jetLong * Mathf.Lerp(1f, 0.45f, thin);
            boxMaterial.SetVector(jetLookNote, new Vector4(look.tongues * (1f - thin), look.soot * (1f - thin), look.diamonds * (1f - thin) * (1f - thin), size));
            // (the pattern is carried half as fast, and is half as drawn out, a third of the flame's reach down it)
            boxMaterial.SetVector(jetFlowNote, new Vector4(Mathf.Max(Settings.JetRunsOn * reach, 0.5f), look.streaks * (1f - thin), look.streaksFar * (1f - thin), Mathf.Lerp(look.soft, 1f, thin)));
            // (its lumps open out with the jet, though by less than the gas does: a third as much)
            boxMaterial.SetVector(jetEndNote, new Vector4(reach, look.endTorn * (1f - thin), look.endCool * (1f - thin), 0.3f * Mathf.Lerp(0.035f, 0.36f, thin)));
            // (drawn out nearly four times along the jet at the nozzle; and the air has torn its edge as far as it will by half its reach)
            boxMaterial.SetVector(jetBodyNote, new Vector4(look.body, look.count, 0.264f, Mathf.Max(0.5f * reach, 0.5f)));
            // (A diamond's own glow: so much that looked through, across the jet, it hides about a third of what is behind it,
            // whatever the nozzle's size. And cooled gas is gone from sight for the clear flames, and for every flame where the
            // air is thin: there is no soot to see without the air it is made in.)
            // (And the diamonds stand where the gas puts them: a jet comes out of its nozzle at about the pressure of the air at the
            // ground, and where the air is thinner it goes on spreading until it is at the air's, and its shock cells are longer
            // and wider for it, about as the square root of how much thinner the air is (Prandtl's spacing of the cells grows
            // with the jet's own speed once it has spread, and its width with that): a climbing rocket's diamonds draw apart,
            // fewer within the flame, and are gone into one long core by the time the air is a twentieth as thick. Until 0.8.0
            // they stood a nozzle's width and a third apart at any height. In air thicker than the ground's, closer.)
            float spread = Mathf.Clamp(Mathf.Sqrt(1f / Mathf.Max(air, 0.04f)), 0.75f, 5f);
            boxMaterial.SetVector(jetGlowNote, new Vector4(0.36f, Mathf.Lerp(look.fades, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.6f, thin))), spread, Mathf.Pow(spread, 0.4f)));
            for (int n = 0; n < jetAtNotes.Length; n++)
            {
                if (n >= jetMouths) { boxMaterial.SetVector(jetAtNotes[n], Vector4.zero); continue; }
                Vector3 at = ToGrid(new Vector3(jetMouth[n].x, jetMouth[n].y, jetMouth[n].z)) - slid;
                boxMaterial.SetVector(jetAtNotes[n], new Vector4(at.x, at.y, at.z, jetMouth[n].w));
            }
            jetMouths = 0;
            jetStrongest = 0f;
        }

        // ---- the shadow the smoke throws on what is under it (see tools/shaderpack/shadow.glsl)
        GameObject shade;
        Material shadeMaterial;
        static readonly int shadowX = Shader.PropertyToID("_ShadowGridX"), shadowY = Shader.PropertyToID("_ShadowGridY"), shadowZ = Shader.PropertyToID("_ShadowGridZ"),
                            shadowSun = Shader.PropertyToID("_ShadowSun"), shadowSunWorld = Shader.PropertyToID("_ShadowSunWorld"), shadowSky = Shader.PropertyToID("_ShadowSky"), shadowSkyKeep = Shader.PropertyToID("_ShadowSkyKeep");
        static readonly Vector3[] corners = new Vector3[16];

        /// <summary>
        /// Every frame, in sunlight: the box the smoke's shadow can fall in (the grid's box drawn out away from the sun as
        /// far down as the ground under it), and what the shadow's shader needs to follow each place there back towards the
        /// sun into the grid: the turn from the scene into the grid's box, and the sun's way in the box's own axes.
        /// </summary>
#if DEV
        public string shadowSaid = "not yet";
#endif
        void TuneShadow()
        {
            // How dark the sun's shadow may be, and how much of the ground's light is the sky's for the smoke lying on it to take.
            // (Under the weather's overcast, only as much of the sun's shadow as there is sun: until 2026-11-04 it was drawn as dark
            // as in sunshine along the hidden sun's way. TestGroundShade 1: that, and no sky taken.)
            bool newWay = Settings.TestGroundShade != 1f;
            float day = Mathf.Clamp01(sunL.y * 6f + 0.3f);
            float sunNow = 0.2126f * sunR + 0.7152f * sunG + 0.0722f * sunB;
            float sunGets = newWay && sunClear > 1e-6f ? Mathf.Clamp01(sunNow / sunClear) : 1f;
            float sunDark = sunUp && sunL.y > 0.06f ? 0.7f * day * sunGets : 0f;
            float skyNow = 0.2126f * Mathf.Max(ambR, 0.16f * sunR) + 0.7152f * Mathf.Max(ambG, 0.17f * sunG) + 0.0722f * Mathf.Max(ambB, 0.2f * sunB);
            float skyShare = skyNow / Mathf.Max(skyNow + sunNow * Mathf.Max(sunL.y, 0f), 1e-6f);
            float skyDark = newWay && sunUp && hasGround ? 0.65f * skyShare : 0f;
            if (sunDark < 0.004f) sunDark = 0f;
#if DEV
            // (TestGroundShade 2, for seeing where it falls: the sky's part alone, as dark as it goes)
            if (Settings.TestGroundShade == 2f) { sunDark = 0f; skyDark = 0.95f; }
            // (3: every place on the ground inside the grid's box darkened by half, whatever is over it: to see where the pass reaches)
            if (Settings.TestGroundShade == 3f) { sunDark = 0f; skyDark = -0.5f; }
#endif
            bool wanted = Settings.Shadows && Assets.Shadow != null && box != null && boxRenderer.enabled && gridReady && !space && (sunDark > 0f || skyDark > 0.004f || skyDark < 0f) && count > 0;
#if DEV
            shadowSaid = "sun " + sunDark.ToString("F2") + " (" + sunGets.ToString("F2") + " of it through), sky " + skyDark.ToString("F2") + " (share " + skyShare.ToString("F2") + "), ground " + hasGround + ", box " + (box != null && boxRenderer.enabled) + ", grid " + gridReady + (wanted ? ", drawn" : ", not drawn");
#endif
            if (!wanted)
            {
                if (shade != null && shade.activeSelf) shade.SetActive(false);
                return;
            }
            if (shade == null)
            {
                shade = new GameObject("Shadow") { layer = Recipe.Layer };
                shade.transform.SetParent(t, false);
                shade.AddComponent<MeshFilter>().sharedMesh = Assets.Cube;
                MeshRenderer drawn = shade.AddComponent<MeshRenderer>();
                // (after what is solid, as the burn marks are, and before anything see-through: the smoke itself is not darkened)
                shadeMaterial = new Material(Assets.Shadow) { renderQueue = 2470 };
                shadeMaterial.SetTexture("_Volume", volume);
                drawn.sharedMaterial = shadeMaterial;
                drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                // The box is drawn among the solid things, and Unity puts a solid thing that has moved since the last frame
                // into its picture of motion (by the thing's own outline, not by what the material draws). This box is moved
                // and made larger every frame as the cloud grows, so the game's smoothing (TUFX's and Scatterer's temporal
                // antialiasing) took everything within its outline on the screen for moving with it, and pulled the ground,
                // the roads and the buildings there from the wrong place: a box round the smoke, often stretched far away
                // from the sun, whose picture jumped a pixel at a time (the user: "as the smoke is generating and expanding,
                // the areas around the smoke shift"; there since the shadow was made; measured, some forty such jumps in
                // twelve seconds, eight with the shadow off, and as many with the shadow drawing nothing at all). It has no
                // motion of its own to give: the camera's alone (Recipe.OwnMotion; until 2026-11-23 ForceNoMotion, which Unity
                // takes for standing still on the screen, so that with the camera moving the same box's outline was pulled
                // from where it was a frame before).
                drawn.motionVectorGenerationMode = Recipe.OwnMotion;
                drawn.receiveShadows = false;
            }
            if (!shade.activeSelf) shade.SetActive(true);
            Transform b = box.transform;
            Vector3 middle = b.localPosition, size = b.localScale;
            Quaternion turn = b.localRotation;
            float floor = by0, top = float.MinValue;
            for (int n = 0; n < 8; n++)
            {
                Vector3 c = middle + turn * new Vector3(((n & 1) - 0.5f) * size.x, (((n >> 1) & 1) - 0.5f) * size.y, ((n >> 2) - 0.5f) * size.z);
                corners[n] = c;
                if (c.y > top) top = c.y;
                float under = hasGround ? GroundAt(c.x, c.z) : c.y - 60f;
                if (under < floor) floor = under;
            }
            floor -= 3f;
            for (int n = 0; n < 8; n++)
            {
                Vector3 c = corners[n];
                // (with no sun's shadow to throw, only straight down to the ground under it)
                float along = sunDark > 0f ? Mathf.Min((c.y - floor) / sunL.y, 900f) : 0f;
                corners[n + 8] = sunDark > 0f ? c - sunL * along : new Vector3(c.x, floor, c.z);
            }
            Vector3 lo = corners[0], hi = corners[0];
            for (int n = 1; n < 16; n++) { lo = Vector3.Min(lo, corners[n]); hi = Vector3.Max(hi, corners[n]); }
            lo.y = Mathf.Min(lo.y, floor); hi.y = Mathf.Max(hi.y, top);
            shade.transform.localPosition = (lo + hi) * 0.5f;
            shade.transform.localRotation = Quaternion.identity;
            shade.transform.localScale = hi - lo + Vector3.one * 2f;
            Matrix4x4 into = b.worldToLocalMatrix;
            Vector3 sunWorld = ((Vector3)(frame.east * sunL.x + frame.up * sunL.y + frame.north * sunL.z)).normalized;
            Vector3 sunBox = into.MultiplyVector(sunWorld);
            // (as dark as daylight goes: under thick smoke what is left is the sky's light)
            shadeMaterial.SetVector(shadowX, into.GetRow(0));
            shadeMaterial.SetVector(shadowY, into.GetRow(1));
            shadeMaterial.SetVector(shadowZ, into.GetRow(2));
            shadeMaterial.SetVector(shadowSun, new Vector4(sunBox.x, sunBox.y, sunBox.z, sunDark));
            // (the smoke within five metres over a place is what takes its sky: see the shader)
            Vector3 upBox = into.MultiplyVector((Vector3)frame.up) * 5f;
            shadeMaterial.SetVector(shadowSky, new Vector4(upBox.x, upBox.y, upBox.z, skyDark));
            // (a rising column's grid counts the smoke over a place less the higher it is, by exp(-height / shadeFar): so the smoke
            // five metres up is taken from what is over the place at as much as it is counted there)
            shadeMaterial.SetVector(shadowSkyKeep, new Vector4(shadeFar > 0f ? Mathf.Exp(-5f / shadeFar) : 1f, 0f, 0f, 0f));
            // (and how wide the sun looks from here, for how soft the shadow is by how far it falls: see the shader)
            CelestialBody star = Planetarium.fetch != null ? Planetarium.fetch.Sun : null;
            float wideSun = star != null ? (float)(2.0 * star.Radius / System.Math.Max((star.position - frame.origin).magnitude, star.Radius * 2.0)) : 0.0093f;
            shadeMaterial.SetVector(shadowSunWorld, new Vector4(sunWorld.x, sunWorld.y, sunWorld.z, wideSun));
            // (carried on between one grid and the next as the smoke itself is: see the shader)
            shadeMaterial.SetTexture("_Volume", volume);
            // (and from the grid before's to this one's, as the smoke itself goes over: where a place of this box is in that one's,
            // how much of that one is shown, and how far its smoke is carried on; see FireWas and the shader)
            shadeMaterial.SetTexture(volumeWasNote, volumeWas != null ? volumeWas : volume);
            Vector3 was = new Vector3(Mathf.Max(wasSize.x, 1e-3f), Mathf.Max(wasSize.y, 1e-3f), Mathf.Max(wasSize.z, 1e-3f));
            Vector3 mid = boxMiddle + slid;
            shadeMaterial.SetVector("_ShadowWasScale", new Vector4(size.x / was.x, size.y / was.y, size.z / was.z, volumeWas != null ? wasMix : 0f));
            shadeMaterial.SetVector("_ShadowWasShift", new Vector4((mid.x - wasMiddle.x) / was.x, (mid.y - wasMiddle.y) / was.y, (mid.z - wasMiddle.z) / was.z, wasFlow));
            shadeMaterial.SetTexture("_Flow", flow);
            shadeMaterial.SetVector("_VolFlow", boxMaterial.GetVector("_VolFlow"));
            shadeMaterial.SetVector("_VolSize", size);
        }

        // ---- the lamps of the scene round about that light this patch's smoke at night (see Air.SceneLights)
        readonly Light[] sceneLit = new Light[4];
        float sceneChosen = -10f;
#if DEV
        readonly Light[] sceneWas = new Light[4];        // (development: the four chosen last time, to say in the log when they change)
#endif
        static readonly int[] sceneAt = { Shader.PropertyToID("_VolSceneA"), Shader.PropertyToID("_VolSceneB"), Shader.PropertyToID("_VolSceneC"), Shader.PropertyToID("_VolSceneD") };
        static readonly int[] sceneTint = { Shader.PropertyToID("_VolSceneTintA"), Shader.PropertyToID("_VolSceneTintB"), Shader.PropertyToID("_VolSceneTintC"), Shader.PropertyToID("_VolSceneTintD") };
        static readonly int[] sceneDir = { Shader.PropertyToID("_VolSceneDirA"), Shader.PropertyToID("_VolSceneDirB"), Shader.PropertyToID("_VolSceneDirC"), Shader.PropertyToID("_VolSceneDirD") };
        static readonly int sceneShadeNote = Shader.PropertyToID("_VolSceneShade");

        /// <summary>
        /// The lamps of the scene's light on smoke at night (the floodlights, the pad's own lights, buildings' lamps), since
        /// 2026-11-20 stopped by the smoke between, as so much of what it would stop along a straight line (SceneStops); part of it
        /// going round inside the smoke (SceneScatter, as so much of the straight way's), which stops so much less (SceneReach,
        /// as a share); and shaded by the billows, as the fires' light is (SceneRelief). All nought until then: the smoke they
        /// reached was lit evenly through (Settings.TrySceneStops, TrySceneScatter, TrySceneReach and TrySceneRelief others).
        /// </summary>
        const float SceneStops = 0.1f, SceneScatter = 0.6f, SceneReach = 0.25f, SceneRelief = 3f;

        /// <summary>
        /// The four lamps of the scene that light this patch most (chosen twice a second), told to the shader every
        /// frame: where each is, how far it reaches, its light, and a spotlight's cone. Only by night: by day the sun's
        /// light is all that shows on smoke, and a lamp the game leaves on in daylight should not.
        /// </summary>
        void TuneScene()
        {
            float night = 1f - Mathf.Clamp01(sunL.y * 6f + 0.3f);
            if (Time.unscaledTime - sceneChosen > 0.5f)
            {
                sceneChosen = Time.unscaledTime;
                for (int n = 0; n < sceneLit.Length; n++) sceneLit[n] = null;
                if (night > 0.01f && !space)
                {
                    float[] best = new float[sceneLit.Length];
                    foreach (Light l in Air.SceneLights)
                    {
                        if (l == null) continue;
                        Vector3 at = frame.ToLocal((Vector3d)l.transform.position);
                        // (how far it is from the smoke's box, against how far it reaches)
                        float dx = Mathf.Max(0f, Mathf.Max(bx0 - at.x, at.x - bx1)), dy = Mathf.Max(0f, Mathf.Max(by0 - at.y, at.y - by1)), dz = Mathf.Max(0f, Mathf.Max(bz0 - at.z, at.z - bz1));
                        float reach = l.range * l.range, away = dx * dx + dy * dy + dz * dz;
                        if (away >= reach) continue;
                        float worth = l.intensity * (1f - away / reach);
                        for (int n = 0; n < best.Length; n++)
                        {
                            if (worth <= best[n]) continue;
                            for (int m = best.Length - 1; m > n; m--) { best[m] = best[m - 1]; sceneLit[m] = sceneLit[m - 1]; }
                            best[n] = worth; sceneLit[n] = l;
                            break;
                        }
                    }
                }
#if DEV
                // (development: say in the log when the lamps chosen for a pad's smoke change, and their worth: a lamp coming in or
                // going out changes the smoke's light at once)
                bool changed = false;
                for (int n = 0; n < sceneLit.Length; n++) if (sceneLit[n] != sceneWas[n] && System.Array.IndexOf(sceneWas, sceneLit[n]) < 0) changed = true;
                if (changed && trenches.Count > 0)
                {
                    var said = new System.Text.StringBuilder("[VolumetricExplosions] (dev) a pad's scene lamps at " + Time.time.ToString("F2") + " s:");
                    for (int n = 0; n < sceneLit.Length; n++)
                    {
                        Light l = sceneLit[n];
                        if (l == null) { said.Append(" none;"); continue; }
                        Vector3 at = frame.ToLocal((Vector3d)l.transform.position);
                        float dx = Mathf.Max(0f, Mathf.Max(bx0 - at.x, at.x - bx1)), dy = Mathf.Max(0f, Mathf.Max(by0 - at.y, at.y - by1)), dz = Mathf.Max(0f, Mathf.Max(bz0 - at.z, at.z - bz1));
                        said.Append(' ').Append(l.transform.parent != null ? l.transform.parent.name + "/" : "").Append(l.name).Append(" (").Append((l.intensity * (1f - (dx * dx + dy * dy + dz * dz) / (l.range * l.range))).ToString("F2")).Append(");");
                    }
                    Debug.Log(said.ToString());
                }
                for (int n = 0; n < sceneLit.Length; n++) sceneWas[n] = sceneLit[n];
#endif
            }
            // (shaded by the billows and stopped by the smoke between, since 2026-11-20: see SceneStops)
            boxMaterial.SetVector(sceneShadeNote, new Vector4(Settings.TrySceneStops >= 0f ? Settings.TrySceneStops : SceneStops, Settings.TrySceneScatter >= 0f ? Settings.TrySceneScatter : SceneScatter,
                Settings.TrySceneReach >= 0f ? Settings.TrySceneReach : SceneReach, Settings.TrySceneRelief >= 0f ? Settings.TrySceneRelief : SceneRelief));
            for (int n = 0; n < sceneLit.Length; n++)
            {
                Light l = sceneLit[n];
                if (l == null || !l.isActiveAndEnabled || night <= 0.01f || Settings.TestSceneCone == 2f)
                {
                    boxMaterial.SetVector(sceneAt[n], Vector4.zero);
                    continue;
                }
                Vector3 at = ToGrid(frame.ToLocal((Vector3d)l.transform.position)) - slid, dir = ToGrid(frame.DirToLocal((Vector3d)l.transform.forward));
                Color c = l.color.linear * (0.5f * l.intensity * night);
                boxMaterial.SetVector(sceneAt[n], new Vector4(at.x, at.y, at.z, l.range * l.range));
                boxMaterial.SetVector(sceneTint[n], new Vector4(c.r, c.g, c.b, l.type == LightType.Spot && Settings.TestSceneCone != 1f ? Mathf.Cos(0.5f * l.spotAngle * Mathf.Deg2Rad) : -2f));
                boxMaterial.SetVector(sceneDir[n], new Vector4(dir.x, dir.y, dir.z, 0f));
            }
        }

        /// <summary>Whether a lamp is the light of a fire burning in one place: steady (a fire's, not a blast's flash), not sliding, not climbing.</summary>
        bool Stands(int n) => n >= 0 && lamps[n].steady && lamps[n].vx * lamps[n].vx + lamps[n].vy * lamps[n].vy + lamps[n].vz * lamps[n].vz < 0.25f && Mathf.Abs(lamps[n].climb) < 0.5f;

        /// <summary>Where the fire a slot of the smoke's light holds is and the square of its size, as the shader is told it: in the grid's axes, and in the box as it stood when its grid was made.</summary>
        Vector4 SlotLamp(int s)
        {
            if (!(slotLevel[s] > 0f)) return Vector4.zero;
            Vector4 l = slotAt[s];
            Vector3 at = ToGrid(new Vector3(l.x, l.y, l.z)) - slid;
            return new Vector4(at.x, at.y, at.z, l.w * l.w);
        }

        /// <summary>(Since 2026-11-20.) The line a slot's lamp gives its light from all along, in the grid's axes (see Lamp): nought for a
        /// point, and for every lamp with Settings.TestLampLine 1, as until then.</summary>
        Vector4 SlotLine(int s)
        {
            if (!(slotLevel[s] > 0f) || Settings.TestLampLine == 1f) return Vector4.zero;
            Vector3 line = ToGrid(slotLine[s]);
            return new Vector4(line.x, line.y, line.z, 0f);
        }
        static readonly int[] lampLineNotes = { Shader.PropertyToID("_VolLampLineA"), Shader.PropertyToID("_VolLampLineB"), Shader.PropertyToID("_VolLampLineC") };

        // ---- the fires' light on the smoke: three slots, each keeping to its fire (see SmokeLamps)
        // (which lamp each slot follows, by its seed, which no other lamp of the patch has (-1: none); which lamp in the list that is
        // this frame (-1: none, or gone); how far the slot is faded in, 0 to 1; and where its fire was last, x y z and its reach, how
        // strong on the smoke and whether it stands, for fading out where it was once its fire has gone)
        readonly float[] slotFollows = { -1f, -1f, -1f }, slotLevel = new float[3], slotPower = new float[3];
        readonly int[] slotHeld = { -1, -1, -1 };
        readonly Vector4[] slotAt = new Vector4[3];
        readonly Vector3[] slotLine = new Vector3[3];      // (and the line its light comes from all along, for a lamp that is one: see Lamp)
        readonly bool[] slotStands = new bool[3];
        int slotChanges, slotFills;          // (how many times since the patch began a slot has gone over from one fire to another, and taken one when it had none: Air.FireLights)

        /// <summary>How strong a lamp is without its flicker and its puffs: as Lamps has it before those (a fire's light dying down at the end, a flash's dying away).</summary>
        float Unflickered(int n)
        {
            float left = lamps[n].life > 0f ? 1f - lamps[n].age / lamps[n].life : 1f;
            if (lamps[n].pulse > 0f) return lamps[n].peak * NukePulse(lamps[n].age, lamps[n].pulse, left);
            return lamps[n].steady ? lamps[n].peak * Mathf.Min(1f, left * 2.8f) : lamps[n].peak * left * left;
        }

        /// <summary>
        /// How strong a lamp's light is on the smoke: as it is on the ground, but for a fire's slow puffs, which on the smoke are kept
        /// to Settings.FireSmokePuff of their swing, from its top down. (Through 2026-11-02 the smoke had the whole of it, 0.6 to 1.1
        /// of the fire's strength about once a second for a pool twelve metres across; and the fire's light on the smoke counts for
        /// eight times the sun, so that the smoke round a big pool fire went from light orange to grey and back, again and again,
        /// the owner's "turns light orange then back to grey". The ground and the wreck have the whole puff still: there the light is
        /// the game's own, a fraction of the sun's, and the puff is what makes the fire's light seem to breathe.)
        /// </summary>
        float OnSmoke(int n)
        {
            // (the fires that puff, as Lamps has them: a fire's steady light, not an engine's or a burning thing's quiet one)
            if (!(lamps[n].steady && !lamps[n].quiet && Settings.TestFireLight != 1f)) return lamps[n].power;
            float keep = Mathf.Clamp01(Settings.FireSmokePuff);
            return keep * lamps[n].power + (1f - keep) * 1.1f * Unflickered(n);
        }

        /// <summary>Whether a slot of the smoke's light follows the lamp with this seed.</summary>
        bool Followed(float seed) => slotFollows[0] == seed || slotFollows[1] == seed || slotFollows[2] == seed;

        /// <summary>
        /// How much stronger a fire's light is made as the sun goes, so many times at night (2.5 for its light on the ground and on
        /// the smoke), by the daylight here after the weather's clouds: the game's lights are not reckoned in real amounts, and the
        /// eye opens to what it sees. Settings.TestFireLight 1: as strong by night as by day; 2: the sky's light under the clouds
        /// left out of the daylight. (Moved here from the fires' lights on the ground in SiteBlasts, 2026-11-19, unchanged.)
        /// </summary>
        internal float FireGain(float atNight)
        {
            if (Settings.TestFireLight == 1f) return 1f;
            float skylight = Settings.TestFireLight == 2f ? 0f : 0.3f * sunHidden * sunClear;
            float daylight = Mathf.Sqrt(Mathf.Max(0f, 0.2126f * sunR + 0.7152f * sunG + 0.0722f * sunB + skylight));
            return Mathf.Lerp(atNight, 1f, Mathf.Clamp01(daylight * 1.6f));
        }

        /// <summary>
        /// Which of a patch's fires light its smoke (the shader has three: _VolLampA to C), kept from one frame to the next as the
        /// lights on the ground are (see the end of Lamps): each of the three slots keeps to its fire, by the lamp's seed, until that
        /// fire is out or a fire that has no slot is more than Settings.FireSlotOutdone times as strong, reckoned without the flicker
        /// (see Unflickered); only the slot whose fire is weakest goes over, and it fades out where it is over Settings.FireSlotFade
        /// seconds first, then in again on the new fire. But a blast's flash, not a fire's steady light, takes it at once, whole: a flash
        /// is over in less than the fading would take, as for the lights on the ground. And where its lamp has gone and a new one is
        /// lit in the same place (an engine's or a burning thing's light is lit afresh whenever its place in the list was taken, see
        /// VentLamp; a pool's carries on as the pool grows, see AddFire), the slot keeps to it unfaded: it is the same fire.
        /// (Until 2026-11-03 the three were whichever three were strongest that frame, by their flickering strength. A big crash's
        /// fire by day leaves four or five: the blast's flash, its pool, and up to three patches of spilt fuel round about, the three
        /// near enough as strong as one another (seen in Air.FireLights: 1.90, 0.98, 1.09, 1.09), so that the third slot went from
        /// one patch to another several times a second, and the smoke round the one left out went from orange to grey in a frame.)
        /// </summary>
        void SmokeLamps(float dt)
        {
            if (Settings.TestFireSlots == 1f)
            {
                // (as until 2026-11-03: the three strongest this frame, by their flickering strength, whole at once)
                int first = -1, second = -1, third = -1;
                for (int n = 0; n < lampCount; n++)
                {
                    float power = lamps[n].power;
                    if (first < 0 || power > lamps[first].power) { third = second; second = first; first = n; }
                    else if (second < 0 || power > lamps[second].power) { third = second; second = n; }
                    else if (third < 0 || power > lamps[third].power) third = n;
                }
                for (int s = 0; s < 3; s++)
                {
                    int n = s == 0 ? first : s == 1 ? second : third;
                    slotHeld[s] = n;
                    slotFollows[s] = n >= 0 ? lamps[n].seed : -1f;
                    slotLevel[s] = n >= 0 ? 1f : 0f;
                    slotPower[s] = n >= 0 ? lamps[n].power : 0f;
                    slotStands[s] = Stands(n);
                    if (n >= 0) { slotAt[s] = new Vector4(lamps[n].x, lamps[n].y, lamps[n].z, lamps[n].r); slotLine[s] = new Vector3(lamps[n].lx, lamps[n].ly, lamps[n].lz); }
                }
                return;
            }
            float fade = Mathf.Max(0.01f, Settings.FireSlotFade), outdone = Mathf.Max(1f, Settings.FireSlotOutdone);
            // Where each slot's fire is in the list this frame (lamps are taken out of it as they go out, and the last put in their place).
            for (int s = 0; s < 3; s++)
            {
                int held = -1;
                if (slotFollows[s] >= 0f)
                    for (int n = 0; n < lampCount; n++) if (lamps[n].seed == slotFollows[s]) { held = n; break; }
                if (slotFollows[s] >= 0f && (held < 0 || lamps[held].steady))
                {
                    // (The same fire lit afresh: a fire's lamp that no slot has, within half its reach of where the slot's fire is, and
                    // stronger than that is (or that gone), is taken over at once, unfaded. An engine's or a burning thing's light is lit
                    // anew whenever its place in the list has been taken, the old one dying away beside it within a second; faded out
                    // and in again, the light on its smoke dipped each time. Not a blast's flash, which has its own way in, below.)
                    Vector4 was = slotAt[s];
                    float kept = held >= 0 ? Unflickered(held) : 0f;
                    for (int n = 0; n < lampCount; n++)
                    {
                        if (n == held || !lamps[n].steady || Followed(lamps[n].seed)) continue;
                        float dx = lamps[n].x - was.x, dy = lamps[n].y - was.y, dz = lamps[n].z - was.z, near = 0.5f * Mathf.Max(lamps[n].r, was.w);
                        if (dx * dx + dy * dy + dz * dz >= near * near) continue;
                        float strength = Unflickered(n);
                        // (and on a tie the younger: the lamp kept up is lit afresh each frame, the one left behind ages, and the two are
                        // as strong as each other to the float, from the same throttle and the same sun, for their first 0.39 s; with
                        // only "stronger", the slot kept to the one dying away while the fresh one took another: see OwnLamp)
                        if (strength > kept || held >= 0 && strength >= kept && lamps[n].age < lamps[held].age) { held = n; kept = strength; }
                    }
                    if (held >= 0) slotFollows[s] = lamps[held].seed;
                    // (and one whose light had all but gone with its fire is free at once: there is nothing to fade)
                    else if (slotPower[s] * slotLevel[s] < 0.02f) { slotFollows[s] = -1f; slotLevel[s] = 0f; slotPower[s] = 0f; slotStands[s] = false; }
                }
                slotHeld[s] = held;
            }
            // The strongest fire that has no slot; and the slot it would take: one with none, or else the one whose fire is weakest
            // (one whose fire has gone, and is fading out where it was, weaker than any).
            // (Never a second light of the same engine or burning thing, the same owner, as a slot's: two slots on one fire light its
            // smoke twice over. OwnLamp keeps such a fire to one lamp, so this is belt and braces. Only the same owner: fires that
            // merely stand close together, the engines of a cluster or a wreck's burning bits a metre apart, are each a fire of their
            // own and each may have a slot. Owner nought, a blast's or a pool's or spilt fuel's, is never held back here.)
            int best = -1;
            float bestStrength = 0f;
            for (int n = 0; n < lampCount; n++)
            {
                if (Followed(lamps[n].seed)) continue;
                if (lamps[n].steady && lamps[n].owner != 0)
                {
                    bool same = false;
                    for (int s = 0; s < 3 && !same; s++)
                        same = slotHeld[s] >= 0 && lamps[slotHeld[s]].owner == lamps[n].owner;
                    if (same) continue;
                }
                float strength = Unflickered(n);
                if (strength > bestStrength) { best = n; bestStrength = strength; }
            }
            int into = -1, leaving = -1;
            float intoStrength = float.MaxValue;
            for (int s = 0; s < 3; s++)
            {
                float strength = slotFollows[s] < 0f ? -1f : slotHeld[s] < 0 ? 0f : Unflickered(slotHeld[s]);
                if (strength < intoStrength) { into = s; intoStrength = strength; }
            }
            if (best >= 0 && into >= 0)
            {
                bool empty = slotFollows[into] < 0f, flash = !lamps[best].steady;
                if (empty || slotHeld[into] < 0 || bestStrength > outdone * intoStrength)
                {
                    if (empty || flash || slotLevel[into] <= 0f)
                    {
                        if (empty) slotFills++; else slotChanges++;
                        slotFollows[into] = lamps[best].seed;
                        slotHeld[into] = best;
                        if (flash) slotLevel[into] = 1f;
                    }
                    else leaving = into;
                }
            }
            // Each faded towards in or out, and where it holds a fire, that fire's place and strength now.
            for (int s = 0; s < 3; s++)
            {
                int held = slotHeld[s];
                slotLevel[s] = Mathf.MoveTowards(slotLevel[s], held >= 0 && s != leaving ? 1f : 0f, dt / fade);
                if (held >= 0)
                {
                    slotAt[s] = new Vector4(lamps[held].x, lamps[held].y, lamps[held].z, lamps[held].r);
                    slotLine[s] = new Vector3(lamps[held].lx, lamps[held].ly, lamps[held].lz);
                    slotPower[s] = OnSmoke(held);
                    slotStands[s] = Stands(held);
                }
                else if (slotLevel[s] <= 0f) { slotFollows[s] = -1f; slotPower[s] = 0f; slotStands[s] = false; }
            }
        }

#if DEV
        /// <summary>(Which fire each slot of the smoke's light follows, how far faded in, and how often they have changed: see SmokeLamps.)</summary>
        string SlotsSaid()
        {
            var say = new System.Text.StringBuilder("; on the smoke:");
            for (int s = 0; s < 3; s++)
            {
                say.Append(" [slot ").Append(s).Append(": ");
                if (slotFollows[s] < 0f) say.Append("none");
                else say.Append(slotHeld[s] >= 0 ? "lamp #" + slotHeld[s] : "gone").Append(" seed ").Append(slotFollows[s].ToString("F2"));
                say.Append(", weight ").Append(slotLevel[s].ToString("F2")).Append(", sends ").Append((0.25f * slotPower[s] * slotLevel[s]).ToString("F2"))
                   .Append(slotStands[s] && slotLevel[s] > 0.5f ? ", standing" : "").Append("]");
            }
            say.Append(" ").Append(slotChanges).Append(" changes of fire, ").Append(slotFills).Append(" taken up, since the patch began");
            return say.ToString();
        }
#endif

        /// <summary>Whether this site's smoke is to be drawn at half size just now, into its own small picture (see Air.Halves: the way it was done before Layers).</summary>
        public bool Halved => halved && !Air.Layered && box != null && boxRenderer.enabled;
        /// <summary>Whether this site has smoke to draw as a volume (a grid has been made for it), and where the middle of its box is.</summary>
        public bool Shown => box != null && boxRenderer.enabled;
        /// <summary>(How many patches with smoke are nearer the camera than this one, as the air last ranked them: see Relight.)</summary>
        public int GridRank;
        /// <summary>
        /// (Since 2026-11-09.) Whether fire burns in the open in this patch, in sight and over a thirtieth of the screen. The nearest
        /// such patch to the camera (NearestFlame, as the air last ranked them) has a new grid as often as one can be made: see Relight.
        /// </summary>
        public bool FlameSeen => Burning && !cloudy && !OutOfSight && Covering >= 0.03f;
        public bool NearestFlame;
        // (And where the game draws more than a hundred frames a second, every second frame: evenly, fifty and more a second. Told
        // from the frames' length over the last ten or so, and not changed back until they are a fifth longer or shorter again.)
        static bool gridsEveryOther;
        static float frameLength = 0.02f;
        int gridFrame = -10;                       // (the frame this patch's last grid was begun in)
        bool FlameHeld => NearestFlame && gridsEveryOther && Time.frameCount - gridFrame < 2;

        /// <summary>(Once a frame, from the air: how long the frames are, for NearestFlame's grids.)</summary>
        public static void FramePace()
        {
            frameLength = Mathf.Lerp(frameLength, Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.1f), 0.1f);
            if (frameLength < 0.009f) gridsEveryOther = true; else if (frameLength > 0.011f) gridsEveryOther = false;
        }
#if DEV
        /// <summary>(Development build: every patch given a new grid every frame, whatever its distance, rank or kind.)</summary>
        public static bool TestGridEveryFrame;
        /// <summary>(Development build: that only for the patch nearest the camera.)</summary>
        public static bool TestGridNearOnly;
#endif
        float awayNow;
        public float AwayNow => awayNow;
        public bool SunUp => sunUp;
        public Vector3 BoxCentre => box.transform.position;
        /// <summary>The point of the patch's box nearest a place: the place itself, inside the box. (For the turn the sheet the smoke is put on the screen by takes, see Layers.Frame.)</summary>
        public Vector3 BoxNearest(Vector3 place)
        {
            Vector3 inBox = box.transform.InverseTransformPoint(place);
            return box.transform.TransformPoint(new Vector3(Mathf.Clamp(inBox.x, -0.5f, 0.5f), Mathf.Clamp(inBox.y, -0.5f, 0.5f), Mathf.Clamp(inBox.z, -0.5f, 0.5f)));
        }
        public Material Marching => boxMaterial;

        Material motionMaterial;
#if DEV
        public string FollowSays => "going along at " + shownDrift.magnitude.ToString("F2") + " m/s (slowing by " + shownSlows.ToString("F2") + " a second), its grid's speeds scaled by " + shownFastest.ToString("F1") + " m/s, " + (time - shownTime).ToString("F3") + " s since its grid, a frame of " + Time.deltaTime.ToString("F4") + " s";
#endif

        /// <summary>
        /// What writes where this patch's smoke is going into the game's picture of motion (Layers.ForCamera;
        /// tools/shaderpack/motion.glsl), set for this frame: where the patch's smoke is kept (its slot in the atlas, or the
        /// ships' picture), how far the patch as a whole has gone since the last frame, what its grid's numbers of the
        /// air's own motion mean, and what takes a place in the scene to its place on the picture, now and a frame ago.
        ///
        /// How far it has gone: as far as what it is fixed to has moved in the scene (the ground, which the game moves
        /// about under a craft that flies fast, or the ship a patch of flame rides with), and for smoke its own drift
        /// besides. A flame's gas streams through its patch far faster than can be followed: its patch is followed, not its gas.
        /// </summary>
        public Material Follows(Texture smokeKept, Texture depthKept, Vector4 slot, Matrix4x4 now, Matrix4x4 before, float dt)
        {
            if (Assets.Motion == null || box == null || boxMaterial == null || flow == null) return null;
            if (motionMaterial == null) motionMaterial = new Material(Assets.Motion) { renderQueue = 3000 };
            Transform b = box.transform;
            Vector3 fixedTo = b.parent != null ? b.parent.position : b.position;
            if (Time.frameCount != followFrame)
            {
                followMoved = followFrame == Time.frameCount - 1 ? fixedTo - followWas : Vector3.zero;
                // (a jump is no motion: the scene begun afresh, or the patch put elsewhere)
                if (followMoved.sqrMagnitude > 200f * 200f) followMoved = Vector3.zero;
                followWas = fixedTo; followFrame = Time.frameCount;
            }
            Vector3 gone = followMoved;
            if (!riding)
            {
                // (as the box itself is carried on between grids: TuneVolume)
                float since = Settings.TestSmoke == 1f ? 0f : Mathf.Clamp(time - shownTime, 0f, 0.3f);
                gone += (b.parent != null ? b.parent.TransformVector(FromGrid(shownDrift)) : FromGrid(shownDrift)) * (Mathf.Exp(-shownSlows * since) * dt);
            }
            motionMaterial.SetTexture("_VolAtlas", smokeKept);
            motionMaterial.SetTexture("_VolAtlasDepth", depthKept);
            motionMaterial.SetTexture("_Flow", flow);
            motionMaterial.SetVector("_VolSlot", slot);
            motionMaterial.SetVector("_MotGoes", new Vector4(gone.x, gone.y, gone.z, dt));
            motionMaterial.SetVector("_MotFlow", new Vector4(riding ? 0f : 2f * shownFastest, Settings.FollowFrom, Settings.FollowLeast, 0f));
            motionMaterial.SetVector("_MotAxisX", b.right);
            motionMaterial.SetVector("_MotAxisY", b.up);
            motionMaterial.SetVector("_MotAxisZ", b.forward);
            motionMaterial.SetVector("_MotNowX", now.GetRow(0));
            motionMaterial.SetVector("_MotNowY", now.GetRow(1));
            motionMaterial.SetVector("_MotNowW", now.GetRow(3));
            motionMaterial.SetVector("_MotWasX", before.GetRow(0));
            motionMaterial.SetVector("_MotWasY", before.GetRow(1));
            motionMaterial.SetVector("_MotWasW", before.GetRow(3));
            return motionMaterial;
        }
        Vector3 followWas, followMoved;
        int followFrame = -10;
        public Matrix4x4 BoxMatrix => box.transform.localToWorldMatrix;
        public float Away => camL.magnitude;

        static readonly int drawnNote = Shader.PropertyToID("_VolDrawn");

        /// <summary>
        /// Whether any of this cloud's box lies in the stretch of distances a camera draws. (The game draws the
        /// flight with two cameras, one for what is within 400 m and one for what is beyond: a cloud is nearly
        /// always wholly in the range of one of them, and the other then has nothing of it to draw. The shader
        /// keeps to the same stretch, ray by ray; this only tells beforehand when no ray will find anything.)
        /// </summary>
        public bool Within(Camera camera)
        {
            Matrix4x4 m = camera.worldToCameraMatrix * box.transform.localToWorldMatrix;
            float least = float.MaxValue, most = float.MinValue;
            for (int corner = 0; corner < 8; corner++)
            {
                // (how far ahead of the camera this corner is: a camera looks along its own z, backwards)
                float ahead = -(m.m20 * ((corner & 1) - 0.5f) + m.m21 * (((corner >> 1) & 1) - 0.5f) + m.m22 * ((corner >> 2) - 0.5f) + m.m23);
                if (ahead < least) least = ahead;
                if (ahead > most) most = ahead;
            }
            // (with a little to spare, so that a rounding error never leaves out a cloud the shader would have drawn a sliver of)
            return most > camera.nearClipPlane * 0.99f - 0.5f && least < camera.farClipPlane * 1.01f + 0.5f;
        }

        /// <summary>Tell the shader that puts the small picture on the screen whether one was drawn for the camera about to draw.</summary>
        public void DrawnFor(bool drawn)
        {
            if (shownMaterial != null) shownMaterial.SetVector(drawnNote, new Vector4(drawn ? 1f : 0f, 0f, 0f, 0f));
        }

        /// <summary>The small picture this site's smoke is drawn into, so many pixels each way.</summary>
        public RenderTexture Small(int width, int height)
        {
            if (small != null && small.width == width && small.height == height) return small;
            if (small != null) { small.Release(); UnityEngine.Object.Destroy(small); }
            // (sixteen bits a colour where the card can: fire is far brighter than white, and thin smoke far fainter than one part in 255)
            RenderTextureFormat kind = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf) ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
            small = new RenderTexture(width, height, 0, kind) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "VolumetricExplosions smoke" };
            shownMaterial.SetTexture("_VolHalf", small);
            return small;
        }

        /// <summary>How far from the camera the farthest corner of the cloud is.</summary>
        public float Farthest => camL.magnitude + 0.5f * Mathf.Sqrt((bx1 - bx0) * (bx1 - bx0) + (by1 - by0) * (by1 - by0) + (bz1 - bz0) * (bz1 - bz0));

        Part ridesPart;
        bool ridesLooked;

        public void Place()
        {
            frame.Apply(t);
            // (a patch that goes along with its ship is drawn where that ship is drawn, and one kept beside the ship flown in space
            // where the ship flown is: see Riders. The ship is looked up through the part it rides, which outlasts the ship it was
            // in when a craft splits or docks)
            if (riding)
            {
                if (!ridesLooked && frame.rides != null) { ridesLooked = true; ridesPart = frame.rides.GetComponent<Part>(); }
                Riders.Carry(t, ridesPart != null ? ridesPart.vessel : null);
            }
            else if (space) Riders.Along(t);
        }
#if DEV
        public Vector3 RootAt => t != null ? t.position : Vector3.zero;
        public Vector3 Local(Vector3d world) { frame.Refresh(); return frame.ToLocal(world); }
        public Vector3d World(Vector3 local) { frame.Refresh(); return frame.ToWorld(local); }
        /// <summary>(Where this patch's smoke is on the whole: the middle of its smoke weighed by how much there is, in the patch's own axes, and how widely it is spread each way.)</summary>
        public Vector3 Middle(out Vector3 spread)
        {
            double m = 0, x = 0, y = 0, z = 0, xx = 0, yy = 0, zz = 0;
            for (int i = 0; i < count; i++)
            {
                if (p[i].life < 0f || p[i].mass <= 0f || (p[i].flags & Ballistic) != 0) continue;
                double w = p[i].mass;
                m += w; x += w * p[i].x; y += w * p[i].y; z += w * p[i].z;
                xx += w * p[i].x * p[i].x; yy += w * p[i].y * p[i].y; zz += w * p[i].z * p[i].z;
            }
            if (m <= 0) { spread = Vector3.zero; return 0.5f * new Vector3(bx0 + bx1, by0 + by1, bz0 + bz1); }
            x /= m; y /= m; z /= m;
            spread = new Vector3((float)Math.Sqrt(Math.Max(xx / m - x * x, 0)), (float)Math.Sqrt(Math.Max(yy / m - y * y, 0)), (float)Math.Sqrt(Math.Max(zz / m - z * z, 0)));
            return new Vector3((float)x, (float)y, (float)z);
        }
        /// <summary>(The same, as text, with the middle's height above the sea.)</summary>
        public string MiddleNow()
        {
            Vector3 middle = Middle(out Vector3 spread);
            double sea = body.GetAltitude(World(middle));
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "middle {0:F1} {1:F1} {2:F1} spread {3:F1} {4:F1} {5:F1} sea {6:F1} riding {7} count {8}",
                                 middle.x, middle.y, middle.z, spread.x, spread.y, spread.z, sea, riding ? 1 : 0, count);
        }
        public Vector3 RootPosition => t.position;
        /// <summary>
        /// (Development build, 2026-11-19: every bit that burns just now, in the first patch's axes, a line each, with what tells which
        /// code laid it: a blast's burning pieces' trails (drag 5, kloss 4, turb 0.8), the flame at their heads (turb 0.5, life about a
        /// tenth of a second), a fire on the ground's (turb 1.4), the fireball's own, another mod's trails (see Trails).)
        /// </summary>
        public void FiresSaid(System.Text.StringBuilder say, int n, Site first, bool all = false)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            Vector3 home = this == first ? Vector3.zero : first.Local(World(Vector3.zero));
            say.Append(string.Format(inv, "# site {0}: {1} bits, its own origin at {2:F0} {3:F0} {4:F0}, box {5:F0}..{6:F0} {7:F0}..{8:F0} {9:F0}..{10:F0}, clock {11:F2}, last blast {12:F2}, riding {13}, space {14}\n",
                n, count, home.x, home.y, home.z, bx0, bx1, by0, by1, bz0, bz1, time, lastBlast, riding ? 1 : 0, space ? 1 : 0));
            for (int i = 0; i < count; i++)
            {
                ref P o = ref p[i];
                if (o.life < 0f || !all && (o.flame <= 0f || o.heat < 0.1f)) continue;
                Vector3 at = this == first ? new Vector3(o.x, o.y, o.z) : first.Local(World(new Vector3(o.x, o.y, o.z)));
                say.Append(string.Format(inv, "{0} {1:F1} {2:F1} {3:F1} r {4:F2} heat {5:F2} cool {6:F2} age {7:F2} life {8:F2} flame {9:F2} kind {10} flags {11} v {12:F1} {13:F1} {14:F1} k {15:F1} {16:F1} {17:F1} rise {18:F2} turb {19:F2} grow {20:F2} drag {21:F1} kloss {22:F1} tint {23} mass {24:F2}\n",
                    n, at.x, at.y, at.z, o.r, o.heat, o.cool, o.age, o.life, o.flame, o.kind, o.flags, o.vx, o.vy, o.vz, o.kx, o.ky, o.kz, o.rise, o.turb, o.grow, o.drag, o.kloss, o.tint, o.mass));
            }
        }
        /// <summary>(Whether the root draws a place where the frame says it is: the same place by both reckonings, and how far apart they come out.)</summary>
        public string Handed()
        {
            frame.Refresh(); frame.Apply(t);
            var at = new Vector3(10f, 0f, 0f);
            Vector3 drawn = t.TransformPoint(at), meant = (Vector3)frame.ToWorld(at);
            return "a place 10 m along the patch's first axis is drawn " + (drawn - meant).magnitude.ToString("F2") + " m from where the frame has it; the root's own right is " + Vector3.Dot(t.right, (Vector3)frame.east).ToString("F2") + " along the frame's 'east'";
        }
#endif
        /// <summary>Where the patch's frame is just now, in the world (the warm-up finds its own patches by it).</summary>
        public Vector3d FrameOrigin { get { frame.Refresh(); return frame.origin; } }

        /// <summary>
        /// Whether a new explosion belongs in this patch of air: one that goes off inside the box round its smoke, or within some tens
        /// of metres of it (twenty and one and a half of its own fireball's radius; eight, where the patch is already over 220 m
        /// wide); and once the patch has a grid, by where its smoke is on the whole, not by the box round every bit of it. (Until 2026-11-16, and still for a small one, for `anyNear`, and with TestTakes 1: anywhere within 160 m of a ball
        /// round that box. A patch's grid has as many cells whatever it holds: in a crash, where pieces come down and go up for
        /// seconds over hundreds of metres, every blast joined the first one's patch, whose grid was then 400 m by 250 m by 500 m,
        /// its cells 6 m by 4 m by 8 m and nothing in it drawn finer than 8.5 m: the wreck's fire and smoke were cotton wool for as
        /// long as the crash lasted. A blast further off now has a patch of its own, see Air.SiteFor.)
        /// </summary>
        public bool Takes(Plan plan, bool anyNear = false)
        {
            if (plan.body != body || plan.space != space || leaving || riding) return false;
            if (nuke != null) return false;      // (a nuclear explosion's patches are its own: see SiteNuke.cs)
            frame.Refresh();
            Vector3 at = frame.ToLocal(plan.world);
            if (at.sqrMagnitude >= 4000f * 4000f) return false;
            if (anyNear || plan.small || plan.radius < 3f || Settings.TestTakes == 1f)
            {
                float mx = (bx0 + bx1) * 0.5f, my = (by0 + by1) * 0.5f, mz = (bz0 + bz1) * 0.5f;
                float reach = 0.5f * Mathf.Sqrt((bx1 - bx0) * (bx1 - bx0) + (by1 - by0) * (by1 - by0) + (bz1 - bz0) * (bz1 - bz0)) + 160f;
                float dx = at.x - mx, dy = at.y - my, dz = at.z - mz;
                return dx * dx + dy * dy + dz * dz < reach * reach;
            }
            float m = 20f + 1.5f * plan.radius;
            // (by where its smoke is on the whole, where a grid has been made of it: within twice its spread each way of its middle
            // and that margin; the box round every bit of it is stretched by whatever has strayed)
            if (coreKnown)
                return Mathf.Abs(at.x - coreAt.x) < 2f * coreSpread.x + m && Mathf.Abs(at.y - coreAt.y) < 2f * coreSpread.y + m && Mathf.Abs(at.z - coreAt.z) < 2f * coreSpread.z + m;
            if (Mathf.Max(bx1 - bx0, bz1 - bz0) > 220f) m = Mathf.Min(m, 8f);
            return at.x > bx0 - m && at.x < bx1 + m && at.y > by0 - m && at.y < by1 + m && at.z > bz0 - m && at.z < bz1 + m;
        }
#if DEV
        /// <summary>(Development build, 2026-11-16: what stretches a patch's grid. Its bits on the grid counted by how far along the ground they lie
        /// from its smoke's middle (under 40 m, to 80, to 160, beyond), each count split into flame alone, smoke that still burns, smoke,
        /// and bits thrown on their own paths; then those drawn by themselves; and the middle and spread.)</summary>
        internal string Strewn()
        {
            var n = new int[4, 4];
            int loose = 0, farN = 0, nearN = 0, farVent = 0;
            float farAge = 0f, farLife = 0f, farR = 0f, farY = 0f, farMass = 0f, farSpeed = 0f, nearAge = 0f, nearR = 0f, nearY = 0f, nearMass = 0f;
            string farWords;
            for (int i = 0; i < count; i++)
            {
                ref P q = ref p[i];
                if (q.life < 0f) continue;
                if (q.kind == Loose) { loose++; continue; }
                float dx = q.x - coreAt.x, dz = q.z - coreAt.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                int ring = d < 40f ? 0 : d < 80f ? 1 : d < 160f ? 2 : 3;
                int kind = (q.flags & Ballistic) != 0 ? 3 : q.mass <= 0f ? 0 : q.heat > 0.3f ? 1 : 2;
                n[ring, kind]++;
                if (ring >= 2 && kind == 2) { farN++; farAge += q.age; farLife += q.life; farR += q.r; farY += q.y; farMass += q.mass; farSpeed += Mathf.Sqrt((q.vx + q.kx) * (q.vx + q.kx) + (q.vy + q.ky) * (q.vy + q.ky) + (q.vz + q.kz) * (q.vz + q.kz)); if ((q.flags & Exhausted) != 0) farVent++; }
                if (ring < 2 && kind == 2) { nearN++; nearAge += q.age; nearR += q.r; nearY += q.y; nearMass += q.mass; }
            }
            farWords = farN == 0 ? "" : "; the smoke beyond 80 m: age " + (farAge / farN).ToString("F1") + " of " + (farLife / farN).ToString("F1") + " s, radius " + (farR / farN).ToString("F1") + " m, height " + (farY / farN).ToString("F0") + ", mass " + (farMass / farN).ToString("F1") + ", speed " + (farSpeed / farN).ToString("F1") + ", an engine's " + farVent
                + (nearN == 0 ? "" : "; nearer: age " + (nearAge / nearN).ToString("F1") + ", radius " + (nearR / nearN).ToString("F1") + ", height " + (nearY / nearN).ToString("F0") + ", mass " + (nearMass / nearN).ToString("F1"));
            string said = count + " bits (" + Role() + "), middle " + coreAt.ToString("F0") + " spread " + coreSpread.ToString("F0") + (coreKnown ? "" : " (not known)") + "; flame/burning smoke/smoke/thrown";
            string[] rings = { " under 40 m ", "; to 80 m ", "; to 160 m ", "; beyond " };
            for (int r = 0; r < 4; r++) said += rings[r] + n[r, 0] + "/" + n[r, 1] + "/" + n[r, 2] + "/" + n[r, 3];
            return said + "; drawn by themselves " + loose + farWords + "; " + fireCount + " fires at " + FiresAt();
        }
        string FiresAt()
        {
            string s = "";
            for (int k = 0; k < fireCount; k++) s += (k > 0 ? ", " : "") + Mathf.Sqrt((fires[k].x - coreAt.x) * (fires[k].x - coreAt.x) + (fires[k].z - coreAt.z) * (fires[k].z - coreAt.z)).ToString("F0") + " m (r " + fires[k].r.ToString("F1") + (fires[k].patch ? ", spilt" : "") + ")";
            return s;
        }
#endif
        // (where the patch's smoke is on the whole, as its last grid had it: its middle and its spread each way, in its own axes;
        // not for a grid that lies turned, an engine's trail's. See Takes.)
        Vector3 coreAt, coreSpread;
        bool coreKnown;

        /// <summary>For the development build: of every third smoke particle, how many lie inside something solid (the ground, a building, a part of a ship).</summary>
        public int Inside(out int tested)
        {
            tested = 0;
            int inside = 0;
            for (int i = 0; i < count; i += 3)
            {
                if (p[i].life < 0f || p[i].heat > 0.5f || p[i].mass <= 0f) continue;
                tested++;
                if (Physics.CheckSphere((Vector3)frame.ToWorld(new Vector3(p[i].x, p[i].y, p[i].z)), 0.05f, (1 << 15) | 1, QueryTriggerInteraction.Ignore)) inside++;
            }
            return inside;
        }

#if DEV
        /// <summary>(Development build, 2026-11-23: what this patch's light is made of this frame; see Air's trace after a long frame.)</summary>
        public string LightTrace()
        {
            var t = new System.Text.StringBuilder(Role());
            t.Append(" ").Append(count).Append(" puffs, ").Append(time.ToString("F2")).Append(" s old, shown ").Append(Shown);
            t.Append(", sun ").Append(sunR.ToString("F3")).Append(" ").Append(sunG.ToString("F3")).Append(" ").Append(sunB.ToString("F3"));
            t.Append(" (hidden ").Append(sunHidden.ToString("F2")).Append(", day ").Append(daylight.ToString("F2")).Append(", up ").Append(sunUp).Append(")");
            if (boxMaterial != null && boxMaterial.HasProperty("_VolSun") && boxMaterial.HasProperty(fireWasSizeNote))
            {
                t.Append(", drawn with sun ").Append(boxMaterial.GetVector("_VolSun").ToString("F3"));
                t.Append(", sun's-eye ").Append(boxMaterial.GetVector("_VolSunMapAlong").w.ToString("F0"));
                t.Append(", grid before ").Append(boxMaterial.GetVector(fireWasSizeNote).w.ToString("F2"));
            }
            t.Append(", step from ").Append(stepFrom.ToString("F2")).Append(" for ").Append(stepFor.ToString("F2")).Append(", was ok ").Append(wasOk);
            t.Append(", grid ").Append((time - shownTime).ToString("F2")).Append(" s old");
            if (shadeMaterial != null) t.Append(", ground shade ").Append(shadeMaterial.GetVector(shadowSun).w.ToString("F2")).Append(shade != null && shade.activeSelf ? " on" : " off");
            return t.ToString();
        }
#endif
        public string Describe() =>
            count + " particles, " + thermalCount + " thermals, " + lampCount + " lamps, " + fireCount + " fires, " + fragCount + " burning fragments, " + pieces.Count + " pieces (" + toBreak.Count + " parts still to break up), " + ballCount + " hull spheres, " + jetCount +
            " jets, air " + air.ToString("F3") + (vacuum ? " (vacuum)" : "") + (space ? " (space)" : "") + ", wind " + wind10.ToString("F1") + " m/s, ground " +
#if DEV
            DescribeGround() + (vented ? " [engine's smoke" + (turned ? ", grid turned" : "") + ", begun at " + ventFrom.ToString("F0") + ", fed " + Unfed.ToString("F1") + " s ago at " + fedSpeed.ToString("F0") + " m/s" + (leaving ? ", leaving" : "") + ", " + time.ToString("F1") + " s old]" : "") +
#else
            (hasGround ? "found" : "none") +
#endif
            (shownDrift.sqrMagnitude > 0f ? ", the box going along at " + shownDrift.magnitude.ToString("F0") + " m/s (" + slid.magnitude.ToString("F1") + " m since its grid)" : "") +
            // (for the development build: where the grid in use lies and where the camera is, in the site's own axes)
            ", grid " + gx0.ToString("F1") + " to " + (gx0 + G / gix).ToString("F1") + " east, " + gy0.ToString("F1") + " to " + (gy0 + G / giy).ToString("F1") + " up, " + gz0.ToString("F1") + " to " + (gz0 + G / giz).ToString("F1") + " north (cells " +
            (1f / gix).ToString("F2") + " by " + (1f / giy).ToString("F2") + " by " + (1f / giz).ToString("F2") + " m), every particle within " + bx0.ToString("F1") + " to " + bx1.ToString("F1") + ", " + by0.ToString("F1") + " to " + by1.ToString("F1") + ", " + bz0.ToString("F1") + " to " + bz1.ToString("F1") +
            ", camera at " + camL.x.ToString("F1") + ", " + camL.y.ToString("F1") + ", " + camL.z.ToString("F1") + ", nothing spread over less than " + leastReach.ToString("F2") + " m (particles " + spacing.ToString("F2") + " m apart)";

        // ================================================================== the surroundings

        /// <summary>
        /// The air at a place in the scene, against Kerbin's at sea level, as Look has it for the patch's middle: for an engine's
        /// smoke, which is laid where the nozzle is and not where the patch it is laid in began. (A trail's patch reaches two or
        /// three kilometres up. Laid by the air at its foot, its smoke at its top was as thick, as wide and as long-lasting as
        /// smoke laid there, and the next patch's, laid by the air at its own foot, was not: a step at every join, of up to a
        /// third high up, where the trail was thinner and narrower above the join than below it and was gone sooner.)
        /// </summary>
        float AirAt(Vector3d world)
        {
            if (!body.atmosphere) return 0f;
            // (the engines of one ship are a few metres apart: one answer does for all of them, this frame)
            double high = body.GetAltitude(world);
            if (Time.frameCount == airAtFrame && Math.Abs(high - airAtHigh) < 3.0) return airAtWas;
            double pressure = FlightGlobals.getStaticPressure(world, body);
            double density = pressure > 0 ? FlightGlobals.getAtmDensity(pressure, FlightGlobals.getExternalTemperature(world, body), body) : 0.0;
            airAtFrame = Time.frameCount; airAtHigh = high;
            return airAtWas = Mathf.Clamp((float)(density / 1.225), 0f, 8f);
        }
        int airAtFrame = -1;
        double airAtHigh;
        float airAtWas;

        /// <summary>The air, the gravity and the light here, looked up again every half second.</summary>
        void Look()
        {
            Vector3d here = frame.origin;
            double pressure = body.atmosphere ? FlightGlobals.getStaticPressure(here, body) : 0.0;
            double density = pressure > 0 ? FlightGlobals.getAtmDensity(pressure, FlightGlobals.getExternalTemperature(here, body), body) : 0.0;
            air = Mathf.Clamp((float)(density / 1.225), 0f, 8f);
            vacuum = air < 0.004f;
            grip = vacuum ? 0f : Mathf.Clamp(Mathf.Sqrt(air), 0.12f, 2.2f);
            gravity = (float)FlightGlobals.getGeeForceAtPosition(here, body).magnitude;
            sound = pressure > 0 && density > 0 ? Mathf.Clamp((float)body.GetSpeedOfSound(pressure, density), 80f, 900f) : 0f;
            calm = (0.35f + 0.18f * wind10) * Mathf.Min(1f, grip);

            Vector3d sunward = (Planetarium.fetch.Sun.position - here).normalized;
            sunL = frame.DirToLocal(sunward);
            // (high up, the sun is up for longer: it is reckoned over the patch's own horizon, see SunOverHorizon)
            float lifted = SunOverHorizon(here, sunL.y);
            float day = space ? 1f : Mathf.Clamp01(lifted * 6f + 0.3f);
            // (Through air, since 2026-11-16, the low sun is as much weaker as the air it has come through makes it: three degrees up
            // its light has come through fifteen times the air it does from overhead. Until then it was six tenths of noon's there, and
            // three tenths at the horizon: black smoke with a surface, lit square on by a sun three degrees up, stood pale pink against
            // the dusk where real smoke is dark with a warm edge. Not all a real sky takes, which is nine tenths and more at three
            // degrees: the game lights everything else there by a sun hardly dimmed, and smoke lit truly beside it would be black.
            // TestMass 1: as before.)
            if (!space && body.atmosphere && Settings.TestMass != 1f)
            {
                float degrees = Mathf.Asin(Mathf.Clamp(lifted, 0f, 1f)) * Mathf.Rad2Deg;
                float airs = 1f / (Mathf.Max(lifted, 0f) + 0.50572f * Mathf.Pow(degrees + 6.07995f, -1.6364f));
                day = Mathf.Min(day, Mathf.Exp(-0.12f * (airs - 1f)) * Mathf.Clamp01(1f + lifted * 30f));
            }
            sunUp = day > 0.02f;
            daylight = day;
            if (sunLamp == null && Sun.Instance != null) sunLamp = Sun.Instance.GetComponent<Light>();
            Color sun = sunLamp != null ? sunLamp.color * sunLamp.intensity : new Color(0.9f, 0.9f, 0.9f);
            // Through a lot of air the low sun is warmer. Light is added up here as amounts of light, not as screen colours.
            float low = body.atmosphere && !space ? Mathf.Clamp01(1f - lifted * 4f) : 0f;
            sunR = sun.r * sun.r * day;
            sunG = sun.g * sun.g * day * (1f - 0.35f * low);
            sunB = sun.b * sun.b * day * (1f - 0.62f * low);
            // (and only as much of it as the weather's clouds let through: Natural Weather dims the sun only while the cameras
            // draw, which is not when it is looked at here, and says by how much in what it gives its shaders. Before, smoke under
            // an overcast was lit by the full sun.)
            Vector4 shading = Shader.GetGlobalVector(weatherSun), fade = Shader.GetGlobalVector(weatherFade);
            float hidden = 0f, clearDay = 0.2126f * sunR + 0.7152f * sunG + 0.0722f * sunB;
            sunClear = clearDay;
            if (shading.w > 0.5f) { float through = Mathf.Clamp01(fade.x); hidden = 1f - through; through *= through; sunR *= through; sunG *= through; sunB *= through; }
            sunHidden = hidden;
            Color sky = RenderSettings.ambientLight;
            ambR = sky.r * sky.r + 0.0004f;
            ambG = sky.g * sky.g + 0.0004f;
            ambB = sky.b * sky.b + 0.0005f;
            // (what the clouds take of the sun's light is not lost: it comes from the whole sky instead, and grey. In the open
            // the sky gives about a sixth of what the sun does, under an overcast about a third of what the sun would have)
            if (hidden > 0f) { float spread = 0.3f * hidden * clearDay; ambR = Mathf.Max(ambR, 0.97f * spread); ambG = Mathf.Max(ambG, spread); ambB = Mathf.Max(ambB, 1.06f * spread); }
            Breezes();
        }

        /// <summary>
        /// The game has no wind. One is made up for each place and half hour, so that smoke leans and drifts when there is one;
        /// and near the ground there mostly is none: as it comes (setting "breeze"), nine times in ten the air is still, and
        /// smoke goes straight up on its own heat and hangs where it is. Otherwise it is most often a light air or a light breeze,
        /// half a metre to two and a half a second ten metres up (smoke drifts, a column leans higher up); one time in twelve of
        /// those a gentle or moderate breeze, up to six; and one time in fifty a strong wind, six to ten (so one time in five
        /// hundred in all). "always some" leaves out the still air; "still" has none ever.
        /// </summary>
        void Wind(Plan plan)
        {
            if (space || plan.vacuum || Settings.Wind <= 0f) return;
            MadeUpWind(body, plan.world, out double angle, out wind10);
            windX = (float)Math.Cos(angle);
            windZ = (float)Math.Sin(angle);
            calm = (0.35f + 0.18f * wind10) * Mathf.Min(1f, grip);
            Weathered(true);
        }

        /// <summary>(Wind, and since 2026-11-24 the simulated air's wind too: see Fluid/Lab.cs.) The wind made up for a place and half hour: which way it blows, round from east through north, and how fast ten metres up.</summary>
        internal static void MadeUpWind(CelestialBody body, Vector3d world, out double angle, out float wind10)
        {
            int seed = body.bodyName.GetHashCode() ^ (int)(body.GetLatitude(world) * 20.0) * 7919 ^ (int)(body.GetLongitude(world) * 20.0) * 104729 ^ (int)(Planetarium.GetUniversalTime() / 1800.0) * 15485863;
            var random = new System.Random(seed);
            angle = random.NextDouble() * Math.PI * 2.0;
            double how = random.NextDouble(), still = random.NextDouble(), kind = random.NextDouble();
            float strength = body.bodyName == "Eve" ? 0.45f : body.bodyName == "Duna" ? 1.5f : body.bodyName == "Jool" ? 2.5f : 1f;
            bool calmNow = Settings.Breeze == 0 || (Settings.Breeze == 1 && still < StillAir);
            double speed = calmNow ? 0.0 : kind < 0.9 ? 0.5 + 2.0 * Math.Pow(how, 1.4) : kind < 0.98 ? 2.5 + 3.5 * how : 6.0 + 4.0 * how;
            wind10 = (float)speed * strength * Settings.Wind;
            if (Settings.TestWind >= 0f) { angle = Settings.TestWind * Math.PI / 180.0; wind10 = Settings.TestWindSpeed; }      // (for testing: the same wind every time)
        }

        /// <summary>
        /// The wind a weather mod says there is here (Sources.Wind), instead of the one made up above: at once when the patch is
        /// made, and eased towards each time it is asked again after. It answers with the wind at the height asked about, its own
        /// way of holding the wind back near the ground already in it (Natural Weather 0.2: next to nothing just over the ground,
        /// four fifths of the ten-metre wind at 2 m on a sunny afternoon, under two thirds on a still night): so it is asked at ten
        /// metres for the wind and its gusts, and at a dozen heights from a quarter of a metre to 400 m for how the wind there
        /// stands against that, which the smoke then goes with height by height (see Profile, for when there is no weather mod:
        /// the two are not put one on the other).
        /// </summary>
        void Weathered(bool now)
        {
            // (a player who asks for still air has it, whatever the weather says)
            if (Sources.Wind == null || space || vacuum || Settings.Wind <= 0f || Settings.Breeze == 0 || Settings.TestWind >= 0f) { weathered = false; heights = null; return; }
            Sources.Breeze breeze;
            double ut = Planetarium.GetUniversalTime();
            float floor = hasGround ? GroundAt(0f, 0f) : 0f;
            try { breeze = Sources.Wind(frame.origin + frame.up * (floor + 10.0), ut); }
            catch (Exception) { weathered = false; return; }
            try { WeatherAloft(ut, floor, breeze); }
            catch (Exception) { }
            // (and an engine's trail with ground under it, above the few hundred metres the ground holds the wind back over: see the mover)
            bool one = riding || (hasGround && !vented);
#if DEV
            one |= oneWind;
#endif
            if (one) heights = null;
            else if (now || heights == null || time - heightsAsked > 5f) { heightsAsked = time; try { ByHeight(ut); } catch (Exception) { heights = null; } }
            Vector3 local = frame.DirToLocal(breeze.wind);
            float speed = Mathf.Sqrt(local.x * local.x + local.z * local.z) * Settings.Wind;
            float x = speed > 1e-3f ? local.x / speed * Settings.Wind : windX, z = speed > 1e-3f ? local.z / speed * Settings.Wind : windZ;
            // (as gusty as the weather says, against the gusts the air makes for itself, which come to about a fifth of the wind)
            float gusts = Mathf.Clamp(breeze.gusts * Settings.Wind / Mathf.Max(0.4f, 0.19f * speed), 0f, 3f);
            float k = now ? 1f : 0.3f;
            float ox = windX * wind10, oz = windZ * wind10;
            float nx = ox + (x * speed - ox) * k, nz = oz + (z * speed - oz) * k;
            wind10 = Mathf.Sqrt(nx * nx + nz * nz);
            if (wind10 > 1e-3f) { windX = nx / wind10; windZ = nz / wind10; }
            gustScale += (gusts - gustScale) * k;
            calm = (0.35f + 0.18f * wind10) * Mathf.Min(1f, grip);
        }

        /// <summary>
        /// (Since 0.8.0.) A patch with no ground under it (a trail's, high up) takes the weather's wind at each height in it, and not
        /// the wind at its middle for all of it. Aloft the wind turns and strengthens with height (towards the jet stream, and
        /// sharply through a thin layer of shear here and there), and a trail climbing through it is kinked and twisted within
        /// minutes, as every launch's is in the films taken after it; given one wind each, the patches a trail is laid in (two
        /// kilometres of it each, at speed) drifted apart as blocks and the trail broke at their joins. Asked every five seconds
        /// at every 250 m from 2.5 km under the patch's middle to 2.5 km over it (beyond that, the end's), in the patch's axes.
        /// </summary>
        void ByHeight(double ut)
        {
            int count = (int)(2f * HeightSpan / HeightStep) + 1;
            float[] e = new float[count], n = new float[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 l = frame.DirToLocal(Sources.Wind(frame.origin + frame.up * (double)(-HeightSpan + i * HeightStep), ut).wind);
                e[i] = l.x * Settings.Wind; n[i] = l.z * Settings.Wind;
            }
            // (put in whole, the two together: the mover reads them on other threads)
            heights = new HeightWinds { e = e, n = n };
        }
        sealed class HeightWinds { public float[] e, n; }
#if DEV
        static bool oneWind;
        /// <summary>(Development build: "one" gives every patch one wind again, its middle's, as before 0.8.0; anything else the wind at each height.)</summary>
        public static string Winds(string v) { oneWind = v == "one"; return oneWind ? "one wind a patch" : "the wind at each height, in patches with no ground"; }
#endif
        HeightWinds heights;
        float heightsAsked = -100f;
        const float HeightSpan = 2500f, HeightStep = 250f;

        static readonly float[] AskedAt = { 0.25f, 0.5f, 1f, 2f, 4f, 7f, 10f, 15f, 25f, 45f, 80f, 150f, 260f, 400f };
        readonly float[] askedSpeed = new float[14];
        bool weathered;

        /// <summary>
        /// (See Weathered.) The weather's wind at heights above the ground under the middle of the patch, against its wind at ten
        /// metres, put into the list the mover reads (between two heights asked about, by the logarithm of the height; below the
        /// lowest, down to nothing at the ground).
        /// </summary>
        void WeatherAloft(double ut, float floor, Sources.Breeze at10)
        {
            Vector3 l10 = frame.DirToLocal(at10.wind);
            float ten = Mathf.Sqrt(l10.x * l10.x + l10.z * l10.z);
            if (ten < 0.05f) { weathered = true; return; }          // (still: how it would go with height does not matter)
            for (int n = 0; n < AskedAt.Length; n++)
            {
                if (AskedAt[n] == 10f) { askedSpeed[n] = 1f; continue; }
                Vector3 l = frame.DirToLocal(Sources.Wind(frame.origin + frame.up * (floor + AskedAt[n]), ut).wind);
                askedSpeed[n] = Mathf.Min(Mathf.Sqrt(l.x * l.x + l.z * l.z) / ten, 4f);
            }
            var list = new float[802];
            int k = 0;
            for (int n = 0; n < list.Length; n++)
            {
                float z = Mathf.Max(n * 0.5f, 0.05f);
                if (z <= AskedAt[0]) { list[n] = askedSpeed[0] * z / AskedAt[0]; continue; }
                while (k < AskedAt.Length - 2 && z > AskedAt[k + 1]) k++;
                float f = Mathf.Clamp01((Mathf.Log(z) - Mathf.Log(AskedAt[k])) / (Mathf.Log(AskedAt[k + 1]) - Mathf.Log(AskedAt[k])));
                list[n] = askedSpeed[k] + (askedSpeed[k + 1] - askedSpeed[k]) * f;
            }
            aloft = list;
            weathered = true;
        }

        /// <summary>
        /// How strong the wind is at a height, against what it is at ten metres: the ground holds it back, and it gains above. Near
        /// the ground as the logarithm of the height over how rough the ground is (the law of the wall: over grass, whose roughness
        /// is some 3 cm, the wind is seven tenths of the ten-metre wind at 2 m, six tenths at 1 m, a third at 20 cm; over water or a
        /// runway it is stronger lower down); and at night, when the ground cools the air on it and the air settles into layers,
        /// the wind near the ground is held back more and gains faster above (the stable air's log-linear law, its Obukhov length
        /// taken as 25 m): half the ten-metre wind at 1 m. This is what leans a column of smoke over more and more as it climbs, and
        /// shears the top off a cloud, while smoke lying on the ground hardly drifts. (Until 2026-10-10 a power law with 0.6 for
        /// anything below a metre: smoke on the ground went with six tenths of the wind.)
        /// </summary>
        static float[] Profile(float rough, bool night)
        {
            var list = new float[802];
            double l = night ? 25.0 : 1e9, ten = Math.Log((10.0 + rough) / rough) + 5.0 * 10.0 / l;
            for (int n = 0; n < list.Length; n++)
            {
                double z = Math.Max(n * 0.5, 0.05);
                list[n] = (float)Math.Min((Math.Log((z + rough) / rough) + 5.0 * Math.Min(z, 200.0) / l) / ten, 2.25);
            }
            // (the first entry stands for the lowest few centimetres, where smoke lying on the ground hardly moves)
            return list;
        }

        // The profile for this patch's ground and the time of day, read from a list (every half metre up to 400 m, and between two
        // entries by where between them it lies): the mover wants it for every particle, and the library's own arithmetic is very
        // slow to call as this game runs it. Made again when the ground or the time of day changes it (see Look).
        float[] aloft = Profile(0.03f, false);
        float aloftRough = 0.03f;
        bool aloftNight, wasWeathered;

        void Breezes()
        {
            if (weathered) { wasWeathered = true; return; }          // (the weather mod's own, see WeatherAloft)
            // (water a third of a millimetre, paving a centimetre, open ground and grass three)
            float rough = groundWet ? 0.0003f : hasGround && !groundBare ? 0.01f : 0.03f;
            bool night = !space && !sunUp;
            if (rough == aloftRough && night == aloftNight && !wasWeathered) return;
            aloftRough = rough; aloftNight = night; wasWeathered = false;
            aloft = Profile(rough, night);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float AloftFrom(float[] list, float height)
        {
            if (height <= 0f) return list[0];
            if (height >= 400f) return list[801];
            float at = height * 2f;
            int n = (int)at;
            return list[n] + (list[n + 1] - list[n]) * (at - n);
        }

        float Aloft(float height) => AloftFrom(aloft, height);

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit)]
        struct Bits { [System.Runtime.InteropServices.FieldOffset(0)] public float f; [System.Runtime.InteropServices.FieldOffset(0)] public int i; }

        /// <summary>
        /// A square root, to a few parts in ten million, without calling the library: as this game runs its code,
        /// each such call takes a tenth of a microsecond and more, and the loops over particles and cells make
        /// tens of thousands of them for every frame and every grid. (A first guess from the number's own bits,
        /// then made better twice.)
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float Root(float x)
        {
            if (x <= 1e-30f) return 0f;
            Bits b = default;
            b.f = x;
            b.i = 0x1fbd1df5 + (b.i >> 1);
            float y = b.f;
            y = 0.5f * (y + x / y);
            return 0.5f * (y + x / y);
        }

        // ================================================================== one frame

        /// <summary>
        /// One frame. The particles themselves are moved on other threads while the game gets on with its
        /// own work (see Moving); here, once that has finished, they are handed to be drawn, the dead are
        /// taken out, new ones are put in, and the next round is started.
        /// </summary>
        public void Step(float dt)
        {
            dt = Stepped(dt);                                      // (on rails it steps by the game's clock, as far as it goes in one step, and skips the rest: see SiteWarp.cs)
            if (Settings.TestFreeze >= 3f) dt = 0f;                // (for testing: nothing whatever changes, so that two pictures can be compared exactly)
            long began = System.Diagnostics.Stopwatch.GetTimestamp(), lap = began;
#if DEV
            if (partsBefore == null) partsBefore = new long[Air.Part.Length];
            Array.Copy(Air.Part, partsBefore, partsBefore.Length);
#endif
            if (job != null) { Task last = job; job = null; last.Wait(); }
            long waited = System.Diagnostics.Stopwatch.GetTimestamp();
            lap = waited;
            // (the puffs the mover found in the way of something coming, split before the list it made goes stale: see Wakes.cs)
            if (splitCount > 0) Refine();

            // Take out the ones that died, filling each gap with the last.
            for (int i = 0; i < count;)
            {
                if (p[i].life < 0f)
                {
                    count--;
                    if (i != count) { p[i] = p[count]; draw[i] = draw[count]; }
                }
                else i++;
            }
            Air.Lap(0, ref lap);
#if DEV
            long slow = System.Diagnostics.Stopwatch.GetTimestamp();
            TurnAside(); slow = Slow("turning aside", slow);
            if (!riding)
            {
                TakeAdopted(); slow = Slow("taking a ship's smoke", slow);
                GiveMerged(); slow = Slow("handing its smoke over", slow);
                TakeMerged(); slow = Slow("taking two others' smoke", slow);
                ThinOut(); Slow("thinning", slow);
            }
#else
            TurnAside();
            if (!riding) { TakeAdopted(); GiveMerged(); TakeMerged(); ThinOut(); }
#endif
            Air.Lap(1, ref lap);
            Air.Lap(2, ref lap);
            windGoneX += windX * wind10 * (dt + skip); windGoneZ += windZ * wind10 * (dt + skip);
            // Where the smoke is drawn as a volume none of it is drawn as sprites. (They were once left in with no colour:
            // nothing to see, but thousands of them, each metres across, still to be drawn over one another.)
            // (nor while a patch taking two others' smoke has no grid of it yet: they are drawing it meanwhile, see Air.Merging)
            // (but for the bits drawn by themselves, while there are any: see Loose)
            cloud.SetParticles(draw, box != null && (gridReady || mergedFrom != null) && time > looseTill ? 0 : count);
            Air.Lap(3, ref lap);

            time += dt;
            tick++;
            flameWeight *= 1f / (1f + dt * 0.25f);
            frame.Coast(dt, skip);
            frame.Refresh();
            if (riding) { Under(); Grates(); Hand(dt); }
            if (time >= nextLook) { nextLook = time + 0.5f; Look(); Weathered(false); }
            Survey(dt);
            Camera eye = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : Camera.main;
            camL = eye != null ? frame.ToLocal(eye.transform.position) : new Vector3(0f, 1e6f, 0f);
            // (how wide a pixel is, as an angle: the near and the far camera share it; see Thinnest)
            pixelAngle = eye != null ? 2f * Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, eye.pixelHeight) : 0f;
            Air.Lap(4, ref lap);

            if (firesLeft.Count > 0) FiresLeft();
            foreach (Plan plan in waiting) Burst(plan);
            waiting.Clear();
            Air.Lap(5, ref lap);
            Wash();
            Wakes(dt);
            Thermals(dt);
            if (nuke != null) NukeStep(dt);
            Waves(dt);
            Knocks(dt);
            Lamps(dt);
            Air.Lap(6, ref lap);
            long sub = lap;
            Fires(dt);
            Air.SubLap(0, ref sub);
            Frags(dt);
            Air.SubLap(1, ref sub);
            Vents(dt);
            Air.SubLap(2, ref sub);
            if (trenches.Count > 0) Ends(dt, Air.SmokeQuality);
            PadCloud(dt);
            Air.SubLap(3, ref sub);
            Air.Lap(7, ref lap);
            Pieces(dt);
            Air.Lap(8, ref lap);
            LookAhead(dt);
            Air.Lap(9, ref lap);
#if DEV
            long slowGrid = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            Relight();
#if DEV
            Slow("its grid, all told", slowGrid);
#endif
            Air.Lap(10, ref lap);
            TuneVolume();
            Air.Lap(11, ref lap);
            Glows();
            Air.Lap(12, ref lap);

            // Under pressure for room, old smoke goes sooner.
            hurry = Air.Alive > Settings.MaxParticles * 0.85f ? 2.5f : 1f;
            stepDt = dt; stepSkip = skip;
            chunks = count < 1500 ? 1 : Settings.Threads > 0 ? Settings.Threads : Air.Threads;
            // (which of the rounds that the billows' turns keep to begin afresh in this frame: see Turn)
            int rounds = (int)(time * PerRound[0]);
            turnsWrapped = -1;
            for (int k = 0; k < Octaves && (rounds >> k) != (turnsCounted >> k); k++) turnsWrapped = k;
            turnsCounted = rounds;
            if (riding) Jolt(dt);
            if (count > 0 && Settings.TestFreeze < 0.5f)
            {
                stepGoing = airGoing;
                // (the fires burning lower than a ship's patch's plane, as the grid has them, for the ground the mover holds the
                // particles out of: see Hollow. The cell is the grid on show's.)
                stepFeetCount = SunkFeet(stepFeet);
                stepFeetCell = gix > 0f && giz > 0f ? Mathf.Max(1f / gix, 1f / giz) : 0f;
                airGone += (Vector3d)airGoing * (dt + skip);
                // (and the same in the grid's own axes, as they lie now: see airGoneTurned)
                airGoneTurned += (Vector3d)(wantTurned ? new Vector3(Vector3.Dot(wantX, airGoing), Vector3.Dot(wantY, airGoing), Vector3.Dot(wantZ, airGoing)) : airGoing) * (dt + skip);
                job = Task.Run(jobBody);
            }
            else if (Settings.TestFreeze < 2f) TurnsOnly(dt);      // (for testing: the particles are held still, but their billows go on taking turns)
            Air.Lap(13, ref lap);
            long done = System.Diagnostics.Stopwatch.GetTimestamp();
            Air.Cost[0] += waited - began; Air.Cost[1] += done - waited; Air.Cost[2] += moved;
#if DEV
            // (a new patch's first three steps, and any step over 8 ms, lap by lap: see Made)
            double f = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (stepsDone < 3 || (done - began) * f > 8.0)
            {
                var t = new System.Text.StringBuilder("  at " + Time.realtimeSinceStartup.ToString("F1") + " s, " + (riding ? "riding" : "plain") + " step " + stepsDone + ": " + ((done - began) * f).ToString("F1") + " ms (waited " + ((waited - began) * f).ToString("F1") + ")");
                for (int k = 0; k < 14 && k < Air.Part.Length; k++) { double d = (Air.Part[k] - partsBefore[k]) * f; if (d >= 0.5) t.Append(", lap " + k + ": " + d.ToString("F1")); }
                MadeTimes.Add(t.ToString());
                foreach (string burst in Bursts) MadeTimes.Add(burst);
                if (MadeTimes.Count > 80) MadeTimes.RemoveRange(0, MadeTimes.Count - 80);
            }
            Bursts.Clear();
            stepsDone++;
#endif
        }

#if DEV
        int stepsDone;
        long[] partsBefore;
        /// <summary>(Development build: what showing grids has cost: copying them in, sending the two big textures, sending the rest; and how many.)</summary>
        public static readonly double[] ShowTimes = new double[4];
        public static string ShowCost()
        {
            double n = Math.Max(1.0, ShowTimes[3]);
            string t = ShowTimes[3] + " grids shown, " + (ShowTimes[0] / n).ToString("F2") + " ms each on the game's thread (" + ShowTimes[2] + " of them through Unity); " + Sending.Report();
            for (int k = 0; k < 4; k++) ShowTimes[k] = 0;
            return t;
        }
#endif

        // ---- running into things
        NativeArray<RaycastCommand> rays;
        NativeArray<RaycastHit> hits;
        int[] rayOf = new int[1024];
        uint[] raySeed = new uint[1024];
        static RaycastCommand[] rayList = new RaycastCommand[2048];      // (the queries of the site in hand, before they are handed over: used on the game's own thread only)
        static RaycastHit[] rayBack = new RaycastHit[2048];
        int rayCount, rayEvery = 3;
        bool raysOut;
        JobHandle rayJob;
        Vector3 rayOrigin, rayEast, rayUp, rayNorth;

        /// <summary>
        /// Smoke does not pass through the ground, buildings or ships. A third of the particles each frame
        /// look along the way they are going (the game's own collision queries, run on its worker threads
        /// while everything else goes on); whatever they would run into turns them aside the next frame.
        /// </summary>
        void LookAhead(float dt)
        {
            if (!Settings.Collide || space || count == 0) return;
            // Every third particle in a small cloud; in a big one fewer, so that at most some 1,200 look each frame
            // (setting the queries up is work for the game's own thread).
            int every = Math.Max(3, (count + 1199) / 1200), wanted = count / every + 1;
            if (rayOf.Length < wanted) { rayOf = new int[wanted + 1024]; raySeed = new uint[wanted + 1024]; }
            if (rayList.Length < wanted) rayList = new RaycastCommand[wanted + 1024];
            rayOrigin = (Vector3)frame.origin; rayEast = (Vector3)frame.east; rayUp = (Vector3)frame.up; rayNorth = (Vector3)frame.north;
            // (Worked out number by number, and into a list of the game's own kind which is then handed over whole:
            // done with the vector type's own sums and put into the queries' list one at a time, as it used to
            // be, this took half a millisecond of every frame, most of all the mod asked of the game's own thread.)
            float ox = rayOrigin.x, oy = rayOrigin.y, oz = rayOrigin.z, ex = rayEast.x, ey = rayEast.y, ez = rayEast.z;
            float ux = rayUp.x, uy = rayUp.y, uz = rayUp.z, nx = rayNorth.x, ny = rayNorth.y, nz = rayNorth.z;
            const int mask = (1 << 15) | (1 << 0);                       // the ground and buildings, and the parts of ships
            float ahead = dt * (every + 2f);                             // far enough to cover the frames until its next turn
            RaycastCommand[] list = rayList;
            P[] a = p;
            int[] of = rayOf;
            uint[] seeds = raySeed;
            int n = 0, most = count;
#if DEV
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            for (int i = tick % every; i < most && n < wanted; i += every)
            {
                ref P q = ref a[i];
                float mx = q.vx + q.kx, my = q.vy + q.ky, mz = q.vz + q.kz, speed2 = mx * mx + my * my + mz * mz;
                if (speed2 < 0.0064f || q.life < 0f) continue;           // hanging still (under 8 cm a second): nothing to run into
                float speed = Root(speed2);                              // (not the library's: see Root)
                float inv = 1f / speed, back = q.r * 0.3f;
                mx *= inv; my *= inv; mz *= inv;
                float lx = q.x - mx * back, ly = q.y - my * back, lz = q.z - mz * back, far = speed * ahead + q.r * 0.8f + back;
                list[n] = new RaycastCommand(new Vector3(ox + ex * lx + ux * ly + nx * lz, oy + ey * lx + uy * ly + ny * lz, oz + ez * lx + uz * ly + nz * lz),
                                             new Vector3(ex * mx + ux * my + nx * mz, ey * mx + uy * my + ny * mz, ez * mx + uz * my + nz * mz), far < 30f ? far : 30f, mask, 1);
                of[n] = i;
                seeds[n] = q.seed;
                n++;
            }
            rayCount = n;
            rayEvery = every;
            if (n == 0) return;
#if DEV
            long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            rays = new NativeArray<RaycastCommand>(n, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            hits = new NativeArray<RaycastHit>(n, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            NativeArray<RaycastCommand>.Copy(list, rays, n);
#if DEV
            long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            rayJob = RaycastCommand.ScheduleBatch(rays, hits, 256);
            raysOut = true;
#if DEV
            long t3 = System.Diagnostics.Stopwatch.GetTimestamp();
            double ms = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            lookParts = n + " queries: made in " + ((t1 - t0) * ms).ToString("F3") + " ms, handed over in " + ((t2 - t1) * ms).ToString("F3") + ", set going in " + ((t3 - t2) * ms).ToString("F3");
#endif
        }
#if DEV
        string lookParts = "";
#endif

        void TurnAside()
        {
            if (!raysOut) return;
            raysOut = false;
            rayJob.Complete();
            if (rayBack.Length < rayCount) rayBack = new RaycastHit[rayCount + 1024];
            NativeArray<RaycastHit>.Copy(hits, rayBack, rayCount);
            RaycastHit[] back = rayBack;
            for (int k = 0; k < rayCount; k++)
            {
                if (back[k].distance <= 0f) continue;                    // (it ran into nothing)
                RaycastHit hit = back[k];
                Collider solid = hit.collider;
                if (solid == null || solid.isTrigger) continue;
                int i = rayOf[k];
                if (i >= count || p[i].seed != raySeed[k]) continue;     // that place in the list has been given to another since
                ref P q = ref p[i];
                Vector3 d = hit.point - rayOrigin, normal = hit.normal;
                float hx = Vector3.Dot(d, rayEast), hy = Vector3.Dot(d, rayUp), hz = Vector3.Dot(d, rayNorth);
                if (grateCount > 0 && OverGrate(hx, hz)) continue;            // (a launch pad's grate: what goes down it goes on down, see the mover)
                float nx = Vector3.Dot(normal, rayEast), ny = Vector3.Dot(normal, rayUp), nz = Vector3.Dot(normal, rayNorth);
                // How far in front of the surface the particle is, and how fast it is closing on it.
                float gap = (q.x - hx) * nx + (q.y - hy) * ny + (q.z - hz) * nz, room = q.r * 0.45f;
                float closing = -((q.vx + q.kx) * nx + (q.vy + q.ky) * ny + (q.vz + q.kz) * nz);
                if (closing <= 0f || gap > room + closing * stepDt * (rayEvery + 3f)) continue;
                if ((q.flags & DiesOnGround) != 0 && gap < 0.5f) { ComeDown(ref q); continue; }
                if (gap < room)
                {
                    float out_ = Mathf.Min(room - gap, 2f);
                    q.x += nx * out_; q.y += ny * out_; q.z += nz * out_;
                }
                // It cannot go on into the surface: what is left of its motion runs along it.
                float into = q.vx * nx + q.vy * ny + q.vz * nz;
                if (into < 0f) { q.vx -= into * nx; q.vy -= into * ny; q.vz -= into * nz; }
                into = q.kx * nx + q.ky * ny + q.kz * nz;
                if (into < 0f) { q.kx = (q.kx - into * nx) * 0.8f; q.ky = (q.ky - into * ny) * 0.8f; q.kz = (q.kz - into * nz) * 0.8f; }
                into = q.ux * nx + q.uy * ny + q.uz * nz;
                if (into < 0f) { q.ux -= into * nx; q.uy -= into * ny; q.uz -= into * nz; }
            }
            rays.Dispose();
            hits.Dispose();
        }

        float hurry = 1f;
        long moved;
        Task job;
        readonly Action jobBody;
        readonly List<Plan> waiting = new List<Plan>();

        /// <summary>Runs on a worker thread: move every particle on by one frame and work out how it looks, in several parts at once.</summary>
        void Moving()
        {
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            if ((tick & 3) == 0) Slumps();
            if (chunks == 1) RunChunk(0);
            else Parallel.For(0, chunks, chunkBody);
            moved = System.Diagnostics.Stopwatch.GetTimestamp() - began;
        }

        // ---- cold smoke lying on the ground spreads out from where it lies thickest (since 2026-11-04; TestSlump 1: not)
        // Smoke that has cooled, a smoke screen's, dust: a little heavier than the air, and lying on the ground it slumps outward as
        // spilt water would, slowly, a gravity current: at the front about as fast as the root of how much heavier it is (g', a few
        // hundredths of g) times how deep it lies, a few tenths of a metre a second for a layer a metre or two deep. Before, it ran
        // down a slope only (Downhill), and on the flat it stayed where it was put, a heap. Here: how deep the cold smoke lies, over
        // the ground under the patch, from its particles (each counted for its ball's volume, spread over the cells of a map it
        // covers), every fourth frame; in the mover, each cold particle lying low is carried down that depth's slope, as heavy air
        // held back by the ground (gravity against friction: no faster where the slope is steep than the front would go), so it
        // goes on smoothly and comes to rest as the layer evens out.
        const int SlumpSide = 32;
        const float SlumpHigh = 40f;                  // (metres over the ground: cold smoke higher than this is not lying on it)
        const float SlumpLayer = 3f;                  // (metres: how deep a layer of heavy smoke settles to, mixing with the air above it)
        readonly float[] slumpH = new float[SlumpSide * SlumpSide], slumpWork = new float[SlumpSide * SlumpSide];
        float slumpX0, slumpZ0, slumpInv, slumpCell;
        bool slumpOn;
#if DEV
        public string slumpSaid = "not yet";
#endif

        /// <summary>
        /// (Since 2026-11-20.) Water or earth a blast threw up, come down on the sea or the ground: it thins away evenly from as
        /// thick as it is, over as long as it takes to fall its own height (0.3 to 1.5 s), as young smoke handed on does (see
        /// the mover), and runs out along the water or the ground meanwhile, widening at LandSpreads metres a second or more, as
        /// the water of a column falling back runs out in a low white ring along the sea in the Navy's film of the Jackson's
        /// shock trial (laid down whole, it lay on the water as white pillows while it thinned). Until then it went in the frame
        /// it touched: a lump of a blast at sea's water thrown out towards the camera, metres across by then and low over the
        /// water, went in one frame some four seconds in, every time, a pale haze over the near sea gone at once (4 % of the
        /// picture; the films of that day, sea16 to sea18). Settings.TestLand 1: gone at once, as until then.
        /// </summary>
        static void ComeDown(ref P q)
        {
            if ((q.flags & HandedOn) != 0) return;
            if (Settings.TestLand == 1f || q.mass <= 0f) { q.life = -1f; return; }
            float falls = -(q.vy + q.ky);
            q.flags |= HandedOn;
            q.fadeIn = -(q.age + Mathf.Clamp(2f * q.r / Mathf.Max(falls, 5f), 0.3f, 1.5f));
            if (q.grow < LandSpreads) q.grow = LandSpreads;
        }

        const float LandSpreads = 4f;

        static bool SlumpKind(ref P q) => q.life > 0f && q.age >= 0f && q.heat < 0.05f && q.rise <= 0.1f && (q.flags & (Ballistic | DiesOnGround)) == 0 && q.r > 0.05f;

        void Slumps()
        {
            slumpOn = false;
            if (Settings.TestSlump == 1f || !hasGround || riding || count == 0) return;
            Land under = land;
            float[] lie = under != null ? under.h : null;
            P[] a = p;
            int n = count;
            // (where the cold smoke over the ground is: the map is laid over that)
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            int found = 0;
            for (int i = 0; i < n; i++)
            {
                ref P q = ref a[i];
                if (!SlumpKind(ref q)) continue;
                float ground = lie != null ? Height(lie, under.x0, under.z0, under.inv, q.x, q.z) : groundY - q.x * groundSX - q.z * groundSZ;
                if (q.y - ground > SlumpHigh) continue;
                if (q.x - q.r < x0) x0 = q.x - q.r;
                if (q.x + q.r > x1) x1 = q.x + q.r;
                if (q.z - q.r < z0) z0 = q.z - q.r;
                if (q.z + q.r > z1) z1 = q.z + q.r;
                found++;
            }
#if DEV
            slumpSaid = found + " of " + n + " particles cold over the ground";
#endif
            if (found < 3) return;
            float cell = Mathf.Max(Mathf.Max(x1 - x0, z1 - z0) / (SlumpSide - 4), 1f);
            float mx = (x0 + x1) * 0.5f, mz = (z0 + z1) * 0.5f;
            float ox = mx - cell * SlumpSide * 0.5f, oz = mz - cell * SlumpSide * 0.5f, inv = 1f / cell;
            float[] h = slumpWork;
            Array.Clear(h, 0, h.Length);
            float perArea = inv * inv;
            for (int i = 0; i < n; i++)
            {
                ref P q = ref a[i];
                if (!SlumpKind(ref q)) continue;
                float ground = lie != null ? Height(lie, under.x0, under.z0, under.inv, q.x, q.z) : groundY - q.x * groundSX - q.z * groundSZ;
                if (q.y - ground > SlumpHigh) continue;
                // (as much as there is of it, fading as it goes)
                float fade = q.life - q.age < q.life * 0.22f ? (q.life - q.age) / (q.life * 0.22f) : 1f;
                float depth = 4.18879f * q.r * q.r * q.r * fade * perArea;
                float u = (q.x - ox) * inv - 0.5f, v = (q.z - oz) * inv - 0.5f;
                int ci = (int)Mathf.Floor(u), cj = (int)Mathf.Floor(v);
                float fu = u - ci, fv = v - cj;
                for (int c = 0; c < 4; c++)
                {
                    int ii = ci + (c & 1), jj = cj + (c >> 1);
                    if (ii < 0 || jj < 0 || ii >= SlumpSide || jj >= SlumpSide) continue;
                    h[ii + jj * SlumpSide] += depth * ((c & 1) == 0 ? 1f - fu : fu) * ((c >> 1) == 0 ? 1f - fv : fv);
                }
            }
            // (smoothed once, so that the slope the mover reads does not jump from one cell to the next)
            float[] o = slumpH;
            for (int j = 0; j < SlumpSide; j++)
                for (int i = 0; i < SlumpSide; i++)
                {
                    float sum = 0f, weight = 0f;
                    for (int dj = -1; dj <= 1; dj++)
                        for (int di = -1; di <= 1; di++)
                        {
                            int ii = i + di, jj = j + dj;
                            if (ii < 0 || jj < 0 || ii >= SlumpSide || jj >= SlumpSide) continue;
                            float w = (di == 0 ? 2f : 1f) * (dj == 0 ? 2f : 1f);
                            sum += h[ii + jj * SlumpSide] * w;
                            weight += w;
                        }
                    // (a deep heap of overlapping puffs counts for no more than twelve metres of smoke lying)
                    float d = sum / weight;
                    o[i + j * SlumpSide] = d > 12f ? 12f : d;
                }
            slumpX0 = ox; slumpZ0 = oz; slumpInv = inv; slumpCell = cell;
            slumpOn = true;
#if DEV
            float deepest = 0f;
            for (int k = 0; k < o.Length; k++) if (o[k] > deepest) deepest = o[k];
            slumpSaid = found + " of " + n + " particles cold over the ground, over " + (cell * SlumpSide).ToString("F0") + " m (cells " + cell.ToString("F1") + " m), at most " + deepest.ToString("F2") + " m deep";
#endif
        }

        /// <summary>How deep the cold smoke lies at a place, from the map Slumps made (bilinear; nought off it).</summary>
        static float SlumpAt(float[] h, float x0, float z0, float inv, float x, float z)
        {
            float u = (x - x0) * inv - 0.5f, v = (z - z0) * inv - 0.5f;
            int ci = (int)Mathf.Floor(u), cj = (int)Mathf.Floor(v);
            float fu = u - ci, fv = v - cj, sum = 0f;
            for (int c = 0; c < 4; c++)
            {
                int ii = ci + (c & 1), jj = cj + (c >> 1);
                if (ii < 0 || jj < 0 || ii >= SlumpSide || jj >= SlumpSide) continue;
                sum += h[ii + jj * SlumpSide] * ((c & 1) == 0 ? 1f - fu : fu) * ((c >> 1) == 0 ? 1f - fv : fv);
            }
            return sum;
        }

        void RunChunk(int chunk)
        {
            int from = (int)((long)count * chunk / chunks), to = (int)((long)count * (chunk + 1) / chunks);
            // Everything the loop needs, taken out of the object once.
            // (A patch that goes along with a ship: nothing in it lasts long enough to fall, and the air it is in goes by at the ship's speed.)
            float dt = stepDt, g = riding ? 0f : gravity, hold = grip, still = calm, rush = hurry;
            float skips = stepSkip;                                            // (on rails: what is skipped before the step, see Skipped)
            bool skipping = skips > 0f;
            float rMost = nuke != null ? 3000f : 80f;                          // (a nuclear explosion's cloud is kilometres across: see SiteNuke.cs)
            float byX = ridesGoing.x, byY = ridesGoing.y, byZ = ridesGoing.z;
            float joltX = jolt.x, joltY = jolt.y, joltZ = jolt.z;
            bool jolted = joltX != 0f || joltY != 0f || joltZ != 0f;
            float ph = time * 0.22f, tm = time, goneX = windGoneX, goneZ = windGoneZ;
            float k1 = 6.2832f / (scale * 1.7f + 3f), k2 = 6.2832f / (scale * 0.6f + 1.2f), k3 = 6.2832f / (scale * 0.21f + 0.7f);
            float cx = camL.x, cy = camL.y, cz = camL.z, sx = sunL.x, sy = sunL.y, sz = sunL.z;
            float sR = sunR, sG = sunG, sB = sunB, aR = ambR, aG = ambG, aB = ambB, fR = fireR, fG = fireG, fB = fireB;
            float wX = windX, wZ = windZ, w10 = wind10, gs = gustScale;
            float[] al = aloft;
            HeightWinds hw = heights;
            bool sun = sunUp, floored = hasGround;
            float gY = groundY, gSX = groundSX, gSZ = groundSZ;
            int grates = grateCount;                                           // (a launch pad's grate under a ship's patch: see Grates)
            bool bare = groundBare && riding, wet = groundWet && riding;       // (what an engine's jet raises off the ground under a ship: see Under)
            float dustR = groundDust.r, dustG = groundDust.g, dustB = groundDust.b;
            // (the ground as it really lies, once it has been sounded: see SiteGround.cs)
            Land under = land;
            float[] lie = under != null ? under.h : null;
            float lieX0 = under != null ? under.x0 : 0f, lieZ0 = under != null ? under.z0 : 0f, lieInv = under != null ? under.inv : 0f;
            // (how deep the cold smoke lies, for its slumping: see Slumps)
            float[] slump = slumpOn ? slumpH : null;
            float slX0 = slumpX0, slZ0 = slumpZ0, slInv = slumpInv, slStep = slumpCell;
            // (and where a ship's patch has fires burning lower than its plane, the hollows the grid has under them: see Hollow)
            Vector4[] feet = stepFeet;
            int nFeet = lie == null ? stepFeetCount : 0;
            float feetCell = stepFeetCell;
            int now = tick, nThermals = thermalCount, nBalls = ballCount, nJets = jetCount;
            bool volumed = box != null && gridReady;                           // the volume draws what is inside its box; sprites only what is outside
            float vx0 = gx0, vy0 = gy0, vz0 = gz0, vix = gix, viy = giy, viz = giz;
            // (how fast the smoke is being pulled out of shape, as the grid in use has it: see Afresh)
            float[] pulled = gridReady ? strainNow : null;
            bool oneRound = Settings.TestTurns >= 1f;                          // (for testing: every bit of smoke on the same round, as it used to be)
            int wrapped = turnsWrapped;
            float goingX = stepGoing.x, goingY = stepGoing.y, goingZ = stepGoing.z, alongX = goingX * (dt + skips), alongY = goingY * (dt + skips), alongZ = goingZ * (dt + skips);
            const float perBearable = 1f / Bearable;
            float engineCap = EngineCap, engineStir = Settings.TryStir >= 0f ? Settings.TryStir : EngineStir;      // (an engine's smoke's: see EngineRound)
            float sx0 = gx0 + slid.x, sy0 = gy0 + slid.y, sz0 = gz0 + slid.z, six = gix * 0.5f, siy = giy * 0.5f, siz = giz * 0.5f;
            bool tilt = turned;
            Vector3 tX = turnX, tY = turnY, tZ = turnZ;
            Thermal[] th = thermals;
            // (a launch's cloud swelling as one: what is in it swells with it, see PadCloud)
            float pcX = 0f, pcY = 0f, pcZ = 0f, pcA2 = 0f, pcSwells = cloudGrows, pcKeeps = cloudKeeps;
            // (and how fast the smoke a trench blows out along the ground may still be running when its own warmth lifts it off: see SheetLifts)
            float pcLift2 = Settings.TestSheet == 2f ? 0f : sheetLift * sheetLift;
            if (pcSwells > 0f) for (int n = 0; n < nThermals; n++) if (th[n].pad) { pcX = th[n].x; pcY = th[n].y; pcZ = th[n].z; pcA2 = th[n].a * th[n].a; break; }
            Ball[] bl = balls;
            Jet[] jt = jets;
            // (what is left turning behind things that have gone through the smoke, and the way things are about to go: see Wakes.cs)
            int nWakes = Settings.Vortices ? wakeCount : 0, nAheads = Settings.Predict ? aheadCount : 0;
            Wake[] wk = wakes;
            Coming[] ah = aheads;
            float wLoX = wakeLo.x, wLoY = wakeLo.y, wLoZ = wakeLo.z, wHiX = wakeHi.x, wHiY = wakeHi.y, wHiZ = wakeHi.z;
            float hLoX = aheadLo.x, hLoY = aheadLo.y, hLoZ = aheadLo.z, hHiX = aheadHi.x, hHiY = aheadHi.y, hHiZ = aheadHi.z;
            float[] flames = Flames, sin = sine;
            P[] a = p;
            ParticleSystem.Particle[] d = draw;
            for (int i = from; i < to; i++)
            {
                ref P q = ref a[i];
                bool laid = skipping && q.age == 0f;
                if (skipping && !Skipped(ref q, skips, rMost)) { q.life = -1f; continue; }
                q.age += q.heat < 0.1f && q.age > 5f ? dt * rush : dt;
                if (q.age >= q.life) { q.life = -1f; continue; }
                // (the patch has changed its own speed since the last step, with the ship it goes along with: what is in it has not, see Jolt;
                // but a re-entry glow is held where it is by the air rushing past the ship, and slows with it: without that, a ship
                // slowing at ten gravities left its glow drifting on ahead of it)
                if (jolted && q.tint != PlasmaKind) { q.vx -= joltX; q.vy -= joltY; q.vz -= joltZ; }
                // (young smoke handed on to the patch of the ship's trail: it fades here as its copy there comes on, see Hand)
                if ((q.flags & HandedOn) != 0)
                {
                    float left = -q.fadeIn - q.age;
                    if (left <= 0f) { q.life = -1f; continue; }
                    q.mass *= left / (left + dt);
                }
                if (q.age < 0f) { d[i].position = new Vector3(q.x, q.y, q.z); d[i].startColor = new Color32(0, 0, 0, 0); continue; }      // (laid ahead of its engine, and waiting for it: see GridLate)
                // ---- its billows take their turns (see Afresh), and where it "was" goes along with the smoke as a whole
                Turn(ref q, tm, dt, wrapped, oneRound);
                q.ax += alongX; q.ay += alongY; q.az += alongZ; q.bx += alongX; q.by += alongY; q.bz += alongZ; q.ex += alongX; q.ey += alongY; q.ez += alongZ;
                q.cx += alongX; q.cy += alongY; q.cz += alongZ; q.dx += alongX; q.dy += alongY; q.dz += alongZ; q.fx += alongX; q.fy += alongY; q.fz += alongZ;
                int turn = (i + now) & 3;
                bool fresh = laid || q.age <= dt * 1.5f;         // its first frame: everything is worked out at once

                if ((q.flags & Ballistic) == 0)
                {
                    if (turn == 0 || fresh)
                    {
                        // ---- the air where this particle is. It changes slowly, so each particle looks every fourth frame.
                        // How far above the ground it is, and how steeply the ground rises there to the east and to the north.
                        float height = 10f, slopeE = 0f, slopeN = 0f;
                        if (lie != null) height = q.y - Height(lie, lieX0, lieZ0, lieInv, q.x, q.z, out slopeE, out slopeN);
                        else if (floored) { height = q.y - (gY - q.x * gSX - q.z * gSZ); slopeE = -gSX; slopeN = -gSZ; }
                        float w = w10 * AloftFrom(al, height), dX = wX, dZ = wZ;
                        // (high up, with no ground under the patch: the weather's wind at this particle's own height, see ByHeight)
                        // (And in an engine's trail with ground under it, from 300 m over the ground, all of it by 500: the wind
                        // there as the ground holds it back went no higher than 400 m. The first patch of a rocket's trail
                        // reaches two or three kilometres up, and all of its smoke above 400 m went with the wind at 400 m,
                        // the patch above it with the weather's at each height, which was not that: within a minute the
                        // trail was kinked where the two met, and the kink grew for as long as the trail hung.)
                        if (hw != null && (!floored && lie == null || height > 300f))
                        {
                            float[] hE = hw.e, hN = hw.n;
                            float at = (q.y + HeightSpan) * (1f / HeightStep);
                            int k = at <= 0f ? 0 : at >= hE.Length - 1 ? hE.Length - 2 : (int)at;
                            float f = at - k; f = f < 0f ? 0f : f > 1f ? 1f : f;
                            float we = hE[k] + (hE[k + 1] - hE[k]) * f, wn = hN[k] + (hN[k + 1] - hN[k]) * f;
                            if (floored || lie != null)
                            {
                                float b = (height - 300f) * 0.005f;
                                b = b > 1f ? 1f : b * b * (3f - 2f * b);
                                we = dX * w + (we - dX * w) * b; wn = dZ * w + (wn - dZ * w) * b;
                            }
                            w = Mathf.Sqrt(we * we + wn * wn);
                            if (w > 1e-3f) { dX = we / w; dZ = wn / w; }
                        }
                        // The wind comes in gusts, short ones upon long ones, which travel down the wind; and it swings from side
                        // to side, so a plume wanders instead of running dead straight.
                        float down = q.x * dX + q.z * dZ, across = q.z * dX - q.x * dZ;
                        float gust = 1f + gs * (0.22f * sin[(int)((0.7f * tm - 0.02f * down) * 651.8986f) & 4095] + 0.16f * sin[(int)((0.23f * tm - 0.008f * down + 1.3f) * 651.8986f) & 4095]);
                        float swing = (0.2f * sin[(int)((0.31f * tm - 0.012f * down + 0.011f * across) * 651.8986f) & 4095] + 0.12f * sin[(int)((0.11f * tm + 2.1f) * 651.8986f) & 4095]) * w;
                        float ux = dX * w * gust - dZ * swing, uy = 0f, uz = dZ * w * gust + dX * swing;
                        float stir = still;
                        float inCloudW = -1f;      // (in a launch's cloud: how fast it climbs, see below)

                        for (int n = 0; n < nThermals; n++)
                        {
                            if (th[n].led || th[n].stem) { Nuked(ref q, in th[n], ref ux, ref uy, ref uz, ref stir); continue; }
                            // A bubble of hot gas going up: inside it the gas climbs through the middle and comes
                            // back down round the outside (Hill's vortex), which is what rolls a fireball into a mushroom.
                            float dx = q.x - th[n].x, dy = q.y - th[n].y, dz = q.z - th[n].z;
                            float r2 = dx * dx + dy * dy + dz * dz, ta = th[n].a, a2 = ta * ta, tw = th[n].w;
                            // (A launch's cloud swells as a whole as it climbs: what is in it goes out from its middle as fast as the cloud
                            // widens, as well as swelling itself (see the end of the mover), and so the cloud keeps its shape as it grows. Without
                            // this its smoke went up its middle in a column and the cloud never broadened: `cloud2`, 2026-11-23. See PadCloud.)
                            if (th[n].pad && r2 < 2f * a2)
                            {
                                float outward = pcSwells * (r2 < a2 ? 1f : 2f - r2 / a2);
                                ux += outward * dx; uy += outward * dy; uz += outward * dz;
                            }
                            if (r2 < a2)
                            {
                                // (a blast's turns itself over as hard as such a bubble can; one going up from a fire, more gently)
                                float k = 1.5f * tw * th[n].turn / a2;
                                uy += k * (a2 - 2f * (dx * dx + dz * dz) - dy * dy) + tw;
                                ux += k * dy * dx;
                                uz += k * dy * dz;
                                if (stir < 0.32f * tw) stir = 0.32f * tw;                // the gas inside it is churning
                                if (th[n].pad) inCloudW = tw;
                            }
                            else if (r2 < a2 * 30f)
                            {
                                float r = Root(r2), f = ta * a2 / (2f * r2 * r2 * r), c = 3f * tw * dy;
                                ux += f * c * dx;
                                uy += f * (c * dy - tw * r2);
                                uz += f * c * dz;
                                float edge = 0.32f * tw * a2 / r2;
                                if (stir < edge) stir = edge;
                            }
                        }

                        float amp = q.turb;
                        if ((q.flags & Exhausted) != 0) amp *= engineStir;
                        if (amp > 0.02f)
                        {
                            // Eddies at three sizes. Each is a flow that neither piles the air up nor thins it out. They are carried
                            // along by the wind, as real ones are, and change only slowly as they go: smoke drifting with the wind
                            // stays in the eddy it is in and is wound up by it, instead of being shaken by each one it is blown through.
                            float ex = q.x - goneX, ez = q.z - goneZ;
                            float X = ex * k1, Y = q.y * k1, Z = ez * k1;
                            float e1 = sin[(int)((Z + ph) * 651.8986f) & 4095] + sin[(int)((Y - ph * 0.7f + 3.3f) * 651.8986f) & 4095];
                            float e2 = sin[(int)((X + ph * 0.4f + 2.1f) * 651.8986f) & 4095] + sin[(int)((Z + ph + 1.5708f) * 651.8986f) & 4095];
                            float e3 = sin[(int)((Y - ph * 0.7f + 1.73f) * 651.8986f) & 4095] + sin[(int)((X + ph * 0.4f + 3.67f) * 651.8986f) & 4095];
                            X = ex * k2; Y = q.y * k2; Z = ez * k2;
                            float f1 = sin[(int)((Y + ph * 1.3f + 0.6f) * 651.8986f) & 4095] + sin[(int)((Z - ph * 1.1f + 4.0f) * 651.8986f) & 4095];
                            float f2 = sin[(int)((Z - ph * 1.1f + 2.43f) * 651.8986f) & 4095] + sin[(int)((X + ph * 0.9f + 5.2f) * 651.8986f) & 4095];
                            float f3 = sin[(int)((X + ph * 0.9f + 3.63f) * 651.8986f) & 4095] + sin[(int)((Y + ph * 1.3f + 2.17f) * 651.8986f) & 4095];
                            X = ex * k3; Y = q.y * k3; Z = ez * k3;
                            float g1 = sin[(int)((Z + ph * 1.9f + 4.4f) * 651.8986f) & 4095] + sin[(int)((Y - ph * 1.6f + 0.9f) * 651.8986f) & 4095];
                            float g2 = sin[(int)((X - ph * 1.7f + 1.2f) * 651.8986f) & 4095] + sin[(int)((Z + ph * 1.9f + 5.97f) * 651.8986f) & 4095];
                            float g3 = sin[(int)((Y - ph * 1.6f - 0.67f) * 651.8986f) & 4095] + sin[(int)((X - ph * 1.7f + 2.77f) * 651.8986f) & 4095];
                            ux += amp * (0.40f * e1 + 0.30f * f1 + 0.22f * g1);
                            uy += amp * (0.40f * e2 + 0.30f * f2 + 0.22f * g2);
                            uz += amp * (0.40f * e3 + 0.30f * f3 + 0.22f * g3);
                        }
                        float ownClimb = q.rise > 0f ? q.rise * (0.3f + q.heat) : q.rise;
                        // (A launch's cloud running out fast along the ground stays on it, since 2026-11-23: a jet along a wall clings to the
                        // wall while its push far outweighs its warmth, and lifts off where it has slowed so that the two are even. Climbing
                        // by its own warmth from the moment it left the trench, the sheet sloped up from the ends and was off the ground by
                        // eight seconds. See Site.SheetLifts.)
                        if (q.kind == Sheet && pcLift2 > 0f && ownClimb > 0f)
                        {
                            float u2 = q.kx * q.kx + q.kz * q.kz;
                            if (u2 > pcLift2) { float f = pcLift2 / u2; ownClimb *= f * f; }
                        }
                        // (In a launch's cloud a bit's own warmth is the cloud's, once the cloud climbs faster than the bit would by itself:
                        // counted again, it carried the bits up through the cloud and out of its top. See PadCloud.)
                        if (inCloudW >= 0f && ownClimb > 0f) ownClimb = ownClimb > inCloudW ? ownClimb - inCloudW : 0f;
                        uy += ownClimb;
                        if (floored)
                        {
                            // Smoke that has cooled, and dust, and cold vapour, are heavier than the air round them: lying on
                            // sloping ground they run down it, slowly on a gentle slope and faster on a steep one. (What is
                            // still hot enough to climb does not.)
                            float lying = 1f - height / (q.r + 2f);
                            if (lying > 0f && (slopeE != 0f || slopeN != 0f))
                            {
                                float climbs = q.rise > 0f ? q.rise * (0.3f + q.heat) : 0f;
                                if (climbs < 0.5f)
                                {
                                    float runs = Downhill * (lying > 1f ? 1f : lying) * (1f - 2f * climbs) / Root(1f + slopeE * slopeE + slopeN * slopeN);
                                    ux -= slopeE * runs; uz -= slopeN * runs;
                                }
                            }
                            // The air does not go into the ground: near it, it goes along it, up a rise and down a fall. Within
                            // twelve metres of the ground the air is carried up or down with the ground under it (all the way, at
                            // the ground itself). And within three, what is left of its motion towards the ground dies away to
                            // nothing at the ground: smoke brought down by an eddy, or by the air coming back down round a
                            // rising bubble, is not pressed into the ground but goes on along it with whatever way it has sideways.
                            // And on the flat as on a slope, cold smoke lying low spreads out from where it lies deepest (see Slumps):
                            // carried down the slope of its own depth, gravity against the ground's holding it back, and no faster
                            // than a gravity current's front, about the root of g' times the depth.
                            if (slump != null && height < SlumpHigh && q.heat < 0.05f && q.rise <= 0.1f)
                            {
                                float heavy = q.rise < -0.02f ? 0.08f : 0.03f;              // (g', m/s2: a smoke screen's settling smoke, or cooled smoke)
                                float deep = SlumpAt(slump, slX0, slZ0, slInv, q.x, q.z);
                                // (in the heap: no higher over the ground than the smoke lies deep there, give or take its own size)
                                float inHeap = 1f - (height - 1.5f * deep - q.r) / (q.r + 2f);
                                if (deep > 0.02f && inHeap > 0f)
                                {
                                    if (inHeap > 1f) inHeap = 1f;
                                    float ge = (SlumpAt(slump, slX0, slZ0, slInv, q.x + slStep, q.z) - SlumpAt(slump, slX0, slZ0, slInv, q.x - slStep, q.z)) * 0.5f / slStep;
                                    float gn = (SlumpAt(slump, slX0, slZ0, slInv, q.x, q.z + slStep) - SlumpAt(slump, slX0, slZ0, slInv, q.x, q.z - slStep)) * 0.5f / slStep;
                                    float front = Root(heavy * deep);
                                    float pe = -20f * heavy * ge, pn = -20f * heavy * gn, most = front * inHeap;
                                    float fast = Root(pe * pe + pn * pn);
                                    if (fast > most) { pe *= most / fast; pn *= most / fast; }
                                    ux += pe; uz += pn;
                                    // A heap of what was heavy from the first (a smoke screen's, spray: born settling) goes down as it spreads,
                                    // to a layer a few metres deep, at half the front's speed at most: the heap collapses into a blanket.
                                    // (Smoke that has only cooled, whose climbing has died away, is as heavy as the air by then, and drifts.)
                                    if (q.rise < 0f && height > SlumpLayer)
                                    {
                                        float over = (height - SlumpLayer) / (deep + 1f);
                                        uy -= 0.5f * front * inHeap * (over > 1f ? 1f : over);
                                    }
                                }
                            }
                            float along = ux * slopeE + uz * slopeN;
                            if (height < 12f) uy += along * (height <= 0f ? 1f : 1f - height * 0.083333f);
                            float into = uy - along;
                            if (into < 0f && height < 3f) uy = along + (height <= 0f ? 0f : into * height * 0.33333f);
                        }
                        q.ux = ux; q.uy = uy; q.uz = uz;
                        // Stirring builds up fast and dies away slowly.
                        float rate = stir > q.turb ? dt * 8f : dt * 1.0f;
                        q.turb += (stir - q.turb) * (rate > 1f ? 1f : rate);
                        // How fast its billows take their turns (see Afresh): a round for as long as the air here takes to pull
                        // the smoke that far out of shape, and no longer than takes it as far as the grid can tell it has come.
                        if (pulled != null)
                        {
                            float px = q.x, py = q.y, pz = q.z;
                            if (tilt) { px = tX.x * q.x + tX.y * q.y + tX.z * q.z; py = tY.x * q.x + tY.y * q.y + tY.z * q.z; pz = tZ.x * q.x + tZ.y * q.y + tZ.z * q.z; }     // (the grid is turned: see TurnAlong)
                            float u = (px - sx0) * six - 0.5f, v = (py - sy0) * siy - 0.5f, w3 = (pz - sz0) * siz - 0.5f;
                            if (u > -0.5f && v > -0.5f && w3 > -0.5f && u < A - 0.5f && v < A - 0.5f && w3 < A - 0.5f)
                            {
                                u = u < 0f ? 0f : u > A - 1.001f ? A - 1.001f : u; v = v < 0f ? 0f : v > A - 1.001f ? A - 1.001f : v; w3 = w3 < 0f ? 0f : w3 > A - 1.001f ? A - 1.001f : w3;
                                int ci = (int)u, cj = (int)v, ck = (int)w3, at = ci + (cj + ck * A) * A;
                                float fu = u - ci, fv = v - cj, fw = w3 - ck;
                                float low = (pulled[at] + (pulled[at + 1] - pulled[at]) * fu) * (1f - fv) + (pulled[at + A] + (pulled[at + A + 1] - pulled[at + A]) * fu) * fv;
                                at += A * A;
                                float high = (pulled[at] + (pulled[at + 1] - pulled[at]) * fu) * (1f - fv) + (pulled[at + A] + (pulled[at + A + 1] - pulled[at + A]) * fu) * fv;
                                float wanted = (low + (high - low) * fw) * perBearable;
                                if ((q.flags & Exhausted) != 0 && wanted > engineCap) wanted = engineCap;
                                float rx = q.vx + q.kx - goingX, ry = q.vy + q.ky - goingY, rz = q.vz + q.kz - goingZ;
                                float least = Root(rx * rx + ry * ry + rz * rz) * (1f / FarthestBack);
                                if (wanted < least) wanted = least;
                                wanted = wanted < Slowest ? Slowest : wanted > 1f / QuickestRound ? 1f / QuickestRound : wanted;
                                // (it quickens at once and slackens over a second or so: this is looked at every fourth frame)
                                float eases = wanted > q.pace ? dt * 12f : dt * 3f;
                                q.pace += (wanted - q.pace) * (eases > 1f ? 1f : eases);
                                // Onto a quicker round as soon as the air wants it, a step at each look. (Onto a slower one only as
                                // that round begins: see Turn.)
                                int on = (int)q.octave;
                                if (on > 0 && q.pace > PerRound[on]) q.octave = on - 1;
                            }
                        }
                        // (A small puff's warmth is gone within seconds; a launch's cloud's, a body of warm steam hundreds of metres across,
                        // over a minute or so: see Cloud.)
                        if (q.rise > 0f) q.rise *= 1f / (1f + (q.kind >= Cloud ? CloudCools : 0.24f) * dt);
                    }
                    float airX = q.ux - byX, airY = q.uy - byY, airZ = q.uz - byZ;

                    // (What has just come out of an engine is going the other way from the ship at the speed of its jet: for its
                    // first second and a half it is not the ship's wake's to carry along. Dragged along as other smoke is, a
                    // rocket's smoke climbed after the rocket and wrapped it.)
                    int hulls = (q.flags & Exhausted) != 0 && q.age < 1.5f ? 0 : nBalls;
                    for (int n = 0; n < hulls; n++)
                    {
                        // A ship's hull: the air parts round it, closes in behind, and is dragged along in its wake.
                        float dx = q.x - bl[n].x, dy = q.y - bl[n].y, dz = q.z - bl[n].z;
                        float br = bl[n].r, reach = br * 4f + q.r, r2 = dx * dx + dy * dy + dz * dz;
                        if (r2 > reach * reach) continue;
                        float r = Root(r2) + 1e-4f;
                        float bvx = bl[n].vx, bvy = bl[n].vy, bvz = bl[n].vz;
                        if (r < br)
                        {
                            // Smoke cannot be inside the hull: it goes with it and out to its side.
                            float s = br / r;
                            dx *= s; dy *= s; dz *= s;
                            q.x = bl[n].x + dx; q.y = bl[n].y + dy; q.z = bl[n].z + dz;
                            q.vx = bvx; q.vy = bvy; q.vz = bvz;
                            r = br; r2 = br * br;
                        }
                        float f = br * br * br / (2f * r2 * r2 * r), along = bvx * dx + bvy * dy + bvz * dz;
                        airX += f * (3f * along * dx - bvx * r2);
                        airY += f * (3f * along * dy - bvy * r2);
                        airZ += f * (3f * along * dz - bvz * r2);
                        float speed = bl[n].speed, behind = -along / speed;
                        if (behind > 0f && behind < br * 10f)
                        {
                            float side2 = r2 - behind * behind, width = br * 1.7f;
                            if (side2 < width * width)
                            {
                                float pull = 0.6f * (1f - side2 / (width * width)) / (1f + behind / (br * 4f));
                                airX += bvx * pull; airY += bvy * pull; airZ += bvz * pull;
                                float stir = speed * 0.22f > 6f ? 6f : speed * 0.22f;
                                if (q.turb < stir) q.turb = stir;
                            }
                        }
                    }

                    for (int n = 0; n < nJets; n++)
                    {
                        // A running engine blows it away down the line of the exhaust.
                        float dx = q.x - jt[n].x, dy = q.y - jt[n].y, dz = q.z - jt[n].z;
                        float along = dx * jt[n].dx + dy * jt[n].dy + dz * jt[n].dz, jr = jt[n].r;
                        if (along < -jr || along > jt[n].length) continue;
                        float width = jr + 0.17f * (along > 0f ? along : 0f);
                        float side2 = dx * dx + dy * dy + dz * dz - along * along, edge = 9f * width * width;
                        if (side2 > edge) continue;
                        float fall = 1f - side2 / edge, blow = jt[n].speed * (jr / width) * fall * fall;
                        airX += jt[n].dx * blow; airY += jt[n].dy * blow; airZ += jt[n].dz * blow;
                        float stir = blow * 0.3f > 8f ? 8f : blow * 0.3f;
                        if (q.turb < stir) q.turb = stir;
                    }

                    // (the air left turning behind what has gone through: see Wakes.cs)
                    if (nWakes > 0 && q.x > wLoX && q.x < wHiX && q.y > wLoY && q.y < wHiY && q.z > wLoZ && q.z < wHiZ)
                        Swirled(ref q, wk, nWakes, ref airX, ref airY, ref airZ, sin);

                    // ---- it takes up the air's motion, and the air takes away the blast's push
                    float x = q.drag * hold * dt, follow = x / (1f + x);
                    q.vx += (airX - q.vx) * follow;
                    q.vy += (airY - q.vy) * follow;
                    q.vz += (airZ - q.vz) * follow;
                    // (Thin air stops a blast later, but not without limit: the gas spreads its push over more of it as it goes.)
                    float keep;
                    if ((q.flags & JetGas) != 0)
                    {
                        // An engine's burning gas slows as a jet does. A jet is slowed by the air it draws in at its sides,
                        // and it draws in the more the faster it goes: its speed falls off as one over how far it has
                        // come, once it is past the first stretch (so many nozzles long) where the air has not reached
                        // its middle. In time that is a slowing as the cube of the speed: fast gas is slowed hard and
                        // slow gas hardly at all, so the first of a flame is over in a moment and its end lingers. (Slowed
                        // as a blast's puffs are, by so much of its speed a second whatever the speed, it kept most of its
                        // speed to its end; and a flame all of whose gas is a sixth of a second old turns with the ship
                        // like a rod, which is what its owner called it.)
                        float u2 = q.kx * q.kx + q.ky * q.ky + q.kz * q.kz;
                        keep = 1f / Root(1f + 2f * q.kloss * u2 * (hold < 0.55f ? 0.55f : hold) * dt);
                        // (fewer of its bits are kept the slower it goes: each that is, burns for those that are not. JetKept is a half: the root.)
                        q.flame /= Root(keep);
                    }
                    else if (q.kind == Sheet)
                    {
                        // (A launch's cloud runs out from the trench's ends along the ground as a jet does along a wall: slowed by the
                        // air it draws in, the more the faster it goes, its speed falling off as one over how far it has come and its
                        // front going out as the root of the time. Slowed by so much of its speed a second, as a blast's smoke is, it
                        // stopped dead some 40 m out and piled up there. See Site.CloudSheet.)
                        float u2 = q.kx * q.kx + q.ky * q.ky + q.kz * q.kz;
                        keep = 1f / Root(1f + 2f * q.kloss * u2 * (hold < 0.55f ? 0.55f : hold) * dt);
                        // (and what the ramp out of the trench gave it upward gone in a moment, since 2026-11-23: it clings to the ground)
                        if (pcLift2 > 0f && q.ky > 0f) q.ky /= 1f + SheetClings * dt;
                    }
                    else keep = 1f / (1f + q.kloss * (hold < 0.55f ? 0.55f : hold) * dt);
                    q.kx *= keep; q.ky *= keep; q.kz *= keep;
                    // It spreads by mixing with the air round it: quickly while small, ever more slowly as it widens.
                    q.r += (q.grow / q.r + 0.012f * q.turb) * dt;
                    // (and in a launch's cloud, as the cloud does: see PadCloud)
                    if (pcSwells > 0f)
                    {
                        float ox = q.x - pcX, oy = q.y - pcY, oz = q.z - pcZ, o2 = ox * ox + oy * oy + oz * oz;
                        if (o2 < 2f * pcA2)
                        {
                            float swells = pcSwells * dt * (o2 < pcA2 ? 1f : 2f - o2 / pcA2);
                            q.r += q.r * swells;
                            // (and its water condensing as the cloud climbs into cooler air: in damp air as fast as the air it takes in thins
                            // it, so that it is as thick to look through as it was; see PadCloud)
                            if (q.kind >= Cloud) q.mass += q.mass * 2f * pcKeeps * swells;
                        }
                    }
                }
                else
                {
                    // Thrown clear, or in a vacuum: nothing but gravity (and a little air, where there is any).
                    q.vy -= g * dt;
                    if (hold > 0f)
                    {
                        float keep = 1f / (1f + 0.35f * hold * dt);
                        q.vx *= keep; q.vy *= keep; q.vz *= keep;
                    }
                    q.r += q.grow * dt;
                }
                q.x += (q.vx + q.kx) * dt;
                q.y += (q.vy + q.ky) * dt;
                q.z += (q.vz + q.kz) * dt;

                if (floored)
                {
                    float floor = lie != null ? Height(lie, lieX0, lieZ0, lieInv, q.x, q.z) : gY - q.x * gSX - q.z * gSZ;
                    // (as low as a fire burning in a hollow, where the grid has it so: or the flame born at its foot was lifted back up
                    // to the plane within a tenth of a second, and floated over where it burns, whatever the grid stood its puffs on)
                    for (int ft = 0; ft < nFeet; ft++) floor = Hollow(floor, q.x - feet[ft].x, q.z - feet[ft].z, feet[ft], feetCell);
                    floor += q.r * 0.4f;
                    if (q.y < floor && grates > 0 && OverGrate(q.x, q.z))
                    {
                        // Over a launch pad's grate, what goes down goes on down, into the trench under it, out of sight: a
                        // flame's gas, and an engine's young smoke, which comes out again at the trench's ends (see Pads).
                        if (q.mass > 0f && q.y < floor - q.r * 0.4f - 1.5f) { q.life = -1f; continue; }
                    }
                    else if (q.y < floor)
                    {
                        if ((q.flags & DiesOnGround) != 0 && q.age > 0.15f) { ComeDown(ref q); if (q.life < 0f) continue; }
                        // Up out of the ground: at once if it is only just under, otherwise at a few metres a second.
                        float below = floor - q.y;
                        q.y += below < 0.3f ? below : 4f * dt > 0.3f ? 4f * dt : 0.3f;
                        // Which way the ground faces here: straight out of it is (-e, 1, -n), made one long.
                        float e = -gSX, n = -gSZ;
                        if (lie != null) Height(lie, lieX0, lieZ0, lieInv, q.x, q.z, out e, out n);
                        float slant = 1f / (1f + e * e + n * n);
                        // It cannot go on into the ground: what is left of its motion runs along it (and so, on a slope, down it).
                        float sinks = q.vy - q.vx * e - q.vz * n;
                        if (sinks < 0f) { sinks *= slant; q.vx += sinks * e; q.vy -= sinks; q.vz += sinks * n; }
                        float driven = q.ky - q.kx * e - q.kz * n;
                        // (An engine's jet stopped by the ground is stirred into the air about it all at once, and its smoke climbs
                        // off the ground the faster for there being so much of it together: as the smoke an engine lays on the
                        // ground itself is, see Vents.)
                        if (driven < -5f && (q.flags & Exhausted) != 0 && q.mass > 0f)
                        {
                            if (q.turb < 4f) q.turb = 4f;
                            if (q.rise < 1.2f) q.rise = 1.2f;
                            // (and off bare ground it raises dust, of the ground's own colour, and off water spray: a part of the puff,
                            // and so much more in it. Once.)
                            if ((q.flags & Raised) == 0 && (bare || wet))
                            {
                                q.flags |= Raised;
                                float raised = 0.25f + 0.35f * ((q.seed >> 8) & 255) * (1f / 255f), light = 0.8f + 0.35f * (q.seed & 255) * (1f / 255f);
                                float tr = wet ? 0.9f : dustR, tg = wet ? 0.92f : dustG, tb = wet ? 0.94f : dustB;
                                q.ar += (tr * light - q.ar) * raised; q.ag += (tg * light - q.ag) * raised; q.ab += (tb * light - q.ab) * raised;
                                q.mass *= 1f + raised;
                            }
                        }
                        if (driven < 0f)
                        {
                            // What a blast was driving into the ground goes out along the ground instead, as gas does (most
                            // of it; a little comes back up): the way it was already going along it, if it was going any way,
                            // and otherwise whichever way this bit of smoke happens to, so that what comes straight down
                            // spreads as a ring.
                            float part = driven * slant, tx = q.kx + part * e, ty = q.ky - part, tz = q.kz + part * n;
                            float down = -driven * Root(slant), along = Root(tx * tx + ty * ty + tz * tz);
                            if (along > 0.1f * down) { float more = 1f + 0.6f * down / along; tx *= more; ty *= more; tz *= more; }
                            else
                            {
                                float whichWay = (q.seed & 4095) * 0.0015339808f, east = Sin(whichWay + 1.5707963f) * 0.6f * down, north = Sin(whichWay) * 0.6f * down;
                                tx += east; ty += east * e + north * n; tz += north;
                            }
                            float back = 0.1f * down * Root(slant);
                            q.kx = tx - e * back; q.ky = ty + back; q.kz = tz - n * back;
                        }
                    }
                    else if (q.mass > 0f && q.rise < 0.3f && q.heat < 0.3f && (q.flags & (JetGas | Ballistic)) == 0 && q.age > 0.5f)
                    {
                        // Cool smoke low over the ground, where the ground falls away under it (2026-11-16): it goes down with the
                        // ground, at up to three metres a second, as the heavy smoke of a blast's surge runs down a bank. Until then
                        // it kept the height it was laid at: a blast on the launch pad's mound sent its black surge out level over
                        // the mound's edge, a slab with a straight underside standing in the air over the grass (the films of that
                        // day, raze3/fuel-by-pad). Within two and a half of its own radii of the ground, the less the higher; not
                        // what climbs of itself, is still hot, or is being carried up. (Every bit of the puffs' flags is taken:
                        // this goes by where the puff is, not by whether it has lain on the ground.)
                        float gap = q.y - floor, reach = 2.5f * q.r;
                        if (gap > 0f && gap < reach && q.vy + q.ky < 0.6f)
                        {
                            float down = 3f * (1f - gap / reach) * dt;
                            q.y -= gap < down ? gap : down;
                        }
                    }
                }

                float push = (q.kx < 0f ? -q.kx : q.kx) + (q.ky < 0f ? -q.ky : q.ky) + (q.kz < 0f ? -q.kz : q.kz);
                if (push < 0.002f) { q.kx = 0f; q.ky = 0f; q.kz = 0f; push = 0f; }      // (numbers this small slow the processor down)
                // (An engine's jet widens by how far it has really gone. The sum above, which is what a blast's puffs are
                // reckoned by, is that for a jet along one of the patch's axes and up to seven tenths more for one aslant:
                // a rocket's flame grew fatter as the rocket leaned over.)
                else if ((q.flags & Exhausted) != 0) push = Root(q.kx * q.kx + q.ky * q.ky + q.kz * q.kz);
                q.r += (0.02f + q.swell) * push * dt;
                if (q.r > rMost) q.r = rMost;
                // (Gas that cools fast, an engine's in a vacuum, cools by what a frame's time is worth whatever the frame rate: reckoned
                // the short way, it was hotter, and its plume twice as long, at thirty frames a second as at sixty.)
                // (An engine's burning gas in air cools by how far it has come, not by how long it has been out: it is the air it
                // has drawn in on the way that cools it. And a little by the clock besides, as if it were still going six metres
                // a second, so that what has all but stopped does not glow on. By the clock alone, with its far end slow, a flame
                // was white-hot nearly to its tip and a fifth longer.)
                float cools = (q.flags & (JetGas | Ballistic)) == JetGas ? q.cool * (push + 6f) * dt : q.cool * dt;
                q.heat *= cools < 0.08f ? 1f / (1f + cools) : (float)Math.Exp(-cools);
                if (q.heat < 0.002f) q.heat = 0f;
                // (in the way of something coming, and big: to be split before it gets here, see Wakes.cs)
                if (nAheads > 0 && q.mass > 0f && (q.flags & Split) == 0 && q.age > 0.1f && q.x > hLoX && q.x < hHiX && q.y > hLoY && q.y < hHiY && q.z > hLoZ && q.z < hHiZ)
                    InTheWay(ref q, i, ah, nAheads);
                q.roll += q.spin * dt;
                d[i].position = new Vector3(q.x, q.y, q.z);
                d[i].startSize = q.r * 2.5f;
                d[i].rotation = q.roll;

                // Where the smoke is drawn as a volume, that is all that is drawn of it. (The few particles that stray out of
                // the grid's box used to be drawn as sprites; but a sprite is a soft ball metres across, and from near by
                // even a few of them lay over the volume like a blurred copy of it.)
                if (volumed && q.kind != Loose) { d[i].startColor = new Color32(0, 0, 0, 0); d[i].startSize = 0f; continue; }
                const float mine = 1f;
                if (turn == 1 || fresh) Shade(ref q, sun);
                // (but a bit drawn by itself beside the volume, a burning piece's trail, in every frame: a streak of fire whose colour was
                // worked out in every other frame would be a part of the picture at half its frame rate)
                if ((turn & 1) != 0 && !fresh && !volumed) continue;

                // ---- how it looks (worked out every other frame; it changes slowly)
                float vx = q.x - cx, vy = q.y - cy, vz = q.z - cz;
                float far = (float)Math.Sqrt(vx * vx + vy * vy + vz * vz);
                float near = (far - 0.4f - 0.5f * q.r) / (1.2f + q.r);       // fades as the camera goes into it
                near = near < 0f ? 0f : near > 1f ? 1f : near;
                float fade = q.life - q.age < q.life * 0.22f ? (q.life - q.age) / (q.life * 0.22f) : 1f;
                if (q.fadeIn > 0f && q.age < q.fadeIn) fade *= q.age / q.fadeIn;

                float soot = q.heat > 0.5f ? 0f : q.heat < 0.12f ? 1f : (0.5f - q.heat) * 2.6316f;   // smoke shows as the flame dies
                float tau = q.mass / (q.r * q.r);
                float hides = (1f - 1f / (1f + tau + 0.5f * tau * tau)) * soot * fade;
                float spread = q.born * 1.6f / q.r;
                float burns = q.flame * (q.heat < 0.02f ? 0f : q.heat > 0.3f ? 1f : (q.heat - 0.02f) * 3.5714f) * (q.mass > 0f ? 1f : fade) * (spread < 1f ? spread * spread : 1f);

                if (!volumed && q.tile < 8 && tau < 0.28f && q.heat <= 0f && q.mass > 0f && q.age > 8f)
                {
                    // Smoke this thin has been pulled into strings by now: show it as a wisp.
                    q.tile = (byte)(8 + (q.seed & 3));
                    d[i].remainingLifetime = 1000f * (1f - (q.tile + 0.5f) / 16f);
                }
                float cr = 0f, cg = 0f, cb = 0f;
                if (hides > 0.002f)
                {
                    // Sunlight that got through the cloud to here (and a little that scattered round), sky, and firelight.
                    float direct = q.lit * 0.72f + 0.28f * (float)Math.Sqrt(Math.Sqrt(q.lit));
                    float toSun = (vx * sx + vy * sy + vz * sz) / (far + 1e-3f);
                    if (toSun > 0f) { float t4 = toSun * toSun; direct *= 1f + 1.5f * t4 * t4 * (1f - hides); }   // thin smoke in front of the sun shines
                    float open = 0.35f + 0.65f * q.sky;
                    // Beside a fire the eye is taken up by the fire: the daylight on the smoke there counts for little.
                    float dazzle = 1f - 0.85f * (q.glow > 2.5f ? 1f : q.glow * 0.4f);
                    direct *= dazzle; open *= dazzle;
                    // Thinned out, dark smoke looks paler: more of the light gets back out of it.
                    float pale = tau < 1f && q.ar < 0.2f ? 0.5f * (1f - tau) * (0.2f - q.ar) : 0f;
                    cr = (float)Math.Sqrt((q.ar + pale) * (sR * direct + aR * open + fR * q.glow)) * hides;
                    cg = (float)Math.Sqrt((q.ag + pale) * (sG * direct + aG * open + fG * q.glow)) * hides;
                    cb = (float)Math.Sqrt((q.ab + pale) * (sB * direct + aB * open + fB * q.glow)) * hides;
                }
                float covers = hides;
                if (burns > 0.002f)
                {
                    float h = q.heat > 1f ? 5f : q.heat * 5f;
                    int key = (int)h;
                    if (key > 4) key = 4;
                    float mix = h - key;
                    int at = (q.tint * 6 + key) * 3;
                    float bright = burns * 0.62f;
                    cr += (flames[at] + (flames[at + 3] - flames[at]) * mix) * bright;
                    cg += (flames[at + 1] + (flames[at + 4] - flames[at + 1]) * mix) * bright;
                    cb += (flames[at + 2] + (flames[at + 5] - flames[at + 2]) * mix) * bright;
                    covers += 0.38f * burns * (1f - hides);
                }
                float show = near * mine;
                covers *= show;
                // The shader draws colour x alpha and hides alpha squared, so both get the root of what is wanted.
                float av = (float)Math.Sqrt(covers), scaleUp = av > 1e-3f ? show * 255f / av : 0f;
                cr *= scaleUp; cg *= scaleUp; cb *= scaleUp;
                d[i].startColor = new Color32((byte)(cr > 255f ? 255f : cr), (byte)(cg > 255f ? 255f : cg), (byte)(cb > 255f ? 255f : cb), (byte)(av * 255f));
            }
        }

        /// <summary>How many kinds of fire there are (see Flames, Plumes), and the one that is air made to glow at re-entry (see Plasma).</summary>
        internal const int FireKinds = 11;
        internal const byte PlasmaKind = 8;
        /// <summary>(Since 0.8.0.) A jet's afterburner, and a kerosene engine's igniter at the moment it starts (see Plumes).</summary>
        internal const byte AfterburnerKind = 9, IgniterKind = 10;

        // Flame colours as they look on the screen, coolest to hottest, six steps for each kind of fire:
        // fuel, solid propellant and burning metal, monopropellant, electrical, hydrogen; and, for engines' flames alone,
        // methane, the fuels that keep (a small upper-stage engine's), and gas heated by a reactor; and (since 0.7.0) air made
        // to glow by a craft coming into it fast: white and pale gold where hottest, orange, then the pink-violet of nitrogen's
        // own light where it is thin and cooling (see Plasma).
        // (Since 0.8.0: a jet's afterburner, violet through salmon to yellow-white; a kerosene engine's igniter, green.)
        static readonly float[] Flames =
        {
            0f, 0f, 0f,   0.55f, 0.10f, 0.02f,   1.00f, 0.36f, 0.06f,   1.00f, 0.62f, 0.16f,   1.00f, 0.84f, 0.42f,   1.00f, 0.95f, 0.74f,
            0f, 0f, 0f,   0.60f, 0.16f, 0.04f,   1.00f, 0.50f, 0.14f,   1.00f, 0.78f, 0.40f,   1.00f, 0.93f, 0.70f,   1.00f, 0.98f, 0.90f,
            0f, 0f, 0f,   0.35f, 0.20f, 0.06f,   0.80f, 0.62f, 0.25f,   0.95f, 0.85f, 0.50f,   1.00f, 0.95f, 0.75f,   1.00f, 0.98f, 0.90f,
            0f, 0f, 0f,   0.06f, 0.10f, 0.45f,   0.20f, 0.35f, 0.90f,   0.45f, 0.65f, 1.00f,   0.75f, 0.88f, 1.00f,   0.92f, 0.97f, 1.00f,
            0f, 0f, 0f,   0.10f, 0.10f, 0.25f,   0.30f, 0.32f, 0.60f,   0.55f, 0.60f, 0.85f,   0.80f, 0.85f, 1.00f,   0.95f, 0.97f, 1.00f,
            0f, 0f, 0f,   0.14f, 0.08f, 0.30f,   0.38f, 0.26f, 0.66f,   0.66f, 0.50f, 0.90f,   0.90f, 0.78f, 1.00f,   1.00f, 0.93f, 1.00f,
            0f, 0f, 0f,   0.32f, 0.10f, 0.08f,   0.70f, 0.32f, 0.24f,   0.92f, 0.56f, 0.44f,   1.00f, 0.80f, 0.68f,   1.00f, 0.94f, 0.88f,
            0f, 0f, 0f,   0.30f, 0.06f, 0.04f,   0.62f, 0.18f, 0.10f,   0.85f, 0.38f, 0.22f,   1.00f, 0.62f, 0.42f,   1.00f, 0.82f, 0.66f,
            0f, 0f, 0f,   0.42f, 0.06f, 0.24f,   0.85f, 0.22f, 0.30f,   1.00f, 0.45f, 0.24f,   1.00f, 0.68f, 0.38f,   1.00f, 0.88f, 0.70f,
            0f, 0f, 0f,   0.12f, 0.06f, 0.25f,   0.35f, 0.20f, 0.60f,   0.85f, 0.45f, 0.45f,   1.00f, 0.72f, 0.42f,   1.00f, 0.92f, 0.75f,
            0f, 0f, 0f,   0.05f, 0.25f, 0.05f,   0.15f, 0.60f, 0.12f,   0.35f, 0.90f, 0.25f,   0.65f, 1.00f, 0.50f,   0.88f, 1.00f, 0.80f,
        };

        /// <summary>Which of two families a kind of fire is of, the yellow or the blue: one patch of air shows its fire in the colours of one kind, and those of a family are near enough alike to share one.</summary>
        public static int Family(int kind) => kind >= 3 && kind <= 6 ? 1 : 0;
        /// <summary>The family of the flames in a patch that goes along with a ship (see Family).</summary>
        public int FlameFamily { get; private set; }

        static float[] Sines()
        {
            var table = new float[4096];
            for (int n = 0; n < table.Length; n++) table[n] = (float)Math.Sin(n * (2.0 * Math.PI / table.Length));
            return table;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float Sin(float angle) => sine[(int)(angle * 651.8986f) & 4095];

        // A quick source of chance, for the loops that run once for every bit laid (an engine's gas, thousands a frame where
        // a ship has many engines): Unity's Random is a call out of the managed code, and in the game's runtime here each one
        // cost as much as a page of arithmetic. (Marsaglia's xorshift: its numbers are as even as these uses need.)
        uint luck;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        uint LuckBits()
        {
            uint x = luck;
            if (x == 0u) x = (uint)GetHashCode() * 2654435761u | 1u;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            luck = x;
            return x;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float Luck(float a, float b) => a + (b - a) * ((LuckBits() >> 8) * (1f / 16777216f));
        /// <summary>A way, every way as likely (see LuckBits): as far up the axis as a flat chance has it, and round it at a chance.</summary>
        Vector3 LuckSphere()
        {
            float z = Luck(-1f, 1f), turn = Luck(0f, 2f * Mathf.PI), s = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
            return new Vector3(s * Mathf.Cos(turn), s * Mathf.Sin(turn), z);
        }

        // ================================================================== light through the cloud

        const int G = 64, G2 = G * G, G3 = G * G * G;
        const int Levels = 4;                                    // the grid itself, and three coarser ones for what is too wide to be put on it cheaply
        const int A = 32, A3 = A * A * A;                        // the grid of how much smoke there is round about each place
        const float Thickest = 3f, ThickestFlame = 1.2f;         // what the fullest values in the volume mean, per metre
        // (Room the C# below works in. Where the grids are made by the library instead, see Native, none of it is ever allotted: see NeedRoom.)
        float[][] field;
        float[] thick => field[0];                               // how much the smoke in each cell blocks, per metre
        float[] pale => field[1];                                // the same, times how light the smoke itself is
        float[] dusty => field[2];                               // the same, times how much of it is dust
        float[] flaming => field[3];                             // how much the flame in each cell blocks, per metre
        float[] hotness => field[4];                             // the same, times how hot it is
        float[][][] wide;                                        // the same five on grids of half, a quarter and an eighth as many cells each way
        float[][][][] apart = new float[0][][][];                // what each thread puts on those coarser grids, kept apart until they are added up
        float[][][] spare;
        readonly bool[] wideUsed = new bool[Levels];
        float[] sunThrough = Spares.Take<float>(G3), skyThrough = Spares.Take<float>(G3), sunNext = Spares.Take<float>(G3), skyNext = Spares.Take<float>(G3);      // how much smoke lies between each cell and the sun, and the open sky (the grids from those of patches that have ended, where there are any: see Spares)
        readonly Color32[] cellsA = Spares.Take<Color32>(G3), cellsB = Spares.Take<Color32>(G3), cellsC = Spares.Take<Color32>(A3);
        readonly Color32[] cellsD = Spares.Take<Color32>(A3);
        readonly byte[] cellsClear = Spares.Take<byte>(A3);
        byte[] clearWork;
        readonly Action<int> clearLayer;
        readonly ushort[][] cellsRest = new ushort[5][];
        float[] anything, roundSmoke, roundPale, roundDust;
        float[][] layers;
        float gx0, gy0, gz0, gix, giy, giz;
        // A grid's box lies along the site's own axes: east, up, north. That suits a cloud, which is as wide one way
        // as another. An engine's trail is a line, and as a rule it lies along none of them: a rocket climbing at
        // forty-five degrees leaves three hundred metres of smoke ten metres wide across the diagonal of a box two
        // hundred metres square, whose cells are then metres across, and nothing can be put on a grid finer than
        // its cells: the trail came out a blur thirty metres wide with the rocket inside it. So the grid of a patch
        // of air that an engine going fast begins is turned, once and for good, to lie along the way the engine is
        // going: the long way of the box is along the trail and its cells across the trail are as fine as the trail
        // is narrow. Everything about the smoke itself stays in the site's axes (up is still up for it, and the wind
        // still blows from where it blows); only the copy of it that a grid is made from is turned (see Lighting),
        // and with it everything the shader is told about places in the box.
        //
        // A trail's grid is turned once. The grid of a ship's flames (a patch that goes along with the ship) is turned
        // afresh for every grid, to lie along the jets as the ship now points: so there are three of everything here,
        // the way the next grid is to lie, the way the one being made lies, and the way the one in use lies.
        bool turned, lightTurned, wantTurned, turnDecided, litOnce;
        bool blasted;                                             // whether anything has ever blown up here (a patch of air may hold an engine's smoke and nothing else)
        Vector3 turnX = Vector3.right, turnY = Vector3.up, turnZ = Vector3.forward;      // the grid's three axes, in the site's: of the grid in use,
        Vector3 lightX = Vector3.right, lightY = Vector3.up, lightZ = Vector3.forward;   // of the grid being made,
        Vector3 wantX = Vector3.right, wantY = Vector3.up, wantZ = Vector3.forward;      // and of the next
        Vector3 gridSun, gridUp = Vector3.up;                     // towards the sun and towards the sky in the grid's axes, for the grid being worked out
        float ventedAt;
        readonly bool riding;                                     // this patch goes along with a ship (see Frame)
        Vector3 ridesGoing;                                       // and how fast, over the ground, in its own axes
        Vector3 jolt;                                             // by how much the patch's own speed over the ground changed in the last step (see Jolt)
        Vector3d rodeB, rodeGoingB;                               // where its middle was over the ground a step ago, and how fast it was going, in the body's own axes
        bool rode;

        /// <summary>Whether this patch goes along with a ship, and with what.</summary>
        public bool Riding => riding;

        /// <summary>
        /// (Since 2026-10-25.) Whether fire burns in the open in this patch now: a fireball of the last few seconds, a fire on the
        /// ground, burning wreckage, a burning ship's fire (see TuneFire).
        /// </summary>
        public bool Burning => !riding && (fireCount > 0 || fragCount > 0 || time - fireballAt < fireballFor || time - blazeSeen < 1f);
        /// <summary>
        /// (Since 2026-11-19.) Whether this patch's smoke is a launch's steam with nothing burning in it, lit by its rocket's flame as
        /// an engine's own smoke is: see TuneFire. By night as by day: NASA's photograph of a Falcon 9 by night (KSC-20261013-PH-SPX01_0004)
        /// has its steam amber all over, bright parts 237,192,131 and the middling 201,147,85, its shade brown; lit so, ours is
        /// 238,202,132 and 199,154,105 (`lift_night_new`). Lit as round a fire by night, as by day until then, its far parts were grey,
        /// 119,114,111 (`lift_night_fold`). Its shade is still too little: a fifth of the photograph's steam is brown shade, a
        /// twentieth of ours (the flame's light on an engine's smoke is not stopped by the smoke between, see volume.glsl).
        /// </summary>
        bool SteamLit => trenches.Count > 0 && !Burning && Settings.TestPadLamp != 1f;
        /// <summary>
        /// How much a launch's steam stops its rocket's flame's light on the way through it, as a share of what so much steam would
        /// stop along a straight line: half a fire in the open's smoke's (0.04), since steam is water, which sends light on where
        /// soot takes it in. Nought until 2026-11-20: the flame lit all its steam by its distance alone, and by night the cloud by
        /// it was one even cream, a tenth of it in shade at 4 s where a quarter of the steam in NASA's photograph of a Falcon 9 by
        /// night (KSC-20261013-PH-SPX01_0004) is brown shade; now 38 % (`lift20_st0`, `_st0.01`, `_st0.02`, `_st0.04`). The eye
        /// is dazzled by the flame as near as it is all the same, so steam the light does not reach goes dark, not the grey of the
        /// floodlights (see volume.glsl). By day nothing to be seen: the daylight on the steam is most of its light
        /// (`liftday20_st0`, `_st0.02`). Settings.TrySteamStops another. (That photograph's quarter in shade, found later the same
        /// morning, was mostly the haze round the flame, not steam: the box measured took it in. Steam for steam (`farbillows.py`),
        /// the stopping alone made the billows further off darker and greyer, 155,113,75 in shade to 115,90,74; with the flame's
        /// light on the steam stronger by night since then (SteamNight), they are the photograph's brown, and the stopping gives them
        /// some of their shade.) 0.03 since the evening of 2026-11-20, with the flame's light sent on inside the steam to what the
        /// straight way does not reach (SteamScatter); 0.05 and 0.07 with it darkened the whole cloud (`steam_tone.sh`).
        /// </summary>
        const float SteamStops = 0.03f;

        /// <summary>
        /// A launch's steam by night: its flame's light on it so many times as strong as by day (SteamNight; other smoke's fires'
        /// 2.5, see FireGain), so that it reaches further, and at its strongest, by the flame, so much of what it is by day
        /// (SteamNightLevel); both going over to the day's as the daylight comes. Since 2026-11-20. At 2.5 and 1, as the fires'
        /// light on other smoke, the billows away from the flame had too little of its light, and the floodlights' blue-white and
        /// the night sky greyed them: at 4 s 115,90,74 in shade and 141,106,77 lit, where those of NASA's photograph of a Falcon 9
        /// by night (KSC-20261013-PH-SPX01_0004), steam for steam (`farbillows.py`), are 161 to 165,109 to 113,51 to 60 and 221 to
        /// 229,174 to 181,111 to 119. Now 149 to 154,100 to 103,46 to 49 and 195 to 201,136 to 142,50 to 52 (three films:
        /// `lift20_lvl10_0.6`, `lift20_steam10a`, `_steam10b`; `steam_level.sh`, `steam_night.sh`). The steam by the flame at the
        /// top of the picture is as much of the cloud as before or a little more (`toptone.py`: 11 to 17 % at 4 s, 11 to 13 %
        /// before; the photograph's 2.5 %), and the photograph's amber now, 252,227 to 230,154 to 163 against its 253,222,160,
        /// where it was cream, 253,235 to 237,184 to 190. Stronger and less bright still (16 and 0.4) brought that share down to
        /// the photograph's, but the billows away from the flame went a deep orange. Their lit tops are a deeper gold than the
        /// photograph's cream as it is: a camera's tone curve takes the colour out of what is bright, and ours only out of what is
        /// over the top (see Shoulder). By day as before. TryW and Settings.TrySteamLevel others. 20 and 0.5 since the evening of
        /// 2026-11-20 (10 and 0.6 until then), with the light sent on inside the steam and a camera's tone curve: see SteamScatter.
        /// </summary>
        const float SteamNight = 20f, SteamNightLevel = 0.5f;

        /// <summary>
        /// A launch's steam by night, since the evening of 2026-11-20 (all nought until then): how much of its flame's light it
        /// sends on inside itself to the parts the straight way does not reach (SteamScatter), as so much of the straight way's
        /// light, and how far that goes (SteamReach, as a share of the straight way's stopping); how much of the top of the
        /// picture's range a camera's tone curve bends, colour by colour (SteamKnee); and how much whiter the flame's light the
        /// straight way is than what comes round through the steam (SteamWhite). All go over to nothing as the daylight comes.
        /// Before, by NASA's photograph of a Falcon 9 by night (KSC-20261013-PH-SPX01_0004), the steam by the flame was a cream
        /// burnt out at the top of the picture, 14 % of it at red 250 or more at 4 s against the photograph's 2.5 % (`toptone.py`),
        /// and the billows away from it a deep gold, 199,140,52 lit and 156,103,45 in shade (`farbillows.py`), where the
        /// photograph's are 221 to 229,174 to 181,111 to 119 and 161 to 165,109 to 113,51 to 60. A camera bends the top of its
        /// range colour by colour, so the brightest steam is cream, not burnt out; the steam sends the flame's light on into
        /// itself, so the far side of a billow is a brown, not black; and the flame's light straight from it is whiter than what
        /// has come round through the steam, so the lit tops are paler than the shade. Now (with SteamNight 20, SteamNightLevel
        /// 0.5 and SteamStops 0.03) 1.9 % at the top, the billows away from the flame 195,163,98 lit and 172,125,61 in shade, and
        /// the cloud by the flame 217,201,160 and 194,175,130 against the photograph's 228 to 229,191 to 199,150 to 174 and 189 to
        /// 200,143 to 160,97 to 126 (`lift20_tone_0.6_0.25_0.35_0.5_0.03_w0.4_g20`; `steam_tone.sh`; the sheet
        /// 20-night-steam-cream-tops-brown-shade.jpg). Still short of the photograph: the far billows' lit tops (195 against 225)
        /// and so the light between them and their shade (Settings.TrySteamScatter, TrySteamReach, TrySteamKnee and TrySteamWhite
        /// others).
        /// </summary>
        const float SteamScatter = 0.6f, SteamReach = 0.25f, SteamKnee = 0.35f, SteamWhite = 0.4f;
        /// <summary>(The last frame this patch's flames were walked whole: see Layers.ForCamera.)</summary>
        public int FlamesWholeAt = -10;

        /// <summary>
        /// (Since 2026-10-25.) Where on the camera's picture this patch's flames are now, a rectangle (0 to 1 each way, from its
        /// bottom left corner) round the fires on the ground up to their flames' height and a fireball of the last few seconds, with
        /// a margin; false where none burns, or any corner is behind the camera. There the flames are walked whole, by themselves,
        /// and the walk at half size and the picture leave the rectangle to that walk (see Layers.ForCamera, _VolHole in volume.glsl
        /// and _VolHoleA in layers.glsl). A flame's tongues are a few pixels wide, and enlarged from half size they were a blur of
        /// colour, as a ship's flame was before it was drawn whole: the explosions' fire was "a warm orange glow"
        /// to the owner (2026-10-10), "a glowing volumetric orb" (2026-10-17), and "still the fire doesn't really look like fire"
        /// (2026-10-25), each time after its pattern had been made more like flame. Only the flames' rectangle: walked whole, the
        /// patch's whole box (its smoke too) covered the screen from a fire 60 to 220 m off, and would have cost four times as much.
        /// </summary>
        public bool FlameRect(Matrix4x4 view, out Vector4 rect)
        {
            rect = Vector4.zero;
#if DEV
            FlameWhy = "not burning";
#endif
            if (!Burning || t == null) return false;
            Vector3 lo = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), hi = -lo;
            for (int n = 0; n < fireCount; n++)
            {
                Fire f = fires[n];
                float wide = 1.3f * f.r;
                lo = Vector3.Min(lo, new Vector3(f.x - wide, f.y - 0.3f * f.r, f.z - wide));
                hi = Vector3.Max(hi, new Vector3(f.x + wide, f.y + f.tall + f.r, f.z + wide));
            }
            // (Not the burning wreckage thrown out of a blast: it flies a hundred metres and more each way in a second or two, and the
            // rectangle round it all took in the whole sky, the camera too. Small streaks, they are walked at half size with the smoke.)
            float since = time - fireballAt;
            if (since < 4f)
            {
                // (it swells to half again its radius and rises at about 1.4 root R a second: see Rise)
                float r = 1.6f * fireballR, up = 1.4f * Mathf.Sqrt(Mathf.Max(fireballR, 0.1f)) * since;
                lo = Vector3.Min(lo, new Vector3(fireballC.x - r, fireballC.y - 0.5f * fireballR, fireballC.z - r));
                hi = Vector3.Max(hi, new Vector3(fireballC.x + r, fireballC.y + up + r, fireballC.z + r));
            }
#if DEV
            FlameWhy = "no fire on the ground or young fireball (fires " + fireCount + ", burning wreckage " + fragCount + ", fireball " + (time - fireballAt).ToString("F1") + " s ago)";
#endif
            if (lo.x > hi.x) return false;
#if DEV
            FlameWhy = "from " + lo.ToString("F1") + " to " + hi.ToString("F1") + " (the root at " + t.position.ToString("F0") + ")";
#endif
            Vector2 a = new Vector2(float.MaxValue, float.MaxValue), b = -a;
            for (int k = 0; k < 8; k++)
            {
                Vector3 corner = new Vector3((k & 1) == 0 ? lo.x : hi.x, (k & 2) == 0 ? lo.y : hi.y, (k & 4) == 0 ? lo.z : hi.z);
                Vector3 w = t.TransformPoint(corner);
                Vector4 c = view * new Vector4(w.x, w.y, w.z, 1f);
                if (c.w <= 0.01f)
                {
#if DEV
                    FlameWhy += ": a corner behind the camera, " + w.ToString("F0");
#endif
                    return false;
                }
                Vector2 at = new Vector2(c.x / c.w * 0.5f + 0.5f, c.y / c.w * 0.5f + 0.5f);
                a = Vector2.Min(a, at); b = Vector2.Max(b, at);
            }
            // (a margin of a twentieth of its size and two pixels' worth, so that the edge lies in smoke, not in a tongue)
            Vector2 margin = (b - a) * 0.05f + new Vector2(0.003f, 0.005f);
            a -= margin; b += margin;
            a = Vector2.Max(a, Vector2.zero); b = Vector2.Min(b, Vector2.one);
            if (b.x <= a.x || b.y <= a.y)
            {
#if DEV
                FlameWhy += ": off the picture";
#endif
                return false;
            }
            rect = new Vector4(a.x, a.y, b.x, b.y);
#if DEV
            FlameWhy += ": " + rect.ToString("F2");
#endif
            return true;
        }
#if DEV
        internal static string FlameWhy = "";
#endif

        /// <summary>(Since 2026-10-25.) The patch's walk at the screen's own size, for its flames' own walk (see FlameRect): what the
        /// walk at half size is given otherwise.</summary>
        public void Whole(MaterialPropertyBlock b)
        {
            b.SetVector(gridNote, wholeGrid);
            b.SetVector(paramsNote, wholeParams);
            b.SetVector(peakNote, wholePeak);
        }
        Vector4 wholeGrid, wholeParams, wholePeak, halfGrid, halfParams, halfPeak;

        /// <summary>
        /// (Since 2026-11-04; Layers, as a ship's patch is drawn into the ships' picture.) Its walk set for that picture at the size it is
        /// drawn at this frame, half or whole. Most frames this changes nothing: TuneVolume sets the same three every frame, in Step,
        /// from Layers.ShipsHalf as the frame before left it, which is what Layers draws the ships' picture at this frame (shipsHalfNow).
        /// It is for the frames with no Step: the game paused, or a frame of no length (Air.LateUpdate goes no further then), while the
        /// camera can still be turned and the ships' picture go to half size or back. Walked at half size into a whole picture, the
        /// scene's depth was read from the wrong pixels and the smoke cut by it, as if seen through the ground, for as long as the pause
        /// lasted; walked whole into a half picture, dearer and without the near and far by turns the enlarging leans on. (So it is no
        /// cure for a flash while the game runs: a flip there was always walked at the right size.) None before its first grid is
        /// shown. (The sizes as TuneVolume sets them for a ship's patch; halved, which only the walk without Layers reads, is left as it was.)
        /// </summary>
        public void WalkShips(bool halfSize)
        {
            if (wholeGrid.x < 1f) return;
            boxMaterial.SetVector(gridNote, halfSize ? halfGrid : wholeGrid);
            boxMaterial.SetVector(paramsNote, halfSize ? halfParams : wholeParams);
            boxMaterial.SetVector(peakNote, halfSize ? halfPeak : wholePeak);
        }
        static readonly int gridNote = Shader.PropertyToID("_VolGrid"), paramsNote = Shader.PropertyToID("_VolParams"), peakNote = Shader.PropertyToID("_VolPeak");
        Vector3 fireballC;                       // (where the biggest blast of the last few seconds was, for its flames' rectangle: see FlameRect)
        /// <summary>Whether there is no air here to hold smoke. (A ship's patch then draws none of its engines' young smoke, and their trail is laid straight from the nozzle: young smoke in a vacuum's patch, as it was tried, went by the ship faster than the patch's grid is made, and showed as a string of beads.)</summary>
        public bool Airless => vacuum;
        /// <summary>Whether a ship's patch has held a flame yet (or only its young smoke).</summary>
        public bool HasFlame => hasFlame;
        bool hasFlame;
        public Transform Rides => frame.rides;

        Vector3 ToGrid(Vector3 s) => turned ? new Vector3(turnX.x * s.x + turnX.y * s.y + turnX.z * s.z, turnY.x * s.x + turnY.y * s.y + turnY.z * s.z, turnZ.x * s.x + turnZ.y * s.y + turnZ.z * s.z) : s;
        Vector3 FromGrid(Vector3 g) => turned ? turnX * g.x + turnY * g.y + turnZ * g.z : g;

        /// <summary>Turn this site's grid so that one of its axes lies along this way: the one that is nearest to it already, so that it is turned as little as may be.</summary>
        void TurnAlong(Vector3 way)
        {
            float x = Mathf.Abs(way.x), y = Mathf.Abs(way.y), z = Mathf.Abs(way.z);
            Vector3 axis = x >= y && x >= z ? new Vector3(Mathf.Sign(way.x), 0f, 0f) : y >= z ? new Vector3(0f, Mathf.Sign(way.y), 0f) : new Vector3(0f, 0f, Mathf.Sign(way.z));
            if (Vector3.Dot(way, axis) > 0.9962f) { wantTurned = false; return; }          // (within five degrees of one already)
            Quaternion back = Quaternion.Inverse(Quaternion.FromToRotation(way, axis));
            wantX = back * Vector3.right; wantY = back * Vector3.up; wantZ = back * Vector3.forward;
            wantTurned = true;
        }

        /// <summary>
        /// A patch that goes along with a ship is fixed to a point on it, and that point's speed over the ground changes: as
        /// the ship gathers speed, and above all as it turns, when its tail swings one way and its nose the other. What is
        /// in the patch is gas in the air, and none of that is the gas's business: it goes on as it was going. So by as much
        /// as the patch's own speed has changed in a step, everything in it is going the other way, as the patch sees it.
        /// (Without this the patch carried its gas along with every swing of the tail: a flame turned with its ship as one
        /// piece.) Found from where the patch's middle is over the ground, step by step, in the body's own axes, which no
        /// shifting of the scene's coordinates disturbs. A jump (the ship put somewhere else, the scene loaded) is not a
        /// change of speed, and is let pass.
        /// </summary>
        void Jolt(float dt)
        {
            jolt = Vector3.zero;
            if (!frame.Riding || dt < 1e-4f || dt > 0.2f) { rode = false; return; }
            Vector3d nowB = body.GetRelSurfacePosition(frame.origin);
            if (!rode) { rodeB = nowB; rodeGoingB = Vector3d.zero; rode = true; settled = 0; return; }
            Vector3d goingB = (nowB - rodeB) / dt;
            Vector3d changeB = goingB - rodeGoingB;
            rodeB = nowB; rodeGoingB = goingB;
            // (the first step has no speed before it to set against; and more than this in one step is no ship's doing)
            if (settled < 2) { settled++; return; }
            if (changeB.sqrMagnitude > 12.0 * 12.0) { settled = 0; return; }
            jolt = frame.DirToLocal(body.BodyFrame.LocalToWorld(changeB.xzy).xzy);
        }
        int settled;

        /// <summary>
        /// What is under a patch that goes along with a ship, looked for afresh every frame: the ground or the sea, as a
        /// level (or sloping) plane. (A patch that stays where it is sounds the ground all about it, once: see Survey.)
        /// </summary>
        void Under()
        {
            if (!frame.Riding) return;                              // (the ship is gone: the ground stays where it was last found)
            Vector3 from = (Vector3)frame.origin, up = (Vector3)frame.up, point = from, normal = up;
            bool any = false;
            float below = float.MaxValue;
            if (Physics.Raycast(from + up * 3f, -up, out RaycastHit hit, 163f, 1 << 15, QueryTriggerInteraction.Ignore)) { any = true; below = hit.distance - 3f; point = hit.point; normal = hit.normal; }
            if (body.ocean)
            {
                double altitude = body.GetAltitude(frame.origin);
                if (altitude < 160.0 && altitude < below) { any = true; point = from - up * (float)altitude; normal = up; }
            }
            hasGround = any;
            if (!any) return;
            // (What the ground there is, now and then: what an engine's jet raises off it, see the mover. Paving gives nothing.)
            if (time >= nextGroundKind)
            {
                nextGroundKind = time + 0.5f;
                bool sea = body.ocean && below > (float)body.GetAltitude(frame.origin) - 0.5f;
                bool paved = !sea && hit.collider != null && (hit.collider.GetComponentInParent<PQSCity>() != null || hit.collider.GetComponentInParent<PQSCity2>() != null);
                groundWet = sea; groundBare = !sea && !paved;
                if (groundBare)
                {
                    Color seen = Plan.Ground(body, (Vector3d)point, false);
                    groundDust = new Color(seen.r * seen.r * 1.2f, seen.g * seen.g * 1.2f, seen.b * seen.b * 1.2f);
                }
            }
            Vector3 at = frame.ToLocal((Vector3d)point), n = frame.DirToLocal((Vector3d)normal);
            if (n.y < 0.35f) n = Vector3.up;                        // a wall or a cliff: treat it as level
            groundSX = Mathf.Clamp(n.x / n.y, -0.5f, 0.5f);
            groundSZ = Mathf.Clamp(n.z / n.y, -0.5f, 0.5f);
            groundY = at.y + groundSX * at.x + groundSZ * at.z;
        }
        float nextGroundKind;                                     // (when a ship's patch next looks at what the ground under it is: see Under)
        float nx0, ny0, nz0, nx1, ny1, nz1, nix, niy, niz;       // the grid being worked out
        float cellNow, cellNext;                                  // the smallest side of a cell, metres
        float ax0, ay0, az0, ax1, ay1, az1;                       // the box round every particle, as last worked out
        long lightTook;
        bool gridReady, nextReady;
        int lightCount, lightParts;
        float lightDue, lightTime, lightBefore = -1f, lightRepeat = 9f;     // when the grid in hand was started, when the one before was, and the size of the detail then
        Task lighting;
        readonly Action lightBody;
        // ---- where the smoke "was", and which way it is going (see Afresh and Carry)
        const int Reckonings = 6;                                 // three for the big billows (0 to 2), three for the small (3 to 5)
        const int Counts = 4 + 3 * Reckonings;                    // on the coarser grid, for each cell: how much is there; its velocity; how far it is from where it "was", by each reckoning;
        const int Rate = Counts + Reckonings;                     // how much each reckoning counts for there; and how fast the smoke there is going through its round
        const int Carried = Rate + 1;
        // A round of turns is the time the big billows' three sets take to begin afresh once each (the small ones go
        // round twice in that time). How long a round lasts is each bit of smoke's own affair (see Afresh): one of
        // seven lengths, each twice the one before, from just over half a second to just over half a minute.
        const int Octaves = 7;
        const float QuickestRound = 0.59375f, LongestRound = 38f;
        const float UsualRound = 2.8f;                            // (what every round used to last: for testing against)
        static readonly float[] PerRound = { 1f / 0.59375f, 1f / 1.1875f, 1f / 2.375f, 1f / 4.75f, 1f / 9.5f, 1f / 19f, 1f / 38f };      // rounds a second, for each of the seven
        // How far out of shape the air may pull a set of billows in one round: by its own size and half as much again.
        // Smoke on a round in which it is pulled further than that goes over to the next quicker; smoke pulled less
        // than a third as far as that goes over to the next slower (in which it is then pulled two thirds as far: well
        // inside, so that smoke the air cannot make up its mind about stays where it is).
        // (Tried from 0.8 to 2.4. With more, calm smoke keeps its billows longer, but in the half minute after a fire
        // goes out, while the smoke is settling on to slower rounds, more of it shows them drawn out: twice their
        // length or more for a twentieth of it at 1, a tenth at 1.5, a sixth at 2.)
        const float Bearable = 1.5f;
        const float Lenient = 0.3f;
        // An engine's smoke, since 2026-11-22. The owner, of Rocket Smoke's liftoff loop: "The texture on it or whatever moves so
        // fast, and it's kind of jittery. It morphs so fast, and it doesn't behave like real smoke." Measured by
        // tools/motion/churn.py (how much of the texture is still there so many frames on, once its motion is allowed for) on the
        // pad's cloud 5 to 10 s into the liftoff (pages.py rs_liftoff), and on NASA's film of the Demo-2 launch from the berm: the
        // real cloud kept 0.94 of itself over 8 frames and 0.86 over 32; ours 0.66 and 0.62. The blast-driven smoke's strain at
        // the cells asked for rounds of 0.6 to 1.2 s, and one set of billows dissolving into the next so often was most of
        // what the eye saw: with the smoke held still and its billows going on with their turns, the picture kept 0.76 over 8
        // frames. Rounds four times as long by the strain alone kept 0.70, the billows then drawn out by the smoke's own going.
        // So an engine's smoke turns no quicker than once in EngineRound in the air (RidingRound in a ship's patch, where it is
        // young and pours out at a hundred metres a second), goes over to a slower round more readily (EngineLenient), is
        // stirred by the eddies at EngineStir of what the rest is (the jets stir it at up to 8 m/s, and its lumps were shuffled
        // about by that), and its billows are drawn larger (EngineBigBillows). All four (`rsbaked1`): 0.85 over 8 frames and 0.74
        // over 32, and from 2 to 5 s, while the cloud spreads, 0.88 and 0.79 where it had kept 0.73 and 0.69. Rounds of 4.75 s
        // kept 0.91 and 0.76, but drew the spreading cloud's edge out into flat streaks (`rslonger`); stirred at 0.15, nothing
        // more kept (`rsstir15`, TryEngineRound, TryRidingRound, TryLenient and TryStir others).
        const float EngineRound = 2.375f, RidingRound = 1.1875f;     // seconds: two of the rounds of PerRound
        const float EngineLenient = 0.45f;
        const float EngineStir = 0.3f;
        /// <summary>(An engine's smoke goes over to a slower round when the air would have it this much slower than its own: Lenient for the rest.)</summary>
        static float LenientFor(byte flags) => (flags & Exhausted) == 0 ? Lenient : Settings.TryLenient >= 0f ? Mathf.Clamp(Settings.TryLenient, 0.05f, 0.49f) : EngineLenient;
        /// <summary>(The most an engine's smoke's billows' pace may be, in rounds a second: a little under its quickest round's, so that it goes over to that round.)</summary>
        float EngineCap
        {
            get
            {
                float tried = riding ? Settings.TryRidingRound : Settings.TryEngineRound;
                return tried < 0f ? 1e6f : 0.8f / (tried > 0f ? tried : riding ? RidingRound : EngineRound);
            }
        }
        const float FarthestBack = 440f;                          // metres: nor does a round last longer than takes the smoke this far from the rest (the place it "was" must stay within what the grid can tell: see RestFar)
        const float Slowest = 0.8f * Lenient / 19f;               // rounds a second: the least the air is taken to want (little enough for smoke to go over to the slowest round of all)
        Vector3 stepGoing;                                        // (which way the pattern is carried in the frame being worked out: see airGoing)
        readonly Vector4[] stepFeet = new Vector4[8];             // (and the fires burning lower than a ship's patch's plane, for the mover's ground: see SunkFeet and Hollow)
        int stepFeetCount;
        float stepFeetCell;
        int turnsCounted, turnsWrapped = -1;                      // how many of the quickest rounds there have been at this site, and the slowest round that began afresh in this frame (-1: none did)
        const float RestFar = 512f;                               // metres: the farthest smoke can be told to be from where it "was" (128 until 2026-11-22, FarthestBack 110: an engine's smoke's longer rounds, see EngineRound. In sixteen bits, to 1.6 cm.)
        const float Ahead = 0.15f;                                // seconds: the longest a grid is in use before the next is ready
        float[][] carryNext = new float[Carried][], carryNow = new float[Carried][];
        float[][] carryTemp;                                      // (room for the smoothing of each to be worked out in)
        readonly Action carryBody;
        readonly Action<int> carrySmooth;
        float[] strainNext = Spares.Take<float>(A3), strainNow = Spares.Take<float>(A3);      // how fast the smoke is being pulled out of shape at each cell of the coarser grid, per second: for the grid being made, and for the one in use (see Afresh)
        readonly Color32[] cellsE = Spares.Take<Color32>(A3);     // whose turn it is at each cell, for the shader: the point of its round the smoke there is at, for the big billows' three reckonings and for the small ones' (see Carry)
        float shownTime, nextFastest = 2f, shownFastest = 2f;     // when the particles the grid in use was made from were as it shows them; the speed the grid of velocities is scaled by
        // Which way the cloud as a whole is flying, where it is flying fast (the fire of a ship that blew up at speed, a
        // crash thrown on ahead of where it hit): for the grid being made, and for the one in use. Between one grid and
        // the next the shader carries the smoke on by what each part of it is doing, but only by a cell or so; a whole
        // cloud doing hundreds of metres a second covers many cells in that time, and used to stand still for three
        // frames and then leap. So the box itself goes along at this speed, and the grid of velocities holds only
        // what is left over. (Nothing of it for a cloud drifting on the wind: under 8 m/s it is all left to the shader, as before.)
        Vector3 nextDrift, shownDrift, slid, boxMiddle;            // (slid: how far the box has gone along since its grid was made)
        // The billows' pattern goes along with the smoke as a whole (see Afresh: where each bit of smoke "was" is kept
        // in step with it). Which way all that can be seen of the smoke is going, taken together, as each grid finds it;
        // how far the pattern has been carried along by now; and how far it had been when the grid in use was made.
        Vector3 nextGoing, airGoing;
        Vector3d airGone, lightGone, shownGone;
        // How far the pattern has been carried along, reckoned in the grid's own axes: each frame's part of it turned into
        // them as they lay in that frame, and added up. For a grid that lies one way for good it is the same thing as the
        // whole turned at the end. But the grid of a ship's patch lies along the ship's jets and turns as the ship turns,
        // and by the time a rocket has flown a minute its pattern has been carried ten kilometres: turned as a whole, by
        // the thousandth of a degree the rocket had swung since the last grid, that moved the pattern a metre or two
        // across the smoke at every grid, and the young smoke's billows were a different set in every frame.
        Vector3d airGoneTurned, lightGoneTurned, shownGoneTurned;
        float nextSlows, shownSlows;                               // how fast the air is taking that speed away, per second (in the three frames a grid is in use, a fast cloud in thick air loses a fifth of it)
        readonly Action<int> depositBody, composeBody, gatherBody, aroundLayer, aroundSmooth;
        readonly Action sunBody, skyBody, aroundBody;
        /// <summary>
        /// (Set as each grid is laid out.) In an engine's smoke, how far towards the sun and the sky the smoke in the way of a cell
        /// is counted, metres: two of its puffs' widths (nought, as for everything else: all of it in the grid). A rocket's trail
        /// is laid in patches two or three kilometres long, and each patch's grid knows of no smoke but its own: with the sun high,
        /// shining down the trail, the top of every patch was lit as if there were none above it, and its foot darkened under
        /// all the trail in the patch above it. The trail was a row of lengths, pale where each began and grey by its end, and
        /// the young smoke behind the flame, in a patch of its own that is short, was white against the grey of the trail just
        /// behind it (its owner, 2026-10-25: "the smoke closer to the rocket is super smooth and then a little out it changes
        /// entirely"). Light finds its way into a trail from its sides; what lies far along it barely shades it.
        /// </summary>
        float shadeFar;
        float dX, dY, dZ, dVolume;                               // cell sizes for the pass in hand
        bool lightFloored;                                        // the ground as the grid in hand takes it: whether there is any (and, until it has been sounded, the tilted plane it is: see Floors and Deposit)
        int lightWays;                                            // and how the grid in hand meets it, as handed to the library: see GroundWays
        float lightGroundY, lightGroundSX, lightGroundSZ;
        float[][] stands = new float[0][];                        // (room for each thread to work out where each column of a puff lying on the ground stands)
        int[][] rows = new int[0][];
        float grainSize, spacing, leastReach;                     // how fine the grid is and how far apart the particles stand, both taken smoothly (see Lighting), and the smallest ball anything is spread over

        // ---- (since 2026-11-04) grids for a battle: out of sight, out of work; so many a frame at most; the slow fields sent less often
        // (research/armory/DESIGN.md, "Volumetric Explosions: performance". In a fight of several craft there are a dozen patches
        // and more at once, most of them behind the camera or a few pixels across far off, and each was given grids as often as if
        // it filled the screen; on Direct3D each grid is some 3.7 MB handed to the card on the game's own thread.)
        float lightDueSeen;                       // when the next grid would be due were the patch in sight (lightDue: when it is due as it is)
        int deferred;                             // how many frames running a grid due was put off for the most a frame (see MayGrid)
        bool granted;                             // (one of those given a grid this frame, as the frame's first ask found them: see Budget)
        int relitFrame = -1;                      // (the frame Relight last ran in: one stepped before the frame's first ask is passed over by Budget)
        float need;                               // (how much it needs one, for the order they are given in: see Budget)
        /// <summary>(Set by the air just before anything is drawn, see Air.BeforeDrawing and Sight: whether this patch is out of the sight of
        /// both the flight's cameras, or under a few pixels across; how much of the screen its box covers, 0 to 1; and in which frame.)</summary>
        internal bool Unseen;
        internal float Covering;
        internal int SeenFrame = -10;
        const float UnseenYoung = 0.25f, UnseenLongest = 1f;      // seconds between grids out of sight: a blast in its first moments, and at most
        const float TinyPixels = 3f;              // a box fewer pixels across than this, each way, counts as out of sight
        const int StarveAfter = 3;                // a patch put off so many frames running goes before any other
        /// <summary>(The air's list of patches, as it was the last time anything was drawn: for the frame's first ask of MayGrid.)</summary>
        internal static List<Site> Live;
        static int budgetFrame = -1, budgetLeft;
        static readonly List<Site> wanting = new List<Site>();
        static readonly Comparison<Site> byNeed = (a, b) => a.deferred >= StarveAfter || b.deferred >= StarveAfter ? b.deferred.CompareTo(a.deferred)
                                                          : a.need != b.need ? b.need.CompareTo(a.need) : a.GridRank.CompareTo(b.GridRank);

        /// <summary>Whether what Sight said of this patch holds now: told in the last frame or two, and not while a film is made frame by frame (its grids are as the game's best).</summary>
        bool OutOfSight => Unseen && SeenFrame >= Time.frameCount - 2 && Time.captureFramerate == 0;

        /// <summary>
        /// (The air, once a frame, after every patch is put where it is and before anything is drawn.) Whether this patch's box is in
        /// either camera's sight, and how much of the screen it covers. Its box is taken a third bigger and some metres more (the smoke
        /// spreads past the box of its last grid, and the next is a frame or two in coming), and the cameras' sides some six degrees
        /// wider for every metre away (one coming into sight as the camera turns has its grid as it does). A patch with no grid on show
        /// is in sight: it is drawn as sprites until its first grid comes.
        /// </summary>
        internal void Sight(Plane[][] sides, int cameras, Vector3 eye, Camera seer)
        {
            SeenFrame = Time.frameCount;
            if (box == null || !boxRenderer.enabled || cameras == 0) { Unseen = false; Covering = 1f; return; }
            Matrix4x4 m = box.transform.localToWorldMatrix;
            bool seen = InSight(sides, cameras, m, eye);
            // (and how much of the screen it covers, as Layers.Covers finds the sheet's rectangle, by the same rule: all of it with the
            // camera in the box, and since 2026-11-04 only the part in front of the camera where a corner is behind it, not all of it.
            // Nothing of it in front, none of the screen, but not too small to be seen: it may be in a moment, as the camera turns.)
            float covers = 1f, across = float.MaxValue;
            if (seen && seer != null)
            {
                Vector4 r = new Vector4(2f, 2f, -2f, -2f);
                Layers.Reach reach = Layers.Covers(ref r, seer.projectionMatrix * seer.worldToCameraMatrix, m, seer);
                if (reach == Layers.Reach.None) covers = 0f;
                else if (reach == Layers.Reach.Part)
                {
                    across = Mathf.Max((r.z - r.x) * 0.5f * seer.pixelWidth, (r.w - r.y) * 0.5f * seer.pixelHeight);
                    // (each way's overlap no less than nothing: a box past both a side and the top, two overlaps below nothing, covered all)
                    covers = Mathf.Clamp01(Mathf.Max(0f, Mathf.Min(r.z, 1f) - Mathf.Max(r.x, -1f)) * Mathf.Max(0f, Mathf.Min(r.w, 1f) - Mathf.Max(r.y, -1f)) * 0.25f);
                    if (r.z < r.x || r.w < r.y) covers = 0f;
                }
            }
            // (Its shadow on the ground is drawn in a box of its own, stretched far from the sun: in sight while the smoke is not, or
            // is a few pixels across, as with a column behind the camera and the sun behind it too, it must move as smoothly as the smoke would. Its grids come at
            // the pace of a patch in sight, then; how much of the screen it covers is still the smoke's.)
            bool shadowSeen = (!seen || across < TinyPixels) && shade != null && shade.activeSelf && InSight(sides, cameras, shade.transform.localToWorldMatrix, eye);
            if (shadowSeen) { Unseen = false; Covering = 0f; return; }
            Unseen = !seen || across < TinyPixels;
            Covering = Unseen ? 0f : covers;
        }

        /// <summary>(For Sight.) Whether a box, a cube of one a side under this matrix, is in either camera's sight: taken a third bigger
        /// and some metres more, and the cameras' sides wider the farther away.</summary>
        static bool InSight(Plane[][] sides, int cameras, Matrix4x4 m, Vector3 eye)
        {
            Vector3 c = m.GetColumn(3), ax = m.GetColumn(0), ay = m.GetColumn(1), az = m.GetColumn(2);
            float slack = 5f + 0.1f * (c - eye).magnitude;
            for (int k = 0; k < cameras; k++)
            {
                bool inside = true;
                for (int n = 0; n < 4 && inside; n++)
                {
                    Vector3 w = sides[k][n].normal;
                    float reach = 0.5f * 1.33f * (Mathf.Abs(Vector3.Dot(w, ax)) + Mathf.Abs(Vector3.Dot(w, ay)) + Mathf.Abs(Vector3.Dot(w, az)));
                    if (sides[k][n].GetDistanceToPoint(c) < -(reach + slack)) inside = false;
                }
                if (inside) return true;
            }
            return false;
        }

        /// <summary>
        /// Whether this patch, its grid due, may begin one this frame: no more are begun in a frame, over all the patches, than the
        /// setting "gridsaframe" (nought: as many as are due). Which they are is settled at the frame's first ask, from what each
        /// patch was then (see Budget); one that turns out due though it was not then has what room is left over.
        /// </summary>
        bool MayGrid()
        {
            int most = Settings.GridsAFrame;
            if (most <= 0 || Time.captureFramerate != 0 || Live == null) return true;
            if (budgetFrame != Time.frameCount) Budget(most);
            if (granted) { granted = false; return true; }
            if (budgetLeft > 0) { budgetLeft--; return true; }
            return false;
        }

        /// <summary>
        /// (The frame's first ask.) The patches whose grid is due, the most they may be given: those put off a few frames running
        /// first (never put off for ever), then those with no grid yet, then those covering the most of the screen, then the nearest.
        /// </summary>
        static void Budget(int most)
        {
            budgetFrame = Time.frameCount;
            wanting.Clear();
            for (int k = 0; k < Live.Count; k++)
            {
                Site s = Live[k];
                s.granted = false;
                // (one already stepped this frame has had its turn: its grid finished since on its worker, it would be given a room
                // it never asks for, and another put off for nothing)
                if (s.relitFrame == Time.frameCount || !s.WantsGrid()) continue;
                s.need = !s.Shown ? 2f : s.SeenFrame >= Time.frameCount - 2 ? s.Covering : 0f;
                wanting.Add(s);
            }
            if (wanting.Count > most) wanting.Sort(byNeed);
            int given = Math.Min(most, wanting.Count);
            for (int k = 0; k < given; k++) wanting[k].granted = true;
            budgetLeft = most - given;
            wanting.Clear();
        }

        /// <summary>Whether Relight would begin a grid for this patch now, as it stands (before its step): what of Relight's own tests can be told beforehand.</summary>
        bool WantsGrid()
        {
            if (count == 0 || (lighting != null && !lighting.IsCompleted)) return false;
            if (mergeInto != null && mergeInto.shows > 0f) return false;
            if (Time.unscaledTime < (OutOfSight ? lightDue : lightDueSeen)) return false;
            if (FlameHeld) return false;
            return !(vented && !turnDecided && time - ventedAt < 0.15f);
        }

        // (how many bytes a grid hands the card: the volume, its amounts, the smoke about, its flow and the clear air; and the slow
        // fields, where the smoke "was" by each reckoning and whose turn it is)
        const long FastBytes = 2L * G3 * 4 + 2L * A3 * 4 + A3, SlowBytes = 5L * A3 * 8 + A3 * 4;
        float slowTime = -100f;                   // when the particles the slow fields on the card were made from were as they have them
        bool slowSkipped, slowTurned;
        Vector3 slowZ, slowY, slowMiddle, slowSize;

        /// <summary>
        /// Whether this grid's slow fields (where the smoke "was", by each of its reckonings, and whose turn it is: some 1.4 MB of the
        /// 3.7) go to the card with the rest of it, where Unity sends them (Direct3D). Every other grid, they are left as the grid before
        /// had them, and the shader turns the billows on from when that was (see _VolThin in TuneVolume): where the smoke goes on much
        /// as it was, the billows are read where it "was" a grid ago, a few centimetres out. So only where that cannot be seen: not a
        /// ship's patch (its grid turns with the ship, and its gas streams through), nor a cloud's (its grids are seconds apart), nor a
        /// blast in its first seconds; the grid before sent them and within a tenth of a second; the box has not turned, nor grown or
        /// gone by more than a little; the smoke as a whole is not going fast; and the patch is out of sight, or covers under a tenth of
        /// the screen. Never where the library sends grids (OpenGL): the textures must each be sent through Unity once to be known to it.
        /// Settings.TestSlowFields 1: every grid, as until 2026-11-04.
        /// </summary>
        bool SlowFieldsGo()
        {
            var size = new Vector3(nx1 - nx0, ny1 - ny0, nz1 - nz0);
            var middle = new Vector3((nx0 + nx1) * 0.5f, (ny0 + ny1) * 0.5f, (nz0 + nz1) * 0.5f);
            bool skip = !Sending.Ready && Settings.TestSlowFields == 0f && !slowSkipped && !riding && !cloudy && time - lastBlast > 2.5f
                     && shownTime - slowTime < 0.1f && turned == slowTurned && (!turned || (turnZ == slowZ && turnY == slowY))
                     && SeenFrame >= Time.frameCount - 2 && (Unseen || Covering < 0.1f)
                     && airGoing.sqrMagnitude < 9f && shownDrift.sqrMagnitude < 1f
                     && Mathf.Abs(size.x - slowSize.x) < 0.03f * slowSize.x && Mathf.Abs(size.y - slowSize.y) < 0.03f * slowSize.y && Mathf.Abs(size.z - slowSize.z) < 0.03f * slowSize.z
                     && Mathf.Abs(middle.x - slowMiddle.x) < slowSize.x / A && Mathf.Abs(middle.y - slowMiddle.y) < slowSize.y / A && Mathf.Abs(middle.z - slowMiddle.z) < slowSize.z / A;
            slowSkipped = skip;
            if (skip) return false;
            slowTime = shownTime; slowTurned = turned; slowZ = turnZ; slowY = turnY; slowMiddle = middle; slowSize = size;
            return true;
        }

#if DEV
        // (Development build: grids begun, grids put off for the most a frame, grids put off out of sight, bytes handed to the card;
        // in all since the last read-out, and the most in one frame. See Budgets, and Air.Stats.)
        static readonly long[] tally = new long[4], tallyMost = new long[4], tallyNow = new long[4];
        static int tallyFrame = -1, tallyFrom = -1;
        static void Tally(int k, long n)
        {
            if (tallyFrame != Time.frameCount)
            {
                for (int j = 0; j < 4; j++) { if (tallyNow[j] > tallyMost[j]) tallyMost[j] = tallyNow[j]; tallyNow[j] = 0; }
                tallyFrame = Time.frameCount;
                if (tallyFrom < 0) tallyFrom = Time.frameCount;
            }
            tally[k] += n; tallyNow[k] += n;
        }
        /// <summary>(Development build: what the grids have cost a frame since this was last asked, and how many patches are out of sight now.)</summary>
        public static string Budgets()
        {
            Tally(0, 0);
            float frames = Mathf.Max(1, Time.frameCount - tallyFrom);
            int unseen = 0, all = 0;
            if (Live != null) foreach (Site s in Live) if (s.count > 0) { all++; if (s.OutOfSight) unseen++; }
            string t = "grids a frame (the most " + Settings.GridsAFrame + "): begun " + (tally[0] / frames).ToString("F2") + " (at most " + tallyMost[0] + "), put off for the most " + (tally[1] / frames).ToString("F2")
                       + " (at most " + tallyMost[1] + "), put off out of sight " + (tally[2] / frames).ToString("F2") + "; " + (tally[3] / frames / 1048576.0).ToString("F2") + " MB a frame to the card (at most "
                       + (tallyMost[3] / 1048576.0).ToString("F2") + "); " + unseen + " of " + all + " patches out of sight now, over " + frames + " frames";
            for (int j = 0; j < 4; j++) { tally[j] = 0; tallyMost[j] = 0; }
            tallyFrom = Time.frameCount;
            return t;
        }
#endif

        /// <summary>
        /// The grid is worked out on other threads while the game carries on, and swapped in when it is
        /// done: a frame or two late, which smoke does not show.
        /// </summary>
        void Relight()
        {
            relitFrame = Time.frameCount;
            if (lighting != null)
            {
                // (when a film is being made, frame by frame, each frame waits for its grid: the film then shows what the game would at its best)
                if (Time.captureFramerate != 0) { try { lighting.Wait(); } catch (Exception) { } }
                if (!lighting.IsCompleted) return;
                lighting = null;
                if (nextReady)
                {
                    float[] swap = sunThrough; sunThrough = sunNext; sunNext = swap;
                    swap = skyThrough; skyThrough = skyNext; skyNext = swap;
                    gx0 = nx0; gy0 = ny0; gz0 = nz0; gix = nix; giy = niy; giz = niz;
                    bx0 = ax0; by0 = ay0; bz0 = az0; bx1 = ax1; by1 = ay1; bz1 = az1;
                    cellNow = cellNext;
                    Air.Cost[3] += lightTook;
                    float[][] other = carryNow; carryNow = carryNext; carryNext = other;
                    float[] pulled = strainNow; strainNow = strainNext; strainNext = pulled;
                    // (what the grid now going out of use had, for going over from it to the new one: see FireWas. Until 12:2x on
                    // 2026-11-16, the day this was begun, ShowVolume took these after they were written over with the new grid's:
                    // the grid before was carried on as if made when the new one was, and sprang back at every new grid.)
                    beforeTime = shownTime; beforeDrift = shownDrift; beforeGoneTurned = shownGoneTurned;
                    shownTime = lightTime; shownFastest = nextFastest; shownDrift = nextDrift; shownSlows = nextSlows;
                    shownGone = lightGone; shownGoneTurned = lightGoneTurned; airGoing = nextGoing;
                    turned = lightTurned; turnX = lightX; turnY = lightY; turnZ = lightZ;
#if DEV
                    long slowShow = System.Diagnostics.Stopwatch.GetTimestamp();
                    if (box != null) ShowVolume();
                    Slow("showing its grid", slowShow);
#else
                    if (box != null) ShowVolume();
#endif
                }
                gridReady = nextReady;
            }
            if (count == 0)
            {
                gridReady = false;
                if (box != null) boxRenderer.enabled = false;
                return;
            }
            // (No new grid for a patch giving way to the one made of it and another, once that one is coming on: it is gone within
            // a second or so (see Air.Merging), the grid it has doing until then. Put away with a grid still being made, it waited
            // for the grid: 10 ms of a frame, once in a climb.)
            if (mergeInto != null && mergeInto.shows > 0f) return;
            // Seen from a distance, twenty-five grids a second are plenty for smoke, and leave the processor to the game.
            // Close to, where it moves fast across the screen, and in the first moments of a blast, it gets one as often as they can be made.
            // (And out of sight, seldom: but as often as ever again from the frame it is in sight. See Sight.)
            bool unseen = OutOfSight;
            if (Time.captureFramerate == 0 && Time.unscaledTime < (unseen ? lightDue : lightDueSeen))
            {
#if DEV
                if (Time.unscaledTime >= lightDueSeen) Tally(2, 1);
#endif
                return;
            }
            float dx = Mathf.Max(0f, Mathf.Max(bx0 - camL.x, camL.x - bx1)), dy = Mathf.Max(0f, Mathf.Max(by0 - camL.y, camL.y - by1)), dz = Mathf.Max(0f, Mathf.Max(bz0 - camL.z, camL.z - bz1));
            float away = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
            float wait = time - lastBlast < 2.5f && !vented ? 0f : Mathf.Clamp((away - 12f) * 0.0008f, 0f, 0.04f);
            // (The smoke an engine has left behind changes slowly once the engine has gone on: a few grids a second do for
            // it, the shader carrying it on between them, and several such trails can then hang at once. A trail that hangs for
            // minutes (see Lingers), once it is half a minute old and far off, as few as a cloud's: it is as slow as one by then,
            // cold and drifting, and from the ground to space it hangs in a dozen patches at once (see Air.Merge). Kerbal X
            // straight up, two minutes, timed against the trail of a few seconds there was before: with four grids a second for
            // all of it, the long trail was 2.5 to 4 ms a frame more on the Windows PC; with this, about 1.)
            float fewest = Settings.TrailLingers > 0f ? Mathf.Clamp(0.25f + away * 0.0004f, 0.25f, 0.8f) : 0.25f;
            if (vented && time - fedAt > 1.5f && time - lastBlast > 2.5f) wait = Mathf.Clamp(0.05f + (time - fedAt) * 0.02f + away * 0.0003f, 0.06f, fewest);
            // The nearest patch in sight with fire in the open has a grid as often as one can be made, every frame where the
            // making takes less than a frame (every second one over a hundred frames a second: see FramePace). Smoke is carried on from one grid to the next by the shader, frame by frame; a fire's flame,
            // its new gas and its light on the smoke about it are as the grid has them, and change only with each grid. With a
            // grid at most every 33 ms (below), a game drawing more than thirty frames a second had one every second frame, and
            // the fire and all it lit changed much in one frame and little in the next, by turns, beside smoke moving every frame
            // (the owner, 2026-11-04: "That brighter flame has a frame rate of 15 or something, and the smoke has a normal frame
            // rate"; filmed on a fire of four tonnes at dusk in rain, 2026-11-09: so far by turns, 9.4 and 11.2 where about 1 is
            // none, and 0.0 to 0.5 with this in the same film). A grid has to be made within a frame for it: the library makes
            // a big fire's in 10 to 12 ms on its threads, where on one thread it came to take 19 to 30 ms as the fire burnt on
            // and the flame stepped again (see vfxgrid.c). What it costs is the showing of the grids, nearly three times as many
            // (0.92 a frame for 0.34 at seventy frames a second): 1.6 ms a frame on the Windows PC while such a fire is near and
            // in sight. Not the other patches, which keep what follows. (TestGridFloor 1: this patch as the others, as until
            // then.)
            bool flame = NearestFlame && !unseen && Settings.TestGridFloor != 1f;
            if (flame) wait = 0f;
            // ("As often as they can be made" was some thirty a second when each took the best part of a frame or two to make.
            // The library makes one in a fraction of that, and one for every frame would only be more to hand to the graphics card.)
            else if (Settings.Native && nativeWork != IntPtr.Zero && wait < 0.033f) wait = 0.033f;
            // (A cloud changes more slowly than any smoke, a few metres a second: three grids a second, fewer from far off, the shader
            // carrying it on between them. Handing a grid to the graphics card is the dearest thing a patch does on the game's own
            // thread: with three heaps of cloud each given twenty-five grids a second, that was 4 ms of every frame.)
            if (cloudy) wait = Mathf.Clamp(0.3f + away * 0.0002f, 0.3f, 0.8f) * (Settings.TestCloudGrids > 0f ? Settings.TestCloudGrids : 1f);
            // (A nuclear explosion's cloud, once its fireball is out, changes slowly for its size: a grid every sixteenth to
            // fifth of a second, by how far off it is.)
            if (nuke != null && time - nukeBegan > Mathf.Max(4f, nuke.tlum)) wait = Mathf.Max(wait, Mathf.Clamp(0.06f + away * 0.00002f, 0.06f, 0.2f));
            // (And with many patches at once, the nearest the camera first: each further one waits the longer between grids, the
            // shader carrying its smoke on meanwhile. Four boosters dropped while still burning are four ships, each with its own
            // patch remaking its grid thirty times a second: the frame went from 25 ms to 48. Not a blast's first moments.)
            awayNow = away;
            if (GridRank > 0 && !flame && !(time - lastBlast < 2.5f && !vented)) wait = Mathf.Max(wait, 0.033f) * (1f + 0.6f * GridRank);
            bool everyFrame = false;
#if DEV
            if (TestGridEveryFrame && (!TestGridNearOnly || GridRank == 0)) { wait = 0f; everyFrame = true; }
#endif
            // (Since 2026-11-04, for a battle: a patch out of every camera's sight, or under a few pixels across, has a grid every half
            // second to a second, the shader carrying its smoke on meanwhile; a blast in its first moments every quarter. In sight
            // again, it is due as it would have been: see the top.)
            float seenWait = wait;
            if (unseen && !everyFrame) wait = Mathf.Max(wait, time - lastBlast < 2.5f && !vented ? UnseenYoung : Mathf.Clamp(0.5f + away * 0.00025f, 0.5f, UnseenLongest));
            float due = Time.unscaledTime + wait + Settings.TestGrids, dueSeen = Time.unscaledTime + seenWait + Settings.TestGrids;
            // The grid is made from a copy of the particles as they are at this moment. (Made from the list itself, which
            // goes on being moved about and tidied while the grid is worked out, it now and then missed a particle or
            // counted one twice: unnoticed in the body of a cloud, but at its edge a wisp flickered out for a frame.)
            // (An engine's smoke: which way its grid is to lie is known at the engine's second frame here: see Vents.)
            if (vented && !turnDecided && time - ventedAt < 0.15f) { lightDue = due; lightDueSeen = dueSeen; return; }
            if (!everyFrame && FlameHeld) return;
            // (and no more grids begun in a frame, over all the patches, than the setting "gridsaframe": the rest next frame, still
            // due, see MayGrid)
            if (!everyFrame && !MayGrid())
            {
                deferred++;
#if DEV
                Tally(1, 1);
#endif
                return;
            }
            deferred = 0;
#if DEV
            Tally(0, 1);
#endif
            lightDue = due; lightDueSeen = dueSeen;
            gridFrame = Time.frameCount;
            if (vented) turnDecided = true;
            litOnce = true;
            lightTurned = wantTurned; lightX = wantX; lightY = wantY; lightZ = wantZ;
#if DEV
            if (seen.Length < count) Addon.Log("a grid's copy made afresh: " + p.Length + " puffs' room (frame " + Time.frameCount + ", " + Role() + ")");
#endif
            // (the last grid's work is done with the copy: see above)
            if (seen.Length < count) { Spares.GiveList(seen); seen = Spares.TakeList<P>(p.Length); }
            Array.Copy(p, seen, count);
            // (the bits drawn by themselves are not on the grid, nor fitted round: see Loose)
            if (time <= looseTill) { P[] copy = seen; for (int i = 0; i < count; i++) if (copy[i].kind == Loose) copy[i].life = -1f; }
            if (vented)
            {
                // (An engine's newest smoke is taken to be as old as it will be when this grid is seen, and what is still
                // waiting for its nozzle to arrive by then is not there yet: see GridLate.)
                P[] copy = seen;
                float early = laidEarly;
                for (int i = 0; i < count; i++)
                    // (not the smoke handed on from a ship's patch, which comes on here as it fades there, in step: see Hand)
                    if ((copy[i].flags & (Exhausted | Kept)) == Exhausted && copy[i].age < copy[i].fadeIn) { float a = copy[i].age + early; copy[i].age = a < 0f ? 0f : a; }
            }
            Thinnest(count);
            lightCount = count;
            lightTime = time;
            lightGone = airGone;
            lightGoneTurned = airGoneTurned;
            lightLand = land;
            // (and the fires burning on the ground whose flames are here, for the ground under them: see Hollows)
            lightFeetCount = SunkFeet(lightFeet);
            lightRepeat = detailRepeat;
            Air.Few.MaxDegreeOfParallelism = Settings.Threads > 0 ? Settings.Threads : -1;      // (the setting "threads" holds for the making of a grid as for everything else)
            lighting = Task.Run(lightBody);
        }

        /// <summary>
        /// (Since 0.8.0.) Smoke too thin to cover a pixel and a half from where the camera is (a trail seen from kilometres off, above
        /// all) is laid on the grid that wide and as much fainter: in the copy the grid is made from, its puffs widened to that and
        /// their depth through the middle cut by as much (mass ∝ depth × width², so the mass goes up by the width's share, the
        /// flame down by it), so that the depth times the width across the line on the screen is kept. Each ray through a pixel
        /// meets smoke or misses it; a trail thinner than a pixel, crossing the pixels at a slant, was a row of dashes from twenty
        /// kilometres off, and from further nothing at all: a real one is a faint line, as a camera shows it. Worked out afresh at
        /// every grid from how far each puff is, so that the width follows the camera's distance (a grid is seen for a tenth to a
        /// quarter of a second: a camera closing in fast sees the line a little wider for that long).
        /// </summary>
        void Thinnest(int count)
        {
            if (pixelAngle <= 0f || Settings.TestThin == 1f) return;
            float least = 0.75f * pixelAngle;            // (a radius, per metre away: a pixel and a half across)
            float cx = camL.x, cy = camL.y, cz = camL.z;
            P[] copy = seen;
            for (int i = 0; i < count; i++)
            {
                float r = copy[i].r;
                if (r <= 0.01f || copy[i].life < 0f) continue;
                float dx = copy[i].x - cx, dy = copy[i].y - cy, dz = copy[i].z - cz;
                float want = least * Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                if (want <= r) continue;
                float k = want / r;
                copy[i].r = want;
                copy[i].mass *= k;
                copy[i].flame /= k;
            }
        }

        /// <summary>
        /// Turn the particles into smooth fields on a grid: how much smoke and flame is in each cell, how
        /// light the smoke is, how hot the flame. Each particle is spread over a ball of its own size, so
        /// that what is drawn is one body of smoke and not its particles. Then the sun's light and the
        /// sky's light are followed through it: the far side of a cloud is dark, the underside darker, and
        /// smoke under other smoke is in its shadow.
        ///
        /// The grid has the same number of cells however big the cloud, so its cells grow with the cloud.
        /// Nothing that can be seen may depend on their size, or the smoke would change each time they
        /// grow. So how smooth the smoke is comes from the particles alone (which spread steadily as they
        /// mix with the air); the cells only have to be fine enough to hold that.
        /// </summary>
        void Lighting()
        {
            P[] a = seen;
            int n = Math.Min(lightCount, a.Length);
            nextReady = false;
            if (n == 0) return;
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            float x0 = float.MaxValue, y0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, z1 = float.MinValue;
            double sx = 0, sy = 0, sz = 0, sxx = 0, syy = 0, szz = 0, sr = 0;
            int live = 0;
            // Which way it is all going, taken together, and how much of that the box is to go along with. Each particle
            // counts for what can be seen of it just now, as Deposit reckons that: its flame while it burns, its smoke
            // once that shows. (Counted by all the smoke in them, the cool rind of a fireball, which is slower and
            // not to be seen at first, outweighed the fire, and the fire outran its box.)
            double mvx = 0, mvy = 0, mvz = 0, mw = 0, slows = 0;
            for (int i = 0; i < n; i++)
            {
                if (a[i].life < 0f) continue;
                float heat = a[i].heat, age = a[i].age, life = a[i].life;
                float fade = life - age < life * 0.22f ? (life - age) / (life * 0.22f) : 1f;
                if (a[i].fadeIn > 0f && age < a[i].fadeIn) fade *= age / a[i].fadeIn;
                float soot = heat > 0.5f ? 0f : heat < 0.12f ? 1f : (0.5f - heat) * 2.6316f;
                float w = fade * (a[i].mass * soot + a[i].flame * (heat < 0.02f ? 0f : heat > 0.3f ? 1f : (heat - 0.02f) * 3.5714f) * a[i].r * a[i].r) + 1e-6f;
                mvx += w * (a[i].vx + a[i].kx); mvy += w * (a[i].vy + a[i].ky); mvz += w * (a[i].vz + a[i].kz); mw += w;
                slows += w * ((a[i].flags & Ballistic) != 0 ? 0.35f : a[i].drag);
            }
            float driftX = 0f, driftY = 0f, driftZ = 0f;
            nextSlows = mw > 1e-9 ? (float)(slows / mw) * grip : 0f;
            nextGoing = mw > 1e-9 ? new Vector3((float)(mvx / mw), (float)(mvy / mw), (float)(mvz / mw)) : Vector3.zero;
            // (Not the flames of a ship's engines: gas goes through a flame at hundreds of metres a second, but the flame
            // stays on its nozzle. Carried along with what was in it, it left the nozzle between each grid and the next.)
            if (mw > 1e-9 && !riding)
            {
                float ux = (float)(mvx / mw), uy = (float)(mvy / mw), uz = (float)(mvz / mw), speed = (float)Math.Sqrt(ux * ux + uy * uy + uz * uz);
                float share = speed <= 8f ? 0f : speed >= 24f ? 1f : (speed - 8f) / 16f;
                share = share * share * (3f - 2f * share);
                driftX = ux * share; driftY = uy * share; driftZ = uz * share;
            }
            bool tilt = lightTurned;
            float wx0 = float.MaxValue, wy0 = float.MaxValue, wz0 = float.MaxValue, wx1 = float.MinValue, wy1 = float.MinValue, wz1 = float.MinValue;
            gridSun = tilt ? new Vector3(Vector3.Dot(lightX, sunL), Vector3.Dot(lightY, sunL), Vector3.Dot(lightZ, sunL)) : sunL;
            gridUp = tilt ? new Vector3(lightX.y, lightY.y, lightZ.y) : Vector3.up;
            if (tilt)
            {
                // The grid is turned (see TurnAlong): so is this copy of the smoke, from which it is made. Where each bit
                // is, how it is moving, and how far it is from where it "was" by each reckoning: all the grid is told of
                // it that has a direction. (And the box round all of it in the site's own axes is taken first.)
                float xx = lightX.x, xy = lightX.y, xz = lightX.z, yx = lightY.x, yy = lightY.y, yz = lightY.z, zx = lightZ.x, zy = lightZ.y, zz = lightZ.z;
                float d0 = driftX, d1 = driftY, d2 = driftZ;
                driftX = xx * d0 + xy * d1 + xz * d2; driftY = yx * d0 + yy * d1 + yz * d2; driftZ = zx * d0 + zy * d1 + zz * d2;
                for (int i = 0; i < n; i++)
                {
                    if (a[i].life < 0f) continue;
                    ref P q = ref a[i];
                    float e0 = q.x, e1 = q.y, e2 = q.z, r = q.r;
                    if (e0 - r < wx0) wx0 = e0 - r; if (e0 + r > wx1) wx1 = e0 + r;
                    if (e1 - r < wy0) wy0 = e1 - r; if (e1 + r > wy1) wy1 = e1 + r;
                    if (e2 - r < wz0) wz0 = e2 - r; if (e2 + r > wz1) wz1 = e2 + r;
                    q.x = xx * e0 + xy * e1 + xz * e2; q.y = yx * e0 + yy * e1 + yz * e2; q.z = zx * e0 + zy * e1 + zz * e2;
                    e0 = q.vx; e1 = q.vy; e2 = q.vz; q.vx = xx * e0 + xy * e1 + xz * e2; q.vy = yx * e0 + yy * e1 + yz * e2; q.vz = zx * e0 + zy * e1 + zz * e2;
                    e0 = q.kx; e1 = q.ky; e2 = q.kz; q.kx = xx * e0 + xy * e1 + xz * e2; q.ky = yx * e0 + yy * e1 + yz * e2; q.kz = zx * e0 + zy * e1 + zz * e2;
                    e0 = q.ax; e1 = q.ay; e2 = q.az; q.ax = xx * e0 + xy * e1 + xz * e2; q.ay = yx * e0 + yy * e1 + yz * e2; q.az = zx * e0 + zy * e1 + zz * e2;
                    e0 = q.bx; e1 = q.by; e2 = q.bz; q.bx = xx * e0 + xy * e1 + xz * e2; q.by = yx * e0 + yy * e1 + yz * e2; q.bz = zx * e0 + zy * e1 + zz * e2;
                    e0 = q.ex; e1 = q.ey; e2 = q.ez; q.ex = xx * e0 + xy * e1 + xz * e2; q.ey = yx * e0 + yy * e1 + yz * e2; q.ez = zx * e0 + zy * e1 + zz * e2;
                    e0 = q.cx; e1 = q.cy; e2 = q.cz; q.cx = xx * e0 + xy * e1 + xz * e2; q.cy = yx * e0 + yy * e1 + yz * e2; q.cz = zx * e0 + zy * e1 + zz * e2;
                    e0 = q.dx; e1 = q.dy; e2 = q.dz; q.dx = xx * e0 + xy * e1 + xz * e2; q.dy = yx * e0 + yy * e1 + yz * e2; q.dz = zx * e0 + zy * e1 + zz * e2;
                    e0 = q.fx; e1 = q.fy; e2 = q.fz; q.fx = xx * e0 + xy * e1 + xz * e2; q.fy = yx * e0 + yy * e1 + yz * e2; q.fz = zx * e0 + zy * e1 + zz * e2;
                }
            }
            nextDrift = new Vector3(driftX, driftY, driftZ);
            // (a flame's gas is gone before it has got anywhere: its box is the flame's own length and no longer)
            float reaches = riding ? 0.004f : Ahead;
            for (int i = 0; i < n; i++)
            {
                float x = a[i].x, y = a[i].y, z = a[i].z, r = a[i].r;
                if (a[i].life < 0f) continue;
                // (with room for where each will have got to before the next grid is ready, the box going along as it does:
                // the shader carries the smoke on meanwhile, see Carry, and a blast outruns its box otherwise)
                float gx = (a[i].vx + a[i].kx - driftX) * reaches, gy = (a[i].vy + a[i].ky - driftY) * reaches, gz = (a[i].vz + a[i].kz - driftZ) * reaches;
                if (x - r + (gx < 0f ? gx : 0f) < x0) x0 = x - r + (gx < 0f ? gx : 0f);
                if (x + r + (gx > 0f ? gx : 0f) > x1) x1 = x + r + (gx > 0f ? gx : 0f);
                if (y - r + (gy < 0f ? gy : 0f) < y0) y0 = y - r + (gy < 0f ? gy : 0f);
                if (y + r + (gy > 0f ? gy : 0f) > y1) y1 = y + r + (gy > 0f ? gy : 0f);
                if (z - r + (gz < 0f ? gz : 0f) < z0) z0 = z - r + (gz < 0f ? gz : 0f);
                if (z + r + (gz > 0f ? gz : 0f) > z1) z1 = z + r + (gz > 0f ? gz : 0f);
                sx += x; sy += y; sz += z; sxx += (double)x * x; syy += (double)y * y; szz += (double)z * z; sr += r;
                live++;
            }
            if (live == 0 || x1 <= x0) return;
            // The whole box round everything, for the ships and the ground under it...
            // (in the site's own axes whichever way the grid lies)
            if (tilt && wx1 > wx0) { ax0 = wx0; ay0 = wy0; az0 = wz0; ax1 = wx1; ay1 = wy1; az1 = wz1; }
            else { ax0 = x0; ay0 = y0; az0 = z0; ax1 = x1; ay1 = y1; az1 = z1; }
            // ...and the stretch the grid covers: all of the cloud, down to its last wisp, unless something has
            // strayed far from the rest (see Keep). Round that goes a band a few cells wide in which what does
            // lie outside is faded away. Where the band is depends on the cloud alone and moves as smoothly as
            // the cloud does. (It used to be the faces of the grid's box, which sit on whole cells: a wisp at
            // the edge then lost a part of itself each time the box moved a cell.)
            float typical = (float)(sr / live);
            if (!tilt)
            {
                coreAt = new Vector3((float)(sx / live), (float)(sy / live), (float)(sz / live));
                coreSpread = new Vector3((float)Math.Sqrt(Math.Max(0.0, sxx / live - (sx / live) * (sx / live))), (float)Math.Sqrt(Math.Max(0.0, syy / live - (sy / live) * (sy / live))), (float)Math.Sqrt(Math.Max(0.0, szz / live - (sz / live) * (sz / live))));
                coreKnown = true;
            }
            else coreKnown = false;
            // (for 0.6 s after a blast, or longer for one that threw earth up out of the ground, see Thrown: as only for 0.6 s, a bomb's
            // jets of earth were cut off at about 18 m, where the bulk of its bits, all low, put the cloud's edge, and its earth
            // stood as a dark ball on a stalk)
            float fresh = lightTime - lastBlast, far = fresh < openFor ? 6.4f : fresh > openFor + 0.6f ? 3.2f : 6.4f - 3.2f * (fresh - openFor) / 0.6f;
            Keep(sx, sxx, live, typical, far, ref x0, ref x1);
            Keep(sy, syy, live, typical, far, ref y0, ref y1);
            Keep(sz, szz, live, typical, far, ref z0, ref z1);
            float small = riding ? 1f : 3f;
            if (x1 - x0 < 2f * small) { float m = (x0 + x1) * 0.5f; x0 = m - small; x1 = m + small; }
            if (y1 - y0 < 2f * small) { float m = (y0 + y1) * 0.5f; y0 = m - small; y1 = m + small; }
            if (z1 - z0 < 2f * small) { float m = (z0 + z1) * 0.5f; z0 = m - small; z1 = m + small; }
            if (vented)
            {
                // An engine's smoke lies along the way the engine went: a trail a hundred metres long and a few wide, or
                // over a pad a cloud a hundred metres wide and a few high. A box fitted as closely as that has cells
                // like sheets of paper in its narrow directions, and each puff then lies across hundreds of them: putting
                // the puffs on the grid took ten times as long as for a blast with as many. So no side of such a box is
                // less than nineteen puffs' radii: its cells are then never much finer than a third of a puff.
                // (A ship's flames are a finer thing, and few: the box is as narrow as they are, with a little to spare.)
                float least = riding ? Math.Max(2f, 5f * typical) : Math.Max(6f, 19f * typical);
                if (x1 - x0 < least) { float m = (x0 + x1) * 0.5f; x0 = m - 0.5f * least; x1 = m + 0.5f * least; }
                if (z1 - z0 < least) { float m = (z0 + z1) * 0.5f; z0 = m - 0.5f * least; z1 = m + 0.5f * least; }
                // (upward only where it lies on the ground: there is no smoke under that)
                if (y1 - y0 < least) { if (hasGround && !tilt) y1 = y0 + least; else { float m = (y0 + y1) * 0.5f; y0 = m - 0.5f * least; y1 = m + 0.5f * least; } }
            }
            shadeFar = vented ? Math.Min(300f, Math.Max(15f, 4f * typical)) : 0f;
            float cx = (x1 - x0) / (G - 6f), cy = (y1 - y0) / (G - 6f), cz = (z1 - z0) / (G - 6f);       // the cells that leave room for the band on both sides
            // (Settings.TestHoldCells 1, for finding out what a ship's patch's cells stepping up to the next size does to the look: they
            // don't, and what the grid covers is narrowed about its middle to what the cells in use can hold, the band at its ends with it.
            // 2: every patch with an engine's smoke in it, a trail's too.)
            if ((riding && Settings.TestHoldCells == 1f) || ((riding || vented) && Settings.TestHoldCells == 2f))
            {
                if (heldX > 0f && cx > heldX) { float m = (x0 + x1) * 0.5f; x0 = m - 0.5f * (G - 6f) * heldX; x1 = m + 0.5f * (G - 6f) * heldX; cx = heldX; }
                if (heldY > 0f && cy > heldY) { float m = (y0 + y1) * 0.5f; y0 = m - 0.5f * (G - 6f) * heldY; y1 = m + 0.5f * (G - 6f) * heldY; cy = heldY; }
                if (heldZ > 0f && cz > heldZ) { float m = (z0 + z1) * 0.5f; z0 = m - 0.5f * (G - 6f) * heldZ; z1 = m + 0.5f * (G - 6f) * heldZ; cz = heldZ; }
            }
            keepX0 = x0 - 2.5f * cx; keepX1 = x1 + 2.5f * cx; keepY0 = y0 - 2.5f * cy; keepY1 = y1 + 2.5f * cy; keepZ0 = z0 - 2.5f * cz; keepZ1 = z1 + 2.5f * cz;
            fadeX = 1f / (2.5f * cx); fadeY = 1f / (2.5f * cy); fadeZ = 1f / (2.5f * cz);
            float wx = keepX1 - keepX0, wy = keepY1 - keepY0, wz = keepZ1 - keepZ0;
            // The smallest thing the grid can hold is a ball a cell or two across, and smaller particles are
            // spread to that. That size follows the size of the cloud smoothly: were it the size of the cells
            // themselves, which change in steps, small puffs would turn fainter in a jump at every step.
            float wanted = Math.Max(cx, Math.Max(cy, cz));
            // (For an engine's trail, which is long one way and narrow the others, the smallest of the three: a puff need
            // be no wider than the cells across the trail can hold, and along it, where the cells are long, each is drawn
            // out to a cell's length anyway, see Deposit. Taken from the longest, every puff of a trail three hundred
            // metres long was spread into a ball thirteen metres across, and the rocket flew inside its own smoke.)
            if (vented) wanted = Math.Min(cx, Math.Min(cy, cz));
            float since = lightBefore < 0f ? 1e3f : lightTime - lightBefore;
            lightBefore = lightTime;
            if (grainSize <= 0f || since > 5f || wanted > grainSize) grainSize = wanted;
            else grainSize += (wanted - grainSize) * (1f - (float)Math.Exp(-since / 3f));
            // Nor is anything spread over less than the particles stand apart, taking the cloud as a whole: where a blast
            // has flung them wide (in thin air, in a vacuum) each would otherwise show as a ball of its own.
            float apartNow = (float)Math.Pow(0.3 * wx * wy * wz / Math.Max(60, n), 1.0 / 3.0);
            if (spacing <= 0f || since > 5f) spacing = apartNow;
            else spacing += (apartNow - spacing) * (1f - (float)Math.Exp(-since / 1.5f));
            // (more so where there is little air to gather the smoke into puffs, which is what hides it elsewhere)
            // (but never over more than a few cells: dust flung far and wide in a vacuum is not a cloud to be filled in)
            leastReach = Math.Max(2.4f * grainSize, Math.Min(4f * grainSize, (2f - 0.75f * Math.Min(1f, grip * 1.6f)) * spacing));
            // (Not an engine's smoke, which is laid puff upon puff along a line: how far apart its puffs stand "taking the
            // cloud as a whole" is the emptiness of the box round the line, and going by that the trail was spread to
            // nine metres across where its puffs were three.)
            if (vented && (!blasted || lightTime - lastBlast > 6f)) leastReach = 2.4f * grainSize;
            // The grid must not be re-fitted a little differently every time, or the smoke shimmers as it is
            // sampled on ever-shifting cells. So the cells only come in set sizes, a quarter apart, which grow
            // as soon as the cloud needs it but shrink only when it needs much less; and the box is placed on
            // whole cells, so that as it follows the cloud its cells stay where they were.
            float test = Settings.TestCell, nudge = Settings.TestShift;
            dX = Rung(cx, ref heldX) * test; dY = Rung(cy, ref heldY) * test; dZ = Rung(cz, ref heldZ) * test;
            fineX = Math.Max(cx * test, dX / 1.26f); fineY = Math.Max(cy * test, dY / 1.26f); fineZ = Math.Max(cz * test, dZ / 1.26f);
            wx = dX * G; wy = dY * G; wz = dZ * G;
            // (the box starts on a whole cell at or before the start of that stretch, and being a cell longer than it, reaches past its end)
            x0 = ((float)Math.Floor(keepX0 / dX) + nudge) * dX; y0 = ((float)Math.Floor(keepY0 / dY) + nudge) * dY; z0 = ((float)Math.Floor(keepZ0 / dZ) + nudge) * dZ;
            x1 = x0 + wx; y1 = y0 + wy; z1 = z0 + wz;
            dVolume = dX * dY * dZ;
            nx0 = x0; ny0 = y0; nz0 = z0; nx1 = x1; ny1 = y1; nz1 = z1; nix = 1f / dX; niy = 1f / dY; niz = 1f / dZ;
            cellNext = Math.Min(dX, Math.Min(dY, dZ));

#if DEV
            if (Settings.TestView == 8f && vented && time - fedAt < 0.5f)
                Debug.Log("[VolumetricExplosions] trace: grid of patch " + GetHashCode() % 1000 + " at " + lightTime.ToString("F2") + ": " + n + " puffs, mean radius " + typical.ToString("F1") + ", cells " + dX.ToString("F2") + " " + dY.ToString("F2") + " " + dZ.ToString("F2") +
                          ", grain " + grainSize.ToString("F2") + ", nothing over less than " + leastReach.ToString("F2") + ", apart " + spacing.ToString("F2") + (tilt ? ", turned" : ""));
#endif
            lightCount = n;
            lightFloored = hasGround && !tilt; lightGroundY = groundY; lightGroundSX = groundSX; lightGroundSZ = groundSZ;
            lightWays = lightFloored ? GroundWays() : 0;
            if (lightFloored) Floors();
            // From here on it is all sums, and the library does them where there is one (see Native). What follows
            // after is the same in C#, for everywhere else.
            if (onlyBy != 1 && Settings.Native && nativeWork != IntPtr.Zero && NativeGrid(n, began)) return;
            ManagedGrid(n, began);
        }

        /// <summary>The second half of the making of a grid, in the game's own runtime: the particles onto the grid, the light through it, and the rest of what the shader asks for.</summary>
        void ManagedGrid(int n, long began)
        {
            NeedRoom();
            lightParts = n < 600 ? 1 : Math.Min(Air.Threads, Air.Few.MaxDegreeOfParallelism > 0 ? Air.Few.MaxDegreeOfParallelism : Air.Threads);
            for (int c = 0; c < field.Length; c++) Array.Clear(field[c], 0, G3);
            if (apart.Length < lightParts)
            {
                var more = new float[lightParts][][][];
                for (int part = 0; part < lightParts; part++)
                {
                    if (part < apart.Length) { more[part] = apart[part]; continue; }
                    more[part] = new float[Levels][][];
                    for (int level = 1; level < Levels; level++)
                    {
                        int side = G >> level;
                        int cube = side * side * side;
                        more[part][level] = new[] { Spares.Take<float>(cube), Spares.Take<float>(cube), Spares.Take<float>(cube), Spares.Take<float>(cube), Spares.Take<float>(cube) };
                    }
                }
                apart = more;
            }
            if (stands.Length < lightParts)
            {
                var room = new float[lightParts][];
                var which = new int[lightParts][];
                for (int part = 0; part < lightParts; part++) { room[part] = part < stands.Length ? stands[part] : Spares.Take<float>(G2); which[part] = part < rows.Length ? rows[part] : Spares.Take<int>(2 * G); }
                stands = room; rows = which;
            }
            for (int level = 1; level < Levels; level++)
            {
                if (!wideUsed[level]) continue;                  // (left clear the last time)
                wideUsed[level] = false;
                for (int part = 0; part < apart.Length; part++)
                    for (int c = 0; c < 5; c++) Array.Clear(apart[part][level][c], 0, apart[part][level][c].Length);
            }
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (lightParts == 1) Deposit(0);
            else Parallel.For(0, lightParts, Air.Few, depositBody);
            if (wideUsed[1] || wideUsed[2] || wideUsed[3]) Parallel.For(0, field.Length, Air.Few, gatherBody);
            long t1 = System.Diagnostics.Stopwatch.GetTimestamp();

            if (box == null) { if (sunUp) Parallel.Invoke(Air.Few, sunBody, skyBody, aroundBody); else Parallel.Invoke(Air.Few, skyBody, aroundBody); }
            else if (sunUp) Parallel.Invoke(Air.Few, sunBody, skyBody, aroundBody, carryBody);
            else Parallel.Invoke(Air.Few, skyBody, aroundBody, carryBody);
            long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (box != null) { Parallel.For(0, G, Air.Few, composeBody); Clearance(); }
            nextReady = true;
            lightTook = System.Diagnostics.Stopwatch.GetTimestamp() - began;
            // (for the development build: what each part of that took)
            Air.Stage[0] = t0 - began; Air.Stage[1] = t1 - t0; Air.Stage[6] = t2 - t1; Air.Stage[7] = began + lightTook - t2;
        }

        /// <summary>Room for the C# above to work in: allotted the first time it is wanted, which is never where the library makes the grids.</summary>
        void NeedRoom()
        {
            if (field != null) return;
            var wideNew = new float[Levels][][];
            for (int level = 1; level < Levels; level++)
            {
                int side = G >> level;
                int cube = side * side * side;
                wideNew[level] = new[] { Spares.Take<float>(cube), Spares.Take<float>(cube), Spares.Take<float>(cube), Spares.Take<float>(cube), Spares.Take<float>(cube) };
            }
            wide = wideNew;
            var spareNew = new float[5][][];
            for (int c = 0; c < spareNew.Length; c++) spareNew[c] = new[] { Spares.Take<float>(G * G / 2 * G / 2), Spares.Take<float>(G * G * G / 2) };
            spare = spareNew;
            layers = new[] { Spares.Take<float>(G2), Spares.Take<float>(G2), Spares.Take<float>(G2), Spares.Take<float>(G2) };
            anything = Spares.Take<float>(A3); roundSmoke = Spares.Take<float>(A3); roundPale = Spares.Take<float>(A3); roundDust = Spares.Take<float>(A3);
            var temp = new float[Carried][];
            for (int c = 0; c < Carried; c++) temp[c] = Spares.Take<float>(A3);
            carryTemp = temp;
            clearWork = Spares.Take<byte>((A + 2) * (A + 2) * (A + 2));
            field = new[] { Spares.Take<float>(G3), Spares.Take<float>(G3), Spares.Take<float>(G3), Spares.Take<float>(G3), Spares.Take<float>(G3) };
        }

        // ---- the same in C (see Native, and Native/vfxgrid.c)
        IntPtr nativeWork;                                        // the library's own room for this site's grids; nothing where there is no library
        readonly List<GCHandle> held = new List<GCHandle>();      // what of this site's memory the library writes to, kept where it is for as long as the site lasts
        readonly Dictionary<object, IntPtr> heldAt = new Dictionary<object, IntPtr>();
        readonly IntPtr[] carryAt = new IntPtr[Carried], restAt = new IntPtr[5];
        bool nativeComplained;
        int onlyBy;                                               // (for the check below: 1 has the next grid made by the C# whatever else)

#if DEV
        /// <summary>
        /// For the development build: how much of the smoke's small picture hides what is behind it, and how
        /// completely: of its pixels with any smoke in them, the share that hide less than half, half to nine
        /// tenths, nine tenths to 98%, 98% to all but a thousandth, and everything.
        /// </summary>
        public string Opacity()
        {
            if (small == null) return "no picture";
            var read = new Texture2D(small.width, small.height, TextureFormat.RGBAFloat, false, true);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = small;
            read.ReadPixels(new Rect(0, 0, small.width, small.height), 0, 0, false);
            RenderTexture.active = before;
            Color[] c = read.GetPixels();
            UnityEngine.Object.Destroy(read);
            int any = 0, thin = 0, half = 0, most = 0, nearly = 0, all = 0;
            foreach (Color one in c)
            {
                if (one.a < 0.02f) continue;
                any++;
                if (one.a < 0.5f) thin++; else if (one.a < 0.9f) half++; else if (one.a < 0.98f) most++; else if (one.a < 0.999f) nearly++; else all++;
            }
            if (any == 0) return "no smoke in the picture";
            return (100f * any / c.Length).ToString("F0") + "% of the picture has smoke; of that, hiding under half " + (100f * thin / any).ToString("F0") + "%, half to 90% " + (100f * half / any).ToString("F0") +
                   "%, 90 to 98% " + (100f * most / any).ToString("F0") + "%, 98 to 99.9% " + (100f * nearly / any).ToString("F0") + "%, everything " + (100f * all / any).ToString("F0") + "%";
        }

        Color[] kept;

        Color[] Picture()
        {
            var read = new Texture2D(small.width, small.height, TextureFormat.RGBAFloat, false, true);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = small;
            read.ReadPixels(new Rect(0, 0, small.width, small.height), 0, 0, false);
            RenderTexture.active = before;
            Color[] c = read.GetPixels();
            UnityEngine.Object.Destroy(read);
            return c;
        }

        /// <summary>
        /// For the development build: how long the rounds of the billows are just now (see Afresh), and how far the
        /// smoke in each cell of the coarser grid agrees about whose turn it is (1: all of it at the same point of
        /// its round; 0: at every point of it alike).
        /// </summary>
        public string DescribeTurns()
        {
            var rounds = new List<float>();
            var stirs = new List<float>();
            var pushes = new List<float>();
            var on = new int[Octaves];
            int fromEngines = 0;
            var speeds = new List<float>();
            var owns = new List<float>();
            float[] re = new float[A3], im = new float[A3], much = new float[A3];
            float sx0 = gx0 + slid.x, sy0 = gy0 + slid.y, sz0 = gz0 + slid.z, six = gix * 0.5f, siy = giy * 0.5f, siz = giz * 0.5f;
            for (int i = 0; i < count; i++)
            {
                if (p[i].life < 0f || p[i].r <= 0.01f || p[i].mass <= 0f || (p[i].flags & Ballistic) != 0) continue;
                rounds.Add(1f / Mathf.Max(p[i].pace, 1e-4f));
                if ((p[i].flags & Exhausted) != 0) fromEngines++;
                {
                    float rx = p[i].vx + p[i].kx - stepGoing.x, ry = p[i].vy + p[i].ky - stepGoing.y, rz = p[i].vz + p[i].kz - stepGoing.z;
                    speeds.Add(Mathf.Sqrt(rx * rx + ry * ry + rz * rz)); owns.Add(Mathf.Sqrt(p[i].vx * p[i].vx + p[i].vy * p[i].vy + p[i].vz * p[i].vz));
                }
                stirs.Add(p[i].turb);
                pushes.Add(Mathf.Sqrt(p[i].kx * p[i].kx + p[i].ky * p[i].ky + p[i].kz * p[i].kz));
                on[Mathf.Clamp((int)p[i].octave, 0, Octaves - 1)]++;
                float u = (p[i].x - sx0) * six, v = (p[i].y - sy0) * siy, w = (p[i].z - sz0) * siz;
                if (u < 0f || v < 0f || w < 0f || u >= A || v >= A || w >= A) continue;
                int cell = (int)u + ((int)v + (int)w * A) * A;
                float angle = 6.2831853f * p[i].turn;
                re[cell] += p[i].mass * Mathf.Cos(angle); im[cell] += p[i].mass * Mathf.Sin(angle); much[cell] += p[i].mass;
            }
            if (rounds.Count == 0) return "no smoke";
            rounds.Sort();
            stirs.Sort();
            pushes.Sort();
            Func<float, string> at = share => rounds[Mathf.Min((int)(share * rounds.Count), rounds.Count - 1)].ToString("F1");
            Func<List<float>, string> range = list => list[(int)(0.05f * (list.Count - 1))].ToString("F2") + " / " + list[(int)(0.5f * (list.Count - 1))].ToString("F2") + " / " + list[(int)(0.95f * (list.Count - 1))].ToString("F2");
            double agree = 0, all = 0, mixed = 0;
            for (int cell = 0; cell < A3; cell++)
            {
                if (much[cell] <= 0f) continue;
                double r = Math.Sqrt(re[cell] * re[cell] + im[cell] * im[cell]) / much[cell];
                agree += r * much[cell]; all += much[cell];
                if (r < 0.5) mixed += much[cell];
            }
            string each = "";
            for (int k = 0; k < Octaves; k++) each += (k > 0 ? ", " : "") + (100 * on[k] / rounds.Count) + "% on " + (1f / PerRound[k]).ToString("G3") + " s";
            // How far out of shape the billows are, as the grid in use has them. The pattern is read at where the smoke
            // "was"; where that changes more slowly from place to place than the place itself does, a lump of the
            // pattern is spread over more of the smoke: drawn out into a streak, by so many times its own length.
            // (For the big billows' three sets, each counting for as much smoke as there is and as much as it counts there.)
            string shape = "";
            if (gridReady)
            {
                float[][] c = carryNow;
                float perX = 0.25f * gix, perY = 0.25f * giy, perZ = 0.25f * giz;        // (one over twice a cell of the coarser grid)
                var drawn = new List<Vector3>();                // (how far drawn out, how much smoke it counts for, how fast that smoke is going)
                double tight15 = 0, tight2 = 0, tight3 = 0;
                double total = 0;
                for (int k = 1; k < A - 1; k++)
                    for (int j = 1; j < A - 1; j++)
                        for (int i = 1; i < A - 1; i++)
                        {
                            int cell = i + (j + k * A) * A;
                            if (c[0][cell] <= 1e-6f) continue;
                            float speed = Mathf.Sqrt(c[1][cell] * c[1][cell] + c[2][cell] * c[2][cell] + c[3][cell] * c[3][cell]);
                            for (int n = 0; n < 3; n++)
                            {
                                float counts = c[0][cell] * c[Counts + n][cell];
                                if (counts <= 0f) continue;
                                float[] ex = c[4 + 3 * n], ey = c[5 + 3 * n], ez = c[6 + 3 * n];
                                // (how where it "was" changes with the place, each way: its columns)
                                double a0 = (ex[cell + 1] - ex[cell - 1]) * perX + 1.0, a1 = (ey[cell + 1] - ey[cell - 1]) * perX, a2 = (ez[cell + 1] - ez[cell - 1]) * perX;
                                double b0 = (ex[cell + A] - ex[cell - A]) * perY, b1 = (ey[cell + A] - ey[cell - A]) * perY + 1.0, b2 = (ez[cell + A] - ez[cell - A]) * perY;
                                double c0 = (ex[cell + A * A] - ex[cell - A * A]) * perZ, c1 = (ey[cell + A * A] - ey[cell - A * A]) * perZ, c2 = (ez[cell + A * A] - ez[cell - A * A]) * perZ + 1.0;
                                // (the least it changes by, any way at all: the square root of the least of the three numbers that
                                // belong to those columns' products with one another)
                                double m00 = a0 * a0 + a1 * a1 + a2 * a2, m11 = b0 * b0 + b1 * b1 + b2 * b2, m22 = c0 * c0 + c1 * c1 + c2 * c2;
                                double m01 = a0 * b0 + a1 * b1 + a2 * b2, m02 = a0 * c0 + a1 * c1 + a2 * c2, m12 = b0 * c0 + b1 * c1 + b2 * c2;
                                double q = (m00 + m11 + m22) / 3.0, off = m01 * m01 + m02 * m02 + m12 * m12;
                                double spread = Math.Sqrt(((m00 - q) * (m00 - q) + (m11 - q) * (m11 - q) + (m22 - q) * (m22 - q) + 2.0 * off) / 6.0), least = q, most = q;
                                if (spread > 1e-9)
                                {
                                    double d00 = (m00 - q) / spread, d11 = (m11 - q) / spread, d22 = (m22 - q) / spread, d01 = m01 / spread, d02 = m02 / spread, d12 = m12 / spread;
                                    double half3 = 0.5 * (d00 * (d11 * d22 - d12 * d12) - d01 * (d01 * d22 - d12 * d02) + d02 * (d01 * d12 - d11 * d02));
                                    double angle = Math.Acos(half3 < -1.0 ? -1.0 : half3 > 1.0 ? 1.0 : half3) / 3.0;
                                    least = q + 2.0 * spread * Math.Cos(angle + 2.0943951);
                                    most = q + 2.0 * spread * Math.Cos(angle);
                                }
                                // (and the most it changes by: how many times over the pattern is squeezed there)
                                double tight = Math.Sqrt(Math.Max(most, 0.0));
                                if (tight > 1.5) tight15 += counts;
                                if (tight > 2.0) tight2 += counts;
                                if (tight > 3.0) tight3 += counts;
                                drawn.Add(new Vector3((float)(1.0 / Math.Sqrt(Math.Max(least, 0.0004))), counts, speed));
                                total += counts;
                            }
                        }
                if (total > 0)
                {
                    Func<List<Vector3>, double, string> say = (list, all) =>
                    {
                        list.Sort((x, y) => x.x.CompareTo(y.x));
                        double run = 0, over2 = 0, over3 = 0, over5 = 0;
                        float half = 0f, tenth = 0f;
                        foreach (Vector3 one in list)
                        {
                            run += one.y;
                            if (half == 0f && run >= 0.5 * all) half = one.x;
                            if (tenth == 0f && run >= 0.9 * all) tenth = one.x;
                            if (one.x > 2f) over2 += one.y;
                            if (one.x > 3f) over3 += one.y;
                            if (one.x > 5f) over5 += one.y;
                        }
                        return half.ToString("F2") + " times their length half-way, " + tenth.ToString("F2") + " for the worst tenth; more than twice for " + (100.0 * over2 / all).ToString("F1") + "%, three times for "
                            + (100.0 * over3 / all).ToString("F1") + "%, five times for " + (100.0 * over5 / all).ToString("F1") + "%";
                    };
                    shape = "; billows drawn out: " + say(drawn, total) + "; squeezed more than one and a half times for " + (100.0 * tight15 / total).ToString("F1") + "% of the smoke, twice for " + (100.0 * tight2 / total).ToString("F1") + "%, three times for " + (100.0 * tight3 / total).ToString("F1") + "%";
                    // (and the same for the tenth of the smoke that is going fastest: the column over a fire, for one)
                    drawn.Sort((x, y) => y.z.CompareTo(x.z));
                    var quick = new List<Vector3>();
                    double some = 0;
                    foreach (Vector3 one in drawn) { if (some >= 0.1 * total) break; quick.Add(one); some += one.y; }
                    if (quick.Count > 0) shape += "; in the fastest tenth of the smoke (" + quick[quick.Count - 1].z.ToString("F1") + " m/s and up): " + say(quick, some);
                }
            }
            speeds.Sort(); owns.Sort();
            return rounds.Count + " puffs (" + (100 * fromEngines / rounds.Count) + "% from engines" + (riding ? ", riding" : "") + (gridReady ? "" : ", no grid") + "; against the pattern's going " + stepGoing.magnitude.ToString("F0") + " m/s: " + range(speeds) + " m/s, their own " + range(owns) + "): " + each + shape + "; the air would have a round last (seconds) " + at(0.05f) + " for the quickest twentieth, " + at(0.25f) + " at a quarter, " + at(0.5f) + " half-way, " + at(0.75f) + " at three quarters, " + at(0.95f) + " for the slowest twentieth; stirred at (m/s, least twentieth / half-way / most twentieth) " + range(stirs) + ", pushed by a blast at " + range(pushes) + "; "
                + (all > 0 ? "agreement about whose turn it is, cell by cell: " + (agree / all).ToString("F2") + " on the whole, " + (100.0 * mixed / all).ToString("F0") + "% of the smoke in cells under 0.5" : "none of it inside the grid");
        }

        static readonly Vector3[] Ways =
        {
            new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f), new Vector3(0f, 0f, 1f),
            new Vector3(0.7071f, 0.7071f, 0f), new Vector3(0.7071f, -0.7071f, 0f), new Vector3(0.7071f, 0f, 0.7071f), new Vector3(0.7071f, 0f, -0.7071f), new Vector3(0f, 0.7071f, 0.7071f), new Vector3(0f, 0.7071f, -0.7071f),
            new Vector3(0.5774f, 0.5774f, 0.5774f), new Vector3(0.5774f, 0.5774f, -0.5774f), new Vector3(0.5774f, -0.5774f, 0.5774f), new Vector3(-0.5774f, 0.5774f, 0.5774f),
        };

        /// <summary>(What this patch made of the sun and the sky when it last looked: for Air.SunNow.)</summary>
        internal string SunSays() =>
            "sun " + sunR.ToString("F3") + " " + sunG.ToString("F3") + " " + sunB.ToString("F3") + " (lamp " +
            (sunLamp == null ? "none" : "'" + sunLamp.name + "' " + sunLamp.color.ToString() + " x " + sunLamp.intensity.ToString("G4")) + "), day " +
            daylight.ToString("F2") + ", clouds keep " + sunHidden.ToString("F2") + ", sky " + ambR.ToString("F4") + " " + ambG.ToString("F4") + " " + ambB.ToString("F4");

        /// <summary>For the development build: keep the picture of the smoke as it was drawn in the last frame (before it is enlarged and put on the screen), to compare a later one against.</summary>
        public string Keep()
        {
            if (small == null) return "no picture";
            kept = Picture();
            return "kept " + small.width + " by " + small.height;
        }

        /// <summary>
        /// For the development build: how the picture of the smoke now differs from the one kept. In 255ths, as
        /// an eight-bit screen would show them: how much of what is behind is hidden, and the smoke's own light.
        /// </summary>
        public string Differ()
        {
            if (small == null || kept == null) return "nothing kept";
            Color[] now = Picture();
            if (now.Length != kept.Length) return "the picture has changed size";
            int smoky = 0, any = 0, one = 0, two = 0, four = 0, gone = 0;
            double sumHide = 0, sumLight = 0, worstHide = 0, worstLight = 0;
            for (int n = 0; n < now.Length; n++)
            {
                Color a = kept[n], b = now[n];
                if (a.a < 0.5f / 255f && b.a < 0.5f / 255f) continue;
                smoky++;
                double hide = Math.Abs(a.a - b.a) * 255.0, light = Math.Max(Math.Abs(a.r - b.r), Math.Max(Math.Abs(a.g - b.g), Math.Abs(a.b - b.b))) * 255.0, most = Math.Max(hide, light);
                sumHide += hide; sumLight += light;
                if (hide > worstHide) worstHide = hide;
                if (light > worstLight) worstLight = light;
                if (most > 0.01) any++;
                if (most > 1.0) one++;
                if (most > 2.0) two++;
                if (most > 4.0) four++;
                if (a.a >= 0.5f / 255f && b.a < 0.5f / 255f) gone++;
            }
            if (smoky == 0) return "no smoke in either picture";
            return smoky + " pixels with smoke (" + (100.0 * smoky / now.Length).ToString("F0") + "% of the picture): " + (100.0 * any / smoky).ToString("F1") + "% differ at all, " + (100.0 * one / smoky).ToString("F2") + "% by more than 1 of 255, " +
                   (100.0 * two / smoky).ToString("F2") + "% by more than 2, " + (100.0 * four / smoky).ToString("F3") + "% by more than 4; on average " + (sumHide / smoky).ToString("F3") + " in what is hidden and " + (sumLight / smoky).ToString("F3") +
                   " in the light; at worst " + worstHide.ToString("F2") + " and " + worstLight.ToString("F2") + "; " + (100.0 * gone / smoky).ToString("F1") + "% had a trace of smoke and now have none";
        }

        /// <summary>For the development build: every particle written to a file, a line each (place, radius, how it grows, mass, heat, age, life, flame, the blast's push left in it).</summary>
        public string Dump(string path)
        {
            var text = new System.Text.StringBuilder();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            for (int i = 0; i < count; i++)
                text.Append(string.Format(inv, "{0:F2} {1:F2} {2:F2} {3:F3} {4:F3} {5:F4} {6:F3} {7:F2} {8:F2} {9:F3} {10:F2} {11:F2} {12:F2} {13:F3}\n", p[i].x, p[i].y, p[i].z, p[i].r, p[i].grow, p[i].mass, p[i].heat, p[i].age, p[i].life, p[i].flame, p[i].kx, p[i].ky, p[i].kz, p[i].swell));
            System.IO.File.WriteAllText(path, text.ToString());
            return count + " particles written to " + path;
        }

        /// <summary>
        /// For the development build: one grid made both ways from the same particles (the C# on one thread, so
        /// that it adds things up in the same order), and how far apart the two come out. They are the same sums,
        /// but the game's runtime carries some of them at higher precision on the way: so, not the same to the
        /// last bit, but nowhere apart by more than the last place of what is handed to the shader. Then, where the
        /// library made its grid on several threads (2026-11-09), the same grid from it once more on one thread,
        /// and how many numbers of the two differ: none, if the threads change nothing.
        /// </summary>
        public string NativeCheck()
        {
            if (nativeWork == IntPtr.Zero) return "no library";
            if (lighting != null) { try { lighting.Wait(); } catch (Exception) { } }
            if (lightCount == 0 || count == 0) return "no particles";
            int threads = Air.Few.MaxDegreeOfParallelism;
            bool native = Settings.Native;
            Air.Few.MaxDegreeOfParallelism = 1;
            Settings.Native = true;
            try
            {
                onlyBy = 1;
                // (A turned grid turns its copy of the smoke in place, as it makes the grid: so the copy as it was is
                // put back before the library's turn, or the library is handed the smoke turned twice.)
                P[] asSeen = (P[])seen.Clone();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                Lighting();
                double managedMs = clock.Elapsed.TotalMilliseconds;
                Color32[] a = (Color32[])cellsA.Clone(), b = (Color32[])cellsB.Clone(), c = (Color32[])cellsC.Clone(), d = (Color32[])cellsD.Clone();
                byte[] clears = (byte[])cellsClear.Clone();
                var rest = new ushort[cellsRest.Length][];
                for (int n = 0; n < rest.Length; n++) rest[n] = (ushort[])cellsRest[n].Clone();
                float[] sun = (float[])sunNext.Clone(), sky = (float[])skyNext.Clone();
                var carried = new float[Carried][];
                for (int n = 0; n < Carried; n++) carried[n] = (float[])carryNext[n].Clone();
                Color32[] e = (Color32[])cellsE.Clone();
                float[] pulls = (float[])strainNext.Clone();
                float fastest = nextFastest;
                onlyBy = 0;
                Array.Copy(asSeen, seen, asSeen.Length);
                clock.Restart();
                Lighting();
                double nativeMs = clock.Elapsed.TotalMilliseconds;
                if (!Settings.Native) return "the library would not make a grid";
                var text = new System.Text.StringBuilder();
                text.Append(lightCount + " particles; the C# on one thread " + managedMs.ToString("F1") + " ms, the library " + nativeMs.ToString("F1") + " ms. Apart by at most: ");
                int worst = 0, differ = 0;
                for (int n = 0; n < G3; n++) { int x = Math.Abs((b[n].r << 8 | b[n].g) - (cellsB[n].r << 8 | cellsB[n].g)); if (x > 0) differ++; if (x > worst) worst = x; }
                text.Append("smoke " + worst + " of 65535 (" + differ + " cells of " + G3 + " differ)");
                worst = 0; differ = 0;
                for (int n = 0; n < G3; n++) { int x = Math.Abs((b[n].b << 8 | b[n].a) - (cellsB[n].b << 8 | cellsB[n].a)); if (x > 0) differ++; if (x > worst) worst = x; }
                text.Append(", flame " + worst + " of 65535 (" + differ + ")");
                worst = 0; differ = 0;
                for (int n = 0; n < G3; n++) { int x = Math.Abs((a[n].r << 8 | a[n].g) - (cellsA[n].r << 8 | cellsA[n].g)); if (x > 0) differ++; if (x > worst) worst = x; }
                text.Append(", smoke towards the sun " + worst + " of 65535 (" + differ + ")");
                worst = 0; differ = 0;
                for (int n = 0; n < G3; n++) { int x = Math.Max(Math.Abs(a[n].b - cellsA[n].b), Math.Abs(a[n].a - cellsA[n].a)); if (x > 0) differ++; if (x > worst) worst = x; }
                text.Append(", sky and heat " + worst + " of 255 (" + differ + ")");
                worst = 0; differ = 0;
                for (int n = 0; n < A3; n++) { int x = Math.Max(Math.Max(Math.Abs(c[n].r - cellsC[n].r), Math.Abs(c[n].g - cellsC[n].g)), Math.Max(Math.Abs(c[n].b - cellsC[n].b), Math.Abs(c[n].a - cellsC[n].a))); if (x > 0) differ++; if (x > worst) worst = x; }
                text.Append(", round about " + worst + " of 255 (" + differ + " of " + A3 + ")");
                worst = 0; differ = 0;
                for (int n = 0; n < A3; n++) { int x = Math.Max(Math.Max(Math.Abs(d[n].r - cellsD[n].r), Math.Abs(d[n].g - cellsD[n].g)), Math.Max(Math.Abs(d[n].b - cellsD[n].b), Math.Abs(d[n].a - cellsD[n].a))); if (x > 0) differ++; if (x > worst) worst = x; }
                text.Append(", going and squeeze " + worst + " of 255 (" + differ + ")");
                worst = 0; differ = 0;
                for (int n = 0; n < A3; n++) { int x = Math.Max(Math.Max(Math.Abs(e[n].r - cellsE[n].r), Math.Abs(e[n].g - cellsE[n].g)), Math.Max(Math.Abs(e[n].b - cellsE[n].b), Math.Abs(e[n].a - cellsE[n].a))); if (x > 0) differ++; if (x > worst) worst = x; }
                text.Append(", whose turn " + worst + " of 255 (" + differ + ")");
                // (Where the smoke "was", as handed to the shader: read back as metres, since as half-precision numbers a
                // difference of a thousandth of a millimetre in something next to nothing is several places of the number.)
                double apart = 0; int codes = 0;
                bool halves = Assets.SixteenAsHalves;
                for (int k = 0; k < rest.Length; k++)
                    for (int n = 0; n < rest[k].Length; n++)
                    {
                        int number = k * 4 + (n & 3);
                        if (number >= 3 * Reckonings) continue;
                        double one = halves ? Mathf.HalfToFloat(rest[k][n]) : (rest[k][n] / 65535.0 - 0.5) * 2 * RestFar, other = halves ? Mathf.HalfToFloat(cellsRest[k][n]) : (cellsRest[k][n] / 65535.0 - 0.5) * 2 * RestFar;
                        apart = Math.Max(apart, Math.Abs(one - other));
                        // (and the library's packing of its own number against Unity's packing of the same number)
                        int unity = halves ? Mathf.FloatToHalf(carryNext[4 + number][n >> 2]) : Far(carryNext[4 + number][n >> 2]);
                        codes = Math.Max(codes, Math.Abs(unity - cellsRest[k][n]));
                    }
                text.Append(", where it was, as handed over, " + apart.ToString("G3") + " m (the library's packing of a number against the game's own: at most " + codes + " apart)");
                worst = 0; differ = 0;
                for (int n = 0; n < A3; n++) { int x = Math.Abs(clears[n] - cellsClear[n]); if (x > 0) differ++; if (x > worst) worst = x; }
                text.Append(", clear air " + worst + " cells (" + differ + ")");
                double far = 0, most = 0;
                for (int n = 0; n < G3; n++) { far = Math.Max(far, Math.Max(Math.Abs(sun[n] - sunNext[n]), Math.Abs(sky[n] - skyNext[n]))); most = Math.Max(most, Math.Max(Math.Abs(sun[n]), Math.Abs(sky[n]))); }
                text.Append("; light for the sprites " + far.ToString("G3") + " (in numbers up to " + most.ToString("G3") + ")");
                far = 0; most = 0;
                for (int k = 4; k < Counts; k++)
                    for (int n = 0; n < A3; n++) { far = Math.Max(far, Math.Abs(carried[k][n] - carryNext[k][n])); most = Math.Max(most, Math.Abs(carried[k][n])); }
                text.Append(", where it was, in metres, " + far.ToString("G3") + " (up to " + most.ToString("G3") + "), fastest " + fastest.ToString("G6") + " against " + nextFastest.ToString("G6"));
                far = 0; most = 0;
                for (int n = 0; n < A3; n++) { far = Math.Max(far, Math.Abs(carried[Rate][n] - carryNext[Rate][n])); most = Math.Max(most, Math.Abs(carried[Rate][n])); }
                text.Append(", rounds a second " + far.ToString("G3") + " (up to " + most.ToString("G3") + ")");
                far = 0; most = 0;
                for (int n = 0; n < A3; n++) { far = Math.Max(far, Math.Abs(pulls[n] - strainNext[n])); most = Math.Max(most, Math.Abs(pulls[n])); }
                text.Append(", pulled out of shape " + far.ToString("G3") + " a second (up to " + most.ToString("G3") + ")");
                // (And the library against itself, where it has made that grid on several threads: the same grid once
                // more on one thread. The threads only share out the same sums, each cell's in the same order, so the
                // two must be the same to the last bit.)
                if (Settings.TestGridThreads != 1f)
                {
                    Color32[][] colours = { (Color32[])cellsA.Clone(), (Color32[])cellsB.Clone(), (Color32[])cellsC.Clone(), (Color32[])cellsD.Clone(), (Color32[])cellsE.Clone() };
                    byte[] clears2 = (byte[])cellsClear.Clone();
                    var rest2 = new ushort[cellsRest.Length][];
                    for (int n = 0; n < rest2.Length; n++) rest2[n] = (ushort[])cellsRest[n].Clone();
                    var numbers = new List<float[]> { (float[])sunNext.Clone(), (float[])skyNext.Clone(), (float[])strainNext.Clone() };
                    for (int n = 0; n < Carried; n++) numbers.Add((float[])carryNext[n].Clone());
                    float fastest2 = nextFastest, asked = Settings.TestGridThreads;
                    Settings.TestGridThreads = 1f;
                    Array.Copy(asSeen, seen, asSeen.Length);
                    Lighting();
                    Settings.TestGridThreads = asked;
                    if (!Settings.Native) return text + "; the library would not make the grid again on one thread";
                    Color32[][] colours1 = { cellsA, cellsB, cellsC, cellsD, cellsE };
                    var numbers1 = new List<float[]> { sunNext, skyNext, strainNext };
                    for (int n = 0; n < Carried; n++) numbers1.Add(carryNext[n]);
                    long unlike = fastest2 != nextFastest ? 1 : 0;
                    for (int k = 0; k < colours.Length; k++)
                        for (int n = 0; n < colours[k].Length; n++)
                            if (colours[k][n].r != colours1[k][n].r || colours[k][n].g != colours1[k][n].g || colours[k][n].b != colours1[k][n].b || colours[k][n].a != colours1[k][n].a) unlike++;
                    for (int n = 0; n < clears2.Length; n++) if (clears2[n] != cellsClear[n]) unlike++;
                    for (int k = 0; k < rest2.Length; k++)
                        for (int n = 0; n < rest2[k].Length; n++) if (rest2[k][n] != cellsRest[k][n]) unlike++;
                    for (int k = 0; k < numbers.Count; k++)
                    {
                        byte[] bits = new byte[numbers[k].Length * 4], bits1 = new byte[bits.Length];
                        Buffer.BlockCopy(numbers[k], 0, bits, 0, bits.Length);
                        Buffer.BlockCopy(numbers1[k], 0, bits1, 0, bits.Length);
                        for (int n = 0; n < bits.Length; n += 4) if (bits[n] != bits1[n] || bits[n + 1] != bits1[n + 1] || bits[n + 2] != bits1[n + 2] || bits[n + 3] != bits1[n + 3]) unlike++;
                    }
                    text.Append("; the library on its threads against on one thread: " + unlike + " numbers differ");
                }
                return text.ToString();
            }
            finally
            {
                onlyBy = 0;
                Air.Few.MaxDegreeOfParallelism = threads;
                Settings.Native = native && Settings.Native;
            }
        }
#endif

        IntPtr Hold(object array)
        {
            GCHandle handle = GCHandle.Alloc(array, GCHandleType.Pinned);
            held.Add(handle);
            IntPtr at = handle.AddrOfPinnedObject();
            heldAt[array] = at;
            return at;
        }

        void NativeBegin()
        {
            nativeWork = Native.New();
            if (nativeWork == IntPtr.Zero) return;
            Hold(sunThrough); Hold(skyThrough); Hold(sunNext); Hold(skyNext);
            for (int c = 0; c < Carried; c++) { Hold(carryNext[c]); Hold(carryNow[c]); }
            Hold(cellsA); Hold(cellsB); Hold(cellsC); Hold(cellsD); Hold(cellsClear); Hold(floors); Hold(cellsE); Hold(strainNext); Hold(strainNow); Hold(BellList);
            for (int n = 0; n < cellsRest.Length; n++) restAt[n] = Hold(cellsRest[n]);
            Hold(carryAt); Hold(restAt);
        }

        void NativeEnd()
        {
            if (nativeWork != IntPtr.Zero) { Native.Free(nativeWork); nativeWork = IntPtr.Zero; }
            foreach (GCHandle handle in held) handle.Free();
            held.Clear();
            heldAt.Clear();
        }

        static float threadsSet;                                  // what the library was last told of Settings.TestGridThreads (it starts at nought, as that does)

        /// <summary>The second half of the making of a grid, by the library. False if it would not (which it says why, once): the C# then makes this grid and every one after.</summary>
        bool NativeGrid(int n, long began)
        {
            var g = new Native.Grid
            {
                size = Marshal.SizeOf(typeof(Native.Grid)), g = G, a = A, levels = Levels, carried = Carried,
                count = n, drawn = box != null ? 1 : 0, sunUp = sunUp ? 1 : 0, halves = Assets.SixteenAsHalves ? 1 : 0,
                x0 = nx0, y0 = ny0, z0 = nz0, dX = dX, dY = dY, dZ = dZ,
                keepX0 = keepX0, keepX1 = keepX1, keepY0 = keepY0, keepY1 = keepY1, keepZ0 = keepZ0, keepZ1 = keepZ1, fadeX = fadeX, fadeY = fadeY, fadeZ = fadeZ,
                leastReach = leastReach, floored = lightWays, floors = heldAt[floors], thick = Settings.Thick, hold = grip < 0.55f ? 0.55f : grip, goesX = nextDrift.x, goesY = nextDrift.y, goesZ = nextDrift.z, ahead = Ahead,
                sunX = gridSun.x, sunY = gridSun.y, sunZ = gridSun.z, repeat = lightRepeat, skyX = gridUp.x, skyY = gridUp.y, skyZ = gridUp.z,
                thickest = Thickest, thickestFlame = ThickestFlame, something = Something, restFar = RestFar, mostBefore = MostBefore, mostAbove = MostAbove,
                shadeSun = shadeFar, shadeSky = shadeFar,
                sunThrough = heldAt[sunNext], skyThrough = heldAt[skyNext], carry = heldAt[carryAt],
                cellsA = heldAt[cellsA], cellsB = heldAt[cellsB], cellsC = heldAt[cellsC], cellsD = heldAt[cellsD], cellsRest = heldAt[restAt], cellsClear = heldAt[cellsClear], cellsE = heldAt[cellsE], strain = heldAt[strainNext], bells = heldAt[BellList],
            };
            for (int c = 0; c < Carried; c++) carryAt[c] = heldAt[carryNext[c]];
            int refused;
            GCHandle particles = GCHandle.Alloc(seen, GCHandleType.Pinned);
            try
            {
                g.particles = particles.AddrOfPinnedObject();
                if (Settings.TestGridThreads != threadsSet) Native.Threads((int)(threadsSet = Settings.TestGridThreads));
                refused = Native.Make(nativeWork, ref g);
            }
            finally { particles.Free(); }
            if (refused != 0)
            {
                if (!nativeComplained) Addon.Log("the library would not make a grid (" + refused + "); grids are made by the mod's own code from here on");
                nativeComplained = true;
                Settings.Native = false;
                return false;
            }
            nextFastest = g.fastest;
            nextReady = true;
            lightTook = System.Diagnostics.Stopwatch.GetTimestamp() - began;
            // (for the development build: what each part of that took)
            double ticks = System.Diagnostics.Stopwatch.Frequency * 1e-9;
            long together = g.ns2 + g.ns3 + g.ns4 + g.ns5, rest = (long)((g.ns1 + together + g.ns7 - g.ns6) * ticks);
            Air.Stage[0] = lightTook - rest; Air.Stage[1] = (long)(g.ns1 * ticks); Air.Stage[2] = (long)(g.ns2 * ticks); Air.Stage[3] = (long)(g.ns3 * ticks); Air.Stage[4] = (long)(g.ns4 * ticks);
            Air.Stage[5] = (long)(g.ns5 * ticks); Air.Stage[6] = (long)(together * ticks); Air.Stage[7] = (long)(g.ns7 * ticks);
            return true;
        }

        float heldX, heldY, heldZ;                                // the cell sizes in use
        float fineX, fineY, fineZ;                                // (for Settings.TestFloors: the cells as the cloud would have them, growing smoothly, never less than a step under those in use; see Deposit)
        float detailRepeat = 9f, fullLength = 1.5f;               // metres before the detail repeats, and of the thickest smoke that count as "full": set by the first blast
        bool seaBorn;                                             // whether that blast was at the sea's surface, throwing up water: a splash, not smoke (see TuneVolume)

        /// <summary>Whether a cell's size has gone to another of the set sizes (see Rung), either way.</summary>
        static bool Stepped(float now, float was) => now > was * 1.1f || was > now * 1.1f;

        /// <summary>The smallest of the set sizes that is big enough; the size already in use is kept unless too small or much too big.</summary>
        static float Rung(float wanted, ref float held)
        {
            if (held <= 0f || wanted > held || wanted < held * 0.55f)
                held = (float)Math.Pow(1.26, Math.Ceiling(Math.Log(wanted) / Math.Log(1.26)));
            return held;
        }

        float keepX0, keepX1, keepY0, keepY1, keepZ0, keepZ1, fadeX, fadeY, fadeZ;      // the stretch the grid covers each way, and one over the width of the band at its ends

        /// <summary>
        /// The stretch of one direction the grid is to cover: all of the cloud, unless a few particles have
        /// strayed far from the rest of it (more than three and a bit times the cloud's own spread), which
        /// would stretch the grid until its cells were too coarse for the cloud itself. The mean and the
        /// spread change smoothly as particles move, so the stretch does too.
        ///
        /// In the first moments of a blast nothing has strayed: everything is flying outward together, and
        /// most of it low along the ground, so that what goes highest is far further from the middle than the
        /// spread would suggest. Held to three times the spread, the top of the dome of a hard crash was cut
        /// off flat for a few frames. So for the first half second and a bit the stretch is twice as generous
        /// (far), and it is back to the usual by a second and a bit: while everything is still changing too
        /// fast for the change of grid that brings to be noticed.
        /// </summary>
        static void Keep(double sum, double squares, int count, float typical, float far, ref float low, ref float high)
        {
            double mean = sum / count, spread = Math.Sqrt(Math.Max(0.0, squares / count - mean * mean));
            float reach = (float)(far * spread) + 1.5f * typical;
            low = Math.Max(low, (float)mean - reach);
            high = Math.Min(high, (float)mean + reach);
        }

        // Reading the grid back between its cells blurs what was put on it a little, by an amount that goes with
        // the size of the cells; so does bringing a coarser grid down to a finer one. Each ball is made that much
        // narrower beforehand (these are the amounts, in cells squared, for a ball put on the grid itself and on
        // each of the coarser ones), so that what comes out is as wide as the particle and no wider, whatever the cells.
        static readonly float[] Narrowing = { 1.5f, 1.5f * 5f, 1.5f * 21f, 1.5f * 85f };

        // How the grid in hand meets the ground, as one number, which is how the library is told it (Native.Grid.floored: a
        // library from before 2026-11-04 takes anything but nought as "there is ground", and does as it always did). The
        // lowest two bits are how a puff lying on the ground is laid on it (see Deposit): 1 as until 2026-11-04, a dome
        // touching the ground at a point; 2 half sunk into it; 3 flat-bottomed. Then 4: the ground is not counted as an edge
        // of the smoke round about (see AroundLayer); 8: the shader does not carry the foot of the smoke up off the ground
        // between one grid and the next (see Carry, nought: no ground at all).
        const int ContactWay = 3, ContactAsBefore = 1, ContactSunk = 2, ContactFlat = 3, BaseBillows = 4, FootCarry = 8;
        // A puff laid half sunk stands with its middle this far up, as a share of its height (at 0.45, the smoke at the ground
        // is 0.64 of what it is at the puff's middle). One laid flat-bottomed has its lower half drawn out so many times over
        // (0.25: four times as far down, into the ground, which leaves 0.88 of the middle's smoke at the ground). Both only once it
        // lies half sunk or lower: one that only just touches the ground is laid as it was, and goes over to them the lower it
        // lies, as it goes over to following the shape of the ground under it (see follows, in Deposit), so that a puff rising
        // off the ground or coming down onto it does not jump.
        const float Sunk = 0.45f, Squash = 0.25f;

        /// <summary>How the grid about to be made meets the ground, by the settings (on the game's thread, so that the grid is made one way throughout, both here and by the library).</summary>
        static int GroundWays()
        {
            int ways = Settings.TestContact == 1f ? ContactAsBefore : Settings.TestContact == 2f ? ContactFlat : ContactSunk;
            if (Settings.TestBaseBillows != 1f) ways |= BaseBillows;
            if (Settings.TestFootCarry != 1f) ways |= FootCarry;
            return ways;
        }

        /// <summary>
        /// Put a share of the particles into the grid, each spread over a ball of its own size. A ball many
        /// cells wide is put on a coarser grid instead, where it is only a few cells wide: far less work, and
        /// something that smooth loses nothing by it. Several threads do this at once without taking turns;
        /// on the grid itself, now and then two add to the same cell in the same instant and one addition is
        /// lost, which is far too little to see; on the small coarse grids each thread keeps its own.
        /// </summary>
        void Deposit(int part)
        {
            P[] a = seen;
            int from = (int)((long)lightCount * part / lightParts), to = (int)((long)lightCount * (part + 1) / lightParts);
            float x0 = nx0, y0 = ny0, z0 = nz0, hx = dX, hy = dY, hz = dZ, least = leastReach;
            float widest = Math.Max(hx, Math.Max(hy, hz)), ihx = 1f / hx, ihz = 1f / hz;
            bool drawn = box != null, floored = lightFloored, floorsSmooth = Settings.TestFloors >= 1f, allSmooth = Settings.TestFloors == 2f;
            int contactWay = lightWays & ContactWay;
            float[] lieOf = floors, stand = stands[part];
            int[] rowsOf = rows[part];
            float[][][] mine = apart[part];
            for (int i = from; i < to; i++)
            {
                float r = a[i].r, heat = a[i].heat, life = a[i].life, age = a[i].age;
                if (r <= 0.01f || life < 0f) continue;
                float fade = life - age < life * 0.22f ? (life - age) / (life * 0.22f) : 1f;
                if (a[i].fadeIn > 0f && age < a[i].fadeIn) fade *= age / a[i].fadeIn;
                float soot = heat > 0.5f ? 0f : heat < 0.12f ? 1f : (0.5f - heat) * 2.6316f;
                float tau = a[i].mass / (r * r);
                if (tau > 8f) tau = 8f;
                float smoke = tau / (2f * r) * soot * fade * Settings.Thick;     // per metre, inside the particle
                float spread = a[i].born * 1.6f / r;                                 // flame that has spread out is thinner
                float flame = a[i].flame * (heat < 0.02f ? 0f : heat > 0.3f ? 1f : (heat - 0.02f) * 3.5714f) * (a[i].mass > 0f ? 1f : fade) * 0.3f / r * (spread < 1f ? spread * spread : 1f);
                if (!drawn) flame = 0f;
                if (smoke < 1e-4f && flame < 1e-4f) continue;
                float px = a[i].x, py = a[i].y, pz = a[i].z;
                if (drawn)
                {
                    // What has strayed beyond the stretch the grid covers is faded away over the band at its ends (see Lighting).
                    float u = (px - keepX0 < keepX1 - px ? px - keepX0 : keepX1 - px) * fadeX, v = (py - keepY0 < keepY1 - py ? py - keepY0 : keepY1 - py) * fadeY, w3 = (pz - keepZ0 < keepZ1 - pz ? pz - keepZ0 : keepZ1 - pz) * fadeZ;
                    float share = u < v ? (u < w3 ? u : w3) : (v < w3 ? v : w3);
                    if (share <= 0f) continue;
                    if (share < 1f) { smoke *= share; flame *= share; }
                }
                // The ball is densest in the middle and fades to nothing at its rim without an edge (an edge would show
                // differently according to where it fell among the cells).
                float reach = 1.474f * r;
                if (reach < least) reach = least;
                // Smoke rests on the ground; none of it is under it. A ball that would reach below the ground is stood
                // on it instead: its top stays where it was, its foot comes up to the ground, and it is as much wider
                // as keeps all of it there, the way a puff of smoke flattens and spreads where it meets the ground.
                // (It used to be put on the grid whole, and the part under the ground, which for smoke lying on it is
                // nearly half, was simply never seen: smoke looked as though it sank in.)
                float wide = reach, tall = reach, ground = 0f, follows = 0f;
                bool resting = false;
                if (floored)
                {
                    // (the ground under its middle: between the four columns of the grid round it, whose heights are for their own middles)
                    float gu = (px - x0) * ihx - 0.5f, gv = (pz - z0) * ihz - 0.5f;
                    if (!(gu > 0f)) gu = 0f; else if (gu > G - 1.001f) gu = G - 1.001f;
                    if (!(gv > 0f)) gv = 0f; else if (gv > G - 1.001f) gv = G - 1.001f;
                    int gi = (int)gu, gk = (int)gv, gAt = gi + gk * G;
                    float fu = gu - gi, fv = gv - gk;
                    float lower = lieOf[gAt] + (lieOf[gAt + 1] - lieOf[gAt]) * fu, upper = lieOf[gAt + G] + (lieOf[gAt + G + 1] - lieOf[gAt + G]) * fu;
                    ground = lower + (upper - lower) * fv;
                    float height = py - ground;
                    if (height < reach)
                    {
                        if (height < 0f) height = 0f;
                        tall = 0.5f * (height + reach);
                        wide = reach * Root(reach / tall);
                        py = ground + tall;
                        // (how far it takes the shape of the ground under it: not at all where it only just touches, wholly once it is half sunk)
                        follows = 2f * (reach - height) / reach;
                        if (follows > 1f) follows = 1f;
                        resting = true;
                    }
                }
                // (Settings.TestFloors 2: all that goes by the cells' size in laying a puff taken from the cells as the cloud would have
                // them, which grow smoothly: the level it is laid at, how much narrower it is laid for the grid's own blurring, the least
                // size each way (below) and how far under the ground smoke lying on it goes. Only the cells' places stay the grid's.)
                float sx = allSmooth ? fineX : hx, sy = allSmooth ? fineY : hy, sz = allSmooth ? fineZ : hz;
                int level = 0;
                float span = 4.5f * (allSmooth ? Math.Max(sx, Math.Max(sy, sz)) : widest);
                while (level < Levels - 1 && wide > span) { level++; span *= 2f; }
                float times = 1 << level, narrow = Narrowing[level];
                float lx = hx * times, ly = hy * times, lz = hz * times;
                float rx = wide * wide - narrow * sx * sx, ry = tall * tall - narrow * sy * sy, rz = wide * wide - narrow * sz * sz;
                float fx = 1.05f * lx, fy = 1.05f * ly, fz = 1.05f * lz;
                // (Settings.TestFloors 1, for finding out what the cells' stepping does to the smoke where they are as big as its puffs, as
                // along a trail: the least each way taken from the cells as the cloud would have them, which grow smoothly, not from those
                // in use, which step. Here only, where the grid is made in the game's own runtime: a film of it wants Settings.Native off.)
                if (floorsSmooth) { fx = 1.05f * fineX * times; fy = 1.05f * fineY * times; fz = 1.05f * fineZ * times; }
                rx = rx > fx * fx ? Root(rx) : fx;
                ry = ry > fy * fy ? Root(ry) : fy;
                rz = rz > fz * fz ? Root(rz) : fz;
                // (The grid may not be able to make it as flat as it should be. Its foot stays on the ground all the same, and what
                // the grid makes of it below the ground goes unseen, so long as no more than half of it does. And a flame stands on
                // what burns, its densest part at the ground. Lifted clear instead, as until 2026-10-10, a puff stood at least a cell
                // of the grid off the ground: in a grid made for a tall column of smoke, whose cells are a metre or two high, the
                // fire on the ground and the smoke and dust coming off it floated above it. TestFoot 1, with the library off: so.)
                //
                // But so laid, smoke lying on the ground was a dome that touched it at a point, its smoke thinning to nothing at the
                // ground: from a little way off the foot of a cloud seemed to hover a tenth to a third of a puff's height over the
                // ground, with a soft ramp under it (TestContact 1: so). Since 2026-11-04 a puff lying on the ground is laid with
                // smoke at the ground itself. Half sunk into it, as a rule: its middle a little under halfway up its height, and
                // what would be under the ground left out and counted back into the rest, so that none of its smoke is lost (the
                // part under the ground used to be simply lost, nearly half of it, which is what made smoke look sunk in then).
                // Or (TestContact 2) flat-bottomed: standing where it stood, but its lower half drawn out into the ground, which
                // leaves it nearly as thick at the ground as in its middle. Either way the cells the shader reads between at the
                // ground are filled, one cell under it as well as over it: left empty, the reading between cells faded the last
                // half cell above the ground. A flame keeps its own foot as it was.
                bool contact = false;
                if (resting && Settings.TestFoot >= 1f) { if (py - ry < ground) py = ground + ry; }
                else if (resting && flame > 1e-4f) py = ground + 0.35f * ry;
                else if (resting && contactWay >= ContactSunk)
                {
                    contact = true;
                    if (contactWay == ContactSunk) py = ground + tall * (1f - follows * (1f - Sunk));
                    else if (py - ry < ground) py = ground + (tall > 0.5f * ry ? tall : 0.5f * ry);
                }
                else if (resting && py - ry < ground) py = ground + (tall > 0.5f * ry ? tall : 0.5f * ry);
                // (how much its lower half is drawn out, so how far down it reaches; and how far under the ground of each column
                // the lowest cell it is put in may be: as good as without end, where nothing is left out)
                float squash = contact && contactWay == ContactFlat ? 1f - follows * (1f - Squash) : 1f, down = ry / squash, cut = contact ? (allSmooth ? sy * times : ly) : 1e30f;
                int side = G >> level;
                float ix = 1f / lx, iy = 1f / ly, iz = 1f / lz;
                int i0 = (int)((px - rx - x0) * ix), i1 = (int)((px + rx - x0) * ix), j0 = (int)((py - ry - y0) * iy), j1 = (int)((py + ry - y0) * iy), k0 = (int)((pz - rz - z0) * iz), k1 = (int)((pz + rz - z0) * iz);
                if (i0 < 0) i0 = 0; if (j0 < 0) j0 = 0; if (k0 < 0) k0 = 0;
                if (i1 > side - 1) i1 = side - 1; if (j1 > side - 1) j1 = side - 1; if (k1 > side - 1) k1 = side - 1;
                if (resting)
                {
                    // The ground under it is not flat, nor the same height all the way across it: each column of it stands
                    // on the ground under that column, so that its foot lies along the ground like a blanket, down a
                    // slope and over an edge. (By no more than its own width, up or down: at the top of a cliff it hangs
                    // over, it does not pour to the bottom.) Worked out here once for every column it reaches: where the
                    // middle of the ball is in that column, and which cells of the column it can reach.
                    int lieAt = FloorsAt[level];
                    for (int k = k0; k <= k1; k++)
                    {
                        int lieRow = lieAt + k * side, standRow = k * side;
                        float lowest = 0f, highest = 0f, lowFloor = float.MaxValue;
                        for (int c = i0; c <= i1; c++)
                        {
                            float lie = lieOf[lieRow + c], shift = lie - ground;
                            if (lie < lowFloor) lowFloor = lie;
                            if (shift > wide) shift = wide; else if (shift < -wide) shift = -wide;
                            shift *= follows;
                            if (shift < lowest) lowest = shift; else if (shift > highest) highest = shift;
                            stand[standRow + c] = py + shift;
                        }
                        // (and none of it more than a cell under the ground of the lowest of these columns)
                        float reachTo = py + lowest - down, cutAt = lowFloor - cut;
                        if (reachTo < cutAt) reachTo = cutAt;
                        int ja = (int)((reachTo - y0) * iy), jb = (int)((py + highest + ry - y0) * iy);
                        if (ja < 0) ja = 0; if (jb > side - 1) jb = side - 1;
                        rowsOf[2 * k] = ja; rowsOf[2 * k + 1] = jb;
                    }
                }
                float qx = 1f / (rx * rx), qy = 1f / (ry * ry), qz = 1f / (rz * rz), total;
                if (rx >= 3.2f * lx && ry >= 3.2f * ly && rz >= 3.2f * lz)
                {
                    // Over this many cells the weights add up to what the smooth shape holds: no need to count them.
                    if (!contact) total = 0.95744f * rx * ry * rz * ix * iy * iz;
                    else
                    {
                        // Laid with smoke at the ground, what it holds above the lowest of the cells it is put in: its upper half
                        // whole, and its lower half (drawn out to reach 'down') as far down as those cells go, which is on the whole
                        // a cell under the ground (the lowest cell's middle is anywhere from nought to a cell under it, its foot
                        // half a cell lower). Its weights over a slice across it at a height t of its reach come to pi/3 (1 - t^2)^3
                        // of its width across: over its upper half 0.47872 (half of 0.95744), over its lower half down to 'low'
                        // under its middle pi/3 (low - low^3/down^2 + 0.6 low^5/down^4 - low^7/(7 down^6)). Set against the weights
                        // counted cell by cell, either way of laying it, it is within a hundredth on the whole (a cell less, taking
                        // the lowest cell's middle for its foot, it was 2 to 6 hundredths too little).
                        float low = py - ground + (allSmooth ? sy * times : ly);
                        if (low > down) low = down;
                        float u2 = low * low / (down * down);
                        total = rx * rz * ix * iy * iz * (0.47872f * ry + 1.0471976f * low * (1f - u2 * (1f - u2 * (0.6f - u2 * 0.14285714f))));
                    }
                }
                else if (!resting)
                {
                    total = 0f;
                    for (int k = k0; k <= k1; k++)
                    {
                        float dz = z0 + (k + 0.5f) * lz - pz, wz = 1f - dz * dz * qz;
                        if (wz <= 0f) continue;
                        for (int j = j0; j <= j1; j++)
                        {
                            float dy = y0 + (j + 0.5f) * ly - py, wy = wz - dy * dy * qy;
                            if (wy <= 0f) continue;
                            for (int c = i0; c <= i1; c++)
                            {
                                float dx = x0 + (c + 0.5f) * lx - px, w = wy - dx * dx * qx;
                                if (w > 0f) total += w * w;
                            }
                        }
                    }
                    if (total <= 0f) continue;
                }
                else
                {
                    total = 0f;
                    for (int k = k0; k <= k1; k++)
                    {
                        float dz = z0 + (k + 0.5f) * lz - pz, wz = 1f - dz * dz * qz;
                        if (wz <= 0f) continue;
                        int standRow = k * side, lieRow = FloorsAt[level] + k * side, jb = rowsOf[2 * k + 1];
                        for (int j = rowsOf[2 * k]; j <= jb; j++)
                        {
                            float y = y0 + (j + 0.5f) * ly;
                            for (int c = i0; c <= i1; c++)
                            {
                                if (y < lieOf[lieRow + c] - cut) continue;
                                float dy = y - stand[standRow + c];
                                if (dy < 0f) dy *= squash;
                                float dx = x0 + (c + 0.5f) * lx - px, w = wz - dy * dy * qy - dx * dx * qx;
                                if (w > 0f) total += w * w;
                            }
                        }
                    }
                    if (total <= 0f) continue;
                }
                // What the whole particle blocks, shared out so that the cells together hold exactly that.
                float worth = 4.19f * r * r * r * ix * iy * iz / total;
                float s = smoke * worth, f = flame * worth;
                float light = (a[i].ar + a[i].ag + a[i].ab) * 0.3333f;
                float warm = a[i].ar > 1e-3f ? (a[i].ar - a[i].ab) / a[i].ar * 2.5f : 0f;        // dust is brown or red; soot and steam are grey
                float sl = s * light, sd = s * (warm < 0f ? 0f : warm > 1f ? 1f : warm), fh = f * (heat > 1.2f ? 1.2f : heat);
                float[][] into = level == 0 ? field : mine[level];
                float[] smokeIn = into[0], paleIn = into[1], dustIn = into[2], flameIn = into[3], hotIn = into[4];
                if (level > 0) wideUsed[level] = true;
                if (!resting)
                {
                    for (int k = k0; k <= k1; k++)
                    {
                        float dz = z0 + (k + 0.5f) * lz - pz, wz = 1f - dz * dz * qz;
                        if (wz <= 0f) continue;
                        for (int j = j0; j <= j1; j++)
                        {
                            float dy = y0 + (j + 0.5f) * ly - py, wy = wz - dy * dy * qy;
                            if (wy <= 0f) continue;
                            int row = (j + k * side) * side;
                            for (int c = i0; c <= i1; c++)
                            {
                                float dx = x0 + (c + 0.5f) * lx - px, w = wy - dx * dx * qx;
                                if (w <= 0f) continue;
                                w *= w;
                                int cellAt = row + c;
                                if (s > 0f) { smokeIn[cellAt] += s * w; paleIn[cellAt] += sl * w; dustIn[cellAt] += sd * w; }
                                if (f > 0f) { flameIn[cellAt] += f * w; hotIn[cellAt] += fh * w; }
                            }
                        }
                    }
                    continue;
                }
                for (int k = k0; k <= k1; k++)
                {
                    float dz = z0 + (k + 0.5f) * lz - pz, wz = 1f - dz * dz * qz;
                    if (wz <= 0f) continue;
                    int standRow = k * side, lieRow = FloorsAt[level] + k * side, jb = rowsOf[2 * k + 1];
                    for (int j = rowsOf[2 * k]; j <= jb; j++)
                    {
                        float y = y0 + (j + 0.5f) * ly;
                        int row = (j + k * side) * side;
                        for (int c = i0; c <= i1; c++)
                        {
                            if (y < lieOf[lieRow + c] - cut) continue;
                            float dy = y - stand[standRow + c];
                            if (dy < 0f) dy *= squash;
                            float dx = x0 + (c + 0.5f) * lx - px, w = wz - dy * dy * qy - dx * dx * qx;
                            if (w <= 0f) continue;
                            w *= w;
                            int cellAt = row + c;
                            if (s > 0f) { smokeIn[cellAt] += s * w; paleIn[cellAt] += sl * w; dustIn[cellAt] += sd * w; }
                            if (f > 0f) { flameIn[cellAt] += f * w; hotIn[cellAt] += fh * w; }
                        }
                    }
                }
            }
        }

        /// <summary>Add what was put on the coarser grids to one of the fields, bringing it down a grid at a time.</summary>
        void Gather(int which)
        {
            float[] carried = null;
            for (int level = Levels - 1; level >= 1; level--)
            {
                if (!wideUsed[level] && carried == null) continue;
                int side = G >> level;
                float[] here = wide[level][which];
                Array.Clear(here, 0, here.Length);
                if (wideUsed[level])
                    for (int part = 0; part < lightParts; part++)
                    {
                        float[] one = apart[part][level][which];
                        for (int c = 0; c < here.Length; c++) here[c] += one[c];
                    }
                if (carried != null) Widen(carried, side / 2, here, spare[which][0], spare[which][1]);
                carried = here;
            }
            if (carried != null) Widen(carried, G / 2, field[which], spare[which][0], spare[which][1]);
        }

        /// <summary>Add a grid of 'side' cells each way to one of twice as many, each fine cell taking from the coarse ones round it by how near they are.</summary>
        static void Widen(float[] from, int side, float[] into, float[] first, float[] second)
        {
            int twice = side * 2;
            // along the first direction: side x side x side cells become twice x side x side
            for (int k = 0; k < side; k++)
                for (int j = 0; j < side; j++)
                {
                    int src = (j + k * side) * side, dst = (j + k * side) * twice;
                    for (int i = 0; i < side; i++)
                    {
                        float c = from[src + i], below = i > 0 ? from[src + i - 1] : c, above = i < side - 1 ? from[src + i + 1] : c;
                        first[dst + 2 * i] = 0.75f * c + 0.25f * below;
                        first[dst + 2 * i + 1] = 0.75f * c + 0.25f * above;
                    }
                }
            // along the second: twice x twice x side
            for (int k = 0; k < side; k++)
                for (int j = 0; j < side; j++)
                {
                    int src = (j + k * side) * twice, below = (j > 0 ? src - twice : src), above = (j < side - 1 ? src + twice : src), dst = (2 * j + k * twice) * twice;
                    for (int i = 0; i < twice; i++)
                    {
                        float c = first[src + i];
                        second[dst + i] = 0.75f * c + 0.25f * first[below + i];
                        second[dst + twice + i] = 0.75f * c + 0.25f * first[above + i];
                    }
                }
            // along the third, added to what is there
            int layer = twice * twice;
            for (int k = 0; k < side; k++)
            {
                int src = k * layer, below = k > 0 ? src - layer : src, above = k < side - 1 ? src + layer : src, dst = 2 * k * layer;
                for (int i = 0; i < layer; i++)
                {
                    float c = second[src + i];
                    into[dst + i] += 0.75f * c + 0.25f * second[below + i];
                    into[dst + layer + i] += 0.75f * c + 0.25f * second[above + i];
                }
            }
        }

        /// <summary>
        /// What the shader wants to know about the neighbourhood of each place, on a coarser grid: how much
        /// smoke there is round about, over a couple of metres (the billows are cut into the edge of the smoke
        /// by comparing what is at a place with that, so the body of it stays whole); what colour that smoke
        /// is; and whether there is anything near at all, so that empty air can be passed over in long strides.
        /// </summary>
        void Around()
        {
            Parallel.For(0, A, Air.Few, aroundLayer);
            Parallel.For(0, 3, Air.Few, aroundSmooth);
            float[] most = anything, smokes = roundSmoke, pales = roundPale, dusts = roundDust;
            for (int c = 0; c < A3; c++)
            {
                float smoke = smokes[c], about = smoke * (0.125f / Thickest);
                float own = smoke > 1e-7f ? pales[c] / smoke : 0f, dust = smoke > 1e-7f ? dusts[c] / smoke : 0f;
                cellsC[c] = new Color32(RootByte[about >= 1f ? 65535 : about <= 0f ? 0 : (int)(about * 65535f)], (byte)(most[c] > Something ? 255 : 0), RootByte[own >= 1f ? 65535 : own <= 0f ? 0 : (int)(own * 65535f)], (byte)((dust > 1f ? 1f : dust < 0f ? 0f : dust) * 255f));
            }
        }

        /// <summary>
        /// Two more things about the smoke at each place, on the coarser grid, both taken from the particles
        /// that make it up (each counting for as much as it shows there).
        ///
        /// Which way it is going, and how fast. A grid takes a few frames to make and is then in use for a
        /// few more; drawn as it stands, the smoke would hold still for those frames and then jump. So the
        /// shader moves it on meanwhile, each part of it at its own speed.
        ///
        /// And how far it is from where it "was", by each of the six reckonings (see Afresh): the shader reads
        /// the pattern of billows at that place and not at the smoke's own, which is what makes a billow
        /// travel with the smoke it is made of.
        ///
        /// Both are then smoothed a little, and carried out a few cells past the smoke itself, where the
        /// shader may still ask for them. (Only that far, and only from the nearest smoke: smoothed without
        /// limit, a thick cloud's figures swamped those of a thin puff that had strayed metres from it, and
        /// the puff was drawn with the cloud's billows smeared across it.)
        /// </summary>
        void Carry()
        {
            float[][] c = carryNext;
            for (int k = 0; k < Carried; k++) Array.Clear(c[k], 0, A3);
            float[] much = c[0], vx = c[1], vy = c[2], vz = c[3];
            // (the reckonings in order: the big billows' three, then the small ones' three)
            float[] r0x = c[4], r0y = c[5], r0z = c[6], r1x = c[7], r1y = c[8], r1z = c[9], r2x = c[10], r2y = c[11], r2z = c[12];
            float[] r3x = c[13], r3y = c[14], r3z = c[15], r4x = c[16], r4y = c[17], r4z = c[18], r5x = c[19], r5y = c[20], r5z = c[21];
            float[] n0 = c[Counts], n1 = c[Counts + 1], n2 = c[Counts + 2], n3 = c[Counts + 3], n4 = c[Counts + 4], n5 = c[Counts + 5], rates = c[Rate];
            P[] a = seen;
            int n = Math.Min(lightCount, a.Length);
            float x0 = nx0, y0 = ny0, z0 = nz0, hx = 2f * dX, hy = 2f * dY, hz = 2f * dZ, least = leastReach, hold = grip < 0.55f ? 0.55f : grip;
            float ix = 1f / hx, iy = 1f / hy, iz = 1f / hz;
            float goesX = nextDrift.x, goesY = nextDrift.y, goesZ = nextDrift.z;             // (the box goes along with this much of it: see nextDrift)
            for (int i = 0; i < n; i++)
            {
                float r = a[i].r, life = a[i].life, age = a[i].age;
                if (r <= 0.01f || life < 0f) continue;
                float fade = life - age < life * 0.22f ? (life - age) / (life * 0.22f) : 1f;
                if (a[i].fadeIn > 0f && age < a[i].fadeIn) fade *= age / a[i].fadeIn;
                // (roughly how much of it there is to see at a place inside it, smoke or flame)
                float shows = (a[i].mass / (r * r * r) + a[i].flame * a[i].heat / r) * fade;
                if (shows < 1e-6f) continue;
                float px = a[i].x, py = a[i].y, pz = a[i].z;
                // A blast's push is dying away all the while: what counts is what is left of it on the whole while this grid is in use.
                float dies = a[i].kloss * hold * 0.4f * Ahead;
                if (a[i].kind == Sheet) dies *= a[i].kx * a[i].kx + a[i].ky * a[i].ky + a[i].kz * a[i].kz;      // (slowed as a jet along a wall, see the mover)
                float left = 1f / (1f + dies);
                float ux = a[i].vx + a[i].kx * left - goesX, uy = a[i].vy + a[i].ky * left - goesY, uz = a[i].vz + a[i].kz * left - goesZ;
                // How much each of its six reckonings counts for just now, by where it is in its round (see Afresh). Where it
                // "was" by a reckoning goes into the sums for as much as that reckoning counts with it: so what a cell ends
                // up with, for each reckoning, is where the smoke that the reckoning matters to "was" by it.
                float round = a[i].turn, rate = a[i].rate;
                if (!(round >= 0f && round < 1f)) round = 0f;
                if (!(rate >= 0f && rate < 8f)) rate = 0f;
                float b0 = BellAt(round), b1 = BellAt(round + Third), b2 = BellAt(round + 2f * Third), b3 = BellAt(2f * round), b4 = BellAt(2f * round + Third), b5 = BellAt(2f * round + 2f * Third);
                float f0x = (a[i].ax - px) * b0, f0y = (a[i].ay - py) * b0, f0z = (a[i].az - pz) * b0, f1x = (a[i].bx - px) * b1, f1y = (a[i].by - py) * b1, f1z = (a[i].bz - pz) * b1, f2x = (a[i].ex - px) * b2, f2y = (a[i].ey - py) * b2, f2z = (a[i].ez - pz) * b2;
                float f3x = (a[i].cx - px) * b3, f3y = (a[i].cy - py) * b3, f3z = (a[i].cz - pz) * b3, f4x = (a[i].dx - px) * b4, f4y = (a[i].dy - py) * b4, f4z = (a[i].dz - pz) * b4, f5x = (a[i].fx - px) * b5, f5y = (a[i].fy - py) * b5, f5z = (a[i].fz - pz) * b5;
                float reach = 1.474f * r;
                if (reach < least) reach = least;
                // It counts for as much as the ball it fills holds (a ball of at least a cell or so across and at most a few)...
                float rx = reach < 1.2f * hx ? 1.2f * hx : reach > 2.5f * hx ? 2.5f * hx : reach, ry = reach < 1.2f * hy ? 1.2f * hy : reach > 2.5f * hy ? 2.5f * hy : reach, rz = reach < 1.2f * hz ? 1.2f * hz : reach > 2.5f * hz ? 2.5f * hz : reach;
                shows *= 0.95744f * rx * ry * rz * ix * iy * iz;
                // ...but goes into the eight cells round it only, by nearness: the smoothing that follows spreads everything a
                // cell or so further anyway, these being smooth things, and spreading each particle over a ball of cells
                // first was a third of all the work of making a grid.
                float u = (px - x0) * ix - 0.5f, v = (py - y0) * iy - 0.5f, w3 = (pz - z0) * iz - 0.5f;
                if (u <= -1f || v <= -1f || w3 <= -1f || u >= A || v >= A || w3 >= A) continue;
                int ci = (int)u, cj = (int)v, ck = (int)w3;
                if (u < ci) ci--; if (v < cj) cj--; if (w3 < ck) ck--;                 // (rounded down, below nothing too)
                float fu = u - ci, fv = v - cj, fw = w3 - ck;
                for (int corner = 0; corner < 8; corner++)
                {
                    int di = corner & 1, dj = (corner >> 1) & 1, dk = corner >> 2, ii = ci + di, jj = cj + dj, kk = ck + dk;
                    if (ii < 0 || jj < 0 || kk < 0 || ii >= A || jj >= A || kk >= A) continue;
                    float w = (di == 0 ? 1f - fu : fu) * (dj == 0 ? 1f - fv : fv) * (dk == 0 ? 1f - fw : fw) * shows;
                    if (w <= 0f) continue;
                    int cell = ii + (jj + kk * A) * A;
                    much[cell] += w;
                    vx[cell] += w * ux; vy[cell] += w * uy; vz[cell] += w * uz;
                    r0x[cell] += w * f0x; r0y[cell] += w * f0y; r0z[cell] += w * f0z;
                    r1x[cell] += w * f1x; r1y[cell] += w * f1y; r1z[cell] += w * f1z;
                    r2x[cell] += w * f2x; r2y[cell] += w * f2y; r2z[cell] += w * f2z;
                    r3x[cell] += w * f3x; r3y[cell] += w * f3y; r3z[cell] += w * f3z;
                    r4x[cell] += w * f4x; r4y[cell] += w * f4y; r4z[cell] += w * f4z;
                    r5x[cell] += w * f5x; r5y[cell] += w * f5y; r5z[cell] += w * f5z;
                    n0[cell] += w * b0; n1[cell] += w * b1; n2[cell] += w * b2; n3[cell] += w * b3; n4[cell] += w * b4; n5[cell] += w * b5;
                    rates[cell] += w * rate;
                }
            }
            Parallel.For(0, Carried, Air.Few, carrySmooth);
            // What is left is sums; each cell's share of them is the smoke's own figure there.
            byte[] known = carryKnown;
            for (int cell = 0; cell < A3; cell++)
            {
                if (much[cell] > 1e-30f)
                {
                    float per = 1f / much[cell];
                    for (int k = 1; k < 4; k++) c[k][cell] *= per;
                    // (where it "was" by each reckoning: the share of the smoke that reckoning counts with; none to speak of, nothing)
                    for (int which = 0; which < Reckonings; which++)
                    {
                        float counts = c[Counts + which][cell], each = counts > 1e-6f * much[cell] ? 1f / counts : 0f;
                        c[4 + 3 * which][cell] *= each; c[5 + 3 * which][cell] *= each; c[6 + 3 * which][cell] *= each;
                        c[Counts + which][cell] = counts * per;
                    }
                    rates[cell] *= per;
                    known[cell] = 1;
                }
                else
                {
                    for (int k = 1; k < Carried; k++) c[k][cell] = 0f;
                    known[cell] = 0;
                }
            }
            // Outward from there, a cell at a time: each empty cell takes the mean of its neighbours that have something.
            float[] sums = carrySums;
            for (int round = 0; round < 5; round++)
            {
                byte mark = (byte)(round + 2);                  // (what is filled in this round only counts from the next)
                for (int k = 0; k < A; k++)
                    for (int j = 0; j < A; j++)
                        for (int i = 0; i < A; i++)
                        {
                            int cell = i + (j + k * A) * A;
                            if (known[cell] != 0) continue;
                            int near = 0;
                            for (int side = 0; side < 6; side++)
                            {
                                int other;
                                if (side == 0) { if (i == 0) continue; other = cell - 1; }
                                else if (side == 1) { if (i == A - 1) continue; other = cell + 1; }
                                else if (side == 2) { if (j == 0) continue; other = cell - A; }
                                else if (side == 3) { if (j == A - 1) continue; other = cell + A; }
                                else if (side == 4) { if (k == 0) continue; other = cell - A * A; }
                                else { if (k == A - 1) continue; other = cell + A * A; }
                                if (known[other] == 0 || known[other] == mark) continue;
                                if (near++ == 0) for (int f = 1; f < Carried; f++) sums[f] = c[f][other];
                                else for (int f = 1; f < Carried; f++) sums[f] += c[f][other];
                            }
                            if (near == 0) continue;
                            float share = 1f / near;
                            for (int f = 1; f < Carried; f++) c[f][cell] = sums[f] * share;
                            known[cell] = mark;
                        }
            }
            // At the foot of the smoke, it is carried up no faster than leaves it on the ground (since 2026-11-04; TestFootCarry 1:
            // as until then). The shader carries the smoke on between one grid and the next by reading the grid as far back
            // along the way it is going as it has gone since: where it is rising, at its foot that is under the ground, where
            // there is nothing, so its foot was lifted off the ground a little more each frame and dropped back at each new grid.
            // Within a cell and a half of the ground the way up is taken off it in step with how near the ground it is. The way
            // up that counts is over the ground, not in the box: the speeds here are less what the box goes along with (goesY),
            // and the ground is still while the box goes, so it is the two together that are cut down, and then the box's own
            // taken off again (the same as before while the box stays put, as it does unless the cloud goes over 8 m/s). A cell
            // with no smoke near enough to fill it is left at nought, going with the box, as it always was.
            if ((lightWays & FootCarry) != 0)
            {
                float[] lieOf = floors;
                float band = 1.5f * hy, perBand = 1f / band;
                for (int k = 0; k < A; k++)
                    for (int i = 0; i < A; i++)
                    {
                        float floorY = lieOf[FloorsAt[1] + i + k * A];
                        for (int j = 0; j < A; j++)
                        {
                            float over = y0 + (j + 0.5f) * hy - floorY;
                            if (over >= band) break;
                            int cell = i + (j + k * A) * A;
                            float up = vy[cell] + goesY;
                            if (up > 0f && known[cell] != 0) vy[cell] = up * (over > 0f ? over * perBand : 0f) - goesY;
                        }
                    }
            }
            float fastest = 2f;
            for (int cell = 0; cell < A3; cell++)
            {
                float ux = vx[cell], uy = vy[cell], uz = vz[cell];
                if (ux < 0f) ux = -ux; if (uy < 0f) uy = -uy; if (uz < 0f) uz = -uz;
                if (ux > fastest) fastest = ux; if (uy > fastest) fastest = uy; if (uz > fastest) fastest = uz;
            }
            nextFastest = fastest;
            float scale = 127.5f / fastest;
            float[] pulled = strainNext;
            for (int k = 0; k < A; k++)
                for (int j = 0; j < A; j++)
                    for (int i = 0; i < A; i++)
                    {
                        int cell = i + (j + k * A) * A;
                        // Where two bodies of smoke from different places meet, "where it was" changes by many metres within a
                        // cell or two, and the pattern read there is squeezed to a fraction of its size: finer than can be drawn,
                        // it would show as speckle. How much it is squeezed goes to the shader, which reads it that much more coarsely.
                        if (known[cell] == 0) { cellsD[cell] = new Color32(127, 127, 127, 0); cellsE[cell] = new Color32(128, 128, 128, 128); pulled[cell] = 0f; continue; }      // (nothing here, nor anywhere near: all of it is nought)
                        int before = i > 0 ? cell - 1 : cell, after = i < A - 1 ? cell + 1 : cell, below = j > 0 ? cell - A : cell, above = j < A - 1 ? cell + A : cell, south = k > 0 ? cell - A * A : cell, north = k < A - 1 ? cell + A * A : cell;
                        float perX = 1f / ((after - before) * hx), perY = A / ((above - below) * hy), perZ = (float)(A * A) / ((north - south) * hz), most = 1f;
                        for (int f = 4; f < Counts; f += 3)
                        {
                            float[] east = c[f], up = c[f + 1], nor = c[f + 2];
                            if (after != before)
                            {
                                float gx = (east[after] - east[before]) * perX + 1f, gy = (up[after] - up[before]) * perX, gz = (nor[after] - nor[before]) * perX, g = gx * gx + gy * gy + gz * gz;
                                if (g > most) most = g;
                            }
                            if (above != below)
                            {
                                float gx = (east[above] - east[below]) * perY, gy = (up[above] - up[below]) * perY + 1f, gz = (nor[above] - nor[below]) * perY, g = gx * gx + gy * gy + gz * gz;
                                if (g > most) most = g;
                            }
                            if (north != south)
                            {
                                float gx = (east[north] - east[south]) * perZ, gy = (up[north] - up[south]) * perZ, gz = (nor[north] - nor[south]) * perZ + 1f, g = gx * gx + gy * gy + gz * gz;
                                if (g > most) most = g;
                            }
                        }
                        // How fast the air here is pulling the smoke out of shape: how differently the smoke of the cells to
                        // either side is moving, each way, with turning round as a whole left out (smoke that only turns
                        // keeps its shape). Per second: it is what sets the pace of the billows' turns here (see Afresh).
                        float xx = 0f, xy = 0f, xz = 0f, yx = 0f, yy = 0f, yz = 0f, zx = 0f, zy = 0f, zz = 0f;
                        if (after != before) { xx = (vx[after] - vx[before]) * perX; yx = (vy[after] - vy[before]) * perX; zx = (vz[after] - vz[before]) * perX; }
                        if (above != below) { xy = (vx[above] - vx[below]) * perY; yy = (vy[above] - vy[below]) * perY; zy = (vz[above] - vz[below]) * perY; }
                        if (north != south) { xz = (vx[north] - vx[south]) * perZ; yz = (vy[north] - vy[south]) * perZ; zz = (vz[north] - vz[south]) * perZ; }
                        float sxy = xy + yx, sxz = xz + zx, syz = yz + zy;
                        float pull = Root(xx * xx + yy * yy + zz * zz + 0.5f * (sxy * sxy + sxz * sxz + syz * syz));
                        pulled[cell] = pull < 1e6f ? pull : 0f;                       // (and nothing that is no number at all)
                        // And whose turn it is here, for the shader. How much the three reckonings of a set count are three points
                        // of one wave, a third of a round apart (see BellAt): so what the shader is given is the wave, as the point
                        // on a circle that those three are the heights of (at its rim where all the smoke here is at the same point
                        // of its round, nearer its middle the less it agrees). It can turn that on by as far as the smoke has gone
                        // round since the grid was made, and so have what each reckoning counts for at every frame, not only at
                        // every grid. (For the big billows' three, and for the small ones'.)
                        float s0 = c[Counts][cell], s1 = c[Counts + 1][cell], s2 = c[Counts + 2][cell], s3 = c[Counts + 3][cell], s4 = c[Counts + 4][cell], s5 = c[Counts + 5][cell];
                        float re = (0.5f * (s1 + s2) - s0) * 170f + 128f, im = (s1 - s2) * 147.224f + 128f, re2 = (0.5f * (s4 + s5) - s3) * 170f + 128f, im2 = (s4 - s5) * 147.224f + 128f;
                        cellsE[cell] = new Color32((byte)(re < 0f ? 0f : re > 255f ? 255f : re), (byte)(im < 0f ? 0f : im > 255f ? 255f : im), (byte)(re2 < 0f ? 0f : re2 > 255f ? 255f : re2), (byte)(im2 < 0f ? 0f : im2 > 255f ? 255f : im2));
                        float squeezed = most > 1.0001f ? 0.72135f * (float)Math.Log(most) * 63.75f : 0f;         // (half its logarithm to base two: four times over, or more, is 255)
                        cellsD[cell] = new Color32((byte)(127.5f + vx[cell] * scale + 0.5f), (byte)(127.5f + vy[cell] * scale + 0.5f), (byte)(127.5f + vz[cell] * scale + 0.5f), (byte)(squeezed > 255f ? 255f : squeezed));
                    }
            // Eighteen numbers a cell, sixteen bits each, four to a texture (the last holds two).
            bool halves = Assets.SixteenAsHalves;
            for (int which = 0; which < cellsRest.Length; which++)
            {
                ushort[] into = cellsRest[which];
                for (int channel = 0; channel < 4; channel++)
                {
                    int number = which * 4 + channel;
                    if (number > 3 * Reckonings) break;
                    float[] from = number < 3 * Reckonings ? c[4 + number] : c[Rate];        // (after the eighteen: how fast the smoke is going through its round)
                    if (halves) for (int cell = 0; cell < A3; cell++) into[cell * 4 + channel] = Mathf.FloatToHalf(from[cell]);
                    else for (int cell = 0; cell < A3; cell++) into[cell * 4 + channel] = (ushort)Far(from[cell]);
                }
            }
        }

        readonly byte[] carryKnown = Spares.Take<byte>(A3);
        readonly float[] carrySums = new float[Carried];

        /// <summary>A distance of up to RestFar either way, as a number of sixteen bits.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static int Far(float metres)
        {
            float share = metres * (0.5f / RestFar) + 0.5f;
            return share <= 0f ? 0 : share >= 1f ? 65535 : (int)(share * 65535f + 0.5f);
        }

        /// <summary>Smooth one of those grids over a cell or so each way, and no further: along each direction twice, each cell taking a quarter from either neighbour.</summary>
        void CarrySmooth(int which)
        {
            // (Row by row in the order the cells lie in memory, from one copy of the grid into another and back, instead
            // of line by line along each direction: the same sums, in a fraction of the time for the two directions whose
            // lines are scattered through memory.)
            float[] a = carryNext[which], b = carryTemp[which];
            for (int axis = 0; axis < 3; axis++)
                for (int round = 0; round < 2; round++)
                {
                    for (int k = 0; k < A; k++)
                        for (int j = 0; j < A; j++)
                        {
                            int row = (j + k * A) * A;
                            if (axis == 0)
                            {
                                b[row] = 0.5f * a[row] + 0.25f * (a[row] + a[row + 1]);
                                for (int cell = row + 1; cell < row + A - 1; cell++) b[cell] = 0.5f * a[cell] + 0.25f * (a[cell - 1] + a[cell + 1]);
                                b[row + A - 1] = 0.5f * a[row + A - 1] + 0.25f * (a[row + A - 2] + a[row + A - 1]);
                            }
                            else
                            {
                                // (the rows to either side along this direction; at the ends, this row itself)
                                int low = axis == 1 ? (j > 0 ? -A : 0) : (k > 0 ? -A * A : 0), high = axis == 1 ? (j < A - 1 ? A : 0) : (k < A - 1 ? A * A : 0);
                                for (int cell = row; cell < row + A; cell++) b[cell] = 0.5f * a[cell] + 0.25f * (a[cell + low] + a[cell + high]);
                            }
                        }
                    float[] swap = a; a = b; b = swap;
                }
            // (six times over: the result is back in the grid it came from)
        }

        /// <summary>
        /// Where smoke "was". The billows the shader cuts into the smoke are a pattern, and a pattern that
        /// stood still in the air while the smoke moved through it made the whole cloud seethe. So every
        /// particle carries a place with it, the place whose billows it shows, and goes on showing the
        /// same ones wherever it is taken: the billows rise with the smoke, turn in its eddies and spread
        /// as it spreads. New smoke takes its place over from the smoke it is born into (see RestAt), so a
        /// column pouring from a fire carries one unbroken pattern up with it.
        ///
        /// Carried for ever, the pattern would be drawn out past all recognition. So there are three such
        /// reckonings, and by turns each begins afresh: the particle's place becomes the place it is at.
        /// Each counts for nothing at the moment it begins afresh, for most half-way through its life and
        /// for nothing again at its end, rising and falling as a bell curve does (see BellAt); and the three
        /// begin a third of a round apart. With three such curves so spaced, the billows are always as deep
        /// as one set, and what is seen changes at the same even rate all through a round. And there are two
        /// such sets of three: one for the big billows, and one going round twice as fast for the small
        /// ones, as in real smoke, where a small eddy is gone long before a big one.
        ///
        /// How long a round lasts is each bit of smoke's own affair, and it is what makes smoke look like
        /// what it is doing. Billows change because the air pulls them out of shape; where the air is hardly
        /// moving the smoke, they hardly change. So each particle is on one of seven rounds, from just over
        /// half a second to just over half a minute, each twice as long as the one before: the longest in
        /// which the air where it is does not pull the smoke further out of shape than it can bear (see
        /// Bearable; how fast that is happening is worked out with every grid, from how differently the
        /// smoke of neighbouring cells is moving: see Carry). Smoke flung out by a blast, or pouring up from
        /// a fire through slower smoke, goes round in a second or less and never shows a billow long enough
        /// for it to be drawn out into a streak; a cloud drifting on the wind takes ten seconds or twenty; a
        /// wisp left hanging in still air, half a minute and more, which is to say it keeps its shape.
        /// (All the smoke of a site used to go round together, 2.8 seconds a round: calm smoke churned as
        /// fast as the fire, and a few seconds after a blast the billows of the fastest smoke were drawn out
        /// into streaks.)
        ///
        /// All the smoke on one round keeps time (see Turn). Where the grid has smoke on different rounds in
        /// one cell it has, for each reckoning, how much it counts there on the whole, and where the smoke
        /// "was" by it according to the particles it counts for most with: the shader goes by those.
        ///
        /// And where it "was" is reckoned in the air the smoke is in, not over the ground: every such place
        /// is moved along, all the time, with the smoke of the site as a whole (see airGoing), and the
        /// shader takes as much off again. For smoke that keeps the same place that changes nothing. But it
        /// keeps the places near the smoke they belong to however long a round lasts and however far the
        /// wind carries the cloud meanwhile, which the grid needs (see RestFar).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void Afresh(ref P q, int sixth)
        {
            // (a round in sixths: at each, the sets whose turn it is. The big billows' three, a, b and e, begin afresh at
            // the end of the round, two thirds through and a third through; the small ones' three, c, d and f, twice each.)
            switch (sixth)
            {
                case 1: q.fx = q.x; q.fy = q.y; q.fz = q.z; break;
                case 2: q.ex = q.x; q.ey = q.y; q.ez = q.z; q.dx = q.x; q.dy = q.y; q.dz = q.z; break;
                case 3: q.cx = q.x; q.cy = q.y; q.cz = q.z; break;
                case 4: q.bx = q.x; q.by = q.y; q.bz = q.z; q.fx = q.x; q.fy = q.y; q.fz = q.z; break;
                case 5: q.dx = q.x; q.dy = q.y; q.dz = q.z; break;
                default: q.ax = q.x; q.ay = q.y; q.az = q.z; q.cx = q.x; q.cy = q.y; q.cz = q.z; break;
            }
        }

        /// <summary>
        /// One particle's billows take their turns for a frame: on by a part of its round, and any set whose turn it
        /// is to begin afresh does.
        ///
        /// It keeps time with all the other smoke on the same round. (Left each to itself, with a round as long as
        /// the air where it had been made it, no two bits of smoke were at the same point of their rounds for long;
        /// and where smoke at every point of its round is mixed, what the grid makes of where it "was" is where it
        /// is, less a fixed distance: a pattern standing still in the air, which is the seething this was all made to
        /// be rid of.) So each of the six lengths of round has its beat, counted from the site's own clock, and a
        /// particle on a round goes at its beat: a little faster or slower for a while, if it is ahead of it or behind,
        /// as smoke new to a round is. The beats are in step with one another, each beginning with every other
        /// beginning of the one twice as quick: so smoke goes over to a slower round just as both begin, without
        /// anything about it changing at that moment, and all the smoke that goes over together is at once in time.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void Turn(ref P q, float tm, float dt, int wrapped, bool oneRound)
        {
            int k = (int)q.octave;
            float lenient = LenientFor(q.flags);
            if (k < wrapped && q.pace < lenient * PerRound[k])
            {
                do k++; while (k < wrapped && q.pace < lenient * PerRound[k]);
                q.octave = k;
            }
            float per = oneRound ? 1f / UsualRound : PerRound[k];
            float beat = tm * per;
            beat -= (int)beat;
            float behind = beat - q.turn;
            behind -= behind > 0.5f ? 1f : behind < -0.5f ? -1f : 0f;
            float catches = 1f + 3f * behind;
            catches = catches < 0.25f ? 0.25f : catches > 2.5f ? 2.5f : catches;
            q.rate = per * catches;
            float was = q.turn, on = was + dt * q.rate;
            int sixth = (int)(on * 6f);
            if (sixth != (int)(was * 6f)) Afresh(ref q, sixth);
            q.turn = on >= 1f ? on - 1f : on;
        }

        /// <summary>For testing, with the particles held still: their billows alone take their turns (what the mover does for each as it moves it).</summary>
        void TurnsOnly(float dt)
        {
            bool oneRound = Settings.TestTurns >= 1f;
            for (int i = 0; i < count; i++) Turn(ref p[i], time, dt, turnsWrapped, oneRound);
        }

        const float Third = 1f / 3f;
        const int BellSteps = 1024;

        /// <summary>
        /// How much a reckoning counts for, by how far through its life it is: nothing as it begins, 1
        /// half-way, nothing at its end, and level at each of those. Three of these a third of a life
        /// apart always add up to one and a half, their squares to one and an eighth, and the squares of
        /// their rates of change to the same figure throughout. (As a list, for the library to read the
        /// very same numbers from.)
        /// </summary>
        static readonly float[] BellList = Bells();

        static float[] Bells()
        {
            var list = new float[BellSteps];
            for (int n = 0; n < BellSteps; n++) list[n] = (float)(0.5 - 0.5 * Math.Cos(2.0 * Math.PI * (n + 0.5) / BellSteps));
            return list;
        }

        /// <summary>(For a point of the round that is not less than nought.)</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float BellAt(float round) => BellList[(int)(round * BellSteps) & (BellSteps - 1)];

        readonly Vector3[] restThere = new Vector3[Reckonings];
        Vector3 restGoing;                                        // (and which way the smoke there is going, and how fast, on the whole: nought where there is none; see Streamed)
        float restTurn, restPace;                                 // (and the point of its round, and its pace, that smoke born there takes over,
        int restOctave;                                           // and which round it is on)

        /// <summary>
        /// How far the smoke at a place is from where it "was", by each reckoning, going by the grid in use:
        /// what smoke born there takes over (left in restThere). Nothing where the grid has nothing to say,
        /// or for a reckoning that has begun afresh since the grid was made.
        /// </summary>
        void RestAt(float x, float y, float z)
        {
            Vector3[] there = restThere;
            for (int n = 0; n < Reckonings; n++) there[n] = Vector3.zero;
            restGoing = Vector3.zero;
            // (where there is nothing to go by: all the smoke of a blast at the same point of its round, going round
            // briskly; the air sets its pace for it within a second)
            bool oneRound = Settings.TestTurns >= 1f;
            restPace = time - lastBlast < 1.5f && !oneRound ? 1f / QuickestRound : 0.4f;
            restOctave = OctaveFor(restPace);
            restTurn = time * (oneRound ? 1f / UsualRound : PerRound[restOctave]);
            restTurn -= Mathf.Floor(restTurn);
            if (!gridReady || box == null) return;
            if (turned) { Vector3 g = ToGrid(new Vector3(x, y, z)); x = g.x; y = g.y; z = g.z; }
            x -= slid.x; y -= slid.y; z -= slid.z;                 // (the grid has gone along with its box since it was made)
            float u = (x - gx0) * gix * 0.5f - 0.5f, v = (y - gy0) * giy * 0.5f - 0.5f, w = (z - gz0) * giz * 0.5f - 0.5f;
            if (u < -0.5f || v < -0.5f || w < -0.5f || u > A - 0.5f || v > A - 0.5f || w > A - 0.5f) return;
            u = u < 0f ? 0f : u > A - 1.001f ? A - 1.001f : u; v = v < 0f ? 0f : v > A - 1.001f ? A - 1.001f : v; w = w < 0f ? 0f : w > A - 1.001f ? A - 1.001f : w;
            int i = (int)u, j = (int)v, k = (int)w;
            float fu = u - i, fv = v - j, fw = w - k;
            float[][] c = carryNow;
            float count0 = 0f, count1 = 0f, count2 = 0f, pull = 0f, any = 0f;
            Vector3 going = Vector3.zero;
            for (int corner = 0; corner < 8; corner++)
            {
                int di = corner & 1, dj = (corner >> 1) & 1, dk = corner >> 2, cell = i + di + ((j + dj) + (k + dk) * A) * A;
                float share = (di == 0 ? 1f - fu : fu) * (dj == 0 ? 1f - fv : fv) * (dk == 0 ? 1f - fw : fw);
                for (int n = 0; n < Reckonings; n++)
                {
                    there[n].x += share * c[4 + 3 * n][cell]; there[n].y += share * c[5 + 3 * n][cell]; there[n].z += share * c[6 + 3 * n][cell];
                }
                count0 += share * c[Counts][cell]; count1 += share * c[Counts + 1][cell]; count2 += share * c[Counts + 2][cell];
                pull += share * strainNow[cell];
                any += share * c[0][cell];
                float much = share * c[0][cell];
                going.x += much * c[1][cell]; going.y += much * c[2][cell]; going.z += much * c[3][cell];
            }
            if (any > 0f) restGoing = (turned ? FromGrid(going) : going) / any;
            // (the grid has them in its own axes; the smoke keeps them in the site's)
            if (turned) for (int n = 0; n < Reckonings; n++) there[n] = FromGrid(there[n]);
            if (any <= 0f) return;
            // The point of the round the smoke here is at, on the whole, from how much each of the big billows' three
            // reckonings counts here (three points of one wave, a third of a round apart: its phase).
            float across = count0 - 0.5f * (count1 + count2), up = 0.8660254f * (count1 - count2);
            if (across * across + up * up > 0.01f)
            {
                float round = -Mathf.Atan2(-up, -across) * 0.15915494f;
                restTurn = round - Mathf.Floor(round);
            }
            if (oneRound) return;
            restPace = Mathf.Clamp(pull / Bearable, Slowest, 1f / QuickestRound);
            restOctave = OctaveFor(restPace);
        }

        /// <summary>The round nearest to what the air would have: the one smoke starts on.</summary>
        static int OctaveFor(float pace)
        {
            int k = 0;
            while (k < Octaves - 1 && pace < 0.5f * PerRound[k]) k++;
            return k;
        }

        /// <summary>
        /// One layer of the coarser grid: each of its cells from the eight cells of the fine grid inside it.
        ///
        /// Where there is ground, it is not taken as an edge of the smoke (since 2026-11-04; TestBaseBillows 1: as until then).
        /// The billows are cut into the smoke by setting what is at a place against how much there is round about, and the
        /// cells under the ground, empty, counted in that as any others: so at the foot of a cloud the smoke round about read
        /// as little as half what it was, and the billows ate into the foot as into an edge, the lumps of it coming apart
        /// along the bottom. So a cell the ground cuts through is taken from its cells over the ground only, as though all
        /// eight were like them; and the cells of each column under the ground are filled as a mirror of those over it, the
        /// ground the mirror, before all of it is smoothed. (No ray goes under the ground to see what is there.)
        /// </summary>
        void AroundLayer(int k)
        {
            float[] smokeIn = thick, paleIn = pale, dustIn = dusty, flameIn = flaming, most = anything, smokes = roundSmoke, pales = roundPale, dusts = roundDust;
            const float flameCounts = Thickest / ThickestFlame;
            bool grounded = (lightWays & BaseBillows) != 0;
            float[] lieOf = floors;
            float y0 = ny0, hy = dY;
            for (int j = 0; j < A; j++)
            {
                int row = (j + k * A) * A, under = (2 * j + 2 * k * G) * G;
                float yLow = y0 + (2 * j + 0.5f) * hy, yHigh = y0 + (2 * j + 1.5f) * hy;       // (the middles of the lower and the upper fine cells)
                for (int i = 0; i < A; i++)
                {
                    int at = under + 2 * i, lieAt = 2 * i + 2 * k * G;
                    float top = 0f, smoke = 0f, light = 0f, dust = 0f;
                    int over = 0;
                    for (int c = 0; c < 8; c++)
                    {
                        int cell = at + (c & 1) + ((c >> 1) & 1) * G + (c >> 2) * G2;
                        float v = smokeIn[cell] + flameCounts * flameIn[cell];
                        if (v > top) top = v;
                        if (grounded && ((c & 2) != 0 ? yHigh : yLow) < lieOf[lieAt + (c & 1) + (c >> 2) * G]) continue;
                        smoke += smokeIn[cell]; light += paleIn[cell]; dust += dustIn[cell];
                        over++;
                    }
                    if (grounded && over > 0 && over < 8) { float more = 8f / over; smoke *= more; light *= more; dust *= more; }
                    most[row + i] = top;
                    smokes[row + i] = smoke; pales[row + i] = light; dusts[row + i] = dust;
                }
            }
            if (!grounded) return;
            float iy = 1f / (2f * hy);
            for (int i = 0; i < A; i++)
            {
                // (where the ground under this column is, in cells of this grid counted from the middle of the lowest; the cells under it are those below that)
                float floorAt = (lieOf[FloorsAt[1] + i + k * A] - y0) * iy - 0.5f;
                if (!(floorAt > 0f) || floorAt >= A - 1) continue;          // (none under it, or nothing over it to take from)
                int last = (int)floorAt;
                if (last == floorAt) last--;
                // (from the top down, so that each cell is taken from cells over the ground. The highest one under it is never
                // taken from itself: its mirror can fall between it and the cell above, and what it holds is only what its fine
                // cells over the ground gave it, which is nothing when the ground is over both of their middles; read there it
                // came out as little as half the cell above, the foot thinned again by the very thing meant to fill it. So
                // nothing is taken from lower than the cell over it.)
                for (int j = last; j >= 0; j--)
                {
                    float from = 2f * floorAt - j;
                    if (from < last + 1) from = last + 1;
                    int f0 = (int)from;
                    float t = from - f0;
                    if (f0 >= A - 1) { f0 = A - 1; t = 0f; }
                    int at = (j + k * A) * A + i, s0 = (f0 + k * A) * A + i, s1 = f0 < A - 1 ? s0 + A : s0;
                    smokes[at] = smokes[s0] + (smokes[s1] - smokes[s0]) * t;
                    pales[at] = pales[s0] + (pales[s1] - pales[s0]) * t;
                    dusts[at] = dusts[s0] + (dusts[s1] - dusts[s0]) * t;
                }
            }
        }

        /// <summary>
        /// Smooth one of the grids on the coarser grid (0: how much smoke, 1: how light, 2: how dusty, all as
        /// sums over the eight cells inside each) over a couple of metres, whatever the size of the cells; the
        /// first also spreads "there is something here" to the cells round about. (How much smoke there is
        /// about, as an amount, is an eighth of the first.)
        /// </summary>
        void AroundSmooth(int which)
        {
            float[] a = which == 0 ? roundSmoke : which == 1 ? roundPale : roundDust;
            float width = 0.25f * lightRepeat, bend = 0.06f * lightRepeat;
            for (int axis = 0; axis < 3; axis++)
            {
                float cell = 2f * (axis == 0 ? dX : axis == 1 ? dY : dZ);
                float v = 0.5f * Math.Max(0.05f, width * width / (cell * cell) - 0.25f);
                Smooth(a, axis, (v + 1f - (float)Math.Sqrt(2f * v + 1f)) / v);
                if (which != 0) continue;
                // Anything within a cell, and within as far as the swirls bend the smoke, counts as near.
                int spread = 1 + (int)Math.Ceiling(bend / cell);
                if (spread > 6) spread = 6;
                // (All that is asked of it afterwards is whether it is more than next to nothing: so along each line it is
                // enough to count the cells since the last one that was, coming from either end. Each cell used to take the
                // most of all the cells within reach of it, which was most of the work of this whole part.)
                float[] most = anything, line = aroundLine;
                int stride = axis == 0 ? 1 : axis == 1 ? A : A * A, other1 = axis == 0 ? A : 1, other2 = axis == 2 ? A : A * A;
                for (int j = 0; j < A; j++)
                    for (int i = 0; i < A; i++)
                    {
                        int start = i * other1 + j * other2, since = A;
                        for (int k = 0; k < A; k++)
                        {
                            float here = most[start + k * stride];
                            since = here > Something ? 0 : since + 1;
                            line[k] = here > Something || since <= spread ? 1f : 0f;
                        }
                        since = A;
                        for (int k = A - 1; k >= 0; k--)
                        {
                            int at = start + k * stride;
                            since = most[at] > Something ? 0 : since + 1;
                            most[at] = line[k] > 0f || since <= spread ? 1f : 0f;
                        }
                    }
            }
        }

        readonly float[] aroundLine = new float[A];
        const float Something = 0.0015f;                          // as much smoke or flame, per metre, as counts as there being any

        // The square root of a share (0 to 1, in 65536 steps) as a byte. (Worked out afresh for every cell of every grid, the square roots alone took a tenth of the time.)
        static readonly byte[] RootByte = Roots();
        static byte[] Roots()
        {
            var roots = new byte[65536];
            for (int n = 0; n < roots.Length; n++) roots[n] = (byte)((float)Math.Sqrt(n / 65535f) * 255f);
            return roots;
        }

        /// <summary>Smooth one of the coarse grids along one direction: each row run through once each way, twice over.</summary>
        static void Smooth(float[] a, int axis, float keep)
        {
            // (Row by row in the order the cells lie in memory, each row from the one before it along the direction,
            // instead of line by line: the same sums, sooner done.)
            float lose = 1f - keep;
            for (int round = 0; round < 2; round++)
            {
                if (axis == 0)
                {
                    // (four rows at a time: each row's sum has to wait for its own last cell, but not for the other rows')
                    for (int row = 0; row < A3; row += 4 * A)
                    {
                        float r0 = 0f, r1 = 0f, r2 = 0f, r3 = 0f;
                        for (int c0 = row; c0 < row + A; c0++)
                        {
                            int c1 = c0 + A, c2 = c1 + A, c3 = c2 + A;
                            r0 = a[c0] + (r0 - a[c0]) * keep; a[c0] = r0;
                            r1 = a[c1] + (r1 - a[c1]) * keep; a[c1] = r1;
                            r2 = a[c2] + (r2 - a[c2]) * keep; a[c2] = r2;
                            r3 = a[c3] + (r3 - a[c3]) * keep; a[c3] = r3;
                        }
                        r0 = 0f; r1 = 0f; r2 = 0f; r3 = 0f;
                        for (int c0 = row + A - 1; c0 >= row; c0--)
                        {
                            int c1 = c0 + A, c2 = c1 + A, c3 = c2 + A;
                            r0 = a[c0] + (r0 - a[c0]) * keep; a[c0] = r0;
                            r1 = a[c1] + (r1 - a[c1]) * keep; a[c1] = r1;
                            r2 = a[c2] + (r2 - a[c2]) * keep; a[c2] = r2;
                            r3 = a[c3] + (r3 - a[c3]) * keep; a[c3] = r3;
                        }
                    }
                }
                else
                {
                    int step = axis == 1 ? A : A * A;
                    for (int k = 0; k < A; k++)
                        for (int j = 0; j < A; j++)
                        {
                            int row = (j + k * A) * A;
                            if ((axis == 1 ? j : k) == 0) for (int cell = row; cell < row + A; cell++) a[cell] *= lose;
                            else for (int cell = row; cell < row + A; cell++) a[cell] += (a[cell - step] - a[cell]) * keep;
                        }
                    for (int k = A - 1; k >= 0; k--)
                        for (int j = A - 1; j >= 0; j--)
                        {
                            int row = (j + k * A) * A;
                            if ((axis == 1 ? j : k) == A - 1) for (int cell = row; cell < row + A; cell++) a[cell] *= lose;
                            else for (int cell = row; cell < row + A; cell++) a[cell] += (a[cell + step] - a[cell]) * keep;
                        }
                }
                // What has dwindled to next to nothing is made nothing (far less than can be told apart in what is kept of
                // these): each pass makes what little there is in empty air smaller again, and numbers too small for the
                // processor's ordinary arithmetic are many times slower to work with.
                for (int cell = 0; cell < A3; cell++) if (a[cell] < 1e-9f) a[cell] = 0f;
            }
        }

        /// <summary>
        /// How much smoke lies between each cell and a light, working inward a layer at a time from the side
        /// the light comes in: for a cell, what lay before the place one layer nearer the light that its ray
        /// came through, and half of the cell itself. It is this that is kept, and the shader that works out
        /// how much light gets through it, because this is as smooth as the smoke and can be read between
        /// the cells without error; the light itself falls off far too sharply at the lit face of thick smoke.
        /// </summary>
        void Follow(Vector3 toLight, float[] through, float soften, float[] before, float[] after, float far)
        {
            float cellX = dX, cellY = dY, cellZ = dZ;
            float[] smokeIn = thick;
            float ax = Math.Abs(toLight.x), ay = Math.Abs(toLight.y), az = Math.Abs(toLight.z);
            int sa, su, sv;                      // steps through the list along the main direction of the light and the two across it
            float la, lu, lv, ca, cu, cv;
            if (ay >= ax && ay >= az) { sa = G; su = G2; sv = 1; la = toLight.y; lu = toLight.z; lv = toLight.x; ca = cellY; cu = cellZ; cv = cellX; }
            else if (ax >= az) { sa = 1; su = G; sv = G2; la = toLight.x; lu = toLight.y; lv = toLight.z; ca = cellX; cu = cellY; cv = cellZ; }
            else { sa = G2; su = 1; sv = G; la = toLight.z; lu = toLight.x; lv = toLight.y; ca = cellZ; cu = cellX; cv = cellY; }
            float steep = Math.Abs(la) < 0.2f ? 0.2f : Math.Abs(la);
            int toward = la > 0f ? 1 : -1;
            float du = lu / steep * ca / cu, dv = lv / steep * ca / cv;       // where, one layer nearer the light, the ray to this cell came through
            float path = ca / steep * soften;
            // (and of what lay before, so much is kept from one layer to the next as leaves only what is within "far" metres
            // of the cell towards the light: see shadeFar)
            float keep = far > 0f ? (float)Math.Exp((double)(-ca / steep / far)) : 1f;
            // That place is the same number of cells away for every cell, so the four cells it lies between, and the share of each, are worked out once.
            int ou = (int)Math.Floor(du), ov = (int)Math.Floor(dv);
            float wu = du - ou, wv = dv - ov;
            float w00 = (1f - wu) * (1f - wv), w10 = wu * (1f - wv), w01 = (1f - wu) * wv, w11 = wu * wv;
            int iLow = Math.Max(0, -ou), iHigh = Math.Min(G - 1, G - 2 - ou), jLow = Math.Max(0, -ov), jHigh = Math.Min(G - 1, G - 2 - ov), shift = ou + ov * G;
            for (int m = 0; m < G; m++)
            {
                int layer = toward > 0 ? G - 1 - m : m, start = layer * sa;
                for (int j = 0; j < G; j++)
                {
                    bool inside = m > 0 && j >= jLow && j <= jHigh;
                    int row = j * G, cells = start + j * sv;
                    for (int i = 0; i < G; i++)
                    {
                        float arriving = 0f;
                        if (inside && i >= iLow && i <= iHigh)
                        {
                            int b = row + i + shift;
                            arriving = (before[b] * w00 + before[b + 1] * w10 + before[b + G] * w01 + before[b + G + 1] * w11) * keep;
                        }
                        int at = cells + i * su;
                        float x = smokeIn[at] * path;
                        through[at] = arriving + 0.5f * x;
                        after[row + i] = arriving + x;
                    }
                }
                float[] swap = before; before = after; after = swap;
            }
        }

        /// <summary>
        /// One layer of the grid packed for the shader: how much smoke and how much flame, how much smoke
        /// lies towards the sun and towards the open sky, and how hot the flame is. Amounts are kept as they
        /// are (in two bytes where one is too coarse) and not, say, as square roots, which would spare a byte:
        /// the graphics card reads between the cells by taking a straight mean of what is stored, and only
        /// the mean of the amounts themselves is right.
        /// </summary>
        void Compose(int k)
        {
            bool sun = sunUp;
            float[] smokeIn = thick, flameIn = flaming, hotIn = hotness;
            for (int j = 0; j < G; j++)
            {
                int row = (j + k * G) * G;
                for (int i = 0; i < G; i++)
                {
                    int at = row + i;
                    float smoke = smokeIn[at], flame = flameIn[at];
                    int deep = smoke >= Thickest ? 65535 : (int)(smoke / Thickest * 65535f + 0.5f), burning = flame >= ThickestFlame ? 65535 : (int)(flame / ThickestFlame * 65535f + 0.5f);
                    float before = sun ? sunNext[at] : MostBefore, above = skyNext[at];
                    int shaded = before >= MostBefore ? 65535 : (int)(before / MostBefore * 65535f + 0.5f);
                    float heat = flame > 1e-4f ? hotIn[at] / flame : 0f;
                    cellsA[at] = new Color32((byte)(shaded >> 8), (byte)(shaded & 255), (byte)(above >= MostAbove ? 255f : above / MostAbove * 255f + 0.5f), (byte)((heat > 1.2f ? 1f : heat / 1.2f) * 255f));
                    cellsB[at] = new Color32((byte)(deep >> 8), (byte)(deep & 255), (byte)(burning >> 8), (byte)(burning & 255));
                }
            }
        }

        /// <summary>
        /// How far it is from each cell of the coarser grid to the nearest that has any smoke or flame in it at
        /// all, counted in cells (the most of the three ways, east, up and north: so every cell nearer than that,
        /// in any direction, is clear). The shader crosses clear air in leaps by it, without looking (see the walk in
        /// tools/shaderpack/volume.glsl); it is worked out from the grid as the shader will read it, to the last bit,
        /// so that a leap can never pass over something the walk would have found.
        /// </summary>
        void Clearance()
        {
            const int W = A + 2, W2 = W * W;
            byte[] d = clearWork;
            Parallel.For(0, A, Air.Few, clearLayer);
            // Twice through, once each way, each cell one more than the least of its neighbours already done.
            // (Round the outside goes a rim of cells that count as far from anything: there is nothing out there.)
            for (int k = 1; k <= A; k++)
                for (int j = 1; j <= A; j++)
                {
                    int at = 1 + j * W + k * W2;
                    for (int i = 1; i <= A; i++, at++)
                    {
                        int v = d[at];
                        if (v == 0) continue;
                        int m = d[at - 1];
                        int o = at - W; if (d[o - 1] < m) m = d[o - 1]; if (d[o] < m) m = d[o]; if (d[o + 1] < m) m = d[o + 1];
                        o = at - W2 - W; if (d[o - 1] < m) m = d[o - 1]; if (d[o] < m) m = d[o]; if (d[o + 1] < m) m = d[o + 1];
                        o += W; if (d[o - 1] < m) m = d[o - 1]; if (d[o] < m) m = d[o]; if (d[o + 1] < m) m = d[o + 1];
                        o += W; if (d[o - 1] < m) m = d[o - 1]; if (d[o] < m) m = d[o]; if (d[o + 1] < m) m = d[o + 1];
                        if (m + 1 < v) d[at] = (byte)(m + 1);
                    }
                }
            byte[] into = cellsClear;
            for (int k = A; k >= 1; k--)
                for (int j = A; j >= 1; j--)
                {
                    int at = A + j * W + k * W2, cell = A - 1 + ((j - 1) + (k - 1) * A) * A;
                    for (int i = A; i >= 1; i--, at--, cell--)
                    {
                        int v = d[at];
                        if (v != 0)
                        {
                            int m = d[at + 1];
                            int o = at + W; if (d[o - 1] < m) m = d[o - 1]; if (d[o] < m) m = d[o]; if (d[o + 1] < m) m = d[o + 1];
                            o = at + W2 - W; if (d[o - 1] < m) m = d[o - 1]; if (d[o] < m) m = d[o]; if (d[o + 1] < m) m = d[o + 1];
                            o += W; if (d[o - 1] < m) m = d[o - 1]; if (d[o] < m) m = d[o]; if (d[o + 1] < m) m = d[o + 1];
                            o += W; if (d[o - 1] < m) m = d[o - 1]; if (d[o] < m) m = d[o]; if (d[o + 1] < m) m = d[o + 1];
                            if (m + 1 < v) { v = m + 1; d[at] = (byte)v; }
                        }
                        into[cell] = (byte)v;
                    }
                }
        }

        const byte ClearFar = 40;                                // (further than any cell of the grid is from any other)

        /// <summary>One layer of that grid, to begin with: nought for a cell with anything in any of the eight cells of the fine grid inside it, far for the rest.</summary>
        void ClearLayer(int k)
        {
            const int W = A + 2, W2 = W * W;
            byte[] d = clearWork;
            Color32[] packed = cellsB;
            if (k == 0)
            {
                // (the rim, once for each grid: the two end layers whole, and the edge of every layer between)
                for (int n = 0; n < W2; n++) { d[n] = ClearFar; d[n + (A + 1) * W2] = ClearFar; }
            }
            int layer = (k + 1) * W2;
            for (int n = 0; n < W; n++) { d[layer + n] = ClearFar; d[layer + (A + 1) * W + n] = ClearFar; d[layer + n * W] = ClearFar; d[layer + n * W + A + 1] = ClearFar; }
            for (int j = 0; j < A; j++)
            {
                int at = layer + (j + 1) * W + 1, under = (2 * j + 2 * k * G) * G;
                for (int i = 0; i < A; i++)
                {
                    int cell = under + 2 * i;
                    Color32 a = packed[cell], b = packed[cell + 1], c = packed[cell + G], e = packed[cell + G + 1], f = packed[cell + G2], g = packed[cell + G2 + 1], h = packed[cell + G2 + G], l = packed[cell + G2 + G + 1];
                    int any = a.r | a.g | a.b | a.a | b.r | b.g | b.b | b.a | c.r | c.g | c.b | c.a | e.r | e.g | e.b | e.a | f.r | f.g | f.b | f.a | g.r | g.g | g.b | g.a | h.r | h.g | h.b | h.a | l.r | l.g | l.b | l.a;
                    d[at + i] = any != 0 ? (byte)0 : ClearFar;
                }
            }
        }

        const float MostBefore = 16f, MostAbove = 8f;            // the most smoke towards the sun and towards the sky that is told apart (in lengths over which light falls to about a third)

        void Shade(ref P q, bool sun)
        {
            if (gridReady)
            {
                Vector3 place = ToGrid(new Vector3(q.x, q.y, q.z));
                float fx = (place.x - gx0) * gix - 0.5f, fy = (place.y - gy0) * giy - 0.5f, fz = (place.z - gz0) * giz - 0.5f;
                if (fx < 0f) fx = 0f; else if (fx > G - 1.001f) fx = G - 1.001f;
                if (fy < 0f) fy = 0f; else if (fy > G - 1.001f) fy = G - 1.001f;
                if (fz < 0f) fz = 0f; else if (fz > G - 1.001f) fz = G - 1.001f;
                int ix = (int)fx, iy = (int)fy, iz = (int)fz;
                float wx = fx - ix, wy = fy - iy, wz = fz - iz;
                int at = ix + iy * G + iz * G2;
                float open = (float)Math.Exp(-Mix(skyThrough, at, wx, wy, wz));
                q.sky += (open - q.sky) * 0.5f;
                float lit = sun ? (float)Math.Exp(-Mix(sunThrough, at, wx, wy, wz)) : 0f;
                q.lit += (lit - q.lit) * 0.5f;
            }
            float glow = 0f;
            for (int n = 0; n < lampCount; n++)
            {
                float dx = q.x - lamps[n].x, dy = q.y - lamps[n].y, dz = q.z - lamps[n].z, r2 = lamps[n].r * lamps[n].r;
                glow += lamps[n].power * r2 / (dx * dx + dy * dy + dz * dz + r2);
            }
            q.glow += (glow - q.glow) * 0.5f;
            if (q.glow < 1e-4f) q.glow = 0f;                 // (numbers this small slow the processor down)
            if (q.lit < 1e-4f) q.lit = 0f;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float Mix(float[] grid, int at, float wx, float wy, float wz)
        {
            float low = (grid[at] * (1f - wx) + grid[at + 1] * wx) * (1f - wy) + (grid[at + G] * (1f - wx) + grid[at + G + 1] * wx) * wy;
            float high = (grid[at + G2] * (1f - wx) + grid[at + G2 + 1] * wx) * (1f - wy) + (grid[at + G2 + G] * (1f - wx) + grid[at + G2 + G + 1] * wx) * wy;
            return low + (high - low) * wz;
        }
    }
}
