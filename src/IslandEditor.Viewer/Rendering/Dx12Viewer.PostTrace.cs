using IslandEditor.Core.Logging;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace IslandEditor.Viewer;

/// <summary>
/// Diagnostic (<c>ISLAND_POST_TRACE=1</c>): traces the post chain stage by stage. Every 120th frame it copies one 64-pixel
/// row through the screen centre of each stage - the scene colour (g_ColorInput), every shade's target, the final back
/// buffer - plus <c>cExposureBuffer[0]</c> into readback buffers, and logs their min / mean / max per channel once that
/// frame slot's fence has passed. A stage that reads all zero is where the frame turns black. Viewer tooling, not an
/// engine pass; it changes no rendering.
/// </summary>
public sealed partial class Dx12Viewer
{
	private static readonly bool PostTraceEnabled = Environment.GetEnvironmentVariable("ISLAND_POST_TRACE") == "1";

	private const int PostTracePixels = 64;

	private sealed record PostTraceEntry(string Label, ID3D12Resource Readback, Format Format, int BytesPerPixel, bool Buffer);

	private readonly List<PostTraceEntry>?[] _postTracePending = new List<PostTraceEntry>?[FrameCount];

	private long _postTraceFrame;

	/// <summary>True when this frame records trace copies.</summary>
	private bool _postTraceThisFrame;

	/// <summary>Called at the start of the post chain: prints the copies recorded the last time this frame slot ran, and decides whether this frame traces.</summary>
	private void BeginPostTrace()
	{
		// RecordFrame waited on this slot's fence before recording, so the slot's previous copies are complete.
		if (_postTracePending[_frameIndex] is { } done)
		{
			float? sceneMax = null, outputMax = null;
			foreach (PostTraceEntry entry in done)
			{
				if (PostTraceEnabled)
				{
					Console.WriteLine($"posttrace {entry.Label}: {DescribeTrace(entry)}");
				}
				if (entry.Label.StartsWith(SceneProbeLabel, StringComparison.Ordinal))
				{
					sceneMax = MaxOfTrace(entry);
				}
				else if (entry.Label.StartsWith(OutputProbeLabel, StringComparison.Ordinal))
				{
					outputMax = MaxOfTrace(entry);
				}
				entry.Readback.Dispose();
			}
			_postTracePending[_frameIndex] = null;
			CheckFrameHealth(sceneMax, outputMax);
		}
		// Health checks always run (every 240th frame: two 64-pixel row copies); the full trace only with ISLAND_POST_TRACE=1.
		_postTraceThisFrame = _postTraceFrame++ % (PostTraceEnabled ? 120 : 240) == 0;
		if (_postTraceThisFrame)
		{
			_postTracePending[_frameIndex] = [];
		}
	}

	/// <summary>Copies the centre row of <paramref name="resource"/> (currently in <paramref name="state"/>) for the trace; the state is restored.</summary>
	private void TracePostTexture(string label, ID3D12Resource resource, ResourceStates state)
	{
		if (!_postTraceThisFrame || _postTracePending[_frameIndex] is not { } list)
		{
			return;
		}
		if (!PostTraceEnabled && !label.StartsWith(SceneProbeLabel, StringComparison.Ordinal) && !label.StartsWith(OutputProbeLabel, StringComparison.Ordinal))
		{
			return;
		}
		ResourceDescription description = resource.Description;
		int bpp = BytesPerPixel(description.Format);
		if (bpp == 0 || description.SampleDescription.Count > 1)
		{
			list.Add(new PostTraceEntry($"{label} (format {description.Format}, {description.SampleDescription.Count} sample(s): not traced)", CreateTraceReadback(1), description.Format, 0, false));
			return;
		}
		int width = (int)Math.Min((ulong)PostTracePixels, description.Width);
		int x = (int)(description.Width / 2) - (width / 2);
		int y = (int)(description.Height / 2);
		uint rowPitch = (uint)(((width * bpp) + 255) / 256 * 256);
		ID3D12Resource readback = CreateTraceReadback(rowPitch);
		if (state != ResourceStates.CopySource)
		{
			_commandList.ResourceBarrierTransition(resource, state, ResourceStates.CopySource);
		}
		PlacedSubresourceFootPrint footprint = new() { Offset = 0, Footprint = new SubresourceFootPrint(description.Format, (uint)width, 1, 1, rowPitch) };
		_commandList.CopyTextureRegion(new TextureCopyLocation(readback, footprint), 0, 0, 0, new TextureCopyLocation(resource, 0), new Box(x, y, 0, x + width, y + 1, 1));
		if (state != ResourceStates.CopySource)
		{
			_commandList.ResourceBarrierTransition(resource, ResourceStates.CopySource, state);
		}
		list.Add(new PostTraceEntry($"{label} ({description.Format} {description.Width}x{description.Height}, row {y}, x {x}..{x + width - 1})", readback, description.Format, bpp, false));
	}

	/// <summary>Copies the first float of a buffer (cExposureBuffer[0]).</summary>
	private void TracePostBufferFloat(string label, ID3D12Resource? buffer)
	{
		if (!PostTraceEnabled || !_postTraceThisFrame || _postTracePending[_frameIndex] is not { } list)
		{
			return;
		}
		if (buffer == null)
		{
			list.Add(new PostTraceEntry(label + " (no buffer)", CreateTraceReadback(1), Format.Unknown, 0, true));
			return;
		}
		ID3D12Resource readback = CreateTraceReadback(sizeof(float));
		// Buffers start each frame in COMMON and promote implicitly to COPY_SOURCE.
		_commandList.CopyBufferRegion(readback, 0, buffer, 0, sizeof(float));
		list.Add(new PostTraceEntry(label, readback, Format.R32_Float, sizeof(float), true));
	}

	private const string SceneProbeLabel = "0 g_ColorInput";
	private const string OutputProbeLabel = "9 back buffer";

	/// <summary>True on a trace frame of the full ISLAND_POST_TRACE mode (probe clears, per-draw lines); false on health-only frames.</summary>
	private bool PostTraceVerbose => PostTraceEnabled && _postTraceThisFrame;

	/// <summary>
	/// Always-on GPU health (2026-12-02): today's black screens (descriptor APPEND offsets, cUpscaleFactor = 0, an
	/// uninitialised exposure buffer) left every data-layer counter at zero. These checks measure the picture itself and
	/// raise Errors the log panel counts: the scene row is all zero, or the window output is all zero while the scene is not.
	/// The cause is then found with ISLAND_POST_TRACE=1 (docs/anno1800/engine/ANNO1800-VIEWER-DEBUGGING.md).
	/// </summary>
	private static void CheckFrameHealth(float? sceneMax, float? outputMax)
	{
		if (sceneMax is { } scene)
		{
			Log.Check("gpu.scene-not-empty", scene > 0f, $"the scene colour (centre row of g_ColorInput) is all zero: nothing reached the frame before the post chain - check the opaque passes (ISLAND_POST_TRACE=1, --debug-device)");
		}
		if (outputMax is { } output && sceneMax is { } source)
		{
			Log.Check("gpu.output-not-black", output > 0f || source <= 0f, $"the window output (centre row of the back buffer) is all zero while the scene row is not (max {source:0.###}): the post chain turned the frame black - run with ISLAND_POST_TRACE=1 to see the first post step that reads 0");
		}
	}

	private static float MaxOfTrace(PostTraceEntry entry)
	{
		if (entry.BytesPerPixel == 0)
		{
			return float.NaN;
		}
		int pixels = entry.Buffer ? 1 : PostTracePixels;
		Span<byte> bytes = entry.Readback.Map<byte>(0, Math.Max(256, pixels * entry.BytesPerPixel));
		try
		{
			float max = 0f;
			Span<float> v = stackalloc float[4];
			int channels = entry.Format == Format.R11G11B10_Float ? 3 : 4;
			for (int p = 0; p < pixels; p++)
			{
				Decode(entry.Format, bytes.Slice(p * entry.BytesPerPixel, entry.BytesPerPixel), v);
				for (int c = 0; c < Math.Min(channels, 3); c++)
				{
					if (float.IsFinite(v[c]))
					{
						max = Math.Max(max, v[c]);
					}
				}
			}
			return max;
		}
		finally
		{
			entry.Readback.Unmap(0);
		}
	}

	private ID3D12Resource CreateTraceReadback(uint bytes) => _device.CreateCommittedResource(
		new HeapProperties(HeapType.Readback), HeapFlags.None, ResourceDescription.Buffer(Math.Max(bytes, 256u)), ResourceStates.CopyDest, null);

	private static int BytesPerPixel(Format format) => format switch
	{
		Format.R16G16B16A16_Float => 8,
		Format.R11G11B10_Float or Format.B8G8R8A8_UNorm or Format.R8G8B8A8_UNorm or Format.R32_Float => 4,
		_ => 0,
	};

	private static string DescribeTrace(PostTraceEntry entry)
	{
		if (entry.BytesPerPixel == 0)
		{
			return "-";
		}
		int pixels = entry.Buffer ? 1 : PostTracePixels;
		Span<byte> bytes = entry.Readback.Map<byte>(0, Math.Max(256, pixels * entry.BytesPerPixel));
		try
		{
			int channels = entry.Format == Format.R32_Float ? 1 : entry.Format == Format.R11G11B10_Float ? 3 : 4;
			float[] min = Enumerable.Repeat(float.PositiveInfinity, channels).ToArray();
			float[] max = Enumerable.Repeat(float.NegativeInfinity, channels).ToArray();
			double[] sum = new double[channels];
			int nonFinite = 0;
			Span<float> v = stackalloc float[4];
			for (int p = 0; p < pixels; p++)
			{
				Span<byte> px = bytes.Slice(p * entry.BytesPerPixel, entry.BytesPerPixel);
				Decode(entry.Format, px, v);
				for (int c = 0; c < channels; c++)
				{
					if (!float.IsFinite(v[c]))
					{
						nonFinite++;
						continue;
					}
					min[c] = Math.Min(min[c], v[c]);
					max[c] = Math.Max(max[c], v[c]);
					sum[c] += v[c];
				}
			}
			string[] names = entry.Format == Format.B8G8R8A8_UNorm ? ["b", "g", "r", "a"] : ["r", "g", "b", "a"];
			string text = string.Join("  ", Enumerable.Range(0, channels).Select(c => $"{names[c]} {min[c]:0.####}/{sum[c] / pixels:0.####}/{max[c]:0.####}"));
			return text + (nonFinite > 0 ? $"  NON-FINITE {nonFinite}" : "") + "  (min/mean/max)";
		}
		finally
		{
			entry.Readback.Unmap(0);
		}
	}

	private static void Decode(Format format, ReadOnlySpan<byte> px, Span<float> v)
	{
		switch (format)
		{
			case Format.R16G16B16A16_Float:
				for (int c = 0; c < 4; c++)
				{
					v[c] = (float)BitConverter.ToHalf(px.Slice(c * 2, 2));
				}
				break;
			case Format.R32_Float:
				v[0] = BitConverter.ToSingle(px);
				break;
			case Format.R11G11B10_Float:
			{
				uint bits = BitConverter.ToUInt32(px);
				v[0] = SmallFloat(bits & 0x7ff, 6);
				v[1] = SmallFloat((bits >> 11) & 0x7ff, 6);
				v[2] = SmallFloat((bits >> 22) & 0x3ff, 5);
				break;
			}
			default:
				for (int c = 0; c < 4; c++)
				{
					v[c] = px[c] / 255f;
				}
				break;
		}
	}

	/// <summary>An unsigned small float with a 5-bit exponent (bias 15) and <paramref name="mantissaBits"/> mantissa bits.</summary>
	private static float SmallFloat(uint bits, int mantissaBits)
	{
		uint exponent = bits >> mantissaBits;
		uint mantissa = bits & ((1u << mantissaBits) - 1);
		float m = mantissa / (float)(1 << mantissaBits);
		return exponent switch
		{
			0 => m * MathF.Pow(2, -14),
			31 => mantissa == 0 ? float.PositiveInfinity : float.NaN,
			_ => (1 + m) * MathF.Pow(2, (int)exponent - 15),
		};
	}
}
