using System;
using System.IO;

namespace IslandEditor.Core.Common;

public static class DiagnosticsPaths
{
	public static string Root => Ensure(Path.Combine(AppContext.BaseDirectory, "workspace", "diagnostics"));

	public static string Sessions => Ensure(Path.Combine(Root, "sessions"));

	public static string Logs => Ensure(Path.Combine(Root, "logs"));

	public static string Shaders => Ensure(Path.Combine(Root, "shaders"));

	public static string ImageFolder(string area)
	{
		return Ensure(Path.Combine(Root, "images", area));
	}

	public static string Image(string area, string fileName)
	{
		return Path.Combine(ImageFolder(area), fileName);
	}

	public static string File(string folder, string fileName)
	{
		return Path.Combine(Ensure(Path.Combine(Root, folder)), fileName);
	}

	private static string Ensure(string folder)
	{
		Directory.CreateDirectory(folder);
		return folder;
	}
}
