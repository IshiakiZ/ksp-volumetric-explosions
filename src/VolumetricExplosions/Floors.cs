using System;
using UnityEngine;

namespace VolumetricExplosions
{
    /// <summary>
    /// (0.15.5) The runway, the floor of the launch pad and the paving of Kerbal Konstructs take any blow: see Paving. None of this mod's blasts has brought the first two down since
    /// 0.15.3 (Razing.Ground), but a craft coming down hard on them still did, and so did a bomb or a missile of BD Armory's. Fragmentation does the same (its Slabs): this is for
    /// a game that has this mod and not that one.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.FlightAndKSC, false)]
    public sealed class Floors : Paving
    {
        protected override bool Wanted()
        {
            // (read here too: which of this mod's own starts first is the game's to choose)
            try { Settings.Load(); } catch (Exception) { }
            return Settings.Enabled && SmokeLab.Tune.GroundWhole;
        }
        protected override void Say(string text) => Addon.Log(text);
    }
}
