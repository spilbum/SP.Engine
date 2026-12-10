using System.Security.Cryptography;
using BenchmarkDotNet.Attributes;
using SP.Core.Buffers;
using SP.Engine.Runtime.Compression;
using SP.Engine.Runtime.Networking;
using SP.Engine.Runtime.Security;

namespace SP.Engine.Benchmarks.Micro.Benchmarks;

[MemoryDiagnoser]
public class PipelineBenchmarks
{
    [Params(64, 512, 1400, 4096)]
    public int PayloadSize { get; set; }

    private byte[] _plain = null!;
    private byte[] _cipher = null!;
    private byte[] _decrypted = null!;
    private byte[] _compressed = null!;
    private int _compressedLength;
    private byte[] _decompressed = null!;

    private AesGcmEncryptor _encryptor = null!;
    private Lz4Compressor _compressor = null!;
    private FragmentAssembler _fragmentAssembler = null!;
    private uint _fragIdCounter;

    [GlobalSetup]
    public void Setup()
    {
        _plain = new byte[PayloadSize];
        // Semi-compressible pattern (realistic game state payload)
        for (var i = 0; i < PayloadSize; i++)
        {
            _plain[i] = (byte)(i % 32);
        }

        var key = new byte[32];
        RandomNumberGenerator.Fill(key);
        _encryptor = new AesGcmEncryptor(key);
        _compressor = new Lz4Compressor(maxDecompressedSize: 65536);

        _cipher = new byte[_encryptor.GetCiphertextLength(PayloadSize)];
        _decrypted = new byte[PayloadSize];
        _compressed = new byte[_compressor.GetMaxCompressedLength(PayloadSize)];
        _decompressed = new byte[PayloadSize];

        _encryptor.Encrypt(_plain, _cipher);
        _compressedLength = _compressor.Compress(_plain, _compressed);

        _fragmentAssembler = new FragmentAssembler(cleanupTimeoutSec: 10, pendingMessageThreshold: 1024, maxPayloadLength: 65536);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _encryptor.Dispose();
        _fragmentAssembler.Dispose();
    }

    [Benchmark(Description = "AesGcm Encrypt")]
    public int AesGcm_Encrypt()
        => _encryptor.Encrypt(_plain, _cipher);

    [Benchmark(Description = "AesGcm Decrypt")]
    public int AesGcm_Decrypt()
        => _encryptor.Decrypt(_cipher, _decrypted);

    [Benchmark(Description = "LZ4 Compress")]
    public int Lz4_Compress()
        => _compressor.Compress(_plain, _compressed);

    [Benchmark(Description = "LZ4 Decompress")]
    public int Lz4_Decompress()
        => _compressor.Decompress(_compressed.AsSpan(0, _compressedLength), _decompressed);

    [Benchmark(Description = "FragmentAssembler (4-Fragment Reassembly)")]
    public int FragmentAssembler_Reassemble4()
    {
        const byte totalFragments = 4;
        var fragId = ++_fragIdCounter;
        var chunkSize = Math.Max(16, PayloadSize / totalFragments);
        var headerSize = UdpHeader.ByteSize;
        var fragHeaderSize = FragmentHeader.ByteSize;

        UdpMessage? assembled = null;
        for (byte idx = 0; idx < totalFragments; idx++)
        {
            var totalFragPayload = fragHeaderSize + chunkSize;
            var buf = BufferOwnerPool.Rent(headerSize + totalFragPayload);
            var span = buf.Memory.Span;

            var udpHeader = new UdpHeader(HeaderFlags.None, sessionId: 1, protocolId: 1001, fragmented: 1, payloadLength: totalFragPayload);
            udpHeader.WriteTo(span[..headerSize]);

            var fragHeader = new FragmentHeader(fragId, idx, totalFragments);
            fragHeader.WriteTo(span.Slice(headerSize, fragHeaderSize));

            _plain.AsSpan(0, Math.Min(chunkSize, _plain.Length)).CopyTo(span.Slice(headerSize + fragHeaderSize, chunkSize));

            if (_fragmentAssembler.TryProcessFragment(udpHeader, buf, out var msg))
            {
                assembled = msg;
            }
        }

        if (assembled == null)
            return 0;

        var len = assembled.TotalLength;
        assembled.Dispose();
        return len;
    }
}
