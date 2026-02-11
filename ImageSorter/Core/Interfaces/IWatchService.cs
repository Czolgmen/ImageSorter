namespace ImageSorter.Core.Interfaces;

public interface IWatchService : IDisposable
{
    void Start(Action<string> onSourceChanged);
}
