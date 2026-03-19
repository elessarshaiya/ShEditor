using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ShEditor.Models;
using ShEditor.Profiles;

namespace ShEditor.Services;

public sealed class ItemIconService
{
    private readonly DdsImageDecoder _ddsDecoder = new();
    private readonly Dictionary<string, BitmapSource> _atlasCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ImageSource> _cellCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<string, string>> _iconFileLookupCache = new(StringComparer.OrdinalIgnoreCase);

    public void ResolveIcons(IEnumerable<SDataRecord> items, DataFolderContext? workspace)
    {
        foreach (var item in items)
            ApplyIcon(item, workspace);
    }

    public void ApplyIcon(SDataRecord item, DataFolderContext? workspace)
    {
        item.IconImage = null;
        item.ResolvedIconAtlas = string.Empty;
        item.ResolvedIconIndex = string.Empty;
        item.ResolvedIconNote = string.Empty;

        if (!item.SupportsIcons)
        {
            item.ResolvedIconNote = "No icon preview for this dataset";
            return;
        }

        if (!TryResolveAtlasContext(item, workspace, out var profile, out var atlasPath, out var note))
        {
            item.ResolvedIconNote = note;
            if (!string.IsNullOrWhiteSpace(atlasPath))
                item.ResolvedIconAtlas = Path.GetFileName(atlasPath);
            return;
        }

        if (profile is null || string.IsNullOrWhiteSpace(atlasPath))
        {
            item.ResolvedIconNote = "Icon atlas context is incomplete";
            return;
        }

        var resolvedProfile = profile;
        var resolvedAtlasPath = atlasPath;

        if (!TryResolveIndex(item, resolvedProfile, out var index))
        {
            item.ResolvedIconNote = "Icon index not found";
            item.ResolvedIconAtlas = Path.GetFileName(resolvedAtlasPath);
            return;
        }

        try
        {
            var image = GetCellImage(resolvedAtlasPath, resolvedProfile, index);
            item.IconImage = image;
            item.ResolvedIconAtlas = Path.GetFileName(resolvedAtlasPath);
            item.ResolvedIconIndex = index.ToString(CultureInfo.InvariantCulture);
            var atlasHint = resolvedProfile.GenericAtlasNumber is int generic ? $"generic atlas {generic}" : resolvedProfile.AtlasFileName;
            item.ResolvedIconNote = $"{resolvedProfile.SourceTag} | {atlasHint} | {resolvedProfile.CellWidth}x{resolvedProfile.CellHeight}";
        }
        catch (Exception ex)
        {
            item.ResolvedIconAtlas = Path.GetFileName(resolvedAtlasPath);
            item.ResolvedIconIndex = index.ToString(CultureInfo.InvariantCulture);
            item.ResolvedIconNote = ex.Message;
        }
    }

    public bool TrySetIconIndex(SDataRecord item, DataFolderContext? workspace, string rawValue)
    {
        if (!TrySetIconIndexCore(item, rawValue))
            return false;

        ApplyIcon(item, workspace);
        return true;
    }

    public bool TryBuildPicker(SDataRecord item, DataFolderContext? workspace, out IconPickerData? pickerData)
    {
        pickerData = null;

        if (!TryResolveAtlasContext(item, workspace, out var profile, out var atlasPath, out _))
            return false;

        if (profile is null || string.IsNullOrWhiteSpace(atlasPath))
            return false;

        var resolvedProfile = profile;
        var resolvedAtlasPath = atlasPath;
        var atlas = GetAtlas(resolvedAtlasPath);
        pickerData = new IconPickerData
        {
            AtlasName = Path.GetFileName(resolvedAtlasPath),
            AtlasPath = resolvedAtlasPath,
            ItemType = item.ItemType,
            CurrentRawIndex = ResolveCurrentRawIndex(item, resolvedProfile),
            CellWidth = resolvedProfile.CellWidth,
            CellHeight = resolvedProfile.CellHeight,
            StartIndex = resolvedProfile.StartIndex,
            AtlasPixelWidth = atlas.PixelWidth,
            AtlasPixelHeight = atlas.PixelHeight,
            AtlasImage = atlas
        };
        return true;
    }

    private bool TrySetIconIndexCore(SDataRecord item, string rawValue)
    {
        var profile = ItemIconProfile.FindForType(item.ItemType);
        if (profile is null)
            return false;

        var fieldName = ResolveIndexFieldName(item, profile) ?? profile.IndexFieldCandidates.FirstOrDefault() ?? "Icon";
        if (!item.DataFieldOrder.Contains(fieldName, StringComparer.OrdinalIgnoreCase))
            item.DataFieldOrder.Add(fieldName);

        item.DataFields[fieldName] = rawValue.Trim();
        item.RebuildRows();
        return true;
    }

    private bool TryResolveAtlasContext(SDataRecord item, DataFolderContext? workspace, out ItemIconProfile? profile, out string? atlasPath, out string note)
    {
        profile = null;
        atlasPath = null;
        note = string.Empty;

        if (workspace is null || !workspace.HasIconFolder)
        {
            note = "No icon folder";
            return false;
        }

        profile = ItemIconProfile.FindForType(item.ItemType);
        if (profile is null)
        {
            note = "No icon mapping/profile for this type yet";
            return false;
        }

        atlasPath = ResolveAtlasPath(workspace.IconFolderPath!, profile);
        if (atlasPath is null)
        {
            note = $"Atlas not found for type {item.ItemType}";
            return false;
        }

        return true;
    }

    private static string? ResolveIndexFieldName(SDataRecord item, ItemIconProfile profile)
    {
        foreach (var candidate in profile.IndexFieldCandidates)
        {
            var actual = item.DataFields.Keys.FirstOrDefault(x => string.Equals(x, candidate, StringComparison.OrdinalIgnoreCase));
            if (actual is not null)
                return actual;
        }

        return null;
    }

    private int ResolveCurrentRawIndex(SDataRecord item, ItemIconProfile profile)
    {
        foreach (var name in profile.IndexFieldCandidates)
        {
            var actual = item.DataFields.Keys.FirstOrDefault(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
            if (actual is null || !item.DataFields.TryGetValue(actual, out var raw))
                continue;

            if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                return parsed;
        }

        return profile.StartIndex;
    }

    private bool TryResolveIndex(SDataRecord item, ItemIconProfile profile, out int index)
    {
        var stored = ResolveCurrentRawIndex(item, profile);
        index = NormalizeStoredIconIndex(stored, profile.StartIndex);
        return true;
    }


    private static int NormalizeStoredIconIndex(int storedIndex, int startIndex)
    {
        // Most Shaiya icon atlases are easier to reason about as zero-based grids.
        // If a profile ever declares a non-zero start index, translate the stored
        // value back to a zero-based atlas cell while keeping negative/empty cases safe.
        var normalized = storedIndex - startIndex;
        return normalized < 0 ? 0 : normalized;
    }

    public ImageSource? GetPreviewForRawIndex(IconPickerData data, int rawIndex)
    {
        var columns = Math.Max(1, data.AtlasPixelWidth / data.CellWidth);
        var rows = Math.Max(1, data.AtlasPixelHeight / data.CellHeight);
        var maxResolvedIndex = Math.Max(0, (columns * rows) - 1);

        var resolvedIndex = NormalizeStoredIconIndex(rawIndex, data.StartIndex);
        if (resolvedIndex < 0)
            resolvedIndex = 0;
        else if (resolvedIndex > maxResolvedIndex)
            resolvedIndex = maxResolvedIndex;

        try
        {
            return GetCellImage(data.AtlasPath, data.CellWidth, data.CellHeight, resolvedIndex);
        }
        catch
        {
            return null;
        }
    }

    private ImageSource GetCellImage(string atlasPath, ItemIconProfile profile, int index)
        => GetCellImage(atlasPath, profile.CellWidth, profile.CellHeight, index);

    private ImageSource GetCellImage(string atlasPath, int cellWidth, int cellHeight, int index)
    {
        var cacheKey = $"{atlasPath}|{cellWidth}|{cellHeight}|{index}";
        if (_cellCache.TryGetValue(cacheKey, out var cached))
            return cached;

        var atlas = GetAtlas(atlasPath);
        var columns = Math.Max(1, atlas.PixelWidth / cellWidth);
        var x = (index % columns) * cellWidth;
        var y = (index / columns) * cellHeight;

        if (x + cellWidth > atlas.PixelWidth || y + cellHeight > atlas.PixelHeight)
            throw new InvalidOperationException("Icon index is outside atlas bounds.");

        var crop = new CroppedBitmap(atlas, new Int32Rect(x, y, cellWidth, cellHeight));
        crop.Freeze();
        _cellCache[cacheKey] = crop;
        return crop;
    }

    private string? ResolveAtlasPath(string iconFolderPath, ItemIconProfile profile)
    {
        var lookup = GetIconFileLookup(iconFolderPath);

        foreach (var candidate in ItemIconProfile.EnumerateAtlasCandidates(profile))
        {
            var direct = Path.Combine(iconFolderPath, candidate);
            if (File.Exists(direct))
                return direct;

            if (lookup.TryGetValue(candidate, out var recursiveHit))
                return recursiveHit;
        }

        return null;
    }

    private Dictionary<string, string> GetIconFileLookup(string iconFolderPath)
    {
        if (_iconFileLookupCache.TryGetValue(iconFolderPath, out var cached))
            return cached;

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(iconFolderPath))
        {
            foreach (var file in Directory.EnumerateFiles(iconFolderPath, "*.dds", SearchOption.AllDirectories))
            {
                var name = Path.GetFileName(file);
                if (!map.ContainsKey(name))
                    map[name] = file;
            }
        }

        _iconFileLookupCache[iconFolderPath] = map;
        return map;
    }

    private BitmapSource GetAtlas(string atlasPath)
    {
        if (_atlasCache.TryGetValue(atlasPath, out var cached))
            return cached;

        BitmapSource atlas;
        if (atlasPath.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
            atlas = _ddsDecoder.Load(atlasPath);
        else
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(atlasPath, UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            atlas = bitmap;
        }

        _atlasCache[atlasPath] = atlas;
        return atlas;
    }
}
