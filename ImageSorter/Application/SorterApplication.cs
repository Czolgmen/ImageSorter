using ImageSorter.Configuration;
using ImageSorter.Core.Interfaces;

namespace ImageSorter.Application;

public sealed class SorterApplication(
    ISourceScanner sourceScanner,
    ISourceProcessor sourceProcessor,
    IWatchService watchService,
    SorterOptions options)
{
    private readonly TimeSpan _debounceInterval = TimeSpan.FromMilliseconds(500);
    private readonly HashSet<string> _pendingPaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sync = new();
    private DateTimeOffset _lastTriggeredAt;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine($"[app] monitorowanie katalogu: {options.SourceRoot}");
        Console.WriteLine($"[app] katalog docelowy: {options.OutputRoot}");
        Console.WriteLine(options.PreserveSourceSubdirectories
            ? "[app] tryb wyjscia: z podkatalogami zrodla"
            : "[app] tryb wyjscia: bez podkatalogow zrodla (domyslnie)");

        if (options.ScanOnStart)
        {
            var initialScanItems = sourceScanner.Scan();
            await sourceProcessor.ProcessAsync(initialScanItems, cancellationToken);
        }

        watchService.Start(RegisterChange);
        Console.WriteLine("[app] watcher uruchomiony, Ctrl+C aby zatrzymac.");

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(_debounceInterval, cancellationToken);
                await FlushPendingChangesAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // koniec pracy
        }
        finally
        {
            watchService.Dispose();
        }
    }

    private void RegisterChange(string path)
    {
        lock (_sync)
        {
            _pendingPaths.Add(path);
            _lastTriggeredAt = DateTimeOffset.UtcNow;
        }
    }

    private Task FlushPendingChangesAsync(CancellationToken cancellationToken)
    {
        string[] pending;
        lock (_sync)
        {
            if (_pendingPaths.Count == 0 || DateTimeOffset.UtcNow - _lastTriggeredAt < _debounceInterval)
            {
                return Task.CompletedTask;
            }

            pending = _pendingPaths.ToArray();
            _pendingPaths.Clear();
        }

        var sourceItems = sourceScanner.Resolve(pending);
        return sourceProcessor.ProcessAsync(sourceItems, cancellationToken);
    }
}
