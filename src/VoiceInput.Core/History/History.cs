using System.Text.Json;
using VoiceInput.Core.Contracts;

namespace VoiceInput.Core.History;

public sealed record HistoryEntry(Guid Id, string Text, DateTimeOffset CreatedAt);

public sealed class JsonHistoryStore : IHistoryStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    private readonly string _path;
    private readonly int _capacity;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public JsonHistoryStore(string path, int capacity = 50)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        _path = path;
        _capacity = capacity;
    }

    public async Task AddAsync(HistoryEntry entry, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var entries = await ReadAsync(cancellationToken);
            entries.RemoveAll(item => item.Id == entry.Id);
            entries.Add(entry);
            entries = entries.OrderByDescending(item => item.CreatedAt).Take(_capacity).ToList();
            await WriteAsync(entries, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<HistoryEntry>> GetRecentAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return (await ReadAsync(cancellationToken))
                .OrderByDescending(item => item.CreatedAt)
                .Take(_capacity)
                .ToArray();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var entries = await ReadAsync(cancellationToken);
            entries.RemoveAll(item => item.Id == id);
            await WriteAsync(entries, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (File.Exists(_path)) File.Delete(_path);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<HistoryEntry>> ReadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path)) return new List<HistoryEntry>();
        await using var stream = File.OpenRead(_path);
        return await JsonSerializer.DeserializeAsync<List<HistoryEntry>>(stream, SerializerOptions, cancellationToken)
            ?? new List<HistoryEntry>();
    }

    private async Task WriteAsync(List<HistoryEntry> entries, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path) ?? ".");
        var tempPath = _path + ".tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, entries, SerializerOptions, cancellationToken);
        }

        File.Move(tempPath, _path, overwrite: true);
    }
}
