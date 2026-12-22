using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.TestHost;

public sealed class TestFolderTests
{
    public TestFolderTests()
    {
    }

    [Fact]
    public void RepeatedDisposalLeavesAReplacementDirectoryAlone()
    {
        var folder = new TestSettingsFolder();
        folder.Dispose();
        Assert.False(Directory.Exists(folder.Path));

        var replacement = Directory.CreateDirectory(folder.Path);
        try
        {
            folder.Dispose();
            Assert.True(Directory.Exists(replacement.FullName));
        }
        finally
        {
            if (Directory.Exists(replacement.FullName))
            {
                replacement.Delete();
            }
        }
    }

    [Fact]
    public void DisposalAcceptsAnAlreadyRemovedDirectory()
    {
        var folder = new TestSettingsFolder();
        Directory.Delete(folder.Path);

        folder.Dispose();

        Assert.False(Directory.Exists(folder.Path));
    }
}
