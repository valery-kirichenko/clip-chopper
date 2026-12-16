using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;

namespace ClipChopper.Configuration
{
    public sealed class UserSettingsFile
    {
        private readonly string _path;

        public UserSettingsFile(string directory)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(directory);
            if (!Path.IsPathFullyQualified(directory))
            {
                throw new ArgumentException("Use an absolute directory path.", nameof(directory));
            }

            _path = Path.Combine(directory, "settings.json");
        }

        public UserSettings Load()
        {
            if (!File.Exists(_path))
            {
                return new UserSettings();
            }

            try
            {
                using var configuration = new ConfigurationManager();
                configuration.AddJsonFile(_path);
                return configuration.Get<UserSettings>() ?? new UserSettings();
            }
            catch (Exception error) when (error is InvalidDataException or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                return new UserSettings();
            }
        }

        public bool TrySaveOutputExtension(string? extension)
        {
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
                    : new JsonObject();
                if (root is not JsonObject settings)
                {
                    return false;
                }

                settings[nameof(UserSettings.OutputExtension)] = extension;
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
