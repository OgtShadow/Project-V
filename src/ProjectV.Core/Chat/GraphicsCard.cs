using System.Net.Http.Json;
using System.Text.Json;

namespace ProjectV.Core.Chat;

/// <summary>Takes the model out of the memory of the graphics card, e.g. before a game. Ollama loads it again when V needs it.</summary>
public sealed class GraphicsCard(CoreSettings settings) : IDisposable
{
    private readonly HttpClient _http = new() { BaseAddress = settings.OllamaUrl, Timeout = TimeSpan.FromSeconds(20) };

    /// <returns>Null when Ollama does not answer.</returns>
    public async Task<bool?> IsUsedAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await FindAsync(cancellationToken);
        }
        catch (Exception ex) when (IsProblem(ex, cancellationToken))
        {
            return null;
        }
    }

    private async Task<bool> FindAsync(CancellationToken cancellationToken)
    {
        var loaded = await _http.GetFromJsonAsync<JsonElement>("/api/ps", cancellationToken);
        return loaded.GetProperty("models").EnumerateArray().Any(m => m.GetProperty("name").GetString() == settings.Model);
    }

    private static bool IsProblem(Exception ex, CancellationToken cancellationToken) =>
        ex is HttpRequestException or JsonException or KeyNotFoundException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    public async Task<string> ReleaseAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (!await FindAsync(cancellationToken))
                return "Modelu V nie ma teraz w pamięci karty.";

            using var response = await _http.PostAsJsonAsync("/api/generate", new { model = settings.Model, keep_alive = 0 }, cancellationToken);
            response.EnsureSuccessStatusCode();
            return "Karta jest wolna. Model wczyta się przy następnym poleceniu, więc ta odpowiedź potrwa dłużej.";
        }
        catch (Exception ex) when (IsProblem(ex, cancellationToken))
        {
            return "Ollama nie odpowiada, więc nie wiem, czy karta jest wolna.";
        }
    }

    public void Dispose() => _http.Dispose();
}
