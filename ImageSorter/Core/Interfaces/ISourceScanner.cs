using ImageSorter.Core.Models;

namespace ImageSorter.Core.Interfaces;

public interface ISourceScanner
{
    IReadOnlyCollection<SourceItem> Scan();
}
