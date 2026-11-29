"""Render the score from real recordings; no synthesis substitutes or network access."""
from functools import lru_cache
import hashlib
import json
from pathlib import Path
import subprocess

import numpy as np

SR = 48000


def decode(path: Path, channels: int = 1) -> np.ndarray:
    result = subprocess.run(
        ["ffmpeg", "-v", "error", "-i", str(path), "-ar", str(SR),
         "-ac", str(channels), "-f", "f32le", "-"], capture_output=True, check=True)
    audio = np.frombuffer(result.stdout, dtype="<f4").copy()
    if channels == 2:
        audio = audio.reshape(-1, 2).mean(axis=1)
    if not len(audio) or not np.isfinite(audio).all():
        raise ValueError(f"Invalid sample: {path}")
    return audio


def transpose(audio, semitones, count):
    ratio = 2 ** (semitones / 12)
    positions = np.arange(count, dtype=np.float64) * ratio
    return np.interp(positions, np.arange(len(audio)), audio, left=0, right=0).astype(np.float32)


def remove_subnote_rumble(audio, root_midi):
    """Remove sub-fundamental contamination while retaining the pluck's harmonics."""
    fundamental = 440 * 2 ** ((root_midi - 69) / 12)
    frequency = np.fft.rfftfreq(len(audio), 1 / SR)
    transition = np.clip((frequency / fundamental - 0.55) / 0.30, 0, 1)
    response = np.sin(transition * np.pi / 2) ** 2
    return np.fft.irfft(np.fft.rfft(audio) * response, n=len(audio)).astype(np.float32)


def sustain_recording(audio, duration):
    """Match waveform phase at a stable loop seam before overlapping repeats."""
    count = round(duration * SR)
    crossfade = min(round(0.015 * SR), len(audio) // 8)
    first = min(round(0.025 * SR), len(audio) // 6)
    lo = max(first + crossfade * 3, len(audio) // 2)
    hi = len(audio) - crossfade
    reference = audio[first:first + crossfade].astype(np.float64)
    windows = np.lib.stride_tricks.sliding_window_view(audio[lo:hi + crossfade], crossfade)
    correlation = np.correlate(audio[lo:hi + crossfade], reference, mode="valid")
    energy = np.sqrt(np.sum(windows.astype(np.float64) ** 2, axis=1) * np.sum(reference ** 2))
    best = int(np.argmax(correlation / np.maximum(energy, 1e-12)))
    last = lo + best + crossfade
    segment = audio[first:last]
    step = len(segment) - crossfade
    weights = np.ones(len(segment), dtype=np.float32)
    weights[:crossfade] = np.linspace(0, 1, crossfade)
    weights[-crossfade:] = np.linspace(1, 0, crossfade)
    output = np.zeros(count + len(segment), dtype=np.float32)
    output[:first + crossfade] = audio[:first + crossfade]
    output[first:first + crossfade] *= np.linspace(1, 0, crossfade)
    for start in range(first, count, step):
        output[start:start + len(segment)] += segment * weights
    return output[:count]


class SampleBank:
    instruments = frozenset({"piano", "guzheng", "sheng", "pipa", "hand_chime", "woodblock", "gong"})

    def __init__(self, cache: Path, sample_tests: Path):
        self.piano = []
        piano_info = json.loads((cache / "piano" / "samples.json").read_text())
        for entry in piano_info["samples"]:
            path = cache / "piano" / entry["file"]
            if hashlib.sha256(path.read_bytes()).hexdigest() != entry["sha256"]:
                raise ValueError(f"Piano sample checksum mismatch: {path}")
            self.piano.append({**entry, "audio": decode(path, 2)[entry["offset"]:]})
        self.folk = {"sheng": [], "pipa": [], "guzheng": []}
        info = json.loads((sample_tests / "sources.json").read_text())
        for entry in info["samples"]:
            instrument = entry["name"].split("_")[0]
            path = sample_tests / entry["path"]
            if hashlib.sha256(path.read_bytes()).hexdigest() != entry["sha256"]:
                raise ValueError(f"Folk sample checksum mismatch: {path}")
            clip = decode(path)
            if instrument == "pipa":
                clip = remove_subnote_rumble(clip, entry["root_midi"])
            self.folk[instrument].append((entry["root_midi"], clip))
        auxiliary = sample_tests.parent / "auxiliary-samples"
        auxiliary_info = json.loads((auxiliary / "sources.json").read_text())
        self.auxiliary = {}
        for entry in auxiliary_info["samples"]:
            path = auxiliary / entry["file"]
            if hashlib.sha256(path.read_bytes()).hexdigest() != entry["sha256"]:
                raise ValueError(f"Auxiliary sample checksum mismatch: {path}")
            clip = decode(path, 2)
            active = np.flatnonzero(np.abs(clip) > np.max(np.abs(clip)) * 0.015)
            if not len(active):
                raise ValueError(f"Empty auxiliary recording: {path}")
            clip = clip[max(0, int(active[0]) - 48):].copy()
            clip -= clip.mean()
            clip *= 0.65 / np.max(np.abs(clip))
            self.auxiliary.setdefault(entry["instrument"], []).append((entry["root_midi"], clip))
        # The CC0 source contains two isolated plucks, not a polyphonic phrase.
        source = cache / "guzheng-cc0-hq.mp3"
        audio = decode(source)
        for root, start, end, tune in [(57, 0.0, 5.4, 8.7), (48, 7.35, 12.4, 4.0)]:
            clip = audio[round(start * SR):round(end * SR)].copy()
            clip -= clip.mean()
            spectrum = np.fft.rfft(clip)
            freqs = np.fft.rfftfreq(len(clip), 1 / SR)
            spectrum *= np.clip((freqs - 35) / 25, 0, 1)
            clip = np.fft.irfft(spectrum, n=len(clip)).astype(np.float32)
            active = np.flatnonzero(np.abs(clip) > np.max(np.abs(clip)) * 0.015)
            if not len(active):
                raise ValueError("Guzheng source has no pluck")
            clip = clip[max(0, int(active[0]) - 48):]
            clip *= 0.75 / np.max(np.abs(clip))
            self.folk["guzheng"].append((root - tune / 100, clip))
        self.sources = [
            {**{k: v for k, v in piano_info.items() if k != "samples"},
             "instrument": "piano", "sample_count": len(self.piano),
             "changes": "Selected velocity layers 6/10, applied SFZ onset offsets and retuning; resampled and enveloped per note."},
            {"instrument": "guzheng", "author": "nanliu_music", "license": "CC0-1.0",
             "source": "https://freesound.org/people/nanliu_music/sounds/847157/",
             "download": "https://cdn.freesound.org/previews/847/847157_18537710-hq.mp3",
             "sha256": hashlib.sha256(source.read_bytes()).hexdigest(),
             "changes": "Cropped two isolated plucks (A3/C3), removed low rumble, adjusted tuning and gain, then transposed.",
             "limitations": "Public lossy preview; original WAV requires account download. Only two roots and one dynamic."},
            *[{**source, "changes": source["changes"] +
               (" Production rendering also removes content below 0.55 of the root frequency, with a smooth transition ending at 0.85; the fundamental and upper harmonics remain."
                if source["instrument"] == "pipa" else "")} for source in info["sources"]],
            {k: v for k, v in auxiliary_info.items() if k != "samples"},
        ]

    @lru_cache(maxsize=1024)
    def voice(self, instrument, pitch, duration, loud):
        release = {"piano": 0.32, "guzheng": 0.40, "sheng": 0.24,
                   "hand_chime": 0.55, "gong": 0.8}.get(instrument, 0.16)
        if instrument == "piano":
            layer = 10 if loud else 6
            entry = min((e for e in self.piano if e["layer"] == layer),
                        key=lambda e: abs(e["root"] - pitch))
            count = round((duration + release) * SR)
            signal = transpose(entry["audio"], pitch - entry["root"] + entry["tune"] / 100, count)
            signal *= 4.0
        else:
            root, audio = min(self.folk[instrument], key=lambda pair: abs(pair[0] - pitch))
            shifted = transpose(audio, pitch - root, round(len(audio) / 2 ** ((pitch - root) / 12)))
            if instrument == "sheng":
                signal = sustain_recording(shifted, duration + release) * 1.1
                phase = np.linspace(0, np.pi, len(signal))
                signal *= 0.72 + 0.28 * np.sin(phase) ** 2
            else:
                count = round((duration + release) * SR)
                signal = np.zeros(count, dtype=np.float32)
                signal[:min(count, len(shifted))] = shifted[:count]
                signal *= 2.0 if instrument == "guzheng" else 1.8
        start = round(duration * SR)
        if start < len(signal):
            signal[start:] *= np.linspace(1, 0, len(signal) - start)
        attack = min(round((0.060 if instrument == "sheng" else 0.002) * SR), len(signal))
        signal[:attack] *= np.linspace(0, 1, attack)
        return signal

    def render(self, note):
        if note.instrument in self.auxiliary:
            entries = self.auxiliary[note.instrument]
            if note.instrument == "woodblock":
                root, audio = entries[round(note.start * 10) % len(entries)]
            else:
                root, audio = min(entries, key=lambda pair: abs(pair[0] - note.pitch))
            release = 0.8 if note.instrument == "gong" else 0.4
            count = round((note.duration + release) * SR)
            signal = transpose(audio, note.pitch - root if note.instrument == "hand_chime" else 0, count)
            tail = min(round(release * SR), len(signal))
            signal[-tail:] *= np.linspace(1, 0, tail)
            signal[:48] *= np.linspace(0, 1, min(48, len(signal)))
            return signal * note.gain
        return self.voice(note.instrument, note.pitch, note.duration,
                          note.gain >= 0.10) * note.gain
