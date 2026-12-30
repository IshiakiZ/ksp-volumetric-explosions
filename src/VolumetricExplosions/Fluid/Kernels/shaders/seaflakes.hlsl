// (p254, 2026-12-19, Tune.SeaFlakes) A blast at sea's water (p173's parcels, sprayparts.comp) drawn as the camera sees it, at
// the picture's own pixels and finer (uPic.z samples a pixel across), each parcel as uFlk.x flakes of water that hide what is
// behind them: a z-buffer of their own keeps, at each sample, the nearest flake's light (no order to draw them in, none to
// sort). Until now the parcels were seen only as their share of the air cells they were laid in (spraysplat.hlsl), cells of
// 2 m and more, and drawn by the march: a soft white bush of streaks (session 588), where the photographs of mines and
// depth charges show a column as hard-edged as a cloud's top, crinkled, its sunlit faces white and its far ones grey, and
// its fringes speckled with drops. (p230's dots, added up in no order, came out confetti and black blobs: sessions 523 to
// 526.) Each parcel: its drops' faces (1.5 m / (rho d), times uFlkB.x) shared out among its flakes, each one face that hides
// what is behind it, round, its edge ragged by three waves of its own; set about the parcel, a normal spread of uFlk.y of the
// room it has (its share of its cell's water, the home window's laid drops: (h^3 m / M)^1/3), drawn out along its way as a
// jet's drops are (uFlk.w s of its speed) and itself drawn out across the picture along its way (uFlkD.y s); none smaller
// than uFlk.z samples round (one smaller drawn that size, with the chance of its share of that). Not drawn behind the host's
// surfaces, nor under the sea. Lit as the smoke round it is (earthdots.hlsl's p226b): the sun through its home window's
// sun depth (Lighting.Lv, which counts the parcels' own cover: a dense column shades its own far side), a thin flake's drops
// by the smoke's phase function (the forward peak dimmed by the true depth, the rest by the delta-scaled), a thick one's
// (where its cell's drops are thick to the light, uFlkC.w cells of it) as a white matte lump's face, toward the sun on its
// side toward it, as a cloud's edge is; and both the light scattered over and over there (Lighting.PS) by the water's
// albedo (each parcel's once a frame, seaflake.comp MODE 2, its flakes read it). Out: into the first picture its light, cd/m2,
// and 1 (over 1 by how far it is a veil); into the second its depth along the camera's forward, m (seaflake.comp MODE 1 lays them into the smoke).
// Written for Direct3D 11 by hand as earthdots.hlsl is (pack.py: drawn over what is there, z-tested and z-written).
Texture2D uP;
Texture2D uV;
Texture2D uDepth;
Texture2D uL0;          // each parcel's light (seaflake.comp MODE 2): rgb the light scattered over and over where it is, cd/m2, w its room, m
Texture2D uL1;          // x, y the true and the delta-scaled optical depth to the sun from it, w its cell's drops' optical depth a cell
float4 uPartDim;        // x parcels a row, y rows, w the throw's seed (sprayparts.comp's)
float4 uCamPos;         // xyz the camera (the parcels' frame, m), w tan of half the picture's height
float4 uCamR;           // xyz the camera's right (the frame's ways), w the picture's width over its height
float4 uCamU;           // xyz its up
float4 uCamF;           // xyz its forward, w the nearest drawn, m
float4 uRect;           // the part of the smoke's picture drawn: x, y its low corner, z, w its width and height, pixels
float4 uPic;            // x, y the smoke's picture's width and height, pixels, z samples a pixel across, w 1: Unity's depth reversed
float4 uFlk;            // x flakes a parcel, y their spread, of its room, z the least radius, samples, w the time a jet's drops spread along it over, s
float4 uFlkB;           // x the share of the drops' faces that hides, y water's density, kg/m3, z the water's albedo
float4 uFlkC;           // x the z-buffer's nearest, y its farthest, m, along the forward, z the sea's height along up (the frame's), w cells deep for thick
float4 uFlkD;           // x 1 - g (the smoke's phase function's), y the time a flake is drawn out along its way over, s, z the most a flake is, of its room,
                        // w 1: the scattered light's solve is given
float4 uFlkM;           // (session 615, Tune.SeaTuft) x 1: a flake is a torn tuft of spray, not a lump; y its finest grain, samples, z its grain, of its radius,
                        // w how much longer than wide the grain of a fast one is, along its way
float4 uFlkS;           // (session 615, Tune.SeaStrand) x how far a parcel is strung out by now for each m/s it was thrown at, s (0: a round tuft), y how much gravity has taken off its
                        // speed, m/s, z the most it is strung out, m, w the thinnest a parcel's water is spread, kg/m3 (0: as wide as its cell where it is alone)
float4 uFlkN;           // (2026-12-29, Tune.SeaFray) x how far its drops have parted across its way by now for each m/s it was thrown at, s; y how much of a flake of what has parted so is water, z how far this blast's water is a veil by now (seaflake.comp MODE 1)
float4 uPhase;          // the smoke's phase function: x, y its two lobes' g, z the second's share
float4 uPhaseB;         // x the share not in its forward peak (1 - f), y the g of the rest (view.comp's uB2w, uG2b)
float4 uSunDir;         // xyz the sun's way (the frame's)
float4 uSunE;           // the sun's light on a face square to it, lux
float4 uUp;             // xyz up (the frame's)
float4 uDepthPar;       // x 1: the host's depth is given, y the near plane, z the far plane, m, w 1 if reversed
float4 uDepthSize;      // xy the depth's size, pixels
struct VOut
{
    float4 pos : SV_Position;
    float4 a : TEXCOORD0;   // xy where in the flake, of its radius along and across; zw two of its edge's waves' sizes
    float4 b : TEXCOORD1;   // xyz along it, w its edge's first wave's phase
    float4 c : TEXCOORD2;   // xyz across it, w its depth along the camera's forward, m
    float4 e : TEXCOORD3;   // rgb its light on every side (its drops' own and the scattered light's), cd/m2, w its edge's second wave's phase
    float3 g : TEXCOORD4;   // its matte face's light square to the sun, cd/m2
    float4 h : TEXCOORD5;   // xy grains of it along and across its radius, z how much of a tuft it is, w how much the water's face there looks to the sun
    nointerpolation uint s : TEXCOORD6;     // its own number
    nointerpolation float2 k : TEXCOORD7;   // x how much of it is water in its middle, y how far it is a veil
};
struct POut { float4 c : SV_Target0; float4 z : SV_Target1; };

static const float PI = 3.14159265;

// (sprayparts.comp's chance: Jarzynski and Olano's PCG hash of a number and what for)
uint pcgHash(uint v)
{
    uint s = v * 747796405u + 2891336453u;
    uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u;
    return (w >> 22u) ^ w;
}
float rnd(uint id, uint k) { return (float(pcgHash(id * 32u + k + (uint)uPartDim.w * 7919u + 911u) >> 8u) + 0.5) / 16777216.0; }
float gauss(uint id, uint k) { return sqrt(-2.0 * log(rnd(id, k))) * cos(2.0 * PI * rnd(id, k + 1u)); }

// Smooth noise of its own to every flake, 0 to 1: the grain of its spray.
float grainAt(float2 p, uint s)
{
    float2 fl = floor(p), f = p - fl;
    f = f * f * (3.0 - 2.0 * f);
    uint x = (uint)((int)fl.x + 32768), y = (uint)((int)fl.y + 32768), a = pcgHash(y + s), b = pcgHash(y + 1u + s);
    float4 v = float4(pcgHash(x + a) >> 8u, pcgHash(x + 1u + a) >> 8u, pcgHash(x + b) >> 8u, pcgHash(x + 1u + b) >> 8u) / 16777216.0;
    return lerp(lerp(v.x, v.y, f.x), lerp(v.z, v.w, f.x), f.y);
}

float hg(float c, float g) { float d = 1.0 + g * g - 2.0 * g * c; return (1.0 - g * g) / (4.0 * PI * d * sqrt(d)); }

VOut vert(uint id : SV_VertexID)
{
    VOut o;
    o.pos = float4(2.0, 2.0, 0.5, 1.0);                  // (out of sight: clipped)
    o.a = float4(0.0, 0.0, 0.0, 0.0); o.b = o.a; o.c = o.a; o.e = o.a; o.g = o.a.xyz; o.h = o.a; o.s = 0u; o.k = float2(1.0, 0.0);
    uint K = (uint)max(uFlk.x, 1.0);
    uint f = id / 6u, k6 = id - 6u * f;
    uint i = f / K, j = f - K * i;
    uint per = (uint)max(uPartDim.x, 1.0);
    int2 px = int2((int)(i % per), (int)(i / per));
    if (px.y >= (int)uPartDim.y) return o;
    float4 P = uP.Load(int3(px, 0));
    if (!(P.w > 0.0)) return o;                          // not thrown yet, or gone
    float4 V = uV.Load(int3(px, 0));
    bool again = V.w < 0.0;                              // (2026-12-29: splashed up again from the sea: a wide thin tuft, no strand)
    float m = abs(V.w), d = max(P.w, 1e-6), strands = again ? 0.0 : uFlkS.x;
    if (!(m > 0.0)) return o;
    float A = uFlkB.x * 1.5 * m / (uFlkB.y * d);         // its drops' faces, m2
    // its light, and its room: its share of its cell's water (the home window's laid drops), or its whole cell
    float4 L0 = uL0.Load(int3(px, 0)), L1 = uL1.Load(int3(px, 0));
    float room = max(L0.w, 0.0);
    if (uFlkS.w > 0.0) room = min(room, pow(m / (again ? 0.12 * uFlkS.w : uFlkS.w), 1.0 / 3.0));       // (alone in a cell of 2 m or of 8 it is as wide)
    // the flake's place in it: a normal spread of its room, drawn out along its way as a jet's drops are
    uint fid = i * K + j;
    float3 g3 = float3(gauss(fid, 0u), gauss(fid, 2u), gauss(fid, 4u));
    float sp = length(V.xyz);
    float3 vh = sp > 1e-3 ? V.xyz / sp : uUp.xyz;
    float along = sp * uFlk.w / max(room, 0.05);
    float3 X = P.xyz + uFlk.y * room * (g3 + vh * dot(g3, vh) * along);
    // ((session 615) Strung out along the way it was thrown: its drops left at speeds a few hundredths apart, and are that much further on or behind by now: the spikes of a splash's
    // crown, and the veils it comes down in. That way is its speed now with what gravity took given back. Its room is kept, its head narrow and its tail wide.)
    float3 v0 = V.xyz + uFlkS.y * uUp.xyz;
    float s0 = length(v0), base = uFlk.y * max(room, 0.05), len = min(uFlkS.x * s0, min(uFlkS.z, 6.0 * base)), sA = sqrt(base * base + len * len), strung = 1.0 - base / sA, most = 1e3, frayed = 0.0;
    float3 n0 = s0 > 1e-3 ? v0 / s0 : uUp.xyz;
    if (strands > 0.0) {
        // ((2026-12-29) Coming down it is the other way about: the large drops lead and the small ones, which the air holds back, trail over them as a widening veil, as in a high waterfall.)
        float fall = saturate(-dot(V.xyz, uUp.xyz) / 12.0);
        float u = 2.0 * pow(rnd(fid, 12u), 1.0 + fall) - 1.0, sC = base * sqrt(base / sA) * lerp(1.0, 0.8 + lerp(-0.55, 0.55, fall) * u, strung);
        // ((2026-12-29) And it frays: the air it goes through turns its drops over and parts them across its way, the more the faster it was thrown and the longer ago. Until then every
        // strand kept its width: what came down eight seconds after a rocket's crash stood there as icicles, each as crisp as at the throw, where spray comes down in veils.)
        float part = uFlkN.x * s0 * lerp(1.0, 0.25 + 0.75 * (1.0 + u), fall);
        frayed = part / max(part + sC, 1e-3);
        X = P.xyz + (g3 - n0 * dot(g3, n0)) * sqrt(sC * sC + part * part) + n0 * lerp(dot(g3, n0) * base, 1.73 * u * sA, strung);
        most = lerp(1e3, 1.6 * sC, saturate(4.0 * strung));
    }
    float3 up = uUp.xyz;
    if (dot(X, up) < uFlkC.z) return o;                  // under the sea
    float3 F = uCamF.xyz, R = uCamR.xyz, U = uCamU.xyz;
    float z = dot(X - uCamPos.xyz, F);
    if (z < max(uCamF.w, 0.05)) return o;
    // its size: its share of the faces, as one face; none larger than its room, none smaller than the least
    float r = min(min(sqrt(A / (max(uFlk.x, 1.0) * PI)), uFlkD.z * max(room, 0.05)), most);
    float pix = 2.0 * z * uCamPos.w / max(uPic.y * uPic.z, 1.0);    // a sample at its distance, m
    float rmin = max(uFlk.z, 0.1) * pix;
    if (r < rmin) {
        float keep = (r / rmin) * (r / rmin);
        if (rnd(fid, 6u) > keep) return o;
        r = rmin;
    }
    // (what has parted is a wider tuft with less water in it: as many faces, over more of the picture)
    float r0 = r;
    o.k = float2(lerp(1.0, clamp(uFlkN.y, 0.05, 1.0), again ? 1.0 : smoothstep(0.2, 0.8, frayed)), uFlkN.z > 0.003 ? saturate(again ? max(uFlkN.z, 0.7) : uFlkN.z) : 0.0);
    r /= sqrt(o.k.x);
    // drawn out across the picture along its way (its area kept)
    float3 va = strands > 0.0 ? n0 : V.xyz;
    va -= dot(va, F) * F;
    float spa = length(va);
    float3 ax = spa > 1e-4 ? va / spa : R;
    float3 ay = normalize(cross(F, ax));
    float e = strands > 0.0 ? 1.0 + 2.5 * strung * spa : min(1.0 + spa * uFlkD.y / max(r, 1e-3), 6.0);
    // ((session 615, 2026-12-28) Until then each was a round lump with a face of its own, lit on its side toward the sun: from a few hundred metres off the water a
    // rocket threw up was popcorn, white balls some metres across. Spray is no lump: a torn tuft of it, thick in its middle and coming apart to its rim (frag),
    // wider by as much as it lets through, its grain as fine as the picture shows and drawn out along its way.)
    float tuft = uFlkM.x * saturate((r / pix - 1.2) / 1.8), wide = lerp(1.0, 1.42, tuft);
    float ra = r * sqrt(e) * wide, rc = r / sqrt(e) * wide;
    float grain = max(uFlkM.y * pix, uFlkM.z * r0), lng = 1.0 + (uFlkM.w - 1.0) * (strands > 0.0 ? saturate(1.5 * strung * spa) : saturate(spa / 20.0));
    o.h = float4(ra / (grain * lng), rc / grain, tuft, frac(L1.w));
    o.s = pcgHash(fid * 32u + 11u + (uint)uPartDim.w * 7919u);
    // the corner: two triangles over the flake, room for its ragged edge
    float2 c = float2(k6 == 1u || k6 == 2u || k6 == 4u ? 1.0 : -1.0, k6 == 2u || k6 == 4u || k6 == 5u ? 1.0 : -1.0) * 1.45;
    float3 dw = X + ax * c.x * ra + ay * c.y * rc - uCamPos.xyz;
    float zc = dot(dw, F);
    float xn = dot(dw, R) / (uCamPos.w * uCamR.w * zc), yn = dot(dw, U) / (uCamPos.w * zc);
    // (the smoke's picture runs from the bottom row up, its row y looking at (2 y + 1) / h - 1 of the camera's height
    // (view.comp); Direct3D puts +1 at the top row, so the height is turned over: row r here is the part's row r)
    float u = ((xn + 1.0) * 0.5 * uPic.x - uRect.x) / max(uRect.z, 1.0), v = ((yn + 1.0) * 0.5 * uPic.y - uRect.y) / max(uRect.w, 1.0);
    float dz = saturate((zc - uFlkC.x) / max(uFlkC.y - uFlkC.x, 1e-3));
    if (uPic.w > 0.5) dz = 1.0 - dz;
    o.pos = float4((2.0 * u - 1.0) * zc, (1.0 - 2.0 * v) * zc, dz * zc, zc);
    o.a = float4(c.x, c.y, 0.05 + 0.17 * rnd(fid, 7u), 0.04 + 0.11 * rnd(fid, 8u));
    o.b = float4(ax, 2.0 * PI * rnd(fid, 9u));
    o.c = float4(ay, z);
    // its light: the sun through the smoke and the parcels' cover, the light scattered over and over there (its parcel's)
    float3 sun = uSunDir.xyz;
    float3 iso = L0.rgb;
    float2 tt = L1.xy;
    float tauLoc = floor(L1.w) / 64.0;      // (seaflake.comp MODE 2 packs the face's turn to the sun into the rest)
    float thick = 1.0 - exp(-uFlkC.w * tauLoc * uFlkD.x);
    float cosT = dot(normalize(X - uCamPos.xyz), sun);
    float ph = lerp(hg(cosT, uPhase.x), hg(cosT, uPhase.y), uPhase.z), pb = uPhaseB.x * hg(cosT, uPhaseB.y);
    float alb = uFlkB.z;
    float3 single = alb * uSunE.rgb * (max(ph - pb, 0.0) * exp(-tt.x) + pb * exp(-tt.y));
    o.e = float4((1.0 - thick) * single + alb * iso, 2.0 * PI * rnd(fid, 10u));
    o.g = thick * alb * uSunE.rgb * exp(-tt.y) / PI;
    return o;
}

POut frag(VOut i)
{
    POut o;
    float2 q = i.a.xy;
    float rr = dot(q, q);
    // its edge ragged: three waves round it, its own
    float phi = atan2(q.y, q.x);
    float edge = 1.0 + i.a.z * cos(2.0 * phi + i.b.w) + i.a.w * cos(3.0 * phi + i.e.w) + 0.07 * cos(5.0 * phi + 1.7 * i.b.w);
    float lump = 1.0;
    if (i.h.z > 0.01) {
        // (how much of it is water here: all in its middle, a seventh at its rim; the threshold is the noise's own spread, spraylab/tuft.py)
        float2 u = q * i.h.xy;
        float much = clamp(lerp(rr < edge * edge ? 1.0 : 0.0, i.k.x * exp(-2.0 * rr), i.h.z), 0.003, 0.997), t = 0.5 + 0.0889 * log(much / (1.0 - much));
        float n = 0.62 * grainAt(u, i.s) + 0.38 * grainAt(2.13 * u + 9.7, i.s + 7717u);
        // ((session 624) A near flake's grain, a sixth of its radius, is many samples wide: from 130 m off a falling column was white blots with hard edges. Two more, each half as wide,
        // where the picture shows them, and all as spread as the two (their weights' squares' sum's root .727).)
        float wide = max(length(ddx(u)), length(ddy(u))), w3 = 0.34 * saturate(2.2 - 13.6 * wide), w4 = 0.27 * saturate(2.2 - 29.0 * wide);
        if (w3 > 0.0) {
            n += w3 * (grainAt(4.54 * u + 23.1, i.s + 15451u) - 0.5);
            if (w4 > 0.0) n += w4 * (grainAt(9.66 * u + 41.9, i.s + 23227u) - 0.5);
            n = 0.5 + (n - 0.5) * 0.727 / sqrt(0.529 + w3 * w3 + w4 * w4);
        }
        if (n > t) discard;
        lump = 1.0 + i.h.z * (0.42 * saturate((t - n) * 2.6) - 0.17);
    }
    else if (rr >= edge * edge) discard;
    // behind what the host drew: not seen
    if (uDepthPar.x > 0.5) {
        float2 sp = uRect.xy + i.pos.xy / max(uPic.z, 1.0);
        int2 dp = int2(sp / max(uPic.xy, 1.0) * uDepthSize.xy);
        float dd = uDepth.Load(int3(dp, 0)).r;
        bool rev = uDepthPar.w > 0.5;
        if (rev ? dd > 1e-7 : dd < 0.9999999) {
            float nf = uDepthPar.y * uDepthPar.z, span = uDepthPar.z - uDepthPar.y;
            float eye = rev ? nf / (uDepthPar.y + dd * span) : nf / (uDepthPar.z - dd * span);
            if (i.c.w > eye) discard;
        }
    }
    // its matte face here, a lump's toward the camera, on its side toward the sun
    float h = sqrt(max(1.0 - rr / (edge * edge), 0.0));
    float3 n = normalize(i.b.xyz * q.x + i.c.xyz * q.y - uCamF.xyz * h);
    float turned = lerp(max(dot(n, uSunDir.xyz), 0.0), i.h.w, 0.8 * i.h.z);    // (a tuft: as the face of all the water about it, a fifth its own)
    float3 L = (i.e.rgb + i.g * turned) * lump;
    o.c = float4(L, 1.0 + i.k.y);           // (over 1: how far it is a veil)
    o.z = float4(i.c.w, 0.0, 0.0, 1.0);
    return o;
}
