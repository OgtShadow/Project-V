using System.Text.Json;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.Ollama;
using ProjectV.functions;

namespace ProjectV.Core.Chat;

/// <summary>The first version of the chat, moved here unchanged. Task 1.4 replaces it.</summary>
public static class OldChat
{
	public static async Task RunAsync()
	{
		var ollamaBaseUrl = Environment.GetEnvironmentVariable("OLLAMA_BASE_URL") ?? "http://localhost:11434";
		var ollamaModel = Environment.GetEnvironmentVariable("OLLAMA_MODEL") ?? "llama3.2";

		var kernelBuilder = Kernel.CreateBuilder();
		kernelBuilder.AddOllamaChatCompletion(ollamaModel, new Uri(ollamaBaseUrl));
		var kernel = kernelBuilder.Build();
		var conversationHistory = new List<string>();
		string? lastReferencedApp = null;

		Console.WriteLine("Project-V assistant started.");
		Console.WriteLine($"Ollama URL: {ollamaBaseUrl}");
		Console.WriteLine($"Model: {ollamaModel}");
		Console.WriteLine("Type command. Example: 'otworz spotify'. Type 'exit' to quit.");

		while (true)
		{
			Console.Write("> ");
			var userInput = Console.ReadLine();

			// null means that the input was closed, e.g. no console is attached.
			if (userInput is null)
			{
				return;
			}

			if (string.IsNullOrWhiteSpace(userInput))
			{
				continue;
			}

			var intent = await RecognizeIntentAsync(kernel, userInput, conversationHistory, lastReferencedApp);
			Console.WriteLine($"Intent: {intent.Action} ({intent.Reason})");

			switch (intent.Action)
			{
				case "open_spotify":
						lastReferencedApp = "spotify";
					try
					{
						var result = OpenFunctions.OpenSpotify();
						Console.WriteLine($"OpenSpotify exit code: {result.ExitCode}");

						if (!string.IsNullOrWhiteSpace(result.StdErr))
						{
							Console.WriteLine("StdErr:");
							Console.WriteLine(result.StdErr);
						}
					}
					catch (Exception ex)
					{
						Console.WriteLine($"OpenSpotify failed: {ex.Message}");
					}
					break;

				case "exit":
					Console.WriteLine("Bye.");
					return;

				default:
					Console.WriteLine("No mapped action for this command yet.");
					break;
			}

			conversationHistory.Add($"U: {userInput}");
			conversationHistory.Add($"A: {intent.Action}");

			if (conversationHistory.Count > 12)
			{
				conversationHistory.RemoveRange(0, conversationHistory.Count - 12);
			}
		}
	}

	static async Task<IntentDecision> RecognizeIntentAsync(
		Kernel kernel,
		string userInput,
		IReadOnlyList<string> conversationHistory,
		string? lastReferencedApp)
	{
		var fallback = RecognizeByKeywords(userInput, lastReferencedApp);
		var historyBlock = conversationHistory.Count == 0
			? "(no history)"
			: string.Join('\n', conversationHistory);

		var prompt = $$"""
	You are an intent classifier for a local desktop assistant.

	Available actions:
	- open_spotify
	- exit
	- none

	Return ONLY valid minified JSON:
	{"action":"open_spotify|exit|none","reason":"short reason in Polish"}

	Recent conversation:
	{{historyBlock}}

	Last referenced app: {{lastReferencedApp ?? "none"}}

	User input: {{userInput}}
	""";

		try
		{
			var completion = await kernel.InvokePromptAsync(prompt);
			var modelResponse = completion.ToString();
			var jsonOnly = ExtractFirstJsonObject(modelResponse);
			if (string.IsNullOrWhiteSpace(jsonOnly))
			{
				return fallback with { Reason = "fallback: non-json model output" };
			}

			var normalizedJson = NormalizeJsonLikeOutput(jsonOnly);
			var parsed = JsonSerializer.Deserialize<IntentDecision>(normalizedJson);
			if (parsed is null)
			{
				return fallback with { Reason = "fallback: failed to parse json" };
			}

			var normalizedAction = NormalizeAction(parsed.Action);
			if (normalizedAction is null)
			{
				return fallback with { Reason = "fallback: unknown action from model" };
			}

			return parsed with { Action = normalizedAction };
		}
		catch (Exception ex)
		{
			return fallback with { Reason = $"fallback: {ex.GetType().Name}" };
		}
	}

	static IntentDecision RecognizeByKeywords(string input, string? lastReferencedApp)
	{
		var normalized = input.ToLowerInvariant();

		if (normalized.Contains("spotify") &&
			(normalized.Contains("otw") || normalized.Contains("uruch") || normalized.Contains("open") || normalized.Contains("wlacz") || normalized.Contains("włącz") || normalized.Contains("odpal") || normalized.Contains("start") || normalized.Contains("pu") || normalized.Contains("play")))
		{
			return new IntentDecision("open_spotify", "keyword match: spotify");
		}

		if (lastReferencedApp == "spotify" &&
			(normalized.Contains("odpal") || normalized.Contains("uruch") || normalized.Contains("otw") || normalized.Contains("wlacz") || normalized.Contains("włącz") || normalized.Contains("to") || normalized.Contains("go")))
		{
			return new IntentDecision("open_spotify", "keyword match: contextual app reference");
		}

		if (normalized is "exit" or "quit" or "q" or "wyjdz" or "wyjdz")
		{
			return new IntentDecision("exit", "keyword match: exit");
		}

		return new IntentDecision("none", "keyword match: no action");
	}

	static string? ExtractFirstJsonObject(string text)
	{
		var start = text.IndexOf('{');
		var end = text.LastIndexOf('}');

		if (start < 0 || end < 0 || end <= start)
		{
			return null;
		}

		return text[start..(end + 1)];
	}

	static string NormalizeJsonLikeOutput(string text)
	{
		return text.Replace("\"\"", "\"").Trim();
	}

	static string? NormalizeAction(string? action)
	{
		if (string.IsNullOrWhiteSpace(action))
		{
			return null;
		}

		var normalized = action.Trim().ToLowerInvariant().Replace('.', '_').Replace('-', '_');

		if (normalized.Contains("spotify"))
		{
			return "open_spotify";
		}

		if (normalized is "exit" or "quit" or "bye" or "stop")
		{
			return "exit";
		}

		if (normalized is "none" or "no_action")
		{
			return "none";
		}

		return null;
	}
}

public record IntentDecision(string Action, string Reason);
