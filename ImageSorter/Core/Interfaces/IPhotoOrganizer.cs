using ImageSorter.Core.Models;

namespace ImageSorter.Core.Interfaces;

public interface IPhotoOrganizer
{
    Task OrganizeFromFileAsync(
        string sourcePath,
        string relativeDirectory,
        ExifData exifData,
        ResolvedLocation? location,
        CancellationToken cancellationToken);

    Task OrganizeFromMemoryAsync(
        byte[] content,
        string originalFileName,
        string relativeDirectory,
        ExifData exifData,
        ResolvedLocation? location,
        CancellationToken cancellationToken);
}
