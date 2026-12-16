using System;
using System.IO;
using System.Linq;
using FluentValidation;

namespace ClipChopper.Configuration
{
    internal sealed class UserValidator : AbstractValidator<User>
    {
        public UserValidator()
        {
            RuleFor(user => user.OutputExtension)
                .Must(value => value == null || EditorDefaults.FileTypes.Contains(value, StringComparer.OrdinalIgnoreCase));
            RuleFor(user => user.PreviousPath).Must(path => path == null || Path.IsPathFullyQualified(path));
            RuleFor(user => user.SortAttribute).Must(IsDefined<SortAttributeEnum>);
            RuleFor(user => user.SortKind).Must(IsDefined<SortKindEnum>);
        }

        private static bool IsDefined<T>(string? value) where T : struct, Enum
        {
            return value == null || (Enum.TryParse<T>(value, out var choice) && Enum.IsDefined(choice));
        }

        public User ApplyDefaults(User user)
        {
            var invalid = Validate(user).Errors.Select(error => error.PropertyName).ToHashSet();
            return user with
            {
                OutputExtension = invalid.Contains(nameof(User.OutputExtension)) ? null : user.OutputExtension?.ToLowerInvariant(),
                PreviousPath = invalid.Contains(nameof(User.PreviousPath)) ? null : user.PreviousPath,
                SortAttribute = invalid.Contains(nameof(User.SortAttribute)) ? null : user.SortAttribute,
                SortKind = invalid.Contains(nameof(User.SortKind)) ? null : user.SortKind,
            };
        }
    }
}
