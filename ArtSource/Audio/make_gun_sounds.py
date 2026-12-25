# Lanternwake - make_gun_sounds
# Cuts, layers and mixes the guns' and blades' sounds out of CC0 recordings (the whooshes are made here from noise) (sources and links: lanternwake-sound-list.md).
#   python -I make_gun_sounds.py <folder with the unpacked recordings> <folder to write the .ogg files to>
# A sound is a list of layers: (recording, start, length, and how it's changed). Everything ends up mono, 44.1 kHz.
import sys, subprocess, site, glob, os
sys.path.append(site.getusersitepackages())
import numpy as np
from scipy.signal import butter, sosfilt, resample_poly

SRC, OUT = sys.argv[1], sys.argv[2]
RATE = 44100
found = {os.path.basename(p): p for p in glob.glob(SRC + '/**/*.*', recursive=True)}
cache = {}


def load(name):
    """name = a file, or folder:file where two packs use the same name."""
    if name not in cache:
        pack, _, f = name.rpartition(':')
        path = next(p for p in glob.glob(f'{SRC}/{pack}/**/*.*', recursive=True) if os.path.basename(p) == f) if pack else found[f]
        raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-ac', '1', '-ar', str(RATE), '-f', 'f32le', '-'], capture_output=True).stdout
        cache[name] = np.frombuffer(raw, np.float32).astype(float)
    return cache[name]


def cut(name, start=0., length=None, at=0., gain=1., pitch=1., low=None, high=None, fade=.03, hold=None):
    """One layer. gain is against its own loudest point; low / high = only below / above this many Hz; hold = seconds until it has died away to a third."""
    x = load(name)
    a = int(start * RATE); x = x[a:a + int(length * RATE)] if length else x[a:]
    if pitch != 1:
        x = resample_poly(x, 200, int(round(200 * pitch)))
    if low: x = sosfilt(butter(2, low, 'low', fs=RATE, output='sos'), x)
    if high: x = sosfilt(butter(2, high, 'high', fs=RATE, output='sos'), x)
    if hold: x = x * np.exp(-np.arange(len(x)) / RATE / hold * 1.1)
    n = min(len(x), int(fade * RATE)); x = x.copy(); x[-n:] *= np.linspace(1, 0, n) ** 1.5; k = min(len(x), 60); x[:k] *= np.linspace(0, 1, k)
    return at, x / (np.abs(x).max() + 1e-9) * gain


def mix(name, *layers, level=.9, drive=0.):
    end = max(int(at * RATE) + len(x) for at, x in layers); y = np.zeros(end)
    for at, x in layers:
        i = int(at * RATE); y[i:i + len(x)] += x
    y = sosfilt(butter(2, 28, 'high', fs=RATE, output='sos'), y)      # rumble below hearing only eats up loudness
    y /= np.abs(y).max() + 1e-9
    if drive: y = np.tanh(y * (1 + drive)) / np.tanh(1 + drive)       # rounds the sharpest peak off, so the body can be louder
    y *= level
    path = f'{OUT}/{name}.ogg'
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(RATE), '-ac', '1', '-i', '-', '-c:a', 'libvorbis', '-q:a', '6', path], input=y.astype(np.float32).tobytes(), check=True)
    print(f'{name:18s} {len(y) / RATE:.2f}s')


CLICKS, FIRST, MORE, LEVER = 'equipment_clicks3.wav', 'First Shell.mp3', 'Subsequent Shells.mp3', 'gun_reload.2.ogg'


def parts():
    click = lambda at_in, **k: cut(CLICKS, at_in, k.pop('length', .10), **k)
    # ---- Coach Shotgun
    mix('shotgun_open', click(1.46, length=.16, pitch=.72, gain=.7), cut('metal_slam_01.ogg', .04, .25, at=.07, gain=1, pitch=1.15, low=5000), cut('metal_hit_03.ogg', .02, .2, at=.09, gain=.25, pitch=.8))
    mix('shotgun_close', cut('metal_slam_01.ogg', .04, .22, gain=1, pitch=1.3), cut('metal_sheet_05.ogg', 0, .15, gain=.7, pitch=.95, low=6000), click(2.79, at=.035, pitch=.8, gain=.45))
    for i, (f, a) in enumerate(((FIRST, .63), (MORE, 1.01), (MORE, 1.01)), 1):
        mix(f'shell_in_{i}', cut(f, a, .2, gain=1, low=5500, pitch=(1, 1, .93)[i - 1]), cut('wood_hit_05.ogg', .05, .08, at=.01, gain=.35, pitch=1.3))
    for i, p in enumerate((1.5, 1.7, 1.35), 1):
        mix(f'shell_drop_{i}', cut('wood_hit_05.ogg', .05, .08, gain=.8, pitch=p), cut('metal_hit_04.ogg', .02, .1, gain=.3, pitch=1.2), cut('wood_hit_06.ogg', .01, .08, at=.11 + .02 * i, gain=.35, pitch=p), cut('wood_hit_06.ogg', .01, .08, at=.19 + .02 * i, gain=.15, pitch=p * 1.1), level=.7)
    # ---- Revolver
    mix('revolver_open', click(2.79, length=.14, pitch=.95, gain=.9), cut('clipload1.wav', .03, .12, at=.06, gain=.7, pitch=1.15))
    mix('revolver_close', cut('clipload1.wav', .03, .13, gain=1, pitch=1.05), click(.86, at=.03, gain=.55, pitch=.9), cut('metal_slam_01.ogg', .04, .12, gain=.3, pitch=1.9))
    for i, (f, a, p) in enumerate((('singlebullet1.wav', .09, 1.), ('clipload2.wav', .07, .85), ('singlebullet1.wav', .09, 1.12)), 1):
        mix(f'round_in_{i}', cut(f, a, .13, gain=1, pitch=p, low=7000), level=.75)
    mix('gun_cock', click(7.23, length=.07, gain=.55, pitch=.8), click(4.28, length=.1, at=.055, gain=1, pitch=.82))
    mix('cylinder_turn', click(5.09, length=.05, gain=.6, pitch=1.), click(8.62, length=.07, at=.045, gain=.9, pitch=1.05), level=.7)
    t, ticks = 0., []
    for k in range(15):      # spun by the thumb: quick ticks that slow down
        ticks.append(click(8.62 if k % 2 else 5.09, length=.05, at=t, gain=.9 - .04 * k, pitch=1.15 - .01 * k, fade=.02)); t += .026 + .0045 * k
    mix('cylinder_spin', *ticks, level=.7)
    # ---- Lever Rifle
    mix('lever_down', cut(LEVER, .10, .26, gain=1), click(4.28, at=.11, gain=.35, pitch=.8))
    mix('lever_up', cut(LEVER, .66, .30, gain=1, fade=.08), cut('clipload1.wav', .03, .12, at=.05, gain=.5))
    for i, p in enumerate((1., .94), 1):
        mix(f'round_gate_{i}', cut(MORE, .68, .12, gain=.5, pitch=p, low=6000), cut(MORE, 1.01, .18, at=.10, gain=1, pitch=p * 1.05))
    # ---- shared
    mix('gun_dry', cut('switch_01.ogg', .02, .06, gain=.8), click(5.09, length=.05, gain=.7, pitch=.9), level=.8)
    for i, (a, l) in enumerate(((.07, .19), (.07, .19)), 1):
        mix(f'gun_draw_{i}', cut('gunreload1.wav', a, l, gain=.8, low=3500, pitch=(.8, .9)[i - 1], fade=.08), click(10.55, length=.15, at=.07, gain=.5, low=4000), level=.6)
    for i, (f, p) in enumerate((('mw:metal_hit_02.ogg', .85), ('cc:metal_02.ogg', 1.05), ('mw:metal_hit_02.ogg', .95)), 1):
        gaps = ((0, 1), (.13, .5), (.21, .25), (.26, .12)); mix(f'case_drop_{i}', *[cut(f, 0, .16, at=t * (1 + .1 * i), gain=g, pitch=p * (1 + .05 * k), high=1200, low=9000) for k, (t, g) in enumerate(gaps)], cut('wood_hit_06.ogg', .01, .06, gain=.3, pitch=1.4), level=.6)
    # ---- Harpoon Gun
    mix('harpoon_home', cut('metal_slam_01.ogg', .04, .22, gain=1), cut('wood_hit_08.ogg', .01, .14, gain=.7, pitch=1.1), click(2.79, at=.05, gain=.35, pitch=.8))
    mix('reel_click', *[click(8.62, length=.05, at=.1 * k, gain=.9, pitch=.85) for k in range(3)], level=.7)
    mix('rope_taut', cut('wood_hit_09.ogg', .02, .11, gain=1), cut('mw:wood_squeak_01.ogg', 0, .3, at=.03, gain=.4, pitch=.8, fade=.12), cut('wood_cracking_01.ogg', .02, .1, at=.01, gain=.3, pitch=.7), level=.8)
    # ---- where it lands: a sharp start, then what the surface does
    for i, (f, c) in enumerate((('Impact 2.wav', 2), ('Impact 5.wav', 4), ('Impact 10.wav', 3)), 1):
        a = {'Impact 2.wav': .03, 'Impact 5.wav': .07, 'Impact 10.wav': .10}[f]
        mix(f'impact_rock_{i}', cut(f, a, .35, gain=1, high=250, hold=.12, fade=.1), cut(f'wood_cracking_0{c}.ogg', .01, .12, gain=.6, pitch=1.2, high=1500), drive=.5)
    for i, (h, c) in enumerate(((3, 1), (7, 4), (8, 2)), 1):
        mix(f'impact_wood_{i}', cut(f'wood_hit_0{h}.ogg', 0 if h == 3 else .01, .18, gain=1), cut(f'wood_cracking_0{c}.ogg', .01, .12, gain=.55), cut('wood_breaking_01.ogg', .03, .2, at=.02, gain=.25, hold=.08), drive=.5)
    for i, p in enumerate((1., 1.15, .9), 1):
        mix(f'impact_sand_{i}', cut('Impact 15.wav', .12, .3, gain=1, pitch=p, low=900, hold=.09), cut('wood_breaking_02.ogg', 0, .3, gain=.45, pitch=p, low=2600, hold=.12))
        mix(f'impact_grass_{i}', cut('Impact 11.wav', .07, .3, gain=1, pitch=p * 1.1, low=1000, hold=.09), cut(f'cc:paper_0{i}.ogg', 0, .3, gain=.4, high=700, low=5000, hold=.14))
    for i, f in enumerate(('04', '08', '14'), 1):
        mix(f'impact_water_{i}', cut(f'water:splash_{f}.ogg', .20 if f == '04' else .0, .6, gain=1, fade=.2), cut('water:splash_10.ogg', .01, .08, gain=.6, pitch=.8), level=.8)


def bang(name, near, length, **k):
    """A shot from a long recording, starting exactly where it goes off (near = about when, in seconds)."""
    x = np.abs(load(name)); a = int((near - .06) * RATE); part = x[a:a + int(.2 * RATE)]
    return cut(name, (a + int(np.argmax(part > part.max() * .15))) / RATE - .001, length, **k)


def shots():
    # Each gun: the real one's echo, the real one close up, and a low thump under it. The top is rounded off a little: warm, not painful.
    thump = lambda f, near, **k: bang(f, near, .35, low=k.pop('low', 140), hold=.1, fade=.1, **k)
    # Revolver: Smith & Wesson 642, with the Ruger Single Six's snap
    for i, (far, close, p) in enumerate(((.67, .80, 1.), (5.50, 6.22, .97), (.67, 6.22, .94)), 1):
        mix(f'shot_revolver_{i}', bang('V_22P.wav', far, 1.3, gain=.8, pitch=p, low=9000, hold=.45, fade=.5), bang('V_27P.wav', close, .12, gain=.8, pitch=p, low=11000), bang('S_14P.wav', .66, .05, gain=.35), thump('Pistol 2.wav', .07, gain=.55), drive=1.6)
    # Lever Rifle: Marlin 336 and Winchester 1894
    for i, (f, far, close) in enumerate((('I_17P.wav', .60, .74), ('L_17P.wav', 4.36, 7.00), ('I_17P.wav', 6.84, 7.00)), 1):
        mix(f'shot_rifle_{i}', bang(f, far, 1.6, gain=.9, pitch=.96, low=10000, hold=.6, fade=.6), bang('I_22P.wav', close, .12, gain=.8, low=12000), thump('Pistol 3.wav', .10, gain=.5), drive=1.8)
    # Coach Shotgun: Mossberg and Model 12, deeper
    for i, (f, far, g, close) in enumerate((('N_26P.wav', .78, 'N_30P.wav', 4.96), ('K_17P.wav', .90, 'K_22P.wav', .84), ('N_26P.wav', 7.95, 'N_30P.wav', 1.70)), 1):
        mix(f'shot_shotgun_{i}', bang(f, far, 1.8, gain=.9, pitch=.86, low=8000, hold=.6, fade=.7), bang(g, close, .14, gain=.7, pitch=.9, low=9000), thump('Shotgun 2.wav', .09, gain=.8, low=120), drive=2.2)


def whoosh(seconds, low, high, seed, at=0., gain=1., peak=.4, air=.25):
    """A blade through the air: noise whose pitch climbs from low to high (Hz) as it passes you, then falls away."""
    n = int(seconds * RATE); t = np.linspace(0, 1, n); r = np.random.default_rng(seed)
    near = np.where(t < peak, t / peak, (1 - t) / (1 - peak)); near = near * near * (3 - 2 * near)     # how close it is: 0, 1, 0
    noise = r.standard_normal(n); y = np.zeros(n); a = b = 0.
    f = low + (high - low) * near; k = 2 * np.sin(np.pi * f / RATE)
    for i in range(n):      # a filter that slides along with it
        a += k[i] * b; c = noise[i] - a - .45 * b; b += k[i] * c; y[i] = b
    hiss = sosfilt(butter(2, 5000, 'high', fs=RATE, output='sos'), noise)
    y = y / np.abs(y).max() + air * hiss / np.abs(hiss).max()
    return at, y * near ** 1.6 / np.abs(y).max() * gain


def ring(tones, seconds, at=0., gain=1.):
    """Steel ringing on: a few tones that don't fit together, the high ones dying first."""
    t = np.arange(int(seconds * RATE)) / RATE; y = sum(g * np.sin(2 * np.pi * f * t + f) * np.exp(-t * d) for f, d, g in tones)
    return at, y / np.abs(y).max() * gain


def blades():
    for i in (1, 2, 3):
        mix(f'swish_knife_{i}', whoosh(.20, 900, 2900 + 250 * i, i, peak=.4, air=.35), level=.55)
        mix(f'swish_cutlass_{i}', whoosh(.30, 350, 1500 + 150 * i, 10 + i, peak=.30, air=.25), whoosh(.24, 1500, 4200, 20 + i, at=.02, gain=.3, peak=.3), level=.75)
        mix(f'swish_axe_{i}', whoosh(.36, 140, 620 + 60 * i, 30 + i, peak=.36, air=.12), whoosh(.30, 700, 1700, 40 + i, at=.03, gain=.3, peak=.36), level=.9)
        # into a creature: a dull thud and a quick wet-less snap
        mix(f'blade_hit_{i}', cut('wood_hit_09.ogg', .02, .11, gain=1, pitch=1.2 + .1 * i, low=1800), cut(f'wood_cracking_0{i}.ogg', .01, .1, gain=.4, pitch=.8, low=5000), level=.75)
        mix(f'axe_hit_{i}', cut('wood_hit_09.ogg', .02, .11, gain=1, pitch=.75 + .05 * i, low=1200), cut('Impact 15.wav', .12, .25, gain=.6, low=500, hold=.07), cut('wood_cracking_04.ogg', 0, .12, gain=.4, pitch=.65), drive=.6)
        mix(f'chop_wood_{i}', cut(f'wood_hit_0{(3, 7, 8)[i - 1]}.ogg', 0, .18, gain=1, pitch=.8), cut('wood_breaking_01.ogg', .03, .3, at=.01, gain=.55, pitch=.8 + .08 * i, fade=.12), cut('wood_hit_09.ogg', .02, .11, gain=.7, pitch=.8), drive=.6)
        p = 1 + .05 * i; steel = [(1130 * p, 7, .5), (2490 * p, 9, .4), (3870 * p, 13, .3), (5620 * p, 19, .2), (7310 * p, 26, .12)]
        mix(f'parry_{i}', cut('mw:metal_hit_02.ogg', 0, .18, gain=1, pitch=.55 + .05 * i), cut('mw:metal_hit_04.ogg', .02, .13, gain=.7, pitch=.8), ring(steel, .8, gain=.45), level=.85, drive=.4)
        mix(f'blade_stone_{i}', cut('mw:metal_hit_05.ogg', .01, .12, gain=.9, pitch=.85 + .06 * i), cut('wood_cracking_02.ogg', .01, .1, gain=.5), ring([(f * 1.5, d * 2.2, g) for f, d, g in steel], .3, gain=.25), level=.75)
    # out of its sheath: a scrape that rises, then a faint ring
    for i in (1, 2):
        mix(f'blade_draw_{i}', whoosh(.26, 1800, 5200 + 400 * i, 60 + i, peak=.8, air=.5, gain=.5), ring([(2650, 9, .4), (4310, 11, .4), (6100 + 200 * i, 15, .3)], .6, at=.19, gain=.45), level=.5)
    mix('blade_guard', whoosh(.14, 1600, 3800, 71, peak=.5, air=.4, gain=.6), ring([(2300, 16, .4), (3900, 20, .3)], .3, at=.07, gain=.35), level=.45)


def landings():
    """The harpoon where it lands: heavier than a bullet, and the shaft hums as it quivers (75 a second, like HarpoonLooks.Quiver)."""
    t = np.arange(int(.5 * RATE)) / RATE
    hum = lambda f, g: (.03, np.sin(2 * np.pi * f * t) * (.55 + .45 * np.sin(75 * t)) * np.exp(-6 * t) * np.minimum(1, t * 200) * g)
    for i in (1, 2):
        p = 1 + .07 * i
        mix(f'harpoon_wood_{i}', cut('wood_hit_09.ogg', .02, .11, gain=1, pitch=.6 * p), cut(f'wood_hit_0{(3, 7)[i - 1]}.ogg', 0, .18, gain=.8, pitch=.7), cut('wood_breaking_01.ogg', .03, .25, at=.01, gain=.4, pitch=.8 * p, fade=.1), hum(118 * p, .30), drive=.6)
        mix(f'harpoon_stone_{i}', cut('mw:metal_hit_02.ogg', 0, .18, gain=1, pitch=.45 * p), cut('metal_slam_01.ogg', .04, .22, gain=.5), cut('wood_cracking_02.ogg', .01, .1, gain=.5), ring([(890 * p, 9, .5), (1970 * p, 13, .3), (3110 * p, 19, .2)], .5, gain=.3), level=.85, drive=.4)
        mix(f'harpoon_ground_{i}', cut('wood_hit_09.ogg', .02, .11, gain=1, pitch=.5 * p, low=900), cut('Impact 15.wav', .12, .25, gain=.6, low=700, hold=.07), hum(96 * p, .22), level=.85)
        mix(f'harpoon_creature_{i}', cut('wood_hit_09.ogg', .02, .11, gain=1, pitch=.7 * p, low=1200), cut('wood_cracking_04.ogg', 0, .12, gain=.35, pitch=.6), cut('mw:wood_squeak_01.ogg', 0, .3, at=.06, gain=.25, pitch=.7, fade=.12), level=.85)
        mix(f'harpoon_splash_{i}', cut(f'water:splash_{("04", "10")[i - 1]}.ogg', .20 if i == 1 else 0, .6, gain=1, pitch=.7 * p, fade=.25), cut('water:splash_10.ogg', .01, .12, gain=.8, pitch=.55), cut('Impact 15.wav', .12, .2, gain=.3, low=350, hold=.05), level=.85)


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    parts()
    shots()
    blades()
    landings()
