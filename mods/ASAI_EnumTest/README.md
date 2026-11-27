# ASAI Enum Max Test

Asset-level acceptance test for the extended enums. Install this folder into
`Documents\Anno 1800\mods\` next to `ASAI_CustomNPC_Test` (the dataset patch) with the
`python35.dll` proxy installed, then start the game.

`modinfo.json` **must** use the localized object form (`{"English": ...}`); plain strings
crash the loader at `Load mods` before any mod is logged.

## ModOps

| enum | asset | path | value |
|---|---|---|---|
| ParticipantID | profile 2001000001 | `/Values/Profile/ParticipantID` | `Mod65534` |
| UniqueType | monument 1010489 | `/Values/BuildingUnique/Uniques/Item[UniqueType='Monument01']/UniqueType` | `Mod32747` |
| SocketScopeRadiusOverlapCategory | town hall 100415 | `/Values/ItemContainer/SocketScopeRadiusOverlapCategory` | `Mod32762` |
| FreeAreaType | hunter cabin 1010558 | `/Values/FreeAreaProductivity/FreeAreaType` | `Mod10` |

## Result (2026-11-16)

All four values load: `Loading complete`, game alive, no AV in `%TEMP%\asai_crash_trace.log`.

UniqueType was binary-searched: `Mod21`, `Mod1000`, `Mod10000`, `Mod20000`, `Mod30000`,
`Mod32000`, `Mod32400`, `Mod32500`, `Mod32650`, `Mod32710`, `Mod32740`, `Mod32744`,
`Mod32746`, `Mod32747` load; `Mod32748` and `Mod32749` crash at `exe+0x20a9ec0`
(`FUN_1420a9d50`, a generic 4-byte vector copy, AV read 0 / -1). The engine's usable
ceiling is index 32765 (`Mod32747`), so the extension is capped at 32,766 entries and the
dataset no longer ships `Mod32748`/`Mod32749`.

Acceptance is not gameplay proof: the crash shows UniqueType is read, but building the
monument with the new value in a real session is still untested.
