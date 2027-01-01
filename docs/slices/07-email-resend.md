# Slice 07: Email Delivery through Resend

## Goal
Replace the SMTP implementation behind `IEmailSender` with the Resend .NET SDK, so outgoing mail is sent over Resend's HTTPS API (PRD §4).

## Scope
- `ResendEmailSender : IEmailSender` (SharedKernel) replaces `SmtpEmailSender`; MailKit is removed.
- Configuration: `RESEND_API_KEY` and `EMAIL_FROM` (`Resend:ApiKey`, `Resend:From`) replace `SMTP_*` in `.env.example`, `docker-compose.yml`, `scripts/e2e.mjs`.
- Callers `CandidateLinkService` and `SendContract` and their failure handling stay unchanged (single sends; a contract carries a PDF, which Resend's batch endpoint does not accept).
- Batch sending (human, 2026-12-06): the outbox processor sends due H&S link emails through Resend's batch endpoint (up to 100 emails per request, permissive validation so each email succeeds or fails on its own), to cut network round trips and stay inside Resend's request rate limit when H&S documents are assigned to the whole workforce.

## Out of scope
- In-app delivery tracking (Resend webhooks for delivered / bounced / complained); delivery status is read in the Resend dashboard.
- HTML email templates (bodies stay plain text).
- Resend idempotency keys (a send that times out after Resend accepted it may be retried by the outbox, as with SMTP today).

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-06). Tests reference these IDs (`docs/rules/03-verification.md` §6).

- **AC-07.1** Given `Resend:ApiKey` and `Resend:From` are set, When the application sends an email, Then it is sent through the Resend API with `From` = `Resend:From`, the recipient, the subject and the plain-text body, plus the attachment (file name, bytes, content type) when one is given (contract PDF).
- **AC-07.2** Given `Resend:ApiKey` is empty, When the application sends an email, Then the sender throws "email is not configured" without any network call, and callers behave as today: the candidate link can still be copied, sending a contract returns `502` and the contract stays `ReadyToSend`, an outbox job records a failed attempt.
- **AC-07.3** Given `Resend:ApiKey` is set but `Resend:From` is empty or not a valid email address, When the application starts, Then startup fails with a configuration error naming `Resend:From` (the key is never printed).
- **AC-07.4** Given Resend answers with an error (for example `422` unverified sender domain, `429`, `5xx`) or does not answer within 10 seconds, When sending, Then the sender throws and the caller treats it as a failed send (contract `502` with rollback, outbox back-off); the error is logged in full with every email address taken out, never the API key or the recipient (changed after the human's bug list, 2027-01-01; wording decided by the agent).
- **AC-07.5** The API key never appears in logs or in the settings' `ToString()`.
- **AC-07.6** No SMTP package, code or configuration remains; the E2E stack never sends mail (`scripts/e2e.mjs` forces `RESEND_API_KEY` empty). Since slice 64 it sends to a stand-in inside the stack, still never to a real address.
- **AC-07.7** Given N due H&S link jobs, When the outbox processor runs, Then it claims up to 100 of them and sends them in one Resend batch request, each email to its own employee with its own fresh link; N > 100 takes ceil(N / 100) requests.
- **AC-07.8** Given a batch in which Resend rejects some emails (per-email errors), Then the accepted jobs become `Sent` and their new links are stored, while each rejected job records a failed attempt (back-off as today) and that employee's previous link keeps working.
- **AC-07.9** Given the whole batch request fails (timeout, `429`, `5xx`, email not configured), Then every job in it records a failed attempt with back-off, no new link is stored, and every employee's previous link keeps working. A job whose employee is no longer eligible, or whose link email was cancelled, is handled exactly as today and is not sent.
