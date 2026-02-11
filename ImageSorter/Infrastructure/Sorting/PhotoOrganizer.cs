using System.Text;
using ImageSorter.Configuration;
using ImageSorter.Core.Interfaces;
using ImageSorter.Core.Models;

namespace ImageSorter.Infrastructure.Sorting;

public sealed class PhotoOrganizer(SorterOptions options) : IPhotoOrganizer
{
    private static readonly HashSet<char> InvalidPathChars = Path.GetInvalidFileNameChars().ToHashSet();

    public Task OrganizeFromFileAsync(
        string sourcePath,
        string relativeDirectory,
        ExifData exifData,
        ResolvedLocation? location,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var fileName = Path.GetFileName(sourcePath);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return Task.CompletedTask;
        }

        var dateDestination = BuildDateDestinationPath(relativeDirectory, fileName, exifData);
        var locationDestination = BuildLocationDestinationPath(relativeDirectory, fileName, location);

        CopyFile(sourcePath, dateDestination);
        CopyFile(sourcePath, locationDestination);
        Console.WriteLine($"[sort] zapisano: {dateDestination}");
        Console.WriteLine($"[sort] zapisano: {locationDestination}");
        return Task.CompletedTask;
    }

    public async Task OrganizeFromMemoryAsync(
        byte[] content,
        string originalFileName,
        string relativeDirectory,
        ExifData exifData,
        ResolvedLocation? location,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var fileName = string.IsNullOrWhiteSpace(originalFileName) ? "image.jpg" : originalFileName;
        var dateDestination = BuildDateDestinationPath(relativeDirectory, fileName, exifData);
        var locationDestination = BuildLocationDestinationPath(relativeDirectory, fileName, location);

        await WriteFileAsync(dateDestination, content, cancellationToken);
        await WriteFileAsync(locationDestination, content, cancellationToken);
        Console.WriteLine($"[sort] zapisano: {dateDestination}");
        Console.WriteLine($"[sort] zapisano: {locationDestination}");
    }

    private string BuildDateDestinationPath(string relativeDirectory, string sourceFileName, ExifData exifData)
    {
        var date = exifData.TakenAt;
        var year = date?.Year.ToString("0000") ?? "nieznany-rok";
        var month = date?.Month.ToString("00") ?? "nieznany-miesiac";
        var day = date?.Day.ToString("00") ?? "nieznany-dzien";

        var root = BuildRootPath("by-date", relativeDirectory, year, month, day);
        return GetUniquePath(root, sourceFileName);
    }

    private string BuildLocationDestinationPath(string relativeDirectory, string sourceFileName, ResolvedLocation? location)
    {
        var country = NormalizePathSegment(location?.Country ?? "Nieznany kraj");
        var locality = NormalizePathSegment(location?.Locality ?? "Nieznana miejscowosc");
        var root = BuildRootPath("by-location", relativeDirectory, country, locality);
        return GetUniquePath(root, sourceFileName);
    }

    private string BuildRootPath(string branch, string relativeDirectory, params string[] trailingSegments)
    {
        var segments = new List<string> { options.OutputRoot, branch };

        if (options.PreserveSourceSubdirectories)
        {
            var sourceDirectory = NormalizeRelativeDirectory(relativeDirectory);
            if (!string.IsNullOrWhiteSpace(sourceDirectory))
            {
                segments.Add(sourceDirectory);
            }
        }

        segments.AddRange(trailingSegments);
        return Path.Combine(segments.ToArray());
    }

    private static string GetUniquePath(string destinationDirectory, string sourceFileName)
    {
        Directory.CreateDirectory(destinationDirectory);
        var safeFileName = NormalizeFileName(sourceFileName);
        var fullPath = Path.Combine(destinationDirectory, safeFileName);
        if (!File.Exists(fullPath))
        {
            return fullPath;
        }

        var fileNameWithoutExtension = Path.GetFileNameWithoutExtension(safeFileName);
        var extension = Path.GetExtension(safeFileName);
        var index = 1;
        while (true)
        {
            var candidate = Path.Combine(destinationDirectory, $"{fileNameWithoutExtension}_{index}{extension}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }

            index++;
        }
    }

    private static void CopyFile(string sourcePath, string destinationPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        File.Copy(sourcePath, destinationPath, overwrite: false);
    }

    private static async Task WriteFileAsync(string destinationPath, byte[] content, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        await File.WriteAllBytesAsync(destinationPath, content, cancellationToken);
    }

    private static string NormalizeRelativeDirectory(string relativeDirectory)
    {
        if (string.IsNullOrWhiteSpace(relativeDirectory) || relativeDirectory == ".")
        {
            return string.Empty;
        }

        var parts = relativeDirectory
            .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Where(part => !string.IsNullOrWhiteSpace(part) && part is not "." and not "..")
            .Select(NormalizePathSegment)
            .Where(part => part.Length > 0)
            .ToArray();

        return parts.Length == 0 ? string.Empty : Path.Combine(parts);
    }

    private static string NormalizeFileName(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        var baseName = Path.GetFileNameWithoutExtension(fileName);
        var safeBase = NormalizePathSegment(baseName);
        var safeExtension = NormalizePathSegment(extension);
        if (!safeExtension.StartsWith('.'))
        {
            safeExtension = $".{safeExtension}";
        }

        return $"{safeBase}{safeExtension}";
    }

    private static string NormalizePathSegment(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "unknown";
        }

        var builder = new StringBuilder(value.Trim().Length);
        foreach (var ch in value.Trim())
        {
            if (ch == '/' || ch == '\\' || InvalidPathChars.Contains(ch))
            {
                builder.Append('_');
            }
            else
            {
                builder.Append(ch);
            }
        }

        var result = builder.ToString().Trim();
        return string.IsNullOrWhiteSpace(result) ? "unknown" : result;
    }
}
