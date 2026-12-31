using System;
using System.Globalization;
using System.Reflection;

namespace SmokeLab
{
    /// <summary>
    /// The numbers of the source model that are a matter of calibration against photographs, in one place, so they can be
    /// changed from PluginData/settings.cfg while the game runs (a TUNING node, one "name = value" line each; the file
    /// is read again whenever it changes). Each default says what it rests on.
    /// </summary>
    public static class Tune
    {
        // ---- hand-over of a jet to the solver
        public static float HandoverMin = 120f, HandoverMax = 250f;   // m/s: the speed a jet has slowed to where the solver takes it
        public static float JetNoise = 0.3f;                // velocity noise in a handed-over jet, as a fraction of its speed (a jet's turbulence is 20 to 30%)
        public static float JetNoiseWave = 3f;              // its wavelength, in jet radii (finer than the grid resolves is wasted)

        // ---- a jet landing on the ground
        public static float RimSpeed = 50f;                 // m/s at the rim of the disc a landed jet is handed over as. A free wall jet
                                                            // would leave at well over 100 m/s in a sheet a few metres thick; a pad's
                                                            // pit, trench and edges break it into something thicker and slower, and the
                                                            // prototype's cloud only billows like a launch cloud's when it is (proto/pad_look.py)
        public static float DiscAspect = 1.33f;             // the disc's thickness over its radius
        public static float DiscNoise = 0.45f;              // velocity noise in it, as a fraction of the rim speed: lumps of the disc's own size
        // ((0.14.4), 2026-12-27) The same where there is no pad: a third as thick as it is round, and twice as fast at its rim (no
        // faster than the window's cells carry); OpenAspect 0: as a pad's, as until then.
        // (2026-12-28: lower and faster yet, 0.35 and 100 until then; it runs out from under the jet at OpenRun of the landed gas's
        // own speed, 0: there at once; and in tongues, OpenRag of its radius, 0: a circle)
        public static float OpenAspect = 0.2f, OpenSpeed = 200f, OpenLumps = 0.6f, OpenTurn = 0.6f, OpenRun = 0.7f, OpenRunMost = 140f, OpenRag = 0.5f;
        // ((0.14.4), 2026-12-27) 1: loose ground (sand, a dusty world, snow) gives a blast's wind and a jet the dust such ground does
        // (SmokeFlight.HostLoose, Plan.Loose), and what is said of a load of dust is said of the cubic metre, so that it is seen in
        // thin air as in thick; 0: every ground a soil under grass, as until then (white steam alone over Duna).
        public static float LooseGround = 1f, DustDeep = 1f, WorldSky = 1f, BlastThin = 1f;
        // ((0.14.4), 2026-12-28) and the simulated wind lifts that dust itself wherever it blows hard enough over such ground
        // (Window.Loosened): kg of fine dust for each kg of sand it moves a metre (0.0001 to 0.05 measured, by the ground), off ground as
        // loose as 100 of HostLoose.x; and the most the air on the ground takes, g/kg (more in thin air, by FluidSim.Thin: with 300 every
        // cell of a launch's front on sand was full or empty, and its edge stood in steps of the outer window's 4 m cells; with 8 it is
        // as thick to the eye, and smooth). 0: laid as rings round a blast, as until then.
        public static float WindDust = 0.003f, WindDustMost = 8f;
        public static float PadWater = 3f;                  // kg of deluge water met by each kg of exhaust on a launch pad (large pads: 3 to 5)
        public static float PadWaterHeat = 3f;               // kg of pad water per kg of exhaust that is only warmed and runs off, taking its heat
                                                            // with it. A real pad pours 2.5 to 6 kg of water per kg of exhaust in all, the Shuttle's 5
                                                            // with about a quarter of it boiled (research/01_plume_physics.md): this and PadWater's 3
                                                            // boil 1.7 kg of the 6 (session 271). 30 (2026-11-23 to 12-06) took some 85% of the
                                                            // exhaust's heat and kept the trench's smoke a low bank on the ground; 0 = none (p167)
        public static float PadContact = 0.9f;              // the part of the exhaust that really mixes with it
        // 1: a pad's water takes heat from the gas over it and gives steam and spray for the heat taken (react.comp, a
        // spread under -1.5); 0: the zone sets all the gas in it to one state, as until 2026-12-03: the air drawn in
        // along the ground left it as warm and as damp as the jet, and gas cooled there kept its room. (Written on a
        // misreading, smoke and fog droplets summed as smoke; the smoke was right all along. What it does mend is the
        // heat: of the 39 million K kg the Dynawing's jets give in six seconds on the pad the air keeps 10 to 13 at
        // every level stepped 60 times a second, the third the balance in Window.Quench leaves it, where it kept 11 at the low level and 17 at
        // the high; and the pad cloud's lobes are rounder. ksp/build/run_s151, h60 against q60.)
        public static float QuenchByHeat = 1f;
        public static float PadCarried = 0.35f;             // the part of the water left liquid that stays in the air as fine spray
        // (session 624) The part of a jet's gas that takes up water where it comes down on the open sea, and how many kilograms of water each of its own meets there: it blows a hollow in it and tears
        // its sides to spray, white with steam as under a booster that sets down at sea. (A jet of 1.3 MN throws 130 t of water a second at 10 m/s with all of its push; a twentieth of that is some
        // 14 times its own mass. With half of it in touch with the 3 kg of a pad, the first try, it dried its own spray: wisps.) SeaContact 0: the sea is ground like any other, as until then:
        // an engine low over the water blew up brown dust.
        public static float SeaContact = 1f, SeaPour = 12f;
        // (session 624) What the wind of a jet or a blast tears off the sea's face, by the rule for loose ground (WindDust, off ground as loose as SeaSpume x 100): some 7 g a square metre a second under
        // 30 m/s a metre up, as the spume of a storm's waves is reckoned at 1 to 10; from SeaSpumeFrom m/s on. 0: none, as until then: an engine more than some 25 m up left the sea under it as it was.
        public static float SeaSpume = 1f, SeaSpumeFrom = 15f;
        public static float PadVents = 1f;                  // 1 = on a pad with a flame trench (the stock pad's own smoke vents mark its ends) the
                                                            // quenched exhaust leaves through those ends as jets, not all round as a disc: the
                                                            // prototype's cloud then stands up in banks as a launch cloud does (proto/pad_trench.py).
                                                            // Seen in the game on 2026-11-23 (ksp/build/run_s6, run_s7).
        // Smoke thinner than this share of the mean around it (over 8 and 32 smoke cells) is taken for the thin tail the
        // grid's mixing leaves round dense smoke, and not drawn or lit: a cloud's edge is hard, as in photographs,
        // where the tail made it foggy (optical.comp). 0 = keep everything (seen in ksp/build/run_s17: haze17 beside dyna17).
        public static float HazeCut = 0.2f;
        // The fire a blast leaves on the ground: once the fireball has lifted clear (FireAfter times its burning time after
        // the burst), the wreck's fire and the foot of its column get up to FireLevels finer windows, each of half the
        // cell size, inside the blast's own (Flight.Refine). In the blast window's own cells (6 m for an 80 t rocket) a
        // fire 27 m across was four cells wide: no flames to be seen, and a column of strands.
        public static float FireLevels = 2f, FireAfter = 1.2f;
        // The fire's finer windows keep the lumps of the blast's own window (1), or have their own cells' (0). Tried at
        // 1 (ksp/build/run_s42, c1 against c2, foot_compare.jpg): the column's foot came out as a curtain of vertical
        // streaks where with its own small lumps it is billows, so 0 it stays.
        public static float FireLumps = 0f;
        // Burning fragments thrown out by a blast (Brands.cs): how many (times 2 + 1.45 sqrt(tonnes), 16 at most; 0 = none),
        // how fast (times 22 tonnes^0.27 m/s for the fastest), and how much smoke each leaves (times 45 g of soot per kg
        // of kerosene burnt, or 300 g of white smoke per kg of solid propellant). The soot was 80 g/kg at first, a
        // smouldering fire's yield: the trails hung in the sky as heavy black arcs for half a minute, where a real
        // fragment's flame, fanned by its own flight, leaves a thin grey streak (the first film of session 34). At 30
        // the trails were all but gone from the film of session 43 within ten seconds: 45 it is.
        public static float Brands = 1f, BrandSpeed = 1f, BrandSmoke = 1f;
        public static float BrandHeat = 1f, BrandGlow = 1f;     // switches for finding what a fragment costs: its heat in the air, its flame in the picture
        // BrandShards: 1 = a fragment is a piece of the rocket (p96, BrandPiece in the explosions mod): a patch of the skin
        // of a part that died in the blast, tumbling, blackened, glowing under its flame, lying where it comes down for
        // twenty seconds after it has gone out. 0 = a flame with nothing in it, as until 2026-12-04 (the owner's "yellow
        // orbs"). BrandFlame: 1 = its flame a tongue (Flight.Tongue): standing up from it at rest, blown back along its
        // way in flight, lumpy, cooler towards its tip, kerosene's at 1600 K. 0 = a ball, kerosene's at 1800 K, as then.
        public static float BrandShards = 1f, BrandFlame = 1f;
        // FlameColumn (p114, 2026-12-05): 1 = a fire at rest (a fragment lying on the ground, a wreck's fire) gives its heat
        // and smoke up its flame's height (Heskestad's, as its flame is drawn: FlameHeight), not into a ball round a point
        // 0.4 m over the ground, where it lay as a flat glowing patch held at brands.comp's cap (run_s195 kwm_high);
        // 0 = as until now.
        public static float FlameColumn = 0f;
        // SootUp (p122, 2026-12-05): 1 = a fire said as a puff (a pool of fuel alight, a wreck's fire, a burning piece on the
        // ground) whose flame is over two cells tall gives its soot along the upper half of that flame (Heskestad's height for
        // its heat, as its flame is drawn, bent back along its way), its heat where it burns; 0 = its soot where it burns too,
        // as until now. A fire's soot is made inside its flame and leaves it at the top (McCaffrey's continuous flame, the
        // lower third of Heskestad's height, is clear); laid at the foot, session 198's pool flame was hidden by its own soot
        // from about 5 s after it was lit, while the pool still burned (run_s198 khf_high).
        // (SootUp 1 the default since p125, 2026-12-05: session 199: kcs_high (as before) hid its pool fire under its own soot from 30 s, ksu_high (SootUp 1, a like fire, 0.9 against 1.3 GW, 128 m off) kept its flame seen to 38 s; run_s199/kerbin_sootup_s199.jpg, films/s199/kerbin_soot_up.mp4.)
        public static float SootUp = 1f;
        // (p146c, 2026-12-06) SootClear 1: with SootUp, the soot's lump begins its own radius above the flame's middle (and, for a
        // flame hardly taller than its lump is wide, at its tip), so that the lump's spread stays off the flame's lower half;
        // 0 = from the middle, as p122. The lump is never narrower than a smoke cell: on a burning part's flame 2.8 m high in a
        // window of 1 m cells (session 239's fs1) it reached down over the whole tongue and the flame was not seen, where the
        // old engine's was. A pool fire's flame tens of metres high is hardly changed (its lump begins a few metres higher).
        public static float SootClear = 1f;
        // (p146d, 2026-12-06, from session 240: with p146b and p146c the still fire's column rose and widened as a real plume does,
        // but its flame was still not seen (run_s240 fs2: some 6 to 10 of its 250 or so pixels showed, as a red speck at its
        // foot). PuffGlows draws the tongue from 0.5 of the fire's reach and 0.3 of the tongue's head radius above where it
        // burns, and the soot's lump was laid from where it burns: on fs2's 2.8 m flame, 0.8 m up, the lump lay over the middle
        // of the tongue.) SootTip 1: the soot's lump laid from where the tongue is drawn, over the share of the flame a fire of its
        // width hides under its own smoke: none for one a metre across, half (as p122) for one ten metres across and wider
        // (a small fire's flame is seen whole, its smoke leaving its tip; a large pool fire's smoke mantle hides all but its
        // lower part); 0 = as p146c.
        public static float SootTip = 1f;
        // (p148, 2026-12-06, from session 241: a still fire's plume (fs3, fx3) got going only 2 to 3 s after it was lit: half a
        // second in, the air over it rose at 0.3 m/s, at one second 1.2, and its soot sat as a black ball 7 m up for three
        // seconds; at 8 s it rose at 4.6 at the most where Heskestad's plume for its 2 MW has 6.5 on its axis 6 m up. Its flame,
        // a tongue 0.7 m round in cells of 1 m, cannot drive the grid's air as a real flame does.) FirePush 1: a fire at rest
        // (a puff with flame, still) holds the air in a column up its flame and its soot's lump at the speed Heskestad's plume
        // has on its axis at the flame's tip (u0 = 1.03 Qc^(1/3) (z - z0)^(-1/3), kW and m, Qc 0.7 of its heat), times the
        // flame's own width over the column's (the column a cell and a half round at the least: so the column carries about the
        // push a flame of its width does); FirePushRate: how fast it brings the air to that speed, 1/s. An emitter that pushes
        // the air and leaves the gas alone (emit.glsl's p136 cone, 0 = none, as until now).
        public static float FirePush = 1f;
        public static float FirePushRate = 4f;
        // (p150, 2026-12-06, from session 242: with the push (p148) the still fire's air rose from the moment it was lit, but its
        // soot still sat as a black ball 5 m over the adapter for 5 s and its column then stood smooth, where the old engine's
        // billowed up some 5 m/s from the start (run_s242 fs5 and fs7, films/s242/fire_sheet.jpg). FeedPuffs laid the fire's
        // heat round its foot and its soot 4 to 5 m higher, over the drawn tongue's tip, and cold (0.3 K over the air there at
        // 2 s): carried only by the jet under it, it spread as a cap.) FireHeatUp: this share of a still fire's heat laid with
        // its soot (a fire's soot leaves its flame's tip in the flame's own hot gas, and all the heat the flame gives the air
        // goes up through there), the rest round its foot; 0 = all round its foot, as until now. FirePuffing: a still fire's
        // flame puffs as a pool fire's does, its flame necking and a ring of hot gas and soot leaving its tip (Cetegen and
        // Ahmed 1993: 1.5 D^(-1/2) a second, D its width in metres, from 3 cm to 50 m; 1 Hz for 2.4 m): what leaves its tip
        // (its soot and that heat, and its push) comes and goes by this share of its mean, and its drawn tongue grows and
        // shrinks by a quarter of it, each fire at its own phase; 0 = steady, as until now. ArmoryFireCells: a still fire's
        // own window (Flight.FireAt) has cells of its width over this many (in quarter metres, from a quarter to a half of the
        // usual cell), and one more outer window when finer than until now, so that its outermost is as large; 0 = the small
        // windows' half cell, as until now (1 m: a fire 2.4 m across over two and a half cells).
        public static float FireHeatUp = 0f;
        public static float FirePuffing = 0f;
        public static float ArmoryFireCells = 0f;
        // (p151, 2026-12-06, from session 244: with p150 the still fire's plume had Heskestad's speed and spread, but its column
        // was a thin soft rope, bluish where thin, without the billows of the old engine's (films/s244): a window's cells of
        // half a metre cannot hold a plume's eddies, and at most three fire windows stand, so most fires of a battle were the
        // old engine's still.) ArmoryFireColumn 1: a still fire that no window holds lays its soot as a column of this engine's
        // tubes (Tubes.FeedColumn), its flame the old engine's (Lab.ArmoryFire returns 2, as for a moving fire's soot). Its
        // soot leaves the flame ColumnFrom of the flame's height up (Heskestad's L = 0.235 Q^0.4 - 1.02 D) a node every
        // ColumnStep seconds, each rising as the soot of Heskestad's plume does, at ColumnRise of the speed on its axis (u0 =
        // 1.03 Qc^(1/3) (z - z0)^(-1/3): Gaussian profiles of soot a little wider than of speed carry it up at some 0.43 to
        // 0.5 of u0), so it is (z - z0)^(4/3) = zf^(4/3) + (4/3) ColumnRise 1.03 Qc^(1/3) t; spread ColumnSpread (z - z0)
        // times the root of the gas's temperature over the air's (Heskestad's half-width 0.12 (z - z0) (T0/Tair)^(1/2) is
        // 1.18 standard deviations); in a wind no higher than a bent-over plume (Briggs: 1.6 F^(1/3) t^(2/3) U^(-1/3)), whose
        // spread is its rise over ColumnBent (Pasquill's 3.5); carried by the wind. Its smoke a metre is what the fire makes
        // a second over the soot's speed along the column (so each node's mass is kept as the column slows and bends), its
        // puffing (FirePuffing) laid in and mixed out over ColumnBeatFade seconds. A node is dropped where its neighbours are
        // closer than ColumnThin of its radius. Its lumps (trails.comp) widen by its own spread law fitted over its first 20 s
        // (r^2 = r0^2 + 2 K t, K per segment), laid along it so that they are as long as round where the soot is
        // ColumnLumpAt seconds old. ArmoryFireRun: the share of a kerosene pool's burning (0.055 kg/m^2/s) a grown fire burns
        // at in the new engine (0: 0.35, the old engine's share, as until now; a real pool fire burns at the full rate).
        // (p151d, 2026-12-06, from sessions 245 to 247: on by default, as SootSpectral, TubeShadow and ColumnPuffing.)
        public static float ArmoryFireColumn = 1f;
        public static float ArmoryFireRun = 1f;
        public static float ColumnFrom = 0.5f;
        public static float ColumnStep = 0.25f;
        public static float ColumnRise = 0.45f;
        public static float ColumnSpread = 0.102f;
        public static float ColumnBent = 3.5f;
        public static float ColumnBeatFade = 3f;
        public static float ColumnThin = 0.6f;
        public static float ColumnLumpAt = 4f;
        // (p151b, 2026-12-06, from session 245: the column rose as the plume's laws say and cost a fifth of a millisecond, but
        // looked a soft navy pipe: ksp/build/run_s245.) ColumnMove 1: every node of a column rises by the column's law as it is
        // now, each keeping its own rise so far (ColumnLaw.Move: (z - z0)^(4/3) and the bent-over rise's 3/2 power grow at the
        // law's rates); with each node's law its own, a node laid while the fire was small rose slower than one laid as it
        // grew, and was overtaken (a thin needle over the growing fire, folds in the column). ColumnGust: the air's own
        // wanderings where no wind blows (m/s, rms; their memory ColumnGustTime s), which carry the column's soot as a wind
        // would: a column that stood as straight as a pipe now leans and wanders as a real one does on a still day. ColumnEdge:
        // a column's face as crisp as a young trail's however old its soot (a plume is turbulent all the way up, unlike a
        // trail left to settle: 0 its kappa the young trail's, 1 as a trail's that ages). ColumnPaved: the half-width (m) of
        // what is built under a column's foot (the runway's), lighting it from below as pale concrete as far as it fills its
        // view of the ground (a strip's view factor, a / (a^2 + h^2)^(1/2)), grass beyond. SootSpectral: soot's extinction's
        // Angstrom exponent (absorption about 1/lambda, its fifth of scattering steeper: 1.2 across red 610, green 550 and
        // blue 465 nm, so blue is taken out 1.22 times and red 0.88 times as much as green), so that the sky through thin soot
        // goes brownish grey and not the blue of the grey pipe (trails.comp reckons the light by colour and hands the red's and
        // the blue's let-through to composite.comp where no window is awake; 0: grey, as until now). SootOmegaTilt: soot's
        // albedo's tilt with wavelength, the same way (0: grey).
        public static float ColumnMove = 1f;
        public static float ColumnGust = 0.35f;
        public static float ColumnGustTime = 15f;
        public static float ColumnEdge = 0f;
        public static float ColumnPaved = 35f;
        public static float SootSpectral = 1.2f;
        public static float SootOmegaTilt = 0f;
        // (p151c, 2026-12-06, from session 246: p151b's column rose as one plume, leaned and bent in the wind, but its head was
        // cut off flat and its first seconds were a starburst of streaks: ksp/build/run_s246.) ColumnCap: the column's head
        // while it is the soot of its first moments (its first node not yet gone), the starting plume's cap (Turner's): so many
        // times as wide as the column under it at its widest, round over the top (three nodes over its first, a hemisphere of
        // the face's radius), narrowing to the column below over ColumnCapUnder of its own face radii; 0: cut off where its
        // first node is, its smoke faded in along it as a trail's end (TubeFade), as until now. TubeCarry: each node's way
        // round its axis that its lumps are laid from (trails.comp's trailAt) carried along the trail from node to node and kept
        // by the node from frame to frame; 0: from the up there, as until now (a frame that spins round an axis standing nearly
        // upright: the young column's starburst).
        public static float ColumnCap = 1.6f;
        public static float ColumnCapUnder = 1.2f;
        public static float TubeCarry = 1f;
        // (p151d, 2026-12-06) ColumnPuffing: a column's puffing (as FirePuffing is a window's still fire's, which stays 0 by
        // default: p150's window fire was judged as a whole and not kept), laid in as bands and mixed out over ColumnBeatFade
        // (flown 0.6 with p151b and p151c in sessions 246 and 247; until p151d a column took FirePuffing's).
        public static float ColumnPuffing = 0.6f;
        // BrandOxy (p111, 2026-12-05): 1 = in air with no oxygen in it (Duna's) a fragment of kerosene burns 1 to 3 s on the
        // oxidiser it carries, and the other mods' burning pieces only smoke a little, no flame (Flight.Throw, Lab.Trail,
        // Lab.Burning); solid propellant burns on. 0 = they burn there as in Kerbin's air, as until now.
        // (1 the default since p119, 2026-12-05: in sessions 196 and 197 Duna's crashes smoked thinly and nothing burned.)
        public static float BrandOxy = 1f;
        // ShellsShared (p110, 2026-12-05): 1 = a fragment of a blast handed no parts' shapes is cut from those of the nearest
        // blast of its crash that has some, and up to 64 pieces are kept at once (BrandPiece); 0 = it is a flame with nothing
        // in it, and 40 at most, as until now (run_s194 gwf_high at 26 s: 8 pieces among 39 fragments, and orbs).
        // (1 the default since p119, 2026-12-05: with it and ShellsHidden most of a crash's fragments were pieces, sessions 196 and 197.)
        public static float ShellsShared = 1f;
        // ShellsHidden (p115, 2026-12-05): 1 = a part another mod hid before the game destroyed it (Fragmentation hides a part
        // it has broken into pieces of its own) still gives the shapes it was drawn with to its blast's burning fragments
        // (Records, Death.looks; no wreckage of this mod's is made of them); 0 = none, as until now: in session 196 one
        // blast of a crash in ten had any, and once it had gone the fragments of those after it were flames with nothing in
        // them (run_s196 kbg_high).
        // (1 the default since p119, 2026-12-05: in session 197 most blasts of a crash were handed their own parts' shapes.)
        public static float ShellsHidden = 1f;
        // BrandGround (p107, 2026-12-05): a fragment of kerosene that comes down burns on as a pool fire, at this share of
        // kerosene's 0.055 kg/m2/s over its footprint, for as long as the fuel it had left lasts (Flight.GroundFire): an
        // eighth of its rate in the air, eight times as long. 0 = at its rate in the air until its life is out, as until
        // now: 9 to 27 MW for 4 to 18 s each, black columns standing on the ground after a crash (run_s194b kwfs_high).
        // (1 the default since p119, 2026-12-05: with it and MixElse no black columns stood on the ground, sessions 195 to 197.)
        public static float BrandGround = 1f;
        // GlowRank (p103, 2026-12-05): 1 = the fragments' flames the picture is handed are those in it, the biggest as seen
        // first (Flight.RankGlows); 0 = all, in the order they were made, as until then. GlowMost: how many it draws, at most
        // 48 (24 until then; a crash throws 40 and more, and half of those in sight were left out: ksp/build/flames_seen.py).
        // (1 and 48 since session 193, p103b.)
        public static float GlowRank = 1f, GlowMost = 48f;
        // PuffFlames (p104, 2026-12-05): 1 = a small fire said as a puff (another mod's wreck through Trails, this mod's own
        // wreckage) is drawn as a fragment's flame is, a tongue from where it burns (Flight.PuffGlows); 0 = only its heat and
        // smoke laid in the air, as until now (in Duna's thin air that heat sat at the +1,500 K cap: orange eggs over the
        // wrecks and orbs along the pieces' trails, ksp/build/run_s192). SmallFireCap: the most a fragment's or a puff's heat
        // makes a smoke cell over the air, K (brands.comp; 0 = 1,500 K, as until now): with their flames drawn, the air round
        // them need be no hotter than a fire's plume.
        // (PuffFlames 1 the default since p119, 2026-12-05: flown in every crash of sessions 195 to 197. SmallFireCap
        // stays 0: flown once, session 194, with no verdict.)
        public static float PuffFlames = 1f, SmallFireCap = 0f;
        // HostFires (p120, 2026-12-05): 1 = while the simulated air runs, what another mod says is burning, dust or a spray
        // through Sources.Burning (Fragmentation's pool of fuel alight where a craft came down, up to 28 m across, and the
        // fire on the wreck it watches) is made by that air as a wreck's fire said through Trails is (Lab.HostFire: its smoke
        // and heat laid as a puff, its flame drawn with PuffFlames); 0 = laid as the old engine's particles beside the air's
        // smoke, with their own flame, as until now (session 197's Kerbin crashes: 7,500 to 11,700 of its particles alive, 6 ms
        // a frame on the processor, and that flame took the engines' flames out of the air's picture: Lab.Flamed).
        // (HostFires 1 the default since p121, 2026-12-05: session 198's khf_high: a crash's pool fires and the wreck's fire made by the simulated air, not the old engine's flat red and yellow-green particle patch; the old engine's processor time at the crash fell from 6 to 10 ms to 2 to 3 ms.)
        public static float HostFires = 1f;
        // HostFireTubes (p236, 2026-12-19): 1 = something alight said through Sources.Burning where no window holds it has its
        // soot laid as a BD Armory fire's is (Lab.OutsideFire: a moving one's as a dark tube, a still one's as a rising column
        // of tubes or in a small window made under it), its flame alone the old engine's; 0 = the old engine's whole, as until
        // now: session 527's fall, a Kerbal X thrown onto the grass, had one burning piece clear of the crash's windows feed
        // 372 to 906 of the old engine's smoke particles from 3 s to 60 s.
        public static float HostFireTubes = 1f;
        // GlowLight (p97, 2026-12-04): what sets the lamp a blast lights the game's own scene with (Lights.cs). 1 = the
        // light the fire drawn sends out, measured in its window (glow.comp). 0 = the formula for a fireball in air that
        // set it until then, a seven-second fade for twenty tonnes wherever it burns (on Duna it lit the ground orange
        // for ten seconds after the fire drawn was out). -1 = no lamp for blasts (a control for pictures).
        public static float GlowLight = 1f;
        // GlowWays (p199, 2026-12-08): how the lamp sends that measured light out (glow.comp, SmokeLight.MeasureGlow,
        // SceneLights.Cookie). 1 = each way what the fire sends that way: the light straight down, 45 degrees down and
        // level are measured, a cookie spreads them by the angle from the vertical, and the lamp stands where the light
        // 45 degrees down and level comes from (sessions 375 and 376). 0 = the mean of all six ways, alike every way,
        // from the middle of all the light (p97): session 373's Kerbal X on its pad, 2.4e10 cd at 6 s from 120 m up in the
        // cloud's burning top, lit the pad under and in front of the cloud's black body as brightly as anywhere (what goes
        // down through it, 1.9e9 cd).
        public static float GlowWays = 1f;
        // The frame-rate guard (Flight.Draw): the smoke's picture is sized so that its pass takes PictureBudget ms on the
        // graphics card, down to GuardFloor of its set size; the pass is not timed while frames are under GuardFast ms
        // at full size.
        // (And no more than what is left of a frame of FrameTarget ms after everything else in it, though never under
        // PictureLeast: since 2026-11-25.)
        public static float PictureBudget = 12f, GuardFast = 13f, GuardFloor = 0.5f, FrameTarget = 16.7f, PictureLeast = 4f;
        // p165 (Flight.Draw): 1 = the pass is timed again twice as late each time the picture's size stays as it was, up to
        // GuardBackMost seconds apart, and at once when the frames have grown or shrunk by a quarter since; 0 = every two
        // seconds, as until 2026-12-06 (each timing makes the processor wait for the card twice: 55 to 130 ms frames every two
        // seconds at the high level wherever frames were over GuardFast, session 267). (1 the default since session 269: from
        // 10 s to 40 s of a launch at high 14 slow frames where 23, 0.70 s lost to them where 1.23, the beat gone.)
        public static float GuardBack = 1f, GuardBackMost = 16f;
        // p243 (Flight.Draw, CardClock.cs, Native/gputime.c): 1 = with Direct3D 11 and the mod's library, the pass timed on
        // the graphics card's own clock, every frame it is drawn, the processor never waiting (two timestamps round it, read
        // back frames later), and the guard choosing by the middle of the last few times; 0 = by waiting for the card
        // before and after the pass (Atlas.Sync), as until 2026-12-19; 2 = both, the guard going by the wait and the log
        // giving the two side by side (to compare). Where it cannot be read (another graphics API, no library), as 0.
        public static float GuardCardClock = 1f;
        // For measuring only: the graphics card made so many times slower for everything the simulated air asks of it
        // (Kernel.Repeat: each pass drawn that many times over). 1 as shipped.
        // 1 = a profiled frame also times each window's step part by part (FluidSim.Part; the waits add to the step's own
        // figure, so not by default).
        public static float StepParts = 0f;
        // A tick of the simulated air on the processor longer than this, ms, is written to the log part by part, once in
        // two seconds at most (Flight.TickEnd; 0 = never).
        public static float SlowTick = 15f;
        // 1 = the smoke's second advection stage is skipped in smoke cells where the first found nothing (0 = done in
        // every cell, as until 2026-11-30: a quarter of a 64-cell window's step).
        public static float LeanCarry = 1f;
        // (p186, 2026-12-08) What counts as nothing there: the heat per volume (1 - Ta / T; 1e-4 is a thirtieth of a kelvin)
        // and the water vapour over the air's, g/kg (1e-3), as until now. Since p172i (OneAir) a cell's heat and vapour are
        // their excess over the air at its own height, and air the flow has moved up or down a quarter of a metre holds a
        // thousandth of a gram of vapour over it: in a launch the second stage ran in nearly every cell, its cost in the 4 m
        // window four times what it was without OneAir (session 355). 3.5e-4 (a tenth of a kelvin) and 0.02 g/kg from
        // 2026-12-08 (sessions 356 to 359), with LeanNear below. Session 356, without LeanNear: the second stage 0.46,
        // 0.27 and 0.21 ms at 2, 4 and 8 m where 0.77, 0.83 and 0.78; session 357, with it, the whole launch's mean frame
        // 0.95 of what it was.
        public static float LeanHeat = 3.5e-4f, LeanVapour = 0.02f;
        // (p186b, 2026-12-08) 1 = a cell is handed on unheld only where its six neighbours' first-stage answers are under the
        // same: beside smoke the hold's change the skip drops is not nothing, and HoldBack lost its take-back there while
        // the overshoots inside the smoke were still given back, smoke made at every edge the air leaves (session 356: a
        // launch trail's lower windows 12 to 20% more white smoke with LeanVapour 0.02 and LeanHeat 3.5e-4). 0 = as until p186b.
        // With it the smoke is what carrying every cell in full gives (sessions 357 to 359: the pad, the trail, the books);
        // the skip as it was made smoke on the ground too, where air the launch never stirred holds no excess at all.
        public static float LeanNear = 1f;
        public static float SlowCard = 1f;
        // The longest step, seconds, that a window with a source in it takes in one go: a longer one is taken in two or
        // three parts (Flight: the step). A fire stepped 50 ms at a time burns as a narrow column of clean flame;
        // at 33 ms and under it is what it is at 15 (ksp/build/run_s66 q_lowB_pad against run_s67 w_lowest30_pad).
        public static float FedStep = 0.035f;
        public static float Jitter = 1f;                    // view.comp uJit: 0 = every pixel's ray starts at the same offset (a test switch)
        public static float TinyStep = 2e-4f;               // view.comp uTiny: samples too thin to count are passed over on one look (0 = all shaded)
        public static float FarLod = 0.6f, RayBudget = 96f;       // view.comp uLodK and uBudget: windows finer than the pixels give way; a ray's budget of shaded samples
        // ThinStep, ThinMost (p117, 2026-12-05): view.comp uThinStep, uThinMost: in thin smoke the picture's steps lengthen
        // while a step holds under ThinStep optical depths (by the coarse level about the point), to at most ThinMost times
        // the usual; one that lands in denser smoke goes back. 0 = as until now (run_s196 kso_high: a camera in a
        // crash's thin soot, half the pixels shading over 30 samples, the picture 29 to 31 ms).
        public static float ThinStep = 0f, ThinMost = 4f;
        // BlockMost (p118, 2026-12-05): 1 = the optical volume's coarse levels keep each block's densest cell (mipdown.comp
        // uMaxB) and ThinStep goes by it, no further than the block's end, with no look more and no step back; 0 = as
        // until now (ThinStep by the block's mean).
        public static float BlockMost = 0f;
        public static float GlowStep = 1f;                  // view.comp uGlowStep (p99): 1 = past its budget a ray keeps the usual step through what glows; 0 = as until 2026-12-04
        public static float GlowKeep = 1f;                  // view.comp uGlowKeep (p100): 1 = smoke too thin to dim its step keeps its own light and a block of it that glows is not empty; 0 = as until 2026-12-04
        public static float GlowSub = 3f;                   // view.comp uGlowSub (p102, p102b, p102d): where smoke may hold a fire, its own light marched at so many points along a march step, each with its own smoke read as a sample is; 1 = at one, as until 2026-12-04
        // FireBend (p264, session 622): a fire's outline moved about by the lumps' noise, smoke cells on the mean (view.comp fireBend$W): round a pad's fireball the
        // cells themselves were seen, a flight of steps two metres high. 0 = as until then. FireSmooth: 1 = a fire's thin edge read smooth, as dense smoke is.
        public static float FireBend = 0.5f, FireSmooth = 1f;
        // (p265, (0.14.4)) FireSkin: how well a fire's gas is stirred out to its face (Kernels/shaders/skin.glsl): times the speed of eddies as large as the
        // skin of soot is deep that is seen of it; 0: a fire looks as hot, and radiates, as the gas a cell behind its face. FireStir: the least speed counted
        // of the eddies a cell across, m/s. FireSkinCools 1: it loses its heat by that skin too.
        // (1.3: the face of a full rocket's fireball on the pad gives 521, 426 and 315 kW/m2 at .6, 1.2 and 2.2 s, card/facelook.py; real ones' 280 to 400 over those
        // seconds, research/02. Until then 1,337)
        public static float FireSkin = 1.3f, FireStir = 0.8f, FireSkinCools = 1f;
        // (p266) FireAges: that face as patches of all ages, bright cells and dark folds, their ages spread by so much (Kernels/shaders/ages.glsl); 0: one heat all over.
        // (p271) LumpsYoung: how long a layer of the lumps lives in a young blast's windows, as a share of the blast's age (from 0.12 s up to the 1.2 s it is everywhere else); 0: 1.2 s
        // there too, and the ball an onion of thin shells.
        public static float LumpsYoung = 0.55f;
        public static float FireAges = 0.9f;
        // (p268) FilmBleed: how much of each colour's light the camera's film takes in as the others' too: what is far over white goes pale, not lemon yellow (composite.comp); 0: none.
        public static float FilmBleed = 0.08f;
        // LampPixel (session 622): 1 = a blast's lamp on the game's scene is drawn on everything in its reach, however few lamps the game's settings allow (Lights.cs, Set, 0 = as until then).
        public static float LampPixel = 1f;
        // (p267) LampTrue 1: a blast's lamp on the game's own scene as strong as its light is there, in the numbers the game shows its scene by (Lights.cs SetTrue); 0: as until then.
        public static float LampTrue = 1f;
        /// <summary>And by night its light counted so many times.</summary>
        public static float LampNight = 2.5f;
        public static float GlowNear = 0.45f;               // view.comp uGlowNear (p102b, p102c): smoke whose heat over its soot (a thousand kelvin over the air's) is over this is marched finely; 0.45 = only what glows (p102e: with its march 0.2 cost 40 to 60% more than one point a step where 0.45 cost 0 to 15%, and drew no better, ksp/build/run_s188)
        public static float GlowFine = 0f;                  // view.comp uGlowFine (p102c): 1 = such smoke marched in quarter steps, each shaded in full, as dense smoke is (what steps a sixth as long draw, at 2.3 to 2.7 times the cost in a crash's warm smoke, ksp/build/run_s186); 0 = not
        public static float GlowEdges = 2f;                 // view.comp uGlowEdges (p102e): 1 = where smoke is read with one look, its own light marched from one plane of cell centres to the next and summed exactly between them (the sieve p102d left on a thin flame, ksp/build/run_s187); 2 = and no piece over a third of a cell (a lone burning cell 2% dim, not 5%: ksp/build/sim_glowedges2.py); 0 = as p102d
        public static float StepK = 0.75f;                  // view.comp uStepK: the picture's march step in smoke cells (a setting for the bench)
        // view.comp uDeep, uLinK, uSplit (0 = none of it): march steps that lengthen for each DeepStep optical depths of
        // smoke in front of them; smoke under ThinLinear optical depths to the cell read with one look; and for
        // comparing, squares SplitTest pixels wide drawn without either beside squares drawn with.
        // Flown in squares 2026-11-24 (ksp/build/run_s59, ksp/split_check.py): no square to be seen or measured, and in
        // a launch's fog five times fewer samples shaded; the whole launch 67 to 70 frames a second for 62 (run_s60).
        public static float DeepStep = 2f, ThinLinear = 0.1f, SplitTest = 0f;
        // The lumps left out of a sample once the ray lets through under this (view.comp uLumpDeep; 0 = never, as until
        // 2026-12-02), and a ray stopped once it lets through under MarchStop (uStopT; 0.002 as until 2026-12-02,
        // written 2026-12-02, to be measured).
        public static float LumpDeep = 0f, MarchStop = 0.002f;
        public static float ThinOut = 0.008f, PixStep = 1.25f;      // view.comp uThin and uPixK: thin air drawn from coarser windows; shortest step in pixels
        // Of the windows a point of the ground lies in (the sun's ray starts in them all), the chain takes the one the
        // ray leaves last first (view.comp and sunshade.comp uChainTie). A window inside an outer window carries its sun
        // depth on through the outer ones (JoinSun), and taken first, as the finest window of the pass, it had the outer
        // windows' depth beyond its faces added again: a launch column's shadow on the ground counted twice from the pad
        // window's top up and three times from its outer window's top up (found 2026-12-04, p80, 0 = finest first, as before).
        public static float ChainTie = 1f;
        public static float SunChain = 1f;                  // 1: the ground's shadow adds up the windows the sun's ray passes through one after another (view.comp uSunChain); 0: the deepest window's alone, as until 2026-11-30
        // 1: with the picture in two passes the shadow on the scene is worked out once over the windows of both
        // (sunshade.comp, p70); 0: each pass folds in its own, as until 2026-12-03 (a launch column's shadow on the grass
        // went 0.63 to 0.43 of the grass's light in the frame the eighth window was made: ksp/build/run_s166, w60).
        public static float OneShade = 1f;
        public static float BlockSkip = 1f;                 // 1: the picture pass tells empty air block by block and goes over a block at a time (view.comp uBlocks); 0: blended, four cells a stride, as until 2026-11-30
        public static float EmptySkip = 5e-5f;              // the picture pass strides over air with under this optical depth to the smoke cell (view.comp uSkip): 0 = every step taken
        public static float BlastDust = 0.15f;              // g of dust shaken loose from each square metre of open ground under a blast (0 = none)
        // DustRings (p106, 2026-12-05): 1 = that dust laid ring by ring as the burst's wave reaches each, and lifted over 0.8 s
        // (Flight.DustRings); 0 = all of it in one step, as until now: a flat bright pancake 100 m across in one frame.
        // (1 the default since p119, 2026-12-05: session 195's crash showed the fireball's dome and no pancake in its first frames.)
        public static float DustRings = 1f;
        // A blast whose fireball has room in a window of half the cells, each of half the size, gets such a one (Flight.AssignWindows): 0 = never.
        public static float SmallBlast = 1f;
        // p169 (2026-12-06; Lab.Vapour, Flight.Vapour, brands.comp uBrCold): BlastVapour 1 = what a blast lets out that does
        // not burn there (oxidiser spilt, a burst tank's gas, fuel with no oxygen to burn in or more than the air burns, water)
        // is the simulated air's too, where a window holds it, one is coming for the blast's fire or dust, or one can be made
        // on the ground under it: cold air, in which the air's own water condenses, and fine drops. VapourOxCold: J taken from
        // the air by each kg of oxidiser spilt (liquid oxygen boils at 213 kJ/kg and takes some 185 more warming from 90 K);
        // VapourGasCold: by each kg of gas let out (its expansion out of a tank of some 200 bar); VapourMist: the share of the
        // liquid that does not burn that hangs as fine drops. Laid over VapourPour seconds as VapourPuffs puffs a frame in a
        // ball growing to the particles' reach (a dome on the ground, as wide again by the cube root of two), no cell made more
        // than VapourColdest K colder than its air. 0 = none of it drawn where the simulated air takes the blast, as until
        // now; 2 = the particles' cold white cloud always (a control: over the simulated air's fireball).
        public static float BlastVapour = 1f;
        public static float VapourOxCold = 4.0e5f, VapourGasCold = 1.0e5f, VapourMist = 0.3f;
        public static float VapourPour = 0.35f, VapourPuffs = 4f, VapourColdest = 60f;
        // p169e (2026-12-07; Lab.Sea, Flight.Spout, Window.LaySpout, react.comp uDropFall, Air.Foam): SeaAir 1 = a blast in the sea
        // or at its surface throws its water up in the simulated air, where the particles drew it until now (the owner, of
        // session 277's sw1: "the old volumetric explosions' smoke ... not our new stuff"): its fine spray, SeaWater kg for
        // each kg of TNT that went off (a kg of fuel as a tenth of one: the fine part of its spray, the drops that whiten it,
        // the water itself far more); SeaDome of it in the dome over the blast, SeaFall in the surge where the column's water
        // lands, the rest up its column, whose air at its front goes at SeaJetSpeed of its water's front's speed until
        // SeaJetTime of the time its water takes to its top (a side jet's at SeaJetSpeed of the speed its water is thrown at,
        // slowing to nothing by then), SeaColumnWidth of the splash's reach in radius at the sea and widening
        // SeaJetFlare a metre; under the water an explosive's gas, which comes up the column grey with its smoke, SeaSoot kg
        // of soot for each kg of TNT and SeaGasHeat K a second while it is driven; the air the falling water drags down,
        // SeaSurge times a third of the speed it falls back at, which runs out along the sea as the base surge; the spray
        // over SeaDropHang g/kg falling back as rain from SeaRainFrom of the time the tallest jet's water takes to its top
        // (SeaDropFall, g/kg times seconds, as dust falls); and a disc of foam on the water, SeaFoam how white. The particles
        // then draw only its jets' streaks (SiteBlasts.Splash), the same jets. And a blast's window over the sea stands on
        // the sea's surface, not on the sea bed its rays reach through the water (Flight.OnSea, Window.ScanGround). 0 = the
        // particles' splash, and the windows over the sea, as until now.
        public static float SeaAir = 1f;
        // p201 (2026-12-14; Lab.Blast): BatteryAir 1 = a battery's or a probe core's flash (Plan.What's tint 3) is the simulated
        // air's as any blast's, its fire, smoke and dust, the particles drawing only its sparks and pieces (the owner, watching
        // session 391's runway crashes: "remnants of the old smoke, like the gray bit"); 0 = the particles' whole blast, as until now.
        public static float BatteryAir = 1f;
        // p201b (2026-12-14; Lab.Blast, Window's blast source): BatteryWhite 1 = a battery's flash's smoke is a white haze with its
        // little soot, laid as a solid motor's (its electrolyte vents and condenses white); 0 = all soot, as a liquid blast's: a
        // thin dark grey column (ksp/build/run_s393, k1, Between: that share of it white).
        public static float BatteryWhite = 1f;
        public static float SeaWater = 0.5f, SeaDome = 0.25f, SeaFall = 0.3f, SeaJetSpeed = 0.8f, SeaJetTime = 1f, SeaJetFlare = 0.1f;
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeaDropHang 0.005 (was 0.25), SeaDropFall 0.05 (was 3); METHOD.md p172)
        public static float SeaSoot = 0.0002f, SeaGasHeat = 0f, SeaSurge = 2.5f, SeaDropFall = 0.05f, SeaDropHang = 0.005f, SeaRainFrom = 0.8f, SeaFoam = 0f;
        // (p169e, second round) SeaWaterCell: in cells coarser than that (m) the fine water is laid thinner in proportion (a
        // cell's optical depth at the same load grows with it, and past some ten the march draws dark specks); SeaSootTime:
        // the explosive's soot laid over that share of the column's time, by a source of its own in the column's cone,
        // SeaSootPatch its noise (patches, not a grey through); SeaSurgeHigh: the base surge's disc as deep as that share of
        // the tallest jet's height. Session 283 (tb1, tb2, tb3), the second round: one column, SeaWater 0.5, SeaSoot 0.0008
        // laid with the water, driven at 0.6 of the throw slowing to nothing by 0.6 of its time, 0.45 of the reach wide
        // widening 0.08, the surge disc 2 cells deep, SeaDropHang 0.5: the drops rained out (65 kg of 125 at 4 s after the
        // blast, 17 at 8) and no blocks (1.08 to 1.20), but the column dark grey to nearly black from the side, a chimney
        // with straight sides half as high as its water standing 11 s, and at 4.5 t in 4 m cells dark-specked.
        public static float SeaWaterCell = 2f, SeaSootTime = 0.5f, SeaSootPatch = 1.5f, SeaSurgeHigh = 0.06f;      // (0.12 until session 296: below)
        // (p169e) The column up the middle, SeaColumnWidth of the reach in radius at the sea; and SeaSideJets of the tallest of
        // the other jets laid as cones of their own, SeaJetWidth of the reach in radius (0: their streaks the particles' alone).
        // Session 282 (ta1, ta2), first flown: SeaWater 3, SeaSoot 0.006, SeaDropFall 300 and SeaDropHang 4 from the first
        // moment, the two tallest middle jets and the two tallest of the rest as cones (radius 0.3 and 0.15 of the reach,
        // widening 0.05): dark grey tubes standing out of the sea, black-speckled (drops to 340 g/kg and soot to 1.3 g/kg in a
        // 2 m cell: tens to a hundred of optical depth in one cell), the side ones as straight tubes at 25 to 56 degrees,
        // standing on for 14 s; the drops never fell out (SeaRain was not set: the blast's place lies on its window's floor).
        public static float SeaColumnWidth = 0.6f, SeaSideJets = 0f, SeaJetWidth = 0.15f;
        // (p169e, fourth round) SeaWet: the spray too coarse to hang, drawn by the particles and not laid in the air, wets the
        // air of the dome, the column, the fall and the surge towards its saturation, that share a second, cooling it by
        // the water dried into it (react.comp: an adding source's vapour); 0 = not, as in session 284 (tc1, the third round:
        // the column 0.6 of the reach wide driven at 0.8 of its water's front, SeaSoot 0.0002 in patches of its own, the
        // surge 0.12 of the height deep, SeaDropHang 0.25), where the column's dry air dried the mist laid in it: 22 kg of
        // its 125 in the air at 4 s, 2 at 16, the column's top a light puff 100 m up drifting off with nothing under it.
        public static float SeaWet = 4f;
        // (p169e) The fall: from SeaFallFrom of the time the tallest jet's water takes to its top, its cone up to SeaFallHigh of
        // that jet's height; SeaCurtain of its water laid in that cone as it comes down (the rain drawn white), the rest at its
        // foot as wide as it, carried out along the sea by the surge's disc, SeaSurgeWide of the reach in radius (0 = all of
        // it laid in the disc, 1.2 of the reach, as in session 285, where it stood as a white drum with straight sides).
        // (Its cone up to 0.85 of the height and driven at SeaSurge 1.5, session 285's td1, it stopped the column under the top
        // while its top went on up, 18 m/s at 8 s after the blast: the top drifted off as a cloud of its own with nothing
        // under it at 8 to 10 s, and drew a thin stem up off the surge after it from 11 s, up to 120 m at 14 s; at
        // SeaSurge 2.5, td1s, the top 94 m up at 14 s and narrower.)
        public static float SeaFallFrom = 0.9f, SeaFallHigh = 1.1f, SeaCurtain = 0.4f, SeaSurgeWide = 2f;
        // (p169e, sixth round) SeaFallDrop 1: the fall's cone's top comes down with the tallest jet's water once past its top, so
        // that the column clears from the top down as its water leaves it; 0 = up to SeaFallHigh of the height till the end of
        // the fall, as in session 286.
        public static float SeaFallDrop = 1f;
        // (p169e, seventh round) SeaFountain 1: the column as the fountain its water is, from the blast to twice T (the time the
        // tallest jet's water takes to its top): thrown at every speed up to the fastest, its water stands at time t from the sea
        // to its front, High (2 u - u^2) with u = t / T, and at height z goes at z / t - g t / 2, fastest at the front and already
        // falling back at the sea; the air in the column set going so, SeaJetSpeed of it (emit.glsl uEmFan.y, Emitter.Grad), and
        // the column's water, all but the dome's and the surge's foot's, laid in it the faster the sooner, (2 - u) / 2T of it a
        // second, the same to every kilogram of air it holds as it stretches. It takes the place of the column's push (the air
        // at its front at SeaJetSpeed of its water's, faster below, as the cone narrows) and of the fall's cone. 0 = those, as in
        // session 288, where the air driven up the column went on up as a cloud of its own once the push stopped at T, and the
        // fall's cone under it, its rain some 0.1 g/kg, too thin to see, did not bring it down: the column's top floated off
        // with nothing under it at 6 to 8 s after the blast, and stood on as a stem of mist over the surge at 11 to 14 s.
        // SeaFoamFrom: the foam on the sea white by that share of T (and 0.2 s more): the shock whitens the water over the
        // blast at once (the Navy's film of USS Jackson: a flat white disc by half a second after). 1 = by T, as in session 288;
        // 0.05 since session 292 (0.15: white by 0.9 s after a 250 kg blast, where the Jackson's is white by 0.5 s).
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeaSprayLobe 3 (was 1.5); METHOD.md p172)
        public static float SeaFountain = 1f, SeaFoamFrom = 0.05f;
        // (p169e, eighth round) SeaSpray 1: the coarse spray set where its drops are (react.comp sprayIn, Window.SetSpray), and
        // not laid in the air: thrown from the blast at every speed up to its lobe's each way, the drops go on as thrown and
        // fall as anything thrown does. In session 289 the fountain's water, laid in its air, went where its air went, and the
        // air of a cone stretched along it comes in from the sides (incompressible): the column was a pole a third as wide as
        // its cone by its top, where the Navy's are broad masses. The column's lobe SeaSprayLobe narrow (the cosine off its
        // middle jets' way to that power), the dome's SeaSprayDome as fast and wide; jets SeaSprayJets short of the most between
        // them, SeaSprayJetFreq across a radian; the air keeps SeaSprayMist g/kg of its own in it (the mist it leaves); no load
        // over SeaSprayMost g/kg. 0 = the seventh round's, the fountain's water laid in its air.
        // SeaFoamQueue: the foam's place in the drawing order. At 3000, with the sea's other see-through things, it was not
        // seen at all (session 289); 2465 draws it as the burn marks are, straight after the solid ground and the sea, under
        // the air's shadow (2470) and the smoke.
        // (p169e, eighth round, second part, after session 290) SeaSprayDrag: the air holds the spray back as a drag growing
        // with its speed would, its time SeaSprayDrag of T: thrown faster to the same top, it is there sooner and comes down
        // slower, at g times that time at most, and stands as long as the Navy's columns do (0 = none: thrown so, session 290's
        // th1, its water was back in the sea four seconds after its top, half the column and all the dome 4 s after the blast,
        // and what was left of it a faint grey ghost with the far shore seen through it by 6 s). SeaSprayFast: more of its
        // water thrown fast than slow, as that power of its speed, so that the column is as thick at its top as at its foot
        // (0 = as much at every speed, whose load falls as the square of the way out: a dark grey ball at its foot, its top
        // thin). SeaSprayJets 0.4 and SeaSprayMost 3 since then (0.2 and 6: at 4.5 t a smooth egg, and at 250 kg its foot a
        // dark grey ball half a second after). SeaStreaks 0 since then: the particles' streaks were the grain of its first
        // seconds, 0.68% at 0.5 s after the blast against 0.23% without them.
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeaSprayMost 12 (was 3); METHOD.md p172)
        public static float SeaSpray = 1f, SeaSprayLobe = 3f, SeaSprayDome = 0.35f, SeaSprayJets = 0.35f, SeaSprayJetFreq = 5f,
                            SeaSprayMist = 0.1f, SeaSprayMost = 12f, SeaFoamQueue = 2465f, SeaFoamSay = 0f,      // (SeaFoamSay 1: the foam says how it is drawn, a test's)
                            SeaStreaks = 0f,        // (with SeaSpray, that share of the particles' streaks along its jets: 0 none)
                            SeaSprayDrag = 0.3f, SeaSprayFast = 1f;
        // (p169e, eighth round, third part, after session 291) SeaJetsOne 1: its jets one by one (react.comp sprayJets): a
        // lattice of SeaSprayJetFreq cells to the radian over the ways, a jet at a random way in each, of a random speed from
        // SeaJetLeast of the most, and one more straight up the middle, the fastest; each SeaJetWide of a cell wide, the gaps
        // between them SeaSprayJets short (up the middle SeaJetMiddle of that). 0 = noise of the way, as in session 291, whose
        // gaps were as wide as its jets and near the middle a third as deep: a smooth grey egg 40 m across all the way up, where
        // the Navy's are a fan of ragged jets, the tallest up the middle. The lobe SeaSprayLobe 3 since then, and the jets
        // SeaSprayJets 0.5, SeaSprayJetFreq 5 (6, 0.4 and 12 in session 291: the Jackson's outer jets lean out some 40 degrees
        // with four tenths of the tallest's reach, where the cosine to the sixth leaves a fifth).
        public static float SeaJetsOne = 1f, SeaJetWide = 0.6f, SeaJetLeast = 0.55f, SeaJetMiddle = 0.6f;
        // (after session 292) SeaSprayMore: the coarse spray that many times the fine water (SeaWater); 1 = as much, as until
        // session 292, whose jets' upper halves were thin enough to see the far shore through (an optical depth of some two
        // across a jet 5 m thick at 60 m up). SeaSprayJets 0.6 since then (0.5 in tj1: a crown round a body; 0.65, tj1d,
        // a fan of separate jets as the Jackson's at 2.5 s after its blast, thinner). SeaSprayJets 0.35 since session 298 (0.6:
        // jets one or two cells wide with gaps between, each drawn as a smooth soft petal: the march's lumps carve only a dense
        // body's face, one with smoke a few cells in behind it, and left them as veils, smooth; the Jackson's column is a dense
        // mass of small billows, its jets at the top).
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeaSprayMore 48 (was 2); METHOD.md p172)
        public static float SeaSprayMore = 48f;
        // SeaFoamFade: the foam sheet's _InvFade (its soft particles' fade); SeaFoamShader, a test's: another shader for it (0 none);
        // SeaFoamHigh: how far over the sea it lies, m. The sheet (Air.Foam) was never seen, sessions 289 to 294: at 2465, 2501
        // and 3001 in the drawing order, 5 cm, 1 m and 10 m over the sea, with the legacy particle shader, the game's own and its
        // unlit see-through one, the game's soft particles off (its own readout) and a camera seeing it 222 m off; the cause is
        // not found. So SeaFoam 0 since session 295, and the shock's white disc laid in the air instead (SeaSpall, below).
        public static float SeaFoamFade = 50f, SeaFoamShader = 0f, SeaFoamHigh = 0.05f;
        // SeaLeanMost: the column leans no more than that many degrees off up (Window.Upright; 90 = as its middle jets do, as in
        // session 291, where at the surface it leant some 20 degrees).
        public static float SeaLeanMost = 10f;
        // (p169e, after session 294) SeaSpall: the shock's white disc on the sea (react.comp uSpall, Window.SetSpray): the shock
        // reaches the surface over the charge at once, wider than the column will be, and throws its water off a little way as
        // spray that comes down as foam; in the Navy's film of USS Jackson's shock trial a flat white disc wider than the ship is
        // long half a second after, the column rising out of its middle. Laid as that load (g/kg) in the layer of cells on the
        // sea, SeaSpallWide of its reach out, white by 0.15 s, till SeaSpallTill of the time its tallest jet's water takes to its
        // top (thinning over the last four tenths of that), when its base surge's layer takes over (SeaFallFrom). 0 = none.
        // (after session 296, whose filmed flights ran at the game's speed: at 20 frames a second the air had gone at two
        // thirds of it in every filmed sea flight since session 282, Tune.FrameStep) SeaSpall 4 (2 in session 295: an optical
        // depth of some 2 in its one cell, the sea showing through it, beige), SeaSprayLobe 1.5 (the cosine to that power: its
        // jets at 45 degrees thrown at 0.59 of the tallest's speed, at 60 degrees 0.35; 3 until then, a crown a third as wide as
        // tall at 4.5 t where the Jackson's is a mass as wide as tall, tn2 against tn9), SeaSurgeHigh 0.06 (0.12: at 4.5 t a
        // raised ring of surge 11 s after the blast where the Jackson's is low and flat, tn8). SeaGround 1: a window standing
        // on the sea takes the sea's colour for its light from below (Window.AtSea), not grass's; 0 = grass's, as until then.
        // SeaSpall 1 since session 298, with the foam on the sea (SeaFoamLit, below): at 4 the layer in the air hid it, lit a
        // cell's depth into itself, dull.
        public static float SeaSpall = 1f, SeaSpallWide = 1.6f, SeaSpallTill = 0.9f, SeaGround = 1f;
        // (p169e, ninth round, after session 297) SeaSprayGrey: the explosive's gas and soot through the coarse spray up its column,
        // that many g of soot in each g of its drops (react.comp uSprayGrey.x), over the base surge's layer (the surge is white);
        // 0 = none, as until session 297, whose column was a bunch of smooth, soft, evenly lit white petals where the Navy's
        // film of USS Jackson's shock trial shows a dense mass, charcoal grey in its core and on its shaded side, light grey
        // only where the sun is on it: drops that are all water scatter all the light they take, and a body of them lights
        // itself through. (Of soot, 9.5 m2/g and an albedo of 0.22, and the drops' 0.35 m2/g: 0.001 g a g leaves the column an
        // albedo of 0.98, 0.0025 of 0.95.) SeaSootWash: the share of a cell's soot its drops take with them as they fall out of
        // the air (react.comp, the rain), the share they fall by; 0 = none, the soot hanging on as a grey ghost of the column
        // once its water is gone. SeaSprayTip: its column's jets thinning out over that share of their reach at their tips,
        // wisps (0 = over a cell and a half, as until then: smooth points).
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeaSprayGrey 0.002 (was 0.001); METHOD.md p172)
        public static float SeaSprayGrey = 0.002f, SeaSootWash = 0.8f, SeaSprayTip = 0.2f;
        // (p169e, ninth round, after session 299) SeaSprayBillow: billows on the coarse spray's face (react.comp sprayIn,
        // uSprayBillow), each that share of its tallest jets' reach across, so that they grow with the column, thrown out with
        // its water; standing out of the face up to SeaBillowOut of their size where a field of rounded caps peaks and going in
        // at the creases between them; never finer than SeaBillowLeast smoke cells (finer, the grid draws them as grain). 0 =
        // none, as until session 299. The Navy's film of USS Jackson's shock trial shows its column a cauliflower of billows
        // some ten to twenty metres each; ours was a bunch of smooth petals: the march's lumps (detail.glsl) are finer than a
        // cell and a half and carve the spray only where it is some four optical depths a cell (session 299's ts2 and ts3,
        // SeaSprayMore 48 and SeaSprayMost 12), and a face's shape over several cells is the air's own. SeaSprayRim: the spray's
        // rim no sharper than that share of the reach (0.08 until then, 16 m of a 200 m column, as deep as a billow).
        // SeaSprayTipTop: the jets' thinning tips (SeaSprayTip) only on the ways within that cosine of the middle's way (0 =
        // every way, as in session 298, where that fifth of the reach was a soft, see-through skin over the whole column).
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeaSprayBillow 0.08 (was 0), SeaSprayRim 0.02 (was 0.08), SeaSprayTipTop 0.8 (was 0); METHOD.md p172)
        public static float SeaSprayBillow = 0.08f, SeaBillowOut = 1f, SeaBillowLeast = 3f, SeaSprayRim = 0.02f, SeaSprayTipTop = 0.8f;
        // (p169e, ninth round, after session 300) SeaSpread: the column's ways spread out from its middle's as it ages, up to that
        // many degrees (react.comp sprayIn, uSpraySpread; Window.SetSpray), as the power SeaSpreadPow of its age over the time its
        // tallest jets' water takes to their top; the gaps between its jets filling as they spread, its load laid over the wider
        // lobe (the same mass). 0 = none, as until session 300. The Navy's film of USS Jackson's shock trial shows a narrow spike
        // of jets 2 s after the blast, a column half as wide as tall at 3.5 s, and a mass as wide as tall by 6 s; a lobe thrown
        // once keeps its shape as it grows (the cosine to the 1.5 a bush as wide as tall from the first, sessions 297 to 300; to
        // the cube a pole a third as wide as tall to the end, session 296's tn2). The drops are dragged sideways by the air
        // they set going and by each other's wakes, the more the further they have gone and the slower they go.
        // SeaSpreadTip (since session 303): the spread only out along the jets, as that power of a drop's share of the tallest
        // jets' reach (0 = every drop alike, session 301's). Spread alike, the column was a ball as wide as tall by 3 s and a
        // drum filling its window by 6 s (tv3); the Jackson's is a narrow foot under a widening head, a V.
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeaSpread 25 (was 0), SeaSpreadTip 1 (was 0); METHOD.md p172)
        public static float SeaSpread = 25f, SeaSpreadPow = 2f, SeaSpreadTip = 1f;
        // (p172g, 2026-12-07) SeaCarry: the falling spray carries its air down with it (forces.comp, spray.glsl), wherever its
        // lobe is falling faster than its air, towards its drops' speed at SeaCarry a second where its load is the most a cell
        // of the blast's own window holds, less where less. Without it (0) its air went down only in the column's fountain, a
        // cone some 30 to 55 m round under a 4,500 kg blast, where the spray had spread 140 m out: the air under the rest sank
        // at under 1.1 m/s as its drops fell at some 20, and the mist it left stood on as a see-through drum to the end
        // (session 311).
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeaCarry 4 (was 0); METHOD.md p172)
        public static float SeaCarry = 4f;
        // (p172, 2026-12-07) SeaSpreadFill: how fast the gaps between its jets fill as they spread (Window.SetSpray, the fill
        // react.comp sprayIn divides the gaps by, uSpraySpread.w, and the load's room for them), as a share of the jets' width
        // over the lattice's (1, as since session 301). Filled, every way within the spread of the middle reaches the tallest
        // jets' height: at 25 degrees the gaps at its head went from 0.35 to 0.075 of the reach, its head a smooth cap as wide
        // as the column is tall and flat across, and the column a drum (session 305's vx2: a box from 8 s, its flat top at
        // its window's lid, where the Navy's column is a ragged plume of jets of every height to the end). 0: the gaps stay
        // as thrown, each jet reaching its own height as it spreads.
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeaSpreadFill 0 (was 1); METHOD.md p172)
        public static float SeaSpreadFill = 0f;
        // (p169e, ninth round, after session 301) SeaWindowTall: the reach the window made for a big blast at sea is asked for,
        // as a share of its column's height (Flight.Spout, BigAt: the window 5.2 times that high, its cells rounded up to half
        // metres): 0.163, the window 0.85 of the column's height, its outer window carrying on what climbs out of its top. But
        // the outer window's cells are twice as coarse and held the spray half as thick to the metre (SeaThinOwn, below), and
        // its head widening near its top was cut flat at the window's lid (session 301's tv3, 224 or 256 m over a column of
        // 250 to 290 m).
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeaWindowTall 0.21 (was 0.163); METHOD.md p172)
        public static float SeaWindowTall = 0.21f;
        // (p170, 2026-12-07, after session 303) SeaThinOwn 1: the spray's load (Window.SetSpray) thinned by the cells of the
        // window that owns the blast in every window that holds it, so that it is as thick to the metre in an outer window as
        // in the blast's own, and held under the most a cell (SeaSprayMost) by each window's own cells. 0 = as until then: each
        // window thinned it by its own cells, an outer window of cells twice as coarse held half as much to the metre, and the
        // picture stepped where it handed over (session 303's tw2: at the lid 0.14 of the smoke carried on, 0.3 to 0.4 at the
        // walls, ksp/build/edge_watch.py).
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeaThinOwn 1 (was 0); METHOD.md p172)
        public static float SeaThinOwn = 1f;
        // (p169e, ninth round, after session 300) SeaFoamGround: the foam on the sea (SeaFoamLit) whitening the ground a window
        // standing on the sea lights its smoke from below with (Flight.SeaFoamGround, Window.PrepareLight), that share of the
        // way from the sea's dark blue-green to the foam's white over the share of the window's floor the disc covers. 0 = the
        // sea's alone, as until session 300, where a dense column's foot was black over a white disc (tu5).
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeaFoamGround 1 (was 0); METHOD.md p172)
        public static float SeaFoamGround = 1f;
        // (p169e, ninth round) SeaFoamLit: the white foam a blast at sea leaves on the water, drawn on the sea's face by the
        // march (view.comp uFoam*, View.cs, Flight.SeaFoamOn): the shock whitens the sea over the charge at once, and in the
        // Jackson's film the disc of white sea, some two of the column's widths across, is the brightest thing in the picture
        // and still there under the column at its fullest. Laid in the air (SeaSpall) it was a cell thick and lit a cell's depth
        // into itself, a dull beige, and gone with its drops by the time the column stood (session 297). SeaFoamWide of the
        // splash's reach out (three tenths narrower at first, as wide by half a second), as white as SeaFoamWhite at first and
        // SeaFoamAged once some SeaFoamAging s old; in patches SeaFoamPatch m across, SeaFoamGaps of it between them at first
        // and SeaFoamGapsAged once aged; gone by the time its spray has all rained out (Spout.Rains). 0 = none.
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeaFoamWide 4 (was 2.2); METHOD.md p172)
        public static float SeaFoamLit = 1f, SeaFoamWide = 4f, SeaFoamWhite = 0.8f, SeaFoamAged = 0.5f, SeaFoamAging = 20f,
                            SeaFoamPatch = 12f, SeaFoamGaps = 0.85f, SeaFoamGapsAged = 0.35f;
        // (p173, 2026-12-07) SeaParts 1: a blast at sea's water flown as parcels of drops (SprayParts.cs, sprayparts.comp),
        // thrown by the charge at its depth, pulled down by gravity, held back by the air and dragging it (forces.comp), broken
        // up and stripped of mist (react.comp lays it in the air), and lost to the sea where they come down: nothing set in the
        // air after the throw. 0 = the shape set every step (SeaSpray, spray.glsl), whose drops all fell alike: once past their
        // top the whole spray came down as one body, a rigid slow fall, and every blast was the same shape grown or shrunk.
        // SeaPartsRows rows of 512 parcels. The throw (SprayParts.Make):
        //  the shock's spall, the sea over the charge thrown at twice the shock's particle speed across it (Cole's figures),
        //  SeaPartsSpallSpeed of it and SeaPartsSpallShare of the layer's water going on as spray, as far out as it lifts the sea
        //  faster than SeaPartsSpallLeast m/s;
        //  the bubble's vent where the charge lies less deep than its bubble grows (3.38 (W / head)^1/3 m, the depth taken as no
        //  less than a quarter of that): each point of the sea over it (SeaPartsVentWide of the bubble's width there across)
        //  thrown when the bubble's wall reaches it, at SeaPartsVentSpeed of that wall's speed (Rayleigh's, from the bubble's
        //  size), its way up doubled by the free surface and SeaPartsLean of its way out kept (p173c: session 317 threw it along
        //  the line from the charge, most of it sideways and low), no faster than SeaPartsVentMost, besides by the cosine off up
        //  to the power SeaPartsCos, its times scattered by SeaPartsLate of the vent's, its ways by SeaPartsScatter radians, in
        //  jets (SeaPartsJetFreq to the radian, SeaPartsJetLeast to 1 of the fastest, SeaPartsJetWide of a lattice
        //  cell across, SeaPartsGaps short between them); SeaPartsMass of the water over the bubble (the vent's width round, the
        //  depth deep), carried by SeaPartsShare of the parcels.
        // Its drops: the spall's spray SeaPartsSpallDrop m across, the vent's sheets SeaPartsVentDrop, spread SeaPartsDropSpread
        // (log), none falling held together over SeaPartsDropMost; broken up where the air's going past them makes a Weber number
        // over SeaPartsWeber, in SeaPartsBreakTime d / v (rho_w / rho_a)^1/2, SeaPartsShed of what breaks off mist; mist under
        // SeaPartsMist m across; SeaPartsSplash of the water coming down faster than SeaPartsSplashFrom m/s splashes up as mist.
        // SeaPartsCouple 1: the air takes the drops' drag (forces.comp) and SeaPartsFeel 1: a parcel feels its cell's air as the
        // drops there pull it this step (both, or the column's air is left behind and its drops stopped by still air). The
        // parcels fly with the finest window's steps (what they lose the air gains: flown between them, session 317's column
        // gave its momentum to an air that never took it); where that window has not stepped for SeaPartsWait s, on their own.
        // SeaPartsOptic times the light a drop's face stops (an extinction efficiency of 2), no more than SeaPartsDepthMost of
        // optical depth a smoke cell; SeaPartsSmooth 1: laid over the cells next to each too (spraysmooth.comp), their pull and
        // push on the air too only with SeaPartsSmoothPull 1 (p173d: smoothed, the column could not carry its own air, and the
        // 4,500 kg column rose no higher than the 250 kg one; SeaPartsVentMost was 90 till then); flown in steps
        // of no more than SeaPartsStep s, for SeaPartsLife s at the most.
        // (p174b, 2026-12-07) On by default: sessions 320 and 321 stood the columns as high as the charge makes them (50, 250
        // and 4,500 kg 137, 219 and 514 m) with no band falling whole, and an axisymmetric boundary-integral model of the bubble
        // under the sea (ksp/build/bubble_bem.py) bears out the deeper charges' lower columns (METHOD.md "*Round 9y*").
        // (2026-12-19, session 533) SeaPartsJetFreq 8, SeaPartsJetLeast 0.7, SeaPartsGaps 0.75 (were 5, 0.55, 0.5): 100 kg a
        // metre down rose as one soft lump, its jets merged; now a crown of separate jets with the sky between them, as the
        // photographs' (ksp/build/jet_map.py: a jet's share of the ways goes with its width in cells, not with their count,
        // and wide ones merge, so more of them at the same width and deeper gaps: 44% of the water thrown tall against 47%).
        // (2026-12-19, sessions 553 and 554) SeaPartsSmooth 0 (was 1): smoothed, the jets were one soft egg at first and a fog
        // by 6 s; laid as they are, the egg has the photographs' spikes and the plume its separate jets and clumps, steady in
        // motion (frame to frame change x1.5, all of it smooth: the change of that change over it 1.0 against 1.25, no more
        // sparkle), the drops' eddies (SeaPartsTurb) having filled the thin edges the smoothing was for. A land blast's earth,
        // drawn as clods, alike either way (these volumes light it only); a smoothing pass and two volumes fewer.
        public static float SeaParts = 1f, SeaPartsRows = 64f;
        public static float SeaPartsSpallSpeed = 0.5f, SeaPartsSpallShare = 0.1f, SeaPartsSpallLeast = 3f;
        public static float SeaPartsVentWide = 1f, SeaPartsVentSpeed = 1f, SeaPartsVentMost = 200f, SeaPartsCos = 0f, SeaPartsLate = 0.1f,
                            SeaPartsLean = 1f,
                            SeaPartsScatter = 0.08f, SeaPartsJetFreq = 8f, SeaPartsJetLeast = 0.7f, SeaPartsJetWide = 0.6f, SeaPartsGaps = 0.75f,
                            SeaPartsMass = 1f, SeaPartsShare = 0.75f;
        // (p173b: the vent's sheets 0.1 m, was 0.02: lumps and ligaments of the cap, which the air strips in their own time)
        public static float SeaPartsSpallDrop = 0.002f, SeaPartsVentDrop = 0.1f, SeaPartsDropSpread = 0.5f, SeaPartsDropMost = 0.006f,
                            SeaPartsWeber = 12f, SeaPartsBreakTime = 5f, SeaPartsShed = 0.0002f, SeaPartsMist = 0.00004f,
                            SeaPartsSplash = 0.0005f, SeaPartsSplashFrom = 5f;
        public static float SeaPartsCouple = 1f, SeaPartsFeel = 1f, SeaPartsOptic = 1f, SeaPartsDepthMost = 8f, SeaPartsSmooth = 0f,
                            SeaPartsSmoothPull = 0f,
                            SeaPartsStep = 0.0167f, SeaPartsLife = 90f, SeaPartsWait = 0.25f;
        // (p241, 2026-12-19) SeaPartsSpread: a parcel of a blast at sea's drops stands for thousands of drops of many sizes,
        // which the air slows each its own way (its drag slows a drop as v^2 / d, the small ones soonest) and the air's
        // eddies smaller than a cell scatter, so that they part as they fly; its light-stopping is laid at
        // SeaPartsSpreadPoints points about it, a normal's
        // deviation each way of SeaPartsSpread m/s for the time since the blast, at most SeaPartsSpreadMost m, the last where
        // it is, a point under the sea laid as far over it (spraysplat.hlsl); its pull and push on the air, its water and
        // its mist where it is alone (a kernel that grows with the parcel's age, as particle models of the air's
        // pollutants estimate their concentrations: de Haan, Atmospheric Environment 33, 1999). 0: where it is, as
        // until now: a jet's parcels coming to the top of their way together drew it as a round white ball, hung over the
        // spray for seconds, its shadow a dark round hole in the foam (session 544's s1). Left at 0: at 2 to 4 m/s it took
        // the balls off but made the jets one fog (session 546); SeaPartsTurb parts the parcels themselves.
        public static float SeaPartsSpread = 0f, SeaPartsSpreadMost = 10f, SeaPartsSpreadPoints = 8f;
        // (p242, 2026-12-19) SeaPartsTurb: the eddies of a blast at sea's air smaller than the windows' cells, which they do
        // not hold: each parcel feels its air off by a normal turn of SeaPartsTurb of that air's speed (its dense cloud's
        // own, its own share of the cloud taken as still) past the wind outside (a jet's turbulence some quarter of its
        // speed), the same for an eddy's life, SeaPartsTurbLife of the time since the blast (a jet's eddies grow as it goes)
        // and no less than SeaPartsTurbLeast s: a discrete random walk (Gosman and Ioannides, 1983), its drops following as
        // their drag lets them (sprayparts.comp; sized by its own way too, a lone parcel of fine drops, feeling its own way
        // as its cloud's, drove itself to 139 m/s, session 547). 0: none, as before: the drops of one jet, each feeling
        // its dense cloud's own air (p173e), came to one speed (session 544's s1: thrown at 51 to 78 m/s, 9 to 13 two
        // seconds on), and to the top of their way together within 2.4 m across: a round white ball where a turbulent
        // jet's half width grows a tenth of the way it goes. 0.25 since session 550: the balls gone at 100 and 1,000 kg,
        // the jets' tops frayed, the column's bulk some 12% lower (the 99th hundredth of its water's heights) and its
        // highest spray as high, the fastest parcels as fast as without (0.4 made one bush of the jets).
        public static float SeaPartsTurb = 0.25f, SeaPartsTurbLife = 0.3f, SeaPartsTurbLeast = 0.05f;
        // (p173e, 2026-12-07) SeaPartsSheet: the vent's sheets as thick as that share of the water over the bubble (DepthThrow;
        // 0: SeaPartsVentDrop m, as till then). The Navy's plumes stand as high as the cube root of the charge (NSWC TR 76-116
        // Table 14: 29.7 to 38.6 W^1/3 m for a charge less deep than 1.5 W^1/4 m), the throw's speeds have no size in them
        // (Rayleigh's), and what holds the water up against the air is how big its sheets are, so they grow with the blast:
        // an eighth stands 250 kg 1 m down 217 m high in ksp/build/sea_drops_model.py (the table 199), 50 kg 0.5 m down 137 m
        // (114) and 4,500 kg 1 m down 518 m (506); 0.1 m sheets stood both near 85 m. SeaPartsShield 1: a dense spray shields
        // its own drops (sprayparts.comp: a drop inside feels mostly the air its cloud drags along), looked for over up to
        // SeaPartsShieldSteps cells ahead. SeaPartsBirth 1: each of the vent's parcels thrown when the bubble's wall reaches
        // it (till then at a time by chance through the vent's whole time, the middle's fastest water along with the rest).
        public static float SeaPartsSheet = 0.125f, SeaPartsShield = 1f, SeaPartsShieldSteps = 8f, SeaPartsBirth = 1f;
        // (p173) SeaPartsCheck 1: the parcels read back a dozen times a flight and told in the log (SprayParts.Check): how many fly,
        // how high and wide, their drops, and each window's share of their water and where its middle is against theirs (Slow).
        public static float SeaPartsCheck = 0f;
        // 1 = a window just made (a blast's, a small one, a dust one) and its outer windows take over what every window of
        // another frame that each meets holds there, the coarsest first, so the finest has the last word: what the picture
        // showed there before (p95, Flight.TakeOthers). 0 = a blast's window the finer windows it replaces alone, a small
        // or dust window the finest window over its place alone, as until 2026-12-04: a blast made in another blast's cloud
        // showed a box of clear air in it (session 176's Duna drop from 29 s: a straight cut on the dune).
        public static float NestInherit = 1f;
        // 1: a blast's window (and a small one) stands on the lowest ground under it, as a rocket's standing window does;
        // 0: on the blast's own ground, with whatever lies lower under its floor. It was 0 from 2026-11-24, when on a floor
        // of solid cells a ground fire burnt 600 K cooler (ksp/build/run_s52 to run_s54); SolidFill below mended that the
        // same day (run_s59) and this was not put back. 1 since 2026-12-02: a pad fire's smoke lay on a floor at the
        // height of the pad's mound, 5 to 10 m over the grass round it and, once the mound had fallen in the fire, over
        // the wreck too: a level underside in the air (the owner, of ksp/build/run_s126).
        public static float BlastSink = 1f;
        // 1: a rocket's outer window left by the windows a blast took over gives its smoke to the blast's own outer
        // window of the same cells over nearly the same place, and goes; 0: it lives on beside it, a second copy of the
        // same smoke stepped and lit every frame (ksp/build/run_s125, written 2026-12-02).
        public static float OrphanOuter = 1f;
        // OrphanAny (p112, 2026-12-05): 1 = with OrphanOuter, also any window on the ground of another frame left with
        // nothing inside it that a blast's windows meet and one of its outer windows holds whole (an earlier blast's
        // windows too fine to take it: run_s195 gwm_high, two 8 m windows over the same crash, a block with straight
        // edges where the picture went from one's copy to the other's); 0 = only those left by the windows it took.
        // (1 the default since p119, 2026-12-05, with OrphanSmoke: no block with straight edges in the crashes of sessions 196 and 197.)
        public static float OrphanAny = 1f;
        // OrphanSmoke (p112b, 2026-12-05): 1 = such a window is held whole by the blast's outer window where the box its
        // smoke lay in at the last look is (SmokeLight.BoundsLo/Hi, a coarse cell to spare), not the whole of its box
        // (run_s196 gso2_high: an 8 m window standing 8.2 m higher than the blast's was left by 0.2 m, and its copy of the
        // cloud was drawn over the blast's, a block with straight edges); 0 = the whole of its box, as until now.
        // (1 the default since p119, 2026-12-05: session 196's gso2_high and session 197's Duna crashes, no block.)
        public static float OrphanSmoke = 1f;
        // How far over the ground as it is a window's solid ground may stand, m (Window.ScanGround): a cell is solid where
        // the ground comes within this of its top. 1000 = rounded to the nearest cell, as until 2026-12-02.
        public static float GroundFloat = 0.5f;
        // (p163, 2026-12-06) GroundBatch 1: a window's look at its ground (Window.ScanGround) casts its rays as one batch on the
        // job system's threads (RaycastCommand), all the processor's cores; 0: one by one on the game's thread, as until now.
        // A crash on the pad, whose falling structures make the windows there look at their ground again every 0.6 s, took
        // 66 to 85 ms a look (session 264's ca1 and cf0, the slow ticks' "thumps": four windows, some 41,000 rays), and the
        // windows made at a launch's ignition 44 to 66 ms ("placed"). Under the test harness the first dozen looks are also
        // cast one by one and the two compared in the log ("ground scan of a ... window").
        public static float GroundBatch = 1f;
        // (p232, 2026-12-18) The ground in every window. Until now only windows of cells up to 8 m looked for their ground:
        // a coarser one (the outer windows round a launch's or a blast's, 16 m cells and up) had none and stood on a level
        // floor at the height of the ground where the smoke began, so that smoke carried out over lower land lay on that
        // floor in the air (the owner, 12-18: "smoke is always floating, it seems it takes whatever height it collides
        // with on the ground and sets that as its absolute lower limit"). GroundCoarse 1: every window on the ground looks
        // for its ground (0: only cells up to 8 m, as until now). A window of cells coarser than GroundRaysMost m takes the
        // terrain's own height (the body's PQS, read on a lattice of at most GroundLattice + 1 points a side and in straight
        // lines between them; buildings are left to the finer windows' rays), and a finer one takes it wherever its rays met
        // nothing (land whose colliders are not made). A window that lowers its floor to its lowest ground (the first
        // window of a launch, a blast's, and now every outer window round them) may lower it by GroundSinkShare of its
        // height, and by 24 m whatever that is (24 m alone until now), in steps of two cells from where it stood.
        public static float GroundCoarse = 1f, GroundRaysMost = 8f, GroundLattice = 16f, GroundSinkShare = 0.1f;
        // (p256, 2026-12-23) GroundKeep 1: a window looks at its ground again only where it can have changed (Window.ScanGround).
        // Moved up or down and not across (a launch's follower climbing with its rocket), its columns stand over the ground it
        // has: its solid cells are laid again from it, and no ray is cast. A building coming down over it (each stretch of it a
        // thump, Flight): the columns round it alone cast their rays again, as far round as its foot or its reach and two cells
        // more, each window once for all the stretches that asked it, and no more than GroundLooks windows in a frame. Until
        // now each stretch made every window there cast all its rays again every 0.6 s, all in one frame: 16 to 17 ms on the
        // processor in session 595's pad burst (the slow ticks' "thumps"), and every move of a launch's follower near the
        // ground cast them all. 0: as until now. GroundKeepCheck 1 (tests): each such look made whole as well, at once, and
        // the two compared in the log ("ground kept (p256)").
        public static float GroundKeep = 1f, GroundLooks = 1f, GroundKeepCheck = 0f;
        // ---- (0.14.4, session 612) a blast with no air round it, or next to none (Airless.cs)
        public static float Airless = 1f;              // 1: such a blast is the airless engine's; 0: the older particles', as until then (a control)
        public static float AirlessDug = 130f;         // kilograms of loose ground a megajoule throws up on the Mun (Shape: a 10 t craft at 100 m/s, 50 MJ, some four tonnes)
        public static float AirlessFire = 2.4e6f;      // the flash's own light, cd/m2: a propellant's fire at 2,900 K, half as bright as a glowing body so hot
        public static float FlameTurns = 0.9f;        // (session 615) how much of a tumbling engine's turning its flame goes along with (0: none, as until then: SiteExhaust.cs, Whirled)
        public static float AirlessFog = 0.8f;        // (session 615) the vapour's own cloud: its greatest speed against the coarser frost's, 160 m/s and more (0: none, all of it a heart and fingers as until then)
        public static float AirlessFront = 1f;         // (session 616) the dust the gas drives before it along the ground, against what Shape reckons (0: none)
        public static float GasSound = 1f;             // (session 616) 1: a blast where there is no air is heard as its gas sweeps past the camera (GasSound.cs); 0: the game's bang at the flash, as until then
        public static float AirlessLamp = 1f;          // how much of its light falls on the game's scene (a lamp of the game's; 0: none)
        public static float AirlessBlur = 0.3f;        // how far what flies together parts in speed all the same, m/s: its fingers' finest threads blur away by it
        public static float AirlessIris = 1.3f;        // how many stops the camera closes at the most for a white cloud that fills the view (0: not at all)
        public static float AirlessClear = 0.9f;       // from within the cloud: out to this share of the way to its middle what flies past is seen thinner (0: as it is)
        public static float AirlessPixels = 0.6f;      // the most pixels its picture has, millions
        public static float AirlessSteps = 16f;        // steps along a ray at the high level
        public static float AirlessComb = 6f;         // the grain of its picture combed out along the lines through its middle, over so many pixels to either side (aircomb.comp; 0: the march's bare picture)
        public static float AirlessShadow = 1f;        // how much of the scene's own shadows' depth its shadow has
        // (0.14.4, tests) FakeOtherFlames 1: every engine's flame taken for one Waterfall draws (OtherFlames), as on a part with its
        // ModuleWaterfallFX: the air draws no flame of its own for any, its light on the smoke staying. Waterfall is not in the test game.
        public static float FakeOtherFlames = 0f;
        // (0.14.4, tests) FakeHis > 0: a cloud of Blackrack's made up for the air's smoke (SmokeFlight.FakeHis), FakeHis metres off
        // along every ray over the screen's part above FakeHisEdge of its height, letting FakeHisThrough of what is behind through.
        // Nothing of it is drawn: only the smoke behind it is dimmed. His clouds are not in the test game.
        public static float FakeHis = 0f, FakeHisEdge = 0.55f, FakeHisThrough = 0.15f;
        public static float HisProbe = 0f;             // (tests, 0.14.4) 1: once a second, the log tells what the clouds' dimming did (Lighting.ProbeHis)
        public static float WeatherOff = 0f;           // (tests, 0.14.4) 1: Natural Weather's clouds not read for the air's smoke behind them (a control)
        public static float CloudRound = 1f;           // (session 613) 1: and the clouds' own light all round the smoke where the weather mod has measured it (Keystone's Weather.Round); 0: the weather's share of a clear sky's alone
        public static float CloudColumns = 1f;         // (session 613) 1: and where the weather mod has measured the sun through its clouds on the craft's way, by that (Overhead.At, Keystone's Weather.Measured)
        public static float CloudLight = 1f;           // (0.14.4) 1: the smoke's light, its shadow and its haze as the weather's clouds leave them (Overhead.cs); 0: a clear day's, as until then
        // (0.14.4) AirHaze: how much of the air between the camera and far smoke is drawn over it (AirBetween.cs: 1 a clear day's,
        // 0 none, as until now). CostMap (tests) 1: the near pass writes what its pixels cost (the log's "march cost a pixel")
        // where it writes where its smoke lies: the general program, no haze and nothing hidden by laid clouds.
        // (0.14.4) 1: the smoke, laid on after a film has developed the picture (TUFX, driven by Natural Light), is shown at the exposure that film
        // has opened or closed the picture to (Overhead.FilmOpened); 0: always at the day's, as until then (the control).
        public static float FilmEye = 1f;
        // (0.14.4) FlameNight: how many times brighter by night than by day an engine's flame is shown to light the smoke (Window.NightOpen;
        // 1: as by day, as until then). FlameFar: a flame outside a window lights its smoke as long as its light there is so many hundredths
        // of a day's sun (a tenth of that by night); 0: not at all, as until then.
        public static float FlameNight = 48f, FlameFar = 1f;
        public static float AirHaze = 1f, CostMap = 0f;
        public static float Furnace = 0f, FurnaceGround = 1f;   // (tests, a development build) the smoke in an even light from all round: Window.PrepareLight
        public static float CloudShown = 1f;                    // smoke lit by clouds shown as they are drawn, not as their light is (0: as their light is): Overhead.At
        public static float AirVeil = 1f;             // (session 613) how much of the weather's own veil (rain, snow, fog, dust: Natural Light's) lies before the smoke, as it does before all else; 0: none, as until then
        // (p233, 2026-12-18) How sooty propellant burns. The owner, 12-18: "smoke is way too black, normal rocket fuel is
        // never that black" (session 521's pad crash: its smoke's middle 23 of 255, a tenth of it under 5).
        // FireSoot: grams of soot a kilogram of fuel burning in a window makes at Sooty 1 (Window: Sim.SootYield; 60 as until
        // then). FuelSoot: a propellant blast's Sooty against what it was (Lab: not an explosive's, whose afterburn makes its
        // soot at the same yield; TNT's 0.32 to 0.46 kg a 100 kg is under the measured 0.63 already): fuel burning in air,
        // Sooty 1.25, made 75 g a kilogram, where a kerosene pool fire's measured yield is 0.042 g/g (Tewarson's table in the
        // SFPE handbook): 0.57 makes it 42.5. PairSoot: the plan's soot for a fuel burning with its own oxidiser (a rocket's
        // liquid fuel and oxidiser; 0.8 until then, as fuel in air's but a fifth): mixed with its oxygen it burns far
        // cleaner. 0.3: a Sooty of 0.21, 12.8 g a kilogram, 0.85 g a kilogram in a blast's own gas (Plan.cs: the particles'
        // smoke that much thinner too). A pool fire is left burning from a Sooty of 0.15 (0.3 until then: monopropellant's
        // is 0.085 now, hydrogen's under a tenth of that).
        public static float FireSoot = 60f, PairSoot = 0.3f, FuelSoot = 0.57f;
        // 1: the smoke's picture is made from where the camera stood when the scene was drawn (Flight.cs, SmokeCamera);
        // 0: from where it stands when the picture is made, which the Smooth Running mod has by then put back.
        public static float DrawnCamera = 1f;
        // 1: solid cells keep a copy of the open cell over them, so that what lies on solid ground inside a window is not
        // drained by the advection (react.comp, FluidSim.SolidFill). Flown 2026-11-24 (ksp/build/run_s59, run_s60): a
        // fire on solid cells burns at +1,900 K where +1,400, and a launch's cloud keeps the third of its steam that
        // the pad's deck took; it costs nothing.
        public static float SolidFill = 1f;
        // 1: a burning pool lies on the ground it has, column by column (react.comp uPoolLie); 0: a level disc at the
        // highest ground near the wreck's middle, which on uneven ground hangs over most of what is under it and
        // burns 500 K cooler (ksp/build/run_s127, written 2026-12-02).
        public static float PoolLie = 1f;
        public static float Visc = 0.1f;                    // eddy viscosity for the wind (FluidSim.Visc, forces.comp): 0 = none
        // Vorticity confinement (vort.comp, FluidSim.Confine): eps for the outer windows round a standing or chasing one,
        // for those two themselves, and for every other window; 0 = none. Written 2026-12-03 against the block-shaped
        // head of the wall jet in the outer window's 7 m cells at the low setting (ksp/build/run_s166). Flown the same
        // day (ksp/build/run_s167): the force grows with the square of the swirl and feeds itself where the grid damps
        // less: at 1 the wind ran away within seconds, at 0.3 by 24 s (623 m/s at 29 s), and at 0.1, which holds, the
        // head is the same block. OFF; kept as a test switch.
        // ConfineCap: the most it changes the wind in a step, as a share of the speed across a cell at the swirl's size.
        public static float Confine = 0f, ConfineFine = 0f, ConfineOther = 0f, ConfineCap = 0.2f;
        public static float Ghost = 1f;                     // 1 or 0: FluidSim.Ghost
        public static float LazyTakes = 1f;                 // 1 = a window copies another's smoke only when one of the two has changed (Window.TakeFrom)
        public static float Impose = 1f, GhostV = 0f;       // 1 or 0: see FluidSim.Impose, FluidSim.GhostV (the two are to be tried against each other)
        // 1 or 0: see FluidSim.TopLid (1: a window's top a lid that lets out what goes up and lets in only what the
        // outer window sends down, from 2026-11-25 to 2026-12-02; 0: open like its sides). The lid was put on because
        // an open top with nothing for a pressure on it let a rising column draw air down all round itself. But the
        // lid, which nothing ever pushes back against, was what the ring of wind round a climbing rocket needed: with
        // it 200 to 2000 MN of push up in the follower's windows, without it 0.02 and the jet's own 1.2 to 1.5 MN
        // down (ksp/build/run_s144).
        public static float TopLid = 0f;
        // 1 = the air a moving window swallows has the wind of the air outside, not that of the row it joins
        // (advect_vel.comp uFresh says what the copy did: the air round a climbing rocket going up at twice its speed,
        // and the pad's cloud blown away from above, written 2026-12-02).
        public static float FreshAir = 1f;
        // 1 = the wind is carried by mass (advect_vel.comp uMass: read between cells weighed by room, thin hot gas and
        // dense cold air come out at the mean of their speeds, when the hot gas has a third of the mass). Written
        // 2026-12-02 on a misreading (a jet's push "growing" on its way down: it was the splash counted twice) and
        // OFF: flown, it changes nothing that was measured (the jets' own push, the pad fire's rise of 31 m/s, the
        // pad cloud: ksp/build/run_s148, m60 against m60_off), and it costs a pass and three volumes.
        public static float WindByMass = 0f;
        // (p155, 2026-12-06) 1 = the wind's volumes kept in full (32-bit) floats; 0 = half floats, as until now. A step adds
        // to the wind what its forces give it, buoyancy g (1 - rho_air / rho) dt among them, and the volume rounds the sum to
        // its grain: in half floats 1/64 m/s between 16 and 32 m/s. A cloud 10 K warmer than its air, going up at 20 m/s,
        // gains 0.0045 m/s a step at 66 steps a second, which rounds to nothing, and 0.010 at 30, which rounds up to 0.0156:
        // what lifted a cloud went by how many steps a second it had and how fast it already went, not by how warm it was.
        // Session 251's ground burst stopped at 736 m in a flight not filmed (66 steps a second) and climbed on in a filmed
        // one (30); its coarse windows, stepped less often, lifted best. (p154 rounds the smoke's small changes at random,
        // react.comp roundHalf; the wind's are many and everywhere.) The wind is on the coarse grid: in full floats a window of
        // 64 cells a side takes 6.3 MB more (its three volumes; WindByMass's three more are full only with it).
        // On by default from 2026-12-06 (the release): every nuclear verdict since session 252 was flown with it.
        public static float WindFull = 1f;
        // (p157, 2026-12-06) 1 = every pass that writes the smoke's half-float volumes (cons.comp, the carrying's two stages,
        // react.comp, mix.comp, a coarser window's take of a finer one) puts each value on one of the two half floats either
        // side of it by chance, as near as it is to each (round.glsl), and the store has nothing to round. A store that rounds
        // towards nothing takes half a grain, 0.036 per cent, from every cell at every write, four or five a step: session
        // 255's nuclear clouds lost their heat and dust at 4 to 6 per cent a second in every window, the air burst's as the
        // ground burst's, with no glow, no fall and no loss in the carrying's own reckoning to take them. Costs a few whole-
        // number operations a value and no memory (full floats would double the smoke's). 0 = stored as written, as until now.
        // On by default from 2026-12-06 (the release).
        public static float SmokeRound = 1f;
        // (p228, 2026-12-18) 1 = those stores draw one chance for the whole window, store by store, where each cell drew
        // its own (round.glsl): every bound that takes the most of several cells (the carrying's hold, the take-back's
        // block) took their luckiest, and a fireball's rim grew a grain of heat a step past its flame (session 518). 0 =
        // each cell its own, as since p157. Session 520's air blast: the hottest +2,204 to +2,236 K where each cell's
        // draw climbed to +3,678, none over +2,300 where 300 to 530, the fireball orange and lumpy at 4 to 6 s where it
        // glowed white; the pad blast's books within one per cent (the default since then).
        public static float RoundShare = 1f;
        // (p157b) 1 = the wind's stores rounded the same way where its volumes are half floats (WindFull 0): advect_vel.comp,
        // forces.comp, project.comp and a coarser window's take of a finer one's wind. Leaning towards nothing they take a
        // seventh of a per cent of every speed a step, a drag no air has; by chance, a buoyancy too small for the grain is
        // also kept on the average, which is what WindFull's full floats were for, at half their memory.
        public static float WindRound = 0f;
        // (p159, 2026-12-06) 1 = what the carrying's hold makes from nothing is taken back where it was made. The second
        // stage holds MacCormack's answer between the least and the most of the eight cells it was read between; by a
        // sharp edge the answer ripples under nothing, and held at nothing that was smoke made from nothing: a third of a
        // per cent of a young nuclear cloud's white a step (session 256, hr1 at 20 s, replayed offline by carry_check.py:
        // 0.588 of the 0.594 kg a step the hold added was where the answer was under nothing), the launch pad's cloud
        // nothing to speak of. Each block of 4 x 4 x 4 smoke cells adds up what the hold changed in it and what it holds,
        // and react.comp scales the block's fuel, burnt gas and four smokes by the one over the other (holdsum.comp).
        // Offline it gave back MacCormack's own sums to the gram. The heat and the water vapour (signed) are left as held.
        // Costs a small pass and two more outputs of the carrying's second stage. Only with Cons and Mac. 0 = as until now.
        // On by default from 2026-12-06 (the release), with HoldSigned: session 262 (lh2, gh2, ah2 against lr1, gr1, ar1)
        // cost nothing measurable (52 frames a second where 53; 146 where 136; 205 where 197).
        public static float HoldBack = 1f;
        // (p159b, 2026-12-06) 1 = with HoldBack, the heat and the water vapour taken back too. They are kept as their excess
        // over the air round them and may be under nothing, so a block's cells cannot be scaled as the smokes are: each
        // gives back in proportion to the size of its own excess (the per-volume heat, 1 - Ta/T, and the vapour per
        // volume), hv -= |hv| d / (the block's sum of |hv|), which takes back the block's sum exactly and turns no cell's
        // sign. Session 258: a launch's water vapour over the air's own went from 3.5 t at 3 s to 28.6 t at 60 with
        // no source once the rocket had gone (18.5 with HoldBack), and the pad's cloud grew white after the rocket left.
        // (advect_scalar.comp HOLD writes the two changes, holdsum.comp adds up the two sizes, react.comp takes them back.)
        // 0 = the two left as held, as until now. Session 262: the launch pad's droplets fell from 682 kg at 10 s to 244
        // at 60 (they grew from 1,480 to 4,508 without it) and the white tower the pad's cloud grew into after the rocket
        // left is gone; the 1.5 kt ground burst's made-up vapour 5.7 kt at 180 s (14.1 without) and its heat 2.1 to 2.4 TJ
        // (2.3 to 3.1); both nuclear clouds rose as before (within 5 to 10%). 1 was the default from 2026-12-06 (the
        // release) to 12-15. Where the hold MADE heat (d > 0, most steps under a hot column's foot) that rule makes a cell
        // under nothing colder by the same share every step, hv (1 + r): sessions 403 and 405's crashes held air 10 to 40 K
        // under the air's own, its water wrung out as droplets that the fire lit orange (403's n9: a glowing box).
        // (p205, 2026-12-15) 2 = taken back toward nothing first, bounded (react.comp holdTo, holdsum.comp's oHPC and
        // oHPD): what a block made comes from its cells over nothing, in proportion to their excess, and only past all of
        // them from those under nothing, each within its room over the block's least (clip and assured sum, Bradley,
        // Bosler et al. 2019), so no block's coldest cell grows colder nor its driest drier; what a block lost goes to the
        // cells under nothing first, then to those over. The default from 2026-12-15: session 407's twelve runway throws
        // held 0 to 0.2 t of air more than 10 K cold where 1 held 0.3 to 3.2, and 0 to 3 kg of droplets where 0.4 to 23;
        // its launch the pad cloud's vapour and droplets as with 1 (within 6% in the 4 m window), its outer windows'
        // cold gone (under 1 K where 3 to 10), frames alike (the middle 52.5 ms where 51.1).
        public static float HoldSigned = 2f;
        // (p189, 2026-12-08) 1 = with HoldBack, each block's sums count its open cells alone (holdsum.comp uHoldOpen). The
        // ground inside a window (a pad's deck, the land round it) is carried like the air, but react.comp then puts in
        // each solid cell a copy of the open cell over it, for the carrying to read, and scales only the open cells by
        // the block's take-back: what the hold changed in the copies was counted, and set how much the open cells of a
        // block on the ground gave back. 0 = every cell counted, as until now. Session 359: with it, carrying every cell
        // in full and p186b's skip (LeanNear) held what the shipped skip held in the pad's 2 m window to 2% (at 12 s 445
        // and 447 kg, 445 and 444, where 451 and 456 as shipped; session 358 without it 428 and 429 against 453), the
        // lowest 8 m to 2 to 5% where 5 to 22%, and the trail as shipped. It takes back what the hold made in the open
        // cells whole, where the copies' holdings diluted it: the pad's 4 m window held 3 to 5% less at 34 to 42 s, and
        // in one window 2 to 3% less of what was told by 9 s (on by default from 2026-12-08).
        public static float HoldOpen = 1f;
        // (p223, session 502) 1 = the take-back gives no cell back past the most any open cell of its block held before it;
        // what would go past goes to the block's cells under that, by their room (holdsum.comp's oHMA, oHTA; react.comp says
        // why). 0 = as before: holdBack's scale up to 2, and p205's heat over nothing up to its whole excess again: session
        // 499's air blast, burnt gas to 3.4 of the gas and the heat 4,500 to 5,350 K over the air at the fireball's edge.
        // 2 = none past the most and the rest let go, and no cell's air made more by the take-back (its burnt gas kept
        // instead): session 502's m1 (HoldCap 1) held the shares within 1 but its fireball's body, with no air left, went
        // to 4,800 K, burnt gas taken back from it leaving air that burnt its fuel again every step, and the pad blast's
        // fuel spread by room to the lean edge, where its soot burnt away (6 kg at 18 s where 20). 3 = that guard alone.
        // With FlameCap (sessions 505 to 508): 2 keeps the air blast within its burst's own laid heat and every share
        // within one, the boosters' crashes at a launch within 2,833 K where 3,929, the launch's own smoke the same, and
        // the pad blast's soot 7 to 22 % under the take-back's as built (some 15 % between two flights of it); 1 the same
        // books and heat but the pad's soot a quarter under 2's (2 by default from 2026-12-18).
        public static float HoldCap = 2f;
        // (p224, session 504) 1 = burning heats a cell no further than its flame can, Heat / Stoich over the air (2,200 K:
        // react.comp says why); its fuel burns all the same. 0 = each kilogram burnt gives its heat to whatever the cell
        // holds, however hot: session 501's air blast to 3,150 K over the air without the take-back, 503's to 4,200 to
        // 5,500 with it, where nothing laid or burnt in this model's air can be over 2,200. On by default from 2026-12-18
        // (with HoldCap 2: session 505's air blast went from yellow to dark smoke with orange flames by 7 s, where as built
        // it kept a white-hot cap at 10 s).
        public static float FlameCap = 1f;
        // (p227, 2026-12-18) 1 = a made source's heat noise (its SNoise times a smooth noise up to 1.5 either way) no larger
        // than keeps what it lays under the flame's heat, Heat / Stoich over the air, or its own heat where that is the
        // hotter, and as much cooler elsewhere (its mean the source's): a burst, laid at the flame's 2,200 K, lays no
        // noise in its heat, and lumps of up to 3,850 K went with it (react.comp says more). Its soot keeps its noise
        // (0 = as before).
        public static float HeatNoiseCap = 1f;
        // (p191 GroundBack, p192 StretchFace, p193 and p193b StretchComp, p194 MacBack, 2026-12-08: what the land's cells
        // kept given back to the air, and four ways of bringing back in the carrying the room a made source asks for;
        // tried in sessions 360 to 364 and taken out, METHOD.md. What was missing was the made gas's room inside the wind
        // cell: p195 below.)
        // (p195, 2026-12-08) 1 = cons.comp moves a made source's room inside the wind cell as it moves the
        // warming's: the wind gives a wind cell the mean of its smoke cells' room (coarsen.comp) and stretches them all
        // alike, so a made smoke cell alone in its wind cell was stretched by an eighth of its room and the cells beside
        // it as if they had made gas. Each cell's whole swelling, and an exchange exact for any number of swelling cells
        // (cons.comp uMadeRoom; stretch_check.py dilute). Session 365: the pad's open air at 8 s held 0.92 of what its
        // sources were told where 0.82 at 1/30 s a step, 0.88 where 0.80 at 1/60 s, at no cost (steps 0.97 to 1.03 of
        // as before, the launch's frames 0.957); the launch looked alike, and a 1.5 kt burst on the ground rose alike to a
        // cell or two of 23 m. 0 = the warming's room alone, by the one-donor rule, as until now (on by default from
        // 2026-12-08).
        public static float MadeRoom = 1f;
        // (p172h, 2026-12-07) 1 = the carrying's second stage reads the first stage's answer at its forward point held
        // inside the window's last cell centres (advect_scalar.comp uMacEdge), as the first stage's ghost does. Read as
        // nothing past them, where air leaves through an open face MacCormack's correction overshot, the hold held it to
        // the most of its eight cells, and HoldBack gave the rest back to the block, every step: smoke made at every face
        // smoke leaves through, a band two cells deep at two to five times what came to it, the cells behind it drained
        // (a sea blast's surge at 20 s drew the 4.5 m and 9 m windows' squares on the sea, session 312: 0.35 g/kg in the
        // last two cells where 0.07 came to them and 0.01 to 0.03 in the two behind). 0 = as until now.
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: MacEdge 1 (was 0); METHOD.md p172)
        public static float MacEdge = 1f;
        // (p161, 2026-12-06) 1 = the wind through each window's far faces (east, north, top) is kept and carried, pushed and
        // projected as the faces inside are (FluidSim.FarFaces; grid.glsl uFar). Each component lies on its cells' low
        // faces, so those three were not stored, and the wind through each was taken to be its last cell's own low face;
        // the pressure solve holds the pressure at nothing on every open face and expects each face to take that push,
        // and those three did not. Where air gathered along one of them, the push that should have sent it out through
        // the face drew air in through it instead: 15 to 62 million m3/s in through the top of a nuclear cloud's 46 m
        // window at 60 to 120 s (session 258), a downdraught that grew till its heat ran away; the west and south faces
        // of every window let out what the east and north ones drew in (ksp/build/face_advect.py, METHOD.md p161). Not
        // with the lid (TopLid), which keeps the top's wind in w itself. 0 = as until now. On by default from 2026-12-06
        // (the release; flown in sessions 259 and 260).
        public static float FarFaces = 1f;
        // (p155b, 2026-12-06) The longest a frame's step of the air may be, s (1/30 until now). A frame longer than that left
        // the smoke behind the game's clock: in a film at 20 frames a second it ran at two thirds of the game's speed, as on
        // a computer that draws 20 frames a second. Each window still takes no longer a step than Window.LongestStep.
        public static float FrameStep = 1f / 30f;
        // How a jet's source is laid, all as they were before 2026-12-03 after that night's trials (ksp/jetcal.py on
        // ksp/build/run_s152 and run_s153; the Dynawing's boosters were taken to give 168 kg of smoke a second, which
        // was wrong: 186, see JetMade below; its engines push 2.6 MN). As it is: 201 kg a second after lift-off and
        // 1.65 MN at the high level, 199 and 2.17 at the low.
        // JetFull 1 (1.145 times as fast, 1.16 as wide, to make up for the source's soft edge): 294 kg and 2.79 MN at
        // the high level, 277 and 4.08 at the low: the push right at one level and three quarters more smoke at all.
        // JetRamp 1 (the jet's own speed growing along the source, emit.glsl uEmRamp): 148 kg and 0.73 MN; with
        // JetSpeed and JetWide (times as fast, times as wide) 1.35 and 1.11: 232 kg and 1.60 MN. No pair gives the
        // engine's smoke and its push both, and the level changes the push by a third: the source was laid anew,
        // JetMade below.
        public static float JetFull = 0f;
        public static float JetRamp = 0f, JetSpeed = 1f, JetWide = 1f;
        // 1 = a jet's source MAKES its gas and sets nothing (react.comp, forces.comp, FluidSim.MakeJet): so many
        // cubic metres a second at the exhaust's state and speed, shared over the cone (or a landed jet's disc) by
        // weights the processor sums on the window's own cells, and mixed by mass with what is there. The smoke,
        // heat and push given are then the engine's own whatever the cells and the step. Flown, ksp/jetcal.py on
        // ksp/build/run_s154 to run_s156: the Dynawing's three push 2.55 MN at the high level where the engines
        // give 2.6 (1.63 with 0), 2.59 at 30 steps, 2.87 at the medium level, 3.07 at the low (the gauge counts
        // the air the jets draw down with them); six seconds after lighting the air holds 0.99, 0.96 and 0.97 of
        // the smoke the boosters gave at the three levels (with 0: 1.02 at the high level and 0.79 at the low,
        // and 0.67 there while its landed jets were discs), and in the six seconds after 181, 166 and 156 kg come
        // a second where 168 are given (196 and 176 with 0). The build's own since session 156.
        // CORRECTED by the engine's own count of what its sources gave (FluidSim.GivenWhite, in every picture's
        // log line; ksp/build/run_s158): the boosters give 186 kg a second, not 168 (two of them burning 310 kg/s
        // at 300 g/kg; the 168 was reckoned from one log line's rounded figures). Against that the air holds
        // 1.02, 0.96 and 0.95 of what was given by 12 s at the high, medium and low level, and gains 189, 181
        // and 161 kg a second after: the high level is right, and the low level loses an eighth of its smoke
        // after lift-off, not at the source and not found yet (HANDOFF.md).
        // FOUND IN PART, 2026-12-03 (the engine's books, Tune.Budget, ksp/build/run_s161): react.comp itself booked
        // 1.2 to 1.34 of what the sources were told (the made gas compounded within a step, and a pad's steam given
        // room without thinning the smoke it joined: p66), and the carrying with the made-up eddies on brings back
        // less than it owes; the two nearly cancelled at the low level.
        public static float JetMade = 1f;
        // 1 = a made jet's weights (FluidSim.MakeJet) summed only over the lattice points that can lie in it, and a big
        // jet's in open air from its integral (p93; 0 = every point of a box padded by its widest radius, as until
        // 2026-12-04: 21 ms a frame on the high level's climb, and no jet made past 400,000 points). JetFastCells: how many
        // lattice spacings wide at its start a jet must be to be summed from its integral. JetCheck 1: each sum from the
        // integral checked against the full sum, the worst said in the picture's log line (as dear as JetFast 0).
        public static float JetFast = 1f, JetFastCells = 6f, JetCheck = 0f;
        // (session 614) JetSumsAll 1: a jet's sums in every frame, as until then; 0: only for a step taken in it (FluidSim.SumsNow).
        public static float JetSumsAll = 0f;
        // (session 614) SetAll 1: every value, volume and picture handed to a pass each time it runs, as until then; 0: only what is new (Kernel.Slot).
        public static float SetAll = 0f;
        // 1 = a jet in flight worked out as a jet in a stream going its own way (p94, Window.SetSources): handed over at
        // its own speed over the air, narrower and further back the faster the rocket flies, its gas made at that speed
        // (research/01_plume_physics.md 4.4b). 0 = as a still jet's, the flight speed taken off afterwards, as until
        // 2026-12-04: from some 250 m/s the gas was made moving forward after the rocket.
        public static float JetCoflow = 1f;
        // 1 = a coarser window takes what LEAVES a finer one by its flow (restrict2.comp uRim): in the finer window's
        // outermost cells the mean is weighed by how fast each cell's gas is going out. Written on the guess that a
        // thin fast sheet of smoke along the ground, taken as a plain mean, was handed on at half its flow and that
        // this was the low level's missing smoke. It was not (the landed jets were: p59): flown, it changes no sum
        // by more than 4% and no picture (ksp/build/run_s155, f1 against n1 at three levels, OFF).
        public static float RimFlux = 0f;
        // 1 = the eddies' mixing of the wind is by mass too (forces.comp uMassMix). Written 2026-12-03 and OFF: flown,
        // it changes neither the pad cloud nor its amounts (ksp/build/run_s149, n60_mm, n30_mm).
        public static float WindMixByMass = 0f;
        // Impose, for a window's side faces and for its top and bottom apart (1 or 0 each). Written 2026-12-03, on trial:
        // with Impose 0 the spikes over the standing window's side faces go and the collar under its top comes back.
        public static float ImposeSide = 1f, ImposeUp = 1f;
        // Over 0: what the outer window sends in pushes on the face with its own speed's pressure, this many times
        // Bernoulli's half rho u2, and is not put on it as a wind given (forces.comp uImposeSoft says why: the given
        // wind was a fan that nothing could push back against). 0 = given, as until 2026-12-03. Flown at 1: the spikes
        // round a launch column are gone at every level, 34 thousand m3/s of the trail's downwash come through the
        // pad window's top at 24 s (41 given, 9 with no rule) and no ring of clean air goes back up round it
        // (ksp/build/run_s150, s60 against run_s148, m60 and m60_imp0).
        // 2, a trial of 2026-12-03 (p62): the push is by the incoming air's total pressure, half rho (u2 - v2), which
        // does not die away as the face nears the outer window's speed. Written against the shelf round a launch's
        // column where the low level's pad window ends: 23 t of air a second let through of 41 that come down.
        public static float ImposeSoft = 1f;
        // The coarse cells under a finer window's top face in which the coarser window round it keeps its own wind and
        // does not take the finer one's (restrict2.comp uMarginUp), the face itself with them. Written 2026-12-03 (p78)
        // against the shelf round a launch's column where the pad window ends: taken up to the face, what the finer
        // window's face rule let through slowed the coarser window's trail over the face, which the finer window read
        // back as what comes in (weather models that nest two ways leave the finer grid's rim out of what they take).
        // 0 = taken up to and on the face, as before. 2 since 2026-12-04 (p79): the column's width a cell under the
        // pad window's top over a cell above it at 18, 24 and 29 s went from 0.85, 0.76, 0.81 to 0.96, 0.94, 0.94 at
        // the low level and from 1.02, 0.81, 0.96 to 0.98, 1.00, 0.99 at medium, no blots, the same flicker and cost
        // (ksp/build/run_s174).
        public static float TakeMarginUp = 2f;
        // 1 = in those cells and on the face, the coarser window takes the finer one's upward wind where the finer one's
        // air leaves through its top (restrict2.comp uMarginOut), and keeps its own only where air comes in from above,
        // the case p78 was written for. Written 2026-12-07 (p171) against the sea blast's lid: at 13 s the 4 m window
        // sent 650 kg of spray a second up through its top at 11 m/s where it was smoky and the 8 m window round it,
        // its own wind there 7.6 m/s, carried 290 kg/s on through the same plane; the rest was lost at the lid, the
        // column stopped there and spread out under it (ksp/build/lid_flux.py on ksp/build/run_s304, ux2). 0 = as before.
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: TakeMarginOut 1 (was 0); METHOD.md p172)
        public static float TakeMarginOut = 1f;
        // 0 = a coarser window takes only a finer one's smoke where the two overlap, and keeps its own wind there (a test of
        // p172d, 2026-12-07: the sea blast's box breathes in through its 4.5 m window's sides and out through its top at 10
        // to 20 m/s by 16 s, cold air full of spray, with the face rules off, Impose 0, and with the column's push off,
        // SeaJetSpeed 0: ksp/build/run_s309, 1 = its wind too, as always).
        public static float TakeWind = 1f;
        // 1 = a window reads the outer window's wind past its faces (in carrying its wind and smoke, and in the face rule's
        // air outside) by as much as that air's total pressure carries it to a face held at the still air's pressure:
        // sqrt(1 + 2 p / (rho u2)), at most 1 (grid.glsl outerKeep), its own wind read on past its faces the rest. A jet or
        // a steady wind comes in as before; an in-draught the outer window made towards this one, its pressure half rho u2
        // under the still air's, counts as still air, which this window must draw in itself and pay the inlet loss for.
        // Written 2026-12-07 (p172e) against the sea blast's box: a chimney between its two windows that cost neither of
        // them anything (ksp/build/run_s309, run_s310: gone with ReadOuter 0 or TakeWind 0). 0 = the outer window's wind
        // whole, as before.
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: FaceTotal 1 (was 0); METHOD.md p172)
        public static float FaceTotal = 1f;
        // The standing window's first outer window on the ground made this many times as wide each way across the
        // ground (its cells along x and z, to a multiple of 16), as tall as before; the outer window round it as before.
        // Written 2026-12-04 (p81) against the flat grey block in the low level's pad cloud: the flame trench's jet runs
        // out north and south past the 7 m window's sides by 12 s (smoke over 1 g/kg 175 m from the pad at 18 s) and is
        // then held in the 14 m window alone, a slab two cells high with a flat top, lit from 14 m light cells
        // (ksp/build/first_hit.py on ksp/build/run_s174). 1 = as before. 2 (along the trench, SiteWideAxis 1) the default
        // since session 175 (p88): the jet met first in the 7 m window, the slab gone, at no cost the card could measure.
        public static float SiteWide = 2f;
        // 1 = SiteWide only along the line a pad's flame trench sends its jets (the line its vents lie on: z, north and
        // south, at the space centre), both ways where that is not known; 0 = both ways (p81). p84, 2026-12-04: the
        // same jet held for less (32 x 32 x 64 cells of 7 m at SiteWide 2, twice the window, where 1.5 both ways is 2.25
        // times and holds it to 168 m against 224). 1 the default since session 175 (p88: of the pixels whose ray met the
        // 14 m window's smoke first at 24 and 29 s, 397 and 445 along the trench, 5815 and 7164 both ways, 2645 and 1205
        // as before).
        public static float SiteWideAxis = 1f;
        // A window's top face blended into the coarser window round it over so many times the margin of its other faces
        // (three of its wind cells, view.comp edge$W). Written 2026-12-04 (p82) against the step in a launch's column at
        // the standing window's top: the column 20 grey levels darker and twice as mottled under the face than over it in
        // every low launch since session 170, a seam over the usual 10.5 m. 1 = as before. 3 the default since session 175
        // (p88: the same smoke drawn both ways, the step -16.5 grey levels and -9.4).
        public static float TopFade = 3f;
        // 1 = near a face of a window that no other window holds beyond (the outermost window of a nest, or a lone one), its
        // smoke fades into the clear air there over the same margin (view.comp clear$W); 0 = as before, drawn in full right up
        // to the face. Written 2026-12-05 (p124) after the owner's pictures of pad blasts seen from high up: mushroom caps cut
        // flat where they climbed out of the top of the blast's outer window, clouds cut straight at its sides.
        // (ClearFade 1 the default since p134, 2026-12-05: session 204's cf0 and cf1: an outermost box's flat-cut cap softened over its last three cells, a nest split between the passes unchanged to a hundredth of a grey level, at no cost seen.)
        public static float ClearFade = 1f;
        // Ragged seams (p170, 2026-12-07, view.comp ragShift): the handover above (edge$W into the coarser window, clear$W
        // into the clear air) starts up to SeamRagged margins further in from the face, by a lump noise of billows
        // SeamRagLen margins across, so that the seam has the shape of a cloud's edge and nowhere a straight line. Written
        // after the owner: smoke that hits a window's box "just looks bad", and where a blast goes through the top of one
        // window into another "there's a line that's very visible". 0 = a flat slab, as until then.
        // (since p172f, 2026-12-07, the defaults of the sea blast's set chosen in sessions 303 to 313 and of FaceTotal and MacEdge: SeamRagged 1 (was 0); METHOD.md p172)
        public static float SeamRagged = 1f, SeamRagLen = 2f;
        // 1 = a blast's fireball carries the wreck's speed (Blast.Drift): while it bursts its source goes on from where the
        // wreck blew up as a puff with that momentum goes, holding the gas it makes at the puff's speed (Window.Carried,
        // Blast.PuffWent), and its own window stands further on along the wreck's way (Flight.CarryShift). 0 = as before: the
        // fireball made where the wreck blew up, standing still, only its burning fragments flying on with the wreck's speed.
        // Written 2026-12-05 (p126) for the owner's "If the ship was going fast horizontally, then the explosions should act
        // accordingly".
        // (BlastCarry 1 the default since p134, 2026-12-05: session 201's mc0 and mc1: the fireball goes on along the wreck's way and slows as a puff does, with no jump when its window stands on; the owner's 'If the ship was going fast horizontally, then the explosions should act accordingly'.)
        public static float BlastCarry = 1f;
        // (p221, 2026-12-18) 1 = while a blast that carries its wreck's speed (BlastCarry) bursts, a ball of the air round its
        // source goes along with it at its puff's speed: as much air as holds the wreck's momentum, and at least all the gas
        // the source has made so far (a ball that sets the wind and nothing else, Window.HoldRadius). 0 = as p126 left it: only
        // the source's own ball goes at that speed. Written after session 497: a Kerbal X blown up going 325 m/s threw its
        // fireball's smoke BACK along its way, a ring some 350 m across standing 100 to 250 m behind where it blew up. A source
        // that runs ahead of the light gas it has made pushes that gas back with every puff it makes after it, and only the
        // source's own ball of 19 m held the wreck's speed: some 3 MN s of the wreck's 29.
        public static float BlastHold = 0f;
        // 1 = the explosion mod's own wreckage (patches of a destroyed part's skin, Wreckage.cs) keeps the whole of its part's
        // speed, its throw adding to it, and the air holds each piece back by its part's mass for its size: 0.3 rho / sigma a
        // metre, sigma the part's dry mass over the surface of a ball of its rough radius (an engine's pieces carry on, a
        // fin's flutter down); 0 = as before: 55 to 100 per cent of the part's speed, and every piece held back as sheet
        // metal (0.02 to 0.07 over its reach). Written 2026-12-05 (p132) for the owner's "Rocket ships are heavy, dude",
        // after session 204 found that a craft blown up in the air leaves Fragmentation nothing to break: this is its wreckage.
        // (WreckHeavy 1 the default since p134, 2026-12-05: session 205's blast in the air (kv1 against kv0): the explosion mod's pieces carry on as heavy parts do (the farthest 1,176 m against 270 m, their middle 229 m against 91 m at 12 s), light skin still slowing within half a second, as in films of real breakups.)
        public static float WreckHeavy = 1f;
        // 1 = a blast's shock front bends the picture behind it by as much as the air it squeezes bends light (Kinney and Graham's
        // overpressure, Rankine and Hugoniot's density, Gladstone and Dale's index; a ray grazing the front), in the camera's own
        // field of view: a faint ripple near a big blast in its first fraction of a second, otherwise nothing to be seen; 0 = as
        // before: up to 0.12 of the screen's height whatever the distance, out to 900 m, in a band at least an eighth of the
        // screen high. Written 2026-12-05 (p133) after session 205's crash films, where it bent the horizon by 30 to 50 pixels.
        // (ShockReal 1 the default since p134, 2026-12-05: session 206's crash, pad blast and blast in the air drawn both ways a frame apart: as before the front bent the horizon, the runway and the pad's outline by tens of pixels and swept a dark ring over the grass from 450 m to 1 km; bent as squeezed air bends light none of it shows at those distances, as in films of real blasts.)
        public static float ShockReal = 1f;
        // 1 = a new blast takes over the finer windows round it (their smoke into its own, then they and their outer windows go)
        // only where the middle of their smoke lies in its window; another blast's window beside it stays, with its cloud;
        // 0 = as before: every finer window whose corner is within half the new window's width of it, wholly outside it or
        // not. Written 2026-12-05 (p135) after session 207, where a 20 kg blast's cloud 90 m from a 90 kg blast vanished in a
        // frame as the 90 kg went off.
        // (BlastKeepApart 1 the default since p135b, 2026-12-05: session 208's bk0: the 20 kg blast's cloud stood on through the 90 kg blast 90 m off, where session 207's vanished in a frame; nothing else changed.)
        public static float BlastKeepApart = 1f;
        // 1 = an explosive that goes off on the ground (or under 1.2 times the cube root of its kilograms of TNT over it, in
        // metres) throws the earth of its crater up as three to six jets of dusty air in a steep cone round it, 15 to 45
        // degrees off the upright, each three to eight times that cube root long (a 155 mm shell's 6 to 15 m, a 500 lb
        // bomb's 13 to 36: the old particles' figures, Site.Thrown), driven out at its length over a quarter of a second
        // and slowing as fast, for half a second (Window.SetSources: emitters that push the air along them and add their
        // earth to it, emit.glsl and react.comp); EarthJetShare of the dust the host says it throws up (Blast.Dirt) goes
        // up in them and the rest is laid as the wave goes out (Flight.DustRings, p106); with EarthJetSoot grams of soot to
        // the gram of earth, which comes up through the explosive's smoke. 0 = none: all of it laid in rings on the
        // ground, which the hot gas lifted into a smooth dome as wide as it was high. Written 2026-12-05 (p136) after
        // sessions 207 and 208, BD Armory's warheads on the grass: smooth tan domes where films of shells and bombs going
        // off on soil show dark fingers of earth flung up out of the crater.
        // (EarthJetSoot 0.002 the default since p136a, 2026-12-05: first written 0.03, the soot (which never falls out) would outweigh the earth's seen dust (DustSeen) four to one and the jets would be black; session 209 flies 0.002.)
        // (p136b, 2026-12-05, after session 209: EarthJetShare 0.85, was 0.6; EarthJetSpeed 0.6, was 1; EarthJetSoot 0.005,
        // was 0.002. Flown at 0.6 of the dust and 0.002 of soot the jets went up inside a smooth tan dome as wide as the
        // fireball, the rest of the crater's earth laid in rings (Flight.DustRings) and lifted round them by the hot gas,
        // and showed only as one column poking out of it (ej1); at 0.6 of the speed the 90 kg bomb's showed as four or five
        // dark fingers over the dome, at 3.5 to 5 s (ej2: outline less solid, 0.75 to 0.81 where 0.93 to 0.95, and twice
        // as rough). More of the earth in them, and darker, the dark brown of turned soil.)
        // (EarthJets 1 the default since p137c, 2026-12-05: session 213, hc3: a 90 kg bomb's fire over a tenth of its most for 0.65 s where 2.55 s, a bright ball then dark smoke with a glowing heart, as a TNT fireball; the jets of earth (p136b) as session 210's fj1.)
        public static float EarthJets = 1f, EarthJetShare = 0.85f, EarthJetSpeed = 0.6f, EarthJetSoot = 0.005f;
        // (p136b) EarthJetWidth: a jet of earth's radius at its root, times the cube root of the kilograms of TNT, never
        // under 0.8 of the window's cell (Window.JetRoot); EarthJetFlare: its widening a metre along it. p136 laid them
        // 0.35 and 0.12: fat cones 3 to 10 m across for 90 kg, which merged into the dome. EarthJetSeed: above 0, the
        // seed of every blast's jets (their ways and lengths), so that two flights set side by side have the same jets
        // (the blast's place, which seeds them otherwise, moves by centimetres from flight to flight: session 209's 90 kg
        // bomb dug jets 19 to 27 m long in one flight and 11 to 29 in the next). EarthRingHalf: the half thickness of
        // the rings the rest of an explosive's earth is laid in (Flight.DustRings) when it throws jets, in metres, never
        // under one and a half fine cells: the dust a wave shakes off the ground goes as a low skirt, not the 8 m thick
        // band laid until now, which the fireball's hot gas lifted into a dome.
        public static float EarthJetWidth = 0.2f, EarthJetFlare = 0.08f, EarthJetSeed = 0f, EarthRingHalf = 1.5f;
        // (p225, 2026-12-18) EarthParts 1: an explosive's crater thrown as parcels of earth that fly (SprayParts.cs in its
        // earth's way, sprayparts.comp), in place of p136's jets of dusty air: u/Kinexity's idea of 12-09 ("a jagged front
        // made at random, with random speeds over its face at the start, slowed by drag as it spreads, for blasts that
        // throw out sand, soil or water"), and the players' list's item 2 (ours threw a few burning pieces where a real
        // blast throws many more). Session 510's 100 kg on the grass was a smooth orange dome for its first second where
        // photographs of charges going off on soil show a fan of dark fingers of earth past the fireball. The crater is
        // EarthPartsCrater times the cube root of the kilograms of TNT round (D = 0.9 W^1/3, of Kinney and Graham's
        // and Ambrosini's order for a charge on dry soil), EarthPartsDepth of that deep, a bowl of earth EarthPartsRho
        // kg/m3 of which EarthPartsShare is thrown, less the higher over the ground it went off (none at 1.2 W^1/3, as
        // p136); thrown from the crushed ground round the charge (EarthPartsInner W^1/3) out to the rim at Housen and
        // Holsapple's speeds (2011: EarthPartsC1 sqrt(g R) (x / R)^(-1 / EarthPartsMu), dying away at the rim, the
        // fastest EarthPartsMost m/s), the middle first (as late as EarthPartsTime sqrt(R / g) at the rim), from
        // EarthPartsAngleMid degrees up at the middle to EarthPartsAngleRim at the rim, scattered EarthPartsScatter
        // radians, and gathered into fingers by the vent's lattice over the ways (EarthPartsJetFreq to the radian, each
        // EarthPartsJetWide of a cell, its own speed from EarthPartsJetLeast of the most; between them EarthPartsGaps
        // short). Its clods are EarthPartsClodIn m across at the middle (the crushed ground) to EarthPartsClodOut at the
        // rim, of grains EarthPartsGrain kg/m3, broken by the air going past them as the sea's drops are (Weber 12) against a
        // cohesion of EarthPartsCohesion N/m, in EarthPartsBreakTime d / v (rho / rho_a)^1/2, EarthPartsFines of what
        // breaks off shed as dust (react.comp's dust, which the air carries: the fingers' dust laid along their way);
        // grains finer than EarthPartsDust m are dust; back on the ground EarthPartsSplash of what comes down faster than
        // EarthPartsSplashFrom m/s goes up as dust. EarthPartsRows rows of 512 parcels. ksp/build/earth_parts_model.py
        // flies the same throw offline (100 kg: a crater 2.1 m round, 6.9 t thrown, the fastest hundredth of it over 140
        // m/s, its fingers 20 to 30 m up by half a second, 50 kg of dust).
        public static float EarthParts = 1f, EarthPartsRows = 32f;
        public static float EarthPartsCrater = 0.45f, EarthPartsDepth = 0.5f, EarthPartsRho = 1600f, EarthPartsShare = 0.6f, EarthPartsInner = 0.06f,
                            EarthPartsC1 = 0.55f, EarthPartsMu = 0.41f, EarthPartsMost = 500f, EarthPartsTime = 0.8f,
                            EarthPartsAngleMid = 70f, EarthPartsAngleRim = 35f, EarthPartsScatter = 0.25f,
                            EarthPartsJetFreq = 3.5f, EarthPartsJetLeast = 0.4f, EarthPartsJetWide = 0.4f, EarthPartsGaps = 0.8f;
        public static float EarthPartsClodIn = 0.002f, EarthPartsClodOut = 0.03f, EarthPartsClodSpread = 0.6f, EarthPartsGrain = 2650f,
                            EarthPartsCohesion = 3f, EarthPartsBreakTime = 20f, EarthPartsFines = 0.4f, EarthPartsDust = 0.00006f,
                            EarthPartsSplash = 0.03f, EarthPartsSplashFrom = 8f;
        // (p225) EarthPartsOptic: the light its clods stop, of their faces' (the sea's drops' SeaPartsOptic 1 takes twice their
        // faces, an extinction efficiency of 2; half of that is light bent past the edge into so narrow a cone, a few hundred
        // thousandths of a radian for a centimetre's clod, that it goes on as if stopped by nothing); EarthPartsAlbedo: the share
        // of the light they stop that they send on (a clod of soil sends back about what the ground does, a fifth to a third),
        // drawn the colour of the ground's dust.
        public static float EarthPartsOptic = 0.5f, EarthPartsAlbedo = 0.3f;
        // (p225) EarthPartsPowder: the share of the dust the host says the blast throws up (Blast.Dirt) that p136's jets carried
        // (EarthJetShare of it, the rest in rings) thrown instead as the crushed ground's powder as its earth is thrown, the
        // more of a parcel's earth the faster it is thrown, all of it from EarthPartsPowderSpeed m/s (the air's dust, which the
        // fireball's gas carries up). The clods breaking up and splashing down shed more as they fly and land (the model's
        // 5 to 50 kg for 100 kg of TNT, by where the fingers fall: too few and too chancy alone).
        public static float EarthPartsPowder = 0.8f, EarthPartsPowderSpeed = 100f;
        // (p225b) EarthPartsLife: s an explosive's earth flies at the most (the sea's SeaPartsLife 90): its clods are down by
        // 8 s for 100 kg of TNT and some 15 for 1,000; until let go, every parcel is laid into the windows each step.
        public static float EarthPartsLife = 30f;
        // (p225c) EarthPartsPowderTime: s over which a parcel of earth sheds its powder as it flies, e^(-a / it) of it left a s
        // after it is thrown (0: all of it as it is thrown, at the crater, as p225 first did). The powder rides with the air
        // the clods drag along until they slow, about a tenth of a second for the fast ones (2 mm clods thrown at 300 m/s are
        // down to 90 in 0.1 s, 16 m out): laid along their first 15 to 20 m, the fingers' length in the photographs. Session
        // 513 (the same throws, filmed): 100 kg of TNT a crown of six to eight grey fingers out of the fireball from 0.13 s, 1.5
        // to 2 fireball radii long by 0.33 s, where laid at the crater (0) its dust was a cap over the fireball; 1,000 kg eight
        // to ten; no cost seen.
        public static float EarthPartsPowderTime = 0.12f;
        // (p240, 2026-12-19) EarthPartsPath: an explosive's earth's powder, shed over a parcel's last flight, laid at up to so
        // many points along it (two to a cell of its length, spraysplat.hlsl) and kept as laid, not smoothed over the cells
        // round (spraysmooth.comp); 1: where the parcel is, and smoothed, as until now. A parcel thrown at 100 to 300 m/s goes
        // 2 to 5 cells of 2 m in a step: laid where it is alone its trail was beads, closed by the smoothing (1 2 1 each way),
        // which spread each finger out of 100 kg of TNT over three cells and more, 4 to 6 m, where the photographs' are thin.
        // (Default since session 543, twins with the throw pinned: the dust's gradient over its mass 0.63 to 0.77 /m at 0.3 s
        // and its densest hundredth twice as dense, the same dust; 12 to 20 m up three or four fingers of 9 to 14 m2 across
        // where one to three pieces of 21 to 140, and at 1 s three or four of 10 to 20 m2 where one of 72 to 92; the crowns
        // of 100 and 1,000 kg a fan of thinner spikes apart; frames as long.)
        public static float EarthPartsPath = 8f;
        // (p226, 2026-12-18) EarthDots 1: an explosive's earth (p225's parcels) drawn as its clods and the powder they still
        // carry, dots and streaks over and under the smoke's picture (earthdots.hlsl, underlay.comp, SprayParts.DrawDots), and
        // the air cells' share of the clods' faces no longer laid (optical.comp's uSprayOpt, for earth). A finger of earth a
        // metre or two thick was a soft smear of 2 m cells (session 513) where the photographs' spikes are thin and sharp,
        // with black lumps in them. A parcel's powder spread over EarthDotsSpread times its share of the half sphere's angle
        // from the crater; the powder's faces EarthDotsPowderFaces m2/kg (the crushed ground's grains, silt of 10 to 30 um:
        // Q 2 over (2/3) rho d, 40 to 110; the fine dust's 800 of Lighting.Mec is seen only up to DustSeen); a parcel of
        // EarthDotsLump clods and fewer drawn as one lump as large as their faces; none drawn under EarthDotsLeast pixels
        // round; streaked over EarthDotsShutter s (a film's shutter at 180 degrees, 60 a second); the clods' albedo
        // EarthDotsClodAlbedo (soil, damp, under the ground's dust's EarthPartsAlbedo).
        // (p226b) Its powder lit as the air's dust (the dust's albedo, the smoke's phase function, the sky all round), where
        // session 514 lit it as a dull lump's face, and the clods and the powder they carry counted in the sun's light
        // (lvsum.comp, lightvol.comp: spikes shade themselves, the smoke and the ground), and EarthDotsSpread 2 (from 1):
        // session 514's fan of dots was dark grey gravel against the light dust they became. (p226c) The scattered light's
        // solve counts them too (difsetup.comp), and the dots take its light where they are (the sun's scattered over and
        // over, the sky's, the ground's and the fire's): with the sky's alone the dense spikes were flat blue-grey cut-outs
        // (session 515). (p226d) A clod in front of the crater shows the camera its side away from the fire: that light on
        // it only as shade, no more than the open sky's (session 517's clods falling back through the fire were embers).
        public static float EarthDots = 1f, EarthDotsSpread = 2f, EarthDotsPowderFaces = 100f, EarthDotsLump = 30f, EarthDotsLeast = 0.75f,
                            EarthDotsShutter = 0.008f, EarthDotsClodAlbedo = 0.15f;
        // (p230, 2026-12-18) SeaDots: a blast at sea's flying drops (p173's parcels) drawn as dots and streaks over and under the
        // smoke's picture as an explosive's earth is (earthdots.hlsl: each parcel its drops' faces, SeaPartsOptic of them
        // stopping light, spread over SeaDotsSpread times its share of the half sphere's angle from the blast or one lump as
        // large as its faces, and all their light scattered as the air's water scatters it: lit by the sun through the smoke's
        // phase function and by the scattered light's solve, which counts them), and not laid into the cells' picture; the
        // mist they shed or splash up stays the air's. 0: the cells' share of them alone, as until p230: session 513's 100 kg
        // a metre under the sea rose as a soft white column, where photographs of mines going off in shallow water (Wikimedia
        // Commons, "Explosion of an underwater mine.jpg") show a crown of thin white jets with sharp ragged tips.
        public static float SeaDots = 0f, SeaDotsSpread = 2f;
        // (p230b, 2026-12-19) SeaDotsWhite: a thick parcel of the sea's drops scatters its light over and over inside itself:
        // the share e^-(tau (1 - g)) of its light its drops' own (all of it in p230) and the rest a white matte lump's face of
        // this albedo, as a cloud's edge is (0: as p230). SeaDotsStretch: a jet's parcel drawn out along its way, its drops
        // spread along the jet over so many s of its flight (its dot's area kept; 0: round, as p230). DotsOcclude 1: the dots
        // (an explosive's earth's and the sea's) hide those behind them (two passes, four bins of depth: earthdots.hlsl), each
        // its light times 1 - e^-t let through by those in front; 0: their light added up in no order, their mean where they
        // overlap (p226 to p230). Session 523's sea dots came out dark grey-brown confetti, at 35 to 50% of the column's light.
        public static float SeaDotsWhite = 0f, SeaDotsStretch = 0f, DotsOcclude = 0f;
        // (p254, 2026-12-19) SeaFlakes: a blast at sea's water (p173's parcels) drawn as the camera sees it at the picture's own
        // pixels, SeaFlakesSS samples a pixel across (one where that is more than SeaFlakesBudget samples), each parcel as
        // SeaFlakesPer flakes that hide what is behind them, the nearest kept by a z-buffer of their own (seaflakes.hlsl), the
        // march stopping at them as at the host's surfaces (seaflake.comp) and the parcels left out of its picture (still in
        // the light's: they shade themselves, the sea and the smoke). A flake: the parcel's drops' faces (SeaFlakesFaces of
        // 1.5 m / (rho d)) shared out among its flakes, no larger than SeaFlakesMost of its room (its share of its cell's water's
        // room) and none under SeaFlakesLeast samples round (one smaller drawn at that size with the chance of its share), set
        // a normal spread of SeaFlakesSpread of the room about the parcel, the spread drawn out along its way by SeaFlakesAlong
        // s of its speed and the flake itself across the picture by SeaFlakesDrawn s of it; thick to the light, white and
        // matte, where its cell's drops would be over SeaFlakesThick cells. Drawn in a part of the picture round the blast, at
        // most SeaFlakesWide times the cube root of the charge's kilograms round and SeaFlakesHigh times it high (and the wind's
        // drift; as far as its water has flown by then: SprayParts.FlakeBox). SeaFlakesSeaAlbedo: the sea's, under the sun, for
        // the light round a flake outside its home window. 0: the march's picture of the parcels' cells (2 m and more), as until
        // p254: session 588's soft white bush of streaks. SeaFlakesFaces 3: a falling parcel's drops are held to 6 mm (the
        // largest that fall whole), where a spray's light is its spread of sizes' (a Sauter mean some 2 mm): with their faces
        // as drawn (1), the column's outline was covered about once over and showed, through its gaps, the splash's fine water
        // dim and tan in its shade (session 591); 3 closes the core (592). SeaFlakesPer 16: finer grain, the flakes less like
        // balls (592).
        public static float SeaFlakes = 1f, SeaFlakesPer = 16f, SeaFlakesSS = 2f, SeaFlakesBudget = 8.5e6f, SeaFlakesFaces = 3f, SeaFlakesMost = 1f,
                            SeaFlakesLeast = 0.7f, SeaFlakesSpread = 0.6f, SeaFlakesAlong = 0.03f, SeaFlakesDrawn = 0.06f, SeaFlakesThick = 3f,
                            SeaFlakesWide = 30f, SeaFlakesHigh = 55f, SeaFlakesSeaAlbedo = 0.06f;
        // (session 615, 2026-12-28) SeaTuft 1: a flake is a torn tuft of spray, SeaTuftGrain samples its finest grain, SeaTuftShare of its radius its grain where that is more, SeaTuftLong times as long as
        // wide along the way of a fast one; lit as the face of the water about it. 0: a round lump with a face of its own (popcorn) (SeaFlakesDrawn 0.03 until then).
        public static float SeaTuft = 1f, SeaTuftGrain = 2.2f, SeaTuftShare = 0.16f, SeaTuftLong = 3f;
        // (session 615) SeaStrand: a parcel strung out along its throw by this much of the speed it left at for its time since, no more than SeaStrandMost m; its water no thinner than SeaStrandThin
        // kg/m3 where it is alone. 0: round. SeaJoin: s a crash's splash waits for more of the same wreck to go up beside it, thrown then as one (0: each its own, the eight last kept).
        // SeaPartsFor: kg of TNT from which a splash has all its parcels (0: every one has).
        public static float SeaStrand = 0.06f, SeaStrandMost = 8f, SeaStrandThin = 8f, SeaJoin = 0.1f, SeaPartsFor = 300f;
        // (session 624) SeaStrike: what a piece of a wreck brings with it as it strikes the sea, this share of its motion's energy as so much TNT (4.2 MJ a kilogram): a battleship's shells, 1.2 t at
        // some 450 m/s, throw columns 45 to 60 m high (a rule of thumb, no measured figure was found), as the Navy's figures give for a seventh of their energy as TNT. 0: none, as until then: a
        // piece with nothing in it to burn threw no water here, and the particles laid theirs: smooth white lumps, in blocks of dots, lying on the sea all round a crash. SeaStrikeLeast: kg of TNT
        // under which one that falls where no window stands has none made for it.
        public static float SeaStrike = 0.15f, SeaStrikeLeast = 0.03f;
        // (2026-12-29) SeaFray: a strand's drops part across its way by this much of the speed it left at, times the time since (0: a strand keeps its width: icicles by the time it comes down); SeaVeil: how much of a
        // flake of what has parted is water (its faces kept, so that much wider: its price goes as one over it).
        public static float SeaFray = 0.008f, SeaVeil = 0.6f;
        // (2026-12-29) SeaSoft: how far a splash's water is a veil in the end (0: never), coming from SeaSoftFrom to SeaSoftFull of the time water thrown as high as the splash stands takes to its top
        // (sqrt(2 h / g), h = 30 W^1/3 m); SeaSoftWide, SeaSoftLong: how far that is spread, of that height, across and along the way up (a normal's deviation).
        // 1.2 such times later all of it is, spread SeaRainWide and SeaRainLong: rain.
        public static float SeaSoft = 0.8f, SeaSoftFrom = 0.35f, SeaSoftFull = 1.1f, SeaSoftWide = 0.004f, SeaSoftLong = 0.014f, SeaRainWide = 0.01f, SeaRainLong = 0.04f;
        // (2026-12-29) What a blast at sea's flying drops shed as mist falls out of the air by its load: of drops of every size at once x g/kg over SeaMistHang is x / (1 + x t / SeaMistFall)
        // after t s (as dust falls, react.comp): SeaMistFall g/kg times seconds; 0 = it hangs until it dries.
        public static float SeaMistFall = 400f, SeaMistHang = 0.05f;
        // (2026-12-29) The drops wet the air they fall through towards its saturation and cool it by what dries into it: SeaPartsWet m/s times the light their faces stop, m2 a m3 of air, of what
        // is missing a second (Ranz and Marshall's drops of 1 to 4 mm falling at their own speed: 0.8 to 1.05). Without, the dry air of a fair day dried all the mist in seconds, and the air
        // under a falling column, which real spray makes cold and heavy, stayed as light as the rest.
        public static float SeaPartsWet = 0.85f;
        // (2026-12-29) What comes down on the sea faster than SeaPartsSkirtFrom m/s splashes up again: SeaPartsSkirt of its water (all of that 15 m/s over it), at up to SeaPartsSkirtUp of its
        // speed, in drops SeaPartsSkirtDrop m across. The mist of its splash is thrown up to SeaPartsMistUp of the height its speed would take it back to, SeaPartsMistMost m at most. Of a
        // parcel broken too fine to fall SeaPartsFine is mist (1, 0, 0 and 0: as until then).
        public static float SeaPartsSkirt = 0.04f, SeaPartsSkirtFrom = 6f, SeaPartsSkirtUp = 0.5f, SeaPartsSkirtDrop = 0.002f, SeaPartsFine = 0.01f, SeaPartsMistUp = 0.25f, SeaPartsMistMost = 12f;
        // (p254, for tests) SeaFlakesProbe 1: at a blast's 0.5, 1, 2, 3, 4, 6 and 8 s its flakes' samples are read back (slow) and
        // logged, how many are covered and their light (Flight.ProbeFlakes).
        public static float SeaFlakesProbe = 0f;
        // (p255, 2026-12-19) SeaDropsWater 1: a blast at sea's drops (p173's parcels), where the scattered light's solve counts
        // them (SeaDots, SeaFlakes), are water: untinted and absorbing as little as the air's water (Albedo[2]). p230 counted
        // them as p226c does the earth: in the dust's share (its tint) and their fine water 8% absorbed (Albedo[3], the dust's),
        // so the light many scatterings deep in a column came out brown and dark, and the flakes it lit (session 593's foot,
        // the 1,000 kg column brown to its waist, 0: as p230).
        public static float SeaDropsWater = 1f;
        // (p237, 2026-12-19) EarthDotsStretch: an explosive's earth's parcel drawn out along its way (its dot's area kept), the
        // clods it stands for thrown EarthDotsStretch of their speed apart and spread along the finger by its speed now times
        // its age (0: round, as p226; the shutter's streak, EarthDotsShutter, apart). A finger's parcels sit along it as a row
        // of round beads (sessions 514, 532: gravel), where the photographs' spikes are streaks. A parcel stands for the clods
        // of its ring of the crater's floor, whose speeds go as x^(-1/mu): of ln(v_hi / v_lo) ~ 5 shared by the ~250 parcels
        // of a finger, ~0.02 each. Session 535: at 0.12 the beads above the fire at 0.2 s are thin dark streaks fanning out,
        // as the photographs' spikes (0.03 and 0.06 barely lengthen them); the dust later the same; the clods falling back
        // short streaks (the default since 2026-12-19).
        public static float EarthDotsStretch = 0.12f;
        // (p235, 2026-12-18) SeaFoamField 1: the white water a blast at sea leaves on the sea's face drawn from a field over the
        // sea that what the blast does feeds and that fades by itself (SeaFoam.cs, seafoam.comp, seafoamdraw.hlsl), in place of
        // the disc set by the clock (SeaFoamLit: so wide, white at once, greyer by a time, gone by a time, whatever the blast
        // did). The owner, 2026-12-18: "Nothing should have animation, it should be all procedural". Fed by the shock's spall
        // where it lifts the sea faster than SeaFoamSpallLeast m/s (its layer's water as Cole's figures throw it, weighted as the
        // parcels are, SeaFoamSpall of it), the bubble's vent while it throws (its water over the vent's round, SeaFoamVent of
        // it) and the parcels of water as they come back down on the sea, each its water times (its speed / SeaFoamHit m/s)^2, no
        // more than SeaFoamHitMost times; no more than SeaFoamMostKg kg a square metre (the bubbly layer is only so deep);
        // SeaFoamKg kg of churned water a square metre whitens 1 - 1/e of the sea; its fresh foam fades over SeaFoamFresh s,
        // SeaFoamKeep of what it loses staying as aged lace that fades over SeaFoamOld s; the field drifts at SeaFoamDrift of the
        // wind (the sea's surface drift); SeaFoamCells texels across SeaFoamSpan times the splash's reach each way; let go once
        // faded or after SeaFoamLife s. Its patches, whiteness and gaps are SeaFoamLit's (SeaFoamPatch, SeaFoamWhite,
        // SeaFoamAged, SeaFoamGaps, SeaFoamGapsAged). SeaFoamMake 1: the field made with every blast at sea's parcels (SeaParts),
        // drawn or not, so that a test can set it against the disc in one film (abTune SeaFoamField).
        // (p235b, 12-19) The spall and the parcels weighted by (v^2 - SeaFoamSpallLeast^2) / SeaFoamHit^2 (past the least speed
        // that draws air under at all: no hard edge where it starts), SeaFoamHit 5 m/s (10 before: the spall's white disc lay
        // under the dome of spray from a second on, session 526); each parcel's water laid as a round spot, a Gaussian of sigma
        // SeaFoamLand of how far out it came down (its drops spread the more the farther they fly), no less than
        // SeaFoamLandLeast texels (laid in a point, session 526's field was salt); the churned water spreading at SeaFoamSpread
        // m2/s (the eddies of the sea's face). (p235c) The column's shadow on it beyond its light window's sides too (where the
        // way to the sun enters the window: seafoamdraw.hlsl). The default since 2026-12-19: in session 527's film (s100, run_s527)
        // the disc's white ring 2.2 of the column's widths across at 0.3 s and gone grey by 6 s, the field's lying under the
        // dome until it rains out and then a ring of mottled white water two of the dome's widths across, white to 60 s.
        public static float SeaFoamField = 1f, SeaFoamMake = 1f, SeaFoamCells = 256f, SeaFoamSpan = 6f, SeaFoamSpall = 1f, SeaFoamSpallLeast = 0.5f,
                            SeaFoamVent = 1f, SeaFoamHit = 5f, SeaFoamHitMost = 4f, SeaFoamMostKg = 50f, SeaFoamKg = 2f, SeaFoamFresh = 5f,
                            SeaFoamOld = 40f, SeaFoamKeep = 0.5f, SeaFoamDrift = 0.03f, SeaFoamLife = 300f,
                            SeaFoamLand = 0.2f, SeaFoamLandLeast = 1.5f, SeaFoamSpread = 0.1f;
        // 1 = the far pass's picture (the windows past the near pass's seven) is laid into the near pass's where its smoke
        // lies along each ray (view.comp farLay: the mean depth of the opacity it gave the pixel, and its spread, written by
        // the far pass); 0 = as before, behind all of the near pass's smoke. Written 2026-12-05 (p128) after the owner's
        // picture of a crash at the pad: a fire's black column in the foreground cut off flat where it rose out of its fine
        // window into the coarser one round it, which had gone to the far pass, and the pad's white cloud 300 m further off
        // drawn over it above that line.
        // (FarDepth 1 the default since p131, 2026-12-05: session 203's thrown blast (lx) drawn with the far pass laid in at its depth came to the one-pass picture closer from 18 s (0.88 against 2.09 grey levels at 30 s), no further in the launch or the far pad blast, at no frame cost seen.)
        public static float FarDepth = 1f;
        // For tests: at most so many windows in the near pass (1 to 7), the rest in the far pass (p128, 7 = as always).
        public static float PassMost = 7f;
        // (p210, session 430) 1 = the far pass leaves a near window's box alone only where a far window of its frame with
        // coarser cells meets it (Flight.Draw's leave): only that one holds a copy of its smoke there (Window.TakeFrom).
        // 0 = wherever any far window of its frame has coarser cells, as since 2026-11-30: a trail window of the standing
        // frame, 8 m cells and its floor at 520 m, made the far pass leave the standing 2 m and 4 m windows' boxes on the pad
        // alone, and with them every far window's smoke in them, a crash's beside the pad too, which no pass drew there: the
        // crash's column cut straight at the standing 4 m window's east face from 15 s (session 429's e110f, run_s429c).
        public static float FarLeaveMeets = 1f;
        // (p211, session 431) The picture's two passes drawn as one where their windows meet. PassJoin 1 = a window goes to
        // the near pass only with every window drawn in front of it where they meet, and theirs, or waits for the far pass
        // (Flight.JoinPasses); 0 = the nearest seven, nests at one distance, as before. CrossPass 1 = the far pass leaves
        // each near window's box alone to the far windows drawn behind it there, of any frame, and to those alone (a mask a
        // box, view.comp), not one of its frame and cells (no copy: drawn both, as before), and windows take each other's
        // state across the passes as within one (Flight.DrawnBefore); 0 = as before (every far window left each near box
        // of a far window's frame with coarser cells alone, FarLeaveMeets; two frames' windows split between the passes
        // took nothing from each other and were drawn over each other). FaceHeld 1 = a near window fades into no clear air
        // at each face that a far window leaving its box alone holds on past, the whole of it (View.Draw: a flag of 2);
        // 0 = it fades there unless that window holds it on past every face (p128d), as before. Session 429's e110f: the
        // crash's windows in the far pass from 12 s, the standing 4 m window holding the crash's column as taken before
        // (4.5 kg of soot) drawn over the crash's own (4.1 kg), then from 15 s the crash's cut out of the standing windows'
        // boxes (FarLeaveMeets 0); session 430's e110f1 (FarLeaveMeets 1): no cut from 16 s, the column drawn twice.
        public static float PassJoin = 1f, CrossPass = 1f, FaceHeld = 1f;
        // (p214, session 450) 1 = of the windows awake, the nests the camera sees nothing of (every box of the nest wholly
        // outside the view's pyramid, Window.Unseen) are ranked for the picture's two passes after every nest it sees some
        // of, the follower's included, so that they take a place only if one is left (Flight.ByNearness, JoinPasses); 0 =
        // by nearness alone, as before. With more windows awake than the passes' fourteen places it was the farthest that
        // waited, whether seen or not: session 449's tf at 60 s, the six windows round the pad drawn below the picture's
        // foot, and the four newest trail windows under the climbing rocket's, of 8 and 16 m cells, not drawn at all.
        public static float UnseenLast = 1f;
        // (p244, 2026-12-19) 1 = a window whose whole nest the camera saw nothing of at the last picture, in a view widened
        // by UnseenWiden (the tangents of its half angles so many times as large: Window.SeenWide, set in Flight.Draw), with
        // nothing feeding it, is stepped only when its owed time would pass its longest step by the next frame (and out of
        // the turns then: Flight's windows' state). No step is dropped, so its air keeps the game's time; it is stepped and
        // lit a half to a thirty-second as often as before, and its jerks are seen by nobody. The camera's next look at it
        // finds it at most one longest step behind, made up in the next frame. 0 = every window as before. (Session 557's
        // launch at 30 s, the camera 400 m from the rocket 4 km up: of its 20 windows, the nine on the ground below, the
        // pad's chain, a burning wreck's and two blasts', and most of the trail's, among the 9 to 10 stepped every frame;
        // the steps 22 of the card's 31 ms, the lightings 8.)
        // (Off since session 566: all its saving was in the windows on the ground, whose smoke it changed, p244e; on again
        // when the air's mixing no longer goes by the length of its steps.)
        public static float UnseenPace = 0f, UnseenWiden = 1.3f;
        // (session 613, 2026-12-28) A window with nothing feeding it is stepped no oftener than its smoke, going at twelve metres a second,
        // takes to go so many of the picture's pixels at the box's nearest point, nor seldomer than its longest step, and no more than one
        // such window a frame. Nobody can see so little. A climbing rocket's launch cloud, a kilometre down and more, was stepped sixty times
        // a second in each of its three windows, and with the trail drawn as one body that was most of what a climb cost (0 = off).
        public static float FarPace = 0.4f;
        // (p244c, 2026-12-19) A nest is stepped at its pace only once nothing has fed it for so many seconds (Window.Quiet: a
        // source, a burning fragment's or lump's laying, a take from a window being fed). A blast's own sources last a
        // fifth of a second; its fireball, laid by then, goes on growing and burning for twenty, and paced from 0.2 s on
        // it came out with 40% more soot, half again as wide (session 560, a 1,000 kg blast looked away from): the air's
        // fire depends on the length of its steps (session 561; p245). At 30 s, in 90 s launches the windows round anything
        // burning were fed again and again (takes from fed windows, lumps, brands), and next to none was paced (session 563):
        // 0 since. A window that holds a young fireball is never paced instead (p244d, Flight.Draw).
        public static float UnseenQuiet = 0f;
        // (p244e, 2026-12-19) 0 = a window standing on the ground never paced (Flight.Draw): a launch's pad cloud, unseen from
        // the game's camera following the craft, came out with a quarter to four fifths more of itself over 0.05/m when
        // paced (sessions 559 and 565, six launches of six), the air's mixing going by the length of its steps (session 564).
        // 1 = paced as any other (with UnseenPace 1, what saved 3 to 7 ms a frame in a launch followed by the game's camera:
        // the air's windows alone, session 566, saved nothing).
        public static float UnseenGround = 1f;
        // (p244f, 2026-12-19) 1 = a nest the camera sees nothing of in the view widened by UnseenWiden lit on every fourth of
        // its turns, as a trail window is (Flight's lighting; Window.SeenView); 0 = lit as every other window.
        public static float UnseenLight = 1f;
        // (p246, 2026-12-19) 1 = a blast's burst laid for the share of each window step that falls within it (Window.SetSources),
        // so that all of it goes in at any frame rate; 0 = laid whole in every frame that ended no later than the burst's
        // end, as before (how much of it went in went by the frame rate).
        public static float BurstShare = 1f;
        // (p247, 2026-12-19) 1 = the soot a rocket's exhaust keeps through its plume's afterburning goes from Soot to SootHigh
        // by exp(-SootDa p^2), p the air's pressure over the ground's (Exhaust.SootLeft): next to none left below some 7 km;
        // 0 = by (1 - p)^3, as until then (a kerosene trail black from 4 km up).
        public static float SootBurn = 1f, SootDa = 40f;
        // (p247b) the soot every exhaust keeps above its plume's afterburning (Exhaust.SootHigh, kerosene's 1.2 g/kg since
        // session 572, 12 until then) times this: a test's.
        public static float SootHighMul = 1f;
        // (p253, 2026-12-19) 1 = the drops' light from their size (optical.comp, Tubes.WaterMec): the water condensed on each
        // nucleus, the soot's particles (DropSootN a gram of soot as drawn: Karl et al. 2025's kerosene plume soot, compact
        // particles some 1 um across, five grams of them taking a drawn gram's light) and the air's own (DropAirN a kg, clean
        // sea air's hundred a cubic centimetre); the light a gram of drops of that radius takes by van de Hulst's anomalous
        // diffraction (550 nm, water's 1.333), never less than Lighting.Mec.z (0.35 m2/g, drops some 4 um across: a cloud's,
        // grown on few nuclei). A young contrail's ice grows on the exhaust's soot, under a micron to a micron across, and
        // takes some 2 to 5 m2/g, white where drops drawn at 0.35 left a kerosene trail's soot to darken it. 0 = 0.35 m2/g
        // for all drops, as until then (the default since session 589).
        public static float DropSize = 1f, DropSootN = 5e12f, DropAirN = 1e8f;
        // (p249, 2026-12-19) 1 = the follower and its outer windows follow the flown vessel's free jets' hand-over (Flight:
        // the nozzles' place moved down the jets by the follower's last Window.HandOver, at most FollowJetMost metres), where
        // the grid's smoke begins; 0 = the nozzles, as until then. The follower kept them 0.18 of its height under its top,
        // 105 m over its floor, where a climbing Kerbal X's hand-over 10 to 15 km up lies 37 to 73 m behind them and its cone
        // 16 to 28 m on: the gas was made 3 to 30 m over the floor and left the window at once, taken by the coarser windows
        // only on their beat (the trail in beads 40 m apart, a rocket at 470 m/s on the 8 m window's four frames), and from
        // some 67 s, its cone's middle under the floor, was not made at all (session 573's log; no trail at 70 s, 571).
        public static float FollowJet = 1f, FollowJetMost = 2000f;
        // (p249, a test's) 1 = the log says the follower's free jet a game second apart ("follower's jet:"): its hand-over's
        // distance and height over the window's floor, its cone, the flight speed along it.
        public static float JetSay = 0f;
        // For tests (p175, 2026-12-07): 1 = in each profiled frame, after the smoke's picture is timed, the same picture is
        // drawn again into two textures kept for the flight (not the temporary ones the picture is drawn into) and the
        // sun's shade over the scene into a third, each timed, and the scene's depth texture the picture read is written
        // beside them. Sessions 324 to 327 timed the same held water column at two steady costs, 18 ms and 9.5, flipping
        // every few seconds, with the march's work a pixel the same to the hundredth, the card at the same clocks with
        // nothing else on it, and the game's own picture alike in both (ksp/build/run_s327): the kept textures say whether
        // the temporary ones are what is slow, the shade pass whether the whole card is (0 = none (the profile as before)).
        public static float ProbePasses = 0f;
        // (p177, 2026-12-08) 1 = the picture pass drawn with the program written for the fewest windows that hold its own
        // (view.comp NWIN: packed for two to five, and for seven), 0 = always with the seven windows' one, as until then.
        // Session 334 (a test build written for two): the held water column's picture 7.1 ms on the card where the seven
        // windows' took 9.5, and dear (the driver compiling the program behind the game) 16 to 19 s of 150 where it was
        // 79 to 97 (session 333).
        public static float ViewByCount = 1f;
        // For tests (p178, 2026-12-08): 1 = each new combination of the picture pass's program, the counts and switches among its
        // values and the formats of its textures and targets told in the log ("draw key"), to set beside the graphics driver's
        // compiling (SmokeView.TellKey, 0 = none).
        public static float DrawKeys = 0f;
        // For tests (p178b, 2026-12-08): 1 = each value and volume the picture pass's program is drawn with kept with the time it
        // last changed; one that held still for 3 s or more and then changes told in the log, and every 20 s which changed and
        // how often ("value watch", Kernel.WatchDrawn, 0 = none).
        public static float ValueWatch = 0f;
        // For tests (p178b): so many seconds after a flight's first picture the near pass is drawn with what it was set with
        // then, nothing set on it anew but the scene's depth (0 = never); and between ViewPauseFrom and ViewPauseTo seconds
        // after it, not drawn at all (the picture one of no smoke; 0 and 0 = never). Does NVIDIA's driver build the picture
        // pass's program again, at the same times after each blast (sessions 332 to 336), for what the mod hands it, or by
        // its own reckoning from when the program was last idle?
        public static float ViewFreeze = 0f, ViewPauseFrom = 0f, ViewPauseTo = 0f;
        // For tests (p178c): the picture pass's values of these groups drawn with their lowest bit turned over every other
        // frame, so that the graphics driver cannot take them for constants (SmokeView.GroupOf): 1 the switches, counts and
        // settings, 2 the windows' own values, 4 the scene's (the light, the foam, the sizes), 16 (p179b) the volumes' edge
        // modes, 8 (p185d) the camera's, the frame's and the detail's (the driver's "fast mode" folds the camera's in at a
        // hold, session 349); added up; 0 = none.
        public static float ViewJitter = 0f;
        // For tests (p179): with ValueWatch 1, so many seconds after the picture pass's first draw in a flight every value it
        // was drawn with is written to the log once ("value dump"; 0 = never); and ViewBake 1: a near pass of two windows
        // drawn alone is drawn with view_nwin2_bake1, packed with a dump's switches, counts and settings as constants
        // (p179b: ViewBake N, view_nwin2_bakeN, from kgen's bakes/bakeN.json).
        // (p180) The picture pass drawn with its release programs (view_release, view_nwin2_release ...): packed with the
        // values a release never changes as constants; 0 = the generic programs. Set aside by itself for the game when a
        // value set differs from its constant (the log: "release programs set aside").
        public static float ViewRelease = 1f;
        public static float ValueDump = 0f, ViewBake = 0f;
        // (p184, for tests) Which pass ViewBake's bake draws: 0 a near pass drawn alone, 1 the near pass over the far one, 2
        // the far pass (p185: 3 every pass); with the bake of the generic program's count of windows (view_nwinC_bakeN,
        // view_bakeN for seven).
        public static float ViewBakePass = 0f;
        // (p185c) The near pass drawn over the far one with seven windows and no flames, fragments' fire or boxes left out
        // drawn with view_nof_release, the seven windows' release program with that pass's switches and those counts packed
        // in too (View.Draw); 0 = with the release program of seven windows, as in p185.
        public static float ViewNof = 1f;
        // (p185e) The near pass drawn alone with no far pass behind it, its shadow its own and no trail, flames, fragments'
        // fire or boxes left out drawn with its count's view_nwinC_alone_release (view_alone_release for seven): the release
        // program with that pass's switches and those counts packed in too (View.Draw); 0 = with the release programs, as in
        // p185. Session 351: a launch's frames 16% the cheaper from 5 to 15 s.
        public static float ViewAlone = 1f;
        // 1 = a follower's outer windows are the standing window's own, shared, until one of them would move with it
        // (ShareLead seconds of the vessel's speed ahead), and only then copied into windows of its own (Flight.PartOuters);
        // 0 = made at once in the very boxes of the standing window's, as until 2026-12-04, where until they first climbed
        // they held a copy of the same smoke, stepped and lit for nothing (ksp/build/run_s174, sh_m2: 13.2 s to 16.4 s for
        // the 7 m one, to 20.5 s for the 14 m one, about 1.2 ms each of the frame's 16 or so of smoke work). p83; 1 the
        // default since session 175 (p88: the card's smoke work at 18 s 14.2 ms against 18.0 at low, the smoke held the
        // same within the flights' scatter, no blot near a parting).
        public static float ShareOuters = 1f;
        // 1 = a window moves only in a frame it is stepped in (Flight: one owed less than a step is not Due, and the
        // standing window and the follower follow only when Due); 0 = as before, when above 72 frames a second a window
        // could move in a frame it was not stepped in and be drawn a cell off for that frame (never at a test film's 60;
        // 5,006 such moves in the films flown at a step rate of 30). p85, 2026-12-04; 1 the default since session 175
        // (p88: filmed at 120 frames a second, 181 of 458 moves in frames without a step and 14 one-frame blots, against
        // none and 1).
        public static float MoveOnStep = 1f;
        // 0 = windows and blasts on another world than the craft's are dropped (Flight.Frame); 1 = as before, when the pad
        // windows left on Kerbin were still stepped and lit over Duna and, being the finest, set the frame
        // the picture was drawn in, ten thousand million metres off: the Duna crash's smoke made and not drawn (session
        // 169, d_duna, 22 to 34 s). p86, 2026-12-04.
        public static float KeepOtherWorlds = 0f;
        public static float ShareLead = 0.8f;
        // How much of the outer window's pressure slope a window inside it feels (forces.comp uOutPres). 0 = none.
        // Tried at 1 on 2026-12-02 against the ring of wind round a climbing rocket, which it did not stop (the lid
        // was that ring's cause, see TopLid). Put on a step late it is a loop between the windows with a gain of its
        // own: with the tops open, at 30 steps a second 8 to 15 MN of downdraught through the pad's windows and 240 kg
        // of white smoke left in the standing window at 29 s, at 120 steps 23 MN up in the 8 m windows
        // (ksp/build/run_s145); at 0 the jet's own 1.1 to 1.5 MN and 0.3 MN at the pad, 1216 kg at 30 steps and 782 at
        // 60; at 0.5 the same wind, 1131 and 713 kg (run_s146).
        public static float OuterPressure = 0f;
        // 1 = an engine whose exhaust is smoke has its flame core drawn even while the host draws its own flames: the
        // smoke comes out of the end of a flame as wide as itself, where it began as a blunt column 25 m under the nozzles
        public static float SmokyCores = 1f;
        // How fast the fuel and air in one cell burn: in this many times sqrt(2 x cell / g), the time buoyancy takes
        // to turn the cell over (0.4 s for a fire window's 0.8 m smoke cells, 0.8 s for a blast window's 3.25 m); 0 =
        // twelve times a second whatever the cell, as until 2026-11-25 (FluidSim.MixTime).
        public static float MixTime = 0f;
        // The same in the finer windows a fire gets, and only there (0 = as everywhere else). Written 2026-11-30, for
        // trying: with the heat mixed there (Mix) a pad fire's column is a real fire's heat from 9 m up, but 1,500 K over
        // the air's in its first metres where a real fire's middle is 850, and so 40% too fast: all the pool gives off
        // burns in the cells on the ground, twelve times a second, where a real pool's vapour burns as it meets air
        // on the way up, over the height of the flame.
        // Flown 2026-11-30 (run_s115, the fast part's heat over the air's at 2.4, 5.7, 9 and 12 m; a real fire: 850 K):
        // none 1,510 1,240 1,070 860; 0.5: 1,290 1,110 970 790; 1: 1,210 1,070 890 730; 2: 930 860 780 650, the middle
        // rising at 8, 17, 23, 28 m/s where a real fire of that pool has 11, 16, 20, 24, and a flame to be seen at the foot.
        public static float FireMixTime = 2f;
        public static float FollowerSettle = 0.5f;          // seconds a new follower's windows are drawn after the standing chain's where they overlap (Flight.Rank)
        // 1 = of the windows of one cell size and frame that hold a point, the picture draws the one the point lies deepest
        // inside (view.comp uSameDeep); 0 = the first in the order, the follower's, as until 2026-12-03. Each window has its
        // own light and lumps, both poor near a face that cuts through smoke, and the follower's outer windows were drawn
        // down to their floors, which climb through the pad's cloud: at each climb of a cell a band of the cloud changed its
        // light and lumps in one frame (the owner, 2026-12-03: "The shadows glitch a lot on the smoke"; ksp/build/run_s168,
        // f60_fade2, shade_glitch.py). SameBand: smoke cells of difference in depth over which two such windows are blended
        // (0 = none; over 2 they would be blended wherever two boxes a cell apart overlap). p74. Flown 2026-12-03
        // (ksp/build/run_s170, move_map.py): in the frames the follower's coarsest window climbed, the 1% of the picture
        // that changed most changed by 3.9 grey levels more than in frames with no window moved (the most 8.7, and three
        // pops of five times the frames round them) without it, 1.1 with it (the most 2.0, no pops); at the low level 2.6
        // against 1.7 (SameBand 2: 1.3).
        public static float SameDeep = 1f;
        public static float SameBand = 0f;
        // 1 = every frame each lit window's volumes are read back (without waiting) and whatever in them cannot be is
        // told to the log: not a number, infinite, below nothing where nothing is the least, a temperature under
        // absolute zero (SmokeLight.Probe). For the navy blots that stand in the low level's smoke for one frame, red
        // gone altogether (ksp/build/blot_scan.py, 2026-12-03). A measuring tool: slow, never for play. 0 = off.
        // 2 = that, and the cells of the smoke's extinction, the sun's depth and the surface's light that jumped up or
        // dropped by over three times since the window's last reading (p76).
        public static float Probe = 0f;
        public static float ProbeJump = 3f;                 // Probe 2: a cell this many times over or under its last reading is a jump (p80b)
        // (2026-12-19) LightDump 1: when a test writes the fields (fields = true), each window's light too, at the end of its
        // next solve (SmokeLight.WriteDump: "light written" in the log), for the research folder's ksp/build/light_check.py:
        // how much of a fire's light the solve gives the smoke and the air round it. A measuring tool: slow, never for play.
        public static float LightDump = 0f;
        // (p238, 2026-12-19) LightSolid 1: the fire a solid cell holds a copy of (react.comp's SolidFill: a cell of ground
        // keeps the open cell's over it, for the advection to read) does not glow in the light's solve (difsetup.comp), the
        // copy's smoke still counted as before. A window on the ground stands on a floor under the lowest ground in it (p232
        // sinks it farther), and the cells between are solid: session 536's light dump, 100 kg of TNT on the grass, the
        // window's floor 4 m under the blast, had a fifth of the fire's light at 0.2 s in the two cells under the ground,
        // and the blast's lamp (glow.comp: where the light going 45 degrees down and level comes from, Lights.cs) stood 1 m
        // under the ground for the fire's first second in every such flight (the log's "-1 m up"). Unity's lamp under the
        // ground lights none of it: a blast at night lit the buildings round it and left the ground round it dark. (Default
        // since session 542: the lamp 1 m up where it stood 1 m under, the pictures changed only at the fireball's foot.)
        public static float LightSolid = 1f;
        // (p239, 2026-12-19) ShadowSun 1: the smoke's shadow on the game's scene takes away only the share of the scene's light
        // that the game's own sun gives it just now, against the share it gives with the same lights and the sun overhead: the
        // floor ShadowAmb with the sun high, no shadow once the game's sun has set (Window.GroundSunScale). Until now the floor
        // was ShadowAmb at every hour, and at night (the smoke's light holds the sun 0.03 over the horizon, PrepareLight) a
        // blast laid a band as dark as by day from its foot across the ground to the picture's edge, the shadow of a sun that
        // had set: sessions 536 to 540, the grass in it at 8 of 255 in green against 27 round it. Only the picture reads it.
        // (Default since session 542: the band at night gone, 0.29 of the grass round it to 1.00; with the sun 4 degrees up
        // 0.33 to 0.87, at 15 degrees 0.37 to 0.64, as the game's own ground light goes; by day no change.)
        public static float ShadowSun = 1f;
        // (p239) The game's sun's part of a level ground's light over its ambient's, with the sun overhead, is this times the
        // luminance of the game's sun light (its colour times its full intensity) over that of RenderSettings.ambientLight; 0:
        // 3.56 whatever the lights, as session 541 read it on the stock game's grass (97.5 sinE grey levels of sun over 27.4).
        // The stock game's lights (session 542's log): the sun 0.9, white, the ambient 0.241 0.249 0.253, 3.64 over it, so
        // 0.98: the ground lit as the lights say, and a player's lighting mods followed.
        public static float ShadowSunGain = 0.98f;
        // (2026-12-06) 1 = a trail window's light warm-started from the window it copies (SmokeLight.WarmFrom), and a merged
        // trail window's first lighting a frame's sweeps twice over, lit at every turn while the two finer windows it was made
        // of still hide it (Window.GentleFirst); 0 = both lit FirstSweeps times over from nothing, as until now.
        // Off for the release: session 262's lh3 against lh2 showed no gain (the frames with a trail window made or merged
        // 24.3 ms on the average with it, 23.5 without; the middle frame 20.7 and 18.6).
        public static float TrailLightCopy = 0f;
        // (p213, session 449) 1 = the trail window KeepTrail has just made takes its smoke at once, and is not one of the
        // pair it merges to stay within S.TrailWindows while another pair can be merged (Flight.MergeOldest); 0 = it takes
        // its smoke later in the frame only, once the windows have stepped, and it may be merged before then, as before.
        // The pair furthest from a camera on the ground, which is merged first, is the newest:
        // the merged window took the new one empty, took its emptiness again at each of its own steps while it went (a
        // window on its way out is not stepped, nor filled), and each coarser window took the gap from it in turn. A
        // Kerbal X seen from the ground at 60 s: the trail a string of beads 530 m apart from 2.5 to 15 km up, the 64 m
        // trail window's layers empty for five cells in every nine.
        public static float TrailFreshKept = 1f;
        // (p213b, session 450) 1 = a trail window merged away goes on taking the follower's coarsest window's smoke where
        // they meet until it goes, a second later (Flight's hand-overs); 0 = it holds what it held when it was merged, as
        // before. With one or two trail windows (the low settings) p213 still merges the window just made when nothing
        // else can be, and its box is the one the rocket is climbing through: session 450's l1 at 60 s, the 56 m trail
        // windows empty for one or two cells in every five or six.
        public static float TrailGoingFilled = 1f;
        public static float FirstSweeps = 8f, FirstGathers = 4f;   // a new window's first lighting: so many times a frame's sweeps, the light gathered so many times (Window.SolveLight)
        public static float TrailAbove = 0f;                // 1: the standing chain's coarsest window reads the trail window over its top as its outer window (off until flown)
        public static float PoolByMass = 1f;                // 1: a burning pool's fuel is so many kg a second whatever the gas over it; 0: a share of that gas, as until 2026-11-25
        // A building coming down (Lab.Blast, Cause.Collapse): kg of dust thrown into the air for each cubic metre the
        // building took up, coarse and fine together. Its concrete is some 200 kg to the cubic metre of building, and a
        // collapse grinds a part in a thousand or so of that fine enough to fly, in about as much air as the building
        // held: a tenth heavier than the air round it, which keeps the cloud on the ground while it runs out. Until
        // 2026-11-30 only what hangs was laid, 4 g: a weightless heap that rose like smoke. (Flown at 0.5 and 0.15,
        // ksp/build/run_s102: at 0.5 the cloud lay as a flat slab for all of its first twenty seconds; at 0.15 its
        // front rolls up into lobes as it slows.)
        // (Still 0.15 now that the source lays what it is given, Tune.CollapseByMass, 2026-12-02: the assembly building,
        // the cloud this was judged on, is given 229 t in its three clouds, and its window held 207 t six seconds on,
        // counted cell by cell: ksp/build/run_s115, v_building10. For a hall that size the old source was near right.)
        public static float CollapseKg = 0.15f;
        // Dust over what hangs (DustHang, g/kg) falls out, the heavier the load the faster (react.comp): g/kg times
        // seconds, 0 = never.
        public static float DustFall = 4000f, DustHang = 2f;
        // What is seen of a load of dust: all of it while it is light, and no more than this, g/kg, however heavy (the
        // coarse part carries the weight and hides next to nothing: optical.comp). 0 = all of it, as until 2026-11-30.
        // (Flown at 6, ksp/build/run_s102 and run_s103: a building's dust was umber, its lumps' hollows black, where at
        // the 1 to 2 g/kg it was laid at before it is the tan of concrete.)
        public static float DustSeen = 2.5f;
        // 1: a building coming down drives its air out as a jet along the ground, all round its foot (Window.Feed);
        // 0: out of a ball at its foot, as until 2026-11-30.
        public static float CollapseJet = 1f;
        // 1: a building coming down adds the dust it was given, kilogram for kilogram, and leaves the heat and the fuel
        // of the air it comes down in alone (Window.Feed, react.comp); 0: its disc is set to the load of the building's
        // air, as until 2026-12-02 (which laid 54 t on a launch pad whose tanks were given 2.7: ksp/build/run_s121).
        public static float CollapseByMass = 1f;
        // 1: the room a fallen building's dust is reckoned from is no more than the ground it really stood on allows
        // (Lab.Blast, Razing.Area): a tank 44 m long and 6 wide is not a hall 44 m square (0: as until 2026-12-02).
        public static float CollapseShare = 1f;
        // ((0.14.4), 2026-12-29) What comes down from a height z lands with that fall in it, and lands later the higher it stood: the breaking,
        // and with it the dust, grows as the square of the time and is at its most when the top comes down. CollapseRise: the share of a
        // collapse's time by which its dust and the air it presses out have come to their full (0: at once, as until then: the launch pad's own
        // mound, wrecked by the blast over it, laid an even round bank of dust 78 m across beside the fireball from one frame to the next).
        // CollapseRag: how far its dust goes out in tongues, of its radius (0: a circle). And where something burns there the sheet
        // leaves the wind alone: it held the lowest eight metres round a pad's fireball at a walk for two seconds.
        public static float CollapseRise = 0.6f, CollapseRag = 0.5f;
        // Steelwork coming down (a tank, a tower, a pole, a dish: Razing.Steel) grinds nothing: what its fall raises
        // from the ground, this share of a concrete building's dust (1 = as until 2026-12-02).
        public static float SteelDust = 0.1f;
        // (p138, 2026-12-05: session 215, a Hellfire's 8 kg on the runway.) A length of runway is a slab of concrete laid on
        // the ground (Razing.Slab: the runway's End09, Section1 to 4, End27), not a building: a blast's overpressure presses
        // it against the ground under it, and it is not wrecked at five pounds to the square inch as a hall is. Wrecked (the
        // game's ruin, all of a length at once) only where the charge craters it: within twice the crater's radius, a contact
        // burst's in pavement some 0.3 W^(1/3) m (W kg of TNT as Razing.Blast is told it, a charge on the ground already 1.8
        // times its own), and only where that radius is at least SlabCrater, metres (1.5 m: 125 kg told, some 70 kg lying on
        // the runway: a 90 kg bomb on it wrecks its length, a Hellfire's 8 kg scars it and no more). Broken in place it is
        // no heap and lays no collapse's dust: the blast that broke it has laid
        // its crater's (p106, p136), and the game draws its broken concrete. 0 = as before: a slab falls as a building does,
        // to any blast whose five pounds reach it, and its lengths of 70 m are each given a hall's dust (session 215's mz1:
        // 3.4 t in three flat grey clouds 90 m long lying on the runway; mz2, measured 11 m tall, 37.5 t, burying the camera
        // 45 m behind the platform; BD Armory's own blast, mz0, left the runway whole).
        public static float SlabCrater = 1.5f;
        // (0.15.3) the runway and the launch pad's floor stay whole under any blast (Razing.Ground); false: as until then, a length of runway goes where a blast craters it, and the pad with the buildings
        public static bool GroundWhole = true;
        // (p139, 2026-12-05: session 216, BD Armory's RBS-15.) A cruise missile (BD Armory's homing "Cruise": the RBS-15s, the
        // AGM-86B; their part files give the cruise a jet's sound) is thrown off its rail by solid boosters, or dropped, and
        // flies on on a small turbojet (the RBS-15's a TRI 60). The boost leaves a solid motor's thick white trail; the cruise
        // leaves none: a jet's exhaust is clear, without smoke, and its flame is not to be seen by day (VolumetricArmory.Volumes
        // .SayMissiles: BD Armory's own cruise exhaust, a smoke trail for all of its two minutes, stays hidden and nothing is
        // laid). 1 = so; 0 = as before, the cruise drawn as a solid motor's.
        public static float JetCruise = 1f;
        // (p140, 2026-12-05: session 216, a Hellfire skimming the runway.) The old particle engine's patch of an engine's trail
        // begun within 30 m of the ground took its smoke for 45 m from where it began (Site.Feeds), so that a launch's cloud on
        // the pad is one patch and the rocket's trail over it another. A missile going along the ground at 400 m/s so began a
        // patch every 45 m, up to the most there may be (15), the oldest let go as each next was begun: 17 patches and 30 ms a
        // frame on the processor, and its trail at 7 s in clumps 30 to 60 m apart with bare stretches between. Such a patch now
        // reaches as one higher up does, 3.5 s of going (90 m at least there, 45 m here, 2.5 km at most), by the speed of its
        // fastest engine over the ground, times this: a rocket rising off its pad goes over the ground at nothing and keeps
        // its 45 m (0 = 45 m always, as before).
        public static float LowTrailReach = 1f;
        // (p140b, 2026-12-05: session 220, the same missiles from behind their platform.) With p140 a patch begun near the ground
        // reached by the fastest speed over the ground of any engine that had fed it, and took every engine within that: the
        // patch begun as the Hellfire left its rail took its whole trail, the AMRAAM's, and the RBS-15's launch at 7 s and its
        // climb, still fed 11 s on; the billows round the platform came out milky and the RBS-15's column a smooth grey band.
        // Now a patch begun by an engine standing or slow over the ground (a launch's cloud on its pad or rail: under 13 m/s)
        // takes everything for 45 m as before p140; one begun by an engine skimming the ground reaches by its speed, and takes
        // only an engine itself going fast over the ground, low, within 30 degrees of the way its trail began and within 30 m
        // to either side of the line it began along (Site.Feeds, Site.LowTrail). 0 = as p140 was flown in sessions 218 to 220.
        // (p140c, 2026-12-05: session 222, the same from behind.) "Slow" did not pick out a launch: BD Armory's missiles are going
        // 20 to 30 m/s by their first smoke, off their rails, so the patch begun at the Hellfire's launch counted as a trail's,
        // and the RBS-15's launch, along the same line, went into the Hellfire's trail; round the platform still milky. Now an
        // engine's first patch (its trail laid by no patch a moment before) is its launch's, for 45 m, however fast it goes;
        // the patch begun as it leaves that is its trail's; and a trail's patch takes only an engine whose trail it holds
        // already or whose trail goes on out of the patch that was laying it, past where that one reaches: never a launch,
        // and never an engine still in its launch's patch (Site.TrailLeaves). 2 = so; 1 = as p140b was flown in session 222
        // (begun slow or fast); 0 = as p140 was flown in 218 to 220.
        // (p140d, 2026-12-05: sessions 223 and 224.) 3: and a low trail's patch takes a newcomer only if it goes within 30
        // degrees of level, as a trail skimming the ground does (not a missile climbing away off its rail, the RBS-15 at 40
        // degrees), and a patch begun by an engine climbing or diving steeper than that is not a low trail's; and it keeps the
        // young smoke a ship's patch hands on only from a ship whose engine's trail it holds (Site.Keeps): it reached a
        // kilometre and more for that, and took the young smoke of every launch after the first at its rail. Session 225, from
        // behind the platform, unfilmed, three flights each by turns: with 2 the frames from 7.6 to 9.6 s went to 20-22 ms
        // (the old engine 4.4-5.5 of it) and with 3 to 8-16; from 10 to 15 s 3 is dearer (13-19 ms against 7-9: the RBS-15's
        // launch smoke drawn in its launch's fine cells near the camera, as before p140, 17-20 ms there), and from 400 m it
        // shows why: with 2 that smoke was a flat milky streak along the runway's 20 m cells, with 3 separate puffs (3 = so).
        public static float LowTrailOwn = 3f;
        // (p140b) Such a patch's grid turned about the up alone, to lie along the way its trail goes over the ground (Site.Vents):
        // unturned, a trail skimming the ground on a heading between the patch's axes lay across two of them, in cells a
        // hundredth of its length each way. Near the ground a grid was never turned, so that its light stands on the ground; a
        // turned one's does not (Site's lightFloored), and within five degrees of an axis none is turned (0 = not turned).
        public static float LowTrailTurn = 1f;
        // (p140e, 2026-12-05) A patch begun between 30 and 120 m up by an engine going over 60 m/s: its grid turned along the
        // way the engine goes, as one begun higher is (Site.Vents, Site.Adopt). Until then only a patch begun over 120 m up
        // was, "where there is no ground for the smoke to lie on", and near the ground a low trail's (p140b, LowTrailTurn);
        // between the two, neither. Session 225's nq1: the RBS-15's climb at some 38 degrees went into one patch begun about
        // 30 m up at 71 m/s over the ground, in cells of 16.01 x 6.35 x 1.26 m (east, up, north: its trail across two of
        // them), which held the trail on up past 160 m; 2.5 s after the missile went by it was a soft band some 20 m wide
        // over a narrow waist where its launch's patch left off, the older smoke narrower than the younger. A turned grid has
        // no floor (Site's lightFloored): a trail begun 30 m up is clear of the ground, as a low trail turned is not. Session 226:
        // the climb's patch begun 36 to 37 m up, turned, its trail from 400 m 5.7 m across at 10 s and 10 to 11 m from 12 s on
        // (before: 7.8, then 16.5 to 18.8); with TrailLine (session 227) 5.9, 7.1, 6.8, 8.3 m at 10, 12, 14, 16 s, the same frame
        // rates from behind. 1 from 2026-12-05 (0 = as before).
        public static float ClimbTurn = 1f;
        // (p140f, 2026-12-05) A patch begun by a fast engine away from the ground (as p140e's or over 120 m up) takes smoke only
        // within 30 m to either side of the line it began along (Site.Feeds, so Site.Keeps too), as a low trail's does: a
        // trail that leaves the line goes on into a patch begun along its way then. Session 226 (p140e): the RBS-15's climb's
        // patch, turned along the climb, held the cruise after it as well, 370 m across the line, cells 6.35 m across it.
        // Session 227 with both: the climb a slim trail of separate puffs 6 to 8 m across, the cruise crisp in a patch of its own
        // (from behind, a thin trail ending at the missile, where before it was smeared into the climb's column); unfilmed from
        // behind by turns 135, 121, 117 frames a second without and 114, 126, 125 with, the old engine's ms alike. 1 from
        // 2026-12-05. 0 = a fast trail's patch takes all within 3.5 s of its engine's way, as before.
        public static float TrailLine = 1f;
        // (p142, 2026-12-06: the owner's word of 2026-12-05, "all the bdarmory smoke is the previous volumetric smoke version's
        // smoke, not our new smoke engine".) A BD Armory missile's or rocket's motor (VolumetricArmory.Volumes, SayMissiles and
        // SayRocket) is said to the simulated air as a solid motor's nozzle (Lab.Missile: 2,400 m/s, its thrust over that a
        // second), as Rocket Smoke says an engine's: where a window that takes sources holds it, that window lays its smoke; one
        // lit within 0.2 of a window's height of the ground with no such window there is given a small window on the ground
        // under it for its launch cloud (SmokeFlight.LaunchAt, as for a small blast). Wherever the simulated air laid its smoke
        // the frame before (Window.Laid), the old particle engine is given its flame alone; elsewhere (its trail once it has left
        // the window, one fired in the air) all of it, as before. 0 = all of it the old engine's, as before. 1 since session 230
        // (2026-12-06): flown with p142b's fixes, no errors, the launch clouds billowing and shadowing the runway.
        public static float ArmoryAir = 1f;
        // (p142b, 2026-12-06, from session 229's stills.) 1 = a BD Armory motor whose nozzle has left the window that laid its smoke
        // goes on being laid there from where its jet is handed to the grid (Window.SetSources: its hand-over, some 20 m behind a
        // climbing RBS-15's nozzle) for as long as that lies inside the window, while the host lays the trail from the nozzle on.
        // At 0, as first flown, the stretch between the window's last smoke and the host's first was nobody's: a gap in the trail
        // as long as the hand-over, where the window's edge was.
        public static float ArmoryTail = 1f;
        // (p142b) A launch window only for a motor this near the camera (m); beyond, the host's own smoke. A launch cloud a few
        // pixels across does not pay for two windows stepped every frame (about 3.5 ms of a middle frame here: session 229b).
        public static float ArmoryNear = 3000f;
        // (p142b) A jet from something moving, not the craft flown (a missile climbing away), that lands on the ground is laid as
        // the disc there and also, with a share of its gas, as the column it comes down in from the end of its flame: as wide as
        // the jet is there and as fast as the grid carries, with the share that gives the column the smoke a real one holds by
        // the metre (its gas going at the flight speed plus 0.82 of its mean speed over the air, against the column's own). This
        // caps the share; 0 = the disc alone, as before (session 229: a climbing RBS-15 had a flame and, 15 m under it, a
        // cloud, and nothing between).
        public static float SplashColumn = 0.6f;
        // (p142b) 1 = a jet landing on something built (the runway, the space centre's buildings, a launch pad: what a ray down meets
        // first is not a quad of the land's own surface, PQ) raises no dust. At 0, a landing jet anywhere but the launch pad
        // raised GroundDust, 200 g to the kilogram of exhaust: a quarter of the hiding power of a solid motor's smoke on the
        // runway, in grains that send on 0.92 of the light where its alumina sends on 0.999.
        public static float Paved = 1f;
        // (p143, 2026-12-06; the owner's word of 2026-12-05: "all the bdarmory smoke is the previous volumetric smoke version's
        // smoke, not our new smoke engine".) 1 = a BD Armory missile's or rocket's trail out of the windows is this engine's
        // (Tubes.cs: a chain of Gaussian tubes laid along its way, lit by the sun exactly and, for the rest, by the table
        // tools/tubes/tube_table.py made, tube_light.bin), and the old particle engine is given its flame alone. 0 = the old engine's
        // trail, as before.
        public static float ArmoryTubes = 1f;
        // (p144, 2026-12-06) 1 = a BD Armory flare's trail (VolumetricArmory.Volumes.SayFlare) is this engine's too, a chain of
        // tubes laid from the flare on as a missile's is (Tubes.FeedFlare: no jet carries its smoke back), and the old engine is
        // given its flame alone; 0 = the old engine's puffs, as before (and so with ArmoryTubes 0). A flare's pellet (an MJU-7's,
        // 1 by 2 by 8 inches, some 0.4 kg of magnesium, PTFE and Viton) burns in four to five seconds to magnesium fluoride and,
        // with the air's oxygen, the extra magnesium's oxide: some 1.1 times its own mass of white smoke, 100 g a second.
        // ArmoryFlareSmoke is the alumina that hides as much (this engine's white smoke is a solid motor's, 1.6 m^2 to the gram,
        // SmokeLight.Mec.y), laid ArmoryFlareWidth metres round (its Gaussian's standard deviation) as it leaves the flare.
        // (p144b, 2026-12-06, from session 236's stills: the trails 10 to 16 grey levels darker than the sky behind them at 6 and
        // 12 s, a grey rope where photographs show a white one, with 80 g of alumina a second, the smoke's own mass.) A burning
        // magnesium flare's smoke is finer than a motor's alumina: cubes of MgO and grains of MgF2 a fifth of a micron round,
        // whose extinction comes to some 2.3 m^2 to the gram (Mie: size parameter 2.3, n 1.74 and 1.38, half of each), so its
        // 100 g a second hide as 145 g of alumina.
        public static float ArmoryFlares = 1f;
        public static float ArmoryFlareSmoke = 145f;
        public static float ArmoryFlareWidth = 0.4f;
        // (p153, 2026-12-06) 1 = a BD Armory fuel leak (its FuelLeakFX: VolumetricArmory.Volumes.SayLeak) through the air fast
        // enough to break its liquid into a mist is this engine's: a trail of the tubes laid from the leak on (Tubes.FeedLeak), as
        // white as so much water (kerosene's droplets take light out on twice their cross-sections, 3 / (rho d32) to the
        // kilogram: 0.06 m^2/g for a Sauter mean of 60 microns), its smoke fading as the droplets evaporate (Trail.Evap), and
        // BD Armory's own spray hidden; slower, it is a stream that falls (its drops, millimetres across, take minutes to
        // evaporate): BD Armory's own spray, and nothing said to the old engine. 0 = the old engine's puffs, as before (and so
        // with ArmoryTubes 0). LeakStream: m/s through the air below which none of it is mist; all of it is from twice that
        // (a 5 mm stream breaks up at a Weber number of some 12 by 7 m/s, but into drops a millimetre and more across;
        // droplets under 200 microns, a mist that hangs, take some 35 m/s). LeakDrop: the mist's Sauter mean diameter at 100
        // m/s through the air, finer as the inverse root of the speed (airblast atomizing, slowed by the wake the stream is
        // carried into), from half to twice it. LeakEvapK: kerosene's evaporation constant (the d^2 law's, d^2 = d0^2 - K t)
        // at 293 K and an atmosphere, m^2/s (8 (rho D / rho_l) ln(1 + B), B from kerosene's vapour pressure, some 0.1 to 0.2
        // kPa at 20 C), as its vapour pressure with the temperature (exp(-5050 (1/T - 1/293)): its heat of vaporizing, 42
        // kJ/mol) and the air's pressure's inverse: a cold mist high up lasts tens of times as long. A spray whose droplets'
        // squared diameters fall off exponentially (mean d32 / 1.33 squared) takes out light as e^(-K t / that mean): its
        // trail fades with that time constant, 3 to 5 s at the ground. LeakWidth: its width (m, the Gaussian's standard
        // deviation) as it leaves a 20 mm hole, as the hole's root for others.
        public static float ArmoryLeaks = 1f;
        public static float LeakStream = 20f;
        public static float LeakDrop = 60e-6f;
        public static float LeakEvapK = 6e-10f;
        public static float LeakWidth = 0.3f;
        // (p153b, 2026-12-06) LeakSat 1: a leak's mist slows its own evaporating as its vapour fills the air round its droplets
        // (Tubes: each node's share of its droplets' surface still evaporating falls by (1 - S) of the free rate, S its vapour's
        // share of what saturates the air its tube holds at the air's temperature: kerosene's vapour pressure, 0.1 to 0.2 kPa at
        // 20 C, holds some 8 g/m3, and a dense mist near the hole has several times that in drops). 0: each droplet as if alone in
        // clean air, as p153.
        public static float LeakSat = 1f;
        // ((0.14.4)) WakeIn: how fast the wake of a craft a torn tank pours into draws in the air beside it, against the wake's own speed:
        // 0.1 for a jet's edge, about twice that measured in the wakes of bluff bodies (Tubes.FeedLeak)
        public static float WakeIn = 0.2f;
        // (p154, 2026-12-06) ArmoryNukes 1: a BD Armory nuclear explosion (and any the explosions mod makes: Air.LayNuke) is this
        // engine's: its cloud and stem are simulated in a chain of windows of its own (Flight.Nuke, AssignNuke), and the old engine
        // keeps only its flash (the lamp, the blast wave's ring, the Wilson cloud: what is not the air's slow motion); 0 = the old
        // engine's patches, as before. One at a time (a second within NukeLife seconds of the first is the old engine's), and only
        // in air of NukeAir atmospheres or more. Its finest window's cells are its fireball's radius over NukeCells (9.5 m for
        // 1.5 kt in the air, 11.5 m on the ground: a box 600 m high), with NukeLevels outer windows round it, each of cells twice
        // the size, none coarser than NukeTopCell metres (76 m: a box 4.9 km high); they keep its top between NukeTopLo and
        // NukeTopHi of their height as it rises (FollowNukes), the finest let go as the cloud reaches its sides.
        // Its cloud rises on NukeHeat times the old engine's heat (0.564 of the yield: Site.Nuclear's rise, set by Glasstone and
        // Dolan's 2.17), laid in NukeBurst.Work's two balls: its fireball as large as it grows, NukeT kelvin over the air, and the
        // warm air round it, NukeShellT over the air, from NukeShellIn of the outer ball's radius inside it, both made over the
        // time a front going NukeOut m/s takes to the outer ball's edge. The fireball carries NukeWhite g/kg of the bomb's debris
        // (white) and NukeBrown g/kg of the nitrogen oxides its heat makes of the air (dust, tinted NukeTint of the way to their
        // brown), and on the ground NukeDust g/kg of its crater's earth; its afterwinds draw NukeStem tonnes of dust a kiloton (as
        // dirty as the burst is low) into its stem, falling off as e^(-t/NukeStemTime), from a disc on the ground NukeStemWide
        // fireball radii round. In its windows the air's state goes with height (NukeStrat: its stability, as the game's air
        // has it, react.comp), and clear air loses NukeCool of the general cooling (none: air gives off next to nothing; the
        // general rate is a fire's smoke's).
        public static float ArmoryNukes = 1f;
        public static float NukeCells = 7f;
        public static float NukeLevels = 3f;
        public static float NukeTopCell = 128f;
        public static float NukeLife = 600f;
        public static float NukeAir = 0.02f;
        public static float NukeHeat = 1f;
        public static float NukeT = 2500f;
        public static float NukeShellT = 400f;
        public static float NukeShellIn = 0.55f;
        public static float NukeOut = 250f;
        public static float NukeWhite = 3f;
        public static float NukeBrown = 4f;
        public static float NukeDust = 40f;
        public static float NukeStem = 300f;
        public static float NukeStemTime = 12f;
        public static float NukeStemWide = 1.5f;
        // (its skirt: the dust its front lifts along the ground, tonnes a kiloton, over its first seconds, the front taken as going
        // m/s from its fireball's edge out to where it still squeezes the air by some 4 kPa, as the old engine's skirt goes)
        public static float NukeSkirt = 30f;
        public static float NukeSkirtTime = 3f;
        public static float NukeSkirtSpeed = 400f;
        public static float NukeStrat = 1f;
        // (p172i, 2026-12-07) 1 = every window's air goes with height as a nuclear cloud's does (react.comp, p154): its
        // temperature, pressure and water vapour at each cell's own height, from the game's air round the window's middle,
        // without NukeStrat's stability; 2 = with that too. 0 = one state for the whole window, the air's at its middle, as
        // before: two windows one inside the other then held the same air at different states (round a blast at sea the
        // 4.5 m window the air 144 m up, the 9 m window round it the air 288 m up), and the smoke and water handed between
        // them went by their excess over each one's own. The base surge's saturated air came into the 9 m window 0.3 g/kg
        // short of its saturation there and its spray was gone within a cell: 0.08 g/kg at the 4.5 m window's wall, 0.000 a
        // cell out, the vapour 0.08 g/kg up and the air 0.19 K colder there (ksp/build/run_s313, zb1 at 16 s); the same at
        // every face between two windows of different heights that white smoke or water crosses.
        // (since p172i, 2026-12-07, session 314: OneAir 2 (was 0): the sea blast's spray carried on through the 9 m window's walls (its cuts 9 to 1) and the launch's ground cloud keeping its white as it rises (99 kg 25 to 50 m up at 20 s, was 27), at no frame cost; METHOD.md p172i)
        public static float OneAir = 2f;
        // (p158, 2026-12-06) 1 = a nuclear cloud's windows have a lid for a top (FluidSim.TopLid, as every window had from
        // 2026-11-25 to 2026-12-02): it lets out what their own wind carries up and lets in only what the coarser window
        // sends down. Open like their sides (0, as Tune.TopLid), the tops drew air down: once p157 kept a ground burst's
        // heat and its cloud climbed into them, the 46 m window drew 88 million m3/s in through its top at 90 s and sent
        // it out at its sides, clean air sinking at 15 to 27 m/s over two fifths of the window round a column rising at
        // 25 m/s, each against its own weight (the sinking air 0.3 to 3 K warmer than the air round it, by its sinking,
        // the rising air colder), and the coarser windows took it over: 26 TJ of warmth made by 120 s where the cloud
        // held 3, its top shot up at 90 m/s as a spike, and the cloud became a dark tower with no cap (session 256, hr2
        // and hr3; ksp/build/run_s256). Already at 60 s the 46 m window's top took air in over the cloud, which was then
        // at 1.4 km of its 2.9.
        // FLOWN AND FAILED (session 257): the lid runs away as session 144 found a lid does (METHOD.md, "The ring needs
        // the lid"): three windows one inside the other, each handing the next what goes through its lid, the wind
        // through a lid given and nothing pushing back. Both ground bursts went from a top of 1.9 and 2.2 km at 30 s to
        // the 92 m window's top, 6.6 km, by 36 and 39 s; the air burst from 4.2 km at 30 s to 6.8 km at 33 s and 7.9 by
        // 60. Leave at 0; p160 (NukeImposeUp) is the downdraught's own loop.
        public static float NukeLid = 0f;
        // (p160, 2026-12-06) 0 = a nuclear cloud's windows do not take the coarser window's downward wind in at their
        // tops (ImposeUp, which is for a rocket's trail coming down on the pad's window). The open tops' downdraught of
        // session 256 fed itself through it: at 60 s the 92 m window over the 46 m one's top was nearly still (-0.15 to
        // +0.1 m/s) while the 46 m window had begun to draw air in there; at 90 s the 92 m window, its own wind and not
        // the finer one's taken over, came down at 7 m/s over the whole of the 46 m window's top and at 4 m/s four cells
        // higher (63 million m3/s), which the 46 m window took in as what the coarser window sends: the finer window
        // draws in, the coarser one fills the hole from above, and the finer one takes that as given (hr2 at 60 and
        // 90 s; scratchpad sink_what.py, 1 = taken, as every window).
        public static float NukeImposeUp = 1f;
        // (p160b) 1 = over a nuclear cloud's windows' tops the air is taken as still (forces.comp uTopStill): nothing is
        // taken in there as the coarser window's, and what a window draws in through its top pays the inlet's loss
        // (InletLoss) from still air. With NukeImposeUp 0 alone the loss was still counted against the coarser window's
        // downward wind, so a window drew air in through its top as fast as that came down, for nothing (0 = as every window).
        public static float NukeTopStill = 0f;
        public static float NukeCool = 0f;
        public static float NukeTint = 1f;
        public static float NukeTopLo = 0.6f;
        public static float NukeTopHi = 0.8f;
        // (p154b, 2026-12-06) 1 = a nuclear cloud's window that stands on the ground judges whether its cloud reaches its sides,
        // and where the cloud is across, by the smoke over the ground's layer only (Light.BoundsFloor: from the larger of four
        // of its cells and the fireball's radius over the ground up), not by the dust the front lifts along the ground, which
        // fills a fine window's floor from side to side at once (session 250: the 11.5 and 23 m windows went at 8 s, and a cloud
        // made in 46 m cells rose to 740 m and sank); 0 = by all its smoke, as p154.
        public static float NukeFloor = 1f;
        // (p155c, 2026-12-06) And that floor no lower than this share of its cloud's top as last measured (0 = as p154b): the
        // front's dust and the warm skirt it spreads rise higher than four cells or the fireball's radius, and still reached the
        // sides of the 11.5 and 23 m windows at 9 and 18 s (session 252), when the cloud itself was some 200 m round; its cloud
        // was then made in 46 m cells and stopped near 1 km, where the air burst, held in 19 m cells to 65 s, rose as the old
        // engine's rise to 97% at 60 s. 0.5 by default from 2026-12-06 (the release; flown since session 253).
        public static float NukeCapFloor = 0.5f;
        // (p154b) NukeShellBrown g/kg of brown in the warm air round its fireball: the nitrogen oxides its front makes of the air it
        // heats past 2,000 K (Glasstone and Dolan: some 10^32 molecules a megaton, 5,000 t; 7 t of NO for 1.5 kt; the fireball's
        // NukeBrown alone laid 0.7 t, and session 250's air burst was a faint smear where photographs show an opaque reddish-brown
        // cloud: 0.5 g/kg lays some 4 t). NukeTintShare 1: its windows' dust tinted only as much as its dust is that brown (kg for
        // kg of what is laid: SmokeFlight.Nuke, NukeBurst.BrownShare), so a burst on the ground, whose dust is nearly all earth,
        // has its stem, skirt and cloud the ground's colour, and one in the air its brown; 0 = all of it brown, as p154.
        // NukeSkirtDirt 1: its skirt as much as its dirt (none from five fireball radii up); 0 = for any burst the old engine
        // gives one. NukeSkirtCells: its skirt's thickness in each window's cells (p154: 2).
        public static float NukeShellBrown = 0.5f;
        public static float NukeTintShare = 1f;
        public static float NukeSkirtDirt = 1f;
        public static float NukeSkirtCells = 1f;
        // (p145, 2026-12-06) 1 = a BD Armory smoke screen (its CMSmoke canister: VolumetricArmory.Volumes.SayScreen) is laid into
        // the simulated air (Flight.Screen) where a window that takes sources holds the canister, or in a small window made for
        // it on the ground under it at its first moment, as a missile's launch cloud's is (LaunchAt: counted with those, three
        // at the most; none farther than ArmoryNear from the camera, nor well clear of the ground), and the old engine is told
        // nothing of it; 0 = the old engine's ball of puffs, as before. Its smoke is poured for ArmoryScreenPour seconds, as
        // puffs laid as a wreck's are (Puffs, through the windows' sixteen places a step: ArmoryScreenPuffs a frame) at random
        // places in a ball about the canister that grows to ArmoryScreenR metres round in that time (as BD Armory reckons a
        // screen's cover, and as the old engine drew it).
        // A vehicle's smoke grenade is red phosphorus (the L8's, the M76's): its burster scatters burning felt wedges, the
        // phosphorus burns in the air to its pentoxide, which takes up the air's water into a mist of phosphoric acid four to
        // five times the phosphorus's mass, hiding some 3.5 m^2 to the gram. ArmoryScreenWhite (g) is the alumina (1.6 m^2 to
        // the gram) that hides as much: a ball 16 m round, 0.5 /m thick on average (16 through its middle), is 8,600 m^2 of
        // hiding power, 5.4 kg of alumina's, which some 0.6 kg of phosphorus makes. ArmoryScreenHeat (J to that gram) is the
        // burning's heat the air takes up: phosphorus gives 24 MJ to the kilogram, half of it to the air (the rest radiated,
        // and burnt on the ground), so that the cloud rises a little as it rolls over: red phosphorus smoke pillars.
        public static float ArmoryScreens = 1f;
        public static float ArmoryScreenWhite = 5400f;
        public static float ArmoryScreenR = 16f;
        public static float ArmoryScreenPour = 1.5f;
        public static float ArmoryScreenHeat = 1330f;
        public static float ArmoryScreenPuffs = 6f;
        // (p145b, 2026-12-06, from session 237: laid in a 1 m window on the ground under where the canister was at its first
        // moment, the screen kept 2 of its 5.4 kg. BD Armory's canister (CMSmoke.FixedUpdate) flies on through the pour, slowed
        // by its drag, 0.008 x 0.01 x 5 x 0.5 / 0.01 = 0.02 times the air's density times v^2 (m/s^2), and pulled down by gravity:
        // in session 237 it left the pod at 30 m/s some 50 degrees up and was 20 m out and 15 m up when the pour ended, the ball
        // round it 16 m by then, a cloud some 44 by 38 by 40 m; what stayed in the window was the pour's first small balls, a
        // dense grey stem from the pod up.) ArmoryScreenFit 1: the screen's window (Flight.ScreenAt) is made to hold its whole
        // cloud as the canister's flight, foretold at its first moment with BD Armory's own drag (ArmoryScreenDrag, per metre
        // and to the kg/m^3 of air) and gravity, will lay it: its middle under the cloud's, its cells the finest of 1, 1.5, 2, 3
        // and 4 m whose 32 hold it, raised off the ground when the cloud is well clear of it, as a blast's is; 0: SmallAt's, as
        // p145. ArmoryScreenSwell 1: the pour's rate grows as the ball's volume does (the cube of its radius), so that what it
        // lays is as thick in its first small balls as in its last large ones, no stem: a grenade's smoke is its burst's, not
        // its flight's; 0: an even rate, as p145.
        public static float ArmoryScreenFit = 1f;
        public static float ArmoryScreenDrag = 0.02f;
        public static float ArmoryScreenSwell = 1f;
        // (p145c, 2026-12-06, from session 238: the whole cloud held, but a soft grey ball with no lumps that rose off the
        // ground, its foot a thin wisp (films/s238/screen_east_old_new.mp4): its puffs 3 to 5 m round, hundreds of them over
        // each other in the ball, all of it warm, so that it was laid as one smooth hot ball in 2 m cells and rose as one.
        // A vehicle's smoke grenade bursts and throws burning red phosphorus pellets, which fall and burn where they lie: a
        // screen stands on the ground through their plumes, and its lumps are theirs and the burst's.) ArmoryScreenLook 1: the
        // burst laid as smaller puffs (ArmoryScreenLump, the largest's radius over the ball's; most a third of that), with
        // 1 - ArmoryPelletShare of the smoke; ArmoryScreenPellets pellets thrown from the canister through the pour (up to
        // ArmoryPelletThrow m/s level, from 5 down to 3 up), falling with the canister's own drag, each burning some
        // ArmoryPelletBurn seconds (0.6 to 1 of it, the last quarter dying down) with its share of the rest of the smoke, as a
        // puff ArmoryPelletR m round, warm as the burst's, laid along its way as it falls and where it lies; the window fitted
        // with ArmoryScreenReach times the ball's radius (1.2 before: 1.5 m cells, not 2) and never raised off the ground
        // (its pellets lie there, 0: as p145b).
        public static float ArmoryScreenLook = 1f;
        public static float ArmoryScreenLump = 0.2f;
        public static float ArmoryScreenReach = 1.05f;
        public static float ArmoryScreenPellets = 10f;
        public static float ArmoryPelletShare = 0.6f;
        public static float ArmoryPelletThrow = 6f;
        public static float ArmoryPelletBurn = 8f;
        public static float ArmoryPelletR = 0.9f;
        // (p145d, 2026-12-06, from session 240: p145c's screen (run_s240 sl1, sl2) was small grey balls on thin grey stalks over a
        // row of round blobs on the ground: its burst's puffs, a fifth of the ball's radius and less, each warm, rose apart as small
        // thermals; its ten pellets' falls were ten stalks, and where they lay ten blobs. Neither its 2 to 3 kg of smoke in the
        // window nor its look was a screen's.) ArmoryScreenWall 1: the burst laid as p145b laid it (puffs 0.18 to 0.32 of the
        // ball's radius, over each other), and the pellets many (ArmoryWallPellets), thrown wider (ArmoryWallThrow m/s level),
        // burning longer (ArmoryWallBurn s) with ArmoryWallShare of the smoke, each a puff ArmoryWallR m round: a real screen
        // grenade's wedges are dozens, scattered some 10 to 20 m, and smoke for a minute or two, so that the screen stands on the
        // ground through their plumes, which run together; 0: as p145c (or p145b with ArmoryScreenLook 0).
        public static float ArmoryScreenWall = 1f;
        public static float ArmoryWallPellets = 32f;
        public static float ArmoryWallShare = 0.7f;   // (0.7 from 2026-12-06, as flown since session 251's sl5)
        public static float ArmoryWallThrow = 10f;
        public static float ArmoryWallBurn = 24f;
        public static float ArmoryWallR = 1.2f;
        // (p145e, 2026-12-06) A wall's pellet burns ArmoryWallFall of its smoke in its first ArmoryWallFlare seconds, most of it as
        // it falls, laid as puffs ArmoryWallFlareR m round, and the rest where it lies over its life as before (Flight.TickPellets):
        // red phosphorus spread by a burst burns fastest in the open air as it flies, and its trails fill a vehicle's screen down to
        // the ground within a second or two, which the pellets then keep up. Session 241's p145d was a cloud 15 to 27 m up (where
        // the canister poured) over a thin band on the ground (0 = as p145d).
        public static float ArmoryWallFall = 0.5f;
        public static float ArmoryWallFlare = 1.5f;
        public static float ArmoryWallFlareR = 2.4f;
        // (p145d) A window step's places for fragments and puffs (brands.comp, sixteen a pass): 32 lays a second pass when more than
        // sixteen are laid (Window.Places); 16 = as until then, when the weakest were left out (a screen's 32 pellets and its burst).
        public static float PuffPlaces = 32f;
        // (p146, 2026-12-06) BD Armory's fires on parts (its FireFX, and FlameEffect2's flames where a missile went into a tank:
        // VolumetricArmory.Volumes.SayFire, SayFlames) were laid by this engine only where a window already held them (Lab.HostFire,
        // p120), and by the old engine's particles everywhere else: nearly always, in a battle. ArmoryFires 1: a part burning
        // on a craft that stands still (slower than ArmoryFireStill m/s over the ground) within ArmoryFireUp metres of the ground
        // or the sea, and within ArmoryNear of the camera, gets a small window on the ground under it (Flight.FireAt: as a launch
        // cloud's, counted with those, three at the most, and only where one is free or the quietest has had nothing laid in
        // it for ArmoryFireIdle seconds: a fire never puts out a window that is in use), and burns in it as a wreck's fire does
        // (HostFire: its flame and its soot); 0: as before. ArmorySoot 1: one burning on a craft that moves, where no window
        // holds it, trails its soot as the explosions mod's own tubes (Tubes.FeedSoot: a dark tube, lit by the soot's own light
        // table, tube_light_soot.bin, albedo 0.22), and the old engine is given its flame alone; 0: the old engine's puffs.
        // Its soot: kerosene's 45 g to the kilogram, of what a fire of its size burns, fanned by its speed through the air, as
        // HostFire reckons it (0.055 kg a square metre a second at rest, up to 0.35 at 30 m/s).
        public static float ArmoryFires = 1f;
        public static float ArmoryFireStill = 3f;
        public static float ArmoryFireUp = 20f;
        public static float ArmoryFireIdle = 10f;
        public static float ArmorySoot = 1f;
        // (p146b, 2026-12-06) ArmoryFireMix 1: a BD Armory fire's own window (Flight.FireAt) makes up the mixing by the eddies its
        // cells cannot hold as the finer windows a crash's fire gets do (Window.Fire: Tune.MixWhere's plain rule), and its outer
        // windows as a blast's do (Window.FireOuter: MixElse, only what is missing); 0 = none in either, as p146. In session 239
        // (run_s239 fs1) the fire's soot rose unmixed as a black rod a metre or two across to 40 m with a round cap on it, where
        // a real fire's smoke widens as it rises (a plume's half-width some 0.12 of its height: 7 m across at 30 m) and the
        // old engine's was a lumpy cloud (fs0): as a crash's fires rose before p108 ("matchsticks", run_s194b).
        public static float ArmoryFireMix = 1f;
        // (p147, 2026-12-06) ArmoryHits 1: a BD Armory hit's smoke (BulletHitFX up to 30 mm, PenFX's darker past it: Volumes.SayHit)
        // made by this engine wherever it is: where a window holds it, laid there as a puff of dust (soot for a dark hit) over a
        // fifth of a second (Flight.TickHits); anywhere else, a puff of the explosions mod's own tubes (Tubes.FeedPuff): a short
        // trail of five nodes about its middle, drawn out along the face's normal (PuffLong times its width), whose smoke follows a
        // Gaussian along it and none at its ends, flung out by the hit to HitBurst times its size within PuffBurstTime seconds
        // (r^2 = r0^2 + B^2 (1 - e^(-t/T)) + 2 PuffSpread t: a puff's own small eddies mix it out faster than a long trail's),
        // carried by the wind, fading over the last half of its life. Until then a hit's smoke was laid only into one of the old
        // engine's patches already there, and was BD Armory's own particles everywhere else. Its smoke: HitSmoke grams of white
        // smoke's hiding power (1.6 m^2 to the gram) for a 20 mm hit, as the cube of the caliber (what a shell carries and
        // throws up goes as its mass): 0.3 g for 7.62 mm, 20 g for 30 mm, 1.3 kg for 120 mm; a dark hit's (an explosive's soot)
        // HitDark of it soot, a pale one's (dust and grit) HitPale (white and soot together in the tubes: albedo some 0.35 and
        // 0.75); it lasts HitLife seconds for 20 mm, as the square root of the caliber (0: as before).
        public static float ArmoryHits = 1f;
        public static float HitSmoke = 6f;
        public static float HitDark = 0.85f;
        public static float HitPale = 0.3f;
        public static float HitLife = 4f;
        public static float HitBurst = 2f;                  // (p147b: 1.5 in p147. A 120 mm shell's 2 kg or so of explosive throws its earth some 5 m round, its size 2.4 m)
        public static float PuffBurstTime = 0.25f;
        public static float PuffSpread = 0.3f;
        public static float PuffLong = 1.3f;
        public static float PuffRise = 0.3f;
        // (p147) HitHeat: J of warmth a hit's puff carries for each gram of its smoke, laid with it where a window holds it (an
        // explosive's gas: half of its some 5 MJ/kg left as heat, a 20 mm shell's 10 g of it to its 6 g of smoke, some 4 kJ);
        // HitLay: the seconds it is laid over there; HitLift: a tube puff's middle out from the face it struck, in its lengths
        // along (PuffLong times its width), so that most of it stands clear of the face; PuffMost: the tube puffs kept at once
        // (the oldest, nearly faded, go first: a gun's stream of hits in a battle).
        public static float HitHeat = 4000f;
        public static float HitLay = 0.2f;
        public static float HitLift = 1f;
        public static float PuffMost = 120f;                // (p147b: 300 in p147; with PuffMerge a gun's stream is a few puffs)
        // (p147b, 2026-12-06, from session 241: hp1's ground hits came out black or dark grey, the 120 mm one a black mass opaque
        // for ten seconds, and inside the fire's window (hw1) each hit a hard black ball that neither spread nor rose; and each
        // tube puff cost the picture some 0.18 ms at 60 m (hu1: 40 alive, 10.3 ms a frame in the middle against 2.9), so that a
        // gun's seventy hits a second would cost tens of milliseconds.) HitGround 1: a hit on the ground (what lies a hand's
        // breadth under it, back along the face's normal, is the scenery's: Lab.Hit) throws up earth and dust, not soot:
        // HitGroundDark of its extinction soot for a dark hit (the explosive's smoke in it), HitGroundPale for a pale one; and of
        // that earth the coarse part falls back within HitDustFall seconds, HitDustKeep of it the fine dust left in the air
        // (0 = as p147).
        public static float HitGround = 1f;
        public static float HitGroundDark = 0.35f;
        public static float HitGroundPale = 0.12f;
        public static float HitDustFall = 1.2f;
        public static float HitDustKeep = 0.4f;
        // (p147b) PuffSpreadBig 1: a puff's spread (PuffSpread) times the radius the hit flung it to, in metres, at the least
        // once: a big burst's eddies are as big as it is (K ~ u' L), so a 120 mm shell's cloud, 5 m round, mixes out five times
        // as fast as a 20 mm one's; 0 = PuffSpread whatever its size, as p147.
        public static float PuffSpreadBig = 1f;
        // (p147b) PuffMerge: a hit within so many of a young puff's radii (its own now or the new one's burst radius, the larger)
        // of that puff's middle, that puff under PuffMergeAge seconds old, is laid into it: its smoke added, its middle moved to
        // the two's centre of mass, its spread to the two's together (the variance of the two Gaussians together), its life on.
        // A gun's stream of hits on one place is one growing puff, not seventy a second (0 = none).
        public static float PuffMerge = 1f;
        public static float PuffMergeAge = 1.2f;
        // (p147b) HitWindowBurst 1: a hit laid into a window spreads over the radius it is flung to (HitBurst times its size, a
        // cell at the least), as a tube puff does, and not over a half to one and a half times its size (hw1's hard black
        // balls); 0 = as p147.
        public static float HitWindowBurst = 1f;
        // (p147b) TubeTauCut: the optical depth under which the tubes' picture (trails.comp) leaves a segment's pixel alone; 1e-4
        // until p147b. Sampled out to there, a puff's light was worked out over a skirt some 4.3 of its radii wide where it
        // hides less than a part in a thousand: 1e-3 samples it out to 3.7 radii (for an optical depth of one on its axis),
        // some three tenths fewer pixels.
        public static float TubeTauCut = 1e-3f;
        // (p147c, 2026-12-06, from session 242: the tau cut of p147b saved nothing, fifty hits unfilmed (hu2) took the frame from
        // 2.4 ms to 10.0 in the middle as hu1 did, and the picture line said why: the processor's part of the picture ("draw" 5.6
        // ms) with 38 puffs, 152 segments and 88,615 tile entries. Each puff's four segments were binned by the picture's 16-pixel
        // tiles over a footprint some 300 pixels round at 60 m, some 580 tiles each.) TubeCoarse: a segment whose footprint is
        // more than TubeCoarseAt pixels round is binned by tiles that many times as wide (64 pixels for 4), and trails.comp reads
        // a pixel's two lists, its fine tile's and its coarse tile's, together, nearest first (the segments are numbered nearest
        // first, so the two lists are merged by their numbers). 1 = as before. TubeSphere 1: a segment's footprint is the
        // outline its end spheres cast (their reach r over the square root of z^2 - r^2, stretched by how far off the picture's
        // middle they lie), not r over z - r times 1.2: the same or smaller everywhere, a third smaller in the middle.
        public static float TubeCoarse = 4f;
        public static float TubeCoarseAt = 48f;
        public static float TubeSphere = 1f;
        // (p149, 2026-12-06) ArmoryGuns 1: a BD Armory gun's smoke made by this engine, not BD Armory's own puffs nor the old
        // engine's (Volumes.SayGuns, Feed.Gun, Lab.Gun, Flight.Gun). A round's propellant: the shell's energy at the muzzle (half
        // its mass times its speed squared, as BD Armory's gun has them) over GunEff joules a kilogram (a propellant's 3.5 to 4.5
        // MJ/kg, a third of it into the shell: 12 g for 12.7 mm, 44 g for the M61's 20 mm, 180 g for the GAU-8's 30 mm, near
        // what they carry); where the shell is not known, GunCharge kilograms for 20 mm, as the cube of the caliber. Its smoke:
        // GunSmoke grams of white smoke's hiding power a kilogram of propellant (a gun's smoke is what little the smokeless powder,
        // its primer and its flash reducer leave: a GAU-8's 65 rounds a second, some 230 g a second, the grey cloud it is known
        // for), GunSoot of it soot (grey, not white). Its gas: GunHeat joules a kilogram (the gas a gun leaves at the muzzle, hot
        // and burning on in the air, its flash), whose blast has a length of its own, R0 = (E / p)^(1/3) (the gas's energy over
        // the air's pressure: some 50 calibers at sea level, wider in thin air): its cloud's middle is GunReach of that out along
        // the barrel and its radius GunBurst of it, and many rounds on one spot make a cloud as big as all their gas (the radius
        // as the cube root of the rounds: Tubes.FeedPuff's volume). Where a window holds the muzzle, laid there over GunLay
        // seconds as a hit is (TickHits), white smoke and its warmth; anywhere else a puff of the tubes, which lasts GunLife
        // seconds for an R0 of a metre (as its square root), or, from a gun firing GunStream rounds a second or more and going
        // through the air at GunStreamSpeed m/s or more, a trail of white smoke as wide as the cloud (Tubes.Lay: its smoke a metre
        // what it fires a second over its speed). 0 = BD Armory's own puffs, as before.
        public static float ArmoryGuns = 1f;
        public static float GunEff = 1.2e6f;
        public static float GunCharge = 0.044f;
        public static float GunSmoke = 20f;
        public static float GunSoot = 0.15f;
        public static float GunHeat = 2e6f;
        public static float GunReach = 0.5f;
        public static float GunBurst = 0.4f;
        public static float GunLay = 0.1f;
        public static float GunLife = 8f;
        public static float GunStream = 4f;
        public static float GunStreamSpeed = 3f;
        // (p143) How fast a trail widens: its Gaussian's variance grows by twice this a second (m^2/s, r^2 = r0^2 + 2 K t), the
        // air's small eddies mixing it out. p143 had 2 (its standard deviation some 15 m after a minute, from Richardson's
        // sigma^2 ~ eps t^3 over a minute): in session 231 that made a trail 20 m across five seconds after it was laid, a
        // fat pipe (ksp/build/run_s231). The eddies that widen a trail are of its own size, and their diffusivity is some
        // eps^(1/3) l^(4/3) (Richardson's four-thirds law): 0.1 m^2/s at l = 1 m in air stirred at 1e-3 m^2/s^3, 0.25 at
        // 2 m. (p143b) 0.25: in session 232 an AIM-120's trail was 8 m across eight seconds after it was laid, half again
        // the old engine's and wider than the trails of photographs. (p143c) 0.12: a young trail's standard deviation is a
        // metre or so; some 6 m across (its face) at eight seconds, 17 m at a minute.
        public static float TubeSpread = 0.12f;
        // (p143) Seconds a trail lasts; it fades over the last quarter of them (its smoke as thin as the air's own haze by then).
        public static float TubeLife = 90f;
        // (p218, 2026-12-18) 1 = the flown craft's trail is laid as a tube as well (its engines' soot, white smoke and
        // water a metre, from where they are together: SmokeFlight.FeedClimb, Tubes.FeedClimb) and drawn wherever no window
        // awake holds it: nowhere inside an awake window's box (Tubes.Shown; ClimbTubeRamp over 0: coming in over so many
        // of its cells outside the box); and its trail windows are merged into no coarser cells than ClimbTubeCell, the
        // oldest dropped instead. Each coarser trail window drew the trail a cell wide, twice as wide and half as dense as
        // the one before: a step in its brightness at each (13.5 km up in session 450's climb seen from the ground;
        // ksp/build/trail_step.py), and the trail a faint wide band from 64 m cells on. A tube is as wide as its age makes
        // it: ClimbTubeR0 (m, its Gaussian's standard deviation as the windows hand it over, some 7 m near the rocket in
        // the 8 m windows: a trail 20 m across), widening as r^2 = r0^2 + 2 ClimbTubeK t, for ClimbTubeLife seconds. Its
        // soot is the windows' law (by the air's thinness), and its engines' water is condensed where the tube's air, the
        // exhaust mixed with the air about it as its Gaussian has it, holds more than saturates it (Tubes.Condensed: the
        // mixing line across its section, the exhaust's heat radiated away over ClimbTubeCool seconds, as the windows' net
        // cooling does a few kelvin over the air). Laid only where the air's pressure is over ClimbTubeThin Pa (some 26 km
        // on Kerbin). On since session 482 (2026-12-18): with p219's take the trail is one from the rocket down at every
        // setting, where at `low` and `lowest` the trail windows' coarse cells drew next to nothing of it (session 475), and
        // with p220 its far part is drawn whole (sessions 479 to 481); frames alike and the smoke's volumes a fifth smaller,
        // the trail windows let go sooner under it (session 475, p219b).
        public static float ClimbTubes = 1f, ClimbTubeR0 = 7f, ClimbTubeK = 2f, ClimbTubeLife = 300f, ClimbTubeCell = 32f, ClimbTubeRamp = 0f;
        public static float ClimbTubeCool = 120f, ClimbTubeThin = 1000f;
        // (session 613, 2026-12-28) 1 = the flown craft's trail is one body from where it leaves the standing window (ClimbTrail.cs,
        // body.comp): no follower, no outer or trail windows climb with it, and no tube. 0 = as until then. It takes over from
        // BodyFrom m/s on (a craft that hovers or creeps up has its smoke about it: windows), where another mod draws the flames.
        // BodyThin: no trail in air thinner than so many Pa. Its shape, all in radii: BodySkin how far the largest lumps push its face
        // out, BodyBill how large they are, BodyFall the power by which smaller ones are lower, BodyLeast the least one drawn
        // (pixels); BodyWander and BodySwell how far its middle strays and how much it swells, over some BodyWave radii; BodySoft and
        // BodySoftOld how soft its face is, young and minutes old. Its width by age, out of the physics (ClimbTrail.Width): BodyPush
        // how much air a jet's wake draws in for its speed, BodyLift a line of warm air's, BodyEddy the air's own eddies (m2/s).
        // BodyShear: how much the wind changes with height, m/s.
        public static float ClimbBody = 1f, BodyFrom = 25f, BodyThin = 60f, BodySkin = 1.2f, BodyBill = 1.0f, BodyFall = 0.12f, BodyLeast = 2f, BodyStand = 0.85f;
        public static float BodyWander = 0.40f, BodySwell = 0.08f, BodyWave = 4f, BodySoft = 0.05f, BodySoftOld = 0.35f;
        // (session 630, 2026-12-30: "a big fat marshmallow whipped cream tube") The face is round puffs with gaps between them (bodyfn.glsl, ClimbTrail.MakePuffs), as rough as the shuttle's trails in
        // photographs; until then BodySkin .95, BodyBill 1.2, BodyFall .65, BodySwell .16 of packed domes. BodyTanG, BodyTanB: what of green and blue a solid motor's smoke keeps at each turn of the
        // light, over what it keeps of red: cream where it is lit and brown in its cracks (1, 1: white, as until then). BodyJoin 1: trails laid side by side become one where they have grown into one
        // another. BodyOthers 1: every craft that flies on by itself has its trail, not the flown one alone (a booster let go while it burns).
        // (0.15.3) BodyBright: how much brighter the trail is than its light has it, so that it is the colour of the smoke on the pad it stands in (a player, 2026-12-30: "the new smoke for the trail is a
        // different color"): that one, drawn in the windows, comes out brighter than the told rule has the same smoke. BodyGrass: how much of the ground's own colour the light from below keeps (all of it, and it was greener than the pad's by two in a hundred)
        public static float BodyTanG = 0.998f, BodyTanB = 1f, BodyJoin = 1f, BodyOthers = 1f, BodyBright = 1.36f, BodyGrass = 0.45f;
        // (session 614) BodyHold 1: what is some seconds old of it worked out whole in every fourth frame and carried on between. BodyTile: the
        // tiles its pieces are sorted into for the picture, pixels (64, or 32 as until then).
        public static float BodyHold = 1f, BodyTile = 64f;
        // BodyGlow: how much of the light its engines' flame throws reaches the smoke's outside.
        public static float BodyPush = 0.10f, BodyLift = 0.30f, BodyEddy = 0.25f, BodyShear = 2.5f, BodyGlow = 1f;
        // (session 615) BodyFires: how much of a blast's fire's light the trail takes beside it (SceneLights.Fires); 0 = none, as until 2026-12-28.
        public static float BodyFires = 1f;
        // (p219, 2026-12-18) 1 = the climb's tube takes the trail over from the trail windows as they had it (Tubes.TakeFrom): each
        // awake trail window, every ClimbTubeTakeEvery seconds while it is neither fading in nor being retired, has its light's
        // optical volume read back (AsyncGPUReadback, the level whose cells are the window's own) and each climb node inside it,
        // two cells from its faces, takes the smoke about it as its own: the extinction a metre (a tent two cells either way
        // along the trail, three radii across), soot's share of it by the absorption, its width by the second moment about the
        // trail's middle there, and that middle as its place. From then the node's soot stays as taken, the rest of its
        // extinction goes over to the tube's own (its white smoke and droplets, Condensed) over ClimbTubeRelax seconds, and it
        // widens from the width taken. Session 470: the trail windows' 12-13 km held 55 g of soot a metre of height and the
        // tube 11 (the windows' afterburning: the exhaust's fuel burning with the air makes soot, heat and water the tube's
        // feed never had), the trail white above the lowest window's face and dark grey under it (0 = the tube's own).
        public static float ClimbTubeTake = 1f, ClimbTubeTakeEvery = 1.5f, ClimbTubeRelax = 30f;
        // (p219b) with the take, the oldest trail window let go fades out over so many seconds (6 without the tube): each
        // fading window is stepped, lit and drawn as a whole one is, and at 6 s some five of them were fading at once
        // behind a Kerbal X at 60 s with the windows kept to 16 m cells (session 472's t2: 23 windows, 3.8 GB).
        public static float ClimbTubeFade = 2f;
        // (p219c, 2026-12-18) A node takes a trail window's trail only where the window holds between ClimbTubeTakeLeast and
        // ClimbTubeTakeMost times the tube's own extinction about it (its soot, white smoke and condensed water a metre):
        // less is a hole the window lost the trail in, more another smoke beside it, and either is left out, the node
        // keeping its own. At the lowest settings the trail windows hold a climb's trail in beads (session 475's w1, 5 m
        // cells: dashes under the rocket), and the take copied the gaps into the tube, its soot held from then on. A window
        // that holds the trail holds 0.8 to 1.25 of the tube's own (session 471, 10 % at the hand-over, 0 = take all).
        public static float ClimbTubeTakeLeast = 0.5f, ClimbTubeTakeMost = 4f;
        // (tests) Above 0: every so many seconds every climb node as the picture has it that frame, written to
        // PluginData/climbtube_dump.txt (Tubes.Prepare): its height, metres along, age, a gap before it, how much of it is
        // shown, its radius, its extinction a metre and soot's share, its own law's extinction, and what it took (-1 none).
        public static float ClimbTubeDump = 0f;
        // (p143) A trail's radius where it is laid, as many times its motor's nozzle's (the jet's own mixing, the first second
        // of it: the motor's exhaust is some six nozzles across within a few nozzle lengths); held to 0.3 to 3 m.
        public static float TubeWidth = 6f;
        // (p143) Samples a pixel takes through each segment its ray passes (at even shares of its opacity: trails.comp).
        public static float TubeSamples = 6f;
        // (p143) The most segments a pixel looks at, nearest first (each tile's list is cut there too: a fine one's, a coarse one's, a shadow's). 48 until 0.15.1: some
        // sixty of BD Armory's 70 mm rockets let go down the same line ask for 300 of a fine tile and more of a coarse one, and their smoke stood in blocks a tile
        // wide with gaps between them (2026-12-30). Anything else asks for less than 100, and costs what it did.
        public static float TubeMost = 1024f;
        // (0.14.4) TubesWhole 1: with the windows' smoke drawn by dots, the missiles' trails and the streams out of torn tanks are drawn by themselves with a line through every pixel and laid into it after (tubelay.comp); 0: with
        // that smoke's lines, one for each two by two pixels a frame. TubeFires: how much of the light of engines' flames and of blasts' fires near them falls on them (0: none, as until then: grey beside the flame).
        public static float TubesWhole = 1f, TubeFires = 1f;
        // (p220) A trail's nodes passed over (the segments either side of them joined) while the stretch from the last node kept
        // runs no more than so many pixels on the picture: a far trail, or one seen end on, then fits a tile's list (TubeMost)
        // instead of losing its farther part there (0: every node drawn).
        public static float TubeMerge = 2f;
        // (p220b) ...and only where the nodes' smoke (tau0), radius and sunlight are within this share of the stretch's first
        // node's (soot's share within this much of it): trails.comp takes a segment's tube as it is at the ray's nearest to its
        // axis for all of the ray's way through it, so a long joined segment seen end on must be alike along its length.
        public static float TubeMergeAlike = 0.1f;
        // (p143) The least speed a motor's smoke is taken to be laid along its way at, m/s: a missile just off its rail is laid
        // its smoke as though it were going this fast (its jet carries the smoke back from it at hundreds of m/s).
        public static float TubeSlow = 40f;
        // (p143) The least gap between the nodes a trail is laid with, m (and at least twice its radius there).
        public static float TubeStep = 3f;
        // (p143) The most nodes of all the trails together (the oldest trail's oldest go first), the most segments drawn a frame,
        // and the most nodes lit a frame (each a block of 34 by 18 texels of the light picture).
        public static float TubeNodes = 6000f;
        public static float TubeSegs = 4096f;
        public static float TubeLit = 2040f;
        // (p143b, 2026-12-06) The tubes' lumps (trails.comp; proto/trail_lumps.py, its pictures proto/out/trail_lumps_*.png). A smooth
        // Gaussian tube is a grey pipe (session 231); a real trail is a rope of rounded puffs with crisp edges. The smoke is cut
        // off at a face TubeEdge of its radii out (a tenth of its middle's density there), the face pushed out and in by a map
        // of rounded lumps on rounded lumps (its radius times exp(2 TubeLumps (map - mean))), a lump swelling the tube there as
        // dense as its middle (TubeFill 1; 0: the face moved alone, a lump the tube's faint outskirts: a sliver), and the whole
        // tube swollen and pinched along its length by the map along one line (TubeBeads, keeping its smoke a metre). The lumps
        // are TubeLumpAspect times as long as they are high, seen side-on (p143d: the map's tile along the trail is set from it,
        // Tubes.LumpTile, in the face's radii; in session 233 it was 15 of the tube's radii, and with the map's lumps as many
        // round as along, a level trail's lumps stood 1.4 to 2.2 times as high as long, its creases curtains), TubeAround tiles
        // round it; the beads TubeBeadTile of the tube's radii. They re-form each time the smoke's age doubles from TubeLumpAge
        // (two layers cross-faded: a trail's eddies turn over in a time like its age). Neither widens nor narrows a tube by
        // more than TubeWiden.
        // The face blurs as the trail ages: TubeEdge radii out until TubeEdgeFrom seconds, TubeEdgeOld by TubeEdgeTo. 0 for both
        // strengths: the smooth tube, as p143.
        public static float TubeLumps = 0.25f;
        public static float TubeBeads = 0.25f;
        public static float TubeLumpAspect = 1f;
        public static float TubeBeadTile = 40f;
        public static float TubeAround = 1f;
        public static float TubeLumpAge = 0.25f;
        public static float TubeWiden = 1.5f;
        public static float TubeFill = 1f;
        public static float TubeEdge = 2.2f;
        // ((0.14.4)) TubeRim: how much of the face's radius its smoke thins out over (never less than a pixel and a fifth of the picture): a dense stream's outline was a cut, in steps of a pixel.
        public static float TubeRim = 0.08f;
        public static float TubeEdgeFrom = 8f;
        public static float TubeEdgeTo = 40f;
        public static float TubeEdgeOld = 3.5f;
        // (p143b) The radii of trail over which a piece of it (between gaps) fades in at its start and out at its end, so that
        // the launch window's hand-over, a gap, the oldest nodes dropped and a burnt-out motor's end are not flat cuts across the
        // tube (session 231). A trail's head while its motor feeds it fades in over its laid radius and a half (0 = as p143).
        public static float TubeFade = 2.5f;
        // (p143c) How much a lumpy tube's face is lit by its own slopes (trails.comp): its normal tipped by the lumps' map's
        // slopes, taken over TubeReliefStep of a tile of the map, and the sun's light on it as much brighter as it faces the
        // sun more than the smooth tube does there (the sky's by half as much, as it faces up more). In session 232 (0) the
        // inside of a lumpy trail was a smooth grey: a cut-out (ksp/build/run_s232/zoom_12.jpg, 0 = as p143b).
        public static float TubeRelief = 1f;
        // (p152, 2026-12-06) The tubes' shadows on the host's scene (trails.comp): a still fire's column (p151) is a dark rope of
        // soot tens of metres high, and stood over its ground in full sun with no shadow (the old engine's smoke casts one, as
        // the windows' does: view.comp's sceneShade). Each segment's shadow is binned where it falls on the ground under its
        // trail (the plane there, along the sun's way), and each pixel of the scene adds up the sun's optical depth from its
        // surface through the smooth tubes binned over it, and lets through Settings.ShadowAmb + (1 - ShadowAmb) e^-tau of
        // the scene's light, as the windows' shadow does (0 = none, as until now).
        public static float TubeShadow = 1f;
        public static float TubeReliefStep = 0.06f;
        // (p143e) The lumps' map's octaves (its lumps a sixth, a twelfth and a 24th of a tile along) faded to their means as
        // their lumps shrink in the picture (along the trail, as short as the view's slant to it makes them): in the face's
        // shape and the beads an octave is whole where its lumps are TubeLumpPxWhole pixels long or more and gone by
        // TubeLumpPxGone; in the slopes that light the face, by TubeReliefPxWhole and TubeReliefPxGone (a lump's lit and shaded
        // sides are half of it each). The slopes weigh every octave alike, so from 400 m the finest lumps, two pixels long, lit
        // the trails as a grain of pixels (session 234's xs1: 4.5% of their pixels, the old engine's 0.6%). The map's mips read
        // at the pixel's footprint did as well but blurred the young trail's crisp lumps from 120 m too: a mip softens every
        // octave from a texel a pixel, where these keep each whole until it is too small to show (proto/out/near_mip3_cmp.png,
        // near_oct_cmp.png, far_oct_cmp.png). Gone at or over whole: never faded, as p143d.
        public static float TubeLumpPxGone = 1f;
        public static float TubeLumpPxWhole = 2f;
        public static float TubeReliefPxGone = 3f;
        public static float TubeReliefPxWhole = 6f;
        // (p143c) A piece of trail begins this many of its motor's nozzle radii behind the nozzle, along the way the missile
        // goes through the air: the smoke its jet carried back in its first moment (an AIM-120's some 11 m, a Hellfire's 7).
        // In session 232 (0) a trail began some 15 m short of its launch window's smoke, sky between them (0 = as p143b).
        public static float TubeJet = 100f;
        // (p141, 2026-12-05: sessions 215 to 218, every flight's first windows.) The picture pass's lump noise (SmokeView: 64
        // cubed cells, two sizes of jittered lattice, each cell's nearest of 27 points: fourteen million turns) was worked out
        // on the game's thread whenever the pass was made, at a flight's first smoke picture with windows in it, and the pass
        // is made anew in every flight: one frame of 600 to 750 ms in each flight, the graphics card idle through it (5 to 7%
        // busy in that half second, ksp/build/vram_s218.csv). The noise is the same every time (seeded): it is now worked out
        // once a game, on another thread from the main menu (SmokeFlight.Early), and one texture of it is kept for every
        // flight, as the curl table of the windows' eddies is (FluidSim.sharedCurl, 0 = as before).
        public static float NoiseAhead = 1f;
        // The fine dust a falling building leaves in the air it falls through, round its walls as high as it stood,
        // g/kg (0 = none: all of a collapse's dust then goes out along the ground and its ruin stands clean above it).
        // (Flown at 2, ksp/build/run_s111, v_building6: a brown drum with a flat top stood where the assembly building had
        // been, as wide and as high as the building: a source of one shape filled to one load is that shape. Off until
        // it is laid as what falls sheds it, ragged and thin.)
        public static float CollapseShroud = 0f;
        // (session 613, Flight.InNest) A blast is taken by the nest that stands there already, a launch pad's, where one of its outer windows
        // has room for its fireball (BlastNestRoom times its width, each way) in cells no more than so many times those of the window it
        // would get; 0 = always a window of its own, which throws the finer ones there away, as until 2026-12-28. The finer ones the ball
        // would come to go over to that window within GoOver seconds (Flight.GoOver, Window.Going): at once. ((session 615) .45 until 2026-12-28.
        // A finer window is drawn wherever it is, and this one no longer holds what burns: for a third of a second its empty air stood
        // before the middle of the ball, which came out hollow at first and then with square sides, ksp/build/reel/nb456.jpg. The launch's
        // smoke in cells twice as large from one frame to the next is not seen beside the flash, db12_smoke.jpg.)
        public static float BlastInNest = 1.35f, BlastNestRoom = 1.8f, GoOver = 0.02f;
        // (session 615) 1 = a fireball's window comes before other nests' outer windows (Flight.ComesFirst), and no follower is begun for a wreck in it; 0 = as until 2026-12-28.
        public static float BlastFirst = 1f;
        // (session 615) 1 = what a craft's trail throws down through the top of the launch's window is laid into it there (ClimbTrail.Pour); 0 = as until 2026-12-28: it ran down into nothing.
        public static float TrailPours = 1f;
        // And a window with room for a ball takes it only with its middle so many times the ball's width inside its sides (Flight.Within; 0 = anywhere in it).
        public static float BlastFits = 0.55f;
        // (session 632, 2026-12-30; ksp-feedback #13, a midair explosion: "like it hit the top of the box. and one of the sides") 1 = the windows of a blast in the air go
        // with its cloud: its top kept under BlastTopHi of their height, its middle in the middle third across (Flight.FollowBlasts), and its outer window is made with
        // BlastUnder of its height under the blast. 0 = as before: they stood still, the outer one with three quarters of its height under the blast, as round a climbing
        // rocket's trail: a jet's 840 kg had 63 m of air over it, and its cloud was cut flat there after eight seconds and gone after twelve (ksp/build/fixtest/box_bx3.jpg).
        public static float BlastFollow = 1f, BlastTopHi = 0.8f, BlastUnder = 0.3f;
        // (session 632, 2026-12-30; ksp-feedback #12, a launch: "the sideways vents, when the smoke is coming out of them, hit its bounding box limit") 1 = the outermost window of
        // a nest gets another round it, twice as wide, before smoke one could see comes to its sides, a blast's also to its top (Flight.GrowNests): a launch pad's no wider than
        // GrowSite metres, a blast's than GrowBlast. Not at a pad's top, where the trail goes on by itself: made there at every launch, it cost an eighth of the frames (93 to 80 a
        // second, ksp/growcost.py) for smoke that never came near its sides; and not while the frame rate's guard has the picture lowered. 0 = as before: the smoke ends at the box.
        public static float NestGrow = 1f, GrowSite = 1100f, GrowBlast = 2400f;
        // 1: the pressure solve's sweeps are relaxed by Chebyshev's schedule, two before and three after on each level and
        // five on the coarsest, whose densities are the harmonic mean of the finer level's (FluidSim.VCycle); 0: three and
        // three and twenty-four at 0.857 and the plain mean, as until 2026-11-30.
        public static float ChebSweeps = 1f;
        // (2026-12-08, a test) The pressure solve's V-cycles a step (FluidSim.VCycles; 2 as always). react.comp keeps in a
        // cell that made or warmed gas only what fits in it and asks the wind for the room (uS); the next carrying's
        // stretch brings the rest back, what the books call owed. In session 359's one window the carrying brought some
        // 8% of told less than owed (the hold's making apart): if the solve leaves the wind short of the room asked,
        // where the sources ask most, more cycles bring the books' "made" up. Session 361: six change nothing (the room was
        // lost in cons.comp, not the solve: p195, MadeRoom, kept for tests).
        public static float VCycles = 2f;
        // (2026-12-08, a test) Each window's step cut into so many (Flight.cs, as Settings.StepX, which a test's TUNING
        // node cannot reach). If one step cannot give back the room a source asks for in one cell (the stretch reaching
        // no further than the cells round it), shorter steps bring the books' "made" up. Session 361: two lose more (a
        // carrying that loses a share each step loses it twice, kept for tests).
        public static float StepSplit = 1f;
        // The weight of unburnt fuel vapour, 1 - 29 / its grams to the mole: 0.83 for kerosene's (coarsen.comp, uFuelW),
        // 0 = as light as air. And how much hotter than the air a burning pool's vapour leaves it, K (600 until
        // 2026-11-30; kerosene boils 150 to 280 K over the air's temperature). Both to be flown: 0 and 600 are as before.
        public static float FuelWeight = 0f, PoolVaporT = 600f;
        // The share of a burning pool's vapour that is burnt as it leaves the pool's own layer, in the flame that stands just
        // over the liquid (Window.Feed): 0 = none, cold vapour only, as until 2026-11-30 (to be flown at 0.35).
        public static float PoolBurnt = 0f;
        // The mixing of heat, fuel, smoke and wind by eddies the grid should have and has not (sgs.comp, mix.comp,
        // forces.comp): 1 = by Prandtl's length for eddies a cell across, 0.41 h, wherever the wind is steadier than
        // such eddies would leave it; 0 = none, as until 2026-11-30, when a fire's column rose unmixed at twice a real
        // one's speed. MixSmoke: the smoke's share of it (0 = the smoke stays where it is). MixWind: the wind's own
        // share. MixTau: the seconds a cell's running mean of its wind looks back. MixSeen: how much of the wind's
        // straying from that mean counts as eddies that are there (more = less is made up).
        // MixWhere: 1 = in the finer windows a fire gets and nowhere else, 2 = in every window, 0 = nowhere. Flown
        // 2026-11-30: everywhere by the plain rule (MixSeen 0) the fire's column is as hot as a real one's, but a
        // blast's fireball is out in six seconds and its cloud a low smooth heap, a launch is hazy and a building's
        // dust pitted (run_s112); everywhere but only where the wind is steady (MixSeen 1) the fireball is whole and
        // the fire's column, which wavers, is as unmixed as with none (run_s113).
        // (MixSmoke 1 since run_s115: where the mixing is, in a fire's windows, smoke left where it is hangs round the
        // fire's foot in threads like hair; mixed it is haze.)
        public static float Mix = 1f, MixSmoke = 1f, MixWind = 1f, MixTau = 1f, MixSeen = 0f, MixWhere = 1f;
        // MixElse (p108, 2026-12-05): with MixWhere 1, the mixing is made up in every other window too by the rule "only
        // what is missing", this being their MixSeen (1: the wind's straying counts whole as eddies that are there, which
        // left blasts, launches and dust as they were in session 113); 0 = none there, as until now, when a fragment's or
        // a wreck's fire in a crash's coarse windows rose as an unmixed black column (run_s194b kwfs_high: "matchsticks").
        // (1 the default since p119, 2026-12-05, with MixElseBlast 1.)
        public static float MixElse = 1f;
        // MixElseBlast (p113, 2026-12-05): 1 = MixElse only in a blast's windows (its own and its outer windows, and a small
        // one's: Window.ForBlast), not a rocket's: with it in every window a launch's ground cloud was softer, its billows
        // rounder (run_s195 lnm_high against ln0_high); 0 = in every window that is not a fire's, as p108.
        // (1 the default since p119, 2026-12-05: a launch as crisp as without p108, session 196's lnb_high.)
        public static float MixElseBlast = 1f;
        // The strain (how many times its own width a lump has been sheared) at which a layer of the lumps' carried
        // coordinates counts for half in the picture, the other layer taking over: 0 = by its age alone, as until
        // 2026-11-30, when a launch column's fast side was drawn in fibres (advect_tc.comp, detail.glsl).
        public static float LumpStrain = 1.5f;
        // 1 = a dense cloud's skin is eaten where the lump noise is low, so that its peaks stand out as bumps with
        // creases between; 0 = where it is high, as until 2026-11-30: each peak a round pit (detail.glsl). Flown on a
        // building's dust and a pad blast's black cloud (run_s114, bumps_building, bumps_high_pad): billows where
        // pock-marks.
        public static float LumpBumps = 1f;
        // 1 = smoke under a third of what lies a few cells further into a dense body is mottled as a veil, not carved as
        // the body's skin: carved, a halo of thin smoke round a dense core was a lattice of dots the sky showed between
        // (run_s116: a pad fire's column foot in dotted curtains, a launch column's shadowed side in cyan specks).
        // 0 = carved, as until 2026-12-02 (written 2026-12-02).
        public static float LumpHalo = 0f;
        // 1 = a veil (smoke away from a dense body's skin, detail.glsl erodeF) is thicker where the lump noise peaks and
        // thinner between: puffs, as the carving of a dense body keeps the peaks standing with LumpBumps 1. 0 = thinner
        // at every peak and thicker along the borders between them, a honeycomb net with a hole at each peak: the
        // cyan specks of run_s118's launch column and the mesh on its pad fire's curtains. As until 2026-12-02
        // (written 2026-12-02).
        public static float LumpVeil = 1f;
        // The share of a veil's mottling by the lumps taken away: 0 = thicker and thinner by up to 0.7 of itself, as until
        // 2026-12-02; 1 = a veil left as it is. Mottled either way, thin smoke over the sky shows the lump noise's cells
        // (run_s120: a pad fire's curtains in a cell pattern, written 2026-12-02).
        public static float LumpVeilCut = 1f;
        // A dense body's lumps looked up on its face, along the normal, so that the carving is a height field on the face
        // and not blobs hanging free over gaps, and its inside (three quarters or more of what lies behind) left as it
        // is: 1. 0 = looked up where each sample is and the inside thinned with the skin, as until 2026-12-02 (a lattice
        // of dots wherever a dense body's edge is a wide ramp, ksp/build/run_s121, written 2026-12-02).
        public static float LumpFace = 0f;
        // The lumps' looks left out where they would change nothing (detail.glsl lumpReach): 1. 0 = always looked up, as
        // until 2026-12-02. Seven more looks a sample: a launch's picture took 31.7 ms with the lumps and 6.3 without
        // (ksp/build/run_s122, on the card, written 2026-12-02).
        public static float LumpSkip = 1f;
        // What counts as a dense body's skin, to be carved by the lumps: from LumpSkinK to four times it the edge figure
        // per cell, in what lies 3.5 cells further in (detail.glsl lumpSkin). 1 = as until 2026-12-02. Carving smoke the
        // sky shows through makes holes and specks of the noise (ksp/build/run_s122). Written 2026-12-02.
        // (8 since the evening of 2026-12-02, with LumpVeil, LumpVeilCut and LumpSkip at 1: ksp/build/run_s123. A launch's
        // specks 2.5 and 2.1 in 10,000 pixels of smoke where 9.3 and 9.8 with these at 1, 0, 0, 0 and 4.5 and 1.7 with no
        // lumps; a pad fire's 15.8 and 17.7 where 42.1 and 46.1, and 10.1 and 9.3; the picture 35.3 ms where 48.8.)
        public static float LumpSkinK = 8f;
        // Over 0: the lumps as a dense body's face moved in and out along its normal by the noise, so many cells from
        // trough to crest, and nothing carved: a veil is bent, not holed (view.comp, uLumpWarp). And LumpCrease: the
        // share of its scattered light a crease between two bulges loses. 0 = carved. Written 2026-12-02, off until flown.
        public static float LumpWarp = 0f, LumpCrease = 0f;
        // With LumpWarp: the noise's coordinates times this. Under 1 the lumps are wider: the moved face wants them
        // several cells across (at the carving's two or three it was fuzz, ksp/build/run_s124, written 2026-12-02).
        public static float LumpWarpScale = 1f;
        // How far the lumps fade where the younger layer of their carried coordinates has been strained too (the noise
        // drawn toward its middle by 1 / (1 + LumpFade x strain^2), the strain in units of LumpStrain): there the lumps
        // would be fibres. 0 = not at all, as until 2026-12-02 (written 2026-12-02).
        public static float LumpFade = 0f;
        // (p209, session 425) 1 = a dense body's skin made steeper about its half-way point by the lumps, its smoke kept,
        // instead of carved (detail.glsl erodeKeepF, uLumpKeep). Carved, a dense body drawn with 8 m cells came out 8 to
        // 14% smaller than the same held smoke drawn with 2 m cells and lost a fifth to a quarter of its optical depth,
        // where without the lumps it was drawn 14 to 18% larger (session 424). LumpKeepW: the steepened ramp's
        // half-width, in shares of the smoke a few cells further in; LumpKeepA: the spread of where the lumps put the
        // face, in the same shares; LumpKeepRamp: the width of the ramp the cells draw a sharp face as, in smoke cells.
        // 0 = carved, as until 2026-12-16. Written 2026-12-16, off until flown.
        // (p209b) LumpKeepReach: how far in, in smoke cells, the smoke a sample is set against is read (the carving's
        // 3.5): about as far as the cells smear a sharp face. At 3.5 a lighter lobe joined to a denser core was cut as the
        // core's skirt and a soft cloud metres deep at every cell size (session 425, ksp/build/run_s425). LumpKeepW 0.25:
        // 0.3 drew the 8 m windows' bodies nearest the finer cells' in session 425, 0.2 nearest in the model sphere.
        // The default since session 427 (2026-12-16), with LumpKeepW 0.3: nearest the finer cells' smoke in each of
        // session 426's held moments (IoU 0.70-0.91 where the carving had 0.57-0.85; one bench rough, blasts landed in
        // it), its picture 9 to 21% cheaper at 8 m, as steady in motion as the carving (ksp/build/steady_ways.py) and less
        // sparkly in a launch; its texture softer than the carving's pits, which the finer cells do not have
        // (ksp/build/detail_ways.py, detail_ref.py).
        public static float LumpKeep = 1f, LumpKeepW = 0.3f, LumpKeepA = 0.12f, LumpKeepRamp = 1.6f, LumpKeepReach = 1.6f;
        // 1 = in the picture a window that holds less smoke at a point than a window of another frame there gives way
        // to it; 0 = the first window whose box holds the point is drawn whatever it holds, as until 2026-11-30: an
        // empty standing window placed on the pad after a crash hid the blast's column for six seconds (view.comp).
        // OFF, and never flown: a blast's window adopts the smoke of the windows it replaces and their coarser windows,
        // on the other frame, keep a copy that the blast never touches; where the blast has cleared its own window,
        // this would draw that stale copy in its place. The crash's fault is mended where it arose (Flight.BlastNear).
        public static float OtherFrames = 0f;
        // (session 384) 1 = windows of two frames share their smoke and wind where they meet: each takes, every frame it or they
        // change, every window of another frame that the picture draws in front of it where they meet (Window.TakeAcross,
        // across.comp), and the window drawn in front lays that one's blasts' burst and pool fire where they reach into it
        // (Window.DrawnOver); 0 = they take nothing from each other but when one is made (p95), as until session 384: a
        // standing window's nest beside a crash's hid the crash's fire in its boxes, and it ended at a flat face and a flat
        // top (session 380, fr2b, Flight.ShareNests).
        public static float NestShare = 1f;
        // (session 384) 1 = a hand-over between two windows (a finer window's take into its outer one, a window's from one of
        // the same cells, NestShare's across two frames) is drawn over the box where they meet alone, into the spare volumes,
        // and that box put back (FluidSim.TakeSmoke, Kernel.RunBox, box.hlsl, boxcopy.comp); 0 = over the whole window each
        // time, and the spares made the window's own, as until session 384. NestShare's ten or so takes a frame cost a
        // millisecond of the graphics card's each frame the nests met, whole-window passes over windows they meet in a tenth of.
        public static float BoxTakes = 1f;
        // (session 613, 2026-12-28) 1 = the passes that carry and burn a window's smoke (cons, advect_scalar, holdsum, react: two thirds of a step's time on the
        // card, over every one of its smoke cells) do nothing in the blocks of eight cells a side that hold nothing, are near nothing and make nothing
        // (busy.comp, busywide.comp, idle.glsl, FluidSim.FindBusy); 0 = they work on every cell, as until now. What counts as something: so much smoke (BusySmoke,
        // g/kg of soot; three times it of white and drops, ten of dust), so many kelvins (BusyHeat) or so much damp (BusyDamp, g/kg) off the air's own. In air
        // near its dew point, whose lifting alone makes cloud, a block whose air goes up or down counts as well.
        // (session 614, 2026-12-28) BusyTight 1 = and in those blocks only the cubes of four cells a side that lie within the air's way in the step of a cube of two cells that holds
        // something (a blast's map marked two fifths of its window's cells, eight cells round everything, though its air went a third of a cell a step: a fifth now); 0 = whole blocks and all round them.
        // ReactBare 1 = the burning's pass is done, after the mixing, with cool air that holds nothing to burn or to fall.
        public static float Busy = 1f, BusySmoke = 1e-5f, BusyHeat = 0.2f, BusyDamp = 0.04f, BusyTight = 1f, ReactBare = 1f;
        // (session 614) KeepWay 1 = the carrying's second stage takes the paths the first one traced (advect_scalar.comp uWay); 0 = traces them again.
        // PackedP 1 = the pressure is solved four cells of a row at a time (mg4.glsl), the same answer; 0 = a cell at a time.
        public static float KeepWay = 1f, PackedP = 1f;
        // (session 613, 2026-12-28) 1 = the smoke's picture is drawn by dots: one line of sight for each two by two pixels a frame, through another of the four each
        // frame, the pixels kept and carried along with their own smoke between (Dots.cs); 0 = every pixel every frame, as until then. DotLines: the most lines a
        // kept pixel is the mean of; DotWiden: how far past what this frame's lines round it saw it may stand, in shares of their spread; DotSpread: what lines
        // spread from beside count for where nothing kept can be used; DotCalm: how far fine detail is let go where the lines keep finding something else than was kept; DotStepK: their march's step in smoke cells (StepK's);
        // DotPix: how wide the march takes a line for, in the picture's pixels (no step is shorter than 1.25 of that, smoke cells under .6 of it give way to coarser ones). DotShift 1: the smoke between two states of its air is drawn as far on as its wind has carried it, air over
        // DotFastest m/s (a jet, which is fed on) as if that fast; and the windows are then stepped and lit DotRate times a second at the most (0: as often as the level's stepRate says).
        // DotRamp 1: what such a step changed of the light, all over a place, comes in evenly over the pictures until the next (dotkeep.comp); DotFlash 1: but a flash, as much as the light there itself, at once. DotOuter: a window of
        // cells twice as large is stepped 2 to this power times as seldom (0: as often), its smoke going half as many of them in the same time.
        // DotTrust 1: kept samples give way where they foretell the new lines much worse than the lines beside do.
        // (a test, development builds) DotsBoth 1 = each frame's smoke drawn both ways, the middle half of the screen by dots on the left, whole on the right
        public static float DotsBoth = 0f;
        /// <summary>(session 614, 2026-12-28) The picture pass as a compute program over real 3-D textures (Volumes.cs), where the card can: the same picture in a third of
        /// its time. 0: drawn from the atlases as until then.</summary>
        public static float PicCard = 1f;
        // (session 614, 2026-12-28) The smoke's picture has no more lines than give a cell of the finest smoke in view PicCells pixels (0: the screen's own, as until then), no fewer than PicLeast nor than one in PicLarge of the
        // screen's; PicRound pixels to the radius of a craft's own dense trail, whose billows are drawn finer than any cell (Flight.FineLines).
        public static float PicCells = 5f, PicLeast = 540f, PicLarge = 2.7f, PicRound = 40f;
        public static float PicDots = 1f, DotLines = 4f, DotWiden = 0.35f, DotSpread = 0.35f, DotCalm = 1f, DotStepK = 1.5f, DotPix = 1f, DotShift = 1f, DotFastest = 60f, DotRate = 30f, DotRamp = 1f, DotOuter = 0.5f, DotTrust = 1f, DotFlash = 1f;
        // (a test) 1 = the map is made, the passes work on every cell all the same, and the log says what the blocks they would have left alone came to hold
        public static float BusyCheck = 0f;
        // (session 387) A window takes from the others (TakeFrom, and NestShare's takes) only in the frame before its step, or
        // when it is new or newly drawn in front of another (Flight.TakesNow). 0 = every frame its finer one changed, as before.
        public static float TakeOnTurn = 1f;
        // (session 387) NestShare: no take of a window of another frame that another window taken holds (Flight.ShareNests,
        // 0 = each taken).
        public static float SharePrune = 1f;
        // (session 387, for tests) 1 = a window newly drawn in front of one made or woken in the frame before takes that one's
        // smoke where they meet, as sessions 384 to 386 did (blocks of the new window's cells, and its face, in the window
        // drawn: Flight.NoteDrawnOver, 0 = not).
        public static float InheritFresh = 0f;
        // (p202, session 401) Where a window is drawn in front of a window of another frame whose cells are at most SeamCoarse
        // times its own, it keeps a band of SeamBand of its cells inside its faces (not over its floor on the ground) as that
        // one's: there it takes that one's whole state every frame, first (Window.TakeBand, Flight.SeamBands), and that one
        // takes its state only inside the band (across.comp's inset), each window's step reading the other's across the band,
        // as overlapping grids are joined. 0 = the window in front is wholly its own and the one behind takes it all, as since
        // p200: the front window reads its faces from its own coarser outer window alone, and where its air ran out through a
        // face toward a crash's column beside it, the column's smoke and heat stopped at that face and what the window behind
        // carried across was overwritten by the next take: the column rose along the face cut flat (session 393's n2).
        public static float SeamBand = 3f;
        public static float SeamCoarse = 1.3f;
        // (p202b, session 401) 1 = past that band, the deeper decides: a place is the window in front's where it lies as many
        // of its cells in from its sides as from the other's (from their tops and floors too unless both stand on the ground),
        // the one behind's where it lies deeper in that one, so the seam runs half way across where the two overlap, away from
        // both windows' faces, as overlapping grids are cut (each point taken from the grid it lies deepest in). A blast's
        // window is made about its fireball, so where it reaches into a standing window the fireball's column is its, whole.
        // 0 = the band alone (SeamBand cells).
        // (session 402, the default since) The band alone moved a crash's cloud 15 to 30 m into the standing window's face in
        // 4 to 7 s, where it stalled, and p200's take alone 30 to 55 m into it (the face's air, no window's to solve, kept the
        // burst's push: 14,000 m3/s); with the deep rule 3 to 7 m, and session 401's crashes with the standing window asleep
        // under 1 m (ksp/build/cloud_drift.py, plane_flux.py, line_fields.py; run_s402 w, v against run_s401 a, b). At the band's
        // inner edge, 3 cells in, the window in front's air is still its face's, read from its coarser outer window a step
        // or two late; half way across, both windows' airs are their own.
        public static float SeamDeep = 1f;
        // (p222, session 501) 1 = what a window takes through such a seam (the band, and past it where the other lies deeper)
        // is held as taken in its steps until its next takes, as a finer window's copy is since p206 (CopySwell): nothing
        // burnt or made there, its swelling what the copied wind's divergence says (seamheld.glsl). 0 = each of the two
        // windows burns the other's copy again, and makes a lent burst's gas in it, every step, as before. Session 500: a
        // blast in the air beside the climb's 8 m trail windows, its own 6.5 m window as deep as they round its fireball,
        // the deep rule's seam ran through the fire (40 m under it, 84 m to either side, flaring out above at 45 degrees):
        // a sheet of swelling along it (ksp/build/quiet_div.py) and jets of 300 to 590 m/s out of the fire 1 to 2 s on.
        // Held (session 501): no wind over 59 m/s, a third of the soot, the fireball rising whole; beside the standing
        // window, where the seams were made (session 504), the same to 2 % and no seam seen; a launch (507) the same; no
        // cost (on by default from 2026-12-18).
        public static float SeamHeld = 1f;
        // (session 624) 1 = through such a seam only the cells that lie wholly on the other window's side are held as taken; the
        // layer at the seam, whose faces are partly one window's and partly the other's, is this window's own to work out
        // (seamheld.glsl). 0 = held too, as until then: the wind's jump across the seam counted there as the gas's swelling, in
        // both windows, and nothing ever closed it. A rocket crashed into the sea with its great fire bursting on the seam half
        // way between two 2 m windows: 72 a second along that plane, winds of 70 m/s away from it on both sides for 11 s and
        // more, and the soot, dust and spray there made anew again and again: 1,470 t of soot at 25 s, where such a crash
        // holds 4 kg.
        public static float SeamWhole = 1f;
        // (p212b, session 438) 1 = a blow's dust (Flight.Thud) whose middle lies outside every window that takes sources, but
        // within its cloud's reach of one, is that window's, its middle moved inside it by as much (MovedInto), rather than
        // given a small nest of its own (SmallAt) that meets that window's air: two windows fewer and no faces of still air
        // in another's fire. 0 = a small nest of its own, as before. Sessions 433 to 435: with p211's passes joined, the
        // 1.6 t blast 60 m east of the pad was held in a low broad cloud by such a nest, its debris' thump 2 m outside the
        // standing 2 m window, whose 2 m window's north face ran through the fireball (the deep rule gave it half the fire).
        // (ThumpNear 1 the default since p212b, 2026-12-18: session 438's e60, three flights each way: the column and its
        // cap rise again, the share of the soot over 80 m at 15 s 0.29 to 0.41 against 0.14 to 0.18, 4.5 to 5.2 kg drawn as
        // before p211, and the frames 15 % faster, 25.7 to 26.5 ms against 30.2 to 31.1 from the blast to 18 s.)
        public static float ThumpNear = 1f;
        // (p203, session 402) 1 = a blast lent to a window (Window.Lent: of a window of another frame it is drawn in front
        // of, or since p202 that keeps a band of it) counts in that window's own burning, its soot yield (by mass) and, for an
        // explosive's, its fireball's stirring (OwnBurnt, BallR), only where it reaches into it: its fireball at its largest,
        // its burst's first gas or its pool fire, round where its own window lays it, within this window's box (as its burst
        // and pool are laid only where they reach). 0 = every lent blast, as before: since p202 a crash's window beside a
        // standing window with 100 kg of TNT in it, 110 m from the crash, burnt the crash's kerosene as the TNT's stirred ball
        // (run_s402 w3d: 2.9 kg of soot against 2.1 kg alone, run_s401 a3d; v3d: 11.4 against 5.4 to 7.2).
        public static float LentReach = 1f;
        // (p206, session 408) 1 = where a window holds a copy of a finer window's air (Window.TakeFrom from its nest's finer
        // window, TakeAcross from a finer window of another frame), its step neither burns nor makes anything there (react.comp
        // leaves those cells as taken), and its swelling there is what the copied wind's divergence already says (taken.glsl):
        // the finer window's own. Each take put the finer window's unburnt fuel back, and the coarser window's cells, four to
        // eight of the finer one's with the fuel and the air mixed in them, burnt it within a step, every step: in the crash
        // alone at 2 s (session 408's rw) its 4 m window swelled 33,677 m3/s in its 2 m window's box, that window 1,148 for the
        // same fire, 29 times (ksp/build/made_where.py, reburn_check.py). The swelling went out of the copied box as a wind of
        // its own, outward round every fire in a nest's outer windows; and where two nests met, the standing nest's coarser
        // windows burnt the crash's fire 16 m beyond the standing 2 m window's east face, and their outflow there blew in at
        // that face (forces.comp's face rules take an outer window's inward wind): the joined nests' westward wind of sessions
        // 403 to 408, 2 to 4 m/s along the ground 30 to 80 m west of the crash at 3 to 4 s (where the crash alone drew its
        // air in), growing from 1.5 s (ksp/build/judge408.sh). 0 = as before. The default since session 410 (session 409: the
        // joined 2 m windows' mean westward wind 0.18 to 0.005 m/s, the ground wind the crash alone's, the books within 1 to
        // 2%, no cost; held until the window's next takes, out of holdsum's sums, SharePrune only through a finer window).
        public static float CopySwell = 1f;
        // (session 616) 1 = a window filled from the others as it was made (Flight.TakeOthers: the coarsest first, the finest last, those too that go
        // for it) does not take them again at that frame's end (ShareNests, "starts from"), and one that wakes takes them in the order they are drawn in. 0 = as until
        // 2026-12-28: taken again in the list's order, the finest gone by then. A shuttle's fireball went over from its blast's 3 m window to a new one of 5 m,
        // and the launch's 4 m outer window's older copy of the ball was laid over it, up to that window's top: a ball with a level edge at 248 m
        // for two seconds (ksp/build/reel/mv4_left.jpg, mb1_boxes.jpg).
        public static float FillOnce = 1f;

        /// <summary>
        /// ((0.14.4), 2026-12-29) How far a blast's burst goes out in lobes, of its radius (0 = a ball, as until then). A tank tears open along its seams, and
        /// its gas comes out more this way than that. Made in a ball, every fireball was for its first tenth of a second a disc as round and smooth as a lamp.
        /// </summary>
        public static float BurstRag = 0.4f;
        // (p207, session 409) 1 = a window taking another frame's window's air (TakeAcross, across.comp) takes its heat as it
        // stands where every window keeps its air's state with height (OneAir): each cell's heat is then its excess over the
        // air at its own height, the same in both. 0 = as since session 384: put over this window's own air by the difference
        // of the two windows' own airs, the air at their middles, which differ by the air's cooling between them (8 m windows'
        // middles 248 m up, 4 m windows' 120, 2 m windows' 56): session 408's crash nest, made beside the standing nest, took
        // its 8 m window's air into its 4 m window 1.0 K colder than its own (x -208 to -130, 6 GJ short, ksp/build/
        // own_books.py), and a 4 m window holds another nest's 2 m window's copy 0.5 K warm. The default since session 410 (the
        // made-up crash and waker joined held 2.1 to 2.3 GJ of heat in their own cells, the two alone 2.2, without it -6.2 to
        // -7.1; the crash's 2 m window's mean updraft at 8 s +0.16 m/s, alone +0.175, without it -0.02: ksp/build/judge410.sh).
        public static float AcrossAir = 1f;
        // (p208, 2026-12-15) 1 = where the picture hands a window over to the next window holding the point and that one is
        // handing itself over too, near its own face, its handover is kept: of the three windows' shares the least is left
        // out (view.comp uFallSeam; two windows shaded a sample, round 9i). 0 = as until then, the next window drawn whole.
        // A window coming in (a blast nest's outer window that took other frames' smoke, p95; a fire's window) draws the next
        // window holding the point almost wholly at first (its margin 3 H / Presence^3), and where that one's box ended inside
        // it the picture went over to the window after at a plane: session 410's t7B at 4.0 s, the column cut by a straight
        // vertical edge at the 5,377 kg blast's 2.5 m window's east face (x -176.1) inside the battery flash's 2 m outer
        // window, 0.35 s old at Presence 0.14 (sieve-like lumps on one side, the standing nest's 4 m window's smooth smoke on
        // the other; ksp/build/march_replica.py). (p208b) 1 = only where the window handing over or the one it hands over
        // to is coming in (its margin over its usual three cells, p95; the second: a new blast nest's outer window
        // drawn whole in the blast's own window's three cells, and beyond its face hardly at all): over every settled
        // window too (2) it cost 4.4% of the picture in session 412's launch at 26 s, seven windows, where a settled
        // window's three cells leave little of the next one's faces bare. While nothing comes in the picture is given 0
        // (Flight.FallSeamNow), so a driver that folds held-still values can leave the work out of the program.
        // (p208c, the same day) The three shares are now the whole chain: every window holding the point from the one
        // handing over on, finest first, takes its own handover's part of what the finer ones left, the two largest drawn,
        // each less the third largest. p208's three shares took t7B's cut off and laid as much on the next window's face
        // (#23's, 3.9 m off, seen edge-on too: ksp/build/share_march.py over the fields, the window mix changing by 0.32 to
        // 0.49 between pixels side by side, 0.41 to 0.44 without it, the chain 0.06 to 0.10); session 415's t7R32 at 3.2 s,
        // a nest coming in at 0.28 drawn as a box with a flat top (FallSeam 0, twice), p208 a straight-sided streak of
        // fire beside it (another window coming in, the next one's next), the chain neither (share_march).
        // (p208d, the same day) The two windows drawn the finer first, as until p208c, and the chain only where the window
        // handing over or the next one is coming in or going (view.comp comingWin, p208b's gate back). p208c ran the chain
        // wherever a window handed over and drew the larger share first (the two swap halfway across a margin, so a warp's
        // threads can shade different windows at each of the march's call sites): session 416's benches cost 20% more with
        // the same samples shaded. Session 417 (the middles of the benches' leasts): while a window came in, 7.0% (t7K32;
        // in p208c's order, FallSeam 3 for tests, 28.6%) and 4.5% (t9K32; 3.7%); where none did, nothing (t9K45 0.0%, the
        // launch at 26 s, seven windows, 0.4%). So 2 since session 417: the work only where a window comes in, and no value
        // changing for a driver that folds held-still ones to build the program over (1 gives 0 while nothing comes in).
        // (tests, session 420) Over 0: the smoke's picture is what each ray lets through (the plain transmittance, Tr) times this,
        // as grey, with nothing of the scene behind it: the game's own march to set against share_march.py's replica of it over
        // the fields (ksp/build/tr_check.py), with no light to tell windows apart by (0 in play).
        public static float PicTrOnly = 0f;
        // (tests, session 424) Over 0: windows whose air cells are finer than this many metres are left out of the picture
        // (Flight's ranking of the windows to draw), so that the coarser windows round them draw their own copies of that
        // smoke: the same smoke drawn at two cell sizes in one held moment, to judge the lumps against the finer drawing
        // (0 in play).
        public static float PicFinerOut = 0f;
        // (p219, tests: 1 = the trail windows left out of the picture and the climb's tube drawn in their place, all along it,
        // for the picture bench to draw the same held smoke both ways: the windows' light against the tube's)
        public static float PicKeepersOut = 0f;
        public static float FallSeam = 2f;
        // (p95) How long a window takes to come in (Window.FadeIn): a new blast nest's outer window that took other frames'
        // smoke, a window of mine taking over in Inherit, a fire's window. 2.5 s. For tests: session 415 held them coming in
        // for 20 s, so that p208's cases stood while the smoke reached the windows' faces.
        public static float FadeInTime = 2.5f;
        // (p202, for tests) 1 = when a test writes the fields out (Flight.DumpFields), the first frame with a step after writes
        // them again after the steps and before the hand-overs, as tag + "_pre": what the takes overwrite (take_erase.py).
        public static float PreTake = 0f;
        // (session 386, for tests) 1 = in a frame whose parts on the graphics card are logged (after each test picture), each
        // pass of the hand-overs is waited for and logged by itself, after a wait alone (FluidSim.PassDone, Flight.Mark).
        public static float ProfileTakes = 0f;
        // (session 452, for tests) n >= 1: the frame a trail window is made in (1), or n - 1 frames after it, timed part by
        // part on the graphics card and logged (Flight.ProfileOnce), for the stutter of a climb at the high settings: the
        // frames one to three after a trail window was made 25 to 140 ms where the middle frame is 16 (session 450).
        public static float ProfileTrail = 0f;
        // (p215, session 452) n >= 1: what the last frame that made a window asked of the atlas, kind by kind, kept made ahead
        // in its spare stacks, n textures a frame at the most (Atlas.Ahead), so that the next window made finds its volumes
        // made; 0 = each window's volumes made in the frame it is made, as before. Session 450's t0, the game's first
        // flight: the frames after each trail window made with new volumes 57 to 138 ms, the middle frame 16. Sessions 455
        // and 457: the making 2.0 ms on the card where it was 39.7, but some 330 MB more held through the climb, and the
        // hitch it spares is a game's first flight's alone: off.
        public static float MakeAhead = 0f;
        // (p216, session 458) 1 = the volumes a light solve works in, writes before it reads and nothing reads after it, lent:
        // one set for every window of a size (SmokeLight, Atlas.Borrow). Session 458: a window at the high settings 150 MB
        // where it was 182, a climb of 21 windows 3.74 GB where it was 4.34, the pictures alike within the same flight flown
        // again. Sessions 460 and 461, a crash's windows and a warhead's at the pad: no fault, and of six flights of the
        // warhead, three each way, one lent came out the scene of two not (1.33 and 1.40 of 255 from them, they 1.30 from
        // each other). The default since session 461 (with LendWind); 0 = each window its own, as before.
        public static float LendLight = 1f;
        // (p216b, session 459) 1 = and the wind grid's volumes a step works in, writes before it reads and nothing reads after
        // it, lent: the first stage's carried wind and its mass, the means for the mixing, the vortices and their force,
        // the eddies' smoothed viscosity (FluidSim). Session 459: 138 MB a window at the high settings where it was 150, the
        // climb's middle frame 18.3 ms against 20.5 and 22.6 without (its slowest 1 % 25.8 against 32.2), the pictures alike;
        // an inner window reads of its outer only vel[0], p[0][0], a[0] and b[0] (WithOuter), none of them lent. The default
        // since session 461 (see LendLight).
        public static float LendWind = 1f;
        // (p217, session 459) >= 0: the textures of volumes given up kept for the next of the same make up to so many MB
        // (Atlas.SpareBudgetNow); below 0, Atlas.SpareBudget's 480 MB, as before. Session 458's climbs kept 380 to 480 MB of
        // them from 30 s on, on a card that had no room for the game's own textures; session 459's C kept 160, its middle
        // frame 21.2 ms against B's 18.3, within the spread of two flights alike (A's 22.6, D's 20.5): nothing gained, so
        // kept at 480.
        public static float SpareMB = -1f;
        // (p251, 2026-12-19, session 583) The card's memory guard (SmokeFlight.GuardCard), four times a second: the game's
        // room on the card is the least of the system's budget for it less what it holds (DXGI), and the card's own memory
        // less what every program holds of it (Windows' counter, CardMemory.AllUsedMB), which the budget leaves out. Short
        // (under CardLowShare of the card's own memory, or CardLowMB if more: session 583's card moved the game's things
        // off it with 0.7 to 1.5 GB of its 16 free by the counter), or what the game holds on the card fallen by more than
        // CardDropMB that its volumes do not explain (the system moving its things off the card): the kept textures are
        // freed, no trail windows are merged (a merge makes a window before it frees two), and their number is lowered by
        // one each time a faded one could have gone, down to one, the oldest faded out as under the climb's tube. Easy
        // (CardEasyMB over short) for ten seconds: the number up by one, the kept textures' budget back. Session 582: with
        // six trail windows the climb's game held 4.4 GB on a card of whose 16 a language model's server held 9, and the
        // system moved its things off the card for seconds at a time (frames of 100 to 260 ms, the slowest 1% at 7 frames
        // a second); with one, 2.7 GB of volumes against 3.6 and none of that, the middle frames the same (the steps a
        // frame are held at StepsAFrame whatever the windows, 0 = off, as before).
        public static float CardGuard = 1f;
        public static float CardLowMB = 600f, CardLowShare = 0.1f, CardEasyMB = 900f, CardDropMB = 300f;
        // PicCut (p109, 2026-12-05): 1 = a standing window fed by nothing is marched only in the box its smoke was last found
        // in (Window.Cut), as until now; 0 = every window in its whole box. A switch to turn over held smoke where a
        // picture has straight edges: no blending is done at a cut box's face (run_s194 kwf_high, the red block).
        public static float PicCut = 1f;
        // 1 = where a fine window's thin smoke is drawn from the coarser window around it is told by the coarse level
        // blended between its blocks; 0 = block by block, as from 7zo's BlockSkip until now: squares of grainy and of
        // smooth smoke along a fragment's thin trail (written 2026-11-30, not flown).
        public static float SoftGive = 1f;
        public static float SolidSoot = 0.2f;               // a solid-propellant blast's soot, as a share of the plan's figure for it (Lab.Blast; 1 = as until 2026-11-30: dark grey)
        // (0.14.4) ThumpSkirt: the dust of a blow on the ground with nothing burning goes out as a low sheet, its rim at so many times two and a half sevenths of the blow's speed (4 to 20 m/s); 0: a ball of it that hangs, as until 2026-12-28.
        public static float ThumpSkirt = 1f;
        public static float ThumpHolds = 0f;                // 1: a dust burst sets the wind inside its ball to its stirring alone, as until 2026-11-25 (forces.comp)
        // Cells beyond a face at which a window inside an outer one reads that window's wind, for what comes in through
        // the face (forces.comp). 3 is the outer window's first face of its own, one of its cells out: what arrives at
        // the face is what comes in. (12 until 2026-11-25, found in the prototype with 2 m cells and a rocket going
        // straight up. In the game a trail leans, and by 55 m up, twelve cells at the lowest level, it is to one side
        // of where it meets the face and turns upward seconds sooner: the lump on every launch column, run_s83.)
        public static float OutFar = 3f;
        public static float VentSpeed = 140f;               // m/s the gas leaves a trench end at. A real trench's few metres of
                                                            // opening pass the steam at 100 to 150 m/s; at the 60 m/s of the stock
                                                            // pad's own smoke the exits were 11 m across and their first smoke
                                                            // rolled up into two round balls (proto/first_seconds.py, pad_trench.py)
        public static float VentGust = 0.4f;                // how far the flow at a trench end swings about its mean
        // p164 (2026-12-06; Window.SetSources): a trench end's made jet came out as a ball and rose as a column (the owner:
        // "two rows of columns"). VentHold 1 holds each end's jet at its exit speed with a second source over the same cone
        // that sets the wind and leaves what the gas carries alone, at VentHoldRate a second (60: 0.63 of the way a frame);
        // VentMade 0 lays the ends as sources that set the gas inside them, as until 2026-11-27 (session 14's long low jets).
        // VentHoldGain: the held speed over the exit speed (a source that sets the wind gives less push than the jet it is
        // set to, emit.glsl: its speed falls to its rim and down its cone).
        public static float VentHold = 0f, VentHoldRate = 60f, VentMade = 1f, VentHoldGain = 1f;
        // p164b (Window.VentMouth): each trench end's jet starts at the foot of the pad's mound in front of its vent and lies
        // over the ground under its cone from there on (0: over the highest ground within its radius of the vent, which is
        // the mound's top: the jets were laid 3 to 8 m over the ground they blow along, session 268). (1 the default since
        // session 269: the jets lie on the ground they run along, the smoke under 8 m over it 53 to 63% where 23 to 36%.)
        public static float VentFoot = 1f;
        // p164c (Flight, Window.PadMix): 1 = the standing window and its outer windows mix by the eddies their cells cannot
        // hold, by the rule a blast's windows have (only what is missing, MixElse): a trench end's jet, three metres across in
        // cells of two, ran out along the ground as an even tube 16 m high to 110 m out and neither slowed, spread nor rose
        // (session 268, the owner's "two rows of columns"); 0 = a rocket's windows mix nothing, as since p113.
        public static float PadMix = 0f;
        // p166 (2026-12-06; emit.glsl uEmFan, Emitter.Fan): each trench end's gas leaves fanned out sideways, at the cone's
        // sideways rim VentFan across for 1 along, at its middle straight on, as a wall jet spreads along the ground (some
        // 0.3 of the way out across against 0.05 up) and so slows and lets its warm gas lift off; 0 = all along the cone's
        // axis, as until now (each end an even tube 16 m high and ten wide to 150 m, 140 m/s to the window's edge: the
        // owner's "two rows of columns", session 269, which neither VentFoot nor PadMix changed). 0.8 the default since
        // session 271 (sessions 270 and 271: wider and shorter, and with PadWaterHeat 3 billowing up at their ends).
        public static float VentFan = 0.8f;
        public static float WaterReach = 60f;              // metres of climb over which a jet still raises steam from the pad
        public static float GroundDust = 200f;              // g of dust picked up per kg of exhaust landing on bare ground

        public static float WhiteAlbedo = 0.999f;           // how much of the light a grain of white smoke (a solid motor's alumina) sends on:
                                                            // 0.995, as first written, greys a thick cloud by a third (proto/test_mix.py)

        // ---- for finding faults (leave alone otherwise)
        public static float SgsGain = 1.8f;                 // synthetic eddies below the grid in the smoke's advection (0 = off; 1.2 until
                                                            // 2026-11-24: with more of them the first puffs billow instead of rolling up smooth)
        // 1 = every window weighs its white smoke three times a step and a picture's log line says where it came from
        // (FluidSim.Budget, budget.comp): sources and burning, the carrying against what the carrying owed, other
        // windows. A gauge: three read-backs a step and window. (A first cure tried without it, thinning what a cell
        // read by the traced wind's swelling, made smoke a hundredfold: ksp/build/run_s160.)
        public static float Budget = 0f;
        // The made-up eddies' gain in every window but the standing one and the follower, as a share of SgsGain (1 =
        // the same; a small share, not 0, keeps the wind's friction, which SgsGain 0 switches off). Written
        // 2026-12-03 to split the nest's excess of smoke (ksp/build/run_s166, ksp/build/nest_books.py, face_flux.py).
        public static float SgsCoarse = 1f;
        // The made-up eddies fade out at the joins between windows over so many of each window's cells (FluidSim.JoinFade,
        // grid.glsl joinFade); 0 = not at all, as until 2026-12-03. Written that day (p73) for the nest's excess of smoke:
        // the coarse window's eddies, three of its own cells across, carried smoke out of its copy of the fine window
        // about twice as fast as the fine window's let it go (ksp/build/run_s166, nest_books.py, to be flown).
        public static float SgsJoinFade = 0f;
        // Test switches for the smoke's carrying (advect_scalar.comp): a cell's backward path traced in so many
        // two-piece parts, and 0 = the second, correcting stage hands on the first stage's reading as it is.
        public static float TracePieces = 1f, Mac = 1f;
        // The made-up eddies' strength as the smoke's carrying reads it: spread SgsBlur times over each cell's
        // neighbours (sgs_smooth.comp, a pass over the wind's grid each) and held under SgsCap m/s (0 = no limit).
        // As the strain gives it, the strength jumps from 2 to 78 m/s within a cell or two beside a jet, and a
        // launch in one window held 0.71 of its smoke at 18 s where 1.01 without the eddies (ksp/build/run_s163).
        // Spread four times and held under 8 m/s it held 0.94 (2 and 10: 0.90), its billows kept (ksp/build/run_s165,
        // eddies_onewindow.jpg). Offline (ksp/build/eddy_look.py) a crash cloud's eddies were all under 4 m/s and a pad
        // fire's soot lay 7% where they were over 10: the cap is for rocket jets.
        public static float SgsBlur = 4f, SgsCap = 8f;
        // ((0.14.4), 2026-12-28; grid.glsl sgsVel) 1: the made-up eddies' noise stands over the ground, not in the window that follows a craft
        // (0: as until then). (Tried the same night and taken out: where the wind crosses an eddy in less than its life, a noise of its
        // own every step, for the dust that streams out from under a jet is combed into hairs by one that stands. The hairs stayed as
        // they were, 4.7 against 5.6, and the billows of a launch on sand came out less round.)
        public static float SgsStay = 1f;
        // ((0.14.4), 2026-12-28; cone.glsl) 1: what the ground sends up counts as open to a cloud's faces that look down on it; 0, as until
        // then: a face's view that ended on the ground was counted closed, and the lower half of a cloud's shaded side was near black.
        public static float GroundSees = 1f;
        // ((0.14.4), 2026-12-28; composite.comp, Window.Unfilm) 0: the smoke's darks are shown as light, not pressed down by a film
        // curve's foot, which nothing of the game's own is shown with; 1, as until then: dust and soot in the shade stood three times
        // and more as dark as ground and rockets of their colour beside them. (The airless blasts keep it: they were made by it.)
        public static float FilmToe = 0f;
        public static float Moist = 1f;                     // 0 = no condensation or evaporation: water stays as it was put in
        public static float Tracer = 0f;                    // g/kg of plain white smoke added to every source: it is carried and never evaporates

        // ---- blasts
        public static float BlastT = 2200f;                 // K above the air: the first hot gas of a propellant explosion (research/02)
        public static float BlastFuel = 0.40f;              // the part of it still to burn in air (0.25 until the smoke's mass was
                                                            // conserved: the burst's 2,500 K holds a seventh of the heat of the fuel
                                                            // that goes up, and the rest is this, with what radiates away)
        // (p137, 2026-12-05) BangBurnt: of the fuel an explosive's burst leaves to burn in the air (its afterburn: half a
        // propellant's share, BlastFuel (1 - 0.5 Bang), 0.2 of the burst's gas for TNT), the share burnt as the burst is
        // laid, with the air it takes (Stoich kilograms to the kilogram) and the heat it gives: that much more gas, at the
        // flame's heat, with the soot and water of what burnt (Window.SetSources). A TNT fireball's afterburn is over in
        // its first tenths of a second, its gas stirred into the air by its own blast faster than a grid of metres can
        // stir it; left to the grid it burnt for seconds, and the cells about the last of its fuel are drawn at a flame's
        // heat (the own-gas rule, SegFuel 0.003): session 210's 90 kg bomb showed fire at over half its most for 1.75 s.
        // 0 = as until now; propellant blasts (Bang under 0.5) are never touched.
        // (Session 212: alone it makes no fireball at all. With 0.6 to 1 of the afterburn burnt so, the 90 kg bomb's
        // fire is gone within 0.1 s of its burst, a black lump from then on: the burnt gas has no fuel, so the own-gas
        // rule takes it at its mean, and the grid's mixed, sooty skin round it, a few hundred kelvin, is all that shows.)
        // (Session 213: WRONG, to stay 0. With p137b's drawing and cooling it is still black (hc1, hc6; hc4 with half of
        // it, a flash): the gas is cold, not only drawn dark. 0.2 s after the burst the hottest of the 90 kg bomb's cells
        // was +648 K, 43 % burnt gas and 57 % air: the burst's own outflow stirs more than its mass of air in at once.
        // Left to the grid, that air is what burns the fuel; burnt in the burst with its air, the gas is laid four times
        // as large and the grid then stirs the same air in again, which only cools it. The duration was the burnt gas
        // never cooling, not the burning: OwnBurnt and FireballStir below.)
        public static float BangBurnt = 0f;
        // (p137b, 2026-12-05) An explosive's fireball as the stirred, sooty ball it is, in the windows of a blast of an
        // explosive (Bang over a half: Window.SetSources sets FluidSim.OwnBurnt and BallR there, nought elsewhere).
        // OwnBurnt: how far its burnt gas, with no fuel left, counts as flame gas all the same, drawn and radiating at its
        // own heat with its soot in sheets, while a fire's gas 300 K over the air is here or next door (react.comp,
        // optical.comp, coarsen.comp). Its lumps are stirred into the air, not yet mixed with it, as the flame's are.
        // FireballStir: its fire gas loses its heat as a stirred black sphere of the fireball's radius does, sigma T^4
        // from all its face taken from all its body, dT/dt = -3 sigma T^4 / (rho cp R), R half FireballDiameter, times
        // this (react.comp, uBallR). Left to the grid only the cells facing the open air radiated, and the 90 kg bomb's
        // burnt gas was still +2,114 K a second after its burst (session 211). The thick sphere's times are the observed
        // durations of fireballs (research/02, 3.5: half a second at 2,200 K for 5 m). 0 = as until now, both.
        // (OwnBurnt 1, FireballStir 1 the default since p137c, 2026-12-05: session 213, hc3: a 90 kg bomb's fire over a tenth of its most for 0.65 s where 2.55 s, a bright ball then dark smoke with a glowing heart, as a TNT fireball; the jets of earth (p136b) as session 210's fj1.)
        public static float OwnBurnt = 1f, FireballStir = 1f;
        public static float PoolFire = 1f;                  // the ground fire a liquid-propellant blast leaves: times the pool's radius (0 = none)
        public static float OwnGas = 0.004f;                // smallest share of a cell that is not fresh air for that gas to be treated
                                                            // as flame gas at its own temperature (the edge of a fireball is part
                                                            // fireball and part air, not lukewarm soot); 0 = evenly mixed cells
        // OwnNear (p103, 2026-12-05): in the picture (optical.comp) the rule holds only where a fire's gas so many kelvin
        // over the air is in the cell or next to it (0 = wherever fuel is near, as until now). OwnTrue: 1 = no more heat is
        // taken for a gas's own than a fire's gas can carry; past it the cell is drawn at its mean (0 = as until now).
        // For the straight-edged burning patches of a Duna crash: a trace of the climb's exhaust, which never burns there,
        // and a little heat from the fragments' fires, drawn at 2,830 K (ksp/build/run_s192, owngas_rules.py). (300 and 1
        // since session 193, p103b: the three Duna crashes' brightest 15 to 22 thousand cd/m2 where they were 59 to 373
        // thousand, the fires still drawn; a Kerbin launch unchanged.)
        public static float OwnNear = 300f, OwnTrue = 1f;
        // OwnNearSim, OwnTrueSim (p105, 2026-12-05): the same two gates in the simulation's copy of the rule (react.comp: where
        // fuel catches, how fast soot burns out, how flame gas radiates). 0 = as until now: on Kerbin a trace of exhaust
        // warmed by a fragment's fire is taken at the rule's cap, its fuel catches and its soot burns out in some four steps.
        public static float OwnNearSim = 0f, OwnTrueSim = 0f;
        public static float Conserve = 1f;                  // 1 = smoke is carried per volume, so mixing conserves its mass and heat
        // The share (times 1 - (its cell / its nest's coarsest cell)^2) of the change a coarser window's scattered light
        // makes in a frame that the window inside it takes before its own sweeps (difcarry.comp, Lighting.Solve):
        // the broad part of the light settles four times as fast on a grid twice as coarse, and a fine window's was
        // seconds behind moving smoke, a darker box in a launch column (ksp/build/run_s129, run_s131). 0 = off:
        // flown it mended nothing (ksp/build/run_s132: the light as far behind with it as without, and worse with
        // half the sweeps), and timed coming back from a kick it gained a tenth (run_s133, written 2026-12-02).
        public static float LightCarry = 0f;
        // 1 = the last of a frame's over-relaxed light sweeps is a plain one (Lighting.Solve). 0 = off: flown
        // (ksp/build/run_s140) it took a twelfth off the film's frame-to-frame change (0.339 for 0.367 grey levels at the
        // high level, 0.488 for 0.532 at medium) and put the light half as far behind again (+2.0 for +1.3 grey levels
        // in the mean at high, +1.9 for +1.1 at medium): the lag is the fault that shows (written 2026-12-02).
        public static float LastPlain = 0f;
        // How far the light sweeps over-relax a cell whose light changes by much of itself in one sweep (difjacobi.comp):
        // the step past the plain update is omega - 1 over 1 + (r / SorKnee)^2, r the largest change of a colour over
        // its new value. Over-relaxed in full, a cell whose light fell by over three fifths in a sweep (a flame moving
        // off, a shadow falling) went past nothing and was held there, its light gone for a frame, red first where the
        // flame's orange light fell away: the low level's one-frame navy blots (ksp/build/run_s172, the probe's "jump"
        // lines). Below 2 / (omega - 1), 2.86 at 1.7, no sweep goes below nothing; at 0.5 none lands more than 17.5%
        // from its plain update, and the broad part, a few percent a sweep, is over-relaxed as before (0 = off (p77)).
        public static float SorKnee = 0.5f;
        public static float GridShare = 0.8f;               // the share of the coarser grids' answer the scattered light takes in a
                                                            // multigrid cycle (Lighting.cs): they make it a little too large, and at
                                                            // 0.7 to 0.9 a ball and a launch column both settled fastest
                                                            // (proto/test_mg_light.py)
        public static float ReadOuter = 1f;                 // 1 = a window reads the wind and smoke outside its sides from the coarser
                                                            // window around it (0 = still, clean air out there)
        public static float InletLoss = 1f;                 // 1 = air entering a window's open side pays Bernoulli's inlet loss; without
                                                            // it a rocket's downwash keeps pouring into the standing window after
                                                            // the rocket has gone, and blows the pad's cloud away
        public static float FlameAir = 0.5f;                // excess air the flame gas carries, as a share of its own mass
        public static float FlameRad = 1f;                  // 1 = flame gas loses heat as a surface does
        public static float SootOxFlame = 60f;              // how many times faster soot burns out in flame gas
        public static float SootSheets = 1.5f;              // thickness of the sheets a flame's soot lies in, m (0 = spread evenly)
        public static float SootOx = 0.6f;                  // 1/s soot burns out in hot gas with oxygen left
        public static float Cool = 55f;                     // K/s radiative cooling at 1000 K (fourth-power law)
        // (p156, 2026-12-06) 1 = gas cools by k (T^4 - Ta^4), taking in the glow of the air round it as it gives off its own;
        // 0 = by k T^4, as until now, which took 0.4 to 0.5 K a second from smoke a few kelvin over the air whatever its
        // warmth (react.comp): a pad's cloud or a fire's smoke lost what it rises on within a minute. A fireball's
        // cooling is as it was (at 1,000 K the air's own takes off under 1%). On by default from 2026-12-06 (the release).
        public static float CoolNet = 1f;

        /// <summary>Read the TUNING node: every public static float here by its own name; EXHAUST nodes change a recipe
        /// (name = solid, kerolox, methalox or clean, then any of its numbers).</summary>
        public static void Load(ConfigNode root)
        {
            if (root == null) return;
            var tuning = root.GetNode("TUNING");
            if (tuning != null)
                foreach (var f in typeof(Tune).GetFields(BindingFlags.Public | BindingFlags.Static))
                    if (f.FieldType == typeof(float)) Read(tuning, f, null);
            foreach (var node in root.GetNodes("EXHAUST"))
            {
                string name = node.GetValue("name");
                Exhaust e = name == "solid" ? Exhaust.Solid : name == "kerolox" ? Exhaust.Kerolox : name == "methalox" ? Exhaust.Methalox : name == "clean" ? Exhaust.Clean : null;
                if (e == null) continue;
                foreach (var f in typeof(Exhaust).GetFields(BindingFlags.Public | BindingFlags.Instance))
                    if (f.FieldType == typeof(float)) Read(node, f, e);
            }
        }

        static System.Collections.Generic.Dictionary<string, float> defaults;
        /// <summary>Every number here back to what the code says (a test's own TUNING node must not leak into the next test).</summary>
        public static void Reset()
        {
            var fields = typeof(Tune).GetFields(BindingFlags.Public | BindingFlags.Static);
            if (defaults == null)
            {
                defaults = new System.Collections.Generic.Dictionary<string, float>();
                foreach (var f in fields) if (f.FieldType == typeof(float)) defaults[f.Name] = (float)f.GetValue(null);
                return;
            }
            foreach (var f in fields) if (f.FieldType == typeof(float) && defaults.ContainsKey(f.Name)) f.SetValue(null, defaults[f.Name]);
        }

        static void Read(ConfigNode node, FieldInfo f, object target)
        {
            string s = node.GetValue(f.Name);
            if (s == null) s = node.GetValue(char.ToLowerInvariant(f.Name[0]) + f.Name.Substring(1));
            float v;
            if (s != null && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) f.SetValue(target, v);
        }
    }
}
