using System;
using System.Linq;
using System.Reflection;

namespace IslandEditor.Core.Compatibility;

internal static class StateTypeNames
{
	private const string LegacyRoot = "Anno1800IslandTool.";

	private const string CurrentRoot = "IslandEditor.";

	public static string Of(Type type)
	{
		return (type.FullName + ", " + type.Assembly.GetName().Name).Replace("IslandEditor.", "Anno1800IslandTool.", StringComparison.Ordinal);
	}

	public static Type? Resolve(string name)
	{
		return Type.GetType(name, ResolveAssembly, ResolveType, throwOnError: false);
	}

	private static Assembly? ResolveAssembly(AssemblyName requested)
	{
		string name = CurrentName(requested.Name);
		return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault((Assembly assembly) => string.Equals(assembly.GetName().Name, name, StringComparison.OrdinalIgnoreCase));
	}

	private static Type? ResolveType(Assembly? assembly, string name, bool ignoreCase)
	{
		return assembly?.GetType(CurrentName(name), throwOnError: false, ignoreCase);
	}

	private static string? CurrentName(string? name)
	{
		return (name != null && name.StartsWith("Anno1800IslandTool.", StringComparison.Ordinal)) ? ("IslandEditor." + name.Substring("Anno1800IslandTool.".Length)) : name;
	}
}
