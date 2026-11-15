# RTTI and vtables in `Anno1800.exe`

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

This is the executable's **class table**: every MSVC RTTI type descriptor, every complete-object
locator, and every vtable, read from the PE bytes. It is the object-model tree the named-method
map cannot show, because the names were obfuscated at link time.

## The layout (measured, then validated)

```
TypeDescriptor  { void* vftable; void* spare = 0; char name[]; }        name begins ".?A"
CompleteObjectLocator (x64)
  +0  u32 signature = 1
  +4  u32 offset
  +8  u32 cdOffset
  +12 u32 pTypeDescriptor   (RVA)
  +16 u32 pClassDescriptor  (RVA)
  +20 u32 pSelf             (RVA of the locator itself)
vtable  qword[-1] = locator, qword[0..] = function pointers
```

The RTTI block lives in **`.xtext`** (16.3 MB, executable but containing no `.pdata` entries), in
a contiguous `[locator][slots...][locator][slots...]` layout.

## Validation

| check | result |
|---|---|
| locators whose `pSelf` equals their own RVA | **24,963 / 24,963** |
| qword references to a locator | one per locator, all in `.xtext` |
| vtable followed immediately by the next locator | **23,903 / 24,963** |
| documented `rd3d::CMessageQueue` vtable `0x1451f1a60` | counts **11** slots, matching the Ghidra dump |

The slot-count rule: a slot is a pointer into `.text` or `.text1` (the two sections that hold
every `.pdata` function); `.xtext` pointers are data. Counting `CMessageQueue` with `.xtext`
included gives 19+, which is the observable failure mode of the wrong rule.

Cross-check against vtables already documented from Ghidra before this table existed:

| documented address | result in this table |
|---|---|
| `0x1451f1a60` (`rd3d::CMessageQueue`, 11 slots) | `. ?AVZED`, **11 slots** |
| `0x1451fb550` (pass-type vtable) | 9 slots |
| `0x1451fa460` | 15 slots |
| `0x145206d78` | 18 slots |
| `0x145207208` (documented as a *slot*) | not a start; it is slot 3 of `0x1452071f0` (28 slots) |

## Counts

| item | count |
|---|---:|
| TypeDescriptors | **30,000** |
| of which classes `. ?AV` | 28,122 |
| of which structs `. ?AU` | 1,715 |
| of which other `. ?A` prefixes | 163 |
| CompleteObjectLocators | **24,963** |
| vtables | **24,963** |
| distinct classes owning a vtable | **22,427** |
| classes with more than one vtable | 2,040 |
| most vtables on one class | 9 |
| total vtable slots | **240,052** |
| TypeDescriptors not referenced by any vtable | 7,573 |
| vtables holding at least one named slot | 237 |
| named slots | 329 |

28,122 + 1,715 + 163 = 30,000 descriptors. A type can own several vtables, so the 24,963
vtable rows are a different population (22,427 distinct types).

The 7,573 descriptors with no vtable are types that are never used polymorphically (or whose
vtable was folded); their names are still in `engine-rtti-types.tsv`.

## Slot-count distribution (top 15)

| slots | vtables |
|---:|---:|
| 3 | 5,493 |
| 10 | 5,269 |
| 6 | 3,438 |
| 4 | 2,176 |
| 5 | 1,486 |
| 9 | 1,449 |
| 1 | 1,087 |
| 2 | 936 |
| 15 | 586 |
| 12 | 214 |
| 8 | 192 |
| 11 | 181 |
| 48 | 150 |
| 16 | 140 |
| 7 | 132 |

Maximum: **422 slots** (2 vtable(s)).

## Largest vtables

| class | vtable | slots |
|---|---|---:|
| `.?AVBFNI` | `0x145340f88` | 422 |
| `.?AVBFMN` | `0x145341cc0` | 422 |
| `.?AVGDL` | `0x14532e620` | 348 |
| `.?AVBEMS` | `0x14532f108` | 348 |
| `.?AVFWT` | `0x14532c718` | 320 |
| `.?AVBEMK` | `0x14532d298` | 320 |
| `.?AVGDZ` | `0x145411488` | 284 |
| `.?AVBNKJ` | `0x145411d70` | 284 |
| `.?AVFWJ` | `0x145313718` | 282 |
| `.?AVBCZH` | `0x145313ff0` | 282 |

## Most-reused slot targets

| function | appearances | note |
|---|---:|---|
| `0x14004ee00` | 36,625 | (no log-string name) |
| `0x1400783c0` | 12,391 | (no log-string name) |
| `0x140068c00` | 8,816 | (no log-string name) |
| `0x1400fb630` | 7,268 | (no log-string name) |
| `0x1443d7da0` | 6,200 | (no log-string name) |
| `0x14004eb10` | 4,560 | (no log-string name) |
| `0x140559d50` | 4,227 | (no log-string name) |
| `0x1423f1e40` | 4,130 | (no log-string name) |
| `0x140056210` | 2,959 | (no log-string name) |
| `0x14006b010` | 2,650 | (no log-string name) |
| `0x14006abe0` | 1,858 | (no log-string name) |
| `0x140be8710` | 1,519 | (no log-string name) |

These are the engine's default virtual bodies (for example `0x14004ee00` is
`_guard_check_icall`, a 1-byte `ret 0` stub outside `.pdata`).

## The named bridge

The class names are obfuscated (`.?AVBZD`, `. ?AVNCM`), so a vtable cannot be named from RTTI. But
**237 vtables** contain at least one slot whose function carries a log-string name. They are the
places where the two maps meet. Largest examples:

| class | vtable | slots | named slots | first named slot |
|---|---|---:|---:|---|
| `.?AVVIS` | `0x145149380` | 26 | 7 | slot 17: `0x1410e8fe0` `rdgs::CLogisticNode::ReserveStorageSpace` |
| `.?AVRSN` | `0x14514bdb0` | 26 | 7 | slot 17: `0x1410e8fe0` `rdgs::CLogisticNode::ReserveStorageSpace` |
| `.?AVSQR` | `0x14510a298` | 11 | 6 | slot 1: `0x140bac430` `rdgs::CEventRouter::OnSessionEvent` |
| `.?AVRSY` | `0x1450f4048` | 36 | 4 | slot 15: `0x1410efaa0` `rdgs::CLogisticNode::OnPrepareSendTransporter` |
| `.?AVSJQ` | `0x145106cc0` | 36 | 4 | slot 15: `0x1410efaa0` `rdgs::CLogisticNode::OnPrepareSendTransporter` |
| `.?AVVHU` | `0x1451484d8` | 52 | 4 | slot 2: `0x14108fdf0` `rdgs::CPropertyMonument::Init` |
| `.?AVVIS` | `0x145149258` | 36 | 4 | slot 15: `0x1410efaa0` `rdgs::CLogisticNode::OnPrepareSendTransporter` |
| `.?AVRSO` | `0x14514b960` | 36 | 4 | slot 15: `0x1410efaa0` `rdgs::CLogisticNode::OnPrepareSendTransporter` |
| `.?AVRSN` | `0x14514bc88` | 36 | 4 | slot 15: `0x1410efaa0` `rdgs::CLogisticNode::OnPrepareSendTransporter` |
| `.?AVSJV` | `0x14514bff0` | 36 | 4 | slot 15: `0x1410efaa0` `rdgs::CLogisticNode::OnPrepareSendTransporter` |
| `.?AVSJV` | `0x14514c118` | 26 | 4 | slot 17: `0x1410e8fe0` `rdgs::CLogisticNode::ReserveStorageSpace` |
| `.?AVSEV` | `0x145104c80` | 32 | 3 | slot 2: `0x140ab9890` `rdgs::IIncident::OnStop` |
| `.?AVEAQ` | `0x14514b7c0` | 6 | 3 | slot 2: `0x1410fa110` `rdgs::CTrain::HandleNextWaypoint` |
| `.?AVZFP` | `0x1451f3b70` | 31 | 3 | slot 1: `0x141d44780` `rd3d::CDevice3D12::Create` |
| `.?AVBAEM` | `0x1452a0610` | 21 | 3 | slot 1: `0x141f640f0` `Settings::GameSettings::SetVersionInfo` |

Those same slots name obfuscated classes: `ENGINE-VTABLE-NAMES.md` recovers the class codes
with two or more matching slots (for example `ZFP` = `rd3d::CDevice3D12`, `SQR` =
`rdgs::CEventRouter`, `VIS`/`RSN` = `rdgs::CLogisticNode`). It is an annotation, not a rename.

## Files

- `engine-rtti-types.tsv` - all 30,000 descriptors: `type_descriptor, mangled_name, class_code, kind, has_vtable, vtable, slots, vtable_count`.
- `engine-vtables.tsv` - all 24,963 vtables: `vtable, section, locator, type_descriptor, class, class_code, slots, first_slot, last_slot, named_slot, named_name`.

## Limits

- The mangled names are **obfuscated four-letter codes**. Nothing here claims a semantic class
  name; `class_code` is the only stable identifier.
- 984 vtables are not followed by a locator (last in a block or a non-RTTI neighbour) and 76 are
  followed by zero; their counts still stop at the first non-code qword.
- Slot counts are for the **complete-object** vtable only. MSVC may emit additional
  base-class sub-vtables that are not separately preceded by a locator.
- `.xtext` has no `.pdata` entries, so code pointers inside it are not functions and are not
  counted as slots.

## Reproduce

```
python tools\annore\re\rtti_scan.py Anno1800.exe rtti-vtables.tsv
python tools\annore\re\rtti_publish.py Anno1800.exe rtti-vtables.tsv
```
