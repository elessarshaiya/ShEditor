using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using ShEditor.Profiles;

namespace ShEditor.Models;

public sealed class SDataRecord : INotifyPropertyChanged
{
    private string _displayName = string.Empty;
    private string _description = string.Empty;
    private string _summaryLine = string.Empty;
    private string _metaLine = string.Empty;
    private string _rawDump = string.Empty;
    private ImageSource? _iconImage;
    private string _resolvedIconAtlas = string.Empty;
    private string _resolvedIconIndex = string.Empty;
    private string _resolvedIconNote = string.Empty;
    private string _relationSummary = string.Empty;

    private static readonly HashSet<int> WeaponTypes = new() { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 19, 34, 45, 46, 47, 48, 49, 50, 51, 52, 53, 55, 56, 57, 58, 59, 60, 61, 62, 63, 64, 65, 69, 84 };
    private static readonly HashSet<int> LightGearTypes = new() { 16, 17, 18, 20, 21 };
    private static readonly HashSet<int> FuryGearTypes = new() { 31, 32, 33, 35, 36 };
    private static readonly HashSet<int> AccessoryTypes = new() { 22, 23, 37, 40, 96, 97 };
    private static readonly HashSet<int> LapisTypes = new() { 30, 95 };
    private static readonly HashSet<int> CapeTypes = new() { 24, 39 };
    private static readonly HashSet<int> MountTypes = new() { 42, 125 };
    private static readonly HashSet<int> ConsumableTypes = new() { 25, 27, 29, 38, 41, 44, 78, 79, 94, 99, 100, 101, 102 };
    private static readonly HashSet<int> PetTypes = new() { 120, 123 };
    private static readonly HashSet<int> WingTypes = new() { 121 };
    private static readonly HashSet<int> CostumeTypes = new() { 150, 151 };

    public required SDataProfile Profile { get; init; }
    public string SectionName { get; init; } = string.Empty;
    public int RowIndex { get; init; }
    public int PrimaryKey { get; init; }
    public int SecondaryKey { get; init; }

    public string Key
        => string.IsNullOrWhiteSpace(SectionName)
            ? (PrimaryKey == 0 && SecondaryKey == 0
                ? $"row:{RowIndex}"
                : $"{PrimaryKey}:{SecondaryKey}")
            : (PrimaryKey == 0 && SecondaryKey == 0
                ? $"{SectionName}:row:{RowIndex}"
                : $"{SectionName}:{PrimaryKey}:{SecondaryKey}");

    public string IdText
        => !HasMeaningfulSection
            ? (PrimaryKey == 0 && SecondaryKey == 0
                ? $"Row {RowIndex}"
                : SecondaryKey == 0
                    ? $"{Profile.PrimaryKeyLabel} {PrimaryKey}"
                    : $"{PrimaryKey}:{SecondaryKey}")
            : (PrimaryKey == 0 && SecondaryKey == 0
                ? $"{SectionName} / Row {RowIndex}"
                : SecondaryKey == 0
                    ? $"{SectionName} / {Profile.PrimaryKeyLabel} {PrimaryKey}"
                    : $"{SectionName} / {PrimaryKey}:{SecondaryKey}");

    public string SectionDisplayName => NormalizeSectionName(SectionName);

    public string GroupingDisplayName
        => IsItemDataset
            ? BuildItemGroupingDisplayName()
            : (string.IsNullOrWhiteSpace(SectionDisplayName) ? "Record" : SectionDisplayName);

    public bool HasMeaningfulSection => !string.IsNullOrWhiteSpace(SectionDisplayName);

    public bool IsItemDataset => Profile.DataFileStem.Equals("DBItemData", StringComparison.OrdinalIgnoreCase);

    public bool IsLikelyMetadataRecord
        => IsItemDataset
           && PrimaryKey == 0
           && SecondaryKey == 0
           && IsKnownFieldDescriptor(DisplayName);

    public string KeySummary
        => !HasMeaningfulSection
            ? (SecondaryKey == 0
                ? $"{Profile.PrimaryKeyLabel}: {PrimaryKey}"
                : $"{Profile.PrimaryKeyLabel}: {PrimaryKey} | {Profile.SecondaryKeyLabel}: {SecondaryKey}")
            : (SecondaryKey == 0
                ? $"Section: {SectionName} | {Profile.PrimaryKeyLabel}: {PrimaryKey}"
                : $"Section: {SectionName} | {Profile.PrimaryKeyLabel}: {PrimaryKey} | {Profile.SecondaryKeyLabel}: {SecondaryKey}");

    public object? DataRecord { get; set; }
    public object? TextRecord { get; set; }

    public Dictionary<string, string> DataFields { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> TextFields { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> DataFieldOrder { get; } = new();
    public List<string> TextFieldOrder { get; } = new();

    public ObservableCollection<PropertyRow> DataRows { get; } = new();
    public ObservableCollection<PropertyRow> TextRows { get; } = new();

    public string DisplayName
    {
        get => _displayName;
        set
        {
            if (_displayName == value)
                return;
            _displayName = value;
            OnPropertyChanged();
        }
    }

    public string Description
    {
        get => _description;
        set
        {
            if (_description == value)
                return;
            _description = value;
            OnPropertyChanged();
        }
    }

    public string SummaryLine
    {
        get => _summaryLine;
        set
        {
            if (_summaryLine == value)
                return;
            _summaryLine = value;
            OnPropertyChanged();
        }
    }

    public string MetaLine
    {
        get => _metaLine;
        set
        {
            if (_metaLine == value)
                return;
            _metaLine = value;
            OnPropertyChanged();
        }
    }

    public string RawDump
    {
        get => _rawDump;
        set
        {
            if (_rawDump == value)
                return;
            _rawDump = value;
            OnPropertyChanged();
        }
    }

    public ImageSource? IconImage
    {
        get => _iconImage;
        set
        {
            if (ReferenceEquals(_iconImage, value))
                return;
            _iconImage = value;
            OnPropertyChanged();
        }
    }

    public string ResolvedIconAtlas
    {
        get => _resolvedIconAtlas;
        set
        {
            if (_resolvedIconAtlas == value)
                return;
            _resolvedIconAtlas = value;
            OnPropertyChanged();
        }
    }

    public string ResolvedIconIndex
    {
        get => _resolvedIconIndex;
        set
        {
            if (_resolvedIconIndex == value)
                return;
            _resolvedIconIndex = value;
            OnPropertyChanged();
        }
    }

    public string ResolvedIconNote
    {
        get => _resolvedIconNote;
        set
        {
            if (_resolvedIconNote == value)
                return;
            _resolvedIconNote = value;
            OnPropertyChanged();
        }
    }

    public string RelationSummary
    {
        get => _relationSummary;
        set
        {
            if (_relationSummary == value)
                return;
            _relationSummary = value;
            OnPropertyChanged();
        }
    }

    public string Icon => TryGetValue(DataFields, "Icon", "Image", "IconID", "IconIndex", "Pic");
    public bool HasTextSupport => TextRecord is not null || TextFields.Count > 0;
    public bool SupportsIcons => Profile.SupportsIcons;
    public int DataFieldCount => DataRows.Count;
    public int TextFieldCount => TextRows.Count;

    public int ItemType => ReadInt(DataFields, "ItemType", "Type");
    public int ItemTypeId => ReadInt(DataFields, "ItemTypeId", "TypeId");

    public void RebuildRows()
    {
        DataRows.Clear();
        foreach (var name in EnumerateOrderedFieldNames(DataFieldOrder, DataFields))
        {
            DataRows.Add(new PropertyRow(name, DataFields.TryGetValue(name, out var value) ? value : string.Empty, row =>
            {
                DataFields[row.Name] = row.Value;
                RefreshSummary();
            }));
        }

        TextRows.Clear();
        foreach (var name in EnumerateOrderedFieldNames(TextFieldOrder, TextFields))
        {
            TextRows.Add(new PropertyRow(name, TextFields.TryGetValue(name, out var value) ? value : string.Empty, row =>
            {
                TextFields[row.Name] = row.Value;
                RefreshSummary();
            }));
        }

        OnPropertyChanged(nameof(DataFieldCount));
        OnPropertyChanged(nameof(TextFieldCount));
        OnPropertyChanged(nameof(HasTextSupport));
        RefreshSummary();
    }

    public void RefreshSummary()
    {
        DisplayName = FirstNonEmpty(
            ResolvePreferredValue(Profile.NameCandidates),
            ResolvePreferredValue(new[] { "Name", "Text", "Title" }),
            $"{Profile.DisplayName} {IdText}");

        Description = FirstNonEmpty(
            ResolvePreferredValue(Profile.DescriptionCandidates),
            ResolveLongestTextValue(),
            string.Empty);

        SummaryLine = FirstNonEmpty(
            BuildSummary(Profile.SummaryCandidates, 4),
            BuildSummary(new[] { "Type", "TypeId", "Level", "Country", "Index" }, 4),
            KeySummary);

        var metaSummary = FirstNonEmpty(
            BuildSummary(Profile.MetaCandidates, 4),
            BuildSummary(new[] { "Map", "Range", "Model", "Icon", "Special", "ItemSkill" }, 4),
            string.Empty);

        MetaLine = HasMeaningfulSection
            ? FirstNonEmpty(
                string.IsNullOrWhiteSpace(metaSummary) ? $"Section: {SectionDisplayName}" : $"Section: {SectionDisplayName} | {metaSummary}",
                $"Section: {SectionDisplayName}")
            : metaSummary;

        RelationSummary = BuildRelationSummary();
        RawDump = BuildRawDump();
    }

    public void UpdateSummaryName(string value)
    {
        UpdateField(Profile.NameCandidates, value);
        DisplayName = value;
        RelationSummary = BuildRelationSummary();
        RawDump = BuildRawDump();
    }

    public void UpdateSummaryDescription(string value)
    {
        UpdateField(Profile.DescriptionCandidates, value);
        Description = value;
        RelationSummary = BuildRelationSummary();
        RawDump = BuildRawDump();
    }

    private void UpdateField(IReadOnlyList<string> preferredKeys, string value)
    {
        var key = ResolvePreferredKey(TextFields, preferredKeys)
            ?? ResolvePreferredKey(DataFields, preferredKeys)
            ?? preferredKeys.FirstOrDefault()
            ?? "Text";

        var target = HasTextSupport ? TextFields : DataFields;
        var order = HasTextSupport ? TextFieldOrder : DataFieldOrder;
        target[key] = value;
        if (!order.Contains(key, StringComparer.OrdinalIgnoreCase))
            order.Add(key);

        RebuildRows();
    }

    private string ResolvePreferredValue(IReadOnlyList<string> keys)
    {
        var textKey = ResolvePreferredKey(TextFields, keys);
        if (textKey is not null && TextFields.TryGetValue(textKey, out var textValue))
            return textValue;

        var dataKey = ResolvePreferredKey(DataFields, keys);
        if (dataKey is not null && DataFields.TryGetValue(dataKey, out var dataValue))
            return dataValue;

        return string.Empty;
    }

    private static string? ResolvePreferredKey(Dictionary<string, string> fields, IReadOnlyList<string> preferredKeys)
    {
        foreach (var key in preferredKeys)
        {
            var exact = fields.Keys.FirstOrDefault(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase));
            if (exact is not null)
                return exact;
        }

        foreach (var key in preferredKeys)
        {
            var contains = fields.Keys.FirstOrDefault(x => x.Contains(key, StringComparison.OrdinalIgnoreCase));
            if (contains is not null)
                return contains;
        }

        return null;
    }

    private string BuildSummary(IReadOnlyList<string> candidates, int maxParts)
    {
        var parts = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var candidate in candidates)
        {
            var key = ResolvePreferredKey(DataFields, new[] { candidate }) ?? ResolvePreferredKey(TextFields, new[] { candidate });
            if (string.IsNullOrWhiteSpace(key))
                continue;

            var value = DataFields.TryGetValue(key, out var dataValue)
                ? dataValue
                : TextFields.TryGetValue(key, out var textValue)
                    ? textValue
                    : string.Empty;

            if (string.IsNullOrWhiteSpace(value))
                continue;

            var part = $"{key}: {value}";
            if (!seen.Add(part))
                continue;

            parts.Add(part);
            if (parts.Count >= maxParts)
                break;
        }

        return string.Join(" | ", parts);
    }

    private string ResolveLongestTextValue()
        => TextFields
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
            .OrderByDescending(kv => kv.Value.Length)
            .Select(kv => kv.Value)
            .FirstOrDefault() ?? string.Empty;

    private string BuildRelationSummary()
    {
        var section = SectionDisplayName;
        if (!HasMeaningfulSection || string.IsNullOrWhiteSpace(section))
            return string.Empty;

        if (section.Contains("merchantitem", StringComparison.OrdinalIgnoreCase) || section.Contains("shop", StringComparison.OrdinalIgnoreCase))
        {
            var merchantId = FirstNonEmpty(TryGetValue(DataFields, "MerchantId", "MerchantID", "NpcId", "NpcID", "ShopId"));
            var itemType = FirstNonEmpty(TryGetValue(DataFields, "ItemType", "Type"));
            var itemTypeId = FirstNonEmpty(TryGetValue(DataFields, "ItemTypeId", "TypeId", "ItemId", "ItemID"));
            var page = FirstNonEmpty(TryGetValue(DataFields, "Page", "Tab", "Slot"));
            var count = FirstNonEmpty(TryGetValue(DataFields, "Count", "BuyCount", "Amount"));

            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(merchantId)) parts.Add($"Merchant {merchantId}");
            if (!string.IsNullOrWhiteSpace(itemType) || !string.IsNullOrWhiteSpace(itemTypeId)) parts.Add($"Item {itemType}:{itemTypeId}".TrimEnd(':'));
            if (!string.IsNullOrWhiteSpace(page)) parts.Add($"Page/Slot {page}");
            if (!string.IsNullOrWhiteSpace(count)) parts.Add($"Count {count}");
            return parts.Count == 0 ? "Shop-related section loaded, but merchant/item link fields were not resolved yet." : "Shop link: " + string.Join(" | ", parts);
        }

        if (section.Contains("merchant", StringComparison.OrdinalIgnoreCase))
        {
            var npcId = FirstNonEmpty(TryGetValue(DataFields, "NpcId", "NpcID", "MerchantId", "MerchantID"));
            var map = FirstNonEmpty(TryGetValue(DataFields, "Map", "MapId", "MapID"));
            var type = FirstNonEmpty(TryGetValue(DataFields, "Type", "ShopType"));
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(npcId)) parts.Add($"NPC/Merchant {npcId}");
            if (!string.IsNullOrWhiteSpace(type)) parts.Add($"Type {type}");
            if (!string.IsNullOrWhiteSpace(map)) parts.Add($"Map {map}");
            return parts.Count == 0 ? "Merchant section loaded. Use the Section filter to inspect related MerchantItem rows." : "Merchant: " + string.Join(" | ", parts);
        }

        if (section.Contains("gate", StringComparison.OrdinalIgnoreCase) || section.Contains("quest", StringComparison.OrdinalIgnoreCase))
        {
            var linkedId = FirstNonEmpty(TryGetValue(DataFields, "NpcId", "NpcID", "GateKeeperId", "GatekeeperId", "QuestId", "QuestID", "MobID", "MobId"));
            return string.IsNullOrWhiteSpace(linkedId) ? string.Empty : $"Linked id: {linkedId}";
        }

        return string.Empty;
    }

    private static string NormalizeSectionName(string? sectionName)
    {
        if (string.IsNullOrWhiteSpace(sectionName))
            return string.Empty;

        var parts = sectionName
            .Split(new[] { '.', '/', '\\' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(part => !IsGenericSectionToken(part))
            .ToList();

        if (parts.Count == 0)
            return string.Empty;

        return string.Join(" / ", parts);
    }

    private static bool IsGenericSectionToken(string token)
        => token.Equals("Fields", StringComparison.OrdinalIgnoreCase)
           || token.Equals("Items", StringComparison.OrdinalIgnoreCase)
           || token.Equals("Entries", StringComparison.OrdinalIgnoreCase)
           || token.Equals("Records", StringComparison.OrdinalIgnoreCase)
           || token.Equals("Values", StringComparison.OrdinalIgnoreCase);

    public bool MatchesRecordFilter(string selectedFilter)
    {
        if (string.IsNullOrWhiteSpace(selectedFilter)
            || string.Equals(selectedFilter, "(All records)", StringComparison.OrdinalIgnoreCase)
            || string.Equals(selectedFilter, "(All items)", StringComparison.OrdinalIgnoreCase)
            || string.Equals(selectedFilter, "(All sections)", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!IsItemDataset)
            return string.Equals(GroupingDisplayName, selectedFilter, StringComparison.OrdinalIgnoreCase);

        return string.Equals(GroupingDisplayName, selectedFilter, StringComparison.OrdinalIgnoreCase);
    }

    private string BuildItemGroupingDisplayName()
    {
        var itemType = TryGetIntValue(DataFields, "ItemType", "Type");

        if (LightGearTypes.Contains(itemType))
            return "Light Gears";
        if (FuryGearTypes.Contains(itemType))
            return "Fury Gears";
        if (WeaponTypes.Contains(itemType))
            return "Weapons";
        if (AccessoryTypes.Contains(itemType))
            return "Accessories";
        if (LapisTypes.Contains(itemType))
            return "Lapis";
        if (CapeTypes.Contains(itemType))
            return "Capes";
        if (MountTypes.Contains(itemType))
            return "Mount";
        if (ConsumableTypes.Contains(itemType))
            return "Consumables";
        if (PetTypes.Contains(itemType))
            return "Pets";
        if (WingTypes.Contains(itemType))
            return "Wings";
        if (CostumeTypes.Contains(itemType))
            return "Costumes";

        return "Other";
    }

    private static int TryGetIntValue(Dictionary<string, string> fields, params string[] candidates)
    {
        var raw = TryGetValue(fields, candidates);
        return int.TryParse(raw, out var value) ? value : 0;
    }

    private static bool IsKnownFieldDescriptor(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        return value.Trim().ToLowerInvariant() switch
        {
            "id" or "itemtype" or "itemtypeid" or "itemname" or "name" or "text" or "description" or "desc" => true,
            _ => false
        };
    }

    private string BuildRawDump()
    {
        var lines = new List<string>
        {
            $"Profile: {Profile.DisplayName}",
            $"Key: {KeySummary}",
            HasMeaningfulSection ? $"Section: {SectionName}" : string.Empty,
            string.Empty,
            "[Data]"
        };

        foreach (var name in EnumerateOrderedFieldNames(DataFieldOrder, DataFields))
            lines.Add($"{name} = {(DataFields.TryGetValue(name, out var value) ? value : string.Empty)}");

        if (TextFields.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add("[Text]");
            foreach (var name in EnumerateOrderedFieldNames(TextFieldOrder, TextFields))
                lines.Add($"{name} = {(TextFields.TryGetValue(name, out var value) ? value : string.Empty)}");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static IEnumerable<string> EnumerateOrderedFieldNames(IReadOnlyList<string> preferredOrder, Dictionary<string, string> fields)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in preferredOrder)
        {
            if (seen.Add(name))
                yield return name;
        }

        foreach (var name in fields.Keys.Where(x => !seen.Contains(x)).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            yield return name;
    }

    private static string TryGetValue(Dictionary<string, string> fields, params string[] keys)
    {
        foreach (var key in keys)
        {
            var actual = fields.Keys.FirstOrDefault(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase));
            if (actual is not null && fields.TryGetValue(actual, out var value))
                return value;
        }
        return string.Empty;
    }

    private static int ReadInt(Dictionary<string, string> fields, params string[] keys)
    {
        foreach (var key in keys)
        {
            var actual = fields.Keys.FirstOrDefault(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase));
            if (actual is null || !fields.TryGetValue(actual, out var value))
                continue;
            if (int.TryParse(value, out var parsed))
                return parsed;
        }
        return 0;
    }

    private static string FirstNonEmpty(params string[] values)
        => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
