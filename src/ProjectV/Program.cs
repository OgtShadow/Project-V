using ProjectV.functions;

try
{
	var result = OpenFunctions.OpenSpotify();

	Console.WriteLine($"OpenSpotify exit code: {result.ExitCode}");

	if (!string.IsNullOrWhiteSpace(result.StdErr))
	{
		Console.WriteLine("StdErr:");
		Console.WriteLine(result.StdErr);
	}

	if (!string.IsNullOrWhiteSpace(result.StdOut))
	{
		Console.WriteLine("StdOut:");
		Console.WriteLine(result.StdOut);
	}
}
catch (Exception ex)
{
	Console.WriteLine($"OpenSpotify failed: {ex.Message}");
}

