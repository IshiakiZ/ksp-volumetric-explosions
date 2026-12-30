// (p222, Tune.SeamHeld, session 501) Where this window took a window of another frame's state through a seam this frame
// (p202's band, p202b's deep rule: Window.TakeBand, and TakeAcross with an inset), that window owns the place and steps
// it; this one holds a copy until its next takes, as it holds a finer window's (taken.glsl). Its step leaves the copy as
// taken (react.comp): nothing burnt or made there, its swelling what the copied wind's divergence says. Before, each of
// two joined windows burnt the other's copy again and made a lent burst's gas in it every step (only a finer window's
// copy was held), and where the deep rule's seam ran through a fireball, as round a blast in the air beside the climb's
// trail windows, the two winds no longer met at the seam: a sheet of swelling along it and jets of 300 to 590 m/s out of
// the fire (session 500). Up to three partners (FluidSim.NoteSeam), each as across.comp's wind take has it: this
// window's wind-cell point q is the partner's m = uSeamXAt + uSeamXAx q.x + uSeamXAy q.y + uSeamXAz q.z (its wind cells),
// uSeamXN its size (w: the height in its cells over which the wind is not taken, MarginUp under its top), uSeamXInLo and
// uSeamXInHi how far inside its faces m must lie, uSeamXBandLo and uSeamXBandHi this window's band, uSeamXF = (1 drawn in
// front: taking in its band and past it where the partner lies deeper; 1 the deep rule; this window on the ground; the
// partner on the ground).
uniform int uSeamCount;
uniform vec3 uSeam0At, uSeam0Ax, uSeam0Ay, uSeam0Az, uSeam0InLo, uSeam0InHi, uSeam0BandLo, uSeam0BandHi;
uniform vec4 uSeam0N, uSeam0F;
uniform vec3 uSeam1At, uSeam1Ax, uSeam1Ay, uSeam1Az, uSeam1InLo, uSeam1InHi, uSeam1BandLo, uSeam1BandHi;
uniform vec4 uSeam1N, uSeam1F;
uniform vec3 uSeam2At, uSeam2Ax, uSeam2Ay, uSeam2Az, uSeam2InLo, uSeam2InHi, uSeam2BandLo, uSeam2BandHi;
uniform vec4 uSeam2N, uSeam2F;
// (across.comp's depthOf: how many of its cells in from its faces a point lies; both on the ground, their sides alone)
float seamDepth(vec3 p, vec3 n, bool ground, bool both) {
    vec3 d = min(p, n - p);
    if (both) return min(d.x, d.z);
    if (ground) d.y = n.y - p.y;
    return min(min(d.x, d.y), d.z);
}
bool seamOne(vec3 q, vec3 dn, vec3 at, vec3 ax, vec3 ay, vec3 az, vec4 sn, vec3 inLo, vec3 inHi, vec3 bLo, vec3 bHi, vec4 f) {
    vec3 m = at + ax * q.x + ay * q.y + az * q.z;
    if (any(lessThan(m, inLo)) || any(greaterThan(m, sn.xyz - inHi)) || m.y > sn.w) return false;
    bool deep = f.y > 0.5, own = f.z > 0.5, other = f.w > 0.5;
    float dOwn = seamDepth(q, dn, own, own && other), dOther = seamDepth(m, sn.xyz, other, own && other);
    if (f.x > 0.5) {
        // (drawn in front: across.comp's keepsOwn, its own past the band where it lies as deep)
        bool past = all(greaterThan(q, bLo)) && all(lessThan(q, dn - bHi));
        return !(past && (!deep || dOwn >= dOther));
    }
    // (behind: across.comp's inSrc, the front one's past its band where that one lies as deep)
    return !deep || dOther >= dOwn;
}
// (from which partners the wind cell whose middle is q is taken, of a window dn wind cells in size: 1, 2 and 4, added up)
int seamsAt(vec3 q, vec3 dn) {
    int s = 0;
    if (uSeamCount > 0 && seamOne(q, dn, uSeam0At, uSeam0Ax, uSeam0Ay, uSeam0Az, uSeam0N, uSeam0InLo, uSeam0InHi, uSeam0BandLo, uSeam0BandHi, uSeam0F)) s += 1;
    if (uSeamCount > 1 && seamOne(q, dn, uSeam1At, uSeam1Ax, uSeam1Ay, uSeam1Az, uSeam1N, uSeam1InLo, uSeam1InHi, uSeam1BandLo, uSeam1BandHi, uSeam1F)) s += 2;
    if (uSeamCount > 2 && seamOne(q, dn, uSeam2At, uSeam2Ax, uSeam2Ay, uSeam2Az, uSeam2N, uSeam2InLo, uSeam2InHi, uSeam2BandLo, uSeam2BandHi, uSeam2F)) s += 4;
    return s;
}
// (session 624, Tune.SeamWhole) 1 = held only where every cell beside it is the same partner's too. A cell at the seam has
// the partner's wind on some of its faces and this window's own on the others, and what lies between them is the two
// windows' jump, not the gas's swelling. Held as swelling it was what the step's solve was asked for, in both windows, so
// nothing ever took it back: a sheet along the seam that blew air out of nothing, with as much smoke to the kilogram as
// lay there, for as long as the windows stood. A cell at the seam is worked out as this window's own: it swells by what it
// holds, and the solve closes the jump.
uniform int uSeamWhole;
bool seamHeld(vec3 q, vec3 dn) {
    int mine = seamsAt(q, dn);
    if (mine == 0) return false;
    if (uSeamWhole != 1) return true;
    for (int k = 0; k < 6; k++) {
        vec3 n = q + (k == 0 ? vec3(1.0, 0.0, 0.0) : k == 1 ? vec3(-1.0, 0.0, 0.0) : k == 2 ? vec3(0.0, 0.0, 1.0) : k == 3 ? vec3(0.0, 0.0, -1.0) : k == 4 ? vec3(0.0, 1.0, 0.0) : vec3(0.0, -1.0, 0.0));
        if (any(lessThan(n, vec3(0.0))) || any(greaterThan(n, dn))) continue;
        if (seamsAt(n, dn) != mine) return false;
    }
    return true;
}
