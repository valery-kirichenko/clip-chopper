namespace ClipChopper.Domain
{
    public sealed class AdvancedSaveSettings
    {
        public required VideoSettings Video { get; set; }
        public required VideoPresets Presets { get; init; }
        public bool HasUnsavedVideo { get; set; }
        public required AudioSelection Audio { get; set; }
        public bool HasUnsavedAudio { get; set; }

        /// <summary>
        /// The initial file type in Save. A null value keeps the type of the current source file.
        /// </summary>
        public string? OutputExtension { get; set; }

        public bool HasUnsavedOutput { get; set; }
    }
}
