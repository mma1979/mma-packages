using System.Security.Cryptography;
using Mma.Common.Helpers;
using NUnit.Framework;

namespace Mma.Packages.Tests;

public class EncryptionHelperTests
{
    [OneTimeSetUp]
    public void Setup()
    {
        EncryptionHelper.ConfigureSecret("UnitTest-SuperSecret-Key-2026-!@#");
    }

    [Test]
    public void Encrypt_And_Decrypt_Roundtrip_Uses_V2_AesGcm_With_Unique_Nonce()
    {
        const string plain = "sensitive-payload-123";

        var cipher1 = EncryptionHelper.Encrypt(plain);
        var cipher2 = EncryptionHelper.Encrypt(plain);

        Assert.That(cipher1, Does.StartWith("v2:"));
        Assert.That(cipher2, Does.StartWith("v2:"));
        Assert.That(cipher1, Is.Not.EqualTo(cipher2));
        Assert.That(EncryptionHelper.Decrypt(cipher1), Is.EqualTo(plain));
        Assert.That(EncryptionHelper.Decrypt(cipher2), Is.EqualTo(plain));
    }

    [Test]
    public void Decrypt_Tampered_V2_Ciphertext_Throws_CryptographicException()
    {
        var cipher = EncryptionHelper.Encrypt("tamper-test");
        var lastChar = cipher[^1] == 'A' ? 'B' : 'A';
        var tampered = cipher[..^1] + lastChar;

        Assert.Throws<AuthenticationTagMismatchException>(() => EncryptionHelper.Decrypt(tampered));
    }
}
