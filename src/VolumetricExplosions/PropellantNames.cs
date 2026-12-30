// Made from src/Keystone/Propellants.cs by tools/dev/propellants_sync.py: change that file and run it, not this one.
using System;
using System.Collections.Generic;
using System.Text;

namespace VolumetricExplosions
{
    /// <summary>What a resource is, as far as fire and smoke go: see PropellantNames.What.</summary>
    internal enum PropellantKind
    {
        /// <summary>A name that says nothing these mods can read.</summary>
        Unknown,
        /// <summary>Electric charge: an engine may draw it, nothing burns it.</summary>
        Charge,
        /// <summary>Air, taken in by a jet.</summary>
        Air,
        /// <summary>An electric engine's propellant: xenon, argon, krypton, lithium, iodine.</summary>
        Electric,
        /// <summary>A fusion or antimatter engine's: drawn by the mods that make those engines.</summary>
        Exotic,
        /// <summary>A reactor's fuel (uranium and the like): it heats an engine's propellant and is not itself let out.</summary>
        Nuclear,
        /// <summary>What does not burn: a cold-gas thruster's gas, a tank's pressurant (nitrogen, helium), a heat shield's ablator.</summary>
        Inert,
        /// <summary>Water, or steam.</summary>
        Water,
        /// <summary>Ore, rock, regolith.</summary>
        Ore,
        /// <summary>Liquid oxygen, however it is kept (cooled, densified, subcooled), or fluorine: an oxidiser that boils away when spilt.</summary>
        Oxygen,
        /// <summary>An oxidiser that keeps: the game's own Oxidizer, nitrogen tetroxide (MON), the nitric acids.</summary>
        Oxidiser,
        /// <summary>Hydrogen peroxide: an oxidiser beside a fuel, a monopropellant alone.</summary>
        Peroxide,
        /// <summary>Nitrous oxide: an oxidiser (a hybrid motor's), a monopropellant alone.</summary>
        Nitrous,
        /// <summary>The game's one liquid fuel, which stands for whichever real fuel the engine burning it was modelled on.</summary>
        LiquidFuel,
        /// <summary>A fuel by a name that says no more than that it is one ("RocketFuel", Karbonite).</summary>
        SomeFuel,
        /// <summary>Kerosene and its kin: RP-1, Syntin, jet fuel.</summary>
        Kerosene,
        /// <summary>The alcohols: ethanol, methanol.</summary>
        Alcohol,
        Hydrogen,
        /// <summary>Methane and the light hydrocarbons: ethane, propane.</summary>
        Methane,
        Ammonia,
        /// <summary>The fuels that keep, but plain hydrazine: Aerozine 50, MMH, UDMH, the amines, the boranes.</summary>
        Storable,
        /// <summary>Hydrazine itself: a storable fuel beside an oxidiser, a monopropellant alone.</summary>
        Hydrazine,
        /// <summary>The game's monopropellant.</summary>
        Mono,
        /// <summary>Solid propellant: a grain with its oxidiser in it.</summary>
        Solid,
        /// <summary>Kerosene and oxygen in one resource.</summary>
        Kerolox,
        /// <summary>Hydrogen and oxygen in one resource.</summary>
        Hydrolox,
        /// <summary>Methane and oxygen in one resource.</summary>
        Methalox,
    }

    /// <summary>
    /// (Since 2026-12-23, for a player's Merlin burning "Subcooled RP-1" with "CooledLOX", which drew no flame and no smoke.)
    /// What a resource is, read from its name, for every mod here that asks: the game's own few, and the many that other mods
    /// bring (Real Fuels, the Community Resource Pack, Cryo Tanks, a parts pack's own). Until then each mod knew a short list of
    /// names exactly, and an engine taking in one it did not know was left with the game's exhaust alone. A name is read
    /// loosely: in any case, its words split where its case changes or at anything not a letter or a digit, so that
    /// "Subcooled RP-1", "CooledLOX", "LOX-Densified" and "LqdOxygen" are all read for what they are. Volumetric Explosions
    /// keeps a copy of this (its PropellantNames.cs, made from this file by tools/dev/propellants_sync.py), as it stands alone.
    /// </summary>
    internal static class PropellantNames
    {
        static readonly Dictionary<string, PropellantKind> read = new Dictionary<string, PropellantKind>();
        static readonly object guard = new object();

        /// <summary>What a resource is, by its name (each name read once).</summary>
        public static PropellantKind What(string name)
        {
            if (string.IsNullOrEmpty(name)) return PropellantKind.Unknown;
            lock (guard)
            {
                if (read.TryGetValue(name, out PropellantKind known)) return known;
                PropellantKind stuff = Read(name);
                if (read.Count < 4096) read[name] = stuff;
                return stuff;
            }
        }

        /// <summary>Whether it is an oxidiser, alone or mixed with its fuel.</summary>
        public static bool IsOxidiser(PropellantKind s) => s == PropellantKind.Oxygen || s == PropellantKind.Oxidiser || s == PropellantKind.Peroxide || s == PropellantKind.Nitrous || IsMixed(s);

        /// <summary>Whether it is a fuel that burns with an oxidiser (or in air), alone or mixed with its oxidiser.</summary>
        public static bool IsFuel(PropellantKind s) => s == PropellantKind.LiquidFuel || s == PropellantKind.SomeFuel || s == PropellantKind.Kerosene || s == PropellantKind.Alcohol || s == PropellantKind.Hydrogen
                                              || s == PropellantKind.Methane || s == PropellantKind.Ammonia || s == PropellantKind.Storable || s == PropellantKind.Hydrazine || IsMixed(s);

        /// <summary>Whether it is fuel and oxidiser in one resource.</summary>
        public static bool IsMixed(PropellantKind s) => s == PropellantKind.Kerolox || s == PropellantKind.Hydrolox || s == PropellantKind.Methalox;

        /// <summary>Whether it is kept cold and boils away when spilt: liquid oxygen, hydrogen, methane.</summary>
        public static bool IsCold(PropellantKind s) => s == PropellantKind.Oxygen || s == PropellantKind.Hydrogen || s == PropellantKind.Methane || IsMixed(s);

        /// <summary>Whether it burns, or goes off, with nothing else: a monopropellant, a solid, or fuel mixed with its oxidiser.</summary>
        public static bool BurnsAlone(PropellantKind s) => s == PropellantKind.Mono || s == PropellantKind.Solid || s == PropellantKind.Hydrazine || s == PropellantKind.Peroxide || s == PropellantKind.Nitrous || IsMixed(s);

        /// <summary>Whether it can feed a fire at all (a name not known is taken as one that can, as it always was).</summary>
        public static bool CanBurn(PropellantKind s) => !(s == PropellantKind.Charge || s == PropellantKind.Air || s == PropellantKind.Electric || s == PropellantKind.Exotic || s == PropellantKind.Nuclear
                                                 || s == PropellantKind.Inert || s == PropellantKind.Water || s == PropellantKind.Ore);

        // ---- reading a name

        static PropellantKind Read(string name)
        {
            string j = Joined(name);
            if (j.Length == 0) return PropellantKind.Unknown;
            List<string> w = Words(name);
            // The game's own, as they are.
            switch (j)
            {
                case "liquidfuel": return PropellantKind.LiquidFuel;
                case "oxidizer": case "oxidiser": return PropellantKind.Oxidiser;
                case "monopropellant": return PropellantKind.Mono;
                case "solidfuel": return PropellantKind.Solid;
                case "electriccharge": return PropellantKind.Charge;
                case "intakeair": case "intakeatm": return PropellantKind.Air;
                case "xenongas": return PropellantKind.Electric;
                case "ore": return PropellantKind.Ore;
                case "ablator": return PropellantKind.Inert;
            }
            if (Has(j, "intake")) return PropellantKind.Air;
            if (Has(j, "electriccharge") || Has(j, "electricity")) return PropellantKind.Charge;
            // Fuel and oxidiser mixed in one resource.
            if (Has(j, "hydrolox")) return PropellantKind.Hydrolox;
            if (Has(j, "kerolox")) return PropellantKind.Kerolox;
            if (Has(j, "methalox")) return PropellantKind.Methalox;
            // The oxidisers. (Peroxide and the tetroxide before hydrogen, nitrogen and oxygen, whose names are in theirs.)
            if (Has(j, "peroxide") || Is(w, j, "htp") || Is(w, j, "h2o2")) return PropellantKind.Peroxide;
            if (Has(j, "tetroxide") || Has(j, "n2o4") || Is(w, j, "nto") || Mon(j) || Has(j, "irfna") || Has(j, "wfna") || Has(j, "nitricacid")
                || Has(j, "fluoride") || Is(w, j, "clf3") || Is(w, j, "clf5") || Is(w, j, "n2f4")
                || Is(w, j, "ak20") || Is(w, j, "ak27") || Is(w, j, "ak20i") || Is(w, j, "ak27i") || Is(w, j, "ak20f") || Is(w, j, "ak27p")
                || Is(w, j, "salbei")) return PropellantKind.Oxidiser;
            if (Has(j, "nitrous") || Is(w, j, "n2o")) return PropellantKind.Nitrous;
            if (Has(j, "oxygen") || Has(j, "fluorine") || Has(j, "flox") || Is(w, j, "lox") || Affix(j, "lox") || Is(w, j, "lo2") || Is(w, j, "gox")
                || Is(w, j, "o2") || Is(w, j, "lf2") || Is(w, j, "f2")) return PropellantKind.Oxygen;
            if (Has(j, "oxidizer") || Has(j, "oxidiser") || Has(j, "oxidant") || Is(w, j, "ox")) return PropellantKind.Oxidiser;
            // What fusion, antimatter and fission engines use (before hydrogen and helium, whose names are in some of theirs).
            if (Has(j, "antimatter") || Has(j, "antihydrogen") || Has(j, "fusion") || Has(j, "deuterium") || Has(j, "tritium") || Has(j, "helium3")
                || Is(w, j, "he3")) return PropellantKind.Exotic;
            if (Has(j, "uranium") || Has(j, "plutonium") || Has(j, "thorium") || Has(j, "nuclearfuel") || Has(j, "fissile") || Has(j, "depleted")) return PropellantKind.Nuclear;
            if (Has(j, "xenon") || Has(j, "argon") || Has(j, "krypton") || Has(j, "lithium") || Has(j, "iodine") || Has(j, "bismuth") || Has(j, "caesium")
                || Has(j, "cesium") || Has(j, "mercury")) return PropellantKind.Electric;
            // (water before the fuels: "H2O" is not hydrogen)
            if (Has(j, "water") || Has(j, "steam") || Affix(j, "h2o")) return PropellantKind.Water;
            // The fuels.
            if (j == "hydrazine" || j == "lqdhydrazine" || j == "n2h4" || j == "anhydroushydrazine") return PropellantKind.Hydrazine;
            if (Has(j, "hydrazine") || Has(j, "aerozine") || Is(w, j, "mmh") || Is(w, j, "udmh") || Is(w, j, "uh25") || Is(w, j, "a50") || Has(j, "tonka")
                || Has(j, "hydyne") || Has(j, "xylidine") || Has(j, "triethylamine") || Has(j, "aniline") || Has(j, "furfuryl") || Has(j, "borane")
                || Is(w, j, "teateb") || Is(w, j, "tg02") || Is(w, j, "deta") || Has(j, "anfa") || Is(w, j, "mhf3") || Is(w, j, "visol")
                || Is(w, j, "pb1")) return PropellantKind.Storable;
            if (Has(j, "hydrogen") || Is(w, j, "lh2") || Affix(j, "lh2") || Is(w, j, "slh2") || Is(w, j, "gh2") || Is(w, j, "h2")) return PropellantKind.Hydrogen;
            if (Has(j, "methane") || Has(j, "ethane") || Has(j, "propane") || Has(j, "butane") || Has(j, "ethylene") || Has(j, "propylene")
                || Is(w, j, "lng") || Is(w, j, "ch4") || Is(w, j, "lch4") || Is(w, j, "c3h8")) return PropellantKind.Methane;
            if (Has(j, "ammonia") || Is(w, j, "nh3")) return PropellantKind.Ammonia;
            if (Has(j, "kerosene") || Has(j, "kerosine") || Has(j, "paraffin") || Has(j, "syntin") || Has(j, "gasoline") || Has(j, "petrol") || Has(j, "diesel")
                || Has(j, "turpentine") || Has(j, "avgas") || Has(j, "jetfuel") || Is(w, j, "rp1") || Is(w, j, "rp2") || Affix(j, "rp1") || Affix(j, "rp2")
                || Is(w, j, "rg1") || Has(j, "jeta") || Is(w, j, "jp4") || Is(w, j, "jp5") || Is(w, j, "jp7") || Is(w, j, "jp8")
                || Is(w, j, "jp10")) return PropellantKind.Kerosene;
            if (Has(j, "ethanol") || Has(j, "methanol") || Has(j, "alcohol") || Has(j, "propanol")) return PropellantKind.Alcohol;
            if (Has(j, "solid") || Is(w, j, "htpb") || Is(w, j, "pban") || Is(w, j, "pspc") || Is(w, j, "ngnc") || Is(w, j, "ctpb") || Is(w, j, "pbaa")
                || Is(w, j, "apcp") || Is(w, j, "pbct") || Is(w, j, "cmdb") || Is(w, j, "pupe") || Has(j, "perchlorate") || Has(j, "doublebase") || Has(j, "cordite")
                || Has(j, "gunpowder") || Has(j, "blackpowder")) return PropellantKind.Solid;
            // (the "green" monopropellants too: ASCENT, which is AF-M315E, LMP-103S; and Cavea-B)
            if (Has(j, "monoprop") || j == "mono" || j == "ascent" || Has(j, "afm315e") || Has(j, "lmp103s") || Has(j, "cavea")) return PropellantKind.Mono;
            // What does not burn.
            if (Has(j, "nitrogen") || Has(j, "helium") || Has(j, "carbondioxide") || Has(j, "neon") || Is(w, j, "co2") || Is(w, j, "n2") || Is(w, j, "gn2")
                || Is(w, j, "ghe") || Has(j, "ablator") || Has(j, "coldgas") || Has(j, "pressurant")) return PropellantKind.Inert;
            if (Is(w, j, "ore") || Has(j, "regolith") || Is(w, j, "rock") || Is(w, j, "rocks") || Is(w, j, "dirt") || Is(w, j, "metal") || Is(w, j, "metals") || Has(j, "gypsum") || Has(j, "minerals")) return PropellantKind.Ore;
            if (Has(j, "fuel") || Has(j, "karbonite")) return PropellantKind.SomeFuel;
            return PropellantKind.Unknown;
        }

        /// <summary>The name in lower case, its letters and digits only ("Subcooled RP-1": subcooledrp1).</summary>
        static string Joined(string name)
        {
            var b = new StringBuilder(name.Length);
            foreach (char c in name) if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c));
            return b.ToString();
        }

        /// <summary>
        /// The name's words, in lower case: split at anything not a letter or a digit, and where the case changes ("CooledLOX":
        /// cooled, lox; "LOXSubcooled": lox, subcooled; "LH2Densified": lh2, densified); and a short word with the number that
        /// follows it taken together as well ("RP-1": rp, 1, and rp1).
        /// </summary>
        static List<string> Words(string name)
        {
            var words = new List<string>();
            var b = new StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (!char.IsLetterOrDigit(c)) { Flush(words, b); continue; }
                if (b.Length > 0 && char.IsUpper(c))
                {
                    char before = name[i - 1];
                    bool acronymEnds = char.IsUpper(before) && i + 1 < name.Length && char.IsLower(name[i + 1]);
                    if (char.IsLower(before) || char.IsDigit(before) || acronymEnds) Flush(words, b);
                }
                b.Append(char.ToLowerInvariant(c));
            }
            Flush(words, b);
            int n = words.Count;
            for (int i = 0; i + 1 < n; i++)
                if (Number(words[i + 1]) && !Number(words[i]) && words[i].Length <= 4) words.Add(words[i] + words[i + 1]);
            return words;
        }

        static void Flush(List<string> words, StringBuilder b)
        {
            if (b.Length > 0) { words.Add(b.ToString()); b.Length = 0; }
        }

        static bool Number(string s)
        {
            if (s.Length == 0) return false;
            foreach (char c in s) if (!char.IsDigit(c)) return false;
            return true;
        }

        static bool Has(string joined, string part) => joined.IndexOf(part, StringComparison.Ordinal) >= 0;

        /// <summary>Whether a short name is one of the words, or the whole name.</summary>
        static bool Is(List<string> words, string joined, string word) => joined == word || words.Contains(word);

        /// <summary>Whether the whole name begins or ends with it ("CooledLOX", "SubcooledRP1", "LOXD"): for the few short names that
        /// other words are put before or after.</summary>
        static bool Affix(string joined, string part) => joined.StartsWith(part, StringComparison.Ordinal) || joined.EndsWith(part, StringComparison.Ordinal);

        /// <summary>The mixed oxides of nitrogen, MON-3, MON-25 and so on.</summary>
        static bool Mon(string joined) => joined.Length > 3 && joined.StartsWith("mon", StringComparison.Ordinal) && char.IsDigit(joined[3]);
    }
}
