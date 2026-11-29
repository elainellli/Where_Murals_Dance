"""Layered Dunhuang score with four instrument stems and separate auxiliary stems."""
from __future__ import annotations

import argparse
from dataclasses import asdict, dataclass
import hashlib
import itertools
import json
import math
from pathlib import Path
import struct
import wave

import numpy as np

from sample_bank import SampleBank


ROOT = Path(__file__).resolve().parents[2]
SR = 48000
DURATION = 60
BPM = 100
BEAT = 60 / BPM
STARTS = {1: 0.0, 2: 12.0, 3: 26.4, 4: 40.8}
NAMES = {1: "piano", 2: "guzheng", 3: "sheng", 4: "pipa"}
AUXILIARY = {5: "hand_chime", 6: "woodblock", 7: "gong", 8: "drum",
             9: "shaker", 10: "fangxiang", 11: "qing"}
TRACK_NAMES = {**NAMES, **AUXILIARY}
TRACK_STARTS = {**STARTS, **{stem: 0.0 for stem in AUXILIARY}}
# Stop new attacks briefly; natural releases and reflections continue across breaths.
ATTACK_RESTS = [(round(STARTS[s] - 0.2, 6), STARTS[s]) for s in (3, 4)]
CHORDS = {
    "D": [50, 57, 62, 66, 69, 76],
    "Bm": [47, 54, 59, 62, 66, 73],
    "G": [43, 50, 55, 59, 62, 69],
    "A": [45, 52, 57, 62, 64, 69],
}
HARMONY = [
    (0, "D"), (2.4, "Bm"), (4.8, "G"), (7.2, "A"), (9.6, "D"),
    (12, "D"), (14.4, "G"), (16.8, "Bm"), (19.2, "A"),
    (21.6, "G"), (24, "D"),
    (STARTS[3], "D"), (31.2, "G"), (36, "D"), (38.4, "A"),
    (STARTS[4], "D"), (43.2, "G"), (45.6, "Bm"), (48, "A"),
    (50.4, "G"), (52.8, "A"), (55.2, "D"), (57.6, "D"),
]


@dataclass
class Note:
    stem: int
    instrument: str
    start: float
    duration: float
    pitch: int
    gain: float
    pan: float = 0.0
    role: str = "support"


def chord_at(time: float) -> list[int]:
    return CHORDS[next(name for start, name in reversed(HARMONY) if time >= start)]


def make_score() -> list[Note]:
    notes: list[Note] = []

    def add(stem, instrument, start, duration, pitch, gain, pan=0, role="support"):
        start = round(float(start), 6)
        if start < TRACK_STARTS[stem] or start >= 59.6:
            return
        if any(left <= start < right for left, right in ATTACK_RESTS):
            return
        stop = min(start + duration, 59.95)
        for left, _ in ATTACK_RESTS:
            if start < left < stop:
                stop = left
        if stop - start >= 0.025:
            notes.append(Note(stem, instrument, start, round(stop - start, 6),
                              int(pitch), gain, pan, role))

    # Soft piano voicings leave the theme clear and work without unlocks.
    for i, (start, name) in enumerate(HARMONY):
        if start in (STARTS[3], STARTS[4]):
            continue  # Dedicated transition chords already supply these voicings.
        end = HARMONY[i + 1][0] if i + 1 < len(HARMONY) else 59.8
        chord = CHORDS[name]
        solemn = STARTS[3] <= start < STARTS[4]
        pitches = chord[:2] if solemn else [chord[1], chord[2], chord[4]]
        for j, pitch in enumerate(pitches):
            add(1, "piano", start + j * 0.024, min(2.2 if solemn else 1.5, end - start), pitch,
                0.040 if start >= STARTS[4] else (0.025 if start < 12 else 0.030),
                (j - 1) * 0.20, "foundation")
        bass = chord[0] - 12 if solemn else chord[0]
        add(1, "piano", start, min(2.4 if solemn else 1.6, end - start), bass,
            0.059 if start >= STARTS[4] else 0.048, -0.12, "foundation")

    # The opening D–E–A gesture develops into answers, a cantabile middle,
    # and a wider final statement. Written gates reach the next attack.
    def phrase(base, events, beats, gain, pan=-0.12, *, stem=1, instrument="piano", role="melody"):
        for i, (offset, pitch) in enumerate(events):
            next_offset = events[i + 1][0] if i + 1 < len(events) else beats
            length = (next_offset - offset) * BEAT * 0.96
            expression = 0.94 + 0.10 * math.sin(math.pi * i / max(1, len(events) - 1))
            start = round(base + offset * BEAT, 6)
            if any(left <= start < right for left, right in ATTACK_RESTS):
                continue
            add(stem, instrument, start, length, pitch, gain * expression, pan, role)

    opening = [(0, 74), (1, 76), (1.5, 81), (2.5, 78), (3.5, 76),
               (4, 74), (5, 71), (6, 74), (6.5, 76), (7, 78)]
    answer = [(0, 76), (0.5, 78), (1.5, 81), (2.5, 78), (3, 76),
              (4, 74), (5, 71), (5.5, 69), (6.5, 71), (7, 74)]
    phrase(0.6, opening, 8, 0.138)
    phrase(5.4, answer, 8, 0.143)
    phrase(10.2, [(0, 76), (1, 78), (2, 81), (2.5, 78)], 4, 0.125)
    for start, pitch in [(1.44, 78), (4.44, 71), (6.24, 76), (9.54, 71)]:
        add(1, "piano", start, 0.055, pitch, 0.052, -0.14, "ornament")

    # The piano theme remains present as new instruments join the ensemble.
    phrase(12.6, [(0, 74), (1, 76), (1.5, 81), (3, 78), (4, 76), (5.5, 74), (6.5, 76)], 8, 0.108, 0.04)
    phrase(17.4, [(0, 76), (1, 78), (2, 81), (3.5, 78), (4.5, 74), (6, 76), (7, 71)], 8, 0.108, 0.04)
    # Descend towards the shared A at the start of the solemn phrase.
    phrase(22.2, [(0, 81), (0.5, 78), (1.5, 76), (2, 74),
                  (3, 76), (4.5, 71), (5.5, 69)], 7, 0.108)

    phrase(STARTS[3], [(0, 74), (2, 76), (3, 81), (5, 78), (6.5, 76)], 8, 0.108)
    phrase(31.2, [(0, 76), (2, 78), (3.5, 81), (5.5, 78), (7, 74)], 8, 0.108)
    phrase(36, [(0, 71), (1.5, 74), (3, 76), (4, 78),
                (5, 81), (6, 78), (7.5, 83)], 8, 0.108)
    for i in range(12):
        start = round(27 + i * 1.2, 6)
        chord = chord_at(start)
        add(1, "piano", start, 1.0, chord[0], 0.065, -0.12, "foundation")

    climax = [(0, 74), (1.5, 76), (4, 81), (6.5, 78)]
    climax_answer = [(0, 76), (2.5, 78), (5, 74), (7, 81)]
    peak = [(0, 81), (1.5, 86), (4, 81), (6, 78), (7, 74)]
    # The downbeat carries the spread chord; the theme answers on beat two.
    for block, events, gain in [(0, climax, 0.110), (1, climax_answer, 0.112),
                                 (2, peak, 0.114)]:
        phrase(STARTS[4] + BEAT + block * 8 * BEAT, events, 8, gain, 0.05)
    phrase(55.8, [(0, 78), (1, 81), (2, 78), (3, 76),
                  (4, 74), (5, 71), (6, 74)], 6.8, 0.110, 0)

    # Continuous global 0.6-second pulse; section boundaries never reset it.
    for beat in range(100):
        start = beat * BEAT
        solemn = STARTS[3] <= start < STARTS[4]
        if (solemn or start < 12) and beat % 2:
            continue
        downbeat = 0.045 if start >= STARTS[4] else 0.030
        add(8, "drum", start, 0.19, 38,
            (downbeat if beat % 4 == 0 else 0.014) * (0.55 if solemn else 1), 0)
    # 3+3+2 eighth-note accents are a modern dance arrangement, in unchanged 4/4.
    for bar in range(5, 25):
        base = round(bar * 2.4, 6)
        if 26.4 <= base < 40.8:
            continue
        for offset in (0, 0.9, 1.8):
            add(6, "woodblock", base + offset, 0.10, 76,
                0.031 if base < STARTS[3] else 0.023, 0.40, "ornament")
        if bar % 2 == 0:
            add(9, "shaker", base + 1.5, 0.065, 82, 0.009, -0.40, "ornament")
    for start, pitch, gain in [(0, 86, 0.032), (4.8, 81, 0.022), (9.6, 86, 0.024),
                               (14.4, 86, 0.022), (24, 81, 0.020),
                               (31.2, 74, 0.020), (36, 81, 0.018),
                               (45.6, 86, 0.023), (55.2, 86, 0.026)]:
        add(5, "hand_chime", start, 2.0, pitch, gain, 0.32, "ornament")
    for start in (26.4, 40.8):
        add(7, "gong", start, 3.4, 38, 0.026, -0.30, "ornament")

    # Auxiliary transitions are included in every ready-made unlock mix.
    for pitch, gain in [(86, 0.10), (93, 0.045)]:
        add(10, "fangxiang", 12, 1.5, pitch, gain, 0.12)
    for pitch in (38, 45, 50, 62):
        add(1, "piano", STARTS[3], 1.9, pitch, 0.062, 0, "foundation")
    for k in range(6):
        start = round(STARTS[4] - 1.4 + k * 0.2, 6)
        add(8, "drum", start, 0.16, 43, 0.023 + k * 0.007, 0)
    for j, pitch in enumerate((38, 50, 57, 66, 74, 81, 90)):
        add(1, "piano", STARTS[4], 2.6, pitch, 0.077, (j - 3) * 0.12, "foundation")
    add(11, "qing", STARTS[4], 2.2, 86, 0.06, -0.28)

    # Guzheng becomes the lotus foreground: short gestures, not a constant ostinato.
    zither = [
        [(0, 50), (.5, 52), (1, 57), (2, 62), (2.5, 64), (3, 66),
         (4, 64), (5, 62), (5.5, 59), (6.5, 57), (7, 62)],
        [(0, 55), (.5, 59), (1.5, 62), (2, 64), (3, 62), (4, 59),
         (4.5, 57), (5, 59), (6, 62), (7, 59)],
        [(0, 57), (.5, 62), (1, 64), (2, 66), (2.5, 64), (3, 62),
         (4, 59), (5, 57), (5.5, 59), (6.5, 62), (7, 57)],
    ]
    for block, events in enumerate(zither):
        phrase(12 + block * 4.8, events, 8, 0.115, -0.24,
               stem=2, instrument="guzheng", role="feature")
    for start in (12, 16.8, 21.6):
        chord = chord_at(start)
        for i, pitch in enumerate(chord[1:4]):
            add(2, "guzheng", start + i * 0.055, 0.7, pitch, 0.070, -0.24, "ornament")
    for bar in range(11, 25):
        base = round(bar * 2.4, 6)
        chord = chord_at(base)
        for offset, index in [(0, 1), (0.6, 2), (1.2, 3), (1.8, 2)]:
            add(2, "guzheng", base + offset, 1.0, chord[index],
                0.095 if base < STARTS[4] else 0.090, -0.26)

    # Sheng carries a breathing melodic voice over open, quiet lower support.
    breath_phrases = [
        (26.4, [(0, 62), (2, 64), (3, 69), (5, 66), (6.5, 64)], 8),
        (31.2, [(0, 67), (2, 69), (3.5, 74), (5.5, 71), (7, 69)], 8),
        (36, [(0, 66), (2, 69), (3, 71), (4, 73), (5.5, 76), (6.5, 73)], 8),
    ]
    for base, events, beats in breath_phrases:
        phrase(base, events, beats, 0.095, 0.10, stem=3, instrument="sheng", role="feature")
    for base, events in [
        (40.8, [(0, 66), (2, 69), (4, 74), (6, 71)]),
        (45.6, [(0, 62), (2, 66), (4, 69), (6, 71)]),
        (50.4, [(0, 67), (2, 69), (4, 74), (6, 71)]),
        (55.2, [(0, 69), (2, 66), (4, 64), (6, 62)]),
    ]:
        phrase(base, events, 8, 0.080, 0.10, stem=3, instrument="sheng", role="continuing_melody")
    for i, (start, name) in enumerate(HARMONY):
        if start < STARTS[3]:
            continue
        end = HARMONY[i + 1][0] if i + 1 < len(HARMONY) else 59.8
        pitches = CHORDS[name][1:2] if start < STARTS[4] else CHORDS[name][1:3]
        for j, pitch in enumerate(pitches):
            add(3, "sheng", start, end - start - 0.08, pitch,
                0.024 if start < STARTS[4] else 0.040, 0.10 + j * 0.10)

    # Pipa now presents the motif in front; sparse support leaves each pluck space.
    pipa_phrases = [
        [(0, 74), (.5, 76), (1.5, 81), (2.5, 78), (3.5, 76), (4, 74),
         (5, 71), (6, 74), (6.5, 76), (7, 78)],
        [(0, 76), (.5, 78), (1.5, 81), (2.5, 83), (3.5, 81), (4, 78),
         (5, 76), (5.5, 74), (6.5, 76), (7, 81)],
        [(0, 81), (.5, 83), (1.5, 86), (2.5, 83), (3, 81), (4, 78),
         (5, 81), (6, 78), (6.5, 76), (7, 74)],
    ]
    for block, events in enumerate(pipa_phrases):
        base = STARTS[4] + block * 4.8
        phrase(base, events, 8, 0.250 + block * 0.008, 0.25,
               stem=4, instrument="pipa", role="feature")
    phrase(55.2, [(0, 78), (.5, 81), (1.5, 78), (2.5, 76), (3, 74),
                  (4, 76), (5, 74), (6, 71), (7, 74)], 7.8, 0.225, 0.25,
           stem=4, instrument="pipa", role="feature")
    for j, pitch in enumerate((62, 69, 78)):
        add(4, "pipa", STARTS[4] + j * 0.025, 0.55, pitch, 0.060, 0.25, "ornament")
    # A pitched instrument's gate ends before the same key is re-struck.
    previous_keys = {}
    for note in sorted(notes, key=lambda n: n.start):
        if note.instrument not in ("piano", "guzheng", "sheng", "pipa"):
            continue
        key = (note.instrument, note.pitch)
        previous = previous_keys.get(key)
        if previous and previous.start + previous.duration > note.start:
            previous.duration = round(note.start - previous.start - 0.012, 6)
        previous_keys[key] = note
    return sorted(notes, key=lambda n: (n.start, n.stem, n.pitch))


def synth(note: Note) -> np.ndarray:
    """Timbre sketches, not recordings or authentic instrument sample libraries."""
    kind = note.instrument
    plucked = kind in ("konghou", "pipa", "qing", "fangxiang")
    tail = 0.5 if plucked else 0.15
    t = np.arange(round((note.duration + tail) * SR), dtype=np.float64) / SR
    frequency = 440 * 2 ** ((note.pitch - 69) / 12)
    seed = int.from_bytes(hashlib.sha256(
        f"{kind}:{note.pitch}:{note.start}".encode()).digest()[:4], "little")
    rng = np.random.default_rng(seed)
    signal = np.zeros_like(t)
    if kind in ("konghou", "pipa"):
        bright = kind == "pipa"
        for h in range(1, 15 if bright else 11):
            if frequency * h >= SR * 0.46:
                break
            amplitude = (1 / h ** (1.12 if bright else 1.6))
            decay = (0.45 if bright else 1.45) / (1 + h * 0.13)
            phase = 2 * np.pi * frequency * h * (1 + 0.000035 * h * h) * t
            signal += amplitude * np.sin(phase) * np.exp(-t / decay)
        attack = 0.003 if bright else 0.008
    elif kind in ("qing", "fangxiang"):
        for ratio, amp in [(1, 1), (2.76, 0.26), (4.07, 0.11), (5.42, 0.035)]:
            if frequency * ratio < SR * 0.46:
                signal += amp * np.sin(2 * np.pi * frequency * ratio * t) * np.exp(-t / (1.6 / ratio))
        attack = 0.002
    elif kind in ("drum", "wood", "shaker"):
        noise = rng.standard_normal(len(t))
        if kind == "drum":
            phase = 2 * np.pi * (67 * t + 15 * (1 - np.exp(-t * 40)) / 40)
            signal = np.sin(phase) * np.exp(-t * 18) + noise * np.exp(-t * 95) * 0.12
        elif kind == "wood":
            signal = (np.sin(2 * np.pi * 920 * t) + 0.4 * np.sin(2 * np.pi * 1470 * t)) * np.exp(-t * 85)
        else:
            signal = (noise - np.roll(noise, 1)) * np.exp(-t * 65) * 0.3
        attack = 0.001
    else:
        if kind in ("xiao", "panflute", "xun"):
            harmonics = [1, 0.14, 0.055, 0.018] if kind != "panflute" else [1, 0.21, 0.07, 0.03]
            vibrato = 0.0026 * (1 - np.exp(-t * 3)) * np.sin(2 * np.pi * 4.6 * t)
            phase = 2 * np.pi * frequency * t + frequency * vibrato / 4.6
            for h, amp in enumerate(harmonics, 1):
                if frequency * h < SR * 0.46:
                    signal += amp * np.sin(phase * h)
            noise = rng.standard_normal(len(t))
            breath = (noise + np.roll(noise, 1) + np.roll(noise, 2)) / 3
            signal += breath * (0.024 if kind == "xun" else 0.035)
            attack = 0.025 if kind == "panflute" else 0.055
        elif kind == "sheng":
            for h, amp in enumerate([1, 0.23, 0.16, 0.07, 0.035, 0.025], 1):
                signal += amp * np.sin(2 * np.pi * frequency * h * t)
            signal *= 0.95 + 0.05 * np.sin(2 * np.pi * 0.7 * t)
            attack = 0.09
        else:
            harmonics = [1, 0.18, 0.045] if kind == "air_pad" else [1, 0.28, 0.12, 0.045]
            for h, amp in enumerate(harmonics, 1):
                signal += amp * (np.sin(2 * np.pi * frequency * h * t) +
                                 0.3 * np.sin(2 * np.pi * frequency * h * 1.0015 * t))
            attack = 0.16 if kind == "air_pad" else 0.012
    envelope = np.minimum(t / attack, 1)
    if plucked:
        release = np.clip((note.duration + tail - t) / 0.22, 0, 1)
    else:
        release = np.clip((note.duration + tail - t) / min(0.15, note.duration / 2), 0, 1)
    signal *= envelope * release
    return (signal * note.gain).astype(np.float32)


def render_stem(notes: list[Note], stem: int, bank: SampleBank) -> np.ndarray:
    audio = np.zeros((SR * DURATION, 2), dtype=np.float32)
    for note in notes:
        if note.stem != stem:
            continue
        signal = bank.render(note) if note.instrument in bank.instruments else synth(note)
        start = round(note.start * SR)
        count = min(len(signal), len(audio) - start)
        angle = (note.pan + 1) * np.pi / 4
        audio[start:start + count, 0] += signal[:count] * math.cos(angle)
        audio[start:start + count, 1] += signal[:count] * math.sin(angle)
    # Linear stereo reflections preserve exact additivity across all combinations.
    dry = audio.copy()
    for delay, amount, swap in [(0.071, 0.13, True), (0.137, 0.10, False),
                                 (0.233, 0.075, True), (0.379, 0.045, False),
                                 (0.563, 0.025, True)]:
        shift = round(delay * SR)
        audio[shift:] += dry[:-shift, ::-1] * amount if swap else dry[:-shift] * amount
    audio[:round(TRACK_STARTS[stem] * SR)] = 0
    fade = round(0.45 * SR)
    audio[-fade:] *= np.linspace(1, 0, fade, dtype=np.float32)[:, None]
    return audio


def write_wav(path: Path, audio: np.ndarray) -> None:
    peak = float(np.max(np.abs(audio)))
    if not np.isfinite(audio).all() or peak >= 1:
        raise ValueError(f"Invalid or clipped audio: {path}, peak={peak}")
    pcm = np.rint(audio.astype(np.float64) * 8388607).astype("<i4")
    packed = pcm.view(np.uint8).reshape(-1, 4)[:, :3].copy()
    with wave.open(str(path), "wb") as output:
        output.setnchannels(2)
        output.setsampwidth(3)
        output.setframerate(SR)
        output.writeframes(packed.tobytes())


def variable_length(value: int) -> bytes:
    encoded = [value & 127]
    while value >> 7:
        value >>= 7
        encoded.insert(0, (value & 127) | 128)
    return bytes(encoded)


def write_midi(path: Path, notes: list[Note]) -> None:
    # GM assignments are audition substitutes; WAV uses the documented sample bank.
    programs = {"piano": 0, "qing": 14, "fangxiang": 10,
                "guzheng": 107, "sheng": 20, "pipa": 106,
                "hand_chime": 14, "woodblock": 115}
    channels = {name: i if i < 9 else i + 1 for i, name in enumerate(programs)}
    conductor = [(0, b"\xff\x51\x03" + int(600000).to_bytes(3, "big")),
                 (0, b"\xff\x58\x04\x04\x02\x18\x08")]
    for stem, name in [(1, "Deer"), (2, "Lotus"), (3, "Buddha"), (4, "Apsara")]:
        time = STARTS[stem]
        text = name.encode()
        conductor.append((round(time / BEAT * 480), b"\xff\x06" + variable_length(len(text)) + text))
    tracks = [conductor]
    for stem in TRACK_NAMES:
        label = TRACK_NAMES[stem].encode()
        events = [(0, b"\xff\x03" + variable_length(len(label)) + label)]
        for name in sorted({n.instrument for n in notes if n.stem == stem}):
            if name in programs:
                events.append((0, bytes([0xC0 + channels[name], programs[name]])))
        for n in notes:
            if n.stem != stem:
                continue
            channel = channels.get(n.instrument, 9)
            pitch = {"drum": 45, "wood": 76, "shaker": 70, "gong": 52}.get(n.instrument, n.pitch)
            velocity = max(16, min(110, round(60 + 20 * math.log10(max(n.gain, 0.001) / 0.07))))
            start = round(n.start / BEAT * 480)
            end = round((n.start + n.duration) / BEAT * 480)
            events.extend([(start, bytes([0x90 + channel, pitch, velocity])),
                           (end, bytes([0x80 + channel, pitch, 0]))])
        tracks.append(events)
    result = b"MThd" + struct.pack(">IHHH", 6, 1, len(tracks), 480)
    for events in tracks:
        previous, data = 0, bytearray()
        for tick, event in sorted(events, key=lambda e: (e[0], e[1][0])):
            data += variable_length(tick - previous) + event
            previous = tick
        data += variable_length(48000 - previous) + b"\xff\x2f\x00"
        result += b"MTrk" + struct.pack(">I", len(data)) + data
    path.write_bytes(result)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=ROOT / "Music" / "piano-v7")
    parser.add_argument("--cache", type=Path, default=Path.home() / ".cache" / "wall-dance-music")
    args = parser.parse_args()
    output = args.output.resolve()
    for subdir in ("stems", "auxiliary-stems", "mixes"):
        (output / subdir).mkdir(parents=True, exist_ok=True)
    notes = make_score()
    bank = SampleBank(args.cache, ROOT / "Music" / "sample-tests")
    stems = {}
    for stem in TRACK_NAMES:
        print(f"Rendering {stem}: {TRACK_NAMES[stem]}", flush=True)
        stems[stem] = render_stem(notes, stem, bank)
    combinations = [(1,) + subset for size in range(4)
                    for subset in itertools.combinations((2, 3, 4), size)]
    auxiliary_bus = sum(stems[s] for s in AUXILIARY)
    instrument_bus = sum(stems[s] for s in STARTS)
    max_peak = max(float(np.max(np.abs(sum(stems[s] for s in combo) + auxiliary_bus)))
                   for combo in combinations)
    max_peak = max(max_peak, *(float(np.max(np.abs(a)))
                              for a in [*stems.values(), auxiliary_bus, instrument_bus]))
    master_gain = 10 ** (-1.5 / 20) / max_peak
    for stem in stems:
        stems[stem] *= master_gain
        folder = "stems" if stem in STARTS else "auxiliary-stems"
        write_wav(output / folder / f"{stem}_{TRACK_NAMES[stem]}.wav", stems[stem])
    auxiliary_bus = sum(stems[s] for s in AUXILIARY)
    write_wav(output / "auxiliary-mix.wav", auxiliary_bus)
    write_wav(output / "instruments-only.wav", sum(stems[s] for s in STARTS))
    for combo in combinations:
        name = "+".join(map(str, combo))
        write_wav(output / "mixes" / f"{name}.wav", sum(stems[s] for s in combo) + auxiliary_bus)
    write_midi(output / "score.mid", notes)
    manifest = {
        "title": "壁上乐舞 · 鹿鸣莲生（琵琶低频清理与木块恢复 v7）",
        "render_method": "Original symbolic score and real instrument samples; CC0 hand chimes/woodblocks/gong; synthesized drum/shaker/metal accents",
        "timbre_status": "Piano: 40 lossless samples / two dynamics; guzheng: two roots from public MP3 preview; sheng/pipa: limited research/scale slices",
        "sources": bank.sources,
        "bpm": BPM, "sample_rate": SR, "duration_seconds": DURATION,
        "key": "D major / D gong pentatonic theme", "master_gain": master_gain,
        "section_boundaries": [*STARTS.values(), DURATION],
        "time_signature": [4, 4],
        "bar_grid_seconds": [round(i * 4 * BEAT, 6) for i in range(26)],
        "silence_windows": [],
        "attack_rest_windows": ATTACK_RESTS,
        "melody_method": "Explicit thematic development in score; MusicVAE raw trial retained separately, not adopted in this version.",
        "arrangement": {"motif": "D-E-A call followed by a descending pentatonic answer, retained from v4",
                        "reference_method": "Dunhuang instrument imagery and modern dance-score arrangement; no historical reconstruction or transcription claim",
                        "focus_sections": [{"stem": 2, "instrument": "guzheng", "start": 12, "end": 26.4},
                                           {"stem": 3, "instrument": "sheng", "start": 26.4, "end": 40.8},
                                           {"stem": 4, "instrument": "pipa", "start": 40.8, "end": 60}],
                        "showcase_windows": [{"stem": 2, "start": 14.4, "end": 16.8},
                                             {"stem": 3, "start": 29.4, "end": 33.6},
                                             {"stem": 4, "start": 45.6, "end": 49.2}],
                        "continuity_checks": [{"stem": 1, "before": [0, 12], "after": [12, 26.4], "max_drop_db": 6},
                                              {"stem": 1, "before": [12, 26.4], "after": [26.4, 40.8], "max_drop_db": 6},
                                              {"stem": 1, "before": [26.4, 40.8], "after": [40.8, 60], "max_drop_db": 6},
                                              {"stem": 2, "before": [12, 26.4], "after": [26.4, 40.8], "max_drop_db": 4.5},
                                              {"stem": 2, "before": [26.4, 40.8], "after": [40.8, 60], "max_drop_db": 3},
                                              {"stem": 3, "before": [26.4, 40.8], "after": [40.8, 60], "max_drop_db": 3}],
                        "pipa_processing": "Pitch-relative sub-fundamental cleanup; rapid repeated-note tremolo removed, ordinary motif/plucks preserved.",
                        "limitations": "Limited real sample roots; no professional guzheng bend or pipa tremolo sample library."},
        "beat_grid_seconds": [round(i * BEAT, 6) for i in range(100)],
        "transitions": [{"time": STARTS[2], "type": "high_metal_accent"},
                        {"time": STARTS[3], "type": "breath_then_low_piano_chord"},
                        {"time": STARTS[4], "type": "build_then_bright_spread_piano_chord"}],
        "stems": [{"id": s, "name": NAMES[s], "active_from": STARTS[s],
                   "path": f"stems/{s}_{NAMES[s]}.wav"} for s in STARTS],
        "auxiliary_stems": [{"id": s, "name": name,
                             "active_from": min(n.start for n in notes if n.stem == s),
                             "path": f"auxiliary-stems/{s}_{name}.wav"} for s, name in AUXILIARY.items()],
        "buses": [{"stems": list(AUXILIARY), "path": "auxiliary-mix.wav"},
                  {"stems": list(STARTS), "path": "instruments-only.wav"}],
        "mixes": [{"stems": list(c), "auxiliary_stems": list(AUXILIARY),
                   "path": "mixes/" + "+".join(map(str, c)) + ".wav"}
                  for c in combinations],
        "notes": [asdict(note) for note in notes],
    }
    (output / "score.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n")
    print(f"Wrote four instrument stems, seven auxiliary stems, two buses, eight mixes and score: {output}")


if __name__ == "__main__":
    main()
