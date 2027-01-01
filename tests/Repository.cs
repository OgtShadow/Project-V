namespace ProjectV.Tests;

internal static class Repository
{
    public static string Root { get; } = FindRoot();
    public static string SampleModules => Path.Combine(Root, "artifacts", "sample-modules");

    /// <summary>A copy of its own, because the sample module keeps a value in its folder.</summary>
    public static void CopySampleModule(string target)
    {
        var source = Path.Combine(SampleModules, "sample");
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories).Where(f => Path.GetFileName(f) != "value.txt"))
        {
            var copy = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    private static string FindRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "ProjectV.sln")))
                return folder.FullName;
        }

        throw new DirectoryNotFoundException("ProjectV.sln not found above the test folder.");
    }
}
