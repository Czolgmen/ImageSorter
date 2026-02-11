using ImageSorter.Core.Models;

namespace ImageSorter.Core.Interfaces;

public interface IExifReader
{
    bool TryRead(string imagePath, out ExifData exifData);
    bool TryRead(Stream imageStream, out ExifData exifData);
}
