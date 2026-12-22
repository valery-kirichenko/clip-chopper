using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace ClipChopper.WinUIApp.Updates;

// Manual requests in an isolated editor must stay offline even when the file is missing.
internal sealed class OfflineReleases(string? directory) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (directory == null)
        {
            throw new HttpRequestException();
        }

        var file = Path.Combine(directory, "test-release.json");
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(File.OpenRead(file)),
        });
    }
}
