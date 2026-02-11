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

        var paths = Directory.EnumerateFiles(options.SourceRoot, "*", SearchOption.AllDirectories);
        var result = new List<SourceItem>();

        foreach (var path in paths)
        {
            var kind = DetectKind(path);
            if (kind is null)
            {
                continue;
            }

            var directory = Path.GetDirectoryName(path) ?? options.SourceRoot;
            var relativeDirectory = Path.GetRelativePath(options.SourceRoot, directory);
            result.Add(new SourceItem(path, relativeDirectory, kind.Value));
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
}
