using System.Globalization;
using System.Numerics;
using System.Text;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's failure-highlighting object, read verbatim from the shipped data
/// (<c>data/graphics/effects/failure/</c>, docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md section 2):
///
/// <code>
/// failure_config.cfg  ->  Models/FileName                     = failure_mesh.rdm
///                     ->  Models/Materials/Config/cModelDiffTex = failure_texture.png
///                     ->  MeshCenter / MeshExtent / MeshRadius
///                     ->  cDiffuseColor / cAlphaRef / ShaderID / VertexFormat
/// failure_texture.png ->  failure_texture_0.dds   (the .png the config names is not shipped)
/// </code>
///
/// <para>
/// <b>The config cannot be read with <see cref="PropDescriptor"/>.</b> The <c>.prp</c> pseudo-XML
/// closes every element with a bare <c>&lt;/&gt;</c>; this <c>.cfg</c> closes containers with a
/// named tag (<c>&lt;/Config&gt;</c>). <see cref="PropNode.Parse"/> still recovers every leaf
/// (measured: <c>ConfigType</c>, <c>Center.y</c>, <c>MeshRadius</c>, <c>cAlphaRef</c> and
/// <c>FileName</c> all resolve), but each leaf becomes a child of the previous one, and the config
/// has no <c>MeshFileName</c> element at all - so <see cref="PropDescriptor.Read"/> returns
/// <c>no MeshFileName</c>. The reader below therefore reuses the shipped tokeniser and does its own
/// lookups, without touching <c>PropDescriptor.cs</c>.
/// </para>
/// </summary>
public sealed class FailureMarkerAssets
{
	/// <summary>
	/// <c>Debugging/FailureConfigFileName</c> from the engine-written
	/// <c>Documents\Anno 1800\config\engine.ini</c>, verbatim (docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md section 1).
	/// </summary>
	public const string ConfigPath = "data/graphics/effects/failure/failure_config.cfg";

	public required string MeshPath { get; init; }

	/// <summary>The <c>_0.dds</c> slice resolved from <c>cModelDiffTex</c>.</summary>
	public required string TexturePath { get; init; }

	public required RdmMesh Mesh { get; init; }
	public required DdsImage Texture { get; init; }
	public required Vector3 MeshCenter { get; init; }
	public required Vector3 MeshExtent { get; init; }
	public required float MeshRadius { get; init; }
	public required Vector3 DiffuseColor { get; init; }
	public required float AlphaRef { get; init; }
	public required int ShaderId { get; init; }
	public required string VertexFormat { get; init; }

	/// <summary>
	/// Reads the shipped config, mesh and diffuse. <paramref name="reader"/> is the viewer's game-path
	/// reader (null = the path is not in the data source). Returns null with a reason on failure;
	/// nothing is substituted.
	/// </summary>
	public static FailureMarkerAssets? Load(Func<string, byte[]?> reader, out string error)
	{
		error = "";
		byte[]? configBytes = reader(ConfigPath);
		if (configBytes == null)
		{
			error = $"{ConfigPath} NOT FOUND";
			return null;
		}
		PropNode root = PropNode.Parse(Encoding.UTF8.GetString(configBytes));

		string? meshField = Leaf(root, "FileName");
		if (meshField == null)
		{
			error = $"{ConfigPath}: no <FileName> element (Models/FileName)";
			return null;
		}
		string meshPath = meshField.Replace('\\', '/');
		byte[]? meshBytes = reader(meshPath);
		if (meshBytes == null)
		{
			error = $"{meshPath} NOT FOUND (named by {ConfigPath})";
			return null;
		}
		RdmMesh? mesh = RdmMesh.Read(meshBytes, meshPath, out string meshError);
		if (mesh == null)
		{
			error = $"{meshPath}: {meshError}";
			return null;
		}

		// cModelDiffTex names a .png that is not shipped; the data carries <stem>_0.dds .. _4.dds.
		// The same <stem>_0.dds rule the prop loader uses for .psd textures (PropScene.ResolveTexture).
		string? diffuseField = Leaf(root, "cModelDiffTex");
		if (diffuseField == null)
		{
			error = $"{ConfigPath}: no <cModelDiffTex> element";
			return null;
		}
		string stem = diffuseField[..^Path.GetExtension(diffuseField).Length].Replace('\\', '/');
		string texturePath = stem + "_0.dds";
		byte[]? textureBytes = reader(texturePath);
		if (textureBytes == null)
		{
			error = $"{texturePath} NOT FOUND (resolved from cModelDiffTex {diffuseField})";
			return null;
		}
		DdsImage? texture = DdsTexture.Decode(textureBytes, out string ddsError);
		if (texture == null && ddsError.StartsWith("unsupported format", StringComparison.Ordinal))
		{
			// Same fallback the prop texture path uses: BC7/BC6H pages decode through D3D12.
			texture = GpuTextureDecode.Decode(textureBytes, out string gpuError);
			if (texture == null)
			{
				ddsError = gpuError;
			}
		}
		if (texture == null)
		{
			error = $"{texturePath}: {ddsError}";
			return null;
		}

		FailureMarkerAssets assets = new()
		{
			MeshPath = meshPath,
			TexturePath = texturePath,
			Mesh = mesh,
			Texture = texture,
			MeshCenter = ParseVector3(root, "MeshCenter"),
			MeshExtent = ParseVector3(root, "MeshExtent"),
			MeshRadius = Float(root, "MeshRadius"),
			DiffuseColor = ParseColor3(root, "cDiffuseColor"),
			AlphaRef = Float(root, "cAlphaRef"),
			ShaderId = (int)Float(root, "ShaderID"),
			VertexFormat = Leaf(root, "VertexFormat") ?? "",
		};
		Report(assets);
		return assets;
	}

	/// <summary>
	/// Prints what the shipped files say, so every value the draw uses is visible rather than
	/// assumed. The config's <c>VertexFormat</c> is checked against the layout the <c>.rdm</c>
	/// descriptors actually declare, and the config's <c>MeshCenter</c>/<c>MeshExtent</c> against the
	/// mesh's own bounds.
	/// </summary>
	private static void Report(FailureMarkerAssets assets)
	{
		Console.WriteLine($"failure  {ConfigPath}");
		Console.WriteLine($"failure  mesh {assets.MeshPath}  {assets.Mesh.Vertices.Length:N0} vertices / {assets.Mesh.Indices.Length / 3:N0} triangles  format {assets.Mesh.Format}");
		Console.WriteLine($"failure  texture {assets.TexturePath}  {assets.Texture.Width}x{assets.Texture.Height}  {assets.Texture.Format}");
		Console.WriteLine($"failure  center ({assets.MeshCenter.X:0.###}, {assets.MeshCenter.Y:0.###}, {assets.MeshCenter.Z:0.###})  extent ({assets.MeshExtent.X:0.###}, {assets.MeshExtent.Y:0.###}, {assets.MeshExtent.Z:0.###})  radius {assets.MeshRadius:0.######}");
		Console.WriteLine($"failure  cDiffuseColor ({assets.DiffuseColor.X:0.###}, {assets.DiffuseColor.Y:0.###}, {assets.DiffuseColor.Z:0.###})  cAlphaRef {assets.AlphaRef:0.###}  ShaderID {assets.ShaderId}");
		Vector3 boundsCenter = (assets.Mesh.BoundsMin + assets.Mesh.BoundsMax) * 0.5f;
		Vector3 boundsHalf = (assets.Mesh.BoundsMax - assets.Mesh.BoundsMin) * 0.5f;
		Console.WriteLine($"failure  .rdm bounds center ({boundsCenter.X:0.###}, {boundsCenter.Y:0.###}, {boundsCenter.Z:0.###})  half extent ({boundsHalf.X:0.###}, {boundsHalf.Y:0.###}, {boundsHalf.Z:0.###})");
		if (!string.Equals(assets.VertexFormat, assets.Mesh.Format, StringComparison.Ordinal))
		{
			Console.WriteLine($"NOT FOUND  failure marker: config VertexFormat '{assets.VertexFormat}' does not match the .rdm descriptor layout '{assets.Mesh.Format}'");
		}
		if (Vector3.Distance(boundsCenter, assets.MeshCenter) > 1e-3f || Vector3.Distance(boundsHalf, assets.MeshExtent) > 1e-3f)
		{
			Console.WriteLine($"NOT FOUND  failure marker: config MeshCenter/MeshExtent do not match the .rdm bounds; the box is drawn from the mesh, not from the config extent");
		}
	}

	/// <summary>
	/// The config's leaf lookup. <see cref="PropNode.Parse"/> chains each leaf under the previous one
	/// (the config closes containers with a named tag, not <c>&lt;/&gt;</c>), so the search is
	/// depth-first in document order rather than a direct-child lookup.
	/// </summary>
	private static string? Leaf(PropNode node, string name)
	{
		foreach (PropNode child in node.Children)
		{
			if (string.Equals(child.Name, name, StringComparison.Ordinal))
			{
				return child.Value;
			}
			if (Leaf(child, name) is { } nested)
			{
				return nested;
			}
		}
		return null;
	}

	private static float Float(PropNode root, string name)
	{
		return float.TryParse(Leaf(root, name), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : 0f;
	}

	/// <summary>A <c>&lt;name.x/.y/.z&gt;</c> triple; zero (the neutral value) when a part is absent.</summary>
	private static Vector3 ParseVector3(PropNode root, string prefix)
	{
		return new Vector3(
			Float(root, prefix + ".x"),
			Float(root, prefix + ".y"),
			Float(root, prefix + ".z"));
	}

	/// <summary>
	/// A <c>&lt;name.r/.g/.b&gt;</c> colour. The config spells colours with <c>.r/.g/.b</c> and
	/// vectors with <c>.x/.y/.z</c> (measured on <c>failure_config.cfg</c>), so the two are read
	/// separately rather than guessed.
	/// </summary>
	private static Vector3 ParseColor3(PropNode root, string prefix)
	{
		return new Vector3(
			Float(root, prefix + ".r"),
			Float(root, prefix + ".g"),
			Float(root, prefix + ".b"));
	}
}

/// <summary>One world transform at which the failure object is drawn.</summary>
/// <param name="Position">The shipped <c>PropGrid/Instances/Position</c> of the instance whose asset failed.</param>
/// <param name="Rotation">The shipped instance quaternion.</param>
/// <param name="Scale">The shipped instance scale (negative = mirror, kept).</param>
/// <param name="Reason">The same missing-asset text the prop loader printed.</param>
public readonly record struct FailureMarker(Vector3 Position, Quaternion Rotation, Vector3 Scale, string Reason);

/// <summary>
/// The viewer's failure-highlighting debug mode.
///
/// <para>
/// <b>The gate is a viewer switch, not engine behaviour.</b> <c>engine.ini</c> carries
/// <c>"EnableFailureHighlighting": false</c> (docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md section 1) and no reader for
/// that key was located in <c>Anno1800.exe</c>, so what the engine does with it - when it draws the
/// failure object, at which transform, and which pass renders it - is UNKNOWN. Default is off,
/// matching the shipped ini value; <c>--failure-markers</c> turns it on at start-up and F4 toggles
/// it at run time.
/// </para>
/// </summary>
public static class FailureMarkers
{
	/// <summary>Default off, matching <c>engine.ini</c> <c>EnableFailureHighlighting: false</c>.</summary>
	public static bool Enabled { get; set; }

	private static bool _omissionReported;

	/// <summary>
	/// Every instance whose asset the prop loader already reported as missing:
	/// a prop descriptor or mesh that did not resolve (the model carries an empty mesh), or a
	/// <c>.prp</c> diffuse that resolved to no <c>_0.dds</c>. The transform is the instance's own
	/// shipped <c>Position</c>/<c>Rotation</c>/<c>Scale</c>.
	/// </summary>
	public static IReadOnlyList<FailureMarker> Collect(PropScene? props)
	{
		List<FailureMarker> markers = new();
		if (props == null)
		{
			return markers;
		}
		foreach (IslandPropInstance instance in props.Instances)
		{
			if (instance.FileIndex < 0 || instance.FileIndex >= props.Models.Count)
			{
				continue;
			}
			PropModel model = props.Models[instance.FileIndex];
			string? reason = null;
			if (model.Mesh.Vertices.Length == 0)
			{
				reason = model.DescriptorPath.Length == 0
					? $"{model.DeclaredPath}: descriptor NOT FOUND"
					: $"{model.DescriptorPath}: mesh NOT FOUND";
			}
			else if (model.DiffusePath == null && model.Material.DiffusePath != null)
			{
				reason = $"{model.Material.DiffusePath}: texture NOT FOUND";
			}
			if (reason == null)
			{
				continue;
			}
			Vector3 position = new(instance.Position.X, instance.Position.Y, instance.Position.Z);
			Vector3 scale = new(instance.Scale.X, instance.Scale.Y, instance.Scale.Z);
			if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z)
				|| !float.IsFinite(scale.X) || !float.IsFinite(scale.Y) || !float.IsFinite(scale.Z))
			{
				continue;
			}
			markers.Add(new FailureMarker(position, instance.Rotation, scale, reason));
		}
		return markers;
	}

	/// <summary>
	/// The one honest statement about this feature. Printed once per process, the first time the
	/// mode is active.
	/// </summary>
	public static void ReportOmission()
	{
		if (_omissionReported)
		{
			return;
		}
		_omissionReported = true;
		Console.WriteLine(
			"RenderOmission  failure markers: the shipped failure_config.cfg, failure_mesh.rdm and "
			+ "failure_texture_0.dds are used verbatim, but the engine's trigger semantics for "
			+ "EnableFailureHighlighting are UNKNOWN (no engine reader located; engine.ini ships the key "
			+ "as false), so this is a viewer-driven debug mode, not a claim about engine behaviour; the "
			+ "ShaderID 8 pass the config names is not reproduced, the viewer's own prop tail draws the box");
	}
}
