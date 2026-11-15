using System.Collections.Generic;

namespace IslandEditor.Core.Games;

// ShaderID -> family.
//
// What is shipped: the ids themselves. A building's `.cfg` carries `<ShaderID>8</ShaderID>`
// (data/graphics/buildings/3rd_party/3rd_party_01/3rd_party_01.cfg:23, and `1` at :77).
//
// What is NOT shipped: the id -> effect mapping. The game selects the effect host-side and no file
// under `data/` maps an id to an `.fx`, so every entry in the table this record is built with is
// this project's decoding, NOT a value read from the install. It is declared into the provenance
// ledger as a literal (GameProfiles.DeclareLiterals), so the session report lists each id next to
// the streamed values instead of hiding it.
//
// (The former comment here cited `docs/GAME-RENDER-INVENTORY.md` — NOT FOUND (removed 2026-11-14) — gap 5. That document does not exist
// in this tree — `docs\` holds no file by that name. The evidence above replaces the citation.)
//
// An id with no entry stays null and the object pass reports it as UnknownShader.
public sealed record GameObjectShaders(IReadOnlyDictionary<int, ObjectShaderFamily> Families)
{
	public ObjectShaderFamily? For(int shaderId)
	{
		ObjectShaderFamily value;
		return Families.TryGetValue(shaderId, out value) ? new ObjectShaderFamily?(value) : ((ObjectShaderFamily?)null);
	}
}
