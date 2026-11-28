using System;
using Vortice.Direct3D12;

namespace IslandEditor.Viewer;

/// <summary>
/// Descriptor-handle arithmetic: the one place that advances a <see cref="CpuDescriptorHandle"/> by N
/// descriptors. The increment comes from <see cref="Increment"/>; call sites never multiply the raw
/// pointer themselves, so a heap whose increment size differs from the assumption shows up here.
/// </summary>
internal static class DescriptorTable
{
	/// <summary>Advances <paramref name="handle"/> by <paramref name="slots"/> descriptors.</summary>
	public static void Advance(ref CpuDescriptorHandle handle, uint increment, uint slots = 1) =>
		handle.Ptr = UIntPtr.Add(handle.Ptr, Offset(increment, slots));

	/// <summary>The handle at <paramref name="index"/> descriptors from <paramref name="start"/>.</summary>
	public static CpuDescriptorHandle At(CpuDescriptorHandle start, uint increment, uint index) =>
		new() { Ptr = UIntPtr.Add(start.Ptr, Offset(increment, index)) };

	/// <summary>Advances a GPU descriptor handle by <paramref name="slots"/> descriptors.</summary>
	public static void Advance(ref GpuDescriptorHandle handle, uint increment, uint slots = 1) =>
		handle.Ptr = checked(handle.Ptr + ((ulong)increment * slots));

	/// <summary>The GPU handle at <paramref name="index"/> descriptors from <paramref name="start"/>.</summary>
	public static GpuDescriptorHandle At(GpuDescriptorHandle start, uint increment, uint index) =>
		new() { Ptr = checked(start.Ptr + ((ulong)increment * index)) };

	/// <summary>
	/// <c>increment * slots</c> as a byte offset. A 64-bit heap's increment can exceed <see cref="int"/>·N, and
	/// the old <c>(int)(increment * slots)</c> silently wrapped; the checked conversion fails the run instead.
	/// </summary>
	private static int Offset(uint increment, uint slots)
	{
		ulong bytes = (ulong)increment * slots;
		if (bytes > int.MaxValue)
		{
			throw new ArgumentOutOfRangeException(nameof(slots), $"descriptor offset {bytes} B exceeds int.MaxValue (increment {increment}, {slots} slot(s)); the handle arithmetic cannot represent it");
		}
		return (int)bytes;
	}

	/// <summary>Descriptor size for the heap type on this device.</summary>
	public static uint Increment(ID3D12Device device, DescriptorHeapType type) =>
		device.GetDescriptorHandleIncrementSize(type);
}
