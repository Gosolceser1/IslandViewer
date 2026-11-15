using System;
using System.Globalization;

namespace IslandEditor.Core.Common;

/// <summary>
/// Provenance trace for the island readers, enabled with <c>--trace-reader</c>.
/// <para>
/// Every field a reader returns is printed with the document it came from, the FileDB node path and
/// the raw bytes that were decoded. A field the document does not carry prints <c>NOT FOUND</c>
/// together with the value the reader would have substituted, so a constant cannot pass as game
/// data: either the bytes are on the line, or the line says the value is not in the file.
/// </para>
/// <para>
/// This is a debugging aid only. It changes no value a reader returns; it makes each one auditable
/// from the log, which is what "is this hardcoded?" needs in order to be answered with evidence.
/// </para>
/// </summary>
public static class ReaderTrace
{
	public static bool Enabled { get; set; }

	/// <summary>Prints one decoded field: document, FileDB path, byte count, raw bytes, value.</summary>
	public static void Field(string document, string path, ReadOnlySpan<byte> bytes, string decoded)
	{
		if (!Enabled)
		{
			return;
		}
		Console.WriteLine(
			$"trace    {document}  {path}  {bytes.Length} B  {Convert.ToHexString(bytes)}  -> {decoded}");
	}

	/// <summary>Prints a field the document does not carry, with the value the reader would use instead.</summary>
	public static void Missing(string document, string path, string substitute)
	{
		if (!Enabled)
		{
			return;
		}
		Console.WriteLine($"trace    {document}  {path}  NOT FOUND  -> reader substitutes {substitute}");
	}

	/// <summary>Prints a value that is not a document field, so a derived path is never mistaken for one.</summary>
	public static void Derived(string document, string path, string value, string how)
	{
		if (!Enabled)
		{
			return;
		}
		Console.WriteLine($"trace    {document}  {path}  DERIVED  {value}  ({how})");
	}

	public static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

	public static string Number(float value) => value.ToString("R", CultureInfo.InvariantCulture);
}
