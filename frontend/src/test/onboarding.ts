import type { components } from '@/api/schema'

type OnboardingDetails = components['schemas']['OnboardingDetails']

/** What a candidate who has not saved any wizard step has (also every pre-Slice-10 candidate). */
export const emptyOnboarding: OnboardingDetails = {
  legalFirstName: null,
  legalMiddleName: null,
  legalLastName: null,
  workRightsStatus: null,
  visaExpiryDate: null,
  visaExpired: false,
  irdNumber: null,
  taxCode: null,
  kiwiSaverStatus: null,
  kiwiSaverRate: null,
  bankAccount: null,
  health: null,
}

const answer = (yes: boolean, needsFollowUp = false, details: string | null = null) => ({ yes, details, needsFollowUp })

/** Every step saved; the health answers are the unremarkable ones (nothing to follow up). */
export const completeOnboarding: OnboardingDetails = {
  legalFirstName: 'Augusta',
  legalMiddleName: 'Ada',
  legalLastName: 'Lovelace',
  workRightsStatus: 'WorkVisa',
  visaExpiryDate: '2027-06-30',
  visaExpired: false,
  irdNumber: '049091850',
  taxCode: 'M SL',
  kiwiSaverStatus: 'Enrolled',
  kiwiSaverRate: 3.5,
  bankAccount: '12-3456-7890123-000',
  health: {
    communicableIllness: answer(false),
    skinCondition: answer(false),
    allergies: answer(true, true, 'Peanuts'),
    chillerFitness: answer(true),
    manualLifting: answer(false, true, 'Bad back'),
  },
}

type AdminOnboarding = components['schemas']['CandidateOnboardingDetail']

/** What the administrator's candidate detail holds before any Show (slice 41): masked text and flags only. */
export const emptyAdminOnboarding: AdminOnboarding = {
  legalFirstName: null,
  legalMiddleName: null,
  legalLastName: null,
  workRightsStatus: null,
  visaExpiryMasked: null,
  visaExpired: null,
  irdNumberMasked: null,
  taxCodeProvided: null,
  kiwiSaverProvided: null,
  bankAccountMasked: null,
  healthProvided: null,
  healthFollowUpCount: null,
}

/** Every step saved, as the server masks it: the same person as `completeOnboarding`, with two health answers to follow up. */
export const completeAdminOnboarding: AdminOnboarding = {
  legalFirstName: 'Augusta',
  legalMiddleName: 'Ada',
  legalLastName: 'Lovelace',
  workRightsStatus: 'WorkVisa',
  visaExpiryMasked: '•• ••• 2027',
  visaExpired: false,
  irdNumberMasked: '••• ••• 850',
  taxCodeProvided: true,
  kiwiSaverProvided: true,
  bankAccountMasked: '••-••••-•••••••-•00',
  healthProvided: true,
  healthFollowUpCount: 2,
}
