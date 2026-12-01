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

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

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

		_textSrvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 1, DescriptorHeapFlags.ShaderVisible);
		UploadTextAtlas(_textAtlas);
		// Viewer rule: room for a full-screen 4K panel (about 320 x 100 glyphs, 6 vertices each).
		_textVertexCapacity = 512 * 1024;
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
		_gpuFence.Wait(_gpuFence.Signal(_queue));
		_device.CreateSrvNoted(_textAtlasTexture, null, _textSrvHeap!.GetCPUDescriptorHandleForHeapStart());
	}

	private void DrawTextOverlay()
	{
		if (PaletteAtStart != null && !_paletteStarted)
		{
			_paletteStarted = true;
			OpenPalette(Win32Window.PaletteCommands());
			foreach (char c in PaletteAtStart)
			{
				OnPaletteChar(c);
			}
		}
		if (!_welcomeShown)
		{
			_welcomeShown = true;
			string island = Win32Window.CurrentIsland is { Length: > 0 } name ? name + " loaded" : "Island loaded";
			ShowToastQuiet($"{island}  -  press ? for keyboard shortcuts", ToastKind.Success);
		}
		if (_textPipeline == null || _textBackgroundPipeline == null || _textRootSignature == null || _textSrvHeap == null || _textVertexBuffer == null)
		{
			return;
		}
		if (DebugLog.Version != _logVersion || _overlayClock.Elapsed.TotalSeconds - _lastOverlayBuild >= 0.25)
		{
			_logVersion = DebugLog.Version;
			_lastOverlayBuild = _overlayClock.Elapsed.TotalSeconds;
			if (_paletteOpen)
			{
				BuildPaletteOverlay();
			}
			else if (_shortcutsVisible)
			{
				BuildShortcutsOverlay();
			}
			else if (_logVisible)
			{
				BuildLogOverlay();
			}
			else
			{
				WriteOverlay([], []);
			}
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

	/// <summary>
	/// Builds the panel through the shared <see cref="LogPanelLayout"/> (the same rows, columns and
	/// palette as the pop-up log window and the console) and <see cref="LogPanelPainter"/> (rounded
	/// translucent card, chips, scrollbar), then turns that into quads. Text scales with the window.
	/// </summary>
	private void BuildLogOverlay()
	{
		if (_textAtlas == null || _textVertexBuffer == null)
		{
			return;
		}
		float scale = LogPanelPainter.ScaleFor(_height);
		float bottomEdge = _statusBarTop > 0f ? _statusBarTop : _height;
		float margin = 12f * scale;
		// Viewer rule: floating = top left, resizable by its corner (default 62% of the width, 60% of the
		// height); docked = the full left or bottom edge (F8).
		(float left, float top, float width, float height, bool fit) = _logDock switch
		{
			LogDock.Left => (0f, 0f, Math.Max(420f * scale, _width * 0.42f), bottomEdge, false),
			LogDock.Bottom => (0f, bottomEdge - Math.Max(260f * scale, bottomEdge * 0.38f), (float)_width, Math.Max(260f * scale, bottomEdge * 0.38f), false),
			_ => (margin, margin,
				_logPanelWidth > 0f ? Math.Clamp(_logPanelWidth, 320f, _width - 2 * margin) : Math.Min(_width - 2 * margin, _width * 0.62f),
				_logPanelHeight > 0f ? Math.Clamp(_logPanelHeight, 200f, bottomEdge - 2 * margin) : (bottomEdge - 2 * margin) * 0.6f,
				_logPanelHeight <= 0f),
		};
		int columns = LogPanelPainter.Columns(width, scale, TextAtlas.CellWidth);
		int lineCapacity = LogPanelPainter.Lines(height, scale, TextAtlas.CellHeight);

		LogPanelInfo info = new(
			DebugLog.SessionId,
			DebugLog.Paused,
			$"fps {_fps:0.0}  frame {_frameMs:0.0} ms  draw {_overlayDrawnProps:N0}/{(_propScene?.Instances.Count ?? 0):N0}  culled {_overlayCulledByDistance:N0}+{_overlayCulledByScreenSize:N0}  resident {_residentBytes / 1048576.0:0.0}/80.0 MiB  cam {_camera.Distance:0} @ {_camera.Yaw * 57.29578f:0}/{_camera.Pitch * 57.29578f:0} deg",
			Log.RunDirectory is { Length: > 0 } run ? $"run folder: {run}" : DebugLog.LogFilePath is { Length: > 0 } path ? $"log file: {path}" : "no file sink in this run",
			_logPanel.Mode == LogPanelMode.Grouped ? Log.GroupedRows() : [],
			Log.SubsystemCounts(),
			_logPanel.Mode == LogPanelMode.Timeline ? LogView.Timeline() : [],
			_logHoverPath,
			_logPanel.Mode == LogPanelMode.Layers ? Log.TraceLayers() : null,
			_logPanel.Mode == LogPanelMode.Layers ? Log.TraceFailureList() : null);
		LogPanelFrame frame = LogPanelLayout.Build(_logPanel, DebugLog.Snapshot(), info, columns, lineCapacity);
		LogPanelPaint paint = LogPanelPainter.Paint(frame, left, top, width, height, scale, TextAtlas.CellWidth, TextAtlas.CellHeight, fit);
		_logFrame = frame;
		_logPaint = paint;
		if (!_panelLogged)
		{
			_panelLogged = true;
			DebugLog.Engine(
				LogModule.Rd3d,
				"CRenderInterface::DrawTextOverlay",
				LogLevel.Debug,
				$"panel lines {frame.Lines.Count}  width {width:0}  height {paint.Bottom - top:0}  cell {TextAtlas.CellWidth}x{TextAtlas.CellHeight} x{scale:0.##}  fit {columns}  screen {_width}x{_height}");
		}
		_logPanelLeft = left;
		_logPanelTop = top;
		_logPanelRight = left + width;
		_logPanelBottom = paint.Bottom;

		List<TextVertex> backdrop = new();
		foreach (PanelRect rect in paint.Rects)
		{
			(float r, float g, float b) = LogView.Unit(rect.Rgb);
			foreach ((float x0, float y0, float x1, float y1) in LogPanelPainter.Strips(rect))
			{
				// Text.hlsl TextBackgroundPS: colour from COLOR, alpha = 1 - uv.x.
				AddQuad(backdrop, x0, y0, x1, y1, 1f - rect.Alpha, 0f, 1f - rect.Alpha, 0f, new Vector3(r, g, b));
			}
		}
		List<TextVertex> glyphs = new();
		foreach (PanelText text in paint.Texts)
		{
			(float r, float g, float b) = LogView.Unit(text.Rgb);
			AddScaledText(glyphs, text.X, text.Y, text.Text, new Vector3(r, g, b), text.MaxChars, scale);
		}
		WriteOverlay(backdrop, glyphs);
	}

	private void AddScaledText(List<TextVertex> glyphs, float x, float y, string text, Vector3 color, int maxChars, float scale)
	{
		float w = TextAtlas.CellWidth * scale;
		float h = TextAtlas.CellHeight * scale;
		for (int i = 0; i < text.Length && i < maxChars; i++)
		{
			char c = text[i];
			if (c <= TextAtlas.FirstChar || c > TextAtlas.LastChar)
			{
				continue;
			}
			int index = c - TextAtlas.FirstChar;
			float u0 = (float)(index % TextAtlas.Columns) * TextAtlas.CellWidth / _textAtlas!.Width;
			float v0 = (float)(index / TextAtlas.Columns) * TextAtlas.CellHeight / _textAtlas.Height;
			float gx = MathF.Round(x + i * w);
			float gy = MathF.Round(y);
			AddQuad(glyphs, gx, gy, gx + w, gy + h, u0, v0, u0 + (float)TextAtlas.CellWidth / _textAtlas.Width, v0 + (float)TextAtlas.CellHeight / _textAtlas.Height, color);
		}
	}

	/// <summary>
	/// The keyboard shortcuts card (? or Help &gt; Keyboard shortcuts): every key OnKeyDown handles,
	/// centred, on the log panel's backdrop and palette. Viewer UI; Esc or ? closes it.
	/// </summary>
	private void BuildShortcutsOverlay()
	{
		if (_textAtlas == null || _textVertexBuffer == null)
		{
			return;
		}
		int cw = TextAtlas.CellWidth;
		int lh = TextAtlas.CellHeight + 4;
		int keyColumns = 0;
		int columns = 0;
		foreach ((string keys, string action) in Shortcuts)
		{
			keyColumns = Math.Max(keyColumns, keys.Length);
		}
		foreach ((string keys, string action) in Shortcuts)
		{
			columns = Math.Max(columns, keyColumns + 3 + action.Length);
		}
		const string Title = "Keyboard shortcuts";
		const string Footer = "Esc or ? to close";
		int rows = Shortcuts.Length + 4;
		float width = Math.Min(_width - 16f, columns * cw + 48f);
		float height = Math.Min(_height - 16f, rows * lh + 32f);
		float left = MathF.Round((_width - width) / 2f);
		float top = MathF.Round((_height - height) / 2f);
		int fit = Math.Max(4, (int)((width - 48f) / cw));

		List<TextVertex> backdrop = new();
		AddQuad(backdrop, left, top, left + width, top + height, 0f, 0f, 0f, 0f, Vector3.Zero);
		List<TextVertex> glyphs = new();
		Vector3 heading = new(0.92f, 0.94f, 0.96f);
		Vector3 key = new(1f, 0.725f, 0f);          // amber FFB900, the shared accent
		Vector3 text = new(0.66f, 0.66f, 0.66f);    // grey A8A8A8
		float x = left + 24f;
		float y = top + 16f;
		AddText(glyphs, x, y, 0, Title, heading, fit);
		y += lh * 2;
		foreach ((string keys, string action) in Shortcuts)
		{
			AddText(glyphs, x, y, 0, keys, key, fit);
			AddText(glyphs, x, y, keyColumns + 3, action, text, fit);
			y += lh;
		}
		y += lh;
		AddText(glyphs, x, y, 0, Footer, text, fit);

		WriteOverlay(backdrop, glyphs);
	}

	private string? _toastText;
	private Vector3 _toastColor;
	private double _toastUntil;

	private bool ToastActive => _toastText != null && _overlayClock.Elapsed.TotalSeconds < _toastUntil;

	/// <summary>
	/// A non-modal notice at the bottom of the frame for four seconds (viewer UI). The line also
	/// goes to the log, so nothing shown here is lost when it fades.
	/// </summary>
	public void ShowToast(string text, ToastKind kind = ToastKind.Info)
	{
		ShowToastQuiet(text, kind);
		Console.WriteLine(kind == ToastKind.Error ? $"NOT FOUND  {text}" : text);
	}

	/// <summary>Shows a toast for a notice the caller already logged.</summary>
	private void ShowToastQuiet(string text, ToastKind kind)
	{
		_toastText = text;
		_toastColor = kind switch
		{
			ToastKind.Error => new Vector3(1f, 0.6f, 0.643f),       // FF99A4
			ToastKind.Warning => new Vector3(1f, 0.725f, 0f),       // FFB900
			ToastKind.Success => new Vector3(0.424f, 0.796f, 0.502f), // 6CCB80
			_ => new Vector3(0.92f, 0.94f, 0.96f),
		};
		_toastUntil = _overlayClock.Elapsed.TotalSeconds + 4.0;
		_logVersion = -1;
	}

	private float _statusBarTop;
	private bool _welcomeShown;
	private bool _paletteStarted;

	/// <summary>
	/// One-line status bar along the bottom edge: island, preset, fps, GPU ms, selection, omission
	/// count (amber when non-zero). Click opens the log panel. Returns its top edge.
	/// </summary>
	private float AppendStatusBar(List<TextVertex> backdrop, List<TextVertex> glyphs)
	{
		if (_textAtlas == null)
		{
			_statusBarTop = 0f;
			return _height;
		}
		int cw = TextAtlas.CellWidth;
		float h = TextAtlas.CellHeight + 12f;
		float top = _height - h;
		_statusBarTop = top;
		AddQuad(backdrop, 0f, top, _width, _height, 0f, 0f, 0f, 0f, Vector3.Zero);
		Vector3 bright = new(0.92f, 0.94f, 0.96f);
		Vector3 grey = new(0.66f, 0.66f, 0.66f);
		Vector3 amber = new(1f, 0.725f, 0f);
		Vector3 green = new(0.424f, 0.796f, 0.502f);
		int fit = Math.Max(4, (_width - 24) / cw);
		int column = 0;
		void Item(string text, Vector3 color)
		{
			if (text.Length == 0)
			{
				return;
			}
			if (column > 0)
			{
				AddText(glyphs, 12f, top + 6f, column, "  |  ", grey, fit);
				column += 5;
			}
			AddText(glyphs, 12f, top + 6f, column, text, color, fit);
			column += text.Length;
		}
		string tag = string.Join(" · ", new[] { Win32Window.CurrentIslandGroup, Win32Window.CurrentIslandRegion }.Where(part => part.Length > 0));
		Item(tag.Length > 0 ? $"{Win32Window.CurrentIsland}  [{tag}]" : Win32Window.CurrentIsland, bright);
		Item(Win32Window.CurrentIslandRole, grey);
		Item(GameQualityPreset.Current?.Name ?? "", grey);
		Item(_fps > 0 ? $"{_fps:0} fps" : "fps n/a", grey);
		Item($"cap {FpsCapLabel()}", grey);
		double gpu = FrameStats.LastGpuMs;
		Item(double.IsNaN(gpu) ? "GPU n/a" : $"GPU {gpu:0.0} ms", grey);
		Item(_statusSelection.Length > 0 ? $"selected {_statusSelection}" : "", bright);
		long omissions = DebugLog.FailureCount;
		Item($"{omissions:N0} omission(s)", omissions > 0 ? amber : green);
		Item("? shortcuts", grey);
		return top;
	}

	/// <summary>Appends the toast (if any) and uploads backdrop quads, then glyph quads.</summary>
	private void WriteOverlay(List<TextVertex> backdrop, List<TextVertex> glyphs)
	{
		if (_textVertexBuffer == null)
		{
			return;
		}
		float statusTop = AppendStatusBar(backdrop, glyphs);
		if (ToastActive && _textAtlas != null)
		{
			int cw = TextAtlas.CellWidth;
			string text = _toastText!;
			int fit = Math.Max(4, (_width - 64) / cw);
			float w = Math.Min(text.Length, fit) * cw + 40f;
			float h = TextAtlas.CellHeight + 24f;
			float x = MathF.Round((_width - w) / 2f);
			float y = statusTop - h - 16f;
			AddQuad(backdrop, x, y, x + w, y + h, 0f, 0f, 0f, 0f, Vector3.Zero);
			AddText(glyphs, x + 20f, y + 12f, 0, text, _toastColor, fit);
		}
		List<TextVertex> vertices = new(backdrop.Count + glyphs.Count);
		vertices.AddRange(backdrop);
		vertices.AddRange(glyphs);
		if (vertices.Count > _textVertexCapacity || vertices.Count == 0)
		{
			_logVertexCount = 0;
			return;
		}
		Span<TextVertex> mapped = _textVertexBuffer.Map<TextVertex>(0, vertices.Count);
		vertices.ToArray().AsSpan().CopyTo(mapped);
		_textVertexBuffer.Unmap(0, null);
		_logBackdropVertexCount = backdrop.Count;
		_logVertexCount = vertices.Count;
	}

	private void AddText(List<TextVertex> glyphs, float originX, float y, int startColumn, string text, Vector3 color, int fitColumns)
	{
		int column = startColumn;
		foreach (char c in text)
		{
			if (column >= fitColumns)
			{
				break;
			}
			if (c > TextAtlas.FirstChar && c <= TextAtlas.LastChar)
			{
				int index = c - TextAtlas.FirstChar;
				float u0 = (float)(index % TextAtlas.Columns) * TextAtlas.CellWidth / _textAtlas!.Width;
				float v0 = (float)(index / TextAtlas.Columns) * TextAtlas.CellHeight / _textAtlas.Height;
				float u1 = u0 + (float)TextAtlas.CellWidth / _textAtlas.Width;
				float v1 = v0 + (float)TextAtlas.CellHeight / _textAtlas.Height;
				float x = originX + column * TextAtlas.CellWidth;
				AddQuad(glyphs, x, y, x + TextAtlas.CellWidth, y + TextAtlas.CellHeight, u0, v0, u1, v1, color);
			}
			column++;
		}
	}

	/// <summary>The panel line under a window pixel, or -1.</summary>
	private int LogLineAt(int x, int y)
	{
		if (!_logVisible || _logFrame == null || _logPaint == null || x < _logPanelLeft || x > _logPanelRight || y < _logPanelTop || y > _logPanelBottom)
		{
			return -1;
		}
		int line = _logPaint.LineAt(y);
		return line < _logFrame.Lines.Count ? line : -1;
	}

	/// <summary>The character column under a window pixel inside the panel.</summary>
	private int LogColumnAt(int x) => _logPaint?.ColumnAt(x) ?? -1;

	private static void AddQuad(List<TextVertex> vertices, float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, Vector3 color)
	{
		vertices.Add(new TextVertex { Position = new Vector2(x0, y0), Uv = new Vector2(u0, v0), Color = color });
		vertices.Add(new TextVertex { Position = new Vector2(x1, y0), Uv = new Vector2(u1, v0), Color = color });
		vertices.Add(new TextVertex { Position = new Vector2(x1, y1), Uv = new Vector2(u1, v1), Color = color });
		vertices.Add(new TextVertex { Position = new Vector2(x0, y0), Uv = new Vector2(u0, v0), Color = color });
		vertices.Add(new TextVertex { Position = new Vector2(x1, y1), Uv = new Vector2(u1, v1), Color = color });
		vertices.Add(new TextVertex { Position = new Vector2(x0, y1), Uv = new Vector2(u0, v1), Color = color });
	}
}

/// <summary>Toast colour class, from the shared palette.</summary>
public enum ToastKind
{
	Info,
	Success,
	Warning,
	Error,
}
