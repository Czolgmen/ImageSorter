using ImageSorter.Configuration;
using ImageSorter.Core.Interfaces;
using ImageSorter.Core.Models;

namespace ImageSorter.Infrastructure.Scanning;

public sealed class SourceScanner(SorterOptions options) : ISourceScanner
{
    private static readonly HashSet<string> SupportedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".tif", ".tiff", ".heic", ".webp"
    };

    public IReadOnlyCollection<SourceItem> Scan()
    {
        if (!Directory.Exists(options.SourceRoot))
        {
            return [];
        }

        return Resolve(Directory.EnumerateFiles(options.SourceRoot, "*", SearchOption.AllDirectories));
    }

    public IReadOnlyCollection<SourceItem> Resolve(IEnumerable<string> fullPaths)
    {
        var result = new List<SourceItem>();

        foreach (var path in fullPaths)
        {
            var fullPath = Path.GetFullPath(path);
            if (IsInsideOutputRoot(fullPath))
            {
                continue;
            }

            var kind = DetectKind(fullPath);
            if (kind is null)
            {
                continue;
            }

            var directory = Path.GetDirectoryName(fullPath) ?? options.SourceRoot;
            var relativeDirectory = Path.GetRelativePath(options.SourceRoot, directory);
            result.Add(new SourceItem(fullPath, relativeDirectory, kind.Value));
        }

        return result;
    }

    private SourceKind? DetectKind(string path)
    {
        var ext = Path.GetExtension(path);
        if (SupportedImageExtensions.Contains(ext))
        {
            return SourceKind.Image;
        }

        if (!options.IncludeArchives)
        {
            return null;
        }

        if (ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return SourceKind.ZipArchive;
        }

        if (ext.Equals(".tar", StringComparison.OrdinalIgnoreCase))
        {
            return SourceKind.TarArchive;
        }

        return null;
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
