namespace VoiceInput.Core.Audio;

public static class Pcm16Converter
{
    public static short[] ToMono16Khz(ReadOnlySpan<short> interleavedSamples, int sourceSampleRate, int channels)
    {
        if (sourceSampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sourceSampleRate));
        if (channels <= 0) throw new ArgumentOutOfRangeException(nameof(channels));
        if (interleavedSamples.Length % channels != 0) throw new ArgumentException("Sample count must be divisible by channel count.", nameof(interleavedSamples));
        if (interleavedSamples.IsEmpty) return Array.Empty<short>();

        var sourceFrames = interleavedSamples.Length / channels;
        var mono = new double[sourceFrames];
        for (var frame = 0; frame < sourceFrames; frame++)
        {
            long sum = 0;
            for (var channel = 0; channel < channels; channel++)
            {
                sum += interleavedSamples[frame * channels + channel];
            }

            mono[frame] = (double)sum / channels;
        }

        const int targetSampleRate = 16_000;
        if (sourceSampleRate == targetSampleRate)
        {
            return mono.Select(value => (short)Math.Clamp(Math.Round(value), short.MinValue, short.MaxValue)).ToArray();
        }

        var targetFrames = (int)Math.Round((double)sourceFrames * targetSampleRate / sourceSampleRate);
        var result = new short[targetFrames];
        var ratio = (double)sourceSampleRate / targetSampleRate;

        for (var targetIndex = 0; targetIndex < targetFrames; targetIndex++)
        {
            var sourcePosition = targetIndex * ratio;
            var left = Math.Min((int)sourcePosition, sourceFrames - 1);
            var right = Math.Min(left + 1, sourceFrames - 1);
            var fraction = sourcePosition - left;
            var value = mono[left] + (mono[right] - mono[left]) * fraction;
            result[targetIndex] = (short)Math.Clamp(Math.Round(value), short.MinValue, short.MaxValue);
        }

        return result;
    }
}
