# DDS / texture reader — what the engine does

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Scope: `src\IslandEditor.Dds\**`, `src\IslandEditor.Viewer\Assets\DdsTexture.cs`,
`src\IslandEditor.Viewer\Assets\GpuTextureDecode.cs`.
Engine target: `rd3d::CTexture12` / `rd3d::CCommandContext12` in `Anno1800.exe`, read through
Ghidra project `ghproj_textures`.

Every claim below is an address plus the line that proves it. Where the exe does not answer the
question, the section says UNKNOWN instead of filling the gap.

---

## 1. The functions

| address | what it is |
|---|---|
| `0x141db9090` | **the DDS header parser.** 2375 bytes. Slot `+0x70` of the vtable at `0x1451fa970`. Turns a 128-byte DDS header (+20 for DX10) into rd3d's internal descriptor: texture type, width/height, internal format, mip count, depth, array size, and the payload pointer/length. Calls slot `+0x80` (`0x141db9af0`) as its last act and returns that result. |
| `0x141db9af0` | **`ValidateDesc`** (slot `+0x80`). Rejects a descriptor whose format is 0, whose width or height is 0, or (for a block format) whose width or height is not an exact multiple of the block size. |
| `0x141db9cf0` | copies the descriptor into the texture object at `+0x80`/`+0xa0` and adjusts the object's flag byte at `+0xcc` (bits 2 and 1). |
| `0x141d68220` | applies the descriptor, creates the resource, uploads, then calls `0x141d69150`. Computes `subresourceCount = mipCount × (arraySize or depth)` at `(*(ushort *)(param_1 + 0x17) & 0x3ff) * sVar4`. |
| `0x141d67d10` | **`CreateResource`**. Validates the type/array combination, looks up the DXGI format, calls `0x141d3f8c0`. |
| `0x141d3f8c0` | `rd3d::CCommandContext12::CreateTexture` — the log string names it: `"rd3d::CCommandContext12::CreateTexture"` and `"…\DirectX12\Command\CommandContext12.cpp"` line `0xd87`. |
| `0x141d69150` | `rd3d::CTexture12::CreateViews` — log string `"rd3d::CTexture12::CreateViews"`, `"…\DirectX12\Resources\Texture12.cpp"` line `0x397`. |
| `0x141fa3650` | rdsdk's generic picture loader, reached when the stream does **not** start with `'DDS '`. |

Two data tables carry the format vocabulary:

| address | contents |
|---|---|
| `0x1451f5920` | engine format enum → `DXGI_FORMAT`, 0x2d dwords. Read at `0x141d67d10` as `auStackX_18[0] = (&DAT_1451f5920)[*(int *)((longlong)param_2 + 0x14)]` and handed to `CreateTexture` as the resource format. |
| `0x1451f4040` | texture type → `D3D12_RESOURCE_DIMENSION`, dumped as `[2,2,3,3,4,3]` for types 0..5: 1D→`TEXTURE1D`, 1D array→`TEXTURE1D`, 2D→`TEXTURE2D`, 2D array→`TEXTURE2D`, 3D→`TEXTURE3D`, cube→`TEXTURE2D` (a cube is a 2D array of 6). |

The DX10 switch inside `0x141db9090` is a two-level jump table:
`0x141db93c8` loads `dxgiFormat`, `ADD EAX,-0x2` / `CMP EAX,0x61` / `JA` bounds-checks it to
`2..99`, `0x141db93de` indexes the byte table at `0x141db9a80`, `0x141db93e6` loads a dword offset
from `0x141db99d8`, and `0x141db93f0` jumps. Every value with no case lands on `0x141db9642`, which
stores 0 — "no format" — and the texture is dropped.

---

## 2. What the engine reads out of a DDS header

It requires `'DDS '` and at least 0x80 bytes, and then reads **eight** header fields.

| header offset | field | proof |
|---|---|---|
| `0x00` | `DDS_MAGIC` = `'DDS '` | `CMP dword ptr [RCX],0x20534444` at `0x141db90f7`, `JNZ 0x141db96ad` at `0x141db90fd` |
| — | length ≥ 0x80 | `CMP R9D,0x80` / `JC` at `0x141db9179` |
| `0x0C` | `dwHeight` | `MOV RCX,[RBP + -0x40]` / `SHR RCX,0x20` at `0x141db92c9` (the qword at header `0x08`; only its high dword, `dwHeight`, is used) |
| `0x10` | `dwWidth` | `MOVZX EAX,word ptr [RBP + -0x38]` at `0x141db92d1` |
| `0x18` | `dwDepth` | `CMP dword ptr [RBP + -0x30],ECX` / `CMOVG` at `0x141db92e3` |
| `0x1C` | `dwMipMapCount` | `MOV RAX,[RBP + -0x30]` / `SHR RAX,0x20` / `CMOVG` at `0x141db92f7..0x141db9306` |
| `0x50` | `ddspf.dwFlags` | `MOV ECX,dword ptr [RBP + 0x8]` / `TEST CL,0x4` at `0x141db9365` |
| `0x54` | `ddspf.dwFourCC` | `CMP R8D,0x30315844` at `0x141db9398`, `0x141db9371/0x141db9384/0x141db938e/0x141db93a1/0x141db93ae/0x141db95d8/0x141db95e1` |
| `0x58` | `ddspf.dwRGBBitCount` | `MOV EAX,dword ptr [RBP + 0x10]` / `CMP EAX,0x20` at `0x141db95fe` |
| `0x70` | `dwCaps2` | `TEST dword ptr [RBP + 0x28],0x200000` and `,0x200` at `0x141db927c` / `0x141db928a` |

plus, when `dwFourCC == 'DX10'` (`CMP R8D,0x30315844` / `JNZ` at `0x141db91f6`), four more:

| DX10 offset | field | proof |
|---|---|---|
| `0x80` | `dxgiFormat` | `MOV EAX,dword ptr [RBP + 0x38]` at `0x141db93c8` |
| `0x84` | `resourceDimension` | `MOVQ RAX,XMM0` / `SHR RAX,0x20` / `SUB EAX,EDX` at `0x141db9221..0x141db923e` |
| `0x88` | `miscFlag` | `TEST byte ptr [RBP + 0x40],R10B` with `R10D = 4` at `0x141db926b` |
| `0x8C` | `arraySize` | `MOV R9,qword ptr [RBP + 0x40]` / `SHR R9,0x20` at `0x141db922e` |

**Never read** — this is the part that matters for a reader that is stricter than the engine:

* `DDS_HEADER.dwSize` (`0x04`) — no instruction reads `[RBP + -0x44]`.
* `DDS_HEADER.dwFlags` (`0x08`) — only the high dword of that qword is used, which is `dwHeight`.
  So there is **no `DDSD_DEPTH` test** and no `DDSD_MIPMAPCOUNT` test.
* `DDS_HEADER.dwPitchOrLinearSize` (`0x14`) — no instruction reads `[RBP + -0x34]`. Sizes are
  derived from the format instead (see §5).
* `ddspf.dwSize` (`0x4C`) — no instruction reads `[RBP + 0x4]`.
* `ddspf.dwRBitMask` / `dwGBitMask` / `dwBBitMask` / `dwABitMask` (`0x5C..0x68`).
* `dwCaps` (`0x6C`), `dwCaps3`, `dwCaps4`.
* `DDS_HEADER_DXT10.miscFlags2` (`0x90`) — stored at `[RBP + 0x48]` by `0x141db920b` and read by
  nothing. There is therefore no alpha-mode / premultiply handling anywhere in the loader.

A stream that does not start with `'DDS '` is not rejected: `0x141db90fd` jumps to `0x141db96ad`,
which calls the rdsdk picture loader `0x141fa3650` and returns its verdict. So the loader is
"a picture loader that special-cases DDS", not a DDS loader.

---

## 3. The format table

`0x141db9090` branches on `DDPF_FOURCC` first (`TEST CL,0x4` / `JZ 0x141db95fe` at
`0x141db9368`). Both branches are reproduced exactly by `DdsHeader.EngineFormatOf`
(`src\IslandEditor.Dds\DdsHeader.cs`).

### 3.1 With `DDPF_FOURCC` set — `dwFourCC` decides

| `dwFourCC` | engine format | DXGI the engine then creates | case address |
|---|---|---|---|
| `'DXT1'` | `0x21` | 71 `BC1_UNORM` | `0x141db953e` |
| `'DXT3'` | `0x23` | 74 `BC2_UNORM` | `0x141db93bb` |
| `'DXT5'` | `0x25` | 77 `BC3_UNORM` | `0x141db95c0` |
| `'BC4U'` | `0x27` | 80 `BC4_UNORM` | `0x141db95f4` |
| `'BC5U'` | `0x28` | 83 `BC5_UNORM` | `0x141db95ea` |
| `0x00000071` (a *number*, not text) | `0x1b` | 10 `R16G16B16A16_FLOAT` | `0x141db95b3` |
| `0x00000074` (a *number*) | `0x1d` | 2 `R32G32B32A32_FLOAT` | `0x141db95a6` |
| `'DX10'` | the switch in §3.3 | | `0x141db9398` |
| anything else | `0` — refused | | `0x141db9642` |

`0x71` is `113` = `D3DFMT_A16B16G16R16F` and `0x74` is `116` = `D3DFMT_A32B32G32R32F`
(`d3d9types.h`), written as a D3DFORMAT number instead of four printable characters. This is why a
fourCC-only reader prints the 17 shipped files as **`q`** and **`t`**: `0x71` as ASCII is
`"q\0\0\0"`. The engine's own parser treats the field as a number here, so our
`DdsFormatFamily.D3dFormatNumber` branch is not a guess — it is the behaviour the exe implements.
`'DXT2'` and `'DXT4'` (premultiplied BC1/BC3) have **no** case and are refused.

### 3.2 With `DDPF_FOURCC` clear — `ddspf.dwFlags` compared **for equality** and `dwRGBBitCount`

| `ddspf.dwFlags` | `dwRGBBitCount` | engine format | DXGI | proof |
|---|---|---|---|---|
| `0x41` (`RGB\|ALPHAPIXELS`) | 32 | `0x06` | 28 `R8G8B8A8_UNORM` | `CMP ECX,0x41` / `CMP EAX,0x20` at `0x141db9601..0x141db960b` |
| `0x40` (`RGB`) | 32 | `0x05` | 88 `B8G8R8X8_UNORM` | `CMP ECX,0x40` / `CMP EAX,0x20` at `0x141db9612..0x141db961c` |
| `0x40` | 24 | `0x0d` | 88 `B8G8R8X8_UNORM` | `CMP EAX,0x18` at `0x141db9623..0x141db9628` |
| any | 8 | `0x0b` | 61 `R8_UNORM` | `CMP EAX,0x8` at `0x141db9633..0x141db9638` |
| any other | any | `0` — refused | | `0x141db9642` |

The channel masks are not consulted at all. A legacy 32-bpp file is `R8G8B8A8_UNORM` whatever
`dwRBitMask` says, and an 8-bpp file is `R8_UNORM` whatever the mask says.

### 3.3 `'DX10'` — the `dxgiFormat` switch

All 41 accepted values, taken from the jump table itself (byte index at `0x141db9a80`, case offsets
at `0x141db99d8`), not from a summary:

| DXGI | name (`dxgiformat.h`) | engine fmt | case | | DXGI | name | engine fmt | case |
|---:|---|---:|---|---|---:|---|---:|---|
| 2 | `R32G32B32A32_FLOAT` | `0x1d` | `0x141db95a6` | | 56 | `R16_UNORM` | `0x11` | `0x141db9488` |
| 3 | `R32G32B32A32_UINT` | `0x1e` | `0x141db9517` | | 57 | `R16_UINT` | `0x13` | `0x141db94a2` |
| 6 | `R32G32B32_FLOAT` | `0x19` | `0x141db94f0` | | 61 | `R8_UNORM` | `0x0b` | `0x141db9638` |
| 7 | `R32G32B32_UINT` | `0x1a` | `0x141db94fd` | | 65 | `A8_UNORM` | `0x0a` | `0x141db9454` |
| 10 | `R16G16B16A16_FLOAT` | `0x1b` | `0x141db95b3` | | 71 | `BC1_UNORM` | `0x21` | `0x141db953e` |
| 12 | `R16G16B16A16_UINT` | `0x1c` | `0x141db950a` | | 72 | `BC1_UNORM_SRGB` | `0x22` | `0x141db954b` |
| 16 | `R32G32_FLOAT` | `0x17` | `0x141db94d6` | | 74 | `BC2_UNORM` | `0x23` | `0x141db93bb` |
| 17 | `R32G32_UINT` | `0x18` | `0x141db94e3` | | 75 | `BC2_UNORM_SRGB` | `0x24` | `0x141db9558` |
| 20 | `D32_FLOAT_S8X24_UINT` | `0x03` | `0x141db940c` | | 77 | `BC3_UNORM` | `0x25` | `0x141db95c0` |
| 24 | `R10G10B10A2_UNORM` | `0x1f` | `0x141db9524` | | 78 | `BC3_UNORM_SRGB` | `0x26` | `0x141db9565` |
| 26 | `R11G11B10_FLOAT` | `0x20` | `0x141db9531` | | 80 | `BC4_UNORM` | `0x27` | `0x141db95f4` |
| 28 | `R8G8B8A8_UNORM` | `0x06` | `0x141db960b` | | 83 | `BC5_UNORM` | `0x28` | `0x141db95ea` |
| 29 | `R8G8B8A8_UNORM_SRGB` | `0x08` | `0x141db943a` | | 85 | `B5G6R5_UNORM` | `0x0e` | `0x141db946e` |
| 34 | `R16G16_FLOAT` | `0x16` | `0x141db94c9` | | 87 | `B8G8R8A8_UNORM` | `0x09` | `0x141db9447` |
| 40 | `D32_FLOAT` | `0x04` | `0x141db941a` | | 88 | `B8G8R8X8_UNORM` | `0x05`/`0x0d` | `0x141db9424` |
| 41 | `R32_FLOAT` | `0x14` | `0x141db94af` | | 95 | `BC6H_UF16` | `0x29` | `0x141db9572` |
| 42 | `R32_UINT` | `0x15` | `0x141db94bc` | | 96 | `BC6H_SF16` | `0x2a` | `0x141db957f` |
| 45 | `D24_UNORM_S8_UINT` | `0x02` | `0x141db93ff` | | 98 | `BC7_UNORM` | `0x2b` | `0x141db958c` |
| 46 | `R24_UNORM_X8_TYPELESS` | `0x0f` | `0x141db947b` | | 99 | `BC7_UNORM_SRGB` | `0x2c` | `0x141db9599` |
| 49 | `R8G8_UNORM` | `0x0c` | `0x141db9461` | | | | | |
| 54 | `R16_FLOAT` | `0x12` | `0x141db9495` | | | | | |
| 55 | `D16_UNORM` | `0x01` | `0x141db93f2` | | | | | |

Refused: every `*_TYPELESS`, `*_SINT`, `*_SNORM`, `BC4_SNORM`, `BC5_SNORM`, `R1_UNORM`,
`R9G9B9E5_SHAREDEXP`, `B8G8R8A8_UNORM_SRGB` (91), `B8G8R8X8_UNORM_SRGB` (93), and everything ≥ 100.

### 3.4 Closure check — the numbering is the engine's, not ours

`0x1451f5920` (engine → DXGI) is the inverse of the switch for all 41 accepted values. Every one
round-trips unchanged: `2→0x1d→2`, `28→0x06→28`, `29→0x08→29`, `71→0x21→71`, `72→0x22→72`,
`98→0x2b→98`, `99→0x2c→99`, and so on. Two engine formats share `88` (`0x05` for 32-bpp, `0x0d`
for 24-bpp), which is the only many-to-one entry. That closure is what makes the reader's DXGI
numbering checkable rather than asserted.

### 3.5 The "DXGI 16/65" correction, verified

`DdsFormatTables.Dxgi` says `[16] = R32G32_FLOAT` and `[65] = A8_UNORM`. Both numbers are real
members of the engine's accepted set, and both are reachable from the jump table:

* **16** → `0x141db94d6` (`MOV dword ptr [RSP + 0x48],0x17` at `0x141db94d6`), engine format `0x17`,
  and `0x1451f5920[0x17] = 16` (dumped: entry 23 of the table).
* **65** → `0x141db9454` (`MOV dword ptr [RSP + 0x48],0xa` at `0x141db9454`), engine format `0x0a`,
  and `0x1451f5920[0x0a] = 65` (dumped: entry 10).

The names come from `dxgiformat.h`, which the exe does not contain; what the exe proves is the
*position* in the enum, and it corroborates it structurally: the engine accepts exactly the
`FLOAT`/`UINT` pair of each float family (`2/3`, `6/7`, `10/12`, `16/17`) and never the `TYPELESS`,
`UNORM` or `SINT` member. And its own table keeps `61 R8_UNORM` at engine `0x0b`, `65` at `0x0a` and
`62 R8_UINT` at `0x10` — three different formats at three different engine slots, which only fits the
published enum if 65 is the alpha-only member that follows `64 R8_SINT` rather than a shifted
`R8_*` member.

Neither value appears in the shipped corpus, so this correction changes no classification — it only
stops a wrong name from being printed.

---

## 4. sRGB: a property of the format, decided by the file

The engine never decides sRGB from the *use* of the texture; the DXGI value in the header decides,
and the decision survives into the `D3D12_RESOURCE_DESC` unchanged, because `0x1451f5920` is a pure
relabel (it does not fold an sRGB flag into anything).

* sRGB formats the parser accepts: `29 R8G8B8A8_UNORM_SRGB` → `0x08`, `72 BC1_UNORM_SRGB` → `0x22`,
  `75 BC2_UNORM_SRGB` → `0x24`, `78 BC3_UNORM_SRGB` → `0x26`, `99 BC7_UNORM_SRGB` → `0x2c`.
  Their linear twins are *different* engine formats (`28`→`0x06`, `71`→`0x21`, `74`→`0x23`,
  `77`→`0x25`, `98`→`0x2b`), so the distinction is carried in the format itself.
* **Every legacy fourCC DDS is linear.** `'DXT1'` → `0x21` (`0x141db953e`), `'DXT3'` → `0x23`
  (`0x141db93bb`), `'DXT5'` → `0x25` (`0x141db95c0`) — the `_UNORM` members, never `_SRGB`. The only
  route to an sRGB texture is a `DX10` header naming one of the five values above.
* No sRGB decision exists outside the format: there is no `miscFlags2` read (§2), and nothing in the
  loader converts a format to or from its sRGB twin — `0x1451f5920` maps `0x06`→28 and `0x08`→29,
  i.e. it preserves the distinction instead of collapsing it.

Consequence for the shipped corpus: **87,594 of the 87,596 `BC7` files are `BC7_UNORM` (98, linear)
and only 2 are `BC7_UNORM_SRGB`.** The viewer's terrain shader converts to linear itself
(`Dx12Viewer.cs:173` `float3 albedo = pow(max(albedoSrgb, 0.0f), 2.2f);`, citing
`functions.fxh` `GammaToLinear`), which matches the engine for the 87,594 linear files: the format
does no conversion and the shader does all of it. For the 2 sRGB files the hardware would convert
*and* the shader would convert again — see the UNKNOWN list.

---

## 5. Mip chain, array, depth, cube

| what | the engine's rule | proof |
|---|---|---|
| **mip count** | `max(1, dwMipMapCount)`, no `DDSD_MIPMAPCOUNT` test; stored in bits 0..9 of the descriptor | `MOV ECX,0x1` / `CMP EAX,ECX` / `CMOVG ECX,EAX` at `0x141db92ff..0x141db9306`, then `AND ECX,0x3ff` at `0x141db9314` |
| **depth** | `max(1, dwDepth)`, no `DDSD_DEPTH` test | `MOV ECX,0x1` / `CMP [RBP + -0x30],ECX` / `CMOVG` at `0x141db92e3` |
| **array size** | from `DDS_HEADER_DXT10.arraySize`; `0` becomes `1`, except for a cube where `0` becomes `6` | `MOV R11D,0x6` / `CMP EDX,R13D` (`R13D` = 5, cube) / `CMOVZ R9D,R11D` at `0x141db9324..0x141db9338` |
| **type, DX10** | `resourceDimension` 2 → 1D (`arraySize>1` → 1D array), 3 → 2D (`arraySize>1` → 2D array), 4 → 3D; `miscFlag & 4` (`TEXTURECUBE`) overrides to cube | `0x141db9221..0x141db9268` and `TEST byte ptr [RBP + 0x40],R10B` at `0x141db926b` |
| **type, legacy** | 2D unless `dwCaps2 & 0x200000` (`VOLUME`) → 3D or `dwCaps2 & 0x200` (`CUBEMAP`) → cube; no array support | `0x141db9279..0x141db9295` |
| **cube must be square and have 6 faces** | `type==5` requires `arraySize==6` and `width==height`, else the resource is refused | `case 5:` in `0x141d67d10`: `if (*(short *)((longlong)param_2 + 0x1e) != 6) return 0;` then `if (*(uint *)(param_2 + 3) >> 0x10 != (*(uint *)(param_2 + 3) & 0xffff)) return 0;` |
| **array types need ≥ 2 slices** | type 1 and 3 require `arraySize >= 2`, types 0/2/4 require exactly 1 | `case 1: case 3: if (*(ushort *)((longlong)param_2 + 0x1e) < 2) return 0;` / `case 0: case 2: case 4: if (… != 1) return 0;` |
| **payload** | `header + 0x80` (and `+ 0x14` more for DX10); remaining bytes = `length - 0x80` (`- 0x94` for DX10). No per-mip offset table is built. | `LEA R14,[RCX + 0x80]` at `0x141db91d7`, `LEA R15D,[R9 + -0x80]` at `0x141db91e2`, `ADD R14,0x14` at `0x141db920e`, `LEA R15D,[R9 + -0x94]` at `0x141db9216` |
| **subresources** | `mipCount × (arraySize or depth)` — one contiguous stream per slice, mip 0 first | `(*(ushort *)(param_1 + 0x17) & 0x3ff) * sVar4` in `0x141d68220` |
| **block size** | for a block format the resource is refused unless width and height are exact multiples of the block size | `if (((int)((ulonglong)uVar8 % uVar6) != 0) \|\| (uVar4 % uVar6 != 0)) { log; return 0; }` in `0x141db9af0` |
| **`dwPitchOrLinearSize`** | never read; the copy footprint comes from the format | §2 |

So the mip chain is `dwMipMapCount` entries, each slice contiguous, mip 0 first, with no size field
to cross-check against. A reader that wants to validate a file must compute the chain itself.

### 5b. The engine computes that chain in `0x141dba550` (2026-11-08)

The loader calls it from `0x141db9090` at `0x141db967d`, guarded by

```c
if ((var_148_1 >> 96) & 1 && (*(uint8_t*)(arg1 + 0xcc) & 5) == 1)
    sub_141dba550(engineFormat, rdi);
```

and it does precisely what the paragraph above asks of a reader:

```c
mips = *(uint32_t*)(out + 0x24) & 0x3ff;            // the packed mip count
if (mips < 2) { /* nothing to reduce */ return; }
dxgi = UNK_1451f5920[engineFormat];                 // inverse map: engine enum -> DXGI
bpp  = UNK_1451f2910[dxgi];                         // per-format width/block term
blk  = UNK_1451f2b20[dxgi];                         // per-format height/block term
```

So the two per-format tables at `0x1451f2910` and `0x1451f2b20`, indexed by DXGI format, are the
engine's own block/texel size terms, and `0x1451f5920` (engine enum → DXGI, already recorded in §1)
is what joins the two. **A validating reader should follow the same route** rather than trusting
`dwPitchOrLinearSize`, which §5 records as never read.

**Also settled: the `0x1451ec120` lookup is an identity table.** In `0x141db9090` the dimension code
is turned into the descriptor's first dword through `UNK_1451ec120[dimension]`; the table reads
`0..6 → 0..6` (index 7 is unrelated data). It decodes nothing — the dimension code already *is* the
value. Do not spend time hunting a meaning for it.

---

## 6. Channel swizzle and premultiply

**None.** There is no swizzle step and no premultiply step in the loader:

* the format lookup `0x1451f5920` is a pure relabel — `0x21`→71, `0x22`→72, … — so no channel order
  is changed between the file and the resource;
* `miscFlags2` is written and never read (`0x141db920b`, §2), so `DDS_ALPHA_MODE_PREMULTIPLIED` is
  ignored;
* the descriptor the parser writes back (`0x141db9646..0x141db965b`) contains only
  payload pointer, payload length, width/height, type, format, mip/depth/array and flags — no
  swizzle field exists to set.

The visible consequence is in §8: for the 3 shipped files whose masks say `B8G8R8A8`, the engine
still creates `R8G8B8A8_UNORM`, so the engine's own sampling has red and blue exchanged relative to
what the file's masks describe.

---

## 7. What the corpus contains

`tools\DdsAudit.exe "<game>"` over the live index (`file.db` v3, 442,067 files, 38 archives):

```
.dds files: 160,374, 39,222,297,477 bytes, 0 unreadable
  DX10 BC7_UNORM +mips          87,564  28,652,383,744 B  4..12288  4..4608
  DXT1 +1 mip                   69,658   9,139,129,600 B  512..512  512..512
  DXT1 +mips                     2,562   1,001,287,928 B  16..4096  16..4096
  BC4U +mips                       423     151,447,944 B  128..2048  128..2048
  DXT5 +mips                        62     112,730,944 B  32..2048  16..2048
  DX10 BC7_UNORM +1 mip             30      21,547,432 B  4..2048  4..2048
  uncompressed 32 bpp +1 mip        22       1,182,192 B  8..2140  8..128
  DXT5 +1 mip                       17       1,091,712 B  32..256  32..256
  q +mips                            6      21,015,896 B  64..256  64..256
  uncompressed 8 bpp +mips           5       3,457,197 B  16..1024  64..1024
  q +1 mip                           5          62,080 B  16..16  16..16
  t +1 mip                           4      25,166,336 B  256..256  256..256
  uncompressed 8 bpp +1 mip          3         132,480 B  32..256  32..256
  uncompressed 32 bpp +mips          3      24,114,900 B  256..2048  256..2048
  DX10 BC7_UNORM_SRGB +mips          2          54,856 B  64..128  64..128
  t +mips                            2      41,943,232 B  256..512  256..512
  DX10 R8G8_UNORM +1 mip             2          24,872 B  32..64  128..128
  DX10 BC6H_SF16 +1 mip              2      25,166,120 B  512..512  512..512
  DX10 #34 +mips                     1         349,672 B  256..256  256..256
  DX10 R8G8B8A8_UNORM +1 mip         1           8,340 B  32..32  32..32
```

`q` and `t` are the D3DFORMAT-number files from §3.1 — `DdsAudit` reads fourCC as text only, so it
prints the ASCII of the number. `src\IslandEditor.Dds` (`DdsReader`) names them properly and also
detects the cube bit, which is the same 160,374 files:

```
  DX10 BC7_UNORM                            87,594  28,673,931,176 B
  DXT1                                      72,220  10,140,417,528 B
  BC4U                                         423     151,447,944 B
  DXT5                                          76      13,158,496 B
  uncompressed R8G8B8A8_UNORM                   22      23,534,064 B
  D3DFORMAT 113 D3DFMT_A16B16G16R16F cube       10      21,034,160 B
  uncompressed L8_UNORM                          6       3,458,349 B
  D3DFORMAT 116 D3DFMT_A32B32G32R32F cube        6      67,109,568 B
  uncompressed B8G8R8A8_UNORM                    3       1,763,028 B
  DXT5 cube                                      3     100,664,160 B
  DX10 BC7_UNORM_SRGB                            2          54,856 B
  DX10 R8G8_UNORM                                2          24,872 B
  uncompressed A8_UNORM                          2         131,328 B
  DX10 BC6H_SF16                                 2      25,166,120 B
  DX10 R16G16_FLOAT                              1         349,672 B
  DX10 R8G8B8A8_UNORM                            1           8,340 B
  D3DFORMAT 113 D3DFMT_A16B16G16R16F             1          43,816 B
```

**Every one of the 17 variants is accepted by the engine.** `DdsReader --dump` on the smallest
file of each variant, after the change in §9:

```
DX10 BC7_UNORM                             format 0x2B -> DXGI 98 BC7_UNORM   (accepted)  (0x141db9090 case 0x141db958c)
DXT1                                       format 0x21 -> DXGI 71 BC1_UNORM   (accepted)
BC4U                                       format 0x27 -> DXGI 80 BC4_UNORM   (accepted)
DXT5                                       format 0x25 -> DXGI 77 BC3_UNORM   (accepted)
uncompressed R8G8B8A8_UNORM                format 0x06 -> DXGI 28 R8G8B8A8_UNORM   (accepted)
D3DFORMAT 113 D3DFMT_A16B16G16R16F cube    format 0x1B -> DXGI 10 R16G16B16A16_FLOAT   (accepted)
uncompressed L8_UNORM                      format 0x0B -> DXGI 61 R8_UNORM   (accepted)
D3DFORMAT 116 D3DFMT_A32B32G32R32F cube    format 0x1D -> DXGI 2 R32G32B32A32_FLOAT   (accepted)
uncompressed B8G8R8A8_UNORM                format 0x06 -> DXGI 28 R8G8B8A8_UNORM   (accepted)
DXT5 cube                                  format 0x25 -> DXGI 77 BC3_UNORM   (accepted)
DX10 BC7_UNORM_SRGB                        format 0x2C -> DXGI 99 BC7_UNORM_SRGB   (accepted)  (0x141db9090 case 0x141db9599)
DX10 R8G8_UNORM                            format 0x0C -> DXGI 49 R8G8_UNORM   (accepted)  (0x141db9090 case 0x141db9461)
uncompressed A8_UNORM                      format 0x0B -> DXGI 61 R8_UNORM   (accepted)
DX10 BC6H_SF16                             format 0x2A -> DXGI 96 BC6H_SF16   (accepted)  (0x141db9090 case 0x141db957f)
DX10 R16G16_FLOAT                          format 0x16 -> DXGI 34 R16G16_FLOAT   (accepted)  (0x141db9090 case 0x141db94c9)
DX10 R8G8B8A8_UNORM                        format 0x06 -> DXGI 28 R8G8B8A8_UNORM   (accepted)  (0x141db9090 case 0x141db960b)
D3DFORMAT 113 D3DFMT_A16B16G16R16F         format 0x1B -> DXGI 10 R16G16B16A16_FLOAT   (accepted)
```

(The `case` suffix appears only for a `DX10` header, where the switch case exists by value; the legacy
fourCC and bit-count branches have their own fixed addresses in §3.1 and §3.2.)

There are **4 volume textures and 3 texture arrays**, all of them inside the engine's rules:

```
volume  256x256x16  mips=1  DXT5                      data/graphics/effects/environment/rainsplash2_bump.dds
volume  64x64x64    mips=7  uncompressed L8_UNORM     data/graphics/effects/noise/noise_3d.dds
volume  512x512x48  mips=1  DX10 BC6H_SF16            data/graphics/effects/water/waves_small_xz.dds
volume  512x512x48  mips=1  DX10 BC6H_SF16            data/graphics/effects/water/waves_small_y.dds
array   128x128 x2  mips=5  DX10 BC7_UNORM_SRGB       data/graphics/effects/damage/damage_interior_diff_0.dds
array   64x64   x2  mips=5  DX10 BC7_UNORM_SRGB       data/graphics/effects/damage/damage_interior_diff_1.dds
array   32x32   x2  mips=1  DX10 R8G8B8A8_UNORM       data/graphics/effects/damage/damage_interior_diff_2.dds
```

All 4 volumes carry `dwCaps2 & 0x00200000` (`VOLUME`) **and** `dwFlags & 0x00800000` (`DDSD_DEPTH`)
— e.g. `rainsplash2_bump.dds` has `dwFlags 0x00801007`, `dwDepth 16`, `dwCaps2 0x00200000`, and
`waves_small_xz.dds` has `resourceDimension 4 (TEXTURE3D)`. All 3 arrays are DX10 2D with
`arraySize 2`, which is the `type 3` case that requires `>= 2` slices. Every shipped cube (19 files:
3 `DXT5 cube`, 10 `D3DFORMAT 113 … cube`, 6 `D3DFORMAT 116 … cube`) is a *legacy* cube, detected
through `dwCaps2 & 0x200`; no shipped file is a DX10 cube.

---

## 8. Reader vs engine: what differs, and why it was left alone

Our reader is correct on all 160,374 files: 0 unreadable, 0 not found, 0 refused by the engine. The
differences below are places where the engine is *looser* than the published layout, or where it
ignores a field the file fills in. Items 1-3 cannot be reached by a shipped file; items 4-5 can, on
5 files, and are documented instead of silently changed. Each is cited in the code.

| # | our reader | the engine | reachable? |
|---|---|---|---|
| 1 | rejects `dwSize != 124` and `ddspf.dwSize != 32` | never reads either field (§2) | no — all 160,374 pass |
| 2 | `dwDepth` only counts when `DDSD_DEPTH` is set | reads `dwDepth` unconditionally, `max(1,·)` | no — all 4 volume files set `DDSD_DEPTH` |
| 3 | `ArraySize` is `1` when `arraySize == 0` | `1`, or `6` for a cube | no — every shipped cube is legacy (caps2), and the 3 arrays declare `2` |
| 4 | names a legacy 32-bpp file from its masks (`B8G8R8A8_UNORM` for 3 files) and an 8-bpp alpha-only file as `A8_UNORM` (2 files) | ignores the masks: 32-bpp is always `R8G8B8A8_UNORM`, 8-bpp always `R8_UNORM` | **yes — 5 files** |
| 5 | `DdsTexture.Decode` honours the masks when it expands those 5 files | the engine samples them with the format from §3.2 | **yes — 5 files** |

Item 4 is now *reported*: `DdsHeader.EngineFormat` / `EngineDxgiFormat` state what the engine will
build, so the divergence is visible instead of implied (the `--dump` output above shows
`uncompressed B8G8R8A8_UNORM` next to `-> DXGI 28 R8G8B8A8_UNORM`).

Item 5 was deliberately **not** changed. The file's masks are file data; the engine's decision to
ignore them is an engine rule that produces a red/blue exchange on
`data/graphics/effects/environment/rainsplash.dds` and reads the alpha of
`data/graphics/effects/water/coast_waves.dds` as red. Copying that into the viewer would make the
viewer match the engine's sampling, but it is a behaviour change on 5 files with no screenshot that
covers them, so it stays a documented divergence with the address attached rather than a silent
edit. `DdsTexture.DecodeUncompressed` carries the citation.

---

## 9. What changed in the code

**`src\IslandEditor.Dds\DdsFormatTables.cs`** — added the engine's own vocabulary next to the
published one:

* `EngineAcceptsDxgi` — the 41 `dxgiFormat` values the DX10 switch accepts, each with its engine
  format and the address of the case that produces it (from the jump table at `0x141db99d8` /
  `0x141db9a80`).
* `EngineFormatToDxgi` — `DAT_1451f5920` dumped as 0x2d dwords.
* `EngineAccepts`, `EngineDxgi`, `EngineFormatCase`.

**`src\IslandEditor.Dds\DdsHeader.cs`**:

* `EngineFormat`, `EngineAccepts`, `EngineDxgiFormat` — the engine's answer for any header.
* `EngineFormatOf` — the engine's format decision reproduced branch for branch (§3.1, §3.2, §3.3),
  including the `0x71`/`0x74` D3DFORMAT-number cases and the "masks are ignored" uncompressed rules.
* `Describe()` prints `engine  format 0x2B -> DXGI 98 BC7_UNORM   (accepted)  (0x141db9090 case
  0x141db958c)` or `engine  REFUSED: …`, so `DdsReader --dump <path>` shows the engine's verdict and
  the address that produced it.
* Comments citing `0x141db90f7`, `0x141db9179`, `0x141db92e3`, `0x141db92ff`, `0x141db926b`,
  `0x141db928a` next to the fields they govern.

No behaviour changed: the format name, the family, the cube flag and the block-compressed flag are
computed exactly as before. The histogram in §7 is byte-identical before and after the change.

**`src\IslandEditor.Viewer\Assets\DdsTexture.cs`** — comment only: `DecodeUncompressed` now carries the
addresses for the engine's mask-ignoring rule (§3.2) and points at §8 of this document. No behaviour
changed.

**`src\IslandEditor.Viewer\Assets\GpuTextureDecode.cs`** — comment only: the class summary now says
`CreateResource` *passes* `(&DAT_1451f5920)[format]` to `CreateTexture` (it does not write the
`D3D12_RESOURCE_DESC` itself) and that the table is a pure relabel, so an sRGB format stays sRGB.
The block-byte switch and the sampler draw are untouched: the exe proves no swizzle, no premultiply
and no mip-count reinterpretation that they would have to apply.

---

## 10. Verification

* `DdsReader` over the live index: **160,374 `.dds`, 39,222,297,477 bytes, 0 unreadable, 0 not
  found**, histogram as in §7 (unchanged by the edit), and all 17 variants accepted by the engine.
* `IslandViewer "<game>" moderate_3rdparty06_01 --screenshot …`, built fresh into
  `%TEMP%\opencode\annore\viewer_dds`:
  **`props 99 GPU mesh(es), 40/40 diffuse texture(s), 93,426 vertices`** — the texture count is
  intact.
* The pixel metric in that build is **645,026/921,600 (70.0 %)**, not the 902,025 recorded in
  `docs\anno1800\reference\testings\VISUAL-TEST.md`. This is not a texture-path result and cannot be: the Viewer
  does not reference `IslandEditor.Dds` at all (`IslandEditor.Viewer.csproj` references only
  `IslandEditor.Core`, `IslandEditor.Formats`, `IslandEditor.Sequence`), and no `IslandEditor.Dds.dll`
  or `DdsReader.dll` exists in the fresh output directory. Every *input* line of the run is identical
  to the recorded baseline (`VISUAL-TEST.md:53-119`) — terrain pages, material map, tint atlas, water
  colour, prop count, residency — except that the material-diffuse line now reads
  `albedo 28/28 material diffuse(s) sampled` where the baseline says `28/37`, another in-flight change
  in the same tree. So the geometry and the textures are the same and only the framing
  of the frame differs: the current camera shows the water plane's horizon, so the clear-colour sky
  occupies the top 276,574 px (30 %) of the image, while the recorded frame was framed inside the
  water. The recorded PNG additionally contains the debug-log overlay, which a `--screenshot` run does
  not draw (`Dx12Viewer.cs:1257` returns when `!_logVisible`), so the two numbers were never measuring
  the same frame. Reported as an observation, not fixed: `Dx12Viewer.cs`, `Camera.cs` and `Terrain.cs`
  are outside this scope, and the tree was being edited by other agents while this work ran.

---

## 11. UNKNOWN

1. **Shader permutation for sRGB textures.** Whether the engine picks a different shader for the 2
   `BC7_UNORM_SRGB` files. The resource is `DXGI_FORMAT 99` (`0x2c`, `0x141db9599`), so the hardware
   decodes sRGB on sample; the shipped terrain shader also applies `GammaToLinear`
   (`Dx12Viewer.cs:171-173`, citing `functions.fxh`). Whether that double conversion happens in the
   game is not established here — it needs the terrain pixel shader's `t*` binding and its
   permutation key, which is the shader agent's scope, not the DDS reader's.
2. **The 2 `A8_UNORM` 8-bpp files.** The masks say alpha only (`A=0x000000FF`), the engine builds
   `R8_UNORM` (`0x0b`). Whether the shader reads `.a` or `.r` for `coast_waves.dds` is not
   established.
3. **The 3 `B8G8R8A8` files.** The engine will sample them with red and blue exchanged relative to
   their masks. Not verified against a reference image; no shipped document states the intended
   order.
4. **The block-size derivation inside `ValidateDesc`.** `0x141db9af0` starts from 32 and halves
   through 16/8/4 using per-object flags at `+0x38..+0x3c` and a global at `DAT_1462bc750 + 0x48`.
   Only the *effect* is established (a block texture is refused unless both dimensions divide by the
   block size); the mapping from those flags to "8 bytes for BC1, 16 for BC2/BC3" was not traced to
   a named constant.
5. **`DDS_HEADER_DXT10.miscFlags2` semantics.** The engine never reads it. Whether Anno ever writes
   `DDS_ALPHA_MODE_PREMULTIPLIED` into a shipped file is not established (our reader does not read it
   either, so nothing depends on it).
6. **The non-DDS picture path.** `0x141fa3650` is called for a stream without the magic, but no
   shipped `.dds` reaches it, so what it accepts (PNG? TGA?) was not decompiled — it is outside the
   texture-format question and would only matter for a non-DDS page.
7. **`dwCaps2` face-completeness bits** (`DDSCAPS2_CUBEMAP_POSITIVEX` … `NEGATIVEX`). The engine only
   checks `dwCaps2 & 0x200` plus, at resource time, `arraySize == 6` and squareness. Whether a
   partial-face cube would be accepted was not tested — no shipped file is a partial cube.
