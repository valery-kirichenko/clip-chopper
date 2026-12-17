namespace ClipChopper.Domain
{
    public sealed record AdvancedSaveSettings
    {
        public required VideoSettings Video { get; init; }
        public required VideoPresets Presets { get; init; }
        public required AudioSelection Audio { get; init; }
        public required ShareSettings Share { get; init; }
        public required NamingSettings Naming { get; init; }

        /// <summary>
        /// The file type for Save and the initial type for Save as. Null keeps the source type.
        /// </summary>
        public VideoExtension? OutputExtension { get; init; }
        public string? OutputFolder { get; init; }

        public SaveMode Mode(bool crop) => Share switch
        {
            _ when crop => SaveMode.Crop,
            _ when !Video.Reencode => SaveMode.Trim,
            { SeparateFile: false } => SaveMode.ShareOnly,
            { UseTrimmedFile: true } => SaveMode.ShareFromTrim,
            _ => SaveMode.TrimAndShare,
        };
    }
}
