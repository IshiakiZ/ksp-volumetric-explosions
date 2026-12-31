using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// (session 613, 2026-12-28) The trail a climbing rocket leaves, as one body: no simulated air holds it. Until then the flown
    /// craft's trail was laid into windows of simulated air that followed it up and stood along its way, twenty of them and three
    /// gigabytes of the card's memory by the end of a climb, and in their coarse cells a small booster's trail came apart into round
    /// puffs; far off it was smooth tubes (Tubes.cs). Here it is a chain of nodes along the craft's way, each as wide as the physics
    /// of a jet's wake makes it by its age (Width), and drawn as one column with a face of lumps on lumps (Kernels/shaders/body.comp,
    /// bodyfn.glsl): sharp at any distance, the same from beside it and from orbit, at the cost of one pass over the pixels it covers.
    ///
    /// The launch itself is the windows' as before: the trail begins where the craft leaves the standing window by its top. Each
    /// group of engines a little way off from the others (a shuttle's two boosters) leaves a trail of its own.
    /// </summary>
    public sealed class ClimbTrail
    {
        const float MecSoot = 9.5f, MecWhite = 1.6f;                // m2 a gram (SmokeLight.Mec)
        static readonly Vector4 White = new Vector4(0.72f, -0.25f, 0.12f, 0.999f);      // the white smoke's phase function (two lobes, the second's share) and albedo: the windows' own, and what its light's rule was taught with (trail/teachbody.py)
        static readonly Vector3 Grass = new Vector3(0.13f, 0.15f, 0.09f);

        sealed class Node
        {
            public Vector3 Off, Way, Thrown;                        // where it was laid (m from its trail's anchor, along its axes); the way the craft went through the air; the way its engines threw it through the air
            public float Fast;                                      // how fast they did, m/s
            public double Born;
            public float Ran;                                       // how far it has run back along the trail by now, m
            public float Dist;                                      // m along the trail from its first node, as laid
            public float Speed, R0, Push, Lift, Flame;              // the craft's speed through the air; its radius at the nozzle; the jet's push and its warmth's (Width); how far behind the nozzle its smoke shows, m
            public Vector3 Kg;                                      // soot, white smoke and water, g a metre
            public float HeatKg;                                    // K kg a metre
            public bool Gap;                                        // nothing between it and the one before
            public float Slack, Loose;                              // the nodes dropped between it and the next lay no further than this off the line between them (m), nor were they otherwise by more than this (Thin)
            public float Cond;                                      // its water condensed now, g a metre
            public double WetAt = -1.0, LitAt = -1.0;
            public Vector3 SunE, Sky, Gnd, Up;
            public Vector3 X;                                       // the way across it its wandering is reckoned from (its trail's axes)
            public bool XSet;
            // ---- this frame's
            public Vector3 P;                                       // from the camera, the game's axes
            public float Motor;                                     // (session 630) how much of what is not soot is a solid motor's own smoke, not water: cream, not white
            public float SootNow, MotorNow;                         // (this frame's, with what has joined it)
            public Vector3 JP; public float JR, JK, JSoot, JMotor;  // (as it is with the trails that have grown into it: Together)
            public float R, K, Shows, Soot, Soft, Back;                    // radius m; light held back a metre; soot's share of that; how soft its face is, radii; how far behind the nozzle it is, radii
            // ---- (session 614, Tune.BodyHold) as it was when it was last worked out whole, and how fast that changes: where it is from its trail's anchor, how wide, how far it has run
            // back, what there is of it to hold light back (m2 a metre)
            public double StoodAt = -1.0;
            public int Beat;
            public bool Known;
            public Vector3 OffAt, OffGo;
            public float RAt, RGo, RanAt, RanGo, HeldAt, HeldGo, Bare;     // (Bare: how much of it its flame leaves to be seen)
        }

        sealed class Strand
        {
            public uint Craft;
            public int Turn;                                        // (Together: where in it the last time asked for lay)
            public Vector3 EndAt; public float EndDist;             // (its newest end where it was fed, while this frame's picture has it carried on)
            public CelestialBody Body;
            public double Lat, Lon, Alt, FedAt, ThinnedAt;
            public Vector3d O, Ex, Ey, Ez;
            public readonly List<Node> Nodes = new List<Node>();
            public readonly List<Node> Seen = new List<Node>(), Between = new List<Node>();        // this frame's: its nodes, and more of them along the flame; those, kept to be used again
            public Vector3 Last, Going;                             // the nozzle where it was last fed (its axes), and its velocity
            public float Seed, GroundY = float.NaN;
            public bool Taken;
            // (the light of its engines' flame)
            public Vector3 FireAt;
            public float Candela, FireLong;
            public Color FireColour;
            public int Lit;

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
            public Vector3 ToOff(Vector3d w) { return In(w - O); }
            public Vector3 In(Vector3d d) { return new Vector3((float)Vector3d.Dot(d, Ex), (float)Vector3d.Dot(d, Ey), (float)Vector3d.Dot(d, Ez)); }
            public Vector3 Out(Vector3 v) { return (Vector3)(Ex * v.x + Ey * v.y + Ez * v.z); }
        }

        struct Point                                                // a node as the picture has it, or one of the rounded end's
        {
            public Vector3 P, Air, X, SunE, Sky, Gnd, Up, N;
            public float R, K, Shows, Soot, Soft, Turn, Back, Dist, Far, Motor, Ripe;
        }
        struct Piece { public int A, B, Row; public float Key, X0, Y0, X1, Y1, Rad; public bool Seen, Shadow; public float SX0, SY0, SX1, SY1, SRad; }
        struct Group { public Vector3d At, Sum; public double M, Soot, White, Water, Heat, Ve; public float Area, RhoE, Long; public Vector3 Vel, Dir; public Exhaust Kind; public float Wide; public uint Craft; public float Pres, High; public double Alt; }

        readonly List<Strand> strands = new List<Strand>();
        readonly List<Group> groups = new List<Group>();
        // (in an array of their own, looked at where they lie: a list hands out a copy of all thirty-three numbers each time one is asked for)
        sealed class PointList
        {
            Point[] a = new Point[256];
            public int Count;
            public void Clear() { Count = 0; }
            public void Add(Point p) { if (Count == a.Length) Array.Resize(ref a, 2 * a.Length); a[Count++] = p; }
            public ref Point this[int i] { get { return ref a[i]; } }
        }
        readonly PointList pts = new PointList();
        readonly List<Piece> pieces = new List<Piece>();
        public bool Failed;
        public bool Any { get { return !Failed && strands.Count > 0; } }
        /// <summary>For the log.</summary>
        public int Count { get { return strands.Count; } }
        public int NodeCount { get { int n = 0; foreach (var s in strands) n += s.Nodes.Count; return n; } }
        public int Pieces, Entries, Most;
        public float PrepMs;
        readonly float[] partMs = new float[5];                     // of that: the nodes placed, made points, cut into pieces, sorted into tiles, sent
        void Part(int i, ref long from)
        {
            long t = System.Diagnostics.Stopwatch.GetTimestamp();
            partMs[i] = Mathf.Lerp(partMs[i], (float)((t - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency), 0.05f);
            from = t;
        }
        int seeds, wholes;

        public void Clear() { strands.Clear(); nPiece = 0; }

        // ---------------------------------------------------------------- how wide it is

        /// <summary>
        /// A trail's radius t seconds after it was laid. Two things drive it into the air round it: the push the jet left in it (a
        /// jet's wake, whose cube grows as the time: m3/s, the momentum a metre over the air's density) and its warmth's lift (a line
        /// of warm air, whose cube grows as the time squared: m3/s2), which works until the air, warmer the higher one goes against
        /// what rising does to it, lets it rise no more (a quarter of its slow swing, some two minutes); after that the air's own eddies.
        /// jet: the radius with the push alone, by which the smoke has run back along the trail (Run).
        /// </summary>
        static float Width(Node n, float t, out float jet)
        {
            // (a jet flies as long as its flame before it has the air in it: until then it hardly widens)
            float core = Core(n) / Mathf.Max(n.Fast, 50f);
            t = Mathf.Max(t - core * (1f - Mathf.Exp(-t / core)), 0f);
            float cube = n.R0 * n.R0 * n.R0, pushed = cube + (3f / Mathf.PI) * Tune.BodyPush * n.Push * t, te = Mathf.Min(t, 130f);
            jet = Mathf.Pow(pushed, 1f / 3f);
            float r = Mathf.Pow(pushed + (3f / Mathf.PI) * 0.5f * Tune.BodyLift * n.Lift * te * te, 1f / 3f);
            return Mathf.Sqrt(r * r + 2f * Tune.BodyEddy * t);
        }
        /// <summary>How far the smoke has flown the way it was thrown: its flame's length, as good as at once, and then as a wake, which when it draws in air at so much of its speed has gone its width over that.</summary>
        static float Run(Node n, float t, float jet) { float core = Core(n); return core * (1f - Mathf.Exp(-t * Mathf.Max(n.Fast, 50f) / core)) + Mathf.Max(jet - n.R0, 0f) / Mathf.Max(Tune.BodyPush, 0.02f); }
        static float Core(Node n) { return Mathf.Max(0.9f * n.Flame, 1f); }

        // ---------------------------------------------------------------- soft lines of noise
        const int SoftN = 4096, SoftTurns = 128;
        static float[][] soft;
        /// <summary>Three smooth lines of noise, some one wave a unit, that meet themselves after 128: about 1 from nothing on the mean square.</summary>
        static void MakeSoft()
        {
            var r = new System.Random(3);
            var made = new float[3][];
            for (int c = 0; c < 3; c++)
            {
                made[c] = new float[SoftN];
                for (int k = 0; k < 24; k++)
                {
                    double g = Math.Sqrt(-2.0 * Math.Log(1.0 - r.NextDouble())) * Math.Cos(2.0 * Math.PI * r.NextDouble());
                    double f = Math.Round(Math.Min(Math.Max(1.0 + 0.6 * g, 0.2), 2.2) * SoftTurns) / SoftTurns, p = r.NextDouble();
                    for (int i = 0; i < SoftN; i++) made[c][i] += (float)(Math.Sin(2.0 * Math.PI * (i / (double)SoftN * SoftTurns * f + p)) / Math.Sqrt(12.0));
                }
            }
            soft = made;
        }
        static float Soft(int c, double x)
        {
            x -= Math.Floor(x / SoftTurns) * SoftTurns;
            double q = x * (SoftN / SoftTurns);
            int i = (int)q;
            float f = (float)(q - i);
            return soft[c][i & (SoftN - 1)] * (1f - f) + soft[c][(i + 1) & (SoftN - 1)] * f;
        }

        /// <summary>The wind's change with height, m/s over what blows at the ground (a trail's axes): none low down, where the launch
        /// cloud beside it knows of none; higher up layers some hundreds of metres deep that go each its own way. It is what pulls a
        /// rocket's trail into the bends every one of them has a minute after.</summary>
        static Vector3 Shear(float h)
        {
            float k = Tune.BodyShear * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(400f, 3000f, h));
            if (k <= 0f) return Vector3.zero;
            float a = h / 1700f, b = h / 420f;
            return new Vector3(k * (Soft(0, a + 11.3) + 0.3f * Soft(1, b)), 0f, k * (Soft(1, a + 57.9) + 0.3f * Soft(2, b + 31.0)));
        }

        // ---------------------------------------------------------------- the lumps' picture
        const int DomeN = 128, DomeRim = 130, DomeAcross = 16;
        static byte[] domeBytes, puffBytes;
        static System.Threading.Thread domeThread;
        static Texture2D domes, puffs;
        static readonly object domeLock = new object();

        /// <summary>Begin working the lumps' picture out on another thread (from the main menu): arithmetic alone.</summary>
        public static void Ahead()
        {
            lock (domeLock)
            {
                if (domeBytes != null || domeThread != null || domes != null) return;
                domeThread = new System.Threading.Thread(() =>
                {
                    byte[] made = null, balls = null;
                    try { made = MakeDomes(); balls = MakePuffs(); }
                    catch (Exception) { }
                    lock (domeLock) { domeBytes = made; puffBytes = balls; }
                }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal };
                domeThread.Start();
            }
        }

        /// <summary>
        /// Rounded domes, one in each box of a grid four a side and moved about in it (lumps of one size, none in rows), a dome's
        /// height over the nearest one's middle, creased where two meet; it repeats every way. As 128 slices of 130 by 130, a rim of
        /// a texel round each, two bytes a texel: this slice's and the next one's, so that one lookup is as good as eight.
        /// </summary>
        static byte[] MakeDomes()
        {
            const int cells = 4, n = DomeN;
            var r = new System.Random(4);
            var at = new float[cells * cells * cells * 3];
            for (int i = 0; i < at.Length; i++) at[i] = (float)(0.02 + 0.96 * r.NextDouble());
            var h = new byte[n * n * n];
            for (int z = 0; z < n; z++)
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float px = (x + 0.5f) * cells / n, py = (y + 0.5f) * cells / n, pz = (z + 0.5f) * cells / n, best = 1e9f;
                        int cx = (int)px, cy = (int)py, cz = (int)pz;
                        for (int k = -1; k <= 1; k++)
                            for (int j = -1; j <= 1; j++)
                                for (int i = -1; i <= 1; i++)
                                {
                                    int o = (((cz + k) & 3) * 16 + ((cy + j) & 3) * 4 + ((cx + i) & 3)) * 3;
                                    float dx = cx + i + at[o] - px, dy = cy + j + at[o + 1] - py, dz = cz + k + at[o + 2] - pz, d = dx * dx + dy * dy + dz * dz;
                                    if (d < best) best = d;
                                }
                        float v = 1f - best / (1.05f * 1.05f);
                        h[(z * n + y) * n + x] = (byte)(v > 0f ? Math.Sqrt(v) * 255.0 + 0.5 : 0.0);
                    }
            return Slices(h);
        }
        /// <summary>
        /// (session 630, 2026-12-30) Round puffs of many sizes, a ball in each box of a grid four a side and moved about in it, its radius from .45 to .98 of a box (more small ones than large): how
        /// high over a place its face reaches (0 between them), laid out as the domes are. Domes packed without a gap made a trail whose face was all but level: a tube of whipped cream.
        /// </summary>
        static byte[] MakePuffs()
        {
            const int cells = 4, n = DomeN;
            var r = new System.Random(7);
            var at = new float[cells * cells * cells * 4];
            for (int i = 0; i < cells * cells * cells; i++)
            {
                for (int k = 0; k < 3; k++) at[4 * i + k] = (float)(0.02 + 0.96 * r.NextDouble());
                float wide = 0.45f + 0.53f * (float)Math.Pow(r.NextDouble(), 1.3);
                at[4 * i + 3] = wide * wide;
            }
            var h = new byte[n * n * n];
            for (int z = 0; z < n; z++)
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float px = (x + 0.5f) * cells / n, py = (y + 0.5f) * cells / n, pz = (z + 0.5f) * cells / n, best = 0f;
                        int cx = (int)px, cy = (int)py, cz = (int)pz;
                        for (int k = -1; k <= 1; k++)
                            for (int j = -1; j <= 1; j++)
                                for (int i = -1; i <= 1; i++)
                                {
                                    int o = (((cz + k) & 3) * 16 + ((cy + j) & 3) * 4 + ((cx + i) & 3)) * 4;
                                    float dx = cx + i + at[o] - px, dy = cy + j + at[o + 1] - py, dz = cz + k + at[o + 2] - pz, v = at[o + 3] - dx * dx - dy * dy - dz * dz;
                                    if (v > best) best = v;
                                }
                        h[(z * n + y) * n + x] = (byte)(Math.Sqrt(best) * 255.0 + 0.5);
                    }
            return Slices(h);
        }
        static byte[] Slices(byte[] h)
        {
            const int n = DomeN;
            int w = DomeAcross * DomeRim, rows = n / DomeAcross;
            var b = new byte[w * rows * DomeRim * 2];
            for (int z = 0; z < n; z++)
            {
                int x0 = z % DomeAcross * DomeRim, y0 = z / DomeAcross * DomeRim, zn = (z + 1) % n;
                for (int y = 0; y < DomeRim; y++)
                    for (int x = 0; x < DomeRim; x++)
                    {
                        int sx = (x + n - 1) % n, sy = (y + n - 1) % n, o = ((y0 + y) * w + x0 + x) * 2;
                        b[o] = h[(z * n + sy) * n + sx]; b[o + 1] = h[(zn * n + sy) * n + sx];
                    }
            }
            return b;
        }

        /// <summary>The lumps' picture, for whoever else needs rounded lumps (Airless.cs); null where it could not be made.</summary>
        internal static Texture Lumps() { return Load() ? domes : null; }

        static bool Load()
        {
            if (soft == null) MakeSoft();
            if (domes != null) return true;
            Ahead();
            byte[] b, p;
            lock (domeLock) { b = domeBytes; p = puffBytes; }
            if (b == null) { if (domeThread != null && domeThread.IsAlive) domeThread.Join(); lock (domeLock) { b = domeBytes; p = puffBytes; } }
            if (b == null || p == null) return false;
            puffs = new Texture2D(DomeAcross * DomeRim, DomeN / DomeAcross * DomeRim, TextureFormat.RG16, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "SmokeLab/trail puffs" };
            puffs.LoadRawTextureData(p);
            puffs.Apply(false, true);
            domes = new Texture2D(DomeAcross * DomeRim, DomeN / DomeAcross * DomeRim, TextureFormat.RG16, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "SmokeLab/trail lumps" };
            domes.LoadRawTextureData(b);
            domes.Apply(false, true);
            lock (domeLock) { domeBytes = null; puffBytes = null; domeThread = null; }
            return true;
        }

        // ---------------------------------------------------------------- laid

        /// <summary>A frame's feeding begins: Feed (the flown craft), Others, then Lay.</summary>
        public void Begin() { all.Clear(); }
        readonly List<Group> all = new List<Group>();
        /// <summary>
        /// The flown craft's engines this frame: those that stand together as one, the others each a trail of their own; each goes
        /// on from where it was, or begins here.
        /// </summary>
        public void Feed(Vessel v, List<Jet> said, float pres)
        {
            if (Failed || !Load()) return;
            groups.Clear();
            foreach (var j in said) if (j.Active) Take(j);
            Gather(v.persistentId, v.altitude, pres);
        }
        /// <summary>
        /// (session 630, 2026-12-30; Tune.BodyOthers) The engines of every other craft that flies on by itself: a booster let go while it still burns, above all. Until then
        /// only the flown craft had a trail, while the game's own smoke was hidden for all of them, so a dropped booster's smoke stopped where it was dropped. Not those a standing window holds
        /// (holds), nor missiles (Tubes.cs).
        /// </summary>
        public void Others(List<Jet> said, CelestialBody body, Func<Vector3d, bool> holds)
        {
            if (Failed || Tune.BodyOthers < 0.5f || body == null || !body.atmosphere || !Load()) return;
            groups.Clear();
            foreach (var j in said)
            {
                if (j.Active || j.Id != 0 || j.Tail || j.Mdot <= 1e-3f || j.Kind == null) continue;
                // (one that has a trail keeps it down to a walk: a booster stands all but still at the top of its way)
                if (j.Vel.sqrMagnitude < Tune.BodyFrom * Tune.BodyFrom && !(j.Vel.sqrMagnitude > 9f && Has(j.Pos, body)) || holds(j.Pos)) continue;
                Take(j);
            }
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i];
                g.Alt = body.GetAltitude(g.At); g.Pres = (float)(body.GetPressure(g.Alt) * 1000.0); g.High = Exhaust.SootLeft(g.Pres);
                if (g.Pres >= Tune.BodyThin && all.Count < 12) all.Add(g);
            }
        }
        bool Has(Vector3d at, CelestialBody body)
        {
            double now = Planetarium.GetUniversalTime();
            foreach (var o in strands)
                if (o.Body == body && now - o.FedAt < 0.3 && now >= o.FedAt) { o.Frame(); if ((o.ToOff(at) - o.Last).magnitude < 4f + 0.1f * o.Going.magnitude) return true; }
            return false;
        }
        void Take(Jet j)
        {
            if (j.Tail || j.Mdot <= 1e-3f || j.Kind == null) return;
            // (jets side by side are one before their flames end; smoke as thick as a solid motor's shows them apart until then, a liquid engine's hardly shows at all)
            float rE = j.ExitRadius, beside = j.Kind.White > 0.01f ? 2.2f * rE + 0.3f : Mathf.Max(4f * rE + 0.5f, 0.35f * j.Kind.FlameLength * 2f * rE);
            int at = -1;
            for (int i = 0; i < groups.Count && at < 0; i++)
                if ((groups[i].At - j.Pos).magnitude < groups[i].Wide + beside) at = i;
            Join(at, j, rE);
        }
        void Gather(uint craft, double alt, float pres)
        {
            // (four at most: the two that stand nearest each other as one)
            while (groups.Count > 4)
            {
                int a = 0, b = 1;
                double best = double.MaxValue;
                for (int i = 0; i < groups.Count; i++)
                    for (int k = i + 1; k < groups.Count; k++) { double d = (groups[i].At - groups[k].At).sqrMagnitude; if (d < best) { best = d; a = i; b = k; } }
                var p = groups[a]; var q = groups[b];
                double m = p.M + q.M;
                p.Wide = Mathf.Max(p.Wide, (float)(q.At - p.At).magnitude + q.Wide);
                p.Sum += q.Sum; p.At = p.Sum / m; p.M = m; p.Soot += q.Soot; p.White += q.White; p.Water += q.Water; p.Heat += q.Heat; p.Ve += q.Ve; p.Area += q.Area; p.Dir += q.Dir;
                groups[a] = p; groups.RemoveAt(b);
            }
            if (groups.Count == 0) return;
            // (beside a solid motor's smoke a liquid engine's is nothing to be seen, and costs as much to draw)
            double most = 0.0;
            foreach (var g in groups) most = Math.Max(most, g.White * MecWhite + g.Soot * MecSoot);
            for (int i = groups.Count - 1; i >= 0 && groups.Count > 1; i--) if (groups[i].White * MecWhite + groups[i].Soot * MecSoot < 0.02 * most) groups.RemoveAt(i);
            float high = Exhaust.SootLeft(pres);
            foreach (var one in groups) { var g = one; g.Craft = craft; g.Alt = alt; g.Pres = pres; g.High = high; all.Add(g); }
        }
        /// <summary>What was fed is laid: each group of engines to the trail whose nozzle, gone on as it went, is nearest to it, the nearest pair first. (By craft, as until session 630, the
        /// trail of a booster let go was cut there, and the core's engine took it over.)</summary>
        public void Lay(CelestialBody body)
        {
            if (Failed || all.Count == 0 || body == null) return;
            double now = Planetarium.GetUniversalTime();
            foreach (var s in strands) s.Taken = false;
            while (all.Count > 0)
            {
                Strand to = null; int which = 0; float near = 0f;
                foreach (var o in strands)
                {
                    if (o.Taken || o.Body != body || now - o.FedAt > 0.3 || now < o.FedAt) continue;
                    o.Frame();
                    for (int i = 0; i < all.Count; i++)
                    {
                        var g = all[i];
                        float d = (o.ToOff(g.At) - o.Last - o.Going * (float)(now - o.FedAt)).magnitude;
                        if (d < 1.5f + 1.5f * g.Wide + 0.02f * o.Going.magnitude && (to == null || d < near)) { to = o; which = i; near = d; }
                    }
                }
                var one = all[which]; all.RemoveAt(which);
                Lay(body, to, one, now);
            }
        }

        void Join(int at, Jet j, float rE)
        {
            var g = at >= 0 ? groups[at] : new Group { Kind = j.Kind };
            double m = j.Mdot;
            if (at >= 0 && m > g.M) g.Kind = j.Kind;
            Vector3d old = at >= 0 ? g.At : j.Pos;
            g.Sum += j.Pos * m; g.M += m; g.At = g.Sum / g.M;
            g.Wide = Mathf.Max(g.Wide + (float)(g.At - old).magnitude, (float)(j.Pos - g.At).magnitude + rE);
            g.Soot += m * j.Kind.Soot; g.Ve += m * j.Ve; g.White += m * j.Kind.White; g.Water += m * j.Kind.Vapor; g.Heat += m * j.Kind.Heat;
            g.RhoE += (float)(m * j.Kind.SootHigh * Tune.SootHighMul);
            g.Area += rE * rE; g.Long = Mathf.Max(g.Long, j.Kind.FlameLength * 2f * rE); g.Vel = j.Vel; g.Dir += j.Dir * j.Mdot;
            if (at >= 0) groups[at] = g; else groups.Add(g);
        }

        void Lay(CelestialBody body, Strand s, Group g, double now)
        {
            float pres = g.Pres, high = g.High;
            if (s == null)
            {
                s = new Strand { Body = body, Lat = body.GetLatitude(g.At), Lon = body.GetLongitude(g.At), Alt = body.GetAltitude(g.At), Seed = 1000f * (++seeds % 97) };
                strands.Add(s);
                s.Frame();
            }
            s.Craft = g.Craft;
            Vector3 off = s.ToOff(g.At), way = s.In((Vector3d)g.Vel) - Window.Wind;
            float U = way.magnitude;
            way = U > 1f ? way / U : -s.In((Vector3d)g.Dir).normalized;
            float slow = Mathf.Max(U, 15f), m = (float)g.M, ve = (float)(g.Ve / g.M), rho = (float)Math.Max(body.GetDensity(pres * 0.001, body.GetTemperature(g.Alt)), 1e-6);
            // (a nozzle's gas leaves at some half an atmosphere: in thinner air it has flown out wider before it is its trail)
            float r0 = Mathf.Sqrt(Mathf.Max(g.Area, 1e-3f)), spread = Mathf.Max(g.Wide - r0, 0f);
            r0 = Mathf.Sqrt(r0 * r0 + 0.4f * spread * spread) * Mathf.Clamp(Mathf.Pow(5e4f / Mathf.Max(pres, 1f), 0.4f), 1f, 12f);
            // (its engines throw it the way their nozzles point, whichever way the craft goes: a rocket that leans into the wind leaves its smoke aside of its way)
            Vector3 thrown = way * U + s.In((Vector3d)g.Dir).normalized * ve;
            float fast = thrown.magnitude;
            thrown = fast > 1f ? thrown / fast : -way;
            float perM = 1f / slow, soot = Mathf.Lerp((float)g.Soot, g.RhoE, high);
            var kg = new Vector3(soot * perM, (float)g.White * perM, (float)g.Water * perM);
            float push = m * Mathf.Max(ve - U, 0.15f * ve) / slow / rho, lift = 9.81f * (float)g.Heat / slow / (rho * 288f) * 0.45f, told = SmokeFlight.FlameAt(g.At, 1.5f + 1.5f * g.Wide), flame = told > 0f ? told : g.Long * (1f + 0.3f * Mathf.Clamp01(U / 200f));
            var ns = s.Nodes;
            int n = ns.Count;
            bool gap = n > 0 && now - s.FedAt > 0.3;
            if (n < 2 || gap)
            {
                float dist = n > 0 ? ns[n - 1].Dist + (off - ns[n - 1].Off).magnitude : 0f;
                ns.Add(new Node { Off = off, Born = now, Gap = n > 0, Dist = dist });
                ns.Add(new Node { Off = off, Born = now, Dist = dist });
                n = ns.Count;
                Set(ns[n - 2], way, U, thrown, fast, r0, push, lift, flame, kg, (float)g.Heat * perM);
            }
            var head = ns[n - 1];
            var before = ns[n - 2];
            head.Off = off; head.Born = now;
            head.Dist = before.Dist + (off - before.Off).magnitude;
            Set(head, way, U, thrown, fast, r0, push, lift, flame, kg, (float)g.Heat * perM);
            float step = Mathf.Max(1.5f, 1.5f * r0);
            if ((off - before.Off).sqrMagnitude >= step * step)
            {
                var next = new Node { Off = off, Born = now, Dist = head.Dist };
                Set(next, way, U, thrown, fast, r0, push, lift, flame, kg, (float)g.Heat * perM);
                ns.Add(next);
            }
            s.Last = off; s.Going = s.In((Vector3d)g.Vel); s.FedAt = now; s.Taken = true;
            // (its engines' flame, as the windows' and the scene's lights reckon it)
            float rE = Mathf.Sqrt(Mathf.Max(g.Area, 1e-3f));
            Color col;
            float cd = SceneLights.Candela(g.Kind, rE, g.Long, out col);
            s.Candela = cd * Tune.BodyGlow; s.FireColour = cd > 0f ? col / cd : Color.black; s.FireLong = flame; s.FireAt = off + s.In((Vector3d)g.Dir).normalized * (0.4f * flame);
        }

        static void Set(Node n, Vector3 way, float U, Vector3 thrown, float fast, float r0, float push, float lift, float flame, Vector3 kg, float heat)
        {
            n.Way = way; n.Speed = U; n.Thrown = thrown; n.Fast = fast; n.R0 = r0; n.Push = push; n.Lift = lift; n.Flame = flame; n.Kg = kg; n.HeatKg = heat; n.WetAt = -1.0; n.XSet = false;
        }

        /// <summary>Once a frame: the oldest nodes dropped, straight stretches kept with fewer.</summary>
        public void Step(float life)
        {
            if (strands.Count == 0) return;
            double now = Planetarium.GetUniversalTime();
            var world = FlightGlobals.currentMainBody;
            for (int t = strands.Count - 1; t >= 0; t--)
            {
                var s = strands[t];
                var ns = s.Nodes;
                int drop = 0;
                while (drop < ns.Count && now - ns[drop].Born > life) drop++;
                if (drop > 0) ns.RemoveRange(0, drop);
                if (s.Body != world || ns.Count < 2 && now - s.FedAt > 0.3 || now < s.FedAt - 1.0) { strands.RemoveAt(t); continue; }
                if (now - s.ThinnedAt > (Tune.BodyHold > 0.5f ? 0.12 : 0.5)) { s.ThinnedAt = now; Thin(ns, now, GroundUnder(s) - (float)s.Alt); }
            }
            // (staging may leave many: the oldest go first)
            while (strands.Count > 24) strands.RemoveAt(0);
        }

        /// <summary>
        /// Fewer nodes, some eight times a second (each half second until session 614, those a second old and more: a fast craft lays a hundred in that): one goes if the trail between its neighbours is as they say without it: its place within a thirtieth of its radius,
        /// its smoke, push, warmth and age within a twentieth, and those two no more than a third of their age apart (its radius goes by the cube root of that) nor
        /// more than some hundreds of metres in height, where the light changes. What was dropped before between two nodes is kept count of in the first of them (Slack,
        /// Loose), so that the errors never add up past those bounds. (By a rule that looked only at how many radii apart they stood, a climb had 560 nodes seventeen
        /// kilometres up, each worked out every frame, for ten pieces drawn: 1.8 ms.)
        /// </summary>
        static void Thin(List<Node> ns, double now, float ground)
        {
            int kept = 1;
            for (int i = 1; i < ns.Count; i++)
            {
                var b = ns[i];
                bool goes = false;
                if (i < ns.Count - 3 && !b.Gap && !ns[i + 1].Gap && now - b.Born > (Tune.BodyHold > 0.5f ? 0.25 : 1.0))
                {
                    var a = ns[kept - 1]; var c = ns[i + 1];
                    float jet, age = (float)(now - b.Born), r = Width(b, age, out jet);
                    Vector3 ac = c.Off - a.Off;
                    float l = ac.magnitude;
                    if (l > 1e-3f && (l < 3f * r || c.Born - a.Born < 0.33 * (now - c.Born) && l < 60f * r && Mathf.Abs(ac.y) < 300f + 0.1f * Mathf.Max(b.Off.y - ground, 0f)))
                    {
                        float f = Vector3.Dot(b.Off - a.Off, ac) / (l * l);
                        float off = Mathf.Max(a.Slack, b.Slack) + (b.Off - a.Off - f * ac).magnitude + (b.Thrown - Vector3.Lerp(a.Thrown, c.Thrown, f)).magnitude * Run(b, age, jet);
                        float loose = Mathf.Max(a.Loose, b.Loose) + Mathf.Max((b.Kg - Vector3.Lerp(a.Kg, c.Kg, f)).magnitude / Mathf.Max(b.Kg.magnitude, 1e-3f),
                            Mathf.Max(Mathf.Abs(b.Push - Mathf.Lerp(a.Push, c.Push, f)) / Mathf.Max(b.Push, 1e-3f), Mathf.Max(Mathf.Abs(b.Lift - Mathf.Lerp(a.Lift, c.Lift, f)) / Mathf.Max(b.Lift, 1e-3f),
                            (float)(Math.Abs(b.Born - (a.Born + (c.Born - a.Born) * f)) / Math.Max(now - b.Born, 1.0)))));
                        goes = off < 0.033f * r && loose < 0.05f;
                        if (goes) { a.Slack = off; a.Loose = loose; }
                    }
                }
                if (!goes) ns[kept++] = b;
            }
            if (kept < ns.Count) ns.RemoveRange(kept, ns.Count - kept);
        }

        // ---------------------------------------------------------------- where the windows have it

        struct Box { public Vector3d O, Ex, Ey, Ez; public Vector3 Size; public float Weight, Top; }
        readonly List<Box> boxes = new List<Box>();
        /// <summary>The windows of simulated air that hold this trail's smoke themselves (the standing one, and the follower where there is one): not drawn twice there.</summary>
        public void SetBoxes(List<Window> held)
        {
            boxes.Clear();
            foreach (var w in held)
            {
                if (w == null || w.Asleep) continue;
                float weight = w.Presence * Mathf.Clamp01(w.Light.Fade);
                if (weight <= 0.01f) continue;
                Vector3d o = w.WinToWorld(Vector3.zero);
                boxes.Add(new Box { O = o, Ex = w.WinToWorld(Vector3.right) - o, Ey = w.WinToWorld(Vector3.up) - o, Ez = w.WinToWorld(Vector3.forward) - o, Size = w.Size, Weight = weight, Top = w.Size.y * (1f - 0.28f * Lowered(w)) });
            }
        }
        /// <summary>
        /// ((session 615) Where a trail pours into a window its smoke is new there, thin at first and lit through: seen where the trail before it was giving way, a pale
        /// square stood on the column. So the trail is whole down to the end of that stretch and gives way under it, where the window's own column stands as thick as it.)
        /// </summary>
        static float Lowered(Window w)
        {
            float since = Mathf.Abs((float)(Planetarium.GetUniversalTime() - w.PouredAt));
            w.Poured = Mathf.MoveTowards(w.Poured, since < 3f ? 1f : 0f, (since < 3f ? 2.5f : 0.5f) * Time.deltaTime);
            return w.Poured * w.Poured * (3f - 2f * w.Poured);
        }
        /// <summary>How much of it is drawn at a place: all outside those windows, coming in over the last metres under their tops.</summary>
        float Shown(Vector3d p)
        {
            float shown = 1f;
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                // (most of a climb's trail is over them all: its height first)
                double dx = p.x - b.O.x, dy = p.y - b.O.y, dz = p.z - b.O.z;
                float y = (float)(dx * b.Ey.x + dy * b.Ey.y + dz * b.Ey.z);
                if (y >= b.Top || y <= -1f) continue;
                float x = (float)(dx * b.Ex.x + dy * b.Ex.y + dz * b.Ex.z), z = (float)(dx * b.Ez.x + dy * b.Ez.y + dz * b.Ez.z), ramp = 0.28f * b.Size.y;
                float side = Mathf.Min(Mathf.Min(x, b.Size.x - x), Mathf.Min(z, b.Size.z - z)), cover = Mathf.Clamp01((b.Top - y) / ramp) * Mathf.Clamp01(side / (0.08f * ramp) + 1f) * (y > -1f ? 1f : 0f);
                shown *= 1f - b.Weight * cover * cover * (3f - 2f * cover);
            }
            return shown;
        }

        /// <summary>
        /// (session 615, Tune.TrailPours) What of the trails comes down through the top of the window that stands on the ground under them and holds their smoke itself:
        /// laid into it there, as wide, as fast, as warm and as thick as the trail has it, where the trail's own picture gives way to the window's. A heavy
        /// rocket goes up slowly, and what its boosters throw down goes on to the ground at a hundred metres a second from two and three hundred metres up: until
        /// 2026-12-28 the window heard no more of it once the trail was a body of its own, the launch cloud stopped growing, and the column over it ran down into nothing.
        /// </summary>
        public void Pour(Window w)
        {
            double now = Planetarium.GetUniversalTime();
            float under = w.Size.y - 2f * w.Sim.H, len = Mathf.Max(0.28f * w.Size.y - 2f * w.Sim.H, 3f * w.Sim.H);
            foreach (var s in strands)
            {
                if (s.Body != w.Body || s.Nodes.Count < 2) continue;
                s.Frame();
                var ns = s.Nodes;
                Node up = null; Vector3 upAt = Vector3.zero;
                for (int i = ns.Count - 1; i >= 0; i--)
                {
                    var n = ns[i];
                    float age = (float)(now - n.Born);
                    if (age > 8f) break;
                    if (n.StoodAt < 0.0) { up = null; continue; }
                    Vector3 off = n.OffAt + (n.Known ? n.OffGo * Mathf.Clamp((float)(now - n.StoodAt), 0f, 0.2f) : Vector3.zero);
                    Vector3 at = w.ToWin(s.O + (Vector3d)s.Out(off));
                    if (up != null && upAt.y >= under && at.y < under)
                    {
                        // (the smoke between these two goes through it now)
                        float f = Mathf.Clamp01((upAt.y - under) / Mathf.Max(upAt.y - at.y, 1e-3f)), r = Mathf.Lerp(up.RAt, n.RAt, f), push = Mathf.Lerp(up.Push, n.Push, f), U = Mathf.Max(Mathf.Lerp(up.Speed, n.Speed, f), 15f);
                        float V = push / (Mathf.PI * r * r);
                        if (V > 6f)
                        {
                            // (so many metres of the way it was laid along to a metre of the column now, for its newer end runs after its older; and what that holds, by the kilogram of the gas there)
                            float rho = w.Sim.RhoAmb, per = U / (U + V) / (Mathf.PI * r * r), warm = Mathf.Clamp(Mathf.Lerp(up.HeatKg, n.HeatKg, f) * per / rho, 0f, 1500f);
                            rho *= w.Sim.TAmb / (w.Sim.TAmb + warm);
                            w.PourIn(Vector3.Lerp(upAt, at, f), w.DirToWin(s.Out(Vector3.Lerp(up.Thrown, n.Thrown, f)).normalized), r, V, len, warm, rho, Vector3.Lerp(up.Kg, n.Kg, f) * (per / rho));
                        }
                        break;
                    }
                    if (n.Gap) up = null; else { up = n; upAt = at; }
                }
            }
        }

        // ---------------------------------------------------------------- the picture
        const int PieceW = 15, RowW = 2048, ShadowTile = 64, ListW = 1024;
        static int Tile { get { return Tune.BodyTile > 48f ? 64 : 32; } }         // (pixels: near by, a trail's pieces lie under every tile of the picture, whatever its size)
        float[] pieceBuf = new float[0], rowBuf = new float[0], tileBuf = new float[0], listBuf = new float[0], shadowBuf = new float[0];
        byte[] pieceBytes, tileBytes, listBytes, shadowBytes;
        Texture2D pieceTex, alongTex, softTex, tileTex, listTex, shadowTex;
        RenderTexture rowTex;
        float[] alongBuf = new float[0];
        byte[] alongBytes;
        List<int>[] tileLists, shadowLists;
        int nPiece, nRows;
        Vector3 sunDir;
        Vector4 glow, glowC;
        float shadowSin, shadowThrough;
        bool shadowsNow;
        Vector3 upGlow, upWay;                                      // the light its flame throws on the ground under it (cd/m2), and the way up
        float upHere, upHigh;                                       // how high over the ground the camera is, and the flame
        float reach;                                                // how far out of its middle line anything of it can be, radii

        /// <summary>(session 614) How far off over how thick the trail in view is where that is most, of what hides two fifths and more of what is behind it: how fine its face is seen (Flight.FineLines).</summary>
        public float Fine;
        /// <summary>The trails as this camera sees them, for a picture of w by h, handed to the card. False if none of it is in view.</summary>
        public bool Prepare(Camera cam, int w, int h, float life)
        {
            nPiece = 0; Pieces = Entries = Most = 0; Fine = 0f; wholes = 0;
            if (strands.Count == 0 || !Load()) return false;
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            double now = Planetarium.GetUniversalTime();
            var ct = cam.transform;
            Vector3d camW = ct.position;
            Vector3 F = ct.forward, Rt = ct.right, U = ct.up;
            float tanHalf = Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad), aspect = (float)w / h, pixel = 2f * tanHalf / h;
            Vector3d sunPos = Planetarium.fetch.Sun.position;
            sunDir = (Vector3)(sunPos - camW).normalized;
            shadowSin = Vector3.Dot(sunDir, (Vector3)FlightGlobals.getUpAxis(camW));
            shadowThrough = Overhead.At(FlightGlobals.currentMainBody, camW, sunPos).Sun;
            shadowsNow = Tune.TubeShadow > 0.5f && VolumetricExplosions.Settings.Shadows;
            reach = 1f + 0.86f + 1.2f * (Tune.BodyWander * 1.42f + Tune.BodySwell) + 0.1f;                // (0.85: bodyfn.glsl's LIMIT)
            glow = glowC = Vector4.zero;
            float brightest = 0f;
            pts.Clear(); pieces.Clear();
            nRows = strands.Count;
            if (alongBuf.Length != 4 * RowW * nRows) alongBuf = new float[4 * RowW * nRows];
            for (int q = 0; q < strands.Count; q++)
            {
                var s = strands[q];
                s.Frame();
                if (s.Nodes.Count < 2) { s.Seen.Clear(); continue; }
                long mark = System.Diagnostics.Stopwatch.GetTimestamp();
                // (its newest end goes with the nozzles, which are drawn carried on from their last physics step)
                Node end = s.Nodes[s.Nodes.Count - 1];
                s.EndAt = end.Off; s.EndDist = end.Dist;
                Vector3 on = now - s.FedAt < 0.05f + 2.5f * Time.deltaTime ? s.Going * VolumetricExplosions.Riders.Since : Vector3.zero;
                end.Off += on; end.Dist += on.magnitude;
                Place(s, now, life, camW, sunPos, pixel);
                Part(0, ref mark);
                // (the flame that lights it: the brightest of those that burn, as bright as the night's opened camera has it)
                if (now - s.FedAt < 0.3 && s.Candela > 0f)
                {
                    Vector3 at = (Vector3)(s.O - camW) + s.Out(s.FireAt + on);
                    float open = Window.NightOpen((float)Vector3d.Dot((sunPos - camW).normalized, s.Ey)), cd = s.Candela * open;
                    if (cd > brightest) { brightest = cd; glow = new Vector4(at.x, at.y, at.z, cd); glowC = new Vector4(s.FireColour.r, s.FireColour.g, s.FireColour.b, s.FireLong); }
                }
            }
            if (Tune.BodyJoin > 0.5f && strands.Count > 1) Together();
            long mark1 = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int q = 0; q < strands.Count; q++)
            {
                var s = strands[q];
                if (s.Nodes.Count < 2) continue;
                Points(s, q, now);
                Node end = s.Nodes[s.Nodes.Count - 1];
                end.Off = s.EndAt; end.Dist = s.EndDist;
            }
            Part(1, ref mark1);
            GroundSeen(camW);
            // (the ground its flame lights sends some of that light back up at the trail: by day nothing beside the sun's, by night most of what a trail near the ground has)
            upGlow = Vector3.zero;
            if (glow.w > 0f)
            {
                Vector3 up = (Vector3)FlightGlobals.getUpAxis(camW);
                upHere = (float)(FlightGlobals.currentMainBody.GetAltitude(camW) - groundHere); upWay = up;
                upHigh = Mathf.Max(Vector3.Dot(new Vector3(glow.x, glow.y, glow.z), up) + upHere, 12f);
                Vector3 ground = !FlightGlobals.currentMainBody.ocean && Tune.LooseGround > 0.5f && SmokeFlight.HostGround.x > 0f ? SmokeFlight.HostGround : Grass;
                upGlow = Vector3.Scale(ground, new Vector3(glowC.x, glowC.y, glowC.z)) * (glow.w / (Mathf.PI * upHigh * upHigh));
            }
            int rowFrom = 0;
            long mark2 = System.Diagnostics.Stopwatch.GetTimestamp();
            while (rowFrom < pts.Count)
            {
                int to = rowFrom;
                while (to + 1 < pts.Count && pts[to + 1].Far >= 0f) to++;
                Cut(rowFrom, to, pixel, F, Rt, U, tanHalf, aspect, w, h, camW);
                rowFrom = to + 1;
            }
            Part(2, ref mark2);
            if (pieces.Count == 0) return false;
            pieces.Sort((x, y) => x.Key.CompareTo(y.Key));
            if (pieces.Count > 2048) pieces.RemoveRange(2048, pieces.Count - 2048);
            nPiece = pieces.Count;
            Write();
            Bin(w, h);
            Part(3, ref mark2);
            Send();
            Part(4, ref mark2);
            Pieces = nPiece;
            PrepMs = Mathf.Lerp(PrepMs, (float)((System.Diagnostics.Stopwatch.GetTimestamp() - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency), 0.05f);
            return true;
        }

        // ---------------------------------------------------------------- those that have grown into one another
        readonly List<Strand> kin = new List<Strand>();
        /// <summary>
        /// (session 630, 2026-12-30; Tune.BodyJoin) Two boosters' trails laid a few metres apart are one column as soon as each is as wide as that: their push added (the cube of a wake's width goes
        /// by it), their smoke too, about the middle between them. Drawn each to its end they stood through one another as two smooth tubes, with a straight line down the front where they met.
        /// The oldest trail takes the others in: each of its places looks up where they were laid in the same moment, and theirs draw in to it and are gone inside it.
        /// </summary>
        void Together()
        {
            foreach (var s in strands) s.Taken = false;             // (here: it has gone into another)
            for (int a = 0; a < strands.Count; a++)
            {
                var host = strands[a];
                if (host.Taken || host.Seen.Count < 2) continue;
                kin.Clear();
                for (int b = a + 1; b < strands.Count; b++)
                {
                    var g = strands[b];
                    if (g.Taken || g.Seen.Count < 2 || g.Seen[0].Born > host.Seen[host.Seen.Count - 1].Born || host.Seen[0].Born > g.Seen[g.Seen.Count - 1].Born) continue;
                    int at = 0;
                    bool meets = false;
                    for (int i = 0; i < g.Seen.Count && !meets; i++) { var n = g.Seen[i]; Held h; if (At(host, n.Born, ref at, false, out h)) meets = Joined(h.P - n.P, h.R + n.R) > 0f; }
                    if (meets) { kin.Add(g); g.Taken = true; }
                }
                if (kin.Count == 0) continue;
                foreach (var n in host.Seen) { n.JP = n.P; n.JR = n.R; n.JK = n.K; n.JSoot = n.SootNow; n.JMotor = n.MotorNow; }
                for (int k = 0; k < kin.Count; k++) kin[k].Turn = 0;
                for (int i = 0; i < host.Seen.Count; i++)
                {
                    var n = host.Seen[i];
                    float own = n.K * n.R * n.R, all_ = own, cube = n.R * n.R * n.R, soot = own * n.SootNow, motor = own * n.MotorNow;
                    Vector3 aside = Vector3.zero;
                    for (int k = 0; k < kin.Count; k++)
                    {
                        Held g;
                        if (!At(kin[k], n.Born, ref kin[k].Turn, false, out g)) continue;
                        float m = Joined(g.P - n.P, g.R + n.R), e = m * g.K * g.R * g.R;
                        if (m <= 0f) continue;
                        aside += e * (g.P - n.P); all_ += e; cube += m * g.R * g.R * g.R; soot += e * g.Soot; motor += e * g.Motor;
                    }
                    if (all_ <= own || all_ <= 0f) continue;
                    n.JP = n.P + aside / all_; n.JR = Mathf.Pow(cube, 1f / 3f); n.JK = all_ / (n.JR * n.JR); n.JSoot = soot / all_; n.JMotor = motor / all_;
                }
                for (int k = 0; k < kin.Count; k++)
                {
                    int at = 0;
                    foreach (var n in kin[k].Seen)
                    {
                        Held was, now_;
                        int from = at;
                        if (!At(host, n.Born, ref at, false, out was) || !At(host, n.Born, ref from, true, out now_)) continue;
                        float m = Joined(was.P - n.P, was.R + n.R);
                        if (m <= 0f) continue;
                        float thick = n.K * n.R * n.R * (1f - m);
                        n.P = Vector3.Lerp(n.P, now_.P, m); n.R = Mathf.Lerp(n.R, 0.8f * now_.R, m);
                        n.K = m > 0.995f ? 0f : thick / (n.R * n.R);
                    }
                }
                foreach (var n in host.Seen) { n.P = n.JP; n.R = n.JR; n.K = n.JK; n.SootNow = n.JSoot; n.MotorNow = n.JMotor; }
            }
        }
        /// <summary>How far two columns so far apart, so wide together, have become one: they touch (0), and by the time they are two and a half times as wide as that nobody could tell them apart (1).</summary>
        static float Joined(Vector3 apart, float wide)
        {
            float d = apart.magnitude, m = d < 0.01f ? 1f : Mathf.Clamp01((wide / d - 1f) / 1.5f);
            return m * m * (3f - 2f * m);
        }
        struct Held { public Vector3 P; public float R, K, Soot, Motor; }
        /// <summary>A trail as it is now where it was laid at that time (i: where the last time asked for lay; the times asked for go up). joined: with those that went into it.</summary>
        static bool At(Strand s, double born, ref int i, bool joined, out Held h)
        {
            h = new Held();
            var ns = s.Seen;
            while (i + 2 < ns.Count && ns[i + 1].Born <= born) i++;
            var a = ns[i]; var b = ns[i + 1];
            if (born < a.Born - 0.05 || born > b.Born + 0.05 || b.Gap) return false;
            float f = b.Born > a.Born ? Mathf.Clamp01((float)((born - a.Born) / (b.Born - a.Born))) : 1f;
            if (joined) { h.P = Vector3.Lerp(a.JP, b.JP, f); h.R = Mathf.Lerp(a.JR, b.JR, f); return true; }
            h.P = Vector3.Lerp(a.P, b.P, f); h.R = Mathf.Lerp(a.R, b.R, f); h.K = Mathf.Lerp(a.K, b.K, f); h.Soot = Mathf.Lerp(a.SootNow, b.SootNow, f); h.Motor = Mathf.Lerp(a.MotorNow, b.MotorNow, f);
            return true;
        }

        /// <summary>Each node where it is now, as wide and as thick, and its light.</summary>
        void Place(Strand s, double now, float life, Vector3d camW, Vector3d sunPos, float pixel)
        {
            var ns = s.Nodes;
            int fresh = 12, used = 0;
            s.Seen.Clear();
            for (int i = 0; i < ns.Count; i++)
            {
                var n = ns[i];
                // (along the flame the smoke is laid out in a fiftieth of a second, from one node to the next: some places between them, or it would come out of the flame in a straight line)
                if (i > 0 && !n.Gap)
                {
                    var o = ns[i - 1];
                    float core = Core(n) / Mathf.Max(n.Fast, 50f), young = Mathf.Max((float)(now - n.Born), 0f), old = (float)(now - o.Born), to = Mathf.Min(old, 4f * core);
                    if (young < 3f * core && to - young > 0.4f * core)
                    {
                        int m = Mathf.Min(Mathf.CeilToInt((to - young) / (0.3f * core)), 14);
                        for (int k = old > to ? m : m - 1; k > 0; k--)
                        {
                            float age = young + (to - young) * k / m, f = (age - young) / Mathf.Max(old - young, 1e-6f);
                            if (used >= s.Between.Count) s.Between.Add(new Node());
                            var b = s.Between[used++];
                            Set(b, n.Way, n.Speed, n.Thrown, n.Fast, n.R0, n.Push, n.Lift, n.Flame, n.Kg, n.HeatKg);
                            b.Off = Vector3.Lerp(n.Off, o.Off, f); b.Born = now - age; b.Dist = Mathf.Lerp(n.Dist, o.Dist, f); b.Gap = false;
                            b.Cond = o.Cond; b.WetAt = now; b.LitAt = now; b.SunE = o.SunE; b.Sky = o.Sky; b.Gnd = o.Gnd; b.Up = o.Up;
                            Stand(s, b, now, life, camW, sunPos, pixel, ref fresh);
                            s.Seen.Add(b);
                        }
                    }
                }
                Stand(s, n, now, life, camW, sunPos, pixel, ref fresh);
                s.Seen.Add(n);
            }
        }
        void Stand(Strand s, Node n, double now, float life, Vector3d camW, Vector3d sunPos, float pixel, ref int fresh)
        {
            const float humid = 0.65f;                              // (as the windows' air: Window.Humidity)
            float age = Mathf.Max((float)(now - n.Born), 0f), on = (float)(now - n.StoodAt), r, run, held;
            Vector3 off;
            // ((session 614) a second old it goes all but straight on from frame to frame, within two centimetres: worked out whole in every fourth, each node in one of its own, and carried on
            // between them)
            bool whole = age < 1f || !n.Known || !(on >= 0f && on < 0.15f) || (++n.Beat & 3) == 0 || Tune.BodyHold < 0.5f;
            if (whole)
            {
                wholes++;
                float jet;
                r = Width(n, age, out jet); run = Run(n, age, jet);
                off = n.Off + n.Thrown * run + Window.Carried(age) + Shear((float)s.Alt + n.Off.y - GroundUnder(s)) * age;
                // (warm smoke that hangs level rises, as far as its warmth has widened it over what the push did, over a line of warm air's angle)
                float level = Mathf.Sqrt(Mathf.Max(1f - n.Way.y * n.Way.y, 0f));
                off.y += level * Mathf.Max(r - Mathf.Sqrt(jet * jet + 2f * Tune.BodyEddy * age), 0f) * 1.8f;
            }
            else { off = n.OffAt + n.OffGo * on; r = n.RAt + n.RGo * on; run = n.RanAt + n.RanGo * on; }
            n.Ran = run;
            Vector3d rel = s.O - camW;
            Vector3d at = new Vector3d(rel.x + s.Ex.x * off.x + s.Ey.x * off.y + s.Ez.x * off.z, rel.y + s.Ex.y * off.x + s.Ey.y * off.y + s.Ez.y * off.z, rel.z + s.Ex.z * off.x + s.Ey.z * off.y + s.Ez.z * off.z);
            n.P = (Vector3)at;
            at.x += camW.x; at.y += camW.y; at.z += camW.z;
            if (whole)
            {
                if (n.WetAt < 0.0 || now - n.WetAt > Mathf.Clamp(0.25f * age, 0.04f, 0.7f)) { n.Cond = Tubes.Condensed(s.Body, at, n.Kg.z, n.HeatKg, 0.6f * r, age, humid); n.WetAt = now; }
                float gone = Mathf.Clamp01((life - age) / (0.35f * life)), sootExt = MecSoot * n.Kg.x, ext = sootExt + MecWhite * n.Kg.y + Tubes.WaterMec(n.Cond, n.Kg.x) * n.Cond;
                gone = gone * gone * (3f - 2f * gone);
                held = ext * gone;
                n.Soot = ext > 0f ? sootExt / ext : 0f;
                n.Motor = ext - sootExt > 1e-9f ? Mathf.Clamp01(MecWhite * n.Kg.y / (ext - sootExt)) : 0f;
                n.Bare = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f * n.Flame, Mathf.Max(1.1f * n.Flame, 1f), n.Speed * age + run));
                // (how fast it goes on, from the last time: not where it had jumped, as with a new wind)
                if (on > 0.002f)
                {
                    float per = 1f / on;
                    n.Known = n.StoodAt >= 0.0 && on < 0.5f && (off - n.OffAt).sqrMagnitude < 22500f * on * on;
                    if (n.Known) { n.OffGo = (off - n.OffAt) * per; n.RGo = (r - n.RAt) * per; n.RanGo = (run - n.RanAt) * per; n.HeldGo = (held - n.HeldAt) * per; }
                    n.OffAt = off; n.RAt = r; n.RanAt = run; n.HeldAt = held; n.StoodAt = now;
                }
            }
            else held = Mathf.Max(n.HeldAt + n.HeldGo * on, 0f);
            n.Back = (n.Speed * age + run) / Mathf.Max(r, 0.05f);
            // (no thinner than a pixel and a half: a trail far off drawn as wide as that and as much thinner)
            float wide = Mathf.Max(r, 0.7f * pixel * n.P.magnitude);
            n.R = wide;
            n.Shows = n.Bare * Shown(at);
            n.K = n.Shows > 0.004f ? held / (Mathf.PI * wide * wide * 1.1f) : 0f;
            n.SootNow = n.Soot; n.MotorNow = n.Motor;
            if (!whole) return;
            // (thin smoke has no sharp face, nor has old: the air's own eddies have been at it)
            float thin = 1f - Mathf.Clamp01(2f * n.R * n.K / 3f);
            n.Soft = Mathf.Lerp(Mathf.Lerp(Tune.BodySoft, Tune.BodySoftOld, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(40f, 260f, age))), 0.35f, thin * thin);
            if (n.LitAt < 0.0) Light(s, n, at, sunPos, now);
            // (the newest oftener: what the sun does over a rocket that comes out of a cloud is known some frames late)
            else if (fresh > 0 && now - n.LitAt > (age < 3f ? 0.35 : 2.0)) { Light(s, n, at, sunPos, now); fresh--; }
        }

        static float GroundUnder(Strand s)
        {
            if (float.IsNaN(s.GroundY)) s.GroundY = (float)Math.Max(s.Body.TerrainAltitude(s.Lat, s.Lon, !s.Body.ocean), 0.0);
            return s.GroundY;
        }

        /// <summary>The light where a node is (as the tubes' and the windows' at its height).</summary>
        static void Light(Strand s, Node n, Vector3d world, Vector3d sunPos, double now)
        {
            Vector3d up = world - s.Body.position;
            double rad = up.magnitude;
            up /= Math.Max(rad, 1.0);
            float pres = (float)Math.Max(s.Body.GetPressure(rad - s.Body.Radius) * 1000.0, 50.0), sinEl = (float)Vector3d.Dot((sunPos - world).normalized, up);
            Vector3 sunE, zen, hor, far;
            Overhead.Shade under = Overhead.At(s.Body, world, sunPos);
            Window.SunAndSky(sinEl, pres, under, out sunE, out zen, out hor, out far, s.Body);
            n.SunE = sunE; n.Sky = hor + (zen - hor) / 1.42f;
            Vector3 onGround = sunE * Mathf.Max(sinEl, 0f) + Mathf.PI * hor + (2f * Mathf.PI / 2.42f) * (zen - hor);
            Vector3 albedo = !s.Body.ocean && Tune.LooseGround > 0.5f && SmokeFlight.HostGround.x > 0f ? SmokeFlight.HostGround : Grass;
            n.Gnd = Window.FromBelow(under, Vector3.Scale(albedo, onGround) / Mathf.PI);
            n.Up = (Vector3)up;
            n.LitAt = now;
        }

        // (a rounded end: how far out over its last node, and how wide there, of its radius)
        static readonly float[] CapOut = { 0.40f, 0.72f, 0.93f }, CapWide = { 0.917f, 0.694f, 0.368f };

        /// <summary>A strand's nodes as points for the picture, its rounded ends with them, and its row of the table along it.</summary>
        void Points(Strand s, int row, double now)
        {
            var ns = s.Seen;
            Vector3 ex = (Vector3)s.Ex, ey = (Vector3)s.Ey, ez = (Vector3)s.Ez;
            // (fed within its last few frames. For three tenths of a second, as it was at first, a column whose engines had just been blown up stood there cut off
            // level. And what ends, ends in a tip: the last of it was thrown with less and less behind it)
            float quiet = (float)(now - s.FedAt), tip;
            bool fed = quiet < 0.05f + 2.5f * Time.deltaTime;
            tip = fed ? 0f : Mathf.SmoothStep(0f, 1f, quiet / 0.4f);
            Vector3 tipAt = ns[ns.Count - 1].P;
            int first = pts.Count;
            for (int i = 0; i < ns.Count; i++)
            {
                var n = ns[i];
                bool begins = i == 0 || n.Gap, ends = i == ns.Count - 1 || ns[i + 1].Gap;
                Vector3 t = Vector3.zero;
                if (!begins) t += (n.P - ns[i - 1].P).normalized;
                if (!ends) t += (ns[i + 1].P - n.P).normalized;
                t = t.sqrMagnitude > 1e-8f ? t.normalized : s.Out(n.Way);
                // (the way across it, carried along the trail from node to node and kept by each, so that nothing turns about it)
                Vector3 x = n.XSet ? s.Out(n.X) : i > 0 ? s.Out(ns[i - 1].X) : ez;
                x -= Vector3.Dot(x, t) * t;
                if (x.sqrMagnitude < 0.01f) { x = Vector3.Cross(t, Mathf.Abs(Vector3.Dot(t, ex)) < 0.9f ? ex : ey); }
                x.Normalize();
                n.X = new Vector3(Vector3.Dot(x, ex), Vector3.Dot(x, ey), Vector3.Dot(x, ez));
                n.XSet = true;
                // (stretched, by the wind or as it runs back: as much less of it a metre)
                float k = n.K;
                if (!begins) { float laid = n.Dist - ns[i - 1].Dist, is_ = (n.P - ns[i - 1].P).magnitude; if (laid > 0.2f && is_ > laid) k *= laid / is_; }
                float wide = n.R;
                if (tip > 0f) { float back = (n.P - tipAt).magnitude / Mathf.Max(2.8f * n.R, 1e-3f); if (back < 1f) wide *= 1f - 0.45f * tip * (1f - back) * (1f - back); }
                var p = new Point { P = n.P, Air = n.Off + n.Thrown * (n.Ran * Tune.BodyStand) + new Vector3(0f, s.Seed, 0f), X = x, SunE = n.SunE * Tune.BodyBright, Sky = n.Sky * Tune.BodyBright, Gnd = Vector3.Lerp((0.2126f * n.Gnd.x + 0.7152f * n.Gnd.y + 0.0722f * n.Gnd.z) * Vector3.one, n.Gnd, Tune.BodyGrass) * Tune.BodyBright, Up = n.Up, N = t, R = wide, K = k, Shows = n.Shows, Soot = n.SootNow, Motor = n.MotorNow, Ripe = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 70f, (float)(now - n.Born))), Soft = n.Soft, Back = n.Back, Dist = n.Dist + s.Seed, Far = begins ? -1f : 0f };
                bool head = ends && i == ns.Count - 1 && fed;
                if (begins && !ends && pts.Count >= 0) Cap(p, -1f, s, true);
                p.Far = begins && !ends ? 0f : p.Far;
                pts.Add(p);
                if (ends && !begins && !head) Cap(p, 1f, s, false);
            }
            // ---- how many radii back from its newest end each stands
            int last = pts.Count - 1;
            float turn = 0f;
            for (int i = last; i >= first; i--)
            {
                ref Point p = ref pts[i];
                if (i < last) { ref Point o = ref pts[i + 1]; turn += o.Far < 0f ? 8f : 2f * (o.P - p.P).magnitude / Mathf.Max(o.R + p.R, 1e-3f); }
                p.Turn = turn;
            }
            float per = Mathf.Min(3f, (RowW - 1) / Mathf.Max(turn, 1f));
            for (int i = first; i <= last; i++) { ref Point p = ref pts[i]; p.Turn = p.Turn * per + 4096f * row; }
            // ---- the table along it, its middle's wandering and its swelling, each some lumps long, by where it was laid: what the card works it out from (bodyrow.comp)
            int col = 0;
            for (int at = last; col < RowW; at--)
            {
                ref Point a = ref pts[at]; ref Point b = ref pts[at > first ? at - 1 : at];
                float ta = a.Turn - 4096f * row, tb = b.Turn - 4096f * row, over = tb > ta ? 1f / (tb - ta) : 0f, dR = b.R - a.R, dBack = b.Back - a.Back, dDist = b.Dist - a.Dist, dRipe = b.Ripe - a.Ripe;
                int to = at > first ? Mathf.Min((int)tb + 1, RowW) : RowW, o = 4 * (row * RowW + col);
                for (; col < to; col++, o += 4)
                {
                    float f = (col - ta) * over;
                    f = f < 0f ? 0f : f > 1f ? 1f : f;
                    float R = a.R + dR * f;
                    alongBuf[o] = R > 0.05f ? R : 0.05f; alongBuf[o + 1] = a.Back + dBack * f; alongBuf[o + 2] = a.Dist + dDist * f; alongBuf[o + 3] = a.Ripe + dRipe * f;
                }
                if (at <= first) break;
            }
        }

        void Cap(Point p, float way, Strand s, bool begins)
        {
            for (int j = 0; j < 3; j++)
            {
                int i = begins ? 2 - j : j;
                var c = p;
                c.P = p.P + p.N * (way * CapOut[i] * p.R);
                c.Air = p.Air + s.In((Vector3d)p.N) * (way * CapOut[i] * p.R);
                c.Dist = p.Dist + way * CapOut[i] * p.R;
                c.R = p.R * CapWide[i];
                c.Far = begins && j == 0 ? -1f : 0f;
                pts.Add(c);
            }
        }

        /// <summary>One unbroken stretch cut into pieces: each from a point to the farthest one it can run to with everything between on the line and even along it.</summary>
        void Cut(int a, int b, float pixel, Vector3 F, Vector3 Rt, Vector3 U, float tanHalf, float aspect, int w, int h, Vector3d camW)
        {
            // (0.15.2: its shadow on the ground is laid by pieces of its own, two thirds of a radius long or more. By those its face is cut into, short ones where it bends, a wide old trail over the pad had more
            // of them over one tile of the picture than a tile takes, and the shadow had square holes in it)
            int i = a, cast = a;
            bool casts = shadowsNow && shadowSin > 0.08f;
            while (i < b)
            {
                int j = i + 1;
                for (int step = 64; step > 1; step >>= 1)
                {
                    int to = Mathf.Min(i + step, b);
                    if (to > j && Even(i, to, pixel)) { j = to; break; }
                }
                ref Point p = ref pts[i]; ref Point q = ref pts[j];
                if (p.K * p.R > 1e-4f || q.K * q.R > 1e-4f)
                {
                    Vector3 pq = q.P - p.P;
                    float l2 = pq.sqrMagnitude;
                    if (l2 > 1e-6f)
                    {
                        float rr = reach * Mathf.Max(p.R, q.R), f = Mathf.Clamp01(-Vector3.Dot(p.P, pq) / l2);
                        var s = new Piece { A = i, B = j, Key = (p.P + f * pq).magnitude };
                        s.Seen = Footprint(p.P, q.P, rr, F, Rt, U, tanHalf, aspect, w, h, out s.X0, out s.Y0, out s.X1, out s.Y1, out s.Rad);
                        if (s.Seen) pieces.Add(s);
                        if (s.Seen && Mathf.Max(p.K * p.R, q.K * q.R) > 0.25f) Fine = Mathf.Max(Fine, s.Key / Mathf.Max(Mathf.Max(p.R, q.R), 0.05f));
                    }
                }
                if (casts && (j >= b || (pts[j].P - pts[cast].P).magnitude > 0.7f * Mathf.Max(pts[cast].R, pts[j].R)))
                {
                    ref Point c = ref pts[cast]; ref Point d = ref pts[j];
                    Vector3 sa, sb;
                    if ((c.K * c.R > 1e-4f || d.K * d.R > 1e-4f) && (d.P - c.P).sqrMagnitude > 1e-6f && OnGround(c.P, camW, out sa) && OnGround(d.P, camW, out sb))
                    {
                        var s = new Piece { A = cast, B = j, Key = Mathf.Min(c.P.magnitude, d.P.magnitude) };
                        s.Shadow = Footprint(sa, sb, 1.4f * Mathf.Max(c.R, d.R) / shadowSin + 1f, F, Rt, U, tanHalf, aspect, w, h, out s.SX0, out s.SY0, out s.SX1, out s.SY1, out s.SRad);
                        if (s.Shadow) pieces.Add(s);
                    }
                    cast = j;
                }
                i = j;
            }
        }

        // (where a point's shadow falls: on the ground as level as it is under the camera's craft)
        bool OnGround(Vector3 p, Vector3d camW, out Vector3 at)
        {
            var body = FlightGlobals.currentMainBody;
            at = p;
            if (body == null) return false;
            Vector3 up = (Vector3)FlightGlobals.getUpAxis(camW);
            float high = Vector3.Dot(p, up) + (float)(body.GetAltitude(camW) - groundHere), su = Vector3.Dot(sunDir, up);
            if (su < 0.08f || high < 0f) return false;
            at = p - sunDir * (high / su);
            return high / su < 40000f;
        }
        double groundHere, groundCraft, groundEye, eyeLat = 1e9, eyeLon;
        /// <summary>How high the ground lies under the craft (m over the sea): its shadow falls there.</summary>
        public void Ground(double high) { groundCraft = high; }
        /// <summary>
        /// (0.15.2) How high the ground lies that its shadow is seen on: under the craft, or the sea over it. A camera left behind at the pad while the rocket climbs looks over other ground than that: there the
        /// ground under the camera is taken, looked up anew once it has gone some two hundred meters.
        /// </summary>
        void GroundSeen(Vector3d camW)
        {
            var body = FlightGlobals.currentMainBody;
            var v = FlightGlobals.ActiveVessel;
            groundHere = body != null && body.ocean ? Math.Max(groundCraft, 0.0) : groundCraft;
            if (body == null || v == null || (camW - v.GetWorldPos3D()).sqrMagnitude < 9e6) return;
            double lat, lon, high;
            body.GetLatLonAlt(camW, out lat, out lon, out high);
            if (high > 30000.0) return;
            if (Math.Abs(lat - eyeLat) + Math.Abs(lon - eyeLon) > 200.0 / body.Radius * (180.0 / Math.PI)) { eyeLat = lat; eyeLon = lon; groundEye = body.TerrainAltitude(lat, lon, true); }
            groundHere = body.ocean ? Math.Max(groundEye, 0.0) : groundEye;
        }

        bool Even(int i, int j, float pixel)
        {
            ref Point p = ref pts[i]; ref Point q = ref pts[j];
            Vector3 pq = q.P - p.P;
            float l2 = pq.sqrMagnitude, near = Mathf.Min(p.P.magnitude, q.P.magnitude);
            if (l2 < 1e-6f) return false;
            // (faint: a trail seen through has no face whose every bend is seen: a liquid engine's young one, in pieces a metre long and eighteen wide, cost more looks a line than a line has)
            float little = 0.35f * pixel * near, rm = Mathf.Max(p.R, q.R), rl = Mathf.Min(p.R, q.R), faint = 1f - Mathf.Clamp01((2f * Mathf.Max(p.R * p.K, q.R * q.K) - 0.8f) / 1.2f);
            if (rm > (1.35f + 0.65f * faint) * rl && rm - rl > 3f * little) return false;
            float km = Mathf.Max(p.K, q.K);
            for (int m = i + 1; m < j; m++)
            {
                ref Point o = ref pts[m];
                float f = Vector3.Dot(o.P - p.P, pq) / l2, tol = Mathf.Max((0.025f + 0.10f * faint) * o.R, little);
                if ((o.P - p.P - f * pq).sqrMagnitude > tol * tol) return false;
                if (Mathf.Abs(Mathf.Lerp(p.R, q.R, f) - o.R) > tol) return false;
                if (Mathf.Abs(Mathf.Lerp(p.Turn, q.Turn, f) - o.Turn) > 0.2f + 0.5f * faint + 3f * little / o.R) return false;
                if (Mathf.Abs(Mathf.Lerp(p.K, q.K, f) - o.K) > (0.12f + 0.20f * faint) * km) return false;
                if (faint > 0f && Mathf.Abs(Mathf.Lerp(p.Shows, q.Shows, f) - o.Shows) > 0.15f) return false;
            }
            float sp = p.SunE.x + p.SunE.y, sq = q.SunE.x + q.SunE.y;
            return Mathf.Abs(sp - sq) <= 0.2f * Mathf.Max(sp, sq) + 1f;
        }

        /// <summary>A piece's place on the picture (pixels: its ends, and how far it reaches either side of the line between them), if any of it is in view (Tubes.Footprint's).</summary>
        static bool Footprint(Vector3 pa, Vector3 pb, float rr, Vector3 F, Vector3 Rt, Vector3 U, float tanHalf, float aspect, int w, int h, out float X0, out float Y0, out float X1, out float Y1, out float Rad)
        {
            const float zn = 0.05f;
            X0 = X1 = 0.5f * w; Y0 = Y1 = 0.5f * h; Rad = w + h;
            float za = Vector3.Dot(pa, F), zb = Vector3.Dot(pb, F);
            if (za < -rr && zb < -rr) return false;
            if (za < rr + zn || zb < rr + zn)
            {
                if (za < zn && zb < zn) return true;
                if (za < zn) { pa = pa + (pb - pa) * ((zn - za) / (zb - za)); za = zn; }
                if (zb < zn) { pb = pb + (pa - pb) * ((zn - zb) / (za - zb)); zb = zn; }
            }
            float k = 0.5f * h / tanHalf;
            X0 = (Vector3.Dot(pa, Rt) / (za * tanHalf * aspect) + 1f) * 0.5f * w; Y0 = (Vector3.Dot(pa, U) / (za * tanHalf) + 1f) * 0.5f * h;
            X1 = (Vector3.Dot(pb, Rt) / (zb * tanHalf * aspect) + 1f) * 0.5f * w; Y1 = (Vector3.Dot(pb, U) / (zb * tanHalf) + 1f) * 0.5f * h;
            float sa = rr / Mathf.Max(Mathf.Min(za, zb), zn);
            if (sa < 0.98f)
            {
                float ca = Mathf.Sqrt(1f - sa * sa), ct = Mathf.Clamp(Mathf.Min(za / Mathf.Max(pa.magnitude, 1e-4f), zb / Mathf.Max(pb.magnitude, 1e-4f)), 0.05f, 1f), st = Mathf.Sqrt(1f - ct * ct), cta = ct * ca - st * sa;
                Rad = cta > 0.05f ? Mathf.Min(k * sa / (cta * ct) + 1f, w + h) : w + h;
            }
            return Mathf.Max(X0, X1) + Rad >= 0f && Mathf.Min(X0, X1) - Rad <= w && Mathf.Max(Y0, Y1) + Rad >= 0f && Mathf.Min(Y0, Y1) - Rad <= h;
        }

        static void Put(float[] b, int o, Vector3 v, float w) { b[o] = v.x; b[o + 1] = v.y; b[o + 2] = v.z; b[o + 3] = w; }
        static int Rows(int n, int least) { int r = least; while (r < n) r *= 2; return r; }
        static void Grow(ref float[] b, int n) { if (b.Length < n || b.Length > 4 * n && b.Length > 16384) b = new float[n]; else Array.Clear(b, 0, b.Length); }

        void Write()
        {
            Grow(ref pieceBuf, PieceW * 4 * Rows(nPiece, 64));
            for (int i = 0; i < nPiece; i++)
            {
                ref Point a = ref pts[pieces[i].A]; ref Point b = ref pts[pieces[i].B];
                int o = i * PieceW * 4;
                Vector3 ax = (b.P - a.P).normalized;
                // (where in the air it was laid: whole turns of the lumps' picture left out, the same for both its ends)
                var turn = new Vector3(Mathf.Floor(a.Air.x / 2048f) * 2048f, Mathf.Floor(a.Air.y / 2048f) * 2048f, Mathf.Floor(a.Air.z / 2048f) * 2048f);
                Put(pieceBuf, o, a.P, a.R); Put(pieceBuf, o + 4, b.P, b.R);
                Put(pieceBuf, o + 8, Plane(a.N, ax), a.Turn); Put(pieceBuf, o + 12, Plane(b.N, ax), b.Turn);
                Put(pieceBuf, o + 16, a.Air - turn, a.K); Put(pieceBuf, o + 20, b.Air - turn, b.K);
                Put(pieceBuf, o + 24, a.X, Make(a.Soot, a.Motor)); Put(pieceBuf, o + 28, b.X, Make(b.Soot, b.Motor));
                Put(pieceBuf, o + 32, 0.5f * (a.SunE + b.SunE), a.Soft); Put(pieceBuf, o + 36, 0.5f * (a.Sky + b.Sky), b.Soft); Put(pieceBuf, o + 40, 0.5f * (a.Gnd + b.Gnd) + FromGround(0.5f * (a.P + b.P)), a.Shows); Put(pieceBuf, o + 44, a.Up, b.Shows);
                // ((session 632) and how much more of each there is at its far end than at its near one: by its mean alone, a long piece whose foot was in a cloud's shade met the next at a straight line across the column)
                Put(pieceBuf, o + 48, b.SunE - a.SunE, 0f); Put(pieceBuf, o + 52, b.Sky - a.Sky, 0f); Put(pieceBuf, o + 56, b.Gnd - a.Gnd + FromGround(b.P) - FromGround(a.P), 0f);
            }
        }
        // (what it is made of, in one number: soot's share, and twice how many sixteenths of the rest are a solid motor's)
        static float Make(float soot, float motor) { return Mathf.Clamp01(soot) + 2f * Mathf.Round(16f * Mathf.Clamp01(motor)); }
        Vector3 FromGround(Vector3 p)
        {
            if (upGlow.x <= 0f) return Vector3.zero;
            float z = Mathf.Max(Vector3.Dot(p, upWay) + upHere, 0f) / upHigh;
            return upGlow / (1f + 1.5f * z * z);
        }
        // (its end planes no further than sixty degrees from square to it, or a sharp bend's would cut it lengthwise)
        static Vector3 Plane(Vector3 n, Vector3 ax)
        {
            float c = Vector3.Dot(n, ax);
            if (c >= 0.5f) return n;
            Vector3 side = n - c * ax;
            return side.sqrMagnitude < 1e-8f ? ax : (0.5f * ax + 0.866f * side.normalized).normalized;
        }

        static void Fresh(ref List<int>[] lists, int n)
        {
            if (lists == null || lists.Length < n)
            {
                var was = lists;
                lists = new List<int>[n];
                for (int i = 0; i < n; i++) lists[i] = was != null && i < was.Length ? was[i] : new List<int>();
            }
            for (int i = 0; i < n; i++) lists[i].Clear();
        }
        static void Under(List<int>[] lists, int nx, int ny, int T, int i, float X0, float Y0, float X1, float Y1, float Rad, int most)
        {
            int tx0 = Mathf.Max(0, (int)Mathf.Floor((Mathf.Min(X0, X1) - Rad) / T)), tx1 = Mathf.Min(nx - 1, (int)Mathf.Floor((Mathf.Max(X0, X1) + Rad) / T));
            int ty0 = Mathf.Max(0, (int)Mathf.Floor((Mathf.Min(Y0, Y1) - Rad) / T)), ty1 = Mathf.Min(ny - 1, (int)Mathf.Floor((Mathf.Max(Y0, Y1) + Rad) / T));
            // (row by row: the stretch of a row that lies within r of the line between the two ends is that within r of either end, and that beside the line)
            float dx = X1 - X0, dy = Y1 - Y0, len = Mathf.Sqrt(dx * dx + dy * dy), r = Rad + 0.7072f * T;
            for (int ty = ty0; ty <= ty1; ty++)
            {
                float cy = (ty + 0.5f) * T - Y0, lo = 1e9f, hi = -1e9f, q = r * r - cy * cy;
                if (q > 0f) { q = Mathf.Sqrt(q); lo = -q; hi = q; }
                q = r * r - (cy - dy) * (cy - dy);
                if (q > 0f) { q = Mathf.Sqrt(q); lo = Mathf.Min(lo, dx - q); hi = Mathf.Max(hi, dx + q); }
                if (len > 1e-3f)
                {
                    // (beside the line: no further off it than r, and its foot on it between the ends)
                    float a0 = -1e9f, a1 = 1e9f;
                    if (Mathf.Abs(dy) > 1e-3f) { float u = (cy * dx - r * len) / dy, v = (cy * dx + r * len) / dy; a0 = Mathf.Min(u, v); a1 = Mathf.Max(u, v); }
                    else if (Mathf.Abs(cy * dx) > r * len) a1 = -1e9f;
                    if (Mathf.Abs(dx) > 1e-3f) { float u = -cy * dy / dx, v = (len * len - cy * dy) / dx; a0 = Mathf.Max(a0, Mathf.Min(u, v)); a1 = Mathf.Min(a1, Mathf.Max(u, v)); }
                    else if (cy * dy < 0f || cy * dy > len * len) a1 = -1e9f;
                    if (a1 > a0) { lo = Mathf.Min(lo, a0); hi = Mathf.Max(hi, a1); }
                }
                if (hi < lo) continue;
                int from = Mathf.Max(tx0, Mathf.CeilToInt((lo + X0) / T - 0.5f)), to = Mathf.Min(tx1, Mathf.FloorToInt((hi + X0) / T - 0.5f));
                for (int tx = from; tx <= to; tx++) { var l = lists[ty * nx + tx]; if (l.Count < most) l.Add(i); }
            }
        }
        int tilesX, tilesY, shadowX, shadowY, nList;
        void Bin(int w, int h)
        {
            tilesX = (w + Tile - 1) / Tile; tilesY = (h + Tile - 1) / Tile; shadowX = (w + ShadowTile - 1) / ShadowTile; shadowY = (h + ShadowTile - 1) / ShadowTile;
            int nt = tilesX * tilesY, ns = shadowX * shadowY;
            Fresh(ref tileLists, nt); Fresh(ref shadowLists, ns);
            for (int i = 0; i < nPiece; i++)
            {
                var s = pieces[i];
                if (s.Seen) Under(tileLists, tilesX, tilesY, Tile, i, s.X0, s.Y0, s.X1, s.Y1, s.Rad, 96);
                if (s.Shadow) Under(shadowLists, shadowX, shadowY, ShadowTile, i, s.SX0, s.SY0, s.SX1, s.SY1, s.SRad, 48);
            }
            int total = 0;
            for (int i = 0; i < nt; i++) { total += tileLists[i].Count; Most = Mathf.Max(Most, tileLists[i].Count); }
            Entries = total;
            for (int i = 0; i < ns; i++) total += shadowLists[i].Count;
            Grow(ref listBuf, ListW * Rows((total + ListW - 1) / ListW, 1));
            Grow(ref tileBuf, nt * 4); Grow(ref shadowBuf, ns * 4);
            nList = 0;
            for (int i = 0; i < nt; i++) List(tileLists[i], tileBuf, i);
            for (int i = 0; i < ns; i++) List(shadowLists[i], shadowBuf, i);
        }
        void List(List<int> l, float[] tiles, int i)
        {
            tiles[i * 4] = nList; tiles[i * 4 + 1] = l.Count;
            for (int k = 0; k < l.Count; k++) listBuf[nList++] = l[k];
        }

        static void Upload(ref Texture2D tex, ref byte[] bytes, float[] data, int w, int h, TextureFormat format, int texel)
        {
            h = Mathf.Max(h, 1);
            if (tex == null || tex.width != w || tex.height != h)
            {
                if (tex != null) UnityEngine.Object.Destroy(tex);
                tex = new Texture2D(w, h, format, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "SmokeLab/trail" };
            }
            int n = w * h * texel;
            if (bytes == null || bytes.Length != n) bytes = new byte[n];
            Buffer.BlockCopy(data, 0, bytes, 0, Math.Min(n, data.Length * 4));
            tex.LoadRawTextureData(bytes);
            tex.Apply(false, false);
        }
        void Send()
        {
            Upload(ref pieceTex, ref pieceBytes, pieceBuf, PieceW, pieceBuf.Length / (PieceW * 4), TextureFormat.RGBAFloat, 16);
            Upload(ref tileTex, ref tileBytes, tileBuf, tilesX, tilesY, TextureFormat.RGBAFloat, 16);
            Upload(ref shadowTex, ref shadowBytes, shadowBuf, shadowX, shadowY, TextureFormat.RGBAFloat, 16);
            Upload(ref listTex, ref listBytes, listBuf, ListW, listBuf.Length / ListW, TextureFormat.RFloat, 4);
            Upload(ref alongTex, ref alongBytes, alongBuf, RowW, nRows, TextureFormat.RGBAFloat, 16);
            if (softTex == null)
            {
                var c = new Color[SoftN];
                for (int i = 0; i < SoftN; i++) c[i] = new Color(soft[0][i], soft[1][i], soft[2][i], 0f);
                softTex = new Texture2D(SoftN, 1, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "SmokeLab/trail noise" };
                softTex.SetPixels(c); softTex.Apply(false, false);
            }
            if (rowTex == null || rowTex.height != nRows || !rowTex.IsCreated())
            {
                if (rowTex != null) { rowTex.Release(); UnityEngine.Object.Destroy(rowTex); }
                rowTex = new RenderTexture(RowW, nRows, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, useMipMap = false, name = "SmokeLab/trail row" };
                rowTex.Create();
            }
            if (rowK == null) rowK = SmokeFlight.Kernels.Get("bodyrow");
            rowK.Flat("uAlong", alongTex).Flat("uSoft", softTex).V("uWander", new Vector4(Tune.BodyWave, Tune.BodyWander, Tune.BodySwell, 0f)).RunFlat(rowTex);
        }

        Kernel draw, rowK;
        static readonly string[] FireAt = { "uFireAt0", "uFireAt1", "uFireAt2" }, FireC = { "uFireC0", "uFireC1", "uFireC2" }, FireW = { "uFireW0", "uFireW1", "uFireW2" };
        readonly int[] best = new int[3];
        readonly float[] bestOn = new float[3];

        /// <summary>The most light a blast's fire throws on any of the trail's nodes, lux (nothing of what stands between).</summary>
        float LightOn(SceneLights.Fire f, Vector3 cam)
        {
            Vector3 at = (Vector3)(f.At - (Vector3d)cam);
            float near = 1e12f;
            foreach (var s in strands) for (int i = 0; i < s.Seen.Count; i += 4) near = Mathf.Min(near, (s.Seen[i].P - at).sqrMagnitude);
            return Mathf.Max(f.Cd.x, Mathf.Max(f.Cd.y, f.Cd.z)) / Mathf.Max(near, f.R * f.R);
        }
        /// <summary>The trails Prepare found, drawn into pic and aux from column offX on (as Tubes.Draw's); other, otherAt: the missiles' trails, drawn already, to be laid with them (null: none).</summary>
        public void Draw(RenderTexture pic, RenderTexture aux, int offX, int w, int h, Camera cam, Texture depth, bool stats, RenderTexture other, RenderTexture otherAt)
        {
            if (nPiece == 0) return;
            if (draw == null) draw = SmokeFlight.Kernels.Get("body");
            var t = cam.transform;
            bool hasDepth = depth != null;
            Texture dtex = hasDepth ? depth : Texture2D.whiteTexture;
            draw.Flat("uDepth", dtex).I3("uDepthSize", dtex.width, dtex.height, 0).V("uDepthPar", hasDepth ? new Vector4(1f, cam.nearClipPlane, cam.farClipPlane, SystemInfo.usesReversedZBuffer ? 1f : 0f) : Vector4.zero)
                .I3("uRes", w, h, 0).I("uOffX", offX).V("uCamR", t.right).V("uCamU", t.up).V("uCamF", t.forward).F("uTanHalf", Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad)).V("uSunDir", sunDir)
                .V("uPhase", White).F("uOmegaSoot", Tubes.SootAlbedo).V("uSootF", Tubes.SootBy(Tune.SootSpectral)).V("uSootW", Tubes.SootBy(Tune.SootOmegaTilt))
                .Flat("uPiece", pieceTex).Flat("uRow", rowTex).Flat("uDomes", puffs).V("uTan", new Vector3(1f, Tune.BodyTanG, Tune.BodyTanB)).V("uRowPar", new Vector4(RowW, nRows, 0f, 0f))
                .V("uSkin", new Vector4(Tune.BodySkin, reach, 0f, 0f)).V("uBill", new Vector4(Tune.BodyBill, Tune.BodyFall, Tune.BodyLeast, 0f))
                .Flat("uTiles", tileTex).Flat("uList", listTex).I("uTile", Tile).F("uStats", stats ? 1f : 0f)
                .Flat("uShadowTiles", shadowTex).I("uShadowTile", ShadowTile).F("uShadow", shadowsNow ? 1f : 0f)
                .F("uShadowAmb", Window.ShadowFloor(SmokeFlight.S != null ? Mathf.Clamp01(SmokeFlight.S.ShadowAmb) : 0.35f, shadowSin, shadowThrough))
                .V("uGlow", glow).V("uGlowC", glowC).F("uWith", other != null ? 1f : 0f).Flat("uOther", other != null ? (Texture)other : Texture2D.blackTexture).Flat("uOtherAt", otherAt != null ? (Texture)otherAt : Texture2D.blackTexture);
            // (the trail's own axes in the game's world: every strand stands on the same ground near enough that one trail's serve for all)
            var s = strands[strands.Count - 1];
            // (session 615, Tune.BodyFires: the blasts' fires, the three that throw most light on the nearest of the trail)
            for (int k = 0; k < 3; k++) best[k] = -1;
            if (Tune.BodyFires > 0f)
                for (int i = 0; i < SceneLights.Fires.Count; i++)
                {
                    float on = LightOn(SceneLights.Fires[i], t.position);
                    if (!(on > 100f)) continue;                    // (lux: a thousandth of the sun's)
                    for (int k = 0; k < 3; k++) if (best[k] < 0 || on > bestOn[k]) { for (int j = 2; j > k; j--) { best[j] = best[j - 1]; bestOn[j] = bestOn[j - 1]; } best[k] = i; bestOn[k] = on; break; }
                }
            int fires = 0;
            for (int k = 0; k < 3; k++)
            {
                if (best[k] < 0) { draw.V(FireAt[k], Vector4.zero).V(FireC[k], Vector4.zero).V(FireW[k], Vector4.zero); continue; }
                var f = SceneLights.Fires[best[k]];
                Vector3 at = (Vector3)(f.At - (Vector3d)t.position), cd = f.Cd * Tune.BodyFires;
                draw.V(FireAt[k], new Vector4(at.x, at.y, at.z, Mathf.Max(f.R, 1f))).V(FireC[k], new Vector4(cd.x, cd.y, cd.z, 0f)).V(FireW[k], new Vector4(f.Ways.x, f.Ways.y, f.Ways.z, 0f)); fires++;
            }
            draw.I("uFires", fires);
            draw.V("uAxX", (Vector3)s.Ex).V("uAxY", (Vector3)s.Ey).V("uAxZ", (Vector3)s.Ez);
            if (!stats) AirBetween.Set(draw, t.position, d => d); else AirBetween.None(draw);
            if (SmokeDots.Drawing != null) { SmokeDots.Drawing.Eye(draw, d => d); draw.I("uTile", Tile / 2).I("uShadowTile", ShadowTile / 2); }     // (a line for each two by two pixels: Dots.cs)
            if (offX > 0 || pic.width != w) draw.RunFlat(pic, aux, new Rect(offX, 0f, w, h));
            else draw.RunFlat(pic, aux);
        }

        public void Release()
        {
            Clear();
            foreach (var tex in new[] { pieceTex, alongTex, softTex, tileTex, listTex, shadowTex }) if (tex != null) UnityEngine.Object.Destroy(tex);
            pieceTex = alongTex = softTex = tileTex = listTex = shadowTex = null;
            if (rowTex != null) { rowTex.Release(); UnityEngine.Object.Destroy(rowTex); }
            rowTex = null;
            if (SmokeFlight.Kernels != null) foreach (var k in new[] { draw, rowK }) if (k != null) SmokeFlight.Kernels.Give(new List<Kernel> { k });
            draw = rowK = null;
        }

        /// <summary>For the log and the tests.</summary>
        public string Report()
        {
            string lit = "";
            foreach (var s in strands) if (s.Nodes.Count > 1) { lit += "; its light from the newest back:"; for (int i = s.Nodes.Count - 1; i >= 0; i -= Math.Max(s.Nodes.Count / 6, 1)) { var n = s.Nodes[i]; lit += " " + n.SunE.x.ToString("F2") + "/" + n.Sky.x.ToString("F3"); } }
            string r = strands.Count + " trails (";
            foreach (var g in groups) { r += " " + g.Wide.ToString("F2") + " m wide"; foreach (var o in groups) if ((o.At - g.At).sqrMagnitude > 1e-6) r += " " + (o.At - g.At).magnitude.ToString("F1"); r += ";"; }
            int seen = 0; foreach (var s in strands) seen += s.Seen.Count;
            r += "), " + NodeCount + " nodes (" + seen + " with those between, " + wholes + " worked out whole), " + pts.Count + " points, " + Pieces + " pieces drawn, " + Entries + " tile entries, the fullest tile " + Most + ", processor " + PrepMs.ToString("F2") + " (nodes " + partMs[0].ToString("F2") + ", points " + partMs[1].ToString("F2") + ", pieces " + partMs[2].ToString("F2") + ", tiles " + partMs[3].ToString("F2") + ", sent " + partMs[4].ToString("F2") + ")" + " ms";
            foreach (var s in strands) if (s.Nodes.Count > 1) { var o = s.Nodes[0]; var n = s.Nodes[s.Nodes.Count - 1]; r += "; from " + (s.Alt + o.Off.y).ToString("F0") + " m (" + o.R.ToString("F1") + " m wide, " + (2f * o.R * o.K).ToString("F1") + " deep) to " + (s.Alt + n.Off.y).ToString("F0") + " m"; }
            // (and what the first is made of, from its newest end back: seconds old, radii wide, how deep, soot's share of that, grams of water condensed a metre, how soft its face)
            if (strands.Count > 0 && strands[0].Nodes.Count > 1)
            {
                var ns = strands[0].Nodes; double now = Planetarium.GetUniversalTime();
                r += "; the first's make:";
                for (int i = ns.Count - 1; i >= 0; i -= Math.Max(ns.Count / 8, 1)) { var n = ns[i]; r += " [" + (now - n.Born).ToString("F2") + " s, " + n.R.ToString("F1") + " m, " + (2f * n.R * n.K).ToString("F2") + " deep, soot " + n.Soot.ToString("F2") + " (" + n.Kg.x.ToString("F3") + " g/m), water " + n.Cond.ToString("F1") + " of " + n.Kg.z.ToString("F0") + " g/m, warm " + n.HeatKg.ToString("F0") + ", soft " + n.Soft.ToString("F2") + ", shows " + n.Shows.ToString("F2") + "]"; }
            }
            return r + lit;
        }
    }
}
