"""Generate original synthesized sound effects for KESHIPIN XR."""

from __future__ import annotations

import math
import os
import random
import struct
import wave

SAMPLE_RATE = 44100
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "Assets", "KeshipinXr", "Resources", "KeshipinXr")
RNG = random.Random(20261229)


def clamp(value: float) -> float:
    return max(-1.0, min(1.0, value))


def write_wav(name: str, samples: list[float]) -> None:
    os.makedirs(OUT_DIR, exist_ok=True)
    path = os.path.join(OUT_DIR, name)
    with wave.open(path, "w") as wav:
        wav.setnchannels(1)
        wav.setsampwidth(2)
        wav.setframerate(SAMPLE_RATE)
        frames = b"".join(struct.pack("<h", int(clamp(sample) * 32767.0)) for sample in samples)
        wav.writeframes(frames)


def env_exp(index: int, length: int, attack: float, release: float) -> float:
    t = index / max(1, length - 1)
    a = min(1.0, t / max(1e-4, attack))
    r = min(1.0, (1.0 - t) / max(1e-4, release))
    return a * r


def tone(freq: float, duration: float, volume: float = 0.4, attack: float = 0.02, release: float = 0.2) -> list[float]:
    length = int(SAMPLE_RATE * duration)
    samples = []
    for i in range(length):
        t = i / SAMPLE_RATE
        samples.append(math.sin(2.0 * math.pi * freq * t) * volume * env_exp(i, length, attack, release))
    return samples


def noise(duration: float, volume: float = 0.2, attack: float = 0.01, release: float = 0.2) -> list[float]:
    length = int(SAMPLE_RATE * duration)
    samples = []
    for i in range(length):
        samples.append((RNG.random() * 2.0 - 1.0) * volume * env_exp(i, length, attack, release))
    return samples


def mix(*parts: list[float]) -> list[float]:
    length = max(len(part) for part in parts)
    out = [0.0] * length
    for part in parts:
        for i, sample in enumerate(part):
            out[i] += sample
    peak = max(1e-6, max(abs(sample) for sample in out))
    if peak > 0.95:
        out = [sample * 0.95 / peak for sample in out]
    return out


def lowpass(samples: list[float], alpha: float) -> list[float]:
    out = []
    prev = 0.0
    for sample in samples:
        prev = prev + alpha * (sample - prev)
        out.append(prev)
    return out


def chirp(start: float, end: float, duration: float, volume: float) -> list[float]:
    length = int(SAMPLE_RATE * duration)
    samples = []
    for i in range(length):
        t = i / max(1, length - 1)
        freq = start + (end - start) * t
        samples.append(math.sin(2.0 * math.pi * freq * (i / SAMPLE_RATE)) * volume * env_exp(i, length, 0.05, 0.25))
    return samples


def loop_noise(duration: float, volume: float, cutoff: float) -> list[float]:
    raw = noise(duration, volume, 0.02, 0.02)
    filtered = lowpass(raw, cutoff)
    fade = int(SAMPLE_RATE * 0.02)
    for i in range(fade):
        filtered[i] *= i / fade
        filtered[-1 - i] *= i / fade
    return filtered


def bgm(duration: float, roots: list[float], volume: float) -> list[float]:
    length = int(SAMPLE_RATE * duration)
    samples = [0.0] * length
    step = int(SAMPLE_RATE * 0.5)
    for start in range(0, length, step):
        freq = roots[(start // step) % len(roots)]
        for i in range(min(step, length - start)):
            t = (start + i) / SAMPLE_RATE
            env = env_exp(i, step, 0.08, 0.35)
            samples[start + i] += math.sin(2.0 * math.pi * freq * t) * volume * env
            samples[start + i] += math.sin(2.0 * math.pi * freq * 1.5 * t) * volume * 0.25 * env
    return samples


def main() -> None:
    write_wav("grab.wav", mix(tone(420, 0.08, 0.25, 0.01, 0.5), noise(0.06, 0.08, 0.01, 0.6)))
    write_wav("pull_loop.wav", loop_noise(0.45, 0.18, 0.18))
    write_wav("charge_loop.wav", mix(loop_noise(0.5, 0.08, 0.08), tone(110, 0.5, 0.12, 0.1, 0.1)))
    write_wav("release.wav", mix(chirp(280, 90, 0.16, 0.45), noise(0.1, 0.18, 0.005, 0.7)))
    write_wav("slide_loop.wav", loop_noise(0.4, 0.14, 0.22))
    write_wav("ice_slide_loop.wav", loop_noise(0.4, 0.12, 0.45))
    write_wav("hit_eraser.wav", mix(tone(180, 0.12, 0.45, 0.005, 0.55), noise(0.08, 0.2, 0.002, 0.7)))
    write_wav("hit_book.wav", mix(tone(140, 0.14, 0.4, 0.004, 0.5), noise(0.09, 0.16, 0.002, 0.65)))
    write_wav("hit_case.wav", mix(tone(220, 0.11, 0.38, 0.004, 0.5), noise(0.07, 0.18, 0.002, 0.7)))
    write_wav("fall.wav", mix(chirp(240, 70, 0.28, 0.4), noise(0.22, 0.12, 0.01, 0.6)))
    write_wav("place.wav", mix(tone(260, 0.1, 0.28, 0.01, 0.45), noise(0.05, 0.08, 0.01, 0.6)))
    write_wav("ice_card.wav", mix(chirp(520, 880, 0.22, 0.28), tone(1320, 0.18, 0.12, 0.02, 0.5)))
    write_wav("watch_touch.wav", tone(740, 0.07, 0.22, 0.005, 0.55))
    write_wav("menu_confirm.wav", mix(tone(520, 0.09, 0.22, 0.008, 0.45), tone(780, 0.09, 0.12, 0.01, 0.5)))
    write_wav("win.wav", mix(tone(523, 0.18, 0.25, 0.02, 0.4), tone(659, 0.22, 0.22, 0.04, 0.4), tone(784, 0.28, 0.2, 0.06, 0.45)))
    write_wav("lose.wav", mix(tone(330, 0.22, 0.24, 0.02, 0.45), tone(247, 0.3, 0.2, 0.04, 0.5)))
    write_wav("ui_confirm.wav", tone(660, 0.08, 0.2, 0.006, 0.5))
    write_wav("bgm_menu.wav", bgm(8.0, [196, 247, 220, 175], 0.12))
    write_wav("bgm_match.wav", bgm(8.0, [147, 165, 131, 175], 0.1))


if __name__ == "__main__":
    main()
