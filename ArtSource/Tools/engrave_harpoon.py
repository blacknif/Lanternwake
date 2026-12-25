# Lanternwake - engrave_harpoon.py
# Draws the Harpoon Gun's engraving (white = cut in): a whale breaching inside a rope border for the brass left side,
# scrollwork and the maker's name for the lock plate, the barrel's lettering, and an anchor and knot carved in the stock.
#   python engrave_harpoon.py        (ordinary Python with Pillow; writes ArtSource/Tools/engraving/harpoon_*.png)
import math, os, random
HERE = os.path.dirname(os.path.abspath(__file__))
# Only engrave_art.py's drawing tools, not its pictures: running it whole would redraw every other weapon's engraving.
src = open(os.path.join(HERE, "engrave_art.py"), encoding="utf-8").read()
G = {"__file__": os.path.join(HERE, "engrave_art.py")}
exec(compile(src[:src.index("os.makedirs(OUT")], "engrave_art.py", "exec"), G)
Sheet, curve, inside, gap, scrolls, border, grow, words = (G[k] for k in "Sheet curve inside gap scrolls border grow words".split())
grow_in = lambda poly, d: grow(poly, d) if inside(poly, *grow(poly, d)[3]) else grow(poly, -d)
oval = lambda cx, cy, a, b, n=60: [(cx + a * math.cos(k * 6.2832 / n), cy + b * math.sin(k * 6.2832 / n)) for k in range(n)]

def rope(s, poly, step=1.5, w=0.30):
    """A rope laid along a closed outline: two lines with slanted strands between them."""
    left = 0.0
    for i in range(len(poly)):
        (a, b), (e, f) = poly[i - 1], poly[i]; l = math.hypot(e - a, f - b) or 1e-9; u, v = (e - a) / l, (f - b) / l; t = left
        while t < l:
            x, y = a + u * t, b + v * t
            s.stroke([(x - u * 0.55 + v * 0.62, y - v * 0.55 - u * 0.62), (x - u * 0.1 + v * 0.2, y - v * 0.1 - u * 0.2), (x + u * 0.1 - v * 0.2, y + v * 0.1 + u * 0.2), (x + u * 0.55 - v * 0.62, y + v * 0.55 + u * 0.62)], w, w); t += step
        left = t - l

# Left side of the brass breech (SIDE in build_harpoongun.py, in mm: z along, y up).
SIDE = [(-43.0, 52.0), (-43.0, 81.0), (-29.0, 92.0), (-11.0, 101.5), (10.0, 105.0), (40.0, 105.0), (40.0, 52.0)]
s = Sheet(-48, 48, 92, 62); ln = lambda pts, w=0.4: s.stroke(pts, w, w)
rope(s, grow_in(SIDE, 2.2)); fr = grow_in(SIDE, 3.6); ln(fr + fr[:1], 0.22)
# The whale: its back rising out of the sea to the right, belly grooves, a small eye, one flipper; its flukes behind.
back = curve([(-14.0, 63.5), (-9.0, 73.0), (-0.5, 83.5), (10.0, 91.0), (20.0, 94.6), (27.0, 94.0), (29.6, 90.6)], 10)
belly = curve([(29.6, 90.6), (27.8, 85.4), (22.6, 79.0), (17.0, 71.8), (13.4, 63.5)], 10)
jaw = curve([(29.4, 90.2), (24.0, 87.6), (18.0, 86.2), (14.4, 83.6)], 8)
ln(back, 0.62); ln(belly, 0.62); ln(jaw, 0.42); s.dot(13.2, 85.2, 0.55)
for k in range(5):                                             # grooves down its throat
    q = (k + 1) / 6; ln(curve([(28.2 - q * 11.5, 88.6 - q * 3.6), (23.6 - q * 10.6, 80.4 - q * 2.4), (17.0 - q * 8.4, 70.8 - q * 1.6), (13.4 - q * 7.0, 64.2)], 8), 0.24)
ln(curve([(9.0, 79.0), (3.6, 75.4), (0.4, 69.4), (1.4, 66.8), (6.6, 71.0), (11.0, 74.2)], 8), 0.46)      # flipper
random.seed(4)
for k in range(46):                                            # shading along its back
    i = random.randrange(8, len(back) - 14); (x, y), (e, f) = back[i], back[i + 1]; l = math.hypot(e - x, f - y); d = 0.9 + random.random() * 0.8; r = 1.4 + random.random() * 2.2
    s.stroke([(x + (f - y) / l * d, y - (e - x) / l * d), (x + (f - y) / l * (d + r) - 0.7, y - (e - x) / l * (d + r) - 0.5)], 0.26, 0.08)
fl = curve([(-31.0, 62.6), (-30.2, 68.0), (-31.6, 72.0), (-37.4, 75.4), (-31.4, 76.4), (-28.6, 74.4), (-25.6, 77.0), (-19.4, 77.2), (-25.0, 72.8), (-26.2, 68.0), (-24.6, 62.6)], 8); ln(fl, 0.55)
ln([(-28.6, 73.6), (-28.3, 64.0)], 0.24)
for x, y, h in ((31.5, 97.0, 0), (34.2, 93.5, 0), (32.8, 88.6, 0), (-17.6, 70.0, 0), (16.8, 66.6, 0), (19.6, 69.0, 0), (-19.4, 66.4, 0)): s.dot(x, y, 0.36)
for row, y in enumerate((61.8, 59.4, 57.4)):                   # the sea, breaking round it
    w0, w1 = (-36.5 + row * 1.2, 34.5 - row * 1.2)
    ln([(w0 + (w1 - w0) * k / 120, y + 0.72 * abs(math.sin(k * 0.235 + row * 0.8)) - 0.2) for k in range(121)], 0.34)
s.save("harpoon_whale")

# The lock plate on the right (LOCK in build_harpoongun.py, in mm): scrolls at both ends, plain in the middle for the name.
LOCK = curve([(-40.0, 62.0), (-37.0, 70.5), (-26.0, 77.0), (-8.0, 81.0), (12.0, 80.0), (26.0, 76.5), (36.0, 70.0), (38.0, 62.0), (34.0, 56.4), (14.0, 54.4), (-12.0, 54.2), (-32.0, 55.6), (-39.6, 61.0)], 4)[:-1]
s = Sheet(-48, 48, 92, 40); ins = grow_in(LOCK, 1.5); s.stroke(ins + ins[:1], 0.30, 0.30); body = grow_in(LOCK, 2.2)
holes = [(-8, 66, 9.6), (29.5, 63.5, 3.4), (-32.5, 63, 3.4)]
def ok(x, y):
    r = min([gap(body, x, y) if inside(body, x, y) else -1] + [math.hypot(x - a, y - b) - c for a, b, c in holes])
    return min(r, max(abs(x - 13.0) - 11.5, y - 68.0, 57.0 - y))                  # room for the words
scrolls(s, ok, 14, 3.4, 0.9); s.save("harpoon_lock")
words("Lanternwake", "georgiaz.ttf", 3.6, 24, 6, "harpoon_maker")
words("LANTERNWAKE ARMS CO.   LINE GUN No. 7", "BOOKOSB.TTF", 2.3, 62, 5, "harpoon_barrel")

# Carved in the stock: a fouled anchor.
s = Sheet(0, 0, 32, 40); L = lambda p, w=1.0: s.stroke(p, w, w)
L([(16, 8), (16, 30)], 1.3); L(oval(16, 32.6, 2.5, 2.5) + oval(16, 32.6, 2.5, 2.5)[:1], 0.9); L([(10, 27), (22, 27)], 1.2); s.dot(10, 27, 0.95); s.dot(22, 27, 0.95)
L(curve([(6.4, 16.2), (8.4, 10.6), (16, 7.2), (23.6, 10.6), (25.6, 16.2)], 10), 1.35)
for k in (1, -1): L([(16 + 9.7 * k, 17.6), (16 + 11.0 * k, 12.8), (16 + 6.8 * k, 14.4), (16 + 9.7 * k, 17.6)], 0.8)
line = curve([(17.6, 34.4), (22.6, 33.4), (21.0, 28.8), (13.2, 25.2), (11.2, 21.2), (16.2, 18.8), (20.6, 16.0), (18.8, 12.0), (12.6, 10.4), (10.4, 5.2), (14.4, 3.2)], 12)
for w, v in ((2.3, 0), (0, 0)):                                # the line passes over the shank: clear a gap for it first
    if w: s.stroke(line, w, w, 0)
s.stroke(line, 0.62, 0.62); s.save("harpoon_anchor")
print("DONE")
