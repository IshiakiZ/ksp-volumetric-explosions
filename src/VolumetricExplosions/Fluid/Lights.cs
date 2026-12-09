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

        void Set(int i, Vector3d world, float candela, Color colour, Vector3 ways = default(Vector3), Vector3d up = default(Vector3d))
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
                cookies.Add(cm); cookieMade.Add(new Vector3(-1f, -1f, -1f));
            }
            share = new Vector3(Mathf.Clamp01(share.x), Mathf.Clamp01(share.y), Mathf.Clamp01(share.z));
            Vector3 was = cookieMade[i];
            if (Mathf.Abs(was.x - share.x) + Mathf.Abs(was.y - share.y) + Mathf.Abs(was.z - share.z) > 0.01f)
            {
                int s2 = CookieSide * CookieSide;
                if (cookieFace == null) cookieFace = new Color[s2];
                for (int f = 0; f < 6; f++)
                {
                    for (int p = 0; p < s2; p++)
                    {
                        float deg = cookieAngle[f * s2 + p];
                        float a = deg <= 45f ? Mathf.Lerp(share.x, share.y, deg / 45f) : Mathf.Lerp(share.y, share.z, (deg - 45f) / 45f);
                        cookieFace[p] = new Color(a, a, a, a);
                    }
                    cookies[i].SetPixels(cookieFace, (CubemapFace)f);
                }
                cookies[i].Apply(false, false);
                cookieMade[i] = share;
            }
            return cookies[i];
        }

        /// <summary>Once a frame: the merged jets (world space) and the live blasts.</summary>
        public void Update(List<Jet> jets, List<Blast> blasts, CelestialBody body)
        {
            int n = 0;
            if (Gain > 0f)
            {
                foreach (var j in jets)
                {
                    if (n >= 4) break;
                    var k = j.Kind;
                    float rE = j.ExitRadius, len = k.FlameLength * 2f * rE, candela = 0f;
                    Color col = Color.black;
                    const int seg = 6;
                    for (int s = 0; s < seg; s++)                  // as plumeSegment in proto/shaders/plume.glsl
                    {
                        float x = (s + 0.5f) / seg * len, sx = x / len, R = rE + k.FlameSpread * x;
                        float kap = k.FlameKappa * rE * rE / (R * R) * (1f - Mathf.SmoothStep(0.65f, 1f, sx));
                        Color B = Blackbody(Mathf.Lerp(k.FlameT0, k.FlameT1, sx));
                        float I = 2f * R * (len / seg) * Lum(B) * (1f - Mathf.Exp(-1.6f * kap * R));
                        candela += I; col += B * (I / Mathf.Max(Lum(B), 1e-6f));
                    }
                    Set(n++, j.Pos + (Vector3d)(j.Dir * (0.3f * len)), candela, col);
                }
                lit.Clear();
                foreach (var b in blasts)
                {
                    if (n >= 6) break;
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
                        var g = new Color(L.Glow.x, L.Glow.y, L.Glow.z, 1f);
                        float cd = Lum(g);
                        Vector3d at = b.Owner.WinToWorld(L.GlowAt);
                        Said(b, cd, formula, Vector3d.Dot(at - b.World, up), L);
                        // (p199: the cookie spreads it by the angle, from the measures straight down, 45 degrees down and level)
                        Vector3 ways = Tune.GlowWays > 0.5f ? new Vector3(L.GlowDown, L.GlowSlope, L.GlowSide) : Vector3.zero;
                        if (cd > 0f) Set(n++, at, cd, g, ways, up);
                        continue;
                    }
                    if (Tune.GlowLight < -0.5f) { Said(b, 0f, formula, 0.0); continue; }
                    Said(b, formula, formula, Vector3d.Dot(formulaAt - b.World, up));
                    Set(n++, formulaAt, formula, Blackbody(2300f));
                }
            }
            for (int i = n; i < pool.Count; i++) pool[i].enabled = false;
        }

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
            cookies.Clear(); cookieMade.Clear();
        }
    }
}
