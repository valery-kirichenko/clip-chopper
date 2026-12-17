namespace ClipChopper.Domain
{
    public sealed class AdvancedSaveSettings
    {
        public required VideoSettings Video { get; set; }
        public required VideoPresets Presets { get; init; }
        public bool HasUnsavedVideo { get; set; }
        public required AudioSelection Audio { get; set; }
        public bool HasUnsavedAudio { get; set; }
        public required ShareSettings Share { get; set; }
        public bool HasUnsavedShare { get; set; }

        /// <summary>
        /// The file type for Save and the initial type for Save as. Null keeps the source type.
        /// </summary>
        public VideoExtension? OutputExtension { get; set; }
        public string? OutputFolder { get; set; }

        public bool HasUnsavedOutput { get; set; }
    }
}
