import { describe, expect, it } from 'vitest'
import { needsFollowUp } from './health'
import { nzToday } from '@/features/hr/shared/nz-today'
import { shiftYears } from '@/features/hr/shared/visa-date'
import { healthSchema, identitySchema, rightToWorkSchema, taxAndBankSchema } from './step-schemas'
import { kiwiSaverRates, taxCodes } from './tax-codes'

const messages = (result: { success: boolean; error?: { issues: { path: PropertyKey[]; message: string }[] } }) =>
  Object.fromEntries((result.error?.issues ?? []).map((issue) => [issue.path.join('.'), issue.message]))

const identity = {
  legalFirstName: 'Augusta',
  legalMiddleName: '',
  legalLastName: 'Lovelace',
  dateOfBirth: '1990-04-02',
  address: '1 Queen Street',
  phone: '021 555 0100',
  emergencyContactName: 'Charles Babbage',
  emergencyContactRelationship: 'Friend',
  emergencyContactPhone: '021 555 0199',
}

describe('identity step', () => {
  it('AC-10.8 accepts a full identity with no middle name', () => {
    expect(identitySchema.safeParse(identity).success).toBe(true)
  })

  it('AC-10.8 requires every field except the middle name and limits the lengths', () => {
    const blank = messages(identitySchema.safeParse(Object.fromEntries(Object.keys(identity).map((key) => [key, '']))))
    expect(Object.keys(blank).sort()).toEqual(Object.keys(identity).filter((key) => key !== 'legalMiddleName').sort())
    const long = messages(identitySchema.safeParse({ ...identity, legalFirstName: 'x'.repeat(101), legalMiddleName: 'y'.repeat(101), address: 'z'.repeat(501) }))
    expect(long.legalFirstName).toBe('Legal first name must be 100 characters or fewer.')
    expect(long.legalMiddleName).toBe('Middle name must be 100 characters or fewer.')
    expect(long.address).toBe('Address must be 500 characters or fewer.')
  })

  it('AC-10.8 rejects a date of birth in the future', () => {
    expect(messages(identitySchema.safeParse({ ...identity, dateOfBirth: '2999-01-01' })).dateOfBirth).toBe('Date of birth must be in the past.')
  })
})

describe('right to work step', () => {
  it.each(['NzCitizen', 'AuCitizen', 'NzResident'])('AC-10.9 needs no expiry date for %s', (status) => {
    expect(rightToWorkSchema.safeParse({ status, visaExpiryDate: '' }).success).toBe(true)
  })

  it.each(['WorkVisa', 'StudentVisa'])('AC-10.9 requires a valid expiry date of today or later for %s', (status) => {
    expect(messages(rightToWorkSchema.safeParse({ status, visaExpiryDate: '' })).visaExpiryDate).toBe('Visa expiry date is required.')
    expect(messages(rightToWorkSchema.safeParse({ status, visaExpiryDate: '2026-02-30' })).visaExpiryDate).toBe('Enter a valid date.')
    expect(messages(rightToWorkSchema.safeParse({ status, visaExpiryDate: '2020-01-01' })).visaExpiryDate).toBe('Visa expiry date must be today or later.')
    expect(rightToWorkSchema.safeParse({ status, visaExpiryDate: nzToday() }).success).toBe(true)
    expect(rightToWorkSchema.safeParse({ status, visaExpiryDate: shiftYears(nzToday(), 10) }).success).toBe(true)
    expect(messages(rightToWorkSchema.safeParse({ status, visaExpiryDate: '2999-01-01' })).visaExpiryDate).toBe(
      'Check the year: the date must be within 10 years of today.',
    ) // AC-56.4
  })

  it('AC-10.9 requires a status', () => {
    expect(messages(rightToWorkSchema.safeParse({ status: '', visaExpiryDate: '' })).status).toBe('Choose your right to work status.')
  })

  it('AC-10.9 takes today from the New Zealand calendar, not the browser zone', () => {
    // 2026-12-07 23:30 UTC is already 8 December in Auckland (UTC+13).
    expect(nzToday(new Date('2026-12-07T23:30:00Z'))).toBe('2026-12-08')
  })
})

const tax = { irdNumber: '49-091-850', taxCode: 'M', kiwiSaverStatus: 'OptOut', kiwiSaverRate: '', bankAccount: '12-3456-7890123-00' }

describe('tax and bank step', () => {
  it('AC-10.11 accepts a valid IRD number and rejects an invalid one with the server message', () => {
    expect(taxAndBankSchema.safeParse(tax).success).toBe(true)
    expect(messages(taxAndBankSchema.safeParse({ ...tax, irdNumber: '49091851' })).irdNumber).toBe('This is not a valid IRD number.')
    expect(messages(taxAndBankSchema.safeParse({ ...tax, irdNumber: '' })).irdNumber).toBe('IRD number is required.')
  })

  it('AC-10.12 offers exactly the IR330 codes and rejects anything else', () => {
    expect(taxCodes).toHaveLength(19)
    for (const code of taxCodes) expect(taxAndBankSchema.safeParse({ ...tax, taxCode: code }).success).toBe(true)
    expect(messages(taxAndBankSchema.safeParse({ ...tax, taxCode: 'XX' })).taxCode).toBe('Choose a tax code from the list.')
  })

  it('AC-10.13 offers 3.5 % among the rates and requires a rate only when enrolled', () => {
    expect(kiwiSaverRates).toEqual(['3', '3.5', '4', '6', '8', '10'])
    const enrolled = { ...tax, kiwiSaverStatus: 'Enrolled' }
    expect(messages(taxAndBankSchema.safeParse(enrolled)).kiwiSaverRate).toBe('Choose a contribution rate: 3, 3.5, 4, 6, 8 or 10 %.')
    expect(messages(taxAndBankSchema.safeParse({ ...enrolled, kiwiSaverRate: '5' })).kiwiSaverRate).toBeDefined()
    expect(taxAndBankSchema.safeParse({ ...enrolled, kiwiSaverRate: '3.5' }).success).toBe(true)
    expect(messages(taxAndBankSchema.safeParse({ ...tax, kiwiSaverStatus: '' })).kiwiSaverStatus).toBe('Choose your KiwiSaver status.')
  })

  it('AC-10.14 rejects a malformed bank account with the server message', () => {
    expect(messages(taxAndBankSchema.safeParse({ ...tax, bankAccount: '12-3456' })).bankAccount).toBe('Enter the account as 12-3456-7890123-00.')
    expect(messages(taxAndBankSchema.safeParse({ ...tax, bankAccount: '' })).bankAccount).toBe('Bank account is required.')
  })
})

const answered = { answer: 'no', details: '' }
const health = {
  communicableIllness: answered,
  skinCondition: answered,
  allergies: answered,
  chillerFitness: { answer: 'yes', details: '' },
  manualLifting: { answer: 'yes', details: '' },
}

describe('health step', () => {
  it.each([
    ['communicableIllness', true],
    ['skinCondition', true],
    ['allergies', true],
    ['chillerFitness', false],
    ['manualLifting', false],
  ] as const)('AC-10.15 %s needs a follow-up when answered %s', (question, yes) => {
    expect(needsFollowUp(question, yes)).toBe(true)
    expect(needsFollowUp(question, !yes)).toBe(false)
  })

  it('AC-10.15 accepts answers that need no details', () => {
    expect(healthSchema.safeParse(health).success).toBe(true)
  })

  it('AC-10.15 requires an answer for each question', () => {
    const result = messages(healthSchema.safeParse({ ...health, allergies: { answer: '', details: '' } }))
    expect(result['allergies.answer']).toBe('Answer yes or no.')
  })

  it('AC-10.15 requires details on the answers that need a follow-up, and only those', () => {
    const result = messages(
      healthSchema.safeParse({ ...health, allergies: { answer: 'yes', details: ' ' }, manualLifting: { answer: 'no', details: '' } }),
    )
    expect(result['allergies.details']).toBe('Give details for this answer.')
    expect(result['manualLifting.details']).toBe('Give details for this answer.')
    expect(Object.keys(result)).toHaveLength(2)
  })

  it('AC-10.15 limits the details to 500 characters', () => {
    const result = messages(healthSchema.safeParse({ ...health, allergies: { answer: 'yes', details: 'x'.repeat(501) } }))
    expect(result['allergies.details']).toBe('Details must be at most 500 characters.')
  })
})
