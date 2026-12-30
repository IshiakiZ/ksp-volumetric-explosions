using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// Flames and fireballs light the game's own scene: the pad, the vehicle, the ground. The smoke is lit by them
    /// inside the lighting kernels; the game's meshes are lit here, with one Unity point light per flame cluster or
    /// blast, its strength worked out from the same luminous core the kernels draw (luminous intensity in candela)
    /// against sunlight (taken as 100,000 lux for a light of intensity 1, the game's sun).
    /// A built-in point light falls off roughly as 1 / (1 + 25 (d / range)^2), so intensity k and range R are chosen to
    /// make k R^2 / 25 = I / E_sun: beyond a fifth of the range it then follows the inverse-square law.
    /// </summary>
    public sealed class SceneLights
    {
        public float Gain = 1f;                             // 0 switches them off
        const float SunLux = 100000f;
        readonly List<Light> pool = new List<Light>();
        readonly GameObject root;
        static Color[] table;                               // blackbody luminance, cd/m2, linear RGB, 300 to 4000 K
        const float T0 = 300f, T1 = 4000f;
        const int N = 96;

        public SceneLights()
        {
            root = new GameObject("SmokeLab lights");
            if (table == null) Fill();
        }

        static void Fill()
        {
            table = new Color[N];
            const double h = 6.62607015e-34, c = 2.99792458e8, kB = 1.380649e-23;
            Func<double, double, double, double, double> g = (lam, mu, s1, s2) => Math.Exp(-0.5 * Math.Pow((lam - mu) / (lam < mu ? s1 : s2), 2));
            for (int i = 0; i < N; i++)
            {
                double T = T0 + (T1 - T0) * i / (N - 1), X = 0, Y = 0, Z = 0;
                for (double lam = 380; lam <= 780; lam += 5)
                {
                    double xb = 1.056 * g(lam, 599.8, 37.9, 31.0) + 0.362 * g(lam, 442.0, 16.0, 26.7) - 0.065 * g(lam, 501.1, 20.4, 26.2);
                    double yb = 0.821 * g(lam, 568.8, 46.9, 40.5) + 0.286 * g(lam, 530.9, 16.3, 31.1);
                    double zb = 1.217 * g(lam, 437.0, 11.8, 36.0) + 0.681 * g(lam, 459.0, 26.0, 13.8);
                    double lm = lam * 1e-9;
                    double B = 2 * h * c * c / Math.Pow(lm, 5) / (Math.Exp(h * c / (lm * kB * T)) - 1) * 5e-9;
                    X += 683 * B * xb; Y += 683 * B * yb; Z += 683 * B * zb;
                }
                table[i] = new Color((float)Math.Max(0, 3.2406 * X - 1.5372 * Y - 0.4986 * Z), (float)Math.Max(0, -0.9689 * X + 1.8758 * Y + 0.0415 * Z),
                                     (float)Math.Max(0, 0.0557 * X - 0.2040 * Y + 1.0570 * Z), 1f);
            }
        }

        static Color Blackbody(float T)
        {
            float u = Mathf.Clamp01((T - T0) / (T1 - T0)) * (N - 1);
            int i = Mathf.Min((int)u, N - 2);
            return Color.Lerp(table[i], table[i + 1], u - i);
        }
        static float Lum(Color c) { return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; }
        // (p265) how hot what shines in this colour is, K: by its green against its red
        static float HeatOf(Color c)
        {
            float q = c.g / Mathf.Max(c.r, 1e-6f);
            int lo = 28, hi = N - 1;                            // (1,390 K, under which a fire lights nothing)
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (table[m].g / Mathf.Max(table[m].r, 1e-9f) < q) lo = m; else hi = m; }
            return T0 + (T1 - T0) * hi / (N - 1);
        }

        Light Get(int i)
        {
            while (pool.Count <= i)
            {
                var go = new GameObject("SmokeLab light " + pool.Count);
                go.transform.parent = root.transform;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point; l.shadows = LightShadows.None; l.renderMode = LightRenderMode.Auto; l.enabled = false;
                pool.Add(l);
            }
            return pool[i];
        }

        // ((session 622), Tune.LampPixel) A blast's lamp is one the game may not leave out. It draws no more than so many lamps on an object in full (settings.cfg LIGHT_QUALITY, 8 as it comes) and the
        // rest not at all on the ground: round the pad and the runway those eight went to the floodlights, and the grass beside a fireball that lit its own smoke white stayed as black as the night, but for
        // the one piece of ground farther off that has no floodlights near it, which glowed orange up to its straight edge.
        void Set(int i, Vector3d world, float candela, Color colour, Vector3 ways = default(Vector3), Vector3d up = default(Vector3d), bool blast = false)
        {
            var l = Get(i);
            // far enough that it has fallen to half a percent of sunlight at the edge, within reason
            float range = Mathf.Clamp(Mathf.Sqrt(candela / (0.005f * SunLux)), 20f, 800f);
            float k = Gain * 25f * candela / (SunLux * range * range);
            float m = Mathf.Max(colour.r, Mathf.Max(colour.g, colour.b));
            l.transform.position = (Vector3)world;
            l.range = range; l.intensity = Mathf.Min(k, 8f);
            l.color = m > 0f ? new Color(colour.r / m, colour.g / m, colour.b / m, 1f) : Color.white;
            if (ways != Vector3.zero && up != Vector3d.zero)
            {
                l.cookie = Cookie(i, ways / candela);
                l.transform.rotation = Quaternion.FromToRotation(Vector3.up, (Vector3)up.normalized);
            }
            else l.cookie = null;
            l.enabled = k > 0.02f;
            var mode = blast && k > 0.04f && Tune.LampPixel > 0.5f ? LightRenderMode.ForcePixel : LightRenderMode.Auto;
            if (l.renderMode != mode) l.renderMode = mode;
        }

        // ---- (p267, Tune.LampTrue, session 622) a blast's lamp in the numbers the game shows its scene by
        // The game adds up its lights as the numbers it shows (no linear light: a lamp of .1 on ground that shows as 100 of 255 in the sun adds 10), and what is shown goes as
        // the light to 1/2.2. A fire's light was handed over as light: a tenth of the sun's, which is seen as a third of it, came as a tenth, and orange light, 1 to .17
        // to 0 in red, green and blue, as a blood red that is seen as 1 to .02. So the ground beside a fireball at night was black or deep red under smoke lit white. What the lamp
        // has to add is the difference between the scene with the fire's light and without it, both as shown: ((s^2.2 + E)^(1/2.2) - s) for each colour, s what
        // the game's sun and ambient come to there, E the fire's light against the sun's. By night that is near E^(1/2.2); in the sun, half of E and less.
        // The lamp falls off as 1 / (1 + 25 d2 / range2): its range and strength are those that give the right light under the fire and five times as far off.
        void SetTrue(int i, Vector3d world, Vector3 cd, Vector3 ways, Vector3d up, CelestialBody body, float wide)
        {
            var l = Get(i);
            float d1 = Mathf.Clamp(Mathf.Max(1.2f * Above(i, world, body), 1.5f * wide), 10f, 400f);
            Color own = Own(world, body);
            // (by night counted for more, as an engine's flame is (Window.NightOpen), if far less: the ground under a fireball was darker than it had been under the engines a second before)
            cd *= Mathf.Lerp(Mathf.Max(Tune.LampNight, 1f), 1f, Mathf.Clamp01(4f * Most(new Vector3(own.r, own.g, own.b))));
            Vector3 near = Shown(cd, d1, own);
            float top = Most(near), far = Most(Shown(cd, 5f * d1, own)), half = Most(Shown(0.5f * cd, d1, own));
            if (!(top > 0.012f)) { l.enabled = false; return; }
            float fall = Mathf.Clamp(top / Mathf.Max(far, 1e-6f), 1.5f, 24f);
            float range = Mathf.Clamp(5f * d1 * Mathf.Sqrt((25f - fall) / (fall - 1f)), 20f, 1200f);
            l.transform.position = (Vector3)world;
            l.range = range; l.intensity = Mathf.Min(top * (1f + 25f * d1 * d1 / (range * range)), 6f);
            l.color = new Color(near.x / top, near.y / top, near.z / top, 1f);
            if (ways != Vector3.zero && up != Vector3d.zero)
            {
                // (and what it sends each way, p199's cookie, as shown too)
                float p = Mathf.Clamp(Mathf.Log(top / Mathf.Max(half, 1e-6f), 2f), 0.4f, 1f), all = Lum(new Color(cd.x, cd.y, cd.z, 1f));
                l.cookie = Cookie(i, new Vector3(Mathf.Pow(Mathf.Clamp01(ways.x / all), p), Mathf.Pow(Mathf.Clamp01(ways.y / all), p), Mathf.Pow(Mathf.Clamp01(ways.z / all), p)));
                l.transform.rotation = Quaternion.FromToRotation(Vector3.up, (Vector3)up.normalized);
            }
            else l.cookie = null;
            l.enabled = true;
            var mode = Tune.LampPixel > 0.5f ? LightRenderMode.ForcePixel : LightRenderMode.Auto;
            if (l.renderMode != mode) l.renderMode = mode;
        }
        static float Most(Vector3 v) { return Mathf.Max(v.x, Mathf.Max(v.y, v.z)); }
        Vector3 Shown(Vector3 cd, float d, Color own)
        {
            float k = Gain / (SunLux * d * d);
            return new Vector3(Shown(cd.x * k, own.r), Shown(cd.y * k, own.g), Shown(cd.z * k, own.b));
        }
        static float Shown(float e, float own) { own = Mathf.Clamp(own, 0f, 4f); return Mathf.Max(Mathf.Pow(Mathf.Pow(own, 2.2f) + Mathf.Max(e, 0f), 1f / 2.2f) - own, 0f); }
        // what the game's own sun and ambient come to on level ground here, as shown
        static Color Own(Vector3d at, CelestialBody body)
        {
            Color a = RenderSettings.ambientLight;
            Light sun = Sun.Instance != null ? Sun.Instance.sunLight : null;
            float high = SunSin(at, body);
            if (sun == null || !sun.enabled || high <= 0f || body == null) return a;
            CelestialBody star = Planetarium.fetch != null ? Planetarium.fetch.Sun : null;
            float through = star == null ? 1f : Mathf.Clamp01(Overhead.At(body, at, (star.position - at).normalized).Sun);
            return a + sun.color * (sun.intensity * high * through);
        }
        // how high over the ground or the sea, m (looked up three times a second)
        readonly float[] aboveAt = { -9f, -9f, -9f, -9f, -9f, -9f, -9f, -9f }, above = new float[8];
        float Above(int i, Vector3d at, CelestialBody body)
        {
            if (body == null || i >= above.Length) return 50f;
            float now = UnityEngine.Time.time;
            if (now < aboveAt[i] || now - aboveAt[i] > 0.33f)
            {
                aboveAt[i] = now;
                above[i] = (float)Math.Max(body.GetAltitude(at) - Math.Max(body.TerrainAltitude(body.GetLatitude(at), body.GetLongitude(at), true), body.ocean ? 0.0 : double.MinValue), 0.0);
            }
            return above[i];
        }

        // ---- (p199) a blast's lamp sends each way what the fire sends that way
        // A cubemap cookie (the lamp turned so that its up is the blast's): by the angle from straight down, the measured
        // light straight down, 45 degrees down and level (SmokeLight.MeasureGlow), each over the lamp's own, linearly
        // between them, and the same above the level as below (what goes up lights nothing the lamp is for, and so the
        // cookie is the same whichever way up the cube's faces are laid). Every lit shader of the game's has the point
        // lamp's cookie in it (terrain, the space centre's scenery, parts: KSP_x64_Data's shaders, 2026-12-08); a lamp the
        // game draws per vertex ignores it and lights all ways at the lamp's full strength, as before p199.
        const int CookieSide = 16;
        static float[] cookieAngle;                         // each texel's angle from the vertical, degrees, face by face
        readonly List<Cubemap> cookies = new List<Cubemap>();
        readonly List<Vector3> cookieMade = new List<Vector3>();
        readonly List<float> cookieAt = new List<float>();
        Color[] cookieFace;

        Cubemap Cookie(int i, Vector3 share)
        {
            if (cookieAngle == null)
            {
                int s = CookieSide;
                cookieAngle = new float[6 * s * s];
                for (int f = 0; f < 6; f++)
                    for (int y = 0; y < s; y++)
                        for (int x = 0; x < s; x++)
                        {
                            float u = 2f * (x + 0.5f) / s - 1f, v = 2f * (y + 0.5f) / s - 1f, len = Mathf.Sqrt(1f + u * u + v * v);
                            // faces 2 and 3 look up and down; on the other four the rows go up the cube
                            float vertical = (f == 2 || f == 3 ? 1f : Mathf.Abs(v)) / len;
                            cookieAngle[(f * s + y) * s + x] = Mathf.Acos(Mathf.Clamp01(vertical)) * Mathf.Rad2Deg;
                        }
            }
            while (cookies.Count <= i)
            {
                var cm = new Cubemap(CookieSide, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "SmokeLab lamp cookie" };
                cookies.Add(cm); cookieMade.Add(new Vector3(-1f, -1f, -1f)); cookieAt.Add(-1f);
            }
            share = new Vector3(Mathf.Clamp01(share.x), Mathf.Clamp01(share.y), Mathf.Clamp01(share.z));
            Vector3 was = cookieMade[i];
            // ((session 614) and no oftener than every fourteenth of a second for a small change: made anew every frame of a fire it took the processor as long as all its sources)
            float other = Mathf.Abs(was.x - share.x) + Mathf.Abs(was.y - share.y) + Mathf.Abs(was.z - share.z), at = UnityEngine.Time.unscaledTime;
            if (other > 0.01f && (other > 0.15f || at - cookieAt[i] > 0.07f || at < cookieAt[i]))
            {
                cookieAt[i] = at;
                int s2 = CookieSide * CookieSide;
                if (cookieFace == null) cookieFace = new Color[s2];
                // (the four faces round it are alike, and the two over and under it)
                for (int two = 0; two < 2; two++)
                {
                    int from = two == 0 ? 0 : 2 * s2;
                    for (int p = 0; p < s2; p++)
                    {
                        float t = cookieAngle[from + p] * (1f / 45f), a = t <= 1f ? share.x + (share.y - share.x) * t : share.y + (share.z - share.y) * (t - 1f);
                        cookieFace[p].r = a; cookieFace[p].g = a; cookieFace[p].b = a; cookieFace[p].a = a;
                    }
                    for (int f = 0; f < 6; f++) if ((f == 2 || f == 3) == (two == 1)) cookies[i].SetPixels(cookieFace, (CubemapFace)f);
                }
                cookies[i].Apply(false, false);
                cookieMade[i] = share;
            }
            return cookies[i];
        }

        /// <summary>The luminous intensity (cd) of a flame of this kind leaving a nozzle of radius rE, so long, seen side-on: as plumeSegment in
        /// Kernels/shaders/plume.glsl adds it up; and its light's colour.</summary>
        internal static float Candela(Exhaust k, float rE, float len, out Color col)
        {
            if (table == null) Fill();
            float candela = 0f;
            const int seg = 6;
            col = Color.black;
            for (int s = 0; s < seg; s++)
            {
                float x = (s + 0.5f) / seg * len, sx = x / len, R = rE + k.FlameSpread * x;
                float kap = k.FlameKappa * rE * rE / (R * R) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, sx)));
                Color B = Blackbody(Mathf.Lerp(k.FlameT0, k.FlameT1, sx));
                float I = 2f * R * (len / seg) * Lum(B) * (1f - Mathf.Exp(-1.6f * kap * R));
                candela += I; col += B * (I / Mathf.Max(Lum(B), 1e-6f));
            }
            return candela;
        }
        internal static float Candela(Exhaust k, float rE, float len) { Color c; return Candela(k, rE, len, out c); }

        static float SunSin(Vector3d at, CelestialBody body)
        {
            CelestialBody sun = Planetarium.fetch != null ? Planetarium.fetch.Sun : null;
            return sun == null || body == null ? 1f : (float)Vector3d.Dot((at - body.position).normalized, (sun.position - at).normalized);
        }

        /// <summary>
        /// (session 615) A blast's fire as smoke outside its windows is lit by it (ClimbTrail.Draw): where, its light (cd), how wide the ball about is (a 2,300 K surface a third of it
        /// showing, as Formula's), and what of that light it sends straight down, 45 degrees down and level (w: which way is up is the drawer's). Until then the column a rocket had
        /// just left stood slate grey under its fireball, beside a launch cloud lit up by it.
        /// </summary>
        public struct Fire { public Vector3d At, Up; public Vector3 Cd, Ways; public float R; }
        public static readonly List<Fire> Fires = new List<Fire>();
        /// <summary>((0.14.4)) The engines' flames drawn by the simulated air, for the trails near them: At the nozzle, Up the way the jet goes, R how long it is, Ways.x its nozzle's radius, Cd its light by day (Tubes.Fired).</summary>
        public static readonly List<Fire> Flames = new List<Fire>();

        /// <summary>Once a frame: the merged jets (world space) and the live blasts.</summary>
        public void Update(List<Jet> jets, List<Blast> blasts, CelestialBody body)
        {
            int n = 0;
            Fires.Clear(); Flames.Clear();
            if (Gain > 0f)
            {
                foreach (var j in jets)
                {
                    if (n >= 4) break;
                    var k = j.Kind;
                    float rE = j.ExitRadius, len = k.FlameLength * 2f * rE;
                    Color col;
                    float candela = Candela(k, rE, len, out col);
                    Flames.Add(new Fire { At = j.Pos, Up = (Vector3d)j.Dir, R = len, Ways = new Vector3(rE, 0f, 0f), Cd = new Vector3(col.r, col.g, col.b) });
                    // ((0.14.4) by night as the smoke is lit by it: Window.NightOpen)
                    Set(n++, j.Pos + (Vector3d)(j.Dir * (0.3f * len)), candela * Window.NightOpen(SunSin(j.Pos, body)), col);
                }
                lit.Clear();
                foreach (var b in blasts)
                {
                    if (n >= 6 && Fires.Count >= 4) break;
                    if (b.Owner == null || b.Body != body) continue;
                    Vector3d up = (b.World - b.Body.position).normalized;
                    float formula = Formula(b, out Vector3d formulaAt);
                    if (Tune.GlowLight > 0.5f)
                    {
                        // (p97) the lamp as the fire drawn has it: the light measured in the window that holds the fire
                        // (glow.comp), from the middle of where it comes from. One lamp a window, whatever number of
                        // blasts burn in it; none until the first measure is back (a few frames), nor once the window
                        // has stopped being measured (asleep, or gone).
                        if (lit.Contains(b.Owner)) continue;
                        lit.Add(b.Owner);
                        var L = b.Owner.Light;
                        if (L.GlowGot < 0 || UnityEngine.Time.frameCount - L.GlowGot > 45) { Said(b, 0f, formula, 0.0); continue; }
                        // ((session 613) let down no faster than by e in GlowHold seconds: where a fire goes over from one window to another its first
                        // measures there are short of it for a few frames, and the whole scene round it dipped)
                        float left = L.GlowShownAt >= 0f ? Mathf.Exp(-Mathf.Max(UnityEngine.Time.time - L.GlowShownAt, 0f) / GlowHold) : 0f;
                        Vector3 now = L.Glow, was = left * L.GlowShown, turned = new Vector3(L.GlowDown, L.GlowSlope, L.GlowSide), turnedWas = left * L.GlowShownWays;
                        float cdNow = Lum(new Color(now.x, now.y, now.z, 1f)), cdWas = Lum(new Color(was.x, was.y, was.z, 1f));
                        // (and its place by how much of the light was there before: a flash many times as bright is where it is at once)
                        L.GlowPlace = cdNow > 0f ? Vector3.Lerp(L.GlowAt, L.GlowPlace, left * Mathf.Clamp01(cdWas / cdNow)) : cdWas > 0f ? L.GlowPlace : L.GlowAt;
                        L.GlowShown = cdWas > cdNow ? was : now; L.GlowShownWays = Vector3.Max(turned, turnedWas); L.GlowShownAt = UnityEngine.Time.time;
                        var g = new Color(L.GlowShown.x, L.GlowShown.y, L.GlowShown.z, 1f);
                        float cd = Lum(g);
                        Vector3d at = b.Owner.WinToWorld(L.GlowPlace);
                        Said(b, cd, formula, Vector3d.Dot(at - b.World, up), L);
                        // (p199: the cookie spreads it by the angle, from the measures straight down, 45 degrees down and level)
                        Vector3 ways = Tune.GlowWays > 0.5f ? L.GlowShownWays : Vector3.zero;
                        if (cd > 0f) Fires.Add(new Fire { At = at, Up = up, Cd = L.GlowShown, Ways = L.GlowShownWays / cd, R = 0.5f * Mathf.Sqrt(cd / (0.33f * Lum(Blackbody(Tune.FireSkin > 0f ? HeatOf(g) : 2300f)) * Mathf.PI * 0.25f)) });
                        if (cd > 0f && n < 6) { if (Tune.LampTrue > 0.5f) SetTrue(n++, at, L.GlowShown, ways, up, body, Fires.Count > 0 ? Fires[Fires.Count - 1].R : 0f); else Set(n++, at, cd, g, ways, up, true); }
                        continue;
                    }
                    if (Tune.GlowLight < -0.5f) { Said(b, 0f, formula, 0.0); continue; }
                    Said(b, formula, formula, Vector3d.Dot(formulaAt - b.World, up));
                    if (n < 6) Set(n++, formulaAt, formula, Blackbody(2300f), blast: true);
                }
            }
            for (int i = n; i < pool.Count; i++) pool[i].enabled = false;
        }

        const float GlowHold = 0.15f;
        readonly HashSet<Window> lit = new HashSet<Window>();

        /// <summary>
        /// The lamp as it was set until p97 (and with Tune.GlowLight 0): a fireball, a 2,300 K surface, about a third of
        /// it showing through its own soot, growing to its full size over the first tenth of its burning time and fading
        /// over the rest, rising at 20 m/s. Its burning time is High's (1968) for a fireball of propellant in air.
        /// </summary>
        static float Formula(Blast b, out Vector3d at)
        {
            float burn = 0.30f * Mathf.Pow(b.Mass, 0.32f), d = b.FireballDiameter;
            float grow = Mathf.Clamp01(b.Age / (0.1f * burn) + 0.15f), fade = Mathf.Exp(-b.Age / burn);
            Vector3d up = (b.World - b.Body.position).normalized;
            at = b.World + up * (0.35 * d * grow + 20.0 * b.Age);
            return 0.33f * Lum(Blackbody(2300f)) * Mathf.PI * 0.25f * d * d * grow * grow * fade;
        }

        // For the log, a blast's lamp every quarter of a second of its first fifteen: what was measured and what the
        // formula would have had, for the light's curve against the fire's (ksp/build/lamp_curve.py).
        readonly Dictionary<Blast, int> said = new Dictionary<Blast, int>();
        void Said(Blast b, float cd, float formula, double up, SmokeLight L = null)
        {
            if (b.Age > 15f || !VolumetricExplosions.Lab.Chatty) return;
            int q = Mathf.FloorToInt(b.Age / 0.25f);
            if (said.TryGetValue(b, out int last) && last >= q) return;
            if (said.Count > 64) said.Clear();
            said[b] = q;
            // (p199: with the measure, its parts: the six ways' mean, p97's lamp; what goes down, 45 degrees down, level
            // and up; with GlowWays 1 the lamp is the greatest of the first three, the cookie the rest)
            string parts = L == null || L.GlowGot < 0 ? "" : "; the six ways' mean " + Lum(new Color(L.GlowMean.x, L.GlowMean.y, L.GlowMean.z, 1f)).ToString("0.###E+0")
                           + ", down " + L.GlowDown.ToString("0.###E+0") + ", 45 down " + L.GlowSlope.ToString("0.###E+0") + ", level "
                           + L.GlowSide.ToString("0.###E+0") + ", up " + L.GlowUp.ToString("0.###E+0") + (Tune.GlowWays > 0.5f ? ", by the angle" : "");
            Debug.Log("[SmokeLab] the blast's lamp: " + b.Mass.ToString("F0") + " kg at " + b.Age.ToString("F2") + " s: " + cd.ToString("0.###E+0")
                      + " cd, the formula's " + formula.ToString("0.###E+0") + " cd, " + up.ToString("F0") + " m up"
                      + (Tune.GlowLight > 0.5f ? " (measured" + parts + ")" : Tune.GlowLight < -0.5f ? " (none)" : " (the formula)"));
        }

        public void Release()
        {
            if (root != null) UnityEngine.Object.Destroy(root);
            foreach (var cm in cookies) if (cm != null) UnityEngine.Object.Destroy(cm);
            cookies.Clear(); cookieMade.Clear(); cookieAt.Clear();
        }
    }
}
