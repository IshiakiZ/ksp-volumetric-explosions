using System;
using System.Reflection;
using UnityEngine;

namespace VolumetricExplosions
{
    /// <summary>
    /// (0.15.5) What Keystone's anonymous reports hear from this mod, of the players who send them: whether its smoke is in the picture, what that costs the graphics card and the
    /// processor, how finely the air is cut, how full the card's memory is, and that something went up. Nothing where Keystone is not installed or is too old to ask
    /// (0.14 for what went up, 0.18 for the rest).
    /// </summary>
    static class Told
    {
        static Action<bool?> showing;
        static Action<string, double> measured;
        static Action<string> happened;
        static float next, fedAt = -100f;

        internal static void Begin(object mod)
        {
            try
            {
                Type m = mod.GetType();
                MethodInfo h = m.GetMethod("Happened", new[] { typeof(string) }), f = m.GetMethod("Measured", new[] { typeof(string), typeof(double) }), s = m.GetProperty("Showing")?.GetSetMethod();
                if (h != null) happened = (Action<string>)Delegate.CreateDelegate(typeof(Action<string>), mod, h);
                if (f == null || s == null) return;
                measured = (Action<string, double>)Delegate.CreateDelegate(typeof(Action<string, double>), mod, f);
                showing = (Action<bool?>)Delegate.CreateDelegate(typeof(Action<bool?>), mod, s);
            }
            catch (Exception) { showing = null; }
        }

        internal static void Did(string what) { if (happened != null) try { happened(what); } catch (Exception) { happened = null; } }

        /// <summary>Once a frame of a flight, after the air's own: whether there is any smoke to draw, whether an engine feeds it, and what the air took the processor.</summary>
        internal static void Frame(bool smoke, bool fed, float ms)
        {
            float now = Time.unscaledTime;
            if (fed) { if (now - fedAt > 20f) Did("engine smoke"); fedAt = now; }
            if (showing == null) return;
            showing(smoke);
            if (!smoke || now < next) return;
            next = now + 5f;
            if (SmokeLab.CardClock.Newest > 0f) measured("smoke, card ms", SmokeLab.CardClock.Newest);
            measured("smoke, processor ms", ms);
            int level = SmokeLab.SmokeFlight.S == null ? -1 : Array.IndexOf(Levels, SmokeLab.SmokeFlight.S.Quality);
            if (level >= 0) measured("level, 1 to 4", level + 1);
            if (!SmokeLab.CardMemory.Read() || SmokeLab.CardMemory.BudgetMB <= 0) return;
            measured("card memory MB", SmokeLab.CardMemory.UsedMB);
            measured("card memory, % of its share", 100.0 * SmokeLab.CardMemory.UsedMB / SmokeLab.CardMemory.BudgetMB);
        }
        static readonly string[] Levels = { "lowest", "low", "medium", "high" };
    }
}
