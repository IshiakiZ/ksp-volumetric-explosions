using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace VolumetricExplosions
{
    /// <summary>The second half of a Site: what an explosion puts into the air, and the things that keep feeding it afterwards.</summary>
    public sealed partial class Site
    {
        // ================================================================== adding particles

        /// <summary>
        /// How much wider a puff gets for each metre a blast carries it (the metres added up the way the mover adds
        /// them), where the air is thin: so that by the time that air has stopped it, it is as much wider as it has
        /// been carried further than thick air would have let it go (see Wide). It holds no more smoke for that.
        /// </summary>
        float Swell(Vector3 way, float speed, float kloss, float r)
        {
            float wide = Wide;
            float sum = Mathf.Abs(way.x) + Mathf.Abs(way.y) + Mathf.Abs(way.z);
            return wide > 1.001f && speed > 0.01f && sum > 0.01f ? (wide - 1f) * r * kloss / (sum * speed * wide) : 0f;
        }

        /// <summary>
        /// Room made at once for so many more particles (a blast's, known before it lays them). Add grows the lists a doubling at
        /// a time, and a big tank's blast had them copied and made again up to three times over in the middle of its frame
        /// (4096 to 30000 particles; read on the PC, 2026-10-24): once here, to the size it will need.
        /// </summary>
        void Room(int more)
        {
            int want = Math.Min(Settings.MaxParticles, count + more);
            if (want <= p.Length) return;
            int size = p.Length;
            while (size < want) size *= 2;
            size = Math.Min(Settings.MaxParticles, size);
            Grow(size);
        }

        /// <summary>The lists of particles made so long, holding what they held, the old ones put away for another patch (see Spares.TakeList). (In the step: the mover is not working on them.)</summary>
        void Grow(int size)
        {
            p = Spares.Grown(p, size);
            draw = Spares.Grown(draw, size);
        }

        int Add()
        {
            if (Air.Alive >= Settings.MaxParticles) return -1;
            if (count >= p.Length)
            {
                int size = Math.Min(Settings.MaxParticles, p.Length * 2);
                if (size <= p.Length) return -1;
                Grow(size);
            }
            Air.Alive++;
            p[count] = default;
            p[count].lit = 1f;
            p[count].sky = 1f;
            p[count].seed = (LuckBits() & 0x7FFFFFFEu) | 1u;
            p[count].roll = Luck(0f, 360f);
            p[count].spin = Luck(-22f, 22f);
            return count++;
        }

        /// <summary>
        /// (Born, for gas laid this moment at a nozzle in the patch that goes along with its ship: nothing has carried it yet, so
        /// its billows begin where it is, and its round is the one the patch's new smoke takes. Looked up in the grid round it,
        /// as other new smoke's is, the billows cost more than all the rest of laying it, for what the gas streaming through
        /// replaces within the frame. `turn`, `pace` and `octave` as Fresh gives them, once for each nozzle.)
        /// </summary>
        void BornFresh(int i, float turn, float pace, int octave)
        {
            p[i].born = p[i].r;
            if ((p[i].flags & Exhausted) != 0) { float most = EngineCap; if (pace > most) { pace = most; octave = OctaveFor(most); } }
            p[i].turn = turn; p[i].pace = pace; p[i].octave = octave; p[i].rate = Settings.TestTurns >= 1f ? 1f / UsualRound : PerRound[octave];
            float x = p[i].x, y = p[i].y, z = p[i].z;
            p[i].ax = x; p[i].ay = y; p[i].az = z;
            p[i].bx = x; p[i].by = y; p[i].bz = z;
            p[i].ex = x; p[i].ey = y; p[i].ez = z;
            p[i].cx = x; p[i].cy = y; p[i].cz = z;
            p[i].dx = x; p[i].dy = y; p[i].dz = z;
            p[i].fx = x; p[i].fy = y; p[i].fz = z;
            // (its own speed, halved: it slows as soon as it meets the air, and what is ahead of it is not looked up, see above)
            Streamed(i, new Vector3(p[i].vx + p[i].kx, p[i].vy + p[i].ky, p[i].vz + p[i].kz) * 0.5f + airGoing * 0.5f);
            draw[i] = new ParticleSystem.Particle
            {
                position = new Vector3(x, y, z),
                startLifetime = 1000f,
                remainingLifetime = 1000f * (1f - (p[i].tile + 0.5f) / (Assets.Tiles * Assets.Tiles)),
                randomSeed = p[i].seed,
                startSize = 0f,
                startColor = new Color32(0, 0, 0, 0),
            };
        }

        /// <summary>
        /// (Since 2026-11-16.) Smoke that pours from one place carries its billows away with it. A set of billows begins afresh, for
        /// all the smoke on one round, at one moment (see Afresh): what was there then goes on showing the billows of where it was.
        /// But smoke that has left a nozzle or a fire since then was nowhere then. It was given the place of the smoke it was born
        /// into, which is smoke born a moment before at the same spot: so all that left in one round, tens of metres of a rocket's
        /// cloud on its pad at the speed it leaves, and the height of a fire's column, showed the billows of one spot, the same
        /// lump all along the stream and a different one only beside it: a cloud of fibres combed outward from the pad, a column
        /// like fur brushed upward; "super smooth and kind of soft", the owner. So new smoke from such a source is given the place
        /// it would have come from had the stream been running since each set began: back along the way the stream is going, by
        /// its speed times so long (which speed: see Born). Along the stream the billows then lie as far apart as the smoke that carries them, and go with it. (No further
        /// than StreamsFar: past that the place stays so far behind, and the smoke goes through its billows; at such speeds the
        /// eye cannot tell.) `going`: which way and how fast, in the site's axes, over the ground.
        /// </summary>
        void Streamed(int i, Vector3 going)
        {
            ref P q = ref p[i];
            float share = Streams;
            if (share <= 0f || q.rate <= 0f) return;
            // (the places are kept in the air the site's smoke is in, which goes along with it as a whole: see airGoing)
            float vx = going.x - airGoing.x, vy = going.y - airGoing.y, vz = going.z - airGoing.z, speed2 = vx * vx + vy * vy + vz * vz;
            if (speed2 < 0.25f) return;
            float round = share / q.rate, most = StreamsFar / Mathf.Sqrt(speed2);
            float t = q.turn - Mathf.Floor(q.turn);
            // (how long ago each set began afresh, by the sixths of the round in Afresh: a at its end, e a third through, b two thirds; c, d and f twice each)
            float sa = Mathf.Min(t * round, most), se = Mathf.Min(Part(t - 1f / 3f) * round, most), sb = Mathf.Min(Part(t - 2f / 3f) * round, most);
            float sc = Mathf.Min(0.5f * Part(2f * t) * round, most), sd = Mathf.Min(0.5f * Part(2f * (t - 1f / 3f)) * round, most), sf = Mathf.Min(0.5f * Part(2f * (t - 1f / 6f)) * round, most);
            float x = q.x, y = q.y, z = q.z;
            q.ax = x - vx * sa; q.ay = y - vy * sa; q.az = z - vz * sa;
            q.bx = x - vx * sb; q.by = y - vy * sb; q.bz = z - vz * sb;
            q.ex = x - vx * se; q.ey = y - vy * se; q.ez = z - vz * se;
            q.cx = x - vx * sc; q.cy = y - vy * sc; q.cz = z - vz * sc;
            q.dx = x - vx * sd; q.dy = y - vy * sd; q.dz = z - vz * sd;
            q.fx = x - vx * sf; q.fy = y - vy * sf; q.fz = z - vz * sf;
        }

        static float Part(float x) => x - Mathf.Floor(x);
        internal const float StreamsFar = 60f;
        /// <summary>(how much of that: 1 all of it; nought as until 2026-11-16, which TestMass 1 has too; TryP another)</summary>
        static float Streams => Settings.TestMass == 1f ? 0f : Settings.TryP >= 0f ? Settings.TryP : 1f;

        /// <summary>(The round new gas takes where nothing has carried it yet: as RestAt has it before it looks into the grid.)</summary>
        void Fresh(out float turn, out float pace, out int octave)
        {
            bool oneRound = Settings.TestTurns >= 1f;
            pace = time - lastBlast < 1.5f && !oneRound ? 1f / QuickestRound : 0.4f;
            octave = OctaveFor(pace);
            turn = time * (oneRound ? 1f / UsualRound : PerRound[octave]);
            turn -= Mathf.Floor(turn);
        }

        /// <summary>Give the particle its place in the list that is drawn. The tile it shows is picked through its "age".</summary>
        void Born(int i, bool streams = false)
        {
            p[i].born = p[i].r;
            // It shows the same billows as the smoke it is born into (see Afresh).
            float x = p[i].x, y = p[i].y, z = p[i].z;
            RestAt(x, y, z);
            if ((p[i].flags & Exhausted) != 0) { float most = EngineCap; if (restPace > most) { restPace = most; restOctave = OctaveFor(most); } }
            p[i].turn = restTurn; p[i].pace = restPace; p[i].octave = restOctave; p[i].rate = Settings.TestTurns >= 1f ? 1f / UsualRound : PerRound[restOctave];
            Vector3[] there = restThere;
            p[i].ax = x + there[0].x; p[i].ay = y + there[0].y; p[i].az = z + there[0].z;
            p[i].bx = x + there[1].x; p[i].by = y + there[1].y; p[i].bz = z + there[1].z;
            p[i].ex = x + there[2].x; p[i].ey = y + there[2].y; p[i].ez = z + there[2].z;
            p[i].cx = x + there[3].x; p[i].cy = y + there[3].y; p[i].cz = z + there[3].z;
            p[i].dx = x + there[4].x; p[i].dy = y + there[4].y; p[i].dz = z + there[4].z;
            p[i].fx = x + there[5].x; p[i].fy = y + there[5].y; p[i].fz = z + there[5].z;
            // (Smoke of a stream, see Streamed. An engine's: by its own speed, halved, for it slows as soon as it meets the air; by
            // the speed of the smoke it is born into, which is mostly smoke that has all but stopped, the pad's cloud was fibres
            // still (filmed both ways, look6 and look8). A fire's, which leaves at a walk and is carried up by the air: by the
            // speed of the smoke just above it.)
            if ((p[i].flags & Exhausted) != 0) Streamed(i, new Vector3(p[i].vx + p[i].kx, p[i].vy + p[i].ky, p[i].vz + p[i].kz) * 0.5f + airGoing * 0.5f);
            else if (streams && restGoing.sqrMagnitude > 0.25f) Streamed(i, restGoing);
            var d = new ParticleSystem.Particle
            {
                position = new Vector3(p[i].x, p[i].y, p[i].z),
                startLifetime = 1000f,
                remainingLifetime = 1000f * (1f - (p[i].tile + 0.5f) / (Assets.Tiles * Assets.Tiles)),
                randomSeed = p[i].seed,
                startSize = 0f,
                startColor = new Color32(0, 0, 0, 0),
            };
            draw[i] = d;
        }

        // With the volume drawing the smoke, the few particles left as sprites (strays outside its box) are plain soft dots.
        static byte Lumpy() => (byte)(Assets.Volume != null ? 15 : Random.Range(0, 8));
        static byte Wispy() => (byte)(Assets.Volume != null ? 15 : Random.Range(8, 12));
        static byte Specks() => (byte)(Assets.Volume != null ? 15 : Random.Range(12, 15));

        // ================================================================== an explosion

        /// <summary>
        /// An explosion for this patch of air. Called at the end of the frame it happened in, while the
        /// scene's coordinates are still the ones the blast was reported in: everything is restated in this
        /// Site's own frame here. The particles are set off at the start of the next frame, between two
        /// rounds of moving them.
        /// </summary>
        public void Explode(Plan pl)
        {
            frame.Refresh();
            pl.at = frame.ToLocal(pl.world);
            // What the wreck was doing: over the ground for a cloud in air, against this patch's own flight in space.
            Vector3d ours = space ? frame.velocity - body.getRFrmVel(pl.world) : Vector3d.zero;
            pl.going = frame.DirToLocal(pl.velocity - ours);
            if (pl.surfaceBelow && !space && !hasGround) Ground(pl.surfacePoint, pl.surfaceNormal);
            // (the ground is to be known as far as this throws things, before they get there: see Survey)
            expect = Mathf.Max(time - lastBlast < 1f ? expect : 0f, Mathf.Max(Mathf.Abs(pl.at.x), Mathf.Abs(pl.at.z)) + 2.2f * Mathf.Max(pl.radius, 0.8f * pl.reach) + 4f);
            if (pl.wreck != null)
                foreach (Death d in pl.wreck)
                {
                    d.at = frame.ToLocal(d.world);
                    d.going = frame.DirToLocal(d.velocity - ours);
                    if (d.shells != null) foreach (Shell shell in d.shells) shell.local = frame.ToLocal(shell.toWorld);      // (p115: a death with looks alone has none)
                }
            // (not a small shell's: a fight's dozens would take the place of the few marks there may be, see Air.Mark)
            if (pl.ground && hasGround && !pl.water && !pl.small && (pl.radius > 1f || pl.impact > 25f)) Air.Instance.Mark(pl, Mathf.Max(1.5f, pl.radius * 1.25f + pl.reach * 0.2f));
            waiting.Add(pl);
            if (time - lastBlast > openFor) openFor = 0.6f;
            lastBlast = time; blasted = true;
        }

        void Burst(Plan pl)
        {
            Vector3 c = pl.at, v0 = pl.going;
            float q = Settings.Quality * Air.Room();
            float R = pl.radius, own = R;
            lastBlast = time; blasted = true;
            // ---- one fire of many blasts (since 2026-11-16)
            // A rocket that falls on the ground does not go up in one blast: its tanks burst one after another as each is crushed, a
            // dozen blasts and more within a second, all within a few metres of each other. They are one fire: the fuel of all of them
            // in one fireball, as wide and burning as long as that much fuel does in one. Laid each as a fireball of its own (until this
            // date), the first few small tanks used up all the bits the patch has, the big tanks that followed laid next to none (a
            // Kerbal X let fall from 150 m: 67 tonnes in thirteen blasts, and the three largest, 46 tonnes of it, had 400 bits between
            // them of 29,000), and each blast shoved the fire of those before it outward as if it were old smoke: a second and a half
            // after the strike there was no fireball, only scraps of flame and smoke in a ring three hundred metres across, where
            // 67 tonnes of fuel make one ball of fire ninety metres across that burns for some twelve seconds and climbs.
            // So a fiery blast within a second and a half of the last, and near it, joins that fire: it is laid as a part of the
            // fireball of all the fuel so far (so wide, burning so long, climbing so fast), with as many bits as that fireball has
            // more than what is laid already (and never fewer than half its share by fuel); it makes room in what is there as
            // much as the fireball has grown, and no more; and there is one rising column and one light for the whole.
            bool massed = false;
            float grownFrom = 0f;
            int massBits = -1;
            bool fiery = own > 3f && !pl.small && pl.detonated < 0.3f && pl.fire > 50f && !vacuum;
            if (fiery)
            {
                float near = 1.5f * massR + own + 10f;
                if (Settings.TestMass != 1f && time - massAt < 1.5f && (c - massC).sqrMagnitude < near * near)
                {
                    massed = true;
                    grownFrom = massR;
                    massFire += pl.fire;
                    massC = Vector3.Lerp(massC, c, pl.fire / massFire);
                    massR = Mathf.Max(massR, Mathf.Max(own, Plan.FuelRadius(massFire)));
                    R = massR;
                    float all = Mathf.Min(95f * Mathf.Pow(R, 1.45f), 14000f) * q;
                    massBits = (int)Mathf.Max(all - massLaid, 0.5f * all * pl.fire / massFire);
                    massLaid += massBits;
                }
                else
                {
                    massFire = pl.fire; massR = own; massC = c; massLampSeed = -1f;
                    massLaid = q * Mathf.Clamp(95f * Mathf.Pow(own, 1.45f), 260f, 9000f);
                }
                massAt = time;
            }
            // (it burns as long as Fireball has it burn: its flames are drawn as a fireball's for most of that)
            if (time - fireballAt > 3f || R > fireballR) { fireballR = R; fireballAt = time; fireballC = massed ? massC : c; fireballFor = massed ? Mathf.Max(4f, 0.6f * (0.8f + 0.3f * R)) : 4f; }
            else if (massed) fireballAt = time;
            if (R > scale || count < 50)
            {
                scale = Mathf.Max(2f, Mathf.Max(R, pl.reach * 0.6f));
                // The size of the billows, and what counts as thick smoke, go with the size of the blast. They are set
                // when a cloud starts (or a much bigger blast takes it over) and then left alone.
                if (count < 50 || scale * 0.55f + 3.5f > detailRepeat * 1.5f)
                {
                    // (At most 16 m since 2026-11-16, 26 until then (TestMass 1, or TryE for another): the lumps go with the repeat, and a
                    // big fire's smallest were then twice a small blast's, its smoke that much softer from as near; its large shapes are
                    // the grid's own, which a big cloud has plenty of.)
                    detailRepeat = Mathf.Clamp(scale * 0.55f + 3.5f, 4f, Settings.TryE > 0f ? Settings.TryE : Settings.TestMass == 1f ? 26f : 16f);
                    fullLength = Mathf.Clamp(0.13f * scale, 0.8f, 4f);
                    seaBorn = pl.water && (pl.ground || pl.underwater);
                }
            }
            bool onGround = pl.ground && hasGround;
            if (onGround) c.y = Mathf.Max(c.y, GroundAt(c.x, c.z) + 0.3f);
            // On a slope, "up out of the ground" is not straight up: what a blast on the ground throws out goes out over
            // the ground as it lies there, up the slope and down it alike.
            blastUp = onGround ? GroundUp(c.x, c.z, Mathf.Max(2f, 0.5f * R)) : Vector3.up;
            Wreck(pl);
            float weight = pl.fire + 10f * pl.explosive;                                    // (an explosive's kilogram as much fire as ten of fuel: see SiteKnocks)
            if (R > 0.3f && weight >= flameWeight) { flameKind = (byte)pl.tint; flameWeight = weight; }      // a battery going off inside a fuel fire does not turn the fire blue
            float strongest = Mathf.Max(pl.dust.r, Mathf.Max(pl.dust.g, pl.dust.b));
            if (strongest > 0.01f) dustHue = new Vector3(pl.dust.r, pl.dust.g, pl.dust.b) / strongest;

#if DEV
            BurstLap(-1);
            if (BlastLog.Count < 400) BlastLog.Add(time.ToString("F2") + " s: R " + own.ToString("F1") + (massed ? " (joins a fire now " + R.ToString("F1") + " wide, " + massBits + " bits)" : "") + ", fire " + pl.fire.ToString("F0") + " kg, at " + c.x.ToString("F0") + " " + c.y.ToString("F0") + " " + c.z.ToString("F0") + ", " + count + " bits" + " [" + pl.label + "]");
#endif
            if (count > 0 && !vacuum && pl.cause != Cause.Collapse) { if (massed) MakeRoom(c, grownFrom, R); else Shove(c, Mathf.Max(R, pl.reach * 0.7f)); }
            StartKnock(pl, c, onGround);
            Raze(pl, c, onGround);
#if DEV
            BurstLap(0);
#endif
            // (a blast whose fire, smoke and dust the simulated air makes, since 2026-11-24: none of them laid here, nor its light,
            // its rising column, its burning pieces or the fire it leaves; its sparks, its wreck's pieces, its knock, its shock front
            // and what it does to the sea are this patch's still)
            bool ours = !pl.fluid;
            if (!ours) fluidAt = time;
            if (R > 0.3f && ours) Fireball(pl, c, v0, R, q, onGround, massBits, massed ? pl.fire / massFire : 1f);
#if DEV
            BurstLap(1);
#endif
            // (p169, Tune.BlastVapour: where the simulated air takes the blast, its vapour is the air's too where that could lay it
            // (pl.vapourAir), and these particles' where it could not; 0, none, as until 2026-12-06; 2, these particles' always)
            float vapourHow = SmokeLab.Tune.BlastVapour;
            if (pl.vapour > 0.5f && (ours || vapourHow > 1.5f || (vapourHow > 0.5f && !pl.vapourAir))) Vapour(pl, c, v0, q, onGround);
            if (pl.water && (pl.ground || pl.underwater)) { Splash(pl, c, v0, q); SeaBlow(pl, c); }
            else if (pl.cause == Cause.Collapse) { if (pl.dirt > 0f && ours) Rubble(pl, c, q); }
            else if (pl.dirt > 0f && ours) { Dust(pl, c, v0, q); if (pl.detonated > 0.2f) Thrown(pl, c, q); }
#if DEV
            BurstLap(2);
#endif
            Sparks(pl, c, v0, q, onGround);
#if DEV
            BurstLap(3);
#endif

            if (R > 0.3f && ours)
            {
                // (an explosive's gas is little and soon cool: it lifts its smoke far less than a fuel fire of its width, a shell's not at all)
                float lift = !vacuum && grip > 0.2f && R > 1.2f && !pl.small ? 0.78f * Mathf.Sqrt(gravity * R) * Mathf.Min(1f, grip) * (1f - 0.75f * pl.detonated) : 0f;
                float up = onGround ? R * 0.45f : 0f;
                // (and its flash is over in a moment: a shell's in a tenth of a second, a tonne's in a second)
                float lit = Mathf.Lerp(vacuum ? 0.3f + 0.05f * R : 0.9f + 0.32f * R, 0.1f + 0.045f * R, pl.detonated);
                // (a blast that joins a fire: that fire's lamp, as wide and lasting as long as the fire now is, and no second flash)
                int lamp = -1;
                if (massed)
                {
                    for (int n = 0; n < lampCount && lamp < 0; n++) if (lamps[n].seed == massLampSeed && !lamps[n].quiet && !lamps[n].steady) lamp = n;
                    if (lamp >= 0)
                    {
                        ref Lamp l = ref lamps[lamp];
                        float share = pl.fire / massFire;
                        l.x += (c.x - l.x) * share; l.z += (c.z - l.z) * share; l.y = Mathf.Max(l.y, c.y + up);
                        l.r = R; l.age = 0f; l.life = lit; l.flash = 0f; l.climb = Mathf.Max(l.climb, lift * 0.8f);
                    }
                }
                if (lamp < 0) lamp = AddLamp(c.x, c.y + up, c.z, R, vacuum ? 3.5f : Mathf.Lerp(5f, 6.5f, pl.detonated), lit, (byte)pl.tint, false, massed ? 0f : R * 6.5f, lift * 0.8f);
                if (fiery) massLampSeed = lamps[lamp].seed;
                // The fire of something that blew up at speed flies on (see Fireball), and its light goes with it: left
                // where the blast was, it was a glowing ball hanging in the air behind a fire already far away.
                Vector3 thrown = vacuum ? v0 : v0 * Mathf.Lerp(1f, 0.75f * (0.4f + 0.6f * Mathf.Clamp01(v0.magnitude / 120f)), Mathf.Clamp01(grip));
                lamps[lamp].vx = thrown.x; lamps[lamp].vy = thrown.y; lamps[lamp].vz = thrown.z;
                // (a blast that joins a fire: one rising column for the whole, the fire's own made as wide and as fast as the fire now is)
                int rising = -1;
                if (massed && lift > 0f)
                    for (int n = 0; n < thermalCount; n++)
                    {
                        if (thermals[n].led || thermals[n].stem || thermals[n].pad) continue;
                        float tx = thermals[n].x - massC.x, tz = thermals[n].z - massC.z;
                        if (tx * tx + tz * tz < R * R && (rising < 0 || thermals[n].w > thermals[rising].w)) rising = n;
                    }
                if (rising >= 0)
                {
                    ref Thermal h = ref thermals[rising];
                    h.a = Mathf.Max(h.a, R * 0.72f); h.w = Mathf.Max(h.w, lift); h.top = Mathf.Max(h.top, c.y + R * Luck(6f, 10f));
                }
                else if (lift > 0f) AddThermal(c.x + v0.x * 0.15f, c.y + up, c.z + v0.z * 0.15f, R * 0.72f, lift, c.y + R * Luck(6f, 10f));
#if DEV
                BurstLap(4);
#endif
                Chunks(pl, c, v0, q, onGround);
#if DEV
                BurstLap(5);
#endif
            }
            if (pl.burn > 0f && onGround && ours) AddFire(pl, c, own, q);
#if DEV
            BurstLap(6);
#endif
            // (an explosive's front, from some kilograms up: a shell's is too weak to be seen bending the light)
            bool shocks = pl.detonated > 0.5f ? pl.explosive >= 5f : R > 2f;
            if (Settings.Shockwave && air > 0.12f && shocks && time - lastRing > 0.5f) Shock(c, own, onGround, pl.fire + 10f * pl.explosive, ours && onGround && !pl.water && !pl.paved ? pl.dirt : 0f, pl.dust);     // (the dust its front raises: not where the simulated air makes the blast's dust)
#if DEV
            BurstLap(7);
            Bursts.Add("    burst R " + R.ToString("F1") + ", q " + q.ToString("F2") + ": shove " + BurstMs[0].ToString("F1") + ", fireball " + BurstMs[1].ToString("F1") + ", vapour/splash/dust " + BurstMs[2].ToString("F1")
                       + ", sparks " + BurstMs[3].ToString("F1") + ", lamp " + BurstMs[4].ToString("F1") + ", chunks " + BurstMs[5].ToString("F1") + ", fire " + BurstMs[6].ToString("F1") + ", shock " + BurstMs[7].ToString("F1") + " ms; " + count + " particles");
#endif
        }

#if DEV
        // (for the development build: where a burst's time goes, written beside the patch's step in Made)
        static readonly double[] BurstMs = new double[8];
        static long burstLap;
        /// <summary>(Development build, 2026-11-16: every blast laid since this was last asked for: when by its patch's clock, how wide, how much fuel, where in the patch.)</summary>
        internal static readonly List<string> BlastLog = new List<string>();
        internal static readonly List<string> Bursts = new List<string>();
        static void BurstLap(int k)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (k >= 0) BurstMs[k] = (now - burstLap) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            else for (int n = 0; n < BurstMs.Length; n++) BurstMs[n] = 0;
            burstLap = now;
        }
#endif

        /// <summary>
        /// A blast that joins a fire already burning (see Burst) makes room in it: what is there moves out by half of what the fireball
        /// has grown by, from the radius it had to the one it has now (half: the new fire fills the middle too, through what is there).
        /// </summary>
        void MakeRoom(Vector3 c, float from, float to)
        {
            float more = to * to * to - from * from * from, far2 = 9f * to * to;
            if (more <= 0f) return;
            // (And what of the fire is burning there burns on as long as the fire it is now a part of: a fireball burns for 0.8 s and
            // 0.3 s for each metre of its radius (see Fireball), and each bit cools at a pace set by that when it was laid. Left at
            // the pace of the small fireball it was laid for, the first tanks' fire, shoved to the outside of the ball by those
            // that followed, was smoke within two seconds: a grey ball with the fire of 67 tonnes hidden inside it.)
            float longer = (0.8f + 0.3f * to) / (0.8f + 0.3f * from), near2 = 2.25f * to * to;
            for (int i = 0; i < count; i++)
            {
                ref P o = ref p[i];
                if ((o.flags & Ballistic) != 0 || o.life < 0f) continue;
                float dx = o.x - c.x, dy = o.y - c.y, dz = o.z - c.z, r2 = dx * dx + dy * dy + dz * dz;
                if (r2 > far2) continue;
                if (r2 < near2 && o.age < 3f && o.heat > 0.3f && o.kind != Loose)
                {
                    o.cool /= longer;
                    if (o.mass <= 0f) o.life = o.age + (o.life - o.age) * longer;
                }
                float r = Mathf.Sqrt(r2) + 0.05f;
                float moves = 0.5f * (Mathf.Pow(r * r * r + more, 1f / 3f) - r) * Mathf.Max(1f, o.kloss) / r;
                o.kx += dx * moves; o.ky += dy * moves * 0.6f; o.kz += dz * moves;
            }
        }

        /// <summary>A blast shoves aside the smoke that was already hanging there.</summary>
        void Shove(Vector3 c, float R)
        {
            float far2 = 49f * R * R, R2 = R * R;
            for (int i = 0; i < count; i++)
            {
                ref P o = ref p[i];
                if ((o.flags & Ballistic) != 0) continue;
                float dx = o.x - c.x, dy = o.y - c.y, dz = o.z - c.z, r2 = dx * dx + dy * dy + dz * dz;
                if (r2 > far2) continue;
                float r = Mathf.Sqrt(r2) + 0.05f;
                // Moved about as far as the blast is wide when right beside it, hardly at all a few widths away.
                float speed = 1.3f * R * R2 / (r2 + R2) * Mathf.Max(1f, o.kloss) / r;
                o.kx += dx * speed; o.ky += dy * speed * 0.6f; o.kz += dz * speed;
                o.turb = Mathf.Max(o.turb, Mathf.Min(8f, speed * r * 0.25f));
            }
        }

        void Fireball(Plan pl, Vector3 c, Vector3 v0, float R, float q, bool onGround, int bits = -1, float share = 1f)
        {
            // (a small shell's puff of a few dozen bits: a fight sets off dozens a second, see Warheads)
            // (bits: so many, for a blast that joins a fire already burning: see Burst)
            int n = bits >= 0 ? bits : (int)(q * Mathf.Clamp(95f * Mathf.Pow(R, 1.45f), pl.small ? 16f : 260f, 9000f));
            // (its rind and its dust come to at most about half as many again: see Room)
            Room(n + n / 2);
            // Fewer particles are made bigger, so that the fireball stays filled in.
            float rp = Mathf.Clamp(0.105f * Mathf.Pow(R, 0.75f) + 0.1f, 0.18f, 1.6f) / Mathf.Pow(Mathf.Clamp(q, 0.08f, 3f), 0.33f);
            // (Its smoke as thick whatever its size, since 2026-11-16. The bits are at most 9,000 and at most 1.6 m, which a fireball
            // 23 m in radius has and one of 37 m: a wider one had no more bits and no bigger, the same soot in up to eight times
            // the room, and its smoke was a brown fog the ground showed through, with no billows on it (they are cut where smoke is
            // thick), where a small blast's is a black body with a surface like a cauliflower's. Each bit now carries the soot of as
            // many bits as it stands for, and of as wide ones. share: of a blast that joins a fire, its part of that fire's fuel.)
            float wide = (0.105f * Mathf.Pow(R, 0.75f) + 0.1f) / 1.6f;
            float thick = pl.small || Settings.TestMass == 1f ? 1f : Mathf.Clamp(q * 95f * Mathf.Pow(R, 1.45f) * share / Mathf.Max(n, 1), 1f, 8f) * Mathf.Max(1f, wide * wide);
            float burns = vacuum ? 0.25f + 0.045f * R : (0.8f + 0.30f * R) * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(grip));      // seconds; shorter where the air is thin
            float spreads = 0.16f + 0.02f * R;                                               // seconds for the blast to spend itself in air
            // (An explosive's gas comes out faster and is cool before it has spread: the flash is half the width of the smoke it
            // leaves, and gone within a few frames for a shell. See Plan.)
            burns = Mathf.Lerp(burns, vacuum ? 0.06f + 0.02f * R : 0.05f + 0.03f * R, pl.detonated);
            spreads = Mathf.Lerp(spreads, 0.1f + 0.016f * R, pl.detonated);
            // (a small shell's puff thins away in half the time: there are so many of them)
            float smokeLasts = (14f + 15f * Mathf.Sqrt(R)) * Settings.Smoke * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(air)) * (pl.small ? 0.5f : 1f);
            float mixes = 0.08f + 0.012f * R;                                                // how fast a puff spreads into the air round it
            float smoky = vacuum || Settings.Smoke <= 0.01f ? 0f : Mathf.Lerp(0.25f, 0.8f, pl.soot);
            float shade = pl.smokeShade;

            // No explosion is a perfect ball: a few directions get more of it.
            var lobes = new Vector3[9];
            var more = new float[9];
            for (int m = 0; m < lobes.Length; m++)
            {
                Vector3 way = LuckSphere();
                if (onGround) way = OffGround(way, blastUp, 1f);
                lobes[m] = way;
                more[m] = Luck(0.1f, 1.0f) * Luck(0.4f, 1f);
            }
            // Something that hit at speed throws its fire on ahead of it.
            float carried = Mathf.Clamp01(v0.magnitude / 120f);
            // Where the soot shows first. A fuel fireball is luminous through and through to begin with: its soot glows (that is what
            // makes the flame yellow). The soot goes dark where the burning stops, which is where cold air gets in: all round the
            // outside, and soonest on the rising cap and in the rolls of its surface, so that a black skin closes round the fire
            // with the flame bursting through it, and the luminous core shrinks until the whole is a black cloud. So the dark comes
            // in sheets and patches, never dot by dot: how fast each bit cools follows a smooth pattern over the ball (a few broad
            // patches, fixed for the blast), not a throw of the dice for each bit. (Until 2026-10-09 it was the dice, and a tenth of
            // the smoky bits were dark from the first moment: the fireball came up speckled with black balls.)
            var patchWay = new Vector3[6];
            var patchOf = new float[6];
            for (int m = 0; m < patchWay.Length; m++) { patchWay[m] = LuckSphere(); patchOf[m] = Luck(-1f, 1f); }
            bool speckled = Settings.TestSoot >= 1f;                                   // (for testing: as it was)

            // (from 2026-10-24 a big one is laid over two of the patch's steps: see HalfLaid)
            var f = new HalfLaid { pl = pl, c = c, v0 = v0, up = blastUp, R = R, rp = rp, burns = burns, spreads = spreads, smokeLasts = smokeLasts, mixes = mixes,
                               smoky = smoky, shade = shade, carried = carried, thick = thick, onGround = onGround, speckled = speckled, lobes = lobes, more = more,
                               patchWay = patchWay, patchOf = patchOf, n = n, at = time };
            f.rind = smoky > 0f ? (int)(n * (speckled ? 0.3f : 0.42f) * pl.soot) : 0;
            bool split = n >= SplitFrom;
#if DEV
            if (TestWhole) split = false;
#endif
            f.next = split ? n / 2 : n;
            f.rindNext = split ? f.rind / 2 : f.rind;
            Lay(f, 0, f.next, 0, f.rindNext, 0f);
            if (split) firesLeft.Add(f);
        }

        // ---- a big fireball laid over two of the patch's steps
        // (On the PC, 2026-10-24: a fuel fireball of some 9,000 bits took 8 to 10 ms of one step to lay, nearly all of a crash's blast in
        // its frame (Made's "burst ... fireball"). Now one of SplitFrom bits or more is laid half at its blast and half at the patch's
        // next step, the frame after, each bit of that half moved on, cooled and aged by the time between (Aged), as if it had been laid
        // with the rest: what the eye gets is the same fireball a frame on, the frame's work split in two.)
        const int SplitFrom = 2400;
#if DEV
        /// <summary>(Development build: every fireball laid whole at its blast, as until 2026-10-24, to film the two ways against each other.)</summary>
        public static bool TestWhole;
        public static string Whole(string v) { TestWhole = v != "off"; return TestWhole ? "fireballs laid whole" : "big fireballs laid over two steps"; }
#endif

        sealed class HalfLaid
        {
            public Plan pl;
            public Vector3 c, v0, up;
            public float R, rp, burns, spreads, smokeLasts, mixes, smoky, shade, carried, at, thick = 1f;
            public bool onGround, speckled;
            public Vector3[] lobes, patchWay;
            public float[] more, patchOf;
            public int n, next, rind, rindNext;
        }

        readonly List<HalfLaid> firesLeft = new List<HalfLaid>();

        /// <summary>The rest of the fireballs begun at the patch's last step, laid as if with the rest (at the start of this one, before its own blasts).</summary>
        void FiresLeft()
        {
            foreach (HalfLaid f in firesLeft)
            {
                Room((f.n - f.next) + (f.rind - f.rindNext));
                Lay(f, f.next, f.n, f.rindNext, f.rind, time - f.at);
            }
            firesLeft.Clear();
        }

        /// <summary>A bit laid so long after its blast: where it would have got to, as hot as it would still be, as old.</summary>
        void Aged(int i, float late)
        {
            ref P o = ref p[i];
            o.x += (o.vx + o.kx) * late; o.y += (o.vy + o.ky) * late; o.z += (o.vz + o.kz) * late;
            o.heat *= Mathf.Exp(-o.cool * late);
            o.age += late;
            o.life -= late;
        }

        /// <summary>Some of a fireball's bits (from, to) and of its rind's (rindFrom, rindTo), laid so long after its blast (late).</summary>
        void Lay(HalfLaid f, int from, int to, int rindFrom, int rindTo, float late)
        {
            Plan pl = f.pl;
            Vector3 c = f.c, v0 = f.v0, up = f.up;
            float R = f.R, rp = f.rp, burns = f.burns, spreads = f.spreads, smokeLasts = f.smokeLasts, mixes = f.mixes, smoky = f.smoky, shade = f.shade, carried = f.carried;
            bool onGround = f.onGround, speckled = f.speckled;
            Vector3[] lobes = f.lobes, patchWay = f.patchWay;
            float[] more = f.more, patchOf = f.patchOf;
            for (int k = from; k < to; k++)
            {
                int i = Add();
                if (i < 0) break;
                ref P o = ref p[i];
                Vector3 way = LuckSphere();
                if (onGround) way = OffGround(way, up, 0.5f).normalized;
                float gain = 1f;
                for (int m = 0; m < lobes.Length; m++)
                {
                    float along = Vector3.Dot(way, lobes[m]);
                    if (along > 0f) { float a2 = along * along; gain += more[m] * a2 * a2; }
                }
                float rho = Mathf.Pow(Luck(0f, 1f), 0.4f);                                  // most of it is toward the outside
                float reach = R * (0.2f + 0.8f * rho) * gain, start = R * 0.2f * Luck(0f, 1f);
                o.x = c.x + way.x * start; o.y = c.y + way.y * start; o.z = c.z + way.z * start;
                o.r = rp * Luck(0.7f, 1.35f);
                if (vacuum)
                {
                    // Nothing stops it: it flies out, thins and is gone.
                    float speed = reach / (burns * 0.55f);
                    o.vx = v0.x + way.x * speed; o.vy = v0.y + way.y * speed; o.vz = v0.z + way.z * speed;
                    o.flags = Ballistic;
                    o.grow = speed * 0.3f;
                }
                else
                {
                    // The air stops the blast within a fraction of a second, 'reach' from where it began.
                    float speed = reach / spreads;
                    o.kx = way.x * speed; o.ky = way.y * speed; o.kz = way.z * speed;
                    // (thick air takes much of the wreck's speed out of it at once; thin air only as it goes, in the mover)
                    float keeps = Mathf.Lerp(1f, Luck(0.5f, 1f) * (0.4f + 0.6f * carried), Mathf.Clamp01(grip));
                    o.vx = v0.x * keeps; o.vy = v0.y * keeps; o.vz = v0.z * keeps;
                    o.kloss = 1f / spreads;
                    o.swell = Swell(way, speed, o.kloss, o.r);
                    o.drag = 3.5f;
                    o.grow = mixes;
                    o.turb = 0.5f + 0.1f * speed;
                    // (Lifted by its own heat as a fuel fireball is: gas at some 1500 K is a fifth as dense as the air round it, and a body of
                    // it rises at about the root of g times its radius times that, 14 m/s for one 50 m across (the mover takes this times
                    // its heat, and it eases as it cools): within a second a fireball stands up off the ground and climbs into a rolling
                    // cap, its stem of cooler smoke under it. At 0.5 of the root of R, as until 2026-10-18 (TestFire 2 or TestRise 1), it rose at a
                    // third of that and lay on the ground as a dome for its first seconds. An explosive's ball is little gas, mixed
                    // with the cold air it pulls in and near the air's own warmth within a fraction of a second: a shell's puff hangs
                    // where it burst and drifts, as flak's did; a bomb's climbs a little. So a fifth of that, all explosive.)
                    o.rise = (Settings.TestFire == 2f || Settings.TestRise == 1f ? 0.5f : 1.4f) * Mathf.Sqrt(R) * (1f - 0.8f * pl.detonated);
                }
                // The middle is hottest and stays hot longest; the outside cools first into smoke, the top and the patches of the
                // pattern above soonest (see patchWay).
                float patch = speckled ? 0f : Patch(way, patchWay, patchOf);
                float cap = speckled ? 0f : Mathf.Max(0f, Vector3.Dot(way, up));
                // (The outside not at once: filmed frame by frame, a large fuel fireball is luminous all through for its first second, a
                // bright yellow-white edge, and only in its second does soot build up, a tenth of its surface dark by the end of it, as
                // its colour goes over to red (Crawley 1982, an 80-tonne fireball). So here the outside goes dark from about 0.8 s on
                // where the pattern has it cool first, 1.2 s on the whole, and later where it stays hot. Until 2026-10-09 the outermost
                // bits were dark within a quarter of a second.)
                o.heat = speckled ? 1.12f - 0.42f * rho + 0.12f * (gain - 1f) + Luck(-0.08f, 0.08f)
                                  : 1.12f - 0.26f * rho + 0.12f * (gain - 1f) + 0.05f * patch + Luck(-0.02f, 0.02f);
                // In air the fire cools into smoke. With no air it stays bright and simply thins away as it flies apart.
                o.cool = vacuum ? 0.7f / burns : speckled ? (1.3f + 2.2f * rho * rho) / burns * Luck(0.8f, 1.25f)
                                                          : (1.3f + 1.6f * rho * rho) / burns * (1f - 0.2f * patch + 0.2f * cap * rho) * Luck(0.95f, 1.05f);
                o.flame = Luck(0.75f, 1.15f);
                o.tint = (byte)pl.tint;
                o.tile = Lumpy();
                if (Luck(0f, 1f) < smoky)
                {
                    float later = o.r * 2.2f;                                               // about the size it has grown to when the smoke shows
                    o.mass = Luck(0.6f, 2.2f) * Mathf.Pow(Mathf.Max(0.05f, pl.soot), 0.7f) * later * later * f.thick;
                    o.life = smokeLasts * Luck(0.45f, 1.15f);
                    if (!speckled)
                    {
                        // (The same soot spread wider: half as wide again, so a third as thick, and each bit's smoke runs into its
                        // neighbours'. As wide as it was, each bit that went dark was a dense ball with clear air or flame between it
                        // and the next: a fireball spotted with dark balls, where real soot comes as a sheet. Its flame no brighter
                        // for being wider.)
                        o.r *= 1.5f;
                        o.flame *= 0.67f;
                    }
                    // (Until 2026-10-09 some of it was soot from the first moment, meant for the dark blotches that roll about in a
                    // fuel fire: each was a black ball on the fireball from its first frame. The blotches come from the pattern now.)
                    if (speckled && Luck(0f, 1f) < 0.08f * pl.soot) { o.heat *= 0.42f; o.cool *= 0.6f; }
                    float tone = shade * Luck(0.7f, 1.5f);
                    o.ar = tone; o.ag = tone * 0.97f; o.ab = tone * 0.93f;
                }
                else o.life = vacuum ? burns * Luck(1.6f, 3f) : 4.2f / o.cool;     // flame only: gone when it is out (or, with no air, when it has thinned to nothing)
                if (late > 0f) Aged(i, late);
                Born(i);
            }

            // The dark rind a fuel fire has: smoke round the outside. (It used to be there from the first moment, cool, coming into
            // view at once: a shell of separate dark balls, a tenth seen a quarter of a second in, all over the fire. Now it is hot gas
            // at first, its soot glowing unseen, which turns to smoke as it cools (see Deposit): from about a third of the way through
            // the burning, soonest on top and where the pattern has the fire cool first, and over as long again; so it closes round
            // the fire as a skin. More of it, and smaller, for that.)
            for (int k = rindFrom; k < rindTo; k++)
            {
                int i = Add();
                if (i < 0) break;
                ref P o = ref p[i];
                Vector3 way = LuckSphere();
                if (onGround) way = OffGround(way, up, 0.5f).normalized;
                float reach = R * Luck(0.8f, 1.25f), speed = reach / spreads;
                o.x = c.x; o.y = c.y; o.z = c.z;
                o.kx = way.x * speed; o.ky = way.y * speed; o.kz = way.z * speed;
                float kept = Mathf.Lerp(1f, 0.4f, Mathf.Clamp01(grip));
                o.vx = v0.x * kept; o.vy = v0.y * kept; o.vz = v0.z * kept;
                o.kloss = 1f / spreads;
                o.drag = 3.5f;
                o.r = rp * (speckled ? Luck(1.2f, 2.2f) : Luck(0.9f, 1.5f));
                o.swell = Swell(way, speed, o.kloss, o.r);
                o.grow = mixes;
                o.turb = 0.5f + 0.1f * speed;
                o.rise = (Settings.TestFire == 2f || Settings.TestRise == 1f ? 0.3f : 0.8f) * Mathf.Sqrt(R) * (1f - 0.8f * pl.detonated);      // (the rind rises with the fireball it wraps: see above)
                o.mass = Luck(0.8f, 2.2f) * pl.soot * o.r * o.r * 2.5f * f.thick;
                o.life = smokeLasts * Luck(0.4f, 1.1f);
                if (speckled) o.fadeIn = burns * Luck(0.45f, 0.9f);
                else
                {
                    // (from hot to the start of smoke, a third of the burning or so, and as long again to full smoke: cooling as it does,
                    // by a share of its heat a second, that is heat 1.46 and 3.6 / burns a second, whatever the moment)
                    float shows = burns * Mathf.Clamp(0.32f + 0.12f * Patch(way, patchWay, patchOf) - 0.1f * Mathf.Max(0f, Vector3.Dot(way, up)) + Luck(-0.03f, 0.03f), 0.12f, 0.55f);
                    o.cool = 3.6f / burns;
                    o.heat = 0.5f * Mathf.Exp(o.cool * shows);
                    o.fadeIn = 0.1f;
                }
                float tone = shade * Luck(0.8f, 1.5f);
                o.ar = tone; o.ag = tone * 0.97f; o.ab = tone * 0.93f;
                o.tile = Lumpy();
                if (late > 0f) Aged(i, late);
                Born(i);
            }
        }

        /// <summary>
        /// A smooth pattern over the fireball, -1 to 1 (about), by direction from its middle: a few broad patches, each a third of
        /// the way round or so. Neighbouring bits of the fire get much the same, so what follows from it (when the soot shows)
        /// comes in patches.
        /// </summary>
        static float Patch(Vector3 way, Vector3[] at, float[] of)
        {
            float sum = 0f, weight = 0f;
            for (int m = 0; m < at.Length; m++)
            {
                float near = Mathf.Exp(3.2f * (Vector3.Dot(way, at[m]) - 1f));
                sum += of[m] * near; weight += near;
            }
            return weight > 1e-4f ? Mathf.Clamp(1.6f * sum / weight, -1f, 1f) : 0f;
        }

        /// <summary>Something that does not burn here: fuel with no oxygen to burn in, spilled oxidiser, a burst gas tank (a cold white cloud).</summary>
        void Vapour(Plan pl, Vector3 c, Vector3 v0, float q, bool onGround)
        {
            float reach = Mathf.Min(30f, Settings.Size * 1.3f * Mathf.Pow(pl.vapour, 0.3f));
            int n = (int)(q * Mathf.Clamp(22f * Mathf.Sqrt(pl.vapour), 30f, 1500f));
            for (int k = 0; k < n; k++)
            {
                int i = Add();
                if (i < 0) break;
                ref P o = ref p[i];
                Vector3 way = LuckSphere();
                if (onGround) way = OffGround(way, blastUp, 0.4f);
                float far = reach * Luck(0.2f, 1.1f);
                o.x = c.x; o.y = c.y; o.z = c.z;
                o.r = (0.25f + 0.05f * reach) * Luck(0.7f, 1.4f);
                if (vacuum)
                {
                    // (In a vacuum what is let out boils at once where it is liquid, and the boiling freezes the rest: a cloud of fine
                    // drops and crystals flies out from the burst in straight lines, never billowing, thinning as it spreads, bright
                    // where the sun is on it. Vented propellant in orbit stays in sight for many seconds (a Shuttle's water dump was
                    // seen 2.5 km long, Pike 1990); until 0.8.0 this cloud was gone in a second or two.)
                    float speed = far / 0.35f;
                    o.vx = v0.x + way.x * speed; o.vy = v0.y + way.y * speed; o.vz = v0.z + way.z * speed;
                    o.flags = Ballistic;
                    o.grow = speed * 0.45f;
                }
                else
                {
                    float speed = far / 0.3f;
                    o.kx = way.x * speed; o.ky = way.y * speed; o.kz = way.z * speed;
                    float kept = Mathf.Lerp(1f, 0.6f, Mathf.Clamp01(grip));
                    o.vx = v0.x * kept; o.vy = v0.y * kept; o.vz = v0.z * kept;
                    o.kloss = 3.3f; o.drag = 3f;
                    o.swell = Swell(way, speed, o.kloss, o.r);
                    o.grow = 0.5f;
                    o.turb = 0.6f + 0.08f * speed;
                    o.rise = -0.3f;                                                        // cold and heavy: it sinks and spreads
                    o.life = Luck(2.5f, 7f) * Mathf.Max(0.3f, Settings.Smoke);
                }
                o.mass = Luck(0.4f, 1.0f) * o.r * o.r * 4f;
                if (vacuum)
                {
                    // (How thick the cloud is, and so how long it is seen: what flashes off a liquid in a vacuum freezes, some two
                    // thirds of it, into grains of the order of fifty micrometres, each hiding as much as its own cross-section:
                    // 3 / (4 x 800 kg/m3 x 25 um), 37.5 m2 for each kilogram, and through the middle of a cloud R across a column of
                    // 3A / (2 pi R2). The shading takes each puff as hiding its mass over its radius squared, and the puffs a line
                    // crosses add up to all of them over the cloud's radius squared: 18 for each kilogram, all told, shared out among
                    // the puffs. So a tonne let go is a white ball, solid for its first seconds, thinning as it spreads with the
                    // square of its size, and gone when its column is a fiftieth: some twenty seconds for a tonne, forty for ten.
                    // Until 2026-10-19 it was a sixth as thick and lived three to eight seconds: a haze gone almost at once.)
                    float all = 18f * 0.66f * pl.vapour;
                    o.mass = all / Mathf.Max(1, n) * Luck(0.6f, 1.4f);
                    float fastest = reach * 1.1f / 0.35f;
                    o.life = Mathf.Clamp(Mathf.Sqrt(all / 0.02f) / Mathf.Max(fastest, 1f) * Luck(0.8f, 1.2f), 3f, 90f);
                }
                // (ice crystals in sunlight are near white; a cold cloud in air a little greyer)
                float tone = vacuum ? Luck(0.88f, 1f) : Luck(0.7f, 0.9f);
                o.ar = tone; o.ag = tone; o.ab = tone * 1.04f;
                o.tile = Luck(0f, 1f) < 0.5f ? Wispy() : Lumpy();
                Born(i);
            }
        }

        /// <summary>
        /// (Since 2026-11-19.) The dust of a building of the space centre coming down (Plan's Cause.Collapse, laid by Razing.Dust):
        /// it comes up out of what falls over the few seconds of the fall, most of it low and none higher than the building stood;
        /// the air the fall drives out pushes it out along the ground at up to half the speed at which what falls from that height
        /// strikes; and it hangs for half a minute and drifts. Grey concrete dust round the foot of what falls, no fire and no
        /// white cloud, as in NASA's photographs of the Cape's towers brought down (KSC-99pp1239 and 1240, KSC-08pd1056). Laid by
        /// a blast's dust (Dust), it was a white cloud that rushed out over a hundred metres in a second and swallowed the camera
        /// (the film raze_quiet3 of that day). pl.reach: how far round its foot this cloud's share of the building lies; pl.tall:
        /// how high the building stood. Its bits are larger in a larger cloud (up to 8 m), as many as fill it twice over.
        /// </summary>
        void Rubble(Plan pl, Vector3 c, float q)
        {
            float reach = Mathf.Max(3f, pl.reach), tall = Mathf.Clamp(pl.tall, 1f, 150f);
            float layer = Mathf.Clamp(0.8f * tall, 3f, 90f);                                 // (how high its dust comes up)
            float g = Mathf.Max(1f, gravity);
            float fall = Mathf.Sqrt(2f * tall / g);                                           // (seconds for its top to come down)
            float strike = Mathf.Sqrt(2f * g * tall);                                         // (how fast it comes down at the last, m/s)
            float size = Mathf.Clamp(0.1f * layer + 0.04f * reach, 1.5f, 8f);
            float room = Mathf.PI * reach * reach * layer, each = 4.19f * size * size * size;
            int n = (int)(q * Mathf.Clamp(2f * room / each, 80f, 2500f));
            Quaternion lay = Quaternion.FromToRotation(Vector3.up, blastUp);
            for (int k = 0; k < n; k++)
            {
                int i = Add();
                if (i < 0) break;
                ref P o = ref p[i];
                float turn = Luck(0f, Mathf.PI * 2f);
                Vector3 way = lay * new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                float from = reach * Mathf.Sqrt(Luck(0f, 1f));
                o.x = c.x + way.x * from; o.z = c.z + way.z * from;
                float high = Luck(0f, 1f);
                high = high * high * layer;                                                   // (most of it low)
                o.y = GroundAt(o.x, o.z) + 0.5f + high;
                float tone = Luck(0.7f, 1.05f);
                o.ar = pl.dust.r * tone; o.ag = pl.dust.g * tone; o.ab = pl.dust.b * tone;
                float speed = strike * Luck(0.1f, 0.5f) * (1f - 0.7f * high / layer);
                o.kx = way.x * speed; o.ky = speed * Luck(0f, 0.25f); o.kz = way.z * speed;
                o.kloss = Luck(0.5f, 1.1f); o.drag = 3f;
                o.r = size * Luck(0.7f, 1.4f);
                o.grow = Luck(0.1f, 0.3f);
                o.turb = 0.5f + 0.1f * speed;
                o.rise = Luck(-0.25f, 0.35f);                                                 // (fine dust: it hangs, stirred up a little)
                o.mass = Luck(0.5f, 1.5f) * o.r * o.r * 3f * (1f - 0.5f * high / layer);
                // (it comes as the building comes down: first at its foot, and higher as it falls into its dust. All at once, it stood
                // over the hangar's roof before the hangar had begun to fall.)
                o.fadeIn = Luck(0.3f, 0.8f) * (0.4f + 0.5f * fall) + high / layer * (1f + fall) * Luck(0.8f, 1.25f);
                o.swell = Swell(way, speed, o.kloss, o.r);
                o.life = Luck(18f, 40f) * Mathf.Max(0.3f, Settings.Smoke) * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(air));
                o.tile = Luck(0f, 1f) < 0.35f ? Wispy() : Lumpy();
                Born(i);
            }
        }

        /// <summary>Dirt thrown out along the ground and up. In air it billows and hangs; with no air it flies in clean arcs and drops.</summary>
        void Dust(Plan pl, Vector3 c, Vector3 v0, float q)
        {
            float reach = pl.reach;
            // (A fuel blast is a burning, not a detonation: it throws up less of the ground than the size of its fireball would say,
            // and what it does throw up is darkened by its soot. With all of it the ground's dust, as until 2026-10-18, a fuel crash
            // on sand was a dome of tan dust lit orange by the fire inside it, and hid the fire.)
            // (An explosive's throws all of it, darkened a little by its soot: a shell or a bomb digs, see Thrown.)
            float fiery = Settings.TestFire == 2f ? 0f : Mathf.Clamp01(pl.radius / Mathf.Max(pl.reach, 0.1f)) * (1f - pl.detonated);
            // (Since 2026-11-16 a fuel blast's is darker still, 0.9 for 0.7 of the way to its soot, and thrown six tenths as far: grey, and
            // flung twice the fireball's reach, it stood round the fire's foot as two dozen separate grey balls.)
            float sooted = (Settings.TestTrail == 1f ? 0.7f : 0.9f) * fiery * pl.soot + 0.3f * pl.detonated * pl.soot;
            int n = (int)(q * pl.dirt * Mathf.Lerp(1f, 0.4f, fiery) * Mathf.Clamp(35f * Mathf.Pow(reach, 1.5f), pl.small ? 8f : 40f, 2500f));
            // "Along the ground" and "up" are as the ground lies under the blast: on a slope the low skirt of dust goes out up the slope and down it.
            Quaternion lay = Quaternion.FromToRotation(Vector3.up, blastUp);
            Vector3 ahead = new Vector3(v0.x, 0f, v0.z);
            float thrown = Mathf.Clamp01(ahead.magnitude / 60f);
            ahead = ahead.sqrMagnitude > 1f ? lay * ahead.normalized : Vector3.zero;
            for (int k = 0; k < n; k++)
            {
                int i = Add();
                if (i < 0) break;
                ref P o = ref p[i];
                float turn = Luck(0f, Mathf.PI * 2f), tilt = Luck(0f, 1f);
                // (most of it low, a little straight up; an explosive's all low, the skirt of dust it drives out along the ground: what
                // it throws up goes up in its jets, see Thrown. As a fuel blast's, a bomb's was a brown dome thirty metres high.)
                tilt = tilt * tilt * Mathf.Lerp(1.2f, 0.45f, pl.detonated);
                Vector3 way = lay * new Vector3(Mathf.Cos(turn) * Mathf.Cos(tilt), Mathf.Sin(tilt), Mathf.Sin(turn) * Mathf.Cos(tilt));
                way = (way + ahead * (0.7f * thrown)).normalized;                           // an object that came in at a slant throws it on ahead
                float far = reach * Luck(0.5f, 2.3f) * (Settings.TestTrail == 1f ? 1f : Mathf.Lerp(1f, 0.6f, fiery));
                o.x = c.x + way.x * 0.3f * reach * Luck(0f, 1f); o.z = c.z + way.z * 0.3f * reach * Luck(0f, 1f);
                o.y = GroundAt(o.x, o.z) + 0.2f;
                float tone = Luck(0.75f, 1.15f);
                o.ar = Mathf.Lerp(pl.dust.r, pl.smokeShade, sooted) * tone; o.ag = Mathf.Lerp(pl.dust.g, pl.smokeShade, sooted) * tone; o.ab = Mathf.Lerp(pl.dust.b, pl.smokeShade, sooted) * tone;
                if (vacuum)
                {
                    // Speed for a throw of that length at that angle.
                    float angle = Mathf.Clamp(tilt, 0.26f, 1.3f);
                    float speed = Mathf.Sqrt(Mathf.Max(0.5f, gravity) * far / Mathf.Sin(2f * angle));
                    way = lay * new Vector3(Mathf.Cos(turn) * Mathf.Cos(angle), Mathf.Sin(angle), Mathf.Sin(turn) * Mathf.Cos(angle));
                    o.vx = way.x * speed; o.vy = way.y * speed; o.vz = way.z * speed;
                    o.flags = Ballistic | DiesOnGround;
                    o.r = (0.2f + 0.04f * reach) * Luck(0.6f, 1.3f);
                    o.grow = 0.08f * speed;
                    o.mass = Luck(0.15f, 0.45f) * o.r * o.r * 6f;
                    o.life = 60f;
                    o.tile = Luck(0f, 1f) < 0.4f ? Specks() : Lumpy();
                }
                else
                {
                    float speed = far / 0.3f;
                    o.kx = way.x * speed; o.ky = way.y * speed; o.kz = way.z * speed;
                    o.kloss = 3.3f; o.drag = 3f;
                    o.r = (0.3f + 0.06f * reach) * Luck(0.6f, 1.4f);
                    o.grow = 0.15f;
                    o.turb = 0.5f + 0.08f * speed;
                    o.rise = -Luck(0.1f, 0.7f);                                     // it settles
                    o.mass = Luck(0.5f, 1.5f) * o.r * o.r * 4f;
                    if (Settings.TestSoot < 1f)
                    {
                        // (The same dust spread half as wide again, so a third as thick, and raised over a moment rather than there at
                        // once: each bit of it was a dense dark ball two metres across, and those thrown up flew out in front of the fire,
                        // with clear air between them: the rest of the "blobs" on a fireball in its first second. It runs together into
                        // a skirt of dust now.)
                        o.r *= 1.5f;
                        o.fadeIn = Luck(0.12f, 0.3f);
                    }
                    o.swell = Swell(way, speed, o.kloss, o.r);
                    o.life = Luck(6f, 18f) * Mathf.Max(0.3f, Settings.Smoke) * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(air)) * (pl.small ? 0.5f : 1f);
                    o.tile = Luck(0f, 1f) < 0.25f ? Wispy() : Lumpy();
                }
                Born(i);
            }
        }

        /// <summary>
        /// (Since 0.10.0.) The ground an explosive throws up where it goes off on it: earth shot out of the crater as a few dark jets in
        /// a steep cone, the fine of it stopped by the air within half a second and left standing as streaks from the crater to each
        /// jet's tip, the heavier falling back in arcs along them; and a column of dust over the crater that drifts. A fuel blast burns
        /// over the ground and throws little of it (see Dust); a shell or a bomb digs. Its jets as long as three to eight times the cube
        /// root of the kilograms of TNT, in metres: a 40 mm shell's 2 to 5 m, a 155 mm shell's 6 to 15, a 500 lb bomb's 13 to 36.
        /// </summary>
        void Thrown(Plan pl, Vector3 c, float q)
        {
            float size = Settings.Size * Mathf.Pow(Mathf.Max(pl.explosive, 0.001f), 1f / 3f);
            int n = (int)(q * pl.dirt * pl.detonated * Mathf.Clamp(60f * size * size, pl.small ? 6f : 30f, 1400f));
            float g = Mathf.Max(0.5f, gravity);
            Quaternion lay = Quaternion.FromToRotation(Vector3.up, blastUp);
            // (Filmed, a bomb's earth goes up not as a cone filled evenly but as a dozen or so dark jets, each a streak from the crater
            // to its tip within half a second; a shell's as a few. Until 2026-11-03 each bit went its own way at the speed a stone needs
            // to reach its height, 20 m/s for a bomb's, and the whole swelled over a second into a brown dome.)
            // (They fan out, a cone of fingers round the crater some 15 to 45 degrees off the upright, each its own way round: steeper,
            // as at first, all of them stood together as one dark column from a hundred metres off.)
            int jets = Mathf.Clamp((int)(3f + 1.5f * size), 3, 10);
            var jetWay = new Vector3[jets];
            var jetLong = new float[jets];
            float first = Luck(0f, Mathf.PI * 2f);
            for (int m = 0; m < jets; m++)
            {
                float turn = first + (m + Luck(-0.3f, 0.3f)) * Mathf.PI * 2f / jets, tilt = Luck(0.78f, 1.35f);       // (from the level)
                jetWay[m] = lay * new Vector3(Mathf.Cos(turn) * Mathf.Cos(tilt), Mathf.Sin(tilt), Mathf.Sin(turn) * Mathf.Cos(tilt));
                jetLong[m] = size * Luck(3f, 8f) * Mathf.Lerp(0.6f, 1f, (tilt - 0.78f) / 0.57f);
            }
            // (what comes up from under the surface is damper and darker than the dust over it, and blackened by the explosive's smoke)
            Color earth = Color.Lerp(pl.dust, new Color(pl.smokeShade, pl.smokeShade, pl.smokeShade), 0.35f * pl.soot);
            // (the grid takes in its jets' tips while they stand, far as they are from the rest: see Fit)
            if (n > 0 && !vacuum) openFor = Mathf.Max(openFor, 5f);
            for (int k = 0; k < n; k++)
            {
                int i = Add();
                if (i < 0) break;
                ref P o = ref p[i];
                int m = k % jets, kind = k % 10;                                            // 5 in 10 a jet's fine earth, 3 its clods, 2 the column
                Vector3 way = (jetWay[m] + LuckSphere() * (kind < 5 ? 0.06f : 0.2f)).normalized;
                float rises = Mathf.Max(0.2f, Vector3.Dot(way, blastUp));
                o.x = c.x + way.x * 0.2f * size; o.z = c.z + way.z * 0.2f * size;
                o.y = GroundAt(o.x, o.z) + 0.2f;
                if (vacuum || kind >= 5 && kind < 8)
                {
                    // Earth and stones: thrown, and they fall back. (As fast as on Kerbin, so that where the pull is less they go higher
                    // and further, as they would.)
                    float high = jetLong[m] * rises * Luck(0.4f, 1.1f);
                    float speed = Mathf.Sqrt(2f * 9.81f * high) / rises;
                    o.vx = way.x * speed; o.vy = way.y * speed; o.vz = way.z * speed;
                    o.flags = Ballistic | DiesOnGround;
                    o.r = (0.15f + 0.07f * size) * Luck(0.6f, 1.4f);
                    o.grow = 0.1f + 0.02f * speed;
                    o.mass = Luck(0.8f, 2f) * o.r * o.r * 6f;
                    o.life = Mathf.Clamp(2f * speed * rises / g + 0.5f, 1f, vacuum ? 40f : 9f);
                    float tone = Luck(0.3f, 0.6f);
                    o.ar = earth.r * tone; o.ag = earth.g * tone; o.ab = earth.b * tone;
                    o.tile = Luck(0f, 1f) < 0.5f ? Specks() : Lumpy();
                }
                else if (kind < 5)
                {
                    // A jet's fine earth: shot out at many times the speed of a stone and stopped by the air, so that it stands as a
                    // streak along the jet (each bit where the air stopped it), widening toward the tip; then it settles. (Dense: it
                    // is earth, not smoke, and widens some threefold on the way. As thick as dust at first, it was all but clear
                    // by the time it stood, inside a dome of dust that was not.)
                    float stops = jetLong[m] * Luck(0.15f, 1f);
                    o.kloss = 4f; o.drag = 3f;
                    float speed = stops * o.kloss;
                    o.kx = way.x * speed; o.ky = way.y * speed; o.kz = way.z * speed;
                    o.r = (0.15f + 0.07f * size) * Luck(0.7f, 1.3f);
                    o.swell = Swell(way, speed, o.kloss, o.r);
                    o.grow = 0.2f;
                    o.turb = 0.5f + 0.04f * speed;
                    o.rise = -Luck(0.1f, 0.5f);
                    // (as thick as it is wide where it stops: a bit widens by some 0.02 of each metre it is carried (see the mover),
                    // and with the mass it had at the crater a jet's far half was all but clear, its near half a short dark trunk)
                    float ends = o.r + 0.025f * stops * 1.3f;
                    o.mass = Luck(1.5f, 3f) * ends * ends * 6f;
                    o.life = Luck(4f, 12f) * Mathf.Max(0.3f, Settings.Smoke) * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(air)) * (pl.small ? 0.5f : 1f);
                    float tone = Luck(0.4f, 0.75f);
                    o.ar = earth.r * tone; o.ag = earth.g * tone; o.ab = earth.b * tone;
                    o.tile = Luck(0f, 1f) < 0.5f ? Wispy() : Lumpy();
                }
                else
                {
                    // Dust that stays standing over the crater, as high as most of the earth went, and drifts.
                    float up = jetLong[m] * rises * Luck(0.4f, 0.9f);
                    o.kloss = 2.5f; o.drag = 3f;
                    o.ky = up * o.kloss; o.kx = way.x * up * 0.3f * o.kloss; o.kz = way.z * up * 0.3f * o.kloss;
                    o.r = (0.3f + 0.14f * size) * Luck(0.7f, 1.4f);
                    o.swell = Swell(new Vector3(o.kx, o.ky, o.kz).normalized, up * o.kloss, o.kloss, o.r);
                    o.grow = 0.25f;
                    o.turb = 0.6f + 0.05f * up * o.kloss;
                    o.rise = Luck(-0.15f, 0.2f);
                    o.mass = Luck(0.5f, 1.5f) * o.r * o.r * 4f;
                    o.fadeIn = Luck(0.05f, 0.2f);
                    o.life = Luck(8f, 20f) * Mathf.Max(0.3f, Settings.Smoke) * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(air)) * (pl.small ? 0.5f : 1f);
                    float tone = Luck(0.55f, 0.9f);
                    o.ar = earth.r * tone; o.ag = earth.g * tone; o.ab = earth.b * tone;
                    o.tile = Lumpy();
                }
                Born(i);
            }
        }

#if DEV
        /// <summary>(Development build: how many of this patch's bits stand how high over the ground, to 2, 5, 10, 20, 40 m and over,
        /// the earth of an explosive's jets (Thrown: pushed, slowed at 4 a second, dragged at 3) apart from the rest; the highest of
        /// each, and the jets' mean push.)</summary>
        internal string Heights()
        {
            var jet = new int[6];
            var rest = new int[6];
            float topJet = 0f, top = 0f, push = 0f;
            for (int i = 0; i < count; i++)
            {
                if (p[i].life < 0f || p[i].mass <= 0f) continue;
                float h = p[i].y - GroundAt(p[i].x, p[i].z);
                int b = h < 2f ? 0 : h < 5f ? 1 : h < 10f ? 2 : h < 20f ? 3 : h < 40f ? 4 : 5;
                if (p[i].kloss == 4f && p[i].drag == 3f && (p[i].flags & Ballistic) == 0)
                {
                    jet[b]++; topJet = Mathf.Max(topJet, h);
                    push += Mathf.Sqrt(p[i].kx * p[i].kx + p[i].ky * p[i].ky + p[i].kz * p[i].kz);
                }
                else { rest[b]++; top = Mathf.Max(top, h); }
            }
            int jets = jet[0] + jet[1] + jet[2] + jet[3] + jet[4] + jet[5];
            return "jets " + string.Join(",", jet) + " (top " + topJet.ToString("F1") + " m, push " + (jets > 0 ? push / jets : 0f).ToString("F1") + " m/s); rest " +
                   string.Join(",", rest) + " (top " + top.ToString("F1") + " m); " + count + " bits, at " + time.ToString("F2") + " s";
        }
#endif

        // (since 0.8.0: the water itself, where Natural Ocean draws it: see SeaBlow)
        static System.Reflection.MethodInfo seaStruck;
        static bool seaLooked;

        /// <summary>
        /// (Since 0.8.0.) A blast on or in the sea dents the water itself where Natural Ocean draws it: the crater it digs, its walls
        /// falling back, the rings it sends out and the white water it leaves, as that mod does for a craft striking the sea
        /// (NaturalOcean.Spray.Struck, found by name: nothing of it is needed). The blow it is given: the blast's charge in TNT
        /// (4.2 MJ a kilogram), all of it for one in the water, as a blow straight down; for a fireball over the water a
        /// twentieth, the push of its front reflected off the water (the most of a burst in the air goes into the air). (Filmed
        /// 2026-10-18 from 160 m: a hump that seemed to rise over the fireball in its first half second was the shock front's
        /// bending of the view behind it, the same with the water given a fiftieth; the water's own dent not told apart there.)
        /// </summary>
        void SeaBlow(Plan pl, Vector3 c)
        {
            // (Never the warm-up's: its crash, set off out of sight 20 km and more ahead at every flight's start (Air.WarmUp), lands
            // out at sea from the pad, and the sea's dent of it cost the game's thread 25 ms a frame for the 50 s it lasts, the
            // first minute of every flight (found 2026-10-24: "a craft struck the sea: cavity 14.4 m ... from 1679.8 MJ" in the
            // game's log after every load). Marked on its plan as it is taken in: its burst, and this with it, comes a frame or
            // more later, when Air.WarmingNow no longer holds.)
            if (Settings.TestRing == 1f || pl.warm) return;
            if (!seaLooked)
            {
                seaLooked = true;
                foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
                {
                    Type t = a.assembly != null ? a.assembly.GetType("NaturalOcean.Spray", false) : null;
                    if (t == null) continue;
                    seaStruck = t.GetMethod("Struck", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static, null,
                        new[] { typeof(CelestialBody), typeof(Vector3d), typeof(float), typeof(float), typeof(Vector3), typeof(float) }, null);
                    if (seaStruck != null) break;
                }
            }
            if (seaStruck == null || body == null) return;
            float tnt = Mathf.Max(0.1f * Mathf.Max(pl.charge, pl.fire) + pl.explosive, 0.5f);
            float energy = tnt * 4.2e6f * (pl.underwater || pl.drowned > 0.3f ? 1f : 0.05f);
            const float Speed = 60f;
            float tonnes = energy / (0.5f * 1000f * Speed * Speed);
            Vector3d world = frame.ToWorld(c);
            try { seaStruck.Invoke(null, new object[] { body, world, tonnes, Speed, -(Vector3)frame.up * Speed, 0f }); }
            catch (Exception) { seaStruck = null; }
        }

        /// <summary>On water: a column of spray straight up, a crown thrown outward, and mist left drifting.</summary>
        /// <remarks>(2026-10-17) Sized by what went off, not by the pieces: a blast under the water had its fire put out, and
        /// with it its size, and threw up a mound of a few metres where the same charge in the air was a fireball of
        /// twenty. As much water as the fireball would have been wide, and under the water the column is most of it: a
        /// shallow blast's gas comes up through the surface as a dome and bursts through it as a column of spray, tall and
        /// white (Cole, Underwater Explosions; footage of mines and depth charges), with no fire; at the surface the same
        /// column stands over the fireball.</remarks>
        readonly float[] splashTurn = new float[16], splashTilt = new float[16], splashHigh = new float[16], splashGrey = new float[16];
        ParticleSystem spray;                   // (the water of a blast at sea, as streaks: see Recipe.Spray)
        const float SprayMany = 7f;             // (how many streaks of water, so many times 25 a metre of the splash's reach)
        const float SprayHigher = 1.3f;         // (how high they go, as so much of their jet's height: over the jet's water on the grid, as spray off a jet's tip)
        const float SprayDrawnOut = 0.32f;      // (how far each is drawn out along its way, metres to each metre a second it goes: 0.2 until 2026-11-20)
        const float SprayWide = 1.9f;           // (how wide each is, so many times a third of a metre and a twentieth of the splash's reach)
        const float SprayGrows = 2.2f;          // (how much wider each is at the end of its life than at its start: see Recipe.Spray; 2.2 / 0.6 until 2026-11-20)
        const float SpraySpread = 2f;           // (how far round its jet each may go, so many times 0.09 of its way round and 0.07 of its tilt: 1 until 2026-11-20)
        const float SprayDrag = 0.012f;         // (how hard the air holds it back at the sea's air, as it does the jets' water on the grid at the speeds they are thrown: see Splash; 0.004 until 2026-11-20)
        const float VentShare = 0.8f;           // (how much of the mist of an explosive's blast under the water is its gas, grey with its smoke: see Splash)
        const float PlumeGrey = 0.7f;           // (how grey the plumes an explosive's gas throws up through the dome are at most, as so much of its gas's grey: see Splash)
        const float TipSpread = 2f;             // (how much faster the lumps at a jet's head widen, its very front so many times again: see Splash)
        const float TipThin = 0.5f;             // (how much thinner they are there, as so much of their water)
        const float GasSettles = 1f;            // (how fast an explosive's gas out of a blast at sea goes down with the water, metres a second more or less: see Splash)
        const float GasLasts = 0.5f;            // (and how long it lasts, as so much of the 6 to 16 s it lasted until 2026-11-20)
        const float MistSurge = 1f;             // (how far a blast under the sea's mist runs out low along the water as one widening ring: see Splash)
        const float VentDark = 0.65f;           // (how grey its gas is, 0 the water's white to 1 the explosive's smoke. Six tenths of the mist, 0.55 grey, puffs a fifth smaller, first tried: the grey hardly seen, 15 to 39 % of the plume grey where the Navy's photographs have 55 to 59 %; now 24 to 72 %)
        void Splash(Plan pl, Vector3 c, Vector3 v0, float q)
        {
            // (Testing, since 2026-11-20: Settings.TestSeed above nought starts the splash's chance, its own and the game's, from
            // that number, so that two films of a splash lay the same jets and set one look against another exactly. Nought,
            // as always: each from its own.)
            if (Settings.TestSeed > 0f) { luck = (uint)Settings.TestSeed * 2654435761u | 1u; Random.InitState((int)Settings.TestSeed); }
            float level = hasGround ? GroundAt(c.x, c.z) : c.y;
            float depth = Mathf.Max(0f, level - c.y);
            if (depth > 30f) return;                                                        // too deep to break the surface
            float charged = pl.charge > 0.5f ? Settings.Size * 1.75f * Mathf.Pow(pl.charge, 0.29f) : 0f;
            // (an explosive's as wide as the ground it throws on land, see Plan)
            if (pl.explosive > 0.001f) charged = Mathf.Max(charged, Settings.Size * 3.2f * Mathf.Pow(pl.explosive, 1f / 3f));
            float reach = Mathf.Max(Mathf.Max(pl.reach, pl.radius), Mathf.Min(charged, 45f)) * (1f - depth / 40f);
            bool under = pl.underwater || pl.drowned > 0.3f;
            // (p169e, Tune.SeaAir: the simulated air takes its water, its gas and its surge, Lab.Sea, by these same jets, the plan's:
            // here only their streaks, and none of the lumps below, which were drawn in blocks of eight pixels with a dot pattern
            // from 2 s on, session 277's sw1)
            bool airs = pl.seaAir && pl.seaJets > 0 && pl.seaTurn != null;
            if (airs) { reach = pl.seaReach; under = pl.seaUnder; }
            // (p169e, Tune.SeaFoam: and the white water it leaves on the sea, wider than its column, white by Tune.SeaFoamFrom of the
            // time its tallest jet's water takes to its top (and 0.2 s more): the shock whitens the water over it at once, as in the
            // Navy's film of USS Jackson, a flat white disc by half a second after; by that whole time, as first, it came as a
            // raised white cake under the falling column, 6 s after)
            if (SmokeLab.Tune.SeaAir > 0.5f && SmokeLab.Tune.SeaFoam > 0f && !pl.warm && !vacuum && Air.Instance != null)
            {
                float lit = Mathf.Sqrt(Mathf.Max(0f, 0.2126f * sunR + 0.7152f * sunG + 0.0722f * sunB) + Mathf.Max(0f, 0.2126f * ambR + 0.7152f * ambG + 0.0722f * ambB));
                float top = Mathf.Sqrt(2f * reach * (under ? 5.5f : 4.5f) / Mathf.Max(0.5f, gravity));
                Air.Instance.Foam(pl, 1.6f * reach, Mathf.Max(SmokeLab.Tune.SeaFoamFrom, 0f) * top + 0.2f, Mathf.Min(1f, 0.9f * lit));
            }
            int n = (int)(q * Mathf.Clamp(45f * Mathf.Pow(reach, 1.5f), 60f, 3000f));
            // (Since 2026-11-20. An explosive's gas under the water comes up through the dome and bursts out of it with its smoke: in
            // the Navy's photographs of its shock trials, charges of some five tonnes (USS Arkansas, USS Mesa Verde), grey masses
            // billow up inside the white water between its fingers, and the Mesa Verde's is grey down most of one side. Ours was
            // white all through. So under the water some of the mist is the explosive's gas instead, as much of it as the explosive
            // is of what went off (its kilogram as ten of fuel, as in SiteKnocks), going up the middle and billowing there, grey
            // with its smoke. Fuel under the water is put out (see Plan) and its cloud is white, as before. TestVent 1: none, as
            // before; TryVent how grey, 0 to 1.)
            float vented = under && pl.explosive > 0.001f && !vacuum && Settings.TestVent != 1f ? 10f * pl.explosive / (10f * pl.explosive + pl.charge) : 0f;
            float ventDark = Settings.TryVent >= 0f ? Mathf.Clamp01(Settings.TryVent) : VentDark;
            // (Since 2026-11-20, later. And the water its gas throws up as it vents is grey with its smoke: the plumes that break
            // through the dome (the Navy's survey of underwater explosions' hydrodynamics: the dome is the shock's, white; the plumes
            // the gas's). In the Navy's photographs the grey goes up in the plumes between white ones, and the Mesa Verde's down one
            // side; with the gas alone each lump of white water high in a jet stood out on the grey as a white ball. So each jet
            // is a plume of the gas so far, by the game's own chance (not the blast's, so that the rest is laid as without),
            // anywhere from white to PlumeGrey of the gas's grey. TestVent 2: the gas alone, its plumes white, as first made;
            // TryPlume how grey at most.)
            float plume = vented > 0f && Settings.TestVent != 2f ? (Settings.TryPlume >= 0f ? Settings.TryPlume : PlumeGrey) : 0f;
            float g = Mathf.Max(0.5f, gravity);
            // (Jets, since 2026-11-17. The water a blast throws goes up in jets: the Navy's photographs of its shock trials (USS
            // Arkansas, USS Mesa Verde) show a dome of spray with a dozen and more fingers of water standing out of it every way, the
            // tallest up the middle. Thrown each bit its own way, as until then, ours was a smooth white ball. So most of the water
            // is thrown along one of a few ways, chosen here, each bit as far along its jet as its speed takes it. TestMass 1: none.)
            int jets = Settings.TestMass == 1f ? 0 : Mathf.Clamp(7 + (int)(0.3f * reach), 7, 16);
            if (airs) jets = Mathf.Min(pl.seaJets, splashTurn.Length);
            for (int j = 0; j < jets; j++)
            {
                if (airs) { splashTurn[j] = pl.seaTurn[j]; splashTilt[j] = pl.seaTilt[j]; splashHigh[j] = pl.seaHigh[j]; splashGrey[j] = pl.seaGrey[j]; continue; }
                bool middle = j < 1 + jets / 4;
                splashTurn[j] = Luck(0f, Mathf.PI * 2f);
                splashTilt[j] = middle ? Luck(1.3f, 1.55f) : Luck(0.75f, 1.25f);
                splashHigh[j] = middle ? Luck(3f, under ? 5.5f : 4.5f) : Luck(1.2f, 2.8f);
                splashGrey[j] = plume > 0f ? ventDark * plume * Random.Range(0f, 1f) : 0f;
            }
            // (And the jets drawn as streaks of water as well, since 2026-11-19, off the grid: see Recipe.Spray. Each thrown along
            // one of the jets, as far along it as its speed takes it, its colour the day's light on white water. Settings.TestSpray
            // 1: none, as until then. By the game's own chance, not the blast's (Luck), so that the rest of the splash is laid as it
            // would be without them.)
            if (jets > 0 && !vacuum && Settings.TestSpray != 1f)
            {
                if (spray == null) spray = Recipe.Spray(t, g, air);
                float day = Mathf.Sqrt(Mathf.Max(0f, 0.2126f * sunR + 0.7152f * sunG + 0.0722f * sunB) + Mathf.Max(0f, 0.2126f * ambR + 0.7152f * ambG + 0.0722f * ambB));
                // (TryL how many, TryM how high, TryY how thick, TryZ how far drawn out by their speed, TryO how wide: the trial's)
                float many = Settings.TryL >= 0f ? Settings.TryL : SprayMany, higher = Settings.TryM >= 0f ? Settings.TryM : SprayHigher;
                // (p169e, eighth round: where the simulated air sets the coarse spray where its drops are, Tune.SeaSpray, its jets
                // with it, Tune.SeaStreaks of these streaks: 0 none, 1 all)
                if (airs && SmokeLab.Tune.SeaSpray > 0.5f) many *= Mathf.Max(SmokeLab.Tune.SeaStreaks, 0f);
                float thick = Settings.TryY >= 0f ? Settings.TryY : 1f, wide = Settings.TryO >= 0f ? Settings.TryO : SprayWide;
                spray.GetComponent<ParticleSystemRenderer>().velocityScale = Settings.TryZ >= 0f ? Settings.TryZ : SprayDrawnOut;
                // (Finer and further spread since 2026-11-20, set beside the Navy's film of the Jackson's shock trial: each grows to
                // SprayGrows of its first width, where it grew to 3.7 times and the late falling spray was a few broad soft streaks in
                // rows; goes SpraySpread as far round its jet, and is drawn out SprayDrawnOut, 1.6 times as long: now many thin ones,
                // scattered, as the fine streaks in the film. TrySprayGrow, TrySpraySpread and TryZ others.)
                ParticleSystem.SizeOverLifetimeModule grows = spray.sizeOverLifetime;
                grows.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 0.6f * (Settings.TrySprayGrow >= 0f ? Settings.TrySprayGrow : SprayGrows))));
                float spread = Settings.TrySpraySpread >= 0f ? Settings.TrySpraySpread : SpraySpread;
                // (Since 2026-11-20, later: held back by the air as hard as the jets' water on the grid is at the speeds they are
                // thrown, SprayDrag. With a third of that the fastest flew on far past the column: from 110 m, 3.5 s after the
                // blast, they crossed the whole sky to the top of the picture, whitening 48 % of the sky in its outer quarters,
                // and from 220 m they hung over the column as a crown of loose flakes up to twice its height, where in the Navy's
                // film of the Jackson the spray stays beside the column and falls there. Now 11 %, none in the top quarter of
                // the picture, and feathers off the column falling beside it (sea20_drag004, _drag012, _drag012_far, TestSeed
                // 7). Twice as hard (_drag024), 3 %, and next to no spray to be seen. Settings.TrySprayDrag another, 0.004 as
                // until then.)
                ParticleSystem.LimitVelocityOverLifetimeModule held = spray.limitVelocityOverLifetime;
                held.drag = (Settings.TrySprayDrag >= 0f ? Settings.TrySprayDrag : SprayDrag) * Mathf.Max(0.3f, air);
                int streaks =Mathf.Min(3800, (int)(many * q * Mathf.Clamp(25f * reach, 120f, 2400f)));
                for (int k = 0; k < streaks; k++)
                {
                    int jet = (int)(Random.Range(0f, 0.999f) * jets);
                    float turn = splashTurn[jet] + Random.Range(-0.09f, 0.09f) * spread, tilt = splashTilt[jet] + Random.Range(-0.07f, 0.07f) * spread;
                    float along = Random.Range(0.3f, 1f), high = reach * splashHigh[jet] * along * along * higher;
                    float speed = Mathf.Sqrt(2f * g * high) / Mathf.Sin(tilt);
                    Vector3 way = new Vector3(Mathf.Cos(turn) * Mathf.Cos(tilt), Mathf.Sin(tilt), Mathf.Sin(turn) * Mathf.Cos(tilt));
                    float flight = 2f * speed * Mathf.Sin(tilt) / g, tone = Mathf.Min(1f, Random.Range(0.62f, 0.97f) * day), from = reach * 0.12f * Random.Range(0f, 1f);
                    tone *= 1f - 0.92f * splashGrey[jet];         // (a plume of an explosive's gas: grey with its smoke, see above)
                    spray.Emit(new ParticleSystem.EmitParams
                    {
                        position = new Vector3(c.x + Mathf.Cos(turn) * from, level + 0.3f, c.z + Mathf.Sin(turn) * from),
                        velocity = way * speed + new Vector3(v0.x * 0.3f, 0f, v0.z * 0.3f),
                        startLifetime = Mathf.Clamp(flight * Random.Range(0.55f, 0.95f), 0.8f, 9f),
                        startSize = (0.35f + 0.045f * reach) * wide * Random.Range(0.6f, 1.5f),
                        startColor = new Color(tone, tone, tone, Mathf.Min(1f, Random.Range(0.5f, 0.9f) * thick)),
                    }, 1);
                }
            }
            if (airs) return;
            for (int k = 0; k < n; k++)
            {
                int i = Add();
                if (i < 0) break;
                ref P o = ref p[i];
                float turn = Luck(0f, Mathf.PI * 2f), kind = Luck(0f, 1f);
                int jet = jets > 0 && kind < 0.68f ? (int)(Luck(0f, 0.999f) * jets) : -1;
                if (jet >= 0) turn = splashTurn[jet] + Luck(-0.04f, 0.04f);
                float tone = Luck(0.8f, 0.95f);
                o.ar = tone; o.ag = tone; o.ab = tone;
                o.x = c.x + Mathf.Cos(turn) * reach * 0.25f * Luck(0f, 1f); o.z = c.z + Mathf.Sin(turn) * reach * 0.25f * Luck(0f, 1f);
                o.y = level + 0.2f;
                if (kind < 0.8f)
                {
                    // Water: thrown, and it falls back. (Under the water most of it goes up the column, and higher.)
                    bool column = kind < (under ? 0.6f : 0.35f);
                    float tilt = column ? Luck(1.25f, 1.55f) : Luck(0.7f, 1.2f);
                    float high = reach * (column ? Luck(1.5f, under ? 5.5f : 4.5f) : Luck(0.5f, 1.6f));
                    // (a jet's: its own way, and anywhere along it, more of it low than high)
                    float tip = 0f;
                    if (jet >= 0) { tilt = splashTilt[jet] + Luck(-0.03f, 0.03f); float along = Luck(0.05f, 1f); high = reach * splashHigh[jet] * along * along; tip = along * along * along; }
                    float speed = Mathf.Sqrt(2f * g * high) / Mathf.Sin(tilt);
                    o.vx = Mathf.Cos(turn) * Mathf.Cos(tilt) * speed + v0.x * 0.3f; o.vy = Mathf.Sin(tilt) * speed; o.vz = Mathf.Sin(turn) * Mathf.Cos(tilt) * speed + v0.z * 0.3f;
                    o.flags = Ballistic | DiesOnGround;
                    o.r = (0.25f + 0.05f * reach) * Luck(0.6f, 1.4f);
                    o.grow = 0.5f + 0.04f * speed;
                    // (a jet's water keeps together: thinner, and widening a third as fast, or the jets are one dome within a second.
                    // But not at its head, since 2026-11-20: the water out in front, the fastest, breaks up first, and in the Navy's
                    // photographs each jet ends in feathers of spray. Kept together there too, each jet's leading lumps stood out
                    // past the cloud as round white balls; now they widen up to TipSpread times as fast again and are up to TipThin
                    // the thinner, so much as they are of the jet's head. Settings.TryTip how much faster, TryTipThin how much thinner:
                    // 0, 0 as until then.)
                    if (jet >= 0)
                    {
                        o.r *= 0.7f;
                        o.grow *= 0.33f * (1f + (Settings.TryTip >= 0f ? Settings.TryTip : TipSpread) * tip);
                    }
                    // (a plume of an explosive's gas: grey with its smoke, as its gas is, see above)
                    if (jet >= 0 && splashGrey[jet] > 0f) { float grey = Mathf.Lerp(tone, 0.07f, splashGrey[jet]); o.ar = grey; o.ag = grey * 0.98f; o.ab = grey * 0.95f; }
                    o.mass = Luck(0.6f, 1.6f) * o.r * o.r * 5f * (1f - Mathf.Clamp01(Settings.TryTipThin >= 0f ? Settings.TryTipThin : TipThin) * tip);
                    o.life = Luck(2f, 7f);
                    o.tile = Luck(0f, 1f) < 0.6f ? Specks() : Lumpy();
                }
                else if (kind > 1f - 0.2f * VentShare * vented)
                {
                    // The explosive's gas (so much of the mist, the last fifth of kind), grey with its smoke: up the middle, slowed by the water and the air, and billowing there.
                    float speed = reach * Luck(2f, 5f), aside = speed * Luck(0.15f, 0.45f);
                    o.kx = Mathf.Cos(turn) * aside; o.ky = speed; o.kz = Mathf.Sin(turn) * aside;
                    o.kloss = 2.2f; o.drag = 2.5f;
                    o.r = (0.55f + 0.11f * reach) * Luck(0.7f, 1.3f);
                    o.grow = 0.35f;
                    o.turb = 1f;
                    // (Since 2026-11-20 it goes down with the water, at GasSettles metres a second more or less, and is gone in 3 to 8 s,
                    // GasLasts of its time before: in the Navy's film of the Jackson's shock trial the grey of the column pales as the
                    // column falls back, to a thin white veil over the white water running out round its foot. Climbing as hot gas does
                    // and lasting 6 to 16 s, as until then, ours stood over the water as a dark grey ball: four fifths of the plume's
                    // neutral pixels grey at 6 and 7.5 s after the blast, where now 63 % and then 21 %, and paler (the films of that day,
                    // sea16_new and sea17_gas). Settings.TestVent 3: as until then; TryGasSettle and TryGasLife other amounts.)
                    bool before = Settings.TestVent == 3f;
                    o.rise = before ? Luck(0.3f, 0.9f) : -(Settings.TryGasSettle >= 0f ? Settings.TryGasSettle : GasSettles) * Luck(0.5f, 1.5f);
                    o.mass = Luck(0.6f, 1.2f) * o.r * o.r * 5f;
                    o.life = Luck(6f, 16f) * Mathf.Max(0.3f, Settings.Smoke) * (before ? 1f : Settings.TryGasLife >= 0f ? Settings.TryGasLife : GasLasts);
                    float grey = Mathf.Lerp(tone, 0.07f, ventDark * Luck(0.6f, 1.2f));
                    o.ar = grey; o.ag = grey * 0.98f; o.ab = grey * 0.95f;
                    o.tile = Lumpy();
                }
                else if (!vacuum)
                {
                    // Mist, which stays.
                    float speed = reach * Luck(1f, 4f);
                    o.kx = Mathf.Cos(turn) * speed; o.ky = Luck(0.5f, 2f) * speed; o.kz = Mathf.Sin(turn) * speed;
                    o.kloss = 3f; o.drag = 3f;
                    o.r = (0.4f + 0.08f * reach) * Luck(0.7f, 1.4f);
                    o.grow = 0.3f;
                    o.turb = 1f;
                    o.rise = Luck(0.1f, 0.6f);
                    o.mass = Luck(0.3f, 0.8f) * o.r * o.r * 4f;
                    o.life = Luck(5f, 14f) * Mathf.Max(0.3f, Settings.Smoke);
                    o.tile = Wispy();
                    // (Since 2026-11-20: a blast under the sea's mist low along the water, running out from the column and widening
                    // fast, as the white ring round the foot of the Jackson's column in the Navy's film. It climbed and lasted, and 9 s
                    // after the blast a dozen soft white balls hung over the water, up to some 30 m; now a low white skirt round the grey
                    // column at 5 to 7 s, and a thin veil drifting on the water after, the white at 9 s 130 pixels lower from 110 m
                    // (its median row 414 against 285; sea20_surge1 and _surge0, TestSeed 7) and 70 lower from 220 m. MistSurge how far,
                    // Settings.TrySurge another, 0 as until then.)
                    float surge = Settings.TrySurge >= 0f ? Settings.TrySurge : MistSurge;
                    if (under && surge > 0f)
                    {
                        o.ky *= Mathf.Lerp(1f, 0.15f, surge);
                        o.kloss = Mathf.Lerp(o.kloss, 1.2f, surge); o.drag = Mathf.Lerp(o.drag, 1.5f, surge);
                        o.grow = Mathf.Lerp(o.grow, 1.2f, surge);
                        o.rise = Mathf.Lerp(o.rise, 0.05f, surge);
                    }
                }
                else { o.life = 0.01f; }
                Born(i);
            }
        }

        void Sparks(Plan pl, Vector3 c, Vector3 v0, float q, bool onGround)
        {
            int n = Mathf.Min(600, (int)(pl.sparks * Mathf.Min(1.5f, q)));
            if (n > 0)
            {
                if (sparks == null) sparks = Recipe.Sparks(t, gravity, grip, hasGround);
                float fast = 9f + 4.5f * Mathf.Sqrt(pl.reach);
                // (Since 2026-11-19: metal struck or dragged along the ground throws sparks of its own, ground off it: orange from the
                // first, low along the ground and on ahead with the wreck, as a grinder's in the Navy's photograph of one and the
                // sparks under any belly landing. A crash's or a collision's were the cream of a fuel blast's burning bits, thrown
                // up all round, and from sixty metres at night none could be seen: see the sparks' least size in Recipe.Sparks.)
                bool ground = onGround && !pl.water && (pl.cause == Cause.Crash || pl.cause == Cause.Collision);
                Color32 colour = pl.tint == 3 ? new Color32(190, 225, 255, 255) : pl.tint == 1 ? new Color32(255, 255, 245, 255) : ground ? new Color32(255, 196, 120, 255) : new Color32(255, 232, 195, 255);
                float flung = 70f + 30f * Mathf.Sqrt(pl.reach);
                for (int k = 0; k < n; k++)
                {
                    Vector3 way = LuckSphere();
                    if (onGround) way = OffGround(way, blastUp, 1f);
                    // (an explosive's fragments: white-hot, ten times as fast, and out of sight in a fraction of a second)
                    bool fragment = Luck(0f, 1f) < pl.detonated;
                    bool ground2 = ground && !fragment && Luck(0f, 1f) < 0.7f;
                    if (ground2) way = (Vector3.ProjectOnPlane(way, blastUp) + blastUp * Luck(0.02f, 0.3f)).normalized;
                    var e = new ParticleSystem.EmitParams
                    {
                        position = c + way * 0.3f,
                        velocity = ground2 ? v0 * Luck(0.6f, 1.1f) + way * fast * Luck(0.3f, 1.4f) : v0 * 0.6f + way * (fragment ? flung * Luck(0.5f, 1.5f) : fast * Luck(0.3f, 2.2f)),
                        startLifetime = vacuum ? Luck(1.5f, 3.2f) : fragment ? Luck(0.06f, 0.3f) : ground2 ? Luck(0.3f, 1.2f) : Luck(0.4f, 1.9f),
                        startSize = Luck(0.05f, 0.13f) * (1f + 0.03f * pl.reach),
                        startColor = colour,
                    };
                    sparks.Emit(e, 1);
                }
            }
            if (!Settings.Debris) return;
            int bits = Mathf.Min(8, (int)((1f + pl.reach * 0.3f) * Mathf.Min(1f, q)));      // fine bits; the big pieces are real ones (see Wreckage)
            if (bits <= 0) return;
            if (shards == null) shards = Recipe.Shards(t, gravity, grip, hasGround);
            float thrown = 5f + 2.5f * Mathf.Sqrt(pl.reach);
            for (int k = 0; k < bits; k++)
            {
                Vector3 way = LuckSphere();
                if (onGround) way = OffGround(way, blastUp, 1f);
                var e = new ParticleSystem.EmitParams
                {
                    position = c + way * 0.3f,
                    velocity = v0 * 0.7f + way * (thrown * Luck(0.4f, 2.4f)),
                    startLifetime = Luck(1.5f, 3.6f),
                    startSize = Luck(0.06f, 0.2f),
                    rotation = Luck(0f, 360f),
                    startColor = new Color32(255, 255, 255, 255),
                };
                shards.Emit(e, 1);
            }
        }

        void Shock(Vector3 c, float R, bool onGround, float fire, float dirt, Color dust)
        {
            lastRing = time;
            if (Assets.Shock != null && sound > 0f)
            {
                // The shock front itself: a shell of squeezed air that bends the light coming through it. It leaves
                // the fireball faster than sound and slows to the speed of sound, weakening as it spreads.
                int at = waveCount < waves.Length ? waveCount++ : 0;
                if (onGround) c.y = GroundAt(c.x, c.z);
                var wave = new Wave { x = c.x, y = c.y, z = c.z, ground = onGround, start = 0.6f * R, radius = 0.6f * R, reach = Mathf.Clamp(R * 30f, 120f, 900f), power = Mathf.Min(0.12f, 0.05f + 0.004f * R),
                                      tnt = 0.1f * Mathf.Max(fire, 0f) };     // (p133: its charge in kilograms of TNT, as Condense sizes it)
                try { Condense(ref wave, c, fire, R); }
                catch (Exception) { wave.cloud = 0f; }
                // (since 0.8.0: the ring of dust it lifts off bare ground as it sweeps over it, see RingDust)
                float size = Mathf.Pow(0.1f * Mathf.Max(fire, 0f), 1f / 3f);
                if (onGround && dirt > 0f && !vacuum && size >= 1.5f && Settings.TestRing != 1f)
                {
                    wave.dust = dirt; wave.dustSize = size; wave.dustFrom = 0.9f * R; wave.dustReach = Mathf.Max(22f * size, 1.5f * R); wave.dustColour = dust;
                }
                waves[at] = wave;
                return;
            }
            ParticleSystem ring;
            if (onGround)
            {
                if (ringFlat == null) ringFlat = Recipe.Ring(t, true);
                ring = ringFlat;
                c.y = GroundAt(c.x, c.z) + 0.3f;
            }
            else
            {
                if (ringAir == null) ringAir = Recipe.Ring(t, false);
                ring = ringAir;
            }
            // In the open air the wave is a faint shell seen edge-on; along the ground it shows more, in the dust it lifts.
            ring.Emit(new ParticleSystem.EmitParams { position = c, startSize = R * 11f, startLifetime = 0.26f + 0.012f * R, startColor = new Color32(255, 255, 255, (byte)(onGround ? 255 : 110)) }, 1);
        }

        /// <summary>
        /// Whether a front leaves a cloud behind it for a moment (a Wilson cloud), and how. Behind the squeezed air of a front
        /// comes air thinned below what it was, for about three times as long; air thinned that quickly cools, about 0.8 of a
        /// degree for each kilopascal; and where that takes it below its dew point the water in it turns to cloud, and back
        /// again as the air comes back. How far out that happens goes with the blast's size and how damp the air is: in air
        /// near its dew point (fog, under a low cloud's base, over the sea at night) a big blast throws a white dome round
        /// itself that is gone within a second; in dry air there is none. A blast is sized here by its charge in kilograms of
        /// TNT, taken as a tenth of the propellant that burns (as is reckoned for liquid propellants going off on a launch pad),
        /// and the thinning behind its front as Kinney and Graham give it, 35/Z kilopascals at the most (Z the distance over the
        /// cube root of the charge). The shader draws it, from what is worked out here (see tools/shaderpack/shock.glsl).
        /// </summary>
        void Condense(ref Wave w, Vector3 c, float fire, float R)
        {
            float size = Mathf.Pow(0.1f * fire, 1f / 3f);
#if DEV
            CondenseSaid = "no cloud: size " + size.ToString("F2") + " m";
#endif
            if (size < 1f || vacuum) return;
            Vector3d at = t.TransformPoint(c), up = t.up;
            double ut = Planetarium.GetUniversalTime();
            float higher = 8f * size;
            float rh = Damp(at, ut), rhAbove = Damp(at + up * higher, ut);
            float kelvin = (float)FlightGlobals.getExternalTemperature(at, body), celsius = kelvin - 273.15f;
#if DEV
            CondenseSaid += ", damp " + rh.ToString("F2") + " (" + rhAbove.ToString("F2") + " " + higher.ToString("F0") + " m up), " + celsius.ToString("F1") + " C";
#endif
            if (rh <= 0.05f && rhAbove <= 0.05f) return;
            // (too cold to hold water enough to show)
            if (celsius < -25f) return;
            float gap = DewGap(rh, celsius), gapAbove = DewGap(rhAbove, celsius - 0.0098f * higher);
            // (the cooling goes with the air's own temperature: put against the gap, as the shader reckons it at 15 degrees)
            float k = 288f / Mathf.Max(kelvin, 150f);
            w.dew = gap * k;
            w.lapse = (gap - gapAbove) / higher * k;
            // Where the cloud may still form at the furthest: where the thinning still cools the air as far as the dampest
            // air in reach is from its dew point. Close in the front heats the air more than its wake ever cools it: from
            // about three and a half of the blast's sizes out (the shader).
            float least = Mathf.Max(0f, Mathf.Min(w.dew, w.dew - w.lapse * 40f * size));
            float furthest = Mathf.Min(25f, 28.5f / Mathf.Max(least, 0.7f));
#if DEV
            CondenseSaid += ", dew gap " + w.dew.ToString("F2") + " K, out to " + furthest.ToString("F1") + " sizes";
#endif
            if (furthest < 3.6f) return;
            w.cloud = size;
            w.fire = 0.9f * R;
            w.gone = (furthest + 4.5f) * size;
#if DEV
            CondenseSaid = "size " + size.ToString("F2") + " m, damp " + rh.ToString("F2") + " (" + rhAbove.ToString("F2") + " " + higher.ToString("F0") + " m up), " + celsius.ToString("F1") +
                " C, dew gap " + w.dew.ToString("F2") + " K (" + (w.lapse * 100f).ToString("F2") + " K less each 100 m up), cloud out to " + furthest.ToString("F1") + " sizes, gone at " + w.gone.ToString("F0") + " m";
#endif
        }

#if DEV
        public static string CondenseSaid = "";
        public static string Condensed() => CondenseSaid;
#endif

        /// <summary>How damp the air is at a place, by the weather mod if there is one (Sources.Damp), else about as it mostly is.</summary>
        float Damp(Vector3d world, double ut)
        {
            if (Sources.Damp != null)
            {
                try { return Mathf.Clamp01(Sources.Damp(world, ut)); }
                catch (Exception) { }
            }
            // (no weather mod: only air with water in it, damper over the sea and at night, drier higher up)
            if (!body.atmosphereContainsOxygen) return 0f;
            double alt = body.GetAltitude(world), lat = body.GetLatitude(world), lon = body.GetLongitude(world);
            bool sea = body.ocean && body.TerrainAltitude(lat, lon, true) <= 0.0;
            float rh = sea ? 0.78f : 0.62f;
            if (!sunUp) rh += 0.08f;
            if (alt > 2500.0) rh *= Mathf.Clamp01(1f - (float)(alt - 2500.0) / 9000f);
            return rh;
        }

        /// <summary>How far above its dew point air is, in kelvin, at a relative humidity and a temperature in degrees (Magnus's formula).</summary>
        static float DewGap(float rh, float celsius)
        {
            const float a = 17.62f, b = 243.12f;
            float g = Mathf.Log(Mathf.Clamp(rh, 0.01f, 1f)) + a * celsius / (b + celsius);
            return Mathf.Max(0f, celsius - b * g / (a - g));
        }

        // ================================================================== things that go on after the blast

        void Waves(float dt)
        {
            for (int n = waveCount - 1; n >= 0; n--)
            {
                ref Wave w = ref waves[n];
                float before = w.radius;
                w.age += dt;
                // (a nuclear explosion's front goes as fast as it squeezes the air: see NukeWave)
                if (w.charge > 0f) { if (NukeWave(ref w, dt, before)) waves[n] = waves[--waveCount]; continue; }
                w.radius = w.start + sound * w.age * (1f + 0.3f * Mathf.Exp(-3f * w.age));
                // As it passes the camera, the camera is jolted.
                float away = (camL - new Vector3(w.x, w.y, w.z)).magnitude;
                if (before < away && w.radius >= away && Air.Instance != null) Air.Instance.Jolt(Mathf.Min(1.5f, 60f * Strength(w)));
                if (w.dust > 0f && before < w.dustReach) RingDust(ref w, Mathf.Max(before, w.dustFrom), Mathf.Min(w.radius, w.dustReach));
                if (w.radius >= Mathf.Max(Mathf.Max(w.reach, w.gone), w.dust > 0f ? w.dustReach : 0f)) waves[n] = waves[--waveCount];
            }
        }

        public int WaveCount => waveCount;

        /// <summary>
        /// (Since 0.8.0.) The dust a front lifts off bare ground as it sweeps over it, between where it was a step ago and where it is
        /// now. Behind a blast's front the air rushes outwards for a moment (the blast wind: some 15 m/s where the front squeezes the
        /// air by a hundredth of an atmosphere, more nearer in), and that lifts the loose dust it passes over: films of big blasts on
        /// open ground show a low ring of dust racing out from under the fireball at the front's speed, far beyond the crater's own
        /// skirt (see Dust), and lying as a haze on the ground after. Lifted out to where the front still squeezes the air by some 3
        /// kPa (about 22 times the cube root of the charge in kilograms of TNT: 130 m for 200 kg, 220 m for a tonne), thinner the
        /// further out, as the push falls; the ground's own colour, low, carried out a little way by that wind and settling over
        /// several seconds. Not off paving or water, nor where the air is too thin to carry a front (see Burst).
        /// </summary>
        /// <summary>
        /// (Since 0.8.0.) The ground's height at a place in the site's axes as far out as a blast's ring of dust goes: the lattice's
        /// where it reaches (see Land), else the planet's own terrain there (no buildings), which beyond the lattice's edge is better
        /// than the edge's height held on, on a slope (whether that place is under water).
        /// </summary>
        float GroundFar(float x, float z, float fallback, out bool wet)
        {
            wet = false;
            if (land != null && land.Covers(x, z)) return GroundAt(x, z);
            if (body == null || body.pqsController == null) return hasGround ? GroundAt(x, z) : fallback;
            Vector3d world = frame.ToWorld(new Vector3(x, 0f, z));
            double lat = body.GetLatitude(world), lon = body.GetLongitude(world);
            double alt = body.TerrainAltitude(lat, lon, true);
            if (body.ocean && alt < 0.0) { wet = true; alt = 0.0; }
            return frame.ToLocal(body.GetWorldSurfacePosition(lat, lon, alt)).y;
        }

        void RingDust(ref Wave w, float from, float to)
        {
            if (to <= from) return;
            float q = Mathf.Clamp(Settings.Quality * Air.Room(), 0.3f, 1.5f);
            // (puffs as wide as the dust has spread where they lie, wider further out, and as many as cover the ground the front
            // swept over this step, eight tenths of it: as many as the same number for every metre out had left the outer ring
            // one puff to every forty metres round it, and nothing of it was seen beyond eighty metres of a tonne's blast)
            float mid = 0.5f * (from + to), wide = 1.2f + 0.05f * mid;
            float want = q * w.dust * 0.8f * (to * to - from * from) / (wide * wide) + w.dustCarry;
            int n = Mathf.Min((int)want, 400);
            w.dustCarry = Mathf.Min(want - n, 400f);
            for (int k = 0; k < n; k++)
            {
                float rr = Luck(from, to), turn = Luck(0f, Mathf.PI * 2f);
                float cx = Mathf.Cos(turn), cz = Mathf.Sin(turn);
                float px = w.x + cx * rr, pz = w.z + cz * rr;
                float floor = GroundFar(px, pz, w.y, out bool wet);
                if (wet) continue;                                                                    // (over water: no dust)
                int i = Add();
                if (i < 0) break;
                ref P o = ref p[i];
                // (how hard the blast wind blows there: full within eight of the blast's sizes, a third of that at the ring's end)
                float strength = Mathf.Clamp01(Mathf.Pow(8f * w.dustSize / Mathf.Max(rr, 1f), 1.2f));
                o.x = px; o.z = pz;
                o.y = floor + Luck(0.3f, 1.2f) * (0.6f + 0.15f * w.dustSize);
                float wind = Mathf.Clamp(40f * strength, 4f, 40f) * Luck(0.6f, 1.2f);
                o.kx = cx * wind; o.kz = cz * wind; o.ky = wind * Luck(0.08f, 0.3f);
                o.kloss = 1.6f; o.drag = 2f;
                o.r = (1.2f + 0.05f * rr) * Luck(0.8f, 1.3f);
                o.grow = 0.25f + 0.004f * rr;
                o.turb = 0.4f + 0.04f * wind;
                o.rise = -Luck(0.02f, 0.15f);
                o.mass = Luck(0.3f, 0.8f) * o.r * o.r * 1.2f * (0.35f + 0.65f * strength);
                o.fadeIn = Luck(0.05f, 0.15f);
                o.life = Luck(5f, 12f) * Mathf.Max(0.3f, Settings.Smoke) * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(air));
                float tone = Luck(0.8f, 1.1f);
                o.ar = w.dustColour.r * tone; o.ag = w.dustColour.g * tone; o.ab = w.dustColour.b * tone;
                o.swell = Swell(new Vector3(cx, 0.2f, cz), wind, o.kloss, o.r);
                o.tile = Luck(0f, 1f) < 0.5f ? Wispy() : Lumpy();
                Born(i);
            }
        }

        /// <summary>How far a front pushes the picture aside where it is now, in heights of the screen: weaker the further it has spread, gone at the end of its reach.</summary>
        static float Strength(Wave w) => w.power * Mathf.Min(1f, 2.2f * w.start / w.radius + 0.25f) * Mathf.Pow(Mathf.Max(0f, 1f - w.radius / w.reach), 0.7f);

        /// <summary>
        /// (p133, Tune.ShockReal) How far a front bends the light that grazes it, in radians, by the air it squeezes; and how thick it
        /// is, metres. Kinney and Graham's overpressure and positive phase at the scaled distance (Sachs's scaling for thinner air,
        /// by the air's density here), the squeezed air's density by Rankine and Hugoniot, air's index less one by Gladstone and
        /// Dale (2.93e-4 at sea level, going with the density), and a ray grazing a shell that much denser and as thick as the
        /// positive phase: 2 dn sqrt(2 r / thick), never more than 2 sqrt(2 dn). A tonne of TNT's front at 30 m bends light by
        /// about 2e-3 radians, at 100 m by 2.5e-4: a pixel, then a sixth of one, at 60 degrees and 720 lines.
        /// </summary>
        float Bent(Wave w, out float thick)
        {
            thick = 0f;
            float charge = w.charge > 0f ? w.charge : w.tnt;
            if (charge <= 0f || vacuum || sound <= 0f) return 0f;
            float cube = Mathf.Pow(charge, 1f / 3f), thin = Mathf.Pow(Mathf.Clamp(air, 0.004f, 8f), 1f / 3f);
            float z = Mathf.Max(w.radius * thin / cube, 0.05f);
            float a = z / 4.5f, b = z / 0.048f, c = z / 0.32f, d = z / 1.35f;
            float over = 808f * (1f + a * a) / Mathf.Sqrt((1f + b * b) * (1f + c * c) * (1f + d * d));
            float squeezed = (6f * (1f + over) + 1f) / ((1f + over) + 6f) - 1f;
            float dn = 2.93e-4f * air * squeezed;
            float zt = Mathf.Min(z, 40f);
            float e = zt / 0.54f, f = zt / 0.02f, g = zt / 0.74f, h = zt / 6.9f;
            float e2 = e * e, e5 = e2 * e2 * e, g2 = g * g;
            float ms = 980f * (1f + e5 * e5) / ((1f + f * f * f) * (1f + g2 * g2 * g2) * Mathf.Sqrt(1f + h * h));
            thick = Mathf.Max(0.5f, sound * ms * 1e-3f * cube / thin);
            return Mathf.Min(2f * dn * Mathf.Sqrt(2f * w.radius / thick), 2f * Mathf.Sqrt(2f * dn));
        }

        /// <summary>The shock fronts there are just now, for drawing (see Air.Shocks).</summary>
        public void Fronts(List<Air.Front> into)
        {
            bool real = SmokeLab.Tune.ShockReal > 0.5f;
            for (int n = 0; n < waveCount; n++)
            {
                Wave w = waves[n];
                // (p133: with ShockReal, the push is the angle the front bends light by, radians, made heights of the screen by Air.Shocks)
                float thick = 0f;
                float push = (real ? Bent(w, out thick) : Strength(w)) * Settings.Bend;
                bool cloud = w.cloud > 0f && w.radius < w.gone;
                if (push < (real ? 3e-4f : 0.0005f) && !cloud) continue;
                var front = new Air.Front { middle = t.TransformPoint(new Vector3(w.x, w.y, w.z)), up = t.up, radius = w.radius, push = push, ground = w.ground, angle = real, thick = thick };
                if (cloud)
                {
                    // (and the light on it, as on the smoke: see TuneVolume)
                    front.cloud = new Vector4(w.cloud, w.dew, w.lapse, w.fire);
                    front.sun = (Vector3)(frame.east * sunL.x + frame.up * sunL.y + frame.north * sunL.z);
                    front.sunLight = new Vector3(sunR, sunG, sunB);
                    front.sky = new Vector3(Mathf.Max(ambR, 0.16f * sunR), Mathf.Max(ambG, 0.17f * sunG), Mathf.Max(ambB, 0.2f * sunB));
                    // (and the fire's light from inside it: its strongest lamp near the middle, as the smoke takes it)
                    float most = 0f;
                    bool nuclear = false;
                    for (int k = 0; k < lampCount; k++)
                    {
                        float dx = lamps[k].x - w.x, dy = lamps[k].y - w.y, dz = lamps[k].z - w.z;
                        if (!(dx * dx + dy * dy + dz * dz < 9f * w.fire * w.fire + 100f)) continue;
                        most = Mathf.Max(most, lamps[k].power);
                        nuclear |= lamps[k].flashFor > 0f;
                    }
                    // (A nuclear fireball is brighter by far than any fire, and whiter: its cloud glows white before it and warm at
                    // its sides for as long as the fireball shines, where a fire's light, held to what a fire gives, left it a dull
                    // grey dome in the night.)
                    front.fire = nuclear ? new Vector3(1f, 0.8f, 0.55f) * Mathf.Min(3f * most, 24f) : new Vector3(fireR, fireG, fireB) * Mathf.Min(0.25f * most, 1f);
                    // (A nuclear explosion's head climbs out of where it went off, on its stem: the shader hides the far side of the cloud
                    // behind the head where it now is and behind the stem, not behind a ball where it began. Until 2026-11-11 the far
                    // side of the dome, seen from inside once it had passed the camera, was drawn over the mushroom.)
                    if (nuke != null)
                    {
                        front.capUp = Mathf.Max(0f, nuke.y - w.y);
                        front.stem = nuke.stem ? 0.5f * nuke.StemWide : 0f;
                    }
                }
                into.Add(front);
            }
        }

        void AddThermal(float x, float y, float z, float a, float w, float top, float turn = 1f)
        {
            int at = thermalCount < thermals.Length ? thermalCount++ : -1;
            if (at < 0)      // full: the weakest gives way (never a nuclear explosion's own, see SiteNuke.cs, nor a launch's cloud's, see PadCloud)
                for (int n = 0; n < thermalCount; n++) if (!thermals[n].led && !thermals[n].stem && !thermals[n].pad && (at < 0 || thermals[n].w < thermals[at].w)) at = n;
            if (at < 0) return;
            thermals[at] = new Thermal { x = x, y = y, z = z, a = a, w = w, top = top, turn = turn };
        }

        void Thermals(float dt)
        {
            for (int n = thermalCount - 1; n >= 0; n--)
            {
                ref Thermal h = ref thermals[n];
                if (h.led || h.stem || h.pad) continue;      // (a nuclear explosion's: moved by its own rise, see SiteNuke.cs; a launch's cloud's, by its own warmth, see PadCloud)
                float height = hasGround ? h.y - GroundAt(h.x, h.z) : 10f;
                float w = wind10 * Aloft(height);
                h.x += windX * w * dt; h.z += windZ * w * dt;
                h.y += h.w * dt;
                h.a += 0.2f * h.w * dt;                                                     // it draws air in and widens as it climbs
                // (Since 2026-11-16 it loses a thirtieth of its speed a second of itself, 0.035 for 0.1, beside what it loses to the air it
                // draws in: a warm cloud goes on climbing, ever slower, until it is as cool as the air round it. Losing a tenth a
                // second, a 4-tonne fuel blast's smoke climbed 60 m in its first ten seconds and stood there for the rest of a minute,
                // a black ball on nothing (the film of that day, day-long); now it stands up into a column over a hundred metres
                // high in half a minute (day-long2). TryD: the trial's.)
                float loss = (Settings.TryD >= 0f ? Settings.TryD : 0.035f) + 0.085f * h.w / h.a + (h.y > h.top ? 1.2f : 0f);
                h.w *= 1f / (1f + loss * dt);
                if (skip > 0f)
                {
                    // (and by the same sums over what is skipped: see SiteWarp.cs)
                    float up = h.w * skip / (1f + 0.5f * loss * skip);
                    h.x += windX * w * skip; h.z += windZ * w * skip;
                    h.y += up; h.a += 0.2f * up;
                    h.w *= 1f / (1f + loss * skip);
                }
                if (h.w < 0.12f) thermals[n] = thermals[--thermalCount];
            }
        }

        /// <summary>How far a lamp's real light on the scene reaches, metres: its own say (a nuclear fireball's), or eight times its fire's size.</summary>
        float LampReach(int n) => lamps[n].reach > 0f ? lamps[n].reach : Mathf.Max(22f, lamps[n].r * 8f);

        /// <summary>What a lamp's real light is worth to the scene: its power times how far it reaches.</summary>
        float LampWorth(int n) => lamps[n].power * LampReach(n);

        int AddLamp(float x, float y, float z, float r, float peak, float life, byte tint, bool steady, float flash, float climb)
        {
            int at = lampCount < lamps.Length ? lampCount++ : 0;
            if (at == 0 && lampCount == lamps.Length)
                for (int n = 1; n < lampCount; n++) if (lamps[n].power < lamps[at].power) at = n;
            lampSeed = (lampSeed + 7.31f) % 997f;
            lamps[at] = new Lamp { x = x, y = y, z = z, r = r, peak = peak, power = peak, life = life, tint = tint, steady = steady, flash = flash, climb = climb, seed = lampSeed };
            return at;
        }

        /// <summary>
        /// Where in the list the quiet lamp kept up by this owner is (an engine's, a burning thing's, a trench's: see VentLamp and
        /// Ends), given where it was last: there still, or wherever it has been moved to; -1 where it has none. (A lamp that goes
        /// out is taken out of the list and the last put in its place, see Lamps, so that a lamp kept up from one frame to the next
        /// is now and then somewhere else. Until 2026-11-04 its owner then lit a new one, with a new seed, and the old went on
        /// beside it unrefreshed for 0.6 s: the smoke's light (see SmokeLamps) kept to the old, as strong to the last float, while
        /// the new took a slot of its own, and the fire lit its smoke twice over for half a second, every time any lamp ahead of
        /// it in the list went out. Found again, the lamp keeps its seed, its slot and its place on the ground.) (Owner nought is
        /// no owner's, a fire's patch of spilt fuel's: not looked for.)
        /// </summary>
        int OwnLamp(int at, int owner)
        {
            if (at >= 0 && at < lampCount && lamps[at].quiet && lamps[at].owner == owner) return at;
            if (owner != 0)
                for (int n = 0; n < lampCount; n++) if (lamps[n].quiet && lamps[n].owner == owner) return n;
            return -1;
        }

        void Lamps(float dt)
        {
            int brightest = -1;
            for (int n = lampCount - 1; n >= 0; n--)
            {
                ref Lamp l = ref lamps[n];
                l.age += dt + skip;
                if (l.age >= l.life) { lamps[n] = lamps[--lampCount]; continue; }
                // (each lamp its own pattern of flicker: by its place in the list, as it was, it jumped to another's whenever a lamp went out)
                float left = 1f - l.age / l.life, flicker = Mathf.PerlinNoise(time * 11f, l.seed);
                if (l.steady && !l.quiet && Settings.TestFireLight != 1f)
                {
                    // A fire burning on the ground puffs: its flame swells and gathers itself again, and its light with it, the more
                    // slowly the wider it is (about 1.5 / √D times a second, D its width in metres: once in two and a half seconds
                    // for fifteen metres, one and a half times a second for one); over that, the quick flicker of its tongues.
                    // (Until 0.8.0 only the quick flicker, the same for a candle as for a burning tank farm.)
                    float wide = Mathf.Max(0.5f, 1.25f * l.r), puff = Mathf.PerlinNoise(time * 2.5f / Mathf.Sqrt(wide), l.seed + 31.7f);
                    l.power = l.peak * Mathf.Min(1f, left * 2.8f) * (0.6f + 0.36f * puff + 0.14f * flicker);
                }
                else if (l.pulse > 0f) l.power = l.peak * NukePulse(l.age, l.pulse, left) * (0.94f + 0.06f * flicker);      // (a nuclear explosion's heat: see NukePulse)
                else l.power = l.steady ? l.peak * Mathf.Min(1f, left * 2.8f) * (0.75f + 0.25f * flicker) : l.peak * left * left * (0.88f + 0.12f * flicker);
                l.y += l.climb * dt;
                l.climb *= 1f / (1f + 0.25f * dt);
                if (l.vx != 0f || l.vy != 0f || l.vz != 0f)
                {
                    l.x += l.vx * dt; l.y += l.vy * dt; l.z += l.vz * dt;
                    float keeps = vacuum ? 1f : 1f / (1f + 3.5f * grip * dt);
                    l.vx *= keeps; l.vy *= keeps; l.vz *= keeps;
                    if (l.vx * l.vx + l.vy * l.vy + l.vz * l.vz < 0.01f) { l.vx = 0f; l.vy = 0f; l.vz = 0f; }
                    if (hasGround) { float floor = GroundAt(l.x, l.z) + 0.3f; if (l.y < floor) { l.y = floor; if (l.vy < 0f) l.vy = 0f; } }
                }
            }
            for (int n = 0; n < lampCount; n++) if (brightest < 0 || lamps[n].power > lamps[brightest].power) brightest = n;
            if (brightest >= 0)
            {
                // The colour of the firelight on the smoke: that of the strongest fire, as an amount of light.
                // (Gone over to in a third of a second or so, not in one frame: the strongest fire changes as their lights flicker, and
                // where two burn different fuels, by a pool of kerosene and a burning booster, the whole cloud's firelight changed its
                // hue at every change, until 2026-11-03. Taken at once where there was no fire's light here a moment ago, so that a
                // new fire does not begin in the colour of one long out. Settings.FireHueEases: nought, at once, as until then.)
                int at = (lamps[brightest].tint * 6 + 3) * 3;
                float ease = time - hueAt < 0.5f && Settings.FireHueEases > 0f ? 1f - Mathf.Exp(-dt / Settings.FireHueEases) : 1f;
                hueAt = time;
                fireR += (Flames[at] * Flames[at] - fireR) * ease; fireG += (Flames[at + 1] * Flames[at + 1] - fireG) * ease; fireB += (Flames[at + 2] * Flames[at + 2] - fireB) * ease;
            }
            // Real light on the ground and the wreck from the two strongest, and from no more than four in the whole scene.
            // (An engine's fire lights the smoke round it, here; the light it throws on the pad and the craft is not ours to
            // make: it has one of its own from whoever draws its flame, or none.)
            // Each light keeps to its fire while that burns and is not far outdone, and comes and goes by fading, never at once.
            // (Until 2026-10-28 the two were given to whichever two fires were strongest that frame: two fires a hundred metres
            // apart and about as strong took the lights from each other every second or so, the first drawn for every dot it
            // reaches and the second left to the game, and the ground under each went bright and dark by turns, the owner's
            // "the fire is flashing between light and dark". A light that must go to another fire now fades out where it is
            // first, and in again there.)
            for (int slot = 0; slot < lights.Length; slot++)
            {
                int kept = -1;
                if (lightFollows[slot] >= 0f)
                    for (int n = 0; n < lampCount; n++) if (lamps[n].seed == lightFollows[slot]) { kept = n; break; }
                if (kept >= 0 && (lamps[kept].quiet || !(lamps[kept].power > 0.08f))) kept = -1;
                // (the strongest fire the other light does not follow)
                float taken = lightFollows[slot == 0 ? 1 : 0];
                // (Strongest by what it lights, its power times how far it reaches, since 2026-11-10: by power alone until then,
                // and the bang of one small part, as strong for its moment as any fire, outdid a burning wreck's whole pool.
                // Settings.TestFireLight 2: by power alone, as until then.)
                bool byPower = Settings.TestFireLight == 2f;
                int best = -1;
                for (int n = 0; n < lampCount; n++)
                {
                    if (n == kept || lamps[n].quiet || !(lamps[n].power > 0.08f) || lamps[n].seed == taken) continue;
                    if (best < 0 || (byPower ? lamps[n].power > lamps[best].power : LampWorth(n) > LampWorth(best))) best = n;
                }
                // (it goes to another fire only when its own is out, or the other is more than half as strong again; and only once
                // it has faded out where it was. But a blast's flash, not a fire's steady light, takes it at once, whole: a flash is
                // over in less than the fading would take.
                // At once only where that cannot be seen as a jump, since 2026-11-10: where this light is dark; where the flash
                // is beside what the light is on (within a quarter of the nearer one's reach) and lights no less, as the tanks of
                // one rocket going up one after another are; or where the flash lights four times what this light shows now.
                // Until then any flash stronger by half took it from anything: in a crash filmed in rain on the release builds
                // the bang of a part beside the burning wreck took the light of the wreck's pool, 128 m of lit ground, for its
                // own 24 m, and a tank going up 60 m off took the fireball's: 31 to 46 % of the picture dark, or lit somewhere
                // else, in one frame, and back a second and a half later. A flash that does not get a light is still seen on
                // the smoke, and has the other light if that is free.)
                bool leave = kept < 0 || (best >= 0 && (byPower ? lamps[best].power > 1.6f * lamps[kept].power : LampWorth(best) > 1.6f * LampWorth(kept)));
                bool sudden = leave && best >= 0 && !lamps[best].steady;
                // (and only a flash in its first third of a second: an older one's light, come to late, fades in as a fire's does)
                if (sudden && !byPower && lamps[best].age > 0.33f) sudden = false;
                if (sudden && !byPower && kept >= 0 && lightLevel[slot] > 0f)
                {
                    float shown = lamps[kept].power * lightLevel[slot] * Mathf.Max(lightReach[slot], 1f), brings = LampWorth(best);
                    float dx = lamps[best].x - lamps[kept].x, dy = lamps[best].y - lamps[kept].y, dz = lamps[best].z - lamps[kept].z;
                    float near = 0.25f * Mathf.Min(LampReach(best), Mathf.Max(lightReach[slot], 1f));
                    sudden = brings > 4f * shown || (brings >= shown && dx * dx + dy * dy + dz * dz < near * near);
                }
                bool come = false;
                if (leave && (lightLevel[slot] <= 0f || sudden)) { lightFollows[slot] = best >= 0 ? lamps[best].seed : -1f; kept = best; leave = false; come = true; }
                bool wanted = Settings.Light && kept >= 0 && !leave;
                lightLevel[slot] = sudden && wanted ? 1f : Mathf.MoveTowards(lightLevel[slot], wanted ? 1f : 0f, dt / 0.3f);
                Light light = lights[slot];
                if (lightLevel[slot] <= 0f)
                {
                    if (light != null && light.enabled) { light.enabled = false; lightsOn = Mathf.Max(0, lightsOn - 1); }
                    continue;
                }
                if (light == null)
                {
                    var holder = new GameObject("Light") { layer = Recipe.Layer };
                    holder.transform.SetParent(t, false);
                    light = lights[slot] = holder.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.shadows = LightShadows.None;
                    // (everything but the insides of cockpits and the crew in them, the game's layers 16 and 20: those are drawn in a
                    // space of their own, which is not always where the craft is (a head 0.6 m from its pod's origin on the pad, as it
                    // should be, but 13 and 28 m off in a pod lying by its wreck, and up to 400 m off in a climb), and a lamp here casts
                    // no shadow, so a fire lit the crew through the walls, or wherever their cabin happened to be drawn; what comes in
                    // at the windows is the cockpit's own light. Through 0.9.0 it lit them as it lit everything: the crew's faces in
                    // their portraits lit orange from one side, on and off as the fires flickered, by a fire on the pad and in a pod
                    // lying beside its burning wreck, seen 2026-10-27)
                    light.cullingMask = ~((1 << 16) | (1 << 20));
                    light.enabled = false;
                }
                if (!light.enabled)
                {
                    if (lightsOn >= 4) { lightLevel[slot] = 0f; continue; }
                    light.enabled = true;
                    lightsOn++;
                }
                // (fading out after its fire has gone: where it was, as strong as it was)
                if (kept < 0) { light.intensity = lightFull[slot] * lightLevel[slot]; continue; }
                int which = kept;
                int at = (lamps[which].tint * 6 + 3) * 3;
                // (A nuclear fireball's light from near its top, not from its middle: the ball is hundreds of metres across and
                // what lights the land a kilometre off is the whole of its face and the lit air over it, while a light is a point;
                // at the middle of a ball on the ground it is a few metres up, and its light met flat ground a kilometre away at a
                // quarter of a degree and left it all but dark, however strong, until 2026-11-09.)
                light.transform.localPosition = new Vector3(lamps[which].x, lamps[which].y + (lamps[which].pulse > 0f ? 0.9f * lamps[which].r : 0f), lamps[which].z);
                light.color = new Color(Flames[at], Flames[at + 1], Flames[at + 2]);
                // (As bright beside what else lights the scene as a fire is: in the open by day what it adds near it is little beside
                // the sun's light; by night beside the space centre's floodlights it is many of them. The game's lights are not
                // reckoned in real amounts, and the eye (Natural Light's) opens to what it sees: so it is made stronger as the sun
                // goes, by its light here (after the weather's clouds). Until 0.8.0 it was as strong by night as by day, and a
                // burning pool lit next to nothing round it at night.)
                // (And the daylight is the sky's too: what the weather's clouds keep of the sun's light comes down from the whole
                // sky, about a third of it under an overcast (see Look). Reckoned by the sun's own alone until 2026-11-10, a fire
                // in rain by day was as strong as by night, and a burning wreck lit the grass bright yellow for a hundred metres.
                // Settings.TestFireLight 2: as until then.)
                float gain = FireGain(2.5f);
                lightFull[slot] = Mathf.Min(8f, lamps[which].power * 1.4f * gain);
                // (A nuclear fireball's light on the land: for its first seconds many times the sun's, on ground kilometres off.
                // Glasstone and Dolan's pulse again (Fig. 7.84), here as 2 (t/t_max)^2 / (1 + (t/t_max)^3.5) follows theirs: a
                // sixth of its most at five t_max, a sixteenth at ten, a fiftieth at twenty. The light above is held to what a
                // fire gives, where the land a kilometre from fifteen kilotons should be lit as by day and more for seconds: so
                // this light may be seven times a fire's strongest, and falls as the pulse does to the fireball's own glow.)
                if (lamps[which].pulse > 0f && lamps[which].age > 0.01f * lamps[which].pulse)
                {
                    float tau = lamps[which].age / lamps[which].pulse, t2 = tau * tau;
                    float pulse = 2f * t2 / (1f + t2 * t2 / Mathf.Sqrt(tau));
                    lightFull[slot] = Mathf.Min(60f, Mathf.Max(lightFull[slot], lamps[which].peak * 1.4f * gain * 24f * pulse));
                }
                light.intensity = lightFull[slot] * lightLevel[slot];
                // (How far it reaches follows its fire's size over half a second or so, not at once: a pool grows by steps, each
                // time another tank's fuel runs into it, and its light's reach with it, from some tens of metres to two hundred
                // and more; and a light's whole fall-off is by its reach, so that at each step all the ground between went
                // brighter in one frame, 31 to 48 % of the picture in a crash filmed in rain, 2026-11-10. At once where the light
                // has just come to this fire. Settings.TestFireLight 2: at once always, as until then.)
                float reach = LampReach(which);
                lightReach[slot] = come || lightReach[slot] <= 0f || Settings.TestFireLight == 2f ? reach : reach + (lightReach[slot] - reach) * Mathf.Exp(-dt / 0.5f);
                light.range = lightReach[slot];
#if DEV
                // (development build, Settings.TestFireLight 3: a line in the log whenever a light comes to another fire, or its
                // strength or its reach steps by a quarter in one frame: for finding what makes the lit ground jump)
                if (Settings.TestFireLight == 3f)
                {
                    float was = lightWas[slot], reachWas = lightWas[slot + 2], now = light.intensity;
                    if (come || Mathf.Abs(now - was) > 0.25f * Mathf.Max(was, 0.3f) || Mathf.Abs(light.range - reachWas) > 0.25f * Mathf.Max(reachWas, 10f))
                        Debug.Log("[VolumetricExplosions] light " + slot + " (frame " + Time.frameCount + ", " + time.ToString("F2") + " s): " + (come ? "COMES to" : "on") + " lamp " + lamps[which].seed.ToString("F1")
                            + (lamps[which].steady ? " steady" : " flash") + (lamps[which].quiet ? " quiet" : "") + ", power " + lamps[which].power.ToString("F2") + " of peak " + lamps[which].peak.ToString("F2")
                            + ", r " + lamps[which].r.ToString("F1") + ", age " + lamps[which].age.ToString("F2") + " of " + lamps[which].life.ToString("F1") + "; strength " + was.ToString("F2") + " -> " + now.ToString("F2")
                            + ", level " + lightLevel[slot].ToString("F2") + ", reach " + reachWas.ToString("F0") + " -> " + light.range.ToString("F0") + " m, at " + light.transform.localPosition.ToString("F0") + "; " + lampCount + " lamps");
                    lightWas[slot] = now; lightWas[slot + 2] = light.range;
                }
#endif
                // (both fires' light drawn for every dot it reaches, always: left to the game, at night beside the space centre's
                // floodlights it was made one of the cheap kind, worked out at the corners of what it lights, and on the great flat
                // pieces of the ground and the paving that is nothing to be seen; and the second, left to it until 2026-10-28,
                // went from one kind to the other as other lamps came and went. No more than four in the scene, as above.)
                light.renderMode = Settings.TestFireLight != 1f ? LightRenderMode.ForcePixel : LightRenderMode.Auto;
            }
        }

#if DEV
        /// <summary>(What this patch's lights on the scene are doing: on or off, how strong, how far they reach, where, of which kind; and its lamps.)</summary>
        public string LightsSaid()
        {
            var say = new System.Text.StringBuilder();
            for (int slot = 0; slot < lights.Length; slot++)
            {
                Light l = lights[slot];
                if (l == null) { say.Append("light ").Append(slot).Append(": none; "); continue; }
                say.Append("light ").Append(slot).Append(l.enabled ? " on" : " off").Append(", intensity ").Append(l.intensity.ToString("F2")).Append(", range ").Append(l.range.ToString("F0"))
                   .Append(", ").Append(l.renderMode).Append(", at ").Append(l.transform.localPosition.ToString("F1")).Append(", mask ").Append(l.cullingMask).Append("; ");
            }
            say.Append(lampCount).Append(" lamps:");
            for (int n = 0; n < lampCount; n++) say.Append(" [#").Append(n).Append(" seed ").Append(lamps[n].seed.ToString("F2")).Append(": ").Append(lamps[n].power.ToString("F2")).Append(" (unflickered ").Append(Unflickered(n).ToString("F2")).Append(") r ").Append(lamps[n].r.ToString("F1")).Append(lamps[n].quiet ? " quiet" : "").Append(lamps[n].steady ? " steady" : "").Append("]");
            // (and which of them light the smoke: see Site.SmokeLamps)
            say.Append(SlotsSaid());
            return say.ToString();
        }
#endif

        /// <summary>Spilled propellant goes on burning on the ground, and that is where the column of smoke comes from.</summary>
        void AddFire(Plan pl, Vector3 c, float R, float q)
        {
            bool asWas = Settings.TestBlaze == 1f;                                          // (for testing: as until 0.6.2)
            float wide = Mathf.Max(0.6f, R * 0.4f);
            int into = -1;
            if (!asWas)
            {
                // What is spilt where a pool is burning already runs into it: the two are one pool, as wide as both together,
                // that burns for as long as there is fuel in it for its width. (A rocket that comes down on its pad blows up
                // tank by tank, each within a few metres of the last. Each used to leave a pool of its own, up to eight of them
                // in the same place, each sending up as many bits of flame and smoke as if it were the only one: which was
                // bearable while none of them burned for more than half a minute.)
                for (int n = 0; n < fireCount && into < 0; n++)
                {
                    if (fires[n].patch) continue;
                    float dx = fires[n].x - c.x, dz = fires[n].z - c.z, reach = 0.8f * (fires[n].r + wide);
                    if (dx * dx + dz * dz < reach * reach) into = n;
                }
                // (and where there is no room for one more fire, a pool takes the place of the patch with the least left to burn)
                if (into < 0 && fireCount >= fires.Length)
                {
                    int least = -1;
                    for (int n = 0; n < fireCount; n++) if (fires[n].patch && (least < 0 || fires[n].left < fires[least].left)) least = n;
                    if (least >= 0) fires[least] = fires[--fireCount];
                }
            }
            if (into < 0 && fireCount >= fires.Length) return;
            Fire f;
            int lit = -1;                                                                   // (the light of the pool this runs into, if it still has one)
            if (into >= 0)
            {
                f = fires[into];
                for (int n = 0; n < lampCount; n++)
                    if (lamps[n].steady && !lamps[n].quiet && Mathf.Abs(lamps[n].x - f.x) < 0.01f && Mathf.Abs(lamps[n].z - f.z) < 0.01f) lit = n;
                float a = f.r * f.r, b = wide * wide, both = a + b;
                f.x = (f.x * a + c.x * b) / both; f.z = (f.z * a + c.z * b) / both;
                f.left = (f.left * a + pl.burn * b) / both;
                f.total = Mathf.Max(f.total, f.left);
                f.soot = (f.soot * a + pl.soot * b) / both; f.shade = (f.shade * a + pl.smokeShade * b) / both;
                if (b > a) f.tint = (byte)pl.tint;
                f.r = Mathf.Min(Mathf.Sqrt(both), 18f);
            }
            else f = new Fire { x = c.x, z = c.z, r = wide, left = pl.burn, total = pl.burn, soot = pl.soot, shade = pl.smokeShade, tint = (byte)pl.tint, smoky = 0.45f };
            f.y = GroundAt(f.x, f.z) + 0.2f;
            // (as many bits a second, and as big, as go with a blast whose pool is this wide: a pool is four tenths as wide as its blast)
            float blast = into >= 0 ? f.r / 0.4f : R;
            f.rate = q * Mathf.Clamp(18f + 9f * blast, 20f, 220f);
            f.scale = Mathf.Clamp(0.25f + 0.05f * blast, 0.3f, 1f);
            Stands(ref f);
            if (lit >= 0)
            {
                // (one pool, one light: it goes where the pool now is, and lasts as long as the pool now will, as a new pool's would)
                ref Lamp l = ref lamps[lit];
                l.x = f.x; l.y = f.y + Mathf.Max(f.r * 0.5f, 0.3f * f.tall); l.z = f.z; l.r = f.r * 1.6f; l.age = 0f; l.life = f.left; l.tint = f.tint;
                f.lamp = lit;
            }
            else f.lamp = AddLamp(f.x, f.y + Mathf.Max(f.r * 0.5f, 0.3f * f.tall), f.z, f.r * 1.6f, 2.2f, f.left, f.tint, true, 0f, 0f);
            if (into >= 0) fires[into] = f; else fires[fireCount++] = f;
            // What a blast spills does not all lie in one pool under it. Some of it is thrown out and burns where it falls: patches
            // of fire round about the place, most of them the way the wreck was going. They are what is seen of the fire at
            // first, and for most of the time it burns: the pool is in the middle of the blast's own smoke, whose foot stands on
            // it for a minute, and what shows of the pool from outside is the lowest few metres of its flames, when anything
            // does (until 0.6.2 there was the pool and nothing else: the fire a blast left was a glow in the foot of its smoke).
            // The patches stand at the smoke's edge, from just inside the fireball's rim to half as far out again, clear of it
            // within a few seconds, each with its own flames standing a few times its width. Each is a fire of its own, a
            // quarter to a half as wide as the pool, with less to burn and so out sooner; it makes little smoke of its own
            // (most of a fire's smoke is the pool's), sends up no bubbles of hot gas to stir the air as the pool does, and
            // lights the smoke round it but not the ground. One for a blast a few metres wide, three for a big one; and always
            // room left for the pool of the next blast here.
            //
            // (What they cost: a small fire under a tall column is drawn no finer than the grid, some six metres, however narrow
            // it is, so a patch fed in proportion to its width would be a faint smudge. Each is fed some three tenths of the
            // pool's bits instead, as big as the pool's: the three of them are half as many particles again as the pool has, a
            // thousand for a 4-tonne blast, a tenth more than the blast and its pool had without them. TestBlaze 2: without.)
            if (asWas || Settings.TestBlaze == 2f) return;
            // By day only, for now. A patch throws no light on the ground (a patch of air has two real lamps, and they are the
            // blast's and the pool's). By day that does not show. By night it does: seen on 2026-10-10, the patches were bright
            // fires standing on ground that stayed black beside them, glowing shapes and not fire, where the pool alone, its
            // light on the ground and on its smoke, looked right. So a blast in the dusk or the dark leaves its pool and no
            // patches, until the patches can light the ground round them. (Seen with the sun 16 degrees up and three hours
            // after it had set; then, the same night, either side of sunset: with the sun 2.9 and 1.1 degrees up the scene
            // is as good as dark already and the patches were the same glowing shapes, and 1.1 and 4 degrees down the pool
            // alone looked right. So the rule is not the horizon but ten degrees of sun, below which the day's light no
            // longer hides what the patches lack. TestBlaze 3: patches whatever the hour, for working on that.)
            if (sunL.y < 0.174f && Settings.TestBlaze != 3f) return;
            int patches = R < 3.5f ? 0 : R < 7f ? 1 : R < 13f ? 2 : 3;
            var flung = new Vector3(pl.going.x, 0f, pl.going.z);
            float carried = Mathf.Clamp01(flung.magnitude / 120f), first = Luck(0f, Mathf.PI * 2f);
            if (carried > 0.05f) flung.Normalize();
            for (int k = 0; k < patches && fireCount < fires.Length - 2; k++)
            {
                // (each in its own part of the round, so that they do not fall in a heap)
                float turn = first + (k + Luck(-0.3f, 0.3f)) * (Mathf.PI * 2f / patches);
                var way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                if (carried > 0.05f) way = (way + flung * (1.6f * carried)).normalized;
                float far = R * Luck(0.9f, 1.6f) * (1f + 0.8f * carried);
                Fire g = f;
                g.x = c.x + way.x * far; g.z = c.z + way.z * far;
                g.y = GroundAt(g.x, g.z) + 0.2f;
                g.r = Mathf.Max(0.5f, wide * Luck(0.25f, 0.45f));
                g.left = g.total = pl.burn * Luck(0.45f, 0.85f);
                // (no two quite alike: some burn harder than others)
                g.rate = q * Mathf.Clamp(0.3f * (18f + 9f * R), 14f, 66f) * Luck(0.7f, 1.15f);
                g.scale = Mathf.Clamp(0.25f + 0.05f * R, 0.3f, 1f);
                g.smoky = 0.15f;
                g.patch = true;
                g.due = Luck(0f, 1f); g.puff = 0f;
                Stands(ref g);
                // (its light is on the smoke round it and no more: the light thrown on the ground and the wreck is the pool's)
                g.lamp = AddLamp(g.x, g.y + Mathf.Max(g.r * 0.5f, 0.3f * g.tall), g.z, g.r * 1.6f, 1.2f, g.total, g.tint, true, 0f, 0f);
                lamps[g.lamp].quiet = true;
                fires[fireCount++] = g;
            }
        }

        /// <summary>
        /// How tall a fire's flames stand and how fast they rise, from how wide it is: a pool of kerosene burns some 1.5 MW to the
        /// square metre, its visible flame reaches 0.235 Q^(2/5) - 1.02 D on the whole (Q in kW, D its width in metres: Heskestad
        /// 1983), a few times its width for a small pool and one and a half times for a big one, and the gas in its flames goes up
        /// at about 1.9 Q^(1/5) metres a second (McCaffrey 1979), of which the flames' puffs here take a third, the rest being the
        /// turmoil the shader draws. (Until 2026-10-10 its flames rose at a couple of metres a second and cooled within half a
        /// second: a fire some eight metres across stood a metre or two high, a low warm glow on the ground.)
        /// </summary>
        static void Stands(ref Fire f)
        {
            float power = 1500f * Mathf.PI * f.r * f.r;
            f.tall = Mathf.Max(0.235f * Mathf.Pow(power, 0.4f) - 2.04f * f.r, 1.2f * f.r);
            f.lick = Mathf.Clamp(0.33f * 1.93f * Mathf.Pow(power, 0.2f), 1.5f, 9f);
        }

        void Fires(float dt)
        {
            float lasts = Mathf.Max(0.3f, Settings.Smoke) * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(air));
            for (int n = fireCount - 1; n >= 0; n--)
            {
                ref Fire f = ref fires[n];
                f.left -= dt + skip;
                if (f.left <= 0f) { fires[n] = fires[--fireCount]; continue; }
                float strength = Mathf.Min(1f, f.left / (0.4f * f.total));                  // it dies down at the end
                // A fire on the ground does not burn evenly: it breathes, sending its smoke up in puffs, faster for a small fire than a large one.
                float breath = Mathf.Sin(time * Mathf.PI * 1.5f / Mathf.Sqrt(Mathf.Max(0.5f, 2f * f.r)) + n * 1.7f);
                float puff = 0.55f + 0.9f * breath * breath;
                // (for the time skipped as well, which its smoke goes across as it is laid, see Skipped: to eight steps' worth, a fire's
                // column thinner only where the warp would have it all gone within a moment)
                f.due -= Mathf.Min(dt + skip, 8f * dt) * f.rate * strength * puff;
                // With each breath a bubble of hot gas goes up from it, turning itself inside out as it climbs and drawing the
                // air in behind it: these, one after another, are what carry the smoke up as a column, roll it into
                // billows on the way, and pull the smoke near by in towards the fire.
                f.puff -= dt;
                if (f.puff <= 0f && !vacuum && grip > 0.2f && !f.patch)
                {
                    f.puff = 0.667f * Mathf.Sqrt(Mathf.Max(0.5f, 2f * f.r)) * Luck(0.85f, 1.15f);
                    float lift = 0.34f * Mathf.Sqrt(gravity * 2f * f.r) * strength * Mathf.Min(1f, grip) * Luck(0.85f, 1.15f);
                    if (lift > 0.5f) AddThermal(f.x + Luck(-0.2f, 0.2f) * f.r, f.y + 0.8f * f.r, f.z + Luck(-0.2f, 0.2f) * f.r, 0.8f * f.r * Luck(0.85f, 1.15f), lift, f.y + f.r * Luck(9f, 16f), 0.5f);
                }
                while (f.due <= 0f)
                {
                    f.due += 1f;
                    int i = Add();
                    if (i < 0) break;
                    ref P o = ref p[i];
                    float turn = Luck(0f, Mathf.PI * 2f), out_ = f.r * Luck(0f, 1f) * Luck(0f, 1f);
                    o.x = f.x + Mathf.Cos(turn) * out_; o.z = f.z + Mathf.Sin(turn) * out_;
                    o.y = hasGround ? GroundAt(o.x, o.z) + 0.2f : f.y;                       // (the fire lies on the ground, whichever way that slopes)
                    o.r = f.scale * Luck(0.6f, 1.2f) * (0.6f + 0.4f * strength);
                    o.ky = Luck(1f, 3f);
                    o.kloss = 2f; o.drag = 3f;
                    o.heat = Luck(0.8f, 1.02f) * Settings.FireHeat;
                    o.cool = Luck(1.2f, 2.2f);
                    o.flame = 1f;
                    o.tint = f.tint;
                    // (it has some lift of its own, but it is mostly the bubbles of hot gas going up from the fire that carry it)
                    o.rise = Luck(2.5f, 5f) * Mathf.Sqrt(f.scale * 2f) * (0.7f + 0.45f * puff) * (vacuum || grip <= 0.2f ? 1f : 0.45f);
                    o.grow = 0.1f;
                    o.turb = 1.4f;
                    o.tile = Lumpy();
                    // Up at the speed of the fire's own gas, hot until it has risen as high as the fire's flames stand (see AddFire):
                    // the flame, and the smoke that comes of it where the flames end, at their tips, not at their foot.
                    bool tall = Settings.TestFire < 1f && !vacuum;
                    if (tall)
                    {
                        float lick = f.lick * Luck(0.7f, 1.1f) * (0.6f + 0.4f * strength);
                        o.ky = lick; o.kloss = 1.2f;
                        o.rise = 0.8f * lick;
                        o.cool = 1.2f * lick / Mathf.Max(f.tall * Settings.FireTall * (0.6f + 0.4f * strength), 0.5f) * Luck(0.85f, 1.2f);
                    }
                    if (Luck(0f, 1f) < f.smoky * Mathf.Lerp(0.5f, 1f, f.soot))
                    {
                        float later = o.r * 2.2f;
                        o.mass = Luck(1f, 2.4f) * Mathf.Max(0.15f, f.soot) * later * later;
                        o.life = Luck(10f, 26f) * lasts;
                        float tone = f.shade * Luck(0.8f, 1.4f);
                        o.ar = tone; o.ag = tone * 0.97f; o.ab = tone * 0.93f;
                    }
                    else if (tall)
                    {
                        // (flame only: bigger and thicker than the bits that become smoke, so that, spread up the height of the
                        // flames, it still burns as one fire: spread up it as thinly as before, the flames were patchy, and the
                        // fire's own smoke hid them)
                        o.r *= 1.4f;
                        o.flame = 1.8f;
                        o.life = 2.6f / o.cool;
                    }
                    else o.life = 4.2f / o.cool;
                    Born(i, true);
                }
                // (since 0.10.0) Embers carried up in its gas, a few a second off a small fire and a score off a big one: not off a
                // gas's clear flame, which has nothing solid in it to glow (see Ember). (At two-fifths of that, filmed by night, a
                // 4-tonne fire's were a few faint dots in its smoke.)
                if (Settings.Embers && !vacuum && grip > 0.2f && f.tint <= 1)
                {
                    f.ember -= dt * (1f + 3.2f * f.r) * strength * Mathf.Min(1.5f, Settings.Quality);
                    while (f.ember <= 0f) { f.ember += Luck(0.5f, 1.5f); Ember(ref f); }
                }
            }
        }

        /// <summary>
        /// (Since 0.10.0.) An ember off a fire: a glowing bit of what burns let go somewhere in its flames, carried up at the speed of its
        /// gas or a little more, drifting with the wind and fluttering, dimming and out within a few seconds (see Recipe.Embers). By
        /// night a big fire sends up a steady stream of them out of the foot of its smoke; by day they hardly show.
        /// </summary>
        void Ember(ref Fire f)
        {
            if (embers == null) embers = Recipe.Embers(t, grip);
            float turn = Luck(0f, Mathf.PI * 2f), out_ = f.r * 1.1f * Mathf.Sqrt(Luck(0f, 1f));
            var e = new ParticleSystem.EmitParams
            {
                position = new Vector3(f.x + Mathf.Cos(turn) * out_, f.y + Luck(0.15f, 0.7f) * Mathf.Max(f.tall, 1f), f.z + Mathf.Sin(turn) * out_),
                velocity = new Vector3(windX * wind10 + Luck(-1.5f, 1.5f), f.lick * Luck(0.9f, 2.2f), windZ * wind10 + Luck(-1.5f, 1.5f)),
                startLifetime = Luck(1.5f, 4.5f),
                startSize = Luck(0.07f, 0.16f) * Mathf.Clamp(0.6f + 0.1f * f.r, 0.7f, 1.6f),
                startColor = f.tint == 1 ? new Color32(255, 250, 235, 255) : new Color32(255, 255, 255, 255),
            };
            embers.Emit(e, 1);
        }

        /// <summary>Burning pieces thrown clear, each leaving a trail behind it.</summary>
        void Chunks(Plan pl, Vector3 c, Vector3 v0, float q, bool onGround)
        {
            int n = (int)(pl.chunks * Mathf.Min(1f, q));
            if (vacuum && pl.tint != 1) n = 0;                                              // only what carries its own oxidiser burns out here
            float g = Mathf.Max(0.5f, gravity), R = pl.radius;
            for (int k = 0; k < n && fragCount < frags.Length; k++)
            {
                Vector3 way = LuckSphere();
                // (away from the ground, as the ground lies; in the air, upward)
                float off = Vector3.Dot(way, blastUp);
                way += blastUp * (Mathf.Abs(off) * Luck(0.4f, 1f) + (onGround ? 0.25f : 0f) - off);
                way.Normalize();
                // (Thrown out of the fireball and well clear of it, at three to seven of its radii a second (up to 120 m/s), each
                // trailing a streak as thick as the fire's own lumps: the "octopus" of a big explosion in footage, burning pieces
                // arcing out with their smoke behind them. Thrown as high as one to three radii, as they first were, at about
                // twenty-five metres a second, and trailing half a metre, they never left the fireball, and were not seen at all.)
                // (Since 2026-11-16 no two alike: most go a little way and a few far, the far ones the small ones, and each trail
                // a third as thick as it was. All of them thrown three to seven radii a second and trailing smoke as thick as the
                // fire's lumps, a fuel blast from 220 m was a hand of ten dark fingers of one length and one thickness, each a sixth
                // of the fireball wide (the film of that day, day-base): filmed, a burning piece's trail is a thin line against
                // the fireball it left, and the pieces come down all over the place, near and far.)
                float far = Luck(0f, 1f), speed = Mathf.Min(120f, R * (Settings.TestTrail == 1f ? Luck(3f, 7f) : 2.2f + 5.5f * far * far) + 6f);
                float thick = Settings.TestTrail == 1f ? Mathf.Clamp(0.25f + 0.05f * R, 0.35f, 1.5f) * Luck(0.7f, 1.3f)
                                                      : Mathf.Clamp(0.16f + 0.018f * R, 0.2f, 0.6f) * Luck(0.6f, 1.5f) * Mathf.Lerp(1.25f, 0.7f, far);
                frags[fragCount++] = new Frag
                {
                    x = c.x, y = c.y + 0.3f, z = c.z, vx = v0.x * 0.7f + way.x * speed, vy = v0.y * 0.7f + way.y * speed, vz = v0.z * 0.7f + way.z * speed,
                    life = Mathf.Clamp(2f * speed / g + 1.5f, 3f, 14f), size = thick,
                    tint = (byte)pl.tint, white = pl.whiteTrails,
                    // (its trail begun only once it is out of the fireball: laid inside it, the trail's first puffs, cooling to
                    // smoke at once, were dark spots on the fire's face)
                    due = Mathf.Min(1.5f, 1.05f * R / Mathf.Max(speed, 1f)),
                };
            }
        }

        void Frags(float dt)
        {
            float every = 1f / (38f * Mathf.Clamp(Settings.Quality * Air.Room(), 0.15f, 1.5f));
            float lasts = Mathf.Max(0.3f, Settings.Smoke);
            for (int n = fragCount - 1; n >= 0; n--)
            {
                ref Frag f = ref frags[n];
                f.age += dt + skip;
                if (f.age >= f.life) { frags[n] = frags[--fragCount]; continue; }
                float x0 = f.x, y0 = f.y, z0 = f.z;
                if (!f.down)
                {
                    f.vy -= gravity * dt;
                    float speed = Mathf.Sqrt(f.vx * f.vx + f.vy * f.vy + f.vz * f.vz);
                    float keep = 1f / (1f + 0.012f * grip * speed * dt);
                    f.vx *= keep; f.vy *= keep; f.vz *= keep;
                    f.x += f.vx * dt; f.y += f.vy * dt; f.z += f.vz * dt;
                    if (hasGround && f.y < GroundAt(f.x, f.z) + 0.1f)
                    {
                        // It lands and burns out where it lies. (Since 0.8.0: throwing up a puff of what it strikes, as hard as it came
                        // down; burning for three to ten seconds, its smoke thinning as its fire dies, where it had burnt out in two to five;
                        // and out at once in water.)
                        float struck = Mathf.Sqrt(f.vx * f.vx + f.vy * f.vy + f.vz * f.vz);
                        f.y = GroundAt(f.x, f.z) + 0.1f;
                        if (Settings.TestRing != 1f) Strike(f.x, f.y, f.z, f.vx, f.vz, struck, f.size);
                        f.down = true; f.downAt = f.age;
                        f.vx = f.vy = f.vz = 0f;
                        f.life = groundWet ? f.age : Settings.TestRing == 1f ? Mathf.Min(f.life, f.age + Luck(1.5f, 5f)) : f.age + Luck(3f, 10f);
                    }
                }
                f.due -= dt;
                // (A piece in flight leaves its puffs by the way it has come, close enough together to run into a streak: at 38 a second,
                // as it was, one going thirty metres a second left a string of beads a metre apart. No more than 55 a second.)
                float laid = every, wide = 1f, shorter = 1f;
                if (!f.down && Settings.TestSoot < 1f)
                {
                    float speed = Mathf.Sqrt(f.vx * f.vx + f.vy * f.vy + f.vz * f.vz);
                    // (Since 2026-11-16 as many as it takes to lie edge to edge, up to 240 a second, each where the piece was when
                    // it fell due: up to 55 a second, all of a step's at the place the piece had got to by its end, a thin trail
                    // behind a fast piece was a string of beads. Since 2026-11-23 the air's room shortening the trail and widening
                    // its puffs before it lays them apart: see Laying. Settings.TestTrail 3: as from 2026-11-16 until then.)
                    if (Settings.TestTrail == 1f || Settings.TestTrail == 3f)
                        laid = 1f / (Mathf.Clamp(speed / (0.55f * f.size), 30f, Settings.TestTrail == 1f ? 55f : 240f) * Mathf.Clamp(Settings.Quality * Air.Room(), 0.15f, 1.5f));
                    else
                        laid = 1f / Laying(speed, 0.55f * f.size, 30f, 240f, out wide, out shorter);
                }
                for (int more = 0; f.due <= 0f; more++)
                {
                    float back = Settings.TestTrail == 1f || dt <= 0f ? 0f : Mathf.Clamp01(-f.due / dt);
                    f.due += f.down ? every * (2.5f + 0.6f * (f.age - f.downAt)) : laid;
                    if (more >= 12) { f.due = Mathf.Max(f.due, 0f); break; }
                    if (!Trail(f.x + (x0 - f.x) * back, f.y + (y0 - f.y) * back, f.z + (z0 - f.z) * back, f.vx, f.vy, f.vz, f.size, f.tint, f.white, lasts, wide, shorter)) break;
                    f.lit = true;
                }
                // (and the flame at its head, in every frame from its trail's first puff: see Head)
                if (f.lit && !f.down && Settings.TestSoot < 1f && Settings.TryX != 0f) Head(f.x, f.y, f.z, f.vx, f.vy, f.vz, f.size, f.tint);
            }
            TakeTrails(dt);                 // (and the trails other mods say are in it: see Trails)
        }

        /// <summary>
        /// (Since 0.8.0.) A piece coming down throws up what it strikes: a puff of the ground's dust off bare ground, a splash of spray off
        /// water, grit off paving, more and higher the harder it lands; off airless ground the dust flies out on its own paths and
        /// falls back, as the rovers' and landers' films show of anything striking the Moon.
        /// </summary>
        void Strike(float x, float y, float z, float vx, float vz, float struck, float size)
        {
            if (struck < 4f) return;
            int n = Mathf.Clamp((int)(struck * size * 0.25f * Mathf.Clamp(Settings.Quality * Air.Room(), 0.3f, 1.5f)), 1, 8);
            // (paving's grit a darker grey since 2026-11-16, 0.36 for 0.5: the space centre's lawns count as paving, and each piece that came down on them threw up a white puff)
            Color what = groundWet ? new Color(0.86f, 0.88f, 0.9f) : groundBare ? groundDust : Settings.TestTrail == 1f ? new Color(0.5f, 0.49f, 0.47f) : new Color(0.36f, 0.35f, 0.33f);
            for (int k = 0; k < n; k++)
            {
                int i = Add();
                if (i < 0) return;
                ref P o = ref p[i];
                float turn = Luck(0f, Mathf.PI * 2f), outward = struck * Luck(0.05f, 0.15f);
                o.x = x; o.y = y + 0.15f; o.z = z;
                float tone = Luck(0.85f, 1.1f);
                o.ar = what.r * tone; o.ag = what.g * tone; o.ab = what.b * tone;
                if (vacuum)
                {
                    float up = struck * Luck(0.1f, 0.35f);
                    o.vx = Mathf.Cos(turn) * outward * 2f; o.vy = up; o.vz = Mathf.Sin(turn) * outward * 2f;
                    o.flags = Ballistic | DiesOnGround;
                    o.r = 0.15f + 0.3f * size * Luck(0.6f, 1.2f);
                    o.grow = 0.1f * outward;
                    o.mass = Luck(0.15f, 0.45f) * o.r * o.r * 6f;
                    o.life = 20f;
                    o.tile = Specks();
                }
                else
                {
                    o.kx = Mathf.Cos(turn) * outward + vx * 0.1f; o.kz = Mathf.Sin(turn) * outward + vz * 0.1f; o.ky = struck * Luck(0.08f, 0.2f);
                    o.kloss = 3f; o.drag = 3f;
                    o.r = 0.2f + size * Luck(0.6f, 1.2f);
                    o.grow = groundWet ? 0.5f : 0.3f;
                    o.turb = 0.5f;
                    o.rise = groundWet ? -0.6f : -0.1f;
                    o.mass = Luck(0.4f, 0.9f) * o.r * o.r * 3f;
                    o.life = groundWet ? Luck(1f, 2.2f) : Luck(2f, 5f) * Mathf.Max(0.3f, Settings.Smoke);
                    o.fadeIn = 0.05f;
                    o.tile = groundWet ? Specks() : Luck(0f, 1f) < 0.5f ? Wispy() : Lumpy();
                    if (Settings.TestTrail != 1f) { o.kind = Loose; looseTill = Mathf.Max(looseTill, time + o.life + 0.5f); }
                }
                Born(i);
            }
        }

        /// <summary>
        /// One puff of the trail a burning thing leaves: flame that turns to smoke where it was. WIDE: so many times as wide and so
        /// much the fainter, as much smoke to the metre in fewer puffs; SHORTER: its life so much shorter (see Laying).
        /// </summary>
        bool Trail(float x, float y, float z, float vx, float vy, float vz, float size, byte tint, bool white, float lasts, float wide = 1f, float shorter = 1f)
        {
            int i = Add();
            if (i < 0) return false;
            ref P o = ref p[i];
            o.x = x + Luck(-0.1f, 0.1f); o.y = y + Luck(-0.1f, 0.1f); o.z = z + Luck(-0.1f, 0.1f);
            o.vx = vx * 0.12f + Luck(-0.5f, 0.5f); o.vy = vy * 0.12f + Luck(-0.5f, 0.5f); o.vz = vz * 0.12f + Luck(-0.5f, 0.5f);
            o.r = size * Luck(0.8f, 1.4f);
            o.heat = Luck(0.7f, 0.95f);
            o.cool = 3f;
            o.flame = 1f;
            o.tint = tint;
            o.tile = Luck(0f, 1f) < 0.3f ? Wispy() : Lumpy();
            if (vacuum)
            {
                o.flags = Ballistic;
                o.grow = 1.5f;
                o.life = 0.8f;
            }
            else if (Settings.TestSoot < 1f && vx * vx + vy * vy + vz * vz < 0.01f)
            {
                // A piece that has come down and burns where it lies: its smoke goes up as a plume, a thin wisp leaning on the wind,
                // narrow at the fire and widening as it climbs (see Smoulder). (It was a puff rising at 0.6 m/s every sixth of a
                // second: they gathered into a black ball sitting over the piece.)
                o.flame = 0.6f;
                o.drag = 4f; o.kloss = 2f;
                o.ky = Luck(0.8f, 1.6f);
                o.r = size * Luck(0.55f, 0.9f);
                o.grow = 0.15f;
                o.turb = Luck(0.8f, 1.4f);
                o.rise = Luck(2.2f, 3.2f);
                o.heat = Luck(0.42f, 0.55f);
                o.cool = Luck(1.4f, 2f);
                o.mass = Luck(0.6f, 1.3f) * o.r * o.r * 2.2f;
                o.life = Luck(3f, 6f) * lasts;
                o.fadeIn = 0.15f;
                float tone = white ? Luck(0.45f, 0.7f) : Luck(0.03f, 0.07f);
                o.ar = tone; o.ag = tone; o.ab = tone;
            }
            else
            {
                o.drag = 5f; o.kloss = 4f;
                o.grow = 0.06f;
                o.turb = 0.8f;
                o.rise = 0.6f;
                o.mass = Luck(0.6f, 1.3f) * o.r * o.r * 4f;
                o.life = Luck(2.5f, 6f) * lasts;
                float tone = white ? Luck(0.45f, 0.7f) : Luck(0.03f, 0.07f);
                o.ar = tone; o.ag = tone; o.ab = tone;
                if (Settings.TestSoot < 1f)
                {
                    // A burning piece trails flame first and smoke further back: its trail stays fire for the first half second
                    // or so, by which time the piece is out of the fireball it was thrown from. (It went dark within a fifth of a
                    // second, still inside the fire: each piece's trail was a string of black beads on the fireball, which was the
                    // most of the "blobs" on a fireball in its first second.) Thinner, as so many more puffs make it.
                    o.r = size * Luck(0.7f, 1.1f);
                    o.heat = Luck(0.85f, 1f);
                    o.cool = Luck(1.3f, 1.8f);
                    o.mass = Luck(0.6f, 1.3f) * o.r * o.r * 2.2f;
                    // (Since 2026-11-19 the flame is a few of the piece's own sizes long, by how fast it goes, and the rest of its
                    // trail smoke: in footage of big explosions and in NASA's photographs of Antares in 2014 a burning piece is a
                    // small bright head with its smoke behind it, and in NASA's of Challenger in 1986 a line of smoke with fire
                    // at its end. Fire for some 0.8 s, as until then, a piece falling at thirty metres a second trailed a pale
                    // streak of flame twenty metres long. (The swarm of round balls of fire over a crash on the runway that was
                    // first laid to these trails that day was the blasts' fireballs, flung by speeds the game's physics gave
                    // dying parts: see Records.Pace.) TryX: so many sizes; 0 as until then.)
                    // (The flame at the head itself is a puff of its own, laid in every frame however few the trail's are: see Head.)
                    float flameLong = Settings.TryX >= 0f ? Settings.TryX : 3f;
                    if (flameLong > 0f)
                    {
                        float speed = Mathf.Sqrt(vx * vx + vy * vy + vz * vz);
                        o.cool = Luck(0.9f, 1.2f) * 1.1f / Mathf.Clamp(flameLong * size / Mathf.Max(speed, 1f), 0.04f, 0.4f);
                    }
                }
            }
            // (its mass went as its radius squared: widened, as much smoke over more of the way, so as wide and the thinner)
            o.r *= wide; o.mass *= wide; o.life *= shorter;
            // (drawn by itself, off the grid: see Loose. Not where there is no air: there it flies on with the rest.)
            if (!vacuum && Settings.TestTrail != 1f) { o.kind = Loose; looseTill = Mathf.Max(looseTill, time + o.life + 0.5f); }
            Born(i);
            return true;
        }

        /// <summary>
        /// (Since 2026-11-19.) The flame at the head of a burning thing that flies: a puff of flame alone where it is, laid in every frame
        /// and gone in a tenth of a second, carried on a little with it and left behind. Its trail's puffs are laid so many to the metre,
        /// and fewer where the air is full; with each puff's flame as short as a piece's own is (see Trail), a piece whose trail was
        /// thinned showed its fire only now and then. Drawn by itself, as its trail is (see Loose).
        /// </summary>
        internal bool Head(float x, float y, float z, float vx, float vy, float vz, float size, byte tint)
        {
            int i = Add();
            if (i < 0) return false;
            ref P o = ref p[i];
            o.x = x; o.y = y; o.z = z;
            o.vx = vx; o.vy = vy; o.vz = vz;
            o.drag = 5f; o.kloss = 4f; o.turb = 0.5f; o.rise = 0.6f;
            o.r = size * Luck(0.9f, 1.3f);
            o.heat = Luck(0.8f, 1f);
            o.cool = 3f;
            o.flame = 1f;
            o.tint = tint;
            o.life = Luck(0.08f, 0.14f);
            o.tile = Luck(0f, 1f) < 0.5f ? Wispy() : Lumpy();
            if (vacuum) o.flags = Ballistic;
            else { o.kind = Loose; looseTill = Mathf.Max(looseTill, time + o.life + 0.5f); }
            Born(i);
            return true;
        }

        /// <summary>The glare of the fires, and the burning pieces themselves: a handful of soft lights drawn behind and in front of the cloud.</summary>
        void Glows()
        {
            int n = 0;
            // (The glare is the light a fire throws into the air round it, and what the eye's own lens spreads round a light far
            // brighter than what is round it: at night and at dusk, a fire's. By day a fire is hardly brighter than the sunlit
            // ground and smoke round it, and no glare is seen. At its full strength by day, as it was, every fire stood in a soft
            // yellow ball of its own light, and where that ball met the ground each burning pool was a smooth glowing pillow:
            // "a glowing volumetric orb ... doesn't really look like fire" (the owner, 2026-10-17).)
            float glare = Settings.TestGlare == 1f ? 1f : Mathf.Lerp(1f, 0.12f, daylight);
            // (A nuclear fireball is the one fire that outshines the day: for its first seconds it is brighter than the sun's disc,
            // and in every film of one by day the air round it glows for several fireballs' widths. So its glare is kept at four fifths
            // by day, and is wider. Told by its flash's length, which only a nuclear explosion's lamp has: see BeginNuke.)
            float glareNuke = Settings.TestGlare == 1f ? 1f : Mathf.Lerp(1f, 0.8f, daylight);
            for (int k = 0; k < lampCount && n < glows.Length; k++)
            {
                if (lamps[k].quiet) continue;
                bool nuclear = lamps[k].flashFor > 0f;
                int at = (lamps[k].tint * 6 + 3) * 3;
                float v = Mathf.Min(1f, lamps[k].power * 0.3f) * 255f * (nuclear ? glareNuke : glare);
                glows[n++] = Glow(lamps[k].x, lamps[k].y, lamps[k].z, lamps[k].r * (nuclear ? 8f : 3.6f), Flames[at] * v, Flames[at + 1] * v, Flames[at + 2] * v);
            }
            glowBack.SetParticles(glows, n);

            n = 0;
            for (int k = 0; k < lampCount && n < glows.Length; k++)
            {
                float fl = lamps[k].flashFor > 0f ? lamps[k].flashFor : 0.16f;      // (a nuclear explosion's flash lasts longer: see BeginNuke)
                if (lamps[k].flash <= 0f || lamps[k].age > fl) continue;
                float s = lamps[k].age / fl, v = (1f - s) * (1f - s) * 255f;
                glows[n++] = Glow(lamps[k].x, lamps[k].y, lamps[k].z, lamps[k].flash * (0.55f + 0.6f * s), v, v * 0.95f, v * 0.85f);
                // A nuclear explosion's flash (2026-11-09). Its bloom is not dimmed by the smoke in front of it (marked 2 for
                // SeeFlashes): what is in front of it is its own fireball, which is what shines. And it whites out the picture of
                // whoever looks at it from near: a camera's film of one is plain white for its first frames, the fireball coming out
                // of the white as it dims. Three sprites more, one over another since one adds no more than the glow's own
                // brightness, marked 3: SeeFlashes sets them just in front of the camera on the line to the flash, where no ground
                // between hides them, wide enough to fill the picture. At their full strength within three widths of the flash,
                // less as the distance beyond.
                if (lamps[k].flashFor > 0f)
                {
                    glows[n - 1].randomSeed = 2;
                    float ax = camL.x - lamps[k].x, ay = camL.y - lamps[k].y, az = camL.z - lamps[k].z;
                    float white = v * Mathf.Min(1f, 3f * lamps[k].flash / Mathf.Max(Mathf.Sqrt(ax * ax + ay * ay + az * az), 1f));
                    for (int more = 0; more < 3 && white > 2f && n < glows.Length; more++)
                    {
                        glows[n] = Glow(lamps[k].x, lamps[k].y, lamps[k].z, 1f, white, white * 0.97f, white * 0.92f);
                        glows[n++].randomSeed = 3;
                    }
                }
            }
            glowFront.SetParticles(glows, n);
            // (kept as they are, to be dimmed by the smoke in front of each just before the frame is drawn: see SeeFlashes)
            Array.Copy(glows, flashes, n);
            flashCount = n;
        }

        /// <summary>
        /// A blast's flash is drawn after all the smoke (it is the first thing seen of a blast, before there is any smoke),
        /// so nothing used to hide it: in a crash, where one thing goes up after another, each later flash glared through
        /// the black cloud of the earlier ones standing in front of it (the user saw "flashes showing above the smoke").
        /// Now each flash is dimmed by as much smoke and flame as lies on the straight line from the camera to it, in
        /// every patch of air: walked through the grids the shader draws from (see Optical). A flash in the open, or in
        /// front of the smoke, is as bright as ever; one behind a thick cloud is gone. Once a frame, when every patch has
        /// been put where it is drawn (Air.BeforeDrawing).
        /// </summary>
        internal void SeeFlashes(Vector3 eye, List<Site> all)
        {
            flashWhite = false;
            if (flashCount == 0 || glowFront == null || Settings.TestFlash == 1f) return;
            float least = 1f;
            Vector3 eyeL = t.InverseTransformPoint(eye);
            for (int i = 0; i < flashCount; i++)
            {
                ParticleSystem.Particle p = flashes[i];
                // (a nuclear explosion's: its bloom as it is, and its whiteout set just in front of the camera; see Glows)
                if (p.randomSeed == 3)
                {
                    Vector3 to = p.position - eyeL;
                    float far = to.magnitude, d = Mathf.Min(4f, 0.5f * far);
                    if (far > 0.01f) { p.position = eyeL + to * (d / far); p.startSize = 6f * d; }
                    flashWhite = true;
                    flashesSeen[i] = p;
                    continue;
                }
                // (The bloom is as wide as many fireballs, and set at the flash the ground cut it: bright above a straight line
                // across the picture where its sprite went into the ground, dim below. Set near the camera, as much smaller, it
                // is as wide in the picture and nothing cuts it.)
                if (p.randomSeed == 2)
                {
                    Vector3 to = p.position - eyeL;
                    float far = to.magnitude;
                    if (far > 8f) { p.position = eyeL + to * (8f / far); p.startSize *= 8f / far; }
                    if (p.startColor.r > 12) flashWhite = true;
                    flashesSeen[i] = p;
                    continue;
                }
                Vector3 at = t.TransformPoint(p.position);
                float deep = 0f;
                for (int k = 0; k < all.Count; k++) deep += all[k].Optical(eye, at);
                float seen = Mathf.Exp(-deep);
                least = Mathf.Min(least, seen);
                Color32 c = p.startColor;
                p.startColor = new Color32((byte)(c.r * seen + 0.5f), (byte)(c.g * seen + 0.5f), (byte)(c.b * seen + 0.5f), c.a);
                flashesSeen[i] = p;
            }
            glowFront.SetParticles(flashesSeen, flashCount);
            if (Settings.TestFlash == 2f && Time.time - flashSaid > 1f)
            {
                flashSaid = Time.time;
                Addon.Log("flashes: " + flashCount + ", the most hidden let through " + least.ToString("F3"));
            }
        }

        float flashSaid = -10f;

        /// <summary>
        /// A nuclear explosion's flash is whitening the whole picture this frame (its whiteout, or its bloom while more than a
        /// twentieth of full): see Air.Forget.
        /// </summary>
        internal bool flashWhite;

        /// <summary>
        /// How much this patch's smoke and flame block on the straight line between two places in the scene, as an optical
        /// depth (what each metre of it blocks, added up over the metres): read from the grid last handed to the shader
        /// (what it hides per metre, the same numbers the volume is drawn from, without the shader's fine detail), where
        /// its box is now. Nothing if the line misses the box.
        /// </summary>
        internal float Optical(Vector3 from, Vector3 to)
        {
            if (box == null || boxRenderer == null || !boxRenderer.enabled) return 0f;
            Transform b = box.transform;
            Vector3 a = b.InverseTransformPoint(from), d = b.InverseTransformPoint(to) - a;
            // (where the line is inside the box, which is -0.5 to 0.5 each way in its own units)
            float t0 = 0f, t1 = 1f;
            for (int axis = 0; axis < 3; axis++)
            {
                float o = a[axis], dd = d[axis];
                if (Mathf.Abs(dd) < 1e-7f) { if (o < -0.5f || o > 0.5f) return 0f; continue; }
                float ta = (-0.5f - o) / dd, tb = (0.5f - o) / dd;
                if (ta > tb) { float swap = ta; ta = tb; tb = swap; }
                if (ta > t0) t0 = ta;
                if (tb < t1) t1 = tb;
                if (t0 >= t1) return 0f;
            }
            const int Steps = 48;
            float metres = Vector3.Distance(from, to) * (t1 - t0) / Steps, sum = 0f;
            const float SmokeUnit = Thickest / 65535f, FlameUnit = ThickestFlame / 65535f;
            for (int n = 0; n < Steps; n++)
            {
                Vector3 q = a + d * (t0 + (t1 - t0) * (n + 0.5f) / Steps);
                int i = Mathf.Clamp((int)((q.x + 0.5f) * G), 0, G - 1), j = Mathf.Clamp((int)((q.y + 0.5f) * G), 0, G - 1), k = Mathf.Clamp((int)((q.z + 0.5f) * G), 0, G - 1);
                Color32 cell = cellsB[i + G * (j + G * k)];
                sum += ((cell.r << 8) | cell.g) * SmokeUnit + ((cell.b << 8) | cell.a) * FlameUnit;
            }
            return sum * metres;
        }

        static ParticleSystem.Particle Glow(float x, float y, float z, float size, float r, float g, float b) => new ParticleSystem.Particle
        {
            position = new Vector3(x, y, z), startSize = size, startLifetime = 1000f, remainingLifetime = 999f, randomSeed = 1,
            startColor = new Color32((byte)Mathf.Clamp(r, 0f, 255f), (byte)Mathf.Clamp(g, 0f, 255f), (byte)Mathf.Clamp(b, 0f, 255f), 255),
        };

        // ================================================================== ships in the smoke

        /// <summary>
        /// Find the ships (and kerbals, and wreckage) in or near the cloud. Their hulls are taken as spheres
        /// that the air has to go round, and their running engines as jets that blow it away.
        /// </summary>
        void Wash()
        {
            ballCount = jetCount = bodyCount = 0;
            if (!Settings.Push || count == 0 || vacuum || space) return;
            bool wakes = Settings.Predict || Settings.Wakes || Settings.Vortices;
            float mx = (bx0 + bx1) * 0.5f, my = (by0 + by1) * 0.5f, mz = (bz0 + bz1) * 0.5f;
            float reach = 0.5f * Mathf.Sqrt((bx1 - bx0) * (bx1 - bx0) + (by1 - by0) * (by1 - by0) + (bz1 - bz0) * (bz1 - bz0)) + 12f;
            List<Vessel> loaded = FlightGlobals.VesselsLoaded;
            for (int n = 0; n < loaded.Count; n++)
            {
                Vessel v = loaded[n];
                if (v == null || !v.loaded || v.packed || v.parts == null) continue;
                Vector3 at = frame.ToLocal(v.CoMD);
                float size = 4f + 2.2f * Mathf.Pow(v.parts.Count, 0.34f);
                float dx = at.x - mx, dy = at.y - my, dz = at.z - mz, far = reach + size + 60f;
                if (dx * dx + dy * dy + dz * dz > far * far) continue;
                Vector3 going = frame.DirToLocal(v.srf_velocity);
                float speed = going.magnitude;
                bool moving = speed > 0.4f && dx * dx + dy * dy + dz * dz < (reach + size) * (reach + size);
                // (and the craft as a whole, for its wake, from as far off as it will come in the time it is looked ahead for: see Wakes.cs)
                float coming = reach + size + speed * LookAheadFor;
                if (wakes && speed > 2f && dx * dx + dy * dy + dz * dz < coming * coming) Craft(v, at, going, speed);
                int every = Mathf.Max(1, v.parts.Count / 24);
                float wider = Mathf.Pow(every, 0.33f);
                for (int k = 0; k < v.parts.Count; k++)
                {
                    Part part = v.parts[k];
                    if (part == null) continue;
                    if (jetCount < jets.Length)
                        for (int m = 0; m < part.Modules.Count; m++)
                        {
                            if (!(part.Modules[m] is ModuleEngines engine) || !engine.EngineIgnited || engine.finalThrust < 1f || engine.thrustTransforms == null) continue;
                            int nozzles = Mathf.Max(1, engine.thrustTransforms.Count);
                            float each = engine.finalThrust / nozzles;
                            for (int z = 0; z < engine.thrustTransforms.Count && jetCount < jets.Length; z++)
                            {
                                Transform nozzle = engine.thrustTransforms[z];
                                if (nozzle == null) continue;
                                Vector3 from = frame.ToLocal(nozzle.position), along = frame.DirToLocal(nozzle.forward);
                                float r = Mathf.Clamp(0.25f + 0.035f * Mathf.Sqrt(each), 0.3f, 2.5f);
                                jets[jetCount++] = new Jet { x = from.x, y = from.y, z = from.z, dx = along.x, dy = along.y, dz = along.z, r = r, speed = Mathf.Clamp(18f + 6f * Mathf.Sqrt(each), 20f, 140f), length = 25f + 60f * r };
                            }
                        }
                    if (!moving || k % every != 0 || ballCount >= balls.Length) continue;
                    Vector3 where = frame.ToLocal(part.transform.position), box = part.prefabSize;
                    float radius = box.sqrMagnitude < 1e-4f ? 0.6f : Mathf.Clamp(Mathf.Max(box.x, Mathf.Max(box.y, box.z)) * 0.5f, 0.3f, 3.5f);
                    balls[ballCount++] = new Ball { x = where.x, y = where.y, z = where.z, vx = going.x, vy = going.y, vz = going.z, r = radius * wider, speed = speed };
                }
            }
            TakeMovers();                   // (and what other mods say is moving through the air: see Movers)
        }
    }
}
