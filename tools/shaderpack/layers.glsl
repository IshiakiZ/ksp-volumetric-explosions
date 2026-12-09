#ifdef VERTEX
#version 150
uniform vec4 _VolSheet;      // the part of the screen any patch's smoke can be on, as the camera's projection gives it (-1 to 1): x0, y0, x1, y1 (x1 not beyond x0: nothing for this camera)
in vec3 in_POSITION0;
out vec2 vs_TEXCOORD0;       // where on the screen, 0 to 1 each way, as a weather mod's pictures of the screen are laid out (see the clouds below)
void main()
{
    // (a sheet over that part of the screen: its corners are 0 and 1 each way)
    vs_TEXCOORD0 = vec2(0.0);
    if (_VolSheet.z <= _VolSheet.x) { gl_Position = vec4(2.0, 2.0, 2.0, 1.0); return; }
    vec2 at = mix(_VolSheet.xy, _VolSheet.zw, in_POSITION0.xy);
    gl_Position = vec4(at, 0.0, 1.0);
    vs_TEXCOORD0 = at * 0.5 + 0.5;
}
#endif
#ifdef FRAGMENT
#version 150
#extension GL_ARB_explicit_attrib_location : require
// Every patch of air's smoke on the screen at once, each part of it in front of or behind the others as it really lies.
//
// Each patch is walked by itself (see volume.glsl), into a picture of its own: the smoke patches that stay where they
// are each into a slot of one big picture (the atlas), at half the screen's size each way; those that go along with
// ships (their engines' flames and young smoke) all into one picture at the screen's full size. With the colour and how
// much it hides, each walk keeps how far along the ray, on the whole, what it hides lies (the depth of each step
// weighed by how much that step added to what is hidden) and how widely that is spread.
//
// Patches overlap. A crash leaves the cloud of the blast, the dust of the slide, the smoke of a leak, of burning
// pieces, of a tank that went up later, each in a patch of its own, and their boxes lie in and through one another.
// Each patch used to be put on the screen whole, one over another in the order the game sorts see-through things in
// (by how far the middle of each box is from the camera, and the ships' patches after all the rest): so the pale smoke
// of a small patch half inside the black cloud of a big one, its middle nearer the camera than the big box's, was
// drawn over that cloud even where it lay behind it.
//
// Here, for each pixel, each patch's smoke is dimmed by every other patch's as much as that other hides in front of it,
// going by where along this pixel's ray each one's smoke lies (see the end). Smoke wholly behind another is hidden by
// it as much as the other hides; smoke mixed through the same stretch of air as another shows as far as each lets the
// other through. So there is no order to get wrong, and no edge where one changes.
uniform vec4 _ZBufferParams;
uniform vec4 _VolCamera;     // x: 1 if the camera drawing this has a depth picture of the scene, w: what the depths kept with the smoke were multiplied by (for this camera)
uniform vec4 _VolLayers;     // x: how many patches were drawn into the atlas for this camera, y: 1 if the ships' patches were drawn into the full-sized picture (2: into it at half size each way, as a slot is), z: slots to a row of the atlas, w: 1 if a slot is half the screen's size each way (0: the screen's size)
uniform vec4 _VolSlots;      // xy: the size of a slot, in pixels; z: (testing) 1 lays the patches over one another in the order they were drawn, as the game used to (no sorting by depth); 2 shows each patch in a colour of its own; 3 the same laid in the old order; 4 the nearest two patches' depths and spreads as colours; 5 sorted and laid over one another as until 2026-10-10; w: 1 for the picture of the smoke in front (see the start of main), at half the screen's size
uniform vec4 _VolHoleA;      // (since 2026-10-26) up to three burning patches whose flames were walked whole into the ships' picture (Layers.ForCamera): each one's
uniform vec4 _VolHoleB;      // rectangle of the screen, in pixels from its bottom left corner (x0, y0, x1, y1); within it the patch's slot is passed over, its
uniform vec4 _VolHoleC;      // walk whole standing for it there
uniform vec4 _VolHoleSlots;  // xyz: which slot of the atlas each of those is (less than nought: none), w: 1 if there are any
uniform vec4 _VolEnlarge;    // (testing, Settings.TestEnlarge) x: 1 a half-sized slot enlarged keenly as from 2026-11-16 to 2026-11-22 (against the middle of its four, the depths reckoned from what it then hides); 2 that keenness, the depths reckoned from the plain blend; 0: as since (see main)
uniform sampler2D _VolAtlas;      // the patches' smoke, each in its slot: its colour times how much it hides, and how much it hides
uniform sampler2D _VolAtlasDepth; // r: how far along the ray what it hides lies, on the whole, g: how widely that is spread along it, each times how much it hides (and times _VolCamera.w)
uniform sampler2D _VolFull;       // the same, at the screen's full size, for the ships' patches
uniform sampler2D _VolFullDepth;
uniform sampler2D _CameraDepthTexture;
uniform vec4 _WeatherClouds;           // x: 1 if a weather mod's clouds were laid on before the smoke in this camera's drawing (Natural Weather 0.4 and on)
uniform sampler2D _WeatherCloudsPic;   // those clouds: their light, and how much shows through them
uniform sampler2D _WeatherCloudsDist;  // and how far off along the ray each is, on the whole, in kilometres
uniform vec4 _VolAir;                  // the air between the camera and far smoke: rgb the light it scatters towards the camera where it hides all (the sky's, as light); w how much of what is behind it a metre of it hides (0: none: no air, or "far_haze = false")
uniform vec4 _VolHisClouds;            // x: 1 if Blackrack's volumetric clouds (EVE) are installed and their pictures below are to be read; y: 1 to read them the other way up
uniform sampler2D scattererReconstructedCloud;   // his clouds as he lays them on this camera's picture (his own name for it): their light, and in a how much shows through them
uniform sampler2D historyDistance;               // and how far off along the ray they lie, in hundreds of metres (his own name; less than nought: none)
in vec2 vs_TEXCOORD0;
layout(location = 0) out vec4 SV_Target0;
layout(location = 1) out vec4 SV_Target1;   // (only for the picture of the smoke in front: see the start of main)

// How far ahead the ray of one of a half-sized slot's pixels stopped (see volume.glsl: the nearest or the farthest of the
// four things behind it, turn and turn about).
float stopped(ivec2 cell, ivec2 most)
{
    vec4 four = vec4(texelFetch(_CameraDepthTexture, min(2 * cell, most), 0).x, texelFetch(_CameraDepthTexture, min(2 * cell + ivec2(1, 0), most), 0).x,
                     texelFetch(_CameraDepthTexture, min(2 * cell + ivec2(0, 1), most), 0).x, texelFetch(_CameraDepthTexture, min(2 * cell + ivec2(1, 1), most), 0).x);
    four = 1.0 / (_ZBufferParams.z * four + _ZBufferParams.w);
    return ((cell.x + cell.y) & 1) == 0 ? min(min(four.x, four.y), min(four.z, four.w)) : max(max(four.x, four.y), max(four.z, four.w));
}

// The four pixels of a half-sized slot round this one, by nearness, made to favour those that stopped where this pixel's own
// surface is. Enlarged plainly, a half-sized picture would smear over the outline of anything standing in the smoke: the slot's
// pixels beside a rocket stopped at the rocket or went on past it. (Allowing for a surface that slopes away from the camera: see
// enlarge.glsl, which did this for one patch at a time.) The same for every patch, and for the ships' picture at half size.
vec4 weighFour(vec4 share, ivec2 pixel, ivec2 c00, ivec2 c10, ivec2 c01, ivec2 c11)
{
    ivec2 most = textureSize(_CameraDepthTexture, 0) - 1;
    float here = 1.0 / (_ZBufferParams.z * texelFetch(_CameraDepthTexture, min(pixel, most), 0).x + _ZBufferParams.w);
    vec4 apart = vec4(stopped(c00, most), stopped(c10, most), stopped(c01, most), stopped(c11, most)) - here;
    vec4 beside = vec4(texelFetch(_CameraDepthTexture, clamp(pixel - ivec2(1, 0), ivec2(0), most), 0).x, texelFetch(_CameraDepthTexture, clamp(pixel + ivec2(1, 0), ivec2(0), most), 0).x,
                      texelFetch(_CameraDepthTexture, clamp(pixel - ivec2(0, 1), ivec2(0), most), 0).x, texelFetch(_CameraDepthTexture, clamp(pixel + ivec2(0, 1), ivec2(0), most), 0).x);
    beside = abs(1.0 / (_ZBufferParams.z * beside + _ZBufferParams.w) - here);
    float slopes = min(beside.x, beside.y) + min(beside.z, beside.w);
    float slack = 0.01 * here + 0.01 + 3.0 * slopes;
    share /= apart * apart + slack * slack;
    return share / (share.x + share.y + share.z + share.w);
}

// (testing: a colour for each patch)
vec3 hue(int n)
{
    float h = fract(float(n) * 0.618034 + 0.1) * 6.0;
    return clamp(vec3(abs(h - 3.0) - 1.0, 2.0 - abs(h - 2.0), 2.0 - abs(h - 4.0)), 0.0, 1.0);
}

// How thick (in the sense of how much it hides) smoke that hides so much is, over how much it hides: 1 for the faintest.
float thickness(float hidden)
{
    float a = min(hidden, 0.999);
    return a > 1e-4 ? -log(1.0 - a) / a : 1.0;
}

void main()
{
    ivec2 pixel = ivec2(gl_FragCoord.xy);
    int inAtlas = int(_VolLayers.x + 0.5), perRow = max(int(_VolLayers.z + 0.5), 1);
    bool small = _VolLayers.w > 0.5;
    ivec2 slot = ivec2(_VolSlots.xy + 0.5), last = slot - 1;
    float scale = max(_VolCamera.w, 1e-6);
    int test = int(_VolSlots.z + 0.5);

    // ---- The picture of the smoke in front, at half the screen's size, for what is drawn as sprites after this (sprite.glsl):
    // how much of the smoke lies in front of any depth along each pixel's ray. The nearest patch kept by itself, how much it
    // hides, where along the ray its smoke lies on the whole and how widely (times _VolCamera.w, as the walks keep them); the
    // rest together, as one smoke: how much they hide between them, and where their smoke lies and how widely, by the sums of
    // each one's (a depth and its square, weighed by how much each hides). A sprite then takes off its light as much of each
    // of the two as lies in front of it, by the same bell curve as between two patches (the end of main). Each half-sized
    // pixel takes a slot's own pixel there (a slot the screen's size, or the ships' picture at it: the four under it, as
    // much as they hide on the whole). Until 2026-10-28 everything drawn as sprites was put over the smoke or under it whole,
    // by the queue it was drawn in: a fire's flash or a puff behind a cloud showed through it.
    if (_VolSlots.w > 0.75)
    {
        float a0 = 0.0, d0 = 0.0, w0 = 0.0, sumA = 0.0, sumD = 0.0, sumD2 = 0.0, through = 1.0;
        int found = 0;
        ivec2 full = 2 * pixel;
        for (int i = 0; i < 16; i++)
        {
            bool ships = i == 15;
            if (!ships && i >= inAtlas) continue;
            if (ships && _VolLayers.y < 0.5) continue;
            // (a burning patch, within the rectangle its flames were walked whole in: as below)
            if (!ships && _VolHoleSlots.w > 0.5)
            {
                vec2 p = vec2(full) + 1.0;
                float k = float(i);
                vec4 r = abs(k - _VolHoleSlots.x) < 0.5 ? _VolHoleA : abs(k - _VolHoleSlots.y) < 0.5 ? _VolHoleB : abs(k - _VolHoleSlots.z) < 0.5 ? _VolHoleC : vec4(0.0);
                if (p.x >= r.x && p.x < r.z && p.y >= r.y && p.y < r.w) continue;
            }
            vec4 smoke;
            vec2 deep;
            bool halved = ships ? _VolLayers.y > 1.5 : small;
            ivec2 origin = ships ? ivec2(0) : ivec2(i - (i / perRow) * perRow, i / perRow) * slot;
            ivec2 most = ships ? textureSize(_VolFull, 0) - 1 : last;
            if (halved)
            {
                ivec2 at0 = origin + min(pixel, most);
                smoke = ships ? texelFetch(_VolFull, at0, 0) : texelFetch(_VolAtlas, at0, 0);
                deep = ships ? texelFetch(_VolFullDepth, at0, 0).rg : texelFetch(_VolAtlasDepth, at0, 0).rg;
            }
            else
            {
                smoke = vec4(0.0);
                deep = vec2(0.0);
                for (int q = 0; q < 4; q++)
                {
                    ivec2 at4 = origin + min(full + ivec2(q & 1, q >> 1), most);
                    smoke += ships ? texelFetch(_VolFull, at4, 0) : texelFetch(_VolAtlas, at4, 0);
                    deep += ships ? texelFetch(_VolFullDepth, at4, 0).rg : texelFetch(_VolAtlasDepth, at4, 0).rg;
                }
                smoke *= 0.25;
                deep *= 0.25;
            }
            float a = clamp(smoke.a, 0.0, 1.0);
            if (a <= 0.002) continue;
            float d = deep.x / a, w = deep.y / a;      // (kept times _VolCamera.w, as the walks keep them)
            // (the nearest kept by itself; one nearer puts the one kept so far among the rest)
            if (found == 0 || d < d0)
            {
                if (found > 0) { sumA += a0; sumD += a0 * d0; sumD2 += a0 * (d0 * d0 + w0 * w0); through *= 1.0 - a0; }
                a0 = a; d0 = d; w0 = w;
            }
            else { sumA += a; sumD += a * d; sumD2 += a * (d * d + w * w); through *= 1.0 - a; }
            found++;
        }
        if (found == 0) discard;
        float D = sumA > 1e-4 ? sumD / sumA : 0.0;
        float W = sumA > 1e-4 ? sqrt(max(sumD2 / sumA - D * D, 0.0)) : 0.0;
        SV_Target0 = vec4(a0, d0, w0, 1.0 - through);
        SV_Target1 = vec4(D, W, 0.0, 0.0);
        return;
    }

    vec4 colours[16];
    float depths[16], spreads[16];
    int kinds[16];
    int n = 0;

    // The four pixels of a half-sized slot round this one, and how much each counts for by nearness alone. (A slot the
    // screen's size: this pixel's own.)
    vec2 at = small ? (vec2(pixel) + 0.5) * 0.5 - 0.5 : vec2(pixel);
    ivec2 base = ivec2(floor(at));
    vec2 f = small ? at - vec2(base) : vec2(0.0);
    ivec2 c00 = clamp(base, ivec2(0), last), c10 = clamp(base + ivec2(1, 0), ivec2(0), last), c01 = clamp(base + ivec2(0, 1), ivec2(0), last), c11 = clamp(base + ivec2(1, 1), ivec2(0), last);
    vec4 share = vec4((1.0 - f.x) * (1.0 - f.y), f.x * (1.0 - f.y), (1.0 - f.x) * f.y, f.x * f.y);
    bool weighed = !small || _VolCamera.x < 0.5;
    for (int i = 0; i < 15; i++)
    {
        if (i >= inAtlas) break;
        // (a burning patch, within the rectangle its flames were walked whole in: that walk is all of it there. Its walk at half size
        // goes a couple of its pixels into the rectangle, so that just outside it the four pixels enlarged are all there, and the
        // two meet with neither a gap nor anything counted twice: left out of the rectangle exactly, as at first, a thin line showed
        // round it where the enlarged smoke took in the empty pixels inside)
        if (_VolHoleSlots.w > 0.5)
        {
            vec2 p = vec2(pixel) + 0.5;
            float k = float(i);
            vec4 r = abs(k - _VolHoleSlots.x) < 0.5 ? _VolHoleA : abs(k - _VolHoleSlots.y) < 0.5 ? _VolHoleB : abs(k - _VolHoleSlots.z) < 0.5 ? _VolHoleC : vec4(0.0);
            if (p.x >= r.x && p.x < r.z && p.y >= r.y && p.y < r.w) continue;
        }
        ivec2 origin = ivec2(i - (i / perRow) * perRow, i / perRow) * slot;
        vec4 s00 = texelFetch(_VolAtlas, origin + c00, 0), s10 = texelFetch(_VolAtlas, origin + c10, 0), s01 = texelFetch(_VolAtlas, origin + c01, 0), s11 = texelFetch(_VolAtlas, origin + c11, 0);
        // (most of the screen has none of this patch's smoke on it, and is passed over at once)
        if (s00 == vec4(0.0) && s10 == vec4(0.0) && s01 == vec4(0.0) && s11 == vec4(0.0)) continue;
        // (worked out once, for every patch: see weighFour)
        if (!weighed) { weighed = true; share = weighFour(share, pixel, c00, c10, c01, c11); }
        vec4 smoke = s00 * share.x + s10 * share.y + s01 * share.z + s11 * share.w;
        if (smoke.a <= 0.0005 && smoke.r + smoke.g + smoke.b <= 0.0005) continue;
        // (How much the plain blend hides: where along the ray this patch's smoke lies is reckoned from it below, never from what
        // the keenness makes of it. The depths kept with the slot are blended by the same shares, so the two belong together;
        // set against what the keenness made, as from 2026-11-16 to 2026-11-22, a pixel on the thin side of a billow's edge,
        // made thinner, was put several times further off, and one on its thick side, made thicker, a quarter nearer: and where
        // two patches lie through each other (a crash's black cloud, its fire, the dust of its slide) each was drawn in front of
        // the other or behind it along every one of its billows' outlines, in thin light and dark lines like a map's contours
        // (the crash along the runway of 2026-11-22, TODO.md 11:3x-19:2x item 8).)
        float blendHides = smoke.a;
        int way = int(_VolEnlarge.x + 0.5);
        // (Enlarged keenly, since 2026-11-16: a blend of the four pixels round a place is the softest way there is to enlarge a
        // picture, and a busy scene's smoke is all walked at half size: its billows' edges, a pixel or two wide in the slot, came
        // out twice as wide and soft on the screen. So what the blend has more than its surroundings have is made more so, and
        // never beyond the four themselves, so that no edge gets a halo. _VolSlots.w: how much.
        // Since 2026-11-22 its surroundings are as much a blend about this very pixel as the blend itself is: each of the four's
        // own neighbourhood (it and the four that touch it), blended by the same shares. Until then they were the slot's twelve
        // pixels about the middle of the four, the same for the screen's four pixels there: so on any slope each pixel's
        // difference from them was mostly the slope itself, which the keenness carried on past the next pixel and back, and the
        // two pixels the screen has for each of the slot's stood in the wrong order, a hatching two pixels apart over all smoke
        // that shades off, the walk's dither the more so (_VolEnlarge.x 1 and 2: as until then).)
        if (small && _VolSlots.w > 0.001)
        {
            vec4 r0 = texelFetch(_VolAtlas, origin + clamp(base + ivec2(0, -1), ivec2(0), last), 0), r1 = texelFetch(_VolAtlas, origin + clamp(base + ivec2(1, -1), ivec2(0), last), 0);
            vec4 r2 = texelFetch(_VolAtlas, origin + clamp(base + ivec2(-1, 0), ivec2(0), last), 0), r3 = texelFetch(_VolAtlas, origin + clamp(base + ivec2(2, 0), ivec2(0), last), 0);
            vec4 r4 = texelFetch(_VolAtlas, origin + clamp(base + ivec2(-1, 1), ivec2(0), last), 0), r5 = texelFetch(_VolAtlas, origin + clamp(base + ivec2(2, 1), ivec2(0), last), 0);
            vec4 r6 = texelFetch(_VolAtlas, origin + clamp(base + ivec2(0, 2), ivec2(0), last), 0), r7 = texelFetch(_VolAtlas, origin + clamp(base + ivec2(1, 2), ivec2(0), last), 0);
            vec4 lo = min(min(s00, s10), min(s01, s11)), hi = max(max(s00, s10), max(s01, s11));
            if (way == 1 || way == 2)
            {
                vec4 round_ = (r0 + r1 + r2 + r3 + r4 + r5 + r6 + r7 + s00 + s10 + s01 + s11) / 12.0;
                smoke = clamp(smoke + (smoke - round_) * (4.0 * _VolSlots.w), lo, hi);
            }
            else
            {
                vec4 about = (s00 + r2 + s10 + r0 + s01) * share.x + (s10 + s00 + r3 + r1 + s11) * share.y
                           + (s01 + r4 + s11 + s00 + r6) * share.z + (s11 + s01 + r5 + s10 + r7) * share.w;
                smoke = clamp(smoke + (smoke - 0.2 * about) * (5.0 * _VolSlots.w), lo, hi);
            }
        }
        vec2 deep = texelFetch(_VolAtlasDepth, origin + c00, 0).rg * share.x + texelFetch(_VolAtlasDepth, origin + c10, 0).rg * share.y
                  + texelFetch(_VolAtlasDepth, origin + c01, 0).rg * share.z + texelFetch(_VolAtlasDepth, origin + c11, 0).rg * share.w;
        colours[n] = smoke;
        float reckoned = way == 1 ? smoke.a : blendHides;
        depths[n] = deep.x / (max(reckoned, 1e-4) * scale);
        spreads[n] = deep.y / (max(reckoned, 1e-4) * scale);
        kinds[n] = i;
        n++;
    }
    if (_VolLayers.y > 0.5)
    {
        vec4 smoke;
        vec2 deep = vec2(0.0);
        // (the ships' picture at half size, where their boxes cover much of the screen: read as a slot is (Layers.ShipsHalf))
        bool halfShips = _VolLayers.y > 1.5;
        if (!halfShips) smoke = texelFetch(_VolFull, pixel, 0);
        else
        {
            vec4 s00 = texelFetch(_VolFull, c00, 0), s10 = texelFetch(_VolFull, c10, 0), s01 = texelFetch(_VolFull, c01, 0), s11 = texelFetch(_VolFull, c11, 0);
            if (!weighed) { weighed = true; share = weighFour(share, pixel, c00, c10, c01, c11); }
            smoke = s00 * share.x + s10 * share.y + s01 * share.z + s11 * share.w;
            deep = texelFetch(_VolFullDepth, c00, 0).rg * share.x + texelFetch(_VolFullDepth, c10, 0).rg * share.y
                 + texelFetch(_VolFullDepth, c01, 0).rg * share.z + texelFetch(_VolFullDepth, c11, 0).rg * share.w;
        }
        if (smoke.a > 0.0005 || smoke.r + smoke.g + smoke.b > 0.0005)
        {
            if (!halfShips) deep = texelFetch(_VolFullDepth, pixel, 0).rg;
            colours[n] = smoke;
            depths[n] = deep.x / (max(smoke.a, 1e-4) * scale);
            spreads[n] = deep.y / (max(smoke.a, 1e-4) * scale);
            kinds[n] = 15;
            n++;
        }
    }
    if (n == 0) discard;

    // Clouds laid on before the smoke. Natural Weather lays its clouds on in their turn among the see-through things, after
    // the sky and before this, so that smoke in front of a cloud is drawn over it (until its 0.4.0 the clouds were laid on
    // after everything, over smoke however near). Smoke that lies behind a cloud is then dimmed here by the cloud in front of
    // it: its light and how much it hides alike, since what it would hide is the cloud itself, already in the picture. How
    // much of a patch's smoke lies behind the cloud goes by where along the ray each lies, as between two patches below
    // (a cloud is taken as spread over a sixth of its distance, sixty metres at the least). Exact where either is thin or
    // either is wholly in front.
    if (_WeatherClouds.x > 0.5)
    {
        // (read where the screen's point is as the sheet is laid, not by the pixel's row: the weather draws its pictures the
        // same way, so the two agree on any system, whichever way up a system counts its rows)
        vec2 onScreen = vs_TEXCOORD0;
        float cover = clamp(1.0 - textureLod(_WeatherCloudsPic, onScreen, 0.0).a, 0.0, 1.0);
        float cloudAt = textureLod(_WeatherCloudsDist, onScreen, 0.0).r * 1000.0;
        if (cover > 0.002 && cloudAt > 0.0)
        {
            float cloudSpread = max(cloudAt / 6.0, 60.0);
            for (int i = 0; i < n; i++)
            {
                float wide = sqrt(spreads[i] * spreads[i] + cloudSpread * cloudSpread);
                float behind = 1.0 / (1.0 + exp(-clamp(1.702 * (depths[i] - cloudAt) / wide, -30.0, 30.0)));
                colours[i] *= 1.0 - cover * behind;
            }
        }
    }

    // The air between (2026-11-16). Smoke kilometres off is seen through kilometres of air, which hides a share of it and
    // puts its own pale light in its place, as it does with the hills behind: the further, the paler and bluer. Without it
    // a nuclear explosion's cloud 12 km off stood as dark and sharp as one at arm's length, pasted onto a hazy landscape (the
    // films of 2026-11-16, br-first). Nothing within 300 m, where it could not be told, and the smoke hides what it hid.
    if (_VolAir.w > 0.0)
        for (int i = 0; i < n; i++)
        {
            float kept = exp(-_VolAir.w * max(depths[i] - 300.0, 0.0));
            colours[i].rgb = mix(colours[i].a * _VolAir.rgb, colours[i].rgb, kept);
        }

    // Blackrack's volumetric clouds, the same way (2026-11-16). He lays his clouds on just before the see-through things,
    // so smoke in front of them is right already; smoke behind them was drawn over them whole: a nuclear explosion's cloud
    // 12 km off stood dark and sharp in front of the low cloud and haze that veiled the ground it stood on (the owner: "the
    // nuke's smoke showing behind clouds"). His renderer leaves two pictures set for every shader as it lays the clouds on:
    // their light with how much shows through, and how far off they lie. Read here as the weather's are above.
    if (_VolHisClouds.x > 0.5)
    {
        vec2 onScreen = vec2(vs_TEXCOORD0.x, _VolHisClouds.y > 0.5 ? 1.0 - vs_TEXCOORD0.y : vs_TEXCOORD0.y);
        float cover = clamp(1.0 - textureLod(scattererReconstructedCloud, onScreen, 0.0).a, 0.0, 1.0);
        float cloudAt = textureLod(historyDistance, onScreen, 0.0).r * 100.0;
        if (cover > 0.002 && cloudAt > 0.0)
        {
            float cloudSpread = max(cloudAt / 6.0, 60.0);
            for (int i = 0; i < n; i++)
            {
                float wide = sqrt(spreads[i] * spreads[i] + cloudSpread * cloudSpread);
                float behind = 1.0 / (1.0 + exp(-clamp(1.702 * (depths[i] - cloudAt) / wide, -30.0, 30.0)));
                colours[i] *= 1.0 - cover * behind;
            }
        }
    }

    if (test == 2 || test == 3)
        for (int i = 0; i < n; i++) colours[i].rgb = colours[i].a * (kinds[i] == 15 ? vec3(1.0) : hue(kinds[i]));

    // Nearest first (for the test views: the picture itself needs no order). (Insertion: there are seldom more than two or three here.)
    if (test != 1 && test != 3)
        for (int i = 1; i < n; i++)
        {
            vec4 c = colours[i];
            float d = depths[i], w = spreads[i];
            int k = kinds[i];
            int j = i - 1;
            while (j >= 0 && depths[j] > d)
            {
                colours[j + 1] = colours[j]; depths[j + 1] = depths[j]; spreads[j + 1] = spreads[j]; kinds[j + 1] = kinds[j];
                j--;
            }
            colours[j + 1] = c; depths[j + 1] = d; spreads[j + 1] = w; kinds[j + 1] = k;
        }
    else
        // (testing: the order they were drawn in, which is the farthest box first, as the game sorts them, and the ships'
        // patches last of all; reversed here, to be laid nearest first like the rest)
        for (int i = 0; i < n / 2; i++)
        {
            vec4 c = colours[i]; float d = depths[i], w = spreads[i]; int k = kinds[i];
            colours[i] = colours[n - 1 - i]; depths[i] = depths[n - 1 - i]; spreads[i] = spreads[n - 1 - i]; kinds[i] = kinds[n - 1 - i];
            colours[n - 1 - i] = c; depths[n - 1 - i] = d; spreads[n - 1 - i] = w; kinds[n - 1 - i] = k;
        }

    // (testing: how far behind the nearest patch's smoke the next lies, red, 0 to 10 metres; how widely the nearest is spread along
    // the ray, green, and the next, blue, 0 to 5 metres; how much the nearest hides, as the picture's own alpha)
    if (test == 4)
    {
        SV_Target0 = n > 1 ? vec4(clamp((depths[1] - depths[0]) * 0.1, 0.0, 1.0), clamp(spreads[0] * 0.2, 0.0, 1.0), clamp(spreads[1] * 0.2, 0.0, 1.0), 1.0)
                           : vec4(0.0, clamp(spreads[0] * 0.2, 0.0, 1.0), 0.0, 1.0);
        return;
    }

    if (test == 1 || test == 3)
    {
        // (testing: each laid over the next in the order they were drawn, as the game used to)
        vec4 laid = colours[n - 1];
        for (int i = n - 2; i >= 0; i--) laid = colours[i] + laid * (1.0 - colours[i].a);
        SV_Target0 = vec4(max(laid.rgb, vec3(0.0)), clamp(laid.a, 0.0, 1.0));
        return;
    }
    if (test == 5)
    {
        // (testing: as it was until 2026-10-10: from the farthest to the nearest, each over what is behind it, or mixed with it as
        // two smokes in one stretch of air where their depths are closer than their spreads together)
        vec4 result = colours[n - 1];
        float behind = depths[n - 1], behindSpread = spreads[n - 1];
        for (int i = n - 2; i >= 0; i--)
        {
            vec4 c = colours[i];
            float d = depths[i];
            vec4 over = c + result * (1.0 - c.a);
            float soft = max(spreads[i] + behindSpread, 0.6 + 0.006 * d);
            float apart = smoothstep(0.0, soft, behind - d);
            if (apart < 1.0)
            {
                float ta = thickness(c.a) * c.a, tb = thickness(result.a) * result.a, both = ta + tb;
                vec3 mixed = both > 1e-4 ? (c.rgb * thickness(c.a) + result.rgb * thickness(result.a)) * (over.a / both) : c.rgb + result.rgb;
                over.rgb = mix(mixed, over.rgb, apart);
            }
            result = over;
            behind = d;
            behindSpread = spreads[i];
        }
        SV_Target0 = vec4(max(result.rgb, vec3(0.0)), clamp(result.a, 0.0, 1.0));
        return;
    }

    // How much of each patch's smoke shows through the others. As a walk goes along the ray, what it has hidden so far is just
    // how much its smoke hides of anything at that depth: so how far it has hidden at each depth, which the walk kept as its
    // smoke's depth on the whole and how widely that is spread (taken as a bell curve about the one, as wide as the other),
    // says how much of the smoke of any other patch at any depth it hides. The light of each patch is dimmed by every other
    // as much as the other hides in front of it: wholly by one that lies wholly in front, not at all by one wholly behind,
    // and by half as much as it hides where the two are mixed through the same stretch of air. (The patches are separate
    // smokes, so what they let through together is what each lets through, in any order: exact, but for taking each one's
    // smoke as a bell curve along the ray.) There is no edge anywhere where an order changes, and nothing to put in order:
    // pale smoke a little inside a thick black cloud is dimmed by as much of the cloud as lies in front of it. (Until
    // 2026-10-10 they were put in order by depth and laid one over another, mixed only where their depths were close: pale
    // smoke a little in front of the cloud's depth on the whole was laid over it, more or less whole, in spots.)
    vec3 light = vec3(0.0);
    float through = 1.0;
    for (int i = 0; i < n; i++)
    {
        through *= 1.0 - colours[i].a;
        float seen = 1.0;
        for (int j = 0; j < n; j++)
        {
            if (j == i) continue;
            // (never sharper than a few tenths of a metre, more further off, where a pixel is wider and depths are kept less finely)
            float least = 0.3 + 0.002 * (depths[i] + depths[j]);
            float wide = sqrt(spreads[i] * spreads[i] + spreads[j] * spreads[j] + least * least);
            float ahead = clamp(1.702 * (depths[i] - depths[j]) / wide, -30.0, 30.0);
            seen *= 1.0 - colours[j].a / (1.0 + exp(-ahead));      // (the share of the other's smoke in front of this one's, a bell curve's sum)
        }
        light += colours[i].rgb * seen;
    }
    SV_Target0 = vec4(max(light, vec3(0.0)), clamp(1.0 - through, 0.0, 1.0));
}
#endif
