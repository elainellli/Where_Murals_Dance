"""Replace only v4's pipa, preserving the other rendered stems exactly."""
from dataclasses import asdict
import itertools
import json
from pathlib import Path
import shutil
import subprocess
import zipfile

import numpy as np

from compose import BEAT, ROOT, SR, Note, render_stem, write_midi, write_wav
from sample_bank import SampleBank, decode, remove_subnote_rumble


def pipa_score():
    # Broad pentatonic arches: rising open fifths, suspended arrivals, then descent.
    # Quarter/eighth-note arrivals retain the game pulse under sustained rolls.
    bars = [
        [(0,62),(.5,69),(1,74),(2,81)],
        [(0,79),(2,74),(3,71),(3.5,69)],
        [(0,71),(.5,74),(1,78),(2,81)],
        [(0,76),(2,74),(3,69),(3.5,74)],
        [(0,67),(.5,74),(1,79),(2,81)],
        [(0,69),(.5,76),(1,81),(3,78)],
        [(0,81),(2.5,78),(3,76),(3.5,74)],
        [(0,78),(.5,76),(1,74)],
    ]
    notes = []
    for bar, events in enumerate(bars):
        for i, (beat, pitch) in enumerate(events):
            following = events[i + 1][0] if i + 1 < len(events) else 4
            duration = (following - beat) * BEAT + .14
            gain = (.050 if beat == 0 else .047) * (1 + .025 * min(bar, 5))
            if following - beat <= .25:
                gain *= .90
            notes.append(Note(4, "pipa", round(40.8 + (bar * 4 + beat) * BEAT, 6),
                              round(duration, 6), pitch, gain, .30, "arpeggio_theme"))
    # Let the figure hover on an arrival rather than immediately running onward.
    rolls = {55.2: 1.06, 58.2: 1.06}
    for note in list(notes):
        if note.role != "arpeggio_theme" or note.start not in rolls:
            continue
        length = rolls[note.start]
        note.duration = length + .14
        note.role = "real_tremolo"
    for i, note in enumerate(notes):
        if note.role == "arpeggio_theme":
            note.gain *= 1.03 if i % 2 == 0 else .97
            if note.start in (44.4, 56.7):
                note.role = "short_tremolo"
                note.duration = .42 if note.start == 44.4 else .24
    # Simultaneous pairs suggest shuangtan, not a repeated single note.
    for start, lower in [(42.0,74), (46.8,78), (51.6,74), (53.4,76)]:
        anchor = next(n for n in notes if n.start == start)
        anchor.role = "double_tan"
        anchor.gain *= .92
        notes.append(Note(4, "pipa", start, anchor.duration, lower, .027, .30, "double_tan"))
    # Sao is rapid; gua spaces successive strings further apart, like an arpeggio.
    for start, pitches in [(40.8,(62,69,74,78)), (54.9,(57,64,69,76)),
                            (59.4,(62,69,74,78))]:
        for i,pitch in enumerate(pitches):
            onset = round(start+i*.012,6)
            existing = next((n for n in notes if n.start == onset and n.pitch == pitch),None)
            if existing:
                existing.role = "sao"
            else:
                notes.append(Note(4,"pipa",onset,.30,pitch,.022,.30,"sao"))
    for start,pitches in [(43.5,(55,62,71,79)), (48.6,(57,64,69,76)),
                           (57.6,(62,69,74,78))]:
        for i,pitch in enumerate(pitches):
            notes.append(Note(4,"pipa",round(start+i*.09,6),.40,pitch,
                              .024+i*.0015,.30,"gua"))
    for start, pitch in [(44.91,69), (56.91,78)]:
        notes.append(Note(4, "pipa", start, .085, pitch, .023, .30, "grace"))
    for pitch in {n.pitch for n in notes}:
        line = sorted((n for n in notes if n.pitch == pitch), key=lambda n:n.start)
        for i, note in enumerate(line):
            stop = min(note.start + note.duration, 59.95,
                       line[i+1].start if i+1 < len(line) else 60)
            note.duration = round(stop-note.start, 6)
    return notes


class ConnectedPipaBank(SampleBank):
    def __init__(self, *args):
        super().__init__(*args)
        self.roll_sources = sorted((ROOT / "Music/auxiliary-samples/Pipa_sample/Pipa Samples").glob(
            "*tremolo med velocity* a4 *.wav"))
        if len(self.roll_sources) != 3:
            raise ValueError("Expected the three Eamon A4 medium tremolo recordings")
        self.roll_cache = {}
        self.roll_usage = []

    def render(self, note):
        if note.role in ("real_tremolo", "short_tremolo"):
            source = self.roll_sources[len(self.roll_usage) % len(self.roll_sources)]
            key = (source, note.pitch)
            if key not in self.roll_cache:
                signal = decode(source)
                rms = np.sqrt(np.mean(signal[:len(signal)//960*960].reshape(-1,960)**2, axis=1))
                first = max(0, int(np.flatnonzero(rms > rms.max()*.15)[0])*960-240)
                signal = remove_subnote_rumble(signal[first:], 69)
                ratio = 2 ** ((note.pitch-69)/12)
                filters = [f"asetrate={SR*ratio:.6f}", f"aresample={SR}"]
                tempo = 1/ratio
                while tempo < .5:
                    filters.append("atempo=0.5")
                    tempo /= .5
                filters.append(f"atempo={tempo:.9f}")
                raw = subprocess.run(["ffmpeg", "-v", "error", "-f", "f32le", "-ar", str(SR),
                    "-ac", "1", "-i", "-", "-af", ",".join(filters), "-f", "f32le", "-"],
                    input=signal.astype("<f4").tobytes(), capture_output=True, check=True).stdout
                shifted = np.frombuffer(raw, dtype="<f4").copy()
                count = min(len(shifted), SR)
                level = np.sqrt(np.mean(shifted[:count]**2))
                if level < 1e-6:
                    raise ValueError(f"Empty tremolo sample: {source}")
                self.roll_cache[key] = shifted * (.16/level)
            signal = self.roll_cache[key][:round((note.duration+.24)*SR)].copy()
            if len(signal) < round(note.duration*SR):
                raise ValueError("Recorded tremolo is too short")
            signal *= .82 + .18 * np.sin(np.linspace(0, np.pi, len(signal)))**2
            attack = min(round(.045*SR), len(signal))
            signal[:attack] *= np.sin(np.linspace(0, np.pi/2, attack))**2
            release = min(round(.24*SR), len(signal))
            signal[-release:] *= np.cos(np.linspace(0, np.pi/2, release))**2
            self.roll_usage.append({"start":note.start, "pitch":note.pitch,
                "source":source.name, "root_midi":69, "shift_semitones":note.pitch-69})
            return signal * note.gain * 1.8
        signal = super().render(note)
        if note.instrument == "pipa":
            # Preserve the pluck while rounding its very first transient.
            count = min(round((.012 if note.role == "tremolo" else .009) * SR), len(signal))
            signal[:count] *= np.sin(np.linspace(0, np.pi/2, count)) ** 2
        return signal


def read_stereo(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path),
                          "-f", "f32le", "-ac", "2", "-ar", str(SR), "-"],
                         check=True, capture_output=True).stdout
    return np.frombuffer(raw, dtype="<f4").reshape(-1, 2).copy()


def preview(source, destination, start=None):
    command = ["ffmpeg", "-v", "error", "-y", "-i", str(source)]
    if start is not None:
        command += ["-ss", str(start)]
    subprocess.run(command + ["-codec:a", "libmp3lame", "-b:a", "256k", str(destination)],
                   check=True)


def main():
    source = ROOT / "Music/piano-v4"
    output = ROOT / "Music/piano-v4-apsara-shuangtan-saogua"
    for folder in ("stems", "mixes"):
        (output / folder).mkdir(parents=True, exist_ok=True)
    original = json.loads((source / "score.json").read_text())
    retained = [n for n in original["notes"] if n["stem"] != 4]
    pipa = pipa_score()
    notes = [Note(**n) for n in retained] + pipa
    bank = ConnectedPipaBank(Path.home() / ".cache/wall-dance-music", ROOT / "Music/sample-tests")
    audio = render_stem(pipa, 4, bank) * original["master_gain"]
    stems = {}
    for stem, filename in [(1,"1_piano_base.wav"),(2,"2_guzheng.wav"),(3,"3_sheng.wav")]:
        shutil.copy2(source / "stems" / filename, output / "stems" / filename)
        stems[stem] = read_stereo(output / "stems" / filename)
    # Keep v4's existing instruments at their exact levels; adjust only the new pipa.
    combos = [(1,) + subset for size in range(4)
              for subset in itertools.combinations((2,3,4), size)]
    scale = 1.0
    while max(float(np.max(np.abs(sum(stems[s] if s != 4 else audio * scale
                                      for s in combo)))) for combo in combos) >= .96:
        scale *= .95
        if scale < .1:
            raise ValueError("v4 mix has insufficient headroom for the replacement")
    stems[4] = audio * scale
    (output / "pipa-components").mkdir(exist_ok=True)
    for label, selected in (("4a_plucks", [n for n in pipa if n.role not in ("real_tremolo","short_tremolo")]),
                             ("4b_real_tremolo", [n for n in pipa if n.role in ("real_tremolo","short_tremolo")])):
        # Reset deterministic sample selection so this bus sums to the combined pipa.
        bank.roll_usage.clear()
        component = render_stem(selected, 4, bank) * original["master_gain"] * scale
        write_wav(output / "pipa-components" / f"{label}.wav", component)
    # Reflect the rendering-only level adjustment in the editable score as well.
    for note in pipa:
        note.gain *= scale
    write_wav(output / "stems/4_pipa.wav", stems[4])
    for combo in combos:
        name = "+".join(map(str, combo)) + ".wav"
        if 4 not in combo:
            shutil.copy2(source / "mixes" / name, output / "mixes" / name)
        else:
            write_wav(output / "mixes" / name, sum(stems[s] for s in combo))
    score = {**original, "title": "壁上乐舞 · 飞天悬光（双弹扫挂版）",
             "notes": [asdict(n) for n in sorted(notes, key=lambda n:(n.start,n.stem,n.pitch))],
             "pipa_revision": {"base":"piano-v4", "pipa_gain_scale":scale,
                               "method":"Two long and two short recorded tremolos; four simultaneous double plucks, three rapid sao and three slower gua gestures; earlier v4 instruments preserved",
                               "recordings":bank.roll_usage,
                               "tremolo_starts_seconds":[55.2,58.2]}}
    (output / "score.json").write_text(json.dumps(score, ensure_ascii=False, indent=2))
    write_midi(output / "score.mid", notes)
    write_midi(output / "pipa.mid", pipa)
    preview(output / "mixes/1+2+3+4.wav", output / "full-preview.mp3")
    preview(output / "mixes/1+2+3+4.wav", output / "apsara-preview.mp3", 40.8)
    preview(output / "stems/4_pipa.wav", output / "pipa-preview.mp3", 40.8)
    checks = {}
    for filename in ("1_piano_base.wav","2_guzheng.wav","3_sheng.wav"):
        checks[filename + "_identical"] = ((source/"stems"/filename).read_bytes()
                                           == (output/"stems"/filename).read_bytes())
    # Normalize optional role defaults before comparing events in different orders.
    checks["retained_score_identical"] = sorted(
        json.dumps(asdict(Note(**n)), sort_keys=True) for n in retained) == sorted(
        json.dumps(n, sort_keys=True) for n in score["notes"] if n["stem"] != 4)
    checks["pipa_silent_before_unlock"] = bool(np.all(stems[4][:round(40.8*SR)] == 0))
    checks["all_60_seconds_finite"] = all(a.shape == (60*SR,2) and np.isfinite(a).all() for a in stems.values())
    checks["note_bounds"] = all(40.8 <= n.start < n.start+n.duration <= 60 for n in pipa)
    previous = json.loads((ROOT / "Music/piano-v4-apsara-sacred/score.json").read_text())
    old_pipa = [n for n in previous["notes"] if n["stem"] == 4]
    checks["sacred_theme_onsets_retained"] = all(
        any(n.start == old["start"] and n.pitch == old["pitch"] for n in pipa)
        for old in old_pipa if old.get("role") != "cadence")
    checks["only_two_long_tremolos"] = sum(n.role == "real_tremolo" and n.duration >= 1 for n in pipa) == 2
    checks["two_short_tremolos"] = sum(n.role == "short_tremolo" for n in pipa) == 2
    checks["two_grace_notes"] = sum(n.role == "grace" for n in pipa) == 2
    checks["four_simultaneous_double_plucks"] = all(
        len([n for n in pipa if n.role == "double_tan" and n.start == t]) == 2
        for t in (42,46.8,51.6,53.4))
    checks["three_sao_and_three_gua"] = all(sum(n.role == role for n in pipa)==12 for role in ("sao","gua"))
    checks["pentatonic_theme_with_G_harmony"] = all(n.pitch % 12 in {2,4,6,7,9,11} for n in pipa)
    checks["warmer_upper_register"] = max(n.pitch for n in pipa) <= 81
    checks["theme_on_beat_grid"] = all(abs((n.start-40.8)/.3-round((n.start-40.8)/.3)) < 1e-6
        for n in pipa if n.role not in ("cadence","grace","sao","gua"))
    component_sum = sum(read_stereo(path) for path in sorted((output/"pipa-components").glob("*.wav")))
    checks["pipa_components_sum"] = bool(np.max(np.abs(component_sum-read_stereo(output/"stems/4_pipa.wav"))) < 5e-7)
    for pitch in {n.pitch for n in pipa}:
        line = sorted((n for n in pipa if n.pitch == pitch), key=lambda n:n.start)
        checks[f"pitch_{pitch}_no_overlap"] = all(a.start+a.duration <= b.start+1e-6 for a,b in zip(line,line[1:]))
    peaks = {"+".join(map(str,c)):float(np.max(np.abs(sum(stems[s] for s in c)))) for c in combos}
    checks["mixes_no_clip"] = max(peaks.values()) < 1
    report = {"checks":checks,"pipa_notes":len(pipa),"mix_sample_peaks":peaks}
    (output/"verification.json").write_text(json.dumps(report, indent=2))
    if not all(checks.values()):
        raise ValueError(report)
    shutil.copy2(ROOT / "Music/piano-v7/CREDITS.md", output / "CREDITS.md")
    with (output/"CREDITS.md").open("a") as credits:
        credits.write("\n## Eamon Pipa — recorded tremolo\nSource: https://www.pianobook.co.uk/packs/pipa/\n"
            "Author: Eamon; version 1.0 (2023-01-21). User-provided download.\n"
            "Pianobook EULA: https://www.pianobook.co.uk/terms-conditions/\n"
            "A4 medium samples: silence trim, sub-fundamental cleanup, duration-preserving pitch shift, gain and envelope.\n"
            "Original recordings are not redistributed in this export.\n")
    (output/"README.md").write_text("# 飞天悬光：双弹扫挂版\n\n60秒，100 BPM，4/4；节点12／26.4／40.8秒。\n"
        "仅替换琵琶；前三轨与v4文件逐字节相同。主轨仍含v4原有辅助打击乐。\n"
        "琵琶40.8秒加入：八小节升起／悬停／回落；开放四五度、五声主题与G和声回应，减少碎音，最高音A5。\n"
        "异音时值延续至下一音后140ms，同音前截断；原伴奏提供稳定节拍。\n"
        "长轮仅保留55.2／58.2秒两处，每处约1.2秒；44.4／56.7秒短轮保留。\n"
        "A4中力度三样本轮换，升5–12半音并补偿时长；偏向现代敦煌幻想意象，不声称历史音乐复原。\n"
        "新增44.4／56.7秒短轮（实录轮指裁切，非独立实录三指轮）；44.91／56.91秒轻倚音。\n"
        "42／46.8／51.6／53.4秒双弹（双音同时发声）；40.8／54.9／59.4秒扫（12ms逐弦）；43.5／48.6／57.6秒挂（90ms逐弦）。\n"
        "双弹／扫／挂为拨弦采样的编排模拟，不是单独实录指法；不加入琴体敲击。\n"
        "技法参考：https://www.amplesound.net/cn/Main_Panel_Manual-ACP-CN.pdf 。未使用该付费音源。\n"
        "pipa-components/4a_plucks与4b_real_tremolo可分别调节；两者相加等于stems/4_pipa，导入时二选一，避免重复播放。\n"
        "MIDI包含双音与扫挂错位音符、两长轮与两短轮；采样／奏法需另行映射，文件本身不携带音色。JSON role标注奏法。\n"
        "使用v7已清理低频的PipaSet采样，无新增乐器。CREDITS沿用署名说明，VCSL辅助库未用于本版。\n"
        "分轨均从0秒对齐。pipa.mid是独立琵琶，score.mid是总谱；GM仅为替代音色。\n")
    with zipfile.ZipFile(output / "v4-apsara-shuangtan-saogua.zip", "w", zipfile.ZIP_DEFLATED) as archive:
        for folder in ("stems", "pipa-components"):
            for path in (output/folder).glob("*.wav"):
                archive.write(path, str(path.relative_to(output)))
        for name in ("score.mid","pipa.mid","score.json","README.md","CREDITS.md","verification.json"):
            archive.write(output/name, name)
    print(json.dumps(report, indent=2))


if __name__ == "__main__":
    main()
