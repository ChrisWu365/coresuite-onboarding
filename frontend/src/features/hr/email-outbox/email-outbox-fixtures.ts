import type { EmailOutboxItem, EmailOutboxPage } from './email-outbox-api'

export function outboxItemOf(over: Partial<EmailOutboxItem> = {}): EmailOutboxItem {
  return {
    id: 'o-1',
    kind: 'HsLink',
    employeeId: 'e-1',
    candidateId: null,
    recipientName: 'Aroha Ngata',
    status: 'Sent',
    attempts: 0,
    lastError: null,
    // 2026-12-05 23:30 UTC is 6 Dec 12:30 pm in Auckland (NZDT, UTC+13).
    createdAt: '2026-12-05T23:30:00Z',
    nextAttemptAt: '2026-12-05T23:30:00Z',
    sentAt: '2026-12-05T23:31:00Z',
    ...over,
  }
}

export function outboxPageOf(items: EmailOutboxItem[], over: Partial<EmailOutboxPage> = {}): EmailOutboxPage {
  return { items, totalCount: items.length, page: 1, pageSize: 50, ...over }
}
