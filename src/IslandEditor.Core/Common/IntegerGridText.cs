using System;
using System.Globalization;

namespace IslandEditor.Core.Common;

public static class IntegerGridText
{
	public static bool TryRead(string text, int expectedCount, out int[] values)
	{
		values = Array.Empty<int>();
		if (expectedCount < 0)
		{
			return false;
		}
		int num = 0;
		ReadOnlySpan<char> readOnlySpan = text.AsSpan();
		int i = 0;
		while (i < readOnlySpan.Length)
		{
			for (; i < readOnlySpan.Length && char.IsWhiteSpace(readOnlySpan[i]); i++)
			{
			}
			if (i == readOnlySpan.Length)
			{
				break;
			}
			if (++num > expectedCount)
			{
				return false;
			}
			for (; i < readOnlySpan.Length && !char.IsWhiteSpace(readOnlySpan[i]); i++)
			{
			}
		}
		if (num != expectedCount)
		{
			return false;
		}
		int[] array = new int[num];
		int num2 = 0;
		int j = 0;
		while (j < readOnlySpan.Length)
		{
			for (; j < readOnlySpan.Length && char.IsWhiteSpace(readOnlySpan[j]); j++)
			{
			}
			if (j == readOnlySpan.Length)
			{
				break;
			}
			int num3 = j;
			for (; j < readOnlySpan.Length && !char.IsWhiteSpace(readOnlySpan[j]); j++)
			{
			}
			if (!int.TryParse(readOnlySpan.Slice(num3, j - num3), NumberStyles.Integer, CultureInfo.InvariantCulture, out array[num2++]))
			{
				return false;
			}
		}
		values = array;
		return true;
	}
}
