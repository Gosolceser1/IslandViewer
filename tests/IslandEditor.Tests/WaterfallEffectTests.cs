using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// <see cref="WaterfallEffect"/> against the documents that ship. The numbers asserted here were
/// read out of the bytes first (<c>docs/anno1800/water/ANNO1800-WATER.md (old WATERFALL-EFFECT-DATA)</c> carries the
/// offset table), so a regression in the decoder shows up as a wrong value rather than as a
/// plausible-looking effect. Skips are not silent: a machine without the install fails, because a
/// passing test that read nothing would say the format is decoded when it is not.
/// </summary>
public class WaterfallEffectTests
{
	private static (GameFileDatabase Database, RdaFileSystem Index, RdaFileSystemReader Reader, ArchiveGameDataSource Source) Open()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno1800);
		Assert.True(folder != null && GameInstall.TryDetect(folder, out GameInstall? install, out _),
			"this test reads the shipped waterfall documents; set ANNO1800_DIR to an Anno 1800 install " +
			"(a skip would report a pass without having checked the data)");
		string archive = GameInstall.Detect(folder!).ArchiveFolder!;
		GameFileDatabase database = GameFileDatabase.Open(archive);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		RdaFileSystemReader reader = index.OpenReader();
		return (database, index, reader, new ArchiveGameDataSource(index, reader));
	}

	[Fact]
	public void ShippedParticleDocumentDecodesItsStreams()
	{
		(GameFileDatabase database, RdaFileSystem _, RdaFileSystemReader reader, ArchiveGameDataSource source) = Open();
		using (database)
		using (reader)
		{
			WaterfallParticleSystem system = WaterfallParticleSystem.Read(
				source, "data/graphics/effects/particles/water/waterfall_falling_white_new.rdp");

			// Header, read as text: waterfall_falling_white_new.rdp:0x0000..0x0129.
			Assert.Equal(66, system.FrameCount);
			Assert.Equal(33.333336f, system.FrameTime);
			Assert.Equal(56, system.ParticleCount);
			Assert.Equal(3344, system.TotalTickCount);
			Assert.Equal(0.2304f, system.MaxScale);
			Assert.True(system.Looped);
			Assert.False(system.SelfOcclusion);
			Assert.Equal("data/graphics/effects/particles/maps/static_atlas/effects_particle_atlas_01.psd", system.TexturePath);
			Assert.Equal(4, system.Materials.Count);
			Assert.Empty(system.UnreadFields);

			// Center/Extents at 0x00ac/0x00eb: the box the stored positions are normalised to.
			Assert.Equal(new Vector3(0.650626f, -3.730574f, -0.008494f), system.Center);
			Assert.Equal(new Vector3(1.313403f, 3.86517f, 0.501239f), system.Extent);

			// Four T_ streams, one sample per tick each (P_Starts/P_Ends/P_Materials at
			// 0x059e/0x0628/0x06b0, the tracks at 0x071e/0x559b/0x7ce8/0xa432).
			Assert.Equal(56, system.Particles.Count);
			Assert.Equal(3344, system.Particles.Sum(particle => particle.LifetimeFrames));
			Assert.Equal(0, system.OcclusionSamples);

			WaterfallParticle first = system.Particles[0];
			Assert.Equal(65, first.StartFrame);
			Assert.Equal(56, first.EndFrame);
			Assert.Equal(58, first.LifetimeFrames);
			Assert.Equal(WaterfallParticleSystem.Lifetime(65, 56, 66), first.LifetimeFrames);
			Assert.Equal(0, first.Material);
			Assert.Equal(58, first.Positions.Count);
			Assert.Equal(58 * 3, first.Rotations.Count);
			Assert.Equal(58, first.Colors.Count);

			// T_Positions[0] is the int16 triple (-32766, 32496, 10975); Center + raw/32767 × Extent is
			// the spawn point at the top of the fall, which is exactly what the box in the .cfg contains.
			AssertClose(new Vector3(-0.6627369f, 0.1028796f, 0.1593838f), first.SpawnPosition, 1e-3f);
			Assert.Equal(-3.730574f + 32496 / 32767f * 3.86517f, first.SpawnPosition.Y);
			Assert.True(first.SpawnPosition.Y > system.Center.Y + system.Extent.Y * 0.75f, "the first sample must sit in the top quarter of the box the .cfg declares");

			// T_Colors RGB is constant per particle (205,205,205); the alpha is the fade and starts at 0.
			Assert.Equal(0f, first.Colors[0].W);
			Assert.Equal(205 / 255f, first.Colors[0].X);
			Assert.All(first.Colors, color => Assert.Equal(205 / 255f, color.X));

			// T_Scales starts at 0 and ramps up: the sprite grows over its life (byte ramp 0 → 213 → 255).
			Assert.Equal(Vector3.Zero, first.Scales[0]);
			Assert.True(first.Scales[^1].X > first.Scales[14].X, "the scale stream ramps up over the lifetime");

			// T_Rotations is kept verbatim: its first triple is (0, 64, 0); the encoding is UNKNOWN.
			Assert.Equal(((byte)0, (byte)64, (byte)0), first.Rotation(0));
		}
	}

	[Fact]
	public void ShippedConfigResolvesEveryParticleDocument()
	{
		(GameFileDatabase database, RdaFileSystem _, RdaFileSystemReader reader, ArchiveGameDataSource source) = Open();
		using (database)
		using (reader)
		{
			WaterfallEffect effect = WaterfallEffect.Read(source, "data/graphics/effects/water/waterfall_01.cfg");
			Assert.Equal(5, effect.Emitters.Count);
			Assert.Equal(new Vector3(0.563978f, 2.46506f, -0.029898f), effect.Center);
			Assert.Equal(new Vector3(1.562978f, 6.028492f, 1.693699f), effect.Extent);
			Assert.Equal(6.454009f, effect.Radius);
			Assert.All(effect.Emitters, emitter => Assert.NotNull(emitter.Particle));
			Assert.All(effect.Emitters, emitter => Assert.EndsWith(".rdp", emitter.ParticlePath, StringComparison.OrdinalIgnoreCase));
			Assert.Equal(3, effect.ParticlePaths.Count());
			Assert.Contains("data/graphics/effects/particles/water/waterfall_falling_white_new.rdp", effect.ParticlePaths);
			Assert.Contains("data/graphics/effects/particles/water/waterfall/waterfall_falling_white_bottom.rdp", effect.ParticlePaths);

			// Per-emitter parameters, in document order: TimeScale 3.4 on the stream, 1.0 on the sheets.
			Assert.Equal(3.4f, effect.Emitters[0].TimeScale);
			Assert.Equal(1f, effect.Emitters[1].TimeScale);
			Assert.Equal(3.4f, effect.Emitters[4].TimeScale);
			Assert.Equal(1f, effect.Emitters[0].Alpha);
			Assert.Equal(0f, effect.Emitters[1].Alpha);
			Assert.Equal(0.58f, effect.Emitters[2].Alpha);
			Assert.Equal(new Vector3(3f, 3f, 3f), effect.Emitters[0].Color);
			Assert.Equal(new Vector3(1.15f, 1.15f, 1.15f), effect.Emitters[1].Color);
			Assert.Equal(new Vector3(0.733333f, 0.745098f, 0.768628f), effect.Emitters[4].Color);
			Assert.True(effect.Emitters[0].IsEmitterBound);
			Assert.True(effect.Emitters[0].ReceiveShadows);
			Assert.True(effect.Emitters[0].SoftParticles);
			Assert.False(effect.Emitters[0].AdaptTerrainHeight);
			Assert.Equal(4.195239f, effect.Emitters[0].Offset?.Y);
		}
	}

	/// <summary>
	/// The whole shipped waterfall population: every <c>.rdp</c> whose name carries <c>waterfall</c>
	/// must decode, and the invariants the reader checks (stream length = count × stride, lifetimes
	/// summing to <c>TotalTickCount</c>, positions inside the declared box) must hold for all of them
	/// — not for one sample.
	/// </summary>
	[Fact]
	public void EveryShippedWaterfallParticleDocumentDecodes()
	{
		(GameFileDatabase database, RdaFileSystem _, RdaFileSystemReader reader, ArchiveGameDataSource source) = Open();
		using (database)
		using (reader)
		{
			List<string> paths = source.Paths
				.Where(path => path.EndsWith(".rdp", StringComparison.OrdinalIgnoreCase))
				.Where(path => path.Contains("waterfall", StringComparison.OrdinalIgnoreCase))
				.Order(StringComparer.OrdinalIgnoreCase)
				.ToList();
			Assert.Equal(20, paths.Count);

			int totalTicks = 0;
			int withOcclusion = 0;
			foreach (string path in paths)
			{
				WaterfallParticleSystem system = WaterfallParticleSystem.Read(source, path);
				Assert.Equal(system.TotalTickCount, system.Particles.Sum(particle => particle.LifetimeFrames));
				Assert.Equal(system.ParticleCount, system.Particles.Count);
				Assert.All(system.Particles, particle =>
				{
					Assert.InRange(particle.Material, 0, system.Materials.Count - 1);
					Assert.InRange(particle.StartFrame, 0, system.FrameCount - 1);
					Assert.InRange(particle.EndFrame, 0, system.FrameCount - 1);
					Assert.All(particle.Positions, position =>
					{
						Vector3 normalised = (position - system.Center) / system.Extent;
						Assert.InRange(normalised.X, -1.0001f, 1.0001f);
						Assert.InRange(normalised.Y, -1.0001f, 1.0001f);
						Assert.InRange(normalised.Z, -1.0001f, 1.0001f);
					});
				});
				totalTicks += system.TotalTickCount;
				if (system.OcclusionSamples > 0)
				{
					withOcclusion++;
					Assert.Equal(system.TotalTickCount, system.OcclusionSamples);
				}
			}
			Assert.Equal(179_348, totalTicks);
			// Self-occlusion data is optional: exactly one shipped document carries the stream.
			Assert.Equal(1, withOcclusion);
		}
	}

	[Fact]
	public void EveryWaterfallNamedConfigDecodes()
	{
		(GameFileDatabase database, RdaFileSystem _, RdaFileSystemReader reader, ArchiveGameDataSource source) = Open();
		using (database)
		using (reader)
		{
			List<string> configs = source.Paths
				.Where(path => path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
				.Where(path => Path.GetFileName(path).Contains("waterfall", StringComparison.OrdinalIgnoreCase))
				.Order(StringComparer.OrdinalIgnoreCase)
				.ToList();
			Assert.Equal(6, configs.Count);

			HashSet<string> referenced = new(StringComparer.OrdinalIgnoreCase);
			int emitters = 0;
			foreach (string config in configs)
			{
				WaterfallEffect effect = WaterfallEffect.Read(source, config);
				Assert.NotEmpty(effect.Emitters);
				foreach (WaterfallEmitter emitter in effect.Emitters)
				{
					// A shipped PARTICLE entry must resolve; a missing document is a failure, not an empty effect.
					Assert.NotNull(emitter.Particle);
					Assert.NotNull(emitter.ParticlePath);
					referenced.Add(emitter.ParticlePath!);
					// particle.fx:215-218: UseDepthBias selects a world-space bias of 1 unit (18 with
					// UseVeryHighDepthBias). All 19 shipped emitters declare it and all declare 0, so
					// the read value is asserted rather than left unchecked; the high-bias key is
					// absent from every shipped waterfall document.
					Assert.False(emitter.UseDepthBias);
					Assert.Null(emitter.UseVeryHighDepthBias);
					emitters++;
				}
			}
			Assert.Equal(19, emitters);
			Assert.Equal(9, referenced.Count);
			Assert.All(referenced, path => Assert.Contains("waterfall", path, StringComparison.OrdinalIgnoreCase));
		}
	}

	[Fact]
	public void AStreamWhoseLengthDisagreesWithItsCountIsRejected()
	{
		// One particle, two frames: P_Starts/P_Ends/P_Materials and the four tracks, then a
		// T_Scales that is one byte short for the declared tick count.
		byte[] document = Document(
			("FrameCount", "2"),
			("FrameTime", "10"),
			("Looped", "1"),
			("ParticleCount", "1"),
			("SelfOcclusion", "0"),
			("Lighting", "1"),
			("DoSort", "0"),
			("Invincible", "0"),
			("MaxScale", "1"),
			("Center", "<x>0</><y>0</><z>0</>"),
			("Extents", "<x>1</><y>1</><z>1</>"),
			("Materials", "<Material><ViewAligned>0</></>"),
			("P_Starts", Payload(2, 0)),
			("P_Ends", Payload(2, 1)),
			("P_Materials", Payload(1)),
			("TotalTickCount", "2"),
			("T_Positions", Payload(12)),
			("T_Rotations", Payload(6)),
			("T_Scales", Payload(5)),
			("T_Colors", Payload(8)));

		WaterfallFormatException error = Assert.Throws<WaterfallFormatException>(
			() => WaterfallParticleSystem.Parse(document, "synthetic.rdp"));
		Assert.True(error.Message.Contains("T_Scales", StringComparison.Ordinal), error.Message);
		Assert.True(error.Message.Contains("5 bytes", StringComparison.Ordinal), error.Message);
	}

	[Fact]
	public void ALifetimeThatDoesNotAddUpToTheTickCountIsRejected()
	{
		// Two particles alive 2 frames each = 4 ticks, but TotalTickCount claims 3.
		byte[] document = Document(
			("FrameCount", "4"),
			("FrameTime", "10"),
			("Looped", "1"),
			("ParticleCount", "2"),
			("SelfOcclusion", "0"),
			("Lighting", "1"),
			("DoSort", "0"),
			("Invincible", "0"),
			("MaxScale", "1"),
			("Center", "<x>0</><y>0</><z>0</>"),
			("Extents", "<x>1</><y>1</><z>1</>"),
			("Materials", "<Material><ViewAligned>0</></>"),
			("P_Starts", Payload(4, 0, 1)),
			("P_Ends", Payload(4, 1, 2)),
			("P_Materials", Payload(2)),
			("TotalTickCount", "3"),
			("T_Positions", Payload(18)),
			("T_Rotations", Payload(9)),
			("T_Scales", Payload(9)),
			("T_Colors", Payload(12)));

		WaterfallFormatException error = Assert.Throws<WaterfallFormatException>(
			() => WaterfallParticleSystem.Parse(document, "synthetic.rdp"));
		Assert.True(error.Message.Contains("lifetimes add up to 4", StringComparison.Ordinal), error.Message);
		Assert.True(error.Message.Contains("TotalTickCount is 3", StringComparison.Ordinal), error.Message);
	}

	private static void AssertClose(Vector3 expected, Vector3 actual, float tolerance)
	{
		Assert.InRange(MathF.Abs(expected.X - actual.X), 0, tolerance);
		Assert.InRange(MathF.Abs(expected.Y - actual.Y), 0, tolerance);
		Assert.InRange(MathF.Abs(expected.Z - actual.Z), 0, tolerance);
	}

	/// <summary>A little-endian <c>CDATA[</c> payload of <paramref name="count"/> zero bytes.</summary>
	private static string Payload(int count, params ushort[] values)
	{
		byte[] bytes = new byte[count];
		for (int i = 0; i < values.Length; i++)
		{
			BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2, 2), values[i]);
		}
		StringBuilder builder = new("CDATA[");
		builder.Append((char)bytes.Length);
		builder.Append((char)(bytes.Length >> 8));
		builder.Append((char)(bytes.Length >> 16));
		builder.Append((char)(bytes.Length >> 24));
		foreach (byte value in bytes)
		{
			builder.Append((char)value);
		}
		builder.Append(']');
		return builder.ToString();
	}

	private static byte[] Document(params (string Name, string Content)[] fields)
	{
		StringBuilder text = new();
		foreach ((string name, string content) in fields)
		{
			text.Append('<').Append(name).Append('>').Append(content).Append("</>\r\n");
		}
		// The payload strings above are built per UTF-16 character; the document is ASCII plus the
		// raw bytes, so every character is encoded as one byte (Latin-1), not as UTF-8.
		return Encoding.Latin1.GetBytes(text.ToString());
	}
}
