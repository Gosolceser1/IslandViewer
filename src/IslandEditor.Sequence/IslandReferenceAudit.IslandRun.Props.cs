namespace IslandEditor.Sequence;

public static partial class IslandReferenceAudit
{
	private sealed partial class IslandRun
	{
		// --- prop descriptors --------------------------------------------------

		private void PropFiles(IslandScene scene)
		{
			foreach (string prop in scene.PropFiles)
			{
				bool resolved = ResolveDescriptor(prop, out _);
				Add("rd3d.propfile", prop, resolved);
				census.Add("rd3d.data", "PropGrid/FileNames/None", prop, resolved);
			}

			// Every file the prop descriptors name, resolved by the loader that walks them.
			foreach (string file in scene.PropResources)
			{
				string kind = KindOfPropFile(file);
				Add(kind, file, true);
				if (IsTexture(file))
				{
					ReferencedExtensions.Add(Path.GetExtension(file).ToLowerInvariant());
				}
			}
			foreach (string unresolved in scene.PropUnresolved)
			{
				Add("prop.resource", unresolved, false);
			}

			// Field census: every descriptor the PropGrid names. Embedded .rdm texture paths are not
			// censused here — they have no field name, and prop.resource already counts them.
			foreach (string prop in scene.PropFiles.Distinct(StringComparer.OrdinalIgnoreCase))
			{
				if (!ResolveDescriptor(prop, out string? descriptor) || descriptor == null)
				{
					continue;
				}
				CensusDocument(descriptor);
			}
		}

		/// <summary>The prop path rule <c>PropModels.ResolveDescriptor</c> applies: .prp, then the declared file, then .brp.</summary>
		private bool ResolveDescriptor(string declared, out string? descriptor)
		{
			descriptor = null;
			string stem = Stem(declared);
			foreach (string candidate in new[] { stem + ".prp", declared, stem + ".brp" })
			{
				if (Resolve(candidate))
				{
					descriptor = candidate;
					return true;
				}
			}
			return false;
		}

		private static string KindOfPropFile(string file)
		{
			if (file.EndsWith(".rdm", StringComparison.OrdinalIgnoreCase))
			{
				return "prop.mesh";
			}
			return IsTexture(file) ? "prop.resource" : "prop.resource";
		}

		private static bool IsTexture(string file)
		{
			string extension = Path.GetExtension(file);
			return extension.Equals(".dds", StringComparison.OrdinalIgnoreCase)
				|| extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
				|| extension.Equals(".tga", StringComparison.OrdinalIgnoreCase)
				|| extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase)
				|| extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase);
		}
	}
}
