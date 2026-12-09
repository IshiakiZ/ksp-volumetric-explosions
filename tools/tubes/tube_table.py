"""p143 (2026-12-06): the light inside a tube of smoke, tabulated by the direction it leaves toward the camera.

A trail is drawn as a Gaussian tube (extinction sigma0 exp(-d^2 / 2 r^2), r = 1 here). A point of it sends the camera
the sun's single scattering (exact, in closed form, at run time) plus the in-scattering of the rest of the light field
there, S(P, W) = int p(W . Om) L(P, Om) dOm (W the way the light leaves, toward the camera). Spherical harmonics to the
second degree get S wrong by 0.6 to 1.6 times in some directions (tube_mc_scan2.py: the light running along a thin
tube comes in sharp lobes), to the eighth within 3%, which is 81 numbers a point. So S itself is tabulated here on a
grid of directions W, from a Monte Carlo of the field's directions (2.5 x 5 degree bins at each point of the
cross-section, convolved with the phase function averaged over each bin).

Sources (as tube_mc.py): sun: E_sun = 1 at theta to the axis, light scattered once or more only; frame x toward the sun
across the axis, z the axis on the sun's side. sky / ground: radiance 1 from the upper / lower hemisphere, the axis at
theta to the vertical, the unscattered light too; frame x toward up across the axis, z the axis upward. Points with
y < 0 fold onto y > 0 with W's y turned over (W's azimuth negated).

    python tools/tubes/tube_table.py test [photons]      how fine the grid of W must be (errors of bilinear look-ups)
    python tools/tubes/tube_table.py build [photons] [omega] [step_deg] [out.npz]   -> out/tube_table.npz (or out.npz)
        S_sun, S_sky, S_gnd [tau0, theta, rho, alpha, gamma_W, phi_W] (float32)
"""
import math
import sys
import time
import numpy as np
import numba as nb

G1, G2, GMIX = 0.72, -0.25, 0.12
R = 4.5
NR, NA = 18, 8                                 # cross-section bins: rho 0.25 wide, alpha 22.5 degrees over [0, pi]
NG, NPH = 72, 72                               # direction bins: gamma (to the axis) 2.5 degrees, azimuth 5 degrees
TAU0 = np.array([0.05, 0.12, 0.25, 0.5, 1.0, 2.0, 4.0, 8.0, 16.0, 32.0])
THETA_DEG = np.array([4.0, 18.0, 36.0, 54.0, 72.0, 90.0])


@nb.njit(fastmath=True, inline="always")
def hg_cos(g, u):
    if abs(g) < 1e-4:
        return 1.0 - 2.0 * u
    s = (1.0 - g * g) / (1.0 - g + 2.0 * g * u)
    c = (1.0 + g * g - s * s) / (2.0 * g)
    return min(1.0, max(-1.0, c))


@nb.njit(fastmath=True)
def walk(x, y, dx, dy, dz, sigma0, omega, tally_from, tal):
    w = 1.0
    n = 0
    for step in range(4000000):
        s = -math.log(1.0 - np.random.random()) / sigma0
        x += dx * s
        y += dy * s
        r2 = x * x + y * y
        if r2 > R * R:
            if x * dx + y * dy >= 0.0:
                return
            continue
        if n >= tally_from:
            rho = math.sqrt(r2)
            ir = min(int(rho / R * NR), NR - 1)
            a = math.atan2(abs(y), x)
            ia = min(int(a / math.pi * NA), NA - 1)
            ddy = dy if y >= 0.0 else -dy
            ig = min(int(math.acos(max(-1.0, min(1.0, dz))) / math.pi * NG), NG - 1)
            ip = min(int((math.atan2(ddy, dx) + math.pi) / (2.0 * math.pi) * NPH), NPH - 1)
            tal[ir, ia, ig, ip] += w
        if np.random.random() < math.exp(-0.5 * r2):
            n += 1
            w *= omega
            if n > 50000 or w < 1e-6:
                return
            g = G2 if np.random.random() < GMIX else G1
            ct = hg_cos(g, np.random.random())
            st = math.sqrt(max(0.0, 1.0 - ct * ct))
            ph = 2.0 * math.pi * np.random.random()
            cp = math.cos(ph)
            sp = math.sin(ph)
            if abs(dz) > 0.99999:
                sg = 1.0 if dz > 0.0 else -1.0
                ndx = st * cp
                ndy = st * sp
                ndz = ct * sg
            else:
                tmp = math.sqrt(1.0 - dz * dz)
                ndx = st * (dx * dz * cp - dy * sp) / tmp + dx * ct
                ndy = st * (dy * dz * cp + dx * sp) / tmp + dy * ct
                ndz = -st * cp * tmp + dz * ct
            nn = math.sqrt(ndx * ndx + ndy * ndy + ndz * ndz)
            dx = ndx / nn
            dy = ndy / nn
            dz = ndz / nn


@nb.njit(fastmath=False, inline="always")
def erfinv(y):
    """Giles' approximation, then two Newton steps on erf."""
    if y >= 1.0 - 1e-15:
        return 6.0
    if y <= -1.0 + 1e-15:
        return -6.0
    w = -math.log((1.0 - y) * (1.0 + y))
    if w < 5.0:
        w = w - 2.5
        p = 2.81022636e-08
        p = 3.43273939e-07 + p * w
        p = -3.5233877e-06 + p * w
        p = -4.39150654e-06 + p * w
        p = 0.00021858087 + p * w
        p = -0.00125372503 + p * w
        p = -0.00417768164 + p * w
        p = 0.246640727 + p * w
        p = 1.50140941 + p * w
    else:
        w = math.sqrt(w) - 3.0
        p = -0.000200214257
        p = 0.000100950558 + p * w
        p = 0.00134934322 + p * w
        p = -0.00367342844 + p * w
        p = 0.00573950773 + p * w
        p = -0.0076224613 + p * w
        p = 0.00943887047 + p * w
        p = 1.00167406 + p * w
        p = 2.83297682 + p * w
    x = p * y
    for _ in range(2):
        d = 1.1283791670955126 * math.exp(-x * x)
        if d < 1e-300:
            break
        x -= (math.erf(x) - y) / d
    return x


@nb.njit(fastmath=False, inline="always")
def tau_inf(px, py, vx, vy, sigma0):
    """Optical depth from the point (px, py) of the cross-section along a direction whose part across the axis is
    (vx, vy), out to infinity (the tube Gaussian, r = 1)."""
    a2 = vx * vx + vy * vy
    if a2 < 1e-14:
        return 1e30
    a = math.sqrt(a2)
    pv = px * vx + py * vy
    sc = -pv / a2
    b2 = max(0.0, px * px + py * py - pv * pv / a2)
    return sigma0 * math.exp(-0.5 * b2) / a * 1.2533141373155003 * (1.0 + math.erf(a * sc * 0.7071067811865476))


@nb.njit(parallel=True, fastmath=False)
def det_field(kind, tau0, th, omega, PX, PY, D, xg, wg):
    """The first-order field, exactly: kind 0, the sun's once-scattered light (E = 1); 1 / 2, the sky's / the ground's
    unscattered light (radiance 1 from the upper / lower hemisphere). At the points (PX, PY), travel directions D [n, 3]
    (frame as the Monte Carlo's). Returns L [npts, n]. The once-scattered light: L1 = omega p(Om . -s) times the
    integral, over x = 1 - exp(-tau) from the point back along -Om, of exp(-tau_sun) at the point reached (Gauss-Legendre
    nodes xg, weights wg on [-1, 1])."""
    sigma0 = tau0 / math.sqrt(2.0 * math.pi)
    st = math.sin(th)
    ct = math.cos(th)
    npt = PX.shape[0]
    nd = D.shape[0]
    out = np.zeros((npt, nd))
    for k in nb.prange(npt):
        px = PX[k]
        py = PY[k]
        for i in range(nd):
            ox = D[i, 0]
            oy = D[i, 1]
            oz = D[i, 2]
            vx = -ox
            vy = -oy                                   # back along the light's way
            if kind != 0:
                up = ox * st + oz * ct                 # the env frame: up = (sin th, 0, cos th); the light comes from -Om
                if (kind == 1 and up >= 0.0) or (kind == 2 and up <= 0.0):
                    continue
                out[k, i] = math.exp(-tau_inf(px, py, vx, vy, sigma0))
                continue
            # the sun: phase function for the turn from the sun's way (-sin th, 0, -cos th) into Om
            c = -(ox * st + oz * ct)
            d1 = 1.0 + G1 * G1 - 2.0 * G1 * c
            d2 = 1.0 + G2 * G2 - 2.0 * G2 * c
            ph = ((1.0 - GMIX) * (1.0 - G1 * G1) / (d1 * math.sqrt(d1)) + GMIX * (1.0 - G2 * G2) / (d2 * math.sqrt(d2))) / (4.0 * math.pi)
            a2 = vx * vx + vy * vy
            if a2 < 1e-14:
                out[k, i] = omega * ph * math.exp(-tau_inf(px, py, st, 0.0, sigma0))
                continue
            a = math.sqrt(a2)
            pv = px * vx + py * vy
            sc = -pv / a2
            b2 = max(0.0, px * px + py * py - pv * pv / a2)
            cc = sigma0 * math.exp(-0.5 * b2) / a * 1.2533141373155003       # tau(s) = cc [erf(a(s - sc)/sqrt2) - erf(-a sc/sqrt2)]
            e0 = math.erf(-a * sc * 0.7071067811865476)
            ttot = cc * (1.0 - e0)
            if ttot < 1e-12:
                continue
            xmax = -math.expm1(-ttot)
            acc = 0.0
            for j in range(xg.shape[0]):
                x = 0.5 * xmax * (xg[j] + 1.0)
                tau = -math.log1p(-x)
                q = min(tau / cc + e0, 1.0 - 1e-15)
                s = sc + 1.4142135623730951 / a * erfinv(q)
                qx = px + s * vx
                qy = py + s * vy
                acc += wg[j] * math.exp(-tau_inf(qx, qy, st, 0.0, sigma0))
            out[k, i] = omega * ph * 0.5 * xmax * acc
    return out


@nb.njit(parallel=True, fastmath=True)
def run(kind, tau0, th, per, chunks, omega, seed, tally_from):
    """kind 0: the sun's scattered light; 1: the sky's; 2: the ground's. Returns the tally over sigma0 (path length
    per bin, by direction bin), summed over chunks, of the light from its tally_from-th scattering on."""
    sigma0 = tau0 / math.sqrt(2.0 * math.pi)
    tal = np.zeros((chunks, NR, NA, NG, NPH))
    ux = math.sin(th)
    uz = math.cos(th)
    for c in nb.prange(chunks):
        np.random.seed(seed + 7919 * c)
        for p in range(per):
            if kind == 0:
                y = (2.0 * np.random.random() - 1.0) * R
                walk(R, y, -math.sin(th), 0.0, -math.cos(th), sigma0, omega, tally_from, tal[c])
            else:
                chi = 2.0 * math.pi * np.random.random()
                nx = math.cos(chi)
                ny = math.sin(chi)
                u1 = np.random.random()
                u2 = np.random.random()
                rr = math.sqrt(u1)
                a1 = rr * math.cos(2.0 * math.pi * u2)
                a2 = rr * math.sin(2.0 * math.pi * u2)
                a3 = math.sqrt(max(0.0, 1.0 - u1))
                dx = -ny * a1 - nx * a3
                dy = nx * a1 - ny * a3
                dz = a2
                up = dx * ux + dz * uz
                if (kind == 1 and up >= 0.0) or (kind == 2 and up <= 0.0):
                    continue
                walk(R * nx, R * ny, dx, dy, dz, sigma0, omega, tally_from, tal[c])
    out = np.zeros((NR, NA, NG, NPH))
    for c in range(chunks):
        out += tal[c]
    return out / sigma0


def hg(c, g): d = 1 + g * g - 2 * g * c; return (1 - g * g) / (4 * math.pi * d * np.sqrt(d))
def phase(c): return (1 - GMIX) * hg(c, G1) + GMIX * hg(c, G2)


def dir_bins(sub=3):
    """Sub-sampled directions of each direction bin and their solid angles: D [NG, NPH, sub*sub, 3], dOm [NG, NPH]."""
    g0 = np.arange(NG) * math.pi / NG; p0 = -math.pi + np.arange(NPH) * 2 * math.pi / NPH
    fs = (np.arange(sub) + 0.5) / sub
    gs = g0[:, None] + fs[None, :] * math.pi / NG                                # [NG, sub]
    ps = p0[:, None] + fs[None, :] * 2 * math.pi / NPH                           # [NPH, sub]
    G = gs[:, None, :, None]; P = ps[None, :, None, :]
    D = np.stack(np.broadcast_arrays(np.sin(G) * np.cos(P), np.sin(G) * np.sin(P), np.cos(G)), -1)   # [NG, NPH, sub, sub, 3]
    w = np.broadcast_to(np.sin(G), D.shape[:-1])                                 # solid-angle weights of the sub-samples
    dOm = (np.cos(g0) - np.cos(g0 + math.pi / NG))[:, None] * (2 * math.pi / NPH) * np.ones((1, NPH))
    return D.reshape(NG, NPH, sub * sub, 3), (w / w.sum(axis=(2, 3), keepdims=True)).reshape(NG, NPH, sub * sub), dOm


DSUB, WSUB, DOM = dir_bins()


def kernel(Ws):
    """K [NG*NPH, n]: the phase function toward each W, averaged over each direction bin (times nothing: L is per bin)."""
    Ws = np.asarray(Ws, np.float64).reshape(-1, 3)
    c = np.einsum("gpsk,nk->gpsn", DSUB, Ws)
    return np.einsum("gpsn,gps->gpn", phase(c), WSUB).reshape(NG * NPH, -1)


def field(kind, tau0, th, photons, omega, seed=1, chunks=24, tally_from=None):
    """Path length per unit area by direction bin, per unit source: the 'L dOm' of each direction bin, [NR, NA, NG*NPH].
    tally_from: the sun's light from its first scattering (1), the sky's and ground's from none (0), unless given."""
    if tally_from is None:
        tally_from = 1 if kind == 0 else 0
    per = max(1, photons // chunks)
    tal = run(kind, float(tau0), th, per, chunks, omega, seed, tally_from)
    edges = np.linspace(0.0, R, NR + 1)
    area = (edges[1:] ** 2 - edges[:-1] ** 2)[:, None] * (math.pi / NA)           # both halves of a folded bin
    src = 2.0 * R * math.sin(th) if kind == 0 else math.pi * 2.0 * math.pi * R
    return (tal * (src / (per * chunks)) / area[:, :, None, None]).reshape(NR, NA, NG * NPH)


XG, WG = np.polynomial.legendre.leggauss(16)


def bin_points():
    rho = (np.arange(NR) + 0.5) * R / NR; alp = (np.arange(NA) + 0.5) * math.pi / NA
    Rr, Aa = np.meshgrid(rho, alp, indexing="ij")
    return (Rr * np.cos(Aa)).ravel(), (Rr * np.sin(Aa)).ravel()


def det_S(kind, tau0, th, omega, Ws):
    """The first-order part of S at the bins' middles toward directions Ws [n, 3]: [NR, NA, n]. kind 0: the sun's
    once-scattered light; 1 / 2: the sky's / ground's unscattered light."""
    PX, PY = bin_points()
    Dflat = DSUB.reshape(-1, 3)
    dOm_sub = (DOM[:, :, None] * WSUB).reshape(-1)
    L = det_field(kind, float(tau0), th, omega, PX, PY, Dflat, XG, WG)          # [npts, nd]
    Ws = np.asarray(Ws, np.float64).reshape(-1, 3)
    out = np.zeros((L.shape[0], Ws.shape[0]))
    for i0 in range(0, Ws.shape[0], 64):                                         # the phase kernel in pieces
        K = phase(Dflat @ Ws[i0:i0 + 64].T)                                      # [nd, m]
        out[:, i0:i0 + 64] = (L * dOm_sub[None, :]) @ K
    return out.reshape(NR, NA, -1)


def check(photons):
    """The exact first order plus the Monte Carlo's higher orders against the Monte Carlo of all orders."""
    rng = np.random.default_rng(7)
    Wt = rng.normal(size=(200, 3)); Wt /= np.linalg.norm(Wt, axis=1, keepdims=True)
    Kt = kernel(Wt)
    edges = np.linspace(0, R, NR + 1); area = (edges[1:] ** 2 - edges[:-1] ** 2)[:, None] * (math.pi / NA)
    rho_c = 0.5 * (edges[1:] + edges[:-1])
    for kind, thd, tau0 in ((0, 54.0, 0.12), (0, 54.0, 1.0), (0, 18.0, 4.0), (1, 54.0, 0.12), (1, 72.0, 2.0), (2, 36.0, 4.0)):
        th = math.radians(thd)
        t1 = time.time()
        allmc = (field(kind, tau0, th, photons, 0.999, seed=21) @ Kt).reshape(NR, NA, -1)
        first = det_S(kind, tau0, th, 0.999, Wt)
        rest = (field(kind, tau0, th, photons, 0.999, seed=22, tally_from=2 if kind == 0 else 1) @ Kt).reshape(NR, NA, -1)
        new = first + rest
        sig = tau0 / math.sqrt(2 * math.pi) * np.exp(-0.5 * rho_c ** 2)
        wts = (sig[:, None] * area)[:, :, None]
        a = (allmc * wts).sum((0, 1)) / wts.sum(); b = (new * wts).sum((0, 1)) / wts.sum()
        r = b / a
        rr = [np.median(new[k] / np.maximum(allmc[k], 1e-12)) for k in (0, 2, 4, 8, 12)]
        print(f"{['sun', 'sky', 'ground'][kind]:6s} theta {thd:4.0f} tau0 {tau0:5.2f}: (exact first + MC rest) / MC all, "
              f"weighted over the cross-section: {r.min():.3f}..{r.max():.3f} (median {np.median(r):.3f}); by ring (median) "
              + " ".join(f"{x:.3f}" for x in rr) + f"; first order's share {np.median((first * wts).sum((0, 1)) / wts.sum() / b):.2f}"
              f"  ({time.time() - t1:.0f} s)", flush=True)


def wgrid(step):
    gam = np.radians(np.arange(0.0, 180.0 + 1e-6, step)); phi = np.radians(np.arange(-180.0, 180.0 - 1e-6, step))
    G, P = np.meshgrid(gam, phi, indexing="ij")
    return gam, phi, np.stack([np.sin(G) * np.cos(P), np.sin(G) * np.sin(P), np.cos(G)], -1)


def interp_w(Sg, gam, phi, Ws):
    """Bilinear look-up of S on the (gamma, phi) grid at directions Ws [n, 3]: Sg [..., ng, nphi] -> [..., n]."""
    g = np.arccos(np.clip(Ws[:, 2], -1, 1)); p = np.arctan2(Ws[:, 1], Ws[:, 0])
    dg = gam[1] - gam[0]; dp = phi[1] - phi[0]
    fg = np.clip(g / dg, 0, len(gam) - 1 - 1e-9); i0 = fg.astype(int); tg = fg - i0
    fp = (p - phi[0]) / dp; j0 = np.floor(fp).astype(int); tp = fp - j0
    j0 %= len(phi); j1 = (j0 + 1) % len(phi)
    i1 = np.minimum(i0 + 1, len(gam) - 1)
    return ((1 - tg) * (1 - tp) * Sg[..., i0, j0] + tg * (1 - tp) * Sg[..., i1, j0]
            + (1 - tg) * tp * Sg[..., i0, j1] + tg * tp * Sg[..., i1, j1])


def test(photons):
    rng = np.random.default_rng(5)
    Wt = rng.normal(size=(400, 3)); Wt /= np.linalg.norm(Wt, axis=1, keepdims=True)
    Kt = kernel(Wt)
    edges = np.linspace(0, R, NR + 1); area = (edges[1:] ** 2 - edges[:-1] ** 2)[:, None] * (math.pi / NA)
    rho_c = 0.5 * (edges[1:] + edges[:-1])
    for kind, thd, tau0 in ((0, 54.0, 0.5), (0, 54.0, 2.0), (0, 90.0, 2.0), (0, 18.0, 2.0), (1, 54.0, 1.0), (2, 54.0, 1.0)):
        t1 = time.time()
        Lf = field(kind, tau0, math.radians(thd), photons, 0.999, seed=3)
        exact = Lf @ Kt                                                          # [NR, NA, 400]
        sig = tau0 / math.sqrt(2 * math.pi) * np.exp(-0.5 * rho_c ** 2)
        wts = (sig[:, None] * area)[:, :, None]
        ex_w = (exact * wts).sum((0, 1)) / wts.sum()
        line = f"{['sun', 'sky', 'ground'][kind]:6s} theta {thd:4.0f} tau0 {tau0:4.1f}:"
        for step in (22.5, 15.0, 10.0, 7.5):
            gam, phi, Wg = wgrid(step)
            Sg = (Lf @ kernel(Wg.reshape(-1, 3))).reshape(NR, NA, len(gam), len(phi))
            ip = interp_w(Sg, gam, phi, Wt)
            ip_w = (ip * wts).sum((0, 1)) / wts.sum()
            rw = ip_w / ex_w
            rb = (ip[:4] / np.maximum(exact[:4], 1e-12)).ravel()
            line += f"  {step:4.1f} deg: weighted {rw.min():.3f}..{rw.max():.3f} (rms {np.sqrt(((rw - 1) ** 2).mean()):.3f}), inner bins {np.percentile(rb, 1):.2f}..{np.percentile(rb, 99):.2f}"
        print(line + f"  ({time.time() - t1:.0f} s)", flush=True)


def build(photons, omega, step, dst="out/tube_table.npz"):
    """The first order exactly (det_S), the rest by Monte Carlo (the innermost ring's averaged round the axis)."""
    gam, phi, Wg = wgrid(step)
    W = Wg.reshape(-1, 3)
    Kg = kernel(W)
    shape = (len(TAU0), len(THETA_DEG), NR, NA, len(gam), len(phi))
    out = {k: np.zeros(shape, np.float32) for k in ("S_sun", "S_sky", "S_gnd")}
    for i, t0 in enumerate(TAU0):
        t1 = time.time()
        for j, thd in enumerate(THETA_DEG):
            th = math.radians(thd)
            for kind, key in ((0, "S_sun"), (1, "S_sky"), (2, "S_gnd")):
                first = det_S(kind, t0, th, omega, W)
                rest = (field(kind, t0, th, photons, omega, seed=1 + 100 * i + 10 * j + kind,
                              tally_from=2 if kind == 0 else 1) @ Kg).reshape(NR, NA, -1)
                rest[0] = rest[0].mean(axis=0, keepdims=True)
                out[key][i, j] = (first + rest).reshape(NR, NA, len(gam), len(phi))
        print(f"tau0 {t0:5.2f} done ({time.time() - t1:.0f} s): sun at 90 deg toward the side, on the axis "
              f"{out['S_sun'][i, -1, 0, 0, len(gam) // 2, len(phi) // 2]:.4f}", flush=True)
    np.savez(dst, **out, tau0=TAU0, theta_deg=THETA_DEG, gamma=gam, phi=phi, R=R, NR=NR, NA=NA,
             omega=omega, g=np.array([G1, G2, GMIX]), photons=photons)
    print("wrote", dst, out["S_sun"].shape)


if __name__ == "__main__":
    mode = sys.argv[1] if len(sys.argv) > 1 else "test"
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 2000000
    if mode == "test":
        test(n)
    elif mode == "check":
        check(n)
    else:
        build(n, float(sys.argv[3]) if len(sys.argv) > 3 else 0.999, float(sys.argv[4]) if len(sys.argv) > 4 else 15.0,
              sys.argv[5] if len(sys.argv) > 5 else "out/tube_table.npz")
