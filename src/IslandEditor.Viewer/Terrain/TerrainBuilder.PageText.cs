using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Runtime.InteropServices;
using IslandEditor.Core.Common;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;
// Core.Terrain also declares a MeshPage; the terrain chunk-mesh page used here is the Sequence reader.
using MeshPage = IslandEditor.Sequence.MeshPage;

namespace IslandEditor.Viewer;

public static partial class TerrainBuilder
{
	/// <summary>Every same-named attribute's content, concatenated in document order.</summary>
	private static byte[] ConcatAttributes(FileDbNode node, string name)
	{
		List<byte> bytes = [];
		foreach (FileDbAttribute attribute in node.All(name))
		{
			bytes.AddRange(attribute.Content.ToArray());
		}
		return bytes.ToArray();
	}

	/// <summary>
	/// FileDB text is UTF-16LE when every second byte is zero (the same rule the scene loader uses
	/// for the rd3d strings), UTF-8 otherwise. The .tmc GroundObjects FileName is UTF-16LE.
	/// </summary>
	private static string DecodePageText(ReadOnlySpan<byte> bytes)
	{
		if (bytes.Length >= 2 && bytes.Length % 2 == 0)
		{
			bool wide = true;
			for (int i = 1; i < bytes.Length; i += 2)
			{
				if (bytes[i] != 0)
				{
					wide = false;
					break;
				}
			}
			if (wide)
			{
				return Encoding.Unicode.GetString(bytes).TrimEnd('\0');
			}
		}
		return Encoding.UTF8.GetString(bytes).TrimEnd('\0');
	}

	/// <summary>
	/// True when a mesh page actually carries geometry. The island ships page records at levels that
	/// contain no <c>Meshes/map/None</c> node; selecting such a level as the finest would build the
	/// whole mesh from coarser fallback levels.
	/// </summary>
	private static bool HasGeometry(GameIslandPage page, IGameDataSource source, GameProfile profile)
	{
		try
		{
			MeshPage decoded = MeshPageReader.Decode(page, source.Read(page.Path), profile.FileDb);
			FileDbDocument document = FileDbDocument.Read(decoded.Document, profile.FileDb, page.Path);
			foreach (FileDbNode node in document.Nodes())
			{
				if (!string.Equals(node.Path, "Meshes/map/None", StringComparison.Ordinal))
				{
					continue;
				}
				FileDbAttribute? verticesAttribute = node.Attribute("Vertices");
				FileDbAttribute? indicesAttribute = node.Attribute("Indices");
				if (verticesAttribute != null && indicesAttribute != null
					&& verticesAttribute.Value.Content.Length > 0
					&& indicesAttribute.Value.Content.Length > 0)
				{
					return true;
				}
			}
		}
		catch (Exception ex)
		{
			// A page that cannot be decoded contributes no geometry. Say so here: this check picks the
			// start LOD level, and a silent false would move the island to a coarser level unexplained.
			Console.WriteLine($"NOT FOUND  mesh page {page.Path} did not decode while choosing the start LOD level: {ex.GetType().Name}: {ex.Message}");
		}
		return false;
	}

	private static FileDbDocument? ReadRd3d(GameIsland island, IGameDataSource source, GameProfile profile)
	{
		string path = island.BundlePath + "|rd3d.data";
		if (!source.TryFind(path, out _))
		{
			return null;
		}
		return FileDbDocument.Read(source.Read(path), profile.FileDb, path);
	}
}
