# The runtime shader cache (`Documents\Anno 1800\shaders\precompiled`)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

The game does not only read the shipped `data/shaders/cache`; when an effect variant has no shipped
`.fxo`, it compiles it and writes the result into the user's Documents directory. This is **user
state**, not shipped data, but it is the same container format and it cross-checks the naming rule.

| item | value |
|---|---:|
| path on this machine | `C:\Users\vadim\OneDrive\Documents\Anno 1800\shaders\precompiled` |
| `.fxo` files | **81** |
| distinct `hash1` | **1** (`1322b0adf14ac311be950389d1a13dc9`) |
| distinct `hash2` | **5** |
| hash2 equal to a shipped `.fx` MD5 | **81 / 81** |
| empty-`LocalDefines` hash3 rule matches | **0 / 81** |

## Families present

| stem | files |
|---|---:|
| `phoenix_gui` | 55 |
| `street` | 18 |
| `model_pbr` | 4 |
| `local_update_mask_blur` | 2 |
| `debug` | 2 |

The names are shipped sources: `street`, `phoenix_gui`, `model_pbr`, `debug`,
`local_update_mask_blur`. Every `hash2` equals the MD5 of that `.fx` in `maindata`, so the runtime
cache uses the same naming rule as the shipped cache.

## What this settles

- **hash1** is the same constant in the runtime cache (81/81).
- **hash2 = MD5(`.fx` bytes)** holds for runtime-compiled files too, including `phoenix_gui`,
  which has **no** shipped `.fxo`.
- Two of the nine previously "unused" sources are compiled on demand: `phoenix_gui` (55
  variants) and `local_update_mask_blur` (2). The other seven were not exercised in this user's
  cache; that is an absence in the cache, not a missing source.
- **hash3 with empty `LocalDefines` matches 0/81.** The runtime files are compiled for the
  user's material/renderer state, so they carry a non-empty `LocalDefines` vector. This is
  consistent with the 52,128 shipped containers that also need one; it is not a counterexample
  to the rule.

## Corroboration from the shipped log

A public Anno 1800 crash log shows the engine's own path and the same first two fields:

```
Documents\Anno 1800\shaders\precompiled\1322b0adf14ac311be950389d1a13dc9_
e1c0cff2adaf8a9c7b202f290dab22c0_<hash3>.fxo
```

`e1c0cff2adaf8a9c7b202f290dab22c0` is the MD5 of `data/shaders/fx/phoenix_gui.fx` in this
install, so the path, `hash1` and `hash2` agree with the local cache. The public log is a lead;
the local 81 files are the evidence.

## Consequence for the viewer

The runtime cache is **user state**. The viewer may read it as a cache (the same way it reads the
client config), but it must not present a runtime-compiled `.fxo` as shipped game data. The
shipped source (`data/shaders/fx/*.fx`) and the shipped cache remain authoritative; a missing
runtime file is not a missing asset.

Data: `engine-shader-runtime-cache.tsv` (81 rows). Reproduce by listing the directory and running
`FxoProbe` on each file; the hash is `MD5(stem||GlobalDefines|)`.

