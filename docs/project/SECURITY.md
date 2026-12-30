# Security and privacy

This document describes the controls that exist in the code and the known gaps.

**What this project is not:**
- It has not been penetration-tested.
- It has not been independently security-reviewed or certified.
- It has not been assessed against the Privacy Act 2020 by a lawyer.

To report a vulnerability, open a GitHub issue without exploit details and ask for a private contact.

## Authentication and access

**Admin users** sign in through an OAuth 2.0 / OpenID Connect flow served by the API itself (`backend/src/CoreSuite.Api/Auth/`):
- **Server:** ASP.NET Core Identity stores the users. OpenIddict issues tokens using authorization code with PKCE, and the SPA uses `oidc-client-ts`.
- **Tokens:** access tokens are encrypted and last 15 minutes. Refresh tokens last 14 days. On each refresh the user is reloaded from the database, so a lockout or role change takes effect.
- **Sign-in page:** the sign-in cookie exists only to complete the authorize step. The admin API policy accepts only the bearer token, so the cookie can't authorise an API call.
- **Lockout:** five failed sign-ins lock the account for five minutes. Sign-in errors are generic, and redirects go to local URLs only.
- **Sign-out:** sign-out revokes the user's tokens, but only with a valid `id_token_hint`, which stops other sites from signing a user out.
- **Roles:** there is one role, `Admin`. Every admin controller inherits one authorisation policy. The first admin account comes from `ADMIN_EMAIL` / `ADMIN_PASSWORD` at startup; an existing account is never reset.

**Candidates and employees** have no account. They use a link containing a random token:
- **Tokens:** 32 random bytes (256 bits). Only their SHA-256 hash is stored.
- **Expiry and replacement:** links expire after 7 days. Issuing a new link replaces the stored hash, so the old link stops working.
- **Access depends on the workflow state:** for example, the portal stops accepting edits once the candidate has submitted, and a signed agreement can't be signed again.
- **Public endpoints:** they share a base class that sets anonymous access, `Cache-Control: no-store` and a per-IP rate limit.

## Data protection

- **Fields encrypted at rest** with AES-256-GCM (`SharedKernel/AesGcmFieldProtector.cs`, applied by an EF interceptor):
  - email, date of birth, phone, address, emergency contact;
  - legal names (candidate), IRD number, tax code, KiwiSaver, bank account;
  - work rights and visa expiry, health declarations, offboarding notes;
  - what HR types when it asks a candidate for changes or closes one, and the personal texts of the history (`AuditReasons`), pay amounts included. Fixed history texts (ids, step and site names, dates) stay readable.
  - Not encrypted: display name, job title, the pay rate itself, dates and statuses.
- **Context binding:** each ciphertext is bound to its table, column and row id as associated data, so a value copied to another row or column fails to decrypt.
- **Blind index:** duplicate email checks use an HMAC-SHA256 blind index with a derived key, not the plain address.
- **Files:** uploaded files are encrypted with the same key and stored outside any web root. Storage keys are random (`yyyy/MM/{guid}`) and never contain the uploaded file name, and the resolved path is checked to stay inside the storage root.
- **Key handling:**
  - The key comes from `DATA_ENCRYPTION_KEY`. The API refuses to start if it is missing or malformed.
  - It also refuses outside Development when the configured key is the development key committed in `appsettings.Development.json`.
  - There is no key rotation. Losing the key loses the data.

## File uploads

- **Size:** at most 10 MB.
- **File names:** no control characters, at most 255 characters.
- **Type checks:** the file's signature must match its declared type. PDF only for most uploads; PDF, JPEG or PNG for proof of right to work.
- **Word templates:**
  - Rejected if they contain macros or external relationships (hyperlinks are allowed).
  - Rejected with more than 1,000 zip entries, or more than 50 MB unpacked.
  - Their XML is parsed with DTD processing disabled.
- **Who can download:** admins through one endpoint. Candidates and employees can download only their own files, through their token, and only in a workflow state that allows it.

## Electronic signature evidence

The candidate's agreement signature stores:
- the time in UTC and NZ time;
- the IP address and user agent;
- explicit consent;
- the method (drawn or typed), plus the typed name, which must match the legal name;
- SHA-256 hashes of the unsigned and the sealed PDF.

The sealed PDF has a footer on every page and a certificate page. The design follows the electronic-signature requirements of the Contract and Commercial Law Act 2017 Part 4, as summarised in [`docs/NZ_ONBOARDING_COMPLIANCE_SPEC.md`](../NZ_ONBOARDING_COMPLIANCE_SPEC.md). No legal review has confirmed that it meets them.

## Network and abuse controls

- **TLS:** Caddy terminates TLS; certificates come from Let's Encrypt for a public domain, or from Caddy's internal CA for `localhost`.
- **Network exposure:** only Caddy publishes ports. PostgreSQL, Gotenberg, Prometheus and Loki have no published port. Grafana binds to `127.0.0.1`.
- **Rate limits:** per client IP on public endpoints: 30 lookups, 120 writes and 10 uploads a minute. A rejection returns `429` with `Retry-After`.
- **Forwarded headers:** trusted only from the proxy's own container network, so a client cannot spoof its IP to escape the rate limit.

## Logging and privacy

- **What a log entry is designed to contain:** ids, client IP addresses and reasons, not tokens, names, email addresses or document content. This is a design rule ([`docs/rules/01-backend-dotnet.md`](../rules/01-backend-dotnet.md)) and is checked by the test below; it is not a guarantee for every log line that a framework or library may write.
- **Request scopes are off:** ASP.NET Core request scopes are explicitly excluded from exported logs, because the request path contains portal tokens.
- **Privacy test:** an integration test runs a full onboarding journey, including a forced server error. It fails if the candidate's or admin's token, email address or name appears in any log entry, structured value or exception text.

## Secrets

- `.env` is git-ignored. `.env.example` holds placeholders only.
- **Production:** values live in GitHub Environment secrets, and the deploy job writes the server's `.env` from them. Secret values are never printed in logs or passed on command lines.
- **Email:** without `RESEND_API_KEY`, email is off. Links can still be copied by an admin.

## Known gaps

- No HTTP security headers: HSTS, Content-Security-Policy and frame options are not set by the app or by Caddy.
- No admin user management, no password reset or change, and no multi-factor authentication.
- One `Admin` role; no least-privilege staff role.
- No encryption key rotation.
- Dependency updates are manual. CI runs SonarCloud analysis, but no automated dependency-update bot.
