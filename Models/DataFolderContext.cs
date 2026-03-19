namespace ShEditor.Models;

public sealed class DataFolderContext
{
    public required string DataFolderPath { get; init; }
    public string? ParsecDllPath { get; init; }
    public string? IconFolderPath { get; init; }

    public List<string> AllSDataPaths { get; init; } = new();
    public List<string> PrimarySDataPaths { get; init; } = new();

    public string? SelectedPrimarySDataPath { get; set; }
    public string? SelectedTextSDataPath { get; set; }

    public bool HasParsec => !string.IsNullOrWhiteSpace(ParsecDllPath);
    public bool HasIconFolder => !string.IsNullOrWhiteSpace(IconFolderPath);
    public bool HasSelectedPrimary => !string.IsNullOrWhiteSpace(SelectedPrimarySDataPath);
    public bool HasSelectedText => !string.IsNullOrWhiteSpace(SelectedTextSDataPath);
}
