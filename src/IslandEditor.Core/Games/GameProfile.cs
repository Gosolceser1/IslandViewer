using System;
using System.Collections.Generic;
using System.Linq;
using IslandEditor.Core.Localization;

namespace IslandEditor.Core.Games;

public sealed class GameProfile
{
	private readonly GameArchiveSet? _archiveSet;

	private readonly GamePathTable? _paths;

	private readonly GameIslandFormats? _islandFormats;

	private readonly MaterialMapStorageKind? _materialMapStorage;

	private readonly GameEngineConstants? _engine;

	private readonly GameRendererKind? _renderer;

	private readonly GameModPackaging? _modPackaging;

	private readonly GameRd3dBlockMaps? _rd3dBlockMaps;

	private readonly GameObjectShaders? _objectShaders;

	public GameId Id { get; }

	public string DisplayNameSource { get; }

	public string DisplayName => TextCatalog.T(DisplayNameSource);

	public GameInstallEvidence Install { get; }

	public GameFileDbFormat FileDb { get; }

	public GameIslandValidation IslandValidation { get; }

	public GameArchiveSet ArchiveSet => _archiveSet ?? throw Missing(GameFeature.ArchiveSet);

	public GamePathTable Paths => _paths ?? throw Missing(GameFeature.Paths);

	public GameIslandFormats IslandFormats => _islandFormats ?? throw Missing(GameFeature.IslandFormats);

	public MaterialMapStorageKind MaterialMapStorage => _materialMapStorage ?? throw Missing(GameFeature.MaterialMapStorage);

	public GameEngineConstants Engine => _engine ?? throw Missing(GameFeature.TerrainConstants);

	public GameRendererKind Renderer => _renderer ?? throw Missing(GameFeature.Renderer);

	public GameModPackaging ModPackaging => _modPackaging ?? throw Missing(GameFeature.ModPackaging);

	public GameRd3dBlockMaps Rd3dBlockMaps => _rd3dBlockMaps ?? throw Missing(GameFeature.Rd3dBlockMaps);

	public GameObjectShaders ObjectShaders => _objectShaders ?? throw Missing(GameFeature.ObjectShaders);

	public GamePostConstants? Post { get; init; }

	public GameWaterFieldNames? WaterFields { get; init; }

	public IReadOnlyList<GameFeature> UnsupportedFeatures
	{
		get
		{
			List<GameFeature> list = new List<GameFeature>();
			list.AddRange(((object)_archiveSet == null) ? ((IEnumerable<GameFeature>)new GameFeature[1]) : ((IEnumerable<GameFeature>)Array.Empty<GameFeature>()));
			list.AddRange(((object)_paths != null) ? ((IEnumerable<GameFeature>)Array.Empty<GameFeature>()) : ((IEnumerable<GameFeature>)new GameFeature[1] { GameFeature.Paths }));
			list.AddRange(((object)_islandFormats != null) ? ((IEnumerable<GameFeature>)Array.Empty<GameFeature>()) : ((IEnumerable<GameFeature>)new GameFeature[1] { GameFeature.IslandFormats }));
			MaterialMapStorageKind? materialMapStorage = _materialMapStorage;
			list.AddRange(materialMapStorage.HasValue ? ((IEnumerable<GameFeature>)Array.Empty<GameFeature>()) : ((IEnumerable<GameFeature>)new GameFeature[1] { GameFeature.MaterialMapStorage }));
			list.AddRange(((object)_engine != null) ? ((IEnumerable<GameFeature>)Array.Empty<GameFeature>()) : ((IEnumerable<GameFeature>)new GameFeature[1] { GameFeature.TerrainConstants }));
			GameRendererKind? renderer = _renderer;
			list.AddRange(renderer.HasValue ? ((IEnumerable<GameFeature>)Array.Empty<GameFeature>()) : ((IEnumerable<GameFeature>)new GameFeature[1] { GameFeature.Renderer }));
			list.AddRange(((object)_modPackaging != null) ? ((IEnumerable<GameFeature>)Array.Empty<GameFeature>()) : ((IEnumerable<GameFeature>)new GameFeature[1] { GameFeature.ModPackaging }));
			list.AddRange(((object)_rd3dBlockMaps != null) ? ((IEnumerable<GameFeature>)Array.Empty<GameFeature>()) : ((IEnumerable<GameFeature>)new GameFeature[1] { GameFeature.Rd3dBlockMaps }));
			list.AddRange(((object)_objectShaders != null) ? ((IEnumerable<GameFeature>)Array.Empty<GameFeature>()) : ((IEnumerable<GameFeature>)new GameFeature[1] { GameFeature.ObjectShaders }));
			return new ReadOnlyList<GameFeature>(list);
		}
	}

	public string? DefaultMaterialSetName { get; }

	public GameProfile(GameId id, string displayNameSource, GameInstallEvidence install, GameFileDbFormat fileDb, GameIslandValidation islandValidation, GameArchiveSet? archiveSet = null, GamePathTable? paths = null, GameIslandFormats? islandFormats = null, MaterialMapStorageKind? materialMapStorage = null, GameEngineConstants? engine = null, GameRendererKind? renderer = null, GameModPackaging? modPackaging = null, GameRd3dBlockMaps? rd3dBlockMaps = null, GameObjectShaders? objectShaders = null, string? defaultMaterialSetName = null)
	{
		if ((object)modPackaging != null && paths?.ModdedIslandPoolFolder == null)
		{
			throw new ArgumentException("A game with a mod export needs the pool folder exported islands go to.", nameof(paths));
		}
		Id = id;
		DisplayNameSource = displayNameSource;
		Install = install;
		FileDb = fileDb;
		IslandValidation = islandValidation ?? throw new ArgumentNullException(nameof(islandValidation));
		_archiveSet = archiveSet;
		_paths = paths;
		_islandFormats = islandFormats;
		_materialMapStorage = materialMapStorage;
		_engine = engine;
		_renderer = renderer;
		_modPackaging = modPackaging;
		_rd3dBlockMaps = rd3dBlockMaps;
		_objectShaders = objectShaders;
		DefaultMaterialSetName = (string.IsNullOrWhiteSpace(defaultMaterialSetName) ? null : defaultMaterialSetName);
	}

	public bool Supports(GameFeature feature)
	{
		return !UnsupportedFeatures.Contains(feature);
	}

	public void Require(GameFeature feature)
	{
		if (!Supports(feature))
		{
			throw Missing(feature);
		}
	}

	public override string ToString()
	{
		return Id.ToString();
	}

	private GameFeatureNotSupportedException Missing(GameFeature feature)
	{
		return new GameFeatureNotSupportedException(this, feature);
	}
}
