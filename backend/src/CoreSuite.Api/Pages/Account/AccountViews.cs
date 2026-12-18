namespace CoreSuite.Api.Pages.Account;

/// <summary>What the key block of the set-up and move pages shows: the QR code (an SVG made here), the key in groups of four and where to type it.</summary>
public sealed record SetupKeyView(string Svg, string GroupedKey, string Where);

/// <summary>Recovery codes as shown once, and where the "continue" link goes after the person says they stored them.</summary>
public sealed record RecoveryCodesView(IReadOnlyList<string> Codes, string ContinueText, string ContinueHref);
