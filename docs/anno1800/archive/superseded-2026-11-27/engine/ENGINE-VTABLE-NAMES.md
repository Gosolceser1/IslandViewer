# Naming the obfuscated RTTI classes

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

The RTTI class names in this binary are four-letter codes (`.?AVZED`), but a vtable's slots
point at real functions, and many of those functions carry an engine log-string name of the form
`namespace::Class::Method`. The owner of the most named slots is therefore a candidate name for
the class behind the code.

This is the bridge between `engine-vtables.tsv` and `engine-tree.tsv`. It names structure; it
does not rename the binary.

## Counts

| item | value |
|---|---:|
| vtables holding at least one named slot | **237** |
| of which one owner has 2+ votes | **49** |
| single-vote candidates | 188 |

## Classes with 2+ matching slots (strong)

| class code | vtable | slots | named | semantic name | votes |
|---|---|---:|---:|---|---:|
| `VIS` | `0x145149380` | 26 | 7 | `rdgs::CLogisticNode` | 7/7 |
| `RSN` | `0x14514bdb0` | 26 | 7 | `rdgs::CLogisticNode` | 7/7 |
| `SQR` | `0x14510a298` | 11 | 6 | `rdgs::CEventRouter` | 6/6 |
| `RSY` | `0x1450f4048` | 36 | 4 | `rdgs::CLogisticNode` | 4/4 |
| `SJQ` | `0x145106cc0` | 36 | 4 | `rdgs::CLogisticNode` | 4/4 |
| `VIS` | `0x145149258` | 36 | 4 | `rdgs::CLogisticNode` | 4/4 |
| `RSO` | `0x14514b960` | 36 | 4 | `rdgs::CLogisticNode` | 4/4 |
| `RSN` | `0x14514bc88` | 36 | 4 | `rdgs::CLogisticNode` | 4/4 |
| `SJV` | `0x14514bff0` | 36 | 4 | `rdgs::CLogisticNode` | 4/4 |
| `EAQ` | `0x14514b7c0` | 6 | 3 | `rdgs::CTrain` | 3/3 |
| `ZFP` | `0x1451f3b70` | 31 | 3 | `rd3d::CDevice3D12` | 3/3 |
| `VHU` | `0x1451484d8` | 52 | 4 | `rdgs::CPropertyMonument` | 2/4 |
| `SJV` | `0x14514c118` | 26 | 4 | `rdgs::CLogisticNode` | 2/4 |
| `SEV` | `0x145104c80` | 32 | 3 | `rdgs::IIncident` | 2/3 |
| `BAEM` | `0x1452a0610` | 21 | 3 | `CBloombergInterface` | 2/3 |
| `` | `0x1454a1598` | 8 | 3 | `ConnectionManager::FileConnection` | 2/3 |
| `RFB` | `0x1450ebe18` | 70 | 2 | `rdgs::CCameraSequenceManager` | 2/2 |
| `RHV` | `0x1450ec620` | 54 | 2 | `rdgs::CAIUnitManager` | 2/2 |
| `RTN` | `0x1450ee7e0` | 12 | 2 | `rdgs::CTriggerDescription` | 2/2 |
| `RVR` | `0x1450f3ab8` | 46 | 2 | `rdgs::CMetaGameObjectManager` | 2/2 |
| `RSY` | `0x1450f3f18` | 37 | 2 | `rdgs::CLogisticNode` | 2/2 |
| `RTV` | `0x1450fb4a8` | 12 | 2 | `rdgs::CTriggerDescription` | 2/2 |
| `RYH` | `0x1450fb510` | 12 | 2 | `rdgs::CTriggerDescription` | 2/2 |
| `SEW` | `0x145104950` | 32 | 2 | `rdgs::IIncident` | 2/2 |
| `SEM` | `0x145104b78` | 32 | 2 | `rdgs::IIncident` | 2/2 |
| `SEU` | `0x145104d88` | 32 | 2 | `rdgs::IIncident` | 2/2 |
| `SEN` | `0x145104e90` | 32 | 2 | `rdgs::IIncident` | 2/2 |
| `SJQ` | `0x145106be8` | 26 | 2 | `rdgs::CLogisticNode` | 2/2 |
| `TZJ` | `0x145115ac8` | 36 | 2 | `rdgs::CPropertyResidence7` | 2/2 |
| `TZF` | `0x1451180d8` | 52 | 2 | `rdgs::CPropertyFactory7` | 2/2 |
| `CZG` | `0x145122638` | 52 | 2 | `rdgs::CPropertyFactory7` | 2/2 |
| `VIS` | `0x145149130` | 36 | 2 | `rdgs::CLogisticNode` | 2/2 |
| `VIF` | `0x145149a10` | 27 | 2 | `rdgs::CPropertyIncidentResolver` | 2/2 |
| `EAP` | `0x14514b7f8` | 6 | 2 | `rdgs::CTransporter` | 2/2 |
| `RSO` | `0x14514b830` | 37 | 2 | `rdgs::CLogisticNode` | 2/2 |
| `RSN` | `0x14514bb60` | 36 | 2 | `rdgs::CLogisticNode` | 2/2 |
| `SJV` | `0x14514be90` | 43 | 2 | `rdgs::CLogisticNode` | 2/2 |
| `ZDX` | `0x1451ec688` | 31 | 2 | `rd3d::CDevice3D` | 2/2 |
| `ZHY` | `0x1451f2af8` | 5 | 2 | `rd3d::CGUIFontWin` | 2/2 |
| `ZFT` | `0x1451f32b0` | 9 | 2 | `rd3d::CPermanentGPUDescriptorPool12` | 2/2 |
| `ZFM` | `0x1451f34e0` | 30 | 2 | `rd3d::CCommandManager12` | 2/2 |
| `ZFN` | `0x1451f3d10` | 82 | 2 | `rd3d::CTransientGPUDescriptorPool12` | 2/2 |
| `ZJA` | `0x1451f5210` | 31 | 2 | `rd3d::CDevice3D11` | 2/2 |
| `ZRC` | `0x1452069c0` | 29 | 2 | `nu::CNuggetsAPIImpl` | 2/2 |
| `BRCL` | `0x145499dd0` | 3 | 2 | `CAkIOHookBlockingImpl` | 2/2 |
| `BREY` | `0x14549cdd8` | 7 | 2 | `MarkerVariableLengthWriter` | 2/2 |
| `BREZ` | `0x14549ce18` | 5 | 2 | `HttpVariableLengthWriter` | 2/2 |
| `BRHZ` | `0x1454a1128` | 6 | 2 | `CrashAnalyser` | 2/2 |
| `BRIP` | `0x1454a3810` | 7 | 2 | `MarkerVariableLengthWriter` | 2/2 |

Single-vote candidates are in `engine-vtable-names.tsv` but are not listed here: an inherited
base slot alone cannot identify the class.

## Worked examples

- `. ?AVZFP` at `0x1451f3b70` (31 slots) has three named slots, all `rd3d::CDevice3D12` - the
  D3D12 device class.
- `. ?AVSQR` at `0x14510a298` has six named slots, all `rdgs::CEventRouter`, so the class is an
  event-router implementation.
- `. ?AVVIS` / `. ?AVRSN` logistic-node vtables have 7/7 `rdgs::CLogisticNode` slots.

## Limits

- A vtable contains its base classes' slots too, so the majority owner can be a base class when
  the derived class overrides little. The vote count is printed for exactly this reason.
- The mapping is evidence from named virtuals, not from a symbol table. The code remains the
  stable identifier; use the name as an annotation.
- 175 of the 237 bridges are single-vote and should be treated as candidates.

## Files

- `engine-vtable-names.tsv` - every bridge: `class_code, vtable, slots, named_slots, semantic_name, owner_votes, evidence`.

