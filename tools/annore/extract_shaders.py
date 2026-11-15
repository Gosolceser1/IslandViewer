"""Extract every shipped shader source (`.fx` and `.fxh`) from both games.

`SequenceCore --extract` handles one path per call, so this drives it over the full `--find` listing.
Everything lands under `reference/shaders/<game>/data/shaders/...` with the archive paths preserved,
so a doc reference like `include/terrain.fxh:918` resolves to a local file.

Usage: python tools/annore/extract_shaders.py [--verify]
       --verify only re-reads the listings and reports counts/sizes, extracting nothing.
"""

import os
import re
import subprocess
import sys

REPO = r"C:\Users\vadim\Desktop\IslandEditor-Old"
EXE = os.path.join(REPO, "src", "IslandEditor.Sequence", "bin", "Release", "net10.0", "SequenceCore.exe")
OUT = os.path.join(REPO, "reference", "shaders")
GAMES = {
    "1800": r"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800",
    "117": r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana",
}
DIRS = ["data/shaders/fx/", "data/shaders/include/"]
LINE = re.compile(r"^\s*([\d,]+)\s+(data/\S+)\s*$")


def list_files(game, folder):
    out = subprocess.run([EXE, "--find", game, folder], capture_output=True, text=True).stdout
    rows = []
    for line in out.splitlines():
        m = LINE.match(line)
        if m:
            rows.append((int(m.group(1).replace(",", "")), m.group(2)))
    return rows


def main():
    verify_only = "--verify" in sys.argv
    grand_files = 0
    grand_bytes = 0
    for tag, game in GAMES.items():
        files = []
        for folder in DIRS:
            files.extend(list_files(game, folder))
        total = sum(size for size, _ in files)
        print("%s: %d file(s), %s bytes listed" % (tag, len(files), format(total, ",")))
        if verify_only:
            continue
        done = 0
        written = 0
        for size, path in files:
            dest = os.path.join(OUT, tag, path.replace("/", os.sep))
            done += 1
            if os.path.exists(dest) and os.path.getsize(dest) == size:
                written += 1
                continue
            os.makedirs(os.path.dirname(dest), exist_ok=True)
            result = subprocess.run([EXE, "--extract", game, path, dest],
                                    capture_output=True, text=True)
            if result.returncode == 0 and os.path.exists(dest):
                written += 1
            else:
                print("  FAILED %s: %s" % (path, (result.stdout or result.stderr).strip()[:160]))
            if done % 40 == 0:
                print("  %d/%d" % (done, len(files)), flush=True)
        on_disk = sum(os.path.getsize(dest) for _, path in files
                      for dest in [os.path.join(OUT, tag, path.replace("/", os.sep))]
                      if os.path.exists(dest))
        print("%s: %d written, %s bytes on disk" % (tag, written, format(on_disk, ",")))
        grand_files += written
        grand_bytes += on_disk
    if not verify_only:
        print("TOTAL %d file(s), %s bytes" % (grand_files, format(grand_bytes, ",")))


main()
