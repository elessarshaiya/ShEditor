namespace ShEditor.Profiles;

public sealed record ItemIconProfile(
    int ItemType,
    string AtlasFileName,
    int CellWidth,
    int CellHeight,
    int StartIndex,
    IReadOnlyList<string> IndexFieldCandidates,
    string SourceTag,
    int? GenericAtlasNumber = null)
{
    private static readonly string[] s_indexFields =
    {
        "Icon", "Image", "IconID", "IconIndex", "Pic"
    };

    private static readonly Dictionary<int, string> s_directOverrides = new()
    {
        // Studio special groups
        [25] = "icon_somo.dds",
        [27] = "icon_quest.dds",
        [28] = "icon_quest.dds",
        [29] = "icon_quest.dds",
        [30] = "icon_rapis.dds",
        [38] = "icon_somo.dds",
        [41] = "icon_somo.dds",
        [42] = "icon_somo.dds",
        [43] = "icon_somo.dds",
        [44] = "icon_somo.dds",
        [78] = "icon_somo1.dds",
        [79] = "icon_somo1.dds",
        [80] = "icon_somo1.dds",
        [94] = "icon_somo.dds",
        [95] = "icon_rapis.dds",
        [98] = "icon_rapis.dds",
        [99] = "icon_quest2.dds",
        [100] = "icon_somo2.dds",
        [101] = "icon_somo2.dds",
        [102] = "icon_somo3.dds",
        [103] = "icon_somo3.dds",
        [120] = "icon_pet.dds",
        [121] = "icon_wing.dds",

        // Game-verified EP8 additions / widened groups
        [122] = "icon_wing.dds",
        [123] = "icon_123_pet.dds",
        [125] = "icon_125_mount.dds",
        [128] = "icon_128_questitem.dds",
        [130] = "icon_130_serviceitems.dds",
        [150] = "icon_DualLayer.dds",
        [151] = "icon_DualLayer.dds",
    };

    private static readonly Dictionary<int, int> s_genericAliasMap = new()
    {
        // Studio generic alias table converted fully to decimal.
        [1] = 1,   [45] = 1,
        [2] = 2,   [46] = 2,
        [3] = 3,   [47] = 3,
        [4] = 4,   [48] = 4,
        [5] = 5,   [49] = 5, [50] = 5,
        [6] = 6,   [51] = 6, [52] = 6,
        [7] = 7,   [53] = 7, [54] = 7,
        [8] = 8,   [55] = 8, [56] = 8,
        [9] = 9,   [57] = 9,
        [10] = 10, [58] = 10,
        [11] = 11, [59] = 11,
        [12] = 12, [60] = 12, [61] = 12,
        [13] = 13, [62] = 13, [63] = 13,
        [14] = 14, [64] = 14,
        [15] = 15, [65] = 15,
        [16] = 16, [66] = 16, [72] = 16,
        [17] = 17, [67] = 17, [73] = 17,
        [18] = 18, [68] = 18, [74] = 18,
        [19] = 19, [69] = 19,
        [20] = 20, [70] = 20, [76] = 20,
        [21] = 21, [71] = 21, [77] = 21,
        [22] = 22, [37] = 22,
        [23] = 23, [96] = 23,
        [24] = 24,
        [31] = 31, [81] = 31, [87] = 31,
        [32] = 32, [82] = 32, [88] = 32,
        [33] = 33, [83] = 33, [89] = 33,
        [34] = 34, [84] = 34,
        [35] = 35, [85] = 35, [91] = 35,
        [36] = 36, [86] = 36, [92] = 36,
        [39] = 39,
        [40] = 40, [97] = 40,
    };

    public static ItemIconProfile? FindForType(int itemType)
    {
        if (s_directOverrides.TryGetValue(itemType, out var directAtlas))
        {
            return new ItemIconProfile(
                itemType,
                directAtlas,
                32,
                32,
                1,
                s_indexFields,
                "DirectOverride");
        }

        if (s_genericAliasMap.TryGetValue(itemType, out var atlasNumber))
        {
            return new ItemIconProfile(
                itemType,
                FormatPrimaryGenericAtlasName(atlasNumber),
                32,
                32,
                1,
                s_indexFields,
                $"GenericAlias->Atlas{atlasNumber}",
                atlasNumber);
        }

        // Safe fallback for unresolved but still common generic range.
        if (itemType >= 1 && itemType <= 41)
        {
            return new ItemIconProfile(
                itemType,
                FormatPrimaryGenericAtlasName(itemType),
                32,
                32,
                1,
                s_indexFields,
                $"GenericRangeFallback->{itemType}",
                itemType);
        }

        return null;
    }

    public static IEnumerable<string> EnumerateAtlasCandidates(ItemIconProfile profile)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(profile.AtlasFileName) && seen.Add(profile.AtlasFileName))
            yield return profile.AtlasFileName;

        if (profile.GenericAtlasNumber is not int n)
            yield break;

        foreach (var name in EnumerateGenericFamilyNames(n))
        {
            if (seen.Add(name))
                yield return name;
        }
    }

    private static IEnumerable<string> EnumerateGenericFamilyNames(int atlasNumber)
    {
        var primary = FormatPrimaryGenericAtlasName(atlasNumber);
        yield return primary;

        var alt = FormatAlternateGenericAtlasName(atlasNumber);
        if (!string.Equals(alt, primary, StringComparison.OrdinalIgnoreCase))
            yield return alt;

        // Some data folders may contain the non-padded variant too.
        var plain = $"{atlasNumber}.dds";
        if (!string.Equals(plain, primary, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(plain, alt, StringComparison.OrdinalIgnoreCase))
            yield return plain;
    }

    private static string FormatPrimaryGenericAtlasName(int atlasNumber)
        => atlasNumber < 10 ? $"0{atlasNumber}.dds" : $"{atlasNumber}.dds";

    private static string FormatAlternateGenericAtlasName(int atlasNumber)
        => atlasNumber < 10 ? $"10{atlasNumber}.dds" : $"1{atlasNumber}.dds";
}
