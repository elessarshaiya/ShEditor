using System.Linq;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ShEditor.Models;
using ShEditor.Services;

namespace ShEditor;

public partial class IconPickerWindow : Window, INotifyPropertyChanged
{
    private readonly ItemIconService _iconService = new();
    private readonly IconPickerData _data;
    private int _selectedRawIndex;
    private int _selectedResolvedIndex;
    private ImageSource? _selectedPreview;

    public ObservableCollection<IconPickerEntry> Icons { get; } = new();

    public string AtlasName => _data.AtlasName;
    public int ItemType => _data.ItemType;
    public int CurrentRawIndex => _data.CurrentRawIndex;
    public string GridInfo => $"{_data.CellWidth}x{_data.CellHeight} cells | {_data.AtlasPixelWidth}x{_data.AtlasPixelHeight} atlas";

    public int SelectedRawIndex
    {
        get => _selectedRawIndex;
        private set
        {
            if (_selectedRawIndex == value)
                return;
            _selectedRawIndex = value;
            OnPropertyChanged();
        }
    }

    public int SelectedResolvedIndex
    {
        get => _selectedResolvedIndex;
        private set
        {
            if (_selectedResolvedIndex == value)
                return;
            _selectedResolvedIndex = value;
            OnPropertyChanged();
        }
    }

    public ImageSource? SelectedPreview
    {
        get => _selectedPreview;
        private set
        {
            if (ReferenceEquals(_selectedPreview, value))
                return;
            _selectedPreview = value;
            OnPropertyChanged();
        }
    }

    public IconPickerWindow(IconPickerData data)
    {
        _data = data;
        InitializeComponent();
        DataContext = this;
        Loaded += IconPickerWindow_Loaded;
    }

    private async void IconPickerWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= IconPickerWindow_Loaded;

        try
        {
            BuildIconList();
            SelectRawIndex(_data.CurrentRawIndex);
            LoadingText.Text = $"Loaded {Icons.Count:N0} icons.";
            await System.Threading.Tasks.Task.CompletedTask;
        }
        catch (Exception ex)
        {
            LoadingText.Text = "Icon atlas could not be loaded.";
            MessageBox.Show(this,
                "The icon picker could not load the atlas.\n\n" + ex.Message,
                "ShEditor Icon Picker",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Close();
        }
    }

    private void BuildIconList()
    {
        Icons.Clear();
        var columns = Math.Max(1, _data.AtlasPixelWidth / _data.CellWidth);
        var rows = Math.Max(1, _data.AtlasPixelHeight / _data.CellHeight);
        var total = Math.Max(1, columns * rows);

        for (var resolvedIndex = 0; resolvedIndex < total; resolvedIndex++)
        {
            var rawIndex = _data.StartIndex + resolvedIndex;
            var image = _iconService.GetPreviewForRawIndex(_data, rawIndex);
            if (image is null)
                continue;

            Icons.Add(new IconPickerEntry
            {
                RawIndex = rawIndex,
                ResolvedIndex = resolvedIndex,
                Image = image
            });
        }
    }

    private void Accept_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void IconsListBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (IconsListBox.SelectedItem is IconPickerEntry entry)
            SelectRawIndex(entry.RawIndex);
    }

    private void IconsListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (IconsListBox.SelectedItem is not IconPickerEntry)
            return;

        DialogResult = true;
    }

    private void SelectRawIndex(int rawIndex)
    {
        var columns = Math.Max(1, _data.AtlasPixelWidth / _data.CellWidth);
        var rows = Math.Max(1, _data.AtlasPixelHeight / _data.CellHeight);
        var maxResolvedIndex = Math.Max(0, (columns * rows) - 1);

        var resolvedIndex = rawIndex - _data.StartIndex;
        if (resolvedIndex < 0)
            resolvedIndex = 0;
        else if (resolvedIndex > maxResolvedIndex)
            resolvedIndex = maxResolvedIndex;

        var clampedRawIndex = resolvedIndex + _data.StartIndex;
        SelectedRawIndex = clampedRawIndex;
        SelectedResolvedIndex = resolvedIndex;
        SelectedPreview = _iconService.GetPreviewForRawIndex(_data, clampedRawIndex);

        var entry = Icons.FirstOrDefault(x => x.RawIndex == clampedRawIndex);
        if (entry is not null && !ReferenceEquals(IconsListBox.SelectedItem, entry))
            IconsListBox.SelectedItem = entry;

        IconsListBox.ScrollIntoView(entry ?? Icons.FirstOrDefault());
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
