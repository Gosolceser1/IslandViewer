using IslandEditor.Core.Games;

namespace IslandEditor.Rendering.Passes;

/// <summary>
/// Anno 1800 sky dome (<c>SkyVB</c> / <c>SkyIB</c>) as <c>sub_141eaea60</c> builds it, called from the sky pass create
/// <c>sub_141eae440</c> with the latitude step [0x14550d57c] (pi/32, stored to [rsp+0x28] at 0x141eae46d) and the
/// longitude step [0x14550d5fc] (pi/16, [rsp+0x30] at 0x141eae45f). Every count and step is read from Anno1800.exe.
///
/// <para>Vertices (<c>P3f_T1f</c>, 16 bytes, the pad float left 0): for ring i &lt; 0x21 (<c>cmp r15d, 0x21</c> at
/// 0x141eaec9a), a = i * latitude step, and column j &lt; 0x21 (<c>cmp edi, 0x21</c> at 0x141eaec92), b = j * longitude
/// step: (sin b * sin a, cos a, cos b * sin a) (sinf <c>sub_14499aa00</c>, cosf <c>sub_144999cf0</c>, 0x141eaec10..0x141eaec75).
/// Indices (16-bit, one triangle strip): for every ring but the last (<c>cmp r15d, 0x20; je</c> at 0x141eaec79) and every
/// column, (k, k + 0x21) (<c>lea eax, [rsi+0x21]</c> at 0x141eaec82), k + 1 after each pair. 0x441 vertices and 0x840
/// indices. Drawn by <c>sub_141dc2670</c> with sky.fx technique 2 (<c>SkyBoxAtmosphere</c>, Topology TriStrip) as
/// <c>DrawIndexed(IB bytes / stride, 0, VB bytes / stride, 0)</c>.</para>
/// </summary>
internal static class SkySphereMesh
{
	/// <summary>Floats per vertex: <c>float3</c> position plus one pad float (<c>P3f_T1f</c>, sky.fx:22-26).</summary>
	internal const int FloatsPerVertex = 4;

	/// <summary>The engine dome, or null when a count, step or instruction could not be read from Anno1800.exe.</summary>
	internal static (float[] Vertices, ushort[] Indices)? Build()
	{
		long? rings = EngineConstant.Immediate(0x141eaec9a, "4183FF", 1, "SkyDomeRings");
		long? columns = EngineConstant.Immediate(0x141eaec92, "83FF", 1, "SkyDomeColumns");
		long? lastRing = EngineConstant.Immediate(0x141eaec79, "4183FF", 1, "SkyDomeLastRing");
		long? stride = EngineConstant.Immediate(0x141eaec82, "8D46", 1, "SkyDomeRingStride");
		bool loads = EngineConstant.Is(0x141eae465, "F30F100D0FF16503", "SkyDomeLatitudeStepLoad")
			&& EngineConstant.Is(0x141eae457, "F30F10059DF16503", "SkyDomeLongitudeStepLoad");
		float latitude = loads ? EngineConstant.Float(0x14550d57c, "SkyDomeLatitudeStep") : float.NaN;
		float longitude = loads ? EngineConstant.Float(0x14550d5fc, "SkyDomeLongitudeStep") : float.NaN;
		if (rings is not > 0 || columns is not > 0 || lastRing is null || stride is null || float.IsNaN(latitude) || float.IsNaN(longitude))
		{
			return null;
		}
		int ringCount = (int)rings.Value, columnCount = (int)columns.Value;
		float[] vertices = new float[ringCount * columnCount * FloatsPerVertex];
		List<ushort> indices = [];
		int v = 0;
		ushort k = 0;
		for (int i = 0; i < ringCount; i++)
		{
			float a = i * latitude;
			float sinA = MathF.Sin(a);
			float cosA = MathF.Cos(a);
			for (int j = 0; j < columnCount; j++)
			{
				float b = j * longitude;
				vertices[v++] = MathF.Sin(b) * sinA;
				vertices[v++] = cosA;
				vertices[v++] = MathF.Cos(b) * sinA;
				vertices[v++] = 0f;
				if (i != lastRing.Value)
				{
					indices.Add(k);
					indices.Add((ushort)(k + stride.Value));
					k++;
				}
			}
		}
		return (vertices, indices.ToArray());
	}
}
