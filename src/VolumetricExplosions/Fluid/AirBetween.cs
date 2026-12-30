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
    /// </summary>
    internal static class AirBetween
    {
        // What a metre of the Earth's air at sea level takes out of red, green and blue: the air's own scattering (Rayleigh's at
        // 680, 550 and 440 nm: 5.8, 13.5 and 33.1 a million metres) and a clear day's haze with it (15, grey). All but 1/e of
        // green is gone in 35 km of it (the old engine's: 30, Layers.HazeReach).
        static readonly Vector3 beta = new Vector3(20.8e-6f, 28.5e-6f, 48.1e-6f);

        static int seen = -1;
        static Vector4 par;                     // view.comp's uAirPar: x the air's density at sea level over the Earth's, y the height it thins to 1/e in, z the camera's height
        static Vector3 up = Vector3.up, light;
        static CelestialBody known;
        static float knownRho, knownThin;

        /// <summary>Hand a picture's program the air before it; toFrame turns a direction of the game's world into the program's frame.</summary>
        public static void Set(Kernel k, Vector3 camera, Func<Vector3, Vector3> toFrame)
        {
            Look(camera);
            k.V("uAirPar", par);
            if (par.x <= 0f) return;
            k.V("uAirUp", toFrame(up).normalized).V("uAirBeta", beta * Mathf.Max(Tune.AirHaze, 0f)).V("uAirLight", light);
        }

        static void Look(Vector3 camera)
        {
            if (seen == Time.frameCount) return;
            seen = Time.frameCount;
            par = Vector4.zero;
            var body = FlightGlobals.currentMainBody;
            if (body == null || !body.atmosphere || !VolumetricExplosions.Settings.Haze || Tune.AirHaze <= 0f) return;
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
            Window.SunAndSky(sinEl, 101325f, out sunE, out zen, out hor);
            light = hor;
            par = new Vector4(knownRho, knownThin, (float)Math.Max(u.magnitude - body.Radius, 0.0), 0f);
        }

        static double Dense(CelestialBody body, double alt)
        {
            return body.GetDensity(body.GetPressure(alt), Math.Max(body.GetTemperature(alt), 60.0));
        }
    }
}
