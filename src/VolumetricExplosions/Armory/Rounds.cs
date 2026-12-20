using System;
using System.Collections.Generic;
using UnityEngine;

namespace VolumetricArmory
{
    /// <summary>
    /// (The way in's Level 10, 2026-12-18.) Each of BD Armory's rounds that strikes a part, told to a mod that holes parts
    /// (VolumetricExplosions.Sources.Holed: Fragmentation's) in the physics step it struck: the part, the place, the way out of the
    /// face, and the round itself as near as it can be told. BD Armory's hit (its BulletHitFX, looked for in its two pools every
    /// physics step) knows only its place, the face it struck (it is turned to it) and its calibre: the round is found among BD
    /// Armory's bullets as the one whose path ran through the place, either one still flying a little way on along its path (it
    /// went on through the skin) or one done with and back in its pool lying at the place (it stopped there). Its kind (an
    /// explosive shell, one that starts fires, a sabot's dart) and its mass are the round's own. A ricochet is told to nobody.
    ///
    /// BD Armory reckons a part's skin, not what it holds: its rounds go through a full tank as through an empty one. The mod told
    /// answers with the speed the round leaves the part at, what the part held having slowed it or stopped it, and the round is
    /// slowed or stopped so (its later hits in the same step, on parts behind, then not told). Done in the physics step, after BD
    /// Armory's round moved on, the round has gone on no further than one step (or two, the order of the two mods' steps being the
    /// game's): its tracer is not drawn past the part.
    /// </summary>
    static class Rounds
    {
        internal static int Told, Found, NoPart, Glanced, Stopped, Slowed, Skipped, Faults, FirstSteps, Again;
        // (the layers BD Armory's own rounds look for craft on, as its PooledBullet has them)
        const int CraftLayers = 67239937;

        sealed class Struck
        {
            public object hit;
            public Vector3 at, face;
            public float caliber;
            public Component round;
            public float along;
            public bool goesOn;
        }

        // (each live round's going as it was when last looked at here, once this mod's answers were taken: what it comes at the parts
        // it strikes in its next step with. BD Armory's own, read once it has struck, is after its own slowing through every part it
        // went through in that step: session 486's 7.62 mm round struck a tank at 189 m/s, fired at 718)
        static readonly Dictionary<int, Vector3> lastGoing = new Dictionary<int, Vector3>();
        // (a round's going as it left the part it struck last in this step, what it comes at the next part behind with; and the rounds
        // whose parts the mod told reckoned)
        static readonly Dictionary<int, Vector3> leftAt = new Dictionary<int, Vector3>();
        static readonly HashSet<int> reckoned = new HashSet<int>();

        // (each hit's object by its number: the time BD Armory began it, so that one taken from its pool again is told again)
        static readonly Dictionary<int, float> began = new Dictionary<int, float>();
        static readonly List<Struck> fresh = new List<Struck>();
        static readonly List<Struck> spare = new List<Struck>();
        static readonly HashSet<int> stoppedRounds = new HashSet<int>();
        // ((2026-12-18) when each round was last told through each part (the round's number and the part's together): the mod told
        // reckons a round's whole way through a part at its first hit there, to the farthest wall on its line, but BD Armory may
        // tell of one round striking one part twice, as session 494's 120 mm dart struck the shuttle's monopropellant tank, and
        // the tank was holed, burst and leaked twice; such a hit a moment later is not told again)
        static readonly Dictionary<long, float> through = new Dictionary<long, float>();
        static readonly List<long> stale = new List<long>();
        const float SamePass = 0.1f;

        /// <summary>Once a physics step: BD Armory's hits begun since the last, told in the order their rounds struck.</summary>
        internal static void Watch()
        {
            Func<Part, Vector3, Vector3, Vector3, float, float, int, float> holed = VolumetricExplosions.Sources.Holed;
            if (holed == null || Bda.HitStart == null || Bda.PoolList == null) return;
            fresh.Clear();
            Look(Bda.HitPool);
            Look(Bda.PenPool);
            if (fresh.Count > 0)
            {
                if (through.Count > 256)
                {
                    float now = Time.time;
                    stale.Clear();
                    foreach (KeyValuePair<long, float> kv in through) if (now - kv.Value > 1f) stale.Add(kv.Key);
                    for (int k = 0; k < stale.Count; k++) through.Remove(stale[k]);
                }
                for (int k = 0; k < fresh.Count; k++)
                {
                    Struck s = fresh[k];
                    s.round = Round(s.at, out s.along);
                    if (s.round == null) Miss(s);
                }
                // (a round's hits in the order it made them: the nearest its muzzle first)
                if (fresh.Count > 1) fresh.Sort((a, b) => b.along.CompareTo(a.along));
                // (each of a round's hits but its last in this step: it went on through that part, whatever has become of it since)
                for (int k = 0; k < fresh.Count; k++)
                {
                    Struck s = fresh[k];
                    s.goesOn = false;
                    if (s.round == null) continue;
                    for (int j = k + 1; j < fresh.Count; j++) if (fresh[j].round == s.round) { s.goesOn = true; break; }
                }
                stoppedRounds.Clear(); leftAt.Clear(); reckoned.Clear();
                for (int k = 0; k < fresh.Count; k++)
                {
                    try { Tell(fresh[k], holed); }
                    catch (Exception ex) { Failed(ex); }
                }
                // (each round whose parts the mod told reckoned: as it left the last of them, where that is slower than BD Armory has it)
                for (int k = 0; k < fresh.Count; k++)
                {
                    Struck s = fresh[k];
                    try { if (s.round != null) Settle(s.round); }
                    catch (Exception ex) { Failed(ex); }
                    s.hit = null; s.round = null;
                    spare.Add(s);
                }
                fresh.Clear();
            }
            Remember();
        }

        static void Settle(Component round)
        {
            int id = round.GetInstanceID();
            if (!reckoned.Remove(id) || stoppedRounds.Contains(id) || !round.gameObject.activeInHierarchy || Bda.BulletGoingField == null) return;
            if (!leftAt.TryGetValue(id, out Vector3 left)) return;
            Vector3 now = Bda.BulletGoing(round);
            if (left.sqrMagnitude >= now.sqrMagnitude - 0.25f) return;
            Slowed++;
            Bda.BulletGoingField.SetValue(round, left);
        }

        /// <summary>Each live round's going now, which its next step's hits are reckoned from.</summary>
        static void Remember()
        {
            lastGoing.Clear();
            if (Bda.BulletPool == null || Bda.Bullet == null || Bda.BulletGoing == null) return;
            object pool = Bda.BulletPool();
            List<GameObject> list = pool != null ? Bda.PoolList(pool) : null;
            if (list == null) return;
            for (int n = 0; n < list.Count; n++)
            {
                GameObject go = list[n];
                if (go == null || !go.activeInHierarchy) continue;
                Component c = go.GetComponent(Bda.Bullet);
                if (c != null) lastGoing[c.GetInstanceID()] = Bda.BulletGoing(c);
            }
        }

        static void Look(Func<object> poolOf)
        {
            object pool = poolOf != null ? poolOf() : null;
            if (pool == null) return;
            List<GameObject> list = Bda.PoolList(pool);
            if (list == null) return;
            float now = Time.time;
            for (int n = 0; n < list.Count; n++)
            {
                GameObject go = list[n];
                if (go == null || !go.activeInHierarchy) continue;
                Component hit = go.GetComponent(Bda.HitFX);
                if (hit == null) continue;
                float start = Bda.HitStart(hit);
                int key = go.GetInstanceID();
                if (began.TryGetValue(key, out float was) && was == start) continue;
                began[key] = start;
                // (one begun long ago, as when this mod came after BD Armory's hits were made: not told)
                if (now - start > 0.25f) continue;
                if (Bda.HitRicochet != null && Bda.HitRicochet(hit)) { Glanced++; continue; }
                Struck s = spare.Count > 0 ? spare[spare.Count - 1] : new Struck();
                if (spare.Count > 0) spare.RemoveAt(spare.Count - 1);
                Transform t = go.transform;
                s.hit = hit; s.at = t.position; s.face = t.forward;
                s.caliber = Bda.HitCaliber != null ? Bda.HitCaliber(hit) : 20f;
                fresh.Add(s);
            }
        }

        static void Tell(Struck s, Func<Part, Vector3, Vector3, Vector3, float, float, int, float> holed)
        {
            // (a round stopped in a part in front of this one, in the same step: BD Armory's hit here should not have been)
            if (s.round != null && stoppedRounds.Contains(s.round.GetInstanceID())) { Skipped++; return; }
            // (the part: a short look back into the face it struck, from a little way out of it)
            Part part = null;
            if (Physics.Raycast(s.at + s.face * 0.1f, -s.face, out RaycastHit seen, 0.3f, CraftLayers, QueryTriggerInteraction.Ignore))
                part = seen.collider.GetComponentInParent<Part>();
            if (part == null || part.vessel == null || part.vessel.isEVA) { NoPart++; return; }
            Vector3 going = Vector3.zero;
            float mass = 0f;
            int kind = 0, id = 0;
            long pair = 0L;
            if (s.round != null)
            {
                id = s.round.GetInstanceID();
                pair = ((long)id << 32) ^ (uint)part.GetInstanceID();
                if (through.TryGetValue(pair, out float when) && Time.time - when < SamePass) { Again++; return; }
                Found++;
                bool live = s.round.gameObject.activeInHierarchy;
                Vector3 now = Bda.BulletGoing(s.round);
                // (as it came at this part: as it left the part before it in this step, or as it was when last looked at here)
                if (leftAt.TryGetValue(id, out Vector3 left)) going = left;
                else if (lastGoing.TryGetValue(id, out Vector3 was)) going = was.sqrMagnitude >= now.sqrMagnitude ? was : now;
                else going = FirstGoing(s.round, s.at, now);
                mass = Bda.BulletMass != null ? Bda.BulletMass(s.round) : 0f;
                kind = 8 | (live || s.goesOn ? 16 : 0);
                if (Bda.BulletHE != null && Bda.BulletHE(s.round) != 0) kind |= 1;
                if (Bda.BulletIncendiary != null && Bda.BulletIncendiary(s.round)) kind |= 2;
                if (Bda.BulletSabot != null && Bda.BulletSabot(s.round)) kind |= 4;
            }
            Told++;
            float on = holed(part, s.at, s.face, going, s.caliber, mass, kind);
            if (s.round == null) return;
            through[pair] = Time.time;
            // (left as it was: it comes at the next part as it came at this one; or below -1, at the speed the mod told reckoned it
            // left this part at, a part holding nothing, BD Armory's round left as it is)
            if (on < 0f)
            {
                float carried = going.magnitude;
                leftAt[id] = on < -1f && carried > 1f ? going * (Mathf.Min(carried, -1f - on) / carried) : going;
                return;
            }
            reckoned.Add(id);
            if (on <= 0.5f)
            {
                // (stopped in what the part held: BD Armory's round put back in its pool, where it lies)
                stoppedRounds.Add(id);
                Stopped++;
                if (s.round.gameObject.activeInHierarchy && Bda.KillBullet != null) Bda.KillBullet.Invoke(s.round, null);
                return;
            }
            float speed = going.magnitude;
            leftAt[id] = speed > 1f ? going * (on / speed) : going;
        }

        /// <summary>The round of BD Armory's whose path went through the place (null if none is near enough to be it), and how far
        /// along its path it now is past the place (a round done with: 0).</summary>
        static Component Round(Vector3 at, out float alongOut)
        {
            alongOut = 0f;
            if (Bda.Bullet == null || Bda.BulletPool == null || Bda.BulletAt == null || Bda.BulletGoing == null) return null;
            object pool = Bda.BulletPool();
            List<GameObject> list = pool != null ? Bda.PoolList(pool) : null;
            if (list == null) return null;
            Component best = null;
            float bestScore = float.MaxValue;
            for (int n = 0; n < list.Count; n++)
            {
                GameObject go = list[n];
                if (go == null) continue;
                Component c = go.GetComponent(Bda.Bullet);
                if (c == null) continue;
                bool live = go.activeInHierarchy;
                Vector3 d = Bda.BulletAt(c) - at;
                float score, along = 0f;
                if (OnPath(c, at, out float pathScore, out float pathAlong)) { score = pathScore - 10f; along = pathAlong; }
                else if (live)
                {
                    // (still flying: at the place or past it along its path, by no more than a few physics steps of its going)
                    Vector3 v = Bda.BulletGoing(c);
                    float speed = v.magnitude;
                    if (speed < 1f) continue;
                    Vector3 way = v / speed;
                    along = Vector3.Dot(d, way);
                    // (how far it may have gone past: by its going before this step's parts slowed it)
                    float fast = lastGoing.TryGetValue(c.GetInstanceID(), out Vector3 was) ? Mathf.Max(speed, was.magnitude) : Mathf.Max(speed, Muzzle(c));
                    if (along < -1f || along > 5f + 0.1f * fast) continue;
                    float off = (d - way * along).magnitude;
                    if (off > 0.5f + 0.01f * Mathf.Max(0f, along)) continue;
                    // (the one nearest the line, and of those along one path, the one just through: not the round before it, a burst's
                    // spacing further on)
                    score = off + 0.02f * Mathf.Max(0f, along);
                }
                else
                {
                    // (done with: lying where it stopped; or stopped further on in this step, the place on the line it came along to
                    // where it lies, as it was going when last looked at here)
                    float far = d.magnitude;
                    if (far <= 1.5f) score = far;
                    else if (lastGoing.TryGetValue(c.GetInstanceID(), out Vector3 was) && was.sqrMagnitude > 1f)
                    {
                        float fast = was.magnitude;
                        Vector3 way = was / fast;
                        along = Vector3.Dot(d, way);
                        if (along < -1f || along > 2f + 2f * fast * Time.fixedDeltaTime) continue;
                        float off = (d - way * along).magnitude;
                        if (off > 0.5f + 0.01f * Mathf.Max(0f, along)) continue;
                        score = 1f + off + 0.02f * Mathf.Max(0f, along);
                    }
                    else if (Bda.BulletFrom != null && Muzzle(c) > 0f)
                    {
                        // ((2026-12-18) fired in this step and stopped in it, never seen going: on the line from where it began the step
                        // to where it lies)
                        Vector3 from = Bda.BulletFrom(c);
                        Vector3 seg = Bda.BulletAt(c) - from;
                        float len = seg.magnitude;
                        if (len < 0.5f) continue;
                        Vector3 way = seg / len;
                        float a = Vector3.Dot(at - from, way);
                        if (a < -1f || a > len + 1f) continue;
                        float off = (at - from - way * a).magnitude;
                        if (off > 0.5f + 0.01f * Mathf.Max(0f, a)) continue;
                        along = len - a;
                        score = 1f + off + 0.02f * Mathf.Max(0f, along);
                    }
                    else continue;
                }
                if (score >= bestScore) continue;
                bestScore = score;
                best = c;
                alongOut = along;
            }
            return best;
        }

        internal static void Failed(Exception ex)
        {
            if (Faults++ == 0) Armory.Log("a hit could not be told to the mod that holes parts: " + ex);
        }

        /// <summary>(2026-12-18) A round's speed at the muzzle, if it was fired in this physics step or the one before (else 0): one never
        /// seen going here (session 487's 12.7 mm rounds, fired at the tank from 30 m, struck it in their first step).</summary>
        static float Muzzle(Component c)
        {
            if (Bda.BulletMuzzle == null) return 0f;
            if (Bda.BulletAge != null && Bda.BulletAge(c) > 2.5f * Time.fixedDeltaTime) return 0f;
            return Mathf.Max(0f, Bda.BulletMuzzle(c));
        }

        /// <summary>(2026-12-18) How a round never seen going here was going as it came at a part: fired in this step, at its speed at the
        /// muzzle, along its going now (or, stopped, along the line from where it began the step). BD Armory's own reckoning of the parts
        /// it went through in the step had already slowed it: session 487's 12.7 mm rounds were seen at 55 m/s.</summary>
        static Vector3 FirstGoing(Component c, Vector3 at, Vector3 now)
        {
            float muzzle = Muzzle(c);
            if (muzzle * muzzle <= now.sqrMagnitude) return now;
            Vector3 way = Vector3.zero;
            if (now.sqrMagnitude > 1f) way = now.normalized;
            else if (Bda.BulletFrom != null)
            {
                Vector3 from = at - Bda.BulletFrom(c);
                if (from.sqrMagnitude > 0.01f) way = from.normalized;
            }
            if (way == Vector3.zero) return now;
            FirstSteps++;
            return way * muzzle;
        }

        /// <summary>(2026-12-18) Whether the place lies on the round's straight path in the step its hits were made in: from where it
        /// began the step (BD Armory's previousPosition, set as its step begins, before it moves and strikes), along its going then (as
        /// last looked at here; fired in this step: toward where it is), within the step's reach. What became of it after the place (a
        /// glance off the ground, a stop further on, BD Armory's own slowing) does not matter: session 488's 12.7, 20 and 30 mm rounds,
        /// through the Kerbal X's tanks and off the pad in one step, were not found by where they were after. Its score (lower is
        /// better): how far off the path; its along: how far short of the step's reach the place is (a round's hits ordered by it).</summary>
        static bool OnPath(Component c, Vector3 at, out float score, out float along)
        {
            score = 0f; along = 0f;
            if (Bda.BulletFrom == null) return false;
            Vector3 from = Bda.BulletFrom(c);
            Vector3 w;
            float reach;
            if (lastGoing.TryGetValue(c.GetInstanceID(), out Vector3 was) && was.sqrMagnitude > 1f)
            {
                w = was;
                reach = was.magnitude * Time.fixedDeltaTime + 2f;
            }
            else
            {
                Vector3 to = Bda.BulletAt(c) - from;
                w = to.sqrMagnitude > 0.25f ? to : Bda.BulletGoing(c);
                if (w.sqrMagnitude < 1e-4f) return false;
                reach = Mathf.Max(to.magnitude, Muzzle(c) * Time.fixedDeltaTime) + 2f;
            }
            Vector3 way = w.normalized;
            Vector3 d = at - from;
            float s = Vector3.Dot(d, way);
            if (s < -1f || s > reach) return false;
            float off = (d - way * s).magnitude;
            if (off > 0.3f + 0.01f * Mathf.Max(0f, s)) return false;
            score = off + 0.001f * Mathf.Max(0f, s);
            along = reach - s;
            return true;
        }

        static int misses;

        /// <summary>(2026-12-18, a tool) A hit no round was found for: the nearest rounds as they are, in KSP.log (the first 40 a game).</summary>
        static void Miss(Struck s)
        {
            if (misses >= 40 || Bda.Bullet == null || Bda.BulletPool == null || Bda.PoolList == null || Bda.BulletAt == null || Bda.BulletGoing == null) return;
            misses++;
            object pool = Bda.BulletPool();
            List<GameObject> list = pool != null ? Bda.PoolList(pool) : null;
            if (list == null) return;
            var near = new List<KeyValuePair<float, Component>>();
            int live = 0;
            for (int n = 0; n < list.Count; n++)
            {
                GameObject go = list[n];
                if (go == null) continue;
                Component c = go.GetComponent(Bda.Bullet);
                if (c == null) continue;
                if (go.activeInHierarchy) live++;
                near.Add(new KeyValuePair<float, Component>((Bda.BulletAt(c) - s.at).magnitude, c));
            }
            near.Sort((a, b) => a.Key.CompareTo(b.Key));
            var say = new System.Text.StringBuilder("no round found for a hit (calibre " + s.caliber.ToString("F1") + " mm, begun "
                + (Bda.HitStart != null && s.hit != null ? ((Time.time - Bda.HitStart(s.hit)) * 1000f).ToString("F0") : "?") + " ms ago, step "
                + (Time.fixedDeltaTime * 1000f).ToString("F0") + " ms); rounds in the pool " + list.Count + ", live " + live + "; the nearest:");
            for (int i = 0; i < Mathf.Min(3, near.Count); i++)
            {
                Component c = near[i].Value;
                Vector3 v = Bda.BulletGoing(c);
                float sp = v.magnitude;
                Vector3 d = Bda.BulletAt(c) - s.at;
                float along = sp > 1f ? Vector3.Dot(d, v / sp) : 0f;
                float off = sp > 1f ? (d - v / sp * along).magnitude : d.magnitude;
                say.Append(" [").Append(c.gameObject.activeInHierarchy ? "live" : "done").Append(' ').Append(near[i].Key.ToString("F1")).Append(" m away, ")
                   .Append(along.ToString("F1")).Append(" along its going, ").Append(off.ToString("F2")).Append(" off it, ").Append(sp.ToString("F0")).Append(" m/s");
                if (Bda.BulletMuzzle != null) say.Append(", muzzle ").Append(Bda.BulletMuzzle(c).ToString("F0"));
                if (Bda.BulletAge != null) say.Append(", age ").Append((Bda.BulletAge(c) * 1000f).ToString("F0")).Append(" ms");
                bool seen = lastGoing.TryGetValue(c.GetInstanceID(), out Vector3 was);
                say.Append(seen ? ", seen at " + was.magnitude.ToString("F0") + " m/s" : ", unseen");
                if (Bda.BulletFrom != null)
                {
                    Vector3 f = s.at - Bda.BulletFrom(c);
                    Vector3 w = seen && was.sqrMagnitude > 1f ? was.normalized : sp > 1f ? v / sp : Vector3.zero;
                    float fa = Vector3.Dot(f, w);
                    say.Append(", the place ").Append(f.magnitude.ToString("F1")).Append(" m from where it began the step, ").Append(fa.ToString("F1"))
                       .Append(" along, ").Append((f - w * fa).magnitude.ToString("F2")).Append(" off");
                }
                say.Append(']');
            }
            Armory.Log(say.ToString());
        }

        internal static void Forget() { began.Clear(); fresh.Clear(); stoppedRounds.Clear(); lastGoing.Clear(); leftAt.Clear(); reckoned.Clear(); through.Clear(); }

        /// <summary>For the readouts: how many hits were told, with their rounds found, and how many not.</summary>
        internal static string Say() => "hits told " + Told + " (rounds found " + Found + ", stopped " + Stopped + ", slowed " + Slowed + ", at the muzzle's speed " + FirstSteps + ", behind a stop "
                                        + Skipped + (Again > 0 ? ", again on a part it was told through " + Again : "") + "), no part " + NoPart + ", glanced " + Glanced
                                        + (Faults > 0 ? ", faults " + Faults : "");
    }
}
