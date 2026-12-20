// (p159, Tune.HoldBack; p205, Tune.HoldSigned 2) The carrying's take-back, shared by react.comp, which gives each cell
// its share, and since p223 by holdsum.comp, which replays it to find what would go past its block's most.
// holdBack: the scale of a block's fuel, burnt gas and smokes, 1 - what the hold changed over what the block held.
vec4 holdBack(vec4 d, vec4 p) {
    vec4 f = clamp(1.0 - d / max(p, vec4(1e-20)), 0.0, 2.0);
    return mix(vec4(1.0), f, step(vec4(1e-20), p));
}
// holdTo (p205, react.comp says why): d what the hold changed in the block; P its excesses over nothing, N under nothing
// (sizes, per volume); R the room of those under over the block's least. Returns the share of the size of its excess a
// cell gives back (x over nothing, y under), and z the share of its room over the block's least a cell under nothing gives.
vec3 holdTo(float d, float P, float N, float R) {
    float sP = 0.0, sN = 0.0, t = 0.0;
    if (d > 0.0) {
        if (P > 1e-20) sP = min(d / P, 1.0);
        float rem = d - sP * P;
        if (rem > 0.0 && R > 1e-20) t = min(rem / R, 1.0);
    } else if (d < 0.0) {
        if (N > 1e-20) sN = -min(-d / N, 1.0);
        float rem = -d + sN * N;
        if (rem > 0.0 && P > 1e-20) sP = -min(rem / P, 1.0);
    }
    return vec3(sP, sN, t);
}
