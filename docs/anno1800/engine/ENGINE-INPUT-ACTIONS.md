# Input-action ids — the engine's own id → name → ordinal table

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Status: **the table exists, its shape is proven at instruction level, and it has 299 entries** —
proven by counting the calls in the body, not by a parser. The checked-in TSV holds **only the first
222 rows**: the extractor was capped at a `0x3000`-byte window on a `0x4069`-byte function and lost
the tail; that is fixed but the table has not been regenerated (§7). What is *not* proven is how the
32-bit id is derived; that is recorded as UNKNOWN with the tried list, not guessed.

The viewer does not need any of this. It is recorded because the ids appear in the binding/rebind
code, in the UI property dump, and in the compare ladder — three places that would otherwise look
like unrelated magic numbers.

Reproduce against the installed game (no Ghidra, Capstone only):

```
python -I tools\annore\re\input_actions.py "<game>\Bin\Win64\Anno1800.exe" engine-input-actions.tsv
```

## 1. The two structures

| address | what it is |
|---|---|
| `0x144257690` | builds the JSON **option list** `  [<id>, "<Name>"], [<id>, "<Name>"], …` |
| `0x14247ADC0`–`0x14247C071` | compare ladder `cmp ecx, <id>` / `je` (or `jne` with the zero case as fall-through) → `mov eax, <ordinal>` / `ret` |

Both are read from the file's bytes, independently, and joined only where they agree.

## 2. `0x144257690` — the option-list builder

`144257690  48894110     mov [rcx+0x10], rax`      size = 0
`1442576a7  48c741180f000000 mov qword [rcx+0x18], 0xf`   capacity = 15
`1442576af  8801         mov byte [rcx], al`       SSO buffer[0] = 0

That is an MSVC `std::string` (32 B: buffer at `+0`, size at `+0x10`, capacity at `+0x18`). The
function takes that string as `rcx` and only appends to it; the two callees are the only writers:

| callee | proven by | meaning |
|---|---|---|
| `0x14004F460` | reads `[rcx+0x18]` capacity and `[rcx+0x10]` size, grows and copies `rdx[0..r8]` | `std::string::append(const char*, size_t)` |
| `0x140051040` | `edx` → `0x14004D620`, which loops `mul 0xcccccccd / shr edx,3 / digit = v-10*q` — **divide by 10** — then appends | `this->append(std::to_string(u32))`, returns `this` |

The emitted shape is fixed by three literals:

```
0x1454beae0  '  ['            first entry prefix, 3 chars   (r8d = 3 at 0x1442576b9)
0x1454beb08  ', ['            entry separator, 3 chars      (r8d = 3 at 0x1442576eb)
0x1454be9a0  ', "Invalid"]'   entry suffix, 12 chars         (r8d = 0xc at 0x1442576d6)
```

so each entry is `  [<decimal id>, "<Name>"]` and entries are joined with `, [` — a single-line
JSON array of `[id, name]` pairs. Numbers are **decimal**, not hex: the `to_string` above proves it,
and `0x5044C610` is emitted as `1346684432`.

**299 entries.** That number is counted from the body itself, and it does not depend on the parser:

| count | value | why |
|---|---:|---|
| `calls 0x140051040` (`append(to_string(id))`) | **299** | one per entry, no other caller in the body |
| `calls 0x14004f460` (`std::string::append`) | **598** | `1` prefix + `299` names + `298` separators |

The function is `0x144257690`-`0x14425B6FA`, **16,491 B** per the `.pdata` `RUNTIME_FUNCTION` (and
`engine-functions.tsv` agrees), not the `0x3000`-byte window an earlier parser used — that window cut
the tail at `AdvancedDifficultyRemoveCharacter` and produced a 222-row table. The checked-in
`engine-input-actions.tsv` is that truncated prefix and must not be read as the full set; see §7.

Columns: `ordinal`, `resolved`, `id_hex`, `id_dec`, `name`, `json_site`, `name_literal` (one row per
entry, sorted by ordinal).

## 3. Who calls it, and what the JSON is

Five call sites, found by scanning every `E8 rel32` in the image and confirming the five targets,
each in a different function:

| call site | selection read from | function size |
|---|---|---|
| `0x1429F50B5` | `[obj+0x14]` | 1,310 B |
| `0x142A86341` | `[obj+0x38]` | 2,902 B |
| `0x142CEA55B` | `[obj+0xF4]` | 1,331 B |
| `0x142CEC533` | `[obj+0x30]` | 1,254 B |
| `0x142CEE0C0` | — | 2,381 B |

Each caller emits the same fragment around the call (shown for `0x142CEA2A0`, the `+0xF4` one):

```
142cea4f7  lea rdx, [rip+0x239287e]  ; 0x14507cd7c  '{'
142cea50c  lea rdx, [rip+0x265a7e5]  ; 0x145344cf8  '"selection" : "'
142cea51b  mov edx, [r15+0xf4]
142cea525  call 0x140051040                            ; append decimal selection
142cea533  lea rdx, [rip+0x265a7ce]  ; 0x145344d08  '",'
142cea548  lea rdx, [rip+0x265a539]  ; 0x145344a88  '"options" : ['
142cea55b  call 0x144257690                            ; <- the option list (299 entries)
142cea58e  lea rdx, [rip+0x2362dff]  ; 0x14504d394  ']'
142cea5ad  lea rdx, [rip+0x265a4e4]  ; 0x145344a98  '}}'
```

i.e. `{ "selection" : "<n>", "options" : [ [id, "Name"], [id, "Name"], … ] }}`. The other four
callers append the identical literals `0x14507cd7c`, `0x145344cf8`, `0x145344d08`, `0x145344a88`
before their call; only the selection field differs. The surrounding function is a property
serialiser — sibling appends in `0x142CEA2A0` produce
`{ "name": "IsVisible", "value": <bool>, "type": "phoenix::Bool" }` and
`{ "name": "Marker_Rotation", "value": <i32>, "type": "phoenix::Int32" }`, so the enum property is
dumped with its full option list and its current selection.

**The id is a stored value, not a display index.** In a rebind path:

```
1441f96b9  cmp dword [rax+0x10], 0x58dec725   ; map node key == "AnyKey"
1441f96e1  cmp dword [rdx+0x60], 0x5044c610   ; current == "Invalid"
1441f96e8  jne 0x1441f970a
1441f96ea  mov dword [rdx+0x60], 0x58dec725   ; -> "AnyKey"
1441f96f1  mov byte  [rdx+0x11], 1
```

The field holds one of the ids listed in §2 and is compared and assigned as a value, so
`Invalid` (`0x5044C610`) is the "nothing bound" sentinel and `AnyKey` (`0x58DEC725`) is a real id.

## 4. The compare ladder at `0x14247ADC0`

`sub_14247ADC0` maps the same id space to small ordinals. Measured: **299 ids, 299 ordinal
blocks, 1,259 instructions**, function body `0x14247ADC0`-`0x14247C070` (the byte after the last
`ret` is `0x14247C071`). Two exit styles, both read:

```
14247b7b4  cmp ecx, 0x5889e143      ; "ShipMenuJumpToShip"
14247b7ba  je  0x14247b7ea          ;   target: mov eax,0x81 / retn
...
14247bce6  cmp ecx, 0x5de3a0f6      ; "Blocked"
14247bcec  je  0x14247bd0e          ;   target: xor eax,eax / retn   -> ordinal 0
...
14247b7cc  cmp ecx, 0x58dec725      ; "AnyKey"
14247b7d2  jne 0x14247ae4a          ;   default
14247b7d8  mov eax, 0xd             ;   zero case is the fall-through
14247b7dd  retn
```

`0x14247AE4A` is the shared default and is also what `Invalid` jumps to:

```
14247ae34  cmp ecx, 0x5044c610      ; "Invalid"
14247ae3a  je  0x14247ae4a          ;   same block as the jne default
14247ae4a  mov eax, 0xffffffff
```

**The join is not complete, and the earlier "222/222, ordinals 0…220 contiguous" claim is withdrawn.**
It was computed from the truncated 222-row prefix, so it described a subset, not the table. What is
actually measured:

- the ladder holds **299 ids** and **299 ordinal blocks**, so the mapping is injective;
- the 222-entry prefix resolves to ordinals `0 … 220` (221 values) plus the sentinel `0xFFFFFFFF`;
- 17 pairs read from the ladder tail (§4.1): 14 agree with the prefix, 3 are new because their ids
  are in the missing tail;
- the remaining ladder ids have **not** been paired with ordinals.

The tail pairs also show the ordinals are *not* ordered by id: `0x5FB503D5` → 52 sits after
`0x5FB1A3B3` → 206 in the binary search, so ordinal order and id order are unrelated.

### 4.1 id → ordinal pairs read from the ladder tail

From `0x14247BF69`-`0x14247C070` as listed in Binary Ninja: the `cmp ecx, <id>` and the
`mov eax, <ordinal>` block its `je`/fall-through reaches. Names come from the TSV where the id is in
the 222-row prefix, otherwise from the option-list literal in `0x144257690`.

| id | name | ordinal | source |
|---|---|---:|---|
| `0x5FED91CF` | `ChangeTabLeft` | 1 | prefix |
| `0x5F8E3CB7` | `CameraPitch` | 39 | prefix |
| `0x5FB503D5` | `TradeChangeAmount` | 52 | prefix |
| `0x5FC34D0C` | `QuickNavigationOpenState` | 62 | prefix |
| `0x5FFCA35B` | `StrategicMapClearAllFilters` | 74 | prefix |
| `0x5FE5C1F6` | `StrategicMapResetZoom` | 75 | prefix |
| `0x5FA39CC8` | `ObjectMenuItemSocketing` | 87 | prefix |
| `0x5FE17A64` | `TradeRouteRemoveGood` | 101 | prefix |
| `0x5FA37033` | `SystemPopupAccept` | 114 | prefix |
| `0x5FF8F43C` | `ShipOMActivateItem` | 132 | prefix |
| `0x5F8C06F4` | `MonumentTogglePhase` | 148 | prefix |
| `0x5F7BECA9` | `StatisticsCancelCompareItem` | 175 | prefix |
| `0x5FEB5299` | `OpenIslandList` | 186 | prefix |
| `0x5FB1A3B3` | `RouteOverviewDelete` | 206 | prefix |
| `0x5FAC8398` | `StaticHelpSelectTagList` | 242 | **new** |
| `0x5FFEC0D3` | `DLCPromotionAddKey` | 243 | **new** |
| `0x5FF86AB5` | `TitleSceneSwitchProfile` | 249 | **new** |

`Blocked` → 0 and `Invalid` → −1 are the two non-action entries. `ChangeTabLeft` → 1,
`AnyKey` → 13, `Quicksave` → 163, `ScreenCaptureTakePhoto` → 191.

The highest ordinal seen so far is **296** (`0x502AAF47`), so the ordinal space reaches at least that
far; the exact top and whether it is contiguous is open.

### 4.2 Who calls the ladder

Binary Ninja's cross-reference view lists **at least 15** code references (the list was scrolled;
these are the ones visible), all direct `E8` calls:

| caller | call site | | caller | call site |
|---|---|---|---|---|
| `0x1423C1200` | `0x1423C1253` | | `0x1424F39D0` | `0x1424F3A17` |
| `0x1423C2F10` | `0x1423C2F18` | | `0x1424F3A90` | `0x1424F3AD7` |
| `0x1423C2F70` | `0x1423C2F8C` | | `0x1424F7180` | `0x1424F71BF` |
| `0x1423C31A0` | `0x1423C31A8` | | `0x142592610` | `0x1425926F8` |
| `0x1423C32A0` | `0x1423C32A6` | | `0x142593D30` | `0x142593E2E` |
| `0x1423C4110` | `0x1423C4146` | | `0x142737210` | `0x142737424` || `0x142472D20` | `0x142472EDB` | | `0x1427AB6E0` | `0x1427AB6E8` |
| `0x14249C670` | `0x14249C6D2` | | | |

Read from the Binary Ninja view (screenshot), not re-derived here; treat the addresses as leads and
confirm each on the instruction before relying on it. Binary Ninja also reports **787 variable
references** to the ladder's address, i.e. its address appears in data — not investigated, and not
explained by anything in this document.

`0x1423C1200` is the id **consumer**: `0x14255C803` calls it with `edx = 0x556D1754`
(`ScreenCaptureTakePhoto`) and `0x14255C829` with `edx = 0x5184E4D6` (`Quicksave`). So an id enters
`0x1423C1200`, is converted to an ordinal by `0x14247ADC0`, and the ordinal is what the rest of the
input path works with. The id is a lookup key, not the ordinal.

The spread of the callers — an input manager (`0x1423C…`), something at `0x1424F…`/`0x1425926…`, and
`0x1427AB…` — says this is an engine-wide id→ordinal converter, not a UI helper.

### 4.3 `0x1423C1200` — the binding registrar

Signature as Binary Ninja renders it: `sub_1423C1200(container, id, valueOverride, byte)` —
`rcx` = container, `edx` = the 32-bit action id, `r8d` = override value (0 = use the table's),
`r9b` = a byte flag, plus one u32 on the stack.

The body does exactly one conversion and one lookup:

```
1423c1217  mov r14d, edx            ; keep the id
1423c1229  mov rcx, [0x1462da330]   ; global
1423c1230  mov rax, [rcx]
1423c1233  mov edx, 0x162
1423c1238  call qword [rax+0x18]    ; virtual call with 0x162
1423c1243  call 0x142033590         ; -> rdi; the scan below walks rdi+0x10 .. rdi+0x18
1423c1250  mov ecx, r14d            ; ecx = the id
1423c1253  call 0x14247adc0         ; -> eax = the ordinal      <- §4's ladder
1423c1258  mov rcx, [rdi+0x10]      ; table begin
1423c125c  mov rdx, [rdi+0x18]      ; table end
1423c1263  sar rdx, 3               ; 8-byte entries
1423c1270  cmp word [rcx+0x4], ax   ; entry.ordinal (u16) == ordinal
1423c1274  je  0x1423c1282
1423c1276  inc ebx                  ; linear scan, not an index
1423c1278  add rcx, 8
1423c1282  mov [rsp+0x80], ebx      ; matched index, -1 when absent
1423c1289  mov eax, [rcx]           ; entry.value (u32)
```

Two structures, both proven by the instruction that touches them:

| structure | size | layout |
|---|---:|---|
| lookup entry, `[owner+0x10]`-`[owner+0x18]` | 8 B | `+0x00` u32 value, `+0x04` u16 ordinal |
| appended binding, `[container+0x08]`-`[container+0x10]` | `0x38` B | `+0x00` u32 **id**, `+0x04` u32 value, `+0x08`…`+0x27` object built by `0x14004E7F0`, `+0x28` u32 matched index (−1 if none), `+0x2C` u8 flag, `+0x30` u32 stack argument |

`cmovne ecx, esi` at `0x1423C129B` is the override: a non-zero `arg3` replaces the table's value.

**What this proves and what it does not.** It proves the id is the key the binding is *stored* by
(`[r14] = id`) and the ordinal is only a u16 handle used to find the action's default value. The id is
never formatted, printed or converted to text anywhere in this function. It does **not** explain how
the id is derived; §5 stays UNKNOWN.

Binary Ninja reports **371** references to `0x1423C1200` and the callers visible in the xref view span
`0x14246E5F4`-`0x1426E5F01`, i.e. hundreds of individual binding registrations, which is why the
per-call `id` is a constant at each site.

Globals this function touches, for a later pass: `0x1462DA330` (queried with `0x162` through
`[obj+0x18]`), `0x1462BC140` (passed as `rdx` into the grow path `0x1423C8CF0`).

### 4.4 `0x1462DA330` — a runtime-filled global, so the chain stops here

Binary Ninja lists **999+** references to `0x1462DA330`, nearly all the same shape,
`mov rcx, qword [rel 0x1462DA330]`, across `0x140B5…`, `0x14283…`, `0x14285…`, `0x14288…` and
beyond. That is a process-wide singleton pointer read by hundreds of unrelated functions.

**In the shipped image the slot is `0x0`** (`data_1462DA330 = 0x0` at `0x1462DA330`). The reason is
structural, not a runtime accident: `.rdata` is `0x145E55000`-`0x1464D4000` with **vsize `0x67F000`,
rawsize `0x43F600`**, so `0x145E55000 + 0x43F600 = 0x146294600` marks the end of the file-backed part.
From `0x146294600` to `0x1464D4000` the section is a **zero-filled tail with no bytes in the file**.
`0x1462DA330` is inside that tail, so its initial value is zero by definition.

**Contradiction, recorded rather than resolved.** The section header carries `MEM_WRITE`
(`0x200000C0` = `MEM_WRITE | INITIALIZED_DATA`), but Binary Ninja maps the tail as **`r--`** and marks
the segment `unbound_origin`:

| segment | range | flags | source |
|---|---|---|---|
| file-backed `.rdata` | `0x145E55000`-`0x146294600` (0x43F600) | `rw-` | mapped |
| zero-fill tail | `0x146294600`-`0x14644D4000` | `r--` | unbound |

One of those two descriptions must be wrong, and this document does not decide which. What the code
does settle is that the slot is dereferenced unconditionally
(`mov rcx, [0x1462DA330] / mov rax, [rcx] / call [rax+0x18]`), so it is non-null before first use.
Either the tail is patched at startup under a temporary protection change, or the mapped protection
Binary Ninja shows is not what the loader applies. Resolving it needs a live read, not another
disassembly pass; the pointer's target cannot be obtained from the file.

In `0x1423C1200` it is used as `mov rcx, [0x1462DA330] / mov rax, [rcx] / mov edx, 0x162 /
call qword [rax+0x18]` — a virtual call on that singleton with `0x162` as the argument, whose result
is passed to `0x142033590`. Reading that as "get subsystem `0x162`" is an **interpretation**; the
instructions only prove the dereference, the slot offset and the constant.

`0x142033590` itself was **not** established as the owner of the 8-byte table. Its visible head does
a u16-keyed lookup (`0x393`) at `arg1+8` through `0x14209EF50`; its tail was not listed, so what it
returns is unknown. Do not describe it as the table's producer without reading the whole function.

Consequence for §5: nothing in this chain converts, hashes or formats an id, and the only pointer that
could reach a name→id table is null in the file. Static analysis cannot go further down this path.

## 5. What the id means — UNKNOWN

The id is not a hash of the printed name under any standard 32-bit string hash. Tested, 0 matches on
9 known pairs (`Invalid`, `Blocked`, `ChangeTabLeft`, `ChangeTabRight`, `AnyKey`, `CameraReset`,
`Quicksave`, `CloseCancel`, `ScreenCaptureTakePhoto`):

| family | variants tried |
|---|---|
| CRC-32 | zlib (`0xEDB88320` reflected); generic bit-wise with polynomials `0x04C11DB7`, `0x1EDC6F41`, `0x741B8CD7`, `0x814141AB`, `0x000000AF` × init `0`/`0xFFFFFFFF` × ref-in × ref-out × xorout `0`/`0xFFFFFFFF` |
| FNV | FNV-1a 32, FNV-1 32, FNV-1a 64 (low, high and folded 32) |
| multiplicative | djb2, djb2a, sdbm, BKDR with seeds 31, 33, 37, 39, 41, 131, 1313, 13131, 65599, 16777619 |
| other | one-at-a-time (Jenkins), PJW, rotate-5 add, MurmurHash3 x86-32 seed 0 |
| encodings / prefixes | UTF-8, upper-case, lower-case, UTF-16LE, UTF-16BE; prefixes `Action`, `action`, `EAction`, `E_`, `Input`, `InputAction`, `rdgs::`, `rdgs::EAction::`, `eAction`, `ACTION_`, none |

So it is a build-time stable id (an assigned value or a hash over an input string we have not
identified), not something the viewer can invert from a name. Treat the id as opaque and use the
table.

## 6. Viewer impact

None. Nothing on the island, terrain, material, water, prop or camera path reads this table. The
one adjacent fact worth keeping is that the same id space reaches an `Invalid` sentinel
(`0x5044C610`) and an "any key" id (`0x58DEC725`), which is why those two constants appear in
binding code all over `.text` — they are not renderer switches.

## 7. Reproduction status

`tools/annore/re/input_actions.py` parses both structures and joins them. Two defects were found in
it, both my own, and both are recorded here because they produced wrong output that was briefly
believed:

1. **Truncation.** It disassembled `d[o:o + 0x3000]` — a 12,288-byte window — on a function whose
   `.pdata` `RUNTIME_FUNCTION` says **16,491 B** (`0x144257690`-`0x14425B6FA`). That cut the table at
   `AdvancedDifficultyRemoveCharacter` and made the 77 remaining entries look like a second table.
   It now takes bounds from `.pdata`, and falls back to the `ret`+`int3` padding rule only where no
   entry exists (`0x14247ADC0` genuinely has none), printing which rule was used.
2. **Decimal immediates.** Capstone renders immediates below 10 as decimal (`mov eax, 1`), so a
   `startswith("eax, 0x")` test silently dropped ordinals 0-9. Parsing now uses `int(tok, 0)`.

The **299** entry count does not depend on the parser: it is 299 `call 0x140051040` and
598 `call 0x14004f460` inside the 16,491-byte body.

`engine-input-actions.tsv` in this directory is **still the 222-row prefix** from before the fix,
with a `resolved` column that is therefore misleading. Regenerate it with:

```
python -I tools\annore\re\input_actions.py
```

That reads the scratch copy `%TEMP%\opencode\annore\Anno1800.exe` by default, seeks instead of
loading the image, and never touches `.text1`. Run it as a single foreground process: the image is
411 MiB and `.text1` alone is 320 MiB of protector payload, so concurrent readers are what exhaust
memory, not the decode.
