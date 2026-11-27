# Anno 1800 — placed particles, placement gates and object state (2026-11-26)

Game: **Anno 1800** only. Nothing here is established for Anno 117.

Three defects, one rule.

1. The waterfall path read only configs and streams whose path contained `waterfall`; fountains, braziers,
   lamps and every other placed particle stream were never drawn.
2. The props walk ignored a `PROPCONTAINER`'s own transform: props were drawn unscaled, unturned and unshifted
   (the fire bowls' firewood on `colony02_3rdparty10_01` was drawn 6.2× too large — the "log piles").
3. Neither path knew which entries an object shows. The engine decides it per object from the object's
   **condition mask** and **running sequence**, both stored in the island's gamedata.

## 1. Evidence (exe + data)

| fact | evidence |
|---|---|
| Object condition mask is stored per placement | `Mesh/Conditions`: Mesh component serializer `0x141067810` line `FUN_1400997c0(ar, "Conditions" 0x1450f6878, comp+0x14, 0)` — **default 0**. Same function: `Flags`, `DyeColorDetail`, `Damage` (+0x2d, default 0), `Scale` (+0x40, default 1.0), `Orientation` (+0x30). |
| The mask reaches the render object unchanged | `0x141064f09`: `CALL 0x141c58f00` (render API, posts opcode **0x50 `OBJECT_SET_CONDITIONS`**) with `R8=[comp+0x10]` (object id), `R9=[comp+0x14]` (value), mask `0xffffffff`. Handler `0x141c5fce0`: `object+0xac = (~mask & old) \| (value & mask)`. Opcode names at `0x1451f0d10`; case table `0x141c53648` (0x50 → `0x141c48ee2`). |
| VISIBILITY test | `0x141cca420`: `if (Conditions == 0) visible; else visible = (ctx+0x34 & Conditions) != 0` (`TEST dword ptr [RDX+0x34],R8D` at `0x141cca43a`). Apply `0x141ccb080` fades by `AnimationTime`, mode 1 alpha / 2 scale. |
| COLOR apply | `0x141c952b0`: returns unapplied when `ApplyAlways` (bit 0 of +0x20) is 0 and `ctx+0x30 < 0`; mask zeroed unless `Conditions & mask`; first state with `Condition & mask != 0` (or `Condition == 0` for mask 0) is the target colour, else white. |
| Transformer readers | VISIBILITY `0x141ccb370` (+0x18 Conditions, +0x20 AnimationTime, +0x24 AnimationMode); COLOR `0x141c95780` (+0x18, +0x20 ApplyAlways/StartInvisible bits, states +0x28 stride 0x1c, Condition +0x14); DAMAGE `0x14f918080`; DAYNIGHT `0x14f91acf0`. Type ids `0x145f047c0` (31 names; VISIBILITY = 25). |
| Running sequence stored per placement | `Mesh/SequenceData/CurrentSequenceID` (9,686 placements, 39 ids); SequenceData default `0xffffffff` (`0x141067810`, `uStack_f8 = 0x3f800000ffffffff`). |
| A SEQUENCE plays a PARTICLE by index | `residence_tier01_normal_m_01.cfg`: SEQUENCE 1053, TrackElement `Type 1`, `ParticleID 0` (`riot_torch.rdp`), 1319–4318 ms; no ParticleID outside its document's list on any placed config. |
| `OBJECTLINK_TRANSFORM ModelID` indexes the document's MODEL list | `residence_tier04_07.cfg`: 3 MODELs, 5 containers linked to ModelID 0–2. |
| `PROPCONTAINER` carries its own ORIENTATION_TRANSFORM | `3rd_party_10_firebowl_fire_daynight.cfg`: pos (-0.0498, 0.01, 0.1056), `Scale 0.160295`; 7,917 placed containers with a non-identity transform on 45 islands (2,154 scaled). |

Data census (`SequenceCore --placement-fields`, 93,195 placements, 303 field paths): `Mesh/Conditions` on 29,124
placements (117 islands), always `134217728`; absent elsewhere → 0.

**INFERRED:** `ctx+0x30` in the COLOR apply is the running sequence (its default -1 matches). `ctx+0x34` is
the object mask `object+0xac` (both transforms read it; `0x141c7493d` passes `+0xac` into the per-object call).
**NOT FOUND:** which gameplay code sets further condition bits after creation (single-bit producers
`0x140ad76c0`/`0x140ad7b60`, four call sites), the bone pose for `BONELINK_TRANSFORM`, the event that starts a
one-shot `.rdp`, the effect of `DAYNIGHT_TRANSFORM`.

## 2. The rule (`ParticleGate`, `src/IslandEditor.Sequence/ParticleGate.cs`)

Per placed object, with `state = (Mesh/Conditions ?? 0, CurrentSequenceID ?? -1)`, an entry is held back when:

- a document SEQUENCE plays it (particles) and the placement does not run that sequence;
- `VISIBILITY_TRANSFORM` with `Conditions != 0` and `(Conditions & mask) == 0`;
- `COLOR_TRANSFORM` settles at alpha 0 (`ParticleGate.ColorAlpha`, the `0x141c952b0` rule);
- `DAMAGE_TRANSFORM` (damage 0); `BONELINK_TRANSFORM`; `ORIENTATION_TRANSFORM` whose conditions miss the mask;
- particles only: `OBJECTLINK_TRANSFORM`, a one-shot `.rdp`, an unknown transformer.

Meshes: `OBJECTLINK_TRANSFORM` composes `Models[ModelID]`'s frame (`ObjectConfig.LinkFrame`); a gated container
holds back every PROP in it; `ANIMATION_TRANSFORM`/`DISTANCESCALE_TRANSFORM` are drawn. The former
`StartInvisible` rule is the mask-0 / no-sequence case of the COLOR rule.

## 3. Population (all 301 islands, per-placement state)

`SequenceCore --particle-population`: 20,463 placed PARTICLE entries; **drawn 14,616 on 171 islands** (the name
filter drew 8,749 on 100). Held back: VISIBILITY 2,195, OBJECTLINK 1,281, SEQUENCE 870, DAMAGE 510, BONELINK 478,
COLOR 412, one-shot 59, ANIMATION 39, ORIENTATION 3. Every formerly drawn waterfall stream still draws.
Fountains drawn: park/city prop systems, `3rd_party_05_fountain_01`, ruined village. No island places a dam.

`SequenceCore --placed-models`: 277,706 placed drawable entries; **8,581 held back on 45 islands** — PROP
BONELINK 7,397 (inhabitants' hats and carried goods, formerly drawn at the figure's feet), MODEL VISIBILITY 493,
MODEL BONELINK 220, PROP VISIBILITY 198, CLOTH VISIBILITY 109, FILE VISIBILITY 59, COLOR 92, others 13.

## 4. Third-party islands (10) — renders

Close-up before/after for each (`screens-2026-11-26/thirdparty/*-close-{before,after-state}.png`) and the reported
view (`colony02_3rdparty10_01-userview-*`); D3D12 debug layer on every after frame, 0 validation messages.

- `colony02_3rdparty10_01`: log piles gone, fire bowls at their shipped 0.16 scale with flames; hedges placed by
  their containers.
- `moderate_3rdparty02_01`: the ambassador ship (`ambassador_ship.cfg`, mask 134217728, sequence 1000) is not drawn:
  its hull asks for bit 64, which its stored mask does not carry — the engine's creation state. Whether gameplay
  sets bit 64 later is NOT FOUND.
- `moderate_3rdparty06_01`: the chimney's sequence smoke now plays; the airship dock's bone-linked flags and sails
  are held back.
- `moderate_3rdparty03_01`: identical frame. Others: small prop/particle changes, all traced to the rule above.

## 5. Open

- `DAYNIGHT_TRANSFORM` not applied (lamps and fire bowls burn by day). `AdaptTerrainHeight`/`UNEVENTERRAIN_TRANSFORM`
  not applied on particle entries.
- Gameplay condition bits after creation; bone poses for BONELINK.
- The particle pass is the hand-ported `Waterfall.hlsl`, not the shipped `particle.fxo`.
- Composition order of ORIENTATION_TRANSFORM (child × parent) is taken from the existing props walk; it has not
  been re-confirmed in the exe in this pass.
