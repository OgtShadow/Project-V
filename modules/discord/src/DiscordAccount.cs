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

    private static readonly string[] Scopes = ["rpc", "rpc.voice.read", "rpc.voice.write"];

    private sealed record Key(string Client, string Token, DateTimeOffset Until);

    private Key? _key;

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
        string code;
        try
        {
            code = await AskAsync(pipe, client, verifier, quietly: true, cancellationToken);
        }
        catch (DiscordException ex) when (ex.Code != 0)
        {
            if (!mayAsk)
                throw new NotConnectedException();
            code = await AskAsync(pipe, client, verifier, quietly: false, cancellationToken);
        }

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

    private static async Task<string> AskAsync(DiscordPipe pipe, string client, string verifier, bool quietly, CancellationToken cancellationToken)
    {
        var arguments = new JsonObject
        {
            ["client_id"] = client, ["scopes"] = new JsonArray([.. Scopes.Select(s => JsonValue.Create(s))]),
            ["code_challenge"] = Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))), ["code_challenge_method"] = "S256",
        };
        if (quietly)
            arguments["prompt"] = "none";
        return (string?)(await pipe.CallAsync("AUTHORIZE", arguments, cancellationToken))?["code"] ?? throw new DiscordException(0, "Discord gave no code");
    }

    private static Task AuthenticateAsync(DiscordPipe pipe, string token, CancellationToken cancellationToken) =>
        pipe.CallAsync("AUTHENTICATE", new() { ["access_token"] = token }, cancellationToken);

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
