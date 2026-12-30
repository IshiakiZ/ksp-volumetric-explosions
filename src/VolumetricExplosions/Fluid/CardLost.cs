using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmokeLab
{
    /// <summary>
    /// ((0.14.4), 2026-12-28) Says in the log when the game has lost the graphics card, and what Direct3D gives as the reason. Unity
    /// 2019 only says that one thing after another could not be made ("failed to create ... [0x887A0005]") and dies of it some
    /// seconds later; so neither a player's log nor a night of test films (twice, 2026-12-27 and 28, both within seconds of
    /// everything being made anew) told whether the card had hung on something drawn, its driver had failed, or it was reset.
    /// Direct3D 11 only, and only where its device can be asked; a question a second.
    /// </summary>
    static class CardLost
    {
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void GetDeviceFn(IntPtr self, out IntPtr device);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ReasonFn(IntPtr self);

        static bool tried;
        static IntPtr device;
        static ReasonFn reason;
        static Texture2D anchor;
        static float next;
        static readonly string[] did = new string[6];
        static int dids;

        public static bool Lost { get; private set; }

        /// <summary>Something large was begun on the card: told, with the time since, if the card is lost soon after.</summary>
        public static void Doing(string what) { did[dids++ % did.Length] = Time.realtimeSinceStartup.ToString("F1") + " s: " + what; }

        static T Slot<T>(IntPtr com, int slot) where T : class
        {
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(com), slot * IntPtr.Size), typeof(T)) as T;
        }

        /// <summary>Once a frame.</summary>
        public static void Look()
        {
            if (Lost || Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 1f;
            try
            {
                if (!tried)
                {
                    tried = true;
                    if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) return;
                    anchor = new Texture2D(4, 4, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.HideAndDontSave };
                    anchor.Apply(false, true);
                    IntPtr p = anchor.GetNativeTexturePtr();                    // (once: it waits for the render thread)
                    if (p == IntPtr.Zero) return;
                    Slot<GetDeviceFn>(p, 3)(p, out device);                     // (ID3D11DeviceChild::GetDevice; kept for the game's life)
                    if (device != IntPtr.Zero) reason = Slot<ReasonFn>(device, 39);     // (ID3D11Device::GetDeviceRemovedReason)
                }
                if (reason == null) return;
                int hr = reason(device);
                if (hr == 0) return;
                Lost = true;
                string why = hr == unchecked((int)0x887A0006) ? "it hung on something it was given to draw"
                           : hr == unchecked((int)0x887A0007) ? "it was reset after something it was given to draw"
                           : hr == unchecked((int)0x887A0020) ? "its driver failed"
                           : hr == unchecked((int)0x887A0005) ? "it was taken away, or its driver was changed"
                           : hr == unchecked((int)0x8007000E) ? "its memory ran out" : "no reason known";
                var last = new System.Text.StringBuilder();
                for (int i = Math.Max(0, dids - did.Length); i < dids; i++) last.Append("; ").Append(did[i % did.Length]);
                Debug.LogWarning("[SmokeLab] the graphics card was lost at " + Time.realtimeSinceStartup.ToString("F1") + " s (0x" + hr.ToString("X8") + "): " + why
                                 + ". The game cannot go on without it. Last begun by this mod" + (last.Length > 0 ? last.ToString() : ": nothing") + ".");
            }
            catch (Exception e)
            {
                reason = null;
                Debug.Log("[SmokeLab] whether the graphics card is still there cannot be asked here: " + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}
