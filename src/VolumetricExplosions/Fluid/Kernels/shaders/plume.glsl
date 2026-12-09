// Analytic near-field exhaust plume: the supersonic luminous core that a low-Mach smoke grid cannot simulate.
// It is drawn as an emission-absorption medium (hot particles: emission = absorption x Planck), it lights the
// smoke around it, and the simulated jet takes over where it ends.
#define MAX_PL 8
#define PL_SEG 6
uniform int uNumPl;
uniform vec4 uPlA[MAX_PL];   // xyz nozzle exit centre, w exit radius (m)
uniform vec4 uPlB[MAX_PL];   // xyz unit flow direction, w luminous length (m)
uniform vec4 uPlC[MAX_PL];   // x temperature at exit (K), y temperature at the end (K), z absorption at exit (1/m), w radius growth per metre
uniform vec4 uPlD[MAX_PL];   // x shock-cell spacing (m; 0 = none), y shock contrast, z gas speed for the flicker (m/s), w unused
uniform float uPlTime;
float plHash(vec3 p) { p = fract(p * 0.3183099 + 0.1); p *= 17.0; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float plNoise(vec3 x) {
    vec3 i = floor(x), f = fract(x); f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(plHash(i), plHash(i + vec3(1, 0, 0)), f.x), mix(plHash(i + vec3(0, 1, 0)), plHash(i + vec3(1, 1, 0)), f.x), f.y),
               mix(mix(plHash(i + vec3(0, 0, 1)), plHash(i + vec3(1, 0, 1)), f.x), mix(plHash(i + vec3(0, 1, 1)), plHash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}
float plRadius(int i, float x) { return uPlA[i].w + uPlC[i].w * x; }
// (absorption coefficient 1/m, temperature K) of the luminous core at P
vec2 plumeAt(int i, vec3 P) {
    vec3 rel = P - uPlA[i].xyz;
    float x = dot(rel, uPlB[i].xyz), L = uPlB[i].w;
    if (x < 0.0 || x > L) return vec2(0.0);
    float R = plRadius(i, x);
    vec3 rad = rel - x * uPlB[i].xyz;
    float s = x / L;
    // turbulent edge: lumps carried down the jet at the gas speed, growing along it
    float lump = plNoise(rad * (1.2 / R) + uPlB[i].xyz * ((x - uPlD[i].z * uPlTime) / (2.5 * R)) + 7.0 * float(i));
    float Rn = R * (1.0 + (0.1 + 0.5 * s) * (lump - 0.5));
    float r2 = dot(rad, rad) / (Rn * Rn);
    if (r2 > 4.0) return vec2(0.0);
    float k = uPlC[i].z * (uPlA[i].w * uPlA[i].w) / (R * R) * exp(-2.0 * r2) * (1.0 - smoothstep(0.65, 1.0, s));
    float T = mix(uPlC[i].x, uPlC[i].y, s) * (1.0 - 0.10 * min(r2, 1.5));
    if (uPlD[i].x > 0.0) {                               // shock diamonds: hotter, denser knots that fade downstream
        float d = 0.5 + 0.5 * cos(6.2831853 * x / uPlD[i].x);
        float w = uPlD[i].y * exp(-2.5 * s) * exp(-3.0 * r2);
        k *= 1.0 + 2.0 * w * d; T *= 1.0 + 0.12 * w * (d - 0.4);
    }
    return vec2(k, T);
}
// Luminous intensity (cd, luminance) and position of segment s of plume i, seen side-on.
vec4 plumeSegment(int i, int s) {
    float L = uPlB[i].w, x = (float(s) + 0.5) / float(PL_SEG) * L, R = plRadius(i, x);
    float sx = x / L;
    float k = uPlC[i].z * (uPlA[i].w * uPlA[i].w) / (R * R) * (1.0 - smoothstep(0.65, 1.0, sx));
    float T = mix(uPlC[i].x, uPlC[i].y, sx);
    vec3 B = blackbody(T);
    float I = 2.0 * R * (L / float(PL_SEG)) * dot(B, vec3(0.2126, 0.7152, 0.0722)) * (1.0 - exp(-1.6 * k * R));
    return vec4(uPlA[i].xyz + uPlB[i].xyz * x, I);
}
