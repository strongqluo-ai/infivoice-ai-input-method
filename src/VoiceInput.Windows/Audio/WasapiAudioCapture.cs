using System.IO;
using NAudio.CoreAudioApi;
using NAudio.Dmo;
using NAudio.Wave;
using VoiceInput.Core.Audio;
using VoiceInput.Core.Contracts;

namespace VoiceInput.Windows.Audio;

public sealed class WasapiAudioCapture : IAudioCapture, IDisposable
{
    private readonly string? _deviceId;
    private readonly object _sync = new();
    private WasapiCapture? _capture;
    private MemoryStream? _buffer;
    private TaskCompletionSource? _recordingStopped;
    private Exception? _recordingException;

    public WasapiAudioCapture(string? deviceId) => _deviceId = deviceId;

    public event EventHandler<float>? LevelChanged;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync)
        {
            if (_capture is not null) throw new InvalidOperationException("麦克风已在录音。");

            using var enumerator = new MMDeviceEnumerator();
            var device = string.IsNullOrWhiteSpace(_deviceId)
                ? enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications)
                : enumerator.GetDevice(_deviceId);
            _capture = new WasapiCapture(device);
            _buffer = new MemoryStream();
            _recordingStopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _recordingException = null;
            _capture.DataAvailable += OnDataAvailable;
            _capture.RecordingStopped += OnRecordingStopped;
            _capture.StartRecording();
        }

        return Task.CompletedTask;
    }

    public async Task<AudioBuffer> StopAsync(CancellationToken cancellationToken = default)
    {
        WasapiCapture capture;
        MemoryStream buffer;
        lock (_sync)
        {
            capture = _capture ?? throw new InvalidOperationException("麦克风尚未开始录音。");
            buffer = _buffer ?? throw new InvalidOperationException("录音缓冲区不可用。");
        }

        var stopped = _recordingStopped ?? throw new InvalidOperationException("录音停止信号不可用。");
        if (!stopped.Task.IsCompleted) capture.StopRecording();
        await stopped.Task.WaitAsync(cancellationToken);
        if (_recordingException is not null) throw new InvalidOperationException("麦克风录音异常停止。", _recordingException);

        byte[] bytes;
        WaveFormat format;
        lock (_sync)
        {
            bytes = buffer.ToArray();
            format = capture.WaveFormat;
            CleanupCapture();
        }

        var isFloat = format.Encoding == WaveFormatEncoding.IeeeFloat ||
            format is WaveFormatExtensible extensible && extensible.SubFormat == AudioMediaSubtypes.MEDIASUBTYPE_IEEE_FLOAT;
        var encoding = isFloat
            ? PcmSampleEncoding.IeeeFloat
            : PcmSampleEncoding.Pcm;
        var samples = PcmByteDecoder.Decode(bytes, encoding, format.BitsPerSample);
        return new AudioBuffer(Pcm16Converter.ToMono16Khz(samples, format.SampleRate, format.Channels));
    }

    public Task CancelAsync()
    {
        lock (_sync)
        {
            if (_capture is not null)
            {
                try { _capture.StopRecording(); } catch { }
            }
            _recordingStopped?.TrySetCanceled();
            CleanupCapture();
        }
        return Task.CompletedTask;
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs args)
    {
        WaveFormat? format;
        lock (_sync)
        {
            _buffer?.Write(args.Buffer, 0, args.BytesRecorded);
            format = _capture?.WaveFormat;
        }

        if (args.BytesRecorded > 0 && format is not null)
        {
            try
            {
                var isFloat = format.Encoding == WaveFormatEncoding.IeeeFloat ||
                    format is WaveFormatExtensible extensible && extensible.SubFormat == AudioMediaSubtypes.MEDIASUBTYPE_IEEE_FLOAT;
                var samples = PcmByteDecoder.Decode(args.Buffer.AsSpan(0, args.BytesRecorded),
                    isFloat ? PcmSampleEncoding.IeeeFloat : PcmSampleEncoding.Pcm, format.BitsPerSample);
                var sum = samples.Sum(sample => (double)sample * sample);
                var rms = samples.Length == 0 ? 0 : Math.Sqrt(sum / samples.Length) / short.MaxValue;
                LevelChanged?.Invoke(this, (float)Math.Clamp(rms * 4, 0, 1));
            }
            catch (NotSupportedException) { }
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs args)
    {
        _recordingException = args.Exception;
        _recordingStopped?.TrySetResult();
    }

    private void CleanupCapture()
    {
        if (_capture is not null)
        {
            _capture.DataAvailable -= OnDataAvailable;
            _capture.RecordingStopped -= OnRecordingStopped;
            _capture.Dispose();
        }
        _capture = null;
        _buffer?.Dispose();
        _buffer = null;
        _recordingStopped = null;
        _recordingException = null;
    }

    public void Dispose()
    {
        lock (_sync) CleanupCapture();
        GC.SuppressFinalize(this);
    }
}
