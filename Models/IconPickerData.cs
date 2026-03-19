using System.Windows.Media.Imaging;

namespace ShEditor.Models;

public sealed class IconPickerData
{
    public required string AtlasName { get; init; }
    public required string AtlasPath { get; init; }
    public required int ItemType { get; init; }
    public required int CurrentRawIndex { get; init; }
    public required int CellWidth { get; init; }
    public required int CellHeight { get; init; }
    public required int StartIndex { get; init; }
    public required int AtlasPixelWidth { get; init; }
    public required int AtlasPixelHeight { get; init; }
    public required BitmapSource AtlasImage { get; init; }
}
