# Lanternwake - Mistwood/kit_textures.py
# Copies the painted surfaces for Unity (a texture stack needs one size): colour at 2048 px, bumps and masks at 1024, which
# is hard to tell apart and keeps 30 surfaces lighter on the graphics card than 16 were before. Also paints the soft noise picture
# the shaders use for patches, moss, wind and the field's colours.   python kit_textures.py <Paint folder> <out folder>
import sys, os, glob, shutil
import numpy as np
from PIL import Image
A, B = sys.argv[1:3]; os.makedirs(os.path.join(B, "Textures"), exist_ok=True)
for f in sorted(glob.glob(os.path.join(A, "*.png"))):
    im = Image.open(f); out = os.path.join(B, "Textures", os.path.basename(f)); small = not f.endswith("_BC.png")
    if os.path.exists(out) and os.path.getmtime(out) > os.path.getmtime(f) and Image.open(out).size[0] == (1024 if small else 2048): continue
    if small: im.resize((1024, 1024), Image.BOX).save(out) if im.size[0] == 2048 else shutil.copyfile(f, out)
    elif im.size[0] == 2048: shutil.copyfile(f, out)
    else: Image.fromarray(np.tile(np.asarray(im), (3, 3, 1))[960:2112, 960:2112]).resize((2304, 2304), Image.LANCZOS).crop((128, 128, 2176, 2176)).save(out)
N = 1024; rng = np.random.default_rng(3); L = []
for waves, slope in ((4, 1.9), (9, 1.8), (20, 1.5), (45, 1.4)):
    f = np.fft.rfft2(rng.standard_normal((N, N))); r = np.hypot(np.fft.fftfreq(N)[:, None] * N, np.fft.rfftfreq(N)[None] * N); a = np.fft.irfft2(f * np.where(r > 0, (1 + (r / waves) ** 2) ** (-slope), 0), (N, N)); L.append(np.clip(.5 + (a - a.mean()) / a.std() * .125, 0, 1))
Image.fromarray((np.stack(L, -1) * 255 + .5).astype("u1")).save(os.path.join(B, "Mistwood_Noise.png")); print("textures ready", len(glob.glob(os.path.join(B, "Textures", "*.png"))))
