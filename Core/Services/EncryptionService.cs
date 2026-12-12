using System.Security.Cryptography;
using System.Text;

namespace LLMSensitiveDataGoverance.Core.Services;

// This local authenticated envelope is not Microsoft Information Protection.
public sealed class EncryptionService : IDisposable
{
    private readonly byte[] key;
    private bool disposed;

    public EncryptionService(ReadOnlySpan<byte> key)
    {
        if (key.Length != 32)
            throw new ArgumentException("A host-provided 256-bit key is required.", nameof(key));
        this.key = key.ToArray();
    }

    public string Encrypt(string content, string labelId)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(labelId);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plaintext = Encoding.UTF8.GetBytes(content);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(key, 16);
        try
        {
            aes.Encrypt(nonce, plaintext, ciphertext, tag, Encoding.UTF8.GetBytes(labelId));
            return string.Join('.', "v2", Convert.ToBase64String(nonce),
                Convert.ToBase64String(tag), Convert.ToBase64String(ciphertext));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public string Decrypt(string envelope, string labelId)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(labelId);
        var parts = envelope.Split('.');
        if (parts.Length != 4 || parts[0] != "v2")
            throw new CryptographicException("Unsupported encrypted envelope.");
        var ciphertext = Convert.FromBase64String(parts[3]);
        var plaintext = new byte[ciphertext.Length];
        using var aes = new AesGcm(key, 16);
        try
        {
            aes.Decrypt(Convert.FromBase64String(parts[1]), ciphertext,
                Convert.FromBase64String(parts[2]), plaintext, Encoding.UTF8.GetBytes(labelId));
            return Encoding.UTF8.GetString(plaintext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(key);
        disposed = true;
    }
}
