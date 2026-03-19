using System.IO;
using ShEditor.Profiles;

namespace ShEditor.Models;

public sealed class SDataDocument
{
    public required string DataPath { get; init; }
    public string? TextPath { get; init; }
    public required object DataRoot { get; init; }
    public object? TextRoot { get; init; }
    public required List<SDataRecord> Records { get; init; }
    public required string EpisodeName { get; init; }
    public required SDataProfile Profile { get; init; }

    public bool HasText => !string.IsNullOrWhiteSpace(TextPath) && TextRoot is not null;
    public string DataFileName => Path.GetFileName(DataPath);
    public string TextFileName => string.IsNullOrWhiteSpace(TextPath) ? "(none)" : Path.GetFileName(TextPath);
}
