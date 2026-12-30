// (0.14.4) What lies in the air between the camera and the smoke it sees: view.comp over the windows' smoke, trails.comp and body.comp
// over the trails drawn alone (AirBetween.cs hands the numbers).
// The air itself, as the game has it over the hills behind: it takes some of the light out, the more of its blue, and puts in the
// sky's own, so that black smoke nine kilometres off is blue-grey, as the buildings beside it are, and not black (session 603).
uniform vec4 uAirPar;                  // x its density at sea level over the Earth's (0: none drawn), y the height it thins to 1/e in, z the camera's height over the sea
uniform vec3 uAirUp;                   // up, in this pass's frame
uniform vec3 uAirBeta;                 // what a metre of the Earth's air at sea level takes out, by colour
uniform vec3 uAirLight;                // the light of so much air that nothing shows through
// And the weather in it, rain, snow, fog and dust: Natural Light's veil, by its own numbers, which it hands to every shader, and the same
// sums (tools/shaderpack/veil.glsl). The game's picture has it over all that lies behind the smoke, and the clouds and the sea take it over
// their own distance; the smoke took none (2026-12-28: a launch in the rain stood white and clear before a grey that had half hidden the
// sheds beyond it, and in fog where the pad's own tower was lost the cloud beside it was not).
uniform vec4 uVeil;                    // x the light lost in each metre (0: none), y its top over the camera (m; under nought: the camera is over it), z how soon it thins out above that (m), w how strongly it throws light forward
uniform vec3 uVeilTo;                  // towards the sun, in this pass's frame
uniform vec3 uVeilLight;               // its own light, from all round
uniform vec4 uVeilSun;                 // rgb what the sun adds to it looking straight at the sun; w how much of the sunlight its top throws back up
// how much of what lies t metres along rd shows through the air between, by colour
vec3 airLeft(vec3 rd, float t) {
    float z0 = max(uAirPar.z, 0.0), z1 = max(z0 + t * dot(rd, uAirUp), 0.0), dz = z1 - z0;
    float e0 = exp(-z0 / uAirPar.y), e1 = exp(-z1 / uAirPar.y);
    float mean = abs(dz) > 0.02 * uAirPar.y ? uAirPar.y * (e0 - e1) / dz : 0.5 * (e0 + e1);
    return exp(-uAirBeta * (uAirPar.x * t * mean));
}
// how far through the weather those t metres go: x as so many metres of it as thick as it is under its top, y the metres under its top
vec2 veilWay(vec3 rd, float t) {
    float s = max(uVeil.z, 1.0), h0 = -uVeil.y, h1 = h0 + t * dot(rd, uAirUp), dh = h1 - h0;
    if (abs(dh) < 0.02 * s) return vec2(t * exp(-max(0.5 * (h0 + h1), 0.0) / s), h0 < 0.0 ? t : 0.0);
    float g0 = min(h0, 0.0) + s * (1.0 - exp(-max(h0, 0.0) / s)), g1 = min(h1, 0.0) + s * (1.0 - exp(-max(h1, 0.0) / s));
    return vec2(g1 - g0, min(h1, 0.0) - min(h0, 0.0)) * (t / dh);
}
// smoke's light with all that before it: L its light, hides how much of what is behind it does, t how far off it is along rd
vec3 airOver(vec3 L, float hides, vec3 rd, float t) {
    if (uAirPar.x > 0.0) {
        vec3 left = airLeft(rd, t);
        L = L * left + hides * (1.0 - left) * uAirLight;
    }
    if (uVeil.x > 0.0) {
        vec2 way = veilWay(rd, t);
        float left = exp(-uVeil.x * way.x), g = clamp(uVeil.w, 0.0, 0.95), c = dot(rd, uVeilTo);
        float lobe = (1.0 - g) * (1.0 - g) / pow(max(1.0 + g * g - 2.0 * g * c, 0.0001), 1.5) * (1.0 - g * g) / (1.0 + g);
        float lid = uVeil.y < 0.0 ? 3.0 * uVeilSun.w * way.y / max(way.x, 0.001) : 0.0;
        L = L * left + hides * (1.0 - left) * (uVeilLight + uVeilSun.rgb * (lobe + lid));
    }
    return L;
}
// how much of a mark on the ground t metres along rd shows through it (the smoke's shadow)
float airLets(vec3 rd, float t) {
    float all = uAirPar.x > 0.0 ? airLeft(rd, t).g : 1.0;
    if (uVeil.x > 0.0) all *= exp(-uVeil.x * veilWay(rd, t).x);
    return all;
}
