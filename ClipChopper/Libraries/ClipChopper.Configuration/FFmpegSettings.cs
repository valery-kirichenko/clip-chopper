using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

namespace ClipChopper.Configuration
{
    public sealed record FFmpegSettings(
        [property: Required] string UserFolder,
        [property: Required] string MachineFolder,
        [property: Required] Uri DownloadUrl,
        [property: Required] Version TestedVersion,
        Version? DownloadVersion = null,
        string? ExistingFolder = null
    ) : IValidatableObject
    {
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            return new FFmpegSettingsValidator().Validate(this).Errors
                .Select(error => new ValidationResult(error.ErrorMessage, [error.PropertyName]));
        }
    }
}
