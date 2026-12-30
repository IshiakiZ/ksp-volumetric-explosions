"""Pack the simulated air's kernels (the programs in shaders/ beside this file) as Direct3D 11 shaders in a Unity 2019.4
asset bundle, src/VolumetricExplosions/Shaders/kernels-windows.bundle, which the build copies into the mod's PluginData.

    python -I src/VolumetricExplosions/Fluid/Kernels/pack.py "<a copy of the game to read a shader's pattern from>" [--jobs N]
        [--only airless,aircomb --try <a folder> [--card]]

Each kernel is written once, as a compute program over volumes (shaders/*.comp, with what they share in shaders/*.glsl),
and kgen.py turns it into a pixel program that draws the 2-D atlas of an output volume, reading its input volumes as
atlases too: the game's Unity runs no compute shaders worth the name on every system it is played on, and has no 3-D
render targets that can be written in slices cheaply. Here the pixel programs are compiled with Windows' own
d3dcompiler_47.dll and packed with this workspace's packer (tools/shaderpack/make_bundle.py and tools/unityshaders),
which builds a Shader object on the pattern of one of the game's own: so a copy of the game is read (never written).

Each kernel becomes a shader "SmokeLab/<kernel>" with one pass: a full-screen triangle (no mesh needed). Uniform names
are the kernel's own, with "_f" appended to integer ones (Unity materials carry floats); array parameters are rows of
the texture "kParams" (kgen.PARAM_ROWS). A compiled program is kept by the hash of its source (in the build folder
named below, outside the repository), so only what changed is compiled again: the picture pass alone takes about eight
minutes on this workspace's PC (since p128, 2026-12-05: its program some 8.5 MB; a loop over boxes in its march
more than doubled that, which is why the far pass's guard of the clear-air fade is decided in View.cs instead; since p177,
2026-12-08, it is packed again for two to five windows, view_nwin2 to view_nwin5, a minute or few each).

With --only and --try, for work on a few of them: those kernels alone in kernels-try.bundle in that folder (a test game's
PluginData for this mod), some seconds; a development build lays them over the whole bundle's (Atlas.cs, Kernels). The
repository's bundle is not touched.

(Session 614, 2026-12-28) The picture pass is packed as compute programs too (CARD below), reading its volumes as real 3-D
textures: the same picture, in a third of the card's time (METHOD.md). Direct3D 11's compute shaders, written into the bundle
by tools/unityshaders/compute.py; the engine draws with them where the card can (Volumes.cs) and with the pixel programs
elsewhere. With --only ... --try ... --card, those alone.

Whoever changes a kernel packs the bundle and commits it with the source, as with every shader here. Only Direct3D 11
so far: where the game draws with anything else the mod makes its fire and smoke as it did before (see ../Lab.cs).
"""
import os, re, sys, json, time, hashlib, tempfile, concurrent.futures
sys.dont_write_bytecode = True      # (no __pycache__ beside the sources)

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
TOOLS = os.path.join(ROOT, "tools")
sys.path.insert(0, os.path.join(TOOLS, "shaderpack"))
sys.path.insert(0, os.path.join(TOOLS, "unityshaders"))
sys.path.insert(0, HERE)
import kgen                # noqa: E402
import make_bundle         # noqa: E402
import windows as W        # noqa: E402
import d3d11               # noqa: E402
import compute             # noqa: E402

OUT = os.path.join(ROOT, "src", "VolumetricExplosions", "Shaders")
BUILD = os.path.join(tempfile.gettempdir(), "ksp-smokelab-kernels")
STUB = os.path.join(BUILD, "stub.glsl")           # the packer reads a shader's text only for its vertex inputs: none here
FLAGS = W.D3DCOMPILE_SKIP_OPTIMIZATION | W.D3DCOMPILE_PREFER_FLOW_CONTROL
# (Unoptimised with branches kept: measured on this workspace's PC, the driver optimises anyway and the compiler's own
#  optimising only made a large program slower; it also keeps the cone gathers from taking a minute each.)

KERNELS = [(n, d, "sim") for n, d, _ in kgen.SIM_KERNELS] + [(n, d, "light") for n, d, _ in kgen.LIGHT_KERNELS] + [("mipdown.comp", {}, "util")]
HAND = [("spraysplat", (1.0, 1.0)), ("earthdots", (1.0, 1.0)), ("seafoamsplat", (1.0, 1.0)), ("seafoamdraw", (1.0, 1.0)),
        ("seaflakes", (1.0, 0.0), {"ztest": 4.0, "zwrite": 1.0})]   # (p173, p226, p235) written for Direct3D by hand (shaders/<name>.hlsl: vert and frag), and how each blends
# (Tune.BoxTakes, session 384) kernels drawn over a box of cells with box.hlsl's vertex program (Kernels.BoxedKernel in Atlas.cs
# names the same ones: their names start "across_", "boxcopy_", "restrict2_" and "overlay_")
BOXED = {"across.comp", "boxcopy.comp", "restrict2.comp", "overlay.comp"}
# (Tune.Busy, session 613) and those drawn over the blocks of cells that hold something, with blocks.hlsl's (Kernels.BlocksKernel in Atlas.cs names the same)
BLOCKS = {"cons.comp", "advect_scalar.comp", "holdsum.comp", "react.comp"}
# (session 614) and those drawn round a few small pieces, with pieces.hlsl's (Kernel.RunPieces)
PIECES = {"brands.comp", "piececopy.comp"}

# (session 614) Kernels packed as compute programs as well (kgen's "hlsl_cs"), over real 3-D textures: whose own sampler each of a
# program's shared ones is (Unity has a program read through its textures' samplers). And those written for it by hand.
CARD = {"view.comp": {"kClamp": "uO0", "kRepeat": "uNoise"}}
CARD_HAND = [("volumes_n%d" % n, "volumes.hlsl", "#define N %d\n" % n) for n in range(1, 7)]


def key_of(name, defs):
    return "sl_" + name.replace(".comp", "") + "".join(f"_{k.lower()}{v}" for k, v in defs.items() if k not in ("SGS", "LSZ"))


# (2026-12-24) How many programs are compiled at once, each in a process of its own: the compiler works on one processor, and
# one after another the picture pass's sixteen took 31 to 37 minutes. "--jobs N" sets it; 1: as until then.
JOBS = max(1, min(10, (os.cpu_count() or 4) // 3))


def kept_at(compiler, src):
    """Where a compiled program is kept: by the hash of its source."""
    return os.path.join(BUILD, hashlib.sha256((compiler.version + src).encode()).hexdigest()[:24] + ".dxbc")


def card_program(compiler, key, src):
    """A compute program: kept, or compiled now and kept."""
    kept = kept_at(compiler, "cs_5_0" + src)
    if not os.path.exists(kept):
        code, said = compiler(src.encode(), key + ".hlsl", "cs", "cs_5_0", FLAGS)
        if not code: raise SystemExit(f"{key} (compute): does not compile:\n{said}")
        with open(kept + ".%d" % os.getpid(), "wb") as f: f.write(code)
        os.replace(kept + ".%d" % os.getpid(), kept)
    return open(kept, "rb").read()


def compile_ahead(job):
    """Compile one kernel, if it is not kept already, for main to find: (its name, the seconds it took, what was wrong)."""
    name, defs, card = job
    t0 = time.perf_counter()
    compiler = W.Compiler()
    if card:
        try: card_program(compiler, key_of(name, defs), kgen.generate(name, defs, "hlsl_cs")[0])
        except SystemExit as e: return key_of(name, defs) + " (compute)", time.perf_counter() - t0, str(e)
        return key_of(name, defs) + " (compute)", time.perf_counter() - t0, ""
    src, _ = kgen.generate(name, defs, "hlsl_frag")
    kept = kept_at(compiler, src)
    if os.path.exists(kept):
        return key_of(name, defs), 0.0, ""
    ps, said = compiler(src.encode(), key_of(name, defs) + ".hlsl", "frag", "ps_4_0", FLAGS)
    if not ps:
        return key_of(name, defs), time.perf_counter() - t0, said or "no program"
    with open(kept + ".%d" % os.getpid(), "wb") as f:
        f.write(ps)
    os.replace(kept + ".%d" % os.getpid(), kept)
    return key_of(name, defs), time.perf_counter() - t0, ""


def ahead(jobs, drawn=True):
    """Every kernel that has to be compiled again, several at once, the longest first."""
    order = [(n, d, False) for n, d, _ in KERNELS if drawn] + [(n, d, True) for n, d, _ in KERNELS if n in CARD]
    order.sort(key=lambda k: (k[0] != "view.comp", -int(k[1].get("NWIN", 7))))
    with concurrent.futures.ProcessPoolExecutor(jobs) as pool:
        for done in concurrent.futures.as_completed([pool.submit(compile_ahead, k) for k in order]):
            key, took, wrong = done.result()
            if wrong:
                pool.shutdown(wait=False, cancel_futures=True)
                raise SystemExit(f"{key}: does not compile:\n{wrong}")
            if took > 0.5:
                print("  compiled %-32s (%.0f s)" % (key[3:], took), flush=True)


def main(ksp, jobs=JOBS, only=None, into=None, called="kernels-try", card_only=False):
    global KERNELS, HAND, CARD_HAND
    if only:
        CARD_HAND = [h for h in CARD_HAND if h[0].split("_")[0] in only]
        KERNELS = [k for k in KERNELS if k[0].replace(".comp", "") in only or key_of(k[0], k[1])[3:] in only]      # (one variant alone by its whole name, view_nwin5)
        HAND = [h for h in HAND if h[0] in only]
        left = set(only) - {k[0].replace(".comp", "") for k in KERNELS} - {key_of(k[0], k[1])[3:] for k in KERNELS} - {h[0] for h in HAND} - {h[0].split("_")[0] for h in CARD_HAND}
        if left: raise SystemExit("no kernel called " + ", ".join(sorted(left)))
    os.makedirs(BUILD, exist_ok=True)
    open(STUB, "w").write("// no vertex inputs\n")
    compiler = W.Compiler()
    print("compiler:", compiler.path, compiler.version)
    # (p180: the values the release programs have packed in, for the engine to hold what it sets on them against)
    n_rel, wrote = kgen.write_release_cs(os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "ReleaseValues.cs"))
    print("ReleaseValues.cs: %d values packed into the release programs%s" % (n_rel, " (written again)" if wrote else ""), flush=True)
    if jobs > 1:
        ahead(jobs, not card_only)
    programs, manifest, which_ones = {}, {}, []
    vs_src = "float4 vert(uint id : SV_VertexID) : SV_Position { return float4(float((id << 1) & 2) * 2.0 - 1.0, float(id & 2) * 2.0 - 1.0, 0.0, 1.0); }\n"
    vs, said = compiler(vs_src.encode(), "fullscreen.hlsl", "vert", "vs_4_0")
    assert vs, said
    # (Tune.BoxTakes, session 384) The hand-overs between windows, and the copy back of what they drew, with box.hlsl's vertex
    # program: drawn over a box of cells (Kernel.RunBox), two triangles a slice, not the whole volume (Kernels.BoxedKernel
    # names the same kernels)
    box_src = open(os.path.join(HERE, "shaders", "box.hlsl"), encoding="utf-8").read()
    box_vs, said = compiler(box_src.encode(), "box.hlsl", "vert", "vs_4_0")
    assert box_vs, said
    box_glob = [(v["name"], v["cols"], v["class"] == 3) for b in W.reflect(box_vs)[0] if b["name"] == "$Globals" for v in b["values"] if v["used"]]
    assert [g[0] for g in box_glob] == ["uBoxLo", "uBoxN", "uBoxOut"], box_glob
    blk_src = open(os.path.join(HERE, "shaders", "blocks.hlsl"), encoding="utf-8").read()
    blk_vs, said = compiler(blk_src.encode(), "blocks.hlsl", "vert", "vs_4_0")
    assert blk_vs, said
    blk_bufs, blk_binds = W.reflect(blk_vs)
    blk_glob = [(v["name"], v["cols"], v["class"] == 3) for b in blk_bufs if b["name"] == "$Globals" for v in b["values"] if v["used"]]
    blk_tex = [(b["name"], W.SHAPE[b["shape"]]) for b in blk_binds if b["kind"] == W.TEXTURE]
    assert [g[0] for g in blk_glob] == ["uBlockN", "uBlockOut", "uBlockAt"] and [t[0] for t in blk_tex] == ["uBlockMap"], (blk_glob, blk_tex)
    pcs_src = open(os.path.join(HERE, "shaders", "pieces.hlsl"), encoding="utf-8").read()
    pcs_vs, said = compiler(pcs_src.encode(), "pieces.hlsl", "vert", "vs_4_0")
    assert pcs_vs, said
    pcs_bufs, pcs_binds = W.reflect(pcs_vs)
    pcs_glob = [(v["name"], v["cols"], v["class"] == 3) for b in pcs_bufs if b["name"] == "$Globals" for v in b["values"] if v["used"]]
    pcs_tex = [(b["name"], W.SHAPE[b["shape"]]) for b in pcs_binds if b["kind"] == W.TEXTURE]
    assert [g[0] for g in pcs_glob] == ["uPieces", "uPieceVol", "uPieceOut"] and [t[0] for t in pcs_tex] == ["kParams"], (pcs_glob, pcs_tex)
    card_ones = [k for k in KERNELS if k[0] in CARD]
    if card_only: KERNELS, HAND = [], []
    for n, (name, defs, group) in enumerate(KERNELS):
        key = key_of(name, defs)
        src, info = kgen.generate(name, defs, "hlsl_frag")
        if info.get("baked"):
            print("  %s: %d values packed in as constants (%s); in the bake but not values of the program: %s; left values (kgen.UNBAKED): %s" % (
                key[3:], len(info["baked"][0]), ", ".join(info["baked"][0]), ", ".join(info["baked"][1]) or "none", ", ".join(info["baked"][2]) or "none"), flush=True)
        open(os.path.join(BUILD, key + ".hlsl"), "w", newline="\n").write(src)
        t0 = time.perf_counter()
        kept = kept_at(compiler, src)
        if os.path.exists(kept):
            ps = open(kept, "rb").read()
        else:
            ps, said = compiler(src.encode(), key + ".hlsl", "frag", "ps_4_0", FLAGS)
            if not ps:
                raise SystemExit(f"{key}: does not compile:\n{said}")
            open(kept, "wb").write(ps)
        buffers, bindings = W.reflect(ps)
        globals_ = [(v["name"], v["cols"], v["class"] == 3) for b in buffers if b["name"] == "$Globals" for v in b["values"] if v["used"]]
        textures = [(b["name"], W.SHAPE[b["shape"]]) for b in bindings if b["kind"] == W.TEXTURE]
        shader_name = "SmokeLab/" + key[3:]
        boxed = name in BOXED
        blocks = name in BLOCKS
        pieces = name in PIECES
        v_glob = box_glob if boxed else blk_glob if blocks else pcs_glob if pieces else []
        if blocks: textures = textures + blk_tex
        if pieces: textures = textures + [t for t in pcs_tex if t[0] not in [u[0] for u in textures]]
        make_bundle.SHADERS[key] = {
            "name": shader_name, "path": "assets/smokelab/%s.shader" % key[3:], "id": 7407199000000000001 + n, "program": 2087650001 + n,
            "code": STUB, "fragment": globals_, "vertex": v_glob, "textures": textures, "given": 0,
            "blend": (1.0, 0.0), "cull": 0.0, "ztest": 8.0, "zwrite": 0.0,
        }
        programs[key] = {"vs": (box_vs if boxed else blk_vs if blocks else pcs_vs if pieces else vs, "4_0"), "ps": (ps, "4_0")}
        which_ones.append(key)
        manifest[shader_name] = dict(kernel=name, defines=defs, group=group, outputs=info["outputs"], inputs3d=info["inputs3d"],
                                     inputs2d=info["inputs2d"], mipped=info["mipped"], flat=info["flat"], params=info.get("params", []),
                                     floats=[g[0] for g in v_glob + globals_], textures=[t[0] for t in textures], boxed=boxed, blocks=blocks)
        print("  %-28s pixel program %7d bytes, %2d values, %2d textures  (%.1f s)" % (key[3:], len(d3d11.strip(ps)), len(globals_), len(textures), time.perf_counter() - t0), flush=True)
    # (p173) Passes written for Direct3D by hand, with vertex programs of their own: a blast at sea's drops laid into a window's
    # air cells as points, each put where its cell lies in the atlas (shaders/spraysplat.hlsl), added up where they fall.
    # (p254: a third item, the depth test and write: seaflakes.hlsl keeps its flakes' nearest in a z-buffer of its own)
    for j, hand in enumerate(HAND):
        name, blend = hand[0], hand[1]
        zstate = hand[2] if len(hand) > 2 else {}
        key = "sl_" + name
        src = open(os.path.join(HERE, "shaders", name + ".hlsl"), encoding="utf-8").read()
        code = {}
        for stage, entry, profile in (("vs", "vert", "vs_4_0"), ("ps", "frag", "ps_4_0")):
            kept = os.path.join(BUILD, hashlib.sha256((compiler.version + profile + src).encode()).hexdigest()[:24] + ".dxbc")
            if os.path.exists(kept):
                code[stage] = open(kept, "rb").read()
            else:
                code[stage], said = compiler(src.encode(), name + ".hlsl", entry, profile, FLAGS)
                if not code[stage]:
                    raise SystemExit(f"{key} ({stage}): does not compile:\n{said}")
                open(kept, "wb").write(code[stage])
        refl = {stage: W.reflect(code[stage]) for stage in code}
        glob = {stage: [(v["name"], v["cols"], v["class"] == 3) for b in refl[stage][0] if b["name"] == "$Globals" for v in b["values"] if v["used"]] for stage in code}
        textures = []
        for stage in ("vs", "ps"):
            for b in refl[stage][1]:
                if b["kind"] == W.TEXTURE and b["name"] not in [t[0] for t in textures]:
                    textures.append((b["name"], W.SHAPE[b["shape"]]))
        n = len(KERNELS) + j
        shader_name = "SmokeLab/" + name
        make_bundle.SHADERS[key] = {
            "name": shader_name, "path": "assets/smokelab/%s.shader" % name, "id": 7407199000000000001 + n, "program": 2087650001 + n,
            "code": STUB, "fragment": glob["ps"], "vertex": glob["vs"], "textures": textures, "given": 0,
            "blend": blend, "cull": 0.0, "ztest": zstate.get("ztest", 8.0), "zwrite": zstate.get("zwrite", 0.0),
        }
        programs[key] = {"vs": (code["vs"], "4_0"), "ps": (code["ps"], "4_0")}
        which_ones.append(key)
        manifest[shader_name] = dict(kernel=name + ".hlsl", defines={}, group="hand", outputs=[], inputs3d=[], inputs2d=[t[0] for t in textures], mipped=[],
                                     flat=False, params=[], floats=[g[0] for g in glob["vs"] + glob["ps"]], textures=[t[0] for t in textures])
        print("  %-28s vertex program %6d bytes, pixel %6d, %2d values, %2d textures, blend %s" % (name, len(d3d11.strip(code["vs"])), len(d3d11.strip(code["ps"])),
                                                                                                 len(glob["vs"]) + len(glob["ps"]), len(textures), blend), flush=True)
    computes = []
    for name, src, shared in [(key_of(n, d)[3:], kgen.generate(n, d, "hlsl_cs")[0], CARD[n]) for n, d, _ in card_ones] + \
                             [(n, head + open(os.path.join(HERE, "shaders", f), encoding="utf-8").read(), {}) for n, f, head in CARD_HAND]:
        code = card_program(compiler, name, src)
        open(os.path.join(BUILD, "cs_" + name + ".hlsl"), "w", newline="\n").write(src)
        buffers, bindings = W.reflect(code)
        threads = [int(t) for t in re.search(r"numthreads\((\d+), (\d+), (\d+)\)", src).groups()]
        computes.append(("assets/smokelab/card/%s.compute" % name, 7407199000000500001 + len(computes), compute.packed("SmokeLab/" + name, d3d11.strip(code), buffers, bindings, threads, shared, W.SHAPE)))
        print("  %-28s compute program %7d bytes, %2d textures" % (name, len(d3d11.strip(code)), sum(b["kind"] == W.TEXTURE for b in bindings)), flush=True)
    path = os.path.join(into, called + ".bundle") if only else os.path.join(OUT, "kernels-windows.bundle")
    data = W.write_bundle(path, which_ones, programs, ksp, computes)
    found = W.check(path, which_ones)
    # (what each kernel reads and writes, for whoever works on them: kept beside the compiled programs, not in the repository)
    if not only: json.dump(dict(param_rows=kgen.PARAM_ROWS, mips=kgen.MIPS, shaders=manifest), open(os.path.join(BUILD, "kernels.json"), "w"), indent=1)
    print("wrote %s: %d bytes, %d shaders and %d compute shaders, read back and checked (%s)" % (path, len(data), len(found), len(computes), ", ".join(sorted(set(p for v in found.values() for p in v)))))


if __name__ == "__main__":
    args = sys.argv[1:]
    jobs = JOBS
    if "--jobs" in args:
        i = args.index("--jobs"); jobs = int(args[i + 1]); del args[i:i + 2]
    only = into = None
    called = "kernels-try"
    card_only = "--card" in args
    if card_only: args.remove("--card")
    if "--as" in args:                      # (another name for the try-out bundle, kernels-try-a: all that begin so are laid over the engine's own, by name)
        i = args.index("--as"); called = args[i + 1]; del args[i:i + 2]
    if "--only" in args:
        i = args.index("--only"); only = args[i + 1].split(","); del args[i:i + 2]
        i = args.index("--try"); into = args[i + 1]; del args[i:i + 2]
        assert os.path.isdir(into), into
    if len(args) != 1 or args[0].startswith("-"):
        raise SystemExit(__doc__)
    if card_only and not only: raise SystemExit("--card goes with --only and --try")
    main(args[0], jobs, only, into, called, card_only)
