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
		handle.Ptr = UIntPtr.Add(handle.Ptr, (int)(increment * slots));

	/// <summary>The handle at <paramref name="index"/> descriptors from <paramref name="start"/>.</summary>
	public static CpuDescriptorHandle At(CpuDescriptorHandle start, uint increment, uint index) =>
		new() { Ptr = UIntPtr.Add(start.Ptr, (int)(increment * index)) };

	/// <summary>Descriptor size for the heap type on this device.</summary>
	public static uint Increment(ID3D12Device device, DescriptorHeapType type) =>
		device.GetDescriptorHandleIncrementSize(type);
}
