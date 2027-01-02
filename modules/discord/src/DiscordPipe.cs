using System.Buffers.Binary;
using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ProjectV.Modules.Discord;

/// <param name="Code">The number that Discord gives, e.g. 4006 without a login. Zero when the connection itself broke.</param>
public sealed class DiscordException(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
}

/// <summary>One connection to the Discord program on this computer. https://docs.discord.com/developers/topics/rpc</summary>
public sealed class DiscordPipe : IAsyncDisposable
{
    private const int Handshake = 0, Frame = 1, Close = 2, Ping = 3, Pong = 4;
    private const int LongestFrame = 16 * 1024 * 1024;

    private readonly NamedPipeClientStream _pipe;

    private DiscordPipe(NamedPipeClientStream pipe) => _pipe = pipe;

    public bool IsOpen => _pipe.IsConnected;

    /// <returns>Null when Discord is not open or has not started yet.</returns>
    public static async Task<DiscordPipe?> OpenAsync(string prefix, string clientId, CancellationToken cancellationToken)
    {
        // Every running version of Discord takes the next number.
        for (var number = 0; number < 10; number++)
        {
            var stream = new NamedPipeClientStream(".", $"{prefix}{number}", PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            var pipe = new DiscordPipe(stream);
            try
            {
                await stream.ConnectAsync(TimeSpan.FromMilliseconds(50), cancellationToken);
                await pipe.WriteAsync(Handshake, new JsonObject { ["v"] = 1, ["client_id"] = clientId }, cancellationToken);
                await pipe.ReadAsync(cancellationToken); // READY
                return pipe;
            }
            catch (TimeoutException)
            {
                await pipe.DisposeAsync();
            }
            catch
            {
                await pipe.DisposeAsync();
                throw;
            }
        }

        return null;
    }

    /// <summary>The newest event of each kind. They come between the answers, so each call reads those from before it.</summary>
    public Dictionary<string, JsonNode> Events { get; } = [];
    public HashSet<string> Subscribed { get; } = [];

    /// <param name="about">Name of the event, only for subscribing.</param>
    public async Task<JsonNode?> CallAsync(string command, JsonObject arguments, CancellationToken cancellationToken, string? about = null)
    {
        var nonce = Guid.NewGuid().ToString();
        var request = new JsonObject { ["cmd"] = command, ["args"] = arguments, ["nonce"] = nonce };
        if (about is not null)
            request["evt"] = about;
        await WriteAsync(Frame, request, cancellationToken);
        while (true)
        {
            var answer = await ReadAsync(cancellationToken);
            if ((string?)answer["cmd"] == "DISPATCH" && (string?)answer["evt"] is { } name && answer["data"] is { } data)
                Events[name] = data;
            if ((string?)answer["nonce"] != nonce)
                continue; // an answer that nobody waits for any more
            return (string?)answer["evt"] == "ERROR"
                ? throw new DiscordException((int?)answer["data"]?["code"] ?? 0, (string?)answer["data"]?["message"] ?? "unknown error")
                : answer["data"];
        }
    }

    private async Task WriteAsync(int kind, JsonNode content, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(content);
        var bytes = new byte[8 + body.Length];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, kind);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), body.Length);
        body.CopyTo(bytes, 8);
        await _pipe.WriteAsync(bytes, cancellationToken);
    }

    private async Task<JsonNode> ReadAsync(CancellationToken cancellationToken)
    {
        var head = new byte[8];
        while (true)
        {
            await _pipe.ReadExactlyAsync(head, cancellationToken);
            var (kind, length) = (BinaryPrimitives.ReadInt32LittleEndian(head), BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(4)));
            if (length is < 0 or > LongestFrame)
                throw new InvalidDataException("Discord sent something unreadable.");
            var body = new byte[length];
            await _pipe.ReadExactlyAsync(body, cancellationToken);
            var content = JsonNode.Parse(body) ?? new JsonObject();
            if (kind == Ping)
                await WriteAsync(Pong, content, cancellationToken);
            else if (kind == Close)
                throw new DiscordException((int?)content["code"] ?? 0, (string?)content["message"] ?? "Discord closed the connection");
            else
                return content;
        }
    }

    public ValueTask DisposeAsync() => _pipe.DisposeAsync();
}
