"""Find the instructions that load the 117 engine's own log strings, without a data-xref layer.

Binary Ninja created no data references for these string loads in this view (bn_data_xrefs_to = 0), so the
references are found at the instruction level: a RIP-relative `lea reg,[rip+disp32]` is `48 8D <modrm> <disp32>`
with modrm & 0xC7 == 0x05, and its target is `address_of_instruction + 7 + disp32`.

Scans the two executable sections of the Anno 117 image read through the BN MCP server's memory_read.
"""
import json
import struct
import sys
import time

sys.path.insert(0, r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore")
from bn_step import BnMcp  # noqa: E402

TARGETS = {
    0x1451E4A40: "rd3d::CRenderEngine::BeginFrame",
    0x1451E3D70: "rd3d::CRenderEngine::DefineRenderPassIO",
    0x1451E48B0: "rd3d::CRenderEngine::Create",
    0x1451E4940: "rd3d::CRenderEngine::TestDevice",
}
RANGES = [(0x140001000, 0x144EC9000, ".text"), (0x144EC9000, 0x145E55000, ".xtext")]
CHUNK = 2 * 1024 * 1024
MODRM = {0x05, 0x0D, 0x15, 0x1D, 0x25, 0x2D, 0x35, 0x3D}
_WORKING = [CHUNK]


def read(client, address, length):
    """memory_read with the largest chunk the server accepts; the size is discovered once and kept."""
    while True:
        size = min(_WORKING[0], length)
        reply = client.call("bn_memory_read", {"address": hex(address), "length": size})
        payload = json.loads(reply) if isinstance(reply, str) else reply
        if "hex" in payload:
            return bytes.fromhex(payload["hex"]), payload.get("bytesRead", 0)
        if _WORKING[0] <= 64 * 1024:
            print("memory_read refused at 64 KiB:", str(payload)[:200])
            return b"", 0
        _WORKING[0] //= 2
        print(f"memory_read chunk {size} refused ({str(payload)[:120]}); retrying at {_WORKING[0]}")


def main():
    client = BnMcp()
    client.connect()
    hits = []
    started = time.time()
    for start, end, name in RANGES:
        pos = start
        while pos < end:
            size = min(CHUNK, end - pos)
            data, got = read(client, pos, size)
            if got == 0:
                pos += CHUNK
                continue
            limit = len(data) - 8
            i = 0
            while i < limit:
                j = data.find(b"\x48\x8d", i)
                if j < 0 or j >= limit:
                    break
                i = j + 1
                modrm = data[j + 2]
                if modrm not in MODRM:
                    continue
                instruction = pos + j
                disp = struct.unpack_from("<i", data, j + 3)[0]
                target = (instruction + 7 + disp) & 0xFFFFFFFFFFFFFFFF
                if target in TARGETS:
                    hits.append((instruction, target, TARGETS[target]))
                    print(f"HIT {instruction:#x} -> {target:#x} {TARGETS[target]}")
            pos += got
            if (pos - start) % (32 * 1024 * 1024) < CHUNK:
                print(f"  {name} {pos - start}/{end - start} bytes, {time.time() - started:.0f}s")
    print(f"done: {len(hits)} hit(s) in {time.time() - started:.0f}s")
    for instruction, target, label in hits:
        print(f"  {instruction:#x} -> {label}")


if __name__ == "__main__":
    main()
