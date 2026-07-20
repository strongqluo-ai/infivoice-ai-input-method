using VoiceInput.Core.Contracts;

namespace VoiceInput.Core.Audio;

public static class AudioSignalAnalyzer
{
    public static bool HasSpeech(AudioBuffer audio, double minimumRms = 200)
    {
        ArgumentNullException.ThrowIfNull(audio);
        if (audio.Samples.Length == 0) return false;

        double sumOfSquares = 0;
        foreach (var sample in audio.Samples)
        {
            var normalized = sample / (double)short.MaxValue;
            sumOfSquares += normalized * normalized;
        }

        var rms = Math.Sqrt(sumOfSquares / audio.Samples.Length) * short.MaxValue;
        return rms >= minimumRms;
    }
}
