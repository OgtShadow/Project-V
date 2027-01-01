using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Weather;

[McpServerToolType]
public sealed class WeatherTools(OpenMeteo weather, ModuleData data)
{
    private const string PlaceFile = "place.json";
    private const string PlaceHelp = "Town in its base form, e.g. Kraków. Leave out when the user did not name any.";

    [McpServerTool(Name = "weather_now"), Description("Tells the weather now and in the next 24 hours: temperature, rain, snow, wind. Also answers whether to take an umbrella or a jacket today.")]
    public Task<CallToolResult> Now([Description(PlaceHelp)] string? place = null, CancellationToken cancellationToken = default) =>
        TellAsync(place, forecast =>
        {
            var now = forecast.Current;
            List<string> lines = [$"Now {Clock(now.Time)}: {Sky(now.Code)}, {Degrees(now.Temperature)}, feels like {Degrees(now.FeelsLike)}, wind {Number(now.Wind)} km/h."];
            var hours = forecast.Hourly;
            // Every third hour is enough for an answer, and the chance of rain is the highest one of the three.
            var start = hours.Time.TakeWhile(t => string.CompareOrdinal(t, now.Time) <= 0).Count();
            for (var i = start; i < Math.Min(start + 24, hours.Time.Count); i += 3)
            {
                var chance = Enumerable.Range(i, 3).Max(h => At(hours.RainChance, h));
                lines.Add($"{(hours.Time[i][..10] == now.Time[..10] ? "Today" : "Tomorrow")} {Clock(hours.Time[i])}: {Sky(At(hours.Code, i))}, {Degrees(At(hours.Temperature, i))}, chance of rain or snow {Number(chance)}%");
            }

            return lines;
        }, cancellationToken);

    [McpServerTool(Name = "weather_forecast"), Description("Tells the weather for the next 7 days, day by day. Use it for tomorrow, the weekend or a day of the week.")]
    public Task<CallToolResult> Forecast([Description(PlaceHelp)] string? place = null, CancellationToken cancellationToken = default) =>
        TellAsync(place, forecast => forecast.Daily.Time.Select((day, i) =>
        {
            var days = forecast.Daily;
            var date = DateOnly.Parse(day, CultureInfo.InvariantCulture);
            return $"{(i == 0 ? "Today, " : i == 1 ? "Tomorrow, " : "")}{date.DayOfWeek} {day}: {Sky(At(days.Code, i))}, {Number(At(days.Lowest, i))} to {Degrees(At(days.Highest, i))}, "
                + $"rain or snow {At(days.Rain, i)?.ToString("0.#", CultureInfo.InvariantCulture) ?? "?"} mm with chance {Number(At(days.RainChance, i))}%, wind up to {Number(At(days.Wind, i))} km/h";
        }), cancellationToken);

    [McpServerTool(Name = "weather_place"), Description("Remembers the town of the user, for which the weather is told when they do not name any. Use it when the user says where they live or asks to change or forget that town.")]
    public async Task<CallToolResult> SetPlace(
        [Description("Town in its base form, e.g. Kraków. Empty to forget the remembered one.")] string place = "", CancellationToken cancellationToken = default)
    {
        try
        {
            var before = Usual;
            var after = string.IsNullOrWhiteSpace(place) ? null : await weather.FindAsync(place, cancellationToken);
            if (after == before)
                return ToolResult.Success(after is null ? "No town was remembered." : $"{after} is already remembered.");
            Usual = after;
            return ToolResult.Undoable(after is null ? $"Forgotten: {before}." : $"Remembered: {after}.", new { before, after });
        }
        catch (WeatherException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    [McpServerTool(Name = "weather_restore"), Description("Used only by undo. Do not call it.")]
    public CallToolResult Restore(Place? before = null, Place? after = null)
    {
        if (Usual != after)
            return ToolResult.Error("The remembered town was changed later, so it stays.");
        Usual = before;
        return ToolResult.Success(before is null ? "No town is remembered now." : $"Remembered again: {before}.");
    }

    private Place? Usual
    {
        get => data.Read(PlaceFile) is { } saved ? JsonSerializer.Deserialize<Place?>(saved) : null;
        set => data.Write(PlaceFile, JsonSerializer.Serialize(value));
    }

    private async Task<CallToolResult> TellAsync(string? name, Func<Forecast, IEnumerable<string>> tell, CancellationToken cancellationToken)
    {
        try
        {
            var usual = Usual;
            if (string.IsNullOrWhiteSpace(name) && usual is null)
                return ToolResult.Error("No town is remembered yet. Ask the user for which town, and call this tool again with it.");

            var place = string.IsNullOrWhiteSpace(name) ? usual! : await weather.FindAsync(name, cancellationToken);
            var lines = tell(await weather.ForecastAsync(place, cancellationToken)).ToList();
            if (usual is null)
            {
                Usual = place;
                lines.Add($"{place.Name} is remembered as the town of the user. Say that it can be changed.");
            }

            return ToolResult.Success($"{place}\n{string.Join("\n", lines)}");
        }
        catch (WeatherException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    private static T? At<T>(IReadOnlyList<T?> values, int index) where T : struct => index < values.Count ? values[index] : null;

    private static string Clock(string time) => time.Length >= 16 ? time[11..16] : time;

    private static string Number(double? value) => value is { } v ? ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture) : "?";

    private static string Degrees(double? value) => $"{Number(value)}°C";

    /// <summary>Codes of the World Meteorological Organization.</summary>
    internal static string Sky(int? code) => code switch
    {
        0 => "clear sky",
        1 => "mostly clear",
        2 => "partly cloudy",
        3 => "overcast",
        45 or 48 => "fog",
        51 or 53 or 55 => "drizzle",
        56 or 57 => "freezing drizzle",
        61 => "light rain",
        63 => "rain",
        65 => "heavy rain",
        66 or 67 => "freezing rain",
        71 => "light snow",
        73 or 77 => "snow",
        75 => "heavy snow",
        80 or 81 => "rain showers",
        82 => "violent rain showers",
        85 or 86 => "snow showers",
        95 or 97 => "thunderstorm",
        96 or 99 => "thunderstorm with hail",
        _ => "unknown sky",
    };
}
