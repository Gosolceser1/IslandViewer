# Anno 1800 prop document loaders (.prp / .brp)

Anno 1800 only (Anno1800.exe, Binary Ninja view_3 + Ghidra `ghproj_anim`), decoded 2026-11-30 by Claude.

## Request (PROVEN)

- `0x141ddf610` walks the prop entries (stride 0x70) and calls the prop resolver `0x141e91ed0` with each entry's file
  name at `+8`, whatever its extension.
- `0x141e91ed0`: normalises the path, looks it up in the map at `+0xa8`; on a miss takes a prop object from the pool
  `sub_141f1cbd0(arg1+0x50)` (init `sub_141f06470`), then requests into that one object:
  - kind 0: the name as declared (`sub_141f78490(…, kind 0, obj, 0x60, 0)`);
  - kind 1: a copy with every `.prp` replaced by `.brp` (`u".prp"` 0x1451127f0 -> `u".brp"` 0x145202a88), same flags.
  A name that is already `.brp` is requested twice as `.brp` (nothing to replace).

## Parsers (PROVEN)

| function | input | reads | evidence |
|---|---|---|---|
| `0x141f04220` -> `0x141f05280` | text document | root `Prop`, then `MeshFileName` (0x145210458), materials, ... | the mode flag is set to 0 right before `if (flag) 0x14008c420 else 0x14008c860`, so it always takes the text parser; no `Prop` root -> `obj+0x20 |= 1`, returns 0 |
| `0x141f044d0` -> `0x141f05d00` | binary FileDB | `ProbeGrid` (0x1451ebc38), `LowPolyData` (0x1451ebc88) | the only code referencing both tags besides `0x141cc6140` (and `0x141cf1df0` for ProbeGrid) |
| `0x141f04df0` | - | writes a `Prop` document (serializer, editor/export side) | calls both parsers' counterparts; emits `Prop`, `</>\r\n` |

Shipped data: `tree_moderate_06_var1.prp` is text (`<Prop><Type>Plant</><MeshFileName>…_lod0.rdm</>…`);
`tree_moderate_06_var1.brp` is FileDB with only `Prop/ProbeGrid` (12 occlusion cells) and `Prop/LowPolyData`
(240 B vertices, 36 B indices, texture set, material).

## Consequence for a prop declared as `.brp` (INFERRED)

`moderate_3rdparty06_01`'s PropGrid declares `tree_moderate_06_var1.brp`. Kind 0 hands the binary `.brp` to the text
loader: no `Prop` root is found by the text tokenizer `0x14008c860` (it shows no binary detection in its first 50
lines), the object gets error bit `+0x20`, and no `MeshFileName` is read, so **no display mesh**. Kind 1 parses the
same `.brp` as FileDB: probes and the distance low-poly model only. INFERRED because the tokenizer's handling of binary
input was not followed to its end; the next check is a frame of that island in the game.

The viewer matches this today: the 6 instances are not drawn and are reported (`RO-PROP-DESCRIPTOR-RULE`); the former
viewer rule that opened the same-stem `.prp` was removed (commit `6f1ea83`). Not modelled: the `LowPolyData` distance
model for such a prop.
