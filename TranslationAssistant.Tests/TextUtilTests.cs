using TranslationAssistant.Core.Utils;

namespace TranslationAssistant.Tests;

/// <summary>
/// Similarity drives the history overwrite decision in the pipeline: a finalized sentence that scores
/// above SIM_THRESHOLD against the last stored row replaces it instead of appending a new fragment.
/// </summary>
public class TextUtilTests
{
    [Fact]
    public void Similarity_IdenticalStrings_ReturnsOne()
    {
        Assert.Equal(1.0, TextUtil.Similarity("The quick brown fox", "The quick brown fox"));
    }

    [Fact]
    public void Similarity_BothEmpty_ReturnsOne()
    {
        Assert.Equal(1.0, TextUtil.Similarity("", ""));
    }

    [Theory]
    [InlineData("", "something")]
    [InlineData("something", "")]
    public void Similarity_OneEmpty_ReturnsZero(string a, string b)
    {
        Assert.Equal(0.0, TextUtil.Similarity(a, b));
    }

    [Fact]
    public void Similarity_IsSymmetric()
    {
        const string a = "The quick brown";
        const string b = "The quick brown fox jumps";

        Assert.Equal(TextUtil.Similarity(a, b), TextUtil.Similarity(b, a), precision: 10);
    }

    [Fact]
    public void Similarity_SmallCorrection_ExceedsOverwriteThreshold()
    {
        // A caption being refined in place: Live Captions revised one word. This should overwrite
        // the previous history row rather than create a second one.
        var score = TextUtil.Similarity(
            "The quick brown fox jumps over the lazy dog",
            "The quick brown fox jumped over the lazy dog");

        Assert.True(score > TextUtil.SIM_THRESHOLD, $"expected > {TextUtil.SIM_THRESHOLD}, got {score}");
    }

    [Fact]
    public void Similarity_UnrelatedSentences_FallsBelowOverwriteThreshold()
    {
        // A genuinely new sentence must not clobber the previous row.
        var score = TextUtil.Similarity(
            "The quick brown fox jumps over the lazy dog",
            "Tokyo will see heavy rain throughout the weekend");

        Assert.True(score < TextUtil.SIM_THRESHOLD, $"expected < {TextUtil.SIM_THRESHOLD}, got {score}");
    }

    [Fact]
    public void Similarity_ShortPrefixOfLongerSentence_FallsBelowThreshold()
    {
        // A growing sentence scores low early on, which is why the pipeline also accepts a
        // StartsWith prefix match as an overwrite signal.
        var score = TextUtil.Similarity("The quick", "The quick brown fox jumps");

        Assert.True(score < TextUtil.SIM_THRESHOLD, $"expected < {TextUtil.SIM_THRESHOLD}, got {score}");
    }

    [Fact]
    public void Similarity_IsBounded()
    {
        var score = TextUtil.Similarity("abc", "xyz");

        Assert.InRange(score, 0.0, 1.0);
    }

    [Theory]
    [InlineData('.')]
    [InlineData('?')]
    [InlineData('!')]
    [InlineData('。')]
    [InlineData('？')]
    [InlineData('！')]
    public void PuncEos_CoversAsciiAndFullWidthTerminators(char terminator)
    {
        Assert.Contains(terminator, TextUtil.PUNC_EOS);
    }

    [Theory]
    [InlineData(',')]
    [InlineData('、')]
    [InlineData(';')]
    public void PuncEos_ExcludesNonTerminatingPunctuation(char punctuation)
    {
        Assert.DoesNotContain(punctuation, TextUtil.PUNC_EOS);
    }

    [Fact]
    public void ShortenDisplaySentence_UnderLimit_ReturnsUnchanged()
    {
        Assert.Equal("short", TextUtil.ShortenDisplaySentence("short", 10));
    }

    [Fact]
    public void ShortenDisplaySentence_OverLimit_TruncatesAndAppendsEllipsis()
    {
        Assert.Equal("abcde...", TextUtil.ShortenDisplaySentence("abcdefghij", 5));
    }

    [Fact]
    public void ShortenDisplaySentence_ExactlyAtLimit_ReturnsUnchanged()
    {
        Assert.Equal("abcde", TextUtil.ShortenDisplaySentence("abcde", 5));
    }
}
