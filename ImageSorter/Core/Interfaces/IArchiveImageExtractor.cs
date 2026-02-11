using ImageSorter.Core.Models;

namespace ImageSorter.Core.Interfaces;

public interface IArchiveImageExtractor
{
    IReadOnlyCollection<ArchiveImageEntry> Extract(SourceItem archiveItem);
}
