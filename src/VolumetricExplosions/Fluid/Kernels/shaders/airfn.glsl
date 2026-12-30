// (session 612, 2026-12-27) A blast where there is no air to speak of (Airless.cs). Nothing slows what it throws and nothing
// stirs it, so each bit keeps the speed it left with: at an age t it lies at x0 + v t + g t^2 / 2, and what lies at a place x
// is what left with the one speed v = (x - x0 - g t^2 / 2) / t. The cloud at any moment is therefore one picture of speeds,
// F(v), stretched by t and let fall, its density M F(v) / t^3; there is nothing to step. A straight line through the scene is
// a straight line through the speeds, so a ray of sight is marched there; and the sun's way in is one too, so how much matter
// lies between a bit and the sun is the same integral over F at every moment, divided by t^2: worked out once for the blast
// (airlight.comp), and right for the whole of its life. In the thinnest air, which stops what little gas there is within some
// tens or hundreds of metres, t is replaced by A = T (1 - exp(-t / T)), the way gone by what is slowed alike: the rest holds.
//
// Two kinds of matter, by their speeds:
//   ice   what the tanks let out: liquid that boils at once where nothing presses on it, half of it frozen by the other half's
//         boiling, white, thinning as 1 / t^2. (session 615) The most of what one sees of it is the vapour's own cloud: gas let go flies
//         apart as one ball, thickest in the middle and thinning to nothing at a greatest speed, the finest frost carried along in it;
//         the billows it had as it broke out of its tanks are frozen into it, for nothing stirs it any more: they only grow. In it
//         the coarser frost, which the gas could not carry so far: a slow heart, and a few fast fingers of every length;
//   dust  what the blow and the gas throw off the ground: a cone from the crater (most of it slow, a power law of the speed)
//         and a low fast sheet the gas blows along the ground, both in rays; it falls back as it went up. (session 616) And the front:
//         what the edge of the gas picks up as it sweeps over the ground and drives before it, a ragged ring of dust running out just
//         ahead of the ball's foot.
uniform vec4 uIce;          // x greatest speed, y the slow heart's speed, z its share, w 1 over the ground (nothing goes down)
uniform vec4 uIce2;         // x how many lumps along a finger (by the speed's logarithm), y how far they part (0 to 1), z how far it strays, w its head
uniform vec4 uDust;         // x greatest speed, y the slowest there is much of, z the power its mass falls off by with speed, w how rayed
uniform vec4 uDust2;        // x the cone's height over the ground (radians), y its half width, z the sheet's half width, w free
uniform vec4 uFront;        // the dust the gas drives before it: x its speed, m/s (0: none), y so that its picture of speeds holds its share, z how thick it is, of that speed, w how high it goes, radians
uniform vec4 uNorm;         // the heart's, the fingers', the cone's and the sheet's: so that each picture of speeds holds one
uniform vec3 uUp;           // the ground's way up there, in the blast's own frame
uniform vec3 uTurnA;        // the blast's own turn of the ice's fingers (two of its rows; the third is their cross product)
uniform vec3 uTurnB;
uniform vec3 uSideA;        // two ways along the ground, square to uUp, turned for the blast: the dust's rays go by them
uniform vec3 uSideB;
uniform vec4 uFog;          // the vapour's cloud: x its greatest speed on the whole, m/s (0: none), y so that its picture of speeds holds its share, z how far its billows stand out, w how much thinner it is between them
uniform vec4 uFog2;         // its veil, the vapour that runs ahead with next to no frost in it: x its greatest speed over the cloud's own, y how much of it there is in the middle against the cloud there, z how streaked it is; w how much its broadest lumps count: how far the whole of it is from round
uniform sampler2D uDomes;   // rounded lumps, a hundred and twenty-eight slices of them (the climbing trail's: bodyfn.glsl, domesAt)
uniform sampler2D uJets;    // airjets.comp's map, and the softer and softer ones made of it (airsoft.comp), side by side
uniform float uBlur;        // how far the bits that fly together part in speed all the same, m/s: nothing finer than that is left to see

vec2 folded(vec3 d) {
    d /= abs(d.x) + abs(d.y) + abs(d.z);
    vec2 p = d.xy;
    if (d.z < 0.0) { vec2 s = vec2(d.x >= 0.0 ? 1.0 : -1.0, d.y >= 0.0 ? 1.0 : -1.0); p = (1.0 - abs(d.yx)) * s; }
    return p * 0.5 + 0.5;
}
// The map that way, at one of its seven widths: 1024 a side at the left, and beside it 512, 256 and so on to 16, one under another.
vec4 jetsAt(vec3 d, float level) {
    float n = 1024.0 * exp2(-level);
    vec2 o = level < 0.5 ? vec2(0.0, 0.0) : vec2(1024.0, 1024.0 - 2.0 * n);
    return textureLod(uJets, (o + folded(d) * (n - 1.0) + 0.5) / vec2(1536.0, 1024.0), 0.0);
}
// Which of them: what flies at s parts by uBlur / s in its way, and nothing is asked for finer than "seen" (both radians).
// (A whole number: "dither", 0 to 1, says when to go up to the next.)
float levelAt(float s, float seen, float dither) { return clamp(floor(log2(max(max(uBlur / s, seen) * 480.0, 1.0)) + dither), 0.0, 6.0); }
// The fingers that way, at that speed: two such maps, turned apart, and along a finger the one gives way to the other and back,
// at speeds of its own, so that a finger is a string of lumps and not a ray of light.
vec2 iceJets(vec3 d, float s, float lv) {
    vec3 e = vec3(dot(d, uTurnA), dot(d, uTurnB), dot(d, cross(uTurnA, uTurnB)));
    // (and they stray a little from the straight line: what flew off beside one another met on the way out)
    float l = log(s + 1.0), bend = uIce2.z;
    vec3 k = sin(vec3(5.3, 6.1, 4.7) * l + e.yzx * 9.0 + vec3(0.0, 2.1, 4.2)) + 0.5 * sin(vec3(13.0, 11.0, 15.0) * l + e.zxy * 23.0);
    vec4 a = jetsAt(e + bend * k, lv), b = jetsAt(vec3(-e.y, e.z, -e.x) + bend * k.zxy + 0.10 * bend * a.rgr, lv);
    float w = 0.5 + 0.5 * sin(uIce2.x * l + 19.0 * a.r + 11.0 * b.r);
    w *= uIce2.y * w * (3.0 - 2.0 * w);
    return vec2(mix(a.r, b.r, 0.45 * w), mix(a.g, b.g * 1.25, w));
}
vec2 dustRays(vec3 d, float s, float lv) {
    float x = dot(d, uSideA), y = dot(d, uSideB), z = dot(d, uUp);
    float l = log(s + 1.0), bend = 0.7 * uIce2.z;
    vec3 k = sin(vec3(5.3, 6.1, 4.7) * l + vec3(y, x, x + y) * 9.0 + vec3(0.0, 2.1, 4.2)) + 0.5 * sin(vec3(13.0, 11.0, 15.0) * l + vec3(x - y, x, y) * 23.0);
    vec4 a = jetsAt(vec3(x, y, z) + bend * k, lv), b = jetsAt(vec3(-0.8 * x + 0.6 * y, -0.6 * x - 0.8 * y, z) + bend * k.zxy, lv);
    float w = 0.5 + 0.5 * sin(uIce2.x * 1.3 * l + 23.0 * a.b + 13.0 * b.b);
    w *= uIce2.y * w * (3.0 - 2.0 * w);
    return vec2(mix(a.b, b.b, 0.45 * w), mix(a.a, b.a * 1.25, w));
}

// The vapour. Lumps in four sizes push its outside out and in, each as round as the way across it grows with the speed; a little drawn out
// along their way, for what is ahead in a burst flies faster. FOGFAR: no billow reaches farther, of its greatest speed on the whole.
// Round it a thin veil: gas alone flies more than twice as fast as gas that has frost to carry. It is all but a ball, a little uneven in lumps
// of two sizes, and streaked a little by what broke out first. (In its first tenth of a second it is thick, and its outline is what one sees:
// when it went farther some ways than others by half, in two or three broad lobes, that was a box with a flat top.)
const float FOGFAR = 1.36;
float airDomes(vec3 q) {
    vec3 p = fract(q) * 128.0;
    float z = p.z < 0.5 ? p.z + 127.5 : p.z - 0.5, z0 = min(floor(z), 127.0), row = floor((z0 + 0.5) / 16.0);
    vec2 v = textureLod(uDomes, (vec2(z0 - 16.0 * row, row) * 130.0 + 1.0 + p.xy) / vec2(2080.0, 1040.0), 0.0).rg;
    return mix(v.x, v.y, z - z0);
}
// fine: how much of its smaller lumps is asked for (0: none, and two pictures fewer are read: where it is so thin that nobody sees them).
float fogOf(vec3 d, float s, float fine) {
    if (uFog.x <= 0.0 || uIce.w > 0.5 && dot(d, uUp) < 0.0) return 0.0;
    float x = s / max(uFog.x, 1e-3);
    vec3 e3 = vec3(dot(d, uTurnA), dot(d, uTurnB), dot(d, cross(uTurnA, uTurnB))), u = e3 * pow(x + 0.02, 0.75);
    float far_ = 0.30 * airDomes(e3.zxy * 0.17 + vec3(0.62, 0.24, 0.91)) + 0.32 * airDomes(e3.yzx * 0.50 + vec3(0.13, 0.67, 0.38)) - 0.527, go = uFog2.x * clamp(1.0 + far_, 0.8, 1.15), v = 1.0 - x * x / (go * go), veil = 0.0;
    if (v > 0.0) veil = uFog2.y * v * v * v * (1.0 + uFog2.z * (jetsAt(e3.yzx, 3.0).g / 0.38 - 1.0));
    if (x >= FOGFAR) return uFog.y * veil;
    float a = airDomes(u * 0.42 + vec3(0.31, 0.07, 0.59)) - 0.85, b = airDomes(u.yzx * 1.05 + vec3(0.77, 0.43, 0.12)) - 0.85, c = 0.0, f = 0.0;
    if (fine > 0.0) { c = fine * (airDomes(u.zxy * 2.6 + vec3(0.19, 0.88, 0.36)) - 0.85); f = fine * (airDomes(u * 6.7 + vec3(0.53, 0.21, 0.74)) - 0.85); }
    float r = x / clamp(1.0 + uFog.z * (uFog2.w * a + 0.50 * b + 0.25 * c + 0.12 * f), 0.45, FOGFAR), e = 1.0 - r * r;
    if (e <= 0.0) return uFog.y * veil;
    return uFog.y * (e * e * max(1.0 + uFog.w * (0.6 * a + b + 0.8 * c + 0.6 * f), 0.0) + veil);
}
// (and the most of it at a speed no less than that)
float fogMost(float lo) {
    float x = lo / max(uFog.x, 1e-3), r = x / FOGFAR, e = max(1.0 - r * r, 0.0), v = max(1.0 - x * x / (1.33 * uFog2.x * uFog2.x), 0.0);
    return uFog.x > 0.0 ? uFog.y * (e * e * (1.0 + 0.45 * uFog.w) + uFog2.y * v * v * v * (1.0 + 2.0 * uFog2.z)) : 0.0;
}
// The greatest speed of any of the ice's.
float iceFar() { return max(uIce.x, uFog.x * max(FOGFAR, 1.15 * uFog2.x)); }

// The dust's front. Each streamer of it runs a little ahead of its neighbours or behind them, the stronger the higher; and what goes lowest goes fastest, so
// that it runs out into a toe along the ground (as high all the way out, it ended in an upright wall). FRONTFAR: none goes faster, of its speed on the whole.
const float FRONTFAR = 1.65;
float leans(float h) { return 1.13 - 0.24 * min(h, 1.6); }
float frontAt(float s, float el, vec2 j) {
    if (uFront.x <= 0.0) return 0.0;
    float far_ = 0.85 + 0.45 * min(j.x, 0.8), h = el / (uFront.w * (0.45 + 1.7 * j.x)), f = (s / (uFront.x * far_ * leans(h)) - 1.0) / uFront.z;
    return uFront.y * exp(-f * f - h * h) * (0.30 + 0.70 * min(1.8 * j.y, 3.0));
}
float frontMost(float s, float lo, float el, float half_, vec2 j) {
    if (uFront.x <= 0.0) return 0.0;
    float h = max(el - half_, 0.0) / (uFront.w * (0.45 + 1.7 * j.x)), c1 = uFront.x * (0.85 + 0.45 * min(j.x, 0.8)) * leans(h), hi = 2.0 * s - lo, off = max(max(lo - c1, 0.63 * uFront.x - hi), 0.0) / (c1 * uFront.z);
    return uFront.y * exp(-off * off - h * h) * (0.30 + 0.70 * min(1.8 * j.y, 3.0));
}
// The greatest speed of any of the dust.
float dustFar() { return max(uDust.x, FRONTFAR * uFront.x); }

// The most there can be of each near a way and a speed: what the march asks before it looks closer. Never less than there is, for
// all that lies within a step's width (half: half of it, radians; lo: the least speed in it), and next to nothing where no finger comes.
vec4 mostAt(vec3 d) { return textureLod(uJets, (vec2(1280.0, 512.0) + folded(d) * 63.0 + 0.5) / vec2(1536.0, 1024.0), 0.0); }
float iceMost(vec3 d, float s, float lo, float half_) {
    float jet = 0.0;
    if (uIce.w > 0.5 && dot(d, uUp) < -half_ - 0.02) return 0.0;
    vec3 e = vec3(dot(d, uTurnA), dot(d, uTurnB), dot(d, cross(uTurnA, uTurnB)));
    float l = log(s + 1.0), bend = uIce2.z;
    vec3 k = sin(vec3(5.3, 6.1, 4.7) * l + e.yzx * 9.0 + vec3(0.0, 2.1, 4.2)) + 0.5 * sin(vec3(13.0, 11.0, 15.0) * l + e.zxy * 23.0);
    vec4 a = mostAt(e + bend * k), b = mostAt(vec3(-e.y, e.z, -e.x) + bend * k.zxy);
    float r = max(a.r, b.r), g = max(a.g, 1.25 * b.g), x = lo / (uIce.x * r), h = lo / (uIce.y * (0.55 + 1.3 * r)), heart = uNorm.x * exp(-h * h);
    if (x < 1.0) { float q = 1.0 - x * x; jet = uNorm.y * g * (q * q + uIce2.w); }
    return heart * (0.45 + 0.55 * min(g, 3.0)) + jet;
}
float dustMost(vec3 d, float s, float lo, float half_) {
    float x = dot(d, uSideA), y = dot(d, uSideB), z = dot(d, uUp);
    if (z < -half_ - 0.02 || lo >= dustFar()) return 0.0;
    float l = log(s + 1.0), bend = 0.7 * uIce2.z;
    vec3 k = sin(vec3(5.3, 6.1, 4.7) * l + vec3(y, x, x + y) * 9.0 + vec3(0.0, 2.1, 4.2)) + 0.5 * sin(vec3(13.0, 11.0, 15.0) * l + vec3(x - y, x, y) * 23.0);
    vec4 a = mostAt(vec3(x, y, z) + bend * k), b = mostAt(vec3(-0.8 * x + 0.6 * y, -0.6 * x - 0.8 * y, z) + bend * k.zxy);
    float jx = max(a.b, b.b), jy = max(a.a, 1.25 * b.a);
    float el = asin(clamp(z, 0.0, 1.0)), front = frontMost(s, lo, el, half_, vec2(jx, jy));
    if (lo >= uDust.x * mix(1.0, jx, uDust.w)) return front;
    float slow = lo / (uDust.y * (0.30 + 2.1 * jx)), fast = sqrt(lo / uDust.x);
    float top = uDust2.x - 0.22 * fast + 0.75 * (jx - 0.32), foot = uDust2.x - 0.22 * fast - 0.24;
    float dev = max(max(el - top, foot - el) - half_, 0.0) / (uDust2.y * (0.45 + 0.7 * jx) + 0.20 * fast), low = max(el - half_, 0.0) / (uDust2.z * (0.3 + 3.2 * jx * jx));
    return (uNorm.z * pow(1.0 + slow, -uDust.z) * exp(-dev * dev) + uNorm.w * exp(-low * low) / (lo * lo + 0.0025 * uDust.x * uDust.x)) * max(1.0, jy * (0.35 + 1.3 * jy)) + front;
}

// The heart's and the fingers': how much of the ice left with the speed s (1/(m/s)^3), j the fingers' map that way.
float iceOf(float s, float up, vec2 j) {
    if (uIce.w > 0.5) { if (up < 0.0) return 0.0; }
    // (the slow heart goes farther where the fingers do: a round ball of its own showed as a soft halo between short ones)
    float h = s / (uIce.y * (0.55 + 1.3 * j.x)), x = s / (uIce.x * j.x);
    float heart = uNorm.x * exp(-h * h) * (0.45 + 0.55 * min(j.y, 3.0));
    float jet = 0.0;
    // (a finger is thickest at its head: what is slowest to come off it is stripped back along it)
    if (x < 1.0) { float e = 1.0 - x * x, q = (1.0 - x) / 0.12; jet = uNorm.y * j.y * (e * e + uIce2.w * smoothstep(0.0, 0.08, 1.0 - x) * exp(-q * q)); }
    return heart + jet;
}
// The dust's.
float dustOf(float s, float up, vec2 j) {
    if (up <= 0.0 || s >= dustFar()) return 0.0;
    float el = asin(min(up, 1.0)), front = frontAt(s, el, j);
    float edge = 1.0 - smoothstep(0.35, 1.0, s / (uDust.x * mix(1.0, j.x, uDust.w)));
    if (edge <= 0.0) return front;
    // (each streamer of it left at a speed of its own: they end at every length, and not together in a haze)
    float slow = s / (uDust.y * (0.30 + 2.1 * j.x));
    // (the faster, the more broken up into rays; what barely leaves the crater goes up as one wall)
    float rayed = uDust.w * slow / (slow + 0.8), much = mix(1.0, j.y * (0.35 + 1.3 * j.y), rayed);
    // (neither the cone nor the sheet ends at one height all round: each finger stands where it was thrown)
    // (and what is thrown first and fastest goes up lower and less in one line than what follows it out of the crater)
    float fast = sqrt(s / uDust.x);
    float cone = (el - uDust2.x + 0.22 * fast - 0.75 * (j.x - 0.32)) / (uDust2.y * (0.45 + 0.7 * j.x) + 0.20 * fast), sheet = el / (uDust2.z * (0.3 + 3.2 * j.x * j.x));
    float a = uNorm.z * pow(1.0 + slow, -uDust.z) * exp(-cone * cone);
    float c = uNorm.w * exp(-sheet * sheet) / (s * s + 0.0025 * uDust.x * uDust.x);
    return (a + c) * edge * much + front;
}
// (all of the ice: the vapour's cloud too)
float iceAt(vec3 v, float seen) { float s = max(length(v), 1e-3); vec3 d = v / s; return iceOf(s, dot(d, uUp), iceJets(d, s, levelAt(s, seen, 0.5))) + fogOf(d, s, 1.0); }
// (grains of rock part far less than frost and its gas do: a quarter)
float dustAt(vec3 v, float seen) { float s = max(length(v), 1e-3); vec3 d = v / s; return dustOf(s, dot(d, uUp), dustRays(d, s, levelAt(4.0 * s, seen, 0.5))); }
