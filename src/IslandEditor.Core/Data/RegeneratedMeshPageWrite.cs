using System;
using System.Text.RegularExpressions;

namespace IslandEditor.Core.Terrain;

public sealed class RegeneratedMeshPageWrite
{
	private CompactGeneratedText _text = new CompactGeneratedText(string.Empty);

	private static readonly Regex VertexBlocks = new Regex("<Vertices>\\s*(?<v>.*?)\\s*</Vertices>", RegexOptions.IgnoreCase | RegexOptions.Singleline);

	private static readonly Regex Numbers = new Regex("-?\\d+(?:[.,]\\d+)?");

	public MeshPageWriteKind Kind { get; set; } = MeshPageWriteKind.Geometry;

	public bool IsMetadataOnly => Kind != MeshPageWriteKind.Geometry;

	public TerrainPageKey Key { get; set; }

	public string TargetPath { get; set; } = string.Empty;

	public string XmlText
	{
		get
		{
			return _text.Read();
		}
		set
		{
			GeneratedVertexCount = CountVertices(value);
			_text = new CompactGeneratedText(value);
		}
	}

	public int GeneratedVertexCount { get; private set; }

	public string Summary { get; set; } = string.Empty;

	public MeshPageComparison? Comparison { get; set; }

	public bool HasContent => !string.IsNullOrWhiteSpace(TargetPath) && _text.HasContent;

	private static int CountVertices(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return 0;
		}
		int num = 0;
		foreach (Match item in VertexBlocks.Matches(text))
		{
			int num2 = 0;
			Regex.ValueMatchEnumerator enumerator2 = Numbers.EnumerateMatches(item.Groups["v"].ValueSpan).GetEnumerator();
			while (enumerator2.MoveNext())
			{
				ValueMatch current = enumerator2.Current;
				num2++;
			}
			num += num2 / 8;
		}
		return num;
	}
}
