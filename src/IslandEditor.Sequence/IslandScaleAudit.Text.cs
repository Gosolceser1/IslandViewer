using System.Globalization;

namespace IslandEditor.Sequence;

public static partial class IslandScaleAudit
{
	// --- statistics -------------------------------------------------------

	private static float? Min(List<float> values) => values.Count == 0 ? null : values.Min();

	private static float? Max(List<float> values) => values.Count == 0 ? null : values.Max();

	private static float? Mean(List<float> values) => values.Count == 0 ? null : (float)values.Average(value => (double)value);

	/// <summary>Pearson product-moment coefficient; <c>null</c> when either side is constant.</summary>
	private static (double R, int N)? Pearson(IEnumerable<(double X, double Y)> points)
	{
		List<(double X, double Y)> list = points.ToList();
		if (list.Count < 3)
		{
			return null;
		}
		double meanX = list.Average(point => point.X);
		double meanY = list.Average(point => point.Y);
		double covariance = list.Sum(point => (point.X - meanX) * (point.Y - meanY));
		double varianceX = list.Sum(point => (point.X - meanX) * (point.X - meanX));
		double varianceY = list.Sum(point => (point.Y - meanY) * (point.Y - meanY));
		if (varianceX <= 0 || varianceY <= 0)
		{
			return null;
		}
		return (covariance / Math.Sqrt(varianceX * varianceY), list.Count);
	}

	private static string N(float? value)
	{
		return value is { } present ? present.ToString("0.########", CultureInfo.InvariantCulture) : "NOT FOUND";
	}

	private static string Corr(double value)
	{
		return value.ToString("0.######", CultureInfo.InvariantCulture);
	}

	private static string Triple((float X, float Y, float Z) value)
	{
		return $"{N(value.X)}|{N(value.Y)}|{N(value.Z)}";
	}

	private static string Quote(string value)
	{
		return value.Contains(',') || value.Contains('"') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
	}
}
