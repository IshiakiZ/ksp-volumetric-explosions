// (p206, Tune.CopySwell, session 408) Where this window holds a copy of a finer window's air this step: up to three boxes of
// its wind cells (FluidSim.NoteTaken, from Window.TakeFrom and TakeAcross), each the cells wholly inside the finer window and
// under the MarginUp cells below its top in which this window keeps its own wind. There the finer window burns and swells:
// this one's step leaves the copy as taken (react.comp), and its swelling there is what the copied wind's divergence says,
// the finer window's own as its last solve left it. holdsum.comp leaves those cells out of the hold's block sums, as
// react.comp leaves them out of its take-back (a block the copy's edge cuts gives back what its other cells made).
uniform int uTakenN;
uniform vec3 uTaken0Lo, uTaken0Hi, uTaken1Lo, uTaken1Hi, uTaken2Lo, uTaken2Hi;     // a wind cell's middle p: lo <= p < hi
bool takenAt(vec3 p) {
    if (uTakenN > 0 && all(greaterThanEqual(p, uTaken0Lo)) && all(lessThan(p, uTaken0Hi))) return true;
    if (uTakenN > 1 && all(greaterThanEqual(p, uTaken1Lo)) && all(lessThan(p, uTaken1Hi))) return true;
    if (uTakenN > 2 && all(greaterThanEqual(p, uTaken2Lo)) && all(lessThan(p, uTaken2Hi))) return true;
    return false;
}
