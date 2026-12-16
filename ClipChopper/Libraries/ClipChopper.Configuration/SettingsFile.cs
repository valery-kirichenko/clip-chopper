using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;

namespace ClipChopper.Configuration
{
    public sealed class SettingsFile
    {
        public const string FileName = "settings.json";
        private readonly string? _path;

        public SettingsFile(string? directory)
        {
            if (directory != null && Path.IsPathFullyQualified(directory))
            {
                _path = Path.Combine(directory, FileName);
            }
        }

        public (FFmpegSettings? FFmpeg, UserSettings User) Load(bool elevated = false)
        {
            using var defaults = typeof(SettingsFile).Assembly.GetManifestResourceStream(typeof(SettingsFile), FileName);
            using var configuration = new ConfigurationManager();
            configuration.AddJsonStream(defaults!);
            var ffmpeg = configuration.GetSection("FFmpeg");

            // Read trusted paths before a user file can override them.
            var trusted = elevated ? ffmpeg.Get<FFmpegSettings>() : null;
            try
            {
                if (_path != null && File.Exists(_path))
                {
                    configuration.AddJsonFile(_path);
                }

                var media = elevated ? trusted : ffmpeg.Get<FFmpegSettings>();
                var section = configuration.GetSection("User");
                // Bind each choice independently so one invalid value cannot reset the others.
                var user = new UserSettings
                {
                    OutputExtension = section.GetValue<string>(nameof(UserSettings.OutputExtension))
                        ?? configuration[nameof(UserSettings.OutputExtension)],
                    PreviousPath = section.GetValue<string>(nameof(UserSettings.PreviousPath)),
                    SortAttribute = section.GetValue<string>(nameof(UserSettings.SortAttribute)),
                    SortKind = section.GetValue<string>(nameof(UserSettings.SortKind)),
                };
                return (media is { IsValid: true } ? media : null, user);
            }
            catch (Exception error) when (error is InvalidDataException or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                return (trusted, new UserSettings());
            }
        }

        public bool TrySave(string key, string? value)
        {
            if (_path == null)
            {
                return false;
            }

            var temporary = _path + "." + Path.GetRandomFileName();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                var root = File.Exists(_path)
                    ? JsonNode.Parse(
                        File.ReadAllText(_path),
                        new JsonNodeOptions { PropertyNameCaseInsensitive = true },
                        new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }
                    )
                    : new JsonObject { ["FFmpeg"] = new JsonObject() };
                if (root is not JsonObject settings)
                {
                    return false;
                }

                settings["User"] ??= new JsonObject();
                if (settings["User"] is not JsonObject user)
                {
                    return false;
                }

                settings.Remove($"User:{key}");
                user[key] = value;
                if (key == nameof(UserSettings.OutputExtension))
                {
                    settings.Remove(key);
                }

                try
                {
                    File.WriteAllText(temporary, settings.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                    File.Move(temporary, _path, overwrite: true);
                }
                finally
                {
                    File.Delete(temporary);
                }

                return true;
            }
            catch (Exception error) when (error is JsonException or ArgumentException or IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
