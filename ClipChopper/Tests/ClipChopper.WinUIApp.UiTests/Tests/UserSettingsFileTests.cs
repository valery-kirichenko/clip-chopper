using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class UserSettingsFileTests : IDisposable
{
    private readonly TestSettingsFolder _folder = new();
    private readonly UserSettingsFile _file;

    public UserSettingsFileTests()
    {
        _file = new UserSettingsFile(_folder.Path);
    }

    [Fact]
    public void CreatesTheFileOnlyOnChangeAndRestoresTheSourceDefault()
    {
        const string extension = ".mkv";
        Assert.Null(_file.Load().OutputExtension);
        Assert.False(File.Exists(_folder.FilePath));

        Assert.True(_file.TrySaveOutputExtension(extension));
        var restarted = new UserSettingsFile(_folder.Path);
        Assert.Equal(extension, restarted.Load().OutputExtension);

        Assert.True(restarted.TrySaveOutputExtension(null));
        Assert.Null(_file.Load().OutputExtension);
    }

    [Fact]
    public void UpdatesTheExistingKeyAndKeepsOtherValues()
    {
        File.WriteAllText(_folder.FilePath, """{"outputExtension":".mov","Other":{"Ids":[1,2]},"UserFolder":"Custom"}""");
        Assert.Equal(".mov", _file.Load().OutputExtension);
        Assert.True(_file.TrySaveOutputExtension(".webm"));

        using var saved = JsonDocument.Parse(File.ReadAllText(_folder.FilePath));
        var ids = saved.RootElement.GetProperty("Other").GetProperty("Ids");
        Assert.Equal([1, 2], ids.EnumerateArray().Select(id => id.GetInt32()));
        Assert.Equal("Custom", saved.RootElement.GetProperty("UserFolder").GetString());
        Assert.Equal(".webm", _file.Load().OutputExtension);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{"OutputExtension":".mov","outputExtension":".webm"}""")]
    public void KeepsAnInvalidFileIntact(string json)
    {
        File.WriteAllText(_folder.FilePath, json);
        Assert.Null(_file.Load().OutputExtension);
        Assert.False(_file.TrySaveOutputExtension(".mkv"));
        Assert.Equal(json, File.ReadAllText(_folder.FilePath));
    }

    [Theory]
    [InlineData("""{"OutputExtension":{"value":".mkv"}}""")]
    [InlineData("""{"OutputExtension":[".mkv"]}""")]
    public void IgnoresStructuredValuesForAFileType(string json)
    {
        File.WriteAllText(_folder.FilePath, json);
        Assert.Null(_file.Load().OutputExtension);
        Assert.True(_file.TrySaveOutputExtension(".mov"));
        Assert.Equal(".mov", _file.Load().OutputExtension);
    }

    [Fact]
    public void AFailedReplacementLeavesNoTemporaryFile()
    {
        Assert.True(_file.TrySaveOutputExtension(".mov"));
        using var locked = File.OpenRead(_folder.FilePath);
        Assert.False(_file.TrySaveOutputExtension(".webm"));
        Assert.Equal(".mov", _file.Load().OutputExtension);
        Assert.Single(Directory.GetFiles(_folder.Path));
    }

    public void Dispose()
    {
        _folder.Dispose();
    }
}
