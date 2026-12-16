using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class SettingsFileTests : IDisposable
{
    private readonly TestSettingsFolder _folder = new();
    private readonly SettingsFile _file;

    public SettingsFileTests()
    {
        _file = new SettingsFile(_folder.Path);
    }

    [Fact]
    public void CreatesTheFileOnlyOnChangeAndRestoresTheSourceDefault()
    {
        const string extension = ".mkv";
        Assert.Null(_file.Load().User.OutputExtension);
        Assert.False(File.Exists(_folder.FilePath));

        Assert.True(_file.TrySave(nameof(UserSettings.OutputExtension), extension));
        var restarted = new SettingsFile(_folder.Path);
        Assert.Equal(extension, restarted.Load().User.OutputExtension);

        Assert.True(restarted.TrySave(nameof(UserSettings.OutputExtension), null));
        Assert.Null(_file.Load().User.OutputExtension);
    }

    [Fact]
    public void UpdatesTheExistingKeyAndKeepsOtherValues()
    {
        File.WriteAllText(_folder.FilePath, """{"outputExtension":".mov","Other":{"Ids":[1,2]},"UserFolder":"Custom"}""");
        Assert.Equal(".mov", _file.Load().User.OutputExtension);
        Assert.True(_file.TrySave(nameof(UserSettings.OutputExtension), ".webm"));

        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        var ids = saved.RootElement.GetProperty("Other").GetProperty("Ids");
        Assert.Equal([1, 2], ids.EnumerateArray().Select(id => id.GetInt32()));
        Assert.Equal("Custom", saved.RootElement.GetProperty("UserFolder").GetString());
        Assert.Equal(".webm", _file.Load().User.OutputExtension);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{"OutputExtension":".mov","outputExtension":".webm"}""")]
    public void KeepsAnInvalidFileIntact(string json)
    {
        File.WriteAllText(_folder.FilePath, json);
        Assert.Null(_file.Load().User.OutputExtension);
        Assert.False(_file.TrySave(nameof(UserSettings.OutputExtension), ".mkv"));
        Assert.Equal(json, File.ReadAllText(_folder.FilePath));
    }

    [Theory]
    [InlineData("""{"OutputExtension":{"value":".mkv"}}""")]
    [InlineData("""{"OutputExtension":[".mkv"]}""")]
    public void IgnoresStructuredValuesForAFileType(string json)
    {
        File.WriteAllText(_folder.FilePath, json);
        Assert.Null(_file.Load().User.OutputExtension);
        Assert.True(_file.TrySave(nameof(UserSettings.OutputExtension), ".mov"));
        Assert.Equal(".mov", _file.Load().User.OutputExtension);
    }

    [Fact]
    public void FolderAndSortChangesPreserveBothSections()
    {
        const string json = """{"FFmpeg":{"TestedVersion":"12.3"},"user":{"OutputExtension":".mov","Other":true}}""";
        File.WriteAllText(_folder.FilePath, json);
        Assert.True(_file.TrySave(nameof(UserSettings.PreviousPath), _folder.Path));
        Assert.True(_file.TrySave(nameof(UserSettings.SortAttribute), "Size"));
        Assert.True(_file.TrySave(nameof(UserSettings.SortKind), "Descending"));

        var (media, user) = new SettingsFile(_folder.Path).Load();
        Assert.Equal("12.3", media?.TestedVersion);
        Assert.Equal(".mov", user.OutputExtension);
        Assert.Equal(_folder.Path, user.PreviousPath);
        Assert.Equal("Size", user.SortAttribute);
        Assert.Equal("Descending", user.SortKind);
        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        Assert.True(saved.RootElement.GetProperty("user").GetProperty("Other").GetBoolean());
    }

    [Fact]
    public void InvalidUserChoiceDoesNotDisableFFmpegOrResetTheFolderAndOrder()
    {
        const string json = """{"User":{"OutputExtension":[".mov"],"SortKind":"Descending","PreviousPath":"D:\\Clips"}}""";
        File.WriteAllText(_folder.FilePath, json);
        var (media, user) = _file.Load();
        Assert.NotNull(media);
        Assert.Null(user.OutputExtension);
        Assert.Equal("Descending", user.SortKind);
        Assert.Equal(@"D:\Clips", user.PreviousPath);
    }

    [Fact]
    public void UpdatingAFlatKeyDoesNotCreateADuplicate()
    {
        File.WriteAllText(_folder.FilePath, """{"User:SortKind":"Ascending"}""");
        Assert.Equal("Ascending", _file.Load().User.SortKind);
        Assert.True(_file.TrySave(nameof(UserSettings.SortKind), "Descending"));
        Assert.Equal("Descending", _file.Load().User.SortKind);
    }

    [Fact]
    public void AFailedReplacementLeavesNoTemporaryFile()
    {
        Assert.True(_file.TrySave(nameof(UserSettings.OutputExtension), ".mov"));
        using var locked = File.OpenRead(_folder.FilePath);
        Assert.False(_file.TrySave(nameof(UserSettings.OutputExtension), ".webm"));
        Assert.Equal(".mov", _file.Load().User.OutputExtension);
        Assert.Single(Directory.GetFiles(_folder.Path));
    }

    public void Dispose()
    {
        _folder.Dispose();
    }
}
