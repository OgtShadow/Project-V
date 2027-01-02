using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.Discord;

/// <summary>
/// The access of V to Discord. It uses PKCE, so the secret of the application is never needed.
/// The key is kept encrypted by Windows for this user. Elsewhere it is not kept at all.
/// </summary>
public sealed class DiscordAccount(ModuleData data, HttpClient http)
{
    private const string ClientFile = "client.txt", KeyFile = "key.bin";

    /// <summary>It has to be on the list in the panel of Discord, but nothing listens there: the code comes through the pipe.</summary>
    private const string Redirect = "http://127.0.0.1";

    public const string ScreenScope = "rpc.screenshare.write", CameraScope = "rpc.video.write";

    private static readonly string[] Basic = ["rpc", "rpc.voice.read", "rpc.voice.write"];

    /// <summary>Discord does not describe these two, so it may refuse them. Then V asks for the rest alone.</summary>
    private static readonly string[] Full = [.. Basic, "rpc.screenshare.read", ScreenScope, "rpc.video.read", CameraScope];

    private sealed record Key(string Client, string Token, DateTimeOffset Until, string? Refresh = null);

    private Key? _key;

    /// <summary>What Discord has allowed.</summary>
    public IReadOnlyList<string> Granted { get; private set; } = [];

    public string? ClientId
    {
        get => data.Read(ClientFile);
        set => data.Write(ClientFile, value!);
    }

    /// <summary>Logs the connection in.</summary>
    /// <param name="mayAsk">Lets Discord show its window to the user. Only when they connect V, because otherwise it could appear over a game.</param>
    public async Task LogInAsync(DiscordPipe pipe, string client, bool mayAsk, CancellationToken cancellationToken)
    {
        _key ??= Load();
        if (_key is { } known && known.Client == client)
        {
            if (known.Until > DateTimeOffset.UtcNow && await TryAsync(pipe, known.Token, cancellationToken))
                return;
            // It ends after a week. A new one comes without a window, unless the user has taken the access back in the settings of Discord.
            if (known.Refresh is not null && await ExchangeAsync(client, new() { ["grant_type"] = "refresh_token", ["refresh_token"] = known.Refresh }, cancellationToken) is (not null, _) renewed
                && await TryAsync(pipe, renewed.Key!.Token, cancellationToken))
            {
                Save(_key = renewed.Key);
                return;
            }
        }

        // Discord may show its window for any question, also for one that should be quiet.
        if (!mayAsk)
            throw new NotConnectedException();
        var verifier = Encode(RandomNumberGenerator.GetBytes(48));
        string code;
        try
        {
            code = await AskAsync(pipe, client, verifier, Full, cancellationToken);
        }
        catch (DiscordException ex) when (ex.Message.Contains("scope", StringComparison.OrdinalIgnoreCase))
        {
            code = await AskAsync(pipe, client, verifier, Basic, cancellationToken); // not when the user has said no
        }

        var (key, problem) = await ExchangeAsync(client, new() { ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = Redirect, ["code_verifier"] = verifier }, cancellationToken);
        if (key is null)
            throw problem!;
        await AuthenticateAsync(pipe, key.Token, cancellationToken);
        Save(_key = key);
    }

    private async Task<(Key? Key, DiscordException? Problem)> ExchangeAsync(string client, Dictionary<string, string> what, CancellationToken cancellationToken)
    {
        what["client_id"] = client;
        using var response = await http.PostAsync("https://discord.com/api/oauth2/token", new FormUrlEncodedContent(what), cancellationToken);
        if ((int)response.StatusCode >= 500)
            throw new HttpRequestException($"discord.com: {(int)response.StatusCode}"); // the access is not lost
        var answer = await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken);
        return response.IsSuccessStatusCode && (string?)answer?["access_token"] is { } token
            ? (new(client, token, DateTimeOffset.UtcNow.AddSeconds((int?)answer["expires_in"] ?? 0).AddMinutes(-10), (string?)answer["refresh_token"]), null)
            : (null, new((int)response.StatusCode, $"{(string?)answer?["error"]} {(string?)answer?["error_description"]}".Trim()));
    }

    private async Task<bool> TryAsync(DiscordPipe pipe, string token, CancellationToken cancellationToken)
    {
        try
        {
            await AuthenticateAsync(pipe, token, cancellationToken);
            return true;
        }
        catch (DiscordException ex) when (ex.Code != 0)
        {
            return false;
        }
    }

    private static async Task<string> AskAsync(DiscordPipe pipe, string client, string verifier, string[] scopes, CancellationToken cancellationToken)
    {
        var arguments = new JsonObject
        {
            ["client_id"] = client, ["scopes"] = new JsonArray([.. scopes.Select(s => JsonValue.Create(s))]),
            ["code_challenge"] = Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))), ["code_challenge_method"] = "S256",
        };
        return (string?)(await pipe.CallAsync("AUTHORIZE", arguments, cancellationToken))?["code"] ?? throw new DiscordException(0, "Discord gave no code");
    }

    private async Task AuthenticateAsync(DiscordPipe pipe, string token, CancellationToken cancellationToken)
    {
        var answer = await pipe.CallAsync("AUTHENTICATE", new() { ["access_token"] = token }, cancellationToken);
        Granted = [.. (answer?["scopes"]?.AsArray() ?? []).Select(s => (string?)s ?? "")];
    }

    private static string Encode(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private Key? Load()
    {
        if (!OperatingSystem.IsWindows() || data.Read(KeyFile) is not { } kept)
            return null;
        try
        {
            return JsonSerializer.Deserialize<Key>(WindowsLock.Open(Convert.FromBase64String(kept)));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or JsonException)
        {
            return null; // from another computer or account
        }
    }

    private void Save(Key key)
    {
        if (OperatingSystem.IsWindows())
            data.Write(KeyFile, Convert.ToBase64String(WindowsLock.Close(JsonSerializer.SerializeToUtf8Bytes(key))));
    }
}
