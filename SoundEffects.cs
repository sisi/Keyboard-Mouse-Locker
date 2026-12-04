using System;
using System.IO;
using System.Media;

namespace KeyboardMouseLocker;

/// <summary>
/// かわいい効果音。Console.Beep は矩形波で音量指定もできないため、
/// サイン波の WAV をメモリ上で作り、振幅で音量を調整して鳴らす。
/// ロックは高→低の「ピロリン」、解除は低→高の「ピロリン♪」。
/// </summary>
public static class SoundEffects
{
    private const int SampleRate = 22050;

    public static void PlayLockSound(double volume01)
    {
        // D6(1175Hz) 90ms → A5(880Hz) 150ms、やわらかく下がる
        PlayNotes(new[] { (1174.66, 90), (880.0, 150) }, volume01);
    }

    public static void PlayUnlockSound(double volume01)
    {
        // A5(880Hz) 90ms → D6(1175Hz) 150ms、やわらかく上がる
        PlayNotes(new[] { (880.0, 90), (1174.66, 150) }, volume01);
    }

    private static void PlayNotes((double Freq, int Ms)[] notes, double volume01)
    {
        if (volume01 <= 0)
        {
            return;
        }

        if (volume01 > 1)
        {
            volume01 = 1;
        }

        try
        {
            byte[] wav = CreateWav(notes, volume01);
            using var stream = new MemoryStream(wav);
            using var player = new SoundPlayer(stream);
            // PlaySync で鳴り終わるまで待つ。呼び出し元は Task.Run している。
            player.PlaySync();
        }
        catch (Exception ex)
        {
            Logger.Log($"効果音の再生に失敗しました: {ex.Message}");
        }
    }

    private static byte[] CreateWav((double Freq, int Ms)[] notes, double volume01)
    {
        int totalSamples = 0;
        foreach (var (_, ms) in notes)
        {
            totalSamples += SampleRate * ms / 1000;
        }

        short[] samples = new short[totalSamples];
        int pos = 0;
        foreach (var (freq, ms) in notes)
        {
            int count = SampleRate * ms / 1000;
            for (int i = 0; i < count; i++)
            {
                // 立ち上がり・立ち下がりをなめらかにして「ピッ」という
                // ノイズをなくす(フェードイン 8ms、フェードアウト 12ms)。
                double t = (double)i / SampleRate;
                double env = 1.0;
                double fadeIn = 0.008;
                double fadeOut = 0.012;
                if (t < fadeIn)
                {
                    env = t / fadeIn;
                }
                else if (t > ms / 1000.0 - fadeOut)
                {
                    env = Math.Max(0, (ms / 1000.0 - t) / fadeOut);
                }

                double v = Math.Sin(2 * Math.PI * freq * t) * volume01 * env;
                samples[pos++] = (short)(v * short.MaxValue);
            }
        }

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        int dataSize = samples.Length * 2;
        writer.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
        writer.Write(36 + dataSize);
        writer.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });
        writer.Write(new[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
        writer.Write(16);
        writer.Write((short)1); // PCM
        writer.Write((short)1); // mono
        writer.Write(SampleRate);
        writer.Write(SampleRate * 2);
        writer.Write((short)2); // block align
        writer.Write((short)16); // bits
        writer.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
        writer.Write(dataSize);
        foreach (short s in samples)
        {
            writer.Write(s);
        }

        writer.Flush();
        return stream.ToArray();
    }
}
