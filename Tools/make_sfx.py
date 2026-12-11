# Generates the game's original retro sound effects as 16-bit mono WAV files.
# Usage: python3 Tools/make_sfx.py <output folder>
import math, random, struct, sys, wave, os

RATE = 22050
random.seed(7)

def env(i, n, attack=0.005, release=None):
    t = i / RATE
    a = min(1.0, t / attack) if attack > 0 else 1.0
    return a * (1.0 - i / n) if release is None else a * max(0.0, 1.0 - max(0, i - (n - release * RATE)) / (release * RATE))

def square(phase, duty=0.5):
    return 1.0 if (phase % 1.0) < duty else -1.0

def saw(phase):
    return 2.0 * (phase % 1.0) - 1.0

def tri(phase):
    p = phase % 1.0
    return 4 * p - 1 if p < 0.5 else 3 - 4 * p

def sweep(dur, f0, f1, wave_fn=square, vol=0.5, curve=1.0, vib=0.0):
    n = int(dur * RATE); out = []; ph = 0.0
    for i in range(n):
        k = (i / n) ** curve
        f = f0 + (f1 - f0) * k
        f *= 1 + vib * math.sin(2 * math.pi * 30 * i / RATE)
        ph += f / RATE
        out.append(wave_fn(ph) * vol * env(i, n))
    return out

def noise(dur, vol=0.5, cutoff=0.3, decay=1.0):
    n = int(dur * RATE); out = []; y = 0.0
    for i in range(n):
        y += cutoff * (random.uniform(-1, 1) - y)
        out.append(y * vol * (1 - i / n) ** decay)
    return out

def notes(seq, wave_fn=square, vol=0.4, gap=0.0):
    out = []
    for f, d in seq:
        n = int(d * RATE); ph = 0.0
        for i in range(n):
            ph += f / RATE
            out.append(wave_fn(ph) * vol * env(i, n, 0.003, release=min(d * 0.6, 0.08)))
        out += [0.0] * int(gap * RATE)
    return out

def mix(*parts):
    n = max(len(p) for p in parts)
    return [sum(p[i] for p in parts if i < len(p)) for i in range(n)]

def save(folder, name, samples):
    peak = max(1e-6, max(abs(s) for s in samples))
    scale = min(1.0, 0.9 / peak)
    with wave.open(os.path.join(folder, name + ".wav"), "w") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, s * scale)) * 32767)) for s in samples))

def build():
    C5, E5, G5, C6, E6, G6 = 523.25, 659.25, 783.99, 1046.5, 1318.5, 1568.0
    return {
        "shoot": sweep(0.09, 950, 420, square, 0.35, 0.6),
        "enemy_shoot": mix(sweep(0.14, 520, 200, saw, 0.35, 0.7), noise(0.06, 0.15, 0.5)),
        "enemy_windup": sweep(0.16, 500, 1100, lambda p: square(p, 0.25), 0.2),
        "hit": mix(noise(0.07, 0.6, 0.6, 1.5), sweep(0.07, 260, 90, tri, 0.5)),
        "explode": mix(noise(0.55, 0.8, 0.18, 1.6), sweep(0.4, 180, 40, square, 0.25, 0.5)),
        "player_hurt": sweep(0.28, 420, 140, square, 0.4, 1.0, vib=0.06),
        "coin": notes([(988, 0.05), (1319, 0.14)], lambda p: square(p, 0.25), 0.3),
        "kit": notes([(C5, 0.07), (E5, 0.07), (G5, 0.07), (C6, 0.07), (E6, 0.07), (G6, 0.28)], lambda p: square(p, 0.25), 0.3),
        "ui_move": notes([(880, 0.035)], lambda p: square(p, 0.25), 0.2),
        "ui_select": notes([(660, 0.05), (990, 0.1)], lambda p: square(p, 0.5), 0.25),
        "buy": notes([(784, 0.05), (1047, 0.05), (1568, 0.12)], lambda p: square(p, 0.25), 0.25),
        "error": notes([(220, 0.08), (165, 0.14)], square, 0.25, 0.02),
        "boss_roar": mix(sweep(0.9, 70, 190, saw, 0.45, 0.8, vib=0.12), noise(0.9, 0.25, 0.1, 0.8)),
        "boss_fall": mix(sweep(0.9, 420, 50, saw, 0.4, 0.7), noise(0.9, 0.5, 0.12, 1.2)),
        "repair": mix(notes([(C5, 0.08), (G5, 0.08), (C6, 0.08), (G5, 0.08), (C6, 0.08), (E6, 0.08), (G6, 0.35)], tri, 0.45),
                      sweep(0.85, 1800, 3200, lambda p: square(p, 0.1), 0.06)),
        "win": notes([(G5, 0.1), (E5, 0.1), (G5, 0.1), (C6, 0.3), (698.5, 0.1), (880, 0.1), (C6, 0.1), (E6, 0.25), (1174.7, 0.12), (C6, 0.6)], lambda p: square(p, 0.5), 0.3, 0.02),
        "banner": notes([(G5, 0.08), (C6, 0.18)], tri, 0.35),
        "talk": notes([(740, 0.03)], tri, 0.2),
    }

if __name__ == "__main__":
    folder = sys.argv[1]
    os.makedirs(folder, exist_ok=True)
    for name, s in build().items():
        save(folder, name, s)
        print(name, round(len(s) / RATE, 2), "s")
