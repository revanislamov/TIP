"""Cuts one recording of all Azerbaijani words into src/Tip.App/Assets/Voice/*.wav.

Usage: python tools/import-voice.py recording.wav
The recording is a WAV file with 16 bits. The words are in the order of NAMES with at least one second of
silence between them. Nothing is written unless exactly len(NAMES) words are found.
"""
import array
import pathlib
import sys
import wave

RATE = 24000
NAMES = [str(n) for n in [*range(1, 10), *range(10, 100, 10), 100, 1000]] + ["uplink", "offline", "online"]
STEP = RATE // 100          # 10 ms
GAP = 60                    # 0.6 s of silence ends a word
EDGE = 4                    # 40 ms are kept around a word


def read(path):
    with wave.open(str(path)) as w:
        if w.getsampwidth() != 2:
            sys.exit("The recording must have 16 bits.")
        channels, rate = w.getnchannels(), w.getframerate()
        data = array.array("h", w.readframes(w.getnframes()))
    mono = [sum(data[i:i + channels]) / channels for i in range(0, len(data), channels)]
    if rate == RATE:
        return mono
    count = int(len(mono) * RATE / rate)
    result = []
    for i in range(count):
        at = i * rate / RATE
        k = int(at)
        after = mono[min(k + 1, len(mono) - 1)]
        result.append(mono[k] + (after - mono[k]) * (at - k))
    return result


def words(samples):
    loud = [max(map(abs, samples[i:i + STEP])) for i in range(0, len(samples), STEP)]
    limit = max(loud) * 0.03
    found, start, last = [], None, 0
    for i, value in enumerate(loud):
        if value > limit:
            start, last = i if start is None else start, i
        elif start is not None and i - last > GAP:
            found.append((start, last))
            start = None
    if start is not None:
        found.append((start, last))
    return [(a, b) for a, b in found if b - a >= 8]  # shorter than 80 ms is a click


def main():
    samples = read(sys.argv[1])
    parts = words(samples)
    if len(parts) != len(NAMES):
        for a, b in parts:
            print(f"  {a / 100:.1f} - {b / 100:.1f} s")
        sys.exit(f"{len(parts)} words were found, but {len(NAMES)} are needed. Nothing was written.")
    folder = pathlib.Path(__file__).parent.parent / "src/Tip.App/Assets/Voice"
    folder.mkdir(exist_ok=True)
    gain = 28000 / max(map(abs, samples))
    for name, (a, b) in zip(NAMES, parts):
        cut = samples[max(0, a - EDGE) * STEP:(b + EDGE + 1) * STEP]
        with wave.open(str(folder / f"{name}.wav"), "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes(array.array("h", [int(v * gain) for v in cut]).tobytes())
        print(f"{name}.wav  {len(cut) / RATE:.2f} s")


if __name__ == "__main__":
    main()
