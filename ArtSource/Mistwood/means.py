# Lanternwake - Mistwood/means.py
# Writes the average colour of every painted surface to Paint/means.json. unity_pack.py uses it to keep the boards of one deck equally bright.
import glob, json, os
import numpy as np
from PIL import Image
H = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Paint")
json.dump({os.path.basename(f)[:-7]: [round(float(v), 4) for v in np.asarray(Image.open(f).convert("RGB").resize((64, 64), 4)).mean((0, 1)) / 255] for f in sorted(glob.glob(H + "/*_BC.png"))}, open(H + "/means.json", "w"), indent=0)
