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
// and 1; into the second its depth along the camera's forward, m,
// and 1 over the shade view.comp will lay on it (seaflake.comp MODE 1 takes that off again: the march stops at the flakes,
// where it lays the shadow it lays on the host's surfaces, uShadowAmb + (1 - uShadowAmb) e^-tau, and the flakes' own light
// has their shadow in it already).
// Written for Direct3D 11 by hand as earthdots.hlsl is (pack.py: drawn over what is there, z-tested and z-written).
Texture2D uP;
Texture2D uV;
Texture2D uDepth;
Texture2D uL0;          // each parcel's light (seaflake.comp MODE 2): rgb the light scattered over and over where it is, cd/m2, w its room, m
Texture2D uL1;          // x, y the true and the delta-scaled optical depth to the sun from it, z the true depth half a cell toward the sun,
                        // w its cell's drops' optical depth a cell
float4 uPartDim;        // x parcels a row, y rows, w the throw's seed (sprayparts.comp's)
float4 uCamPos;         // xyz the camera (the parcels' frame, m), w tan of half the picture's height
float4 uCamR;           // xyz the camera's right (the frame's ways), w the picture's width over its height
float4 uCamU;           // xyz its up
float4 uCamF;           // xyz its forward, w the nearest drawn, m
float4 uRect;           // the part of the smoke's picture drawn: x, y its low corner, z, w its width and height, pixels
float4 uPic;            // x, y the smoke's picture's width and height, pixels, z samples a pixel across, w 1: Unity's depth reversed
float4 uFlk;            // x flakes a parcel, y their spread, of its room, z the least radius, samples, w the time a jet's drops spread along it over, s
float4 uFlkB;           // x the share of the drops' faces that hides, y water's density, kg/m3, z the water's albedo, w the shadow's floor (view.comp's uShadowAmb)
float4 uFlkC;           // x the z-buffer's nearest, y its farthest, m, along the forward, z the sea's height along up (the frame's), w cells deep for thick
float4 uFlkD;           // x 1 - g (the smoke's phase function's), y the time a flake is drawn out along its way over, s, z the most a flake is, of its room,
                        // w 1: the scattered light's solve is given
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
    float4 g : TEXCOORD4;   // rgb its matte face's light square to the sun, cd/m2, w 1 / the shade the march lays on it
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

float hg(float c, float g) { float d = 1.0 + g * g - 2.0 * g * c; return (1.0 - g * g) / (4.0 * PI * d * sqrt(d)); }

VOut vert(uint id : SV_VertexID)
{
    VOut o;
    o.pos = float4(2.0, 2.0, 0.5, 1.0);                  // (out of sight: clipped)
    o.a = float4(0.0, 0.0, 0.0, 0.0); o.b = o.a; o.c = o.a; o.e = o.a; o.g = o.a;
    uint K = (uint)max(uFlk.x, 1.0);
    uint f = id / 6u, k6 = id - 6u * f;
    uint i = f / K, j = f - K * i;
    uint per = (uint)max(uPartDim.x, 1.0);
    int2 px = int2((int)(i % per), (int)(i / per));
    if (px.y >= (int)uPartDim.y) return o;
    float4 P = uP.Load(int3(px, 0));
    if (!(P.w > 0.0)) return o;                          // not thrown yet, or gone
    float4 V = uV.Load(int3(px, 0));
    float m = max(V.w, 0.0), d = max(P.w, 1e-6);
    if (!(m > 0.0)) return o;
    float A = uFlkB.x * 1.5 * m / (uFlkB.y * d);         // its drops' faces, m2
    // its light, and its room: its share of its cell's water (the home window's laid drops), or its whole cell
    float4 L0 = uL0.Load(int3(px, 0)), L1 = uL1.Load(int3(px, 0));
    float room = max(L0.w, 0.0);
    // the flake's place in it: a normal spread of its room, drawn out along its way as a jet's drops are
    uint fid = i * K + j;
    float3 g3 = float3(gauss(fid, 0u), gauss(fid, 2u), gauss(fid, 4u));
    float sp = length(V.xyz);
    float3 vh = sp > 1e-3 ? V.xyz / sp : uUp.xyz;
    float along = sp * uFlk.w / max(room, 0.05);
    float3 X = P.xyz + uFlk.y * room * (g3 + vh * dot(g3, vh) * along);
    float3 up = uUp.xyz;
    if (dot(X, up) < uFlkC.z) return o;                  // under the sea
    float3 F = uCamF.xyz, R = uCamR.xyz, U = uCamU.xyz;
    float z = dot(X - uCamPos.xyz, F);
    if (z < max(uCamF.w, 0.05)) return o;
    // its size: its share of the faces, as one face; none larger than its room, none smaller than the least
    float r = min(sqrt(A / (max(uFlk.x, 1.0) * PI)), uFlkD.z * max(room, 0.05));
    float pix = 2.0 * z * uCamPos.w / max(uPic.y * uPic.z, 1.0);    // a sample at its distance, m
    float rmin = max(uFlk.z, 0.1) * pix;
    if (r < rmin) {
        float keep = (r / rmin) * (r / rmin);
        if (rnd(fid, 6u) > keep) return o;
        r = rmin;
    }
    // drawn out across the picture along its way (its area kept)
    float3 va = V.xyz - dot(V.xyz, F) * F;
    float spa = length(va);
    float3 ax = spa > 1e-4 ? va / spa : R;
    float3 ay = normalize(cross(F, ax));
    float e = min(1.0 + spa * uFlkD.y / max(r, 1e-3), 6.0);
    float ra = r * sqrt(e), rc = r / sqrt(e);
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
    float tauS = L1.z, tauLoc = L1.w;
    float thick = 1.0 - exp(-uFlkC.w * tauLoc * uFlkD.x);
    float cosT = dot(normalize(X - uCamPos.xyz), sun);
    float ph = lerp(hg(cosT, uPhase.x), hg(cosT, uPhase.y), uPhase.z), pb = uPhaseB.x * hg(cosT, uPhaseB.y);
    float alb = uFlkB.z;
    float3 single = alb * uSunE.rgb * (max(ph - pb, 0.0) * exp(-tt.x) + pb * exp(-tt.y));
    o.e = float4((1.0 - thick) * single + alb * iso, 2.0 * PI * rnd(fid, 10u));
    float floor_ = saturate(uFlkB.w);
    o.g = float4(thick * alb * uSunE.rgb * exp(-tt.y) / PI, 1.0 / (floor_ + (1.0 - floor_) * exp(-tauS)));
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
    if (rr >= edge * edge) discard;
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
    float3 L = i.e.rgb + i.g.rgb * max(dot(n, uSunDir.xyz), 0.0);
    o.c = float4(L, 1.0);
    o.z = float4(i.c.w, i.g.w, 0.0, 1.0);
    return o;
}
