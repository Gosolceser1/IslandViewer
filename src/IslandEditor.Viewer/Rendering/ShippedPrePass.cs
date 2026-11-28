using System.Collections.Generic;
using IslandEditor.Formats.Effects;
using Vortice.Direct3D12;

namespace IslandEditor.Viewer;

	/// <summary>One compiled depth pre-pass technique: its own root signature, pipeline (its own state block) and root slots.</summary>
	internal sealed class ShippedPrePass
	{
		public required string Technique { get; init; }
		public required string StateBlock { get; init; }
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		public required ShippedRootLayout Layout { get; init; }
	}
