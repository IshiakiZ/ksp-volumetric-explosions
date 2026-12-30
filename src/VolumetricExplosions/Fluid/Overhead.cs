using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// ((0.14.4), since 2026-12-27) What stands between the smoke and the sky: how the weather's clouds change the light at a place, from
    /// Keystone's Weather, whatever weather mod answers there. Until then the simulated smoke was lit by a clear day's sun and a
    /// blue sky whatever the weather: a launch in the rain made a glaring white cloud in a grey scene, and laid the black shadow
    /// of a sunny noon under it. (The older particles have gone by the weather since October: Site.cs, Lights.)
    ///
    /// Asked for a grid of places, two kilometres apart and 250 m in height (between two heights the answer is between theirs), at
    /// most twice a second each, and eased from one answer to the next: a trail through a deck of cloud is dark under it and
    /// bright over it, and a cloud drifting over the pad takes the sun off the smoke as it does off the rocket.
    ///
    /// Keystone is reached by name (this mod runs without it): the first of the Keystones loaded that has a weather mod in it.
    /// </summary>
    static class Overhead
    {
        public struct Shade
        {
            /// <summary>The share of the sun's own light that gets through, 0 to 1.</summary>
            public float Sun;
            /// <summary>The sky's light against a clear sky's (Keystone's WeatherShade.Sky).</summary>
            public float Sky;
            /// <summary>How far the sky is closed: 0 blue, 1 grey all over.</summary>
            public float Grey;
            /// <summary>How many times brighter the scene's sky light is made for an eye opened for cloud, where nothing can open the picture
            /// itself (Natural Light's LightEye). Where its film can (TUFX), the whole finished picture is opened: FilmOpened.</summary>
            public float Eye;

            /// <summary>
            /// The clouds' own light there from above, from about level and from below, by as much as they hide, and in alpha how much of what
            /// is behind them shows through, where the weather mod has measured it (Keystone's Weather.Round; a white thing facing the sun is
            /// 1); and how sure it is of it, 0 (not measured: by Sky and Grey) to 1.
            /// </summary>
            public Color Above, Level, Below;
            public float Round;

            public static readonly Shade Open = new Shade { Sun = 1f, Sky = 1f, Grey = 0f, Eye = 1f };
            public bool IsOpen { get { return Round <= 0f && Sun > 0.9995f && Sky > 0.9995f && Sky < 1.0005f && Grey < 0.0005f && Eye < 1.0005f; } }

            public static Shade Between(Shade a, Shade b, float f)
            {
                return new Shade { Sun = Mathf.Lerp(a.Sun, b.Sun, f), Sky = Mathf.Lerp(a.Sky, b.Sky, f), Grey = Mathf.Lerp(a.Grey, b.Grey, f), Eye = Mathf.Lerp(a.Eye, b.Eye, f) };
            }
        }

        struct Spot : IEquatable<Spot>
        {
            public int Body, La, Lo, Up;
            public bool Equals(Spot o) { return Body == o.Body && La == o.La && Lo == o.Lo && Up == o.Up; }
            public override bool Equals(object o) { return o is Spot && Equals((Spot)o); }
            public override int GetHashCode() { unchecked { return ((Body * 397 ^ La) * 397 ^ Lo) * 397 ^ Up; } }
        }

        sealed class Kept { public float At, Used; public Shade Was, Now; }

        const double Wide = 2000.0, High = 250.0;
        const float Every = 0.5f;

        static readonly Dictionary<Spot, Kept> kept = new Dictionary<Spot, Kept>();
        static readonly List<Spot> stale = new List<Spot>();
        static float cleared;

        static Func<bool> there;
        static MethodInfo shade;
        static FieldInfo ofSun, ofSky, ofGrey, ofMeasured, ofRound, ofShown;
        static float shown = 1f;
        static Func<CelestialBody, Vector3d, Color[], float> round;
        static readonly Color[] ways = new Color[24];
        static Func<CelestialBody, Vector3d, Vector2, Vector2> measured;
        static int measuredFrame = -1;
        static readonly object[] ask = new object[4];
        static float lookAgain;
        static int thereFrame = -1;
        static bool thereNow, said;

        static readonly int idDayEye = Shader.PropertyToID("_NaturalLightDayEye");

        /// <summary>The light under the weather at a place (world space), for a sun standing there (world space).</summary>
        public static Shade At(CelestialBody body, Vector3d world, Vector3d sun)
        {
            if (body == null || !body.atmosphere || Tune.CloudLight < 0.5f || !Answers()) return Shade.Open;
            try
            {
                double lat = body.GetLatitude(world), lon = body.GetLongitude(world), alt = Math.Max((world - body.position).magnitude - body.Radius, 0.0);
                if (alt > body.atmosphereDepth) return Shade.Open;
                double step = Wide / body.Radius * (180.0 / Math.PI), along = step / Math.Max(0.05, Math.Cos(Math.Round(lat / step) * step * Math.PI / 180.0));
                int up = (int)Math.Floor(alt / High);
                var spot = new Spot { Body = body.flightGlobalsIndex, La = (int)Math.Round(lat / step), Lo = (int)Math.Round(lon / along), Up = up };
                Shade a = Of(spot, body, step, along, sun);
                spot.Up = up + 1;
                Shade b = Of(spot, body, step, along, sun);
                Shade got = Shade.Between(a, b, (float)(alt / High - up));
                // (and where the weather mod has measured the sun through its clouds near there, along the way the craft went, that: Keystone's Weather.Measured)
                if (measuredFrame != Time.frameCount) { measuredFrame = Time.frameCount; shown = ofShown != null ? Mathf.Clamp((float)ofShown.GetValue(null), 0.5f, 3f) : 1f; measured = ofMeasured != null ? ofMeasured.GetValue(null) as Func<CelestialBody, Vector3d, Vector2, Vector2> : null; round = ofRound != null ? ofRound.GetValue(null) as Func<CelestialBody, Vector3d, Color[], float> : null; }
                if (measured != null && Tune.CloudColumns > 0.5f) { Vector2 m = measured(body, world, new Vector2(got.Sun, got.Sky)); if (m.x >= 0f && m.x <= 1f && m.y >= 0f && m.y <= 4f) { got.Sun = m.x; got.Sky = m.y; } }
                if (round != null && Tune.CloudRound > 0.5f)
                {
                    float sure = round(body, world, ways);
                    if (sure > 0f && sure <= 1f)
                    {
                        // (the ways, as Weather.RoundWay has them: four up, four down, then four to each side, two of them over level)
                        Color high = Color.clear, level = Color.clear, low = Color.clear;
                        for (int k = 0; k < 4; k++) { high += ways[k] / 4f; low += ways[4 + k] / 8f; }
                        for (int k = 8; k < 24; k++) if ((k & 2) != 0) level += ways[k] / 8f; else low += ways[k] / 16f;
                        // (the weather mod draws its clouds brighter than their light, for a film that takes white down (Keystone's Weather.CloudsShown),
                        // and the smoke's own film shows it as if in 1.35 times its light: what is lit by clouds alone stands beside them as one of them
                        // would only by what is left of the one over the other. Without it a trail in the shade among sunlit walls was a dark line.)
                        float more = Tune.CloudShown > 0f ? Mathf.Clamp(Tune.CloudShown * shown / 1.35f, 1f, 1.6f) : 1f;
                        high.r *= more; high.g *= more; high.b *= more; level.r *= more; level.g *= more; level.b *= more; low.r *= more; low.g *= more; low.b *= more;
                        got.Above = high; got.Level = level; got.Below = low; got.Round = sure;
                    }
                }
                got.Eye = Mathf.Pow(2f, Mathf.Clamp(Shader.GetGlobalFloat(idDayEye), 0f, 4f));
                return got;
            }
            catch (Exception ex)
            {
                there = null; shade = null; lookAgain = float.MaxValue;
                Debug.Log("[SmokeLab] the light under the weather's clouds is not had (" + (ex.InnerException ?? ex).Message + "): the smoke is lit as on a clear day");
                return Shade.Open;
            }
        }

        static Shade Of(Spot spot, CelestialBody body, double step, double along, Vector3d sun)
        {
            float now = Time.realtimeSinceStartup;
            Kept k;
            bool known = kept.TryGetValue(spot, out k);
            if (!known) kept[spot] = k = new Kept();
            k.Used = now;
            if (!known || now - k.At > Every)
            {
                Vector3d at = body.GetWorldSurfacePosition(spot.La * step, spot.Lo * along, spot.Up * High);
                // (which way the sun is, of length one: the weather reads its height off it)
                ask[0] = body; ask[1] = at; ask[2] = (sun - at).normalized; ask[3] = Planetarium.GetUniversalTime();
                object got = shade.Invoke(null, ask);
                var s = new Shade { Sun = Mathf.Clamp01((float)ofSun.GetValue(got)), Sky = Mathf.Clamp((float)ofSky.GetValue(got), 0f, 4f), Grey = Mathf.Clamp01((float)ofGrey.GetValue(got)), Eye = 1f };
                k.Was = known && now - k.At < 4f * Every ? Shade.Between(k.Was, k.Now, Mathf.Clamp01((now - k.At) / Every)) : s;
                k.Now = s; k.At = now;
                if (!said)
                {
                    said = true;
                    Debug.Log("[SmokeLab] the smoke is lit as the weather's clouds leave the light: the sun x" + s.Sun.ToString("F2") + ", the sky x" + s.Sky.ToString("F2") + ", closed " + s.Grey.ToString("F2"));
                }
                Forget(now);
            }
            return Shade.Between(k.Was, k.Now, Mathf.Clamp01((now - k.At) / Every));
        }

        static readonly List<KeyValuePair<FieldInfo, FieldInfo>> opened = new List<KeyValuePair<FieldInfo, FieldInfo>>();
        static float openedNow, openedLook;
        static int openedFrame = -1;

        /// <summary>
        /// How many stops Natural Light's film has opened the finished picture by just now (its FilmLook.Opened; under nought where it is
        /// closed for a bright view; 0 without it). The smoke is laid on after the film has developed the picture, so it is to be
        /// shown at an exposure opened by as much itself (Flight.Shown): its sun, its sky and its fire alike, as all else in the scene.
        /// Until then a launch in the rain made a cloud near black beside a rocket the eye had opened for. Read once a frame; looked
        /// for every ten seconds while it is not there.
        /// </summary>
        public static float FilmOpened()
        {
            if (Tune.FilmEye < 0.5f) return 0f;
            if (openedFrame == Time.frameCount) return openedNow;
            openedFrame = Time.frameCount;
            if (opened.Count == 0 && Time.realtimeSinceStartup >= openedLook)
            {
                openedLook = Time.realtimeSinceStartup + 10f;
                // (a development build may hold a copy of it beside the installed one: the one at work is the one with something to report)
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (a != typeof(Overhead).Assembly && a.GetName().Name != "NaturalLight") continue;
                    Type look = a.GetType("NaturalLight.FilmLook", false);
                    if (look == null) continue;
                    FieldInfo f = look.GetField("Opened", BindingFlags.Public | BindingFlags.Static), r = look.GetField("Report", BindingFlags.Public | BindingFlags.Static);
                    if (f != null && r != null && f.FieldType == typeof(float) && r.FieldType == typeof(string)) opened.Add(new KeyValuePair<FieldInfo, FieldInfo>(f, r));
                }
            }
            float now = 0f;
            foreach (KeyValuePair<FieldInfo, FieldInfo> f in opened) if (!string.IsNullOrEmpty((string)f.Value.GetValue(null))) { float o = (float)f.Key.GetValue(null); if (o > -20f && o < 20f) now = o; }
            return openedNow = Mathf.Clamp(now, -3f, 5f);
        }

#if DEV
        /// <summary>(Development.) The light the smoke would get where the camera is: the shade, and sun and sky over a white thing's in the sun, and as each would show.</summary>
        public static string Here()
        {
            CelestialBody b = FlightGlobals.currentMainBody; Vector3d at = FlightCamera.fetch.mainCamera.transform.position; Vector3d sun = Planetarium.fetch.Sun.position;
            Shade s = At(b, at, sun); Vector3 sunE, zen, hor, far; float el = (float)Vector3d.Dot((sun - at).normalized, (at - b.position).normalized);
            Window.SunAndSky(el, 101325f, s, out sunE, out zen, out hor, out far, b);
            Vector3 cs, cz, ch, cf; Window.SunAndSky(el, 101325f, Shade.Open, out cs, out cz, out ch, out cf, b);
            float white = 128000f / Mathf.PI, shows = 0.6f / (1.2f * Mathf.Pow(2f, SmokeFlight.S.Ev100 - FilmOpened()));
            Func<Vector3, string> say = v => (v / white).ToString("F3") + " x " + (v.y * shows).ToString("F3");
            return "sun " + s.Sun.ToString("F3") + " sky " + s.Sky.ToString("F3") + " grey " + s.Grey.ToString("F2") + " eye " + s.Eye.ToString("F2") + " round " + s.Round.ToString("F2") + " above " + s.Above + " level " + s.Level + " below " + s.Below
                + " | sun " + say(sunE / Mathf.PI) + ", zenith " + say(zen) + ", horizon " + say(hor) + ", far " + say(far) + " | clear day: sun " + say(cs / Mathf.PI) + ", zenith " + say(cz) + ", horizon " + say(ch) + " | film " + FilmOpened().ToString("F2") + " ev " + SmokeFlight.S.Ev100;
        }
        /// <summary>(Development.) What the eye and the film are told to be at, by every copy of Natural Light there is.</summary>
        public static string Said()
        {
            float film = FilmOpened();
            string t = "the film " + film.ToString("F2") + " stops open, the light's eye " + Shader.GetGlobalFloat(idDayEye).ToString("F2");
            foreach (KeyValuePair<FieldInfo, FieldInfo> f in opened) t += "; " + f.Key.DeclaringType.Assembly.GetName().Name + ": " + ((float)f.Key.GetValue(null)).ToString("F2") + " \"" + f.Value.GetValue(null) + "\"";
            return t;
        }
#endif

        /// <summary>(The places not asked for in the last twenty seconds are let go, looked at every ten.)</summary>
        static void Forget(float now)
        {
            if (now - cleared < 10f) return;
            cleared = now;
            stale.Clear();
            foreach (var p in kept) if (now - p.Value.Used > 20f) stale.Add(p.Key);
            foreach (Spot s in stale) kept.Remove(s);
        }

        /// <summary>Whether a weather mod answers just now (looked at once a frame; looked for again every five seconds while there is none).</summary>
        static bool Answers()
        {
            if (thereFrame == Time.frameCount) return thereNow;
            thereFrame = Time.frameCount;
            if (there != null && there()) return thereNow = true;
            thereNow = false;
            if (Time.realtimeSinceStartup < lookAgain) return false;
            lookAgain = Time.realtimeSinceStartup + 5f;
            // (a development build has Keystone in its own library, beside the installed one: the one the weather is in is taken)
            if (Take(typeof(Overhead).Assembly)) return thereNow = true;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                if (a.GetName().Name == "Keystone" && Take(a)) return thereNow = true;
            return false;
        }

        static bool Take(Assembly from)
        {
            try
            {
                Type t = from.GetType("Keystone.Weather", false);
                if (t == null) return false;
                const BindingFlags any = BindingFlags.Public | BindingFlags.Static;
                PropertyInfo has = t.GetProperty("There", any);
                MethodInfo m = t.GetMethod("Shade", any, null, new[] { typeof(CelestialBody), typeof(Vector3d), typeof(Vector3d), typeof(double) }, null);
                if (has == null || m == null) return false;
                var is_ = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), has.GetGetMethod());
                if (!is_()) return false;
                FieldInfo sun = m.ReturnType.GetField("Sun"), sky = m.ReturnType.GetField("Sky"), grey = m.ReturnType.GetField("Grey");
                if (sun == null || sky == null || grey == null) return false;
                there = is_; shade = m; ofSun = sun; ofSky = sky; ofGrey = grey; ofMeasured = t.GetField("Measured", any); ofRound = t.GetField("Round", any); ofShown = t.GetField("CloudsShown", any); measured = null; round = null; measuredFrame = -1;
                kept.Clear();
                return true;
            }
            catch (Exception) { return false; }
        }
    }
}
