import { expect } from '@playwright/test'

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

// The outbox looks for work every 5 seconds. Shorter than a test's 30 seconds, so the message below is what a failure shows.
const WAIT_MS = 20_000

/** Everything sent to one address so far, oldest first. */
export async function emailsTo(address: string): Promise<Email[]> {
  const mailbox = process.env.E2E_MAILBOX_URL
  if (!mailbox) throw new Error('Set E2E_MAILBOX_URL to the test mailbox of the stack under test (scripts/e2e.mjs does).')
  const response = await fetch(`${mailbox}/messages?to=${encodeURIComponent(address)}`)
  if (!response.ok) throw new Error(`The test mailbox answered ${response.status}.`)
  return (await response.json()) as Email[]
}

/**
 * Waits for an email to `address` with this subject and returns the newest one: an earlier link may be dead. For an address that
 * several tests share (the admin's), `after` is the number of emails it had before the step under test.
 */
export async function waitForEmail(address: string, subject: string | RegExp, { after = 0 }: { after?: number } = {}): Promise<Email> {
  const matches = (email: Email) => (typeof subject === 'string' ? email.subject === subject : subject.test(email.subject))
  const deadline = Date.now() + WAIT_MS
  for (;;) {
    const arrived = (await emailsTo(address)).slice(after)
    const found = arrived.findLast(matches)
    if (found) return found
    if (Date.now() > deadline) {
      const subjects = arrived.map((email) => `"${email.subject}"`).join(', ') || 'nothing'
      throw new Error(`No email "${subject}" to ${address} within ${WAIT_MS / 1000} seconds. It got: ${subjects}.`)
    }
    await new Promise((resolve) => setTimeout(resolve, 250))
  }
}

/** The path and query of the one link in an email. */
export function linkIn(email: Email): string {
  const links = email.text.match(/https:\/\/\S+/g) ?? []
  expect(links, `links in the email "${email.subject}"`).toHaveLength(1)
  const { pathname, search } = new URL(links[0])
  return pathname + search
}
