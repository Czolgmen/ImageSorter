namespace ImageSorter.Configuration;

public sealed record SorterOptions(
    string SourceRoot,
    string OutputRoot,
    bool ScanOnStart,
    bool IncludeArchives,
    bool PreserveSourceSubdirectories)
{
    public static SorterOptions FromArgs(string[] args)
    {
        var positionalArgs = args.Where(arg => !arg.StartsWith("--", StringComparison.Ordinal)).ToArray();
        var source = positionalArgs.Length > 0 ? positionalArgs[0] : Path.Combine(Environment.CurrentDirectory, "input");
        var output = positionalArgs.Length > 1 ? positionalArgs[1] : Path.Combine(Environment.CurrentDirectory, "sorted");
        var scanOnStart = !args.Contains("--no-initial-scan", StringComparer.OrdinalIgnoreCase);
        var includeArchives = !args.Contains("--no-archives", StringComparer.OrdinalIgnoreCase);
        var preserveSourceSubdirectories = args.Contains("--preserve-subdirectories", StringComparer.OrdinalIgnoreCase);

        return new SorterOptions(
            Path.GetFullPath(source),
            Path.GetFullPath(output),
            scanOnStart,
            includeArchives,
            preserveSourceSubdirectories);
    }
}
