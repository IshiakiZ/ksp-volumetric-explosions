// (p235, 2026-12-18, Tune.SeaFoamField) A blast at sea's parcels (sprayparts.comp) that came down on the sea since the foam was
// last laid, each laid in the sea's foam field (SeaFoam.cs, seafoam.comp) where it came down: its water, weighted by how fast it
// came down (sprayparts.comp keeps that in its S.z, and when, in S.w, once it is back in the sea), as kg a square metre.
// (p235b, 12-19, Tune.SeaFoamLand) A parcel is a cloud of drops metres across by the time it comes down, spread the more the
// farther it flew (its drops slowed by the air each as its size lets it), and what it churns is as wide: its water is laid as a
// round spot, a Gaussian whose sigma is uFoamLand.y of how far out from the charge it came down, no less than uFoamLand.x and
// no more than uFoamLand.z, m. Laid in a point (shared among the four texels round it), session 526's field came out as salt:
// flecks a texel wide. Two triangles a parcel over its spot three sigmas each way, added up where they fall (the pass blends
// by adding), into the field's room of what is laid this step. Written for Direct3D 11 by hand as spraysplat.hlsl is.
Texture2D uP;
Texture2D uS;
float4 uPartDim;        // x parcels a row, y rows
float4 uFoamAt;         // xyz the sea's surface over the charge (the parcels' frame, m), w the field's side, m
float4 uFoamE;          // xyz east (the frame's ways), w the field's texels across
float4 uFoamN;          // xyz north
float4 uFoamMid;        // xy the field's middle from the sea over the charge, m (east, north)
float4 uFoamT;          // x s since the blast the parcels were last laid at, y now
float4 uFoamLand;       // (p235b) x the least sigma of a parcel's spot, m, y its share of how far out it came down, z the most, m
struct VOut { float4 pos : SV_Position; float4 a : TEXCOORD0; };

static const float PI = 3.14159265;

VOut vert(uint id : SV_VertexID)
{
    VOut o;
    o.pos = float4(2.0, 2.0, 0.5, 1.0);                  // (out of sight: clipped)
    o.a = float4(0.0, 0.0, 0.0, 1.0);
    uint per = (uint)max(uPartDim.x, 1.0);
    uint i = id / 6u, k = id - 6u * i;
    int2 px = int2((int)(i % per), (int)(i / per));
    if (px.y >= (int)uPartDim.y) return o;
    float4 P = uP.Load(int3(px, 0));
    if (!(P.w < 0.0)) return o;                          // flying, or not thrown yet
    float4 S = uS.Load(int3(px, 0));
    if (!(S.w < -0.5) || !(S.z > 0.0)) return o;         // gone without coming down on the sea (mist, or never thrown)
    float tl = -S.w - 1.0;
    if (!(tl > uFoamT.x && tl <= uFoamT.y)) return o;    // laid already, or not this step's
    float3 d = P.xyz - uFoamAt.xyz;
    float2 xc = float2(dot(d, uFoamE.xyz), dot(d, uFoamN.xyz));      // m from the sea over the charge (east, north)
    float2 x = xc - uFoamMid.xy;                                       // from the field's middle
    float side = max(uFoamAt.w, 1e-3);
    float least = max(uFoamLand.x, 1e-3);
    float sg = clamp(uFoamLand.y * length(xc), least, max(uFoamLand.z, least));
    float R = 3.0 * sg;
    // the corner: a square three sigmas each way round it (two triangles; the pass culls nothing)
    float2 c = float2(k == 1u || k == 2u || k == 4u ? 1.0 : -1.0, k == 2u || k == 4u || k == 5u ? 1.0 : -1.0);
    float2 g = (x + c * R) / side + 0.5;                 // 0 to 1 across the field, texel (i, j)'s middle at (i + 0.5) / N
    o.pos = float4(g.x * 2.0 - 1.0, 1.0 - g.y * 2.0, 0.5, 1.0);
    o.a = float4(c * R, S.z / (2.0 * PI * sg * sg), sg);
    return o;
}
float4 frag(VOut i) : SV_Target0
{
    float sg = max(i.a.w, 1e-3);
    return float4(i.a.z * exp(-dot(i.a.xy, i.a.xy) / (2.0 * sg * sg)), 0.0, 0.0, 0.0);
}
