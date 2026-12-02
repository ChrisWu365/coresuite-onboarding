using System.Security.Cryptography;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public class FieldProtectorTests
{
    // Where the value is stored; every value is bound to such a context (see FieldProtectorContextTests).
    private const string Context = "hr.candidates.email|0198c1d2-0000-7000-8000-000000000001";

    private static readonly byte[] Key = RandomNumberGenerator.GetBytes(32);

    private readonly AesGcmFieldProtector _protector = new(Key);

    [Theory]
    [InlineData("")]
    [InlineData("jane@example.com")]
    [InlineData("12 Kārearea Lane, Ōtaki 5512 – 日本語")]
    public void Unprotect_returns_what_was_protected(string plaintext)
    {
        var ciphertext = _protector.Protect(plaintext, Context);

        Assert.NotEqual(plaintext, ciphertext);
        Assert.Equal(plaintext, _protector.Unprotect(ciphertext, Context));
    }

    [Fact]
    public void A_long_value_round_trips()
    {
        var plaintext = new string('x', 10_000);

        Assert.Equal(plaintext, _protector.Unprotect(_protector.Protect(plaintext, Context), Context));
    }

    [Fact]
    public void Equal_plaintexts_produce_different_ciphertexts()
    {
        var first = _protector.Protect("jane@example.com", Context);
        var second = _protector.Protect("jane@example.com", Context);

        Assert.NotEqual(first, second);
        Assert.Equal(_protector.Unprotect(first, Context), _protector.Unprotect(second, Context));
    }

    [Fact]
    public void Output_is_base64_of_nonce_ciphertext_and_tag()
    {
        var bytes = Convert.FromBase64String(_protector.Protect("abc", Context));

        // 12-byte nonce + 3 bytes of ciphertext + 16-byte tag.
        Assert.Equal(12 + 3 + 16, bytes.Length);
        Assert.DoesNotContain("abc", _protector.Protect("abc", Context));
    }

    [Fact]
    public void Tampering_with_any_byte_is_rejected()
    {
        var bytes = Convert.FromBase64String(_protector.Protect("jane@example.com", Context));

        for (var index = 0; index < bytes.Length; index++)
        {
            var tampered = (byte[])bytes.Clone();
            tampered[index] ^= 0x01;

            Assert.ThrowsAny<CryptographicException>(() => _protector.Unprotect(Convert.ToBase64String(tampered), Context));
        }
    }

    [Theory]
    [InlineData("not base64 !!")]
    [InlineData("")]
    [InlineData("AAAA")]
    public void Malformed_or_truncated_values_are_rejected(string value)
    {
        Assert.ThrowsAny<CryptographicException>(() => _protector.Unprotect(value, Context));
    }

    [Fact]
    public void A_value_protected_with_another_key_is_rejected()
    {
        var other = new AesGcmFieldProtector(RandomNumberGenerator.GetBytes(32));

        Assert.ThrowsAny<CryptographicException>(() => other.Unprotect(_protector.Protect("jane@example.com", Context), Context));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(16)]
    [InlineData(31)]
    [InlineData(33)]
    public void A_key_that_is_not_32_bytes_is_rejected(int length)
    {
        var exception = Assert.Throws<ArgumentException>(() => new AesGcmFieldProtector(new byte[length]));

        Assert.Equal("key", exception.ParamName);
    }

    [Fact]
    public void The_protector_keeps_its_own_copy_of_the_key()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var protector = new AesGcmFieldProtector(key);
        var ciphertext = protector.Protect("secret", Context);

        Array.Clear(key);

        Assert.Equal("secret", protector.Unprotect(ciphertext, Context));
    }

    [Fact]
    public void A_base64_32_byte_key_from_configuration_is_accepted()
    {
        var fromConfiguration = AesGcmFieldProtector.FromBase64Key($"  {Convert.ToBase64String(Key)}  ");

        Assert.Equal("secret", fromConfiguration.Unprotect(_protector.Protect("secret", Context), Context));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_configured_key_stops_startup(string? configured)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => AesGcmFieldProtector.FromBase64Key(configured));

        Assert.Contains("App:DataEncryptionKey", exception.Message);
        Assert.Contains("missing", exception.Message);
    }

    [Theory]
    [InlineData("not-base64!")]
    [InlineData(16)]
    [InlineData(31)]
    [InlineData(33)]
    [InlineData(64)]
    public void A_configured_key_that_is_not_base64_of_32_bytes_stops_startup(object configured)
    {
        var value = configured is int length ? Convert.ToBase64String(new byte[length]) : (string)configured;

        var exception = Assert.Throws<InvalidOperationException>(() => AesGcmFieldProtector.FromBase64Key(value));

        Assert.Contains("App:DataEncryptionKey", exception.Message);
        Assert.Contains("not valid", exception.Message);
    }
}
