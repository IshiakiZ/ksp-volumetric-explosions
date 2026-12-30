// (session 614, Tune.PackedP) mg.glsl's operator over volumes that hold four cells of a row to a texel (its red, green, blue and alpha: cells 4 t.x to 4 t.x + 3). A sweep reads the
// densities and the pressures of a cell and its six neighbours, fifteen texels to the cell, and the pressure's ten sweeps over the wind's own grid were a tenth of a blast's step;
// four cells of a row share all but two of their neighbours' texels: fifteen to the four. And in half floats, whose texels the card reads at full speed where four full floats cost
// it double: what is solved for is not the pressure but the change to the one the step starts from (divergence.comp's PACK works out, in full floats, what that one leaves over;
// mg4_unpack.comp adds the change to it), as a wind: the pressure times uDt / uH, so that no blast's is past what a half float holds. What is asked, uRhs, is a wind too: the level's
// cell size squared times what mg.glsl's holds, in those units. The sweeps are the same: the answer is mg.glsl's to a two-thousandth of a step's change.
uniform ivec3 uLN;              // the level's cells; its volumes have (uLN.x + 3) / 4 texels to a row
uniform sampler3D uP, uRhs, uBeta;
uniform int uGroundP;           // as mg.glsl has them
uniform int uTopP;
uniform float uZero;
int lastT() { return (uLN.x + 3) / 4 - 1; }
#if ADD
uniform sampler3D uPc;          // the coarser level's pressure, packed as this one's: its correction added as a pressure is read (mg_smooth.comp's uAddPc)
// The coarser level's cells 2 t.x - 1 to 2 t.x + 2 of one of its rows, the last ones repeated past the faces
vec4 coarseRow(ivec3 t, int y, int z) {
    ivec3 cn = uLN / 2;
    int ct = t.x / 2, odd = t.x - 2 * ct, last = (cn.x + 3) / 4 - 1;
    vec4 u = texelFetch(uPc, ivec3(ct, y, z), 0), v = texelFetch(uPc, ivec3(clamp(odd == 1 ? ct + 1 : ct - 1, 0, last), y, z), 0);
    vec4 r = odd == 1 ? vec4(u.yzw, v.x) : vec4(v.w, u.xyz);
    if (t.x == 0) r.x = r.y;
    if (2 * t.x + 2 >= cn.x) r.w = r.z;
    return r;
}
// Its correction at the texel's four cells, blended between its cells' middles as mg_prolong.comp does: three quarters of the cell they lie in, a quarter of the next, each way
vec4 correction(ivec3 t) {
    ivec3 cn = uLN / 2;
    int cy = t.y / 2, cz = t.z / 2;
    int oy = clamp(t.y - 2 * cy == 1 ? cy + 1 : cy - 1, 0, cn.y - 1), oz = clamp(t.z - 2 * cz == 1 ? cz + 1 : cz - 1, 0, cn.z - 1);
    vec4 r = 0.5625 * coarseRow(t, cy, cz) + 0.1875 * (coarseRow(t, oy, cz) + coarseRow(t, cy, oz)) + 0.0625 * coarseRow(t, oy, oz);
    return 0.75 * vec4(r.y, r.y, r.z, r.z) + 0.25 * vec4(r.x, r.z, r.y, r.w);
}
#endif
#if PACK
uniform sampler3D uP0;          // (divergence.comp: the pressure a step starts from, a cell to a texel, Pa)
uniform float uScale;           // uDt / uH
#endif
vec4 pAt4(ivec3 t) {
    vec4 v = vec4(0.0);
#if PACK
    ivec3 c = ivec3(4 * t.x, t.yz);
    v.x = texelFetch(uP0, c, 0).r;
    if (c.x + 1 < uLN.x) v.y = texelFetch(uP0, c + ivec3(1, 0, 0), 0).r;
    if (c.x + 2 < uLN.x) v.z = texelFetch(uP0, c + ivec3(2, 0, 0), 0).r;
    if (c.x + 3 < uLN.x) v.w = texelFetch(uP0, c + ivec3(3, 0, 0), 0).r;
    v *= uScale;
#else
    if (uZero < 0.5) v = texelFetch(uP, t, 0);
#endif
#if ADD
    v += correction(t);
#endif
    return v;
}
// one way's four neighbours, bn their open share over the density and pn their pressure; past an open wall (wall 1) p = 0 on the wall
void face4(vec4 bc, vec4 bn, vec4 pn, vec4 wall, inout vec4 sum, inout vec4 wsum) {
    vec4 bf = 2.0 * bc * bn / max(bc + bn, vec4(1e-30));
    bf = bf * (vec4(1.0) - wall);
    sum += bf * pn;
    wsum += bf + 2.0 * bc * wall;
}
void stencil4(ivec3 t, vec4 bc, vec4 pc, out vec4 sum, out vec4 wsum) {
    sum = vec4(0.0); wsum = vec4(0.0);
    vec4 X = vec4(float(4 * t.x)) + vec4(0.0, 1.0, 2.0, 3.0), none = vec4(0.0), all1 = vec4(1.0);
    float bl = 0.0, pl = 0.0, br = 0.0, pr = 0.0;
    if (t.x > 0) { bl = texelFetch(uBeta, t - ivec3(1, 0, 0), 0).w; pl = pAt4(t - ivec3(1, 0, 0)).w; }
    if (t.x < lastT()) { br = texelFetch(uBeta, t + ivec3(1, 0, 0), 0).x; pr = pAt4(t + ivec3(1, 0, 0)).x; }
    face4(bc, vec4(bl, bc.xyz), vec4(pl, pc.xyz), vec4(X.x < 0.5 ? 1.0 : 0.0, 0.0, 0.0, 0.0), sum, wsum);
    face4(bc, vec4(bc.yzw, br), vec4(pc.yzw, pr), step(vec4(float(uLN.x) - 1.5), X), sum, wsum);
    if (t.y > 0) face4(bc, texelFetch(uBeta, t - ivec3(0, 1, 0), 0), pAt4(t - ivec3(0, 1, 0)), none, sum, wsum);
    else if (uGroundP == 0) face4(bc, none, none, all1, sum, wsum);
    if (t.y < uLN.y - 1) face4(bc, texelFetch(uBeta, t + ivec3(0, 1, 0), 0), pAt4(t + ivec3(0, 1, 0)), none, sum, wsum);
    else if (uTopP == 0) face4(bc, none, none, all1, sum, wsum);
    if (t.z > 0) face4(bc, texelFetch(uBeta, t - ivec3(0, 0, 1), 0), pAt4(t - ivec3(0, 0, 1)), none, sum, wsum);
    else face4(bc, none, none, all1, sum, wsum);
    if (t.z < uLN.z - 1) face4(bc, texelFetch(uBeta, t + ivec3(0, 0, 1), 0), pAt4(t + ivec3(0, 0, 1)), none, sum, wsum);
    else face4(bc, none, none, all1, sum, wsum);
}
bool outsideT(ivec3 t) { return t.x > lastT() || t.y >= uLN.y || t.z >= uLN.z; }
