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

            // An administrator must use trusted paths even after the user file loads.
            var trusted = elevated ? ReadFFmpeg(configuration) : null;
            try
            {
                if (_directory != null)
                {
                    configuration.AddJsonFile(GetPath(_directory), optional: true);
                }

                var media = elevated ? trusted : ReadFFmpeg(configuration);
                var user = configuration.GetSection(nameof(User)).Get<User>() ?? new User();
                if (user.OutputExtension == null)
                {
                    user = user with { OutputExtension = configuration[nameof(User.OutputExtension)] };
                }

                return new AppSettings(media, new UserValidator().ApplyDefaults(user));
            }
            catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                return new AppSettings(trusted, new User());
            }
        }

        private static FFmpeg? ReadFFmpeg(IConfiguration configuration)
        {
            FFmpeg? options;
            try
            {
                options = configuration.GetRequiredSection(nameof(FFmpeg)).Get<FFmpeg>();
            }
            catch (InvalidOperationException)
            {
                // A failed URI or version conversion needs Retry, but the User section is still readable.
                return null;
            }

            return options != null && Validator.TryValidateObject(options, new ValidationContext(options), null, validateAllProperties: true)
                ? options
                : null;
        }

        public bool TrySave(string key, string? value)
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
                    : new JsonObject { [nameof(FFmpeg)] = new JsonObject() };
                if (root is not JsonObject settings)
                {
                    return false;
                }

                settings[nameof(User)] ??= new JsonObject();
                if (settings[nameof(User)] is not JsonObject user)
                {
                    return false;
                }

                settings.Remove(ConfigurationPath.Combine(nameof(User), key));
                user[key] = value;
                if (key == nameof(User.OutputExtension))
                {
                    settings.Remove(key);
                }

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
