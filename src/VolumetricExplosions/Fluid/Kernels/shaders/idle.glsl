// (session 614, Tune.BusyTight) The cubes of four smoke cells a side a pass has nothing to do in (busywide.comp's map): in a block that is drawn (blocks.hlsl) as many as
// seven of its eight. What is written there is nothing, as in a block not drawn: kgen.py sets every output to that before a kernel runs.
uniform sampler3D uBusyMap;
uniform float uBusyOn;          // 1 = there is a map of this step
int busyBits(ivec3 h) { return int(texelFetch(uBusyMap, h / 2, 0).IDLE_OF + 0.5); }     // (h: the cube, a smoke cell's place over four)
bool idleCube(ivec3 h) {
    if (uBusyOn < 0.5) return false;
    ivec3 o = h - 2 * (h / 2);
    return ((busyBits(h) >> (o.x + 2 * o.y + 4 * o.z)) & 1) == 0;
}
