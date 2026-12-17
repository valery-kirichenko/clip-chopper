namespace ClipChopper.Configuration
{
    public enum SortAttributeEnum
    {
        Name,
        Date,
        Size,
    }

    public enum SortKindEnum
    {
        Ascending,
        Descending,
    }

    public sealed record UserSettings
    {
        public string? OutputExtension { get; set; }
        public string? OutputFolder { get; set; }
        public string? PreviousPath { get; set; }
        public string? SortAttribute { get; set; }
        public string? SortKind { get; set; }

        public SortAttributeEnum SortBy => System.Enum.Parse<SortAttributeEnum>(SortAttribute ?? nameof(SortAttributeEnum.Name));
        public SortKindEnum Order => System.Enum.Parse<SortKindEnum>(SortKind ?? nameof(SortKindEnum.Ascending));
    }
}
