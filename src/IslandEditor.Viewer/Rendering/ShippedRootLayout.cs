using System.Collections.Generic;

namespace IslandEditor.Viewer;

	/// <summary>Root parameter indices of a prop technique, read from its FXO root parameters.</summary>
	internal sealed record ShippedRootLayout(int GlobalTable, int MaterialTable, int PerContext, int Instances, int VertexTable, IReadOnlyList<uint> RootSrvs)
	{
		/// <summary>Further root CBVs bound to the same <c>cbProp</c> batch as <see cref="Instances"/>.</summary>
		public IReadOnlyList<uint> InstanceAliases { get; init; } = [];
	}
