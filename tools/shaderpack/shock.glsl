#ifdef VERTEX
#version 150
uniform vec4 _ShockSheet;    // xy: 1 (the sheet as large as the screen), z: its depth, w: 1
in vec3 in_POSITION0;
out vec2 vs_TEXCOORD0;
void main()
{
    // One triangle that covers the whole screen, given in the screen's own coordinates (-1 to 1 each way).
    gl_Position = vec4(in_POSITION0.xy * _ShockSheet.xy, _ShockSheet.z, _ShockSheet.w);
    vs_TEXCOORD0 = in_POSITION0.xy;
}
#endif
#ifdef FRAGMENT
#version 150
// The shock front of a blast: a thin shell of squeezed air racing outward, which bends the light that
// passes through it. Nothing is drawn of the shell itself. The picture as it stands (everything drawn so
// far, smoke and fire included) is drawn again with each pixel read from a little to one side: where the
// line of sight just grazes the shell, which from outside is a ring round the blast that sweeps across the
// view, and where the shell meets the ground, a ring racing along it. Across the front the picture is drawn
// together from both sides and let go again, smoothly, so that there is no line to be seen anywhere: only what
// lies behind, rippling as the front goes over it. Whatever stands in front of the shell is left alone.
//
// And when a front reaches the camera itself the whole picture swells, most at its corners, and bounces back.
//
// In damp air a big blast's front leaves a cloud behind it for a moment: the one thing of a front that is drawn
// (see vapour).
uniform vec4 _ShockEye;      // xyz: where the camera is
uniform vec4 _ShockRight;    // xyz: the camera's right, as long as half the picture is wide at one metre off; w: that length
uniform vec4 _ShockUp;       // the same, upward
uniform vec4 _ShockAhead;    // xyz: the way the camera looks, w: the picture's height over its width
uniform vec4 _ShockDepth;    // xy: turn a depth read from the picture of depths into metres ahead, z: 1 if there is such a picture, w: what it reads where nothing was drawn
uniform vec4 _ShockC0;       // xyz: the middle of a front, w: its radius in metres (0: there is none)
uniform vec4 _ShockC1;
uniform vec4 _ShockC2;
uniform vec4 _ShockC3;
uniform vec4 _ShockP0;       // x: how far it pushes the picture at most, in heights of the screen, y: how wide the front is, in metres, z: the least it may look, in heights of the screen, w: how much lighter and darker it shows
uniform vec4 _ShockP1;
uniform vec4 _ShockP2;
uniform vec4 _ShockP3;
uniform vec4 _ShockG0;       // xyz: which way is up where the front is, w: how far its ring along the ground pushes the picture, in heights of the screen (0: it is not on the ground)
uniform vec4 _ShockG1;
uniform vec4 _ShockG2;
uniform vec4 _ShockG3;
uniform vec4 _ShockPulse;    // x: how far the whole picture is read from further out at its corners just now, in halves of the screen (less than nothing: the picture swells), y: how far the colours part
uniform vec4 _ShockW0;       // x: the blast's size, the cube root of its charge in kilograms of TNT, in metres (0: it leaves no cloud), y: how far the air at its middle is above its dew point (kelvin, as at 15 degrees), z: how much less a metre higher, w: its fireball's radius
uniform vec4 _ShockW1;
uniform vec4 _ShockW2;
uniform vec4 _ShockW3;
uniform vec4 _ShockSun;      // xyz: towards the sun
uniform vec4 _ShockSunLight; // rgb: the sun's light (amounts of light: what the screen shows is their square root), w: how much more a thin cloud shows towards the sun
uniform vec4 _ShockSky;      // rgb: the sky's light (the same), w: for the first front, a nuclear explosion's: how far to its side its stem reaches, metres (0: it has none)
uniform vec4 _ShockFire;     // rgb: the fire's light, as it lights the smoke a fireball's radius from it (the same), w: for the first front, a nuclear explosion's: how far over where it went off its head's middle now stands, metres (0: its fire is where it went off)
uniform sampler2D _VolScene; // the picture so far
uniform sampler2D _CameraDepthTexture;
// (Since 2026-11-23: the explosions' own smoke in front, as sprite.glsl reads it. The smoke is see-through and is not in the
// picture of depths: what stood behind a cloud near the camera was taken for what the pixel showed, and where that lay beyond
// the shell the cloud was bent with it, by as much as the ground or the buildings behind it each were. As a front passed the
// camera the cloud came apart along their outlines for a frame or two: ksp-volumetric-explosions issue 3's films of 2026-11-23,
// ve3_near at 5.83 s. Now only the light come through the smoke from beyond the shell is bent, and the cloud a big blast leaves
// behind its front is hidden by the smoke in front of it. _ShockSmoke.x 0 (Settings.TestShockSmoke 1): as until then.)
uniform vec4 _ShockSmoke;    // x: 1 to go by the smoke in front (Air.Shocks)
uniform vec4 _VolCamera;     // (Air.ForCamera) w: what the smoke's depths are kept times (this camera's)
uniform vec4 _VolFrontOn;    // (Layers) x: 1 if its picture of the smoke in front was drawn for this camera this frame
uniform sampler2D _VolFront;      // (Layers) the nearest patch's: how much it hides, where its smoke lies on the whole, how widely; and how much the rest hide
uniform sampler2D _VolFront1;     // (Layers) the rest's: where their smoke lies on the whole, how widely
in vec2 vs_TEXCOORD0;
out vec4 SV_Target0;

float shade;
vec4 smokeNear;              // (this pixel's smoke in front, as _VolFront has it: nothing where x and w are 0)
vec2 smokeRest;

// How much of smoke that lies at `d` on the whole, spread `w` along the ray, lies in front of `z` (all times the camera's scale): as sprite.glsl.
float before(float z, float d, float w, float least)
{
    return 1.0 / (1.0 + exp(-clamp(1.702 * (z - d) / sqrt(w * w + least * least), -30.0, 30.0)));
}

// How much of what lies `metres` off along this pixel's line of sight shows through the explosions' smoke in front of it (1: all of it, where there is none).
float through(float metres)
{
    if (smokeNear.x <= 0.0 && smokeNear.w <= 0.0) return 1.0;
    float scale = max(_VolCamera.w, 1e-6);
    float z = metres * scale;
    // (never sharper than a few tenths of a metre, more further off: as sprite.glsl)
    float least = (0.3 + 0.004 * metres) * scale;
    return (1.0 - smokeNear.x * before(z, smokeNear.y, smokeNear.z, least)) * (1.0 - smokeNear.w * before(z, smokeRest.x, smokeRest.y, least));
}

// Across a front, from one width inside it (-1) to one width outside (1): nothing right at it, the picture
// drawn towards it from both sides, and nothing again a width away. (4.68: so that the most is 1.)
float ripple(float d)
{
    return d * (1.0 - pow(abs(d), 0.8)) * 4.68;
}

// Where on the screen a place is, given from the eye.
vec2 screenOf(vec3 v)
{
    return vec2(dot(v, _ShockRight.xyz) / (_ShockRight.w * _ShockRight.w), dot(v, _ShockUp.xyz) / (_ShockUp.w * _ShockUp.w)) / max(dot(v, _ShockAhead.xyz), 1e-3) * 0.5 + 0.5;
}

vec2 front(vec4 c, vec4 p, vec4 g, vec3 rd, float scene)
{
    vec2 moved = vec2(0.0);
    if (c.w <= 0.0) return moved;
    float span = 2.0 * _ShockUp.w;                 // metres to a height of the screen, a metre off
    vec3 toC = c.xyz - _ShockEye.xyz;
    float along = dot(toC, rd);
    vec3 off = toC - rd * along;                   // from where the line of sight passes nearest the middle of the ball, to the middle
    float b = length(off);
    if (along > 0.0 && b > 1e-3)
    {
        // The shell seen edge-on. Inside its outline the front can be no wider than the ball; the push is less there by as much, so that it runs smoothly through.
        float wide = max(p.y, p.z * along * span);
        float inner = min(wide, 0.8 * c.w);
        float d = b - c.w;
        float part = d > 0.0 ? 1.0 : inner / wide;
        d /= d > 0.0 ? wide : inner;
        if (abs(d) < 1.0)
        {
            // (pushed further than a part of its own width, the picture would fold over on itself)
            float most = min(p.x, 0.2 * wide / (along * span)) * part * ripple(d);
            // Not what stands in front of the shell, nor (for a moment, as the front passes the camera) what is beside the camera;
            // and of what lies beyond it, only as much as shows through the smoke in front of it.
            most *= smoothstep(along - wide, along + wide, scene) * smoothstep(0.0, wide, along) * through(along);
            vec2 out2 = -vec2(dot(off, _ShockRight.xyz) / _ShockRight.w, dot(off, _ShockUp.xyz) / _ShockUp.w);
            float len = length(out2);
            if (len > 1e-4)
            {
                moved += out2 / len * vec2(_ShockAhead.w, 1.0) * most;
                shade += p.w * most / max(p.x, 1e-5);
            }
        }
    }
    if (g.w > 0.0)
    {
        // The ring along the ground, where the shell meets it: the ground itself seems to give under it.
        float down = -dot(rd, g.xyz), high = -dot(toC, g.xyz);
        if (down > 1e-3 && high > 0.0)
        {
            float far = high / down;               // how far off the line of sight meets the ground
            vec3 h = rd * far - toC;               // from the middle of the ring to there
            float r = length(h);
            float wide = max(p.y, p.z * far * span);
            float inner = min(wide, 0.8 * c.w);
            float d = r - c.w;
            float part = d > 0.0 ? 1.0 : inner / wide;
            d /= d > 0.0 ? wide : inner;
            if (abs(d) < 1.0 && r > 1e-3)
            {
                float metres = min(g.w * far * span, 0.2 * wide) * part * ripple(d);
                // Only where what is seen there really is the ground (or as good as), if that can be told.
                if (_ShockDepth.z > 0.5) metres *= 1.0 - smoothstep(0.04 * far + 0.5, 0.12 * far + 2.0, abs(scene - far));
                metres *= through(far);
                moved += screenOf(rd * far + h / r * metres) - screenOf(rd * far);
                shade += p.w * metres / max(g.w * far * span, 1e-5);
            }
        }
    }
    return moved;
}

// A pattern of lumps, 0 to 1, smooth between whole numbers.
float hash(vec3 p)
{
    p = fract(p * 0.3183099 + 0.1);
    p *= 17.0;
    return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float lumps(vec3 x)
{
    vec3 i = floor(x), f = fract(x);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(hash(i), hash(i + vec3(1.0, 0.0, 0.0)), f.x), mix(hash(i + vec3(0.0, 1.0, 0.0)), hash(i + vec3(1.0, 1.0, 0.0)), f.x), f.y),
               mix(mix(hash(i + vec3(0.0, 0.0, 1.0)), hash(i + vec3(1.0, 0.0, 1.0)), f.x), mix(hash(i + vec3(0.0, 1.0, 1.0)), hash(i + vec3(1.0, 1.0, 1.0)), f.x), f.y), f.z);
}

// The cloud a big blast leaves behind its front in damp air, for a moment (a Wilson cloud). After the squeeze comes air
// thinned below what it was, for about three times as long; air thinned that quickly cools, about 0.8 of a degree for each
// kilopascal; and where that takes it below its dew point the water in it turns to cloud, and back again as the air comes
// back. So a shell of white follows the front out, from one of the blast's sizes behind it to four, thickest where the air is
// thinnest, a third of the way in; until the front has spread so far that it no longer cools the air enough, and the shell
// goes, from the inside out. Close in the front heats the air more than its wake ever cools it: nothing forms there. (The
// thinning: 35/Z kilopascals at most, Z the distance over the size; Kinney and Graham.) Higher up the air may be nearer its
// dew point, or further from it, and the dome is whiter there or less. What lies behind the fire is hidden by it.
// Walked through in eight steps on each side of the shell, each a like part of the way from the shell's outside to its
// inside (or to where the line of sight comes nearest the middle, if that is within the shell): every line of sight then
// asks about the same distances from the middle, however long its way through the shell is, and a thin cloud is found by
// all of them or by none. (Until 2026-11-09 six steps a side, each a like part of the line's length within the shell: where
// the cloud was thinner than a step, lines that met the shell aslant stepped over it, and a nuclear explosion's cloud at
// night stood as a disc before the fire, a dark gap round it and a hard-edged band round that.) Added to `got`, which is
// the cloud before it (colour already multiplied by how much it hides).
void vapour(vec4 c, vec4 v, vec4 g, vec3 rd, float scene, float capUp, float stem, inout vec4 got)
{
    if (v.x <= 0.0 || c.w <= 0.0) return;
    float size = v.x;
    // (no cloud further out than where the thinning still cools the dampest air in reach to its dew point, nor nearer the
    // middle than three of the blast's sizes: see `wet` below)
    // (less the most a damper lump of air is nearer its dew point than the air about it: see `damper` below)
    float least = max(v.y - abs(v.z) * 40.0 * size - 1.5, 0.0);
    float outer = min(c.w - 0.95 * size, min(28.5 / max(least, 0.7), 25.0) * size);
    float inner = max(c.w - 4.0 * size, 3.0 * size);
    if (outer <= inner) return;
    vec3 toC = c.xyz - _ShockEye.xyz;
    float along = dot(toC, rd);
    float b2 = max(dot(toC, toC) - along * along, 0.0);
    if (b2 >= outer * outer) return;
    float half_ = sqrt(outer * outer - b2);
    float t0 = max(along - half_, 0.0), t1 = min(along + half_, scene);
    if (t1 <= t0) return;
    // What lies beyond the fire and its smoke is hidden by them: the far side of the shell, where the line of sight passes
    // through them. They are not in the picture of depths: taken as a ball about the fireball, wider and flatter along the
    // ground (and above it, for a blast on the ground), soft at its edge.
    vec3 offC = toC - rd * along + g.xyz * (g.w > 0.0 ? 0.5 * v.w : 0.0);
    float upOff = dot(offC, g.xyz);
    float smoke = 1.0 - smoothstep(0.5, 1.15, length(vec2(length(offC - g.xyz * upOff) / (1.35 * v.w), upOff / (1.2 * v.w))));
    // (A nuclear explosion's cloud does not stay where it went off: its head climbs on its stem, hundreds of metres within
    // seconds, out of that ball; and the far side of the shell, seen from inside it once it had passed the camera, was drawn
    // over the head and the stem, the owner's "it still has the fog texture over the nuke smoke", 2026-11-11. For the first
    // front, where its head stands `capUp` metres over where it went off: the same ball about the head's middle, and its stem
    // down to the ground, `stem` metres to its side.)
    if (capUp > 0.0)
    {
        vec3 toCap = toC + g.xyz * capUp;
        vec3 offCap = toCap - rd * dot(toCap, rd);
        float upCap = dot(offCap, g.xyz);
        smoke = max(smoke, 1.0 - smoothstep(0.5, 1.15, length(vec2(length(offCap - g.xyz * upCap) / (1.35 * v.w), upCap / (1.2 * v.w)))));
        if (stem > 0.0)
        {
            // (where the line of sight passes nearest the stem's middle line, and how high up it that is)
            float b = dot(rd, g.xyz), open = max(1.0 - b * b, 1e-4);
            float high = (b * along - dot(g.xyz, toC)) / open;
            vec3 across = cross(rd, g.xyz);
            float off = abs(dot(toC, across)) / sqrt(open);
            smoke = max(smoke, (1.0 - smoothstep(0.7, 1.3, off / stem)) * smoothstep(-0.15, 0.05, high / capUp) * (1.0 - smoothstep(0.95, 1.1, high / capUp)));
        }
    }
    // (the hollow inside the shell is passed over: the near side, and the far side)
    float lo = max(inner, sqrt(b2));
    float dr = (outer - lo) / 8.0;
    float toward = max(dot(rd, _ShockSun.xyz), 0.0);
    float shine = 1.0 + _ShockSunLight.w * toward * toward * toward * toward;
    // (The cloud's end: once the front has gone so far that its thinning at its most no longer takes the air on the ground to
    // its dew point, what is left is in the damper lumps alone, and it thins as a whole as it goes, over the next degree or so
    // of the cooling lost. Until 2026-11-09 the last lumps stood as thick as the whole dome had been to the moment they went:
    // white blots with hard edges hanging in a clear sky.)
    float ends = smoothstep(-1.2, 0.6, 28.5 / max(c.w / size - 1.865, 1.0) - max(v.y, 0.0));
    for (int side = 0; side < 2; side++)
    {
        for (int i = 0; i < 8; i++)
        {
            // (from the eye onward: inward on the near side, outward on the far side)
            float ra = lo + dr * (side == 0 ? float(7 - i) : float(i)), rb = ra + dr;
            float sa = sqrt(max(ra * ra - b2, 0.0)), sb = sqrt(max(rb * rb - b2, 0.0));
            float a = max(side == 0 ? along - sb : along + sa, t0), b = min(side == 0 ? along - sa : along + sb, t1);
            float dt = b - a;
            if (dt <= 0.0) continue;
            vec3 p = rd * (0.5 * (a + b)) - toC;
            float r = length(p);
            float behind = (c.w - r) / size;
            float k = (behind - 0.95) / 3.05;
            if (k <= 0.0 || k >= 1.0) continue;
            float z = max(r / size, 1.0);
            float shape = k < 0.3 ? sin(k * 5.236) : cos((k - 0.3) * 2.244);
            float cool = 28.5 / z * shape;
            // (The air is not as damp everywhere: lumps of it, damper and drier, wider than they are deep as the air lies in
            // layers, held where they are as the front sweeps through them, which it shows up as it goes. A damper lump is nearer
            // its dew point, by a degree and a half at the most, and a drier one further from it: where the thinning only just
            // reaches the dew point the cloud is in patches and sheets with clear air between, as the photographs of the nuclear
            // tests in the Pacific show it, rings and broken shells more often than a whole dome; in air near its dew point it
            // is whole. Until 2026-11-09 the lumps had only more drops or fewer, and were as deep as wide: a great blast's cloud,
            // thick enough to hide everything whatever its drops, was a ball as smooth and hard at its edge as a glass bowl.)
            vec3 air = (p + c.xyz * 0.37) / size;
            air += g.xyz * (2.0 * dot(air, g.xyz));
            float la = lumps(air * 0.45), lb = lumps(air * 1.3 + 7.0);
            float damper = 3.0 * (0.6 * la + 0.4 * lb - 0.5);
            float wet = (cool + damper - max(v.y - v.z * dot(p, g.xyz), 0.0)) * smoothstep(3.0, 4.5, z);
            if (wet <= 0.0) continue;
            vec3 n = p / max(r, 1e-3);
            float lumpy = 0.25 + 1.1 * la + 0.45 * lb;
            // How thick: not by how much water the cooling could make (it could make a thundercloud's worth), but by how many
            // drops it can start and how far they grow in the moment it lasts. Drops grow as the square root of the time, so
            // their cross-section with the time, which goes with the blast's size: a micron or so in the tenth of a second a
            // big blast's thinning lasts, a thousand million of them to a cubic metre in country air, hiding about one part in
            // a hundred of the light for each metre. And more drops start the further below its dew point the air is taken,
            // up to a limit. (A blast the size of the one in Beirut in 2020 makes an all but solid dome; a rocket's tanks, a
            // thin bubble, brighter at its rim where the line of sight goes through more of it.)
            float hides = 1.0 - exp(-0.0005 * size * ends * (1.0 - exp(-0.5 * wet)) * lumpy * dt);
            if (dot(p, rd) > 0.0) hides *= 1.0 - smoke;
            // (and hidden by as much of the explosions' smoke as lies in front of it: see through)
            hides *= through(0.5 * (a + b));
            // Lit by the sun more on its sunward side (the cloud is thin: the far side still has some), and by the sky; and by
            // the fire inside it, far more where the fire is seen through it (small drops throw most of the light that meets
            // them on ahead: the shell between the eye and the fire glows with it).
            float facing = 0.62 + 0.38 * dot(n, _ShockSun.xyz);
            float ahead = max(-dot(n, rd), 0.0);
            float fire = v.w * v.w / (r * r + v.w * v.w) * (0.4 + 3.6 * ahead * ahead * ahead * ahead);
            vec3 lit = sqrt(_ShockSunLight.rgb * (facing * shine) + _ShockSky.rgb + _ShockFire.rgb * (4.0 * fire));
            got.rgb += (1.0 - got.a) * hides * lit;
            got.a += (1.0 - got.a) * hides;
        }
    }
}

void main()
{
    vec2 at = vs_TEXCOORD0;
    vec2 uv = at * 0.5 + 0.5;
    vec3 rd = normalize(_ShockAhead.xyz + _ShockRight.xyz * at.x + _ShockUp.xyz * at.y);
    float scene = 1.0e9;
    if (_ShockDepth.z > 0.5)
    {
        float depth = texture(_CameraDepthTexture, uv).x;
        if (abs(depth - _ShockDepth.w) > 1e-5) scene = 1.0 / (_ShockDepth.x * depth + _ShockDepth.y) / max(dot(rd, _ShockAhead.xyz), 1e-3);
    }
    shade = 0.0;
    smokeNear = vec4(0.0);
    smokeRest = vec2(0.0);
    if (_VolFrontOn.x > 0.5 && _ShockSmoke.x > 0.5)
    {
        // (the picture of the smoke in front is half the screen's size each way: see Layers.FrontPass)
        ivec2 most = textureSize(_VolFront, 0) - 1;
        ivec2 half_ = min(ivec2(gl_FragCoord.xy) / 2, most);
        smokeNear = texelFetch(_VolFront, half_, 0);
        smokeRest = texelFetch(_VolFront1, half_, 0).xy;
    }
    vec2 moved = front(_ShockC0, _ShockP0, _ShockG0, rd, scene) + front(_ShockC1, _ShockP1, _ShockG1, rd, scene)
               + front(_ShockC2, _ShockP2, _ShockG2, rd, scene) + front(_ShockC3, _ShockP3, _ShockG3, rd, scene);
    moved += at * (0.5 * (0.3 + 0.35 * dot(at, at)) * _ShockPulse.x);
    float far = length(moved * vec2(1.0 / _ShockAhead.w, 1.0));      // in heights of the screen
    vec4 cloud = vec4(0.0);
    vapour(_ShockC0, _ShockW0, _ShockG0, rd, scene, _ShockFire.w, _ShockSky.w, cloud);
    vapour(_ShockC1, _ShockW1, _ShockG1, rd, scene, 0.0, 0.0, cloud);
    vapour(_ShockC2, _ShockW2, _ShockG2, rd, scene, 0.0, 0.0, cloud);
    vapour(_ShockC3, _ShockW3, _ShockG3, rd, scene, 0.0, 0.0, cloud);
    if (far < 0.0003 && cloud.a < 0.002) discard;
    // (red, green and blue are bent a very little differently, as by glass)
    float r = texture(_VolScene, uv + moved * (1.0 + _ShockPulse.y)).r;
    float g = texture(_VolScene, uv + moved).g;
    float b = texture(_VolScene, uv + moved * (1.0 - _ShockPulse.y)).b;
    float shown = smoothstep(0.0003, 0.002, far);
    // (the cloud over what lies behind it, bent or not)
    SV_Target0 = vec4(cloud.rgb + vec3(r, g, b) * (1.0 + shade) * shown * (1.0 - cloud.a), cloud.a + shown * (1.0 - cloud.a));
}
#endif
