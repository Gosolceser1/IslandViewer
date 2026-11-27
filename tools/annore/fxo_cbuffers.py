#!/usr/bin/env python
"""Dump the constant-buffer layout of precompiled shaders (`.fxo`) — what the C# side must fill.

The game writes its compiled shaders to
`Documents\\Anno 1800\\shaders\\precompiled\\*.fxo` (and ships a cache inside `data/shaders/cache/`).
Each `.fxo` is a container of DXBC blobs, and each DXBC carries an **RDEF** chunk: the constant
buffers with every variable's name, byte offset and size — read by the shader compiler, so it is the
exact contract between the engine's C++ and the shader.

Why this matters: the variables a shader consumes are *not* in the exe's strings (`cGlowBrightness`,
`cParallaxScale` are not strings in the image), so a viewer that wants to set them must take the
names and offsets from the compiled shader it actually runs.

Usage
    python fxo_cbuffers.py <dir-with-fxo> [--out TSV] [--layout TSV]

Outputs
    --out     one row per (shader, cbuffer, variable): the per-variant truth
    --layout  one row per (cbuffer, variable, offset, size): deduped, for reading

Measured 2026-11-24 on this machine's cache (182 .fxo): 12 cbuffers, 214 distinct variables,
87,164 variable rows. cbPerFrame is 752 bytes and identical across variants; the material
cbuffer (`cbMaterialModelCommon`) differs per variant, which is why the per-shader output exists.

RDEF layout used (D3D11, shader model 5):
    header  : u32 cbufferCount, u32 cbufferOffset, u32 bindingCount, ...
    cbuffer : u32 nameOffset, u32 varCount, u32 varOffset, u32 size, u32 flags, u32 type  (24 B)
    variable: u32 nameOffset, u32 startOffset, u32 size, u32 flags, u32 type, u32 default  (40 B)
A 24-byte variable stride parses the first variable and then garbage — measured.
"""
import argparse
import collections
import os
import struct
import sys


def cstr(data, off):
    end = data.find(b"\x00", off, off + 200)
    if end < 0:
        return ""
    try:
        return data[off:end].decode("ascii")
    except UnicodeDecodeError:
        return ""


def parse_rdef(chunk):
    if len(chunk) < 28:
        return []
    cb_count, cb_off = struct.unpack_from("<II", chunk, 0)
    out = []
    for i in range(cb_count):
        p = cb_off + i * 24
        if p + 24 > len(chunk):
            break
        name_off, var_count, var_off, size, _flags, _type = struct.unpack_from("<IIIIII", chunk, p)
        variables = []
        for v in range(var_count):
            q = var_off + v * 40
            if q + 40 > len(chunk):
                break
            v_name, v_start, v_size, _f, _t, _d = struct.unpack_from("<IIIIII", chunk, q)
            variables.append((cstr(chunk, v_name), v_start, v_size))
        out.append((cstr(chunk, name_off), size, variables))
    return out


def parse_dxbc(data):
    results = []
    pos = 0
    while True:
        i = data.find(b"DXBC", pos)
        if i < 0:
            break
        if i + 32 > len(data):
            break
        total = struct.unpack_from("<I", data, i + 24)[0]
        count = struct.unpack_from("<I", data, i + 28)[0]
        if not (0 < count < 64) or not (0x20 < total <= len(data) - i):
            pos = i + 4
            continue
        for o in struct.unpack_from(f"<{count}I", data, i + 32):
            p = i + o
            if p + 8 > len(data):
                continue
            fourcc = data[p:p + 4]
            size = struct.unpack_from("<I", data, p + 4)[0]
            if fourcc == b"RDEF":
                results.extend(parse_rdef(data[p + 8:p + 8 + size]))
        pos = i + total
    return results


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("dir")
    ap.add_argument("--out")
    ap.add_argument("--layout")
    args = ap.parse_args(argv)

    files = sorted(f for f in os.listdir(args.dir) if f.lower().endswith(".fxo"))
    rows = []
    for f in files:
        data = open(os.path.join(args.dir, f), "rb").read()
        for cb_name, cb_size, variables in parse_dxbc(data):
            for v_name, v_start, v_size in variables:
                rows.append((f, cb_name, cb_size, v_name, v_start, v_size))

    if args.out:
        with open(args.out, "w", encoding="utf-8", newline="\n") as fh:
            fh.write("shader\tcbuffer\tcbuffer_size\tvariable\toffset\tsize\n")
            for f, cb, cbsz, v, start, size in rows:
                fh.write(f"{f}\t{cb}\t{cbsz}\t{v}\t0x{start:X}\t{size}\n")

    uniq = {(cb, v, start, size): cbsz for _f, cb, cbsz, v, start, size in rows}
    if args.layout:
        grouped = collections.defaultdict(list)
        for (cb, v, start, size), cbsz in uniq.items():
            grouped[cb].append((start, v, size, cbsz))
        with open(args.layout, "w", encoding="utf-8", newline="\n") as fh:
            fh.write("cbuffer\tcbuffer_size\tvariable\toffset\tsize\n")
            for cb in sorted(grouped):
                for start, v, size, cbsz in sorted(grouped[cb]):
                    fh.write(f"{cb}\t{cbsz}\t{v}\t0x{start:X}\t{size}\n")

    cbuffers = collections.Counter(cb for _f, cb, _s, _v, _o, _z in rows)
    print(f"{len(files)} .fxo   {len(rows)} variable rows   {len(cbuffers)} cbuffers   {len(uniq)} distinct")
    for cb, n in cbuffers.most_common():
        print(f"  {cb:26} {n:6d}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
