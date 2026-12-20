// (p157, 2026-12-06, Tune.SmokeRound) What a pass writes into a half-float volume, stored without a lean.
// The smoke's volumes are half floats, 10 bits after the point, and every step writes them four times over (cons.comp,
// the carrying's two stages, react.comp) and the coarser windows once more a frame (restrict2.comp). A store that
// rounds each value to the half float below it (towards nothing), as a graphics card may when it writes a half-float
// target, takes half a grain from every cell at every write: some 0.036 per cent, a seventh of a per cent a step, and
// several per cent a second. A nuclear cloud's heat and dust were seen to go at 4 to 6 per cent a second in every window
// alike, the air burst's as the ground burst's, with nothing in the reckoning to take them (session 255,
// ksp/build/nuke_books.py: the dust, its last write not rounded by chance as the heat's is, went the faster). Flown
// against SmokeRound 0 (session 256): this card's stores do lean so. The air burst kept 3.10 TJ of its heat at 60 s with
// this and 0.90 without, its dust 5.8 t and 1.3; a launch's pad cloud 1.5 to 2.1 t at 60 s and 49 kg (session 257).
// So the value is put on
// one of the two half floats either side of it here, by chance as near as it is to each, and the store has nothing left
// to round: on the average every sum is kept, for an error the size of the grain's own. (A float's bits: the half
// float's ten bits after the point are its own first ten, and the thirteen under them are what the half cannot hold;
// a random number of 13 bits added to them carries into the tenth bit as often as they are a share of it.) Values under
// half's smallest normal number (6.1e-5) are left to the store, as are those that fill none of a half's range.
uniform int uRoundSeed;     // differs every step (FluidSim.RoundSeed)
uniform float uRoundOn;     // 1 = on: the smoke's volumes, and the lumps' carried coordinates (advect_tc.comp)
// (p157b, Tune.WindRound) and the wind's, where they are half floats (Tune.WindFull 0): advect_vel.comp, forces.comp,
// project.comp and a coarser window's take of a finer one's wind, four or five stores a step. Leaning towards nothing,
// they slowed every motion by a seventh of a per cent a step, as a drag no air has.
uniform float uRoundWindOn;
// (p228, 2026-12-18, Tune.RoundShare) 1 = the smoke's stores draw one chance for the whole window, store by store and
// step by step, where each cell drew its own. Drawn cell by cell, a store lifts some cells of a block and not others,
// and every bound that takes the most of several cells takes the lifted ones: the carrying's hold (the most of the eight
// cells it reads between), the take-back's (its block's most, p223). By a fireball's rim, where the burnt gas lies at the
// flame's heat and MacCormack's answer is held at that most in cell after cell, the take-back filled the block up to its
// luckiest cell, a grain of the heat per volume a step (10 to 16 K there: 1 - Ta/T near 0.9 has 2^-11 to a grain): the
// rim of session 518's air blast at +2,900 K where its flame gives +2,200, 400 to 600 cells over +2,300, with this
// rounding, MacCormack and the take-back each needed (one off, none over). One chance for every cell keeps their order:
// a cell under another stays under it, the most of the rounded cells is the rounded most, and nothing is lifted by
// luck; each cell is still rounded up as often as it is near the half float over it, so every sum is kept as before.
uniform float uRoundShare;
float toHalf1(float v, uint r) {
    if (!(abs(v) >= 6.104e-5) || abs(v) > 65504.0) return v;
    return uintBitsToFloat((floatBitsToUint(v) + (r & 8191u)) & 4294959104u);
}
// k: which store of the step this is (each kernel its own), so that two stores of one cell do not round alike
vec4 toHalfAny(vec4 v, ivec3 c, int k, bool share) {
    uint h = uint(16 * uRoundSeed + k) * 2654435761u;
    if (!share) h ^= uint(c.x) * 73856093u ^ uint(c.y) * 19349663u ^ uint(c.z) * 83492791u;
    h ^= h >> 16; h *= 2146121005u; h ^= h >> 15; h *= 2221713035u; h ^= h >> 16;
    return vec4(toHalf1(v.x, h), toHalf1(v.y, h >> 6), toHalf1(v.z, h >> 12), toHalf1(v.w, h >> 19));
}
// (as statements, not ?: : Direct3D works out both sides of that)
vec4 toHalf(vec4 v, ivec3 c, int k) { if (uRoundOn < 0.5) return v; return toHalfAny(v, c, k, uRoundShare > 0.5); }
vec4 toHalfWind(vec4 v, ivec3 c, int k) { if (uRoundWindOn < 0.5) return v; return toHalfAny(v, c, k, false); }
