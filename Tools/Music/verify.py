"""Verify exported music independently of the synthesis implementation."""
import argparse
import itertools
import json
from pathlib import Path
import wave

import numpy as np


def read_wav(path):
    with wave.open(str(path), "rb") as source:
        metadata = (source.getframerate(), source.getnframes(), source.getnchannels(),
                    source.getsampwidth())
        raw = np.frombuffer(source.readframes(source.getnframes()), dtype=np.uint8).reshape(-1, 3)
    values = (raw[:, 0].astype(np.int32) | raw[:, 1].astype(np.int32) << 8 |
              raw[:, 2].astype(np.int32) << 16)
    values = (values ^ 0x800000) - 0x800000
    return values.reshape(-1, 2), metadata


def verify(root):
    score = json.loads((root / "score.json").read_text())
    checks = []

    def check(condition, message):
        if not condition:
            raise AssertionError(message)
        checks.append(message)

    check(score["section_boundaries"] == [0, 12, 26.4, 40.8, 60], "Exact corrected section boundaries")
    check(score["bpm"] == 100, "100 BPM score")
    check(score["time_signature"] == [4, 4], "4/4 time signature")
    check(np.allclose(score["bar_grid_seconds"], np.arange(26) * 2.4, rtol=0, atol=1e-9),
          "Continuous 2.4-second bar grid")
    check(all(abs(t / 2.4 - round(t / 2.4)) < 1e-9 for t in score["section_boundaries"]),
          "Every section boundary lands on a bar downbeat")
    check(np.allclose(np.diff(score["beat_grid_seconds"]), 0.6, rtol=0, atol=1e-9),
          "Continuous 0.6-second beat grid")
    notes = score["notes"]
    arrangement = score.get("arrangement")
    if arrangement:
        opening = [n["pitch"] for n in notes if n["stem"] == 1 and
                   n.get("role") == "melody" and 0.6 <= n["start"] < 5.4]
        check(opening == [74, 76, 81, 78, 76, 74, 71, 74, 76, 78],
              "Opening core motif preserved from v4")
        for instrument in ("piano", "guzheng", "sheng", "pipa"):
            events = [n for n in notes if n["instrument"] == instrument]
            check(len({(n["start"], n["pitch"]) for n in events}) == len(events),
                  f"{instrument}: no duplicate key attacks")
            for pitch in {n["pitch"] for n in events}:
                keys = sorted((n for n in events if n["pitch"] == pitch), key=lambda n: n["start"])
                check(all(a["start"] + a["duration"] <= b["start"] + 1e-6
                          for a, b in zip(keys, keys[1:])),
                      f"{instrument} key {pitch}: no overlapping MIDI gates")
        for entry in arrangement["focus_sections"]:
            feature = [n for n in notes if n["stem"] == entry["stem"] and
                       entry["start"] <= n["start"] < entry["end"] and n.get("role") == "feature"]
            check(len(feature) >= 10 and len({n["pitch"] for n in feature}) >= 5,
                  f"{entry['instrument']}: a varied foreground phrase in its own chapter")
    check({n["instrument"] for n in notes if n["stem"] == 1} == {"piano"},
          "Piano stem contains piano only, with no auxiliary instruments")
    check(sum(n["instrument"] == "piano" for n in notes if n["stem"] == 1) > 100,
          "Piano carries the base melody and harmony")
    piano_keys = [(n["start"], n["pitch"]) for n in notes if n["instrument"] == "piano"]
    check(len(piano_keys) == len(set(piano_keys)), "No duplicated piano key attacks")
    for left, right in score.get("attack_rest_windows", []):
        check(not any(left <= n["start"] < right for n in notes),
              f"No new attacks during breath {left}–{right}")
    check(all(n["duration"] > 0 and n["start"] + n["duration"] <= 60 for n in notes),
          "All symbolic notes have positive duration and end within 60 seconds")
    if score.get("attack_rest_windows"):
        for pitch in {n["pitch"] for n in notes if n["instrument"] == "piano"}:
            keys = sorted((n for n in notes if n["instrument"] == "piano" and n["pitch"] == pitch),
                          key=lambda n: n["start"])
            check(all(a["start"] + a["duration"] <= b["start"] for a, b in zip(keys, keys[1:])),
                  f"Piano key {pitch}: no overlapping MIDI gates")
    for stem, instrument in [(2, "guzheng"), (3, "sheng"), (4, "pipa")]:
        check({n["instrument"] for n in notes if n["stem"] == stem} == {instrument},
              f"Stem {stem} contains only its own instrument in the symbolic score")
    pipa = [n for n in notes if n["instrument"] == "pipa"]
    for pitch in {n["pitch"] for n in pipa}:
        events = sorted((n for n in pipa if n["pitch"] == pitch), key=lambda n: n["start"])
        check(all(b["start"] - a["start"] >= 0.2 - 1e-6 for a, b in zip(events, events[1:])),
              f"Pipa key {pitch}: no rapid same-note retriggers")
    expected_auxiliary = {5: "hand_chime", 6: "woodblock", 7: "gong", 8: "drum",
                          9: "shaker", 10: "fangxiang", 11: "qing"}
    check({e["id"]: e["name"] for e in score["auxiliary_stems"]} == expected_auxiliary,
          "All seven auxiliary instruments have separate stems")
    for stem, instrument in expected_auxiliary.items():
        check({n["instrument"] for n in notes if n["stem"] == stem} == {instrument},
              f"Auxiliary stem {stem} contains {instrument} only")
    check(any(n["instrument"] == "woodblock" and n["start"] >= 40.8 for n in notes),
          "Woodblock rhythm retained in the pipa chapter")
    check(any(n["start"] == 12 and n["instrument"] == "fangxiang" for n in notes),
          "High transition accent at 12 seconds")
    check(any(n["start"] == 26.4 and n["instrument"] == "piano" and n["pitch"] < 48 for n in notes),
          "Low chord transition at 26.4 seconds")
    check(max(n["pitch"] for n in notes if n["start"] == 40.8 and n["instrument"] == "piano") -
          min(n["pitch"] for n in notes if n["start"] == 40.8 and n["instrument"] == "piano") >= 36,
          "Spread chord transition at 40.8 seconds")
    check([t["time"] for t in score["transitions"]] == [12, 26.4, 40.8],
          "Transition metadata matches corrected chapter entries")
    stems, results = {}, []
    for entry in score["stems"] + score["auxiliary_stems"]:
        expected_onset = ({1: 0, 2: 12, 3: 26.4, 4: 40.8}[entry["id"]]
                          if entry["id"] <= 4 else min(n["start"] for n in notes if n["stem"] == entry["id"]))
        check(entry["active_from"] == expected_onset, f"Stem {entry['id']}: corrected entry metadata")
        check(all(n["start"] >= expected_onset for n in notes if n["stem"] == entry["id"]),
              f"Stem {entry['id']}: no symbolic attacks before entry")
        path = root / entry["path"]
        audio, meta = read_wav(path)
        check(meta == (48000, 2880000, 2, 3), f"{path.name}: 60-second 48 kHz stereo PCM24")
        onset = round(entry["active_from"] * 48000)
        check(not np.any(audio[:onset]), f"{path.name}: exact silence before entry")
        check(np.max(np.abs(audio[onset:onset + 4800])) > 100,
              f"{path.name}: audible entry within 100 ms")
        for left, right in score["silence_windows"]:
            check(not np.any(audio[round(left * 48000):round(right * 48000)]),
                  f"{path.name}: shared silence {left}–{right}")
        if entry["id"] == 1:
            for left, right in score.get("attack_rest_windows", []):
                check(np.any(audio[round(left * 48000):round(right * 48000)]),
                      f"{path.name}: natural tail survives breath {left}–{right}")
        check(np.max(np.abs(audio[-1])) <= 1, f"{path.name}: zero ending")
        stems[entry["id"]] = audio
    check(np.max(np.abs(stems[6][round(40.8 * 48000):])) > 100,
          "Woodblock waveform remains audible in the pipa chapter")
    focus_measurements = []
    if arrangement:
        for entry in arrangement["showcase_windows"]:
            lo, hi = round(entry["start"] * 48000), round(entry["end"] * 48000)
            energy = {s: float(np.sqrt(np.mean((audio[lo:hi] / 8388607) ** 2)))
                      for s, audio in stems.items()}
            feature = energy[entry["stem"]]
            piano_ratio = 20 * np.log10(feature / max(energy[1], 1e-12))
            check(piano_ratio >= -3,
                  f"Stem {entry['stem']}: showcase is within 3 dB of piano base or stronger")
            other = max(energy[s] for s in (2, 3, 4) if s != entry["stem"])
            check(feature >= other * 10 ** (-3 / 20),
                  f"Stem {entry['stem']}: showcase retains presence alongside prior instruments")
            focus_measurements.append({**entry, "relative_to_piano_base_db": round(float(piano_ratio), 3),
                                       "relative_to_strongest_other_optional_db":
                                           round(float(20 * np.log10(feature / other)), 3) if other > 0 else None})
    continuity_measurements = []
    for entry in score["arrangement"]["continuity_checks"]:
        audio = stems[entry["stem"]] / 8388607
        def rms(window):
            lo, hi = (round(t * 48000) for t in window)
            return float(np.sqrt(np.mean(audio[lo:hi] ** 2)))
        before, after = rms(entry["before"]), rms(entry["after"])
        change = 20 * np.log10(max(after, 1e-12) / max(before, 1e-12))
        check(change >= -entry["max_drop_db"],
              f"Stem {entry['stem']}: earlier instrument remains present in section {entry['after']}")
        continuity_measurements.append({**entry, "change_db": round(float(change), 3)})
    for entry in score["buses"]:
        audio, meta = read_wav(root / entry["path"])
        check(meta == (48000, 2880000, 2, 3), f"{entry['path']}: aligned 60-second bus")
        reconstruction = sum(stems[s].astype(np.int64) for s in entry["stems"])
        check(np.max(np.abs(reconstruction - audio)) <= len(entry["stems"]),
              f"{entry['path']}: exact isolated bus reconstruction")
        check(np.max(np.abs(audio)) < 8388607, f"{entry['path']}: no sample clipping")
    expected = {(1,) + subset for size in range(4)
                for subset in itertools.combinations((2, 3, 4), size)}
    check({tuple(m["stems"]) for m in score["mixes"]} == expected, "All eight independent-unlock combinations")
    for entry in score["mixes"]:
        path = root / entry["path"]
        audio, meta = read_wav(path)
        check(meta == (48000, 2880000, 2, 3), f"{path.name}: exact output format and duration")
        check(entry["auxiliary_stems"] == list(expected_auxiliary),
              f"{path.name}: common auxiliaries included independently of unlocks")
        members = entry["stems"] + entry["auxiliary_stems"]
        reconstruction = sum(stems[s].astype(np.int64) for s in members)
        error = int(np.max(np.abs(reconstruction - audio)))
        check(error <= len(members), f"{path.name}: linear stem sum within PCM rounding")
        peak = float(np.max(np.abs(audio))) / 8388607
        check(0 < peak < 0.999, f"{path.name}: nonempty, no sample clipping")
        for transition in (12, 26.4, 40.8):
            first = round(transition * 48000)
            segment = audio[first:first + 4800]
            check(np.max(np.abs(segment)) > 1000, f"{path.name}: audible transition at {transition}s")
        results.append({"file": entry["path"], "peak_dbfs": round(20 * np.log10(peak), 3),
                        "rms_dbfs": round(20 * np.log10(np.sqrt(np.mean((audio / 8388607) ** 2))), 3),
                        "reconstruction_error_pcm_units": error})
    report = {"passed": len(checks), "checks": checks, "mix_measurements": results,
              "focus_measurements": focus_measurements,
              "continuity_measurements": continuity_measurements,
              "limits": ["Checks timing and technical mix integrity, not perceptual timbre authenticity or artistic quality.",
                         "100 BPM verified from symbolic score/grid; no claim of audio beat-tracker measurement.",
                         "No true-peak/loudness-compliance claim from sample peak checks.",
                         "Showcase RMS ratios quantify balance only; timbre recognition and artistic prominence require listening."]}
    (root / "verification.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n")
    print(f"PASS: {len(checks)} checks; four pure instrument stems, seven auxiliary stems and eight mixes.")
    for row in results:
        print(row)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    args = parser.parse_args()
    verify(args.directory.resolve())
