// (session 613, Tune.Busy) The vertex program of the smoke's own passes (pack.py BLOCKS, Kernel.RunBlocks): two triangles for each slice of each block of cells that
// busywide.comp's map marks, over that block's cells in that slice's place in the volume's atlas; a block it does not mark is not drawn, and keeps the nothing the
// volume was cleared to. With uBlockN.x 0: one triangle over the whole of the volume, as every other pass is drawn.
Texture2D uBlockMap;        // the map of blocks, an atlas as every volume's
float4 uBlockN;             // xyz its blocks, w its slices to a row of its atlas
float4 uBlockOut;           // xy the atlas drawn into, pixels; zw its volume's cells across x and y (a slice's width and height)
float4 uBlockAt;            // x the volume's cells to a block, y its slices to a row of its atlas, z its slices, w 1 = by the map's second channel (react's, busywide.comp)
float4 vert(uint id : SV_VertexID) : SV_Position
{
    if (uBlockN.x < 0.5) return float4(float((id << 1) & 2) * 2.0 - 1.0, float(id & 2) * 2.0 - 1.0, 0.0, 1.0);
    uint q = id / 6u, c = id - 6u * q, e = (uint)uBlockAt.x;
    uint nx = (uint)uBlockN.x, ny = (uint)uBlockN.y, tiles = max((uint)uBlockN.w, 1u);
    uint k = q / e, s = q - k * e;                          // the block, and which of its slices
    uint row = k / nx, x = k - row * nx, z = row / ny, y = row - z * ny;
    uint tz = z / tiles, deep = z * e + s;
    float2 on = uBlockMap.Load(int3((z - tz * tiles) * nx + x, tz * ny + y, 0)).rg;
    if (deep >= (uint)uBlockAt.z || (uBlockAt.w > 0.5 ? on.g : on.r) < 0.5) return float4(2.0, 2.0, 0.5, 1.0);
    uint across = max((uint)uBlockAt.y, 1u), down = deep / across;
    // (corners 0 (0,0), 1 (1,0), 2 (0,1) and 3 (1,0), 4 (1,1), 5 (0,1), as box.hlsl's)
    float qx = (c == 1u || c == 3u || c == 4u) ? 1.0 : 0.0, qy = (c == 2u || c == 4u || c == 5u) ? 1.0 : 0.0;
    float2 pix = float2(deep - down * across, down) * uBlockOut.zw + min((float2(x, y) + float2(qx, qy)) * (float)e, uBlockOut.zw);
    return float4(pix.x / uBlockOut.x * 2.0 - 1.0, 1.0 - pix.y / uBlockOut.y * 2.0, 0.5, 1.0);
}
