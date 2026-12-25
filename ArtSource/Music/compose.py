# Lanternwake - compose.py
# Two original pieces written as notes: "Lantern Nocturne" (a quiet night, after Chopin's manner) and "Sunlit Sails"
# (a sunny island, after Mozart's). Writes a .mid (one track per instrument, for swapping in real instruments) and an
# .ogg played on real recorded instruments (instruments.py; run get_instruments.py once first), or on simple ones built
# here if those aren't there.
#   python compose.py [nocturne|sails]     (needs numpy, scipy and ffmpeg)
import sys, os, re, struct, subprocess, zlib
from concurrent.futures import ThreadPoolExecutor
import numpy as np
from scipy.signal import fftconvolve, butter, sosfilt
import instruments
SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
STEP = dict(c=0, d=2, e=4, f=5, g=7, a=9, b=11)

def pitch(n):
    """'fs5' -> midi number (c4 = 60; s sharp, b after the letter = flat)."""
    return STEP[n[0]] + (1 if n[1] == 's' else -1 if n[1:-1] == 'b' else 0) + 12 * (int(n[-1]) + 1)

def bars(text, size):
    """'fs5:5 g5:1 | ...' -> one list of (at, midi, length) per bar, and every bar must add up."""
    out = []
    for i, bar in enumerate(text.split('|')):
        t, notes = 0.0, []
        for tok in bar.split():
            n, d = tok.split(':'); d = float(d)
            if n != 'r': notes.append((t, pitch(n), d))
            t += d
        assert abs(t - size) < 1e-6, f"bar {i + 1} adds up to {t}, not {size}: {bar}"
        out.append(notes)
    return out

KINDS = {'': (0, 4, 7), 'm': (0, 3, 7), '7': (0, 4, 7, 10), 'm7': (0, 3, 7, 10), 'dim': (0, 3, 6)}
def chord(name):
    """'Fs7/As' -> (pitch classes, bass pitch class)"""
    top, _, low = name.partition('/')
    k = 2 if top[1:2] == 's' else 1
    pc = lambda s: STEP[s[0].lower()] + (1 if s[1:] == 's' else 0)
    root = pc(top[:k])
    return [(root + i) % 12 for i in KINDS[top[k:]]], pc(low) if low else root

def tones(pcs, low, n):
    """The next n chord notes from 'low' up."""
    return [m for m in range(low, low + 40) if m % 12 in pcs][:n]

class Piece:
    def __init__(self, name, size, bpm, beat):
        self.name, self.size, self.bpm, self.beat = name, size, bpm, beat   # size: units in a bar; beat: units in a beat
        self.parts, self.slow, self.length = {}, {}, 0
        self.harmony = {}
    def add(self, part, at, midi, length, vel, ring=None):
        self.parts.setdefault(part, []).append((at, midi, length, vel, ring or length))
    def line(self, part, bar, music, vel, up=0, shape=True):
        for i, notes in enumerate(music):
            for t, m, d in notes:
                swell = 0.88 + 0.12 * np.sin(np.pi * (i + t / self.size) / len(music)) if shape else 1   # a phrase rises and settles
                self.add(part, (bar + i) * self.size + t, m + up, d, vel * swell * (1.05 if t % self.beat == 0 else 0.95))
    def seconds(self):
        """Where every quarter unit falls in time, with the tempo easing at phrase ends (rubato)."""
        n = int((self.length + 2) * self.size * 4)
        rate = np.ones(n)
        for bar, k in self.slow.items():
            a, b = int(bar * self.size * 4), int((bar + 1) * self.size * 4)
            rate[a:b] = np.linspace(1, k, b - a)
        self.rate = rate
        return np.concatenate([[0], np.cumsum(60 / self.bpm / self.beat / 4 / rate)])

# ---------------------------------------------------------------- the pieces
def nocturne():
    p = Piece("Lantern Nocturne", 12, 50, 3)     # 12/8, B minor -> D major -> B minor, ending on B major: the lantern lit
    A = "Bm|Em/B|Fs7/As|Bm|G|Em|Bm/Fs Fs7|Bm"
    B = "D|A/Cs|Bm|Fsm|G|D/Fs|Em Fs7|Fs7"
    first = """fs5:5 g5:1 fs5:3 d5:3 | g5:4 fs5:1 e5:1 e5:3 b4:3 | e5:5 d5:1 cs5:3 as4:3 | d5:2 cs5:1 b4:6 r:3
      | b4:3 d5:3 g5:5 a5:1 | b5:5 a5:1 g5:3 e5:3 | fs5:4 e5:1 d5:1 cs5:4 d5:1 cs5:1 | b4:9 r:3"""
    again = """fs5:3 g5:.5 fs5:.5 f5:.5 fs5:.5 b5:1 fs5:3 d5:3 | g5:3 a5:.5 g5:.5 fs5:1 e5:1 e5:3 b4:3
      | e5:3 fs5:.5 e5:.5 ds5:.5 e5:.5 d5:1 cs5:3 as4:3 | d5:2 cs5:1 b4:3 r:1 b4:1 cs5:1 d5:1 e5:1 fs5:1
      | g5:5 fs5:1 g5:3 b5:3 | b5:3 e6:3 d6:1 cs6:1 b5:1 a5:1 g5:1 e5:1 | fs5:4 e5:1 d5:1 cs5:3 e5:1 d5:1 cs5:1 | b4:6 cs5:3 e5:3"""
    middle = """fs5:6 a5:3 fs5:3 | e5:6 cs5:3 e5:3 | d5:6 fs5:3 b5:3 | a5:9 fs5:3
      | b5:6 a5:3 g5:3 | fs5:6 a5:3 d6:3 | g5:3 b5:3 cs6:3 as5:3 | fs5:6 cs6:1 b5:1 as5:1 g5:1 fs5:1 e5:1"""
    coda = "b4:6 d5:3 fs5:3 | g5:6 e5:6 | fs5:9 d5:3 | ds5:12 | r:12"
    plan = ("Bm|Bm|" + A + "|" + A[:-2] + "Bm A7|" + B + "|" + A + "|Bm|Em/B|Bm|B|B").split('|')
    p.length = len(plan)
    for i, names in enumerate(plan):
        names = names.split()
        for h, nm in enumerate(names if len(names) == 2 else names * 2):
            pcs, low = chord(nm); at = i * 12 + h * 6; p.harmony[at] = pcs; p.harmony[at + 3] = pcs
            bass = 34 + (low - 34) % 12
            t = tones(pcs, bass + 7, 3); last = i >= len(plan) - 2
            if not last:                                       # the left hand: a low note, then up and back, pedal down
                for k, m in enumerate([bass, t[0], t[1], t[2], t[1], t[0]]):
                    p.add("Piano", at + k, m, 1, 0.50 if k == 0 else 0.30, ring=6 - k + 0.3)
            elif i == len(plan) - 2 and h == 0:                # the last chord, opened out by the harp
                for k, m in enumerate([35, 47, 54, 59]): p.add("Piano", at + k * .12, m, 12, 0.36, ring=20)
                for k, m in enumerate(tones(pcs, 47, 13)): p.add("Harp", at + 3 + k * .5, m, 1, 0.42 - k * .012, ring=9)
            if 10 <= i < 18 or 26 <= i < len(plan) - 1:        # quiet strings under the second time and the return
                if not (len(names) == 1 and h == 1):
                    d = 12 if len(names) == 1 else 6
                    p.add("Cellos", at, bass if bass >= 36 else bass + 12, d, 0.30)
                    for m in tones(pcs, 54, 3): p.add("Strings", at, m, d, 0.20)
            if 18 <= i < 26:                                   # the middle: harp ripples, fuller strings
                for k, m in enumerate(tones(pcs, 57, 6)): p.add("Harp", at + k, m, 1, 0.32, ring=5)
                if not (len(names) == 1 and h == 1):
                    d = 12 if len(names) == 1 else 6
                    p.add("Cellos", at, bass if bass >= 36 else bass + 12, d, 0.40)
                    for m in tones(pcs, 57, 4): p.add("Strings", at, m, d, 0.25)
            if (26 <= i < 34 or i in (35, 36, 37)) and not (len(names) == 1 and h == 1):
                for m in tones(pcs, 62, 3): p.add("Choir", at, m, 12 if len(names) == 1 else 6, 0.26)
    p.line("Piano", 2, bars(first, 12), 0.62)
    p.line("Piano", 10, bars(again, 12), 0.66)
    p.line("Violin", 18, bars(middle, 12), 0.50); p.line("Piano", 18, bars(middle, 12), 0.42, up=-12)
    p.line("Piano", 26, bars(first, 12), 0.68); p.line("Flute", 26, bars(first, 12), 0.26, up=12)
    p.line("Piano", 34, bars(coda, 12), 0.50, shape=False)
    # A clarinet answers in the gaps, a cello sings against the second verse.
    p.line("Clarinet", 5, bars("r:6 fs4:2 b4:2 cs5:2", 12), 0.32)
    p.line("Clarinet", 10, bars("d4:9 cs4:3 | b3:6 g4:6 | fs4:6 e4:6 | d4:6 r:6 | b3:6 d4:6 | e4:6 g4:6 | fs4:6 as4:6 | b4:6 a4:6", 12), 0.26)
    for b in (18, 26): p.add("Timpani", b * 12, 38 if b == 18 else 35, 6, 0.22)
    for b, m in ((2, 90), (10, 90), (26, 90), (37, 95)): p.add("Celesta", b * 12, m, 3, 0.16)
    p.slow = {1: .9, 5: .88, 9: .78, 13: .9, 17: .75, 21: .92, 25: .55, 29: .88, 33: .72, 35: .85, 36: .7, 37: .75}
    return p

def sails():
    p = Piece("Sunlit Sails", 8, 122, 2)          # 4/4, G major: a small rondo, A A' B A C A coda
    A1, A2 = "G|G|D7/Fs|G|C|G/D|Em A7|D", "G|G|D7/Fs|G|C|G/D|Am D7|G"
    B, C, E = "D|A7/Cs|D|D7|G|D/A|Em A7|D D7", "Em|B7/Ds|Em|B7|C|G/B|Am D7|D7", "C|D7|G|G"
    head = """g5:2 b5:1 a5:1 g5:2 d5:2 | b5:2 d6:1 c6:1 b5:2 g5:2 | a5:1 b5:1 c6:1 a5:1 fs5:2 d5:2 | g5:1 a5:1 b5:2 g5:2 r:2
      | e6:3 d6:1 c6:2 g5:2 | d6:3 c6:1 b5:2 g5:2 |"""
    a1 = head + "g5:1 fs5:1 e5:1 g5:1 cs6:1 b5:1 a5:1 g5:1 | fs5:2 a5:2 d6:2 r:2"
    a2 = head + "a5:1 b5:1 c6:1 a5:1 g5:1 fs5:1 e5:1 fs5:1 | g5:2 d5:2 g5:2 r:2"
    b = """fs5:1 r:1 a5:1 r:1 d6:2 cs6:1 d6:1 | e6:2 cs6:2 a5:2 g5:2 | fs5:1 r:1 a5:1 r:1 d6:2 e6:1 fs6:1 | fs6:3 e6:1 d6:2 c6:2
      | b5:1 d6:1 g6:2 fs6:1 e6:1 d6:2 | d6:1 cs6:1 d6:1 a5:1 fs5:2 a5:2 | g5:1 b5:1 e6:2 d6:1 cs6:1 b5:1 cs6:1 | d6:2 r:2 c6:1 b5:1 a5:1 fs5:1"""
    c = """b4:2 e5:2 g5:3 fs5:1 | fs5:2 ds5:2 b4:4 | e5:2 g5:2 b5:3 a5:1 | a5:2 fs5:2 ds5:4 | g5:2 c6:2 e6:3 d6:1 | d6:2 b5:2 g5:4
      | c6:1 b5:1 a5:1 c6:1 fs5:2 a5:2 | d5:1 e5:1 fs5:1 g5:1 a5:1 b5:1 c6:1 a5:1"""
    end = "c6:1 e6:1 g6:2 e6:2 c6:2 | c6:1 b5:1 a5:1 fs5:1 d5:2 fs5:2 | g5:2 b5:2 d6:2 b5:2 | g5:2 r:6"
    plan = "|".join([A1, A2, B, A2, C, A2, E]).split('|'); p.length = len(plan)
    for i, names in enumerate(plan):
        names = names.split(); final = i == len(plan) - 1; minor = 32 <= i < 40; full = i >= 40 or 8 <= i < 16
        for h, nm in enumerate(names if len(names) == 2 else names * 2):
            pcs, low = chord(nm); at = i * 8 + h * 4; p.harmony[at] = pcs; p.harmony[at + 2] = pcs
            bass = 36 + (low - 36) % 12
            if final:
                if h == 0:
                    for m in (43, 50, 55, 59, 62): p.add("Piano", at, m, 2, 0.5)
                    for m in (55, 59, 62, 67): p.add("Strings", at, m, 2, 0.4)
                    p.add("Pizzicato", at, 43, 2, 0.6); p.add("Timpani", at, 43, 3, 0.45)
                continue
            t = tones(pcs, 55, 3)
            for k, m in enumerate([t[0], t[2], t[1], t[2]]): p.add("Piano", at + k, m, 1, 0.34 if k else 0.40, ring=1.3)   # Alberti bass
            p.add("Pizzicato", at, bass, 1, 0.50)
            p.add("Pizzicato", at + 2, tones(pcs, bass + 5, 1)[0], 1, 0.34)
            if minor or full:
                for m in tones(pcs, 59, 3): p.add("Strings", at, m, 4, 0.22 if minor else 0.19)
            if full and h == 0 and low in (7, 2): p.add("Timpani", at, 43 if low == 7 else 38, 2, 0.25)
    p.line("Piano", 0, bars(a1, 8), 0.60)
    p.line("Flute", 8, bars(a2, 8), 0.46); p.line("Piano", 8, bars(a2, 8), 0.46)
    p.line("Violin", 16, bars(b, 8), 0.44); p.line("Celesta", 16, bars(b, 8), 0.20)
    p.line("Flute", 24, bars(a2, 8), 0.50)
    p.line("Clarinet", 32, bars(c, 8), 0.52)
    p.line("Violin", 40, bars(a2, 8), 0.40); p.line("Flute", 40, bars(a2, 8), 0.40); p.line("Piano", 40, bars(a2, 8), 0.44)
    p.line("Violin", 48, bars(end, 8), 0.42, shape=False); p.line("Flute", 48, bars(end, 8), 0.42, shape=False); p.line("Piano", 48, bars(end, 8), 0.46, shape=False)
    # Answers: the clarinet in the rests, thirds under the last verse, a harp sweep back into the tune.
    p.line("Clarinet", 11, bars("r:6 b4:1 d5:1", 8), 0.36); p.line("Clarinet", 27, bars("r:6 b4:1 d5:1", 8), 0.40)
    p.line("Clarinet", 40, bars("""b4:2 d5:1 c5:1 b4:2 b4:2 | g5:2 b5:1 a5:1 g5:2 d5:2 | fs5:1 g5:1 a5:1 fs5:1 d5:2 a4:2 | b4:1 d5:1 g5:2 d5:2 r:2
      | c6:3 b5:1 g5:2 e5:2 | b5:3 a5:1 g5:2 d5:2 | e5:1 g5:1 a5:1 e5:1 c5:2 a4:2 | b4:2 b4:2 b4:2 r:2""", 8), 0.30)
    for b in (15, 23, 39):
        pcs = chord("D7" if b != 15 else "D")[0]
        for k, m in enumerate(tones(pcs, 62, 8)): p.add("Harp", b * 8 + 4 + k * .5, m, 1, 0.30, ring=3)
    p.slow = {15: .95, 23: .88, 31: .93, 39: .78, 47: .95, 50: .8}
    return p

# ---------------------------------------------------------------- the instruments (played for listening; the .mid takes real ones)
GM = dict(Piano=0, Celesta=8, Harp=46, Timpani=47, Pizzicato=45, Violin=40, Cellos=42, Strings=48, Choir=52, Clarinet=71, Flute=73)
PAN = dict(Piano=0, Celesta=.35, Harp=-.45, Timpani=.2, Pizzicato=.3, Violin=-.3, Cellos=.35, Strings=0, Choir=0, Clarinet=.2, Flute=-.15)
MIX = dict(Piano=1.0, Celesta=.6, Harp=.75, Timpani=.8, Pizzicato=.8, Violin=.55, Cellos=.6, Strings=.55, Choir=.5, Clarinet=.55, Flute=.6)

def struck(f, secs, vel, t60, bright, partials, stiff, seed, two=0.0004):
    """A struck or plucked string: partials that die away, high ones sooner; two strings a hair apart."""
    n = int(SR * secs); t = np.arange(n) / SR; out = np.zeros(n)
    rng = np.random.default_rng(seed)
    for k in range(1, partials + 1):
        fk = f * k * np.sqrt(1 + stiff * k * k)
        if fk > 11000: break
        amp = k ** -bright * np.exp(-k * (1 - vel) * 0.22) * abs(np.sin(np.pi * k * 0.13)) / 0.4
        d = 6.9 / (t60 / (1 + 0.22 * (k - 1)))
        env = 0.7 * np.exp(-d * 2.2 * t) + 0.3 * np.exp(-d * 0.7 * t)
        ph = rng.uniform(0, 6.28)
        out += amp * env * (np.sin(6.2832 * fk * t + ph) + np.sin(6.2832 * fk * (1 + two) * t + ph))
    a = int(SR * 0.003); out[:a] *= np.linspace(0, 1, a)
    return out / 2

def bowed(f, secs, vel, tone, attack, release, vib, seed, breath=0.0, voices=1, spread=0.0):
    """Anything that sustains. tone(harmonic number, frequency) gives each harmonic's strength; voices > 1 = a section."""
    n = int(SR * (secs + release)); t = np.arange(n) / SR; rng = np.random.default_rng(seed); out = np.zeros(n)
    for v in range(voices):
        rate = rng.uniform(4.8, 5.6); depth = vib * np.clip((t - 0.25) / 0.5, 0, 1)
        phase = 6.2832 * np.cumsum(f * (1 + rng.uniform(-spread, spread) + depth * np.sin(6.2832 * rate * t + rng.uniform(0, 6.28)))) / SR
        for k in range(1, 26):
            if f * k > 9000: break
            a = tone(k, f * k)
            if a > 0.002: out += a * np.sin(k * phase + rng.uniform(0, 6.28)) / voices ** 0.6
    if breath:
        lo, hi = min(f * 0.9, 8000), min(f * 3, 12000)
        out += breath * sosfilt(butter(2, [lo, hi], 'band', fs=SR, output='sos'), rng.normal(size=n))
    attack = min(attack, secs * 0.45)
    env = np.clip(t / attack, 0, 1) ** 1.3 * np.clip((secs + release - t) / release, 0, 1) ** 1.5
    return out * env * (0.9 + 0.1 * np.sin(np.pi * np.clip(t / max(secs, .1), 0, 1)))

peak = lambda x, c, w: np.exp(-((x - c) / w) ** 2)
def play(part, m, secs, vel):
    f = 440 * 2 ** ((m - 69) / 12); seed = zlib.crc32(f"{part}{m}".encode())
    if part == "Piano":
        t60 = 11 * 2 ** (-(m - 40) / 17); rel = 0.35
        x = struck(f, secs + rel, vel, t60, 1.15, 18, 0.0003, seed)
        n = min(len(x), int(SR * .03)); x[:n] += 0.03 * vel * np.random.default_rng(seed).normal(size=n) * np.linspace(1, 0, n) ** 3
        r = int(SR * rel); x[-r:] *= np.linspace(1, 0, r) ** 1.5; return x
    if part == "Harp": x = struck(f, secs + .8, vel, 5 * 2 ** (-(m - 50) / 20), 1.6, 12, 0.00005, seed); r = int(SR * .8); x[-r:] *= np.linspace(1, 0, r); return x
    if part == "Pizzicato": return struck(f, 0.9, vel, 1.1, 1.5, 10, 0.0001, seed) * 1.3
    if part in ("Celesta", "Timpani"):
        t = np.arange(int(SR * 2.5)) / SR
        modes = ((1, 1, 1.6), (2.0, .25, .9), (4.0, .30, .5), (6.3, .06, .2)) if part == "Celesta" else ((1, 1, 1.1), (1.5, .55, .8), (1.98, .35, .6), (2.44, .2, .4))
        x = sum(a * np.exp(-t / d) * np.sin(6.2832 * f * r * t) for r, a, d in modes if f * r < 15000)
        a = int(SR * .004); x[:a] *= np.linspace(0, 1, a); return x
    saw = lambda k, fk: k ** -1.25 * (1 + 0.8 * peak(fk, 500, 250) + 0.5 * peak(fk, 1400, 600)) * np.exp(-fk / 3200)
    if part == "Violin": return bowed(f, secs, vel, saw, .09, .18, .0045, seed, .004, 3, .0012) * .7
    if part == "Strings": return bowed(f, secs, vel, saw, .45, .6, .003, seed, .003, 5, .003) * .6
    if part == "Cellos": return bowed(f, secs, vel, saw, .30, .5, .003, seed, .003, 3, .002) * .7
    if part == "Choir": return bowed(f, secs, vel, lambda k, fk: k ** -.8 * (peak(fk, 420, 260) + .35 * peak(fk, 850, 300) + .10 * peak(fk, 2600, 500) + .05), .6, .9, .006, seed, .008, 6, .004) * .9
    if part == "Flute": return bowed(f, secs, vel, lambda k, fk: (1, .35, .16, .05, .02)[k - 1] if k < 6 else 0, .06, .12, .004, seed, .035)
    if part == "Clarinet": return bowed(f, secs, vel, lambda k, fk: (1 if k % 2 else .12) * k ** -1.1 * np.exp(-fk / 2600), .05, .10, .0015, seed, .006)

def render(p):
    at = p.seconds(); clock = lambda u: float(np.interp(u * 4, np.arange(len(at)), at))
    total = clock((p.length) * p.size) + 5
    mix = np.zeros((2, int(SR * total))); rng = np.random.default_rng(7)
    length = lambda part, u, ring: round(max(0.12, clock(u + ring) - clock(u)) * (0.96 if part in ("Flute", "Clarinet", "Violin") else 1), 2)
    want = {(part, m, length(part, u, ring), round(vel, 1)) for part, notes in p.parts.items() for u, m, d, vel, ring in notes}
    make = instruments.play if instruments.READY else lambda *k: np.vstack([play(*k)] * 2)
    if instruments.READY:
        for part in p.parts: [instruments.bank(b) for b in instruments.PARTS[part][0].values()]    # loaded once, before the threads want them
    with ThreadPoolExecutor(6) as pool:                                   # each different note is made once, several at a time
        cache = dict(zip(want, pool.map(lambda k: make(*k).astype(np.float32), want)))
    for part, notes in p.parts.items():
        stem = np.zeros_like(mix)
        for u, m, d, vel, ring in notes:
            t0 = max(0, clock(u) + rng.normal(0, 0.006))                 # people aren't exact
            x = cache[(part, m, length(part, u, ring), round(vel, 1))] * vel ** 1.4 * MIX[part]; i = int(t0 * SR); x = x[:, :mix.shape[1] - i]
            pan = PAN[part] if part != "Piano" or instruments.READY else np.clip((m - 64) / 60, -.4, .4)      # the real piano is spread already
            angle = (pan + 1) * np.pi / 4
            stem[0, i:i + x.shape[1]] += x[0] * np.cos(angle); stem[1, i:i + x.shape[1]] += x[1] * np.sin(angle)
        one = np.sqrt((stem ** 2).sum(0)); loud = np.sqrt(np.mean(one[:len(one) // 4410 * 4410].reshape(-1, 4410) ** 2, axis=1))
        now = 20 * np.log10(np.median(loud[loud > loud.max() * .03])); level = instruments.LEVEL[p.name.split()[0]][part] if instruments.READY else now
        mix += stem * 10 ** ((level - now) / 20)
        print(f"  {part:10} {now:6.1f} -> {level:6.1f} dB while playing", flush=True)
    # A small hall: noise dying away, its top softened.
    t = np.arange(int(SR * 2.6)) / SR; wet = np.zeros_like(mix)
    for c in range(2):
        ir = sosfilt(butter(1, [180, 4200], 'band', fs=SR, output='sos'), np.random.default_rng(c + 1).normal(size=len(t))) * np.exp(-t * 2.9)
        ir[:int(SR * .018)] = 0; ir /= np.sqrt(np.sum(ir ** 2))
        wet[c] = fftconvolve(mix[c], ir)[:mix.shape[1]]
    mix = mix + wet * (0.24 if instruments.READY else 0.30)
    mix = sosfilt(butter(2, 28, 'high', fs=SR, output='sos'), mix, axis=1)
    mix *= 0.8 / np.abs(mix).max(); n = int(SR * 2.5); mix[:, -n:] *= np.linspace(1, 0, n)
    return mix, total

def midi(p, path):
    PPU = 240                                                             # ticks per eighth note = one unit
    var = lambda n: bytes([(n >> s & 127) | (128 if s else 0) for s in (21, 14, 7, 0) if s == 0 or n >> s])
    def track(ev):
        ev.sort(key=lambda e: (e[0], e[1])); out, last = b'', 0
        for t, _, data in ev: out += var(t - last) + data; last = t
        out += b'\0\xff\x2f\0'; return b'MTrk' + struct.pack('>I', len(out)) + out
    p.seconds(); ev = [(0, 0, b'\xff\x03' + bytes([len(p.name)]) + p.name.encode()), (0, 0, b'\xff\x58\x04' + (bytes([12, 3, 36, 8]) if p.size == 12 else bytes([4, 2, 24, 8])))]
    last = None
    for i, r in enumerate(p.rate[::2]):
        us = int(60e6 / (p.bpm * r) / p.beat * 2)
        if us != last: ev.append((i * PPU // 2, 0, b'\xff\x51\x03' + us.to_bytes(3, 'big'))); last = us
    tracks = [track(ev)]
    for c, (part, notes) in enumerate(p.parts.items()):
        c = c if c < 9 else c + 1                                         # channel 10 is drums
        ev = [(0, 0, b'\xff\x03' + bytes([len(part)]) + part.encode()), (0, 0, bytes([0xC0 | c, GM[part]])), (0, 0, bytes([0xB0 | c, 10, int(64 + 60 * PAN[part])]))]
        for u, m, d, vel, ring in notes:
            a = round(u * PPU); ev.append((a, 2, bytes([0x90 | c, m, max(1, min(127, int(30 + vel * 110)))]))); ev.append((a + max(20, round(d * PPU) - 8), 1, bytes([0x80 | c, m, 0])))
        if part == "Piano" and p.size == 12:
            for h in range(p.length * 2 - 2): ev += [(h * 6 * PPU + 20, 0, bytes([0xB0 | c, 64, 127])), ((h + 1) * 6 * PPU - 5, 0, bytes([0xB0 | c, 64, 0]))]
        tracks.append(track(ev))
    open(path, 'wb').write(b'MThd' + struct.pack('>IHHH', 6, 1, len(tracks), PPU * 2) + b''.join(tracks))

def check(p):
    """Tune notes landing on a beat that aren't in the chord, for a look (some are meant: they lean and resolve)."""
    odd = [(int(u // p.size) + 1, u % p.size, part, m) for part in ("Piano", "Violin", "Flute", "Clarinet") for u, m, d, v, r in p.parts.get(part, [])
           if u in p.harmony and m % 12 not in p.harmony[u] and d >= 1]
    print("off-chord on a beat:", odd)

for key, make in (("nocturne", nocturne), ("sails", sails)):
    if len(sys.argv) > 1 and sys.argv[1] != key: continue
    p = make(); check(p); out = os.path.join(HERE, p.name.replace(' ', ''))
    midi(p, out + ".mid"); mix, total = render(p)
    raw = mix.T.astype('<f4').tobytes(); src = ["-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-"]
    heard = subprocess.run(["ffmpeg", "-hide_banner", *src, "-af", "ebur128=peak=true", "-f", "null", "-"], input=raw, capture_output=True).stderr.decode(errors="ignore")
    now = float(re.findall(r"I:\s+(-?[\d.]+) LUFS", heard)[-1]); top = float(re.findall(r"Peak:\s+(-?[\d.]+) dBFS", heard)[-1])
    gain = min(-19 - now, -1.5 - top)                                     # one level for the whole piece, so quiet stays quiet
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", *src, "-af", f"volume={gain}dB", "-c:a", "libvorbis", "-q:a", "6", out + ".ogg"], input=raw, check=True)
    print(f"  loudness {now + gain:.1f} LUFS, peak {top + gain:.1f} dB")
    print(p.name, f"{total:.0f} s", {k: len(v) for k, v in p.parts.items()})
