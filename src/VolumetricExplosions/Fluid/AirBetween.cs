using System;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// (0.14.4) The air between the camera and far smoke, for the picture pass (view.comp, airLeft) and the missile trails
    /// drawn alone (trails.comp): it takes some of the light out of what is seen through it, the more of its blue, and puts in
    /// the sky's own. The old engine's sheet has done it since 0.12.0 (Layers, _VolAir); this engine's smoke stayed black nine
    /// kilometres off, beside buildings the same air had made blue (session 603). The player's switch is that one's
    /// (Settings.Haze, "Far smoke paled by the air"); Tune.AirHaze how much of it.
    ///
    /// ((0.14.4), 2026-12-28) And the weather in that air: Natural Light's veil of rain, snow, fog and dust, whose numbers it hands to every
    /// shader (its Veil.cs; Natural Weather's clouds and Natural Ocean's sea take them). The game's picture has that veil over all that is
    /// behind the smoke, and the smoke is laid on after: so it takes its own, by its own distance. The veil's light is told as the scene is
    /// drawn, before a film develops it, and the smoke is laid on the finished picture by a film of its own: so that light is developed here as the
    /// scene's will be (Natural Light's film, by the numbers it says: _NaturalLightFilm) and taken back through the smoke's own. Then smoke
    /// that far in the fog that nothing of it is left comes out as the fog beside it.
    /// </summary>
    internal static class AirBetween
    {
        // What a metre of the Earth's air at sea level takes out of red, green and blue: the air's own scattering (Rayleigh's at
        // 680, 550 and 440 nm: 5.8, 13.5 and 33.1 a million metres) and a clear day's haze with it (15, grey). All but 1/e of
        // green is gone in 35 km of it (the old engine's: 30, Layers.HazeReach).
        static readonly Vector3 beta = new Vector3(20.8e-6f, 28.5e-6f, 48.1e-6f);

        static readonly int idVeilAir = Shader.PropertyToID("_WeatherVeilAir"), idVeilColour = Shader.PropertyToID("_WeatherVeilColour"), idVeilTo = Shader.PropertyToID("_WeatherVeilSun"),
            idVeilSun = Shader.PropertyToID("_WeatherVeilSunColour"), idFilm = Shader.PropertyToID("_NaturalLightFilm");
        static Vector4 veil, veilSun;
        static Vector3 veilTo, veilLight;

        static int seen = -1;
        static Vector4 par;                     // view.comp's uAirPar: x the air's density at sea level over the Earth's, y the height it thins to 1/e in, z the camera's height
        static Vector3 up = Vector3.up, light;
        static CelestialBody known;
        static float knownRho, knownThin;

        /// <summary>Hand a picture's program the air before it; toFrame turns a direction of the game's world into the program's frame.</summary>
        public static void Set(Kernel k, Vector3 camera, Func<Vector3, Vector3> toFrame)
        {
            Look(camera);
            k.V("uAirPar", par).V("uVeil", veil);
            if (par.x <= 0f && veil.x <= 0f) return;
            k.V("uAirUp", toFrame(up).normalized).V("uAirBeta", beta * Mathf.Max(Tune.AirHaze, 0f)).V("uAirLight", light);
            k.V("uVeilTo", veil.x > 0f ? toFrame(veilTo).normalized : Vector3.up).V("uVeilLight", veilLight).V("uVeilSun", veilSun);
        }

        /// <summary>No air at all before it (a picture for another to lay in, which takes it).</summary>
        public static void None(Kernel k) { k.V("uAirPar", Vector4.zero).V("uVeil", Vector4.zero); }

        /// <summary>The weather in the air, as Natural Light draws it just now.</summary>
        static void Veiled()
        {
            veil = Vector4.zero;
            Vector4 air = Shader.GetGlobalVector(idVeilAir);
            if (Tune.AirVeil <= 0f || !(air.x > 0f) || air.x > 1f) return;
            Vector4 own = Shader.GetGlobalVector(idVeilColour), to = Shader.GetGlobalVector(idVeilTo), sun = Shader.GetGlobalVector(idVeilSun);
            veilTo = new Vector3(to.x, to.y, to.z);
            if (veilTo.sqrMagnitude < 0.25f) return;
            veil = new Vector4(air.x * Tune.AirVeil, air.y, Mathf.Max(air.z, 1f), to.w);
            Vector4 film = Shader.GetGlobalVector(idFilm);
            veilLight = new Vector3(Light(own.x, film), Light(own.y, film), Light(own.z, film));
            Vector3 both = new Vector3(Light(own.x + sun.x, film), Light(own.y + sun.y, film), Light(own.z + sun.z, film)) - veilLight;
            veilSun = new Vector4(Mathf.Max(both.x, 0f), Mathf.Max(both.y, 0f), Mathf.Max(both.z, 0f), sun.w);
        }

        /// <summary>The light (cd/m2) that the smoke's own film shows as the scene's shows this number of its picture.</summary>
        static float Light(float drawn, Vector4 film)
        {
            return Window.Unfilm(Mathf.Clamp01(Developed(Mathf.GammaToLinearSpace(Mathf.Clamp(drawn, 0f, 8f)), film))) / (0.6f / (1.2f * Mathf.Pow(2f, SmokeFlight.S.Ev100 - Overhead.FilmOpened())));
        }

        /// <summary>
        /// What Natural Light's film makes of a light in the scene (1: white in the sun): its exposure, its contrast (Unity's: a power about
        /// 0.18) and its curve (1 Unity's "Neutral"; 2 its ACES, by the smoke's own likeness of it); as it is where none is at work.
        /// </summary>
        internal static float Developed(float r, Vector4 film)
        {
            if (film.x < 0.5f) return r;
            r *= Mathf.Pow(2f, film.y);
            r = 0.18f * Mathf.Pow(Mathf.Max(r, 0f) / 0.18f, 1f + film.z);
            if (film.w > 1.5f) return r * (2.51f * r + 0.03f) / (r * (2.43f * r + 0.59f) + 0.14f);
            if (film.w < 0.5f) return r;
            const float white = 1.3134f;
            return (Neutral(r * white)) * white;
        }
        static float Neutral(float x) { return (x * (0.2f * x + 0.24f * 0.29f) + 0.272f * 0.02f) / (x * (0.2f * x + 0.29f) + 0.272f * 0.3f) - 0.02f / 0.3f; }

        static void Look(Vector3 camera)
        {
            if (seen == Time.frameCount) return;
            seen = Time.frameCount;
            par = veil = Vector4.zero;
            var body = FlightGlobals.currentMainBody;
            if (body == null || !body.atmosphere || !VolumetricExplosions.Settings.Haze) return;
            up = (camera - (Vector3)body.position).normalized;
            Veiled();
            if (Tune.AirHaze <= 0f) return;
            if (known != body)
            {
                double deep = Math.Max(0.1 * body.atmosphereDepth, 1000.0), low = Dense(body, 0.0), high = Math.Max(Dense(body, deep), 1e-9);
                knownRho = (float)(low / 1.225);
                knownThin = low > high ? Mathf.Clamp((float)(deep / Math.Log(low / high)), 500f, 200000f) : 8000f;
                known = body;
            }
            Vector3d at = camera, u = at - body.position;
            up = (Vector3)u.normalized;
            // (the light of air so deep that nothing shows through is the sky's at the horizon, whatever the air's own depth here)
            Vector3 sunE, zen, hor;
            float sinEl = Planetarium.fetch != null && Planetarium.fetch.Sun != null ? (float)Vector3d.Dot((Planetarium.fetch.Sun.position - at).normalized, u.normalized) : 0f;
            Vector3 far;
            Overhead.Shade under = Planetarium.fetch != null && Planetarium.fetch.Sun != null ? Overhead.At(body, at, Planetarium.fetch.Sun.position) : Overhead.Shade.Open;
            Window.SunAndSky(sinEl, 101325f, under, out sunE, out zen, out hor, out far, body);       // ((0.14.4) under the weather's clouds: grey)
            light = far;
            par = new Vector4(knownRho, knownThin, (float)Math.Max(u.magnitude - body.Radius, 0.0), 0f);
        }

        static double Dense(CelestialBody body, double alt)
        {
            return body.GetDensity(body.GetPressure(alt), Math.Max(body.GetTemperature(alt), 60.0));
        }
    }
}
