namespace VoiceInput.Windows.Infrastructure;

using System.IO;

public sealed class FileLogger
{
    private readonly string _path;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public FileLogger(string path) => _path = path;

    public async Task WriteAsync(string state, TimeSpan? elapsed = null, string? errorCode = null)
    {
        await _gate.WaitAsync();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path) ?? ".");
            var line = $"{DateTimeOffset.Now:O}\t{state}\telapsedMs={elapsed?.TotalMilliseconds:F0}\terror={errorCode}\n";
            await File.AppendAllTextAsync(_path, line);
        }
        finally { _gate.Release(); }
    }
}
