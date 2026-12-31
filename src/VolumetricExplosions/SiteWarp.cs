using System;
using UnityEngine;

namespace VolumetricExplosions
{
    /// <summary>
    /// Time warp (since 2026-11-30, not released yet: ksp-volumetric-explosions issue 6, "smoke seems to be unaffected by
    /// timewarp"). On rails the game's clock runs at the warp's rate and Unity's runs on as ever, and all that is in the air
    /// went by Unity's: a fuel blast's smoke, warped through three hours of the game's time, still had 10,938 of its 11,209
    /// particles at the end of them, and all four of its fires (tools/dev/scratch-2026-11-30-pc/warpsmoke.py). (Physics warp
    /// is another matter: it runs Unity's own clock faster, so the air always kept up with it.)
    ///
    /// Now it goes by the game's clock. Of what a frame is worth by that, each patch of air steps up to StepMost, as it does
    /// on a machine too slow for more frames: at fivefold warp that is all of it from 25 frames a second up, at tenfold from
    /// 50 up, and the smoke does all it ever does, only faster. What is over it skips: each thing is taken across the whole
    /// of that in one sum, the same for a second as for a day, so that no rate of warp costs more than another. Smoke goes
    /// with the wind at its height, climbs on ever slower, spreads, cools, and ends when it would have; a fire burns down, and
    /// lays the smoke of the time skipped all the way along its column, not in one clump; bubbles of hot gas climb and tire;
    /// lights, burning pieces and scorch marks grow older; a nuclear explosion's cloud climbs and grows as a whole. What a
    /// skip leaves out is the churning, the eddies' and the bubbles' turning over, which goes on in what is stepped.
    /// </summary>
    static class Warp
    {
        /// <summary>How many seconds of the game's time go by for each of Unity's: 1 but on rails.</summary>
        public static float Rate = 1f;

        /// <summary>How much of the game's time a patch of air steps in one frame at the most, seconds (what is over it skips).</summary>
        public const float StepMost = 0.2f;

        /// <summary>(The air's, once a frame.) How fast the game's clock runs now. Settings.TestWarp 1: as Unity's, as until 2026-11-30.</summary>
        public static void Look() => Rate = Settings.TestWarp != 1f && TimeWarp.WarpMode == TimeWarp.Modes.HIGH ? Mathf.Max(1f, TimeWarp.CurrentRate) : 1f;
    }

    public sealed partial class Site
    {
        // How much of the game's time this step skips, seconds: nought but on rails, and nought there too while a step holds all
        // of a frame's time (see Warp). And the same for the mover, on its threads.
        float skip, stepSkip;
        // A nuclear explosion's cap over what is skipped, for what is in it and under it: its middle and its foot before and after, and how much wider and taller it is.
        Vector3 capWas, capNow;
        float capWider = 1f, capTaller = 1f, capFootWas, capFootNow;

        /// <summary>How long a step this patch takes in a frame so long by Unity's clock. What the game's clock has gone besides is put in "skip".</summary>
        float Stepped(float dt)
        {
            skip = 0f;
            if (Warp.Rate <= 1f || dt <= 0f || Settings.TestFreeze >= 0.5f) return dt;
            float gone = dt * Warp.Rate, step = Mathf.Max(dt, Mathf.Min(gone, Warp.StepMost));
            skip = gone - step;
            return step;
        }

        /// <summary>The wind where a bit of smoke is, its gusts left out: as the mover has it.</summary>
        void WindAt(float y, float height, bool ground, out float east, out float north)
        {
            float w = wind10 * AloftFrom(aloft, height);
            east = windX * w; north = windZ * w;
            HeightWinds hw = heights;
            if (hw == null || ground && height <= 300f) return;
            float at = (y + HeightSpan) * (1f / HeightStep);
            int k = at <= 0f ? 0 : at >= hw.e.Length - 1 ? hw.e.Length - 2 : (int)at;
            float f = at - k, much = 1f;
            f = f < 0f ? 0f : f > 1f ? 1f : f;
            if (ground)
            {
                much = (height - 300f) * 0.005f;
                much = much > 1f ? 1f : much * much * (3f - 2f * much);
            }
            east += (hw.e[k] + (hw.e[k + 1] - hw.e[k]) * f - east) * much;
            north += (hw.n[k] + (hw.n[k + 1] - hw.n[k]) * f - north) * much;
        }

        /// <summary>
        /// (The mover's, on its threads, before a bit's own step.) One bit of smoke or fire across the time this step skips: false
        /// where it has ended within it. The laws are the mover's own, each summed over the whole of the time. (Where the bit
        /// "was", which says what billows it carries, goes on with the smoke as a whole, as in any step: see the mover's "along".)
        /// </summary>
        bool Skipped(ref P q, float s, float rMost)
        {
            // (A bit laid in this very step stands for all that would have been laid in the time skipped: each skips its own part
            // of it, by its seed, so that a fire's smoke lies all the way along its column and not in one clump a frame.)
            if (q.age == 0f) s *= ((q.seed >> 9) & 1023) * (1f / 1023f);
            bool waits = q.age < 0f;
            q.age += s;
            if (waits) return true;                                         // (for the engine it was laid ahead of: see GridLate)
            if (q.age >= q.life) return false;
            if ((q.flags & HandedOn) != 0)
            {
                float left = -q.fadeIn - q.age;
                if (left <= 0f) return false;
                q.mass *= left / (left + s);
            }
            float x = q.x, y = q.y, z = q.z, pushed = 0f;
            bool falls = (q.flags & Ballistic) != 0;
            if (falls)
            {
                // Thrown clear, or in a vacuum: on along its own path.
                float keep = grip > 0f ? 1f / (1f + 0.35f * grip * s) : 1f, far = 2f * keep / (1f + keep) * s, g = riding ? 0f : gravity;
                x += (q.vx + q.kx) * far; y += (q.vy + q.ky - 0.5f * g * far) * far; z += (q.vz + q.kz) * far;
                q.vx *= keep; q.vy = q.vy * keep - g * far; q.vz *= keep;
                q.r += q.grow * s;
            }
            else if (nuke != null && nukeRole == NukeCap && q.tint == 1)
            {
                // In a nuclear explosion's cap: with the cap, as that climbs, drifts and grows (its size goes by the cap's: see NukeCapStep).
                x = capNow.x + (x - capWas.x) * capWider; y = capNow.y + (y - capWas.y) * capTaller; z = capNow.z + (z - capWas.z) * capWider;
            }
            else
            {
                float hold = grip < 0.55f ? 0.55f : grip;
                // ---- what is left of a blast's push, or a jet's
                float u2 = q.kx * q.kx + q.ky * q.ky + q.kz * q.kz;
                if (u2 > 4e-6f)
                {
                    bool slowsAsJet = (q.flags & JetGas) != 0 || q.kind == Sheet;
                    float keep = slowsAsJet ? 1f / Root(1f + 2f * q.kloss * u2 * hold * s) : 1f / (1f + q.kloss * hold * s);
                    float far = 2f * keep / (1f + keep) * s;
                    pushed = (q.flags & Exhausted) != 0 ? Root(u2) : (q.kx < 0f ? -q.kx : q.kx) + (q.ky < 0f ? -q.ky : q.ky) + (q.kz < 0f ? -q.kz : q.kz);
                    if (!riding) { x += q.kx * far; y += q.ky * far; z += q.kz * far; }
                    q.r += (0.02f + q.swell) * pushed * far;
                    q.kx *= keep; q.ky *= keep; q.kz *= keep;
                    if ((q.flags & JetGas) != 0) q.flame /= Root(keep);
                }
                if (!riding)
                {
                    // ---- with the wind, and up as it was going, or by its own warmth if that is more: half as fast after eight seconds
                    // (what settles goes on settling)
                    bool ground = hasGround;
                    float height = ground ? y - GroundAt(x, z) : 10f;
                    WindAt(y, height, ground, out float east, out float north);
                    x += east * s; z += north * s;
                    if (nuke != null && nukeRole == NukeStem)
                    {
                        // (the column under a nuclear explosion's cap is drawn out as the cap climbs; and what is within three of its
                        // widths of its middle, which leans from its foot to the cap, goes outwards as much as the cap grows wider: the
                        // mover's own law for it, over the whole of the time)
                        float span = capFootWas - nuke.foot.y, up = span > 1f ? (y - nuke.foot.y) / span : 0f, wide = nuke.StemWide;
                        up = up < 0f ? 0f : up > 1f ? 1f : up;
                        float sx = q.x - (nuke.foot.x + (capWas.x - nuke.foot.x) * up), sz = q.z - (nuke.foot.z + (capWas.z - nuke.foot.z) * up);
                        if (sx * sx + sz * sz < 9f * wide * wide) { x += sx * (capWider - 1f); z += sz * (capWider - 1f); }
                        y += (capFootNow - capFootWas) * up;
                    }
                    else
                    {
                        float own = q.rise > 0f ? q.rise * (0.3f + q.heat) : q.rise, climb = q.vy > own ? q.vy : own;
                        y += climb > 0f ? climb * s / (1f + 0.125f * s) : climb * s;
                    }
                }
                // ---- it spreads by mixing with the air, its stirring dying away to the air's own; and its warmth goes (the mover sees to
                // those two in every fourth frame, so they go at a quarter of the rates there)
                float wide2 = q.r * q.r + 2f * q.grow * s, over = q.turb > calm ? q.turb - calm : 0f;
                if (q.grow > 0f) q.r = Root(wide2);
                q.r += 0.012f * (calm * s + over * s / (1f + 0.125f * s));
                q.turb = calm + over / (1f + 0.25f * s);
                if (q.rise > 0f) q.rise /= 1f + 0.25f * (q.kind >= Cloud ? CloudCools : 0.24f) * s;
            }
            if (q.r > rMost) q.r = rMost;
            q.heat *= (float)Math.Exp(-((q.flags & (JetGas | Ballistic)) == JetGas ? q.cool * (pushed + 6f) * s : q.cool * s));
            if (q.heat < 0.002f) q.heat = 0f;
            if (hasGround && !riding)
            {
                float floor = GroundAt(x, z) + 0.4f * q.r;
                if (y < floor)
                {
                    if ((q.flags & DiesOnGround) != 0) return false;
                    y = floor;
                    if (q.vy < 0f) q.vy = 0f;
                }
            }
            q.x = x; q.y = y; q.z = z;
            return true;
        }
    }
}
