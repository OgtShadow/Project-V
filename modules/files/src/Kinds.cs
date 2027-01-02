namespace ProjectV.Modules.Files;

/// <summary>What a file is, only by its name.</summary>
public static class Kinds
{
    /// <summary>Name for the tools, name of the folder for the user, endings of the file names.</summary>
    private static readonly (string Kind, string Folder, string[] Endings)[] All =
    [
        ("documents", "Dokumenty", [".pdf", ".doc", ".docx", ".odt", ".rtf", ".txt", ".md", ".xls", ".xlsx", ".ods", ".csv", ".ppt", ".pptx", ".odp", ".epub"]),
        ("images", "Obrazy", [".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".svg", ".heic", ".tif", ".tiff", ".ico", ".psd"]),
        ("videos", "Filmy", [".mp4", ".mkv", ".avi", ".mov", ".webm", ".wmv", ".m4v"]),
        ("music", "Muzyka", [".mp3", ".wav", ".flac", ".ogg", ".m4a", ".aac", ".wma"]),
        ("archives", "Archiwa", [".zip", ".rar", ".7z", ".tar", ".gz", ".tgz", ".iso"]),
        ("installers", "Instalatory", [".exe", ".msi", ".msix", ".appx", ".msixbundle", ".appxbundle"]),
    ];

    public static readonly string Names = string.Join(", ", All.Select(k => k.Kind));

    /// <summary>Null for a file of an unknown kind.</summary>
    public static (string Kind, string Folder)? Of(string file)
    {
        var ending = Path.GetExtension(file).ToLowerInvariant();
        foreach (var (kind, folder, endings) in All)
        {
            if (endings.Contains(ending))
                return (kind, folder);
        }

        return null;
    }

    public static bool Exists(string kind) => All.Any(k => k.Kind == kind);
}
