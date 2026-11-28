using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Media.Imaging;

namespace IslandEditor.Viewer;

/// <summary>
/// <c>--pick x,y[;x,y...]</c>: after the headless screenshot, runs the same pick a click runs at each back-buffer pixel and
/// writes the inspector body as text and as the Object Info window's own offscreen render (<see cref="ObjectInfoWindow.Render"/>).
/// </summary>
internal static class HeadlessPick
{
	public static void Run(Dx12Viewer viewer, string spec, string output)
	{
		viewer.SuppressSelectionEvent = true;
		string[] picks = spec.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		string folder = Path.GetDirectoryName(Path.GetFullPath(output)) ?? ".";
		Directory.CreateDirectory(folder);
		string stem = Path.Combine(folder, Path.GetFileNameWithoutExtension(output));
		for (int n = 0; n < picks.Length; n++)
		{
			string[] xy = picks[n].Split(',');
			int x, y;
			if (picks[n].Contains(':'))
			{
				if (!viewer.TryPickPixel(picks[n], out x, out y, out string what))
				{
					Console.WriteLine($"NOT FOUND  pick: \"{picks[n]}\" names no target on screen ({what})");
					continue;
				}
				Console.WriteLine($"pick     {picks[n]} = {what} -> pixel ({x}, {y})");
			}
			else if (xy.Length != 2
				|| !int.TryParse(xy[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out x)
				|| !int.TryParse(xy[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out y))
			{
				Console.WriteLine($"NOT FOUND  pick: \"{picks[n]}\" is not x,y");
				continue;
			}
			IReadOnlyList<InfoEntry>? entries = viewer.PickAt(x, y);
			string path = picks.Length == 1 ? stem : $"{stem}-{n}";
			if (entries == null)
			{
				Console.WriteLine($"pick     ({x}, {y}): nothing under the pixel");
				continue;
			}
			File.WriteAllText(path + ".txt", ObjectInspector.ToText(entries));
			Exception? failure = null;
			Thread thread = new(() =>
			{
				try
				{
					BitmapSource bitmap = ObjectInfoWindow.Render(entries, 1280, 2400);
					PngBitmapEncoder encoder = new();
					encoder.Frames.Add(BitmapFrame.Create(bitmap));
					using FileStream stream = File.Create(path + ".png");
					encoder.Save(stream);
				}
				catch (Exception exception) when (exception is InvalidOperationException or IOException or ArgumentException)
				{
					failure = exception;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			Console.WriteLine(failure == null
				? $"pick     ({x}, {y}): {entries[0].Term} -> {path}.png / .txt ({entries.Count} entries)"
				: $"pick     ({x}, {y}): inspector render failed ({failure.Message}); text at {path}.txt");
		}
	}
}
