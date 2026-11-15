# Class hierarchy of `Anno1800.exe` (MSVC RTTI)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Every polymorphic class's base list, read from the ClassHierarchyDescriptors the locators
point at. This is the *inheritance* tree; `ENGINE-RTTI-VTABLES.md` is the dispatch table.

## Layout (validated)

```
locator+16 -> ClassHierarchyDescriptor
  { u32 signature=0; u32 attributes; u32 numBaseClasses; u32 baseArrayRva; }
baseArray   numBaseClasses x u32 -> BaseClassDescriptor
BaseClassDescriptor
  { u32 tdRva; u32 numContainedBases; i32 mdisp; i32 pdisp; i32 vdisp; u32 attributes; }
base[0] = the class itself; base[1..] = its bases, most-derived first.
```

Validation: every accepted class has `base[0] == its own TypeDescriptor`. Rejected classes:

| reason | classes |
|---|---:|
| **accepted** | **22,427** |

## Counts

| item | value |
|---|---:|
| distinct classes with a base list | **22,427** |
| unique base edges (self excluded) | **38,493** |
| classes with no base other than self | 667 |
| classes with 1 base | 10,808 |
| classes with 2+ bases (multiple inheritance) | 10,952 |
| maximum base count | 17 |

A class may own several vtables; the locator table has 24,963 vtables for 22,427 classes.
The graph is deduplicated by TypeDescriptor, so each class contributes one base list.

## Depth distribution

| inheritance depth | classes |
|---:|---:|
| 0 | 667 |
| 1 | 16,647 |
| 2 | 3,600 |
| 3 | 935 |
| 4 | 401 |
| 5 | 66 |
| 6 | 24 |
| 7 | 13 |
| 8 | 14 |
| 9 | 10 |
| 10 | 11 |
| 11 | 11 |
| 12 | 12 |
| 13 | 4 |
| 14 | 6 |
| 15 | 6 |

The hierarchy is **wide, not deep**: 16,647 of 22,427 classes sit at depth 1, and for the largest
bases almost every descendant is also a direct child (which is why the two right-hand columns
of the next table agree).

## Most-derived bases

| class | direct children | descendants |
|---|---:|---:|
| `BCBW` | 4,421 | 4,421 |
| `BCBV` | 4,402 | 4,402 |
| `NJF` | 3,720 | 3,720 |
| `NCS` | 1,913 | 1,913 |
| `FXH` | 1,434 | 1,434 |
| `FXI` | 1,174 | 1,174 |
| `BAQQ` | 928 | 928 |
| `BBYG` | 712 | 712 |
| `NTC` | 648 | 648 |
| `NTD` | 647 | 647 |
| `NTB` | 621 | 621 |
| `OHA` | 535 | 535 |

## Deepest hierarchies (one path shown)

| class | depth | chain to root |
|---|---:|---|
| `BFQV` | 15 | `BFQY` -> `BFTE` -> `BFTM` -> `BFTB` -> `BFTC` -> `BFSZ` -> `BFTA` -> `BFTF` -> `BFTG` -> `BFTD` -> `GCS` -> `BFJX` -> `GCA` -> `BBYG` -> `FXH` |
| `BFQK` | 15 | `BFQJ` -> `BFTH` -> `BFTT` -> `BFTJ` -> `BFTK` -> `BFSZ` -> `BFTA` -> `BFTF` -> `BFTG` -> `BFTD` -> `GCS` -> `BFJX` -> `GCA` -> `BBYG` -> `FXH` |
| `BFRE` | 15 | `BFRA` -> `BFTH` -> `BFTT` -> `BFTJ` -> `BFTK` -> `BFSZ` -> `BFTA` -> `BFTF` -> `BFTG` -> `BFTD` -> `GCS` -> `BFJX` -> `GCA` -> `BBYG` -> `FXH` |
| `BFQR` | 15 | `BFQU` -> `BFQX` -> `BFQS` -> `BFTJ` -> `BFTK` -> `BFSZ` -> `BFTA` -> `BFTF` -> `BFTG` -> `BFTD` -> `GCS` -> `BFJX` -> `GCA` -> `BBYG` -> `FXH` |
| `BFRJ` | 15 | `BFRI` -> `BFTH` -> `BFTT` -> `BFTJ` -> `BFTK` -> `BFSZ` -> `BFTA` -> `BFTF` -> `BFTG` -> `BFTD` -> `GCS` -> `BFJX` -> `GCA` -> `BBYG` -> `FXH` |
| `BFRC` | 15 | `BFRB` -> `BFTH` -> `BFTT` -> `BFTJ` -> `BFTK` -> `BFSZ` -> `BFTA` -> `BFTF` -> `BFTG` -> `BFTD` -> `GCS` -> `BFJX` -> `GCA` -> `BBYG` -> `FXH` |
| `BFQY` | 14 | `BFTE` -> `BFTM` -> `BFTB` -> `BFTC` -> `BFSZ` -> `BFTA` -> `BFTF` -> `BFTG` -> `BFTD` -> `GCS` -> `BFJX` -> `GCA` -> `BBYG` -> `FXH` |
| `BFQJ` | 14 | `BFTH` -> `BFTT` -> `BFTJ` -> `BFTK` -> `BFSZ` -> `BFTA` -> `BFTF` -> `BFTG` -> `BFTD` -> `GCS` -> `BFJX` -> `GCA` -> `BBYG` -> `FXH` |
| `BFRA` | 14 | `BFTH` -> `BFTT` -> `BFTJ` -> `BFTK` -> `BFSZ` -> `BFTA` -> `BFTF` -> `BFTG` -> `BFTD` -> `GCS` -> `BFJX` -> `GCA` -> `BBYG` -> `FXH` |
| `BFQU` | 14 | `BFQX` -> `BFQS` -> `BFTJ` -> `BFTK` -> `BFSZ` -> `BFTA` -> `BFTF` -> `BFTG` -> `BFTD` -> `GCS` -> `BFJX` -> `GCA` -> `BBYG` -> `FXH` |
| `BFRI` | 14 | `BFTH` -> `BFTT` -> `BFTJ` -> `BFTK` -> `BFSZ` -> `BFTA` -> `BFTF` -> `BFTG` -> `BFTD` -> `GCS` -> `BFJX` -> `GCA` -> `BBYG` -> `FXH` |
| `BFRB` | 14 | `BFTH` -> `BFTT` -> `BFTJ` -> `BFTK` -> `BFSZ` -> `BFTA` -> `BFTF` -> `BFTG` -> `BFTD` -> `GCS` -> `BFJX` -> `GCA` -> `BBYG` -> `FXH` |

## Files

- `engine-class-hierarchy.tsv` - every unique edge: `child_td, child_code, base_td, base_code, num_bases`.

## Limits

- Names remain the obfuscated four-letter codes; `class_code` is the identifier.
- 2,536 vtables are additional base-subobject vtables of classes already in the graph.
- Classes rejected above have no usable base list; they are not in the graph.
- Depth is the longest path over the recorded edges; `numContainedBases` is not used.

