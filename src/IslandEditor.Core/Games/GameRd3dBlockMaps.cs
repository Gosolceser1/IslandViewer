using System.Collections.Generic;
using System.Linq;

namespace IslandEditor.Core.Games;

public sealed record GameRd3dBlockMaps(Rd3dBlockMapFormat GritMap, Rd3dBlockMapFormat? SlushMap, Rd3dBlockMapFormat? TintMap = null)
{
	public IReadOnlyList<Rd3dBlockMapFormat> Maps => new Rd3dBlockMapFormat[3] { GritMap, SlushMap, TintMap }.OfType<Rd3dBlockMapFormat>().ToArray();
}
