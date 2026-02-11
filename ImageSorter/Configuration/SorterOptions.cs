namespace ImageSorter.Configuration;

public sealed record SorterOptions(
    string SourceRoot,
    string OutputRoot,
    bool ScanOnStart,
    bool IncludeArchives)
{
    public static SorterOptions FromArgs(string[] args)
    {
        var source = args.Length > 0 ? args[0] : Path.Combine(Environment.CurrentDirectory, "input");
        var output = args.Length > 1 ? args[1] : Path.Combine(Environment.CurrentDirectory, "sorted");
        var scanOnStart = !args.Contains("--no-initial-scan", StringComparer.OrdinalIgnoreCase);
        var includeArchives = args.Contains("--include-archives", StringComparer.OrdinalIgnoreCase);

        return new SorterOptions(
            Path.GetFullPath(source),
            Path.GetFullPath(output),
            scanOnStart,
            includeArchives);
    }
}
