using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using IslandEditor.Core.Terrain;

namespace IslandEditor.Core.Models;

public sealed class IslandProjectSnapshot
{
	private sealed class Walker
	{
		private readonly HashSet<object> _visited = new HashSet<object>(ReferenceEqualityComparer.Instance);

		private readonly Stack<object> _pending = new Stack<object>();

		public List<Action> Restores { get; } = new List<Action>();

		public HashSet<string> Untracked { get; } = new HashSet<string>(StringComparer.Ordinal);

		public long Bytes { get; set; }

		public void Visit(object? value)
		{
			if (value != null && !(value is string))
			{
				Type type = value.GetType();
				if (!type.IsValueType && _visited.Add(value))
				{
					_pending.Push(value);
				}
			}
		}

		public void Run()
		{
			object result;
			while (_pending.TryPop(out result))
			{
				Capture(result);
			}
		}

		private void Capture(object value)
		{
			if (!(value is Array array))
			{
				if (!(value is List<MeshVertex> vertices))
				{
					if (value is MeshVertex vertex)
					{
						CaptureVertex(vertex);
						return;
					}
					Type type = value.GetType();
					if (CollectionCapturer.TryGet(type, out Action<Walker, object> capturer))
					{
						capturer(this, value);
					}
					else if (!ProjectGraph.IsOwnType(type) || value is IEnumerable)
					{
						if (!ProjectGraph.IsKnownImmutable(type))
						{
							Untracked.Add(type.FullName ?? type.Name);
						}
					}
					else
					{
						CaptureFields(value, ProjectGraph.Shape.For(type));
					}
				}
				else
				{
					CaptureVertices(vertices);
				}
			}
			else
			{
				CaptureArray(array);
			}
		}

		private void CaptureArray(Array array)
		{
			Type elementType = array.GetType().GetElementType();
			Array copy = (Array)array.Clone();
			Restores.Add(delegate
			{
				Array.Copy(copy, array, copy.Length);
			});
			if (elementType.IsPrimitive)
			{
				Bytes += Buffer.ByteLength(array);
				return;
			}
			Bytes += (long)array.Length * (long)IntPtr.Size;
			if (IsValue(elementType))
			{
				return;
			}
			foreach (object item in array)
			{
				Visit(item);
			}
		}

		private void CaptureVertices(List<MeshVertex> vertices)
		{
			MeshVertex[] items = vertices.ToArray();
			int[] raw = new int[items.Length * 8];
			for (int i = 0; i < items.Length; i++)
			{
				MeshVertex meshVertex = items[i];
				int num = i * 8;
				raw[num] = meshVertex.Raw0;
				raw[num + 1] = meshVertex.Raw1;
				raw[num + 2] = meshVertex.Raw2;
				raw[num + 3] = meshVertex.Raw3;
				raw[num + 4] = meshVertex.Raw4;
				raw[num + 5] = meshVertex.Raw5;
				raw[num + 6] = meshVertex.Raw6;
				raw[num + 7] = meshVertex.Raw7;
			}
			Bytes += (long)items.Length * (long)(IntPtr.Size + 32);
			Restores.Add(delegate
			{
				vertices.Clear();
				vertices.AddRange(items);
				for (int j = 0; j < items.Length; j++)
				{
					MeshVertex meshVertex2 = items[j];
					int num2 = j * 8;
					meshVertex2.Raw0 = raw[num2];
					meshVertex2.Raw1 = raw[num2 + 1];
					meshVertex2.Raw2 = raw[num2 + 2];
					meshVertex2.Raw3 = raw[num2 + 3];
					meshVertex2.Raw4 = raw[num2 + 4];
					meshVertex2.Raw5 = raw[num2 + 5];
					meshVertex2.Raw6 = raw[num2 + 6];
					meshVertex2.Raw7 = raw[num2 + 7];
				}
			});
		}

		private void CaptureVertex(MeshVertex vertex)
		{
			int[] raw = vertex.RawValues;
			Bytes += raw.Length * 4;
			Restores.Add(delegate
			{
				vertex.RawValues = raw;
			});
		}

		private void CaptureFields(object value, ProjectGraph.Shape shape)
		{
			if (shape.Writable.Length != 0)
			{
				object?[] values = new object[shape.Writable.Length];
				for (int i = 0; i < values.Length; i++)
				{
					values[i] = shape.Writable[i].GetValue(value);
					if (!shape.ByReference[i])
					{
						Visit(values[i]);
					}
				}
				Bytes += (long)values.Length * (long)IntPtr.Size;
				FieldInfo[] fields = shape.Writable;
				Restores.Add(delegate
				{
					for (int j = 0; j < fields.Length; j++)
					{
						fields[j].SetValue(value, values[j]);
					}
				});
			}
			FieldInfo[] readOnly = shape.ReadOnly;
			foreach (FieldInfo fieldInfo in readOnly)
			{
				Visit(fieldInfo.GetValue(value));
			}
		}

		internal void CaptureList<T>(List<T> list)
		{
			T[] items = list.ToArray();
			Bytes += (long)items.Length * (long)ElementSize<T>();
			Restores.Add(delegate
			{
				list.Clear();
				list.AddRange(items);
			});
			if (!IsValue(typeof(T)))
			{
				T[] array = items;
				foreach (T val in array)
				{
					Visit(val);
				}
			}
		}

		internal void CaptureDictionary<TKey, TValue>(Dictionary<TKey, TValue> dictionary) where TKey : notnull
		{
			KeyValuePair<TKey, TValue>[] items = dictionary.ToArray();
			Bytes += (long)items.Length * (long)(ElementSize<TKey>() + ElementSize<TValue>());
			Restores.Add(delegate
			{
				dictionary.Clear();
				KeyValuePair<TKey, TValue>[] array2 = items;
				for (int i = 0; i < array2.Length; i++)
				{
					KeyValuePair<TKey, TValue> keyValuePair2 = array2[i];
					dictionary[keyValuePair2.Key] = keyValuePair2.Value;
				}
			});
			bool flag = !IsValue(typeof(TKey));
			bool flag2 = !IsValue(typeof(TValue));
			if (!(flag | flag2))
			{
				return;
			}
			KeyValuePair<TKey, TValue>[] array = items;
			for (int num = 0; num < array.Length; num++)
			{
				KeyValuePair<TKey, TValue> keyValuePair = array[num];
				if (flag)
				{
					Visit(keyValuePair.Key);
				}
				if (flag2)
				{
					Visit(keyValuePair.Value);
				}
			}
		}

		internal void CaptureSet<T>(HashSet<T> set)
		{
			T[] items = set.ToArray();
			Bytes += (long)items.Length * (long)ElementSize<T>();
			Restores.Add(delegate
			{
				set.Clear();
				set.UnionWith(items);
			});
			if (!IsValue(typeof(T)))
			{
				T[] array = items;
				foreach (T val in array)
				{
					Visit(val);
				}
			}
		}

		private static int ElementSize<T>()
		{
			return typeof(T).IsPrimitive ? Marshal.SizeOf<T>() : IntPtr.Size;
		}
	}

	private static class CollectionCapturer
	{
		private static readonly ConcurrentDictionary<Type, Action<Walker, object>?> Cache = new ConcurrentDictionary<Type, Action<Walker, object>>();

		private static readonly MethodInfo ListMethod = typeof(CollectionCapturer).GetMethod("ForList", BindingFlags.Static | BindingFlags.NonPublic);

		private static readonly MethodInfo DictionaryMethod = typeof(CollectionCapturer).GetMethod("ForDictionary", BindingFlags.Static | BindingFlags.NonPublic);

		private static readonly MethodInfo SetMethod = typeof(CollectionCapturer).GetMethod("ForSet", BindingFlags.Static | BindingFlags.NonPublic);

		public static bool TryGet(Type type, out Action<Walker, object> capturer)
		{
			return (capturer = Cache.GetOrAdd(type, Create)) != null;
		}

		private static Action<Walker, object>? Create(Type type)
		{
			Type type2 = ProjectGraph.CollectionDefinition(type);
			if ((object)type2 == null)
			{
				return null;
			}
			MethodInfo methodInfo = ((type2 == typeof(List<>)) ? ListMethod : ((type2 == typeof(Dictionary<, >)) ? DictionaryMethod : SetMethod));
			return (Action<Walker, object>)methodInfo.MakeGenericMethod(type.GetGenericArguments()).Invoke(null, null);
		}

		private static Action<Walker, object> ForList<T>()
		{
			return delegate(Walker walker, object value)
			{
				walker.CaptureList((List<T>)value);
			};
		}

		private static Action<Walker, object> ForDictionary<TKey, TValue>() where TKey : notnull
		{
			return delegate(Walker walker, object value)
			{
				walker.CaptureDictionary((Dictionary<TKey, TValue>)value);
			};
		}

		private static Action<Walker, object> ForSet<T>()
		{
			return delegate(Walker walker, object value)
			{
				walker.CaptureSet((HashSet<T>)value);
			};
		}
	}

	private readonly Action[] _restores;

	public IslandProject Project { get; }

	public int ObjectCount { get; }

	public long CopiedBytes { get; }

	public IReadOnlyList<string> UntrackedTypes { get; }

	public TimeSpan CaptureTime { get; }

	private IslandProjectSnapshot(IslandProject project, Action[] restores, int objectCount, long copiedBytes, IReadOnlyList<string> untrackedTypes, TimeSpan captureTime)
	{
		Project = project;
		_restores = restores;
		ObjectCount = objectCount;
		CopiedBytes = copiedBytes;
		UntrackedTypes = untrackedTypes;
		CaptureTime = captureTime;
	}

	public static IslandProjectSnapshot Capture(IslandProject project)
	{
		ArgumentNullException.ThrowIfNull(project, nameof(project));
		Stopwatch stopwatch = Stopwatch.StartNew();
		Walker walker = new Walker();
		walker.Visit(project);
		walker.Run();
		stopwatch.Stop();
		return new IslandProjectSnapshot(project, walker.Restores.ToArray(), walker.Restores.Count, walker.Bytes, walker.Untracked.OrderBy<string, string>((string name) => name, StringComparer.Ordinal).ToArray(), stopwatch.Elapsed);
	}

	public void Restore()
	{
		List<Exception> list = null;
		Action[] restores = _restores;
		foreach (Action action in restores)
		{
			try
			{
				action();
			}
			catch (Exception item)
			{
				(list ?? (list = new List<Exception>())).Add(item);
			}
		}
		if (list != null)
		{
			throw new AggregateException("The island project could not be fully restored.", list);
		}
	}

	private static bool IsValue(Type type)
	{
		return ProjectGraph.IsValue(type);
	}
}
