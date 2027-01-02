using ProjectV.Client;
using ProjectV.Contracts;

namespace ProjectV.Node;

/// <summary>Chat with V in the console. All decisions are made in the core, this only shows and sends text.</summary>
public sealed class ConsoleChat : IDisposable
{
    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly CoreChat _core;

    public ConsoleChat(Uri core, string token, TextReader input, TextWriter output)
    {
        (_input, _output) = (input, output);
        _core = new CoreChat(core, token);
    }

    public void Dispose() => _core.Dispose();

    /// <summary>Ends when the user types "exit" or closes the input.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        _output.WriteLine("Napisz polecenie. „exit” kończy pracę.");
        try
        {
            while (await ReadAsync("> ", cancellationToken) is { } line && line.Trim().ToLowerInvariant() is not ("exit" or "wyjdź"))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                try
                {
                    await TalkAsync(line, cancellationToken);
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException)
                {
                    _output.WriteLine("Nie mam połączenia z rdzeniem. Sprawdź, czy Docker działa.");
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private async Task TalkAsync(string message, CancellationToken cancellationToken)
    {
        var reply = await _core.SendAsync(message, cancellationToken);
        while (reply.Question is { } question)
        {
            await AskAsync(question, cancellationToken);
            reply = await _core.NextAsync(cancellationToken);
        }

        _output.WriteLine(reply.Text);
    }

    private async Task AskAsync(ChatQuestion question, CancellationToken cancellationToken)
    {
        _output.WriteLine($"V chce wykonać: {question.Title}");
        if (question.Preview is not null)
            _output.WriteLine(question.Preview);
        foreach (var (name, value) in question.Details)
            _output.WriteLine($"  {name}: {value}");
        _output.WriteLine(question.Always is null ? "  t = tak;  n = nie" : $"  t = tak, tym razem;  z = tak, zawsze dla {question.Always};  n = nie");

        ConsentAnswer? answer = null;
        while (answer is null)
        {
            var line = await ReadAsync(question.Always is null ? "t/n? " : "t/z/n? ", cancellationToken);
            answer = line?.Trim().ToLowerInvariant() switch
            {
                "t" or "tak" => ConsentAnswer.Once,
                "z" or "zawsze" when question.Always is not null => ConsentAnswer.Always,
                "n" or "nie" or null => ConsentAnswer.No,
                _ => null,
            };
        }

        if (!await _core.AnswerAsync(question.ActionId, answer.Value, cancellationToken))
            _output.WriteLine("To pytanie już wygasło.");
    }

    private async Task<string?> ReadAsync(string prompt, CancellationToken cancellationToken)
    {
        _output.Write(prompt);
        // Reading from the console cannot be cancelled, so it runs aside.
        return await Task.Run(_input.ReadLine, CancellationToken.None).WaitAsync(cancellationToken);
    }
}
