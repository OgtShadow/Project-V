namespace ProjectV.Tests;

internal static class Repository
{
    public static string Root { get; } = FindRoot();
    public static string SampleModules => Path.Combine(Root, "artifacts", "sample-modules");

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
