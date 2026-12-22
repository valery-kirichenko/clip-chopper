using System.Collections;

namespace ClipChopper.Compression.Tests.Output;

public sealed class InvalidNameTemplates : IEnumerable<object[]>
{
    public InvalidNameTemplates()
    {
    }

    public IEnumerator<object[]> GetEnumerator()
    {
        foreach (var template in new[]
        {
            string.Empty, "  ", "<UNKNOWN>", "<FILENAME", "<START:>", "<START:%>", "<START:HH:mm>", "<START:yyyy/MM/dd>",
            "<START:'NUL'>", "<START:''>", @"..\clip", "dir/clip", "a*b", "a|b", "clip\n1",
            "Nul", "con.log", "AUX .txt", "COM2.tar.gz", "lpt³", "CONOUT$",
        })
        {
            yield return [template];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
