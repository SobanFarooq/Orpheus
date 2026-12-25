namespace Orpheus.Tests;

public class CaptionMoodTests
{
    [Theory]
    [InlineData("<i>I love you.</i>", Reaction.Love)]
    [InlineData("[Kissing]", Reaction.Kiss)]
    [InlineData("Mwah!", Reaction.Kiss)]
    [InlineData("Don't kiss him.", null)]
    [InlineData("Awww, so adorable!", Reaction.Cute)]
    [InlineData("🥰", Reaction.Cute)]
    [InlineData("[FIGHTING]", Reaction.Angry)]
    [InlineData("Stop fighting!", Reaction.Angry)]
    [InlineData("You and me ❤", Reaction.Love)]
    [InlineData("How dare you!", Reaction.Angry)]
    [InlineData("We did it!", Reaction.Celebrating)]
    [InlineData("(thunder rumbling)", Reaction.Scared)]
    [InlineData("[sobbing]", Reaction.Sad)]
    [InlineData(@"{\an8}[laughter]", Reaction.Laughing)]
    [InlineData("We don't love you.", null)]
    [InlineData("I'm not scared.", null)]
    [InlineData("The firefighter waved.", null)]
    [InlineData("It's a quiet day.", null)]
    public void ReadsDialogueAndSoundCues(string text, Reaction? expected)
        => Assert.Equal(expected, CaptionMood.Recognize(text));

    [Fact]
    public async Task MultilineCuesRespectBoundariesAndSkipNeutralText()
    {
        using var input = new StringReader("""
            1
            00:00:01,010 --> 00:00:03,500
            I love
            you.

            2
            00:00:05,010 --> 00:00:06,500
            Hello.

            3
            00:00:07,600 --> 00:00:09,100
            [swords clash]
            """);
        List<CaptionMood> cues = [];
        await foreach (var cue in CaptionMood.Read(input)) cues.Add(cue);
        Assert.Equal(2, cues.Count);
        Assert.Equal(Reaction.Love, cues[0].Mood);
        Assert.False(cues[0].Active(1009));
        Assert.True(cues[0].Active(1010));
        Assert.False(cues[0].Active(3500));
        Assert.Equal(Reaction.Angry, cues[1].Mood);
    }
}
