# Bearing voice tool: Piper TTS -> WAV, with an optional "spirit" treatment (slightly higher, faint glassy echo).
# Usage:
#   sample:  python bearing_voice.py sample <voices_dir> <out_dir>
#   lines:   python bearing_voice.py lines <voices_dir> <model_name> <speaker|-1> <spirit 0/1> <lines.json> <out_dir>
import json, os, sys, wave
import numpy as np
from piper import PiperVoice
from piper.config import SynthesisConfig

GREETING = ("There you are, crew. I'm Bearing... I think. The lights went out, and I've lost most of what I knew. "
            "But I know they can burn again.")

def synth(voice, text, speaker=None, length=1.0):
    cfg = SynthesisConfig(speaker_id=speaker, length_scale=length, noise_scale=0.6, noise_w_scale=0.8)
    chunks = list(voice.synthesize(text, syn_config=cfg))
    rate = chunks[0].sample_rate
    audio = np.concatenate([c.audio_float_array for c in chunks]).astype(np.float32)
    return audio, rate

def spirit(audio, rate, pitch=1.07):
    # Higher: play faster by `pitch` (the voice was made slower by the same amount, so the pace stays).
    n = int(len(audio) / pitch)
    x = np.interp(np.linspace(0, len(audio) - 1, n), np.arange(len(audio)), audio)
    # A faint glassy echo: two short taps, like a voice inside a lantern.
    out = np.copy(x)
    for delay_ms, gain in ((23, 0.22), (61, 0.12), (113, 0.06)):
        d = int(rate * delay_ms / 1000)
        out[d:] += x[:-d] * gain
    return out

def save(path, audio, rate):
    peak = np.max(np.abs(audio)) or 1.0
    pcm = np.clip(audio / peak * 0.89, -1, 1)
    # 0.15 s of quiet either side, so lines don't start or stop abruptly.
    pad = np.zeros(int(rate * 0.15), dtype=np.float32)
    pcm = np.concatenate([pad, pcm, pad])
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate)
        w.writeframes((pcm * 32767).astype("<i2").tobytes())

def load(voices_dir, name):
    return PiperVoice.load(os.path.join(voices_dir, name + ".onnx"))

if __name__ == "__main__":
    mode = sys.argv[1]
    if mode == "sample":
        voices_dir, out = sys.argv[2], sys.argv[3]
        os.makedirs(out, exist_ok=True)
        picks = [("A_Jenny", "en_GB-jenny_dioco-medium", None),
                 ("B_NorthernMale", "en_GB-northern_english_male-medium", None),
                 ("C_LibriTTS_14", "en_US-libritts_r-medium", 14)]
        for label, name, spk in picks:
            v = load(voices_dir, name)
            a, r = synth(v, GREETING, spk)
            save(os.path.join(out, f"{label}_plain.wav"), a, r)
            a, r = synth(v, GREETING, spk, length=1.07)
            save(os.path.join(out, f"{label}_spirit.wav"), spirit(a, r), r)
            print("made", label)
    elif mode == "lines":
        voices_dir, name, spk, use_spirit, lines_path, out = sys.argv[2:8]
        spk = None if int(spk) < 0 else int(spk)
        use_spirit = use_spirit == "1"
        os.makedirs(out, exist_ok=True)
        v = load(voices_dir, name)
        lines = json.load(open(lines_path, encoding="utf-8"))["lines"]
        for line in lines:
            a, r = synth(v, line["text"], spk, length=1.07 if use_spirit else 1.0)
            if use_spirit: a = spirit(a, r)
            save(os.path.join(out, line["id"] + ".wav"), a, r)
        print("made", len(lines), "lines")
