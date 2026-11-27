using System;
using System.Buffers.Binary;
using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Water;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// <see cref="WaterfallTextures"/> against a shipped waterfall document. The layout and every encoding
/// are pinned to <c>docs\anno1800\water\docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS)</c> §3.1-3.7 (read out of the exe), so a
/// regression shows up as a wrong texel rather than as a plausible-looking effect.
/// </summary>
public class WaterfallTexturesTests
{
	private static (GameFileDatabase Database, RdaFileSystemReader Reader, ArchiveGameDataSource Source) Open()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno1800);
		Assert.True(folder != null && GameInstall.TryDetect(folder, out GameInstall? install, out _),
			"this test reads a shipped waterfall document; set ANNO1800_DIR to an Anno 1800 install");
		string archive = GameInstall.Detect(folder!).ArchiveFolder!;
		GameFileDatabase database = GameFileDatabase.Open(archive);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		RdaFileSystemReader reader = index.OpenReader();
		return (database, reader, new ArchiveGameDataSource(index, reader));
	}

	[Fact]
	public void TheTextureSetHasTheDocumentsFrameAndParticleCounts()
	{
		(GameFileDatabase database, RdaFileSystemReader reader, ArchiveGameDataSource source) = Open();
		using (database)
		using (reader)
		{
			WaterfallParticleSystem system = WaterfallParticleSystem.Read(
				source, "data/graphics/effects/particles/water/waterfall_falling_white_new.rdp");
			WaterfallTextures textures = WaterfallTextures.Build(system);

			// Column = frame, row = particle (ENGINE-WATERFALLS §3.1).
			Assert.Equal(system.FrameCount, textures.FrameCount);
			Assert.Equal(system.ParticleCount, textures.ParticleCount);
			Assert.Equal(system.FrameCount * system.ParticleCount * WaterfallTextures.PositionBytesPerTexel, textures.Position.Length);
			Assert.Equal(system.FrameCount * system.ParticleCount * WaterfallTextures.ColourBytesPerTexel, textures.Rotation.Length);
			Assert.Equal(system.FrameCount * system.ParticleCount * WaterfallTextures.ColourBytesPerTexel, textures.Scale.Length);
			Assert.Equal(system.FrameCount * system.ParticleCount * WaterfallTextures.ColourBytesPerTexel, textures.Colour.Length);
			Assert.Equal(system.ParticleCount * WaterfallTextures.ColourBytesPerTexel, textures.Born.Length);
		}
	}

	[Fact]
	public void EveryLiveTexelDecodesBackToItsTrackSample()
	{
		(GameFileDatabase database, RdaFileSystemReader reader, ArchiveGameDataSource source) = Open();
		using (database)
		using (reader)
		{
			WaterfallParticleSystem system = WaterfallParticleSystem.Read(
				source, "data/graphics/effects/particles/water/waterfall_falling_white_new.rdp");
			WaterfallTextures textures = WaterfallTextures.Build(system);

			int frames = textures.FrameCount;
			for (int i = 0; i < Math.Min(8, textures.ParticleCount); i++)
			{
				WaterfallParticle particle = system.Particles[i];
				for (int c = 0; c < frames; c++)
				{
					int k = (((c - particle.StartFrame) % frames) + frames) % frames;
					bool inLife = particle.StartFrame <= particle.EndFrame
						? c >= particle.StartFrame && c <= particle.EndFrame
						: c >= particle.StartFrame || c <= particle.EndFrame;
					int at = ((i * frames) + c) * WaterfallTextures.ColourBytesPerTexel;
					if (!inLife || k >= particle.Positions.Count)
					{
						// Outside the life the builder writes the neutral centre position and zero scale/colour.
						Assert.Equal(0, textures.Scale[at]);
						Assert.Equal(0, textures.Colour[at + 3]);
						continue;
					}
					int positionAt = ((i * frames) + c) * WaterfallTextures.PositionBytesPerTexel;
					// The shader's decode is `texel * 2 - 1` then `Center + value * Extent`, so the texel
					// must re-encode the stored sample to the float half's precision.
					float x = HalfToFloat(textures.Position, positionAt + 0) * 2f - 1f;
					float expected = (particle.Positions[k].X - system.Center.X) / MathF.Abs(system.Extent.X);
					Assert.InRange(MathF.Abs(x - expected), 0f, 1f / 2048f + 1e-4f);
					Assert.Equal((byte)Math.Clamp(particle.Material, 0, 255), textures.Scale[at + 3]);
				}
			}
		}
	}

	[Fact]
	public void AColorlessTexelIsZeroAndTheBornRowCarriesTheSpawnPhase()
	{
		(GameFileDatabase database, RdaFileSystemReader reader, ArchiveGameDataSource source) = Open();
		using (database)
		using (reader)
		{
			WaterfallParticleSystem system = WaterfallParticleSystem.Read(
				source, "data/graphics/effects/particles/water/waterfall_falling_white_new.rdp");
			WaterfallTextures textures = WaterfallTextures.Build(system);

			// Find a texel outside its particle's life: colour and scale are zeroed there (§3.1).
			int frames = textures.FrameCount;
			bool found = false;
			for (int i = 0; i < textures.ParticleCount && !found; i++)
			{
				WaterfallParticle particle = system.Particles[i];
				for (int c = 0; c < frames && !found; c++)
				{
					bool inLife = particle.StartFrame <= particle.EndFrame
						? c >= particle.StartFrame && c <= particle.EndFrame
						: c >= particle.StartFrame || c <= particle.EndFrame;
					if (inLife)
					{
						continue;
					}
					int at = ((i * frames) + c) * WaterfallTextures.ColourBytesPerTexel;
					Assert.Equal(0, textures.Colour[at]);
					Assert.Equal(0, textures.Colour[at + 1]);
					Assert.Equal(0, textures.Colour[at + 2]);
					Assert.Equal(0, textures.Colour[at + 3]);
					Assert.Equal(0, textures.Scale[at]);
					found = true;
				}
			}
			Assert.True(found, "the document has no texel outside a particle's life");

			// born = (start frame, stagger j/N of the particles born on this frame, lifetime, 1):
			// FUN_141ede840 takes the red lane from the first byte of the 6-byte particle record,
			// which is P_Starts, and functions_particle.fxh:293 reads it as "born".
			WaterfallParticle first = system.Particles[0];
			Assert.Equal((byte)Math.Clamp(first.StartFrame, 0, 255), textures.Born[0]);
			Assert.Equal((byte)Math.Clamp(first.LifetimeFrames, 0, 255), textures.Born[2]);
			Assert.Equal(255, textures.Born[3]);
			// Particle 0 is the first of its start frame, so its stagger is 0/N = 0.
			Assert.Equal(0, textures.Born[1]);
		}
	}

	[Fact]
	public void ZeroRotationBytesAreTheIdentityQuaternion()
	{
		// h = byte * pi / 255; three zero bytes compose to the identity, stored as (0.5,0.5,0.5,1).
		Quaternion identity = WaterfallTextures.DecodeRotation(0, 0, 0);
		Assert.Equal(0f, identity.X, 5);
		Assert.Equal(0f, identity.Y, 5);
		Assert.Equal(0f, identity.Z, 5);
		Assert.Equal(1f, identity.W, 5);

		// A full byte on X is one whole turn about X: q = (sin(-pi), 0, 0, cos(-pi)) = (0,0,0,-1).
		Quaternion full = WaterfallTextures.DecodeRotation(255, 0, 0);
		Assert.Equal(0f, full.X, 3);
		Assert.Equal(-1f, full.W, 3);
	}

	private static float HalfToFloat(byte[] buffer, int offset)
	{
		ushort bits = BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(offset, 2));
		return (float)BitConverter.UInt16BitsToHalf(bits);
	}
}
