using System.Collections.Generic;
using System.Numerics;
using IslandEditor.Formats.Effects;
using Vortice.Direct3D12;

namespace IslandEditor.Viewer;

	internal sealed class ShippedPlantMesh
	{
		public required ShippedPlantVariant Variant { get; init; }
		public required int MaterialSlot { get; init; }
		public required ID3D12Resource?[] VertexBuffers { get; init; }
		public required uint Stride { get; init; }
		public required bool IsTree { get; init; }

		/// <summary>The .prp <Colors> palette; empty when the prop carries none.</summary>
		public IReadOnlyList<Vector3> Palette { get; init; } = [];
	}
