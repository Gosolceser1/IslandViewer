# Anno 1800 — the `file.db` footer word at `-0x08` is the v2/v3 tag, not data (2026-11-29, round 5)

Game: **Anno 1800** only. Source: `maindata\file.db` bytes + `tools\Anno1800.exe.bndb` (`view_1`).
Knowledge: `docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md` §3.2, §C row 2, §O. This is evidence and is
not edited later.

## 0. Verdict

The 24-byte footer of the shipped `file.db` is `[0][nodeCount][tagTableOffset][attributeTableOffset][8]
[-3]`. The dword `8` at `-0x08` is the **v2/v3 footer tag**, not a data field: the engine's loader tests
only the **high** dword of the u64 at `len-8` (the −3/−2 sentinel), and the low dword is the literal `8` in
every shipped document. The C# requires it (`FooterWord`) to separate v2/v3 from v1, whose last u32 is a
table offset — a stricter viewer-side check, documented as such.

## 1. Shipped bytes

```
file.db size                589,185,296 (0x231E4110)
tail 24 B                   00 00 00 00 | 96 7B 65 00 | F8 3F 1E 23 | 50 40 1E 23 | 08 00 00 00 | FD FF FF FF
as u32                      -0x18: 0      -0x14: 6,650,774  -0x10: 589,185,016  -0x0C: 589,185,104  -0x08: 8  -0x04: 0xFFFFFFFD
```

`-0x14` (6,650,774 = 0x657B96) is the node count reproduced by the existing walk; `-0x10`/`-0x0C` are the
tag and attribute table offsets.

## 2. The loader ignores the low dword

`FileDb_ParseFooter` `0x140099120`:

```
0x14009913f  cmp  r8d, 0x18              ; need a 24-byte footer
0x140099160  shr  rax, 0x20              ; high dword of the u64 at len-8
0x140099164  cmp  eax, 0xfffffffd        ; -3 → v3 path
0x140099167  jne  0x1400991c0
...
0x1400991e1  cmp  eax, 0xfffffffe        ; -2 → v2 path
```

Only `eax` (the high half) is compared; the low half at `-0x08` is never read on its own in any branch.
In the v3 path the loader takes the node count from `-0x14` and the two table offsets from `-0x10`/`-0x0C`
(`var_38`), and the sentinel from `-0x04`.

## 3. Where the `8` is used

`src\IslandEditor.Formats\Archive\GameFileDatabase.cs`:

```csharp
private const uint FooterWord = 8;            // "the literal 8 in both shipped variants"
...
uint first = ReadUInt32(size - 8), second = ReadUInt32(size - 4);
if (first == FooterWord && second == MagicV2) return 2;   // 0xFFFFFFFE
if (first == FooterWord && second == MagicV3) return 3;   // 0xFFFFFFFD
// else: last u32 is a table offset → v1
```

So the C# uses `8` as the version discriminator; the engine uses only the sentinel. Both agree on every
shipped document.

## 4. What this changes

`ANNO1800-01` §C row 2: the `8` is no longer OPEN. §O: the `footer -0x08 = 8` item is removed. The
remaining footer note ("16-byte footer layout beyond catalogue §1a") is untouched.

## 5. Reproduce

```powershell
python -c "import struct; b=open(r'<game>\maindata\file.db','rb').read()[-24:]; print(struct.unpack('<6I', b))"
python -I tools\annore\bn_step.py disasm 0x140099120 70 --no-sync
python -I tools\annore\bn_step.py decompile 0x140099120 120 --no-sync
```
