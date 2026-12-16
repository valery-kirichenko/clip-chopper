using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;

namespace ClipChopper.Configuration
{
    public sealed class SettingsFile
    {
        public static string FileName => AppConstants.SettingsFileName;
        private readonly string? _directory;

        public SettingsFile(string? directory)
        {
            if (directory != null && !Path.IsPathFullyQualified(directory))
            {
                throw new ArgumentException("The settings directory must be an absolute path.", nameof(directory));
            }

            _directory = directory;
        }

        public static string GetPath(string directory) => Path.Combine(directory, FileName);

        public AppSettings Load(bool elevated = false)
        {
            using var defaults = typeof(SettingsFile).Assembly.GetManifestResourceStream(typeof(SettingsFile), FileName)
                ?? throw new InvalidOperationException($"The application is missing the embedded {FileName} resource.");
            using var configuration = new ConfigurationManager();
            configuration.AddJsonStream(defaults);
            configuration[ConfigurationPath.Combine(nameof(FFmpegSettings), nameof(FFmpegSettings.DownloadUrl))] =
                $"{AppConstants.FFmpegReleases}/latest";

            // An administrator must use trusted paths even after the user file loads.
            var trusted = elevated ? ReadFFmpegSettings(configuration) : null;
            try
            {
                if (_directory != null)
                {
                    configuration.AddJsonFile(GetPath(_directory), optional: true);
                }

                var media = elevated ? trusted : ReadFFmpegSettings(configuration);
                var user = configuration.GetSection(nameof(UserSettings)).Get<UserSettings>() ?? new UserSettings();
                return new AppSettings(media, new UserSettingsValidator().ApplyDefaults(user));
            }
            catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                return new AppSettings(trusted, new UserSettings());
            }
        }

        private static FFmpegSettings? ReadFFmpegSettings(IConfiguration configuration)
        {
            FFmpegSettings? options;
            try
            {
                options = configuration.GetRequiredSection(nameof(FFmpegSettings)).Get<FFmpegSettings>();
            }
            catch (InvalidOperationException)
            {
                // A failed URI or version conversion needs Retry, but the UserSettings section is still readable.
                return null;
            }

            return options != null && Validator.TryValidateObject(options, new ValidationContext(options), null, validateAllProperties: true)
                ? options
                : null;
        }

        public bool TrySave(string key, string? value)
        {
            return TrySave(nameof(UserSettings), key, value);
        }

        public bool TrySaveFFmpegFolder(string folder)
        {
            return FFmpegSettingsValidator.IsAbsoluteFolder(folder) &&
                TrySave(nameof(FFmpegSettings), nameof(FFmpegSettings.ExistingFolder), folder);
        }

        private bool TrySave(string section, string key, string? value)
        {
            if (_directory == null)
            {
                return false;
            }

            var path = GetPath(_directory);
            var temporary = path + "." + Path.GetRandomFileName();
            try
            {
                Directory.CreateDirectory(_directory);
                var root = File.Exists(path)
                    ? JsonNode.Parse(
                        File.ReadAllText(path),
                        new JsonNodeOptions { PropertyNameCaseInsensitive = true },
                        new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }
                    )
                    : new JsonObject
                    {
                        [nameof(FFmpegSettings)] = new JsonObject(),
                        [nameof(UserSettings)] = new JsonObject(),
                    };
                if (root is not JsonObject settings)
                {
                    return false;
                }

                settings[section] ??= new JsonObject();
                if (settings[section] is not JsonObject options)
                {
                    return false;
                }

                settings.Remove(ConfigurationPath.Combine(section, key));
                options[key] = value;

                try
                {
                    File.WriteAllText(temporary, settings.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                    File.Move(temporary, path, overwrite: true);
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
