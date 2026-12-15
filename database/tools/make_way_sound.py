# The WAY OUT SOUND (database\sounds\wayOut.wav; SpotSounds, the This room list, 2026-11-01): a soft double knock, like a hand on a door
# frame, so a way out is told from a door's tone, a treasure and the stairs' three steps. 0.26 s, mono 44.1 kHz. A way into the
# unexplored plays it a fifth higher (SpotSounds.WayNewRate). A click gives the head its height and front / back. Ends at exact 0.
#   python -I database\tools\make_way_sound.py
import os
import wave

import numpy as np

SR = 44100


def knock(freq, seed):
    rng = np.random.default_rng(seed)
    t = np.arange(int(0.13 * SR)) / SR
    return (np.sin(2 * np.pi * freq * t) * np.exp(-t * 34)
            + 0.4 * np.sin(2 * np.pi * freq * 2.3 * t) * np.exp(-t * 70)
            + rng.standard_normal(len(t)) * np.exp(-t * 500) * 0.35)


out = np.zeros(int(0.26 * SR))
for at, freq, amp, seed in ((0.0, 392.0, 1.0, 3), (0.12, 392.0, 0.75, 4)):
    s = knock(freq, seed) * amp
    i = int(at * SR)
    out[i:i + len(s)] += s[:len(out) - i]
out = out / (np.abs(out).max() + 1e-9) * 0.5
fade = int(0.02 * SR)
out[-fade:] *= np.linspace(1, 0, fade) ** 2
out[-1] = 0.0
path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "sounds", "wayOut.wav")
with wave.open(path, "wb") as w:
    w.setnchannels(1)
    w.setsampwidth(2)
    w.setframerate(SR)
    w.writeframes((np.clip(out, -1, 1) * 32767).astype(np.int16).tobytes())
print("wayOut.wav", f"{len(out) / SR:.2f} s, rms {np.sqrt((out ** 2).mean()):.3f}")
