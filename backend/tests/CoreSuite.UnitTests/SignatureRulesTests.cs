using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;
using CoreSuite.TestSupport;

namespace CoreSuite.UnitTests;

[Trait("AC", "AC-14.5")]
public class SignatureRulesTests
{
    private const string Legal = "Jane Mary Doe";

    private static string Base64(byte[] bytes) => Convert.ToBase64String(bytes);

    private static string? FieldOf(SignAgreementRequest request) => SignatureRules.Validate(request, Legal).Error?.Field;

    [Fact]
    public void Consent_is_required()
    {
        var result = SignatureRules.Validate(new SignAgreementRequest(false, null, Legal), Legal);

        Assert.Equal(SignatureRules.ConsentRequired, result.Error);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("  ", null)]
    public void Neither_kind_is_refused(string? drawn, string? typed)
    {
        Assert.Equal(SignatureRules.SignatureRequired, SignatureRules.Validate(new SignAgreementRequest(true, drawn, typed), Legal).Error);
    }

    [Fact]
    public void Both_kinds_are_refused()
    {
        var both = new SignAgreementRequest(true, Base64(PngKit.Png(20, 10, stroke: true)), Legal);

        Assert.Equal(SignatureRules.SignatureRequired, SignatureRules.Validate(both, Legal).Error);
    }

    [Fact]
    public void A_drawn_png_with_a_stroke_is_accepted_with_or_without_a_data_url_prefix()
    {
        var png = Base64(PngKit.Png(60, 30, stroke: true));

        var plain = SignatureRules.Validate(new SignAgreementRequest(true, png, null), Legal);
        var dataUrl = SignatureRules.Validate(new SignAgreementRequest(true, "data:image/png;base64," + png, null), Legal);

        Assert.True(plain.IsSuccess);
        Assert.Equal(SignatureMethod.Drawn, plain.Value.Method);
        Assert.True(dataUrl.IsSuccess);
    }

    [Theory]
    [InlineData("%%% not base64 %%%")]
    [InlineData("aGVsbG8gd29ybGQ=")]
    public void A_drawn_signature_that_is_not_a_png_is_refused(string drawn)
    {
        Assert.Equal(SignatureRules.DrawnInvalid, SignatureRules.Validate(new SignAgreementRequest(true, drawn, null), Legal).Error);
    }

    [Fact]
    public void A_truncated_png_is_refused()
    {
        var png = PngKit.Png(60, 30, stroke: true);

        var result = SignatureRules.Validate(new SignAgreementRequest(true, Base64(png[..40]), null), Legal);

        Assert.Equal(SignatureRules.DrawnInvalid, result.Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData((byte)255)]
    public void A_blank_transparent_or_single_colour_canvas_is_refused(byte? fill)
    {
        var blank = Base64(PngKit.Png(200, 80, stroke: false, fill));

        Assert.Equal(SignatureRules.DrawnBlank, SignatureRules.Validate(new SignAgreementRequest(true, blank, null), Legal).Error);
    }

    [Fact]
    public void A_png_over_500_kb_is_refused()
    {
        var big = PngKit.Png(40, 20, stroke: true).Concat(new byte[SignatureImage.MaxBytes]).ToArray();

        Assert.Equal(SignatureRules.DrawnTooLarge, SignatureRules.Validate(new SignAgreementRequest(true, Base64(big), null), Legal).Error);
    }

    [Theory]
    [InlineData("Jane Mary Doe")]
    [InlineData("  jane   MARY doe ")]
    [InlineData("JANE MARY DOE")]
    public void A_typed_name_equal_to_the_legal_name_ignoring_case_and_spaces_is_accepted(string typed)
    {
        var result = SignatureRules.Validate(new SignAgreementRequest(true, null, typed), Legal);

        Assert.True(result.IsSuccess);
        Assert.Equal(SignatureMethod.Typed, result.Value.Method);
        Assert.Equal("jane MARY doe".ToUpperInvariant(), result.Value.TypedName!.ToUpperInvariant());
    }

    [Theory]
    [InlineData("")]
    [InlineData("    ")]
    public void An_empty_typed_signature_is_refused(string typed)
    {
        Assert.Equal(SignatureRules.TypedInvalid, SignatureRules.Validate(new SignAgreementRequest(true, null, typed), Legal).Error);
    }

    [Fact]
    public void A_typed_signature_over_200_characters_is_refused()
    {
        var typed = new string('a', ContractSignature.TypedNameMaxLength + 1);

        Assert.Equal(SignatureRules.TypedInvalid, SignatureRules.Validate(new SignAgreementRequest(true, null, typed), typed).Error);
    }

    [Theory]
    [InlineData("Jane Doe")]
    [InlineData("Jane Mary Doe Smith")]
    [InlineData("J. M. Doe")]
    public void A_typed_name_that_differs_from_the_legal_name_is_refused(string typed)
    {
        Assert.Equal(SignatureRules.TypedMismatch, SignatureRules.Validate(new SignAgreementRequest(true, null, typed), Legal).Error);
    }

    [Theory]
    [InlineData("too-wide")]
    [InlineData("short-data")]
    [InlineData("interlaced")]
    [InlineData("sixteen-bit")]
    [InlineData("palette")]
    public void A_png_outside_what_a_canvas_produces_is_refused_as_invalid(string kind)
    {
        // Each is well-formed enough to reach the validator's own limits: size, inflated length, interlace, depth, colour type.
        var png = kind switch
        {
            "too-wide" => PngKit.Custom(2001, 1, 8, 6, 0, new byte[1 + (2001 * 4)]),
            "short-data" => PngKit.Custom(10, 10, 8, 6, 0, new byte[5]),
            "interlaced" => PngKit.Custom(10, 10, 8, 6, 1, new byte[10 * ((10 * 4) + 1)]),
            "sixteen-bit" => PngKit.Custom(10, 10, 16, 6, 0, new byte[10 * ((10 * 8) + 1)]),
            "palette" => PngKit.Custom(10, 10, 8, 3, 0, new byte[10 * 11]),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        Assert.Equal(SignatureRules.DrawnInvalid, SignatureRules.Validate(new SignAgreementRequest(true, Base64(png), null), Legal).Error);
    }

    [Fact]
    public void A_png_with_an_unknown_row_filter_is_refused_as_invalid()
    {
        var raw = new byte[10 * ((10 * 4) + 1)];
        raw[0] = 9;
        raw[1] = 200;

        Assert.Equal(SignatureRules.DrawnInvalid, SignatureRules.Validate(new SignAgreementRequest(true, Base64(PngKit.Custom(10, 10, 8, 6, 0, raw)), null), Legal).Error);
    }

    [Fact]
    public void A_missing_client_address_is_recorded_as_unknown_and_a_mapped_ipv4_address_as_plain_ipv4()
    {
        Assert.Equal("unknown", SigningClient.Describe(null));
        Assert.Equal("203.0.113.9", SigningClient.Describe(System.Net.IPAddress.Parse("::ffff:203.0.113.9")));
        Assert.Equal("2001:db8::1", SigningClient.Describe(System.Net.IPAddress.Parse("2001:db8::1")));
    }

    [Fact]
    public void Every_refusal_names_its_field()
    {
        Assert.Equal("consent", FieldOf(new SignAgreementRequest(false, null, Legal)));
        Assert.Equal("signature", FieldOf(new SignAgreementRequest(true, null, null)));
        Assert.Equal("drawnSignaturePng", FieldOf(new SignAgreementRequest(true, "zzz", null)));
        Assert.Equal("typedSignature", FieldOf(new SignAgreementRequest(true, null, "Other Name")));
    }
}
