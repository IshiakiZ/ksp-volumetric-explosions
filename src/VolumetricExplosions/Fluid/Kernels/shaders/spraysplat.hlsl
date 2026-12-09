// (p173, 2026-12-07, Tune.SeaParts) A blast at sea's drops (sprayparts.comp) laid into one window's air cells, what each
// parcel carries shared among the eight cells round it by how near it is to each (a cloud in cell): eight points a parcel,
// added up where they fall (the pass blends by adding), into the two volumes spraysmooth.comp then smooths. Written for
// Direct3D 11 by hand: the kernels' generator makes pixel programs over a volume, and this one is drawn as points, each put
// where its cell lies in the volume's atlas by its vertex program (pack.py packs it with the kernels).
// The first volume: x the light the drops stop, m2 (as many drops as the water makes at their diameter d, each stopping
// uSplatK.z times its face: Q 3 m / (2 rho d)), y the mist the parcels shed or splashed up, kg/s (since the air last took
// it, uSplatK.x a second), z the drops' pull on the air, kg/s (their water over their time to come to its speed and the
// air's step, m / (tau + dt): the air in the cell goes as (v + dt S / M) / (1 + dt K / M), M its own mass, forces.comp, and
// with those sums that is what it and its drops come to together, the drag the one loses the other gains), w their water,
// kg. The second: xyz their push, N (that times their velocity after gravity's pull over the step).
Texture2D uP;
Texture2D uV;
Texture2D uS;
float4 uPartDim;        // x parcels a row, y rows
float4 uSplatAt;        // xyz the window's low corner (the frame's metres), w its air cell, m
float4 uSplatN;         // xyz its air cells across, w the slices to a row of its atlas
float4 uSplatOut;       // xy its atlas's width and height, pixels
float4 uSplatK;         // x 1 / the time the mist was shed over, s, y the sea's density, kg/m3, z the drops' extinction efficiency, w 1: their pull on the air counts
float4 uSplatG;         // xyz gravity's pull over the air's step, m/s (the frame's ways), w the air's step, s
struct VOut { float4 pos : SV_Position; float4 a : TEXCOORD0; float4 b : TEXCOORD1; };
struct POut { float4 a : SV_Target0; float4 b : SV_Target1; };
VOut vert(uint id : SV_VertexID)
{
    VOut o;
    o.pos = float4(2.0, 2.0, 0.5, 1.0);                  // (out of sight: clipped)
    o.a = float4(0.0, 0.0, 0.0, 0.0);
    o.b = float4(0.0, 0.0, 0.0, 0.0);
    uint per = (uint)max(uPartDim.x, 1.0);
    uint i = id >> 3u, corner = id & 7u;
    int2 px = int2((int)(i % per), (int)(i / per));
    if (px.y >= (int)uPartDim.y) return o;
    float4 P = uP.Load(int3(px, 0));
    if (P.w == 0.0) return o;                            // not thrown yet
    float4 V = uV.Load(int3(px, 0));
    float4 S = uS.Load(int3(px, 0));
    float3 g0 = (P.xyz - uSplatAt.xyz) / uSplatAt.w;           // in cells, from the window's low corner
    float3 g = g0 - 0.5;                                        // from the middle of the first
    float3 i0 = floor(g), f = g - i0;
    int3 off = int3((int)(corner & 1u), (int)((corner >> 1u) & 1u), (int)((corner >> 2u) & 1u));
    int3 c = int3(i0) + off;
    int3 n = int3(uSplatN.xyz);
    // (a parcel inside the window whose cells reach past a face keeps that share in the face's cell: session 317 lost a
    // fifth of the water lying within half a cell of the sea; one outside the window lays nothing in it)
    if (c.x < 0 || c.y < 0 || c.z < 0 || c.x >= n.x || c.y >= n.y || c.z >= n.z) {
        if (any(g0 < 0.0) || any(g0 > uSplatN.xyz)) return o;
        c = clamp(c, int3(0, 0, 0), n - 1);
    }
    float3 w3 = float3(off.x == 1 ? f.x : 1.0 - f.x, off.y == 1 ? f.y : 1.0 - f.y, off.z == 1 ? f.z : 1.0 - f.z);
    float w = w3.x * w3.y * w3.z;
    float live = P.w > 0.0 ? 1.0 : 0.0;
    float m = V.w * live;
    float mist = (S.x + S.y) * uSplatK.x;
    float ext = live * uSplatK.z * 1.5 * m / (uSplatK.y * max(P.w, 1e-6));
    float K = live * uSplatK.w * m / (max(S.z, 1e-4) + max(uSplatG.w, 0.0));
    o.a = w * float4(ext, mist, K, m);
    o.b = w * float4(K * (V.xyz + uSplatG.xyz), 0.0);
    float tiles = max(uSplatN.w, 1.0);
    float row = floor(((float)c.z + 0.5) / tiles);
    float2 pix = float2(((float)c.z - row * tiles) * uSplatN.x + (float)c.x, row * uSplatN.y + (float)c.y);
    o.pos = float4((pix.x + 0.5) / uSplatOut.x * 2.0 - 1.0, 1.0 - (pix.y + 0.5) / uSplatOut.y * 2.0, 0.5, 1.0);
    return o;
}
POut frag(VOut i)
{
    POut o;
    o.a = i.a;
    o.b = i.b;
    return o;
}
