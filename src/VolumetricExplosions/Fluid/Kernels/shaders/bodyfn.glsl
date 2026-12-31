// (session 613, 2026-12-28) The trail a climbing rocket leaves, as one body (Body.cs): no simulated air holds it. It is a chain of
// pieces along its way, each a stretch of column whose radius, smoke and light run evenly from end to end; its middle stands aside
// and it swells by a table along it (uRow), and its face is pushed out by rounded lumps on rounded lumps, four sizes of them each half
// the last. The lumps stand in the air their smoke was laid in and none of them ever slides or grows: as the trail widens its face
// runs out through them, the smallest go under and larger ones come out, as in the real thing, whose eddies join.
// (Laid along the trail in its own radii, as the tubes' map is, they slide along it as it widens; drawn from simulated air of eight
// metres' cells a small booster's trail came apart into round puffs: METHOD.md, session 613.)
uniform sampler2D uPiece;                // a row a piece, fifteen texels:
                                         // 0 its older end A from the camera (m), and its radius there; 1 its newer end B
                                         // 2 the plane it ends on at A (the way along the trail), and where A lies in uRow: texels along, and 4096 for each row down; 3 at B
                                         // 4 where in the air A's smoke was laid (the trail's own axes, m, whole turns of 2048 left out), and how much light a metre of the smoke holds back there; 5 B
                                         // 6 the way across the trail at A its wandering is reckoned from, and there soot's share and twice how many sixteenths of the rest are a solid motor's; 7 at B
                                         // 8 the sun's light, and how soft its face is at A (radii); 9 the sky's, and at B; 10 the ground's, and how much of it is to be seen at A; 11 the way up, and at B
uniform sampler2D uRow;                  // a row a trail, along it from its newest end: how far its middle stands aside (x, y: radii), how wide it is there (z: radii), how far its lumps have grown out (w)
uniform sampler2D uDomes;                // the lumps: 128 slices of 130 by 130 (a rim of a texel round each), sixteen a row: r rounded domes, g the next slice's
uniform vec4 uRowPar;                    // x how many texels wide uRow is, y how many rows it has
uniform vec3 uAxX;                       // the trail's own axes in the game's world
uniform vec3 uAxY;
uniform vec3 uAxZ;
uniform vec4 uSkin;                      // x how high the puffs stand, of their size, y how far out anything of it may reach (radii), z how far over the radius its highest puffs may, w and its face on the whole does
uniform vec4 uBill;                      // x the largest puffs' size (radii), y how their height falls with their size (its power), z the least puff drawn (pixels)
const int SIZES = 6;                     // how many sizes of puffs
vec3 gA;
vec3 gB;
vec3 gNa;
vec3 gNb;
vec3 gXa;
vec3 gXb;
vec3 gYa;
vec3 gYb;
vec3 gAirA;
vec3 gAirB;
vec3 gAx;
vec2 gR;                                 // (each pair: at A, at B)
vec2 gTurn;
vec2 gK;
vec2 gSoot;
vec2 gMotor;
vec2 gSoft;
float gRowV;                             // (its trail's row in uRow)
float gU;                                // where along the piece the last place asked for lies
float gSoftAt;
float gSure;                             // 1: the last place asked for (outOf) was looked at in full, 0: the answer is only what it is out by at least
void piece(int s) {
    vec4 a = texelFetch(uPiece, ivec2(0, s), 0), b = texelFetch(uPiece, ivec2(1, s), 0);
    gA = a.xyz; gB = b.xyz; gR = vec2(a.w, b.w);
    a = texelFetch(uPiece, ivec2(2, s), 0); b = texelFetch(uPiece, ivec2(3, s), 0);
    gNa = a.xyz; gNb = b.xyz;
    float row = floor((a.w + 0.25) / 4096.0);
    gTurn = vec2(a.w, b.w) - 4096.0 * row; gRowV = (row + 0.5) / uRowPar.y;
    a = texelFetch(uPiece, ivec2(4, s), 0); b = texelFetch(uPiece, ivec2(5, s), 0);
    gAirA = a.xyz; gAirB = b.xyz; gK = vec2(a.w, b.w);
    a = texelFetch(uPiece, ivec2(6, s), 0); b = texelFetch(uPiece, ivec2(7, s), 0);
    gXa = a.xyz; gXb = b.xyz; gMotor = floor(0.5 * vec2(a.w, b.w)); gSoot = vec2(a.w, b.w) - 2.0 * gMotor; gMotor *= 0.0625;
    gSoft = vec2(texelFetch(uPiece, ivec2(8, s), 0).w, texelFetch(uPiece, ivec2(9, s), 0).w);
    vec3 ab = gB - gA;
    gAx = ab / max(length(ab), 1e-3);
    gYa = cross(gNa, gXa); gYb = cross(gNb, gXb);
}
// How far along the piece a place lies, by its distances from the planes it ends on (a look toward the sun may go on past its end: there it
// runs on as it did, so that the next piece's places are told the same)
float alongAt(vec3 P) {
    float a = dot(P - gA, gNa), b = dot(gB - P, gNb);
    return clamp(a / max(a + b, 1e-4), -1.0, 2.0);
}
vec4 rowAt(float u) {
    return textureLod(uRow, vec2(clamp(mix(gTurn.x, gTurn.y, u) + 0.5, 0.5, uRowPar.x - 0.5) / uRowPar.x, gRowV), 0.0);
}
vec3 middleAt(float u, vec4 row, float R) {
    return mix(gA, gB, u) + R * (row.x * mix(gXa, gXb, u) + row.y * mix(gYa, gYb, u));
}
// The lumps' picture at q (it repeats with every whole number): domes, by one lookup, the next slice's beside each slice's
float domesAt(vec3 q) {
    vec3 p = fract(q) * 128.0;
    float z = p.z < 0.5 ? p.z + 127.5 : p.z - 0.5, z0 = min(floor(z), 127.0), row = floor((z0 + 0.5) / 16.0);
    vec2 v = textureLod(uDomes, (vec2(z0 - 16.0 * row, row) * 130.0 + 1.0 + p.xy) / vec2(2080.0, 1040.0), 0.0).rg;
    return mix(v.x, v.y, z - z0);
}
// (session 630, 2026-12-30) The face is round puffs on round puffs: balls of many sizes with gaps between them (ClimbTrail.MakePuffs), each size half the last. Until then it was one skin of
// domes packed without a gap, their tops all but level, and the whole column swelled all the way round: a tube of whipped cream, as a player said. Measured against photographs of the shuttle's
// launches (trail/realrough.py: the edge strays by .035 of its radius over half a radius, .05 over one, .06 over two; ours by .006, .06, .08) and by eye beside them (trail/side.py, near.py).
// f: how far a place is out of the bare column's face, radii. fine: the least size drawn, of the radius (smaller ones stand for their mean, or the trail would grow thinner the farther off it is seen)
const float MEAN = 0.52;                 // the puffs' mean height, cells, their gaps filled up as here
const float OUT = 0.25;                  // how far over the trail's radius the face lies on the whole, radii
const float INWARD = 0.35;               // how much of the way in to the bare column a place's largest puffs are looked up, and how much more each smaller size's: a ball in the air stands out as a longer one, and none hangs free beside the trail
const float MORE = 0.15;
const float FLOOR = 0.35;                // no gap between them deeper than this, and its bottom round
const float FACE = 1.18;                 // where its face lies on the whole, radii: the smooth column that stands for the rest of it where it is not looked at (by 1, as at first, what lay outside that had no smoke over it and stood lit beside the dark, with a torn edge between)
const float LIMIT = 0.85;                // none stands farther over the trail's radius than so many radii: what holds the trail in holds it in truly
float puffsOver(vec3 at, vec3 in_, float R, float fine) {
    float big = R * uBill.x, m = ceil(log2(big) + 0.5) - 1.0, sum = 0.0;
    for (int k = 0; k < SIZES; k++) {
        float n = m - float(k), size = exp2(n), x = size / big;
        float has = 1.0 - smoothstep(0.707, 1.414, x), w = smoothstep(0.5, 1.5, x * uBill.x / max(fine, 1e-4) * 0.8), h = MEAN;
        if (has * w > 0.001) {
            vec3 q = (at - in_ * min(INWARD + MORE * float(k), 0.8)) / (4.0 * size) + fract(vec3(0.37, 0.71, 0.13) * (n + 64.0));
            float turn = n + 63.0 - 3.0 * floor((n + 63.0) / 3.0);
            if (turn > 1.5) q = q.zxy;
            else if (turn > 0.5) q = q.yzx;
            float d = domesAt(q) - FLOOR;
            h = mix(MEAN, FLOOR + 0.5 * (d + sqrt(d * d + 0.01)), w);
        }
        sum += uSkin.x * uBill.x * has * x * pow(x, uBill.y) * (h - MEAN);
    }
    sum += OUT;
    return sum < LIMIT - 0.2 ? sum : LIMIT - 0.2 * exp((LIMIT - 0.2 - sum) / 0.2);
}
// How far out of the smoke's face a place is, in radii of the trail there (less than nothing: inside it)
float outOf(vec3 P, float fine, out float R) {
    float u = alongAt(P);
    gU = u; R = max(mix(gR.x, gR.y, u), 0.3 * min(gR.x, gR.y)); gSoftAt = mix(gSoft.x, gSoft.y, u);
    vec4 row = rowAt(u);
    vec3 e = P - middleAt(u, row, R);
    e -= dot(e, gAx) * gAx;
    float off = length(e) / R, o = off - row.z;
    gSure = 0.0;
    if (o > LIMIT + 0.02 + 0.5 * gSoftAt) return max(o - LIMIT, 0.02);
    gSure = 1.0;
    vec3 at = mix(gAirA, gAirB, u), d = P - mix(gA, gB, u);
    e *= clamp(1.0 - row.z / max(off, 1e-3), -0.5, 1.0);
    at += vec3(dot(d, uAxX), dot(d, uAxY), dot(d, uAxZ));
    return o - mix(0.25, 1.0, row.w) * puffsOver(at, vec3(dot(e, uAxX), dot(e, uAxY), dot(e, uAxZ)), R, fine);
}
