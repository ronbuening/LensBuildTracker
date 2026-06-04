using LensTracker.Core.Scanning;
using LensTracker.Store;

namespace LensTracker.Cli;

public sealed class ScanCommandRunner
{
    private readonly DiagnosticReportWriter reportWriter;

    public ScanCommandRunner(DiagnosticReportWriter reportWriter)
    {
        this.reportWriter = reportWriter;
    }

    public void Run(ScanCommandOptions options, TextWriter output)
    {
        var connectionFactory = new SqliteConnectionFactory(options.DatabasePath);
        new MigrationRunner(connectionFactory).ApplyMigrations();

        var scanResult = new StagingFolderScanner().Scan(options.StagingFolderPath);
        new LensRepository(connectionFactory).SaveScanResult(scanResult);

        var trackedFiles = new FileRepository(connectionFactory)
            .ListTrackedFiles(scanResult.RootPath, includeMissing: true);

        reportWriter.Write(scanResult, trackedFiles, options.DatabasePath, output);
    }
}
