import type { EmailOutboxKind } from './email-outbox-api'

/** The readable name of each email kind in the outbox; a new backend kind fails the type-check here. */
const labels: Record<EmailOutboxKind, string> = {
  HsLink: 'H&S link',
  OnboardingComplete: 'Onboarding complete',
}

export const emailKindLabel = (kind: EmailOutboxKind): string => labels[kind]
