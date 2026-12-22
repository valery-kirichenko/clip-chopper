using System.Linq;
using FluentValidation;

namespace ClipChopper.Configuration.Validation;

internal sealed class EditorSettingsValidator : AbstractValidator<EditorSettings>
{
    public EditorSettingsValidator()
    {
        RuleFor(editor => editor.FilesPaneWidth).Must(width => EditorSettings.PaneWidths.Contains(width));
        RuleFor(editor => editor.PreciseSeeking).IsInEnum();
        RuleFor(editor => editor.StartupVolume).InclusiveBetween(0, EditorSettings.MaximumVolume);
    }
}
