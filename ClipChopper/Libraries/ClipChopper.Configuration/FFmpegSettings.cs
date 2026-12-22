using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using ClipChopper.Configuration.Validation;

namespace ClipChopper.Configuration;

public sealed record FFmpegSettings(
    [property: Required] string UserFolder,
    [property: Required] string MachineFolder,
    [property: Required] Uri DownloadUrl,
    [property: Required] Version TestedVersion
) : IValidatableObject
{
    public Version? DownloadVersion { get; init; }

    public string? ExistingFolder { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        return new FFmpegSettingsValidator().Validate(this).Errors
            .Select(error => new ValidationResult(error.ErrorMessage, [error.PropertyName]));
    }
}
