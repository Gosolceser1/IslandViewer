# Anno 1800 — RDA V2.2 complete algorithm: key stream, read workflow, write workflow, C# conformance (2026-11-29, round 3)

Game: **Anno 1800** only. Knowledge: `docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md` §2.9. This file
records one session's measurements and is not edited later.

## 0. Provenance — which binary was read

Every address in this file and in §2.9 was read through Binary Ninja's MCP from the analysed database,
not from the raw executable:

```
openItem.handle        item_1
openItem.kind          database
openItem.displayName   Anno1800.exe.bndb
openItem.path          C:/Users/vadim/Desktop/IslandEditor-Old/tools/Anno1800.exe.bndb
openItem.databaseBacked true
view_1                 PE, x86_64, 0x140000000..0x15a056920, entry 0x159a40020
functions 349,785   symbols 443,426   strings 6,079,659   analysis IdleState
```

That matches `ANNO1800-BNDB-COVERAGE-2026-11-29.md` §1 (same database, same counts), and
`bn_binary_view_set_active view_1` was issued before the queries. The install's `Anno1800.exe` was used
only as **data** (`maindata\*.rda`), never as a disassembly source in this round.

## 1. Key stream (the archive's XOR schedule)

`rand` and `srand` are real bodies in this image, so the generator is checkable directly:

```
0x1443f7aac  sub rsp,0x28
0x1443f7ab0  call __acrt_getptd
0x1443f7ab5  imul ecx,dword [rax+0x28],0x343fd
0x1443f7abc  add  ecx,0x269ec3
0x1443f7ac2  mov  dword [rax+0x28],ecx
0x1443f7ac5  shr  ecx,0x10
0x1443f7ac8  and  ecx,0x7fff
0x1443f7ace  mov  eax,ecx
0x1443f7ad8  (srand) mov [__acrt_getptd()+0x28], ecx
```

The two consumers are identical except for the seed:

```
sub_14006ba80(buf,size)            sub_14006ba30(buf,size,seed)
    srand(0x71c71c71)                  srand(seed)
    for i in 0 .. (size>>1)-1:         for i in 0 .. (size>>1)-1:
        *(u16*)(buf+2i) ^= rand()          *(u16*)(buf+2i) ^= rand()
    return 1                           return 1
```

So: 32-bit LCG, `(state>>16)&0x7FFF`, u16 little-endian XOR, `size>>1` words, odd trailing byte untouched,
state re-seeded on every call, thread-local state.

**Independent vector.** The first eight words were computed in PowerShell from the three constants
(`state*0x343FD + 0x269EC3`, `(state>>16)&0x7FFF`, seed `0x71C71C71`) and match the Python reference:

```
0x63B2 0x19F1 0x3921 0x23F7 0x1FB2 0x777C 0x501C 0x2374
```

**C# pinned.** `tests/IslandEditor.Tests/RdaKeyStreamTests.cs` asserts those words through
`RdaKeyStream.Apply` (a zero buffer XORs to the stream itself), the odd-byte rule, and the per-call
restart. `dotnet test --filter RdaKeyStreamTests` → **3/3 passed**.

**Limit of the evidence:** no shipped block sets flag bit 1 (population: 612,148 blocks, flags only 0/4/8),
so the stream is proven by code plus the two independent implementations, not by a shipped ciphertext.

## 2. zlib parameters

| side | evidence | value |
|---|---|---|
| deflate init | `sub_140166360` calls `sub_140169360(&strm, level, …, 0xf)` | windowBits **15** (zlib wrapper) |
| deflate level | the same call passes `1` (`sub_140076a10` → `sub_140166360(…, 1)`) | level **1** |
| inflate window | `0x1401676c0` sets `*(rcx+0x1c) = 0x8000` | 32 KiB window (15 bits) |
| member inflate | `0x140093859 CMP [RBP+0x77],0x78` / `0x14009385d JNZ`, `0x14009385f CMP [RBP+0x78],0x1` | **only `78 01` accepted** |

The level-1 constraint and the `78 01` check are the same fact seen from each side: the engine's member
inflater refuses every other zlib header, so a writer must deflate at level 1.

## 3. Reference implementation

`tools/annore/rda_v22_ref.py` implements §2.9 (read, write, key stream) and self-tests:

```
python -W ignore tools\annore\rda_v22_ref.py --selftest "<game>\maindata"
keystream (25522, 6641, 14625, 9207, 8114, 30588, 20508, 9076)
data0     blocks=3 entries=5640
round-trip flags=0  blocks=2 entries=2  3232 B
round-trip flags=3  blocks=2 entries=2  1275 B
errors    0
RESULT    PASS
```

The round-trip covers both writer modes: raw (flags 0) and zlib+XOR (flags 3), each writing two members
and reading back their exact bytes. `data0` parses to its known 3 blocks / 5,640 entries and its first
member's XML body.

## 4. C# conformance

Detailed table in §2.9.5. The C# matches the engine on the key stream, decode order, header/chain, entry
fields, resident blocks and tombstones. The one deliberate difference is strictness: `RdaDirectory`
rejects `usize != count*0x230` and a chain that does not end exactly at EOF, which the engine does not
check. That is viewer-side validation, documented as such; the population (§2.3a) shows 0 shipped files
that violate it.

## 5. Documents changed

`docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md` — new §2.9 (five subsections). Code: new
`tools/annore/rda_v22_ref.py`, new `tests/IslandEditor.Tests/RdaKeyStreamTests.cs`.

## 6. Reproduce

```powershell
python -I tools\annore\bn_step.py active view_1 --no-sync
python -I tools\annore\bn_step.py disasm 0x1443f7aac 20 --no-sync
python -I tools\annore\bn_step.py disasm 0x1443f7ad8 20 --no-sync
python -I tools\annore\bn_step.py decompile 0x14006ba80 40 --no-sync
python -I tools\annore\bn_step.py decompile 0x14006ba30 40 --no-sync
python -I tools\annore\bn_step.py decompile 0x140169360 40 --no-sync
python -W ignore tools\annore\rda_v22_ref.py --selftest "<game>\maindata"
dotnet test tests\IslandEditor.Tests\IslandEditor.Tests.csproj -c Release -p:OutputPath=$env:TEMP\rda-test --filter "FullyQualifiedName~RdaKeyStreamTests"
```
