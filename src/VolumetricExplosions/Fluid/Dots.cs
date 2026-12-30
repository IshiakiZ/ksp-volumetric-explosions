using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// (session 613, 2026-12-28, Tune.PicDots) The smoke's picture drawn by dots: its programs march one line of sight for each two by two
    /// pixels a frame, through another of the four each frame, and every pixel keeps a sample, the mean of the last few lines that went
    /// through it, which goes with its own smoke from frame to frame, by the camera's move and the wind where that smoke is (dots.glsl,
    /// dottold.comp, dotkeep.comp, dotlaid.comp). Until then every pixel marched anew every frame, some fifty samples a line: at 1440p 15 ms
    /// of a fast card's frame in a pad blast, more than all else the smoke took together.
    /// The picture's own programs know nothing of it: drawn into pictures of half the size with the camera's axes made to fit, and the
    /// scene's depth at the lines put so that their own arithmetic finds each line's length (Eye, dotdepth.comp), each pixel of theirs is
    /// the one line of its two by two.
    /// </summary>
    public sealed class SmokeDots
    {
        /// <summary>The one whose lines are being drawn just now; null while pictures are drawn whole.</summary>
        public static SmokeDots Drawing;

        public bool On, Failed;
        public int W, H, Dw, Dh, Ox, Oy;
        RenderTexture depthAt;
        readonly RenderTexture[] c = new RenderTexture[2], at = new RenderTexture[2];
        int now, frame, lastFrame = -9;
        bool kept;
        float keptScale;
        Kernel depthK, toldK, keepK, laidK;
        // the camera at the last picture, by the ground: the world's origin moves with the craft
        CelestialBody wasBody;
        double wasLat, wasLon, wasAlt;
        Vector3 wasR, wasU, wasF;
        // and now, in the world
        Vector3 R, U, F, dotR, dotU, dotF;
        float tan, dotTan;
        // this picture's own frame: the first window's
        CelestialBody body;
        Func<Vector3, Vector3> dir;
        Vector3 eye, was, wR, wU, wF;
        bool shifts;
        Texture depth;
        Vector4 depthPar;

        static void Axes(CelestialBody body, Vector3d pos, out Vector3d ex, out Vector3d ey, out Vector3d ez)
        {
            ey = (pos - body.position).normalized;
            Vector3d axis = body.bodyTransform.up;
            ex = Vector3d.Cross(axis, ey);
            if (ex.sqrMagnitude < 1e-6) ex = Vector3d.Cross(body.bodyTransform.right, ey);
            ex = ex.normalized;
            ez = Vector3d.Cross(ex, ey).normalized;
        }

        /// <summary>Whether this picture, w by h, is drawn by dots; if so, everything its programs need is set up (Eye).</summary>
        public bool Begin(Camera cam, int w, int h, Texture depth, List<Window> near, List<Window> far)
        {
            On = false; Drawing = null;
            var ks = SmokeFlight.Kernels;
            if (Tune.PicDots < 0.5f && Tune.DotsBoth > 0.5f) return false;
            if (Tune.PicDots < 0.5f || Failed || ks == null || !ks.Has("dotkeep") || w < 128 || h < 72) { Forget(); return false; }
            if (depthK == null) { depthK = ks.Get("dotdepth"); toldK = ks.Get("dottold"); keepK = ks.Get("dotkeep"); laidK = ks.Get("dotlaid"); }
            // ((session 614) the picture's size follows the smoke's cells (Flight.FineLines): what was kept at another size is carried over into this one's)
            if (Time.frameCount - lastFrame > 2 || c[now] == null || !c[now].IsCreated() || at[now] == null || !at[now].IsCreated()) kept = false;
            if (!kept) Room(now, w, h);
            Room(1 - now, w, h);
            W = w; H = h; Dw = (w + 1) / 2; Dh = (h + 1) / 2;
            int ph = frame++ & 3;
            Ox = ph == 1 || ph == 2 ? 1 : 0; Oy = ph == 1 || ph == 3 ? 1 : 0;
            var t = cam.transform;
            R = t.right; U = t.up; F = t.forward; tan = Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad);
            // (the programs take a pixel p of Dw to look along F + R n tan Dw/Dh + U m tan, n and m from -1 to 1 over their picture; so that it is the
            // line through pixel 2p + (Ox, Oy) of the whole one, and a pixel's width is the whole one's)
            float A = (float)w / h, kx = 2f * Dw / w, ky = 2f * Dh / h, sx = kx - 1f + (2f * Ox - 1f) / w, sy = ky - 1f + (2f * Oy - 1f) / h;
            float wide = Mathf.Clamp(Tune.DotPix, 0.5f, 4f);
            dotR = R * (2f * kx * A * Dh / Dw / wide); dotU = U * (2f * ky / wide); dotTan = 0.5f * tan * wide; dotF = F + R * (tan * A * sx) + U * (tan * sy);
            this.depth = depth;
            depthPar = depth != null ? new Vector4(1f, cam.nearClipPlane, cam.farClipPlane, SystemInfo.usesReversedZBuffer ? 1f : 0f) : Vector4.zero;
            depthAt = RenderTexture.GetTemporary(Dw, Dh, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            depthAt.filterMode = FilterMode.Point;
            // (where the camera stood at the last picture, in the first window's frame)
            var first = near[0]; body = first.Body; dir = first.DirToWin;
            Vector3d pos = t.position, ex, ey, ez;
            eye = first.ToFrame(pos); was = eye; wR = dir(R * (tan * W / H)); wU = dir(U * tan); wF = dir(F);
            if (kept && wasBody == body)
            {
                Vector3d p = body.GetWorldSurfacePosition(wasLat, wasLon, wasAlt);
                Axes(body, p, out ex, out ey, out ez);
                Vector3 at0 = first.ToFrame(p);
                if ((at0 - eye).sqrMagnitude > 400f * 400f) kept = false;
                else
                {
                    was = at0;
                    wR = dir((Vector3)(ex * wasR.x + ey * wasR.y + ez * wasR.z)); wU = dir((Vector3)(ex * wasU.x + ey * wasU.y + ez * wasU.z)); wF = dir((Vector3)(ex * wasF.x + ey * wasF.y + ez * wasF.z));
                }
            }
            else kept = false;
            Look(depthK).V("uDotF", dir(dotF)).I3("uRes", Dw, Dh, 0).Flat("uKeptAt", at[now]).F("uFastest", Mathf.Max(Tune.DotFastest, 0f));
            shifts = Tune.DotShift > 0.5f && kept;
            depthK.I("uNumWin", shifts ? Lay(depthK, near, far) : 0).RunFlat(depthAt);
            On = true; Drawing = this;
            return true;
        }

        /// <summary>One of the two kept pictures made, or made anew, to be w by h.</summary>
        void Room(int i, int w, int h)
        {
            if (c[i] != null && c[i].width == w && c[i].height == h && c[i].IsCreated() && at[i] != null && at[i].IsCreated()) return;
            Drop(i);
            c[i] = Picture(w, h, RenderTextureFormat.ARGBHalf, "SmokeLab/dots light " + i);
            at[i] = Picture(w, h, RenderTextureFormat.ARGB64, "SmokeLab/dots known " + i);
        }
        void Drop(int i)
        {
            if (c[i] != null) { c[i].Release(); UnityEngine.Object.Destroy(c[i]); c[i] = null; }
            if (at[i] != null) { at[i].Release(); UnityEngine.Object.Destroy(at[i]); at[i] = null; }
        }

        static RenderTexture Picture(int w, int h, RenderTextureFormat f, string name)
        {
            var rt = new RenderTexture(w, h, 0, f, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, useMipMap = false, name = name };
            rt.Create();
            return rt;
        }

        /// <summary>For the programs that draw the lines: the camera's axes and the scene's depth so that each pixel of theirs is one line (after they have been set for a whole picture).</summary>
        public void Eye(Kernel k, Func<Vector3, Vector3> dir)
        {
            k.Flat("uDepth", depthAt).I3("uDepthSize", Dw, Dh, 0).V("uDepthPar", depth != null || shifts ? new Vector4(shifts ? 2f : 1f, 1f, 1e7f, 1f) : Vector4.zero)
             .V("uCamR", dir(dotR)).V("uCamU", dir(dotU)).V("uCamF", dir(dotF)).F("uTanHalf", dotTan);
        }

        /// <summary>The windows a pass over the lines looks their smoke's wind up in, the near pass's first; how many.</summary>
        int Lay(Kernel k, List<Window> near, List<Window> far)
        {
            var first = near[0]; int n = 0;
            for (int i = 0; i < 8; i++)
            {
                Window w = i < near.Count ? near[i] : i - near.Count < far.Count ? far[i - near.Count] : null;
                if (w != null) n = i + 1; else w = first;
                Vector3 lo = w == first || w.SameFrame(first) ? w.Sim.Origin : first.ToFrame(w.CornerWorld);
                float clock = w.Sim.Time + w.Since;
                k.Tex(velNames[i], w.Sim.Vel).V(loNames[i], lo).V(boxNames[i], w.Size);
                if (k == depthK) k.F(ageNames[i], w.Since);
                else
                {
                    // (what its last step changed is taken over the pictures until the next, each the share that leaves an even rest)
                    float went = w.PicTime < 0f ? 0f : Mathf.Clamp(clock - w.PicTime, 0f, 0.5f);
                    k.F(wentNames[i], went).F(partNames[i], Tune.DotRamp > 0.5f && w.PicTime >= 0f && went > 1e-4f ? Mathf.Clamp01(went / Mathf.Max(w.Took - w.Since, 1e-4f)) : 1f);
                }
            }
            return n;
        }

        Kernel Look(Kernel k)
        {
            var tex = depth != null ? depth : Texture2D.whiteTexture;
            return k.Flat("uDepth", tex).I3("uDepthSize", tex.width, tex.height, 0).V("uDepthPar", depthPar).I3("uFull", W, H, 0).I3("uWasFull", c[now].width, c[now].height, 0).I3("uDot", Ox, Oy, 0)
                    .V("uEyeR", dir(R * (tan * W / H))).V("uEyeU", dir(U * tan)).V("uEyeF", dir(F))
                    .F("uKept", kept ? 1f : 0f).V("uEyeAt", eye).V("uWasAt", was).V("uWasR", wR).V("uWasU", wU).V("uWasF", wF);
        }

        /// <summary>The lines just drawn (acc, aux: view.comp's, with uDeepOut) taken in; acc and aux become the whole picture.</summary>
        public void Take(ref RenderTexture acc, ref RenderTexture aux, Camera cam, List<Window> near, List<Window> far, float scale, Action<string, RenderTexture> mark = null)
        {
            Drawing = null;
            Vector3d pos = cam.transform.position, ex, ey, ez;
            var line = RenderTexture.GetTemporary(Dw, Dh, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var went = RenderTexture.GetTemporary(Dw, Dh, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var news = RenderTexture.GetTemporary(Dw, Dh, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var lit = RenderTexture.GetTemporary(Dw, Dh, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            line.filterMode = went.filterMode = news.filterMode = lit.filterMode = FilterMode.Point;
            float re = kept && keptScale > 0f ? scale / keptScale : 1f;
            foreach (var k in new[] { toldK, keepK, laidK })
                Look(k).I3("uRes", Dw, Dh, 0).F("uScale", scale).F("uRe", re);
            int n = Lay(toldK, near, far);
            toldK.Flat("uNow", acc).Flat("uNowAt", aux).Flat("uKeptC", c[now]).Flat("uKeptAt", at[now]).V("uDrift", Window.Wind * Mathf.Clamp(Time.deltaTime, 0f, 0.1f)).I("uNumWin", n).RunFlat(line, went, news, lit);
            if (mark != null) mark("told of the lines", line);
            keepK.Flat("uLit", lit).Flat("uLine", line).Flat("uWent", went).Flat("uNews", news).Flat("uKeptC", c[now]).Flat("uKeptAt", at[now])
                 .V("uKeep", new Vector4(Mathf.Clamp(Tune.DotLines, 1f, 7f), Tune.DotWiden, Tune.DotSpread, Mathf.Clamp01(Tune.DotTrust))).I("uFrame", frame).F("uFlash", Mathf.Clamp01(Tune.DotFlash)).RunFlat(c[1 - now], at[1 - now]);
            if (mark != null) mark("kept", c[1 - now]);
            now = 1 - now;
            var img = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var known = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            img.filterMode = FilterMode.Bilinear; known.filterMode = FilterMode.Point;
            laidK.F("uCalm", Tune.DotCalm).Flat("uNews", news).Flat("uLine", line).Flat("uWent", went).Flat("uKeptC", c[now]).Flat("uKeptAt", at[now]).RunFlat(img, known);
            if (mark != null) mark("laid together", img);
            foreach (var rt in new[] { line, went, news, lit, acc, aux, depthAt }) RenderTexture.ReleaseTemporary(rt);
            depthAt = null;
            acc = img; aux = known;
            foreach (var w in near) w.PicTime = w.Sim.Time + w.Since;
            foreach (var w in far) w.PicTime = w.Sim.Time + w.Since;
            Axes(body, pos, out ex, out ey, out ez);
            wasBody = body; wasLat = body.GetLatitude(pos); wasLon = body.GetLongitude(pos); wasAlt = body.GetAltitude(pos);
            Func<Vector3, Vector3> by = v => new Vector3((float)Vector3d.Dot(v, ex), (float)Vector3d.Dot(v, ey), (float)Vector3d.Dot(v, ez));
            wasR = by(R * (tan * W / H)); wasU = by(U * tan); wasF = by(F);
            kept = true; keptScale = scale; lastFrame = Time.frameCount;
            On = false;
        }
        static readonly string[] velNames = Names("uVel"), loNames = Names("uLo"), boxNames = Names("uBox"), wentNames = Names("uWent"), ageNames = Names("uAge"), partNames = Names("uPart");
        static string[] Names(string s) { var o = new string[8]; for (int i = 0; i < 8; i++) o[i] = s + i; return o; }

        void Forget() { kept = false; if (depthAt != null) { RenderTexture.ReleaseTemporary(depthAt); depthAt = null; } }

        /// <summary>After an error, or when the flight is left.</summary>
        public void Release()
        {
            Forget(); On = false; if (Drawing == this) Drawing = null;
            Drop(0); Drop(1);
        }
    }
}
