// (p226, 2026-12-18, Tune.EarthDots) An explosive's earth (p225's parcels, sprayparts.comp) drawn as its clods and the powder
// they still carry, into two pictures of their own that underlay.comp lays with the smoke's: those nearer the camera than the
// crater over it, the rest under it (what the smoke lets through of them is seen). Until now its earth was seen only as the
// air cells' share of it, cells of 2 m and more: a finger of earth a metre or two thick a soft smear a cell or three wide
// (sessions 511 to 513), where the photographs' 15 to 30 spikes are thin and sharp. Each parcel a round dot drawn out along
// its way across the picture by the camera's shutter (uDots.w s: a fast clod a streak), stopping light as its clods' faces
// (uDotsK.x times 1.5 m / (rho d)) and the powder it still carries (uDots.y m2 a kg) do: a cloud of fine clods or of powder
// spread over its share of the room the earth flies in (uDots.x times its way's share of the half sphere's angle, from the
// crater), a few big clods (uDotsL.x and fewer) one dark lump as large as their faces, and none under uDots.z pixels round
// (the same cover spread over the larger dot). Not drawn behind the host's surfaces. Added up in optical depth (each pixel
// its light times its depth, and its depth: no order to draw in), what a pixel lets through e^-(the sum).
// (p226b) Lit as the smoke round it is. Its powder as the air's dust (view.comp): of what it stops, the dust's albedo
// (uDotsL.z) scattered, the sun's light by the smoke's phase function (uPhase, and its forward peak's share uPhaseB as
// view.comp splits it: the peak dimmed by the true optical depth to the sun, the rest by the delta-scaled), and the sky's
// and the ground's all round; its clods as dull lumps (uDotsL.y) on their side toward the sun. The sun reaches it through
// its home window's sun depth (Lighting.Lv, read where it is), which with the dots counts the parcels' own cover (lvsum.comp,
// uSprayL): a dense spike shades its own far side and the ground under it, as the smoke does. Session 514 lit its powder
// as a dull lump's face (albedo 0.3, the sun on the side toward it): the fan of dots came out dark grey gravel against
// the light dust they turned into.
// (p226c) And the light scattered over and over, the sky's, the ground's and the fire's, as the scattered light's solve
// has it where the dot is (Lighting.PS: the light at the smoke's faces, phi; the solve counts the parcels' cover too,
// difsetup.comp), its powder sending (1 - g) times the dust's albedo of phi / 4 pi a unit of optical depth where its cell
// is thin to the light and (1 - g) albedo / (1 - g albedo) where it is thick, as view.comp's dust does in either limit (its
// sun's broad lobe likewise, 1 / (1 - f albedo) where thick), and its clods the sky and the ground by their faces' ways
// scaled by that light over the open sky's. Session 515 had the sky's alone: the dense spikes came out flat blue-grey
// cut-outs, darker than the dust they became, and the earth by the crater dark in front of the fireball's glow.
// (p226d) But a clod is a lump, not a mote: one between the camera and the fire shows the camera its side away from the
// fire. So a clod drawn in front of the crater takes that light only as shade (no more than the open sky's), and one
// behind it faces the fire and takes it whole. Session 517 lit them all from every side alike: the clods falling back
// through the fire at 0.8 to 1.2 s came out a spray of glowing embers over it, where the photographs show black lumps.
// (p230, Tune.SeaDots) And a blast at sea's drops (uDotsL.w 1): each parcel its drops' faces (uDotsK.x of them stopping light,
// uDotsK.y the water's density), no powder, and all its light scattered as the air's water scatters it (the light it stops
// sent on by the smoke's phase function, white, the water's albedo uDotsL.z): session 513's soft white column, where
// photographs of mines going off in shallow water show a crown of thin white jets with sharp ragged tips.
// (p230b) Session 523's sea drops came out dark grey-brown confetti, at 35 to 50% of the light of the column they stood
// for: each dot's light the drops' own single scattering (the phase function of drops lights little to the side), and all
// the dots along a ray added up in no order, so the shaded ones deep in the column counted as much as the sunlit ones in
// front. So (uDotsS.y) a thick parcel scatters its light over and over inside itself: the share e^-(tau (1 - g)) of it
// lit as its drops are, the rest as a white matte lump's face (uDotsL.y the sea's lumps' albedo), as a cloud's edge is;
// (uDotsS.x) a parcel of a jet's water drawn out along its way, its drops spread along the jet as it flies (its dot's area
// kept); and (uDotsO.x) the dots hide those behind them: a pass before (uDotsO.y 0) adds each pixel's optical depth into
// four bins of depth (two in front of the crater, two behind, uDotsO.w m deep each), and each dot is then let through by
// those in front of it (its own bin's share by where in it it lies, itself not counted): its light times 1 - e^-t times
// that, added up, underlay.comp told so (uLay.x).
// Written for Direct3D 11 by hand as spraysplat.hlsl is (pack.py: added up).
Texture2D uP;
Texture2D uV;
Texture2D uDepth;
Texture2D uLv;
float4 uLv_dim_f;       // its home window's sun depth volume: its cells across, and the slices to a row of its atlas
Texture2D uPS;
Texture2D uBins;        // (p230b) the dots' optical depth in four bins of depth, the pass before's (uDotsO.y 1)
float4 uPS_dim_f;       // (p226c) its scattered light at the smoke's faces (Lighting.PS: log(1 + phi) rgb, a the depth it grows over)
float4 uDif;            // x the dust's albedo (1 - g), y 1 / (1 - g albedo), z 1 / (1 - f albedo), w 1: the solve's light is given
float4 uLightLo;        // xyz that window's low corner (the parcels' frame, m), w 1: its sun depth is given
float4 uLightBox;       // xyz its size, m
float4 uPartDim;        // x parcels a row, y rows, w the throw's seed (sprayparts.comp's)
float4 uEarthA;         // sprayparts.comp's: x the crater's radius R, m, y C1 sqrt(g R), m/s, z 1 / mu, w the most speed, m/s
float4 uEarthB;         // x the time its rim's earth goes, s, y how far out its earth starts, m
float4 uEarthC;         // x the share of a parcel's earth ground to powder at uEarthC.y m/s and over, z kg thrown, w the mean of s (1 - s^2)
float4 uEarthD;         // x the time its powder is shed over as it flies, s (0: all as it is thrown: none carried), y the time since the blast, s
float4 uFrom;           // xyz the crater (the parcels' frame, m)
float4 uCamPos;         // xyz the camera (the parcels' frame, m), w tan of half the picture's height
float4 uCamR;           // xyz the camera's right (the frame's ways), w the picture's width over its height
float4 uCamU;           // xyz its up
float4 uCamF;           // xyz its forward, w the nearest drawn, m
float4 uDots;           // x a cloud's spread, of its share of the angle, y the powder's faces, m2/kg, z the least radius, pixels, w the shutter, s
float4 uDotsK;          // x the share of the clods' faces that stops light, y their grains' density, kg/m3, z the picture's height, pixels, w its width
float4 uDotsL;          // x a parcel's clods drawn as one lump at so many and fewer, y the clods' albedo (p230b: the sea's lumps'), z the powder's (the air's dust's), w 1: the sea's drops (p230)
float4 uDotsS;          // (p230b, the sea's) x the time its drops spread along its way over, s (0: round), y 1: a thick parcel's own light scattered over and over, z 1 - g, w (p237, an explosive's earth's) its clods' spread in speed, of their own (0: round)
float4 uDotsO;          // (p230b) x 1: the dots hide those behind them, y 0: the bins' pass, 1: the light's, z the crater's depth along the camera's forward, m, w a bin's depth, m
float4 uPhase;          // the smoke's phase function: x, y its two lobes' g, z the second's share
float4 uPhaseB;         // x the share not in its forward peak (1 - f), y the g of the rest (view.comp's uB2w, uG2b)
float4 uSunDir;         // xyz the sun's way (the frame's)
float4 uSunE;           // the sun's light on a face square to it, lux
float4 uSkyZen;         // the sky's light overhead, cd/m2
float4 uSkyHor;         // and at the horizon
float4 uGroundAlb;      // the ground's albedo
float4 uTint;           // the earth's colour (the ground's dust's)
float4 uUp;             // xyz up (the frame's)
float4 uDepthPar;       // x 1: the host's depth is given, y the near plane, z the far plane, m, w 1 if reversed
float4 uDepthSize;      // xy the depth's size, pixels
struct VOut
{
    float4 pos : SV_Position;
    float4 a : TEXCOORD0;   // where in the dot, m, from its middle: along, across; the streak's half length, the radius
    float4 b : TEXCOORD1;   // xyz along its streak, w its mean optical depth
    float4 c : TEXCOORD2;   // xyz across it, w its distance along the camera's forward, m
    float4 d : TEXCOORD3;   // x its powder's share of its cover, y 1: over the smoke, z the sun let through to its clods, w its half width across, m
    float4 e : TEXCOORD4;   // rgb its powder's light, cd/m2 (as the air's dust there would send it)
    float4 g : TEXCOORD5;   // rgb the scattered light there over the open sky's (its clods' sky and ground scaled by it)
};
struct POut { float4 f : SV_Target0; float4 b : SV_Target1; };

static const float PI = 3.14159265;

// (sprayparts.comp's chance, the same numbers: Jarzynski and Olano's PCG hash of a parcel's number and what for)
uint pcgHash(uint v)
{
    uint s = v * 747796405u + 2891336453u;
    uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u;
    return (w >> 22u) ^ w;
}
float rnd(uint id, uint k) { return (float(pcgHash(id * 32u + k + (uint)uPartDim.w * 7919u) >> 8u) + 0.5) / 16777216.0; }

// (sprayparts.comp's powderOf: the powder a parcel is thrown with, kg, and when it is thrown, s)
float powderOf(uint id, float nAll, out float tb)
{
    float Rc = max(uEarthA.x, 1e-3), xi = uEarthB.y, x = xi + (Rc - xi) * rnd(id, 2u), s = x / Rc;
    float vH = min(uEarthA.y * pow(max(s, 1e-3), -uEarthA.z) * pow(max(1.0 - s / 1.1, 0.0), 0.3), uEarthA.w);
    tb = uEarthB.x * pow(saturate((x - xi) / max(Rc - xi, 1e-3)), 1.0 + uEarthA.z);
    float m0 = uEarthC.z / nAll * s * (1.0 - s * s) / max(uEarthC.w, 1e-4), q = vH / max(uEarthC.y, 1e-3);
    return m0 * saturate(uEarthC.x * min(q * q, 1.0));
}

float hg(float c, float g) { float d = 1.0 + g * g - 2.0 * g * c; return (1.0 - g * g) / (4.0 * PI * d * sqrt(d)); }

// a volume kept as an atlas (its slices side by side, dim.w to a row: kgen.py's kAtlas), blended between its eight
// cells round uvw (the box's 0 to 1)
float4 atlasCell(Texture2D t, float4 dim, int3 c)
{
    int3 n = int3(max(dim.xyz, 1.0));
    c = clamp(c, int3(0, 0, 0), n - 1);
    float w = max(dim.w, 1.0), row = floor(((float)c.z + 0.5) / w);
    return t.Load(int3((int)(((float)c.z - row * w) * (float)n.x) + c.x, (int)row * n.y + c.y, 0));
}
float4 atlasAt(Texture2D t, float4 dim, float3 uvw)
{
    float3 g = saturate(uvw) * max(dim.xyz, 1.0) - 0.5;
    float3 g0 = floor(g), f = g - g0;
    int3 c = int3(g0);
    float4 r = float4(0.0, 0.0, 0.0, 0.0);
    [unroll] for (int k = 0; k < 8; k++)
    {
        int3 o = int3(k & 1, (k >> 1) & 1, (k >> 2) & 1);
        float3 w3 = float3(o.x == 1 ? f.x : 1.0 - f.x, o.y == 1 ? f.y : 1.0 - f.y, o.z == 1 ? f.z : 1.0 - f.z);
        r += w3.x * w3.y * w3.z * atlasCell(t, dim, c + o);
    }
    return r;
}

VOut vert(uint id : SV_VertexID)
{
    VOut o;
    o.pos = float4(2.0, 2.0, 0.5, 1.0);                  // (out of sight: clipped)
    o.a = float4(0.0, 0.0, 0.0, 0.0); o.b = o.a; o.c = o.a; o.d = o.a; o.e = o.a; o.g = float4(1.0, 1.0, 1.0, 0.0);
    uint per = (uint)max(uPartDim.x, 1.0);
    uint i = id / 6u, k = id - 6u * i;
    int2 px = int2((int)(i % per), (int)(i / per));
    if (px.y >= (int)uPartDim.y) return o;
    float4 P = uP.Load(int3(px, 0));
    if (!(P.w > 0.0)) return o;                          // not thrown yet, or gone
    float4 V = uV.Load(int3(px, 0));
    float3 F = uCamF.xyz, R = uCamR.xyz, U = uCamU.xyz;
    float z = dot(P.xyz - uCamPos.xyz, F);
    if (z < max(uCamF.w, 0.05)) return o;
    // its cover, m2: its clods' faces and the powder it still carries
    float nAll = uPartDim.x * uPartDim.y, d = max(P.w, 1e-6), m = max(V.w, 0.0), tb = 0.0;
    float powder = 0.0;
    if (uDotsL.w < 0.5) {
        float p0 = powderOf(i, nAll, tb);           // (and when it was thrown: p237)
        if (uEarthD.x > 0.0) powder = p0 * exp(-max(uEarthD.y - tb, 0.0) / uEarthD.x);
    }
    float clodFaces = uDotsK.x * 1.5 * m / (uDotsK.y * d), powderFaces = uDots.y * powder;
    float faces = clodFaces + powderFaces;
    if (!(faces > 1e-8)) return o;
    float share = uDotsL.w > 0.5 ? 1.0 : powderFaces / faces;    // (p230: the sea's drops all scatterers)
    // its size, m: a cloud spread over its share of the room, a few big clods one lump as large as their faces
    float clods = m / (uDotsK.y * PI / 6.0 * d * d * d);
    float spread = saturate(clods / max(uDotsL.x, 1.0) + share);
    float room = uDots.x * length(P.xyz - uFrom.xyz) * sqrt(2.0 * PI / max(nAll, 1.0));
    float lump = sqrt(faces / PI);
    float r = lerp(min(lump, room), max(lump, room), spread);
    float pix = 2.0 * z * uCamPos.w / max(uDotsK.z, 1.0);   // a pixel at its distance, m
    r = max(r, uDots.z * pix);
    // drawn out along its way across the picture, by the shutter
    float3 va = V.xyz - dot(V.xyz, F) * F;
    float sp = length(va);
    float3 ax = sp > 1e-4 ? va / sp : R;
    float3 ay = normalize(cross(F, ax));
    float half_ = 0.5 * sp * uDots.w;
    // (p230b) a jet's parcel drawn out along its way, its drops spread along the jet: ra along, rc across, its area kept.
    // (p237) An explosive's earth's: the clods a parcel stands for were thrown uDotsS.w of their speed apart, and they
    // spread along its way as they fly, by its speed now times its age (with the air's quadratic drag the spread of v0 t
    // / (1 + k v0 t) is that, the speed now times the age), so a finger's parcels join into a streak, not a row of beads
    float ra = r, rc = r;
    float stretchT = uDotsL.w > 0.5 ? uDotsS.x : uDotsS.w * max(uEarthD.y - tb, 0.0);
    if (stretchT > 0.0) {
        float st = 0.5 * sp * stretchT / r, sk = sqrt(1.0 + st * st);
        ra = r * sk; rc = r / sk;
    }
    float tau = faces / (PI * ra * rc + 4.0 * rc * half_);  // its optical depth through the dot, on the mean
    if (tau < 1e-5) return o;
    // (p230b) a thick parcel of drops: the share e^-(tau (1 - g)) of its light its drops' own, the rest a white lump's
    if (uDotsL.w > 0.5 && uDotsS.y > 0.5) share = exp(-tau * uDotsS.z);
    // the corner: two triangles over the dot and its streak
    float2 c = float2(k == 1u || k == 2u || k == 4u ? 1.0 : -1.0, k == 2u || k == 4u || k == 5u ? 1.0 : -1.0);
    float3 dw = P.xyz + ax * c.x * (ra + half_) + ay * c.y * rc - uCamPos.xyz;
    float zc = dot(dw, F);
    // (the smoke's picture runs from the bottom row up, its row y looking at (2 y + 1) / h - 1 of the camera's height
    // (view.comp); Direct3D puts +1 at the top row, so the height is turned over)
    o.pos = float4(dot(dw, R) / (uCamPos.w * uCamR.w), -dot(dw, U) / uCamPos.w, 0.5 * zc, zc);
    o.a = float4(c.x * (ra + half_), c.y * rc, half_, ra);
    o.b = float4(ax, tau);
    o.c = float4(ay, z);
    // the sun let through to it by its home window's smoke (and the parcels' own cover): the true depth and the
    // delta-scaled (r, b); outside that window all of it
    float2 tt = float2(0.0, 0.0);
    float3 up = uUp.xyz, sun = uSunDir.xyz;
    float3 groundL = uGroundAlb.rgb * uSunE.rgb * max(dot(sun, up), 0.0) / PI;
    float3 round_ = 0.5 * (0.5 * (uSkyZen.rgb + uSkyHor.rgb) + groundL);      // the open sky's and ground's, all round, cd/m2
    float3 iso = round_;                                                       // the scattered light there: phi / 4 pi
    float thick = 0.0;                                                         // how thick its light cell is to the light, 0 to 1
    if (uLightLo.w > 0.5) {
        float3 uvw = (P.xyz - uLightLo.xyz) / max(uLightBox.xyz, 1e-3);
        if (all(uvw >= 0.0) && all(uvw <= 1.0)) {
            tt = max(atlasAt(uLv, uLv_dim_f, uvw).rb, 0.0);
            if (uDif.w > 0.5) {
                float4 ps = atlasAt(uPS, uPS_dim_f, uvw);
                iso = (exp(max(ps.rgb, 0.0)) - 1.0) / (4.0 * PI);
                thick = 1.0 - exp(-max(ps.a, 0.0) / 1.5);
            }
        }
        else {
            // (p235c) outside the window: in its smoke's shadow where the way to the sun enters it (until 2026-12-19 in full
            // sun, so that a clod lit dark in the window's shadow went bright as it crossed the window's side)
            float3 lo = uLightLo.xyz, hi = uLightLo.xyz + uLightBox.xyz;
            float3 sd = (step(0.0, sun) * 2.0 - 1.0) * max(abs(sun), 1e-5);
            float3 ta = (lo - P.xyz) / sd, tb = (hi - P.xyz) / sd;
            float3 t0 = min(ta, tb), t1 = max(ta, tb);
            float tin = max(max(t0.x, t0.y), max(t0.z, 0.0)), tout = min(min(t1.x, t1.y), t1.z);
            if (tin <= tout) tt = max(atlasAt(uLv, uLv_dim_f, (P.xyz + tin * sd - lo) / max(uLightBox.xyz, 1e-3)).rb, 0.0);
        }
    }
    float sunR = exp(-tt.x), sunB = exp(-tt.y);
    // its powder's light as the air's dust sends it: the sun by the phase function, and the light scattered all round
    float cosT = dot(normalize(P.xyz - uCamPos.xyz), sun);
    float ph = lerp(hg(cosT, uPhase.x), hg(cosT, uPhase.y), uPhase.z), pb = uPhaseB.x * hg(cosT, uPhaseB.y);
    float kb = lerp(1.0, uDif.z, thick), kd = uDif.x * lerp(1.0, uDif.y, thick);
    o.e = float4(uTint.rgb * (uDotsL.z * uSunE.rgb * (max(ph - pb, 0.0) * sunR + pb * kb * sunB) + kd * iso), 0.0);
    float front = z < (uDotsO.x > 0.5 ? uDotsO.z : dot(uFrom.xyz - uCamPos.xyz, F)) ? 1.0 : 0.0;   // (p230b: the bins' split)
    float3 lit = iso / max(round_, 1e-4);
    o.g = float4(front > 0.5 ? min(lit, 1.0) : min(lit, 20.0), 0.0);        // (p226d)
    o.d = float4(share, front, sunB, rc);
    return o;
}

POut frag(VOut i)
{
    POut o;
    float along = i.a.x, across_ = i.a.y, half_ = i.a.z, r = max(i.a.w, 1e-6), rc = max(i.d.w, 1e-6);
    float da = max(abs(along) - half_, 0.0) * sign(along);
    float2 q = float2(da / r, across_ / rc);
    float rr = dot(q, q);
    if (rr >= 1.0) discard;
    // behind what the host drew: not seen
    if (uDepthPar.x > 0.5) {
        int2 dp = int2(i.pos.xy / float2(uDotsK.w, uDotsK.z) * uDepthSize.xy);
        float dd = uDepth.Load(int3(dp, 0)).r;
        bool rev = uDepthPar.w > 0.5;
        if (rev ? dd > 1e-7 : dd < 0.9999999) {
            float nf = uDepthPar.y * uDepthPar.z, span = uDepthPar.z - uDepthPar.y;
            float eye = rev ? nf / (uDepthPar.y + dd * span) : nf / (uDepthPar.z - dd * span);
            if (i.c.w > eye) discard;
        }
    }
    // its optical depth here: twice the mean at the middle, none at the edge (the mean over the dot as given)
    float t = i.b.w * 2.0 * (1.0 - rr);
    // (p230b) the dots hiding each other: the bins of depth, and what those in front let through
    float Tf = 1.0;
    if (uDotsO.x > 0.5) {
        float u = (i.c.w - uDotsO.z) / max(uDotsO.w, 1e-3);
        if (uDotsO.y < 0.5) {
            float4 one = u < -1.0 ? float4(1.0, 0.0, 0.0, 0.0) : (u < 0.0 ? float4(0.0, 1.0, 0.0, 0.0) : (u < 1.0 ? float4(0.0, 0.0, 1.0, 0.0) : float4(0.0, 0.0, 0.0, 1.0)));
            o.f = one * t;
            o.b = float4(0.0, 0.0, 0.0, 0.0);
            return o;
        }
        float4 bn = max(uBins.Load(int3(int2(i.pos.xy), 0)), 0.0);
        float tf = u < -1.0 ? saturate(u + 2.0) * max(bn.x - t, 0.0)
                 : u < 0.0 ? bn.x + saturate(u + 1.0) * max(bn.y - t, 0.0)
                 : u < 1.0 ? saturate(u) * max(bn.z - t, 0.0)
                 : bn.z + saturate(u - 1.0) * max(bn.w - t, 0.0);
        Tf = exp(-tf);
    }
    float3 L = i.e.rgb;
    if (i.d.x < 0.999) {
        // its clods as a dull ball's face here (the streak a rod's), toward the camera, on their side toward the sun
        float3 F = uCamF.xyz, ax = i.b.xyz, ay = i.c.xyz;
        float3 n = normalize(ax * q.x + ay * q.y - F * sqrt(max(1.0 - rr, 0.0)));
        float3 up = uUp.xyz, sun = uSunDir.xyz;
        float nu = dot(n, up);
        float3 groundL = uGroundAlb.rgb * uSunE.rgb * max(dot(sun, up), 0.0) / PI;
        float3 around = lerp(groundL, lerp(uSkyHor.rgb, uSkyZen.rgb, saturate(nu)), 0.5 + 0.5 * nu) * i.g.rgb;
        float3 clod = uDotsL.y * uTint.rgb * (uSunE.rgb * i.d.z * max(dot(n, sun), 0.0) / PI + around);
        L = lerp(clod, L, i.d.x);
    }
    float4 col = uDotsO.x > 0.5 ? float4(L * (1.0 - exp(-t)) * Tf, t) : float4(L * t, t);
    o.f = i.d.y > 0.5 ? col : float4(0.0, 0.0, 0.0, 0.0);
    o.b = i.d.y > 0.5 ? float4(0.0, 0.0, 0.0, 0.0) : col;
    return o;
}
