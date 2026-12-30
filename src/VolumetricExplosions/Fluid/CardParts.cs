#if DEV
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// (session 613, development builds only) Every pass of the smoke's timed on the graphics card's own clock and added up by what it was for,
    /// by its kernel and by how many cells wide what it wrote is: tools/dev/cardparts/cardparts.c, a library of its own loaded by its path
    /// (Lab.Parts "on PATH"). A stamp after each pass; nothing is waited for.
    /// </summary>
    static class CardParts
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryW(string path);
        [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr module, string name);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void SetupFn(IntPtr texture);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr EventFn();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int TakeFn(double[] ms, int[] n, int slots, out int missed);

        /// <summary>Whether passes are stamped now.</summary>
        public static bool On;
        /// <summary>What the passes run now are for ("step 2 m", "light 4 m", "picture").</summary>
        public static string For = "";
        static IntPtr onEvent;
        static TakeFn take;
        static Texture2D anchor;
        const int Slots = 1000;
        struct Part : IEquatable<Part>
        {
            public string For, Name; public int Cells;
            public bool Equals(Part o) { return Cells == o.Cells && For == o.For && Name == o.Name; }
            public override int GetHashCode() { return (For.GetHashCode() * 31 + Name.GetHashCode()) * 31 + Cells; }
        }
        static readonly Dictionary<Part, int> slots = new Dictionary<Part, int>();
        static readonly List<Part> parts = new List<Part> { new Part { For = "", Name = "the game's own, between", Cells = 0 } };

        public static string Start(string path)
        {
            if (take == null)
            {
                IntPtr lib = LoadLibraryW(path.Replace('/', '\\'));
                if (lib == IntPtr.Zero) return "no library at " + path;
                var setup = (SetupFn)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib, "cp_setup"), typeof(SetupFn));
                take = (TakeFn)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib, "cp_take"), typeof(TakeFn));
                onEvent = ((EventFn)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib, "cp_event"), typeof(EventFn)))();
                anchor = new Texture2D(4, 4, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.HideAndDontSave };
                anchor.Apply(false, true);
                setup(anchor.GetNativeTexturePtr());
            }
            On = true;
            int missed; take(new double[Slots], new int[Slots], Slots, out missed);
            return "stamped";
        }
        /// <summary>A frame's stamps begin (its last frame's have ended).</summary>
        public static void Frame() { if (On) GL.IssuePluginEvent(onEvent, 1); }
        /// <summary>What has been done since the last stamp was not the smoke's.</summary>
        public static void Between() { if (On) GL.IssuePluginEvent(onEvent, 16); }
        public static void After(string name, int cells)
        {
            var p = new Part { For = For, Name = name, Cells = cells };
            int i;
            if (!slots.TryGetValue(p, out i))
            {
                if (parts.Count >= Slots) return;
                i = parts.Count; parts.Add(p); slots[p] = i;
            }
            GL.IssuePluginEvent(onEvent, 16 + i);
        }
        /// <summary>A line a part since the last call: what for | kernel | cells wide | ms a frame | times a frame; the first the frames it is of.</summary>
        public static string Take()
        {
            if (take == null) return "never begun";
            var ms = new double[Slots]; var n = new int[Slots]; int missed, frames = take(ms, n, Slots, out missed);
            if (frames < 0) return "the stamps could not be made";
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var b = new StringBuilder("frames | " + frames + " | missed | " + missed + "\n");
            for (int i = 0; i < parts.Count; i++) if (n[i] > 0) b.Append(parts[i].For).Append(" | ").Append(parts[i].Name).Append(" | ").Append(parts[i].Cells).Append(" | ").Append((ms[i] / Math.Max(frames, 1)).ToString("F4", inv)).Append(" | ").Append((n[i] / (double)Math.Max(frames, 1)).ToString("F2", inv)).Append('\n');
            return b.ToString();
        }
    }
}
#endif
