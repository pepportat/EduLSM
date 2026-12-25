namespace Core.Tests;

/// <summary>
/// An empty data folder that is deleted when the test ends
/// </summary>
public sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("edulsm-").FullName;

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
