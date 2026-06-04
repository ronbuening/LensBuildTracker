namespace LensTracker.Cli;

public sealed class CliApplication
{
    private readonly TextWriter output;
    private readonly TextWriter error;
    private readonly DefaultDatabasePathResolver databasePathResolver;

    public CliApplication(
        TextWriter output,
        TextWriter error,
        DefaultDatabasePathResolver databasePathResolver)
    {
        this.output = output;
        this.error = error;
        this.databasePathResolver = databasePathResolver;
    }

    public int Run(string[] args)
    {
        if (!ScanCommandOptions.TryParse(args, databasePathResolver, out var options, out var parseError))
        {
            error.WriteLine(parseError);
            WriteUsage(error);
            return CliExitCodes.InvalidUsage;
        }

        if (!Directory.Exists(options.StagingFolderPath))
        {
            error.WriteLine($"Staging folder does not exist: {options.StagingFolderPath}");
            return CliExitCodes.StagingFolderMissing;
        }

        try
        {
            new ScanCommandRunner(new DiagnosticReportWriter()).Run(options, output);
            return CliExitCodes.Success;
        }
        catch (Exception ex)
        {
            error.WriteLine($"Scan failed: {ex.Message}");
            return CliExitCodes.ScanFailed;
        }
    }

    private static void WriteUsage(TextWriter writer)
    {
        writer.WriteLine("Usage:");
        writer.WriteLine("  LensTracker.Cli scan <staging-folder> [--db <database-path>]");
    }
}
