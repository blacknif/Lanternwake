# Lanternwake - instruments.py
# Plays compose.py's notes on real recorded instruments (samples/, fetched by get_instruments.py): for each note the nearest
# recording, softly or strongly played, tuned to the note, started on time and let go gently.
#   python instruments.py      (lists what each recording was measured as, to check the tuning)
import os, re, warnings
from functools import lru_cache
import numpy as np
from scipy.io import wavfile
from scipy.ndimage import map_coordinates
from scipy.signal import butter, sosfilt
SR = 44100
SAMPLES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "samples")
READY = os.path.isdir(os.path.join(SAMPLES, "Piano"))
STEP = dict(C=0, D=2, E=4, F=5, G=7, A=9, B=11)
PLUCKED = ("Piano", "Harp", "PizzHigh", "PizzLow", "Glock", "Timpani")
# part: (where from: lowest note -> instrument), fade in, let go (seconds)
PARTS = dict(Piano=({0: "Piano"}, 0, .45), Harp=({0: "Harp"}, 0, 1.2), Celesta=({0: "Glock"}, 0, 1.5), Timpani=({0: "Timpani"}, 0, 1.2), Pizzicato=({0: "PizzLow", 55: "PizzHigh"}, 0, .3),
             Violin=({0: "Violin"}, .05, .22), Flute=({0: "Flute"}, .025, .14), Clarinet=({0: "Clarinet"}, .025, .12), Cellos=({0: "Cellos"}, .16, .5),
             Strings=({0: "Cellos", 50: "Violas", 62: "Violins"}, .22, .7), Choir=({0: "Cellos", 48: "Violas"}, .5, 1.1))      # no free choir found: warm violas take its lines
# How loud each part sits while it plays (dB), as balanced in the first version.
LEVEL = dict(Lantern=dict(Piano=-14.4, Cellos=-23.5, Strings=-26, Harp=-25, Choir=-26.5, Violin=-20.5, Flute=-23, Clarinet=-24.5, Timpani=-32, Celesta=-36),
             Sunlit=dict(Piano=-15.3, Pizzicato=-27, Strings=-26, Timpani=-29.8, Flute=-18.5, Violin=-22.5, Celesta=-29, Clarinet=-22, Harp=-23))

def measured(x, lo, hi):
    """The pitch (midi) of a steady half second between lo and hi, by how well it lines up with itself."""
    a = int(SR * .35); m = x.mean(0)[a:a + 32768]; m = m - m.mean(); F = np.abs(np.fft.rfft(m * np.hanning(len(m)), 131072)) ** 2; ac = np.fft.irfft(F)
    f = lambda n: 440 * 2 ** ((n - 69) / 12); i, j = int(SR / f(hi)), int(SR / f(lo)) + 2; k = i + int(np.argmax(ac[i:j]))
    if 0 < k < len(ac) - 1: d = ac[k - 1] - 2 * ac[k] + ac[k + 1]; k = k + (0.5 * (ac[k - 1] - ac[k + 1]) / d if d else 0)
    return 69 + 12 * np.log2(SR / k / 440)

@lru_cache(None)
def bank(name):
    """[(midi, layer number, recording from its first sound on)] for one instrument."""
    out, folder = [], os.path.join(SAMPLES, name)
    for f in sorted(os.listdir(folder)):
        if not f.endswith(".wav") or re.search(r"rr2|_2\.wav", f, re.I): continue
        with warnings.catch_warnings(): warnings.simplefilter("ignore"); sr, x = wavfile.read(os.path.join(folder, f))
        x = (x.astype(np.float32) / (2 ** 31 if x.dtype == np.int32 else 2 ** 15)).T
        note = re.search(r"_([A-G])(#?)(-?\d)", f)
        layer = {"p": 1, "mp": 1, "mf": 2, "f": 2}.get((re.search(r"_(p|mp|mf|f)\.wav", f) or [0, ""])[1]) or int((re.search(r"_vl?(\d)", f) or [0, 1])[1])
        e = np.sqrt(np.convolve(x.mean(0) ** 2, np.ones(441) / 441, "same")[::441]); top = np.percentile(e[:300], 80) if name not in PLUCKED else e.max()
        on = max(0, (np.argmax(e > top * (.5 if name not in PLUCKED else .12)) - (3 if name not in PLUCKED else 1)) * 441)
        x = x[:, on:on + SR * 14]
        level = np.sqrt(np.mean(x[:, :SR] ** 2)) + 1e-9
        out.append([note and STEP[note[1]] + bool(note[2]) + 12 * (int(note[3]) + 1), layer, x / level * .1, f])
    if name == "Timpani":                                             # named by drum: its note is its strongest low tone
        for o in out:
            m = o[2].mean(0)[4000:4000 + 65536]; F = np.abs(np.fft.rfft(m * np.hanning(len(m)), 262144)); hz = np.arange(len(F)) * SR / 262144; k = (hz > 60) & (hz < 190)
            o[0] = 69 + 12 * np.log2(hz[k][np.argmax(F[k])] / 440)
        out = [o for o in out if o[1] >= 3]
    else:
        # Libraries number octaves differently: find by how many this one is off, then each recording's own few cents.
        off = 12 * round(float(np.median([(measured(o[2], o[0] - 18, o[0] + 30) - o[0]) / 12 for o in out if 45 < o[0] < 90])))
        if name in ("Piano", "Harp"): off = 0 if abs(off) > 12 else off
        for o in out:
            o[0] += off
            if name not in ("Piano", "Glock"):
                m = measured(o[2], o[0] - .7, o[0] + .7)
                if abs(m - o[0]) < .45: o[0] = m
    layers = sorted({o[1] for o in out})
    return [(o[0], layers.index(o[1]) / max(1, len(layers) - 1), o[2], o[3]) for o in out]

@lru_cache(None)
def play(part, m, secs, vel):
    """One note, both ears: (2, samples), every instrument at about the same loudness."""
    source, rise, go = PARTS[part]; name = source[max(k for k in source if m >= k)]; want = m + (12 if part == "Celesta" and m < 79 else 0)
    hard = np.clip((vel - .35) / .5, 0, 1)
    at, _, x, _ = min(bank(name), key=lambda o: abs(o[0] - want) + 1.6 * abs(o[1] - hard) + (3 if name not in PLUCKED and o[2].shape[1] < SR * secs else 0))
    n = int(SR * (secs + go)); step = 2 ** ((want - at) / 12); need = np.arange(n) * step
    keep = need < x.shape[1] - 2; y = np.zeros((2, n), np.float32)
    for c in range(2): y[c, keep] = map_coordinates(x[c], [need[keep]], order=3, prefilter=True, mode="nearest")
    end = int(keep.sum()); fade = min(end, int(SR * .3)) if end < n else 0
    if fade: y[:, end - fade:end] *= np.linspace(1, 0, fade)
    r = int(SR * rise); y[:, :r] *= np.sin(np.linspace(0, np.pi / 2, r)) ** 2 if r else 1
    g = int(SR * go); y[:, -g:] *= np.cos(np.linspace(0, np.pi / 2, g)) ** 2
    if part == "Choir": y = sosfilt(butter(1, 1500, fs=SR, output="sos"), y, axis=1)            # further back, softer
    return y

if __name__ == "__main__":
    for name in sorted(os.listdir(SAMPLES)):
        if os.path.isdir(os.path.join(SAMPLES, name)): print(name, " ".join(f"{re.sub(r'^.*?_(?=[A-G][#0-9-]|v|H)', '', f)[:7]}={at:.2f}" for at, l, x, f in bank(name)[::3]), flush=True)
