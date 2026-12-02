using System.Numerics;
using IslandEditor.Core.Games;

namespace IslandEditor.Rendering.Passes;

/// <summary>
/// Anno 1800 <c>cSkyRenderTarget</c> as the engine creates and draws it. Every number is read from Anno1800.exe at run
/// time; a value that cannot be read is null and the caller reports NOT FOUND instead of drawing.
///
/// <para>Create, <c>sub_141eae440</c> (sky pass vtable 0x145206d78 slot 3): <c>RT_SKY_CUBEMAP</c> descriptor written at
/// 0x141eae592..0x141eae5b5 (type 5, width, height, faces, mips, engine format) and passed to <c>sub_141ebe620</c>;
/// <c>SkyQuadVB</c> (layout <c>P3f_T1f</c>, 0x40 bytes, stride 0x10) from four rows copied at 0x141eae50a..0x141eae535.</para>
///
/// <para>Draw, <c>sub_141da2760</c> (sky render class vtable 0x1451fbe50 slot 11, effect <c>data/shaders/fx/sky.fx</c> loaded
/// by slot 2 <c>sub_141da2490</c>): technique 0 (<c>SkyCubeMap</c>, <c>sub_141cdd150(effect, 0)</c>); for face 0..5
/// (<c>cmp ebx, 6</c> at 0x141da2d20) bind face i of the target (<c>sub_141db3080(target, 0, i, 0, 1, 0)</c>), write
/// <c>cMtxSkyCubeFace</c> (pass +0x80, cbuffer +0x78), select pass <c>face == 3</c> (<c>cmp ebx, 3; sete dl</c> at 0x141da2c70)
/// and <c>Draw(4, 0)</c> (<c>lea edx, [r15+4]</c> at 0x141da2c8e). Face 3 is drawn only while bit 0 of pass +0x13c is clear
/// and sets it (0x141da28a0..0x141da28b6); only the effect release (<c>sub_141da2570</c>) clears it. So the bottom face
/// (D3D -Y) is drawn once per effect load with pass p1 <c>psSkyCubeMapGrey</c> (sky.fx:105-108) and kept; the other five
/// faces are drawn every frame with p0 <c>psSkyCubeMap</c>.</para>
/// </summary>
internal static class EngineSkyCube
{
	/// <summary>The <c>RT_SKY_CUBEMAP</c> descriptor fields and the DXGI format the engine's format table gives for them.</summary>
	internal readonly record struct Target(int Width, int Height, int Faces, int Mips, uint EngineFormat, uint Dxgi);

	/// <summary>
	/// <c>mov dword [rbp-0x50], 0x40</c> (width), <c>[rbp-0x4c]</c> (height), <c>[rbp-0x44]</c> (faces), <c>[rbp-0x40]</c>
	/// (mips) and <c>mov qword [rbp-0x38], 0x1b</c> (engine format), mapped through the engine's format table
	/// <c>DAT_1451f5920</c> (engine enum -> DXGI_FORMAT, the table <c>DdsFormatTables.EngineFormatToDxgi</c> mirrors).
	/// </summary>
	internal static Target? ReadTarget()
	{
		long? width = EngineConstant.Immediate(0x141eae599, "C745B0", 4, "SkyCubeWidth");
		long? height = EngineConstant.Immediate(0x141eae5a0, "C745B4", 4, "SkyCubeHeight");
		long? faces = EngineConstant.Immediate(0x141eae5a7, "C745BC", 4, "SkyCubeFaces");
		long? mips = EngineConstant.Immediate(0x141eae5ae, "C745C0", 4, "SkyCubeMips");
		long? format = EngineConstant.Immediate(0x141eae5b5, "48C745C8", 4, "SkyCubeEngineFormat");
		if (width is not > 0 || height is not > 0 || faces is not > 0 || mips is not > 0 || format is not > 0)
		{
			return null;
		}
		uint? dxgi = EngineConstant.Dword(0x1451f5920, "EngineFormatToDxgi", (int)format.Value);
		if (dxgi is not > 0)
		{
			return null;
		}
		return new Target((int)width.Value, (int)height.Value, (int)faces.Value, (int)mips.Value, (uint)format.Value, dxgi.Value);
	}

	/// <summary>The face loop bound, <c>cmp ebx, 6</c> at 0x141da2d20.</summary>
	internal static int? FaceLoop => (int?)EngineConstant.Immediate(0x141da2d20, "83FB", 1, "SkyCubeFaceLoop");

	/// <summary>
	/// The face drawn once with pass 1: the once gate <c>cmp ebx, 3</c> at 0x141da28a0 and the pass selector
	/// <c>cmp ebx, 3; sete dl</c> at 0x141da2c70 must name the same face.
	/// </summary>
	internal static int? OnceFace
	{
		get
		{
			long? gate = EngineConstant.Immediate(0x141da28a0, "83FB", 1, "SkyCubeOnceFaceGate");
			long? pass = EngineConstant.Immediate(0x141da2c70, "83FB", 1, "SkyCubeGreyPassFace");
			return gate is { } g && pass == g && EngineConstant.Is(0x141da2c7e, "0F94C2", "SkyCubePassSelectSete") ? (int)g : null;
		}
	}

	/// <summary><c>Draw(4, 0)</c>: <c>lea edx, [r15+4]</c> at 0x141da2c8e with r15 = 0 (<c>xor r15d, r15d</c> at 0x141da2c62).</summary>
	internal static int? QuadVertexCount =>
		EngineConstant.Is(0x141da2c62, "4533FF", "SkyCubeDrawZeroR15") ? (int?)EngineConstant.Immediate(0x141da2c8e, "418D57", 1, "SkyCubeQuadVertices") : null;

	/// <summary>
	/// <c>SkyQuadVB</c>, four <c>P3f_T1f</c> vertices (16 floats) in buffer order: the rows copied by the movaps at
	/// 0x141eae50a / 0x141eae516 / 0x141eae522 / 0x141eae52e from 0x14550e3e0 / 0x14550e3d0 / 0x14550e450 / 0x14550e440.
	/// </summary>
	internal static float[]? Quad()
	{
		(ulong Instruction, string Bytes, ulong Address)[] rows =
		[
			(0x141eae50a, "0F2805CFFE6503", 0x14550e3e0),
			(0x141eae516, "0F280DB3FE6503", 0x14550e3d0),
			(0x141eae522, "0F280527FF6503", 0x14550e450),
			(0x141eae52e, "0F280D0BFF6503", 0x14550e440),
		];
		float[] quad = new float[16];
		for (int row = 0; row < rows.Length; row++)
		{
			if (Row(rows[row].Instruction, rows[row].Bytes, rows[row].Address, $"SkyQuadVertex{row}") is not { } value)
			{
				return null;
			}
			quad[(row * 4) + 0] = value.X;
			quad[(row * 4) + 1] = value.Y;
			quad[(row * 4) + 2] = value.Z;
			quad[(row * 4) + 3] = value.W;
		}
		return quad;
	}

	/// <summary>
	/// <c>cMtxSkyCubeFace</c> of <paramref name="face"/> as the HLSL rows <c>MUL(v, M)</c> uses (sky.fx:88), built as
	/// <c>sub_141da2760</c> builds it. Face i takes jump-table case i (0x141da2dec): 0, 1 and 5 rotate about Y by
	/// [0x14550e1e4] (-pi/2), [0x14550d938] (pi/2) and [0x14550db50] (pi) with rows (cos, 0, sin, 0), Y, (-sin, 0, cos, 0), W;
	/// 2 and 3 rotate about X by pi/2 and -pi/2 with rows X, (0, cos, -sin, 0), (0, sin, cos, 0), W; 4 copies the identity
	/// rows at 0x145e64e90. X/Y/W are the rows at 0x14550e330 / 0x14550e3c0 / 0x14550f350. Stored transposed at pass +0x80
	/// (the column-major cbuffer layout), which is why a capture shows face 0's first row as (-0, 0, -1, 0).
	/// </summary>
	internal static Matrix4x4? FaceMatrix(int face)
	{
		float negHalfPi = AngleLoad(0x141da2844, "F30F103D98B97603", 0x14550e1e4, "SkyCubeAngleNegHalfPi");
		float halfPi = AngleLoad(0x141da284f, "F3440F100DE0B07603", 0x14550d938, "SkyCubeAngleHalfPi");
		float pi = AngleLoad(0x141da285b, "F3440F1015ECB27603", 0x14550db50, "SkyCubeAnglePi");
		Vector4? x = Row(0x141da299a, "0F281D8FB97603", 0x14550e330, "SkyCubeRowX");
		Vector4? y = Row(0x141da293d, "0F28057CBA7603", 0x14550e3c0, "SkyCubeRowY");
		Vector4? w = Row(0x141da2951, "0F2805F8C97603", 0x14550f350, "SkyCubeRowW");
		if (float.IsNaN(negHalfPi) || float.IsNaN(halfPi) || float.IsNaN(pi) || x is null || y is null || w is null)
		{
			return null;
		}
		switch (face)
		{
			case 0:
				return AboutY(negHalfPi, y.Value, w.Value);
			case 1:
				return AboutY(halfPi, y.Value, w.Value);
			case 2:
				return AboutX(halfPi, x.Value, w.Value);
			case 3:
				return AboutX(negHalfPi, x.Value, w.Value);
			case 4:
				Vector4? r0 = Row(0x141da28e4, "0F280DA5250C04", 0x145e64e90, "SkyCubeIdentityRow0");
				Vector4? r1 = Row(0x141da28eb, "0F2805AE250C04", 0x145e64ea0, "SkyCubeIdentityRow1");
				Vector4? r2 = Row(0x141da28f2, "0F2815B7250C04", 0x145e64eb0, "SkyCubeIdentityRow2");
				Vector4? r3 = Row(0x141da28f9, "0F281DC0250C04", 0x145e64ec0, "SkyCubeIdentityRow3");
				return r0 is null || r1 is null || r2 is null || r3 is null ? null : Rows(r0.Value, r1.Value, r2.Value, r3.Value);
			case 5:
				return AboutY(pi, y.Value, w.Value);
			default:
				return null;
		}
	}

	private static Matrix4x4 AboutY(float angle, Vector4 y, Vector4 w)
	{
		float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
		return Rows(new Vector4(cos, 0f, sin, 0f), y, new Vector4(-sin, 0f, cos, 0f), w);
	}

	private static Matrix4x4 AboutX(float angle, Vector4 x, Vector4 w)
	{
		float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
		return Rows(x, new Vector4(0f, cos, -sin, 0f), new Vector4(0f, sin, cos, 0f), w);
	}

	private static Matrix4x4 Rows(Vector4 a, Vector4 b, Vector4 c, Vector4 d) =>
		new(a.X, a.Y, a.Z, a.W, b.X, b.Y, b.Z, b.W, c.X, c.Y, c.Z, c.W, d.X, d.Y, d.Z, d.W);

	private static float AngleLoad(ulong instruction, string bytes, ulong address, string name) =>
		EngineConstant.Is(instruction, bytes, name + "Load") ? EngineConstant.Float(address, name) : float.NaN;

	/// <summary>The 16-byte row a rip-relative <c>movaps</c> at <paramref name="instruction"/> loads from <paramref name="address"/>.</summary>
	private static Vector4? Row(ulong instruction, string bytes, ulong address, string name)
	{
		if (!EngineConstant.Is(instruction, bytes, name + "Load"))
		{
			return null;
		}
		Vector4 row = new(
			EngineConstant.Float(address, name, 0),
			EngineConstant.Float(address, name, 1),
			EngineConstant.Float(address, name, 2),
			EngineConstant.Float(address, name, 3));
		return float.IsNaN(row.X) || float.IsNaN(row.Y) || float.IsNaN(row.Z) || float.IsNaN(row.W) ? null : row;
	}
}
