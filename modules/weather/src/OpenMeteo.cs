using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProjectV.Modules.Weather;

/// <summary>The reason is written for the model, which explains it to the user.</summary>
public sealed class WeatherException(string message) : Exception(message);

/// <param name="Region">With the country, because many places have the same name.</param>
public sealed record Place(string Name, string Region, double Latitude, double Longitude)
{
    public override string ToString() => Region.Length == 0 ? Name : $"{Name} ({Region})";
}

public sealed record Now(
    string Time,
    [property: JsonPropertyName("temperature_2m")] double? Temperature,
    [property: JsonPropertyName("apparent_temperature")] double? FeelsLike,
    double? Precipitation,
    [property: JsonPropertyName("weather_code")] int? Code,
    [property: JsonPropertyName("wind_speed_10m")] double? Wind);

public sealed record Hours(
    IReadOnlyList<string> Time,
    [property: JsonPropertyName("temperature_2m")] IReadOnlyList<double?> Temperature,
    [property: JsonPropertyName("precipitation_probability")] IReadOnlyList<double?> RainChance,
    [property: JsonPropertyName("weather_code")] IReadOnlyList<int?> Code);

public sealed record Days(
    IReadOnlyList<string> Time,
    [property: JsonPropertyName("temperature_2m_min")] IReadOnlyList<double?> Lowest,
    [property: JsonPropertyName("temperature_2m_max")] IReadOnlyList<double?> Highest,
    [property: JsonPropertyName("precipitation_sum")] IReadOnlyList<double?> Rain,
    [property: JsonPropertyName("precipitation_probability_max")] IReadOnlyList<double?> RainChance,
    [property: JsonPropertyName("weather_code")] IReadOnlyList<int?> Code,
    [property: JsonPropertyName("wind_speed_10m_max")] IReadOnlyList<double?> Wind);

/// <summary>Times are local for the place, without a zone.</summary>
public sealed record Forecast(Now Current, Hours Hourly, Days Daily);

/// <summary>Free of charge and without a key. Gets only the name of the place and its coordinates.</summary>
public sealed class OpenMeteo(HttpClient http, TimeProvider time)
{
    public const int ForecastDays = 7;

    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(30);
    private static readonly string Query =
        "&current=temperature_2m,apparent_temperature,precipitation,weather_code,wind_speed_10m" +
        "&hourly=temperature_2m,precipitation_probability,weather_code" +
        "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_sum,precipitation_probability_max,wind_speed_10m_max" +
        $"&timezone=auto&forecast_days={ForecastDays}";

    private readonly ConcurrentDictionary<string, Place> _places = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<Place, (DateTimeOffset At, Forecast Forecast)> _forecasts = new();

    public async Task<Place> FindAsync(string name, CancellationToken cancellationToken)
    {
        name = name.Trim();
        if (name.Length is < 2 or > 80)
            throw new WeatherException("Give the name of a town.");
        if (_places.TryGetValue(name, out var known))
            return known;

        var found = await GetAsync<Search>($"https://geocoding-api.open-meteo.com/v1/search?count=1&language=pl&name={Uri.EscapeDataString(name)}", cancellationToken);
        if (found.Results is not [var first, ..])
            throw new WeatherException($"There is no place called {name}. Use the base form of the name, e.g. Warszawa instead of Warszawie.");
        return _places[name] = new(first.Name, string.Join(", ", new[] { first.Admin1, first.Country }.OfType<string>()), first.Latitude, first.Longitude);
    }

    /// <summary>At most one request in half an hour for one place.</summary>
    public async Task<Forecast> ForecastAsync(Place place, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        if (_forecasts.TryGetValue(place, out var last) && now - last.At < Fresh)
            return last.Forecast;

        var at = string.Create(CultureInfo.InvariantCulture, $"latitude={place.Latitude}&longitude={place.Longitude}");
        var forecast = await GetAsync<Forecast>($"https://api.open-meteo.com/v1/forecast?{at}{Query}", cancellationToken);
        if (forecast is not { Current: not null, Hourly.Time.Count: > 0, Daily.Time.Count: > 0 })
            throw new WeatherException("The weather service gave an answer without the weather. Try later.");
        foreach (var old in _forecasts.Where(f => now - f.Value.At >= Fresh))
            _forecasts.TryRemove(old);
        _forecasts[place] = (now, forecast);
        return forecast;
    }

    private async Task<T> GetAsync<T>(string address, CancellationToken cancellationToken)
    {
        try
        {
            return await http.GetFromJsonAsync<T>(address, cancellationToken) ?? throw new JsonException();
        }
        catch (HttpRequestException ex) when (ex.StatusCode is { } status)
        {
            throw new WeatherException($"The weather service refused to answer ({(int)status}). Try later.");
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new WeatherException("There is no connection with the weather service. Probably the internet does not work.");
        }
        catch (JsonException)
        {
            throw new WeatherException("The weather service gave an answer that cannot be read. Try later.");
        }
    }

    private sealed record Search(IReadOnlyList<Found>? Results);

    private sealed record Found(string Name, double Latitude, double Longitude, string? Country, string? Admin1);
}
