using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IslandEditor.Core.Common;

public static class UnappliedMaterialReport
{
	public sealed class Scope : IDisposable
	{
		private readonly Dictionary<string, int[]> _entries = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);

		private readonly List<string> _order = new List<string>();

		public bool HasEntries
		{
			get
			{
				lock (Gate)
				{
					return _entries.Count > 0;
				}
			}
		}

		public IReadOnlyList<(string Subject, IReadOnlyList<int> MaterialIds)> Entries
		{
			get
			{
				lock (Gate)
				{
					return _order.Select((string subject) => ((string subject, IReadOnlyList<int>))(subject: subject, _entries[subject])).ToArray();
				}
			}
		}

		internal Scope()
		{
		}

		public string DescribeEntries()
		{
			return string.Join(Environment.NewLine, Entries.Select<(string, IReadOnlyList<int>), string>(((string Subject, IReadOnlyList<int> MaterialIds) entry) => entry.Subject + ": " + string.Join(", ", entry.MaterialIds.Select((int id) => id.ToString(CultureInfo.InvariantCulture)))));
		}

		internal void Add(string subject, IReadOnlyCollection<int> materialIds)
		{
			if (!_entries.ContainsKey(subject))
			{
				_order.Add(subject);
			}
			_entries[subject] = materialIds.Distinct().Order().ToArray();
		}

		public void Dispose()
		{
			lock (Gate)
			{
				ActiveScopes.Remove(this);
			}
		}
	}

	private static readonly object Gate = new object();

	private static readonly List<Scope> ActiveScopes = new List<Scope>();

	public static Scope Begin()
	{
		Scope scope = new Scope();
		lock (Gate)
		{
			ActiveScopes.Add(scope);
		}
		return scope;
	}

	public static void Record(string subject, IReadOnlyCollection<int> materialIds)
	{
		if (materialIds.Count == 0)
		{
			return;
		}
		lock (Gate)
		{
			foreach (Scope activeScope in ActiveScopes)
			{
				activeScope.Add(subject, materialIds);
			}
		}
	}
}
