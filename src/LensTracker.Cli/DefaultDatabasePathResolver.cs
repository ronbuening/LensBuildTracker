namespace LensTracker.Cli;

public sealed class DefaultDatabasePathResolver
{
    public string Resolve()
    {
        var localApplicationData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.Create);

        if (string.IsNullOrWhiteSpace(localApplicationData))
        {
            localApplicationData = AppContext.BaseDirectory;
        }

        return Path.Combine(localApplicationData, "LensBuildTracker", "lensbuildtracker.db");
    }
}
