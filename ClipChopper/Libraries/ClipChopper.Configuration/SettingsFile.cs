using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using ClipChopper.Domain;
using Microsoft.Extensions.Configuration;

namespace ClipChopper.Configuration;

internal sealed record VideoSettingsInput(bool Reencode, string? Encoder)
{
    public string? Preset { get; set; }
    public int? Height { get; set; }
    public int? FrameRate { get; set; }
    public int? BitrateKbps { get; set; }

    public static VideoSettingsInput FromProfile(VideoSettings video) => new(video.Reencode, video.Encoder.Name)
    {
        Preset = video.Preset,
        Height = video.Height,
        FrameRate = video.FrameRate,
        BitrateKbps = video.BitrateKbps,
    };
}

internal sealed class NamingSettingsInput
{
    public string? TrimTemplate { get; set; }
    public string? ShareTemplate { get; set; }
    public string? Suffix { get; set; }
}

public sealed partial class SettingsFile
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
            string? json = null;
            if (_directory != null && File.Exists(GetPath(_directory)))
            {
                json = File.ReadAllText(GetPath(_directory));
                using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
                try
                {
                    configuration.AddJsonStream(stream);
                }
                catch (Exception error) when (error is JsonException or FormatException)
                {
                    throw new InvalidDataException("Invalid settings file.", error);
                }
            }

            var media = elevated ? trusted : ReadFFmpegSettings(configuration);
            var userSection = configuration.GetSection(nameof(UserSettings));
            var user = userSection.Get<UserSettingsInput>() ?? new UserSettingsInput();
            var folder = userSection.GetSection(nameof(UserSettings.Saving)).GetSection(nameof(SavingSettings.OutputFolder));
            // The binder flattens an empty object to null. Only an absent key or JSON null selects the source.
            if (folder.GetChildren().Any() || (json != null && folder.Value == null && HasStructuredFolder(json, folder.Path)))
            {
                user.Saving.OutputFolder = string.Empty;
            }
            var window = ReadValidated(() => configuration.GetSection(nameof(WindowSettings)).Get<WindowSettings>());
            var presets = ReadPresets(configuration) ?? basePresets;
            return new AppSettings(
                media,
                new UserSettingsValidator().ApplyDefaults(user),
                window,
                ReadVideo(configuration, presets) ?? baseVideo with { Preset = baseVideo.Encoder.DefaultPreset(presets) },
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

    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private static bool HasStructuredFolder(string json, string path)
    {
        using var document = JsonDocument.Parse(json, JsonOptions);
        return Find(document.RootElement, path);

        static bool Find(JsonElement parent, string remaining)
        {
            foreach (var property in parent.EnumerateObject())
            {
                if (remaining.Equals(property.Name, StringComparison.OrdinalIgnoreCase))
                {
                    if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                    {
                        return true;
                    }
                }
                else if (property.Value.ValueKind == JsonValueKind.Object &&
                    remaining.StartsWith(property.Name + ConfigurationPath.KeyDelimiter, StringComparison.OrdinalIgnoreCase) &&
                    Find(property.Value, remaining[(property.Name.Length + 1)..]))
                {
                    return true;
                }
            }
            return false;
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
        var input = ReadValidated(() => configuration.GetSection(nameof(VideoSettings)).Get<VideoSettingsInput>());
        if (input == null || VideoEncoder.FromName(input.Encoder) is not { } encoder)
        {
            return null;
        }

        var video = new VideoSettings(input.Reencode, encoder)
        {
            Preset = input.Preset ?? encoder.DefaultPreset(presets),
            Height = input.Height,
            FrameRate = input.FrameRate,
            BitrateKbps = input.BitrateKbps,
        };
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

    internal bool TrySaveProfile(AdvancedSaveSettings profile)
    {
        if (!profile.Video.IsValid() || !Enum.IsDefined(profile.Audio.Mode) || profile.OutputFolder is not { } folder)
        {
            return false;
        }

        return TryUpdate(settings =>
        {
            var output = OutputChoices(profile, folder);
            return UpdateUser(settings, nameof(UserSettings.Saving), output)
                && UpdateSection(settings, nameof(VideoSettings), JsonSerializer.SerializeToNode(VideoSettingsInput.FromProfile(profile.Video))!.AsObject())
                && UpdateSection(settings, nameof(AudioSettings), AudioChoices(profile.Audio.Mode))
                && UpdateSection(settings, nameof(ShareSettings), JsonSerializer.SerializeToNode(profile.Share)!.AsObject());
        });
    }

    internal bool TrySaveNaming(NamingSettings naming)
    {
        var changes = new JsonObject
        {
            [nameof(NamingSettings.TrimTemplate)] = naming.TrimTemplate,
            [nameof(NamingSettings.ShareTemplate)] = naming.ShareTemplate,
            [nameof(NamingSettings.Suffix)] = naming.Suffix.ToString(),
        };
        return naming.ValidationError() == null && TrySave(nameof(NamingSettings), changes);
    }

    private static JsonObject AudioChoices(AudioMode mode) => new() { [nameof(AudioSettings.Mode)] = mode.ToString() };

    public bool TrySaveWindow(WindowSettings window)
    {
        return JsonSerializer.SerializeToNode(window) is JsonObject changes && TrySave(nameof(WindowSettings), changes);
    }

    public bool TrySaveFFmpegFolder(string folder)
    {
        return SettingsPaths.IsAbsoluteFolder(folder) &&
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

            ResetUserChoices(settings);
            return true;
        });
    }

    private static void RemoveSection(JsonObject? settings, string section)
    {
        if (settings == null)
        {
            return;
        }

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
        return TryUpdate(settings => UpdateSection(settings, section, changes));
    }

    private static bool UpdateSection(JsonObject settings, string section, JsonObject changes)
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
                ? JsonNode.Parse(File.ReadAllText(path), new JsonNodeOptions { PropertyNameCaseInsensitive = true }, JsonOptions)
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
