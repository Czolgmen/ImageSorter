using ImageSorter.Configuration;
using ImageSorter.Core.Interfaces;

namespace ImageSorter.Infrastructure.Watching;

public sealed class RecursiveWatchService(SorterOptions options) : IWatchService
{
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly object _sync = new();
    private Action<string>? _onSourceChanged;

    public void Start(Action<string> onSourceChanged)
    {
        _onSourceChanged = onSourceChanged;
        EnsureDirectoryWatchers(options.SourceRoot);
    }

    public void Dispose()
    {
        lock (_sync)
        {
            foreach (var watcher in _watchers)
            {
                watcher.Dispose();
            }

            _watchers.Clear();
        }
    }

    private void EnsureDirectoryWatchers(string rootDirectory)
    {
        if (!Directory.Exists(rootDirectory))
        {
            return;
        }

        AddWatcher(rootDirectory);
    }

    private void AddWatcher(string directory)
    {
        var watcher = new FileSystemWatcher(directory)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime | NotifyFilters.Size,
            Filter = "*.*",
            EnableRaisingEvents = true
        };

        watcher.Created += (_, args) => TryHandleChange(args.FullPath);
        watcher.Changed += (_, args) => TryHandleChange(args.FullPath);
        watcher.Renamed += (_, args) => TryHandleChange(args.FullPath);

        lock (_sync)
        {
            _watchers.Add(watcher);
        }
    }

    private void TryHandleChange(string fullPath)
    {
        if (Directory.Exists(fullPath))
        {
            return;
        }

        if (IsInsideOutputRoot(fullPath))
        {
            return;
        }

        _onSourceChanged?.Invoke(fullPath);
    }

    private bool IsInsideOutputRoot(string fullPath)
    {
        var outputRoot = EnsureTrailingSeparator(options.OutputRoot);
        var target = EnsureTrailingSeparator(fullPath);
        return target.StartsWith(outputRoot, StringComparison.OrdinalIgnoreCase);
    }

    private static string EnsureTrailingSeparator(string path)
    {
        var normalized = Path.GetFullPath(path);
        if (normalized.EndsWith(Path.DirectorySeparatorChar) || normalized.EndsWith(Path.AltDirectorySeparatorChar))
        {
            return normalized;
        }

        return normalized + Path.DirectorySeparatorChar;
    }
}
