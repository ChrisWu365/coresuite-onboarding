// Reads the test mailbox of the E2E stack (scripts/e2e-mailbox.mjs), which stands in for Resend: what the application sent
// through its real sender. Every test sends to addresses of its own (example.com), so tests never read each other's emails.
export type Email = {
  id: string
  to: string[]
  from: string
  replyTo: string[]
  subject: string
  text: string
  attachments: { filename: string; size: number }[]
}

// The outbox looks for work every 5 seconds. Shorter than a test's 30 seconds; a test that does much before it waits
// calls test.slow(), so that a failure shows the message below and not Playwright's own limit.
const WAIT_MS = 20_000

type WaitOptions = {
  after?: number
  /** Shorter only in mailbox.spec.ts. */
  within?: number
}

/** Everything sent to one address so far, oldest first. */
export async function emailsTo(address: string): Promise<Email[]> {
  const mailbox = process.env.E2E_MAILBOX_URL
  if (!mailbox) throw new Error('Set E2E_MAILBOX_URL to the test mailbox of the stack under test (scripts/e2e.mjs does).')
  const response = await fetch(`${mailbox}/messages?to=${encodeURIComponent(address)}`, { signal: AbortSignal.timeout(5_000) })
  if (!response.ok) throw new Error(`The test mailbox answered ${response.status}.`)
  return (await response.json()) as Email[]
}

/**
 * Waits for an email to `address` with this subject and returns the newest one: an earlier link may be dead. For an address that
 * several tests share (the admin's), or a second email with the same subject to one address, `after` is the number of emails it
 * had before the step under test.
 */
export async function waitForEmail(address: string, subject: string | RegExp, { after = 0, within = WAIT_MS }: WaitOptions = {}): Promise<Email> {
  const matches = (email: Email) => (typeof subject === 'string' ? email.subject === subject : subject.test(email.subject))
  const deadline = Date.now() + within
  for (;;) {
    const arrived = (await emailsTo(address)).slice(after)
    const found = arrived.findLast((email) => matches(email))
    if (found) return found
    if (Date.now() > deadline) {
      const subjects = arrived.map((email) => `"${email.subject}"`).join(', ') || 'nothing'
      throw new Error(`No email "${subject}" to ${address} within ${within / 1000} seconds. It got: ${subjects}.`)
    }
    await new Promise((resolve) => setTimeout(resolve, 250))
  }
}

/** The path and query of the one link in an email. */
export function linkIn(email: Email): string {
  const [link, ...others] = email.text.match(/https:\/\/\S+/g) ?? []
  if (!link || others.length > 0) throw new Error(`The email "${email.subject}" must hold exactly one link.`)
  const { pathname, search } = new URL(link)
  return pathname + search
}
