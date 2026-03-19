using System.IO;
using ShEditor.Models;

namespace ShEditor.Services;

public sealed class DataFolderWorkspaceService
{
    public DataFolderContext DetectFromStartDirectory(string startDirectory)
    {
        var dataFolder = FindBestDataFolder(startDirectory) ?? startDirectory;
        return BuildContext(dataFolder);
    }

    public DataFolderContext BuildContext(string dataFolderPath)
    {
        var normalized = Path.GetFullPath(dataFolderPath);
        var parsecPath = ResolveParsecPath(normalized);
        var allSDataPaths = EnumerateSDataFiles(normalized).ToList();
        var primaryPaths = allSDataPaths
            .Where(path => !Path.GetFileNameWithoutExtension(path).Contains("text", StringComparison.OrdinalIgnoreCase))
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (primaryPaths.Count == 0)
            primaryPaths = allSDataPaths.OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).ToList();

        var selectedPrimary = primaryPaths.FirstOrDefault(path => Path.GetFileNameWithoutExtension(path).Equals("DBItemData", StringComparison.OrdinalIgnoreCase))
            ?? primaryPaths.FirstOrDefault();

        return new DataFolderContext
        {
            DataFolderPath = normalized,
            ParsecDllPath = File.Exists(parsecPath) ? parsecPath : null,
            IconFolderPath = Directory.Exists(Path.Combine(normalized, "interface", "icon"))
                ? Path.Combine(normalized, "interface", "icon")
                : null,
            AllSDataPaths = allSDataPaths,
            PrimarySDataPaths = primaryPaths,
            SelectedPrimarySDataPath = selectedPrimary,
            SelectedTextSDataPath = ResolveTextPairPath(selectedPrimary, allSDataPaths)
        };
    }

    public void SelectPrimary(DataFolderContext context, string? primaryPath)
    {
        context.SelectedPrimarySDataPath = primaryPath;
        context.SelectedTextSDataPath = ResolveTextPairPath(primaryPath, context.AllSDataPaths);
    }

    private static IEnumerable<string> EnumerateSDataFiles(string folder)
    {
        if (!Directory.Exists(folder))
            return Enumerable.Empty<string>();

        return Directory.EnumerateFiles(folder, "*.sdata", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".sdata", StringComparison.OrdinalIgnoreCase));
    }

    private static string? ResolveTextPairPath(string? primaryPath, IReadOnlyCollection<string> allSDataPaths)
    {
        if (string.IsNullOrWhiteSpace(primaryPath))
            return null;

        var fileNameWithoutExtension = Path.GetFileNameWithoutExtension(primaryPath);
        var directory = Path.GetDirectoryName(primaryPath) ?? string.Empty;

        var candidates = new List<string>();
        if (fileNameWithoutExtension.Contains("Data", StringComparison.OrdinalIgnoreCase))
        {
            candidates.Add(ReplaceIgnoreCase(fileNameWithoutExtension, "Data", "Text_usa") + ".sdata");
            candidates.Add(ReplaceIgnoreCase(fileNameWithoutExtension, "Data", "Text_USA") + ".sdata");
            candidates.Add(ReplaceIgnoreCase(fileNameWithoutExtension, "Data", "Text") + ".sdata");
        }

        candidates.Add(fileNameWithoutExtension + "_usa.sdata");
        candidates.Add(fileNameWithoutExtension + "Text_usa.sdata");
        candidates.Add(fileNameWithoutExtension + "Text.sdata");
        candidates.Add(fileNameWithoutExtension + "Trans_usa.sdata");
        candidates.Add(fileNameWithoutExtension + "Trans.sdata");

        if (!fileNameWithoutExtension.Contains("Data", StringComparison.OrdinalIgnoreCase))
        {
            candidates.Add(fileNameWithoutExtension + "trans_usa.sdata");
            candidates.Add(fileNameWithoutExtension + "trans.sdata");
        }

        foreach (var candidate in candidates)
        {
            var hit = allSDataPaths.FirstOrDefault(path =>
                string.Equals(Path.GetDirectoryName(path) ?? string.Empty, directory, StringComparison.OrdinalIgnoreCase)
                && Path.GetFileName(path).Equals(candidate, StringComparison.OrdinalIgnoreCase));

            if (hit is not null)
                return hit;
        }

        return allSDataPaths.FirstOrDefault(path =>
        {
            var name = Path.GetFileNameWithoutExtension(path);
            return string.Equals(Path.GetDirectoryName(path) ?? string.Empty, directory, StringComparison.OrdinalIgnoreCase)
                && (name.Contains("text", StringComparison.OrdinalIgnoreCase) || name.Contains("trans", StringComparison.OrdinalIgnoreCase))
                && name.Contains(fileNameWithoutExtension.Replace("Data", string.Empty, StringComparison.OrdinalIgnoreCase), StringComparison.OrdinalIgnoreCase)
                && name.Contains("usa", StringComparison.OrdinalIgnoreCase);
        });
    }

    private static string ReplaceIgnoreCase(string source, string oldValue, string newValue)
    {
        var index = source.IndexOf(oldValue, StringComparison.OrdinalIgnoreCase);
        return index < 0 ? source : source[..index] + newValue + source[(index + oldValue.Length)..];
    }

    private static string? FindBestDataFolder(string startDirectory)
    {
        foreach (var root in EnumerateSearchRoots(startDirectory))
        {
            if (LooksLikeDataFolder(root))
                return root;

            var child = Path.Combine(root, "Data");
            if (LooksLikeDataFolder(child))
                return child;
        }

        return null;
    }

    private static bool LooksLikeDataFolder(string path)
    {
        if (!Directory.Exists(path))
            return false;

        return Directory.EnumerateFiles(path, "*.sdata", SearchOption.AllDirectories)
            .Any(file => file.EndsWith(".sdata", StringComparison.OrdinalIgnoreCase));
    }

    private static string ResolveParsecPath(string dataFolderPath)
    {
        var root = Directory.GetParent(dataFolderPath)?.FullName ?? dataFolderPath;
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Parsec.dll"),
            Path.Combine(dataFolderPath, "Defs", "Parsec.dll"),
            Path.Combine(dataFolderPath, "Parsec.dll"),
            Path.Combine(root, "Data", "Defs", "Parsec.dll"),
            Path.Combine(root, "Parsec.dll")
        };

        return candidates.FirstOrDefault(File.Exists) ?? candidates[0];
    }

    private static IEnumerable<string> EnumerateSearchRoots(string startDirectory)
    {
        var current = new DirectoryInfo(Path.GetFullPath(startDirectory));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        while (current is not null)
        {
            if (seen.Add(current.FullName))
                yield return current.FullName;

            current = current.Parent;
        }
    }
}
