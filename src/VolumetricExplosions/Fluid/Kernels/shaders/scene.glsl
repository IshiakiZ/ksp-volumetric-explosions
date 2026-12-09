// Scene shared by the real-time renderer and the reference path tracer, so the two are comparable pixel for pixel.
// Absolute photometric units: cd/m2 for radiance, lux for irradiance.
uniform sampler3D uO;                  // optical volume: (extinction, absorption, dust extinction [1/m], absorption x T excess kK/m)
uniform sampler2D uBB;                 // blackbody luminance RGB vs temperature
uniform ivec2 uRes;
uniform vec3 uCamPos, uCamR, uCamU, uCamF;
uniform float uTanHalf;
uniform vec3 uBox;
uniform vec3 uSunDir, uSunE;           // direction to the sun, sun irradiance RGB
uniform vec3 uSkyZen, uSkyHor;         // sky luminance at zenith and horizon
uniform vec3 uGroundAlb;
uniform float uGroundY;                // height of the ground in window coordinates (0: the window stands on it)
uniform vec3 uDustTint;
uniform float uG1, uG2, uGMix;         // two-lobe Henyey-Greenstein phase function
uniform vec2 uBBRange;
uniform float uTAmb;
uniform int uFrame;
const float PI = 3.14159265;
const float HAZE = 60000.0;            // e-folding distance of ground haze, metres

float hg(float c, float g) { float d = 1.0 + g * g - 2.0 * g * c; return (1.0 - g * g) / (4.0 * PI * d * sqrt(d)); }
float phase(float c) { return mix(hg(c, uG1), hg(c, uG2), uGMix); }
vec3 skyBase(vec3 d) { return mix(uSkyHor, uSkyZen, pow(clamp(d.y, 0.0, 1.0), 0.42)); }
vec3 sky(vec3 d) {
    float cs = max(dot(d, uSunDir), 0.0);
    return skyBase(d) + uSunE * (0.012 * pow(cs, 24.0) + 0.25 * pow(cs, 600.0)) / PI;   // aureole (view rays only)
}
vec3 blackbody(float T) { return texture(uBB, vec2((T - uBBRange.x) / (uBBRange.y - uBBRange.x), 0.5)).rgb; }
float hotK(vec4 o) { return uTAmb + (o.g > 1e-9 ? 1000.0 * o.a / o.g : 0.0); }          // temperature of what glows here, K
float albedo(vec4 o) { return o.r > 1e-9 ? clamp(1.0 - o.g / o.r, 0.0, 1.0) : 1.0; }
vec3 tintOf(vec4 o) { return mix(vec3(1.0), uDustTint, o.r > 1e-9 ? clamp(o.b / o.r, 0.0, 1.0) : 0.0); }
vec3 albedoRGB(vec4 o) { return albedo(o) * tintOf(o); }
vec3 scatRGB(vec4 o) { return max(o.r - o.g, 0.0) * tintOf(o); }                       // scattering coefficient per channel
vec3 absRGB(vec4 o) { return vec3(o.g) + max(o.r - o.g, 0.0) * (vec3(1.0) - tintOf(o)); }  // absorption per channel
vec3 cameraRay(vec2 pixel) {
    vec2 ndc = pixel / vec2(uRes) * 2.0 - 1.0;
    float aspect = float(uRes.x) / float(uRes.y);
    return normalize(uCamF + uCamR * ndc.x * uTanHalf * aspect + uCamU * ndc.y * uTanHalf);
}
bool boxHit(vec3 ro, vec3 rd, out float t0, out float t1) {
    vec3 inv = 1.0 / rd;
    vec3 ta = -ro * inv, tb = (uBox - ro) * inv;
    vec3 tmn = min(ta, tb), tmx = max(ta, tb);
    t0 = max(max(tmn.x, tmn.y), max(tmn.z, 0.0));
    t1 = min(tmx.x, min(tmx.y, tmx.z));
    return t1 > t0;
}
