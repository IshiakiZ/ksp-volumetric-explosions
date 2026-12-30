"""Kernel generator: one source, every engine.

The prototype's kernels are GLSL compute shaders over 3-D textures. Every kernel is gather-only (an output cell is a
pure function of fetched inputs), so the same kernel can run as an ordinary FRAGMENT shader that draws a 2-D atlas of
the volume's slices. That needs no compute shaders, no geometry shaders and no 3-D render targets, which is what a
moddable game can be counted on to have:

    target "glsl_frag"  OpenGL 3.3 fragment shader over atlases   (Minecraft, any OpenGL engine, WebGL2 with small edits)
    target "hlsl_frag"  Direct3D 11 pixel shader over atlases     (Unity built-in pipeline: Kerbal Space Program)
    target "hlsl_cs"    Direct3D 11 compute shader over 3-D textures (session 614: Unity's own compute programs, tools/unityshaders/compute.py, Fluid/Volumes.cs)

An atlas lays the Z slices of an X*Y*Z grid side by side, `tiles` per row. Trilinear sampling is two hardware-bilinear
taps (one per neighbouring slice), with the texture's edge behaviour (clamp / zero border / repeat) done in the helper.
"""
import os, re, json, math
from kpre import resolve_conditionals, expand_repeats

CLAMPED = {"view.comp"}           # kernels whose compute programs read every volume clamped (its windows fade out before their faces: the same picture, a sixth the faster)
SHARE_SAMPLERS = {"view.comp"}     # kernels whose volumes all read through one sampler (Direct3D allows 16 samplers a shader)

SHADER_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "shaders")
WRAP = {"clamp": 0, "border": 1, "repeat": 2}
MIPS = 6          # mip levels kept for volumes that are sampled with a level of detail


def load(name, defines=None, seen=None):
    seen = seen if seen is not None else set()
    with open(os.path.join(SHADER_DIR, name), "r", encoding="utf-8") as f:
        src = f.read()
    def inc(m):
        n = m.group(1)
        if n in seen:
            return ""
        seen.add(n)
        return load(n, None, seen)
    src = re.sub(r'^\s*#include\s+"([^"]+)"\s*$', inc, src, flags=re.M)
    if defines:
        src = "".join(f"#define {k} {v}\n" for k, v in defines.items()) + src
    return src


def _args(src, i):
    """src[i] is '('. Returns (list of top-level args, index after the matching ')')."""
    depth, start, out = 0, i + 1, []
    for j in range(i, len(src)):
        ch = src[j]
        if ch in "([{":
            depth += 1
        elif ch in ")]}":
            depth -= 1
            if depth == 0:
                out.append(src[start:j].strip())
                return out, j + 1
        elif ch == "," and depth == 1:
            out.append(src[start:j].strip()); start = j + 1
    raise ValueError("unbalanced parentheses")


def replace_calls(src, name, fn):
    """Replace every call name(...) by fn(args) (fn may return None to leave it)."""
    out, i = [], 0
    pat = re.compile(r"(?<![A-Za-z0-9_.])" + re.escape(name) + r"\s*\(")
    while True:
        m = pat.search(src, i)
        if not m:
            out.append(src[i:]); break
        args, end = _args(src, m.end() - 1)
        rep = fn(args)
        out.append(src[i:m.start()])
        out.append(rep if rep is not None else src[m.start():end])
        i = end
    return "".join(out)


GLSL_PRELUDE = """
// ---- atlas helpers (dim.xyz = grid size, dim.w = slices per atlas row) ----
ivec2 kAtlas(ivec3 c, ivec4 dim) { return ivec2((c.z % dim.w) * dim.x + c.x, (c.z / dim.w) * dim.y + c.y); }
vec4 fetch3(sampler2D t, ivec4 dim, ivec3 c) { return texelFetch(t, kAtlas(clamp(c, ivec3(0), dim.xyz - 1), dim), 0); }
vec4 kSlice(sampler2D t, ivec4 dim, vec2 xy, int z) {
    vec2 q = clamp(xy, vec2(0.5), vec2(dim.xy) - 0.5);
    vec2 o = vec2(float((z % dim.w) * dim.x), float((z / dim.w) * dim.y));
    return textureLod(t, (o + q) / vec2(textureSize(t, 0)), 0.0);
}
vec4 tex3(sampler2D t, ivec4 dim, int wrap, vec3 uvw) {
    vec3 n = vec3(dim.xyz);
    vec3 p = uvw * n;
    if (wrap == 2) p -= floor(p / n) * n;
    float zc = p.z - 0.5, zf = floor(zc), fz = zc - zf;
    int z0 = int(zf), z1 = z0 + 1;
    float w0 = 1.0 - fz, w1 = fz;
    if (wrap == 1) {
        if (z0 < 0 || z0 >= dim.z) w0 = 0.0;
        if (z1 < 0 || z1 >= dim.z) w1 = 0.0;
        vec2 e = clamp(min(p.xy, n.xy - p.xy) + 0.5, vec2(0.0), vec2(1.0));
        w0 *= e.x * e.y; w1 *= e.x * e.y;
    } else if (wrap == 2) {
        z0 = (z0 + dim.z) % dim.z; z1 = z1 % dim.z;
    }
    z0 = clamp(z0, 0, dim.z - 1); z1 = clamp(z1, 0, dim.z - 1);
    return w0 * kSlice(t, dim, p.xy, z0) + w1 * kSlice(t, dim, p.xy, z1);
}
"""

HLSL_PRELUDE = """
// ---- GLSL names for Direct3D ----
#define vec2 float2
#define vec3 float3
#define vec4 float4
#define ivec2 int2
#define ivec3 int3
#define ivec4 int4
#define uvec3 uint3
#define mix lerp
#define fract frac
#define inversesqrt rsqrt
#define floatBitsToUint asuint
#define uintBitsToFloat asfloat
float kmod(float a, float b) { return a - b * floor(a / b); }
// ---- atlas helpers (dim.xyz = grid size, dim.w = slices per atlas row) ----
// (Which row and column of the atlas a slice lies in: in floats. The slice's number is small and not negative here, and
//  (z + 0.5) / w is never within 1/2w of a whole number, so the floor is exact; whole-number division, which this was,
//  is the slowest thing a graphics card does, and every lookup did four of them.)
// (session 613, 2026-12-28: and by one over the slices a row, worked out from values that hold still for a whole pass, which a card does once
//  for all; every smooth look asked the texture for its size twice as well, as many questions to the card's texture units as looks.)
int2 kAtlas(int3 c, int4 dim) {
    float row = floor((float(c.z) + 0.5) * (1.0 / float(dim.w)));
    return int2(int(float(c.z) - row * float(dim.w)) * dim.x + c.x, int(row) * dim.y + c.y);
}
float4 fetch3(Texture2D t, int4 dim, int3 c) { return t.Load(int3(kAtlas(clamp(c, int3(0, 0, 0), dim.xyz - 1), dim), 0)); }
float4 kSlice(Texture2D t, SamplerState s, float4 d, float3 r, float2 q, float z) {
    float row = floor((z + 0.5) * r.z);
    return t.SampleLevel(s, float2((z - row * d.w) * d.x + q.x, row * d.y + q.y) * r.xy, 0.0);
}
float4 tex3(Texture2D t, SamplerState s, int4 dim, int wrap, float3 uvw) {
    float4 d = float4(dim);
    float3 n = d.xyz, r = 1.0 / float3(d.x * d.w, d.y * ceil(d.z / d.w), d.w);
    if (wrap == 2) uvw = frac(uvw);
    float3 p = uvw * n;
    float zc = p.z - 0.5, z0 = floor(zc), fz = zc - z0, z1 = z0 + 1.0;
    float w0 = 1.0 - fz, w1 = fz;
    if (wrap == 1) {
        if (z0 < 0.0 || z0 >= n.z) w0 = 0.0;
        if (z1 < 0.0 || z1 >= n.z) w1 = 0.0;
        float2 e = saturate(min(p.xy, n.xy - p.xy) + 0.5);
        w0 *= e.x * e.y; w1 *= e.x * e.y;
    } else if (wrap == 2) {
        if (z0 < 0.0) z0 += n.z;
        if (z1 >= n.z) z1 -= n.z;
    }
    z0 = clamp(z0, 0.0, n.z - 1.0); z1 = clamp(z1, 0.0, n.z - 1.0);
    float2 q = clamp(p.xy, float2(0.5, 0.5), d.xy - 0.5);
    return w0 * kSlice(t, s, d, r, q, z0) + w1 * kSlice(t, s, d, r, q, z1);
}
"""


# (session 614) The same for a compute program over real 3-D textures (Volumes.cs): a look is one look. Outside a volume that is nothing
# there, the look fades over the last half cell as the atlas' does (Unity has no sampler with a border).
CARD_PRELUDE = HLSL_PRELUDE[:HLSL_PRELUDE.index("// ---- atlas helpers")] + """// ---- volumes (dim.xyz = grid size) ----
SamplerState kClamp : register(s0); SamplerState kRepeat : register(s1);
float4 fetch3(Texture3D<float4> t, int4 dim, int3 c) { return t.Load(int4(clamp(c, int3(0, 0, 0), dim.xyz - 1), 0)); }
float4 tex3(Texture3D<float4> t, int4 dim, int wrap, float3 uvw) {
    if (wrap == 2) return t.SampleLevel(kRepeat, uvw, 0.0);
    float4 v = t.SampleLevel(kClamp, uvw, 0.0);
#ifndef KCLAMPED
    if (wrap == 1) { float3 n = float3(dim.xyz), p = uvw * n, e = saturate(min(p, n - p) + 0.5); v *= e.x * e.y * e.z; }
#endif
    return v;
}
"""
CARD_KIND = {"rgba16f": "float4", "rgba32f": "float4", "r16f": "float", "r32f": "float", "r8": "unorm float", "rgba8": "unorm float4", "rg16f": "float2", "rg32f": "float2"}


BAKES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "bakes")
# (d3dcompiler_47 10.0.26100 aborts, "internal error", on view.comp with both uFrames and uSameBand constants: found
#  2026-12-08 by compiling halves of the bake; uSameBand, whose folding is worth least, stays a value)
UNBAKED = {"uSameBand"}
# (p180) The picture pass's values a release never changes: the switches and settings View.cs sets from Tune's fields
# (which nothing but the test harness changes) and the volumes' edge modes (fixed by each volume's role), as a flight's
# value dump gave them (ksp/build/release_from_dump.py). While the file is there, view and view_nwin2 to 5 are packed
# again with them as constants (view_release, view_nwin2_release ...: the RELEASE define), and ReleaseValues.cs is
# written from it (write_release_cs), which the engine holds each value set on a release program against.
RELEASE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "release.json")
# (p185c) The near pass drawn over the far one with seven windows and nothing else in it, as most of a launch is (View.Draw:
# the far pass's picture behind it and where it lies, the shadow read from the shade pass, no missile trail, no flames, no
# glows, no boxes left): its release program, view_nof_release, has these packed in as well. Session 348: only all of them
# together with the count of windows take the program over the edge (15.3 ms where the count alone gave 19.9).
NEAR_OVER_FAR = {"uHasBehind": 1, "uShadeMode": 1, "uFarDepth": 1, "uFarOut": 0, "uHasTrail": 0, "uTrailX": 0,
                 "uNumPl": 0, "uNumGl": 0, "uNumHo": 0, "uDeepOut": 1}
# (p185e) The near pass drawn alone, as it is from 2 to 15 s of a launch (View.Draw: no far pass behind it, its shadow
# worked out over its own windows, no missile trail, no flames, no glows, no boxes left): its release programs,
# view_nwin1_alone_release to view_nwin6_alone_release and view_alone_release, have these packed in as well, each with its
# own count. Session 351 (bake31, 4 to 7 windows): the launch's frames 16% the cheaper from 5 to 15 s.
NEAR_ALONE = {"uHasBehind": 0, "uShadeMode": 0, "uFarDepth": 0, "uFarOut": 0, "uHasTrail": 0, "uTrailX": 0,
              "uNumPl": 0, "uNumGl": 0, "uNumHo": 0, "uDeepOut": 1}
# ((0.14.4) uDeepOut 1 in both: they write where the near pass's smoke lies in the place of what its pixels cost, as the
#  engine draws it but where a test asks for the cost (Tune.CostMap), which the general programs count)


def bake_uniforms(src, values):
    """(p179, for tests) The value uniforms named in `values` ({name: [x, y, z, w]}, as a flight's "value dump" gives them,
    ksp/build/bake_from_dump.py) made constants of those values: the program then has them folded in where it is
    compiled, as a graphics driver folds values that hold still (sessions 337 and 338). Returns (src, names made so)."""
    dims = {"float": 1, "int": 1, "vec2": 2, "vec3": 3, "vec4": 4, "ivec2": 2, "ivec3": 3, "ivec4": 4}
    done = []
    def one(m):
        ty, names, rest = m.group(1), [n.strip() for n in m.group(2).split(",")], m.group(3)
        keep, out = [n for n in names if n not in values], []
        for n in names:
            if n not in values:
                continue
            v = [float(x) for x in values[n][:dims[ty]]]
            assert all(math.isfinite(x) for x in v), (n, v)
            lit = [str(int(round(x))) for x in v] if ty.startswith("i") else [repr(x) for x in v]
            out.append(f"const {ty} {n} = " + (lit[0] if len(lit) == 1 else f"{ty}({', '.join(lit)})") + ";")
            done.append(n)
        if keep:
            out.append(f"uniform {ty} {', '.join(keep)};{rest}")
        return "\n".join(out)
    src = re.sub(r"^[ \t]*uniform[ \t]+(float|int|vec[234]|ivec[234])[ \t]+([^;\[]+);([^\n]*)$", one, src, flags=re.M)
    return src, done


def generate(name, defines=None, target="glsl_frag", wrap=None):
    """Turn compute kernel `name` into a fragment kernel. wrap: {texture name: 'clamp' | 'border' | 'repeat'}.
    Returns (source, info) where info lists inputs and outputs for the engine-side binding code."""
    wrap = wrap or {}
    d = dict(defines or {}); d.setdefault("LSX", 8); d.setdefault("LSY", 8); d.setdefault("LSZ", 8)
    bake = d.pop("BAKE", None)              # (p179, for tests: values made constants, bakes/bake<N>.json)
    rel = d.pop("RELEASE", None)            # (p180: the values a release never changes made constants, release.json)
    nof = d.pop("NOF", None)                # (p185c: and the near over far pass's, NEAR_OVER_FAR)
    alone = d.pop("ALONE", None)            # (p185e: or the near pass drawn alone's, NEAR_ALONE)
    values = None
    if bake is not None or rel is not None:
        with open(RELEASE if rel is not None else os.path.join(BAKES, f"bake{bake}.json"), "r", encoding="utf-8") as f:
            values = json.load(f)
        # (p181, for tests: a bake may set defines too, "__defines__": {"REGS": 1}, to pack a changed program beside the
        # one it changes, in the same bundle)
        d.update(values.pop("__defines__", {}))
        values.pop("__nwin__", None)        # (p184: the bake's count of windows, read where the bakes are listed)
        # (p185d, for tests: "__count__": 1, a bake of several counts each with its own count packed in, as a release
        # program has)
        if values.pop("__count__", None):
            rel_count = True
        else:
            rel_count = rel is not None
    else:
        rel_count = False
    src = resolve_conditionals(expand_repeats(load(name, d), d), d)
    bvals, made, kept = {}, [], []
    if values is not None:
        kept = sorted(n for n in values if n in UNBAKED)
        bvals = {n: v for n, v in values.items() if n not in UNBAKED}
        if rel_count and name == "view.comp":
            # (p185) A release program of the picture pass is drawn for its own count of windows alone (View.Pick), and
            # has that count packed in too: no window's part of the march then waits on a test of it (session 346: the
            # seven windows' program 20 to 25% the cheaper in a launch's smoke)
            m = re.search(r"^[ \t]*#[ \t]*define[ \t]+NWIN[ \t]+(\d+)", src, re.M)
            bvals["uNumWin"] = [float(d["NWIN"] if "NWIN" in d else int(m.group(1))), 0.0, 0.0, 0.0]
            if nof is not None:
                bvals.update({n: [float(v), 0.0, 0.0, 0.0] for n, v in NEAR_OVER_FAR.items()})
            if alone is not None:
                bvals.update({n: [float(v), 0.0, 0.0, 0.0] for n, v in NEAR_ALONE.items()})
        src, made = bake_uniforms(src, bvals)
    share = name in SHARE_SAMPLERS
    src = re.sub(r"^\s*layout\s*\(\s*local_size[^)]*\)\s*in\s*;\s*$", "", src, flags=re.M)
    card = target == "hlsl_cs"
    hlsl = target == "hlsl_frag" or card
    # --- outputs (and read-write images, which become an input of the same name plus an output)
    outs, rw, flat = {}, [], []
    def img(m):
        fmt, binding, writeonly, dim, nm = m.group(1), int(m.group(2)), m.group(3), m.group(4), m.group(5)
        outs[binding] = (nm, fmt)
        if dim == "2":
            flat.append(nm)
        elif not writeonly:
            rw.append(nm)
        return ""
    src = re.sub(r"^\s*layout\s*\(\s*(\w+)\s*,\s*binding\s*=\s*(\d+)\s*\)\s*uniform\s+(writeonly\s+)?image([23])D\s+(\w+)\s*;[^\n]*$", img, src, flags=re.M)
    # --- 3-D inputs
    tex3d = list(rw)
    def samp(m):
        names = [n.strip() for n in m.group(1).split(",")]
        tex3d.extend(names)
        return ""
    src = re.sub(r"^\s*uniform\s+sampler3D\s+([^;]+);[^\n]*$", samp, src, flags=re.M)
    tex2d = []
    def samp2(m):
        tex2d.extend(n.strip() for n in m.group(1).split(","))
        return ""
    src = re.sub(r"^\s*uniform\s+sampler2D\s+([^;]+);[^\n]*$", samp2, src, flags=re.M)
    by_name = {nm: b for b, (nm, _) in outs.items()}
    # --- calls
    def w(n): return f"{n}_wrap"            # edge behaviour is a uniform, set from the texture when it is bound
    if card:
        t3 = lambda a: f"tex3({a[0]}, {a[0]}_dim, {w(a[0])}, {a[1]})" if a[0] in tex3d else f"{a[0]}.SampleLevel(sampler{a[0]}, {a[1]}, 0.0)"
    elif hlsl:
        smp = lambda n: "sampler" + (tex3d[0] if share else n)
        t3 = lambda a: f"tex3({a[0]}, {smp(a[0])}, {a[0]}_dim, {w(a[0])}, {a[1]})" if a[0] in tex3d else f"{a[0]}.SampleLevel(sampler{a[0]}, {a[1]}, 0.0)"
    else:
        t3 = lambda a: f"tex3({a[0]}, {a[0]}_dim, {w(a[0])}, {a[1]})" if a[0] in tex3d else None
    src = replace_calls(src, "texture", t3)
    lodded = []
    def tlod(a):
        if a[0] not in tex3d:
            return f"{a[0]}.SampleLevel(sampler{a[0]}, {a[1]}, {a[2]})" if hlsl else None
        if a[2].strip() in ("0", "0.0"):
            return t3(a[:2])
        if a[0] not in lodded:
            lodded.append(a[0])
        return f"tex3lod_{a[0]}({a[1]}, {a[2]})"
    src = replace_calls(src, "textureLod", tlod)
    src = replace_calls(src, "texelFetch", lambda a: f"fetch3({a[0]}, {a[0]}_dim, {a[1]})" if a[0] in tex3d else (f"{a[0]}.Load(int3({a[1]}, 0))" if hlsl else None))
    src = replace_calls(src, "imageLoad", lambda a: f"fetch3({a[0]}, {a[0]}_dim, {a[1]})")
    src = replace_calls(src, "textureSize", lambda a: f"{a[0]}_dim.xyz" if a[0] in tex3d else None)
    src = replace_calls(src, "imageStore", lambda a: f"kOut{by_name[a[0]]} = {a[2]}")
    src = src.replace("gl_GlobalInvocationID", "kCell")
    src = re.sub(r"\bvoid\s+main\s*\(\s*\)", "void kMain()", src)
    order = sorted(outs)
    info = dict(inputs3d=tex3d, inputs2d=tex2d, outputs=[outs[b] for b in order], wrap={n: wrap.get(n, "clamp") for n in tex3d},
                mipped=lodded, flat=bool(flat), baked=None)
    def hdecl(ty, n):
        # (p179b: a volume's shape or edge mode in the bake, a constant; HLSL only)
        if n not in bvals:
            return f"{ty} {n};"
        v = [float(x) for x in bvals[n]]
        assert all(math.isfinite(x) for x in v), (n, v)
        made.append(n)
        return f"static const float {n} = {v[0]!r};" if ty == "float" else "static const float4 %s = float4(%s);" % (n, ", ".join(repr(x) for x in v[:4]))
    def said_baked():
        if bake is not None or rel is not None:
            info["baked"] = (list(made), sorted(set(bvals) - set(made)), kept)
    def lodfn(n):
        # (the next level behind an "if" of its own: Direct3D makes both lookups of a "?:", wanted or not)
        V, I = ("float4", "int") if hlsl else ("vec4", "int")
        sm = "sampler" + (tex3d[0] if share else n)          # (a kernel whose volumes all read through one sampler: that one)
        s3 = (lambda t: f"tex3({t}, {sm}, {t}_dim, {w(n)}, uvw)") if hlsl and not card else (lambda t: f"tex3({t}, {t}_dim, {w(n)}, uvw)")
        lv = [n] + [f"{n}_m{i}" for i in range(1, MIPS)]
        body = f"{V} tex3lod_{n}({'float3' if hlsl else 'vec3'} uvw, float lod) {{\n    lod = clamp(lod, 0.0, {MIPS - 1}.0);\n    {I} l = int(lod);\n    float f = lod - float(l);\n    {V} a, b;\n"
        for i in range(MIPS):
            nxt = lv[min(i + 1, MIPS - 1)]
            body += f"    {'if' if i == 0 else 'else if'} (l == {i}) {{ a = {s3(lv[i])}; b = a; if (f > 0.02) b = {s3(nxt)}; }}\n" if i < MIPS - 1 else f"    else {{ a = {s3(lv[i])}; b = a; }}\n"
        return body + f"    return {'lerp' if hlsl else 'mix'}(a, b, f);\n}}\n"
    cellinit_glsl = ("    kCell = uvec3(px, 0);\n" if flat else
                     "    kCell = uvec3(px.x % uOutDim.x, px.y % uOutDim.y, (px.y / uOutDim.y) * uOutDim.w + px.x / uOutDim.x);\n")
    if not hlsl:
        head = "#version 330\n" + "".join(f"uniform sampler2D {n};\nuniform ivec4 {n}_dim;\nuniform int {n}_wrap;\n" for n in tex3d)
        head += "".join(f"uniform sampler2D {n}_m{i};\nuniform ivec4 {n}_m{i}_dim;\n" for n in lodded for i in range(1, MIPS))
        head += "".join(f"uniform sampler2D {n};\n" for n in tex2d)
        head += "uniform ivec4 uOutDim;\n" + "".join(f"layout(location = {i}) out vec4 kOut{b};\n" for i, b in enumerate(order))
        said_baked()
        head += "uvec3 kCell;\n" + GLSL_PRELUDE + "".join(lodfn(n) for n in lodded)
        # #define lines must stay ahead of their uses; they are at the top of src already
        tail = ("\nvoid main() {\n    ivec2 px = ivec2(gl_FragCoord.xy);\n"
                + cellinit_glsl
                + "".join(f"    kOut{b} = vec4(0.0);\n" for b in order) + "    kMain();\n}\n")
        return head + src + tail, info
    # ---------------- HLSL ----------------
    src, params = hlsl_uniforms(src, card)
    info["params"] = params
    src = to_hlsl(src)
    if card:
        head = ("#define KCLAMPED\n" if name in CLAMPED else "") + CARD_PRELUDE + "Texture2D<float4> kParams;\nfloat4 kPar(int row, int i) { return kParams.Load(int3(i, row, 0)); }\n"
        head += "".join(f"Texture3D<float4> {n}; {hdecl('float4', n + '_dim_f')} {hdecl('float', n + '_wrap_f')}\n#define {n}_dim (int4({n}_dim_f))\n#define {n}_wrap (int({n}_wrap_f))\n" for n in tex3d)
        head += "".join(f"Texture3D<float4> {n}_m{i}; {hdecl('float4', n + '_m' + str(i) + '_dim_f')}\n#define {n}_m{i}_dim (int4({n}_m{i}_dim_f))\n" for n in lodded for i in range(1, MIPS))
        said_baked()
        head += "".join(f"Texture2D<float4> {n}; SamplerState sampler{n};\n" for n in tex2d)
        kind = "RWTexture2D" if flat else "RWTexture3D"
        head += "".join(f"{kind}<{CARD_KIND[outs[b][1]]}> kTo{b} : register(u{i});\n" for i, b in enumerate(order))
        head += "float4 uOutDim_f;\n#define uOutDim (int4(uOutDim_f))\nstatic uint3 kCell;\n" + "".join(f"static float4 kOut{b};\n" for b in order) + "".join(lodfn(n) for n in lodded)
        part = lambda b: {"float4": "", "unorm float4": "", "float2": ".xy"}.get(CARD_KIND[outs[b][1]], ".x")
        tail = ("\n[numthreads(8, 8, %d)] void cs(uint3 id : SV_DispatchThreadID) {\n" % (1 if flat else 8)
                + ("    if (any(id.xy >= uint2(uOutDim.xy))) return;\n    kCell = uint3(id.xy, 0);\n" if flat else "    if (any(id >= uint3(uOutDim.xyz))) return;\n    kCell = id;\n")
                + "".join(f"    kOut{b} = float4(0.0, 0.0, 0.0, 0.0);\n" for b in order) + "    kMain();\n"
                + "".join(f"    kTo{b}[{'id.xy' if flat else 'id'}] = kOut{b}{part(b)};\n" for b in order) + "}\n")
        return head + src + tail, info
    head = HLSL_PRELUDE + "Texture2D kParams;\nfloat4 kPar(int row, int i) { return kParams.Load(int3(i, row, 0)); }\n"
    head += "".join(f"Texture2D {n}; {'' if share and n != tex3d[0] else 'SamplerState sampler' + n + ';'} {hdecl('float4', n + '_dim_f')} {hdecl('float', n + '_wrap_f')}\n#define {n}_dim (int4({n}_dim_f))\n#define {n}_wrap (int({n}_wrap_f))\n" for n in tex3d)
    head += "".join(f"Texture2D {n}_m{i}; {hdecl('float4', n + '_m' + str(i) + '_dim_f')}\n#define {n}_m{i}_dim (int4({n}_m{i}_dim_f))\n" for n in lodded for i in range(1, MIPS))
    said_baked()
    head += "".join(f"Texture2D {n}; SamplerState sampler{n};\n" for n in tex2d)
    head += "float4 uOutDim_f;\n#define uOutDim (int4(uOutDim_f))\nstatic uint3 kCell;\n" + "".join(f"static float4 kOut{b};\n" for b in order) + "".join(lodfn(n) for n in lodded)
    struct = "struct KOut { " + " ".join(f"float4 o{i} : SV_Target{i};" for i in range(len(order))) + " };\n"
    tail = ("\n" + struct + "KOut frag(float4 pos : SV_Position) {\n    int2 px = int2(pos.xy);\n"
            + ("    kCell = uint3(px, 0);\n" if flat else "    kCell = uint3(px.x % uOutDim.x, px.y % uOutDim.y, (px.y / uOutDim.y) * uOutDim.w + px.x / uOutDim.x);\n")
            + "".join(f"    kOut{b} = float4(0.0, 0.0, 0.0, 0.0);\n" for b in order) + "    kMain();\n    KOut o;\n"
            + "".join(f"    o.o{i} = kOut{b};\n" for i, b in enumerate(order)) + "    return o;\n}\n"
            "float4 vert(uint id : SV_VertexID) : SV_Position { return float4(float((id << 1) & 2) * 2.0 - 1.0, float(id & 2) * 2.0 - 1.0, 0.0, 1.0); }\n")
    return head + src + tail, info


STD140 = {"float": (4, 4), "int": (4, 4), "uint": (4, 4), "bool": (4, 4), "vec2": (8, 8), "ivec2": (8, 8),
          "vec3": (16, 12), "ivec3": (16, 12), "vec4": (16, 16), "ivec4": (16, 16), "mat4": (16, 64)}      # type: (alignment, size) in bytes


def to_block(glsl, block="KParams"):
    """The same fragment kernel for hosts whose shading language allows no loose values (Vulkan-style GLSL, which is
    what goes through SPIR-V: Minecraft 26's renderer, Godot 4, WebGPU by way of a translator): every value uniform
    moves into ONE std140 block, in the order of declaration; samplers stay as they are.
    Returns (source, layout); layout = {"block", "size" in bytes, "members": [{name, type, offset, count, stride}]},
    count 0 for a single value. The host fills a buffer of that size at those offsets and binds it by the block's name."""
    macros = {m.group(1): m.group(2) for m in re.finditer(r"^[ \t]*#define[ \t]+(\w+)[ \t]+(\d+)[ \t]*$", glsl, flags=re.M)}
    found = []
    def take(m):
        ty = m.group(1)
        if ty.startswith("sampler"):
            return m.group(0)
        for part in m.group(2).split(","):
            part = part.strip()
            a = re.match(r"(\w+)\s*\[\s*(\w+)\s*\]", part)
            if a:
                n = a.group(2)
                found.append((ty, a.group(1), int(n) if n.isdigit() else int(macros[n])))
            else:
                found.append((ty, part, 0))
        return ""
    body = re.sub(r"^[ \t]*uniform[ \t]+(\w+)[ \t]+([^;]+);[^\n]*$", take, glsl, flags=re.M)
    off, members, lines = 0, [], []
    for ty, name, count in found:
        align, size = STD140[ty]
        stride = (size + 15) // 16 * 16 if count else 0
        if count:
            align = 16
        off = (off + align - 1) // align * align
        members.append(dict(name=name, type=ty, offset=off, count=count, stride=stride))
        off += stride * count if count else size
        lines.append(f"    {ty} {name}{'[%d]' % count if count else ''};\n")
    layout = dict(block=block, size=(off + 15) // 16 * 16, members=members)
    head = "#extension GL_ARB_separate_shader_objects : require\nlayout(std140) uniform " + block + " {\n" + "".join(lines) + "};\n"
    first, rest = body.split("\n", 1)
    assert first.startswith("#version")
    return first + "\n" + head + rest, layout


PARAM_ROWS = ["uEmPos", "uEmDir", "uEmPar", "uEmA", "uEmB", "uEmNz", "uFsky", "uPlA", "uPlB", "uPlC", "uPlD", "uBrA", "uBrB", "uBrC", "uGlA", "uGlB",
              "uHoA", "uHoB", "uGlC", "uEmFan"]


def replace_index(src, name, fn):
    """Replace every NAME[expr] by fn(expr)."""
    out, i = [], 0
    pat = re.compile(r"(?<![A-Za-z0-9_.])" + re.escape(name) + r"\s*\[")
    while True:
        m = pat.search(src, i)
        if not m:
            out.append(src[i:]); break
        args, end = _args(src, m.end() - 1)
        out.append(src[i:m.start()]); out.append(fn(", ".join(args))); i = end
    return "".join(out)


def hlsl_uniforms(src, card=False):
    """card: every value of two or three numbers declared as four. Unity's ComputeShader.SetVector hands over four, and leaves a shorter one as it was."""
    used = []
    def arr(m):
        used.append((m.group(2), m.group(1)))
        return ""
    src = re.sub(r"^[ \t]*uniform\s+(vec[234]|float)\s+(\w+)\s*\[\s*\w+\s*\]\s*;[^\n]*$", arr, src, flags=re.M)
    for nm, ty in used:
        row = PARAM_ROWS.index(nm)
        sw = {"vec4": "", "vec3": ".xyz", "vec2": ".xy", "float": ".x"}[ty]
        src = replace_index(src, nm, lambda e, row=row, sw=sw: f"kPar({row}, {e}){sw}")
    def intu(m):
        ft = {"int": "float", "ivec2": "float2", "ivec3": "float3", "ivec4": "float4"}[m.group(1)]
        it = {"int": "int", "ivec2": "int2", "ivec3": "int3", "ivec4": "int4"}[m.group(1)]
        if card and ft in ("float2", "float3"):
            return "".join(f"float4 {n.strip()}_f;\n#define {n.strip()} ({it}({n.strip()}_f{'.xy' if ft == 'float2' else '.xyz'}))\n" for n in m.group(2).split(","))
        return "".join(f"{ft} {n.strip()}_f;\n#define {n.strip()} ({it}({n.strip()}_f))\n" for n in m.group(2).split(","))
    src = re.sub(r"^[ \t]*uniform\s+(int|ivec[234])\s+([^;\[]+);[^\n]*$", intu, src, flags=re.M)
    if card:
        short = lambda m: "".join(f"float4 {n.strip()};\n#define {n.strip()} ({n.strip()}{'.xy' if m.group(1) == 'vec2' else '.xyz'})\n" for n in m.group(2).split(","))
        src = re.sub(r"^[ \t]*uniform\s+(vec[23])\s+([^;\[]+);[^\n]*$", short, src, flags=re.M)
    return src, [n for n, _ in used]


CTORS = ["vec2", "vec3", "vec4", "ivec2", "ivec3", "ivec4", "uvec3"]
HTYPE = {"vec2": "float2", "vec3": "float3", "vec4": "float4", "ivec2": "int2", "ivec3": "int3", "ivec4": "int4", "uvec3": "uint3"}


def to_hlsl(src):
    """The kernels' GLSL subset -> HLSL. (Type names are #defined in the prelude; this handles what macros cannot.)"""
    # arrays:  const T N[k] = T[k](a, b, ...);  ->  static const T N[k] = { a, b, ... };
    def arr(m):
        args, end = _args(m.string, m.end() - 1)
        return None
    out, i = [], 0
    pat = re.compile(r"const\s+(\w+)\s+(\w+)\s*\[\s*(\w+)\s*\]\s*=\s*\w+\s*\[\s*\w+\s*\]\s*\(")
    while True:
        m = pat.search(src, i)
        if not m:
            out.append(src[i:]); break
        args, end = _args(src, m.end() - 1)
        out.append(src[i:m.start()])
        out.append(f"static const {m.group(1)} {m.group(2)}[{m.group(3)}] = {{ " + ", ".join(args) + " }")
        i = end
    src = "".join(out)
    # one-argument vector constructors are casts in HLSL (covers splats and conversions)
    for c in CTORS:
        src = replace_calls(src, c, lambda a, c=c: f"(({HTYPE[c]})({a[0]}))" if len(a) == 1 else None)
    # comparison functions -> operators
    for fn, op in (("lessThanEqual", "<="), ("greaterThanEqual", ">="), ("lessThan", "<"), ("greaterThan", ">"), ("equal", "==")):
        src = replace_calls(src, fn, lambda a, op=op: f"(({a[0]}) {op} ({a[1]}))")
    src = replace_calls(src, "mod", lambda a: f"kmod({a[0]}, {a[1]})")
    src = replace_calls(src, "atan", lambda a: f"atan2({a[0]}, {a[1]})" if len(a) == 2 else None)
    # globals: uniforms keep their meaning; plain global consts must be static
    src = re.sub(r"^const\s+", "static const ", src, flags=re.M)
    src = re.sub(r"^uniform\s+", "", src, flags=re.M)
    src = re.sub(r"\buint\s+rng\s*;", "static uint rng;", src)
    # (p118b: and a kernel's own globals, named g and a capital at the start of a line, as view.comp's gBlockMost)
    src = re.sub(r"^((?:float|int|uint|bool|vec|ivec)[234]?\s+g[A-Z]\w*\s*(?:=[^;\n]*)?;)", r"static \1", src, flags=re.M)
    return src


# ---------------- Direct3D compile check (CPU only: Windows' own d3dcompiler_47.dll) ----------------
def d3d_compile(source, entry="frag", profile="ps_4_0"):
    import ctypes
    dll = ctypes.WinDLL("d3dcompiler_47.dll")
    code, err = ctypes.c_void_p(), ctypes.c_void_p()
    data = source.encode("utf-8")
    dll.D3DCompile.argtypes = [ctypes.c_char_p, ctypes.c_size_t, ctypes.c_char_p, ctypes.c_void_p, ctypes.c_void_p,
                               ctypes.c_char_p, ctypes.c_char_p, ctypes.c_uint, ctypes.c_uint,
                               ctypes.POINTER(ctypes.c_void_p), ctypes.POINTER(ctypes.c_void_p)]
    dll.D3DCompile.restype = ctypes.c_long
    hr = dll.D3DCompile(data, len(data), b"kernel", None, None, entry.encode(), profile.encode(), 0, 0,
                        ctypes.byref(code), ctypes.byref(err))
    def blob(p):
        if not p:
            return b""
        vt = ctypes.cast(ctypes.cast(p, ctypes.POINTER(ctypes.c_void_p))[0], ctypes.POINTER(ctypes.c_void_p))
        getptr = ctypes.WINFUNCTYPE(ctypes.c_void_p, ctypes.c_void_p)(vt[3])
        getsize = ctypes.WINFUNCTYPE(ctypes.c_size_t, ctypes.c_void_p)(vt[4])
        return ctypes.string_at(getptr(p), getsize(p))
    return hr, blob(code), blob(err).decode("utf-8", "replace")


LIGHT = {"uO": "border", "uMx": "border"}
LIGHT_KERNELS = [
    ("optical.comp", {}, {}), ("bounds.comp", {}, {}), ("glow.comp", {"MODE": 0}, {}), ("glow.comp", {"MODE": 1}, {}), ("lightvol.comp", {}, LIGHT), ("lvsum.comp", {"STAGE": 0}, {}), ("lvsum.comp", {"STAGE": 1}, {}), ("lvjoin.comp", {}, {}), ("difsetup.comp", {}, LIGHT), ("difshift.comp", {}, {}),
    ("pllight.comp", {}, LIGHT), ("difgather.comp", {}, LIGHT), ("difjacobi.comp", {}, {}), ("difjacobi.comp", {"RESID": 1}, {}), ("difcoarse.comp", {"MODE": 0}, {}), ("difcoarse.comp", {"MODE": 1}, {}),
    ("difrestrict.comp", {}, {}), ("difprolong.comp", {}, {}), ("difcarry.comp", {"MODE": 0}, {}), ("difcarry.comp", {"MODE": 1}, {}),
    ("difsurf.comp", {"MODE": 0}, {}), ("difsurf.comp", {"MODE": 1}, {}), ("difsurf.comp", {"MODE": 2}, {}),
    ("difsurf.comp", {"MODE": 3}, {}), ("render.comp", {"MSMODE": 2, "LSZ": 1}, LIGHT), ("develop.comp", {"LSZ": 1}, {}), ("underlay.comp", {"LSZ": 1}, {}), ("seafoam.comp", {"LSZ": 1, "MODE": 0}, {}), ("seafoam.comp", {"LSZ": 1, "MODE": 1}, {}), ("seaflake.comp", {"LSZ": 1, "MODE": 0}, {}), ("seaflake.comp", {"LSZ": 1, "MODE": 1}, {}), ("seaflake.comp", {"LSZ": 1, "MODE": 2}, {}), ("seaflake.comp", {"LSZ": 1, "MODE": 3}, {}), ("composite.comp", {"LSZ": 1}, {}), ("hisdim.comp", {"LSZ": 1}, {}), ("histake.comp", {"LSZ": 1}, {}), ("glare.comp", {"LSZ": 1, "MODE": 0}, {}), ("glare.comp", {"LSZ": 1, "MODE": 1}, {}), ("shift4.comp", {}, {}), ("view.comp", {"LSZ": 1}, {}), ("sunshade.comp", {"LSZ": 1}, {}),
    ("trailprep.comp", {"LSZ": 1}, {}), ("trails.comp", {"LSZ": 1}, {}),       # (p143: the missile trails, Tubes.cs)
    ("bodyrow.comp", {"LSZ": 1}, {}),
    ("dotdepth.comp", {"LSZ": 1}, {}), ("dottold.comp", {"LSZ": 1}, {}), ("dotkeep.comp", {"LSZ": 1}, {}), ("dotlaid.comp", {"LSZ": 1}, {}), ("tubelay.comp", {"LSZ": 1}, {}),      # (session 613: the smoke's picture by dots, Dots.cs)
    ("body.comp", {"LSZ": 1}, {}),                                             # (session 613: a climbing rocket's trail as one body, ClimbTrail.cs)
    # (session 612: a blast with no air round it, Airless.cs)
    ("airjets.comp", {"LSZ": 1}, {}), ("airsoft.comp", {"LSZ": 1}, {}), ("airlight.comp", {"LSZ": 1}, {}), ("airless.comp", {"LSZ": 1}, {}), ("aircomb.comp", {"LSZ": 1}, {}),
    # (p177: the picture pass again for two to five windows, view_nwin2 to view_nwin5: a pass draws with the smallest that holds its windows, View.cs)
    ("view.comp", {"LSZ": 1, "NWIN": 2}, {}), ("view.comp", {"LSZ": 1, "NWIN": 3}, {}), ("view.comp", {"LSZ": 1, "NWIN": 4}, {}), ("view.comp", {"LSZ": 1, "NWIN": 5}, {}),
]
# (p179, for tests: the two windows' program with the values in bakes/bake1.json as constants, view_nwin2_bake1, Tune.ViewBake;
#  packed only while that file is there)
for _k in range(1, 40):          # (p179b: bakes 1 to 9, view_nwin2_bake1 to _bake9; p181: to 19; p184: to 39)
    _p = os.path.join(BAKES, f"bake{_k}.json")
    if os.path.exists(_p):
        # (p184: a bake's "__nwin__", 2 if none: the program of that count of windows, view_bakeN for seven; p185: or a
        # list of counts, the bake packed for each)
        with open(_p, "r", encoding="utf-8") as _f:
            _nw = json.load(_f).get("__nwin__", 2)
        for _c in (_nw if isinstance(_nw, list) else [_nw]):
            LIGHT_KERNELS.append(("view.comp", dict({"LSZ": 1}, **({} if int(_c) == 7 else {"NWIN": int(_c)}), BAKE=_k), {}))
# (p180: the release programs, view_release and view_nwin2_release to view_nwin5_release; p185: one for every count of
#  windows, view_nwin1_release to view_nwin6_release and view_release, each drawn for its own count alone)
if os.path.exists(RELEASE):
    LIGHT_KERNELS.append(("view.comp", {"LSZ": 1, "RELEASE": ""}, {}))
    LIGHT_KERNELS.extend(("view.comp", {"LSZ": 1, "NWIN": _n, "RELEASE": ""}, {}) for _n in (1, 2, 3, 4, 5, 6))
    LIGHT_KERNELS.append(("view.comp", {"LSZ": 1, "NOF": "", "RELEASE": ""}, {}))      # (p185c: view_nof_release)
    # (p185e: the near pass drawn alone's, view_alone_release and view_nwin1_alone_release to view_nwin6_alone_release)
    LIGHT_KERNELS.append(("view.comp", {"LSZ": 1, "ALONE": "", "RELEASE": ""}, {}))
    LIGHT_KERNELS.extend(("view.comp", {"LSZ": 1, "NWIN": _n, "ALONE": "", "RELEASE": ""}, {}) for _n in (1, 2, 3, 4, 5, 6))


def write_release_cs(path):
    """(p180) ReleaseValues.cs, from release.json: the values the release programs have packed in as constants, for the
    engine to hold each value set on them against (Kernel.Fixed). Empty when there is no release.json."""
    values = {}
    if os.path.exists(RELEASE):
        with open(RELEASE, "r", encoding="utf-8") as f:
            values = json.load(f)
        values.pop("__defines__", None)     # (p180b: the defines the release programs are packed with, not values)
    names = sorted(n for n in values if n not in UNBAKED)       # (those stay values in the programs)
    def lit(x):
        x = float(x)
        assert math.isfinite(x), x
        return repr(x) + "f"
    rows = "".join(f"            \"{n}\",\n" for n in names)
    vals = "".join("            " + ", ".join(lit(x) for x in (list(values[n]) + [0.0, 0.0, 0.0, 0.0])[:4]) + ",\n" for n in names)
    nof = sorted(NEAR_OVER_FAR)
    nof_rows = "".join(f"            \"{n}\",\n" for n in nof)
    nof_vals = "".join(f"            {lit(NEAR_OVER_FAR[n])},\n" for n in nof)
    alone = sorted(NEAR_ALONE)              # (p185e)
    alone_rows = "".join(f"            \"{n}\",\n" for n in alone)
    alone_vals = "".join(f"            {lit(NEAR_ALONE[n])},\n" for n in alone)
    text = ("// Made by kgen.py (write_release_cs) from Kernels/release.json when pack.py packs: not to be edited by hand.\n"
            "using System.Collections.Generic;\nusing UnityEngine;\n\nnamespace SmokeLab\n{\n"
            "    /// <summary>(p180) The values the picture pass's release programs (view_release, view_nwin1_release to\n"
            "    /// view_nwin6_release, view_nof_release, view_alone_release, view_nwin1_alone_release to\n"
            "    /// view_nwin6_alone_release) have packed in as constants: each value set on them is held against these (and its\n"
            "    /// own count of windows, uNumWin, p185; view_nof_release the near over far pass's, p185c; the _alone_ ones the\n"
            "    /// near pass drawn alone's, p185e: Kernels.Get).</summary>\n"
            "    static class ReleaseValues\n    {\n"
            "        static readonly string[] Names =\n        {\n" + rows + "        };\n"
            "        static readonly float[] Values =\n        {\n" + vals + "        };\n"
            "        static Dictionary<int, Vector4> ids;\n\n"
            "        /// <summary>By property id (an integer's too, name_f): the constant.</summary>\n"
            "        public static Dictionary<int, Vector4> Ids()\n        {\n"
            "            if (ids != null) return ids;\n"
            "            ids = new Dictionary<int, Vector4>();\n"
            "            for (int i = 0; i < Names.Length; i++)\n            {\n"
            "                var v = new Vector4(Values[4 * i], Values[4 * i + 1], Values[4 * i + 2], Values[4 * i + 3]);\n"
            "                ids[Shader.PropertyToID(Names[i])] = v;\n"
            "                ids[Shader.PropertyToID(Names[i] + \"_f\")] = v;\n"
            "            }\n            return ids;\n        }\n\n"
            "        public static int Count { get { return Names.Length; } }\n\n"
            "        static readonly string[] NofNames =\n        {\n" + nof_rows + "        };\n"
            "        static readonly float[] NofValues =\n        {\n" + nof_vals + "        };\n\n"
            "        public static int NofCount { get { return NofNames.Length; } }\n\n"
            "        /// <summary>(p185c) view_nof_release's own constants besides, by property id (an integer's too).</summary>\n"
            "        public static void AddNearOverFar(Dictionary<int, Vector4> to) { Add(to, NofNames, NofValues); }\n\n"
            "        static readonly string[] AloneNames =\n        {\n" + alone_rows + "        };\n"
            "        static readonly float[] AloneValues =\n        {\n" + alone_vals + "        };\n\n"
            "        public static int AloneCount { get { return AloneNames.Length; } }\n\n"
            "        /// <summary>(p185e) the near pass drawn alone's release programs' own constants besides, by property id\n"
            "        /// (an integer's too).</summary>\n"
            "        public static void AddNearAlone(Dictionary<int, Vector4> to) { Add(to, AloneNames, AloneValues); }\n\n"
            "        static void Add(Dictionary<int, Vector4> to, string[] names, float[] values)\n        {\n"
            "            for (int i = 0; i < names.Length; i++)\n            {\n"
            "                var v = new Vector4(values[i], 0f, 0f, 0f);\n"
            "                to[Shader.PropertyToID(names[i])] = v;\n"
            "                to[Shader.PropertyToID(names[i] + \"_f\")] = v;\n"
            "            }\n        }\n"
            "    }\n}\n")
    old = None
    if os.path.exists(path):
        with open(path, "r", encoding="utf-8") as f:
            old = f.read()
    if old != text:
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
    return len(names), old != text
SIM_KERNELS = [
    ("advect_vel.comp", {"STAGE": 0}, {}), ("advect_vel.comp", {"STAGE": 1}, {}), ("wind_mass.comp", {}, {}),
    ("advect_scalar.comp", {"STAGE": 0, "SGS": 1}, {"uA": "border", "uB": "border", "uCurl": "repeat"}),
    ("advect_scalar.comp", {"STAGE": 1, "SGS": 1}, {"uA": "border", "uB": "border", "uAhat": "border", "uBhat": "border", "uCurl": "repeat"}),
    ("advect_scalar.comp", {"STAGE": 1, "SGS": 1, "HOLD": 1}, {"uA": "border", "uB": "border", "uAhat": "border", "uBhat": "border", "uCurl": "repeat"}),
    ("holdsum.comp", {}, {}),         # (p159, Tune.HoldBack)
    ("busy.comp", {}, {"uA": "border", "uB": "border"}), ("busywide.comp", {"MODE": 0}, {}), ("busywide.comp", {"MODE": 1}, {}),      # (session 613, Tune.Busy)
    ("react.comp", {}, {}), ("cons.comp", {"SGS": 1}, {"uCurl": "repeat"}), ("coarsen.comp", {}, {}), ("forces.comp", {}, {}), ("divergence.comp", {}, {}),      # (cons with SGS: p193's gather traces as the carrying does)
    ("mg_smooth.comp", {}, {}), ("mg_residual.comp", {"MODE": 0}, {}), ("mg_residual.comp", {"MODE": 1}, {}),
    ("mg_restrict_beta.comp", {}, {}), ("mg_prolong.comp", {}, {}),
    # (session 614, Tune.PackedP: the same four cells to a texel)
    ("mg4_pack.comp", {}, {}), ("mg4_smooth.comp", {}, {}), ("mg4_smooth.comp", {"ADD": 1}, {}), ("mg4_prolong.comp", {"ADD": 1}, {}), ("mg4_residual.comp", {}, {}), ("mg4_restrict_beta.comp", {}, {}), ("mg4_unpack.comp", {}, {}), ("divergence.comp", {"PACK": 1}, {}),
    ("project.comp", {}, {}), ("sgs.comp", {}, {}), ("sgs_smooth.comp", {}, {}), ("budget.comp", {}, {}), ("budget_src.comp", {}, {}), ("budget_land.comp", {}, {}), ("mix.comp", {}, {}), ("advect_tc.comp", {}, {}), ("shift.comp", {}, {}), ("overlay.comp", {"PAIR": 0}, {}), ("overlay.comp", {"PAIR": 1}, {}),
    ("restrict2.comp", {"KIND": 0}, {}), ("restrict2.comp", {"KIND": 1}, {}), ("adopt.comp", {"PAIR": 0}, {}), ("adopt.comp", {"PAIR": 1}, {}), ("brands.comp", {}, {}), ("piececopy.comp", {}, {}),
    ("across.comp", {"KIND": 0}, {}), ("across.comp", {"KIND": 1}, {}),       # (Tune.NestShare, session 384: two nests where they meet)
    ("boxcopy.comp", {"PAIR": 0}, {}), ("boxcopy.comp", {"PAIR": 1}, {}),     # (Tune.BoxTakes, session 384: a take's box put back)
    ("vort.comp", {"MODE": 0}, {}), ("vort.comp", {"MODE": 1}, {}),
    ("sprayparts.comp", {"LSZ": 1}, {}), ("spraysmooth.comp", {}, {}),       # (p173: a blast at sea's drops, SprayParts.cs)
]

if __name__ == "__main__":
    import sys, time
    os.makedirs("gen", exist_ok=True)
    bad = 0
    which = LIGHT_KERNELS if len(sys.argv) > 1 and sys.argv[1] == "light" else SIM_KERNELS
    for name, defs, wrap in which:
        tag = name.replace(".comp", "") + "".join(f"_{k.lower()}{v}" for k, v in defs.items() if k not in ("SGS", "LSZ"))
        g, info = generate(name, defs, "glsl_frag", wrap)
        open(f"gen/{tag}.frag", "w").write(g)
        h, _ = generate(name, defs, "hlsl_frag", wrap)
        open(f"gen/{tag}.hlsl", "w").write(h)
        t0 = time.perf_counter()
        hr, code, err = d3d_compile(h)
        ok = hr >= 0 and len(code) > 0
        bad += not ok
        print(f"{tag:26s} outputs {len(info['outputs'])}  inputs {len(info['inputs3d'])}  HLSL ps_4_0: {'OK, %d bytes' % len(code) if ok else 'FAILED'}  ({time.perf_counter() - t0:.1f} s)")
        if not ok:
            print("   " + "\n   ".join(err.strip().split("\n")[:6]))
    print("all of these kernels compile for Direct3D 11" if not bad else f"{bad} kernel(s) failed")
