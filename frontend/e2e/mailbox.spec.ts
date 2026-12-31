import { expect, test } from '@playwright/test'
import { linkIn, waitForEmail, type Email } from './support/mailbox'

// Needs no browser or stack: it guards the helper that the specs read their emails with.
const realFetch = globalThis.fetch
const realUrl = process.env.E2E_MAILBOX_URL

test.afterEach(() => {
  globalThis.fetch = realFetch
  if (realUrl === undefined) delete process.env.E2E_MAILBOX_URL
  else process.env.E2E_MAILBOX_URL = realUrl
})

const email = (id: string, subject: string, text = ''): Email => ({ id, to: ['a@example.com'], from: '', replyTo: [], subject, text, attachments: [] })

function mailboxWith(...emails: Email[]) {
  process.env.E2E_MAILBOX_URL = 'https://mailbox.example.com'
  globalThis.fetch = () => Promise.resolve(Response.json(emails))
}

test('AC-64.3 the newest matching email is returned, and only one that came after the given number', async () => {
  mailboxWith(email('1', 'Your link'), email('2', 'Your link'), email('3', 'Something else'))
  expect((await waitForEmail('a@example.com', 'Your link')).id).toBe('2')
  expect((await waitForEmail('a@example.com', /^Your/, { after: 1 })).id).toBe('2')
  await expect(waitForEmail('a@example.com', 'Your link', { after: 2, within: 50 })).rejects.toThrow('It got: "Something else".')
})

test('AC-64.3 the wait ends with the address, the subject looked for and what did arrive', async () => {
  mailboxWith()
  await expect(waitForEmail('a@example.com', 'Your link', { within: 50 })).rejects.toThrow(
    'No email "Your link" to a@example.com within 0.05 seconds. It got: nothing.',
  )
  delete process.env.E2E_MAILBOX_URL
  await expect(waitForEmail('a@example.com', 'Your link')).rejects.toThrow('Set E2E_MAILBOX_URL')
})

test('AC-64.3 an email gives its one link as path and query, and none or two are an error', () => {
  expect(linkIn(email('1', 'One', 'Open\nhttps://localhost/account/invitation?token=abc\nBye'))).toBe('/account/invitation?token=abc')
  expect(() => linkIn(email('2', 'None', 'Hello'))).toThrow('must hold exactly one link')
  expect(() => linkIn(email('3', 'Two', 'https://localhost/a https://localhost/b'))).toThrow('must hold exactly one link')
})
