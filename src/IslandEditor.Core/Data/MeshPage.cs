using System.Collections.Generic;
using IslandEditor.Core.Localization;

namespace IslandEditor.Core.Terrain;

/// <summary>
/// One <c>.tmc</c> chunk-mesh page, as the engine's <c>CTerrainMeshPage</c> sees it: a
/// <c>width</c> × <c>height</c> grid of clusters.
///
/// <para>Document shape (proved on <c>meshes/2/0x0.tmc</c> of <c>moderate_3rdparty06_01</c> with
/// <c>SequenceCore --doc-tree</c>):</para>
/// <code>
/// Meshes                        [width(4), height(4)]
///   map
///     None                      [Indices(2-byte elements), Vertices(16-byte elements), UsedMaterialBits(4)]
///       GroundObjects           one child per ground object (0x70-byte records in memory)
///     None                      …
///     (width*height clusters)
/// </code>
///
/// <para>Addresses: per-cluster reader <c>0x141ddecd0</c>, cluster-grid walker
/// <c>0x141e238b0</c>, single-cluster variant <c>0x141e280e0</c>. The engine names exactly six
/// strings in this path — <c>"Meshes"</c>, <c>"map"</c>, <c>"Vertices"</c>, <c>"Indices"</c>,
/// <c>"UsedMaterialBits"</c>, <c>"GroundObjects"</c> — so <c>width</c>/<c>height</c> are written
/// but never read by the engine; they are recorded here as data, not as a reader field.</para>
///
/// <para>See <c>docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md</c>. The geometry is decoded by
/// <see cref="IslandEditor.Core.Data.NuggetVertexCodec"/>; the vertex and index widths are fixed
/// by <see cref="IslandEditor.Sequence.MeshPageReader.Measure"/>.</para>
/// </summary>
public sealed class MeshPage
{
	public TerrainPageKey Key { get; set; }

	public List<MeshCluster> Clusters { get; set; } = new List<MeshCluster>();

	public string OriginalRelativePath { get; set; } = string.Empty;

	public Dictionary<string, string> RawUnknownFields { get; set; } = new Dictionary<string, string>();

	/// <summary>
	/// <c>Meshes/width</c>, a 4-byte int. Shipped value 32 at every one of the eight LOD levels of
	/// <c>moderate_3rdparty06_01</c>. Meaning is inferred from the data (32 × 32 = the 1,024
	/// cluster nodes the page carries), not from a reader — the engine never names this attribute.
	/// </summary>
	public int DeclaredWidth { get; set; }

	/// <summary><c>Meshes/height</c>, a 4-byte int. Same provenance as <see cref="DeclaredWidth"/>.</summary>
	public int DeclaredHeight { get; set; }

	/// <summary>Number of clusters the page claims. No in-file field carries this; it is
	/// <see cref="DeclaredWidth"/> × <see cref="DeclaredHeight"/> for a well-formed page.</summary>
	public int DeclaredClusterCount { get; set; }

	public int ParsedClusterCount { get; set; }

	public bool ContainsStructuredMeshPayload { get; set; }

	public bool HasDecodedPayload { get; set; }

	public bool HasEditablePayload { get; set; }

	/// <summary>16 for every shipped page. <c>141ddf2dd  TEST AL,0xf</c> in <c>0x141ddecd0</c>
	/// rejects a <c>Vertices</c> attribute that is not a multiple of it.</summary>
	public int VertexStride { get; set; }

	/// <summary>Superseded: the height is <c>+0x2</c> of the vertex, not a component of a wider
	/// integer (see <c>functions_terrain_internal.fxh:8</c>). Kept for saved-project compatibility.</summary>
	public int? ProbableHeightComponentIndex { get; set; }

	/// <summary>Superseded by the shipped vertex shader's input signature
	/// (<c>include/terrain.fxh:482-487</c>). Kept for saved-project compatibility.</summary>
	public string VertexLayoutHypothesis { get; set; } = string.Empty;

	public string CoordinateRanges { get; set; } = string.Empty;

	public string DecodeStatus { get; set; } = TextCatalog.T("Unknown");

	public string DecodeNotes { get; set; } = string.Empty;
}
