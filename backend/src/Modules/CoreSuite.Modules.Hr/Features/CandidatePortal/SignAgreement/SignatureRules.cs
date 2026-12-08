using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;
using CoreSuite.SharedKernel;
using PdfSharp.Drawing;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;

/// <summary>A request that passed <see cref="SignatureRules"/>: how the candidate signed and with what.</summary>
internal sealed record AcceptedSignature(SignatureMethod Method, byte[]? DrawnPng, string? TypedName);

/// <summary>The validation of AC-14.5: consent, exactly one signature kind, a usable PNG or a typed name equal to the legal name.</summary>
internal static class SignatureRules
{
    public static readonly Error ConsentRequired = new(
        ErrorKind.Validation, "consent_required", "Consent to sign electronically is required.", "consent");

    public static readonly Error SignatureRequired = new(
        ErrorKind.Validation, "signature_required", "Give either a drawn or a typed signature, not neither or both.", "signature");

    public static readonly Error DrawnInvalid = new(
        ErrorKind.Validation, "signature_image_invalid", "The drawn signature is not a valid PNG image.", "drawnSignaturePng");

    public static readonly Error DrawnTooLarge = new(
        ErrorKind.Validation, "signature_image_too_large", "The drawn signature image is larger than 500 KB.", "drawnSignaturePng");

    public static readonly Error DrawnBlank = new(
        ErrorKind.Validation, "signature_image_blank", "The drawn signature is empty. Draw your signature.", "drawnSignaturePng");

    public static readonly Error TypedInvalid = new(
        ErrorKind.Validation, "typed_signature_invalid", $"The typed signature must be your name, at most {ContractSignature.TypedNameMaxLength} characters.", "typedSignature");

    public static readonly Error TypedMismatch = new(
        ErrorKind.Validation, "typed_signature_mismatch", "The typed signature must match your legal full name.", "typedSignature");

    public static readonly Error DeclarationRequired = new(
        ErrorKind.Validation, "declaration_required", "Tick the declaration to sign.", "declarationAccepted");

    public static Result<AcceptedSignature> Validate(SignAgreementRequest request, string legalFullName) =>
        Validate(request.Consent, ConsentRequired, request.DrawnSignaturePng, request.TypedSignature, legalFullName);

    /// <summary>The H&amp;S declaration follows the same signature rules as the agreement (AC-16.8); only the missing tick is named differently.</summary>
    public static Result<AcceptedSignature> Validate(SignInductionRequest request, string legalFullName) =>
        Validate(request.DeclarationAccepted, DeclarationRequired, request.DrawnSignaturePng, request.TypedSignature, legalFullName);

    private static Result<AcceptedSignature> Validate(
        bool ticked, Error notTicked, string? drawnPng, string? typedSignature, string legalFullName)
    {
        if (!ticked)
        {
            return Result.Failure<AcceptedSignature>(notTicked);
        }

        var drawn = !string.IsNullOrWhiteSpace(drawnPng);
        // A typed signature of only spaces counts as given (and is then refused as empty), not as "neither".
        if (drawn == (typedSignature is not null))
        {
            return Result.Failure<AcceptedSignature>(SignatureRequired);
        }

        return drawn ? ValidateDrawn(drawnPng!) : ValidateTyped(typedSignature ?? string.Empty, legalFullName);
    }

    /// <summary>Case and runs of whitespace do not matter: "  jane   DOE " equals "Jane Doe".</summary>
    internal static string Normalize(string name) => string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static Result<AcceptedSignature> ValidateDrawn(string base64)
    {
        var png = SignatureImage.Decode(base64);
        if (png is null)
        {
            return Result.Failure<AcceptedSignature>(DrawnInvalid);
        }

        return SignatureImage.Validate(png) switch
        {
            SignatureImage.Check.Ok => CanBeEmbedded(png) ? Result.Success(new AcceptedSignature(SignatureMethod.Drawn, png, null)) : Result.Failure<AcceptedSignature>(DrawnInvalid),
            SignatureImage.Check.TooLarge => Result.Failure<AcceptedSignature>(DrawnTooLarge),
            SignatureImage.Check.Blank => Result.Failure<AcceptedSignature>(DrawnBlank),
            _ => Result.Failure<AcceptedSignature>(DrawnInvalid),
        };
    }

    /// <summary>
    /// Loads the image the way the sealer will, so a PNG the PDF library cannot embed is a 400 now and not a 500 after the
    /// lock is taken. Any failure of the library means "not usable"; nothing has been written yet.
    /// </summary>
    private static bool CanBeEmbedded(byte[] png)
    {
        try
        {
            using var stream = new MemoryStream(png);
            using var image = XImage.FromStream(stream);
            return image.PixelWidth > 0 && image.PixelHeight > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static Result<AcceptedSignature> ValidateTyped(string typedSignature, string legalFullName)
    {
        var name = Normalize(typedSignature);
        if (name.Length == 0 || name.Length > ContractSignature.TypedNameMaxLength)
        {
            return Result.Failure<AcceptedSignature>(TypedInvalid);
        }

        return string.Equals(name, Normalize(legalFullName), StringComparison.OrdinalIgnoreCase)
            ? Result.Success(new AcceptedSignature(SignatureMethod.Typed, null, name))
            : Result.Failure<AcceptedSignature>(TypedMismatch);
    }
}
