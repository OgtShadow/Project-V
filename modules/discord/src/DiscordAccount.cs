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

    private sealed record Key(string Client, string Token, DateTimeOffset Until);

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
        if (_key is { } known && known.Client == client && known.Until > DateTimeOffset.UtcNow)
        {
            try
            {
                await AuthenticateAsync(pipe, known.Token, cancellationToken);
                return;
            }
            catch (DiscordException)
            {
                // Taken back in the settings of Discord, so it has to be asked again.
            }
        }

        var verifier = Encode(RandomNumberGenerator.GetBytes(48));
        string? code = null;
        DiscordException? refused = null;
        var tooMuch = false;
        foreach (var (scopes, quietly) in mayAsk ? new[] { (Full, true), (Full, false), (Basic, false) } : [(Full, true), (Basic, true)])
        {
            // A second window is only for a set that Discord itself has refused, not for a user who has said no.
            if (mayAsk && !quietly && tooMuch != (scopes == Basic))
                continue;
            try
            {
                code = await AskAsync(pipe, client, verifier, scopes, quietly, cancellationToken);
                break;
            }
            catch (DiscordException ex) when (ex.Code != 0)
            {
                refused = ex;
                tooMuch |= ex.Message.Contains("scope", StringComparison.OrdinalIgnoreCase);
            }
        }
        if (code is null)
            throw mayAsk ? refused! : new NotConnectedException();

        using var response = await http.PostAsync("https://discord.com/api/oauth2/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = client, ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = Redirect, ["code_verifier"] = verifier,
        }), cancellationToken);
        var answer = await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken);
        if (!response.IsSuccessStatusCode || (string?)answer?["access_token"] is not { } token)
            throw new DiscordException((int)response.StatusCode, $"{(string?)answer?["error"]} {(string?)answer?["error_description"]}".Trim());

        await AuthenticateAsync(pipe, token, cancellationToken);
        Save(_key = new(client, token, DateTimeOffset.UtcNow.AddSeconds((int?)answer["expires_in"] ?? 0).AddMinutes(-10)));
    }

    private static async Task<string> AskAsync(DiscordPipe pipe, string client, string verifier, string[] scopes, bool quietly, CancellationToken cancellationToken)
    {
        var arguments = new JsonObject
        {
            ["client_id"] = client, ["scopes"] = new JsonArray([.. scopes.Select(s => JsonValue.Create(s))]),
            ["code_challenge"] = Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))), ["code_challenge_method"] = "S256",
        };
        if (quietly)
            arguments["prompt"] = "none";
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
