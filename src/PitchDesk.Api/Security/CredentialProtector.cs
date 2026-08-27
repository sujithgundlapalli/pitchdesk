using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using PitchDesk.Api.Options;

namespace PitchDesk.Api.Security;

public interface ICredentialProtector
{
    byte[] Protect(string plaintext);
    string Unprotect(byte[] cipher);
}

/// <summary>
/// AES-256-GCM. Layout: nonce (12 bytes) ‖ tag (16 bytes) ‖ ciphertext.
/// The key comes from configuration and must never change - see SETUP.md §11.
/// </summary>
public sealed class AesGcmCredentialProtector : ICredentialProtector
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly byte[] _key;

    public AesGcmCredentialProtector(IOptions<SecurityOptions> options)
    {
        var raw = options.Value.EncryptionKey;
        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException(
                "Security:EncryptionKey is not configured. Generate one with: openssl rand -base64 32");

        try
        {
            _key = Convert.FromBase64String(raw);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Security:EncryptionKey must be base64.");
        }

        if (_key.Length != 32)
            throw new InvalidOperationException(
                $"Security:EncryptionKey must decode to 32 bytes, got {_key.Length}.");
    }

    public byte[] Protect(string plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);

        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var result = new byte[NonceSize + TagSize + plainBytes.Length];

        var nonce = result.AsSpan(0, NonceSize);
        var tag = result.AsSpan(NonceSize, TagSize);
        var cipher = result.AsSpan(NonceSize + TagSize);

        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plainBytes, cipher, tag);

        return result;
    }

    public string Unprotect(byte[] cipherPayload)
    {
        ArgumentNullException.ThrowIfNull(cipherPayload);
        if (cipherPayload.Length <= NonceSize + TagSize)
            throw new CryptographicException("Stored credential is malformed.");

        var nonce = cipherPayload.AsSpan(0, NonceSize);
        var tag = cipherPayload.AsSpan(NonceSize, TagSize);
        var cipher = cipherPayload.AsSpan(NonceSize + TagSize);
        var plain = new byte[cipher.Length];

        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain);

        return Encoding.UTF8.GetString(plain);
    }
}
