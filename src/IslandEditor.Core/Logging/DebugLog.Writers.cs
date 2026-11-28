using System.Text;

namespace IslandEditor.Core.Logging;

/// <summary>Console.Out replacements: the noise filter and the tee into the log.</summary>
public static partial class DebugLog
{
	/// <summary>Passes everything through except the FileDB library''s own chatter, which writes to Console.Out from inside the reader.</summary>
	public sealed class NoiseFilterWriter(TextWriter inner) : TextWriter
	{
		public override Encoding Encoding => inner.Encoding;

		public override void Write(char value) => inner.Write(value);

		public override void Write(string? value) => inner.Write(value);

		public override void WriteLine(string? value)
		{
			if (value != null && IsNoise(value))
			{
				return;
			}
			inner.WriteLine(value);
		}
	}

	private sealed class TeeWriter(TextWriter first) : TextWriter
	{
		public override Encoding Encoding => first.Encoding;

		public override void Write(char value) => first.Write(value);

		public override void Write(string? value) => first.Write(value);

		public override void WriteLine(string? value)
		{
			if (value != null && IsNoise(value))
			{
				return;
			}
			if (value != null)
			{
				Note(value);
			}
			// When stdout is the log sink the console sink already wrote this line, prefixed; writing
			// the plain copy too is what made every message appear twice.
			if (!_dedupeStdout)
			{
				first.WriteLine(value);
			}
		}

		public override void Flush()
		{
			first.Flush();
			_file?.Flush();
			_console?.Flush();
		}
	}
}
