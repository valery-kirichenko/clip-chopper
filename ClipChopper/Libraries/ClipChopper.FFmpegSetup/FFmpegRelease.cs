using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Configuration;

namespace ClipChopper.FFmpegSetup
{
    internal sealed record FFmpegRelease(Version Version, long Size, string Digest)
    {
        private const int MaxMetadataBytes = 1024 * 1024;
        private const int MaxArchiveBytes = 256 * 1024 * 1024;
        private const string DigestPrefix = "sha256:";
        private const string InvalidRelease = "Could not read the FFmpeg release. Try again or install it manually.";

        private sealed record Metadata([property: JsonPropertyName("tag_name")] string? Tag, bool? Draft, bool? Prerelease, Asset?[]? Assets);
        private sealed record Asset(string? Name, long Size, string? Digest);

        public string FolderName => BuildName(Version);

        // Only use URLs for the known repository. Never follow a URL from the release JSON.
        public Uri DownloadUri => new($"{AppConstants.FFmpegReleases}/download/{Version}/{FolderName}.zip");

        private static string BuildName(Version version) => string.Format(System.Globalization.CultureInfo.InvariantCulture, AppConstants.FFmpegBuildPattern, version);

        public static async Task<FFmpegRelease> ResolveAsync(HttpClient client, Version? requested, CancellationToken token)
        {
            var selector = requested == null ? "latest" : $"tags/{requested}";
            var url = $"https://api.github.com/repos/{AppConstants.FFmpegRepository}/releases/{selector}";
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            // The client timeout ends at the response headers. Give the body the same limit.
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(client.Timeout);
            await response.Content.LoadIntoBufferAsync(MaxMetadataBytes, limit.Token).ConfigureAwait(false);

            Metadata? release;
            try
            {
                release = await response.Content.ReadFromJsonAsync<Metadata>(token).ConfigureAwait(false);
            }
            catch (JsonException error)
            {
                throw new InvalidDataException(InvalidRelease, error);
            }

            if (release is not { Draft: false, Prerelease: false, Assets: not null } ||
                !System.Version.TryParse(release.Tag, out var version) || version.ToString() != release.Tag ||
                (requested != null && version != requested))
            {
                throw new InvalidDataException(InvalidRelease);
            }

            var name = BuildName(version) + ".zip";
            var matches = release.Assets.Where(asset => asset?.Name == name).ToArray();
            if (matches is not [{ Size: > 0 and <= MaxArchiveBytes, Digest: { } digest } asset] ||
                !digest.StartsWith(DigestPrefix, StringComparison.OrdinalIgnoreCase) ||
                digest.Length != DigestPrefix.Length + 2 * SHA256.HashSizeInBytes ||
                !digest.Skip(DigestPrefix.Length).All(Uri.IsHexDigit))
            {
                throw new InvalidDataException($"FFmpeg {version} has no verifiable shared ZIP. Try a different release.");
            }

            return new FFmpegRelease(version, asset.Size, digest[DigestPrefix.Length..]);
        }
    }
}
