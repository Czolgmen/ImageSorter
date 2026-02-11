namespace ImageSorter.Core.Interfaces;

public interface ISourceProcessor
{
    Task ProcessAsync(IReadOnlyCollection<string> sourcePaths, CancellationToken cancellationToken);
}
