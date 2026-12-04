# Lanternwake - Bearing's voice with Kokoro TTS (free, offline, Apache 2.0): one WAV per line of
# Assets/Resources/Bearing/BearingLines.json into Assets/Resources/Bearing/Voice/<id>.wav (Unity picks them up by id).
# Voice: af_heart (Chu, 30 Nov: "K1 is the best"), speed 0.9.
#
# Setup once (any folder outside the project):
#   python -m venv tts-venv
#   tts-venv/Scripts/python -m pip install kokoro-onnx soundfile
#   download kokoro-v1.0.onnx and voices-v1.0.bin from
#   https://github.com/thewh1teagle/kokoro-onnx/releases/tag/model-files-v1.0
# Run:
#   tts-venv/Scripts/python bearing_voice_kokoro.py <folder with the two model files> <BearingLines.json> <Voice folder> [id ...]
# Give ids at the end to remake only those lines.
import json, os, sys, wave
import numpy as np
from kokoro_onnx import Kokoro

VOICE, LANG, SPEED = "af_heart", "en-us", 0.9

def save(path, audio, rate):
    peak = float(np.max(np.abs(audio))) or 1.0
    pcm = np.clip(audio / peak * 0.89, -1, 1)
    pad = np.zeros(int(rate * 0.12), dtype=np.float32)   # a breath of quiet either side
    pcm = np.concatenate([pad, pcm.astype(np.float32), pad])
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate)
        w.writeframes((pcm * 32767).astype("<i2").tobytes())

if __name__ == "__main__":
    model_dir, lines_path, out = sys.argv[1], sys.argv[2], sys.argv[3]
    only = set(sys.argv[4:])
    os.makedirs(out, exist_ok=True)
    k = Kokoro(os.path.join(model_dir, "kokoro-v1.0.onnx"), os.path.join(model_dir, "voices-v1.0.bin"))
    lines = json.load(open(lines_path, encoding="utf-8"))["lines"]
    made = 0
    for line in lines:
        if only and line["id"] not in only: continue
        audio, rate = k.create(line["text"], voice=VOICE, speed=SPEED, lang=LANG)
        save(os.path.join(out, line["id"] + ".wav"), np.asarray(audio, dtype=np.float32), rate)
        made += 1
        print("made", line["id"])
    print(made, "lines")
