// Detail finer than the grid: a lump noise, looked up where each sample's air was when its layer of carried
// coordinates last started afresh (see advect_tc.comp), eats into the cloud where it is thin. Dense smoke is left
// alone, so only the outline and the wisps gain the crisp lumps that real clouds have and a metre grid cannot hold.
uniform sampler3D uNoise;   // tileable, 0 to 1
uniform vec4 uDetail;       // x strength (0 = off), y smoke cells per noise tile, z optical depth of one smoke cell below which smoke counts as edge,
                            // w weight of the first layer (the second has the rest)
uniform float uLumpHalo;    // 1 = smoke much thinner than the body behind it is mottled as a veil, not carved (erodeInF); 0 = carved, as until 2026-12-02
uniform float uLumpFade;    // how far the lumps fade where both layers have been strained (detailAt); 0 = not at all, as until 2026-12-02
uniform float uLumpFace;    // 1 = a dense body's lumps looked up on its face (view.comp) and its inside left alone (erodeInF); 0 = as until 2026-12-02
uniform float uLumpSkip;    // 1 = the lookups left out where the lumps would change nothing (lumpReach, view.comp); 0 = as until 2026-12-02
uniform float uLumpWarp;    // over 0: a dense body's face moved in and out along its normal by the noise, so many cells from trough to crest, and nothing carved (view.comp); 0 = carved
uniform float uLumpWarpScale; // with uLumpWarp: the noise's coordinates times this (under 1 = wider lumps); 0 or unset = 1
uniform float uLumpCrease;  // with uLumpWarp: the share of its scattered light a crease loses (view.comp)
uniform float uLumpSkinK;   // the bounds of what counts as a dense body's skin, times this (lumpSkin); 1 (or unset) = as until 2026-12-02
// (One lookup, and no lump in the texture smaller than about a cell and a half: the picture is marched in steps of
// three quarters of a cell, each pixel from its own offset, and lumps finer than two steps came out as noise from pixel
// to pixel that shimmered from frame to frame. A second, finer octave was looked up here until 2026-11-24.)
float detailNoise(vec3 at) {
    return texture(uNoise, at / uDetail.y).r;
}
// the noise through both layers, cross-faded (and its contrast restored where the two are mixed half and half)
// (Since 2026-11-30 a layer counts for less the more its air has been pulled out of shape since the layer started
// afresh: moved.w is the strain the air has been through, summed along its path, in units of the strain at which
// a layer counts for half (advect_tc.comp). A layer lives 1.2 s, and in a launch's column, where the air's speed
// changes by 40 m/s across ten metres, its lumps were drawn out five times their width before it was faded out:
// fibres, like fur, down the column's side (ksp/build/run_s98, v_launch at 26 s). Air that is only carried along,
// however fast and far, is not strained and nothing changes for it. The same two lookups as before.)
float detailAt(vec3 here, vec4 moved0, vec4 moved1) {
    float w = uDetail.w;
    float a0 = w / (1.0 + moved0.w * moved0.w), a1 = (1.0 - w) / (1.0 + moved1.w * moved1.w);
    if (a0 + a1 > 1e-6) w = a0 / (a0 + a1);
    float n = mix(detailNoise(here + moved1.xyz), detailNoise(here + moved0.xyz), w);
    n = clamp(0.5 + (n - 0.5) / sqrt(w * w + (1.0 - w) * (1.0 - w)), 0.0, 1.0);
    // (Where the younger layer too has been strained the air is sheared out of shape faster than the layers start
    // afresh, and whatever lumps they give are drawn out: fibres down a launch column's side, curtains of streaks
    // round a fire's column (ksp/build/run_s116). There the lumps fade toward the noise's middle, which carves and
    // mottles nothing: smooth smoke rather than wrong smoke. uLumpFade 0 = as until 2026-12-02.)
    if (uLumpFade > 0.0) {
        float young = min(moved0.w, moved1.w);
        n = 0.5 + (n - 0.5) / (1.0 + uLumpFade * young * young);
    }
    return n;
}
// (uLumpBumps 1: eaten where the noise is low, not where it is high. The noise is a field of peaks, one minus the
// distance to the nearest of a scatter of points; eaten where it is high, every peak is a round pit in a smooth
// lobe, pock-marks, dark on brown dust and black smoke. The other way about each peak is left standing as a
// bump and the creases run where the peaks' cells meet, as on a cumulus. bumpy() is the noise as the carving
// takes it.)
uniform float uLumpBumps;
float bumpy(float n) { return mix(n, 1.0 - n, uLumpBumps); }
uniform float uLumpVeil;   // 1 = a veil is thicker where the lumps peak (puffs), as the carving keeps them; 0 = thinner there (a net), as until 2026-12-02
uniform float uLumpVeilCut; // the share of a veil's mottling taken away: 0 = all of it, as until 2026-12-02; 1 = a veil left as it is
// (zEdge: the extinction below which smoke counts as edge, 1/m. It goes with the cell: the lumps are a few smoke cells
// across, and smoke is a solid body to the eye when a lump of it is opaque, whatever it is per metre. With one figure
// per metre for every window, a blast's black column in 3 m cells, 0.2 to 0.5 per metre and 30 m thick, counted as
// edge all the way through and was eaten into strings the sky showed between.)
// the share of the smoke that is left (s: its extinction, 1/m)
float erodeF(float s, float n, float zEdge) {
    if (s < 1e-6) return 1.0;
    // A veil, smoke away from any dense cloud's skin, is mottled by the lumps: thicker where one is and thinner
    // between, and the same smoke in all. (Until 2026-11-25 it was eaten, wholly where the noise was high: smoke one
    // could see through hung in the air in dots, and half of it was gone. The black smoke round a pad fire was a veil
    // of dots 20 s after the blast where without the lumps it is a cloud: ksp/build/run_s79, col_high_pad against
    // det0_high_pad; the owner, of that fire's smoke: "it doesn't look super realistic".)
    // (smoke that is a thin veil even cell by cell is left as it is: the lumps come in as a cell's own optical depth
    // passes a sixth to four fifths of the edge figure)
    float f = uDetail.x * smoothstep(0.15, 0.8, s / zEdge);
    // (uLumpVeil: thicker where the lumps peak and thinner between, as the carving of a dense body leaves its peaks
    // standing with uLumpBumps. Thinner at every peak and thicker along the borders between them, a veil was a
    // honeycomb net of smoke with a hole at each peak: cyan specks where the sky showed through the holes down a
    // launch column's shadowed side, and a mesh on the curtains round a pad fire's column foot, ksp/build/run_s118.)
    float nv = uLumpVeil > 0.5 ? bumpy(n) : n;
    // (uLumpVeilCut: whichever way it goes, thin smoke over the sky mottled by the lump noise shows the noise's cells,
    // a pad fire's curtains in a pattern of dark blobs and light gaps, ksp/build/run_s120. Real thin smoke has none.)
    return 1.0 + 1.4 * (1.0 - uLumpVeilCut) * f * (0.5 - nv);
}
vec4 erode(vec4 o, float n, float zEdge) { return o * erodeF(o.r, n, zEdge); }
// The same for dense smoke. A dense cloud's outline in the volume is a ramp a cell or two wide, and eating into smoke
// by how thin it is only nibbles the last decimetres of that: a launch cloud's first puffs stayed as smooth as cotton
// balls (outline dimension 1.05 where a real cloud has 1.2 and more). So the measure here is the smoke a few metres
// further in, along the surface's normal (which the lighting keeps): a sample counts as edge in proportion as it
// holds less than what lies behind it, and the lumps go metres deep whatever the density.
// (bumpy(): the noise as the carving takes it, uLumpBumps above erodeF.)
// (how much a sample is a dense body's skin, as erodeInF carves it: by the body behind it, and with uLumpHalo not a halo)
float lumpSkin(float s, float inside, float zEdge) {
    // (uLumpSkinK: carving smoke the sky shows through shows the noise as holes and specks however it is looked up;
    // carving an opaque body moves only its face. With the bounds as they were, a body 1.7 optical depths thick over
    // the probe's reach was all skin: the dots in a launch column's shadowed band, ksp/build/run_s122.)
    float K = uLumpSkinK > 0.0 ? uLumpSkinK : 1.0;
    float skin = smoothstep(K, 4.0 * K, inside / zEdge);
    if (uLumpHalo > 0.5) skin *= smoothstep(0.05, 0.33, s / max(inside, 1e-6));
    return skin;
}
// (uLumpFace: a sample holding three quarters or more of what lies behind it is the body's inside: 1 there, 0 at the face)
float lumpCore(float s, float inside) { return uLumpFace > 0.5 ? smoothstep(0.75, 1.0, s / max(inside, 1e-6)) : 0.0; }
float erodeInF(float s, float n, float inside, float zEdge) {
    if (s < 1e-6) return 1.0;
    float z = max(zEdge, 0.3 * inside);
    float x = s / (s + z), k = uDetail.x * bumpy(n);
    float y = clamp((x - k) / max(1.0 - k, 1e-3), 0.0, 0.9999);
    float eaten = min(z * y / ((1.0 - y) * s), 1.0);
    // (Only a body that is itself dense has a skin to carve. What lies behind a pad fire's column of soot is a few
    // edge figures deep, no more; carved like a white cloud's face its outline was a fringe of dots, where it is now
    // mottled as a veil is: ksp/build/run_s81, veil_high_pad.)
    // (uLumpHalo: only what is part of the body is its skin. A sample with under a third of what lies a few cells
    // further in is smoke round the body, a halo, not its face: carved like the face it was eaten wherever the lump
    // noise was not at a peak, and the peaks were left as a lattice of dots with the sky between, curtains of them
    // round a fire's column and cyan specks down a launch column's shadowed side (ksp/build/run_s116, burn2s_high_pad,
    // v_launch8). Mottled as a veil it keeps its smoke and is thicker and thinner by the lumps.)
    float skin = lumpSkin(s, inside, zEdge);
    float kept = mix(erodeF(s, n, zEdge), eaten, skin);
    // (uLumpFace: a sample that holds three quarters or more of what lies behind it is the body's inside, and is left
    // as it is. Carved like the skin it was thinned to between a fifth and all of itself by the noise, and a layer of
    // such smoke seen edge on, a pad fire's column foot, was mottled through: ksp/build/run_s121.)
    if (uLumpFace > 0.5) kept = mix(kept, 1.0, skin * lumpCore(s, inside));
    return kept;
}
// At most how much the lumps can change a sample (0 = not at all): the veil's mottling, and a dense body's skin carved,
// with uLumpFace not its inside; onSkin as view.comp takes erodeInF. (uLumpSkip: under 0.004 the lumps are not looked
// up. Seven more looks a sample, and a launch's picture took 31.7 ms with them and 6.3 without, ksp/build/run_s122.)
float lumpReach(float s, float inside, float zEdge, bool onSkin) {
    float veil = 0.7 * (1.0 - uLumpVeilCut) * uDetail.x * smoothstep(0.15, 0.8, s / zEdge);
    if (!onSkin) return veil;
    float skin = lumpSkin(s, inside, zEdge);
    return (1.0 - skin * lumpCore(s, inside)) * ((1.0 - skin) * veil + skin);
}
vec4 erodeIn(vec4 o, float n, float inside, float zEdge) {
    return o * erodeInF(o.r, n, inside, zEdge);
}
