using System.ComponentModel.DataAnnotations;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class SettingsValidationTests
{
    public SettingsValidationTests()
    {
    }

    [Fact]
    public void RequiredFieldsAndCustomRulesRunThroughDataAnnotations()
    {
        var media = new SettingsFile(null).Load().FFmpeg;
        Assert.NotNull(media);
        var required = media with { MachineFolder = "" };
        var errors = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(required, new ValidationContext(required), errors, true));
        Assert.Contains(nameof(FFmpeg.MachineFolder), Assert.Single(errors).MemberNames);

        var invalid = media with { UserFolder = @"..\bin", DownloadUrl = new Uri("https://name@example.org/") };
        errors.Clear();
        Assert.False(Validator.TryValidateObject(invalid, new ValidationContext(invalid), errors, true));
        var fields = errors.SelectMany(error => error.MemberNames);
        Assert.Contains(nameof(FFmpeg.UserFolder), fields);
        Assert.Contains(nameof(FFmpeg.DownloadUrl), fields);
    }

    [Theory]
    [InlineData("""{"FFmpeg":{"TestedVersion":"bad"}}""")]
    [InlineData("""{"FFmpeg":{"TestedVersion":null}}""")]
    [InlineData("""{"FFmpeg":{"MachineFolder":" "}}""")]
    [InlineData("""{"FFmpeg":{"DownloadUrl":"https://name@example.org/"}}""")]
    [InlineData("""{"FFmpeg":{"DownloadUrl":"https://["}}""")]
    public void InvalidOverrideRequiresRepairButCannotChangeAdministratorDefaults(string json)
    {
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(folder.Path);
        var defaults = file.Load().FFmpeg;
        Assert.NotNull(defaults);
        File.WriteAllText(folder.FilePath, json);
        Assert.Null(file.Load().FFmpeg);
        Assert.Equal(defaults, file.Load(elevated: true).FFmpeg);
        File.Delete(folder.FilePath);
        Assert.Equal(defaults, file.Load().FFmpeg);
    }

    [Fact]
    public void KeepsValidChoicesWhenOtherFieldsAreInvalid()
    {
        using var folder = new TestSettingsFolder();
        const string json = """{"User":{"OutputExtension":".MKV","PreviousPath":"relative","SortKind":"Descending","SortAttribute":"unknown"}}""";
        File.WriteAllText(folder.FilePath, json);
        var options = new SettingsFile(folder.Path).Load();
        Assert.NotNull(options.FFmpeg);
        Assert.Equal(".mkv", options.User.OutputExtension);
        Assert.Null(options.User.PreviousPath);
        Assert.Equal(SortKindEnum.Descending, options.User.Order);
        Assert.Equal(SortAttributeEnum.Name, options.User.SortBy);
    }

    [Fact]
    public void RejectsUnsupportedTypesAndSortOrder()
    {
        using var folder = new TestSettingsFolder();
        File.WriteAllText(folder.FilePath, """{"User":{"OutputExtension":".bad","SortKind":"99","SortAttribute":"Size"}}""");
        var user = new SettingsFile(folder.Path).Load().User;
        Assert.Null(user.OutputExtension);
        Assert.Equal(SortKindEnum.Ascending, user.Order);
        Assert.Equal(SortAttributeEnum.Size, user.SortBy);
    }

    [Fact]
    public void InvalidVersionDoesNotResetTheSortOrder()
    {
        using var folder = new TestSettingsFolder();
        File.WriteAllText(folder.FilePath, """{"FFmpeg":{"TestedVersion":"bad"},"User":{"SortKind":"Descending"}}""");
        var settings = new SettingsFile(folder.Path).Load();
        Assert.Null(settings.FFmpeg);
        Assert.Equal(SortKindEnum.Descending, settings.User.Order);
    }

    [Fact]
    public void AcceptsDefinedNumericSortValuesFromOlderSettings()
    {
        using var folder = new TestSettingsFolder();
        File.WriteAllText(folder.FilePath, """{"User":{"SortKind":"1","SortAttribute":"2"}}""");
        var settings = new SettingsFile(folder.Path).Load();
        Assert.Equal(SortKindEnum.Descending, settings.User.Order);
        Assert.Equal(SortAttributeEnum.Size, settings.User.SortBy);
    }

    [Fact]
    public void SettingsPathUsesTheSameProductNameAsTheExecutable()
    {
        var paths = SettingsPaths.ForProcess(uiTest: false, elevated: false);
        Assert.NotNull(paths.SettingsDirectory);
        Assert.Equal(Path.GetFileNameWithoutExtension(TestPaths.AppExePath), AppConstants.ProductName);
        var expected = SettingsFile.GetPath(paths.SettingsDirectory);
        Assert.Equal(expected, Environment.ExpandEnvironmentVariables(SettingsPaths.DefaultFileHint));
        Assert.Throws<ArgumentException>(() => new SettingsFile("relative"));
        Assert.Null(SettingsPaths.ForProcess(uiTest: true, elevated: true).SettingsDirectory);
    }
}
