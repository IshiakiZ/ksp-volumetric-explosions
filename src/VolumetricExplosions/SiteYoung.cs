using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace VolumetricExplosions
{
    /// <summary>
    /// The fourth part of a Site: an engine's smoke while it is young, worked out with the ship's flames in the patch of
    /// air that goes along with the ship, and handed on, once the ship has left it behind, to a patch that stays where
    /// it is; and the smoke that comes out at the ends of a launch pad's flame trench.
    ///
    /// Why young smoke rides with the ship. Laid straight into a patch that stays where it is, a rocket's smoke was a
    /// separate thing from its flame: it began where the flame was taken to end, as a column already as wide as it
    /// would be there, in a grid whose cells along the trail were metres long, drawn as a body of its own over or under
    /// the flame as the two boxes happened to be sorted. Seen close to, the top of the column came on in lumps as the
    /// rocket climbed through each cell, and did not join the flame. Here the smoke is made in the jet itself, at the
    /// nozzle, along with the flame's gas: hot, and showing nothing while it is hot, and coming to show as it cools,
    /// which is where the flame dies. It is drawn in the same grid as the flame (fine, because the patch is no longer
    /// than the flame and what follows it), so the one turns into the other. Once a puff is some way behind the ship it
    /// is the air's: a copy of it is begun in the patch that holds the ship's trail, coming on as the one here fades,
    /// over a third of a second or so, and the trail is drawn from there on as it was.
    /// </summary>
    public sealed partial class Site
    {
        const byte HandedOn = 8;                    // (a puff of young smoke whose copy has gone on to the trail: it fades here, see the mover)
        const float ForShow = -1e6f;                  // (in place of when it is to be gone by, for a puff of young smoke whose trail is laid straight: it is shown for as far as it goes, see Hand)
        const byte Kept = 128;                      // (a puff of young smoke that is to go on to the trail, with the smoke of those that are not; and, in the trail, one that came so: see YoungSmoke and Hand)

        /// <summary>A puff of smoke on its way from the patch that goes along with a ship to one that stays where it is: where it is and how it is going kept fixed to the body (the scene's own coordinates may move between the two frames it takes).</summary>
        public struct Handoff
        {
            public P p;
            public Vector3d at, going, push;      // in the body's own axes (see CelestialBody.GetRelSurfacePosition)
        }

        readonly List<Handoff> handing = new List<Handoff>();
        readonly List<Handoff> adopting = new List<Handoff>();
        float handFar;                            // how far behind the ship young smoke goes before it is handed on (set by the engines feeding this patch)
        float handThin = 1f;                      // of so many puffs of young smoke, only one goes on, with the smoke of them all in it
        float handNozzle = 0.5f;                  // how wide the engines' nozzles are, for the billows of the trail that takes the smoke
        float youngFed = -100f;                   // when an engine last put young smoke in here
        Vector3 youngRim;                         // where the nozzles that put young smoke in here are, on the whole (in this patch's axes)
        bool youngShown;                          // there is young smoke here whose trail is laid straight into the air: it gives way to that trail along a stretch behind the nozzles (see Hand, and TuneCuts)

        /// <summary>How far behind its nozzle an engine's smoke is its ship's patch's to draw (see YoungSmoke: handed on from there, or giving way from there to the trail laid for it).</summary>
        public static float YoungFar(in Exhaust e) => Mathf.Clamp(1.7f * Mathf.Max(e.flame, 4f * e.nozzle), 22f, 90f);
        public float HandFar => handFar;

        /// <summary>
        /// Whether an engine's trail is laid straight into the air it is leaving it in, ahead of the nozzle (see Vents), its
        /// young smoke in its ship's patch being only what is seen of it near the ship: so, where it is going at any speed
        /// with its jet pointing back the way it has come. A patch's grid takes a few frames to make, and is a tenth of a
        /// second old or more by the time it is seen. Standing on the pad that is nothing, and the young smoke is handed on
        /// to the air as copies of itself (see Hand), each coming on as the puff it copies fades. At six hundred metres a
        /// second it is sixty metres of trail: the copies could not be seen until the puffs they were copies of had long
        /// gone, and the trail began after a gap. The trail laid straight is laid a little ahead of the nozzle, so that
        /// every grid has it in time, and where it begins is told to the shader every frame (see Wants); the young smoke
        /// gives way to it along the same stretch (see TuneCuts, and begun in volume.glsl).
        /// </summary>
        public static bool LaidStraight(in Exhaust e)
        {
            double speed = e.going.magnitude;
            return speed > LaidFrom && Vector3d.Dot(e.along, e.going) < -0.5 * speed;
        }
        const float LaidFrom = 25f;               // metres a second

        /// <summary>What this patch handed on in its last step, for Air to give to the patch that holds the ship's trail.</summary>
        public List<Handoff> Handing => handing;
        public float HandNozzle => handNozzle;
        /// <summary>The patch this one last gave its smoke to (see Air.Deliver).</summary>
        public Site TrailSite;
        /// <summary>How fast the ship this patch goes along with is going, in the scene's axes.</summary>
        public Vector3d ShipGoing => frame.east * ridesGoing.x + frame.up * ridesGoing.y + frame.north * ridesGoing.z;

        /// <summary>
        /// How much of an engine's smoke there is to see, for the air it comes out into (1 at the ground). What a rocket
        /// puts out is the same at any height, but what makes a trail of it is the air: it holds the smoke together and
        /// makes cloud of its steam, and as the air thins the same smoke is spread through more and more room and is a
        /// thin veil, then nothing. A solid motor's, which is grit and not steam, goes on being seen far higher than a
        /// liquid engine's: on Kerbin a liquid engine's is a quarter of itself by fifteen kilometres and gone by thirty, a
        /// solid's a fifth at twenty-five. (Made as thick at every height and only let go the sooner, as until 2026-10-10,
        /// it was a solid cone behind a rocket twenty kilometres up, and wider than the flame it came from.)
        /// </summary>
        public static float Seen(float air, float amount)
        {
            float left = 1.25f * Mathf.Pow(Mathf.Max(air, 0f), Mathf.Lerp(0.8f, 0.4f, Mathf.Clamp01(amount)));
            // (and gone by the thinnest air a trail is laid in, not cut off there)
            left *= Mathf.Clamp01((air - TrailAir) / (2f * TrailAir));
            return left < 0.02f ? 0f : Mathf.Min(left, 1f);
        }

        /// <summary>
        /// The thinnest air an engine's trail is laid in, against the ground's (about fifty kilometres up on Kerbin): far thinner
        /// than holds smoke of any other kind (see Plan.vacuum, under which an explosion is a vacuum's), for a rocket's exhaust is
        /// not smoke alone: its water freezes as the gas spreads, and the ice is seen far higher than smoke would be, as the
        /// plume of a launch is at dusk. Its owner says how much of it there is (Rocket Smoke makes more of it where it is ice).
        /// (Until 0.8.0 a trail ended where the air did for explosions, at four thousandths of the ground's, some thirty-one
        /// kilometres up: a rocket's trail stopped in mid-air.)
        /// </summary>
        public const float TrailAir = 0.0001f;
        /// <summary>Whether the air here is too thin to hold even an engine's trail (see TrailAir).</summary>
        bool Smokeless => air < TrailAir;

        /// <summary>(Metres a second: a rocket's trail is laid no wider for going faster than this. It is laid wider the faster the rocket goes, four and a half times as wide by here: left to go on so, it was eleven times as wide at orbital speed.)</summary>
        public const float WidestAt = 700f;

        /// <summary>
        /// How much smoke an engine makes, a second, in the units of a puff's mass (its mass is how much it hides over its
        /// width): as much as the trail it used to lay (see Vents: so many puffs a second of so much each).
        /// </summary>
        public static float SmokeMade(in Exhaust e, float speed, float q, out float laid, out float wide)
        {
            wide = e.nozzle * 2.1f * (1f + Mathf.Min(speed, WidestAt) / 200f);
            float standing = (26f + 34f * Mathf.Sqrt(e.amount)) * e.running;
            laid = Mathf.Max(speed / (0.6f * wide), standing) * q * (0.45f + 0.55f * Mathf.Sqrt(e.amount));
            // (each puff 0.7 to 1.4 times six times the amount times its width squared, and its width 0.75 to 1.25 times the jet's: on average 6.4 times)
            return laid * 6.4f * e.amount * wide * wide;
        }

        /// <summary>
        /// What an engine's young smoke comes to once its push is spent, going at this speed: how wide it is, and how far
        /// from the nozzle's own way through the air it lies, along the jet. Reckoned in one place for the two that must
        /// agree about it: the ship's patch, which makes the young smoke (see YoungSmoke), and the patch of air that is laid
        /// the trail the young smoke gives way to (see Vents), which is laid there, that wide, from the first. (Laid as an
        /// engine's trail used to be, as wide as the jet at the flame's end and thrown on from there to swell, it lay ten
        /// metres and more to one side of the young smoke behind a rocket flying aslant, and was half as wide again.)
        /// </summary>
        void YoungEnds(in Exhaust e, float air, Vector3 along, Vector3 going, float wide, float far, out float widest, out float thrown)
        {
            float length = Mathf.Max(e.flame, 4f * e.nozzle);
            float jet = Mathf.Max(6.25f * length, 60f), thin = ThinOf(air);
            float lasts = length * Mathf.Lerp(1f, 0.45f, thin) / jet, slows = 0.375f / lasts;
            float travels = 0.85f * jet / (slows * Mathf.Clamp(Mathf.Sqrt(air), 0.55f, 2.2f));
            // (a little wider than the trail's puffs used to be laid, and wider again where the air is thin and there is less
            // to hold the jet in; nor ever less than a jet widens standing still, by six parts in a hundred of the way it goes)
            widest = Mathf.Max(1.4f * wide * (1f + 0.2f * thin), 0.75f * e.nozzle + 0.06f * travels);
            // (and in thin air as wide as the flame's own fan where it ends, whatever is wider: high up, with next to no air to
            // hold it in, the gas turns out from the nozzle's lip, and what the flame becomes is as wide as the flame was; the
            // trail then goes on spreading, see Vents. Laid no wider than in thick air, as until 0.8.0, a rocket's trail forty
            // kilometres up was a white rod a third as wide as the flame it came out of. Spread here as far as the trail goes,
            // the young smoke's puffs swelled into a string of white balls before they were handed on.)
            Plume look = Plumes[Mathf.Clamp(e.tint, 0, FireKinds - 1)];
            widest = Mathf.Max(widest, 0.7f * e.nozzle + Fans(look, thin) * Reach(look, length, thin));
            float shipSpeed = going.magnitude;
            // (as its puffs go on the whole: see YoungSmoke, where each has its own speed by where across the jet it is)
            float speed = 0.72f * jet;
            float faster = Mathf.Max(1f, (along * speed - going).magnitude / speed);
            thrown = travels / (faster * Sooner(travels, far, shipSpeed));
        }

        /// <summary>How wide (a radius, metres) an engine's gas spreads to, once it is at the air's own pressure: about as the square root of how much thinner the air is than the gas leaving the nozzle (taken as seven tenths of the ground's).</summary>
        static float Balanced(in Exhaust e, float air) => e.nozzle * Mathf.Sqrt(0.7f / Mathf.Max(air, TrailAir));

        /// <summary>How many times sooner young smoke spends its push, and does its widening, for the ship's going at speed: so that it has done both by where its trail takes over from it (see YoungSmoke).</summary>
        static float Sooner(float travels, float far, float shipSpeed) =>
            Mathf.Lerp(1f, Mathf.Max(1f, 3f * travels / Mathf.Max(far, 1f)), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LaidFrom, 120f, shipSpeed)));

        /// <summary>
        /// An engine's smoke in the patch of air that goes along with its ship: made at the nozzle with the flame's gas,
        /// leaving it as fast, slowing more gently (it is what the flame becomes, and goes on past where the flame ends),
        /// widening as a jet does; hot, and so showing no smoke until it has cooled, over the last half of the flame. As
        /// many puffs as keep each within a fifth of its width of the next where it comes to show, so that the column is one
        /// thing from where it begins.
        /// </summary>
        void YoungSmoke(ref Vent vent, in Exhaust e, Vector3 rim, Vector3 along, Vector3 going, float dt, float q)
        {
            float shipSpeed = going.magnitude;
            float length = Mathf.Max(e.flame, 4f * e.nozzle);
            float jet = Mathf.Max(6.25f * length, 60f);                 // (as the flame's gas goes: see Flame)
            float thin = Thin;
            float reach = length * Mathf.Lerp(1f, 0.45f, thin), lasts = reach / jet;
            float seen = Seen(air, e.amount);
            if (seen <= 0f) return;
            float made = SmokeMade(e, shipSpeed, q, out float laid, out float wide) * seen;
            // How fast the puffs come apart where they come to show: they leave the nozzle at the jet's speed, and the air they
            // are put out into goes back past the ship at the ship's. As many a second as keep each within a fifth of its
            // width of the next there.
            float apart = 0.6f * jet + shipSpeed;
            // (Within a fifth of its width, not half: the grid of a ship's patch is fine enough to draw each puff as the ball it
            // is, and at half its width apart the column under the flame was a string of beads.)
            float rate = Mathf.Clamp(apart / (0.2f * wide), 0.8f * laid, 700f * Mathf.Max(q, 0.3f));
            if (rate <= 0f) return;
            // (One puff in so many goes on to the trail, with the smoke of them all in it: which, is settled as they are made,
            // in turn. Settled by chance as they were handed on, here two together went and there none, and the trail began in lumps.)
            handThin = Mathf.Max(1f, rate / Mathf.Max(laid, 1f));
            handNozzle = e.nozzle;
            // (Handed on once it is well clear of the flame and of what the flame stirs up: far enough that the handing on is
            // not to be seen against the flame, near enough that this patch, and with it the flame's grid, stays small.)
            handFar = Mathf.Max(handFar, Mathf.Clamp(1.7f * length, 22f, 90f));
            youngFed = time;
            // (the stretch that last frame's puffs have left behind them, as for the flame: see Flame)
            float span = stepDt > 1e-4f ? stepDt : dt;
            vent.due += rate * span;
            int puffs = Mathf.Min((int)vent.due, 96);
            vent.due -= (int)vent.due;
            if (puffs <= 0) return;
            float each = made / rate;
            float slows = 0.375f / lasts;
            // It cools into view over the last part of the flame and some way past it, each puff at a place of its own: the
            // gas there is still mixing with the air, and the soot in it shows as it cools, a little and then more. (Cooled
            // three times as fast, from 1.68 a lasts, all of it was soot within a third of the flame's reach, where it was
            // still as narrow as the nozzle: seven times as thick to look through as the trail behind it, it hid the rest of
            // the flame, and began at a line across the jet, at the same place for every puff. Its owner, 2026-10-25: "the
            // smoke has a hard line near the rocket fire".)
            float cools = Settings.YoungCools / lasts * (1f - 0.75f * thin);
            float hangs = Hangs();
            float stays = Lingers(e.lasts, hangs, shipSpeed);
            float r0 = 0.75f * e.nozzle;
            // How wide it gets, and over how far. Its push takes it so far through still air (the mover takes the push away at
            // this rate, see RunChunk), and over that way it widens, as a jet does, to a width it then keeps but for what
            // mixing adds: a little wider than the trail's puffs used to be laid, and wider again where the air is thin and
            // there is less to hold the jet in; nor ever less than a jet widens standing still, by six parts in a hundred of
            // the way it goes. (Until 2026-10-10 it widened by so much a metre for as long as its push lasted, and in thin air
            // by a fifth of a metre more: behind a fast rocket high up, where the trail is laid wide and the push lasts
            // long, each puff swelled to four times the trail's width within a rocket's length of the flame.)
            float travels = 0.85f * jet / (slows * Mathf.Max(grip, 0.55f));
            YoungEnds(e, air, along, going, wide, handFar, out float widest, out _);
            float swell = (widest - r0) / travels - 0.02f;
            // Whether its trail is laid straight into the air (see LaidStraight). Then what is made here is for show: none of
            // it goes on to the trail; it is all this patch's until it gives way to the trail (see Hand). And so that it is
            // as wide by then as the trail it gives way to, it spends its push and does its widening sooner the faster the
            // ship goes: within the way to where the trail begins, at speed, not within three times that.
            bool straight = LaidStraight(e);
            float sooner = Sooner(travels, handFar, shipSpeed);
            // The air this is put out into, as this patch has it: going back past the ship at the ship's speed.
            Vector3 past = -going;
            Vector3 across = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized, over = Vector3.Cross(along, across);
            for (int k = 0; k < puffs; k++)
            {
                int i = Add();
                if (i < 0) break;
                ref P o = ref p[i];
                // (in turn from a list that fills the stretch and the nozzle's mouth evenly, as the flame's gas is: see Flame.
                // Placed by chance, the few puffs of a frame bunched, and the column began as a row of balls.)
                int nth = vent.puffed++ & 0xFFFFF;
                float since = (k + (float)(nth * 0.8191725133961645 % 1.0)) / puffs * span;           // how long ago within that stretch it left
                float turn = (float)(nth * 0.6710436067037893 % 1.0) * Mathf.PI * 2f, out_ = Mathf.Sqrt((float)(nth * 0.5497004779019703 % 1.0));
                Vector3 side = across * Mathf.Cos(turn) + over * Mathf.Sin(turn);
                // (It is made in the jet's outer layers, which are slower than its middle. How fast goes by where across the
                // jet it is and by next to nothing else: each given a speed of its own by chance, a tenth either way, the
                // puffs overtook one another, and within a few metres lay as chance would have laid them, here four in a
                // metre and there none: a column of lumps as wide as itself.)
                float speed = jet * 0.85f * (1f - 0.3f * out_ * out_) * Random.Range(0.98f, 1.02f);
                Vector3 c = rim + side * (out_ * 0.9f * e.nozzle);
                Vector3 push = along * speed + side * (out_ * speed * 0.08f);
                // It is the air's from the first: what a rocket puts out is brought to rest in the air it is put out into
                // within a flame's length or two, and what is seen of it from the ship goes back past the ship at the ship's
                // own speed, and its push besides. (Until 2026-10-10 it left as the ship's, going along with it, for the air to
                // take up as it would any smoke: which thin air does slowly. Behind a rocket twenty kilometres up the smoke
                // of the last second kept up with the rocket, ten times as much of it to a metre there as in the trail it
                // thinned out into, and swelling: a dome on the end of the flame.) So it covers the ground from the nozzle
                // this many times faster than its push alone would take it; and all that it does on the way, it does that
                // many times sooner: it has cooled, and its push is spent, and it is as wide, as far from the nozzle at any
                // speed as standing still. The smoke comes to show where the flame ends, however fast the rocket goes.
                float faster = Mathf.Max(1f, (past + push).magnitude / speed);
                o.x = c.x; o.y = c.y; o.z = c.z;
                o.vx = past.x; o.vy = past.y; o.vz = past.z;
                o.kx = push.x; o.ky = push.y; o.kz = push.z;
                o.kloss = slows * faster * sooner; o.drag = 3.5f;
                o.r = r0 * Random.Range(0.85f, 1.15f);
                o.grow = 0.5f * wide;
                o.swell = (0.02f + swell) * faster * sooner - 0.02f;
                o.turb = (2f + 6f * out_ * out_) * (1f - 0.6f * thin);
                o.rise = Random.Range(0.5f, 1.8f);
                o.heat = Random.Range(0.95f, 1.05f);
                o.cool = cools * faster * Random.Range(Settings.YoungCoolLo, Settings.YoungCoolHi);
                o.mass = each * Random.Range(0.7f, 1.3f);
                o.life = stays * (Settings.TrailLingers > 0f ? Random.Range(0.85f, 1.15f) : Random.Range(0.6f, 1.3f));
                float tone = e.shade * Random.Range(0.82f, 1.22f);
                o.ar = tone; o.ag = tone * (1f - 0.05f * e.warm); o.ab = tone * (1f - 0.14f * e.warm);
                o.tint = (byte)Mathf.Clamp(e.tint, 0, FireKinds - 1);
                o.flags = Exhausted;
                if (straight)
                {
                    // (its place in the trail is taken already: marked as handed on from the first, with no time set for it to be gone by)
                    o.flags |= HandedOn;
                    o.fadeIn = ForShow;
                }
                else
                {
                    vent.kept += 1f / handThin;
                    if (vent.kept >= 1f) { vent.kept -= 1f; o.flags |= Kept; }
                }
                // (where, and how, it would have got to by now: see Since)
                Since(ref o, since, past);
                o.tile = Random.value < 0.25f ? Wispy() : Lumpy();
                Born(i);
            }
        }

        /// <summary>
        /// (Each step, in a patch that goes along with a ship.) The young smoke that the ship has left far enough behind is
        /// the air's now: a copy of each such puff (or of one in so many, carrying the others' smoke: see YoungSmoke) is put
        /// in the list for the patch that holds the trail (see Air.Deliver), to come on there over as long as this one
        /// takes to fade here; this one fades meanwhile (see the mover) and is let go.
        /// </summary>
        void Hand(float dt)
        {
            handing.Clear();
            if (!riding || !frame.Riding || handFar <= 0f) return;         // (once the ship has gone this patch stays where it is, and keeps what it has)
            float far2 = handFar * handFar;
            Vector3 by = ridesGoing;
            // (The game moves a ship fifty times a second whatever the frame rate: in one frame it has gone on by one such
            // step, in the next by two, or by none. The smoke in this patch goes with the ship, so here that shows in
            // nothing; but its copies stay in the air, and put down by where the ship stood at each frame they were laid in
            // lots that overlapped here and left a gap there, eight metres either way at six hundred metres a second. So the
            // ship is taken to be where it would be had it moved evenly: on from its last step by as long as this frame is past
            // it, less half a step, so that the copies are as often ahead of the smoke they are copies of as behind.)
            Vector3d even = ShipGoing * (Mathf.Clamp(Time.time - Time.fixedTime, 0f, Time.fixedDeltaTime) - 0.5f * Time.fixedDeltaTime);
            Vector3 back = by.sqrMagnitude > 1f ? -by.normalized : Vector3.zero;
            int forShow = 0;
            for (int i = 0; i < count; i++)
            {
                ref P q = ref p[i];
                if ((q.flags & HandedOn) != 0 && q.fadeIn < 0.5f * ForShow && q.life >= 0f)
                {
                    // A puff whose trail is laid straight into the air: it gives way to that trail by where it is, not by when
                    // (the shader is told where, every frame: see TuneCuts), and is let go once all of it is past where
                    // the trail shows whole: so far behind the nozzles, along the way the ship has come.
                    float behind = (q.x - youngRim.x) * back.x + (q.y - youngRim.y) * back.y + (q.z - youngRim.z) * back.z;
                    if (behind - 1.5f * q.r > 2f * handFar + 2f) { q.life = -1f; continue; }
                    forShow++;
                    continue;
                }
                if (q.mass <= 0f || q.life < 0f || (q.flags & HandedOn) != 0 || q.age < 0.02f) continue;
                if (q.x * q.x + q.y * q.y + q.z * q.z < far2 && q.age < 2.5f) continue;
                // (over as long as it takes to go as far again at the speed it is going past the ship: a stretch of the column as
                // long as the one before it, however fast that is)
                float sx = q.vx + q.kx, sy = q.vy + q.ky, sz = q.vz + q.kz;
                float cross = Mathf.Clamp(handFar / Mathf.Max(Mathf.Sqrt(sx * sx + sy * sy + sz * sz), 1f), 0.04f, 1.2f);
                float left = q.life - q.age;
                q.flags |= HandedOn;
                // (When it is gone from here, kept where a puff still coming on keeps how long that takes: the mover fades it out
                // by this, evenly. Given so much longer to live instead, as at first, it faded twice over at the end, as
                // everything does in the last fifth of its life, and the two together were thin half-way.)
                q.fadeIn = -(q.age + cross);
                if (left <= cross || (q.flags & Kept) == 0) continue;
                var l = new Handoff { p = q };
                // (Where it will be when its copy is first there to be moved, which is a frame from now: this frame's move on
                // from here. Begun where the puff is now, the copy was a frame behind it for good, tens of metres at speed and
                // not the same from frame to frame; and a frame behind it in coming on, so that the two together were less
                // than either all the way.)
                l.at = body.GetRelSurfacePosition(frame.ToWorld(new Vector3(q.x + sx * dt, q.y + sy * dt, q.z + sz * dt)) + even);
                // (Over the ground it is going as the air takes it here plus the ship's own way, which this patch goes along with.)
                l.going = body.GetRelSurfaceDirection(frame.east * (q.vx + by.x) + frame.up * (q.vy + by.y) + frame.north * (q.vz + by.z));
                l.push = body.GetRelSurfaceDirection(frame.east * q.kx + frame.up * q.ky + frame.north * q.kz);
                l.p.life = left; l.p.age = dt; l.p.fadeIn = cross;
                l.p.mass = q.mass * handThin;
                l.p.flags = Exhausted | Kept;
                handing.Add(l);
            }
            youngShown = forShow > 0;
        }

#if DEV
        /// <summary>(Every puff of smoke of this patch, a line each: how far behind a place it is along a line, how far off the line, how wide, how much, how hot, how old; for looking at how evenly a ship's smoke is laid. See Air.Column.)</summary>
        public void Column(System.Text.StringBuilder say, int nth, Vector3d from, Vector3d back)
        {
            frame.Refresh();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            for (int i = 0; i < count; i++)
            {
                if (p[i].mass <= 0f || p[i].life < 0f) continue;
                Vector3d off = frame.ToWorld(new Vector3(p[i].x, p[i].y, p[i].z)) - from;
                double behind = Vector3d.Dot(off, back);
                say.Append(string.Format(inv, "{0} {1} {2:F2} {3:F2} {4:F3} {5:F5} {6:F3} {7:F3} {8:F3} {9:F3} {10} {11:F1} {12:F2}\n", nth, riding ? 1 : 0, behind, (off - back * behind).magnitude, p[i].r, p[i].mass, p[i].heat, p[i].age, p[i].life, p[i].fadeIn, p[i].flags,
                                         Mathf.Sqrt((p[i].vx + p[i].kx) * (p[i].vx + p[i].kx) + (p[i].vy + p[i].ky) * (p[i].vy + p[i].ky) + (p[i].vz + p[i].kz) * (p[i].vz + p[i].kz)), time - shownTime));
            }
        }

        /// <summary>(What this patch holds of young smoke and flame, and what it hands on; or, for one that stays where it is, what it has taken.)</summary>
        public string YoungNow()
        {
            int smoke = 0, flame = 0, handed = 0, hot = 0;
            float mass = 0f, handedMass = 0f, lowMass = 0f;
            for (int i = 0; i < count; i++)
            {
                if (p[i].mass > 0f && p[i].life >= 0f)
                {
                    smoke++; mass += p[i].mass; if (p[i].heat > 0.5f) hot++;
                    if ((p[i].flags & HandedOn) != 0) handedMass += p[i].mass;
                    if (p[i].y - by0 < 12f) lowMass += p[i].mass;
                }
                else if (p[i].flame > 0f) flame++;
                if ((p[i].flags & HandedOn) != 0) handed++;
            }
            string grid = "; mass " + mass.ToString("F1") + " (handed " + handedMass.ToString("F1") + ", within 12 m of the box's floor " + lowMass.ToString("F1") + "); grid cells " + dX.ToString("F2") + " " + dY.ToString("F2") + " " + dZ.ToString("F2") + ", floor " + ny0.ToString("F1") + ", box floor " + by0.ToString("F1") + "; stride " + boxMaterial.GetVector("_VolGrid").x.ToString("F0") + " fine steps of " + boxMaterial.GetVector("_VolStep").x.ToString("F3") + " m";
            // (2026-11-23, for the two jumps in Engine Flames' ignite film, a cloud gone in a frame and a layer come in one: whether
            // and what of it is drawn, and where its box is, in its own axes)
            grid += "; drawn: grid " + (gridReady ? "ready" : "not ready") + ", box " + (box == null ? "none" : boxRenderer.enabled ? "on" : "off") + ", shown " + (time - shownTime).ToString("F2") + " s old"
                    + (leaving ? ", leaving" : "") + (mergeInto != null ? ", going into another" : "") + (mergedFrom != null ? ", taking " + mergedFrom.Length + " others'" : "") + (time <= looseTill ? ", bits by themselves" : "")
                    + "; particles' box " + bx0.ToString("F0") + ".." + bx1.ToString("F0") + " " + by0.ToString("F0") + ".." + by1.ToString("F0") + " " + bz0.ToString("F0") + ".." + bz1.ToString("F0")
                    + "; at " + (FlightGlobals.ActiveVessel != null ? frame.ToLocal((Vector3d)FlightGlobals.ActiveVessel.transform.position).ToString("F0") : "-") + " the ship";
            return (riding ? "ship's patch" : vented ? "trail" : "cloud") + ": " + count + " particles, " + smoke + " smoke (" + hot + " still hot, " + handed + " handed on and fading), " + flame + " flame; hands on at " + handFar.ToString("F0") +
                   " m, one in " + handThin.ToString("F1") + "; box " + (bx1 - bx0).ToString("F0") + " x " + (by1 - by0).ToString("F0") + " x " + (bz1 - bz0).ToString("F0") + ", cells " + cellNow.ToString("F2") + " m; grates " + grateCount + "; trenches " + trenches.Count + grid;
        }
#endif

        /// <summary>
        /// Whether a puff of young smoke handed on at this place belongs in this patch: where an engine's smoke laid there
        /// would feed it (a trail's patch takes so far of the trail and no further, see Feeds); and the cloud of a launch,
        /// which spreads far over the pad, a little further.
        /// </summary>
        public bool Keeps(CelestialBody where, Vector3d world) => Keeps(where, world, null);

        /// <summary>(p140d) from: the ship's patch handing it on (null for a pad's trench). A low trail's patch keeps only the
        /// young smoke of a ship whose engine's trail it holds: it reaches by its trail's speed, as far as a kilometre and more
        /// (see Feeds), and the smoke a missile launched after the first hands on at its rail went into the first one's trail
        /// along the runway (session 224, the RBS-15's, every flight with p140c: that patch "fed" at 8 s with no engine in it),
        /// not with the trail it lays itself into its launch's patch (Tune.LowTrailOwn 3 and over).</summary>
        public bool Keeps(CelestialBody where, Vector3d world, Site from)
        {
            if (SmokeLab.Tune.LowTrailOwn >= 3f && LowTrail && !HoldsTrailOf(from)) return false;
            if (Feeds(where, world)) return true;
            if (!vented || where != body || space || Smokeless || leaving || riding || mergeInto != null || mergedFrom != null || count > Settings.MaxParticles * 0.45f) return false;
            bool low = hasGround && ventFrom.y - GroundAt(ventFrom.x, ventFrom.z) < 30f;
            return low && (frame.ToLocal(world) - ventFrom).sqrMagnitude < 75f * 75f;
        }

        /// <summary>(p140d) Whether this patch holds the trail of an engine of that ship's patch (see Keeps).</summary>
        bool HoldsTrailOf(Site ship)
        {
            if (ship == null) return false;
            for (int n = 0; n < ship.ventCount; n++) if (Has(ship.vents[n].id)) return true;
            return false;
        }

        /// <summary>
        /// Smoke handed on from the patch that goes along with a ship: kept until this patch's next step, when the
        /// particles can be put in (they are being moved on another thread meanwhile). The first such smoke makes this
        /// the patch of an engine's trail, as being fed an engine's smoke does (see Fed).
        /// </summary>
        public void Adopt(List<Handoff> list, float nozzle, Vector3d going)
        {
            if (list.Count == 0) return;
            frame.Refresh();
            float speed = (float)going.magnitude;
            if (!vented)
            {
                vented = true;
                ventedAt = time;
                Vector3d first = body.position + body.BodyFrame.LocalToWorld(list[0].at.xzy).xzy;
                ventFrom = frame.ToLocal(first);
                if (count >= 50 || litOnce) turnDecided = true;
                if (count < 50)
                {
                    scale = Mathf.Clamp(2f + 6f * nozzle, 2.5f, 12f);
                    detailRepeat = Mathf.Clamp(scale * 0.55f + 3.5f, 4f, 26f);
                    fullLength = Mathf.Clamp(0.13f * scale, 0.8f, 4f);
                }
                if (!turnDecided)
                {
                    // (a trail left by an engine going fast, with no ground here for it to lie on, lies along the way it went: see TurnAlong)
                    turnDecided = true;
                    if (speed > 60f && (!hasGround || ventFrom.y - GroundAt(ventFrom.x, ventFrom.z) > TurnAbove))
                    {
                        Vector3 way = frame.DirToLocal(going) / speed;
                        TurnAlong(way);
                        lined = true; lineWay = way;            // (p140f: see Feeds)
                    }
                }
            }
            fedAt = time;
            fedSpeed = speed;
            adopting.AddRange(list);
        }

        /// <summary>(In the step, while nothing else is moving the particles.) The smoke handed on since the last step, put in: where it is, how it is going, and the billows of the smoke about it.</summary>
        void TakeAdopted()
        {
            if (adopting.Count == 0) return;
            frame.Refresh();
            Vector3d centre = body.position;
            foreach (Handoff l in adopting)
            {
                int i = Add();
                if (i < 0) break;
                P o = l.p;
                Vector3d world = centre + body.BodyFrame.LocalToWorld(l.at.xzy).xzy;
                Vector3 at = frame.ToLocal(world);
                Vector3 v = frame.DirToLocal(body.BodyFrame.LocalToWorld(l.going.xzy).xzy), k = frame.DirToLocal(body.BodyFrame.LocalToWorld(l.push.xzy).xzy);
                o.x = at.x; o.y = at.y; o.z = at.z;
                o.vx = v.x; o.vy = v.y; o.vz = v.z;
                o.ux = v.x; o.uy = v.y; o.uz = v.z;
                o.kx = k.x; o.ky = k.y; o.kz = k.z;
                o.seed = p[i].seed;
                // (and comes apart in lengths as the trail laid here does, see Breaks: l.at is where it is on the body)
                if (Settings.TrailLingers > 0f && (o.flags & Exhausted) != 0) o.life *= Breaks(l.at);
                p[i] = o;
                Born(i);
            }
            adopting.Clear();
        }

        // ================================================================== a launch pad's flame trench

        readonly List<Pad> trenches = new List<Pad>();

        /// <summary>
        /// (Since 2026-11-19.) Where in the world the light of a rocket's flame on its pad's cloud is, see Ends: at the flame's foot over
        /// the grate, so much of the way down the flame that is out in the open (FlameFoot), and never less than two metres over the
        /// grate. Settings.TestPadLamp 1: four tenths of the way down the whole flame, as until then (Air.PadsNow tells it).
        /// </summary>
        internal static Vector3d FlameLampAt(Pad pad)
        {
            if (Settings.TestPadLamp == 1f) return pad.flameAt + pad.flameAlong * (0.4 * pad.flameLong);
            Vector3d middle = (Vector3d)pad.middle, upward = (Vector3d)pad.up;
            double over = Vector3d.Dot(pad.flameAt - middle, upward), down = -Vector3d.Dot(pad.flameAlong, upward);
            // (how much of the flame is out in the open: from its nozzle's mouth down to the grate, or all of it where it ends over the grate)
            float seen = down > 0.2 ? Mathf.Clamp((float)(over / down), 0f, pad.flameLong) : pad.flameLong;
            Vector3d foot = pad.flameAt + pad.flameAlong * ((1.0 - (Settings.TryR >= 0f ? Settings.TryR : FlameFoot)) * seen);
            double under = 2.0 - Vector3d.Dot(foot - middle, upward);
            if (under > 0.0) foot += upward * under;
            return foot;
        }

        /// <summary>This patch holds the smoke that comes out of this pad's trench (see Air.Trenches).</summary>
        public void Trench(Pad pad, float nozzle)
        {
            if (!trenches.Contains(pad)) trenches.Add(pad);
            if (!vented)
            {
                frame.Refresh();
                vented = true;
                ventedAt = time;
                ventFrom = frame.ToLocal((Vector3d)pad.middle);
                turnDecided = true;                                         // (the cloud of a launch lies on the ground, every way at once)
                if (count < 50)
                {
                    scale = Mathf.Clamp(2.5f + 8f * nozzle, 3f, 12f);
                    detailRepeat = Mathf.Clamp(scale * 0.55f + 3.5f, 4f, 26f);
                    fullLength = Mathf.Clamp(0.13f * scale, 0.8f, 4f);
                }
            }
            fedAt = time;
        }

        /// <summary>
        /// The smoke that comes out at the ends of each pad's flame trench that feeds this patch: all that the engines
        /// standing over its grate blow down through it, coming out low and fast at both ends, along the ground and a
        /// little up the ramp each end is, already cooled in the trench and stirred hard, and rolling up and out over the
        /// ground from there. (A trench takes a moment to fill when the engines light, and to empty when they stop: see Pad.fill.)
        /// </summary>
        internal const float FlameLights = 9f;      // (how strong the light of a rocket's flame on its pad's cloud is, at the flame's foot over the grate: a trench's end's glow is 1.8. Until 2026-11-19 3.5, from 19 m down the trench: see below. At 8 from there, and as wide as eight tenths of the flame's length, both of the pad's clouds were blown out to a glowing peach from 110 m, their lobes gone: `glare1`)
        internal const float FlameReach = 0.2f;     // (and how far it reaches, as so much of the flame's length: see Ends)
        internal const float FlameFoot = 0.33f;     // (and how high over the grate it is, as so much of the length of flame out in the open over it)
        internal const float FlameLine = 1f;        // (and on the smoke, how far up the flame from there its light comes from all along, as so much of the way to the nozzle's mouth: since 2026-11-20)
        internal const float DeckSteam = 0.35f;     // (and how much steam boils up off the deck round the flame's foot, as so much of what the trench's ends make between them: see Ends)
        void Ends(float dt, float q)
        {
            for (int t = trenches.Count - 1; t >= 0; t--)
            {
                Pad pad = trenches[t];
                if (pad == null || pad.site != this) { trenches.RemoveAt(t); continue; }
                float made = pad.made * pad.fill;
                // (how much its flame lights the cloud: as the trench fills while an engine burns over the pad, its jet down the grate
                // or not, and less as it climbs away, since 2026-11-20 (see Pad.Shine); TestPadShine 1: with the trench's filling alone)
                float shines = Settings.TestPadShine == 1f ? (made > 0f ? pad.fill : 0f) : pad.shine;
#if DEV
                // (development: say in the log when the flame's lamp on the cloud is kept up and when it is let go, and why)
                bool keeps = shines > 0f && pad.ends.Length > 0 && pad.flameLong > 0f;
                if (keeps != pad.lampKeptDev)
                {
                    pad.lampKeptDev = keeps;
                    Debug.Log("[VolumetricExplosions] (dev) a pad's flame lamp " + (keeps ? "kept up" : "let go") + " at " + Time.time.ToString("F2") + " s: made " + pad.made.ToString("F2") + ", fill " + pad.fill.ToString("F2") + ", shine " + pad.shine.ToString("F2") + ", flame " + pad.flameLong.ToString("F1") + " m, strongest " + pad.strongest.ToString("F2") + ", nozzle " + Vector3d.Dot(pad.flameAt - (Vector3d)pad.middle, (Vector3d)pad.up).ToString("F0") + " m over the grate");
                }
#endif
                if ((made <= 0f && shines <= 0f && pad.spill <= 0f) || pad.ends.Length == 0) continue;
                // (a patch lit by the flame is grown as often as one fed: see the grids' wait)
                fedAt = time;
                float hangs = Mathf.Max(0.3f, Settings.Smoke) * Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(air * 1.4f));
                float rate = Mathf.Clamp(20f + 16f * Mathf.Sqrt(made), 20f, 80f) * Mathf.Clamp(q, 0.3f, 1.5f);      // puffs a second at each end
                float each = 1.3f * made / (rate * pad.ends.Length);                                                       // (more of it: the trench's gale raises what lies in it)
                float speed = (24f + 36f * pad.strongest) * Mathf.Sqrt(pad.fill);
                // (how hard the air slows the trench's smoke running out along the ground: less, and so out further, for a bigger jet,
                // as the root of its push; see CloudSheet)
                float sheet = (Settings.TryCloudSheet > 0f ? Settings.TryCloudSheet : CloudSheet) * Mathf.Sqrt(1.4f / Mathf.Max(pad.power, 0.05f));
                // (and how fast it may still be running out when its own warmth lifts it off the ground: as fast as a puff blown out of
                // the trench at 60 m/s is SheetLifts out from the end for a Kerbal X, further as the fourth root of a bigger jet's push;
                // the fastest for the biggest jet the patch has had, the puffs already out having been blown out by it. See SheetLifts.)
                if (made > 0f)
                {
                    float liftsOut = (Settings.TrySheetLifts > 0f ? Settings.TrySheetLifts : SheetLifts) * Mathf.Sqrt(Mathf.Sqrt(Mathf.Max(pad.power, 0.05f) / 1.4f));
                    sheetLift = Mathf.Max(sheetLift, 1f / (sheet * (liftsOut + 1f / (sheet * 60f))));
                }
                // (The flame lights the cloud, since 2026-11-16. A launch's cloud is orange and yellow round the flame for the first
                // seconds, by day as much as by night: NASA's KSC-20200530-PH-AWG04_0008, KSC-02pp0483. The rocket's flame is far the
                // brightest thing there, tens of metres of it, and ours lit the ground and not the smoke. A lamp for it in this patch,
                // at the foot of the flame where it is out in the open, over the grate; it goes up with the rocket, and since 2026-11-20
                // dims as the flame climbs away (until then it went out over a second when the jet no longer reached the grate: see
                // Pad.Shine). TestMass 1: none.)
                // (Until 2026-11-19 the lamp was four tenths of the way down the flame, as wide as half its length: for the Kerbal X's
                // flame of 49 m going straight down the grate, 19.6 m under it, down in the trench, reaching 24 m. Its light came up
                // weakly and evenly over the whole of both clouds, out of the trench's ends 11 and 12 m from the grate's middle: no
                // part of them got much, and the clouds were white with a little warmth (`lift_before`), where in NASA's photograph of
                // the Falcon 9 of 30 May 2020 (KSC-20200530-PH-AWG03_0010) the billows beside the flame are orange and gold and those
                // further off white. Now at the flame's foot over the grate, a third of the way up the length of it that is out in the
                // open (two metres over the grate at the least, where the rocket still stands on it and its flame goes straight down
                // the trench), reaching a fifth of the flame's length, and stronger; see FlameLampAt. Settings.TestPadLamp 1: as until then;
                // TryV, TryQ and TryR: the strength, the reach and the height as FlameLights, FlameReach and FlameFoot have them.)
                if (pad.flameLong > 0f && shines > 0f && Settings.TestMass != 1f)
                {
                    Vector3 flameAt = frame.ToLocal(FlameLampAt(pad));
                    // (And on the smoke its light comes from all along the flame, since 2026-11-20: from its foot up to the nozzle's
                    // mouth, FlameLine of the way. From its foot alone, the billows high up beside the flame were lit no more than those
                    // as far from its foot, where in NASA's photographs by night they are cream as high as the flame reaches; and as
                    // the foot climbed through the steam with the rocket, the light on all of it fell at once for a few frames, the dip
                    // near 4.5 s into every night launch film (3.5 to 5 levels of 255 then; along the line 1.1 at most, for a frame).
                    // On the ground, and for which slot it has, the lamp is where it was. Settings.TestLampLine 1: as until then.)
                    Vector3 flameLine = Settings.TestPadLamp == 1f ? Vector3.zero : (frame.ToLocal(pad.flameAt) - flameAt) * (Settings.TryLampLine >= 0f ? Settings.TryLampLine : FlameLine);
                    float flameWide, flameStrong;
                    if (Settings.TestPadLamp == 1f)
                    {
                        flameWide = Mathf.Max(6f, 0.5f * pad.flameLong);
                        flameStrong = (Settings.TryV >= 0f ? Settings.TryV : 3.5f) * pad.strongest * shines;
                    }
                    else
                    {
                        flameWide = Mathf.Max(4f, (Settings.TryQ >= 0f ? Settings.TryQ : FlameReach) * pad.flameLong);
                        flameStrong = (Settings.TryV >= 0f ? Settings.TryV : FlameLights) * pad.strongest * shines;
                    }
                    int flameOwner = 0x5eed + 31 * t + 29;
                    int lit = OwnLamp(pad.flameLamp, flameOwner);
                    if (lit < 0)
                    {
                        lit = AddLamp(flameAt.x, flameAt.y, flameAt.z, flameWide, flameStrong, 0.6f, (byte)Mathf.Clamp(pad.tint, 0, FireKinds - 1), true, 0f, 0f);
                        lamps[lit].quiet = true;
                        lamps[lit].owner = flameOwner;
                    }
                    else
                    {
                        ref Lamp lamp = ref lamps[lit];
                        lamp.x = flameAt.x; lamp.y = flameAt.y; lamp.z = flameAt.z; lamp.r = flameWide; lamp.age = 0f; lamp.peak = flameStrong;
                        // (p234, 2026-12-18: its colour as the fire's now, and not as it was when the lamp was made. A kerosene
                        // engine's first half second is its igniter's green (Engine Flames' Moment), and the lamps made then kept
                        // it: the pad's cloud lit green for the whole launch, and nowhere else. The owner, 12-18: "The green fire
                        // only happens on the launchpad".)
                        lamp.tint = (byte)Mathf.Clamp(pad.tint, 0, FireKinds - 1);
                    }
                    lamps[lit].lx = flameLine.x; lamps[lit].ly = flameLine.y; lamps[lit].lz = flameLine.z;
                    pad.flameLamp = lit;
                }
                // (the steam and the trench's glow from here on only while its jet goes down the grate, or the trench is emptying; and
                // since 2026-11-23 the steam off the deck while the jet lands on the deck round the grate, missing it: see DeckSpill)
                float spilled = Settings.TestFeed == 1f ? 0f : pad.spill;
                if (made <= 0f && spilled <= 0f) continue;
                // (and the warmth that makes its cloud climb, see PadCloud: from the middle of the grate, as wide as the trench's ends are far out)
                padHeatNow += (Settings.TryCloudHeat >= 0f ? Settings.TryCloudHeat : CloudHeat) * pad.power * pad.fill;
                cloudMiddle = frame.ToLocal((Vector3d)pad.middle);
                cloudWorld = (Vector3d)pad.middle;
                cloudReach = 0f;
                for (int n = 0; n < pad.ends.Length; n++)
                {
                    if (pad.ends[n] == null) continue;
                    Vector3 off = frame.ToLocal((Vector3d)pad.ends[n].position) - cloudMiddle;
                    off.y = 0f;
                    if (off.magnitude > cloudReach) cloudReach = off.magnitude;
                }
#if DEV
                cloudPower = pad.power;
#endif
                // (And steam off the deck round the flame's foot, since 2026-11-19. At a real pad water is poured over the deck at
                // ignition, and steam boils up all round the rocket's base as well as out of the trench's end: in NASA's photographs
                // of the Falcon 9 of 30 May 2020 (KSC-20200530-PH-AWG03_0010) and of Shuttle launches (KSC-02pp0483) the base stands
                // in a mass of it, lit orange and gold by the flame, as wide as two or three of the rocket. Ours came out of the
                // trench's ends alone, 11 and 12 m off, and the flame's light fell on nothing there. Off the edge of the grate, out
                // and up, DeckSteam as much again as the trench's ends make between them. TestDeck 1: none, as until then; TryS:
                // so much instead.)
                float deck = Settings.TestDeck == 1f ? 0f : Settings.TryS >= 0f ? Settings.TryS : DeckSteam;
                if (deck > 0f && pad.flameLong > 0f && pad.halfA > 1f && pad.halfB > 1f)
                {
                    Vector3 mid = frame.ToLocal((Vector3d)pad.middle);
                    Vector3 sideA = frame.DirToLocal((Vector3d)pad.axisA), sideB = frame.DirToLocal((Vector3d)pad.axisB);
                    // (and since 2026-11-23 DeckSpill of what of the jet lands on the deck round the grate, missing it: see DeckSpill)
                    float deckMade = deck * made + DeckSpill * spilled;
                    float deckRate = Mathf.Max(rate, Mathf.Clamp(20f + 16f * Mathf.Sqrt(deckMade), 20f, 80f) * Mathf.Clamp(q, 0.3f, 1.5f)) * 0.8f, deckEach = 1.3f * deckMade / deckRate;
                    float deckSpeed = (6f + 10f * pad.strongest) * Mathf.Sqrt(Mathf.Max(pad.fill, pad.lands));
                    pad.deckDue += deckRate * dt;
                    int deckPuffs = Mathf.Min((int)pad.deckDue, 24);
                    pad.deckDue -= (int)pad.deckDue;
                    for (int k = 0; k < deckPuffs; k++)
                    {
                        int i = Add();
                        if (i < 0) break;
                        ref P o = ref p[i];
                        // (from a place along one of the grate's four edges, going out from its middle)
                        float along = Random.Range(-1f, 1f);
                        int edge = Random.Range(0, 4);
                        Vector3 offset = edge == 0 ? sideA * pad.halfA + sideB * (along * pad.halfB)
                                       : edge == 1 ? -sideA * pad.halfA + sideB * (along * pad.halfB)
                                       : edge == 2 ? sideB * pad.halfB + sideA * (along * pad.halfA)
                                       : -sideB * pad.halfB + sideA * (along * pad.halfA);
                        Vector3 outward = new Vector3(offset.x, 0f, offset.z);
                        outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.right;
                        o.r = Random.Range(1.4f, 2.4f);
                        Vector3 c = mid + offset;
                        c.y = mid.y + 0.6f * o.r + Random.Range(0f, 1.5f);
                        float fast = deckSpeed * Random.Range(0.6f, 1.2f);
                        Vector3 push = (outward + Vector3.up * Random.Range(0.25f, 0.7f)) * fast;
                        o.x = c.x; o.y = c.y; o.z = c.z;
                        o.kx = push.x; o.ky = push.y; o.kz = push.z;
                        o.kloss = 1.6f; o.drag = 3.5f;
                        o.grow = 0.6f * o.r;
                        o.swell = 0.12f + Swell(outward, fast, 1.6f, o.r);
                        o.turb = 6f;
                        o.rise = Random.Range(1.2f, 3.2f) * (1f + 1.2f * Mathf.Clamp01((pad.shade - 0.6f) / 0.3f));
                        o.mass = deckEach * Random.Range(0.7f, 1.3f);
                        o.life = Settings.TrailLingers > 0f ? Lingers(pad.lasts, hangs, 0f) * Random.Range(0.85f, 1.15f) : pad.lasts * hangs * Random.Range(0.6f, 1.3f);
                        if (CloudKind()) { o.kind = Cloud; o.life *= CloudLonger; }
                        o.fadeIn = 0.15f;
                        // (boiled water, white: not the engine's smoke that the trench's ends carry out with theirs. With that smoke's
                        // tone and warmth, what was left round the pad after the rocket had gone was tan, as dust is: `lift_deck`.)
                        float tone = Mathf.Lerp(pad.shade, 0.88f, 0.75f) * Random.Range(0.92f, 1.06f);
                        o.ar = tone; o.ag = tone; o.ab = tone;
                        o.tint = (byte)Mathf.Clamp(pad.tint, 0, FireKinds - 1);
                        o.flags = Exhausted;
                        o.tile = Lumpy();
                        Born(i);
                    }
                }
                // (the trench's ends only while something goes down the grate, or the trench is emptying: what lands on the deck comes off the deck)
                if (made <= 0f) continue;
                for (int n = 0; n < pad.ends.Length; n++)
                {
                    Transform end = pad.ends[n];
                    if (end == null) continue;
                    Vector3 dir = frame.DirToLocal((Vector3d)end.forward);
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 1e-4f) continue;
                    dir = dir.normalized;
                    Vector3 across = new Vector3(dir.z, 0f, -dir.x);
                    Vector3 mouth = frame.ToLocal((Vector3d)(end.position + end.forward * 1.5f));
                    // (The ground in front of it, looked for: the end is a hole low in the side of the pad, metres under its deck,
                    // and until this patch has sounded the ground about it, it takes the ground to be as level as the deck.)
                    float ground = hasGround ? GroundAt(mouth.x, mouth.z) : mouth.y;
                    Vector3 upward = (Vector3)frame.up;
                    if (Physics.Raycast(end.position + end.forward * 1.5f + upward * 6f, -upward, out RaycastHit below, 20f, 1 << 15, QueryTriggerInteraction.Ignore))
                        ground = frame.ToLocal((Vector3d)below.point).y;
                    float w = pad.wide[n], h = pad.tall[n];
                    // (The fire down in the trench lights the smoke coming out of it: at night its ends glow, and the clouds
                    // rolling out of them are lit from inside and below.)
                    Vector3 glowAt = mouth - dir * 1.5f;
                    glowAt.y = ground + 0.7f * h;
                    int owner = 0x5eed + 31 * t + n;
                    float glows = Mathf.Max(3f, 1.2f * (w + h)), strength = 1.8f * pad.strongest * pad.fill;
                    // (its own lamp, wherever in the list it now is; a new one only where it has none: see OwnLamp)
                    int at = OwnLamp(n < pad.lamp.Length ? pad.lamp[n] : -1, owner);
                    if (n < pad.lamp.Length) pad.lamp[n] = at;
                    if (at < 0)
                    {
                        at = AddLamp(glowAt.x, glowAt.y, glowAt.z, glows, strength, 0.6f, (byte)Mathf.Clamp(pad.tint, 0, FireKinds - 1), true, 0f, 0f);
                        lamps[at].quiet = true;
                        lamps[at].owner = owner;
                        if (n < pad.lamp.Length) pad.lamp[n] = at;
                    }
                    else
                    {
                        ref Lamp lamp = ref lamps[at];
                        lamp.x = glowAt.x; lamp.y = glowAt.y; lamp.z = glowAt.z; lamp.r = glows; lamp.age = 0f; lamp.peak = strength;
                        lamp.tint = (byte)Mathf.Clamp(pad.tint, 0, FireKinds - 1);      // (p234: as the flame's lamp above)
                    }
                    pad.due[n] += rate * dt;
                    int puffs = Mathf.Min((int)pad.due[n], 24);
                    pad.due[n] -= (int)pad.due[n];
                    for (int k = 0; k < puffs; k++)
                    {
                        int i = Add();
                        if (i < 0) break;
                        ref P o = ref p[i];
                        float lateral = Random.Range(-1f, 1f);
                        Vector3 c = mouth + across * (lateral * w * 0.8f) + dir * Random.Range(0f, 2f);
                        o.r = Mathf.Min(w, h) * Random.Range(0.55f, 0.85f);
                        c.y = ground + o.r * 0.6f + Random.Range(0f, 0.6f) * h;
                        // (out along the ground and a little up the ramp: and spreading, the sides of it out to the sides)
                        float fast = speed * Random.Range(0.7f, 1.1f);
                        Vector3 push = (dir + Vector3.up * Random.Range(0.08f, 0.26f) + across * (lateral * 0.35f)) * fast;
                        o.x = c.x; o.y = c.y; o.z = c.z;
                        o.kx = push.x; o.ky = push.y; o.kz = push.z;
                        o.kloss = 1.6f; o.drag = 3.5f;
                        o.grow = 0.6f * o.r;
                        o.swell = 0.12f + Swell(dir, fast, 1.6f, o.r);
                        o.turb = 6f;
                        // (steam climbs: a launch's cloud is the pad's water boiled, hotter than the air by far, and it lifts off the ground
                        // and goes up as it spreads, where an engine's own smoke lies. By how pale it is. TestMass 1: as before.)
                        o.rise = Random.Range(1.2f, 3.2f) * (1f + (Settings.TestMass == 1f ? 0f : 1.2f * Mathf.Clamp01((pad.shade - 0.6f) / 0.3f)));
                        o.mass = each * Random.Range(0.7f, 1.3f);
                        o.life = Settings.TrailLingers > 0f ? Lingers(pad.lasts, hangs, 0f) * Random.Range(0.85f, 1.15f) : pad.lasts * hangs * Random.Range(0.6f, 1.3f);
                        if (CloudKind())
                        {
                            o.kind = Cloud; o.life *= CloudLonger;
                            // (and running out along the ground as a jet does along a wall, see CloudSheet)
                            if (Settings.TestSheet != 1f) { o.kind = Sheet; o.kloss = sheet; }
                        }
                        o.fadeIn = 0.12f;
                        // (the engines' smoke, paler for what of the trench it carries out with it)
                        float tone = Mathf.Lerp(pad.shade, 0.78f, 0.3f) * Random.Range(0.85f, 1.15f);
                        o.ar = tone; o.ag = tone * (1f - 0.04f * pad.warm); o.ab = tone * (1f - 0.1f * pad.warm);
                        o.tint = (byte)Mathf.Clamp(pad.tint, 0, FireKinds - 1);
                        o.flags = Exhausted;
                        o.tile = Lumpy();
                        Born(i);
                    }
                }
            }
        }

        // ================================================================== a launch's cloud, climbing as one warm body

        /// <summary>
        /// (Since 2026-11-23.) A launch's cloud is one warm body: the steam and smoke an engine drives out of the pad's trench and
        /// off its deck are far warmer than the air, and all of it together climbs, swelling as it draws the air in round it, and
        /// slowing only as the root of the time, for minutes, until it is up where the air is as warm as it is. Until then each of
        /// its puffs climbed by itself, a metre or two a second, its climbing gone within a few seconds: the cloud had come to its
        /// full size about four seconds after the rocket left the pad and stood there, a still heap of round lumps, where in NASA's
        /// film of Demo-2 from the berm (its isolated views, from 1:52 in) the cloud by the pad grows from four seconds after lift-off
        /// to ten by two thirds in height and a half in width, and goes on up (the owner, 2026-11-23: "I can't get over how much our smoke doesnt
        /// behave like real smoke"; set side by side in tools/dev/scratch-2026-11-23-pc/berm.py). As a thermal, the researchers'
        /// recipe (docs/research/smoke-2026-11-23, 01 and 03): warmed while the jet goes down the grate, by so much a second for
        /// each square metre of nozzle at full thrust (CloudHeat), which goes into its climbing over half a minute or so (CloudLets:
        /// what the jet puts in first drives the sheet of cloud rushing out low along the ground, and lifts it as that slows; with
        /// all of it at once, as a ball of warm air let go, the cloud was 185 m up ten seconds after lift-off by the researchers'
        /// reckoning, where NASA's film has it a few tens of metres tall then); pushed up by the warmth it has, with half as much air again
        /// as itself to move (a ball's); a quarter of a metre wider for each metre it climbs (CloudTakesIn); losing its warmth as it
        /// climbs into air that is warmer for its height than the air it left (CloudLayered); and drifting with the wind where it
        /// is. Inside it the smoke goes up its middle and comes down round its outside (as a blast's climbing fire does: see the
        /// mover), CloudTurn as hard, and every puff in it swells as it does: its lumps grow with it. And so do its billows, as a
        /// nuclear explosion's cap's do (see BeginNuke): a cloud that grows threefold with billows of a fixed size ends a smooth
        /// heap with a fine grain on it, where a real one is a cauliflower from first to last (the researchers' 03 and 12: lumps
        /// a fifth to a half of the cloud's size, growing with it instead of multiplying); up to CloudBillows times their size
        /// when it began. And as it climbs into cooler air its water condenses, which in damp air keeps it as thick to look
        /// through as the air it takes in would thin it (CloudKeeps, by the air's dampness from CloudDry to CloudWet: NASA's films
        /// of launches from Florida have the cloud a dense white heap for minutes, its middle far wider than when it began, where
        /// with its water kept as it was, as the researchers' 09 has it for a cooling tower's plume, it thinned to a wisp in
        /// 45 s: `cloud3`, 2026-11-23); its puffs last CloudLonger times as long as the trench's other smoke did; and what of it
        /// is left out of the cloud, on the ground, stays warm and climbs after it for a minute or so (CloudCools), where each
        /// puff's climbing was gone in seconds and a stem of it stood on the ground under the cloud for as long as it lasted (see
        /// Site.Cloud). TestCloud 1: none of it; 2: all of it but the billows; 3: all of it but the water, the lasting and the
        /// climbing after (as `cloud3`).
        /// </summary>
        internal const float CloudHeat = 60000f;      // (m4/s3 of buoyancy for each square metre of nozzle at full thrust: a Kerbal X, 1.4 m2 of nozzle down the grate for 4.3 s, warms its cloud 3.4e5 m4/s2, its middle 20 m up at ten seconds, 110 m at half a minute, 230 m at one and 400 m at two)
        internal const float CloudLets = 25f;         // (seconds: how long the warmth put in takes to go into the climbing, as it would were it let out at the same rate for ever)
        internal const float CloudTurn = 0.7f;        // (how hard it turns itself over as it climbs: 1 a blast's fire, 0.5 a fire's column)
        internal const float CloudStart = 1f;         // (how wide it is to begin with, as so much of the way out to the trench's ends and 15 m beyond)
        const float CloudBillows = 5f;                // (how much larger its billows may grow with it, at most)
        const float CloudLonger = 2.5f;               // (how many times as long as the trench's other smoke its puffs last: a kerosene rocket's, seven and a half minutes as set at first)
        const float CloudCools = 1f / 60f;            // (how fast its puffs' own warmth goes, per second: a small puff's, 0.24)
        const float CloudDry = 0.35f, CloudWet = 0.7f; // (how damp the air must be for its water to condense at all as it climbs, and to keep it as thick as it was)
        /// <summary>
        /// (Since 2026-11-23.) How hard the air slows the smoke a trench's end blows out along the ground, s/m2: as a jet along a wall
        /// is slowed, by the air it draws in, its speed falling as the cube of itself (as an engine's burning gas is, see the
        /// mover), so that its speed is as one over how far it has come and its front goes out as the root of the time. The
        /// researchers' 04 and 05 (their L1): for a rocket of a Kerbal X's push, about 35 m from each end at one second, 80 m at
        /// five, 110 m at ten and 160 m at twenty, slowing as it goes but never stopped; further for a bigger jet, as the root of
        /// its push (a Kerbal X's nozzles, 1.4 m2 at full thrust). Until then its push was taken away at so much of itself a
        /// second, as a blast's smoke's is, and it stopped dead some 40 m out, one heap at each end that grew no further after
        /// four seconds (the owner, 2026-11-23: "I can't get over how much our smoke doesnt behave like real smoke"). With
        /// 1.2e-3 a puff blown out at 60 m/s is 29 m out at one second, 79 m at five, 116 m at ten and 169 m at twenty.
        /// TestSheet 1: as until then; TryCloudSheet: so much instead.
        /// </summary>
        internal const float CloudSheet = 1.2e-3f;
        /// <summary>
        /// (Since 2026-11-23.) How far out from a trench's end the smoke it blows out along the ground runs before its own warmth
        /// lifts it off, metres, for a Kerbal X (its nozzles 1.4 m2 at full thrust), further as the fourth root of a bigger jet's
        /// push. A jet along a wall clings to it while its push far outweighs its warmth, and lifts off where the two are even (the
        /// researchers' 05: once its Richardson number is about one; their 01: the length over which a jet's push outweighs its
        /// warmth, M^(3/4)/F^(1/2), 100 to 120 m for a rocket of two meganewtons). A puff of it running out faster than one blown
        /// out at 60 m/s is there climbs by its own warmth as the fourth power of how much slower it would have to be: with
        /// CloudSheet, held down while it runs faster than 7.3 m/s, some eight seconds after it left the trench. And what the
        /// ramp out of the trench gives it upward goes as SheetClings a second. Until then each puff climbed by its own warmth
        /// from the moment it left the trench, the sheet sloping up from the ends and off the ground by eight seconds, where in
        /// NASA's film of Demo-2 from the berm the bank sits on the ground at eight seconds and after
        /// (`cloud-sheet-real-before-after.jpg`). TestSheet 2: neither, as at 13:16 that day (`cloud5`); TrySheetLifts: so far instead.
        /// </summary>
        internal const float SheetLifts = 100f;
        internal const float SheetClings = 3f;
        /// <summary>
        /// (Since 2026-11-23.) How much steam an engine's jet raises off the pad's deck where it lands round the grate, missing
        /// it, as so much of the smoke it carries there (as DeckSteam is of what goes down the grate). A jet spreads as it comes
        /// down, so that a rocket a few tens of metres up puts less and less of it down the grate and more on the deck round it,
        /// where at a real pad the water poured over the deck boils off it in a mass of steam all round the rocket's base and
        /// rolls out over the deck. Until then what missed the grate raised nothing, and the deck's steam went with the trench's
        /// share: both gone 4.3 s after a Kerbal X lit, its nozzle 84 m up, where a real launch's ground cloud is fed for 7 to
        /// 15 s (Apollo 11's) and grows for 10 to 20 s after lift-off (the researchers' 04). With the jet now reaching the pad
        /// further down (see Pads.Into), a Kerbal X's ground cloud is fed to its nozzle 160 m up, about six seconds (TestFeed 1:
        /// as until then).
        /// </summary>
        internal const float DeckSpill = 0.7f;
        const float CloudTakesIn = 0.25f;             // (how much wider it gets for each metre it climbs, by the air it draws in: a thermal off the ground's, 0.25 to 0.32)
        const float CloudLayered = 1.1e-4f;           // (how firmly the air keeps things at their own height, the square of its buoyancy frequency, 1/s2: Earth's standard air's)
        float padHeatNow, cloudHeld, cloudLift, cloudPush, cloudGrows, cloudReach, cloudBegunWide, cloudBegunRepeat, cloudKeeps;
        float sheetLift;                              // (how fast the smoke a trench blows out along the ground may still be running when its own warmth lifts it off: see SheetLifts)
        Vector3 cloudMiddle;
        Vector3d cloudWorld;
        static bool CloudKind() => Settings.TestCloud != 1f && Settings.TestCloud != 3f;

        /// <summary>
        /// (Since 2026-11-23.) Whether this patch's launch's cloud is still climbing: not to be made one with a trail's patch next to
        /// it, nor let go first to make room for another (see Air.Merge and LetOneGo), as a patch three seconds unfed and the
        /// oldest left by an engine is. The patch made of the two had no such cloud, and from some 50 s after lift-off the
        /// cloud climbed and swelled no more (`cloud3`, `cloud4`: the log of its climbing ends at 50 s in both).
        /// </summary>
        public bool Climbing
        {
            get
            {
                for (int n = 0; n < thermalCount; n++) if (thermals[n].pad) return true;
                return false;
            }
        }
#if DEV
        float cloudPower, cloudSaid = -1f, cloudBegan;
#endif

        void PadCloud(float dt)
        {
            float heat = padHeatNow;
            padHeatNow = 0f;
            int at = -1;
            for (int n = 0; n < thermalCount; n++) if (thermals[n].pad) { at = n; break; }
            if (at < 0)
            {
                cloudGrows = 0f;
                if (heat <= 0f || Settings.TestCloud == 1f || thermalCount >= thermals.Length) return;
                float start = Mathf.Clamp((Settings.TryCloudStart >= 0f ? Settings.TryCloudStart : CloudStart) * (cloudReach + 15f), 10f, 80f);
                float ground = hasGround ? GroundAt(cloudMiddle.x, cloudMiddle.z) : cloudMiddle.y;
                at = thermalCount++;
                // (begun half in the ground: it lies on it, as wide as the trench's ends throw their smoke out)
                thermals[at] = new Thermal { x = cloudMiddle.x, y = ground + 0.5f * start, z = cloudMiddle.z, a = start, w = 0f, top = float.MaxValue, turn = CloudTurn, pad = true };
                cloudHeld = 0f; cloudLift = 0f; cloudPush = 0f;
                cloudBegunWide = start; cloudBegunRepeat = detailRepeat;
                // (how much of its water condenses as it climbs: by how damp the air is where it begins, see above)
                float damp = Damp(cloudWorld, Planetarium.GetUniversalTime());
                cloudKeeps = CloudKind() ? Mathf.Clamp01((damp - CloudDry) / (CloudWet - CloudDry)) : 0f;
#if DEV
                cloudBegan = time; cloudSaid = time;
                Debug.Log("[VolumetricExplosions] (dev) a launch's cloud begun at " + Time.time.ToString("F2") + " s: " + start.ToString("F0") + " m wide, the trench's ends " + cloudReach.ToString("F0") + " m out, the engines " + cloudPower.ToString("F2") + " m2 at full thrust, warmed " + heat.ToString("F0") + " m4/s3, the air " + damp.ToString("F2") + " damp, its water kept " + cloudKeeps.ToString("F2"));
#endif
            }
            ref Thermal h = ref thermals[at];
            h.turn = Settings.TryCloudTurn >= 0f ? Settings.TryCloudTurn : CloudTurn;
            // (warmed; pushed up by its warmth, with its own air and half as much again to move; wider as it climbs; cooled by
            // climbing into air warmer for its height: see above)
            cloudHeld += heat * dt;
            float lets = cloudHeld * Mathf.Min(1f, dt / (Settings.TryCloudLets >= 0f ? Settings.TryCloudLets : CloudLets));
            cloudHeld -= lets;
            cloudLift += lets;
            float body = 4.18879f * h.a * h.a * h.a;
            cloudPush += cloudLift * dt;
            if (cloudPush < 0f) cloudPush = 0f;
            h.w = cloudPush / (1.5f * body);
            cloudGrows = CloudTakesIn * h.w / h.a;
            h.a += CloudTakesIn * h.w * dt;
            // (its billows as much larger as it is wider than it began: see above)
            if (Settings.TestCloud != 2f && cloudBegunWide > 0f) detailRepeat = cloudBegunRepeat * Mathf.Min(CloudBillows, h.a / cloudBegunWide);
            h.y += h.w * dt;
            cloudLift -= CloudLayered * body * h.w * dt;
            float height = hasGround ? h.y - GroundAt(h.x, h.z) : 10f;
            float wind = wind10 * Aloft(height);
            h.x += windX * wind * dt; h.z += windZ * wind * dt;
#if DEV
            if (time - cloudSaid >= 5f)
            {
                cloudSaid = time;
                Debug.Log("[VolumetricExplosions] (dev) a launch's cloud " + (time - cloudBegan).ToString("F0") + " s on: its middle " + height.ToString("F0") + " m up, " + h.a.ToString("F0") + " m wide, climbing " + h.w.ToString("F1") + " m/s, warmth " + cloudLift.ToString("E2") + " (" + cloudHeld.ToString("E2") + " still held), warmed " + heat.ToString("F0") + " m4/s3");
            }
#endif
            // (done once it is no longer warmed, has no warmth left and has all but stopped: from there it drifts)
            if (heat <= 0f && cloudLift <= 0f && cloudHeld < 1f && h.w < 0.05f) { thermals[at] = thermals[--thermalCount]; cloudGrows = 0f; }
        }

        // ---- the grates of pads under a patch that goes along with a ship (see Under, and the mover): what goes down through one goes into its trench
        const int MostGrates = 2;
        readonly float[] grateX = new float[MostGrates], grateZ = new float[MostGrates], grateAX = new float[MostGrates], grateAZ = new float[MostGrates],
                         grateBX = new float[MostGrates], grateBZ = new float[MostGrates], grateA = new float[MostGrates], grateB = new float[MostGrates];
        int grateCount;

        /// <summary>Where the grates of the pads near the ship are, in this patch's axes (for a patch that goes along with a ship: each frame).</summary>
        void Grates()
        {
            grateCount = 0;
            List<Pad> pads = Pads.All;
            for (int n = 0; n < pads.Count && grateCount < MostGrates; n++)
            {
                Pad pad = pads[n];
                if (pad.grate == null) continue;
                Vector3 at = frame.ToLocal((Vector3d)pad.middle);
                if (at.sqrMagnitude > 200f * 200f) continue;
                Vector3 a = frame.DirToLocal((Vector3d)pad.axisA), b = frame.DirToLocal((Vector3d)pad.axisB);
                a.y = 0f; b.y = 0f;
                if (a.sqrMagnitude < 0.5f || b.sqrMagnitude < 0.5f) continue;
                a.Normalize(); b.Normalize();
                int g = grateCount++;
                grateX[g] = at.x; grateZ[g] = at.z;
                grateAX[g] = a.x; grateAZ[g] = a.z; grateBX[g] = b.x; grateBZ[g] = b.z;
                grateA[g] = pad.halfA; grateB[g] = pad.halfB;
            }
        }

        /// <summary>Whether a place in this patch is over the grate of a pad (see Grates).</summary>
        bool OverGrate(float x, float z)
        {
            for (int g = 0; g < grateCount; g++)
            {
                float dx = x - grateX[g], dz = z - grateZ[g];
                float u = dx * grateAX[g] + dz * grateAZ[g], w = dx * grateBX[g] + dz * grateBZ[g];
                if (u > -grateA[g] && u < grateA[g] && w > -grateB[g] && w < grateB[g]) return true;
            }
            return false;
        }
    }
}
