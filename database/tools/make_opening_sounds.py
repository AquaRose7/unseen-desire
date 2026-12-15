"""The OPENING WINDS (OpeningWinds, plan 2026-11-05-opening-winds): two short winds, mono 16-bit 44.1 kHz, into database\\sounds.

openingSide.wav  - left and right: a broad whoosh whose band sweeps up (a way opening beside you).
openingAhead.wav - ahead and behind: a whistling wind, a narrow band with a pitch the ear can follow; the mod plays it an octave
                   apart (ahead 1.5 x, behind 0.75 x), so its pitch must be clear.
Haru may replace either file with a sound of their own (same name). Run: python database\\tools\\make_opening_sounds.py
"""
import math
import os
import random
import struct
import wave

RATE = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "sounds")


def svf_bandpass(noise, centres, q):
    """A state-variable band-pass whose centre follows `centres` sample by sample."""
    low = band = 0.0
    out = []
    damp = 1.0 / q
    for x, fc in zip(noise, centres):
        f = 2.0 * math.sin(math.pi * min(fc, RATE / 6) / RATE)
        high = x - low - damp * band
        band += f * high
        low += f * band
        out.append(band)
    return out


def envelope(n, attack, release_shape):
    env = []
    a = int(attack * RATE)
    for i in range(n):
        if i < a:
            env.append(math.sin(0.5 * math.pi * i / a))           # a soft start, no click
        else:
            t = (i - a) / max(1, n - a)
            env.append((1.0 - t) ** release_shape)                # dies away to exact silence
    return env


def write(name, samples, peak=0.7):
    top = max(abs(s) for s in samples) or 1.0
    data = b"".join(struct.pack("<h", int(max(-1.0, min(1.0, s / top * peak)) * 32767)) for s in samples)
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data)
    print(name, round(len(samples) / RATE, 3), "s")


def side():
    n = int(0.48 * RATE)
    rng = random.Random(1105)
    noise = [rng.uniform(-1, 1) for _ in range(n)]
    centres = [450 * (2200 / 450) ** (i / n) for i in range(n)]       # 450 Hz up to 2.2 kHz
    body = svf_bandpass(noise, centres, q=1.6)
    env = envelope(n, attack=0.07, release_shape=2.2)
    return [b * e for b, e in zip(body, env)]


def ahead():
    n = int(0.5 * RATE)
    rng = random.Random(2511)
    noise = [rng.uniform(-1, 1) for _ in range(n)]
    centres = [700 * (1 + 0.12 * i / n) for i in range(n)]              # a whistle gliding a little up from 700 Hz
    whistle = svf_bandpass(noise, centres, q=18.0)
    breath = svf_bandpass(noise, [1600] * n, q=0.9)
    env = envelope(n, attack=0.06, release_shape=1.8)
    top = max(abs(s) for s in whistle) or 1.0
    btop = max(abs(s) for s in breath) or 1.0
    return [(w / top * 0.85 + b / btop * 0.25) * e for w, b, e in zip(whistle, breath, env)]


if __name__ == "__main__":
    write("openingSide.wav", side())
    write("openingAhead.wav", ahead())
