using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using AstroSpritz.AstroImageHelper.Models;
using AstroSpritz.AstroImageHelper.Services;
using Microsoft.Win32;

namespace AstroSpritz.AstroImageHelper;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<Preset> _presets;
    private readonly AppSettings _settings;
    private readonly ObservableCollection<DateTime> _nights = new();
    private bool _loading = true;

    public MainWindow()
    {
        InitializeComponent();

        _settings = JsonStore.LoadSettings();
        _presets = new ObservableCollection<Preset>(JsonStore.LoadPresets());

        PresetCombo.ItemsSource = _presets;
        PresetList.ItemsSource = _presets;

        NightPicker.SelectedDate = DateTime.Today;
        NightsList.ItemsSource = _nights;
        _nights.Add(DateTime.Today);

        BaseFolderBox.Text = _settings.LastBaseFolder ?? string.Empty;
        PatternBox.Text = _settings.PathPattern;
        ArchiveCheck.IsChecked = _settings.UseArchiveStructure;
        OpenExplorerCheck.IsChecked = _settings.OpenExplorer;
        LaunchSoftwareCheck.IsChecked = _settings.LaunchSoftware;
        SessionInfoCheck.IsChecked = _settings.WriteSessionInfo;
        DateFormatCombo.SelectedIndex = (int)_settings.MultiNightFormat;

        CategoryCombo.ItemsSource = _settings.Taxonomy.Keys.ToList();
        CategoryCombo.Text = _settings.LastCategory ?? _settings.Taxonomy.Keys.FirstOrDefault() ?? string.Empty;
        RefreshObjectTypes();
        InstrumentCombo.ItemsSource = _settings.Instruments;
        InstrumentCombo.Text = _settings.LastInstrument ?? string.Empty;

        RefreshPixInsightStatus();

        PresetCombo.SelectedItem = _presets.FirstOrDefault(p => p.Name == _settings.LastPresetName) ?? _presets.FirstOrDefault();
        PresetList.SelectedIndex = _presets.Count > 0 ? 0 : -1;

        _loading = false;
        RefreshPreview();
    }

    // ===================================================================
    // Nuova sessione
    // ===================================================================

    private Preset? SelectedSessionPreset => PresetCombo.SelectedItem as Preset;

    private MultiNightFormat SelectedDateFormat =>
        DateFormatCombo.SelectedItem is ComboBoxItem { Tag: string tag } && Enum.TryParse<MultiNightFormat>(tag, out var f)
            ? f
            : MultiNightFormat.Elenco;

    private SessionRequest? BuildRequest()
    {
        if (SelectedSessionPreset is not { } preset) return null;
        return new SessionRequest(
            preset,
            BaseFolderBox.Text.Trim(),
            TargetBox.Text.Trim(),
            CategoryCombo.Text.Trim(),
            ObjectTypeCombo.Text.Trim(),
            InstrumentCombo.Text.Trim(),
            _nights.ToList(),
            SelectedDateFormat,
            ArchiveCheck.IsChecked == true,
            PatternBox.Text,
            SessionInfoCheck.IsChecked == true);
    }

    private void Category_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        RefreshObjectTypes();
        RefreshPreview();
    }

    private void RefreshObjectTypes()
    {
        var current = ObjectTypeCombo.Text;
        ObjectTypeCombo.ItemsSource = _settings.Taxonomy.TryGetValue(CategoryCombo.Text.Trim(), out var types)
            ? types
            : new List<string>();
        ObjectTypeCombo.Text = current;
    }

    private void AddNight_Click(object sender, RoutedEventArgs e)
    {
        var d = (NightPicker.SelectedDate ?? DateTime.Today).Date;
        if (_nights.Contains(d)) return;
        var sorted = _nights.Append(d).OrderBy(x => x).ToList();
        _nights.Clear();
        sorted.ForEach(_nights.Add);
        RefreshPreview();
    }

    private void RemoveNight_Click(object sender, RoutedEventArgs e)
    {
        if (NightsList.SelectedItem is DateTime d && _nights.Count > 1)
        {
            _nights.Remove(d);
            RefreshPreview();
        }
    }

    private void ResetPattern_Click(object sender, RoutedEventArgs e) =>
        PatternBox.Text = AppSettings.DefaultPathPattern;

    private void SessionInput_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        var request = BuildRequest();
        if (request == null)
        {
            PresetDescription.Text = PreviewBox.Text = StepsBox.Text = string.Empty;
            return;
        }

        PresetDescription.Text = request.Preset.Description;
        StepsBox.Text = string.Join(Environment.NewLine,
            request.Preset.Steps.Select((s, i) => $"{i + 1}. {s}"));

        if (string.IsNullOrWhiteSpace(request.BaseFolder))
        {
            PreviewBox.Text = "Scegli dove creare le cartelle…";
            return;
        }

        try
        {
            PreviewBox.Text = string.Join(Environment.NewLine, SessionBuilder.PreviewPaths(request));
        }
        catch (Exception ex)
        {
            PreviewBox.Text = $"Percorso non valido: {ex.Message}";
        }
    }

    private void BrowseBase_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Dove vuoi creare le cartelle?" };
        if (Directory.Exists(BaseFolderBox.Text)) dialog.InitialDirectory = BaseFolderBox.Text;
        if (dialog.ShowDialog(this) == true) BaseFolderBox.Text = dialog.FolderName;
    }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        var request = BuildRequest();
        if (request == null)
        {
            Warn("Seleziona un modello di workflow.");
            return;
        }
        if (string.IsNullOrWhiteSpace(request.BaseFolder))
        {
            Warn("Inserisci un percorso valido!");
            return;
        }
        if (!Directory.Exists(request.BaseFolder))
        {
            Warn("Attenzione! Il percorso indicato non esiste.");
            return;
        }

        try
        {
            var result = SessionBuilder.Create(request);
            AppendLog($"--- {DateTime.Now:HH:mm:ss}  {request.Preset.Name} ---");
            result.Log.ForEach(AppendLog);

            if (OpenExplorerCheck.IsChecked == true)
                SessionBuilder.OpenInExplorer(result.SessionFolder);

            if (LaunchSoftwareCheck.IsChecked == true)
                LaunchForSession(request.Preset, result);

            RememberArchiveValues(request);
            SaveSettings();
        }
        catch (Exception ex)
        {
            AppendLog($"ERRORE: {ex.Message}");
            Warn(ex.Message);
        }
    }

    private void LaunchForSession(Preset preset, SessionResult result)
    {
        var wantsPixInsight = preset.OpenWithPixInsight || !string.IsNullOrWhiteSpace(preset.PixInsightIconSet);
        if (wantsPixInsight)
        {
            var exe = PixInsightLocator.Find(_settings.PixInsightPath);
            if (exe == null)
            {
                AppendLog("PixInsight non trovato: indicalo con \"Sfoglia…\" nella sezione PixInsight.");
                return;
            }
            PixInsightLocator.Launch(exe, result.IconSetCopy, result.SessionFolder);
            AppendLog(result.IconSetCopy == null
                ? "Avviato PixInsight"
                : $"Avviato PixInsight con il set di icone {System.IO.Path.GetFileName(result.IconSetCopy)}");
            return;
        }

        if (string.IsNullOrWhiteSpace(preset.SoftwarePath))
        {
            AppendLog("Nessun software configurato per questo modello (scheda Modelli di workflow).");
            return;
        }
        SessionBuilder.LaunchSoftware(preset, result.SessionFolder);
        AppendLog($"Avviato: {System.IO.Path.GetFileName(preset.SoftwarePath)}");
    }

    // ------------------------------------------------------------- PixInsight

    private void RefreshPixInsightStatus()
    {
        var exe = PixInsightLocator.Find(_settings.PixInsightPath);
        PixInsightStatus.Text = exe ?? "Non trovato: usa Sfoglia… per indicare PixInsight.exe";
        PixInsightStatus.ToolTip = exe;
    }

    private void DetectPixInsight_Click(object sender, RoutedEventArgs e)
    {
        _settings.PixInsightPath = null;
        RefreshPixInsightStatus();
        SaveSettings();
    }

    private void BrowsePixInsight_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Dov'è PixInsight.exe?",
            Filter = "PixInsight (PixInsight.exe)|PixInsight.exe|Programmi (*.exe)|*.exe"
        };
        if (dialog.ShowDialog(this) != true) return;
        if (!PixInsightLocator.IsValid(dialog.FileName))
        {
            Warn("Seleziona il file PixInsight.exe (di solito in C:\\Program Files\\PixInsight\\bin).");
            return;
        }
        _settings.PixInsightPath = dialog.FileName;
        RefreshPixInsightStatus();
        SaveSettings();
    }

    private void AppendLog(string line)
    {
        LogBox.AppendText(line + Environment.NewLine);
        LogBox.ScrollToEnd();
    }

    // ===================================================================
    // Modelli di workflow (editor)
    // ===================================================================

    private Preset? EditedPreset => PresetList.SelectedItem as Preset;

    private void PresetList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var p = EditedPreset;
        EdName.Text = p?.Name ?? string.Empty;
        EdCategory.Text = p?.Category ?? string.Empty;
        EdDescription.Text = p?.Description ?? string.Empty;
        EdFolders.Text = p == null ? string.Empty : string.Join(Environment.NewLine, p.Folders);
        EdSteps.Text = p == null ? string.Empty : string.Join(Environment.NewLine, p.Steps);
        EdSoftware.Text = p?.SoftwarePath ?? string.Empty;
        EdArguments.Text = p?.SoftwareArguments ?? string.Empty;
        EdIconSet.Text = p?.PixInsightIconSet ?? string.Empty;
        EdOpenWithPixInsight.IsChecked = p?.OpenWithPixInsight ?? false;
    }

    private void SavePreset_Click(object sender, RoutedEventArgs e)
    {
        if (EditedPreset is not { } p) return;
        if (string.IsNullOrWhiteSpace(EdName.Text))
        {
            Warn("Il nome del modello è obbligatorio.");
            return;
        }

        p.Name = EdName.Text.Trim();
        p.Category = string.IsNullOrWhiteSpace(EdCategory.Text) ? "Altro" : EdCategory.Text.Trim();
        p.Description = EdDescription.Text.Trim();
        p.Folders = SplitLines(EdFolders.Text);
        p.Steps = SplitLines(EdSteps.Text);
        p.SoftwarePath = NullIfEmpty(EdSoftware.Text);
        p.SoftwareArguments = NullIfEmpty(EdArguments.Text);
        p.PixInsightIconSet = NullIfEmpty(EdIconSet.Text);
        p.OpenWithPixInsight = EdOpenWithPixInsight.IsChecked == true;

        PersistPresets();
        RefreshLists(p);
    }

    private void NewPreset_Click(object sender, RoutedEventArgs e)
    {
        var p = new Preset { Folders = { "LIGHT", "DARK", "FLAT", "BIAS", "PROCESS", "FINALI" } };
        _presets.Add(p);
        PersistPresets();
        RefreshLists(p);
    }

    private void DuplicatePreset_Click(object sender, RoutedEventArgs e)
    {
        if (EditedPreset is not { } p) return;
        var copy = p.Clone();
        copy.Name += " (copia)";
        _presets.Insert(_presets.IndexOf(p) + 1, copy);
        PersistPresets();
        RefreshLists(copy);
    }

    private void DeletePreset_Click(object sender, RoutedEventArgs e)
    {
        if (EditedPreset is not { } p) return;
        if (MessageBox.Show(this, $"Eliminare il modello \"{p.Name}\"?", "Conferma",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _presets.Remove(p);
        PersistPresets();
        RefreshLists(_presets.FirstOrDefault());
    }

    private void ResetPresets_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this,
                "Ripristinare i modelli predefiniti? Le modifiche ai modelli verranno perse.",
                "Conferma", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        _presets.Clear();
        foreach (var p in DefaultPresets.Create()) _presets.Add(p);
        PersistPresets();
        RefreshLists(_presets.FirstOrDefault());
    }

    private void BrowseSoftware_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Scegli il software da avviare",
            Filter = "Programmi (*.exe)|*.exe|Tutti i file (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) == true) EdSoftware.Text = dialog.FileName;
    }

    private void BrowseIconSet_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Scegli il set di process icon di PixInsight",
            Filter = "Process icon PixInsight (*.xpsm)|*.xpsm|Tutti i file (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) != true) return;
        EdIconSet.Text = dialog.FileName;
        EdOpenWithPixInsight.IsChecked = true;
    }

    private void ClearIconSet_Click(object sender, RoutedEventArgs e) => EdIconSet.Text = string.Empty;

    private void RefreshLists(Preset? select)
    {
        var sessionSelection = PresetCombo.SelectedItem as Preset;
        PresetList.Items.Refresh();
        PresetCombo.Items.Refresh();
        PresetList.SelectedItem = select;
        PresetCombo.SelectedItem = sessionSelection != null && _presets.Contains(sessionSelection)
            ? sessionSelection
            : _presets.FirstOrDefault();
        RefreshPreview();
    }

    private void PersistPresets()
    {
        try { JsonStore.SavePresets(_presets); }
        catch (Exception ex) { Warn($"Impossibile salvare i modelli: {ex.Message}"); }
    }

    // ===================================================================
    // Varie
    // ===================================================================

    /// <summary>Strumenti, categorie e tipi nuovi vengono ricordati per le volte successive.</summary>
    private void RememberArchiveValues(SessionRequest r)
    {
        if (r.Instrument.Length > 0 && !_settings.Instruments.Contains(r.Instrument, StringComparer.OrdinalIgnoreCase))
        {
            _settings.Instruments.Add(r.Instrument);
            InstrumentCombo.Items.Refresh();
        }
        if (r.Category.Length == 0) return;
        if (!_settings.Taxonomy.TryGetValue(r.Category, out var types))
        {
            types = new List<string>();
            _settings.Taxonomy[r.Category] = types;
            CategoryCombo.ItemsSource = _settings.Taxonomy.Keys.ToList();
            CategoryCombo.Text = r.Category;
        }
        if (r.ObjectType.Length > 0 && !types.Contains(r.ObjectType, StringComparer.OrdinalIgnoreCase))
            types.Add(r.ObjectType);
        RefreshObjectTypes();
        ObjectTypeCombo.Items.Refresh();
    }

    private void SaveSettings()
    {
        _settings.LastBaseFolder = BaseFolderBox.Text.Trim();
        _settings.LastPresetName = SelectedSessionPreset?.Name;
        _settings.LastCategory = CategoryCombo.Text.Trim();
        _settings.LastInstrument = InstrumentCombo.Text.Trim();
        _settings.PathPattern = PatternBox.Text;
        _settings.UseArchiveStructure = ArchiveCheck.IsChecked == true;
        _settings.MultiNightFormat = SelectedDateFormat;
        _settings.OpenExplorer = OpenExplorerCheck.IsChecked == true;
        _settings.LaunchSoftware = LaunchSoftwareCheck.IsChecked == true;
        _settings.WriteSessionInfo = SessionInfoCheck.IsChecked == true;
        try { JsonStore.SaveSettings(_settings); } catch { /* non bloccante */ }
    }

    private void Window_Closing(object? sender, CancelEventArgs e) => SaveSettings();

    private void Warn(string message) =>
        MessageBox.Show(this, message, "AstroImageHelper", MessageBoxButton.OK, MessageBoxImage.Warning);

    private static List<string> SplitLines(string text) =>
        text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)
            .Select(l => l.Trim())
            .Where(l => l.Length > 0)
            .ToList();

    private static string? NullIfEmpty(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
