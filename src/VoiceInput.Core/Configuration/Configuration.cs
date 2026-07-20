using System.Text.Json;

namespace VoiceInput.Core.Configuration;

public sealed record HotkeySettings(int VirtualKey = 0xA5, bool SuppressOriginalKey = true);

public sealed record AppSettings(
    HotkeySettings Hotkey,
    string? MicrophoneDeviceId,
    bool HistoryEnabled,
    IReadOnlyList<Processing.GlossaryEntry> Glossary,
    string RecognitionLanguage = "auto")
{
    public static AppSettings Default { get; } = new(
        new HotkeySettings(),
        null,
        true,
        Array.Empty<Processing.GlossaryEntry>(),
        "auto");
}

public sealed class JsonConfigurationStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    private readonly string _path;

    public JsonConfigurationStore(string path) => _path = path;

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_path)) return AppSettings.Default;

        try
        {
            await using var stream = File.OpenRead(_path);
            var settings = await JsonSerializer.DeserializeAsync<AppSettings>(stream, SerializerOptions, cancellationToken)
                ?? throw new JsonException("Settings document is null.");
            Validate(settings);
            return settings;
        }
        catch (JsonException)
        {
            var directory = Path.GetDirectoryName(_path) ?? ".";
            var backupName = $"{Path.GetFileNameWithoutExtension(_path)}.corrupt-{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}{Path.GetExtension(_path)}";
            File.Move(_path, Path.Combine(directory, backupName));
            return AppSettings.Default;
        }
    }

    private static void Validate(AppSettings settings)
    {
        if (settings.Hotkey is null || settings.Hotkey.VirtualKey is <= 0 or > 0xFF || settings.Glossary is null)
            throw new JsonException("Settings contain invalid required fields.");
        if (settings.Glossary.Any(entry => entry is null || string.IsNullOrWhiteSpace(entry.SpokenForm) || string.IsNullOrWhiteSpace(entry.WrittenForm)))
            throw new JsonException("Glossary contains an invalid entry.");
        if (settings.Glossary.Where(entry => entry.Enabled)
            .GroupBy(entry => entry.SpokenForm, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
            throw new JsonException("Glossary contains duplicate enabled spoken forms.");
        if (settings.RecognitionLanguage is not ("auto" or "zh" or "en" or "yue" or "ja" or "ko"))
            throw new JsonException("Recognition language is invalid.");
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path) ?? ".");
        var tempPath = _path + ".tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, settings, SerializerOptions, cancellationToken);
        }

        File.Move(tempPath, _path, overwrite: true);
    }
}
