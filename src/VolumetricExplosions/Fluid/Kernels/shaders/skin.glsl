// (p265, Tune.FireSkin, 2026-12-29) How hot the face of a fire is. What is seen of a fireball, and what it radiates by, is the outermost few decimetres
// of its soot: a skin that gives its heat away as light, and gets it back from the gas behind it only as fast as that gas is stirred. A cell is metres
// wide and holds the heat of the gas behind: 2,370 K at the face of a Kerbal X's fireball a second after the blast, 3 million cd/m2, a hundred times a
// white thing in the sun. So it was a white ball without a feature for two seconds, its rim the cells'. Real ones photograph orange by day: 270 to 370
// kW/m2 from their face, 1,470 to 1,590 K (research/02, 1.3). The skin's heat T is where the two flows of heat are even:
//     rho cp v (Tg - T) = sigma T^4 (1 - e^(-4 k h)),     v = C u' (d / h)^(1/3)
// v being the speed of eddies as large as the skin is deep (d, .3 m), by Kolmogorov's law from that of the eddies a wind cell across (u', sgs.comp). In
// the burst itself, torn apart at a hundred metres a second, the face is near its gas's own heat, white and yellow; a second on it is orange. A thin
// flame gives little away for the heat it holds and stays near its own (the last factor).
// uSkin: x sigma / (rho cp T C (d / h)^(1/3)), for heats in thousands of kelvins (0: the gas's own heat, as until now), y the least u' counted, m/s,
// z four smoke cells' width, m, w 1: the fire loses its heat by its skin too (react.comp)
uniform vec4 uSkin;
// the skin's heat as a share of its gas's (Tg, K), stirred so fast (m/s), taking up so much light a metre (a)
float skinOf(float Tg, float stir, float a) {
    float t = Tg * 1e-3;
    float b = uSkin.x * t * t * t * t / max(stir, uSkin.y) * (1.0 - exp(-uSkin.z * a));
    float x = pow(1.0 + b, -0.3);
    x -= (b * x * x * x * x + x - 1.0) / (4.0 * b * x * x * x + 1.0);
    x -= (b * x * x * x * x + x - 1.0) / (4.0 * b * x * x * x + 1.0);
    return clamp(x, 0.0, 1.0);
}
