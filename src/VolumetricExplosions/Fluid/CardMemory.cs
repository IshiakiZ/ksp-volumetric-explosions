using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SmokeLab
{
    /// <summary>
    /// (2026-12-18, session 458) What the graphics card's memory holds for this game, and how much of it the system means it
    /// to have: DXGI 1.4's QueryVideoMemoryInfo (Windows 10 and later; elsewhere, or when anything fails, Known stays false
    /// and nothing is asked again). Unity says only how much memory the card has, which is not what a game may use of it:
    /// on 2026-12-18 this PC's 16 GB card held 9 GB for a language model's server, and session 455's climb ran some 10 ms
    /// a frame slower than session 453's with the card 15.6 to 15.9 GB full. Budget is the system's figure for this game
    /// (past it, the system starts to move the game's textures off the card), Used what the game holds now, both in MB.
    /// Checked first in a program of its own (session 458's dxgi_probe): budget 12.7 GB of the card's 16 for a process in
    /// front while the test game and the language model's server ran.
    /// </summary>
    public static class CardMemory
    {
        public static bool Known { get; private set; }
        public static long BudgetMB { get; private set; }
        public static long UsedMB { get; private set; }
        /// <summary>
        /// What of the game's the system keeps for the card in the computer's own memory, MB (the non-local segment): what
        /// it moved off the card for want of room, and what was made there to begin with. Session 458's first flight held
        /// 4.1 to 4.4 GB of the smoke's volumes on a card whose budget for the game said 12 GB, and the game's figure on the
        /// card fell to 0.3 to 3.6 GB at times while the smoke's volumes stayed: the rest was here.
        /// </summary>
        public static long SystemMB { get; private set; }
        /// <summary>The most this game held at once since the scene began (ResetPeak), MB.</summary>
        public static long PeakMB { get; private set; }
        /// <summary>(p251) The card's own memory, MB (DXGI's DedicatedVideoMemory for it); 0 where not known.</summary>
        public static long TotalMB { get; private set; }
        /// <summary>
        /// (p251, 2026-12-19, session 583) What every program holds of the card's own memory, MB: Windows' counter "GPU
        /// Adapter Memory\Dedicated Usage" for this card (by its LUID, as Task Manager reads it), read by a thread of its own
        /// twice a second; -1 where it cannot be read (before Windows 10's 1709, or any failure). The system's budget for the
        /// game leaves out what other programs hold: in session 582 a language model's server held 9 GB of this PC's 16, the
        /// budget said 12 GB, and the game's things were moved off the card at 4.4 GB, the frames 100 to 260 ms for
        /// seconds at a time.
        /// </summary>
        public static long AllUsedMB { get { return allUsedMB; } }
        static long allUsedMB = -1;
        static string luidInstance;
        static System.Threading.Thread watcher;

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQueryW(string source, IntPtr user, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, IntPtr type, out PdhValue value);
        [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
        // (PDH_FMT_COUNTERVALUE: its status, then the value's union at 8)
        [StructLayout(LayoutKind.Explicit)] struct PdhValue { [FieldOffset(0)] public uint Status; [FieldOffset(8)] public long Large; }

        static void Watch()
        {
            IntPtr q = IntPtr.Zero, c;
            try
            {
                if (PdhOpenQueryW(null, IntPtr.Zero, out q) != 0) return;
                if (PdhAddEnglishCounterW(q, "\\GPU Adapter Memory(" + luidInstance + ")\\Dedicated Usage", IntPtr.Zero, out c) != 0) return;
                for (int misses = 0; misses < 20; )
                {
                    PdhValue v;
                    // (PDH_FMT_LARGE; the status 0 or 1, the data valid or new)
                    if (PdhCollectQueryData(q) == 0 && PdhGetFormattedCounterValue(c, 0x400, IntPtr.Zero, out v) == 0 && v.Status <= 1u && v.Large > 0)
                    { allUsedMB = v.Large >> 20; misses = 0; }
                    else misses++;
                    System.Threading.Thread.Sleep(500);
                }
            }
            catch (Exception) { }
            finally
            {
                allUsedMB = -1;
                if (q != IntPtr.Zero) PdhCloseQuery(q);
            }
        }

        [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int EnumAdapters1Fn(IntPtr self, uint index, out IntPtr adapter);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int QueryInterfaceFn(IntPtr self, ref Guid riid, out IntPtr obj);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint ReleaseFn(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetDesc1Fn(IntPtr self, IntPtr desc);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int QueryVideoMemoryInfoFn(IntPtr self, uint node, int group, IntPtr info);

        static bool tried, failed;
        static IntPtr adapter3, info;
        static QueryVideoMemoryInfoFn query;
        static int askedFrame = -1;

        // the slots of the vtables (dxgi.h, dxgi1_4.h): IUnknown 0 to 2, IDXGIObject 3 to 6; IDXGIFactory 7 to 11, and
        // IDXGIFactory1's EnumAdapters1 12; IDXGIAdapter 7 to 9, IDXGIAdapter1's GetDesc1 10, IDXGIAdapter2's GetDesc2 11,
        // IDXGIAdapter3 12 to 17, QueryVideoMemoryInfo 14
        static T Slot<T>(IntPtr com, int slot) where T : class
        {
            IntPtr vtable = Marshal.ReadIntPtr(com);
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(vtable, slot * IntPtr.Size), typeof(T)) as T;
        }

        static void Open()
        {
            tried = true;
            if (Application.platform != RuntimePlatform.WindowsPlayer && Application.platform != RuntimePlatform.WindowsEditor) { failed = true; return; }
            IntPtr factory = IntPtr.Zero, desc = IntPtr.Zero;
            try
            {
                var iidFactory1 = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
                var iidAdapter3 = new Guid("645967a4-1392-4310-a798-8053ce3e93fd");
                if (CreateDXGIFactory1(ref iidFactory1, out factory) != 0 || factory == IntPtr.Zero) { failed = true; return; }
                desc = Marshal.AllocHGlobal(512);
                int vendorWanted = SystemInfo.graphicsDeviceVendorID, deviceWanted = SystemInfo.graphicsDeviceID;
                IntPtr first = IntPtr.Zero, chosen = IntPtr.Zero;
                for (uint i = 0; i < 16; i++)
                {
                    IntPtr adapter;
                    if (Slot<EnumAdapters1Fn>(factory, 12)(factory, i, out adapter) != 0 || adapter == IntPtr.Zero) break;
                    bool match = false;
                    if (Slot<GetDesc1Fn>(adapter, 10)(adapter, desc) == 0)
                        match = Marshal.ReadInt32(desc, 256) == vendorWanted && Marshal.ReadInt32(desc, 260) == deviceWanted;
                    if (match && chosen == IntPtr.Zero) chosen = adapter;
                    else if (first == IntPtr.Zero) first = adapter;
                    else Slot<ReleaseFn>(adapter, 2)(adapter);
                }
                // (the card the game draws with, by its maker's and its own number; else the first, the system's main one)
                IntPtr use = chosen != IntPtr.Zero ? chosen : first;
                if (chosen != IntPtr.Zero && first != IntPtr.Zero) Slot<ReleaseFn>(first, 2)(first);
                if (use == IntPtr.Zero) { failed = true; return; }
                IntPtr a3;
                int hr = Slot<QueryInterfaceFn>(use, 0)(use, ref iidAdapter3, out a3);
                Slot<ReleaseFn>(use, 2)(use);
                if (hr != 0 || a3 == IntPtr.Zero) { failed = true; return; }
                adapter3 = a3;
                query = Slot<QueryVideoMemoryInfoFn>(adapter3, 14);
                info = Marshal.AllocHGlobal(64);
                // (p251: the card's own memory, and its LUID, by which Windows' counters name it (DXGI_ADAPTER_DESC1: the
                // memory at 272, the LUID's low and high halves at 296 and 300); the counters' watcher started)
                if (Slot<GetDesc1Fn>(adapter3, 10)(adapter3, desc) == 0)
                {
                    TotalMB = Marshal.ReadInt64(desc, 272) >> 20;
                    uint low = (uint)Marshal.ReadInt32(desc, 296), high = (uint)Marshal.ReadInt32(desc, 300);
                    luidInstance = "luid_0x" + high.ToString("X8") + "_0x" + low.ToString("X8") + "_phys_0";
                    watcher = new System.Threading.Thread(Watch);
                    watcher.IsBackground = true;
                    watcher.Name = "SmokeLab card memory";
                    watcher.Start();
                }
            }
            catch (Exception e)
            {
                failed = true;
                Debug.Log("[SmokeLab] the card's memory budget cannot be read here: " + e.Message);
            }
            finally
            {
                if (desc != IntPtr.Zero) Marshal.FreeHGlobal(desc);
                if (factory != IntPtr.Zero) Slot<ReleaseFn>(factory, 2)(factory);
            }
        }

        /// <summary>Read the figures, at most once a frame (false where they cannot be read).</summary>
        public static bool Read()
        {
            if (askedFrame == Time.frameCount) return Known;
            askedFrame = Time.frameCount;
            if (!tried) Open();
            if (failed) return Known = false;
            try
            {
                if (query(adapter3, 0, 0, info) != 0) return Known = false;       // (node 0, the card's own memory)
                BudgetMB = Marshal.ReadInt64(info, 0) >> 20;
                UsedMB = Marshal.ReadInt64(info, 8) >> 20;
                if (UsedMB > PeakMB) PeakMB = UsedMB;
                if (query(adapter3, 0, 1, info) == 0) SystemMB = Marshal.ReadInt64(info, 8) >> 20;
                return Known = true;
            }
            catch (Exception)
            {
                failed = true;
                return Known = false;
            }
        }

        public static void ResetPeak() { PeakMB = 0; }
    }
}
