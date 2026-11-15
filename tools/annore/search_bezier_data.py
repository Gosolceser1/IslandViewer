"""Search shipped archives for serialised BezierPath content (element with children, not self-closing)."""
import glob
import os
import re

ROOT = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata"
PATTERNS = {
    "<BezierPath>": re.compile(rb"<BezierPath\s*>"),
    "<BezierPath/>": re.compile(rb"<BezierPath\s*/>"),
    "<BezierCurve": re.compile(rb"<BezierCurve"),
    "Points": re.compile(rb"<Points>"),
}

for path in sorted(glob.glob(os.path.join(ROOT, "*.rda"))):
    size = os.path.getsize(path)
    if size > 6_000_000_000:
        continue
    counts = {k: 0 for k in PATTERNS}
    with open(path, "rb") as fh:
        while True:
            chunk = fh.read(64 << 20)
            if not chunk:
                break
            for key, rx in PATTERNS.items():
                counts[key] += len(rx.findall(chunk))
    if any(counts.values()):
        print(os.path.basename(path), counts)
