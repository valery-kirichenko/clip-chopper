using System.Text.Json;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed record SavedOutput(string Source, TimeSpan Start, TimeSpan End, string Output, string Kind)
{
    internal static string HistoryPath(string folder) => Path.Combine(folder, "ClipChopper.saves.jsonl");

    internal static SavedOutput[] Read(string folder) =>
        File.ReadLines(HistoryPath(folder)).Select(line => JsonSerializer.Deserialize<SavedOutput>(line)
            ?? throw new InvalidDataException("Missing save record.")).ToArray();
}
