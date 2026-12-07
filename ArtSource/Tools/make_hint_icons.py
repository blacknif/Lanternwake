# Lanternwake - make_hint_icons.py
# Draws the little white symbols for the in-game control hints (no words on screen: a key cap + one of these).
# Plain Python + numpy, no image library: shapes are signed distances, smoothed at the edge, written as PNG.
# Run:  python make_hint_icons.py <output folder>     (writes hint_<name>.png, 128 x 128, white on transparent)
import math, os, struct, sys, zlib
import numpy as np

N = 128
ys, xs = np.mgrid[0:N, 0:N].astype(np.float64) + 0.5


def seg(a, b, r):
    ax, ay = a; bx, by = b
    px, py = xs - ax, ys - ay
    dx, dy = bx - ax, by - ay
    t = np.clip((px * dx + py * dy) / max(dx * dx + dy * dy, 1e-9), 0, 1)
    return np.hypot(px - dx * t, py - dy * t) - r


def disk(c, r):
    return np.hypot(xs - c[0], ys - c[1]) - r


def ring(c, R, r):
    return np.abs(np.hypot(xs - c[0], ys - c[1]) - R) - r


def arc(c, R, r, a0, a1, steps=48):
    # a round-ended arc from angle a0 to a1 (degrees, y down), made of short segments
    d = np.full((N, N), 1e9)
    pts = [(c[0] + R * math.cos(math.radians(a)), c[1] + R * math.sin(math.radians(a)))
           for a in np.linspace(a0, a1, steps)]
    for p, q in zip(pts, pts[1:]):
        d = np.minimum(d, seg(p, q, r))
    return d


def tri(a, b, c):
    def edge(p, q):
        return (xs - p[0]) * (q[1] - p[1]) - (ys - p[1]) * (q[0] - p[0])
    e1, e2, e3 = edge(a, b), edge(b, c), edge(c, a)
    inside = ((e1 >= 0) & (e2 >= 0) & (e3 >= 0)) | ((e1 <= 0) & (e2 <= 0) & (e3 <= 0))
    d = np.minimum(np.minimum(seg(a, b, 0), seg(b, c, 0)), seg(c, a, 0))
    return np.where(inside, -d, d)


def head(end, direction, size):
    # an arrowhead whose base sits on the line's end, pointing on along the line
    dx, dy = direction; l = math.hypot(dx, dy); dx, dy = dx / l, dy / l
    tip = (end[0] + dx * size, end[1] + dy * size)
    bx, by = tip[0] - dx * size, tip[1] - dy * size
    nx, ny = -dy, dx
    return tri(tip, (bx + nx * size * 0.8, by + ny * size * 0.8), (bx - nx * size * 0.8, by - ny * size * 0.8))


def arc_end(c, R, a):
    return (c[0] + R * math.cos(math.radians(a)), c[1] + R * math.sin(math.radians(a)))


def arc_tangent(a, forward=True):
    s = 1 if forward else -1
    return (-math.sin(math.radians(a)) * s, math.cos(math.radians(a)) * s)


def u(*ds):
    out = ds[0]
    for d in ds[1:]:
        out = np.minimum(out, d)
    return out


C = (64, 64)
icons = {}
icons["fire"] = u(ring(C, 34, 6), seg((64, 8), (64, 36), 6), seg((64, 92), (64, 120), 6),
                  seg((8, 64), (36, 64), 6), seg((92, 64), (120, 64), 6), disk(C, 8))
icons["reload"] = u(arc(C, 38, 8, -50, 230), head(arc_end(C, 38, -50), arc_tangent(-50, False), 22))
icons["drop"] = u(seg((64, 12), (64, 70), 8), tri((34, 60), (94, 60), (64, 96)), seg((22, 114), (106, 114), 7))
icons["throw"] = u(arc((66, 112), 52, 8, 190, 300), head(arc_end((66, 112), 52, 300), arc_tangent(300), 20))
icons["flame"] = u(disk((64, 84), 30), tri((35, 76), (93, 76), (64, 10)), seg((40, 122), (88, 122), 5))
icons["flare"] = u(disk(C, 18), *[seg(arc_end(C, 32, a), arc_end(C, 54, a), 6) for a in range(0, 360, 45)])
icons["ring"] = u(disk((30, 64), 11), arc((30, 64), 32, 6, -42, 42), arc((30, 64), 52, 6, -42, 42), arc((30, 64), 72, 6, -40, 40))
icons["pull"] = u(seg((30, 26), (64, 58), 8), seg((64, 58), (98, 26), 8), seg((30, 66), (64, 98), 8), seg((64, 98), (98, 66), 8))
icons["letgo"] = u(seg((30, 30), (98, 98), 9), seg((98, 30), (30, 98), 9))
icons["steer"] = u(ring(C, 34, 7), disk(C, 11), *[seg(C, arc_end(C, 54, a), 5) for a in range(0, 360, 45)])
icons["speed"] = u(tri((64, 8), (38, 44), (90, 44)), tri((64, 120), (38, 84), (90, 84)), seg((64, 40), (64, 88), 6))
icons["leave"] = u(seg((28, 16), (28, 112), 6), seg((28, 16), (72, 16), 6), seg((28, 112), (72, 112), 6),
                   seg((50, 64), (100, 64), 7), tri((122, 64), (96, 42), (96, 86)))
icons["radar"] = u(ring(C, 48, 5), ring(C, 25, 4), seg(C, (98, 30), 6), disk(C, 8))
# unstuck: a boat hull with an arrow lifting it up
icons["unstuck"] = u(tri((16, 82), (112, 82), (88, 112)), tri((16, 82), (88, 112), (40, 112)),
                     seg((64, 70), (64, 34), 7), head((64, 34), (0, -1), 20))
icons["swing"] = u(arc((60, 104), 52, 9, 200, 305), head(arc_end((60, 104), 52, 305), arc_tangent(305), 22),
                   arc((64, 104), 34, 4, 220, 300))
icons["use"] = u(tri((64, 6), (52, 64), (76, 64)), tri((64, 122), (52, 64), (76, 64)),
                 tri((6, 64), (64, 52), (64, 76)), tri((122, 64), (64, 52), (64, 76)), disk(C, 12))


def write_png(path, alpha):
    a = (np.clip(alpha, 0, 1) * 255).astype(np.uint8)
    rgba = np.zeros((N, N, 4), np.uint8); rgba[..., :3] = 255; rgba[..., 3] = a
    raw = b"".join(b"\x00" + rgba[y].tobytes() for y in range(N))
    def chunk(t, d): return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", N, N, 8, 6, 0, 0, 0)) \
          + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)


out = sys.argv[1]
os.makedirs(out, exist_ok=True)
for name, d in icons.items():
    write_png(os.path.join(out, f"hint_{name}.png"), 0.5 - d)   # 1 px soft edge
print("wrote", len(icons), "icons to", out)
