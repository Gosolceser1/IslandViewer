using System.Collections.Generic;
using IslandEditor.Formats.Effects;
using Vortice.Direct3D12;

namespace IslandEditor.Viewer;

	internal sealed class ShippedPlantVariant
	{
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Opaque { get; init; }
		public required ID3D12PipelineState Fade { get; init; }
		public required uint GlobalTable { get; init; }
		public required uint MaterialTable { get; init; }
		public required uint PerContext { get; init; }
		public required uint Instances { get; init; }
		public required int VertexTable { get; init; }
		public required IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> Buffers { get; init; }

		/// <summary>Root SRV parameters, e.g. <c>cLightClusterBuffer</c> (constants_light.fxh:45). A root descriptor has no bounds check and must never be left unset.</summary>
		public required IReadOnlyList<uint> RootSrvs { get; init; }

		/// <summary>
		/// The colour pass behind the depth pre-pass: the default technique's state slot 0 (<c>sbPlant</c> prop_plant.fx:1027-1035,
		/// <c>sbGrass</c> prop_terrain_object.fxh:838-846: ZFunc EQUAL, no depth write). Null when the pre-pass is not built.
		/// </summary>
		public ID3D12PipelineState? Equal { get; init; }

		/// <summary>The compiled <c>PlantNormalsDepth</c> / <c>GrassNormalsDepth</c> technique of the same .fxo; null when absent.</summary>
		public ShippedPrePass? PrePass { get; init; }

		/// <summary>The compiled shadow technique (<c>PlantShadow</c>/<c>PropShadow</c>/<c>GrassShadow</c>) for the shadow map; null when absent or empty.</summary>
		public ShippedPrePass? Shadow { get; init; }

		/// <summary>Further root CBVs that bind <c>cbProp</c> (prop_simple_pbr's <c>PropDefault</c> declares it for the PS at b1 too).</summary>
		public IReadOnlyList<uint> InstanceAliases { get; init; } = [];

		/// <summary>Material-table width as the technique declares it (CBVs then SRVs); 0 when the family's writer does not use it.</summary>
		public int MaterialCbvs { get; init; }
		public int MaterialSrvs { get; init; }

		/// <summary>Space-2 SRV register to RDEF name.</summary>
		public IReadOnlyDictionary<int, string> MaterialSrvNames { get; init; } = new Dictionary<int, string>();
	}
