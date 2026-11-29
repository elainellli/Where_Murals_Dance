"""Offline audition of selected, documented real Sheng/Pipa recordings."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import wave

import numpy as np


SR = 48000
ROOT = Path(__file__).resolve().parents[2]


def decode(path):
    process = subprocess.run(
        ["ffmpeg", "-v", "error", "-i", str(path), "-ar", str(SR),
         "-ac", "1", "-f", "f32le", "-"], check=True, capture_output=True)
    return np.frombuffer(process.stdout, dtype="<f4").copy()


def write(path, audio):
    if not np.isfinite(audio).all() or np.max(np.abs(audio)) >= 1:
        raise ValueError(f"Invalid output audio: {path}")
    with wave.open(str(path), "wb") as target:
        target.setnchannels(1)
        target.setsampwidth(2)
        target.setframerate(SR)
        target.writeframes(np.rint(audio * 32767).astype("<i2").tobytes())


def clean_sample(audio, highpass):
    # Remove DC/low-frequency recording contamination without model denoising.
    audio = audio.astype(np.float64) - np.mean(audio)
    spectrum = np.fft.rfft(audio)
    frequency = np.fft.rfftfreq(len(audio), 1 / SR)
    spectrum *= np.clip((frequency - highpass * 0.5) / (highpass * 0.5), 0, 1)
    audio = np.fft.irfft(spectrum, n=len(audio)).copy()
    fade = min(round(0.008 * SR), len(audio) // 10)
    audio[:fade] *= np.linspace(0, 1, fade)
    audio[-fade:] *= np.linspace(1, 0, fade)
    peak = np.max(np.abs(audio))
    if peak < 1e-6:
        raise ValueError("Empty source sample")
    return (audio / peak * 0.65).astype(np.float32)


def pitch_shift(sample, semitones):
    ratio = 2 ** (semitones / 12)
    positions = np.arange(0, len(sample) - 1, ratio)
    return np.interp(positions, np.arange(len(sample)), sample).astype(np.float32)


def sustain(sample, duration):
    count = round(duration * SR)
    crossfade = min(round(0.035 * SR), len(sample) // 4)
    step = len(sample) - crossfade
    output = np.zeros(count + len(sample), dtype=np.float32)
    weights = np.ones(len(sample), dtype=np.float32)
    weights[:crossfade] = np.linspace(0, 1, crossfade)
    weights[-crossfade:] = np.linspace(1, 0, crossfade)
    for start in range(0, count, step):
        output[start:start + len(sample)] += sample * weights
    output = output[:count]
    fade = min(round(0.06 * SR), count // 3)
    output[:fade] *= np.linspace(0, 1, fade)
    output[-fade:] *= np.linspace(1, 0, fade)
    return output


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache", type=Path,
                        default=Path.home() / ".cache" / "wall-dance-music")
    parser.add_argument("--output", type=Path, default=ROOT / "Music" / "sample-tests")
    args = parser.parse_args()
    out = args.output.resolve()
    (out / "samples").mkdir(parents=True, exist_ok=True)
    sheng = decode(args.cache / "sheng-scale.ogg")
    definitions = [
        ("sheng_G3", sheng, 1.74, 2.04, 55),
        ("sheng_C4", sheng, 3.88, 4.11, 60),
        ("sheng_D4", sheng, 4.75, 4.96, 62),
        ("sheng_E4", sheng, 5.56, 5.78, 64),
        ("sheng_Fsharp4", sheng, 6.54, 6.68, 66),
        ("sheng_G4", sheng, 6.88, 7.08, 67),
        ("sheng_A4", sheng, 7.76, 7.98, 69),
        ("pipa_E4", decode(args.cache / "pipa-string3.wav"), 1.8642, 2.1142, 64),
        ("pipa_E5", decode(args.cache / "pipa-string1.wav"), 1.9093, 2.1793, 76),
    ]
    samples, records = {}, []
    for name, audio, start, end, pitch in definitions:
        clip = clean_sample(audio[round(start * SR):round(end * SR)],
                            100 if name.startswith("sheng") else 140)
        path = out / "samples" / f"{name}.wav"
        write(path, clip)
        samples[name] = (clip, pitch)
        records.append({"name": name, "root_midi": pitch, "source_start": start,
                        "source_end": end, "path": f"samples/{name}.wav",
                        "sha256": hashlib.sha256(path.read_bytes()).hexdigest()})
    audition = np.zeros(SR * 9, dtype=np.float32)
    for i, name in enumerate(("sheng_D4", "sheng_Fsharp4", "sheng_A4")):
        clip = sustain(samples[name][0], 0.6)
        start = round(i * 0.9 * SR)
        audition[start:start + len(clip)] += clip * 0.6
    for start, pitches in [(3.0, [62, 66, 69]), (5.7, [60, 64, 67])]:
        for pitch in pitches:
            name = min((n for n in samples if n.startswith("sheng")),
                       key=lambda n: abs(samples[n][1] - pitch))
            clip, root = samples[name]
            voice = sustain(pitch_shift(clip, pitch - root), 2.1)
            index = round(start * SR)
            audition[index:index + len(voice)] += voice * 0.25
    write(out / "sheng-real-sample-test.wav", audition)
    audition = np.zeros(SR * 9, dtype=np.float32)
    for i, pitch in enumerate([62, 64, 69, 66, 64, 62, 71, 74, 76, 78, 81, 78, 76, 74]):
        name = min((n for n in samples if n.startswith("pipa")),
                   key=lambda n: abs(samples[n][1] - pitch))
        clip, root = samples[name]
        shifted = pitch_shift(clip, pitch - root)
        index = round(i * 0.6 * SR)
        audition[index:index + len(shifted)] += shifted * 0.8
    write(out / "pipa-real-sample-test.wav", audition)
    manifest = {
        "status": "Source-feasibility auditions only, not production-ready instrument banks",
        "samples": records,
        "sources": [
            {"instrument": "sheng", "author": "S099001", "license": "CC0-1.0",
             "url": "https://commons.wikimedia.org/wiki/File:Soprano_Sheng_Chromatic_Scale.ogg",
             "changes": "Selected stable scale segments, removed DC/low rumble, faded and gain-scaled; crossfaded repeats in audition.",
             "limitations": "Short, mono, lossy recording; root pitches inferred from scale order and harmonic spectra; no velocity layers or natural sustained samples."},
            {"instrument": "pipa", "author": "Yuancheng Wang et al. / PipaSet",
             "license": "CC-BY-4.0", "url": "https://doi.org/10.5281/zenodo.6760047",
             "changes": "Cropped annotated E4/E5 events from per-string source audio; removed DC/low rumble, faded, gain-scaled and transposed.",
             "limitations": "Selected processed per-string research audio, not a finished multi-mic/velocity instrument bank. Two root pitches; short decay."},
        ],
        "archive_receipt": "Only first ~30 MB of 692875457-byte RAR downloaded; selected entries read successfully with libarchive. Full-archive MD5 not verified. No full-archive integrity claim.",
    }
    (out / "sources.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n")
    print(f"Wrote {len(records)} real-recording slices and two nine-second auditions: {out}")


if __name__ == "__main__":
    main()
