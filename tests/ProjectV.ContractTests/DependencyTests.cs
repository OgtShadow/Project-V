using System.Xml.Linq;

namespace ProjectV.Tests;

/// <summary>Guards the rule from docs/architektura.md: modules know only the SDK and nobody knows a module.</summary>
public class DependencyTests
{
    [Fact]
    public void Modules_reference_only_the_sdk()
    {
        foreach (var project in Projects("modules", "tests/sample-modules").Where(p => Directory.GetParent(p)!.Name == "src"))
            Assert.All(References(project), r => Assert.Equal("ProjectV.ModuleSdk", r));
    }

    [Theory]
    [InlineData("ProjectV.Contracts", "")]
    [InlineData("ProjectV.ModuleSdk", "ProjectV.Contracts")]
    [InlineData("ProjectV.ModuleHost", "ProjectV.Contracts")]
    [InlineData("ProjectV.Core", "ProjectV.ModuleHost")]
    [InlineData("ProjectV.Client", "ProjectV.Contracts")]
    [InlineData("ProjectV.Node", "ProjectV.Client ProjectV.ModuleHost")]
    [InlineData("ProjectV.Desktop", "ProjectV.Client")]
    public void Source_projects_reference_only_what_the_architecture_allows(string project, string allowed)
    {
        var references = References(Path.Combine(Repository.Root, "src", project, project + ".csproj"));
        Assert.Equal(allowed.Split(' ', StringSplitOptions.RemoveEmptyEntries), references);
    }

    private static IEnumerable<string> Projects(params string[] folders) =>
        folders.SelectMany(f => Directory.GetFiles(Path.Combine(Repository.Root, f), "*.csproj", SearchOption.AllDirectories));

    private static IEnumerable<string> References(string project) =>
        XDocument.Load(project).Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value.Replace('\\', '/')));
}
