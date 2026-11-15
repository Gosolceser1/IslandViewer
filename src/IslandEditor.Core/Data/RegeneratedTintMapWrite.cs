using System;

namespace IslandEditor.Core.Terrain;

public sealed class RegeneratedTintMapWrite
{
	public TerrainPageKey Key { get; set; }

	public string TargetPath { get; set; } = string.Empty;

	public byte[] DdsBytes { get; set; } = Array.Empty<byte>();

	public int Width { get; set; }

	public int Height { get; set; }

	public string Summary { get; set; } = string.Empty;

	public bool HasContent
	{
		get
		{
			int result;
			if (!string.IsNullOrWhiteSpace(TargetPath))
			{
				byte[] ddsBytes = DdsBytes;
				result = ((ddsBytes != null && ddsBytes.Length > 0) ? 1 : 0);
			}
			else
			{
				result = 0;
			}
			return (byte)result != 0;
		}
	}
}
