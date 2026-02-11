using ImageSorter.Core.Interfaces;
using ImageSorter.Core.Models;

namespace ImageSorter.Application;

public sealed class ExifSourceProcessor(
    IExifReader exifReader,
    IReverseGeocoder reverseGeocoder,
    IArchiveImageExtractor archiveImageExtractor) : ISourceProcessor
{
    public async Task ProcessAsync(IReadOnlyCollection<SourceItem> sourceItems, CancellationToken cancellationToken)
    {
        foreach (var item in sourceItems.OrderBy(item => item.FullPath))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (item.Kind is not SourceKind.Image)
            {
                await ProcessArchiveAsync(item, cancellationToken);
                continue;
            }

            await ProcessImageAsync(item.FullPath, item.FullPath, cancellationToken);
        }
    }

    private async Task ProcessArchiveAsync(SourceItem archiveItem, CancellationToken cancellationToken)
    {
        var archiveEntries = archiveImageExtractor.Extract(archiveItem);
        if (archiveEntries.Count == 0)
        {
            Console.WriteLine($"[archive] brak obslugiwanych zdjec: {archiveItem.FullPath}");
            return;
        }

        foreach (var entry in archiveEntries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var stream = new MemoryStream(entry.Content, writable: false);
            var sourceLabel = $"{entry.ArchivePath}::{entry.EntryPath}";
            await ProcessImageAsync(sourceLabel, stream, cancellationToken);
        }
    }

    private async Task ProcessImageAsync(string sourceLabel, string imagePath, CancellationToken cancellationToken)
    {
        if (!exifReader.TryRead(imagePath, out var exif))
        {
            Console.WriteLine($"[exif] brak metadanych: {sourceLabel}");
            return;
        }

        await PrintResolvedMetadataAsync(sourceLabel, exif, cancellationToken);
    }

    private async Task ProcessImageAsync(string sourceLabel, Stream imageStream, CancellationToken cancellationToken)
    {
        if (!exifReader.TryRead(imageStream, out var exif))
        {
            Console.WriteLine($"[exif] brak metadanych: {sourceLabel}");
            return;
        }

        await PrintResolvedMetadataAsync(sourceLabel, exif, cancellationToken);
    }

    private async Task PrintResolvedMetadataAsync(string sourceLabel, ExifData exif, CancellationToken cancellationToken)
    {
        var dateText = exif.TakenAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "brak";
        var gpsText = exif.Latitude is not null && exif.Longitude is not null
            ? $"{exif.Latitude:F6}, {exif.Longitude:F6}"
            : "brak";
        var locationText = "brak";
        if (exif.Latitude is not null && exif.Longitude is not null)
        {
            var location = await reverseGeocoder.ResolveAsync(exif.Latitude.Value, exif.Longitude.Value, cancellationToken);
            if (location is not null)
            {
                locationText = $"{location.Country}/{location.Locality}";
            }
        }

        Console.WriteLine($"[exif] {sourceLabel} | data={dateText} | gps={gpsText} | lokacja={locationText}");
    }
}
