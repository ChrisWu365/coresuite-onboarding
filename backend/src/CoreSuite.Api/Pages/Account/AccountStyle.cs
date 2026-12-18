namespace CoreSuite.Api.Pages.Account;

/// <summary>
/// The one stylesheet of the account pages, in the design tokens of <c>docs/design/README.md</c> (Tokens): the layout puts it in
/// the page, and so does the hand-written "too many attempts" page, which no Razor page renders. Inline, because Caddy routes only
/// <c>/account/*</c> to the API and the pages are tiny.
/// </summary>
public static class AccountStyle
{
    public const string Css = """
        *, *::before, *::after { box-sizing: border-box; }
        body { margin: 0; min-height: 100vh; background: #F6F5F2; color: #1C2433; font: 14px/20px Inter, system-ui, sans-serif; }
        .page { min-height: 100vh; display: flex; flex-direction: column; align-items: center; gap: 24px; padding: 48px 16px 40px; }
        .brand { display: flex; align-items: center; gap: 10px; font-weight: 600; font-size: 15px; }
        .mark { width: 28px; height: 28px; border-radius: 7px; background: #4338CA; color: #FFFFFF; display: flex; align-items: center; justify-content: center; font-weight: 700; font-size: 13px; }
        main { width: 100%; max-width: 400px; display: flex; flex-direction: column; gap: 16px; }
        main.wide { max-width: 560px; }
        .card { display: flex; flex-direction: column; gap: 16px; padding: 24px; background: #FFFFFF; border: 1px solid #E6E4DF; border-radius: 10px; }
        h1 { margin: 0; font-size: 22px; line-height: 28px; font-weight: 600; letter-spacing: -0.01em; }
        h2 { margin: 0; font-size: 15px; line-height: 22px; font-weight: 600; }
        p { margin: 0; color: #4A5361; }
        p.small { font-size: 13px; }
        a { color: #4338CA; font-weight: 500; }
        a:hover { color: #3730A3; }
        .form { display: flex; flex-direction: column; gap: 16px; }
        .field { display: flex; flex-direction: column; gap: 6px; }
        .field label { font-size: 13px; font-weight: 500; }
        input[type=text], input[type=email], input[type=password], input[type=search] { height: 40px; padding: 0 10px; border: 1px solid #D4D1CA; border-radius: 6px; background: #FFFFFF; font: inherit; color: #1C2433; }
        input[aria-invalid=true], .input-validation-error { border-color: #B91C1C; }
        :focus-visible { outline: 2px solid #4338CA; outline-offset: 2px; }
        .hint { font-size: 12px; color: #5E6673; }
        .field-validation-error, .error { font-size: 12px; font-weight: 500; color: #B91C1C; }
        .validation-summary-errors { margin: 0; padding: 10px 12px; border: 1px solid #FECACA; border-radius: 6px; background: #FEF2F2; color: #B91C1C; font-size: 13px; font-weight: 500; }
        .validation-summary-errors ul { margin: 0; padding: 0; list-style: none; }
        .validation-summary-valid { display: none; }
        .btn { display: flex; align-items: center; justify-content: center; height: 36px; padding: 0 14px; border: 1px solid #4338CA; border-radius: 6px; background: #4338CA; color: #FFFFFF; font: inherit; font-weight: 500; text-decoration: none; cursor: pointer; }
        .btn:hover { background: #3730A3; color: #FFFFFF; }
        .btn.secondary { border-color: #D4D1CA; background: #FFFFFF; color: #1C2433; }
        .btn.secondary:hover { background: #FAFAF8; color: #1C2433; }
        .actions { display: flex; flex-wrap: wrap; gap: 8px; }
        .actions .btn { display: inline-flex; }
        .center { text-align: center; }
        .right { text-align: right; }
        .alert { padding: 12px 14px; border: 1px solid; border-radius: 6px; font-size: 13px; }
        .alert strong { display: block; font-size: 14px; }
        .alert.ok { border-color: #BBF7D0; background: #F0FDF4; color: #15803D; }
        .alert.bad { border-color: #FECACA; background: #FEF2F2; color: #B91C1C; }
        .alert.warn { border-color: #FDE68A; background: #FFFBEB; color: #B45309; }
        .step { display: flex; gap: 10px; font-weight: 600; }
        .step span { flex: none; width: 22px; height: 22px; border-radius: 999px; background: #EEF2FF; color: #4338CA; font-size: 12px; display: flex; align-items: center; justify-content: center; }
        .qr { align-self: center; padding: 12px; border: 1px solid #E6E4DF; border-radius: 6px; background: #FFFFFF; line-height: 0; }
        .key { margin-top: 6px; padding: 8px 10px; border: 1px solid #E6E4DF; border-radius: 6px; background: #FAFAF8; font: 14px ui-monospace, Consolas, monospace; letter-spacing: 0.04em; overflow-wrap: anywhere; color: #1C2433; }
        .code-field { font: 18px ui-monospace, Consolas, monospace; letter-spacing: 0.3em; }
        .codes { margin: 0; padding: 12px 16px; list-style: none; display: grid; grid-template-columns: 1fr 1fr; gap: 8px 16px; border: 1px solid #E6E4DF; border-radius: 6px; background: #FAFAF8; font: 15px ui-monospace, Consolas, monospace; color: #1C2433; }
        .check { display: flex; gap: 10px; cursor: pointer; }
        .check input { width: 18px; height: 18px; margin: 1px 0 0; accent-color: #4338CA; }
        .btn[aria-disabled=true] { opacity: 0.5; cursor: not-allowed; pointer-events: none; }
        .badge { padding: 2px 8px; border: 1px solid #BBF7D0; border-radius: 999px; background: #F0FDF4; color: #15803D; font-size: 12px; font-weight: 600; }
        .head { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
        .row { display: flex; gap: 12px; padding: 8px 0; border-top: 1px solid #F1F0EC; }
        .row dt { flex: 0 0 140px; color: #5E6673; }
        .row dd { margin: 0; font-weight: 500; }
        .linkish { padding: 0; border: none; background: transparent; font: inherit; font-weight: 500; color: #4338CA; cursor: pointer; text-decoration: underline; }
        """;

    /// <summary>What a person sees when a rate limit refuses a request (AC-32.10, AC-32.11). The text is the prototype's.</summary>
    public const string TooManyAttemptsPage = $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
        <meta charset="utf-8" />
        <meta name="viewport" content="width=device-width, initial-scale=1" />
        <meta name="referrer" content="no-referrer" />
        <title>Too many attempts - CoreSuite</title>
        <style>{{Css}}</style>
        </head>
        <body>
        <div class="page">
        <div class="brand"><span class="mark" aria-hidden="true">C</span><span>CoreSuite</span></div>
        <main>
        <section class="card">
        <h1>Too many attempts</h1>
        <div role="alert"><p>Too many attempts. Wait a minute and try again.</p></div>
        <p class="center"><a href="/account/login">Back to sign in</a></p>
        </section>
        </main>
        </div>
        </body>
        </html>
        """;
}
