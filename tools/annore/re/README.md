# `Anno1800.exe` exposure tools

Reproducible extractors for the knowledge in `docs/anno1800/engine/`. They read the executable
(or its Ghidra inventory) and write the published TSVs/Markdown; they never write to the game.

Requirements: Python 3 with `numpy` and (optionally) `capstone`; a Ghidra project for the
decompiler-text path; the game's `Anno1800.exe`.

Paths are derived from this file's location (`tools/annore/re` -> repo root), so the scripts can be
run from any working directory. The executable is always a command-line argument.

## Named-method tree

1. `powershell tools\annore\ghidra.ps1 inventory` — writes `%TEMP%\opencode\annore\inventory\`
   (`sections.tsv`, `imports.tsv`, `functions.tsv`, `strings.tsv`, `tree.txt`, `explorer.html`).
2. Build a 4-column symbols TSV from the inventory: `namespace`, `class`, `method`,
   `string_address` (header included). This is the list of `namespace::Class::Method` log strings.
3. `python map_symbols.py Anno1800.exe symbols.tsv mapped.tsv` — maps each string address to the
   `.pdata` function whose body references it.
4. `python callgraph.py Anno1800.exe mapped.tsv engine-callgraph.tsv callgraph-summary.txt` —
   direct `E8` edges between named functions.
5. `python render_tree_doc.py <inventory> mapped.tsv engine-callgraph.tsv callgraph-summary.txt` —
   writes `ENGINE-TREE.md` and `engine-tree.tsv`. (The merged TSV is the input the other scripts
   read as `engine-tree.tsv`.)

`full_callgraph.py Anno1800.exe ENGINE-CALLGRAPH-FULL.md engine-callgraph-hubs.tsv` builds the
whole-population graph over all 279,568 `.pdata` functions.

## Storm/Phoenix registry

- `verify_phoenix_frame.py Anno1800.exe engine-phoenix-registry.tsv out.tsv` — machine-code parse
  (Capstone, RBP frame normalisation); writes the 6-column machine table.
- `render_registry_doc.py out.tsv` — writes `engine-phoenix-registry.tsv` and
  `ENGINE-PHOENIX-MODULES.md`.
- `phoenix_table.py Anno1800.exe phoenix_reg.c phoenix-table.tsv` — the independent decompiler-text
  parse (`ghidra.ps1 py-query` produces `phoenix_reg.c`).
- `phoenix.py Anno1800.exe inventory\strings.tsv phoenix.tsv` — the discovery pass: every
  `Phoenix::*` string, its qword/table references and code references.

## RTTI, vtables and class hierarchy

Run in this order (each reads the previous output from `docs/anno1800/engine`):

1. `rtti_scan.py Anno1800.exe rtti-vtables.tsv` — type descriptors, locators, vtables, slot counts.
2. `rtti_publish.py Anno1800.exe rtti-vtables.tsv` — `engine-rtti-types.tsv` and
   `ENGINE-RTTI-VTABLES.md` (copy `rtti-vtables.tsv` to `engine-vtables.tsv` first, or pass the
   published path).
3. `rtti_hierarchy.py Anno1800.exe` — `engine-class-hierarchy.tsv` and
   `ENGINE-CLASS-HIERARCHY.md`.
4. `vtable_names.py Anno1800.exe` — `engine-vtable-names.tsv` and `ENGINE-VTABLE-NAMES.md`.
5. `verify_tables.py Anno1800.exe` — re-reads 25 random rows of each published table.

## PE map

`pe/` contains the stdlib-only parser and its renderer:

```
python tools\annore\re\pe\pe_map.py Anno1800.exe --out <out-dir>
python tools\annore\re\pe\pe_doc.py Anno1800.exe <out-dir>
python tools\annore\re\pe\crosscheck.py Anno1800.exe <out-dir>\pe_map.json   # requires pefile
python tools\annore\re\pe\validate.py Anno1800.exe <out-dir>\pe_map.json
```

## Shader cache

The shipped-data probe is a C# project (it reuses the game's own archive reader):

```
dotnet run --project tools\annore\shipped\ShaderCacheProbe -- "<game>" fx.tsv fxo.tsv
python tools\annore\re\compare_shader_cache.py fx.tsv fxo.tsv docs\anno1800\engine
```

It writes `engine-shader-cache.tsv` and reports hash1/hash2 coverage over all 56,832 `.fxo`.

To test the hash3 rule on real containers, dump one family and run the candidate search:

```
dotnet run --project tools\annore\shipped\FxoDump -- "<game>" <hash2> family.tsv
python tools\annore\re\crack_hash3.py family.tsv [source-name]
```

The rule itself is now established (`MD5(stem|variant|GlobalDefines|LocalDefines)`); reproduce the
2,976 matches with:

```
dotnet run --project tools\annore\shipped\FxoDefs -- "<game>" fxo-defs.tsv
python tools\annore\re\hash3_rule.py fx.tsv fxo-defs.tsv --tsv hash3.tsv
```

`crack_hash3.py` accepts a candidate only if it matches every row of the family; `hash3_rule.py`
reports per-family match counts and exits non-zero if the expected families regress.

## Python bridge

The extraction is a Ghidra pass documented in `ENGINE-PYTHON-BRIDGE.md`. The shipped-script
cross-check is `tools\annore\shipped\ScriptGrep` (C#), which reads the `.py` files through the
archive reader and compares the references with `engine-python-api.tsv`.

## Static scans by address window

`exe_store_scan.py` is the read-only `stores` tool the Binary Ninja MCP does not offer. It decodes a
window with Capstone and lists every write to `[reg+disp]` (store mnemonic, bytes, `.pdata` function
and engine name), so a field writer can be found without decompiling a whole window by hand:

```
python -I tools\annore\re\exe_store_scan.py "<game>\Bin\Win64\Anno1800.exe" ^
    --start 0x141d00000 --end 0x141dd0000 --disp 0x70,0x68,0x78 --out stores.tsv
```

Stack-relative stores are filtered (`--include-stack` keeps them), RIP-relative stores are always
dropped (globals are not object fields), and the decoder resynchronises one byte across data/padding
so one bad byte does not end the window early. `capstone` is imported from
`%TEMP%\opencode\pydeps` or `%LOCALAPPDATA%\IslandEditor\pydeps` when it is not installed globally.

## Conventions

- Every published number is recomputed from the binary or the shipped archive; no value is typed
  in from a previous document.
- A claim is only called confirmed when two independent methods agree. The scripts print both
  sides (machine code vs decompiler text, stdlib PE parser vs `pefile`, …).
- `engine-*.tsv` in `docs/anno1800/engine/` is the published evidence; this directory is only the
  code that produces it.
