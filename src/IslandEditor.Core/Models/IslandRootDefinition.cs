using System.Collections.Generic;
using IslandEditor.Core.Common;

namespace IslandEditor.Core.Models;

public sealed class IslandRootDefinition
{
	public int MapSize { get; set; }

	public Int2 ActiveMapGrid { get; set; }

	public RectI ActiveMapRect { get; set; }

	public List<uint> ActiveMapGridBits { get; set; } = new List<uint>();

	public List<SlotObjectDefinition> SlotObjects { get; set; } = new List<SlotObjectDefinition>();

	public Dictionary<string, string> RawUnknownFields { get; set; } = new Dictionary<string, string>();
}
