# The SHADOW-IN-LINE SOUND (database/sounds/shadowLine.wav): a Shadow just came straight north, east, south or west of Joker
# in Mementos, with nothing between them on the walk map (ShadowLine.cs; Haru, 2026-10-25: "a sound when a shadow is strate
# from you like strate north east south and west, like the p4g shadows radare").
# A TICK (Haru, 2026-10-25 afternoon: "when a shadow is right left ahead or behind me the tiks I told you about doesn't play" —
# the first sound, a 0.45 s sonar ping played once per lining up, went unheard under the Shadows' own loops): ShadowLine repeats
# it while a Shadow stays in line, faster as it nears. 70 ms: a broadband click and a 2.6 kHz blip with a fast decay — bright on
# purpose (the HRTF needs energy above 2 kHz to place a sound in front / behind) and nothing like the Shadow loop. Mono 44.1 kHz,
# ends at exact 0.
#   python -I database/tools/make_shadow_line_sound.py            (writes database/sounds/shadowLine.wav)
import os, sys, wave
import numpy as np

SR = 44100
rng = np.random.default_rng(11)

def ping(freq, dur, decay):
    t = np.arange(int(dur * SR)) / SR
    bend = 1.0 - 0.04 * (1 - np.exp(-t * 30))          # a slight fall in pitch, like a sonar return
    phase = 2 * np.pi * np.cumsum(freq * bend) / SR
    s = np.sin(phase) + 0.35 * np.sin(2 * phase) + 0.12 * np.sin(3 * phase)
    s *= np.exp(-t * decay)
    a = int(0.004 * SR)
    s[:a] *= np.linspace(0, 1, a)
    return s

def click(dur=0.012):
    n = int(dur * SR)
    return rng.standard_normal(n) * np.exp(-np.arange(n) / (0.002 * SR)) * 0.5

def place(out, sig, at, gain=1.0):
    i = int(at * SR)
    out[i:i + len(sig)] += gain * sig[:len(out) - i]

def finish(sig, peak=0.5):
    sig = sig / (np.abs(sig).max() + 1e-9) * peak
    sig[-128:] *= np.linspace(1, 0, 128)   # ends at exact 0 (CLAUDE.md audio rule)
    sig[-1] = 0.0
    return sig

def write(path, sig):
    pcm = (np.clip(sig, -1, 1) * 32767).astype(np.int16)
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())

out = np.zeros(int(0.07 * SR))
place(out, click(0.008), 0.0, 0.9)
place(out, ping(2637.0, 0.06, 70) + 0.4 * ping(1318.5, 0.06, 60), 0.0)
path = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "sounds", "shadowLine.wav")
write(path, finish(out))
print("wrote", os.path.abspath(path))
