using System;
using System.IO;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// (session 614) What the simulated air has cost this computer in play, for "auto". The card is timed at the main menu at a
    /// small piece of the work, and that figure picks the level (VolumetricExplosions.Lab.Level); but a card twice as fast at that
    /// may be no faster at the rest, and nothing at the menu says how much of it the game itself will want. So each launch is
    /// looked at as it goes: how long the frames were on the pad just before its engines lit, and how long they are while the
    /// smoke pours out of them. Where that has made two launches running slow, under 38 frames a second and two fifths longer a
    /// frame than on the pad, and the air's own work would come to a third of that by the card's timing (another mod's smoke, or a
    /// craft of many parts, is not made faster by coarser air), the next flight is a level lower, and so again, two levels at the most. What was found is kept in
    /// PluginData/flown.cfg for this card and this version of the mod; another card, or a newer version, begins afresh.
    /// </summary>
    static class Flown
    {
        const float Slow = 1f / 38f, Longer = 1.4f;
        const int Running = 2, Most = 2;

        /// <summary>What the air's work comes to by the card's timing, ms a frame: a launch's on the card of session 614 (0.45 + 2.87 ms at the test step), at
        /// each level (ksp/levels.py: step, light and picture), times how much slower this one is.</summary>
        static float Ours()
        {
            string q = SmokeFlight.S == null ? "" : SmokeFlight.S.Quality;
            float at = q == "high" ? 4f : q == "medium" ? 2.8f : q == "low" ? 1.1f : 0.6f;
            return SmokeFlight.CardMs > 0f ? at * Mathf.Max(1f, Tune.SlowCard) * Mathf.Max(0.3f, (SmokeFlight.CardMs - 0.45f) / 2.87f) : 0f;
        }

        static bool read;
        static int lower, slowOnes;
        static string of = "";

        static string Name { get { return SystemInfo.graphicsDeviceName + " | " + VolumetricExplosions.Addon.Version; } }
        static string PathOf { get { return Path.Combine(SmokeFlight.Dir, "flown.cfg"); } }

        /// <summary>How many levels under the one its card is timed for this computer's flights are to run at.</summary>
        public static int Lower { get { Read(); return lower; } }
        /// <summary>In words, for the log and the settings' page: nothing where it runs as timed.</summary>
        public static string Said { get { Read(); return lower == 0 ? "" : lower == 1 ? "one level lower, since smoke made two launches here slow" : "two levels lower, since smoke went on making launches here slow"; } }

        static void Read()
        {
            if (read) return;
            read = true; lower = slowOnes = 0; of = Name;
            try
            {
                if (!File.Exists(PathOf)) return;
                var node = ConfigNode.Load(PathOf); if (node == null) return;
                string was = node.GetValue("card"); if (was != of) return;
                node.TryGetValue("lower", ref lower); node.TryGetValue("slow", ref slowOnes);
                lower = Mathf.Clamp(lower, 0, Most); slowOnes = Mathf.Clamp(slowOnes, 0, Running);
            }
            catch (Exception e) { Debug.LogWarning("[SmokeLab] " + PathOf + " could not be read: " + e.Message); }
        }
        static void Write()
        {
            try
            {
                var node = new ConfigNode();
                node.AddValue("card", of); node.AddValue("lower", lower); node.AddValue("slow", slowOnes);
                node.Save(PathOf, "What the simulated air has cost launches on this computer (simulated_air_quality = auto), delete it to begin afresh.");
            }
            catch (Exception e) { Debug.LogWarning("[SmokeLab] " + PathOf + " could not be written: " + e.Message); }
        }

        // ---- one launch
        static Guid craft; static float quiet, smoke, since, still; static int nQuiet, nSmoke; static bool over;
        /// <summary>A flight begins: a craft put back on its pad is a launch of its own, though it is the same craft.</summary>
        public static void Begin() { Fresh(Guid.Empty); }
        static void Fresh(Guid of) { craft = of; quiet = smoke = since = still = 0f; nQuiet = nSmoke = 0; over = false; }

        /// <summary>Once a frame, after the air's own: whether any of its windows is awake, whether an engine's smoke goes into one, whether anything has blown up.</summary>
        public static void Tick(Vessel v, bool awake, bool fed, bool blasts)
        {
            float dt = Time.unscaledDeltaTime;
            if (v == null) return;
            if (v.id != craft) Fresh(v.id);
            if (VolumetricExplosions.Settings.FluidQuality != "auto") return;      // (a level the player has named is theirs)
            // (no launch to judge by: nor one with something else in it, a pause, the clock hurried, or a film made of it)
            if (over || !(dt > 0f) || FlightDriver.Pause) return;
            if (blasts || Time.captureFramerate > 0 || TimeWarp.CurrentRate > 1.01f || Time.timeScale < 0.99f) { if (nSmoke > 0) Judge(); else { nQuiet = 0; still = 0f; } return; }
            if (!awake && v.LandedOrSplashed)
            {
                // (the pad, its last two seconds or so counting most; the first of them after the scene has come up not at all)
                still += dt;
                if (still < 2f || dt > 0.25f) return;
                nQuiet++; quiet = nQuiet == 1 ? dt : Mathf.Lerp(quiet, dt, Mathf.Max(1f / nQuiet, 0.02f));
                return;
            }
            // (climbed out of the launch cloud's window, or its engines out: by what there was till then)
            if (nQuiet < 45 || !fed) { if (nSmoke > 0) Judge(); return; }
            since += dt;
            if (since < 1.5f) return;                                    // (the engines' lighting, its own hitches in it)
            nSmoke++; smoke += dt;
            if (since >= 7.5f) Judge();
        }
        static void Judge()
        {
            over = true;
            if (nSmoke < 40 || smoke < 2.5f) return;
            float mean = smoke / nSmoke, ours = Ours(); bool slow = mean > Slow && mean > Longer * quiet, us = ours > 333f * (mean - quiet);
            Read();
            int was = slowOnes; slowOnes = slow && us ? slowOnes + 1 : 0;
            bool down = slowOnes >= Running && lower < Most && SmokeFlight.S != null && SmokeFlight.S.Quality != "lowest";
            if (down) { lower++; slowOnes = 0; }
            slowOnes = Mathf.Min(slowOnes, Running);
            Last = (1f / mean).ToString("F0") + " frames a second in its smoke, " + (1f / quiet).ToString("F0") + " on the pad before it (the air's work some " + ours.ToString("F0") + " ms a frame" + (slow && !us ? ": not what makes it slow)" : ")");
            if (down || slow) Debug.Log("[SmokeLab] a launch at " + Last + (down ? ": the simulated air runs " + Said + ", from the next flight" : ""));
            if (down || slowOnes != was) Write();
        }
        /// <summary>The last launch looked at, in words.</summary>
        public static string Last = "";
#if DEV
        /// <summary>(Development build: Lab.Flown) What is known, or with "forget" none of it.</summary>
        public static string Tell(string what)
        {
            if (what == "forget") { try { if (File.Exists(PathOf)) File.Delete(PathOf); } catch (Exception) { } read = false; Last = ""; Fresh(Guid.Empty); }
            Read();
            return "lower " + lower + ", slow ones " + slowOnes + "; this launch: " + nQuiet + " frames on the pad at " + (1000f * quiet).ToString("F1") + " ms, " + nSmoke + " in smoke at " + (nSmoke > 0 ? 1000f * smoke / nSmoke : 0f).ToString("F1") + " ms" + (over ? ", over" : "") + "; the last: " + Last;
        }
#endif
    }
}
