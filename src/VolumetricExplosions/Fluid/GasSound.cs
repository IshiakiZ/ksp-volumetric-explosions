using System;
using System.Threading;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// (session 616, 2026-12-28) What is heard of a blast where there is no air. No sound crosses a vacuum: the flash is silent. But the
    /// gas that bursts out of the tanks flies on for kilometres, and while it sweeps past the camera there is something round the
    /// camera that carries sound: the blast is heard then, and only then (the player: "if the camera passes through it, they should
    /// hear some sort of shock or sound wave because sound can travel through that expanding gas from those tanks").
    ///
    /// How loud goes by how hard the gas pushes there, its density times its speed squared (Airless.Felt): some thirty pascals a hundred
    /// metres from a full rocket, one at three hundred, a thousandth at three kilometres, where nothing is left to hear. Three sounds, all worked out
    /// here, no recordings: the rush of it (noise, the duller the thinner it is), a low thump as the cloud's own edge comes, the deeper the farther
    /// it has come, and the patter of the dust it drives before it. The game's own bang of each part lost waits for that edge and is
    /// heard through the gas, dull (Blast.cs asks Waits and Comes).
    /// </summary>
    public sealed class GasSound
    {
        /// <summary>The flight's own (Blast.cs asks it).</summary>
        public static GasSound Now;
        public bool Failed;

        // ---------------------------------------------------------------- how loud
        /// <summary>From a thousandth of a pascal (nothing) to thirty (all there is).</summary>
        static float Loud(float pa) { return pa > 0.001f ? Mathf.Pow(Mathf.Clamp01((Mathf.Log10(pa) + 3f) / 4.5f), 1.5f) : 0f; }

        float rushNow, gritNow, pushLoud, cameAt = -1e9f, cameLoud, thumpAt = -1e9f, bangAt = -1e9f;
        int bangsLeft;
        const int BangsAtOnce = 3;

        /// <summary>Once a frame, after the blasts' own step.</summary>
        internal void Tick(Airless blasts)
        {
            if (Failed || Tune.GasSound < 0.5f) return;
            Now = this; heard = blasts;
            Vessel ship = FlightGlobals.ActiveVessel;
            if (made < Made && (blasts.Any || ship != null && ship.mainBody != null && (!ship.mainBody.atmosphere || ship.altitude > ship.mainBody.atmosphereDepth))) Make();
            if (!blasts.Any && rushNow <= 0f && gritNow <= 0f) { pushLoud = 0f; return; }
            Transform ears = VolumetricExplosions.Blast.Ears();
            float push = 0f, grit = 0f, came = 0f, far = 0f;
            if (ears != null && blasts.Any && VolumetricExplosions.Warp.Rate <= 4f) push = blasts.Felt((Vector3d)ears.position, out grit, out came, out far);
            bool inside = Inside(), map = MapView.MapIsEnabled;
            // (inside a craft its hull hums with it: quieter and dull; on the map nothing is heard)
            float ours = map ? 0f : GameSettings.SHIP_VOLUME * (inside ? 0.4f : 1f), dt = Mathf.Min(Time.deltaTime, 0.1f);
            pushLoud = Loud(push);
            float gritLoud = inside ? 0f : Loud(grit);
            if (came > 0f)
            {
                float loud = Loud(came);
                if (loud > 0.02f)
                {
                    cameAt = Time.time; cameLoud = loud; bangsLeft = BangsAtOnce;
                    if (made >= Made && (Time.time - thumpAt > 0.15f || loud > 1.3f * thumpLoud))
                    {
                        thumpAt = Time.time; thumpLoud = loud;
                        thump.pitch = Mathf.Clamp(Mathf.Pow(90f / Mathf.Max(far, 5f), 0.25f), 0.6f, 1.25f);
                        thumpDull.cutoffFrequency = (inside ? 0.4f : 1f) * Mathf.Lerp(260f, 2400f, loud * loud);
                        thump.PlayOneShot(thumpClip, 0.95f * loud * ours);
                    }
                    if (loud > 0.1f && VolumetricExplosions.Air.Instance != null) VolumetricExplosions.Air.Instance.Jolt(1.2f * loud * loud);
#if DEV
                    Said = "the edge of a blast's gas came from " + far.ToString("F0") + " m off, " + came.ToString("G3") + " Pa at the most: heard at " + loud.ToString("F2");
                    if (VolumetricExplosions.Lab.Chatty) Debug.Log("[SmokeLab] " + Said);
#endif
                }
            }
            if (made < Made) return;
            rushNow = Near(rushNow, 0.7f * pushLoud * ours, dt); gritNow = Near(gritNow, 0.4f * gritLoud * ours, dt);
            Play(rush, rushNow); Play(grits, gritNow);
            if (rushNow > 0f) rushDull.cutoffFrequency = Mathf.Lerp(rushDull.cutoffFrequency, (inside ? 0.25f : 1f) * Mathf.Lerp(220f, 7000f, pushLoud * pushLoud), Mathf.Clamp01(dt / 0.05f));
        }
        float thumpLoud;
#if DEV
        public string Said = "nothing yet";
#endif

        // (up in a twentieth of a second, down in a fifth; and off for good once there is nothing left to hear)
        static float Near(float now, float wanted, float dt)
        {
            now = Mathf.Lerp(now, wanted, 1f - Mathf.Exp(-dt / (wanted > now ? 0.05f : 0.2f)));
            return wanted <= 0f && now < 0.0015f ? 0f : now;
        }
        static void Play(AudioSource s, float volume)
        {
            s.volume = volume;
            if (volume > 0f) { if (!s.isPlaying && !VolumetricExplosions.Hush.Paused) s.Play(); }
            else if (s.isPlaying) s.Stop();
        }
        static bool Inside()
        {
            CameraManager c = CameraManager.Instance;
            return c != null && (c.currentCameraMode == CameraManager.CameraMode.IVA || c.currentCameraMode == CameraManager.CameraMode.Internal);
        }

        // ---------------------------------------------------------------- the game's bangs (Blast.cs)
        /// <summary>Whether a bang there has no air to come through: it waits for the blast's own gas then (Comes).</summary>
        internal static bool Waits(Vector3 at)
        {
            if (Now == null || Now.Failed || Tune.GasSound < 0.5f || Tune.Airless < 0.5f || !VolumetricExplosions.Lab.On) return false;
            CelestialBody body = FlightGlobals.currentMainBody;
            return body != null && (!body.atmosphere || body.GetPressure(body.GetAltitude((Vector3d)at)) < 0.001);
        }

        /// <summary>
        /// Whether a bang so old, from so far off, comes to the camera now, and how loud and how dull it is then (loud 0: not heard at all). With the edge of a
        /// cloud, three of all that wait; through gas that is there already, as fast as sound goes in it. Of a part that let nothing out to carry it
        /// one hears a dull knock through the ground or the hull, near by.
        /// </summary>
        internal static bool Comes(Vector3 at, float age, float off, out float loud, out float cut)
        {
            loud = 0f; cut = 500f;
            GasSound g = Now;
            if (g == null || g.Failed) { loud = 1f; cut = 22000f; return true; }
            if (Inside() && age < 1f && off < 80f) { loud = 0.5f; return true; }
            if (age > 0.15f && age < 1f && (g.heard == null || !g.heard.GasNear((Vector3d)at))) { loud = 0.35f * Mathf.Clamp01(1.4f - off / 250f); return true; }
            if (g.cameAt >= Time.time - age)
            {
                if (g.bangsLeft > 0) { g.bangsLeft--; loud = g.cameLoud; cut = Mathf.Lerp(300f, 3500f, loud * loud); }
                return true;
            }
            if (g.pushLoud > 0.12f && 300f * age > off)
            {
                if (Time.time - g.bangAt > 0.1f) { g.bangAt = Time.time; loud = 0.8f * g.pushLoud; cut = Mathf.Lerp(300f, 3500f, loud * loud); }
                return true;
            }
            return false;
        }
        Airless heard;

        // ---------------------------------------------------------------- the sounds themselves
        GameObject root;
        AudioSource rush, grits, thump;
        AudioLowPassFilter rushDull, thumpDull;
        static AudioClip rushClip, gritClip, thumpClip;
        static float[] rushData, gritData, thumpData;
        static int begun, worked;               // (a thread's: 1 once it has begun, and once it is through)
        static int rate;
        int made;
        const int Made = 4;

        /// <summary>One thing a frame, and what takes long on a thread of its own: asked for as soon as a craft is where there is no air, long before anything blows up.</summary>
        void Make()
        {
            if (begun == 0)
            {
                begun = 1; rate = Mathf.Clamp(AudioSettings.outputSampleRate, 22050, 96000);
                ThreadPool.QueueUserWorkItem(_ => { try { rushData = Rush(); gritData = Grit(); thumpData = Thump(); worked = 1; } catch (Exception) { worked = -1; } });
                return;
            }
            if (worked < 0) { Failed = true; Debug.LogError("[SmokeLab] the sounds of a blast's gas could not be worked out: it stays silent"); return; }
            if (worked == 0) return;
            if (made == 0) { if (rushClip == null) rushClip = Clip("rush", ref rushData, 2); }
            else if (made == 1) { if (gritClip == null) gritClip = Clip("grit", ref gritData, 2); }
            else if (made == 2) { if (thumpClip == null) thumpClip = Clip("thump", ref thumpData, 1); }
            else
            {
                root = new GameObject("SmokeLab a blast's gas, heard");
                rush = Source("the rush", rushClip, true, out rushDull); grits = Source("the dust in it", gritClip, true, out AudioLowPassFilter none); none.enabled = false;
                thump = Source("its edge", null, false, out thumpDull);
            }
            made++;
        }
        static AudioClip Clip(string name, ref float[] data, int channels)
        {
            var c = AudioClip.Create("SmokeLab/gas, " + name, data.Length / channels, channels, rate, false);
            c.SetData(data, 0); data = null;
            UnityEngine.Object.DontDestroyOnLoad(c);
            return c;
        }
        AudioSource Source(string name, AudioClip clip, bool loop, out AudioLowPassFilter dull)
        {
            var o = new GameObject(name); o.transform.parent = root.transform;
            var s = o.AddComponent<AudioSource>();
            // (all round the camera, which stands in it: no place of its own)
            s.playOnAwake = false; s.clip = clip; s.loop = loop; s.volume = loop ? 0f : 1f; s.spatialBlend = 0f; s.dopplerLevel = 0f; s.priority = 60; s.bypassReverbZones = true;
            dull = o.AddComponent<AudioLowPassFilter>(); dull.cutoffFrequency = 500f; dull.lowpassResonanceQ = 1f;
            VolumetricExplosions.Hush.Add(s);
            return s;
        }

        /// <summary>White noise, -1 to 1, from a count of its own (the same every time).</summary>
        struct Noise
        {
            uint x;
            public Noise(uint seed) { x = seed; }
            public float Next() { x ^= x << 13; x ^= x >> 17; x ^= x << 5; return x * (2f / 4294967296f) - 1f; }
            public float Share() { return 0.5f + 0.5f * Next(); }
        }
        /// <summary>A loop of noise with as much in every octave, breathing a little: six seconds, its end laid over its start.</summary>
        static float[] Rush()
        {
            int n = 6 * rate, over = rate / 2;
            var all = new float[2 * n];
            for (int c = 0; c < 2; c++)
            {
                var r = new Noise(c == 0 ? 2463534242u : 88675123u);
                var low = new float[8]; var a = new float[8];
                for (int k = 0; k < 8; k++) a[k] = 1f - Mathf.Exp(-2f * Mathf.PI * 30f * (1 << k) / rate);
                var x = new float[n + over];
                float breath = 0f, slow = 1f - Mathf.Exp(-2f * Mathf.PI * 4f / rate); double sum = 0;
                for (int i = 0; i < x.Length; i++)
                {
                    float w = r.Next(), s = 0f;
                    // (one pole an octave, each as strong as the width it lets through takes away)
                    for (int k = 0; k < 8; k++) { low[k] += a[k] * (w - low[k]); s += low[k] * (1f / Mathf.Sqrt(a[k])) * 0.35f; }
                    breath += slow * (w * 22f - breath);
                    x[i] = s * Mathf.Clamp(1f + 0.35f * breath, 0.3f, 1.7f); sum += x[i] * x[i];
                }
                float gain = 0.17f / (float)Math.Sqrt(Math.Max(sum / x.Length, 1e-9));
                for (int i = 0; i < n; i++)
                {
                    float v = x[i];
                    if (i < over) { float q = (float)i / over; v = x[i] * Mathf.Sqrt(q) + x[n + i] * Mathf.Sqrt(1f - q); }
                    all[2 * i + c] = Mathf.Clamp(gain * v, -0.98f, 0.98f);
                }
            }
            return all;
        }
        /// <summary>Grains that strike: four seconds of some nine hundred small ticks a second, few of them loud, each somewhere else.</summary>
        static float[] Grit()
        {
            int n = 4 * rate;
            var all = new float[2 * n];
            var r = new Noise(521288629u);
            double sum = 0;
            for (int k = 0; k < 4 * 900; k++)
            {
                int at = (int)(r.Share() * (n - 1));
                float loud = Mathf.Pow(Mathf.Max(r.Share(), 1e-3f), 3f), f = 1500f * Mathf.Pow(5f, r.Share()), fall = Mathf.Lerp(0.0004f, 0.0022f, r.Share()), side = r.Share(), turn = 6.2832f * r.Share();
                int far = (int)(6f * fall * rate);
                for (int i = 0; i < far; i++)
                {
                    float t = (float)i / rate, v = loud * Mathf.Sin(6.2832f * f * t + turn) * Mathf.Exp(-t / fall) * Mathf.Min(1f, i / 4f);
                    int j = (at + i) % n;                  // (round its end: no seam)
                    all[2 * j] += v * (1f - 0.8f * side); all[2 * j + 1] += v * (0.2f + 0.8f * side);
                }
            }
            for (int i = 0; i < all.Length; i++) sum += all[i] * all[i];
            float gain = 0.10f / (float)Math.Sqrt(Math.Max(sum / all.Length, 1e-9));
            for (int i = 0; i < all.Length; i++) all[i] = Mathf.Clamp(gain * all[i], -0.95f, 0.95f);
            return all;
        }
        /// <summary>The edge of the gas: a push and not a crack, for nothing piles up before it. A low tone that sinks, and dull noise with it; two seconds and a half.</summary>
        static float[] Thump()
        {
            int n = (int)(2.5f * rate);
            var x = new float[n];
            var r = new Noise(1013904223u);
            float a = 0f, b = 0f, c = 0f, d = 0f, kA = 1f - Mathf.Exp(-2f * Mathf.PI * 160f / rate), kC = 1f - Mathf.Exp(-2f * Mathf.PI * 900f / rate), most = 1e-6f;
            double turn = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate, w = r.Next();
                a += kA * (w - a); b += kA * (a - b); c += kC * (w - c); d += kC * (c - d);
                turn += 2.0 * Math.PI * (36.0 + 64.0 * Math.Exp(-t / 0.10)) / rate;
                float up = 1f - Mathf.Exp(-t / 0.012f);
                // (the tone squared off: its overtones are what a small loudspeaker has of it)
                x[i] = up * (0.85f * (float)Math.Tanh(2.6 * Math.Sin(turn)) * Mathf.Exp(-t / 0.42f) + 11f * b * Mathf.Exp(-t / 0.55f) + 1.6f * d * Mathf.Exp(-t / 0.28f)) * Mathf.Clamp01((n - i) / (0.2f * rate));
                most = Mathf.Max(most, Mathf.Abs(x[i]));
            }
            for (int i = 0; i < n; i++) x[i] *= 0.92f / most;
            return x;
        }

        /// <summary>All of it silent: no blast is left, or the flight ends.</summary>
        public void Release()
        {
            rushNow = gritNow = pushLoud = 0f;
            if (root != null) { UnityEngine.Object.Destroy(root); root = null; }
            rush = grits = thump = null;
            if (made >= Made) made = Made - 1;          // (the clips stay for the game's life, the sources are made again)
            if (Now == this) Now = null;
        }
    }
}
