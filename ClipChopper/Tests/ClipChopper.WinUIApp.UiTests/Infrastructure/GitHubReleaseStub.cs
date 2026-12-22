using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClipChopper.Editing.Updates;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class GitHubReleaseStub : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _respond;
    private readonly HttpClient _client;
    private int _requestCount;

    public GitHubReleaseStub() : this((_, _) => Task.FromResult(Stable("v2.3.0")))
    {
    }

    public GitHubReleaseStub(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
    {
        _respond = respond;
        _client = new HttpClient(this, disposeHandler: false);
        Releases = new GitHubReleases(_client, TimeProvider.System);
    }

    public GitHubReleases Releases { get; }
    public int RequestCount => _requestCount;
    public HttpRequestMessage? LastRequest { get; private set; }
    public Queue<HttpResponseMessage> Responses { get; } = new();

    public static HttpResponseMessage Stable(string tag) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new { tag_name = tag, draft = false, prerelease = false, html_url = "https://example.org/" }),
        Headers = { ETag = new EntityTagHeaderValue("\"stable\"") },
    };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _requestCount);
        LastRequest = request;
        return Responses.TryDequeue(out var response) ? Task.FromResult(response) : _respond(request, cancellationToken);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _client.Dispose();
            while (Responses.TryDequeue(out var response))
            {
                response.Dispose();
            }
        }

        base.Dispose(disposing);
    }
}
