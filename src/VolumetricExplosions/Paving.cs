using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace VolumetricExplosions
{
    /// <summary>
    /// (2027-01-01) The ground one drives and stands on stays whole: the lengths of the runway, the floor of the launch pad, and every runway, launch pad and piece of paving that
    /// Kerbal Konstructs puts down (a launch site of a pack such as Tundra's Space Center is made of nothing else). The game swaps a whole piece for a ready-made ruin, wherever on
    /// it the blow landed: a field of slabs a hundred meters long for a length of runway, and up to fifty copies of the old launch pad's gray ruin for anything of Kerbal
    /// Konstructs', which hang in the air where the ground falls away. It writes the ruin into the save too, where it lies for good unless somebody repairs it.
    ///
    /// Pieces of the space center itself are known by their names and take any blow from the start. Of everything else the game says when a piece begins to fall, before anything
    /// of it has been swapped: whether it is ground is looked at then (Floor), and if it is, it stands again within the same step of the physics. So nothing is gone through ahead
    /// for the hundreds of pieces such a pack has, and it makes no difference what brought the piece down: a crash, a blast, or a bomb of BD Armory's.
    /// Buildings, towers, tanks and lights fall as they always have. Only what Kerbal Konstructs leaves of its own is put right: see Ruin.
    ///
    /// Fragmentation and Volumetric Explosions each have this file, the same but for its namespace (tools/checks/twins.py), since either may be played without the other.
    /// </summary>
    public abstract class Paving : MonoBehaviour
    {
        /// <summary>Whether the ground is to stay whole at all: the mod's own switch.</summary>
        protected abstract bool Wanted();
        protected abstract void Say(string text);

        // (the blow a piece takes is counted against this many times what it stands in the game, 500: nothing comes near it)
        internal const float Never = 1e15f;
        static readonly float[] looks = { 0f, 1f, 4f, 12f };        // (seconds into the scene: the space center's pieces come with it, those of far launch sites a little after)
        readonly List<DestructibleBuilding> stood = new List<DestructibleBuilding>();
        int look;
        float began;
        bool busy;

        void Start()
        {
            if (!Wanted()) { enabled = false; return; }
            began = Time.realtimeSinceStartup;
            DestructibleBuilding.OnLoaded.Add(Loaded);
            GameEvents.OnKSCStructureCollapsing.Add(Falling);
        }
        void OnDestroy() { DestructibleBuilding.OnLoaded.Remove(Loaded); GameEvents.OnKSCStructureCollapsing.Remove(Falling); }

        // (the game's events want a method of an object: with a static one an error went into the log at the start of every flight)
        void Loaded(DestructibleBuilding b) { if (!busy) One(b); }

        void Update()
        {
            Tell();
            float now = Time.realtimeSinceStartup;
            if (look < looks.Length && now - began >= looks[look])
            {
                look++;
                foreach (DestructibleBuilding b in FindObjectsOfType<DestructibleBuilding>()) One(b);
            }
            // (of a launch site far away the game says that it is there while there is no land under it yet: seen to when one comes near)
            if (late.Count == 0 || now < next) return;
            next = now + 4f;
            Vector3 here = FlightGlobals.ActiveVessel != null ? FlightGlobals.ActiveVessel.transform.position : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            for (int n = late.Count - 1; n >= 0; n--)
            {
                DestructibleBuilding b = late[n];
                if (b != null && b.gameObject.activeInHierarchy && (b.transform.position - here).sqrMagnitude > 2500f * 2500f) continue;
                late.RemoveAt(n);
                if (b != null && b.gameObject.activeInHierarchy) One(b);
            }
        }
        readonly List<DestructibleBuilding> late = new List<DestructibleBuilding>();
        readonly Dictionary<int, int> tries = new Dictionary<int, int>();
        float next;
        void Later(DestructibleBuilding b)
        {
            tries.TryGetValue(b.GetInstanceID(), out int n);
            if (n >= 8 || late.Contains(b)) return;
            tries[b.GetInstanceID()] = n + 1;
            late.Add(b);
        }
        void FixedUpdate() { if (stood.Count > 0) Tell(); }

        void One(DestructibleBuilding b)
        {
            if (b == null) return;
            bool center = Center(b);
            if (center && b.impactMomentumThreshold < Never) b.impactMomentumThreshold = Never;
            // (IsIntact, not IsDestroyed: that one stays false after a collapse)
            if (b.IsIntact || !center && (b.id ?? "").StartsWith("SpaceCenter/", StringComparison.Ordinal)) return;
            if (!center && Marked(b) is Transform ready) { Show(ready, true); return; }
            busy = true;
            try
            {
                // (a ruin out of the save. What it was before can only be seen with it standing: of a pack's pieces those that are no ground are laid down again)
                var was = new ConfigNode();
                if (!center) b.Save(was);
                b.Reset();
                if (!center) { Physics.SyncTransforms(); if (!Floor(b)) { int n = Ruin(b, false); b.Load(was); if (!sure || n == NoLand) Later(b); return; } }
                b.impactMomentumThreshold = Never;
                stood.Add(b);
                Say(b.name + " lay in ruins and is put back up");
            }
            finally { busy = false; }
        }

        /// <summary>
        /// A piece begins to fall. The game has marked it as fallen and set its ruin going, which comes a moment later: ground is stopped here, before the game writes the save it
        /// makes at every collapse.
        /// </summary>
        void Falling(DestructibleBuilding b)
        {
            try
            {
                if (b == null || b.IsIntact) return;
                if (!Is(b)) { int piles = Ruin(b, true); if (piles >= 0) Say(b.name + " falls, and leaves " + piles + " piles of rubble on the ground"); return; }
                b.StopAllCoroutines();          // (its sinking, and the word that it is over)
                b.Reset();
                b.impactMomentumThreshold = Never;
                Clear(b);
                stood.Add(b);
                Say(b.name + " stays whole");
            }
            catch (Exception e) { Say("a piece that falls could not be seen to: " + e.Message); }
        }

        /// <summary>The cloud of a building coming down, which nothing did: taken away again, all of them (a long runway of Kerbal Konstructs' begins fifty).</summary>
        static void Clear(DestructibleBuilding b)
        {
            Vector3 at = b.FxTarget != null ? b.FxTarget.position : b.transform.position;
            foreach (VFXSequencer v in FindObjectsOfType<VFXSequencer>())
                if (v != null && v.name.EndsWith("(Clone)", StringComparison.Ordinal) && ((v.transform.position - at).sqrMagnitude < 1f || (v.transform.position - b.transform.position).sqrMagnitude < 1f)) Destroy(v.gameObject);
        }

        /// <summary>Those that heard it fall are told that it stands, after all of them have heard: the runway has one smooth floor for wheels, which the game takes away as soon as a length of it goes.</summary>
        void Tell()
        {
            for (int n = 0; n < stood.Count; n++) if (stood[n] != null) try { GameEvents.OnKSCStructureRepaired.Fire(stood[n]); } catch (Exception) { }
            stood.Clear();
        }

        // ------------------------------------------------------------ what is left of the rest

        const string Pile = "rubble on the ground";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly FieldInfo begins = typeof(DestructibleBuilding.CollapsibleObject).GetField("stPos", Any), ends = typeof(DestructibleBuilding.CollapsibleObject).GetField("endPos", Any);
        static readonly List<Vector3> high = new List<Vector3>();
        static readonly List<Vector2> laid = new List<Vector2>();

        // (the game's own pile of rubble, 22 by 27 meters and 5 high: of the tanks beside its launch pad, and of everything of Kerbal Konstructs')
        static GameObject rubble;
        static void Rubble(NestedPrefabSpawner s)
        {
            if (s == null || s.Prefabs == null) return;
            foreach (NestedPrefabSpawner.NestedPrefab q in s.Prefabs) if (q != null && q.prefab != null && q.prefab.name == "Wreck_RubblePile") rubble = q.prefab;
        }

        const string Stays = "floor that stays";
        const string Mark = "seen to by Paving";        // (the same in both mods: with both of them, one sees to a piece)
        const int NotOurs = -1, NoLand = -2;
        static readonly List<MeshFilter> faces = new List<MeshFilter>();

        /// <summary>
        /// (2027-01-02) What stands in for a fallen thing of Kerbal Konstructs' is one of the game's piles of rubble, stretched to the width of the whole thing and hung six meters over its
        /// foot: a gray sheet in the air. And the thing itself sinks by a quarter of its height, and then is gone, with the concrete and the grass around it. Here the sheet never comes.
        /// What is floor stays and carries: the apron, the halls' floors, the skirt of grass down to the land. The rest goes down until nothing of it is over the floor, and leaves the
        /// same rubble lying where it stood, as large as the game has it, in as many piles as so much building makes: a fifth of the room it took up. Nothing is left of masts, lights
        /// and fences. Gives the number of piles, or less than none: it is not of Kerbal Konstructs', or there is no land to be seen under it yet.
        /// </summary>
        static int Ruin(DestructibleBuilding b, bool falls)
        {
            if (b.CollapsibleObjects == null || (b.id ?? "").StartsWith("SpaceCenter/", StringComparison.Ordinal)) return NotOurs;
            if (Marked(b) is Transform ready) return Show(ready, !falls, b);
            GameObject holder = null, whole = null;
            foreach (DestructibleBuilding.CollapsibleObject c in b.CollapsibleObjects)
            {
                GameObject r = c != null ? c.replacementObject : null;
                if (r == null || c.collapseObject == null || !r.name.StartsWith("wreck_", StringComparison.Ordinal)) continue;
                foreach (NestedPrefabSpawner s in r.GetComponentsInChildren<NestedPrefabSpawner>(true)) Rubble(s);
                // (the sheet itself, or what is to bring it)
                foreach (Transform each in r.transform) each.gameObject.SetActive(false);
                if (holder == null) { holder = r; whole = c.collapseObject; }
            }
            if (holder == null) return NotOurs;
            // (what brings the rubble is gone once it has: of a piece that fell earlier in the game or came down out of a save, another's tells)
            if (rubble == null) foreach (NestedPrefabSpawner s in Resources.FindObjectsOfTypeAll<NestedPrefabSpawner>()) if (rubble == null) Rubble(s);
            if (rubble == null || !Reach(b) || Around(b) < 8) return NoLand;
            new GameObject(Mark).transform.SetParent(holder.transform, false);
            Transform hold = holder.transform;
            hold.localRotation = Quaternion.identity; hold.localScale = Vector3.one;
            Vector3 stretched = hold.lossyScale, size = most - least;
            hold.localScale = new Vector3(1f / Mathf.Max(Mathf.Abs(stretched.x), 1e-3f), 1f / Mathf.Max(Mathf.Abs(stretched.y), 1e-3f), 1f / Mathf.Max(Mathf.Abs(stretched.z), 1e-3f));

            // ---- its floor: the lowest wide sheet of it, unless that is a roof
            float level = float.NaN, ground = float.NegativeInfinity;
            foreach (float l in land) if (l > ground) ground = l;
            whole.GetComponentsInChildren(false, faces);
            faces.RemoveAll(f => f == null || f.sharedMesh == null || !(f.GetComponent<Renderer>() is MeshRenderer m) || !m.enabled);
            foreach (MeshFilter f in faces)
            {
                Span(f, out Vector3 lo, out Vector3 hi);
                if (hi.y - lo.y < 1.5f && (hi.x - lo.x) * (hi.z - lo.z) > 0.05f * size.x * size.z && hi.y < ground + 3f && !(hi.y >= level)) level = hi.y;
            }
            // (all of it or none: nobody is to fall through a floor that can be seen)
            faces.RemoveAll(f => { Span(f, out Vector3 lo, out Vector3 hi); return !(hi.y < level + 1f); });
            if (faces.Exists(f => !f.sharedMesh.isReadable && !Painted(f))) { faces.Clear(); level = float.NaN; }
            foreach (MeshFilter f in faces)
            {
                MeshRenderer its = f.GetComponent<MeshRenderer>();
                var stays = new GameObject(Stays) { layer = 15, tag = f.gameObject.tag };
                stays.transform.SetParent(hold, false);
                stays.transform.SetPositionAndRotation(f.transform.position, f.transform.rotation);
                stays.transform.localScale = f.transform.lossyScale;
                stays.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                MeshRenderer r = stays.AddComponent<MeshRenderer>();
                r.sharedMaterials = its.sharedMaterials; r.shadowCastingMode = its.shadowCastingMode; r.receiveShadows = its.receiveShadows; r.lightProbeUsage = its.lightProbeUsage;
                if (!Painted(f)) stays.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            }
            faces.Clear();

            // ---- where it stands more than three meters over that, or over the land
            int wide = Mathf.Clamp(Mathf.CeilToInt(size.x / 5f), 3, 28), deep = Mathf.Clamp(Mathf.CeilToInt(size.z / 5f), 3, 28);
            float cell = size.x / wide * (size.z / deep), bulk = 0f, top = 0f, down = 0f;
            high.Clear(); laid.Clear();
            Vector2 middle = Vector2.zero;
            float weight = 0f;
            for (int n = 0; n < wide * deep; n++)
            {
                float x = Mathf.Lerp(least.x, most.x, (n % wide + 0.5f) / wide), z = Mathf.Lerp(least.z, most.z, (n / wide + 0.5f) / deep);
                if (!Down(from + along * x + across * z + up * (most.y + 1f), up, size.y + 2f, whole.transform, true, out RaycastHit hit)) continue;
                float over = Vector3.Dot(hit.point - from, up) - (float.IsNaN(level) ? Land(x, z) : level);
                top = Mathf.Max(top, over);
                down = Mathf.Max(down, over + 0.09f * Mathf.Sqrt(x * x + z * z));
                if (over < 3f) continue;
                high.Add(new Vector3(x, over, z));
                middle += over * new Vector2(x, z); weight += over; bulk += over * cell;
            }

            // ---- down it goes, all the way, and the floor is there from the start (what the game moves is reckoned in the space of what it hangs under)
            foreach (DestructibleBuilding.CollapsibleObject c in b.CollapsibleObjects)
            {
                if (c == null || c.collapseObject == null) continue;
                Transform under = c.collapseObject.transform.parent;
                float scale = under != null ? Mathf.Max(Mathf.Abs(under.lossyScale.y), 1e-3f) : 1f;
                c.collapseOffset = new Vector3(0f, -(down + 1f) / scale, 0f);
                c.replaceDelay = 0f;
                // (where its sinking ends the game reckons once only, as the piece is made)
                if (begins != null && ends != null) ends.SetValue(c, (Vector3)begins.GetValue(c) + c.collapseOffset);
            }
            holder.SetActive(true);
            Physics.SyncTransforms();
            float debris = 0.2f * bulk;
            if (high.Count < 2 || debris < 25f) return 0;

            // ---- the piles: one is a thousand cubic meters as the game has it. They lie close, from the middle of what stood there outward
            int piles = Mathf.Clamp(Mathf.CeilToInt(debris / 1800f), 1, 12);
            float large = Mathf.Clamp(Mathf.Pow(debris / (1060f * piles), 1f / 3f), 0.45f, 1.3f), apart = 17f * large;
            middle /= weight;
            int put = 0;
            var turns = new System.Random((b.id ?? b.name ?? "").GetHashCode());
            for (int tries = 0; put < piles && tries < 2 * piles; tries++)
            {
                int best = -1;
                float least2 = float.MaxValue;
                for (int k = 0; k < high.Count; k++)
                {
                    var at = new Vector2(high[k].x, high[k].z);
                    float d = (at - middle).sqrMagnitude * (1.6f - high[k].y / top);
                    if (d >= least2 || laid.Exists(o => (o - at).sqrMagnitude < apart * apart)) continue;
                    least2 = d; best = k;
                }
                if (best < 0) break;
                Vector3 spot = high[best];
                laid.Add(new Vector2(spot.x, spot.z));
                if (!Down(from + along * spot.x + across * spot.z + up * (most.y + 1f), up, size.y + 80f, whole.transform, false, out RaycastHit floor)) continue;
                // (not on a neighbor's roof, nor on another's rubble)
                if (floor.collider.transform.parent != null && (floor.collider.transform.parent.name == Pile || floor.collider.name == Pile)) continue;
                if (Vector3.Dot(floor.point - from, up) > (float.IsNaN(level) ? Land(spot.x, spot.z) : level) + 4f) continue;
                GameObject pile = Instantiate(rubble);
                pile.name = Pile;
                Transform t = pile.transform;
                float tall = large * Mathf.Lerp(0.8f, 1.15f, (float)turns.NextDouble());
                t.SetParent(hold, false);
                t.localScale = rubble.transform.localScale * tall;
                t.rotation = Quaternion.AngleAxis(360f * (float)turns.NextDouble(), floor.normal) * Quaternion.FromToRotation(Vector3.up, floor.normal);
                t.position = floor.point + floor.normal * (2f * tall);          // (it is five meters high about its own middle: its rim goes half a meter into the ground)
                foreach (Transform each in pile.GetComponentsInChildren<Transform>(true)) each.gameObject.layer = 15;
                pile.SetActive(true);
                put++;
            }
            return Show(hold, !falls, b);
        }

        /// <summary>The piles under a wreck are there, or come when half of the fall is over, and not at once in the midst of what still stands. Gives how many there are.</summary>
        static int Show(Transform hold, bool now, DestructibleBuilding falls = null)
        {
            int n = 0;
            foreach (Transform each in hold) if (each.name == Pile) { n++; each.gameObject.SetActive(now); }
            if (!now && n > 0 && falls != null) falls.StartCoroutine(Settles(hold));
            return n;
        }
        static IEnumerator Settles(Transform hold)
        {
            yield return new WaitForSeconds(2.5f);
            if (hold != null) Show(hold, true);
        }

        /// <summary>What stands in for a piece of Kerbal Konstructs' and has been put right before (the piece has fallen and was put up again, or the other of the two mods was first), or null.</summary>
        static Transform Marked(DestructibleBuilding b)
        {
            if (b.CollapsibleObjects != null)
                foreach (DestructibleBuilding.CollapsibleObject c in b.CollapsibleObjects)
                {
                    GameObject r = c != null ? c.replacementObject : null;
                    if (r != null && r.name.StartsWith("wreck_", StringComparison.Ordinal) && r.transform.Find(Mark) != null) return r.transform;
                }
            return null;
        }

        /// <summary>Lines and letters painted on the floor: seen, and nothing to stand on.</summary>
        static bool Painted(MeshFilter f) => Has(f.name, "line") || Has(f.name, "decal") || Has(f.name, "marking");

        /// <summary>How far a mesh reaches, by the ways along, up and across of the piece that is looked at.</summary>
        static void Span(MeshFilter f, out Vector3 lo, out Vector3 hi)
        {
            lo = Vector3.one * 1e9f; hi = -lo;
            Span(f.transform, f.sharedMesh.bounds, ref lo, ref hi);
        }
        static void Span(Transform t, Bounds box, ref Vector3 lo, ref Vector3 hi)
        {
            for (int n = 0; n < 8; n++)
            {
                Vector3 corner = t.TransformPoint(box.center + Vector3.Scale(box.extents, new Vector3((n & 1) == 0 ? -1f : 1f, (n & 2) == 0 ? -1f : 1f, (n & 4) == 0 ? -1f : 1f))) - from;
                var at = new Vector3(Vector3.Dot(corner, along), Vector3.Dot(corner, up), Vector3.Dot(corner, across));
                lo = Vector3.Min(lo, at); hi = Vector3.Max(hi, at);
            }
        }

        // ------------------------------------------------------------ what is ground

        /// <summary>Whether a piece is ground that is driven or stood on.</summary>
        internal static bool Is(DestructibleBuilding b)
        {
            if (b == null) return false;
            if (Center(b)) return true;
            if (known.TryGetValue(b.GetInstanceID(), out bool was)) return was;
            if (known.Count > 4000) known.Clear();
            bool floor = Floor(b);
            if (floor || sure) known[b.GetInstanceID()] = floor;
            return floor;
        }
        static readonly Dictionary<int, bool> known = new Dictionary<int, bool>();
        static bool sure;

        static bool Has(string s, string word) => s.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>The space center's own ground: a length of the runway, or the floor of the launch pad.</summary>
        internal static bool Center(DestructibleBuilding b)
        {
            string id = b.id ?? "", name = b.name ?? "";
            if (Has(id, "/Runway/")) return !Has(id, "light");
            return Has(id, "/LaunchPad/") && !Other(name);
        }
        static bool Other(string name) => Has(name, "tank") || Has(name, "tower") || Has(name, "flag") || Has(name, "light") || Has(name, "pipe");

        /// <summary>Whether a piece that is none of the space center's own is ground: a place craft are launched from, a copy of the space center's runway or pad, or paving.</summary>
        static bool Floor(DestructibleBuilding b)
        {
            sure = true;
            if ((b.id ?? "").StartsWith("SpaceCenter/", StringComparison.Ordinal)) return false;
            string name = b.name ?? "";
            // (Kerbal Konstructs keeps the names of the lengths in its copies of the runway and of the pad's pieces, and gives them ids of its own)
            if (name.Length == 8 && name.StartsWith("Section", StringComparison.Ordinal) || name == "End09" || name == "End27" || Has(name, "ksp_pad") && !Other(name)) return true;
            if (Has(name, "ksp_pad")) return false;
            // (a wood of Kerbal Konstructs' is one piece, up to three hundred meters wide, and all of it was gone when one rocket came down on one tree)
            if (Grows(name)) return true;
            // (and makes each place that craft start from one of the game's own launch facilities, out of the pad itself or of a small marker that stands on it)
            PSystemSetup setup = PSystemSetup.Instance;
            if (setup != null)
            {
                Vector3 up = Up(b.transform.position);
                if (setup.SpaceCenterFacilities != null)
                    foreach (PSystemSetup.SpaceCenterFacility f in setup.SpaceCenterFacilities)
                        if (f != null && f.name != "LaunchPad" && f.name != "Runway" && f.spawnPoints != null && f.spawnPoints.Length > 0 && Under(f.facilityTransform, b, up)) return true;
                if (setup.LaunchSites != null)
                    foreach (LaunchSite s in setup.LaunchSites)
                        if (s != null && Under(s.launchSiteTransform, b, up)) return true;
            }
            return Paved(b);
        }

        static bool Grows(string name) => Has(name, "tree") && !Has(name, "street") || Has(name, "forest") || Has(name, "bush") || Has(name, "palm") || Has(name, "hedge");

        static Vector3 Up(Vector3 at)
        {
            CelestialBody body = FlightGlobals.currentMainBody ?? FlightGlobals.GetHomeBody();
            return body == null ? Vector3.up : (Vector3)((Vector3d)at - body.position).normalized;
        }

        /// <summary>Whether craft that start from a place stand on this piece: the place is part of it, or the piece is the first thing under it.</summary>
        static bool Under(Transform place, DestructibleBuilding b, Vector3 up)
        {
            if (place == null) return false;
            if (place.IsChildOf(b.transform) || b.transform.IsChildOf(place)) return true;
            if ((place.position - b.transform.position).sqrMagnitude > 600f * 600f) return false;
            int n = Physics.RaycastNonAlloc(place.position + up * 3f, -up, hits, 15f, 1 << 15, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool its = false;
            for (int k = 0; k < n; k++)
                if (hits[k].distance < best && !hits[k].collider.transform.IsChildOf(place)) { best = hits[k].distance; its = hits[k].collider.transform.IsChildOf(b.transform); }
            return its;
        }

        static readonly List<Collider> shells = new List<Collider>();
        static readonly RaycastHit[] hits = new RaycastHit[32];
        const int Rows = 7;
        static readonly float[] tops = new float[Rows * Rows], land = new float[20], sorted = new float[20];
        static readonly Vector2[] beside = new Vector2[20];

        /// <summary>
        /// Whether a piece is paving: one can drive up onto it. All of its top is gentle, and where it ends it meets the land around it or goes under it. (A hall's roof may be as level,
        /// and ends high over the ground. How high the middle stands says nothing: the roads and tiles of such packs are shallow roofs, a few meters up in the middle with their edges
        /// buried. Nor does how thick the piece is: paving for uneven land goes meters down.) Looked at from above, with rays, over the piece and just outside of it.
        /// </summary>
        static bool Paved(DestructibleBuilding b)
        {
            bool any = Reach(b);
            Vector3 size = most - least;
            if (!any || Mathf.Min(size.x, size.z) < 5f || size.x * size.z < 80f) return false;
            // ---- its top, seven rays by seven
            int there = 0, gentle = 0;
            for (int n = 0; n < tops.Length; n++)
            {
                tops[n] = float.NaN;
                if (!Down(from + along * At(least.x, most.x, n % Rows) + across * At(least.z, most.z, n / Rows) + up * (most.y + 1f), up, size.y + 2f, b.transform, true, out RaycastHit hit)) continue;
                tops[n] = Vector3.Dot(hit.point - from, up);
                there++;
                if (Vector3.Dot(hit.normal, up) > 0.8f) gentle++;       // (up to some thirty-five degrees: the shoulders of a road)
            }
            if (there < 12 || gentle < 0.6f * there) return false;
            int around = Around(b);
            sure = around >= 8;
            if (around == 0) return false;
            // (three quarters up: a taller neighbor on one side of it says nothing)
            int known3 = 0;
            for (int n = 0; n < land.Length; n++) if (!float.IsNaN(land[n])) sorted[known3++] = land[n];
            Array.Sort(sorted, 0, known3);
            if (most.y - sorted[(known3 - 1) * 3 / 4] > 10f) return false;
            // ---- where it ends: the first and the last of each row and column that are there, each beside the land nearest to it
            int edges = 0, low = 0;
            for (int line = 0; line < 2 * Rows; line++)
                for (int way = -1; way <= 1; way += 2)
                    for (int k = 0; k < Rows; k++)
                    {
                        int step = way > 0 ? k : Rows - 1 - k, n = line < Rows ? line * Rows + step : step * Rows + line - Rows;
                        if (float.IsNaN(tops[n])) continue;
                        edges++;
                        if (tops[n] - Land(At(least.x, most.x, n % Rows), At(least.z, most.z, n / Rows)) < 2.5f) low++;
                        break;
                    }
            return low >= 0.55f * edges;
        }

        static float At(float least, float most, int n) => Mathf.Lerp(least, most, (n + 0.5f) / Rows);

        // (the piece looked at last: its place, the ways up, along and across it, and how far it reaches from that place by these)
        static Vector3 from, up, along, across, least, most;

        /// <summary>How far a piece reaches, from the corners of each of its shells' own boxes. False: it has none.</summary>
        static bool Reach(DestructibleBuilding b)
        {
            shells.Clear();
            b.GetComponentsInChildren(false, shells);
            from = b.transform.position; up = Up(from);
            along = Vector3.ProjectOnPlane(b.transform.right, up);
            if (along.sqrMagnitude < 0.05f) along = Vector3.ProjectOnPlane(b.transform.forward, up);
            along.Normalize();
            across = Vector3.Cross(up, along);
            least = Vector3.one * 1e9f; most = -least;
            bool any = false;
            foreach (Collider c in shells)
            {
                if (c == null || !c.enabled || c.isTrigger || !Box(c, out Bounds box)) continue;
                any = true;
                Span(c.transform, box, ref least, ref most);
            }
            return any;
        }

        /// <summary>The land around the piece that was looked at last, five places a side, two meters out: at how many of them there is any.</summary>
        static int Around(DestructibleBuilding b)
        {
            int around = 0;
            for (int n = 0; n < land.Length; n++)
            {
                float t = (n % 5 + 0.5f) / 5f;
                beside[n] = new Vector2(n < 10 ? Mathf.Lerp(least.x, most.x, t) : n < 15 ? least.x - 2f : most.x + 2f, n >= 10 ? Mathf.Lerp(least.z, most.z, t) : n < 5 ? least.z - 2f : most.z + 2f);
                land[n] = float.NaN;
                if (!Down(from + along * beside[n].x + across * beside[n].y + up * (most.y + 2f), up, most.y - least.y + 60f, b.transform, false, out RaycastHit hit)) continue;
                land[n] = Vector3.Dot(hit.point - from, up);
                around++;
            }
            return around;
        }

        /// <summary>How high the land is at the place outside of the piece that is nearest to one on it.</summary>
        static float Land(float x, float z)
        {
            float best = float.MaxValue, high = float.NegativeInfinity;
            for (int n = 0; n < land.Length; n++)
            {
                if (float.IsNaN(land[n])) continue;
                float d = (beside[n] - new Vector2(x, z)).sqrMagnitude;
                if (d < best) { best = d; high = land[n]; }
            }
            return high;
        }

        /// <summary>The first thing of the scenery under a place: of the piece itself, or of anything but it.</summary>
        static bool Down(Vector3 from, Vector3 up, float far, Transform piece, bool its, out RaycastHit first)
        {
            first = default(RaycastHit);
            float best = float.MaxValue;
            int n = Physics.RaycastNonAlloc(from, -up, hits, far, 1 << 15, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < n; k++)
                if (hits[k].distance < best && hits[k].collider.transform.IsChildOf(piece) == its) { best = hits[k].distance; first = hits[k]; }
            return best < float.MaxValue;
        }

        static bool Box(Collider c, out Bounds box)
        {
            box = default(Bounds);
            if (c is MeshCollider m) { if (m.sharedMesh == null) return false; box = m.sharedMesh.bounds; return true; }
            if (c is BoxCollider q) { box = new Bounds(q.center, q.size); return true; }
            if (c is SphereCollider s) { box = new Bounds(s.center, Vector3.one * (2f * s.radius)); return true; }
            if (c is CapsuleCollider p) { box = new Bounds(p.center, Vector3.one * Mathf.Max(p.height, 2f * p.radius)); return true; }
            return false;
        }
    }
}
