// (p266, Tune.FireAges, 2026-12-29) The face of a fire is patches of all ages. skin.glsl's balance says how much a fire's face gives away on the mean;
// by itself it draws a smooth ball in one orange. A real one is bright cells with dark folds between them: a patch of soot comes up fresh from inside, as
// hot as the gas there, and cools by its own light until the next eddy turns it under. Left alone for a time t it cools as dT/dt = -T^4: T = Tg (1 + 3 b
// t/tm)^(-1/3), b being the balance's own number and tm the mean time between two renewals. Ages in a turbulent face are spread lognormally, by a factor
// of e or so (measured on water and in channels). With a spread of .9 to 1 the patches together radiate what the balance says, to a few hundredths
// (card/skinages.py), so there is nothing to set. The folds are where the lumps' own creases run: the tops of the billows are what has just come up.
// By how far the face has fallen below its gas the contrast goes: a burst's first tenths are white all over, a second on it is yellow, orange and
// brown at once, and at the end a dark crust with bright cracks.
uniform float uFireAges;               // the ages' spread (the logarithm's standard deviation); 0: one heat all over, the balance's
// how far a face of this heat (T, K) has fallen below its gas's, 0 to 1. w: skin.glsl's uSkin.x over the speed of the eddies there; opaque: 1 - e^(-4 k h)
float skinLost(float T, float w, float opaque) {
    float t = T * 1e-3;
    t *= t;
    return min(w * t * t * opaque, 0.6);
}
// the heat of a patch whose age lies n spreads over the middle one (T, K: the balance's heat; p: skinLost)
float skinAged(float T, float p, float n) {
    float x = 1.0 - p, b = p / (x * x * x * x);
    return T / x * pow(1.0 + 3.0 * b * exp(uFireAges * (n - 0.5 * uFireAges)), -1.0 / 3.0);
}
