"""Signal continuity and negative export checks; run after rendering piano-v7."""
import contextlib
import copy
import io
import json
from pathlib import Path
import tempfile
import unittest

import numpy as np

from compose import ROOT, write_wav
from sample_bank import remove_subnote_rumble, sustain_recording
from verify import read_wav, verify


class SustainedRecordingTests(unittest.TestCase):
    def test_pipa_cleanup_removes_low_rumble_and_retains_musical_harmonics(self):
        t = np.arange(48000) / 48000
        fundamental = 440 * 2 ** ((76 - 69) / 12)
        music = .4 * np.sin(2 * np.pi * fundamental * t) + .2 * np.sin(4 * np.pi * fundamental * t)
        rumble = .25 * np.sin(2 * np.pi * 125 * t)
        cleaned = remove_subnote_rumble((music + rumble).astype(np.float32), 76)
        def amplitude(signal, frequency):
            return abs(np.sum(signal * np.exp(-2j * np.pi * frequency * t))) * 2 / len(t)
        self.assertLess(amplitude(cleaned, 125), .25 * 10 ** (-35 / 20))
        self.assertAlmostEqual(amplitude(cleaned, fundamental), .4, delta=.01)
        self.assertAlmostEqual(amplitude(cleaned, fundamental * 2), .2, delta=.01)

    def test_loop_preserves_attack_and_has_no_click_or_repeated_dropouts(self):
        sr = 48000
        capture = (0.6 * np.sin(2 * np.pi * 293.6648 * np.arange(round(sr * .21)) / sr)).astype(np.float32)
        with np.errstate(all="raise"):
            rendered = sustain_recording(capture, 2.0)
        self.assertEqual(len(rendered), 96000)
        np.testing.assert_array_equal(rendered[:1000], capture[:1000])
        self.assertTrue(np.isfinite(rendered).all())
        self.assertLess(float(np.max(np.abs(np.diff(rendered)))), .04)
        rms = [float(np.sqrt(np.mean(rendered[i:i + 4800] ** 2)))
               for i in range(4800, 86400, 4800)]
        self.assertLess(max(rms) / min(rms), 1.1)


class ExportRejectionTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.source = ROOT / "Music" / "piano-v7"
        if not (cls.source / "score.json").exists():
            raise unittest.SkipTest("Render Music/piano-v7 before integration checks")
        cls.score = json.loads((cls.source / "score.json").read_text())

    def make_fixture(self, root, score, attenuate=None, from_time=0):
        (root / "stems").mkdir()
        (root / "mixes").symlink_to(self.source / "mixes", target_is_directory=True)
        (root / "auxiliary-stems").symlink_to(self.source / "auxiliary-stems", target_is_directory=True)
        for name in ("auxiliary-mix.wav", "instruments-only.wav"):
            (root / name).symlink_to(self.source / name)
        for source in (self.source / "stems").glob("*.wav"):
            target = root / "stems" / source.name
            if attenuate and source.name.startswith(f"{attenuate}_"):
                pcm, _ = read_wav(source)
                signal = pcm.astype(np.float32) / 8388607
                signal[round(from_time * 48000):] *= 0.01
                write_wav(target, signal)
            else:
                target.symlink_to(source)
        (root / "score.json").write_text(json.dumps(score))

    def test_old_boundaries_are_rejected(self):
        score = copy.deepcopy(self.score)
        score["section_boundaries"] = [0, 12, 26, 40, 60]
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            self.make_fixture(root, score)
            with self.assertRaisesRegex(AssertionError, "corrected section boundaries"):
                verify(root)

    def test_new_attack_during_breath_is_rejected(self):
        score = copy.deepcopy(self.score)
        score["notes"].append({"stem": 1, "instrument": "piano", "start": 40.7,
                               "duration": .05, "pitch": 96, "gain": .01,
                               "pan": 0, "role": "ornament"})
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            self.make_fixture(root, score)
            with self.assertRaisesRegex(AssertionError, "No new attacks during breath"):
                verify(root)

    def test_early_sheng_metadata_is_rejected(self):
        score = copy.deepcopy(self.score)
        score["stems"][2]["active_from"] = 26
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            self.make_fixture(root, score)
            with self.assertRaisesRegex(AssertionError, "corrected entry metadata"):
                verify(root)

    def test_buried_focus_instrument_is_rejected_before_mix_reconstruction(self):
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            self.make_fixture(root, self.score, attenuate=2)
            with self.assertRaisesRegex(AssertionError, "showcase is within 3 dB"):
                with contextlib.redirect_stdout(io.StringIO()):
                    verify(root)

    def test_piano_with_auxiliary_note_is_rejected(self):
        score = copy.deepcopy(self.score)
        note = next(n for n in score["notes"] if n["instrument"] == "hand_chime")
        note["stem"] = 1
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            self.make_fixture(root, score)
            with self.assertRaisesRegex(AssertionError, "Piano stem contains piano only"):
                verify(root)

    def test_missing_woodblock_in_final_chapter_is_rejected(self):
        score = copy.deepcopy(self.score)
        score["notes"] = [n for n in score["notes"] if not
                          (n["instrument"] == "woodblock" and n["start"] >= 40.8)]
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            self.make_fixture(root, score)
            with self.assertRaisesRegex(AssertionError, "Woodblock rhythm retained"):
                verify(root)

    def test_earlier_instrument_suppressed_after_unlock_is_rejected(self):
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            self.make_fixture(root, self.score, attenuate=2, from_time=26.4)
            with self.assertRaisesRegex(AssertionError, "earlier instrument remains present"):
                verify(root)

    def test_rapid_pipa_retrigger_is_rejected(self):
        score = copy.deepcopy(self.score)
        original = next(n for n in score["notes"] if n["instrument"] == "pipa" and n["role"] == "feature")
        note = copy.deepcopy(original)
        original["duration"] = .08
        note["start"] += .1
        note["duration"] = .04
        score["notes"].append(note)
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            self.make_fixture(root, score)
            with self.assertRaisesRegex(AssertionError, "rapid same-note retriggers"):
                verify(root)


if __name__ == "__main__":
    unittest.main()
