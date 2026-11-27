"""Record one region's real water from the *running* game, read-only.

Why this exists instead of a capture: `renderdoccmd capture` on `Anno1800.exe` returns in 1.2 s with
exit 0 (the exe hands off to the launcher and never runs standalone), and the game-loads-RenderDoc
route needs `renderdoc.dll` + an `engine.ini` with `RenderEngine.LoadRenderDocDLL = true`, neither of
which is present in the install. `tools/annore/live_read.py` reads `CAmbientSettings` out of the live
process with `ReadProcessMemory` only — no debugger, nothing written — and that block is where the
engine keeps the water the shader will use.

    python docs/anno1800/water/data/collect-live-water.py            # append the loaded session
    python docs/anno1800/water/data/collect-live-water.py --dry-run  # print, write nothing

One row per call, so the workflow is: load a save in a region, run this, repeat. The row records the
ambient document the reader matched (or "no shipped match"), the water block, the wave settings and
the light direction it matched on.
"""
import csv
import datetime
import os
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
READER = os.path.join(REPO, "tools", "annore", "live_read.py")
OUT = os.path.join(HERE, "water-live-1800.csv")
FIELDS = ["utc", "pid", "document", "match", "profile", "profileDelta", "deep", "shallow", "viewDepth",
          "waveSize", "waveAmplitude", "waveChoppiness", "windDamping", "waveSeed", "light"]
REGIONS = os.path.join(HERE, "water-islands-1800.csv")


def profiles():
    """Every distinct (deep triple, document) pair from the per-island water audit.

    The per-island CSV is used rather than the per-region one because a region can carry several
    documents, and the row should name the one document that owns the colour. The live block holds
    the *authored* colour, so the match is on the raw value (the capture's cbWater holds the
    sRGB→linear form — that difference is itself measured, docs/anno1800/water/ANNO1800-WATER.md §K.W.3.1).
    """
    seen = {}
    for row in csv.DictReader(open(REGIONS, encoding="utf-8")):
        token = row["waterDeep"].strip()
        if not token:
            continue
        key = tuple(round(float(v), 6) for v in token.split())
        seen.setdefault(key, (row["ambientName"], row["island"].split("/")[1] if "/" in row["island"] else ""))
    return [(key, name, region) for key, (name, region) in seen.items()]


def identify(deep_text):
    return [float(v) for v in deep_text.replace(",", " ").split()]


def grab(script):
    proc = subprocess.run([sys.executable, script, "--no-scan"], capture_output=True, text=True)
    return proc.returncode, proc.stdout + proc.stderr


def main():
    code, text = grab(READER)
    print(text.strip())
    if code != 0:
        print("reader exited %d — no session, nothing recorded" % code)
        return 1

    pid = re.search(r"^pid (\d+)", text, re.M)
    doc = re.search(r"CAmbientSettings\s+0x[0-9A-Fa-f]+\s+(.*)$", text, re.M)
    waves = re.search(r"wave amp (\S+) chop (\S+) size (\S+) damping (\S+) seed (\S+) viewdepth (\S+)", text)
    light = re.search(r"\+0x6F8 light\s+\(([^)]*)\)", text)
    deep = re.search(r"\+0xB54 deep\s+\(([^)]*)\)", text)
    shallow = re.search(r"\+0xB60 shallow\s+\(([^)]*)\)", text)
    if not (waves and deep and shallow):
        print("could not parse the water block — nothing recorded")
        return 1

    document, match = "", ""
    if doc:
        document = doc.group(1).strip()
        if document.startswith("doc "):
            document = document[4:]
        match = "matched" if "shallow" in document or "deep" in document or "share" in document else ""
    deep_text = deep.group(1).strip() if deep else ""
    best, best_delta = "", None
    if deep_text:
        want = identify(deep_text)
        for triple, names, region in profiles():
            delta = max(abs(a - b) for a, b in zip(triple, want))
            if best_delta is None or delta < best_delta:
                best, best_delta = "%s (%s)" % (names, region), delta
    row = {
        "utc": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
        "pid": pid.group(1) if pid else "",
        "document": document,
        "match": match,
        "profile": best if best_delta is not None and best_delta <= 0.002 else "no shipped profile",
        "profileDelta": "" if best_delta is None else "%.6f" % best_delta,
        "deep": deep_text,
        "shallow": shallow.group(1).strip() if shallow else "",
        "viewDepth": waves.group(6),
        "waveSize": waves.group(3),
        "waveAmplitude": waves.group(1),
        "waveChoppiness": waves.group(2),
        "windDamping": waves.group(4),
        "waveSeed": waves.group(5),
        "light": light.group(1).strip() if light else "",
    }
    if "--dry-run" in sys.argv:
        print("dry run, row not written:", row)
        return 0
    new = not os.path.exists(OUT)
    with open(OUT, "a", newline="", encoding="utf-8") as fh:
        writer = csv.DictWriter(fh, fieldnames=FIELDS)
        if new:
            writer.writeheader()
        writer.writerow(row)
    print("row appended ->", OUT)
    return 0


if __name__ == "__main__":
    sys.exit(main())
