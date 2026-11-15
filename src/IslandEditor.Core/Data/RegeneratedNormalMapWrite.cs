namespace IslandEditor.Core.Terrain;

public sealed class RegeneratedNormalMapWrite
{
	private CompactGeneratedText _text = new CompactGeneratedText(string.Empty);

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
			_text = new CompactGeneratedText(value);
		}
	}

	public string Summary { get; set; } = string.Empty;

	public bool HasContent => !string.IsNullOrWhiteSpace(TargetPath) && _text.HasContent;

	public RegeneratedNormalMapWrite Clone()
	{
		return new RegeneratedNormalMapWrite
		{
			Key = Key,
			TargetPath = TargetPath,
			_text = _text,
			Summary = Summary
		};
	}
}
