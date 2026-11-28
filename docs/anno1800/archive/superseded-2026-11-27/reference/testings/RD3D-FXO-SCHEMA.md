# RD3D `.fxo` effect-document schema — `Anno1800.exe`

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Ghidra 12.2, project `C:\Users\vadim\AppData\Local\Temp\opencode\annore\ghproj_fxo` (program
`Anno1800.exe`), read-only. Raw decompilations: `RD3D-FXO-SCHEMA-DECOMPILED.txt` (same folder).

Scope of this document: the **effect-file (`.fxo`) document schema** — every element/attribute name
the engine reads or writes, with the address of the literal, and the per-render-target format
declaration. C++ class names are not asserted (no usable MSVC RTTI); functions are referred to by
address.

---

## 0. Result in one paragraph

The `.fxo` is a FileDB-v3 tree serialised by a small hand-written object walker. Every object
writes its own `Name` attribute first, then its fields, then its child lists. The root object is
`EffectFile`; the render-target declaration lives **only** in each technique's
`RenderTargets0..RenderTargets7` slots, each of which is a 40-byte tagged union serialised as
`Type` + (`Predefined` | `DynamicColor0..7` + `DynamicDepth`). The `RTT_*` → 0..28 binding is a
**string→index enum lookup** performed by `FUN_141c43310` against the 29-entry name table at
`0x145f04be0`; the document therefore stores the *name* (`"RTT_DEFAULT"`), not the number. A
`Dynamic` slot stores explicit `EFormat` enum names from the 46-entry table at `0x145f04a70`.
**No size, mip-count or sample-count field exists anywhere in the schema** (§6).

One quirk worth knowing up front: the slot's `Type` word is itself serialised through the 29-entry
`RTT_*` table, so a written file contains `Type = "RTT_DEFAULT"` rather than `Type = 1` (§5.1).

This corrects the earlier hypothesis that `FUN_141e30890` resolves an `RTT_*` string and then asks
the effect file for a descriptor through `FUN_14009c2d0`. `FUN_141e30890` is the *technique*
serialiser; its `FUN_14009c2d0` call is the ordinary "read the `Name` string attribute" step
(§2, §3).

---

## 1. The serialisation framework (how to read every function below)

All the schema functions take `(object*, fdb*, ...)` where `fdb` is the FileDB document context.
Field layout of `fdb`, proven by the code in `FUN_141cdd660`, `FUN_141cf2d40`, `FUN_141e2b030`:

| off | type | meaning |
|---:|---|---|
| `+0x40` | `u8` | **mode**: `0` = write (serialise), non-zero = read (deserialise) |
| `+0x48` | `u16*` | current chunk type id (a `u16` used as the node kind of the next record) |
| `+0x50` | ptr | per-document string intern table (FNV-1a → `u16` id) |
| `+0x58` | ptr | output byte vector (`{begin,end}`, cursor at `+0x70`) |
| `+0x70` | `u32` | write cursor |
| `+0x74` | `u32` | attribute counter (incremented per attribute) |
| `+0x78` | `i32` | nesting depth |
| `+0x88`/`+0x90` | ptr | chunk stack base / top |

Primitives (names are mine, addresses are the entry points):

| addr | signature | meaning |
|---|---|---|
| `0x140098f20` | `FileDb_WriteTag(fdb, char* name)` | open a named chunk |
| `0x140098ec0` | `FileDb_WriteEnd(fdb)` | close chunk |
| `0x14009c350` | `FileDb_SelectChunk(fdb, u16 id)` | select child chunk by id |
| `0x140099350` | `f(fdb, char* name)` | intern `name` → `FileDb_SelectChunk` (select by name) |
| `0x14009d930` | `f(fdb, char* name, std::string* v, std::string* def)` | **string attribute** (defaulted) |
| `0x14009db90` | `f(fdb, char* name, std::string* v)` | string attribute, byte-length form |
| `0x140098810` | `f(fdb, u16 nameId, u32 len, void* data)` | **raw blob attribute by interned id** |
| `0x14009bc00` | `f(fdb, char* name, u32 len, void* data)` | raw blob attribute by name |
| `0x1400997c0` | `f(fdb, char* name, u32* v, u32 def)` | `u32` attribute |
| `0x140099680` | `f(fdb, char* name, u64* v, u64 def)` | `u64` attribute |
| `0x14009c2d0` | `void* f(fdb, u16 id)` | **string-table getter** → `{i32 len; i32 pad; char* data}` |
| `0x1400b1f40` | `u16 f(fdb, std::string* s)` | intern a name → `u16` id (`0xffffffff` = absent) |
| `0x1400b2ac0` / `0x1400b2b40` | — | hash-map find / insert |
| `0x141c43310` | `f(fdb, char* name, u32* field, char** table, u32 count)` | **enum attribute** (name ↔ index) |
| `0x140421310` | `f(fdb, char* name, vector<std::string>*)` | repeated string attribute |
| `0x141f11720` | `f(fdb, char* name, slot*)` | `WriteTag(name)` + slot serialiser (`0x141f31e80`) |

`0x14504cb43` is the shared **empty-string** literal used as the "no default" argument everywhere.

### 1.1 How an enum attribute binds a name to a number — `FUN_141c43310`

This is the single mechanism that turns `"RTT_DEFAULT"` into `1`, and `"D32F"` into `4`.

* **write** (`fdb+0x40 == 0`): if `*field < count` → emit attribute `name` whose *value* is the
  string `table[*field]`; if the index is out of range, emit nothing (returns 0).
* **read**: read attribute `name` as a string, linear `strcmp` over `count` entries
  (`FUN_14004f950`/`strcmp` loop), on match `*field = index` and return 1, otherwise return 0.

Tables used with it:

| table | addr | count | contents |
|---|---|---:|---|
| render-target names | `0x145f04be0` | `0x1d` = 29 | `RTT_BACKBUFFER … RTT_UNKNOWN` |
| pixel formats | `0x145f04a70` | `0x2e` = 46 | `EFormat` names (§5.4) |
| topology | `0x145f04710` | `0x12` = 18 | entry 0 = `PointList` |

**Consequence for tooling:** in a shipped `.fxo` these attributes hold *text*, e.g.
`RenderTargets0/Predefined = "RTT_DEFAULT"`, `RenderTargets0/DynamicColor0 = "R32G32B32A32F"`.
The numbers 0..28 and 0..45 are the *engine-side* indices of those tables, not values stored in the
file.

### 1.2 How a list is stored

Every list writer (`FUN_141cf2d40` Techniques, `FUN_141f117a0` Passes, `FUN_141cfa4b0` Shaders,
`FUN_141cfab90`/`FUN_141cfb270` state blocks, `FUN_141cfb950` resource constants,
`FUN_141cf2590` defines, `FUN_141cf2660` constant buffers) has the identical shape:

```
FileDb_WriteTag(fdb, "<ListName>")            ; or select-by-name in read mode
repeat for each element:
    write 8 bytes = (u64)current_type_id << 32   ; record header, type id in bits 32..47
    <element serialiser>                          ; writes the element's attributes
    write 8 bytes = 0                             ; record terminator
FileDb_WriteEnd(fdb)
```

Read mode: `FileDb_SelectChunk(fdb, 1)` per element, then the factory (`adapter_vtable[1]`) builds
the object and its serialiser is called. Elements are appended to a `std::vector` **in chunk
order** — nothing is re-sorted or re-keyed (§7).

The static "adapters" are 5-slot structs; slot 1 is the concrete factory, slots 0/2/3/4 are shared
(`0x141f1460` reset, `0x141f1470` next, `0x141f1480`, `0x141f1490` create-for-write):

| adapter | list | factory (slot 1) |
|---|---|---|
| `0x145209500` | Shaders | `0x141e2d1a0` |
| `0x145209348` | RenderStateBlocks | `0x141e2d200` |
| `0x145209318` | SamplerStateBlocks | (same shape) |
| `0x1452093a8` | Techniques | `0x141e2d390` |
| `0x1452093d8` | Passes | `0x141e2d330` |
| `0x1452090c0` | (Local/Global)ResourceConstants | `0x141e2eca0` |
| `0x145209378` | *ConstantBuffers | `0x141cf2660` args |

---

## 2. `FUN_141e30890` — the technique serialiser (the "key function")

`0x141e30890..0x141e312d5`. Called as the first statement of `FUN_141d4f340` (technique
serialiser, vtable `0x1451f38c0` slot 2), and tail-calls `FUN_141f117a0` at `0x141e312a0`.
The function is the **base `Serialize` of the technique object**; the object layout it walks is the
one already documented for `Techniques/*` (`+0x68 + i*0x28` = the eight render-target slots).

Faithful body (write path, `fdb+0x40 == 0`):

1. `len = *(obj+0x20); ptr = (len>0xf) ? *(obj+0x10) : obj+0x10;`
   if `len != 0` → `id = intern("Name")`; `FUN_140098810(fdb, id, len, ptr)`.
   **Writes the object's name as the `Name` attribute** (literal `0x145050348`, 4 bytes).
2. `FUN_140421310(fdb, "VertexLayout", obj+0x50)` — string list, literal `0x1451ed5c8`
   (referenced at `0x141e3119a`).
3. `FUN_141c43310(fdb, "Topology", obj+0x48, &PTR_s_PointList_145f04710, 0x12)` — enum over the
   18-entry topology table, default entry 0 = `PointList`; literal `0x1451ed540`
   (referenced at `0x141e311bc`).
4. `FUN_141f11720(fdb, "RenderTargets0", obj+0x68)`, then `RenderTargets1` `+0x90`,
   `RenderTargets2` `+0xb8`, `RenderTargets3` `+0xe0`, `RenderTargets4` `+0x108`,
   `RenderTargets5` `+0x130`, `RenderTargets6` `+0x158`, `RenderTargets7` `+0x180`
   (stride `0x28`). Literals: `RenderTargets0` `0x1452096f8` (ref `0x141e311cf`),
   `1` `0x145209708`, `2` `0x145209718`, `3` `0x145209988`, `4` `0x145209998`,
   `5` `0x1452099a8`, `6` `0x1452099b8`, `7` `0x145209950` (ref `0x141e31269`).
   Each one is `FileDb_WriteTag(name)` + `FUN_141f31e80(fdb, slot)` (§5).
5. `*(param_3+8) = obj;` then `FUN_141f117a0(fdb, …, &PTR_LAB_1452093d8, …)` —
   **`Passes`** child list (§4.2), literal `Passes` `0x145209960` (ref `0x141e312a0`).

Read path is the mirror image: intern `"Name"` → `FUN_14009c2d0(fdb, id)` → copy the returned
string into `obj+0x10`; if the attribute is missing or the id is unknown the name is left as the
literal default. `FUN_14009c2d0` is used **only** for that string read.

**What it does *not* do:** there is no `strcmp` over the 29 `RTT_*` names in this function, no call
that passes an RTT index anywhere, and no descriptor lookup. The `RTT_*` name→index conversion
happens one level down in `FUN_141c43310`, reached from `FUN_141f31e80` (§5.1). The earlier
conclusion "`FUN_141e30890` → `FUN_14009c2d0` resolves the RTT index into an effect-file
descriptor" is therefore **not supported** by the code.

---

## 3. `FUN_14009c2d0` — the FileDB string-table getter

`0x14009c2d0..0x14009c341`. `longlong f(fdb, short id)`.

```c
lVar1 = *(longlong*)(fdb + 0x90);          // current chunk frame
lVar3 = *(longlong*)(lVar1 - 8);           // cached cursor
uVar5 = *(uint*)(*(longlong*)(lVar1 - 0x10) + 0x28);   // string count of the frame
if (lVar3 == 0) lVar3 = *(longlong*)(*(longlong*)(lVar1 - 0x10) + 0x18);  // first node
for (i = 0; i < uVar5; i++) {
    lVar2 = *(longlong*)(lVar3 + 0x10);    // node payload
    if (*(short*)(lVar2 + 4) == id) {      // u16 key at payload+4
        *(longlong*)(lVar1 - 8) = *(longlong*)(lVar3 + 8);  // cache cursor
        return lVar2;                       // {i32 len; i32 pad; char* data}
    }
    lVar3 = *(longlong*)(lVar3 + 8);
    if (lVar3 == 0) lVar3 = first_node;
}
return 0;
```

* Input: the `u16` id produced by the interning map (`FUN_1400b1f40`).
* Output: pointer to a node whose `+0` is the **string length** and whose `+8` is the character
  data (`puVar4 + 2`, `*puVar4` at every call site). `0` = not found.
* The node list is `chunk_frame[-0x10]`, count at `+0x28`, first node at `+0x18`, next at `+8`,
  payload at `+0x10` — i.e. **the document's own per-chunk string table**, keyed by `u16`.
* It performs **no schema-name comparison**: it is a plain id→string lookup, used by every
  attribute reader (`FUN_14009d930`, `FUN_14009db90`, `FUN_141db3d40`, `FUN_141e2b030`,
  `FUN_141d4f340`, `FUN_141e31310`, …).

---

## 4. The document tree

`FUN_141cdd660` = `CEffectFile12::Serialize(fdb)` (`0x141cdd660..0x141cddba1`).
Write path, in emission order (read path is the same sequence with `SelectChunk`):

| # | literal | addr | call | object field |
|---:|---|---|---|---|
| — | `EffectFile` | `0x1451eacf8` (10 ch) | `FileDb_WriteTag` | root |
| 1 | `GlobalDefines` | `0x1451ec398` | `FUN_141cf2590` | `effect+0x88` |
| 2 | `LocalDefines` | `0x1451ec388` | `FUN_141cf2590` | `effect+0xa0` |
| 3 | `Shaders` | `0x1451ec3c0` | `FUN_141cfa4b0` | — |
| 4 | `RenderStateBlocks` | `0x1451ec3a8` | `FUN_141cfab90` | — |
| 5 | `SamplerStateBlocks` | `0x1451ec3d8` | `FUN_141cfb270` | — |
| 6 | `LocalResourceConstants` | `0x1451ec2b8` | `FUN_141cfb950` | `effect+0x138` |
| 7 | `GlobalResourceConstants` | `0x1451ec340` | `FUN_141cfb950` | `effect+0x120` |
| 8 | `LocalConstantBuffers` | `0x1451ec328` | `FUN_141cddbb0` (kind 0) | `effect+0x108` |
| 9 | `GlobalConstantBuffers` | `0x1451ec370` | `FUN_141cddbb0` (kind 1) | `effect+0xd8` |
| 10 | `TemplateConstantBuffers` | `0x1451ec358` | `FUN_141cddbb0` (kind 2) | `effect+0xf0` |
| 11 | `Techniques` | `0x1451ec3c8` | `FUN_141cf2d40` | — |
| — | — | — | `FileDb_WriteEnd` | |

### 4.1 Full tree

```
EffectFile                                    0x1451eacf8
├─ GlobalDefines/*                            0x1451ec398      element: FUN_141db3d40
│    Name      0x145050348   (chunk name / string)
│    Value     0x14507044c   (string, default "")
├─ LocalDefines/*                             0x1451ec388      element: FUN_141db3d40
│    Name      0x145050348
│    Value     0x14507044c
├─ Shaders/*                                  0x1451ec3c0      element: FUN_141d4e5e0 / FUN_141d2ab10
│    Name         0x145050348
│    Values       (repeated string)             ── corpus-confirmed, not re-decompiled
│    Type         0x145058714   (u32)           ── corpus-confirmed
│    NextType     0x145209778   (u32)           ── corpus-confirmed
│    SourceHash   0x1452097a0   (u64)           ── corpus-confirmed
│    ByteCodeSize 0x1451f6e90   (u32)           verified (FUN_141d4e5e0, FUN_141d2ab10)
│    ByteCode     0x1451f6ea0   (blob)          verified (FUN_141d4e5e0)
├─ RenderStateBlocks/*                        0x1451ec3a8      element serialiser: vtable slot 6
│    Name        0x145050348
│    States/*                  0x1451f8660      element: FUN_141f31db0
│        Type     0x145058714  (u32)
│        Value    0x14507044c  (4-byte blob)
├─ SamplerStateBlocks/*                       0x1451ec3d8      same shape as RenderStateBlocks
│    Name / States{ Type, Value }
├─ LocalResourceConstants/*                   0x1451ec2b8      element: FUN_141e31310
│    Name     0x145050348
│    Format   "Format"   (u32 enum, default 0x13)   ← resource *view* format
│    Type     0x145058714  (u32, at +0x24)
│    Index    "Index"      (u32, at +0x28)
├─ GlobalResourceConstants/*                  0x1451ec340      same element
├─ LocalConstantBuffers/*                     0x1451ec328      element: FUN_141cf2660 family
├─ GlobalConstantBuffers/*                    0x1451ec370
├─ TemplateConstantBuffers/*                  0x1451ec358
│    (element attributes: Name 0x145050348, Elements 0x145209a48, Size … — see §9)
└─ Techniques/*                               0x1451ec3c8      element: FUN_141d4f340
     Name            0x145050348
     VertexLayout    0x1451ed5c8   (string list)
     Topology        0x1451ed540   (enum, 18 entries @ 0x145f04710, default "PointList")
     RenderTargets0  0x1452096f8   ┐
     RenderTargets1  0x145209708   │
     RenderTargets2  0x145209718   │  8 × 0x28-byte slot, serialiser FUN_141f31e80
     RenderTargets3  0x145209988   │  (see §5)
     RenderTargets4  0x145209998   │
     RenderTargets5  0x1452099a8   │
     RenderTargets6  0x1452099b8   │
     RenderTargets7  0x145209950   ┘
     Passes/*        0x145209960   element: FUN_141e2b030
     RootSignatureName  0x1451f8570  (string, default "")
     RootSignature/*    0x1451ed580  serialiser FUN_141d643b0
         TemplateName            0x1451f8d50  (12 ch)
         RootFlags               0x1451f8d78
         Parameters/*            ("Parameters")
         ContainsGlobalDescTable 0x1451f8d88
```

### 4.2 `Pass` — `FUN_141e2b030` (vtable `0x1451f3a68` slot 10)

`0x141e2b030..0x141e2bdb4`. Emission order:

1. `Name` (`0x145050348`) — the pass name.
2. **Six shader-stage child chunks**, tags taken from the table at `0x145209650`
   (base `0x145209358 + 0x2f8`), one per stage slot `pass+0x2f8 + i*8`, `i = 0..5`:

   | i | tag | addr |
   |---:|---|---|
   | 0 | `VertexShader` | `0x145209968` |
   | 1 | `HullShader` | `0x145209978` |
   | 2 | `DomainShader` | `0x145209a08` |
   | 3 | `GeometryShader` | `0x145209a18` |
   | 4 | `PixelShader` | `0x145209a28` |
   | 5 | `ComputeShader` | `0x145209a38` |

   Each stage chunk holds:
   `Name` (`0x145050348`), `PrecompiledShaderFileName` (`0x145209758`),
   `NextType` (`0x145209778`), `UniformParameterValues` (`0x145209788`),
   `SourceHash` (`0x1452097a0`, `u64`).  (DX11 variant uses `PrecompiledBinaryFileName`
   `0x145209728`.)
   The shader object is then built by `FUN_141cdd080`.
3. `StateBlocks` (`"StateBlocks"`, referenced in `FUN_141e2b030`) containing the eight
   attributes `StateBlockName0..7` from the pointer table at `0x145209560`:

   | attr | addr |
   |---|---|
   | `StateBlockName0` | `0x1452099c8` |
   | `StateBlockName1` | `0x1452099d8` |
   | `StateBlockName2` | `0x1452099e8` |
   | `StateBlockName3` | `0x1452099f8` |
   | `StateBlockName4` | `0x145209a88` |
   | `StateBlockName5` | `0x145209a98` |
   | `StateBlockName6` | `0x145209aa8` |
   | `StateBlockName7` | `0x145209ab8` |

4. The device-side pipeline-state object at `pass+0x328`, serialised through its own vtable slot 5
   (`0x28`). Created via `(*DAT_1462bc728)[0xa0]`. Which concrete class/function that is was not
   identified (§9).

---

## 5. `RenderTargetsN` — the per-target declaration

### 5.1 Slot layout (40 bytes = `0x28`), serialiser `FUN_141f31e80`

`0x141f31e80..0x141f32027`, reached only from `FUN_141f11720` (`0x141f11720..0x141f11792`,
which does `FileDb_WriteTag(fdb, "RenderTargetsN")` + `FUN_141f31e80(fdb, slot)` +
`FileDb_WriteEnd`). `int* slot` is the 10-`u32` union at `technique+0x68 + i*0x28`.

```c
FUN_141c43310(fdb, "Type",     slot+0, &PTR_s_RTT_BACKBUFFER_145f04be0, 0x1d);  /* !! RTT table */
if (slot[0] == 1) {                       /* Predefined */
    FUN_141c43310(fdb, "Predefined", slot+1, &PTR_s_RTT_BACKBUFFER_145f04be0, 0x1d);
    return;
}
if (slot[0] == 2) {                       /* Dynamic */
    FUN_141c43310(fdb, "DynamicColor0", slot+1, &PTR_s_UNKNOWN_145f04a70, 0x2e);
    FUN_141c43310(fdb, "DynamicColor1", slot+2, …);
    … DynamicColor2..7 …                  /* slot+3 .. slot+8 */
    FUN_141c43310(fdb, "DynamicDepth",  slot+9, &PTR_s_UNKNOWN_145f04a70, 0x2e);
}
```

| off | field | type / domain |
|---:|---|---|
| `+0x00` | `Type` | `u32`; `0` = unset, `1` = `Predefined`, `2` = `Dynamic`. **Serialised as a name from the 29-entry RTT table** (see note below) |
| `+0x04` | `Predefined` **or** `DynamicColor0` | `0..28` (RTT) or `0..45` (`EFormat`) |
| `+0x08` | `DynamicColor1` | `0..45` |
| `+0x0c` | `DynamicColor2` | `0..45` |
| `+0x10` | `DynamicColor3` | `0..45` |
| `+0x14` | `DynamicColor4` | `0..45` |
| `+0x18` | `DynamicColor5` | `0..45` |
| `+0x1c` | `DynamicColor6` | `0..45` |
| `+0x20` | `DynamicColor7` | `0..45` |
| `+0x24` | `DynamicDepth` | `0..45` (engine accepts only `1..4` = `D16`,`D24S8`,`D32FS8`,`D32F`) |

Literal addresses confirmed by hex-dumping the `.xtext` string pools: `Type` `0x145058714`,
`Predefined` `0x145209a58`, `DynamicColor0` `0x145209a68`, `DynamicColor1` `0x145209a78`,
`DynamicColor6` `0x145209ac8`. The name literals for `DynamicColor2..5` and `DynamicColor7` live in
other 16-byte-aligned pool slots whose addresses were not dumped individually; the *call sites* are
unambiguous because each one loads the `EFormat` table: `0x141f31ef7` (DynamicColor0),
`0x141f31f19`, `0x141f31f3b`, `0x141f31f5d`, `0x141f31f7f`, `0x141f31fa1`, `0x141f31fc3`,
`0x141f31fe5` (DynamicColor7), `0x141f32007` (DynamicDepth).

The slot is a **complete, closed 40-byte record**: `1 (Type) + 9 (target/format words)`. There is
no room and no code for size, mip count, sample count or clear values.

#### Note: `Type` is itself stored as an RTT name, not as the integer 1/2

Verified at instruction level (`Trace` of `0x141f31e80`):

```
141f31e8d  MOV dword ptr [RSP+0x20],0x1d        ; count = 29
141f31e95  MOV R8,RDX                            ; field  = slot
141f31e98  LEA R9,[0x145f04be0]                  ; table  = RTT names
141f31e9f  LEA RDX,[0x145058714]                 ; name   = "Type"
141f31ea9  CALL 0x141c43310
141f31eae  MOV EAX,dword ptr [RBX]  /  CMP EAX,0x1 / JNZ …
```

So the *writer* emits `Type = RTT_table[Type]` — i.e. `Type == 1` is written as the string
`"RTT_DEFAULT"`, `Type == 2` as the name at RTT index 2 — and the *reader* maps the string back to
its index before testing `== 1` / `== 2`. A document therefore contains, for a predefined slot,
something like `Type = "RTT_DEFAULT"` **and** `Predefined = "RTT_DEFAULT"`; the `Type` string is
redundant and only its index matters. Robust consumers should ignore `Type` and decide by which of
`Predefined` / `DynamicColor0` is present.

### 5.2 There is a *second*, unrelated render-target parser — it is the `.fx` **source** parser

`FUN_141ce8a10` also references the RTT table (at `0x141ce8b68`) and the `EFormat` table (at
`0x141ce8bab`), and it is the function that emits
`"Pre-defined render targets are not allowed in comma-separated lists …"`,
`"Too many RT formats specified!"`, `"Wrong render target type mixture! Expected TTT_DYNAMIC type!"`,
`"Unknown render target type '%s'!"`, `"RenderTarget must have at least one assignment value!"`.

It is **not** on the `.fxo` path:

* `FUN_141ce8a10`'s only caller is `FUN_141ce86d0` (call site `0x141ce88e5`).
* `FUN_141ce86d0` is the function that also references the **text** tokens `Topology`
  (`0x141ce8756`, `0x141ce8867`), `VertexLayout` (`0x141ce8972`) and `RootSignature`
  (`0x141ce890a`) — i.e. it parses the effect *source* language
  (`technique X { RenderTarget[0] = RTT_DEFAULT; VertexLayout = …; }`).
* The `.fxo` chain is `FUN_141cf2d40` → technique `vt[2]` = `FUN_141d4f340` → `FUN_141e30890` →
  `FUN_141f11720` → `FUN_141f31e80`, and `FUN_141f11720` calls **only** `FUN_141f31e80`
  (callers of `FUN_141f11720`: none but `FUN_141e30890`).

So the comma-separated string form (`"RTT_DEFAULT"`, `"R32G32B32A32F, D32F"`) belongs to the
`.fx` source, and the structured `Type`/`Predefined`/`DynamicColorN` form belongs to the compiled
`.fxo`. Do not apply the `.fx` grammar to `.fxo` nodes.

### 5.3 `RTT_*` index → document path

Every one of the 29 indices uses the **same** path; only the enum *value* differs. All 29 rows
therefore have the identical answer, and the "format field type" is *not* a format at all for
`Predefined` — it is a name reference. (`…/Type` carries the same RTT name; see the note in §5.1.)
`<i>` below is the **MRT slot** 0..7, not the RTT index.

| idx | `RTT_*` | document path that declares it | field type |
|---:|---|---|---|
| 0 | `RTT_BACKBUFFER` | `EffectFile/Techniques/<n>/RenderTargets<i>/Predefined = "RTT_BACKBUFFER"` | RTT name (29-entry enum `0x145f04be0`); **no format stored** |
| 1 | `RTT_DEFAULT` | `EffectFile/Techniques/<n>/RenderTargets<i>/Predefined = "RTT_DEFAULT"` | same |
| 2 | (name at index 2 of `0x145f04be0`) | same | same |
| 3 | `RTT_NORMALS` | same | same |
| 4 | `RTT_SHADOW` | same | same |
| 5 | `RTT_REFLECTION` | same | same |
| 6 | `RTT_SSR` | same | same |
| 7 | `RTT_OVERDRAW` | same | same |
| 8 | `RTT_DEFAULT_DEPTH_COPY` | same | same |
| 9 | `RTT_POST_INTERMEDIATE` | same | same |
| 10 | `RTT_SSR_BLUR` | same | same |
| 11 | `RTT_SKY_CUBEMAP` | same | same |
| 12 | `RTT_PHYSICAL_WAVES_COLOR_0` | same | same |
| 13 | `RTT_PHYSICAL_WAVES_COLOR_1` | same | same |
| 14 | `RTT_WATER_REFLECTION` | same | same |
| 15 | `RTT_WATER_PARTICLES` | same | same |
| 16 | `RTT_FOAM_PARTICLES` | same | same |
| 17 | `RTT_TERRAIN_BAKE` | same | same |
| 18 | `RTT_TERRAIN_GRIT_BAKE` | same | same |
| 19 | `RTT_TERRAIN_BAKE_COMPRESS` | same | same |
| 20 | `RTT_PROP_VISIBILITY_MAP_BLURRED` | same | same |
| 21 | `RTT_PROP_DENSITY_MAP` | same | same |
| 22 | `RTT_PROP_DENSITY_MAP_BLURRED` | same | same |
| 23 | `RTT_SCATTERING_VOLUMES` | same | same |
| 24 | `RTT_SCATTERING_VOLUMES_DEPTH` | same | same |
| 25 | `RTT_UNDERWATER_BUILDER` | same | same |
| 26 | `RTT_EQUIRECTANGULAR_COLOR` | same | same |
| 27 | `RTT_GI_SAMPLE` | same | same |
| 28 | `RTT_UNKNOWN` | same | same |

The **only** place a pixel format is written into the effect document is the `Dynamic` branch:

```
EffectFile/Techniques/<n>/RenderTargets<i>/Type          = "Dynamic"
EffectFile/Techniques/<n>/RenderTargets<i>/DynamicColor0 = <EFormat name>   (colour slot 0 / MRT0)
EffectFile/Techniques/<n>/RenderTargets<i>/DynamicColor1..7 = <EFormat name>
EffectFile/Techniques/<n>/RenderTargets<i>/DynamicDepth  = <EFormat name>   (depth, 1..4 only)
```

### 5.4 `EFormat` table — 46 entries at `0x145f04a70` (index → literal)

Recovered by reading the pointer array and dereferencing each pointer (the string pool lives at
`0x1451e8d80..0x1451e9355`, `0x1451e900c`, `0x145096778`). These are the exact strings that appear
in `.fxo` documents and in `DebugCheckRenderTargetFormat` diagnostics.

| idx | name | addr | idx | name | addr |
|---:|---|---|---:|---|---|
| 0 | `UNKNOWN` | `0x145096778` | 23 | `R32G32F` | `0x1451e9250` |
| 1 | `D16` | `0x1451e8da4` | 24 | `R32G32_UINT` | `0x1451e9270` |
| 2 | `D24S8` | `0x1451e8dbc` | 25 | `R32G32B32F` | `0x1451e9260` |
| 3 | `D32FS8` | `0x1451e8db4` | 26 | `R32G32B32_UINT` | `0x1451e9290` |
| 4 | `D32F` | `0x1451e8dd4` | 27 | `R16G16B16A16F` | `0x1451e9280` |
| 5 | `R8G8B8X8` | `0x1451e8dc8` | 28 | `R16G16B16A16_UINT` | `0x1451e92b0` |
| 6 | `R8G8B8A8` | `0x1451e8df8` | 29 | `R32G32B32A32F` | `0x1451e92a0` |
| 7 | `RF_R8G8B8A8_SNORM` | `0x1451e8de0` | 30 | `R32G32B32A32_UINT` | `0x1451e92d8` |
| 8 | `R8G8B8A8_SRGB` | `0x1451e8e18` | 31 | `R10G10B10A2` | `0x1451e92c8` |
| 9 | `B8G8R8A8` | `0x1451e8e08` | 32 | `R11G11B10F` | `0x1451e92f0` |
| 10 | `A8` | `0x1451e8e2c` | 33 | `BC1` | `0x1451e92ec` |
| 11 | `R8` | `0x1451e8e28` | 34 | `BC1_SRGB` | `0x1451e9300` |
| 12 | `R8G8` | `0x1451e91f8` | 35 | `BC2` | `0x1451e92fc` |
| 13 | `R8G8B8` | `0x1451e91f0` | 36 | `BC2_SRGB` | `0x1451e9310` |
| 14 | `R5G6B5` | `0x1451e9208` | 37 | `BC3` | `0x1451e930c` |
| 15 | `R24X8` | `0x1451e9200` | 38 | `BC3_SRGB` | `0x1451e9320` |
| 16 | `R8_UINT` | `0x1451e9218` | 39 | `BC4` | `0x1451e931c` |
| 17 | `R16` | `0x1451e9210` | 40 | `BC5` | `0x1451e9340` |
| 18 | `R16F` | `0x1451e922c` | 41 | `BC6H_UNSIGNED` | `0x1451e9330` |
| 19 | `R16_UINT` | `0x1451e9220` | 42 | `BC6H_SIGNED` | `0x1451e9348` |
| 20 | `R32F` | `0x1451e9244` | 43 | `BC7` | `0x1451e9344` |
| 21 | `R32_UINT` | `0x1451e9238` | 44 | `BC7_SRGB` | `0x1451e9018` |
| 22 | `R16G16F` | `0x1451e9258` | 45 | `NULL` | `0x1451e900c` |

Note the ordering is *not* DXGI order — it is the engine's own `EFormat` enumeration. `Type` is
*also* written through an enum table, but through the **RTT** table, not this one (§5.1 note).

---

## 6. Size / mip / sample / clear — NOT FOUND

Evidence that they do not exist in this schema:

1. The `RenderTargetsN` slot is exactly `0x28` bytes and `FUN_141f31e80` writes/reads **all ten
   `u32`s** of it; the stride between consecutive slots is `0x28`
   (`+0x68, +0x90, +0xb8, +0xe0, +0x108, +0x130, +0x158, +0x180`). There is no leftover space.
2. `FUN_141f31e80` contains exactly 11 `FUN_141c43310` calls (`Type` + `Predefined` *or*
   `DynamicColor0..7` + `DynamicDepth`) and no other attribute writer — decompilation in the `.txt`.
3. The technique object's own attributes are `Name`, `VertexLayout`, `Topology`,
   `RenderTargets0..7`, `Passes`, `RootSignatureName`, `RootSignature` — `FUN_141e30890` +
   `FUN_141d4f340`, both fully decompiled; no dimension/sample field.
4. `EffectFile`'s eleven children (§4) contain no target-descriptor list; there is no
   `EffectFile/RenderTargets` chunk anywhere in the corpus tree (`docs/anno1800/tools/SHADER-DECODE.md`,
   `tools/ShaderAudit/EffectFile.cs` decodes all 56,832 files with exactly these node paths).
5. The device-side path is the only consumer: per `RD3D-TARGETS.md` §4.2 (another agent's
   decompilation of the render-target manager, not re-verified here), `Resize` (`0x144221a60`)
   passes a fixed constant pair `6, 3` plus `w,h`, and `CreateDynamic` (`0x144221e50`) takes the
   `EFormat` from its caller. Neither reads a size/mip/sample from the effect.

⇒ **size, mips, samples, clear value: NOT FOUND in the `.fxo` schema.** They are derived at
runtime by the render-target manager / device, not declared per target in the document.

Related, for completeness: the *only* format-bearing fields in the whole schema are
`RenderTargetsN/DynamicColor0..7`, `RenderTargetsN/DynamicDepth` (§5) and
`*ResourceConstants/*/Format` (§4.1, a resource *view* format for SRV/UAV declarations, unrelated
to render targets).

---

## 7. Technique / pass numbering (`BeginTechnique(effect, N)`)

What is proven:

* `FUN_141cf2d40` reads `EffectFile/Techniques` and, for each child chunk in document order,
  calls the factory (`adapter[1]` = `0x141e2d390`) then the element serialiser (`vtable+0x10`,
  slot 2). The factories append the new object to a `std::vector` passed in `param_3` — verified
  for the shader factory `0x141e2d1a0` (`*plVar1 = obj; param_3[1] += 8;`). No sorting, no name
  map, no reordering anywhere in the read loop.
* `FUN_141f117a0` does the same for `Techniques/<n>/Passes`, element serialiser
  `vtable+0x50` (slot 10 = `FUN_141e2b030`), factory `0x141e2d330`.
* Each element is preceded by an 8-byte record header carrying the class id in bits 32..47 and
  followed by 8 zero bytes (§1.2); the loader selects the child by that type id, so element order
  in the vector is exactly the byte order in the file.

Therefore: **`N` in `BeginTechnique(effect, N)` is the 0-based ordinal of the `Technique` child
chunk inside `EffectFile/Techniques`**, and the pass index inside it is the 0-based ordinal of the
`Passes` child. The technique's `Name` attribute is what the game code keys on elsewhere
(`FUN_141d4f340` compares it), but the *document* numbering is positional.

NOT FOUND: the `BeginTechnique` API function itself was not located in this session (no literal
`BeginTechnique` exists; the caller chain from the game session into the technique vector was not
traced — that path belongs to the session/pass-bind owners).

---

## 8. Function index

| addr | body | role | evidence |
|---|---|---|---|
| `0x141cdd660` | `..141cddba1` | `EffectFile` root serialiser | literals `EffectFile`, 11 children |
| `0x141cf2590` | `..141cf265f` | `GlobalDefines` / `LocalDefines` list | tag from caller; element `0x141db3d40` |
| `0x141cf9bb0` | `..141cfa4a3` | define-list writer (stride `0x40`) | writes header + `0x141db3d40` + terminator |
| `0x141d04810` | `..141d04889` | define-list reader (one element) | calls `0x141db3d40` |
| `0x141db3d40` | `..141db4659` | **define element** `{Name, Value}` | `Name` `0x145050348`, `Value` `0x14507044c` |
| `0x141cfa4b0` | `..141cfab8c` | `Shaders` list | literal `Shaders`; element slot 4 |
| `0x141d4e5e0` | `..141d4eddc` | **shader element** | `ByteCodeSize` `0x1451f6e90`, `ByteCode` `0x1451f6ea0` |
| `0x141d2ab10` | `..141d2b323` | shader element (second variant) | same literals |
| `0x141cfab90` | `..141cfb26c` | `RenderStateBlocks` list | literal; element slot 6 |
| `0x141cfb270` | `..141cfb94c` | `SamplerStateBlocks` list | literal; element slot 6 |
| `0x141f31db0` | `..141f31e73` | **state element** `{Type, Value}` | `Type` `0x145058714`, `Value` `0x14507044c` |
| `0x141cfb950` | `..141cfbff4` | `Local/GlobalResourceConstants` list | tag from caller |
| `0x141e31310` | `..141e31c24` | **resource-constant element** `{Name, Format, Type, Index}` | `Format`, `Type`, `Index` |
| `0x141cddbb0` | `..141cddc87` | `*ConstantBuffers` list wrapper | delegates to `0x141cf2660` |
| `0x141cf2d40` | `..141cf3411` | `Techniques` list | literal; element slot 2 |
| `0x141d4f340` | `..141d4fcca` | **technique (DX12) serialiser** | `FUN_141e30890` + `RootSignatureName` + `RootSignature` |
| `0x141e30890` | `..141e312d5` | **technique base serialiser** | §2 |
| `0x141f11720` | `..141f11792` | `RenderTargetsN` wrapper | `WriteTag` + `0x141f31e80` |
| `0x141f31e80` | `..141f32027` | **render-target slot** | §5 |
| `0x141f117a0` | `..141f11e71` | `Passes` list | literal `Passes`; element slot 10 |
| `0x141e2b030` | `..141e2bdb4` | **pass serialiser** | §4.2 |
| `0x141d73b60` | `..141d73bde` | `RootSignature` chunk | literal `0x1451ed580` |
| `0x141d643b0` | `..141d64d57` | **root-signature serialiser** | `TemplateName`, `RootFlags`, `Parameters`, `ContainsGlobalDescTable` |
| `0x141c43310` | `..141c434b6` | **enum attribute (name ↔ index)** | §1.1 |
| `0x14009c2d0` | `..14009c341` | **string-table getter** | §3 |
| `0x140098810` | `..1400988a5` | blob attribute by interned id | pads to 8 bytes |
| `0x14009d930` | `..14009da53` | string attribute (defaulted) | |
| `0x14009db90` | `..14009dc98` | string attribute | counts UTF-8 chars |
| `0x140099350` | `..1400993ab` | select chunk by name | intern + `SelectChunk` |
| `0x1400b1f40` | `..1400b2098` | name → `u16` id | FNV-1a, `0xffffffff` = absent |
| `0x1400b2ac0` | `..1400b2b3f` | hash-map find | |
| `0x141e312e0` | `..141e3130a` | tests `(*vector@obj+0x30)[0]->field_0xe8 != 0` (technique has a root signature); result feeds `0x141d63bc0` | |
| `0x141e2d1a0` | `..141e2d1f7` | shader factory (device `vt[0xb8]`) | |

---

## 9. NOT FOUND

| item | status | why |
|---|---|---|
| Per-`RTT_*` **format** for indices 0..28 | **NOT FOUND — does not exist in `.fxo`** | `Predefined` stores only the name; slot is fully accounted for (§6) |
| Per-target **width/height** | **NOT FOUND** | no field in the 40-byte slot, no sibling attribute |
| Per-target **mip count** | **NOT FOUND** | ditto |
| Per-target **sample count / MSAA** | **NOT FOUND** | ditto; `AA_SAMPLES`/`MSAA_ENABLED` exist only as *global defines* (`EffectFile/GlobalDefines`) |
| Per-target **clear value** | **NOT FOUND** | ditto |
| `RenderTargetsN` clear/load-op flags | **NOT FOUND** | not in `FUN_141f31e80` |
| Exact addresses of `DynamicColor2..5`, `DynamicColor7`, `Predefined`, `Elements`, `Format`, `Index`, `Parameters`, `StateBlocks` | **partial** | literals confirmed in their functions; individual `.xtext` copies not dumped (pool is scattered, 16-byte aligned, de-duplicated per TU) |
| `Values`, `Type`, `NextType`, `SourceHash` attributes of the **global** `Shaders/*` element | **not re-decompiled** | confirmed by the decoded corpus (`docs/anno1800/tools/SHADER-DECODE.md`, `tools/ShaderAudit/EffectFile.cs`) and by the identical literals in the *pass-stage* block; `ByteCodeSize`/`ByteCode`/`Name` verified by decompilation |
| Constant-buffer element attributes (`Name`, `Elements`, `Size`, `Register`, `Space`, …) | **partial** | `Elements` `0x145209a48` confirmed in the pool; the element serialiser behind `FUN_141cf2660` was not decompiled |
| Root-signature `Parameters/*` sub-schema (`TableType`, `Ranges`, `Visibility`, `Register`, `Space`, `ShaderRegister`, `RegisterSpace`, `ResourceStates`) | **not re-decompiled** | top-level `TemplateName`/`RootFlags`/`Parameters`/`ContainsGlobalDescTable` verified in `FUN_141d643b0`; the per-parameter attributes come from the corpus tree |
| Concrete class/function serialising `pass+0x328` (device PSO object, vtable slot 5) | **NOT FOUND** | object is created by `(*DAT_1462bc728)[0xa0]`; its vtable was not resolved in this session |
| `BeginTechnique(effect, N)` API function | **NOT FOUND** | see §7 (numbering itself is proven) |
| Class names for `CEffectFileTechnique` / `CEffectFilePass12` sub-objects | **NOT FOUND** | no usable RTTI; referred to by address only |

---

## 10. Practical recipe for reading formats out of a shipped `.fxo`

1. Decode the FileDB v3 document; root node `EffectFile`.
2. For each `EffectFile/Techniques/<n>`:
   - read `RenderTargets0..7` (absent = slot unused).
   - if `Predefined` is present (equivalently `Type` resolves to RTT index 1) → that string is the
     RTT identity; **its pixel format is not in the file** — take it from the engine's
     render-target manager.
   - if `DynamicColor0` is present (`Type` → RTT index 2) → read `DynamicColor0..7` and
     `DynamicDepth` (text, `EFormat` names from §5.4). Those *are* the formats, in MRT order, with
     `DynamicDepth` the depth/stencil format.
3. `Passes/<p>/VertexShader|HullShader|DomainShader|GeometryShader|PixelShader|ComputeShader`
   give the stage entry points (`Name`), their DXBC blob (`SourceHash` → `Shaders/*/ByteCode`) and
   the state blocks (`StateBlocks/StateBlockName0..7` → `RenderStateBlocks/*` /
   `SamplerStateBlocks/*`).
4. Nothing else in the document constrains the target: no size, no mips, no samples.
