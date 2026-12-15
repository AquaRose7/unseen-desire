# The STAIRS SOUNDS (database\sounds\stairsUp.wav, stairsDown.wav; SpotSounds): Haru, 2026-11-01: "make a sound for stares up and
# down so it won't confuze". Three wooden steps, rising for up and falling for down, the same notes either way so only the
# direction differs: A4 -> D5 -> A5, 0.34 s, mono 44.1 kHz. A click on each attack gives the head energy above 2 kHz to place it
# in front / behind / above. Each ends at exact 0 (the audio-thread rule).
#   python -I database\tools\make_stairs_sounds.py
import os
import wave

import numpy as np

SR = 44100
NOTES = (440.0, 587.33, 880.0)
STEP = 0.095


def step(freq, seed):
    rng = np.random.default_rng(seed)
    t = np.arange(int(0.16 * SR)) / SR
    body = (np.sin(2 * np.pi * freq * t) * np.exp(-t * 26)
            + 0.55 * np.sin(2 * np.pi * freq * 2.76 * t) * np.exp(-t * 60)
            + 0.25 * np.sin(2 * np.pi * freq * 5.4 * t) * np.exp(-t * 110))
    click = rng.standard_normal(len(t)) * np.exp(-t * 700) * 0.5
    return body + click


def make(notes):
    out = np.zeros(int((STEP * len(notes) + 0.16) * SR))
    for i, f in enumerate(notes):
        s = step(f, 7 + i)
        at = int(i * STEP * SR)
        out[at:at + len(s)] += s
    out = out / (np.abs(out).max() + 1e-9) * 0.5
    fade = int(0.02 * SR)
    out[-fade:] *= np.linspace(1, 0, fade) ** 2
    out[-1] = 0.0
    return out


def write(name, sig):
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "sounds", name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(sig, -1, 1) * 32767).astype(np.int16).tobytes())
    print(name, f"{len(sig) / SR:.2f} s, rms {np.sqrt((sig ** 2).mean()):.3f}, peak {np.abs(sig).max():.2f}")


write("stairsUp.wav", make(NOTES))
write("stairsDown.wav", make(NOTES[::-1]))
