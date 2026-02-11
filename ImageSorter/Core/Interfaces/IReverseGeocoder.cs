using ImageSorter.Core.Models;

namespace ImageSorter.Core.Interfaces;

public interface IReverseGeocoder
{
    Task<ResolvedLocation?> ResolveAsync(double latitude, double longitude, CancellationToken cancellationToken);
}
