using System.Net;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Weather.Tests;

/// <summary>With a pretended service, in the shape from its documentation.</summary>
public sealed class WeatherToolsTests : HttpMessageHandler
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2027, 1, 2, 9, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly string _folder = Directory.CreateTempSubdirectory("projectv-weather-").FullName;
    private readonly Clock _clock = new();
    private readonly List<Uri> _asked = [];
    private Func<Uri, HttpResponseMessage>? _answer;
    private WeatherTools _tools;

    public WeatherToolsTests() => _tools = Start();

    private WeatherTools Start() => new(new OpenMeteo(new HttpClient(this, disposeHandler: false), _clock), new ModuleData(_folder));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            Directory.Delete(_folder, recursive: true);
        base.Dispose(disposing);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        _asked.Add(request.RequestUri!);
        return Task.FromResult((_answer ?? Answer)(request.RequestUri!));
    }

    private static HttpResponseMessage Json(object value) => new() { Content = new StringContent(JsonSerializer.Serialize(value)) };

    private static HttpResponseMessage Answer(Uri address)
    {
        if (address.Host == "geocoding-api.open-meteo.com")
        {
            var query = Uri.UnescapeDataString(address.Query);
            return query.Contains("Kraków") ? Json(new { results = new[] { new { name = "Kraków", latitude = 50.06143, longitude = 19.93658, country = "Polska", admin1 = "Małopolskie" } } })
                : query.Contains("Monako") ? Json(new { results = new[] { new { name = "Monako", latitude = 43.7, longitude = 7.4, country = "Monako" } } })
                : Json(new { generationtime_ms = 0.5 });
        }

        var hours = Enumerable.Range(0, 7 * 24).ToList();
        var days = Enumerable.Range(0, 7).ToList();
        var first = new DateTime(2027, 1, 2);
        return Json(new
        {
            current = new { time = "2027-01-02T10:15", interval = 900, temperature_2m = -0.3, apparent_temperature = -4.6, precipitation = 0.0, weather_code = 71, wind_speed_10m = 12.4 },
            hourly = new
            {
                time = hours.Select(h => first.AddHours(h).ToString("yyyy-MM-ddTHH:mm")),
                temperature_2m = hours.Select(h => h / 10.0),
                precipitation_probability = hours.Select(h => h == 12 ? 80 : 5),
                weather_code = hours.Select(_ => 3),
            },
            daily = new
            {
                time = days.Select(d => first.AddDays(d).ToString("yyyy-MM-dd")),
                weather_code = days.Select(d => d == 1 ? 63 : 0),
                temperature_2m_max = days.Select(d => d + 1.6),
                temperature_2m_min = days.Select(d => d - 5.2),
                precipitation_sum = days.Select(d => d == 1 ? 7.3 : 0),
                precipitation_probability_max = days.Select(d => d == 6 ? (int?)null : 90),
                wind_speed_10m_max = days.Select(_ => 31.9),
            },
        });
    }

    private static string Text(CallToolResult result) => ((TextContentBlock)result.Content[0]).Text;

    private static string Ok(CallToolResult result)
    {
        Assert.False(result.IsError ?? false, Text(result));
        return Text(result);
    }

    private static string Wrong(CallToolResult result)
    {
        Assert.True(result.IsError, Text(result));
        return Text(result);
    }

    private async Task UndoAsync(CallToolResult result, Action<CallToolResult> check)
    {
        var change = JsonSerializer.SerializeToElement(result.Meta!).EnumerateObject().Single().Value;
        Place? Read(string name) => change.TryGetProperty(name, out var place) ? place.Deserialize<Place?>(JsonSerializerOptions.Web) : null;
        check(_tools.Restore(Read("before"), Read("after")));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Tells_the_weather_now_and_later()
    {
        var lines = Ok(await _tools.Now("Kraków")).Split('\n');
        Assert.Equal("Kraków (Małopolskie, Polska)", lines[0]);
        Assert.Equal("Now 10:15: light snow, 0°C, feels like -5°C, wind 12 km/h.", lines[1]);
        Assert.Equal("Today 11:00: overcast, 1°C, chance of rain or snow 80%", lines[2]);
        Assert.Equal("Tomorrow 08:00: overcast, 3°C, chance of rain or snow 5%", lines[9]);
        Assert.Contains("remembered", lines[10]);
        Assert.Equal(11, lines.Length);
    }

    [Fact]
    public async Task Tells_the_forecast_day_by_day()
    {
        var lines = Ok(await _tools.Forecast("Kraków")).Split('\n');
        Assert.Equal("Tomorrow, Sunday 2027-01-03: rain, -4 to 3°C, rain or snow 7.3 mm with chance 90%, wind up to 32 km/h", lines[2]);
        Assert.Contains("Friday 2027-01-08: clear sky", lines[7]);
        Assert.Contains("chance ?%", lines[7]);
    }

    [Fact]
    public async Task Sends_only_the_place_and_asks_once_in_half_an_hour()
    {
        Ok(await _tools.Now("Kraków"));
        Ok(await _tools.Forecast("kraków"));
        Ok(await _tools.Now());
        Assert.Equal(["geocoding-api.open-meteo.com", "api.open-meteo.com"], _asked.Select(a => a.Host));
        Assert.All(_asked, a => Assert.Equal("https", a.Scheme));
        Assert.Contains("latitude=50.06143&longitude=19.93658&", _asked[1].Query);

        _clock.Now += TimeSpan.FromMinutes(31);
        Ok(await _tools.Now());
        Assert.Equal(3, _asked.Count);
    }

    [Fact]
    public async Task Remembers_the_first_town_and_keeps_it_until_changed()
    {
        Assert.Contains("Ask the user", Wrong(await _tools.Now()));
        Assert.Empty(_asked);

        Ok(await _tools.Now("Kraków"));
        Assert.DoesNotContain("remembered", Ok(await _tools.Now("Monako")));
        _tools = Start();
        Assert.StartsWith("Kraków", Ok(await _tools.Now()));

        var changed = await _tools.SetPlace("Monako");
        Assert.Equal("Remembered: Monako (Monako).", Ok(changed));
        Assert.Null((await _tools.SetPlace("Monako")).Meta);
        await UndoAsync(changed, r => Ok(r));
        Assert.StartsWith("Kraków", Ok(await _tools.Now()));

        var forgotten = await _tools.SetPlace();
        Wrong(await _tools.Now());
        await UndoAsync(forgotten, r => Ok(r));
        Assert.StartsWith("Kraków", Ok(await _tools.Now()));
        await UndoAsync(changed, r => Wrong(r)); // it is not Monako any more
    }

    [Fact]
    public async Task Says_what_went_wrong()
    {
        Assert.Contains("no place called Krakowie", Wrong(await _tools.Now("Krakowie")));
        Wrong(await _tools.Now("x"));
        Wrong(await _tools.Now(new string('x', 200)));
        Wrong(await _tools.SetPlace("Nibylandia"));

        _answer = _ => throw new HttpRequestException("no such host");
        Assert.Contains("internet", Wrong(await _tools.Now("Kraków")));
        _answer = _ => throw new TaskCanceledException();
        Assert.Contains("internet", Wrong(await _tools.Now("Kraków")));
        _answer = _ => new(HttpStatusCode.TooManyRequests);
        Assert.Contains("429", Wrong(await _tools.Now("Kraków")));
        _answer = _ => new() { Content = new StringContent("<html>") };
        Assert.Contains("cannot be read", Wrong(await _tools.Now("Kraków")));
        _answer = a => a.Host.StartsWith("geo") ? Answer(a) : Json(new { latitude = 1 });
        Assert.Contains("without the weather", Wrong(await _tools.Now("Kraków")));

        // Nothing wrong was kept.
        _answer = null;
        Ok(await _tools.Now("Kraków"));
    }
}
