import type { Member } from './members-api'

/** Whether the signed-in member (the row the server marks `isYou`) is an Owner. */
export function callerIsOwner(members: readonly Member[]): boolean {
  return members.some((member) => member.isYou && member.isOwner)
}

/** AC-33.17: the only Owner is the caller: they cannot leave, demote or remove themselves, so their row offers no action. */
export function isLastOwner(member: Member, members: readonly Member[]): boolean {
  return member.isYou && member.isOwner && members.filter((other) => other.isOwner).length === 1
}

/** AC-33.16 / AC-33.4: only an Owner may act on an Owner, so a non-Owner's row of an Owner is locked. */
export function isLockedFor(member: Member, members: readonly Member[]): boolean {
  return member.isOwner && !callerIsOwner(members)
}
