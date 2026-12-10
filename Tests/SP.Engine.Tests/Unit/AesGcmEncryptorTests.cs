using System.Security.Cryptography;
using SP.Engine.Runtime.Security;
using Xunit;

namespace SP.Engine.Tests.Unit;

[Trait("Category", "Unit")]
public sealed class AesGcmEncryptorTests
{
    [Fact]
    public void EncryptDecrypt_Roundtrip_Succeeds()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        using var encryptor = new AesGcmEncryptor(key);

        var plain = "SP.Engine AES-GCM test payload 1234567890"u8.ToArray();
        var cipher = new byte[encryptor.GetCiphertextLength(plain.Length)];
        var decrypted = new byte[plain.Length];

        var cipherLen = encryptor.Encrypt(plain, cipher);
        var plainLen = encryptor.Decrypt(cipher.AsSpan(0, cipherLen), decrypted);

        Assert.Equal(plain.Length, plainLen);
        Assert.Equal(plain, decrypted);
    }

    [Fact]
    public void Decrypt_TamperedCiphertext_ThrowsCryptographicException()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        using var encryptor = new AesGcmEncryptor(key);

        var plain = new byte[128];
        RandomNumberGenerator.Fill(plain);
        var cipher = new byte[encryptor.GetCiphertextLength(plain.Length)];
        encryptor.Encrypt(plain, cipher);

        cipher[^1] ^= 0xFF; // Flip last tag byte

        var decrypted = new byte[plain.Length];
        Assert.Throws<CryptographicException>(() => encryptor.Decrypt(cipher, decrypted));
    }

    [Fact]
    public async Task EncryptAndDecrypt_ConcurrentThreads_AreThreadSafe()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        using var encryptor = new AesGcmEncryptor(key);

        const int threadCount = 8;
        const int iterationsPerThread = 2000;

        var tasks = new Task[threadCount];
        for (var t = 0; t < threadCount; t++)
        {
            var threadId = t;
            tasks[t] = Task.Run(() =>
            {
                var plain = new byte[128];
                var cipher = new byte[encryptor.GetCiphertextLength(plain.Length)];
                var decrypted = new byte[plain.Length];

                for (var i = 0; i < iterationsPerThread; i++)
                {
                    BitConverter.TryWriteBytes(plain, threadId * 100_000 + i);
                    var cLen = encryptor.Encrypt(plain, cipher);
                    var pLen = encryptor.Decrypt(cipher.AsSpan(0, cLen), decrypted);

                    Assert.Equal(plain.Length, pLen);
                    Assert.Equal(plain, decrypted);
                }
            });
        }

        await Task.WhenAll(tasks);
    }
}
