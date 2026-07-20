namespace VoiceInput.Windows.Infrastructure;

public sealed class SingleInstanceGuard : IDisposable
{
    private readonly Mutex _mutex;
    public bool IsPrimaryInstance { get; }

    public SingleInstanceGuard(string name)
    {
        _mutex = new Mutex(initiallyOwned: true, $"Local\\{name}", out var created);
        IsPrimaryInstance = created;
    }

    public void Dispose()
    {
        if (IsPrimaryInstance) _mutex.ReleaseMutex();
        _mutex.Dispose();
        GC.SuppressFinalize(this);
    }
}
