using System;
using System.Collections.Generic;
using UnityEngine;

namespace VolumetricExplosions
{
    /// <summary>
    /// (p96, 2026-12-04.) A burning fragment thrown out by a blast in the simulated air (SmokeLab.Brand) drawn as what it
    /// is: a piece of the rocket's own skin, torn off one of the parts that died in the blast as the patch's own pieces
    /// are (Site.CutPatch), blackened by its fire, glowing under its flame, tumbling as it flies and lying where it comes down.
    /// Its flame is the simulated air's picture's (view.comp, Flight.Tongue), its smoke and heat the simulated air's.
    /// Until then the fragment was a ball of flame with nothing in it: the owner's "yellow orbs" ("have them be actual on
    /// fire pieces of the rocket", 2026-12-04). Not solid: nothing can hit one (forty at most at once).
    /// </summary>
    sealed class BrandPiece : SmokeLab.IShard
    {
        GameObject holder;
        Transform tf;
        Mesh mesh;
        Material material;
        Vector3 size;
        bool glows, gone;
        float shown = -1f;
        public float Reach { get; private set; }

        static readonly List<BrandPiece> live = new List<BrandPiece>();
        static int Most { get { return SmokeLab.Tune.ShellsShared > 0.5f ? 64 : 40; } }      // (p110)

        /// <summary>A piece of this shell (a Shell) about so far from its middle to its edge, m; null where none can be made.</summary>
        public static SmokeLab.IShard Make(object what, float reach)
        {
            var shell = what as Shell;
            if (shell == null || shell.mesh == null || shell.material == null) return null;
            live.RemoveAll(x => x.gone || x.holder == null);
            if (live.Count >= Most) return null;
            try
            {
                Matrix4x4 m = shell.toWorld;
                var size = new Vector3(((Vector3)m.GetColumn(0)).magnitude, ((Vector3)m.GetColumn(1)).magnitude, ((Vector3)m.GetColumn(2)).magnitude);
                if (size.x < 1e-4f || size.y < 1e-4f || size.z < 1e-4f) return null;
                Bounds box = shell.mesh.bounds;
                float longest = Mathf.Max(box.size.x * size.x, Mathf.Max(box.size.y * size.y, box.size.z * size.z));
                if (longest < 0.05f) return null;
                // (the share of the part's longest side that reaches as far as wanted: a part smaller than that gives the most it can)
                Mesh cut = Site.CutPatch(shell, Mathf.Clamp(reach / longest, 0.08f, 0.6f), size, out _, out float got);
                if (cut == null) return null;
                // (2026-12-18: and shrunk whole to half again what was wanted, at most. A long part's triangles are long (a 70 m
                // hull's 8.75 m, its mesh's 1.25 m stretched sevenfold), the share's least 0.08 of its length is 5.6 m, and its
                // patch of a few of them came out ten metres long and more, a glowing orange strip where a fragment of a quarter
                // of a metre was wanted (the research folder's sessions 462 to 464); shrunk, the strips were gone (465). A part
                // of a few metres gives about what was asked, and is left as it is)
                float fit = reach > 0f && got > 1.5f * reach ? 1.5f * reach / got : 1f;
                size *= fit;
                var p = new BrandPiece { mesh = cut, size = size, Reach = Mathf.Max(0.1f, got * fit) };
                p.holder = new GameObject("VolumetricExplosions burning piece") { layer = 0 };
                p.tf = p.holder.transform;
                p.tf.localScale = size;
                p.holder.AddComponent<MeshFilter>().sharedMesh = cut;
                p.material = new Material(shell.material);
                // (blackened by the fire it burns in, as the patch's burning pieces are: see Site.Blacken)
                if (p.material.HasProperty("_Color"))
                {
                    Color c = p.material.GetColor("_Color");
                    p.material.SetColor("_Color", new Color(c.r * 0.3f, c.g * 0.29f, c.b * 0.28f, c.a));
                }
                p.glows = p.material.HasProperty("_TemperatureColor");
                p.holder.AddComponent<MeshRenderer>().sharedMaterial = p.material;
                live.Add(p);
                return p;
            }
            catch (Exception ex)
            {
                if (Settings.Log) Addon.Log("could not make a burning piece: " + ex.Message);
                return null;
            }
        }

        public void Place(Vector3d world, Quaternion turn, float heat, float scale)
        {
            if (gone || tf == null) return;
            tf.SetPositionAndRotation((Vector3)world, turn);
            tf.localScale = size * Mathf.Max(scale, 0.001f);
            if (glows && Mathf.Abs(heat - shown) > 0.005f)
            {
                shown = heat;
                material.SetColor("_TemperatureColor", new Color(1f, 0.32f, 0.05f, heat));
            }
        }

        public void Remove()
        {
            if (gone) return;
            gone = true;
            if (holder != null) UnityEngine.Object.Destroy(holder);
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            if (material != null) UnityEngine.Object.Destroy(material);
            holder = null; tf = null; mesh = null; material = null;
            live.Remove(this);
        }
    }
}
