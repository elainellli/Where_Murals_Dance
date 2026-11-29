"""Fetch seven explicitly selected CC0 VCSL recordings, verifying Git blob hashes."""
import hashlib
import json
from pathlib import Path
from urllib.parse import quote
from urllib.request import urlopen


ROOT = Path(__file__).resolve().parents[2]
COMMIT = "c1ea7bcc3c7309650ab0da9d15c9cd1fbc4a4c7e"
PREFIX = "Idiophones/Struck Idiophones/"
SAMPLES = [
    ("hand_chime", "Hand Chimes/sus_D4_r01_main.wav", 62, "3a76413c7bd6586bfb9af4b14b98134165047c8a"),
    ("hand_chime", "Hand Chimes/sus_D5_r01_main.wav", 74, "f9b550abb2112d96b4a1e980ce85221a5f759b05"),
    ("hand_chime", "Hand Chimes/sus_A4_r01_main.wav", 69, "35a2fcf5fa6bf707a4fd9b85cda654cd0cf09965"),
    ("hand_chime", "Hand Chimes/sus_C6_r01_main.wav", 84, "4d54ada6393dddcf0febfc90b39132ade68ea2f7"),
    ("woodblock", "Woodblock/wood_click_pp_rr1.wav", 76, "74858894be5bbdd0da1c4a8c46ad234ed8e9b95f"),
    ("woodblock", "Woodblock/wood_click_pp_rr2.wav", 76, "27f32555c46d4311f20e37c71a50e6fbb1adbfa9"),
    ("gong", "Gong 1/gong_p.wav", 38, "f0cb216bfd67097784a19e303c0ae48e45eea58b"),
]


def main():
    output = ROOT / "Music" / "auxiliary-samples"
    output.mkdir(parents=True, exist_ok=True)
    base = f"https://raw.githubusercontent.com/sgossner/VCSL/{COMMIT}/"
    license_text = urlopen(base + "LICENSE", timeout=30).read()
    if b"CC0" not in license_text:
        raise ValueError("Expected VCSL CC0 license")
    (output / "LICENSE-VCSL.txt").write_bytes(license_text)
    records = []
    for instrument, relative, root, expected in SAMPLES:
        path = output / Path(relative).name
        url = base + quote(PREFIX + relative)
        data = path.read_bytes() if path.exists() else urlopen(url, timeout=45).read()
        blob = hashlib.sha1(f"blob {len(data)}\0".encode() + data).hexdigest()
        if blob != expected or data[:4] != b"RIFF":
            raise ValueError(f"Unexpected recording content: {relative}")
        path.write_bytes(data)
        records.append({"instrument": instrument, "file": path.name, "root_midi": root,
                        "pitched": instrument == "hand_chime", "url": url,
                        "git_blob_sha1": blob, "sha256": hashlib.sha256(data).hexdigest(),
                        "bytes": len(data)})
        print(f"Verified {instrument}: {path.name} ({len(data)} bytes)", flush=True)
    (output / "sources.json").write_text(json.dumps({
        "author": "Versilian Studios LLC / VCSL contributors", "license": "CC0-1.0",
        "source": "https://github.com/sgossner/VCSL", "commit": COMMIT,
        "changes": "Decoded to mono 48 kHz, trimmed pre-attack silence, normalized and enveloped at render time; hand chimes may be transposed.",
        "limitations": "Modern hand chimes, woodblocks and gong; not recordings of reconstructed Dunhuang instruments.",
        "samples": records}, ensure_ascii=False, indent=2) + "\n")


if __name__ == "__main__":
    main()
