# Anno 1800 — names applied in `Anno1800.exe.bndb`

Game: 1800        Topic: decompiled
Status: current
Last verified: 2026-11-09 (mtime)
Supersedes: -        Superseded by: -

User symbols written into the database and read back with `bn_function_info`.

Valid **only** for the 1800 database loaded from
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe`
(image `0x140000000`–`0x15a056920`, entry `0x159a40020`). These addresses must not be used in the
Anno 117 database, and vice versa — the two games share the algorithm but not the layout.

| address | name | evidence |
|---|---|---|
| `0x140076d80` | `rda_header_read` | `(*(*arg1 + 0x18))(arg2, &arg1[0x13], 0x318) == 0x318`, then compares `"Resource File V2.2"` (C++ `std::string` path); on success `arg1[0x80] = arg1[0x75]`. Matches the 117 reader's shape exactly, with the flag at `0x80` instead of `0x7d`. |
| `0x14007fd40` | `rda_header_write` | `xor edx,edx; mov r8d,0x318; lea rcx,[rbp-0x3c0]; call memset`, then `lea r9,[rel data_145050360] {"Resource File V2.2"}` into an assign helper — i.e. zero 792 bytes and stamp the magic, exactly like the 117 writer |
| `0x145050360` | `rda_magic_v22` | bytes `52 65 73 6f 75 72 63 65 20 46 69 6c 65 20 56 32 2e 32` = `Resource File V2.2` (read back from the database) |
| `0x140076ea0` | `rda_read_descriptor` | `0x140076ee2 mov r8d, 0x20` then `0x140076eeb call qword [rax+0x18]` with `rdx = this+0x3c0`; next position taken from `[+0x3d8]` (record `+0x18`). Same construction as the 117 `rda_read_descriptor`; verified in the local disassembly. |

## Archive open path — candidate, not established

`0x14007e480` has exactly **one** direct relationship to the 1800 header reader and also reaches
`rdsdk::CCryptUtils::SignResourceFile`, so its direction (open vs save) is **not established**. It is
deliberately left unnamed. The caller-side chain from the file-level scan —
`0x1400e0db0` (CheckFileIntegrity) → `0x1400813a0` (mount) → `0x140080500` → `0x14007e480` — is a
hypothesis, not a finding.

## Tool caveat worth keeping

`tools\annore\pe_vtable.py` will happily dump a region that is **not** a vtable. For
`0x140076d80` / `0x14007e480` the dumped table was `.pdata`: proof is
`(0x19a56af4 − 0x19a52000) / 12 = 1599` exactly, i.e. `RUNTIME_FUNCTION` entry 1599. The same
explanation covers the mixed table dumped earlier around `0x157737914` on the 117 side. Check the
stride before believing a dump: 12 bytes of `{Begin, End, UnwindInfo}` is `.pdata`; 4-byte RVAs in a
data section is a relative vtable.

The archive-class vtable reported by the file-level scan is `0x145050388` (stored by the constructor
`0x140076290`), with `+0x18` = read and `+0x48` = signing — **reported, not re-verified here**.

## Pinned cross references

Pinned tabs open in the 1800 database (`x`): `0x140076d80` reader · `0x14007fd40` writer ·
`0x145050360` magic. Saved afterwards so they persist with the view state.

## Deliberately not named

- `0x14007e480` — contains `strncmp(buf, "Resource File V2.2", n)` guarded by `cmp rbx, 0x104`.
  It is a magic comparison, but the meaning of the `0x104` (260) bound is not established, so it gets
  no name until that is understood. Naming it "reader" would repeat the mistake corrected in the 117
  notes.

## References, computed from the file bytes

`tools\annore\pe_refs.py` on the shipped 1800 executable:

```
target 0x145050360: 3 references
  lea 0x140076df8   (inside rda_header_read   0x140076d80)
  lea 0x14007e8fb   (inside 0x14007e480, the unnamed strncmp check)
  lea 0x140080124   (inside rda_header_write  0x14007fd40)
```

Same method as for 117: decode `REX 8D/8B modrm disp32` over the executable sections and compare
`next_instruction + disp` with the target — independent of any xref database.
