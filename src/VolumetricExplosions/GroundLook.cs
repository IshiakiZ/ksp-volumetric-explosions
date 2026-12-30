using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VolumetricExplosions
{
    /// <summary>
    /// ((0.14.4), since 2026-12-27) The ground's own colour as it is drawn, whatever draws it: the game's terrain shader, Parallax's, a planet pack's
    /// textures on a world nobody here has heard of.
    ///
    /// The terrain's meshes have a colour at every corner, and dust and scars went by that. But a terrain shader takes it only for a
    /// start: Parallax lays pictures of its own over it and lets the corners' colour through as much as its maker chose. On the Mun
    /// the two are much alike; on Minmus with Parallax the corners say a mauve grey and the ground is drawn mint green, and a blast
    /// there raised mauve dust.
    ///
    /// So it is looked at. A camera of eight by eight pixels stands over the place, sees the terrain and nothing else, straight
    /// down, and is drawn once, with every lamp kept off the terrain and a plain white light from all round for just that picture:
    /// what it sees then is the ground's colour and no sun, sky, shadow or film. It is read back without waiting. Taken under the
    /// craft as it comes near the ground, before anything has happened there, and kept by place; from one place to the next the
    /// corners' colours carry it (what the look showed over what the corners said there, colour by colour).
    ///
    /// Parallax fetches a world's pictures as the craft comes to it, and until they are there its ground is drawn white: a craft
    /// set down on Minmus was looked at a tenth of a second after it came, and its dust was white over mint ground. So a look in
    /// the first seconds at a world, and any that shows plain white, is taken again until two agree.
    /// </summary>
    public static class GroundLook
    {
        const int Side = 8, Most = 24, Layer = 15;
        /// <summary>Metres: the patch seen, how high the camera stands over it, how near a look is the place's own, how far one is carried by the corners' colours.</summary>
        const float Wide = 12f, Above = 60f, Near = 300f, Carried = 60000f;
        /// <summary>Seconds: for how long after coming to a world a look is to be taken again, and how soon; how many are taken of one place at most.</summary>
        const float New = 12f, Again = 3f;
        const int Times = 6;

        sealed class Place { public CelestialBody body; public double lat, lon; public Color seen, corners, last; public bool hasCorners, there, sure; public float asked; public int times; }

        static readonly List<Place> places = new List<Place>();
        static Camera eye;
        static RenderTexture picture;
        static Texture2D back;
        static bool failed;
        static int looks;
        static double took;
        static CelestialBody at;
        static float came;

        /// <summary>(For the development build: false, as before there was any of this.)</summary>
        public static bool On = true;

        /// <summary>
        /// The colour the ground is drawn in at a place of a world (world space), without light on it. False where nothing has been
        /// looked at near enough yet, or the terrain there cannot be told from the last look's.
        /// </summary>
        public static bool At(CelestialBody body, Vector3d world, out Color seen)
        {
            seen = Color.grey;
            if (!On || body == null) return false;
            Place best = null;
            double nearest = Carried * (double)Carried;
            double lat = body.GetLatitude(world), lon = body.GetLongitude(world);
            foreach (Place p in places)
            {
                if (!p.there || p.body != body) continue;
                double d = Apart2(p, lat, lon);
                if (d < nearest) { nearest = d; best = p; }
            }
            if (best == null) return false;
            if (nearest < Near * Near) { seen = best.seen; return true; }
            if (best.hasCorners && Plan.TerrainColour(body, world, out Color here))
            {
                seen = new Color(Carry(best.seen.r, best.corners.r, here.r), Carry(best.seen.g, best.corners.g, here.g), Carry(best.seen.b, best.corners.b, here.b), 1f);
                return true;
            }
            if (nearest < 25e6) { seen = best.seen; return true; }
            return false;
        }

        static float Carry(float seen, float corners, float here) => Mathf.Clamp01(here * Mathf.Clamp(seen / Mathf.Max(corners, 0.02f), 0.2f, 5f));

        /// <summary>How far a place looked at is from another of its world, along the ground, metres, squared.</summary>
        static double Apart2(Place p, double lat, double lon)
        {
            const double deg = Math.PI / 180.0;
            double north = (lat - p.lat) * deg * p.body.Radius, east = lon - p.lon;
            east -= 360.0 * Math.Round(east / 360.0);
            east *= deg * p.body.Radius * Math.Cos(lat * deg);
            return north * north + east * east;
        }

        /// <summary>Whether the terrain under a place is drawn by another mod's shader than the game's own.</summary>
        public static bool Repainted(Vector3 world, Vector3 up)
        {
            if (!Physics.Raycast(world + up * 60f, -up, out RaycastHit hit, 400f, 1 << Layer, QueryTriggerInteraction.Ignore)) return false;
            PQ quad = hit.collider != null ? hit.collider.GetComponent<PQ>() : null;
            Material m = quad != null && quad.meshRenderer != null ? quad.meshRenderer.sharedMaterial : null;
            return m != null && m.shader != null && m.shader.name.IndexOf("Parallax", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>(Once in a while, in flight.) A look at the ground under the craft where there has been none near.</summary>
        internal static void Tick()
        {
            if (!On || failed || !FlightGlobals.ready) return;
            Vessel v = FlightGlobals.ActiveVessel;
            if (v == null || v.packed || v.mainBody == null || v.mainBody.pqsController == null) return;
            CelestialBody body = v.mainBody;
            if (body != at) { at = body; came = Time.unscaledTime; }
            double high = v.altitude - v.terrainAltitude;
            if (high > 4000.0 || v.altitude > 30000.0 || (body.ocean && v.terrainAltitude < 0.0)) return;
            // (a craft going fast is looked under every few kilometres, one standing or landing where it is)
            double apart = Math.Max(Near, Math.Min(5000.0, v.srfSpeed * 8.0));
            Place again = null;
            foreach (Place p in places)
            {
                if (p.body != body) continue;
                double far = Apart2(p, v.latitude, v.longitude);
                if (far > apart * apart) continue;
                float ago = Time.unscaledTime - p.asked;
                if (p.times > 0 && !p.sure && far < Near * Near) { if (ago < Again) return; again = p; continue; }
                if (p.there || ago < 20f) return;
            }
            Vector3 up = (Vector3)(v.CoMD - body.position).normalized;
            if (!Physics.Raycast((Vector3)v.CoMD + up * 5f, -up, out RaycastHit hit, 4500f, 1 << Layer, QueryTriggerInteraction.Ignore)) return;
            // (paving, a lawn of the space centre, a building: not the terrain. Beside it, then, where the terrain may be)
            if (!Terrain(hit))
            {
                Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 beside = hit.point + (Quaternion.AngleAxis(97f * (Time.frameCount % 11), up) * side) * 180f;
                if (!Physics.Raycast(beside + up * 200f, -up, out hit, 400f, 1 << Layer, QueryTriggerInteraction.Ignore) || !Terrain(hit)) return;
            }
            Look(body, hit.point, up, again);
        }

        static bool Terrain(RaycastHit hit) => hit.collider != null && hit.collider.GetComponent<PQ>() != null;

        static readonly List<KeyValuePair<Light, int>> lamps = new List<KeyValuePair<Light, int>>();

        /// <summary>One look, straight down at the terrain round a point on it.</summary>
        static void Look(CelestialBody body, Vector3 point, Vector3 up, Place again)
        {
            Place place = again ?? new Place { body = body, lat = body.GetLatitude((Vector3d)point), lon = body.GetLongitude((Vector3d)point) };
            place.asked = Time.unscaledTime;
            place.hasCorners = Plan.TerrainColour(body, (Vector3d)point, out place.corners);
            if (again == null)
            {
                // (one asked for here before that never came goes; and of too many, the oldest)
                for (int k = places.Count - 1; k >= 0; k--) if (places[k].body == body && !places[k].there && Apart2(places[k], place.lat, place.lon) < Near * Near) places.RemoveAt(k);
                if (places.Count >= Most) places.RemoveAt(0);
                places.Add(place);
            }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            AmbientMode mode = RenderSettings.ambientMode;
            Color sky = RenderSettings.ambientSkyColor, equator = RenderSettings.ambientEquatorColor, ground = RenderSettings.ambientGroundColor;
            float strong = RenderSettings.ambientIntensity, mirrored = RenderSettings.reflectionIntensity;
            SphericalHarmonicsL2 probe = RenderSettings.ambientProbe;
            bool fog = RenderSettings.fog;
            lamps.Clear();
            try
            {
                Eye();
                eye.transform.position = point + up * Above;
                eye.transform.rotation = Quaternion.LookRotation(-up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right);
                foreach (LightType kind in new[] { LightType.Directional, LightType.Point, LightType.Spot })
                    foreach (Light l in Light.GetLights(kind, Layer))
                        if (l != null && (l.cullingMask & (1 << Layer)) != 0) { lamps.Add(new KeyValuePair<Light, int>(l, l.cullingMask)); l.cullingMask &= ~(1 << Layer); }
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.white;
                RenderSettings.reflectionIntensity = 0f;
                RenderSettings.fog = false;
                eye.Render();
            }
            catch (Exception ex) { failed = true; Addon.Log("the ground's colour cannot be looked at (" + ex.Message + "): the dust goes by the terrain's own"); }
            finally
            {
                foreach (KeyValuePair<Light, int> l in lamps) if (l.Key != null) l.Key.cullingMask = l.Value;
                lamps.Clear();
                RenderSettings.fog = fog;
                RenderSettings.reflectionIntensity = mirrored;
                RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = equator; RenderSettings.ambientGroundColor = ground;
                RenderSettings.ambientIntensity = strong;
                RenderSettings.ambientMode = mode;
                RenderSettings.ambientProbe = probe;
            }
            if (failed) return;
            looks++;
            if (SystemInfo.supportsAsyncGPUReadback)
                AsyncGPUReadback.Request(picture, 0, TextureFormat.RGBA32, r => { if (!r.hasError) Seen(place, r.GetData<Color32>().ToArray()); else places.Remove(place); });
            else
            {
                // (OpenGL: read at once, the game waiting for the card; a look is taken once in hundreds of metres)
                RenderTexture was = RenderTexture.active;
                RenderTexture.active = picture;
                if (back == null) back = new Texture2D(Side, Side, TextureFormat.RGBA32, false);
                back.ReadPixels(new Rect(0, 0, Side, Side), 0, 0, false);
                RenderTexture.active = was;
                Seen(place, back.GetPixels32());
            }
            took += clock.Elapsed.TotalMilliseconds;
        }

        static void Eye()
        {
            if (picture == null || !picture.IsCreated())
            {
                picture = new RenderTexture(Side, Side, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default) { name = "the ground's colour", antiAliasing = 1, filterMode = FilterMode.Point };
                picture.Create();
            }
            if (eye == null)
            {
                var go = new GameObject("the ground's colour");
                UnityEngine.Object.DontDestroyOnLoad(go);
                eye = go.AddComponent<Camera>();
                eye.enabled = false;
                eye.orthographic = true;
                eye.orthographicSize = Wide * 0.5f;
                eye.aspect = 1f;
                eye.nearClipPlane = 1f; eye.farClipPlane = Above * 3f;
                eye.cullingMask = 1 << Layer;
                eye.clearFlags = CameraClearFlags.SolidColor;
                eye.backgroundColor = new Color(0f, 0f, 0f, 0f);
                eye.renderingPath = RenderingPath.Forward;
                eye.allowHDR = false; eye.allowMSAA = false; eye.useOcclusionCulling = false;
                eye.depthTextureMode = DepthTextureMode.None;
            }
            eye.targetTexture = picture;
        }

        /// <summary>What a look showed: the mean of the pixels with ground in them, if most have it.</summary>
        static void Seen(Place place, Color32[] px)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (Color32 c in px)
            {
                if (c.r + c.g + c.b < 6) continue;
                sum += new Vector3(c.r, c.g, c.b) / 255f;
                n++;
            }
            if (n < px.Length / 2) { place.asked = Time.unscaledTime; return; }
            sum /= n;
            var now = new Color(sum.x, sum.y, sum.z, 1f);
            // (plain white: pictures that have not come yet, or snow, which is the same three seconds later)
            bool white = Mathf.Min(now.r, Mathf.Min(now.g, now.b)) > 0.97f;
            bool agree = place.times > 0 && Mathf.Abs(now.r - place.last.r) + Mathf.Abs(now.g - place.last.g) + Mathf.Abs(now.b - place.last.b) < 0.06f;
            place.last = now;
            place.times++;
            place.sure = agree || place.times >= Times || (!white && Time.unscaledTime - came > New);
            if (white && !place.sure) { place.there = false; return; }
            bool same = place.there && agree;
            place.seen = now;
            place.there = true;
            if (looks <= 9 && !same)
                Addon.Log("the ground of " + place.body.bodyName + " as it is drawn: " + Say(place.seen) + (place.hasCorners ? "; its terrain's own colour " + Say(place.corners) : "") + " (" + took.ToString("F1") + " ms in " + looks + " looks)");
        }

        static string Say(Color c) => c.r.ToString("F2") + " " + c.g.ToString("F2") + " " + c.b.ToString("F2");

        internal static void Forget() { places.Clear(); at = null; }
    }

    /// <summary>What takes the looks: twice a second, in flight.</summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class GroundLooker : MonoBehaviour
    {
        float next;

        void Start() { next = Time.unscaledTime + 1.5f; }

        void LateUpdate()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            GroundLook.Tick();
        }
    }
}
