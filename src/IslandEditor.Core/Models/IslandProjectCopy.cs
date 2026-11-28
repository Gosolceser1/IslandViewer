using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using IslandEditor.Core.Terrain;

namespace IslandEditor.Core.Models;

public static class IslandProjectCopy
{
	public sealed record Copy<T>(T Root, long EstimatedBytes, IReadOnlyList<string> UntrackedTypes);

	private sealed class Copier
	{
		private readonly Dictionary<object, object> _copies = new Dictionary<object, object>(ReferenceEqualityComparer.Instance);

		public long Bytes { get; private set; }

		public HashSet<string> Untracked { get; } = new HashSet<string>(StringComparer.Ordinal);

		public object? Copy(object? value)
		{
			if (value == null || value is string)
			{
				return value;
			}
			Type type = value.GetType();
			if (type.IsValueType)
			{
				return value;
			}
			if (_copies.TryGetValue(value, out object value2))
			{
				return value2;
			}
			if (!(value is Array array))
			{
				if (!(value is List<MeshVertex> vertices))
				{
					if (value is MeshVertex vertex)
					{
						return Remember(value, CopyVertex(vertex));
					}
					if (CollectionCopier.TryGet(type, out Func<Copier, object, object> copy))
					{
						return copy(this, value);
					}
					if (!ProjectGraph.IsOwnType(type) || value is IEnumerable)
					{
						if (!ProjectGraph.IsKnownImmutable(type))
						{
							Untracked.Add(type.FullName ?? type.Name);
						}
						return value;
					}
					ProjectGraph.Shape shape = ProjectGraph.Shape.For(type);
					object obj = Remember(value, RuntimeHelpers.GetUninitializedObject(type));
					Bytes += (long)(shape.Writable.Length + shape.ReadOnly.Length + shape.ReadOnlyValues.Length) * (long)IntPtr.Size;
					for (int i = 0; i < shape.Writable.Length; i++)
					{
						FieldInfo fieldInfo = shape.Writable[i];
						object value3 = fieldInfo.GetValue(value);
						fieldInfo.SetValue(obj, shape.ByReference[i] ? value3 : Copy(value3));
					}
					FieldInfo[] readOnly = shape.ReadOnly;
					foreach (FieldInfo fieldInfo2 in readOnly)
					{
						fieldInfo2.SetValue(obj, Copy(fieldInfo2.GetValue(value)));
					}
					FieldInfo[] readOnlyValues = shape.ReadOnlyValues;
					foreach (FieldInfo fieldInfo3 in readOnlyValues)
					{
						fieldInfo3.SetValue(obj, fieldInfo3.GetValue(value));
					}
					return obj;
				}
				return CopyVertices(vertices);
			}
			return CopyArray(array);
		}

		public TCopy Remember<TCopy>(object original, TCopy copy) where TCopy : notnull
		{
			_copies[original] = copy;
			return copy;
		}

		private Array CopyArray(Array array)
		{
			Type elementType = array.GetType().GetElementType();
			Array array2 = Remember(array, (Array)array.Clone());
			if (elementType.IsPrimitive)
			{
				Bytes += Buffer.ByteLength(array);
				return array2;
			}
			Bytes += (long)array.Length * (long)IntPtr.Size;
			if (ProjectGraph.IsValue(elementType))
			{
				return array2;
			}
			if (array.Rank == 1)
			{
				for (int i = 0; i < array.Length; i++)
				{
					array2.SetValue(Copy(array.GetValue(i)), i);
				}
				return array2;
			}
			int[] array3 = Enumerable.Range(0, array.Rank).Select(array.GetLength).ToArray();
			int[] array4 = new int[array.Rank];
			for (int j = 0; j < array.Length; j++)
			{
				int num = j;
				for (int num2 = array.Rank - 1; num2 >= 0; num2--)
				{
					array4[num2] = num % array3[num2];
					num /= array3[num2];
				}
				array2.SetValue(Copy(array.GetValue(array4)), array4);
			}
			return array2;
		}

		private List<MeshVertex> CopyVertices(List<MeshVertex> vertices)
		{
			List<MeshVertex> list = Remember(vertices, new List<MeshVertex>(vertices.Count));
			Bytes += (long)vertices.Count * (long)(IntPtr.Size + 32);
			foreach (MeshVertex vertex in vertices)
			{
				list.Add(_copies.TryGetValue(vertex, out object value) ? ((MeshVertex)value) : Remember(vertex, CopyVertex(vertex)));
			}
			return list;
		}

		private static MeshVertex CopyVertex(MeshVertex vertex)
		{
			return new MeshVertex
			{
				Raw0 = vertex.Raw0,
				Raw1 = vertex.Raw1,
				Raw2 = vertex.Raw2,
				Raw3 = vertex.Raw3,
				Raw4 = vertex.Raw4,
				Raw5 = vertex.Raw5,
				Raw6 = vertex.Raw6,
				Raw7 = vertex.Raw7
			};
		}

		internal List<T> CopyList<T>(List<T> list)
		{
			List<T> list2 = Remember(list, new List<T>(list.Count));
			Bytes += (long)list.Count * (long)ElementSize<T>();
			if (ProjectGraph.IsValue(typeof(T)))
			{
				list2.AddRange(list);
			}
			else
			{
				foreach (T item in list)
				{
					list2.Add((T)Copy(item));
				}
			}
			return list2;
		}

		internal Dictionary<TKey, TValue> CopyDictionary<TKey, TValue>(Dictionary<TKey, TValue> dictionary) where TKey : notnull
		{
			Dictionary<TKey, TValue> dictionary2 = Remember(dictionary, new Dictionary<TKey, TValue>(dictionary.Count, dictionary.Comparer));
			Bytes += (long)dictionary.Count * (long)(ElementSize<TKey>() + ElementSize<TValue>());
			bool flag = !ProjectGraph.IsValue(typeof(TKey));
			bool flag2 = !ProjectGraph.IsValue(typeof(TValue));
			foreach (var (val3, val4) in dictionary)
			{
				dictionary2[flag ? ((TKey)Copy(val3)) : val3] = (flag2 ? ((TValue)Copy(val4)) : val4);
			}
			return dictionary2;
		}

		internal HashSet<T> CopySet<T>(HashSet<T> set)
		{
			HashSet<T> hashSet = Remember(set, new HashSet<T>(set.Comparer));
			Bytes += (long)set.Count * (long)ElementSize<T>();
			if (ProjectGraph.IsValue(typeof(T)))
			{
				hashSet.UnionWith(set);
			}
			else
			{
				foreach (T item in set)
				{
					hashSet.Add((T)Copy(item));
				}
			}
			return hashSet;
		}

		private static int ElementSize<T>()
		{
			return typeof(T).IsPrimitive ? Marshal.SizeOf<T>() : IntPtr.Size;
		}
	}

	private static class CollectionCopier
	{
		private static readonly ConcurrentDictionary<Type, Func<Copier, object, object>?> Cache = new ConcurrentDictionary<Type, Func<Copier, object, object>>();

		private static readonly MethodInfo ListMethod = typeof(CollectionCopier).GetMethod("ForList", BindingFlags.Static | BindingFlags.NonPublic);

		private static readonly MethodInfo DictionaryMethod = typeof(CollectionCopier).GetMethod("ForDictionary", BindingFlags.Static | BindingFlags.NonPublic);

		private static readonly MethodInfo SetMethod = typeof(CollectionCopier).GetMethod("ForSet", BindingFlags.Static | BindingFlags.NonPublic);

		public static bool TryGet(Type type, out Func<Copier, object, object> copy)
		{
			return (copy = Cache.GetOrAdd(type, Create)) != null;
		}

		private static Func<Copier, object, object>? Create(Type type)
		{
			Type type2 = ProjectGraph.CollectionDefinition(type);
			if ((object)type2 == null)
			{
				return null;
			}
			MethodInfo methodInfo = ((type2 == typeof(List<>)) ? ListMethod : ((type2 == typeof(Dictionary<, >)) ? DictionaryMethod : SetMethod));
			return (Func<Copier, object, object>)methodInfo.MakeGenericMethod(type.GetGenericArguments()).Invoke(null, null);
		}

		private static Func<Copier, object, object> ForList<T>()
		{
			return (Copier copier, object value) => copier.CopyList((List<T>)value);
		}

		private static Func<Copier, object, object> ForDictionary<TKey, TValue>() where TKey : notnull
		{
			return (Copier copier, object value) => copier.CopyDictionary((Dictionary<TKey, TValue>)value);
		}

		private static Func<Copier, object, object> ForSet<T>()
		{
			return (Copier copier, object value) => copier.CopySet((HashSet<T>)value);
		}
	}

	private sealed class Assigner
	{
		private static readonly ConcurrentDictionary<Type, Func<Assigner, object, object?, object>?> CollectionMergers = new ConcurrentDictionary<Type, Func<Assigner, object, object, object>>();

		private static readonly MethodInfo ListMethod = typeof(Assigner).GetMethod("ForList", BindingFlags.Static | BindingFlags.NonPublic);

		private static readonly MethodInfo DictionaryMethod = typeof(Assigner).GetMethod("ForDictionary", BindingFlags.Static | BindingFlags.NonPublic);

		private static readonly MethodInfo SetMethod = typeof(Assigner).GetMethod("ForSet", BindingFlags.Static | BindingFlags.NonPublic);

		private readonly Dictionary<object, object> _placed = new Dictionary<object, object>(ReferenceEqualityComparer.Instance);

		private readonly HashSet<object> _reused = new HashSet<object>(ReferenceEqualityComparer.Instance);

		public void Assign(object source, object target)
		{
			Merge(source, target);
		}

		private object? Merge(object? source, object? existing)
		{
			if (source == null || source is string)
			{
				return source;
			}
			Type type = source.GetType();
			if (type.IsValueType)
			{
				return source;
			}
			if (_placed.TryGetValue(source, out object value))
			{
				return value;
			}
			if (existing != null && (existing.GetType() != type || !_reused.Add(existing)))
			{
				existing = null;
			}
			if (!(source is Array source2))
			{
				if (source is List<MeshVertex> source3)
				{
					return MergeVertices(source3, existing as List<MeshVertex>);
				}
				Func<Assigner, object, object, object> orAdd = CollectionMergers.GetOrAdd(type, CreateCollectionMerger);
				if (orAdd != null)
				{
					return orAdd(this, source, existing);
				}
				if (!ProjectGraph.IsOwnType(type) || source is IEnumerable)
				{
					return source;
				}
				object obj = existing ?? source;
				_placed[source] = obj;
				bool flag = obj != source;
				ProjectGraph.Shape shape = ProjectGraph.Shape.For(type);
				for (int i = 0; i < shape.Writable.Length; i++)
				{
					FieldInfo fieldInfo = shape.Writable[i];
					object value2 = fieldInfo.GetValue(source);
					fieldInfo.SetValue(obj, shape.ByReference[i] ? value2 : Merge(value2, flag ? fieldInfo.GetValue(obj) : null));
				}
				FieldInfo[] readOnly = shape.ReadOnly;
				foreach (FieldInfo fieldInfo2 in readOnly)
				{
					object obj2 = Merge(fieldInfo2.GetValue(source), flag ? fieldInfo2.GetValue(obj) : null);
					if (!flag || obj2 != fieldInfo2.GetValue(obj))
					{
						fieldInfo2.SetValue(obj, obj2);
					}
				}
				if (flag)
				{
					FieldInfo[] readOnlyValues = shape.ReadOnlyValues;
					foreach (FieldInfo fieldInfo3 in readOnlyValues)
					{
						fieldInfo3.SetValue(obj, fieldInfo3.GetValue(source));
					}
				}
				return obj;
			}
			return MergeArray(source2, existing as Array);
		}

		private Array MergeArray(Array source, Array? existing)
		{
			Type elementType = source.GetType().GetElementType();
			bool flag = existing != null && existing.Rank == source.Rank && Enumerable.Range(0, source.Rank).All((int dimension) => existing.GetLength(dimension) == source.GetLength(dimension));
			Array array = (flag ? existing : source);
			_placed[source] = array;
			if (ProjectGraph.IsValue(elementType))
			{
				if (flag)
				{
					Array.Copy(source, array, source.Length);
				}
				return array;
			}
			if (source.Rank != 1)
			{
				if (flag)
				{
					Array.Copy(source, array, source.Length);
				}
				return array;
			}
			for (int num = 0; num < source.Length; num++)
			{
				array.SetValue(Merge(source.GetValue(num), flag ? array.GetValue(num) : null), num);
			}
			return array;
		}

		private List<MeshVertex> MergeVertices(List<MeshVertex> source, List<MeshVertex>? existing)
		{
			List<MeshVertex> list = existing ?? source;
			_placed[source] = list;
			MeshVertex[] array = new MeshVertex[source.Count];
			for (int i = 0; i < source.Count; i++)
			{
				MeshVertex meshVertex = source[i];
				if (_placed.TryGetValue(meshVertex, out object value))
				{
					array[i] = (MeshVertex)value;
					continue;
				}
				MeshVertex meshVertex2 = ((existing != null && i < existing.Count && _reused.Add(existing[i])) ? existing[i] : meshVertex);
				if (meshVertex2 != meshVertex)
				{
					meshVertex2.Raw0 = meshVertex.Raw0;
					meshVertex2.Raw1 = meshVertex.Raw1;
					meshVertex2.Raw2 = meshVertex.Raw2;
					meshVertex2.Raw3 = meshVertex.Raw3;
					meshVertex2.Raw4 = meshVertex.Raw4;
					meshVertex2.Raw5 = meshVertex.Raw5;
					meshVertex2.Raw6 = meshVertex.Raw6;
					meshVertex2.Raw7 = meshVertex.Raw7;
				}
				_placed[meshVertex] = meshVertex2;
				array[i] = meshVertex2;
			}
			list.Clear();
			list.AddRange(array);
			return list;
		}

		internal List<T> MergeList<T>(List<T> source, List<T>? existing)
		{
			List<T> list = existing ?? source;
			_placed[source] = list;
			if (ProjectGraph.IsValue(typeof(T)))
			{
				if (existing != null && !existing.SequenceEqual(source))
				{
					existing.Clear();
					existing.AddRange(source);
				}
				return list;
			}
			T[] array = new T[source.Count];
			for (int i = 0; i < source.Count; i++)
			{
				array[i] = (T)Merge(source[i], (existing != null && i < existing.Count) ? ((object)existing[i]) : null);
			}
			list.Clear();
			list.AddRange(array);
			return list;
		}

		internal Dictionary<TKey, TValue> MergeDictionary<TKey, TValue>(Dictionary<TKey, TValue> source, Dictionary<TKey, TValue>? existing) where TKey : notnull
		{
			Dictionary<TKey, TValue> dictionary = existing ?? source;
			_placed[source] = dictionary;
			List<KeyValuePair<TKey, TValue>> list = new List<KeyValuePair<TKey, TValue>>(source.Count);
			TKey key;
			TValue value;
			foreach (KeyValuePair<TKey, TValue> item in source)
			{
				item.Deconstruct(out key, out value);
				TKey val = key;
				TValue val2 = value;
				TKey key2 = (TKey)Merge(val, null);
				TValue val3;
				if (existing == null || !existing.TryGetValue(key2, out TValue value2))
				{
					value = default(TValue);
					val3 = value;
				}
				else
				{
					val3 = value2;
				}
				TValue val4 = val3;
				list.Add(new KeyValuePair<TKey, TValue>(key2, (TValue)Merge(val2, val4)));
			}
			dictionary.Clear();
			foreach (KeyValuePair<TKey, TValue> item2 in list)
			{
				item2.Deconstruct(out key, out value);
				TKey key3 = key;
				TValue value3 = value;
				dictionary[key3] = value3;
			}
			return dictionary;
		}

		internal HashSet<T> MergeSet<T>(HashSet<T> source, HashSet<T>? existing)
		{
			HashSet<T> hashSet = existing ?? source;
			_placed[source] = hashSet;
			T[] other = source.Select((T item) => (T)Merge(item, null)).ToArray();
			hashSet.Clear();
			hashSet.UnionWith(other);
			return hashSet;
		}

		private static Func<Assigner, object, object?, object>? CreateCollectionMerger(Type type)
		{
			Type type2 = ProjectGraph.CollectionDefinition(type);
			if ((object)type2 == null)
			{
				return null;
			}
			MethodInfo methodInfo = ((type2 == typeof(List<>)) ? ListMethod : ((type2 == typeof(Dictionary<, >)) ? DictionaryMethod : SetMethod));
			return (Func<Assigner, object, object, object>)methodInfo.MakeGenericMethod(type.GetGenericArguments()).Invoke(null, null);
		}

		private static Func<Assigner, object, object?, object> ForList<T>()
		{
			return (Assigner assigner, object source, object? existing) => assigner.MergeList((List<T>)source, existing as List<T>);
		}

		private static Func<Assigner, object, object?, object> ForDictionary<TKey, TValue>() where TKey : notnull
		{
			return (Assigner assigner, object source, object? existing) => assigner.MergeDictionary((Dictionary<TKey, TValue>)source, existing as Dictionary<TKey, TValue>);
		}

		private static Func<Assigner, object, object?, object> ForSet<T>()
		{
			return (Assigner assigner, object source, object? existing) => assigner.MergeSet((HashSet<T>)source, existing as HashSet<T>);
		}
	}

	public static T Clone<T>(T root) where T : class
	{
		return CloneWithStatistics(root).Root;
	}

	public static Copy<T> CloneWithStatistics<T>(T root) where T : class
	{
		ArgumentNullException.ThrowIfNull(root, nameof(root));
		Copier copier = new Copier();
		T root2 = (T)copier.Copy(root);
		return new Copy<T>(root2, copier.Bytes, copier.Untracked.OrderBy<string, string>((string name) => name, StringComparer.Ordinal).ToArray());
	}

	public static void Assign<T>(T target, T source) where T : class
	{
		ArgumentNullException.ThrowIfNull(target, nameof(target));
		ArgumentNullException.ThrowIfNull(source, nameof(source));
		if (target.GetType() != source.GetType())
		{
			throw new ArgumentException("The source is not a copy of the target.", nameof(source));
		}
		new Assigner().Assign(source, target);
	}
}
