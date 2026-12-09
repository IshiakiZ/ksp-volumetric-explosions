// (p172g, 2026-12-07) A blast at sea's coarse spray where its drops are, worked out alike by react.comp, which sets its load
// in the air every step, and by forces.comp, whose carry (Tune.SeaCarry) lets the air in it down with it as it falls.
// Needs grid.glsl (uH) and emit.glsl (hash33, vnoise) first. Set only in the windows over such a blast (Window.SetSpray).
// (p169e, eighth round, Tune.SeaSpray) A blast at sea's coarse spray where its drops are (below, sprayIn):
uniform vec4 uSprayAt;      // xyz the blast, at the sea (window metres), w its time: since it went off, s, or held back by the air tau (1 - e^-t/tau) (0 = no spray)
uniform vec4 uSprayUp;      // xyz up, w gravity m/s2 (held back by the air, what lets it down w t2 / 2 with w's t: Window.SetSpray)
uniform vec4 uSprayAxis;    // xyz the way its tallest jets go, w their speed m/s
uniform vec4 uSprayLobe;    // x how narrow the column's lobe (a power of the cosine), y the dome's speed to the column's, z how far short between its jets, w how fine they are
uniform vec4 uSprayLoad;    // x g/kg times s m2 (its load at r from the charge, t after: x / (t r2)), y the least r, m, z the most g/kg, w the mist it leaves, g/kg
uniform vec4 uSprayFloor;   // x the sea's height along up (window metres), y the base surge's depth on it, m, z the depth it ends over, m, w how much more of its water is thrown fast (a power of the speed)
uniform float uSpraySeed;
uniform vec4 uSprayJet;     // (since session 292) w 1: its jets one by one (sprayJets), x how wide each (lattice cells), y the least
                            // of their speeds (of the most), z how much less deep the gaps up the middle; 0: noise of the way
uniform vec4 uSprayBillow;  // (since session 300) billows on its face (sprayIn): x their size, a share of its tallest jets' reach (0 =
                            // none), y how far they stand out of the face, in their own size (the noise's spread, about a third
                            // of that each way), z their least size, smoke cells, w its rim's least depth, a share of the reach
                            // (0.08 until then)
uniform vec4 uSpraySpread;  // (since session 301) x how far its ways have spread out from its middle's, radians (0 = none, as until
                            // then); (since session 303) y the power of a drop's share of its tallest jets' reach that spread
                            // goes as (0 = every drop alike, session 301's), z the lobe's room unspread over its room spread, w how
                            // fast its gaps fill as it spreads (by 1 + w times the spread, a radian over a jet's own width)
uniform vec4 uSprayGrey;    // (since session 298) x g of the explosive's soot in each g of the coarse spray up its column (0 = none),
                            // y the share of the soot in a cell that its drops falling out take with them, z its column's jets
                            // thinning over that share of their reach at their tips (0 = over a cell and a half, as until then)
// (p169e, eighth round, Tune.SeaSpray) A blast at sea's coarse spray, where its drops are. Its water is thrown from the
// charge at every speed up to the most each way, and the coarse drops go on as thrown and fall as anything thrown does:
// the air does not carry them; they drag it. So t after the blast a drop thrown at v the way n is at v t n - g t2 / 2 up,
// and the drops at x all went the way of x + g t2 / 2 up: without gravity's pull the spray fills the lobe r < V(n) t,
// and with it, that lobe let down by g t2 / 2. Laid in the air instead as a cone whose air was driven up it with its
// water (the seventh round's fountain), the air came in from the sides where it was stretched along it (incompressible:
// in a long cone at r / 2t), and the water with it, to a pole a third as wide as the cone by its top (session 289's tg1).
// V(n): the column's lobe, the speed of its tallest jets times the cosine of the angle off their way to the power
// uSprayLobe.x, or the dome's, uSprayLobe.y of that times the root of the cosine off up, whichever is more; each way only
// as far as its jets let it (noise of the way: the most between them uSprayLobe.z short, near the middle a third of that,
// so that the tallest go up the middle). The mass thrown at every speed alike, as much a way as that way's reach goes
// (a jet as thick at its root as at its tip), so the load is the same every way, uSprayLoad.x / (t r2), the jets the
// denser by their reach squared; or (since session 290, uSprayFloor.w = p) more of it thrown fast, as the speed to the
// power p: the load times (p + 1) u^p, u the share of its way's reach out (the same mass each way), so that the column
// is as thick across at its top as at its foot (p = 1), where at p = 0 its foot was a dark ball and its top thin.
// Held back by the air (Tune.SeaSprayDrag) a drop thrown at v is at v f - D up, f = tau (1 - e^-t/tau) and D = g tau
// (t - f): the same, with f for t and D for g t2 / 2 (uSprayAt.w and uSprayUp.w, Window.SetSpray).
// (since session 292, uSprayJet.w 1) Its jets one by one: a lattice over the ways, uSprayLobe.w cells to the radian, one jet
// in each at a random way in it and of a random speed (uSprayJet.y to 1 of the most), and one more straight up its middle,
// the fastest; a way's reach is the most of the jets near it, each falling off over uSprayJet.x of a cell, and between
// them uSprayLobe.z short (up the middle uSprayJet.z of that). The noise of the way before it was smooth: its gaps as wide
// as its jets and, near the middle, a third as deep, so that the column was a smooth grey egg (session 291's ti1).
// (since session 295) Only where its jets are wide enough for the cells to hold them, r the way out: a jet's width there,
// uSprayJet.x / uSprayLobe.w of r, from one cell (none) to two (whole). Narrower, they were held as one cell lit and the next
// not, which the march draws as grain: 0.60% in the still half a second after a 250 kg blast and 0.54% at one second
// (session 293's tk5), where the column is some 20 m tall and its jets a cell across.
float sprayJets(vec3 n, float c, float r, float gaps) {
    if (uSprayJet.w < 0.5) {
        vec3 q = n * uSprayLobe.w + vec3(uSpraySeed, 0.37 * uSpraySeed, 0.0);
        float v = vnoise(q).x + 0.5 * vnoise(2.3 * q + vec3(5.1, 1.7, 9.2)).y;
        float p = clamp(v, 0.0, 1.0);
        return 1.0 - gaps * (1.0 - p * p) * mix(0.3, 1.0, smoothstep(0.0, 0.1, 1.0 - c));
    }
    vec3 q = n * uSprayLobe.w + vec3(uSpraySeed, 0.37 * uSpraySeed, 0.61 * uSpraySeed);
    vec3 i0 = floor(q), f0 = q - i0;
    float w2 = max(uSprayJet.x * uSprayJet.x, 1e-3);
    // (the middle's: its way's angle off the middle, in cells)
    float e = max(1.0 - 2.0 * max(1.0 - c, 0.0) * uSprayLobe.w * uSprayLobe.w / w2, 0.0), best = e * e;
    for (int k = 0; k < 27; k++) {
        vec3 o = vec3(float(k % 3), float((k / 3) % 3), float(k / 9)) - 1.0;
        vec3 hs = hash33(i0 + o + 0.5);
        vec3 d = o + hs - f0;
        float b = max(1.0 - dot(d, d) / w2, 0.0);
        best = max(best, mix(uSprayJet.y, 1.0, hash33(i0 + o + vec3(17.5, 5.5, 3.5)).x) * b * b);
    }
    float held = smoothstep(uH, 2.0 * uH, uSprayJet.x * r / max(uSprayLobe.w, 1e-3));
    return 1.0 - gaps * held * (1.0 - best) * mix(uSprayJet.z, 1.0, smoothstep(0.0, 0.02, 1.0 - c));
}
// (since session 300) One minus the squared distance to the nearest of a jittered lattice of points, q in lattice cells:
// a field of rounded caps, the creases between them where two cells meet (its mean 0.7; the march's lump noise is the same
// lattice's one minus the distance, View.MakeNoise, but this is worked out here and not tiled).
float billowNoise(vec3 q) {
    vec3 i0 = floor(q), f0 = q - i0;
    float best = 9.0;
    for (int k = 0; k < 27; k++) {
        vec3 o = vec3(float(k % 3), float((k / 3) % 3), float(k / 9)) - 1.0;
        vec3 d = o + hash33(i0 + o + vec3(41.5, 7.5, 23.5)) - f0;
        best = min(best, dot(d, d));
    }
    return clamp(1.0 - best, 0.0, 1.0);
}
// how far inside the spray x lies (from the blast, gravity's pull taken off), as a share of the reach its way: under 0, outside
// (col: how much the way is the column's, not the dome's: 1 where the column's lobe reaches further, less where the dome's does;
// L: its load's share of the load the lobe spread all the way would have, uSpraySpread)
float sprayIn(vec3 x, float t, out float J, out float col, out float L) {
    float r = length(x);
    J = 1.0; col = 1.0; L = 1.0;
    if (r < 1e-3) return 1.0;
    vec3 n = x / r;
    float c = dot(n, uSprayAxis.xyz), cu = dot(n, uSprayUp.xyz);
    if (cu <= 0.0) return -1.0;
    // (since session 301, uSpraySpread) Spread out as it ages: the Navy's film of USS Jackson's shock trial shows its column
    // a narrow spike of jets 2 s after the blast, half as wide as tall at 3.5 s, and a mass as wide as tall by 6 s, where a
    // lobe thrown once keeps its shape as it grows (the cosine to the 1.5 a bush as wide as tall from the first, to the cube
    // a pole a third as wide as tall to the end). The spray's drops are dragged by the air they set going and by each
    // other's wakes, sideways too, the more the further they have gone and the slower they go: each way's spray spread
    // that angle further out from the middle (Window.SetSpray, growing as the tallest jets near their top). A drop at x
    // went the way m: x's way turned back towards the middle by it (within it, the middle's), and its jets are looked up
    // there; the gaps between them fill as they spread (uSprayLobe.z, Window.SetSpray), and the load is laid over the
    // wider lobe (uSprayLoad.x, the same mass).
    // (since session 303, uSpraySpread.y) Spread alike, every drop the same angle, the column was a ball as wide as tall by
    // 3 s and a drum filling its window by 6 s (session 301's tv3), where the Jackson's has a narrow foot under a widening
    // head, a V: the drops thrown fastest are the furthest out, slowed the most by the air and each other's wakes, and spread
    // the most; those thrown slowest are near the sea, and not at all. So each drop's spread as the power uSpraySpread.y of
    // its share of the tallest jets' reach, and with it its gaps' filling and its load: the lobe's room at that spread, near
    // enough as its share of the way from the room unspread to the room spread all the way (uSpraySpread.z their ratio).
    vec3 m = n;
    float cs = c, gaps = uSprayLobe.z;
    if (uSpraySpread.x > 0.0) {
        float w = uSpraySpread.y > 0.0 ? pow(clamp(r / max(uSprayAxis.w * t, 1e-3), 0.0, 1.0), uSpraySpread.y) : 1.0;
        float sp = uSpraySpread.x * w;
        gaps /= 1.0 + sp * uSpraySpread.w;
        L = 1.0 / max(mix(uSpraySpread.z, 1.0, w), 1e-3);
        float th = acos(clamp(c, -1.0, 1.0)), th0 = max(th - sp, 0.0);
        vec3 side = n - c * uSprayAxis.xyz;
        float sl = length(side);
        cs = cos(th0);
        m = sl > 1e-4 ? uSprayAxis.xyz * cs + side * (sin(th0) / sl) : uSprayAxis.xyz;
    }
    float pc = cs > 0.0 ? pow(cs, uSprayLobe.x) : 0.0, pd = uSprayLobe.y * sqrt(cu);
    col = pc / max(max(pc, pd), 1e-6);
    float V = uSprayAxis.w * max(pc, pd);
    // (since session 300, uSprayBillow) Billows on its face, as big as the grid holds: the Navy's film of USS Jackson's shock
    // trial shows its column a cauliflower of billows some ten to twenty metres each, where the spray's face was the smooth
    // skin of its lobe and jets, a bunch of soft petals, and the march's lumps (detail.glsl), finer than a cell and a half,
    // only crinkle a face. The face pushed out where a field of rounded caps peaks and in at the creases between them, by up
    // to uSprayBillow.y of their size; looked up at x / b with b their size, uSprayBillow.x of the tallest jets' reach (V t
    // grows with t as b does): at the speed each drop was thrown with, so that a billow goes out with its water and grows with
    // the column, as a real one does. Never smaller than uSprayBillow.z smoke cells (finer, the grid shows them as grain),
    // and coming in as they grow to that from half of it: the dome the shock lifts first is smooth.
    float bs = uSprayBillow.x * uSprayAxis.w * t, b = max(bs, uSprayBillow.z * uH);
    float bulge = uSprayBillow.x > 0.0 ? 0.3 * uSprayBillow.y * b * smoothstep(0.5, 1.0, bs / b) : 0.0;
    if (r >= V * t + bulge) return -1.0;               // (outside even where its jets and billows reach furthest)
    J = sprayJets(m, cs, r, gaps);
    float reach = max(V * J * t, 1e-3);
    float inside = 1.0 - r / reach;
    if (bulge > 0.0) inside += bulge * (billowNoise(x / b + vec3(0.71, 0.13, 0.37) * uSpraySeed) - 0.7) / (0.3 * reach);
    return inside;
}
// (p172g) The load the spray holds at x (gravity's pull taken off) inside it (sprayIn's inside over 0, and its J, col and L),
// g/kg, before the most a cell may hold (uSprayLoad.z); shape its jets' and its rim's share. The same mass every way, more
// of it thrown fast (uSprayFloor.w), its rim no sharper than a cell and a half nor shallower than uSprayBillow.w of the
// reach, its column's jets thinning over uSprayGrey.z of their reach at their tips (react.comp says when each came).
float sprayRaw(vec3 x, float t, float inside, float J, float col, float L, out float shape) {
    float r = max(length(x), uSprayLoad.y), p = max(uSprayFloor.w, 0.0);
    float cTop = dot(x, uSprayAxis.xyz) / max(length(x), 1e-3);
    float tip = uSprayGrey.z * col * (uSprayGrey.w > 0.0 ? smoothstep(uSprayGrey.w, 1.0, cTop) : 1.0);
    float rim = max(max(uSprayBillow.w, 1.5 * uH / max(length(x), uH)), tip);
    shape = J * J * smoothstep(0.0, rim, inside);
    return uSprayLoad.x * L * (p + 1.0) * pow(max(1.0 - inside, 1e-3), p) / (t * r * r);
}
