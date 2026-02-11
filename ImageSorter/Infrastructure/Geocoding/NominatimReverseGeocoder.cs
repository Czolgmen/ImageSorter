using System.Globalization;
using System.Text.Json;
using ImageSorter.Core.Interfaces;
using ImageSorter.Core.Models;

namespace ImageSorter.Infrastructure.Geocoding;

public sealed class NominatimReverseGeocoder(HttpClient httpClient) : IReverseGeocoder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<ResolvedLocation?> ResolveAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        var url =
            $"https://nominatim.openstreetmap.org/reverse?format=jsonv2&lat={latitude.ToString(CultureInfo.InvariantCulture)}&lon={longitude.ToString(CultureInfo.InvariantCulture)}&zoom=18&addressdetails=1";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("User-Agent", "ImageSorter/0.1 (contact: local-dev)");
        request.Headers.TryAddWithoutValidation("Accept-Language", "pl,en");

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var payload = await JsonSerializer.DeserializeAsync<NominatimResponse>(stream, JsonOptions, cancellationToken);
            if (payload?.Address is null)
            {
                return null;
            }

            var country = payload.Address.Country?.Trim();
            if (string.IsNullOrWhiteSpace(country))
            {
                return null;
            }

            var locality = FirstNotEmpty(
                payload.Address.City,
                payload.Address.Town,
                payload.Address.Village,
                payload.Address.Municipality,
                payload.Address.County,
                payload.Address.State,
                payload.Address.Region);

            return new ResolvedLocation(country, locality ?? "Nieznana miejscowosc");
        }
        catch (TaskCanceledException)
        {
            return null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? FirstNotEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private sealed class NominatimResponse
    {
        public AddressDto? Address { get; init; }
    }

    private sealed class AddressDto
    {
        public string? Country { get; init; }
        public string? City { get; init; }
        public string? Town { get; init; }
        public string? Village { get; init; }
        public string? Municipality { get; init; }
        public string? County { get; init; }
        public string? State { get; init; }
        public string? Region { get; init; }
    }
}
