import type { Member } from './members-api'

/** Whether the signed-in member (the row the server marks `isYou`) is an Owner. */
export function callerIsOwner(members: readonly Member[]): boolean {
  return members.some((member) => member.isYou && member.isOwner)
}

/** AC-33.17: the only Owner is the caller: they cannot leave, demote or remove themselves, so their row offers no action. */
export function isLastOwner(member: Member, members: readonly Member[]): boolean {
  return member.isYou && member.isOwner && members.filter((other) => other.isOwner).length === 1
}

/**
 * Why a row the caller may not act on is locked (AC-33.4, AC-35.22). Whether it is locked is the server's answer
 * (`changeable`, `assignable`); this only words it, without comparing role names.
 */
export const lockedReason = (ofOwner: boolean) => (ofOwner ? 'Owner only' : 'Has permissions you do not hold')
