// (p235, 2026-12-18, Tune.SeaFoamField) The white water a blast at sea leaves on the sea's face (its field: SeaFoam.cs,
// seafoam.comp) drawn as the camera sees it, into the picture underlay.comp lays under the smoke's (Flight.DrawEarthDots:
// what the smoke in front of the sea lets through of it is seen, as the march drew p169e's disc, view.comp uFoam*). A square
// over the field on the sea's plane, two triangles; each pixel its fresh and aged foam (the field's texels round it,
// blended), how much of the sea it whitens (1 - e^-(their sum / uFoamK.x)), in patches fixed on the water that drift with it
// (two sizes of value noise, its edge as ragged: the old disc's lace), how white by how much of it is fresh (uFoamK.yz),
// and its gaps between patches by the same (uFoamPatch.zw). Lit as a white matte face: the sun on the sea's face under the
// smoke's shadow there (its light window's sun depth, Lighting.Lv, as view.comp's foam: the true depth) and the sky's light
// on it. Not drawn where the host's scene stands in front of the sea (a ship, the craft). Into the back picture, as its light
// times its optical depth and that depth (-ln(1 - f)), what underlay.comp takes as covering f of what lies behind; or, where
// the dots hide each other (p230b, uLay.x: their light already what each sends), its light times f, let through by the
// dots over it behind the crater (their bins z and w: every dot is over the sea).
// Written for Direct3D 11 by hand as earthdots.hlsl is (pack.py: added up).
Texture2D uFoam;
Texture2D uDepth;
Texture2D uLv;
Texture2D uBins;        // (p230b) the dots' optical depth in four bins of depth (earthdots.hlsl)
float4 uLay;            // (p230b) x 1: the dots hide each other: each layer's light what it sends
float4 uLv_dim_f;       // its light window's sun depth volume: its cells across, and the slices to a row of its atlas
float4 uFoamAt;         // xyz the field's middle from the camera (the world's ways, m), w its side, m
float4 uFoamE;          // xyz east (the world's ways), w the field's texels across
float4 uFoamN;          // xyz north (the world's ways)
float4 uFoamF;          // xyz the field's middle in its light window's frame, m, w 1: that window's sun depth is given
float4 uFoamEF;         // xyz east in that frame
float4 uFoamNF;         // xyz north in that frame
float4 uLightLo;        // xyz that window's low corner (its frame, m)
float4 uLightBox;       // xyz its size, m
float4 uFoamSunF;       // (p235c) xyz the way to the sun in that frame
float4 uFoamK;         // x kg of churned water a square metre that whitens 1 - 1/e of the sea, y how white fresh foam is, z aged, w the most of the sea it covers
float4 uFoamPatch;      // x its patches' size, m, y a number of its own, z how much of the sea between them fresh foam covers (of what in them), w aged
float4 uFoamSun;        // rgb the sun's light on the sea's face under no smoke, lux (Lighting's uSunE times the sine of its height)
float4 uFoamSky;        // rgb the sky's light on the sea's face, lux (Lighting's sky over the half of the sky above it)
float4 uCamPos;         // w tan of half the picture's height
float4 uCamR;           // xyz the camera's right (the world's ways), w the picture's width over its height
float4 uCamU;           // xyz its up
float4 uCamF;           // xyz its forward, w the nearest drawn, m
float4 uDepthPar;       // x 1: the host's depth is given, y the near plane, z the far plane, m, w 1 if reversed
float4 uDepthSize;      // xy the depth's size, pixels, zw the picture's width and height, pixels
struct VOut
{
    float4 pos : SV_Position;
    float4 a : TEXCOORD0;   // xy where on the field from its middle, m (east, north), z its depth along the camera's forward, m
};
struct POut { float4 f : SV_Target0; float4 b : SV_Target1; };

static const float PI = 3.14159265;

// a volume kept as an atlas (its slices side by side, dim.w to a row: kgen.py's kAtlas), blended between its eight
// cells round uvw (the box's 0 to 1): earthdots.hlsl's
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

// value noise on the sea's plane (Dave Hoskins's hash), 0 to 1
float hash12(float2 p)
{
    float3 p3 = frac(float3(p.x, p.y, p.x) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}
float vnoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = hash12(i), b = hash12(i + float2(1.0, 0.0)), c = hash12(i + float2(0.0, 1.0)), d = hash12(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

VOut vert(uint id : SV_VertexID)
{
    VOut o;
    float h = 0.5 * uFoamAt.w;
    float2 c = float2(id == 1u || id == 2u || id == 4u ? 1.0 : -1.0, id == 2u || id == 4u || id == 5u ? 1.0 : -1.0);
    float2 x = c * h;
    float3 dw = uFoamAt.xyz + x.x * uFoamE.xyz + x.y * uFoamN.xyz;
    float zc = dot(dw, uCamF.xyz), nr = max(uCamF.w, 0.01);
    // (the smoke's picture runs from the bottom row up: earthdots.hlsl's; its depth 0 at the nearest drawn, so that the part
    // of the square behind the camera is cut off there and not at the camera itself)
    o.pos = float4(dot(dw, uCamR.xyz) / (uCamPos.w * uCamR.w), -dot(dw, uCamU.xyz) / uCamPos.w, 0.5 * (zc - nr), zc);
    o.a = float4(x, zc, 0.0);
    return o;
}

POut frag(VOut i)
{
    POut o;
    o.f = float4(0.0, 0.0, 0.0, 0.0);
    o.b = float4(0.0, 0.0, 0.0, 0.0);
    float2 x = i.a.xy;
    float z = i.a.z;
    if (z < max(uCamF.w, 0.01)) discard;
    // behind what the host drew in front of the sea: not seen (the sea's own face is in the host's depth too: so only where
    // the host's scene lies clearly short of the sea's plane, as view.comp's foam)
    if (uDepthPar.x > 0.5) {
        int2 dp = int2(i.pos.xy / max(uDepthSize.zw, 1.0) * uDepthSize.xy);
        float dd = uDepth.Load(int3(dp, 0)).r;
        bool rev = uDepthPar.w > 0.5;
        if (rev ? dd > 1e-7 : dd < 0.9999999) {
            float nf = uDepthPar.y * uDepthPar.z, span = uDepthPar.z - uDepthPar.y;
            float eye = rev ? nf / (uDepthPar.y + dd * span) : nf / (uDepthPar.z - dd * span);
            if (eye < z - (2.0 + 0.01 * z)) discard;
        }
    }
    // the field here: its texels round it, blended
    float N = max(uFoamE.w, 1.0), side = max(uFoamAt.w, 1e-3);
    float2 g = (x / side + 0.5) * N - 0.5;
    float2 g0 = floor(g), fr = g - g0;
    int2 c0 = int2(g0), top = int2((int)N - 1, (int)N - 1);
    float2 ab = float2(0.0, 0.0);
    [unroll] for (int k = 0; k < 4; k++)
    {
        int2 off = int2(k & 1, k >> 1);
        float w = (off.x == 1 ? fr.x : 1.0 - fr.x) * (off.y == 1 ? fr.y : 1.0 - fr.y);
        ab += w * max(uFoam.Load(int3(clamp(c0 + off, int2(0, 0), top), 0)).rg, 0.0);
    }
    float A = ab.x, B = ab.y, s = A + B;
    if (!(s > 1e-5)) discard;
    // in patches fixed on the water, two sizes, and its edge as ragged
    float2 p = x / max(uFoamPatch.x, 0.5) + float2(uFoamPatch.y, 0.37 * uFoamPatch.y);
    float n1 = vnoise(p), n2 = vnoise(2.7 * p + float2(0.31, 0.57));
    float cov = 1.0 - exp(-s / max(uFoamK.x, 1e-6) * exp(1.2 * (n1 - 0.5)));
    float gaps = (A * uFoamPatch.z + B * uFoamPatch.w) / s;
    float f = min(cov * lerp(gaps, 1.0, smoothstep(0.3, 0.75, 0.65 * n1 + 0.35 * n2)), uFoamK.w);
    if (!(f > 1e-4)) discard;
    float white = (A * uFoamK.y + B * uFoamK.z) / s;
    // ((session 615) not a sheet of paper: heaps and hollows of froth two metres and a half metre across, each as far as a pixel still shows it; as white as before on the mean)
    float pix = 2.0 * uCamPos.w * z / max(uDepthSize.w, 1.0) / max(abs(dot(normalize(uFoamAt.xyz + x.x * uFoamE.xyz + x.y * uFoamN.xyz), cross(uFoamE.xyz, uFoamN.xyz))), 0.05);
    float big = saturate(1.6 - pix / 1.1), small = saturate(1.6 - pix / 0.28);
    white *= 1.0 + 0.5 * big * (vnoise(x / 2.3 + float2(7.3, 1.9)) - 0.5) + 0.35 * small * (vnoise(x / 0.6 + float2(3.1, 9.7)) - 0.5);
    // the sun on it under the smoke's shadow there, and the sky. (p235c) Beyond the window's sides too: its sun depth where
    // the way from here to the sun enters the window, the smoke in it shading the sea round it as well (no smoke outside it
    // counted, as within it). Until 2026-12-19 only the sea under the window was shaded, so that the column's shadow on the
    // foam ended in a straight line where the window's side met the sea (session 527's s100, way b, 4 to 12 s).
    float sunT = 1.0;
    if (uFoamF.w > 0.5) {
        float3 fp = uFoamF.xyz + x.x * uFoamEF.xyz + x.y * uFoamNF.xyz;
        float3 lo = uLightLo.xyz, hi = uLightLo.xyz + uLightBox.xyz;
        float3 sd = uFoamSunF.xyz;
        sd = (step(0.0, sd) * 2.0 - 1.0) * max(abs(sd), 1e-5);
        float3 ta = (lo - fp) / sd, tb = (hi - fp) / sd;
        float3 t0 = min(ta, tb), t1 = max(ta, tb);
        float tin = max(max(t0.x, t0.y), max(t0.z, 0.0)), tout = min(min(t1.x, t1.y), t1.z);
        if (tin <= tout) sunT = exp(-max(atlasAt(uLv, uLv_dim_f, (fp + tin * sd - lo) / max(uLightBox.xyz, 1e-3)).r, 0.0));
    }
    float3 Lf = white / PI * (uFoamSun.rgb * sunT + uFoamSky.rgb);
    float t = -log(1.0 - f);
    if (uLay.x > 0.5) {
        float4 bn = max(uBins.Load(int3(int2(i.pos.xy), 0)), 0.0);
        o.b = float4(Lf * f * exp(-(bn.z + bn.w)), t);
    }
    else o.b = float4(Lf * t, t);
    return o;
}
