using System.Text;
using VoiceInput.Core.Audio;
using VoiceInput.Core.Configuration;
using VoiceInput.Core.Contracts;
using VoiceInput.Core.History;
using VoiceInput.Core.Models;
using VoiceInput.Core.Processing;
using VoiceInput.Core.Workflow;

var tests = new (string Name, Func<Task> Run)[]
{
    ("state machine rejects short recordings", StateMachineRejectsShortRecordings),
    ("state machine protects the original target window", StateMachineProtectsTargetWindow),
    ("state machine cancels when triggered while busy", StateMachineCancelsWhenBusy),
    ("state machine reports the maximum recording duration", StateMachineReportsMaximumDuration),
    ("text processor removes tags and applies longest glossary match", TextProcessorUsesLongestGlossaryMatch),
    ("text processor normalizes spacing and conservative repetition", TextProcessorNormalizesText),
    ("history store retains only the newest fifty entries", HistoryStoreCapsAtFifty),
    ("history store deletes entries and clears all history", HistoryStoreDeletesAndClears),
    ("configuration store backs up corrupt JSON", ConfigurationStoreBacksUpCorruptJson),
    ("configuration store rejects semantically invalid JSON", ConfigurationStoreRejectsInvalidSettings),
    ("model validator detects a hash mismatch", ModelValidatorDetectsHashMismatch),
    ("model validator detects a missing file", ModelValidatorDetectsMissingFile),
    ("PCM converter downmixes stereo and resamples to 16 kHz", PcmConverterDownmixesAndResamples),
    ("PCM byte decoder converts IEEE float samples to 16-bit", PcmByteDecoderConvertsFloat),
    ("PCM byte decoder supports 16, 24 and 32-bit integer samples", PcmByteDecoderConvertsIntegerFormats),
    ("PCM converter accepts empty audio", PcmConverterAcceptsEmptyAudio),
    ("coordinator completes recognition and injection", CoordinatorCompletesRecognitionAndInjection),
    ("coordinator rejects silent audio", CoordinatorRejectsSilentAudio),
    ("coordinator never injects after the foreground window changes", CoordinatorProtectsChangedForegroundWindow),
    ("hotkey interpreter ignores auto-repeat and stops on key-up", HotkeyInterpreterHandlesPressAndRelease),
    ("hotkey interpreter maps Escape to cancel while busy", HotkeyInterpreterCancelsWithEscape),
    ("hotkey interpreter recovers after a missing key-up", HotkeyInterpreterRecoversAfterMissingKeyUp),
    ("Unicode encoder emits down and up events for every UTF-16 unit", UnicodeEncoderHandlesSurrogatePairs),
    ("Unicode encoder maps line endings to the Enter virtual key", UnicodeEncoderHandlesNewlines),
};

var failures = new List<string>();
foreach (var test in tests)
{
    try
    {
        await test.Run();
        Console.WriteLine($"PASS {test.Name}");
    }
    catch (Exception ex)
    {
        failures.Add($"FAIL {test.Name}: {ex.Message}");
    }
}

foreach (var failure in failures)
{
    Console.Error.WriteLine(failure);
}

return failures.Count == 0 ? 0 : 1;

static Task StateMachineRejectsShortRecordings()
{
    var machine = new VoiceInputStateMachine(TimeSpan.FromMilliseconds(300), TimeSpan.FromMinutes(2));
    var target = new WindowTarget((nint)42, 100);
    var started = DateTimeOffset.UtcNow;

    Assert.True(machine.TryBeginRecording(started, target));
    var result = machine.StopRecording(started.AddMilliseconds(299));

    Assert.Equal(StopRecordingOutcome.TooShort, result);
    Assert.Equal(VoiceInputState.Idle, machine.State);
    return Task.CompletedTask;
}

static Task StateMachineProtectsTargetWindow()
{
    var machine = new VoiceInputStateMachine(TimeSpan.FromMilliseconds(300), TimeSpan.FromMinutes(2));
    var target = new WindowTarget((nint)42, 100);
    var started = DateTimeOffset.UtcNow;

    machine.TryBeginRecording(started, target);
    Assert.Equal(StopRecordingOutcome.Ready, machine.StopRecording(started.AddSeconds(1)));
    machine.MarkPostProcessing();

    Assert.False(machine.CanInjectInto(new WindowTarget((nint)43, 100)));
    Assert.True(machine.CanInjectInto(target));
    return Task.CompletedTask;
}

static Task StateMachineCancelsWhenBusy()
{
    var machine = new VoiceInputStateMachine(TimeSpan.FromMilliseconds(300), TimeSpan.FromMinutes(2));
    machine.TryBeginRecording(DateTimeOffset.UtcNow, new WindowTarget((nint)42, 100));
    machine.StopRecording(DateTimeOffset.UtcNow.AddSeconds(1));

    Assert.False(machine.TryBeginRecording(DateTimeOffset.UtcNow, new WindowTarget((nint)42, 100)));
    Assert.Equal(VoiceInputState.Idle, machine.State);
    return Task.CompletedTask;
}

static Task StateMachineReportsMaximumDuration()
{
    var started = DateTimeOffset.UtcNow;
    var machine = new VoiceInputStateMachine(TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(120));
    machine.TryBeginRecording(started, new WindowTarget((nint)42, 100));
    Assert.False(machine.HasReachedMaximumDuration(started.AddSeconds(119)));
    Assert.True(machine.HasReachedMaximumDuration(started.AddSeconds(120)));
    return Task.CompletedTask;
}

static Task TextProcessorUsesLongestGlossaryMatch()
{
    var processor = new DeterministicTextPostProcessor();
    var options = new TextProcessingOptions(new[]
    {
        new GlossaryEntry("code", "代码"),
        new GlossaryEntry("visual studio code", "Visual Studio Code"),
    });

    var result = processor.Process(new RecognitionResult("<|zh|> 打开 visual studio code [Speech]"), options);

    Assert.Equal("打开 Visual Studio Code", result);
    return Task.CompletedTask;
}

static Task TextProcessorNormalizesText()
{
    var processor = new DeterministicTextPostProcessor();

    var result = processor.Process(
        new RecognitionResult("你好 ， world  world ！"),
        TextProcessingOptions.Empty);

    Assert.Equal("你好，world！", result);
    return Task.CompletedTask;
}

static async Task HistoryStoreCapsAtFifty()
{
    using var temp = new TemporaryDirectory();
    var store = new JsonHistoryStore(Path.Combine(temp.Path, "history.json"), 50);

    for (var index = 0; index < 51; index++)
    {
        await store.AddAsync(new HistoryEntry(Guid.NewGuid(), $"entry-{index}", DateTimeOffset.UtcNow.AddSeconds(index)));
    }

    var entries = await store.GetRecentAsync();
    Assert.Equal(50, entries.Count);
    Assert.Equal("entry-50", entries[0].Text);
    Assert.False(entries.Any(entry => entry.Text == "entry-0"));
}

static async Task HistoryStoreDeletesAndClears()
{
    using var temp = new TemporaryDirectory();
    var store = new JsonHistoryStore(Path.Combine(temp.Path, "history.json"));
    var first = new HistoryEntry(Guid.NewGuid(), "first", DateTimeOffset.UtcNow);
    var second = new HistoryEntry(Guid.NewGuid(), "second", DateTimeOffset.UtcNow.AddSeconds(1));
    await store.AddAsync(first); await store.AddAsync(second);
    await store.DeleteAsync(first.Id);
    Assert.Equal(1, (await store.GetRecentAsync()).Count);
    await store.ClearAsync();
    Assert.Equal(0, (await store.GetRecentAsync()).Count);
}

static async Task ConfigurationStoreBacksUpCorruptJson()
{
    using var temp = new TemporaryDirectory();
    var path = Path.Combine(temp.Path, "settings.json");
    await File.WriteAllTextAsync(path, "{not-json", Encoding.UTF8);
    var store = new JsonConfigurationStore(path);

    var settings = await store.LoadAsync();

    Assert.Equal(AppSettings.Default.Hotkey.VirtualKey, settings.Hotkey.VirtualKey);
    Assert.True(Directory.GetFiles(temp.Path, "settings.corrupt-*.json").Length == 1);
}

static async Task ConfigurationStoreRejectsInvalidSettings()
{
    using var temp = new TemporaryDirectory();
    var path = Path.Combine(temp.Path, "settings.json");
    await File.WriteAllTextAsync(path, "{\"hotkey\":null,\"microphoneDeviceId\":null,\"historyEnabled\":true,\"glossary\":[]}");
    var settings = await new JsonConfigurationStore(path).LoadAsync();
    Assert.Equal(AppSettings.Default, settings);
    Assert.True(Directory.GetFiles(temp.Path, "settings.corrupt-*.json").Length == 1);
}

static async Task ModelValidatorDetectsHashMismatch()
{
    using var temp = new TemporaryDirectory();
    var modelPath = Path.Combine(temp.Path, "model.int8.onnx");
    await File.WriteAllTextAsync(modelPath, "model-bytes");
    var validator = new Sha256ModelValidator();

    var result = await validator.ValidateAsync(
        new ModelManifest("sensevoice-small-int8", new[] { new ModelFile("model.int8.onnx", new string('0', 64)) }),
        temp.Path,
        CancellationToken.None);

    Assert.False(result.IsValid);
    Assert.True(result.Errors.Single().Contains("SHA-256", StringComparison.OrdinalIgnoreCase));
}

static async Task ModelValidatorDetectsMissingFile()
{
    using var temp = new TemporaryDirectory();
    var result = await new Sha256ModelValidator().ValidateAsync(
        new ModelManifest("missing", new[] { new ModelFile("model.onnx", new string('0', 64)) }), temp.Path);
    Assert.False(result.IsValid);
    Assert.True(result.Errors.Any(error => error.Contains("Missing model file", StringComparison.Ordinal)));
}

static Task PcmConverterDownmixesAndResamples()
{
    const int sourceRate = 48_000;
    var stereo = new short[sourceRate / 10 * 2];
    for (var frame = 0; frame < stereo.Length / 2; frame++)
    {
        stereo[frame * 2] = 10_000;
        stereo[frame * 2 + 1] = 6_000;
    }

    var converted = Pcm16Converter.ToMono16Khz(stereo, sourceRate, 2);

    Assert.Equal(1_600, converted.Length);
    Assert.True(converted.All(sample => Math.Abs(sample - 8_000) <= 1));
    return Task.CompletedTask;
}

static Task PcmByteDecoderConvertsFloat()
{
    var samples = new[] { -1.0f, -0.5f, 0.0f, 0.5f, 1.0f };
    var bytes = new byte[samples.Length * sizeof(float)];
    Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);

    var decoded = PcmByteDecoder.Decode(bytes, PcmSampleEncoding.IeeeFloat, 32);

    Assert.Equal(short.MinValue, decoded[0]);
    Assert.True(Math.Abs(decoded[1] + 16_384) <= 1);
    Assert.Equal((short)0, decoded[2]);
    Assert.True(Math.Abs(decoded[3] - 16_384) <= 1);
    Assert.Equal(short.MaxValue, decoded[4]);
    return Task.CompletedTask;
}

static Task PcmByteDecoderConvertsIntegerFormats()
{
    Assert.Equal(short.MinValue, PcmByteDecoder.Decode(new byte[] { 0x00, 0x80 }, PcmSampleEncoding.Pcm, 16)[0]);
    Assert.Equal(short.MinValue, PcmByteDecoder.Decode(new byte[] { 0x00, 0x00, 0x80 }, PcmSampleEncoding.Pcm, 24)[0]);
    Assert.Equal(short.MaxValue, PcmByteDecoder.Decode(new byte[] { 0xFF, 0xFF, 0x7F }, PcmSampleEncoding.Pcm, 24)[0]);
    Assert.Equal(short.MinValue, PcmByteDecoder.Decode(new byte[] { 0x00, 0x00, 0x00, 0x80 }, PcmSampleEncoding.Pcm, 32)[0]);
    return Task.CompletedTask;
}

static Task PcmConverterAcceptsEmptyAudio()
{
    Assert.Equal(0, Pcm16Converter.ToMono16Khz(Array.Empty<short>(), 48_000, 2).Length);
    return Task.CompletedTask;
}

static async Task CoordinatorCompletesRecognitionAndInjection()
{
    var capture = new FakeAudioCapture(new AudioBuffer(Enumerable.Repeat((short)2_000, 16_000).ToArray()));
    var recognizer = new FakeRecognizer("你好 visual studio code");
    var injector = new FakeInjector();
    var history = new InMemoryHistoryStore();
    var coordinator = CreateCoordinator(capture, recognizer, injector, history);
    var target = new WindowTarget((nint)42, 100);
    var started = DateTimeOffset.UtcNow;

    Assert.True(await coordinator.BeginAsync(target, started));
    var result = await coordinator.StopAndProcessAsync(target, started.AddSeconds(1));

    Assert.Equal(VoiceInputOperationStatus.Injected, result.Status);
    Assert.Equal("你好 Visual Studio Code", injector.LastText);
    Assert.Equal(1, (await history.GetRecentAsync()).Count);
}

static async Task CoordinatorRejectsSilentAudio()
{
    var capture = new FakeAudioCapture(new AudioBuffer(new short[16_000]));
    var recognizer = new FakeRecognizer("不应调用");
    var coordinator = CreateCoordinator(capture, recognizer, new FakeInjector(), new InMemoryHistoryStore());
    var target = new WindowTarget((nint)42, 100);
    var started = DateTimeOffset.UtcNow;

    await coordinator.BeginAsync(target, started);
    var result = await coordinator.StopAndProcessAsync(target, started.AddSeconds(1));

    Assert.Equal(VoiceInputOperationStatus.NoSpeech, result.Status);
    Assert.Equal(0, recognizer.CallCount);
}

static async Task CoordinatorProtectsChangedForegroundWindow()
{
    var capture = new FakeAudioCapture(new AudioBuffer(Enumerable.Repeat((short)2_000, 16_000).ToArray()));
    var injector = new FakeInjector();
    var history = new InMemoryHistoryStore();
    var coordinator = CreateCoordinator(capture, new FakeRecognizer("安全文本"), injector, history);
    var started = DateTimeOffset.UtcNow;

    await coordinator.BeginAsync(new WindowTarget((nint)42, 100), started);
    var result = await coordinator.StopAndProcessAsync(new WindowTarget((nint)43, 100), started.AddSeconds(1));

    Assert.Equal(VoiceInputOperationStatus.TargetChanged, result.Status);
    Assert.Equal(null, injector.LastText);
    Assert.Equal("安全文本", (await history.GetRecentAsync()).Single().Text);
}

static VoiceInputCoordinator CreateCoordinator(
    IAudioCapture capture,
    IRecognitionProvider recognizer,
    ITextInjector injector,
    IHistoryStore history) => new(
        new VoiceInputStateMachine(TimeSpan.FromMilliseconds(300), TimeSpan.FromMinutes(2)),
        capture,
        recognizer,
        new DeterministicTextPostProcessor(),
        injector,
        history,
        new TextProcessingOptions(new[] { new GlossaryEntry("visual studio code", "Visual Studio Code") }),
        historyEnabled: true);

static Task HotkeyInterpreterHandlesPressAndRelease()
{
    var interpreter = new HotkeyInterpreter(0xA5);

    Assert.Equal(HotkeyAction.BeginRecording, interpreter.Handle(0xA5, isKeyDown: true, VoiceInputState.Idle));
    Assert.Equal(HotkeyAction.None, interpreter.Handle(0xA5, isKeyDown: true, VoiceInputState.Recording));
    Assert.Equal(HotkeyAction.StopRecording, interpreter.Handle(0xA5, isKeyDown: false, VoiceInputState.Recording));
    return Task.CompletedTask;
}

static Task HotkeyInterpreterCancelsWithEscape()
{
    var interpreter = new HotkeyInterpreter(0xA5);

    Assert.Equal(HotkeyAction.Cancel, interpreter.Handle(0x1B, isKeyDown: true, VoiceInputState.Recognizing));
    Assert.Equal(HotkeyAction.None, interpreter.Handle(0x1B, isKeyDown: true, VoiceInputState.Idle));
    return Task.CompletedTask;
}

static Task HotkeyInterpreterRecoversAfterMissingKeyUp()
{
    var interpreter = new HotkeyInterpreter(0xA5);
    Assert.Equal(HotkeyAction.BeginRecording, interpreter.Handle(0xA5, true, VoiceInputState.Idle));

    // The OS lost key-up and the 120-second timeout returned the workflow to Idle.
    Assert.Equal(HotkeyAction.BeginRecording, interpreter.Handle(0xA5, true, VoiceInputState.Idle));
    return Task.CompletedTask;
}

static Task UnicodeEncoderHandlesSurrogatePairs()
{
    var strokes = UnicodeInputEncoder.Encode("中😀");

    Assert.Equal(6, strokes.Count);
    Assert.Equal((ushort)'中', strokes[0].Utf16CodeUnit);
    Assert.False(strokes[0].IsKeyUp);
    Assert.True(strokes[1].IsKeyUp);
    Assert.True(char.IsHighSurrogate((char)strokes[2].Utf16CodeUnit));
    Assert.True(char.IsLowSurrogate((char)strokes[4].Utf16CodeUnit));
    return Task.CompletedTask;
}

static Task UnicodeEncoderHandlesNewlines()
{
    var strokes = UnicodeInputEncoder.Encode("甲\r\n乙");
    Assert.Equal(6, strokes.Count);
    Assert.Equal((ushort)0x0D, strokes[2].VirtualKey);
    Assert.False(strokes[2].IsKeyUp);
    Assert.Equal((ushort)0x0D, strokes[3].VirtualKey);
    Assert.True(strokes[3].IsKeyUp);
    return Task.CompletedTask;
}

static class Assert
{
    public static void True(bool value, string? message = null)
    {
        if (!value) throw new InvalidOperationException(message ?? "Expected true but was false.");
    }

    public static void False(bool value, string? message = null) => True(!value, message ?? "Expected false but was true.");

    public static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"Expected '{expected}', got '{actual}'.");
        }
    }
}

sealed class TemporaryDirectory : IDisposable
{
    public TemporaryDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"voice-input-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose() => Directory.Delete(Path, recursive: true);
}

sealed class FakeAudioCapture(AudioBuffer audio) : IAudioCapture
{
    public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task<AudioBuffer> StopAsync(CancellationToken cancellationToken = default) => Task.FromResult(audio);
    public Task CancelAsync() => Task.CompletedTask;
}

sealed class FakeRecognizer(string text) : IRecognitionProvider
{
    public int CallCount { get; private set; }
    public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task<RecognitionResult> RecognizeAsync(AudioBuffer audio, RecognitionOptions options, CancellationToken cancellationToken = default)
    {
        CallCount++;
        return Task.FromResult(new RecognitionResult(text));
    }
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

sealed class FakeInjector : ITextInjector
{
    public string? LastText { get; private set; }
    public Task<TextInjectionResult> InsertAsync(string text, WindowTarget targetWindow, CancellationToken cancellationToken = default)
    {
        LastText = text;
        return Task.FromResult(TextInjectionResult.Succeeded);
    }
}

sealed class InMemoryHistoryStore : IHistoryStore
{
    private readonly List<HistoryEntry> _entries = new();
    public Task AddAsync(HistoryEntry entry, CancellationToken cancellationToken = default)
    {
        _entries.Insert(0, entry);
        return Task.CompletedTask;
    }
    public Task<IReadOnlyList<HistoryEntry>> GetRecentAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<HistoryEntry>>(_entries);
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _entries.RemoveAll(entry => entry.Id == id);
        return Task.CompletedTask;
    }
    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        _entries.Clear();
        return Task.CompletedTask;
    }
}
