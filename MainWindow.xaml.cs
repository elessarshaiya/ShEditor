using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ShEditor.Models;
using ShEditor.Services;

namespace ShEditor;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private readonly DataFolderWorkspaceService _workspaceService = new();
    private readonly ParsecBinarySDataService _sdataService = new();
    private readonly SeparatedCsvService _csvService = new();
    private readonly ItemIconService _iconService = new();

    private DataFolderContext? _workspace;
    private SDataDocument? _document;
    private SDataRecord? _selectedRecord;

    public ObservableCollection<SDataRecord> FilteredRecords { get; } = new();
    public ObservableCollection<string> SectionFilters { get; } = new();

    private string _selectedSectionFilter = "(All records)";

    public string AppVersion => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "2.0.0";
    public string CurrentProfileName => _document?.Profile.DisplayName ?? "No dataset loaded";
    public bool HasTextDocument => _document?.HasText == true;
    public string FilterLabel => IsItemDataset ? "Group" : "Section";

    private bool IsItemDataset => _document?.Profile.DataFileStem.Equals("DBItemData", StringComparison.OrdinalIgnoreCase) == true;

    public string SelectedSectionFilter
    {
        get => _selectedSectionFilter;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? (IsItemDataset ? "(All items)" : "(All records)") : value;
            if (string.Equals(_selectedSectionFilter, normalized, StringComparison.Ordinal))
                return;
            _selectedSectionFilter = normalized;
            OnPropertyChanged();
            RebuildFilteredItems();
        }
    }

    public SDataRecord? SelectedRecord
    {
        get => _selectedRecord;
        set
        {
            if (_selectedRecord == value)
                return;
            _selectedRecord = value;
            OnPropertyChanged();
        }
    }

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        DetectWorkspaceFromAppBase();
    }

    private void SelectDataFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Select your Shaiya Data folder" };
        if (!string.IsNullOrWhiteSpace(_workspace?.DataFolderPath) && Directory.Exists(_workspace.DataFolderPath))
            dialog.InitialDirectory = _workspace.DataFolderPath;
        else if (Directory.Exists(AppContext.BaseDirectory))
            dialog.InitialDirectory = AppContext.BaseDirectory;

        if (dialog.ShowDialog(this) != true)
            return;

        _workspace = _workspaceService.BuildContext(dialog.FolderName);
        PopulatePrimarySDataOptions();
        UpdateWorkspaceUi();
        ResetLoadedDocument();
        UpdateFilterUi();
        SetStatus("Data folder selected. Choose a dataset and load it.");
    }

    private void LoadPair_Click(object sender, RoutedEventArgs e) => LoadDocument(loadText: true);
    private void LoadDataOnly_Click(object sender, RoutedEventArgs e) => LoadDocument(loadText: false);
    private void OpenWorkingFolder_Click(object sender, RoutedEventArgs e) => OpenFolder(_workspace?.DataFolderPath ?? AppContext.BaseDirectory);

    private void ShowAbout_Click(object sender, RoutedEventArgs e)
    {
        var message = $"ShEditor{Environment.NewLine}Version {AppVersion}{Environment.NewLine}{Environment.NewLine}Generic editor for Shaiya SData files with profile-based summaries, CSV round-trips, and item icon preview support.";
        MessageBox.Show(this,
            message,
            "About ShEditor",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void PrimarySDataComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_workspace is null)
            return;

        var selectedDisplay = PrimarySDataComboBox.SelectedItem as string;
        var selectedPath = _workspace.PrimarySDataPaths.FirstOrDefault(path =>
            GetSDataDisplayName(path).Equals(selectedDisplay, StringComparison.OrdinalIgnoreCase));
        _workspaceService.SelectPrimary(_workspace, selectedPath);
        UpdateWorkspaceUi();
        ResetLoadedDocument();
        UpdateFilterUi();
        SetStatus(_workspace.HasSelectedPrimary
            ? $"Selected dataset: {GetSDataDisplayName(_workspace.SelectedPrimarySDataPath)}"
            : "No dataset selected.");
    }

    private void ExportDataCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!EnsureDocumentLoaded())
                return;

            var path = Path.Combine(GetDefaultExportDirectory(), GetSelectedPrimaryCsvFileName());
            _csvService.ExportData(path, _document!.Records);
            SetStatus("Data CSV exported: " + path);
            MessageBox.Show(this, $"Data CSV exported successfully.{Environment.NewLine}{Environment.NewLine}{path}", "Export Data CSV", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ImportDataCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!EnsureDocumentLoaded())
                return;

            var path = Path.Combine(GetDefaultExportDirectory(), GetSelectedPrimaryCsvFileName());
            if (!File.Exists(path))
            {
                MessageBox.Show(this, $"Primary CSV could not be found in the Data folder.{Environment.NewLine}{Environment.NewLine}Expected path:{Environment.NewLine}{path}", "Import Data CSV", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var updated = _csvService.ImportData(path, _document!.Records);
            RefreshAllItemIcons();
            RebuildFilteredItems();
            SetStatus($"Data CSV import completed. Updated rows: {updated:N0}");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void SaveDataSData_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!EnsureDocumentLoaded())
                return;

            _sdataService.SaveData(_workspace!.ParsecDllPath!, _document!, CreateBackupBox.IsChecked == true);
            var primaryName = Path.GetFileName(_workspace?.SelectedPrimarySDataPath) ?? "selected SData";
            SetStatus(primaryName + " was written successfully.");
            MessageBox.Show(this, primaryName + " was saved successfully.", "Save Data SData", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ExportTextCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!EnsureTextLoaded())
                return;

            var path = Path.Combine(GetDefaultExportDirectory(), GetSelectedTextCsvFileName());
            _csvService.ExportText(path, _document!.Records);
            SetStatus("Text CSV exported: " + path);
            MessageBox.Show(this, $"Text CSV exported successfully.{Environment.NewLine}{Environment.NewLine}{path}", "Export Text CSV", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ImportTextCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!EnsureTextLoaded())
                return;

            var path = Path.Combine(GetDefaultExportDirectory(), GetSelectedTextCsvFileName());
            if (!File.Exists(path))
            {
                MessageBox.Show(this, $"Auto-matched text CSV could not be found in the Data folder.{Environment.NewLine}{Environment.NewLine}Expected path:{Environment.NewLine}{path}", "Import Text CSV", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var updated = _csvService.ImportText(path, _document!.Records);
            RebuildFilteredItems();
            SetStatus($"Text CSV import completed. Updated rows: {updated:N0}");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void SaveTextSData_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!EnsureTextLoaded())
                return;

            _sdataService.SaveText(_workspace!.ParsecDllPath!, _document!, CreateBackupBox.IsChecked == true);
            var textName = Path.GetFileName(_workspace?.SelectedTextSDataPath) ?? "text SData";
            SetStatus(textName + " was written successfully.");
            MessageBox.Show(this, textName + " was saved successfully.", "Save Text SData", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => RebuildFilteredItems();

    private void SectionFilterComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SectionFilterComboBox.SelectedItem is string selected)
            SelectedSectionFilter = selected;
    }

    private void DisplayNameBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (SelectedRecord is null || sender is not TextBox box)
            return;
        SelectedRecord.UpdateSummaryName(box.Text);
        SetStatus($"Display name updated for {SelectedRecord.Key}.");
    }

    private void DescriptionBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (SelectedRecord is null || sender is not TextBox box)
            return;
        SelectedRecord.UpdateSummaryDescription(box.Text);
        SetStatus($"Description updated for {SelectedRecord.Key}.");
    }

    private void IconIndexBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (SelectedRecord is null || sender is not TextBox box)
            return;

        if (!_iconService.TrySetIconIndex(SelectedRecord, _workspace, box.Text))
        {
            SetStatus($"Icon field could not be updated for {SelectedRecord.Key}.");
            return;
        }

        RecordsGrid.Items.Refresh();
        SetStatus($"Icon index updated for {SelectedRecord.Key} -> {SelectedRecord.ResolvedIconIndex}.");
    }

    private void RefreshIcon_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRecord is null)
            return;

        _iconService.ApplyIcon(SelectedRecord, _workspace);
        RecordsGrid.Items.Refresh();
        SetStatus($"Icon refreshed for {SelectedRecord.Key}.");
    }

    private void PickIcon_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (SelectedRecord is null)
                return;

            if (!_iconService.TryBuildPicker(SelectedRecord, _workspace, out var pickerData) || pickerData is null)
            {
                MessageBox.Show(this,
                    "This record does not have an icon atlas profile yet, or the atlas file could not be resolved from Data/interface/icon.",
                    "Icon picker",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var picker = new IconPickerWindow(pickerData) { Owner = this };
            if (picker.ShowDialog() != true)
                return;

            if (!_iconService.TrySetIconIndex(SelectedRecord, _workspace, picker.SelectedRawIndex.ToString()))
                return;

            RecordsGrid.Items.Refresh();
            SetStatus($"Icon picked for {SelectedRecord.Key} -> {picker.SelectedRawIndex}.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void DetectWorkspaceFromAppBase()
    {
        _workspace = _workspaceService.DetectFromStartDirectory(AppContext.BaseDirectory);
        PopulatePrimarySDataOptions();
        UpdateWorkspaceUi();
        SetStatus(BuildWorkspaceStatus());
    }

    private void PopulatePrimarySDataOptions()
    {
        PrimarySDataComboBox.ItemsSource = null;

        if (_workspace is null)
        {
            AutoTextText.Text = "(none)";
            return;
        }

        var displayNames = _workspace.PrimarySDataPaths
            .Select(GetSDataDisplayName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        PrimarySDataComboBox.ItemsSource = displayNames;
        PrimarySDataComboBox.SelectedItem = _workspace.HasSelectedPrimary ? GetSDataDisplayName(_workspace.SelectedPrimarySDataPath) : null;
        AutoTextText.Text = _workspace.HasSelectedText ? GetSDataDisplayName(_workspace.SelectedTextSDataPath) : "(no matching text dataset found)";
    }

    private void ResetLoadedDocument()
    {
        _document = null;
        FilteredRecords.Clear();
        SectionFilters.Clear();
        SectionFilters.Add("(All records)");
        _selectedSectionFilter = "(All records)";
        SectionFilterComboBox.ItemsSource = SectionFilters;
        SectionFilterComboBox.SelectedIndex = 0;
        SelectedRecord = null;
        RecordCountText.Text = "Showing 0 / 0";
        EpisodeText.Text = "Episode: -";
        ProfileText.Text = "Profile: -";
        IconSupportText.Text = _workspace?.HasIconFolder == true ? "Icons: detected" : "Icons: -";
        OnPropertyChanged(nameof(CurrentProfileName));
        OnPropertyChanged(nameof(HasTextDocument));
    }

    private void UpdateWorkspaceUi()
    {
        if (_workspace is null)
        {
            DataFolderText.Text = "Data folder not selected";
            WorkspaceText.Text = "Select a Data folder to detect SData files and optional client icons.";
            AutoTextText.Text = "(none)";
            IconSupportText.Text = "Icons: -";
            ProfileText.Text = "Profile: -";
            EpisodeText.Text = "Episode: -";
            UpdateFilterUi();
            return;
        }

        DataFolderText.Text = _workspace.DataFolderPath;
        WorkspaceText.Text = $"Parsec: {ShortPath(_workspace.ParsecDllPath)}";
        AutoTextText.Text = _workspace.HasSelectedText ? GetSDataDisplayName(_workspace.SelectedTextSDataPath) : "(no matching text dataset found)";
        IconSupportText.Text = _workspace.HasIconFolder ? "Icons: interface/icon detected" : "Icons: not found";
        if (_document is null)
            EpisodeText.Text = "Episode: auto-detect";
    }

    private string BuildWorkspaceStatus()
    {
        if (_workspace is null)
            return "Workspace not ready.";
        return $"Workspace ready | Data: {ShortPath(_workspace.DataFolderPath)} | Primary: {ShortPath(_workspace.SelectedPrimarySDataPath)} | Parsec: {ShortPath(_workspace.ParsecDllPath)}";
    }

    private void LoadDocument(bool loadText)
    {
        try
        {
            if (!ValidateWorkspace(loadText))
                return;

            var primaryName = Path.GetFileName(_workspace!.SelectedPrimarySDataPath);
            var textName = Path.GetFileName(_workspace.SelectedTextSDataPath);
            SetStatus(loadText ? $"Loading {primaryName} + {textName}..." : $"Loading {primaryName}...");
            _document = _sdataService.Load(_workspace.ParsecDllPath!, _workspace.SelectedPrimarySDataPath!, loadText ? _workspace.SelectedTextSDataPath : null);
            RefreshAllItemIcons();
            RebuildSectionFilters();
            UpdateFilterUi();
            RebuildFilteredItems();
            SelectedRecord = FilteredRecords.FirstOrDefault();
            EpisodeText.Text = "Episode: " + _document.EpisodeName;
            ProfileText.Text = "Profile: " + _document.Profile.DisplayName;
            OnPropertyChanged(nameof(CurrentProfileName));
            OnPropertyChanged(nameof(HasTextDocument));

            SetStatus(loadText
                ? $"Loaded {_document.Records.Count:N0} rows with text support from {Path.GetFileName(_workspace.SelectedPrimarySDataPath)}."
                : $"Loaded {_document.Records.Count:N0} rows from {Path.GetFileName(_workspace.SelectedPrimarySDataPath)}.");
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void RefreshAllItemIcons()
    {
        if (_document is null)
            return;
        _iconService.ResolveIcons(_document.Records, _workspace);
    }

    private bool ValidateWorkspace(bool requireText)
    {
        if (_workspace is null)
        {
            MessageBox.Show(this, "Select or auto-detect a Data folder first.", "Workspace missing", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        if (!_workspace.HasParsec || !File.Exists(_workspace.ParsecDllPath))
        {
            MessageBox.Show(this,
                "Parsec.dll could not be resolved for the selected Data folder. Put it next to the executable, inside Data\\Defs, or next to the project root.",
                "Missing dependency",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }
        if (!_workspace.HasSelectedPrimary || !File.Exists(_workspace.SelectedPrimarySDataPath))
        {
            MessageBox.Show(this, "Choose a primary SData file from the selected Data folder first.", "Missing file", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        if (requireText && (!_workspace.HasSelectedText || !File.Exists(_workspace.SelectedTextSDataPath)))
        {
            MessageBox.Show(this, "No matching text SData was found next to the selected primary file.", "Missing file", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        return true;
    }

    private bool EnsureDocumentLoaded()
    {
        if (_document is not null && _workspace is not null)
            return true;
        MessageBox.Show(this, "Load the selected primary SData first.", "No document loaded", MessageBoxButton.OK, MessageBoxImage.Information);
        return false;
    }

    private bool EnsureTextLoaded()
    {
        if (_document?.HasText == true)
            return true;
        MessageBox.Show(this, "Load Pair first if you want to work with the auto-matched text SData.", "Text not loaded", MessageBoxButton.OK, MessageBoxImage.Information);
        return false;
    }

    private void RebuildFilteredItems()
    {
        FilteredRecords.Clear();
        if (_document is null)
        {
            UpdateRecordCount();
            return;
        }

        var search = SearchBox.Text.Trim();
        IEnumerable<SDataRecord> records = _document.Records.Where(record => !record.IsLikelyMetadataRecord);

        if (!string.IsNullOrWhiteSpace(SelectedSectionFilter)
            && !string.Equals(SelectedSectionFilter, "(All records)", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(SelectedSectionFilter, "(All items)", StringComparison.OrdinalIgnoreCase))
        {
            records = records.Where(record => record.MatchesRecordFilter(SelectedSectionFilter));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            records = records.Where(record =>
                record.Key.Contains(search, StringComparison.OrdinalIgnoreCase)
                || record.IdText.Contains(search, StringComparison.OrdinalIgnoreCase)
                || record.SectionDisplayName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || record.GroupingDisplayName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || record.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || record.Description.Contains(search, StringComparison.OrdinalIgnoreCase)
                || record.SummaryLine.Contains(search, StringComparison.OrdinalIgnoreCase)
                || record.MetaLine.Contains(search, StringComparison.OrdinalIgnoreCase)
                || record.RelationSummary.Contains(search, StringComparison.OrdinalIgnoreCase)
                || record.ResolvedIconAtlas.Contains(search, StringComparison.OrdinalIgnoreCase)
                || record.ResolvedIconNote.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var record in records)
            FilteredRecords.Add(record);

        if (SelectedRecord is not null && !FilteredRecords.Contains(SelectedRecord))
            SelectedRecord = FilteredRecords.FirstOrDefault();

        UpdateRecordCount();
    }

    private void UpdateRecordCount()
    {
        var visibleBaseRecords = _document?.Records.Where(x => !x.IsLikelyMetadataRecord).ToList() ?? new List<SDataRecord>();
        var total = visibleBaseRecords.Count;
        var groupCount = visibleBaseRecords.Select(x => x.GroupingDisplayName).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        RecordCountText.Text = IsItemDataset
            ? $"Showing {FilteredRecords.Count:N0} / {total:N0} | Groups {groupCount:N0}"
            : $"Showing {FilteredRecords.Count:N0} / {total:N0} | Sections {groupCount:N0}";
    }

    private void RebuildSectionFilters()
    {
        SectionFilters.Clear();

        if (IsItemDataset)
        {
            var itemFilters = new[]
            {
                "(All items)",
                "Light Gears",
                "Fury Gears",
                "Weapons",
                "Accessories",
                "Lapis",
                "Capes",
                "Mount",
                "Consumables",
                "Pets",
                "Wings",
                "Costumes"
            };

            foreach (var filter in itemFilters.Where(filter => filter.StartsWith("(") || _document?.Records.Any(record => record.MatchesRecordFilter(filter)) == true))
                SectionFilters.Add(filter);
        }
        else
        {
            SectionFilters.Add("(All records)");
            if (_document is not null)
            {
                foreach (var section in _document.Records
                             .Select(x => x.SectionDisplayName)
                             .Where(x => !string.IsNullOrWhiteSpace(x))
                             .Distinct(StringComparer.OrdinalIgnoreCase)
                             .OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    SectionFilters.Add(section);
                }
            }
        }

        SectionFilterComboBox.ItemsSource = SectionFilters;
        var defaultFilter = IsItemDataset ? "(All items)" : "(All records)";
        if (!SectionFilters.Contains(_selectedSectionFilter, StringComparer.OrdinalIgnoreCase))
            _selectedSectionFilter = defaultFilter;

        SectionFilterComboBox.SelectedItem = _selectedSectionFilter;
        if (SectionFilterComboBox.SelectedItem is null && SectionFilters.Count > 0)
            SectionFilterComboBox.SelectedIndex = 0;
    }

    private void UpdateFilterUi()
    {
        OnPropertyChanged(nameof(FilterLabel));
        if (GroupingColumn is not null)
            GroupingColumn.Header = IsItemDataset ? "Group" : "Section";
    }

    private string GetSDataDisplayName(string? fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
            return string.Empty;
        if (_workspace is null || string.IsNullOrWhiteSpace(_workspace.DataFolderPath))
            return Path.GetFileName(fullPath);
        try
        {
            var relative = Path.GetRelativePath(_workspace.DataFolderPath, fullPath);
            return string.IsNullOrWhiteSpace(relative) ? Path.GetFileName(fullPath) : relative;
        }
        catch
        {
            return Path.GetFileName(fullPath);
        }
    }

    private string GetSelectedPrimaryCsvFileName()
    {
        var fileName = Path.GetFileNameWithoutExtension(_workspace?.SelectedPrimarySDataPath);
        return string.IsNullOrWhiteSpace(fileName) ? "Primary.csv" : fileName + ".csv";
    }

    private string GetSelectedTextCsvFileName()
    {
        var fileName = Path.GetFileNameWithoutExtension(_workspace?.SelectedTextSDataPath);
        return string.IsNullOrWhiteSpace(fileName) ? "Text.csv" : fileName + ".csv";
    }

    private string GetDefaultExportDirectory() => _workspace?.DataFolderPath ?? AppContext.BaseDirectory;
    private static string ShortPath(string? path) => string.IsNullOrWhiteSpace(path) ? "not found" : path;

    private static void OpenFolder(string path)
    {
        try
        {
            if (!Directory.Exists(path))
                return;
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch
        {
        }
    }

    private void SetStatus(string message) => StatusText.Text = message;

    private void ShowError(Exception ex)
    {
        SetStatus("Error: " + ex.Message);
        MessageBox.Show(this, ex.ToString(), "ShEditor", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
