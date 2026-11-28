using System.Runtime.CompilerServices;

// Core has GenerateAssemblyInfo disabled, so these are declared here rather than in the csproj.
// The viewer's inspectors read Log.OmissionCode/NotFoundCode, and the tests read both layers.
[assembly: InternalsVisibleTo("IslandViewer")]
[assembly: InternalsVisibleTo("IslandEditor.Rendering")]
[assembly: InternalsVisibleTo("IslandEditor.Tests")]
