namespace ClipChopper.Domain
{
    public sealed class AdvancedSaveSettings
    {
        /// <summary>
        /// The initial file type in Save. A null value keeps the type of the current source file.
        /// </summary>
        public string? OutputExtension { get; set; }

        public bool HasUnsavedOutput { get; set; }
    }
}
