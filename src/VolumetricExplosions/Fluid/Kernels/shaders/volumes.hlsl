// (session 614, 2026-12-28) Volumes kept as atlases (Atlas.cs) laid into real 3-D textures of the same cells, one to six of one shape at
// once, for the kernels that read them so (Volumes.cs): N of them, set by the packer.
Texture2D<float4> uFrom0; RWTexture3D<float4> kTo0 : register(u0);
#if N > 1
Texture2D<float4> uFrom1; RWTexture3D<float4> kTo1 : register(u1);
#endif
#if N > 2
Texture2D<float4> uFrom2; RWTexture3D<float4> kTo2 : register(u2);
#endif
#if N > 3
Texture2D<float4> uFrom3; RWTexture3D<float4> kTo3 : register(u3);
#endif
#if N > 4
Texture2D<float4> uFrom4; RWTexture3D<float4> kTo4 : register(u4);
#endif
#if N > 5
Texture2D<float4> uFrom5; RWTexture3D<float4> kTo5 : register(u5);
#endif
float4 uDim;                    // cells along x, y and z; slices to a row of the atlas
[numthreads(8, 8, 4)] void cs(uint3 id : SV_DispatchThreadID) {
    if (any(id >= uint3(uDim.xyz))) return;
    float row = floor((float(id.z) + 0.5) / uDim.w);
    int3 at = int3(int(float(id.z) - row * uDim.w) * int(uDim.x) + int(id.x), int(row) * int(uDim.y) + int(id.y), 0);
    kTo0[id] = uFrom0.Load(at);
#if N > 1
    kTo1[id] = uFrom1.Load(at);
#endif
#if N > 2
    kTo2[id] = uFrom2.Load(at);
#endif
#if N > 3
    kTo3[id] = uFrom3.Load(at);
#endif
#if N > 4
    kTo4[id] = uFrom4.Load(at);
#endif
#if N > 5
    kTo5[id] = uFrom5.Load(at);
#endif
}
