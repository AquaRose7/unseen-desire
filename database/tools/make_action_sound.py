# The ACTION SOUND (database\sounds\actionSound.wav): a Palace action Joker can walk to (SpotSounds, Haru 2026-10-19:
# "one sound for all the actions ... make it yourself"; Haru chose this one, "A", over a gliding "spring").
# A rising whoosh under two plucked notes a fifth apart (D5 -> A5), 0.42 s, mono 44.1 kHz. Broadband on purpose: the HRTF
# needs energy above 2 kHz to place a sound in front / behind / above. Ends at exact 0 (the audio-thread rule).
#   python -I database\tools\make_action_sound.py            (writes database\sounds\actionSound.wav)
import os, sys, wave
import numpy as np

SR = 44100
rng = np.random.default_rng(7)

def env(n, attack, release):
    e = np.ones(n)
    a = max(1, int(attack * SR)); r = max(1, int(release * SR))
    e[:a] = np.linspace(0, 1, a) ** 2
    e[-r:] *= np.linspace(1, 0, r) ** 2
    return e

def pluck(freq, dur, decay, harmonics=((1, 1.0), (2, 0.5), (3, 0.35), (4, 0.25), (5, 0.18), (6, 0.12), (8, 0.08))):
    t = np.arange(int(dur * SR)) / SR
    s = sum(a * np.sin(2 * np.pi * freq * h * t) * np.exp(-t * decay * (1 + 0.6 * (h - 1))) for h, a in harmonics)
    return s * env(len(t), 0.003, 0.02)

def swept_noise(dur, f0, f1, q=6.0):
    # a resonant band-pass swept from f0 to f1 (a state-variable filter, per sample)
    n = int(dur * SR); x = rng.standard_normal(n); y = np.zeros(n)
    low = band = 0.0
    for i in range(n):
        f = f0 * (f1 / f0) ** (i / n)
        g = 2 * np.sin(np.pi * f / SR); damp = 1.0 / q
        high = x[i] - low - damp * band
        band += g * high; low += g * band
        y[i] = band
    return y / (np.abs(y).max() + 1e-9)

def place(out, sig, at):
    i = int(at * SR); out[i:i + len(sig)] += sig[:len(out) - i]

def finish(sig, peak=0.5):
    sig = sig / (np.abs(sig).max() + 1e-9) * peak
    sig[-64:] *= np.linspace(1, 0, 64)   # ends at exact 0 (CLAUDE.md audio rule)
    sig[-1] = 0.0
    return sig

def write(path, sig):
    pcm = (np.clip(sig, -1, 1) * 32767).astype(np.int16)
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())

# A: "hop up" - an airy whoosh rising under two quick plucked notes a fifth apart (D5 -> A5)
def candidate_a():
    out = np.zeros(int(0.42 * SR))
    whoosh = swept_noise(0.26, 900, 8000, q=3.0) * env(int(0.26 * SR), 0.12, 0.10) * 0.8
    place(out, whoosh, 0.0)
    place(out, pluck(587.3, 0.30, 14), 0.06)
    place(out, pluck(880.0, 0.30, 12), 0.15)
    return finish(out)

out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "sounds", "actionSound.wav")
s = candidate_a()
write(out, s)
print(f"{out}: {len(s) / SR * 1000:.0f} ms, rms {np.sqrt((s ** 2).mean()):.3f}, peak {np.abs(s).max():.2f}")
