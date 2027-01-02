using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

namespace VolumetricExplosions
{
    /// <summary>
    /// (Since 0.10.0.) The settings on a page of their own in Keystone's window, where Keystone is installed: settings.cfg's, kept
    /// in step with the file both ways. The file is read as the game starts and at every flight, and the page set from it; a
    /// change on the page goes into the mod's settings at once (most are used as they are, the rest at the next flight) and is
    /// written into the file a second later, each value in its own line, the file's notes left as they are. The finer ones are
    /// in the page's Advanced view (Keystone 0.11.0; an older Keystone shows them all). Keystone is looked up by name, as Riders
    /// does: this mod does not need it, and without it the file alone is the settings, as before.
    /// </summary>
    static class Page
    {
        sealed class One
        {
            public string Key;
            public bool Fine;
            public Func<object> Get;               // the mod's setting now, as Keystone's has it (bool, float or int)
            public Action<object> Set;             // and the mod's setting set from Keystone's
            public Func<string> Written;           // as the file has it
            public object Made;                    // Keystone's setting
            public PropertyInfo Value;
        }

        static readonly List<One> all = new List<One>();
        static object mod;
        static bool made, syncing;
        static float writeAt = -1f;
        static readonly CultureInfo Plain = CultureInfo.InvariantCulture;
        static readonly string[] Breezes = { "still", "as it comes", "always some" };
        static readonly string[] FluidQualities = { "auto", "lowest", "low", "medium", "high" };

        static One Toggle(string key, string label, bool installed, Func<bool> get, Action<bool> set, string hint, bool fine = false) =>
            new One { Key = key, Fine = fine, Get = () => get(), Set = v => set((bool)v), Written = () => get() ? "true" : "false", Made = new object[] { "toggle", label, installed, hint } };
        static One Slider(string key, string label, float installed, float least, float most, int decimals, Func<float> get, Action<float> set, string hint, bool fine = false) =>
            new One { Key = key, Fine = fine, Get = () => get(), Set = v => set((float)v), Written = () => get().ToString(decimals == 0 ? "0" : "0.###", Plain), Made = new object[] { "slider", label, installed, least, most, decimals, hint } };

        /// <summary>The page, once (as the game starts): nothing where Keystone is not installed.</summary>
        public static void Make()
        {
            if (made) return;
            made = true;
            try
            {
                Type kit = typeof(Page).Assembly.GetType("Keystone.Kit", false);
                if (kit == null)
                    foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (a.GetName().Name != "Keystone") continue;
                        kit = a.GetType("Keystone.Kit", false);
                        if (kit != null) break;
                    }
                if (kit == null) return;
                MethodInfo register = kit.GetMethod("Register", new[] { typeof(string), typeof(string), typeof(string) });
                if (register == null) return;
                mod = register.Invoke(null, new object[] { "Volumetric Explosions", Addon.Version, "Realistic explosions, fire and smoke." });
                if (mod == null) return;
                Told.Begin(mod);
                Type m = mod.GetType();
                MethodInfo toggle = m.GetMethod("Toggle", new[] { typeof(string), typeof(string), typeof(bool), typeof(string) });
                MethodInfo slider = m.GetMethod("Slider", new[] { typeof(string), typeof(string), typeof(float), typeof(float), typeof(float), typeof(string), typeof(int), typeof(string) });
                MethodInfo choice = m.GetMethod("Choice", new[] { typeof(string), typeof(string), typeof(int), typeof(string[]), typeof(string) });
                MethodInfo heading = m.GetMethod("Heading", new[] { typeof(string) });
                MethodInfo advanced = m.GetMethod("Advanced", Type.EmptyTypes), simple = m.GetMethod("Simple", Type.EmptyTypes);
                if (toggle == null || slider == null || choice == null || heading == null) return;
                bool fineNow = false;
                void Fine(bool fine)
                {
                    if (fine == fineNow || advanced == null || simple == null) return;
                    (fine ? advanced : simple).Invoke(mod, null);
                    fineNow = fine;
                }
                void Add(One one)
                {
                    Fine(one.Fine);
                    object[] a = (object[])one.Made;
                    one.Made = (string)a[0] == "toggle" ? toggle.Invoke(mod, new object[] { one.Key, a[1], a[2], a[3] })
                        : slider.Invoke(mod, new object[] { one.Key, a[1], a[2], a[3], a[4], "", a[5], a[6] });
                    one.Value = one.Made.GetType().GetProperty("Value");
                    all.Add(one);
                }
                void Head(string text) { Fine(false); heading.Invoke(mod, new object[] { text }); }

                One on = Toggle("enabled", "Volumetric Explosions", true, () => Settings.Enabled, v => Settings.Enabled = v, "Takes effect next flight");
                Add(on);
                // (since 2026-11-24: the simulated air, see Fluid/Lab.cs)
                Add(Toggle("simulated_air", "Simulated fire and smoke", true, () => Settings.Fluid, v => Settings.Fluid = v, "Takes effect next flight"));
                One fluidQuality = new One { Key = "simulated_air_quality", Get = () => Mathf.Max(0, Array.IndexOf(FluidQualities, (Settings.FluidQuality ?? "auto").Trim().ToLowerInvariant())),
                                             Set = v => Settings.FluidQuality = FluidQualities[Mathf.Clamp((int)v, 0, FluidQualities.Length - 1)], Written = () => Settings.FluidQuality };
                fluidQuality.Made = choice.Invoke(mod, new object[] { "simulated_air_quality", "Quality", 0, FluidQualities, "Auto fits your graphics card, from the next flight on" });
                fluidQuality.Value = fluidQuality.Made.GetType().GetProperty("Value");
                all.Add(fluidQuality);
                // (since 0.14.4, a player's report of 2026-12-24)
                Add(Toggle("air_flames", "Engine flames in smoke", true, () => Settings.AirFlames, v => Settings.AirFlames = v, ""));
                Head("Looks");
                Add(Slider("quality", "Particle quality", 1f, 0.2f, 3f, 2, () => Settings.Quality, v => Settings.Quality = v, ""));
                Add(Slider("max_particles", "Max particles", 30000f, 2000f, 120000f, 0, () => Settings.MaxParticles, v => Settings.MaxParticles = Mathf.RoundToInt(v), "", true));
                Add(Slider("size", "Explosion size", 1f, 0.3f, 3f, 2, () => Settings.Size, v => Settings.Size = v, ""));
                Add(Slider("smoke", "Smoke lasts", 1f, 0f, 4f, 2, () => Settings.Smoke, v => Settings.Smoke = v, ""));
                Add(Slider("thick", "Smoke thickness", 1.6f, 0.3f, 4f, 2, () => Settings.Thick, v => Settings.Thick = v, ""));
                Add(Slider("detail", "Smoke detail", 0.6f, 0f, 1f, 2, () => Settings.Detail, v => Settings.Detail = v, "", true));
                Add(Slider("thin", "Skip thin smoke", 2f, 0f, 8f, 1, () => Settings.Thin, v => Settings.Thin = v, "", true));
                Add(Toggle("volume", "3D smoke and fire", true, () => Settings.Volume, v => Settings.Volume = v, "", true));
                Add(Toggle("half", "Half resolution", true, () => Settings.Half, v => Settings.Half = v, "Faster", true));
                Add(Toggle("sharp_when_fast", "Full resolution when fast", true, () => Settings.Sharp, v => Settings.Sharp = v, "", true));
                Add(Slider("sharp_fps", "Minimum FPS for that", 50f, 25f, 120f, 0, () => Settings.SharpFps, v => Settings.SharpFps = v, "", true));
                Add(Slider("sea_billows", "Water spray detail", 0.5f, 0f, 1f, 2, () => Settings.SeaBillows, v => Settings.SeaBillows = v, "", true));
                Add(Toggle("light", "Explosion light", true, () => Settings.Light, v => Settings.Light = v, ""));
                Add(Toggle("debris", "Debris", true, () => Settings.Debris, v => Settings.Debris = v, ""));
                Add(Toggle("scorch", "Burn marks", true, () => Settings.Scorch, v => Settings.Scorch = v, ""));
                Add(Toggle("shadows", "Smoke shadows", true, () => Settings.Shadows, v => Settings.Shadows = v, ""));
                Add(Toggle("shaded", "Shadows on smoke", true, () => Settings.Shaded, v => Settings.Shaded = v, "", true));
                Head("Fire");
                Add(Toggle("embers", "Embers", true, () => Settings.Embers, v => Settings.Embers = v, ""));
                Add(Slider("fire_bright", "Flame brightness", 0.45f, 0.1f, 1.5f, 2, () => Settings.FireBright, v => Settings.FireBright = v, "", true));
                Add(Slider("fire_tall", "Flame height", 1.5f, 0.5f, 3f, 2, () => Settings.FireTall, v => Settings.FireTall = v, "", true));
                Add(Slider("fire_tongues", "Flame size", 1f, 0.5f, 2f, 2, () => Settings.FireTongues, v => Settings.FireTongues = v, "", true));
                Add(Slider("fire_light", "Fire light on smoke", 8f, 0f, 24f, 1, () => Settings.FireLight, v => Settings.FireLight = v, "", true));
                Head("Shockwaves");
                Add(Toggle("shockwave", "Shockwaves", true, () => Settings.Shockwave, v => Settings.Shockwave = v, ""));
                Add(Slider("bend", "Strength", 1f, 0f, 2f, 2, () => Settings.Bend, v => Settings.Bend = v, "", true));
                Add(Toggle("shake", "Camera shake", true, () => Settings.Shake, v => Settings.Shake = v, ""));
                Head("Wind");
                // (the breeze is a choice of three: a Keystone Choice, made apart from the others)
                One breeze = new One { Key = "breeze", Get = () => Settings.Breeze, Set = v => Settings.Breeze = Mathf.Clamp((int)v, 0, 2), Written = () => Breezes[Mathf.Clamp(Settings.Breeze, 0, 2)] };
                breeze.Made = choice.Invoke(mod, new object[] { "breeze", "Wind", 1, new[] { "off", "natural", "always" }, "" });
                breeze.Value = breeze.Made.GetType().GetProperty("Value");
                all.Add(breeze);
                Add(Slider("wind", "Wind strength", 1f, 0f, 4f, 2, () => Settings.Wind, v => Settings.Wind = v, ""));
                Add(Slider("trail_lingers", "Trails last", 20f, 1f, 60f, 1, () => Settings.TrailLingers, v => Settings.TrailLingers = v, "", true));
                Add(Toggle("push", "Craft push smoke", true, () => Settings.Push, v => Settings.Push = v, "", true));
                Add(Toggle("predict", "Extra detail near craft", true, () => Settings.Predict, v => Settings.Predict = v, "", true));
                Add(Toggle("wakes", "Wakes in smoke", true, () => Settings.Wakes, v => Settings.Wakes = v, "", true));
                Add(Toggle("vortices", "Swirls behind craft", true, () => Settings.Vortices, v => Settings.Vortices = v, "", true));
                Add(Toggle("collide", "Smoke hits objects", true, () => Settings.Collide, v => Settings.Collide = v, "", true));
                Head("Sound");
                Add(Toggle("sound_travels", "Distant explosions sound later", true, () => Settings.SoundTravels, v => Settings.SoundTravels = v, ""));
                Head("BD Armory");
                Add(Toggle("armory", "BD Armory effects", true, () => Settings.Armory, v => Settings.Armory = v, ""));
                Add(Toggle("armory_ours", "Use these, not BD Armory's", true, () => Settings.ArmoryOurs, v => Settings.ArmoryOurs = v, "Alt+B in flight (Option+B on a Mac)"));
                Add(Toggle("bdarmory", "Explosions", true, () => Settings.BDArmory, v => Settings.BDArmory = v, ""));
                Add(Slider("bdarmory_most", "Max explosions per second", 40f, 0f, 400f, 0, () => Settings.BDArmoryMost, v => Settings.BDArmoryMost = Mathf.RoundToInt(v), "", true));
                Add(Toggle("armory_fires", "Fires", true, () => Settings.ArmoryFires, v => Settings.ArmoryFires = v, "", true));
                Add(Toggle("armory_leaks", "Leaks", true, () => Settings.ArmoryLeaks, v => Settings.ArmoryLeaks = v, "", true));
                Add(Toggle("armory_missiles", "Missiles", true, () => Settings.ArmoryMissiles, v => Settings.ArmoryMissiles = v, "", true));
                Add(Toggle("armory_rockets", "Rockets", true, () => Settings.ArmoryRockets, v => Settings.ArmoryRockets = v, "", true));
                Add(Toggle("armory_guns", "Guns", true, () => Settings.ArmoryGuns, v => Settings.ArmoryGuns = v, "", true));
                Add(Toggle("armory_hits", "Hits and EMPs", true, () => Settings.ArmoryHits, v => Settings.ArmoryHits = v, "", true));
                Add(Toggle("armory_countermeasures", "Countermeasures", true, () => Settings.ArmoryCountermeasures, v => Settings.ArmoryCountermeasures = v, "", true));
                Add(Toggle("armory_nukes", "Nukes", true, () => Settings.ArmoryNukes, v => Settings.ArmoryNukes = v, "", true));
                Add(Toggle("armory_splashes", "Splashes and wakes", true, () => Settings.ArmorySplashes, v => Settings.ArmorySplashes = v, "Needs Natural Ocean", true));
                Add(Toggle("armory_cut", "Skip hidden particles", true, () => Settings.ArmoryCut, v => Settings.ArmoryCut = v, "", true));
                Head("Gameplay");
                Add(Toggle("blasts_push", "Explosions push craft", false, () => Settings.Knock, v => Settings.Knock = v, ""));
                Add(Toggle("blasts_raze", "Explosions destroy buildings", true, () => Settings.Raze, v => Settings.Raze = v, ""));
                Add(Toggle("behind_his_clouds", "Smoke behind Blackrack's clouds", true, () => Settings.BehindHis, v => Settings.BehindHis = v, "", true));
                Add(Toggle("far_haze", "Haze on far smoke", true, () => Settings.Haze, v => Settings.Haze = v, "", true));
                Add(Slider("patches", "Max smoke areas", 12f, 6f, 15f, 0, () => Settings.Patches, v => Settings.Patches = Mathf.Clamp(Mathf.RoundToInt(v), 6, 15), "About 40 MB each", true));
                Add(Slider("gridsaframe", "Smoke updates per frame", 3f, 0f, 12f, 0, () => Settings.GridsAFrame, v => Settings.GridsAFrame = Mathf.Clamp(Mathf.RoundToInt(v), 0, 12), "0 is no limit", true));
                Add(Slider("threads", "CPU threads", 0f, 0f, 32f, 0, () => Settings.Threads, v => Settings.Threads = Mathf.RoundToInt(v), "0 is auto", true));
                Add(Toggle("native", "Fast native code", true, () => Settings.Native, v => Settings.Native = v, "", true));
                Add(Toggle("log", "Log explosions", false, () => Settings.Log, v => Settings.Log = v, "", true));
                Fine(false);

                PropertyInfo onSwitch = m.GetProperty("Switch");
                if (onSwitch != null && onSwitch.CanWrite) onSwitch.SetValue(mod, on.Made, null);
                FieldInfo status = m.GetField("Status");
                if (status != null) status.SetValue(mod, (Func<string>)(() => Settings.Enabled ? VolumetricArmory.Volumes.Report : "switched off: the game's own explosions"));
                // (the armory's key among every mod's keys, where BD Armory is installed: Keystone 0.6 and later list a key a mod reads by itself)
                MethodInfo uses = m.GetMethod("Uses", new[] { typeof(KeyCode), typeof(bool), typeof(string) });
                if (uses != null && Settings.ArmoryKey != KeyCode.None && Warheads.Installed) uses.Invoke(mod, new object[] { Settings.ArmoryKey, true, "BD Armory's effects: ours or its own, in flight" });
                FromSettings();
                EventInfo changed = m.GetEvent("Changed");
                if (changed != null) changed.AddEventHandler(mod, (Action)Changed);
                var keeper = new GameObject("Volumetric Explosions: its page kept with settings.cfg");
                UnityEngine.Object.DontDestroyOnLoad(keeper);
                keeper.AddComponent<PageKeeper>();
            }
            catch (Exception ex) { mod = null; all.Clear(); Addon.Log("no page in Keystone's window (" + (ex.InnerException ?? ex).Message + "); the settings are settings.cfg's alone"); }
        }

        /// <summary>The page set from the mod's settings as the file has them (as the game starts, and at each flight).</summary>
        public static void FromSettings()
        {
            if (mod == null) return;
            syncing = true;
            try { foreach (One one in all) one.Value.SetValue(one.Made, Convert.ChangeType(one.Get(), one.Value.PropertyType, Plain), null); }
            catch (Exception ex) { Addon.Log("the page could not be set from settings.cfg: " + ex.Message); }
            finally { syncing = false; }
        }

        static void Changed()
        {
            if (syncing || mod == null) return;
            try { foreach (One one in all) one.Set(one.Value.GetValue(one.Made, null)); }
            catch (Exception ex) { Addon.Log("a setting on the page could not be taken: " + ex.Message); }
            writeAt = Time.realtimeSinceStartup + 1f;
        }

        public static void Tick() { if (writeAt >= 0f && Time.realtimeSinceStartup >= writeAt) Write(); }

        /// <summary>A setting was changed by the mod itself (the armory's key): the page set from it, and the file a second on.</summary>
        public static void Took() { if (mod == null) return; FromSettings(); writeAt = Time.realtimeSinceStartup + 1f; }

#if DEV
        /// <summary>(Development build) The page made now (a reloaded build does not run the game's start again), and what it holds.</summary>
        public static string MakeNow() { Make(); return Says(); }
        public static string Says()
        {
            if (mod == null) return made ? "no page (no Keystone, or it failed: see the log)" : "not made yet";
            var said = new System.Text.StringBuilder(all.Count + " settings on the page:");
            foreach (One one in all) said.Append(' ').Append(one.Key).Append('=').Append(one.Written());
            return said.Append(writeAt >= 0f ? " (to be written)" : "").ToString();
        }
#endif

        /// <summary>What is waiting to be written, written now (before the file is read again, at a flight's start).</summary>
        public static void Flush() { if (writeAt >= 0f) Write(); }

        static readonly Regex Line = new Regex(@"^(\s*)([A-Za-z_]+)(\s*=\s*)([^/]*?)(\s*)(//.*)?$");

        /// <summary>
        /// The file brought into step with the page: each setting's line given its value (its note and its place left as they are),
        /// a setting the file has no line for put in before its closing brace, a file that is not there made whole.
        /// </summary>
        static void Write()
        {
            writeAt = -1f;
            if (mod == null) return;
            string path = Settings.Folder + "PluginData/settings.cfg";
            try
            {
                var lines = new List<string>(File.Exists(path) ? File.ReadAllLines(path) : new string[0]);
                var done = new HashSet<string>();
                int close = -1, open = -1;
                for (int i = 0; i < lines.Count; i++)
                {
                    string t = lines[i].Trim();
                    if (t.StartsWith("VOLUMETRIC_EXPLOSIONS", StringComparison.Ordinal)) open = i;
                    if (open >= 0 && t == "}") { close = i; break; }
                    Match k = Line.Match(lines[i]);
                    if (open < 0 || !k.Success) continue;
                    One one = all.Find(o => o.Key == k.Groups[2].Value);
                    if (one == null || done.Contains(one.Key)) continue;
                    string value = one.Written(), was = k.Groups[4].Value;
                    // (the notes kept in their column where the value is no longer than the one it takes the place of)
                    string pad = k.Groups[6].Success ? new string(' ', Math.Max(1, was.Length + k.Groups[5].Value.Length - value.Length)) : "";
                    lines[i] = k.Groups[1].Value + k.Groups[2].Value + k.Groups[3].Value + value + pad + (k.Groups[6].Success ? k.Groups[6].Value : "");
                    done.Add(one.Key);
                }
                if (open < 0)
                {
                    lines.Clear();
                    lines.Add("// Volumetric Explosions settings. Change a value, save, and start a new flight (or change them on its page in Keystone's window).");
                    lines.Add("VOLUMETRIC_EXPLOSIONS");
                    lines.Add("{");
                    close = 3;
                    lines.Add("}");
                }
                else if (close < 0) { lines.Add("}"); close = lines.Count - 1; }
                foreach (One one in all)
                    if (!done.Contains(one.Key)) lines.Insert(close++, "\t" + one.Key + " = " + one.Written());
                Directory.CreateDirectory(Settings.Folder + "PluginData");
                File.WriteAllText(path, string.Join("\n", lines.ToArray()) + "\n");
            }
            catch (Exception ex) { Addon.Log("settings.cfg could not be written (" + ex.Message + "): the page's settings are in use until the next start"); }
        }
    }

    /// <summary>Writes the page's changes into settings.cfg a second after they are made, wherever the game is.</summary>
    sealed class PageKeeper : MonoBehaviour
    {
        void Update() => Page.Tick();
        void OnApplicationQuit() => Page.Flush();
    }

    /// <summary>The settings read and the page made as the game starts, so that they are in Keystone's window before any flight.</summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public sealed class PageAtStart : MonoBehaviour
    {
        void Start()
        {
            try { Settings.Load(); Page.Make(); } catch (Exception ex) { Addon.Log("its page: " + ex.Message); }
            Destroy(gameObject);
        }
    }
}
