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
// kg. The second: xyz their push, N (that times their velocity after gravity's pull over the step), w (p226b) the light an
// explosive's earth's powder stops while its parcels still carry it, m2 (uSplatE.x m2 a kg of it): with the earth drawn as
// dots (Tune.EarthDots) it is counted for the sun's light only (lvsum.comp, lightvol.comp: uSprayL), not drawn.
Texture2D uP;
Texture2D uV;
Texture2D uS;
float4 uPartDim;        // x parcels a row, y rows, w the throw's seed (sprayparts.comp's)
float4 uSplatAt;        // xyz the window's low corner (the frame's metres), w its air cell, m
float4 uSplatN;         // xyz its air cells across, w the slices to a row of its atlas
float4 uSplatOut;       // xy its atlas's width and height, pixels
float4 uSplatK;         // x 1 / the time the mist was shed over, s, y the sea's density, kg/m3, z the drops' extinction efficiency, w 1: their pull on the air counts
float4 uSplatG;         // xyz gravity's pull over the air's step, m/s (the frame's ways), w the air's step, s
float4 uSplatE;         // (p226b) x an explosive's earth: its powder's faces, m2/kg (0: none laid), y the time since the blast, s,
                        // z (p240) the most points along a parcel's step its shed powder is laid at (1: where it is alone),
                        // w (p240) the time the parcels last flew, over which that powder was shed, s
float4 uSplatF;         // (p241) x the spread of a blast at sea's parcel's drops about it, m (a normal's deviation each way),
                        // y 1: its light-stopping laid at uSplatE.z points so spread (the last where it is), its pull, push,
                        // water and mist where it is alone
float4 uSplatUp;        // (p241) xyz up (the frame's ways), w the sea's height along it, m: a spread point under the sea is
                        // laid as far over it (what it stands for would be hidden under the sea's face)
float4 uEarthA;         // sprayparts.comp's: x the crater's radius R, m, y C1 sqrt(g R), m/s, z 1 / mu, w the most speed, m/s
float4 uEarthB;         // x the time its rim's earth goes, s, y how far out its earth starts, m
float4 uEarthC;         // x the share ground to powder at uEarthC.y m/s and over, z kg thrown, w the mean of s (1 - s^2)
float4 uEarthD;         // x the time its powder is shed over as it flies, s (0: none carried)
struct VOut { float4 pos : SV_Position; float4 a : TEXCOORD0; float4 b : TEXCOORD1; };
struct POut { float4 a : SV_Target0; float4 b : SV_Target1; };
// (sprayparts.comp's chance and its powderOf, the same numbers: the powder a parcel is thrown with, kg, and when, s)
uint pcgHash(uint v)
{
    uint s = v * 747796405u + 2891336453u;
    uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u;
    return (w >> 22u) ^ w;
}
float rnd(uint id, uint k) { return (float(pcgHash(id * 32u + k + (uint)uPartDim.w * 7919u) >> 8u) + 0.5) / 16777216.0; }
// (p241) a point of a normal spread about the parcel, the same for the parcel and the point every step (no flicker)
float rndS(uint id, uint k) { return (float(pcgHash(pcgHash(id + 0x9E3779B9u) + k * 2654435761u + (uint)uPartDim.w) >> 8u) + 0.5) / 16777216.0; }
float3 spreadOf(uint id, uint k)
{
    float u1 = rndS(id, 4u * k), u2 = rndS(id, 4u * k + 1u), u3 = rndS(id, 4u * k + 2u), u4 = rndS(id, 4u * k + 3u);
    float r1 = min(sqrt(-2.0 * log(u1)), 2.5), r2 = min(sqrt(-2.0 * log(u3)), 2.5);
    return float3(r1 * cos(6.2831853 * u2), r1 * sin(6.2831853 * u2), r2 * cos(6.2831853 * u4));
}
float powderOf(uint id, float nAll, out float tb)
{
    float Rc = max(uEarthA.x, 1e-3), xi = uEarthB.y, x = xi + (Rc - xi) * rnd(id, 2u), s = x / Rc;
    float vH = min(uEarthA.y * pow(max(s, 1e-3), -uEarthA.z) * pow(max(1.0 - s / 1.1, 0.0), 0.3), uEarthA.w);
    tb = uEarthB.x * pow(saturate((x - xi) / max(Rc - xi, 1e-3)), 1.0 + uEarthA.z);
    float m0 = uEarthC.z / nAll * s * (1.0 - s * s) / max(uEarthC.w, 1e-4), q = vH / max(uEarthC.y, 1e-3);
    return m0 * saturate(uEarthC.x * min(q * q, 1.0));
}
VOut vert(uint id : SV_VertexID)
{
    VOut o;
    o.pos = float4(2.0, 2.0, 0.5, 1.0);                  // (out of sight: clipped)
    o.a = float4(0.0, 0.0, 0.0, 0.0);
    o.b = float4(0.0, 0.0, 0.0, 0.0);
    uint per = (uint)max(uPartDim.x, 1.0);
    // (p240, Tune.EarthPartsPath) an explosive's earth's powder, shed over the parcel's last flight, is laid at up to
    // uSplatE.z points along it, back from where the parcel is by its velocity over that flight's time (uSplatE.w): as many
    // as its length needs at two to a cell, the light, pull and push only at the last, where the parcel is
    uint nMost = (uint)max(uSplatE.z, 1.0);
    uint i = (id >> 3u) / nMost, k = (id >> 3u) % nMost, corner = id & 7u;
    int2 px = int2((int)(i % per), (int)(i / per));
    if (px.y >= (int)uPartDim.y) return o;
    float4 P = uP.Load(int3(px, 0));
    if (P.w == 0.0) return o;                            // not thrown yet
    float4 V = uV.Load(int3(px, 0));
    float4 S = uS.Load(int3(px, 0));
    float stepT = max(uSplatE.w, 0.0);
    // (p241) a blast at sea's parcel: its light-stopping at all nMost points, spread about it
    bool spread = uSplatF.y > 0.5;
    uint nPath = spread ? nMost : nMost > 1u ? (uint)clamp(ceil(2.0 * length(V.xyz) * stepT / uSplatAt.w), 1.0, (float)nMost) : 1u;
    if (k >= nPath) return o;
    bool here = k + 1u == nPath;
    float back = spread ? 0.0 : (float)(nPath - 1u - k) / (float)nPath;   // (p240) how far back along the step, in steps
    float3 sp = spread && !here ? uSplatF.x * spreadOf(i, k) : float3(0.0, 0.0, 0.0);
    float3 pos = P.xyz - V.xyz * (stepT * back) + sp;
    if (spread && !here) {
        float under = uSplatUp.w - dot(pos, uSplatUp.xyz);
        if (under > 0.0) pos += 2.0 * under * uSplatUp.xyz;
    }
    float3 g0 = (pos - uSplatAt.xyz) / uSplatAt.w;             // in cells, from the window's low corner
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
    float m = abs(V.w) * live;                                  // (2026-12-29: under 0 what has splashed up again)
    float mist = spread ? (here ? (S.x + S.y) * uSplatK.x : 0.0) : (S.x + S.y) * uSplatK.x / (float)nPath;
    if (!here && !spread && !(mist > 0.0)) return o;
    float ext = live * uSplatK.z * 1.5 * m / (uSplatK.y * max(P.w, 1e-6));
    float K = live * uSplatK.w * m / (max(S.z, 1e-4) + max(uSplatG.w, 0.0));
    float pw = 0.0;
    if (uSplatE.x > 0.0 && uEarthD.x > 0.0 && live > 0.0) {
        float tb, p0 = powderOf(i, max(uPartDim.x * uPartDim.y, 1.0), tb);
        pw = uSplatE.x * p0 * exp(-max(uSplatE.y - tb, 0.0) / uEarthD.x);
    }
    float at = here ? 1.0 : 0.0;
    float extAt = spread ? 1.0 / (float)nPath : at;             // (p241) its light-stopping shared by its points
    o.a = w * float4(ext * extAt, mist, K * at, m * at);
    o.b = w * at * float4(K * (V.xyz + uSplatG.xyz), pw);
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
