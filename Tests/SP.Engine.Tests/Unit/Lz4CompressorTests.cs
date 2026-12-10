using SP.Engine.Runtime.Compression;
using Xunit;

namespace SP.Engine.Tests.Unit;

[Trait("Category", "Unit")]
public sealed class Lz4CompressorTests
{
    [Fact]
    public void CompressDecompress_Roundtrip_PreservesData()
    {
        var compressor = new Lz4Compressor(maxDecompressedSize: 65536);
        var source = new byte[2048];
        for (var i = 0; i < source.Length; i++) source[i] = (byte)(i % 16);

        var compressed = new byte[compressor.GetMaxCompressedLength(source.Length)];
        var compressedLen = compressor.Compress(source, compressed);

        var expectedLen = compressor.GetDecompressedLength(compressed.AsSpan(0, compressedLen));
        Assert.Equal(source.Length, expectedLen);

        var output = new byte[expectedLen];
        var decompressedLen = compressor.Decompress(compressed.AsSpan(0, compressedLen), output);

        Assert.Equal(source.Length, decompressedLen);
        Assert.Equal(source, output);
    }

    [Fact]
    public void GetDecompressedLength_ExceedsLimit_ThrowsInvalidDataException()
    {
        var bigCompressor = new Lz4Compressor(maxDecompressedSize: 65536);
        var smallLimitCompressor = new Lz4Compressor(maxDecompressedSize: 256);

        var source = new byte[1024];
        var compressed = new byte[bigCompressor.GetMaxCompressedLength(source.Length)];
        var compressedLen = bigCompressor.Compress(source, compressed);

        Assert.Throws<InvalidDataException>(() =>
            smallLimitCompressor.GetDecompressedLength(compressed.AsSpan(0, compressedLen)));
    }
}
