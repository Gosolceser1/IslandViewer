using System;

namespace IslandEditor.Core.Models;

[AttributeUsage(AttributeTargets.Field, Inherited = false)]
public sealed class SnapshotByReferenceAttribute : Attribute
{
}
