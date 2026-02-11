using ImageSorter.Core.Interfaces;
using ImageSorter.Core.Models;

namespace ImageSorter.Application;

public sealed class ExifSourceProcessor(
    IExifReader exifReader,
    IReverseGeocoder reverseGeocoder,
    IArchiveImageExtractor archiveImageExtractor,
    IPhotoOrganizer photoOrganizer) : ISourceProcessor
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

            await ProcessFileImageAsync(item, cancellationToken);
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
            await ProcessArchiveImageAsync(sourceLabel, entry, stream, cancellationToken);
        }
    }

    private async Task ProcessFileImageAsync(SourceItem imageItem, CancellationToken cancellationToken)
    {
        if (!exifReader.TryRead(imageItem.FullPath, out var exif))
        {
            Console.WriteLine($"[exif] brak metadanych: {imageItem.FullPath}");
            return;
        }

        var resolvedLocation = await ResolveLocationAsync(exif, cancellationToken);
        await PrintResolvedMetadataAsync(imageItem.FullPath, exif, resolvedLocation);
        await photoOrganizer.OrganizeFromFileAsync(
            imageItem.FullPath,
            imageItem.RelativeDirectory,
            exif,
            resolvedLocation,
            cancellationToken);
    }

    private async Task ProcessArchiveImageAsync(
        string sourceLabel,
        ArchiveImageEntry archiveEntry,
        Stream imageStream,
        CancellationToken cancellationToken)
    {
        if (!exifReader.TryRead(imageStream, out var exif))
        {
            Console.WriteLine($"[exif] brak metadanych: {sourceLabel}");
            return;
        }

        var resolvedLocation = await ResolveLocationAsync(exif, cancellationToken);
        await PrintResolvedMetadataAsync(sourceLabel, exif, resolvedLocation);
        await photoOrganizer.OrganizeFromMemoryAsync(
            archiveEntry.Content,
            Path.GetFileName(archiveEntry.EntryPath),
            archiveEntry.RelativeDirectory,
            exif,
            resolvedLocation,
            cancellationToken);
    }

    private async Task<ResolvedLocation?> ResolveLocationAsync(ExifData exif, CancellationToken cancellationToken)
    {
        if (exif.Latitude is not null && exif.Longitude is not null)
        {
            return await reverseGeocoder.ResolveAsync(exif.Latitude.Value, exif.Longitude.Value, cancellationToken);
        }

        return null;
    }

    private static Task PrintResolvedMetadataAsync(string sourceLabel, ExifData exif, ResolvedLocation? location)
    {
        var dateText = exif.TakenAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "brak";
        var gpsText = exif.Latitude is not null && exif.Longitude is not null
            ? $"{exif.Latitude:F6}, {exif.Longitude:F6}"
            : "brak";
        var locationText = location is null ? "brak" : $"{location.Country}/{location.Locality}";

        Console.WriteLine($"[exif] {sourceLabel} | data={dateText} | gps={gpsText} | lokacja={locationText}");
        return Task.CompletedTask;
    }
}
