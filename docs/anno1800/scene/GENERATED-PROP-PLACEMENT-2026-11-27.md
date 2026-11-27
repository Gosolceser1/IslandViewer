# Anno 1800: generated-prop placement (the CPU step after `prop_generate.fx`)

Game: 1800        Topic: scene
Status: current
Last verified: 2026-11-27
Supersedes: the "NOT recovered" rows of `VEGETATION-SCATTER-2026-11-12.md` §6.3/§6.4 and
`CBPROPGENERATE-RECOVERY-2026-11-12.md` §5.1

Recovered from `Anno1800.exe`, project `ghproj_anim`, function **`FUN_141f02fa0`** (the consumer of the
`cGeneratedProps` read-back, called per queued (chunk, section) record by `FUN_141efd4a0`). Every row was
checked on the instructions (`disasm 0x141f03140 0x141f03200`, `disasm 0x141f03500 0x141f03840`) and every
literal decoded with `ghidra.ps1 const`, not by eye. Implemented in
`src/IslandEditor.Sequence/GeneratedPropPlacement.cs`.

**Result: the pick, scale, yaw and palette index are a deterministic hash of the record position. There is no
unseeded random draw.** The 2026-11-12 capture test missed it because it hashed the wrong inputs.

| step | rule | evidence |
|---|---|---|
| record count | element 0 of the read-back; capped at `0x17f` (383) | `if (*puVar9 < 0x17f) … else 0x17f` |
| record | 5 dwords `{Type, X, Y, Z, MaterialSlot}`, records 1..count | `141f03140 LEA R14,[RAX+RAX*4]`, loads `+0x4/+0xc/+0x10` |
| skip | material slot's ground-type index `== 1` (`None`); a slot past the vector keeps 0 | `141f03165 CMP/JNC`, `141f0316d CMP R11D,1 / JZ` |
| hash | `v0=(int)z; v1=f(v0)+(int)x; 4×(v0+=g(v1)), 3×(v1+=f(v0))`, `f(v)=((v<<4)+0xa341316c)^((v>>5)+0xc8013ea4)^(v+0x9e3779b9)`, `g(v)=((v<<4)+0xad90777d)^((v>>5)+0x7e95761e)^(v+0x9e3779b9)` | `141f03185 CVTTSS2SI R8D,XMM8` (z), `141f031ac CVTTSS2SI EAX,XMM7` (x), `141f03193..141f032ab` |
| prop pick | first prop with `(gt==0 \|\| gt==materialGt) && Vegetate==(Type!=0) && Probability!=0` and `hash%100 < Σ Probability` | `141f032ae MOV EAX,0x51eb851f / MUL / IMUL EAX,EDX,0x64`, prop fields `+0x48/+0x4c/+0x59` |
| footprint | `r = |model bound|`; cells `floor(x−r)..ceil(x+r)` × `floor(z−r)..ceil(z+r)` in the free-cell bit grid (`this+0x1b8`, dims `+0x1a8/+0x1ac`, row words `+0x1b0`); keep if `free/total ≥ 0.33` | `141f03514-141f03551 SQRTSS`, `0x144c0af48`/`0x14499c1dc`, `141f035e9-141f03617 BT`, `141f03659 COMISS XMM11` = `[0x14550d644]` **0.33** |
| t | `(hash % 0xffff) / 65535` | `141f03688 MOV EAX,0x80008001 … IMUL ECX,EDX,0xffff`, `141f036b1 DIVSS XMM6,XMM14` = `[0x14550dfd0]` **65535.0** |
| scale | `(1, lerp(MinScaleFactor, MaxScaleFactor, t), 1)` at `+0x5c/+0x60/+0x64` | `141f036b6-141f036ca`, `XMM12` = `[0x14550d868]` **1.0**, `141f037c0 UNPCKLPS`, `141f037c4 MOVSD [+0x5c]`, `141f037ca MOV [+0x64]` |
| rotation | quaternion `(0, −sin h, 0, cos h)`, `h = t·2π·0.5` → yaw `−t·2π` | `XMM15` = `[0x14550dc44]` **6.2831855**, `[0x14550d700]` **0.5**, `XMM13` = `[0x14550f8c0]` **−0.0** (sign flip), lanes `141f03787-141f037bc`, store `141f037d3 MOVUPS [+0x4c]` |
| position | the record's `X,Y,Z` (Y = the shader's terrain height) | `141f036cf MOVSD / 141f036d5 [+0x40]`, `141f036e2 [+0x48]` |
| flags | `+0x78 = (AdaptTerrainHeight ? 3 : 2) \| 0x20` | `141f037d8 CMP [R13+0x58]`, `141f037ec CMOVNZ`, `141f037f7 OR EAX,0x20` |
| palette index | `+0x80` bits 6..9 = `hash & 0xf` | `141f0380a AND 0xfffffc3f`, `141f0381d-141f03826` |

**Independent check of the hash (shipped source):** the keys and round structure are the shipped
`TeaRand` (`data/shaders/include/functions.fxh`, "GPU variant from M. Olano, HPG 2010":
`k = {0xa341316c, 0xc8013ea4, 0xad90777d, 0x7e95761e}`, `delta = 0x9e3779b9`). The CPU step is
`TeaRand((int)x, (int)z)` run for **4** rounds, returning `v1`. The 2026-11-12 test used one round, which is
why it found no correlation. `GeneratedPropPlacementTests` checks the C# hash against a line-by-line
transcription of the shader function.

The capture's non-uniform scales (`VEGETATION-SCATTER` §6.3: "40 carry a non-uniform scale") agree with the
`(1, s, 1)` scale, an independent check.

## Still open

* **The free-cell bit grid** at `this+0x1b8`: its producer is not traced. Until it is, the viewer treats every
  cell as free and prints that as a `RenderOmission`.
* How `hash & 0xf` maps onto a `.prp` palette with fewer than 16 `<Colors>` (modulo or clamp) is read by the
  instance's colour packer, not traced here.
