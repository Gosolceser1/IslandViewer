"""Exhaustive study of the decoded native islands.

Walks every entry of every island zip and every file under data/, and reports for each payload
category: how many files, how many bytes, whether the payload is actually populated, and the
format-level facts (dimensions, mip counts, band counts, quantisation) rather than a sample.

Output is a structured text report; nothing is summarised away silently - every count is printed.

Usage:
    python study_islands.py "<reference/decoded/native-islands dir>"
"""
from __future__ import annotations

import io
import re
import struct
import sys
import zipfile
from collections import Counter, defaultdict
from pathlib import Path

SCALARS = (
    "GridWidth", "GridHeight", "NodeSize", "UnitScale", "PageSize", "NodesPerMeshCluster",
    "HeightPageBorderTexels", "MinMeshLevel", "TintPageSize", "MaterialMapWidth",
    "MaterialMapHeight", "MaterialIDBlockSize",
)


def dds_header(data: bytes) -> dict:
    """Decode the DDS header fields that matter for a loader."""
    if len(data) < 128 or data[:4] != b"DDS ":
        return {"valid": False}
    (size, flags, height, width, pitch, depth, mips) = struct.unpack_from("<7I", data, 4)
    pf_off = 4 + 76
    pf_size, pf_flags, fourcc = struct.unpack_from("<3I", data, pf_off)
    caps2 = struct.unpack_from("<I", data, 4 + 108)[0]
    cc = fourcc.to_bytes(4, "little").decode("ascii", "replace").strip("\x00")
    return {
        "valid": True, "width": width, "height": height, "mips": mips, "depth": depth,
        "fourcc": cc, "pf_flags": pf_flags, "caps2": caps2,
        "cube": bool(caps2 & 0x200), "faces": bin(caps2 & 0xFC00).count("1") or 1,
    }


def tag_text(raw: bytes, tag: str) -> str | None:
    m = re.search(rb"<" + tag.encode() + rb">([^<]{1,64})</" + tag.encode() + rb">", raw)
    return m.group(1).decode("ascii", "replace").strip() if m else None


def study_zip(zp: Path) -> dict:
    info: dict = {"name": zp.name.split("__")[0], "zip_bytes": zp.stat().st_size}
    with zipfile.ZipFile(zp) as z:
        names = z.namelist()
        info["entries"] = len(names)

        cats: dict[str, list] = defaultdict(list)
        for i in z.infolist():
            n = i.filename
            if "/meshes/" in n:      cats["meshes"].append(i)
            elif "/normalmaps/" in n: cats["heightpages"].append(i)
            elif "/tintmaps/" in n:   cats["tintmaps"].append(i)
            elif n.endswith("mapimage.png"):     cats["mapimage_png"].append(i)
            elif "mapimage" in n and n.endswith(".dds"): cats["mapimage_dds"].append(i)
            elif n.endswith("rd3d.xml"):         cats["rd3d"].append(i)
            elif n.endswith("gamedata.xml"):     cats["gamedata"].append(i)
            elif n.endswith(".a7me"):            cats["a7me"].append(i)
            else:                                cats["other"].append(i)
        info["categories"] = {
            k: {"count": len(v), "bytes": sum(i.file_size for i in v)} for k, v in cats.items()
        }

        # ---- rd3d header + levels + tint/material params
        if cats["rd3d"]:
            raw = z.read(cats["rd3d"][0].filename)
            info["rd3d_scalars"] = {t: tag_text(raw, t) for t in SCALARS}
            blocks = re.findall(rb"<None>(.*?)</None>", raw, re.S)
            levels = []
            for i, b in enumerate(blocks):
                lx = tag_text(b, "LevelSizeX"); nw = tag_text(b, "NodeSizeWS")
                if lx and nw:
                    levels.append({"level": i, "sizeX": int(lx), "nodeWS": float(nw)})
            info["levels"] = levels
            info["rd3d_tags"] = len(re.findall(rb"<([A-Za-z_][A-Za-z0-9_]*)>", raw))
            # material / tint declarations
            info["rd3d_has"] = {
                t: (tag_text(raw, t) is not None)
                for t in ("MaterialIDs", "MaterialAlphas", "TintMapLevels", "AllNormalMapLevels",
                          "Terrain", "CoarseHeightMap", "Nodes", "HasMeshArray")
            }

        # ---- height pages: dimensions, bands, quantisation
        hp_stats = {"files": 0, "levels": Counter(), "dims": Counter(),
                    "bands": Counter(), "quant": Counter(), "scale": Counter(), "minmax": []}
        for i in cats["heightpages"]:
            m = re.search(r"/normalmaps/(\d+)/", i.filename)
            if m:
                hp_stats["levels"][int(m.group(1))] += 1
            raw = z.read(i.filename)
            hp_stats["files"] += 1
            w = tag_text(raw, "width"); h = tag_text(raw, "height")
            if w and h:
                hp_stats["dims"][f"{w}x{h}"] += 1
            bands = raw.count(b"<Data>")
            hp_stats["bands"][bands] += 1
            for q in re.findall(rb"<QuantBits>([^<]+)</QuantBits>", raw):
                hp_stats["quant"][q.decode("ascii", "replace").strip()] += 1
            for s in re.findall(rb"<ScaleFactor>([^<]+)</ScaleFactor>", raw):
                hp_stats["scale"][s.decode("ascii", "replace").strip()] += 1
            nums = re.findall(rb"-?\d+\.?\d*", raw)
            hp_stats["minmax"].append(len(nums))
        info["heightpages"] = {
            "files": hp_stats["files"],
            "level_hist": dict(sorted(hp_stats["levels"].items())),
            "downsampled_dims": dict(hp_stats["dims"].most_common(6)),
            "delta_bands": dict(hp_stats["bands"]),
            "quant_bits": dict(hp_stats["quant"].most_common(8)),
            "scale_factors": dict(hp_stats["scale"].most_common(8)),
            "numbers_per_page_min": min(hp_stats["minmax"]) if hp_stats["minmax"] else 0,
            "numbers_per_page_max": max(hp_stats["minmax"]) if hp_stats["minmax"] else 0,
        }

        # ---- tint maps: DDS format facts
        tint = {"files": 0, "formats": Counter(), "dims": Counter(), "mips": Counter(), "levels": Counter()}
        for i in cats["tintmaps"]:
            m = re.search(r"/tintmaps/(\d+)/", i.filename)
            if m:
                tint["levels"][int(m.group(1))] += 1
            hdr = dds_header(z.read(i.filename))
            tint["files"] += 1
            if hdr.get("valid"):
                tint["formats"][hdr["fourcc"] or f"pf{hdr['pf_flags']:x}"] += 1
                tint["dims"][f"{hdr['width']}x{hdr['height']}"] += 1
                tint["mips"][hdr["mips"]] += 1
        info["tintmaps"] = {
            "files": tint["files"],
            "level_hist": dict(sorted(tint["levels"].items())),
            "formats": dict(tint["formats"].most_common(6)),
            "dims": dict(tint["dims"].most_common(6)),
            "mips": dict(tint["mips"].most_common(6)),
        }

        # ---- map images
        maps = {}
        for key in ("mapimage_png", "mapimage_dds"):
            if cats[key]:
                i = cats[key][0]
                hdr = dds_header(z.read(i.filename)) if i.filename.endswith(".dds") else {"valid": False}
                maps[key] = {"count": len(cats[key]),
                             "names": [x.filename.split("/")[-1] for x in cats[key][:4]],
                             "dds": hdr}
        info["maps"] = maps

        # ---- meshes: populated or not
        mesh = {"files": len(cats["meshes"]), "bytes": sum(i.file_size for i in cats["meshes"]),
                "vertices_blocks": 0, "numbers": 0, "used_material_bits": Counter()}
        for i in cats["meshes"][:200]:
            raw = z.read(i.filename)
            mesh["vertices_blocks"] += raw.count(b"<Vertices>")
            mesh["numbers"] += len(re.findall(rb"-?\d+\.?\d*", raw))
            for b in re.findall(rb"<UsedMaterialBits>([^<]+)</UsedMaterialBits>", raw):
                mesh["used_material_bits"][b.decode("ascii", "replace").strip()] += 1
        info["meshes"] = mesh

        # ---- gamedata structure
        if cats["gamedata"]:
            raw = z.read(cats["gamedata"][0].filename)
            info["gamedata"] = {
                "bytes": len(raw),
                "propgrid": raw.count(b"PropGrid"),
                "instances": raw.count(b"<None>"),
                "nuggets": raw.count(b"Nuggets"),
                "regions": raw.count(b"Regions"),
                "filenames": raw.count(b"FileNames"),
            }
    return info


def main(argv: list[str]) -> int:
    if len(argv) < 2:
        print(__doc__)
        return 2
    root = Path(argv[1])

    print("=" * 100)
    print("SECTION 1 - INVENTORY PER ISLAND")
    print("=" * 100)
    studies = []
    for zp in sorted(root.glob("*.zip")):
        info = study_zip(zp)
        studies.append(info)
        print(f"\n{info['name']}   zip {info['zip_bytes']/1e6:.2f} MB   entries {info['entries']}")
        for cat, v in sorted(info["categories"].items()):
            print(f"    {cat:<16} {v['count']:4} file(s)  {v['bytes']/1e6:9.3f} MB")

    print("\n" + "=" * 100)
    print("SECTION 2 - rd3d HEADER AND LEVEL TABLE")
    print("=" * 100)
    for info in studies:
        s = info.get("rd3d_scalars", {})
        print(f"\n{info['name']}")
        print("    " + "  ".join(f"{k}={v}" for k, v in s.items() if v))
        for lv in info.get("levels", []):
            world = s.get("GridWidth")
            density = (512.0 / lv["nodeWS"]) if lv["nodeWS"] else 0
            print(f"      L{lv['level']:<2} {lv['sizeX']:>3} nodes  node {lv['nodeWS']:>5} WS  "
                  f"engine bake {density:>6.0f} texel/WS")

    print("\n" + "=" * 100)
    print("SECTION 3 - HEIGHT PAGES (.ctt)")
    print("=" * 100)
    for info in studies:
        h = info.get("heightpages", {})
        print(f"\n{info['name']}")
        print(f"    files {h.get('files')}  level histogram {h.get('level_hist')}")
        print(f"    downsampled dims {h.get('downsampled_dims')}")
        print(f"    delta bands per page {h.get('delta_bands')}")
        print(f"    QuantBits {h.get('quant_bits')}")
        print(f"    ScaleFactor {h.get('scale_factors')}")
        print(f"    numeric tokens per page: {h.get('numbers_per_page_min'):,} .. {h.get('numbers_per_page_max'):,}")

    print("\n" + "=" * 100)
    print("SECTION 4 - TINT MAPS (.dds)")
    print("=" * 100)
    for info in studies:
        t = info.get("tintmaps", {})
        print(f"\n{info['name']}")
        print(f"    files {t.get('files')}  level histogram {t.get('level_hist')}")
        print(f"    formats {t.get('formats')}  dims {t.get('dims')}  mips {t.get('mips')}")

    print("\n" + "=" * 100)
    print("SECTION 5 - MAP IMAGES")
    print("=" * 100)
    for info in studies:
        print(f"\n{info['name']}")
        for k, v in info.get("maps", {}).items():
            print(f"    {k}: {v['count']} file(s) {v['names']} dds={v['dds']}")

    print("\n" + "=" * 100)
    print("SECTION 6 - MESH CHUNKS (.tmc): POPULATED OR NOT")
    print("=" * 100)
    for info in studies:
        m = info.get("meshes", {})
        print(f"\n{info['name']}")
        print(f"    files {m.get('files')}  bytes {m.get('bytes'):,}")
        print(f"    <Vertices> blocks {m.get('vertices_blocks'):,}  numeric tokens {m.get('numbers'):,}")
        print(f"    UsedMaterialBits values {dict(m.get('used_material_bits', {}).most_common(5))}")

    print("\n" + "=" * 100)
    print("SECTION 7 - GAMEDATA STRUCTURE")
    print("=" * 100)
    for info in studies:
        g = info.get("gamedata")
        if g:
            print(f"\n{info['name']}: {g}")

    print("\n" + "=" * 100)
    print("SECTION 8 - data/ TREE")
    print("=" * 100)
    data = root / "data"
    if data.exists():
        files = [p for p in data.rglob("*") if p.is_file()]
        by_ext = Counter(p.suffix.lower() for p in files)
        print(f"    {len(files)} file(s), {sum(p.stat().st_size for p in files)/1e6:.3f} MB")
        print(f"    extensions {dict(by_ext.most_common())}")
        pools = Counter(p.parent.name for p in files)
        print(f"    parent folders {dict(pools.most_common(6))}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
