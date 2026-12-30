// (session 614) The vertex program of what is drawn round a few small things in a volume (pack.py PIECES, Kernel.RunPieces): two triangles for each slice of each
// piece's box of cells, three of its radii round the stretch it went in the step (brands.comp lays nothing farther off), put in that slice's place in the volume's atlas
// as box.hlsl puts its own. A piece's place is read where brands.comp reads it, in kParams. Until then the whole volume was drawn over for them, 0.3 ms for a dozen
// burning bits.
Texture2D kParams;
float4 uPieces;     // x how many pieces, y the slices the deepest box has, z a cell's size (m), w the volume's slices to a row of its atlas
float4 uPieceVol;   // xyz the volume's cells
float4 uPieceOut;   // xy the atlas's width and height, pixels
float4 vert(uint id : SV_VertexID) : SV_Position
{
    uint deep = max((uint)uPieces.y, 1u), q = id / 6u, c = id - 6u * q, k = q / deep, s = q - k * deep;
    float4 a = kParams.Load(int3(k, 11, 0)), b = kParams.Load(int3(k, 12, 0));
    float3 lo = max(floor((min(a.xyz, b.xyz) - 3.0 * a.w) / uPieces.z), 0.0), hi = min(ceil((max(a.xyz, b.xyz) + 3.0 * a.w) / uPieces.z), uPieceVol.xyz);
    float z = lo.z + (float)s;
    if (k >= (uint)uPieces.x || z >= hi.z || hi.x <= lo.x || hi.y <= lo.y) return float4(2.0, 2.0, 0.5, 1.0);
    float row = floor((z + 0.5) / uPieces.w), col = z - row * uPieces.w;
    // (corners 0 (0,0), 1 (1,0), 2 (0,1) and 3 (1,0), 4 (1,1), 5 (0,1), as box.hlsl's)
    float2 at = float2((c == 1u || c == 3u || c == 4u) ? hi.x : lo.x, (c == 2u || c == 4u || c == 5u) ? hi.y : lo.y);
    float2 pix = float2(col, row) * uPieceVol.xy + at;
    return float4(pix.x / uPieceOut.x * 2.0 - 1.0, 1.0 - pix.y / uPieceOut.y * 2.0, 0.5, 1.0);
}
