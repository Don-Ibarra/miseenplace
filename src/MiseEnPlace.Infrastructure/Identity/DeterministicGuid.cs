using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace MiseEnPlace.Infrastructure.Identity;

/// <summary>UUID v5 (RFC 9562): el mismo handle produce siempre el mismo <c>ChefId</c>.</summary>
public static class DeterministicGuid
{
    public static readonly Guid ChefNamespace = new("0b1b7c3e-5d2a-4f6e-9a77-2f1c8e4d6b90");

    public static Guid ForChefHandle(string handle)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(handle);
        return Create(ChefNamespace, handle);
    }

    [SuppressMessage("Security", "CA5350:Do Not Use Weak Cryptographic Algorithms",
        Justification = "RFC 9562 define el UUID v5 con SHA-1; es un identificador, no un uso criptográfico.")]
    private static Guid Create(Guid namespaceId, string name)
    {
        var nameBytes = Encoding.UTF8.GetBytes(name);
        var input = new byte[16 + nameBytes.Length];
        namespaceId.TryWriteBytes(input, bigEndian: true, out _);
        nameBytes.CopyTo(input, 16);

        Span<byte> hash = stackalloc byte[SHA1.HashSizeInBytes];
        SHA1.HashData(input, hash);

        var uuid = hash[..16];
        uuid[6] = (byte)((uuid[6] & 0x0F) | 0x50);
        uuid[8] = (byte)((uuid[8] & 0x3F) | 0x80);
        return new Guid(uuid, bigEndian: true);
    }
}
