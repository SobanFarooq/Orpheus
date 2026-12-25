using System.Globalization;
using System.Text.RegularExpressions;

namespace Orpheus;

public readonly record struct CaptionMood(long Start, long End, Reaction Mood)
{
    // Compare whole phrases, including accessibility cues such as [swords clash].
    static readonly (Reaction Mood, Regex Pattern)[] rules =
    [
        (Reaction.Angry, Words("fight|fights|fighting|brawl|fistfight|combat|battle cries|shots fired|take cover|hit him|hit her|kicks? him|punch(?:es|ing)?|attack(?:s|ing)?|gunshots?|gunfire|swords? clash(?:ing)?|blows? land|kill (?:him|her|them|you)|i hate you|how dare you|furious|angrily|growls?")),
        (Reaction.Sad, Words("crying|cries|sobbing|sobs|weeping|whimpers?|heartbroken|passed away|i miss you|i'm sorry for your loss|funeral|goodbye|died|break my heart")),
        (Reaction.Scared, Words("screams?|screaming|terrified|scared|afraid|thunder(?:claps?| rumbling)?|explosions?|help me|watch out|run away|monster|danger|gasps?")),
        (Reaction.Kiss, Words("kiss(?:es|ing|ed)?|mwah+|muah+|smooch(?:es|ing)?|blows a kiss")),
        (Reaction.Cute, Words("cute|cutie|adorable|aww+|precious|blush(?:es|ing)?|so sweet|puppy|kitten|bunny|kawaii")),
        (Reaction.Love, Words("love you|love him|love her|in love|love of my life|hugs?|hugging|embrace|marry me|sweetheart|darling|my love|adore you|romantic music|falling for you|i love this|hold me|cuddles?")),
        (Reaction.Laughing, Words("laugh(?:s|ing|ter)?|giggl(?:e|es|ing)|chuckl(?:e|es|ing)|hilarious|ha ha|haha+|that's funny")),
        (Reaction.Celebrating, Words("cheers?|cheering|applause|clapping|we won|we did it|congratulations|happy birthday|hooray|victory|bravo|celebrating"))
    ];
    static Regex Words(string terms) => new(@"\b(?:" + terms + @")\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    static readonly Regex markup = new(@"<[^>]*>|\{[^}]*\}", RegexOptions.NonBacktracking);
    static readonly Regex negation = Words(@"(?:don't|do not|never|won't|can't|not|no)\s+(?:want to |going to |in )?(?:love|kiss|fight|fighting|attack|afraid|scared|laughing)");

    public static Reaction? Recognize(string line)
    {
        var text = markup.Replace(System.Net.WebUtility.HtmlDecode(line), " ").ToLowerInvariant().Replace('’', '\'');
        text = negation.Replace(Regex.Replace(text, @"\s+", " "), " ");
        if (text.Contains("😘") || text.Contains("💋")) return Reaction.Kiss;
        if (text.Contains("🥺") || text.Contains("🥰")) return Reaction.Cute;
        if (text.Contains('❤') || text.Contains("💕")) return Reaction.Love;
        foreach (var rule in rules)
            if (rule.Pattern.IsMatch(text)) return rule.Mood;
        return null;
    }

    public bool Active(long time) => time >= Start && time < End;

    // FFmpeg normalizes supported subtitle formats to a timed SRT stream.
    public static async IAsyncEnumerable<CaptionMood> Read(TextReader input, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken token = default, bool includeNeutral = false)
    {
        const string format = @"hh\:mm\:ss\,fff";
        while (await input.ReadLineAsync(token) is { } line)
        {
            var times = line.Split(" --> ");
            if (times.Length != 2 ||
                !TimeSpan.TryParseExact(times[0], format, CultureInfo.InvariantCulture, out var start) ||
                !TimeSpan.TryParseExact(times[1].Split(' ')[0], format, CultureInfo.InvariantCulture, out var end) || end <= start) continue;
            string text = "";
            while (await input.ReadLineAsync(token) is { Length: > 0 } part)
                if (text.Length < 2048) text += " " + part;
            var mood = Recognize(text);
            if (mood != null || includeNeutral)
                yield return new((long)start.TotalMilliseconds, (long)end.TotalMilliseconds, mood ?? Reaction.Watching);
        }
    }
}
