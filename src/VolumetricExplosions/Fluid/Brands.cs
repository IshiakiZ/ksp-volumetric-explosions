using System.Collections.Generic;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// A burning fragment thrown out by an explosion: a piece of tank soaked in kerosene, or a lump of solid propellant.
    /// Real propellant explosions throw a dozen or two of them (fewer, larger and slower than a high explosive's), on
    /// arcs that reach a fireball's width or two; each burns as it flies, trails smoke, and goes on burning for a while
    /// where it lands (research/02: "burning streamers ... punch out ahead of the surface", "fragments on smoke trails
    /// are landing; spot fires start", and solid motors' "white-hot fragments on dense white trails"). It is a point to
    /// the simulation, far smaller than a cell: the plugin flies it (gravity, drag, the game's ground), brands.comp
    /// lays what it gives off into the windows, and view.comp draws its flame.
    /// </summary>
    public sealed class Brand
    {
        public Vector3 Pos, Vel;                           // metres and m/s in its blast's frame (Blast.Axes): y up, the blast at 0
        public float Beta = 150f;                          // its mass over its drag area, kg/m2
        public float Life = 10f, Age;                      // seconds it burns, and has burnt
        public float Fuel = 0.5f;                          // kg/s it burns at its fullest
        public bool Solid, Landed;
        // (p96, 2026-12-04, Tune.BrandShards: what it is, a piece of the rocket's skin torn off a part that died in the
        // blast, drawn by the host (IShard); none could be made for it (its flame alone, as until then); how it is turned
        // in its blast's frame and how fast it tumbles, rad/s about that axis; how far its edge is from its middle as
        // wanted, m; its age when it came down, s; and a number of its own for its flame's lumps)
        public IShard Shard;
        public bool NoShard;
        public Quaternion Turn = Quaternion.identity;
        public Vector3 Spin;
        public float Reach = 0.5f, Down, Seed;
        /// <summary>(session 614) Until what age nothing lies in its way: a ray along it found nothing so far on (Flight.FlyBrands).</summary>
        public float Free;
        /// <summary>The share of its fullest burning now: it flares up in a fifth of a second and dies down over its last two fifths.</summary>
        public float Out { get { return Mathf.Clamp01(Age / 0.2f) * Mathf.Clamp01(2.5f * (1f - Age / Life)); } }
        /// <summary>Heat into the air, W: kerosene's 43 MJ/kg less the third radiated; a solid propellant's 5.5 MJ/kg likewise.</summary>
        public float Power { get { return Fuel * Out * (Solid ? 3.8e6f : 28e6f); } }
        /// <summary>Radius of its flame, m: about 1 MW to the cubic metre of flame, as in a pool fire.</summary>
        public float Radius { get { return Mathf.Pow(Mathf.Max(Power, 2e5f) / 4.2e6f, 1f / 3f); } }
    }

    /// <summary>
    /// A small source said by the host for one frame: something burning, smoking or raising dust, too small for an
    /// emitter of its own. What it gives off a second: soot, white smoke and dust in grams, heat in watts (p169: less
    /// than none for what takes heat from the air, as a spill boiling off does), fine drops of liquid in grams.
    /// </summary>
    public struct Puff
    {
        public CelestialBody Body;
        public Vector3d World;                              // where it is, the game's axes
        public Vector3 Vel;                                 // its velocity over the ground, the game's axes
        public float R;                                     // its radius, m
        public float Soot, White, Dust, Heat;
        public float Water;                                 // (p169) fine drops, laid as the cloud's water: they evaporate where the air is not saturated
        public float Fire;                                  // (p104) how much of it is flame, 0 to 1: 0 smoke or dust only
        public int Id;                                      // (p104) the same number every frame for the same thing (0: none)
    }

    /// <summary>
    /// A fragment's flame as the picture pass draws it: from its head at World, R wide there, to World + Tail, narrowing
    /// to four tenths of that and cooling, its lumps going along it at Speed (p96, Flight.Tongue; with no Tail, a ball
    /// of radius R, as until 2026-12-04).
    /// </summary>
    public struct Glow
    {
        public Vector3d World;
        public float R, T, Opacity;
        public Vector3 Tail;                                // the game's axes, m: from its head to its tip
        public float Speed, Seed;                           // m/s its lumps go along it; a number of its own for them
    }

    /// <summary>
    /// (p96) A burning fragment's piece of the rocket as the host draws it (the explosions mod's BrandPiece): put every
    /// frame where the fragment is, turned as it tumbles, as hot as its flame makes it (0 to 1), at a share of its size
    /// (it shrinks away at the end); taken away when the fragment goes.
    /// </summary>
    public interface IShard
    {
        float Reach { get; }                                 // how far its edge is from its middle, m
        void Place(Vector3d world, Quaternion turn, float heat, float scale);
        void Remove();
    }
}
