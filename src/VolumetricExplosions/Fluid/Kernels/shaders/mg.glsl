// Variable-coefficient Poisson operator  div(beta grad p) = rhs  on one multigrid level.
// Ground (y < 0) and solids (beta = 0) are Neumann; the other five domain sides are open: p = 0 ON the wall
// (ghost value = -p), which keeps the boundary in the same place on every multigrid level.
uniform ivec3 uLN;
uniform float uLH;
uniform sampler3D uP, uRhs, uBeta;
uniform int uGroundP;      // 1 = solid ground under the window (Neumann); 0 = open like the other sides
uniform int uTopP;         // 1 = the top is a lid, the wind through it given (Neumann: divergence.comp); 0 = open like the sides
// 1 = the pressure read is this level's with the coarser level's correction added (uPc, blended as mg_prolong.comp
// blends it): the first sweep after a coarser level's solve takes the correction in as it goes, and the pass that
// only added it is not drawn (since 2026-11-30; four passes a cycle on a window of 64 cells).
uniform float uAddPc;
// 1 = this level's pressure is taken as nothing: a coarser level's first sweep in a cycle, which starts from nothing,
// need not have the level cleared for it first (four clears a cycle on a window of 64 cells).
uniform float uZero;
uniform sampler3D uPc;
float pAt(ivec3 n) {
    float v = 0.0;
    if (uZero < 0.5) v = texelFetch(uP, n, 0).r;
    if (uAddPc > 0.5) v += texture(uPc, (vec3(n) + 0.5) / vec3(uLN)).r;
    return v;
}
// returns (sum of beta_f * p_neighbour, sum of beta_f)
vec2 stencil(ivec3 c, float bc) {
    const ivec3 D[6] = ivec3[6](ivec3(1,0,0), ivec3(-1,0,0), ivec3(0,1,0), ivec3(0,-1,0), ivec3(0,0,1), ivec3(0,0,-1));
    float sum = 0.0, wsum = 0.0;
    for (int k = 0; k < 6; k++) {
        ivec3 n = c + D[k];
        if (n.y < 0 && uGroundP == 1) continue;
        if (n.y >= uLN.y && uTopP == 1) continue;
        if (any(lessThan(n, ivec3(0))) || any(greaterThanEqual(n, uLN))) { wsum += 2.0 * bc; continue; }
        float bn = texelFetch(uBeta, n, 0).r;
        if (bn <= 0.0) continue;
        float bf = 2.0 * bc * bn / (bc + bn);
        sum += bf * pAt(n);
        wsum += bf;
    }
    return vec2(sum, wsum);
}
