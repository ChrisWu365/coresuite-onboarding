import type { CandidateDetail } from './candidates-api'

type Subject = Pick<CandidateDetail, 'status' | 'convertedEmployeeId'>

// Mirrors the server state machine so the page offers only legal actions; the server stays the
// authority and answers 409 when the candidate changed in the meantime.
const uploadStatuses = new Set(['DetailsSubmitted', 'PendingReview', 'ContractReady', 'ReadyForActivation', 'Rejected'])

export const canDecide = (c: Subject) => c.status === 'PendingReview'
export const canRegenerate = (c: Subject) => c.status === 'Invited' || c.status === 'ContractReady'
export const canUpload = (c: Subject) => uploadStatuses.has(c.status) && !c.convertedEmployeeId
// Interim (AC-13.23): a candidate with a generated agreement may be converted until Slice 17 replaces it with the activation.
export const canConvert = (c: Subject) => (c.status === 'ContractReady' || c.status === 'ContractSigned' || c.status === 'ReadyForActivation') && !c.convertedEmployeeId
