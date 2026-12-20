using System.Media;

namespace PlainPaste;

/// <summary>A short, soft two-note chime, generated here so no sound file is needed.</summary>
internal static class Sound
{
    private const int SampleRate = 22050;
    private static readonly SoundPlayer Player = new(new MemoryStream(CreateWave()));

    public static void Play(bool wait = false)
    {
        try
        {
            if (wait) Player.PlaySync();
            else Player.Play();
        }
        catch (InvalidOperationException)
        {
            // The sound is only a confirmation, so carry on without it.
        }
    }

    internal static byte[] CreateWave()
    {
        var samples = Note(660, 0.06).Concat(Note(990, 0.10)).ToArray();
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + samples.Length * 2);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1); // PCM
        writer.Write((short)1); // Mono
        writer.Write(SampleRate);
        writer.Write(SampleRate * 2); // Bytes per second
        writer.Write((short)2); // Bytes per sample
        writer.Write((short)16); // Bits per sample
        writer.Write("data"u8);
        writer.Write(samples.Length * 2);
        foreach (var sample in samples) writer.Write(sample);
        writer.Flush();
        return stream.ToArray();
    }

    private static IEnumerable<short> Note(double frequency, double seconds)
    {
        var count = (int)(SampleRate * seconds);
        for (var i = 0; i < count; i++)
        {
            // Fade in and out, or the note starts and ends with a click.
            var envelope = Math.Sin(Math.PI * i / count);
            yield return (short)(5000 * envelope * Math.Sin(2 * Math.PI * frequency * i / SampleRate));
        }
    }
}
