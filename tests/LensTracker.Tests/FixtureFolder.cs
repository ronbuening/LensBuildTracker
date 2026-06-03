namespace LensTracker.Tests;

internal sealed class FixtureFolder : IDisposable
{
    private FixtureFolder(string rootPath)
    {
        RootPath = rootPath;
    }

    public string RootPath { get; }

    public static FixtureFolder Create()
    {
        var rootPath = Path.Combine(Path.GetTempPath(), "LensTracker.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(rootPath);

        return new FixtureFolder(rootPath);
    }

    public static FixtureFolder CopyFromProjectFixture(string fixtureName)
    {
        var fixture = Create();
        var sourcePath = Path.Combine(FindProjectDirectory(), "Fixtures", "Staging", fixtureName);

        foreach (var sourceFile in Directory.EnumerateFiles(sourcePath, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(sourcePath, sourceFile);
            var destinationFile = Path.Combine(fixture.RootPath, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(destinationFile)!);
            File.Copy(sourceFile, destinationFile);
        }

        return fixture;
    }

    public void WriteText(string relativePath, string contents)
    {
        var path = Path.Combine(RootPath, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents);
    }

    public void SetLastWriteTimeUtc(string relativePath, DateTimeOffset timestamp)
    {
        File.SetLastWriteTimeUtc(Path.Combine(RootPath, relativePath), timestamp.UtcDateTime);
    }

    public void Dispose()
    {
        if (Directory.Exists(RootPath))
        {
            Directory.Delete(RootPath, recursive: true);
        }
    }

    private static string FindProjectDirectory()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "Fixtures", "Staging");
            if (Directory.Exists(candidate))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not find tests/LensTracker.Tests/Fixtures/Staging.");
    }
}
