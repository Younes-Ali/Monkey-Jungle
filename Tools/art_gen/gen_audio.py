"""Procedurally generate every sound in the game (no external assets), as WAV files in Assets/Resources/Audio.

SFX: short synthesized effects (jump, collect, hurt, doors, puzzles, fanfares...)
Music: two seamless loops (menu + levels) built from marimba / bass / soft percussion.

Run:  python gen_audio.py
"""
import os
import wave
import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'Resources', 'Audio')
os.makedirs(OUT, exist_ok=True)


# ----------------------------------------------------------------------------- io
def write_wav(name, data, peak=0.86):
    """data: float array shape (n,) mono or (2, n) stereo, values roughly -1..1."""
    data = np.asarray(data, dtype=np.float64)
    if data.ndim == 1:
        data = data[None, :]
    m = np.max(np.abs(data)) + 1e-12
    data = data / m * peak
    pcm = (np.clip(data, -1, 1) * 32767.0).astype('<i2')
    inter = np.empty(pcm.shape[1] * pcm.shape[0], dtype='<i2')
    for ch in range(pcm.shape[0]):
        inter[ch::pcm.shape[0]] = pcm[ch]
    path = os.path.join(OUT, name + '.wav')
    with wave.open(path, 'wb') as w:
        w.setnchannels(pcm.shape[0])
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(inter.tobytes())
    rms = float(np.sqrt(np.mean(data ** 2)))
    print('%-26s %6.2fs  ch=%d  rms=%.3f' % (name, pcm.shape[1] / SR, pcm.shape[0], rms))


# ----------------------------------------------------------------------------- helpers
def tt(dur):
    return np.arange(int(round(dur * SR))) / SR


def fade(x, fin=0.002, fout=0.012):
    x = x.copy()
    a = min(len(x), int(fin * SR))
    b = min(len(x), int(fout * SR))
    if a > 0:
        x[:a] *= np.linspace(0, 1, a)
    if b > 0:
        x[-b:] *= np.linspace(1, 0, b)
    return x


def lowpass(x, fc, order=2):
    sos = butter(order, fc, 'low', fs=SR, output='sos')
    return sosfilt(sos, x)


def highpass(x, fc, order=2):
    sos = butter(order, fc, 'high', fs=SR, output='sos')
    return sosfilt(sos, x)


def bandpass(x, f1, f2, order=2):
    sos = butter(order, [f1, f2], 'band', fs=SR, output='sos')
    return sosfilt(sos, x)


def sweep(f0, f1, dur, curve='exp'):
    """sine with frequency sweep f0 -> f1; returns (wave, inst_freq)."""
    t = tt(dur)
    if curve == 'exp':
        f = f0 * (f1 / f0) ** (t / dur)
    else:
        f = f0 + (f1 - f0) * (t / dur)
    ph = 2 * np.pi * np.cumsum(f) / SR - 2 * np.pi * f0 / SR
    return np.sin(ph), f


def expenv(n, tau, attack=0.003):
    t = np.arange(n) / SR
    return np.exp(-t / tau) * np.clip(t / attack, 0, 1)


def noise(n, seed=0):
    return np.random.default_rng(seed).standard_normal(n)


def partials(freq, dur, parts, attack=0.002, fout=0.02):
    """parts: list of (freq_mult, amp, tau_seconds)."""
    t = tt(dur)
    w = np.zeros(len(t))
    for mult, amp, tau in parts:
        w += amp * np.sin(2 * np.pi * freq * mult * t) * np.exp(-t / tau)
    w *= np.clip(t / attack, 0, 1)
    return fade(w, 0.001, fout)


def marimba(freq, dur=0.7, amp=1.0, seed=0):
    w = partials(freq, dur, [(1.0, 1.0, 0.42), (3.93, 0.28, 0.11), (9.2, 0.08, 0.045)], attack=0.003, fout=0.05)
    click = lowpass(noise(len(w), seed), 3000) * expenv(len(w), 0.006, 0.0005)
    return amp * (w + 0.10 * click)


def bell(freq, dur=1.0, amp=1.0, decay=0.55):
    return amp * partials(freq, dur, [(1.0, 1.0, decay), (2.0, 0.42, decay * 0.55), (2.76, 0.22, decay * 0.4),
                                     (5.4, 0.12, decay * 0.22), (8.93, 0.06, decay * 0.12)], attack=0.001, fout=0.05)


def pluck_bass(freq, dur=0.45, amp=1.0):
    w = partials(freq, dur, [(1.0, 1.0, 0.26), (2.0, 0.32, 0.13), (3.0, 0.12, 0.07)], attack=0.006, fout=0.03)
    return amp * lowpass(w, 900)


def pad_note(freq, dur, amp=1.0, attack=0.35, release=0.5):
    n = int(dur * SR)
    t = np.arange(n) / SR
    w = np.zeros(n)
    for det, ph in ((-0.003, 0.0), (0.0, 1.1), (0.004, 2.3)):
        f = freq * (1 + det)
        w += np.sin(2 * np.pi * f * t + ph) + 0.25 * np.sin(2 * np.pi * 2 * f * t + ph) + 0.1 * np.sin(2 * np.pi * 3 * f * t)
    e = np.clip(t / attack, 0, 1) * np.clip((dur - t) / release, 0, 1)
    return amp * lowpass(w * e, 1200, 2) / 3.0


def tom(freq=130, dur=0.28, amp=1.0, seed=3):
    w, _ = sweep(freq * 1.7, freq, dur)
    w = w * expenv(len(w), 0.085, 0.002)
    nz = lowpass(noise(len(w), seed), 1400) * expenv(len(w), 0.02, 0.001)
    return amp * (w + 0.25 * nz)


def kick(dur=0.26, amp=1.0):
    w, _ = sweep(155, 46, dur)
    w = w * expenv(len(w), 0.095, 0.002)
    nz = lowpass(noise(len(w), 7), 2500) * expenv(len(w), 0.008, 0.0005)
    return amp * (w + 0.18 * nz)


def shaker(dur=0.075, amp=1.0, seed=11):
    n = int(dur * SR)
    w = bandpass(noise(n, seed), 4500, 11000) * expenv(n, 0.018, 0.004)
    return amp * w


def snap(dur=0.12, amp=1.0, seed=5):
    n = int(dur * SR)
    w = bandpass(noise(n, seed), 1400, 3200) * expenv(n, 0.022, 0.001)
    return amp * w


def mix(*tracks):
    """Sum mono tracks of different length (aligned at 0)."""
    n = max(len(t) for t in tracks)
    out = np.zeros(n)
    for t in tracks:
        out[:len(t)] += t
    return out


def mix2(a, b):
    """Sum two waveforms of different lengths (shorter one padded with zeros)."""
    n = max(len(a), len(b))
    out = np.zeros(n)
    out[:len(a)] += a
    out[:len(b)] += b
    return out


def seq(notes, gap=0.0, dur=None, synth=None):
    """notes: list of (start_time, freq, dur, amp). Uses synth(freq, dur, amp)."""
    end = max(int((s + d + gap) * SR) for s, f, d, a in notes) + 16
    out = np.zeros(end)
    for s, f, d, a in notes:
        w = synth(f, d, a)
        i = int(s * SR)
        if i >= len(out) or len(w) == 0:
            continue
        n = min(len(w), len(out) - i)
        out[i:i + n] += w[:n]
    return out


def add_wrap(channel, start, sig, gain=1.0):
    """Add sig into a circular buffer starting at sample `start` (wraps around the end -> seamless loop)."""
    N = len(channel)
    pos = int(start) % N
    L = len(sig)
    i = 0
    while i < L:
        seg = min(L - i, N - pos)
        channel[pos:pos + seg] += sig[i:i + seg] * gain
        i += seg
        pos = 0


def circ_reverb(x, wet=0.18, rt=0.85, seed=1, bright=4200):
    """Seamless (circular) reverb using FFT convolution with a decaying filtered-noise impulse response."""
    N = len(x)
    rng = np.random.default_rng(seed)
    n_ir = int(rt * SR)
    ir = rng.standard_normal(n_ir) * np.exp(-np.arange(n_ir) / (rt * SR / 6.5))
    ir[:int(0.012 * SR)] *= np.linspace(0, 1, int(0.012 * SR))
    sos = butter(2, bright, 'low', fs=SR, output='sos')
    ir = sosfilt(sos, ir)
    ir /= np.sqrt(np.sum(ir ** 2)) + 1e-12
    k = np.zeros(N)
    k[:n_ir] = ir
    wet_sig = np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(k), n=N)
    return x + wet * wet_sig


def midi(n):
    return 440.0 * 2 ** ((n - 69) / 12.0)


# ============================================================================= SFX
def sfx_jump():
    a, _ = sweep(310, 760, 0.15)
    a *= expenv(len(a), 0.072, 0.004)
    a += 0.22 * np.sin(2 * np.pi * np.cumsum(sweep(310, 760, 0.15)[1]) / SR) ** 2 * expenv(len(a), 0.05, 0.003)
    air = highpass(noise(len(a), 2), 2500) * expenv(len(a), 0.03, 0.004)
    return fade(a + 0.08 * air, 0.002, 0.03)


def sfx_double_jump():
    d = 0.22
    n = int(d * SR)
    out = np.zeros(n)
    a, _ = sweep(520, 1040, 0.11)
    a *= expenv(len(a), 0.045, 0.003)
    b, _ = sweep(760, 1480, 0.13)
    b *= expenv(len(b), 0.05, 0.003)
    out[:len(a)] += 0.8 * a
    i = int(0.065 * SR)
    out[i:i + len(b)] += b[:n - i]
    air = highpass(noise(n, 4), 3500) * expenv(n, 0.05, 0.01)
    return fade(out + 0.08 * air, 0.002, 0.03)


def sfx_land():
    w, _ = sweep(135, 58, 0.13)
    w *= expenv(len(w), 0.05, 0.002)
    nz = lowpass(noise(len(w), 9), 700) * expenv(len(w), 0.025, 0.002)
    return fade(w + 0.5 * nz, 0.001, 0.02)


def sfx_banana():
    notes = [(0.0, 880.0, 0.10, 0.85), (0.075, 1318.5, 0.22, 1.0)]
    return fade(seq(notes, synth=lambda f, d, a: marimba(f, 0.32, a, seed=1)), 0.002, 0.03)


def sfx_golden():
    notes = [(0.0, 783.99, 0.14, 0.7), (0.07, 987.77, 0.14, 0.75), (0.14, 1174.66, 0.16, 0.85), (0.21, 1567.98, 0.42, 1.0)]
    w = seq(notes, synth=lambda f, d, a: mix2(bell(f, 0.55, a, decay=0.32), 0.5 * marimba(f, 0.4, a, seed=3)))
    spark = highpass(noise(len(w), 12), 6000) * expenv(len(w), 0.18, 0.03)
    return fade(w + 0.05 * spark, 0.002, 0.06)


def sfx_treasure():
    freqs = [659.25, 830.61, 987.77, 1318.51, 1661.22]
    notes = [(i * 0.065, f, 0.18, 0.65 + 0.08 * i) for i, f in enumerate(freqs)]
    w = seq(notes, synth=lambda f, d, a: bell(f, 0.65, a, decay=0.38))
    return fade(w, 0.002, 0.08)


def sfx_bonus():
    w, _ = sweep(480, 960, 0.16)
    w *= expenv(len(w), 0.05, 0.002)
    click = highpass(noise(len(w), 3), 3000) * expenv(len(w), 0.006, 0.0005)
    return fade(w + 0.15 * click, 0.001, 0.03)


def sfx_key():
    notes = [(0.0, 2093.0, 0.2, 0.8), (0.055, 2637.0, 0.2, 0.7), (0.12, 3135.96, 0.3, 0.8), (0.17, 3520.0, 0.3, 0.55)]
    w = seq(notes, synth=lambda f, d, a: bell(f, 0.45, a, decay=0.16))
    clink = bandpass(noise(len(w), 21), 3000, 8000) * expenv(len(w), 0.012, 0.0005)
    return fade(w + 0.22 * clink, 0.001, 0.05)


def sfx_hurt():
    n = int(0.32 * SR)
    w, f = sweep(430, 150, 0.32)
    t = np.arange(n) / SR
    vib = 1 + 0.35 * np.sin(2 * np.pi * 32 * t)
    wave_ = np.tanh(2.2 * w * vib)
    wave_ = lowpass(wave_, 2200)
    wave_ *= expenv(n, 0.13, 0.003)
    crunch = bandpass(noise(n, 8), 300, 1800) * expenv(n, 0.04, 0.002)
    return fade(wave_ + 0.45 * crunch, 0.002, 0.04)


def sfx_death():
    n = int(0.8 * SR)
    t = np.arange(n) / SR
    w, f = sweep(560, 95, 0.8)
    vib = 1 + 0.4 * np.sin(2 * np.pi * (6 + 9 * t) * t)
    w = np.tanh(1.6 * w * vib)
    w = lowpass(w, 1800) * expenv(n, 0.38, 0.004)
    thump, _ = sweep(150, 55, 0.3)
    thump *= expenv(len(thump), 0.1, 0.002)
    out = w.copy()
    out[:len(thump)] += 0.6 * thump
    return fade(out, 0.002, 0.08)


def sfx_respawn():
    freqs = [523.25, 659.25, 783.99, 1046.5]
    notes = [(i * 0.06, f, 0.16, 0.6 + 0.1 * i) for i, f in enumerate(freqs)]
    w = seq(notes, synth=lambda f, d, a: bell(f, 0.5, a, decay=0.28))
    air, _ = sweep(300, 900, 0.4)
    air *= expenv(len(air), 0.15, 0.08)
    out = np.zeros(max(len(w), len(air)))
    out[:len(w)] += w
    out[:len(air)] += 0.25 * air
    return fade(out, 0.004, 0.08)


def sfx_checkpoint():
    notes = [(0.0, 659.25, 0.18, 0.85), (0.13, 987.77, 0.4, 1.0), (0.13, 1318.51, 0.4, 0.4)]
    w = seq(notes, synth=lambda f, d, a: bell(f, 0.65, a, decay=0.36))
    return fade(w, 0.002, 0.08)


def sfx_door_locked():
    out = np.zeros(int(0.3 * SR))
    for s, amp in ((0.0, 1.0), (0.11, 0.8)):
        n = int(0.1 * SR)
        hit = lowpass(noise(n, 15), 650) * expenv(n, 0.02, 0.001)
        thud, _ = sweep(150, 75, 0.1)
        thud *= expenv(len(thud), 0.03, 0.001)
        i = int(s * SR)
        out[i:i + n] += amp * (0.8 * thud + 0.5 * hit)
    buzz = np.sign(np.sin(2 * np.pi * 92 * tt(0.2))) * expenv(int(0.2 * SR), 0.09, 0.005)
    out[:len(buzz)] += 0.16 * lowpass(buzz, 700)
    return fade(out, 0.002, 0.03)


def sfx_door_unlock():
    notes = [(0.22, 1046.5, 0.2, 0.8), (0.30, 1318.51, 0.25, 0.85), (0.38, 1567.98, 0.4, 0.95)]
    chime = seq(notes, synth=lambda f, d, a: bell(f, 0.6, a, decay=0.32))
    out = np.zeros(max(len(chime), int(0.2 * SR)))
    thud, _ = sweep(160, 60, 0.18)
    thud *= expenv(len(thud), 0.05, 0.002)
    hit = lowpass(noise(len(thud), 18), 900) * expenv(len(thud), 0.015, 0.001)
    out[:len(thud)] += 0.9 * thud + 0.4 * hit
    out[:len(chime)] += 0.75 * chime
    return fade(out, 0.002, 0.08)


def sfx_door_open():
    n = int(0.62 * SR)
    whoosh = bandpass(noise(n, 22), 400, 3200)
    t = np.arange(n) / SR
    env = np.clip(t / 0.12, 0, 1) * np.exp(-np.maximum(t - 0.1, 0) / 0.14)
    f = 1 + 0.9 * t / 0.62
    # crude sweeping filter: mix of two bandpasses
    w = bandpass(whoosh, 500, 1800) * (1 - 0.5 * t / 0.62) + bandpass(whoosh, 1200, 4200) * (0.5 * t / 0.62)
    out = 0.55 * w * env
    chime = seq([(0.16, 880.0, 0.2, 0.6), (0.24, 1174.66, 0.25, 0.7), (0.32, 1760.0, 0.3, 0.75)],
                synth=lambda fr, d, a: bell(fr, 0.55, a, decay=0.28))
    out = mix2(out, 0.55 * chime)
    return fade(out, 0.004, 0.08)


def sfx_switch():
    out = np.zeros(int(0.16 * SR))
    for s, amp, fc in ((0.0, 1.0, 3200), (0.055, 0.75, 2200)):
        n = int(0.05 * SR)
        c = bandpass(noise(n, 13), fc * 0.5, fc * 1.6) * expenv(n, 0.008, 0.0005)
        pip = np.sin(2 * np.pi * (fc * 0.25) * tt(0.05)) * expenv(n, 0.015, 0.001)
        i = int(s * SR)
        out[i:i + n] += amp * (0.8 * c + 0.45 * pip)
    return fade(out, 0.001, 0.03)


def sfx_button():
    n = int(0.16 * SR)
    t = np.arange(n) / SR
    w = np.sign(np.sin(2 * np.pi * 660 * t)) * np.exp(-t / 0.075) * np.clip(t / 0.004, 0, 1)
    w = lowpass(w, 2200)
    click = bandpass(noise(n, 31), 1500, 5000) * expenv(n, 0.006, 0.0005)
    return fade(0.55 * w + 0.35 * click, 0.001, 0.03)


def sfx_bounce():
    n = int(0.42 * SR)
    t = np.arange(n) / SR
    f0, f1, f2 = 170, 560, 280
    seg1 = 0.13
    f = np.where(t < seg1, f0 * (f1 / f0) ** (t / seg1), f1 * (f2 / f1) ** np.clip((t - seg1) / (0.42 - seg1), 0, 1))
    ph = 2 * np.pi * np.cumsum(f) / SR
    w = np.sin(ph) + 0.3 * np.sin(2 * ph)
    w *= (0.75 + 0.25 * np.sin(2 * np.pi * 17 * t)) * np.exp(-t / 0.17) * np.clip(t / 0.004, 0, 1)
    return fade(w, 0.002, 0.06)


def sfx_puzzle_correct():
    notes = [(0.0, 1046.5, 0.2, 0.85), (0.0, 1567.98, 0.22, 0.45)]
    w = seq(notes, synth=lambda f, d, a: mix2(bell(f, 0.5, a, decay=0.25), 0.4 * marimba(f, 0.35, a, seed=5)))
    return fade(w, 0.002, 0.06)


def sfx_puzzle_wrong():
    out = np.zeros(int(0.36 * SR))
    for s, f, amp in ((0.0, 246.94, 0.8), (0.14, 196.0, 0.9)):
        t = tt(0.18)
        w = np.sign(np.sin(2 * np.pi * f * t)) * 0.5 + np.sin(2 * np.pi * f * t) * 0.5
        w = lowpass(w, 1200) * np.exp(-t / 0.09) * np.clip(t / 0.006, 0, 1)
        i = int(s * SR)
        out[i:i + len(w)] += amp * w
    return fade(out, 0.002, 0.04)


def sfx_gate_open():
    n = int(0.95 * SR)
    t = np.arange(n) / SR
    rum = lowpass(noise(n, 41), 220, 3)
    rum *= (0.7 + 0.3 * np.sin(2 * np.pi * (14 + 6 * t) * t)) * np.clip(t / 0.1, 0, 1) * np.clip((0.78 - t) / 0.25, 0, 1)
    out = 1.1 * rum
    chime = seq([(0.70, 659.25, 0.2, 0.7), (0.78, 987.77, 0.25, 0.8), (0.86, 1318.51, 0.3, 0.85)],
                synth=lambda f, d, a: bell(f, 0.6, a, decay=0.3))
    chime = np.pad(chime, (int(0.55 * SR), 0))
    res = mix2(out, 0.6 * chime)
    return fade(res, 0.004, 0.1)


def sfx_bridge():
    n = int(0.62 * SR)
    t = np.arange(n) / SR
    nz = noise(n, 44)
    slide = bandpass(nz, 300, 1100) * (0.5 + 0.5 * np.sin(2 * np.pi * 26 * t) ** 2)
    slide *= np.clip(t / 0.08, 0, 1) * np.clip((0.5 - t) / 0.12, 0, 1)
    out = 0.9 * slide
    thud, _ = sweep(150, 62, 0.2)
    thud *= expenv(len(thud), 0.055, 0.001)
    hit = lowpass(noise(len(thud), 45), 1200) * expenv(len(thud), 0.02, 0.001)
    i = int(0.47 * SR)
    mixed = np.zeros(max(len(out), i + len(thud)))
    mixed[:len(out)] += out
    mixed[i:i + len(thud)] += 0.9 * thud + 0.35 * hit
    return fade(mixed, 0.004, 0.05)


def sfx_platform_fall():
    n = int(0.45 * SR)
    t = np.arange(n) / SR
    crack = bandpass(noise(n, 51), 500, 2500) * expenv(n, 0.03, 0.001)
    w, _ = sweep(180, 70, 0.45)
    w *= expenv(n, 0.16, 0.02)
    rum = lowpass(noise(n, 52), 350) * np.exp(-t / 0.18) * np.clip(t / 0.02, 0, 1)
    return fade(0.8 * crack + 0.8 * w + 0.5 * rum, 0.002, 0.06)


def sfx_ui_click():
    w = partials(900.0, 0.08, [(1.0, 1.0, 0.018), (2.0, 0.3, 0.01)], attack=0.001, fout=0.02)
    return fade(w, 0.001, 0.02)


def sfx_enemy_stomp():
    w, _ = sweep(330, 110, 0.22)
    w *= expenv(len(w), 0.055, 0.002)
    nz = lowpass(noise(len(w), 61), 1600) * expenv(len(w), 0.018, 0.001)
    return fade(w + 0.35 * nz, 0.002, 0.03)


def sfx_reveal():
    notes = [(0.0, 1174.66, 0.12, 0.6), (0.05, 1567.98, 0.12, 0.7), (0.10, 1975.53, 0.12, 0.75),
             (0.15, 2349.32, 0.12, 0.8), (0.21, 3135.96, 0.35, 0.9)]
    w = seq(notes, synth=lambda f, d, a: mix2(bell(f, 0.55, a, decay=0.24), 0.35 * marimba(f, 0.4, a, seed=6)))
    spark = highpass(noise(len(w), 71), 6500) * expenv(len(w), 0.16, 0.04)
    return fade(w + 0.06 * spark, 0.002, 0.08)


def sfx_game_over():
    # slow sad descending phrase: G4 - E4 - C4 - G3, last note long with vibrato
    notes = [(0.0, 392.0, 0.34, 0.9), (0.24, 329.63, 0.34, 0.9), (0.48, 261.63, 0.42, 0.95), (0.76, 196.0, 0.78, 1.0)]

    def voice(f, d, a):
        t = tt(d)
        vib = 0.006 * np.sin(2 * np.pi * 5.5 * t)
        ph = 2 * np.pi * np.cumsum(f * (1 + vib)) / SR
        w = np.sin(ph) + 0.35 * np.sin(2 * ph) + 0.18 * np.sin(3 * ph)
        w *= np.clip(t / 0.02, 0, 1) * np.clip((d - t) / 0.06, 0, 1) * (0.75 + 0.25 * np.sin(np.pi * np.clip(t / d, 0, 1)))
        return a * lowpass(w, 2000)

    w = seq(notes, synth=voice)
    # soft low chord underneath the last note
    tail = np.zeros(max(len(w), int(0.76 * SR) + int(0.8 * SR)))
    i = int(0.76 * SR)
    for f, a in ((98.0, 0.5), (146.83, 0.35), (196.0, 0.3)):
        t = tt(0.8)
        ch = (np.sin(2 * np.pi * f * t) + 0.3 * np.sin(4 * np.pi * f * t)) * np.exp(-t / 0.4) * np.clip(t / 0.03, 0, 1)
        tail[i:i + len(ch)] += a * ch * 0.5
    return fade(mix2(w, tail), 0.004, 0.12)


def sfx_level_complete():
    # bright rising fanfare C5 E5 G5 C6 + held chord
    notes = [(0.0, 523.25, 0.2, 0.8), (0.11, 659.25, 0.2, 0.85), (0.22, 783.99, 0.22, 0.9), (0.33, 1046.5, 0.75, 1.0),
             (0.33, 783.99, 0.6, 0.5), (0.33, 659.25, 0.6, 0.5)]
    w = seq(notes, synth=lambda f, d, a: mix2(bell(f, 1.0, a, decay=0.42), 0.55 * marimba(f, 0.7, a, seed=9)))
    spark = highpass(noise(len(w), 81), 6000) * expenv(len(w), 0.25, 0.05)
    w = w + 0.05 * spark
    w = np.pad(w, (0, int(0.25 * SR)))
    return fade(circ_reverb(w, wet=0.22, rt=0.9, seed=3), 0.002, 0.15)


def sfx_congratulations():
    # bigger victory fanfare: two rising phrases and a long shimmering chord
    ph1 = [(0.0, 523.25, 0.16, 0.8), (0.12, 659.25, 0.16, 0.85), (0.24, 783.99, 0.16, 0.9), (0.36, 1046.5, 0.34, 1.0),
           (0.52, 783.99, 0.16, 0.8), (0.64, 1046.5, 0.16, 0.85), (0.76, 1318.51, 0.2, 0.9), (0.88, 1567.98, 0.95, 1.0)]
    chord = [(0.88, 1046.5, 1.0, 0.55), (0.88, 1318.51, 1.0, 0.45), (0.88, 783.99, 1.0, 0.4), (0.88, 523.25, 1.0, 0.4)]
    lead = seq(ph1, synth=lambda f, d, a: mix2(bell(f, 1.0, a, decay=0.40), 0.55 * marimba(f, 0.7, a, seed=10)))
    acc = seq(chord, synth=lambda f, d, a: mix2(bell(f, 1.2, a, decay=0.5), 0.4 * marimba(f, 0.9, a, seed=12)))
    L = max(len(lead), len(acc)) + int(0.3 * SR)
    out = np.zeros(L)
    out[:len(lead)] += lead
    out[:len(acc)] += 0.7 * acc
    # little timpani-style thump on the accents
    for s, f in ((0.0, 98.0), (0.36, 98.0), (0.88, 65.4)):
        th = tom(f, 0.4, 0.85, seed=14)
        i = int(s * SR)
        out[i:i + len(th)] += th
    spark = highpass(noise(L, 82), 5500) * np.clip((np.arange(L) / SR - 0.88) / 0.15, 0, 1) * np.exp(-np.maximum(np.arange(L) / SR - 1.0, 0) / 0.4)
    out += 0.045 * spark
    return fade(circ_reverb(out, wet=0.25, rt=1.1, seed=4), 0.002, 0.2)


# ============================================================================= MUSIC
def render_loop(dur_beats, bpm, build_fn, wet=0.18, rt=0.9, seed=1, target_peak=0.84):
    N = int(round(dur_beats * 60.0 / bpm * SR))
    buf = np.zeros((2, N))
    beat = N / float(dur_beats)
    build_fn(buf, N, beat)
    for ch in range(2):
        buf[ch] = circ_reverb(buf[ch], wet=wet, rt=rt, seed=seed + ch, bright=4200)
    # gentle master soft clip + remove DC + normalise
    buf -= buf.mean(axis=1, keepdims=True)
    peak = np.max(np.abs(buf)) + 1e-12
    buf = np.tanh(buf / peak * 1.25) / np.tanh(1.25) * target_peak
    return buf


def build_levels(buf, N, beat):
    rng = np.random.default_rng(2026)

    def add(slot, sig, gain=1.0, pan=0.0):
        a = (pan + 1.0) * np.pi / 4.0
        add_wrap(buf[0], int(slot * beat), sig, gain * np.cos(a))
        add_wrap(buf[1], int(slot * beat), sig, gain * np.sin(a))

    # 16 bars, 4/4
    chords = [
        (48, [60, 64, 67]), (45, [57, 60, 64]), (41, [53, 57, 60]), (43, [55, 59, 62]),
        (48, [60, 64, 67]), (45, [57, 60, 64]), (38, [50, 53, 57]), (43, [55, 59, 62]),
        (48, [60, 64, 67]), (45, [57, 60, 64]), (41, [53, 57, 60]), (43, [55, 59, 62]),
        (48, [60, 64, 67]), (41, [53, 57, 60]), (43, [55, 59, 62]), (48, [60, 64, 67]),
    ]

    # ---- pad (soft, slow) + bass
    for bar, (root, triad) in enumerate(chords):
        for m in triad:
            add(bar * 4, pad_note(midi(m), 4 * beat / SR * 1.02, amp=0.20, attack=0.5 * beat / SR, release=0.7 * beat / SR), pan=rng.uniform(-0.35, 0.35))
        add(bar * 4, pad_note(midi(root), 4 * beat / SR * 1.02, amp=0.26, attack=0.4 * beat / SR, release=0.6 * beat / SR), pan=0.0)

        # bass line: root on 1, root on 2&, fifth on 3, octave-ish pickup on 4&
        r = root - 12 if root >= 45 else root
        pat = [(0.0, r, 0.9), (1.5, r, 0.45), (2.5, r + 7, 0.5), (3.25, r + 12, 0.4)]
        for off, note, dur in pat:
            add(bar * 4 + off, pluck_bass(midi(note), dur * beat / SR + 0.08, amp=0.62), pan=0.0)

    # ---- percussion groove
    for bar in range(16):
        b = bar * 4
        # kick on 1 and 3 (lighter on 3)
        add(b + 0.0, kick(0.26, 0.85), pan=0.0)
        add(b + 2.0, kick(0.24, 0.62), pan=0.0)
        if bar % 4 == 3:
            add(b + 3.5, kick(0.2, 0.5), pan=0.0)
        # shaker on 8ths, accent on offbeats
        for k in range(8):
            g = 0.16 if k % 2 == 0 else 0.24
            add(b + k * 0.5, shaker(0.07, g, seed=100 + bar * 8 + k), pan=0.3 if k % 2 else -0.25)
        # congas / toms
        for off, f, g in ((1.5, 185.0, 0.34), (2.75, 150.0, 0.24), (3.5, 185.0, 0.3)):
            add(b + off, tom(f, 0.24, g, seed=bar), pan=-0.2 if off < 2 else 0.25)
        # soft rim/snap on 2 and 4
        add(b + 1.0, snap(0.1, 0.26, seed=bar + 3), pan=0.15)
        add(b + 3.0, snap(0.1, 0.28, seed=bar + 9), pan=-0.15)

    # ---- marimba melody (C major pentatonic), 8th-note grid
    scale = [60, 62, 64, 67, 69, 72, 74, 76, 79, 81, 84]
    # two 8-bar phrases; first gentle, second a bit higher/more active
    grid = []
    for bar in range(16):
        phrase = bar // 8
        # rhythm templates (8 eighth-slots): 1 = note, 0 = rest, 2 = hold-ish extra accent (same as note but longer)
        rhythm = rng.choice(8,
                            p=[0.15, 0.11, 0.14, 0.10, 0.13, 0.11, 0.15, 0.11]) if bar % 2 == 0 else 0
        pats = [
            [1, 0, 1, 1, 0, 1, 0, 1],
            [1, 0, 0, 1, 0, 1, 1, 0],
            [1, 1, 0, 1, 0, 0, 1, 1],
            [1, 0, 1, 0, 1, 0, 1, 1],
            [0, 1, 1, 0, 1, 0, 1, 0],
            [1, 0, 1, 1, 1, 0, 0, 1],
            [1, 0, 0, 1, 1, 0, 1, 0],
            [1, 1, 0, 0, 1, 0, 1, 0],
        ]
        pat = pats[(bar * 3 + phrase) % len(pats)] if bar % 4 != 0 else [1, 0, 1, 0, 1, 0, 1, 1]
        triad = chords[bar][1]
        tones = [m for m in scale if m >= 72]
        chord_pcs = set(m % 12 for m in triad)

        for k in range(8):
            if not pat[k]:
                continue
            # choose a scale note biased to chord tones, moving by small steps
            candidates = [m for m in tones if (m % 12) in chord_pcs]
            if not candidates:
                candidates = tones
            if bar % 2 == 0 and k == 0:
                # strong landing on chord tone near top of the register
                note = candidates[(bar // 2) % len(candidates)] if phrase == 0 else candidates[(bar // 2 + 1) % len(candidates)]
                prev = note
            else:
                step = rng.choice([-2, -1, -1, 1, 1, 2, 3, 0], p=[0.15, 0.2, 0.15, 0.2, 0.15, 0.08, 0.04, 0.03])
                idx = int(np.argmin([abs(t - prev) for t in tones]))
                note = tones[int(np.clip(idx + step, 0, len(tones) - 1))]
                if (note % 12) not in chord_pcs and rng.random() < 0.45:
                    # snap to a nearby chord tone
                    poss = [t for t in tones if (t % 12) in chord_pcs]
                    note = min(poss, key=lambda t: abs(t - note))
                prev = note
            accent = 1.0 if k in (0, 3, 6) else 0.78
            if phrase == 1:
                accent *= 1.05
            add(bar * 4 + k * 0.5, marimba(midi(note), 0.65, amp=0.50 * accent, seed=bar * 8 + k), pan=0.22 * np.sin(k * 1.3 + bar))

        # offbeat chord stabs ("steel drum") on 2& and 4 sometimes
        if bar % 2 == 1:
            for off in (1.5, 3.5):
                for i, m in enumerate(triad):
                    add(bar * 4 + off, marimba(midi(m + 12), 0.45, amp=0.17, seed=bar + i), pan=-0.3 + 0.15 * i)

    # ---- a few tasteful high bell answers at phrase ends (bars 7 and 15, beat 4)
    for bar in (7, 15):
        for i, m in enumerate((84, 79, 76)):
            add(bar * 4 + 3.0 + i * 0.25, bell(midi(m), 0.9, amp=0.16, decay=0.35), pan=0.35 - 0.3 * i)


def build_menu(buf, N, beat):
    rng = np.random.default_rng(77)

    def add(slot, sig, gain=1.0, pan=0.0):
        a = (pan + 1.0) * np.pi / 4.0
        add_wrap(buf[0], int(slot * beat), sig, gain * np.cos(a))
        add_wrap(buf[1], int(slot * beat), sig, gain * np.sin(a))

    # 8 bars: Cmaj7 | Am7 | Fmaj7 | G6  (each chord held 2 bars)
    prog = [
        (36, [60, 64, 67, 71]),   # Cmaj7  (2 bars)
        (33, [57, 60, 64, 67]),   # Am7    (2 bars)
        (29, [53, 57, 60, 64]),   # Fmaj7  (2 bars)
        (31, [55, 59, 62, 64]),   # G6     (2 bars)
    ]
    for half, (root, chord) in enumerate(prog):
        start = half * 8  # beats
        for m in chord:
            add(start, pad_note(midi(m), 8 * beat / SR * 1.03, amp=0.20, attack=0.9 * beat / SR, release=1.1 * beat / SR),
                pan=rng.uniform(-0.45, 0.45))
        add(start, pad_note(midi(root), 8 * beat / SR * 1.03, amp=0.32, attack=0.7 * beat / SR, release=1.0 * beat / SR), pan=0.0)
        # sparse bass: root long, fifth pickup
        add(start, pluck_bass(midi(root), 2.4 * beat / SR, amp=0.55), pan=0.0)
        add(start + 3.0, pluck_bass(midi(root + 7), 1.2 * beat / SR, amp=0.42), pan=0.0)
        add(start + 4.0, pluck_bass(midi(root), 2.0 * beat / SR, amp=0.5), pan=0.0)
        add(start + 6.5, pluck_bass(midi(root + 7), 1.0 * beat / SR, amp=0.38), pan=0.0)

        # gentle marimba arpeggio pattern over the 2 bars (8 beats): 8th-note slots
        arp_seq = [0, 1, 2, 3, 2, 1, 2, 3, 1, 2, 3, 2, 1, 0, 1, 2]
        for k in range(16):
            if k in (3, 7, 11, 15) and half % 2 == 1:
                continue
            m = chord[arp_seq[k]] + 12
            g = 0.36 if k % 4 == 0 else 0.26
            add(start + k * 0.5, marimba(midi(m), 0.8, amp=g, seed=half * 16 + k), pan=0.35 * np.sin(k * 0.9 + half))

        # soft shaker on offbeats + very soft heartbeat kick
        for k in range(8):
            if k != 0:
                add(start + k, shaker(0.07, 0.10, seed=400 + half * 8 + k), pan=0.25 if k % 2 else -0.2)
        for k in (0, 2, 4, 6):
            add(start + k, kick(0.22, 0.24 if k == 0 else 0.16), pan=0.0)

        # little bird / bell answers at the end of each 2-bar phrase
        for i, m in enumerate((84, 88, 91)):
            add(start + 7.0 + i * 0.33, bell(midi(m), 0.9, amp=0.10, decay=0.35), pan=-0.4 + 0.3 * i)

    # tropical bird chirps (sine sweeps) sprinkled through the loop
    for c in range(7):
        slot = rng.uniform(0, 32)
        base = rng.uniform(1900, 2800)
        for j in range(rng.integers(2, 4)):
            w, _ = sweep(base * rng.uniform(0.95, 1.15), base * rng.uniform(1.15, 1.45), 0.09, 'exp')
            w *= expenv(len(w), 0.05, 0.01)
            add(slot + j * 0.14, w, gain=rng.uniform(0.05, 0.09), pan=rng.uniform(-0.7, 0.7))


if __name__ == '__main__':
    sfx_funcs = [
        ('sfx_jump', sfx_jump), ('sfx_double_jump', sfx_double_jump), ('sfx_land', sfx_land),
        ('sfx_banana', sfx_banana), ('sfx_golden', sfx_golden), ('sfx_treasure', sfx_treasure),
        ('sfx_bonus', sfx_bonus), ('sfx_key', sfx_key), ('sfx_hurt', sfx_hurt), ('sfx_death', sfx_death),
        ('sfx_respawn', sfx_respawn), ('sfx_checkpoint', sfx_checkpoint), ('sfx_door_locked', sfx_door_locked),
        ('sfx_door_unlock', sfx_door_unlock), ('sfx_door_open', sfx_door_open), ('sfx_switch', sfx_switch),
        ('sfx_button', sfx_button), ('sfx_bounce', sfx_bounce), ('sfx_puzzle_correct', sfx_puzzle_correct),
        ('sfx_puzzle_wrong', sfx_puzzle_wrong), ('sfx_gate_open', sfx_gate_open), ('sfx_bridge', sfx_bridge),
        ('sfx_platform_fall', sfx_platform_fall), ('sfx_ui_click', sfx_ui_click),
        ('sfx_enemy_stomp', sfx_enemy_stomp), ('sfx_reveal', sfx_reveal), ('sfx_game_over', sfx_game_over),
        ('sfx_level_complete', sfx_level_complete), ('sfx_congratulations', sfx_congratulations),
    ]
    only = None
    import sys
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    if args:
        only = set(args)
    if only is None or 'sfx' in only or 'music' in only:
        if only is None or 'sfx' in only:
            for name, fn in sfx_funcs:
                write_wav(name, fn(), peak=0.82)
        if only is None or 'music' in only:
            print('rendering music (takes a few seconds)...')
            levels = render_loop(64, 108, build_levels, wet=0.20, rt=0.95, seed=11, target_peak=0.80)
            write_wav('music_levels', levels, peak=0.80)
            menu = render_loop(32, 76, build_menu, wet=0.26, rt=1.15, seed=31, target_peak=0.74)
            write_wav('music_menu', menu, peak=0.74)
    else:
        d = dict(sfx_funcs)
        for n in only:
            write_wav(n, d[n](), peak=0.82)
    print('done ->', OUT)
