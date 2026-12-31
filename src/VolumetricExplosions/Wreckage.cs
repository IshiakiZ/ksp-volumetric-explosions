using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace VolumetricExplosions
{
    /// <summary>One of the meshes a part was drawn with, kept from the moment before the part was destroyed.</summary>
    public sealed class Shell
    {
        public Mesh mesh;
        public Material material;
        public Matrix4x4 toWorld;        // where it stood in the scene in that frame
        public Matrix4x4 local;          // the same, in the frame of the Site the explosion went to

        /// <summary>The meshes of a part's own model (not of the parts attached to it), biggest first, a few at most.</summary>
        // (p115) hidden: those another mod has turned off as well, for the burning fragments' shapes alone (Death.looks)
        public static List<Shell> Of(Part p, bool hidden = false)
        {
            List<MeshFilter> filters = p.FindModelComponents<MeshFilter>();
            if (filters == null || filters.Count == 0) return null;
            List<Shell> shells = null;
            foreach (MeshFilter f in filters)
            {
                if (f == null) continue;
                Mesh mesh = f.sharedMesh;
                var renderer = f.GetComponent<MeshRenderer>();
                if (mesh == null || !mesh.isReadable || mesh.vertexCount < 12 || renderer == null || (!renderer.enabled && !hidden) || renderer.sharedMaterial == null || !f.gameObject.activeInHierarchy) continue;
                if (shells == null) shells = new List<Shell>();
                shells.Add(new Shell { mesh = mesh, material = renderer.sharedMaterial, toWorld = f.transform.localToWorldMatrix });
            }
            if (shells == null) return null;
            shells.Sort((a, b) => b.mesh.vertexCount.CompareTo(a.mesh.vertexCount));
            if (shells.Count > 4) shells.RemoveRange(4, shells.Count - 4);
            return shells;
        }
    }

    /// <summary>A mesh's data read out once and kept, since a rocket is mostly many copies of a few parts.</summary>
    sealed class Reading
    {
        public Vector3[] points, normals;
        public Vector2[] uv;
        public Vector4[] tangents;
        public int[] triangles, map;
        public int stamp;

        static readonly Dictionary<int, Reading> kept = new Dictionary<int, Reading>();

        public static Reading Of(Mesh mesh)
        {
            int id = mesh.GetInstanceID();
            if (kept.TryGetValue(id, out Reading r)) return r;
            if (kept.Count > 10) kept.Clear();
            r = new Reading { points = mesh.vertices, normals = mesh.normals, uv = mesh.uv, tangents = mesh.tangents, triangles = mesh.triangles };
            r.map = new int[r.points.Length];
            if (r.normals.Length != r.points.Length) r.normals = null;
            if (r.uv.Length != r.points.Length) r.uv = null;
            if (r.tangents.Length != r.points.Length) r.tangents = null;
            kept[id] = r;
            return r;
        }

        public static void Forget() => kept.Clear();
    }

    /// <summary>
    /// The pieces of a ship thrown out of an explosion: patches of the destroyed part's own skin, torn off
    /// where its triangles meet, tumbling, falling, bouncing, some of them burning or glowing hot.
    /// How many there are, how big and how fast depends on what happened to the part; often there are none.
    /// They are drawn but are not solid: nothing in the game can be hit by one.
    /// </summary>
    public sealed partial class Site
    {
        sealed class Piece
        {
            public GameObject holder;
            public Transform tf;
            public Mesh mesh;
            public Material material;
            public Vector3 x, v, spin;       // position, velocity, and turning (radians a second about each axis)
            public Quaternion turn;
            public Vector3 size;
            public float reach;              // how far its edge is from its middle
            public float slows;              // how much the air holds it back
            public float heat, burns, age, life, due, trail;
            public bool resting, white, glows;
            public bool big;                 // (since 0.14.2) a section of a big part (see BigSpan): thrown less, turning slower, lying longer
            public bool grounded;            // (a big section) standing on the ground by a corner, an edge or a face: see Settle
            public Vector3 pivot;            // (a big section on the ground) what it stands on, where it turns about
            public float onGround;           // (a big section) how long it has been on the ground
            public byte tint;
        }

        struct Job { public Death part; public Plan plan; public int count; }

        readonly List<Piece> pieces = new List<Piece>();
        readonly Queue<Job> toBreak = new Queue<Job>();
        static int piecesAlive;
        const int MostPieces = 70;

        /// <summary>Decide how many pieces each destroyed part leaves, and queue the breaking up (it is spread over a few frames).</summary>
        void Wreck(Plan pl)
        {
            if (!Settings.Debris || pl.wreck == null) return;
            foreach (Death d in pl.wreck)
            {
                if (d.shells == null) continue;
                int n = HowMany(pl, d);
                if (n > 0) toBreak.Enqueue(new Job { part = d, plan = pl, count = n });
            }
        }

        // (Since 0.14.2.) A part reaching this far from its middle, as it was drawn, is cut into sections that together are all of it,
        // not torn into a few patches: a procedural hull 70 m long, all one part, killed by a missile, left "a tiny bit of debris in the
        // middle" (a player, 2026-12-11): its size was taken as the game's figure for its kind, at most 6 m, and each patch was at most
        // 500 triangles of it (Smaller parts as before).
        const float BigSpan = 8f;

        /// <summary>
        /// (Since 0.14.2.) How far the part reached from its middle, in metres, as it was drawn in its last frame: from its meshes' boxes.
        /// Not Death.size, the game's figure for its kind (the prefab's: a procedural part's is its default shape), kept under 6 m for
        /// the blast's sake.
        /// </summary>
        static float Span(Death d)
        {
            if (d.shells == null) return d.size;
            bool any = false;
            Bounds all = default;
            foreach (Shell s in d.shells)
            {
                if (s == null || s.mesh == null) continue;
                Bounds b = s.mesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1f : 1f, (c & 2) == 0 ? -1f : 1f, (c & 4) == 0 ? -1f : 1f));
                    Vector3 w = s.toWorld.MultiplyPoint3x4(corner);
                    if (!any) { all = new Bounds(w, Vector3.zero); any = true; }
                    else all.Encapsulate(w);
                }
            }
            return any ? Mathf.Max(d.size, 0.5f * Mathf.Max(all.size.x, Mathf.Max(all.size.y, all.size.z))) : d.size;
        }

        /// <summary>
        /// (Since 0.14.2.) How many sections a big part is cut into: about one for every 12 m of its length, more where it burst or was
        /// smashed, fewer where it only came apart. Never none: a hull that size does not simply vanish.
        /// </summary>
        static int SectionsOf(Plan pl, Death d, float span)
        {
            bool carried = d.fuel + d.oxidizer + d.solid + d.mono > 5.0;
            bool smashed = (d.cause == Cause.Crash || d.cause == Cause.Collision) && d.impact >= 60f;
            float violent = (pl.radius > 0.3f && carried) || smashed ? 1.4f : d.cause == Cause.GForce || d.cause == Cause.Pressure ? 0.7f : 1f;
            float n = span / 6f * violent * Random.Range(0.8f, 1.25f);
            return Mathf.Clamp(Mathf.RoundToInt(n * Mathf.Clamp(Settings.Quality, 0.5f, 1.5f)), 2, 16);
        }

        /// <summary>(Since 0.14.2.) The shell a big part is cut from: the one that reaches furthest as drawn (not the one with the most corners).</summary>
        static Shell MainShell(Death d)
        {
            Shell main = null;
            float most = -1f;
            foreach (Shell s in d.shells)
            {
                if (s == null || s.mesh == null) continue;
                Vector3 e = s.mesh.bounds.size;
                float reach = Mathf.Max(((Vector3)s.toWorld.GetColumn(0)).magnitude * e.x, Mathf.Max(((Vector3)s.toWorld.GetColumn(1)).magnitude * e.y, ((Vector3)s.toWorld.GetColumn(2)).magnitude * e.z));
                if (reach > most) { most = reach; main = s; }
            }
            return main;
        }

        /// <summary>
        /// (Since 0.14.2.) A big part's mesh cut into so many sections that together are all of it. Not by sharing its triangles out: a
        /// tank's wall is made of triangles that run its whole length, and the first cuts, which shared them out, left long strips
        /// standing on the pad as one tower. The triangles are cut by planes, as a hull breaks. One that broke for any other reason
        /// than what was in it is cut across its length into slices (as a ship's hull into its bow and stern), each cut leaning a
        /// little and torn, with teeth along it, as plating tears rather than as a saw cuts; never so much that two cross inside
        /// it. A tank burst by what was in it is cut along its length into strips (the
        /// stress round a pressed cylinder is twice the stress along it, and Mott's fragments of a bursting tube are a few times
        /// longer than wide), by planes through its middle line at about even turns round it. Measured as drawn (in the mesh's axes
        /// stretched as the shell's matrix stretches them), so that a mesh scaled unevenly is cut as it is seen. Largest first; null
        /// if the mesh is too small to cut.
        /// </summary>
        static List<Slab> CutSections(Shell shell, int count, bool burst)
        {
            if (shell == null || shell.mesh == null || count < 2) return null;
            Reading r = Reading.Of(shell.mesh);
            int T = r.triangles.Length / 3;
            if (T < 8) return null;
            Matrix4x4 m = shell.toWorld;
            var size = new Vector3(((Vector3)m.GetColumn(0)).magnitude, ((Vector3)m.GetColumn(1)).magnitude, ((Vector3)m.GetColumn(2)).magnitude);
            if (size.x < 1e-4f || size.y < 1e-4f || size.z < 1e-4f) return null;
            Bounds box = shell.mesh.bounds;
            Vector3 lo = Vector3.Scale(box.min, size), hi = Vector3.Scale(box.max, size), mid = 0.5f * (lo + hi), extent = hi - lo;
            int longest = extent.x >= extent.y && extent.x >= extent.z ? 0 : extent.y >= extent.z ? 1 : 2;
            Vector3 axis = Vector3.zero, u = Vector3.zero, w = Vector3.zero;
            axis[longest] = 1f;
            u[(longest + 1) % 3] = 1f;
            w[(longest + 2) % 3] = 1f;
            float length = extent[longest], radius = 0.5f * Mathf.Max(extent[(longest + 1) % 3], extent[(longest + 2) % 3]);
            // (no slice thinner than a quarter of the part's radius; no more than eight strips)
            count = Mathf.Min(count, burst ? 8 : Mathf.Max(2, Mathf.FloorToInt(length / Mathf.Max(0.5f, 0.25f * radius))));
            var cuts = new List<Slab>(count);
            var lathe = new Lathe { mid = mid, u = u, w = w };
            if (!burst)
            {
                // (two cuts side by side are at least 0.7 of the spacing apart in the middle, and each strays from its plane across
                // the part by at most 0.18 of it leaning and 0.12 in its teeth: they do not cross)
                var across = new Blade[count - 1];
                float spacing = length / count, lean = Mathf.Min(0.27f, 0.18f * spacing / Mathf.Max(0.1f, radius));     // (the tangent of the most lean)
                float deepest = Mathf.Min(0.12f * spacing, 0.3f * radius);
                for (int j = 0; j < count - 1; j++)
                {
                    Vector3 through = mid;
                    through[longest] = lo[longest] + spacing * (j + 1 + Random.Range(-0.15f, 0.15f));
                    float a = Random.value * 2f * Mathf.PI;
                    Vector3 n = (axis + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * (lean * Random.value)).normalized;
                    across[j] = new Blade
                    {
                        n = n, c = Vector3.Dot(n, through), sign = 1f, tooth = deepest * Random.Range(0.5f, 1f),
                        n1 = Random.Range(5, 10), p1 = Random.value, n2 = Random.Range(11, 18), p2 = Random.value
                    };
                }
                for (int c = 0; c < count; c++)
                {
                    var blades = new List<Blade>(2);
                    if (c > 0) blades.Add(across[c - 1]);
                    if (c < count - 1) blades.Add(across[c].Other());
                    cuts.Add(new Slab(blades.ToArray(), r.points.Length));
                }
            }
            else
            {
                // (a plane through the middle line at a turn t round it, facing -sin t u + cos t w: a corner a turn f round it is on its
                // inside where sin(f - t) >= 0, so a strip from t0 to t1, less than half a turn on, is inside the first and outside the
                // second; two strips are the two sides of one plane)
                float start = Random.value * 2f * Mathf.PI;
                var round = new Blade[count];
                for (int j = 0; j < count; j++)
                {
                    float t = start + 2f * Mathf.PI * (j + (count > 2 ? Random.Range(-0.2f, 0.2f) : 0f)) / count;
                    Vector3 n = -Mathf.Sin(t) * u + Mathf.Cos(t) * w;
                    round[j] = new Blade { n = n, c = Vector3.Dot(n, mid), sign = 1f };
                }
                for (int c = 0; c < count; c++)
                    cuts.Add(new Slab(count > 2 ? new[] { round[c], round[(c + 1) % count].Other() } : new[] { c == 0 ? round[0] : round[0].Other() }, r.points.Length));
            }
            var poly = new List<Cnr>(8);
            var spare = new List<Cnr>(8);
            var three = new Cnr[3];
            for (int i = 0; i < T; i++)
            {
                for (int k = 0; k < 3; k++) three[k] = Cnr.Of(r, r.triangles[3 * i + k], size, lathe);
                foreach (Slab c in cuts)
                {
                    bool whole = true, none = false;
                    foreach (Blade blade in c.blades)
                    {
                        float d0 = Side(blade, three[0]), d1 = Side(blade, three[1]), d2 = Side(blade, three[2]);
                        if (d0 < 0f && d1 < 0f && d2 < 0f) { none = true; break; }
                        if (d0 < 0f || d1 < 0f || d2 < 0f) whole = false;
                    }
                    if (none) continue;
                    if (whole) { c.Face(three[0], three[1], three[2]); continue; }
                    poly.Clear();
                    poly.AddRange(three);
                    foreach (Blade blade in c.blades)
                    {
                        Clip(poly, spare, blade, lathe);
                        var swapped = poly;
                        poly = spare;
                        spare = swapped;
                        if (poly.Count < 3) break;
                    }
                    for (int k = 1; k + 1 < poly.Count; k++) c.Face(poly[0], poly[k], poly[k + 1]);
                }
            }
            cuts.RemoveAll(c => c.faces.Count < 6);
            cuts.Sort((x, y) => y.faces.Count.CompareTo(x.faces.Count));
            return cuts.Count > 0 ? cuts : null;
        }

        /// <summary>(Since 0.14.2.) One of a big part's sections as it is cut: the planes that bound it, and the corners and faces inside them in the mesh's own axes.</summary>
        sealed class Slab
        {
            public readonly Blade[] blades;            // (inside where Side is not below nought for each)
            public readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Vector4> tangents = new List<Vector4>();
            public readonly List<int> faces = new List<int>();
            readonly int[] kept;                       // (where each of the mesh's own corners went, plus one, nought for not yet)

            public Slab(Blade[] blades, int corners) { this.blades = blades; kept = new int[corners]; }

            public void Face(Cnr a, Cnr b, Cnr c) { faces.Add(Add(a)); faces.Add(Add(b)); faces.Add(Add(c)); }

            int Add(Cnr k)
            {
                if (k.v >= 0 && kept[k.v] > 0) return kept[k.v] - 1;
                points.Add(k.p);
                normals.Add(k.n);
                uv.Add(k.uv);
                tangents.Add(k.t);
                if (k.v >= 0) kept[k.v] = points.Count;
                return points.Count - 1;
            }
        }

        /// <summary>A corner as it is cut: where it is in the mesh (p) and as drawn (q, the mesh's axes stretched), how far round the part's middle line (in turns), and what it carries.</summary>
        struct Cnr
        {
            public int v;                   // the mesh's own corner, or -1 for one a cut made
            public Vector3 q, p, n;
            public float round;
            public Vector2 uv;
            public Vector4 t;

            public static Cnr Of(Reading r, int v, Vector3 size, Lathe lathe)
            {
                Vector3 q = Vector3.Scale(r.points[v], size);
                return new Cnr
                {
                    v = v, p = r.points[v], q = q, round = lathe.Round(q), n = r.normals != null ? r.normals[v] : Vector3.up,
                    uv = r.uv != null ? r.uv[v] : Vector2.zero, t = r.tangents != null ? r.tangents[v] : Vector4.zero
                };
            }
        }

        /// <summary>A big part's middle line (through mid, along the axis neither u nor w is on), for how far round it a corner is.</summary>
        struct Lathe
        {
            public Vector3 mid, u, w;
            public float Round(Vector3 q) { Vector3 d = q - mid; return Mathf.Atan2(Vector3.Dot(d, w), Vector3.Dot(d, u)) / (2f * Mathf.PI); }
        }

        /// <summary>
        /// (Since 0.14.2.) What parts a section from the next: a plane (in the stretched axes), and for a cut across, teeth along it,
        /// two waves of them round the part (so many whole ones that they meet themselves), some metres deep at most. Inside where
        /// Side is not below nought; Other is the same cut from the other side.
        /// </summary>
        struct Blade
        {
            public Vector3 n;
            public float c, sign, tooth, n1, p1, n2, p2;
            public Blade Other() { Blade b = this; b.sign = -sign; return b; }
        }

        static float Side(Blade b, Cnr k)
        {
            float d = Vector3.Dot(b.n, k.q) - b.c;
            if (b.tooth > 0f) d -= b.tooth * (0.7f * Saw(b.n1 * k.round + b.p1) + 0.3f * Saw(b.n2 * k.round + b.p2));
            return b.sign * d;
        }

        static float Saw(float x) { x -= Mathf.Floor(x); return 4f * Mathf.Abs(x - 0.5f) - 1f; }

        /// <summary>What of a polygon is inside a cut (Sutherland and Hodgman's way): the corners inside kept, and a corner made where an edge crosses (where the cut's measure, taken at the edge's ends, goes through nought along it, so that the sections either side of it meet).</summary>
        static void Clip(List<Cnr> poly, List<Cnr> into, Blade blade, Lathe lathe)
        {
            into.Clear();
            int n = poly.Count;
            for (int k = 0; k < n; k++)
            {
                Cnr a = poly[k], b = poly[(k + 1) % n];
                float da = Side(blade, a), db = Side(blade, b);
                if (da >= 0f) into.Add(a);
                if ((da >= 0f) == (db >= 0f)) continue;
                float f = da / (da - db);
                Vector4 t = Vector4.Lerp(a.t, b.t, f);
                t.w = a.t.w;
                Vector3 q = Vector3.Lerp(a.q, b.q, f);
                into.Add(new Cnr { v = -1, q = q, round = lathe.Round(q), p = Vector3.Lerp(a.p, b.p, f), n = Vector3.Lerp(a.n, b.n, f).normalized, uv = Vector2.Lerp(a.uv, b.uv, f), t = t });
            }
        }

        /// <summary>
        /// (Since 0.14.2.) A section made into a piece as Tear makes a patch into one: its corners about the middle of their box, and
        /// a back face. Any number of corners, with four-byte indices where two-byte ones will not do.
        /// </summary>
        Piece Section(Shell shell, Slab cut)
        {
            Matrix4x4 m = shell.local;
            var size = new Vector3(((Vector3)m.GetColumn(0)).magnitude, ((Vector3)m.GetColumn(1)).magnitude, ((Vector3)m.GetColumn(2)).magnitude);
            if (size.x < 1e-4f || size.y < 1e-4f || size.z < 1e-4f || cut == null || cut.faces.Count < 6) return null;
            Reading r = Reading.Of(shell.mesh);
            int count = cut.points.Count;
            Vector3 low = cut.points[0], high = low;
            for (int n = 1; n < count; n++) { low = Vector3.Min(low, cut.points[n]); high = Vector3.Max(high, cut.points[n]); }
            Vector3 centre = 0.5f * (low + high);
            var points = new Vector3[count * 2];
            var normals = new Vector3[count * 2];
            var uv = new Vector2[count * 2];
            Vector4[] tangents = r.tangents != null ? new Vector4[count * 2] : null;
            float reach = 0f;
            for (int n = 0; n < count; n++)
            {
                Vector3 at = cut.points[n] - centre;
                points[n] = points[n + count] = at;
                reach = Mathf.Max(reach, Vector3.Scale(at, size).magnitude);
                normals[n] = cut.normals[n];
                normals[n + count] = -cut.normals[n];
                uv[n] = uv[n + count] = cut.uv[n];
                if (tangents != null) tangents[n] = tangents[n + count] = cut.tangents[n];
            }
            var faces = new int[cut.faces.Count * 2];
            for (int f = 0; f + 2 < cut.faces.Count; f += 3)
            {
                int a = cut.faces[f], b = cut.faces[f + 1], c = cut.faces[f + 2];
                faces[2 * f] = a;
                faces[2 * f + 1] = b;
                faces[2 * f + 2] = c;
                faces[2 * f + 3] = a + count;
                faces[2 * f + 4] = c + count;
                faces[2 * f + 5] = b + count;
            }
            var mesh = new Mesh { name = "VolumetricExplosions section" };
            if (count * 2 > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.uv = uv;
            if (tangents != null) mesh.tangents = tangents;
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();

            var piece = new Piece { mesh = mesh, size = size, reach = Mathf.Max(0.1f, reach), big = true };
            piece.holder = new GameObject("VolumetricExplosions section") { layer = 0 };
            piece.tf = piece.holder.transform;
            piece.tf.SetParent(t, false);
            piece.x = m.MultiplyPoint3x4(centre);
            piece.turn = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
            piece.tf.localPosition = piece.x;
            piece.tf.localRotation = piece.turn;
            piece.tf.localScale = size;
            piece.holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.material = new Material(shell.material);
            piece.holder.AddComponent<MeshRenderer>().sharedMaterial = piece.material;
            return piece;
        }

        /// <summary>(Since 0.14.2.) How far a piece's lowest corner is over the ground under it, and how tall it stands.</summary>
        void Ends(Piece piece, out float clear, out float high)
        {
            Bounds b = piece.mesh.bounds;
            float lowest = float.MaxValue, highest = float.MinValue;
            clear = float.MaxValue;
            for (int k = 0; k < 8; k++)
            {
                var corner = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z);
                Vector3 at = piece.x + piece.turn * Vector3.Scale(corner, piece.size);
                clear = Mathf.Min(clear, at.y - GroundAt(at.x, at.z));
                lowest = Mathf.Min(lowest, at.y);
                highest = Mathf.Max(highest, at.y);
            }
            high = highest - lowest;
        }

        /// <summary>What a part leaves behind depends on what happened to it.</summary>
        static int HowMany(Plan pl, Death d)
        {
            float span = Span(d);
            if (span > BigSpan) return SectionsOf(pl, d, span);                  // (since 0.14.2: a big part, see BigSpan)
            bool carried = d.fuel + d.oxidizer + d.solid + d.mono > 5.0;       // it had propellant in it
            float bigger = 1f + Mathf.Min(3f, d.size * 0.8f);                  // large parts leave more
            float n;
            if (d.cause == Cause.Overheat || d.cause == Cause.Exhaust)
            {
                // Burned through: mostly it is simply gone.
                if (Random.value < 0.7f) return 0;
                n = Random.Range(1f, 2.4f);
            }
            else if (pl.radius > 0.3f && carried)
            {
                // A tank that burst: torn into panels and flung. A fire far bigger than the part can swallow it whole.
                if (pl.radius > d.size * 7f && Random.value < 0.3f) return 0;
                n = Random.Range(2f, 4.5f) * bigger;
            }
            else if (d.cause == Cause.Crash || d.cause == Cause.Collision)
            {
                if (d.impact < 15f) { if (Random.value < 0.4f) return 0; n = Random.Range(1f, 2.5f); }      // crumpled where it lay
                else if (d.impact < 60f) n = Random.Range(1.5f, 3f) * bigger;
                else n = Random.Range(2.5f, 4.5f) * bigger;                                                // smashed and sprayed on ahead
            }
            else if (d.cause == Cause.GForce || d.cause == Cause.Pressure)
            {
                if (Random.value < 0.15f) return 0;
                n = Random.Range(1f, 3.2f);
            }
            else
            {
                if (pl.radius > 0.3f && Random.value < 0.2f) return 0;
                n = Random.Range(1f, 3f) * Mathf.Sqrt(bigger);
            }
            if (d.size < 0.35f || d.dry < 0.02f) { if (Random.value < 0.5f) return 0; n *= 0.5f; }           // small things mostly just vanish
            return Mathf.Clamp(Mathf.RoundToInt(n * Mathf.Min(1.5f, Settings.Quality)), 0, 10);
        }

        /// <summary>Break up a part or two a frame, so that a whole rocket coming apart does not stall the game.</summary>
        void BreakSome()
        {
            float until = Time.realtimeSinceStartup + 0.002f;
            while (toBreak.Count > 0 && Time.realtimeSinceStartup < until)
            {
                Job job = toBreak.Dequeue();
                try { Break(job.plan, job.part, job.count); }
                catch (Exception ex) { if (Settings.Log) Addon.Log("could not break a part up: " + ex.Message); }
            }
        }

        void Break(Plan pl, Death d, int count)
        {
            bool carried = d.fuel + d.oxidizer + d.solid + d.mono > 5.0;
            bool fiery = pl.radius > 0.3f && !pl.underwater;
            bool smashed = (d.cause == Cause.Crash || d.cause == Cause.Collision) && d.impact >= 60f;
            bool gentle = d.cause == Cause.GForce || d.cause == Cause.Pressure || ((d.cause == Cause.Crash || d.cause == Cause.Collision) && d.impact < 15f && !fiery);
            bool burnedUp = d.cause == Cause.Overheat || d.cause == Cause.Exhaust;
            Vector3 going = d.going, centre = pl.at;
            float floor = hasGround ? GroundAt(d.at.x, d.at.z) : float.MinValue;
            bool onGround = hasGround && d.at.y - floor < d.size + 2f;
            // (since 0.14.2: a big part is cut into sections that are all of it, thrown less and turning slower, see BigSpan)
            float span = Span(d);
            bool big = span > BigSpan;
            Shell main = big ? MainShell(d) : null;
            List<Slab> sections = big ? CutSections(main, count, carried) : null;
            if (big && sections == null) big = false;
            if (big && Settings.Log) Addon.Log(d.name + ", " + (2f * span).ToString("F0") + " m long, broke into " + sections.Count + (carried ? " strips" : " sections"));

            for (int k = 0; k < count && piecesAlive < MostPieces; k++)
            {
                Shell shell = d.shells[Random.Range(0, Mathf.Min(d.shells.Count, k == 0 ? 1 : d.shells.Count))];      // the first piece is always of the main body
                // Violent ends make small pieces; gentle ones leave big ones.
                float share = smashed || (fiery && carried) ? Random.Range(0.18f, 0.42f) : burnedUp ? Random.Range(0.12f, 0.3f) : Random.Range(0.3f, 0.62f);
                Piece piece = big ? (k < sections.Count ? Section(main, sections[k]) : null) : Tear(shell, share);
                if (piece == null) continue;

                Vector3 away = piece.x - centre;
                away = away.sqrMagnitude > 0.01f ? away.normalized : Random.onUnitSphere;
                away = (away + Random.onUnitSphere * 0.6f).normalized;
                if (onGround && away.y < 0.1f) away.y = Mathf.Abs(away.y) + 0.2f;
                float thrown;
                if (burnedUp) thrown = Random.Range(1f, 6f);
                else if (fiery && carried) thrown = (4f + 3.5f * Mathf.Sqrt(pl.radius)) * Random.Range(0.4f, 1.6f);
                else if (fiery) thrown = (2f + 2f * Mathf.Sqrt(pl.radius)) * Random.Range(0.3f, 1.3f);       // blown off by somebody else's fire
                else if (gentle) thrown = Random.Range(0.3f, 2.5f);
                else thrown = Random.Range(1.5f, 5f) + d.impact * Random.Range(0.03f, 0.12f);
                // (a big part's sections are heavy: the same blow throws a section as much slower as it is wider, the square root for
                // the share of the blast's push it takes as it grows)
                if (big) thrown *= Mathf.Sqrt(BigSpan / span);
                // (p132, Tune.WreckHeavy: the whole of the part's speed, the throw adding to it; 0 = 55 to 100 per cent of it)
                bool heavy = SmokeLab.Tune.WreckHeavy > 0.5f;
                Vector3 carriedOn = heavy ? going : going * Random.Range(0.55f, 1f);
                if (onGround && (d.cause == Cause.Crash || d.cause == Cause.Collision) && carriedOn.y < 0f)
                {
                    // It hit the ground: what is left skips on along it and up, with much of the speed gone.
                    carriedOn.y = -carriedOn.y * Random.Range(0.15f, 0.5f);
                    carriedOn.x *= Random.Range(0.35f, 0.8f);
                    carriedOn.z *= Random.Range(0.35f, 0.8f);
                }
                piece.v = carriedOn + away * thrown;
                float tumble = gentle ? Random.Range(0.3f, 2f) : Random.Range(2f, 9f) + thrown * 0.15f;
                if (big) tumble *= Mathf.Clamp01(2f / piece.reach);                  // (a section tens of metres across turns over in seconds, not in a fraction of one)
                piece.spin = Random.onUnitSphere * tumble;
                if (big && hasGround)
                {
                    // (a section with nothing under it near the ground, as the top of a hull standing on end, falls over as a felled
                    // tree does about its foot: turning at about the rate a stick of its height falls with, its middle going out as
                    // fast as that turning carries it. Without that the sections of a standing hull fell straight down into one another,
                    // nothing here stopping one piece going through another, and stood as one tower. A section on the ground is pushed
                    // on its side by the blast and held at its foot by the ground: it tips away from the part's middle, its top going
                    // about as fast as it is thrown.)
                    Ends(piece, out float clear, out float high);
                    var outward = new Vector3(away.x, 0f, away.z);
                    if (outward.sqrMagnitude < 0.01f) { float a = Random.value * 2f * Mathf.PI; outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
                    outward.Normalize();
                    if (clear > 1f && clear < 2.2f * span + 2f)
                    {
                        float rate = Mathf.Sqrt(9.81f / Mathf.Max(2f, high)) * Random.Range(0.5f, 0.9f);
                        piece.spin = Vector3.Cross(Vector3.up, outward) * rate + piece.spin * 0.2f;
                        piece.v += outward * (0.5f * high * rate * Random.Range(0.6f, 1f));
                    }
                    else if (onGround)
                        piece.spin = Vector3.Cross(Vector3.up, outward) * (thrown / Mathf.Max(1f, high)) * Random.Range(0.8f, 1.6f) + piece.spin * 0.3f;
                }
                if (heavy)
                {
                    // (p132: the air holds a piece back by its part's mass for its size. The part's dry mass over the surface of a
                    // ball of its rough radius is what a patch of it weighs to the square metre; tumbling, a patch shows the air
                    // half its face at a drag coefficient of about 1.2: drag over mass 0.3 rho / sigma a metre, sea level's rho
                    // 1.225 times air. A tank's skin (20 kg/m2) 0.018, an engine (200) 0.002, a fin (6.6) 0.056; 0.6 to 1.5 for
                    // its shape and how it turns)
                    float sigma = Mathf.Clamp(1000f * d.dry / (4f * Mathf.PI * d.size * d.size), 3f, 400f);
                    piece.slows = vacuum ? 0f : 0.37f * Mathf.Min(1.5f, air) / sigma * Random.Range(0.6f, 1.5f);
                }
                else piece.slows = vacuum ? 0f : Random.Range(0.02f, 0.07f) * Mathf.Min(1.5f, air) / Mathf.Max(0.3f, piece.reach);
                piece.life = big ? Random.Range(70f, 110f) : Random.Range(28f, 50f);
                // Burning, or just hot from the fire it came out of. (Since 2026-11-30, in air with no oxygen only with solid propellant
                // on it, which has its own oxidiser in it: elsewhere it is its paint and what fuel it is wet with that burn.)
                if (fiery && (carried || Random.value < 0.4f) && !vacuum && (pl.oxygen || d.solid > 5.0) && Random.value < 0.55f)
                {
                    piece.burns = Random.Range(1.2f, 5f) * (d.solid > 5.0 ? 1.8f : 1f);
                    piece.white = d.solid > d.fuel;
                    piece.tint = (byte)pl.tint;
                    piece.trail = Mathf.Clamp(piece.reach * 0.35f, 0.15f, 0.55f);
                }
                piece.heat = burnedUp ? 1f : fiery ? Random.Range(0.1f, 0.6f) : smashed ? Random.Range(0f, 0.2f) : 0f;
                // (since 0.14.2: a blast's flash does not heat a section tens of metres across to glowing, nor its soot blacken all of
                // it; only a part that died of heat glows: the first flight of a 45 m hull showed it orange from end to end)
                if (big && !burnedUp) piece.heat = 0f;
                Blacken(piece, burnedUp ? 0.3f : big ? Random.Range(0.7f, 0.9f) : fiery ? Random.Range(0.25f, 0.7f) : Random.Range(0.75f, 1f));
                pieces.Add(piece);
                piecesAlive++;
            }
        }

        /// <summary>Cut a patch out of a mesh: the triangles within reach of one picked at random, made into an object of their own.</summary>
        Piece Tear(Shell shell, float share)
        {
            Matrix4x4 m = shell.local;
            var size = new Vector3(((Vector3)m.GetColumn(0)).magnitude, ((Vector3)m.GetColumn(1)).magnitude, ((Vector3)m.GetColumn(2)).magnitude);
            if (size.x < 1e-4f || size.y < 1e-4f || size.z < 1e-4f) return null;
            Mesh mesh = CutPatch(shell, share, size, out Vector3 centre, out float reach);
            if (mesh == null) return null;

            var piece = new Piece { mesh = mesh, size = size, reach = Mathf.Max(0.1f, reach) };
            piece.holder = new GameObject("VolumetricExplosions piece") { layer = 0 };
            piece.tf = piece.holder.transform;
            piece.tf.SetParent(t, false);
            piece.x = m.MultiplyPoint3x4(centre);
            piece.turn = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
            piece.tf.localPosition = piece.x;
            piece.tf.localRotation = piece.turn;
            piece.tf.localScale = size;
            piece.holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.material = new Material(shell.material);
            piece.holder.AddComponent<MeshRenderer>().sharedMaterial = piece.material;
            return piece;
        }

        /// <summary>
        /// The patch itself: the triangles within a share of the mesh's longest side of one picked at random, with corners
        /// of their own about their middle (given back, in the mesh's units) and a second face on the back so that the
        /// inside shows too; and how far its furthest corner is from that middle at this scale. Null if there is too
        /// little of it. (Taken out of Tear on 2026-12-04 for the simulated air's burning fragments too: BrandPiece, p96.)
        /// </summary>
        internal static Mesh CutPatch(Shell shell, float share, Vector3 size, out Vector3 centre, out float reach)
        {
            centre = Vector3.zero; reach = 0f;
            Reading r = Reading.Of(shell.mesh);
            int triangles = r.triangles.Length / 3;
            if (triangles < 4) return null;
            Bounds box = shell.mesh.bounds;
            // How far the patch reaches, in the mesh's own units: a share of its longest side.
            float within = Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z)) * share;
            int seed = Random.Range(0, triangles) * 3;
            Vector3 middle = (r.points[r.triangles[seed]] + r.points[r.triangles[seed + 1]] + r.points[r.triangles[seed + 2]]) / 3f;

            var picked = new List<int>(256);
            float within2 = within * within;
            for (int n = 0; n < r.triangles.Length; n += 3)
            {
                Vector3 c = (r.points[r.triangles[n]] + r.points[r.triangles[n + 1]] + r.points[r.triangles[n + 2]]) / 3f;
                if ((c - middle).sqrMagnitude > within2) continue;
                picked.Add(n);
                if (picked.Count >= 500) break;
            }
            if (picked.Count < 2) return null;

            // Give the patch its own list of corners, and a second face on the back so that the inside shows too.
            r.stamp++;
            var corners = new List<int>(picked.Count * 2);
            for (int n = 0; n < picked.Count; n++)
                for (int k = 0; k < 3; k++)
                {
                    int v = r.triangles[picked[n] + k];
                    if (r.map[v] >> 12 != r.stamp || corners.Count <= (r.map[v] & 4095) || corners[r.map[v] & 4095] != v)
                    {
                        if (corners.Count >= 4095) continue;
                        r.map[v] = (r.stamp << 12) | corners.Count;
                        corners.Add(v);
                    }
                }
            int count = corners.Count;
            var points = new Vector3[count * 2];
            var normals = new Vector3[count * 2];
            var uv = new Vector2[count * 2];
            Vector4[] tangents = r.tangents != null ? new Vector4[count * 2] : null;
            for (int n = 0; n < count; n++) centre += r.points[corners[n]];
            centre /= count;
            for (int n = 0; n < count; n++)
            {
                int v = corners[n];
                Vector3 at = r.points[v] - centre;
                points[n] = points[n + count] = at;
                reach = Mathf.Max(reach, Vector3.Scale(at, size).magnitude);
                Vector3 normal = r.normals != null ? r.normals[v] : Vector3.up;
                normals[n] = normal;
                normals[n + count] = -normal;
                if (r.uv != null) uv[n] = uv[n + count] = r.uv[v];
                if (tangents != null) tangents[n] = tangents[n + count] = r.tangents[v];
            }
            var faces = new List<int>(picked.Count * 6);
            for (int n = 0; n < picked.Count; n++)
            {
                int a = Corner(r, corners, r.triangles[picked[n]]), b = Corner(r, corners, r.triangles[picked[n] + 1]), c = Corner(r, corners, r.triangles[picked[n] + 2]);
                if (a < 0 || b < 0 || c < 0) continue;
                faces.Add(a); faces.Add(b); faces.Add(c);
                faces.Add(a + count); faces.Add(c + count); faces.Add(b + count);
            }
            if (faces.Count < 6) return null;

            var mesh = new Mesh { name = "VolumetricExplosions piece" };
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.uv = uv;
            if (tangents != null) mesh.tangents = tangents;
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static int Corner(Reading r, List<int> corners, int vertex)
        {
            int at = r.map[vertex];
            if (at >> 12 != r.stamp) return -1;
            at &= 4095;
            return at < corners.Count && corners[at] == vertex ? at : -1;
        }

        /// <summary>Blacken a piece (1 is untouched, 0 black) and set how hot it glows.</summary>
        static void Blacken(Piece piece, float clean)
        {
            Material material = piece.material;
            if (material.HasProperty("_Color"))
            {
                Color c = material.GetColor("_Color");
                material.SetColor("_Color", new Color(c.r * clean, c.g * clean * 0.97f, c.b * clean * 0.93f, c.a));
            }
            piece.glows = material.HasProperty("_TemperatureColor");
            if (piece.glows) material.SetColor("_TemperatureColor", new Color(1f, 0.32f, 0.05f, piece.heat));
        }

        static readonly Vector3[] boxNow = new Vector3[8];
        static readonly float[] boxIn = new float[8];

        /// <summary>
        /// (since 0.14.2) A big section meeting the ground. It stands on the lowest corners of its box, not on its middle: a long
        /// one stood on its middle sank half into the ground or hung over it. A thin-walled section tens of metres long crumples
        /// where it hits rather than bouncing, so little of its fall is left after the blow. Then its weight turns it about what
        /// it stands on (one corner or an edge: its middle is not over them), the ground's friction slowing the turning, until it
        /// lies on three corners or more: a face. It never turns by itself, only by its weight; what it was doing when it landed
        /// carries on.
        /// </summary>
        void Settle(Piece piece, float dt)
        {
            Bounds box = piece.mesh.bounds;
            float deepest = float.MinValue;
            for (int k = 0; k < 8; k++)
            {
                var corner = new Vector3((k & 1) == 0 ? box.min.x : box.max.x, (k & 2) == 0 ? box.min.y : box.max.y, (k & 4) == 0 ? box.min.z : box.max.z);
                boxNow[k] = piece.x + piece.turn * Vector3.Scale(corner, piece.size);
                boxIn[k] = GroundAt(boxNow[k].x, boxNow[k].z) - boxNow[k].y;      // how far into the ground the corner is
                deepest = Mathf.Max(deepest, boxIn[k]);
            }
            if (deepest < 0f) { piece.grounded = false; return; }      // every corner above the ground: falling yet
            piece.x.y += deepest;
            if (!piece.grounded && piece.v.y < -2.5f)
            {
                piece.v.y = -piece.v.y * Random.Range(0.02f, 0.08f);
                piece.v.x *= 0.4f; piece.v.z *= 0.4f;
                piece.spin *= 0.3f;
            }
            else piece.v.y = Mathf.Max(piece.v.y, 0f);
            float rubs = 1f / (1f + 3f * dt);
            piece.v.x *= rubs; piece.v.z *= rubs;
            piece.grounded = true;
            piece.onGround += dt;

            // What it stands on: the corners within a few hundredths of its size of the deepest.
            float near = 0.03f * piece.reach + 0.05f;
            Vector3 on = Vector3.zero;
            int count = 0, first = -1, second = -1;
            for (int k = 0; k < 8; k++)
            {
                if (boxIn[k] < deepest - near) continue;
                on += boxNow[k];
                if (first < 0) first = k; else if (second < 0) second = k;
                count++;
            }
            on /= count;
            on.y += deepest;
            piece.pivot = on;
            float speed = piece.v.magnitude, turning = piece.spin.magnitude;
            if ((count >= 3 && speed < 1f && turning < 0.15f) || piece.onGround > 12f)
            {
                piece.resting = true;
                piece.grounded = false;
                piece.v = Vector3.zero;
                piece.spin = Vector3.zero;
                piece.life = Mathf.Min(piece.life, piece.age + Random.Range(50f, 80f));
                return;
            }
            if (count >= 3)
            {
                // Lying on a face: the ground holds its turning back hard.
                piece.spin *= 1f / (1f + 6f * dt);
                return;
            }
            // On a corner or an edge its weight turns it over about them, a turning a metre-long rod's of its own reach would
            // add to (per kilogram; nothing balances for ever, so its middle is taken a hundredth of its reach off at random).
            Vector3 arm = piece.x - on;
            arm.x += Random.Range(-0.01f, 0.01f) * piece.reach;
            arm.z += Random.Range(-0.01f, 0.01f) * piece.reach;
            var weight = new Vector3(gravity * arm.z, 0f, -gravity * arm.x);
            if (count == 2)
            {
                Vector3 edge = (boxNow[second] - boxNow[first]).normalized;
                weight = edge * Vector3.Dot(weight, edge);
            }
            piece.spin += weight / (arm.sqrMagnitude + piece.reach * piece.reach / 3f) * dt;
            piece.spin *= 1f / (1f + 0.8f * dt);
        }

        void Pieces(float dt)
        {
            BreakSome();
            float every = 1f / (22f * Mathf.Clamp(Settings.Quality * Air.Room(), 0.15f, 1.5f));
            float lasts = Mathf.Max(0.3f, Settings.Smoke);
            for (int n = pieces.Count - 1; n >= 0; n--)
            {
                Piece piece = pieces[n];
                piece.age += dt;
                float left = piece.life - piece.age;
                if (left <= 0f || piece.x.sqrMagnitude > 3000f * 3000f)
                {
                    Remove(piece);
                    pieces.RemoveAt(n);
                    continue;
                }
                Vector3 was = piece.x;          // (where it was as the step began: its trail is laid along the way, below)
                if (!piece.resting)
                {
                    piece.v.y -= gravity * dt;
                    float speed = piece.v.magnitude;
                    piece.v *= 1f / (1f + piece.slows * speed * dt);
                    piece.x += piece.v * dt;
                    float turned = piece.spin.magnitude;
                    if (turned > 1e-3f)
                    {
                        Quaternion by = Quaternion.AngleAxis(turned * dt * Mathf.Rad2Deg, piece.spin / turned);
                        piece.turn = by * piece.turn;
                        if (piece.grounded) piece.x = piece.pivot + by * (piece.x - piece.pivot);      // (a big section on the ground turns about what it stands on)
                    }
                    if (hasGround && piece.big) Settle(piece, dt);
                    else if (hasGround)
                    {
                        float floor = GroundAt(piece.x.x, piece.x.z) + piece.reach * 0.25f;
                        if (piece.x.y < floor)
                        {
                            piece.x.y = floor;
                            if (piece.v.y < -2.5f || new Vector2(piece.v.x, piece.v.z).sqrMagnitude > 9f)
                            {
                                // It bounces, losing most of its speed, and tumbles another way.
                                piece.v.y = -piece.v.y * Random.Range(0.15f, 0.4f);
                                piece.v.x *= 0.55f; piece.v.z *= 0.55f;
                                piece.spin = piece.spin * 0.4f + Random.onUnitSphere * Mathf.Min(6f, speed * 0.3f);
                            }
                            else
                            {
                                piece.resting = true;
                                piece.v = Vector3.zero;
                                piece.life = Mathf.Min(piece.life, piece.age + (piece.big ? Random.Range(50f, 80f) : Random.Range(18f, 35f)));
                            }
                        }
                    }
                    piece.tf.localPosition = piece.x;
                    piece.tf.localRotation = piece.turn;
                }
                if (left < 2f) piece.tf.localScale = piece.size * (left / 2f);       // it shrinks away at the end
                if (piece.glows && piece.heat > 0f)
                {
                    piece.heat = Mathf.Max(0f, piece.heat - (dt + skip) * (vacuum ? 0.06f : 0.14f));      // (and it burns out by the game's clock on rails; how long it lies there still goes by Unity's: see SiteWarp.cs)
                    piece.material.SetColor("_TemperatureColor", new Color(1f, 0.32f, 0.05f, piece.heat));
                }
                if (piece.burns > 0f && time - fluidAt < 30f)
                {
                    // (since 2026-11-24: in a patch whose blasts' fire and smoke the simulated air makes, a burning piece's smoke and
                    // heat are that air's too, said to it where the piece is: see Fluid/Lab.cs)
                    piece.burns -= dt;
                    Vector3d here = frame.ToWorld(piece.x);
                    Lab.Burning(here, (Vector3)(frame.ToWorld(piece.x + piece.v) - here), piece.trail, piece.white, piece.resting ? 0.5f : 1f, piece.tf != null ? piece.tf.GetInstanceID() : 0);
                }
                else if (piece.burns > 0f)
                {
                    piece.burns -= dt + skip;
                    piece.due -= dt;
                    // (Since 2026-11-23, as a blast's thrown pieces have been since 2026-11-16 (Pieces): a piece in flight lays as many
                    // puffs as it takes for them to touch, up to 120 a second, each where the piece was when it fell due; and where the
                    // air is full its trail shorter and its puffs wider, not fewer (see Laying). At 22 a second, every puff of a step at
                    // the place the piece had got to by its end, and a fifth as many in a crash's fire, a piece flying at 30 m/s left a
                    // string of dark beads a metre and a half apart and more: seen in ksp-volumetric-explosions issue 3's pictures of
                    // 2026-11-22. Settings.TestTrail 1 or 3, or 2 for this alone: as until then.)
                    bool beads = Settings.TestTrail == 1f || Settings.TestTrail == 2f || Settings.TestTrail == 3f;
                    float laid = every, wide = 1f, shorter = 1f;
                    if (!piece.resting && !beads && Settings.TestSoot < 1f)
                        laid = 1f / Laying(piece.v.magnitude, 0.9f * piece.trail, 22f, 120f, out wide, out shorter);
                    for (int more = 0; piece.due <= 0f; more++)
                    {
                        float back = beads || dt <= 0f ? 0f : Mathf.Clamp01(-piece.due / dt);
                        piece.due += piece.resting ? every * 2.5f : laid;
                        if (more >= 12) { piece.due = Mathf.Max(piece.due, 0f); break; }
                        Vector3 at = piece.x + (was - piece.x) * back;
                        if (!Trail(at.x, at.y, at.z, piece.v.x, piece.v.y, piece.v.z, piece.trail, piece.tint, piece.white, lasts, wide, shorter)) break;
                    }
                    // (the flame at its head while it flies: see Head)
                    if (!piece.resting && piece.v.sqrMagnitude > 1f && Settings.TestSoot < 1f && Settings.TryX != 0f)
                        Head(piece.x.x, piece.x.y, piece.x.z, piece.v.x, piece.v.y, piece.v.z, piece.trail, piece.tint);
                }
            }
        }

        void Remove(Piece piece)
        {
            if (piece.holder != null) UnityEngine.Object.Destroy(piece.holder);
            if (piece.mesh != null) UnityEngine.Object.Destroy(piece.mesh);
            if (piece.material != null) UnityEngine.Object.Destroy(piece.material);
            piecesAlive = Mathf.Max(0, piecesAlive - 1);
        }

        void RemovePieces()
        {
            foreach (Piece piece in pieces) Remove(piece);
            pieces.Clear();
            toBreak.Clear();
        }
    }
}
