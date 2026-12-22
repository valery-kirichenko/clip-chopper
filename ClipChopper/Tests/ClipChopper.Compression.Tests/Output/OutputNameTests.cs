using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using Xunit;

namespace ClipChopper.Compression.Tests.Output;

public sealed class OutputNameTests
{
    private static readonly DateTime Created = new(2026, 8, 1, 0, 5, 6);

    public OutputNameTests()
    {
    }

    [Theory]
    [InlineData("clip..mp4")]
    [InlineData("clip .mp4")]
    public void KeepsLegalCharactersBeforeTheExtension(string source)
    {
        var result = OutputName.Render("Trimmed <FILENAME>", source, Created);
        Assert.Equal("Trimmed " + source, result.FileName(VideoExtension.Mp4, DuplicateSuffix.Parentheses));
    }

    [Fact]
    public void UsesTheRecordingTimeAndKeepsTheCounterOnlyInTheSourceName()
    {
        const string recording = "Game 2026.07.31 - 23.48.32.07.DVR.mp4";
        var result = OutputName.Render("<START:HHmm_dd_MM_yyyy> <FILENAME> <START:ss>", recording, Created);

        Assert.False(result.UsedCreationTime);
        Assert.Equal("2348_31_07_2026 Game 2026.07.31 - 23.48.32.07.DVR 32.mkv",
            result.FileName(VideoExtension.Mkv, DuplicateSuffix.Parentheses));
    }

    [Fact]
    public void RecognizesObsTimeInAnAlreadyTrimmedName()
    {
        var result = OutputName.Render("<START:dd MMM yyyy HH-mm-ss>", "Trimmed Replay 2024-02-29 12-34-56 (2).mkv", Created);

        Assert.False(result.UsedCreationTime);
        Assert.Equal("29 Feb 2024 12-34-56", result.Stem);
    }

    [Theory]
    [InlineData("game.mp4")]
    [InlineData("game 2026.02.29 - 22.00.00.05.DVR.mp4")]
    [InlineData("Replay 2026-07-31 24-10-10.mkv")]
    public void WarnsOnlyWhenTheTemplateNeedsAnUnavailableTimestamp(string source)
    {
        var result = OutputName.Render("Converted_<START:HHmm_dd_MM_yyyy>", source, Created);
        Assert.True(result.UsedCreationTime);
        Assert.Equal("Converted_0005_01_08_2026", result.Stem);
        Assert.False(OutputName.Render("Trimmed <FILENAME>", source, Created).UsedCreationTime);
    }

    [Fact]
    public void AddsANumberBeforeTheOutputExtensionWithoutChangingExistingNumbers()
    {
        var result = OutputName.Render("<FILENAME>", "part.1_3 (2).mov", Created);
        Assert.Equal("part.1_3 (2).mp4", result.FileName(VideoExtension.Mp4, DuplicateSuffix.Underscore));
        Assert.Equal("part.1_3 (2)_7.mp4", result.FileName(VideoExtension.Mp4, DuplicateSuffix.Underscore, 7));
        Assert.Equal("part.1_3 (2) (11).webm", result.FileName(VideoExtension.WebM, DuplicateSuffix.Parentheses, 11));
    }

    [Theory]
    [ClassData(typeof(InvalidNameTemplates))]
    public void RejectsAnInvalidTemplateOrExpansion(string template)
    {
        Assert.Throws<ArgumentException>(() => OutputName.Render(template, "game.mp4", Created));
    }

    [Fact]
    public void IncludesTheExtensionAndNumberInTheWindowsLengthLimit()
    {
        var result = OutputName.Render(new string('a', 251), "game.mp4", Created);
        Assert.Equal(255, result.FileName(VideoExtension.Mp4, DuplicateSuffix.Parentheses).Length);
        Assert.Throws<ArgumentException>(() => result.FileName(VideoExtension.WebM, DuplicateSuffix.Parentheses));
        Assert.Throws<ArgumentException>(() => result.FileName(VideoExtension.Mp4, DuplicateSuffix.Underscore, 1));
    }

    [Fact]
    public void AllowsADevicePrefixThatIsPartOfALongerName()
    {
        var result = OutputName.Render("<FILENAME>", "COM10.replay.mkv", Created);
        Assert.Equal("COM10.replay", result.Stem);
    }

    [Fact]
    public void ChecksBothTemplatesAndTheSuffixWithoutOpeningARecording()
    {
        var settings = new NamingSettings("Trim <FILENAME>", "Share_<START:HHmm>", DuplicateSuffix.Parentheses);
        Assert.Null(settings.ValidationError());
        var examples = settings.Examples(VideoExtension.Mkv, VideoExtension.WebM);
        Assert.Null(examples.Error);
        Assert.Equal("Trim clip.mkv", examples.Trim);
        Assert.Equal("Share_2116.webm", examples.Share);
        Assert.NotNull((settings with { TrimTemplate = "<UNKNOWN>" }).ValidationError());
        Assert.NotNull((settings with { ShareTemplate = "<START:HH:mm>" }).ValidationError());
        Assert.NotNull((settings with { Suffix = DuplicateSuffix.Unknown }).ValidationError());
    }
}
