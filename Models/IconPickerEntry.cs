using System.Windows.Media;

namespace ShEditor.Models;

public sealed class IconPickerEntry
{
    public required int RawIndex { get; init; }
    public required int ResolvedIndex { get; init; }
    public required ImageSource Image { get; init; }
    public string Label => RawIndex.ToString();
}
