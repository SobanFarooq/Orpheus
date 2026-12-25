namespace Orpheus;

public enum Reaction { Watching, Sleepy, Curious, Excited, Startled, Shadow, Love, Angry, Sad, Scared, Laughing, Celebrating, Kiss, Cute }

public sealed class SceneMeter
{
    public const int Width = 32, Height = 18;
    readonly byte[] previous = new byte[Width * Height];
    int count, quiet, hold;
    Reaction mood;

    public (Reaction Mood, double Gaze) Measure(ReadOnlySpan<byte> pixels)
    {
        if (pixels.Length != previous.Length) throw new ArgumentException("Unexpected frame size.");
        int light = 0, motion = 0, moment = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            int delta = Math.Abs(pixels[i] - previous[i]);
            light += pixels[i];
            motion += delta;
            moment += delta * (i % Width);
        }
        pixels.CopyTo(previous);
        double change = motion / (double)pixels.Length;
        double gaze = motion == 0 || count == 0 ? 0 : 2d * moment / motion / (Width - 1) - 1;
        quiet = change < 4 ? quiet + 1 : 0;
        if (count++ > 0 && change > 46) { mood = Reaction.Startled; hold = 2; }
        else if (hold > 0) hold--;
        else if (change > 17 && count > 1) { mood = Reaction.Excited; hold = 1; }
        else if (light < pixels.Length * 48) mood = Reaction.Shadow;
        else if (quiet >= 16) mood = Reaction.Sleepy;
        else mood = change > 6 && count > 1 ? Reaction.Curious : Reaction.Watching;
        return (mood, gaze);
    }
}
