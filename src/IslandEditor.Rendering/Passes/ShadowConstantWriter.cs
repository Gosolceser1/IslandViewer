using System.Numerics;

namespace IslandEditor.Rendering.Passes;

/// <summary>Packs matrices into the shadow pass' <c>b0</c> root-constant block.</summary>
internal static class ShadowConstantWriter
{
	/// <summary>Writes a <see cref="Matrix4x4"/> row-major, the layout <c>row_major</c> HLSL expects.</summary>
	internal static void WriteMatrix(float[] target, int offset, Matrix4x4 matrix)
	{
		target[offset + 0] = matrix.M11;
		target[offset + 1] = matrix.M12;
		target[offset + 2] = matrix.M13;
		target[offset + 3] = matrix.M14;
		target[offset + 4] = matrix.M21;
		target[offset + 5] = matrix.M22;
		target[offset + 6] = matrix.M23;
		target[offset + 7] = matrix.M24;
		target[offset + 8] = matrix.M31;
		target[offset + 9] = matrix.M32;
		target[offset + 10] = matrix.M33;
		target[offset + 11] = matrix.M34;
		target[offset + 12] = matrix.M41;
		target[offset + 13] = matrix.M42;
		target[offset + 14] = matrix.M43;
		target[offset + 15] = matrix.M44;
	}
}
