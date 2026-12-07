# Lanternwake - split_steps.py
# Cuts a long footsteps recording (16-bit PCM .wav) into single steps: finds each step's onset from the loudness,
# keeps a short piece from just before it, fades it out, and writes <out>_1.wav, <out>_2.wav ... (the game picks one
# at random). Run:  python split_steps.py <input.wav> <output prefix> [max steps]
import sys, wave
import numpy as np

src, prefix = sys.argv[1], sys.argv[2]
most = int(sys.argv[3]) if len(sys.argv) > 3 else 8
w = wave.open(src)
ch, width, rate, n = w.getnchannels(), w.getsampwidth(), w.getframerate(), w.getnframes()
assert width == 2, "16-bit wav only"
data = np.frombuffer(w.readframes(n), dtype=np.int16).reshape(-1, ch).astype(np.float32)
mono = np.abs(data).mean(axis=1)

hop = int(rate * 0.01)                                   # 10 ms loudness frames
env = np.array([mono[i:i + hop].mean() for i in range(0, len(mono) - hop, hop)])
floor, peak = np.percentile(env, 30), env.max()
level = floor + (peak - floor) * 0.25
onsets, last = [], -999
for i in range(1, len(env)):
    if env[i] > level and env[i - 1] <= level and i - last > 25:   # at least 250 ms apart
        onsets.append(i); last = i
print("found", len(onsets), "steps")

# Loudest steps first (cleanest), then keep them in time order.
scored = sorted(onsets, key=lambda i: -env[i:i + 15].max())[:most]
pieces = 0
for i in sorted(scored):
    start = max(0, i * hop - int(rate * 0.02))
    end = min(len(data), start + int(rate * 0.38))
    piece = data[start:end].copy()
    fade = np.linspace(1, 0, int(rate * 0.12))
    piece[-len(fade):] *= fade[:, None]
    piece[:int(rate * 0.004)] *= np.linspace(0, 1, int(rate * 0.004))[:, None]
    pieces += 1
    out = wave.open(f"{prefix}_{pieces}.wav", "wb")
    out.setnchannels(ch); out.setsampwidth(2); out.setframerate(rate)
    out.writeframes(np.clip(piece, -32768, 32767).astype(np.int16).tobytes())
    out.close()
print("wrote", pieces)
