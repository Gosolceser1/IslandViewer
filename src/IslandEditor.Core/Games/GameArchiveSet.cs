using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace IslandEditor.Core.Games;

public sealed record GameArchiveSet(string ArchivePattern)
{
	private sealed class NaturalOrder : IComparer<string>
	{
		public static readonly NaturalOrder Instance = new NaturalOrder();

		public int Compare(string? left, string? right)
		{
			if (left == null || right == null)
			{
				return (left != null) ? 1 : ((right != null) ? (-1) : 0);
			}
			int num = 0;
			int num2 = 0;
			while (num < left.Length && num2 < right.Length)
			{
				ReadOnlySpan<char> left2 = Run(left, num);
				ReadOnlySpan<char> right2 = Run(right, num2);
				int num3 = ((char.IsAsciiDigit(left[num]) && char.IsAsciiDigit(right[num2])) ? CompareNumbers(left2, right2) : string.Compare(left2.ToString(), right2.ToString(), StringComparison.OrdinalIgnoreCase));
				if (num3 != 0)
				{
					return num3;
				}
				num += left2.Length;
				num2 += right2.Length;
			}
			return (left.Length - num).CompareTo(right.Length - num2);
		}

		private static ReadOnlySpan<char> Run(string text, int start)
		{
			bool flag = char.IsAsciiDigit(text[start]);
			int i;
			for (i = start + 1; i < text.Length && char.IsAsciiDigit(text[i]) == flag; i++)
			{
			}
			return text.AsSpan(start, i - start);
		}

		private static int CompareNumbers(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
		{
			left = left.TrimStart('0');
			right = right.TrimStart('0');
			return (left.Length != right.Length) ? left.Length.CompareTo(right.Length) : left.SequenceCompareTo(right);
		}
	}

	private Regex Pattern => new Regex(ArchivePattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	public bool Contains(string fileName)
	{
		return Pattern.IsMatch(fileName);
	}

	public IReadOnlyList<string> Order(IEnumerable<string> paths)
	{
		Regex pattern = Pattern;
		return paths.Select((string path) => (Path: path, Match: pattern.Match(Path.GetFileName(path))))
			.Where(((string Path, Match Match) item) => item.Match.Success)
			.OrderBy(((string Path, Match Match) item) => Rank(item.Match))
			.ThenBy(((string Path, Match Match) item) => item.Match.Groups["order"].Value, NaturalOrder.Instance)
			.Select(((string Path, Match Match) item) => item.Path)
			.ToArray();
	}

	/// <summary>
	/// Engine load order: data0..dataN first, then the locale archives, then benchmark.rda
	/// (docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md: 39 archives at +4.273…+4.996 s).
	/// </summary>
	private static int Rank(Match match)
	{
		if (match.Groups["benchmark"].Success)
		{
			return 2;
		}
		return match.Groups["locale"].Success ? 1 : 0;
	}
}
