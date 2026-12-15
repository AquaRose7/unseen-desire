# THE HAZARD SOUNDS (database\sounds\laserHum.wav, laserWall.wav): an infrared laser near Joker while the Third Eye is held (SpotSounds;
# Haru, 2026-11-03: "the game make yes but it's faint, so with the third eye we put another sound ... like the sighted experyence where
# withouth third eye they see it faintly and with see it clearly"). Two of them: a laser with a way through (Slide, Jump) and one without.
#   laserHum:  a thin electric hum, 220 Hz with its harmonics up to 6 kHz (the HRTF needs energy above 2 kHz to place a sound), a
#              fast 8 Hz flutter, a 3.3 kHz shimmer.
#   laserWall: a lower, harsher buzz, 110 Hz with odd harmonics (square-like), pulsing at 4 Hz.
# Each is exactly 1 s and every component a whole number of cycles in it: it LOOPS without a click (SpotSounds plays a loop back to back
# from where the laser is). Mono 44.1 kHz.
#   python -I database\tools\make_laser_sounds.py
import os
import wave

import numpy as np

SR = 44100
N = SR   # 1 s: integer Hz loop seamlessly
t = np.arange(N) / SR
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "sounds")


def harmonics(f0, amps):
    return sum(a * np.sin(2 * np.pi * f0 * h * t) for h, a in amps)


def write(name, x, peak):
    x = x / np.max(np.abs(x)) * peak
    pcm = np.round(x * 32767).astype("<i2")
    path = os.path.join(OUT, name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())
    rms = float(np.sqrt(np.mean((pcm / 32767.0) ** 2)))
    print(f"{os.path.normpath(path)}: peak {peak}, RMS {rms:.3f}, first {pcm[0]}, last {pcm[-1]}")


# a laser you can get through: thin, bright, fluttering
hum = harmonics(220, [(h, 1.0 / h) for h in range(1, 28)])            # up to ~6 kHz
shimmer = 0.25 * np.sin(2 * np.pi * 3300 * t) * (0.5 + 0.5 * np.sin(2 * np.pi * 6 * t))
flutter = 0.7 + 0.3 * np.sin(2 * np.pi * 8 * t)
write("laserHum.wav", (hum + shimmer) * flutter, 0.45)

# a laser you cannot get through: low, harsh, pulsing
buzz = harmonics(110, [(h, 1.0 / h) for h in range(1, 54, 2)])         # odd harmonics up to ~5.8 kHz
pulse = 0.55 + 0.45 * np.sin(2 * np.pi * 4 * t)
write("laserWall.wav", buzz * pulse, 0.45)
