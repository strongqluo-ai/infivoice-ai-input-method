using System.Buffers.Binary;
using System.Diagnostics;

namespace VoiceInput.Core.Audio;

public enum PcmSampleEncoding
{
    Pcm,
    IeeeFloat,
}

public static class PcmByteDecoder
{
    public static short[] Decode(
        ReadOnlySpan<byte> source,
        PcmSampleEncoding encoding,
        int bitsPerSample)
    {
        var bytesPerSample = bitsPerSample / 8;
        if (bitsPerSample <= 0 || bitsPerSample % 8 != 0 || source.Length % bytesPerSample != 0)
        {
            throw new ArgumentException("音频数据长度与采样格式不匹配。", nameof(source));
        }

        if (encoding == PcmSampleEncoding.IeeeFloat && bitsPerSample != 32)
        {
            throw new NotSupportedException("仅支持 32-bit IEEE float 音频。");
        }

        if (encoding == PcmSampleEncoding.Pcm && bitsPerSample is not (16 or 24 or 32))
        {
            throw new NotSupportedException("仅支持 16/24/32-bit PCM 音频。");
        }

        var result = new short[source.Length / bytesPerSample];
        for (var index = 0; index < result.Length; index++)
        {
            var sample = source.Slice(index * bytesPerSample, bytesPerSample);
            result[index] = encoding switch
            {
                PcmSampleEncoding.IeeeFloat => FloatToInt16(
                    BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(sample))),
                PcmSampleEncoding.Pcm when bitsPerSample == 16 =>
                    BinaryPrimitives.ReadInt16LittleEndian(sample),
                PcmSampleEncoding.Pcm when bitsPerSample == 24 =>
                    (short)(ReadInt24LittleEndian(sample) >> 8),
                PcmSampleEncoding.Pcm =>
                    (short)(BinaryPrimitives.ReadInt32LittleEndian(sample) >> 16),
                _ => throw new UnreachableException(),
            };
        }

        return result;
    }

    private static int ReadInt24LittleEndian(ReadOnlySpan<byte> sample)
    {
        var value = sample[0] | (sample[1] << 8) | (sample[2] << 16);
        return (value & 0x00800000) != 0 ? value | unchecked((int)0xFF000000) : value;
    }

    private static short FloatToInt16(float value)
    {
        if (float.IsNaN(value))
        {
            return 0;
        }

        value = Math.Clamp(value, -1f, 1f);
        return value < 0
            ? (short)Math.Round(value * 32768f)
            : (short)Math.Round(value * 32767f);
    }
}
