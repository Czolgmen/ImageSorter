using System.Formats.Tar;
using System.IO.Compression;
using ImageSorter.Core.Interfaces;
using ImageSorter.Core.Models;

namespace ImageSorter.Infrastructure.Archives;

public sealed class ArchiveImageExtractor : IArchiveImageExtractor
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".tif", ".tiff"
    };

    public IReadOnlyCollection<ArchiveImageEntry> Extract(SourceItem archiveItem)
    {
        return archiveItem.Kind switch
        {
            SourceKind.ZipArchive => ExtractFromZip(archiveItem),
            SourceKind.TarArchive => ExtractFromTar(archiveItem),
            _ => []
        };
    }

    private static IReadOnlyCollection<ArchiveImageEntry> ExtractFromZip(SourceItem archiveItem)
    {
        try
        {
            using var stream = File.OpenRead(archiveItem.FullPath);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
            var result = new List<ArchiveImageEntry>();

            foreach (var entry in archive.Entries)
            {
                if (entry.Length <= 0 || string.IsNullOrWhiteSpace(entry.Name) || !IsImage(entry.FullName))
                {
                    continue;
                }

                using var entryStream = entry.Open();
                using var buffer = new MemoryStream();
                entryStream.CopyTo(buffer);
                result.Add(new ArchiveImageEntry(
                    archiveItem.FullPath,
                    entry.FullName,
                    BuildRelativeDirectory(archiveItem.RelativeDirectory, entry.FullName),
                    buffer.ToArray()));
            }

            return result;
        }
        catch (InvalidDataException)
        {
            return [];
        }
        catch (IOException)
        {
            return [];
        }
    }

    private static IReadOnlyCollection<ArchiveImageEntry> ExtractFromTar(SourceItem archiveItem)
    {
        try
        {
            using var stream = File.OpenRead(archiveItem.FullPath);
            using var reader = new TarReader(stream, leaveOpen: false);
            var result = new List<ArchiveImageEntry>();

            TarEntry? entry;
            while ((entry = reader.GetNextEntry(copyData: false)) is not null)
            {
                if (entry.EntryType is not TarEntryType.RegularFile || entry.DataStream is null || !IsImage(entry.Name))
                {
                    continue;
                }

                using var buffer = new MemoryStream();
                entry.DataStream.CopyTo(buffer);
                result.Add(new ArchiveImageEntry(
                    archiveItem.FullPath,
                    entry.Name,
                    BuildRelativeDirectory(archiveItem.RelativeDirectory, entry.Name),
                    buffer.ToArray()));
            }

            return result;
        }
        catch (InvalidDataException)
        {
            return [];
        }
        catch (IOException)
        {
            return [];
        }
    }

    private static bool IsImage(string path)
    {
        var ext = Path.GetExtension(path);
        return ImageExtensions.Contains(ext);
    }

    private static string BuildRelativeDirectory(string sourceRelativeDirectory, string entryPath)
    {
        var normalized = entryPath.Replace('\\', '/');
        var slashIndex = normalized.LastIndexOf('/');
        var entryDirectory = slashIndex >= 0 ? normalized[..slashIndex] : string.Empty;

        return string.IsNullOrWhiteSpace(entryDirectory)
            ? sourceRelativeDirectory
            : Path.Combine(sourceRelativeDirectory, entryDirectory.Replace('/', Path.DirectorySeparatorChar));
    }
}
