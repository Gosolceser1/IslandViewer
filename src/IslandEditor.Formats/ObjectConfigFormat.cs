using System;
using System.IO;
using System.Text;
using AnnoMods.BBDom.IO;

namespace IslandEditor.Formats;

/// <summary>
/// What container an object-config document (<c>.cfg</c>, <c>.prp</c>) actually uses. The two installs
/// that ship the same element vocabulary do not ship the same container:
/// <list type="bullet">
/// <item>Anno 1800 and Anno 117 both ship <c>.cfg</c> as the engine's pseudo-XML text — measured, not
/// assumed: 7,927/7,927 Anno 1800 <c>.cfg</c> and 19,439/19,439 Anno 117 <c>.cfg</c> begin with
/// <c>3C 43 6F 6E 66 69 67</c> = <c>&lt;Config</c> (<c>IslandViewer --cfg-audit</c>).</item>
/// <item>A <c>.brp</c> prop representation is a FileDB document, which is why the prop-document
/// reader must still decode one.</item>
/// </list>
/// So the container is decided from the bytes, never from the extension and never by attempting both
/// decodes and keeping whichever happens to succeed: a document that is neither is reported, not
/// guessed.
/// </summary>
public enum ObjectConfigContainer
{
	/// <summary>The engine's pseudo-XML text: <c>&lt;Config&gt;&lt;ConfigType&gt;…</c>, UTF-8.</summary>
	XmlText,

	/// <summary>A FileDB (binary BB) document.</summary>
	FileDb,

	/// <summary>Neither form is present; the caller must report it and decode nothing.</summary>
	Unknown,
}

/// <summary>
/// Content sniffing for object-config documents. One rule, shared by the viewer's object-config
/// model and by the sequence loader's prop-document walk, so the two cannot disagree about what a
/// document is.
/// </summary>
public static class ObjectConfigFormat
{
	/// <summary>UTF-8 byte-order mark. A BOM is legal before the first <c>&lt;</c>; it is not content.</summary>
	private static readonly byte[] ByteOrderMark = [0xEF, 0xBB, 0xBF];

	/// <summary>
	/// The container <paramref name="bytes"/> holds, with the evidence for the decision in
	/// <paramref name="reason"/> so the caller can print why it chose one branch and not the other.
	///
	/// <para>
	/// The XML test is "first byte that is not part of a BOM or whitespace is <c>&lt;</c>". The FileDB
	/// test is the reader's own footer check, <see cref="VersionDetector.GetCompressionVersion"/> —
	/// the call <see cref="FileDb.FileDbDocument"/>'s <c>Read</c> makes before it parses anything — so
	/// the two can never disagree about whether a document is FileDB. A shipped example this test has
	/// to accept is <c>data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_06_var1.brp</c>
	/// (3,680 B): first byte <c>0x00</c> (not <c>'&lt;'</c>), last four bytes <c>FE FF FF FF</c>. The
	/// XML form cannot pass it: its last four characters are <c>ig&gt;</c>.
	/// </para>
	/// </summary>
	public static ObjectConfigContainer Detect(ReadOnlySpan<byte> bytes, out string reason)
	{
		int start = bytes.StartsWith(ByteOrderMark) ? ByteOrderMark.Length : 0;
		int first = start;
		while (first < bytes.Length && IsXmlWhitespace(bytes[first]))
		{
			first++;
		}
		if (first < bytes.Length && bytes[first] == (byte)'<')
		{
			reason = start > 0
				? $"UTF-8 BOM then '<' (0x3C) at byte {first} of {bytes.Length:N0}: the engine's pseudo-XML text"
				: $"first byte is '<' (0x3C) at offset {first} of {bytes.Length:N0}: the engine's pseudo-XML text";
			return ObjectConfigContainer.XmlText;
		}

		int compressionVersion;
		try
		{
			using MemoryStream stream = new(bytes.ToArray(), writable: false);
			compressionVersion = (int)VersionDetector.GetCompressionVersion(stream);
		}
		catch (Exception ex) when (ex is ArgumentException or IOException or InvalidOperationException or IndexOutOfRangeException or OverflowException or NullReferenceException)
		{
			string prefix = bytes.Length == 0
				? "the file is empty"
				: $"first byte 0x{bytes[0]:X2} is not '<' and the FileDB footer check rejects it ({ex.Message})";
			reason = $"{prefix}; the document is neither the engine's pseudo-XML nor a FileDB document";
			return ObjectConfigContainer.Unknown;
		}

		string head = bytes.Length > 0 ? $"first byte 0x{bytes[0]:X2}, not '<'" : "empty";
		reason = $"{head}; the FileDB footer check accepts it as compression version {compressionVersion} (VersionDetector.GetCompressionVersion): FileDB";
		return ObjectConfigContainer.FileDb;
	}

	/// <summary>
	/// The document's text for the <see cref="ObjectConfigContainer.XmlText"/> branch, with the BOM
	/// removed. The shipped text is UTF-8 (the FileDB-to-XML export writes UTF-8; every <c>.cfg</c>
	/// element name in both installs round-trips through <see cref="Encoding.UTF8"/>).
	/// </summary>
	public static string DecodeXmlText(ReadOnlySpan<byte> bytes)
	{
		int start = bytes.StartsWith(ByteOrderMark) ? ByteOrderMark.Length : 0;
		return Encoding.UTF8.GetString(bytes[start..]);
	}

	/// <summary>XML whitespace as the shipped documents use it: space, tab, CR, LF.</summary>
	private static bool IsXmlWhitespace(byte value)
	{
		return value is 0x20 or 0x09 or 0x0A or 0x0D;
	}
}
