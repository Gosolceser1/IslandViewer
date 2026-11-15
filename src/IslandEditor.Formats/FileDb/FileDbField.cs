using System;
using System.Buffers.Binary;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml;
using IslandEditor.Core.Localization;

namespace IslandEditor.Formats.FileDb;

public sealed record FileDbField(FileDbValueType Type, bool IsList)
{
	private bool IsText
	{
		get
		{
			FileDbValueType type = Type;
			return type == FileDbValueType.Utf8 || type == FileDbValueType.Utf16;
		}
	}

	private int ElementSize
	{
		get
		{
			FileDbValueType type = Type;
			if (1 == 0)
			{
			}
			int result;
			switch (type)
			{
			case FileDbValueType.Bool:
			case FileDbValueType.Int8:
			case FileDbValueType.UInt8:
				result = 1;
				break;
			case FileDbValueType.Int16:
			case FileDbValueType.UInt16:
				result = 2;
				break;
			case FileDbValueType.Int32:
			case FileDbValueType.UInt32:
			case FileDbValueType.Single:
				result = 4;
				break;
			default:
				result = 8;
				break;
			}
			if (1 == 0)
			{
			}
			return result;
		}
	}

	private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

	private static readonly UnicodeEncoding StrictUtf16 = new UnicodeEncoding(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true);

	// Widest text one element can need: a double with full round-trip formatting. It bounds the
	// stack buffer only; the value formatted is always the document's own bytes.
	private const int ElementChars = 32;

	public string Format(ReadOnlySpan<byte> bytes, string path)
	{
		if (IsText)
		{
			return FormatText(bytes, path);
		}
		int elementSize = ElementSize;
		if (IsList ? ((byte)(bytes.Length % elementSize) != 0) : (bytes.Length != elementSize))
		{
			throw Mismatch(path, TextCatalog.F($"{bytes.Length} octet(s) pour {Describe()}"));
		}
		StringBuilder stringBuilder = new StringBuilder(bytes.Length * 3);
		Span<char> buffer = stackalloc char[ElementChars];
		for (int i = 0; i < bytes.Length; i += elementSize)
		{
			if (i > 0)
			{
				stringBuilder.Append(' ');
			}
			stringBuilder.Append(FormatElement(bytes.Slice(i, elementSize), buffer, path));
		}
		return stringBuilder.ToString();
	}

	public byte[] Parse(string text, string path)
	{
		if (IsText)
		{
			return (Type == FileDbValueType.Utf8) ? Encoding.UTF8.GetBytes(text) : Encoding.Unicode.GetBytes(text);
		}
		int num = 0;
		int position = 0;
		while (NextElement(text.AsSpan(), ref position, out int length))
		{
			num++;
		}
		if (!IsList && num != 1)
		{
			throw Mismatch(path, TextCatalog.F($"« {Shorten(text)} » n’est pas une seule valeur {Type}"));
		}
		int elementSize = ElementSize;
		byte[] array = new byte[num * elementSize];
		int num2 = 0;
		int position2 = 0;
		while (NextElement(text.AsSpan(), ref position2, out int length2))
		{
			int start = position2 - length2;
			ParseElement(text.AsSpan(start, length2), array.AsSpan(num2 * elementSize, elementSize), path);
			num2++;
		}
		return array;
	}

	private static bool NextElement(ReadOnlySpan<char> rest, ref int position, out int length)
	{
		int i = position;
		for (; i < rest.Length && char.IsWhiteSpace(rest[i]); i++)
		{
		}
		int j;
		for (j = i; j < rest.Length && !char.IsWhiteSpace(rest[j]); j++)
		{
		}
		length = j - i;
		position = j;
		return length > 0;
	}

	private string Describe()
	{
		return IsList ? TextCatalog.F($"une liste de {Type}") : Type.ToString();
	}

	private string FormatText(ReadOnlySpan<byte> bytes, string path)
	{
		string text;
		try
		{
			text = ((Type == FileDbValueType.Utf8) ? StrictUtf8.GetString(bytes) : StrictUtf16.GetString(bytes));
		}
		catch (ArgumentException)
		{
			throw Mismatch(path, TextCatalog.F($"les octets ne sont pas du texte {Type}"));
		}
		byte[] array = ((Type == FileDbValueType.Utf8) ? Encoding.UTF8.GetBytes(text) : Encoding.Unicode.GetBytes(text));
		if (!((ReadOnlySpan<byte>)array.AsSpan()).SequenceEqual(bytes))
		{
			throw Mismatch(path, TextCatalog.F($"le texte {Type} ne redonne pas les mêmes octets"));
		}
		if (text.Any((char c) => !XmlConvert.IsXmlChar(c) && !char.IsSurrogate(c)) || text.Contains('\r'))
		{
			throw Mismatch(path, TextCatalog.T("the text contains characters XML does not preserve"));
		}
		return text;
	}

	private ReadOnlySpan<char> FormatElement(ReadOnlySpan<byte> value, Span<char> buffer, string path)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		int charsWritten;
		switch (Type)
		{
		case FileDbValueType.Bool:
		{
			byte b = value[0];
			if (1 == 0)
			{
			}
			string text = b switch
			{
				0 => bool.FalseString, 
				1 => bool.TrueString, 
				_ => throw Mismatch(path, TextCatalog.F($"la valeur booléenne {value[0]} n’est ni 0 ni 1")), 
			};
			if (1 == 0)
			{
			}
			return text.AsSpan();
		}
		case FileDbValueType.Int8:
			((sbyte)value[0]).TryFormat(buffer, out charsWritten, default(ReadOnlySpan<char>), invariantCulture);
			break;
		case FileDbValueType.UInt8:
			value[0].TryFormat(buffer, out charsWritten, default(ReadOnlySpan<char>), invariantCulture);
			break;
		case FileDbValueType.Int16:
			BinaryPrimitives.ReadInt16LittleEndian(value).TryFormat(buffer, out charsWritten, default(ReadOnlySpan<char>), invariantCulture);
			break;
		case FileDbValueType.UInt16:
			BinaryPrimitives.ReadUInt16LittleEndian(value).TryFormat(buffer, out charsWritten, default(ReadOnlySpan<char>), invariantCulture);
			break;
		case FileDbValueType.Int32:
			BinaryPrimitives.ReadInt32LittleEndian(value).TryFormat(buffer, out charsWritten, default(ReadOnlySpan<char>), invariantCulture);
			break;
		case FileDbValueType.UInt32:
			BinaryPrimitives.ReadUInt32LittleEndian(value).TryFormat(buffer, out charsWritten, default(ReadOnlySpan<char>), invariantCulture);
			break;
		case FileDbValueType.Int64:
			BinaryPrimitives.ReadInt64LittleEndian(value).TryFormat(buffer, out charsWritten, default(ReadOnlySpan<char>), invariantCulture);
			break;
		case FileDbValueType.UInt64:
			BinaryPrimitives.ReadUInt64LittleEndian(value).TryFormat(buffer, out charsWritten, default(ReadOnlySpan<char>), invariantCulture);
			break;
		case FileDbValueType.Single:
		{
			float value3 = BinaryPrimitives.ReadSingleLittleEndian(value);
			value3.TryFormat(buffer, out charsWritten, default(ReadOnlySpan<char>), invariantCulture);
			if (BitConverter.SingleToInt32Bits(float.Parse(buffer.Slice(0, charsWritten), invariantCulture)) != BitConverter.SingleToInt32Bits(value3))
			{
				throw Mismatch(path, TextCatalog.F($"le nombre {buffer.Slice(0, charsWritten).ToString()} ne redonne pas ses bits"));
			}
			break;
		}
		default:
		{
			double value2 = BinaryPrimitives.ReadDoubleLittleEndian(value);
			value2.TryFormat(buffer, out charsWritten, default(ReadOnlySpan<char>), invariantCulture);
			if (BitConverter.DoubleToInt64Bits(double.Parse(buffer.Slice(0, charsWritten), invariantCulture)) != BitConverter.DoubleToInt64Bits(value2))
			{
				throw Mismatch(path, TextCatalog.F($"le nombre {buffer.Slice(0, charsWritten).ToString()} ne redonne pas ses bits"));
			}
			break;
		}
		}
		return buffer.Slice(0, charsWritten);
	}

	private void ParseElement(ReadOnlySpan<char> text, Span<byte> target, string path)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		NumberStyles style = NumberStyles.Integer;
		NumberStyles style2 = NumberStyles.Float;
		FileDbValueType type = Type;
		ReadOnlySpan<char> s = (((type == FileDbValueType.Single || type == FileDbValueType.Double) && text.Contains(',')) ? text.ToString().Replace(',', '.').AsSpan() : text);
		FileDbValueType type2 = Type;
		if (1 == 0)
		{
		}
		bool flag = type2 switch
		{
			FileDbValueType.Bool => TryParseBool(text, target), 
			FileDbValueType.Int8 => sbyte.TryParse(s, style, invariantCulture, out var result) && TryWriteByte(target, (byte)result), 
			FileDbValueType.UInt8 => byte.TryParse(s, style, invariantCulture, out var result2) && TryWriteByte(target, result2), 
			FileDbValueType.Int16 => short.TryParse(s, style, invariantCulture, out var result3) && BinaryPrimitives.TryWriteInt16LittleEndian(target, result3), 
			FileDbValueType.UInt16 => ushort.TryParse(s, style, invariantCulture, out var result4) && BinaryPrimitives.TryWriteUInt16LittleEndian(target, result4), 
			FileDbValueType.Int32 => int.TryParse(s, style, invariantCulture, out var result5) && BinaryPrimitives.TryWriteInt32LittleEndian(target, result5), 
			FileDbValueType.UInt32 => uint.TryParse(s, style, invariantCulture, out var result6) && BinaryPrimitives.TryWriteUInt32LittleEndian(target, result6), 
			FileDbValueType.Int64 => long.TryParse(s, style, invariantCulture, out var result7) && BinaryPrimitives.TryWriteInt64LittleEndian(target, result7), 
			FileDbValueType.UInt64 => ulong.TryParse(s, style, invariantCulture, out var result8) && BinaryPrimitives.TryWriteUInt64LittleEndian(target, result8), 
			FileDbValueType.Single => float.TryParse(s, style2, invariantCulture, out var result9) && BinaryPrimitives.TryWriteSingleLittleEndian(target, result9), 
			_ => double.TryParse(s, style2, invariantCulture, out var result10) && BinaryPrimitives.TryWriteDoubleLittleEndian(target, result10), 
		};
		if (1 == 0)
		{
		}
		if (!flag)
		{
			throw Mismatch(path, TextCatalog.F($"« {Shorten(text.ToString())} » n’est pas une valeur {Type}"));
		}
	}

	private static bool TryWriteByte(Span<byte> target, byte value)
	{
		target[0] = value;
		return true;
	}

	private static bool TryParseBool(ReadOnlySpan<char> text, Span<byte> target)
	{
		if (!bool.TryParse(text, out var result))
		{
			return false;
		}
		target[0] = (byte)(result ? 1 : 0);
		return true;
	}

	// Length of a quoted value in an error message: a message rule, not a data limit.
	private const int ShortenLength = 40;

	private static string Shorten(string text)
	{
		return (text.Length <= ShortenLength) ? text : (text.Substring(0, ShortenLength) + "…");
	}

	private static FileDbFormatException Mismatch(string path, string reason)
	{
		return new FileDbFormatException(TextCatalog.F($"{path} : {reason} ; la valeur ne correspond pas au type du schéma."));
	}
}
