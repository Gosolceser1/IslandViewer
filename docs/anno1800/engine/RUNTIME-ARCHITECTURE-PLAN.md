# Anno 1800/117 — runtime architecture plan (design, preserved from the audit)

Preserved design note; the decode facts behind it live in `DECODE-LEDGER.tsv` and in code. Origin:
the 2026-11-30 architecture audit (deleted as a decode note after review).

## Target layers

```
discovery      GameInstall / GameFileDatabase / RdaFileSystem          (exists)
               + LooseFileScanner (maindata loose set)                (new)
               + OwnershipCheck (DLC/mods from config)                (new)
inventory      AssetRegistry: entry -> AssetId, Format, Reader,       (new, central)
               Size, OriginArchive, Duplicates, Status
formats        FormatInventory: extension -> handler | unsupported    (new, report)
pipeline       Reader -> Container -> Decompressor -> Decoder ->
               Parser -> Validator -> Resolver -> Relocator ->
               Allocator -> Loader -> Initializer -> Registrar ->
               ResourceManager -> Consumer                            (mostly exists per stage)
trace          AssetTrace: one record per stage per asset, emitted    (new)
               to the run report (asset.tsv)
graph          ContentGraph: typed references + dependency order      (new; GameLoader grows)
runtime        Component/Object model + builder                       (new; the largest item)
```

Rules: no names in code (roles resolve through the registry); every failure is a labelled record with
stage + asset id + engine citation; format handlers self-register by magic/extension; the two games keep
separate handlers and interpreters (`GameProfile` already separates them).

## Known gaps the plan addresses

1. no single asset registry (raw `RdaFileSystem.Files` only);
2. no format inventory (unsupported formats invisible);
3. no per-asset trace from file to consumer;
4. discovery limited to `maindata\file.db` (+ zip mods); loose files and DLC ownership outside it;
   `RdaFileSystem.Merge` keeps only the winning entry, so overrides/duplicates are invisible;
5. no object/component model or graph assembler; relocator behaviour UNKNOWN;
6. "resolved but never consumed" not accounted;
7. hardcoded-value debt measured: `docs/anno1800/audit/HARDCODE-AUDIT.md` (2,097 findings, 38 P0).

## Work order

1 audit burn-down → 2 discovery (loose files, DLC, duplicates keeping overrides) → 3 registry +
format inventory → 4 pipeline interface + AssetTrace → 5 dependency resolution behind the registry →
6 runtime object construction (after the relocator question) → 7 remaining consumers → 8–10 rendering,
lifecycle, verification per `DECODE-LEDGER.tsv`.
