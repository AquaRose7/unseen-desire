# Prepares the HRTF file the mod ships (p5r.accessibility\hrtf\ku100.p5rh, plan database\plans\2026-10-17-3d-sound.md): KU100 (SADIE II D1, Apache 2.0) resampled to 44.1 kHz, each ear's HRIR made
# MINIMUM-PHASE and cut to TAPS taps, the inter-aural delay kept apart (in samples), on a regular grid (az every AZ_STEP
# degrees clockwise from the front, el from EL_MIN to 90 every EL_STEP) - so the mod can blend 4 neighbours smoothly.
# usage: python -E hrtf_prep.py <D1.sofa> <out.p5rh>   (D1.sofa: https://sofacoustics.org/data/database/sadie/D1_48K_24bit_256tap_FIR_SOFA.sofa,
#        downloaded into its own folder; needs numpy, scipy, h5py)
import sys, struct
import numpy as np, h5py
from scipy.signal import resample_poly, butter, sosfiltfilt

SRC, OUT = sys.argv[1:3]
FS, TAPS, AZ_STEP, EL_MIN, EL_STEP = 44100, 128, 5, -60, 5
AZ_N, EL_N = 360 // AZ_STEP, (90 - EL_MIN) // EL_STEP + 1

f = h5py.File(SRC, "r")
ir = resample_poly(f["Data.IR"][:], 147, 160, axis=2)               # 48 -> 44.1 kHz; receiver 0 = LEFT
pos = f["SourcePosition"][:]
a, e = np.radians(pos[:, 0]), np.radians(pos[:, 1])                   # SOFA: azimuth counter-clockwise (90 = left)
dirs = np.stack([np.cos(e) * np.cos(a), np.cos(e) * np.sin(a), np.sin(e)], axis=1)


def nearest(az_cw, el):
    a, e = np.radians(-az_cw), np.radians(el)
    return int(np.argmax(dirs @ np.array([np.cos(e) * np.cos(a), np.cos(e) * np.sin(a), np.sin(e)])))


LOWPASS = butter(4, 1500, "low", fs=FS, output="sos")


def itd_of(L, R):    # cross-correlation of the two ears below 1.5 kHz, 8x upsampled: + = the right ear hears it later.
    # (The onset-threshold estimate jumped by up to 25 samples between neighbouring directions; this one is as smooth as a
    # spherical-head model and within 4.6 samples of it everywhere.)
    l, r = resample_poly(sosfiltfilt(LOWPASS, L), 8, 1), resample_poly(sosfiltfilt(LOWPASS, R), 8, 1)
    return (np.argmax(np.correlate(r, l, "full")) - (len(l) - 1)) / 8.0


def minphase(h, n=TAPS, nfft=4096):
    H = np.fft.fft(h, nfft)
    c = np.fft.ifft(np.log(np.maximum(np.abs(H), 1e-8))).real
    w = np.zeros(nfft); w[0] = 1; w[1:nfft // 2] = 2; w[nfft // 2] = 1
    m = np.fft.ifft(np.exp(np.fft.fft(c * w))).real[:n]
    tail = 24; m[-tail:] *= np.hanning(2 * tail)[tail:]               # fade the cut
    return m


grid = np.zeros((EL_N, AZ_N, 2, TAPS), np.float32)
itd = np.zeros((EL_N, AZ_N), np.float32)
for i in range(EL_N):
    for j in range(AZ_N):
        k = nearest(j * AZ_STEP, EL_MIN + i * EL_STEP)
        L, R = ir[k, 0], ir[k, 1]
        itd[i, j] = itd_of(L, R)                                       # + : the right ear hears it later (source on the left)
        grid[i, j, 0], grid[i, j, 1] = minphase(L), minphase(R)

# SYMMETRIC head: each direction averaged with its mirror image, ears swapped (the measured KU100 put 0.445 / 0.555 of the
# power in the left / right ear straight ahead - about 1 dB - a measurement-rig asymmetry that would pull "ahead" to the
# right; modtests Filter_Front_HalfPowerPerEar caught it, 2026-10-17)
mirror = (AZ_N - np.arange(AZ_N)) % AZ_N
grid = (grid + grid[:, mirror][:, :, ::-1]) / 2                       # [:, :, ::-1] swaps the two ears
itd = (itd - itd[:, mirror]) / 2

# loudness: straight ahead, each ear's filter carries half the power - as the mod's centre pan does (cos 45 deg each ear)
front = grid[(0 - EL_MIN) // EL_STEP, 0]
grid *= np.sqrt(0.5 / np.mean(np.sum(front.astype(np.float64) ** 2, axis=1)))

with open(OUT, "wb") as o:
    o.write(b"P5RH" + struct.pack("<7i", 1, FS, AZ_N, AZ_STEP, EL_N, EL_MIN, EL_STEP) + struct.pack("<i", TAPS))
    for i in range(EL_N):
        for j in range(AZ_N):
            o.write(struct.pack("<f", float(itd[i, j])))
            o.write(grid[i, j, 0].astype("<f4").tobytes()); o.write(grid[i, j, 1].astype("<f4").tobytes())
print("grid", EL_N, "x", AZ_N, "taps", TAPS, "itd range", float(itd.min()), float(itd.max()), "samples; file",
      OUT, round((EL_N * AZ_N * (1 + 2 * TAPS) * 4 + 36) / 1e6, 2), "MB")
