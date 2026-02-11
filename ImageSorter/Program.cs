using ImageSorter.Application;
using ImageSorter.Configuration;
using ImageSorter.Core.Interfaces;
using ImageSorter.Infrastructure.Scanning;
using ImageSorter.Infrastructure.Watching;

var options = SorterOptions.FromArgs(args);
Directory.CreateDirectory(options.SourceRoot);
Directory.CreateDirectory(options.OutputRoot);

ISourceScanner scanner = new SourceScanner(options);
ISourceProcessor processor = new NoOpSourceProcessor();
IWatchService watchService = new RecursiveWatchService(options);

var app = new SorterApplication(scanner, processor, watchService, options);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cts.Cancel();
};

await app.RunAsync(cts.Token);

internal sealed class NoOpSourceProcessor : ISourceProcessor
{
    public Task ProcessAsync(IReadOnlyCollection<string> sourcePaths, CancellationToken cancellationToken)
    {
        foreach (var path in sourcePaths.OrderBy(path => path))
        {
            Console.WriteLine($"[scan] znaleziono: {path}");
        }

        return Task.CompletedTask;
    }
}
