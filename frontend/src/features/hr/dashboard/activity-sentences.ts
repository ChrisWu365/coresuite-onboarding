// What each audit action says about the person it is about, without a gendered pronoun. An action that is not listed
// shows as "<Name>: <action>" (AC-23.9); the reason text of an event is never read.
const sentences: Readonly<Record<string, string>> = {
  Created: 'was added',
  LinkRegenerated: 'was given a new submission link',
  LinkResent: 'was sent a new submission link',
  Submitted: 'submitted onboarding details',
  ReviewRequested: 'was sent for review',
  AgreementGenerated: 'had an employment agreement generated',
  ChangesRequested: 'was asked to change onboarding details',
  Approved: 'was approved',
  Rejected: 'was rejected',
  Closed: 'was closed',
  InvitationCorrected: 'had the invitation details corrected',
  OffboardingCancelled: 'had the offboarding cancelled',
  OffboardingDateChanged: 'had the last day changed',
  DocumentUploaded: 'had a document uploaded',
  DocumentReplaced: 'had a document replaced',
  Activated: 'was activated',
  EmployeeActivated: 'was activated',
  EmployeeImported: 'was imported from a spreadsheet',
  AgreementSigned: 'signed the employment agreement',
  HsQuizPassed: 'passed an H&S quiz',
  HsReadConfirmed: 'confirmed reading an H&S document',
  InductionSigned: 'signed the H&S acknowledgement',
  EmailRetried: 'had a failed email retried',
  ProfileUpdated: 'had the profile updated',
  RightToWorkUpdated: 'had the right to work updated',
  SiteAssigned: 'was assigned to a site',
  SiteAssignmentEnded: 'had a site assignment ended',
  HsAssigned: 'was assigned an H&S document',
  HsAcknowledged: 'acknowledged an H&S document',
  OffboardingStarted: 'started offboarding',
  OffboardingCompleted: 'finished offboarding',
  ContractCreated: 'had a contract created',
  ContractSent: 'was sent a contract',
  ContractSigned: 'signed a contract',
  ContractCancelled: 'had a contract cancelled',
  ContractExpired: 'had a contract expire',
  ContractAssignedToEmployee: 'was given a contract',
}

/** "ContractCreated" -> "Contract created". */
function readable(action: string): string {
  const words = action.replace(/([a-z0-9])([A-Z])/g, '$1 $2').toLowerCase()
  return words.charAt(0).toUpperCase() + words.slice(1)
}

/**
 * The person the event is about, then the sentence or the raw action. Without a subject name the actor is shown as
 * "<actor>: <action>" and never as the subject of a sentence ("admin had a contract created" would be wrong).
 */
export function activitySentence(item: Readonly<{ subjectName: string | null; actor: string; action: string }>): { name: string; rest: string } {
  if (!item.subjectName) return { name: item.actor, rest: `: ${readable(item.action)}` }
  const sentence = sentences[item.action]
  return { name: item.subjectName, rest: sentence ? ` ${sentence}` : `: ${item.action}` }
}
