using System;
using System.Linq;
using System.Text.Json.Nodes;
using ClipChopper.Configuration.Validation;
using ClipChopper.Domain;
using ClipChopper.Domain.Output;
using Microsoft.Extensions.Configuration;

namespace ClipChopper.Configuration;

public sealed partial class SettingsFile
{
    public bool TrySaveDailyCheck(bool enabled) =>
        TrySaveUser(nameof(UserSettings.Updates), new JsonObject { [nameof(UpdateSettings.CheckDaily)] = enabled });

    public bool TrySaveReleaseChannel(ReleaseChannel channel) =>
        Enum.IsDefined(channel) && TrySaveUser(nameof(UserSettings.Updates), new JsonObject
        {
            [nameof(UpdateSettings.Channel)] = channel.ToString(),
        });

    public bool TrySavePreviousPath(string path) =>
        SettingsPaths.IsAbsoluteFolder(path) && TrySaveFileChoice(nameof(FilesSettings.PreviousPath), path);

    public bool TrySaveEditor(EditorSettings editor)
    {
        return new EditorSettingsValidator().Validate(editor).IsValid &&
            TrySaveUser(nameof(UserSettings.Editor), new JsonObject
            {
                [nameof(EditorSettings.FilesPaneWidth)] = editor.FilesPaneWidth,
                [nameof(EditorSettings.PreciseSeeking)] = editor.PreciseSeeking.ToString(),
                [nameof(EditorSettings.StartupVolume)] = editor.StartupVolume,
            });
    }

    public bool TrySaveAppearance(AppearanceSettings appearance)
    {
        return new AppearanceSettingsValidator().Validate(appearance).IsValid &&
            TrySaveUser(
                nameof(UserSettings.Appearance),
                new JsonObject
                {
                    [nameof(AppearanceSettings.Theme)] = appearance.Theme.ToString(),
                    [nameof(AppearanceSettings.UseMicaAlt)] = appearance.UseMicaAlt,
                }
            );
    }

    internal bool TrySaveHistoryEnabled(bool enabled)
    {
        return TrySaveUser(nameof(UserSettings.Saving), new JsonObject { [nameof(SavingSettings.SaveHistoryEnabled)] = enabled });
    }

    public bool TrySaveSortAttribute(SortAttributeEnum attribute) =>
        Enum.IsDefined(attribute) && TrySaveFileChoice(nameof(FilesSettings.SortAttribute), attribute.ToString());

    public bool TrySaveSortKind(SortKindEnum kind) =>
        Enum.IsDefined(kind) && TrySaveFileChoice(nameof(FilesSettings.SortKind), kind.ToString());

    private bool TrySaveFileChoice(string key, string value)
    {
        return TrySaveUser(nameof(UserSettings.Files), new JsonObject { [key] = value });
    }

    private static JsonObject OutputChoices(AdvancedSaveSettings profile, SaveFolder folder) => new()
    {
        [nameof(SavingSettings.OutputExtension)] = profile.OutputExtension?.Suffix,
        [nameof(SavingSettings.ShareExtension)] = profile.ShareExtension.Suffix,
        [nameof(SavingSettings.OutputFolder)] = folder.Value,
    };

    private static void ResetUserChoices(JsonObject settings)
    {
        // A partial save must preserve a damaged section. An explicit reset can replace it.
        if (settings[nameof(UserSettings)] is not JsonObject)
        {
            settings.Remove(nameof(UserSettings));
        }

        RemoveUserKeys(
            settings,
            nameof(UserSettings.Files),
            nameof(FilesSettings.SortAttribute),
            nameof(FilesSettings.SortKind)
        );
        RemoveUserKeys(
            settings,
            nameof(UserSettings.Editor),
            nameof(EditorSettings.FilesPaneWidth),
            nameof(EditorSettings.PreciseSeeking),
            nameof(EditorSettings.StartupVolume)
        );
        RemoveUserKeys(settings, nameof(UserSettings.Appearance), nameof(AppearanceSettings.Theme), nameof(AppearanceSettings.UseMicaAlt));
        RemoveUserKeys(settings, nameof(UserSettings.Updates), nameof(UpdateSettings.CheckDaily), nameof(UpdateSettings.Channel));
        RemoveUserKeys(
            settings,
            nameof(UserSettings.Saving),
            nameof(SavingSettings.OutputExtension),
            nameof(SavingSettings.ShareExtension),
            nameof(SavingSettings.OutputFolder),
            nameof(SavingSettings.SaveHistoryEnabled)
        );
    }

    private bool TrySaveUser(string section, JsonObject changes)
    {
        return TryUpdate(settings => UpdateUser(settings, section, changes));
    }

    private static bool UpdateUser(JsonObject settings, string section, JsonObject changes)
    {
        const string root = nameof(UserSettings);
        settings[root] ??= new JsonObject();
        if (settings[root] is not JsonObject user)
        {
            return false;
        }

        user[section] ??= new JsonObject();
        if (user[section] is not JsonObject options)
        {
            return false;
        }

        RemoveUserKeys(settings, section, changes.Select(pair => pair.Key).ToArray());
        foreach (var (key, value) in changes)
        {
            options[key] = value?.DeepClone();
        }
        return true;
    }

    private static void RemoveUserKeys(JsonObject settings, string section, params string[] keys)
    {
        const string root = nameof(UserSettings);
        var user = settings[root] as JsonObject;
        var nested = user?[section] as JsonObject;
        var flat = settings[ConfigurationPath.Combine(root, section)] as JsonObject;
        if (nested == null)
        {
            user?.Remove(section);
        }

        foreach (var key in keys)
        {
            // Each colon in a configuration path can also be a JSON object boundary.
            RemoveSection(settings, ConfigurationPath.Combine(root, section, key));
            RemoveSection(user, ConfigurationPath.Combine(section, key));
            RemoveSection(flat, key);
            RemoveSection(nested, key);
        }
    }
}
