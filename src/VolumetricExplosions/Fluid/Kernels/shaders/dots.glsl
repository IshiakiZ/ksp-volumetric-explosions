// (session 613, Tune.PicDots) What the passes of the smoke's picture by dots share (Dots.cs). The picture's program (view.comp) marches one line of sight for each two by two pixels a frame, through
// another of the four each frame; every pixel keeps a SAMPLE: a line that went through it, or the mean of some, with its light, how far off its smoke is, how deep that lies, how far the line went and where in the pixel
// it stands. From picture to picture a sample goes the way its own smoke went (the camera's move and the wind there), to another pixel when it leaves this one, and its light is never read between pixels, so that it does
// not blur. What is shown is put together from the nine samples round each pixel, by where they stand. (The way of the clouds' samples, tools/shaderpack/skieskeep.glsl, the same author's, for smoke.)
uniform sampler2D uDepth;       // the host's depth buffer
uniform ivec2 uDepthSize;
uniform vec4 uDepthPar;         // x 1 = use it, y near plane, z far plane (m), w 1 = reversed (1 at the near plane)
uniform ivec2 uFull;            // the picture's size, pixels
uniform ivec2 uWasFull;         // the kept picture's: another where the picture's size has just been changed (Flight.FineLines)
uniform ivec2 uDot;             // which pixel of each two by two this frame's lines went through
uniform vec3 uEyeAt, uEyeR, uEyeU, uEyeF;       // the camera in the windows' frame (m): its place, right and up over the tangents of half its angles of view, forward
uniform vec3 uWasAt, uWasR, uWasU, uWasF;       // and as it was at the last picture
uniform float uKept;            // 1 = there is a kept picture
uniform float uRe;              // the kept light's unit now over what it was then
const vec3 LUM = vec3(0.2126, 0.7152, 0.0722);
vec3 wayOf(vec2 at) { vec2 n = at / vec2(uFull) * 2.0 - 1.0; return normalize(uEyeF + uEyeR * n.x + uEyeU * n.y); }
vec3 wayWas(vec2 at) { vec2 n = at / vec2(uWasFull) * 2.0 - 1.0; return normalize(uWasF + uWasR * n.x + uWasU * n.y); }
// where a place (from the camera) stands in the picture, pixels; z how far ahead
vec3 seenNow(vec3 v) { float z = dot(v, uEyeF); vec2 n = vec2(dot(v, uEyeR) / dot(uEyeR, uEyeR), dot(v, uEyeU) / dot(uEyeU, uEyeU)) / max(z, 1e-3); return vec3((n * 0.5 + 0.5) * vec2(uFull), z); }
vec3 seenWas(vec3 v) { float z = dot(v, uWasF); vec2 n = vec2(dot(v, uWasR) / dot(uWasR, uWasR), dot(v, uWasU) / dot(uWasU, uWasU)) / max(z, 1e-3); return vec3((n * 0.5 + 0.5) * vec2(uWasFull), z); }
// how far ahead the scene's own surface is at a pixel (m along the way the camera looks; 1e6: nothing there)
float aheadOf(ivec2 f) {
    if (uDepthPar.x < 0.5) return 1e6;
    float d = texelFetch(uDepth, ivec2((vec2(f) + 0.5) / vec2(uFull) * vec2(uDepthSize)), 0).r;
    bool rev = uDepthPar.w > 0.5;
    if (rev ? d <= 1e-7 : d >= 0.9999999) return 1e6;
    float nf = uDepthPar.y * uDepthPar.z, span = uDepthPar.z - uDepthPar.y;
    return min(rev ? nf / (uDepthPar.y + d * span) : nf / (uDepthPar.z - d * span), 1e6);
}
// What is known of a sample beside its light, in four numbers of two bytes: how far off its smoke is; where it stands in its pixel (a byte each way, up to two pixels from the middle); how deep the smoke lies, of how
// far off it is, and how many lines the sample holds; how far its line went, and its kind (0 smoke, 1 nothing there). All nought: no sample. (r: at random, 0 to 1: rounded by it, or what goes by less than a step a frame
// would never go at all.)
vec4 toFour(float dist, vec2 off, float deep, float lines, float stop, float kind, vec2 r) {
    vec2 o = floor(clamp(off * 0.25 + 0.5, 0.0, 1.0) * 254.0 + r);
    return vec4(clamp(floor((log2(clamp(dist, 0.5, 1.3e5)) + 1.0) * (65534.0 / 18.0) + r.x) + 1.0, 1.0, 65535.0), o.x * 256.0 + o.y,
                clamp(floor(deep / max(dist, 0.5) * 1000.0 + 0.5), 0.0, 2047.0) * 32.0 + floor(clamp(lines / 8.0, 0.0, 1.0) * 31.0 + 0.5),
                clamp(floor((log2(clamp(stop, 0.5, 1e6)) + 1.0) * (16383.0 / 21.0) + 0.5), 0.0, 16383.0) * 4.0 + kind) / 65535.0;
}
vec4 whole(vec4 v) { return floor(v * 65535.0 + 0.5); }
float distOf(vec4 w) { return exp2((w.r - 1.0) * (18.0 / 65534.0) - 1.0); }
vec2 placeOf(vec4 w) { float x = floor(w.g / 256.0); return (vec2(x, w.g - 256.0 * x) / 254.0 - 0.5) * 4.0; }
float deepOf(vec4 w) { return floor(w.b / 32.0) * 0.001 * distOf(w); }
float linesOf(vec4 w) { return (w.b - 32.0 * floor(w.b / 32.0)) * (8.0 / 31.0); }
float stopOf(vec4 w) { return exp2(floor(w.a / 4.0) * (21.0 / 16383.0) - 1.0); }
float kindOf(vec4 w) { return w.a - 4.0 * floor(w.a / 4.0); }
// How deep a line's smoke lies (m, to a centimetre) and the share of a change that is to be taken at this picture, in one number: the air is worked out less often than it is drawn, and what a step of it changed
// of the light (a fire that burns down) is spread over the pictures until the next.
float withPart(float deep, float part) { return floor(clamp(deep, 0.0, 5e3) * 100.0 + 0.5) + 0.9 * clamp(part, 0.0, 1.0); }
float deepIn(float w) { return floor(w) * 0.01; }
float partIn(float w) { return fract(w) / 0.9; }
// How far a change that a whole place shares is believed: among how many lines it begins to count, and counts in full; how many times its own uncertainty it must be for that. (many: how many lines tell of it.)
const float MANY0 = 1.5, MANY1 = 3.0, BAR0 = 1.5, BAR1 = 3.0;
float sureOf(vec2 change, vec2 spread2, float many) {
    vec2 sure = abs(change) / sqrt(spread2 / max(many, 1.0) + vec2(1e-7));
    return smoothstep(MANY0, MANY1, many) * smoothstep(BAR0, BAR1, max(sure.x, sure.y));
}
// Whether a line that went as far as stop, its smoke at dist and so deep, says nothing of a pixel whose own goes as far as here: it was cut short by something in front that the pixel does not show, its smoke going on
// behind that; or it went on past what the pixel shows, through smoke that lies behind it.
bool strange(float dist, float deep, float stop, float here) {
    float far_ = dist + 1.8 * deep;
    return dist > 0.0 && ((stop < 0.95 * here - 0.25 && far_ > 0.96 * stop) || (here < 0.95 * stop - 0.25 && far_ > here));
}
