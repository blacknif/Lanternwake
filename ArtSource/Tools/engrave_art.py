# Lanternwake - engrave_art.py
# Draws the guns' engraving (white = cut into the metal or wood) for the build scripts: scrollwork in the manner of late
# 1800s gunmakers, our own maker's name and numbers, and a small lantern carved into the shotgun's stock.
#   python engrave_art.py        (ordinary Python with Pillow; writes ArtSource/Tools/engraving/*.png)
import math, os, random
from PIL import Image, ImageDraw, ImageFont
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "engraving")
MM = 16          # pixels per millimetre
SS = 2           # drawn bigger, then shrunk, for clean edges

class Sheet:
    """A drawing area measured in millimetres: left, bottom, width, height (z along, y up)."""
    def __init__(self, left, low, w, h):
        self.l, self.b, self.w, self.h = left, low, w, h
        self.im = Image.new("L", (round(w * MM * SS), round(h * MM * SS)), 0); self.d = ImageDraw.Draw(self.im)
    def p(self, x, y): return (x - self.l) * MM * SS, (self.b + self.h - y) * MM * SS
    def dot(self, x, y, r, v=255):
        a, b = self.p(x, y); r *= MM * SS; self.d.ellipse((a - r, b - r, a + r, b + r), fill=v)
    def stroke(self, pts, w0, w1, v=255):
        for i in range(len(pts) - 1):
            (x0, y0), (x1, y1) = pts[i], pts[i + 1]; n = max(1, int(math.hypot(x1 - x0, y1 - y0) / 0.05))
            for k in range(n):
                t = (i + k / n) / (len(pts) - 1); f = k / n
                self.dot(x0 + (x1 - x0) * f, y0 + (y1 - y0) * f, (w0 + (w1 - w0) * t) / 2, v)
    def save(self, name): self.im.resize((self.im.width // SS, self.im.height // SS), Image.LANCZOS).save(os.path.join(OUT, name + ".png"))

def curve(points, steps):
    p = [(2 * points[0][0] - points[1][0], 2 * points[0][1] - points[1][1])] + points + [(2 * points[-1][0] - points[-2][0], 2 * points[-1][1] - points[-2][1])]; out = []
    for i in range(1, len(p) - 2):
        for k in range(steps):
            t = k / steps
            out.append(tuple(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3) for a, b, c, d in zip(*p[i - 1:i + 3])))
    return out + [p[-2]]
def inside(poly, x, y):
    c = False
    for i in range(len(poly)):
        (a, b), (e, f) = poly[i - 1], poly[i]
        if (b > y) != (f > y) and x < (e - a) * (y - b) / (f - b) + a: c = not c
    return c
def gap(poly, x, y):
    best = 1e9
    for i in range(len(poly)):
        (a, b), (e, f) = poly[i - 1], poly[i]; l = (e - a) ** 2 + (f - b) ** 2 or 1e-9
        t = max(0, min(1, ((x - a) * (e - a) + (y - b) * (f - b)) / l)); best = min(best, math.hypot(x - a - t * (e - a), y - b - t * (f - b)))
    return best

def scrolls(s, ok, seed, big=4.2, small=1.2):
    """Fills the area where ok(x, y) = room left (mm) with leafy scrolls joined by stems, big ones first."""
    rnd = random.Random(seed); done = []
    room = lambda x, y: min([ok(x, y)] + [math.hypot(x - a, y - b) - r for a, b, r in done])
    r = big
    while r > small:
        for _ in range(1600):
            x, y = s.l + rnd.random() * s.w, s.b + rnd.random() * s.h
            if room(x, y) < r * 0.93: continue
            way, a0 = rnd.choice((-1, 1)), rnd.random() * 6.28
            near = min(done, key=lambda c: math.hypot(x - c[0], y - c[1]) - c[2], default=None)
            if near and math.hypot(x - near[0], y - near[1]) - near[2] - r < 1.2: a0 = math.atan2(near[1] - y, near[0] - x) - way * 0.5     # grows out of its neighbour
            done.append((x, y, r * 0.95)); turns = 1.45 * 6.28
            at = lambda t, k=1.0: ((lambda rr, a: (x + rr * math.cos(a), y + rr * math.sin(a)))(k * (r * 0.96 * (1 - t) ** 0.95 + r * 0.13), a0 + way * t * turns))
            s.stroke([at(k / 60) for k in range(61)], 0.36, 0.20); s.dot(*at(1.0), r * 0.09 + 0.05)
            n = 15 if r > 2 else 9
            for k in range(1, n):                                             # acanthus leaves lining the inside of the curl
                t = k / n * 0.72; (px, py), a = at(t), a0 + way * t * turns; l = r * (0.42 - 0.28 * t); q = []
                for j in range(6):
                    u = j / 5; q.append((px - l * u * math.cos(a + way * (0.25 + u * 0.9)), py - l * u * math.sin(a + way * (0.25 + u * 0.9))))
                s.stroke(q, 0.40 * min(1, r / 2.2), 0.08)
        r *= 0.88
    for _ in range(9000):                                                     # little leaf cuts in the gaps
        x, y = s.l + rnd.random() * s.w, s.b + rnd.random() * s.h
        if room(x, y) > 0.24:
            done.append((x, y, 0.24)); a = rnd.random() * 6.28
            s.stroke([(x + 0.42 * math.cos(a + u) * (1 - u / 3), y + 0.42 * math.sin(a + u) * (1 - u / 3)) for u in (0, .5, 1, 1.5)], 0.30, 0.08)
def border(s, poly, step=0.95):
    """A dotted line round the outline."""
    left = 0
    for i in range(len(poly)):
        (a, b), (e, f) = poly[i - 1], poly[i]; l = math.hypot(e - a, f - b); t = left
        while t < l: s.dot(a + (e - a) * t / l, b + (f - b) * t / l, 0.19); t += step
        left = t - l
def grow(poly, d):
    out = []
    for i, (x, y) in enumerate(poly):
        (a, b), (e, f) = poly[i - 1], poly[(i + 1) % len(poly)]; l = math.hypot(e - a, f - b) or 1; out.append((x + (f - b) / l * d, y - (e - a) / l * d))
    return out
def words(text, font, high, w, h, name):
    """Lettering high mm tall, in the middle of a w x h mm sheet."""
    s = Sheet(0, 0, w, h); size = 10
    f = lambda z: ImageFont.truetype(f"C:/Windows/Fonts/{font}", z)
    while True:
        b = s.d.textbbox((0, 0), text, font=f(size))
        if b[3] - b[1] >= high * MM * SS or b[2] - b[0] >= w * 0.96 * MM * SS: break
        size += 1
    s.d.text(((s.im.width - b[2] - b[0]) / 2, (s.im.height - b[3] - b[1]) / 2), text, font=f(size), fill=255); s.save(name)

os.makedirs(OUT, exist_ok=True)
# The shotgun's side plate: the same outline as PLATE in build_coachshotgun.py, in mm.
PLATE = curve([(-25.0, 43.0), (-22.5, 49.0), (-14.0, 54.5), (-1.0, 58.5), (15.0, 60.0), (36.0, 59.0), (45.5, 54.5), (54.0, 47.4), (66.0, 45.2), (104.0, 45.0), (114.5, 42.5), (119.5, 36.0), (114.5, 29.5), (104.0, 26.8), (60.0, 26.8),
               (15.0, 27.5), (-4.0, 30.2), (-17.0, 34.5), (-23.0, 38.5), (-24.9, 42.8)], 4)[:-1]
s = Sheet(-30, 22, 156, 42)
border(s, grow(PLATE, 3.5)); body = grow(PLATE, 4.1)
free = lambda x, y: (gap(body, x, y) if inside(body, x, y) else -1)
holes = [(12, 46, 9.6), (112, 36, 6.2), (82, 36, 3.6), (40, 35, 3.4), (-16.5, 44, 3.2)]
clear = lambda x, y: min([free(x, y)] + [math.hypot(x - a, y - b) - r for a, b, r in holes])
fade = lambda x, y: clear(x, y) if (x < 33 or x > 90 or (x < 47 and y > 42)) else -1      # scroll at both ends, plain in the middle for the name
scrolls(s, fade, 5); s.save("coach_plate")
words("Lanternwake", "georgiaz.ttf", 5.2, 38, 9, "maker_script")
words("LANTERNWAKE ARMS CO.  DRIFTWOOD HARBOUR   FLUID STEEL", "BOOKOSB.TTF", 2.3, 130, 5, "coach_rib")
words("LANTERNWAKE ARMS CO.  DRIFTWOOD HARBOUR   PAT. 1878", "BOOKOSB.TTF", 1.9, 96, 4, "revolver_rib")
# A square of scrollwork, for smaller places.
s = Sheet(0, 0, 40, 40); scrolls(s, lambda x, y: min(x, y, 40 - x, 40 - y), 11, 3.6, 1.0); s.save("scroll")
# The revolver's frame, behind and below the cylinder.
FR = [(-17.6, 37), (-16.6, 58), (-10.5, 72), (-3.6, 80), (1.6, 80), (2.6, 39.4), (46, 38.6), (47, 35.5), (44, 31), (37, 27.6), (10, 25.2), (-6, 26)]
s = Sheet(-24, 20, 76, 66); border(s, FR); hb = grow(FR, 0.7) if inside(FR, *grow(FR, 0.7)[3]) else grow(FR, -0.7)
holes = [(36, 32.5, 4.4), (2, 30, 4.4), (-10.5, 52, 4.0)]
scrolls(s, lambda x, y: min([gap(hb, x, y) if inside(hb, x, y) else -1] + [math.hypot(x - a, y - b) - r for a, b, r in holes]), 3, 3.6, 1.0); s.save("revolver_frame")
# A little ship's lantern, carved by some earlier owner.
s = Sheet(0, 0, 22, 30); L = lambda pts, w=0.8: s.stroke(pts, w, w)
L([(11 + 3.2 * math.cos(a / 10), 25 + 3.2 * math.sin(a / 10)) for a in range(0, 32)]); L([(6, 22), (8, 25), (14, 25), (16, 22), (6, 22)]); L([(6.5, 22), (5, 8), (17, 8), (15.5, 22)]); L([(4, 8), (4, 5.5), (18, 5.5), (18, 8), (4, 8)])
s.stroke([(11, 18.5), (9.2, 14.5), (9.6, 12), (11, 11), (12.4, 12), (12.8, 14.5), (11, 18.5)], 0.7, 0.7)
for a in (-0.5, 0.0, 0.5, math.pi - 0.5, math.pi, math.pi + 0.5): s.stroke([(11 + 8.2 * math.cos(a), 14.5 + 8.2 * math.sin(a)), (11 + 10.4 * math.cos(a), 14.5 + 10.4 * math.sin(a))], 0.7, 0.3)
s.save("lantern")
# The lever rifle's side plates (PANEL in build_leverrifle.py, in mm): a brig under sail on the left, scrollwork round the
# loading gate on the right.
PANEL = [(47.0, 17.5), (46.0, 27.0), (48.5, 45.0), (57.0, 59.5), (127.0, 60.5), (127.0, 17.0)]
grow_in = lambda poly, d: grow(poly, d) if inside(poly, *grow(poly, d)[3]) else grow(poly, -d)
oval = lambda cx, cy, a, b, n=60: [(cx + a * math.cos(k * 6.2832 / n), cy + b * math.sin(k * 6.2832 / n)) for k in range(n)]
pins = [(57, 43, 3.2), (119, 25, 3.2), (119, 52, 3.2)]
for name, hole in (("rifle_left", oval(88, 38.5, 24, 18.5)), ("rifle_right", oval(80, 35, 19, 10.5))):
    s = Sheet(40, 12, 93, 52); border(s, grow_in(PANEL, 2.0)); pb = grow_in(PANEL, 2.7)
    def ok(x, y):
        if not inside(pb, x, y) or inside(hole, x, y): return -1
        r = min([gap(pb, x, y), gap(hole, x, y)] + [math.hypot(x - a, y - b) - c for a, b, c in pins])
        return min(r, max(abs(x - 93) - 18.5, abs(y - 51.5) - 4.6)) if name == "rifle_right" else r     # room for the maker's name
    scrolls(s, ok, 8, 3.8, 1.0)
    if name == "rifle_left":
        ring = hole + hole[:1]; s.stroke(ring, 0.45, 0.45); border(s, oval(88, 38.5, 22.6, 17.1), 1.1)
        line = lambda pts, w=0.42: s.stroke(pts, w, w)
        line(curve([(73, 32.5), (74.5, 28.8), (82, 27.2), (95, 27.4), (101, 29.4), (104.5, 33.2)], 6), 0.55); line(curve([(73, 32.5), (82, 31.0), (95, 31.2), (104.5, 33.2)], 6), 0.5)       # hull
        line(curve([(74.6, 30.8), (82, 29.4), (95, 29.6), (102.6, 31.4)], 6), 0.28); line([(104.5, 33.2), (109, 36.2)], 0.45)
        for k in range(7): s.dot(78 + k * 3.2, 30.2, 0.32)
        for x, top in ((82.5, 52.5), (94.5, 53.5)):
            line([(x, 31.2), (x, top)], 0.45)
            for y0, y1, h in ((33.4, 39.6, 5.0), (40.4, 45.8, 4.1), (46.6, 50.6, 3.0)):                                    # sails, filled by the wind
                line([(x - h, y1), (x + h, y1)], 0.4); line(curve([(x - h, y1), (x - h - 0.2, (y0 + y1) / 2), (x - h * 1.12, y0)], 5), 0.38); line(curve([(x + h, y1), (x + h + 1.1, (y0 + y1) / 2), (x + h * 1.12, y0)], 5), 0.38)
                line(curve([(x - h * 1.12, y0), (x, y0 + 1.0), (x + h * 1.12, y0)], 5), 0.38)
                for q in (-0.45, 0.35): line([(x + h * q, y1 - 0.5), (x + h * q + 0.4, y0 + 1.4)], 0.2)
            line(curve([(x, top), (x - 2.0, top + 0.5), (x - 4.0, top - 0.3)], 5), 0.5)
        line([(109, 36.2), (94.5, 52)], 0.25); line([(109, 36.2), (99.6, 35.0), (97.2, 45.5)], 0.35); line([(73, 32.5), (82.5, 51)], 0.25)
        for row, y in enumerate((26.2, 24.4, 22.9)):
            w = 17.5 - row * 3.4; line([(88 - w + k * w / 30, y + 0.45 * math.sin(k * 0.95 + row * 1.7)) for k in range(61)], 0.32)
    s.save(name)
words("LANTERNWAKE ARMS CO.  DRIFTWOOD HARBOUR   PAT. 1874", "BOOKOSB.TTF", 2.4, 118, 5, "rifle_barrel")
# A compass rose, carved in the rifle's stock.
s = Sheet(0, 0, 30, 30); L = lambda pts, w=0.7: s.stroke(pts, w, w)
L(oval(15, 15, 9.2, 9.2) + oval(15, 15, 9.2, 9.2)[:1], 0.6); L(oval(15, 15, 7.6, 7.6) + oval(15, 15, 7.6, 7.6)[:1], 0.35)
for k in range(8):
    a = k * math.pi / 4; r = 13.2 if k % 2 == 0 else 7.2; q = lambda rr, t: (15 + rr * math.cos(t), 15 + rr * math.sin(t))
    L([q(2.6, a - math.pi / 4), q(r, a), q(2.6, a + math.pi / 4)], 0.6); L([(15, 15), q(r, a)], 0.3)
    if k % 2 == 0:
        for j in range(12): L([q(2.6 * (1 - j / 12), a + math.pi / 4), q(r * (1 - j / 12), a)] if j == 0 else [(15 + (q(2.6, a + math.pi / 4)[0] - 15) * (1 - j / 12), 15 + (q(2.6, a + math.pi / 4)[1] - 15) * (1 - j / 12)), q(r * (1 - j / 12), a)], 0.32)
s.save("compass")
# The knife's blade: an etched panel with a lantern between waves and scrolls, and a few words; and the maker's stamp.
# Drawn lying down, then stood up, as the blade points up.
from PIL import ImageFont, ImageDraw as _D
def text(s, line, font, high, x, y):
    f = ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", font), int(high * MM * SS * 1.35)); _D.Draw(s.im).text(s.p(x, y), line, font=f, fill=255, anchor="mm")
s = Sheet(0, 0, 72, 16); ln = lambda pts, w=0.4: s.stroke(pts, w, w)
frame = [(3, 2.2), (69, 2.2), (71, 8), (69, 13.8), (3, 13.8), (1, 8)]; border(s, frame, 0.9); ln(grow_in(frame, 0.9) + grow_in(frame, 0.9)[:1], 0.22)
text(s, "FAIR WINDS", "BOOKOSB.TTF", 2.3, 18.0, 8.0); text(s, "SAFE HARBOUR", "BOOKOSB.TTF", 2.3, 55.0, 8.0)
ln([(34.6, 4.6), (39.4, 4.6)], 0.5); ln([(35.0, 5.0), (35.4, 9.6), (38.6, 9.6), (39.0, 5.0)], 0.4); ln([(34.8, 9.8), (37, 11.6), (39.2, 9.8), (34.8, 9.8)], 0.4); s.dot(37, 12.1, 0.45)
ln([(37, 9.0), (36.2, 7.2), (37, 6.0), (37.8, 7.2), (37, 9.0)], 0.32)
for a, b in ((4, 33), (41, 68)):
    for y, k in ((11.7, 0), (4.3, 2)): ln([(a + 2 + (b - a - 4) * i / 60, y + 0.40 * math.sin(i * 0.52 + k)) for i in range(61)], 0.30)
s.im = s.im.transpose(Image.ROTATE_90); s.save("knife_etch")
s = Sheet(0, 0, 21, 9); text(s, "LANTERNWAKE", "BOOKOSB.TTF", 1.9, 10.5, 6.4); text(s, "DRIFTWOOD", "BOOKOSB.TTF", 1.35, 10.5, 3.9); text(s, "HARBOUR", "BOOKOSB.TTF", 1.35, 10.5, 1.9); s.save("knife_stamp")
# The cutlass: scrolls, a compass star and a line of words up the blade.
s = Sheet(0, 0, 170, 20); ln = lambda pts, w=0.4: s.stroke(pts, w, w)
frame = [(3, 2.5), (150, 3.5), (167, 10), (150, 16.5), (3, 17.5), (1.5, 10)]; border(s, frame, 1.1); fr = grow_in(frame, 1.1); ln(fr + fr[:1], 0.3)
text(s, "HOME BEFORE DARK", "BOOKOSB.TTF", 4.6, 84, 10.0)
scrolls(s, lambda x, y: min(gap(fr, x, y) if inside(fr, x, y) else -1, 30 - x), 21, 3.4, 1.0); scrolls(s, lambda x, y: min(gap(fr, x, y) if inside(fr, x, y) else -1, x - 137), 22, 3.0, 0.9)
s.im = s.im.transpose(Image.ROTATE_90); s.save("cutlass_etch")
# The axe: three curling waves for brass, and a burnt mark for the haft (an anchor under a lantern's rays).
def wave(s, x, y, k, w):
    s.stroke(curve([(x - 15 * k, y - 1.5 * k), (x - 8 * k, y + 0.5 * k), (x - 1 * k, y + 6.5 * k), (x + 6 * k, y + 8.5 * k), (x + 10.5 * k, y + 5.0 * k), (x + 8.8 * k, y + 1.4 * k), (x + 5.4 * k, y + 2.0 * k), (x + 5.6 * k, y + 4.2 * k)], 8), w * 0.5, w)
    s.stroke(curve([(x - 9 * k, y - 2.6 * k), (x - 2 * k, y + 1.6 * k), (x + 2.6 * k, y + 2.4 * k)], 8), w * 0.4, w * 0.8); s.stroke(curve([(x - 2 * k, y - 2.6 * k), (x + 5 * k, y - 1.2 * k), (x + 14 * k, y - 3.0 * k)], 8), w * 0.8, w * 0.3)
s = Sheet(0, 0, 56, 76)
for x, y, k in ((29, 51, 1.15), (31, 34, 1.3), (30, 17, 1.15)): wave(s, x, y, k, 1.5)
for x, y in ((14, 62), (45, 27), (46, 45), (14, 28)): s.dot(x, y, 0.9)
s.save("axe_waves")
s = Sheet(0, 0, 20, 64); L = lambda pts, w=1.0: s.stroke(pts, w, w)
L([(10, 12), (10, 40)], 1.3); L(oval(10, 43, 2.6, 2.6) + oval(10, 43, 2.6, 2.6)[:1], 1.0); L([(5, 35.5), (15, 35.5)], 1.2); L(curve([(2.6, 20.5), (4.2, 14.5), (10, 11), (15.8, 14.5), (17.4, 20.5)], 8), 1.4)
L([(2.6, 20.8), (1.4, 16.6), (5.4, 18.2), (2.6, 20.8)], 0.8); L([(17.4, 20.8), (18.6, 16.6), (14.6, 18.2), (17.4, 20.8)], 0.8)
for a in range(-2, 3): t = math.pi / 2 + a * 0.42; s.stroke([(10 + 5.4 * math.cos(t), 45 + 5.4 * math.sin(t)), (10 + 10.5 * math.cos(t), 45 + 10.5 * math.sin(t))], 0.9, 0.4)
s.save("axe_brand")
print("DONE", sorted(os.listdir(OUT)))
