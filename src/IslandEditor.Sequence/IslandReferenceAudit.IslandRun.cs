using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Core.Models;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

public static partial class IslandReferenceAudit
{
	// ------------------------------------------------------------------ per island

	private sealed partial class IslandRun(string island, GameProfile profile, IGameDataSource source, Totals totals, Census census)
	{
		private readonly Dictionary<string, KindTotals> _local = new(StringComparer.Ordinal);

		public void Audit()
		{
			IslandScene scene = IslandSceneLoader.Load(profile, source, island);

			MaterialSet(scene);
			Ambient(scene);
			PropFiles(scene);
			Placements(scene);
			GroundObjects(scene);
			EngineDocuments();
			MapImages(scene);

			foreach ((string kind, KindTotals value) in _local)
			{
				totals.Add(kind, value);
			}
		}

		public IEnumerable<string> CsvRows()
		{
			foreach ((string kind, KindTotals value) in _local.OrderBy(pair => pair.Key, StringComparer.Ordinal))
			{
				yield return $"{island},{kind},{value.Total},{value.Resolved},{value.Unresolved}";
			}
		}

		private void Add(string kind, string value, bool resolved)
		{
			if (!_local.TryGetValue(kind, out KindTotals? kindTotals))
			{
				kindTotals = new KindTotals();
				_local[kind] = kindTotals;
			}
			kindTotals.Add(value, resolved);
			if (resolved)
			{
				string extension = Path.GetExtension(value.Replace('|', '/'));
				if (extension.Length > 0)
				{
					ReferencedExtensions.Add(extension.ToLowerInvariant());
				}
			}
			else
			{
				totals.NoteUnresolved(kind, value);
			}
		}

		private bool Resolve(string path) => source.TryFind(path, out _);

	}
}
