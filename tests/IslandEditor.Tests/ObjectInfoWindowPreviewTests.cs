using System.IO;
using System.Numerics;
using System.Windows.Media.Imaging;
using IslandEditor.Core.Common;
using IslandEditor.Sequence;
using IslandEditor.Viewer;

using IslandEditor.Core.Logging;

namespace IslandEditor.Tests;

/// <summary>
/// Offscreen render (fixture: a stub RdmMesh.Empty mesh, so mesh rows report 0 vertices by design) of the Object Info window body. Always checks that the body lays out and renders; writes
/// PNGs only when <c>INSPECTOR_PREVIEW_DIR</c> is set, so a normal test run leaves no files behind.
/// </summary>
public class ObjectInfoWindowPreviewTests
{
	private static PropScene Scene()
	{
		const string folder = "data/graphics/buildings/special/harbor_15_colony01/";
		PropModel model = new()
		{
			DeclaredPath = folder + "rdm/harbor_15_01_colony01_lod0.rdm",
			DescriptorPath = folder + "harbor_15_colony01.cfg",
			Type = "",
			Mesh = RdmMesh.Empty,
			Material = PropMaterial.Default with
			{
				DiffusePath = folder + "maps/harbor_15_colony01_diff_0.dds",
				NormalPath = folder + "maps/harbor_15_colony01_norm.psd",
				MetallicPath = folder + "maps/harbor_15_colony01_metal.psd",
				AlphaRef = 0.3f,
			},
			DiffusePath = folder + "maps/harbor_15_colony01_diff_0.dds",
			LevelMeshes = [null, RdmMesh.Empty],
		};
		IslandPlacementInstance origin = new("101330", null, folder + "harbor_15_colony01.cfg",
			[folder + "rdm/harbor_15_01_colony01_lod0.rdm", folder + "rdm/harbor_15_02_colony01_lod0.rdm", "data/graphics/props/storage/rdm/barrel_metal_01_lod0.rdm",
			 "data/graphics/props/furniture/rdm/stool_01_lod0.rdm", "data/graphics/props/storage/rdm/spool.rdm", "data/graphics/props/lamps/rdm/electric_lamp_01.rdm"],
			new Float3(161f, 0.55f, 172f), 0f, new Float3(1f, 1f, 1f), Quaternion.Identity, Vector4.One, 10,
			"161 0.55 172", null, null, "0 0 0 1", "absent->1");
		return new PropScene
		{
			Models = [model],
			Instances = [new IslandPropInstance(0, new Float3(160.979f, 0.55f, 171.394f), new Quaternion(0f, 0.9f, 0f, 0.4358f), new Float3(1f, 1f, 1f), Vector4.One, false)],
			Unresolved = [],
			PlacementOrigins = new Dictionary<int, IslandPlacementInstance> { [0] = origin },
		};
	}

	[Fact]
	public void BodyRendersAtNarrowAndWideSizes()
	{
		PropScene scene = Scene();
		LogEntry[] log =
		[
			new(DateTime.Now, 1, IslandEditor.Core.Logging.LogLevel.Warning, LogKind.Omission, LogModule.Rd3d, "props", "RenderOmission: harbor_15_colony01_norm.psd declared but no switch enables it (data/graphics/buildings/special/harbor_15_colony01/harbor_15_colony01.cfg)"),
			new(DateTime.Now, 1, IslandEditor.Core.Logging.LogLevel.Warning, LogKind.Info, LogModule.Rd3d, "props", "unrelated line"),
		];
		IReadOnlyList<InfoEntry> entries = ObjectInspector.WithLog(ObjectInspector.DescribeEntries(scene, 0, null, 42.5f), scene, 0, log);
		const string cfg = """
			<Config><ConfigType>MAIN</ConfigType>
			<Models><Config><ConfigType>MODEL</ConfigType>
			<FileName>data/graphics/buildings/special/harbor_15_colony01/rdm/harbor_15_01_colony01_lod0.rdm</FileName>
			<Materials><Config><ConfigType>MATERIAL</ConfigType><Name>harbor_main</Name><ShaderID>8</ShaderID></Config></Materials>
			</Config></Models>
			<Particles><Config><ConfigType>PARTICLE</ConfigType><FileName>data/graphics/effects/smoke.rdp</FileName></Config></Particles>
			<Decals><Config><ConfigType>DECAL</ConfigType><Type>Water</Type></Config></Decals>
			</Config>
			""";
		entries = ObjectConfigInspector.Append(entries, "data/graphics/buildings/special/harbor_15_colony01/harbor_15_colony01.cfg",
			path => path.EndsWith(".cfg", StringComparison.Ordinal) ? System.Text.Encoding.UTF8.GetBytes(cfg) : null);
		Assert.Contains(entries, entry => entry.Term == "part 1 material" && entry.Value.Contains("ShaderID 8", StringComparison.Ordinal));
		Assert.Contains(entries, entry => entry.Term == "particle");
		Assert.Contains(entries, entry => entry.Kind == InfoLineKind.Tree && entry.Term == "Config  MAIN");
		// Fixture rows in the shape Dx12Viewer.AppendRenderState emits (it needs a live device, so the values here are made up for the layout only).
		entries =
		[
			.. entries,
			InfoEntry.Section("RENDER"),
			new InfoEntry(InfoLineKind.Note, "pass", "props (viewer prop pass)", "bind"),
			new InfoEntry(InfoLineKind.Note, "fxo variant", "NOT FOUND: this pass records no shipped .fxo variant for the mesh (it draws with the viewer's prop pipeline)", "bind"),
			InfoEntry.Field("level this frame", "1"),
			InfoEntry.Section("LOD PATHS"),
			new InfoEntry(InfoLineKind.Ok, "level 0", "data/graphics/x/rdm/x_lod0.rdm", "reader"),
			new InfoEntry(InfoLineKind.Ok, "level 1", "data/graphics/x/rdm/x_lod1.rdm   drawn this frame", "reader"),
			InfoEntry.Section("TEXTURES"),
			new InfoEntry(InfoLineKind.Ok, "diffuse", "BC7_UNorm_SRgb   1024 x 1024   11 mip(s)   1,365 KiB on the GPU", "upload"),
		];
		Assert.Contains(entries, entry => entry.Term.StartsWith("RO-", StringComparison.Ordinal));
		Assert.DoesNotContain(entries, entry => entry.Value == "unrelated line");
		string? dir = Environment.GetEnvironmentVariable("INSPECTOR_PREVIEW_DIR");
		Exception? failure = null;
		Thread thread = new(() =>
		{
			try
			{
				foreach ((int width, int height) in new[] { (720, 1000), (1400, 1000), (1400, 2000) })
				{
					BitmapSource bitmap = ObjectInfoWindow.Render(entries, width, height);
					Assert.Equal(width, bitmap.PixelWidth);
					if (!string.IsNullOrEmpty(dir))
					{
						Directory.CreateDirectory(dir);
						PngBitmapEncoder encoder = new();
						encoder.Frames.Add(BitmapFrame.Create(bitmap));
						using FileStream stream = File.Create(Path.Combine(dir, $"{Environment.GetEnvironmentVariable("INSPECTOR_PREVIEW_TAG") ?? "preview"}-{width}x{height}.png"));
						encoder.Save(stream);
					}
				}
			}
			catch (Exception exception)
			{
				failure = exception;
			}
		});
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		thread.Join();
		Assert.True(failure == null, failure?.ToString());
	}
}
