"""Trace the marked black centreline and leave 90 design pixels on each side."""
from pathlib import Path
import numpy as np
from PIL import Image

root = Path(__file__).resolve().parents[1]
image = np.asarray(Image.open(root / "Assets/四幕场景长卷.png").convert("RGB"))
assert image.shape[:2] == (1080, 12693), "Annotation must match the original panorama coordinates."
black = np.max(image, axis=2) < 20
columns = np.flatnonzero(black.any(axis=0))
assert len(columns) > image.shape[1] * 0.98, "A continuous black route annotation is required."
centres = np.array([1080 - (float(np.median(np.flatnonzero(black[:, x]))) + 0.5) for x in columns])
missing = np.flatnonzero(~black.any(axis=0))
spans = np.split(missing, np.flatnonzero(np.diff(missing) > 1) + 1)
interior = [span for span in spans if len(span) and span[0] > columns[0] and span[-1] < columns[-1]]
assert all(len(span) <= 64 for span in interior), "The annotation contains a large interruption."
print("Annotation gaps:", [(int(span[0]), int(span[-1])) for span in interior])
# Pixel centres use the same horizontal scale as the displayed clean panorama.
sample_x = np.array(list(range(0, 15456, 24)) + [15456])
source_x = sample_x / 15456 * image.shape[1]
centre_y = np.interp(source_x, columns + 0.5, centres)
destination = root / "Assets/Resources/Route/corridor.csv"
with destination.open("w") as stream:
    stream.write("x,lower,upper\n")
    for x, centre in zip(sample_x, centre_y):
        stream.write(f"{x},{centre - 90:.3f},{centre + 90:.3f}\n")
print(f"Wrote {len(sample_x)} samples: centreline +/- 90 design pixels.")
print(f"Start Y={centre_y[4]:.3f}; end Y={centre_y[604]:.3f}")
