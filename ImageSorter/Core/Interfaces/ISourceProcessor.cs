using ImageSorter.Core.Models;

namespace ImageSorter.Core.Interfaces;

public interface ISourceProcessor
{
    Task ProcessAsync(IReadOnlyCollection<SourceItem> sourceItems, CancellationToken cancellationToken);
}
