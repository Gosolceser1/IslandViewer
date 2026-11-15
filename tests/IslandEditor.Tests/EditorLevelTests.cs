using System.Text;
using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// The <c>.a7me</c> reader. The shipped population (301 islands, <c>--editor-level-audit</c>) covers
/// the happy path only — every shipped document is well formed — so the branches that report a
/// malformed document are pinned here with in-memory fixtures instead of being left untested.
/// </summary>
public class EditorLevelTests
{
	private sealed class MemorySource(params (string Path, string Text)[] files) : IGameDataSource
	{
		private readonly Dictionary<string, byte[]> _files = files.ToDictionary(
			file => file.Path,
			file => Encoding.UTF8.GetBytes(file.Text),
			StringComparer.OrdinalIgnoreCase);

		public IEnumerable<string> Paths => _files.Keys;

		public bool TryFind(string path, out GameSourceEntry entry)
		{
			if (_files.TryGetValue(path, out byte[]? bytes))
			{
				entry = new GameSourceEntry(path, bytes.Length, 0, -1);
				return true;
			}
			entry = default;
			return false;
		}

		public byte[] Read(string path) => _files[path];
	}

	private const string Shipped =
		"""
		<AnnoEditorLevel>
		  <FileVersion>3</FileVersion>
		  <Dimensions>
		    <X>128</X>
		    <Z>128</Z>
		  </Dimensions>
		  <ChunkSize>
		    <X>64</X>
		    <Z>64</Z>
		  </ChunkSize>
		  <Chunks>
		    <Column>
		      <Chunk>0x0</Chunk>
		      <Chunk>0x1</Chunk>
		    </Column>
		    <Column>
		      <Chunk>1x0</Chunk>
		      <Chunk>1x1</Chunk>
		    </Column>
		  </Chunks>
		</AnnoEditorLevel>
		""";

	[Fact]
	public void Reads_the_fields_and_the_full_chunk_grid()
	{
		MemorySource source = new(("island.a7me", Shipped));

		EditorLevel level = Assert.IsType<EditorLevel>(EditorLevelFile.TryRead(source, "island.a7me", out string? error));

		Assert.Null(error);
		Assert.Equal(3, level.FileVersion);
		Assert.Equal(128, level.DimensionX);
		Assert.Equal(128, level.DimensionZ);
		Assert.Equal(64, level.ChunkSizeX);
		Assert.Equal(2, level.GridColumns);
		Assert.Equal(2, level.GridRows);
		Assert.Equal(4, level.DistinctChunkCount);
		Assert.True(level.ListsFullGrid);
		Assert.Empty(EditorLevelFile.StructureFindings(level));
	}

	[Fact]
	public void A_cell_outside_the_declared_grid_is_reported()
	{
		MemorySource source = new(("island.a7me", Shipped.Replace("<Chunk>1x1</Chunk>", "<Chunk>1x2</Chunk>")));

		EditorLevel level = Assert.IsType<EditorLevel>(EditorLevelFile.TryRead(source, "island.a7me", out _));

		Assert.Equal(1, level.OutOfGridChunks);
		Assert.Contains(EditorLevelFile.StructureFindings(level), finding => finding.Contains("outside the 2x2 grid", StringComparison.Ordinal));
	}

	[Fact]
	public void A_column_whose_index_disagrees_with_its_cells_is_reported()
	{
		MemorySource source = new(("island.a7me", Shipped.Replace("<Chunk>1x0</Chunk>", "<Chunk>0x0</Chunk>")));

		EditorLevel level = Assert.IsType<EditorLevel>(EditorLevelFile.TryRead(source, "island.a7me", out _));

		Assert.Equal(1, level.ColumnIndexMismatches);
		Assert.Contains(EditorLevelFile.StructureFindings(level), finding => finding.Contains("<Column> index", StringComparison.Ordinal));
	}

	[Fact]
	public void A_cell_that_does_not_read_as_XxY_is_counted()
	{
		MemorySource source = new(("island.a7me", Shipped.Replace("<Chunk>1x1</Chunk>", "<Chunk>east</Chunk>")));

		EditorLevel level = Assert.IsType<EditorLevel>(EditorLevelFile.TryRead(source, "island.a7me", out _));

		Assert.Equal(1, level.UnparsedChunks);
		Assert.Contains(EditorLevelFile.StructureFindings(level), finding => finding.Contains("do not read as XxY", StringComparison.Ordinal));
	}

	[Fact]
	public void A_document_whose_root_is_not_AnnoEditorLevel_is_not_read()
	{
		MemorySource source = new(("island.a7me", "<AnnoEditorLevels><FileVersion>3</FileVersion></AnnoEditorLevels>"));

		EditorLevel? level = EditorLevelFile.TryRead(source, "island.a7me", out string? error);

		Assert.Null(level);
		Assert.Contains("AnnoEditorLevels", error, StringComparison.Ordinal);
	}

	[Fact]
	public void Bytes_that_are_not_xml_are_not_read()
	{
		MemorySource source = new(("island.a7me", "\u0001\u0002 not xml"));

		EditorLevel? level = EditorLevelFile.TryRead(source, "island.a7me", out string? error);

		Assert.Null(level);
		Assert.False(string.IsNullOrEmpty(error));
	}

	[Fact]
	public void A_missing_document_is_absent_rather_than_an_error()
	{
		MemorySource source = new(("island.a7me", Shipped));

		EditorLevel? level = EditorLevelFile.TryRead(source, "other.a7me", out string? error);

		Assert.Null(level);
		Assert.Null(error);
	}

	[Fact]
	public void An_extent_that_disagrees_with_the_rd3d_header_names_both_values()
	{
		MemorySource source = new(("island.a7me", Shipped));
		EditorLevel level = Assert.IsType<EditorLevel>(EditorLevelFile.TryRead(source, "island.a7me", out _));
		IslandSceneHeader header = new(
			GridWidth: 12288,
			GridHeight: 12288,
			MaterialMapWidth: null,
			MaterialMapHeight: null,
			MaterialIDBlockSize: null,
			TintMapWidth: null,
			TintMapHeight: null,
			TintPageSize: null,
			NodeSize: null,
			PageSize: null,
			MinMeshLevel: null,
			NodesPerMeshCluster: null,
			UnitScale: 0.03125f,
			UsingSplitImageHeightMaps: null,
			HeightPageBorderTexels: null,
			MaterialSetFileName: null);

		IReadOnlyList<string> findings = EditorLevelFile.ExtentFindings(level, header);

		// 12288 * 0.03125 = 384 WS, the document says 128: both are printed, neither is preferred.
		Assert.Equal(2, findings.Count);
		Assert.All(findings, finding => Assert.StartsWith("NOT FOUND", finding, StringComparison.Ordinal));
		Assert.Contains(findings, finding => finding.Contains("128 WS", StringComparison.Ordinal) && finding.Contains("384 WS", StringComparison.Ordinal));
	}

	[Fact]
	public void A_matching_extent_produces_no_finding()
	{
		MemorySource source = new(("island.a7me", Shipped));
		EditorLevel level = Assert.IsType<EditorLevel>(EditorLevelFile.TryRead(source, "island.a7me", out _));
		IslandSceneHeader header = new(
			GridWidth: 4096,
			GridHeight: 4096,
			MaterialMapWidth: null,
			MaterialMapHeight: null,
			MaterialIDBlockSize: null,
			TintMapWidth: null,
			TintMapHeight: null,
			TintPageSize: null,
			NodeSize: null,
			PageSize: null,
			MinMeshLevel: null,
			NodesPerMeshCluster: null,
			UnitScale: 0.03125f,
			UsingSplitImageHeightMaps: null,
			HeightPageBorderTexels: null,
			MaterialSetFileName: null);

		Assert.Empty(EditorLevelFile.ExtentFindings(level, header));
	}
}
