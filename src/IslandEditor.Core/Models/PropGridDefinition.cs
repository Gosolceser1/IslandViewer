using System.Collections.Generic;

namespace IslandEditor.Core.Models;

public sealed class PropGridDefinition
{
	public List<string> FileNames { get; set; } = new List<string>();

	public List<PropGridInstanceDefinition> Instances { get; set; } = new List<PropGridInstanceDefinition>();
}
