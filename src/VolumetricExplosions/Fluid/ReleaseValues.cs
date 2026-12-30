// Made by kgen.py (write_release_cs) from Kernels/release.json when pack.py packs: not to be edited by hand.
using System.Collections.Generic;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>(p180) The values the picture pass's release programs (view_release, view_nwin1_release to
    /// view_nwin6_release, view_nof_release, view_alone_release, view_nwin1_alone_release to
    /// view_nwin6_alone_release) have packed in as constants: each value set on them is held against these (and its
    /// own count of windows, uNumWin, p185; view_nof_release the near over far pass's, p185c; the _alone_ ones the
    /// near pass drawn alone's, p185e: Kernels.Get).</summary>
    static class ReleaseValues
    {
        static readonly string[] Names =
        {
            "uBlockMost",
            "uBlocks",
            "uBudget",
            "uChainTie",
            "uDeep",
            "uFineK",
            "uFireAges",
            "uFireBend",
            "uFireSmooth",
            "uFrames",
            "uGlowEdges",
            "uGlowFine",
            "uGlowKeep",
            "uGlowNear",
            "uGlowStep",
            "uGlowSub",
            "uJit",
            "uLinK",
            "uLodK",
            "uLumpBumps",
            "uLumpCrease",
            "uLumpDeep",
            "uLumpFace",
            "uLumpFade",
            "uLumpHalo",
            "uLumpKeep",
            "uLumpKeepA",
            "uLumpKeepRamp",
            "uLumpKeepReach",
            "uLumpKeepW",
            "uLumpSkinK",
            "uLumpSkip",
            "uLumpVeil",
            "uLumpVeilCut",
            "uLumpWarp",
            "uLumpWarpScale",
            "uLv0_wrap_f",
            "uLv1_wrap_f",
            "uLv2_wrap_f",
            "uLv3_wrap_f",
            "uLv4_wrap_f",
            "uLv5_wrap_f",
            "uLv6_wrap_f",
            "uNoise_wrap_f",
            "uO0_wrap_f",
            "uO1_wrap_f",
            "uO2_wrap_f",
            "uO3_wrap_f",
            "uO4_wrap_f",
            "uO5_wrap_f",
            "uO6_wrap_f",
            "uPJ0_wrap_f",
            "uPJ1_wrap_f",
            "uPJ2_wrap_f",
            "uPJ3_wrap_f",
            "uPJ4_wrap_f",
            "uPJ5_wrap_f",
            "uPJ6_wrap_f",
            "uPN0_wrap_f",
            "uPN1_wrap_f",
            "uPN2_wrap_f",
            "uPN3_wrap_f",
            "uPN4_wrap_f",
            "uPN5_wrap_f",
            "uPN6_wrap_f",
            "uPS0_wrap_f",
            "uPS1_wrap_f",
            "uPS2_wrap_f",
            "uPS3_wrap_f",
            "uPS4_wrap_f",
            "uPS5_wrap_f",
            "uPS6_wrap_f",
            "uPixK",
            "uPlStep",
            "uRagLen",
            "uRagged",
            "uSameDeep",
            "uSkip",
            "uSoftGive",
            "uSplit",
            "uStepK",
            "uStopT",
            "uSunChain",
            "uTcA0_wrap_f",
            "uTcA1_wrap_f",
            "uTcA2_wrap_f",
            "uTcA3_wrap_f",
            "uTcA4_wrap_f",
            "uTcA5_wrap_f",
            "uTcA6_wrap_f",
            "uTcB0_wrap_f",
            "uTcB1_wrap_f",
            "uTcB2_wrap_f",
            "uTcB3_wrap_f",
            "uTcB4_wrap_f",
            "uTcB5_wrap_f",
            "uTcB6_wrap_f",
            "uThin",
            "uThinMost",
            "uThinStep",
            "uTiny",
        };
        static readonly float[] Values =
        {
            0.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            96.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            2.0f, 0.0f, 0.0f, 0.0f,
            1.5f, 0.0f, 0.0f, 0.0f,
            0.9f, 0.0f, 0.0f, 0.0f,
            0.5f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            2.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            0.45f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            3.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            0.1f, 0.0f, 0.0f, 0.0f,
            0.6f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            0.12f, 0.0f, 0.0f, 0.0f,
            1.6f, 0.0f, 0.0f, 0.0f,
            1.6f, 0.0f, 0.0f, 0.0f,
            0.3f, 0.0f, 0.0f, 0.0f,
            8.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            2.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            1.25f, 0.0f, 0.0f, 0.0f,
            0.5f, 0.0f, 0.0f, 0.0f,
            2.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            5e-05f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            1.5f, 0.0f, 0.0f, 0.0f,
            0.002f, 0.0f, 0.0f, 0.0f,
            1.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.008f, 0.0f, 0.0f, 0.0f,
            4.0f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.0f, 0.0f,
            0.0002f, 0.0f, 0.0f, 0.0f,
        };
        static Dictionary<int, Vector4> ids;

        /// <summary>By property id (an integer's too, name_f): the constant.</summary>
        public static Dictionary<int, Vector4> Ids()
        {
            if (ids != null) return ids;
            ids = new Dictionary<int, Vector4>();
            for (int i = 0; i < Names.Length; i++)
            {
                var v = new Vector4(Values[4 * i], Values[4 * i + 1], Values[4 * i + 2], Values[4 * i + 3]);
                ids[Shader.PropertyToID(Names[i])] = v;
                ids[Shader.PropertyToID(Names[i] + "_f")] = v;
            }
            return ids;
        }

        public static int Count { get { return Names.Length; } }

        static readonly string[] NofNames =
        {
            "uDeepOut",
            "uFarDepth",
            "uFarOut",
            "uHasBehind",
            "uHasTrail",
            "uNumGl",
            "uNumHo",
            "uNumPl",
            "uShadeMode",
            "uTrailX",
        };
        static readonly float[] NofValues =
        {
            1.0f,
            1.0f,
            0.0f,
            1.0f,
            0.0f,
            0.0f,
            0.0f,
            0.0f,
            1.0f,
            0.0f,
        };

        public static int NofCount { get { return NofNames.Length; } }

        /// <summary>(p185c) view_nof_release's own constants besides, by property id (an integer's too).</summary>
        public static void AddNearOverFar(Dictionary<int, Vector4> to) { Add(to, NofNames, NofValues); }

        static readonly string[] AloneNames =
        {
            "uDeepOut",
            "uFarDepth",
            "uFarOut",
            "uHasBehind",
            "uHasTrail",
            "uNumGl",
            "uNumHo",
            "uNumPl",
            "uShadeMode",
            "uTrailX",
        };
        static readonly float[] AloneValues =
        {
            1.0f,
            0.0f,
            0.0f,
            0.0f,
            0.0f,
            0.0f,
            0.0f,
            0.0f,
            0.0f,
            0.0f,
        };

        public static int AloneCount { get { return AloneNames.Length; } }

        /// <summary>(p185e) the near pass drawn alone's release programs' own constants besides, by property id
        /// (an integer's too).</summary>
        public static void AddNearAlone(Dictionary<int, Vector4> to) { Add(to, AloneNames, AloneValues); }

        static void Add(Dictionary<int, Vector4> to, string[] names, float[] values)
        {
            for (int i = 0; i < names.Length; i++)
            {
                var v = new Vector4(values[i], 0f, 0f, 0f);
                to[Shader.PropertyToID(names[i])] = v;
                to[Shader.PropertyToID(names[i] + "_f")] = v;
            }
        }
    }
}
