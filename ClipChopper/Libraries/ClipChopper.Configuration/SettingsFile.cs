using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using ClipChopper.Domain;
using Microsoft.Extensions.Configuration;

namespace ClipChopper.Configuration;

internal sealed class NamingSettingsInput
{
    public string? TrimTemplate { get; set; }
    public string? ShareTemplate { get; set; }
    public string? Suffix { get; set; }
}

public sealed class SettingsFile
{
    public static string FileName => AppConstants.SettingsFileName;
    private readonly string? _directory;
    internal string? SettingsDirectory => _directory;

    public SettingsFile(string? directory)
    {
        if (directory != null && !Path.IsPathFullyQualified(directory))
        {
            throw new ArgumentException("The settings directory must be an absolute path.", nameof(directory));
        }

        _directory = directory;
    }

    public static string GetPath(string directory) => Path.Combine(directory, FileName);

    public AppSettings Load(bool elevated) => Load(elevated, out _);

    public AppSettings Load(bool elevated, out Exception? loadError)
    {
        loadError = null;
        using var defaults = typeof(SettingsFile).Assembly.GetManifestResourceStream(typeof(SettingsFile), FileName)
            ?? throw new InvalidOperationException($"The application is missing the embedded {FileName} resource.");
        using var configuration = new ConfigurationManager();
        configuration.AddJsonStream(defaults);
        configuration[ConfigurationPath.Combine(nameof(FFmpegSettings), nameof(FFmpegSettings.DownloadUrl))] =
            $"{AppConstants.FFmpegReleases}/latest";

        // An administrator must use trusted paths even after the user file loads.
        var trusted = elevated ? ReadFFmpegSettings(configuration) : null;
        var basePresets = ReadPresets(configuration) ?? throw new InvalidOperationException("Invalid embedded video presets.");
        var baseVideo = ReadVideo(configuration, basePresets) ?? throw new InvalidOperationException("Invalid embedded video profile.");
        var baseAudio = ReadAudio(configuration) ?? throw new InvalidOperationException("Invalid embedded audio mode.");
        var baseShare = ReadShare(configuration) ?? throw new InvalidOperationException("Invalid embedded share settings.");
        var baseNaming = ReadNaming(configuration);
        if (baseNaming.ValidationError() is { } errorMessage)
        {
            throw new InvalidOperationException(errorMessage);
        }

        try
        {
            if (_directory != null)
            {
                configuration.AddJsonFile(GetPath(_directory), optional: true);
            }

            var media = elevated ? trusted : ReadFFmpegSettings(configuration);
            var user = configuration.GetSection(nameof(UserSettings)).Get<UserSettingsInput>() ?? new UserSettingsInput();
            var window = ReadValidated(() => configuration.GetSection(nameof(WindowSettings)).Get<WindowSettings>());
            var presets = ReadPresets(configuration) ?? basePresets;
            return new AppSettings(
                media,
                new UserSettingsValidator().ApplyDefaults(user),
                window,
                ReadVideo(configuration, presets) ?? baseVideo with { Preset = presets.For(baseVideo.Encoder) },
                presets,
                ReadAudio(configuration) ?? baseAudio,
                ReadShare(configuration) ?? baseShare,
                ReadNaming(configuration)
            );
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            loadError = error;
            return new AppSettings(trusted, new UserSettings(), null, baseVideo, basePresets, baseAudio, baseShare, baseNaming);
        }
    }

    private static NamingSettings ReadNaming(IConfiguration configuration)
    {
        var section = configuration.GetSection(nameof(NamingSettings));
        var input = section.Get<NamingSettingsInput>() ?? new NamingSettingsInput();
        // The binder can keep an embedded scalar when a user supplies an object or array instead.
        string Scalar(string key, string? value) =>
            section.GetSection(key).GetChildren().Any() ? string.Empty : value ?? string.Empty;

        var suffixName = Scalar(nameof(NamingSettings.Suffix), input.Suffix);
        if (section.Value != null || section.GetChildren().Any(child => int.TryParse(child.Key, out _)) ||
            !Enum.TryParse<DuplicateSuffix>(suffixName, true, out var suffix) ||
            !suffixName.Equals(suffix.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            suffix = DuplicateSuffix.Unknown;
        }

        return new NamingSettings(
            Scalar(nameof(NamingSettings.TrimTemplate), input.TrimTemplate),
            Scalar(nameof(NamingSettings.ShareTemplate), input.ShareTemplate),
            suffix
        );
    }

    private static ShareSettings? ReadShare(IConfiguration configuration)
    {
        return ReadValidated(() => configuration.GetSection(nameof(ShareSettings)).Get<ShareSettings>());
    }

    private static AudioSettings? ReadAudio(IConfiguration configuration)
    {
        return ReadValidated(() => configuration.GetSection(nameof(AudioSettings)).Get<AudioSettings>());
    }

    private static VideoPresets? ReadPresets(IConfiguration configuration)
    {
        var presets = ReadValidated(() => configuration.GetSection(nameof(VideoPresets)).Get<VideoPresets>());
        return presets?.IsValid() == true ? presets : null;
    }

    private static VideoSettings? ReadVideo(IConfiguration configuration, VideoPresets presets)
    {
        var video = ReadValidated(() => configuration.GetSection(nameof(VideoSettings)).Get<VideoSettings>());
        if (video == null || !VideoSettings.Encoders.Contains(video.Encoder))
        {
            return null;
        }

        video.Preset ??= presets.For(video.Encoder);
        return video.IsValid() ? video : null;
    }

    private static FFmpegSettings? ReadFFmpegSettings(IConfiguration configuration)
    {
        return ReadValidated(() => configuration.GetRequiredSection(nameof(FFmpegSettings)).Get<FFmpegSettings>());
    }

    private static T? ReadValidated<T>(Func<T?> bind) where T : class
    {
        T? options;
        try
        {
            options = bind();
        }
        catch (InvalidOperationException)
        {
            // A conversion error affects only this section.
            return null;
        }

        return options != null && Validator.TryValidateObject(options, new ValidationContext(options), null, validateAllProperties: true)
            ? options
            : null;
    }

    public bool TrySavePreviousPath(string path) => TrySave(nameof(UserSettings.PreviousPath), path);

    public bool TrySaveEditor(EditorSettings editor)
    {
        return EditorSettings.PaneWidths.Contains(editor.FilesPaneWidth) &&
            Enum.IsDefined(editor.PreciseSeeking) &&
            editor.StartupVolume is >= 0 and <= EditorSettings.MaximumVolume &&
            TrySave(nameof(UserSettings), new JsonObject
            {
                [nameof(EditorSettings.FilesPaneWidth)] = editor.FilesPaneWidth,
                [nameof(EditorSettings.PreciseSeeking)] = editor.PreciseSeeking.ToString(),
                [nameof(EditorSettings.StartupVolume)] = editor.StartupVolume,
            });
    }

    internal bool TrySaveHistoryEnabled(bool enabled)
    {
        return TrySave(nameof(UserSettings), new JsonObject { [nameof(UserSettings.SaveHistoryEnabled)] = enabled });
    }

    public bool TrySaveSortAttribute(SortAttributeEnum attribute) => TrySave(nameof(UserSettings.SortAttribute), attribute.ToString());

    public bool TrySaveSortKind(SortKindEnum kind) => TrySave(nameof(UserSettings.SortKind), kind.ToString());

    private bool TrySave(string key, string? value)
    {
        return TrySave(nameof(UserSettings), new JsonObject { [key] = value });
    }

    public bool TrySaveOutput(VideoExtension? extension, string? folder)
    {
        return TrySave(nameof(UserSettings), new JsonObject
        {
            [nameof(UserSettings.OutputExtension)] = extension?.Suffix,
            [nameof(UserSettings.OutputFolder)] = folder,
        });
    }

    internal bool TrySaveNaming(NamingSettings naming)
    {
        return TrySave(nameof(NamingSettings), new JsonObject
        {
            [nameof(NamingSettings.TrimTemplate)] = naming.TrimTemplate,
            [nameof(NamingSettings.ShareTemplate)] = naming.ShareTemplate,
            [nameof(NamingSettings.Suffix)] = naming.Suffix.ToString(),
        });
    }

    public bool TrySaveShare(ShareSettings share)
    {
        return JsonSerializer.SerializeToNode(share) is JsonObject changes && TrySave(nameof(ShareSettings), changes);
    }

    public bool TrySaveAudio(AudioMode mode)
    {
        return Enum.IsDefined(mode) && TrySave(nameof(AudioSettings), new JsonObject { [nameof(AudioSettings.Mode)] = mode.ToString() });
    }

    public bool TrySaveVideo(VideoSettings video)
    {
        return video.IsValid() && JsonSerializer.SerializeToNode(video) is JsonObject changes && TrySave(nameof(VideoSettings), changes);
    }

    public bool TrySaveWindow(WindowSettings window)
    {
        return JsonSerializer.SerializeToNode(window) is JsonObject changes && TrySave(nameof(WindowSettings), changes);
    }

    public bool TrySaveFFmpegFolder(string folder)
    {
        return FFmpegSettingsValidator.IsAbsoluteFolder(folder) &&
            TrySave(nameof(FFmpegSettings), new JsonObject { [nameof(FFmpegSettings.ExistingFolder)] = folder });
    }

    internal bool TryResetPreferences()
    {
        return TryUpdate(settings =>
        {
            string[] sections =
            [
                nameof(VideoSettings), nameof(VideoPresets), nameof(AudioSettings),
                nameof(ShareSettings), nameof(NamingSettings),
            ];
            foreach (var section in sections)
            {
                RemoveSection(settings, section);
            }

            var user = settings[nameof(UserSettings)] as JsonObject;
            string[] keys =
            [
                nameof(UserSettings.OutputExtension), nameof(UserSettings.OutputFolder),
                nameof(UserSettings.SortAttribute), nameof(UserSettings.SortKind),
                nameof(UserSettings.SaveHistoryEnabled),
                nameof(EditorSettings.FilesPaneWidth), nameof(EditorSettings.PreciseSeeking), nameof(EditorSettings.StartupVolume),
            ];
            foreach (var key in keys)
            {
                user?.Remove(key);
                RemoveSection(settings, ConfigurationPath.Combine(nameof(UserSettings), key));
            }

            return true;
        });
    }

    private static void RemoveSection(JsonObject settings, string section)
    {
        // The configuration binder also reads flat keys such as "VideoSettings:Encoder".
        settings.Remove(section);
        var prefix = section + ConfigurationPath.KeyDelimiter;
        foreach (var key in settings.Select(pair => pair.Key).Where(key => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            settings.Remove(key);
        }
    }

    private bool TrySave(string section, JsonObject changes)
    {
        return TryUpdate(settings =>
        {
            if (settings[section] is not JsonObject options)
            {
                // A partial update cannot repair a damaged section.
                if (settings[section] != null && section is not (nameof(WindowSettings) or nameof(VideoSettings)
                    or nameof(AudioSettings) or nameof(ShareSettings) or nameof(NamingSettings)))
                {
                    return false;
                }

                options = new JsonObject();
                settings[section] = options;
            }

            foreach (var (key, value) in changes)
            {
                settings.Remove(ConfigurationPath.Combine(section, key));
                options[key] = value?.DeepClone();
            }

            return true;
        });
    }

    private bool TryUpdate(Func<JsonObject, bool> update)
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
            if (root is not JsonObject settings || !update(settings))
            {
                return false;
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
