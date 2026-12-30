// Shared grid definitions. Velocity lives on a staggered (MAC) grid of uN cells of size uH metres:
// vel.x at (i, j+.5, k+.5), vel.y at (i+.5, j, k+.5), vel.z at (i+.5, j+.5, k) in cell units.
// Scalars live at cell centres of a finer grid uM = R * uN and are stored as MIXING RATIOS (per kg of gas),
// which are materially conserved, so thermal expansion dilutes concentrations with no extra term.
uniform ivec3 uN;
uniform float uH;
uniform float uDt;
uniform float uRhoAmb;   // ambient air density, kg/m3
uniform float uTAmb;     // ambient temperature, K
uniform sampler3D uVel;
uniform ivec3 uShift;     // whole cells the window moved since the fields being read were written
uniform int uGround;      // 1 = the bottom of the window is solid ground

const vec3 OFF[3] = vec3[3](vec3(0.5, 0.0, 0.0), vec3(0.0, 0.5, 0.0), vec3(0.0, 0.0, 0.5));

// A coarser window around this one (a game nests them): what lies outside this window is read from it, so that air
// and smoke come in through an open side as they are out there, not as still, clean air. (The other way, the coarser
// window takes this one's contents where the two overlap: restrict2.comp.)
uniform int uOut;               // 1 = there is one
uniform sampler3D uOutVel;      // its wind, staggered as here
uniform ivec3 uOutN;            // its size, in its own cells
uniform vec3 uOutOff;           // the low corner of the window the fields being read belong to, in the outer window's cells
uniform float uOutScale;        // this window's cell size over the outer window's
bool outsideWin(vec3 p) { return any(lessThan(p, vec3(0.0))) || any(greaterThan(p, vec3(uN))); }
vec3 velOuter(vec3 p) {         // p in this window's cells
    vec3 po = uOutOff + p * uOutScale, inv = 1.0 / vec3(uOutN);
    return vec3(texture(uOutVel, (po + OFF[0]) * inv).x, texture(uOutVel, (po + OFF[1]) * inv).y, texture(uOutVel, (po + OFF[2]) * inv).z);
}
// one component of it (one lookup, where velOuter(p)[a] is three)
float velOuter1(int a, vec3 p) {
    vec3 po = uOutOff + p * uOutScale;
    return texture(uOutVel, (po + OFF[a]) / vec3(uOutN))[a];
}
// (p172e, 2026-12-07, Tune.FaceTotal) How much of the outer window's wind beyond a face is air that comes in by its own
// push. Each window's solve holds its open faces at the still air's pressure. Air the outer window has only drawn
// towards this one (an in-draught, its pressure half rho u2 under the still air's: all its speed bought by that) would
// be there at rest, and has to be drawn in by this window's own pressure, the inlet loss paid; read at the outer
// window's own speed it came in for nothing, and the two windows kept a chimney going between them that cost neither
// anything: a sea blast's cold, wet spray air went in at its 4.5 m window's sides and up out of its lid at 10 to 20 m/s
// by 16 s, lifting the spray up the window's walls into a box (ksp/build/run_s309, run_s310: gone with either window
// blind to the other's wind, ReadOuter 0 or TakeWind 0). By Bernoulli the speed air keeps where the pressure is the
// still air's is sqrt(u2 + 2 p / rho), its total pressure's: so 1 for a jet or a steady wind (p about nothing) and 0
// for an in-draught, never over 1; the outer window's wind counts beyond the face that much, and this window's own,
// read on past its last faces as with no outer window, the rest. 0 = the outer window's wind whole, as before.
uniform float uOutTotal;
uniform sampler3D uOutP;        // the outer window's pressure over the still air's (Pa), at its cells' middles
float outerKeep(vec3 p, vec3 u) {   // p in this window's cells, u the outer window's wind there
    float u2 = dot(u, u);
    if (uOutTotal < 0.5 || u2 < 1e-4) return 1.0;
    float pr = texture(uOutP, (uOutOff + p * uOutScale) / vec3(uOutN)).r;
    return sqrt(clamp(1.0 + 2.0 * pr / (uRhoAmb * u2), 0.0, 1.0));
}
// (p161, 2026-12-06, Tune.FarFaces) The far faces' own wind. Each component lies on its cells' low faces, so the
// window's east, north and top faces are not among them, and until now the wind through each was taken to be its last
// cell's own low face. The pressure solve holds the pressure at nothing on every open face and expects each face to
// take that push (mg.glsl's ghost of -p); those three did not, and where air gathered along one of them the push that
// should have sent it out through the face drew air in through it instead (session 258: 15 to 62 million m3/s in
// through a nuclear cloud's 46 m window's top; ksp/build/face_advect.py). 1 = each is kept in the fourth channel (w)
// of the last cells along it and carried, pushed and projected as the faces inside are: the top face in the top layer's
// cells, the east face in the last column's but for the top layer's, the north face in the last row's but for the top
// layer's and the last column's. Where two meet (the edges, a sixty-fourth of the far faces) the one not kept is taken
// as before. Off with the lid (TopLid), which keeps the wind it gives the top in w.
uniform int uFar;
// the far face whose wind this cell's w holds: 0 east, 1 top, 2 north; -1 none
int farAxis(ivec3 c) {
    int f = -1;
    if (uFar == 1) {
        if (c.y == uN.y - 1) f = 1;
        else if (c.x == uN.x - 1) f = 0;
        else if (c.z == uN.z - 1) f = 2;
    }
    return f;
}
// Component a of the wind at p (this window's cells, not outside it): read from the faces, and past the last stored
// face along a (p[a] over uN[a] - 1), towards the far face's own where it is kept.
float velComp(int a, vec3 p) {
    float r = texture(uVel, (p + OFF[a]) / vec3(uN))[a];
    if (uFar == 1) {
        float t = p[a] - float(uN[a] - 1);
        if (t > 0.0) {
            ivec3 f = clamp(ivec3(floor(p + OFF[a])), ivec3(0), uN - 1);
            ivec3 e = ivec3(2.0 * OFF[a]);              // (f[a] = uN[a] - 1, without writing at a computed place: D3D cannot)
            f += e * (uN - 1 - f);
            if (farAxis(f) == a) r = mix(r, texelFetch(uVel, f, 0).w, min(t, 1.0));
        }
    }
    return r;
}
// this window's own wind at p, read on past its last faces as their own (a texture's clamp; the far faces kept, uFar)
vec3 velOwn(vec3 p) {
    if (uFar == 1) return vec3(velComp(0, p), velComp(1, p), velComp(2, p));
    vec3 inv = 1.0 / vec3(uN);
    return vec3(texture(uVel, (p + OFF[0]) * inv).x,
                texture(uVel, (p + OFF[1]) * inv).y,
                texture(uVel, (p + OFF[2]) * inv).z);
}
vec3 velAt(vec3 p) {
    if (uOut == 1 && outsideWin(p)) {
        vec3 u = velOuter(p);
        if (uOutTotal > 0.5) u = mix(velOwn(p), u, outerKeep(p, u));       // (p172e)
        return u;
    }
    return velOwn(p);
}
#ifdef SGS
// Synthetic sub-grid eddies for the smoke (not fed back into the velocity): octaves of divergence-free noise at
// wavelengths below what the velocity grid resolves, amplitude following Kolmogorov (u' ~ wavelength^(1/3)) from
// the local sub-grid velocity scale, each octave drifting so that it decorrelates in about one turnover time.
uniform sampler3D uSgs;      // sub-grid velocity scale, m/s
uniform sampler3D uCurl;     // tileable divergence-free noise, unit RMS, about 6 wavelengths per tile
uniform float uSgsGain, uSgsLmax, uSgsPhase;
uniform float uSgsCap;       // m/s: the eddies' speed is held under this (0 = no limit; Tune.SgsCap)
uniform int uSgsOct;
// The joins with other windows, where the eddies fade out over uJoinFade cells (0 = nowhere): this window's own
// faces that a coarser window lies beyond (uJoinLo, uJoinHi: 1 on that axis), and the boxes of up to two finer
// windows inside it (uFineN; in this window's cells), over and round which it holds only their copy. Either
// window's eddies carrying smoke across a join made or lost it: the coarse window's carry it out of a copy that
// is put back every frame (FluidSim.NoteFiner).
uniform float uJoinFade;
uniform vec3 uJoinLo, uJoinHi;
uniform int uFineN;
uniform vec3 uFineLo0, uFineHi0, uFineLo1, uFineHi1;
float joinFade(vec3 p) {
    if (uJoinFade <= 0.0) return 1.0;
    float d = 1e9;
    for (int a = 0; a < 3; a++) {
        if (uJoinLo[a] > 0.5) d = min(d, p[a]);
        if (uJoinHi[a] > 0.5) d = min(d, float(uN[a]) - p[a]);
    }
    if (uFineN > 0) { vec3 q = max(max(uFineLo0 - p, p - uFineHi0), vec3(0.0)); d = min(d, max(q.x, max(q.y, q.z))); }
    if (uFineN > 1) { vec3 q = max(max(uFineLo1 - p, p - uFineHi1), vec3(0.0)); d = min(d, max(q.x, max(q.y, q.z))); }
    return clamp(d / uJoinFade, 0.0, 1.0);
}
// ((0.14.4), 2026-12-28, Tune.SgsStay) uSgsFrom: the window's corner over the ground, whole tiles of the noise off (m). The noise is laid
// by the ground's metres; until then by the window's own, and in a window that follows a craft it went along with the craft, past
// the trail at rest in it.
uniform vec3 uSgsFrom;
vec3 sgsVel(vec3 p) {
    float us = texture(uSgs, p / vec3(uN)).r * uSgsGain * joinFade(p);
    if (uSgsCap > 0.0) us = min(us, uSgsCap);
    if (us <= 1e-4) return vec3(0.0);
    vec3 P = p * uH + uSgsFrom;
    vec3 v = vec3(0.0);
    float L = uSgsLmax * 6.0, a = 1.0, sp = 1.0;
    for (int i = 0; i < uSgsOct; i++) {
        vec3 q = P / L + vec3(0.37, 0.11, 0.73) * float(i) + uSgsPhase * sp * vec3(0.57, 0.74, -0.36) / 6.0;
        v += a * texture(uCurl, q).xyz;
        L *= 0.5; a *= 0.794; sp *= 1.587;
    }
    return us * v;
}
vec3 velFull(vec3 p) { return velAt(p) + sgsVel(p); }
#else
vec3 velFull(vec3 p) { return velAt(p); }
#endif
// Old-field coordinates may lie outside the old window after a shift; only the ground is a hard limit.
vec3 clampDomain(vec3 p) { return uGround == 1 ? vec3(p.x, max(p.y, 0.0), p.z) : p; }
// Second-order (midpoint) trace. s = dt/h traces backwards in time, s = -dt/h forwards.
vec3 trace(vec3 p, float s) {
    vec3 v1 = velFull(p);
    vec3 pm = clampDomain(p - 0.5 * s * v1);
    return clampDomain(p - s * velFull(pm));
}
