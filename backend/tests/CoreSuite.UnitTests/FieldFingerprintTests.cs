using System.Security.Cryptography;
using System.Text;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>The blind index: a keyed, deterministic fingerprint used to look a value up without decrypting it.</summary>
public class FieldFingerprintTests
{
    private static readonly byte[] Key = RandomNumberGenerator.GetBytes(32);

    private readonly AesGcmFieldProtector _protector = new(Key);

    [Fact]
    public void The_same_value_and_purpose_always_give_the_same_44_character_fingerprint()
    {
        var first = _protector.Fingerprint("jane@example.com", "email");

        Assert.Equal(first, _protector.Fingerprint("jane@example.com", "email"));
        Assert.Equal(first, new AesGcmFieldProtector(Key).Fingerprint("jane@example.com", "email"));
        Assert.Equal(44, first.Length);
        Assert.Equal(32, Convert.FromBase64String(first).Length);
    }

    [Fact]
    public void The_caller_normalizes_so_different_spellings_are_different_values()
    {
        Assert.NotEqual(_protector.Fingerprint("jane@example.com", "email"), _protector.Fingerprint("Jane@Example.com", "email"));
        Assert.NotEqual(_protector.Fingerprint("jane@example.com", "email"), _protector.Fingerprint(" jane@example.com", "email"));
    }

    [Fact]
    public void A_different_value_gives_a_different_fingerprint()
    {
        Assert.NotEqual(_protector.Fingerprint("jane@example.com", "email"), _protector.Fingerprint("john@example.com", "email"));
    }

    [Fact]
    public void A_different_purpose_gives_a_different_fingerprint()
    {
        Assert.NotEqual(_protector.Fingerprint("jane@example.com", "email"), _protector.Fingerprint("jane@example.com", "phone"));
    }

    [Fact]
    public void The_purpose_is_length_prefixed_so_it_cannot_slide_into_the_value()
    {
        Assert.NotEqual(_protector.Fingerprint("bc", "a"), _protector.Fingerprint("c", "ab"));
    }

    [Fact]
    public void A_different_key_gives_a_different_fingerprint()
    {
        var other = new AesGcmFieldProtector(RandomNumberGenerator.GetBytes(32));

        Assert.NotEqual(_protector.Fingerprint("jane@example.com", "email"), other.Fingerprint("jane@example.com", "email"));
    }

    [Fact]
    public void The_fingerprint_is_not_a_plain_hash_of_the_value_or_a_mac_under_the_encryption_key()
    {
        var plain = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes("jane@example.com")));
        var underDataKey = Convert.ToBase64String(HMACSHA256.HashData(Key, Encoding.UTF8.GetBytes("jane@example.com")));

        var fingerprint = _protector.Fingerprint("jane@example.com", "email");

        Assert.NotEqual(plain, fingerprint);
        Assert.NotEqual(underDataKey, fingerprint);
    }

    [Fact]
    public void A_blank_purpose_or_a_missing_value_is_refused()
    {
        Assert.Throws<ArgumentException>(() => _protector.Fingerprint("jane@example.com", " "));
        Assert.Throws<ArgumentNullException>(() => _protector.Fingerprint(null!, "email"));
    }
}
