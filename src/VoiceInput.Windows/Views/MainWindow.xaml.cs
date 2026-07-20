using System.Collections.ObjectModel;
using System.Windows;
using NAudio.CoreAudioApi;
using VoiceInput.Core.Configuration;
using VoiceInput.Core.History;
using VoiceInput.Core.Processing;

namespace VoiceInput.Windows.Views;

public partial class MainWindow : System.Windows.Window
{
    private readonly ObservableCollection<HistoryRow> _history = new();
    private readonly ObservableCollection<GlossaryEntry> _glossary = new();

    public MainWindow()
    {
        InitializeComponent();
        HistoryList.ItemsSource = _history;
        GlossaryGrid.ItemsSource = _glossary;
        LoadMicrophones();
        Closing += (_, args) => { args.Cancel = true; Hide(); };
    }

    public event Func<AppSettings, Task>? SaveRequested;
    public event Func<Guid, Task>? DeleteHistoryRequested;
    public event Func<Task>? ClearHistoryRequested;
    public event Func<string, Task>? ReinsertRequested;

    public void LoadSettings(AppSettings settings)
    {
        HistoryEnabled.IsChecked = settings.HistoryEnabled;
        MicrophonePicker.SelectedValue = settings.MicrophoneDeviceId ?? string.Empty;
        HotkeyPicker.SelectedValue = settings.Hotkey.VirtualKey.ToString();
        LanguagePicker.SelectedValue = settings.RecognitionLanguage;
        _glossary.Clear();
        foreach (var entry in settings.Glossary) _glossary.Add(entry);
    }

    public void SetModelError(IEnumerable<string> errors)
    {
        ModelStatus.Text = "模型不可用：" + string.Join("；", errors) +
            "。请重新安装，或由开发者运行 scripts/Prepare-Model.ps1 后重新发布。";
        ModelBanner.Visibility = Visibility.Visible;
    }

    public void SetHistory(IEnumerable<HistoryEntry> entries)
    {
        _history.Clear();
        foreach (var entry in entries) _history.Add(new HistoryRow(entry));
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        var duplicate = _glossary.Where(item => item.Enabled)
            .GroupBy(item => item.SpokenForm, StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            System.Windows.MessageBox.Show($"口述短语“{duplicate.Key}”只能有一条启用规则。", "个人词典");
            return;
        }

        var virtualKey = int.TryParse(HotkeyPicker.SelectedValue?.ToString(), out var selectedKey) ? selectedKey : 0xA5;
        var microphoneId = MicrophonePicker.SelectedValue?.ToString();
        var settings = new AppSettings(new HotkeySettings(virtualKey),
            string.IsNullOrEmpty(microphoneId) ? null : microphoneId,
            HistoryEnabled.IsChecked == true, _glossary.ToArray(),
            LanguagePicker.SelectedValue?.ToString() ?? "auto");
        if (SaveRequested is not null) await SaveRequested(settings);
        System.Windows.MessageBox.Show("设置已保存。麦克风、快捷键和语言变更将在下次启动后生效。", "Infivoice AI Input Method");
    }

    private void AddGlossary_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SpokenBox.Text) || string.IsNullOrWhiteSpace(WrittenBox.Text)) return;
        _glossary.Add(new GlossaryEntry(SpokenBox.Text.Trim(), WrittenBox.Text.Trim()));
        SpokenBox.Clear(); WrittenBox.Clear();
    }

    private void DeleteGlossary_Click(object sender, RoutedEventArgs e)
    {
        if (GlossaryGrid.SelectedItem is GlossaryEntry entry) _glossary.Remove(entry);
    }

    private void CopyHistory_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryList.SelectedItem is HistoryRow row) System.Windows.Clipboard.SetText(row.Entry.Text);
    }

    private async void ReinsertHistory_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryList.SelectedItem is HistoryRow row && ReinsertRequested is not null) await ReinsertRequested(row.Entry.Text);
    }

    private async void DeleteHistory_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryList.SelectedItem is HistoryRow row && DeleteHistoryRequested is not null) await DeleteHistoryRequested(row.Entry.Id);
    }

    private async void ClearHistory_Click(object sender, RoutedEventArgs e)
    {
        if (ClearHistoryRequested is not null) await ClearHistoryRequested();
    }

    private void LoadMicrophones()
    {
        var devices = new List<MicrophoneChoice> { new(string.Empty, "系统默认通信麦克风") };
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                devices.Add(new MicrophoneChoice(device.ID, device.FriendlyName));
                device.Dispose();
            }
        }
        catch { }
        MicrophonePicker.ItemsSource = devices;
    }

    private sealed record HistoryRow(HistoryEntry Entry)
    {
        public string Display => $"{Entry.CreatedAt.LocalDateTime:g}   {Entry.Text}";
    }

    private sealed record MicrophoneChoice(string Id, string Name);
}
