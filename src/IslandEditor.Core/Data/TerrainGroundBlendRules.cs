using System;
using System.Collections.Generic;

namespace IslandEditor.Core.Terrain;

public abstract class TerrainGroundBlendRules
{
	public abstract float CoverageClip { get; }

	public abstract int FilterReach { get; }

	public abstract GroundCoverageFilter CoverageFilter { get; }

	public abstract GroundSplatCurve SplatCurve { get; }

	public abstract float GritCoverageClip { get; }

	public abstract GroundCoverageFilter GritCoverageFilter { get; }

	public abstract GroundSplatCurve GritSplatCurve { get; }

	public abstract bool GritWritesHeight { get; }

	public abstract float Coverage(TerrainMaterialMap map, int materialId, float u, float v);

	public virtual void CoverageOfEveryId(TerrainMaterialMap map, float u, float v, Span<float> coverageById)
	{
		for (int i = 0; i <= 31; i++)
		{
			coverageById[i] = Coverage(map, i, u, v);
		}
	}

	public abstract float SplatAlpha(float coverage, float diffuseAlpha, float sharpness);

	public abstract float CoverageFor(float splatAlpha, float diffuseAlpha, float sharpness);

	public float VisibleWeightsAt(TerrainMaterialMap map, float u, float v, IReadOnlyList<GroundSplatMaterial> drawOrder, Span<float> weights)
	{
		ArgumentNullException.ThrowIfNull(map, nameof(map));
		ArgumentNullException.ThrowIfNull(drawOrder, nameof(drawOrder));
		Span<float> span = ((drawOrder.Count > 64) ? ((Span<float>)new float[drawOrder.Count]) : stackalloc float[drawOrder.Count]);
		Span<float> span2 = span;
		for (int i = 0; i < drawOrder.Count; i++)
		{
			GroundSplatMaterial groundSplatMaterial = drawOrder[i];
			span2[i] = SplatAlpha(Coverage(map, groundSplatMaterial.Id, u, v), groundSplatMaterial.DiffuseAlpha, groundSplatMaterial.AlphaSharpness);
		}
		return TerrainGroundBlend.VisibleWeights(span2, weights);
	}

	public virtual float TexelVisibleWeights(TerrainMaterialMap map, int x, int y, IReadOnlyList<GroundSplatMaterial> drawOrder, Span<float> weights)
	{
		ArgumentNullException.ThrowIfNull(map, nameof(map));
		Span<int> span = stackalloc int[32];
		span.Clear();
		if (map.PackedMaterialIds.Length != 0 && map.PackedMaterialAlphas.Length != 0)
		{
			TerrainGroundBlend.AddTexelAlphas(map, x, y, span);
		}
		return CellVisibleWeights(span, drawOrder, weights);
	}

	public virtual float CellVisibleWeights(ReadOnlySpan<int> alphaById, IReadOnlyList<GroundSplatMaterial> drawOrder, Span<float> weights)
	{
		ArgumentNullException.ThrowIfNull(drawOrder, nameof(drawOrder));
		Span<float> span = ((drawOrder.Count > 64) ? ((Span<float>)new float[drawOrder.Count]) : stackalloc float[drawOrder.Count]);
		Span<float> span2 = span;
		for (int i = 0; i < drawOrder.Count; i++)
		{
			GroundSplatMaterial groundSplatMaterial = drawOrder[i];
			int id = groundSplatMaterial.Id;
			float coverage = ((id >= 0 && id <= 31) ? ((float)alphaById[id] / 31f) : 0f);
			span2[i] = SplatAlpha(coverage, groundSplatMaterial.DiffuseAlpha, groundSplatMaterial.AlphaSharpness);
		}
		return TerrainGroundBlend.VisibleWeights(span2, weights);
	}

	public int[] AlphasFor(IReadOnlyList<int> blockIds, IReadOnlyList<GroundSplatMaterial> drawOrder, ReadOnlySpan<float> wantedWeights, out float unplacedWeight)
	{
		ArgumentNullException.ThrowIfNull(blockIds, nameof(blockIds));
		Span<int> span = stackalloc int[Math.Min(blockIds.Count, 6)];
		for (int i = 0; i < span.Length; i++)
		{
			span[i] = blockIds[i];
		}
		int[] array = new int[6];
		AlphasFor(span, drawOrder, wantedWeights, array, out unplacedWeight);
		return array;
	}

	public void AlphasFor(ReadOnlySpan<int> blockIds, IReadOnlyList<GroundSplatMaterial> drawOrder, ReadOnlySpan<float> wantedWeights, Span<int> alphas, out float unplacedWeight)
	{
		ArgumentNullException.ThrowIfNull(drawOrder, nameof(drawOrder));
		Span<int> span = ((drawOrder.Count > 64) ? ((Span<int>)new int[drawOrder.Count]) : stackalloc int[drawOrder.Count]);
		Span<int> span2 = span;
		SlotsOf(blockIds, drawOrder, span2);
		AlphasForSlots(span2, drawOrder, wantedWeights, alphas, out unplacedWeight);
	}

	public static void SlotsOf(ReadOnlySpan<int> blockIds, IReadOnlyList<GroundSplatMaterial> drawOrder, Span<int> slotOf)
	{
		ArgumentNullException.ThrowIfNull(drawOrder, nameof(drawOrder));
		for (int i = 0; i < drawOrder.Count; i++)
		{
			slotOf[i] = IndexOf(blockIds, drawOrder[i].Id);
		}
	}

	public void AlphasForSlots(ReadOnlySpan<int> slotOf, IReadOnlyList<GroundSplatMaterial> drawOrder, ReadOnlySpan<float> wantedWeights, Span<int> alphas, out float unplacedWeight)
	{
		ArgumentNullException.ThrowIfNull(drawOrder, nameof(drawOrder));
		if (wantedWeights.Length != drawOrder.Count)
		{
			throw new ArgumentException(null, nameof(wantedWeights));
		}
		int count = drawOrder.Count;
		Span<int> span = ((count > 64) ? ((Span<int>)new int[count]) : stackalloc int[count]);
		Span<int> span2 = span;
		Span<float> span3 = ((count > 64) ? ((Span<float>)new float[count]) : stackalloc float[count]);
		Span<float> span4 = span3;
		alphas.Slice(0, 6).Clear();
		int num = 0;
		float num2 = 0f;
		unplacedWeight = 0f;
		for (int i = 0; i < count; i++)
		{
			float num3 = Math.Max(0f, wantedWeights[i]);
			if (slotOf[i] < 0)
			{
				unplacedWeight += num3;
				continue;
			}
			span2[num] = i;
			span4[num++] = num3;
			num2 += num3;
		}
		span4 = span4.Slice(0, num);
		float num4 = num2 + unplacedWeight;
		if (num2 > 0f && unplacedWeight > 0f)
		{
			float num5 = num4 / num2;
			for (int j = 0; j < span4.Length; j++)
			{
				span4[j] *= num5;
			}
		}
		Span<float> span5 = ((num > 64) ? ((Span<float>)new float[num]) : stackalloc float[num]);
		Span<float> splatAlphas = span5;
		TerrainGroundBlend.SplatAlphasFor(span4, splatAlphas);
		for (int k = 0; k < span4.Length; k++)
		{
			if (!(span4[k] <= 0f))
			{
				int index = span2[k];
				alphas[slotOf[index]] = AlphaFor(splatAlphas[k], drawOrder[index]);
			}
		}
	}

	public int AlphaFor(float splatAlpha, GroundSplatMaterial material)
	{
		float x = CoverageFor(splatAlpha, material.DiffuseAlpha, material.AlphaSharpness) * 31f;
		int num = Math.Clamp((int)MathF.Floor(x), 0, 31);
		int num2 = Math.Min(num + 1, 31);
		float num3 = MathF.Abs(SplatAlpha((float)num / 31f, material.DiffuseAlpha, material.AlphaSharpness) - splatAlpha);
		float num4 = MathF.Abs(SplatAlpha((float)num2 / 31f, material.DiffuseAlpha, material.AlphaSharpness) - splatAlpha);
		return (num4 < num3) ? num2 : num;
	}

	private static int IndexOf(ReadOnlySpan<int> ids, int id)
	{
		for (int i = 0; i < ids.Length && i < 6; i++)
		{
			if (ids[i] == id)
			{
				return i;
			}
		}
		return -1;
	}
}
