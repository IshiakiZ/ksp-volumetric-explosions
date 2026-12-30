using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// (p235, 2026-12-18, Tune.SeaFoamField) The white water a blast at sea leaves on the sea's face, as a field over the sea that
    /// what the blast does feeds and that fades by itself (seafoam.comp), in place of the disc set by the clock (p169e,
    /// Flight.SeaFoamOn, view.comp uFoam*: so wide, white at once, greyer by a time, gone by a time, whatever the blast did). The
    /// owner, 2026-12-18: "Nothing should have animation, it should be all procedural". Fed by the shock's spall where it lifts
    /// the sea (Cole's figures, as sprayparts.comp's throw), the bubble's vent while it throws, and the parcels of water as they
    /// come back down on the sea (SprayParts: each its water weighted by how fast it comes down, seafoamsplat.hlsl); its fresh
    /// foam fades over Tune.SeaFoamFresh s, Tune.SeaFoamKeep of what it loses staying as aged lace that fades over
    /// Tune.SeaFoamOld s; it drifts with the wind's pull on the water. Drawn on the sea's face under the smoke (seafoamdraw.hlsl,
    /// Flight.DrawEarthDots); the light it sends up into the smoke from what is read back of it (Flight.SeaFoamGround). Made with
    /// a blast at sea's parcels (Make) and kept after them; let go once faded, after Tune.SeaFoamLife s, or with the flight.
    /// (p235b, 12-19) Each parcel's water laid as a round spot as wide as its drops have spread (Tune.SeaFoamLand), the churned
    /// water spreading as the sea's eddies carry it (Tune.SeaFoamSpread), the spall and the parcels weighted by their speed
    /// past the least that churns any (Tune.SeaFoamSpallLeast).
    /// </summary>
    public sealed class SeaFoam
    {
        const float RhoW = 1025f, SoundW = 1500f;
        const int Blk = 16;                                     // texels a block across, for what is read back
        public readonly CelestialBody Body;
        public readonly double Lat, Lon, Alt;                   // the sea's surface over the charge
        public readonly int N;                                  // texels across
        public readonly float Side;                             // m across
        /// <summary>The field's middle from the sea over the charge, m east and north: it drifts with the water.</summary>
        public Vector2 Drift;
        /// <summary>s since the blast, as the field has been stepped.</summary>
        public float T;
        public bool Done;
        /// <summary>For the log.</summary>
        public string Said;
        // (read back now and then: the sea it whitens, m2, its patches' gaps counted; that times how white; the most it whitens
        // anywhere without the gaps; where its cover's middle is, m east and north of the sea over the charge)
        public float Covered, Lit, Most = 1f, Peak, Kg;          // (Kg: the churned water it holds, for the log)
        public Vector2 Middle;
        float readAt = -1f;
        bool reading, laid;
        readonly RenderTexture[] F = new RenderTexture[2];
        int cur;
        Atlas acc;                                              // what the parcels laid since the last step
        RenderTexture sums;
        Kernel step, sum, splat, draw;
        readonly List<Kernel> mine = new List<Kernel>();
        readonly float W3, depth, ventWide, ventAt, ventFor, ventWater;

        SeaFoam(Spout s, SprayParts p, int n, float side)
        {
            Body = s.Body; Lat = s.Lat; Lon = s.Lon; Alt = s.Alt; N = n; Side = side;
            W3 = Mathf.Pow(Mathf.Max(p.W * Mathf.Clamp01(s.Shock), 0.01f), 1f / 3f); depth = Mathf.Max(p.DepthThrow, 0.05f);
            bool vents = p.VentSpeed > 0f && p.VentWater > 0f;
            ventWide = vents ? p.VentWide : 0f; ventAt = p.VentAt; ventFor = Mathf.Max(p.VentFor, 0.05f); ventWater = vents ? p.VentWater : 0f;
            for (int i = 0; i < 2; i++) F[i] = Flat(n, n);
            sums = Flat(n / Blk, n / Blk);
            acc = new Atlas(n, n, 1, RenderTextureFormat.ARGBFloat, FilterMode.Point);
            var ks = SmokeFlight.Kernels;
            step = ks.Get("seafoam_mode0"); mine.Add(step);
            sum = ks.Get("seafoam_mode1"); mine.Add(sum);
            splat = ks.Get("seafoamsplat"); mine.Add(splat);
            draw = ks.Get("seafoamdraw"); mine.Add(draw);
        }

        static RenderTexture Flat(int w, int h)
        {
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            rt.filterMode = FilterMode.Point; rt.wrapMode = TextureWrapMode.Clamp; rt.useMipMap = false; rt.autoGenerateMips = false;
            rt.Create();
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = old;
            return rt;
        }

        /// <summary>The foam field of a blast at sea whose water flies as <paramref name="p"/>, or null (no kernels, on land).</summary>
        public static SeaFoam Make(Spout s, SprayParts p)
        {
            if (s == null || p == null || p.Earth || s.Body == null || SmokeFlight.Kernels == null) return null;
            var ks = SmokeFlight.Kernels;
            if (!ks.Has("seafoam_mode0") || !ks.Has("seafoam_mode1") || !ks.Has("seafoamsplat") || !ks.Has("seafoamdraw")) return null;
            SeaFoam f = null;
            try
            {
                int n = Mathf.Clamp(Mathf.RoundToInt(Tune.SeaFoamCells / Blk) * Blk, 2 * Blk, 1024);
                float reach = Mathf.Max(Mathf.Max(s.Reach, p.SpallReach), Mathf.Max(p.VentWide, 1f));
                float side = 2f * Mathf.Max(Tune.SeaFoamSpan, 1f) * reach;
                f = new SeaFoam(s, p, n, side);
                f.Said = side.ToString("F0") + " m across in " + n + " texels of " + (side / n).ToString("F2") + " m; the spall's water where it lifts the sea faster than "
                         + Tune.SeaFoamSpallLeast.ToString("F1") + " m/s, " + (f.ventWater > 0f ? "the vent's " + (f.ventWater / 1000f).ToString("F0") + " t over " + f.ventWide.ToString("F1") + " m round, " : "")
                         + "and the parcels' water as it comes down, by (its speed^2 - " + Tune.SeaFoamSpallLeast.ToString("F1") + "^2) / " + Tune.SeaFoamHit.ToString("F0")
                         + " m/s^2, each as a spot " + Tune.SeaFoamLand.ToString("F2") + " of how far out it came down (p235b); spreading at "
                         + Tune.SeaFoamSpread.ToString("F2") + " m2/s; fresh foam fading over "
                         + Tune.SeaFoamFresh.ToString("F0") + " s, aged over " + Tune.SeaFoamOld.ToString("F0") + " s (p235)";
                return f;
            }
            catch (Exception e) { Debug.LogError("[SmokeLab] a blast at sea's foam: " + e); if (f != null) f.Release(); return null; }
        }

        public Vector3d World { get { return Body.GetWorldSurfacePosition(Lat, Lon, Alt); } }

        /// <summary>East, up and north there (Spout.Axes).</summary>
        public void Axes(out Vector3d e, out Vector3d up, out Vector3d n)
        {
            up = (World - Body.position).normalized;
            e = Vector3d.Cross(up, (Vector3d)Body.transform.up);
            e = e.sqrMagnitude < 1e-8 ? Vector3d.Cross(up, Vector3d.forward).normalized : e.normalized;
            n = Vector3d.Cross(e, up);
        }

        /// <summary>
        /// (SprayParts.Fly) The parcels that came down on the sea between <paramref name="t0"/> and <paramref name="t1"/> s after
        /// the blast laid in the field where each came down, as kg a square metre, added up until its next step: their frame's
        /// <paramref name="from"/> (the sea over the charge) and east and north there (<paramref name="eF"/>, <paramref name="nF"/>).
        /// </summary>
        public void Lay(RenderTexture pTex, RenderTexture sTex, int perRow, int rows, Vector3 from, Vector3 eF, Vector3 nF, float t0, float t1)
        {
            if (Done || !(t1 > t0) || pTex == null || sTex == null) return;
            float texel = Side / N, least = Mathf.Max(Tune.SeaFoamLandLeast, 0.5f) * texel;
            splat.Flat("uP", pTex).Flat("uS", sTex)
                 .V("uPartDim", new Vector4(perRow, rows, 0f, 0f))
                 .V("uFoamAt", new Vector4(from.x, from.y, from.z, Side))
                 .V("uFoamE", new Vector4(eF.x, eF.y, eF.z, N))
                 .V("uFoamN", new Vector4(nF.x, nF.y, nF.z, 0f))
                 .V("uFoamMid", new Vector4(Drift.x, Drift.y, 0f, 0f))
                 .V("uFoamT", new Vector4(t0, t1, 0f, 0f))
                 .V("uFoamLand", new Vector4(least, Mathf.Max(Tune.SeaFoamLand, 0f), Mathf.Max(0.05f * Side, least), 0f))
                 .RunTris(6 * perRow * rows, acc.Tex);
            laid = true;
        }

        /// <summary>
        /// A frame: <paramref name="dt"/> s on the blast's clock, what was laid and what the spall and the vent make in that time
        /// added, the foam faded, the field drifted with <paramref name="wind"/> (m/s east and north); what it holds read back
        /// now and then. <paramref name="fed"/>: its parcels still fly (it is not let go while they may come down).
        /// </summary>
        public void Step(float dt, Vector2 wind, bool fed)
        {
            if (Done || !(dt > 0f)) return;
            float t0 = T, t1 = T + dt;
            float fresh = Mathf.Exp(-dt / Mathf.Max(Tune.SeaFoamFresh, 0.05f)), old = Mathf.Exp(-dt / Mathf.Max(Tune.SeaFoamOld, 0.05f));
            float hit = Mathf.Max(Tune.SeaFoamHit, 0.1f);
            int nx = 1 - cur;
            step.Flat("uFoam", F[cur]).Flat("uAcc", acc.Tex).I3("uRes", N, N, 0)
                .V("uFoamBox", new Vector4(Side, N, Drift.x, Drift.y))
                .V("uFoamT", new Vector4(t0, t1, fresh, old))
                .V("uFoamK", new Vector4(Mathf.Clamp01(Tune.SeaFoamKeep), Mathf.Max(Tune.SeaFoamSpall, 0f), Mathf.Max(Tune.SeaFoamVent, 0f), Mathf.Max(Tune.SeaFoamSpallLeast, 0.01f)))
                .V("uFoamHit", new Vector4(1f / (hit * hit), Mathf.Max(Tune.SeaFoamHitMost, 0f), Mathf.Max(Tune.SeaFoamMostKg, 0f), 0f))
                .V("uFoamSea", new Vector4(W3, depth, SoundW, RhoW))
                .V("uFoamVent", new Vector4(ventWater > 0f ? 1f : 0f, ventWide, ventAt, ventFor))
                .V("uFoamVentW", new Vector4(ventWater, 0f, 0f, 0f))
                .V("uFoamSpread", new Vector4(Mathf.Max(Tune.SeaFoamSpread, 0f) * dt / ((Side / N) * (Side / N)), 0f, 0f, 0f))
                .RunFlat(F[nx]);
            cur = nx;
            if (laid) { acc.Clear(Color.clear); laid = false; }
            T = t1;
            Drift += Mathf.Max(Tune.SeaFoamDrift, 0f) * dt * wind;
            if (!reading && (readAt < 0f || T - readAt >= 0.25f)) Ask();
            // (gone once faded, its parcels down; or after its life)
            if (!fed && T > 2f && Peak > 0f && Most < 0.02f) Done = true;
            if (T > Mathf.Max(Tune.SeaFoamLife, 5f)) Done = true;
        }

        /// <summary>Its blocks' sums asked of the graphics card, without waiting for them: the sea it whitens and how white.</summary>
        void Ask()
        {
            int nb = N / Blk;
            sum.Flat("uFoam", F[cur]).I3("uRes", nb, nb, 0).I3("uBlock", Blk, Blk, 0)
               .V("uFoamWhite", new Vector4(Mathf.Max(Tune.SeaFoamKg, 1e-3f), Mathf.Clamp01(Tune.SeaFoamWhite), Mathf.Clamp01(Tune.SeaFoamAged), 0f))
               .V("uFoamGaps", new Vector4(Mathf.Clamp01(Tune.SeaFoamGaps), Mathf.Clamp01(Tune.SeaFoamGapsAged), 0f, 0f))
               .RunFlat(sums);
            reading = true; readAt = T;
            float area = (Side / nb) * (Side / nb), half = 0.5f * Side;
            Vector2 drift = Drift;
            UnityEngine.Rendering.AsyncGPUReadback.Request(sums, 0, r =>
            {
                reading = false;
                if (Done || r.hasError) return;
                var d = r.GetData<float>();
                double cov = 0, lit = 0, cx = 0, cy = 0, kg = 0;
                float most = 0f;
                for (int j = 0; j < nb; j++)
                    for (int i = 0; i < nb; i++)
                    {
                        int k = 4 * (j * nb + i);
                        float c = d[k], l = d[k + 1], m = d[k + 2];
                        if (d[k + 3] > 0f) kg += d[k + 3];
                        if (!(c > 0f)) continue;
                        cov += c; lit += l; most = Mathf.Max(most, m);
                        cx += c * ((i + 0.5f) / nb * Side - half); cy += c * ((j + 0.5f) / nb * Side - half);
                    }
                Covered = (float)(cov * area); Lit = (float)(lit * area); Kg = (float)(kg * area); Most = most; Peak = Mathf.Max(Peak, most);
                Middle = cov > 0 ? drift + new Vector2((float)(cx / cov), (float)(cy / cov)) : drift;
            });
        }

        static readonly float[] SayAt = { 0.5f, 1f, 2f, 3f, 5f, 10f, 20f, 40f, 60f, 90f, 120f, 180f, 240f, 300f };
        int sayNext;

        /// <summary>(For the log, and so for tests.) What it covers, at a few times after the blast (what was last read back of
        /// it, a quarter of a second old at most); null between them.</summary>
        public string Tell()
        {
            if (sayNext >= SayAt.Length || T < SayAt[sayNext] || reading || readAt < 0f) return null;
            while (sayNext < SayAt.Length && T >= SayAt[sayNext]) sayNext++;
            return "at " + T.ToString("F1") + " s: " + Covered.ToString("F0") + " m2 of the sea white (as a disc " + (2f * Radius).ToString("F0")
                   + " m across), " + White.ToString("F2") + " white, at most " + Most.ToString("F2") + " of the sea (peak " + Peak.ToString("F2") + "), "
                   + (Kg / 1000f).ToString("F1") + " t of churned water; its middle " + Middle.x.ToString("F1") + " m east, " + Middle.y.ToString("F1")
                   + " m north of the blast, drifted " + Drift.magnitude.ToString("F1") + " m";
        }

        /// <summary>The middle of its cover in the world, and the radius of a disc of p169e's edge that covers as much of the sea.</summary>
        public Vector3d MiddleWorld()
        {
            Vector3d e, up, n;
            Axes(out e, out up, out n);
            return World + e * Middle.x + n * Middle.y;
        }
        public float Radius { get { return Mathf.Sqrt(Mathf.Max(Covered, 0f) / (0.611f * Mathf.PI)); } }
        public float White { get { return Covered > 1e-3f ? Mathf.Clamp01(Lit / Covered) : Mathf.Clamp01(Tune.SeaFoamWhite); } }

        /// <summary>
        /// Drawn as <paramref name="cam"/> sees it into <paramref name="back"/> (nothing into <paramref name="front"/>), lit as
        /// <paramref name="light"/>'s smoke is (its sun depth the smoke's shadow on it where the field lies under that window).
        /// </summary>
        /// ((2026-12-29) <paramref name="shaded"/>: the picture it is laid under holds the smoke's shadow on what lies behind it already, every box's (its alpha: dotlaid.comp's and
        /// view.comp's "left"): none of its own then. With both it lay twice in the shade, and its own, of one box alone, ended in that box's outline on the sea.)
        public void Draw(Camera cam, RenderTexture front, RenderTexture back, Texture depth, Vector4 dpar, Window light, Texture bins, bool occ, bool shaded = false)
        {
            if (Done || !(T > 0f) || light == null || light.Light == null || cam == null) return;
            var L = light.Light;
            var t = cam.transform;
            Vector3d e, up, n;
            Axes(out e, out up, out n);
            Vector3d mid = World + e * Drift.x + n * Drift.y;
            Vector3 rel = (Vector3)(mid - (Vector3d)t.position);
            Vector3 fm = light.ToFrame(mid), eF = light.DirToWin((Vector3)e).normalized, nF = light.DirToWin((Vector3)n).normalized,
                    uF = light.DirToWin((Vector3)up).normalized;
            float cosSun = Mathf.Max(Vector3.Dot(uF, L.SunDir.normalized), 0f);
            Vector3 sun = L.SunE * cosSun;
            Vector3 sky = L.SkyHor * Mathf.PI + (L.SkyZen - L.SkyHor) * (2f * Mathf.PI / 2.42f);
            Texture dtex = depth != null ? depth : Texture2D.whiteTexture;
            bool lv = L.Lv != null && L.Lv.Tex != null && !shaded;
            draw.Flat("uFoam", F[cur]).Flat("uDepth", dtex)
                .Flat("uBins", bins != null ? bins : Texture2D.blackTexture).V("uLay", new Vector4(occ ? 1f : 0f, 0f, 0f, 0f));   // (p230b: under the dots)
            if (lv) draw.Tex("uLv", L.Lv); else draw.Flat("uLv", Texture2D.blackTexture);
            var sim = light.Sim;
            draw.V("uFoamAt", new Vector4(rel.x, rel.y, rel.z, Side))
                .V("uFoamE", new Vector4((float)e.x, (float)e.y, (float)e.z, N))
                .V("uFoamN", new Vector4((float)n.x, (float)n.y, (float)n.z, 0f))
                .V("uFoamF", new Vector4(fm.x, fm.y, fm.z, lv ? 1f : 0f))
                .V("uFoamEF", eF).V("uFoamNF", nF)
                .V("uLightLo", new Vector4(sim.Origin.x, sim.Origin.y, sim.Origin.z, 0f)).V("uLightBox", light.Size)
                .V("uFoamSunF", L.SunDir.normalized)                                    // (p235c: the shadow beyond the window's sides)
                .V("uFoamK", new Vector4(Mathf.Max(Tune.SeaFoamKg, 1e-3f), Mathf.Clamp01(Tune.SeaFoamWhite), Mathf.Clamp01(Tune.SeaFoamAged), 0.995f))
                .V("uFoamPatch", new Vector4(0.5f * Mathf.Max(Tune.SeaFoamPatch, 1f), (float)(Math.Abs(Lat * 7919.0 + Lon * 104729.0) % 61.0),
                                             Mathf.Clamp01(Tune.SeaFoamGaps), Mathf.Clamp01(Tune.SeaFoamGapsAged)))
                .V("uFoamSun", sun).V("uFoamSky", sky)
                .V("uCamPos", new Vector4(0f, 0f, 0f, Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad)))
                .V("uCamR", new Vector4(t.right.x, t.right.y, t.right.z, (float)back.width / Mathf.Max(back.height, 1)))
                .V("uCamU", t.up)
                .V("uCamF", new Vector4(t.forward.x, t.forward.y, t.forward.z, cam.nearClipPlane))
                .V("uDepthPar", depth != null ? dpar : Vector4.zero)
                .V("uDepthSize", new Vector4(dtex.width, dtex.height, back.width, back.height))
                .RunTris(6, front, back);
        }

        /// <summary>Its textures and kernels given back.</summary>
        public void Release()
        {
            Done = true;
            for (int i = 0; i < 2; i++) if (F[i] != null) { F[i].Release(); UnityEngine.Object.Destroy(F[i]); F[i] = null; }
            if (sums != null) { sums.Release(); UnityEngine.Object.Destroy(sums); sums = null; }
            if (acc != null) { acc.Release(); acc = null; }
            if (SmokeFlight.Kernels != null) SmokeFlight.Kernels.Give(mine);
            mine.Clear();
        }
    }
}
