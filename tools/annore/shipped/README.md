# Shipped-data probes

Small C# tools that read the installed game through the project's own archive reader
(`IslandEditor.Formats`), so the shipped bytes are parsed by the same code the viewer uses.

All take the game root (the folder containing `maindata`) and write their output where told; none
writes to the game.

## `ShaderCacheProbe`

```
dotnet run --project tools\annore\shipped\ShaderCacheProbe -- "<game>" fx.tsv fxo.tsv [--extract <dir>]
```

| output | contents |
|---|---|
| `fx.tsv` | every shipped `data/shaders/fx/*.fx`: path, bytes, MD5 |
| `fxo.tsv` | every shipped `data/shaders/cache/*.fxo` path |
| `--extract <dir>` | the `.fx` bytes, for byte-level experiments |

Comparison: `tools\annore\re\compare_shader_cache.py`.

## `FxoProbe`

```
dotnet run --project tools\annore\shipped\FxoProbe -- <file.fxo>
```

Dumps one extracted container with `FxoEffect.Read`: the ordered defines, then the entry points.
Use it to inspect a single file; `FxoDump` does families.

## `FxoDump`

```
dotnet run --project tools\annore\shipped\FxoDump -- "<game>" <hash2|"all"> <out.tsv>
```

Reads every `.fxo` whose path contains the hash2 family, and writes path, sizes, whole/prefix/blob
MD5s, ordered defines, and entry points. `tools\annore\re\crack_hash3.py` consumes it.

## `ScriptGrep`

```
dotnet run --project tools\annore\shipped\ScriptGrep -- "<game>" <engine-python-api.tsv> <out.tsv>
```

Reads every `data/script/**/*.py` and records dotted references to the Python-bridge modules with
their match status against the API table. This is the shipped-script cross-check in
`docs/anno1800/engine/ENGINE-PYTHON-BRIDGE.md` section 9.

## `FxoDoc`

```
dotnet run --project tools\annore\shipped\FxoDoc -- "<game>" <hash2|"all"> <out.tsv>
dotnet run --project tools\annore\shipped\FxoDoc -- "<game>" --extract <pathListFile> <outDir>
```

Dumps the FileDB node tree of `.fxo` containers and extracts the paths in a list. Used for the
constant-header comparison in `docs/anno1800/engine/ENGINE-SHADER-FAMILIES.md`.

## `FxoDefs`

```
dotnet run --project tools\annore\shipped\FxoDefs -- "<game>" fxo-defs.tsv [filter]
```

Dumps every `.fxo` define record **in file order, including name-only defines as `NAME=`** — the
detail the hash3 rule needs. `tools/annore/re/hash3_rule.py` consumes it and reproduces 2,976
containers across 30 families.
