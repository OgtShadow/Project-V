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
            return (await FindAsync(cancellationToken)).Count > 0;
        }
        catch (Exception ex) when (IsProblem(ex, cancellationToken))
        {
            return null;
        }
    }

    /// <returns>Names of the models of V that are loaded.</returns>
    private async Task<List<string>> FindAsync(CancellationToken cancellationToken)
    {
        var loaded = await _http.GetFromJsonAsync<JsonElement>("/api/ps", cancellationToken);
        return loaded.GetProperty("models").EnumerateArray().Select(m => m.GetProperty("name").GetString()!).Where(name => name == settings.Model || name == settings.Lean.Model).ToList();
    }

    private static bool IsProblem(Exception ex, CancellationToken cancellationToken) =>
        ex is HttpRequestException or JsonException or KeyNotFoundException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    public async Task<string> ReleaseAsync(CancellationToken cancellationToken)
    {
        try
        {
            var loaded = await FindAsync(cancellationToken);
            if (loaded.Count == 0)
                return "Modelu V nie ma teraz w pamięci karty.";

            foreach (var model in loaded)
            {
                using var response = await _http.PostAsJsonAsync("/api/generate", new { model, keep_alive = 0 }, cancellationToken);
                response.EnsureSuccessStatusCode();
            }
            return "Karta jest wolna. Model wczyta się przy następnym poleceniu, więc ta odpowiedź potrwa dłużej.";
        }
        catch (Exception ex) when (IsProblem(ex, cancellationToken))
        {
            return "Ollama nie odpowiada, więc nie wiem, czy karta jest wolna.";
        }
    }

    public void Dispose() => _http.Dispose();
}
