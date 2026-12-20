// (Tune.BoxTakes, session 384) The vertex program of the kernels drawn over a box of a volume's cells only (pack.py
// BOXED, Kernel.RunBox): two triangles for each slice of the box, each over the box's cells in that slice's place in the
// volume's atlas (its slices side by side, uBoxN.w to a row, as glx_atlas.py lays them), put there as spraysplat.hlsl
// puts its points (Direct3D: the atlas's first row at the top). Every other kernel is drawn over the whole volume by a
// triangle over all of it (pack.py's fullscreen program); a window's hand-overs were, the whole window for every take,
// where the two windows meet in an eighth of it or less.
float4 uBoxLo;      // xyz the box's first cell in the volume drawn into
float4 uBoxN;       // xyz its cells across, w the volume's slices to a row of its atlas
float4 uBoxOut;     // xy the atlas's width and height, pixels; zw the volume's cells across x and y (a slice's width and height)
float4 vert(uint id : SV_VertexID) : SV_Position
{
    uint s = id / 6u, c = id - 6u * s;
    float z = uBoxLo.z + (float)s;
    float tiles = max(uBoxN.w, 1.0);
    float row = floor((z + 0.5) / tiles);
    float col = z - row * tiles;
    // (the slice's two triangles: corners 0 (0,0), 1 (1,0), 2 (0,1) and 3 (1,0), 4 (1,1), 5 (0,1))
    float qx = (c == 1u || c == 3u || c == 4u) ? 1.0 : 0.0;
    float qy = (c == 2u || c == 4u || c == 5u) ? 1.0 : 0.0;
    float2 pix = float2(col * uBoxOut.z + uBoxLo.x + qx * uBoxN.x, row * uBoxOut.w + uBoxLo.y + qy * uBoxN.y);
    return float4(pix.x / uBoxOut.x * 2.0 - 1.0, 1.0 - pix.y / uBoxOut.y * 2.0, 0.5, 1.0);
}
