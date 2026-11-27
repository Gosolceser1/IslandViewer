using System.Collections.Generic;

namespace IslandEditor.Core.Games;

// RequiredGameplayBlocks: PROVEN — the six names are direct children of GameSessionManager in a
//   shipped gamedata.data (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §3.1).
//
// NormalMapMeshLodLimit: NOT FOUND. No shipped file states a LOD limit for the normal-map mesh, and
//   no named function in the captured corpus mentions one. Scan performed: `named.c` (45,596,920 B)
//   and `named.c.index.tsv` (5,121 names) for "NormalMap", "NormalMapMesh", "LodLimit", "LODLimit" —
//   zero hits. The value this profile used to carry (5) had two equally consistent readings — the
//   base plus 4 levels of `Terrain/AllNormalMapLevels`, or the five mesh-bearing LOD rows of
//   docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md:135-144 — and no reader anywhere in `src\`. Two readings and no source is
//   UNKNOWN, so the member is null: a null means "the installed game does not state this", never a
//   substitute number.
public sealed record GameIslandValidation(IReadOnlyList<string> RequiredGameplayBlocks, int? NormalMapMeshLodLimit);
