using System.Threading;
using System.Threading.Tasks;

namespace ClipChopper.Compression.TargetSize;

public interface ITargetSizePassEncoder<TFile> where TFile : class, IEncodedFile
{
    /// <summary>
    /// Transfer a fresh, validated file to the caller. Clean up any partial file on failure.
    /// </summary>
    Task<TFile> EncodeAsync(TargetSizePass pass, CancellationToken cancellationToken = default);
}
