using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace IslandEditor.Core.Models;

internal static class ProjectGraph
{
	public sealed class Shape
	{
		private static readonly ConcurrentDictionary<Type, Shape> Cache = new ConcurrentDictionary<Type, Shape>();

		public FieldInfo[] Writable { get; }

		public bool[] ByReference { get; }

		public FieldInfo[] ReadOnly { get; }

		public FieldInfo[] ReadOnlyValues { get; }

		private Shape(FieldInfo[] writable, FieldInfo[] readOnly, FieldInfo[] readOnlyValues)
		{
			Writable = writable;
			ByReference = writable.Select((FieldInfo field) => field.IsDefined(typeof(SnapshotByReferenceAttribute), inherit: false)).ToArray();
			ReadOnly = readOnly;
			ReadOnlyValues = readOnlyValues;
		}

		public static Shape For(Type type)
		{
			return Cache.GetOrAdd(type, Create);
		}

		private static Shape Create(Type type)
		{
			List<FieldInfo> list = new List<FieldInfo>();
			List<FieldInfo> list2 = new List<FieldInfo>();
			List<FieldInfo> list3 = new List<FieldInfo>();
			Type type2 = type;
			while ((object)type2 != null && type2 != typeof(object))
			{
				FieldInfo[] fields = type2.GetFields(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				foreach (FieldInfo fieldInfo in fields)
				{
					if (!fieldInfo.IsInitOnly)
					{
						list.Add(fieldInfo);
					}
					else if (IsValue(fieldInfo.FieldType))
					{
						list3.Add(fieldInfo);
					}
					else
					{
						list2.Add(fieldInfo);
					}
				}
				type2 = type2.BaseType;
			}
			return new Shape(list.ToArray(), list2.ToArray(), list3.ToArray());
		}
	}

	private const string OwnNamespacePrefix = "IslandEditor.";

	public static bool IsValue(Type type)
	{
		return type.IsValueType || type == typeof(string);
	}

	public static bool IsOwnType(Type type)
	{
		return type.FullName?.StartsWith(OwnNamespacePrefix, StringComparison.Ordinal) ?? false;
	}

	public static bool IsKnownImmutable(Type type)
	{
		return type == typeof(string) || type == typeof(Version) || type == typeof(Uri) || typeof(Type).IsAssignableFrom(type);
	}

	public static Type? CollectionDefinition(Type type)
	{
		if (!type.IsGenericType)
		{
			return null;
		}
		Type genericTypeDefinition = type.GetGenericTypeDefinition();
		return (genericTypeDefinition == typeof(List<>) || genericTypeDefinition == typeof(Dictionary<, >) || genericTypeDefinition == typeof(HashSet<>)) ? genericTypeDefinition : null;
	}
}
