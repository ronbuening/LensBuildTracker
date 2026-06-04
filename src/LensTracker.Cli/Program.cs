using LensTracker.Cli;

return new CliApplication(
    Console.Out,
    Console.Error,
    new DefaultDatabasePathResolver())
    .Run(args);
