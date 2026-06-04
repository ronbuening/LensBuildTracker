namespace LensTracker.Cli;

public sealed record ScanCommandOptions(string StagingFolderPath, string DatabasePath)
{
    public static bool TryParse(
        string[] args,
        DefaultDatabasePathResolver databasePathResolver,
        out ScanCommandOptions options,
        out string error)
    {
        options = new ScanCommandOptions(string.Empty, string.Empty);
        error = string.Empty;

        if (args.Length == 0)
        {
            error = "Missing command.";
            return false;
        }

        if (!string.Equals(args[0], "scan", StringComparison.OrdinalIgnoreCase))
        {
            error = $"Unknown command: {args[0]}";
            return false;
        }

        string? stagingFolderPath = null;
        string? databasePath = null;

        for (var index = 1; index < args.Length; index++)
        {
            var argument = args[index];
            if (string.Equals(argument, "--db", StringComparison.Ordinal))
            {
                if (databasePath is not null)
                {
                    error = "Database path was specified more than once.";
                    return false;
                }

                if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
                {
                    error = "Missing database path after --db.";
                    return false;
                }

                databasePath = args[++index];
                continue;
            }

            if (argument.StartsWith("--", StringComparison.Ordinal))
            {
                error = $"Unknown option: {argument}";
                return false;
            }

            if (stagingFolderPath is not null)
            {
                error = $"Unexpected argument: {argument}";
                return false;
            }

            stagingFolderPath = argument;
        }

        if (string.IsNullOrWhiteSpace(stagingFolderPath))
        {
            error = "Missing staging folder path.";
            return false;
        }

        options = new ScanCommandOptions(
            Path.GetFullPath(stagingFolderPath),
            Path.GetFullPath(databasePath ?? databasePathResolver.Resolve()));
        return true;
    }
}
