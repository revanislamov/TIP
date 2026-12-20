"""Cuts one recording of all words of a language into src/Tip.App/Assets/Voice/<language>/*.wav.

Usage: python tools/import-voice.py az|en|tr|ru recording.wav
The recording is a WAV file with 16 bits. The words are in the order of WORDS with at least one second of
silence between them. Nothing is written unless exactly as many words are found.
The names are those of Announcer.Recordings in src/Tip.Core/Monitoring/Announcer.cs.
"""
import array
import pathlib
import sys
import wave

RATE = 24000


def numbers(values, text):
    return dict(zip(map(str, values), text.split(", "), strict=True))


TENS = range(10, 100, 10)
WORDS = {
    "az": {
        **numbers(range(1, 10), "bir, iki, üç, dörd, beş, altı, yeddi, səkkiz, doqquz"),
        **numbers(TENS, "on, iyirmi, otuz, qırx, əlli, altmış, yetmiş, səksən, doxsan"),
        **numbers([100, 1000], "yüz, min"),
        "uplink": "Aplink çıxdı",
        "offline": "cihaz oflayn oldu",
        "online": "cihaz yenidən qoşuldu",
    },
    "tr": {
        **numbers(range(1, 10), "bir, iki, üç, dört, beş, altı, yedi, sekiz, dokuz"),
        **numbers(TENS, "on, yirmi, otuz, kırk, elli, altmış, yetmiş, seksen, doksan"),
        **numbers([100, 1000], "yüz, bin"),
        "uplink": "Aplink kesildi",
        "offline": "cihaz çevrimdışı oldu",
        "online": "cihaz yeniden bağlandı",
    },
    "en": {
        **numbers(range(1, 11), "one, two, three, four, five, six, seven, eight, nine, ten"),
        **numbers(range(11, 20), "eleven, twelve, thirteen, fourteen, fifteen, sixteen, seventeen, eighteen, nineteen"),
        **numbers(TENS[1:], "twenty, thirty, forty, fifty, sixty, seventy, eighty, ninety"),
        **numbers([100, 1000], "hundred, thousand"),
        "uplink": "Uplink down",
        "offline-one": "device went offline",
        "offline-many": "devices went offline",
        "online-one": "device is back online",
        "online-many": "devices are back online",
    },
    "ru": {
        **numbers(range(1, 11), "одно, два, три, четыре, пять, шесть, семь, восемь, девять, десять"),
        **numbers(range(11, 20), "одиннадцать, двенадцать, тринадцать, четырнадцать, пятнадцать, шестнадцать, "
                                 "семнадцать, восемнадцать, девятнадцать"),
        **numbers(TENS[1:], "двадцать, тридцать, сорок, пятьдесят, шестьдесят, семьдесят, восемьдесят, девяносто"),
        **numbers(range(100, 1000, 100), "сто, двести, триста, четыреста, пятьсот, шестьсот, семьсот, восемьсот, девятьсот"),
        **numbers(range(1000, 10000, 1000), "тысяча, две тысячи, три тысячи, четыре тысячи, пять тысяч, шесть тысяч, "
                                            "семь тысяч, восемь тысяч, девять тысяч"),
        "uplink": "Аплинк упал",
        "offline-one": "устройство отключилось",
        "offline-few": "устройства отключились",
        "offline-many": "устройств отключилось",
        "online-one": "устройство снова в сети",
        "online-few": "устройства снова в сети",
        "online-many": "устройств снова в сети",
    },
}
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
    if len(sys.argv) != 3 or sys.argv[1] not in WORDS:
        sys.exit(__doc__)
    language, names = sys.argv[1], list(WORDS[sys.argv[1]])
    samples = read(sys.argv[2])
    parts = words(samples)
    if len(parts) != len(names):
        for a, b in parts:
            print(f"  {a / 100:.1f} - {b / 100:.1f} s")
        sys.exit(f"{len(parts)} words were found, but {len(names)} are needed. Nothing was written.")
    folder = pathlib.Path(__file__).parent.parent / "src/Tip.App/Assets/Voice" / language
    folder.mkdir(parents=True, exist_ok=True)
    gain = 28000 / max(map(abs, samples))
    for name, (a, b) in zip(names, parts):
        cut = samples[max(0, a - EDGE) * STEP:(b + EDGE + 1) * STEP]
        with wave.open(str(folder / f"{name}.wav"), "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes(array.array("h", [int(v * gain) for v in cut]).tobytes())
        print(f"{name}.wav  {len(cut) / RATE:.2f} s")


if __name__ == "__main__":
    main()
