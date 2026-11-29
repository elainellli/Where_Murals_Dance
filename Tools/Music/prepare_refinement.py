"""Render frozen MusicVAE trial and a piano-only reference without paid API calls."""
import json
from pathlib import Path

import numpy as np

from compose import BEAT, ROOT, SR, Note, render_stem, write_wav
from sample_bank import SampleBank


def main():
    output = ROOT / "Music" / "piano-v7" / "refinement"
    output.mkdir(parents=True, exist_ok=True)
    raw = json.loads((ROOT / "Music" / "ai-refinement" / "musicvae-raw.json").read_text())
    score = json.loads((ROOT / "Music" / "piano-v7" / "score.json").read_text())
    bank = SampleBank(Path.home() / ".cache" / "wall-dance-music", ROOT / "Music" / "sample-tests")
    notes = []
    for offset, sequence in [(0, raw["seed"]), (5.4, raw["variations"][0])]:
        for event in sequence["notes"]:
            # Protobuf JSON represents int64 step positions as decimal strings.
            first = int(event["quantizedStartStep"])
            last = int(event["quantizedEndStep"])
            if last <= first:
                raise ValueError("MusicVAE note must have a positive step duration")
            start = first * BEAT / 4
            duration = (last - first) * BEAT / 4
            notes.append(Note(1, "piano", offset + start, duration, event["pitch"], 0.14))
    trial = render_stem(notes, 1, bank)[:round(10.8 * SR)].copy()
    trial[-4800:] *= np.linspace(1, 0, 4800)[:, None]
    trial *= 10 ** (-3 / 20) / np.max(np.abs(trial))
    write_wav(output / "musicvae-seed-then-raw.wav", trial)

    # Exclude percussion too: the external reference represents the piano only.
    piano = [Note(**n) for n in score["notes"] if n["instrument"] == "piano"]
    reference = render_stem(piano, 1, bank)
    reference *= 10 ** (-3 / 20) / np.max(np.abs(reference))
    write_wav(output / "piano-only-reference.wav", reference)
    tags = (
        "Instrumental solo acoustic piano, 100 BPM, D major pentatonic, ethereal elegant "
        "Dunhuang oriental fantasy, flowing connected phrases, develop the reference motif "
        "with graceful question-and-answer variations and passing notes. Continuous musical "
        "arc: mysterious opening, playful at 12s, solemn at 26.4s, luminous majestic climax at "
        "40.8s. 4/4 meter, every chapter begins on a bar downbeat. Preserve the pulse and "
        "theme; gentle breaths with ringing tails, no abrupt cuts."
    )
    payload = {
        "cover_clip_id": "__REPLACE_WITH_ACTUAL_UPLOAD_SONG_ID__",
        "model": "chirp-v6", "title": "壁上乐舞·钢琴主题改编试验",
        "tags": tags, "lyrics": "[Instrumental]",
        "negative_tags": "vocals, singing, choir, spoken word, guzheng, sheng, pipa, pan flute, harp, drums, distortion, noise, abrupt cuts",
        "style_weight": 0.55, "weirdness_constraint": 0.25, "audio_weight": 0.6,
        "duration": 60, "is_max_mode": False, "aug_creativity": 0,
    }
    (output / "puyue-cover-template.json").write_text(
        json.dumps(payload, ensure_ascii=False, indent=2) + "\n")
    print("Saved 10.8-second AI A/B, 60-second piano-only reference, and unsubmitted Cover template.")


if __name__ == "__main__":
    main()
