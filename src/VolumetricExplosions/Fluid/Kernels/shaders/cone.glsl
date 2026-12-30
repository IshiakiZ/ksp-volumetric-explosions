// Shared cone gather through the mip chain (include after scene.glsl, and after uGeff has been declared).
//   uO  : optical volume (extinction, absorption, ...), mip-mapped; level log2(uDR) is the lighting grid
//   uMx : surface exitance volume of the smoke (rgb = exitance x coverage, a = coverage), mip-mapped, lighting grid
// A cone leaves P along d; each doubling step reads one mip level higher. Where it meets smoke it collects that
// smoke's surface exitance, weighted by how much of the cone was still unblocked. Returns (gathered rgb, visibility
// left for the sky).
uniform sampler3D uMx;
uniform int uDR;
uniform float uDH, uOpenK;
// ((0.14.4), Tune.GroundSees, 2026-12-28) 1: a cone that comes to the ground is as open as it was on the way there, for what the
// ground sends up comes by it (difjacobi.comp and difsurf.comp give each face the sky's half and the ground's half of what it
// looks out on, and multiply both by this visibility), a little less close in front of the smoke, where the ground sees less
// of the sky. 0, as until then: the cone was counted closed, sky and ground alike. A cloud's upright face at some height has
// its first cone along its normal, and leaning down by five degrees was enough to lose it: a sixth of the light was left on
// the whole lower half of every cloud by the ground, near black where its shaded side should be as bright as the shaded ground.
uniform float uGroundSees;
vec4 cone(vec3 P, vec3 d, float narrow, float first) {
    float vis = 1.0, dist = first, size = 1.0;
    vec3 acc = vec3(0.0);
    for (int l = 0; l < 6; l++) {
        vec3 q = (P + d * dist * uDH) / uBox;
        if (q.y < 0.0 && uGroundY > -0.5) {
            float far = P.y / max(-d.y * uDH, 1e-4);                                      // lighting cells to where it meets the ground
            vis *= uGroundSees * (0.5 + 0.5 * far / (far + 4.0));
            break;
        }
        if (any(lessThan(q, vec3(0.0))) || any(greaterThan(q, vec3(1.0)))) { dist *= 2.0; size *= 2.0; continue; }   // not in the window (yet)
        float lod = max(float(l) - narrow, 0.0);
        vec2 o = textureLod(uO, q, lod + log2(float(uDR))).rg;
        float b = 1.0 - exp(-uOpenK * (o.r - uGeff * max(o.r - o.g, 0.0)) * size * uDH);
        vec4 m = textureLod(uMx, q, lod);
        if (m.a > 1e-3) acc += vis * b * m.rgb / m.a;
        vis *= 1.0 - b;
        dist *= 2.0; size *= 2.0;
    }
    return vec4(acc, vis);
}
// Cosine-weighted hemisphere around n from five cones: (irradiance-like gathered light, sky visibility).
// rot turns the four slanted cones about n (a different angle per pixel hides the cones' footprints).
vec4 hemiGather(vec3 P, vec3 n, float first, float rot) {
    vec3 ta = normalize(abs(n.y) < 0.9 ? cross(n, vec3(0, 1, 0)) : cross(n, vec3(1, 0, 0)));
    vec3 tb = cross(n, ta);
    vec3 t1 = cos(rot) * ta + sin(rot) * tb, t2 = cos(rot) * tb - sin(rot) * ta;
    const float C55 = 0.5736, S55 = 0.8192;
    return 0.36 * cone(P, n, 0.0, first)
         + 0.16 * (cone(P, n * C55 + t1 * S55, 1.0, first) + cone(P, n * C55 - t1 * S55, 1.0, first)
                 + cone(P, n * C55 + t2 * S55, 1.0, first) + cone(P, n * C55 - t2 * S55, 1.0, first));
}
