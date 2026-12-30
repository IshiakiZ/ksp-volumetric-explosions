// Emitters: truncated cones (jets) or spheres (bursts), in world metres. Shared by react and forces.
#define MAX_EM 8
uniform int uNumEm;
uniform vec4 uEmPos[MAX_EM];   // xyz start point, w radius at start
uniform vec4 uEmDir[MAX_EM];   // xyz unit axis, w length (0 = sphere)
uniform vec4 uEmPar[MAX_EM];   // x speed m/s, y radius growth per metre, z blend rate 1/s, w volume source 1/s
uniform vec4 uEmA[MAX_EM];     // Tex, Yfuel, Yprod, water vapour excess (g/kg)
uniform vec4 uEmB[MAX_EM];     // soot, white, liquid water droplets, dust (g/kg)
uniform vec4 uEmNz[MAX_EM];    // x velocity noise m/s, y scalar noise fraction, z spatial frequency 1/m, w temporal rate 1/s
uniform vec4 uEmFan[MAX_EM];   // (p166) x: a cone's fan, how far across its gas leaves at its sideways rim for 1 along (0 = none);
                               // (p169e) y: a cone's push growing along it, m/s a metre from its speed at its root (0 = none);
                               // (0.14.4) z: how far a disc's rim, or a burst's, goes out in tongues, of its radius (0 = a circle), w: which ones
uniform float uTime;
uniform float uEmRamp;        // 1: a jet's own speed grows along its length (below; a trial, off)
vec3 hash33(vec3 p) {
    p = fract(p * vec3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return fract((p.xxy + p.yxx) * p.zyx);
}
// smooth value noise in [-1, 1]^3: seeds the shear instabilities that real exhaust always carries
vec3 vnoise(vec3 x) {
    vec3 i = floor(x), f = fract(x); f = f * f * (3.0 - 2.0 * f);
    vec3 r = vec3(0.0);
    for (int k = 0; k < 8; k++) {
        vec3 o = vec3(k & 1, (k >> 1) & 1, k >> 2);
        vec3 w = mix(1.0 - f, f, o);
        r += hash33(i + o) * w.x * w.y * w.z;
    }
    return r * 2.0 - 1.0;
}
vec3 emNoiseAt(int i, vec3 P, float time) {
    return vnoise(P * uEmNz[i].z + vec3(0.0, time * uEmNz[i].w, 17.0 * float(i)))
         + 0.5 * vnoise(P * uEmNz[i].z * 2.3 + vec3(time * uEmNz[i].w * 1.7, 5.0, 0.0));
}
vec3 emNoise(int i, vec3 P) { return emNoiseAt(i, P, uTime); }
float emWeight(int i, vec3 P, out vec3 vel) {
    vec3 d = uEmDir[i].xyz; float L = uEmDir[i].w; float R0 = uEmPos[i].w;
    vec3 rel = P - uEmPos[i].xyz;
    if (L < 0.0) {
        // The start of a wall jet: gas spreading over a surface from where a jet lands on it. A flat disc of thickness
        // -L lying on the surface (axis d = the surface's normal), a uniform source inside it, the flow directed along
        // the surface and growing linearly to the rim, as that source requires.
        float z = dot(rel, d);
        vec3 rad = rel - z * d;
        vel = rad / R0 * uEmPar[i].x;
        if (z < 0.0 || z > -L) return 0.0;
        float far = length(rad), edge = R0;
        // ((0.14.4), 2026-12-28: on open ground the sheet goes out in tongues, some twelve and thirty round, that come and go)
        if (uEmFan[i].z > 0.0 && far < 2.0 * R0) {
            vec3 way = rad / max(far, 1e-3);
            float n = vnoise(way * 2.1 + vec3(uTime * 0.9, 31.0, 17.0 * float(i))).x + 0.6 * vnoise(way * 5.3 + vec3(7.0, uTime * 1.9, 17.0 * float(i))).y;
            edge = R0 * (1.0 + uEmFan[i].z * n);
        }
        return (1.0 - smoothstep(0.75, 1.0, far / edge)) * (1.0 - smoothstep(0.6, 1.0, z / -L));
    }
    if (L == 0.0) {
        float r = length(rel) / R0;
        // (and the speed it carries, its axis row's: a blast's wreck's as its puff goes on, Tune.BlastCarry, p126;
        // nought for every other sphere)
        vel = rel / R0 * uEmPar[i].x + d;
        // ((0.14.4), 2026-12-29: a tank bursts along its seams and throws its gas out in lobes; made in a ball, the first tenth of a
        // second of every fireball was a disc as round as a lamp)
        float edge = 1.0;
        if (uEmFan[i].z > 0.0 && r < 2.0) {
            vec3 way = rel / max(r * R0, 1e-3);
            edge += uEmFan[i].z * (vnoise(way * 1.7 + vec3(uEmFan[i].w, 31.0, 5.0)).x + 0.6 * vnoise(way * 4.3 + vec3(7.0, uEmFan[i].w, 3.0)).y);
        }
        return 1.0 - smoothstep(0.75, 1.0, r / edge);
    }
    float t = dot(rel, d);
    // (uEmRamp 1, a trial of 2026-12-03 that is OFF: the jet's own speed, uEmPar.w times L, laid growing from the
    // near end to the far one, as a burst's grows from its middle and a wall jet's to its rim, since the gas is
    // made all along the length. Laid at its full speed from end to end the source draws air in at its near end
    // and sends it out as exhaust. But flown, the growing speed gave less than half the push, 0.73 MN where
    // 1.65 and the engines' 2.6: with nothing holding its speed near the top the gas made there leaves sideways
    // as well. ksp/jetcal.py on ksp/build/run_s153, r0 against r1. Of the speed uEmPar.x only the jet's own
    // part grows; the rest is the vehicle's.)
    float own = uEmRamp > 0.5 ? uEmPar[i].w * L : 0.0;
    // (p169e, 2026-12-07: a fountain's, uEmFan.y. The water a blast in the sea throws up, a jet of it at every speed up to
    // the fastest, stands at time t from the sea to its front, and at height z goes at z / t - g t / 2: fastest at the
    // front, already falling back at the sea. The air its water drags is set so, along a cone whose push grows by
    // uEmFan.y a metre from uEmPar.x at its root; and without the 1 / R2 below, which keeps a jet's volume passing.)
    float grad = uEmFan[i].y;
    vel = d * (uEmPar[i].x - own * (1.0 - min(t / L, 0.925)) + grad * t);
    if (t < 0.0 || t > L) return 0.0;
    // (p136: a cone whose spread is written as -1 - s, between -1.5 and -0.5, adds its dust and soot to the air and
    // leaves the rest of what it holds as it is, react.comp, while it pushes the air as the others do: a jet of
    // earth out of a crater. Its widening is s a metre.)
    float sp = uEmPar[i].y < -0.5 && uEmPar[i].y > -1.5 ? -1.0 - uEmPar[i].y : uEmPar[i].y;
    float R = R0 + sp * t;
    float r = length(rel - t * d) / R;
    float prof = 1.0 - smoothstep(0.6, 1.0, r);
    // (p166, 2026-12-06: a fan. A pad's trench end lets its gas out along the ground as a wall jet, which spreads
    // sideways some five times as fast as it thickens: 0.3 of the way out across against 0.05 up (Launder and Rodi's
    // three-dimensional wall jets), so that it slows and its warm gas lifts off as it goes. Laid as a round cone whose
    // gas all left along its axis, each end ran out as an even tube 16 m high and ten wide, 140 m/s to the window's edge
    // and on to 150 m (the owner's "two rows of columns", session 269). Here the gas leaves the cone turned sideways by
    // how far across it is: at the sideways rim uEmFan.x across for 1 along, at its middle straight on; up and down as
    // before. Only where it is made or set: the cone's shape, and so what the processor's sums of it count, stand.)
    float fan = uEmFan[i].x;
    if (fan > 0.0) {
        vec3 side = vec3(d.z, 0.0, -d.x);
        float sl = length(side);
        if (sl > 1e-3) {
            side /= sl;
            float f = clamp(dot(rel - t * d, side) / R, -1.0, 1.0);
            vel = normalize(d + fan * f * side) * dot(vel, d);      // (its speed kept, with its sign: a source's marks)
        }
    }
    // (A source that makes its gas, uEmPar.z < 0, makes all of it at the jet's own speed: react.comp, forces.comp.
    // The other kind sets the wind inside itself to a speed that falls to the rim and as 1/R2 down the cone, which
    // keeps the volume passing and not the push: 0.37 of the push of the jet it stands for.)
    if (uEmPar[i].z >= 0.0) vel *= prof * (grad != 0.0 ? 1.0 : (R0 * R0) / (R * R));
    return prof * (1.0 - smoothstep(0.85, 1.0, t / L));
}
