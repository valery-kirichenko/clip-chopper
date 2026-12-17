using System;
using System.IO;
using System.Linq;
using FluentValidation;

namespace ClipChopper.Configuration
{
    internal sealed class UserSettingsValidator : AbstractValidator<UserSettings>
    {
        public UserSettingsValidator()
        {
            RuleFor(user => user.OutputExtension)
                .Must(value => value == null || EditorDefaults.FileTypes.Contains(value, StringComparer.OrdinalIgnoreCase));
            RuleFor(user => user.OutputFolder).Must(path => path == null || Path.IsPathFullyQualified(path));
            RuleFor(user => user.PreviousPath).Must(path => path == null || Path.IsPathFullyQualified(path));
            RuleFor(user => user.SortAttribute).IsEnumName(typeof(SortAttributeEnum));
            RuleFor(user => user.SortKind).IsEnumName(typeof(SortKindEnum));
        }

        public UserSettings ApplyDefaults(UserSettings user)
        {
            var invalid = Validate(user).Errors.Select(error => error.PropertyName).ToHashSet();
            return user with
            {
                OutputExtension = invalid.Contains(nameof(UserSettings.OutputExtension)) ? null : user.OutputExtension?.ToLowerInvariant(),
                OutputFolder = invalid.Contains(nameof(UserSettings.OutputFolder)) ? null : user.OutputFolder,
                PreviousPath = invalid.Contains(nameof(UserSettings.PreviousPath)) ? null : user.PreviousPath,
                SortAttribute = invalid.Contains(nameof(UserSettings.SortAttribute)) ? null : user.SortAttribute,
                SortKind = invalid.Contains(nameof(UserSettings.SortKind)) ? null : user.SortKind,
            };
        }
    }
}
