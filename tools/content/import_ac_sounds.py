"""Prépare les sons Assetto Corsa (common.bank) pour content/audio.

Extraire d'abord : dotnet run --project tools/fmod_bank_inspect -c Release -- common.bank --extract <dossier>
Puis : python tools/content/import_ac_sounds.py <dossier>
"""
import array
import math
import sys
import wave
from pathlib import Path

CONTENT = Path(__file__).resolve().parents[2] / "content" / "audio"

# fichier du jeu -> échantillon de la banque
IMPACTS = {
    "concrete_light_1": "impact_2",
    "concrete_medium_1": "crash_wall_p2",
    "concrete_heavy_1": "crash_wall_p",
    "concrete_heavy_2": "crash_wall_2unp",
    "body_medium_1": "crash_hit_nascar",
    "body_heavy_1": "crash_squeak_unp",
}
LOOPS = {"grass": "grass_4_p", "sand": "sand2_p", "gravel": "tyres_gravel"}


def read_mono(path):
    with wave.open(str(path), "rb") as w:
        channels, rate = w.getnchannels(), w.getframerate()
        pcm = array.array("h", w.readframes(w.getnframes()))
    return [sum(pcm[i:i + channels]) / (channels * 32768.0) for i in range(0, len(pcm), channels)], rate


def write_mono(path, samples, rate):
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(array.array("h", (round(max(-1.0, min(1.0, s)) * 32767) for s in samples)).tobytes())


def impact(samples, rate):
    """Sans silence de tête, 2 s au plus avec fondu de sortie, crête -1 dBFS."""
    threshold = max(map(abs, samples)) * 0.02
    start = next(i for i, s in enumerate(samples) if abs(s) > threshold)
    out = samples[start:start + 2 * rate]
    fade = min(len(out), rate // 50)
    for i in range(fade):
        out[-1 - i] *= i / fade
    gain = 10 ** (-1 / 20) / max(map(abs, out))
    return [s * gain for s in out]


def loop(samples, rate):
    """Fond la fin dans le début (0,15 s, puissance constante), niveau efficace -20 dBFS sans écrêtage."""
    fade = int(0.15 * rate)
    out = samples[:-fade]
    for i in range(fade):
        t = i / fade * math.pi / 2
        out[i] = out[i] * math.sin(t) + samples[len(samples) - fade + i] * math.cos(t)
    rms = math.sqrt(sum(s * s for s in out) / len(out))
    gain = min(0.1 / rms, 0.99 / max(map(abs, out)))
    return [s * gain for s in out]


def main(source):
    for folder, table, process in (("impacts", IMPACTS, impact), ("surfaces", LOOPS, loop)):
        for target, name in table.items():
            samples, rate = read_mono(source / f"{name}.wav")
            out = process(samples, rate)
            write_mono(CONTENT / folder / f"{target}.wav", out, rate)
            rms = math.sqrt(sum(s * s for s in out) / len(out))
            print(f"{folder}/{target}.wav <- {name} : {len(out) / rate:.2f} s, efficace {20 * math.log10(rms):.1f} dBFS")


if __name__ == "__main__":
    main(Path(sys.argv[1]))
