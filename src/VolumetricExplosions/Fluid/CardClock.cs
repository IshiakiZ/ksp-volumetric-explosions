using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmokeLab
{
    /// <summary>
    /// (p243, 2026-12-19, Tune.GuardCardClock) The smoke's picture pass timed on the graphics card's own clock, for the
    /// frame-rate guard (Flight.Draw). With Direct3D 11 and the mod's library (Native/gputime.c): two timestamps round the
    /// pass, asked for on Unity's render thread (GL.IssuePluginEvent) and read back two or three frames later, the
    /// processor never waiting for the card. Until then the guard timed the pass by making the processor wait for the card
    /// before it and after it (Atlas.Sync), and the frame it timed and the next were two to four frames long: 55 to 130
    /// ms every two to sixteen seconds wherever frames were over Tune.GuardFast (METHOD.md p165, p168).
    /// </summary>
    static class CardClock
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void SetupFn(IntPtr texture);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr EventFn();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int TakeFn(out float ms);

        static bool tried, ok;
        static TakeFn take;
        static IntPtr onEvent;
        static Texture2D anchor;                 // (a texture of the game's device, kept: gputime.c takes the device from it)
        static int seen;
        const int Keep = 8;
        static readonly float[] times = new float[Keep], at = new float[Keep], pick = new float[Keep];
        static int count, next;

        /// <summary>Whether the pass can be timed on the card's own clock here (looked into once a game).</summary>
        public static bool Ready
        {
            get
            {
                if (!tried) Start();
                return ok;
            }
        }

        static void Start()
        {
            tried = true;
            try
            {
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) return;
                IntPtr s = VolumetricExplosions.Native.Symbol("gt_setup"), e = VolumetricExplosions.Native.Symbol("gt_event"),
                       t = VolumetricExplosions.Native.Symbol("gt_take");
                if (s == IntPtr.Zero || e == IntPtr.Zero || t == IntPtr.Zero) return;     // (a library older than p243, or none)
                var setup = (SetupFn)Marshal.GetDelegateForFunctionPointer(s, typeof(SetupFn));
                take = (TakeFn)Marshal.GetDelegateForFunctionPointer(t, typeof(TakeFn));
                onEvent = ((EventFn)Marshal.GetDelegateForFunctionPointer(e, typeof(EventFn)))();
                if (onEvent == IntPtr.Zero) return;
                anchor = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
                anchor.hideFlags = HideFlags.HideAndDontSave;
                anchor.Apply(false, true);
                // (once a game: asking a texture for its native pointer waits for the render thread)
                IntPtr p = anchor.GetNativeTexturePtr();
                if (p == IntPtr.Zero) return;
                setup(p);
                float ms;
                seen = take(out ms);
                ok = seen >= 0;
                Debug.Log("[SmokeLab] the smoke's picture is timed on the graphics card's own clock (p243): " + (ok ? "yes" : "no"));
            }
            catch (Exception ex)
            {
                ok = false;
                Debug.Log("[SmokeLab] the graphics card's own clock cannot be read (" + ex.GetType().Name + ": " + ex.Message + "): the picture is timed by waiting for the card");
            }
        }

        /// <summary>The pass begins (its first timestamp, on the render thread).</summary>
        public static void Before() { if (ok) GL.IssuePluginEvent(onEvent, 1); }

        /// <summary>The pass has ended (its second).</summary>
        public static void After() { if (ok) GL.IssuePluginEvent(onEvent, 2); }

        /// <summary>What the card has given back since the last frame, kept (once a frame).</summary>
        public static void Gather(float now)
        {
            if (!ok) return;
            float ms;
            int c = take(out ms);
            if (c < 0)
            {
                ok = false;
                Debug.Log("[SmokeLab] the graphics card's own clock could not be set up: the picture is timed by waiting for the card");
                return;
            }
            if (c == seen || !(ms >= 0f) || ms > 10000f) { seen = c; return; }
            seen = c;
            times[next] = ms; at[next] = now;
            next = (next + 1) % Keep;
            if (count < Keep) count++;
        }

        /// <summary>The middle of the times measured in the last <paramref name="within"/> s (of the last five at most), ms;
        /// -1 if none.</summary>
        public static float Recent(float now, float within)
        {
            int m = 0;
            for (int k = 0; k < count && m < 5; k++)
            {
                int i = (next - 1 - k + Keep) % Keep;
                if (now - at[i] > within) break;
                pick[m++] = times[i];
            }
            if (m == 0) return -1f;
            Array.Sort(pick, 0, m);
            return (m & 1) == 1 ? pick[m / 2] : 0.5f * (pick[m / 2 - 1] + pick[m / 2]);
        }

        /// <summary>The newest time measured, ms; -1 if none yet.</summary>
        public static float Newest { get { return count > 0 ? times[(next - 1 + Keep) % Keep] : -1f; } }
    }
}
