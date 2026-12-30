using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace VolumetricExplosions
{
    /// <summary>
    /// What a small moving thing leaves in the air this frame: a piece of wreckage trailing smoke, or flame and smoke. Whoever
    /// knows of it says so afresh every frame (see <see cref="Trails"/>).
    /// </summary>
    public struct Trail
    {
        public int id;                 // the same number every frame for the same thing
        public Vector3d at;            // where it is, in the scene's axes
        public Vector3d going;         // how it is moving over the ground, metres a second, in the scene's axes (as a vessel's srf_velocity)
        public float size;             // how big it is (its radius), metres
        public float smoke;            // how much smoke it gives: 0.05 a wisp, 0.3 smouldering, 1 burning hard
        public float fire;             // how much of what it gives is flame, 0 to 1 (a burning thing: flame that turns to smoke where it was)
        public float shade;            // how light the smoke is: 0.03 soot, 0.8 steam or pale dust
        public float warm;             // how brown it is: 0 grey, 1 the brown of dust or burnt kerosene
        public int tint;               // the flame's colours, as a blast's: 0 fuel, 1 solid propellant, 2 monopropellant
        public float lasts;            // seconds the smoke hangs, in thick still air
    }

    /// <summary>
    /// The way in for the smoke of many small things (the pieces of a wreck), made to cost little: each is laid as puffs straight into
    /// the patch of air it is in or near, if there is one, and never begins one of its own. (A patch is a grid worked out and drawn
    /// every frame; beginning one is work for the game's own thread. Every piece of a crash with a patch of its own would halve the
    /// frame rate; this way a hundred of them cost a few hundred particles more.) Where there is no patch near, nothing is laid.
    /// </summary>
    public static class Trails
    {
        internal struct Laid { public Vector3d last; public float due; public int seen; }

        internal static readonly List<Trail> Now = new List<Trail>(256);
        internal static bool[] taken = new bool[256];
        internal static int frame = -1;
        internal static readonly Dictionary<int, Laid> laid = new Dictionary<int, Laid>();
        static HashSet<int> tookBefore = new HashSet<int>(), tookNow = new HashSet<int>();
        static int tookFrame = -1;

        /// <summary>
        /// Say what a thing is leaving in the air this frame (when Sources.Asked is raised). True if the air took what it left the frame
        /// before: it was in or near a patch of air.
        /// </summary>
        public static bool Smoking(in Trail trail)
        {
            if (Air.Instance == null) return false;
            // (since 2026-11-24: the simulated air's, where that runs: see Fluid/Lab.cs)
            if (Lab.On) return Lab.Trail(trail);
            if (Assets.Volume == null || !Settings.Volume) return false;
            int f = Time.frameCount;
            if (f != frame)
            {
                frame = f;
                Now.Clear();
                Answering(f);
                if (laid.Count > 2000) Forget(f);
            }
            if (Now.Count >= 600) return false;
            Now.Add(trail);
            if (taken.Length < Now.Count) System.Array.Resize(ref taken, Now.Count * 2);
            taken[Now.Count - 1] = false;
            return tookBefore.Contains(trail.id);
        }

        /// <summary>
        /// (Since Level 11.) Fuel pouring out of a torn tank of a craft going through the air, not alight, this frame: so many kilograms a
        /// second from there (the scene's axes), the craft going so over the ground (as a vessel's srf_velocity), the stream so wide where it
        /// leaves the tank (its half, metres), and how much of the air the craft holds up (its drag's area, square metres: 0, a thin
        /// stream's own width goes by the air's eddies alone). The air tears the stream into a mist, which hangs behind as a white trail, as
        /// wide as the craft's wake, and dries up. The same id every frame for the same tear. False where nothing can be drawn of it: no
        /// simulated air running, hardly any air there, or going too slowly for the air to break the stream up.
        /// </summary>
        public static bool Leaking(int id, Vector3d at, Vector3d going, float kilograms, float wide, float drag) => Lab.On && Lab.Pouring(id, at, going, kilograms, wide, drag);

        internal static void Took(int id) { Answering(Time.frameCount); tookNow.Add(id); }

        // (the ids taken in the frame before are the answer given in this one: turned over by the first of a frame to ask or to tell)
        static void Answering(int f)
        {
            if (tookFrame == f) return;
            HashSet<int> swap = tookBefore; tookBefore = tookNow; tookNow = swap; tookNow.Clear(); tookFrame = f;
        }

        /// <summary>
        /// (Since Level 6.) Whether a burst said with this id (see Burst) was laid in the frame before: asked the frame after it was said,
        /// and the one after that (a burst said is laid in the frame it was said in, or in the next where no patch stepped meanwhile). For
        /// the one who said it to show its own again where Burst's promise was not kept: a patch that would have had it may be put away,
        /// or let thin away, by smoke said after it in the same frame, before it steps.
        /// </summary>
        public static bool BurstLaid(int id)
        {
            Answering(Time.frameCount);
            return tookBefore.Contains(id);
        }

        // (since Level 6: bursts said and not yet laid, each for the first patch whose step finds it in its box; see Burst)
        internal struct Queued { public Trail trail; public int puffs, frame; public bool laid; }
        internal static readonly List<Queued> Bursts = new List<Queued>(64);
        const int MostBursts = 200;

        /// <summary>(What was said before the frame before and is not laid yet will not be: no patch had it. Nor is what is laid kept.)</summary>
        internal static void Prune(int f)
        {
            if (Bursts.Count == 0 || f - Bursts[0].frame <= 1) return;
            int kept = 0;
            for (int k = 0; k < Bursts.Count; k++)
                if (!Bursts[k].laid && f - Bursts[k].frame <= 1) Bursts[kept++] = Bursts[k];
            Bursts.RemoveRange(kept, Bursts.Count - kept);
        }

        /// <summary>
        /// (Since Level 6.) A burst of so many puffs at once at trail.at (a hit's smoke: a shell striking armour, a bullet into the
        /// ground), laid only into a patch of air that is there already, as a trail is, and never beginning one. True if a patch
        /// near would take it, as the air is now, and the puffs it may have this frame are not spent: the burst is then laid when
        /// that patch next steps, in this frame if said while Sources.Asked is being answered. True is a promise: smoke said later in
        /// the same frame may put that patch away to make room before it steps, and the burst is then not laid (BurstLaid says, the frame
        /// after). False where there is none (and nothing is laid: the one who said it is to show its own). trail.id is what BurstLaid
        /// is asked by (a number of its own for each burst); going, size, smoke, fire, shade, warm,
        /// tint and lasts as for Smoking. At most 32 puffs, and fewer as the air fills: the puffs of all the trails and bursts of
        /// a frame together are capped (see Puff).
        /// </summary>
        public static bool Burst(in Trail trail, int puffs)
        {
            Air air = Air.Instance;
            if (air == null || Assets.Volume == null || !Settings.Volume || puffs <= 0) return false;
            int f = Time.frameCount;
            Prune(f);
            if (Bursts.Count >= MostBursts) return false;
            if (!air.HasTrailFor(trail)) return false;
            // (the puffs it is promised are kept from the trails' share of this frame: see Puff)
            PuffFrame();
            int may = Mathf.Min(Mathf.Min(puffs, 32), puffsLeft - held);
            if (may <= 0) return false;
            held += may;
            Bursts.Add(new Queued { trail = trail, puffs = may, frame = f });
            return true;
        }

        /// <summary>
        /// Begin a patch of air out of sight and put it away again at once. The first patch begun in a scene takes half a second and more on
        /// the game's thread (the second, a few tens of milliseconds): done while the scene is still settling, the first explosion of a crash
        /// does not stop the game. Where there is no air here, or the mod is not drawing volumes, nothing is done.
        /// </summary>
        public static void Warm(Vector3d world)
        {
            if (Air.Instance == null || Assets.Volume == null || !Settings.Volume) return;
            try
            {
                Plan plan = Plan.Where(world);
                if (plan.vacuum || plan.underwater) return;
                var site = Site.Make(plan);
                site.Dispose();
            }
            catch (System.Exception ex) { Addon.Log("could not warm up: " + ex.Message); }
        }

        // (at most so many puffs a frame for all the trails together, as the air has room: a crash's hundred pieces are a few hundred particles a
        // second, not thousands. Since 2026-11-23 so many more as the air's room shortens each puff's life, as many alive at once: see
        // Site.Laying. Settings.TestTrail 1 or 3: as until then.)
        const int MostPuffs = 120;
        static int puffFrame = -1, puffsLeft, held;          // (held: puffs promised this frame to bursts not laid yet, see Burst)
        static float asked, askedLast, left = -1f, leftLast = -1f;  // (what the trails asked for this frame and the last, and what was left for them: see Share)
        static void PuffFrame()
        {
            int f = Time.frameCount;
            if (f == puffFrame) return;
            askedLast = asked; leftLast = left; asked = 0f; left = -1f;
            puffFrame = f;
            bool before = Settings.TestTrail == 1f || Settings.TestTrail == 3f;
            puffsLeft = Mathf.RoundToInt(MostPuffs * Air.Room() / (before ? 1f : Site.Shortened()));
            held = 0;
        }

        /// <summary>
        /// (Since 2026-11-23, for Site.TakeTrails.) The share of what it asks for this frame (ASKS, puffs) that each trail may have, all
        /// alike: nine tenths of what was left for the trails in the frame before, over what they all asked for in it. Where a crash's
        /// pieces ask for more than the frame's puffs, each is laid the sparser and its puffs the wider (Site.Laying). Until then the
        /// first in the list had all it asked for and the last none: whole trails missing.
        /// </summary>
        internal static float Share(float asks)
        {
            PuffFrame();
            if (left < 0f) left = Mathf.Max(0, puffsLeft - held);
            asked += asks;
            return askedLast > 0.9f * leftLast && askedLast > 0f ? Mathf.Clamp(0.9f * Mathf.Max(leftLast, 0f) / askedLast, 0.05f, 1f) : 1f;
        }

        internal static bool Puff()
        {
            PuffFrame();
            if (puffsLeft - held <= 0) return false;
            puffsLeft--;
            return true;
        }

        /// <summary>(A puff of a burst: out of what was promised it, see Burst, or of what is left this frame where it was said in the last.)</summary>
        internal static bool BurstPuff()
        {
            PuffFrame();
            if (puffsLeft <= 0) return false;
            puffsLeft--;
            if (held > 0) held--;
            return true;
        }

        static void Forget(int f)
        {
            var old = new List<int>();
            foreach (KeyValuePair<int, Laid> pair in laid) if (f - pair.Value.seen > 120) old.Add(pair.Key);
            foreach (int id in old) laid.Remove(id);
        }
    }

    /// <summary>The fifth part of a Site: the trails of small things that are in it (see Trails).</summary>
    public sealed partial class Site
    {
        /// <summary>
        /// (Since Level 6, for Trails.Burst: as the air is now.) Whether this patch of air would take a trail's smoke at this place
        /// when it next steps, as TakeTrails has it: one that stays where it is, has smoke in it already, and holds the place in its
        /// box or near it.
        /// </summary>
        internal bool TakesTrail(in Trail tr)
        {
            if (riding || leaving || count == 0 || FlightGlobals.currentMainBody != body || nuke != null) return false;
            if (vacuum && tr.fire <= 0.01f) return false;
            frame.Refresh();
            return InTrailBox(frame.ToLocal(tr.at));
        }

        /// <summary>(In this patch's own axes.) Within its box, or near enough it: by the larger of 25 m and three tenths of its half-diagonal.</summary>
        bool InTrailBox(Vector3 at)
        {
            float mx = (bx0 + bx1) * 0.5f, my = (by0 + by1) * 0.5f, mz = (bz0 + bz1) * 0.5f;
            float hx = (bx1 - bx0) * 0.5f, hy = (by1 - by0) * 0.5f, hz = (bz1 - bz0) * 0.5f;
            float margin = Mathf.Max(25f, 0.3f * Mathf.Sqrt(hx * hx + hy * hy + hz * hz));
            return !(Mathf.Abs(at.x - mx) > hx + margin || Mathf.Abs(at.y - my) > hy + margin || Mathf.Abs(at.z - mz) > hz + margin);
        }

        /// <summary>
        /// (Since 2026-11-23, for every trail laid by a thing as it flies: a blast's thrown pieces (Pieces), a burning wreck's
        /// (Wreckage), and those other mods say (TakeTrails).) How many puffs a second a thing going SPEED lays for them to lie
        /// SPACING apart: at least LO and at most HI a second, as the air has room; WIDE how much wider each is then to be laid, so
        /// that they touch still where it may not have as many as that takes, and SHORTER how much shorter-lived, the fuller the
        /// air. (A widened puff is the fainter: see Trail and TrailPuff.)
        /// Until then the air's room thinned a trail by its puffs alone: in a big crash's fire, twenty-odd thousand particles of
        /// thirty thousand, to a fifth of them, as far apart as five: strings of dark beads across the sky, in
        /// ksp-volumetric-explosions issue 3's pictures and in the films of 2026-11-23, where the photographs of falling wreckage
        /// (Challenger's pieces, 28 January 1986) show each piece drawing one unbroken line. Now a full air shortens a trail first
        /// and widens its puffs up to twice, and only past that lays them apart. Settings.TestTrail 3: as until then. SHARE: what
        /// share of the frame's puffs the trails other mods say may have (Trails.Share), 1 for the rest.
        /// </summary>
        internal static float Laying(float speed, float spacing, float lo, float hi, out float wide, out float shorter, float share = 1f)
        {
            float q = Mathf.Clamp(Settings.Quality * Air.Room(), 0.15f, 1.5f);
            float want = speed / Mathf.Max(spacing, 0.01f);
            float most = hi * Mathf.Clamp(q, 0.4f, 1.5f) * share;
            wide = want > most ? Mathf.Min(2f, want / Mathf.Max(most, 1e-3f)) : 1f;
            shorter = Shortened();
            return Mathf.Max(lo * q * share, Mathf.Min(want, most));
        }

        /// <summary>(Since 2026-11-23.) How much shorter-lived a trail's puffs are laid as the air fills: see Laying.</summary>
        internal static float Shortened() => Mathf.Clamp(Settings.Quality * Air.Room(), 0.35f, 1f);

        /// <summary>Each trail said this frame that is in or near this patch of air, and not had by another: puffs along the way it came. And each burst said that is (see Trails.Burst): all its puffs at once.</summary>
        void TakeTrails(float dt)
        {
            List<Trail> list = Trails.Now;
            bool trails = list.Count > 0 && Trails.frame == Time.frameCount;
            if (!trails && Trails.Bursts.Count == 0 || riding || leaving || count == 0 || dt <= 0f) return;
            if (FlightGlobals.currentMainBody != body) return;
            float lasting = Mathf.Max(0.3f, Settings.Smoke);
            int f = Time.frameCount;
            // (what lies and burns under time warp lays the smoke of the time skipped as well, up to eight steps' worth, as a fire does:
            // see Warp)
            float over = Mathf.Min(dt + skip, 8f * dt);
            // (the bursts first: their puffs were promised them when they were said, see Trails.Burst)
            if (Trails.Bursts.Count > 0) TakeBursts(f, lasting);
            if (!trails) return;
            float q = Mathf.Clamp(Settings.Quality * Air.Room(), 0.15f, 1.5f);
            for (int k = 0; k < list.Count; k++)
            {
                if (Trails.taken[k]) continue;
                Trail tr = list[k];
                if (vacuum && tr.fire <= 0.01f) continue;                   // (nothing for smoke to hang in out here: only flame)
                Vector3 at = frame.ToLocal(tr.at);
                if (!InTrailBox(at)) continue;
                Trails.taken[k] = true;
                Trails.Took(tr.id);
                Vector3 going = frame.DirToLocal(tr.going);
                Trails.laid.TryGetValue(tr.id, out Trails.Laid was);
                bool begun = was.seen > 0 && f - was.seen < 30;
                Vector3 from = begun ? frame.ToLocal(was.last) : at;
                float moved = (at - from).magnitude;
                if (moved > 60f) { from = at; moved = 0f; }
                // A puff for every so much of the way (so that a fast piece leaves a trail and not a row of balls), and so many a second
                // where it is still: more for flame than for smoke, and few for a wisp.
                float size = Mathf.Clamp(tr.size, 0.05f, 2f);
                float rate = (tr.fire > 0.01f ? 14f * tr.fire : 0f) + 7f * Mathf.Clamp01(tr.smoke);
                // (Since 2026-11-23 as many along the way as it takes for its puffs to touch, nine tenths of a puff's radius apart, each
                // where the thing was when it fell due; a wisp as close, and the thinner for it, not the sparser; and the air's room
                // shortening the trail before it thins it: see Laying. Until then a puff every 1.2 m and more for smoke, six times as
                // far for a wisp, every one of a step's at its end, and a fifth as many where a crash's fire filled the air, its puffs
                // half a metre across: a string of dark beads behind each piece. Settings.TestTrail 1 or 3: as until then.)
                bool before = Settings.TestTrail == 1f || Settings.TestTrail == 3f;
                float wide = 1f, shorter = 1f, thin = 1f, due, began = was.due;
                if (before)
                {
                    // (flame is laid closer than smoke, and a wisp sparsely: a hundred pieces each laying a puff every few metres is a few
                    // hundred particles a second)
                    float spacing = tr.fire > 0.01f ? Mathf.Max(0.6f, size * 1.6f) : Mathf.Max(1.2f, size * 2.4f);
                    due = (was.due + (moved / spacing) * Mathf.Lerp(0.15f, 1f, Mathf.Clamp01(tr.smoke + tr.fire)) + rate * over) * q;
                }
                else
                {
                    // (a puff's radius as TrailPuff lays it, on the mean: a flame's narrower than a smoke's, a slow thing's narrower; at
                    // most 20 a second for a speck of grit, 80 for a piece a metre across, half as many again with flame)
                    float slow = Mathf.Clamp01(1f - going.magnitude / 8f);
                    float r0 = (tr.fire > 0.01f ? 1.1f * size * (1f + 0.6f * tr.fire) + 0.05f : 1.4f * size + 0.12f) * Mathf.Lerp(1f, 0.6f, slow);
                    float most = Mathf.Lerp(20f, 80f, Mathf.Clamp01((size - 0.05f) / 0.45f)) * (tr.fire > 0.01f ? 1.5f : 1f);
                    // (all the trails alike the sparser where together they ask for more puffs than the frame has: see Trails.Share)
                    float speed = moved / dt;
                    float share = Trails.Share(Laying(speed, 0.9f * r0, 0f, most, out _, out _) * dt + rate * over * q);
                    due = was.due + Laying(speed, 0.9f * r0, 0f, most, out wide, out shorter, share) * dt + rate * over * q * share;
                    // (lying two deep along the way, each puff about half what one alone was: as dark as a bead was, not twice)
                    thin = Mathf.Lerp(0.55f, 1f, slow);
                }
                int n = Mathf.Min(skip > 0f ? 24 : 6, (int)due);
                for (int j = 0; j < n; j++)
                {
                    // (as until 2026-11-23 a step's puffs spread evenly over it; since, each where the count fell due on the way)
                    float s = before ? (n == 1 ? 1f : (j + 1f) / n) : Mathf.Clamp01((j + 1f - began) / Mathf.Max(due - began, 1e-4f));
                    if (!Trails.Puff() || !TrailPuff(Vector3.Lerp(from, at, s), going, size, tr, lasting, wide, shorter, thin)) { n = j; break; }
                }
                // (and the flame at the head of a thing that flies burning, in every frame: see Head)
                if (tr.fire > 0.01f && going.sqrMagnitude > 1f && !vacuum && Settings.TestSoot < 1f && Settings.TryX != 0f)
                    Head(at.x, at.y, at.z, going.x, going.y, going.z, size * Mathf.Clamp01(0.4f + tr.fire), (byte)Mathf.Clamp(tr.tint, 0, FireKinds - 1));
                // (what could not be laid this frame is not saved up: a trail is thinner when the air is full, not laid in a lump later)
                Trails.laid[tr.id] = new Trails.Laid { last = tr.at, due = before ? Mathf.Min(1f, (due - n) / Mathf.Max(q, 0.01f)) : Mathf.Min(1f, due - n), seen = f };
            }
        }

        /// <summary>
        /// The bursts said this frame or the one before (see Trails.Burst) that are in or near this patch and not laid by another: each
        /// its puffs at once, over a ball a little wider than the thing it was said for, moving as it was said to.
        /// </summary>
        void TakeBursts(int f, float lasting)
        {
            Trails.Prune(f);
            List<Trails.Queued> bursts = Trails.Bursts;
            for (int k = 0; k < bursts.Count; k++)
            {
                Trails.Queued b = bursts[k];
                if (b.laid || f - b.frame > 1) continue;
                Trail tr = b.trail;
                if (vacuum && tr.fire <= 0.01f) continue;
                Vector3 at = frame.ToLocal(tr.at);
                if (!InTrailBox(at)) continue;
                b.laid = true;
                bursts[k] = b;
                // (for the one who said it, a frame later: see Trails.BurstLaid)
                Trails.Took(tr.id);
                Vector3 going = frame.DirToLocal(tr.going);
                float size = Mathf.Clamp(tr.size, 0.05f, 2f);
                for (int j = 0; j < b.puffs; j++)
                    if (!Trails.BurstPuff() || !TrailPuff(at + Random.insideUnitSphere * (1.2f * size), going, size, tr, lasting)) break;
            }
        }

        /// <summary>
        /// One puff of a trail: flame that turns to smoke where it was, or smoke alone, or a wisp. WIDE: so many times as wide and
        /// so much the fainter (as much smoke to the metre in fewer puffs: see Laying); SHORTER: its life so much shorter; THIN: its
        /// smoke so much the lighter (puffs laid to overlap).
        /// </summary>
        bool TrailPuff(Vector3 at, Vector3 going, float size, in Trail tr, float lasting, float wide = 1f, float shorter = 1f, float thin = 1f)
        {
            int i = Add();
            if (i < 0) return false;
            ref P o = ref p[i];
            float jitter = 0.1f + 0.2f * size;
            o.x = at.x + Random.Range(-jitter, jitter); o.y = at.y + Random.Range(-jitter, jitter); o.z = at.z + Random.Range(-jitter, jitter);
            o.vx = going.x * 0.1f + Random.Range(-0.4f, 0.4f); o.vy = going.y * 0.1f + Random.Range(-0.3f, 0.5f); o.vz = going.z * 0.1f + Random.Range(-0.4f, 0.4f);
            o.tint = (byte)Mathf.Clamp(tr.tint, 0, FireKinds - 1);
            o.tile = Random.value < 0.4f ? Wispy() : Lumpy();
            bool burning = tr.fire > 0.01f && Random.value < Mathf.Clamp01(tr.fire * 1.5f);
            float smoke = Mathf.Clamp01(tr.smoke);
            if (vacuum)
            {
                o.r = size * Random.Range(0.8f, 1.3f);
                o.heat = Random.Range(0.6f, 0.9f); o.cool = 4f; o.flame = 1f;
                o.flags = Ballistic; o.grow = 1.2f; o.life = 0.6f;
                Born(i);
                return true;
            }
            o.drag = 4.5f; o.kloss = 4f;
            o.turb = 0.7f;
            // (Since 2026-11-16 a thin one's is drawn by itself, off the patch's grid, as a blast's own pieces' trails are: see
            // Site.Loose. A crash's wreckage flies and burns over hundreds of metres, and its trails, each under a metre thick,
            // stretched the grid over all of it.)
            if (size <= 1.2f && Settings.TestTrail != 1f) o.kind = Loose;
            float tone = Mathf.Clamp(tr.shade, 0.02f, 0.9f) * Random.Range(0.8f, 1.2f);
            float brown = Mathf.Clamp01(tr.warm);
            o.ar = tone; o.ag = tone * (1f - 0.12f * brown); o.ab = tone * (1f - 0.28f * brown);
            // (How far it is a plume, rising off a thing that is still or slow, and not a trail strung out behind a thing that flies. Off a
            // piece lying in the grass, with no more rise than smoke left behind in the air has, the puffs piled up where they were laid:
            // a dark ball of smoke hanging over each burning piece, its column thin above it. A plume leaves narrow, hot and unseen at
            // first, climbing at a couple of metres a second, and widens as it climbs: as Smoulder lays it for a burning wreck.)
            float slow = Mathf.Clamp01(1f - going.magnitude / 8f);
            if (burning)
            {
                o.r = size * Random.Range(0.8f, 1.4f) * (1f + 0.6f * tr.fire) * Mathf.Lerp(1f, 0.6f, slow) + 0.05f;
                o.heat = Random.Range(0.7f, 0.95f) * Mathf.Lerp(0.8f, 1f, tr.fire);
                o.cool = 3f;
                // (Since 2026-11-19 the flame of a thing flying a few of its own sizes long, by how fast it goes, as a blast's own
                // burning pieces' is (see Site.Trail), the flame at its head a puff of its own in every frame (Head): at a third of a
                // second whatever the speed, a piece falling fast trailed a pale streak of flame many times its own length, where
                // the photographs show a line of smoke with fire at its head. Off a thing lying still, as before.)
                float flameLong = Settings.TryX >= 0f ? Settings.TryX : 3f;
                if (flameLong > 0f && slow < 1f)
                    o.cool = Random.Range(0.9f, 1.2f) * 1.1f / Mathf.Clamp(flameLong * size / Mathf.Max(going.magnitude, 1f), 0.04f, 0.37f);
                o.flame = 1f;
                o.grow = 0.08f + 0.1f * slow * (0.5f + size);
                o.rise = Mathf.Lerp(0.7f, Random.Range(2.2f, 3.4f) * Mathf.Clamp(0.7f + 0.6f * size, 0.8f, 1.6f), slow);
                o.ky += slow * Random.Range(1f, 2.2f);
                o.mass = Random.Range(0.6f, 1.3f) * o.r * o.r * 4f * Mathf.Max(0.3f, smoke);
                o.life = Random.Range(2.5f, 6f) * tr.lasts / 8f * lasting;
            }
            else
            {
                // smoke alone: a wisp off a small piece is thin and soon gone; a smouldering one heavier and longer
                o.r = (size * Random.Range(1f, 1.8f) + 0.12f) * Mathf.Lerp(1f, 0.6f, slow);
                o.heat = slow * Random.Range(0.38f, 0.46f) * Mathf.Clamp01(smoke * 3f); o.flame = 0f;
                o.cool = Random.Range(1.3f, 1.8f);
                o.grow = 0.12f + 0.1f * (1f - smoke) + 0.08f * slow * (0.5f + size);
                o.rise = Mathf.Lerp(0.25f + 0.4f * smoke, Random.Range(1.6f, 2.8f) * Mathf.Lerp(0.5f, 1f, smoke), slow);
                o.ky += slow * Random.Range(0.6f, 1.4f) * smoke;
                o.mass = Random.Range(0.4f, 1f) * o.r * o.r * 4f * Mathf.Lerp(0.12f, 1f, smoke);
                o.life = Random.Range(1.5f, 4f) * Mathf.Lerp(0.6f, 1.6f, smoke) * tr.lasts / 8f * lasting;
                o.fadeIn = 0.15f;
            }
            // (its mass went as its radius squared: widened, as much smoke over more of the way, so as wide and the thinner)
            o.r *= wide; o.mass *= wide * thin; o.life *= shorter;
            if (o.kind == Loose) looseTill = Mathf.Max(looseTill, time + o.life + 0.5f);
            Born(i);
            return true;
        }
    }

    public static partial class Records
    {
        /// <summary>
        /// What is in a part goes up where it is, and the part itself is not destroyed: another mod keeps what is left of it (Fragmentation
        /// tears a tank open and leaves its top). This notes it now, as a part that died would be noted, for the game's explosion that is
        /// to be set off at that place in the same frame (FXMonger.Explode) to find: the blast is then made from what was in it, and is a
        /// crash's (or a collision's) at that speed. Nothing is noted of what it looked like: there are no pieces of it to make here.
        /// </summary>
        public static void Burst(Part p, Vector3d world, float impact, bool collision) => Burst(p, world, impact, collision, true);

        /// <summary>The same, and with "contents" false a blow with nothing going up: the dust and sparks of a crash at that speed, the part's weight behind it.</summary>
        public static void Burst(Part p, Vector3d world, float impact, bool collision, bool contents)
        {
            try
            {
                if (p == null) return;
                var d = new Death { frame = Time.frameCount, world = world, name = p.partInfo != null ? p.partInfo.name : p.name };
                CelestialBody body = p.vessel != null ? p.vessel.mainBody : FlightGlobals.currentMainBody;
                d.velocity = OverGround(p, body);
                d.dry = Mathf.Max(0.005f, p.mass);
                Vector3 box = p.prefabSize;
                d.size = Mathf.Clamp(Mathf.Max(box.x, Mathf.Max(box.y, box.z)) * 0.5f, 0.2f, 6f);
                if (box.sqrMagnitude < 1e-4f) d.size = Mathf.Clamp(0.5f * Mathf.Pow(d.dry, 0.33f) + 0.3f, 0.3f, 4f);
                if (contents && p.Resources != null)
                    foreach (PartResource r in p.Resources)
                    {
                        if (r == null || r.info == null || r.amount <= 0) continue;
                        Sort(d, r.resourceName, r.amount * r.info.density * 1000.0, r.amount);
                    }
                d.crewed = false;
                d.splashed = p.vessel != null && p.vessel.Splashed;
                d.cause = collision ? Cause.Collision : Cause.Crash;
                d.impact = impact;
                Add(d);
            }
            catch (System.Exception ex) { Addon.Log("could not note a part's burst: " + ex.Message); }
        }
    }
}
