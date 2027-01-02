using ProjectV.Contracts;

namespace ProjectV.Tests;

public class ModuleManifestTests
{
    private const string Valid = """
        {
          "name": "files", "version": "1.0.0", "description": "Pliki", "runsOn": "desktop", "command": "Files",
          "network": ["api.example.org"],
          "tools": { "files_move": { "risk": 1, "undo": "files_restore" }, "files_restore": {} }
        }
        """;

    [Fact]
    public void Reads_a_valid_manifest_and_fills_safe_defaults()
    {
        var manifest = ModuleManifest.Parse(Valid, "files");

        Assert.Equal(RunsOn.Desktop, manifest.RunsOn);
        Assert.Equal(30, manifest.TimeoutSeconds);
        Assert.Equal("files_restore", manifest.Tools["files_move"].Undo);
        Assert.Equal(2, manifest.Tools["files_restore"].Risk);
    }

    [Theory]
    [InlineData("\"name\": \"files\"", "\"name\": \"Files\"", "name")]
    [InlineData("\"name\": \"files\"", "\"name\": \"other\"", "katalog")]
    [InlineData("1.0.0", "1", "version")]
    [InlineData("\"Pliki\"", "\" \"", "description")]
    [InlineData("\"Files\"", "\"../evil\"", "command")]
    [InlineData("\"Files\"", "\"C:\\\\evil\"", "command")]
    [InlineData("api.example.org", "https://api.example.org/x", "network")]
    [InlineData("\"files_restore\": {}", "\"restore\": {}", "restore")]
    [InlineData("\"files_restore\": {}", "\"files_restore\": null", "files_restore")]
    [InlineData("\"undo\": \"files_restore\"", "\"undo\": \"files_missing\"", "undo")]
    [InlineData("\"risk\": 1", "\"risk\": 0", "undo")]
    [InlineData("\"risk\": 1", "\"preview\": \"files_missing\", \"risk\": 1", "preview")]
    [InlineData("\"risk\": 1", "\"risk\": 1, \"scope\": []", "scope")]
    [InlineData("\"risk\": 1", "\"risk\": 3", "risk")]
    [InlineData("\"risk\": 1", "\"ryzyko\": 1", "ryzyko")]
    [InlineData("\"network\"", "\"upcoming\": \"files_missing\", \"network\"", "upcoming")]
    [InlineData("\"risk\": 1", "\"risk\": 1, \"phrases\": { \"{name}\": {} }", "phrases")]
    [InlineData("\"risk\": 1", "\"risk\": 1, \"phrases\": { \"/porządek\": {} }", "phrases")]
    [InlineData("desktop", "moon", "runsOn")]
    [InlineData("\"network\"", "\"timeoutSeconds\": 0, \"network\"", "timeoutSeconds")]
    [InlineData("[\"api.example.org\"]", "null", "network")]
    public void Rejects_a_broken_manifest_and_names_the_problem(string from, string to, string expected)
    {
        Assert.Contains(from, Valid);
        var error = Assert.Throws<ModuleManifestException>(() => ModuleManifest.Parse(Valid.Replace(from, to), "files"));
        Assert.Contains(expected, error.Message);
    }

    [Fact]
    public void Reports_all_problems_at_once()
    {
        var error = Assert.Throws<ModuleManifestException>(() => ModuleManifest.Parse("{}", "files"));
        Assert.Equal(5, error.Errors.Count);
    }
}
