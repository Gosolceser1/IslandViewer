namespace IslandEditor.Core.Games;

// The schema version and container GUID a mod's `modinfo.json` carries.
//
// Both members are NOT FOUND for Anno 1800 and are null. Measured: the 34 shipped `modinfo.json`
// files under `-mods\` carry neither a game-version field nor that GUID, no `docs\*.md` (a glob with
// no single target, NOT FOUND (removed 2026-11-14)) mentions
// either, and the literals this record used to hold (7 and "112140") had no reader in `src\` and no
// shipped source (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §2.5). A writer must omit both fields rather than
// invent them; nothing in this tree reads them today.
public sealed record GameModPackaging(int? ModInfoGameVersion, string? IslandContainerGuid);
