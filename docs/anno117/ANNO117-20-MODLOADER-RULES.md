# The mod loader's rules, and what they mean for porting

Game: 117        Topic: port
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Source: <https://jakobharder.github.io/anno-mod-loader/> — read 2026-11-07. Pages read in full:
Overview, **Anno 117 Changes**, **File Structure**, **Modinfo**, **Loading Order**, **Get Started
(ModOps)**, **CFG/FC patches**, **Install**. Pages not read: Basic Types, Groups and Conditions,
Dynamic Content, Item Lists, InfoTips, Options, Lua Scripts, Debug, Profiles.

## The rules that matter

| rule | 117 | 1800 | source |
|---|---|---|---|
| `modinfo.json` required in the mod root | yes | yes | File Structure, Modinfo |
| `"Anno"` value | **8** | **7** (optional but recommended) | Modinfo |
| `"Difficulty"` | **mandatory** (mods load without it, log error) | — | Modinfo, Anno 117 Changes |
| base game files live under | **`data/base/...`** | `data/config/...` | Anno 117 Changes, File Structure |
| mod content root | `data/<your name>/**` | `data/<your name>/**` | File Structure |
| mod folders | `<user>/Anno 117/mods/`, `<install>/Anno 117/mods/` | `<user>/Anno 1800/mods/`, `<install>/Anno 1800/mods/` | Install |
| zip mods | — | yes, but **"island files are known to have problems when loaded from .zip files"** | Install |
| link files (`.lnk`) | "will come back for Anno 117, currently untested" | **yes — "useful to duplicate islands under a different path"** | File Structure |
| `.cfg` patching | documented for **1800** only | an XML file with the same name + `.xml` | CFG/FC patches |
| `.fc` patching | — | same-name `.xml`, `$auto` ids | CFG/FC patches |
| load order | two phases, `LoadAfter`, `"*"` = late phase | same | Loading Order |
| text ids | **LineIDs** (Oasis), not GUIDs | GUIDs | Anno 117 Changes |
| safe GUID / LineID range | 1,337,471,142 – 2,147,483,647 (personal: 2,001,000,000 – 2,001,009,999) | same | Anno 117 Changes |
| asset ModOp | short form (`Merge="Building"`), direct `<Asset>` without ModOp; needs the `AssetList/Groups` workaround once | legacy `Type=`/`Path=` form | Get Started, Anno 117 Changes |

## What this means for a port — and what it does not

**The loader is a file overlay plus an XML patch engine. It does not transform binary documents.**
It can place a file at a path, replace one, or patch `assets.xml`/`templates.xml`/`export.bin` by
XPath at load. It cannot convert an `.a7m` from one schema to the other, and it cannot synthesise the
fields one game has and the other lacks.

Consequences, per direction:

1. **Placement is solved.** A ported island can ship under `data/<mod>/...`; on 1800 a `.lnk` can
   point a vanilla island path at it ("duplicate islands under a different path"), so the engine can
   find it without the vanilla archive being touched. On 117 the `.lnk` mechanism is **untested**, so
   placement there means shipping the file at the exact expected path.
2. **Conversion is not solved by the loader.** The document transform has to happen before the mod is
   built (see [17-PORT-TOOLING.md](ANNO117-17-PORT-TOOLING.md): our writer re-encodes both schemas
   byte-identically, so the transform is mechanically possible).
3. **Registration is partly solved.** `assets.xml`/`templates.xml` patches can add or alter the
   records that make content reachable, and the GUID ranges are documented. Whether an island itself
   needs such a record is a separate question (see [16-PORT-ENGINE.md](ANNO117-16-PORT-ENGINE.md)).
4. **Two loader facts that can silently break a port:**
   - island files from a **zip** are known to have problems — ship a folder;
   - 117 requires `"Anno": 8` (and `Difficulty`), so a mod built with 1800's `"Anno": 7` is simply
     not loaded by 117.

## The `.cfg` patch, tested live

Static evidence was already unambiguous, so the probe only had to prove the loader *runs* the path.
A minimal mod in `<user>/Anno 117/mods/zz-deepseek-patchprobe` (`modinfo.json` with `"Anno": 8`,
`"Difficulty": "unchanged"`) shipped one file:

```
data/dlc03/graphics/egypt/environment/props/decals/egypt_mud_decal_01/egypt_decal_mud_edge_01_a.cfg.xml
  <ModOps><ModOp Type="remove" Path="/DeepseekProbeNotPresent" /></ModOps>
```

One launch, then `mods\mod-loader.log`:

```
[14:52:17.086] [info] Enabled mod: ...\mods/zz-deepseek-patchprobe  (patchprobe-deepseek@1.0.0)
[14:52:17.175] [warning] patchprobe-deepseek: No matching node for Path "/DeepseekProbeNotPresent"
               (data/dlc03/graphics/egypt/environment/props/decals/egypt_mud_decal_01/egypt_decal_mud_edge_01_a.cfg.xml:1)
[14:52:17.267] [info] FilesChanged: true
[14:52:17.268] [info] Patching completed in 0s
```

So **Anno 117 patches `.cfg` files through `<name>.cfg.xml`**, with the target file and line reported
on failure — the published page's "1800 only" badge is simply out of date. The probe mod was removed
and the game stopped afterwards; the Documents mods folder is back to `profiles`, `profile.txt`,
`mod-loader.log`.

The patch was a deliberate no-op (`/DeepseekProbeNotPresent`), so nothing in the game data changed —
the proof is that the loader parsed the file, resolved the target `.cfg` and evaluated the XPath.

## Open questions this raises

- **Is `.cfg` patching available for 117?** **Yes — proven** (above), and the code path is
  `FUN_14040c950`: `.cfg.xml` (`0x1454a14d0` → `0x14040cb22`), `.fc.xml` (`0x1454a1508` →
  `0x14040cc29`) and `export.bin.xml` (`0x1454a14e8` → `0x14040ca32`) are compared in the same
  function that emits `{}: Can't find file to patch: {}` (`0x1454a1518` → `0x14040d151`).
- Does the 117 loader accept `.lnk` in its "old form"? **No `.lnk` string exists in the binary**
  (raw scan of 396,163,064 B), so treat 117 placement as "ship the file at the exact expected path".
- Does an island need an `assets.xml`/`templates.xml` record at all, or is the pool folder scan
  enough? That is [16-PORT-ENGINE.md](ANNO117-16-PORT-ENGINE.md)'s question.
