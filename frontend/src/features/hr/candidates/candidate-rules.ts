import type { CandidateDetail } from './candidates-api'

type Subject = Pick<CandidateDetail, 'status' | 'convertedEmployeeId'>

// Mirrors the server state machine so the page offers only legal actions; the server stays the
// authority and answers 409 when the candidate changed in the meantime.
const uploadStatuses = new Set(['Submitted', 'PendingReview', 'Approved', 'Rejected'])

export const canStartReview = (c: Subject) => c.status === 'Submitted'
export const canDecide = (c: Subject) => c.status === 'PendingReview'
export const canRegenerate = (c: Subject) => c.status === 'Draft' || c.status === 'ChangesRequested'
export const canUpload = (c: Subject) => uploadStatuses.has(c.status) && !c.convertedEmployeeId
export const canConvert = (c: Subject) => c.status === 'Approved' && !c.convertedEmployeeId
