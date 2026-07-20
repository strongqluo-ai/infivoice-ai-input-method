using System.Diagnostics;
using System.Text.Json;
using NAudio.Wave;
using SherpaOnnx;
using VoiceInput.Core.Audio;
using VoiceInput.Core.Models;
using VoiceInput.Core.Processing;

var options = Arguments.Parse(args);
if (options is null)
{
    Console.Error.WriteLine("用法: VoiceInput.Benchmark --model-dir <目录> --wav-dir <目录> [--provider sensevoice|paraformer] [--iterations 200] [--references refs.tsv] [--output report.json]");
    return 2;
}

var wavFiles = Directory.GetFiles(options.WavDirectory, "*.wav").Order().ToArray();
if (wavFiles.Length == 0) throw new InvalidOperationException("样本目录中没有 WAV 文件。");
var references = LoadReferences(options.ReferencesPath);
var manifestPath = Path.Combine(options.ModelDirectory, "manifest.json");
if (File.Exists(manifestPath))
{
    await using var manifestStream = File.OpenRead(manifestPath);
    var manifest = await JsonSerializer.DeserializeAsync<ModelManifest>(manifestStream,
        new JsonSerializerOptions(JsonSerializerDefaults.Web))
        ?? throw new InvalidOperationException("模型清单格式无效。");
    var validation = await new Sha256ModelValidator().ValidateAsync(manifest, options.ModelDirectory);
    if (!validation.IsValid) throw new InvalidOperationException(string.Join("; ", validation.Errors));
}

var samples = wavFiles.Select(LoadWave).ToArray();
var initializationTimer = Stopwatch.StartNew();
using var recognizer = CreateRecognizer(options);
initializationTimer.Stop();
var coldTimer = Stopwatch.StartNew();
_ = Recognize(recognizer, samples[0]);
coldTimer.Stop();

var timings = new List<double>();
var results = new List<SampleResult>();
var peakMemory = Process.GetCurrentProcess().WorkingSet64;
for (var iteration = 0; iteration < options.Iterations; iteration++)
{
    for (var index = 0; index < samples.Length; index++)
    {
        var timer = Stopwatch.StartNew();
        var text = Recognize(recognizer, samples[index]);
        timer.Stop();
        timings.Add(timer.Elapsed.TotalMilliseconds);
        peakMemory = Math.Max(peakMemory, Process.GetCurrentProcess().WorkingSet64);
        if (iteration == 0)
        {
            var fileName = Path.GetFileName(wavFiles[index]);
            references.TryGetValue(fileName, out var expected);
            results.Add(new SampleResult(fileName, expected, text,
                expected is null ? null : CharacterErrorRate(expected, text)));
        }
    }
}

timings.Sort();
var measuredCer = results.Where(item => item.Cer.HasValue).Select(item => item.Cer!.Value).ToArray();
var report = new BenchmarkReport(options.Provider, wavFiles.Length, options.Iterations,
    initializationTimer.Elapsed.TotalMilliseconds, coldTimer.Elapsed.TotalMilliseconds,
    Percentile(timings, 50), Percentile(timings, 95), peakMemory,
    measuredCer.Length == 0 ? null : measuredCer.Average(), results);
var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
Console.WriteLine(json);
if (options.OutputPath is not null)
{
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(options.OutputPath))!);
    await File.WriteAllTextAsync(options.OutputPath, json);
}
return 0;

static OfflineRecognizer CreateRecognizer(Arguments options)
{
    var config = new OfflineRecognizerConfig();
    config.FeatConfig.SampleRate = 16_000;
    config.FeatConfig.FeatureDim = 80;
    config.ModelConfig.Tokens = Path.Combine(options.ModelDirectory, "tokens.txt");
    config.ModelConfig.NumThreads = Math.Max(1, Environment.ProcessorCount / 2);
    config.ModelConfig.Provider = "cpu";
    var model = Path.Combine(options.ModelDirectory, "model.int8.onnx");
    if (options.Provider.Equals("paraformer", StringComparison.OrdinalIgnoreCase))
        config.ModelConfig.Paraformer.Model = model;
    else
    {
        config.ModelConfig.SenseVoice.Model = model;
        config.ModelConfig.SenseVoice.Language = "auto";
        config.ModelConfig.SenseVoice.UseInverseTextNormalization = 1;
    }
    return new OfflineRecognizer(config);
}

static (float[] Samples, int SampleRate) LoadWave(string path)
{
    using var reader = new AudioFileReader(path);
    var buffer = new float[reader.WaveFormat.SampleRate * reader.WaveFormat.Channels * 180];
    var count = reader.Read(buffer, 0, buffer.Length);
    if (reader.Read(new float[1], 0, 1) != 0) throw new InvalidOperationException($"样本超过 180 秒：{path}");
    var pcm = buffer.AsSpan(0, count).ToArray().Select(value => value < 0
        ? (short)Math.Round(Math.Clamp(value, -1, 1) * 32768)
        : (short)Math.Round(Math.Clamp(value, -1, 1) * 32767)).ToArray();
    var mono = Pcm16Converter.ToMono16Khz(pcm, reader.WaveFormat.SampleRate, reader.WaveFormat.Channels);
    return (Array.ConvertAll(mono, item => item / 32768f), 16_000);
}

static string Recognize(OfflineRecognizer recognizer, (float[] Samples, int SampleRate) audio)
{
    using var stream = recognizer.CreateStream();
    stream.AcceptWaveform(audio.SampleRate, audio.Samples);
    recognizer.Decode(stream);
    return new DeterministicTextPostProcessor().Process(
        new RecognitionResult(stream.Result.Text), TextProcessingOptions.Empty);
}

static Dictionary<string, string> LoadReferences(string? path) => path is null || !File.Exists(path)
    ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    : File.ReadLines(path).Select(line => line.Split('\t', 2)).Where(parts => parts.Length == 2)
        .ToDictionary(parts => parts[0], parts => parts[1], StringComparer.OrdinalIgnoreCase);

static double CharacterErrorRate(string expected, string actual)
{
    expected = string.Concat(expected.Where(character => !char.IsWhiteSpace(character)));
    actual = string.Concat(actual.Where(character => !char.IsWhiteSpace(character)));
    if (expected.Length == 0) return actual.Length == 0 ? 0 : 1;
    var previous = Enumerable.Range(0, actual.Length + 1).ToArray();
    for (var row = 1; row <= expected.Length; row++)
    {
        var current = new int[actual.Length + 1]; current[0] = row;
        for (var column = 1; column <= actual.Length; column++)
            current[column] = Math.Min(Math.Min(current[column - 1] + 1, previous[column] + 1),
                previous[column - 1] + (expected[row - 1] == actual[column - 1] ? 0 : 1));
        previous = current;
    }
    return (double)previous[^1] / expected.Length;
}

static double Percentile(IReadOnlyList<double> sorted, double percentile) =>
    sorted[Math.Clamp((int)Math.Ceiling(sorted.Count * percentile / 100) - 1, 0, sorted.Count - 1)];

sealed record SampleResult(string File, string? Reference, string Hypothesis, double? Cer);
sealed record BenchmarkReport(string Provider, int SampleCount, int Iterations,
    double ModelInitializationMilliseconds, double ColdRecognitionMilliseconds, double P50Milliseconds,
    double P95Milliseconds, long PeakWorkingSetBytes, double? MeanCer, IReadOnlyList<SampleResult> Samples);

sealed record Arguments(string ModelDirectory, string WavDirectory, string Provider, int Iterations,
    string? ReferencesPath, string? OutputPath)
{
    public static Arguments? Parse(string[] args)
    {
        var values = args.Chunk(2).Where(pair => pair.Length == 2).ToDictionary(pair => pair[0], pair => pair[1]);
        if (!values.TryGetValue("--model-dir", out var model) || !values.TryGetValue("--wav-dir", out var wav)) return null;
        return new Arguments(model, wav, values.GetValueOrDefault("--provider", "sensevoice"),
            int.TryParse(values.GetValueOrDefault("--iterations"), out var iterations) ? iterations : 200,
            values.GetValueOrDefault("--references"), values.GetValueOrDefault("--output"));
    }
}
