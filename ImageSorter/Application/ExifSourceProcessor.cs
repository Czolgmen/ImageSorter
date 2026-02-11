using ImageSorter.Core.Interfaces;
using ImageSorter.Core.Models;

namespace ImageSorter.Application;

public sealed class ExifSourceProcessor(IExifReader exifReader) : ISourceProcessor
{
    public Task ProcessAsync(IReadOnlyCollection<SourceItem> sourceItems, CancellationToken cancellationToken)
    {
        foreach (var item in sourceItems.OrderBy(item => item.FullPath))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (item.Kind is not SourceKind.Image)
            {
                Console.WriteLine($"[scan] pominieto (na tym etapie): {item.FullPath}");
                continue;
            }

            if (!exifReader.TryRead(item.FullPath, out var exif))
            {
                Console.WriteLine($"[exif] brak metadanych: {item.FullPath}");
                continue;
            }

            var dateText = exif.TakenAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "brak";
            var gpsText = exif.Latitude is not null && exif.Longitude is not null
                ? $"{exif.Latitude:F6}, {exif.Longitude:F6}"
                : "brak";
            Console.WriteLine($"[exif] {item.FullPath} | data={dateText} | gps={gpsText}");
        }

        return Task.CompletedTask;
    }
}
