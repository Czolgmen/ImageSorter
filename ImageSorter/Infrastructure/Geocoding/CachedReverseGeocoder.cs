using System.Globalization;
using ImageSorter.Core.Interfaces;
using ImageSorter.Core.Models;

namespace ImageSorter.Infrastructure.Geocoding;

public sealed class CachedReverseGeocoder(IReverseGeocoder innerGeocoder) : IReverseGeocoder
{
    private readonly Dictionary<string, ResolvedLocation?> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task<ResolvedLocation?> ResolveAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        var key = BuildCacheKey(latitude, longitude);
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_cache.TryGetValue(key, out var location))
            {
                return location;
            }
        }
        finally
        {
            _lock.Release();
        }

        var resolved = await innerGeocoder.ResolveAsync(latitude, longitude, cancellationToken);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            _cache[key] = resolved;
        }
        finally
        {
            _lock.Release();
        }

        return resolved;
    }

    private static string BuildCacheKey(double latitude, double longitude)
    {
        return
            $"{Math.Round(latitude, 4).ToString("F4", CultureInfo.InvariantCulture)}:" +
            $"{Math.Round(longitude, 4).ToString("F4", CultureInfo.InvariantCulture)}";
    }
}
