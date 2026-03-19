namespace ShEditor.Profiles;

public sealed record SDataProfile(
    string DataFileStem,
    string DisplayName,
    string? ExplicitDataTypeName,
    string? ExplicitTextTypeName,
    string PrimaryKeyLabel,
    string SecondaryKeyLabel,
    IReadOnlyList<string> PrimaryKeyCandidates,
    IReadOnlyList<string> SecondaryKeyCandidates,
    IReadOnlyList<string> NameCandidates,
    IReadOnlyList<string> DescriptionCandidates,
    IReadOnlyList<string> SummaryCandidates,
    IReadOnlyList<string> MetaCandidates,
    bool SupportsIcons = false);
