"""Synthesises every sound of the lamps into Assets/Sounds as 44.1 kHz mono WAV.

Each sound is built from what makes it in reality: a click is a contact snap that rings the housing, a hit is a palm on
the housing with the batteries rattling after it, a crackle is a row of very short sparks.
"""
import os
import wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "Assets", "Sounds")
SR = 44100
rng = np.random.default_rng(41)


def silence(seconds):
    return np.zeros(int(SR * seconds))


def add(buf, at, snd, gain=1.0):
    i = int(at * SR)
    n = min(len(snd), len(buf) - i)
    if n > 0:
        buf[i:i + n] += snd[:n] * gain
    return buf


def band(x, lo, hi):
    f = np.fft.rfft(x)
    hz = np.fft.rfftfreq(len(x), 1 / SR)
    shape = 1 / (1 + (lo / np.maximum(hz, 1)) ** 4) / (1 + (hz / hi) ** 4)
    return np.fft.irfft(f * shape, len(x))


def burst(seconds, tau, lo, hi):
    n = int(SR * seconds)
    x = band(rng.standard_normal(n + 512), lo, hi)[:n] * np.exp(-np.arange(n) / SR / tau)
    return x / (np.abs(x).max() + 1e-9)


def ring(seconds, modes):
    """modes: (hz, decay seconds, gain)"""
    t = np.arange(int(SR * seconds)) / SR
    out = np.zeros_like(t)
    for hz, tau, g in modes:
        out += g * np.sin(2 * np.pi * hz * t + rng.uniform(0, 6.28)) * np.exp(-t / tau)
    ramp = np.minimum(1, t / 0.0004)
    return out * ramp


def snap(pitch, gain=1.0):
    x = silence(0.12)
    add(x, 0, burst(0.012, 0.0011, 1800, 14000), 0.75)
    add(x, 0.0002, ring(0.1, [(2150 * pitch, 0.007, 0.5), (3720 * pitch, 0.005, 0.38), (5880 * pitch, 0.003, 0.22),
                              (610 * pitch, 0.012, 0.5), (245 * pitch, 0.020, 0.45)]), 0.7)
    return x * gain


def click(pitch, gap):
    # The slider scrapes, then the contact snaps over.
    x = silence(0.16)
    add(x, 0, burst(gap, gap * 0.7, 2500, 9000), 0.07)
    add(x, gap * 0.35, snap(pitch * 1.25), 0.30)
    add(x, gap, snap(pitch), 1.0)
    return x


def spark(size):
    x = burst(0.004 + 0.010 * size, 0.0004 + 0.0022 * size, 900 + 1800 * (1 - size), 15000)
    add(x, 0, ring(len(x) / SR, [(rng.uniform(1700, 4200), 0.0015, 0.5)]), 0.5)
    return x


def crackle(seconds, density, loud=1.0, start=0.0, buf=None):
    x = silence(seconds + 0.05) if buf is None else buf
    t = start
    while t < start + seconds:
        # Sparks come in clusters on the 100 Hz beat of a failing contact.
        for k in range(rng.integers(1, 5)):
            size = rng.random() ** 2.2
            add(x, t + k * 0.010 + rng.uniform(0, 0.002), spark(size), loud * (0.18 + 0.82 * size))
        t += rng.exponential(1 / density)
    return x


def buzz(seconds, hz=100, fall=0.05):
    t = np.arange(int(SR * seconds)) / SR
    x = np.sign(np.sin(2 * np.pi * hz * t)) * np.abs(np.sin(2 * np.pi * hz * t)) ** 0.3
    x = band(x + 0.25 * rng.standard_normal(len(t)), 180, 3600)
    env = np.minimum(1, t / 0.004) * np.minimum(1, (seconds - t) / fall)
    return x / np.abs(x).max() * env


def hit(pitch, rattles):
    x = silence(0.42)
    t = np.arange(int(SR * 0.16)) / SR
    body = np.sin(2 * np.pi * (72 * pitch * t + 34 * pitch * 0.03 * (1 - np.exp(-t / 0.03)))) * np.exp(-t / 0.036)
    add(x, 0, body * np.minimum(1, t / 0.0015), 0.95)
    add(x, 0, burst(0.05, 0.008, 250, 3200), 0.70)
    add(x, 0.0008, ring(0.2, [(655 * pitch, 0.024, 0.34), (1190 * pitch, 0.018, 0.26), (1930 * pitch, 0.012, 0.18),
                              (3010 * pitch, 0.007, 0.10)]), 0.8)
    at = 0.035
    for k in range(rattles):
        at += rng.uniform(0.018, 0.046)
        add(x, at, snap(rng.uniform(0.72, 0.95)), 0.24 * 0.72 ** k)
    return x


def cut():
    x = silence(0.75)
    add(x, 0, spark(1.0), 0.9)
    add(x, 0.006, snap(0.7), 0.5)
    t = np.arange(int(SR * 0.5)) / SR
    hz = 260 + 2900 * np.exp(-t / 0.10)
    whine = np.sin(2 * np.pi * np.cumsum(hz) / SR) * np.exp(-t / 0.13)
    add(x, 0.01, whine, 0.17)
    add(x, 0.01, buzz(0.22, 100, 0.18), 0.22)
    return crackle(0.16, 26, 0.5, 0.02, x)


def restrike():
    # The times are those of the light: two failed strikes, then it catches.
    x = silence(0.95)
    for at, length, loud in ((0.0, 0.055, 0.6), (0.18, 0.075, 0.45), (0.38, 0.14, 0.75)):
        add(x, at, spark(0.9), loud)
        add(x, at, buzz(length, 100, 0.02), loud * 0.45)
    add(x, 0.385, ring(0.4, [(4180, 0.050, 0.5), (6270, 0.030, 0.3), (2790, 0.035, 0.3)]), 0.13)
    add(x, 0.42, buzz(0.5, 100, 0.45), 0.10)
    return x


def save(name, x, peak):
    x = band(x, 45, 17000)
    fade = int(SR * 0.004)
    x[-fade:] *= np.linspace(1, 0, fade)
    x = x / np.abs(x).max() * peak
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype("<i2").tobytes())


os.makedirs(OUT, exist_ok=True)
save("torch_on", click(1.0, 0.021), 0.80)
save("torch_off", click(0.84, 0.017), 0.72)
for i, (p, r) in enumerate(((1.0, 3), (0.90, 4), (1.12, 2)), 1):
    save("hit_%d" % i, hit(p, r), 0.95)
for i, (s, d) in enumerate(((0.10, 30), (0.22, 24), (0.34, 30), (0.16, 44)), 1):
    save("crackle_%d" % i, crackle(s, d), 0.80)
save("cut", cut(), 0.90)
save("restrike", restrike(), 0.85)
print("sounds ok")
