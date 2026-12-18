using QRCoder;

namespace CoreSuite.Api.Auth;

/// <summary>The set-up QR code as an inline SVG, so the key never goes to an image URL, a cache or another site (AC-38.1).</summary>
public static class QrSvg
{
    public static string Render(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        var svg = new SvgQRCode(data).GetGraphic(5, "#1C2433", "#FFFFFF", drawQuietZones: true, SvgQRCode.SizingMode.ViewBoxAttribute);
        return svg.Replace("<svg ", "<svg role=\"img\" aria-label=\"QR code for the authenticator app\" width=\"160\" height=\"160\" ", StringComparison.Ordinal);
    }
}
