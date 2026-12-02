using System.Security.Cryptography;
using System.Text;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>A protected value only decrypts in the place it was encrypted for.</summary>
public class FieldProtectorContextTests
{
    private const string EmailOfRow1 = "hr.candidates.email|0198c1d2-0000-7000-8000-000000000001";

    private readonly AesGcmFieldProtector _protector = new(RandomNumberGenerator.GetBytes(32));

    [Theory]
    [InlineData("hr.candidates.email|0198c1d2-0000-7000-8000-000000000002")] // another row
    [InlineData("hr.candidates.phone|0198c1d2-0000-7000-8000-000000000001")] // another column
    [InlineData("hr.employees.email|0198c1d2-0000-7000-8000-000000000001")] // another table
    [InlineData("hr.candidates.email|0198c1d2-0000-7000-8000-00000000000")] // a prefix of the context
    [InlineData("HR.CANDIDATES.EMAIL|0198C1D2-0000-7000-8000-000000000001")] // another casing
    [InlineData("file|2026/12/0123456789abcdef0123456789abcdef")] // a file
    public void A_value_moved_to_another_context_is_rejected(string otherContext)
    {
        var ciphertext = _protector.Protect("jane@example.com", EmailOfRow1);

        Assert.ThrowsAny<CryptographicException>(() => _protector.Unprotect(ciphertext, otherContext));
        Assert.Equal("jane@example.com", _protector.Unprotect(ciphertext, EmailOfRow1));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_context_is_required_to_protect_and_to_unprotect(string? context)
    {
        var ciphertext = _protector.Protect("jane@example.com", EmailOfRow1);

        Assert.ThrowsAny<ArgumentException>(() => _protector.Protect("jane@example.com", context!));
        Assert.ThrowsAny<ArgumentException>(() => _protector.Unprotect(ciphertext, context!));
        Assert.ThrowsAny<ArgumentException>(() => _protector.ProtectBytes([1, 2, 3], context!));
        Assert.ThrowsAny<ArgumentException>(() => _protector.UnprotectBytes(Convert.FromBase64String(ciphertext), context!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(100_000)]
    public void Bytes_round_trip_as_nonce_ciphertext_and_tag(int length)
    {
        var content = RandomNumberGenerator.GetBytes(length);
        const string context = "file|2026/12/0123456789abcdef0123456789abcdef";

        var protectedBytes = _protector.ProtectBytes(content, context);

        Assert.Equal(12 + length + 16, protectedBytes.Length);
        Assert.Equal(content, _protector.UnprotectBytes(protectedBytes, context));
        Assert.NotEqual(protectedBytes, _protector.ProtectBytes(content, context));
    }

    [Fact]
    public void Protected_bytes_do_not_contain_the_content()
    {
        var content = Encoding.ASCII.GetBytes("%PDF-1.7 CONFIDENTIAL-PASSPORT-NUMBER-LK123456");

        var protectedBytes = _protector.ProtectBytes(content, "file|2026/12/a");

        var text = Encoding.Latin1.GetString(protectedBytes);
        Assert.DoesNotContain("%PDF-", text);
        Assert.DoesNotContain("CONFIDENTIAL", text);
    }

    [Fact]
    public void Bytes_moved_to_another_context_or_altered_or_truncated_are_rejected()
    {
        var protectedBytes = _protector.ProtectBytes(RandomNumberGenerator.GetBytes(64), "file|2026/12/a");
        var altered = (byte[])protectedBytes.Clone();
        altered[^1] ^= 0x01;

        Assert.ThrowsAny<CryptographicException>(() => _protector.UnprotectBytes(protectedBytes, "file|2026/12/b"));
        Assert.ThrowsAny<CryptographicException>(() => _protector.UnprotectBytes(altered, "file|2026/12/a"));
        Assert.ThrowsAny<CryptographicException>(() => _protector.UnprotectBytes(protectedBytes.AsSpan(0, 27), "file|2026/12/a"));
        Assert.ThrowsAny<CryptographicException>(() => _protector.UnprotectBytes([], "file|2026/12/a"));
    }

    [Fact]
    public void The_text_form_is_the_base64_of_the_byte_form()
    {
        var ciphertext = _protector.Protect("jane@example.com", EmailOfRow1);

        var plain = _protector.UnprotectBytes(Convert.FromBase64String(ciphertext), EmailOfRow1);

        Assert.Equal("jane@example.com", Encoding.UTF8.GetString(plain));
    }
}
