using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using IslandEditor.Core.Data;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using SharpGen.Runtime;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using Vortice.Dxc;
using Vortice.Mathematics;
using static Vortice.Direct3D12.D3D12;

namespace IslandEditor.Viewer;

/// <summary>Text overlay, glyph atlas upload and the log panel.</summary>
public sealed partial class Dx12Viewer
{
	private void CreateTextOverlay()
	{
		_textAtlas = TextAtlas.Create();
		RootSignatureDescription1 description = new(
			RootSignatureFlags.AllowInputAssemblerInputLayout,
			[
				new RootParameter1(new RootConstants(0, 0, 4), ShaderVisibility.All),
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 0, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
			],
			[
				new StaticSamplerDescription(0, Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0f, 1, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f, 0f, ShaderVisibility.Pixel, 0),
			]);
		_textRootSignature = _device.CreateRootSignature(description);

		byte[] vs = CompileShader(DxcShaderStage.Vertex, "TextVS", TextShaderSource, "Text.hlsl");
		byte[] ps = CompileShader(DxcShaderStage.Pixel, "TextPS", TextShaderSource, "Text.hlsl");
		byte[] backgroundPs = CompileShader(DxcShaderStage.Pixel, "TextBackgroundPS", TextShaderSource, "Text.hlsl");
		InputElementDescription[] elements =
		[
			new InputElementDescription("POSITION", 0, Format.R32G32_Float, 0, 0),
			new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 8, 0),
			new InputElementDescription("COLOR", 0, Format.R32G32B32_Float, 16, 0),
		];
		GraphicsPipelineStateDescription pipeline = new()
		{
			RootSignature = _textRootSignature,
			VertexShader = vs,
			PixelShader = ps,
			BlendState = BlendDescription.AlphaBlend,
			RasterizerState = RasterizerDescription.CullNone,
			DepthStencilState = DepthStencilDescription.None,
			InputLayout = new InputLayoutDescription(elements),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = [Format.B8G8R8A8_UNorm],
			DepthStencilFormat = Format.Unknown,
			SampleDescription = new SampleDescription(1, 0),
			SampleMask = uint.MaxValue,
		};
		_textPipeline = _device.CreateGraphicsPipelineState(pipeline);
		pipeline.PixelShader = backgroundPs;
		_textBackgroundPipeline = _device.CreateGraphicsPipelineState(pipeline);

		_textSrvHeap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 1, DescriptorHeapFlags.ShaderVisible, 0));
		UploadTextAtlas(_textAtlas);
		_textVertexCapacity = 128 * 1024;
		_textVertexBuffer = CreateUploadBuffer((ulong)(_textVertexCapacity * 28));
	}

	private void UploadTextAtlas(TextAtlas atlas)
	{
		ResourceDescription description = ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)atlas.Width, (uint)atlas.Height, 1, 1);
		_textAtlasTexture = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		uint rowPitch = footprints[0].Footprint.RowPitch;
		using ID3D12Resource upload = CreateUploadBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		for (int y = 0; y < atlas.Height; y++)
		{
			atlas.Rgba.AsSpan(y * atlas.Width * 4, atlas.Width * 4).CopyTo(mapped.Slice((int)(y * rowPitch), atlas.Width * 4));
		}
		upload.Unmap(0, null);

		ID3D12CommandAllocator allocator = _allocators[0];
		allocator.Reset();
		_commandList.Reset(allocator, _terrainPipeline);
		_commandList.CopyTextureRegion(new TextureCopyLocation(_textAtlasTexture, 0), 0, 0, 0, new TextureCopyLocation(upload, footprints[0]), null);
		_commandList.ResourceBarrierTransition(_textAtlasTexture, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		_commandList.Close();
		_queue.ExecuteCommandLists([_commandList]);
		DrainValidation();
		_fenceValue++;
		_queue.Signal(_fence, _fenceValue);
		if (_fence.CompletedValue < _fenceValue)
		{
			_fence.SetEventOnCompletion(_fenceValue, _fenceEvent);
			_fenceEvent.WaitOne();
		}
		_device.CreateShaderResourceView(_textAtlasTexture, null, _textSrvHeap!.GetCPUDescriptorHandleForHeapStart());
	}

	private readonly record struct DisplayLine(string Text, Vector3 Color);

	private void DrawTextOverlay()
	{
		if (!_logVisible || _textPipeline == null || _textBackgroundPipeline == null || _textRootSignature == null || _textSrvHeap == null || _textVertexBuffer == null)
		{
			return;
		}
		if (DebugLog.Version != _logVersion || _overlayClock.Elapsed.TotalSeconds - _lastOverlayBuild >= 0.25)
		{
			_logVersion = DebugLog.Version;
			_lastOverlayBuild = _overlayClock.Elapsed.TotalSeconds;
			BuildLogOverlay();
		}
		if (_logVertexCount <= _logBackdropVertexCount)
		{
			return;
		}
		_commandList.SetGraphicsRootSignature(_textRootSignature);
		_commandList.SetDescriptorHeaps(_textSrvHeap);
		_commandList.SetGraphicsRootDescriptorTable(1, _textSrvHeap.GetGPUDescriptorHandleForHeapStart());
		_commandList.SetGraphicsRoot32BitConstants(0, new float[] { _width, _height, 0f, 0f }, 0);
		_commandList.IASetVertexBuffers(0, new VertexBufferView(_textVertexBuffer.GPUVirtualAddress, (uint)(_logVertexCount * 28), 28));
		_commandList.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
		_commandList.SetPipelineState(_textBackgroundPipeline);
		FrameStats.CountVertexDraw(_logBackdropVertexCount, 1);
		_commandList.DrawInstanced((uint)_logBackdropVertexCount, 1, 0, 0);
		_commandList.SetPipelineState(_textPipeline);
		FrameStats.CountVertexDraw(_logVertexCount - _logBackdropVertexCount, 1);
		_commandList.DrawInstanced((uint)(_logVertexCount - _logBackdropVertexCount), 1, (uint)_logBackdropVertexCount, 0);
	}

	private void BuildLogOverlay()
	{
		int lineHeight = TextAtlas.CellHeight;
		// Viewer rule: the panel is user-resizable. 0 means "content-sized" (the old 8-row shape);
		// dragging the bottom-right corner sets an explicit size and the row count follows it.
		int rowCapacity = _logPanelHeight > 0f ? Math.Max(2, (int)((_logPanelHeight - 24f) / lineHeight)) : 8;
		int groupedCapacity = _logPanelHeight > 0f ? rowCapacity : 12;
		if (_textAtlas == null || _textVertexBuffer == null)
		{
			return;
		}
		IReadOnlyList<LogEntry> entries = DebugLog.Snapshot();
		List<LogEntry> failures = Collapse(entries);
		int notices = 0;
		int warnings = 0;
		int errors = 0;
		int omissions = 0;
		int notFound = 0;
		foreach (LogEntry entry in entries)
		{
			if (entry.Level == LogLevel.Error)
			{
				errors++;
			}
			else if (entry.Level == LogLevel.Warning)
			{
				warnings++;
			}
			else
			{
				notices++;
			}
			if (entry.Kind == LogKind.Omission)
			{
				omissions++;
			}
			else if (entry.Kind == LogKind.NotFound)
			{
				notFound++;
			}
		}

		string title = $"ISLAND VIEWER - ENGINE LOG   session {DebugLog.SessionId}";
		if (DebugLog.Paused)
		{
			title += "   [PAUSED]";
		}
		string filter = DebugLog.ModuleFilter is LogModule filterModule ? DebugLog.ModuleName(filterModule) : "all";
		string follow = _logFollow ? "follow" : "held";
		List<DisplayLine> lines = new()
		{
			new DisplayLine(title, new Vector3(0.85f, 0.92f, 1.00f)),
			new DisplayLine($"fps {_fps,6:0.0}   frame {_frameMs,6:0.0} ms   draw {_overlayDrawnProps:N0}/{(_propScene?.Instances.Count ?? 0):N0} instance(s)   culled {_overlayCulledByDistance:N0} dist / {_overlayCulledByScreenSize:N0} size   resident {_residentBytes / 1048576.0:0.0}/80.0 MiB", new Vector3(0.62f, 0.85f, 0.95f)),
			new DisplayLine($"camera dist {_camera.Distance,7:0.0}   yaw {_camera.Yaw * 57.29578f,6:0.0} deg   pitch {_camera.Pitch * 57.29578f,6:0.0} deg   log {follow}", new Vector3(0.62f, 0.85f, 0.95f)),
			new DisplayLine($"[   NOTICE] {notices}   [  WARNING] {warnings}   [    ERROR] {errors}   omissions {omissions}   not found {notFound}", new Vector3(0.70f, 0.70f, 0.70f)),
			new DisplayLine(DebugLog.LogFilePath is { Length: > 0 } path ? $"file: {Path.GetFileName(path)}" : "file: sink unavailable", new Vector3(0.50f, 0.58f, 0.68f)),
			new DisplayLine($"F1 hide   F2 all/failures   F3 module ({filter})   F5 {(_logGrouped ? "lines" : "grouped")}   PgUp/PgDn   Space pause   C clear   F11 fullscreen   drag the panel corner to resize", new Vector3(0.45f, 0.55f, 0.65f)),
		};
		if (_logGrouped)
		{
			IReadOnlyList<(string Text, bool Attention)> rows = Log.GroupedRows();
			lines.Add(new DisplayLine(rows.Count == 0 ? "no warnings recorded" : "grouped by subsystem  (! = needs attention; the rest are known omissions)", new Vector3(0.65f, 0.65f, 0.65f)));
			int groupedMax = groupedCapacity;
			int first = Math.Clamp(_logScroll, 0, Math.Max(0, rows.Count - groupedMax));
			for (int i = first; i < rows.Count && i < first + groupedMax; i++)
			{
				lines.Add(new DisplayLine(Shorten(rows[i].Text, 100), rows[i].Attention ? new Vector3(1.00f, 0.45f, 0.40f) : new Vector3(1.00f, 0.78f, 0.30f)));
			}
			if (rows.Count > groupedMax)
			{
				lines.Add(new DisplayLine($"rows {first + 1}-{Math.Min(rows.Count, first + groupedMax)} of {rows.Count}   PgUp/PgDn to scroll", new Vector3(0.65f, 0.65f, 0.65f)));
			}
		}
		else
		{

		IEnumerable<LogEntry> source = _logShowAll ? entries : failures;
		if (DebugLog.ModuleFilter is LogModule wanted)
		{
			source = source.Where(entry => entry.Module == wanted);
		}
		List<LogEntry> visible = source.ToList();
		if (visible.Count == 0)
		{
			lines.Add(new DisplayLine("no engine failures recorded", new Vector3(0.45f, 0.90f, 0.50f)));
		}
		else
		{
			int max = rowCapacity;
			// Following the tail is the default: a debug log that stays pinned to line 1 is useless.
			// PgUp holds it, PgDn past the end resumes following.
			int start = _logFollow
				? Math.Max(0, visible.Count - max)
				: Math.Clamp(_logScroll, 0, Math.Max(0, visible.Count - max));
			for (int i = start; i < visible.Count && i < start + max; i++)
			{
				LogEntry entry = visible[i];
				Vector3 color = entry.Kind switch
				{
					LogKind.Error => new Vector3(1.00f, 0.35f, 0.30f),
					LogKind.NotFound => new Vector3(1.00f, 0.45f, 0.40f),
					LogKind.Omission => new Vector3(1.00f, 0.78f, 0.30f),
					LogKind.Ok => new Vector3(0.45f, 0.90f, 0.50f),
					_ => new Vector3(0.80f, 0.82f, 0.85f),
				};
				lines.Add(new DisplayLine(Shorten(entry.Format(), 100), color));
			}
			int shown = Math.Min(max, visible.Count - start);
			if (visible.Count > max)
			{
				lines.Add(new DisplayLine(
					$"lines {start + 1}-{start + shown} of {visible.Count}   PgUp/PgDn to scroll",
					new Vector3(0.65f, 0.65f, 0.65f)));
			}
		}
		}

		int maxColumns = 0;
		foreach (DisplayLine line in lines)
		{
			maxColumns = Math.Max(maxColumns, line.Text.Length);
		}
		int autoWidth = Math.Min(maxColumns * TextAtlas.CellWidth + 20, Math.Min(Math.Max(64, _width - 16), 102 * TextAtlas.CellWidth + 20));
		int panelWidth = _logPanelWidth > 0f
			? (int)Math.Clamp(_logPanelWidth, 200f, Math.Max(200f, _width - 16f))
			: autoWidth;
		int fitColumns = Math.Max(4, (panelWidth - 20) / TextAtlas.CellWidth);
		int panelHeight = _logPanelHeight > 0f
			? (int)Math.Clamp(_logPanelHeight, 4 * lineHeight + 24f, Math.Max(4 * lineHeight + 24f, _height - 16f))
			: lines.Count * lineHeight + 24;
		if (!_panelLogged)
		{
			_panelLogged = true;
			DebugLog.Engine(
				LogModule.Rd3d,
				"CRenderInterface::DrawTextOverlay",
				LogLevel.Debug,
				$"panel lines {lines.Count}  width {panelWidth}  height {panelHeight}  cell {TextAtlas.CellWidth}x{TextAtlas.CellHeight}  fit {fitColumns}  screen {_width}x{_height}");
		}
		float left = 8f;
		float top = 12f;
		_logPanelLeft = left;
		_logPanelTop = top;
		_logPanelRight = left + panelWidth;
		_logPanelBottom = top + panelHeight;

		List<TextVertex> backdrop = new();
		AddQuad(backdrop, left, top, left + panelWidth, top + panelHeight, 0f, 0f, 0f, 0f, Vector3.Zero);

		List<TextVertex> glyphs = new();
		for (int i = 0; i < lines.Count; i++)
		{
			DisplayLine line = lines[i];
			float y = top + 12f + i * lineHeight;
			AddQuad(backdrop, left + 4f, y - 2f, left + panelWidth - 4f, y + lineHeight - 4f, 0f, 0f, 0f, 0f, Vector3.Zero);
			int column = 0;
			foreach (char c in line.Text)
			{
				if (column >= fitColumns)
				{
					break;
				}
				if (c < TextAtlas.FirstChar || c > TextAtlas.LastChar)
				{
					column++;
					continue;
				}
				int index = c - TextAtlas.FirstChar;
				int cellX = index % TextAtlas.Columns;
				int cellY = index / TextAtlas.Columns;
				float u0 = (float)cellX * TextAtlas.CellWidth / _textAtlas.Width;
				float v0 = (float)cellY * TextAtlas.CellHeight / _textAtlas.Height;
				float u1 = u0 + (float)TextAtlas.CellWidth / _textAtlas.Width;
				float v1 = v0 + (float)TextAtlas.CellHeight / _textAtlas.Height;
				float x = left + 10f + column * TextAtlas.CellWidth;
				AddQuad(glyphs, x, y, x + TextAtlas.CellWidth, y + TextAtlas.CellHeight, u0, v0, u1, v1, line.Color);
				column++;
			}
		}

		int backdropCount = backdrop.Count;
		List<TextVertex> vertices = new(backdropCount + glyphs.Count);
		vertices.AddRange(backdrop);
		vertices.AddRange(glyphs);

		if (vertices.Count > _textVertexCapacity)
		{
			_logVertexCount = 0;
			return;
		}
		Span<TextVertex> mapped = _textVertexBuffer.Map<TextVertex>(0, vertices.Count);
		vertices.ToArray().AsSpan().CopyTo(mapped);
		_textVertexBuffer.Unmap(0, null);
		_logBackdropVertexCount = backdropCount;
		_logVertexCount = vertices.Count;
	}

	private static void AddQuad(List<TextVertex> vertices, float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, Vector3 color)
	{
		vertices.Add(new TextVertex { Position = new Vector2(x0, y0), Uv = new Vector2(u0, v0), Color = color });
		vertices.Add(new TextVertex { Position = new Vector2(x1, y0), Uv = new Vector2(u1, v0), Color = color });
		vertices.Add(new TextVertex { Position = new Vector2(x1, y1), Uv = new Vector2(u1, v1), Color = color });
		vertices.Add(new TextVertex { Position = new Vector2(x0, y0), Uv = new Vector2(u0, v0), Color = color });
		vertices.Add(new TextVertex { Position = new Vector2(x1, y1), Uv = new Vector2(u1, v1), Color = color });
		vertices.Add(new TextVertex { Position = new Vector2(x0, y1), Uv = new Vector2(u0, v1), Color = color });
	}

	private static string Shorten(string text, int max)
	{
		return text.Length <= max ? text : text[..(max - 1)] + "~";
	}

	private static List<LogEntry> Collapse(IReadOnlyList<LogEntry> entries)
	{
		List<LogEntry> result = new();
		Dictionary<string, (List<int> Ids, LogEntry First)> materialGroups = new();
		foreach (LogEntry entry in entries)
		{
			if (entry.Kind is not (LogKind.Error or LogKind.Omission or LogKind.NotFound))
			{
				continue;
			}
			if (TryMaterialNotFound(entry.Text, out int id, out string suffix))
			{
				if (!materialGroups.TryGetValue(suffix, out (List<int> Ids, LogEntry First) group))
				{
					group = (new List<int>(), entry);
					materialGroups[suffix] = group;
				}
				group.Ids.Add(id);
				continue;
			}
			result.Add(entry);
		}
		foreach (KeyValuePair<string, (List<int> Ids, LogEntry First)> pair in materialGroups)
		{
			pair.Value.Ids.Sort();
			// A summary of real lines must keep the original timestamp, thread and class; stamping it
			// with DateTime.Now made it look like a brand new error on every overlay rebuild.
			LogEntry first = pair.Value.First;
			result.Add(new LogEntry(
				first.Time,
				first.ThreadId,
				LogLevel.Error,
				LogKind.NotFound,
				first.Module,
				first.Source,
				$"NOT FOUND  material {string.Join(",", pair.Value.Ids)}: {pair.Key}"));
		}
		return result;
	}

	private static bool TryMaterialNotFound(string text, out int id, out string suffix)
	{
		id = 0;
		suffix = "";
		const string prefix = "NOT FOUND  material ";
		if (!text.StartsWith(prefix, StringComparison.Ordinal))
		{
			return false;
		}
		int colon = text.IndexOf(": ", prefix.Length, StringComparison.Ordinal);
		if (colon < 0 || !int.TryParse(text[prefix.Length..colon], out id))
		{
			return false;
		}
		suffix = text[(colon + 2)..];
		return true;
	}
}
