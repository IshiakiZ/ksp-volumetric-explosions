// (session 615; made by airless/fogteach.py) The light that comes out of an airless blast's white cloud by more than one way, taught on a million places in
// random such clouds, followed there photon by photon: x of the sun's, for each lux of it, 1/sr; y the share of what comes from there
// that began at the ground, when the ground is dull and lit alike all round (only for a blast on the ground).
// a: how deep the place lies toward the sun, how deep toward the middle, how thick the cloud is there (what it holds back in a metre times
// the metres from the middle), and the same times the metres over the ground (of a free blast 31): each as log2(1 + x);
// b: the cosine between the eye's ray and the way to the sun, between the way out from the middle and that to the sun, and between the way out and the ray.
vec4 airBent(vec4 x) { return 0.5 * (x + sqrt(x * x + 1.0)); }
vec2 airTold(vec4 a, vec3 b) {
    vec4 h0 = airBent(vec4(dot(a, vec4(-0.32359, -0.15462, -0.5092, -0.15093)) + dot(b, vec3(-0.49374, 0.46533, 0.22678)) + 1.9102, dot(a, vec4(0.69866, 0.29923, -0.13898, -0.32723)) + dot(b, vec3(-0.4435, -1.532, -0.14812)) + -0.21867, dot(a, vec4(0.074996, -0.13237, 0.43399, -1.0611)) + dot(b, vec3(0.040217, 0.067336, 0.23247)) + 3.302, dot(a, vec4(-0.63322, 0.0059109, -0.042099, 0.76431)) + dot(b, vec3(-0.18854, -0.84071, 1.0597)) + 1.1861));
    vec4 h1 = airBent(vec4(dot(a, vec4(0.22869, 0.25009, -0.27032, 0.10546)) + dot(b, vec3(-0.057201, -1.7084, 0.0053478)) + -0.84709, dot(a, vec4(0.11882, -0.25816, 0.23538, -0.044541)) + dot(b, vec3(-0.059279, -0.3272, -0.98015)) + 0.79236, dot(a, vec4(0.11105, 0.040114, -0.57656, 0.46048)) + dot(b, vec3(-0.20717, 0.11868, -0.084004)) + -0.35402, dot(a, vec4(-1.7889, -0.2461, -0.40139, -0.040279)) + dot(b, vec3(0.29839, 0.73551, 0.66088)) + 3.3623));
    return vec2(exp2(dot(h0, vec4(-0.44034, -0.42991, -0.45952, -0.43605)) + dot(h1, vec4(-0.65333, -0.55004, -0.062168, -0.55513)) + -0.53363), 1.0 / (1.0 + exp(-(dot(h0, vec4(0.79965, 0.50586, 0.21208, -0.1339)) + dot(h1, vec4(-0.79792, 0.11379, -2.6464, -0.2744)) + -0.27825))));
}
