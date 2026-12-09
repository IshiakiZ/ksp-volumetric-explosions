"""p143 (2026-12-06): tube_table.py's table written for the game: out/tube_light.bin, which goes into the mod as
src/VolumetricExplosions/Textures/tube_light.bin (the build ships Textures/*.bin in its PluginData; Tubes.cs reads it).

A texture of half floats, RGB = (S_sun, S_sky, S_gnd): the light a point of a Gaussian tube scatters toward W, for the
sun's light from its second scattering on (per unit of the sun's irradiance: its first is worked out exactly in the
game) and the sky's and the ground's from their first (per unit radiance), r = 1. Laid out in blocks of 25 (W's azimuth
round the axis, -180 to 180 degrees in 15: the last column the first again, so the card's own bilinear filter reads
across the seam) by 13 (W's angle to the axis, 0 to 180 in 15), one block per point of the cross-section and case:
    x = rho * 25 + phi_W,  y = ((tau0 * n_theta + theta) * n_alpha + alpha) * 13 + gamma_W
File: b"TUB2", then int32 n_tau0, n_theta, n_rho, n_alpha, n_gamma, n_phi (with the seam column), width, height; then
float32 tau0[n_tau0], theta_deg[n_theta], R (the tube's reach in radii; rho's bins are R / n_rho wide, their middles
at (i + 0.5) R / n_rho), gamma_step, phi_first, phi_step (degrees), omega, G1, G2, GMix; then int32 the length of what
follows: the texels' width * height * 3 half floats, row by row from y = 0, as their high bytes all and then their low
bytes all, squeezed by deflate (raw, no zlib header): 8.5 MB where the half floats are 16.8 (the low bytes are noise,
the high ones nearly all alike).
    python tools/tubes/tube_export.py [in.npz] [out.bin]
"""
import struct
import sys
import zlib
import numpy as np

src = sys.argv[1] if len(sys.argv) > 1 else "out/tube_table.npz"
dst = sys.argv[2] if len(sys.argv) > 2 else "out/tube_light.bin"
T = np.load(src)
S = np.stack([T["S_sun"], T["S_sky"], T["S_gnd"]], -1)                              # [nt, nth, nr, na, ng, nphi, 3]
S = np.concatenate([S, S[:, :, :, :, :, :1]], axis=5)                                # the seam column
nt, nth, nr, na, ng, nph, _ = S.shape
tex = S.transpose(0, 1, 3, 4, 2, 5, 6).reshape(nt * nth * na * ng, nr * nph, 3)        # [y, x, 3]
h, w = tex.shape[:2]
assert w <= 16384 and h <= 16384, (w, h)
half = tex.astype("<f2")
assert np.isfinite(half).all()
b = np.ascontiguousarray(half).view(np.uint8).reshape(-1, 2)                         # (low, high) per half float
packed = np.concatenate([b[:, 1], b[:, 0]]).tobytes()
co = zlib.compressobj(9, zlib.DEFLATED, -15)
squeezed = co.compress(packed) + co.flush()
gam = np.degrees(T["gamma"]); phi = np.degrees(T["phi"])
g1, g2, gm = (float(x) for x in T["g"])
with open(dst, "wb") as f:
    f.write(b"TUB2")
    f.write(struct.pack("<8i", nt, nth, nr, na, ng, nph, w, h))
    f.write(np.asarray(T["tau0"], "<f4").tobytes())
    f.write(np.asarray(T["theta_deg"], "<f4").tobytes())
    f.write(struct.pack("<8f", float(T["R"]), float(gam[1] - gam[0]), float(phi[0]), float(phi[1] - phi[0]), float(T["omega"]), g1, g2, gm))
    f.write(struct.pack("<i", len(squeezed)))
    f.write(squeezed)
# read it back as the game does
with open(dst, "rb") as f:
    d = f.read()
assert d[:4] == b"TUB2"
off = 4 + 32 + 4 * (nt + nth) + 32
n = struct.unpack("<i", d[off:off + 4])[0]
raw = zlib.decompressobj(-15).decompress(d[off + 4:off + 4 + n])
m = w * h * 3
back = (np.frombuffer(raw[:m], np.uint8).astype(np.uint16) << 8 | np.frombuffer(raw[m:], np.uint8)).view("<f2").reshape(h, w, 3)
assert np.array_equal(back, half)
print(f"wrote {dst} ({len(d) / 1e6:.1f} MB): {w} x {h} texels, tau0 {list(T['tau0'])}, theta {list(T['theta_deg'])}; "
      f"largest S: sun {S[..., 0].max():.3f}, sky {S[..., 1].max():.3f}, ground {S[..., 2].max():.3f}; "
      f"rounding to half floats, worst {np.max(np.abs(half.astype(np.float32) - tex) / np.maximum(tex, 1e-6)):.4f}; read back the same")
